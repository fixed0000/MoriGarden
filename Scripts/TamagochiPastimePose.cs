using Godot;

namespace Mori;

// Bodies for TamagochiPastime: laid over the standing pose every frame, like the meetings.
internal static class TamagochiPastimePose
{
    internal const float Blow=3.15f;
    private static float Ease(float from,float to,float at)=>Mathf.SmoothStep(0,1,Mathf.Clamp((at-from)/Mathf.Max(.001f,to-from),0,1));
    internal static Vector3 PawPoint(Node3D art)=>art.FindChild("PaddleR",true,false) is Node3D paw ? paw.ToGlobal(ImportedTamagochi.PaddleTipLocal(paw)) : art.GlobalPosition+Vector3.Up*.2f;
    internal static void Apply(Node3D art,object owner,PastimeKind kind,bool slips,float t)
    {
        float whole=TamagochiPastimePlan.Seconds(kind),w=Ease(0,.30f,t)*(1-Ease(whole-.35f,whole,t));if(w<=0)return;
        Node3D? Part(string name)=>art.FindChild(name,true,false) as Node3D;
        void Paw(string side,float lift,float spread,float k=1){if(Part("Paddle"+side) is {} paw)paw.Rotation=paw.Rotation.Lerp(new(lift,0,side=="L" ? -spread : spread),w*k);}
        void Foot(string side,Vector3 by,float pitch){if(Part("Foot"+side) is {} foot){foot.Position+=by*w;foot.Rotation+=new Vector3(pitch*w,0,0);}}
        void Head(float nod,float turn,float tilt=0){if(Part("HeadPivot") is {} head)head.Rotation+=new Vector3(nod,turn,tilt)*w;}
        void Lean(float pitch,float yaw=0,float roll=0)=>art.Rotation+=new Vector3(pitch,yaw,roll)*w;
        void Up(float lift)=>art.Position+=Vector3.Up*lift*w;
        void Face(TamagochiExpression look)=>ImportedTamagochi.Express(art,owner,look,.3f,w);
        switch(kind)
        {
            case PastimeKind.Dandelion:
            {
                // Down to the grass, up to the mouth, a deep breath, and away with it; then it looks after the seeds.
                float pick=Ease(.35f,.85f,t)*(1-Ease(1.05f,1.5f,t)),hold=Ease(1.1f,1.6f,t)*(1-Ease(4.6f,5.0f,t)),breath=Ease(2.3f,2.95f,t)*(1-Ease(2.98f,Blow,t)),puff=Ease(3.0f,Blow,t)*(1-Ease(3.7f,4.0f,t)),after=Ease(4.0f,4.4f,t);
                Lean(.50f*pick-.12f*breath+.14f*puff);Head(.12f*pick-.16f*breath+.10f*puff-.24f*after,0,.10f*after*Mathf.Sin(t*3));Paw("R",-.95f,-.05f,pick);Paw("R",-1.24f,-.40f,hold);Paw("L",.15f,.25f,breath);
                Face(t<1.6f ? TamagochiExpression.Curious : t<2.98f ? TamagochiExpression.Focused : puff>.4f ? TamagochiExpression.Surprised : TamagochiExpression.Delighted);
                float reach=Ease(5.0f,5.3f,t);Paw("L",-2.6f,.30f+.12f*Mathf.Sin(t*9),reach);Paw("R",-2.6f,.30f-.12f*Mathf.Sin(t*9),reach);Up(Mathf.Abs(Mathf.Sin((t-5)*7))*.030f*reach);break;
            }
            case PastimeKind.Somersault:
            {
                float ready=Ease(.1f,.5f,t)*(1-Ease(.5f,.7f,t)),turn;const float centre=.165f;
                if(!slips)
                {
                    // Two turns over the head, and a proud finish.
                    turn=Ease(.55f,1.5f,t)*.5f+Ease(1.5f,2.45f,t)*.5f;turn*=2;float tuck=Ease(.5f,.75f,t)*(1-Ease(2.25f,2.5f,t)),proud=Ease(2.6f,2.85f,t);
                    Roll(turn*Mathf.Tau,.055f*Mathf.Abs(Mathf.Sin(turn*Mathf.Pi)));Paw("L",-1.3f,-.15f,tuck);Paw("R",-1.3f,-.15f,tuck);Head(.24f*tuck,0);Paw("L",-2.6f,.55f,proud);Paw("R",-2.6f,.55f,proud);Up(.05f*Mathf.Sin(Mathf.Clamp((t-2.6f)/.4f,0,1)*Mathf.Pi));
                    Face(t<2.6f ? TamagochiExpression.Focused : TamagochiExpression.Delighted);
                }
                else
                {
                    // Once over, and there it lies on its back with its feet in the air, laughing; then it rocks back up.
                    float over=Ease(.55f,1.45f,t),rock=Ease(3.35f,3.8f,t);turn=over*.75f+rock*.25f;float lie=Ease(1.3f,1.5f,t)*(1-Ease(3.3f,3.5f,t));
                    Roll(turn*Mathf.Tau+.07f*Mathf.Sin(t*8)*lie,.05f*Mathf.Sin(over*Mathf.Pi)-(centre-.115f)*lie+.02f*Mathf.Sin(rock*Mathf.Pi));
                    Paw("L",-1.6f+.35f*Mathf.Sin(t*11),.5f,lie);Paw("R",-1.6f-.35f*Mathf.Sin(t*11),.5f,lie);Foot("L",new(0,0,.012f*Mathf.Sin(t*10)*lie),.35f*Mathf.Sin(t*10)*lie);Foot("R",new(0,0,-.012f*Mathf.Sin(t*10)*lie),-.35f*Mathf.Sin(t*10)*lie);
                    Face(t<1.4f ? TamagochiExpression.Focused : t<1.9f ? TamagochiExpression.Surprised : TamagochiExpression.Delighted);
                }
                Lean(.22f*ready);Paw("L",-2.2f,.35f,ready);Paw("R",-2.2f,.35f,ready);break;
                // Round the middle of the body, not round the feet; the weight does not take part, or it would unwind at the end.
                void Roll(float angle,float lift){var c=art.Transform.Basis.Y*centre;var axis=art.Transform.Basis.X.Normalized();art.Position+=c-c.Rotated(axis,angle)+Vector3.Up*lift;art.Transform=new(art.Transform.Basis.Rotated(axis,angle),art.Position);}
            }
            case PastimeKind.Balance:
            {
                // One foot off the ground: steadier, less steady, and a little hop when it is over.
                float stand=Ease(.35f,.8f,t)*(1-Ease(4.35f,4.6f,t)),shake=Ease(1.6f,4.2f,t)*stand,sway=Mathf.Sin(t*3.1f)*.035f+Mathf.Sin(t*7.3f)*.075f*shake;
                Lean(0,0,(-.11f+sway)*stand);Foot("L",new(0,.052f*stand,.02f*stand),.30f*stand);Paw("L",-.15f,1.25f+sway*3,stand);Paw("R",-.15f,1.25f-sway*3,stand);Head(-.03f,0,(.10f-sway*.8f)*stand);
                Face(t<2.6f ? TamagochiExpression.Focused : t<4.4f ? TamagochiExpression.Surprised : TamagochiExpression.Delighted);
                float joy=Ease(4.55f,4.8f,t);Paw("L",-2.5f,.45f,joy);Paw("R",-2.5f,.45f,joy);Up(Mathf.Abs(Mathf.Sin((t-4.6f)*8))*.030f*joy);break;
            }
            default:
            {
                // Reach up, bend to one side and to the other, twice; then two squats and a jump.
                Face(t<6 ? TamagochiExpression.Focused : TamagochiExpression.Delighted);float bend=Ease(.6f,1.1f,t)*(1-Ease(3.9f,4.2f,t)),side=Mathf.Sin((t-.75f)*Mathf.Tau/1.6f);Paw("L",-2.75f,.10f,bend);Paw("R",-2.75f,.10f,bend);Lean(0,0,.24f*side*bend);Head(-.05f*bend,0,.10f*side*bend);
                float squat=Ease(4.2f,4.5f,t)*(1-Ease(5.9f,6.0f,t)),down=(.5f-.5f*Mathf.Cos((t-4.4f)*Mathf.Tau/.78f))*squat;Paw("L",-1.5f,.05f,squat);Paw("R",-1.5f,.05f,squat);Up(-.030f*down);Lean(.14f*down);Foot("L",new(0,.030f*down,0),0);Foot("R",new(0,.030f*down,0),0);
                float jump=Mathf.Clamp((t-6.0f)/.55f,0,1),joy=Ease(5.95f,6.15f,t);Paw("L",-2.6f,.6f,joy);Paw("R",-2.6f,.6f,joy);Up(.10f*Mathf.Sin(jump*Mathf.Pi));break;
            }
        }
        ImportedTamagochi.KeepLimbsAttached(art);
    }
}
