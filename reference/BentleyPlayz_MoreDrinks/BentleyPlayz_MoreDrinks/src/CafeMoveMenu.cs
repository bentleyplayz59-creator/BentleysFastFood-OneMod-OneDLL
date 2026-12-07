using System.Reflection;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.Menus;

namespace BentleyPlayz.MoreDrinks;

/// <summary>
/// Runs the vanilla CarpenterMenu move-placement flow with the Cafe preselected.
/// The user never enters vanilla's building picker, so another building cannot be selected.
/// </summary>
internal sealed class CafeMoveMenu : CarpenterMenu
{
    private static readonly BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly FieldInfo? MovingField = typeof(CarpenterMenu).GetField("moving", Flags);
    private static readonly FieldInfo? BuildingToMoveField = typeof(CarpenterMenu).GetField("buildingToMove", Flags);

    private readonly Building cafe;
    public bool ReadyToMove { get; }

    public CafeMoveMenu(Building cafe)
        : base(Game1.builder_robin, Game1.getFarm())
    {
        this.cafe = cafe;
        if (MovingField is null || BuildingToMoveField is null)
            return;

        BuildingToMoveField.SetValue(this, cafe);
        MovingField.SetValue(this, true);
        cafe.isMoving = true;
        this.ReadyToMove = true;
    }

    public override void receiveLeftClick(int x, int y, bool playSound = true)
    {
        if (this.freeze)
            return;

        // Unlike vanilla's move picker, allow a safe cancel before the Cafe is moved.
        if (this.cancelButton.containsPoint(x, y))
        {
            this.cafe.isMoving = false;
            BuildingToMoveField?.SetValue(this, null);
            MovingField?.SetValue(this, false);
            Game1.playSound("smallSelect");
            this.exitThisMenu();
            return;
        }

        base.receiveLeftClick(x, y, playSound);

        // Vanilla clears buildingToMove only after a successful placement. Close immediately
        // then, preventing its next click from selecting any other farm building.
        bool moveCompleted = BuildingToMoveField?.GetValue(this) is null && !this.cafe.isMoving;

        if (moveCompleted)
        {
            this.freeze = true;
            DelayedAction.functionAfterDelay(() => this.exitThisMenu(), 350);
        }
    }

    public override void returnToCarpentryMenu()
    {
        this.cafe.isMoving = false;
        BuildingToMoveField?.SetValue(this, null);
        MovingField?.SetValue(this, false);
        this.exitThisMenu();
    }
}
