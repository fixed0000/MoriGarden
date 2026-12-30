using Godot;

namespace Mori;

// The hero's fingers. Every joint bends about the axis of its own bone in the direction in which the resting hand is already
// a little bent; the shape of the hand itself stays as it was made. They live in the waiting poses: loose at the side,
// a slow stretch and closing one after another, straight over the eyes, tapping on the hip.
internal sealed partial class AvatarWalk
{
    private static readonly string[] FingerNames={"thumb","f_index","f_middle","f_ring","f_pinky"};
    private sealed class Finger { internal readonly int[] Bones=new int[3];internal readonly Vector3[] Axis=new Vector3[3];internal readonly float[] Bend=new float[3];internal float Now; }
    private Finger[][]? hands;
    private bool handsHold;private float handsReach;
    // How far the fingers are closed now, 0 as made … 1 a fist (for the checks).
    internal float FingerBend(bool right,int finger)=>hands is {} all ? all[right ? 1 : 0][finger].Now : 0;
    internal int FingerJoints=>hands is {} all ? all[0].Length*3+all[1].Length*3 : 0;

    private void FindFingers()
    {
        if(leftHand<0 || rightHand<0)return;
        var found=new Finger[2][];
        for(int side=0;side<2;side++)
        {
            found[side]=new Finger[5];float outward=Mathf.Sign(skeleton.GetBoneGlobalRest(side==0 ? leftHand : rightHand).Origin.X);
            for(int f=0;f<5;f++)
            {
                var finger=found[side][f]=new Finger();
                for(int j=0;j<3;j++)
                {
                    int bone=skeleton.FindBone($"{FingerNames[f]}.0{j+1}.{(side==0 ? "L" : "R")}");if(bone<0)return;
                    var rest=skeleton.GetBoneGlobalRest(bone).Basis.Orthonormalized();
                    // The fingers close towards the body, the thumb across the palm.
                    var closed=f==0 ? new Vector3(-outward*.55f,-.1f,-.85f) : new Vector3(-outward,.1f,0);
                    finger.Bones[j]=bone;finger.Axis[j]=(rest.Transposed()*rest.Y.Cross(closed)).Normalized();
                    // The outer joints of the little fingers are bent further already.
                    finger.Bend[j]=f==0 ? new[]{.18f,.55f,.75f}[j] : new[]{1.25f,1.15f,.70f}[j];
                }
            }
        }
        hands=found;
    }

    // What each finger does now: 0 as made, up to 1 closed, a little below 0 stretched.
    private float FingerWish(int side,int finger)
    {
        float free=1-Mathf.Clamp(amplitude+jumpArms+handsReach,0,1),order=finger==0 ? 0 : finger-1;
        if(handsHold)return .16f+.05f*order;
        // Loose at the side, never quite still, each on its own.
        float wish=.10f+.035f*order+.055f*Mathf.Sin(clock*.83f+finger*.9f+side*2.1f)+.030f*Mathf.Sin(clock*2.05f+finger*1.7f+side);
        if(free>0)
        {
            // Once in a while the hand opens wide and closes finger by finger, first one hand, then the other.
            float t=restTime-(side==0 ? 2.6f : 4.5f)-order*.13f;
            float open=Mathf.SmoothStep(-.75f,-.15f,t+order*.13f)*(1-Mathf.SmoothStep(-.05f,.25f,t)),close=Mathf.SmoothStep(0,.42f,t)*(1-Mathf.SmoothStep(1.15f,1.75f,t+order*.10f));
            wish=Mathf.Lerp(wish,-.24f,open*free);wish=Mathf.Lerp(wish,finger==0 ? .55f : .74f,close*free);
            // The hand over the eyes is flat; the hands on the hips hold on, and the fingers drum.
            if(side==1)wish=Mathf.Lerp(wish,finger==0 ? .05f : -.20f,scan*free);
            float drum=finger==0 ? 0 : Mathf.Pow(Mathf.Max(0,Mathf.Sin(restTime*7.4f-order*.85f)),3);
            wish=Mathf.Lerp(wish,(finger==0 ? -.12f : .24f)-.34f*drum*(side==1 ? 1 : .25f),waiting*free);
        }
        // Half closed when running, open in the air, open towards what the hand reaches for.
        wish=Mathf.Lerp(wish,finger==0 ? .42f : .58f,runBlend*amplitude);
        wish=Mathf.Lerp(wish,-.16f+.04f*order,jumpArms);
        return Mathf.Lerp(wish,.02f+.05f*order,Mathf.Clamp(handsReach,0,1));
    }

    private void Fingers(float dt)
    {
        if(hands==null)return;
        for(int side=0;side<2;side++)for(int f=0;f<5;f++)
        {
            var finger=hands[side][f];finger.Now=Mathf.Lerp(finger.Now,FingerWish(side,f),1-Mathf.Exp(-14*dt));
            for(int j=0;j<3;j++)
                skeleton.SetBonePoseRotation(finger.Bones[j],skeleton.GetBoneRest(finger.Bones[j]).Basis.GetRotationQuaternion()*new Quaternion(finger.Axis[j],finger.Now*finger.Bend[j]));
        }
    }
}
