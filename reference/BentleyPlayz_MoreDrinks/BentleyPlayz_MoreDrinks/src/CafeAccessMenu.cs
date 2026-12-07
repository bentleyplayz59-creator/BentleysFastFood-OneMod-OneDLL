using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.Menus;

namespace BentleyPlayz.MoreDrinks;

public interface IContentPatcherApi
{
    void RegisterToken(IManifest mod, string name, Func<IEnumerable<string>?> getValue);
}

internal sealed partial class ModEntry
{
    internal const string CafeBuildingId = "BentleyPlayz_MoreDrinks_Cafe";
    private const string CafeModeKey = "CafeCompatibilityMode";
    private const string SaloonConflictKey = "SaloonMapConflictDetected";
    private bool cafeCompatibilityMode = false;
    private bool saloonConflictDetected;
    private NPC? cachedGideon;
    // Configured tile for Gideon inside the Cafe. Must match GIDEON_TILE in
    // tools/build_cafe_interior.py, which validates the same position.
    private const int CafeGideonTileX = 9;
    private const int CafeGideonTileY = 6;
    private readonly HashSet<OptionsPage> cafeButtonPages = new();

    private void RegisterCafeModeToken()
    {
        GameStateQuery.Register("BENTLEYPLAYZ_MORE_DRINKS_CAFE_MODE", (query, context) => this.CafeModeEnabled);

        var api = this.Helper.ModRegistry.GetApi<IContentPatcherApi>("Pathoschild.ContentPatcher");
        if (api is null)
        {
            this.Monitor.Log("Content Patcher API unavailable; Cafe compatibility token was not registered.", LogLevel.Error);
            return;
        }
        api.RegisterToken(this.ModManifest, "CafeMode", () => new[] { this.cafeCompatibilityMode ? "true" : "false" });
        this.Monitor.Log("Registered Content Patcher token CafeMode.", LogLevel.Info);
    }

    private void LoadCafeMode()
    {
        // New saves default to OFF (Gideon and the drinks counter stay in the Saloon).
        // Preserve an explicit preference already stored in an existing save.
        string? savedMode = this.Helper.Data.ReadSaveData<string>(CafeModeKey);
        string? savedConflict = this.Helper.Data.ReadSaveData<string>(SaloonConflictKey);
        this.saloonConflictDetected = string.Equals(savedConflict, "true", StringComparison.OrdinalIgnoreCase);
        this.cafeCompatibilityMode = string.Equals(savedMode, "true", StringComparison.OrdinalIgnoreCase);
        if (this.saloonConflictDetected)
        {
            // Keep the automatic fallback active across reloads until validation confirms
            // that the More Drinks counter has been restored successfully.
            this.cafeCompatibilityMode = true;
            this.Helper.Data.WriteSaveData(CafeModeKey, "true");
        }
        this.Monitor.Log($"Cafe compatibility mode: {(this.cafeCompatibilityMode ? "ON" : "OFF")}.", LogLevel.Info);
        this.cafeMapRefreshPending = true;
        // Content Patcher refreshes this token on its configured context update.
        // The generated map/shop patches use OnLocationChange and OnTimeChange.
    }

    // Content Patcher only re-reads mod-provided tokens during its own context updates
    // (day start, location/time change). Without this, a toggle leaves its patches evaluated
    // against the OLD value, so the Saloon map is rebuilt with the stale counter overlay.
    internal void SetCafeMode(bool enabled, bool automaticFallback = false)
    {
        if (automaticFallback)
        {
            this.saloonConflictDetected = true;
            this.Helper.Data.WriteSaveData(SaloonConflictKey, "true");
        }

        this.cafeCompatibilityMode = enabled;
        this.Helper.Data.WriteSaveData(CafeModeKey, enabled ? "true" : "false");

        // Content Patcher has no public API for forcing a context update. The generated
        // map/shop patches update on the next location or time change; don't reload a map
        // against the stale token value.
        this.Helper.GameContent.InvalidateCache("Data/Buildings");
        this.Helper.GameContent.InvalidateCache("Data/Shops");
        this.Helper.GameContent.InvalidateCache("Maps/Saloon");
        this.Helper.GameContent.InvalidateCache("Maps/Town");
        this.Helper.GameContent.InvalidateCache("Maps/Town_spring");
        this.Helper.GameContent.InvalidateCache("Maps/Town_summer");
        this.Helper.GameContent.InvalidateCache("Maps/Town_fall");
        this.Helper.GameContent.InvalidateCache("Maps/Town_winter");
        this.Helper.GameContent.InvalidateCache("Data/Events/Saloon");

        this.cafeMapRefreshPending = true;
        string message = automaticFallback
            ? "More Drinks detected that the Saloon counter map patch did not apply. Saloon Compatibility was turned OFF automatically; Cafe/shed building mode is now enabled."
            : enabled
                ? "Saloon Compatibility is OFF. Cafe building and moving are now enabled."
                : "Saloon Compatibility is ON. The Saloon is active; toggle it OFF to build or move the Cafe.";
        Game1.addHUDMessage(new HUDMessage(message, 2));
        Game1.chatBox?.addMessage(message, Color.Yellow);

        this.Monitor.Log(
            automaticFallback
                ? message
                : $"Cafe compatibility mode changed to {(enabled ? "ON" : "OFF")}.",
            automaticFallback ? LogLevel.Warn : LogLevel.Info);
        this.ApplyGideonLocation();
    }

    private bool cafeMapRefreshPending;

    private void OnCafeModeTimeChanged(object? sender, TimeChangedEventArgs e)
    {
        this.ScheduleCafeMapRefresh();
    }

    private void ScheduleCafeMapRefresh()
    {
        if (!this.cafeMapRefreshPending)
            return;

        this.cafeMapRefreshPending = false;
        int ticksLeft = 4;
        void ReloadAfterContentPatcher(object? tickSender, UpdateTickedEventArgs tickArgs)
        {
            if (--ticksLeft > 0)
                return;

            this.Helper.Events.GameLoop.UpdateTicked -= ReloadAfterContentPatcher;

            // Re-invalidate after Content Patcher has refreshed its custom-token context.
            this.Helper.GameContent.InvalidateCache("Data/Buildings");
            this.Helper.GameContent.InvalidateCache("Data/Shops");
            this.Helper.GameContent.InvalidateCache("Maps/Saloon");
            this.Helper.GameContent.InvalidateCache("Maps/Town");
            this.Helper.GameContent.InvalidateCache("Maps/Town_spring");
            this.Helper.GameContent.InvalidateCache("Maps/Town_summer");
            this.Helper.GameContent.InvalidateCache("Maps/Town_fall");
            this.Helper.GameContent.InvalidateCache("Maps/Town_winter");
            this.Helper.GameContent.InvalidateCache("Data/Events/Saloon");
            this.Helper.GameContent.InvalidateCache("Characters/Dialogue/BentleyPlayz_Gideon");
            this.Helper.GameContent.InvalidateCache("Characters/Dialogue/Gus");

            GameLocation? currentLocation = Game1.currentLocation;
            if (currentLocation is not null
                && (currentLocation.NameOrUniqueName == "Saloon" || currentLocation.NameOrUniqueName == "Town"))
            {
                currentLocation.reloadMap();
                Game1.addHUDMessage(new HUDMessage(
                    this.cafeCompatibilityMode
                        ? "Vanilla Saloon restored."
                        : "More Drinks counter restored in the Saloon.",
                    2));
            }

            this.ApplyGideonLocation();
            if (!this.CafeModeEnabled && currentLocation?.NameOrUniqueName == "Saloon")
                this.ScheduleSaloonMapValidation(8);
        }

        this.Helper.Events.GameLoop.UpdateTicked += ReloadAfterContentPatcher;
    }

    internal void ValidateSaloonMap()
    {
        if (!Context.IsWorldReady || this.CafeModeEnabled)
            return;

        GameLocation? location = Game1.currentLocation;
        if (location is null || location.NameOrUniqueName != "Saloon")
            return;

        try
        {
            const string sheetId = "z_bentley_more_drinks_station";
            var front = location.Map.GetLayer("Front");
            var buildings = location.Map.GetLayer("Buildings");
            var frontLeft = front.Tiles[16, 18];
            var frontRight = front.Tiles[17, 18];
            var buildingLeft = buildings.Tiles[16, 19];
            var buildingRight = buildings.Tiles[17, 19];

            bool hasCounter = frontLeft is not null
                && frontLeft.TileSheet.Id == sheetId && frontLeft.TileIndex == 0
                && frontRight is not null
                && frontRight.TileSheet.Id == sheetId && frontRight.TileIndex == 1
                && buildingLeft is not null
                && buildingLeft.TileSheet.Id == sheetId && buildingLeft.TileIndex == 2
                && buildingRight is not null
                && buildingRight.TileSheet.Id == sheetId && buildingRight.TileIndex == 3;

            if (hasCounter)
            {
                if (this.saloonConflictDetected)
                {
                    this.saloonConflictDetected = false;
                    this.Helper.Data.WriteSaveData(SaloonConflictKey, "false");
                    this.Monitor.Log("Saloon map validation passed; the previous automatic conflict fallback has been cleared.", LogLevel.Info);
                }
                else
                    this.Monitor.Log("Saloon map validation passed: the complete More Drinks counter overlay is present.", LogLevel.Trace);
                return;
            }

            this.Monitor.Log(
                "Saloon map validation failed: one or more expected More Drinks counter tiles are missing or were replaced. Switching to Cafe/shed mode.",
                LogLevel.Warn);
            this.SetCafeMode(true, automaticFallback: true);
        }
        catch (Exception ex)
        {
            this.Monitor.Log($"Couldn't inspect the loaded Saloon map for the More Drinks counter: {ex}", LogLevel.Warn);
        }
    }

    private void InjectCafeOptionsButton()
    {
        if (Game1.activeClickableMenu is not GameMenu gameMenu || gameMenu.GetCurrentPage() is not OptionsPage page)
            return;
        if (!this.cafeButtonPages.Add(page))
            return;

        page.options.Add(new OptionsButton("Cafe Settings", () =>
        {
            Game1.activeClickableMenu = new CafeAccessMenu(this);
        }));
    }

    internal void ApplyGideonLocation()
    {
        // The shared reconciliation routine keeps Gideon at the Saloon until the
        // Cafe's one-day construction is complete, then moves him into the interior.
        this.ReconcileGideonLocation();
    }

    internal bool CafeExists()
    {
        // Game1 counts matching buildings across every buildable location in the world.
        // Include unfinished buildings so a second blueprint can't be queued during construction.
        return Game1.GetNumberBuildingsConstructed(CafeBuildingId, includeUnderConstruction: true) > 0;
    }

    internal bool CanDeleteCafe
    {
        get
        {
            if (!Context.IsWorldReady)
                return false;
            Building? cafe = Game1.getFarm().buildings.FirstOrDefault(
                building => building.buildingType.Value == CafeBuildingId);
            return cafe is not null
                && cafe.daysOfConstructionLeft.Value <= 0
                && cafe.daysUntilUpgrade.Value <= 0;
        }
    }

    internal void OpenCafeDeleteConfirmation(CafeAccessMenu parent)
    {
        if (!Context.IsWorldReady)
            return;

        Farm farm = Game1.getFarm();
        Building? cafe = farm.buildings.FirstOrDefault(
            building => building.buildingType.Value == CafeBuildingId);
        if (cafe is null)
        {
            Game1.addHUDMessage(new HUDMessage("There is no More Drinks Cafe on this farm.", 3));
            Game1.playSound("cancel");
            return;
        }
        if (cafe.daysOfConstructionLeft.Value > 0 || cafe.daysUntilUpgrade.Value > 0)
        {
            Game1.addHUDMessage(new HUDMessage("The Cafe must finish construction and upgrades before Robin can demolish it.", 3));
            Game1.playSound("cancel");
            return;
        }

        // Robin's published schedule: Tuesday exercise (unless raining), Summer 18 clinic,
        // farm construction days, festivals/other schedule overrides, and shop hours.
        // Each season has 28 days (exactly four weeks), and Spring 1 is Monday.
        // This derives Monday=0 through Sunday=6 without relying on a nonexistent Game1 field.
        int seasonOffset = Game1.currentSeason switch
        {
            "spring" => 0,
            "summer" => 28,
            "fall" => 56,
            "winter" => 84,
            _ => 0
        };
        int weekday = (seasonOffset + Game1.dayOfMonth - 1) % 7;
        bool isTuesday = weekday == 1;
        bool isFriday = weekday == 4;
        bool isSummer18 = Game1.currentSeason == "summer" && Game1.dayOfMonth == 18;
        NPC? robin = Game1.getCharacterFromName("Robin");
        bool robinAtCarpenterShop = robin is not null
            && robin.currentLocation?.NameOrUniqueName == "ScienceHouse";
        int shopClosingTime = isFriday ? 1600 : 1700;

        if ((isTuesday && !Game1.isRaining)
            || isSummer18
            || !robinAtCarpenterShop
            || Game1.timeOfDay < 900
            || Game1.timeOfDay >= shopClosingTime)
        {
            Game1.addHUDMessage(new HUDMessage(
                "Robin is not at her shop at this time. Please try again later.",
                3));
            Game1.playSound("cancel");
            this.Monitor.Log(
                $"Blocked the Cafe demolition shortcut because Robin is unavailable. Season={Game1.currentSeason}, day={Game1.dayOfMonth}, weekday={weekday}, time={Game1.timeOfDay}.",
                LogLevel.Info);
            return;
        }

        // Always arrive at the fixed public shop entrance tile. Never use Robin's
        // live position or a fallback tile, which could place the player in her bedroom.
        const string destinationName = "ScienceHouse";
        const int destinationX = 8;
        const int destinationY = 20;

        // The mod must never remove the building itself. Send the player to Robin;
        // vanilla's CarpenterMenu is the safe, supported way to demolish buildings.
        Game1.activeClickableMenu = null;
        Game1.warpFarmer(destinationName, destinationX, destinationY, false);
        Game1.addHUDMessage(new HUDMessage(
            "At Robin's Carpenter Shop: if Robin is there, use her construction menu to demolish the Cafe. This mod will not delete it automatically.",
            2));
        this.Monitor.Log("Sent the player to Robin's Carpenter Shop to demolish the Cafe through the vanilla CarpenterMenu. No automatic deletion was performed.", LogLevel.Info);
    }

    internal void OpenCafeBuilding(CafeAccessMenu parent)
    {
        if (!this.CafeModeEnabled)
        {
            Game1.addHUDMessage(new HUDMessage("Turn Saloon Compatibility OFF to enable Cafe building.", 3));
            Game1.playSound("cancel");
            return;
        }

        if (this.CafeExists())
        {
            Game1.addHUDMessage(new HUDMessage("Only one More Drinks Cafe can exist in the world.", 3));
            Game1.playSound("cancel");
            return;
        }

        // CarpenterMenu's placement flow assumes the player will return to the location
        // from which this menu was opened. Save that exact location and tile so placement
        // launched from the Options page can't strand the player in Robin's map/void.
        string returnLocation = Game1.currentLocation.NameOrUniqueName;
        int returnTileX = (int)(Game1.player.Position.X / 64f);
        int returnTileY = (int)(Game1.player.Position.Y / 64f);

        var menu = new CafePlacementMenu(this, Game1.builder_robin, Game1.getFarm());
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
        var blueprintsField = typeof(CarpenterMenu).GetField("blueprints", flags);
        var blueprintIndexField = typeof(CarpenterMenu).GetField("currentBlueprintIndex", flags);
        var blueprints = blueprintsField?.GetValue(menu) as System.Collections.IList;
        if (blueprints is null || blueprintIndexField is null)
        {
            this.Monitor.Log("The game's CarpenterMenu blueprint fields weren't found; cannot preselect the Cafe safely.", LogLevel.Error);
            return;
        }

        int cafeIndex = -1;
        for (int i = 0; i < blueprints.Count; i++)
        {
            object? blueprint = blueprints[i];
            if (blueprint is null)
                continue;
            object? id = blueprint.GetType().GetProperty("Id", flags)?.GetValue(blueprint)
                ?? blueprint.GetType().GetField("id", flags)?.GetValue(blueprint);
            if (string.Equals(Convert.ToString(id), CafeBuildingId, StringComparison.OrdinalIgnoreCase))
            {
                cafeIndex = i;
                break;
            }
        }

        if (cafeIndex < 0)
        {
            this.Monitor.Log("The Cafe blueprint wasn't registered in Robin's CarpenterMenu. Check Content Patcher's Data/Buildings load.", LogLevel.Error);
            return;
        }

        blueprintIndexField.SetValue(menu, cafeIndex);
        typeof(CarpenterMenu).GetMethod("setNewActiveBlueprint", flags)?.Invoke(menu, null);
        // The custom menu owns the placement click, so vanilla never queues its delayed return-to-Robin callback.
        this.BeginCafePlacement(menu, parent, returnLocation, returnTileX, returnTileY);

        // Keep the familiar CarpenterMenu UI and blueprint selection, with custom placement completion.
        Game1.activeClickableMenu = menu;
    }

    internal void OpenCafeMove(CafeAccessMenu parent)
    {
        if (!this.CafeModeEnabled)
        {
            Game1.addHUDMessage(new HUDMessage("Turn Saloon Compatibility OFF to enable Cafe moving.", 3));
            Game1.playSound("cancel");
            return;
        }

        Farm farm = Game1.getFarm();
        Building? cafe = farm.buildings.FirstOrDefault(building => building.buildingType.Value == CafeBuildingId);
        if (cafe is null)
        {
            Game1.addHUDMessage(new HUDMessage("Build the More Drinks Cafe before moving it.", 3));
            Game1.playSound("cancel");
            return;
        }
        if ((int)cafe.daysOfConstructionLeft.Value > 0 || (int)cafe.daysUntilUpgrade.Value > 0)
        {
            Game1.addHUDMessage(new HUDMessage("The Cafe must finish construction before it can be moved.", 3));
            Game1.playSound("cancel");
            return;
        }

        string returnLocation = Game1.currentLocation.NameOrUniqueName;
        int returnTileX = (int)(Game1.player.Position.X / 64f);
        int returnTileY = (int)(Game1.player.Position.Y / 64f);
        var menu = new CafeMoveMenu(cafe);
        if (!menu.ReadyToMove)
        {
            this.Monitor.Log("Could not initialize the Cafe-only building move menu; the original building was left untouched.", LogLevel.Error);
            Game1.addHUDMessage(new HUDMessage("Couldn't open the Cafe move tool. Check the SMAPI log.", 3));
            return;
        }

        this.BeginCafePlacement(menu, parent, returnLocation, returnTileX, returnTileY);
        Game1.activeClickableMenu = menu;
        Game1.globalFadeToBlack(menu.setUpForBuildingPlacement);
        Game1.playSound("smallSelect");
    }

}

internal sealed class CafeAccessMenu : IClickableMenu
{
    private int horizontalPadding = 24;
    private const int ButtonHeight = 46;
    private const string Description = "ON keeps the Saloon active with the drinks counter. Turn this OFF to enable the buildable Cafe, its placement and moving options, and the Cafe storyline.";
    private const string Footer = "The Cafe takes one in-game day to build. Use Delete Cafe to visit Robin; demolish it through her construction menu.";

    private readonly ModEntry mod;
    private readonly ClickableComponent toggleButton;
    private readonly ClickableComponent buildButton;
    private readonly ClickableComponent moveButton;
    private readonly ClickableComponent deleteButton;
    private string[] descriptionLines = Array.Empty<string>();
    private string[] footerLines = Array.Empty<string>();
    private int textLeft;
    private int textWidth;
    private int titleTop;
    private int descriptionTop;
    private int footerTop;

    public CafeAccessMenu(ModEntry mod)
        : base(0, 0, 800, 400, showUpperRightCloseButton: true)
    {
        this.mod = mod;
        this.toggleButton = new ClickableComponent(Rectangle.Empty, "cafe-toggle", "Saloon Compatibility")
        {
            myID = 100,
            downNeighborID = 101,
            upNeighborID = IClickableMenu.upperRightCloseButton_ID,
            tryDefaultIfNoDownNeighborExists = true
        };
        this.buildButton = new ClickableComponent(Rectangle.Empty, "cafe-build", "Build Cafe")
        {
            myID = 101,
            upNeighborID = 100,
            downNeighborID = 102,
            tryDefaultIfNoDownNeighborExists = true
        };
        this.moveButton = new ClickableComponent(Rectangle.Empty, "cafe-move", "Move Cafe")
        {
            myID = 102,
            upNeighborID = 101,
            downNeighborID = 103,
            tryDefaultIfNoDownNeighborExists = true
        };
        this.deleteButton = new ClickableComponent(Rectangle.Empty, "cafe-delete", "Delete Cafe")
        {
            myID = 103,
            upNeighborID = 102,
            downNeighborID = -1,
            tryDefaultIfNoDownNeighborExists = true
        };

        this.LayoutMenu();
        this.populateClickableComponentList();
        if (Game1.options.SnappyMenus)
            this.snapToDefaultClickableComponent();
    }

    private void LayoutMenu()
    {
        int availableWidth = Math.Max(240, Game1.uiViewport.Width - 40);
        this.width = Math.Min(1000, availableWidth);
        this.horizontalPadding = Math.Clamp(this.width / 16, 16, 48);
        this.textWidth = Math.Max(160, this.width - this.horizontalPadding * 2);
        this.textLeft = this.xPositionOnScreen + this.horizontalPadding;

        this.descriptionLines = Game1.parseText(Description, Game1.smallFont, this.textWidth)
            .Split(new[] { '\n' }, StringSplitOptions.None);
        this.footerLines = Game1.parseText(Footer, Game1.smallFont, this.textWidth)
            .Split(new[] { '\n' }, StringSplitOptions.None);

        int titleHeight = (int)Math.Ceiling(Game1.dialogueFont.MeasureString("Cafe Settings").Y);
        int descriptionHeight = this.descriptionLines.Length * Game1.smallFont.LineSpacing;
        int footerHeight = this.footerLines.Length * Game1.smallFont.LineSpacing;

        const int topPadding = 20;
        const int bottomPadding = 20;
        const int titleGap = 8;
        const int descriptionGap = 10;
        const int buttonGap = 8;
        const int footerGap = 10;

        int requiredHeight = topPadding + titleHeight + titleGap
            + descriptionHeight + descriptionGap
            + ButtonHeight + buttonGap
            + ButtonHeight + buttonGap
            + ButtonHeight + buttonGap
            + ButtonHeight + footerGap
            + footerHeight + bottomPadding;

        int maxHeight = Math.Max(240, Game1.uiViewport.Height - 24);
        this.height = Math.Min(requiredHeight, maxHeight);

        Vector2 position = Utility.getTopLeftPositionForCenteringOnScreen(this.width, this.height);
        this.xPositionOnScreen = (int)position.X;
        this.yPositionOnScreen = (int)position.Y;
        this.textLeft = this.xPositionOnScreen + this.horizontalPadding;

        int y = this.yPositionOnScreen + topPadding;
        this.titleTop = y;
        y += titleHeight + titleGap;
        this.descriptionTop = y;
        y += descriptionHeight + descriptionGap;

        int buttonWidth = Math.Max(160, this.width - this.horizontalPadding * 2);
        this.toggleButton.bounds = new Rectangle(this.xPositionOnScreen + (this.width - buttonWidth) / 2, y, buttonWidth, ButtonHeight);
        y += ButtonHeight + buttonGap;
        this.buildButton.bounds = new Rectangle(this.xPositionOnScreen + (this.width - buttonWidth) / 2, y, buttonWidth, ButtonHeight);
        y += ButtonHeight + buttonGap;
        this.moveButton.bounds = new Rectangle(this.xPositionOnScreen + (this.width - buttonWidth) / 2, y, buttonWidth, ButtonHeight);
        y += ButtonHeight + buttonGap;
        this.deleteButton.bounds = new Rectangle(this.xPositionOnScreen + (this.width - buttonWidth) / 2, y, buttonWidth, ButtonHeight);
        y += ButtonHeight + footerGap;
        this.footerTop = y;

        this.upperRightCloseButton.bounds = new Rectangle(
            this.xPositionOnScreen + this.width - 36,
            this.yPositionOnScreen - 8,
            48,
            48
        );
        this.toggleButton.leftNeighborID = -1;
        this.toggleButton.rightNeighborID = -1;
        this.buildButton.leftNeighborID = -1;
        this.buildButton.rightNeighborID = -1;
        this.moveButton.leftNeighborID = -1;
        this.moveButton.rightNeighborID = -1;
        this.deleteButton.leftNeighborID = -1;
        this.deleteButton.rightNeighborID = -1;
        this.upperRightCloseButton.downNeighborID = this.toggleButton.myID;
        this.populateClickableComponentList();
    }

    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
    {
        base.gameWindowSizeChanged(oldBounds, newBounds);
        this.LayoutMenu();
        if (Game1.options.SnappyMenus)
            this.snapToDefaultClickableComponent();
    }

    public override void snapToDefaultClickableComponent()
    {
        this.currentlySnappedComponent = this.toggleButton;
    }

    public override bool readyToClose() => true;

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        base.receiveLeftClick(x, y, playSound);
        if (Game1.activeClickableMenu != this)
            return;

        if (this.toggleButton.containsPoint(x, y))
        {
            this.mod.SetCafeMode(!this.mod.CafeModeEnabled);
            Game1.playSound("drumkit6");
            return;
        }

        if (this.buildButton.containsPoint(x, y))
        {
            this.mod.OpenCafeBuilding(this);
            return;
        }

        if (this.moveButton.containsPoint(x, y))
        {
            this.mod.OpenCafeMove(this);
            return;
        }
        if (this.deleteButton.containsPoint(x, y))
        {
            this.mod.OpenCafeDeleteConfirmation(this);
            return;
        }
    }

    public override void receiveKeyPress(Keys key)
    {
        base.receiveKeyPress(key);
    }

    public override void receiveGamePadButton(Buttons button)
    {
        if (button == Buttons.B && this.readyToClose())
        {
            this.exitThisMenu();
            return;
        }

        base.receiveGamePadButton(button);
    }

    public override void performHoverAction(int x, int y)
    {
        base.performHoverAction(x, y);
    }

    private static void DrawWrappedLines(SpriteBatch b, string[] lines, int x, int y, SpriteFont font)
    {
        foreach (string line in lines)
        {
            b.DrawString(font, line, new Vector2(x, y), Game1.textColor);
            y += font.LineSpacing;
        }
    }

    public override void draw(SpriteBatch b)
    {
        b.Draw(Game1.fadeToBlackRect, Game1.graphics.GraphicsDevice.Viewport.Bounds, Color.Black * 0.6f);
        // Draw the panel at exactly this menu's bounds so the title and text sit inside it.
        IClickableMenu.drawTextureBox(b, this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height, Color.White);

        string title = "Cafe Settings";
        float titleWidth = Game1.dialogueFont.MeasureString(title).X;
        b.DrawString(
            Game1.dialogueFont,
            title,
            new Vector2(this.xPositionOnScreen + (this.width - titleWidth) / 2f, this.titleTop),
            Game1.textColor
        );

        DrawWrappedLines(b, this.descriptionLines, this.textLeft, this.descriptionTop, Game1.smallFont);

        IClickableMenu.drawTextureBox(b, this.toggleButton.bounds.X, this.toggleButton.bounds.Y, this.toggleButton.bounds.Width, this.toggleButton.bounds.Height, Color.White);
        string toggleLabel = "Saloon Compatibility: " + (this.mod.CafeModeEnabled ? "OFF" : "ON");
        float toggleWidth = Game1.smallFont.MeasureString(toggleLabel).X;
        b.DrawString(
            Game1.smallFont,
            toggleLabel,
            new Vector2(this.toggleButton.bounds.Center.X - toggleWidth / 2f, this.toggleButton.bounds.Y + (ButtonHeight - Game1.smallFont.LineSpacing) / 2f),
            Game1.textColor
        );

        IClickableMenu.drawTextureBox(b, this.buildButton.bounds.X, this.buildButton.bounds.Y, this.buildButton.bounds.Width, this.buildButton.bounds.Height, Color.White);
        string buildLabel = "Build Cafe";
        float buildWidth = Game1.smallFont.MeasureString(buildLabel).X;
        b.DrawString(
            Game1.smallFont,
            buildLabel,
            new Vector2(this.buildButton.bounds.Center.X - buildWidth / 2f, this.buildButton.bounds.Y + (ButtonHeight - Game1.smallFont.LineSpacing) / 2f),
            Game1.textColor
        );

        IClickableMenu.drawTextureBox(b, this.moveButton.bounds.X, this.moveButton.bounds.Y, this.moveButton.bounds.Width, this.moveButton.bounds.Height, Color.White);
        string moveLabel = "Move Cafe";
        float moveWidth = Game1.smallFont.MeasureString(moveLabel).X;
        Color moveColor = this.mod.CafeExists() ? Game1.textColor : Color.Gray;
        b.DrawString(
            Game1.smallFont,
            moveLabel,
            new Vector2(this.moveButton.bounds.Center.X - moveWidth / 2f, this.moveButton.bounds.Y + (ButtonHeight - Game1.smallFont.LineSpacing) / 2f),
            moveColor
        );

        IClickableMenu.drawTextureBox(b, this.deleteButton.bounds.X, this.deleteButton.bounds.Y, this.deleteButton.bounds.Width, this.deleteButton.bounds.Height, Color.White);
        string deleteLabel = "Delete Cafe";
        float deleteWidth = Game1.smallFont.MeasureString(deleteLabel).X;
        Color deleteColor = this.mod.CanDeleteCafe ? Game1.textColor : Color.Gray;
        b.DrawString(
            Game1.smallFont,
            deleteLabel,
            new Vector2(this.deleteButton.bounds.Center.X - deleteWidth / 2f, this.deleteButton.bounds.Y + (ButtonHeight - Game1.smallFont.LineSpacing) / 2f),
            deleteColor
        );

        DrawWrappedLines(b, this.footerLines, this.textLeft, this.footerTop, Game1.smallFont);

        base.draw(b);
        this.drawMouse(b);
    }
}

internal sealed partial class ModEntry
{
    internal bool CafeModeEnabled => this.cafeCompatibilityMode;
}
