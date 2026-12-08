using System;
using Leclair.Stardew.BetterGameMenu;
using StardewModdingAPI;
using StardewValley;
using StardewValley.BellsAndWhistles;
using StardewValley.Menus;

namespace BentleyPlayz.FastFoodUsefulStuff.Smapi;

internal sealed partial class ModEntry
{
    private const string BetterGameMenuId = "leclair.bettergamemenu";
    private const string RestaurantTabId = "BentleyPlayz.FastFoodUsefulStuff.Restaurant";
    private IBetterGameMenuApi? betterGameMenuApi;
    private bool betterGameMenuTabRegistered;

    private void RegisterBetterGameMenuIntegration()
    {
        if (!this.Helper.ModRegistry.IsLoaded(BetterGameMenuId))
        {
            this.Monitor.Log("Better Game Menu isn't loaded; Bentley's Fast Food Settings will use the vanilla Options page.", LogLevel.Info);
            return;
        }

        try
        {
            this.betterGameMenuApi = this.Helper.ModRegistry.GetApi<IBetterGameMenuApi>(BetterGameMenuId);
            if (this.betterGameMenuApi is null)
            {
                this.Monitor.Log("Better Game Menu is loaded, but its API isn't available. Falling back to vanilla Options.", LogLevel.Warn);
                return;
            }

            this.betterGameMenuApi.RegisterTab(
                id: RestaurantTabId,
                order: 175,
                getDisplayName: () => "Bentley's Fast Food",
                getIcon: () => (
                    new IBetterGameMenuApi.DrawDelegate((batch, bounds) =>
                        SpriteText.drawString(batch, "B", bounds.X + 4, bounds.Y + 2)),
                    false
                ),
                priority: 100,
                getPageInstance: menu => new RestaurantBetterGameMenuPage(
                    this,
                    menu,
                    menu.xPositionOnScreen,
                    menu.yPositionOnScreen,
                    menu.width,
                    menu.height
                )
            );

            this.betterGameMenuTabRegistered = true;
            this.Monitor.Log("Registered Bentley's Fast Food Settings in Better Game Menu. Vanilla Options injection is disabled to prevent duplicates.", LogLevel.Info);
        }
        catch (Exception ex)
        {
            this.betterGameMenuApi = null;
            this.betterGameMenuTabRegistered = false;
            this.Monitor.Log($"Couldn't register Bentley's Fast Food with Better Game Menu; using vanilla Options instead. {ex}", LogLevel.Warn);
        }
    }
}
