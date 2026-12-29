using System;
using System.Linq;
using Godot;

namespace Mori;

// The bodies of the two. The pose is laid over the standing one every frame, so it ends with the meeting; where they have
// to touch, both models hop closer inside their places, and the bodies that collide stay where they are.
internal static class TamagochiMeetingPose
{
    private static float Ease(float from,float to,float at)=>Mathf.SmoothStep(0,1,Mathf.Clamp((at-from)/Mathf.Max(.001f,to-from),0,1));
    // A small flower in a paw, for this frame only: whoever is not asked again puts it away.
    private static Mesh? petals,stalk;private static StandardMaterial3D? white,green,yellow;
    private static void Bloom(Node3D? paw,float open)
    {
        if(paw==null)return;var flower=paw.GetNodeOrNull<MeetingFlower>("MeetingFlower");
        if(flower==null)
        {
            petals??=new SphereMesh{Radius=.5f,Height=1,RadialSegments=8,Rings=4};stalk??=new CylinderMesh{TopRadius=.0045f,BottomRadius=.0045f,Height=.11f,RadialSegments=5};
            white??=GardenArt.Material(new("f6b9cf"));green??=GardenArt.Material(new("5c9a4b"));yellow??=GardenArt.Material(new("f5cf55"));
            flower=new MeetingFlower{Name="MeetingFlower"};paw.AddChild(flower);
            flower.AddChild(new MeshInstance3D{Mesh=stalk,MaterialOverride=green});
            for(int i=0;i<5;i++){float a=i*Mathf.Tau/5;flower.AddChild(new MeshInstance3D{Mesh=petals,MaterialOverride=white,Position=new(Mathf.Cos(a)*.021f,.062f,Mathf.Sin(a)*.021f),Scale=new(.030f,.013f,.030f)});}
            flower.AddChild(new MeshInstance3D{Mesh=petals,MaterialOverride=yellow,Position=new(0,.066f,0),Scale=new(.020f,.015f,.020f)});
        }
        flower.Hold(paw.ToGlobal(ImportedTamagochi.PaddleTipLocal(paw)),open);
    }
    // How far apart the two stand when they do this, in lengths of a grown Pet's body; zero: they stay where they are.
    internal static float Spacing(MeetingKind kind)=>kind switch{MeetingKind.HighFive=>.33f,MeetingKind.PatACake=>.33f,MeetingKind.NoseTouch=>.31f,MeetingKind.Secret=>.36f,MeetingKind.Comfort=>.33f,MeetingKind.Flower=>.36f,MeetingKind.WhoIsTaller=>.33f,_=>0};
    // Every clap, for the sound.
    internal static bool Claps(MeetingKind kind,float before,float now)
    {
        bool Passed(float at)=>before<at && now>=at;
        if(kind==MeetingKind.HighFive)return Passed(1.18f);
        if(kind==MeetingKind.PatACake){for(int beat=0;beat<7;beat++)if(Passed(.55f+beat*.34f))return true;}
        return false;
    }
    // `sad`: this one is comforted; `strong`: this one shows off.
    internal static void Apply(Node3D art,Node3D other,object owner,MeetingKind kind,bool first,bool sad,bool strong,float t)
    {
        float whole=TamagochiMeetings.Seconds(kind),w=Ease(0,.30f,t)*(1-Ease(whole-.35f,whole,t));if(w<=0 || art.GetParent() is not Node3D body || other.GetParent() is not Node3D peer)return;
        Node3D? Part(string name)=>art.FindChild(name,true,false) as Node3D;
        // Lift forward and up, spread to the side (radians); laid over the resting pose by its weight.
        void Paw(string side,float lift,float spread,float k=1){if(Part("Paddle"+side) is {} paw)paw.Rotation=paw.Rotation.Lerp(new(lift,0,side=="L" ? -spread : spread),w*k);}
        void Reach(string side,Vector3 at,float k){if(Part("Paddle"+side) is {} paw)ImportedTamagochi.ReachPaw(art,paw,at,w*k);}
        void Head(float nod,float turn,float tilt=0){if(Part("HeadPivot") is {} head)head.Rotation+=new Vector3(nod,turn,tilt)*w;}
        void Lean(float pitch,float yaw=0,float roll=0)=>art.Rotation+=new Vector3(pitch,yaw,roll)*w;
        void Up(float lift)=>art.Position+=Vector3.Up*lift*w;
        void Face(TamagochiExpression look)=>ImportedTamagochi.Express(art,owner,look,.3f,w);
        var way=peer.GlobalPosition-body.GlobalPosition;way.Y=0;float gap=way.Length(),wish=Spacing(kind);way=gap>.01f ? way/gap : Vector3.Forward;
        if(wish>0)
        {
            // Two small hops there and two back.
            float come=Ease(0,.42f,t),go=Ease(whole-.42f,whole,t),step=Mathf.Max(0,gap-wish)*.5f*come*(1-go),hop=come<1 ? come : go;
            art.Position+=new Vector3(0,hop>0 && hop<1 ? Mathf.Abs(Mathf.Sin(hop*Mathf.Pi*2))*.035f : 0,step);
        }
        var middle=(body.GlobalPosition+peer.GlobalPosition)*.5f;var side=new Vector3(way.Z,0,-way.X);
        // They face each other: the right paw of one meets the left paw of the other, straight before their shoulders.
        Vector3 Before(string paw,float high)=>middle+side*(paw=="R" ? .056f : -.056f)+Vector3.Up*high;string mine=first ? "R" : "L",free=first ? "L" : "R";
        switch(kind)
        {
            case MeetingKind.Wave:
            {
                float s=first ? t : Mathf.Max(0,t-.35f);Face(TamagochiExpression.Happy);Paw("R",-2.45f,.45f+.32f*Mathf.Sin(s*11),Ease(0,.3f,s));Head(-.06f,0,.10f*Mathf.Sin(s*5.5f));Up(Mathf.Abs(Mathf.Sin(s*5.5f))*.012f);break;
            }
            case MeetingKind.Bow:
            {
                float s=first ? t : t-.45f,bow=Ease(.1f,.6f,s)*(1-Ease(.95f,1.45f,s));Lean(.48f*bow);Head(.22f*bow,0);Paw("L",.25f*bow,.10f);Paw("R",.25f*bow,.10f);break;
            }
            case MeetingKind.HighFive:
            {
                float swing=Ease(.95f,1.18f,t)*(1-Ease(1.28f,1.5f,t)),raise=Ease(.35f,.8f,t);Face(t<1.18f ? TamagochiExpression.Focused : TamagochiExpression.Delighted);
                Paw(mine,-2.55f,.35f,raise*(1-Ease(1.5f,1.8f,t)));Lean(-.10f*raise*(1-swing)+.10f*swing);Reach(mine,Before(mine,.20f),swing);Up(.045f*Mathf.Sin(Mathf.Clamp((t-.95f)/.5f,0,1)*Mathf.Pi));
                float joy=Ease(1.4f,1.6f,t);Paw(free,-1.9f,.6f,joy);Up(Mathf.Abs(Mathf.Sin((t-1.4f)*9))*.03f*joy);break;
            }
            case MeetingKind.PatACake:
            {
                Face(TamagochiExpression.Delighted);float beat=(t-.38f)/.34f;int n=Mathf.Clamp(Mathf.FloorToInt(beat),0,6);float u=Mathf.Clamp(beat-n,0,1),clap=Mathf.Sin(u*Mathf.Pi);
                // One's own paws together, then the right, together, the left, together, both.
                bool one=n is 1 or 5 or 6,two=n is 3 or 5 or 6,right=first ? one : two,left=first ? two : one;
                Paw("L",-1.35f,.32f-.52f*(left ? 0 : clap));Paw("R",-1.35f,.32f-.52f*(right ? 0 : clap));
                if(right)Reach("R",Before("R",.18f),clap);if(left)Reach("L",Before("L",.18f),clap);
                Up(.012f*clap);Head(-.05f,0,(n%2==0 ? .07f : -.07f)*clap);break;
            }
            case MeetingKind.NoseTouch:
            {
                float touch=Ease(.4f,.85f,t);Face(t<.9f ? TamagochiExpression.Happy : TamagochiExpression.Delighted);Lean(.13f*touch);Head(.06f*touch,.10f*Mathf.Sin(t*6.5f)*touch,(first ? .16f : -.16f)*touch);
                Paw("L",-.35f,.35f,touch);Paw("R",-.35f,.35f,touch);break;
            }
            case MeetingKind.Secret:
            {
                if(first)
                {
                    float tell=Ease(.4f,.8f,t)*(1-Ease(2.0f,2.3f,t));Face(tell>.5f ? TamagochiExpression.Curious : TamagochiExpression.Happy);Lean(.16f*tell,-.34f*tell);Head(.02f*Mathf.Sin(t*19)*tell,0,-.14f*tell);Paw("L",-2.0f,-.25f,tell);
                }
                else
                {
                    float listen=Ease(.3f,.7f,t)*(1-Ease(1.8f,2.0f,t)),gasp=Ease(1.8f,1.95f,t);Face(gasp>.5f ? t<2.3f ? TamagochiExpression.Surprised : TamagochiExpression.Delighted : TamagochiExpression.Curious);
                    Head(-.05f*listen-.10f*gasp,.30f*listen,.20f*listen);Paw("L",-1.75f,-.10f,gasp);Paw("R",-1.75f,-.10f,gasp);Up(.035f*Mathf.Sin(Mathf.Clamp((t-1.8f)/.3f,0,1)*Mathf.Pi));
                }
                if(t>2.2f)Up(Mathf.Abs(Mathf.Sin(t*14))*.012f);break;
            }
            case MeetingKind.Twirl:
            {
                Face(TamagochiExpression.Delighted);float turn=Ease(.35f,1.15f,t)+Ease(1.25f,2.0f,t);art.Rotation+=new Vector3(0,(first ? 1 : -1)*turn*Mathf.Tau,0);
                Paw("L",-1.1f,1.05f);Paw("R",-1.1f,1.05f);Head(-.12f,0);Up(.05f*(Mathf.Sin(Ease(.35f,1.15f,t)*Mathf.Pi)+Mathf.Sin(Ease(1.25f,2.0f,t)*Mathf.Pi)));break;
            }
            case MeetingKind.Copycat:
            {
                // Three small poses; the other one repeats each of them a moment later.
                float s=first ? t : t-.42f;int n=Mathf.Clamp(Mathf.FloorToInt(s/.85f),0,2);float u=s-n*.85f,hold=s<0 ? 0 : Ease(0,.22f,u)*(1-Ease(.62f,.85f,u));Face(first ? TamagochiExpression.Happy : t<2.2f ? TamagochiExpression.Curious : TamagochiExpression.Delighted);
                // A mirror: what is left for one is right for the other.
                float m=first ? 1 : -1;string near=first ? "L" : "R",far=first ? "R" : "L";
                if(n==0){Head(0,0,.30f*m*hold);Paw(near,-2.2f,.5f,hold);}else if(n==1){Head(0,0,-.30f*m*hold);Paw(far,-2.2f,.5f,hold);}else{Paw("L",-2.7f,.25f,hold);Paw("R",-2.7f,.25f,hold);Lean(0,0,.12f*m*Mathf.Sin(u*12)*hold);}
                break;
            }
            case MeetingKind.Comfort:
            {
                if(sad){float better=Ease(1.7f,2.4f,t);Face(better>.5f ? TamagochiExpression.Happy : TamagochiExpression.Sad);Head(.30f*(1-better),0);Lean(.06f*(1-better));}
                else
                {
                    float pat=Ease(.45f,.8f,t)*(1-Ease(2.3f,2.6f,t));Face(TamagochiExpression.Happy);Lean(.10f*pat);Head(.04f,0,.12f*pat);
                    Reach("R",middle+side*.056f+way*.01f+Vector3.Up*(.175f+.028f*Mathf.Abs(Mathf.Sin(t*6.5f))),pat);
                }
                break;
            }
            case MeetingKind.Flower:
            {
                // From behind the back, over to the other one, who smells it and holds it up.
                float show=Ease(.35f,.75f,t),give=Ease(1.0f,1.25f,t),mineNow=1-Ease(1.35f,1.5f,t),smell=Ease(1.6f,1.85f,t)*(1-Ease(2.2f,2.4f,t)),lift=Ease(2.35f,2.6f,t);
                if(first)
                {
                    Face(t<1.4f ? TamagochiExpression.Happy : TamagochiExpression.Delighted);Paw("R",-1.05f,.05f,show*mineNow);Reach("R",Before("R",.19f)-way*.01f,give*mineNow);Head(-.03f,0,.10f*Mathf.Sin(t*4)*show);
                    if(t>1.8f)Up(Mathf.Abs(Mathf.Sin((t-1.8f)*8))*.014f);
                }
                else
                {
                    Face(t<.6f ? TamagochiExpression.Curious : t<1.4f ? TamagochiExpression.Surprised : TamagochiExpression.Delighted);Reach("L",Before("L",.19f)+way*.0f,Ease(1.05f,1.3f,t)*(1-Ease(1.5f,1.65f,t)));
                    Paw("L",-1.55f,-.10f,Ease(1.5f,1.7f,t)*(1-lift));Head(.16f*smell,0);Paw("L",-2.5f,.35f,lift);if(t>2.4f)Up(Mathf.Abs(Mathf.Sin((t-2.4f)*8))*.016f);
                }
                Bloom(first==(t<1.42f) ? Part("Paddle"+(first ? "R" : "L")) as Node3D : null,Ease(.3f,.6f,t)*w);break;
            }
            case MeetingKind.WhoIsTaller:
            {
                // Back to back; the smaller one goes on tiptoe, then both turn round and laugh.
                float turn=Ease(.35f,.85f,t)*(1-Ease(2.2f,2.6f,t));art.Rotation+=new Vector3(0,(first ? 1 : -1)*Mathf.Pi*turn,0);bool small=!strong;float stretch=small ? Ease(1.1f,1.35f,t)*(1-Ease(2.0f,2.2f,t)) : 0;
                Face(t>2.2f ? TamagochiExpression.Delighted : small && stretch>.3f ? TamagochiExpression.Focused : TamagochiExpression.Happy);Up(.045f*stretch+.004f*Mathf.Sin(t*31)*stretch);Head(-.10f*stretch-.06f*turn,0);
                Paw("R",-2.75f,-.25f,turn*(small ? stretch : Ease(1.4f,1.7f,t)));if(small)Paw("L",.35f,.30f,stretch);if(t>2.3f)Up(Mathf.Abs(Mathf.Sin((t-2.3f)*10))*.014f);break;
            }
            default:
            {
                if(strong)
                {
                    // Left, right, and both: look how strong!
                    float s=t-.3f;int n=Mathf.Clamp(Mathf.FloorToInt(s/.8f),0,2);float u=s-n*.8f,hold=s<0 ? 0 : Ease(0,.2f,u)*(1-Ease(.6f,.8f,u));Face(TamagochiExpression.Focused);
                    if(n!=1)Paw("L",-2.0f,.95f,hold);if(n!=0)Paw("R",-2.0f,.95f,hold);Lean(-.10f*hold,(n==0 ? .28f : n==1 ? -.28f : 0)*hold);Head(-.10f*hold,0);Up(.015f*hold);
                }
                else{float clap=.5f+.5f*Mathf.Sin(t*13);Face(t<.8f ? TamagochiExpression.Surprised : TamagochiExpression.Delighted);Paw("L",-1.25f,.10f-.42f*clap,Ease(.6f,.9f,t));Paw("R",-1.25f,.10f-.42f*clap,Ease(.6f,.9f,t));Head(-.10f,0);}
                break;
            }
        }
        ImportedTamagochi.KeepLimbsAttached(art);
    }
}
