using Godot;

namespace Mori;

// Sitting on a stone: the body is lowered by the caller, the thighs lie flat and the feet stand on the ground in front.
internal sealed partial class AvatarWalk
{
    // How far a hero with these legs has to come down for a seat of this height.
    internal float SitDrop(float seat)
    {
        if(!joints.TryGetValue("UpperLeg_L",out int hip) || skeleton.GetParent() is not Node3D)return 0;
        var up=skeleton.GetBoneGlobalRest(hip).Origin.Y*skeleton.GlobalBasis.Scale.Y;
        return Mathf.Max(0,up-seat-.085f);
    }
    internal void Sit(float drop,float time)
    {
        float scale=Mathf.Max(.01f,skeleton.GlobalBasis.Scale.Y);drop/=scale;
        for(int side=-1;side<=1;side+=2)
        {
            string s=side<0 ? "_L" : "_R";if(!joints.TryGetValue("UpperLeg"+s,out int hip) || !joints.TryGetValue("LowerLeg"+s,out int knee) || !joints.TryGetValue("Foot"+s,out int ankle))continue;
            float thigh=skeleton.GetBoneGlobalRest(hip).Origin.DistanceTo(skeleton.GetBoneGlobalRest(knee).Origin),outward=Mathf.Sign(skeleton.GetBoneGlobalRest(hip).Origin.X);
            // One foot a little further than the other, and the toes tap now and then.
            float tap=side>0 ? Mathf.Max(0,Mathf.Sin(time*5.2f))*Mathf.SmoothStep(.55f,.9f,Mathf.Sin(time*.33f)) : 0;
            StepLeg(s,"toe."+s[1..],new(outward*.035f,drop,thigh*(side>0 ? 1.05f : .90f)),-.20f*tap);
        }
    }
    internal Vector3 KneePosition(bool right)=>joints.TryGetValue(right ? "LowerLeg_R" : "LowerLeg_L",out int i) ? skeleton.ToGlobal(skeleton.GetBoneGlobalPose(i).Origin) : skeleton.GlobalPosition;
}
