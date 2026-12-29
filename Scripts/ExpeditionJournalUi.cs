using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The expedition journal: a notebook with a page of finds and a map. It only reads what the Pets remember.
internal sealed partial class ExpeditionJournalUi : CanvasLayer
{
    private static readonly Color Ink=new("4a4034"),Faint=new("8c7d68"),Paper=new("f6eed9"),Line=new("dccfae"),Red=new("c8553d");
    private const int Columns=6;
    private static readonly Dictionary<string,ImageTexture> pictures=new(StringComparer.Ordinal);
    private Control root=null!,findsPage=null!,petsPage=null!,mapPage=null!;
    private Label progressText=null!,title=null!,place=null!,note=null!,mapTitle=null!;
    private VBoxContainer opinions=null!;
    private Button findsTab=null!,petsTab=null!,mapTab=null!;
    private MeadowMap map=null!;
    private SubViewport stage=null!;
    private TextureRect view=null!;
    private Node3D? shown;
    private readonly Dictionary<string,(Button Button,TextureRect Picture,Label Name)> cells=new(StringComparer.Ordinal);
    private PetState? owner;
    private Func<(IReadOnlyList<MeadowMap.Walker>,IReadOnlyList<ExpeditionCrossing>)>? walkers;
    private bool taking;
    internal bool Open=>root.Visible;
    internal string? Selected { get; private set; }
    internal bool MapOpen=>Open && mapPage.Visible;
    internal string TitleText=>title.Text;
    internal string ProgressText=>progressText.Text;
    internal string[] OpinionTexts=>opinions.GetChildren().OfType<HBoxContainer>().Select(r=>string.Join(" ",r.GetChildren().OfType<Label>().Select(l=>l.Text))).ToArray();
    internal int PicturesReady=>pictures.Count;
    internal IReadOnlyList<MeadowMap.Mark> MapMarks=>map.Marks;

    public override void _Ready()
    {
        Layer=9;root=new Control { Visible=false,MouseFilter=Control.MouseFilterEnum.Stop };AddChild(root);root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var shade=new ColorRect { Color=new(.05f,.07f,.05f,.45f),MouseFilter=Control.MouseFilterEnum.Ignore };root.AddChild(shade);shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var middle=new CenterContainer();root.AddChild(middle);middle.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var book=new Control { CustomMinimumSize=new(1080,660) };middle.AddChild(book);
        Box(book,new(0,0,1080,660),new("7a5236"),18,new("5b3b26"),3);
        Box(book,new(14,14,1052,632),new("cdbd97"),8);Box(book,new(18,12,1044,632),Paper,8);
        // The fold between two pages.
        for(int i=0;i<9;i++){float strength=(9-i)*.012f;foreach(int side in new[]{-1,1})Add(book,new ColorRect { Color=new(.35f,.25f,.12f,strength),MouseFilter=Control.MouseFilterEnum.Ignore },new(side<0 ? 533-i*4 : 537+i*4,12,4,632));}
        Say(book,"EXPEDITION JOURNAL",25,new(48,28,400,34),Ink);progressText=Say(book,"",15,new(48,62,440,22),Faint);
        findsTab=Tab(book,"Finds",556,()=>Turn(false));petsTab=Tab(book,"Pets",623,TurnToPets);momentsTab=Tab(book,"Moments",684,TurnToMoments);giftsTab=Tab(book,"Gifts",775,TurnToGifts);photosTab=Tab(book,"Photos",836,TurnToPhotos);mapTab=Tab(book,"Map",909,()=>Turn(true));
        foreach(var (tab,wide) in new[]{(findsTab,61),(petsTab,55),(momentsTab,85),(giftsTab,55),(photosTab,67),(mapTab,52)})tab.Size=new(wide,32);
        var close=Tab(book,"Close",970,Close);close.Name="Close";
        findsPage=new Control { MouseFilter=Control.MouseFilterEnum.Ignore };Add(book,findsPage,new(0,0,1080,660));
        mapPage=new Control { MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false };Add(book,mapPage,new(0,0,1080,660));
        petsPage=new Control { MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false };Add(book,petsPage,new(0,0,1080,660));
        momentsPage=new Control { MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false };Add(book,momentsPage,new(0,0,1080,660));
        photosPage=new Control { MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false };Add(book,photosPage,new(0,0,1080,660));
        BuildFinds();BuildPets();BuildMoments();BuildGifts(book);BuildPhotos();BuildMap();MeadowMap.Prepare();
    }
    private static T Add<T>(Control parent,T child,Rect2 at) where T:Control { child.Position=at.Position;child.Size=at.Size;parent.AddChild(child);return child; }
    private static StyleBoxFlat Style(Color color,int corner,Color? border=null,int width=0)
    {
        var style=new StyleBoxFlat { BgColor=color,AntiAliasing=true };style.SetCornerRadiusAll(corner);
        if(border is {} edge){style.BorderColor=edge;style.SetBorderWidthAll(width);}
        return style;
    }
    private static Panel Box(Control parent,Rect2 at,Color color,int corner,Color? border=null,int width=0)
    { var panel=Add(parent,new Panel { MouseFilter=Control.MouseFilterEnum.Ignore },at);panel.AddThemeStyleboxOverride("panel",Style(color,corner,border,width));return panel; }
    private static Label Say(Control parent,string text,int size,Rect2 at,Color color)
    { var label=Add(parent,new Label { Text=text,MouseFilter=Control.MouseFilterEnum.Ignore },at);label.AddThemeFontSizeOverride("font_size",size);label.AddThemeColorOverride("font_color",color);return label; }
    private static void Dress(Button button,Color plain,Color over,Color focus)
    {
        button.AddThemeStyleboxOverride("normal",Style(plain,8,Line,1));button.AddThemeStyleboxOverride("hover",Style(over,8,Faint,1));
        button.AddThemeStyleboxOverride("pressed",Style(over,8,Red,2));button.AddThemeStyleboxOverride("hover_pressed",Style(over,8,Red,2));button.AddThemeStyleboxOverride("focus",Style(new(0,0,0,0),8,focus,2));
        foreach(string state in new[]{"font_color","font_hover_color","font_pressed_color","font_focus_color","font_hover_pressed_color"})button.AddThemeColorOverride(state,Ink);
    }
    private static Button Tab(Control book,string text,float x,Action press)
    { var tab=Add(book,new Button { Text=text },new(x,28,72,32));Dress(tab,new("ece0c2"),new("fbf6e8"),Red);tab.Pressed+=press;return tab; }

    private Button meadowTab=null!,beachTab=null!;
    // Which place the page of finds shows now.
    internal bool Beach { get; private set; }
    private static IReadOnlyList<MeadowFind> Finds(bool beach)=>beach ? BeachDiscoveries.All : MeadowDiscoveries.All;
    private static IEnumerable<MeadowFind> Everything=>MeadowDiscoveries.All.Concat(BeachDiscoveries.All);
    internal void ShowPlace(bool beach)
    {
        Beach=beach;CountFinds();foreach(bool place in new[]{false,true})foreach(var find in Finds(place))cells[find.Id].Button.Visible=place==beach;
        Dress(meadowTab,beach ? new("ece0c2") : new Color("ffffff"),new("fbf6e8"),Red);Dress(beachTab,beach ? new Color("ffffff") : new("ece0c2"),new("fbf6e8"),Red);
        if(owner!=null && Selected is {} id && (BeachDiscoveries.Find(id)!=null)!=beach)Select(Finds(beach).FirstOrDefault(f=>Page(f)==JournalPage.Studied)?.Id ?? Finds(beach)[0].Id);
    }
    private void BuildFinds()
    {
        // Two places, one page each: the same grid shows the meadow or the beach.
        meadowTab=Tab(findsPage,"Meadow",386,()=>ShowPlace(false));beachTab=Tab(findsPage,"Beach",462,()=>ShowPlace(true));
        foreach(var tab in new[]{meadowTab,beachTab}){tab.Position=new(tab.Position.X,56);tab.Size=new(72,30);}
        foreach(bool beach in new[]{false,true})
        for(int i=0;i<Finds(beach).Count;i++)
        {
            var find=Finds(beach)[i];string id=find.Id;
            var cell=Add(findsPage,new Button { ToggleMode=true,ClipContents=true },new(46+i%Columns*80,96+i/Columns*132,75,124));Dress(cell,new("fbf6e8"),new("ffffff"),Red);
            var picture=Add(cell,new TextureRect { ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=Control.MouseFilterEnum.Ignore },new(3,6,69,72));
            var name=Say(cell,"",11,new(3,82,69,38),Ink);name.HorizontalAlignment=HorizontalAlignment.Center;name.VerticalAlignment=VerticalAlignment.Center;name.AutowrapMode=TextServer.AutowrapMode.WordSmart;name.Size=new(69,38);
            cell.Pressed+=()=>Select(id);cell.FocusEntered+=()=>Select(id);cells[id]=(cell,picture,name);
        }
        Box(findsPage,new(572,84,472,260),new("e9f0dc"),12,Line,2);
        stage=new SubViewport { Size=new(944,520),OwnWorld3D=true,TransparentBg=true,Msaa3D=Viewport.Msaa.Msaa4X,RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled };AddChild(stage);Light(stage);
        view=Add(findsPage,new TextureRect { Texture=stage.GetTexture(),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=Control.MouseFilterEnum.Ignore },new(572,84,472,260));
        title=Say(findsPage,"",27,new(580,352,460,38),Ink);place=Say(findsPage,"",15,new(580,390,460,22),Faint);
        note=Say(findsPage,"",17,new(580,418,456,50),Ink);note.AutowrapMode=TextServer.AutowrapMode.WordSmart;note.Size=new(456,50);
        Add(findsPage,new ColorRect { Color=Line,MouseFilter=Control.MouseFilterEnum.Ignore },new(580,474,456,2));
        var scroll=Add(findsPage,new ScrollContainer { HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled },new(580,484,456,146));
        opinions=new VBoxContainer { SizeFlagsHorizontal=Control.SizeFlags.ExpandFill };opinions.AddThemeConstantOverride("separation",3);scroll.AddChild(opinions);
    }
    private void BuildMap()
    {
        // The fold must not cut the map in two: this sheet is glued over it.
        Box(mapPage,new(168,92,744,546),new("e4d6b2"),6,Line,2);
        map=Add(mapPage,new MeadowMap { MouseFilter=Control.MouseFilterEnum.Stop },new(205,98,670,534));
        map.Chosen=id=>{Turn(false);cells[id].Button.GrabFocus();};
        mapTitle=Say(mapPage,"",14,new(48,104,108,300),Faint);mapTitle.AutowrapMode=TextServer.AutowrapMode.WordSmart;mapTitle.Size=new(108,300);
        mapTitle.Text="Every find your Pets have studied is marked here.\n\nChoose a mark to open its page.";
    }
    private static void Light(SubViewport port)
    {
        port.AddChild(new WorldEnvironment { Environment=new() { BackgroundMode=Godot.Environment.BGMode.ClearColor,AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=new("e6ecf2"),AmbientLightEnergy=.75f } });
        port.AddChild(new DirectionalLight3D { RotationDegrees=new(-46,-34,0),LightEnergy=1.05f,LightColor=new("fff2dc") });
        port.AddChild(new Camera3D { Name="Eye",Fov=26 });
    }
    // A model on its own, seen from a little above, always the same size in the frame.
    private static Node3D Show(SubViewport port,string model)
    {
        var box=MeadowFindArt.Bounds(model);var turn=new Node3D();port.AddChild(turn);var centre=box.GetCenter();
        MeadowFindArt.Attach(turn,model,new(Basis.Identity,-centre));
        float radius=box.Size.Length()*.5f,wide=(float)port.Size.X/port.Size.Y;
        var eye=port.GetNode<Camera3D>("Eye");float need=Mathf.Max(box.Size.Y*.5f+radius*.16f,radius*.92f/Mathf.Max(1,wide))/Mathf.Tan(Mathf.DegToRad(13));
        var from=new Vector3(.25f,.42f,1).Normalized()*(need+radius*.75f);eye.LookAtFromPosition(from,Vector3.Zero);eye.Near=.02f;eye.Current=true;return turn;
    }
    // One small portrait for each find, made while the journal is open for the first time.
    private async void TakePictures()
    {
        if(taking || DisplayServer.GetName()=="headless")return;taking=true;
        var port=new SubViewport { Size=new(230,240),OwnWorld3D=true,TransparentBg=true,Msaa3D=Viewport.Msaa.Msaa4X,RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled };AddChild(port);Light(port);
        foreach(var find in Everything)
        {
            if(pictures.ContainsKey(find.Id))continue;
            var model=Show(port,find.Model);model.Rotation=new(0,.35f,0);port.RenderTargetUpdateMode=SubViewport.UpdateMode.Once;
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            if(!IsInsideTree())return;
            var image=port.GetTexture().GetImage();model.QueueFree();port.RemoveChild(model);
            pictures[find.Id]=ImageTexture.CreateFromImage(image);cells[find.Id].Picture.Texture=pictures[find.Id];PictureReady?.Invoke();
        }
        port.QueueFree();taking=false;
    }
    internal void Show(PetState save,Func<(IReadOnlyList<MeadowMap.Walker>,IReadOnlyList<ExpeditionCrossing>)> party,string? id=null,bool atBeach=false)
    {
        owner=save;walkers=party;root.Show();Refresh();TakePictures();
        Selected=null;// The latest page; where nothing was found yet, the first one of the place the player is in.
        id??=Everything.Where(f=>Page(f)==JournalPage.Studied).OrderByDescending(f=>Latest(f.Id)).FirstOrDefault()?.Id ?? Finds(atBeach)[0].Id;
        Turn(false);Select(id);cells[id].Button.GrabFocus();
    }
    private double Latest(string id)=>owner!.Expedition.Discoveries.Values.Max(m=>m.Find(id)?.StudiedAt ?? -1);
    private JournalPage Page(MeadowFind find)=>ExpeditionJournal.Page(owner!.Expedition,find.Id);
    internal void Close(){root.Hide();HidePhotos();HideGifts();ClearPortrait();stage.RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled;walkers=null;}
    internal void Turn(bool toMap)
    {
        HidePhotos();HideGifts();petsPage.Visible=momentsPage.Visible=false;Dress(momentsTab,new("ece0c2"),new("fbf6e8"),Red);ClearPortrait();Dress(petsTab,new("ece0c2"),new("fbf6e8"),Red);findsPage.Visible=!toMap;mapPage.Visible=toMap;CountFinds();stage.RenderTargetUpdateMode=toMap ? SubViewport.UpdateMode.Disabled : SubViewport.UpdateMode.Always;
        Dress(findsTab,toMap ? new("ece0c2") : new Color("ffffff"),new("fbf6e8"),Red);Dress(mapTab,toMap ? new Color("ffffff") : new("ece0c2"),new("fbf6e8"),Red);
        map.Selected=Selected;
    }
    private int foundCount,beachCount;
    private void CountFinds()=>progressText.Text=Beach && !mapPage.Visible ? $"Coastal Cove  ·  {beachCount} of {BeachDiscoveries.All.Count} found" : $"Windfall Meadow  ·  {foundCount} of {MeadowDiscoveries.All.Count} found";
    private void Refresh()
    {
        int found=0,onBeach=0;var marks=new List<MeadowMap.Mark>();
        foreach(var find in Everything)
        {
            var page=Page(find);bool known=page==JournalPage.Studied;var cell=cells[find.Id];bool beach=find.Id.StartsWith("cove/",StringComparison.Ordinal);if(known){if(beach)onBeach++;else found++;}
            cell.Name.Text=known ? find.Title : page==JournalPage.Noticed ? "Seen from afar" : "?";cell.Name.AddThemeColorOverride("font_color",known ? Ink : Faint);
            if(pictures.TryGetValue(find.Id,out var picture))cell.Picture.Texture=picture;
            // A find nobody has come close to is only a shadow on the page.
            cell.Picture.Modulate=known ? Colors.White : new(.10f,.09f,.07f,page==JournalPage.Noticed ? .42f : .16f);
            if(!beach)marks.Add(new(find.Id,MeadowDiscoveries.Spot(find),new(find.Spark),known));
        }
        foundCount=found;beachCount=onBeach;CountFinds();map.Marks=marks;
        // Bushes somebody of the team has eaten from.
        map.Food=BerryBush.Places.Where(b=>owner!=null && owner.Expedition.Discoveries.Values.Any(m=>m.Find(b.Id)?.Visits>0)).Select(b=>(b.At,new Color(b.Kind.Color))).ToArray();
    }
    internal void Select(string id)
    {
        if(owner==null || Selected==id)return;
        bool sea=BeachDiscoveries.Find(id)!=null;if(sea!=Beach || !cells[id].Button.Visible){Selected=id;ShowPlace(sea);}
        Selected=id;map.Selected=id;foreach(var (key,cell) in cells)cell.Button.SetPressedNoSignal(key==id);
        var find=MeadowDiscoveries.Find(id)!;var page=Page(find);bool known=page==JournalPage.Studied;
        if(shown!=null){stage.RemoveChild(shown);shown.QueueFree();}
        shown=Show(stage,find.Model);view.Modulate=known ? Colors.White : new(.10f,.09f,.07f,page==JournalPage.Noticed ? .5f : .22f);
        title.Text=known ? find.Title : "Not found yet";place.Text=known ? $"{find.Place}  ·  {ExpeditionJournal.Kind(find.Kind)}" : "Look around: "+find.Place;
        note.Text=known ? find.Note : page==JournalPage.Noticed ? "One of your Pets has seen something there, but nobody came close." : "Walk there with your Pets. What do they think of it?";
        foreach(var row in opinions.GetChildren()){opinions.RemoveChild(row);row.QueueFree();}
        if(!known)return;
        // Anyone hatched counts here, also a Pet that sleeps or stays at school.
        var names=Household(owner).Select(p=>(p.Id,p.State.Name));
        var said=ExpeditionJournal.Opinions(owner.Expedition,id,names);
        foreach(var opinion in said)
        {
            var row=new HBoxContainer();row.AddThemeConstantOverride("separation",10);opinions.AddChild(row);
            row.AddChild(new FeelingDot { CustomMinimumSize=new(20,20),Feeling=opinion.Feeling });
            foreach(var (text,color,width) in new[]{(opinion.Name,Ink,110f),(ExpeditionJournal.Thinks(opinion),Faint,0f)})
            {var label=new Label { Text=text,CustomMinimumSize=new(width,0) };label.AddThemeFontSizeOverride("font_size",17);label.AddThemeColorOverride("font_color",color);row.AddChild(label);}
        }
        if(said.Count==0){var label=new Label { Text="Nobody remembers what they thought of it." };label.AddThemeFontSizeOverride("font_size",16);label.AddThemeColorOverride("font_color",Faint);opinions.AddChild(label);}
    }
    public override void _Process(double delta)
    {
        ShowStory((float)delta);
        if(!Open)return;
        portrait?.Move((float)delta);
        if(shown!=null)shown.Rotation=new(0,shown.Rotation.Y+(float)delta*.45f,0);
        if(mapPage.Visible && walkers!=null)(map.Walkers,map.Crossings)=walkers();
    }
    // A tiny drawn sign for a feeling: no font has to know it.
    private partial class FeelingDot : Control
    {
        internal TamagochiFindFeeling? Feeling;
        public override void _Draw()
        {
            var c=Size/2;
            Color color=Feeling switch{TamagochiFindFeeling.Loves=>new("e0567a"),TamagochiFindFeeling.Likes or TamagochiFindFeeling.Proud=>new("7fae4e"),TamagochiFindFeeling.Amazed=>new("eab23c"),
                TamagochiFindFeeling.Dislikes=>new("8a6fb0"),TamagochiFindFeeling.Scared=>new("5a7fb5"),_=>new("b3a78f")};
            if(Feeling==TamagochiFindFeeling.Loves)
            {
                DrawCircle(c+new Vector2(-3.6f,-2),4.4f,color);DrawCircle(c+new Vector2(3.6f,-2),4.4f,color);DrawColoredPolygon(new[]{c+new Vector2(-7.6f,.2f),c+new Vector2(7.6f,.2f),c+new Vector2(0,8.5f)},color);return;
            }
            DrawCircle(c,8,color);var face=new Color("fffaf0");
            foreach(int side in new[]{-1,1})DrawCircle(c+new Vector2(side*2.8f,-1.8f),1.3f,face);
            if(Feeling is TamagochiFindFeeling.Likes or TamagochiFindFeeling.Proud)DrawArc(c+new Vector2(0,.6f),3.6f,.35f,Mathf.Pi-.35f,10,face,1.5f,true);
            else if(Feeling==TamagochiFindFeeling.Amazed)DrawCircle(c+new Vector2(0,3.2f),1.8f,face);
            else if(Feeling is TamagochiFindFeeling.Dislikes or TamagochiFindFeeling.Scared)DrawArc(c+new Vector2(0,6),3.6f,Mathf.Pi+.45f,Mathf.Tau-.45f,10,face,1.5f,true);
            else DrawLine(c+new Vector2(-3,3),c+new Vector2(3,3),face,1.5f,true);
        }
    }
}
