using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.BellsAndWhistles;
using StardewValley.Menus;

namespace BentleyPlayz.FastFoodUsefulStuff.Smapi;

internal sealed class RestaurantBetterGameMenuPage : IClickableMenu
{
    private const int ButtonHeight = 48;
    private readonly ModEntry mod;
    private readonly IClickableMenu parentMenu;
    private readonly ClickableComponent toggle;
    private readonly ClickableComponent build;
    private readonly ClickableComponent move;
    private readonly ClickableComponent delete;
    private bool hoveringToggle, hoveringBuild, hoveringMove, hoveringDelete;

    public RestaurantBetterGameMenuPage(ModEntry mod, IClickableMenu parentMenu, int x, int y, int width, int height)
        : base(x, y, width, height)
    {
        this.mod = mod;
        this.parentMenu = parentMenu;
        this.toggle = new ClickableComponent(Rectangle.Empty, "mode") { myID = 100, downNeighborID = 101 };
        this.build = new ClickableComponent(Rectangle.Empty, "build") { myID = 101, upNeighborID = 100, downNeighborID = 102 };
        this.move = new ClickableComponent(Rectangle.Empty, "move") { myID = 102, upNeighborID = 101, downNeighborID = 103 };
        this.delete = new ClickableComponent(Rectangle.Empty, "delete") { myID = 103, upNeighborID = 102 };
        this.Layout();
        this.populateClickableComponentList();
        if (Game1.options.SnappyMenus)
            this.snapToDefaultClickableComponent();
    }

    private void Layout()
    {
        int margin = 32;
        int availableWidth = Math.Max(160, this.width - margin * 2);
        int buttonWidth = Math.Min(520, availableWidth);
        int x = this.xPositionOnScreen + (this.width - buttonWidth) / 2;
        int gap = 8;
        int top = this.yPositionOnScreen + Math.Min(142, Math.Max(88, this.height / 4));
        int usableHeight = Math.Max(4 * ButtonHeight + 3 * gap, this.height - (top - this.yPositionOnScreen) - 28);
        int h = Math.Min(ButtonHeight, Math.Max(38, (usableHeight - 3 * gap) / 4));
        this.toggle.bounds = new Rectangle(x, top, buttonWidth, h);
        this.build.bounds = new Rectangle(x, top + h + gap, buttonWidth, h);
        this.move.bounds = new Rectangle(x, top + (h + gap) * 2, buttonWidth, h);
        this.delete.bounds = new Rectangle(x, top + (h + gap) * 3, buttonWidth, h);
        this.allClickableComponents = new System.Collections.Generic.List<ClickableComponent>
        {
            this.toggle, this.build, this.move, this.delete
        };
    }

    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
    {
        base.gameWindowSizeChanged(oldBounds, newBounds);
        this.Layout();
    }

    public override void snapToDefaultClickableComponent()
    {
        this.currentlySnappedComponent = this.toggle;
        this.snapCursorToCurrentSnappedComponent();
    }

    public override void performHoverAction(int x, int y)
    {
        this.hoveringToggle = this.toggle.containsPoint(x, y);
        this.hoveringBuild = this.build.containsPoint(x, y);
        this.hoveringMove = this.move.containsPoint(x, y);
        this.hoveringDelete = this.delete.containsPoint(x, y);
        base.performHoverAction(x, y);
    }

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        if (this.toggle.containsPoint(x, y))
        {
            this.mod.SetFarmPlacementMode(!this.mod.FarmPlacementMode);
            Game1.playSound("drumkit6");
        }
        else if (this.build.containsPoint(x, y))
        {
            this.mod.OpenRestaurantBuilding(this.parentMenu);
        }
        else if (this.move.containsPoint(x, y))
        {
            this.mod.OpenRestaurantMove(this.parentMenu);
        }
        else if (this.delete.containsPoint(x, y))
        {
            this.mod.OpenRestaurantDelete(this.parentMenu);
        }
    }

    public override void receiveKeyPress(Keys key)
    {
        if (key == Keys.Enter || key == Keys.Space)
        {
            ClickableComponent? selected = this.currentlySnappedComponent;
            if (selected is not null)
                this.receiveLeftClick(selected.bounds.Center.X, selected.bounds.Center.Y);
        }
        else
        {
            base.receiveKeyPress(key);
        }
    }

    public override void receiveGamePadButton(Buttons button)
    {
        if (button == Buttons.A)
        {
            ClickableComponent? selected = this.currentlySnappedComponent;
            if (selected is not null)
                this.receiveLeftClick(selected.bounds.Center.X, selected.bounds.Center.Y);
            return;
        }

        if (button != Buttons.B)
            base.receiveGamePadButton(button);
    }

    public override void draw(SpriteBatch b)
    {
        IClickableMenu.drawTextureBox(b, this.xPositionOnScreen, this.yPositionOnScreen, this.width, this.height, Color.White);
        SpriteText.drawString(b, "BENTLEY'S FAST FOOD", this.xPositionOnScreen + 32, this.yPositionOnScreen + 36);

        string description = this.mod.FarmPlacementMode
            ? "Farm Placement Mode is ON. Build or move the restaurant on your farm."
            : "Automatic mode keeps the restaurant at the Bus Stop. If another mod conflicts with that space, enable Farm Placement Mode.";
        int textY = this.yPositionOnScreen + 88;
        foreach (string line in Game1.parseText(description, Game1.smallFont, Math.Max(120, this.width - 72)).Split('\n'))
        {
            Utility.drawTextWithShadow(b, line, Game1.smallFont, new Vector2(this.xPositionOnScreen + 36, textY), Game1.textColor);
            textY += Game1.smallFont.LineSpacing;
        }

        DrawButton(b, this.toggle, "Farm Placement Mode: " + (this.mod.FarmPlacementMode ? "ON" : "OFF"), this.hoveringToggle, Game1.textColor);
        DrawButton(b, this.build, "Build Restaurant", this.hoveringBuild,
            (!this.mod.FarmPlacementMode || this.mod.RestaurantExists()) ? Color.Gray : Game1.textColor);
        DrawButton(b, this.move, "Move Restaurant", this.hoveringMove,
            (!this.mod.FarmPlacementMode || !this.mod.RestaurantExists()) ? Color.Gray : Game1.textColor);
        DrawButton(b, this.delete, "Delete Restaurant", this.hoveringDelete,
            (!this.mod.FarmPlacementMode || !this.mod.CanDeleteRestaurant) ? Color.Gray : Game1.textColor);
        this.drawMouse(b);
    }

    private static void DrawButton(SpriteBatch b, ClickableComponent component, string label, bool hovering, Color textColor)
    {
        IClickableMenu.drawTextureBox(b, component.bounds.X, component.bounds.Y, component.bounds.Width, component.bounds.Height,
            hovering ? Color.Wheat : Color.White);
        Vector2 size = Game1.smallFont.MeasureString(label);
        b.DrawString(Game1.smallFont, label,
            new Vector2(component.bounds.Center.X - size.X / 2f, component.bounds.Center.Y - size.Y / 2f),
            textColor);
    }
}
