#!/usr/bin/env python3
"""Build the cafe interior: vanilla Shed2 shell with custom walls and flooring.

Wall and floor art is drawn by cafe_interior_art.py. The required shop counter and two dining
sets (vanilla Saloon round table + red stools, see cafe_furniture_art.py) are placed; no other
furniture or decoration is added.
"""
import json
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

from PIL import Image

import cafe_furniture_art
import cafe_interior_art

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "reference-assets" / "Maps_Shed2.tmx"
ART_FIRST, W = 4353, 19
SHEET = "cafe_interior_tiles.png"
CAFE = "BentleyPlayz_MoreDrinks_Cafe"
MAP_NAME = "BentleyPlayz_MoreDrinks_CafeInterior"

# Service counter: Gus's bar, using the exact vanilla tiles and layering in Maps/Saloon.
# Left end 918 (cap) + 950 (front); top 919 (Front); front panel 951 (Buildings);
# right end 894 (cap) + 951 (front). All tiles come from townInterior (first tileset).
# Do NOT repoint the second tileset: Shed2's border cells use its ids and must stay blank.
# Counter spans the full checkered bay (x4..14); Gideon's configured tile is (9, 6).
# GIDEON_TILE must match CafeGideonTileX/Y in src/CafeAccessMenu.cs.
LEFT, RIGHT = 4, 14
GIDEON_TILE = (9, 6)

# Dining sets: two identical sets (vanilla round table + red stool centered above and below),
# composed from exact vanilla Maps_townInterior.png pixels (see cafe_furniture_art.py) onto a
# 3x4-tile strip appended below the 272x256 cafe canvas: sheet rows 16..19, columns 0..2.
SHEET_W, ART_H, SHEET_H = 272, 256, 320
STRIP_ROW0 = ART_H // 16          # first sheet row of the furniture strip (16)
SET_ORIGINS = (2, 14)             # shifted one more tile outward: left set spans x2..4, right set x14..16, mirrored about x=9
SET_Y = 10                        # top tile row of each 4-tall set (rows 10..13); rows 8-9 and 14-15 stay open

# Sittable stools: Data/ChairTiles is keyed by "<tilesheet file name>/<tile x>/<tile y>" on the sheet.
# Each set's top stool is strip tile (1, 0) and its bottom stool body is strip tile (1, 3); both are
# on the Buildings layer. Stool logic seats the player facing the way they approached.
SHEET_KEY = SHEET[:-len(".png")]     # "cafe_interior_tiles"
CHAIR_TILES = {
    f"{SHEET_KEY}/1/{STRIP_ROW0}": "1/1/down/stool/-1/-1/false",        # top stool, faces the table
    f"{SHEET_KEY}/1/{STRIP_ROW0 + 3}": "1/1/up/stool/-1/-1/false",      # bottom stool, faces the table
}

# Shop the counter opens: the same unlimited-stock More Drinks shop as the Saloon kiosk (same action
# string, same Data/Shops id). Gus's vanilla "Saloon" shop is never touched. Customers stand at y8
# facing up, so the action lives on the counter front panel row (Buildings layer, y7).
SHOP_ID = "BentleyPlayz_MoreDrinks"
SHOP_ACTION = "OpenShop " + SHOP_ID + " none"
ACTION_ROW = 7
CAP_L, FRONT_L, TOP, PANEL, CAP_R, FRONT_R = 918, 950, 919, 951, 894, 951

def counter_tiles():
    """{(layer, x, y): gid} for every tile the counter adds."""
    tiles = {}
    for x, cap, front in ((LEFT, CAP_L, FRONT_L), (RIGHT, CAP_R, FRONT_R)):
        tiles.update({("Front", x, 6): cap, ("Buildings", x, 6): cap, ("Buildings", x, 7): front})
    for x in range(LEFT + 1, RIGHT):
        tiles.update({("Front", x, 6): TOP, ("Buildings", x, 7): PANEL})
    return tiles

def strip_gid(col, row):
    """Tile id of strip tile (col, row) in the cafe sheet."""
    return ART_FIRST + (STRIP_ROW0 + row) * 17 + col

def furniture_tiles():
    """{(layer, x, y): gid} for both dining sets: only tiles that hold art, so empty corners stay walkable."""
    tiles = {}
    cells = cafe_furniture_art.occupied(cafe_furniture_art.compose())
    for origin in SET_ORIGINS:
        for col, row in cells:
            tiles[("Buildings", origin + col, SET_Y + row)] = strip_gid(col, row)
    return tiles

def sheet_image():
    """Cafe sheet: opaque 272x256 wall/floor canvas + transparent 272x64 strip holding the dining set."""
    sheet = Image.new("RGBA", (SHEET_W, SHEET_H), (0, 0, 0, 0))
    sheet.paste(cafe_interior_art.build(), (0, 0))
    sheet.alpha_composite(cafe_furniture_art.compose(), (0, ART_H))
    return sheet

def art_gid(x, y):
    """Tile of the hand-drawn canvas that belongs at map position (x, y)."""
    return ART_FIRST + (y - 1) * 17 + (x - 1)

def build(out):
    tree = ET.parse(SOURCE)
    root = tree.getroot()
    layers = {l.get("name"): list(l.find("data")) for l in root.findall("layer")}
    back, buildings = layers["Back"], layers["Buildings"]
    for x in range(1, 18):
        for y in range(1, 17):
            back[y * W + x].set("gid", str(art_gid(x, y)))
        buildings[3 * W + x].set("gid", str(art_gid(x, 3)))
    # Swap the vanilla wallpaper sheet for the cafe sheet.
    sheet = [t for t in root.findall("tileset") if t.get("name") == "walls_and_floors"][0]
    sheet.set("name", "z_bentley_cafe")
    sheet.set("tilecount", str(17 * SHEET_H // 16))
    sheet.set("columns", "17")
    sheet.find("image").attrib.update(source=SHEET, width=str(SHEET_W), height=str(SHEET_H))
    all_layers = {l.get("name"): list(l.find("data")) for l in root.findall("layer")}
    for (name, x, y), gid in {**counter_tiles(), **furniture_tiles()}.items():
        cell = all_layers[name][y * W + x]
        assert int(cell.get("gid", 0)) == 0, f"counter/furniture would overwrite {name} {x},{y}"
        cell.set("gid", str(gid))
    # Drop wallpaper/flooring IDs so the game can't repaint over the cafe design.
    props = root.find("properties")
    for p in list(props):
        if p.get("name") in ("WallIDs", "FloorIDs"):
            props.remove(p)
    for group in root.findall("objectgroup"):
        for obj in list(group):
            if any(p.get("name") in ("WallID", "FloorID") for p in obj.iter("property")):
                group.remove(obj)
    # Point tilesheets at the game's own Content/Maps textures.
    for image in root.iter("image"):
        if image.get("source") != SHEET:
            image.set("source", image.get("source").split("Maps_")[-1] + ".png")
    out = Path(out)
    out.parent.mkdir(parents=True, exist_ok=True)
    sheet_image().save(out.parent / SHEET, optimize=True)
    tree.write(out, encoding="utf-8", xml_declaration=True)
    validate(out)

def validate(path):
    new, old = ET.parse(path).getroot(), ET.parse(SOURCE).getroot()
    assert [i.get("source") for i in new.iter("image")] == [
        "townInterior.png", "townInterior.png", SHEET]
    with Image.open(Path(path).parent / SHEET) as art:
        art = art.convert("RGBA")
        assert art.size == (SHEET_W, SHEET_H)
        assert art.crop((0, 0, SHEET_W, ART_H)).getextrema()[3] == (255, 255), "wall/floor canvas must stay opaque"
        strip = art.crop((0, ART_H, 48, SHEET_H))
        table, stool = cafe_furniture_art.crops()
        assert strip.tobytes() == cafe_furniture_art.compose().tobytes(), "furniture strip is not the composed vanilla art"
        # every table/stool pixel in the strip equals the vanilla pixel (no recolor, alpha preserved)
        assert strip.crop((8, 16, 40, 45)).tobytes() == table.tobytes(), "table differs from vanilla"
        for y0 in (0, 45):
            assert strip.crop((17, y0, 31, y0 + 16)).tobytes() == stool.tobytes(), "stool differs from vanilla"
        assert art.crop((48, ART_H, SHEET_W, SHEET_H)).getchannel("A").getbbox() is None, "stray strip pixels"
    counter, furniture = counter_tiles(), furniture_tiles()
    for a, b in zip(old.findall("layer"), new.findall("layer")):
        ga = [int(t.get("gid", 0)) for t in a.find("data")]
        gb = [int(t.get("gid", 0)) for t in b.find("data")]
        assert len(ga) == len(gb) == W * 17
        for i, (p, q) in enumerate(zip(ga, gb)):
            x, y, name = i % W, i // W, a.get("name")
            if (name, x, y) in counter:
                assert p == 0 and q == counter[(name, x, y)], f"wrong counter tile: {name} {x},{y}"
                continue
            if (name, x, y) in furniture:
                assert p == 0 and q == furniture[(name, x, y)], f"wrong furniture tile: {name} {x},{y}"
                continue
            assert bool(p) == bool(q), f"tile added/removed: {name} {x},{y}"
            if p != q:
                allowed = 1 <= x <= 17 and (
                    (name == "Back" and 1 <= y <= 16) or (name == "Buildings" and y == 3))
                assert allowed and ART_FIRST <= q < ART_FIRST + 272, f"unexpected edit {name} {x},{y}"
    check_walkable(new)
    check_furniture(new)
    names = {p.get("name") for p in new.iter("property")}
    assert "Warp" in names and not names & {"WallIDs", "FloorIDs", "WallID", "FloorID"}

def check_walkable(root):
    """Flood-fill from the doorway: all open floor, including behind the counter, is reachable."""
    solid = [int(t.get("gid", 0)) for l in root.findall("layer")
             if l.get("name") == "Buildings" for t in l.find("data")]
    open_tiles = {(x, y) for y in range(4, 16) for x in range(1, 18) if not solid[y * W + x]}
    seen, todo = set(), [(9, 15)]
    while todo:
        x, y = todo.pop()
        if (x, y) in open_tiles and (x, y) not in seen:
            seen.add((x, y))
            todo += [(x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)]
    assert seen == open_tiles and GIDEON_TILE in seen, "counter blocks part of the cafe"
    assert all((9, y) in open_tiles for y in range(8, 16)), "center entrance aisle not clear"
    assert all((x, 8) in open_tiles for x in range(1, 18)), "customer counter-approach row not clear"

def check_furniture(root):
    """Both dining sets are present, mirrored about the x=9 aisle, and leave every path open."""
    layers = {l.get("name"): [int(t.get("gid", 0)) for t in l.find("data")] for l in root.findall("layer")}
    furn = furniture_tiles()
    assert len(SET_ORIGINS) == 2 and SET_ORIGINS[0] + SET_ORIGINS[1] + 2 == 18, "sets must mirror about x=9"
    cells = cafe_furniture_art.occupied(cafe_furniture_art.compose())
    assert len(furn) == 2 * len(cells) and len(cells) == 8, "expected 2 sets x 8 art tiles"
    for (name, x, y), gid in furn.items():
        assert layers[name][y * W + x] == gid, f"furniture tile missing: {name} {x},{y}"
        assert 1 <= x <= 17 and 10 <= y <= 13, f"furniture outside the dining area: {x},{y}"
        assert x not in range(7, 12), f"furniture intrudes on the center aisle: {x},{y}"
    # every furniture tile is on Buildings (solid); the sets add no other tiles
    assert all(name == "Buildings" for name, _, _ in furn)
    # four stools: top and bottom tile of the strip's middle column, once per set
    for origin in SET_ORIGINS:
        for row in (0, 3):
            assert layers["Buildings"][(SET_Y + row) * W + origin + 1] == strip_gid(1, row)
    solid = {(x, y) for y in range(17) for x in range(W) if layers["Buildings"][y * W + x]}
    assert GIDEON_TILE not in {(x, y) for (_, x, y) in furn}, "furniture on Gideon's tile"
    assert all((9, y) not in solid for y in range(8, 16)), "center aisle blocked"
    # each stool has a walkable neighbour so it can be reached
    for origin in SET_ORIGINS:
        for row in (0, 3):
            x, y = origin + 1, SET_Y + row
            assert any((x + dx, y + dy) not in solid for dx, dy in ((-1, 0), (1, 0), (0, -1 if row == 0 else 1))), f"stool {x},{y} unreachable"

def apply(content_dir):
    """Add the map to a pack generated by build_pack.py and point the cafe at it."""
    content_dir = Path(content_dir)
    build(content_dir / "assets" / "cafe-interior.tmx")
    path = content_dir / "content.json"
    content = json.loads(path.read_text(encoding="utf-8"))
    cafes = [c["Entries"][CAFE] for c in content["Changes"]
             if c.get("Target") == "Data/Buildings" and CAFE in c.get("Entries", {})]
    assert len(cafes) == 1 and cafes[0]["IndoorMap"] == "Shed2", "unexpected cafe data"
    cafes[0]["IndoorMap"] = MAP_NAME
    # build_pack.py registers the drinks shop (Data/Shops id BentleyPlayz_MoreDrinks) only while
    # Saloon Compatibility is OFF (the Saloon kiosk). The Cafe counter needs it in ON mode too, so
    # register it unconditionally here. It keeps its own id: Gus's vanilla "Saloon" shop is untouched.
    gated = lambda c: (c.get("Target", "").startswith(("Maps/Town", "Characters/Dialogue/"))
                       or c.get("Target") in ("Maps/Saloon", "Data/Events/Saloon"))
    gated_before = [c for c in content["Changes"] if gated(c)]
    assert gated_before and all("When" in c for c in gated_before), "Saloon patches lost their gating"
    shops = [c for c in content["Changes"] if c.get("Target") == "Data/Shops"]
    assert len(shops) == 1 and set(shops[0]["Entries"]) == {SHOP_ID}, "unexpected shop patches"
    shops[0].pop("When", None)
    shops[0].pop("Update", None)
    shops[0]["LogName"] = "Add all drinks to the More Drinks shop with unlimited stock (Cafe counter and Saloon kiosk)"
    content["Changes"].append({
        "LogName": "Load the cafe interior (walls, flooring, service counter, and two dining sets)", "Action": "Load",
        "Target": "Maps/" + MAP_NAME, "FromFile": "assets/cafe-interior.tmx"})
    # The counter opens the existing shop: same action string as the Saloon kiosk. Tile properties
    # can't be stored per tile in a TMX, so they are applied with EditMap after the Load above.
    counter = counter_tiles()
    assert all(("Buildings", x, ACTION_ROW) in counter for x in range(LEFT, RIGHT + 1)), "counter row mismatch"
    content["Changes"].append({
        "LogName": "Make the cafe service counter open the More Drinks shop",
        "Action": "EditMap", "Target": "Maps/" + MAP_NAME,
        "MapTiles": [{"Position": {"X": x, "Y": ACTION_ROW}, "Layer": "Buildings",
                      "SetProperties": {"Action": SHOP_ACTION}} for x in range(LEFT, RIGHT + 1)]})
    # Make the four red stools sittable. The keys must point at the exact sheet tiles that the map
    # places for each stool (strip tile (1, 0) and (1, 3)), or the stools silently stay decorative.
    stool_sheet_tiles = {f"{SHEET_KEY}/{(strip_gid(1, r) - ART_FIRST) % 17}/{(strip_gid(1, r) - ART_FIRST) // 17}"
                         for r in (0, 3)}
    assert set(CHAIR_TILES) == stool_sheet_tiles, f"chair tile keys {set(CHAIR_TILES)} != stool tiles {stool_sheet_tiles}"
    content["Changes"].append({
        "LogName": "Make the cafe's vanilla Saloon red stools sittable",
        "Action": "EditData", "Target": "Data/ChairTiles", "Entries": dict(CHAIR_TILES)})
    # Cafe mode uses ordinary NPC dialogue only; no custom Cafe cutscene is registered.
    path.write_text(json.dumps(content, indent=2, ensure_ascii=False), encoding="utf-8")

if __name__ == "__main__":
    apply(sys.argv[1])
    print("Cafe interior built, validated and wired into", sys.argv[1])
