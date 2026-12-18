using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// Vertical toss-and-catch ball play (FIX.4), run inside --toy-autonomy-check on the copied garden.
public partial class GardenGame
{
    private sealed class TossRun
    {
        public float Drift,SyncWorst,FunDelta,FunExpected;
        public int Held,Inside,Contacts,Grabs,Catches,Bounces,Tosses;
        public bool ThrowOwner,CrawlHeld;
        public HashSet<string> Stages=new(),Activities=new();
        public string InsideWorst="";
        public Dictionary<string,float> SyncByStage=new();public Dictionary<string,int> InsideByStage=new();
        public string Detail=>string.Join(" ",SyncByStage.Select(p=>$"{p.Key}:{p.Value:0.000}/{InsideByStage.GetValueOrDefault(p.Key)}"));
    }
    // Distance from each paw tip to the ball surface while a Chao holds it (0 = touching).
    private static float PawSurfaceGap(Node3D art,ToyCar ball)
    {
        float worst=0;
        foreach(string name in new[]{"PaddleL","PaddleR"})
            if(art.FindChild(name,true,false) is Node3D paw)
                worst=Mathf.Max(worst,Mathf.Abs(paw.ToGlobal(ImportedChao.PaddleTipLocal(paw)).DistanceTo(ball.BallCentre)-ToyCar.BallRadius));
        return worst;
    }
    private async Task<TossRun> RunToss(ChaoBallGame game,ToyCar prop,IReadOnlyList<ChaoIntroductions.Candidate> all,IReadOnlyList<ChaoIntroductions.Candidate> free,
        Func<string,Vector3,Task>? shot,string tag,int frames=4000)
    {
        var run=new TossRun();var original=prop.Position;int grabs=prop.BallGrabs,catches=prop.BallCatches,bounces=prop.BallBounces,contacts=prop.BallContacts;
        var funBefore=all.Select(c=>c.Pet.Fun).ToArray();
        var shots=new HashSet<string>();
        for(int i=0;i<frames && (i==0 || game.Active);i++)
        {
            prop.Advance(1f/30);
            foreach(var c in all)if(c.Art is ImportedChao m)m.LastReach.Clear();
            game.Advance(1f/30,pet,all,free,new[]{prop});
            run.Stages.Add(game.Stage);run.Activities.Add(game.Activity);
            if(prop.MotionOwner=="throw")run.ThrowOwner=true;
            if(prop.BallGrabs==grabs)run.Drift=Mathf.Max(run.Drift,FlatDistance(original,prop.Position));
            var holder=all.FirstOrDefault(c=>prop.BallHolder==c.Actor);
            if(holder!=null)
            {
                run.Held++;run.CrawlHeld|=ImportedChao.IsCrawling(holder.Art);float sync=PawSurfaceGap(holder.Art,prop);run.SyncWorst=Mathf.Max(run.SyncWorst,sync);
                run.SyncByStage[game.Stage]=Mathf.Max(run.SyncByStage.GetValueOrDefault(game.Stage),sync);
                if(run.Held%6==1 && holder.Art is ImportedChao body)
                {var solid=ChaoBodyGeometry.Capture(body);var pts=ChaoBodyGeometry.SurfacePoints(prop);int inside=pts.Count(solid.Inside);
                 if(inside>run.Inside){var first=pts.First(solid.Inside);run.InsideWorst=$"{game.Stage} who={holder.Id} ballLocal={holder.Actor.ToLocal(prop.BallCentre)} v={prop.BallVelocity} state={prop.State} t={i/30f:0.00} d={FlatDistance(holder.Actor.Position,prop.Position)/ToyCar.BodySize(holder.Art).Z:0.000} lean={holder.Art.Rotation.X:0.00} head={(holder.Art.FindChild("HeadPivot",true,false) as Node3D)?.Rotation} at={holder.Actor.ToLocal(first)} {solid.Describe(first)}";}
                 run.Inside=Math.Max(run.Inside,inside);
                 run.InsideByStage[game.Stage]=Math.Max(run.InsideByStage.GetValueOrDefault(game.Stage),inside);}
            }
            // Bending and reaching toward the lying ball: the body must not go into it either.
            if(holder==null && i%6==0)foreach(var c in all)if(ChaoGrip.OwnedBy(c.Art,game) && c.Art is ImportedChao reacher && FlatDistance(c.Actor.Position,prop.Position)<.5f)
            {var solid=ChaoBodyGeometry.Capture(reacher);var pts=ChaoBodyGeometry.SurfacePoints(prop);int inside=pts.Count(solid.Inside);
             if(inside>run.Inside){var first=pts.First(solid.Inside);run.InsideWorst=$"{game.Stage} who={c.Id} ballLocal={c.Actor.ToLocal(prop.BallCentre)} v={prop.BallVelocity} state={prop.State} t={i/30f:0.00} d={FlatDistance(c.Actor.Position,prop.Position)/ToyCar.BodySize(c.Art).Z:0.000} lean={c.Art.Rotation.X:0.00} head={(c.Art.FindChild("HeadPivot",true,false) as Node3D)?.Rotation} at={c.Actor.ToLocal(first)} {solid.Describe(first)}";}
             run.Inside=Math.Max(run.Inside,inside);
             run.InsideByStage[game.Stage]=Math.Max(run.InsideByStage.GetValueOrDefault(game.Stage),inside);run.SyncByStage.TryAdd(game.Stage,0);}
            if(shot!=null)
            {
                string? name=game.Stage switch{"Pickup" when ChaoGrip.Owned(all[0].Art)=>"grab","Throw" when !shots.Contains("throw") && game.Active=>"throw","Airborne" when prop.BallVelocity.Y>0 && prop.BallCentre.Y>all[0].Actor.Position.Y+.45f=>"air","Catch"=>"catch",_=>null};
                if(name!=null && shots.Add(name)){var focus=all.Count>1 && game.PartnerId!=null ? (all[0].Actor.Position+all[1].Actor.Position)*.5f : all[0].Actor.Position;await shot($"{tag}-{name}",focus);}
            }
        }
        run.Contacts=prop.BallContacts-contacts;run.Grabs=prop.BallGrabs-grabs;run.Catches=prop.BallCatches-catches;run.Bounces=prop.BallBounces-bounces;run.Tosses=game.Tosses;
        run.FunDelta=all.Select((c,i)=>c.Pet.Fun-funBefore[i]).Sum();
        return run;
    }
    private async Task<bool> SettleBall(ToyCar prop)
    {
        for(int i=0;i<240;i++){prop.Advance(1f/30);if(i%60==0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
        float floor=prop.Position.Y;
        var hit=GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(prop.Position+Vector3.Up*.5f,prop.Position+Vector3.Down*1,1));
        if(hit.Count>0)floor=((Vector3)hit["position"]).Y;
        return prop.BallHolder==null && prop.State==ToyCar.BallState.Free && Mathf.Abs(prop.Position.Y-floor)<.02f;
    }

    // Returns the garden's ball (a zone change rebuilds the props).
    private async Task<ToyCar> TossChecks(Action<bool,string> Check,Func<string,Vector3,Task> Shot,ChaoIntroductions.Candidate initiator)
    {
        var prop=world.GetChildren().OfType<ToyCar>().First(t=>t.IsBeachBall);
        bool clumsy0=pet.Clumsy,dexterous0=pet.Dexterous;int activity0=pet.ActivityPreference;
        var none=Array.Empty<ChaoIntroductions.Candidate>();
        // ---- Solo vertical play: a dexterous Chao (catches) and a clumsy one (catches fail, picks it up again). ----
        foreach(bool clumsy in new[]{false,true})
        {
            friend.Position=new(20,0,14);friend.Rotation=Vector3.Zero;prop.Position=new(20,0,14.6f);prop.StopRolling();
            pet.Clumsy=clumsy;pet.Dexterous=!clumsy;pet.ActivityPreference=clumsy ? 1 : 5;pet.Fun=25;pet.Energy=pet.Fullness=85;
            // The clumsy run is also a young Chao that crawls (Run < 50): it crawls to the ball and stands up to handle it.
            pet.Run=clumsy ? 12 : 300;ImportedChao.ApplyDevelopment(friendArt,pet);
            Check(prop.BeginPlay(friend,pet),"toss variant starts from the existing ball starter");
            var game=new ChaoBallGame(null,BallVariant.Toss);
            var run=await RunToss(game,prop,new[]{initiator},none,clumsy ? null : Shot,clumsy ? "toss-clumsy" : "toss");
            GD.Print($"TOSS_SOLO clumsy={clumsy} crawler={ImportedChao.CrawlsByNature(friendArt)} crawlHeld={run.CrawlHeld} stages={string.Join(",",run.Stages)} tosses={run.Tosses} catches={game.Catches}/{run.Catches} missed={game.MissedCatches} pickups={game.Pickups} grabs={run.Grabs} bounces={run.Bounces} contacts={run.Contacts} held={run.Held} sync={run.SyncWorst:0.0000} inside={run.Inside} drift={run.Drift:0.0000} fun={run.FunDelta:0.00} completed={game.SoloCompleted} thinking={game.RepeatedThinking} failure={game.LastFailure} byStage {run.Detail} worst {run.InsideWorst}");
            Check(run.Drift<.025f,"the ball stays where it lies until the paws touch it (no pulling, no teleport)");
            Check(!run.ThrowOwner,"the ball is never moved by the generic throw arc (one motion owner)");
            Check(run.Tosses>=2 && game.SoloCompleted==1 && !game.Active && prop.PlayActor==null && !ChaoGrip.Owned(friendArt),"solo toss session completes and releases ball and arms");
            Check(run.SyncWorst<.012f && run.Held>20,"while held, both paw tips stay on the ball surface (hand-object sync)");
            Check(run.Inside==0,"a held ball never passes through the Chao's body, head or feet");
            Check(run.Contacts==run.Tosses && Mathf.Abs(run.FunDelta-(.5f+3*run.Tosses))<.01f,"one reward per release; grabs, catches and bounces add none");
            Check(game.RepeatedThinking==0 && game.ConsiderEntries==1,"active toss play never returns to the thinking stage");
            Check(run.Activities.IsSupersetOf(new[]{"decision","preparation","execution","watching"}),"decision, preparation, execution and watching are separate stages");
            if(clumsy)Check(game.MissedCatches>=1 && run.Bounces>=1 && game.Pickups>=2,"a missed catch falls and bounces under physics, then the Chao picks it up again");
            if(clumsy)Check(ImportedChao.CrawlsByNature(friendArt) && !run.CrawlHeld,"a crawling Chao stands up to hold the ball and never crawls with it in its paws");
            else Check(game.Catches>=1 && run.Catches==game.Catches,"a tossed ball is caught in both paws at reach");
        }
        pet.Clumsy=clumsy0;pet.Dexterous=dexterous0;pet.ActivityPreference=activity0;pet.Run=300;ImportedChao.ApplyDevelopment(friendArt,pet);
        // ---- Interruptions while the ball is in the paws. ----
        async Task<ChaoBallGame> Holding()
        {
            friend.Position=new(20,0,14);friend.Rotation=Vector3.Zero;prop.Position=new(20,0,14.6f);prop.StopRolling();pet.Fun=25;pet.Energy=pet.Fullness=85;
            prop.BeginPlay(friend,pet);var game=new ChaoBallGame(null,BallVariant.Toss);
            for(int i=0;i<900 && prop.BallHolder!=friend;i++){prop.Advance(1f/30);game.Advance(1f/30,pet,new[]{initiator},none,new[]{prop});}
            for(int i=0;i<6;i++){prop.Advance(1f/30);game.Advance(1f/30,pet,new[]{initiator},none,new[]{prop});}
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            return game;
        }
        if(OS.GetCmdlineUserArgs().Contains("--growth-contact"))
        {
            var oldArt=friendArt;
            string oldForm=pet.Form;
            float oldAge=pet.AdultSeconds;
            pet.Form="tide";pet.AdultSeconds=0;
            friend.RemoveChild(oldArt);
            friendArt=BuildLifeArt();
            initiator=initiator with { Art=friendArt };
            var growthGame=await Holding();
            var grip=ChaoGrip.For(friendArt);
            var lease=grip.Token;
            var ballAt=prop.BallCentre;
            float gap=PawSurfaceGap(friendArt,prop);
            float originalHeight=(ChaoBody.Collider(friend)?.Shape as CapsuleShape3D)?.Height ?? 0;
            pet.AdultSeconds=PetState.SecondEvolutionSeconds;
            ImportedChao.ApplyDevelopment(friendArt,pet);
            Check(lease!=null && ReferenceEquals(lease,grip.Token) && grip.Owns(lease) &&
                prop.BallHolder==friend && prop.BallCentre.DistanceTo(ballAt)<.001f &&
                gap<.012f && PawSurfaceGap(friendArt,prop)<.012f,
                "growth during the actual ball hold preserves both contact points, the ball and the grip token");
            growthGame.Cancel(friend);
            Check(await SettleBall(prop),"grown Chao releases the ball through ordinary play cleanup");
            ImportedChao.ApplyDevelopment(friendArt,pet);
            Check((ChaoBody.Collider(friend)?.Shape as CapsuleShape3D)?.Height>originalHeight &&
                !ChaoGrip.Owned(friendArt),"grown collision applies after the old grip is released");
            if(friendArt is ImportedChao performer)
                foreach(string item in new[]{"Flute","Rattle"})
                {
                    var instrument=world.GetNodeOrNull<ToyCar>(item);
                    if(instrument==null){Check(false,$"growth fixture has {item}");continue;}
                    pet.AdultSeconds=0;pet.Fun=20;
                    ImportedChao.ApplyDevelopment(performer,pet);
                    Check(instrument.BeginPlay(friend,pet),$"{item} starts through its normal player");
                    for(int f=0;f<35;f++)
                    {
                        performer.LastReach.Clear();
                        instrument.Advance(1f/60);
                        instrument.PlayPose(friend,performer);
                    }
                    var heldInstrument=ChaoGrip.For(performer).Token;
                    var instrumentTransform=instrument.GlobalTransform;
                    pet.AdultSeconds=PetState.SecondEvolutionSeconds;
                    ImportedChao.ApplyDevelopment(performer,pet);
                    Check(heldInstrument!=null && ChaoGrip.For(performer).Owns(heldInstrument) &&
                        instrument.GlobalTransform==instrumentTransform && instrument.PlayActor==friend &&
                        performer.LastReach.Count>=(item=="Rattle" ? 1 : 2) &&
                        performer.LastReach.Values.All(reach=>reach.Gap<.025f),
                        $"growth keeps the real {item} grip and contact points");
                    instrument.CancelPlay(friend);
                }
            if(friendArt is ImportedChao eater)
            {
                // A fruit through the real meal executor: picked up, held, bitten and released
                // before, during and after a growth request, with the mouth point the garden uses.
                Vector3 Mouth()=>friend.Position+new Vector3(0,.225f,.135f).Rotated(Vector3.Up,friend.Rotation.Y);
                float PawToFruit(FruitTree food)=>new[]{"PaddleL","PaddleR"}.Select(n=>(Node3D)eater.FindChild(n,true,false))
                    .Max(p=>p.ToGlobal(ImportedChao.PaddleTipLocal(p)).DistanceTo(food.FruitPosition));
                (bool Ok,float Contact,float ContactStep,float MaxStep,int Bites,bool Released) Meal(bool growDuring)
                {
                    var food=new FruitTree{IsFeeder=true,SingleUse=true,FruitKind=FruitKinds.Garden};world.AddChild(food);
                    food.Place(friend.Position+friend.Basis.Z*.3f);pet.Fullness=20;
                    var meal=new FruitMeal();meal.Begin(food,pet,food.FruitPosition);
                    ChaoGrip.Lease? owner=null;bool sameOwner=true,ownedThroughout=true,collisionHeld=true;
                    float contact=0,contactStep=0,maxStep=0,height0=0;Vector3? last=null;float? lastContact=null;
                    for(int f=0;f<1200 && meal.Remaining>0 && !meal.Rejected;f++)
                    {
                        if(growDuring && f==60)pet.AdultSeconds=PetState.SecondEvolutionSeconds;
                        ImportedChao.ApplyDevelopment(eater,pet); // as every context does each step
                        meal.Advance(1f/20,food,pet,eater,Mouth());
                        if(meal.Remaining<=0 || food.Bites>=FruitTree.BiteCount)break;
                        float height=(ChaoBody.Collider(friend)?.Shape as CapsuleShape3D)?.Height ?? 0;
                        if(f==10)height0=height;
                        if(f>=10)
                        {
                            var lease=ChaoGrip.For(eater).Token;
                            owner??=lease;sameOwner&=lease!=null && ReferenceEquals(lease,owner);ownedThroughout&=ChaoGrip.Owned(eater);
                            float now=PawToFruit(food);contact=Mathf.Max(contact,now);
                            if(lastContact is {} c0)contactStep=Mathf.Max(contactStep,Mathf.Abs(now-c0));
                            lastContact=now;
                            collisionHeld&=Mathf.IsEqualApprox(height,height0);
                            if(last is {} before)maxStep=Mathf.Max(maxStep,food.FruitPosition.DistanceTo(before));
                        }
                        last=food.FruitPosition;
                    }
                    int bites=food.Bites;bool released=!ChaoGrip.Owned(eater);
                    food.QueueFree();
                    return (sameOwner && ownedThroughout && collisionHeld,contact,contactStep,maxStep,bites,released);
                }
                pet.AdultSeconds=0;ImportedChao.ApplyDevelopment(eater,pet);
                var before=Meal(false);
                ImportedChao.ApplyDevelopment(eater,pet); // the food eaten so far counts toward development
                float youngHeight=(ChaoBody.Collider(friend)?.Shape as CapsuleShape3D)?.Height ?? 0;
                var during=Meal(true);
                float heldHeight=(ChaoBody.Collider(friend)?.Shape as CapsuleShape3D)?.Height ?? 0;
                ImportedChao.ApplyDevelopment(eater,pet);
                float grownHeight=(ChaoBody.Collider(friend)?.Shape as CapsuleShape3D)?.Height ?? 0;
                var after=Meal(false);
                GD.Print($"GROWTH_FRUIT before={before} during={during} after={after} heights={youngHeight:0.0000}/{heldHeight:0.0000}/{grownHeight:0.0000}");
                Check(before.Ok && before.Bites==FruitTree.BiteCount && before.Released && before.MaxStep<.02f,"fruit meal before growth: one grip owner, all bites, no jump, released");
                Check(during.Ok && during.Bites==FruitTree.BiteCount && during.Released && during.MaxStep<.02f &&
                    during.Contact<=before.Contact+.002f && during.ContactStep<=before.ContactStep+.002f,
                    "growth requested mid-meal keeps the fruit grip owner, the paw contact and the meal, without a jump");
                Check(Mathf.IsEqualApprox(heldHeight,youngHeight) && grownHeight>youngHeight+.01f,"the grown collision waits for the fruit to be released, then applies");
                Check(after.Ok && after.Bites==FruitTree.BiteCount && after.Released && after.MaxStep<.02f && Mathf.Abs(after.Contact-before.Contact)<.015f,
                    "after growth the same meal executor holds and releases the fruit with a matching paw contact");
            }
            friendArt.QueueFree();
            friendArt=oldArt;
            friend.AddChild(oldArt);
            pet.Form=oldForm;pet.AdultSeconds=oldAge;
            ImportedChao.ApplyDevelopment(friendArt,pet);
            initiator=initiator with { Art=friendArt };
        }
        var held=await Holding();Check(prop.BallHolder==friend && ChaoGrip.OwnedBy(friendArt,held),"fixture: the ball is in Mori's paws");
        prop.TakeFromPlay();prop.Hold(friend.Position+Vector3.Up*.9f);held.Advance(.1f,pet,new[]{initiator},none,new[]{prop});
        Check(!held.Active && prop.MotionOwner=="player" && !ChaoGrip.Owned(friendArt) && prop.BallHolder==null,"player taking the held ball releases the Chao's grip, the player owns it");
        prop.Toss(Vector3.Zero);Check(await SettleBall(prop),"player set-down: the ball falls and rests on the ground");
        held=await Holding();pet.Energy=10;held.Advance(.1f,pet,new[]{initiator},none,new[]{prop});pet.Energy=85;
        Check(!held.Active && !ChaoGrip.Owned(friendArt) && prop.PlayActor==null && await SettleBall(prop),"critical need: the ball drops from the paws and lands; grip and lease reset");
        held=await Holding();held.Cancel(friend);
        Check(!held.Active && !ChaoGrip.Owned(friendArt) && await SettleBall(prop),"Chao picked up mid-hold: the ball falls and nothing stays floating");
        var spare=new ToyCar{IsBeachBall=true};world.AddChild(spare);spare.Position=new(20,0,14.6f);prop.Position=new(23,0,16);
        friend.Position=new(20,0,14);friend.Rotation=Vector3.Zero;pet.Fun=25;spare.BeginPlay(friend,pet);var removed=new ChaoBallGame(null,BallVariant.Toss);
        for(int i=0;i<900 && spare.BallHolder!=friend;i++){spare.Advance(1f/30);removed.Advance(1f/30,pet,new[]{initiator},none,new[]{spare});}
        bool spareHeld=spare.BallHolder==friend;world.RemoveChild(spare);spare.Free();removed.Advance(.1f,pet,new[]{initiator},none,Array.Empty<ToyCar>());
        Check(spareHeld && !removed.Active && !ChaoGrip.Owned(friendArt),"deleting the held ball ends the session and frees the paws");
        prop.Position=new(20,0,14.6f);held=await Holding();ballGame=held;bool zoneHeld=prop.BallHolder==friend;
        carrying=true;SwitchZone(GardenZone.CoastalCove);carrying=false;bool cancelled=!held.Active && !ChaoGrip.Owned(friendArt);
        SwitchZone(GardenZone.Garden,restoring:true);
        // Returning rebuilds the garden props: the ball found there must rest on the ground, not hang in the air.
        prop=world.GetChildren().OfType<ToyCar>().First(t=>t.IsBeachBall && IsInstanceValid(t) && !t.IsQueuedForDeletion());
        Check(zoneHeld && cancelled && !ChaoGrip.Owned(friendArt) && prop.BallHolder==null && await SettleBall(prop),"zone change mid-hold: session cancelled, grip released, ball on the ground");
        ballGame=new ChaoBallGame();
        // ---- Shared vertical play: invitation, consent, lobbed passes in turn, catches or pickups. ----
        var peer=world.GetChildren().OfType<GardenEgg>().First(e=>e.Chao?.CanAct==true);
        var visitor=new ChaoIntroductions.Candidate(peer.Data.Id,peer,peer.Art,peer.Chao!);
        // Same social fixture as the shared ground check: an introduced, liked, sociable pair.
        foreach(var state in new[]{pet,peer.Chao!}){state.Run=300;state.Fullness=85;state.Sociability=100;state.Personality!.Solitude=-100;}
        ImportedChao.ApplyDevelopment(peer.Art,peer.Chao!);
        var link=pet.SocialLink("main",peer.Data.Id,true)!;link.Met=link.Introduced=true;link.Score=60;
        ChaoToyAutonomy.For(peer.Chao!).Bind("fixture-peer");
        bool accepted=false;ChaoBallGame shared=null!;TossRun? sharedRun=null;
        for(int attempt=0;attempt<8 && !accepted;attempt++)
        {
            friend.Position=new(20,0,14);friend.Rotation=Vector3.Zero;peer.Position=new(21.6f,0,14);prop.Position=new(20,0,14.6f);prop.StopRolling();
            pet.History.Advance(100);peer.Chao!.History.Advance(100);pet.GardenSeconds+=100;pet.Fun=peer.Chao.Fun=15;pet.Energy=peer.Chao.Energy=85;
            // Time passes between attempts (as in the ground fixture); passing emotions from the
            // earlier interruption and zone-change steps settle the natural way.
            foreach(var state in new[]{pet,peer.Chao!}){state.Joy=85;state.SocialNeed=80;state.Mood.Advance(100,false);}
            prop.BeginPlay(friend,pet);shared=new ChaoBallGame(_=>true,BallVariant.Toss);
            sharedRun=await RunToss(shared,prop,new[]{initiator,visitor},new[]{visitor},attempt==0 ? Shot : null,"toss-shared",6000);
            accepted=shared.Accepted>0;
        }
        GD.Print($"TOSS_SHARED scans={shared.InvitationScans} free={shared.FreePeersSeen} eligible={shared.EligiblePeersSeen} interested={shared.InterestedScans} reason={shared.LastInvitationReason} peerFit={ToyCar.GroundStand(peer,peer.Art)} peerRun={peer.Chao!.Run} accepted={accepted} invites={shared.Invitations} refused={shared.Refused} completed={shared.SharedCompleted} tosses={shared.Tosses} byA={shared.HitsByInitiator} byB={shared.HitsByPartner} catches={shared.Catches} missed={shared.MissedCatches} pickups={shared.Pickups} alternation={shared.AlternationErrors} sync={sharedRun!.SyncWorst:0.0000} inside={sharedRun.Inside} thinking={shared.RepeatedThinking} failure={shared.LastFailure} byStage {sharedRun.Detail} worst {sharedRun.InsideWorst} stages={string.Join(",",sharedRun.Stages)}");
        Check(accepted && shared.SharedCompleted==1 && shared.HitsByPartner>=2 && shared.HitsByInitiator>=2 && shared.AlternationErrors==0,"shared vertical play: consent, then alternating physical passes");
        Check(sharedRun.SyncWorst<.012f && sharedRun.Inside==0 && !sharedRun.ThrowOwner,"both Chao sizes hold the ball at reach without clipping");
        Check(sharedRun.Contacts==shared.Tosses && shared.RepeatedThinking==0,"shared toss: one contact per pass and no repeated thinking");
        Check(!shared.Active && !ChaoGrip.Owned(friendArt) && !ChaoGrip.Owned(peer.Art) && prop.PlayActor==null,"shared toss releases both Chao and the ball");
        // ---- Variant choice: once per session, from traits and space. ----
        var dexterousPet=new PetState{Dexterous=true};dexterousPet.Validate();var clumsyPet=new PetState{Clumsy=true};clumsyPet.Validate();
        Check(ChaoToyAutonomy.TossLeaning(dexterousPet)>ChaoToyAutonomy.TossLeaning(clumsyPet),"dexterous Chao lean toward tossing, clumsy toward kicking");
        Check(ChaoToyAutonomy.For(dexterousPet).ChooseBallVariant(dexterousPet,true,false)==BallVariant.Ground && ChaoToyAutonomy.For(clumsyPet).ChooseBallVariant(clumsyPet,false,true)==BallVariant.Toss,"space decides when only one variant fits");
        prop.Position=new(20,0,14.6f);prop.StopRolling();friend.Position=new(20,0,14);
        return prop;
    }
}
