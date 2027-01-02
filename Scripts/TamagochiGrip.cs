using System.Runtime.CompilerServices;
using Godot;

namespace Mori;

// Shared paw grip. Exactly one owner (an executor or a played item) drives a Tamagochi's arm pose
// while it holds something; idle, walk and gesture layers leave the arms to that owner. The
// phases of a pickup are the same for every item: the caller walks up (approach), then
// Prepare (bend, paws open), Reach (paws travel to the contact points), contact and grab,
// Lift, Hold/use, Lower and release, Return to the ordinary pose. Reach uses the model's own
// arms (ImportedTamagochi.ReachPaw): never stretched or scaled; a point beyond the natural arm is
// simply not reachable, so an item is grabbed only where the paws really touch it.
internal sealed class TamagochiGrip
{
    internal enum Phase { Free, Prepare, Reach, Lift, Hold, Lower, Return }
    private static readonly ConditionalWeakTable<Node3D,TamagochiGrip> grips=new();
    internal static TamagochiGrip For(Node3D art)=>grips.GetValue(art,model=>new(model));
    private readonly Node3D model;
    private TamagochiGrip(Node3D model)=>this.model=model;
    internal static bool Owned(Node3D art)=>grips.TryGetValue(art,out var grip) && grip.Owns(grip.Token);
    internal static bool OwnedBy(Node3D art,object owner)=>grips.TryGetValue(art,out var grip) && grip.IsOwner(owner);
    internal object? Owner {get;private set;}
    [System.Flags]
    internal enum Hands { Left=1, Right=2, Both=Left|Right }
    internal sealed record Lease(TamagochiGrip Grip, object Owner, Hands Hands, TamagochiVisualOwnership.Lease Channels);
    private TamagochiVisualOwnership? ownership;
    private TamagochiVisualOwnership Ownership=>ownership??=(model is ImportedTamagochi art ? art.VisualOwnership : new(model));
    private static TamagochiVisualChannels Mask(Hands hands)=>
        ((hands & Hands.Left)!=0 ? TamagochiVisualChannels.LeftArm : TamagochiVisualChannels.None) |
        ((hands & Hands.Right)!=0 ? TamagochiVisualChannels.RightArm : TamagochiVisualChannels.None);
    internal Lease? Token {get;private set;}
    internal static bool OwnsArm(Node3D art,bool right)=>grips.TryGetValue(art,out var grip) &&
        grip.Token is {} lease && grip.Owns(lease) && (lease.Hands & (right ? Hands.Right : Hands.Left))!=0;
    internal bool IsOwner(object owner)=>ReferenceEquals(Owner,owner) && Owns(Token);
    internal Phase Stage {get;private set;}
    internal float StageTime {get;private set;}
    internal int Claims {get;private set;}
    internal int Releases {get;private set;}
    // Seconds of each pickup phase (shared by every item that uses the grip).
    internal const float PrepareSeconds=.30f, ReachSeconds=.28f, LiftSeconds=.45f, LowerSeconds=.40f;

    // A grip moved to a replacement model (ImportedTamagochi.RebindPresentation): the owner's lease
    // resolves to its successor, so the item's executor keeps writing through the same token and
    // its next contact is computed with the new model's own arms.
    private static readonly ConditionalWeakTable<Lease,Lease> successors=new();
    internal static int Transfers { get; private set; }
    private static Lease Latest(Lease lease){while(successors.TryGetValue(lease,out var next))lease=next;return lease;}
    internal static Lease? Current(Lease? lease)=>lease==null ? null : Latest(lease);
    internal static bool Transfer(Node3D oldArt,Node3D newArt)
    {
        if(!grips.TryGetValue(oldArt,out var old) || old.Token is not {} lease ||
            !old.Ownership.Held(lease.Channels,Mask(lease.Hands)))return false;
        var next=For(newArt);
        if(next.Claim(lease.Owner,lease.Hands,lease.Channels.Action) is not {} moved)return false;
        next.Stage=old.Stage;next.StageTime=old.StageTime;
        successors.AddOrUpdate(lease,moved);
        old.Release(lease,null,resetPose:false);
        Transfers++;
        return true;
    }
    internal Lease? Claim(object owner,Hands hands=Hands.Both,TamagochiAction? action=null)
    {
        if(hands is not (Hands.Left or Hands.Right or Hands.Both))return null;
        if(Token is {} current)
        {
            if(Owns(current))return ReferenceEquals(current.Owner,owner) && current.Hands==hands ? current : null;
            Release(current,null,resetPose:false);
        }
        var channels=Ownership.Create(owner.GetType().Name,action);
        if(!Ownership.TryAcquire(channels,Mask(hands)))return null;
        Owner=owner;Token=new(this,owner,hands,channels);Claims++;Stage=Phase.Prepare;StageTime=0;
        return Token;
    }
    internal bool Owns(Lease? lease)
    {
        if(lease!=null && !ReferenceEquals(lease.Grip,this))return false;
        lease=Current(lease);
        if(lease!=null && !ReferenceEquals(lease.Grip,this))return lease.Grip.Owns(lease);
        return lease!=null && ReferenceEquals(Token,lease) && Ownership.Owns(lease.Channels,Mask(lease.Hands));
    }
    internal void Enter(Lease? lease,Phase phase)
    {
        lease=Current(lease);
        if(lease!=null && !ReferenceEquals(lease.Grip,this)){lease.Grip.Enter(lease,phase);return;}
        if(Owns(lease) && Stage!=phase){Stage=phase;StageTime=0;}
    }
    internal void Tick(Lease? lease,float dt)
    {
        lease=Current(lease);
        if(lease!=null && !ReferenceEquals(lease.Grip,this)){lease.Grip.Tick(lease,dt);return;}
        if(Owns(lease))StageTime+=dt;
    }
    internal void Release(Lease? lease,Node3D? art,bool resetPose=true)
    {
        var latest=Current(lease);
        if(latest!=null && !ReferenceEquals(latest.Grip,this))
        {
            if(ReferenceEquals(lease!.Grip,this))latest.Grip.Release(latest,art==null || art==model ? null : art,resetPose);
            return;
        }
        lease=latest;
        if(lease==null || !ReferenceEquals(Token,lease) || art!=null && (!grips.TryGetValue(art,out var bound) || bound!=this))return;
        bool wasCurrent=Owns(lease);
        Ownership.Release(lease!.Channels,Mask(lease.Hands));
        Owner=null;Token=null;Stage=Phase.Free;StageTime=0;Releases++;
        if(wasCurrent && resetPose && art!=null && GodotObject.IsInstanceValid(art) && ImportedTamagochi.CanResetGripPose(art))
        {art.Rotation=Vector3.Zero;ImportedTamagochi.StandForAction(art);ImportedTamagochi.PauseAfterAction(art);}
    }
    private static bool CanWrite(Node3D art,Lease? lease,Hands hands)
    {
        lease=Current(lease);
        return lease!=null && grips.TryGetValue(art,out var grip) && ReferenceEquals(lease.Grip,grip) &&
            grip.Owns(lease) && (lease.Hands & hands)==hands;
    }
    internal static bool Authorizes(Node3D art,Lease lease,Hands hands)=>CanWrite(art,lease,hands);

    // Shoulder joint (world) and the farthest natural reach of one paw from it.
    internal static bool Shoulder(Node3D art,bool right,out Vector3 joint,out float reach)
    {
        joint=default;reach=0;
        if(art.FindChild(right ? "PaddleR" : "PaddleL",true,false) is not Node3D paw || paw.GetParent() is not Node3D parent)return false;
        var (pivot,_,length)=ImportedTamagochi.ArmAtRest(art,paw);
        joint=parent.ToGlobal(pivot);reach=length*parent.GlobalBasis.Scale.Y*(1+ImportedTamagochi.ArmGive);
        return true;
    }
    // How far the worse of two contact points lies outside natural reach (0 when both are
    // reachable): beyond the arm's full give, or closer to the shoulder than the arm can fold.
    // Measured in the shoulder's own space, as ReachPaw moves the paw: a grown body is longer than it is deep, so its
    // arm reaches less far forward than up.
    internal static float Shortfall(Node3D art,Vector3 left,Vector3 right)
    {
        return Mathf.Max(Out(false,left),Out(true,right));
        float Out(bool isRight,Vector3 at)
        {
            if(art.FindChild(isRight ? "PaddleR" : "PaddleL",true,false) is not Node3D paw || paw.GetParent() is not Node3D parent)return float.PositiveInfinity;
            var (pivot,_,length)=ImportedTamagochi.ArmAtRest(art,paw);var toward=parent.ToLocal(at)-pivot;float d=toward.Length();
            float beyond=Mathf.Max(d-length*(1+ImportedTamagochi.ArmGive),length*(1-ImportedTamagochi.ArmFold)-d);
            return beyond<=0 ? 0 : d<1e-5f ? beyond*parent.GlobalBasis.Scale.Y : (parent.GlobalBasis*(toward/d*beyond)).Length();
        }
    }
    internal const float ContactTolerance=.006f;
    internal static bool Reachable(Node3D art,Vector3 left,Vector3 right)=>Shortfall(art,left,right)<=ContactTolerance;
    // Paws toward two contacts (weight 0..1 blends from the current pose); returns the larger gap left.
    internal static float TwoPaws(Node3D art,Vector3 left,Vector3 right,float weight,Lease? token)
    {
        if(!CanWrite(art,token,Hands.Both) || !ImportedTamagochi.CanResetGripPose(art))return float.PositiveInfinity;
        if(!ImportedTamagochi.Pose(art,TamagochiPoseKind.Grip))return float.PositiveInfinity;
        return ApplyTwoPaws(art,left,right,weight);
    }
    internal static float ClimbingPaws(ImportedTamagochi art,Vector3 left,Vector3 right,Lease token)
    {
        if(art.PoseKind!=TamagochiPoseKind.Air || !CanWrite(art,token,Hands.Both))return float.PositiveInfinity;
        return ApplyTwoPaws(art,left,right,1);
    }
    private static float ApplyTwoPaws(Node3D art,Vector3 left,Vector3 right,float weight)
    {
        float gap=0;
        if(art.FindChild("PaddleL",true,false) is Node3D l)gap=Mathf.Max(gap,ImportedTamagochi.ReachPaw(art,l,left,weight));
        if(art.FindChild("PaddleR",true,false) is Node3D r)gap=Mathf.Max(gap,ImportedTamagochi.ReachPaw(art,r,right,weight));
        return gap;
    }
    // One paw toward a contact (a rattle handle); the other paw keeps its pose.
    internal static float OnePaw(Node3D art,Vector3 contact,bool right,float weight,Lease? token,float stretch=ImportedTamagochi.ArmGive)
    {
        if(!CanWrite(art,token,right ? Hands.Right : Hands.Left) || !ImportedTamagochi.CanResetGripPose(art))return float.PositiveInfinity;
        if(!ImportedTamagochi.Pose(art,TamagochiPoseKind.Grip))return float.PositiveInfinity;
        return art.FindChild(right ? "PaddleR" : "PaddleL",true,false) is Node3D paw ? ImportedTamagochi.ReachPaw(art,paw,contact,weight,stretch) : 0;
    }
    // Bends the body forward about the feet (rotation only, nothing scaled) so the shoulders
    // come down toward a low item, and lets the head follow the item.
    internal static void Bend(Node3D art,float lean,Vector3 look,Lease? token)
    {
        if(!CanWrite(art,token,Hands.Both) || !ImportedTamagochi.CanResetGripPose(art))return;
        ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);
        art.Rotation=new(lean,0,0);
        Look(art,Current(token)!.Owner,look);
    }
    // Eyes on a held or low item without dropping the chin into it: the gaze is kept at or
    // above chest height (a large item close in front would otherwise meet the lowered head).
    internal const float LookDown=.35f;
    internal static void Look(Node3D art,object owner,Vector3 item,int priority=75)
    {
        if(art.GetParent() is Node3D actor)
        {
            var size=ToyCar.BodySize(art);item.Y=Mathf.Max(item.Y,actor.GlobalPosition.Y+.2f*size.Y);
            // The head also tilts down at most LookDown: a child's large head would otherwise
            // bring its face onto a ball held close in front.
            float eye=actor.GlobalPosition.Y+.55f*size.Y;var flat=item-actor.GlobalPosition;flat.Y=0;
            item.Y=Mathf.Max(item.Y,eye-flat.Length()*Mathf.Tan(LookDown));
        }
        ImportedTamagochi.Attend(art,owner,item,priority);
    }
}

// The one way an executor keeps a grip for the whole time it handles an item: claimed on the
// current model (optionally scoped to its action), kept across frames and phases, re-claimed on a
// replacement model and released by the owner when the item leaves the paws.
internal sealed class TamagochiGripHolder(object owner,TamagochiGrip.Hands hands=TamagochiGrip.Hands.Both)
{
    private TamagochiGrip.Lease? lease;
    internal TamagochiGrip.Lease? Lease=>TamagochiGrip.Current(lease);
    internal TamagochiGrip.Lease? Hold(Node3D art,TamagochiAction? action=null,TamagochiGrip.Phase phase=TamagochiGrip.Phase.Hold)
    {
        if(Lease is {} current && TamagochiGrip.Authorizes(art,current,hands) &&
            (action==null || ReferenceEquals(current.Channels.Action,action)))
        {current.Grip.Enter(current,phase);return current;}
        Release();
        lease=TamagochiGrip.For(art).Claim(owner,hands,action);
        lease?.Grip.Enter(lease,phase);
        return lease;
    }
    internal void Release()
    {
        if(Lease is {} current)current.Grip.Release(current,null,resetPose:false);
        lease=null;
    }
}
