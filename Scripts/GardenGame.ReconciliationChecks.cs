using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --reconciliation-check: making up in the real garden on an isolated save (MORI_RECONCILIATION_INPUT).
// --reconciliation-review (graphical) writes the gesture pictures and the frames of the short film.
public partial class GardenGame
{
    private bool reconciliationCheckStarted;
    private void RunReconciliationCheck(){if(reconciliationCheckStarted)return;reconciliationCheckStarted=true;CheckReconciliationScene();}
    private async void CheckReconciliationScene()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            string input=OS.GetEnvironment("MORI_RECONCILIATION_INPUT");if(!File.Exists(input))throw new Exception("Explicit safe MORI_RECONCILIATION_INPUT required");
            bool review=OS.GetCmdlineUserArgs().Contains("--reconciliation-review") && DisplayServer.GetName()!="headless";
            GetWindow().Title="MoriGarden — Isolated reconciliation check";
            TamagochiIntroductions.Candidate[] actors=Array.Empty<TamagochiIntroductions.Candidate>();double clock=90000;int checks=0,quarrel=0;const float dt=1f/60;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("RECONCILIATION: "+description);}
            void Character(int i,int kindness,int carefree,int energetic,int aggressive)
            {var p=actors[i].Pet;p.Personality=new(){Kindness=kindness,Carefree=carefree,Energetic=energetic};p.Aggressiveness=aggressive;}
            async Task Fixture(float gap=3,int score=30)
            {
                CancelSharedSessions("Fixture");conflicts.Cancel();ResetConflictSenses();if(carrying)Interact();
                pet=SaveStore.Load(input,out _);clock+=9000;if(review)clock+=(770-GardenDayCycle.GetCyclePosition(clock))%GardenDayCycle.Period;pet.GardenSeconds=clock;
                foreach(var p in new[]{pet}.Concat(pet.GardenEggs.Where(e=>e.Tamagochi!=null).Select(e=>e.Tamagochi!)))
                {
                    p.Fullness=p.Energy=85;p.Fun=95;p.Joy=60;p.Run=1400;p.SocialNeed=50;p.CourtshipReadiness=0;p.BloomRemaining=0;
                    p.Aggressiveness=0;p.Personality=new();p.History.Events.Clear();
                }
                foreach(var l in pet.SocialLinks)l.Grievance=null;
                mainActivity=null;carrying=false;callTime=0;sleeping=false;petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
                friend.Visible=true;friend.Position=new(20,0,14);tamagochiMotion.Reset();player.Position=new(40,0,30);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                actors=BallParticipants().OrderBy(c=>c.Id=="main" ? "" : c.Id,StringComparer.Ordinal).ToArray();
                for(int i=1;i<actors.Length;i++)actors[i].Actor.Position=i==1 ? new(20+gap,0,14) : new(34+i*4,0,20);
                actors[0].Actor.Rotation=new(0,Mathf.Pi/2,0);actors[1].Actor.Rotation=new(0,-Mathf.Pi/2,0);
                foreach(var c in actors){AdapterFor(c.Actor).Begin(0,c.Pet,ActivityContext,false,false,false,false);AdapterFor(c.Actor).Coordinator.Suspend("");ImportedTamagochi.ClearActionPause(c.Art);}
                for(int i=0;i<actors.Length;i++)for(int j=i+1;j<actors.Length;j++)
                {var l=pet.SocialLink(actors[i].Id,actors[j].Id,true)!;l.Met=l.Introduced=true;l.SetScoreFrom(actors[i].Id,score);l.SetScoreFrom(actors[j].Id,score);}
                GD.Seed(1902);conflictRandom=new(1902);grievancesAdopted=true;
                camera.GlobalPosition=new(21.5f,.95f,17.1f);camera.LookAt(new Vector3(21.5f,.22f,14));
            }
            TamagochiRelationship Link(int a=0,int b=1)=>pet.SocialLink(actors[a].Id,actors[b].Id,false)!;
            int Score(int from,int to)=>Link(from,to).ScoreFrom(actors[from].Id);
            void Later(double seconds)
            {pet.GardenSeconds+=seconds;foreach(var c in actors){c.Pet.History.Advance((float)seconds);for(int i=0;i<150;i++)c.Pet.Mood.Advance(.2f,false);}}
            // What G.8 leaves behind, without playing the quarrel itself again.
            void Quarrel(TamagochiConflictCause cause=TamagochiConflictCause.TakingItem,TamagochiConflictReply reply=TamagochiConflictReply.Retort)
            {
                TamagochiSocial.Quarrelled(pet,actors[0].Id,actors[0].Pet,actors[1].Id,actors[1].Pet,cause,reply,"garden","check-quarrel-"+quarrel++);
                socialReactions.Policy.KeepApart(pet.GardenSeconds,actors[0].Id,actors[1].Id,TamagochiConflictPolicy.MutualCoolness);
            }
            // Only the social part of the frame: the pair does what its plan says and nothing else moves it.
            void Step()
            {
                pet.GardenSeconds+=dt;foreach(var c in actors){c.Pet.Mood.Advance(dt,false);c.Pet.History.Advance(dt);}
                conflicts.Advance(dt,pet,ConflictReady);SharedSessions.Tick();
            }
            async Task Until(Func<bool> done,float seconds=30,Action? each=null)
            {for(int f=0;f<seconds*60 && !done();f++){Step();each?.Invoke();if(f%6==0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}}
            TamagochiReconciliationDiagnostic View(int i)=>conflicts.Reconciliation(pet,actors[i].Id,actors[i].Pet);
            bool Good(int who,int peer)=>actors[who].Pet.History.Events.Any(e=>e.Kind==TamagochiMemoryKind.Pleasant && e.Source==TamagochiReconciliationPolicy.Source && e.Participants.Contains(actors[peer].Id));
            bool Bad(int who,int peer)=>actors[who].Pet.History.Events.Any(e=>TamagochiMemory.IsQuarrel(e) && e.Participants.Contains(actors[peer].Id));
            bool Free(int i)=>IndividualActionFor(actors[i].Actor)!.Lifecycle.Current==null && !conflicts.Involves(actors[i].Actor);
            TamagochiExpression? Face(int i)=>(actors[i].Art as ImportedTamagochi)?.Expression;
            int frameNumber=0;
            async Task Frame(string? name=null)
            {
                foreach(var layer in FindChildren("*","CanvasLayer",true,false).OfType<CanvasLayer>())layer.Visible=false;
                HideNameTags();
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image=GetViewport().GetTexture().GetImage();
                if(name==null)image.SaveJpg(Path.Combine(directory,$"film-{frameNumber++:D4}.jpg"),.93f);else image.SavePng(Path.Combine(directory,name+".png"));
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            if(review)
            {
                foreach(TamagochiConflictGesture gesture in Enum.GetValues<TamagochiConflictGesture>().Where(g=>g>TamagochiConflictGesture.Leave))
                {
                    await Fixture(.62f);camera.GlobalPosition=new(20.31f,.36f,13.02f);camera.LookAt(new Vector3(20.31f,.27f,14));
                    actors[0].Actor.Rotation=new(0,Mathf.Pi-.55f,0);actors[1].Actor.Rotation=new(0,Mathf.Pi+.55f,0);
                    foreach(var c in actors)ImportedTamagochi.ApplyDevelopment(c.Art,c.Pet);
                    for(int f=0;f<46;f++)
                    {
                        for(int i=0;i<2;i++)ImportedTamagochi.ConflictPose(actors[i].Art,this,gesture,f/60f+i*.35f,2,.3f);
                        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                    }
                    await Frame("gesture-"+gesture);
                    foreach(var c in actors.Take(2))ImportedTamagochi.EndConflictPose(c.Art,this);
                }
                foreach(var (answer,seed) in new[]{(TamagochiReconciliationReply.Accept,4),(TamagochiReconciliationReply.Flustered,8),(TamagochiReconciliationReply.Refuse,2)})
                {
                    await Fixture(2.1f);Character(0,40,20,answer==TamagochiReconciliationReply.Accept ? 40 : -85,answer==TamagochiReconciliationReply.Accept ? 0 : -60);
                    if(answer==TamagochiReconciliationReply.Flustered)Character(1,30,0,-90,-60);if(answer==TamagochiReconciliationReply.Refuse)Character(1,-80,-60,20,70);
                    foreach(var c in actors)ImportedTamagochi.ApplyDevelopment(c.Art,c.Pet);
                    Quarrel();Later(900);conflictRandom=new(seed);BeginReconciliation(actors[0],actors[1],answer);bool met=false;
                    for(int f=0;f<1500 && conflicts.Moving;f++)
                    {
                        Step();
                        var mid=(actors[0].Actor.Position+actors[1].Actor.Position)*.5f;float wide=Mathf.Max(1,actors[0].Actor.Position.DistanceTo(actors[1].Actor.Position)*.8f);
                        camera.GlobalPosition=mid+new Vector3(.10f,.30f,-.92f)*wide;camera.LookAt(mid+Vector3.Up*.27f);
                        if(!met && conflicts.Active){met=true;GD.Print($"FILM {answer} meets at {frameNumber}, gap {actors[0].Actor.Position.DistanceTo(actors[1].Actor.Position):0.00}");}
                        if(f%3==0)await Frame();else await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                    }
                }
                GD.Print("RECONCILIATION_REVIEW_OK "+directory);GetTree().Quit();return;
            }

            // ---- 1. Accepted: one plan, one action from the first step to the farewell. ----
            await Fixture();Quarrel();int after0=Score(0,1),after1=Score(1,0);
            Check(after0<30 && after1<30 && Link().Grievance is {Times:1} && View(0).Open.Single() is {Partner:var foe,CoolOffSeconds:>0} && foe==actors[1].Id,"After a quarrel the conflict stays open");
            Check(TamagochiReconciliationPolicy.Desire(pet,actors[0].Id,actors[0].Pet,actors[1].Id)==0 && TamagochiReconciliationPolicy.Desire(pet,actors[1].Id,actors[1].Pet,actors[0].Id)==0,"Nobody makes up at once");
            Later(900);float avoid=TamagochiSocialReactions.AvoidanceProbability(pet,actors[0].Id,actors[0].Pet,actors[1].Id),joy0=actors[0].Pet.Joy,joy1=actors[1].Pet.Joy;
            Check(BeginReconciliation(actors[0],actors[1],TamagochiReconciliationReply.Accept) && conflicts.Uses(actors[0].Actor) && !conflicts.Uses(actors[1].Actor),"One of the two sets out, the other goes on with its life");
            var walk=IndividualActionFor(actors[0].Actor)!.Lifecycle.Current!;
            await Until(()=>conflicts.Active);
            var session=SharedSessions.Active.SingleOrDefault(s=>s.Type=="MakingUp");
            if(session?.Members.Any(m=>m.Action==walk)!=true)GD.Print($"RECONCILIATION_STATE {View(0)} moving={conflicts.Moving} active={conflicts.Active} refusal={SharedSessions.LastRefusal} walk={walk.Outcome} {walk.EndReason} members={session?.Members.Count}");
            Check(session!=null && session.Members.Count==2 && session.Members.Any(m=>m.Action==walk) && walk.Outcome==null,"With consent the way over becomes the shared action itself");
            Check(actors[0].Actor.Position.DistanceTo(actors[1].Actor.Position)<.9f && socialReactions.Policy.LastReception?.Reason.StartsWith("Making up")==true,"It came close and asked once");
            var shown=new HashSet<string>();bool happy0=false,happy1=false;int sessions=0;
            await Until(()=>!conflicts.Active,30,()=>{shown.Add(View(0).Reaction);shown.Add(View(1).Reaction);happy0|=Face(0) is TamagochiExpression.Happy or TamagochiExpression.Delighted;happy1|=Face(1) is TamagochiExpression.Happy or TamagochiExpression.Delighted;sessions=Math.Max(sessions,SharedSessions.Active.Count);});
            Check(session!.CompletedTogether && sessions==1 && walk.Outcome==TamagochiActionOutcome.Success && shown.Contains("Offer") && shown.Contains("Welcome"),"The whole meeting is that one action and both finish it");
            Check(happy0 && happy1,"Both faces are glad");
            Check(Score(0,1)>after0 && Score(1,0)>after1 && Score(0,1)<=30 && Score(1,0)<=30 && Score(0,2)==30,"A part of the lost friendship is back, never more, and only for this pair");
            Check(actors[0].Pet.Joy>joy0 && actors[1].Pet.Joy>joy1 && Good(0,1) && Good(1,0) && !Good(2,0),"Both feel better and keep a good memory");
            Check(Bad(0,1) && Bad(1,0) && Link().Grievance==null,"The quarrel itself stays in the history, the conflict is closed");
            Check(TamagochiSocialReactions.AvoidanceProbability(pet,actors[0].Id,actors[0].Pet,actors[1].Id)<avoid && InvitationAvailable(actors[0],actors[1]),"They avoid each other less and may invite each other again");
            Check(Free(0) && Free(1) && Reservations.ActiveFor(actors[0].Id)==0 && Reservations.ActiveFor(actors[1].Id)==0,"Actions and reservations are released");
            Check(View(0) is {Active:false,Result:"Made up",Role:"Initiator",Reply:"Accept",RelationshipChange:>0} && View(1) is {Role:"Asked",Open.Count:0},"The editor sees the attempt, its result and the change");
            Later(30);for(int i=0;i<40;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            Check(actors.Take(2).All(c=>c.Pet.Mood.Snapshot.DominantEmotion!=TamagochiEmotion.Happy || c.Pet.Mood.Snapshot.EmotionIntensity<.3f),"The joy passes into the usual mood");
            Check(!BeginReconciliation(actors[1],actors[0]),"A closed conflict cannot be made up again");

            // ---- 2. The way over follows the character. ----
            async Task<(float Seconds,int Stops)> Way(int kindness,int carefree,int energetic,int aggressive)
            {
                await Fixture(3.4f);Character(0,kindness,carefree,energetic,aggressive);Quarrel();Later(900);conflictRandom=new(3);
                BeginReconciliation(actors[0],actors[1],TamagochiReconciliationReply.Accept);int stops=0,frames=0;string last="";
                await Until(()=>conflicts.Active || !conflicts.Moving,45,()=>{frames++;string now=View(0).Reaction;if(now=="Hesitates" && last!=now)stops++;last=now;});
                if(!conflicts.Active)throw new Exception("The Pet did not arrive: "+View(0).Result);
                return (frames/60f,stops);
            }
            var shy=await Way(20,0,-90,-60);var bold=await Way(0,0,80,40);
            Check(shy.Stops>0 && bold.Stops==0 && shy.Seconds>bold.Seconds*1.4f,$"A timid Pet comes slowly and stops ({shy.Seconds:0.0} s, {shy.Stops} stops), a bold one walks straight over ({bold.Seconds:0.0} s)");

            // The mouth a Pet was born with stays under happy eyes, through the whole meeting.
            await Fixture();Quarrel();Later(900);
            var born=actors.Take(2).Select(c=>((ImportedTamagochi)c.Art).Mouth).ToArray();
            foreach(var c in actors.Take(2))ImportedTamagochi.SetBornMouth(c.Art,TamagochiMouth.Up);
            BeginReconciliation(actors[0],actors[1],TamagochiReconciliationReply.Accept);int happy=0,lostMouth=0;
            await Until(()=>!conflicts.Moving,40,()=>{foreach(var c in actors.Take(2))if(((ImportedTamagochi)c.Art).EyesSmile){happy++;if(!((ImportedTamagochi)c.Art).MouthShown)lostMouth++;}});
            for(int i=0;i<2;i++)ImportedTamagochi.SetBornMouth(actors[i].Art,born[i]);
            Check(happy>30 && lostMouth==0,$"Happy eyes keep the mouth of birth ({happy} happy looks, {lostMouth} without it)");

            // ---- 3. Flustered, refused, ignored. ----
            await Fixture();Character(1,20,0,-90,-60);Quarrel();Later(900);int gain=Score(0,1);
            BeginReconciliation(actors[0],actors[1],TamagochiReconciliationReply.Flustered);bool hides=false;
            await Until(()=>!conflicts.Moving,40,()=>hides|=View(1).Reaction=="Shy");
            Check(hides && Score(0,1)>gain && Link().Grievance==null,"A flustered Pet does not know where to look, but accepts");

            await Fixture();Character(1,-80,-70,20,70);Quarrel();Later(1400);int kept0=Score(0,1),kept1=Score(1,0);
            BeginReconciliation(actors[0],actors[1],TamagochiReconciliationReply.Refuse);var stood=actors[1].Actor.Position;bool turned=false,sad=false;int shared=0;
            await Until(()=>!conflicts.Moving,40,()=>{shared=Math.Max(shared,SharedSessions.Active.Count);sad|=Face(0)==TamagochiExpression.Sad;
                if(View(1).Reaction=="TurnedAway"){var to=actors[0].Actor.Position-actors[1].Actor.Position;to.Y=0;turned|=to.Normalized().Dot(actors[1].Actor.Basis.Z)<-.3f;}});
            Check(turned && shared==0 && actors[1].Actor.Position.DistanceTo(stood)>.7f,"A refusing Pet turns its back and walks away; nothing is shared");
            Check(sad && Free(0) && Free(1) && Score(0,1)==kept0 && Score(1,0)==kept1 && !Good(0,1),"The other is sad for a moment, free again, and nothing is lost or won");
            Check(Link().Grievance is {Attempts:1} g1 && g1.RetryAt>pet.GardenSeconds+60 && View(0).Open.Single().RetrySeconds>60 && View(0).Result=="Refused","The next attempt has to wait");
            for(int i=0;i<30;i++){pet.GardenSeconds+=1;AdvanceReconciliation(1);}
            Check(!conflicts.Moving,"It does not try again at once");
            Later(Link().Grievance!.RetryAt-pet.GardenSeconds+1);
            Check(TamagochiReconciliationPolicy.Desire(pet,actors[0].Id,actors[0].Pet,actors[1].Id)>0 && BeginReconciliation(actors[0],actors[1],TamagochiReconciliationReply.Accept),"Later it may try again");
            await Until(()=>!conflicts.Moving,40);Check(Link().Grievance==null,"And may succeed then");

            await Fixture();Quarrel();Later(900);BeginReconciliation(actors[0],actors[1],TamagochiReconciliationReply.Ignore);stood=actors[1].Actor.Position;bool held=false;
            await Until(()=>!conflicts.Moving,40,()=>held|=conflicts.Uses(actors[1].Actor));
            Check(!held && actors[1].Actor.Position.DistanceTo(stood)<.05f && View(0).Result=="Ignored" && Link().Grievance is {Attempts:1},"A Pet that pays no attention is never held or moved");

            // ---- 4. It happens by itself, from either side, in the ordinary frame. ----
            foreach(int who in new[]{0,1})
            {
                bool came=false;
                for(int attempt=0;attempt<4 && !came;attempt++)
                {
                    await Fixture(2.2f);Quarrel();Later(1500);actors[1-who].Pet.Mood.React(TamagochiEmotion.Frustrated,.6f,120,"check",60);Character(who,70,60,0,0);Character(1-who,-60,-60,0,60);
                    conflictRandom=new SureRandom();int walks=conflicts.PeaceWalks;
                    // The first look happens before anybody has chosen where to go next.
                    pet.GardenSeconds+=1;AdvanceReconciliation(1);
                    for(int f=0;f<30*12 && conflicts.PeaceWalks==walks;f++){pet.GardenSeconds+=1f/30;_PhysicsProcess(1f/30);if(f%30==0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
                    came=conflicts.PeaceWalks>walks && View(who).Role=="Initiator";
                }
                Check(came,who==0 ? "The offended Pet can come by itself" : "The offender can come by itself");
            }
            // ---- 5. Not after every quarrel, and by character: real draws in the real scene. ----
            (int Made,double After) Course(int kindness,int carefree,int aggressive,int score)
            {
                int made=0;double sum=0;var random=new Random(9);
                Character(0,kindness,carefree,0,aggressive);Character(1,kindness,carefree,0,aggressive);
                for(int n=0;n<60;n++)
                {
                    Link().Grievance=null;Link().SetScoreFrom(actors[0].Id,score);Link().SetScoreFrom(actors[1].Id,score);foreach(var c in actors.Take(2)){c.Pet.History.Events.Clear();c.Pet.Joy=60;}
                    pet.GardenSeconds+=10;Quarrel();double t=0;
                    // One look every forty seconds when they happen to be near each other, about a third of the time.
                    for(;t<TamagochiReconciliationPolicy.MutualFade && Link().Grievance!=null;t+=40)
                    {
                        pet.GardenSeconds+=40;foreach(var c in actors.Take(2)){c.Pet.History.Advance(40);for(int i=0;i<4;i++)c.Pet.Mood.Advance(10,false);}
                        if(random.NextDouble()>.33)continue;
                        foreach(var (a,b) in new[]{(0,1),(1,0)})
                            if(random.NextDouble()<TamagochiReconciliationPolicy.Desire(pet,actors[a].Id,actors[a].Pet,actors[b].Id))
                            {
                                var reply=TamagochiReconciliationPolicy.Reply(pet,actors[b].Id,actors[b].Pet,actors[a].Id,random);
                                if(reply is TamagochiReconciliationReply.Accept or TamagochiReconciliationReply.Flustered){TamagochiSocial.MadeUp(pet,actors[a].Id,actors[a].Pet,actors[b].Id,actors[b].Pet,reply,"garden","check-peace-"+quarrel++);made++;sum+=t;}
                                else TamagochiSocial.PeaceDeclined(pet,actors[a].Id,actors[a].Pet,actors[b].Id,actors[b].Pet,reply);
                                break;
                            }
                    }
                }
                return (made,made==0 ? double.PositiveInfinity : sum/made);
            }
            await Fixture();var gentle=Course(70,80,-20,30);var plain=Course(0,0,0,0);var touchy=Course(-80,-70,70,-10);var friends=Course(0,0,0,70);
            GD.Print($"RECONCILIATION_CHARACTERS gentle={gentle} ordinary={plain} touchy={touchy} friends={friends}");
            Check(touchy.Made>0 && touchy.Made<plain.Made*.7 && plain.Made<=60 && touchy.After>gentle.After*1.5,"Touchy Pets make up later and less often");
            Check(friends.After<plain.After && friends.Made>=plain.Made,"Friends make up sooner");

            // ---- 6. Repeated conflicts. ----
            await Fixture();int start=Score(0,1);Quarrel();Later(700);Quarrel();
            Check(Link().Grievance is {Times:2} twice && twice.Lost(Link(),actors[0].Id)==start-Score(0,1),"A second conflict adds to the first one");
            Later(1800);int low=Score(0,1);BeginReconciliation(actors[0],actors[1],TamagochiReconciliationReply.Accept);await Until(()=>!conflicts.Moving,40);
            Check(Score(0,1)>low && Score(0,1)<start,"Repeated conflicts heal only in part");
            int best=Score(0,1);
            for(int i=0;i<4;i++){Quarrel();Later(1800);BeginReconciliation(actors[i%2],actors[1-i%2],TamagochiReconciliationReply.Accept);await Until(()=>!conflicts.Moving,40);if(Score(0,1)>best)throw new Exception("Friendship was farmed");best=Score(0,1);}
            Check(best<start,$"Quarrelling and making up again and again wins nothing ({start} → {best})");

            // ---- 7. Interruptions. ----
            await Fixture();Quarrel();Later(900);int still=Score(0,1);BeginReconciliation(actors[0],actors[1],TamagochiReconciliationReply.Accept);for(int f=0;f<30;f++)Step();
            player.Position=friend.Position+Vector3.Back*.6f;Interact();
            Check(carrying && !conflicts.Moving && Score(0,1)==still && Link().Grievance is {Attempts:0} g2 && g2.RetryAt>pet.GardenSeconds,"Picked up on the way: nothing is counted, it waits a little");
            await Fixture();Quarrel();Later(900);still=Score(0,1);BeginReconciliation(actors[1],actors[0],TamagochiReconciliationReply.Accept);await Until(()=>conflicts.Active);for(int f=0;f<40;f++)Step();
            Check(conflicts.Active,"The meeting has begun");player.Position=friend.Position+Vector3.Back*.6f;Interact();
            Check(carrying && !conflicts.Moving && SharedSessions.Active.Count==0 && Score(0,1)==still && Link().Grievance!=null && !Good(0,1) && Free(1),"Picked up in the middle: both are free and nothing is half done");
            await Fixture();Quarrel();Later(900);still=Score(0,1);BeginReconciliation(actors[1],actors[0],TamagochiReconciliationReply.Accept);await Until(()=>Link().Grievance==null,40);
            player.Position=friend.Position+Vector3.Back*.6f;Interact();
            Check(carrying && !conflicts.Moving && Score(0,1)>still && Good(0,1),"Picked up while saying goodbye: they have made up all the same");
            await Fixture();Quarrel();Later(900);BeginReconciliation(actors[0],actors[1],TamagochiReconciliationReply.Accept);for(int f=0;f<20;f++)Step();
            actors[1].Pet.Fullness=1;actors[1].Actor.Position=new(34,0,20);await Until(()=>!conflicts.Moving,50);
            Check(View(0).Result.StartsWith("Broken off") && Free(0) && Link().Grievance is {Attempts:0},"The other one went away: the Pet gives it up and is free");
            await Fixture();Quarrel();Later(900);BeginReconciliation(actors[0],actors[1],TamagochiReconciliationReply.Accept);for(int f=0;f<20;f++)Step();
            RebindGardenExecutors(actors[0].Id,actors[0].Pet);for(int f=0;f<20;f++)Step();Check(conflicts.Moving,"The editor may rebind a Pet on its way");
            SwitchZone(GardenZone.CoastalCove,restoring:true);Check(!conflicts.Moving && Link().Grievance!=null,"Leaving the garden ends the attempt, not the conflict");

            // ---- 8. Saves. ----
            await Fixture();Quarrel();Later(200);TamagochiSocial.PeaceDeclined(pet,actors[0].Id,actors[0].Pet,actors[1].Id,actors[1].Pet,TamagochiReconciliationReply.Refuse);
            string file=Path.Combine(directory,"reconciliation-save.json");SaveStore.Save(file,pet);var loaded=SaveStore.Load(file,out _);
            var there=loaded.SocialLink(actors[0].Id,actors[1].Id,false)!.Grievance;var here=Link().Grievance!;
            Check(there!=null && there.Attempts==1 && Math.Abs(there.RetryAt-here.RetryAt)<.01 && there.LostFirst==here.LostFirst && there.LostSecond==here.LostSecond,"Saving keeps the open conflict and its waiting time");
            Later(1800);BeginReconciliation(actors[0],actors[1],TamagochiReconciliationReply.Accept);await Until(()=>!conflicts.Moving,40);
            SaveStore.Save(file,pet);loaded=SaveStore.Load(file,out _);
            Check(loaded.SocialLink(actors[0].Id,actors[1].Id,false)!.Grievance==null && loaded.History.Events.Any(e=>TamagochiMemory.IsQuarrel(e) && e.Eased>0) && loaded.History.Events.Any(e=>e.Source==TamagochiReconciliationPolicy.Source),"Saving keeps the whole story: the quarrel, eased, and the reconciliation");
            await Fixture();Quarrel();Link().Grievance=null;Later(300);grievancesAdopted=false;AdvanceReconciliation(2);
            Check(Link().Grievance is {Times:1,Mutual:true},"A G.8 save with a recent quarrel can be made up as well");

            // ---- 9. Afterwards: together, or each its own way. ----
            bool wentOn=false;
            for(int seed=1;seed<14 && !wentOn;seed++)
            {
                await Fixture(1.4f,70);foreach(var c in actors.Take(2)){c.Pet.SocialNeed=95;c.Pet.Energy=95;Character(Array.IndexOf(actors,c),60,40,30,0);}
                Quarrel(TamagochiConflictCause.Bump);Later(900);conflictRandom=new(seed);int before=PeaceOccasions.GetValueOrDefault("Went on together");
                BeginReconciliation(actors[0],actors[1],TamagochiReconciliationReply.Accept);await Until(()=>!conflicts.Moving,40);
                if(togetherA==null)continue;
                for(int f=0;f<60 && togetherA!=null;f++){pet.GardenSeconds+=dt;foreach(var c in actors.Take(2))AdapterFor(c.Actor).Coordinator.Suspend("");ContinueTogether();}
                wentOn=PeaceOccasions.GetValueOrDefault("Went on together")>before && SharedSessions.Active.Any(s=>s.Type!="MakingUp" && s.Members.Count==2);
                if(wentOn)GD.Print("RECONCILIATION_TOGETHER "+SharedSessions.Active[0].Type);
            }
            Check(wentOn,"After making up they can go on with an ordinary social activity");

            // ---- 10. Ordinary life goes on. ----
            await Fixture(1.5f,10);Quarrel();Later(500);int met2=conflicts.PeaceMeetings;
            for(int f=0;f<90*30;f++){pet.GardenSeconds+=1f/30;foreach(var c in actors)c.Pet.History.Advance(1f/30);_PhysicsProcess(1f/30);if(f%300==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            Check(conflicts.PeaceMeetings-met2<=1,$"Ninety seconds hold at most one attempt ({conflicts.PeaceMeetings-met2})");
            Check(actors.All(c=>AdapterFor(c.Actor).Coordinator.Selections>0),"Every Pet returned to choosing its own activities");
            GD.Print($"RECONCILIATION_OK {checks}");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("RECONCILIATION_FAILED: "+e);GetTree().Quit(1);}
    }
}
