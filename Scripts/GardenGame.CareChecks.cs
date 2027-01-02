using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Pet=Mori.TamagochiIntroductions.Candidate;

namespace Mori;

public partial class GardenGame
{
    private bool careCheckRunning;
    private async void RunCareCheck()
    {
        if(careCheckRunning)return;
        careCheckRunning=true;
        SetPhysicsProcess(false);
        try
        {
            const float step=1f/60;
            bool natural=OS.GetCmdlineUserArgs().Contains("--care-autonomy-check");
            double clock=12000;
            int checks=0,childrenBefore=care.ChildRequests;
            Pet adult=null!,child=null!,neighbor=null!,secondChild=null!;
            if(!natural)
            {
                await Fixture();
                Words.Speak("ja");Check(Words.In("Comforting a young Tamagochi")=="幼いタマゴッチをなだめている","Japanese care hint resolves");Words.Speak("en");
                Check(TamagochiCarePolicy.Parent(pet,adult.Id,child.Id) && !TamagochiCarePolicy.Parent(pet,neighbor.Id,child.Id),"Lineage reads ParentIds");
                child.Pet.Mood.React(TamagochiEmotion.Afraid,.92f,50,"care-check-scare",97);
                Check(!BeginCare(adult,child,TamagochiCareKind.Comfort,null,0,1) && SharedSessions.For(child.Id)==null,"An invitation can be declined without claiming a slot");
                await Fixture();
                child.Pet.Mood.React(TamagochiEmotion.Afraid,.92f,50,"care-check-scare",97);
                int done=care.Completed;
                Check(BeginCare(adult,child,TamagochiCareKind.Comfort,null,0,0),"Parent starts comfort");
                Check(SharedSessions.For(adult.Id)==SharedSessions.For(child.Id) &&
                    !BeginCare(neighbor,child,TamagochiCareKind.Comfort,null,0,0),"Two adults cannot claim the same child");
                Check(BeginCare(neighbor,secondChild,TamagochiCareKind.Comfort,null,0,0),"A second pair can reserve separate slots concurrently");
                await Live(8,()=>!care.Uses(adult.Actor) || SharedSessions.For(adult.Id)?.Detail=="Comforting");
                await Live(1.12f,()=>!care.Uses(adult.Actor));
                if(adult.Art is ImportedTamagochi diagnostic && diagnostic.LastReach.TryGetValue("PaddleR",out var touch))
                    GD.Print($"CARE REACH {touch} at {adult.Actor.Position} / {child.Actor.Position}; art={adult.Art.GlobalPosition}");
                await Shot("comfort",(adult.Actor.Position+child.Actor.Position)*.5f,new(2.15f,.74f,.38f));
                await Live(12,()=>SharedSessions.Active.Count==0);
                Check(care.Completed>=done+1 && child.Pet.Mood.Snapshot.EmotionIntensity<.65f,"Comfort completes and reduces the fear reaction");
                GD.Print($"CARE CONTACTS {care.Touches}; {care.ContactDiagnostic}");
                Check(care.Touches>0,"A comforting paw reaches the child with its natural arm length");
                Check(pet.SocialLink(adult.Id,child.Id)!.ScoreFrom(child.Id)>25 && SharedSessions.For(child.Id)==null,"Care strengthens the existing link and releases both slots");
                Save();
                Check(SaveStore.Load(savePath,out _).SocialLink(adult.Id,child.Id)!.ScoreFrom(child.Id)>25,"Trust survives save and load");
                Check(!BeginCare(adult,child,TamagochiCareKind.Comfort,null,0,0),"Cooldown prevents repeated comforting");

                await Fixture();
                child.Pet.Fullness=38;
                var fruit=new FruitTree { IsFeeder=true,SingleUse=true,Position=new(19.2f,0,14) };
                world.AddChild(fruit);
                fruit.Place(new(19.2f,.18f,14));
                await Frames(2);
                int transfers=care.Transfers;
                var fruitKey=GardenActivityClaims.Key(Reservations,travel.AreaId(zone),fruit);
                Check(BeginCare(adult,child,TamagochiCareKind.Food,fruit,0,0),"Adult reserves a real fallen fruit");
                await Live(14,()=>care.Transfers>transfers || !care.Uses(adult.Actor));
                Check(care.Transfers==transfers+1 && IsInstanceValid(fruit),"The original fruit arrives at the child's place: "+care.LastReason);
                await Live(2,()=>fruit.Bites>0);
                await Shot("shared-fruit",child.Actor.Position,new(-1.8f,.8f,2.30f));
                await Live(23,()=>!care.Uses(adult.Actor));
                Check(child.Pet.Fullness>38 && SharedSessions.For(child.Id)==null && Reservations.Find(fruitKey)==null,
                    "The child eats through the existing meal and releases its reservation");

                await Fixture();
                Check(BeginCare(adult,child,TamagochiCareKind.Walk,null,0,0),"Care delegates accompaniment to the normal walk");
                await Live(2,()=>false);
                await Shot("accompaniment",child.Actor.Position,new(-1.8f,.85f,2.4f));
                player.Position=child.Actor.Position+Vector3.Back*.6f;
                Interact();
                Check(!companionWalk.Active && SharedSessions.For(child.Id)==null,"Actual pickup interrupts both participants");

                await Fixture();
                child.Pet.Energy=53;
                Check(BeginCare(adult,child,TamagochiCareKind.Rest,null,0,0),"Care delegates rest to the normal shared rest cycle");
                await Live(5,()=>sharedRest.Phase=="Resting");
                if(sharedRest.Phase=="Resting")await Shot("shared-rest",child.Actor.Position,new(-1.7f,1.0f,2.3f));
                SwitchZone(GardenZone.Lobby);
                Check(!sharedRest.Active && SharedSessions.Active.Count==0,"Changing area cancels the shared rest and its resources");

                await Fixture();
                Check(BeginCare(adult,child,TamagochiCareKind.Play,null,0,0),"An able child can join the existing game");
                await Live(3,()=>false);
                await Shot("tag",child.Actor.Position,new(-2.2f,1.2f,2.7f));
                CancelSharedSessions("Play check complete");
                Check(!tag.Active && SharedSessions.Active.Count==0,"Play cleanup releases the child");

                await Fixture();
                adult.Actor.Position=new(9.4f,0,8.5f);child.Actor.Position=new(9.8f,0,10.3f);
                await Frames(2);
                MeadowWeather.Enter(false,true);MeadowWeather.Turn(MeadowWeather.Phase.Rain,180);MeadowWeather.Advance(14);
                Check(BeginCare(adult,child,TamagochiCareKind.Shelter,null,0,0),"A pair can select two covered and reachable spots");
                int sheltered=care.Completed;
                await Live(26,()=>!care.Uses(adult.Actor));
                Check(care.Completed>sheltered && RainCover.Over(child.Actor.Position+Vector3.Up*.32f),"The child reaches shelter before the session ends: "+care.LastReason);
                await Shot("under-cover",child.Actor.Position,new(-1.7f,.8f,2.65f));

                var villagers=TamagochiVillage.Residents(pet).ToArray();
                villagers[0].Tamagochi=State("Fern",true,280);
                villagers[1].Tamagochi=State("Pip",false,0);
                villagers[1].ParentIds=new[]{villagers[0].Id};
                SwitchZone(GardenZone.Village,restoring:true);
                await Frames(4);
                var village=BallParticipants();
                var guide=village.Single(p=>p.Id==villagers[0].Id);
                var young=village.Single(p=>p.Id==villagers[1].Id);
                guide.Actor.Position=VillagePlan.On(0,1);
                young.Actor.Position=VillagePlan.On(0,2.2f);
                young.Pet.Mood.React(TamagochiEmotion.Afraid,.90f,40,"care-check-village",97);
                await Frames(2);
                int beforeVillage=care.Completed;
                Check(TamagochiCarePolicy.Parent(pet,guide.Id,young.Id) &&
                    BeginCare(guide,young,TamagochiCareKind.Comfort,null,0,0),"Village residents use the same care and lineage");
                await Live(12,()=>!care.Uses(guide.Actor));
                Check(care.Completed>beforeVillage && SharedSessions.For(young.Id)==null,"Care in the village completes and clears its session");
            }
            else
            {
                int completionsBefore=care.Completed,startsBefore=care.Starts;
                foreach(ulong seed in new ulong[]{1450,172,31})
                {
                    await Fixture(seed);
                    if(seed==31)
                        child.Pet.Mood.React(TamagochiEmotion.Afraid,.52f,40,"care-autonomy-initial-mood",97);
                    int starts=care.Starts,done=care.Completed,asked=care.ChildRequests;
                    careProbes=careFree=careOptions=careOffers=socialStartAttempts=0;
                    for(int i=0;i<600*20;i++)
                    {
                        pet.GardenSeconds+=.05;
                        time+=.05f;_PhysicsProcess(.05);
                        if(i is 120 or 1200 or 11999)GD.Print($"CARE TRACE i={i} social={socialStartAttempts} probes={careProbes} free={careFree} options={careOptions} offers={careOffers} last={careAdmission} actions={string.Join(", ",new[]{adult,child,neighbor,secondChild}.Select(p=>$"{p.Id}:{AdapterFor(p.Actor).Coordinator.SelectedActivity}/{AdapterFor(p.Actor).Coordinator.CurrentExecutor} E={p.Pet.Energy:0} S={p.Pet.SocialNeed:0} {p.Actor.Position}"))}");
                        if(i%200==0)await Frames(1);
                    }
                    GD.Print($"CARE AUTONOMY seed={seed} seconds=600 starts={care.Starts-starts} completed={care.Completed-done} childInitiated={care.ChildRequests-asked}");
                    Check(care.Completed-done<=care.Starts-starts,"Autonomy cannot credit a session twice");
                    CancelSharedSessions("Autonomy fixture ended");
                    Check(SharedSessions.Active.Count==0 && !care.Uses(adult.Actor) && !care.Uses(child.Actor),"Normal shutdown leaves no care participant");
                }
                Check(care.Starts>startsBefore && care.Completed>completionsBefore && care.ChildRequests>childrenBefore,
                    "Adults and young pets complete care through live autonomy, without invoking a care action from the fixture");
            }
            if(natural)GD.Print($"CARE CHILD INITIATIVES {care.ChildRequests-childrenBefore}");
            GD.Print($"CARE_{(natural ? "AUTONOMY" : "SCENE")}_OK {checks}");
            GetTree().Quit();

            PetState State(string name,bool grown,int run)=>new()
            {
                Name=name,Stage=grown ? PetState.Adult : PetState.Child,Fullness=86,Energy=89,Joy=69,Fun=57,SocialNeed=86,
                Run=run,Kindness=60,Sociability=88,Personality=new(){Kindness=74,Chatty=67,Curious=60,Solitude=-50}
            };
            async Task Fixture(ulong seed=1450)
            {
                GD.Seed(seed);
                CancelSharedSessions("Care fixture");
                if(heldTamagochi!=null)EmptyHandsOfTamagochi();
                pet=State("Willow",true,300);pet.GardenSeconds=clock+=525;
                pet.GardenEggs.Add(new(){Id="care-child",Hatched=true,ParentIds=new[]{"main","other-parent"},Tamagochi=State("Pip",false,0),X=20,Z=15.25f});
                pet.GardenEggs.Add(new(){Id="care-neighbor",Hatched=true,Tamagochi=State("Fern",true,280),X=22.5f,Z=14.4f});
                pet.GardenEggs.Add(new(){Id="care-second",Hatched=true,Tamagochi=State("Dew",false,180),X=22.5f,Z=15.9f});
                petZone=GardenZone.Garden; mainActivity=null;
                SwitchZone(GardenZone.Garden,restoring:true);
                friendArt.QueueFree();friendArt=BuildLifeArt();friend.Visible=true;
                friend.Position=new(20,0,14);friend.Rotation=new(0,0,0);
                player.Position=new(38,0,26);
                cameraRig.Follow(player.Position,0,true);
                await Frames(4);
                var actors=BallParticipants();
                adult=actors.Single(c=>c.Id=="main");
                child=actors.Single(c=>c.Id=="care-child");
                neighbor=actors.Single(c=>c.Id=="care-neighbor");
                secondChild=actors.Single(c=>c.Id=="care-second");
                foreach(var a in actors)
                {
                    AdapterFor(a.Actor).Begin(0,a.Pet,ActivityContext,false,false,false,false);
                    AdapterFor(a.Actor).Coordinator.Suspend("");
                    ImportedTamagochi.ClearActionPause(a.Art);
                    foreach(var b in actors.Where(b=>a.Id!=b.Id))
                    {
                        var link=pet.SocialLink(a.Id,b.Id,true)!;link.Met=link.Introduced=true;link.SetScoreFrom(a.Id,25);
                    }
                }
                care.Clock(pet.GardenSeconds);
            }
            async Task Frames(int count)
            {
                for(int i=0;i<count;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            async Task Live(float seconds,Func<bool> done)
            {
                for(int i=0;i<seconds*60 && !done();i++)
                {
                    pet.GardenSeconds+=step;
                    _PhysicsProcess(step);
                    if(i%40==0)await Frames(1);
                }
            }
            void Check(bool ok,string message)
            {
                if(!ok)throw new InvalidOperationException(message);
                GD.Print("CARE: "+message);checks++;
            }
            async Task Shot(string name,Vector3 at,Vector3 eye)
            {
                if(DisplayServer.GetName()=="headless")return;
                fpsLabel.Hide();
                gardenSky.Advance(85,true);
                camera.LookAtFromPosition(at+eye,at+Vector3.Up*.4f);camera.Fov=32;
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                var path=Path.Combine(Path.GetDirectoryName(savePath)!,"care-views");
                Directory.CreateDirectory(path);
                using var image=GetViewport().GetTexture().GetImage();
                if(image.SavePng(Path.Combine(path,name+".png"))!=Error.Ok)throw new IOException(name);
            }
        }
        catch(Exception error){GD.PushError("CARE_FAILED: "+error);GetTree().Quit(1);}
    }
}
