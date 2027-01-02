using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public partial class GardenGame
{
    private Button discoveryInvitationButton=null!;
    private void BuildUi()
    {
        var layer = new CanvasLayer(); AddChild(layer);
        var ui = new Control { MouseFilter = Control.MouseFilterEnum.Ignore }; layer.AddChild(ui);
        ui.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);gardenHudRoot=ui;
        discoveryInvitationButton=new Button
        {
            Position=new(505,620),Size=new(270,34),Visible=false,FocusMode=Control.FocusModeEnum.None
        };
        discoveryInvitationButton.Pressed+=ActivateDiscoveryInvitation;
        ui.AddChild(discoveryInvitationButton);
        BuildFpsCounter(layer);
        Panel(ui, new(24, 20, 340, 76), new("f9f3e5"));
        Text(ui, "Mori · Garden Adventure", 23, new(40, 29, 320, 32), GardenArt.Ink);
        zoneLabel = Text(ui, "", 13, new(40, 65, 320, 25), new("50685c"));
        cameraHint=Text(ui, "Right mouse drag / IJKL: Camera   ·   C: Recenter", 14, new(800, 39, 465, 28), GardenArt.Ink);
        details = new Control { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore }; ui.AddChild(details);
        Panel(details, new(24,112,254,505),new("f9f3e5"));
        cardName=Text(details,"Mori",22,new(43,119,220,30),GardenArt.Ink);cardName.ClipText=true;
        formLabel=Text(details,"",13,new(43,150,220,22),GardenArt.Ink);formLabel.ClipText=true;
        BuildSkillRows(details);
        favoritesLabel=Text(details,"",12,new(43,367,217,77),new("50685c"));
        weatherLabel=Text(details,"",12,new(43,322,217,40),new("50685c"));
        var relationshipsButton=new Button { Text="Relationships",Position=new(43,452),Size=new(215,34) };
        relationshipsButton.Pressed+=OpenRelationships;
        details.AddChild(relationshipsButton);
        BuildRelationships(ui);
        BuildMemoriesUi(ui);
        BuildSpecialMarksUi(ui);
        BuildAlbumUi(ui);
        BuildSportsCard(ui);
        BuildAcademyDesk(ui);
        BuildHealthCenterUi(ui);
        raceLabel = Text(ui, "", 22, new(400, 110, 700, 38), GardenArt.Ink);
        hintPanel = Panel(ui, new(170,665,940,50),new Color(.98f,.96f,.89f,.96f));
        machinePanel=new Control { Visible=false };
        ui.AddChild(machinePanel);
        Panel(machinePanel,new(388,223,504,272),new Color(.976f,.953f,.898f,.80f));
        machineTitle=Text(machinePanel,"TAMAGOCHI MACHINE",23,new(411,244,454,36),GardenArt.Ink);
        renameButton=new Button { Text="Rename Tamagochi",Position=new(415,302),Size=new(211,40) };
        var leaveButton=new Button { Text="Return to garden",Position=new(640,302),Size=new(217,40) };
        renameInput=new LineEdit { Position=new(415,365),Size=new(275,44),MaxLength=18,PlaceholderText="New Tamagochi name" };
        renameApply=new Button { Text="Save name",Position=new(706,365),Size=new(150,44) };
        machinePanel.AddChild(renameButton); machinePanel.AddChild(leaveButton);
        machinePanel.AddChild(renameInput); machinePanel.AddChild(renameApply);
        renameButton.Pressed+=()=>{ renameInput.Show(); renameApply.Show(); renameInput.GrabFocus(); renameInput.SelectAll(); };
        leaveButton.Pressed+=CloseMachine;
        renameApply.Pressed+=()=>RenameTamagochi(renameInput.Text);
        renameInput.TextSubmitted+=RenameTamagochi;
        const int rate=22050;
        byte[] notes=new byte[rate/3*2];
        for (int i=0;i<notes.Length/2;i++)
        {
            float t=(float)i/rate, beat=t<.12f ? t : t-.12f;
            float envelope=Mathf.Clamp(beat/.012f,0,1)*Mathf.Exp(-beat*20);
            short value=(short)(Mathf.Sin(Mathf.Tau*(t<.12f ? 659 : 880)*beat)*envelope*5200);
            notes[2*i]=(byte)value; notes[2*i+1]=(byte)(value>>8);
        }
        machineChime=new AudioStreamPlayer { Stream=new AudioStreamWav {
            Format=AudioStreamWav.FormatEnum.Format16Bits,MixRate=rate,Data=notes },VolumeDb=-5 };
        AddChild(machineChime);
        shopPanel=new Control { Visible=false,MouseFilter=Control.MouseFilterEnum.Ignore };
        ui.AddChild(shopPanel);
        Panel(shopPanel,new(400,255,480,240),new("f9f3e5"));
        Text(shopPanel,"GARDEN SHOP",26,new(425,273,420,42),GardenArt.Ink);
        shopText=Text(shopPanel,"",16,new(425,318,440,165),GardenArt.Ink);
        BuildWardrobeUi(ui);
        bagPanel = new Control { Visible=false,MouseFilter=Control.MouseFilterEnum.Ignore };
        ui.AddChild(bagPanel);
        Panel(bagPanel,new(885,112,370,420),new("f9f3e5"));
        Text(bagPanel,"INVENTORY",20,new(904,128,330,30),GardenArt.Ink);
        bagText=Text(bagPanel,"",15,new(904,165,330,84),GardenArt.Ink);
        bagFruits=new OptionButton { Position=new(904,262),Size=new(330,37) };
        bagPanel.AddChild(bagFruits);
        takeFruitButton=new Button { Text="Take Selected Fruit",Position=new(904,305),Size=new(330,34) };
        takeFruitButton.Pressed+=TakeSelectedFruit;
        bagPanel.AddChild(takeFruitButton);
        bagSeeds=new OptionButton { Position=new(904,360),Size=new(330,37) };
        bagPanel.AddChild(bagSeeds);
        plantSeedButton=new Button { Text="Choose Planting Spot",Position=new(904,404),Size=new(330,34) };
        plantSeedButton.Pressed+=PlantSelectedSeed;
        bagPanel.AddChild(plantSeedButton);
        BuildAnimalBag();
        Text(bagPanel,"Choose a seed and aim at the soil.",12,new(904,454,330,50),GardenArt.Ink);
        BuildPlantUi(ui);
        hint = Text(ui, "", 16, new(190, 680, 910, 28), GardenArt.Ink);
        toastPanel = Panel(ui, new(150, 612, 980, 44), new(.976f,.953f,.898f,.93f));toastPanel.Visible=false;
        toast = Text(ui, "", 16, new(170, 617, 940, 42), GardenArt.Ink); toast.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        Panel(ui, new(24, 741, 1232, 40), new("304e49"));
        controlsHint=Text(ui, "WASD Move   Shift Run   Space Jump   Ctrl Dash   B Inventory   N Journal   M Music   Esc Pause", 14,
            new(40, 752, 1205, 28), new("f3ecd8"));
        fade = new ColorRect { Color = Colors.Transparent, MouseFilter = Control.MouseFilterEnum.Ignore };
        ui.AddChild(fade); fade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        BuildMenu();BuildCinema();

    }

    private IEnumerable<(string Id,PetState Tamagochi)> RelationshipRoster()
    {
        if (!pet.IsEgg) yield return ("main",pet);
        foreach (var entry in pet.GardenEggs)
            if (entry.Hatched && entry.Tamagochi!=null)
                yield return (entry.Id,entry.Tamagochi);
    }

    private void BuildRelationships(Control ui)
    {
        relationshipPanel=Panel(ui,new(352,190,576,390),new("fff5df"));
        relationshipPanel.MouseFilter=Control.MouseFilterEnum.Stop;
        relationshipPanel.Hide();
        relationshipHeading=Text(relationshipPanel,"Relationships",24,new(23,16,526,40),GardenArt.Ink);
        relationshipPeers=new OptionButton { Position=new(24,70),Size=new(526,42) };
        relationshipPeers.ItemSelected+=_=> { relationshipDetailsOpen=false; RefreshRelationshipDetail(); };
        relationshipPanel.AddChild(relationshipPeers);
        relationshipSummary=Text(relationshipPanel,"",18,new(24,125,526,40),GardenArt.Ink);
        relationshipMeter=new ProgressBar { MinValue=-100,MaxValue=100,Value=0,ShowPercentage=false,
            Position=new(24,176),Size=new(526,15) };
        relationshipPanel.AddChild(relationshipMeter);
        Text(relationshipPanel,"Hate",14,new(24,195,155,25),GardenArt.Ink);
        Text(relationshipPanel,"Neutral",14,new(259,195,150,25),GardenArt.Ink);
        Text(relationshipPanel,"Love",14,new(508,195,46,25),GardenArt.Ink);
        relationshipDetailButton=AddPauseButton(relationshipPanel,"Details",new(24,242),()=>
        {
            relationshipDetailsOpen=!relationshipDetailsOpen;
            RefreshRelationshipDetail();
        });
        AddPauseButton(relationshipPanel,"Close",new(342,242),CloseRelationships);
        relationshipDetail=Text(relationshipPanel,"",15,new(24,301,526,55),GardenArt.Ink);
    }

    // The card of a Pet has four sections; the one opened last is the only one open.
    private void CloseCardSections()
    {
        CloseRelationships();if(albumOpen)CloseAlbum();
        memoriesOpen=false;memoriesPanel.Hide();sportsCard.Hide();specialMarksPanel.Hide();
    }
    // The Pet the card shows: the sections open on the same one.
    private PetState CardPet=>heldTamagochi?.State ?? heldCompanion?.Pet.State ?? (recentCardTime>0 ? recentHatch?.Tamagochi : null) ?? pet;
    private void OpenRelationships()
    {
        CloseCardSections();
        relationshipSubject=heldTamagochi is {State:not null} held ? held.Id : heldCompanion is {} walking ? walking.Pet.Id :
            recentCardTime>0 && recentHatch?.Tamagochi!=null ? recentHatch.Data.Id : "main";
        var roster=RelationshipRoster().ToArray();
        string name=roster.FirstOrDefault(tamagochi=>tamagochi.Id==relationshipSubject).Tamagochi?.Name ?? pet.Name;
        relationshipHeading.Text=$"{name} · Relationships";
        relationshipDetailsOpen=false;
        relationshipIds.Clear();
        relationshipPeers.Clear();
        foreach (var (id,tamagochi) in roster)
        {
            if (id==relationshipSubject) continue;
            relationshipIds.Add(id);
            relationshipPeers.AddItem(tamagochi.Name);
        }
        if (relationshipIds.Count>0) relationshipPeers.Select(0);
        relationshipPanel.Show();
        RefreshRelationshipDetail();
    }

    private void RefreshRelationshipDetail()
    {
        relationshipPanel.Visible=relationshipSubject!=null;
        int selected=relationshipPeers.Selected;
        bool found=selected>=0 && selected<relationshipIds.Count;
        var link=found ? pet.SocialLink(relationshipSubject!,relationshipIds[selected]) : null;
        relationshipSummary.Text=found ? $"{link?.StatusFrom(relationshipSubject!) ?? "Stranger"}    {link?.ScoreFrom(relationshipSubject!) ?? 0:+0;-0;0}" : "No other hatched Tamagochi.";
        relationshipMeter.Value=link?.ScoreFrom(relationshipSubject!) ?? 0;
        relationshipDetailButton.Disabled=!found;
        relationshipDetailButton.Text=relationshipDetailsOpen ? "Hide Details" : "Details";
        relationshipDetail.Text=found && relationshipDetailsOpen ?
            (link?.Met==true ? "✓ Introduced" : "☐ Introduced") : "";
    }

    private void CloseRelationships()
    {
        relationshipSubject=null;
        relationshipPanel.Hide();
    }

    private Button AddPauseButton(Control parent,string title,Vector2 at,Action action)
    {
        var button=new Button { Text=title,Position=at,Size=new(208,42) };
        button.Pressed+=action;
        parent.AddChild(button);
        return button;
    }

    private string SlotPath(int index) => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(savePath)!,
        "slots",$"slot-{index+1:00}.json");

    private static bool SlotExists(string path) => System.IO.File.Exists(path) || System.IO.File.Exists(path+".bak");

    private int SelectedSlot => saveSlots.GetSelectedItems().FirstOrDefault();

    private void ShowSlotMenu(SlotMode mode)
    {
        slotMode=mode;
        if (mode!=SlotMode.Closed)
        {
            slotTitle.Text=mode==SlotMode.Save ? "Save Game" : "Load Game";
            slotAction.Text=mode==SlotMode.Save ? "Save to Slot" : "Load Slot";
            RefreshSaveSlots();
        }
        UpdateUi();
        if (mode!=SlotMode.Closed) saveSlots.GrabFocus();
    }

    private void RefreshSaveSlots()
    {
        int selected=SelectedSlot;
        saveSlots.Clear();
        for (int i=0;i<SaveSlotCount;i++)
        {
            string path=SlotPath(i);
            string summary=SlotExists(path) ? System.IO.File.GetLastWriteTime(
                System.IO.File.Exists(path) ? path : path+".bak").ToString("yyyy-MM-dd HH:mm") : "Empty";
            saveSlots.AddItem($"Slot {i+1:00}   ·   {summary}");
        }
        saveSlots.Select(selected);
        RefreshSlotButton();
    }

    private void RefreshSlotButton()
    {
        slotAction.Disabled=slotMode==SlotMode.Load && !SlotExists(SlotPath(SelectedSlot));
        slotMessage.Text="";
    }

    private bool SaveToSlot()
    {
        int selected=SelectedSlot;
        CaptureGardenState();
        var snapshot=SaveStore.Snapshot(pet);
        var mori=friend.Visible ? friend.Position : petZonePosition;
        var at=Camping ? campFrom : player.Position;
        var trees=new Dictionary<Vector3,(float Growth,Vector3? GroundPosition,int Bites)[]>(fruitGrowth);
        if (LivingGarden)
            foreach (var tree in GardenTrees.Where(tree=>!tree.IsFeeder))
                trees[tree.Position]=tree.Slots.Select(slot=>slot.CaptureGrowth()).ToArray();
        var treeSaves=trees.Select(entry=>new GardenFruitSave(entry.Key.X,entry.Key.Z,entry.Value.Select(slot=>
            new GardenFruitSlotSave(slot.Growth,slot.Bites,slot.GroundPosition?.X,slot.GroundPosition?.Y,slot.GroundPosition?.Z))
            .ToArray())).ToArray();
        snapshot.ManualLocation=new((int)zone,(int)petZone,at.X,at.Y,at.Z,mori.X,mori.Y,mori.Z,treeSaves,
            zone==GardenZone.Expedition ? travel.ExpeditionArea : null);
        foreach (var actor in GardenResidents)
        {
            var entry=snapshot.GardenEggs.FirstOrDefault(egg=>egg.Id==actor.Data.Id);
            if (entry==null || actor==heldEgg || actor.InFlight) continue;
            entry.X=actor.Position.X; entry.Y=actor.Position.Y; entry.Z=actor.Position.Z;
        }
        if (heldFruit is { SingleUse:true,Bites:0 } && eatTime<=0)
        {
            snapshot.AddFruit(heldFruit.Kind,1);
        }
        try
        {
            SaveStore.Save(SlotPath(selected),snapshot);
            RefreshSaveSlots();
            slotMessage.Text=$"Saved to slot {selected+1:00}.";
            return true;
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            slotMessage.Text="Could not write this save slot.";
            return false;
        }
    }

    private void LoadFromSlot()
    {
        int selected=SelectedSlot;
        var loaded=SaveStore.LoadSlot(SlotPath(selected));
        if (loaded?.ManualLocation is not { } location || !Enum.IsDefined((GardenZone)location.Zone) ||
            !Enum.IsDefined((GardenZone)location.MoriZone))
        {
            slotMessage.Text="This save slot could not be loaded.";
            return;
        }
        EnterGarden(loaded,location,$"Loaded slot {selected+1:00}.");if(StoryOpen)EnterStory();
    }

    // Another garden takes the place of the present one: from a slot, or a new one.
    private void EnterGarden(PetState loaded,GardenSaveLocation location,string message)
    {
        loaded.BirthMark??=Guid.NewGuid().ToString("N");EndFirstMeeting();storyGoesHome=false;
        if (racing) FinishRace(0,cancelled:true);
        if (machineOpen || machineOpening) CloseMachine();
        EmptyHandsOfTamagochi();
        FinishOffer();
        fruitGrowth.Clear();
        foreach (var tree in location.Trees ?? Array.Empty<GardenFruitSave>())
        {
            if (tree?.Slots==null || !float.IsFinite(tree.X) || !float.IsFinite(tree.Z)) continue;
            fruitGrowth[new(tree.X,0,tree.Z)]=tree.Slots.Where(slot=>slot!=null).Select(slot=>
                (Mathf.Clamp(slot.Growth,0,800),
                    slot.X is float x && slot.Y is float y && slot.Z is float z ? new Vector3(x,y,z) : (Vector3?)null,
                    Mathf.Clamp(slot.Bites,0,FruitTree.BiteCount))).ToArray();
        }
        MainLayer.Distress.Reset();
        MainLayer.Upset=pettingTime=0; MainLayer.PetCooldown=0;
        CloseCamp();var party=loaded.Expedition.Party;pet=loaded;
        pet.Stadium.Cancel();
        travel.ExpeditionArea=travel.RestoreArea(location.AreaId,pet.Expedition);
        petZone=(GardenZone)location.MoriZone;
        petZonePosition=petZone==GardenZone.Garden ? GardenArt.RelocateFromRear(new(location.MoriX,location.MoriY,location.MoriZ)) : new(location.MoriX,location.MoriY,location.MoriZ);
        bool noExpeditionTeam=(GardenZone)location.Zone==GardenZone.Expedition && ExpeditionRoster.Free(pet).Count==0;
        SwitchZone(noExpeditionTeam ? GardenZone.Lobby : (GardenZone)location.Zone,restoring:true);
        CancelSharedFor(friend, "Visual model replaced");
        friendArt.QueueFree();
        friendArt=BuildLifeArt();
        var at=noExpeditionTeam ? new Vector3(-8,0,9) : new Vector3(location.PlayerX,location.PlayerY,location.PlayerZ);
        if (at.IsFinite()) player.Position=zone==GardenZone.Garden ? GardenArt.RelocateFromRear(at) :
            zone==GardenZone.Expedition ? ExpeditionArt.RestorePosition(at,player,travel.ExpeditionArea) : zone==GardenZone.CoastalCove ? CoastalCove.Restore(at) : zone==GardenZone.Village ? VillageArt.Keep(at) : at;
        expeditionTeam?.Reposition(player.Position);RestoreParty(party);
        if (friend.Visible && petZonePosition.IsFinite()) friend.Position=zone==GardenZone.CoastalCove ? CoastalCove.LandPoint(petZonePosition) : petZonePosition;
        player.ResetPhysicsInterpolation();
        cameraRig.Follow(player.Position,0,true);
        moriAutonomy.WanderTarget=friend.Position+Vector3.Left*2;
        moriAutonomy.Roam=4;
        slotMode=SlotMode.Closed;
        pausedByFocus=paused=false;
        Save();
        Notify(message);
        if(titleOpen)EndTitle();
        UpdateUi();
    }

    // What is told stands on paper, not on the picture behind it: as wide and as high as its text, above the line of actions.
    private Panel toastPanel=null!;
    private Label cardName=null!;
    private void PlaceToast()
    {
        toastPanel.Visible=toast.Visible && toast.Text.Length>0;if(!toastPanel.Visible)return;
        int lines=Math.Max(1,toast.GetLineCount());float high=lines*23+16;
        float wide=lines>1 ? 940 : Math.Min(940,toast.GetThemeFont("font").GetStringSize(Words.In(toast.Text),fontSize:16).X+2);
        toast.Position=new(170,656-high+8);toast.Size=new(940,lines*23);
        toastPanel.Position=new(150,656-high);toastPanel.Size=new(wide+40,high);
    }

    private static Panel Panel(Control parent, Rect2 rect, Color color)
    {
        var panel = new Panel { Position = rect.Position, Size = rect.Size, MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = color, CornerRadiusTopLeft = 15, CornerRadiusTopRight = 15,
            CornerRadiusBottomLeft = 15, CornerRadiusBottomRight = 15 }); parent.AddChild(panel); return panel;
    }

    private static Label Text(Control parent, string text, int size, Rect2 rect, Color color)
    {
        var label = new Label { Text = text, Position = rect.Position, Size = rect.Size, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", size); label.AddThemeColorOverride("font_color", color);
        parent.AddChild(label); return label;
    }

    // The five abilities on the card: the level in a number, the way to the next one as a bar.
    private static readonly string[] CardSkills={"Fly","Power","Run","Stamina","Swim"};
    private readonly Dictionary<string,(Label Level,ProgressBar Way)> skillRows=new();
    internal static ProgressBar SkillBar(string name,Vector2 size)
    {
        static StyleBoxFlat Paper(string colour,int edge=0){var box=new StyleBoxFlat{BgColor=new(colour),BorderColor=new("8fa694")};box.SetCornerRadiusAll(5);box.SetBorderWidthAll(edge);return box;}
        var bar=new ProgressBar{MinValue=0,MaxValue=100,ShowPercentage=false,Size=size,CustomMinimumSize=size,Name="Progress_"+name,MouseFilter=Control.MouseFilterEnum.Ignore};
        bar.AddThemeStyleboxOverride("background",Paper("dfe6d6",1));bar.AddThemeStyleboxOverride("fill",Paper(name switch{"Swim"=>"5fa9c9","Fly"=>"a487dc","Run"=>"6db567","Power"=>"de7f55",_=>"e6b04f"}));return bar;
    }
    private void BuildSkillRows(Control card)
    {
        for(int i=0;i<CardSkills.Length;i++)
        {
            string name=CardSkills[i];float y=176+i*25;Text(card,name,15,new(43,y,70,24),new("50685c"));
            var level=Text(card,"",15,new(113,y,52,24),new("50685c"));var way=SkillBar(name,new(88,13));way.Position=new(168,y+5);card.AddChild(way);skillRows[name]=(level,way);
        }
    }

    private void UpdateUi()
    {
        if (formLabel == null) return;
        gardenHudRoot.Visible=!StadiumBlocking && !Camping && !PhotoActive && !ShowingScene;
        mainName.Text=pet.Name;
        PetState inspected=CardPet;
        details.Visible=!StadiumBlocking && (heldTamagochi?.State!=null || heldCompanion!=null || showStats || recentCardTime>0);
        cameraHint.Visible=!StadiumBlocking;
        controlsHint.Text=StadiumBlocking ? racing ? "Q Cheer   ·   Esc Leave competition   ·   Between bouts: Enter to continue" : "Choose a Tamagochi and competition   ·   Tab / arrows Navigate   ·   Enter Choose   ·   Esc Back" : OnWalk ? "WASD Move   Shift Run   Space Jump   Ctrl Dash   B Inventory   N Journal   P Photo   O Hide and seek   M Music   Esc Pause" : "WASD Move   Shift Run   Space Jump   Ctrl Dash   B Inventory   N Journal   M Music   Esc Pause";
        if (details.Visible)
        {
            cardName.Text=inspected.Name;
            formLabel.Text=$"{inspected.LifeStage}{(inspected.Grown ? " · "+inspected.Specialization : inspected.LeaningTo is "" or PetState.Normal ? "" : " → "+inspected.LeaningTo)}{(inspected.IsEgg ? "" : " · "+inspected.Alignment)} · Age {inspected.AgeYears}y";
            inspected.EnsureStatistics();foreach(var (name,row) in skillRows){var s=inspected.Stat(name);row.Level.Text=$"Lv {s.Level}";row.Way.Value=s.Progress;}
            favoritesLabel.Text=$"Favorite toy   {inspected.PreferredToy}\nFavorite fruit   {inspected.FavoriteFruit.Replace(" Fruit","")}\nFavorite instrument   {inspected.FavoriteInstrument}\nSociability   {inspected.Sociability}/100";
            weatherLabel.Text=WeatherCard(inspected);
        }
        if (relationshipSubject!=null) RefreshRelationshipDetail();
        raceLabel.Text="";
        var gardenTime=TimeSpan.FromSeconds(pet.GardenSeconds);
        zoneLabel.Text = $"{travel.Title(zone)}   ·   Garden {(int)gardenTime.TotalHours:00}:{gardenTime:mm\\:ss}";
        shopPanel.Visible=shopOpen;
        if (shopOpen) shopText.Text=$"{ShopShelf(shopColor)}\n{ShopItemLabel}\nBalance: {pet.Stars} stars\n\n\nLeft / Right: Item   Up / Down: Shelf   Enter: Buy   Esc: Close";
        RefreshShopPicture();
        bagPanel.Visible = showBag;
        if (showBag)
        {
            RefreshBagCatalog();
            RefreshAnimalBag();
            takeFruitButton.Disabled=!HandsAvailable;
            plantSeedButton.Disabled=!CanCultivate || !HandsAvailable;
            bagText.Text = $"Garden fruit   {pet.BagFruit}/12\nHeart Fruit   {pet.BagHeartFruit}/12  (V)\nRace stars   {pet.Stars}";
        }
        hint.Text = ContextActions();
        if(!plantPanel.Visible && !showBag && PlantInReach()!=null)hint.Text+="    "+Words.In("Z: Plant details");
        hint.Visible = hintPanel.Visible = !paused && hint.Text.Length>0;
        toast.Visible = messageTime > 0 && !StadiumBlocking; PlaceToast(); ShowMenu();
    }

    private string ContextActions()
    {
        if (shopOpen || machineOpen || machineOpening || machineLoad>0 || CampBusy) return "";
        if (!paused && transition<0 && CanTakeMeal()) return "E: Take fruit";
        if (paused || transition>=0 || releasePose>0 || MainLayer.InFlight || offerTime>0 || thinkTime>0 || eatTime>0) return "";
        if(StadiumBlocking)return "";
        if(zone==GardenZone.Stadium && FlatDistance(player.Position,new(0,0,5))<3)return "E: Tamagochi Race / Tamagochi Karate";
        if(Wildlife is {} wildlife && wildlife.Hint(player) is { Length:>0 } wildlifeHint)return wildlifeHint;
        if(SiteMission is {} mission && NearbyCamp()==null)return mission.Hint(player,expeditionTeam);
        if((HandsAvailable || GroveFood) && Place?.Hint(player,expeditionTeam) is { Length:>0 } placeHint)
            return placeHint.StartsWith(FawnMission.InYourHand) ? $"Face a Pet to offer the {heldFruit?.Berry?.Name}   |   E: Set down or throw" : placeHint;
        if(NearbyCaretaker()!=null)return "E: Talk to the caretaker";
        string action = "";
        var pickup=NearestPickup();
        if (AcademyHint() is { Length:>0 } academyHint) return academyHint;
        if(pickup==null && SupplyHint() is { Length:>0 } supplyHint)return supplyHint;
        if (heldCompanion!=null) return $"E: Set {heldCompanion.Pet.State.Name} down";
        if (heldEgg is { Data.Hatched:true } && zone!=GardenZone.Garden) return $"Carrying {heldEgg.Tamagochi?.Name}: take them home or to the Tamagochi Academy";
        if (heldEgg is { Data.Hatched:true }) return $"E: Set down or throw {heldEgg.Tamagochi?.Name}";
        if (heldEgg!=null || heldTamagochi is {Hatched:false}) return $"Hold X: Rock egg ({heldTamagochi!.ShakeTime:0.0}s)     E: Set down or throw";
        if(heldShell!=null)return "Face a free Tamagochi to offer the eggshell   |   E: Set down or throw";
        if (heldToy!=null) return $"Face a Tamagochi to offer the {heldToy.ItemName}   |   E: Set down or throw";
        if (zone==GardenZone.Lobby && !HandsHoldTamagochi && FlatDistance(player.Position,ZoneArt.PlazaShop)<2.5f)
            return "E: Egg Shop";
        if (CanOpenEmptyMachine()) return "E: Open Tamagochi Machine";
        if(pickup is MeadowGifts.Item present)return $"E: Take {present.Thing.Called}";
        if(pickup is Campfire fire)return (fire.Lit ? "E: Add wood" : "E: Light the campfire")+(NearbyCamp()!=null ? "     R: Make camp" : "");
        if(NearbyCamp()!=null)return "R: Make camp";
        if(pickup is BerryBush berries)return $"E: Pick {berries.Kind.Name}";
        if(HandsAvailable && pickup is EggShellBody shell)return $"E: Pick up {shell.ItemName}";
        if (!HandsHoldTamagochi && heldFruit==null && heldAnimal==null && pickup is ToyCar toy) return $"E: Pick up {toy.ItemName}";
        if (!HandsHoldTamagochi && heldFruit==null && heldAnimal==null && CompanionOf(pickup) is {} companion) return $"E: Pick up {companion.Pet.State.Name}";
        if (heldTamagochi==null && heldFruit==null && heldAnimal==null && LayerOf(pickup) is {} tamagochi) return tamagochi.Hatched ? $"E: Pick up {NameOf(tamagochi)}" : "E: Pick up egg";
        if (heldFruit!=null) action=CanStoreFruit() ? "E: Release fruit     G: Store in bag" : "E: Release fruit";
        else if (heldAnimal!=null) action=TamagochiReadyNearby(2.6f) ? "Face a Tamagochi to hand over animal  |  E: Release" : "E: Release animal";
        else if (heldTamagochi!=null) action=$"E: Set {NameOf(heldTamagochi)} down or throw while moving";
        else if (zone==GardenZone.Stadium && friend.Visible && pet.CanAct && pet.Energy>=15 &&
            FlatDistance(player.Position,new(0,0,5))<2.5f) action="E: Start race";
        else if (pickup is TrainingAnimal animal) action=$"E: Pick up {animal.AnimalName}";
        else if (pickup is FruitTree tree && tree.CanInteract)
            action=tree.HasFruitOnGround ? "E: Pick up fruit" : "E: Shake tree";
        if (PettableTamagochi() is {} pettable) action=AppendAction(action,$"F: Pet {NameOf(pettable)}");
        if (CanOfferBagFruit(true)) action=AppendAction(action,"V: Take Heart Fruit");
        if (CanOfferBagFruit()) action=AppendAction(action,"H: Take fruit from bag");
        if (friend.Visible && pet.CanAct && !MainLayer.Held && pet.RespondsToCall)
            action=AppendAction(action,"Q: Call Mori");
        if(care.NearbyHint(player.Position) is {Length:>0} careHint)action=AppendAction(action,Words.In(careHint));
        return AppendAction(action,ShellRemovalHint());
    }

    private static string AppendAction(string current,string action) =>
        current.Length==0 ? action : current+"     "+action;
}
