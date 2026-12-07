using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using StardewValley.Menus;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;

namespace BentleyPlayz.MoreDrinks;

internal sealed partial class ModEntry : Mod
{
    private const string ContentPackId = "BentleyPlayz.MoreDrinks.Content";
    private const long MaxLogBytes = 2 * 1024 * 1024;
    private readonly object logLock = new();
    private string diagnosticPath = "";
    private string lastSmapiLog = "";
    private bool warnedAboutSmapiLog;
    private int pendingSaloonMapValidationTicks = -1;
    private bool pendingBookieShoutout;
    private CafeAccessMenu? pendingCafeParent;
    private string pendingCafeReturnLocation = "";
    private int pendingCafeReturnX;
    private int pendingCafeReturnY;

    public override void Entry(IModHelper helper)
    {
        this.diagnosticPath = Path.Combine(helper.DirectoryPath, "diagnostics.log");

        AppDomain.CurrentDomain.UnhandledException += this.OnUnhandledException;
        TaskScheduler.UnobservedTaskException += this.OnUnobservedTaskException;

        helper.Events.GameLoop.GameLaunched += this.OnGameLaunched;
        helper.Events.GameLoop.SaveLoaded += this.OnSaveLoaded;
        helper.Events.GameLoop.DayStarted += this.OnDayStarted;
        helper.Events.GameLoop.ReturnedToTitle += this.OnReturnedToTitle;
        helper.Events.GameLoop.UpdateTicked += this.OnUpdateTicked;
        helper.Events.GameLoop.TimeChanged += this.OnCafeModeTimeChanged;
        helper.Events.Player.Warped += this.OnPlayerWarped;

        this.WriteDiagnostic("INFO", "========== BentleyPlayz More Drinks diagnostic session started ==========");
        this.WriteDiagnostic("INFO", $"Mod version: {this.ModManifest.Version}");
        this.WriteDiagnostic("INFO", $"Runtime: {Environment.Version}; OS: {Environment.OSVersion}");
        this.WriteDiagnostic("INFO", $"Diagnostic file: {this.diagnosticPath}");
        this.WriteDiagnostic("INFO", $"SMAPI log source: {Path.Combine(Constants.LogDir, "SMAPI-latest.txt")}");
        this.Monitor.Log("BentleyPlayz More Drinks loaded. Automatic diagnostics are being written to Code/diagnostics.log, including the live SMAPI log stream.", LogLevel.Info);
    }

    private void OnGameLaunched(object? sender, GameLaunchedEventArgs e)
    {
        this.RunSafely("GameLaunched diagnostics", () =>
        {
            this.RegisterCafeModeToken();
            bool loaded = this.Helper.ModRegistry.IsLoaded(ContentPackId);
            string message = loaded
                ? $"Content Patcher pack '{ContentPackId}' detected."
                : $"Content Patcher pack '{ContentPackId}' was NOT detected. Check that the combined mod's Content folder is installed beside Code.";
            this.WriteDiagnostic(loaded ? "INFO" : "ERROR", message);
            this.Monitor.Log(message, loaded ? LogLevel.Info : LogLevel.Error);
        });
    }

    private void OnSaveLoaded(object? sender, SaveLoadedEventArgs e)
    {
        this.LoadCafeMode();
        this.ReconcileGideonLocation();
        this.QueueGideonRecipeMail();
        this.WriteDiagnostic("INFO", "Save loaded. Runtime diagnostics are active for this session.");
        this.RunSafely("HunnyBwat shoutout GUI", () =>
        {
            Game1.drawObjectDialogue("SHOUTOUT TO HUNNYBWAT!\n\nA special shoutout to HunnyBwat, the Twitch streamer, for inspiring this drinks collection. Thanks for supporting the Stardew Valley community!");
            this.pendingBookieShoutout = true;
            this.WriteDiagnostic("INFO", "Displayed the HunnyBwat startup shoutout GUI; Bookie565 shoutout queued separately.");
        });
    }

    private void OnPlayerWarped(object? sender, WarpedEventArgs e)
    {
        if (!e.IsLocalPlayer)
            return;

        // Mark the exit warp as complete here, but defer building removal until
        // UpdateTicked so the farm building collection isn't mutated inside a warp event.

        // Content Patcher refreshes location-dependent conditions during a warp.
        // Re-invalidate after that context update so the new CafeMode value is used.
        if (this.cafeMapRefreshPending)
            this.ScheduleCafeMapRefresh();

        if (!this.CafeModeEnabled && e.NewLocation.NameOrUniqueName == "Saloon")
            this.pendingSaloonMapValidationTicks = 10;
    }

    internal void ScheduleSaloonMapValidation(int ticks)
    {
        this.pendingSaloonMapValidationTicks = Math.Max(1, ticks);
    }

    private void OnReturnedToTitle(object? sender, ReturnedToTitleEventArgs e)
    {
        this.WriteDiagnostic("INFO", "Returned to title. Save session ended.");
    }

    private void OnDayStarted(object? sender, DayStartedEventArgs e)
    {
        this.RunSafely("Gideon recipe progression", this.QueueGideonRecipeMail);
    }

    private void QueueGideonRecipeMail()
    {
        if (!Context.IsWorldReady)
            return;

        int hearts = Math.Min(10, Game1.player.getFriendshipHeartLevelForNPC("BentleyPlayz_Gideon"));
        for (int level = 1; level <= hearts; level++)
        {
            string mailId = $"BentleyPlayz_Gideon_Recipes_{level:00}";
            if (Game1.player.hasOrWillReceiveMail(mailId))
                continue;

            Game1.addMailForTomorrow(mailId);
            this.WriteDiagnostic("INFO", $"Queued Gideon's {level}-heart recipe letter ({mailId}).");
            break;
        }
    }

    private void ReconcileGideonLocation()
    {
        if (!Context.IsWorldReady)
            return;

        this.cachedGideon ??= Utility.fuzzyCharacterSearch("Gideon");
        NPC? gideon = this.cachedGideon;
        if (gideon is null)
            return;

        GameLocation? target = null;
        int tileX = 16;
        int tileY = 18;

        if (this.CafeModeEnabled)
        {
            var cafe = Game1.getFarm().buildings.FirstOrDefault(
                building => building.buildingType.Value == CafeBuildingId);
            // Keep Gideon at the Saloon while the one-day Cafe construction is underway.
            // Move him only after the building is complete and its interior is ready.
            if (cafe is not null && cafe.daysOfConstructionLeft.Value <= 0)
                target = cafe.GetIndoors();
            if (target is not null && target != Game1.getLocationFromName("Saloon"))
            {
                tileX = CafeGideonTileX;
                tileY = CafeGideonTileY;
            }
        }

        // Safe fallback: never remove Gideon from the world if the Cafe is absent,
        // being replaced, or its interior hasn't been created by the game yet.
        target ??= Game1.getLocationFromName("Saloon");
        if (target is null)
            return;

        gideon.DefaultMap = target.NameOrUniqueName;
        gideon.DefaultPosition = new Microsoft.Xna.Framework.Vector2(tileX * 64, tileY * 64);

        bool isInTarget = target.characters.Contains(gideon);
        int currentTileX = (int)(gideon.Position.X / 64f);
        int currentTileY = (int)(gideon.Position.Y / 64f);
        if (!isInTarget)
        {
            Game1.warpCharacter(gideon, target.NameOrUniqueName,
                new Microsoft.Xna.Framework.Vector2(tileX, tileY));
            gideon.faceDirection(2);
            this.Monitor.Log(
                $"Repositioned Gideon into {target.NameOrUniqueName} at tile ({tileX}, {tileY}).",
                LogLevel.Trace);
        }
        else if (currentTileX != tileX || currentTileY != tileY)
        {
            gideon.Position = new Microsoft.Xna.Framework.Vector2(tileX * 64, tileY * 64);
            gideon.faceDirection(2);
            this.Monitor.Log(
                $"Corrected Gideon's position in {target.NameOrUniqueName} to tile ({tileX}, {tileY}).",
                LogLevel.Trace);
        }
    }

    private void OnUpdateTicked(object? sender, UpdateTickedEventArgs e)
    {

        if (this.pendingSaloonMapValidationTicks > 0 && --this.pendingSaloonMapValidationTicks == 0)
        {
            this.pendingSaloonMapValidationTicks = -1;
            this.RunSafely("Saloon map compatibility validation", this.ValidateSaloonMap);
        }

        // Show Bookie565 as a separate dialogue after the HunnyBwat shoutout is dismissed.
        if (this.pendingBookieShoutout && Game1.activeClickableMenu is null)
        {
            this.pendingBookieShoutout = false;
            this.RunSafely("Bookie565 shoutout GUI", () =>
            {
                Game1.drawObjectDialogue("SHOUTOUT TO BOOKIE565!\n\nA special shoutout to Bookie565 on Nexus Mods for trying More Drinks and reporting a mod conflict. Their feedback helped us identify a compatibility issue, and this updated version was developed with that issue in mind. Thanks for helping improve the mod!");
                this.WriteDiagnostic("INFO", "Displayed the separate Bookie565 startup shoutout GUI.");
            });
        }
        // Gideon has no schedule file: he should remain at his configured service tile 24/7.
        // Re-resolve the live Cafe interior periodically because rebuilding the building creates
        // a new runtime location name. If the Cafe is missing or its interior isn't ready yet,
        // keep Gideon safely in the vanilla Saloon instead of leaving him in a stale interior.
        if (e.Ticks % 60 == 0)
            this.RunSafely("Gideon location reconciliation", this.ReconcileGideonLocation);

        // The Options page is created dynamically by the game, so inject our entry while it is open.
        this.InjectCafeOptionsButton();

        if (e.Ticks % 120 != 0)
            return;

        this.RunSafely("SMAPI log capture", () =>
        {
            string smapiPath = Path.Combine(Constants.LogDir, "SMAPI-latest.txt");
            if (!File.Exists(smapiPath))
                return;

            string current = File.ReadAllText(smapiPath, Encoding.UTF8);
            string newText;
            if (current.StartsWith(this.lastSmapiLog, StringComparison.Ordinal))
                newText = current.Substring(this.lastSmapiLog.Length);
            else
            {
                this.WriteDiagnostic("WARN", "SMAPI log was reset or rotated; starting a fresh capture.");
                newText = current;
            }

            this.lastSmapiLog = current;
            if (!string.IsNullOrEmpty(newText))
                this.WriteDiagnostic("SMAPI", newText.TrimEnd());
            this.warnedAboutSmapiLog = false;
        });
    }

    internal void BeginCafePlacement(CarpenterMenu menu, CafeAccessMenu parent, string returnLocation, int returnX, int returnY)
    {
        this.pendingCafeParent = parent;
        this.pendingCafeReturnLocation = returnLocation;
        this.pendingCafeReturnX = returnX;
        this.pendingCafeReturnY = returnY;
        menu.exitFunction = this.RestoreAfterCafeCarpenterMenu;
    }

    private void RestoreAfterCafeCarpenterMenu()
    {
        string location = this.pendingCafeReturnLocation;
        int tileX = this.pendingCafeReturnX;
        int tileY = this.pendingCafeReturnY;
        CafeAccessMenu? parent = this.pendingCafeParent;

        this.pendingCafeParent = null;
        this.pendingCafeReturnLocation = "";

        if (!string.IsNullOrEmpty(location))
            Game1.warpFarmer(location, tileX, tileY, false);

        // Restore the farm-placement presentation state normally reset by Robin's callback.
        Game1.displayHUD = true;
        Game1.player.viewingLocation.Value = null;
        Game1.viewportFreeze = false;
        Game1.displayFarmer = true;
        Game1.player.forceCanMove();
        Game1.globalFadeToClear();
        Game1.activeClickableMenu = parent;
    }

    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        string details = e.ExceptionObject is Exception ex
            ? ex.ToString()
            : Convert.ToString(e.ExceptionObject) ?? "Unknown unhandled exception.";
        this.WriteDiagnostic("FATAL", $"Unhandled process exception. IsTerminating={e.IsTerminating}{Environment.NewLine}{details}");
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        this.WriteDiagnostic("ERROR", $"Unobserved task exception:{Environment.NewLine}{e.Exception}");
    }

    private void RunSafely(string operation, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            if (operation != "SMAPI log capture" || !this.warnedAboutSmapiLog)
            {
                this.WriteDiagnostic("ERROR", $"{operation} failed:{Environment.NewLine}{ex}");
                this.Monitor.Log($"{operation} failed. Details were written to diagnostics.log.", LogLevel.Error);
            }
            if (operation == "SMAPI log capture")
                this.warnedAboutSmapiLog = true;
        }
    }

    private void WriteDiagnostic(string level, string message)
    {
        string entry = $"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss.fff} UTC] [{level}] {message}{Environment.NewLine}";
        lock (this.logLock)
        {
            try
            {
                string? directory = Path.GetDirectoryName(this.diagnosticPath);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                FileInfo existing = new(this.diagnosticPath);
                if (existing.Exists && existing.Length > MaxLogBytes)
                {
                    string previous = this.diagnosticPath + ".previous";
                    if (File.Exists(previous))
                        File.Delete(previous);
                    File.Move(this.diagnosticPath, previous);
                }

                File.AppendAllText(this.diagnosticPath, entry, Encoding.UTF8);
            }
            catch (Exception logException)
            {
                this.Monitor.Log($"Could not write diagnostics.log: {logException.Message}", LogLevel.Error);
            }
        }
    }
}
