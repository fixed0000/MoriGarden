using Godot;

namespace Mori;

// The body and face of a Pet that meets something on an expedition: how it finds out about it and what it thinks.
// Ordinary ground gestures (Interaction pose); the face is a short lease of the executor. The mouth stays as born.
public partial class ImportedTamagochi
{
    internal static TamagochiExpression FindFace(TamagochiFindGesture gesture)=>gesture switch
    {
        TamagochiFindGesture.Spot or TamagochiFindGesture.Wonder or TamagochiFindGesture.Recoil=>TamagochiExpression.Surprised,
        TamagochiFindGesture.Nuzzle or TamagochiFindGesture.Hug or TamagochiFindGesture.Smile or TamagochiFindGesture.Munch or TamagochiFindGesture.Wave or TamagochiFindGesture.Greet or TamagochiFindGesture.Present=>TamagochiExpression.Happy,
        TamagochiFindGesture.Twirl or TamagochiFindGesture.Cheer or TamagochiFindGesture.Splash or TamagochiFindGesture.Leap or TamagochiFindGesture.Soar=>TamagochiExpression.Delighted,
        TamagochiFindGesture.Queasy or TamagochiFindGesture.ShakeOff or TamagochiFindGesture.Brace=>TamagochiExpression.Annoyed,
        TamagochiFindGesture.CoverEars or TamagochiFindGesture.Cower=>TamagochiExpression.Afraid,
        TamagochiFindGesture.Yawn=>TamagochiExpression.Sleepy,TamagochiFindGesture.Shrug=>TamagochiExpression.Neutral,
        _=>TamagochiExpression.Curious
    };
    // The moments of a gesture that are heard: true once when the time passes one of them.
    internal static string? FindSound(TamagochiFindGesture gesture,float before,float now)
    {
        bool Passed(params float[] moments){foreach(float m in moments)if(before<m && now>=m)return true;return false;}
        return gesture switch
        {
            TamagochiFindGesture.Sniff when Passed(.45f,1.75f)=>"sniff",TamagochiFindGesture.Knock when Passed(.40f,.72f,1.04f)=>"stomp",
            TamagochiFindGesture.CallInside when Passed(.35f)=>"voice",TamagochiFindGesture.Greet when Passed(.25f)=>"voice",
            TamagochiFindGesture.Nuzzle or TamagochiFindGesture.Hug when Passed(.30f)=>"coo",TamagochiFindGesture.Twirl or TamagochiFindGesture.Cheer when Passed(.10f)=>"cheer",TamagochiFindGesture.Leap when Passed(.34f)=>"voice",TamagochiFindGesture.Soar when Passed(.60f)=>"cheer",
            TamagochiFindGesture.Rummage when Passed(.5f,1.5f)=>"sniff",TamagochiFindGesture.Present when Passed(.20f)=>"voice",
            TamagochiFindGesture.Sneeze when Passed(.78f)=>"huff",TamagochiFindGesture.Queasy when Passed(.35f)=>"grumble",TamagochiFindGesture.ShakeOff when Passed(.20f)=>"huff",
            TamagochiFindGesture.Munch when Passed(.12f,.62f)=>"bite",TamagochiFindGesture.Recoil when Passed(.02f)=>"yelp",TamagochiFindGesture.Yawn or TamagochiFindGesture.Shrug when Passed(.30f)=>"sigh",TamagochiFindGesture.Smile when Passed(.25f)=>"coo",_=>null
        };
    }
    // t = seconds into the gesture, seconds = its whole length.
    internal static void FindPose(Node3D art,object owner,TamagochiFindGesture gesture,float t,float seconds,TamagochiAction? action=null)
    {
        if(!Pose(art,TamagochiPoseKind.Interaction))return;
        ApplyGait(art,0,false,false);
        StandForAction(art);
        var model=art as ImportedTamagochi;
        if(model!=null)model.alignSoles=false;
        var head=art.FindChild("HeadPivot",true,false) as Node3D;
        var left=art.FindChild("PaddleL",true,false) as Node3D;
        var right=art.FindChild("PaddleR",true,false) as Node3D;
        float w=Mathf.SmoothStep(0,.24f,t)*(1-.85f*Mathf.SmoothStep(seconds-.22f,seconds,t));
        Vector3 at=Vector3.Up*.008f,turn=Vector3.Zero,look=Vector3.Zero,pawL=Vector3.Zero,pawR=Vector3.Zero;
        bool squint=false,shut=false;
        void Paws(Vector3 r){pawR=r;pawL=new(r.X,-r.Y,-r.Z);}
        float Pulse(float from,float length)=>t>from && t<from+length ? Mathf.Sin((t-from)/length*Mathf.Pi) : 0;
        switch(gesture)
        {
            case TamagochiFindGesture.Spot:
            {
                // Notices something: a little jump, the head up and forward.
                at+=Vector3.Up*.035f*Pulse(0,.30f);turn=new(.06f*w,0,0);look=new(-.12f*w,0,.08f*w);Paws(new Vector3(-.45f,.10f,.42f)*w);
                break;
            }
            case TamagochiFindGesture.Watch:
            {
                // From a distance: leans to one side, then to the other, paws together.
                float side=Mathf.Sin(t*1.7f);
                turn=new(.07f*w,0,.09f*side*w);look=new(-.05f*w,.10f*side*w,-.12f*side*w);Paws(new Vector3(-.85f,-.62f,-.05f)*w);
                break;
            }
            case TamagochiFindGesture.Sniff:
            {
                // Bends down to it and draws the smell in twice with quick little nods.
                float draw=Mathf.Max(Pulse(.40f,.85f),Pulse(1.70f,.85f)),nod=Mathf.Sin(t*26)*draw;
                at+=new Vector3(0,-.012f*w,.045f*w);turn=new((.34f+.05f*draw)*w,0,0);look=new((-.02f-.10f*draw+.05f*nod)*w,.06f*Mathf.Sin(t*2.2f)*w,0);
                Paws(new Vector3(.42f,.05f,.34f)*w);shut=draw>.55f;
                break;
            }
            case TamagochiFindGesture.Poke:
            {
                // One quick touch, back at once, a look at the paw, and once more.
                float touch=Mathf.Max(Pulse(.45f,.34f),Pulse(1.35f,.42f)),back=Mathf.Max(Pulse(.70f,.45f),0);
                at+=new Vector3(0,.014f*back,(.040f*touch-.030f*back)*w);turn=new((.10f+.18f*touch-.20f*back)*w,-.06f*w,0);look=new((.05f+.04f*touch)*w,.05f*w,.10f*w);
                pawR=new((-.75f-.62f*touch)*w,-.16f*w,(.12f-.06f*touch)*w);pawL=new(-.80f*w,.60f*w,-.05f*w);
                break;
            }
            case TamagochiFindGesture.Pat:
            {
                float stroke=Mathf.Sin(t*7.5f);
                at+=new Vector3(0,-.006f*w,.035f*w);turn=new(.22f*w,0,.02f*stroke*w);look=new(.06f*w,0,.09f*w);
                pawR=new((-1.12f+.18f*stroke)*w,(-.12f+.12f*stroke)*w,.06f*w);pawL=new((-1.02f-.18f*stroke)*w,.12f*w,-.06f*w);
                break;
            }
            case TamagochiFindGesture.Knock:
            {
                // Three knocks, then an ear to it.
                float knock=Mathf.Max(Pulse(.28f,.24f),Mathf.Max(Pulse(.60f,.24f),Pulse(.92f,.24f))),hear=Mathf.SmoothStep(1.35f,1.70f,t);
                at+=new Vector3(0,0,.035f*w);turn=new((.18f+.10f*hear)*w,.10f*hear*w,-.12f*hear*w);look=new(.05f*w,.42f*hear*w,.26f*hear*w);
                pawR=new((-1.62f+.55f*knock)*(1-.55f*hear)*w,-.08f*w,.16f*w);pawL=new(-.30f*w,.10f*w,-.28f*w);
                break;
            }
            case TamagochiFindGesture.Peek:
            {
                // On tiptoe, bent over, looks from one side and from the other.
                float side=Mathf.Sin(t*2.5f);
                at+=new Vector3(.018f*side*w,.012f*w,.030f*w);turn=new(.30f*w,.12f*side*w,.07f*side*w);look=new(-.10f*w,-.20f*side*w,.10f*side*w);Paws(new Vector3(-.40f,-.10f,.30f)*w);
                break;
            }
            case TamagochiFindGesture.CallInside:
            {
                // Paws like a trumpet, a call, then it listens for the answer.
                float hear=Mathf.SmoothStep(1.05f,1.40f,t),call=Pulse(.30f,.55f);
                at+=new Vector3(0,0,.030f*w);turn=new((.24f+.06f*call)*w,0,-.08f*hear*w);look=new((-.08f*call)*w,.30f*hear*w,.20f*hear*w);
                pawR=new(Mathf.Lerp(-1.70f,-2.20f,hear)*w,Mathf.Lerp(-.62f,-.10f,hear)*w,Mathf.Lerp(-.05f,.55f,hear)*w);pawL=new(Mathf.Lerp(-1.70f,-.10f,hear)*w,.62f*(1-hear)*w,-.15f*hear*w);
                break;
            }
            case TamagochiFindGesture.Listen:
            {
                float sway=Mathf.Sin(t*2.1f);
                turn=new(.08f*w,.10f*w,(-.09f+.03f*sway)*w);look=new(.02f*w,(.34f+.05f*sway)*w,.22f*w);pawR=new(-2.25f*w,-.05f*w,.52f*w);pawL=new(-.10f*w,0,-.14f*w);shut=t>.9f && t<seconds-.7f;
                break;
            }
            case TamagochiFindGesture.DipPaw:
            {
                // Crouches at the edge and stirs with one paw.
                float dip=Mathf.SmoothStep(.35f,.70f,t),stir=Mathf.Sin(t*6);
                at+=new Vector3(0,-.030f*w,.045f*w);turn=new(.40f*w,0,-.06f*w);look=new(-.02f*w,.05f*stir*w,.05f*w);
                pawR=new((-.95f+.20f*stir*dip)*w,(-.10f+.16f*stir*dip)*w,.10f*w);pawL=new(.35f*w,0,-.45f*w);
                break;
            }
            case TamagochiFindGesture.Gaze:
            {
                // A paw over the eyes, slowly along the horizon.
                float pan=Mathf.Sin(t*1.15f-.5f);
                at+=Vector3.Up*.010f*w;turn=new(-.05f*w,.20f*pan*w,0);look=new(-.10f*w,.26f*pan*w,0);pawR=new(-2.30f*w,-.42f*w,.10f*w);pawL=new(.12f*w,.05f*w,-.40f*w);
                break;
            }
            case TamagochiFindGesture.Greet or TamagochiFindGesture.Wave:
            {
                float wave=Mathf.Sin(t*12);
                turn=new(.02f*w,0,-.04f*w);look=new(-.08f*w,0,(.07f+.03f*wave)*w);pawR=new(-2.45f*w,-.05f*w,(.30f+.34f*wave)*w);pawL=new(0,0,-.14f*w);
                break;
            }
            case TamagochiFindGesture.Nuzzle:
            {
                // Rubs its cheek on it with closed eyes.
                float rub=Mathf.Sin(t*5);
                at+=new Vector3(.010f*rub*w,-.008f*w,.055f*w);turn=new(.26f*w,0,.05f*rub*w);look=new(-.06f*w,.14f*rub*w,(.16f+.10f*rub)*w);Paws(new Vector3(-1.10f,-.30f,.02f)*w);
                break;
            }
            case TamagochiFindGesture.Twirl:
            {
                // Once round on its toes, arms out.
                float k=Mathf.SmoothStep(.12f,seconds-.30f,t);
                at+=Vector3.Up*(.045f*Mathf.Abs(Mathf.Sin(k*Mathf.Pi*2)))*w;turn=new(-.04f*w,k*Mathf.Tau,.06f*Mathf.Sin(k*Mathf.Tau)*w);look=new(-.14f*w,0,0);Paws(new Vector3(-.35f,0,1.15f)*w);
                break;
            }
            case TamagochiFindGesture.Hug:
            {
                float hold=Mathf.SmoothStep(.15f,.60f,t),sway=Mathf.Sin(t*3.4f);
                at+=new Vector3(0,-.006f*w,.060f*hold*w);turn=new((.10f+.14f*hold)*w,0,.05f*sway*w);look=new(.04f*w,0,(.20f+.04f*sway)*hold*w);Paws(new Vector3(-1.25f,Mathf.Lerp(.35f,-.30f,hold),Mathf.Lerp(.60f,.10f,hold))*w);
                break;
            }
            case TamagochiFindGesture.Cheer:
            {
                float hop=Mathf.Abs(Mathf.Sin(t*Mathf.Pi/Mathf.Max(seconds/3,.2f)));
                at+=Vector3.Up*.055f*hop*w;turn=new(-.05f*w,0,.05f*Mathf.Sin(t*7)*w);look=new((-.16f+.08f*hop)*w,0,0);Paws(new Vector3(-2.35f-.25f*hop,.05f,.42f+.12f*hop)*w);
                break;
            }
            case TamagochiFindGesture.Leap:
            {
                // Down on its heels, up with both arms, and back on its feet.
                float k=t/seconds,crouch=Mathf.SmoothStep(0,.22f,k)*(1-Mathf.SmoothStep(.24f,.34f,k)),air=k>.28f && k<.80f ? Mathf.Sin((k-.28f)/.52f*Mathf.Pi) : 0,land=Mathf.SmoothStep(.78f,.86f,k)*(1-Mathf.SmoothStep(.88f,1,k));
                at+=new Vector3(0,.17f*air-.030f*(crouch+.8f*land),.030f*air);turn=new(.16f*crouch-.10f*air+.12f*land,0,0);look=new(-.10f*crouch-.26f*air,0,0);
                Paws(new Vector3(Mathf.Lerp(-.2f,-2.75f,air)+.7f*crouch,.05f,.35f+.15f*air));
                break;
            }
            case TamagochiFindGesture.Soar:
            {
                // Arms out wide on its toes, leans into the wind and tips from wing to wing.
                float bank=Mathf.Sin(t*2.6f),lift=.5f+.5f*Mathf.Sin(t*3.3f);
                at+=new Vector3(.012f*bank*w,(.020f+.020f*lift)*w,.020f*w);turn=new(.20f*w,.05f*bank*w,.20f*bank*w);look=new(-.24f*w,0,-.10f*bank*w);
                pawR=new(-.20f*w,0,(1.42f+.16f*bank)*w);pawL=new(-.20f*w,0,(-1.42f+.16f*bank)*w);
                break;
            }
            case TamagochiFindGesture.Brace:
            {
                // Low, leaning hard into it, one paw before the face; the wind still pushes it about.
                float push=Mathf.Sin(Time.GetTicksMsec()*.011f)*.6f+Mathf.Sin(Time.GetTicksMsec()*.0237f)*.4f;
                at+=new Vector3(.004f*push*w,-.026f*w,-.012f*(1+push)*w);turn=new((.30f+.035f*push)*w,0,.030f*push*w);look=new(.16f*w,.04f*push*w,0);
                pawR=new(-1.90f*w,-.52f*w,.04f*w);pawL=new((.55f+.06f*push)*w,0,-.42f*w);squint=true;
                break;
            }
            case TamagochiFindGesture.Splash:
            {
                float beat=Mathf.Sin(t*11);
                at+=new Vector3(0,(-.020f+.018f*Mathf.Abs(beat))*w,.040f*w);turn=new(.30f*w,0,.05f*beat*w);look=new(-.14f*w,0,.05f*beat*w);
                pawR=new((-1.05f+.55f*beat)*w,-.05f*w,.18f*w);pawL=new((-1.05f-.55f*beat)*w,.05f*w,-.18f*w);
                break;
            }
            case TamagochiFindGesture.Wonder:
            {
                // Both paws at the cheeks, rocks from side to side.
                float rock=Mathf.Sin(t*4);
                at+=Vector3.Up*.008f*w;turn=new(-.04f*w,0,.06f*rock*w);look=new(-.10f*w,0,.10f*rock*w);Paws(new Vector3(-1.95f,-.42f,.22f)*w);
                break;
            }
            case TamagochiFindGesture.Smile:
            {
                float sway=Mathf.Sin(t*3.6f),nod=Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*4.6f-.6f)),1.4f);
                turn=new(.03f*w,.07f*sway*w,.05f*sway*w);look=new((-.04f+.16f*nod)*w,0,.07f*sway*w);Paws(new Vector3(.40f,.10f,.28f)*w);
                break;
            }
            case TamagochiFindGesture.Pick:
            {
                // On tiptoe, both paws up to a berry, a tug, and it is off.
                float tug=Pulse(.48f,.20f);
                at+=new Vector3(0,.022f*w,(.050f-.045f*tug)*w);turn=new((.16f-.12f*tug)*w,0,0);look=new(-.16f*w,0,.05f*w);Paws(new Vector3(-1.75f+.25f*tug,-.30f,.10f)*w);
                break;
            }
            case TamagochiFindGesture.Rummage:
            {
                // Bent over, both paws busy in the grass, the head goes from side to side.
                float dig=Mathf.Sin(t*13);
                at+=new Vector3(0,-.020f*w,.020f*w);turn=new(.46f*w,.10f*Mathf.Sin(t*2.6f)*w,.03f*dig*w);look=new(.10f*w,.12f*Mathf.Sin(t*2.6f)*w,0);
                pawR=new((-.95f+.30f*dig)*w,-.12f*w,.10f*w);pawL=new((-.95f-.30f*dig)*w,.12f*w,-.10f*w);
                break;
            }
            case TamagochiFindGesture.Present:
            {
                // Stretches both paws out to somebody, on its toes: for you!
                float bob=Mathf.Sin(Time.GetTicksMsec()*.0042f);
                at+=new Vector3(0,(.012f+.008f*bob)*w,.010f*w);turn=new(-.05f*w,0,.03f*bob*w);look=new(-.16f*w,0,.10f*bob*w);Paws(new Vector3(-1.42f+.05f*bob,-.16f,.10f)*w);
                break;
            }
            case TamagochiFindGesture.Munch:
            {
                // The food in both paws at the mouth, quick little bites, a happy sway.
                float chew=Mathf.Sin(t*23);
                turn=new(.09f*chew*w,0,.05f*Mathf.Sin(t*4.2f)*w);look=new(.03f*w,0,.06f*Mathf.Sin(t*4.2f)*w);Paws(new Vector3(-.98f+.14f*chew,-.10f,.29f)*w);
                break;
            }
            case TamagochiFindGesture.Sneeze:
            {
                // Something tickles: breath in, in ... and out.
                float inhale=Mathf.SmoothStep(.05f,.72f,t),snap=t<.78f ? 0 : Mathf.Exp(-(t-.78f)*4.5f);
                at+=new Vector3(0,.030f*Pulse(.78f,.25f),-.035f*snap);turn=new((-.14f*inhale*(t<.78f ? 1 : 0)+.36f*snap)*w,0,t>1.1f ? .04f*Mathf.Sin(t*40)*w : 0);
                look=new((-.34f*inhale*(t<.78f ? 1 : 0)+.34f*snap)*w,0,0);Paws(new Vector3(-1.75f*(t<.78f ? inhale : 1),-.38f,.02f)*w);squint=t>.55f && t<1.25f;
                break;
            }
            case TamagochiFindGesture.Queasy:
            {
                // It smells awful: turns its face away, a paw before the nose, the other on the belly, the body heaves.
                float heave=Mathf.Max(Pulse(.35f,.50f),Pulse(1.25f,.60f)),sway=Mathf.Sin(t*3);
                at+=new Vector3(0,-.012f*heave,-.030f*w);turn=new((.04f+.24f*heave)*w,-.20f*w,.06f*sway*w);look=new((.16f+.16f*heave)*w,(-.42f+.10f*sway)*w,.06f*sway*w);
                pawR=new((-1.85f+.10f*heave)*w,-.50f*w,.02f*w);pawL=new(-.82f*w,.62f*w,-.16f*w);squint=heave>.25f;
                break;
            }
            case TamagochiFindGesture.ShakeOff:
            {
                // Leans back and shakes the paw as if something stuck to it.
                float shake=Mathf.Sin(t*30)*(t<1.5f ? 1 : .15f);
                at+=new Vector3(0,0,-.030f*w);turn=new(-.10f*w,.10f*w,.06f*w);look=new(.10f*w,-.24f*w,-.08f*w);pawR=new((-1.25f+.16f*shake)*w,-.18f*w,(.50f+.42f*shake)*w);pawL=new(.15f*w,0,-.50f*w);
                break;
            }
            case TamagochiFindGesture.CoverEars:
            {
                float shiver=Mathf.Sin(t*24);
                at+=Vector3.Down*.020f*w;turn=new(.12f*w,.010f*shiver*w,.02f*shiver*w);look=new(.22f*w,.05f*shiver*w,0);Paws(new Vector3(-2.35f,-.10f,.62f)*w);squint=true;
                break;
            }
            case TamagochiFindGesture.Recoil:
            {
                float hop=Pulse(0,.34f);
                at+=new Vector3(0,.060f*hop,-.055f*Mathf.SmoothStep(0,.30f,t));turn=new(-.22f*w,0,.03f*Mathf.Sin(t*30)*w);look=new(.10f*w,0,0);Paws(new Vector3(-1.45f,.30f,.24f)*w);
                break;
            }
            case TamagochiFindGesture.Cower:
            {
                // Small and trembling behind its paws, one careful look over them.
                float shiver=Mathf.Sin(t*34),peek=Pulse(1.15f,.90f);
                at+=new Vector3(.003f*shiver*w,-.028f*w,-.050f*w);turn=new(.16f*w,0,.012f*shiver*w);look=new((.24f-.30f*peek)*w,.02f*shiver*w,0);Paws(new Vector3(-1.98f+.55f*peek,-.48f,.02f)*w);squint=peek<.25f;
                break;
            }
            case TamagochiFindGesture.Yawn:
            {
                float stretch=Pulse(.15f,1.5f);
                at+=Vector3.Up*.010f*stretch;turn=new(-.12f*stretch,0,.03f*Mathf.Sin(t*2)*w);look=new((-.26f*stretch+.10f*(1-stretch))*w,0,.06f*w);Paws(new Vector3(-2.55f*stretch,.05f,.34f+.20f*stretch)*w);shut=stretch>.45f;
                break;
            }
            case TamagochiFindGesture.Shrug:
            {
                float lift=Pulse(.20f,.80f);
                at+=Vector3.Up*.006f*lift;turn=new(-.03f*w,-.12f*w,0);look=new(-.06f*w,-.36f*w,.12f*lift);Paws(new Vector3(-.62f*lift,.10f,.30f+.50f*lift)*w);
                break;
            }
            case TamagochiFindGesture.Puzzle:
            {
                // Head on one side, then on the other, a paw scratches behind it.
                float side=Mathf.Tanh(Mathf.Sin(t*2.6f)*3),scratch=Mathf.Sin(t*17);
                turn=new(.03f*w,0,-.03f*side*w);look=new(.02f*w,.06f*side*w,.22f*side*w);pawR=new((-2.40f+.12f*scratch)*w,.05f*w,(.42f+.08f*scratch)*w);pawL=new(-.10f*w,.10f*w,-.16f*w);
                break;
            }
        }
        if(model is {crawls:true})
        {
            // Not standing yet: the same feelings, seated.
            at=new(at.X,-.025f,at.Z*.4f);if(gesture==TamagochiFindGesture.Twirl)turn=new(turn.X,0,turn.Z);
            foreach(var (name,side) in new[]{("FootL",-1),("FootR",1)})
                if(art.FindChild(name,true,false) is Node3D foot && model.feet.TryGetValue(foot,out var rest)){foot.Position=rest;foot.Rotation=new(-.9f,0,side*.12f);}
        }
        CloseEyes(art,shut);
        if(model!=null){model.eyesSquint=squint;model.findOwner=owner;}
        art.Position=at;art.Rotation=turn;
        if(head!=null)head.Rotation=look;
        if(left!=null)left.Rotation=pawL;
        if(right!=null)right.Rotation=pawR;
        Express(art,owner,FindFace(gesture),.25f,1,action:action);
        model?.Pale(gesture==TamagochiFindGesture.Queasy ? w : 0);
    }
    // Sitting by a fire. The head follows the ordinary look, so the poses only move the body and the paws.
    internal static void CampfirePose(Node3D art,object owner,CampPose pose,float t,float w)
    {
        if(!Pose(art,TamagochiPoseKind.Interaction))return;
        ApplyGait(art,0,false,false);StandForAction(art);
        var model=art as ImportedTamagochi;if(model!=null){model.alignSoles=false;model.findOwner=owner;model.eyesSquint=false;}
        float breath=Mathf.Sin(t*2),sway=0,lean=-.05f,hop=0;Vector3 left=new(-.55f,.30f,-.22f),right=new(-.55f,-.30f,.22f);bool shut=false;
        switch(pose)
        {
            case CampPose.Warm:
                // Both paws to the fire, turned a little now and then.
                float turn=Mathf.Sin(t*1.3f);lean=.07f;left=new(-1.28f+.05f*breath,.14f,-.10f-.22f*turn);right=new(-1.28f-.05f*breath,-.14f,.10f+.22f*turn);break;
            case CampPose.Rub:
                float rub=Mathf.Sin(t*11)*Mathf.SmoothStep(-.2f,.3f,Mathf.Sin(t*1.9f));lean=.03f;left=new(-1.02f+.16f*rub,.62f,-.05f);right=new(-1.02f-.16f*rub,-.62f,.05f);break;
            case CampPose.Hum:
                sway=Mathf.Sin(t*2.6f)*.10f;left=new(-.35f,.12f,-.45f-.10f*sway);right=new(-.35f,-.12f,.45f-.10f*sway);break;
            case CampPose.Sing:
                sway=Mathf.Sin(t*2.6f)*.08f;lean=-.12f;float open=.5f+.5f*Mathf.Sin(t*1.7f);left=new(-1.05f+.35f*open,.35f-.3f*open,-.30f-.60f*open);right=new(-1.05f+.35f*open,-.35f+.3f*open,.30f+.60f*open);break;
            case CampPose.Tell:
                // Big gestures: how high it was, how wide it was.
                float show=Mathf.PosMod(t,3.2f),high=Mathf.SmoothStep(.1f,.6f,show)*(1-Mathf.SmoothStep(1.3f,1.7f,show)),wide=Mathf.SmoothStep(1.6f,2.0f,show)*(1-Mathf.SmoothStep(2.8f,3.2f,show));
                sway=.05f*Mathf.Sin(t*4);hop=.012f*Mathf.Abs(Mathf.Sin(t*5))*(high+wide);left=new(-.80f-1.1f*high-.25f*wide,.30f-.2f*high,-.20f-.95f*wide);right=new(-.80f-1.4f*high-.25f*wide,-.30f+.2f*high,.20f+.95f*wide);break;
            case CampPose.Listen:lean=.06f;sway=.03f*Mathf.Sin(t*.9f);left=new(-.90f,.55f,-.02f);right=new(-.90f,-.55f,.02f);break;
            case CampPose.Laugh:
                float laugh=Mathf.Sin(t*15);hop=.010f*Mathf.Abs(laugh);lean=-.16f+.04f*laugh;left=new(-.95f,.65f,.10f);right=new(-.95f,-.65f,-.10f);break;
            case CampPose.Ew:sway=.06f*Mathf.Sin(t*9);lean=-.14f;left=new(-1.35f,-.05f,-.25f);right=new(-1.35f,.05f,.25f);break;
            case CampPose.Long:lean=.12f;hop=.014f*Mathf.Abs(Mathf.Sin(t*6));left=new(-1.15f,.45f,-.05f);right=new(-1.15f,-.45f,.05f);break;
            case CampPose.Doze:
                // The head sinks, it starts up a little, and sinks again.
                float nod=Mathf.PosMod(t,5.2f);lean=.20f*Mathf.SmoothStep(0,3.8f,nod)*(1-Mathf.SmoothStep(4.3f,4.6f,nod));sway=.04f*Mathf.Sin(t*.7f);shut=nod<4.35f || nod>5;left=new(-.30f,.10f,-.14f);right=new(-.30f,-.10f,.14f);break;
        }
        CloseEyes(art,shut);
        art.Position=new(0,(-.025f+hop+.002f*breath)*w,0);art.Rotation=new((lean+.012f*breath)*w,0,sway*w);
        foreach(var (name,side) in new[]{("L",-1),("R",1)})
        {
            if(art.FindChild("Foot"+name,true,false) is Node3D foot)foot.Rotation=new(-.9f*w,0,side*.12f*w);
            if(art.FindChild("Paddle"+name,true,false) is Node3D paw)paw.Rotation=(side<0 ? left : right)*w;
        }
    }
    // Sick to the stomach: the head turns a little green. A thin layer over the skin, never the skin itself.
    private StandardMaterial3D? pale;
    internal float Paleness { get; private set; }
    private void Pale(float amount)
    {
        if(amount<=.01f)amount=0;
        if(amount==Paleness || amount==0 && pale==null)return;
        bool shown=Paleness>0;Paleness=amount;
        pale??=new(){Transparency=BaseMaterial3D.TransparencyEnum.Alpha,Roughness=.9f};pale.AlbedoColor=new(.50f,.70f,.32f,.46f*amount);
        if(shown==amount>0)return;
        if(FindChild("HeadPivot",true,false) is not Node3D head)return;
        foreach(var part in head.FindChildren("*","MeshInstance3D",true,false))
            if(part is MeshInstance3D mesh && !IsFacePart(mesh.Name) && mesh!=bornMouth && (mesh.MaterialOverlay==null || mesh.MaterialOverlay==pale))mesh.MaterialOverlay=amount>0 ? pale : null;
    }
    private object? findOwner;
    internal static bool ShowsFind(Node3D art,object owner)=>art is ImportedTamagochi model && ReferenceEquals(model.findOwner,owner);
    internal static void EndFindPose(Node3D art,object owner)
    {
        if(art is ImportedTamagochi model)
        {
            if(!ReferenceEquals(model.findOwner,owner))return;
            model.findOwner=null;model.eyesSquint=false;model.Pale(0);CloseEyes(art,false);
        }
        ClearExpression(art,owner);
        if(art is ImportedTamagochi other && other.PoseKind!=TamagochiPoseKind.Interaction)return;
        MovePose(art,0,false,false,false,false,false,false);
    }
}
