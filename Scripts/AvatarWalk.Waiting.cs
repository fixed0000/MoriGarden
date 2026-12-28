using Godot;

namespace Mori;

// The second long idle: the hero gets tired of waiting, puts both hands on the hips, looks
// around and taps one foot. Movement, work or a held pet end it at once.
internal sealed partial class AvatarWalk
{
    private float waiting;
    internal float WaitingWeight=>waiting;
    // Two taps, a pause to look round, two more taps.
    private float ToeTap=>waiting*waiting*Mathf.Max(0,Mathf.Sin(restTime*Mathf.Tau*2.1f))*Mathf.SmoothStep(-.1f,.35f,Mathf.Sin(restTime*2.5f));
    private float WaitingLook=>.42f*waiting*Mathf.Sin((restTime-9.4f)*2.05f);

    private void HandOnHip(string suffix,float outward,float weight)
    {
        int hand=outward==0 ? -1 : suffix=="_L" ? leftHand : rightHand;
        if(hand<0 || !joints.TryGetValue("UpperArm"+suffix,out int shoulder) || !joints.TryGetValue("LowerArm"+suffix,out int elbow) ||
            !joints.TryGetValue("spine",out int hips) || !joints.TryGetValue("UpperLeg"+suffix,out int leg))return;
        string wrist="hand"+suffix;
        joints[wrist]=hand;
        if(weight<=0)
        {
            skeleton.SetBonePoseRotation(hand,skeleton.GetBoneRest(hand).Basis.GetRotationQuaternion());
            return;
        }
        var start=skeleton.GetBoneGlobalPose(shoulder).Origin;
        var bend=skeleton.GetBoneGlobalPose(elbow).Origin;
        var held=skeleton.GetBoneGlobalPose(hand).Origin;
        // Beside the belt, measured from this hero's own bones.
        var pelvis=skeleton.GetBoneGlobalPose(hips);
        float width=Mathf.Abs(skeleton.GetBoneGlobalRest(leg).Origin.X);
        var target=pelvis.Origin+pelvis.Basis.Orthonormalized()*(skeleton.GetBoneGlobalRest(hips).Basis.Orthonormalized().Inverse()*
            new Vector3(outward*(width+.104f),.072f,-.012f));
        float a=start.DistanceTo(bend),b=bend.DistanceTo(held);
        var wish=target-start;
        float distance=Mathf.Clamp(wish.Length(),Mathf.Abs(a-b)+.004f,a+b-.004f);
        var along=wish.Normalized();
        var side=new Vector3(outward,0,-.42f).Slide(along).Normalized();
        float joint=(a*a+distance*distance-b*b)/(2*distance);
        var upper=along*joint+side*Mathf.Sqrt(Mathf.Max(0,a*a-joint*joint));
        // The elbow leads on the way up, so the hands travel round the body rather than through it.
        Aim("UpperArm"+suffix,(bend-start).Normalized().Slerp(upper.Normalized(),Mathf.SmoothStep(0,.8f,weight)));
        Aim("LowerArm"+suffix,(held-bend).Normalized().Slerp((along*distance-upper).Normalized(),Mathf.SmoothStep(.1f,1,weight)));
        // Fingers forward, the palm on the hip.
        var natural=skeleton.GetBoneGlobalPose(elbow).Basis.Orthonormalized()*skeleton.GetBoneRest(hand).Basis.Orthonormalized();
        var placed=new Basis(new Quaternion(Vector3.Up,-outward*.34f)*new Quaternion(Vector3.Right,-1.12f))*skeleton.GetBoneGlobalRest(hand).Basis.Orthonormalized();
        var turn=natural.GetRotationQuaternion().Slerp(placed.GetRotationQuaternion(),Mathf.SmoothStep(.15f,1,weight));
        skeleton.SetBonePoseRotation(hand,skeleton.GetBoneGlobalPose(elbow).Basis.Orthonormalized().GetRotationQuaternion().Inverse()*turn);
    }
}
