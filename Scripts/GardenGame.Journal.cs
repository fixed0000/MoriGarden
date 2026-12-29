using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// N opens the expedition journal anywhere outside a competition or a lesson.
public partial class GardenGame
{
    private ExpeditionJournalUi journal=null!;
    private readonly HashSet<string> journalKnown=new(StringComparer.Ordinal);
    private PetState? journalOwner;
    private float journalCheckIn;
    internal bool JournalOpen=>journal?.Open==true;
    private void BuildJournalUi()
    {
        journal=new ExpeditionJournalUi();AddChild(journal);
        BuildPhotoUi();BuildHideUi();teamUi.Photo=()=>TakeTeamPhoto();teamUi.Hide=()=>ToggleHideAndSeek();
        teamUi.OpenJournal=()=>{if(!paused && transition<0 && !teamUi.Choosing)OpenJournal();};
    }
    internal void OpenJournal(string? find=null)
    {
        if(memoriesOpen){memoriesOpen=false;memoriesPanel.Hide();}
        if(albumOpen)CloseAlbum();
        journal.PhotoFolder=ExpeditionPhotos.Folder(savePath);journal.Show(pet,JournalParty,find,zone==GardenZone.CoastalCove);
    }
    private (IReadOnlyList<MeadowMap.Walker>,IReadOnlyList<ExpeditionCrossing>) JournalParty()
    {
        if(zone!=GardenZone.Expedition || travel.ExpeditionArea!=WorldCatalog.Meadow || expeditionTeam==null)return (Array.Empty<MeadowMap.Walker>(),Array.Empty<ExpeditionCrossing>());
        var party=expeditionTeam.Members.Select(m=>new MeadowMap.Walker(m.Pet.State.Name,MeadowMap.Where(m.Body.Position),0,false))
            .Append(new("",MeadowMap.Where(player.Position),player.Rotation.Y,true)).ToArray();
        return (party,expeditionTeam.Navigation.Crossings);
    }
    // A walk lasts from the gate to the way home, whatever areas lie between; a loaded game starts a new one.
    private JournalWalk? walk;
    // A walk along the beach with a team is a walk of its own.
    private List<string>? beachWalkers;
    private void WatchWalk(GardenZone before,bool restoring)
    {
        if(zone==GardenZone.CoastalCove && pet.Expedition.BeachTeamIds.Count>0)
        {
            if(before!=GardenZone.CoastalCove || restoring || walk==null)walk=ExpeditionJournal.Begin(pet.Expedition,BeachDiscoveries.Ids);
            beachWalkers=pet.Expedition.BeachTeamIds.ToList();journal.HideStory();return;
        }
        if(zone==GardenZone.Expedition){beachWalkers=null;if(before!=GardenZone.Expedition || restoring || walk==null)walk=ExpeditionJournal.Begin(pet.Expedition,MeadowDiscoveries.Ids);journal.HideStory();return;}
        if(walk is not {} past)return;walk=null;var strolled=beachWalkers;beachWalkers=null;if(restoring)return;
        var ids=strolled!=null ? BeachDiscoveries.Ids : MeadowDiscoveries.Ids;
        var team=ExpeditionJournalUi.Household(pet).Where(p=>(strolled ?? pet.Expedition.LastTeamIds).Contains(p.Id)).Select(p=>(p.Id,p.State.Name));
        var story=ExpeditionJournal.Story(pet.Expedition,past,ids,team);
        if(!story.Empty)journal.TellStory(story,ids.Count(id=>ExpeditionJournal.Page(pet.Expedition,id)==JournalPage.Studied),strolled!=null);
    }
    // Says once when a Pet has filled a new page.
    private readonly HashSet<string> momentsKnown=new(StringComparer.Ordinal);
    private string[]? everyFind;
    private void WatchJournal(float dt)
    {
        if((journalCheckIn-=dt)>0)return;journalCheckIn=.5f;
        var ids=everyFind??=MeadowDiscoveries.Ids.Concat(BeachDiscoveries.Ids).ToArray();
        if(!ReferenceEquals(journalOwner,pet)){journalOwner=pet;momentsKnown.Clear();momentsKnown.UnionWith(pet.Expedition.Moments.Keys);journalKnown.Clear();ExpeditionJournal.Fresh(pet.Expedition,ids,journalKnown);return;}
        foreach(string id in pet.Expedition.Moments.Keys)if(momentsKnown.Add(id) && ExpeditionMoments.Find(id) is {} moment)
        {
            int seen=ExpeditionMoments.Seen(pet.Expedition),of=ExpeditionMoments.All.Count;
            Notify(seen>=of ? $"{moment.Title}! Every moment of the meadow has its stamp." : $"A moment to keep: {moment.Title} ({seen} of {of})  ·  N to open",seen>=of ? 9 : 5);break;
        }
        var fresh=ExpeditionJournal.Fresh(pet.Expedition,ids,journalKnown);if(fresh.Count==0)return;
        bool sea=BeachDiscoveries.Find(fresh[^1])!=null;var place=sea ? BeachDiscoveries.Ids : MeadowDiscoveries.Ids;
        int all=place.Count,known=place.Count(journalKnown.Contains);string name=MeadowDiscoveries.Find(fresh[^1])!.Title;
        Notify(known>=all ? $"{name}! The journal is complete: all {all} finds of {(sea ? "Coastal Cove" : "Windfall Meadow")}." : $"New in the journal: {name} ({known} of {all})  ·  N to open",known>=all ? 9 : 5);
    }

    // --journal-check: the rules above and the real panel; --journal-review also takes pictures.
    private bool journalCheckStarted;
    private void RunJournalCheck(){if(journalCheckStarted)return;journalCheckStarted=true;CheckJournal();}
    private async void CheckJournal()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);bool drawn=DisplayServer.GetName()!="headless";
            GetWindow().Title="MoriGarden — Isolated journal check";int checks=0;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("JOURNAL: "+description);}
            async System.Threading.Tasks.Task Frames(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            void Press(Key key)=>_UnhandledKeyInput(new InputEventKey { Pressed=true,PhysicalKeycode=key });
            pet.GardenEggs.Clear();pet.Expedition.Discoveries.Clear();
            pet.GardenEggs.Add(new(){Id="book-a",Hatched=true,Color="Yellow",Tamagochi=new(){Name="Fern"}});pet.GardenEggs.Add(new(){Id="book-b",Hatched=true,Color="Blue",Tamagochi=new(){Name="Pip"}});
            foreach(var p in new[]{pet}.Concat(pet.GardenEggs.Select(e=>e.Tamagochi!)))p.Energy=p.Fullness=90;
            pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToList();
            SwitchZone(GardenZone.Expedition);await Frames(4);SetProcess(true);
            WatchJournal(1);Check(journalKnown.Count==0,"A new garden has an empty journal");
            Press(Key.N);await Frames(3);Check(JournalOpen && journal.ProgressText.Contains("0 of 23") && journal.TitleText=="Not found yet","N opens it; nothing is named before it is found");
            var before=player.Position;Press(Key.Escape);Check(!JournalOpen && !paused,"Esc closes the journal, not the game");
            void Seen(string who,string id,TamagochiFindFeeling feeling,float liking,double at)=>pet.Expedition.Memory(who).Complete(new(id,MeadowDiscoveries.Find(id)!.Kind,new(0,0,0),10,1,DiscoveryReaction.Inspect),pet,at,new TamagochiFindPlan(feeling,liking,Array.Empty<TamagochiFindBeat>(),Array.Empty<TamagochiFindBeat>()));
            Seen("main","meadow/old-well",TamagochiFindFeeling.Loves,.9f,10);Seen("book-a","meadow/old-well",TamagochiFindFeeling.Scared,-.6f,20);
            pet.Expedition.Memory("book-b").Notice("meadow/lost-kite",25);
            journalCheckIn=0;WatchJournal(1);Check(toast.Text.Contains("Old well") && toast.Text.Contains("1 of 23"),"The first visit is announced once");
            toast.Text="";journalCheckIn=0;WatchJournal(1);Check(toast.Text=="","The second look says nothing");
            Press(Key.N);await Frames(3);
            Check(journal.TitleText=="Old well" && journal.OpinionTexts.Length==2 && journal.OpinionTexts[0].StartsWith(pet.Name,StringComparison.Ordinal) && journal.OpinionTexts[0].Contains("loves it") && journal.OpinionTexts[1].Contains("Fern is afraid of it"),"It opens at the newest page with the opinion of each Pet: "+string.Join(" / ",journal.OpinionTexts));
            journal.Select("meadow/lost-kite");Check(journal.TitleText=="Not found yet","A find seen from afar stays a shadow");
            journal.Turn(true);await Frames(3);Check(journal.MapOpen && journal.MapMarks.Count(m=>m.Known)==1,"The map marks only what was studied");
            for(int i=0;i<600 && !MeadowMap.Painted;i++)await Frames(1);Check(MeadowMap.Painted,"The map is painted");
            journal.TurnToPets();await Frames(3);
            Check(journal.PetsOpen && !journal.MapOpen && journal.PetText.StartsWith(pet.Name,StringComparison.Ordinal) && journal.PetText.Contains("1 of 23") && journal.TasteTexts.Contains("Old well"),"The Pets page shows what the first Pet loves: "+journal.PetText);
            pet.GardenEggs[0].Tamagochi!.History.Record(TamagochiMemoryKind.Pleasant,"rain-dance",WorldCatalog.Meadow,"Danced in the rain.",.6f,.4f);pet.GardenEggs[0].Tamagochi!.History.Record(TamagochiMemoryKind.Pleasant,"birds-rush",WorldCatalog.Meadow,"Ran into the middle of the birds.",.6f,.5f);
            Check(journal.WaysText=="","No habits before it has shown any");journal.SelectPet("book-a");Check(journal.WaysText=="Runs at birds  ·  Dances in the rain","Its habits stand under its name: "+journal.WaysText);
            journal.SelectPet("book-b");Check(journal.PetText.Contains("Pip") && journal.PetText.Contains("Has not studied") && journal.DiaryTexts.Length==1,"A Pet without a visit has an empty page");
            journal.TurnToMoments();await Frames(3);
            Check(journal.MomentsOpen && !journal.PetsOpen && journal.ProgressText.Contains("0 of 20") && journal.MomentText("rainbow").StartsWith("? | When the rain",StringComparison.Ordinal),"The page of moments has sixteen empty places with hints");
            expeditionTeam!.Discoveries.Mark(expeditionTeam.Members[1],"rainbow");expeditionTeam.Discoveries.Mark(expeditionTeam.Members[2],"rainbow");
            journalCheckIn=0;toast.Text="";WatchJournal(1);Check(toast.Text.Contains("Under the rainbow") && toast.Text.Contains("1 of 20"),"The first time is announced");
            journal.TurnToMoments();Check(journal.MomentText("rainbow")=="Under the rainbow | Fern looked up at the rainbow | 2 times" && journal.ProgressText.Contains("1 of 20"),"The stamp says who it was and how often");
            journal.Turn(false);Check(!journal.MomentsOpen && journal.ProgressText.Contains("1 of 23"),"The other pages come back");
            Press(Key.N);Check(!JournalOpen,"N closes it");
            Seen("book-b","meadow/lost-kite",TamagochiFindFeeling.Loves,.8f,pet.Expedition.ExplorationSeconds+20);pet.Expedition.ExplorationSeconds+=200;
            SwitchZone(GardenZone.Lobby);await Frames(3);
            Check(journal.StoryText.Contains("BACK FROM WINDFALL MEADOW") && journal.StoryText.Contains("2 new finds ") && journal.StoryText.Contains(pet.Name+" fell in love with the old well") && journal.StoryText.Contains("Pip fell in love with the lost kite"),"The way home sums up the walk: "+journal.StoryText.Replace("\n"," / "));Check(journal.StoryText.Contains("1 new moment") && !journal.StoryText.Contains("gift"),"It counts the first moments of this walk");
            SwitchZone(GardenZone.Expedition);await Frames(3);Check(journal.StoryText=="","A new walk puts the card away");
            SwitchZone(GardenZone.Lobby);await Frames(3);Check(journal.StoryText=="","A walk without a visit has no card");SwitchZone(GardenZone.Expedition);await Frames(3);
            ExpeditionKeepsakes.Give(pet.Expedition,"book-a","clover");SwitchZone(GardenZone.Lobby);await Frames(3);Check(journal.StoryText.Contains("1 new gift") && !journal.StoryText.Contains("moment"),"A present alone is worth a card");pet.Expedition.Keepsakes.Clear();SwitchZone(GardenZone.Expedition);await Frames(3);
            var json=System.Text.Json.JsonSerializer.Serialize(pet);Check(!json.Contains("journal",StringComparison.OrdinalIgnoreCase),"The journal adds nothing to the save");
            if(drawn && OS.GetCmdlineUserArgs().Contains("--journal-review"))
            {
                var feelings=Enum.GetValues<TamagochiFindFeeling>();int n=0;
                foreach(var find in MeadowDiscoveries.All)
                {
                    n++;if(n%4==0)continue;
                    foreach(var who in new[]{"main","book-a","book-b"})if((n+who.Length)%3!=0 || who=="main")Seen(who,find.Id,feelings[(n*3+who[^1])%7],((n*7+who[^1])%20)/10f-1,30+n);
                }
                SetProcess(true);OpenJournal("meadow/giant-snail-shell");await Frames(70);
                async System.Threading.Tasks.Task Shot(string name){await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,name+".jpg"),.94f);}
                await Shot("journal-finds");journal.Select("windfall/hollow-timber");await Frames(5);await Shot("journal-unknown");journal.Select("meadow/lost-kite");
                var spots=new[]{new Vector2(-30,8),new Vector2(-33,11),new Vector2(-28,12),new Vector2(-32,5)};player.Position=new(spots[0].X,3,spots[0].Y);player.Rotation=new(0,-2.2f,0);
                for(int i=0;i<3;i++)expeditionTeam!.Members[i].Body.Position=new(spots[i+1].X,3,spots[i+1].Y);
                journal.Turn(true);await Frames(20);await Shot("journal-map");journal.Close();teamUi.Update(expeditionTeam,true);await Frames(5);await Shot("journal-hud");
                foreach(var p in new[]{pet}.Concat(pet.GardenEggs.Select(e=>e.Tamagochi!)))foreach(string id in new[]{"meadow/lost-kite","meadow/old-well","meadow/giant-snail-shell"})
                    p.History.Record(TamagochiMemoryKind.IndependentStudy,id,WorldCatalog.Meadow,TamagochiFindReactions.Remembers(TamagochiFindFeeling.Loves,MeadowDiscoveries.Find(id)!.Title.ToLowerInvariant()),.7f,.6f);
                foreach(var m in ExpeditionMoments.All)if(m.Id!="dared" && m.Id!="stones" && m.Id!="called")ExpeditionMoments.Mark(pet.Expedition,new[]{"main","book-a","book-b"}[m.Id.Length%3],m.Id);
                OpenJournal();journal.TurnToMoments();await Frames(10);await Shot("journal-moments");journal.TurnToPets();await Frames(40);await Shot("journal-pets");journal.SelectPet("book-a");await Frames(40);await Shot("journal-pets-2");journal.Close();
                foreach(var memory in pet.Expedition.Discoveries.Values)foreach(var r in memory.Objects.Where(r=>r.Visits>0).Take(3))r.StudiedAt=pet.Expedition.ExplorationSeconds+5;
                foreach(var memory in pet.Expedition.Discoveries.Values){memory.Rewarded.Remove("meadow/lost-kite");if(memory.Find("meadow/lost-kite") is {} r)r.Visits=0;}
                foreach(string id in new[]{"rain-dance","rainbow","puddle"})pet.Expedition.Moments.Remove(id);
                walk=ExpeditionJournal.Begin(pet.Expedition,MeadowDiscoveries.Ids);foreach(string id in new[]{"rain-dance","rainbow","puddle"})ExpeditionMoments.Mark(pet.Expedition,"book-a",id);foreach(string id in new[]{"feather","heart"})ExpeditionKeepsakes.Give(pet.Expedition,"book-b",id);
                foreach(string id in new[]{"meadow/lost-kite"})Seen("book-a",id,TamagochiFindFeeling.Amazed,.7f,pet.Expedition.ExplorationSeconds+60);pet.Expedition.ExplorationSeconds+=700;
                SwitchZone(GardenZone.Lobby);await Frames(90);await Shot("journal-story");GD.Print("JOURNAL_PICTURES "+journal.PicturesReady);
            }
            GD.Print($"JOURNAL_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("JOURNAL_CHECK_FAILED: "+error);GD.Print("JOURNAL_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
