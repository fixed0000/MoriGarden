using Godot;

namespace Mori;

internal sealed partial class AvatarWalk
{
    private readonly int[] eyes=new int[2];
    private float eyeTime, nextBlink=2.6f, nextLook=1.5f, blinkStart=-1;
    private int lookIndex, blinkIndex;
    private Vector2 gaze, fixation, headFollow;
    private const float RelaxedLid=.115f;
    private float lidFollow;
    internal float LidAmount {get;private set;}
    internal float BlinkClosure {get;private set;}

    private void ResetEyes()
    {
        eyeTime=0;nextBlink=2.6f;nextLook=1.5f;blinkStart=-1;
        gaze=fixation=headFollow=Vector2.Zero;
        BlinkClosure=0;
        lidFollow=0;LidAmount=RelaxedLid;
        ShowLids();
        foreach(int eye in eyes)
            if(eye>=0)skeleton.SetBonePoseRotation(eye,skeleton.GetBoneRest(eye).Basis.GetRotationQuaternion());
    }

    // The lid slides round the eyeball: on its way between open and closed a second shape
    // lifts it off the straight line, which would cut through the eye.
    private void ShowLids()
    {
        if(face==null)return;
        face.SetBlendShapeValue(blink,LidAmount);
        if(blinkArc<0)return;
        float way=Mathf.Clamp((LidAmount-RelaxedLid)/(1-RelaxedLid),0,1);
        face.SetBlendShapeValue(blinkArc,4*way*(1-way));
    }

    // The imported eyes face +Z in head space. Rotate each around its own socket,
    // without feeding the previous pose back into the next target.
    public void UpdateEyes(float dt,Vector3? target)
    {
        eyeTime+=dt;
        if(eyeTime>=nextLook)
        {
            lookIndex++;
            fixation=new Vector2(.16f*Mathf.Sin(lookIndex*2.41f),.068f*Mathf.Cos(lookIndex*1.63f));
            nextLook=eyeTime+1.77f+.61f*Mathf.Sin(lookIndex*1.11f);
        }
        if(eyeTime>=nextBlink)
        {
            blinkStart=eyeTime;
            blinkIndex++;
            nextBlink=eyeTime+(blinkIndex%9==0 ? .32f : 3.82f+1.32f*Mathf.Sin(blinkIndex*2.18f));
        }
        float age=eyeTime-blinkStart;
        BlinkClosure=Mathf.SmoothStep(0,.061f,age)*(1-Mathf.SmoothStep(.094f,.222f,age));
        // A deliberate narrowing while scanning, then a slower release. The upper
        // lid also follows downward gaze. A full blink always has final priority.
        float narrow=Mathf.SmoothStep(.18f,.96f,scan)*.24f;
        float following=Mathf.Clamp(headFollow.Y*.72f,-.06f,.08f);
        lidFollow=Mathf.Lerp(lidFollow,narrow+following,1-Mathf.Exp(-dt*(narrow>lidFollow ? 8 : 5)));
        LidAmount=Mathf.Lerp(RelaxedLid+lidFollow,1,BlinkClosure);
        ShowLids();
        if(eyes[0]<0 || eyes[1]<0)return;
        var head=skeleton.GetBoneGlobalPose(skeleton.GetBoneParent(eyes[0]));
        var centre=(skeleton.GetBoneRest(eyes[0]).Origin+skeleton.GetBoneRest(eyes[1]).Origin)*.5f;
        var aim=fixation*(1-.85f*amplitude);
        aim.X+=.22f*turn+.21f*scan*Mathf.Cos(restTime*2.6f);
        aim.Y+=.12f*descent-.08f*ascent;
        float convergence=0;
        if(target is Vector3 world)
        {
            var local=head.AffineInverse()*skeleton.ToLocal(world)-centre;
            float distance=Mathf.Max(.34f,local.Length());
            aim=new(Mathf.Atan2(local.X,Mathf.Max(.12f,local.Z)),
                Mathf.Atan2(-local.Y,new Vector2(local.X,local.Z).Length()));
            convergence=Mathf.Min(.012f,Mathf.Abs(centre.X-skeleton.GetBoneRest(eyes[0]).Origin.X)/distance);
        }
        aim=aim.Clamp(new Vector2(-.24f,-.14f),new Vector2(.24f,.19f));
        // The GLB contains spherical caps, not complete eyeballs. Let the neck
        // take the long part of the turn. Keep both cap edges behind the lids.
        headFollow=headFollow.Lerp(aim*.64f,1-Mathf.Exp(-6*dt));
        var residual=target.HasValue ? aim : aim-headFollow;
        gaze=gaze.Lerp(residual.Clamp(new Vector2(-.051f,-.032f),new Vector2(.051f,.04f)),1-Mathf.Exp(-36*dt));
        foreach(int eye in eyes)
        {
            var rest=skeleton.GetBoneRest(eye);
            float yaw=Mathf.Clamp(gaze.X-Mathf.Sign(rest.Origin.X-centre.X)*convergence,-.051f,.051f);
            var offset=Quaternion.FromEuler(new Vector3(gaze.Y,yaw,0)*(1-BlinkClosure));
            skeleton.SetBonePoseRotation(eye,offset*rest.Basis.Orthonormalized().GetRotationQuaternion());
        }
    }
}
