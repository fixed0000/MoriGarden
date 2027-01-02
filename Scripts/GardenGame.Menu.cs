using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The title screen over the living garden, and the pause menu. Both have a column of choices on the left and one sheet
// of paper on the right, where the settings, the keys and the save slots lie.
public partial class GardenGame
{
    private enum MenuPage { None,Overview,Settings,Controls,NewGarden }
    private static readonly Rect2 MenuSheet=new(470,112,740,556);
    private Control menuRoot=null!,menuShade=null!,titleShade=null!,pauseColumn=null!,titleColumn=null!,settingsPage=null!,controlsPage=null!,newGardenPage=null!,overviewPage=null!;
    private Label pagePlace=null!,pageNumbers=null!,continueNote=null!,newGardenText=null!;
    private GridContainer pagePets=null!;
    private Button newGardenButton=null!;
    private MenuLogo logo=null!;
    private AudioStreamPlayer menuTap=null!,menuChoose=null!;
    private Camera3D titleCamera=null!;
    private MenuPage menuPage;
    private bool titleOpen,menuShown;
    private float titleTime,titleLeave=-1;
    private Vector3 titleCentre;
    private int fromSlot;
    internal bool TitleOpen=>titleOpen;

    private void BuildMenu()
    {
        var layer=new CanvasLayer { Name="Menu",Layer=12 };AddChild(layer);
        menuRoot=new Control { Visible=false,MouseFilter=Control.MouseFilterEnum.Stop };layer.AddChild(menuRoot);menuRoot.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        menuShade=new ColorRect { Color=new(.06f,.13f,.12f,.55f),MouseFilter=Control.MouseFilterEnum.Ignore };menuRoot.AddChild(menuShade);menuShade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var fall=new Gradient();fall.SetColor(0,new(.05f,.16f,.14f,.62f));fall.SetColor(1,new(.05f,.16f,.14f,0));
        titleShade=new TextureRect { Texture=new GradientTexture2D { Gradient=fall,Width=256,Height=4 },Size=new(760,800),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.Scale,MouseFilter=Control.MouseFilterEnum.Ignore };menuRoot.AddChild(titleShade);
        logo=new MenuLogo { Position=new(52,64) };menuRoot.AddChild(logo);
        pauseMenu=GameMenu.Card(menuRoot,MenuSheet);pauseMenu.Name="Sheet";
        Control Page(string title)
        {
            var page=new Control { Size=MenuSheet.Size,MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false };pauseMenu.AddChild(page);
            GameMenu.Say(page,title,26,new(32,22,600,40),GameMenu.Ink);return page;
        }
        overviewPage=Page("Today in the garden");pagePlace=GameMenu.Say(overviewPage,"",16,new(32,64,676,26),GameMenu.Faint);pageNumbers=GameMenu.Say(overviewPage,"",16,new(32,90,676,26),GameMenu.Faint);
        pagePets=new GridContainer { Columns=2,Position=new(32,136),Size=new(676,400) };pagePets.AddThemeConstantOverride("h_separation",14);pagePets.AddThemeConstantOverride("v_separation",9);overviewPage.AddChild(pagePets);
        settingsPage=Page("Settings");AddSoundSettings();AddFullscreenSetting();AddRenderDistanceSetting();AddDiscoveryIndicatorSetting();AddHeroSetting();AddLanguageSetting();
        foreach(var child in settingsPage.GetChildren())
            switch(child)
            {
                case HSlider slider: GameMenu.Dress(slider);break;
                case CheckButton toggle: GameMenu.Dress(toggle);break;
                case Button button: GameMenu.Dress(button);break;
            }
        controlsPage=Page("Controls");BuildControls();
        newGardenPage=Page("A new garden");newGardenText=GameMenu.Say(newGardenPage,"",17,new(32,84,676,170),GameMenu.Ink,true);
        newGardenButton=MenuButton(newGardenPage,"Keep it and Begin Anew",new(32,270,300,48),BeginNewGarden,true);MenuButton(newGardenPage,"Back",new(348,270,160,48),()=>TurnMenu(MenuPage.None));

        slotMenu=GameMenu.Card(menuRoot,MenuSheet);slotMenu.Visible=false;
        slotTitle=GameMenu.Say(slotMenu,"",26,new(32,22,600,40),GameMenu.Ink);
        saveSlots=new ItemList { Position=new(32,76),Size=new(676,388),MaxColumns=2,SameColumnWidth=true,FixedColumnWidth=318 };saveSlots.AddThemeFontSizeOverride("font_size",15);GameMenu.Dress(saveSlots);
        saveSlots.ItemSelected+=_=>RefreshSlotButton();saveSlots.ItemActivated+=_=>UseSlot();slotMenu.AddChild(saveSlots);
        slotAction=MenuButton(slotMenu,"",new(32,480,230,48),UseSlot,true);
        MenuButton(slotMenu,"Back",new(278,480,160,48),()=>ShowSlotMenu(SlotMode.Closed));
        slotMessage=GameMenu.Say(slotMenu,"",15,new(456,484,252,44),GameMenu.Faint,true);

        pauseColumn=Column("Paused",178,("Resume",ResumeGame),("Save Game",()=>ShowSlotMenu(SlotMode.Save)),("Load Game",()=>ShowSlotMenu(SlotMode.Load)),("Settings",()=>TurnMenu(MenuPage.Settings)),
            ("Controls",()=>TurnMenu(MenuPage.Controls)),("Title Screen",()=>{paused=pausedByFocus=false;Save();OpenTitle();}),("Exit Game",()=>{Save();GetTree().Quit();}));
        titleColumn=Column("",262,("Continue",CloseTitle),("New Garden",()=>TurnMenu(MenuPage.NewGarden)),("Load Game",()=>ShowSlotMenu(SlotMode.Load)),("Settings",()=>TurnMenu(MenuPage.Settings)),
            ("Controls",()=>TurnMenu(MenuPage.Controls)),("Exit Game",()=>{Save();GetTree().Quit();}));
        continueNote=GameMenu.Say(titleColumn,"",15,new(4,58,340,24),GameMenu.Cream);
        menuTap=new AudioStreamPlayer { Stream=GameMenu.Tap(740,.09f),VolumeDb=-15 };menuChoose=new AudioStreamPlayer { Stream=GameMenu.Tap(988,.14f),VolumeDb=-10 };AddChild(menuTap);AddChild(menuChoose);
        titleCamera=new Camera3D { Name="TitleCamera",Fov=52 };AddChild(titleCamera);
        RefreshSaveSlots();
    }

    // The choices from top to bottom; the arrow keys go round.
    private Control Column(string title,float top,params (string Text,Action Do)[] choices)
    {
        var column=new Control { Position=new(74,top),Size=new(340,500),MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false };menuRoot.AddChild(column);
        if(title.Length>0)GameMenu.Say(column,title,40,new(2,-72,330,56),GameMenu.Cream);
        var buttons=new List<Button>();float y=0;
        foreach(var (text,act) in choices)
        {
            bool first=buttons.Count==0;
            buttons.Add(MenuButton(column,text,new(0,y,320,first ? 56 : 48),act,first,first ? 21 : 18));
            y+=first ? (title.Length>0 ? 68 : 94) : 58;
        }
        for(int i=0;i<buttons.Count;i++)
        {
            buttons[i].FocusNeighborTop=buttons[i].FocusPrevious=buttons[i].GetPathTo(buttons[(i+buttons.Count-1)%buttons.Count]);
            buttons[i].FocusNeighborBottom=buttons[i].FocusNext=buttons[i].GetPathTo(buttons[(i+1)%buttons.Count]);
        }
        return column;
    }
    private Button MenuButton(Control parent,string text,Rect2 at,Action act,bool strong=false,int size=17)
    {
        var button=new Button { Name=text.Length>0 ? text.Replace(" ","") : "Action",Text=text,Position=at.Position,Size=at.Size };GameMenu.Dress(button,strong,size);parent.AddChild(button);
        button.FocusEntered+=()=>{if(menuShown)menuTap.Play();};
        button.MouseEntered+=()=>{if(!button.Disabled)button.GrabFocus();};
        button.Pressed+=()=>{menuChoose.Play();act();};return button;
    }
    private void AddFullscreenSetting()
    {
        using var settings=new ConfigFile();settings.Load(DisplaySettingsPath);bool full=settings.GetValue("graphics","fullscreen",false).AsBool();
        if(full && !testMode)GetWindow().Mode=Window.ModeEnum.Fullscreen;
        var toggle=new CheckButton { Name="Fullscreen",Text="Fullscreen",ButtonPressed=full,Position=new(32,376),Size=new(516,42) };settingsPage.AddChild(toggle);
        toggle.Toggled+=on=>{GetWindow().Mode=on ? Window.ModeEnum.Fullscreen : Window.ModeEnum.Windowed;SaveDisplaySetting("graphics","fullscreen",on);};
    }
    private void BuildControls()
    {
        (string Title,(string Keys,string Does)[] Lines)[] groups=
        {
            ("Moving",new[]{("W A S D","Walk"),("Shift","Run"),("Space","Jump"),("Ctrl","Dash"),("Right mouse, I J K L","Look around"),("Mouse wheel","Come closer"),("C","Look ahead again")}),
            ("Pets",new[]{("E","Pick up, put down, use"),("F","Stroke, ask for help"),("Q","Call"),("X (hold)","Rock an egg"),("Tab","About Mori")}),
            ("Things",new[]{("B","Inventory"),("G","Put fruit in the bag"),("H","Offer fruit"),("V","Offer Heart Fruit"),("T, Y","Take eggshells off")}),
            ("On an expedition",new[]{("Q, T, Y","Call, wait, follow"),("U","Look at a find together"),("N","Journal and map"),("P","Photo"),("O","Hide and seek")}),
            ("Always",new[]{("M","Music on or off"),("Esc","Pause")})
        };
        float[] x={32,384};float[] y={78,78};
        for(int i=0;i<groups.Length;i++)
        {
            int side=i is 0 or 1 ? 0 : 1;var (title,lines)=groups[i];
            GameMenu.Say(controlsPage,title,17,new(x[side],y[side],320,26),GameMenu.Leaf);y[side]+=29;
            foreach(var (keys,does) in lines)
            {
                GameMenu.Say(controlsPage,keys,14,new(x[side],y[side],164,23),GameMenu.Ink);GameMenu.Say(controlsPage,does,14,new(x[side]+168,y[side],180,23),GameMenu.Faint);y[side]+=24;
            }
            y[side]+=14;
        }
    }

    // ---- Turning pages ----
    private void TurnMenu(MenuPage page)
    {
        menuPage=page;slotMode=SlotMode.Closed;
        if(page==MenuPage.NewGarden)
        {
            int free=FreeSlot();newGardenButton.Disabled=free<0;
            newGardenText.Text=free<0 ? "Every save slot is in use, and your present garden would be lost. Save over a slot you no longer need first, then come back."
                : $"One egg, an empty field and a whole life ahead.\n\nYour present garden with {pet.Name} is not lost: it is kept in slot {free+1:00}, and Load Game brings it back.";
        }
        UpdateUi();
    }
    private void UseSlot()
    {
        if(slotAction.Disabled)return;
        if(slotMode==SlotMode.Save)SaveToSlot();else if(slotMode==SlotMode.Load)LoadFromSlot();
    }
    private void ResumeGame(){pausedByFocus=paused=false;UpdateUi();}
    // Called with every UpdateUi: what is to be seen follows from the state of the game.
    private void ShowMenu()
    {
        bool stopped=paused && !pausedByFocus,open=(stopped || titleOpen) && titleLeave<0;
        if(open && !menuShown){menuPage=MenuPage.None;}
        var page=menuPage==MenuPage.None && stopped && !titleOpen ? MenuPage.Overview : menuPage;
        menuRoot.Visible=open;menuShade.Visible=!titleOpen;pauseMenu.Position=slotMenu.Position=new(MenuSheet.Position.X,titleOpen ? 226 : MenuSheet.Position.Y);titleShade.Visible=logo.Visible=titleColumn.Visible=titleOpen;pauseColumn.Visible=!titleOpen;
        pauseMenu.Visible=open && slotMode==SlotMode.Closed && page!=MenuPage.None;slotMenu.Visible=open && slotMode!=SlotMode.Closed;
        overviewPage.Visible=page==MenuPage.Overview;settingsPage.Visible=page==MenuPage.Settings;controlsPage.Visible=page==MenuPage.Controls;newGardenPage.Visible=page==MenuPage.NewGarden;
        if(open && !menuShown)
        {
            if(!titleOpen)RefreshOverview();
            (titleOpen ? titleColumn : pauseColumn).GetChildren().OfType<Button>().First().GrabFocus();
        }
        menuShown=open;
    }
    private void RefreshOverview()
    {
        var time=TimeSpan.FromSeconds(pet.GardenSeconds);var pets=GardenRoster().ToArray();
        pagePlace.Text=travel.Title(zone);
        pageNumbers.Text=$"Garden time {(int)time.TotalHours:00}:{time:mm\\:ss}   ·   {pets.Length} {(pets.Length==1 ? "Pet" : "Pets")}   ·   {pet.Stars} {(pet.Stars==1 ? "star" : "stars")}";
        foreach(var old in pagePets.GetChildren()){pagePets.RemoveChild(old);old.QueueFree();}
        foreach(var (state,colour) in pets)
        {
            var row=new PanelContainer { CustomMinimumSize=new(331,58) };row.AddThemeStyleboxOverride("panel",GameMenu.Style(new("f4ead0"),12,GameMenu.Line,1));pagePets.AddChild(row);
            var line=new HBoxContainer();line.AddThemeConstantOverride("separation",12);row.AddChild(line);
            var dot=new Panel { CustomMinimumSize=new(26,26),SizeFlagsVertical=Control.SizeFlags.ShrinkCenter };dot.AddThemeStyleboxOverride("panel",GameMenu.Style(new(TamagochiGenome.Pigment(colour)),13,new(0,0,0,.25f),1));line.AddChild(dot);
            var words=new VBoxContainer { SizeFlagsHorizontal=Control.SizeFlags.ExpandFill };words.AddThemeConstantOverride("separation",-2);line.AddChild(words);
            GameMenu.Say(words,state.IsEgg ? "An egg" : state.Name,16,new(),GameMenu.Ink);
            GameMenu.Say(words,state.IsEgg ? "Waiting to be rocked" : state.LifeStage+(state.Grown ? " · "+state.Specialization : ""),13,new(),GameMenu.Faint);
        }
    }
    // Everybody who lives with the player, eggs too.
    private IEnumerable<(PetState State,string Colour)> GardenRoster()
    {
        yield return (pet,TamagochiGenome.Of(pet,TamagochiGenome.Normal).Colour.Shown);
        foreach(var entry in pet.GardenEggs)yield return (entry is {Hatched:true,Tamagochi:{} state} ? state : new PetState { IsEgg=true },entry.Color);
    }

    // ---- The film before the title ----
    // For now it runs at every start of the game. The title is already open below it.
    private OpeningFilm? openingFilm;
    private void PlayOpeningFilm()
    {
        if(!OpeningFilm.Exists)return;
        openingFilm=new OpeningFilm { WaitsForFocus=!testMode };openingFilm.Ended+=()=>openingFilm=null;AddChild(openingFilm);
        music.Request(""); // it plays on through a pause of the game; the title asks for its own music afterwards
    }

    // ---- The title screen ----
    private void OpenTitle(bool whole=false)
    {
        if(StadiumBlocking || racing)return;
        titleOpen=true;titleLeave=-1;titleTime=0;menuShown=false;slotMode=SlotMode.Closed;menuPage=MenuPage.None;
        titleCentre=zone==GardenZone.Garden ? new(0,1.4f,1) : player.Position+Vector3.Up*1.1f;
        var time=TimeSpan.FromSeconds(pet.GardenSeconds);
        continueNote.Text=StoryOpen ? ArrivalTitle(GardenZone.FloodedStation) : pet.IsEgg && pet.GardenEggs.Count==0 ? "An egg is waiting for you" : $"{pet.Name}   ·   Garden {(int)time.TotalHours:00}:{time:mm\\:ss}";
        logo.Begin(whole);PlaceTitleCamera(0);titleCamera.MakeCurrent();UpdateUi();
    }
    private void CloseTitle()
    {
        if(!titleOpen || titleLeave>=0)return;
        if(StoryOpen && zone!=GardenZone.FloodedStation){EnterStory();return;} // closed on the way: on from there
        titleLeave=0;slotMode=SlotMode.Closed;menuPage=MenuPage.None;UpdateUi();
    }
    // Loading a garden from the title leaves it at once: there is no way to fly from one garden to another.
    private void EndTitle()
    {
        titleOpen=false;titleLeave=-1;camera.MakeCurrent();UpdateUi();
    }
    // Round the garden in a wide slow circle; elsewhere round the player, never behind a wall.
    private void PlaceTitleCamera(float dt)
    {
        titleTime+=dt;bool garden=zone==GardenZone.Garden;
        float turn=(garden ? .06f : player.Rotation.Y+.5f)+Mathf.Sin(titleTime*.06f)*(garden ? .33f : .6f),far=garden ? 15.5f : 5.2f,up=garden ? 5.2f+.8f*Mathf.Sin(titleTime*.07f) : 1.5f;
        var at=titleCentre+new Vector3(Mathf.Sin(turn)*far,up,Mathf.Cos(turn)*far);
        var hit=player.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(titleCentre+Vector3.Up*.6f,at,1));
        if(hit.Count>0)at=titleCentre.Lerp(hit["position"].AsVector3(),.86f);
        // The words stand on the left, so what is worth seeing stands a little to the right.
        var view=new Transform3D(Basis.Identity,at).LookingAt(titleCentre,Vector3.Up);view=view.TranslatedLocal(new(garden ? -3.2f : -.9f,0,0));
        if(titleLeave>=0)
        {
            float k=Mathf.SmoothStep(0,1,titleLeave/1.1f);var end=camera.GlobalTransform;
            view=new Transform3D(new Basis(view.Basis.GetRotationQuaternion().Slerp(end.Basis.GetRotationQuaternion(),k)),view.Origin.Lerp(end.Origin,k));titleCamera.Fov=Mathf.Lerp(52,camera.Fov,k);
        }
        else titleCamera.Fov=52;
        titleCamera.GlobalTransform=view;titleCamera.Near=camera.Near;titleCamera.Far=camera.Far;titleCamera.CullMask=camera.CullMask;titleCamera.Environment=camera.Environment;titleCamera.Attributes=camera.Attributes;
    }
    private void AdvanceTitle(float dt)
    {
        if(!titleOpen)return;
        if(titleLeave>=0 && (titleLeave+=dt)>=1.1f){EndTitle();return;}
        PlaceTitleCamera(dt);
    }
    private bool TitleKey(Key code)
    {
        if(!titleOpen)return false;
        if(code==Key.Escape && titleLeave<0 && (slotMode!=SlotMode.Closed || menuPage!=MenuPage.None)){int at=menuPage==MenuPage.None ? 2 : 0;ShowSlotMenu(SlotMode.Closed);TurnMenu(MenuPage.None);titleColumn.GetChildren().OfType<Button>().ElementAt(at).GrabFocus();}
        GetViewport().SetInputAsHandled();return true;
    }

    // ---- A new garden ----
    private int FreeSlot()=>Enumerable.Range(0,SaveSlotCount).Where(i=>!SlotExists(SlotPath(i))).DefaultIfEmpty(-1).First();
    // The present garden goes into a free slot first. Nothing begins anew unless that worked and can be read back.
    private void BeginNewGarden()
    {
        int free=FreeSlot();if(free<0){TurnMenu(MenuPage.NewGarden);return;}
        saveSlots.Select(free);
        if(!SaveToSlot() || SaveStore.LoadSlot(SlotPath(free))==null){newGardenButton.Disabled=true;newGardenText.Text="Your present garden could not be written to a slot, so nothing was changed.";return;}
        var fresh=PetState.FirstEgg();
        EnterGarden(fresh,new((int)GardenZone.Garden,(int)GardenZone.Garden,0,0,5,1.8f,0,3,Array.Empty<GardenFruitSave>(),null),$"A new garden. The old one is kept in slot {free+1:00}.");BeginStory();
    }
}
