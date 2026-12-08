using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewValley;
using StardewValley.Menus;

namespace BentleyPlayz.FastFoodUsefulStuff.Smapi.Announcement;

/// <summary>Welcome / update screen: one page at a time, big Back and Next buttons, no scrolling.</summary>
internal sealed class AnnouncementMenu : IClickableMenu
{
    private readonly record struct Line(string Text, bool Heading);

    private readonly string farmerName;
    private readonly Action onContinue;
    private readonly List<List<Line>> pages = new();
    private readonly ClickableComponent back = new(Rectangle.Empty, "Back") { myID = 1001, rightNeighborID = 1000 };
    private readonly ClickableComponent next = new(Rectangle.Empty, "Next") { myID = 1000, leftNeighborID = 1001 };
    private int page;
    private bool dismissed;

    public AnnouncementMenu(string farmerName, Action onContinue)
        : base(0, 0, 0, 0, false)
    {
        this.farmerName = string.IsNullOrWhiteSpace(farmerName) ? "Farmer" : farmerName;
        this.onContinue = onContinue;
        this.Layout();
        if (Game1.options.SnappyMenus)
            this.snapToDefaultClickableComponent();
    }

    private static int LineHeight(bool heading) => (heading ? Game1.dialogueFont : Game1.smallFont).LineSpacing + 4;

    private void Layout()
    {
        this.width = Math.Min(Game1.uiViewport.Width - 32, 880);
        this.height = Math.Min(Game1.uiViewport.Height - 32, 640);
        this.xPositionOnScreen = (Game1.uiViewport.Width - this.width) / 2;
        this.yPositionOnScreen = (Game1.uiViewport.Height - this.height) / 2;
        int buttonWidth = Math.Min(240, (this.width - 96) / 2);
        int buttonY = this.yPositionOnScreen + this.height - 100;
        this.back.bounds = new Rectangle(this.xPositionOnScreen + 32, buttonY, buttonWidth, 72);
        this.next.bounds = new Rectangle(this.xPositionOnScreen + this.width - 32 - buttonWidth, buttonY, buttonWidth, 72);
        this.allClickableComponents = new List<ClickableComponent> { this.back, this.next };

        int space = Math.Max(80, this.height - 240);
        int used = 0;
        this.pages.Clear();
        List<Line> current = new();
        foreach (AnnouncementContent.Block block in AnnouncementContent.GetBlocks(this.farmerName))
        {
            SpriteFont font = block.Heading ? Game1.dialogueFont : Game1.smallFont;
            // Start a new page rather than leaving a heading alone at the bottom.
            if (block.Heading && used > space * 2 / 3)
            {
                this.pages.Add(current);
                current = new();
                used = 0;
            }
            foreach (string text in Game1.parseText(block.Text, font, this.width - 112).Split('\n'))
            {
                if (used + LineHeight(block.Heading) > space && current.Count > 0)
                {
                    this.pages.Add(current);
                    current = new();
                    used = 0;
                }
                current.Add(new Line(text, block.Heading));
                used += LineHeight(block.Heading);
            }
            current.Add(new Line("", false));
            used += LineHeight(false);
        }
        if (current.Exists(l => l.Text.Length > 0) || this.pages.Count == 0)
            this.pages.Add(current);
        this.page = Math.Clamp(this.page, 0, this.pages.Count - 1);
    }

    public override bool readyToClose() => false;

    public override void snapToDefaultClickableComponent()
    {
        this.currentlySnappedComponent = this.next;
        this.snapCursorToCurrentSnappedComponent();
    }

    public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds) => this.Layout();

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        if (this.next.containsPoint(x, y))
            this.Forward();
        else if (this.back.containsPoint(x, y))
            this.Backward();
    }

    public override void receiveRightClick(int x, int y, bool playSound = true) { }

    public override void receiveKeyPress(Keys key)
    {
        if (key == Keys.Enter || key == Keys.Space || key == Keys.Right)
            this.Forward();
        else if (key == Keys.Left)
            this.Backward();
        else if (key == Keys.Escape)
            this.Dismiss();
    }

    public override void receiveGamePadButton(Buttons b)
    {
        if (b == Buttons.A)
        {
            if (this.currentlySnappedComponent == this.back)
                this.Backward();
            else
                this.Forward();
        }
        else if (b == Buttons.B)
            this.Dismiss();
    }

    private void Forward()
    {
        if (this.page >= this.pages.Count - 1)
        {
            this.Dismiss();
            return;
        }
        this.page++;
        Game1.playSound("shwip");
    }

    private void Backward()
    {
        if (this.page == 0)
            return;
        this.page--;
        Game1.playSound("shwip");
    }

    private void Dismiss()
    {
        if (this.dismissed)
            return;
        this.dismissed = true;
        Game1.playSound("bigDeSelect");
        this.exitThisMenu(false);
        this.onContinue();
    }

    public override void draw(SpriteBatch b)
    {
        b.Draw(Game1.fadeToBlackRect, new Rectangle(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height), Color.Black * 0.65f);
        Game1.drawDialogueBox(this.xPositionOnScreen, this.yPositionOnScreen - 64, this.width, this.height + 64, false, true);

        // Red title banner.
        Rectangle banner = new(this.xPositionOnScreen + 36, this.yPositionOnScreen + 40, this.width - 72, 64);
        b.Draw(Game1.staminaRect, banner, new Color(150, 32, 40));
        const string title = "Bentley's Fast Food";
        Vector2 size = Game1.dialogueFont.MeasureString(title);
        b.DrawString(Game1.dialogueFont, title, new Vector2(banner.Center.X - size.X / 2f, banner.Center.Y - size.Y / 2f), Color.White);

        int y = banner.Bottom + 16;
        foreach (Line line in this.pages[this.page])
        {
            Utility.drawTextWithShadow(b, line.Text, line.Heading ? Game1.dialogueFont : Game1.smallFont, new Vector2(this.xPositionOnScreen + 56, y), Game1.textColor);
            y += LineHeight(line.Heading);
        }

        if (this.page > 0)
            DrawButton(b, this.back.bounds, "Back");
        DrawButton(b, this.next.bounds, this.page >= this.pages.Count - 1 ? "Let's go!" : "Next");

        string count = $"{this.page + 1} / {this.pages.Count}";
        Vector2 countSize = Game1.smallFont.MeasureString(count);
        Utility.drawTextWithShadow(b, count, Game1.smallFont, new Vector2(this.xPositionOnScreen + (this.width - countSize.X) / 2f, this.next.bounds.Center.Y - countSize.Y / 2f), Game1.textColor);
        this.drawMouse(b);
    }

    private static void DrawButton(SpriteBatch b, Rectangle r, string label)
    {
        IClickableMenu.drawTextureBox(b, Game1.mouseCursors, new Rectangle(432, 439, 9, 9), r.X, r.Y, r.Width, r.Height, Color.White, 4f, false);
        Vector2 size = Game1.dialogueFont.MeasureString(label);
        Utility.drawTextWithShadow(b, label, Game1.dialogueFont, new Vector2(r.Center.X - size.X / 2f, r.Center.Y - size.Y / 2f), Game1.textColor);
    }
}
