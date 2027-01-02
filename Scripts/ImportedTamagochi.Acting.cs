using System;
using Godot;

namespace Mori;

// One pose of a Pet on a stage. Angles in degrees, lengths in metres of the model.
internal sealed record PetPose
{
    internal Vector3 Shift,Turn,Head,PawL,PawR;
    internal float Squash,Wings,FootL,FootR; // squash below 0, stretched above; the wings up; a foot lifted
    internal float[] Row()=>new[]{Shift.X,Shift.Y,Shift.Z,Turn.X,Turn.Y,Turn.Z,Head.X,Head.Y,Head.Z,PawL.X,PawL.Y,PawL.Z,PawR.X,PawR.Y,PawR.Z,Squash,Wings,FootL,FootR};
    internal static PetPose Of(float[] r)=>new(){Shift=new(r[0],r[1],r[2]),Turn=new(r[3],r[4],r[5]),Head=new(r[6],r[7],r[8]),PawL=new(r[9],r[10],r[11]),PawR=new(r[12],r[13],r[14]),Squash=r[15],Wings=r[16],FootL=r[17],FootR=r[18]};
}

// A Pet as an actor: the stage writes the whole pose, the face stays with the common expressions.
public partial class ImportedTamagochi
{
    private float actSquash;
    private Vector3 ActStretch=>new(1-actSquash*.5f,1+actSquash,1-actSquash*.5f);
    internal Vector3 HeadPoint=>FindChild("HeadPivot",true,false) is Node3D head ? head.GlobalPosition+GlobalBasis.Y.Normalized()*.12f*Scale.Y : GlobalPosition+Vector3.Up*.35f;
    internal Vector3 PawPoint(bool right)=>FindChild(right ? "PaddleR" : "PaddleL",true,false) is Node3D paw ? paw.ToGlobal(PaddleTipLocal(paw)) : GlobalPosition;
    internal static void ActSquash(Node3D art,float value){if(art is ImportedTamagochi model)model.actSquash=value;}
    // Wings up (above 0) or folded back towards the body, on top of whatever the walk has done.
    internal static void ActWings(Node3D art,float degrees){if(art is ImportedTamagochi model && model.flightWeight<=0)model.SetWings(Mathf.DegToRad(degrees));}
    internal static void ActPose(Node3D art,PetPose pose,Vector3? reach=null,float reachWeight=0,bool right=true)
    {
        if(art is not ImportedTamagochi model || !Pose(art,TamagochiPoseKind.Interaction))return;
        const float d=Mathf.Pi/180;ApplyGait(art,0,false,false);StandForAction(art);model.alignSoles=false;model.actSquash=pose.Squash;if(model.flightWeight>0)model.FlightLayer(false);
        art.Rotation=pose.Turn*d;art.Position=pose.Shift+Vector3.Up*.008f;
        if(art.FindChild("HeadPivot",true,false) is Node3D head)head.Rotation=pose.Head*d;
        foreach(var (name,turn,lift) in new[]{("L",pose.PawL,pose.FootL),("R",pose.PawR,pose.FootR)})
        {
            if(art.FindChild("Paddle"+name,true,false) is Node3D paw)paw.Rotation=turn*d;
            // The body leans, the soles stay flat on the floor.
            if(art.FindChild("Foot"+name,true,false) is Node3D foot){foot.Rotation=new(-pose.Turn.X*d+lift*4,-pose.Turn.Y*d*.5f,-pose.Turn.Z*d);foot.Position+=new Vector3(0,lift,lift*.6f);}
        }
        if(reach is {} at && reachWeight>0 && art.FindChild(right ? "PaddleR" : "PaddleL",true,false) is Node3D hand)ReachPaw(art,hand,at,reachWeight);
        if(model.flightWeight<=0)model.SetWings(pose.Wings*d);
    }
}
