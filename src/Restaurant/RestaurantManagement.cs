using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.Menus;
using BentleyPlayz.FastFoodUsefulStuff.Smapi.Shared;

namespace BentleyPlayz.FastFoodUsefulStuff.Smapi;

public interface IContentPatcherApi
{
    void RegisterToken(IManifest mod, string name, Func<IEnumerable<string>?> getValue);
}

internal sealed partial class ModEntry
{
    internal const string RestaurantBuildingId = "BentleyPlayz.FastFoodUsefulStuff_RestaurantBuilding";
    private const string FarmModeKey = "FastFoodFarmPlacementMode";
    private bool farmPlacementMode, refreshRestaurantPatches;
    private bool? lastFarmRestaurantBuilt;
    private NPC? cachedBentley;
    private IClickableMenu? pendingMenu;
    private string pendingReturnLocation = "";
    private int pendingReturnX, pendingReturnY;
    private readonly HashSet<OptionsPage> optionPages = new();
    internal bool FarmPlacementMode => this.farmPlacementMode;

    private void RegisterRestaurantToken()
    {
        GameStateQuery.Register("BENTLEYPLAYZ_FASTFOOD_FARM_MODE", (query, context) => this.FarmPlacementMode);
        IContentPatcherApi? api = this.Helper.ModRegistry.GetApi<IContentPatcherApi>("Pathoschild.ContentPatcher");
        if (api is null) { this.Monitor.Log("Content Patcher API unavailable; farm-mode token wasn't registered.", LogLevel.Error); return; }
        api.RegisterToken(this.ModManifest, "FarmPlacementMode", () => new[] { this.FarmPlacementMode ? "true" : "false" });
        api.RegisterToken(this.ModManifest, "FarmRestaurantBuilt", () => new[] { this.FarmRestaurantBuilt() ? "true" : "false" });
        api.RegisterToken(this.ModManifest, "FarmRestaurantAvailable", () => new[] { (!Context.IsWorldReady || this.FarmPlacementMode || this.RestaurantExists()) ? "true" : "false" });
        api.RegisterToken(this.ModManifest, "FarmRestaurantLocation", () =>
        {
            Building? building = this.GetFarmRestaurantBuilding();
            string? name = building?.GetIndoorsName();
            if (string.IsNullOrWhiteSpace(name))
                name = building?.indoors.Value?.NameOrUniqueName;
            return string.IsNullOrWhiteSpace(name) ? null : new[] { name };
        });
    }

    private void OnRestaurantSaveLoaded()
    {
        string? saved = this.Helper.Data.ReadSaveData<string>(FarmModeKey);
        this.farmPlacementMode = string.Equals(saved, "true", StringComparison.OrdinalIgnoreCase);
        this.refreshRestaurantPatches = true;
        this.cachedBentley = null;
        this.lastFarmRestaurantBuilt = this.FarmRestaurantBuilt();
        this.InvalidateFarmRestaurantAssets();
        this.ReconcileBentley();
        this.Monitor.Log($"Farm Placement Mode: {(this.farmPlacementMode ? "ON" : "OFF")}.", LogLevel.Info);
        this.RefreshRestaurantSchedules();
    }
    private void OnRestaurantReturnedToTitle()
    {
        this.farmPlacementMode = false; this.refreshRestaurantPatches = false; this.cachedBentley = null;
        this.optionPages.Clear(); this.pendingMenu = null; this.lastFarmRestaurantBuilt = null;
    }
    private void OnRestaurantDayStarted() { this.refreshRestaurantPatches = true; this.ReconcileBentley(); }
    private void OnRestaurantTimeChanged(object? s, TimeChangedEventArgs e) { this.refreshRestaurantPatches = true; }
    private void OnRestaurantWarped(WarpedEventArgs e) { if (e.IsLocalPlayer) this.refreshRestaurantPatches = true; }

    private void UpdateRestaurantManagement(UpdateTickedEventArgs e)
    {
        if (this.refreshRestaurantPatches && e.IsMultipleOf(4))
        {
            this.refreshRestaurantPatches = false;
            this.Helper.GameContent.InvalidateCache("Maps/BusStop");
            this.Helper.GameContent.InvalidateCache("Data/Buildings");
            if (Game1.currentLocation?.NameOrUniqueName == "BusStop") Game1.currentLocation.reloadMap();
        }
        if (e.IsMultipleOf(60))
        {
            this.ReconcileBentley();
            this.ReconcileStaffPositions();
            bool built = this.FarmRestaurantBuilt();
            if (this.lastFarmRestaurantBuilt != built)
            {
                this.lastFarmRestaurantBuilt = built;
                this.InvalidateFarmRestaurantAssets();
                this.RefreshRestaurantSchedules();
            }
        }
        if (!this.betterGameMenuTabRegistered && Game1.activeClickableMenu is GameMenu gm && gm.GetCurrentPage() is OptionsPage page && this.optionPages.Add(page))
            page.options.Add(new OptionsButton("Bentley's Fast Food Settings", () => Game1.activeClickableMenu = new RestaurantAccessMenu(this)));
    }

    internal void SetFarmPlacementMode(bool enabled, bool automaticFallback = false)
    {
        if (this.farmPlacementMode == enabled) return;
        this.farmPlacementMode = enabled;
        this.Helper.Data.WriteSaveData(FarmModeKey, enabled ? "true" : "false");
        this.refreshRestaurantPatches = true;
        this.Helper.GameContent.InvalidateCache("Maps/BusStop");
        this.Helper.GameContent.InvalidateCache("Data/Buildings");
        this.InvalidateFarmRestaurantAssets();
        string message = automaticFallback
            ? "A conflict was detected in Bentley's Fast Food's Bus Stop space. Farm Placement Mode is now ON. Open Options > Bentley's Fast Food Settings to build it on your farm."
            : enabled ? "Farm Placement Mode is ON. Open Bentley's Fast Food Settings to build or move the restaurant."
            : "Farm Placement Mode is OFF. The restaurant will use its normal Bus Stop location when available.";
        Game1.addHUDMessage(new HUDMessage(message, 2));
        if (!automaticFallback) Game1.chatBox?.addMessage(message, Color.Yellow);
        this.Monitor.Log(message, automaticFallback ? LogLevel.Warn : LogLevel.Info);
        this.RefreshRestaurantSchedules();
    }

    internal bool RestaurantExists() => Game1.GetNumberBuildingsConstructed(RestaurantBuildingId, includeUnderConstruction: true) > 0;

    private Building? GetFarmRestaurantBuilding() => Context.IsWorldReady ? Game1.getFarm().buildings.FirstOrDefault(p => p.buildingType.Value == RestaurantBuildingId) : null;
    private bool FarmRestaurantBuilt() { Building? b = this.GetFarmRestaurantBuilding(); return b is not null && b.daysOfConstructionLeft.Value <= 0; }
    private void InvalidateFarmRestaurantAssets()
    {
        this.Helper.GameContent.InvalidateCache("Data/Buildings");
        this.Helper.GameContent.InvalidateCache("Maps/" + ModContext.ContentPackId + "_FastFoodBuildingInterior");
        this.Helper.GameContent.InvalidateCache("Characters/schedules/" + ModContext.ContentPackId + "_Bentley");
        this.Helper.GameContent.InvalidateCache("Characters/schedules/" + ModContext.ContentPackId + "_RestaurantRobot");
        this.Helper.GameContent.InvalidateCache("Maps/BusStop");
        if (Game1.currentLocation?.NameOrUniqueName == "BusStop") Game1.currentLocation.reloadMap();
    }
    internal bool CanDeleteRestaurant
    {
        get
        {
            Building? b = Context.IsWorldReady ? Game1.getFarm().buildings.FirstOrDefault(p => p.buildingType.Value == RestaurantBuildingId) : null;
            return b is not null && b.daysOfConstructionLeft.Value <= 0 && b.daysUntilUpgrade.Value <= 0;
        }
    }

    internal void OpenRestaurantBuilding(IClickableMenu parent)
    {
        if (!Context.IsWorldReady || !this.FarmPlacementMode || this.RestaurantExists())
        { Game1.addHUDMessage(new HUDMessage("Enable Farm Placement Mode and make sure no restaurant building already exists.", 3)); Game1.playSound("cancel"); return; }
        string location = Game1.currentLocation?.NameOrUniqueName ?? "Farm";
        int rx = (int)(Game1.player.Position.X / 64f), ry = (int)(Game1.player.Position.Y / 64f);
        RestaurantPlacementMenu menu = new(this, Game1.builder_robin, Game1.getFarm());
        BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        FieldInfo? bf = typeof(CarpenterMenu).GetField("blueprints", flags), ix = typeof(CarpenterMenu).GetField("currentBlueprintIndex", flags);
        System.Collections.IList? list = bf?.GetValue(menu) as System.Collections.IList;
        if (list is null || ix is null) { this.Monitor.Log("CarpenterMenu blueprint fields unavailable; placement cancelled.", LogLevel.Error); return; }
        int found = -1;
        for (int i=0;i<list.Count;i++)
        {
            object? bp=list[i]; object? id=bp?.GetType().GetProperty("Id",flags)?.GetValue(bp) ?? bp?.GetType().GetField("id",flags)?.GetValue(bp);
            if (string.Equals(Convert.ToString(id),RestaurantBuildingId,StringComparison.OrdinalIgnoreCase)) { found=i; break; }
        }
        if (found<0) { this.Monitor.Log("Farm restaurant blueprint not found in CarpenterMenu.",LogLevel.Error); Game1.addHUDMessage(new HUDMessage("Restaurant blueprint unavailable. Check SMAPI and Content Patcher.",3)); return; }
        ix.SetValue(menu,found);
        typeof(CarpenterMenu).GetMethod("setNewActiveBlueprint",flags)?.Invoke(menu,null);
        this.BeginRestaurantPlacement(menu,parent,location,rx,ry);
        Game1.activeClickableMenu=menu;
    }

    internal void OpenRestaurantMove(IClickableMenu parent)
    {
        Building? b=Context.IsWorldReady?Game1.getFarm().buildings.FirstOrDefault(p=>p.buildingType.Value==RestaurantBuildingId):null;
        if(!this.FarmPlacementMode||b is null||b.daysOfConstructionLeft.Value>0||b.daysUntilUpgrade.Value>0)
        { Game1.addHUDMessage(new HUDMessage("Build the restaurant and let construction finish before moving it.",3)); Game1.playSound("cancel"); return; }
        string loc=Game1.currentLocation?.NameOrUniqueName??"Farm"; int x=(int)(Game1.player.Position.X/64f),y=(int)(Game1.player.Position.Y/64f);
        RestaurantMoveMenu menu=new(b);
        if(!menu.ReadyToMove){this.Monitor.Log("Restaurant move menu could not initialize; building left untouched.",LogLevel.Error);return;}
        this.BeginRestaurantPlacement(menu,parent,loc,x,y);
        Game1.activeClickableMenu=menu; Game1.globalFadeToBlack(menu.setUpForBuildingPlacement); Game1.playSound("smallSelect");
    }

    internal void OpenRestaurantDelete(IClickableMenu parent)
    {
        Building? b=Context.IsWorldReady?Game1.getFarm().buildings.FirstOrDefault(p=>p.buildingType.Value==RestaurantBuildingId):null;
        if(!this.FarmPlacementMode||b is null||b.daysOfConstructionLeft.Value>0||b.daysUntilUpgrade.Value>0)
        {Game1.addHUDMessage(new HUDMessage("The restaurant must be fully built before Robin can demolish it.",3));Game1.playSound("cancel");return;}
        int offset=Game1.currentSeason switch{"spring"=>0,"summer"=>28,"fall"=>56,"winter"=>84,_=>0};
        int day=(offset+Game1.dayOfMonth-1)%7; bool tuesday=day==1,friday=day==4;
        NPC? robin=Game1.getCharacterFromName("Robin");
        if((tuesday&&!Game1.isRaining)||(Game1.currentSeason=="summer"&&Game1.dayOfMonth==18)
            ||robin?.currentLocation?.NameOrUniqueName!="ScienceHouse"||Game1.timeOfDay<900||Game1.timeOfDay>=(friday?1600:1700))
        {Game1.addHUDMessage(new HUDMessage("Robin is not at her shop right now. Try again during her shop hours.",3));Game1.playSound("cancel");return;}
        Game1.activeClickableMenu=null; Game1.warpFarmer("ScienceHouse",8,20,false);
        Game1.addHUDMessage(new HUDMessage("Use Robin's construction menu to demolish Bentley's Fast Food. This mod will not delete it directly.",2));
    }

    internal void BeginRestaurantPlacement(CarpenterMenu menu,IClickableMenu parent,string loc,int x,int y)
    {this.pendingMenu=parent;this.pendingReturnLocation=loc;this.pendingReturnX=x;this.pendingReturnY=y;menu.exitFunction=this.RestoreAfterRestaurantPlacement;}
    private void RestoreAfterRestaurantPlacement()
    {
        string loc=this.pendingReturnLocation; IClickableMenu? parent=this.pendingMenu; this.pendingMenu=null; this.pendingReturnLocation="";
        if(!string.IsNullOrEmpty(loc))Game1.warpFarmer(loc,this.pendingReturnX,this.pendingReturnY,false);
        Game1.displayHUD=true;Game1.player.viewingLocation.Value=null;Game1.viewportFreeze=false;Game1.displayFarmer=true;
        Game1.player.forceCanMove();Game1.globalFadeToClear();Game1.activeClickableMenu=parent;
    }
    internal void ReconcileBentleyAfterBuild()
    {
        this.ReconcileBentley();
        this.RefreshRestaurantSchedules();
    }
    private void RefreshRestaurantSchedules()
    {
        if (!Context.IsWorldReady) return;
        this.Helper.GameContent.InvalidateCache("Characters/schedules/" + ModContext.ContentPackId + "_Bentley");
        this.Helper.GameContent.InvalidateCache("Characters/schedules/" + ModContext.ContentPackId + "_RestaurantRobot");
        NPC? bentley = Utility.fuzzyCharacterSearch("Bentley");
        NPC? robot = Utility.fuzzyCharacterSearch("RestaurantRobot");
        bentley?.TryLoadSchedule();
        robot?.TryLoadSchedule();
        bentley?.checkSchedule(Game1.timeOfDay);
        robot?.checkSchedule(Game1.timeOfDay);
        this.ReconcileStaffPositions();
    }

    /// <summary>
    /// Keep both staff members at the destination selected by the active mode and schedule.
    /// Bentley uses the restaurant during its daytime shift; the Robot covers that counter only
    /// while Bentley is absent. Events and festivals remain in control of both NPCs.
    /// </summary>
    private void ReconcileStaffPositions()
    {
        if (!Context.IsMainPlayer || !Context.IsWorldReady || Game1.eventUp || Game1.isFestival())
            return;

        int time = Game1.timeOfDay;
        GameLocation? bedroom = Game1.getLocationFromName(ModContext.BedroomLocation);
        GameLocation? saloon = Game1.getLocationFromName("Saloon");
        GameLocation? restaurant = Game1.getLocationFromName(ModContext.RestaurantLocation);
        Building? building = this.GetFarmRestaurantBuilding();
        GameLocation? farmInterior = building?.indoors.Value;
        bool farmRestaurantReady = this.farmPlacementMode && this.FarmRestaurantBuilt() && farmInterior is not null;

        NPC? bentley = Utility.fuzzyCharacterSearch("Bentley");
        NPC? robot = Utility.fuzzyCharacterSearch("RestaurantRobot");

        GameLocation? workLocation = null;
        Vector2 bentleyTile = new(16, 4);
        if (time >= 2100 || time < 610)
        {
            EnsureNpcAt(bentley, bedroom, new Vector2(7, 9));
        }
        else if (time >= 1800)
        {
            EnsureNpcAt(bentley, saloon, new Vector2(24, 17));
        }
        else
        {
            workLocation = farmRestaurantReady ? farmInterior : (this.farmPlacementMode ? saloon : restaurant);
            if (workLocation == saloon)
                bentleyTile = new Vector2(24, 17);
            EnsureNpcAt(bentley, workLocation, bentleyTile);

            // During the restaurant's daytime shift, the Robot covers the counter if Bentley
            // hasn't reached his assigned restaurant. It returns to its bedroom once he arrives.
            if (workLocation is not null && workLocation != saloon)
            {
                bool bentleyPresent = bentley?.currentLocation?.NameOrUniqueName == workLocation.NameOrUniqueName;
                if (bentleyPresent)
                    EnsureNpcAt(robot, bedroom, new Vector2(2, 9));
                else
                    EnsureNpcAt(robot, workLocation, new Vector2(15, 4));
            }
        }
    }

    private static void EnsureNpcAt(NPC? npc, GameLocation? destination, Vector2 tile)
    {
        if (npc is null || destination is null)
            return;

        bool wrongLocation = npc.currentLocation?.NameOrUniqueName != destination.NameOrUniqueName;
        bool strandedInSameLocation = !wrongLocation && npc.controller is null
            && Vector2.Distance(npc.Tile, tile) > 2.5f;
        if (!wrongLocation && !strandedInSameLocation)
            return;

        MoveNpcTo(npc, destination, tile);
    }

    private static void MoveNpcTo(NPC npc, GameLocation? destination, Vector2 tile)
    {
        if (destination is null)
            return;
        npc.controller = null;
        npc.temporaryController = null;
        npc.Halt();
        Game1.warpCharacter(npc, destination, tile);
        npc.faceDirection(2);
    }
    private void ReconcileBentley()
    {
        // Farm Placement Mode must never teleport Bentley or replace his normal schedule.
        // The existing schedule remains authoritative for the restaurant, Saloon, festivals, and events.
        if (!Context.IsWorldReady) return;
        this.cachedBentley ??= Utility.fuzzyCharacterSearch("Bentley");
        if (this.cachedBentley is not null)
            this.cachedBentley.willDestroyObjectsUnderfoot = false;
    }
}

internal sealed class RestaurantPlacementMenu : CarpenterMenu
{
    private readonly ModEntry mod;private bool pending;
    public RestaurantPlacementMenu(ModEntry mod,string builder,GameLocation loc):base(builder,loc)=>this.mod=mod;
    public override void receiveLeftClick(int x,int y,bool playSound=true)
    {
        if(!this.onFarm){base.receiveLeftClick(x,y,playSound);return;}
        if(this.freeze||Game1.IsFading())return;
        if(this.cancelButton.containsPoint(x,y)){Game1.playSound("smallSelect");this.returnToCarpentryMenu();return;}
        if(this.pending)return;this.pending=true;
        Game1.player.team.buildLock.RequestLock(delegate{
            try{
                if(!this.onFarm||Game1.locationRequest!=null)return;
                if(!this.mod.FarmPlacementMode||this.mod.RestaurantExists()){Game1.addHUDMessage(new HUDMessage("Farm Placement Mode must be enabled and only one restaurant can exist.",3));Game1.playSound("cancel");this.exitThisMenu();return;}
                if(this.tryToBuild()){this.freeze=true;Game1.playSound("axe");DelayedAction.functionAfterDelay(()=>{this.mod.ReconcileBentleyAfterBuild();this.exitThisMenu();},2000);}
                else{Game1.addHUDMessage(new HUDMessage(Game1.content.LoadString("Strings\\UI:Carpenter_CantBuild"),3));Game1.playSound("cancel");}
            }finally{Game1.player.team.buildLock.ReleaseLock();this.pending=false;}
        });
    }
    public override void returnToCarpentryMenu()=>this.exitThisMenu();
}

internal sealed class RestaurantMoveMenu : CarpenterMenu
{
    private static readonly BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private static readonly FieldInfo? Moving=typeof(CarpenterMenu).GetField("moving",Flags),Target=typeof(CarpenterMenu).GetField("buildingToMove",Flags);
    private readonly Building building;public bool ReadyToMove{get;}
    public RestaurantMoveMenu(Building b):base(Game1.builder_robin,Game1.getFarm()){this.building=b;if(Moving is null||Target is null)return;Target.SetValue(this,b);Moving.SetValue(this,true);b.isMoving=true;this.ReadyToMove=true;}
    public override void receiveLeftClick(int x,int y,bool playSound=true)
    {
        if(this.freeze)return;
        if(this.cancelButton.containsPoint(x,y)){this.building.isMoving=false;Target?.SetValue(this,null);Moving?.SetValue(this,false);Game1.playSound("smallSelect");this.exitThisMenu();return;}
        base.receiveLeftClick(x,y,playSound);
        if(Target?.GetValue(this)is null&&!this.building.isMoving){this.freeze=true;DelayedAction.functionAfterDelay(()=>this.exitThisMenu(),350);}
    }
    public override void returnToCarpentryMenu(){this.building.isMoving=false;Target?.SetValue(this,null);Moving?.SetValue(this,false);this.exitThisMenu();}
}

internal sealed class RestaurantAccessMenu : IClickableMenu
{
    private const int H=46;
    private const string Desc="Automatic mode keeps Bentley's Fast Food at the Bus Stop. If another mod conflicts with that space, Farm Placement Mode turns on so you can place the same restaurant on your farm.";
    private const string Foot="Build and move from this menu. Delete Restaurant takes you to Robin; use her construction menu to demolish it safely.";
    private readonly ModEntry mod;private readonly ClickableComponent toggle,build,move,delete;
    private string[] desc=Array.Empty<string>(),foot=Array.Empty<string>();private int left,titleY,descY,footY,pad;
    public RestaurantAccessMenu(ModEntry mod):base(0,0,800,400,showUpperRightCloseButton:true)
    {this.mod=mod;this.toggle=new ClickableComponent(Rectangle.Empty,"mode"){myID=100,downNeighborID=101,upNeighborID=IClickableMenu.upperRightCloseButton_ID};this.build=new ClickableComponent(Rectangle.Empty,"build"){myID=101,upNeighborID=100,downNeighborID=102};this.move=new ClickableComponent(Rectangle.Empty,"move"){myID=102,upNeighborID=101,downNeighborID=103};this.delete=new ClickableComponent(Rectangle.Empty,"delete"){myID=103,upNeighborID=102};this.Layout();this.populateClickableComponentList();if(Game1.options.SnappyMenus)this.snapToDefaultClickableComponent();}
    private void Layout()
    {
        this.width=Math.Min(1000,Math.Max(240,Game1.uiViewport.Width-40));this.pad=Math.Clamp(this.width/16,16,48);int tw=Math.Max(160,this.width-this.pad*2);
        this.desc=Game1.parseText(Desc,Game1.smallFont,tw).Split(new[]{'\n'},StringSplitOptions.None);this.foot=Game1.parseText(Foot,Game1.smallFont,tw).Split(new[]{'\n'},StringSplitOptions.None);
        int th=(int)Math.Ceiling(Game1.dialogueFont.MeasureString("Bentley's Fast Food Settings").Y),dh=this.desc.Length*Game1.smallFont.LineSpacing,fh=this.foot.Length*Game1.smallFont.LineSpacing;
        this.height=Math.Min(20+th+8+dh+10+4*(H+8)+fh+20,Math.Max(240,Game1.uiViewport.Height-24));Vector2 p=Utility.getTopLeftPositionForCenteringOnScreen(this.width,this.height);
        this.xPositionOnScreen=(int)p.X;this.yPositionOnScreen=(int)p.Y;this.left=this.xPositionOnScreen+this.pad;int y=this.yPositionOnScreen+20;this.titleY=y;y+=th+8;this.descY=y;y+=dh+10;
        int bw=Math.Max(160,this.width-this.pad*2),bx=this.xPositionOnScreen+(this.width-bw)/2;this.toggle.bounds=new Rectangle(bx,y,bw,H);y+=H+8;this.build.bounds=new Rectangle(bx,y,bw,H);y+=H+8;this.move.bounds=new Rectangle(bx,y,bw,H);y+=H+8;this.delete.bounds=new Rectangle(bx,y,bw,H);y+=H+10;this.footY=y;
        this.upperRightCloseButton.bounds=new Rectangle(this.xPositionOnScreen+this.width-36,this.yPositionOnScreen-8,48,48);this.upperRightCloseButton.downNeighborID=100;this.populateClickableComponentList();
    }
    public override void gameWindowSizeChanged(Rectangle a,Rectangle b){base.gameWindowSizeChanged(a,b);this.Layout();}
    public override void snapToDefaultClickableComponent()=>this.currentlySnappedComponent=this.toggle;
    public override bool readyToClose()=>true;
    public override void receiveLeftClick(int x,int y,bool playSound=true){base.receiveLeftClick(x,y,playSound);if(Game1.activeClickableMenu!=this)return;if(this.toggle.containsPoint(x,y)){this.mod.SetFarmPlacementMode(!this.mod.FarmPlacementMode);Game1.playSound("drumkit6");}else if(this.build.containsPoint(x,y))this.mod.OpenRestaurantBuilding(this);else if(this.move.containsPoint(x,y))this.mod.OpenRestaurantMove(this);else if(this.delete.containsPoint(x,y))this.mod.OpenRestaurantDelete(this);}
    public override void receiveGamePadButton(Buttons b){if((b==Buttons.B||b==Buttons.Back)&&this.readyToClose()){this.exitThisMenu();return;}base.receiveGamePadButton(b);}
    private static void Lines(SpriteBatch b,string[] a,int x,int y,SpriteFont f){foreach(string s in a){b.DrawString(f,s,new Vector2(x,y),Game1.textColor);y+=f.LineSpacing;}}
    private static void Button(SpriteBatch b,ClickableComponent c,string label,Color color){IClickableMenu.drawTextureBox(b,c.bounds.X,c.bounds.Y,c.bounds.Width,c.bounds.Height,Color.White);float w=Game1.smallFont.MeasureString(label).X;b.DrawString(Game1.smallFont,label,new Vector2(c.bounds.Center.X-w/2f,c.bounds.Y+(H-Game1.smallFont.LineSpacing)/2f),color);}
    public override void draw(SpriteBatch b)
    {
        b.Draw(Game1.fadeToBlackRect,Game1.graphics.GraphicsDevice.Viewport.Bounds,Color.Black*0.6f);IClickableMenu.drawTextureBox(b,this.xPositionOnScreen,this.yPositionOnScreen,this.width,this.height,Color.White);
        string t="Bentley's Fast Food Settings";float w=Game1.dialogueFont.MeasureString(t).X;b.DrawString(Game1.dialogueFont,t,new Vector2(this.xPositionOnScreen+(this.width-w)/2f,this.titleY),Game1.textColor);
        Lines(b,this.desc,this.left,this.descY,Game1.smallFont);Button(b,this.toggle,"Farm Placement Mode: "+(this.mod.FarmPlacementMode?"ON":"OFF"),Game1.textColor);
        Button(b,this.build,"Build Restaurant",(!this.mod.FarmPlacementMode||this.mod.RestaurantExists())?Color.Gray:Game1.textColor);Button(b,this.move,"Move Restaurant",(!this.mod.FarmPlacementMode||!this.mod.RestaurantExists())?Color.Gray:Game1.textColor);
        Button(b,this.delete,"Delete Restaurant",(!this.mod.FarmPlacementMode||!this.mod.CanDeleteRestaurant)?Color.Gray:Game1.textColor);Lines(b,this.foot,this.left,this.footY,Game1.smallFont);base.draw(b);this.drawMouse(b);
    }
}
