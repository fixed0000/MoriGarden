using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --social-conflict-check: conflicts in the real garden on an isolated save (MORI_CONFLICT_INPUT).
// --conflict-review (graphical) also writes the gesture pictures and the frames of the short film.
public partial class GardenGame
{
    private bool conflictCheckStarted;
    private void RunConflictCheck(){if(conflictCheckStarted)return;conflictCheckStarted=true;CheckConflictScene();}
    // Every draw says yes: shows that an occasion is noticed at all. Characters are judged with real draws.
    private sealed class SureRandom : Random { public override double NextDouble()=>0;public override int Next(int max)=>0; }
    private async void CheckConflictScene()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            string input=OS.GetEnvironment("MORI_CONFLICT_INPUT");if(!File.Exists(input))throw new Exception("Explicit safe MORI_CONFLICT_INPUT required");
            bool review=OS.GetCmdlineUserArgs().Contains("--conflict-review") && DisplayServer.GetName()!="headless";
            GetWindow().Title="MoriGarden — Isolated conflict check";
            TamagochiIntroductions.Candidate[] actors=Array.Empty<TamagochiIntroductions.Candidate>();double clock=80000;int checks=0;const float dt=1f/60;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("CONFLICT: "+description);}
            void Character(int i,int kindness,int carefree,int energetic,int aggressive)
            {var p=actors[i].Pet;p.Personality=new(){Kindness=kindness,Carefree=carefree,Energetic=energetic};p.Aggressiveness=aggressive;}
            async Task Fixture(float gap=.9f,int score=20,int residents=0)
            {
                CancelSharedSessions("Fixture");conflicts.Cancel();ResetConflictSenses();if(carrying)Interact();
                foreach(var toy in world.GetChildren().OfType<ToyCar>().ToArray())if(toy.HasMeta("conflict-check")){toy.QueueFree();}
                pet=SaveStore.Load(input,out _);clock+=2000;if(review)clock+=(770-GardenDayCycle.GetCyclePosition(clock))%GardenDayCycle.Period;pet.GardenSeconds=clock;
                foreach(var p in new[]{pet}.Concat(pet.GardenEggs.Where(e=>e.Tamagochi!=null).Select(e=>e.Tamagochi!)))
                {
                    p.Fullness=p.Energy=85;p.Fun=95;p.Joy=60;p.Run=1400;p.SocialNeed=50;p.CourtshipReadiness=0;p.BloomRemaining=0;
                    p.Aggressiveness=0;p.Personality=new();p.History.Events.Clear();
                }
                for(int k=0;pet.GardenEggs.Count(e=>e.Tamagochi!=null)<residents;k++)
                {
                    var copy=System.Text.Json.JsonSerializer.Deserialize<GardenEggState>(System.Text.Json.JsonSerializer.Serialize(pet.GardenEggs.Where(e=>e.Tamagochi!=null).ElementAt(k)))!;
                    copy.Id="life-"+k;copy.Tamagochi!.Name="Life "+k;pet.GardenEggs.Add(copy);
                }
                mainActivity=null;carrying=false;callTime=0;sleeping=false;petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
                friend.Visible=true;friend.Position=new(20,0,14);tamagochiMotion.Reset();player.Position=new(40,0,30);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                actors=BallParticipants().OrderBy(c=>c.Id=="main" ? "" : c.Id,StringComparer.Ordinal).ToArray();
                for(int i=1;i<actors.Length;i++)actors[i].Actor.Position=i==1 ? new(20+gap,0,14) : new(34+i*4,0,20);
                actors[0].Actor.Rotation=new(0,Mathf.Pi/2,0);actors[1].Actor.Rotation=new(0,-Mathf.Pi/2,0);
                foreach(var c in actors){AdapterFor(c.Actor).Begin(0,c.Pet,ActivityContext,false,false,false,false);AdapterFor(c.Actor).Coordinator.Suspend("");ImportedTamagochi.ClearActionPause(c.Art);}
                for(int i=0;i<actors.Length;i++)for(int j=i+1;j<actors.Length;j++)
                {var l=pet.SocialLink(actors[i].Id,actors[j].Id,true)!;l.Met=l.Introduced=true;l.SetScoreFrom(actors[i].Id,score);l.SetScoreFrom(actors[j].Id,score);}
                GD.Seed(1902);conflictRandom=new(1902);
                camera.GlobalPosition=new(20.45f,.95f,16.1f);camera.LookAt(new Vector3(20.45f,.22f,14));
            }
            ToyCar Rattle(Vector3 at){var toy=new ToyCar{IsRattle=true};world.AddChild(toy);toy.SetMeta("conflict-check",true);toy.Position=at;return toy;}
            // Only the social part of the frame: the pair does what its plan says and nothing else moves it.
            void Step()
            {
                pet.GardenSeconds+=dt;foreach(var c in actors){c.Pet.Mood.Advance(dt,false);c.Pet.History.Advance(dt);}
                conflicts.Advance(dt,pet,ConflictReady,(a,b,plan)=>socialReactions.Policy.KeepApart(pet.GardenSeconds,a.Id,b.Id,plan.Mutual ? TamagochiConflictPolicy.MutualCoolness : TamagochiConflictPolicy.SpatCoolness));
                SharedSessions.Tick();
            }
            void Live(float seconds){for(int f=0;f<seconds*30 && !conflicts.Active;f++){pet.GardenSeconds+=1f/30;_PhysicsProcess(1f/30);}}
            TamagochiConflictPlan Make(TamagochiConflictCause cause,TamagochiConflictReply reply,int seed=7)=>TamagochiConflictPolicy.Plan(cause,reply,actors[0].Pet,actors[1].Pet,new Random(seed));
            int Score(int from,int to)=>pet.SocialLink(actors[from].Id,actors[to].Id,false)!.ScoreFrom(actors[from].Id);
            bool Remembers(int who,int peer,string source)=>actors[who].Pet.History.Events.Any(e=>e.Source==source && e.Kind==TamagochiMemoryKind.Unpleasant && e.Participants.Contains(actors[peer].Id));
            int frameNumber=0;
            async Task Frame(string? name=null)
            {
                if(!review)return;
                foreach(var layer in FindChildren("*","CanvasLayer",true,false).OfType<CanvasLayer>())layer.Visible=false;
                HideNameTags();
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image=GetViewport().GetTexture().GetImage();
                if(name==null)image.SaveJpg(Path.Combine(directory,$"film-{frameNumber++:D4}.jpg"),.93f);else image.SavePng(Path.Combine(directory,name+".png"));
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }

            if(review)
            {
                // Pictures of every gesture, on two Pets at once, and a short film of one quarrel and one retreat.
                foreach(TamagochiConflictGesture gesture in Enum.GetValues<TamagochiConflictGesture>().Where(g=>g!=TamagochiConflictGesture.Leave))
                {
                    await Fixture(.62f);camera.GlobalPosition=new(20.31f,.36f,13.02f);camera.LookAt(new Vector3(20.31f,.27f,14));
                    actors[0].Actor.Rotation=new(0,Mathf.Pi-.55f,0);actors[1].Actor.Rotation=new(0,Mathf.Pi+.55f,0);
                    foreach(var c in actors)ImportedTamagochi.ApplyDevelopment(c.Art,c.Pet);
                    for(int f=0;f<46;f++)
                    {
                        for(int i=0;i<2;i++)ImportedTamagochi.ConflictPose(actors[i].Art,this,gesture,f/60f+i*.12f,2,.8f);
                        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                    }
                    await Frame("gesture-"+gesture);
                    foreach(var c in actors.Take(2))ImportedTamagochi.EndConflictPose(c.Art,this);
                }
                foreach(var (reply,seed) in new[]{(TamagochiConflictReply.Retort,3),(TamagochiConflictReply.Retreat,2),(TamagochiConflictReply.TurnAway,4)})
                {
                    await Fixture(.75f);Character(0,-80,-70,30,70);Character(1,-60,-60,20,60);if(reply==TamagochiConflictReply.Retreat)Character(1,40,0,-90,-60);
                    foreach(var c in actors)ImportedTamagochi.ApplyDevelopment(c.Art,c.Pet);
                    BeginConflict(Make(TamagochiConflictCause.OldGrudge,reply,seed),actors[0],actors[1]);
                    for(int f=0;f<900 && conflicts.Active;f++)
                    {
                        Step();
                        var mid=(actors[0].Actor.Position+actors[1].Actor.Position)*.5f;float wide=Mathf.Max(1,actors[0].Actor.Position.DistanceTo(actors[1].Actor.Position)*.8f);
                        camera.GlobalPosition=mid+new Vector3(.10f,.30f,-.92f)*wide;camera.LookAt(mid+Vector3.Up*.27f);
                        if(f%3==0)await Frame();else await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                    }
                }
                GD.Print("CONFLICT_REVIEW_OK "+directory);GetTree().Quit();return;
            }
            if(OS.GetCmdlineUserArgs().Contains("--conflict-life"))
            {
                // A lively garden left alone: many Pets of different characters, no help from the check.
                int seed=OS.GetEnvironment("MORI_CONFLICT_SEED") is {Length:>0} s ? int.Parse(s) : 1;float seconds=OS.GetEnvironment("MORI_CONFLICT_SECONDS") is {Length:>0} t ? float.Parse(t) : 900;
                int residents=OS.GetEnvironment("MORI_CONFLICT_PETS") is {Length:>0} n ? int.Parse(n) : 7;var make=new Random(seed);
                await Fixture(residents:residents);conflictRandom=new(seed);GD.Seed((ulong)seed);
                foreach(var c in actors)
                {
                    c.Actor.Position=new(14+make.Next(14),0,10+make.Next(9));int Trait()=>make.Next(-85,86);
                    c.Pet.Personality=new(){Kindness=Trait(),Carefree=Trait(),Energetic=Trait(),Solitude=Trait(),Curious=Trait()};c.Pet.Aggressiveness=make.Next(-80,81);
                    c.Pet.Fun=35+make.Next(45);c.Pet.SocialNeed=30+make.Next(50);
                }
                foreach(var link in pet.SocialLinks){link.SetScoreFrom(link.First,make.Next(-20,50));link.SetScoreFrom(link.Second,make.Next(-20,50));}
                var ended=new List<(double At,string Pair,string What)>();int last=0;float frown=0,busy=0;double began=pet.GardenSeconds;
                for(int f=0;f<seconds*30;f++)
                {
                    pet.GardenSeconds+=1f/30;foreach(var c in actors)c.Pet.History.Advance(1f/30);
                    _PhysicsProcess(1f/30);
                    if(conflicts.Started>last)
                    {
                        last=conflicts.Started;var pair=actors.Where(c=>conflicts.Involves(c.Actor) && conflicts.Diagnostic(pet,c.Id,c.Pet) is {Active:true}).ToArray();
                        if(pair.Length>0 && conflicts.Diagnostic(pet,pair[0].Id,pair[0].Pet) is var d)ended.Add((pet.GardenSeconds-began,TamagochiConflictMemory.Pair(pair[0].Id,d.Partner),$"{d.Cause}/{d.Reply}"));
                    }
                    foreach(var c in actors){if(c.Pet.Mood.Snapshot.DominantEmotion==TamagochiEmotion.Frustrated)frown+=1f/30;if(conflicts.Uses(c.Actor))busy+=1f/30;}
                    if(f%600==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                double closest=ended.GroupBy(e=>e.Pair).SelectMany(g=>g.Zip(g.Skip(1),(x,y)=>y.At-x.At)).DefaultIfEmpty(double.NaN).Min();
                GD.Print("CONFLICT_LIFE_OK "+System.Text.Json.JsonSerializer.Serialize(new{seed,seconds,Pets=actors.Length,conflicts.Started,conflicts.Quarrels,conflicts.Settled,conflicts.Interrupted,conflicts.Wishes,Refusals=socialReactions.Refused,
                    Peace=new{Over=conflicts.PeaceWalks,Met=conflicts.PeaceMeetings,conflicts.MadeUp,Declined=conflicts.PeaceDeclined,Unfinished=conflicts.PeaceInterrupted,Broken=conflicts.PeaceBroken,Answers=conflicts.ByAnswer,Looks=PeaceOccasions,Open=pet.SocialLinks.Count(l=>l.Grievance!=null)},
                    Relations=pet.SocialLinks.Average(l=>(l.ScoreFrom(l.First)+l.ScoreFrom(l.Second))/2.0).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture),
                    Causes=conflicts.ByCause,Replies=conflicts.ByReply,Occasions=ConflictOccasions,FrownShare=Math.Round(frown/seconds/actors.Length,4),ConflictShare=Math.Round(busy/seconds/actors.Length,4),
                    SamePairAgainAfter=double.IsNaN(closest) ? "never" : closest.ToString("0"),Lowest=pet.SocialLinks.Min(l=>Math.Min(l.ScoreFrom(l.First),l.ScoreFrom(l.Second))),Events=ended.Select(e=>$"{e.At:0}s {e.What}")}));
                GetTree().Quit();return;
            }
            // ---- 1. A quarrel is one shared action with one plan. ----
            await Fixture();
            Character(0,-80,-70,30,70);Character(1,-60,-60,20,60);
            var plan=Make(TamagochiConflictCause.BadMood,TamagochiConflictReply.Retort);
            Check(BeginConflict(plan,actors[0],actors[1]) && conflicts.Active,"A quarrel starts between two acquainted Pets");
            var session=SharedSessions.Active.Single(s=>s.Type=="Quarrel");
            Check(session.Members.Count==2 && conflicts.Uses(actors[0].Actor) && conflicts.Uses(actors[1].Actor),"Both engaged Pets share one action");
            Check(!TagAvailable(actors[0],actors[1]) && conflicts.Unavailable(pet,actors[0],actors[2])!="","A quarrelling Pet cannot be taken into anything else");
            float joy=actors[0].Pet.Joy;int turns=0;string shown="";bool angryFace=false;
            for(int f=0;f<1200 && conflicts.Active;f++)
            {
                Step();
                var view=conflicts.Diagnostic(pet,actors[0].Id,actors[0].Pet);
                if(view.Reaction!=shown){shown=view.Reaction;turns++;}
                if(f%6==0){await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);angryFace|=(actors[0].Art as ImportedTamagochi)?.Expression is TamagochiExpression.Angry or TamagochiExpression.Annoyed;}
                Check2(SharedSessions.Active.Count(s=>s.Type=="Quarrel")<=1 && (!conflicts.Active || SharedSessions.Active.Contains(session)));
            }
            void Check2(bool ok){if(!ok)throw new Exception("The quarrel was restarted or duplicated");}
            Check(!conflicts.Active && turns>=3 && session.CompletedTogether,"The whole exchange belongs to that action and ends together");
            Check(angryFace,"The face shows the anger");
            Check(Score(0,1)<20 && Score(1,0)<20 && Score(0,2)==20 && actors[0].Pet.Joy<joy,"Mood and only this pair's relationship got worse");
            Check(Remembers(0,1,"quarrel") && Remembers(1,0,"quarrel") && !Remembers(2,0,"quarrel"),"Both keep an unpleasant memory of the other");
            Check(conflicts.Unavailable(pet,actors[1],actors[0]).StartsWith("Recovering"),"The same pair cannot start again at once");
            actors[0].Actor.Position=new(20,0,14);actors[1].Actor.Position=new(20.9f,0,14);actors[2].Actor.Position=new(20,0,14.9f);
            Check(InvitationAvailable(actors[0],actors[2]),"Another neighbour can still be invited");
            Check(!InvitationAvailable(actors[0],actors[1]),"They do not invite each other while they cool down");
            Check(TamagochiSocialPartnerScorer.Evaluate(pet,actors[0].Id,actors[0].Pet,actors[1].Id).PartnerWeight<TamagochiSocialPartnerScorer.Evaluate(pet,actors[0].Id,actors[0].Pet,actors[2].Id).PartnerWeight,"The unpleasant partner is less welcome in every later choice");
            Check(actors.Take(2).All(c=>IndividualActionFor(c.Actor)!.Lifecycle.Current==null) && Reservations.ActiveFor(actors[0].Id)==0,"Actions and reservations are released");
            for(int f=0;f<20*60;f++)Step();
            Check(actors.Take(2).All(c=>c.Pet.Mood.Snapshot.DominantEmotion!=TamagochiEmotion.Frustrated),"The bad feeling passes; nobody stays frowning");
            // The memory and the recovery survive a save.
            string file=Path.Combine(directory,"conflict-save.json");SaveStore.Save(file,pet);var loaded=SaveStore.Load(file,out _);
            var again=new TamagochiConflictMemory();again.Clock(loaded.GardenSeconds);
            var otherLoaded=loaded.GardenEggs.Single(e=>e.Id==actors[1].Id).Tamagochi!;
            Check(loaded.History.Events.Any(e=>TamagochiMemory.IsQuarrel(e)) && again.Recovery("main",loaded,actors[1].Id,otherLoaded)>0,"Saving and loading keeps the memory and the recovery");

            // ---- 2. One-sided displeasure uses individual reactions. ----
            foreach(var reply in new[]{TamagochiConflictReply.TurnAway,TamagochiConflictReply.Retreat,TamagochiConflictReply.Ignore})
            {
                await Fixture();
                Check(BeginConflict(Make(TamagochiConflictCause.Pestering,reply),actors[0],actors[1]) && SharedSessions.Active.Count==0,reply+": no shared action");
                Check(conflicts.Uses(actors[0].Actor) && conflicts.Uses(actors[1].Actor)==(reply!=TamagochiConflictReply.Ignore),reply+": only the Pets that react are held");
                var from=actors[1].Actor.Position;
                for(int f=0;f<900 && conflicts.Active;f++){Step();if(f%30==0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
                float walked=actors[1].Actor.Position.DistanceTo(from);
                Check(!conflicts.Active && (reply==TamagochiConflictReply.Ignore ? walked<.05f : walked>.7f),$"{reply}: the other Pet {(reply==TamagochiConflictReply.Ignore ? "stays" : "walks away")} ({walked:0.0} m)");
                Check(Score(0,1) is <=20 and >=14 && (reply!=TamagochiConflictReply.Ignore || Score(1,0)==20) && Remembers(0,1,"spat"),reply+": consequences fit the reply");
            }

            // ---- 3. Every cause is noticed in the ordinary frame. ----
            async Task Noticed(TamagochiConflictCause cause,Func<Task> arrange,float seconds=6)
            {
                for(int attempt=0;;attempt++)
                {
                    int before=conflicts.ByCause.GetValueOrDefault(cause.ToString());await arrange();conflictRandom=new SureRandom();
                    // The first look happens before anybody has chosen where to go next.
                    if(!conflicts.Active){pet.GardenSeconds+=.5;AdvanceConflicts(.5f);}
                    Live(seconds);
                    if(conflicts.ByCause.GetValueOrDefault(cause.ToString())>before)break;
                    if(attempt==5)throw new Exception($"{cause} was never noticed ({string.Join(" / ",actors.Take(2).Select(c=>{var l=LayerOf(c.Actor)!;var o=AdapterFor(c.Actor).Coordinator;return $"{c.Id} {o.SelectedActivity} join={o.CanJoinSocial} ready={l.SocialReady(true)} pause={ImportedTamagochi.Pausing(c.Art)} candidate={SocialCandidates(true,false).Any(x=>x.Id==c.Id)} mood={c.Pet.Mood.Snapshot.DominantEmotion} at={c.Actor.Position}";}))}). {conflicts.Diagnostic(pet,actors[0].Id,actors[0].Pet).LastOccasion} / {conflicts.Diagnostic(pet,actors[1].Id,actors[1].Pet).LastOccasion}");
                }
                Check(true,cause+" is noticed by itself");
            }
            await Noticed(TamagochiConflictCause.BadMood,async()=>{await Fixture(.7f);actors[0].Pet.Mood.React(TamagochiEmotion.Frustrated,.6f,60,"check",60);});
            await Noticed(TamagochiConflictCause.OldGrudge,()=>Fixture(.7f,-30));
            await Noticed(TamagochiConflictCause.Pestering,async()=>{await Fixture(.8f);conflicts.Memory.Clock(pet.GardenSeconds);
                conflicts.Memory.Refused(actors[1].Id,actors[0].Id);conflicts.Memory.Refused(actors[1].Id,actors[0].Id);});
            await Noticed(TamagochiConflictCause.Bump,async()=>
            {
                await Fixture(1.2f);
                for(int f=0;f<90;f++){pet.GardenSeconds+=dt;ConflictMotion(actors[0]).Step(actors[0].Actor,Vector3.Right,actors[0].Pet,false,false,dt,false,out _);
                    if(actors[0].Actor.Position.DistanceTo(actors[1].Actor.Position)<.42f)break;}
                actors[1].Actor.Position=actors[0].Actor.Position+Vector3.Right*.30f;ResolveTamagochiContacts();conflictRandom=new SureRandom();AdvanceConflicts(dt);
            },1);
            ToyCar? toy=null;
            await Noticed(TamagochiConflictCause.TakingItem,async()=>
            {
                await Fixture(.9f);actors[1].Pet.Fun=20;toy=Rattle(new(20,.02f,14.3f));
                if(!toy.BeginReservedPlay(actors[0].Actor,actors[0].Pet,null,IndividualActionFor(actors[0].Actor)))throw new Exception("Rattle fixture");
            },3);
            await Noticed(TamagochiConflictCause.SameToy,async()=>
            {
                await Fixture(1.6f);actors[0].Pet.Fun=5;actors[1].Pet.Fun=30;toy=Rattle(new(20.9f,.02f,14.7f));
                var interests=LayerOf(actors[0].Actor)!.Autonomy.Interests;
                if(!interests.BeginSelected(TamagochiActivity.Play,actors[0].Actor,actors[0].Pet,Array.Empty<FruitTree>(),new[]{toy},_=>true))throw new Exception("Toy fixture");
                interests.Reconsider();
                for(int f=0;f<240 && !(interests.Busy && interests.CanPauseForSocial && interests.Target==toy);f++)
                {pet.GardenSeconds+=dt;interests.Step(actors[0].Actor,actors[0].Art,actors[0].Pet,ConflictMotion(actors[0]),dt,true,Array.Empty<FruitTree>(),new[]{toy},out _);}
            },3);

            // ---- 4. Somebody else's toy stays somebody else's. ----
            await Fixture();
            toy=Rattle(new(20,.02f,14.3f));Check(toy.BeginReservedPlay(actors[0].Actor,actors[0].Pet,null,IndividualActionFor(actors[0].Actor)),"The owner plays with its toy");
            Check(BeginConflict(Make(TamagochiConflictCause.TakingItem,TamagochiConflictReply.TurnAway),actors[0],actors[1],toy) && toy.PlayedBy(actors[0].Actor),"A complaint does not interrupt the owner's play");
            for(int f=0;f<900 && conflicts.Active;f++)Step();
            Check(toy.PlayedBy(actors[0].Actor) && !conflicts.Active,"The owner still has the toy when the other has left");
            await Fixture();
            toy=Rattle(new(20,.02f,14.3f));toy.BeginReservedPlay(actors[0].Actor,actors[0].Pet,null,IndividualActionFor(actors[0].Actor));
            Check(BeginConflict(Make(TamagochiConflictCause.TakingItem,TamagochiConflictReply.Retort),actors[0],actors[1],toy) && !toy.ReservationFree() && !activityClaims.Free(toy,actors[1].Actor),"During the quarrel the toy is kept for its owner");
            for(int f=0;f<1200 && conflicts.Active;f++)Step();
            Check(toy.ReservationFree() && toy.PlayActor==null,"After it the toy is free for everybody");

            // ---- 5. Interruptions. ----
            await Fixture();
            BeginConflict(Make(TamagochiConflictCause.OldGrudge,TamagochiConflictReply.Retort),actors[0],actors[1]);
            for(int f=0;f<40;f++)Step();
            player.Position=friend.Position+Vector3.Back*.6f;Interact();
            Check(carrying && !conflicts.Active && SharedSessions.Active.Count==0,"Picking up one Pet ends the quarrel for both");
            Check(Score(0,1)==20 && Score(1,0)==20 && !Remembers(0,1,"quarrel"),"An interrupted quarrel leaves no grudge");
            Check(IndividualActionFor(actors[1].Actor)!.Lifecycle.Current==null && conflicts.Unavailable(pet,actors[0],actors[1])!="","The other Pet is free, and there is a pause before the next one");
            await Fixture();
            BeginConflict(Make(TamagochiConflictCause.Pestering,TamagochiConflictReply.Retreat),actors[1] with{},actors[0]);
            for(int f=0;f<30;f++)Step();
            player.Position=friend.Position+Vector3.Back*.6f;Interact();
            Check(carrying && !conflicts.Active,"Picking up also ends a one-sided reaction");
            await Fixture();actors[0].Pet.Fullness=2;
            Check(!BeginConflict(Make(TamagochiConflictCause.BadMood,TamagochiConflictReply.Retort),actors[0],actors[1]) && TamagochiConflictPolicy.Chance(pet,TamagochiConflictCause.Bump,actors[1].Id,actors[1].Pet,actors[0].Id)<1,"A starving Pet eats first");
            await Fixture();
            BeginConflict(Make(TamagochiConflictCause.BadMood,TamagochiConflictReply.Retort),actors[0],actors[1]);Step();
            var beforeRebind=conflicts.Diagnostic(pet,actors[1].Id,actors[1].Pet);
            RebindGardenExecutors(actors[1].Id,actors[1].Pet);Step();
            Check(conflicts.Active && beforeRebind.Partner=="main" && beforeRebind.Role=="Offender" && beforeRebind.Shared,"The editor sees both sides, and a state rebind keeps the action");
            SwitchZone(GardenZone.CoastalCove,restoring:true);
            Check(!conflicts.Active,"Leaving the garden ends it");

            // ---- 6. Characters, with real draws in the real scene. ----
            await Fixture(.7f,0);
            (int Upset,int Retort,int Leave) Count(int kindness,int carefree,int energetic,int aggressive)
            {
                Character(0,kindness,carefree,energetic,aggressive);Character(1,kindness,carefree,energetic,aggressive);
                int upset=0,retort=0,leave=0;var random=new Random(5);
                for(int i=0;i<600;i++)
                {
                    if(random.NextDouble()<TamagochiConflictPolicy.Chance(pet,TamagochiConflictCause.TakingItem,actors[0].Id,actors[0].Pet,actors[1].Id))upset++;
                    var p=TamagochiConflictPolicy.Plan(pet,TamagochiConflictCause.TakingItem,actors[0].Id,actors[0].Pet,actors[1].Id,actors[1].Pet,random);
                    if(p.Reply==TamagochiConflictReply.Retort)retort++;else if(p.Reply==TamagochiConflictReply.TurnAway)leave++;
                }
                return (upset,retort,leave);
            }
            var hot=Count(-80,-70,20,70);var calm=Count(70,80,0,-20);
            GD.Print($"CONFLICT_CHARACTERS irritable={hot} calm={calm}");
            Check(hot.Upset>calm.Upset*2 && hot.Retort>calm.Retort*3 && calm.Leave>hot.Leave,"Irritable Pets quarrel more, calm ones leave more");

            // ---- 7. Ordinary life goes on. ----
            await Fixture(.7f,-30);int startedBefore=conflicts.Started;
            for(int f=0;f<90*30;f++){pet.GardenSeconds+=1f/30;foreach(var c in actors)c.Pet.History.Advance(1f/30);_PhysicsProcess(1f/30);if(f%300==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            Check(conflicts.Started-startedBefore<=3 && conflicts.ByCause.Values.Sum()==conflicts.Started,$"Ninety seconds with a grudge hold no chain of quarrels ({conflicts.Started-startedBefore})");
            Check(actors.All(c=>AdapterFor(c.Actor).Coordinator.Selections>0),"Every Pet returned to choosing its own activities");

            GD.Print($"SOCIAL_CONFLICT_OK {checks}");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("SOCIAL_CONFLICT_FAILED: "+e);GetTree().Quit(1);}
    }
}
