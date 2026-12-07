using System.Collections.Generic;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewModdingAPI;
using xTile.ObjectModel;
using xTile.Tiles;

namespace BentleyPlayz.FastFoodUsefulStuff.Smapi.Kiosk;

/// <summary>
/// Marks occupied object tiles as NoPath for Stardew's NPC schedule pathfinder.
/// Original map properties are preserved and restored when an object is removed.
/// </summary>
internal sealed class SafeNpcPathfinding
{
    private readonly Dictionary<GameLocation, Dictionary<Point, string?>> applied = new();

    public void Update()
    {
        if (!Context.IsWorldReady) return;
        NPC? bentley = Utility.fuzzyCharacterSearch("Bentley");
        if (bentley is not null)
            bentley.willDestroyObjectsUnderfoot = false;

        HashSet<GameLocation> locations = new();
        foreach (GameLocation location in Game1.locations)
            locations.Add(location);
        locations.Add(Game1.getFarm());

        foreach (GameLocation location in locations)
            this.UpdateLocation(location);
    }

    private void UpdateLocation(GameLocation location)
    {
        var back = location.Map?.GetLayer("Back");
        if (back is null) return;
        if (!this.applied.TryGetValue(location, out Dictionary<Point, string?>? previous))
            previous = new Dictionary<Point, string?>();

        HashSet<Point> current = new();
        foreach (var pair in location.Objects.Pairs)
        {
            Point point = pair.Key.ToPoint();
            if (point.X >= 0 && point.Y >= 0 && point.X < back.LayerWidth && point.Y < back.LayerHeight)
                current.Add(point);
        }

        foreach (var old in previous)
        {
            if (current.Contains(old.Key)) continue;
            Tile? tile = back.Tiles[old.Key.X, old.Key.Y];
            if (tile is null) continue;
            if (old.Value is null) tile.Properties.Remove("NoPath");
            else tile.Properties["NoPath"] = new PropertyValue(old.Value);
        }

        foreach (Point point in current)
        {
            if (previous.ContainsKey(point)) continue;
            Tile? tile = back.Tiles[point.X, point.Y];
            if (tile is null) continue;
            string? original = tile.Properties.TryGetValue("NoPath", out PropertyValue value) ? value.ToString() : null;
            previous[point] = original;
            tile.Properties["NoPath"] = new PropertyValue("T");
        }

        this.applied[location] = previous;
    }
}
