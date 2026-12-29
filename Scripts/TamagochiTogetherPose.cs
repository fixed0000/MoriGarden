using System;
using System.Linq;
using Godot;
using Pet=Mori.TamagochiIntroductions.Candidate;

namespace Mori;

// The bodies of a circle. Everything is laid over the standing or walking pose each frame and ends with the game.
internal static class TamagochiTogetherPose
{
    private const float Beat=.5f;
    private static float Ease(float from,float to,float at)=>Mathf.SmoothStep(0,1,Mathf.Clamp((at-from)/Mathf.Max(.001f,to-from),0,1));
    private static Node3D? Part(Node3D art,string name)=>art.FindChild(name,true,false) as Node3D;
    private static void Paw(Node3D art,string side,float lift,float spread,float k){if(Part(art,"Paddle"+side) is {} paw)paw.Rotation=paw.Rotation.Lerp(new(lift,0,side=="L" ? -spread : spread),Mathf.Clamp(k,0,1));}
    private static void Reach(Node3D art,string side,Vector3 at,float k){if(k>.001f && Part(art,"Paddle"+side) is {} paw)ImportedTamagochi.ReachPaw(art,paw,at,k);}
    private static void Head(Node3D art,float nod,float turn,float tilt=0){if(Part(art,"HeadPivot") is {} head)head.Rotation+=new Vector3(nod,turn,tilt);}
    internal static void Call(Node3D art,object owner,float t){ImportedTamagochi.Express(art,owner,TamagochiExpression.Happy);Paw(art,"R",-2.4f,.45f+.3f*Mathf.Sin(t*10),1);Head(art,-.05f,0,.08f*Mathf.Sin(t*5));ImportedTamagochi.KeepLimbsAttached(art);}

    // The three rounds of the wave become quicker; then all jump at once.
    private static readonly float[] Rounds={.4f,3.2f,5.3f,6.9f};
    private static float WaveAt(int count,int index,float t)
    {
        float best=0;for(int r=0;r<3;r++){float long_=Rounds[r+1]-Rounds[r],mine=Rounds[r]+long_*(index+.5f)/count,wide=Mathf.Max(.42f,long_/count*1.15f);best=Mathf.Max(best,Mathf.Clamp(1-Mathf.Abs(t-mine)/wide,0,1));}return Mathf.SmoothStep(0,1,best);
    }
    internal static bool Claps(TogetherKind kind,int count,float before,float now)
    {
        bool Passed(float at)=>before<at && now>=at;
        if(kind==TogetherKind.WaveRound)for(int i=0;i<3;i++)if(Passed(7.6f+i*.8f))return true;
        if(kind==TogetherKind.RingDance)return Passed(6.2f) || Passed(12.5f);
        return false;
    }
    internal static int? Voice(TogetherKind kind,int count,float before,float now)
    {
        bool Passed(float at)=>before<at && now>=at;
        switch(kind)
        {
            case TogetherKind.RingDance:if(Passed(.2f))return 0;if(Passed(6.3f))return 1;if(Passed(14.2f))return 2;break;
            case TogetherKind.Train:if(Passed(.3f) || Passed(8))return 0;if(Passed(15))return count-1;break;
            case TogetherKind.Whispers:for(int i=0;i<count-1;i++)if(Passed(.5f+i*1.7f))return i;if(Passed((count-1)*1.7f+.7f))return count-1;break;
            case TogetherKind.WaveRound:if(Passed(7.6f))return 0;if(Passed(9.2f))return 1;break;
            default:if(Passed(5))return 0;if(Passed(12.5f))return 1;break;
        }
        return null;
    }
    internal static void Apply(Node3D art,object owner,TogetherKind kind,int index,Pet[] all,Vector3 middle,float t,float whole,float gait,bool moving)
    {
        int count=all.Length;var body=all[index].Actor;var next=all[(index+1)%count].Actor;var before=all[(index+count-1)%count].Actor;float w=Ease(0,.45f,t)*(1-Ease(whole-.4f,whole,t));
        void Face(TamagochiExpression look)=>ImportedTamagochi.Express(art,owner,look);
        if(kind==TogetherKind.SkyGazing){Sky(art,owner,index,count,t,whole);return;}
        ImportedTamagochi.StepPose(art,gait,moving);float bob=Mathf.Abs(Mathf.Sin(t/Beat*Mathf.Pi));
        // The one who stands on the right side of this body as it looks: numbers grow with the angle, so in a circle that looks inwards the next one is on its left or right for good.
        var right=body.GlobalBasis.X;bool nextIsRight=(next.GlobalPosition-body.GlobalPosition).Dot(right)>0;var rightOne=nextIsRight ? next : before;var leftOne=nextIsRight ? before : next;
        // The model looks along +Z, so its own left paw is on +X.
        string paw(bool onRight)=>onRight ? PawOnPlusX(art) : Other(PawOnPlusX(art));
        switch(kind)
        {
            case TogetherKind.RingDance:
            {
                Face(TamagochiExpression.Delighted);float close=Ease(12.4f,13.2f,t),jump=t>12.4f ? Mathf.Abs(Mathf.Sin((t-12.4f)/.8f*Mathf.Pi))*(1-Ease(whole-.5f,whole-.1f,t)) : 0;
                // Paw in paw: both reach for the point between them; at the end all paws go up together.
                float high=.17f+.02f*bob+.075f*close*Mathf.Clamp(jump*1.3f,0,1);art.Position+=Vector3.Up*(.012f*bob+.045f*jump*close)*w;
                foreach(bool r in new[]{true,false}){var peer=r ? rightOne : leftOne;Reach(art,paw(r),(body.GlobalPosition+peer.GlobalPosition)*.5f+Vector3.Up*high,w);}
                Head(art,-.05f*w,0,.09f*Mathf.Sin(t/Beat*Mathf.Pi)*w);art.Rotation+=new Vector3(0,0,.05f*Mathf.Sin(t/Beat*Mathf.Pi)*w);break;
            }
            case TogetherKind.Train:
            {
                Face(index==0 ? TamagochiExpression.Focused : TamagochiExpression.Delighted);float push=t*7;art.Position+=Vector3.Up*.010f*Mathf.Abs(Mathf.Sin(push+index*.6f))*w;
                if(index==0){Paw(art,"L",-1.25f+.55f*Mathf.Sin(push),.12f,w);Paw(art,"R",-1.25f-.55f*Mathf.Sin(push),.12f,w);if(t is >8 and <9.2f)Paw(art,"R",-2.7f,.2f,Ease(8,8.2f,t)*(1-Ease(8.9f,9.2f,t)));}
                else
                {
                    // Paws on the back of the one before.
                    var way=(before.GlobalPosition-body.GlobalPosition) with{Y=0};float gap=way.Length();way=way.Normalized();var side=new Vector3(way.Z,0,-way.X);
                    foreach(bool r in new[]{true,false}){float s=(right.Dot(side)>0)==r ? 1 : -1;Reach(art,paw(r),body.GlobalPosition+way*(gap-.155f)+side*s*.075f+Vector3.Up*.185f,w);}
                    art.Rotation+=new Vector3(.10f*w,0,0);
                }
                Head(art,-.04f*w,0,.07f*Mathf.Sin(push*.5f+index)*w);break;
            }
            case TogetherKind.Whispers:
            {
                float mine=index*1.7f,heard=mine-1.7f,end=(count-1)*1.7f;var toNext=art.GetParent<Node3D>().ToLocal(next.GlobalPosition);var toBefore=art.GetParent<Node3D>().ToLocal(before.GlobalPosition);
                float tell=index<count-1 ? Ease(mine+.25f,mine+.6f,t)*(1-Ease(mine+1.45f,mine+1.8f,t)) : 0,listen=index>0 ? Ease(heard+.25f,heard+.6f,t)*(1-Ease(heard+1.45f,heard+1.8f,t)) : 0;
                float nextSide=Mathf.Sign(toNext.X),beforeSide=Mathf.Sign(toBefore.X);Face(TamagochiExpression.Curious);
                art.Rotation+=new Vector3(0,nextSide*.55f*tell+beforeSide*.30f*listen,-nextSide*.13f*tell-beforeSide*.10f*listen);Head(art,.02f*Mathf.Sin(t*18)*tell,nextSide*.35f*tell-beforeSide*.10f*listen,beforeSide*.0f-nextSide*.10f*tell);
                Paw(art,paw(nextSide<0),-2.0f,-.22f,tell);if(tell>.4f)Face(TamagochiExpression.Happy);
                // The last one hears something quite different from what was said at first; everybody laughs.
                float gasp=index==count-1 ? Ease(end+.3f,end+.45f,t)*(1-Ease(end+1.1f,end+1.4f,t)) : 0,laugh=Ease(end+1.0f,end+1.3f,t)*(1-Ease(whole-.4f,whole,t));
                if(gasp>.3f)Face(TamagochiExpression.Surprised);if(laugh>.3f)Face(TamagochiExpression.Delighted);
                Paw(art,"L",-1.75f,-.12f,gasp);Paw(art,"R",-1.75f,-.12f,gasp);art.Position+=Vector3.Up*(.05f*Mathf.Sin(Mathf.Clamp((t-end-.3f)/.4f,0,1)*Mathf.Pi)*(index==count-1 ? 1 : 0)+.014f*Mathf.Abs(Mathf.Sin(t*11+index))*laugh);
                Paw(art,"L",-.75f,-.25f,laugh);Paw(art,"R",-.75f,-.25f,laugh);Head(art,-.16f*laugh,0,.10f*Mathf.Sin(t*9+index*1.3f)*laugh);break;
            }
            default:
            {
                float up=WaveAt(count,index,t),jump=0;for(int i=0;i<3;i++)jump=Mathf.Max(jump,Mathf.Sin(Mathf.Clamp((t-7.6f-i*.8f)/.55f,0,1)*Mathf.Pi));Face(up>.3f || t>7.4f ? TamagochiExpression.Delighted : TamagochiExpression.Focused);
                float raise=Mathf.Max(up,jump);Paw(art,"L",-2.60f,.95f,raise);Paw(art,"R",-2.60f,.95f,raise);art.Position+=Vector3.Up*(.035f*up+.075f*jump);Head(art,-.12f*raise,0);
                // Eyes follow the wave round the circle.
                if(raise<.2f && t<6.9f){int r=t<Rounds[1] ? 0 : t<Rounds[2] ? 1 : 2;float at=(t-Rounds[r])/(Rounds[r+1]-Rounds[r])*count-.5f,off=Mathf.PosMod(at-index+count/2f,count)-count/2f;Head(art,0,Mathf.Clamp(off*.35f,-.6f,.6f)*(nextIsRight ? 1 : -1));}
                break;
            }
        }
        ImportedTamagochi.KeepLimbsAttached(art);
    }
    private static string Other(string side)=>side=="L" ? "R" : "L";
    private static string PawOnPlusX(Node3D art)=>Part(art,"PaddleL") is {} left && Part(art,"PaddleR") is {} r && left.GlobalPosition.DistanceSquaredTo(art.ToGlobal(Vector3.Right*5))<r.GlobalPosition.DistanceSquaredTo(art.ToGlobal(Vector3.Right*5)) ? "L" : "R";
    // On the back, heads together; one after another points at something up there, and the neighbours look.
    private static void Sky(Node3D art,object owner,int index,int count,float t,float whole)
    {
        ImportedTamagochi.CloudPose(art,t+index*1.7f,Mathf.Min(t/1.1f,1));float turn=(t-3)/4;int who=Mathf.FloorToInt(turn);float u=(turn-who)*4;
        if(t<3 || t>whole-2)return;ImportedTamagochi.Express(art,owner,u<2.8f && who%count==index ? TamagochiExpression.Delighted : TamagochiExpression.Curious);
        if(who%count!=index)return;float point=Ease(.2f,.7f,u)*(1-Ease(2.4f,3,u));Paw(art,"R",-1.65f+.10f*Mathf.Sin(u*3),.15f+.18f*Mathf.Sin(u*2.1f),point);ImportedTamagochi.KeepLimbsAttached(art);
    }
}
