#!/usr/bin/env python3
from pathlib import Path
from itertools import combinations
import json, zipfile, xml.etree.ElementTree as ET
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "dist" / "BentleyPlayz_MoreDrinks" / "Content"
ASSETS = OUT / "assets"
ASSETS.mkdir(parents=True, exist_ok=True)

# Exterior-only Cafe pass: preserve the vanilla Big Shed sprite and adapt its
# small front plaque into a Cafe sign. The interior remains untouched for now.
cafe_exterior_source = ROOT / "reference-assets" / "Buildings_Big Shed.png"
cafe_exterior = Image.open(cafe_exterior_source).convert("RGBA")
assert cafe_exterior.size == (112, 128), f"Unexpected vanilla Big Shed texture size: {cafe_exterior.size}"
draw = ImageDraw.Draw(cafe_exterior)
# Rebuild only the plaque in the same warm wood / brass palette as the shed.
draw.rectangle((43, 47, 68, 59), fill=(47, 28, 22, 255), outline=(35, 22, 18, 255))
draw.rectangle((44, 48, 67, 58), fill=(112, 62, 34, 255), outline=(207, 151, 75, 255))
draw.line((45, 49, 66, 49), fill=(231, 186, 112, 255))
glyphs = {
    "C": ("111", "100", "100", "100", "111"),
    "A": ("010", "101", "111", "101", "101"),
    "F": ("111", "100", "110", "100", "100"),
    "E": ("111", "100", "110", "100", "111"),
}
sign_x, sign_y = 48, 52
for letter_index, letter in enumerate("CAFE"):
    for gy, row in enumerate(glyphs[letter]):
        for px, bit in enumerate(row):
            if bit == "1":
                draw.point((sign_x + letter_index * 4 + px, sign_y + gy), fill=(255, 229, 171, 255))
# Accent over the final E spells Cafe.
draw.point((60, 50), fill=(255, 229, 171, 255))
draw.point((61, 50), fill=(255, 229, 171, 255))
cafe_exterior.save(ASSETS / "CafeExterior.png", optimize=True)
assert Image.open(ASSETS / "CafeExterior.png").size == (112, 128)

COFFEES = [
"Amber Roast","Maple Latte","Vanilla Cloud","Caramel Swirl","Mocha Velvet","Hazelnut Hearth","Cinnamon Cappuccino","Toffee Macchiato","Cocoa Bean Brew","Brown Sugar Latte",
"Midnight Espresso","Honeycomb Coffee","Almond Cream Roast","Butterscotch Brew","Peppermint Mocha","Campfire Coffee","Gingerbread Latte","Coconut Cream Coffee","Cherry Mocha","Pecan Praline Brew",
"Blueberry Crumble Coffee","Orange Zest Espresso","Lavender Latte","Pistachio Cappuccino","Rose Mocha","Smoked Maple Coffee","White Chocolate Latte","Salted Caramel Brew","Cardamom Coffee","Marshmallow Mocha",
"Apple Pie Latte","Blackberry Cream Coffee","Toasted Sesame Latte","Dark Cocoa Espresso","Sunrise Blend","Golden Dalgona","Iced River Roast","Frosted Vanilla Coffee","Spiced Plum Latte","Cranberry Mocha",
"Cookie Crumble Coffee","Honey Oat Latte","Brown Butter Brew","Starfruit Espresso","Moonlight Mocha","Praline Swirl Coffee","Citrus Cream Latte","Wintermint Roast","Wild Berry Mocha","Royal Reserve Coffee"]
TEAS = [
"Spring Blossom Tea","Mint Meadow Tea","Peach Garden Tea","Jasmine Pearl Tea","Blueberry Sage Tea","Rosehip Sunset Tea","Lemon Verbena Tea","Wildflower Honey Tea","Cranberry Spice Tea","Lavender Haze Tea",
"Apple Orchard Tea","Ginger Citrus Tea","Hibiscus Glow Tea","Chamomile Cloud Tea","Pomegranate Petal Tea","Blackberry Bramble Tea","Vanilla Rooibos Tea","Mango Sunrise Tea","Pear Blossom Tea","Elderflower Mist Tea",
"Spearmint Frost Tea","Cinnamon Orchard Tea","Golden Turmeric Tea","Raspberry Leaf Tea","Coconut Jasmine Tea","White Peach Oolong","Blood Orange Tea","Blue Lotus Tea","Strawberry Fields Tea","Mulberry Garden Tea",
"Maple Chai Tea","Lemongrass Breeze Tea","Apricot Nectar Tea","Rosemary Citrus Tea","Pineapple Sage Tea","Winterberry Tea","Honeydew Green Tea","Plum Blossom Tea","Passionfruit Tea","Cucumber Mint Tea",
"Vanilla Orchid Tea","Blackcurrant Tea","Sunset Hibiscus Tea","Cocoa Nib Chai","Clover Honey Tea","Moonflower Tea","Citrus Blossom Tea","Golden Pear Tea","Wild Rose Tea","Starlight White Tea"]
assert len(COFFEES) == len(TEAS) == 50 and len(set(COFFEES + TEAS)) == 100

PALETTES = [(105,58,37),(153,91,54),(190,125,70),(87,54,43),(124,76,61),(205,150,92),(88,110,84),(120,151,112),(163,103,137),(120,102,166),(78,133,164),(198,104,81),(211,174,94),(98,142,137),(160,119,82),(173,129,163),(95,113,157),(184,148,119),(126,145,91),(196,119,96)]
STATS = ["Speed","LuckLevel","FarmingLevel","FishingLevel","ForagingLevel","MiningLevel","CombatLevel","Defense","Attack","MagneticRadius","MaxStamina"]

# Use the original 16x16 Stardew Valley Coffee (395) and Green Tea (614)
# item sprites as the source silhouettes. Recolor only their existing pixels;
# transparent pixels and dark outlines remain untouched.
SOURCE_ASSETS = ROOT / "DecodedAssets"
coffee_source = Image.open(SOURCE_ASSETS / "VanillaCoffee.png").convert("RGBA")
tea_source = Image.open(SOURCE_ASSETS / "VanillaGreenTea.png").convert("RGBA")
assert coffee_source.size == tea_source.size == (16, 16)

def recolor_vanilla_sprite(source, palette, variant, tea):
    base = tuple(int(c) for c in palette)
    accent = (236, 220, 174) if tea else (245, 224, 166)
    dark = tuple(max(0, c - 48) for c in base)
    out = Image.new("RGBA", source.size, (0, 0, 0, 0))
    src = source.load()
    dst = out.load()
    for y in range(16):
        for x in range(16):
            r, g, b, a = src[x, y]
            if a == 0:
                continue
            lum = (r * 299 + g * 587 + b * 114) // 1000
            if lum < 52:
                color = (r, g, b)
            elif lum > 220:
                color = accent
            elif lum < 105:
                color = dark
            else:
                factor = (lum - 105) / 115
                color = tuple(round(dark[c] * (1-factor) + base[c] * factor) for c in range(3))
            # Small, restrained pixel-level highlight variation; silhouette stays vanilla.
            if (x + y + variant) % 11 == 0 and lum >= 105:
                color = tuple(round(color[c] * 0.72 + accent[c] * 0.28) for c in range(3))
            dst[x, y] = (*color, a)
    return out

sheet = Image.new("RGBA", (160, 160), (0, 0, 0, 0))
for i in range(100):
    is_tea = i >= 50
    palette = PALETTES[(i * 7 + (11 if is_tea else 3)) % len(PALETTES)]
    source = tea_source if is_tea else coffee_source
    sprite = recolor_vanilla_sprite(source, palette, i, is_tea)
    sheet.alpha_composite(sprite, ((i % 10) * 16, (i // 10) * 16))
sheet.save(ASSETS / "Drinks.png", optimize=True)

# Coffee-and-tea counter art (visual only). The 32x32 sheet holds the counter top
# (Front layer, decorative) above the counter front (Buildings layer, shop action).
# The pixel art itself lives in tools/counter_art.py.
import counter_art
kiosk = counter_art.build()
kiosk.save(ASSETS / "Kiosk.png", optimize=True)
assert kiosk.size == (32, 32)

# Gideon (Gus's cousin): sprite sheet, portraits and dialogue. Art is derived from the
# vanilla Gus files by tools/gideon_art.py; NPC data lives in tools/gideon_npc.py.
import gideon_npc
gideon_npc.write_assets(ASSETS)

objects, buffs, stock, catalog = {}, {}, [], []
seen_effects = set()
buff_icon_count = 48
for i, name in enumerate(COFFEES + TEAS):
    is_tea = i >= 50
    number = i - 49 if is_tea else i + 1
    kind = "Tea" if is_tea else "Coffee"
    item_id = f"BentleyPlayz_{kind}_{number:02d}"
    price = (180 + (i*37)%361) if not is_tea else (150 + (i*43)%351)
    edibility = 10 + ((i*7)%36)
    primary = STATS[i % len(STATS)]
    primary_value = 1 + (i // len(STATS))
    effects = {primary: primary_value}
    if i % 3 == 0:
        secondary = STATS[(i+4) % len(STATS)]
        effects[secondary] = 1 + ((i//3) % 2)
    profile = tuple(sorted(effects.items()))
    assert profile not in seen_effects, f"duplicate buff profile at {item_id}"
    seen_effects.add(profile)
    duration = 180 + ((i*73)%781)
    objects[item_id] = {
        "Name": item_id, "DisplayName": name,
        "Description": f"A freshly prepared {name.lower()}. Restores energy and health and grants a distinctive temporary boost.",
        "Type": "Cooking", "Category": -7, "Price": price,
        "Texture": "Mods/{{ModId}}/Drinks", "SpriteIndex": i,
        "Edibility": edibility, "IsDrink": True,
        "Buffs": [{"BuffId": item_id + "_Buff"}],
        "ContextTags": ["drink", "drink_tea" if is_tea else "drink_coffee", "bentleyplayz_more_drinks"]
    }
    buffs[item_id + "_Buff"] = {
        "DisplayName": name + " Boost",
        "Description": "A distinctive boost from " + name + ".",
        "Duration": duration * 1000,
        "IconTexture": "TileSheets\\BuffsIcons",
        "IconSpriteIndex": i %  buff_icon_count,
        "Effects": effects
    }
    stock.append({
        "Id": item_id + "_ShopStock", "ItemId": "(O)" + item_id,
        "Price": price
    })
    catalog.append({
        "id": item_id, "name": name, "type": kind, "price": price,
        "edibility": edibility, "energy": round(edibility*2.5,2),
        "health": round(edibility*1.125,2), "buff_duration_minutes": duration,
        "effects": effects, "sprite_index": i
    })


# Gideon's 100 cooking recipes: five coffees and five teas at each heart level.
# Every recipe uses a coffee/tea base plus two distinct vanilla flavor ingredients.
RECIPE_FLAVORS = [184, 245, 258, 340, 396, 400, 408, 613, 635, 724, 829]
RECIPE_FLAVOR_PAIRS = list(combinations(RECIPE_FLAVORS, 2))[:50]
assert len(RECIPE_FLAVOR_PAIRS) == 50
COOKING_RECIPES = {}
RECIPE_BATCHES = {level: [] for level in range(1, 11)}
for index, (flavor_a, flavor_b) in enumerate(RECIPE_FLAVOR_PAIRS):
    coffee_id = f"BentleyPlayz_Coffee_{index + 1:02d}"
    tea_id = f"BentleyPlayz_Tea_{index + 1:02d}"
    COOKING_RECIPES[coffee_id] = f"395 1 {flavor_a} 1 {flavor_b} 1/1 1/{coffee_id}/none/"
    COOKING_RECIPES[tea_id] = f"614 1 {flavor_a} 1 {flavor_b} 1/1 1/{tea_id}/none/"
    heart_level = index // 5 + 1
    RECIPE_BATCHES[heart_level].extend((coffee_id, tea_id))
assert len(COOKING_RECIPES) == 100
assert all(len(batch) == 10 for batch in RECIPE_BATCHES.values())
GIDEON_RECIPE_MAIL = {}
for heart_level, recipe_ids in RECIPE_BATCHES.items():
    recipe_tokens = "^".join(f"%item cookingRecipe {recipe_id} %%" for recipe_id in recipe_ids)
    GIDEON_RECIPE_MAIL[f"BentleyPlayz_Gideon_Recipes_{heart_level:02d}"] = (
        f"Hey, @! Thanks for getting to know me. Here are ten more of my favorite coffee and tea recipes.^"
        f"{recipe_tokens}[#]Gideon's Recipe Notes - {heart_level} Heart"
    )

# 2x2 visual overlay. The two solid, interactive tiles are still the 2x1 Buildings
# row at (16,19)-(17,19) and carry the shop action. The Front-layer row above them
# is decoration only (counter top): no action, no collision, no properties.
root = ET.Element("map", {"version":"1.4","tiledversion":"1.4.2","orientation":"orthogonal","renderorder":"right-down","width":"2","height":"2","tilewidth":"16","tileheight":"16","infinite":"0","nextlayerid":"3","nextobjectid":"1"})
ts = ET.SubElement(root,"tileset",{"firstgid":"1","name":"z_bentley_more_drinks_station","tilewidth":"16","tileheight":"16","tilecount":"4","columns":"2"})
ET.SubElement(ts,"image",{"source":"Kiosk.png","width":"32","height":"32"})
for tile_id in ("2","3"):
    t=ET.SubElement(ts,"tile",{"id":tile_id})
    props=ET.SubElement(t,"properties")
    ET.SubElement(props,"property",{"name":"Action","value":"OpenShop BentleyPlayz_MoreDrinks none"})
front_layer=ET.SubElement(root,"layer",{"id":"1","name":"Front","width":"2","height":"2"})
front_data=ET.SubElement(front_layer,"data",{"encoding":"csv"})
front_data.text="1,2,0,0"
layer=ET.SubElement(root,"layer",{"id":"2","name":"Buildings","width":"2","height":"2"})
data=ET.SubElement(layer,"data",{"encoding":"csv"})
data.text="0,0,3,4"
ET.ElementTree(root).write(ASSETS/"kiosk-overlay.tmx",encoding="utf-8",xml_declaration=True)

content = {
 "Format":"2.9.0",
 "Changes":[
  {"LogName":"Load the vanilla Big Shed Cafe exterior with adapted Cafe sign","Action":"Load","Target":"Mods/{{ModId}}/CafeExterior","FromFile":"assets/CafeExterior.png"},
  {"LogName":"Load 100 unique drink sprites","Action":"Load","Target":"Mods/{{ModId}}/Drinks","FromFile":"assets/Drinks.png"},
  {"LogName":"Keep the Saloon entrance accessible at all times without changing NPC schedules","Action":"EditMap","Target":"Maps/Town, Maps/Town_spring, Maps/Town_summer, Maps/Town_fall, Maps/Town_winter","MapTiles":[{"Position":{"X":45,"Y":70},"Layer":"Buildings","SetProperties":{"Action":"Warp 14 24 Saloon"}}]},
  {"LogName":"Add 50 coffees and 50 teas","Action":"EditData","Target":"Data/Objects","Entries":objects},
  {"LogName":"Add 100 unique custom drink buffs","Action":"EditData","Target":"Data/Buffs","Entries":buffs},
  {"LogName":"Add all drinks to the More Drinks kiosk shop with unlimited stock","Action":"EditData","Target":"Data/Shops","Entries":{
    "BentleyPlayz_MoreDrinks":{"Currency":0,"Items":stock}
  }},
  {"LogName":"Add Abigail drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Abigail","Entries":{"Saloon_Entry":"Gus has been experimenting with all sorts of new coffees and teas. The whole place smells wonderful!$h"}},
  {"LogName":"Add Alex drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Alex","Entries":{"Saloon_Entry":"Gus says some of the new coffees are great before a workout. I might try one."}},
  {"LogName":"Add Caroline drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Caroline","Entries":{"Saloon_Entry":"The new tea selection at the Saloon is lovely. I hope Gus keeps a few herbal blends in stock."}},
  {"LogName":"Add Clint drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Clint","Entries":{"Saloon_Entry":"I stopped by Gus's new drinks counter. The coffee aroma almost made me forget about work."}},
  {"LogName":"Add Demetrius drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Demetrius","Entries":{"Saloon_Entry":"Gus has introduced an interesting range of beverages. The variety of tea ingredients is impressive."}},
  {"LogName":"Add Dwarf drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Dwarf","Entries":{"Saloon_Entry":"Gus sells strange surface-world drinks now. Some are surprisingly good!"}},
  {"LogName":"Add Elliott drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Elliott","Entries":{"Saloon_Entry":"A well-made tea can make an ordinary afternoon feel rather poetic. Gus has quite a selection."}},
  {"LogName":"Add Emily drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Emily","Entries":{"Saloon_Entry":"The new drinks at the Saloon have such lovely colors. I want to try the floral teas!"}},
  {"LogName":"Add Evelyn drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Evelyn","Entries":{"Saloon_Entry":"Gus has a new coffee and tea menu. It's nice to see something new in the old Saloon."}},
  {"LogName":"Add George drink dialogue","Action":"EditData","Target":"Characters/Dialogue/George","Entries":{"Saloon_Entry":"I hear Gus has new drinks. As long as he still makes a proper cup of coffee."}},
  {"LogName":"Add Gus drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Gus","Entries":{"Saloon_Entry":"I've expanded the menu with fifty coffees and fifty teas! Take a look at the new drinks counter whenever you're in the Saloon.$h"}},
  {"LogName":"Add Haley drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Haley","Entries":{"Saloon_Entry":"The new drinks counter is cute. I tried one of the iced coffees and it was pretty good."}},
  {"LogName":"Add Harvey drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Harvey","Entries":{"Saloon_Entry":"Gus has added several new coffees and teas. Remember, a little caffeine goes a long way."}},
  {"LogName":"Add Jas drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Jas","Entries":{"Saloon_Entry":"Uncle Gus has lots of new drinks! I like looking at all the colorful names."}},
  {"LogName":"Add Jodi drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Jodi","Entries":{"Saloon_Entry":"Gus's new coffee and tea menu gives everyone something different to try."}},
  {"LogName":"Add Kent drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Kent","Entries":{"Saloon_Entry":"I stopped at the Saloon and noticed Gus's new drinks counter. It's good to see the town trying something new."}},
  {"LogName":"Add Krobus drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Krobus","Entries":{"Saloon_Entry":"The surface-dwellers have many kinds of tea. Gus has shown me a few interesting blends."}},
  {"LogName":"Add Leah drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Leah","Entries":{"Saloon_Entry":"I like the idea of a quiet tea at the Saloon after a walk through the forest."}},
  {"LogName":"Add Leo drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Leo","Entries":{"Saloon_Entry":"Gus has drinks with fruit flavors? That sounds like something I'd enjoy."}},
  {"LogName":"Add Lewis drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Lewis","Entries":{"Saloon_Entry":"Gus has expanded the Saloon menu with a whole collection of coffees and teas. Pelican Town is lucky to have him."}},
  {"LogName":"Add Linus drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Linus","Entries":{"Saloon_Entry":"The smell of fresh tea reminds me to slow down and enjoy the simple things."}},
  {"LogName":"Add Marnie drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Marnie","Entries":{"Saloon_Entry":"Gus told me about his new drinks menu. I might stop in for a cup after closing up."}},
  {"LogName":"Add Maru drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Maru","Entries":{"Saloon_Entry":"Gus's new menu has quite a range. I'd like to compare how he prepares each coffee."}},
  {"LogName":"Add Pam drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Pam","Entries":{"Saloon_Entry":"Gus has new coffees? Now that's the kind of news I like to hear."}},
  {"LogName":"Add Penny drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Penny","Entries":{"Saloon_Entry":"The new teas at the Saloon sound lovely. It's nice that Gus has made room for so many choices."}},
  {"LogName":"Add Pierre drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Pierre","Entries":{"Saloon_Entry":"Gus has expanded his menu again. I should ask him how the new drinks are selling."}},
  {"LogName":"Add Robin drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Robin","Entries":{"Saloon_Entry":"I noticed the new counter in the Saloon. Gus has made it feel like a little shop of its own."}},
  {"LogName":"Add Sam drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Sam","Entries":{"Saloon_Entry":"Gus has fifty new coffees and fifty new teas? That's a lot of options. I need to try them."}},
  {"LogName":"Add Sandy drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Sandy","Entries":{"Saloon_Entry":"I wish the Oasis had a menu like Gus's new one. The tea selection sounds wonderful."}},
  {"LogName":"Add Sebastian drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Sebastian","Entries":{"Saloon_Entry":"The Saloon has a new drinks counter. Maybe I'll try one of the darker roasts."}},
  {"LogName":"Add Shane drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Shane","Entries":{"Saloon_Entry":"Gus has new coffee on the menu. Maybe one of these will get me through a long shift."}},
  {"LogName":"Add Vincent drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Vincent","Entries":{"Saloon_Entry":"Gus has lots of new drinks! I wonder which one has the brightest color."}},
  {"LogName":"Add Willy drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Willy","Entries":{"Saloon_Entry":"A good cup of tea is welcome after a day on the water. Gus has added some new ones."}},
  {"LogName":"Add Wizard drink dialogue","Action":"EditData","Target":"Characters/Dialogue/Wizard","Entries":{"Saloon_Entry":"Gus has expanded his collection of brews. Even ordinary drinks can have curious properties."}},
  {"LogName":"Play Gus's one-time sponsored coffee and tea introduction on the first Saloon visit","Action":"EditData","Target":"Data/Events/Saloon","Entries":{
    "BentleyPlayz_MoreDrinks_GusIntro/!SawEvent BentleyPlayz_MoreDrinks_GusIntro": 'continue/16 18/farmer 14 21 2 Gus 18 18 2 BentleyPlayz_Gideon 16 18 2/skippable/pause 500/faceDirection Gus 2/faceDirection BentleyPlayz_Gideon 2/faceDirection farmer 0/speak Gus "Hey, @! I have some exciting news for you!"/pause 500/speak Gus "The Stardrop Saloon has a brand-new coffee and tea menu!"/pause 500/speak Gus "We got sponsored by Bentley Playz! He taught me how to make all of these new drinks."/pause 500/speak Gus "There are 50 coffees and 50 teas, and every one has its own special boost."/pause 500/speak Gus "You can try them all at the new kiosk right here in the Saloon!"/pause 500/speak Gus "Before you go, I want you to meet someone. This is my cousin, Gideon! He just got back after a year with the Ferngill Republic\'s supply corps, making sure the troops had hot meals and a little comfort from home. He\'s ready for a quieter life in Pelican Town, and he\'ll be running the drink shop from now on."/pause 500/speak BentleyPlayz_Gideon "Hi, I\'m Gideon. It\'s nice to meet you! I\'ll be looking after the coffees and teas, so stop by whenever you\'re in the Saloon."/pause 500/speak Gus "I\'ll still be around, of course. But the drink counter is Gideon\'s responsibility now."/pause 500/speak BentleyPlayz_Gideon "And I\'ll be here every day. Looking forward to seeing you!"/pause 500/emote Gus 20/end'
  }},
  {"LogName":"Place the redesigned coffee and tea counter in the Saloon","Action":"EditMap","Target":"Maps/Saloon",
   "FromFile":"assets/kiosk-overlay.tmx","FromArea":{"X":0,"Y":0,"Width":2,"Height":2},
   "ToArea":{"X":16,"Y":18,"Width":2,"Height":2},"PatchMode":"Overlay"},
  {"LogName":"Remove the stool directly left of the DRINKS counter (seat top and legs)","Action":"EditMap","Target":"Maps/Saloon",
   "MapTiles":[
     {"Position":{"X":15,"Y":20},"Layer":"Buildings","Remove":True},
     {"Position":{"X":15,"Y":19},"Layer":"Front","Remove":True}
   ]}
 ]
}
content["Changes"].extend(gideon_npc.patches())
content["Changes"].extend([
    {"LogName": "Add Gideon's 100 coffee and tea cooking recipes",
     "Action": "EditData", "Target": "Data/CookingRecipes", "Entries": COOKING_RECIPES},
    {"LogName": "Add ten Gideon recipe letters, one for each friendship heart",
     "Action": "EditData", "Target": "Data/Mail", "Entries": GIDEON_RECIPE_MAIL}
])

# CafeMode ON moves Gideon into the built Cafe and restores the vanilla Saloon.
# CafeMode OFF keeps Gideon at the Saloon, so only then apply its counter, dialogue,
# intro-event, and entrance integration patches.
_SALOON_MODE = {"BentleyPlayz.MoreDrinks/CafeMode": "false"}
for _change in content["Changes"]:
    _target = _change.get("Target", "")
    if (_target.startswith("Characters/Dialogue/")
        or _target == "Data/Events/Saloon"
        or _target == "Data/Shops"
        or _target == "Maps/Saloon"
        or _target.startswith("Maps/Town")):
        _change["When"] = dict(_SALOON_MODE)
        if (_target == "Data/Shops" or _target == "Maps/Saloon" or _target.startswith("Maps/Town")):
            _change["Update"] = "OnLocationChange, OnTimeChange"

# Prevent the Saloon compatibility switch from silently regressing again.
_salon_changes = [
    change for change in content["Changes"]
    if (change.get("Target") == "Maps/Saloon"
        or change.get("Target", "").startswith("Maps/Town")
        or change.get("Target") == "Data/Events/Saloon"
        or change.get("Target") == "Data/Shops"
        or change.get("Target", "").startswith("Characters/Dialogue/"))
]
assert _salon_changes, "No Saloon compatibility patches were generated"
assert any(
    change.get("Target") == "Data/Shops"
    and "BentleyPlayz_MoreDrinks" in change.get("Entries", {})
    and change.get("When") == _SALOON_MODE
    for change in _salon_changes
), "The custom drinks shop must only be registered while Saloon Compatibility is OFF"
assert all(change.get("When") == _SALOON_MODE for change in _salon_changes), (
    "Every Saloon integration patch must require CafeMode=false (Gideon stays at the Saloon)"
)

assert all(
    change.get("Update") == "OnLocationChange, OnTimeChange"
    for change in _salon_changes
    if (change.get("Target") == "Data/Shops"
        or change.get("Target") == "Maps/Saloon"
        or change.get("Target", "").startswith("Maps/Town"))
), "Saloon map and shop patches must refresh when the player changes location or in-game time"
assert any(
    change.get("Target") == "Maps/Saloon"
    and change.get("FromFile") == "assets/kiosk-overlay.tmx"
    for change in _salon_changes
), "The Saloon drinks counter overlay is missing from Gideon's Saloon mode"
assert any(
    change.get("Target", "").startswith("Maps/Town")
    and any(
        tile.get("Position") == {"X": 45, "Y": 70}
        and tile.get("Layer") == "Buildings"
        and tile.get("SetProperties", {}).get("Action") == "Warp 14 24 Saloon"
        for tile in change.get("MapTiles", [])
    )
    for change in _salon_changes
), "The always-accessible Saloon entrance patch is missing from compatibility mode"



# Cafe mode (Saloon Compatibility ON) is dialogue-only. The original Gus intro
# remains the sole custom cutscene and is gated to Saloon Compatibility OFF.
_CAFE_MODE = {"BentleyPlayz.MoreDrinks/CafeMode": "true"}
content["Changes"].append({
    "LogName": "Add Gideon's Saloon-mode dialogue", "Action": "EditData",
    "Target": "Characters/Dialogue/" + gideon_npc.NPC_ID,
    "Entries": {
        "Introduction": "Hey! I'm Gideon, Gus's cousin. I'll be looking after the drink counter here in the Saloon. Come say hello whenever you're around.$h",
        "Mon": "Fresh pots are ready. Gus taught me to never rush a good cup.",
        "Tue": "I like working beside my cousin. The Saloon has always felt like home.",
        "Wed": "The secret to a good mustache is wax. The secret to a good coffee is patience.",
        "Thu": "Fifty coffees and fifty teas. I've tried every recipe at least twice.",
        "Fri": "Busy night ahead. I'll keep the drinks coming.$h",
        "Sat": "Gus knows this place inside and out. I'm lucky to learn from him.",
        "Sun": "A day off can wait. There's always another cup to brew.$h"
    },
    "When": dict(_SALOON_MODE)
})
content["Changes"].append({
    "LogName": "Add Gideon's Cafe-mode dialogue", "Action": "EditData",
    "Target": "Characters/Dialogue/" + gideon_npc.NPC_ID,
    "Entries": {
        "Introduction": "Hey, I'm Gideon. Gus is my cousin. We're working toward a place of my own where I can serve the coffee and tea I love. It's good to meet you.$h",
        "Mon": "Gus and I have been planning a little coffee and tea cafe. I can't wait to make it feel like home.",
        "Tue": "I've been writing down recipes for the day I can serve a menu of my own.",
        "Wed": "Gus is keeping the Saloon running. That gives me room to build something new.",
        "Thu": "Every recipe needs patience, a little imagination, and good ingredients.",
        "Fri": "One day soon, there'll be a warm cup waiting for everyone who visits my cafe.$h",
        "Sat": "Thanks for believing in this idea. It means more than you know.",
        "Sun": "A quiet cup of tea and a good plan for tomorrow. That's a fine day.$h"
    },
    "When": dict(_CAFE_MODE)
})
content["Changes"].append({
    "LogName": "Add Gus's Cafe-mode Saloon dialogue", "Action": "EditData",
    "Target": "Characters/Dialogue/Gus",
    "Entries": {"Saloon_Entry": "My cousin Gideon has been dreaming of serving his own coffee and tea menu. We're working on a place where he can make that happen. I'll keep the Saloon running, of course.$h"},
    "When": dict(_CAFE_MODE)
})

# Register a Robin-built, free Big Shed cafe. This uses the vanilla Big Shed
# exterior and its larger Shed2 interior without modifying vanilla building costs.
content["Changes"].append({
    "LogName": "Register the More Drinks Coffee and Tea Cafe",
    "Action": "EditData",
    "Target": "Data/Buildings",
    "Entries": {
        "BentleyPlayz_MoreDrinks_Cafe": {
            "Name": "More Drinks Coffee and Tea Cafe",
            "Description": "A cozy coffee and tea shop run by Gideon.",
            "Texture": "Mods/{{ModId}}/CafeExterior",
            "Builder": "Robin",
            "BuildCost": 0,
            "BuildMaterials": [],
            "BuildDays": 1,
            "Size": {"X": 7, "Y": 3},
            "HumanDoor": {"X": 3, "Y": 2},
            "IndoorMap": "Shed2",
            "IndoorMapType": "StardewValley.Shed",
            "BuildCondition": "BENTLEYPLAYZ_MORE_DRINKS_CAFE_MODE, BUILDINGS_CONSTRUCTED All BentleyPlayz_MoreDrinks_Cafe 0 0 true"
        }
    }
})
assert content["Changes"][-1]["Entries"]["BentleyPlayz_MoreDrinks_Cafe"]["Texture"] == "Mods/{{ModId}}/CafeExterior"
assert content["Changes"][-1]["Entries"]["BentleyPlayz_MoreDrinks_Cafe"]["IndoorMap"] == "Shed2"
assert content["Changes"][-1]["Entries"]["BentleyPlayz_MoreDrinks_Cafe"]["BuildDays"] == 1
assert content["Changes"][-1]["Entries"]["BentleyPlayz_MoreDrinks_Cafe"]["BuildCondition"] == "BENTLEYPLAYZ_MORE_DRINKS_CAFE_MODE, BUILDINGS_CONSTRUCTED All BentleyPlayz_MoreDrinks_Cafe 0 0 true"

# Build-time guard: event scripts address NPCs by their INTERNAL id (the Data/Characters
# key), never by display name. Fail the build if the Gus intro refers to Gideon by any
# other name, or if that id is not registered as an NPC.
_intro_events = next(c["Entries"] for c in content["Changes"] if c["Target"] == "Data/Events/Saloon")
_intro = next(v for k, v in _intro_events.items() if k.startswith("BentleyPlayz_MoreDrinks_GusIntro/"))
_characters = next(c["Entries"] for c in content["Changes"] if c["Target"] == "Data/Characters")
assert gideon_npc.NPC_ID in _characters, "Gideon is not registered in Data/Characters"
assert f"Gus 18 18 2 {gideon_npc.NPC_ID} 16 18 2/" in _intro, "intro event must spawn Gideon by internal id"
assert f"faceDirection {gideon_npc.NPC_ID} 2/" in _intro
assert f"speak {gideon_npc.NPC_ID} " in _intro
assert "speak Gideon " not in _intro and "faceDirection Gideon " not in _intro, "intro event uses Gideon's display name instead of his NPC id"
assert len(_intro_events) == 1, "The original Gus introduction must be the only Saloon cutscene"
_event_patch = next(c for c in content["Changes"] if c.get("Target") == "Data/Events/Saloon")
assert _event_patch.get("When") == _SALOON_MODE, "Gus intro must only be enabled in the normal Saloon mode"
assert len(_event_patch.get("Entries", {})) == 1, "No additional Saloon cutscenes may be registered"
assert len(COOKING_RECIPES) == 100 and all(len(batch) == 10 for batch in RECIPE_BATCHES.values())
assert len(GIDEON_RECIPE_MAIL) == 10

manifest = {
 "Name":"BentleyPlayz More Drinks - Content",
 "Author":"BentleyPlayz","Version":"1.2.3",
 "Description":"Content Patcher content for 100 coffees and teas, Gideon friendship recipes, the cafe building, and optional Saloon integration.",
 "UniqueID":"BentleyPlayz.MoreDrinks.Content",
 "Dependencies":[{"UniqueID":"BentleyPlayz.MoreDrinks","IsRequired":True}],
 "ContentPackFor":{"UniqueID":"Pathoschild.ContentPatcher","MinimumVersion":"2.9.0"}
}
(OUT/"content.json").write_text(json.dumps(content,indent=2,ensure_ascii=False),encoding="utf-8")
(OUT/"manifest.json").write_text(json.dumps(manifest,indent=2),encoding="utf-8")
(OUT/"drink_catalog.json").write_text(json.dumps(catalog,indent=2,ensure_ascii=False),encoding="utf-8")
(OUT/"README.md").write_text(
 "# BentleyPlayz More Drinks\\n\\nOne combined SMAPI mod folder with a Code DLL and Content Patcher content. "
 "Adds 50 coffees and 50 teas, each with its own 16x16 sprite, positive Edibility, and a unique buff profile. "
 "The custom shop has unlimited stock and is opened by a distinct 2x1 coffee-and-tea station with a readable DRINKS sign at (16,19) and (17,19). Normal mode keeps Gusâs original Saloon introduction; Cafe mode has a cafe-planning scene followed by a separate opening scene when the cafe is finished.\\n",
 encoding="utf-8")
assert len(objects)==len(buffs)==len(stock)==len(catalog)==100
assert len(seen_effects)==100
assert len(list(ASSETS.glob("*.png")))==5
assert Image.open(ASSETS / "CafeExterior.png").size == (112, 128)
(OUT/"Saloon_Collision_Grid.md").write_text("""# Saloon station collision grid

Map: `Maps/Saloon`
Solid, interactive footprint: `(16,19)`, **2 columns ÃÂÃÂÃÂÃÂ 1 row** (Buildings layer, unchanged).
Decorative overlay: `(16,18)`, 2 columns ÃÂÃÂÃÂÃÂ 1 row (Front layer counter top, no action, no collision).
Coordinates use zero-based tile coordinates.

| y | x=14 | x=15 | x=16 | x=17 | x=18 | x=19 |
|---:|---|---|---|---|---|---|
| 18 | Walkable | Walkable | Walkable (decorative Front counter top) | Walkable (decorative Front counter top) | Gus staging | Existing furniture |
| 19 | Floor | Floor (stool seat removed) | **SOLID station 1** | **SOLID station 2** | Floor | Existing furniture |
| 20 | Walkable route | Walkable (stool removed) | Walkable route | Walkable route | Walkable route | Stool (solid) |

Changed tiles and event positions:
- (16,19): station left tile, Buildings layer, solid, opens shop.
- (17,19): station right tile, Buildings layer, solid, opens shop.
- (16,18) and (17,18): counter top, Front layer, decoration only. No Action, no collision, no tile properties.
- (15,20) Buildings and (15,19) Front: the stool directly left of the counter was removed (cosmetic request).
- Farmer event start moved to (14,21); Gus event staging moved to (18,18), outside the station footprint.

The solid, interactive station is exactly 2x1 on the Buildings layer. The only added tiles are the two decorative Front-layer tiles at (16,18)-(17,18).
""", encoding="utf-8")
gideon_npc.append_docs(OUT)

# Guarantee the release documentation exists at the content-pack root.
OUT.mkdir(parents=True, exist_ok=True)
collision_grid = OUT / "Saloon_Collision_Grid.md"
if not collision_grid.is_file():
    collision_grid.write_text(
        "# Saloon station collision grid\n\n"
        "Map: Maps/Saloon\n"
        "Solid interactive footprint: (16,19) through (17,19), Buildings layer.\n"
        "Decorative counter top: (16,18) through (17,18), Front layer.\n"
        "The top tiles are decoration only and have no Action or collision.\n",
        encoding="utf-8"
    )
assert collision_grid.is_file(), "Required Saloon collision-grid documentation wasn't generated."

print("Generated Drinks.png, Kiosk.png, CafeExterior.png (vanilla Big Shed with Cafe sign), Gideon sprite/portraits, villager dialogue, and kiosk overlay.")
