using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool observationCheckStarted;
    private async void RunObservationChecks()
    {
        if(observationCheckStarted)return;observationCheckStarted=true;
        try
        {
            SetPhysicsProcess(false);string input=OS.GetEnvironment("MORI_OBSERVATION_INPUT");if(!File.Exists(input))throw new Exception("Copied input garden required");
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);int checks=0;double clock=78060;
            TamagochiIntroductions.Candidate[] actors=Array.Empty<TamagochiIntroductions.Candidate>();
            void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;GD.Print("GARDEN_OBSERVATION: "+message);}
            async Task Fixture(Vector3 at)
            {
                casualSocial.Cancel();companionWalk.Cancel();sharedRest.Cancel();introductions.Cancel();ballGame.Cancel();musicGroup.Cancel();moriLeisure.Cancel(friendArt);
                pet=SaveStore.Load(input,out _);pet.GardenSeconds=clock+=1200;mainActivity=null;carrying=sleeping=false;releasePose=callTime=0;
                petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);friend.Visible=true;friend.Position=at;friend.Rotation=new(0,Mathf.Pi,0);friendArt.QueueFree();friendArt=BuildLifeArt();player.Position=new(45,0,30);tamagochiMotion.Reset();
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                actors=BallParticipants().OrderBy(c=>c.Id=="main" ? "" : c.Id,StringComparer.Ordinal).ToArray();
                for(int i=1;i<actors.Length;i++)actors[i].Actor.Position=new(40+i*3,0,20);
                foreach(var c in actors){c.Pet.Fullness=c.Pet.Energy=95;c.Pet.Fun=100;c.Pet.SocialNeed=0;c.Pet.CourtshipReadiness=0;c.Pet.BloomRemaining=0;c.Pet.Personality!.Curious=100;ImportedTamagochi.ClearActionPause(c.Art);AdapterFor(c.Actor).Begin(0,c.Pet,ActivityContext,false,false,false,false);AdapterFor(c.Actor).Coordinator.Suspend("");}
                pet.GardenSeconds+=150;MainActivity.Begin(0,pet,ActivityContext,false,false,false,false);MainActivity.Coordinator.Suspend("");AdvanceTamagochiMemories(0);
            }
            string Persistent()=>JsonSerializer.Serialize(new{pet.SocialLinks,pets=actors.Select(c=>new{c.Pet.Personality,c.Pet.History,c.Pet.ActivityHabits,c.Pet.LearnedPreferences,c.Pet.Statistics})});
            async Task Observe(GardenObservationKind kind,Vector3 at)
            {
                await Fixture(at);string before=Persistent();int done=moriLeisure.Observation.Completed;
                Check(moriLeisure.Observation.TryBegin(friend,friendArt,pet,kind),"real existing "+kind+" is detected with a safe reachable viewing point");
                MainActivity.Coordinator.Adopt(TamagochiActivity.Leisure,"TamagochiLeisure",ActivityInterruptibility.LongOptional);float watching=0;bool captured=false;
                for(int i=0;i<650 && moriLeisure.Active;i++)
                {
                    pet.GardenSeconds+=.05;MainActivity.Begin(.05f,pet,ActivityContext,false,false,false,false);
                    if(moriLeisure.Observation.Watching)watching+=.05f;
                    moriLeisure.Step(friend,friendArt,pet,tamagochiMotion,.05f,true);AdvanceTamagochiMemories(.05f);
                    if(GardenArt.IsPondWater(friend.Position))throw new Exception("Entered unsafe water");
                    if(!captured && watching>1.5f)
                    {
                        captured=true;camera.GlobalPosition=friend.Position+new Vector3(3,2.5f,4);camera.LookAt(friend.Position+Vector3.Up*.3f);
                        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,"observation-"+kind+".png"));
                    }
                }
                GD.Print($"OBS_RESULT {kind} watch={watching} at={friend.Position} reason={moriLeisure.Observation.LastReason} phase={moriLeisure.Observation.Phase}");
                Check(moriLeisure.Observation.Completed==done+1 && watching>=3.9f && watching<=8.1f,kind+" observation completes after real approach and 4–8 seconds looking");
                Check(Persistent()==before,"looking gives no memory, habit, friendship, preference or statistical reward");
                Check(!moriLeisure.Observation.TryBegin(friend,friendArt,pet,kind) && moriLeisure.Observation.CooldownRemaining>=74,"individual cooldown prevents immediate repeated looking");
                if(kind==GardenObservationKind.Pond)Check(new Vector2(friend.Position.X-GardenArt.Pond.X,friend.Position.Z-GardenArt.Pond.Z).Length()>GardenArt.PondRadius+.6f,"pond viewing keeps the whole Tamagochi safely outside water");
            }
            await Observe(GardenObservationKind.Tree,new(19,0,-4));
            await Observe(GardenObservationKind.Pond,GardenArt.Pond+Vector3.Back*(GardenArt.PondRadius+3));
            await Fixture(new(19,0,-4));Check(moriLeisure.Observation.TryBegin(friend,friendArt,pet,GardenObservationKind.Tree),"a separate observation can begin after cooldown");
            player.Position=friend.Position+Vector3.Back*.6f;int cancelled=moriLeisure.Observation.Cancelled;Interact();
            Check(carrying && !moriLeisure.Active && moriLeisure.Observation.Cancelled==cancelled+1,"actual player pickup cancels the Leisure observation");
            await Fixture(new(19,0,-4));actors[1].Actor.Position=GardenArt.Pond+Vector3.Back*(GardenArt.PondRadius+3);actors[2].Actor.Position=new(8,0,10);
            foreach(var c in actors.Take(3)){c.Actor.Rotation=new(0,Mathf.Pi,0);AdapterFor(c.Actor).Begin(0,c.Pet,ActivityContext,false,false,false,false);}
            pet.GardenSeconds+=150;int observed=0;bool sawWander=false;
            for(int i=0;i<500;i++)
            {
                pet.GardenSeconds+=.05;MainActivity.Begin(.05f,pet,ActivityContext,false,false,false,false);MainActivity.Select(true);MoveFriend(.05f);UpdateEggs(.05f);
                sawWander |= actors.Take(3).Any(c=>AdapterFor(c.Actor).Coordinator.SelectedActivity==TamagochiActivity.Wander);
                if(moriLeisure.Observation.Active || actors.Skip(1).Take(2).Any(c=>((GardenEgg)c.Actor).LeisureExecutor.Observation.Active))observed++;
            }
            Check(sawWander,"ordinary Wander is still chosen alongside Leisure during short autonomy");
            Check(observed>0,"short three-Tamagochi autonomy selects observation through the existing Leisure coordinator");
            Check(actors.Take(3).All(c=>!GardenArt.IsPondWater(c.Actor.Position)) && !ReferenceEquals(moriLeisure.Observation,((GardenEgg)actors[1].Actor).LeisureExecutor.Observation),"several residents keep independent observation state and remain on dry ground");
            await Fixture(new(20,0,14));moriLeisure.BeginRoute(0);Check(moriLeisure.Active && moriLeisure.Observation.Active==false,"existing Leisure routes remain a separate valid option");moriLeisure.Cancel(friendArt);
            moriLeisure.BeginSky(TamagochiLeisure.SkySpots[0]);Check(moriLeisure.Active && !moriLeisure.Observation.Active,"existing sky watching remains available");moriLeisure.Cancel(friendArt);
            var peer=actors[1];peer.Actor.Position=new(20,0,15.3f);pet.SocialNeed=peer.Pet.SocialNeed=85;var link=pet.SocialLink("main",peer.Id,true)!;link.Met=link.Introduced=true;link.SetScoreFrom("main",0);link.SetScoreFrom(peer.Id,0);
            foreach(var c in new[]{actors[0],peer}){AdapterFor(c.Actor).Coordinator.Suspend("");ImportedTamagochi.ClearActionPause(c.Art);}
            Check(casualSocial.TryStart(pet,actors[0],peer,true,true),"ordinary social greeting remains available after observation cancellation");casualSocial.Cancel();
            File.WriteAllText(Path.Combine(directory,"garden-observation-check.json"),JsonSerializer.Serialize(new{passed=true,checks,autonomySeconds=25,observed}));
            GD.Print("GARDEN_OBSERVATION_SCENE_OK");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("GARDEN_OBSERVATION_SCENE_FAILED: "+e);GetTree().Quit(1);}
    }
}
