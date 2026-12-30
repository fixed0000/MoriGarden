using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// Choosing: who competes (left), in what (middle: category, then course), on which level and for what (right).
internal partial class StadiumUi
{
    private OptionButton pets=null!;
    private SubViewport preview=null!;
    private Node3D? previewRoot;
    private ImportedTamagochi? previewArt;
    private PetState? previewState;
    private AbilityTable abilities=null!;
    private Label petLine=null!,medalLine=null!,courseTitle=null!,courseNote=null!,goodAt=null!,info=null!,levelTitle=null!;
    private MedalShelf shelf=null!;
    private Button raceMode=null!,karateMode=null!,enter=null!;
    private Control chips=null!,cards=null!,levels=null!;
    private TextureRect picture=null!;
    private string[] petIds=Array.Empty<string>();
    private SportMode mode=SportMode.Race;
    private string category=SportsCatalog.Beginner,course="crab-pool",rank="karate-beginner";
    private readonly Dictionary<string,int> chosenLevel=new();
    internal SportsEvent? Chosen {get;private set;}
    internal string Category=>category;
    private ExpeditionPet? Pet=>pets.Selected>=0 && pets.Selected<petIds.Length ? ExpeditionRoster.Free(owner()).FirstOrDefault(p=>p.Id==petIds[pets.Selected]) : null;

    private void BuildMenu()
    {
        var shade=new ColorRect{Color=new(.04f,.10f,.09f,.55f)};menu.AddChild(shade);shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var panel=GameMenu.Card(menu,new(24,34,1232,732));
        GameMenu.Say(panel,"Tamagochi Stadium",30,new(26,14,500,44),GameMenu.Leaf);
        GameMenu.Say(panel,"Tab / arrows  move     Enter  choose     Esc  back",13,new(760,28,446,22),GameMenu.Faint).HorizontalAlignment=HorizontalAlignment.Right;
        // Who.
        pets=new OptionButton{Position=new(26,70),Size=new(272,38),ClipText=true};GameMenu.Dress(pets);panel.AddChild(pets);pets.ItemSelected+=_=>Refresh();
        var frame=new Panel{Position=new(26,116),Size=new(272,196)};frame.AddThemeStyleboxOverride("panel",GameMenu.Style(new("dfead9"),14,GameMenu.Line,1));panel.AddChild(frame);
        var window=new SubViewportContainer{Position=new(4,4),Size=new(264,188),Stretch=true};frame.AddChild(window);
        preview=new SubViewport{Size=new(264,188),OwnWorld3D=true,TransparentBg=true,Msaa3D=Viewport.Msaa.Msaa4X,RenderTargetUpdateMode=SubViewport.UpdateMode.WhenVisible};window.AddChild(preview);
        petLine=GameMenu.Say(panel,"",14,new(28,318,270,22),GameMenu.Faint);
        abilities=new AbilityTable{Position=new(26,344),Size=new(272,190),MouseFilter=Control.MouseFilterEnum.Ignore};panel.AddChild(abilities);
        GameMenu.Say(panel,"Jewel medals",16,new(28,544,270,24),GameMenu.Ink);
        shelf=new MedalShelf{Position=new(26,570),Size=new(272,46)};panel.AddChild(shelf);shelf.Changed+=()=>{Worn?.Invoke();RefreshPet();};
        medalLine=GameMenu.Say(panel,"",13,new(28,620,270,40),GameMenu.Faint,true);
        // In what.
        raceMode=Choice(panel,"Races",new(322,70,120,38),()=>Mode(SportMode.Race));karateMode=Choice(panel,"Karate",new(450,70,120,38),()=>Mode(SportMode.Karate));cupMode=Choice(panel,"Championships",new(578,70,160,38),()=>{cups=true;sure=false;Refresh();});cupMode.Name="ModeCups";
        chips=new Control{Position=new(322,118),Size=new(566,36),MouseFilter=Control.MouseFilterEnum.Ignore};panel.AddChild(chips);
        cards=new Control{Position=new(322,166),Size=new(566,540),MouseFilter=Control.MouseFilterEnum.Ignore};panel.AddChild(cards);
        // On which level and for what.
        picture=new TextureRect{Position=new(912,70),Size=new(294,166),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered,ClipContents=true};panel.AddChild(picture);
        courseTitle=GameMenu.Say(panel,"",24,new(912,242,294,36),GameMenu.Ink);courseNote=GameMenu.Say(panel,"",14,new(912,276,294,62),GameMenu.Faint,true);
        goodAt=GameMenu.Say(panel,"",15,new(912,346,294,24),GameMenu.Leaf);levelTitle=GameMenu.Say(panel,"Level",15,new(912,374,294,22),GameMenu.Ink);
        levels=new Control{Position=new(912,398),Size=new(294,46),MouseFilter=Control.MouseFilterEnum.Ignore};panel.AddChild(levels);
        info=GameMenu.Say(panel,"",15,new(912,454,294,206),GameMenu.Ink,true);info.AddThemeConstantOverride("line_spacing",3);
        enter=new Button{Text="Enter",Position=new(912,668),Size=new(186,46)};GameMenu.Dress(enter,true,19);panel.AddChild(enter);enter.Pressed+=()=>{if(cups){StartChampionship?.Invoke(Pet?.Id ?? "",championship);return;}if(Pet is {} pet && Chosen is {} e)Start?.Invoke(pet.Id,e.Id);};
        var back=new Button{Text="Back",Position=new(1108,668),Size=new(98,46)};GameMenu.Dress(back,false,17);panel.AddChild(back);back.Pressed+=()=>Leave?.Invoke();
    }
    // A medal was put on or taken off: the garden keeps it.
    internal Action? Worn;
    private static Button Choice(Control root,string text,Rect2 at,Action action)
    {var b=new Button{Text=text,Position=at.Position,Size=at.Size,ToggleMode=true};GameMenu.Dress(b);Chosenly(b);root.AddChild(b);b.Pressed+=action;return b;}
    // A toggle that is on looks chosen.
    private static void Chosenly(Button b)
    {
        foreach(string state in new[]{"pressed","hover_pressed"})b.AddThemeStyleboxOverride(state,GameMenu.Style(GameMenu.Leaf,12,GameMenu.Leaf,1));
        foreach(string state in new[]{"font_pressed_color","font_hover_pressed_color"})b.AddThemeColorOverride(state,GameMenu.Cream);
    }
    internal void Open()
    {
        HideAll();menu.Show();var roster=ExpeditionRoster.Free(owner());petIds=roster.Select(p=>p.Id).ToArray();pets.Clear();foreach(var p in roster)pets.AddItem(p.State.Name+"  ·  "+p.State.LifeStage);
        int selected=Array.IndexOf(petIds,owner().Stadium.LastPet);if(petIds.Length>0)pets.Select(Math.Max(0,selected));Refresh();pets.GrabFocus();
    }
    internal void Select(string petId,SportMode wanted)
    {int index=Array.IndexOf(petIds,petId);if(index>=0)pets.Select(index);cups=false;mode=wanted;Refresh();}
    internal void Choose(string wantedCategory,string wantedCourse,int level)
    {
        cups=false;mode=SportMode.Race;category=wantedCategory;if(SportsCatalog.Course(wantedCourse)!=null){course=wantedCourse;chosenLevel[course]=level;}
        Refresh();
    }
    private void Mode(SportMode wanted){cups=false;mode=wanted;Refresh();}
    // Everything that depends on the choice is written anew.
    private void Refresh()
    {
        raceMode.SetPressedNoSignal(!cups && mode==SportMode.Race);karateMode.SetPressedNoSignal(!cups && mode==SportMode.Karate);cupMode.SetPressedNoSignal(cups);
        courseTitle.AddThemeFontSizeOverride("font_size",24);Clear(chips);Clear(cards);RefreshPet();if(cups){RefreshChampionships();return;}
        if(mode==SportMode.Race)
        {
            float x=0;foreach(string name in SportsCatalog.RaceCategories.Concat(SportsCatalog.FutureCategories))
            {
                bool open=SportsCatalog.CategoryOpen(owner(),name);string kind=name;var chip=Choice(chips,name,new(x,0,106,34),()=>{category=kind;var first=SportsCatalog.In(kind).FirstOrDefault();if(first!=null && SportsCatalog.Course(course)?.Category!=kind)course=first.Id;Refresh();});
                chip.SetPressedNoSignal(name==category);if(!open)chip.AddThemeColorOverride("font_color",GameMenu.Faint);chip.TooltipText=open ? "" : SportsCatalog.CategoryRequirement(name);chip.Name="Category"+name;x+=115;
            }
            if(SportsCatalog.FutureCategories.Contains(category)){Future();return;}
            var list=SportsCatalog.In(category).ToArray();if(list.All(c=>c.Id!=course))course=list[0].Id;
            Lay(list.Length,(i,at)=>{var c=list[i];Card(at,c.Id,c.Title,c.Ratings.Length,SportsCatalog.CategoryOpen(owner(),category),c.Id==course,()=>{course=c.Id;Refresh();});});
        }
        else Lay(4,(i,at)=>{string id="karate-"+SportsCatalog.KarateRanks[i].ToLowerInvariant();var e=SportsCatalog.Find(id)!;Card(at,id,SportsCatalog.KarateRanks[i],0,Pet is {} p && SportsCatalog.Open(e,owner(),p.State),id==rank,()=>{rank=id;Refresh();});});
        RefreshCourse();
    }
    private static void Clear(Control box){foreach(var child in box.GetChildren()){box.RemoveChild(child);child.QueueFree();}}
    private void Lay(int count,Action<int,Rect2> put)
    {
        int columns=count<=4 ? 2 : 3,rows=(count+columns-1)/columns;const float gap=12;float w=(cards.Size.X-gap*(columns-1))/columns,h=(cards.Size.Y-gap*(rows-1))/rows;
        for(int i=0;i<count;i++)put(i,new(i%columns*(w+gap),i/columns*(h+gap),w,h));
    }
    private void Card(Rect2 at,string id,string title,int count,bool open,bool chosen,Action action)
    {
        var card=new StadiumCard{Position=at.Position,Size=at.Size,Name="Card-"+id,Title=title,Picture=StadiumPictures.Get(id),Open=open,Chosen=chosen,Medal=SportsCatalog.Course(id)?.Category==SportsCatalog.Jewel ? "jewel-"+id : "",
            Levels=Enumerable.Range(1,count).Select(l=>SportsCatalog.Won(owner(),"race-"+id+"-"+l)).ToArray()};
        card.Own=card.Medal.Length>0 ? Pet?.State.Athletics.Medals.Contains(card.Medal)==true : count>0 ? SportsCatalog.Course(id) is {} c && Pet?.State.Athletics.Cups.Contains("race-"+id+"-"+c.Ratings.Length)==true : Pet?.State.Athletics.Cups.Contains(id)==true;
        cards.AddChild(card);card.Pressed+=action;
    }
    private void RefreshPet()
    {
        var pet=Pet;if(!ReferenceEquals(previewState,pet?.State))BuildPreview(pet);else if(previewArt!=null)TamagochiWear.Sync(previewArt,previewState!);
        var suggested=cups ? new[]{"Stamina"} : mode==SportMode.Race ? SportsCatalog.Course(course)?.Suggested ?? Array.Empty<string>() : new[]{"Power","Stamina"};abilities.Show(pet?.State,suggested);shelf.Show(pet?.State);
        petLine.Text=pet==null ? "" : $"Energy {pet.State.Energy:0} / 100"+(pet.State.Energy<15 ? "  ·  needs a rest" : "");
        medalLine.Text=pet==null ? "" : JewelMedals.Of(pet.State.Athletics.WornMedal) is {} worn ? "Wears the "+worn.Title+" Medal. Click it to take it off." : JewelMedals.Won(pet.State).Length>0 ? "Click a medal to wear it in the garden." : "Win level 5 of a Jewel course to earn its medal.";
    }
    private void Future()
    {
        bool open=SportsCatalog.CategoryOpen(owner(),category);int have=SportsCatalog.In(SportsCatalog.Jewel).Count(c=>SportsCatalog.Won(owner(),"race-"+c.Id+"-"+c.Ratings.Length));
        var note=new Panel{Size=new(cards.Size.X,250)};note.AddThemeStyleboxOverride("panel",GameMenu.Style(new("f4ead0"),16,GameMenu.Line,1));cards.AddChild(note);
        GameMenu.Say(note,category+" Races",24,new(24,18,500,36),GameMenu.Ink);
        GameMenu.Say(note,open ? "Your garden has been invited. The gates of these races are not open yet: they will come later." : SportsCatalog.CategoryRequirement(category)+"\n\nWon so far: "+have+" of 6.",17,new(24,64,516,110),GameMenu.Faint,true);
        var row=new MedalShelf{Position=new(20,182),Size=new(400,50),ByGarden=owner()};note.AddChild(row);row.Show(null);
        Chosen=null;enter.Disabled=true;enter.Text="Not open yet";picture.Texture=null;courseTitle.Text=category;courseNote.Text=open ? "Invited" : "Locked";goodAt.Text="";levelTitle.Text="";info.Text="";Clear(levels);
    }
    private void RefreshCourse()
    {
        Clear(levels);var pet=Pet;SportsEvent e;enter.Text="Enter";
        if(mode==SportMode.Race)
        {
            var c=SportsCatalog.Course(course)!;var all=SportsCatalog.Events.Where(x=>x.Course==course).ToArray();
            // Without a choice of one's own: the first level that is still to be won.
            int level=chosenLevel.TryGetValue(course,out int wished) ? Math.Clamp(wished,1,all.Length) : all.FirstOrDefault(x=>!SportsCatalog.Won(owner(),x.Id))?.Level ?? all.Length;e=all[level-1];
            float w=(294-6f*(all.Length-1))/all.Length;
            foreach(var one in all)
            {
                bool open=SportsCatalog.Open(one,owner()),won=SportsCatalog.Won(owner(),one.Id);int number=one.Level;
                var b=Choice(levels,won ? number+" ★" : number.ToString(),new((number-1)*(w+6),0,w,42),()=>{chosenLevel[course]=number;Refresh();});b.Name="Level"+number;b.SetPressedNoSignal(number==level);if(!open)b.AddThemeColorOverride("font_color",new(GameMenu.Ink,.35f));
            }
            picture.Texture=StadiumPictures.Get(course);courseTitle.Text=c.Title;courseNote.Text=c.Note;goodAt.Text="Good at:  "+string.Join("  ·  ",c.Suggested);levelTitle.Text="Level";
        }
        else
        {
            e=SportsCatalog.Find(rank)!;picture.Texture=StadiumPictures.Get(rank);courseTitle.Text=e.Title;courseNote.Text="Five bouts, one after the other. Health, Zeal, defence and evasion decide.";goodAt.Text="Good at:  Power  ·  Stamina";levelTitle.Text="";
        }
        Chosen=e;bool can=pet!=null && SportsCatalog.Open(e,owner(),pet.State);var record=pet!=null && pet.State.Athletics.Results.TryGetValue(e.Id,out var r) ? r : null;var lines=new List<string>();
        if(pet==null)lines.Add("Nobody in the garden can compete just now.");
        else if(!can)lines.Add("Locked.  "+SportsCatalog.Requirement(e,owner()));
        else if(pet.State.Energy<15)lines.Add(pet.State.Name+" needs a rest before the start.");
        if(e.Mode==SportMode.Race)lines.Add("Eight racers  ·  rivals of about "+e.Rating);
        if(e.Mode==SportMode.Karate && pet!=null){var style=KarateStyles.StyleOf(pet.State);lines.Add($"{pet.State.Name} fights {style}:  {KarateStyles.Note(style)}");}
        lines.Add(record==null || record.Entries==0 ? "Best result:  not entered yet" : "Best result:  "+(record.BestPlace<99 ? Place(record.BestPlace) : "not finished")+(record.BestSeconds>0 ? $"  ·  {record.BestSeconds:0.00} s" : "")+$"  ·  {record.Wins} "+(record.Wins==1 ? "win" : "wins"));
        var gifts=new List<string>{"stars"};if(e.Medal.Length>0)gifts.Add((JewelMedals.All.FirstOrDefault(m=>m.Course==e.Medal)?.Title ?? e.Medal)+" Medal");if(e.Cup)gifts.Add("Cup");if(e.Toy.Length>0 && !owner().Stadium.Toys.Contains(e.Toy))gifts.Add("a toy");
        lines.Add("For a win:  "+string.Join(", ",gifts));
        if(e.Medal.Length==0 && e.Levels>1){var last=SportsCatalog.Events.First(x=>x.Course==e.Course && x.Level==x.Levels);lines.Add($"Level {last.Level} gives the "+(JewelMedals.All.FirstOrDefault(m=>m.Course==last.Medal)?.Title ?? last.Medal)+" Medal"+(last.Cup ? " and a Cup." : "."));}
        info.Text=string.Join("\n",lines);enter.Disabled=!can || pet!.State.Energy<15;
    }
    internal static string Place(int place)=>place+(place==1 ? "st" : place==2 ? "nd" : place==3 ? "rd" : "th")+" place";
    private void BuildPreview(ExpeditionPet? pet)
    {
        if(previewRoot!=null){preview.RemoveChild(previewRoot);previewRoot.QueueFree();previewRoot=null;}previewArt=null;previewState=pet?.State;if(pet==null)return;
        previewRoot=new Node3D();preview.AddChild(previewRoot);
        var environment=new WorldEnvironment{Environment=new Godot.Environment{BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new("dfead9"),AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightEnergy=.8f,AmbientLightColor=Colors.White}};previewRoot.AddChild(environment);
        previewRoot.AddChild(new DirectionalLight3D{RotationDegrees=new(-35,-25,0),LightEnergy=.7f});
        previewArt=(ImportedTamagochi)GardenEgg.BuildTamagochiArt(previewRoot,pet.State,pet.Color);ImportedTamagochi.BindPresentation(previewArt,pet.State,false,pet.Id);TamagochiWear.Sync(previewArt,pet.State);
        float tall=TamagochiFigure.Of(pet.State).Body.Y;var camera=new Camera3D{Position=new(.34f,.34f*tall,.80f*tall),Fov=46,Current=true};previewRoot.AddChild(camera);camera.LookAt(new Vector3(0,.235f*tall,0));
    }
    public override void _Process(double delta)
    {if(MenuVisible && previewArt!=null){ImportedTamagochi.ApplyDevelopment(previewArt,previewState!);ImportedTamagochi.MovePose(previewArt,0,false,false,false,false,false,false);}}
}

// The pictures of the courses, taken in the game itself (--jewel-review --jewel-cards).
internal static class StadiumPictures
{
    private static readonly Dictionary<string,Texture2D?> known=new();
    internal static Texture2D? Get(string id)
    {
        if(id.StartsWith("karate-"))id="karate";if(known.TryGetValue(id,out var had))return had;
        string path="res://Assets/Stadium/"+id+".jpg",file=ProjectSettings.GlobalizePath(path);Texture2D? picture=null;
        if(System.IO.File.Exists(file) && Image.LoadFromFile(file) is {} image && !image.IsEmpty()){image.GenerateMipmaps();picture=ImageTexture.CreateFromImage(image);}
        else if(ResourceLoader.Exists(path))picture=ResourceLoader.Load<Texture2D>(path);
        return known[id]=picture;
    }
}

// One course to choose: its picture, its name, the levels won, its medal.
internal partial class StadiumCard : Button
{
    internal string Title="",Medal="";
    internal Texture2D? Picture;
    internal bool Open,Chosen,Own,HasCup,Running;
    internal int Cup; // of a championship: 1 gold, 2 silver, 3 bronze
    internal bool[] Levels=Array.Empty<bool>();
    public override void _Ready()
    {
        ClipContents=true;TextureFilter=TextureFilterEnum.LinearWithMipmaps;TooltipText=Open ? "" : "Locked";
        foreach(string state in new[]{"normal","hover","pressed","hover_pressed","disabled","focus"})AddThemeStyleboxOverride(state,new StyleBoxEmpty());
        MouseEntered+=QueueRedraw;MouseExited+=QueueRedraw;FocusEntered+=QueueRedraw;FocusExited+=QueueRedraw;
    }
    public override void _Draw()
    {
        const float strip=58;var all=new Rect2(Vector2.Zero,Size);DrawStyleBox(GameMenu.Style(Chosen ? new("fffbef") : new("f4ead0"),14),all);
        var window=new Rect2(6,6,Size.X-12,Size.Y-strip-6);
        if(Picture!=null)
        {
            var size=Picture.GetSize();float want=window.Size.X/window.Size.Y;var part=size.X/size.Y>want ? new Vector2(size.Y*want,size.Y) : new Vector2(size.X,size.X/want);
            DrawTextureRectRegion(Picture,window,new((size-part)*.5f,part),Open ? Colors.White : new Color(.55f,.58f,.60f));
        }
        else DrawRect(window,new("cfd9c4"));
        var font=ThemeDB.FallbackFont;float y=Size.Y-strip;DrawString(font,new(14,y+24),Words.In(Title),HorizontalAlignment.Left,Size.X-60,18,Open ? GameMenu.Ink : GameMenu.Faint);
        for(int i=0;i<Levels.Length;i++){var at=new Vector2(21+i*19,y+42);DrawCircle(at,6.5f,Levels[i] ? GameMenu.Sun : new Color(GameMenu.Line,.9f));DrawArc(at,6.5f,0,Mathf.Tau,24,Levels[i] ? new("b9852a") : new Color(GameMenu.Faint,.5f),1.2f,true);}
        if(Running){DrawStyleBox(GameMenu.Style(GameMenu.Leaf,8),new(12,12,92,24));DrawString(font,new(12,29),Words.In("In progress"),HorizontalAlignment.Center,92,13,GameMenu.Cream);}
        if(HasCup)CupArt.Draw(this,new(Size.X-29,y+27),Cup,1.15f);
        else if(Medal.Length>0)JewelMedalArt.Draw(this,Medal,new(Size.X-29,y+30),15,Own);
        else if(Own){var c=new Vector2(Size.X-28,y+24);DrawColoredPolygon(new[]{c+new Vector2(-11,-11),c+new Vector2(11,-11),c+new Vector2(6,6),c+new Vector2(-6,6)},GameMenu.Sun);DrawRect(new(c+new Vector2(-2,6),new(4,6)),new("d9a52f"));DrawRect(new(c+new Vector2(-8,12),new(16,4)),new("d9a52f"));DrawArc(c+new Vector2(-11,-5),5,Mathf.Pi*.5f,Mathf.Pi*1.5f,12,GameMenu.Sun,2.5f,true);DrawArc(c+new Vector2(11,-5),5,-Mathf.Pi*.5f,Mathf.Pi*.5f,12,GameMenu.Sun,2.5f,true);}
        if(!Open)
        {
            var c=window.GetCenter();DrawCircle(c,25,new Color(.08f,.13f,.13f,.62f));DrawArc(c+new Vector2(0,-4),7.5f,Mathf.Pi,Mathf.Tau,18,GameMenu.Cream,3.2f,true);DrawStyleBox(GameMenu.Style(GameMenu.Cream,4),new(c+new Vector2(-11,-4),new(22,17)));
        }
        var edge=GameMenu.Style(new(0,0,0,0),14,Chosen ? GameMenu.Leaf : HasFocus() ? GameMenu.Sun : IsHovered() ? GameMenu.LeafOver : GameMenu.Line,Chosen || HasFocus() ? 3 : 1);DrawStyleBox(edge,all);
        if(Chosen && HasFocus())DrawStyleBox(GameMenu.Style(new(0,0,0,0),11,GameMenu.Sun,2),all.Grow(-3));
    }
}

// The seven abilities of a Pet as bars; those a course asks for stand out.
internal partial class AbilityTable : Control
{
    private PetState? state;private string[] wanted=Array.Empty<string>();
    internal void Show(PetState? pet,string[] suggested){state=pet;wanted=suggested;QueueRedraw();}
    public override void _Draw()
    {
        if(state==null)return;var font=ThemeDB.FallbackFont;int row=0;
        foreach(string name in new[]{"Run","Swim","Fly","Power","Stamina","Intelligence","Luck"})
        {
            float y=row++*27;bool hidden=name is "Luck" or "Intelligence",good=wanted.Contains(name) || wanted.Contains("All abilities");var stat=state.Stat(name);float share=TamagochiStatistics.Ability(stat.Points,hidden)/990f;
            if(good)DrawStyleBox(GameMenu.Style(new("e3efd6"),7),new(0,y,Size.X,25));
            DrawString(font,new(8,y+17),Words.In(name),HorizontalAlignment.Left,92,14,good ? GameMenu.Leaf : GameMenu.Ink);
            DrawStyleBox(GameMenu.Style(new("e2d6b6"),5),new(98,y+8,98,10));if(share>.02f)DrawStyleBox(GameMenu.Style(good ? GameMenu.Leaf : new("8fae93"),5),new(98,y+8,Mathf.Max(10,98*share),10));
            DrawString(font,new(200,y+17),hidden ? "" : "EDCBAS"[Math.Clamp(stat.Grade,0,5)].ToString(),HorizontalAlignment.Center,20,14,GameMenu.Faint);
            DrawString(font,new(220,y+17),TamagochiStatistics.Ability(stat.Points,hidden).ToString(),HorizontalAlignment.Right,46,14,GameMenu.Ink);
        }
    }
}

// The six places for jewel medals. A click on a won one puts it on the Pet's chest or takes it off again.
internal partial class MedalShelf : Control
{
    internal event Action? Changed;
    // Set: shows what the whole garden has won, only to look at.
    internal PetState? ByGarden;
    private PetState? state;
    public override void _Ready()
    {
        for(int i=0;i<JewelMedals.All.Length;i++)
        {
            var medal=JewelMedals.All[i];var b=new Button{Position=new(i*45,0),Size=new(43,45),Name=medal.Id};GameMenu.Dress(b);
            foreach(string kind in new[]{"normal","disabled"})b.AddThemeStyleboxOverride(kind,new StyleBoxEmpty());
            b.Draw+=()=>
            {
                bool worn=state?.Athletics.WornMedal==medal.Id;if(worn)b.DrawStyleBox(GameMenu.Style(new("fff3c4"),10,GameMenu.Sun,2),new(Vector2.Zero,b.Size));
                JewelMedalArt.Draw(b,medal.Id,new(21.5f,25),13.5f,Has(medal));
            };
            b.Pressed+=()=>{if(state!=null && JewelMedals.Wear(state,state.Athletics.WornMedal==medal.Id ? "" : medal.Id)){Paint();Changed?.Invoke();}};AddChild(b);
        }
        Paint();
    }
    private bool Has(JewelMedal medal)=>ByGarden!=null ? SportsCatalog.Won(ByGarden,"race-"+medal.Course+"-"+SportsCatalog.Course(medal.Course)!.Ratings.Length) : state?.Athletics.Medals.Contains(medal.Id)==true;
    internal void Show(PetState? pet){state=pet;Paint();}
    private void Paint()
    {
        foreach(var b in GetChildren().OfType<Button>()){var medal=JewelMedals.Of(b.Name.ToString())!;b.Disabled=ByGarden!=null || !Has(medal);b.TooltipText=medal.Title+" Medal"+(Has(medal) ? "" : " — level 5 of "+medal.Title);b.QueueRedraw();}
    }
}
