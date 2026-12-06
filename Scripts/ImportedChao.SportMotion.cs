using System.Collections.Generic;
using Godot;

namespace Mori;

// Eyes for poses driven by sport clips (the ordinary expression layer is paused there).
public enum SportFace { Neutral,Focused,Closed,Happy,Sad,Tired,Hurt,Surprised }

public partial class ImportedChao
{
    private bool sportMotionDriven;
    private Vector3 sportBaseScale;
    private readonly Dictionary<string,(Node3D Node,Transform3D Home)> sportJoints=new();
    internal static void PrepareSportRig(ImportedChao art)
    {
        art.RestoreIdleGestureOffsets(); // Capture/use the authored rig, never a decorative Idle offset.
        if(art.sportJoints.Count>0)return;art.sportBaseScale=art.Scale;
        foreach(string name in new[]{"PaddleL","PaddleR","FootL","FootR","HeadPivot"})
            if(art.FindChild(name,true,false) is Node3D joint)art.sportJoints[name]=(joint,joint.Transform);
    }
    // Hands a model that played sport clips back to the ordinary poses: joints at home, base scale.
    internal static void EndSportMotion(ImportedChao art)
    {
        if(!art.sportMotionDriven)return;
        art.sportMotionDriven=false;
        foreach(var (node,home) in art.sportJoints.Values)node.Transform=home;
        if(art.sportBaseScale!=Vector3.Zero)art.Scale=art.sportBaseScale;
    }
    internal static SportPose ApplySportMotion(ImportedChao art,SportMotion clip,float seconds,bool mirror=false)=>ApplySportPose(art,clip.At(seconds),mirror);
    // Paddles hang from their shoulder joint node (ImportedChao.Build), so they turn about their origin.
    private static float JointLift(string name)=>0; // feet hang from their joint node too (HipJoint)
    internal static SportPose ApplySportPose(ImportedChao art,SportPose pose,bool mirror=false,SportFace face=SportFace.Neutral)
    {
        PrepareSportRig(art);art.sportMotionDriven=true;art.alignSoles=false;StandForAction(art);
        float sign=mirror ? -1 : 1;
        art.Basis=Basis.FromEuler(new Vector3(pose.Torso.X,pose.Torso.Y*sign,pose.Torso.Z*sign)*Mathf.Pi/180).Scaled(art.sportBaseScale);
        art.Position=new(pose.Root.X*.16f*sign,pose.Root.Y*.16f+.008f,pose.Root.Z*.16f);
        if(art.softBody!=null){art.softBody.Rotation=Vector3.Zero;art.softBody.Scale=art.development;}
        void Joint(string name,SportJoint value,bool mirrored)
        {
            if(!art.sportJoints.TryGetValue(name,out var joint))return;
            var angles=value.Angles;var offset=value.Offset;
            if(mirrored){angles.Y=-angles.Y;angles.Z=-angles.Z;offset.X=-offset.X;}
            var basis=Basis.FromEuler(new Vector3(angles.X,angles.Y,angles.Z)*Mathf.Pi/180);
            var pivot=joint.Home.Origin+Vector3.Up*JointLift(name);
            joint.Node.Transform=new(basis*joint.Home.Basis,pivot+basis*(joint.Home.Origin-pivot)+new Vector3(offset.X,offset.Y,offset.Z)*.16f);
        }
        Joint("PaddleL",mirror ? pose.RightArm : pose.LeftArm,mirror);Joint("PaddleR",mirror ? pose.LeftArm : pose.RightArm,mirror);
        Joint("FootL",mirror ? pose.RightFoot : pose.LeftFoot,mirror);Joint("FootR",mirror ? pose.LeftFoot : pose.RightFoot,mirror);
        if(art.sportJoints.TryGetValue("HeadPivot",out var head))head.Node.Transform=new(Basis.FromEuler(new Vector3(pose.Head.X,pose.Head.Y*sign,pose.Head.Z*sign)*Mathf.Pi/180)*head.Home.Basis,head.Home.Origin);
        // The source's created eye design/animal parts are not a universal face. Keep the supplied
        // model's eyes and only open, close, narrow or curve them as the pose asks.
        art.eyesClosed=art.eyesHappy=art.eyesHalf=art.eyesSquint=false;art.sleepWeight=art.happyWeight=art.squintWeight=art.lidWeight=art.BlinkAmount=0;art.sadWeight=art.surpriseWeight=art.annoyWeight=0;art.Expression=ChaoExpression.Neutral;
        switch(face)
        {
            case SportFace.Focused:art.lidWeight=.22f;break;
            case SportFace.Closed:art.eyesClosed=true;break;
            case SportFace.Happy:art.happyWeight=1;art.Expression=ChaoExpression.Delighted;break;
            case SportFace.Sad:art.sadWeight=1;art.lidWeight=.40f;art.Expression=ChaoExpression.Sad;break;
            case SportFace.Tired:art.lidWeight=.50f;break;
            case SportFace.Hurt:art.eyesSquint=true;break;
            case SportFace.Surprised:art.surpriseWeight=1;art.Expression=ChaoExpression.Surprised;break;
        }
        art.RefreshEyes();
        ClampSportLimbs(art);
        // Grounded poses rest on the floor; airborne ones (jumps, being knocked back) are only
        // kept from sinking into it.
        if(pose.Grounded)SupportStadiumFloor(art);else RestOnFloor(art,1,.3f,liftOnly:true);
        return pose;
    }
    // Clip offsets may not carry a limb off the body: the same limits as everyday poses
    // (KeepLimbsAttached), measured from the rig's home pose. Visual only; the karate rules do not
    // read limb positions.
    private static void ClampSportLimbs(ImportedChao art,string? only=null)
    {
        foreach(var (name,(node,home)) in art.sportJoints)
        {
            if(only!=null && name!=only)continue;
            var shift=node.Position-home.Origin;
            if(!shift.IsFinite())shift=Vector3.Zero;
            if(name.StartsWith("Paddle"))node.Position=home.Origin+shift.LimitLength(ArmGive*PaddleTipDepth);
            else if(name.StartsWith("Foot"))node.Position=home.Origin+new Vector3(Mathf.Clamp(shift.X,-FootSide,FootSide),Mathf.Clamp(shift.Y,-FootDrop,FootLift),Mathf.Clamp(shift.Z,-FootReach,FootReach));
        }
    }
    // The joint a paw or foot turns about, wherever the pose moved it.
    internal static Vector3 SportPivot(ImportedChao art,string name)
    {
        if(!art.sportJoints.TryGetValue(name,out var joint))return Vector3.Inf;
        return joint.Node.ToGlobal(joint.Home.Basis.Inverse()*(Vector3.Up*JointLift(name)));
    }
    // Striking tip: the end of a paw, or the toe of a foot (front centre of the foot).
    internal static Vector3 SportTip(ImportedChao art,string name)
    {
        if(art.FindChild(name,true,false) is not Node3D limb)return Vector3.Inf;
        if(name.StartsWith("Paddle"))return limb.ToGlobal(Vector3.Down*PaddleTipDepth);
        if(LimbMesh(limb) is not MeshInstance3D mesh)return limb.GlobalPosition;
        var box=mesh.GetAabb();var centre=box.GetCenter();return mesh.ToGlobal(new Vector3(centre.X,centre.Y,box.End.Z));
    }
    // Turns the limb about its own joint so the tip meets the target. The joint never moves, so
    // nothing stretches; a nearer target folds the tip back towards the joint by at most `fold`.
    // Returns the remaining distance between tip and target.
    internal static float AimSportLimb(ImportedChao art,string name,Vector3 target,float weight,float fold=.05f)
    {
        if(!art.sportJoints.TryGetValue(name,out var joint) || !target.IsFinite())return float.NaN;
        var node=joint.Node;var pivot=SportPivot(art,name);var tip=SportTip(art,name);
        if(weight>0)
        {
            var from=tip-pivot;var to=target-pivot;
            if(from.LengthSquared()>1e-6f && to.LengthSquared()>1e-6f)
            {
                var turn=new Quaternion(from.Normalized(),to.Normalized());float angle=turn.GetAngle();
                if(angle>1e-4f)
                {
                    float limit=Mathf.Min(1,Mathf.DegToRad(55)/angle)*Mathf.Clamp(weight,0,1);
                    var rotation=new Basis(Quaternion.Identity.Slerp(turn,limit));var global=node.GlobalTransform;
                    node.GlobalTransform=new(rotation*global.Basis,pivot+rotation*(global.Origin-pivot));
                }
                float over=from.Length()-to.Length();
                if(over>0){var along=(target-pivot).Normalized();node.GlobalPosition-=along*Mathf.Min(fold,over)*Mathf.Clamp(weight,0,1);}
            }
            ClampSportLimbs(art,name);
            tip=SportTip(art,name);
        }
        return tip.DistanceTo(target);
    }
}
