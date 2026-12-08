#nullable enable

using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley.Menus;

namespace Leclair.Stardew.BetterGameMenu;

// Minimal copy of the public API contract. Better Game Menu remains optional;
// its assembly is not bundled or referenced by this mod.
public interface IBetterGameMenuApi
{
    public delegate void DrawDelegate(SpriteBatch batch, Rectangle bounds);

    void RegisterTab(
        string id,
        int order,
        Func<string> getDisplayName,
        Func<(DrawDelegate DrawMethod, bool DrawBackground)> getIcon,
        int priority,
        Func<IClickableMenu, IClickableMenu> getPageInstance,
        Func<DrawDelegate?>? getDecoration = null,
        Func<bool>? getTabVisible = null,
        Func<bool>? getMenuInvisible = null,
        Func<int, int>? getWidth = null,
        Func<int, int>? getHeight = null,
        Func<(IClickableMenu Menu, IClickableMenu OldPage), IClickableMenu?>? onResize = null,
        Action<IClickableMenu>? onClose = null
    );
}
