using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --beach-check: Pets walk along Coastal Cove with the player as they do in the forest.
// --beach-review (graphical) also takes pictures.
public partial class GardenGame
{
    private bool beachCheckStarted;
    private void RunBeachCheck(){if(beachCheckStarted)return;beachCheckStarted=true;CheckBeach();}
    private async void CheckBeach()
    {
        try
        {
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);bool review=OS.GetCmdlineUserArgs().Contains("--beach-review") && DisplayServer.GetName()!="headless";
            int checks=0;void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("BEACH: "+text);}
            async System.Threading.Tasks.Task Steps(int n,Func<bool>? until=null){for(int i=0;i<n && until?.Invoke()!=true;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            async System.Threading.Tasks.Task Shot(string name,Vector3 eye,Vector3 look)
            {
                if(!review)return;
                var was=camera.GlobalTransform;var ui=GetChildren().OfType<CanvasLayer>().Where(c=>c.Visible).ToArray();foreach(var c in ui)c.Hide();
                Engine.TimeScale=0;camera.GlobalPosition=eye;camera.LookAt(look);
                for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,name+".png"));foreach(var c in ui)c.Show();camera.GlobalTransform=was;Engine.TimeScale=beachPace;
            }
            pet.GardenEggs.Clear();pet.Name="Mori";pet.Energy=pet.Fullness=95;pet.Bond=70;pet.Swim=500;pet.Run=300;pet.Personality=new(){Energetic=70,Carefree=40};
            foreach(var (name,color,swim,character) in new[]{("Reed","Blue",400,new TamagochiPersonality{Energetic=60,Carefree=50}),("Pip","Pink",0,new TamagochiPersonality{Curious=80}),("Fern","Yellow",0,new TamagochiPersonality{Energetic=-80,Kindness=40})})
                pet.GardenEggs.Add(new(){Id="beach-"+name,Hatched=true,Color=color,Tamagochi=new(){Name=name,Personality=character,Swim=swim,Run=300,Energy=95,Fullness=95,Bond=70,Joy=60,Fun=60}});
            beachPace=review ? 2 : 4;Engine.MaxFps=0;Engine.PhysicsTicksPerSecond=60*beachPace;Engine.TimeScale=beachPace;Engine.MaxPhysicsStepsPerFrame=12;GD.Seed(41);

            // ---- At the gate in the plaza ----
            SwitchZone(GardenZone.Lobby);await Steps(3);
            void Gate(){travel.Arrived();travel.Detect(zone,new(999,0,999),pet.Expedition);portalCooldown=0;player.Position=WorldTravel.Point(WorldCatalog.Default.Routes.Single(r=>r.Id=="plaza-coast").Entrance)+Vector3.Up*.02f;CheckPortals();}
            async System.Threading.Tasks.Task Pass(){for(int i=0;i<200 && transition>=0;i++){AdvanceTransition(1/60f);await Steps(1);}await Steps(4);}
            pet.Expedition.LastTeamIds.Clear();Gate();Check(teamUi.Choosing,"The gate to the beach asks who comes along");
            teamUi.Cancel();Check(!teamUi.Choosing && zone==GardenZone.Lobby && transition<0,"Nobody goes when the player changes their mind");
            Gate();teamUi.Confirm();await Pass();Check(zone==GardenZone.CoastalCove && expeditionTeam==null && !OnWalk,"The player may go alone, as before");
            SwitchZone(GardenZone.Lobby);await Steps(2);pet.Expedition.LastTeamIds=new(){"main","beach-Reed","beach-Pip"};Gate();teamUi.Confirm();await Pass();
            var team=expeditionTeam;Check(zone==GardenZone.CoastalCove && OnWalk && team!=null && team.Members.Select(m=>m.Pet.State.Name).SequenceEqual(new[]{"Mori","Reed","Pip"}),"Mori, Reed and Pip come along");
            Check(!friend.Visible && petZone==GardenZone.Garden,"Mori is there once, and still lives in the garden");
            var nav=team!.Navigation;Check(nav.Area==WorldCatalog.Cove && nav.Landmarks.Length>=10,"The beach has its own map");
            var gate=nav.Nearest(player.Position);foreach(var spot in nav.Landmarks){var at=nav.Nearest(new(spot.X,0,spot.Y));if(ExpeditionCompanion.Flat(at,new(spot.X,0,spot.Y))>1.2f || nav.Path(gate,at).Length<2)throw new Exception($"No way to {spot}: nearest {at}");}
            Check(true,$"All {nav.Landmarks.Length} places of the beach can be reached from the gate");

            // ---- A walk along the whole shore ----
            var route=new[]{new Vector2(0,-9),new(CoastalCove.Shore(-6)+2,-6),new(CoastalCove.Shore(4)+2,4),new(CoastalCove.Shore(14)+2.4f,14),new(8,13),new(17,3),new(12,-6),new(3,-4)};
            float farthest=0,deepest=0,lowest=9;var walked=team.Members.ToDictionary(m=>m,_=>0f);var last=team.Members.ToDictionary(m=>m,m=>m.Body.Position);float apart=0,longest=0;
            int leg=0,frameCount=0;
            for(;leg<route.Length && frameCount<60*120;frameCount++)
            {
                var goal=route[leg];var here=new Vector2(player.Position.X,player.Position.Z);var way=goal-here;if(way.Length()<.3f){leg++;continue;}
                here+=way.Normalized()*Math.Min(way.Length(),2.6f/60);player.Position=new(here.X,CoastalCove.Water.Bed(here.X,here.Y)+.03f,here.Y);verticalSpeed=0;await Steps(1);
                float worst=0;
                foreach(var m in team.Members)
                {
                    var p=m.Body.Position;walked[m]+=ExpeditionCompanion.Flat(p,last[m]);last[m]=p;worst=Math.Max(worst,ExpeditionCompanion.Flat(p,player.Position));lowest=Math.Min(lowest,p.Y-CoastalCove.Water.Bed(p.X,p.Z));
                    if(!m.Bathing)deepest=Math.Max(deepest,CoastalCove.Water.Depth(new(p.X,p.Z)));
                }
                farthest=Math.Max(farthest,worst);apart=worst>14 ? apart+1/60f : 0;longest=Math.Max(longest,apart);
                if(leg==2 && way.Length()<3 && !shotShore){shotShore=true;await Shot("beach-shore",player.Position+new Vector3(4.6f,2.1f,-3.4f),player.Position+new Vector3(-.6f,.35f,-.6f));}
            }
            GD.Print($"BEACH WALK: {frameCount/60f:0} s, walked {string.Join(" ",walked.Select(w=>w.Key.Pet.State.Name+" "+w.Value.ToString("0")))}, farthest {farthest:0.0}, apart {longest:0.0} s, deepest {deepest:0.00}, over the ground {lowest:0.00}");
            Check(leg==route.Length && walked.Values.All(w=>w>35),"They walk the whole shore with the player");Check(longest<6 && farthest<24,"Nobody is left behind");
            Check(deepest<.1f && lowest>-.12f,"Whoever does not bathe stays on dry sand");

            // ---- Waiting, calling, exploring on their own ----
            team.Command("Wait",player.Position);var anchor=player.Position;player.Position=nav.Nearest(anchor+new Vector3(9,0,6));await Steps(60*14);
            Check(team.Members.All(m=>ExpeditionCompanion.Flat(m.Body.Position,anchor)<9),"They wait where they are told to");
            team.Command("Follow",player.Position);await Steps(60*25,()=>team.Members.All(m=>ExpeditionCompanion.Flat(m.Body.Position,player.Position)<5));Check(team.Members.All(m=>ExpeditionCompanion.Flat(m.Body.Position,player.Position)<6),"And come after the player again");
            var intents=new HashSet<string>();for(int i=0;i<60*45;i+=20){await Steps(20);foreach(var m in team.Members)intents.Add(m.Intent.ToString());}
            GD.Print("BEACH INTENTS: "+string.Join(", ",intents));Check(intents.Contains("Explore") && intents.Contains("Investigate") && intents.Count>=3,"While the player stands still they look around on their own");

            // ---- Finds ----
            var finds=team.Discoveries.Perception.Interests.Where(i=>i.Definition.Id.StartsWith("cove/",StringComparison.Ordinal)).ToArray();
            var palms=world.GetChildren().OfType<StaticBody3D>().Where(b=>b.HasMeta("coastal_palm")).Select(b=>new Vector2(b.Position.X,b.Position.Z)).ToArray();
            Check(finds.Length==BeachDiscoveries.All.Count && finds.All(i=>i.Definition.AreaId==WorldCatalog.Cove),"Seven finds of the beach");
            foreach(var item in finds)
            {
                var at=new Vector2(item.Position.X,item.Position.Z);float palm=palms.Min(p=>p.DistanceTo(at)),deep=CoastalCove.Water.Depth(at);var stand=nav.Nearest(item.Position);
                if(palm<1.1f || deep>.02f || ExpeditionCompanion.Flat(stand,item.Position)>1.7f || nav.Path(gate,stand).Length<2)throw new Exception($"{item.Definition.Id}: palm {palm:0.0}, water {deep:0.00}, nearest {ExpeditionCompanion.Flat(stand,item.Position):0.0}");
            }
            Check(true,"Each stands free on dry sand and can be reached");
            // Curious Pets that dare to go on their own; how many of them would go is another check's matter.
            void Keen(){foreach(var m in team.Members){var s=m.Pet.State;s.Energy=s.Fullness=95;s.Initiative=700;s.Curiosity=70;s.SocialNeed=0;}}
            var castle=finds.Single(i=>i.Definition.Id=="cove/sand-castle");
            // Tag with the waves has a check of its own (--sand-check).
            team.Waves.Enabled=team.Sand.Enabled=false;team.Waves.End();team.Sand.End();int alone=0,shown=0;var refused=new List<string>();
            foreach(var item in finds)
            {
                Keen();player.Position=nav.Nearest(item.Position+new Vector3(1.6f,0,1.2f))+Vector3.Up*.02f;team.Command("Call",player.Position);
                bool Seen()=>pet.Expedition.Discoveries.Values.Any(m=>m.Find(item.Definition.Id)?.Visits>0);
                await Steps(60*10,Seen);if(Seen())alone++;
                // Whatever nobody went to by itself the player shows them, as in the forest.
                for(int i=0;i<6 && !Seen();i++){string? said=team.Discoveries.BeginPlayerInvitation(item,player.Position);if(said!=null)shown++;await Steps(60*(said==null ? 3 : 25),Seen);if(!Seen())refused.Add($"{item.Definition.Id} {said ?? "no offer"}: "+string.Join(", ",team.Members.Select(m=>$"{m.Pet.State.Name} {m.Intent} {m.Play} {m.Pet.State.Energy:0} {ExpeditionCompanion.Flat(m.Body.Position,item.Position):0.0} m")));}
                if(item==castle)await Shot("beach-find",item.Position+new Vector3(-1.9f,1.25f,-1.9f),item.Position+Vector3.Up*.2f);
            }
            var studied=BeachDiscoveries.All.Where(f=>ExpeditionJournal.Page(pet.Expedition,f.Id)==JournalPage.Studied).Select(f=>f.Title).ToArray();
            GD.Print($"BEACH FINDS: {string.Join(", ",studied)}; by themselves {alone}, shown {shown}; {string.Join(" | ",refused)}");team.Waves.Enabled=team.Sand.Enabled=true;Check(studied.Length==finds.Length,"Every find is studied: by themselves or when the player shows it");
            Check(MeadowDiscoveries.All.All(f=>ExpeditionJournal.Page(pet.Expedition,f.Id)==JournalPage.Unknown),"The pages of the meadow stay as they were");
            var liked=pet.Expedition.Discoveries.SelectMany(d=>d.Value.Objects).Where(o=>o.Visits>0).Select(o=>o.Feeling).Distinct().Count();Check(liked>=2,$"They do not all feel the same about it: {liked} feelings");
            OpenJournal();for(int i=0;i<3;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            Check(journal.Beach && journal.ProgressText.Contains($"Coastal Cove  ·  {studied.Length} of {BeachDiscoveries.All.Count}"),"The journal opens at the page of the beach: "+journal.ProgressText);
            if(review){Engine.TimeScale=1;for(int i=0;i<60;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,"beach-journal.png"));Engine.TimeScale=beachPace;}
            journal.ShowPlace(false);Check(!journal.Beach && journal.ProgressText.Contains("Windfall Meadow  ·  0 of 23"),"And turns over to the meadow");journal.Close();

            // ---- In the sea ----
            foreach(var m in team.Members)m.Pet.State.Energy=90;
            float z=2,shore=CoastalCove.Shore(z);player.Position=new(shore+2,CoastalCove.Height(shore+2,z)+.03f,z);await Steps(60*8);
            player.Position=new(shore-4.2f,CoastalCove.Water.Bed(shore-4.2f,z)+.02f,z);var choices=new Dictionary<string,string>();bool swam=false;int bathShot=0;
            await Steps(60*60,()=>
            {
                foreach(var m in team.Members){if(m.LastBath is {} c)choices[m.Pet.State.Name]=c.ToString();var p=m.Body.Position;if(CoastalCove.Water.Depth(new(p.X,p.Z))>.2f)swam=true;}
                return choices.Count==3 && swam && ++bathShot>60*4;
            });
            GD.Print("BEACH BATH: "+string.Join(", ",choices.Select(c=>c.Key+" "+c.Value))+$", in the water {swam}");Check(choices.Count==3 && swam,"When the player wades into the sea each decides what to do, and somebody swims along");
            await Shot("beach-bath",new(shore+3.2f,2.2f,z+5.4f),new(shore-3.4f,.2f,z));
            player.Position=new(shore+5,CoastalCove.Height(shore+5,z)+.03f,z);await Steps(60*45,()=>team.Members.All(m=>!m.Bathing && CoastalCove.Water.Depth(new(m.Body.Position.X,m.Body.Position.Z))<.02f));
            Check(team.Members.All(m=>!m.Bathing && CoastalCove.Water.Depth(new(m.Body.Position.X,m.Body.Position.Z))<.02f),"All come out of the sea again");

            // ---- Games ----
            // Gulls and waves call the Pets to games of their own: this part is about one game only.
            team.Plays=false;await Steps(60*40,()=>team.Members.All(m=>m.Play==null));
            foreach(var m in team.Members)m.Pet.State.Energy=90;
            player.Position=nav.Nearest(new(9,0,8))+Vector3.Up*.02f;team.Command("Call",player.Position);await Steps(60*20,()=>team.Members.All(m=>ExpeditionCompanion.Flat(m.Body.Position,player.Position)<4));
            // As in the meadow (--hide-check): the game begins when nobody is resting or answering the call any more.
            await Steps(60*25,()=>team.Members.All(m=>m.ReadyForDiscovery && !m.Busy));
            string? refusal=team.StartHide(player.Position);Check(refusal==null && team.Hide.Hiders.Count>=2,$"Hide and seek among the palms: {team.Hide.Hiders.Count} hide ({refusal}; {team.Hide.Covers} hiding places; {string.Join(", ",team.Members.Select(m=>$"{m.Pet.State.Name} {m.Intent} {m.Play} ready {m.ReadyForDiscovery} {ExpeditionCompanion.Flat(m.Body.Position,player.Position):0.0} m"))})");
            await Steps(60*14);Check(team.Hide.Now==HideAndSeek.Phase.Seek,"They have run off to hide");team.Hide.Cancel();await Steps(60*3);
            team.Command("Call",player.Position);await Steps(60*15,()=>team.Members.All(m=>ExpeditionCompanion.Flat(m.Body.Position,player.Position)<4));
            Check(PhotoAllowed && team.TakePhoto(player.Position,player.Position+new Vector3(-4,2,0)),"A picture of the team can be taken");team.Photo.Cancel();await Steps(20);

            team.Plays=true;
            // ---- In the arms ----
            await Steps(60*6);var reed=team.Members[1];reed.Body.Position=nav.Nearest(player.Position+Vector3.Right);reed.Body.ResetPhysicsInterpolation();
            Check(NearbyCompanion()!=null,"A Pet of the team can be picked up");PickUpCompanion(NearbyCompanion()!);await Steps(60*2);Check(heldCompanion!=null && !CarryBlocksRoute("plaza"),"The way out is open with it in the arms");
            {
                // Carried along at a run: the feet hang still, the body neither walks nor shakes, and it is drawn as smoothly as the player.
                var art=heldCompanion!.Art;var left=(Node3D)art.FindChild("FootL",true,false);var right=(Node3D)art.FindChild("FootR",true,false);
                var home=player.Position;float gapped=0,tilt=0,tremble=0,before=0,swing=0;
                for(int i=0;i<150;i++)
                {
                    player.Position=nav.Nearest(home)+Vector3.Right*(i*2.2f/60);await Steps(1);if(i<20){before=ImportedTamagochi.Lean(art).X;continue;}
                    gapped=Mathf.Max(gapped,Mathf.Abs(left.Rotation.X-right.Rotation.X));tilt=Mathf.Max(tilt,ImportedTamagochi.Lean(art).Length());swing=Mathf.Max(swing,Mathf.Abs(left.Rotation.X-.32f));tremble=Mathf.Max(tremble,Mathf.Abs(ImportedTamagochi.Lean(art).X-before));before=ImportedTamagochi.Lean(art).X;
                }
                Check(gapped<.02f && swing<.06f,$"In the arms the feet do not walk ({gapped:0.000} apart, {swing:0.000} swing)");
                Check(tilt<.05f && tremble<.01f,$"and it does not shake ({tilt:0.000} lean, {tremble:0.0000} in a step)");
                Check(heldCompanion.Body.PhysicsInterpolationMode==PhysicsInterpolationModeEnum.On,"It is drawn as smoothly as the player who carries it");
                player.Position=home;await Steps(5);
            }
            SetCompanionDown();await Steps(60*2);Check(heldCompanion==null && team.Members.All(m=>!m.Held),"And it is set down on the sand");
            Check(team.Members.All(m=>m.Body.PhysicsInterpolationMode!=PhysicsInterpolationModeEnum.On),"On its own feet it is drawn as before");

            // ---- Home and back ----
            SwitchZone(GardenZone.Lobby);await Steps(2);
            Check(journal.StoryText.Contains("BACK FROM COASTAL COVE") && journal.StoryText.Contains("7 of 7 in the journal"),"At home the story of the beach is told: "+journal.StoryText.Split('\n')[1]);journal.HideStory();
            pet.Expedition.BeachTeamIds=new(){"main","beach-Reed","beach-Pip"};SwitchZone(GardenZone.CoastalCove);await Steps(3);

            // ---- Saved and loaded ----
            var copy=SaveStore.Snapshot(pet);Check(copy.Expedition.BeachTeamIds.SequenceEqual(new[]{"main","beach-Reed","beach-Pip"}),"The save knows who is on the beach");
            SwitchZone(GardenZone.CoastalCove,restoring:true);await Steps(4);Check(expeditionTeam?.Members.Count==3 && !friend.Visible,"After loading they are on the beach again");
            // Mori lives on the beach and stays at home: two others come.
            petZone=GardenZone.CoastalCove;petZonePosition=CoastalCove.LandPoint(new(4,0,0));pet.Expedition.LastTeamIds=new(){"beach-Fern","beach-Pip"};SwitchZone(GardenZone.Lobby);
            Check(pet.Expedition.BeachTeamIds.Count==0 && expeditionTeam==null,"On the way home the walk is over");Check(journal.StoryText=="","A walk without a visit has no card");await Steps(2);Gate();teamUi.Confirm();await Pass();
            Check(friend.Visible && expeditionTeam?.Members.Count==2 && DressablePets().Count()==3 && ZoneInteractionLayers().Count()==3,"Mori, who lives here, meets the two who came");
            await Steps(60*20);Check(IsInstanceValid(friend) && CoastalCove.Water.Depth(new(friend.Position.X,friend.Position.Z))<.7f && expeditionTeam!.Members.All(m=>m.Body.Position.Y>-.6f),"They all go on living side by side");
            await Shot("beach-together",friend.Position+new Vector3(3.4f,1.9f,3.4f),friend.Position+Vector3.Up*.3f);
            petZone=GardenZone.Garden;SwitchZone(GardenZone.Lobby);SwitchZone(GardenZone.Garden);await Steps(3);
            Check(friend.Visible && GardenResidents.Count()==3,"At home everybody is where they live");
            GD.Print("BEACH_CHECK_OK "+checks);Engine.TimeScale=1;GetTree().Quit();
        }
        catch(Exception ex){GD.PrintErr("BEACH_CHECK_FAILED: "+ex);GetTree().Quit(1);}
    }
    private int beachPace=1;
    private bool shotShore;
}
