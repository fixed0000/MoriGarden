using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The existing ball executor owns the ball and both leases. Only the current turn
// approaches; the other Chao watches. The prop itself integrates real collision motion.
internal sealed class ChaoBallGame
{
    private readonly Func<PetState,bool> invitationInterest;
    internal ChaoBallGame(Func<PetState,bool>? invitationInterest=null){this.invitationInterest=invitationInterest ?? (p=>ChaoToyAutonomy.For(p).WantsInvitation(p));}
    private enum Phase { Consider, Offer, Answer, Refuse, Solo, Fetch, Hit, Toss, Finish }
    private ChaoIntroductions.Candidate? a,b;
    private ToyCar? ball;
    private Phase phase;
    private float time,total,duration,windup,stalled,invitationScan;
    private int passes;
    private bool towardB,contact,asked;
    private Vector3 playCenter,soloDirection;
    private string contactSession="";
    private readonly ChaoSocialReactions fallbackReception=new();
    private readonly Dictionary<CharacterBody3D,Walker> walkers=new();
    private sealed class Walker
    {
        internal readonly ChaoMotion Motion=new();
        internal readonly ChaoWander Route=new();
        internal float Gait;
    }
    internal bool Active=>a!=null;
    internal string Stage=>phase.ToString();
    internal string? PartnerId=>b?.Id;
    internal int CompletedPasses=>passes;
    internal int SessionsStarted {get;private set;}
    internal int Invitations {get;private set;}
    internal int InvitationScans {get;private set;}
    internal int FreePeersSeen {get;private set;}
    internal int InterestedScans {get;private set;}
    internal int EligiblePeersSeen {get;private set;}
    internal string LastInvitationReason {get;private set;}="";
    internal int Accepted {get;private set;}
    internal int Refused {get;private set;}
    internal int SoloCompleted {get;private set;}
    internal int SharedCompleted {get;private set;}
    internal int PhysicalHits {get;private set;}
    internal int HitsByInitiator {get;private set;}
    internal int HitsByPartner {get;private set;}
    internal int AlternationErrors {get;private set;}
    private string lastHitter="";
    internal int RouteFailures {get;private set;}
    internal string LastFailure {get;private set;}="";
    public bool Uses(CharacterBody3D actor)=>a?.Actor==actor || b?.Actor==actor;
    internal void RebindPlayer(CharacterBody3D actor,PetState state,Node3D art)
    {if(a?.Actor==actor)a=a with{Pet=state,Art=art};if(b?.Actor==actor)b=b with{Pet=state,Art=art};}
    public void Cancel(CharacterBody3D? actor=null)
    {
        if(actor!=null && !Uses(actor))return;
        foreach(var member in new[]{a,b})if(member!=null && GodotObject.IsInstanceValid(member.Art))
        {ImportedChao.ClearBallReaction(member.Art);ImportedChao.EndThink(member.Art);Orb(member)?.SetIdea(null,false);ImportedChao.PauseAfterAction(member.Art);}
        if(ball!=null && GodotObject.IsInstanceValid(ball)){ball.BallManaged=false;ball.FinishBall();}
        a=b=null;ball=null;walkers.Clear();
    }
    public void Advance(float dt,PetState owner,IReadOnlyList<ChaoIntroductions.Candidate> all,
        IReadOnlyList<ChaoIntroductions.Candidate> available,IEnumerable<ToyCar> toys,Action<ChaoIntroductions.Candidate>? reserve=null,ChaoSocialReactions? reception=null)
    {
        if(dt<=0)return;
        if(a==null)
        {
            ball=toys.FirstOrDefault(t=>t.IsBeachBall && t.PlayActor!=null);
            if(ball==null)return;
            a=all.FirstOrDefault(c=>c.Actor==ball.PlayActor);
            if(a==null){ball.FinishBall();ball=null;return;}
            ball.BallManaged=true;playCenter=ball.Position;soloDirection=Vector3.Zero;SessionsStarted++;total=time=windup=stalled=0;invitationScan=4;passes=0;HitsByInitiator=HitsByPartner=0;lastHitter="";towardB=false;contact=asked=false;
            duration=ChaoToyAutonomy.BallDuration(a.Pet);contactSession=Guid.NewGuid().ToString("N");Next(Phase.Consider);
        }
        if(!Valid(a) || ball==null || !GodotObject.IsInstanceValid(ball) || ball.PlayActor!=a.Actor || !all.Any(c=>c.Actor==a.Actor)) {Cancel();return;}
        if(b!=null && (!Valid(b) || !all.Any(c=>c.Actor==b.Actor))){ReleasePeer();Next(Phase.Solo);}
        total+=dt;time+=dt;
        if(Critical(a.Pet) || b!=null && phase is not (Phase.Offer or Phase.Refuse) && Critical(b.Pet) || GardenArt.IsPondWater(ball.Position) || total>100)
        {Finish(false);return;}
        if(total>=duration && passes>=(b==null ? 2 : 4) || a.Pet.Fun>=98 || b?.Pet.Fun>=98 || total>duration+25)
        {Finish(passes>=2);return;}
        var policy=reception ?? fallbackReception;policy.Clock(owner.GardenSeconds);
        switch(phase)
        {
            case Phase.Consider:
                Watch(a);Orb(a)?.SetIdea("?",true);
                if(time<1.2f)return;
                Orb(a)?.SetIdea(null,false);
                InvitationScans++;FreePeersSeen+=available.Count;
                if(!asked)
                {
                    var peers=available.Where(c=>c.Actor!=a.Actor && Valid(c) && !Critical(c.Pet) && c.Pet.Fun<95 &&
                        c.Actor.Position.DistanceTo(a.Actor.Position)<7 && Math.Abs(c.Actor.Position.Y-a.Actor.Position.Y)<.2f &&
                        policy.CanInvite(owner,a.Id,c.Id) && CanRoute(a.Actor,c.Actor.Position)).ToArray();
                    EligiblePeersSeen+=peers.Length;
                    if(peers.Length==0 || !invitationInterest(a.Pet)){Next(Phase.Solo);return;}
                    InterestedScans++;
                    string? id=a.Pet.SocialSelection.Select(owner,a.Id,a.Pet,peers.Select(c=>new SocialPartnerCandidate(c.Id,c.Actor.Position.DistanceTo(a.Actor.Position))),"Ball");
                    var peer=peers.FirstOrDefault(c=>c.Id==id);
                    if(peer!=null)
                    {
                        asked=true;
                        // Decide while the receiver is actually free, before acquiring its lease.
                        var answer=policy.Invite(owner,a.Id,a.Pet,peer.Id,peer.Pet,true,true,ChaoToyAutonomy.For(a.Pet).Random,ChaoToyAutonomy.For(peer.Pet).Random,peer.Pet.GardenActivity?.MinimumRemaining>0 ? .7f : 1,true);
                        LastInvitationReason=policy.LastReception?.Reason ?? "No reception";
                        if(!policy.RecipientResponded){Next(Phase.Solo);return;}
                        Invitations++;ChaoToyAutonomy.For(a.Pet).Asked(a.Pet);
                        b=peer;acceptedInvitation=answer!=null;reserve?.Invoke(peer);Next(Phase.Offer);return;
                    }
                }
                Next(Phase.Solo);break;
            case Phase.Offer:
                Watch(a);Watch(b!);Face(a,b!.Actor.Position,dt);Face(b,a.Actor.Position,dt);
                ImportedChao.ReceivePose(a.Art,.8f);ImportedChao.Attend(a.Art,b.Actor.Position+Vector3.Up*.25f,70);Orb(b)?.SetIdea("?",false);
                if(time-dt<=0)ChaoSounds.Play(a.Art,"voice");
                if(time>=1.6f){Orb(b)?.SetIdea(null,false);Next(acceptedInvitation ? Phase.Answer : Phase.Refuse);}break;
            case Phase.Answer:
                Watch(a);Watch(b!);ImportedChao.ReceivePose(b!.Art,.62f);Orb(b)?.SetIdea("",true);
                if(b.Art.FindChild("HeadPivot",true,false) is Node3D head)head.Rotation=new(Mathf.Sin(time*9)*.18f,0,0);
                if(time-dt<=0){Accepted++;ChaoSounds.Play(b.Art,"voice");}
                if(time>=1.0f){duration=Mathf.Min(78,Mathf.Max(45,duration*2));Next(Phase.Fetch);}break;
            case Phase.Refuse:
                Watch(a);ImportedChao.BallReaction(b!.Art,time,false,true,false);Face(b,b.Actor.Position+(b.Actor.Position-a.Actor.Position),dt);
                if(time-dt<=0){Refused++;ChaoSounds.Play(b.Art,"voice");}
                if(time>=1.2f){ReleasePeer();Next(Phase.Solo);}break;
            case Phase.Solo:
                if(!asked && passes>0 && total>=invitationScan){invitationScan=total+4;Next(Phase.Consider);break;}
                StepTurn(dt);break;
            case Phase.Fetch:
                StepTurn(dt);break;
            case Phase.Hit:
                var hitter=Turn;
                if(b!=null)Watch(hitter.Actor==a.Actor ? b : a);
                Face(hitter,ball.Position,dt);windup+=dt;
                ImportedChao.BallHitPose(hitter.Art,ball.GlobalPosition+Vector3.Up*.115f-KickDirection(hitter)*.105f,Mathf.Clamp(windup/.38f,0,1));
                hitter.Art.Position+=hitter.Actor.Basis.Inverse()*KickDirection(hitter)*(.045f*Mathf.Sin(Mathf.Clamp(windup/.38f,0,1)*Mathf.Pi));
                if(!contact && windup>=.20f)
                {
                    var direction=KickDirection(hitter);
                    float travel=b==null ? .65f+.003f*(hitter.Pet.Personality?.Energetic ?? 0) : Mathf.Max(.30f,Flat(Other(hitter).Actor.Position-ball.Position)-.38f);
                    contact=ball.PushBall(hitter.Actor,direction,travel*1.35f);
                    if(!contact){Next(b==null ? Phase.Solo : Phase.Fetch);break;}
                    if(b!=null && lastHitter==hitter.Id)AlternationErrors++;lastHitter=hitter.Id;
                    if(hitter.Actor==a.Actor)HitsByInitiator++;else HitsByPartner++;
                    PhysicalHits++;passes++;hitter.Pet.Fun=Mathf.Min(100,hitter.Pet.Fun+3);
                    if(b!=null)
                    {
                        Other(hitter).Pet.Fun=Mathf.Min(100,Other(hitter).Pet.Fun+1);
                        a.Pet.ObserveEvent(ChaoStateEvent.PositiveSocial,"shared-ball",contactSession+":"+passes);
                        b.Pet.ObserveEvent(ChaoStateEvent.PositiveSocial,"shared-ball",contactSession+":"+passes);
                    }
                }
                if(windup>=.4f){towardB=b!=null && !towardB;Next(Phase.Toss);}break;
            case Phase.Toss:
                Watch(a);if(b!=null)Watch(b);
                // A receiver watches the roll before approaching; stop it at body-contact distance.
                if(b!=null && Flat(ball.Position-Turn.Actor.Position)<.34f)ball.StopRolling();
                if(time>=.7f && ball.BallSpeed<.32f){Next(b==null ? Phase.Solo : Phase.Fetch);}
                else if(time>3.2f)Next(b==null ? Phase.Solo : Phase.Fetch);
                break;
            case Phase.Finish: Finish(true);break;
        }
    }
    private bool acceptedInvitation;
    private ChaoIntroductions.Candidate Turn=>towardB && b!=null ? b : a!;
    private ChaoIntroductions.Candidate Other(ChaoIntroductions.Candidate c)=>c.Actor==a!.Actor ? b! : a;
    private void StepTurn(float dt)
    {
        var hitter=Turn;var prop=ball!;if(b!=null)Watch(Other(hitter));
        if(prop.BallSpeed>.5f){Watch(hitter);return;}
        var direction=KickDirection(hitter);float reach=ImportedChao.IsCrawling(hitter.Art) ? .39f : .32f;
        var goal=prop.Position-direction*(reach-.13f);var relative=hitter.Actor.Position-prop.Position;relative.Y=0;
        // Walk around the ball to its striking side, never straight through its sphere.
        if(relative.Dot(direction)>-.15f && relative.Length()<.85f)
        {var side=direction.Cross(Vector3.Up);if(relative.Dot(side)<0)side=-side;goal=prop.Position+side*.55f-direction*.55f;}
        float gap=Flat(prop.Position-hitter.Actor.Position);
        if(gap<=reach+.04f && gap>=.205f && relative.Normalized().Dot(direction)<-.65f)
        {Watch(hitter);windup=0;contact=false;Next(Phase.Hit);return;}
        var before=hitter.Actor.Position;
        if(!Walk(hitter,goal,dt)){LastFailure=walkers.GetValueOrDefault(hitter.Actor)?.Route.LastFailure ?? "No walker";RouteFailures++;Finish(false);return;}
        stalled=hitter.Actor.Position.DistanceTo(before)<.0001f ? stalled+dt : 0;
        if(stalled>7 || time>(ChaoWalkingPace.Crawls(hitter.Pet.Run) ? 54 : 28)){LastFailure=$"Approach stalled {stalled:0.0}s phase {time:0.0}s gap {gap:0.000} goal {goal} actor {hitter.Actor.Position}";RouteFailures++;Finish(false);}
    }
    private Vector3 KickDirection(ChaoIntroductions.Candidate hitter)
    {
        Vector3 direction;
        if(b==null)
        {
            if(soloDirection.LengthSquared()<.1f)
            {
                var home=playCenter-ball!.Position;home.Y=0;
                soloDirection=home.Length()>1.5f ? home.Normalized() : (ball.Position-hitter.Actor.Position).Rotated(Vector3.Up,((float)ChaoToyAutonomy.For(hitter.Pet).Random.NextDouble()*2-1)*.9f);
            }
            direction=soloDirection;
        }
        else direction=Other(hitter).Actor.Position-ball!.Position;
        direction.Y=0;
        if(direction.LengthSquared()<.01f)direction=hitter.Actor.Basis.Z;
        direction=direction.Normalized();
        var endpoint=ball!.Position+direction*.8f;
        if(!RollSpace(ball.Position,direction*.8f) || GardenArt.IsPondWater(endpoint) || !CanRoute(hitter.Actor,endpoint) || !ChaoGroundNavigation.CheckPoint(hitter.Actor,ball.Position-direction*.40f,NavigationContext.Garden,hitter.Actor.Position.Y).Ok)
        {
            foreach(float angle in new[]{.8f,-.8f,1.6f,-1.6f,Mathf.Pi})
            {var alternative=direction.Rotated(Vector3.Up,angle);if(RollSpace(ball.Position,alternative*.7f) && CanRoute(hitter.Actor,ball.Position+alternative*.7f) && !GardenArt.IsPondWater(ball.Position+alternative*.7f) && ChaoGroundNavigation.CheckPoint(hitter.Actor,ball.Position-alternative*.40f,NavigationContext.Garden,hitter.Actor.Position.Y).Ok){direction=alternative;break;}}
        }
        return direction;
    }
    // Keep autonomous pushes clear of the existing bed approach buffer as well as
    // its physical base; a toy must not strand itself against a resting platform.
    private static bool RollSpace(Vector3 from,Vector3 travel)=>
        Flat(from+travel*.5f-ChaoRest.Bed)>2.3f && Flat(from+travel-ChaoRest.Bed)>2.3f;
    private bool Walk(ChaoIntroductions.Candidate c,Vector3 goal,float dt)
    {
        if(!walkers.TryGetValue(c.Actor,out var w)){w=new();walkers[c.Actor]=w;}
        var aim=w.Route.Next(c.Actor,goal);var delta=aim-c.Actor.Position;delta.Y=0;
        if(b!=null)
        {
            var gap=Other(c).Actor.Position-c.Actor.Position;gap.Y=0;
            if(gap.Length()<.72f && delta.Dot(gap)>0)delta=gap.Cross(Vector3.Up)+delta*.2f;
        }
        // Ordinary Wander deliberately keeps a broad buffer around the bed. A toy can
        // lie just outside the physical bed but inside that buffer: use the same
        // ground/capsule segment check for the final metre instead of deadlocking.
        bool finalApproach=Flat(ball!.Position-c.Actor.Position)<1 && ChaoGroundNavigation.CheckSegment(c.Actor,c.Actor.Position,goal,NavigationContext.Garden)==GroundRejection.None;
        if(!finalApproach)delta=w.Route.Steer(c.Actor,delta,dt);
        delta=ChaoMotion.AvoidNeighbors(c.Actor,delta);
        var before=c.Actor.Position;bool moved=w.Motion.Step(c.Actor,delta,c.Pet,false,false,dt,false,out _);
        w.Gait+=dt*Mathf.Clamp(w.Motion.GroundSpeed*9,4,19);ImportedChao.MovePose(c.Art,w.Gait,moved,false,false,false,false,false);
        ImportedChao.Attend(c.Art,ball!.GlobalPosition+Vector3.Up*.115f,65);
        return w.Route.Track(c.Actor,aim,delta.LengthSquared()>.001f,dt)!=WanderStatus.Failed && !GardenArt.IsPondWater(c.Actor.Position);
    }
    private static bool CanRoute(CharacterBody3D actor,Vector3 point)=>
        ChaoGroundNavigation.CheckPoint(actor,point,NavigationContext.Garden,actor.Position.Y).Ok &&
        (ChaoGroundNavigation.CheckSegment(actor,actor.Position,point,NavigationContext.Garden)==GroundRejection.None || ChaoGroundNavigation.FindDetour(actor,actor.Position,point,NavigationContext.Garden)!=null);
    private void ReleasePeer()
    {
        if(b!=null && GodotObject.IsInstanceValid(b.Art)){ImportedChao.ClearBallReaction(b.Art);Orb(b)?.SetIdea(null,false);ImportedChao.PauseAfterAction(b.Art);}
        b=null;towardB=false;
    }
    private void Finish(bool successful)
    {
        if(successful && passes>=2 && a!=null && ball!=null)
        {
            ball.CompleteLearnedPlay();a.Pet.ObserveEvent(ChaoStateEvent.PlayFinished,"beach-ball");
            if(b!=null)
            {
                ChaoSocialPartnerScorer.CompleteShared("shared-ball",new[]{(a.Id,a.Pet),(b.Id,b.Pet)},contactSession);
                b.Pet.LearnedPreferences.Credit(LearnedItemGroup.Toy,"beach-ball",b.Pet.History.Seconds,contactSession+":peer");
                b.Pet.ObserveEvent(ChaoStateEvent.PlayFinished,"shared-ball");SharedCompleted++;
            }
            else{ball.CompleteSoloHabit();SoloCompleted++;}
        }
        Cancel();
    }
    private static bool Critical(PetState p)=>p.Energy<28 || p.Fullness<25 || !p.CanAct || p.Mood.Sleeping;
    private static bool Valid(ChaoIntroductions.Candidate c)=>GodotObject.IsInstanceValid(c.Actor) && c.Actor.IsInsideTree() && !c.Actor.IsQueuedForDeletion() && GodotObject.IsInstanceValid(c.Art) && c.Pet.CanAct;
    private static float Flat(Vector3 v)=>new Vector2(v.X,v.Z).Length();
    private void Watch(ChaoIntroductions.Candidate c){ImportedChao.MovePose(c.Art,0,false,false,false,false,false,false);ImportedChao.Attend(c.Art,ball!.GlobalPosition+Vector3.Up*.115f,65);}
    private static EmotionOrb? Orb(ChaoIntroductions.Candidate c)=>c.Art.GetNodeOrNull<EmotionOrb>("MoodOrb");
    private static void Face(ChaoIntroductions.Candidate c,Vector3 at,float dt){var delta=at-c.Actor.Position;c.Actor.Rotation=new(0,Mathf.LerpAngle(c.Actor.Rotation.Y,Mathf.Atan2(delta.X,delta.Z),1-Mathf.Exp(-10*dt)),0);}
    private void Next(Phase next){phase=next;time=0;if(next is Phase.Solo or Phase.Fetch)soloDirection=Vector3.Zero;}
}
