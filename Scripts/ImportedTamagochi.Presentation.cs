using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Godot;

namespace Mori;

public partial class ImportedTamagochi
{
    private PetState? personality;
    internal TamagochiPoseKind PoseKind { get; private set; }
    internal TamagochiExpression Expression { get; private set; }
    internal float BlinkAmount { get; private set; }
    internal float PresentationClock=>presentationClock;
    private Random microRandom=new(Guid.NewGuid().GetHashCode());
    private float presentationClock,blinkAt,blinkAge=-1,nextIdleLook,idleYaw,idlePitch;
    private float happyWeight,sleepWeight,squintWeight,lidWeight,sadWeight,curiousWeight,fearWeight,surpriseWeight,delightWeight,annoyWeight,angryWeight,tiredWeight;
    private TamagochiBackgroundMoodRhythm backgroundMood=new();
    private TamagochiExpression requestedExpression;
    private TamagochiAction? expressionAction;
    private float expressionUntil,expressionIntensity=1,visualIntensity;
    private TamagochiPoseKind expressionPose;
    private bool blinkSuppressed;
    private TamagochiExpressionDecision? expressionDecision;
    internal float HappyWeight=>happyWeight;
    internal float LidWeight=>lidWeight;
    // Diagnostics: the most eye layers (open eye, smile, closed or squint line) visible on any one eye.
    internal int VisibleEyeLayers()
    {
        int worst=0;
        foreach(var (eye,shapes) in eyeShapes)
            worst=Math.Max(worst,(eye.IsVisibleInTree() ? 1 : 0)+(shapes.Happy.IsVisibleInTree() ? 1 : 0)+
                (shapes.Sleep.IsVisibleInTree() ? 1 : 0)+(shapes.Squint.IsVisibleInTree() ? 1 : 0));
        return worst;
    }
    // Diagnostics: the lid as drawn right now: the smallest eye opening (1 = fully open) and the slant toward
    // the nose (> 0: the inner corners are lowered, a frown; < 0: the outer ones, a sad look).
    internal (float Opening,float InnerSlant) DrawnLid()
    {
        float opening=1,slant=0;
        foreach(var (mesh,lid) in lids)
        {
            float o=(float)lid.Half.GetShaderParameter("openness").AsDouble();if(o>=opening)continue;
            opening=o;slant=EyeSide(mesh)*(float)lid.Half.GetShaderParameter("slant").AsDouble();
        }
        return (opening,slant);
    }
    internal float BlinkDeadline=>blinkAt;
    internal PetState? PresentationState=>personality;
    internal TamagochiExpressionDiagnostic ExpressionDiagnostics
    {
        get
        {
            var mood=personality?.Mood.Snapshot;var d=expressionDecision;
            return new(mood?.DominantEmotion,mood?.EmotionIntensity ?? 0,mood?.Valence ?? 0,mood?.Arousal ?? 0,
                Expression.ToString(),PoseKind.ToString(),d?.Source.ToString() ?? "Neutral",d?.PersonalityMultiplier ?? 1,
                d?.VisualIntensity ?? 0,visualIntensity,BlinkAmount,d?.ProtectedAnimation ?? !TamagochiExpressionLayer.IsFree(PoseKind),d?.SuppressionReason ?? "Not yet presented",IdleGestureDiagnostics,VocalDiagnostics,
                FaceReason,FaceController,FaceRemaining,eyeShape.ToString());
        }
    }
    // Why this face, who decides it and how long it still lasts: read from the same decision the eyes are drawn
    // from, never computed a second way.
    private string FaceReason
    {
        get
        {
            var d=expressionDecision;if(d==null)return "Not yet presented";
            if(sportMotionDriven)return d.SuppressionReason;
            if(eyesClosed)return PoseKind==TamagochiPoseKind.Distress ? "Crying or bowing" : PoseKind is TamagochiPoseKind.Sleep or TamagochiPoseKind.Rest ? "Asleep" : "The action closes the eyes";
            if(eyesSquint)return PoseKind==TamagochiPoseKind.Distress ? (halfReason.Length>0 ? halfReason : "Scolds the other Tamagochi after a ball conflict") : "Struggles in the water";
            if(eyesHalf)return halfReason;
            if(eyesHappy)return "A pleasant moment (heart or joyful sign)";
            var reaction=personality?.Mood.DecidingReaction;
            return d.Source switch
            {
                TamagochiExpressionSource.Mood=>reaction!=null ? (Expression==TamagochiExpression.Angry ? "Several offences at once: " : "Reaction to ")+reaction.Source : MeterReason(personality),
                TamagochiExpressionSource.Forced or TamagochiExpressionSource.Action when ExpressionCurrent && requestedExpression==Expression=>"Shown by "+ExpressionOwnerName+(expressionAction!=null ? " / "+expressionAction.Type : ""),
                TamagochiExpressionSource.Action when PoseKind==TamagochiPoseKind.Thought=>"Thinking",
                TamagochiExpressionSource.Action when PoseKind==TamagochiPoseKind.Sleep=>"Asleep",
                TamagochiExpressionSource.Action=>"Ordinary face during "+PoseKind,
                _ when PoseKind==TamagochiPoseKind.Held && HeldReason.Length>0=>HeldReason,
                _=>d.SuppressionReason.StartsWith("Background mood resting") ? $"Ordinary face; {MeterReason(personality)} shows again in {backgroundMood.NextIn(BackgroundFace,presentationClock):0} s" : "Ordinary face: no strong emotion"
            };
        }
    }
    private TamagochiExpression BackgroundFace=>personality==null ? TamagochiExpression.Neutral : TamagochiExpressiveness.FromMood(personality.Mood.Snapshot);
    private static string MeterReason(PetState? s)=>s==null ? "No bound mood" : s.Mood.Snapshot.DominantEmotion switch
    {
        TamagochiEmotion.Sad=>$"Joy is low ({s.Joy:0})",TamagochiEmotion.Lonely=>$"Lonely (social need {s.SocialNeed:0})",
        TamagochiEmotion.Sleepy=>$"Tired (energy {s.Energy:0})",TamagochiEmotion.Frustrated=>$"Hungry (fullness {s.Fullness:0})",
        TamagochiEmotion.Happy=>$"Joyful (joy {s.Joy:0})",_=>"Neutral mood"
    };
    private string FaceController
    {
        get
        {
            if(sportMotionDriven)return "Sport animation";
            if(eyesClosed || eyesSquint)return "Pose "+PoseKind;
            if(eyesHalf || eyesHappy)return PoseKind==TamagochiPoseKind.Distress ? "Pose Distress" : "Mood orb";
            return expressionDecision?.Source switch
            {
                TamagochiExpressionSource.Mood=>personality?.Mood.DecidingReaction!=null ? "Mood reaction" : "Mood meters",
                TamagochiExpressionSource.Forced or TamagochiExpressionSource.Action when ExpressionCurrent && requestedExpression==Expression=>ExpressionOwnerName ?? "Action",
                TamagochiExpressionSource.Action=>"Pose "+PoseKind,
                _=>PoseKind==TamagochiPoseKind.Held && Expression!=TamagochiExpression.Neutral ? "Held comfort" : "Base expression"
            };
        }
    }
    private float? FaceRemaining
    {
        get
        {
            if(sportMotionDriven || eyesClosed || eyesSquint || eyesHalf || eyesHappy || expressionDecision==null)return null;
            if(expressionDecision.Source==TamagochiExpressionSource.Mood)
                return personality!.Mood.DecidingReaction is {} r ? (float)Math.Max(0,r.ExpiresAt-personality.Mood.Now) :
                    float.IsInfinity(TamagochiBackgroundMoodRhythm.Timing(Expression,personality.Personality,personality.Energy).Show) ? null : (float)backgroundMood.Remaining(Expression,presentationClock);
            return ExpressionCurrent && requestedExpression==Expression && expressionDecision.Source!=TamagochiExpressionSource.Neutral ? expressionUntil-presentationClock : null;
        }
    }
    private Vector3? attention;
    private readonly TamagochiAttention attentionRequests=new();
    internal static object? VisualSnapshot(Node3D art,CharacterBody3D actor,TamagochiAirPhase phase)=>
        art is ImportedTamagochi model ? new
        {
            Visibility=TamagochiPerception.LastStatus(actor), Pose=model.PoseKind.ToString(),RejectedPose=model.rejectedPose,
            SightEyes=TamagochiPerception.LastEyes(actor),Channels=model.visualOwnership?.Snapshot(),
            AttentionOwner=model.attentionRequests.Owner, AttentionToken=model.attentionRequests.Token, AttentionPriority=model.attentionRequests.Priority,
            AttentionTarget=model.attention?.ToString(), AirPhase=phase.ToString(),
            GripOwner=TamagochiGrip.Owned(art) ? TamagochiGrip.For(art).Owner?.GetType().Name : null,
            ExpressionOwner=model.ExpressionCurrent ? model.expressionAction?.Owner ?? model.ExpressionOwnerName : null,
            SymbolOwner=model.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.IdeaOwner,
            Symbol=model.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.CurrentGlyph
        } : null;
    private Quaternion previousHead;
    private bool headInitialized,poseInitialized,heldExternally;
    private TamagochiPoseKind previousPose;
    private readonly Dictionary<Node3D,Transform3D> blendedLimbs=new();
    private float steadyWalk;
    private readonly Dictionary<Node3D,Vector3> eyeScales=new();
    private float individualPhase,individualPace=1;
    private long poseSerial,lastPresentationPose;
    private TamagochiExpression previousExpression;
    private float emotionSince;
    private Vector3 softRest;
    private bool softRestKnown;
    private bool presentationPoseWritten;
    private bool AllowsGaze => flightWeight<=0 &&
        PoseKind is TamagochiPoseKind.Idle or TamagochiPoseKind.Walk or TamagochiPoseKind.Interaction or TamagochiPoseKind.Grip or TamagochiPoseKind.Held;
    private bool AllowsIdleOffsets => PoseKind==TamagochiPoseKind.Idle && !heldExternally &&
        flightWeight<=0 && !sportMotionDriven && !TamagochiGrip.Owned(this);
    // Transfer semantic state only. The replacement owns its freshly built joints,
    // geometry caches and transform history; its executor rebuilds the current pose.
    internal static void RebindPresentation(Node3D oldArt,Node3D newArt,bool preserveInteraction=true)
    {
        if(oldArt is not ImportedTamagochi previous || newArt is not ImportedTamagochi next)return;
        next.personality=previous.personality;
        next.heldExternally=previous.heldExternally;
        next.presentationClock=previous.presentationClock;
        next.microRandom=previous.microRandom;
        next.blinkAt=previous.blinkAt;
        next.blinkAge=previous.blinkAge;
        next.BlinkAmount=previous.BlinkAmount;
        next.blinkSuppressed=previous.blinkSuppressed;
        next.nextIdleLook=previous.nextIdleLook;
        next.idleYaw=previous.idleYaw;
        next.idlePitch=previous.idlePitch;
        next.individualPhase=previous.individualPhase;
        next.individualPace=previous.individualPace;
        next.idleGestures=previous.idleGestures;
        next.backgroundMood=previous.backgroundMood;
        if(!preserveInteraction)return;
        next.flightClock=previous.flightClock;
        next.flightWeight=previous.flightWeight;
        next.flightBeat=previous.flightBeat;
        previous.attentionRequests.MoveCurrentTo(next.attentionRequests,next.presentationClock);
        if(previous.ExpressionCurrent)
        {
            next.expressionAction=previous.expressionAction;
            next.expressionOwner=previous.expressionOwner;
            next.requestedExpression=previous.requestedExpression;
            next.expressionUntil=previous.expressionUntil;
            next.expressionIntensity=previous.expressionIntensity;
            next.expressionPose=previous.expressionPose;
        }
        if(previous.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb) is {} oldOrb && next.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb) is {} newOrb)
            oldOrb.CopyReactionTo(newOrb);
        // The logical authority over the base pose and an active paw contact move to the new model.
        // The owner keeps its identity and lifetime; the new model's own joints are written by the
        // owner's next step, so the contact is computed with the new geometry.
        if(previous.authority is {} held && previous.VisualOwnership.Held(held.Lease,held.Mask))
        {
            var active=ReferenceEquals(held.Owner,PlayerCarry) ? ()=>next.heldExternally : held.Lease.Active ?? (()=>true);
            if(next.Claim(held.Owner,held.Kind,active,held.Lease.Source,held.Lease.Action,held.Mask))next.AuthorityTransfers++;
        }
        TamagochiGrip.Transfer(previous,next);
    }
    // Comparative checks: the same individual identity (idle look, pace, blink and gestures) on any model.
    internal static void ResetPresentationIdentity(Node3D art,PetState state,string id)
    {
        if(art is not ImportedTamagochi model)return;
        model.personality=null;model.idleGestures=null;
        BindPresentation(art,state,model.heldExternally,id);
        model.nextIdleLook=0;model.idleYaw=model.idlePitch=0;model.headInitialized=false;
    }
    internal static void BindPresentation(Node3D art,PetState state,bool held=false,string? id=null)
    {
        if(art is not ImportedTamagochi model)return;
        if(model.personality==null)
        {
            model.blinkAge=-1;model.BlinkAmount=0;
            if(id!=null){int seed=17;foreach(char letter in id)seed=unchecked(seed*31+letter);model.microRandom=new(seed);}
            model.individualPhase=(float)model.microRandom.NextDouble()*Mathf.Tau;model.individualPace=.96f+(float)model.microRandom.NextDouble()*.08f;model.blinkAt=TamagochiExpressiveness.BlinkDelay(model.microRandom,state);
        }
        if(model.idleGestures==null && !string.IsNullOrWhiteSpace(id))model.idleGestures=new(id);
        if(!string.IsNullOrWhiteSpace(id)){model.BindVocal(id);SetBornMouth(model,MouthOf(id,state));}
        if(!ReferenceEquals(model.personality,state))model.backgroundMood.Clear();
        model.personality=state;model.heldExternally=held;
        if(!held)ReleasePose(model,PlayerCarry);
    }
    private float protectedPoseAt=float.NegativeInfinity;
    private TamagochiVisualOwnership? visualOwnership;
    internal TamagochiVisualOwnership VisualOwnership=>visualOwnership??=new(this);
    private const TamagochiVisualChannels SleepBase=TamagochiVisualChannels.Body|TamagochiVisualChannels.Head|TamagochiVisualChannels.Legs;
    private const TamagochiVisualChannels HeldBase=SleepBase|TamagochiVisualChannels.LeftArm|TamagochiVisualChannels.RightArm;
    private string? rejectedPose;
    private static bool ProtectsBase(TamagochiPoseKind kind)=>kind is TamagochiPoseKind.Sleep or TamagochiPoseKind.Rise or
        TamagochiPoseKind.Held or TamagochiPoseKind.Distress or TamagochiPoseKind.Air or TamagochiPoseKind.Water;

    // (U.5) One persistent authority over the base pose. The executor that puts the Tamagochi into a
    // protected physical pose (carry, airborne, swimming, getting up, distress, sleep) holds the
    // channels until its own state ends (its Active predicate or its action), not only for the
    // presentation step in which it wrote them. Ordinary ground poses, thoughts, gestures and grip
    // resets are refused meanwhile; the owner composes its pose inside its own Authorize scope.
    private sealed class PoseAuthority(object owner,TamagochiVisualOwnership.Lease lease,TamagochiPoseKind kind,TamagochiVisualChannels mask)
    {
        internal readonly object Owner=owner;
        internal readonly TamagochiVisualOwnership.Lease Lease=lease;
        internal TamagochiPoseKind Kind=kind;
        internal TamagochiVisualChannels Mask=mask;
    }
    private PoseAuthority? authority;
    private object? authoringOwner;
    // Protected poses written by nobody holding an authority (review and check tools only).
    internal int UnownedProtectedPoses { get; private set; }
    internal string? LastUnownedProtectedPose { get; private set; }
    private PoseAuthority? CurrentAuthority=>authority is {} a && VisualOwnership.Owns(a.Lease,a.Mask) ? a : null;
    internal string? PoseAuthoritySource=>CurrentAuthority?.Lease.Source;
    internal TamagochiPoseKind? PoseAuthorityKind=>CurrentAuthority?.Kind;
    internal bool PoseAuthorityHeldBy(object owner)=>CurrentAuthority is {} a && ReferenceEquals(a.Owner,owner);
    // Physical precedence: a carried Tamagochi is carried whatever it was doing; a body in the air or the
    // water is posed by its motion; getting up and distress outrank sleep. Equal ranks hand over.
    private static int AuthorityRank(TamagochiPoseKind kind)=>kind switch
    {
        TamagochiPoseKind.Held=>4, TamagochiPoseKind.Air or TamagochiPoseKind.Water=>3,
        TamagochiPoseKind.Rise or TamagochiPoseKind.Distress=>2, TamagochiPoseKind.Sleep=>1, _=>0
    };
    internal readonly struct PoseScope(ImportedTamagochi? model,object? previous,bool granted) : IDisposable
    {
        internal bool Granted=>granted;
        public void Dispose(){if(model!=null)model.authoringOwner=previous;}
    }
    // Claims (or keeps) the base pose for owner and opens its write scope. Every pose call inside
    // the scope is the owner's own composition. Granted is false when a higher-ranked authority holds.
    internal static PoseScope Authorize(Node3D art,object owner,TamagochiPoseKind kind,Func<bool> active,
        string source,TamagochiAction? action=null,TamagochiVisualChannels channels=HeldBase)
    {
        if(art is not ImportedTamagochi model)return new(null,null,true);
        bool granted=model.Claim(owner,kind,active,source,action,channels);
        var previous=model.authoringOwner;
        if(granted)model.authoringOwner=owner;
        return new(model,previous,granted);
    }
    // Sleep is owned by the sleeping executor; an executing Sleep action scopes the lease further.
    internal static PoseScope AuthorizeSleep(Node3D art,object owner,Func<bool> active)
    {
        TamagochiAction? action=art.GetParent() is CharacterBody3D actor && art.IsInsideTree() && art.GetTree().CurrentScene is GardenGame garden &&
            garden.IndividualActionFor(actor)?.Lifecycle.Current is {Type:"Sleep",Phase:TamagochiActionPhase.Executing} current ? current : null;
        return Authorize(art,owner,TamagochiPoseKind.Sleep,active,action!=null ? "Sleep action" : "Sleep",action);
    }
    internal static void ReleasePose(Node3D art,object owner)
    {
        if(art is ImportedTamagochi model && model.authority is {} a && ReferenceEquals(a.Owner,owner))
        {model.VisualOwnership.Release(a.Lease,a.Mask);model.authority=null;}
    }
    private bool Claim(object owner,TamagochiPoseKind kind,Func<bool> active,string source,TamagochiAction? action,TamagochiVisualChannels mask)
    {
        var current=CurrentAuthority;
        if(current!=null && ReferenceEquals(current.Owner,owner) && ReferenceEquals(current.Lease.Action,action) && current.Lease.Source==source)
        {
            if(current.Mask!=mask)
            {
                VisualOwnership.Release(current.Lease,current.Mask&~mask);
                if(!VisualOwnership.Seize(current.Lease,mask))return false;
                current.Mask=mask;
            }
            current.Kind=kind;
            return true;
        }
        if(current!=null && !ReferenceEquals(current.Owner,owner) && AuthorityRank(current.Kind)>AuthorityRank(kind))
        {
            rejectedPose=$"{kind}: {current.Lease.Source} ({current.Kind}) owns the base pose";
            return false;
        }
        var lease=VisualOwnership.Create(source,action,active);
        if(!VisualOwnership.Seize(lease,mask))return false;
        if(current!=null)VisualOwnership.Release(current.Lease,current.Mask);
        else if(authority is {} stale)VisualOwnership.Release(stale.Lease,stale.Mask);
        authority=new(owner,lease,kind,mask);
        AuthorityClaims++;
        return true;
    }
    internal int AuthorityClaims { get; private set; }
    internal int AuthorityTransfers { get; private set; }
    // The player's carry is one owner for every Tamagochi (the authority itself lives on each model).
    internal static readonly object PlayerCarry=new();
    // A body in the air, in the water or recovering from a landing is posed by its TamagochiMotion.
    private bool UsePhysicalPose(TamagochiPoseKind kind)
    {
        if(kind is not (TamagochiPoseKind.Water or TamagochiPoseKind.Air or TamagochiPoseKind.Rise) ||
            GetParent() is not CharacterBody3D actor || TamagochiMotion.VisualOwner(actor) is not {} driver ||
            !driver.Driving || driver.PhysicalPose!=kind)return true;
        var mask=driver.GuidedFlight ? SleepBase|TamagochiVisualChannels.Wings : SleepBase;
        return Claim(driver,kind,()=>TamagochiMotion.VisualOwner(actor)==driver && driver.Driving && driver.PhysicalPose!=null,
            "Motion: "+driver.PhysicalPoseSource,null,mask);
    }
    // Physical step protection is kept only for an unowned protected pose (review tools).
    private bool BaseProtectedThisStep
    {
        get
        {
            var current=CurrentAuthority;
            if(current!=null)return !ReferenceEquals(authoringOwner,current.Owner);
            return authoringOwner==null && protectedPoseAt==presentationClock && ProtectsBase(PoseKind);
        }
    }
    internal static void FinishRise(Node3D art)
    {
        if(art is ImportedTamagochi model && model.PoseKind==TamagochiPoseKind.Rise)
            model.protectedPoseAt=float.NegativeInfinity;
        MovePose(art,0,false,false,false,false,false,false);
    }
    internal static bool CanResetGripPose(Node3D art)=>art is not ImportedTamagochi model || !model.BaseProtectedThisStep;
    // The motion that owns the base pose passes it between its own physical poses: a jump that
    // lands in the water goes from Air to Water (and a landing from Air to Rise) without the
    // former Air lease refusing the new pose and freezing the Tamagochi in its last airborne frame.
    private bool MotionHandsOver(PoseAuthority current,TamagochiPoseKind kind)=>
        GetParent() is CharacterBody3D actor && TamagochiMotion.VisualOwner(actor) is {} driver &&
        ReferenceEquals(current.Owner,driver) && driver.Driving && driver.PhysicalPose==kind;
    private bool CanApplyPose(TamagochiPoseKind kind)
    {
        var current=CurrentAuthority;
        if(current!=null)
        {
            if(ReferenceEquals(authoringOwner,current.Owner) || kind==current.Kind || MotionHandsOver(current,kind))return true;
            rejectedPose=$"{kind}: {current.Lease.Source} ({current.Kind}) owns the base pose";
            return false;
        }
        if(kind==TamagochiPoseKind.Thought && TamagochiGrip.Owned(this))
        {
            rejectedPose="Thought: physical grip owns the arms";
            return false;
        }
        if(kind is not (TamagochiPoseKind.Idle or TamagochiPoseKind.Walk or TamagochiPoseKind.Thought or TamagochiPoseKind.Grip or TamagochiPoseKind.Interaction) ||
            !BaseProtectedThisStep)return true;
        rejectedPose=$"{kind}: {PoseKind} owns the base pose for this step";
        return false;
    }
    internal static bool Pose(Node3D art,TamagochiPoseKind kind)
    {
        if(art is not ImportedTamagochi model)return true;
        if(!model.CanApplyPose(kind))return false;
        if(!model.UsePhysicalPose(kind))return false;
        if(ProtectsBase(kind) && model.CurrentAuthority==null)
        {
            model.UnownedProtectedPoses++;
            model.LastUnownedProtectedPose=kind.ToString();
        }
        model.RestoreIdleGestureOffsets();
        if(kind!=TamagochiPoseKind.Idle){model.idleGestures?.Cancel(model.presentationClock,"Protected "+kind);model.idleOffsets=default;}
        model.PoseKind=kind;model.poseSerial++;
        if(ProtectsBase(kind))model.protectedPoseAt=model.presentationClock;
        return true;
    }
    // (U.5) Every attention request has a real owner: its executor object (one stable token per
    // object, so the owner's own request is replaced, never piled up) or, with an action, that
    // action's instance (expiring with it). Call-site keys are gone.
    private static readonly ConditionalWeakTable<object,StrongBox<Guid>> attentionTokens=new();
    internal static TamagochiAttentionOwner AttentionOwnerFor(object owner,TamagochiAction? action=null)=>
        action!=null ? new(owner.GetType().Name,action.Id) : new(owner.GetType().Name,attentionTokens.GetValue(owner,_=>new(Guid.NewGuid())).Value!);
    internal static void Attend(Node3D art,object owner,Vector3 point,int priority,float seconds=.25f,TamagochiAction? action=null)=>
        Attend(art,AttentionOwnerFor(owner,action),point,priority,seconds,action:action);
    internal static void ReleaseAttention(Node3D art,object owner)=>ReleaseAttention(art,AttentionOwnerFor(owner));

    internal static void Attend(Node3D art,TamagochiAttentionOwner owner,Vector3 point,int priority,float seconds=.25f,
        Node3D? target=null,TamagochiAction? action=null)
    {
        if(art is not ImportedTamagochi model || !point.IsFinite() || !float.IsFinite(seconds) || seconds<=0)return;
        model.attentionRequests.Set(owner,point,target,model.presentationClock+seconds,priority,action);
    }
    internal static void ReleaseAttention(Node3D art,TamagochiAttentionOwner owner)
    {if(art is ImportedTamagochi model)model.attentionRequests.Release(owner);}
    internal static void AttendPeer(TamagochiIntroductions.Candidate viewer,TamagochiIntroductions.Candidate peer,
        TamagochiSharedAction? session,float height,int priority)
    {
        if(session?.MemberFor(viewer.Id)?.Action is {} action)
            Attend(viewer.Art,new(session.Executor,action.Id),Vector3.Up*height,priority,target:peer.Actor,action:action);
    }
    // A temporary face is requested by its owner (an executor object, optionally scoped to its
    // action). It lapses when its time runs out, its action ends or its owning node is freed, and
    // only its owner can withdraw it: there is no global clear of another owner's face.
    internal static void Express(Node3D art,object owner,TamagochiExpression expression,float seconds=.3f,float intensity=1,TamagochiAction? action=null)
    {
        if(art is not ImportedTamagochi model)return;
        if(action!=null && action.Lifecycle?.Owns(action)!=true)return;
        model.expressionAction=action;model.expressionOwner=owner;
        model.expressionPose=model.PoseKind;model.requestedExpression=expression;model.expressionUntil=model.presentationClock+seconds;model.expressionIntensity=Mathf.Clamp(intensity,0,1);
    }
    internal static void ClearExpression(Node3D art,object owner)
    {
        if(art is ImportedTamagochi model && ReferenceEquals(model.expressionOwner,owner))
        {model.expressionOwner=null;model.expressionAction=null;model.expressionUntil=float.NegativeInfinity;}
    }
    private object? expressionOwner;
    private bool ExpressionCurrent=>presentationClock<expressionUntil && expressionOwner!=null &&
        (expressionOwner is not GodotObject node || GodotObject.IsInstanceValid(node)) &&
        (expressionAction==null || expressionAction.Lifecycle?.Owns(expressionAction)==true);
    internal string? ExpressionOwnerName=>ExpressionCurrent ? expressionOwner!.GetType().Name : null;
    private static float Ease(float value,float target,float speed,float dt)=>Mathf.Lerp(value,target,1-Mathf.Exp(-speed*dt));
    private void UpdatePresentation(float dt,Node3D actor)
    {
        presentationClock+=dt;
        attention=attentionRequests.Resolve(presentationClock);
        if(PoseKind!=TamagochiPoseKind.Held){heldFace=TamagochiExpression.Neutral;heldIntensity=0;HeldReason="";heldInputs=null;}
        presentationPoseWritten=poseSerial!=lastPresentationPose;
        var reaction=personality?.Mood.DecidingReaction;
        // Only a face the player can see spends its episode: asleep or busy, the meters wait.
        bool background=personality==null || reaction!=null || !(TamagochiExpressionLayer.IsFree(PoseKind) || PoseKind==TamagochiPoseKind.Held) ||
            backgroundMood.Shown(BackgroundFace,presentationClock,personality.Personality,personality.Energy,individualPhase/Mathf.Tau);
        expressionDecision=TamagochiExpressionLayer.Evaluate(PoseKind,eyesClosed,eyesSquint,eyesHalf,eyesHappy,heldExternally,
            personality?.Mood.Snapshot,personality?.Personality,ExpressionCurrent ? requestedExpression : null,expressionIntensity,expressionPose,
            moodFromReaction:reaction!=null,heldComfort:heldFace,heldComfortIntensity:heldIntensity,
            angry:eyesHalf ? halfAngry : personality?.Mood.Angry==true,backgroundShown:background,
            reactionStrength:personality==null ? 1 : TamagochiExpressiveness.ReactionStrength(reaction,personality.Mood.Now));
        Expression=expressionDecision.Expression;
        if(Expression!=previousExpression){emotionSince=presentationClock;previousExpression=Expression;}
        float speed=personality==null ? 7 : TamagochiExpressiveness.Response(personality);
        EaseFace(expressionDecision,speed,dt);
        bool suppress=eyesClosed || eyesSquint;
        if(suppress)blinkAge=-1;
        else if(blinkSuppressed)blinkAt=presentationClock+TamagochiExpressiveness.BlinkDelay(microRandom,personality);
        blinkSuppressed=suppress;
        // Only open eyes blink; a smile, a squint or closed eyes keep their own picture.
        if(presentationClock>=blinkAt && blinkAge<0 && !suppress && eyeShape==EyeShape.Open)blinkAge=0;
        BlinkAmount=0;
        if(blinkAge>=0)
        {
            blinkAge+=dt;BlinkAmount=Mathf.Clamp(Mathf.Sin(Mathf.Clamp(blinkAge/.19f,0,1)*Mathf.Pi),0,1);
            if(blinkAge>=.19f){blinkAge=-1;blinkAt=presentationClock+TamagochiExpressiveness.BlinkDelay(microRandom,personality);}
        }
        UpdateIdleGestures();
        RefreshEyes();
        UpdateHead(dt,actor);
        BlendLimbs(dt);
        // Body gestures only decorate free upright poses; grips, swimming and lying remain authoritative.
        if(softBody!=null)
        {
            if(!softRestKnown){softRest=softBody.Position;softRestKnown=true;}
            softBody.Position=softRest;
        }
        if(AllowsIdleOffsets && personality!=null && poseSerial!=lastPresentationPose)
        {
            float joy=happyWeight*.5f+delightWeight*.9f;
            float age=presentationClock-emotionSince;
            if(softBody!=null)
            {
                float tilt=.09f*fearWeight+.11f*sadWeight+.035f*curiousWeight-.08f*surpriseWeight*Mathf.Exp(-age*4);
                softBody.Rotation+=new Vector3(tilt,0,0);
                if(Expression==TamagochiExpression.Delighted && age<1.2f){softBody.Position+=Vector3.Up*Mathf.Abs(Mathf.Sin(age*Mathf.Tau/1.2f))*.025f*delightWeight;alignSoles=false;}
            }
            foreach(var (name,side) in new[]{("PaddleL",-1),("PaddleR",1)})
                if(FindChild(name,true,false) is Node3D paw)paw.Rotation+=new Vector3(-joy*.16f-surpriseWeight*.2f*Mathf.Exp(-age*3),0,side*(joy*.14f+(-.07f*fearWeight)));
        }
        lastPresentationPose=poseSerial;
    }
    // The one place where a decision becomes the weights the eyes and the body are drawn from: the garden, the
    // school, expeditions and races ease into it; sport clips (their own clock, no eased layer) take it at once.
    private void EaseFace(TamagochiExpressionDecision face,float speed,float dt,bool snap=false)
    {
        float intensity=face.VisualIntensity;
        float To(float value,float target,float rate)=>snap ? target : Ease(value,target,rate,dt);
        float When(bool shown)=>shown ? intensity : 0;
        var e=face.Expression;
        visualIntensity=To(visualIntensity,intensity,speed);
        happyWeight=To(happyWeight,When(e is TamagochiExpression.Happy or TamagochiExpression.Delighted),speed);
        sadWeight=To(sadWeight,When(e==TamagochiExpression.Sad),speed);
        curiousWeight=To(curiousWeight,When(e==TamagochiExpression.Curious),speed);
        fearWeight=To(fearWeight,When(e==TamagochiExpression.Afraid),speed);
        surpriseWeight=To(surpriseWeight,When(e==TamagochiExpression.Surprised),speed);
        delightWeight=To(delightWeight,When(e==TamagochiExpression.Delighted),speed);
        annoyWeight=To(annoyWeight,When(e==TamagochiExpression.Annoyed),speed);
        angryWeight=To(angryWeight,When(e==TamagochiExpression.Angry),speed);
        tiredWeight=To(tiredWeight,When(e==TamagochiExpression.Sleepy && !eyesClosed),speed);
        sleepWeight=eyesClosed ? 1 : snap ? 0 : Ease(sleepWeight,0,10,dt);
        squintWeight=To(squintWeight,eyesSquint ? 1 : 0,10);
        // G.5A: a level lowered lid reads as displeasure whatever it was meant to be, so only the faces that need
        // a lid have one, and each has its own cut (ApplyEyeSurfaces): Annoyed and Angry fall towards the nose,
        // Sad and tired fall outwards, and concentration or interest keep the whole open eye.
        float lidsTarget=e switch{TamagochiExpression.Sleepy=>.46f,TamagochiExpression.Annoyed=>.30f,TamagochiExpression.Angry=>.36f,TamagochiExpression.Sad=>.14f,_=>0};
        lidWeight=To(lidWeight,lidsTarget*intensity,7);
    }
    private void UpdateHead(float dt,Node3D actor)
    {
        if(FindChild("HeadPivot",true,false) is not Node3D head)return;
        var desired=head.Quaternion;
        bool free=AllowsGaze;
        if(free && attention is {} target)
        {
            var frame=(Node3D)head.GetParent();
            var local=frame.GlobalBasis.Inverse()*(target-VisualEyes);
            float tilt=TamagochiExpressionLayer.IsFree(PoseKind) && !heldExternally ? -.06f*curiousWeight : 0;
            desired=Quaternion.FromEuler(new(Mathf.Clamp(-Mathf.Atan2(local.Y,new Vector2(local.X,local.Z).Length()),-.4f,.35f),Mathf.Clamp(Mathf.Atan2(local.X,local.Z),-.55f,.55f),tilt));
        }
        else if(free && PoseKind==TamagochiPoseKind.Idle && !heldExternally)
        {
            if(presentationClock>nextIdleLook)
            {
                nextIdleLook=presentationClock+2.5f+(float)microRandom.NextDouble()*4;
                idleYaw=((float)microRandom.NextDouble()-.5f)*.42f;idlePitch=-.06f+(float)microRandom.NextDouble()*.09f;
            }
            float lively=1+.1f*happyWeight;
            desired=Quaternion.FromEuler(new(idlePitch+(.1f*sadWeight),idleYaw*lively,-.06f*curiousWeight));
        }
        else if(free && PoseKind==TamagochiPoseKind.Walk && !heldExternally)
            desired=Quaternion.FromEuler(new(.1f*sadWeight,0,-.06f*curiousWeight));
        // Preserve the deliberately inverted swimming/crawling neck and the lying/rising choreography.
        bool compatible=free || PoseKind==TamagochiPoseKind.Thought;
        if(!headInitialized || !compatible || previousPose is TamagochiPoseKind.Sleep or TamagochiPoseKind.Rest or TamagochiPoseKind.Rise or TamagochiPoseKind.Water or TamagochiPoseKind.Crawl)
            previousHead=desired;
        else previousHead=previousHead.Normalized().Slerp(desired.Normalized(),1-Mathf.Exp(-(personality==null ? 7 : TamagochiExpressiveness.Response(personality))*dt)).Normalized();
        head.Quaternion=previousHead;headInitialized=true;ApplyIdleHead(head);
    }
    private void BlendLimbs(float dt)
    {
        bool upright=PoseKind is TamagochiPoseKind.Idle or TamagochiPoseKind.Walk or TamagochiPoseKind.Thought or TamagochiPoseKind.Interaction or TamagochiPoseKind.Held;
        // Letting go of an instrument, item or another Tamagochi's paw eases the arms back as well,
        // instead of snapping them from the grip to the free pose in one frame.
        bool wasUpright=previousPose is TamagochiPoseKind.Idle or TamagochiPoseKind.Walk or TamagochiPoseKind.Thought or TamagochiPoseKind.Interaction or TamagochiPoseKind.Grip or TamagochiPoseKind.Held;
        // Arms coming back to an upright pose from anything else (a climb, a jump, lying on the
        // grass, getting up) ease too; the feet keep their landing contact.
        bool armsReturning=upright && previousPose!=PoseKind;
        // Blending eases pose changes. In steady walking the step cycle is authored every frame and
        // a filter would drag planted feet forward, so it only covers the first moments of a walk.
        steadyWalk=PoseKind==TamagochiPoseKind.Walk && previousPose==TamagochiPoseKind.Walk ? steadyWalk+dt : 0;
        if(steadyWalk>.2f)upright=false;
        bool grip=TamagochiGrip.Owned(this);
        foreach(string name in new[]{"PaddleL","PaddleR","FootL","FootR"})
        {
            if(FindChild(name,true,false) is not Node3D limb)continue;
            var target=limb.Transform;
            bool arm=name.StartsWith("Paddle");
            if(poseInitialized && upright && flightWeight<=0 && (!arm || !grip) &&
                (wasUpright || armsReturning && arm) && !heldExternally && blendedLimbs.TryGetValue(limb,out var previous))
                limb.Transform=previous.InterpolateWith(target,1-Mathf.Exp(-(name.StartsWith("Foot") ? 26 : 18)*dt));
            blendedLimbs[limb]=limb.Transform;
        }
        previousPose=PoseKind;poseInitialized=true;
    }
    // One eye shape at a time, as SA2 swaps whole eye pictures: the open eye (with its lids), the smile arc, the
    // closed line or the squint. The open eye and a line are never shown together, so no expression can leave
    // fragments of another behind. Intensity only changes lids, slant and body gestures, never the shape mix.
    private enum EyeShape { Open, Smile, Closed, Squint }
    internal bool EyesSmile=>eyeShape==EyeShape.Smile;
    private EyeShape eyeShape;
    internal string EyeShapeName=>eyeShape.ToString();
    // The smile appears once the smoothed happy weight is clear, and leaves only well below that, so a mood near
    // the threshold cannot flicker between the two pictures.
    private const float SmileEnter=.30f, SmileExit=.18f;
    private readonly Dictionary<MeshInstance3D,float> lidSides=new();
    // Which side of the face an eye (or its rim) is on: its drawn centre, not the mesh origin, which imported eyes
    // share with the head. +1 = the Tamagochi's left (+X), -1 = right.
    private float EyeSide(MeshInstance3D mesh)
    {
        if(!lidSides.TryGetValue(mesh,out float side))
            lidSides[mesh]=side=ToLocal(mesh.ToGlobal(mesh.GetAabb().GetCenter())).X>=0 ? 1 : -1;
        return side;
    }
    private void ApplyEyeSurfaces()
    {
        float closed=eyesClosed ? 1 : Mathf.Max(sleepWeight,Mathf.SmoothStep(.75f,1,BlinkAmount));
        bool protectedPose=!TamagochiExpressionLayer.IsFree(PoseKind) || heldExternally;
        bool happyFace=Expression is TamagochiExpression.Happy or TamagochiExpression.Delighted;
        float sad=protectedPose && Expression!=TamagochiExpression.Sad ? 0 : sadWeight;
        float annoyed=protectedPose && Expression!=TamagochiExpression.Annoyed ? 0 : annoyWeight;
        float angry=protectedPose && Expression!=TamagochiExpression.Angry ? 0 : angryWeight;
        float curious=protectedPose && Expression!=TamagochiExpression.Curious ? 0 : curiousWeight;
        float tired=protectedPose && Expression!=TamagochiExpression.Sleepy ? 0 : tiredWeight;
        bool smile=eyesHappy || happyFace && happyWeight>=(eyeShape==EyeShape.Smile ? SmileExit : SmileEnter);
        eyeShape=closed>=.5f ? EyeShape.Closed : eyesSquint || squintWeight>=.5f ? EyeShape.Squint : smile ? EyeShape.Smile : EyeShape.Open;
        // Tired lids are not still: they sink and open again slowly, as if fighting sleep.
        float heavy=tired*.09f*Mathf.Sin(presentationClock*1.3f+individualPhase);
        float covered=Mathf.Max(BlinkAmount,Mathf.Max(0,lidWeight+heavy));
        foreach(var (mesh,lid) in lids)
        {
            float side=EyeSide(mesh);
            float opening=1-covered;
            // Concentration keeps the natural open eye. Only the upper lid can occlude it.
            mesh.MaterialOverride=opening<.999f ? lid.Half : lid.Original;
            lid.Half.SetShaderParameter("openness",opening);lid.Half.SetShaderParameter("opacity",1f);
            // Sadness and tiredness lower the outer corners; annoyance and anger (like a scolding) lower the inner
            // ones. The two must never share a direction, or a sad Tamagochi reads as a cross one.
            if(PoseKind!=TamagochiPoseKind.Distress)lid.Half.SetShaderParameter("slant",side*(.32f*annoyed+.52f*angry-.50f*sad-.36f*tired));
        }
        foreach(var (eye,shapes) in eyeShapes)
        {
            eye.Visible=eyeShape==EyeShape.Open;
            if(!eyeScales.TryGetValue(eye,out var rest))eyeScales[eye]=rest=eye.Scale;
            // Fear and surprise stretch the whole eye, interest opens it a little: the picture stays a complete open eye.
            eye.Scale=rest*new Vector3(1,1+.07f*Mathf.Max(fearWeight,surpriseWeight)+.04f*curious,1);
            shapes.Happy.Visible=eyeShape==EyeShape.Smile;shapes.Sleep.Visible=eyeShape==EyeShape.Closed;shapes.Squint.Visible=eyeShape==EyeShape.Squint;
        }
    }
    private void ConformStanceFeet()
    {
        if(!presentationPoseWritten || PoseKind is not (TamagochiPoseKind.Idle or TamagochiPoseKind.Walk or TamagochiPoseKind.Thought or TamagochiPoseKind.Interaction))return;
        foreach(var (foot,rest) in feet)
        {
            if(foot.Position.Y-rest.Y>.025f)continue; // Leave the swing foot free to clear the ground.
            var at=foot.GlobalPosition;
            var hit=GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.18f,at-Vector3.Up*.25f,1));
            if(hit.Count==0)continue;var normal=(Vector3)hit["normal"];
            if(normal.Y<.72f || normal.Y>.9999f)continue;
            var parent=(Node3D)foot.GetParent();var localNormal=(parent.GlobalBasis.Inverse()*normal).Normalized();
            var tilt=Quaternion.Identity.Slerp(new Quaternion(Vector3.Up,localNormal),.65f);
            foot.Quaternion=(tilt*foot.Quaternion).Normalized();
            float minimum=LowestSole(foot);
            if(minimum<float.MaxValue)foot.Position+=parent.GlobalBasis.Inverse()*(Vector3.Up*Mathf.Clamp(((Vector3)hit["position"]).Y+.003f-minimum,-.035f,.035f));
        }
    }
}
