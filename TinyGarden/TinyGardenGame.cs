using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using NVector2=System.Numerics.Vector2;

namespace Mori.Tiny;

// MoriGarden 2D. Runs on its own (TinyGarden.tscn) beside the 3D game (Main.tscn), which it does not
// replace or change. The garden members of a copy of the shared save live in six 2D maps (the
// WorldCatalog areas) using PetState and its rules; the player walks between the maps through gates.
// This node owns the scene, drawing, camera, input and interface; TinyGardenSimulation owns the rules and clock.
public partial class TinyGardenGame : Node2D
{
    internal TinyWorldRegistry World {get;}=TinyWorldRegistry.Default;
    internal TinySaveSession? Session {get;private set;}
    internal TinyGardenSimulation? Simulation {get;private set;}
    // The selected Tamagochi (the target of the player's actions).
    internal PetState? Tamagochi=>Simulation?.Active?.State;
    internal string TamagochiId=>Simulation?.Active?.Id ?? "";
    internal TinyTamagochiBrain? Brain=>Simulation?.Active?.Brain;
    internal TinySprites Art {get;private set;}=null!;
    // Drawn garden members of the shown map, by stable ID (only those in this map exist).
    private readonly Dictionary<string,TinyTamagochiView> views=new();
    private readonly Dictionary<string,TinyRestingView> resting=new();
    private readonly Dictionary<string,Sprite2D> fruit=new();
    private readonly Dictionary<string,SpriteFrames> tamagochiFrames=new();
    internal IReadOnlyDictionary<string,TinyTamagochiView> Views=>views;
    internal IReadOnlyDictionary<string,TinyRestingView> RestingViews=>resting;
    internal TinyTamagochiView? View=>TamagochiId.Length>0 ? views.GetValueOrDefault(TamagochiId) : null;
    internal TinyPlayerView PlayerView {get;private set;}=null!;
    internal Node2D? AreaRoot {get;private set;}
    internal Node2D? ActorsNode {get;private set;}
    internal int AreaLoads {get;private set;}
    private int shownAreaVersion=-1;
    private Camera2D camera=null!;
    private ColorRect fade=null!;
    private Label nameLabel=null!,stageLabel=null!,moodLabel=null!,statusLabel=null!,fullLabel=null!,energyLabel=null!,areaLabel=null!,exitsLabel=null!;
    private ProgressBar fullBar=null!,energyBar=null!;
    private Button petButton=null!,feedButton=null!,saveButton=null!,chooseButton=null!,observeButton=null!,callButton=null!,mapButton=null!;
    private HBoxContainer fruitRow=null!;
    private Control actions=null!,infoPanel=null!;
    private TinyWorldMap mapPanel=null!;
    // Input-only state: a held press or touch counts once (the rule cooldown lives in the simulation).
    private bool petArmed=true;
    private float heartbeat,statusTime;
    internal int PetsGiven=>Simulation?.PetsGiven ?? 0;
    internal bool CheckMode {get;private set;}
    internal bool Paused=>Simulation?.Paused==true;
    internal Camera2D Camera=>camera;
    // Time this node spent on the simulation and drawing updates in the last frame (ms).
    internal double LastFrameWork {get;private set;}
    public static readonly string[] FeedableFruit=TinyGardenSimulation.FeedableFruit;

    public override void _Ready()
    {
        var args=OS.GetCmdlineUserArgs();CheckMode=args.Contains("--tiny-check");
        GetWindow().Title="MoriGarden 2D";
        // Phones and wide monitors: keep the art's scale, show more around it instead of black bars.
        GetTree().Root.ContentScaleAspect=Window.ContentScaleAspectEnum.Expand;
        Art=new TinySprites(new Color("8fc4ef"));
        if(args.Contains("--tiny-export-templates"))
        {
            int count=TinyPlaceholders.ExportTemplates(ProjectSettings.GlobalizePath("res://TinyGarden/Art/_templates"),World);
            GD.Print($"TINY_TEMPLATES: {count} placeholder PNGs written to TinyGarden/Art/_templates");GetTree().Quit();return;
        }
        string directory,source;
        if(CheckMode)
        {
            // Checks only ever use copies inside the project's artifacts folder.
            directory=OS.GetEnvironment("MORI_TEST_DIRECTORY");source=OS.GetEnvironment("MORI_TINY_SOURCE");
            string artifacts=Path.GetFullPath(ProjectSettings.GlobalizePath("res://artifacts"))+Path.DirectorySeparatorChar;
            if(string.IsNullOrWhiteSpace(directory) || !Path.GetFullPath(directory).StartsWith(artifacts,StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(source) || !Path.GetFullPath(source).StartsWith(artifacts,StringComparison.OrdinalIgnoreCase))
            {GD.PushError("TINY_CHECK_FAILED: --tiny-check needs MORI_TEST_DIRECTORY and MORI_TINY_SOURCE inside artifacts");GetTree().Quit(1);return;}
        }
        else
        {
            string custom=OS.GetEnvironment("MORI_TINY_DIRECTORY");
            directory=string.IsNullOrWhiteSpace(custom) ? ProjectSettings.GlobalizePath("user://tiny-garden") : custom;
            string customSource=OS.GetEnvironment("MORI_TINY_SOURCE");
            source=string.IsNullOrWhiteSpace(customSource) ? ProjectSettings.GlobalizePath("user://pet.json") : customSource;
        }
        // The same person as in the big garden.
        using(var settings=new ConfigFile())if(settings.Load(Path.Combine(Path.GetDirectoryName(source) ?? "","display-settings.cfg"))==Error.Ok)GameContext.Activate(settings.GetValue("hero","look",GameCharacters.Hero).AsString());
        Session=TinySaveSession.Open(directory,source,DateTime.UtcNow);
        int launch=System.Environment.TickCount;
        Simulation=new TinyGardenSimulation(Session,World,id=>CheckMode ? 7+id.Length : launch^id.GetHashCode());
        camera=new Camera2D{Name="Camera",PositionSmoothingEnabled=true,PositionSmoothingSpeed=7};AddChild(camera);camera.MakeCurrent();
        GetViewport().SizeChanged+=FitCamera;
        PlayerView=new TinyPlayerView{Name="Player"};PlayerView.Build(Art.PlayerFrames());
        BuildHud();
        if(Session.Garden==null)
        {
            ShowMessage((Session.Problem ?? "No garden could be opened.")+"\nThe save was not changed.",9999);
            petButton.Disabled=feedButton.Disabled=saveButton.Disabled=chooseButton.Disabled=callButton.Disabled=true;
            LoadArea();if(CheckMode)RunCheck();return;
        }
        string wanted=args.FirstOrDefault(a=>a.StartsWith("--tamagochi="))?["--tamagochi=".Length..] ?? OS.GetEnvironment("MORI_TINY_TAMAGOCHI");
        if(!string.IsNullOrWhiteSpace(wanted))Simulation.Select(wanted);
        LoadArea();
        ShowMessage(Session.Status,6);
        if(CheckMode)RunCheck();
    }

    // ---- Maps ----
    // Frees the previous map's nodes and builds the shown map from its definition. Garden members'
    // game data lives in the simulation, so nothing of it is lost; only pictures are rebuilt.
    private void LoadArea()
    {
        string id=Simulation?.CurrentAreaId ?? "garden";var area=World.Area(id);
        if(PlayerView.GetParent() is {} parent)parent.RemoveChild(PlayerView);
        if(AreaRoot!=null){RemoveChild(AreaRoot);AreaRoot.QueueFree();}
        views.Clear();resting.Clear();fruit.Clear();
        AreaRoot=TinyAreaRenderer.Build(area,Art,World,Session?.Garden,out var actorsNode);AreaRoot.Name="AreaRoot";ActorsNode=actorsNode;
        AddChild(AreaRoot);MoveChild(AreaRoot,0);actorsNode.AddChild(PlayerView);
        RenderingServer.SetDefaultClearColor(new Color(area.EdgeColour));
        camera.LimitLeft=0;camera.LimitTop=0;camera.LimitRight=(int)area.Size.X;camera.LimitBottom=(int)area.Size.Y;
        FitCamera();
        if(Simulation!=null){PlayerView.Sync(Simulation.Player);camera.Position=PlayerView.Position;camera.ResetSmoothing();}
        shownAreaVersion=Simulation?.AreaVersion ?? 0;AreaLoads++;
        areaLabel.Text=area.Title;Reconcile();RefreshHud();
    }
    // The view never zooms out past the map, so no empty space beyond its edges can be seen.
    private void FitCamera()
    {
        var visible=GetViewportRect().Size;var area=World.Area(Simulation?.CurrentAreaId ?? "garden");
        float zoom=Mathf.Clamp(Mathf.Min(visible.X/1240f,visible.Y/790f)*area.CameraZoom,.3f,3);
        zoom=Mathf.Max(zoom,Mathf.Max(visible.X/area.Size.X,visible.Y/area.Size.Y));
        camera.Zoom=Vector2.One*zoom;
    }
    internal Vector2 CameraVisibleSize=>GetViewportRect().Size/camera.Zoom;

    private static Color TamagochiColour(string name)=>name switch{"Green"=>new("8fd48a"),"Black"=>new("5d6275"),"White"=>new("eef2f6"),"Yellow"=>new("f3dc7a"),"Red"=>new("f08a7e"),"Pink"=>new("f5b3cf"),"Purple"=>new("b9a2e6"),_=>new("8fc4ef")};
    // One SpriteFrames per colour, built once and shared by every Tamagochi of that colour.
    private SpriteFrames FramesFor(string colour,out int replaced)
    {
        replaced=0;if(tamagochiFrames.TryGetValue(colour,out var frames))return frames;
        frames=new TinySprites(TamagochiColour(colour)).BuildFrames(out replaced);tamagochiFrames[colour]=frames;return frames;
    }
    internal int SharedFrameSets=>tamagochiFrames.Count;
    private static float StageSize(PetState state)=>state.LifeStage switch{"Child"=>.86f,"Second evolution"=>1.08f,"Chaos"=>1.14f,_=>1};
    // Creates pictures for the members in the shown map and frees those that left it.
    private void Reconcile()
    {
        if(Simulation==null || ActorsNode==null)return;string area=Simulation.CurrentAreaId;
        foreach(var id in views.Keys.ToArray())if(Simulation.Find(id) is not {Alive:true} a || a.AreaId!=area){views[id].QueueFree();views.Remove(id);if(fruit.Remove(id,out var f))f.QueueFree();}
        foreach(var id in resting.Keys.ToArray())if(Simulation.Find(id)?.AreaId!=area){resting[id].QueueFree();resting.Remove(id);}
        foreach(var actor in Simulation.InArea(area))
        {
            if(actor.Alive && !views.ContainsKey(actor.Id))
            {
                var view=new TinyTamagochiView{Name="Tamagochi_"+actor.Id,ActorId=actor.Id};ActorsNode.AddChild(view);
                view.Build(FramesFor(actor.Color,out int replaced),Art.Picture("fx/heart.png",TinyPlaceholders.Heart),StageSize(actor.State!),replaced,actor.Name);
                view.Sync(actor.Brain!,0);views[actor.Id]=view;
            }
            else if(!actor.Alive && !resting.ContainsKey(actor.Id))
            {
                var still=new TinyRestingView{Name="Resting_"+actor.Id,Id=actor.Id,Position=new(actor.Position.X,actor.Position.Y)};ActorsNode.AddChild(still);
                bool cocoon=actor.Status=="Cocoon";still.Build(Art.Picture(cocoon ? "tamagochi/cocoon.png" : "tamagochi/egg.png",()=>TinyArt.Egg(new Color("f0ead8"),cocoon)),actor.Name=="Egg" ? actor.Status : $"{actor.Name} ({actor.Status})",TamagochiColour(actor.Color));resting[actor.Id]=still;
            }
        }
    }

    // ---- Frame ----
    public override void _Process(double delta)
    {
        // The save lock is kept alive on real time, also while the garden is paused.
        heartbeat+=(float)delta;if(heartbeat>30){heartbeat=0;Session?.Heartbeat(DateTime.UtcNow);}
        if(CheckMode && checkDriving)return; // the check drives time and input itself
        if(Simulation!=null)Simulation.MoveInput=ReadMove();
        var watch=System.Diagnostics.Stopwatch.StartNew();Advance((float)delta);LastFrameWork=watch.Elapsed.TotalMilliseconds;
    }
    // WASD and arrow keys; diagonals are normalised by the player rules.
    private static NVector2 ReadMove()
    {
        float x=(Input.IsPhysicalKeyPressed(Key.D) || Input.IsPhysicalKeyPressed(Key.Right) ? 1 : 0)-(Input.IsPhysicalKeyPressed(Key.A) || Input.IsPhysicalKeyPressed(Key.Left) ? 1 : 0);
        float y=(Input.IsPhysicalKeyPressed(Key.S) || Input.IsPhysicalKeyPressed(Key.Down) ? 1 : 0)-(Input.IsPhysicalKeyPressed(Key.W) || Input.IsPhysicalKeyPressed(Key.Up) ? 1 : 0);
        return new(x,y);
    }
    // One frame: the simulation runs whole fixed steps of game time, then the scene draws the result.
    internal void Advance(float frameSeconds)
    {
        Simulation?.Advance(frameSeconds);
        Present(Paused ? 0 : frameSeconds);
    }
    // Drawing and interface only: reads the simulation, never changes the Tamagochi.
    private void Present(float dt)
    {
        if(statusLabel==null || Simulation==null)return;
        if(Simulation.AreaVersion!=shownAreaVersion)LoadArea();
        Reconcile();
        foreach(var (id,view) in views)
        {
            var actor=Simulation.Find(id)!;view.Selected=id==TamagochiId;view.Sync(actor.Brain!,dt);view.Sprite.SpeedScale=Paused ? 0 : 1;
            SyncFruit(id,actor.Brain!);
        }
        PlayerView.Sync(Simulation.Player);camera.Position=PlayerView.Position;
        float p=Simulation.TravelProgress;fade.Color=new Color(0,0,0,Simulation.Travelling==null ? 0 : 1-Mathf.Abs(2*p-1));
        statusTime-=dt;
        if(Simulation.LastTravelProblem is {} closed && statusLabel.Text!=closed)ShowMessage(closed,3);
        if(statusTime<=0 && statusLabel.Text.Length>0 && statusTime> -1 && !Paused)statusLabel.Text="";
        RefreshHud();
    }
    internal void SetPaused(bool paused)
    {
        if(Simulation==null || Simulation.Paused==paused)return;
        Simulation.Paused=paused;
        if(paused){statusLabel.Text="Paused · P or Esc to continue";statusTime=0;}else ShowMessage("",0);
        Present(0);
    }
    private void SyncFruit(string id,TinyTamagochiBrain brain)
    {
        if(brain.FruitKind==null){if(fruit.Remove(id,out var old))old.QueueFree();return;}
        if(!fruit.TryGetValue(id,out var sprite))
        {
            string kind=brain.FruitKind;sprite=new Sprite2D{Texture=Art.Picture(TinyPlaceholders.FruitFile(kind),()=>TinyPlaceholders.Fruit(kind)),Offset=new(0,-20),Name="Fruit_"+id};
            ActorsNode!.AddChild(sprite);fruit[id]=sprite;
        }
        var at=brain.FruitAt ?? brain.Position;sprite.Position=new(at.X,at.Y);sprite.Scale=Vector2.One*Mathf.Max(.25f,1-brain.BitesTaken*.2f);
    }

    // ---- Player actions: sent to the simulation as commands; the interface only shows the result ----
    // Pet: a held press or touch is one command; the simulation applies PetState.Pet, its cooldown and reach.
    internal bool TryPet()
    {
        if(Simulation==null || !petArmed)return false;
        petArmed=false;
        var result=Simulation.Pet();
        if(result.Message.Length>0)ShowMessage(result.Message,result.Done ? 2 : 2.5f);
        return result.Done;
    }
    internal void ReleasePet()=>petArmed=true;
    internal string? FeedProblem(string? kind=null)=>Simulation?.FeedProblem(kind) ?? "No Tamagochi here.";
    internal bool Feed(string kind)
    {
        if(Simulation==null)return false;
        var result=Simulation.OfferFruit(kind);
        if(result.Done)fruitRow.Visible=false;
        ShowMessage(result.Message,2.5f);return result.Done;
    }
    internal bool SaveCopy()
    {
        if(Simulation==null)return false;
        var result=Simulation.Save();ShowMessage(result.Message,result.Done ? 4 : 6);return result.Done;
    }
    internal bool CallHere()
    {
        if(Simulation==null)return false;
        var result=Simulation.CallHere();ShowMessage(result.Message,3);Reconcile();return result.Done;
    }
    internal bool Select(string id){if(Simulation==null)return false;var r=Simulation.Select(id);ShowMessage(r.Message,2.5f);RefreshHud();return r.Done;}
    internal void NextTamagochi(){if(Simulation==null)return;var r=Simulation.SelectNext();ShowMessage(r.Message,2.5f);RefreshHud();}
    // E: pet the selected Tamagochi when it is in reach, otherwise select the nearest Tamagochi in reach.
    internal void Interact()
    {
        if(Simulation==null)return;
        if(Simulation.Active is {} a && a.Alive && Simulation.ReachProblem(a)==null){TryPet();return;}
        var near=Simulation.InArea(Simulation.CurrentAreaId).Where(c=>c.Alive && Simulation.ReachProblem(c)==null).OrderBy(c=>NVector2.Distance(c.Position,Simulation.Player.Position)).FirstOrDefault();
        if(near!=null)Select(near.Id);else ShowMessage("Walk up to a Tamagochi to greet it.",2);
    }
    // The topmost garden member drawn under a screen point (the one nearest the viewer wins).
    internal string? MemberAt(Vector2 worldPoint)
    {
        string? best=null;float bestY=float.MinValue;
        foreach(var (id,view) in views)if(view.Hit(view.ToLocal(worldPoint)) && view.Position.Y>bestY){best=id;bestY=view.Position.Y;}
        foreach(var (id,view) in resting)if(new Rect2(view.Position-new Vector2(40,110),new Vector2(80,115)).HasPoint(worldPoint) && view.Position.Y>bestY){best=id;bestY=view.Position.Y;}
        return best;
    }
    // A click or tap: on a Tamagochi selects it (or pets the selected one in reach); on the ground walks there.
    internal void Click(Vector2 worldPoint)
    {
        if(Simulation==null)return;
        if(MemberAt(worldPoint) is {} id)
        {
            if(id==TamagochiId && Simulation.Active?.Alive==true && Simulation.ReachProblem(Simulation.Active)==null)TryPet();
            else Select(id);
            return;
        }
        if(Simulation.Travelling==null && !Paused)Simulation.Player.WalkTo(Simulation.Navigation(Simulation.CurrentAreaId),new(worldPoint.X,worldPoint.Y));
    }

    public override void _UnhandledInput(InputEvent e)
    {
        // Mouse clicks and touches (touch arrives as emulated mouse on phones).
        if(e is InputEventMouseButton {ButtonIndex:MouseButton.Left} click)
        {
            if(click.Pressed){Click(GetGlobalMousePosition());GetViewport().SetInputAsHandled();}
            else ReleasePet();
        }
    }
    public override void _Input(InputEvent e)
    {
        if(e is not InputEventKey {Pressed:true,Echo:false} key || Simulation==null)return;
        switch(key.Keycode)
        {
            case Key.P:case Key.Escape:SetPaused(!Paused);break;
            case Key.E:Interact();ReleasePet();break;
            case Key.Tab:NextTamagochi();break;
            case Key.C:CallHere();break;
            case Key.M:mapButton.ButtonPressed=!mapButton.ButtonPressed;break;
            default:return;
        }
        GetViewport().SetInputAsHandled();
    }
    public override void _Notification(int what)
    {
        // A phone sending the app to the background stops the garden's clock.
        if(what==NotificationApplicationPaused)SetPaused(true);
        if(what==NotificationWMCloseRequest || what==NotificationPredelete)Session?.Dispose();
    }
    public override void _ExitTree()=>Session?.Dispose();

    // ---- Interface (English, touch-sized, anchored so it adapts to any screen) ----
    private void BuildHud()
    {
        var layer=new CanvasLayer{Name="Hud"};AddChild(layer);
        var root=new Control{MouseFilter=Control.MouseFilterEnum.Ignore,Theme=HudTheme()};layer.AddChild(root);root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        fade=new ColorRect{Color=new Color(0,0,0,0),MouseFilter=Control.MouseFilterEnum.Ignore,Name="Fade"};root.AddChild(fade);fade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var info=new PanelContainer{Name="Info"};root.AddChild(info);info.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);info.Position=new(16,16);infoPanel=info;
        var column=new VBoxContainer();info.AddChild(column);column.AddThemeConstantOverride("separation",4);
        nameLabel=Label("",30);stageLabel=Label("",16);moodLabel=Label("",20);column.AddChild(nameLabel);column.AddChild(stageLabel);column.AddChild(moodLabel);
        (fullLabel,fullBar)=Meter(column,"Fullness",new Color("f2a35e"));(energyLabel,energyBar)=Meter(column,"Energy",new Color("6fb6e8"));

        var banner=new PanelContainer{Name="Area"};root.AddChild(banner);banner.AnchorLeft=.5f;banner.AnchorRight=.5f;banner.GrowHorizontal=Control.GrowDirection.Both;banner.OffsetTop=16;
        var bannerColumn=new VBoxContainer();banner.AddChild(bannerColumn);
        areaLabel=Label("",24);areaLabel.HorizontalAlignment=HorizontalAlignment.Center;bannerColumn.AddChild(areaLabel);
        exitsLabel=Label("",14);exitsLabel.HorizontalAlignment=HorizontalAlignment.Center;bannerColumn.AddChild(exitsLabel);

        var corner=new VBoxContainer{Name="Corner"};root.AddChild(corner);corner.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        corner.GrowHorizontal=Control.GrowDirection.Begin;corner.OffsetRight=-16;corner.OffsetTop=16;corner.Alignment=BoxContainer.AlignmentMode.End;
        chooseButton=Big("Next Tamagochi",NextTamagochi,200);corner.AddChild(chooseButton);
        observeButton=Big("Observe",ToggleObserve,200);observeButton.ToggleMode=true;corner.AddChild(observeButton);
        mapButton=Big("Map",null,200);mapButton.ToggleMode=true;corner.AddChild(mapButton);
        mapPanel=new TinyWorldMap{Name="WorldMap",Visible=false,CustomMinimumSize=new(300,250),MouseFilter=Control.MouseFilterEnum.Ignore};corner.AddChild(mapPanel);
        mapButton.Toggled+=on=>mapPanel.Visible=on;

        actions=new VBoxContainer{Name="Actions",Alignment=BoxContainer.AlignmentMode.End};root.AddChild(actions);
        actions.AnchorLeft=.5f;actions.AnchorRight=.5f;actions.AnchorTop=1;actions.AnchorBottom=1;actions.GrowHorizontal=Control.GrowDirection.Both;actions.GrowVertical=Control.GrowDirection.Begin;actions.OffsetBottom=-16;
        statusLabel=Label("",20);statusLabel.HorizontalAlignment=HorizontalAlignment.Center;statusLabel.AutowrapMode=TextServer.AutowrapMode.WordSmart;statusLabel.CustomMinimumSize=new(560,0);
        fruitRow=new HBoxContainer{Alignment=BoxContainer.AlignmentMode.Center,Visible=false,Name="Fruit"};
        var buttons=new HBoxContainer{Alignment=BoxContainer.AlignmentMode.Center};buttons.AddThemeConstantOverride("separation",14);
        petButton=Big("Pet",null,150);petButton.ButtonDown+=()=>TryPet();petButton.ButtonUp+=ReleasePet;
        feedButton=Big("Feed",ToggleFruit,150);callButton=Big("Call here",()=>CallHere(),190);saveButton=Big("Save test copy",()=>SaveCopy(),230);
        buttons.AddChild(petButton);buttons.AddChild(feedButton);buttons.AddChild(callButton);buttons.AddChild(saveButton);
        var hint=Label("WASD / arrows walk · click a Tamagochi to select · E greet · Tab next · C call here · M map · P pause",14);hint.HorizontalAlignment=HorizontalAlignment.Center;
        actions.AddChild(statusLabel);actions.AddChild(fruitRow);actions.AddChild(buttons);actions.AddChild(hint);
    }
    private void ToggleObserve(){bool calm=observeButton.ButtonPressed;actions.Visible=!calm;infoPanel.Modulate=new Color(1,1,1,calm ? .55f : 1);chooseButton.Visible=!calm;observeButton.Text=calm ? "Show actions" : "Observe";}
    private void ToggleFruit()
    {
        if(fruitRow.Visible){fruitRow.Visible=false;return;}
        foreach(Node child in fruitRow.GetChildren()){fruitRow.RemoveChild(child);child.QueueFree();}
        if(FeedProblem() is {} problem){ShowMessage(problem,2.5f);return;}
        foreach(string kind in FeedableFruit)
        {
            int count=Session!.Garden!.FruitCount(kind);if(count<=0)continue;string k=kind;
            var button=new Button{Text="×"+count,Icon=Art.Picture(TinyPlaceholders.FruitFile(k),()=>TinyPlaceholders.Fruit(k)),TooltipText=k,CustomMinimumSize=new(110,64),ExpandIcon=false};
            button.Pressed+=()=>Feed(k);fruitRow.AddChild(button);
        }
        fruitRow.Visible=true;ShowMessage("Choose a fruit from the bag.",3);
    }
    internal void RefreshHud()
    {
        if(Simulation==null || statusLabel==null)return;
        var here=Simulation.CurrentAreaId;var progress=Session?.Garden?.Expedition ?? new();
        var exits=World.Catalog.Routes.Where(r=>r.From==here).Select(r=>(World.IsOpen(r.To,progress) ? "→ " : "✕ ")+World.Title(r.To));
        exitsLabel.Text=string.Join("   ",exits)+$"   ·   {Simulation.InArea(here).Count(a=>a.Alive)} Tamagochi here";
        mapPanel.SetWorld(World,here,progress,Simulation.Actors);
        string? locked=Simulation.ReadOnlyReason;
        if(Simulation.Active is not {} active){petButton.Disabled=feedButton.Disabled=callButton.Disabled=true;return;}
        nameLabel.Text=active.Name;
        string where=active.AreaId==here ? "" : " · in "+World.Title(active.AreaId);
        if(active.State is not {} state || active.Brain is not {} brain)
        {
            stageLabel.Text=active.Status+where;moodLabel.Text="Resting quietly (its life continues in the 3D garden)";fullBar.Value=0;energyBar.Value=0;fullLabel.Text="Fullness –";energyLabel.Text="Energy –";
            petButton.Disabled=feedButton.Disabled=callButton.Disabled=true;
        }
        else
        {
            // Forms without their own 2D picture yet are drawn with the basic one; the real form is named.
            string form=state.Grown ? $" · {state.Specialization} type · {state.Alignment} (basic picture)" : "";
            stageLabel.Text=$"{state.LifeStage}{form}{where}";
            var mood=state.Mood.Snapshot;string doing=brain.Action switch{TinyAction.Walk=>"Walking",TinyAction.Rest=>"Resting",TinyAction.Sleep=>brain.Sleeping ? "Sleeping" : "Settling",TinyAction.Eat=>"Eating",TinyAction.Happy=>"Delighted",TinyAction.Sad=>"Feeling low",_=>"Looking around"};
            moodLabel.Text=$"Mood: {mood.DominantEmotion} · {doing}";
            fullBar.Value=state.Fullness;energyBar.Value=state.Energy;fullLabel.Text=$"Fullness {state.Fullness:0}";energyLabel.Text=$"Energy {state.Energy:0}";
            string? reach=Simulation.ReachProblem(active);
            petButton.Disabled=!brain.CanBePetted || locked!=null || Paused || reach!=null;petButton.TooltipText=locked ?? reach ?? "Pet the Tamagochi";
            string? feed=FeedProblem();feedButton.Disabled=feed!=null || Paused;feedButton.TooltipText=feed ?? "Offer a fruit from the bag";
            callButton.Disabled=active.AreaId==here || locked!=null || Paused;callButton.TooltipText=active.AreaId==here ? $"{active.Name} is here" : $"Bring {active.Name} from {World.Title(active.AreaId)}";
        }
        saveButton.Disabled=Session is not {Writable:true};saveButton.TooltipText=Session?.Writable==true ? "Write the Tiny Garden copy (never the 3D save)" : Session?.Status ?? "";
        chooseButton.Disabled=Simulation.Actors.Count<2 || Paused;
    }
    internal void ShowMessage(string text,float seconds){statusLabel.Text=text;statusTime=seconds;}
    internal string Status=>statusLabel.Text;
    private static Label Label(string text,int size){var label=new Label{Text=text};label.AddThemeFontSizeOverride("font_size",size);return label;}
    private static (Label,ProgressBar) Meter(Container parent,string name,Color fill)
    {
        var label=Label(name,17);parent.AddChild(label);
        var bar=new ProgressBar{MinValue=0,MaxValue=100,ShowPercentage=false,CustomMinimumSize=new(240,16)};
        bar.AddThemeStyleboxOverride("fill",new StyleBoxFlat{BgColor=fill,CornerRadiusTopLeft=8,CornerRadiusTopRight=8,CornerRadiusBottomLeft=8,CornerRadiusBottomRight=8});
        bar.AddThemeStyleboxOverride("background",new StyleBoxFlat{BgColor=new Color(0,0,0,.18f),CornerRadiusTopLeft=8,CornerRadiusTopRight=8,CornerRadiusBottomLeft=8,CornerRadiusBottomRight=8});
        parent.AddChild(bar);return (label,bar);
    }
    private static Button Big(string text,Action? pressed,int width)
    {
        var button=new Button{Text=text,CustomMinimumSize=new(width,64),FocusMode=Control.FocusModeEnum.None};
        if(pressed!=null)button.Pressed+=pressed;return button;
    }
    private static Theme HudTheme()
    {
        var theme=new Theme{DefaultFontSize=22};
        StyleBoxFlat Box(Color c,int r=18)=>new(){BgColor=c,CornerRadiusTopLeft=r,CornerRadiusTopRight=r,CornerRadiusBottomLeft=r,CornerRadiusBottomRight=r,ContentMarginLeft=16,ContentMarginRight=16,ContentMarginTop=10,ContentMarginBottom=10};
        theme.SetStylebox("panel","PanelContainer",Box(new Color(1f,.98f,.92f,.86f)));
        theme.SetStylebox("normal","Button",Box(new Color("fff6df")));theme.SetStylebox("hover","Button",Box(new Color("ffefc4")));
        theme.SetStylebox("pressed","Button",Box(new Color("f7d98b")));theme.SetStylebox("disabled","Button",Box(new Color(1,1,1,.45f)));
        foreach(string type in new[]{"Label","Button"}){theme.SetColor("font_color",type,new Color("3c3a4a"));}
        theme.SetColor("font_disabled_color","Button",new Color(.35f,.35f,.4f,.55f));theme.SetColor("font_hover_color","Button",new Color("3c3a4a"));theme.SetColor("font_pressed_color","Button",new Color("3c3a4a"));
        return theme;
    }
}

// Compact world map: the six areas and the WorldCatalog routes between them, the current area
// highlighted, closed areas greyed, and how many Tamagochi are in each. Only shows; travel is by walking.
public partial class TinyWorldMap : Control
{
    private static readonly Dictionary<string,Vector2> Places=new()
    {
        ["garden"]=new(.5f,.13f),["plaza"]=new(.5f,.45f),["stadium"]=new(.86f,.3f),["coastal-cove"]=new(.84f,.72f),
        [WorldCatalog.Meadow]=new(.18f,.7f),[WorldCatalog.Greenhouse]=new(.18f,.92f)
    };
    private TinyWorldRegistry? world;private string here="";private ExpeditionProgress? progress;private IReadOnlyList<TinyTamagochiActor>? actors;
    public void SetWorld(TinyWorldRegistry w,string current,ExpeditionProgress p,IReadOnlyList<TinyTamagochiActor> list){world=w;here=current;progress=p;actors=list;if(Visible)QueueRedraw();}
    public override void _Draw()
    {
        if(world==null || progress==null)return;var size=Size;
        DrawRect(new Rect2(Vector2.Zero,size),new Color(1,.98f,.92f,.92f));
        Vector2 At(string id)=>Places.TryGetValue(id,out var p) ? new Vector2(16+p.X*(size.X-32),12+p.Y*(size.Y-30)) : size/2;
        foreach(var route in world.Catalog.Routes)DrawLine(At(route.From),At(route.To),new Color("8a8270"),3);
        var font=ThemeDB.FallbackFont;
        foreach(var area in world.Areas)
        {
            bool open=world.IsOpen(area.Id,progress),current=area.Id==here;var p=At(area.Id);
            DrawCircle(p,current ? 13 : 10,current ? new Color("f3c24a") : open ? new Color("8fc48a") : new Color("b0b0b0"));
            int count=actors?.Count(a=>a.AreaId==area.Id) ?? 0;
            DrawString(font,p+new Vector2(-70,26),area.Title+(count>0 ? $" ({count})" : "")+(open ? "" : " ✕"),HorizontalAlignment.Center,140,11,new Color("3c3a4a"));
        }
    }
}
