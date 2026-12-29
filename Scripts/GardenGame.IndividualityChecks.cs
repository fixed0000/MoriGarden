using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool individualityStarted;
    private async void RunIndividualityChecks()
    {
        if(individualityStarted)return;individualityStarted=true;
        try
        {
            SetPhysicsProcess(false);string input=OS.GetEnvironment("MORI_INDIVIDUALITY_INPUT");if(!File.Exists(input))throw new Exception("Copied input garden required");
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);int checks=0;
            void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("INDIVIDUALITY: "+text);}
            pet=SaveStore.Load(input,out _);mainActivity=null;carrying=sleeping=false;callTime=releasePose=0;petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
            friend.Visible=true;friend.Position=new(20,0,14);friendArt.QueueFree();friendArt=BuildLifeArt();player.Position=new(50,0,30);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var peers=world.GetChildren().OfType<GardenEgg>().Where(e=>e.Tamagochi!=null && e.Data.Hatched).ToArray();var peer=peers[0];
            foreach(var e in peers)e.Position=new(45+Array.IndexOf(peers,e)*3,0,20);peer.Position=new(20,0,15.4f);
            foreach(var p in new[]{pet}.Concat(peers.Select(e=>e.Tamagochi!)))
            {p.Energy=85;p.Fullness=95;p.Fun=100;p.SocialNeed=85;p.CourtshipReadiness=0;p.BloomRemaining=0;}
            var link=pet.SocialLink("main",peer.Data.Id,true)!;link.Met=link.Introduced=true;link.SetScoreFrom("main",0);link.SetScoreFrom(peer.Data.Id,0);
            var originalIds=pet.GardenEggs.Select(e=>e.Id).ToArray();
            string Experience()=>JsonSerializer.Serialize(new{pet.Statistics,pet.LearnedPreferences,pet.ActivityHabits,pet.History,pet.SocialLinks,pet.FavoriteFruit,pet.FavoriteToy,pet.FavoriteInstrument});
            string experience=Experience();int[] Compare(int energetic)
            {
                int[] counts=new int[3];pet.Personality!.Energetic=energetic;pet.Personality.Chatty=pet.Personality.Solitude=pet.Personality.Carefree=pet.Personality.Curious=pet.Personality.Fickle=0;
                peer.Tamagochi!.Personality!.Solitude=0;
                for(int seed=0;seed<30;seed++)
                {
                    casualSocial.Cancel();companionWalk.Cancel();sharedRest.Cancel();pet.GardenSeconds+=400;
                    friend.Position=new(20,0,14);peer.Position=new(20,0,15.4f);
                    mainActivity=null;MainActivity.Begin(0,pet,ActivityContext,false,false,false,false);MainActivity.Coordinator.Suspend("");
                    peer.PrepareActivityFrame(0);peer.ActivityAdapter.Coordinator.Suspend("");
                    ImportedTamagochi.ClearActionPause(friendArt);ImportedTamagochi.ClearActionPause(peer.Art);
                    pet.SocialSelection=new(new Random(seed+402));peer.Tamagochi.SocialSelection=new(new Random(seed+988));
                    bool started=StartSocialActivity(friend);
                    if(!started)continue; // A real recipient may decline; do not override consent for testing.
                    if(casualSocial.Active)counts[0]++;else if(companionWalk.Active)counts[1]++;else if(sharedRest.Active)counts[2]++;
                }
                casualSocial.Cancel();companionWalk.Cancel();sharedRest.Cancel();return counts;
            }
            var active=Compare(100);var calm=Compare(-100);GD.Print("REAL_SOCIAL_CHOICES: "+JsonSerializer.Serialize(new{active,calm}));
            Check(active[1]>calm[1] && calm[2]>active[2],"real existing social starter chooses more walks for energetic Tamagochi and more rests for calm Tamagochi under matched seeds");
            Check(active.Sum()>0 && calm.Sum()>0 && active[0]+active[2]>0 && calm[0]+calm[1]>0,"opposite profiles keep alternatives and real voluntary social autonomy");
            Check(Experience()==experience,"subtype selection and cancelled starts do not mutate preferences, habits, experience, relationships or sports");
            pet.GardenSeconds+=100;mainActivity=null;MainActivity.Begin(0,pet,ActivityContext,false,false,false,false);MainActivity.Coordinator.Adopt(TamagochiActivity.Wander,"TamagochiWander",ActivityInterruptibility.LongOptional);
            friend.Position=new(30,0,20);friend.Rotation=Vector3.Zero;wanderTarget=friend.Position;wanderTime=5;tamagochiMotion.Reset();following=swimmingTrip=false;
            moriWanderPause.Step(pet,"main",false,pet.GardenSeconds);var at=friend.Position;int stops=moriWanderPause.Stops;
            MoveFriend(.05f);
            Check(moriWanderPause.Stops==stops+1 && FlatDistance(at,friend.Position)<.005f,"ordinary Mori Wander reaches its existing goal and stands without fake walking");
            pet.GardenSeconds+=2;wanderTarget=friend.Position+Vector3.Right*2;wanderTime=5;
            for(int i=0;i<25;i++){pet.GardenSeconds+=.05;MoveFriend(.05f);}
            Check(FlatDistance(at,friend.Position)>.1f,"bounded individual stop expires and normal movement resumes");
            float speedActive=0,speedCalm=0;
            foreach(int energetic in new[]{100,-100})
            {
                pet.Personality!.Energetic=energetic;friend.Position=new(30,0,25);friend.Rotation=new(0,Mathf.Pi/2,0);var motion=new TamagochiMotion();
                for(int i=0;i<25;i++)motion.Step(friend,Vector3.Right*2,pet,false,false,.02f,false,out _);
                if(energetic>0)speedActive=motion.GroundSpeed;else speedCalm=motion.GroundSpeed;
            }
            Check(Math.Abs(speedActive-speedCalm)<.001f && speedActive>0,"actual dry walking speed remains identical for opposite Energetic values");
            File.WriteAllText(Path.Combine(directory,"individuality-check.json"),JsonSerializer.Serialize(new{passed=true,checks,active,calm,speedActive,speedCalm,originalIds}));
            GD.Print("INDIVIDUALITY_SCENE_OK");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("INDIVIDUALITY_SCENE_FAILED: "+e);GetTree().Quit(1);}
    }
}
