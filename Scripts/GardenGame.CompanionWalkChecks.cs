using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool companionCheckStarted;
    private void RunCompanionWalkChecks(){if(companionCheckStarted)return;companionCheckStarted=true;CheckCompanionWalkScene();}
    private async void CheckCompanionWalkScene()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            string input=OS.GetEnvironment("MORI_WALK_INPUT");if(!File.Exists(input))throw new Exception("Explicit safe MORI_WALK_INPUT required");
            TamagochiIntroductions.Candidate[] actors=Array.Empty<TamagochiIntroductions.Candidate>();double clock=40000;int checks=0;var runs=new List<object>();
            bool review=OS.GetCmdlineUserArgs().Contains("--companion-walk-review");
            GetWindow().Title="MoriGarden — Isolated companion walk check";
            var viewBridge=new TamagochiEditorBridge(directory);
            Dictionary<string,PetState> Roster()=>actors.ToDictionary(c=>c.Id,c=>c.Actor==friend ? pet : c.Pet);
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("COMPANION_WALK: "+description);}
            async Task Fixture()
            {
                companionWalk.Cancel();casualSocial.Cancel();introductions.Cancel();musicGroup.Cancel();ballGame.Cancel();
                pet=SaveStore.Load(input,out _);clock+=400;pet.GardenSeconds=clock;
                foreach(var p in new[]{pet}.Concat(pet.GardenEggs.Where(e=>e.Tamagochi!=null).Select(e=>e.Tamagochi!)))
                {p.Fullness=p.Energy=85;p.Fun=100;p.SocialNeed=90;p.CourtshipReadiness=0;p.BloomRemaining=0;}
                mainActivity=null;carrying=false;callTime=0;sleeping=false;petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
                friend.Visible=true;friend.Position=new(20,0,14);friend.Rotation=new(0,Mathf.Pi/2,0);tamagochiMotion.Reset();player.Position=new(40,0,30);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                actors=BallParticipants().OrderBy(c=>c.Id=="main" ? "" : c.Id,StringComparer.Ordinal).ToArray();
                for(int i=1;i<actors.Length;i++){actors[i].Actor.Position=i==1 ? new(20,0,15.3f) : new(35+i*3,0,20);actors[i].Actor.Rotation=friend.Rotation;}
                foreach(var c in actors){AdapterFor(c.Actor).Begin(0,c.Pet,ActivityContext,false,false,false,false);AdapterFor(c.Actor).Coordinator.Suspend("");ImportedTamagochi.ClearActionPause(c.Art);}
                for(int i=0;i<actors.Length;i++)for(int j=i+1;j<actors.Length;j++)
                {var l=pet.SocialLink(actors[i].Id,actors[j].Id,true)!;l.Met=l.Introduced=true;l.SetScoreFrom(actors[i].Id,0);l.SetScoreFrom(actors[j].Id,0);}
                GD.Seed(1802);camera.GlobalPosition=new(22,4,20);camera.LookAt(new Vector3(22,.2f,14));
            }
            TamagochiMotion Motion(TamagochiIntroductions.Candidate c)=>c.Actor is GardenEgg egg ? egg.Motion : tamagochiMotion;
            void Start(Vector3 target)
            {
                if(!companionWalk.TryStart(pet,actors[0],actors[1],Motion(actors[0]),Motion(actors[1]),CasualReady(actors[0],initiator:true),CasualReady(actors[1]),target))throw new Exception("Walk could not start on checked target");
                var lead=IndividualActionFor(actors[0].Actor)?.Lifecycle.Current;
                var peer=IndividualActionFor(actors[1].Actor)?.Lifecycle.Current;
                Check(lead?.SharedSessionId is {} id && peer?.SharedSessionId==id && lead.Id!=peer.Id,
                    "walk participants own separate actions in the same live session");
                Check(lead?.SharedRole=="Initiator" && peer?.SharedRole=="Invited","walk records both participant roles");
                PauseForSocial(actors[0]);PauseForSocial(actors[1]);
            }
            string Persistent()=>JsonSerializer.Serialize(new{pet.SocialLinks,pets=actors.Select(c=>new{c.Pet.Personality,c.Pet.History,c.Pet.ActivityHabits,c.Pet.LearnedPreferences,c.Pet.Joy})});
            void Step(float dt=.05f){pet.GardenSeconds+=dt;companionWalk.Advance(dt,pet,c=>CasualReady(c,continuing:true));ResolveTamagochiContacts();}
            async Task Run(string name)
            {
                int done=companionWalk.Completed;float minimum=100,maximum=0,distanceA=0,distanceB=0;int detours=0;ulong queries=TamagochiGroundNavigation.Queries;
                for(int f=0;f<720 && companionWalk.Active;f++)
                {
                    var a=actors[0].Actor.Position;var b=actors[1].Actor.Position;Step();
                    float separation=FlatDistance(actors[0].Actor.Position,actors[1].Actor.Position);minimum=Math.Min(minimum,separation);maximum=Math.Max(maximum,separation);
                    distanceA+=FlatDistance(a,actors[0].Actor.Position);distanceB+=FlatDistance(b,actors[1].Actor.Position);detours=Math.Max(detours,companionWalk.Detours);
                    CheckWater();
                    if(f%10==0)viewBridge.Poll(Roster(),false,EditorRhythmContext,ExpressionDiagnostics,CasualSocialDiagnostics,NavigationDiagnostics,CompanionWalkDiagnostics);
                    if(review)await ToSignal(GetTree().CreateTimer(.05),SceneTreeTimer.SignalName.Timeout);
                    if(f%20==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    if(f==100){await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,name+".png"));}
                    if(f%100==0)GD.Print($"WALK_PROGRESS: {name} {companionWalk.Elapsed:F1}s {companionWalk.Phase} a={actors[0].Actor.Position} b={actors[1].Actor.Position}");
                }
                Check(companionWalk.Completed==done+1,$"{name}: real pair reaches a safe goal and finishes ({companionWalk.Elapsed:F2}s), last cancel={companionWalk.LastCancellationReason}");
                Check(minimum>=.85f && maximum<3 && distanceA>2 && distanceB>2,$"{name}: two real walkers move without pushing, separation {minimum:F2}–{maximum:F2}");
                if(name=="wall")Check(detours>0,"existing 3.1 detour is actually used around the collider");
                runs.Add(new{name,seconds=companionWalk.Elapsed,minimum,maximum,distanceA,distanceB,detours,queries=TamagochiGroundNavigation.Queries-queries});
            }
            void CheckWater(){if(actors.Take(2).Any(c=>GardenArt.IsPondWater(c.Actor.Position)))throw new Exception("Dry companion walk entered pond");}
            await Fixture();string before=Persistent();float need=pet.SocialNeed;Start(new(24,0,14));await Run("open");
            Check(Persistent()==before && pet.SocialNeed==need-4,"successful walk gives one contact, no relationship/memory/Joy/habit/innate change");
            await Fixture();var wall=new StaticBody3D{Position=new(22,.6f,14),CollisionLayer=1};world.AddChild(wall);
            wall.AddChild(new CollisionShape3D{Shape=new BoxShape3D{Size=new(.5f,1.2f,1.4f)}});await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            Check(!companionWalk.TryStart(pet,actors[0],actors[1],Motion(actors[0]),Motion(actors[1]),true,true,new(22,0,14)),"unreachable goal inside a real obstacle is refused before reservation");
            Start(new(24,0,14));await Run("wall");wall.Free();
            await Fixture();Start(new(24,0,14));Step();need=pet.SocialNeed;int cancelled=companionWalk.Cancelled;
            player.Position=friend.Position+Vector3.Back*.6f;Interact();
            Check(carrying && !GardenSocialUses(actors[0].Actor) && !GardenSocialUses(actors[1].Actor) && companionWalk.Cancelled==cancelled+1 && pet.SocialNeed==need,"actual player pickup releases both, no completion reward");
            await Fixture();Start(new(24,0,14));Step();var phase=companionWalk.Phase;
            var roster=new Dictionary<string,PetState>{{"main",pet}};foreach(var c in actors.Skip(1))roster[c.Id]=c.Pet;
            var bridge=new TamagochiEditorBridge(directory);bridge.Poll(roster,true,EditorRhythmContext,ExpressionDiagnostics,CasualSocialDiagnostics,NavigationDiagnostics,CompanionWalkDiagnostics);
            var snapshot=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(directory,"tamagochi-editor-state.json")))!;
            File.WriteAllText(Path.Combine(directory,"tamagochi-editor-request.json"),new System.Text.Json.Nodes.JsonObject{["session"]=snapshot["session"]!.DeepClone(),["id"]="walk-rebind",["target"]="main",["patch"]=new System.Text.Json.Nodes.JsonObject{["Fun"]=99}}.ToJsonString());
            var updated=bridge.Poll(roster,true);Check(updated!=null,"real editor request accepted during walk");
            var old=pet;pet=updated!;RebindGardenExecutors("main",pet);float oldNeed=old.SocialNeed;
            Check(companionWalk.Active && companionWalk.Phase==phase,"editor rebind retains actual pair and stage");
            for(int i=0;i<720 && companionWalk.Active;i++)Step();Check(pet.SocialNeed==oldNeed-4 && old.SocialNeed==oldNeed,"finish affects rebound state exactly once");
            await Fixture();Start(new(24,0,14));SwitchZone(GardenZone.CoastalCove,restoring:true);Check(!companionWalk.Active,"zone transition cancels before removing participants");
            await Fixture();
            Check(casualSocial.TryStart(pet,actors[0],actors[1],true,true),"existing 1.8A greeting still starts");PauseForSocial(actors[0]);PauseForSocial(actors[1]);
            int greetings=casualSocial.Runtime.Successful;for(int i=0;i<600 && casualSocial.Active;i++){pet.GardenSeconds+=.02f;casualSocial.Advance(.02f,pet,c=>CasualReady(c,continuing:true));}
            Check(casualSocial.Runtime.Successful==greetings+1,"existing greeting completes normally with walk integration");
            await Fixture();actors[2].Actor.Position=new(20,0,16.7f);actors[3].Actor.Position=new(21.3f,0,16.7f);
            int prior=companionWalk.Completed,priorCancels=companionWalk.Cancelled,starts=0,walkFrames=0;bool was=false;
            for(int f=0;f<1800;f++)
            {
                const float dt=.05f;pet.GardenSeconds+=dt;StepMoriPhysiology(dt);_PhysicsProcess(dt);
                if(companionWalk.Active){walkFrames++;if(!was)starts++;}was=companionWalk.Active;
                if(f%20==0)viewBridge.Poll(Roster(),false,EditorRhythmContext,ExpressionDiagnostics,CasualSocialDiagnostics,NavigationDiagnostics,CompanionWalkDiagnostics);
                if(f%60==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            Check(starts>0 && companionWalk.Completed>prior && walkFrames<1800,"90-second four-Tamagochi normal autonomy independently selects and completes a walk");
            var report=new{passed=true,checks,runs,autonomySeconds=90,starts,completed=companionWalk.Completed-prior,cancelled=companionWalk.Cancelled-priorCancels,walkFrames,ids=actors.Select(c=>c.Id)};
            File.WriteAllText(Path.Combine(directory,"companion-walk-check.json"),JsonSerializer.Serialize(report));GD.Print("COMPANION_WALK_SCENE_OK: "+JsonSerializer.Serialize(report));GetTree().Quit();
        }
        catch(Exception e){GD.PushError("COMPANION_WALK_SCENE_FAILED: "+e);GetTree().Quit(1);}
    }
}
