using System;
using Godot;

namespace Mori;

// One pose of the hero on a stage, counted from where the hero stands: X to its left, Y up, Z ahead. Angles in degrees.
internal sealed record HeroPose
{
    // The hips: moved, and turned (X leans forward, Y to the left, Z over the side). Chest and head count from the hero as well.
    internal Vector3 Hips,HipsTurn,Chest,Head;
    // Hands: how much the written place counts (0: the arm hangs), the wrist, where the elbow points, and how much the
    // written turn of the hand counts, where the fingers point and where the palm looks.
    internal float HandL,HandR,PalmL,PalmR;
    internal Vector3 WristL=new(.30f,.75f,.10f),WristR=new(-.30f,.75f,.10f),ElbowL=new(.6f,-.5f,-.6f),ElbowR=new(-.6f,-.5f,-.6f),FingersL=Vector3.Down,FingersR=Vector3.Down,FaceL=new(-1,0,0),FaceR=new(1,0,0);
    // Fingers from stretched (-.25) over natural (.1) to a fist (1), and the thumb.
    internal float CurlL=.16f,CurlR=.16f,ThumbL=.1f,ThumbR=.1f,ShoulderL,ShoulderR;
    // Feet: moved from where they stand, the heel up in degrees, and where the knees point.
    internal Vector3 FootL,FootR,KneeL=new(.18f,0,1),KneeR=new(-.18f,0,1);
    internal float HeelL,HeelR,TurnL,TurnR;
    // How much the written head counts against the one that looks at its target; lids: below 0 wide open, above 0 narrowed.
    internal float HeadTilt,Lids,Smile;
    internal float[] Row()
    {
        var r=new float[65];int i=0;void V(Vector3 v){r[i++]=v.X;r[i++]=v.Y;r[i++]=v.Z;}void F(float f)=>r[i++]=f;
        V(Hips);V(HipsTurn);V(Chest);V(Head);F(HandL);F(HandR);F(PalmL);F(PalmR);V(WristL);V(WristR);V(ElbowL);V(ElbowR);V(FingersL);V(FingersR);V(FaceL);V(FaceR);
        F(CurlL);F(CurlR);F(ThumbL);F(ThumbR);F(ShoulderL);F(ShoulderR);V(FootL);V(FootR);V(KneeL);V(KneeR);F(HeelL);F(HeelR);F(TurnL);F(TurnR);F(HeadTilt);F(Lids);F(Smile);if(i!=r.Length)throw new InvalidOperationException("Hero pose: "+i);return r;
    }
    internal static HeroPose Of(float[] r)
    {
        int i=0;Vector3 V()=>new(r[i++],r[i++],r[i++]);float F()=>r[i++];
        return new()
        {
            Hips=V(),HipsTurn=V(),Chest=V(),Head=V(),HandL=F(),HandR=F(),PalmL=F(),PalmR=F(),WristL=V(),WristR=V(),ElbowL=V(),ElbowR=V(),FingersL=V(),FingersR=V(),FaceL=V(),FaceR=V(),
            CurlL=F(),CurlR=F(),ThumbL=F(),ThumbR=F(),ShoulderL=F(),ShoulderR=F(),FootL=V(),FootR=V(),KneeL=V(),KneeR=V(),HeelL=F(),HeelR=F(),TurnL=F(),TurnR=F(),HeadTilt=F(),Lids=F(),Smile=F()
        };
    }
}

// The hero as an actor. The written pose lies over the walk: with weight 0 the walk alone is seen, with 1 the pose.
// Arms and legs are solved from where the hands and the soles have to be, so a foot on the ground does not slide.
internal sealed partial class AvatarWalk
{
    private int[]? order;private Transform3D[] restAt=Array.Empty<Transform3D>();private Basis[] turnAt=Array.Empty<Basis>();private Vector3[] placeAt=Array.Empty<Vector3>();
    private Vector2 headNow,eyesNow;private bool headKnown;private int smileShape=-2;
    internal Vector3 HandPoint(bool right)=>skeleton.ToGlobal(skeleton.GetBoneGlobalPose(right ? rightHand : leftHand).Origin);
    // The middle of the palm, a little before the wrist.
    internal Vector3 PalmPoint(bool right)
    {
        int hand=right ? rightHand : leftHand,finger=skeleton.FindBone("f_middle.01."+(right ? "R" : "L"));
        return skeleton.ToGlobal(skeleton.GetBoneGlobalPose(hand).Origin.Lerp(skeleton.GetBoneGlobalPose(finger).Origin,.75f));
    }
    internal Vector3 FingerPoint(bool right)=>skeleton.ToGlobal(skeleton.GetBoneGlobalPose(skeleton.FindBone("f_middle.03."+(right ? "R" : "L"))).Origin);
    internal Vector3 EyesPoint=>skeleton.ToGlobal((skeleton.GetBoneGlobalPose(eyes[0]).Origin+skeleton.GetBoneGlobalPose(eyes[1]).Origin)*.5f);
    private static Basis Turned(Vector3 degrees)=>Basis.FromEuler(degrees*(Mathf.Pi/180));
    private static Basis Between(Vector3 a,Vector3 b){a=a.Normalized();b=b.Normalized();return a.Dot(b)<-.9999f ? new Basis(Vector3.Right,Mathf.Pi) : new Basis(new Quaternion(a,b));}
    // The frame of a hand: where the fingers point and where the palm looks.
    private static Basis Frame(Vector3 fingers,Vector3 palm){var f=fingers.Normalized();var p=palm.Slide(f);p=p.LengthSquared()<1e-5f ? f.Cross(Mathf.Abs(f.X)<.9f ? Vector3.Right : Vector3.Up).Normalized() : p.Normalized();return new(f,p,f.Cross(p));}
    private static (Vector3 Joint,Vector3 End) TwoBones(Vector3 from,Vector3 to,float a,float b,Vector3 pole)
    {
        var way=to-from;float far=Mathf.Clamp(way.Length(),Mathf.Abs(a-b)+.004f,(a+b)*.9985f);var along=way.LengthSquared()<1e-8f ? Vector3.Down : way.Normalized();
        float x=(a*a+far*far-b*b)/(2*far);var side=pole.Slide(along);side=side.LengthSquared()<1e-6f ? Vector3.Back.Slide(along).Normalized() : side.Normalized();
        return (from+along*x+side*Mathf.Sqrt(Mathf.Max(0,a*a-x*x)),from+along*far);
    }

    // look: what the head and the eyes follow, a place in the world. bodyWeight lays the pose over the walk, headWeight the head.
    internal void Act(HeroPose pose,float bodyWeight,float headWeight,Vector3? lookAt,float dt,float quick=1)
    {
        int count=skeleton.GetBoneCount();
        if(order==null)
        {
            order=new int[count];restAt=new Transform3D[count];turnAt=new Basis[count];placeAt=new Vector3[count];
            for(int i=0;i<count;i++){order[i]=i;restAt[i]=skeleton.GetBoneGlobalRest(i);}
            int Deep(int b){int d=0;while((b=skeleton.GetBoneParent(b))>=0)d++;return d;}Array.Sort(order,(x,y)=>Deep(x).CompareTo(Deep(y)));
        }
        Basis hips=Turned(pose.HipsTurn),chest=Turned(pose.Chest);var hq=hips.GetRotationQuaternion();var cq=chest.GetRotationQuaternion();
        // The head turns to what it looks at; the eyes are there first.
        var wanted=Vector2.Zero;
        if(lookAt is {} target)
        {
            var neck=skeleton.GetBoneGlobalPose(joints["spine.005"]).Origin+Vector3.Up*.11f;var to=skeleton.ToLocal(target)-neck;wanted=new(Mathf.Atan2(to.X,to.Z),-Mathf.Atan2(to.Y,new Vector2(to.X,to.Z).Length()));
            float ahead=chest.GetEuler().Y;wanted.X=ahead+Mathf.Clamp(Mathf.AngleDifference(ahead,wanted.X),-1.25f,1.25f);wanted.Y=Mathf.Clamp(wanted.Y,-.85f,.95f);
        }
        if(!headKnown){headNow=eyesNow=wanted;headKnown=true;}
        eyesNow=eyesNow.Lerp(wanted,1-Mathf.Exp(-16*dt));headNow=headNow.Lerp(wanted,1-Mathf.Exp(-5.2f*quick*dt));
        var headTurn=Basis.FromEuler(new(headNow.Y*.88f,headNow.X*.94f,0))*Turned(pose.Head+new Vector3(0,0,pose.HeadTilt));var xq=headTurn.GetRotationQuaternion();

        foreach(int bone in order)
        {
            int parent=skeleton.GetBoneParent(bone);string name=skeleton.GetBoneName(bone);
            if(parent<0){turnAt[bone]=name=="spine" ? hips : Basis.Identity;placeAt[bone]=restAt[bone].Origin+(name=="spine" ? pose.Hips : Vector3.Zero);continue;}
            placeAt[bone]=placeAt[parent]+turnAt[parent]*(restAt[bone].Origin-restAt[parent].Origin);turnAt[bone]=turnAt[parent];
            switch(name)
            {
                case "spine.001":turnAt[bone]=new(hq.Slerp(cq,.33f));break;
                case "spine.002":turnAt[bone]=new(hq.Slerp(cq,.70f));break;
                case "spine.003":turnAt[bone]=chest;break;
                case "spine.004":turnAt[bone]=new(cq.Slerp(xq,.40f));break;
                case "spine.005":turnAt[bone]=new(xq);break;
                case "shoulder.L":turnAt[bone]=chest*new Basis(Vector3.Back,Mathf.DegToRad(pose.ShoulderL));break;
                case "shoulder.R":turnAt[bone]=chest*new Basis(Vector3.Back,Mathf.DegToRad(-pose.ShoulderR));break;
            }
            if(name.StartsWith("UpperArm") || name.StartsWith("UpperLeg"))Limb(bone,name);
            else if(name.StartsWith("LowerArm") || name.StartsWith("LowerLeg") || name.StartsWith("hand.") || name.StartsWith("Foot_") || name.StartsWith("toe."))(placeAt[bone],turnAt[bone])=(solved[bone%64].At,solved[bone%64].Turn);
        }
        foreach(int bone in order)
        {
            string name=skeleton.GetBoneName(bone);if(name.StartsWith("eye.") || name.StartsWith("scarf") || name.StartsWith("f_") || name.StartsWith("thumb"))continue;
            float w=name=="spine.005" ? headWeight : name=="spine.004" ? Mathf.Max(bodyWeight,headWeight*.5f) : bodyWeight;if(w<=0)continue;
            int parent=skeleton.GetBoneParent(bone);var global=turnAt[bone]*restAt[bone].Basis.Orthonormalized();
            // The head alone over the walk: it is laid on the neck as the walk has left it.
            var above=parent<0 ? Basis.Identity : bodyWeight<1 && name is "spine.005" or "spine.004" ? skeleton.GetBoneGlobalPose(parent).Basis.Orthonormalized() : turnAt[parent]*restAt[parent].Basis.Orthonormalized();
            var local=(above.Inverse()*global).GetRotationQuaternion();skeleton.SetBonePoseRotation(bone,skeleton.GetBonePoseRotation(bone).Normalized().Slerp(local,w).Normalized());
            if(name=="spine")skeleton.SetBonePosePosition(bone,skeleton.GetBonePosePosition(bone).Lerp(placeAt[bone],w));
        }
        if(hands!=null)
            for(int side=0;side<2;side++)for(int f=0;f<5;f++)
            {
                var finger=hands[side][f];float closed=f==0 ? (side==0 ? pose.ThumbL : pose.ThumbR) : (side==0 ? pose.CurlL : pose.CurlR)+.035f*(f-1)+.018f*Mathf.Sin(clock*1.7f+f*1.3f+side*2);
                finger.Now=Mathf.Lerp(finger.Now,closed,bodyWeight);
                for(int j=0;j<3;j++)skeleton.SetBonePoseRotation(finger.Bones[j],skeleton.GetBoneRest(finger.Bones[j]).Basis.GetRotationQuaternion()*new Quaternion(finger.Axis[j],finger.Now*finger.Bend[j]));
            }

        void Limb(int root,string name)
        {
            bool left=name.EndsWith("_L"),arm=name.StartsWith("UpperArm");string side=left ? "_L" : "_R",dot=left ? ".L" : ".R";
            int mid=skeleton.FindBone((arm ? "LowerArm" : "LowerLeg")+side),end=skeleton.FindBone(arm ? "hand"+dot : "Foot"+side);Vector3 h0=restAt[root].Origin,h1=restAt[mid].Origin,h2=restAt[end].Origin;
            float a=h1.DistanceTo(h0),b=h2.DistanceTo(h1);var from=placeAt[root];
            if(arm)
            {
                float weight=left ? pose.HandL : pose.HandR,turned=left ? pose.PalmL : pose.PalmR,out_=left ? 1 : -1;
                var hang=from+chest*(h2-h0+new Vector3(.030f*out_,.012f,.018f))*.995f;var goal=hang.Lerp(left ? pose.WristL : pose.WristR,weight);
                var (elbow,wrist)=TwoBones(from,goal,a,b,chest*(left ? pose.ElbowL : pose.ElbowR));
                turnAt[root]=Between(turnAt[root]*(h1-h0),elbow-from)*turnAt[root];var fore=Between(turnAt[root]*(h2-h1),wrist-elbow)*turnAt[root];solved[mid%64]=(elbow,fore);
                var fingers=(restAt[skeleton.FindBone("f_middle.02"+dot)].Origin-h2).Normalized();var rest=Frame(fingers,new(-out_,0,0));
                var hand=new Basis(fore.GetRotationQuaternion().Slerp((Frame(left ? pose.FingersL : pose.FingersR,left ? pose.FaceL : pose.FaceR)*rest.Transposed()).GetRotationQuaternion(),turned));solved[end%64]=(wrist,hand);
            }
            else
            {
                int tip=skeleton.FindBone("toe"+dot);float heel=Mathf.DegToRad(left ? pose.HeelL : pose.HeelR),yaw=Mathf.DegToRad(left ? pose.TurnL : pose.TurnR);var move=left ? pose.FootL : pose.FootR;
                // The ball of the foot stays on the floor while the heel comes up; the toes stay flat.
                var flat=new Basis(Vector3.Up,yaw);var foot=flat*new Basis(Vector3.Right,heel);var toe=restAt[tip].Origin;var ball=new Vector3(toe.X,toe.Y,toe.Z);Vector3 goal;
                if(heel>=0)goal=h2+flat*(ball-h2)+foot*(h2-ball)+move;
                else{var back=new Vector3(h2.X,0,h2.Z-.05f);goal=back+foot*(h2-back)+move;}
                var (knee,ankle)=TwoBones(from,goal,a,b,left ? pose.KneeL : pose.KneeR);turnAt[root]=Between(hips*(h1-h0),knee-from)*hips;var shin=Between(turnAt[root]*(h2-h1),ankle-knee)*turnAt[root];
                solved[mid%64]=(knee,shin);solved[end%64]=(ankle,foot);solved[tip%64]=(ankle+foot*(toe-h2),heel>0 ? flat : foot);
            }
        }
    }
    private readonly (Vector3 At,Basis Turn)[] solved=new (Vector3,Basis)[64];

    // The face after UpdateEyes: lids wider or narrower than usual, and the smile of the model.
    internal void ActFace(float lids,float smile)
    {
        if(face==null)return;if(smileShape==-2)smileShape=face.FindBlendShapeByName("smile");if(smileShape>=0)face.SetBlendShapeValue(smileShape,Mathf.Clamp(smile,0,1));
        if(Mathf.Abs(lids)<.001f)return;float open=Mathf.Clamp(RelaxedLid+lidFollow+lids,0,.8f);LidAmount=Mathf.Lerp(open,1,BlinkClosure);ShowLids();
    }
    internal void EndAct(){headKnown=false;ActFace(0,0);}
}
