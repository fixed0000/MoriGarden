using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace Mori.Tiny;

// Tiny Garden 2D prototype. Runs on its own (TinyGarden.tscn); the 3D game (Main.tscn) is untouched.
// One Chao from the shared MoriGarden save lives here, using PetState and its rules.
public partial class TinyGardenGame : Node2D
{
    internal readonly TinyGardenLayout Layout=new();
    internal TinySaveSession? Session {get;private set;}
    internal PetState? Chao {get;private set;}
    internal string ChaoId {get;private set;}="";
    internal TinyChaoBrain? Brain {get;private set;}
    internal TinyChaoView? View {get;private set;}
    internal TinySprites? Art {get;private set;}
    private Node2D world=null!,fruitNode=null!;
    private Sprite2D? fruitSprite;
    private Camera2D camera=null!;
    private Label nameLabel=null!,stageLabel=null!,moodLabel=null!,statusLabel=null!,fullLabel=null!,energyLabel=null!;
    private ProgressBar fullBar=null!,energyBar=null!;
    private Button petButton=null!,feedButton=null!,saveButton=null!,chooseButton=null!,observeButton=null!;
    private HBoxContainer fruitRow=null!;
    private Control actions=null!,infoPanel=null!;
    private bool petArmed=true;
    private float petCooldown,heartbeat,statusTime;
    internal int PetsGiven {get;private set;}
    internal bool CheckMode {get;private set;}
    public static readonly string[] FeedableFruit={FruitKinds.Garden,FruitKinds.Blue,FruitKinds.Yellow,FruitKinds.Red,FruitKinds.Green,FruitKinds.Moonblossom};

    public override void _Ready()
    {
        var args=OS.GetCmdlineUserArgs();CheckMode=args.Contains("--tiny-check");
        GetWindow().Title="Mori · Tiny Garden (2D prototype)";
        // Phones and wide monitors: keep the art's scale, show more around it instead of black bars.
        GetTree().Root.ContentScaleAspect=Window.ContentScaleAspectEnum.Expand;
        RenderingServer.SetDefaultClearColor(new Color("5f9e58").Darkened(.25f)); // matches the hedge-side grass beyond the picture
        if(args.Contains("--tiny-export-templates"))
        {
            int count=TinyPlaceholders.ExportTemplates(ProjectSettings.GlobalizePath("res://TinyGarden/Art/_templates"),Layout);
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
        Session=TinySaveSession.Open(directory,source,DateTime.UtcNow);
        BuildWorld();BuildHud();
        if(Session.Garden==null || Session.Residents.Count==0)
        {
            ShowMessage((Session.Problem ?? "No Chao can live in the Tiny Garden yet (eggs and cocoons stay in the 3D garden).")+"\nThe save was not changed.",9999);
            petButton.Disabled=feedButton.Disabled=saveButton.Disabled=chooseButton.Disabled=true;
            if(CheckMode)RunCheck();
            return;
        }
        string wanted=args.FirstOrDefault(a=>a.StartsWith("--chao="))?["--chao=".Length..] ?? OS.GetEnvironment("MORI_TINY_CHAO");
        Select(Session.ChooseId(string.IsNullOrWhiteSpace(wanted) ? null : wanted));
        ShowMessage(Session.Status,6);
        if(CheckMode)RunCheck();
    }

    private void BuildWorld()
    {
        camera=new Camera2D{Position=new(640,430),Name="Camera",ProcessCallback=Camera2D.Camera2DProcessCallback.Physics};AddChild(camera);camera.MakeCurrent();
        GetViewport().SizeChanged+=FitCamera;FitCamera();
        Art=new TinySprites(new Color("8fc4ef"));
        var ground=new Sprite2D{Texture=Art.Picture("garden/background.png",()=>TinyPlaceholders.Background(Layout)),Centered=false,Name="Background",ZIndex=-10};AddChild(ground);
        var pond=new Sprite2D{Texture=Art.Picture("garden/pond.png",()=>TinyPlaceholders.Pond(Layout)),Position=new(Layout.PondCentre.X,Layout.PondCentre.Y),Name="Pond",ZIndex=-5};AddChild(pond);
        world=new Node2D{YSortEnabled=true,Name="World"};AddChild(world);
        var cushion=new Sprite2D{Texture=Art.Picture("garden/rest_spot.png",TinyPlaceholders.Cushion),Position=new(Layout.RestSpot.X,Layout.RestSpot.Y+12),Name="RestSpot",ZIndex=-4};AddChild(cushion);
        for(int i=0;i<Layout.Flowers.Count;i++)
        {
            int k=i%4;var f=Layout.Flowers[i];
            world.AddChild(new Sprite2D{Texture=Art.Picture($"garden/flower_{k}.png",()=>TinyPlaceholders.Flower(k)),Position=new(f.X,f.Y),Offset=new(0,-22),Name="Flower"+i});
        }
        for(int i=0;i<Layout.Trees.Count;i++)
        {
            int k=i;var tree=Layout.Trees[i];var texture=Art.Picture($"garden/tree_{k}.png",()=>TinyPlaceholders.Tree(k+1));
            world.AddChild(new Sprite2D{Texture=texture,Position=new(tree.At.X,tree.At.Y),Offset=new(0,-texture.GetHeight()/2f+8),Name="Tree"+i});
        }
        fruitNode=new Node2D{Name="Fruit"};world.AddChild(fruitNode);
    }
    private void FitCamera()
    {
        var visible=GetViewportRect().Size;float zoom=Mathf.Min(visible.X/1240f,visible.Y/790f);
        camera.Zoom=Vector2.One*Mathf.Clamp(zoom,.3f,3);
    }

    internal void Select(string id)
    {
        if(Session?.Garden==null)return;
        var chao=Session.Find(id);if(chao==null)return;
        if(Chao!=null && Brain!=null && ChaoId.Length>0)Session.Layout.Positions[ChaoId]=new[]{Brain.Position.X,Brain.Position.Y};
        ClearFruit();
        Chao=chao;ChaoId=id;Session.Layout.SelectedId=id;
        var start=Session.Layout.Positions.TryGetValue(id,out var p) ? new System.Numerics.Vector2(p[0],p[1]) : Layout.RestSpot+new System.Numerics.Vector2(-140,-60);
        Brain=new TinyChaoBrain(Layout,start,CheckMode ? 7 : System.Environment.TickCount);
        string colour=id=="main" ? "Blue" : Session.Garden.GardenEggs.First(e=>e.Id==id).Color;
        Art=new TinySprites(ChaoColour(colour));
        View?.QueueFree();View=new TinyChaoView{Name="Chao"};world.AddChild(View);View.Build(Art);View.Sync(Brain,0);
        RefreshHud();
    }
    private static Color ChaoColour(string name)=>name switch{"Green"=>new("8fd48a"),"Black"=>new("5d6275"),"White"=>new("eef2f6"),"Yellow"=>new("f3dc7a"),"Red"=>new("f08a7e"),"Pink"=>new("f5b3cf"),"Purple"=>new("b9a2e6"),_=>new("8fc4ef")};

    public override void _Process(double delta)
    {
        if(CheckMode && checkDriving)return; // the check drives time itself
        Advance(Mathf.Min((float)delta,.1f));
    }
    // One step of the garden: shared needs and life (PetState.Tick), then 2D behaviour and drawing.
    internal void Advance(float dt)
    {
        petCooldown=Mathf.Max(0,petCooldown-dt);statusTime-=dt;heartbeat+=dt;
        if(heartbeat>30){heartbeat=0;Session?.Heartbeat(DateTime.UtcNow);}
        if(Chao!=null && Brain!=null && View!=null)
        {
            if(Chao.CanAct){Chao.Tick(dt,Brain.Sleeping);Chao.AgeSeconds+=dt;}
            Brain.Update(dt,Chao);View.Sync(Brain,dt);SyncFruit();
            if(Session!=null)Session.Unsaved=true;
        }
        if(statusTime<=0 && statusLabel.Text.Length>0 && statusTime> -1)statusLabel.Text="";
        RefreshHud();
    }
    private void SyncFruit()
    {
        if(Brain==null)return;
        if(Brain.FruitKind==null){ClearFruit();return;}
        if(fruitSprite==null){fruitSprite=new Sprite2D{Texture=Art!.Picture(TinyPlaceholders.FruitFile(Brain.FruitKind),()=>TinyPlaceholders.Fruit(Brain.FruitKind)),Offset=new(0,-20)};fruitNode.AddChild(fruitSprite);}
        var at=Brain.FruitAt ?? Brain.Position;fruitNode.Position=new(at.X,at.Y);
        fruitSprite.Scale=Vector2.One*Mathf.Max(.25f,1-Brain.BitesTaken*.2f);
    }
    private void ClearFruit(){if(fruitSprite!=null){fruitSprite.QueueFree();fruitSprite=null;}}

    // ---- Player actions ----
    // Pet: one reward per press; holding does nothing more, and a short cooldown follows.
    internal bool TryPet()
    {
        if(Chao==null || Brain==null)return false;
        if(!petArmed){return false;}
        petArmed=false;
        if(petCooldown>0)return false;
        if(!Brain.CanBePetted){ShowMessage(Brain.Sleeping ? $"{Chao.Name} is asleep." : $"{Chao.Name} is busy eating.",2.5f);return false;}
        if(!Chao.CanAct)return false;
        Chao.Pet();Brain.ReactHappy();PetsGiven++;petCooldown=1.0f;
        ShowMessage($"{Chao.Name} loves that!",2);return true;
    }
    internal void ReleasePet()=>petArmed=true;
    internal string? FeedProblem(string? kind=null)
    {
        if(Chao==null || Brain==null || Session?.Garden==null)return "No Chao here.";
        if(!Chao.CanAct)return "This Chao cannot eat now.";
        if(Brain.FruitKind!=null)return $"{Chao.Name} is already eating.";
        if(Brain.Sleeping || Brain.Action==TinyAction.Sleep)return $"{Chao.Name} is asleep.";
        if(Chao.Fullness>=96)return $"{Chao.Name} is full.";
        if(kind==null ? FeedableFruit.All(k=>Session.Garden.FruitCount(k)<=0) : Session.Garden.FruitCount(kind)<=0)return "No fruit in the bag.";
        return null;
    }
    // Feed: takes exactly one fruit out of the shared bag, then the Chao walks to it and eats it in bites.
    internal bool Feed(string kind)
    {
        if(FeedProblem(kind) is {} problem){ShowMessage(problem,2.5f);return false;}
        var garden=Session!.Garden!;int before=garden.FruitCount(kind);
        garden.AddFruit(kind,-1);
        if(garden.FruitCount(kind)!=before-1){garden.AddFruit(kind,before-garden.FruitCount(kind));ShowMessage("The bag could not be updated.",3);return false;}
        var wish=Brain!.Position+new System.Numerics.Vector2(Brain.FacingLeft ? -46 : 46,10);
        if(!Brain.OfferFruit(kind,wish)){garden.AddFruit(kind,1);return false;}
        fruitRow.Visible=false;ShowMessage($"You offered {kind.ToLowerInvariant()}.",2.5f);return true;
    }
    internal bool SaveCopy()
    {
        if(Session==null)return false;
        try
        {
            if(Brain!=null)Session.Layout.Positions[ChaoId]=new[]{Brain.Position.X,Brain.Position.Y};
            Session.Save();ShowMessage("Saved: "+Session.WorkingPath,4);return true;
        }
        catch(Exception error){ShowMessage("Not saved: "+error.Message,6);return false;}
    }
    private void NextChao()
    {
        if(Session==null || Brain==null)return;
        if(Brain.Busy){ShowMessage($"{Chao!.Name} is eating. Try again after the meal.",2.5f);return;}
        var list=Session.Residents;if(list.Count<2)return;
        int index=list.ToList().FindIndex(r=>r.Id==ChaoId);Select(list[(index+1)%list.Count].Id);
    }

    public override void _UnhandledInput(InputEvent e)
    {
        // Mouse clicks and touches (touch arrives as emulated mouse on phones): tap the Chao to pet it.
        if(e is InputEventMouseButton {ButtonIndex:MouseButton.Left} click && View!=null)
        {
            if(click.Pressed){var local=View.ToLocal(GetGlobalMousePosition());if(View.Hit(local)){TryPet();GetViewport().SetInputAsHandled();}}
            else ReleasePet();
        }
    }
    public override void _Notification(int what)
    {
        if(what==NotificationWMCloseRequest || what==NotificationPredelete)Session?.Dispose();
    }
    public override void _ExitTree()=>Session?.Dispose();

    // ---- Interface (English, touch-sized, anchored so it adapts to any screen) ----
    private void BuildHud()
    {
        var layer=new CanvasLayer{Name="Hud"};AddChild(layer);
        var root=new Control{MouseFilter=Control.MouseFilterEnum.Ignore,Theme=HudTheme()};layer.AddChild(root);root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var info=new PanelContainer{Name="Info"};root.AddChild(info);info.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);info.Position=new(16,16);infoPanel=info;
        var column=new VBoxContainer();info.AddChild(column);column.AddThemeConstantOverride("separation",4);
        nameLabel=Label("",30);stageLabel=Label("",16);moodLabel=Label("",20);column.AddChild(nameLabel);column.AddChild(stageLabel);column.AddChild(moodLabel);
        (fullLabel,fullBar)=Meter(column,"Fullness",new Color("f2a35e"));(energyLabel,energyBar)=Meter(column,"Energy",new Color("6fb6e8"));

        var corner=new VBoxContainer{Name="Corner"};root.AddChild(corner);corner.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        corner.GrowHorizontal=Control.GrowDirection.Begin;corner.OffsetRight=-16;corner.OffsetTop=16;corner.Alignment=BoxContainer.AlignmentMode.End;
        chooseButton=Big("Next Chao",()=>NextChao(),200);corner.AddChild(chooseButton);
        observeButton=Big("Observe",ToggleObserve,200);observeButton.ToggleMode=true;corner.AddChild(observeButton);

        actions=new VBoxContainer{Name="Actions",Alignment=BoxContainer.AlignmentMode.End};root.AddChild(actions);
        actions.AnchorLeft=.5f;actions.AnchorRight=.5f;actions.AnchorTop=1;actions.AnchorBottom=1;actions.GrowHorizontal=Control.GrowDirection.Both;actions.GrowVertical=Control.GrowDirection.Begin;actions.OffsetBottom=-16;
        statusLabel=Label("",20);statusLabel.HorizontalAlignment=HorizontalAlignment.Center;statusLabel.AutowrapMode=TextServer.AutowrapMode.WordSmart;statusLabel.CustomMinimumSize=new(560,0);
        fruitRow=new HBoxContainer{Alignment=BoxContainer.AlignmentMode.Center,Visible=false,Name="Fruit"};
        var buttons=new HBoxContainer{Alignment=BoxContainer.AlignmentMode.Center};buttons.AddThemeConstantOverride("separation",14);
        petButton=Big("Pet",null,160);petButton.ButtonDown+=()=>TryPet();petButton.ButtonUp+=ReleasePet;
        feedButton=Big("Feed",ToggleFruit,160);saveButton=Big("Save test copy",()=>SaveCopy(),230);
        buttons.AddChild(petButton);buttons.AddChild(feedButton);buttons.AddChild(saveButton);
        actions.AddChild(statusLabel);actions.AddChild(fruitRow);actions.AddChild(buttons);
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
            var button=new Button{Text="×"+count,Icon=Art!.Picture(TinyPlaceholders.FruitFile(k),()=>TinyPlaceholders.Fruit(k)),TooltipText=k,CustomMinimumSize=new(110,64),ExpandIcon=false};
            button.Pressed+=()=>Feed(k);fruitRow.AddChild(button);
        }
        fruitRow.Visible=true;ShowMessage("Choose a fruit from the bag.",3);
    }
    internal void RefreshHud()
    {
        if(Chao==null || Brain==null){return;}
        nameLabel.Text=Chao.Name;stageLabel.Text=$"{Chao.LifeStage} · {Session?.Residents.Count ?? 1} Chao in this save";
        var mood=Chao.Mood.Snapshot;string doing=Brain.Action switch{TinyAction.Walk=>"Walking",TinyAction.Rest=>"Resting",TinyAction.Sleep=>Brain.Sleeping ? "Sleeping" : "Settling",TinyAction.Eat=>"Eating",TinyAction.Happy=>"Delighted",TinyAction.Sad=>"Feeling low",_=>"Looking around"};
        moodLabel.Text=$"Mood: {mood.DominantEmotion} · {doing}";
        fullBar.Value=Chao.Fullness;energyBar.Value=Chao.Energy;fullLabel.Text=$"Fullness {Chao.Fullness:0}";energyLabel.Text=$"Energy {Chao.Energy:0}";
        petButton.Disabled=!Brain.CanBePetted;
        string? feed=FeedProblem();feedButton.Disabled=feed!=null;feedButton.TooltipText=feed ?? "Offer a fruit from the bag";
        saveButton.Disabled=Session is not {Writable:true};saveButton.TooltipText=Session?.Writable==true ? "Write the Tiny Garden copy (never the 3D save)" : Session?.Status ?? "";
        chooseButton.Disabled=(Session?.Residents.Count ?? 0)<2;
    }
    internal void ShowMessage(string text,float seconds){statusLabel.Text=text;statusTime=seconds;}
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
