using System;
using Godot;

namespace Mori;

internal enum DiscoveryPhase { Notice, Near, Think, Travel, Inspect, Observe, React, CallPlayer, AwaitPlayer, Acknowledge, Settle }
internal sealed class DiscoverySession
{
    internal ExpeditionCompanion Pet { get; }
    internal DiscoveryInterest Item { get; }
    internal DiscoveryPlan Plan { get; private set; }
    internal Vector3 Spot { get; private set; }
    internal ResourceReservation? Reservation { get; set; }
    // The companion's individual action for this study; the session is its executor.
    internal TamagochiAction? Action { get; }
    internal TamagochiAttentionOwner AttentionOwner { get; }
    internal bool Novel { get; }
    internal bool Requested { get; }
    internal ExpeditionCompanion? Guide { get; set; }
    internal DiscoveryPhase Phase { get; private set; }
    internal float PhaseTime { get; private set; }
    internal float Age { get; private set; }
    internal bool Completed { get; private set; }
    internal bool ResultAttempted { get; set; }
    // Visible outcome text once the inspection resolved.
    internal string? Result { get; set; }
    // How it finds out about the object and what it makes of it; decided once, on arrival.
    internal TamagochiFindPlan? Find { get; private set; }
    internal void Conclude(TamagochiFindPlan plan)=>Find=plan;
    internal float InspectSeconds=>Item.Interaction?.InspectSeconds(Pet.Pet.State) ?? Find?.ExamineSeconds ?? 5;
    internal float ReactSeconds=>Completed && Find!=null ? Find.VerdictSeconds : 2;
    internal bool Invited { get; set; }
    internal bool AttentionSent { get; private set; }
    internal Vector3? PeerLook { get; private set; }
    internal float PeerLookUntil { get; private set; }
    internal void NoticePeer(Vector3 point) { PeerLook=point;PeerLookUntil=Age+1.5f; }
    private int inviteAttempts;
    private float nextInvitation;
    internal DiscoverySession(ExpeditionCompanion pet,DiscoveryInterest item,DiscoveryPlan plan,Vector3 spot,bool novel,bool requested=false,
        Action<TamagochiActionOutcome,string>? cancel=null)
    {
        Pet=pet;Item=item;Plan=plan;Spot=spot;Novel=novel;Requested=requested;
        pet.Partner=null;pet.SetIntent(ExpeditionIntent.Investigate,pet.Body.Position,150,owner:nameof(DiscoverySession),cancel:cancel);
        Action=pet.Action;
        AttentionOwner=Action is {} owned ? new(nameof(DiscoverySession),owned.Id) :
            TamagochiAttentionOwner.Runtime(nameof(DiscoverySession));
        Pet.ReportPhase(Action,TamagochiActionPhase.Approaching,"Discovery: "+DiscoveryPhase.Notice);
        pet.TargetTolerance=.2f;
    }
    private DiscoveryPhase AfterThought => Plan.Choice==DiscoveryChoice.Approach ? DiscoveryPhase.Travel : DiscoveryPhase.Observe;
    // It has looked long enough from afar and wants to see the thing close by after all.
    internal void Dare(Vector3 spot){Plan=Plan with {Choice=DiscoveryChoice.Approach};Spot=spot;}
    private void Enter(DiscoveryPhase phase)
    {
        DiscoveryPresentation.Clear(this);Phase=phase;PhaseTime=0;
        Pet.UpdateGoal(phase==DiscoveryPhase.Travel ? Spot : phase==DiscoveryPhase.Near ? near : Pet.Body.Position);
        Pet.ReportPhase(Action,phase is DiscoveryPhase.Notice or DiscoveryPhase.Near or DiscoveryPhase.Think or DiscoveryPhase.Travel
            ? TamagochiActionPhase.Approaching : TamagochiActionPhase.Executing,"Discovery: "+phase);
    }
    // From far away there is nothing to think about yet: first it comes nearer, though not right up to the thing.
    internal const float ThinksWithin=3,WatchesWithin=4.2f;
    private Vector3 near;
    private void BeginThought(DiscoverySystem system)
    {
        if(!TamagochiDecisionEngine.BeginThought(Pet.Pet.State,this,Plan.Thought)){system.Cancel(Pet,"another decision owns the thought");return;}
        if(Plan.ThoughtSeconds>0)Enter(DiscoveryPhase.Think);
        else FinishThought(system);
    }
    private void FinishThought(DiscoverySystem system)
    {
        if(Plan.Choice==DiscoveryChoice.Approach && !system.CanReach(this))
            system.Cancel(Pet,"blocked");
        else Enter(AfterThought);
    }

    // Returning true releases the intent back to the existing team planner.
    internal bool Advance(float dt,Vector3 player,DiscoverySystem system)
    {
        Age+=dt;if(Pet.Transitioning)return false;PhaseTime+=dt;
        if(Plan.InvitePeer && !Invited && inviteAttempts<2 && Age>=nextInvitation && Phase is DiscoveryPhase.React or DiscoveryPhase.CallPlayer or DiscoveryPhase.AwaitPlayer)
        { inviteAttempts++;nextInvitation=Age+6;Invited=system.Invite(this); }
        switch(Phase)
        {
            case DiscoveryPhase.Notice:
                if(PhaseTime>=1.5f)
                {
                    if(system.Nearer(this) is {} place){near=place;Enter(DiscoveryPhase.Near);}
                    else BeginThought(system);
                }
                break;
            case DiscoveryPhase.Near:
                // Something in the way, or a long road: then it thinks where it has come to.
                if(ExpeditionCompanion.Flat(Pet.Body.Position,near)<.35f || PhaseTime>25 || Pet.NavigationFailure>2)BeginThought(system);
                break;
            case DiscoveryPhase.Think:
                if(TamagochiDecisionEngine.AdvanceThought(Pet.Pet.State,this,dt))
                {
                    FinishThought(system);
                }
                break;
            case DiscoveryPhase.Travel:
                if(ExpeditionCompanion.Flat(Pet.Body.Position,Spot)<(Item.Interaction==null ? .22f : .3f))
                {
                    if(!system.Perception.Visible(Pet,Item,false)){system.Cancel(Pet,"occluded");return false;}
                    Find=system.Consider(this);Enter(DiscoveryPhase.Inspect);
                }
                else if(PhaseTime>60 || Pet.NavigationFailure>8)system.Cancel(Pet,"blocked");
                break;
            case DiscoveryPhase.Inspect:
                // Pushed a hand's breadth aside by a friend: it stays where it is now instead of walking on the spot.
                if(Pet.NavigationFailure>1.2f)Pet.UpdateGoal(Pet.Body.Position);
                Item.Interaction?.Work(Pet,PhaseTime,dt);
                if(PhaseTime>=InspectSeconds)
                {
                    Completed=system.Complete(this);Enter(DiscoveryPhase.React);
                }
                break;
            case DiscoveryPhase.Observe:
                if(PhaseTime>=7)Enter(system.Dares(this) ? DiscoveryPhase.Travel : DiscoveryPhase.Settle);break;
            case DiscoveryPhase.React:
                if(PhaseTime>=ReactSeconds)
                {
                    if(Plan.SharePlayer && system.TryAttention(this))
                    { AttentionSent=true;Enter(DiscoveryPhase.CallPlayer);TamagochiSounds.Play(Pet.Art,"voice"); }
                    else Enter(DiscoveryPhase.Settle);
                }
                break;
            case DiscoveryPhase.CallPlayer:
                if(PhaseTime>=2)Enter(DiscoveryPhase.AwaitPlayer);break;
            case DiscoveryPhase.AwaitPlayer:
                if(ExpeditionCompanion.Flat(player,Item.GlobalPosition)<3.5f && ExpeditionCompanion.Flat(player,Pet.Body.Position)<4){system.Acknowledge(this);Enter(DiscoveryPhase.Acknowledge);}
                else if(PhaseTime>=10)Enter(DiscoveryPhase.Settle);
                break;
            case DiscoveryPhase.Acknowledge:
                if(PhaseTime>=2)Enter(DiscoveryPhase.Settle);break;
            case DiscoveryPhase.Settle: return PhaseTime>=2;
        }
        return false;
    }
}
