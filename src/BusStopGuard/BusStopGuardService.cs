using System;
using System.Linq;
using BentleyPlayz.FastFoodUsefulStuff.Smapi.Shared;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.TerrainFeatures;

namespace BentleyPlayz.FastFoodUsefulStuff.Smapi.BusStopGuard;

/// <summary>
/// Checks the restaurant relocation only after the local player enters the Bus Stop.
/// Startup, save-load, day-start and asset-load events never trigger a conflict check.
/// </summary>
internal sealed class BusStopGuardService
{
    private const string BusStopName = "BusStop";

    private readonly ModContext context;
    private readonly Func<bool> isFarmPlacementMode;
    private readonly Action enableFarmPlacementMode;

    private int pendingVerifyTicks = -1;
    private bool verifiedThisVisit;
    private bool clearedThisVisit;
    private int lastClearDay = -1;

    private BusStopGuardConfig Config => this.context.Config.BusStopGuard;

    private bool Active =>
        this.Config.Enabled
        && Context.IsWorldReady
        && this.context.Helper.ModRegistry.IsLoaded(ModContext.ContentPackId);

    public BusStopGuardService(ModContext context, Func<bool> isFarmPlacementMode, Action enableFarmPlacementMode)
    {
        this.context = context;
        this.isFarmPlacementMode = isFarmPlacementMode;
        this.enableFarmPlacementMode = enableFarmPlacementMode;
    }

    public void Start()
    {
        this.context.Monitor.Log("Bus Stop guard ready; conflict checks are deferred until the player enters the Bus Stop.", LogLevel.Debug);
    }

    public void OnSaveLoaded()
    {
        this.ResetState();
    }

    public void OnReturnedToTitle()
    {
        this.ResetState();
    }

    public void OnDayStarted()
    {
        // Deliberately do not inspect the Bus Stop at day start.
    }

    public void OnAssetReady(AssetReadyEventArgs e)
    {
        // Asset loading is not evidence of a player entering the restaurant's footprint.
        // The check is intentionally deferred to OnWarped.
    }

    public void OnWarped(WarpedEventArgs e)
    {
        if (!e.IsLocalPlayer || !this.Active)
            return;

        if (e.NewLocation?.NameOrUniqueName == BusStopName)
        {
            this.clearedThisVisit = false;
            this.verifiedThisVisit = false;
            // Give Content Patcher time to finish applying the location patches.
            this.pendingVerifyTicks = 120;
        }
        else if (e.OldLocation?.NameOrUniqueName == BusStopName)
        {
            this.pendingVerifyTicks = -1;
            this.verifiedThisVisit = false;
        }
    }

    public void OnUpdateTicked(UpdateTickedEventArgs e)
    {
        if (!this.Active || this.isFarmPlacementMode())
            return;

        if (!this.InBusStop())
        {
            this.pendingVerifyTicks = -1;
            this.verifiedThisVisit = false;
            return;
        }

        if (this.pendingVerifyTicks >= 0 && --this.pendingVerifyTicks < 0)
            this.VerifyAndRecover("player entered Bus Stop");

        if (this.verifiedThisVisit && e.IsMultipleOf((uint)Math.Max(10, this.Config.CheckIntervalTicks)))
            this.TryClear();
    }

    private void ResetState()
    {
        this.pendingVerifyTicks = -1;
        this.verifiedThisVisit = false;
        this.clearedThisVisit = false;
        this.lastClearDay = -1;
    }

    private bool InBusStop()
    {
        return Game1.currentLocation?.NameOrUniqueName == BusStopName;
    }

    private bool IsRelocationApplied()
    {
        GameLocation? busStop = Game1.getLocationFromName(BusStopName);
        if (busStop?.Map == null)
            return false;

        string? leftDoor = busStop.doesTileHaveProperty(33, 15, "Action", "Buildings", false);
        string? rightDoor = busStop.doesTileHaveProperty(34, 15, "Action", "Buildings", false);
        string? poster = busStop.doesTileHaveProperty(37, 15, "Action", "Buildings", false);

        return leftDoor?.Contains("BentleysRestaurant", StringComparison.OrdinalIgnoreCase) == true
            && rightDoor?.Contains("BentleysRestaurant", StringComparison.OrdinalIgnoreCase) == true
            && poster?.Contains("Bentley's Fast Food", StringComparison.OrdinalIgnoreCase) == true;
    }

    private void VerifyAndRecover(string reason)
    {
        this.pendingVerifyTicks = -1;

        if (this.IsRelocationApplied())
        {
            this.verifiedThisVisit = true;
            if (this.Config.VerboseLogging)
                this.context.Monitor.Log($"Bus Stop restaurant markers verified ({reason}).", LogLevel.Debug);
            return;
        }

        this.verifiedThisVisit = false;
        this.context.Monitor.Log($"The restaurant's Bus Stop markers were not found after entering the area ({reason}). Enabling Farm Placement Mode once.", LogLevel.Warn);
        this.enableFarmPlacementMode();
    }

    private void TryClear()
    {
        if (!Context.IsMainPlayer || !Context.IsPlayerFree || this.clearedThisVisit || !this.verifiedThisVisit)
            return;

        int totalDays = Game1.Date.TotalDays;
        if (this.Config.ClearOncePerDay && this.lastClearDay == totalDays)
        {
            this.clearedThisVisit = true;
            return;
        }

        GameLocation? location = Game1.currentLocation;
        if (location != null && location.NameOrUniqueName == BusStopName)
        {
            this.ClearLocation(location);
            this.clearedThisVisit = true;
            this.lastClearDay = totalDays;
        }
    }

    private void ClearLocation(GameLocation location)
    {
        int trees = 0;
        foreach (Vector2 tile in location.terrainFeatures.Keys.ToList())
        {
            if (location.terrainFeatures[tile] is Tree)
            {
                location.terrainFeatures.Remove(tile);
                trees++;
            }
        }

        int bushes = 0;
        foreach (LargeTerrainFeature feature in location.largeTerrainFeatures.Where(f => f is Bush).ToList())
        {
            location.largeTerrainFeatures.Remove(feature);
            bushes++;
        }

        this.context.Monitor.Log($"Removed {trees} tree(s) and {bushes} bush(es) from the Bus Stop.", LogLevel.Info);
    }
}
