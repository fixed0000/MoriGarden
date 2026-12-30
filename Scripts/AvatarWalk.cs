using System.Collections.Generic;
using Godot;

namespace Mori;

internal sealed partial class AvatarWalk
{
    private readonly Skeleton3D skeleton;
    private readonly Dictionary<string,int> joints = new();
    private float phase, amplitude, jumpArms, runBlend, stepSpeed, waterBlend;
    private readonly int leftHand, rightHand;
    internal float AirPose=>jumpArms;
    // The steps and poses were made for legs of .818 m (hip to ankle). LegScale is this hero's share of that; its
    // steps are a little shorter still, because its big shoes and nearly straight legs leave less to stretch. The
    // cadence stays the same: a foot is on the ground for a shorter part of the cycle, to limit sliding.
    internal const float ReferenceLeg=.818f;
    internal float LegScale { get; private set; }=1;
    private float StepScale=>LegScale<1 ? LegScale*.87f : 1;
    private float Contact=>.58f*StepScale*Mathf.Lerp(1,.67f,runBlend);
    internal Skeleton3D Skeleton=>skeleton;
    // Landing boundaries come from the same phase as StepLeg, not a second timer.
    internal int FootContacts { get; private set; }
    internal Vector3 FootPosition(bool right)=>skeleton.ToGlobal(skeleton.GetBoneGlobalPose(joints[right ? "Foot_R" : "Foot_L"]).Origin);

    private AvatarWalk(Skeleton3D skeleton)
    {
        this.skeleton=skeleton;
        eyes[0]=skeleton.FindBone("eye.L");eyes[1]=skeleton.FindBone("eye.R");
        leftHand=skeleton.FindBone("hand.L"); rightHand=skeleton.FindBone("hand.R");
        FindFingers();
        foreach (string name in new[]{"spine","spine.001","spine.005","toe.L","toe.R"})
        {
            int index=skeleton.FindBone(name);
            if (index>=0) joints[name]=index;
        }
        foreach(string side in new[] {"_L","_R"})
            foreach(string name in new[] {"UpperArm","LowerArm"})
            {
                int i=skeleton.FindBone(name+side);
                if(i>=0) joints[name+side]=i;
            }
        foreach (string side in new[] { "_L","_R" })
            foreach (string joint in new[] { "UpperLeg","LowerLeg","Foot" })
            {
                string name=joint+side;
                int index=skeleton.FindBone(name);
                if (index>=0) joints[name]=index;
            }
        if(joints.TryGetValue("UpperLeg_L",out int hip) && joints.TryGetValue("Foot_L",out int ankle))
            LegScale=Mathf.Clamp(skeleton.GetBoneGlobalRest(hip).Origin.DistanceTo(skeleton.GetBoneGlobalRest(ankle).Origin)/ReferenceLeg,.4f,1);
    }

    public static AvatarWalk? FromScene(Node root)
    {
        if (root is Skeleton3D skeleton)
        {
            var walk=new AvatarWalk(skeleton);
            return walk.joints.ContainsKey("UpperLeg_L") && walk.joints.ContainsKey("Foot_R") ? walk : null;
        }
        foreach (var child in root.GetChildren())
            if (FromScene(child) is AvatarWalk walk) return walk;
        return null;
    }

    public void Step(float dt,float speed,bool grounded,bool carrying,float verticalSpeed,bool wading=false,CharacterBody3D? body=null,bool busy=false)
    {
        FootContacts=0;
        float previousPhase=phase;
        TrackMotion(body,dt,speed,grounded,verticalSpeed);
        waterBlend=Mathf.MoveToward(waterBlend,wading && grounded ? 1 : 0,dt*4);
        stepSpeed=Mathf.Lerp(stepSpeed,speed,1-Mathf.Exp(-11*dt));
        amplitude=Mathf.MoveToward(amplitude,grounded ? Mathf.Clamp(stepSpeed/2.4f+pivot,0,1) : 0,dt*5);
        jumpArms=Mathf.MoveToward(jumpArms,grounded ? 0 : 1,dt*7);
        runBlend=Mathf.MoveToward(runBlend,Mathf.SmoothStep(3.6f,5.4f,stepSpeed),dt*4);
        // One gait cycle advances by its actual two-foot stride distance: calm steps when walking (about 4.5 in a second),
        // quick ones when running (6.6), and long leaps in a dash (8). In water the legs push slowly and far.
        float stride=Mathf.Lerp(Mathf.Lerp(.47f,.48f,runBlend),.72f,Mathf.SmoothStep(6,9.5f,stepSpeed));
        float cycleStride=Mathf.Lerp(stride*(carrying ? .84f : 1),.46f,waterBlend)*amplitude;
        if(grounded) phase+=Mathf.Tau*(speed*dt+turnTravel)/(2*Mathf.Max(.18f,cycleStride)/.58f);
        Phrasing(dt,speed,grounded,verticalSpeed,carrying || busy || wading);
        Balance(dt,carrying);
        Fingers(dt);
        if (grounded && speed>.2f)
            for(int foot=0;foot<2;foot++)
                if(Mathf.Floor((previousPhase+foot*Mathf.Pi)/Mathf.Tau)<Mathf.Floor((phase+foot*Mathf.Pi)/Mathf.Tau)) FootContacts|=1<<foot;

        float correction=0;
        for (int side=-1;side<=1;side+=2)
        {
            string suffix=side<0 ? "_L" : "_R";
            float cycle=Mathf.PosMod(phase/Mathf.Tau+(side>0 ? .5f : 0),1);
            float progress=Mathf.Clamp((cycle-Contact)/(1-Contact),0,1);
            float lift=Mathf.Sin(progress*Mathf.Pi);
            lift*=1+.19f*Mathf.Sin(progress*Mathf.Tau)*runBlend;
            // Match ground velocity on both sides of toe-off and heel strike.
            float tangent=2*(1-Contact)/Contact;
            float travel=cycle<Contact ? 1-2*cycle/Contact :
                Mathf.Lerp(-1,1,Mathf.SmoothStep(0,1,progress))-tangent*progress*(1-progress)*(1-2*progress);
            float roll=cycle<Contact ? Mathf.Lerp(-.065f,.13f,Mathf.Pow(cycle/Contact,2)) :
                .13f-.195f*progress+Mathf.Sin(progress*Mathf.Tau)*Mathf.Lerp(.16f,.35f,runBlend);
            Vector3 offset=new(0,lift*Mathf.Lerp(Mathf.Lerp(.12f,.34f,runBlend),.42f,waterBlend)*LegScale*amplitude,
                travel*cycleStride*Contact/.58f);
            var sole=feet[side<0 ? 0 : 1];
            offset=Support(sole,body,suffix,offset,grounded && cycle<Contact && amplitude>.75f,dt);
            // The leading knee folds on ascent. The trailing heel follows, then both feet
            // reach down before contact rather than remaining tucked until the motor lands.
            bool front=side==lead;
            float apex=1-ascent-descent;
            Vector3 air=front
                ? new(0,.20f*ascent+.25f*apex+.025f*descent,.23f-.13f*descent)
                : new(0,.075f*ascent+.16f*apex+.018f*descent,-.18f+.125f*descent);
            sole.Target=offset.Lerp(air*LegScale,jumpArms);
            sole.Roll=Mathf.Lerp(roll*amplitude,(front ? .04f : .46f)*(1-descent),jumpArms);
            if(side>0 && ToeTap is > 0 and var tap)
            {
                sole.Roll-=.27f*tap;          // the heel stays down, the toe goes up
                sole.Target+=Vector3.Up*.016f*tap;
            }
            if(sole.Plant!=null)
            {
                Vector3 reach=skeleton.GetBoneGlobalRest(joints["Foot"+suffix]).Origin+sole.Target-
                    skeleton.GetBoneGlobalPose(joints["UpperLeg"+suffix]).Origin;
                float length=ReferenceLeg*LegScale-.003f;
                float available=Mathf.Sqrt(Mathf.Max(0,length*length-reach.X*reach.X-reach.Z*reach.Z));
                correction=Mathf.Max(correction,-reach.Y-available);
            }
        }
        // Both feet must see the same pelvis, including on the downhill side of a step.
        if(joints.TryGetValue("spine",out int pelvis))
        {
            supportDrop=Mathf.MoveToward(supportDrop,Mathf.Min(.078f,correction),dt*1.8f);
            skeleton.SetBonePosePosition(pelvis,skeleton.GetBonePosePosition(pelvis)-Vector3.Up*supportDrop);
        }
        StepLeg("_L","toe.L",feet[0].Target,feet[0].Roll,feet[0].Normal);
        StepLeg("_R","toe.R",feet[1].Target,feet[1].Roll,feet[1].Normal);
    }

    public void Arms(bool holding,float reach,float stroke,float shake=0,float toss=0,float gripWeight=1)
    {
        float hold=holding ? gripWeight : 0;handsHold=holding;handsReach=Mathf.Max(reach,toss);
        for(int side=-1;side<=1;side+=2)
        {
            string suffix=side<0 ? "_L" : "_R";
            string upper="UpperArm"+suffix, lower="LowerArm"+suffix;
            if (!joints.TryGetValue(upper,out var joint)) continue;
            float outward=Mathf.Sign(skeleton.GetBoneGlobalRest(joint).Origin.X);
            if (outward==0) outward=-side;
            float action = reach*(side>0 ? 1 : .25f);
            float swing = Mathf.Cos(phase-Contact*Mathf.Pi+.87f)*amplitude*Mathf.Lerp(.31f,.68f,runBlend)*side + .028f*Mathf.Sin(clock*1.9f+side);
            float elbowSwing=amplitude*Mathf.Lerp(.25f,.86f,runBlend)+swing*.37f;
            swing+=lead*side*brake*.26f*Mathf.Sin(stopAge*Mathf.Tau)*Mathf.Sin(stopAge*Mathf.Pi);
            Vector3 shoulder = new(outward*.24f+shake*.29f,-1,swing+action*(.85f+stroke*.19f));
            Vector3 elbow = new(outward*.16f+shake*.39f,
                Mathf.Lerp(-.96f,-.55f,runBlend),swing+elbowSwing+action*(1.05f+stroke*.23f));
            shoulder=shoulder.Lerp(new(outward*.17f,-1,.71f),hold);
            elbow=elbow.Lerp(new(-outward*.34f,-.29f,1),hold);
            if (!holding)
            {
                float free=1-Mathf.Clamp(reach+toss+jumpArms+amplitude,0,1);
                // Shade the eyes with one hand, or put both hands on the hips (HandOnHip).
                if(side>0)
                {
                    shoulder=shoulder.Lerp(new(outward*.7f,.28f,.86f),scan*free);
                    elbow=elbow.Lerp(new(-outward*.72f,.98f,.22f),scan*scan*free);
                }
                float drive=side==lead ? -1 : 1;
                shoulder=shoulder.Lerp(new(outward*(.5f+.56f*descent),-.54f+.48f*ascent,drive*(1-descent)+.21f),jumpArms);
                elbow=elbow.Lerp(new(outward*.39f,.36f+.54f*drive-.83f*descent,.65f+.4f*drive),jumpArms);
            }
            shoulder=shoulder.Lerp(new(outward*.3f,.23f,1),toss);
            elbow=elbow.Lerp(new(-outward*.14f,.45f,1),toss);
            Aim(upper,shoulder);
            Aim(lower,elbow);
            HandOnHip(suffix,outward,holding ? 0 : waiting*(1-Mathf.Clamp(reach+toss+jumpArms+amplitude,0,1)));
        }
    }

    public void UpperBody(float pitch,float roll)
    {
        float free=1-Mathf.Clamp(pitch*1.8f,0,1);
        AimRotation("spine.001",Quaternion.FromEuler(new(pitch+lean*free,twist*free,roll+bank*free)));
        AimRotation("spine.005",Quaternion.FromEuler(new(headFollow.Y+pitch*.64f+lean*.21f+(.24f*descent-.12f*ascent)*jumpArms,look*free+headFollow.X,roll*.35f)));
    }

    private void StepLeg(string side,string toe,Vector3 offset,float roll,Vector3? normal=null)
    {
        string thigh="UpperLeg"+side, shin="LowerLeg"+side, foot="Foot"+side;
        if (!joints.TryGetValue(thigh,out int hip) || !joints.TryGetValue(shin,out int knee) ||
            !joints.TryGetValue(foot,out int ankle)) return;
        var hipAt=skeleton.GetBoneGlobalPose(hip).Origin;
        var hipRest=skeleton.GetBoneGlobalRest(hip).Origin;
        var kneeRest=skeleton.GetBoneGlobalRest(knee).Origin;
        var ankleRest=skeleton.GetBoneGlobalRest(ankle).Origin;
        var upperRest=kneeRest-hipRest;
        var lowerRest=ankleRest-kneeRest;
        float upper=upperRest.Length(), lower=lowerRest.Length();
        Vector3 target=ankleRest+offset-hipAt;
        if (upper<.005f || lower<.005f || target.LengthSquared()<.0001f) return;
        Vector3 along=target.Normalized();
        float length=Mathf.Clamp(target.Length(),Mathf.Sqrt(upper*upper+lower*lower+2*upper*lower*Mathf.Cos(Mathf.DegToRad(145))),upper+lower-.002f);
        float reach=(upper*upper+length*length-lower*lower)/(2*length);
        Vector3 kneeForward=Vector3.Back.Slide(along).Normalized();
        Vector3 upperAim=along*reach+kneeForward*Mathf.Sqrt(Mathf.Max(0,upper*upper-reach*reach));
        var lowerAim=along*length-upperAim;
        AimRotation(thigh,new Quaternion(upperRest.Normalized(),upperAim.Normalized()));
        AimRotation(shin,new Quaternion(lowerRest.Normalized(),lowerAim.Normalized()));
        var slope=new Quaternion(Vector3.Up,normal ?? Vector3.Up);
        AimRotation(foot,slope*new Quaternion(Vector3.Right,roll));
        AimRotation(toe,slope*new Quaternion(Vector3.Right,roll*.35f));
    }

    // The body has sunk this far: the knees bend so that the feet stay where they stand.
    public void Crouch(float drop)
    {
        foreach (string side in new[]{"_L","_R"})StepLeg(side,"toe."+side[1..],Vector3.Up*drop,0);
    }

    // only: 0 both hands, 1 the right one, -1 the left one.
    public void ReachWithHands(Vector3 contact,Vector3 across,float blend,float spacing,int only=0)
    {
        for (int side=-1;side<=1;side+=2)
        {
            if(only!=0 && side!=only)continue;
            string suffix=side<0 ? "_L" : "_R";
            string upper="UpperArm"+suffix, lower="LowerArm"+suffix;
            int hand=side<0 ? leftHand : rightHand;
            if (hand<0 || !joints.TryGetValue(upper,out int shoulder) ||
                !joints.TryGetValue(lower,out int elbow)) continue;
            Vector3 start=skeleton.GetBoneGlobalPose(shoulder).Origin;
            Vector3 currentElbow=skeleton.GetBoneGlobalPose(elbow).Origin;
            Vector3 currentHand=skeleton.GetBoneGlobalPose(hand).Origin;
            float width=Mathf.Sign(skeleton.GetBoneGlobalRest(shoulder).Origin.X);
            Vector3 desired=skeleton.ToLocal(contact+across*width*spacing)-start;
            float a=start.DistanceTo(currentElbow), b=currentElbow.DistanceTo(currentHand);
            if (a<.001f || b<.001f || desired.LengthSquared()<.00001f) continue;
            float distance=Mathf.Clamp(desired.Length(),Mathf.Abs(a-b)+.001f,a+b-.001f);
            Vector3 along=desired.Normalized();
            Vector3 bend=Vector3.Down.Slide(along).Normalized();
            float joint=(a*a+distance*distance-b*b)/(2*distance);
            Vector3 upperAim=along*joint+bend*Mathf.Sqrt(Mathf.Max(0,a*a-joint*joint));
            Vector3 lowerAim=along*distance-upperAim;
            Aim(upper,(currentElbow-start).Lerp(upperAim,blend));
            Aim(lower,(currentHand-currentElbow).Lerp(lowerAim,blend));
        }
    }

    public Vector3? Grip()
    {
        if (leftHand<0 || rightHand<0) return null;
        Vector3 at=(skeleton.GetBoneGlobalPose(leftHand).Origin+skeleton.GetBoneGlobalPose(rightHand).Origin)*.5f;
        return skeleton.ToGlobal(at);
    }

    private void Aim(string name,Vector3 direction)
    {
        if (!joints.TryGetValue(name,out var joint)) return;
        var rest=skeleton.GetBoneGlobalRest(joint).Basis.Orthonormalized();
        AimRotation(name,new Quaternion(rest.Y.Normalized(),direction.Normalized()));
    }

    private void AimRotation(string name,Quaternion turn)
    {
        if (!joints.TryGetValue(name,out var joint)) return;
        var rest=skeleton.GetBoneGlobalRest(joint).Basis.Orthonormalized();
        var desired=new Basis(turn)*rest;
        int parent=skeleton.GetBoneParent(joint);
        if(parent>=0) desired=skeleton.GetBoneGlobalPose(parent).Basis.Orthonormalized().Inverse()*desired;
        skeleton.SetBonePoseRotation(joint,desired.GetRotationQuaternion());
    }
}
