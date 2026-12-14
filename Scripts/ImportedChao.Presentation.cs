using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Godot;

namespace Mori;

public partial class ImportedChao
{
    private PetState? personality;
    internal ChaoPoseKind PoseKind { get; private set; }
    internal ChaoExpression Expression { get; private set; }
    internal float BlinkAmount { get; private set; }
    internal float PresentationClock=>presentationClock;
    private Random microRandom=new(Guid.NewGuid().GetHashCode());
    private float presentationClock,blinkAt,blinkAge=-1,nextIdleLook,idleYaw,idlePitch;
    private float happyWeight,sleepWeight,squintWeight,lidWeight,sadWeight,curiousWeight,fearWeight,surpriseWeight,delightWeight,annoyWeight;
    private ChaoExpression requestedExpression;
    private ChaoAction? expressionAction;
    private float expressionUntil,expressionIntensity=1,visualIntensity;
    private ChaoPoseKind expressionPose;
    private bool blinkSuppressed;
    private ChaoExpressionDecision? expressionDecision;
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
    internal float BlinkDeadline=>blinkAt;
    internal PetState? PresentationState=>personality;
    internal ChaoExpressionDiagnostic ExpressionDiagnostics
    {
        get
        {
            var mood=personality?.Mood.Snapshot;var d=expressionDecision;
            return new(mood?.DominantEmotion,mood?.EmotionIntensity ?? 0,mood?.Valence ?? 0,mood?.Arousal ?? 0,
                Expression.ToString(),PoseKind.ToString(),d?.Source.ToString() ?? "Neutral",d?.PersonalityMultiplier ?? 1,
                d?.VisualIntensity ?? 0,visualIntensity,BlinkAmount,d?.ProtectedAnimation ?? !ChaoExpressionLayer.IsFree(PoseKind),d?.SuppressionReason ?? "Not yet presented",IdleGestureDiagnostics,VocalDiagnostics);
        }
    }
    private Vector3? attention;
    private readonly ChaoAttention attentionRequests=new();
    internal static object? VisualSnapshot(Node3D art,CharacterBody3D actor,ChaoAirPhase phase)=>
        art is ImportedChao model ? new
        {
            Visibility=ChaoPerception.LastStatus(actor), Pose=model.PoseKind.ToString(),RejectedPose=model.rejectedPose,
            SightEyes=ChaoPerception.LastEyes(actor),Channels=model.visualOwnership?.Snapshot(),
            AttentionOwner=model.attentionRequests.Owner, AttentionToken=model.attentionRequests.Token, AttentionPriority=model.attentionRequests.Priority,
            AttentionTarget=model.attention?.ToString(), AirPhase=phase.ToString(),
            GripOwner=ChaoGrip.Owned(art) ? ChaoGrip.For(art).Owner?.GetType().Name : null,
            ExpressionOwner=model.expressionAction?.Lifecycle?.Owns(model.expressionAction)==true ? model.expressionAction.Owner : null,
            SymbolOwner=model.GetNodeOrNull<EmotionOrb>("MoodOrb")?.IdeaOwner,
            Symbol=model.GetNodeOrNull<EmotionOrb>("MoodOrb")?.CurrentGlyph
        } : null;
    private Quaternion previousHead;
    private bool headInitialized,poseInitialized,heldExternally;
    private ChaoPoseKind previousPose;
    private readonly Dictionary<Node3D,Transform3D> blendedLimbs=new();
    private float steadyWalk;
    private readonly Dictionary<Node3D,Vector3> eyeScales=new();
    private float individualPhase,individualPace=1;
    private long poseSerial,lastPresentationPose;
    private ChaoExpression previousExpression;
    private float emotionSince;
    private Vector3 softRest;
    private bool softRestKnown;
    private bool presentationPoseWritten;
    private bool AllowsGaze => flightWeight<=0 &&
        PoseKind is ChaoPoseKind.Idle or ChaoPoseKind.Walk or ChaoPoseKind.Interaction or ChaoPoseKind.Grip or ChaoPoseKind.Held;
    private bool AllowsIdleOffsets => PoseKind==ChaoPoseKind.Idle && !heldExternally &&
        flightWeight<=0 && !sportMotionDriven && !ChaoGrip.Owned(this);
    // Transfer semantic state only. The replacement owns its freshly built joints,
    // geometry caches and transform history; its executor rebuilds the current pose.
    internal static void RebindPresentation(Node3D oldArt,Node3D newArt,bool preserveInteraction=true)
    {
        if(oldArt is not ImportedChao previous || newArt is not ImportedChao next)return;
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
        if(!preserveInteraction)return;
        next.flightClock=previous.flightClock;
        next.flightWeight=previous.flightWeight;
        next.flightBeat=previous.flightBeat;
        previous.attentionRequests.MoveCurrentTo(next.attentionRequests,next.presentationClock);
        if(previous.expressionAction?.Lifecycle?.Owns(previous.expressionAction)==true)
        {
            next.expressionAction=previous.expressionAction;
            next.requestedExpression=previous.requestedExpression;
            next.expressionUntil=previous.expressionUntil;
            next.expressionIntensity=previous.expressionIntensity;
            next.expressionPose=previous.expressionPose;
        }
        if(previous.GetNodeOrNull<EmotionOrb>("MoodOrb") is {} oldOrb && next.GetNodeOrNull<EmotionOrb>("MoodOrb") is {} newOrb)
            oldOrb.CopyReactionTo(newOrb);
    }
    internal static void BindPresentation(Node3D art,PetState state,bool held=false,string? id=null)
    {
        if(art is not ImportedChao model)return;
        if(model.personality==null)
        {
            model.blinkAge=-1;model.BlinkAmount=0;
            if(id!=null){int seed=17;foreach(char letter in id)seed=unchecked(seed*31+letter);model.microRandom=new(seed);}
            model.individualPhase=(float)model.microRandom.NextDouble()*Mathf.Tau;model.individualPace=.96f+(float)model.microRandom.NextDouble()*.08f;model.blinkAt=ChaoExpressiveness.BlinkDelay(model.microRandom,state);
        }
        if(model.idleGestures==null && !string.IsNullOrWhiteSpace(id))model.idleGestures=new(id);
        if(!string.IsNullOrWhiteSpace(id))model.BindVocal(id);
        model.personality=state;model.heldExternally=held;
    }
    private float protectedPoseAt=float.NegativeInfinity;
    private ChaoVisualOwnership? visualOwnership;
    internal ChaoVisualOwnership VisualOwnership=>visualOwnership??=new(this);
    private ChaoVisualOwnership.Lease? sleepOwnership;
    private const ChaoVisualChannels SleepBase=ChaoVisualChannels.Body|ChaoVisualChannels.Head|ChaoVisualChannels.Legs;
    private string? rejectedPose;
    private static bool ProtectsBase(ChaoPoseKind kind)=>kind is ChaoPoseKind.Sleep or ChaoPoseKind.Rise or
        ChaoPoseKind.Held or ChaoPoseKind.Distress or ChaoPoseKind.Air or ChaoPoseKind.Water;
    private bool BaseProtectedThisStep=>protectedPoseAt==presentationClock && ProtectsBase(PoseKind) ||
        sleepOwnership is {} lease && VisualOwnership.Owns(lease,SleepBase);
    internal static void FinishRise(Node3D art)
    {
        if(art is ImportedChao model && model.PoseKind==ChaoPoseKind.Rise)
            model.protectedPoseAt=float.NegativeInfinity;
        MovePose(art,0,false,false,false,false,false,false);
    }
    internal static bool CanResetGripPose(Node3D art)=>art is not ImportedChao model || !model.BaseProtectedThisStep;
    private bool CanApplyPose(ChaoPoseKind kind)
    {
        if(kind==ChaoPoseKind.Thought && ChaoGrip.Owned(this))
        {
            rejectedPose="Thought: physical grip owns the arms";
            return false;
        }
        if(kind is not (ChaoPoseKind.Idle or ChaoPoseKind.Walk or ChaoPoseKind.Thought or ChaoPoseKind.Grip or ChaoPoseKind.Interaction) ||
            !BaseProtectedThisStep)return true;
        rejectedPose=$"{kind}: {PoseKind} owns the base pose for this step";
        return false;
    }
    internal static bool Pose(Node3D art,ChaoPoseKind kind)
    {
        if(art is not ImportedChao model)return true;
        if(!model.CanApplyPose(kind))return false;
        if(kind==ChaoPoseKind.Sleep && model.GetParent() is CharacterBody3D actor &&
            model.GetTree().CurrentScene is GardenGame garden &&
            garden.IndividualActionFor(actor)?.Lifecycle.Current is {Type:"Sleep",Phase:ChaoActionPhase.Executing} action)
        {
            if(model.sleepOwnership?.Action!=action)model.sleepOwnership=model.VisualOwnership.Create("Sleep",action);
            if(!model.VisualOwnership.TryAcquire(model.sleepOwnership,SleepBase))return false;
        }
        else if(model.sleepOwnership is {} previous && kind!=ChaoPoseKind.Sleep)
        {
            model.VisualOwnership.Release(previous,SleepBase);
            model.sleepOwnership=null;
        }
        model.RestoreIdleGestureOffsets();
        if(kind!=ChaoPoseKind.Idle){model.idleGestures?.Cancel(model.presentationClock,"Protected "+kind);model.idleOffsets=default;}
        model.PoseKind=kind;model.poseSerial++;
        if(ProtectsBase(kind))model.protectedPoseAt=model.presentationClock;
        return true;
    }
    internal static void Attend(Node3D art,Vector3 point,int priority=50,float seconds=.25f,
        [CallerFilePath] string file="",[CallerMemberName] string member="")
        =>Attend(art,new ChaoAttentionOwner(System.IO.Path.GetFileNameWithoutExtension(file)+"."+member,Guid.Empty),point,priority,seconds);

    internal static void Attend(Node3D art,ChaoAttentionOwner owner,Vector3 point,int priority,float seconds=.25f,
        Node3D? target=null,ChaoAction? action=null)
    {
        if(art is not ImportedChao model || !point.IsFinite() || !float.IsFinite(seconds) || seconds<=0)return;
        model.attentionRequests.Set(owner,point,target,model.presentationClock+seconds,priority,action);
    }
    internal static void ReleaseAttention(Node3D art,ChaoAttentionOwner owner)
    {if(art is ImportedChao model)model.attentionRequests.Release(owner);}
    internal static void AttendPeer(ChaoIntroductions.Candidate viewer,ChaoIntroductions.Candidate peer,
        ChaoSharedAction? session,float height,int priority)
    {
        if(session?.MemberFor(viewer.Id)?.Action is {} action)
            Attend(viewer.Art,new(session.Executor,action.Id),Vector3.Up*height,priority,target:peer.Actor,action:action);
    }
    internal static void Express(Node3D art,ChaoExpression expression,float seconds=.3f,float intensity=1,ChaoAction? action=null)
    {
        if(art is not ImportedChao model)return;
        if(action!=null && action.Lifecycle?.Owns(action)!=true)return;
        model.expressionAction=action;
        model.expressionPose=model.PoseKind;model.requestedExpression=expression;model.expressionUntil=model.presentationClock+seconds;model.expressionIntensity=Mathf.Clamp(intensity,0,1);
    }
    private static float Ease(float value,float target,float speed,float dt)=>Mathf.Lerp(value,target,1-Mathf.Exp(-speed*dt));
    private void UpdatePresentation(float dt,Node3D actor)
    {
        presentationClock+=dt;
        attention=attentionRequests.Resolve(presentationClock);
        if(PoseKind!=ChaoPoseKind.Held){heldFace=ChaoExpression.Neutral;heldIntensity=0;HeldReason="";heldInputs=null;}
        presentationPoseWritten=poseSerial!=lastPresentationPose;
        expressionDecision=ChaoExpressionLayer.Evaluate(PoseKind,eyesClosed,eyesSquint,eyesHalf,eyesHappy,heldExternally,
            personality?.Mood.Snapshot,personality?.Personality,presentationClock<expressionUntil &&
                (expressionAction==null || expressionAction.Lifecycle?.Owns(expressionAction)==true) ? requestedExpression : null,expressionIntensity,expressionPose,
            moodFromReaction:personality?.Mood.DecidingReaction!=null,heldComfort:heldFace,heldComfortIntensity:heldIntensity);
        Expression=expressionDecision.Expression;
        if(Expression!=previousExpression){emotionSince=presentationClock;previousExpression=Expression;}
        float speed=personality==null ? 7 : ChaoExpressiveness.Response(personality);
        visualIntensity=Ease(visualIntensity,expressionDecision.VisualIntensity,speed,dt);
        happyWeight=Ease(happyWeight,Expression is ChaoExpression.Happy or ChaoExpression.Delighted ? expressionDecision.VisualIntensity : 0,speed,dt);
        sadWeight=Ease(sadWeight,Expression==ChaoExpression.Sad ? expressionDecision.VisualIntensity : 0,speed,dt);
        curiousWeight=Ease(curiousWeight,Expression==ChaoExpression.Curious ? expressionDecision.VisualIntensity : 0,speed,dt);
        fearWeight=Ease(fearWeight,Expression==ChaoExpression.Afraid ? expressionDecision.VisualIntensity : 0,speed,dt);
        surpriseWeight=Ease(surpriseWeight,Expression==ChaoExpression.Surprised ? expressionDecision.VisualIntensity : 0,speed,dt);
        delightWeight=Ease(delightWeight,Expression==ChaoExpression.Delighted ? expressionDecision.VisualIntensity : 0,speed,dt);
        annoyWeight=Ease(annoyWeight,Expression==ChaoExpression.Annoyed ? expressionDecision.VisualIntensity : 0,speed,dt);
        sleepWeight=eyesClosed ? 1 : Ease(sleepWeight,0,10,dt);
        squintWeight=Ease(squintWeight,eyesSquint ? 1 : 0,10,dt);
        // Sleepy: heavy level lids. Annoyed: lower lids with the inner slant (see ApplyEyeSurfaces), so the two
        // no longer look alike and a drowsy Chao does not read as a cross one.
        float lidsTarget=Expression==ChaoExpression.Sleepy ? .5f : Expression==ChaoExpression.Annoyed ? .38f : Expression==ChaoExpression.Sad ? .25f : Expression==ChaoExpression.Focused ? .22f : 0;
        lidWeight=Ease(lidWeight,lidsTarget*expressionDecision.VisualIntensity,7,dt);
        bool suppress=eyesClosed || eyesSquint;
        if(suppress)blinkAge=-1;
        else if(blinkSuppressed)blinkAt=presentationClock+ChaoExpressiveness.BlinkDelay(microRandom,personality);
        blinkSuppressed=suppress;
        // Only open eyes blink; a smile, a squint or closed eyes keep their own picture.
        if(presentationClock>=blinkAt && blinkAge<0 && !suppress && eyeShape==EyeShape.Open)blinkAge=0;
        BlinkAmount=0;
        if(blinkAge>=0)
        {
            blinkAge+=dt;BlinkAmount=Mathf.Clamp(Mathf.Sin(Mathf.Clamp(blinkAge/.19f,0,1)*Mathf.Pi),0,1);
            if(blinkAge>=.19f){blinkAge=-1;blinkAt=presentationClock+ChaoExpressiveness.BlinkDelay(microRandom,personality);}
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
                if(Expression==ChaoExpression.Delighted && age<1.2f){softBody.Position+=Vector3.Up*Mathf.Abs(Mathf.Sin(age*Mathf.Tau/1.2f))*.025f*delightWeight;alignSoles=false;}
            }
            foreach(var (name,side) in new[]{("PaddleL",-1),("PaddleR",1)})
                if(FindChild(name,true,false) is Node3D paw)paw.Rotation+=new Vector3(-joy*.16f-surpriseWeight*.2f*Mathf.Exp(-age*3),0,side*(joy*.14f+(-.07f*fearWeight)));
        }
        lastPresentationPose=poseSerial;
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
            float tilt=ChaoExpressionLayer.IsFree(PoseKind) && !heldExternally ? -.06f*curiousWeight : 0;
            desired=Quaternion.FromEuler(new(Mathf.Clamp(-Mathf.Atan2(local.Y,new Vector2(local.X,local.Z).Length()),-.4f,.35f),Mathf.Clamp(Mathf.Atan2(local.X,local.Z),-.55f,.55f),tilt));
        }
        else if(free && PoseKind==ChaoPoseKind.Idle && !heldExternally)
        {
            if(presentationClock>nextIdleLook)
            {
                nextIdleLook=presentationClock+2.5f+(float)microRandom.NextDouble()*4;
                idleYaw=((float)microRandom.NextDouble()-.5f)*.42f;idlePitch=-.06f+(float)microRandom.NextDouble()*.09f;
            }
            float lively=1+.1f*happyWeight;
            desired=Quaternion.FromEuler(new(idlePitch+(.1f*sadWeight),idleYaw*lively,-.06f*curiousWeight));
        }
        else if(free && PoseKind==ChaoPoseKind.Walk && !heldExternally)
            desired=Quaternion.FromEuler(new(.1f*sadWeight,0,-.06f*curiousWeight));
        // Preserve the deliberately inverted swimming/crawling neck and the lying/rising choreography.
        bool compatible=free || PoseKind==ChaoPoseKind.Thought;
        if(!headInitialized || !compatible || previousPose is ChaoPoseKind.Sleep or ChaoPoseKind.Rest or ChaoPoseKind.Rise or ChaoPoseKind.Water or ChaoPoseKind.Crawl)
            previousHead=desired;
        else previousHead=previousHead.Normalized().Slerp(desired.Normalized(),1-Mathf.Exp(-(personality==null ? 7 : ChaoExpressiveness.Response(personality))*dt)).Normalized();
        head.Quaternion=previousHead;headInitialized=true;ApplyIdleHead(head);
    }
    private void BlendLimbs(float dt)
    {
        bool upright=PoseKind is ChaoPoseKind.Idle or ChaoPoseKind.Walk or ChaoPoseKind.Thought or ChaoPoseKind.Interaction or ChaoPoseKind.Held;
        // Letting go of an instrument, item or another Chao's paw eases the arms back as well,
        // instead of snapping them from the grip to the free pose in one frame.
        bool wasUpright=previousPose is ChaoPoseKind.Idle or ChaoPoseKind.Walk or ChaoPoseKind.Thought or ChaoPoseKind.Interaction or ChaoPoseKind.Grip or ChaoPoseKind.Held;
        // Arms coming back to an upright pose from anything else (a climb, a jump, lying on the
        // grass, getting up) ease too; the feet keep their landing contact.
        bool armsReturning=upright && previousPose!=PoseKind;
        // Blending eases pose changes. In steady walking the step cycle is authored every frame and
        // a filter would drag planted feet forward, so it only covers the first moments of a walk.
        steadyWalk=PoseKind==ChaoPoseKind.Walk && previousPose==ChaoPoseKind.Walk ? steadyWalk+dt : 0;
        if(steadyWalk>.2f)upright=false;
        bool grip=ChaoGrip.Owned(this);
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
    private EyeShape eyeShape;
    internal string EyeShapeName=>eyeShape.ToString();
    // The smile appears once the smoothed happy weight is clear, and leaves only well below that, so a mood near
    // the threshold cannot flicker between the two pictures.
    private const float SmileEnter=.30f, SmileExit=.18f;
    private readonly Dictionary<MeshInstance3D,float> lidSides=new();
    // Which side of the face an eye (or its rim) is on: its drawn centre, not the mesh origin, which imported eyes
    // share with the head. +1 = the Chao's left (+X), -1 = right.
    private float EyeSide(MeshInstance3D mesh)
    {
        if(!lidSides.TryGetValue(mesh,out float side))
            lidSides[mesh]=side=ToLocal(mesh.ToGlobal(mesh.GetAabb().GetCenter())).X>=0 ? 1 : -1;
        return side;
    }
    private void ApplyEyeSurfaces()
    {
        float closed=eyesClosed ? 1 : Mathf.Max(sleepWeight,Mathf.SmoothStep(.75f,1,BlinkAmount));
        bool protectedPose=!ChaoExpressionLayer.IsFree(PoseKind) || heldExternally;
        bool happyFace=Expression is ChaoExpression.Happy or ChaoExpression.Delighted;
        float sad=protectedPose && Expression!=ChaoExpression.Sad ? 0 : sadWeight;
        float annoyed=protectedPose && Expression!=ChaoExpression.Annoyed ? 0 : annoyWeight;
        float curious=protectedPose && Expression!=ChaoExpression.Curious ? 0 : curiousWeight;
        bool smile=eyesHappy || happyFace && happyWeight>=(eyeShape==EyeShape.Smile ? SmileExit : SmileEnter);
        eyeShape=closed>=.5f ? EyeShape.Closed : eyesSquint || squintWeight>=.5f ? EyeShape.Squint : smile ? EyeShape.Smile : EyeShape.Open;
        float covered=Mathf.Max(BlinkAmount,lidWeight);
        foreach(var (mesh,lid) in lids)
        {
            float side=EyeSide(mesh);
            float opening=1-Mathf.Max(covered,side<0 ? .12f*curious : 0);
            mesh.MaterialOverride=opening<.999f ? lid.Half : lid.Original;
            lid.Half.SetShaderParameter("openness",opening);lid.Half.SetShaderParameter("opacity",1f);
            // Sadness lowers the outer corners; annoyance (like a scolding) lowers the inner ones. The two must
            // never share a direction, or a sad Chao reads as a cross one.
            if(PoseKind!=ChaoPoseKind.Distress)lid.Half.SetShaderParameter("slant",side*(.16f*annoyed-.18f*sad));
        }
        foreach(var (eye,shapes) in eyeShapes)
        {
            eye.Visible=eyeShape==EyeShape.Open;
            if(!eyeScales.TryGetValue(eye,out var rest))eyeScales[eye]=rest=eye.Scale;
            eye.Scale=rest*new Vector3(1,1+(.07f*Mathf.Max(fearWeight,surpriseWeight)),1);
            shapes.Happy.Visible=eyeShape==EyeShape.Smile;shapes.Sleep.Visible=eyeShape==EyeShape.Closed;shapes.Squint.Visible=eyeShape==EyeShape.Squint;
        }
    }
    private void ConformStanceFeet()
    {
        if(!presentationPoseWritten || PoseKind is not (ChaoPoseKind.Idle or ChaoPoseKind.Walk or ChaoPoseKind.Thought or ChaoPoseKind.Interaction))return;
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
