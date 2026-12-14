using System.Runtime.CompilerServices;
using Godot;

namespace Mori;

// Shared paw grip. Exactly one owner (an executor or a played item) drives a Chao's arm pose
// while it holds something; idle, walk and gesture layers leave the arms to that owner. The
// phases of a pickup are the same for every item: the caller walks up (approach), then
// Prepare (bend, paws open), Reach (paws travel to the contact points), contact and grab,
// Lift, Hold/use, Lower and release, Return to the ordinary pose. Reach uses the model's own
// arms (ImportedChao.ReachPaw): never stretched or scaled; a point beyond the natural arm is
// simply not reachable, so an item is grabbed only where the paws really touch it.
internal sealed class ChaoGrip
{
    internal enum Phase { Free, Prepare, Reach, Lift, Hold, Lower, Return }
    private static readonly ConditionalWeakTable<Node3D,ChaoGrip> grips=new();
    internal static ChaoGrip For(Node3D art)=>grips.GetValue(art,_=>new());
    internal static bool Owned(Node3D art)=>grips.TryGetValue(art,out var grip) && grip.Owner!=null;
    internal static bool OwnedBy(Node3D art,object owner)=>grips.TryGetValue(art,out var grip) && ReferenceEquals(grip.Owner,owner);
    internal object? Owner {get;private set;}
    internal object? Token {get;private set;}
    internal bool IsOwner(object owner)=>ReferenceEquals(Owner,owner);
    internal Phase Stage {get;private set;}
    internal float StageTime {get;private set;}
    internal int Claims {get;private set;}
    internal int Releases {get;private set;}
    // Seconds of each pickup phase (shared by every item that uses the grip).
    internal const float PrepareSeconds=.30f, ReachSeconds=.28f, LiftSeconds=.45f, LowerSeconds=.40f;

    internal bool Claim(object owner)
    {
        if(Owner!=null && !ReferenceEquals(Owner,owner))return false;
        if(Owner==null){Owner=owner;Token=new();Claims++;Stage=Phase.Prepare;StageTime=0;}
        return true;
    }
    internal void Enter(object owner,Phase phase){if(ReferenceEquals(Owner,owner) && Stage!=phase){Stage=phase;StageTime=0;}}
    internal void Tick(object owner,float dt){if(ReferenceEquals(Owner,owner))StageTime+=dt;}
    // Gives the arms back: grip state reset, body upright, and the ordinary pose eases back in
    // (PauseAfterAction blends the arms instead of snapping them).
    internal void Release(object owner,Node3D? art)
    {
        if(!ReferenceEquals(Owner,owner))return;
        Owner=null;Token=null;Stage=Phase.Free;StageTime=0;Releases++;
        if(art!=null && GodotObject.IsInstanceValid(art) && ImportedChao.CanResetGripPose(art))
        {art.Rotation=Vector3.Zero;ImportedChao.StandForAction(art);ImportedChao.PauseAfterAction(art);}
    }
    private static bool CanWrite(Node3D art,object? token)=>grips.TryGetValue(art,out var grip) ?
        ReferenceEquals(grip.Token,token) : token==null;

    // Shoulder joint (world) and the farthest natural reach of one paw from it.
    internal static bool Shoulder(Node3D art,bool right,out Vector3 joint,out float reach)
    {
        joint=default;reach=0;
        if(art.FindChild(right ? "PaddleR" : "PaddleL",true,false) is not Node3D paw || paw.GetParent() is not Node3D parent)return false;
        var (pivot,_,length)=ImportedChao.ArmAtRest(art,paw);
        joint=parent.ToGlobal(pivot);reach=length*parent.GlobalBasis.Scale.Y*(1+ImportedChao.ArmGive);
        return true;
    }
    // How far the worse of two contact points lies outside natural reach (0 when both are
    // reachable): beyond the arm's full give, or closer to the shoulder than the arm can fold.
    internal static float Shortfall(Node3D art,Vector3 left,Vector3 right)
    {
        if(!Shoulder(art,false,out var l,out float lr) || !Shoulder(art,true,out var r,out float rr))return float.PositiveInfinity;
        static float Out(Vector3 joint,float reach,Vector3 at)
        {
            float d=joint.DistanceTo(at),fold=reach*(1-ImportedChao.ArmFold)/(1+ImportedChao.ArmGive);
            return Mathf.Max(0,Mathf.Max(d-reach,fold-d));
        }
        return Mathf.Max(Out(l,lr,left),Out(r,rr,right));
    }
    internal const float ContactTolerance=.006f;
    internal static bool Reachable(Node3D art,Vector3 left,Vector3 right)=>Shortfall(art,left,right)<=ContactTolerance;
    // Paws toward two contacts (weight 0..1 blends from the current pose); returns the larger gap left.
    internal static float TwoPaws(Node3D art,Vector3 left,Vector3 right,float weight,object? token=null)
    {
        if(!CanWrite(art,token) || !ImportedChao.CanResetGripPose(art))return float.PositiveInfinity;
        ImportedChao.Pose(art,ChaoPoseKind.Grip);
        float gap=0;
        if(art.FindChild("PaddleL",true,false) is Node3D l)gap=Mathf.Max(gap,ImportedChao.ReachPaw(art,l,left,weight));
        if(art.FindChild("PaddleR",true,false) is Node3D r)gap=Mathf.Max(gap,ImportedChao.ReachPaw(art,r,right,weight));
        return gap;
    }
    // One paw toward a contact (a rattle handle); the other paw keeps its pose.
    internal static float OnePaw(Node3D art,Vector3 contact,bool right,float weight,object? token=null)
    {
        if(!CanWrite(art,token) || !ImportedChao.CanResetGripPose(art))return float.PositiveInfinity;
        ImportedChao.Pose(art,ChaoPoseKind.Grip);
        return art.FindChild(right ? "PaddleR" : "PaddleL",true,false) is Node3D paw ? ImportedChao.ReachPaw(art,paw,contact,weight) : 0;
    }
    // Bends the body forward about the feet (rotation only, nothing scaled) so the shoulders
    // come down toward a low item, and lets the head follow the item.
    internal static void Bend(Node3D art,float lean,Vector3 look,object? token=null)
    {
        if(!CanWrite(art,token) || !ImportedChao.CanResetGripPose(art))return;
        ImportedChao.MovePose(art,0,false,false,false,false,false,false);
        art.Rotation=new(lean,0,0);
        Look(art,look);
    }
    // Eyes on a held or low item without dropping the chin into it: the gaze is kept at or
    // above chest height (a large item close in front would otherwise meet the lowered head).
    internal const float LookDown=.35f;
    internal static void Look(Node3D art,Vector3 item,int priority=75)
    {
        if(art.GetParent() is Node3D actor)
        {
            var size=ToyCar.BodySize(art);item.Y=Mathf.Max(item.Y,actor.GlobalPosition.Y+.2f*size.Y);
            // The head also tilts down at most LookDown: a child's large head would otherwise
            // bring its face onto a ball held close in front.
            float eye=actor.GlobalPosition.Y+.55f*size.Y;var flat=item-actor.GlobalPosition;flat.Y=0;
            item.Y=Mathf.Max(item.Y,eye-flat.Length()*Mathf.Tan(LookDown));
        }
        ImportedChao.Attend(art,item,priority);
    }
}
