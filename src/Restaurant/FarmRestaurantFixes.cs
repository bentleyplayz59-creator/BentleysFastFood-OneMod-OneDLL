using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BentleyPlayz.FastFoodUsefulStuff.Smapi.Kiosk;
using BentleyPlayz.FastFoodUsefulStuff.Smapi.Shared;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Buildings;

namespace BentleyPlayz.FastFoodUsefulStuff.Smapi.Restaurant;

/// <summary>Farm building doors, Bentley's counter spot, and opening the kiosk after tap-to-walk.</summary>
internal sealed class FarmRestaurantFixes
{
    private const string BuildingId = "BentleyPlayz.FastFoodUsefulStuff_RestaurantBuilding";
    private const float KioskReach = 2.05f; // one empty tile between player and kiosk
    private static readonly Vector2 CounterSpot = new(16, 4);

    private readonly IModHelper helper;
    private readonly KioskService kiosk;
    private readonly Func<bool> farmPlacementMode;
    private Vector2? pendingKiosk;
    private string pendingKioskLocation = "";
    private int pendingKioskExpires;
    private string farmReturn = "";
    private Point farmReturnTile;
    private bool returnNow;

    public FarmRestaurantFixes(IModHelper helper, KioskService kiosk, Func<bool> farmPlacementMode)
    {
        this.helper = helper;
        this.kiosk = kiosk;
        this.farmPlacementMode = farmPlacementMode;
        helper.Events.Input.ButtonPressed += this.OnButtonPressed;
        helper.Events.GameLoop.UpdateTicked += this.OnUpdateTicked;
        helper.Events.Player.Warped += this.OnWarped;
        helper.Events.GameLoop.ReturnedToTitle += (_, _) => { this.pendingKiosk = null; this.farmReturn = ""; this.returnNow = false; };
        helper.Events.GameLoop.DayStarted += (_, _) => { this.pendingKiosk = null; this.farmReturn = ""; this.returnNow = false; };
    }

    private static Building? FarmBuilding() => Game1.getFarm()?.buildings.FirstOrDefault(b => b.buildingType.Value == BuildingId && b.daysOfConstructionLeft.Value <= 0);

    private static bool Near(Point tile, float reach)
    {
        Vector2 p = Game1.player.Tile;
        return Math.Abs(p.X - tile.X) <= reach && Math.Abs(p.Y - tile.Y) <= reach;
    }

    [EventPriority(EventPriority.Low)]
    private void OnButtonPressed(object? sender, ButtonPressedEventArgs e)
    {
        if (!Context.IsWorldReady || !Context.IsPlayerFree || (!e.Button.IsActionButton() && e.Button != SButton.MouseLeft))
            return;
        this.pendingKiosk = null;
        if (this.helper.Input.IsSuppressed(e.Button))
            return;

        GameLocation location = Game1.currentLocation;

        Vector2[] kioskTargets = e.Button == SButton.MouseLeft
            ? new[] { e.Cursor.Tile }
            : new[] { e.Cursor.Tile, e.Cursor.GrabTile, e.Cursor.Tile + new Vector2(0, 1) };
        foreach (Vector2 t in kioskTargets)
        {
            if (location.Objects.TryGetValue(t, out StardewValley.Object? obj) && obj?.QualifiedItemId == KioskService.KioskQualifiedId)
            {
                // Not suppressed: the game's pathfinder still gets the tap and walks over.
                this.pendingKiosk = t;
                this.pendingKioskLocation = location.NameOrUniqueName;
                this.pendingKioskExpires = Game1.ticks + 600;
                return;
            }
        }

        Building? building = FarmBuilding();
        GameLocation? indoors = building?.indoors.Value;
        if (building == null || indoors == null)
            return;

        Point tile = e.Cursor.Tile.ToPoint();
        Point grab = e.Cursor.GrabTile.ToPoint();

        // Right-hand leaf of the front door (the game itself only handles the left one).
        Point rightLeaf = new(building.tileX.Value + 4, building.tileY.Value + 6);
        bool allowGrabTile = e.Button != SButton.MouseLeft;
        if (location is Farm && (tile == rightLeaf || (allowGrabTile && grab == rightLeaf)) && Near(rightLeaf, 1.5f) && indoors.warps.Count > 0)
        {
            this.helper.Input.Suppress(e.Button);
            Warp exit = indoors.warps[0];
            Game1.warpFarmer(Game1.getLocationRequest(indoors.NameOrUniqueName, true), exit.X, exit.Y - 1, 0);
            return;
        }

        // Staff door inside the farm building.
        if (location.NameOrUniqueName != indoors.NameOrUniqueName)
            return;
        foreach (Point p in (allowGrabTile ? new[] { tile, grab } : new[] { tile }))
        {
            if ((p.X == 22 || p.X == 23) && (p.Y == 2 || p.Y == 3) && Near(new Point(p.X, 3), 1.5f))
            {
                this.helper.Input.Suppress(e.Button);
                this.farmReturn = indoors.NameOrUniqueName;
                this.farmReturnTile = new Point(p.X, 4);
                Game1.warpFarmer(ModContext.BedroomLocation, p.X - 16, 9, 0);
                return;
            }
        }
    }

    private void OnWarped(object? sender, WarpedEventArgs e)
    {
        if (!e.IsLocalPlayer)
            return;
        this.pendingKiosk = null;
        if (this.farmReturn.Length == 0)
            return;
        if (e.OldLocation.NameOrUniqueName == ModContext.BedroomLocation && e.NewLocation.NameOrUniqueName == ModContext.RestaurantLocation)
            this.returnNow = true;
        else if (e.NewLocation.NameOrUniqueName != ModContext.BedroomLocation)
            this.farmReturn = "";
    }

    private void OnUpdateTicked(object? sender, UpdateTickedEventArgs e)
    {
        if (!Context.IsWorldReady)
            return;

        if (this.returnNow && Context.IsPlayerFree && !Game1.IsFading())
        {
            this.returnNow = false;
            Game1.warpFarmer(Game1.getLocationRequest(this.farmReturn, true), this.farmReturnTile.X, this.farmReturnTile.Y, 2);
            this.farmReturn = "";
        }

        this.UpdateKiosk();
        if (e.IsMultipleOf(30))
            PlaceBentley(this.farmPlacementMode());
    }

    private void UpdateKiosk()
    {
        if (this.pendingKiosk is not Vector2 t)
            return;
        if (Game1.ticks > this.pendingKioskExpires || Game1.currentLocation.NameOrUniqueName != this.pendingKioskLocation)
        {
            this.pendingKiosk = null;
            return;
        }
        if (!Context.IsPlayerFree || !Near(t.ToPoint(), KioskReach))
            return;

        this.pendingKiosk = null;
        Game1.player.Halt();
        Game1.player.controller = null;
        MethodInfo? onChoice = typeof(KioskService).GetMethod("OnChoice", BindingFlags.Instance | BindingFlags.NonPublic);
        List<KeyValuePair<string, string>> choices = new()
        {
            new("Desserts", "Desserts"),
            new("Food", "Food"),
            new("Seasonal", "Seasonal"),
            new("Esc", "Cancel")
        };
        ChoiceMenu.Show("What would you like to order?", choices, answer => onChoice?.Invoke(this.kiosk, new object[] { Game1.player, answer }));
    }

    /// <summary>NPC schedules can't path into a farm building's interior, so put Bentley behind the counter directly.</summary>
    private static void PlaceBentley(bool farmPlacementMode)
    {
        if (!Context.IsMainPlayer || Game1.eventUp || Game1.isFestival() || Game1.activeClickableMenu != null
            || Game1.timeOfDay < 610 || Game1.timeOfDay >= 1800)
            return;
        NPC? npc = Game1.getCharacterFromName(ModContext.BentleyNpcName);
        if (npc == null)
            return;

        GameLocation? target = farmPlacementMode ? FarmBuilding()?.indoors.Value : null;
        if (target == null)
        {
            // Main restaurant: only correct him once he has stopped walking in the wrong spot.
            if (farmPlacementMode || Game1.timeOfDay < 700 || npc.controller != null || npc.currentLocation?.NameOrUniqueName != ModContext.RestaurantLocation)
                return;
            target = npc.currentLocation;
        }
        // The active schedule owns Bentley's position once he's in the correct location.
        // Don't snap him back to one fixed tile every half-second; that interrupts pathfinding
        // and can leave him rendered outside a smaller map after a location transition.
        if (npc.currentLocation?.NameOrUniqueName == target.NameOrUniqueName)
            return;

        // Let any current schedule path finish before applying the one-time farm-interior fallback.
        if (npc.controller != null || npc.temporaryController != null)
            return;

        npc.Halt();
        string? previousLocation = npc.currentLocation?.NameOrUniqueName;
        Game1.warpCharacter(npc, target, CounterSpot);
        npc.faceDirection(2);
        DevLog.Say("Bentley placement fallback: mode=", farmPlacementMode,
            ", destination=", target.NameOrUniqueName,
            ", tile=", CounterSpot.X + "," + CounterSpot.Y,
            ", previous=", previousLocation ?? "(none)");
    }
}
