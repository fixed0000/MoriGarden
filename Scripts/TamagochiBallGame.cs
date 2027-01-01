using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The existing ball executor owns the ball and both leases. Only the current turn
// approaches; the other Tamagochi watches. The prop itself integrates real collision motion.
// Two variants, chosen once per session (TamagochiToyAutonomy.ChooseBallVariant):
//   Ground - kick the ball along the ground and chase it (Solo/Fetch → Hit → Toss watch);
//   Toss   - pick it up with both paws, toss it up (or lob it to the partner), watch, catch it
//            or let it fall and pick it up again (Pickup → Lift → Hold → Throw → Airborne → Catch).
// Thinking happens once: the opening decision (Consider). Later partner scans run at natural
// pauses (ball at rest, ball held) without interrupting the play or showing a thought.
internal sealed class TamagochiBallGame
{
    private readonly Func<PetState,bool> invitationInterest;
    private readonly BallVariant? forcedVariant;
    internal TamagochiBallGame(Func<PetState,bool>? invitationInterest=null,BallVariant? variant=null)
    {this.invitationInterest=invitationInterest ?? (p=>TamagochiToyAutonomy.For(p).WantsInvitation(p));forcedVariant=variant;}
    private enum Phase { Consider, Offer, Answer, Refuse, Solo, Fetch, Hit, Toss, Pickup, Lift, Hold, Throw, Airborne, Catch, Lower, Finish }
    private TamagochiIntroductions.Candidate? a,b;
    private ToyCar? ball;
    private Phase phase;
    private float time,total,duration,windup,stalled,invitationScan;
    private int passes;
    private bool towardB,contact,asked,decided,ending,endingSuccess;
    private Vector3 playCenter,soloDirection,motionFrom;
    private string contactSession="";
    private readonly TamagochiSocialReactions fallbackReception=new();
    private readonly Dictionary<CharacterBody3D,Walker> walkers=new();
    private sealed class Walker
    {
        internal readonly TamagochiMotion Motion=new();
        internal readonly TamagochiWander Route=new();
        internal float Gait;
    }
    internal bool Active=>a!=null;
    internal string Stage=>phase.ToString();
    // Decision, invitation, preparation, execution and watching are separate stages.
    internal string Activity=>phase switch
    {
        Phase.Consider=>"decision",Phase.Offer or Phase.Answer or Phase.Refuse=>"invitation",
        Phase.Solo or Phase.Fetch or Phase.Pickup or Phase.Lift=>"preparation",Phase.Hit or Phase.Throw=>"execution",
        Phase.Toss or Phase.Airborne or Phase.Catch or Phase.Hold=>"watching",_=>"ending"
    };
    internal BallVariant Variant {get;private set;}
    internal string? PartnerId=>b?.Id;
    internal int CompletedPasses=>passes;
    internal int SessionsStarted {get;private set;}
    internal int GroundSessions {get;private set;}
    internal int TossSessions {get;private set;}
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
    internal int Kicks {get;private set;}
    internal int Tosses {get;private set;}
    internal int Catches {get;private set;}
    internal int MissedCatches {get;private set;}
    internal int Pickups {get;private set;}
    internal int ConsiderEntries {get;private set;}
    // Entering the thinking stage again after the opening decision of the same session.
    internal int RepeatedThinking {get;private set;}
    internal int HitsByInitiator {get;private set;}
    internal int HitsByPartner {get;private set;}
    internal int AlternationErrors {get;private set;}
    private string lastHitter="";
    internal int RouteFailures {get;private set;}
    internal string LastFailure {get;private set;}="";
    public bool Uses(CharacterBody3D actor)=>a?.Actor==actor || b?.Actor==actor;
    private ResourceReservation? ballReservation;
    // One shared session from the solo start to the end: the partner joins and leaves it,
    // the initiator's action (and the ball lease it owns) keeps its identity throughout.
    private TamagochiSharedAction? session;
    private TamagochiSharedAction.Member? initiatorSeat,partnerSeat;
    internal Guid? SessionId=>session?.Id;
    private readonly Dictionary<Node3D,TamagochiGrip.Lease> gripLeases=new();
    private TamagochiGrip.Lease? ClaimGrip(Node3D art)
    {
        var grip=TamagochiGrip.For(art);
        if(gripLeases.TryGetValue(art,out var owned) && grip.Owns(owned))return owned;
        var action=ReferenceEquals(art,a?.Art) ? initiatorSeat?.Action : partnerSeat?.Action;
        var lease=grip.Claim(this,action:action);
        if(lease!=null)gripLeases[art]=lease;
        return lease;
    }
    private void ReleaseGrip(Node3D art)
    {
        if(gripLeases.Remove(art,out var lease))lease.Grip.Release(lease,art);
    }
    internal void CancelToy(ToyCar toy){if(ReferenceEquals(ball,toy))Cancel(TamagochiActionOutcome.Cancelled,"Player took the ball");}
    internal void RebindPlayer(CharacterBody3D actor,PetState state,Node3D art)
    {if(a?.Actor==actor)a=a with{Pet=state,Art=art};if(b?.Actor==actor)b=b with{Pet=state,Art=art};}
    public void Cancel(CharacterBody3D? actor=null)
    {
        if(actor!=null && !Uses(actor))return;
        // A partner leaving ends only its own participation; the initiator plays on alone.
        if(actor!=null && b?.Actor==actor && a?.Actor!=actor){ReleasePeer(TamagochiActionOutcome.Cancelled,"Partner left the ball game");Resume();return;}
        Cancel(TamagochiActionOutcome.Cancelled,"Ball play interrupted");
    }
    // Unified cancel from a participant's action owner (player pickup, command, zone, model, deletion).
    private void CancelMember(TamagochiSharedAction.Member member,TamagochiActionOutcome outcome,string reason)
    {
        if(ReferenceEquals(member,partnerSeat)){ReleasePeer(outcome,reason);if(a!=null)Resume();return;}
        if(ReferenceEquals(member,initiatorSeat))Cancel(outcome,reason);
    }
    private void Cancel(TamagochiActionOutcome outcome,string reason)
    {
        bool ballValid=ball!=null && GodotObject.IsInstanceValid(ball) &&
            (ball.PlayReservation==null || ReferenceEquals(ball.PlayReservation,ballReservation));
        if(ballValid)ball!.AwaitCatch(null,null);
        foreach(var member in new[]{a,b})if(member!=null)
        {
            TamagochiDecisionEngine.CancelThought(member.Pet,this,"Ball play interrupted");
            // Interrupted with the ball in the paws: it leaves them and falls under its own physics.
            if(ballValid && GodotObject.IsInstanceValid(member.Actor))ball!.DropBall(member.Actor);
            if(GodotObject.IsInstanceValid(member.Art))
            {ReleaseGrip(member.Art);ImportedTamagochi.ClearBallReaction(member.Art);TamagochiThought.Clear(member.Art,member.Pet,this);ImportedTamagochi.PauseAfterAction(member.Art);}
        }
        if(ballValid){ball!.SetBallBodies(Array.Empty<(CharacterBody3D,Node3D)>());ball.BallManaged=false;ball.FinishBall();}
        gripLeases.Clear();
        a=b=null;ball=null;ballReservation=null;walkers.Clear();
        var ended=session;session=null;initiatorSeat=partnerSeat=null;
        ended?.Finish(outcome,reason);
    }
    public void Advance(float dt,PetState owner,IReadOnlyList<TamagochiIntroductions.Candidate> all,
        IReadOnlyList<TamagochiIntroductions.Candidate> available,IEnumerable<ToyCar> toys,Action<TamagochiIntroductions.Candidate>? reserve=null,TamagochiSocialReactions? reception=null)
    {
        socialRoot=owner;
        if(dt<=0)return;
        if(a==null)
        {
            ball=toys.FirstOrDefault(t=>t.IsBeachBall && t.PlayActor!=null);
            if(ball==null)return;
            a=all.FirstOrDefault(c=>c.Actor==ball.PlayActor);
            if(a==null){ball.FinishBall();ball=null;return;}
            ballReservation=ball.PlayReservation;
            // Forced variants belong to scripted fixtures. Ordinary sessions
            // must fit at least one execution method before acquiring the ball.
            bool groundRoom=forcedVariant.HasValue || GroundRoom(a);
            bool tossRoom=forcedVariant.HasValue || TossRoom(a);
            var variant=forcedVariant ?? TamagochiToyAutonomy.For(a.Pet).ChooseBallVariant(a.Pet,groundRoom,tossRoom);
            if(variant==null)
            {
                LastFailure="No physically available ball variant";
                Cancel(TamagochiActionOutcome.StartFailed,LastFailure);
                return;
            }
            Variant=variant.Value;
            if(!OpenSession(out var refusal)){LastFailure=refusal;Cancel(TamagochiActionOutcome.StartFailed,refusal);return;}
            var transferred=ballReservation is not {} prior ? null : initiatorSeat is {} holder
                ? ball.AdoptPlayback(prior,holder.Slot,holder.Action,nameof(TamagochiBallGame)) : ball.TransferPlayback(prior,nameof(TamagochiBallGame));
            if(transferred==null){Cancel(TamagochiActionOutcome.StartFailed,"Ball reservation could not be handed to the game");return;}
            ballReservation=transferred;
            if(session!=null && !session.Confirm(TamagochiActionPhase.Approaching,Phase.Consider.ToString()))
            {session=null;initiatorSeat=null;LastFailure="Shared start was not confirmed";Cancel(TamagochiActionOutcome.StartFailed,LastFailure);return;}
            ball.BallManaged=true;playCenter=ball.Position;soloDirection=Vector3.Zero;SessionsStarted++;total=time=windup=stalled=0;invitationScan=4;passes=0;HitsByInitiator=HitsByPartner=0;lastHitter="";towardB=false;contact=asked=decided=ending=endingSuccess=false;
            duration=TamagochiToyAutonomy.BallDuration(a.Pet);contactSession=Guid.NewGuid().ToString("N");
            if(Variant==BallVariant.Toss){TossSessions++;ImportedTamagochi.MovePose(a.Art,0,false,false,false,false,false,false);ToyCar.GroundStand(a.Actor,a.Art);}else GroundSessions++;
            TamagochiDecisionEngine.BeginThought(a.Pet,this,TamagochiDecisionEngine.Deliberate(a.Pet,new(
                "ball","Consider opening play",.16f,.84f,0,.12f,.08f,groundRoom && tossRoom && !forcedVariant.HasValue ? 2 : 1)));
            Next(Phase.Consider);
        }
        if(!Valid(a) || ball==null || !GodotObject.IsInstanceValid(ball) || ball.PlayActor!=a.Actor ||
            !ReferenceEquals(ball.PlayReservation,ballReservation) || !all.Any(c=>c.Actor==a.Actor))
        {Cancel(TamagochiActionOutcome.Cancelled,"Ball, its reservation or the player became unavailable");return;}
        if(b!=null && (!Valid(b) || !all.Any(c=>c.Actor==b.Actor))){ReleasePeer(TamagochiActionOutcome.Cancelled,"Partner became unavailable");Resume();}
        total+=dt;time+=dt;
        if(Variant==BallVariant.Toss)ball.SetBallBodies(b==null ? new[]{(a.Actor,a.Art)} : new[]{(a.Actor,a.Art),(b.Actor,b.Art)});
        if(Critical(a.Pet) || b!=null && phase is not (Phase.Offer or Phase.Refuse) && Critical(b.Pet))
        {Finish(false,TamagochiActionOutcome.Interrupted,"Urgent need during ball play");return;}
        if(GardenArt.IsPondWater(ball.Position) || total>100)
        {Finish(false,TamagochiActionOutcome.ExecutionFailed,total>100 ? "Ball play exceeded its time limit" : "Ball rolled into the pond");return;}
        if(!ending && (total>=duration && passes>=(b==null ? 2 : 4) || a.Pet.Fun>=98 || b?.Pet.Fun>=98 || total>duration+25))
        {ending=true;endingSuccess=passes>=2;}
        if(ending && Variant==BallVariant.Ground){Finish(endingSuccess);return;}
        if(ending && phase is not (Phase.Airborne or Phase.Lower or Phase.Catch or Phase.Lift))
        {
            // The ball is put down rather than left in the air or in the paws.
            if(Holder()!=null){motionFrom=ball.BallCentre;Next(Phase.Lower);}
            else{Finish(endingSuccess);return;}
        }
        var policy=reception ?? fallbackReception;policy.Clock(owner.GardenSeconds);
        switch(phase)
        {
            case Phase.Consider:
                Watch(a);
                bool openingReady=TamagochiDecisionEngine.AdvanceThought(a.Pet,this,dt);
                if(!TamagochiDecisionEngine.ForeignThought(a.Pet,this))Orb(a)?.SetThinking(!openingReady);
                // Keep the established opening observation of the ball independent
                // from the choice. No thought pose or question mark after resolution.
                if(!openingReady || time<1.2f)return;
                decided=true;
                if(!asked && ScanForPartner(owner,available,policy,reserve))return;
                Resume();break;
            case Phase.Offer:
                Present(a);Watch(b!);Face(a,b!.Actor.Position,dt);Face(b,a.Actor.Position,dt);
                if(!Holds(a))ImportedTamagochi.ReceivePose(a.Art,.8f);
                ImportedTamagochi.Attend(a.Art,this,b.Actor.Position+Vector3.Up*.25f,70);
                if(time-dt<=0)TamagochiSounds.Play(a.Art,"voice");
                bool answered=TamagochiDecisionEngine.AdvanceThought(b.Pet,this,dt);
                if(!TamagochiDecisionEngine.ForeignThought(b.Pet,this))Orb(b)?.SetThinking(!answered);
                if(time>=1.6f && answered)
                {
                    TamagochiThought.Clear(b.Art,b.Pet,this);
                    Next(acceptedInvitation ? Phase.Answer : Phase.Refuse);
                }
                break;
            case Phase.Answer:
                Present(a);Watch(b!);ImportedTamagochi.ReceivePose(b!.Art,.62f);Orb(b)?.SetIdea(this,"",true);
                if(b.Art.FindChild("HeadPivot",true,false) is Node3D head)head.Rotation=new(Mathf.Sin(time*9)*.18f,0,0);
                if(time-dt<=0)
                {
                    // Consent: the partner's own action starts now. The ball lease already belongs
                    // to the session through the initiator's action, so nothing is re-reserved.
                    // A consent that can no longer start the partner's action ends only the invitation.
                    if(partnerSeat!=null && session!=null && !session.Accept(partnerSeat,TamagochiActionPhase.Approaching,Phase.Answer.ToString()))
                    {partnerSeat=null;ReleasePeer(TamagochiActionOutcome.StartFailed,"Partner could not start after consenting");Resume();break;}
                    Accepted++;partnerJoined=true;TamagochiSounds.Play(b.Art,"voice");
                }
                if(time>=1.0f){duration=Mathf.Min(78,Mathf.Max(45,duration*2));if(Variant==BallVariant.Ground)Next(Phase.Fetch);else Resume();}break;
            case Phase.Refuse:
                Present(a);
                var refuser=b!.Art;
                using(var pose=ImportedTamagochi.Authorize(refuser,this,TamagochiPoseKind.Distress,()=>phase==Phase.Refuse && b?.Art==refuser,"Ball refusal"))
                    if(pose.Granted)ImportedTamagochi.BallReaction(refuser,time,false,true,false);Face(b,b.Actor.Position+(b.Actor.Position-a.Actor.Position),dt);
                if(time-dt<=0){Refused++;TamagochiSounds.Play(b.Art,"voice");}
                if(time>=1.2f){ReleasePeer(TamagochiActionOutcome.Declined,"Declined the ball invitation");Resume();}break;
            case Phase.Solo:
                // Natural pause: the ball lies still before the next approach. Scanning for a
                // partner here never interrupts the play or brings the thinking stage back.
                if(time-dt<=0 && PauseScan(owner,available,policy,reserve))break;
                StepTurn(dt);break;
            case Phase.Fetch:
                StepTurn(dt);break;
            case Phase.Hit:
                var hitter=Turn;
                if(b!=null)Watch(hitter.Actor==a.Actor ? b : a);
                Face(hitter,ball.Position,dt);windup+=dt;
                ImportedTamagochi.BallHitPose(hitter.Art,ball.GlobalPosition+Vector3.Up*.115f-KickDirection(hitter)*.105f,Mathf.Clamp(windup/.38f,0,1));
                hitter.Art.Position+=hitter.Actor.Basis.Inverse()*KickDirection(hitter)*(.045f*Mathf.Sin(Mathf.Clamp(windup/.38f,0,1)*Mathf.Pi));
                if(!contact && windup>=.20f)
                {
                    var direction=KickDirection(hitter);
                    float travel=b==null ? .65f+.003f*(hitter.Pet.Personality?.Energetic ?? 0) : Mathf.Max(.30f,Flat(Other(hitter).Actor.Position-ball.Position)-.38f);
                    contact=ball.PushBall(hitter.Actor,direction,travel*1.35f);
                    if(!contact){Next(b==null ? Phase.Solo : Phase.Fetch);break;}
                    Kicks++;Credit(hitter);
                }
                if(windup>=.4f){towardB=b!=null && !towardB;Next(Phase.Toss);}break;
            case Phase.Toss:
                Watch(a);if(b!=null)Watch(b);
                // A receiver watches the roll before approaching; stop it at body-contact distance.
                if(b!=null && Flat(ball.Position-Turn.Actor.Position)<.34f)ball.StopRolling();
                if(time>=.7f && ball.BallSpeed<.32f){Next(b==null ? Phase.Solo : Phase.Fetch);}
                else if(time>3.2f)Next(b==null ? Phase.Solo : Phase.Fetch);
                break;
            case Phase.Pickup: StepPickup(dt);break;
            case Phase.Lift:
            {
                // Lift: the ball rises with the paws from where it was touched to the carry hold.
                var holder=Turn;if(b!=null)Watch(Other(holder));
                float k=Mathf.SmoothStep(0,1,Mathf.Clamp(time/TamagochiGrip.LiftSeconds,0,1));
                HoldPose(holder,Carried(motionFrom,ToyCar.HoldCentre(holder.Actor,holder.Art,false),k,verticalFirst:true),ToyCar.BallPickLean*(1-k));
                if(k>=1){Pickups++;Next(Phase.Hold);}
                break;
            }
            case Phase.Hold:
            {
                var holder=Turn;if(b!=null){Watch(Other(holder));Face(holder,Other(holder).Actor.Position,dt);Face(Other(holder),holder.Actor.Position,dt);}
                HoldPose(holder,ToyCar.HoldCentre(holder.Actor,holder.Art,false),0);
                if(time-dt<=0 && PauseScan(owner,available,policy,reserve))break;
                if(b!=null && Flat(Other(holder).Actor.Position-holder.Actor.Position)>2.6f)
                {
                    // Too far for a lob: carry the ball toward the partner (legs walk, paws keep holding).
                    if(!Walk(holder,Other(holder).Actor.Position,dt)){Fail(holder);return;}
                    HoldPose(holder,ToyCar.HoldCentre(holder.Actor,holder.Art,false),0,walking:true);
                    if(time>20)Fail(holder);
                    break;
                }
                // A pass is thrown only once both face each other, so it arrives in front of the catcher.
                if(time>=(b==null ? .45f : .7f) && (b==null || Facing(holder,Other(holder)) && Facing(Other(holder),holder))){motionFrom=ball.BallCentre;Next(Phase.Throw);}
                break;
            }
            case Phase.Throw: StepThrow(dt);break;
            case Phase.Airborne: StepAirborne(dt);break;
            case Phase.Catch:
            {
                // The catch is absorbed: the ball eases from where the paws closed to the carry hold.
                var holder=Holder() ?? Turn;if(b!=null)Watch(Other(holder));
                float k=Mathf.SmoothStep(0,1,Mathf.Clamp(time/.3f,0,1));
                HoldPose(holder,motionFrom.Lerp(ToyCar.HoldCentre(holder.Actor,holder.Art,false),k),0);
                if(k>=1)Next(Phase.Hold);
                break;
            }
            case Phase.Lower:
            {
                var holder=Holder();
                if(holder==null){Finish(endingSuccess);return;}
                if(b!=null)Watch(Other(holder));
                float k=Mathf.SmoothStep(0,1,Mathf.Clamp(time/TamagochiGrip.LowerSeconds,0,1));
                var down=ToyCar.GroundCentre(holder.Actor,holder.Art,FloorAt(holder.Actor,holder.Actor.Position+holder.Actor.GlobalBasis.Z*.25f)+.001f,further:.015f);
                HoldPose(holder,Carried(motionFrom,down,k,verticalFirst:false),0);
                if(k>=1){ball.ReleaseBall(holder.Actor,Vector3.Zero,contact:false);Finish(endingSuccess);return;}
                break;
            }
            case Phase.Finish: Finish(true);break;
        }
    }
    private bool acceptedInvitation;
    // Set only by the partner's consent; an unanswered or refused invitee never shares the result.
    private bool partnerJoined;
    private TamagochiIntroductions.Candidate Turn=>towardB && b!=null ? b : a!;
    private TamagochiIntroductions.Candidate Other(TamagochiIntroductions.Candidate c)=>c.Actor==a!.Actor ? b! : a;
    private TamagochiIntroductions.Candidate? Holder()=>ball?.BallHolder is {} h ? (a?.Actor==h ? a : b?.Actor==h ? b : null) : null;
    private bool Holds(TamagochiIntroductions.Candidate c)=>ball?.BallHolder==c.Actor;
    // Continue the chosen variant from wherever the ball is.
    private void Resume()
    {
        if(Variant==BallVariant.Ground){Next(b==null ? Phase.Solo : Phase.Fetch);return;}
        var holder=Holder();
        if(holder!=null){towardB=b!=null && holder.Actor==b.Actor;Next(Phase.Hold);}
        else Next(Phase.Pickup);
    }
    private void Credit(TamagochiIntroductions.Candidate hitter)
    {
        // One reward per physical contact that sends the ball (a kick or a release); grabs,
        // catches and bounces add nothing.
        if(b!=null && lastHitter==hitter.Id)AlternationErrors++;lastHitter=hitter.Id;
        if(hitter.Actor==a!.Actor)HitsByInitiator++;else HitsByPartner++;
        PhysicalHits++;passes++;hitter.Pet.EnjoyPlay(3,"ball hit");
        if(b!=null)
        {
            Other(hitter).Pet.EnjoyPlay(1,"ball partner hit");
            a.Pet.ObserveEvent(TamagochiStateEvent.PositiveSocial,"shared-ball",contactSession+":"+passes);
            b.Pet.ObserveEvent(TamagochiStateEvent.PositiveSocial,"shared-ball",contactSession+":"+passes);
        }
    }
    // Opening decision and natural-pause scans share one rule set (rate limits, consent).
    private bool ScanForPartner(PetState owner,IReadOnlyList<TamagochiIntroductions.Candidate> available,TamagochiSocialReactions policy,Action<TamagochiIntroductions.Candidate>? reserve)
    {
        InvitationScans++;FreePeersSeen+=available.Count;
        var inviter=a!;
        var peers=available.Where(c=>c.Actor!=inviter.Actor && Valid(c) && !Critical(c.Pet) && c.Pet.Fun<95 &&
            c.Actor.Position.DistanceTo(inviter.Actor.Position)<7 && Math.Abs(c.Actor.Position.Y-inviter.Actor.Position.Y)<.2f &&
            policy.CanInvite(owner,inviter.Id,c.Id) && CanRoute(inviter.Actor,c.Actor.Position) &&
            (Variant==BallVariant.Ground || !Crawler(inviter) && !Crawler(c) && !float.IsNaN(ToyCar.GroundStand(c.Actor,c.Art)))).ToArray();
        EligiblePeersSeen+=peers.Length;
        if(peers.Length==0 || !invitationInterest(inviter.Pet))return false;
        InterestedScans++;
        string? id=inviter.Pet.SocialSelection.Select(owner,inviter.Id,inviter.Pet,peers.Select(c=>new SocialPartnerCandidate(c.Id,c.Actor.Position.DistanceTo(inviter.Actor.Position))),"Ball");
        var peer=peers.FirstOrDefault(c=>c.Id==id);
        if(peer==null)return false;
        asked=true;
        // Decide while the receiver is actually free, before acquiring its lease.
        var answer=policy.Invite(owner,inviter.Id,inviter.Pet,peer.Id,peer.Pet,true,true,TamagochiToyAutonomy.For(inviter.Pet).Random,TamagochiToyAutonomy.For(peer.Pet).Random,peer.Pet.GardenActivity?.MinimumRemaining>0 ? .7f : 1,true);
        LastInvitationReason=policy.LastReception?.Reason ?? "No reception";
        if(!policy.RecipientResponded)return false;
        // The answer is known; the invited Tamagochi joins the existing session as an unconfirmed
        // participant before the invitation is shown. Availability is checked again here.
        if(session!=null)
        {
            partnerSeat=TamagochiSharedGarden.Seat(peer,TamagochiSharedRole.Invited,inviter.Id,consented:false) is {} seat ? session.TryJoin(seat,"Invited to ball play") : null;
            if(partnerSeat==null){LastInvitationReason="Partner became unavailable after the answer";return false;}
        }
        Invitations++;TamagochiToyAutonomy.For(inviter.Pet).Asked(inviter.Pet);
        b=peer;acceptedInvitation=answer!=null;partnerJoined=false;if(session==null)reserve?.Invoke(peer);towardB=false;
        bool known=owner.SocialLink(peer.Id,inviter.Id)?.Met==true;
        TamagochiDecisionEngine.BeginThought(peer.Pet,this,TamagochiDecisionEngine.Deliberate(peer.Pet,new(
            "ball invitation","Consider social invitation",known ? .18f : .72f,known ? .82f : .28f,
            peer.Pet.History.PartnerBias(inviter.Id),.22f,.15f,2)));
        Next(Phase.Offer);
        return true;
    }
    private bool PauseScan(PetState owner,IReadOnlyList<TamagochiIntroductions.Candidate> available,TamagochiSocialReactions policy,Action<TamagochiIntroductions.Candidate>? reserve)
    {
        if(asked || b!=null || ending || passes==0 || total<invitationScan)return false;
        invitationScan=total+4;
        return ScanForPartner(owner,available,policy,reserve);
    }
    private void StepTurn(float dt)
    {
        var hitter=Turn;var prop=ball!;if(b!=null)Watch(Other(hitter));
        if(prop.BallSpeed>.5f){Watch(hitter);return;}
        var direction=KickDirection(hitter);float reach=ImportedTamagochi.IsCrawling(hitter.Art) ? .39f : .32f;
        var goal=prop.Position-direction*(reach-.13f);var relative=hitter.Actor.Position-prop.Position;relative.Y=0;
        // Walk around the ball to its striking side, never straight through its sphere.
        if(relative.Dot(direction)>-.15f && relative.Length()<.85f)
        {var side=direction.Cross(Vector3.Up);if(relative.Dot(side)<0)side=-side;goal=prop.Position+side*.55f-direction*.55f;}
        float gap=Flat(prop.Position-hitter.Actor.Position);
        if(gap<=reach+.04f && gap>=.205f && relative.Normalized().Dot(direction)<-.65f)
        {Watch(hitter);windup=0;contact=false;Next(Phase.Hit);return;}
        var before=hitter.Actor.Position;
        if(!Walk(hitter,goal,dt)){Fail(hitter);return;}
        stalled=hitter.Actor.Position.DistanceTo(before)<.0001f ? stalled+dt : 0;
        if(stalled>7 || time>(TamagochiWalkingPace.Crawls(hitter.Pet.Run) ? 54 : 28)){LastFailure=$"Approach stalled {stalled:0.0}s phase {time:0.0}s gap {gap:0.000} goal {goal} actor {hitter.Actor.Position}";RouteFailures++;Finish(false,TamagochiActionOutcome.ExecutionFailed,"Approach stalled");}
    }
    // Toss variant pickup: approach (walk), Prepare (bend, paws open), Reach (paws to the
    // contacts), contact and grab. The ball stays where its own physics left it until then.
    private void StepPickup(float dt)
    {
        var picker=Turn;var prop=ball!;if(b!=null)Watch(Other(picker));
        var grip=TamagochiGrip.For(picker.Art);
        var toward=prop.Position-picker.Actor.Position;toward.Y=0;
        float fit=ToyCar.GroundStand(picker.Actor,picker.Art);
        if(float.IsNaN(fit)){LastFailure="Body cannot hold the ball";RouteFailures++;Finish(false,TamagochiActionOutcome.ExecutionFailed,LastFailure);return;}
        float stand=fit*ToyCar.BodySize(picker.Art).Z;
        // Reach only for a ball at rest; if it rolls on (or toward the body) while the paws come
        // down, let go of the pose and come round again rather than pulling it in.
        if(prop.State!=ToyCar.BallState.Free)
        {
            if(grip.IsOwner(this))ReleaseGrip(picker.Art);
            Watch(picker);if(time>12)Fail(picker);return;
        }
        if(grip.IsOwner(this) && Mathf.Abs(toward.Length()-stand)>.02f)ReleaseGrip(picker.Art);
        if(!grip.IsOwner(this))
        {
            var spot=prop.Position-(toward.LengthSquared()>1e-4f ? toward.Normalized() : picker.Actor.GlobalBasis.Z)*stand;
            spot.Y=picker.Actor.Position.Y;
            if(Flat(spot-picker.Actor.Position)>.012f)
            {
                var before=picker.Actor.Position;
                float off=toward.Length()-stand;
                if(Mathf.Abs(off)<.35f)
                {
                    // Last steps: short, slow steps along the line to the ball (back a little if
                    // too close), facing it; the ordinary walker stops about 16 cm short of its aim.
                    Face(picker,prop.Position,dt*3);
                    float step=Mathf.Sign(off)*Mathf.Min(Mathf.Abs(off),dt*.22f);
                    picker.Actor.MoveAndCollide(toward.Normalized()*step);
                    if(!walkers.TryGetValue(picker.Actor,out var w)){w=new();walkers[picker.Actor]=w;}
                    w.Gait+=dt*6;ImportedTamagochi.MovePose(picker.Art,w.Gait,true,false,false,false,false,false,backwards:off<0);
                    LookAtBall(picker,65);
                }
                else if(!Walk(picker,spot,dt)){Fail(picker);return;}
                stalled=picker.Actor.Position.DistanceTo(before)<.0001f ? stalled+dt : 0;
                if(stalled>7 || time>(TamagochiWalkingPace.Crawls(picker.Pet.Run) ? 54 : 28)){LastFailure=$"Pickup approach stalled {stalled:0.0}s phase {time:0.0}s stand {stand:0.000} ball {toward.Length():0.000} spot {Flat(spot-picker.Actor.Position):0.000} grip {grip.Stage} releases {grip.Releases}";RouteFailures++;Finish(false,TamagochiActionOutcome.ExecutionFailed,"Pickup approach stalled");}
                return;
            }
            if(ClaimGrip(picker.Art)==null){Fail(picker);return;}
            ImportedTamagochi.StandForAction(picker.Art);
        }
        if(!gripLeases.TryGetValue(picker.Art,out var lease) || !grip.Owns(lease))return;
        Face(picker,prop.Position,dt*3);grip.Tick(lease,dt);
        var centre=prop.BallCentre;var (left,right)=ToyCar.HoldContacts(picker.Actor,picker.Art,centre);
        if(grip.Stage==TamagochiGrip.Phase.Prepare)
        {
            float k=Mathf.SmoothStep(0,1,Mathf.Clamp(grip.StageTime/TamagochiGrip.PrepareSeconds,0,1));
            TamagochiGrip.Bend(picker.Art,ToyCar.BallPickLean*k,centre,lease);TamagochiGrip.TwoPaws(picker.Art,left,right,.45f*k,lease);
            if(k>=1)grip.Enter(lease,TamagochiGrip.Phase.Reach);
            return;
        }
        float reach=Mathf.SmoothStep(0,1,Mathf.Clamp(grip.StageTime/TamagochiGrip.ReachSeconds,0,1));
        TamagochiGrip.Bend(picker.Art,ToyCar.BallPickLean,centre,lease);TamagochiGrip.TwoPaws(picker.Art,left,right,.45f+.55f*reach,lease);
        if(reach<1)return;
        if(prop.GrabBall(picker.Actor,picker.Art)){grip.Enter(lease,TamagochiGrip.Phase.Lift);motionFrom=centre;Next(Phase.Lift);return;}
        // Not quite within the paws: let go of the pose and step again (never pull the ball over).
        LastFailure=$"Paws short by {TamagochiGrip.Shortfall(picker.Art,left,right):0.000}";
        ReleaseGrip(picker.Art);
        if(time>(TamagochiWalkingPace.Crawls(picker.Pet.Run) ? 54 : 28)){LastFailure="Ball out of paw reach";RouteFailures++;Finish(false,TamagochiActionOutcome.ExecutionFailed,LastFailure);}
    }
    // The ball's centre is carried by the paws; the paws are placed on the contacts of that centre.
    private void HoldPose(TamagochiIntroductions.Candidate holder,Vector3 centre,float lean,bool walking=false)
    {
        if(!ImportedTamagochi.CanResetGripPose(holder.Art))return;
        if(ClaimGrip(holder.Art) is not {} lease)return;
        lease.Grip.Enter(lease,TamagochiGrip.Phase.Hold);
        if(!walking){ImportedTamagochi.MovePose(holder.Art,0,false,false,false,false,false,false);holder.Art.Rotation=new(lean,0,0);}
        if(!ball!.CarryBall(holder.Actor,centre))return;
        var (left,right)=ToyCar.HoldContacts(holder.Actor,holder.Art,centre);
        TamagochiGrip.TwoPaws(holder.Art,left,right,1,lease);TamagochiGrip.Look(holder.Art,this,centre,70);
    }
    // Windup and release. Solo: straight up, a little in front. Shared: a lob to the partner's paws.
    private void StepThrow(float dt)
    {
        var thrower=Turn;var prop=ball!;if(b!=null){Watch(Other(thrower));Face(thrower,Other(thrower).Actor.Position,dt);}
        float u=Mathf.Clamp(time/.42f,0,1);
        var carry=ToyCar.HoldCentre(thrower.Actor,thrower.Art,false);var raised=ToyCar.HoldCentre(thrower.Actor,thrower.Art,true);
        // A short dip, then the paws swing up to the top of their reach where the ball leaves them.
        float swing=u<.35f ? 0 : Mathf.SmoothStep(0,1,(u-.35f)/.65f);float dip=u<.35f ? Mathf.Sin(u/.35f*Mathf.Pi) : 0;
        HoldPose(thrower,carry.Lerp(raised,swing)+Vector3.Down*.015f*dip,-.06f*swing);
        if(u<1)return;
        var random=TamagochiToyAutonomy.For(thrower.Pet).Random;
        var catcher=b==null ? thrower : Other(thrower);
        // Accuracy uses the existing ball skill of the one who must catch (clumsy, low activity).
        bool wide=random.NextDouble()<PetState.BallMissChance(catcher.Pet);
        float energy=.25f+.0012f*(thrower.Pet.Personality?.Energetic ?? 0);
        Vector3 velocity;
        if(b==null)
        {
            var aside=thrower.Actor.GlobalBasis.X*(random.NextDouble()<.5 ? -1 : 1);
            float up=Mathf.Sqrt(2*12*Mathf.Clamp(energy,.16f,.4f));
            // A good throw comes down where the paws hold it with ease, a little nearer than where it left them: the arms of
            // an ordinary body are shorter than those of a runner.
            var home=ToyCar.HoldCentre(thrower.Actor,thrower.Art,true)-thrower.Actor.GlobalBasis.Z*.008f-prop.BallCentre;home.Y=0;
            var drift=wide ? (aside*.55f+thrower.Actor.GlobalBasis.Z*.35f)*(float)(.8+.4*random.NextDouble()) : home*(12/(2*up));
            velocity=Vector3.Up*up+drift;
        }
        else
        {
            var target=ToyCar.HoldCentre(catcher.Actor,catcher.Art,true);
            // Wide: lands beside the catcher, clear of its body, and has to be picked up.
            if(wide)target+=catcher.Actor.GlobalBasis.X*(random.NextDouble()<.5 ? -.4f : .4f)+catcher.Actor.GlobalBasis.Z*.15f;
            velocity=Lob(prop.BallCentre,target,Mathf.Clamp(energy+.1f,.2f,.5f));
        }
        if(!prop.ReleaseBall(thrower.Actor,velocity)){Fail(thrower);return;}
        Tosses++;Credit(thrower);
        if(b!=null){towardB=!towardB;ReleaseGrip(thrower.Art);}
        // The catcher's paws wait at the top of their reach; they close when the ball is there.
        var ready=catcher;
        prop.AwaitCatch(ready.Actor,c=>c.Y<=ToyCar.HoldCentre(ready.Actor,ready.Art,true).Y+.004f && ToyCar.PawsReach(ready.Actor,ready.Art,c));
        Next(Phase.Airborne);
    }
    // Paws move the ball along an L-shaped path so it never sweeps under the chin: lifted first
    // and then drawn in when picking up, moved out first and then lowered when putting down.
    private static Vector3 Carried(Vector3 from,Vector3 to,float k,bool verticalFirst)
    {
        float up=Mathf.SmoothStep(0,1,Mathf.Clamp(verticalFirst ? k*2 : k*2-1,0,1)),across=Mathf.SmoothStep(0,1,Mathf.Clamp(verticalFirst ? k*2-1 : k*2,0,1));
        var flat=from.Lerp(to,across);flat.Y=Mathf.Lerp(from.Y,to.Y,up);return flat;
    }
    private static Vector3 Lob(Vector3 from,Vector3 to,float rise)
    {
        const float g=12;float apex=Mathf.Max(from.Y,to.Y)+rise;
        float up=Mathf.Sqrt(2*g*(apex-from.Y)),tUp=up/g,tDown=Mathf.Sqrt(2*(apex-to.Y)/g);
        var flat=to-from;flat.Y=0;
        return flat/(tUp+tDown)+Vector3.Up*up;
    }
    private void StepAirborne(float dt)
    {
        var prop=ball!;var catcher=Turn;
        if(b!=null)Watch(Other(catcher));
        var holder=Holder();
        if(holder!=null)
        {
            // Caught: the paws closed on the ball within their reach.
            Catches++;motionFrom=prop.BallCentre;towardB=b!=null && holder.Actor==b.Actor;Next(Phase.Catch);
            HoldPose(holder,motionFrom,0);return;
        }
        if(prop.State==ToyCar.BallState.Tossed && prop.AwaitingCatch && time<4)
        {
            // Ready: paws up at the top of their reach, eyes on the ball (no pulling it in).
            if(ClaimGrip(catcher.Art) is {} lease)
            {
                lease.Grip.Enter(lease,TamagochiGrip.Phase.Reach);ImportedTamagochi.StandForAction(catcher.Art);
                var raised=ToyCar.HoldCentre(catcher.Actor,catcher.Art,true);var (l,r)=ToyCar.HoldContacts(catcher.Actor,catcher.Art,raised);
                ImportedTamagochi.MovePose(catcher.Art,0,false,false,false,false,false,false);catcher.Art.Rotation=new(-.05f,0,0);
                TamagochiGrip.TwoPaws(catcher.Art,l,r,Mathf.Clamp(time/.18f,.35f,1),lease);
            }
            ImportedTamagochi.Attend(catcher.Art,this,prop.BallCentre,80);
            // Missed once it falls below the paws: it goes on bouncing by itself.
            if(prop.BallVelocity.Y<0 && prop.BallCentre.Y<ToyCar.HoldCentre(catcher.Actor,catcher.Art,false).Y-.06f)
            {prop.AwaitCatch(null,null);MissedCatches++;ReleaseGrip(catcher.Art);}
            return;
        }
        if(prop.AwaitingCatch){prop.AwaitCatch(null,null);MissedCatches++;}
        if(TamagochiGrip.OwnedBy(catcher.Art,this))ReleaseGrip(catcher.Art);
        Watch(catcher);
        if(prop.State==ToyCar.BallState.Free || prop.State!=ToyCar.BallState.Tossed && prop.BallSpeed<.12f && prop.BallOnGround || time>6)Next(Phase.Pickup);
    }
    private void Fail(TamagochiIntroductions.Candidate c)
    {
        LastFailure=walkers.GetValueOrDefault(c.Actor)?.Route.LastFailure ?? LastFailure;RouteFailures++;Finish(false,TamagochiActionOutcome.ExecutionFailed,"Route failed: "+LastFailure);
    }
    private Vector3 KickDirection(TamagochiIntroductions.Candidate hitter)
    {
        Vector3 direction;
        if(b==null)
        {
            if(soloDirection.LengthSquared()<.1f)
            {
                var home=playCenter-ball!.Position;home.Y=0;
                soloDirection=home.Length()>1.5f ? home.Normalized() : (ball.Position-hitter.Actor.Position).Rotated(Vector3.Up,((float)TamagochiToyAutonomy.For(hitter.Pet).Random.NextDouble()*2-1)*.9f);
            }
            direction=soloDirection;
        }
        else direction=Other(hitter).Actor.Position-ball!.Position;
        direction.Y=0;
        if(direction.LengthSquared()<.01f)direction=hitter.Actor.Basis.Z;
        direction=direction.Normalized();
        var endpoint=ball!.Position+direction*.8f;
        if(!RollSpace(ball.Position,direction*.8f) || GardenArt.IsPondWater(endpoint) || !CanRoute(hitter.Actor,endpoint) || !TamagochiGroundNavigation.CheckPoint(hitter.Actor,ball.Position-direction*.40f,NavigationContext.Garden,hitter.Actor.Position.Y).Ok)
        {
            foreach(float angle in new[]{.8f,-.8f,1.6f,-1.6f,Mathf.Pi})
            {var alternative=direction.Rotated(Vector3.Up,angle);if(RollSpace(ball.Position,alternative*.7f) && CanRoute(hitter.Actor,ball.Position+alternative*.7f) && !GardenArt.IsPondWater(ball.Position+alternative*.7f) && TamagochiGroundNavigation.CheckPoint(hitter.Actor,ball.Position-alternative*.40f,NavigationContext.Garden,hitter.Actor.Position.Y).Ok){direction=alternative;break;}}
        }
        return direction;
    }
    // Space for each variant around the ball when the session starts.
    private bool GroundRoom(TamagochiIntroductions.Candidate c)
    {
        for(int i=0;i<8;i++)
        {
            var d=Vector3.Back.Rotated(Vector3.Up,i*Mathf.Pi/4);
            if(RollSpace(ball!.Position,d*.8f) && !GardenArt.IsPondWater(ball.Position+d*.7f) && CanRoute(c.Actor,ball.Position+d*.7f))return true;
        }
        return false;
    }
    private bool TossRoom(TamagochiIntroductions.Candidate c)
    {
        if(GardenArt.IsPondWater(ball!.Position))return false;
        // The Tamagochi's own body decides whether two paws can hold the ball, measured standing. A
        // young Tamagochi that crawls stands up to handle the ball; it never walks with it in its paws
        // (solo toss play has no carrying walk, and shared toss play is offered only to Tamagochi
        // that walk upright).
        ImportedTamagochi.StandForAction(c.Art);ImportedTamagochi.MovePose(c.Art,0,false,false,false,false,false,false);
        if(float.IsNaN(ToyCar.GroundStand(c.Actor,c.Art)))return false;
        var space=c.Actor.GetWorld3D().DirectSpaceState;var centre=ball.BallCentre;
        // Clear air above the ball for the toss, and level ground under it.
        if(space.IntersectRay(PhysicsRayQueryParameters3D.Create(centre,centre+Vector3.Up*1.1f,1)).Count>0)return false;
        float floor=FloorAt(c.Actor,centre);
        return Mathf.Abs(floor-ball.Position.Y)<.05f && Mathf.Abs(floor-c.Actor.Position.Y)<.12f;
    }
    private static bool Crawler(TamagochiIntroductions.Candidate c)=>TamagochiWalkingPace.Crawls(c.Pet.Run) || ImportedTamagochi.CrawlsByNature(c.Art);
    private static float FloorAt(CharacterBody3D body,Vector3 at)
    {
        var hit=body.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(new(at.X,body.Position.Y+.6f,at.Z),new(at.X,body.Position.Y-.6f,at.Z),1));
        return hit.Count>0 ? ((Vector3)hit["position"]).Y : body.Position.Y;
    }
    // Keep autonomous pushes clear of the existing bed approach buffer as well as
    // its physical base; a toy must not strand itself against a resting platform.
    private static bool RollSpace(Vector3 from,Vector3 travel)=>
        Flat(from+travel*.5f-TamagochiRest.Bed)>2.3f && Flat(from+travel-TamagochiRest.Bed)>2.3f;
    private bool Walk(TamagochiIntroductions.Candidate c,Vector3 goal,float dt)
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
        bool finalApproach=Flat(ball!.Position-c.Actor.Position)<1 && TamagochiGroundNavigation.CheckSegment(c.Actor,c.Actor.Position,goal,NavigationContext.Garden)==GroundRejection.None;
        if(!finalApproach)delta=w.Route.Steer(c.Actor,delta,dt);
        delta=TamagochiMotion.AvoidNeighbors(c.Actor,delta);
        bool moved=w.Motion.Step(c.Actor,delta,c.Pet,false,false,dt,false,out _);
        w.Gait+=dt*Mathf.Clamp(w.Motion.GroundSpeed*9,4,19);ImportedTamagochi.MovePose(c.Art,w.Gait,moved,false,false,false,false,false);
        LookAtBall(c,65);
        return w.Route.Track(c.Actor,aim,delta.LengthSquared()>.001f,dt)!=WanderStatus.Failed && !GardenArt.IsPondWater(c.Actor.Position);
    }
    private static bool CanRoute(CharacterBody3D actor,Vector3 point)=>
        TamagochiGroundNavigation.CheckPoint(actor,point,NavigationContext.Garden,actor.Position.Y).Ok &&
        (TamagochiGroundNavigation.CheckSegment(actor,actor.Position,point,NavigationContext.Garden)==GroundRejection.None || TamagochiGroundNavigation.FindDetour(actor,actor.Position,point,NavigationContext.Garden)!=null);
    private void ReleasePeer(TamagochiActionOutcome outcome,string reason)
    {
        if(b!=null && phase==Phase.Offer)
        {
            TamagochiDecisionEngine.CancelThought(b.Pet,this,"Ball invitation interrupted");
            if(GodotObject.IsInstanceValid(b.Art))TamagochiThought.Clear(b.Art,b.Pet,this);
        }
        if(b!=null)
        {
            if(ball!=null && GodotObject.IsInstanceValid(ball) && GodotObject.IsInstanceValid(b.Actor)){ball.DropBall(b.Actor);if(ball.AwaitingCatchBy(b.Actor))ball.AwaitCatch(null,null);}
            if(GodotObject.IsInstanceValid(b.Art)){ReleaseGrip(b.Art);ImportedTamagochi.ClearBallReaction(b.Art);Orb(b)?.SetIdea(this,null,false);ImportedTamagochi.PauseAfterAction(b.Art);}
        }
        // Only the partner's participation ends; the ball lease stays with the initiator's action.
        var leaving=partnerSeat;partnerSeat=null;
        if(leaving!=null)session?.Leave(leaving,outcome,reason);
        b=null;towardB=false;
    }
    private PetState? socialRoot;
    private void Finish(bool successful,TamagochiActionOutcome failure=TamagochiActionOutcome.ExecutionFailed,string reason="")
    {
        if(b!=null && !partnerJoined)ReleasePeer(TamagochiActionOutcome.Interrupted,"Ball play ended before the partner joined");
        bool rewarded=successful && passes>=2 && a!=null && ball!=null;
        if(rewarded)
        {
            ball.CompleteLearnedPlay();a.Pet.ObserveEvent(TamagochiStateEvent.PlayFinished,"beach-ball");
            if(b!=null)
            {
                // U.7: a completed shared ball game is one semantic event of the shared social contract.
                if(socialRoot!=null)TamagochiSocial.SpentTimeTogether(socialRoot,TamagochiSocialActivity.Ball,new[]{(a.Id,a.Pet),(b.Id,b.Pet)},"shared-ball","garden","ball-"+contactSession,contactSession);
                else TamagochiSocialPartnerScorer.CompleteShared("shared-ball",new[]{(a.Id,a.Pet),(b.Id,b.Pet)},contactSession);
                b.Pet.LearnedPreferences.Credit(LearnedItemGroup.Toy,"beach-ball",b.Pet.History.Seconds,contactSession+":peer");
                TamagochiToyAutonomy.For(b.Pet).FinishedToy(b.Pet,"beach-ball");
                b.Pet.ObserveEvent(TamagochiStateEvent.PlayFinished,"shared-ball");SharedCompleted++;
            }
            else{ball!.CompleteSoloHabit();SoloCompleted++;}
        }
        Cancel(rewarded ? TamagochiActionOutcome.Success : failure,rewarded ? (b!=null ? "Shared ball play completed" : "Ball play completed") :
            reason.Length>0 ? reason : "Ball play ended with too few passes");
    }
    private bool OpenSession(out string refusal)
    {
        refusal="";
        if(GardenGame.SessionsOf(a!.Actor) is not {} registry)return true;
        var slot=GardenGame.ActionSlotOf(a.Actor);
        if(slot==null)return true;
        var category=slot.Coordinator.SelectedActivity==TamagochiActivity.Socialize ? TamagochiActivity.Socialize : TamagochiActivity.Play;
        session=TamagochiSharedAction.TryStart(registry,"BallPlay",nameof(TamagochiBallGame),
            new[]{new TamagochiSharedSeat(a.Id,slot,TamagochiSharedRole.Initiator,"beach ball",category)},CancelMember);
        if(session==null){refusal="Shared session refused: "+registry.LastRefusal;return false;}
        initiatorSeat=session.MemberFor(a.Id);
        return true;
    }
    private static bool Critical(PetState p)=>p.Energy<28 || p.Fullness<25 || !p.CanAct || p.Mood.Sleeping;
    private static bool Valid(TamagochiIntroductions.Candidate c)=>GodotObject.IsInstanceValid(c.Actor) && c.Actor.IsInsideTree() && !c.Actor.IsQueuedForDeletion() && GodotObject.IsInstanceValid(c.Art) && c.Pet.CanAct;
    private static float Flat(Vector3 v)=>new Vector2(v.X,v.Z).Length();
    // Watching: the ordinary standing pose and the eyes on the ball. A Tamagochi whose arms belong to
    // the grip keeps them (the walk/idle layers never override a hold).
    private void Watch(TamagochiIntroductions.Candidate c)
    {
        if(!TamagochiGrip.OwnedBy(c.Art,this))ImportedTamagochi.MovePose(c.Art,0,false,false,false,false,false,false);
        LookAtBall(c,65);
    }
    // Ground play keeps its established look at the ball; in the toss variant a Tamagochi near the
    // big ball keeps its chin up (TamagochiGrip.Look), so it never dips into the ball in front of it.
    private void LookAtBall(TamagochiIntroductions.Candidate c,int priority)
    {
        var at=ball!.GlobalPosition+Vector3.Up*ToyCar.BallRadius;
        if(Variant==BallVariant.Toss)TamagochiGrip.Look(c.Art,this,at,priority);else ImportedTamagochi.Attend(c.Art,this,at,priority);
    }
    private void Present(TamagochiIntroductions.Candidate c)
    {
        if(Holds(c))HoldPose(c,ToyCar.HoldCentre(c.Actor,c.Art,false),0);else Watch(c);
    }
    private static bool Facing(TamagochiIntroductions.Candidate c,TamagochiIntroductions.Candidate other)
    {var to=other.Actor.Position-c.Actor.Position;to.Y=0;var forward=c.Actor.GlobalBasis.Z;forward.Y=0;return to.LengthSquared()>1e-4f && forward.Normalized().Dot(to.Normalized())>.94f;}
    private static EmotionOrb? Orb(TamagochiIntroductions.Candidate c)=>c.Art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb);
    private static void Face(TamagochiIntroductions.Candidate c,Vector3 at,float dt){var delta=at-c.Actor.Position;c.Actor.Rotation=new(0,Mathf.LerpAngle(c.Actor.Rotation.Y,Mathf.Atan2(delta.X,delta.Z),1-Mathf.Exp(-10*dt)),0);}
    private void Next(Phase next)
    {
        if(next==Phase.Consider){ConsiderEntries++;if(decided)RepeatedThinking++;}
        // Play phases execute for every consented participant; invitation phases keep their state.
        if(next is not (Phase.Consider or Phase.Offer or Phase.Answer or Phase.Refuse))
            session?.Progress(TamagochiActionPhase.Executing,next.ToString());
        phase=next;time=0;stalled=0;if(next is Phase.Solo or Phase.Fetch)soloDirection=Vector3.Zero;
    }
}
