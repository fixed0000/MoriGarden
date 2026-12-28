using Godot;

namespace Mori;

// G.8: the body and face of a quarrel. One pose function for every Pet: gestures are ordinary ground gestures
// (Interaction pose, so a carry, a fall, sleep or water keep priority) and the face is a short lease of the
// executor that lapses by itself. A Pet that cannot stand yet shows the same feelings sitting.
public partial class ImportedChao
{
    internal static ChaoExpression ConflictFace(ChaoConflictGesture gesture,float irritable)=>gesture switch
    {
        ChaoConflictGesture.Notice=>ChaoExpression.Surprised,ChaoConflictGesture.Reach=>ChaoExpression.Curious,
        ChaoConflictGesture.Stomp or ChaoConflictGesture.ShakePaw=>ChaoExpression.Angry,
        ChaoConflictGesture.Scold=>irritable>.45f ? ChaoExpression.Angry : ChaoExpression.Annoyed,
        ChaoConflictGesture.Startled or ChaoConflictGesture.Flustered=>ChaoExpression.Afraid,
        ChaoConflictGesture.Leave=>ChaoExpression.Neutral,_=>ChaoExpression.Annoyed
    };
    private static float StompCycle(float seconds)=>Mathf.Max(.36f,seconds/3.4f);
    // The foot meets the ground between two moments of the gesture (for its sound).
    internal static bool StompLanded(float before,float now,float seconds)
    {
        float cycle=StompCycle(seconds);int Count(float t)=>Mathf.Clamp(Mathf.FloorToInt(t/cycle+.26f),0,3);
        return Count(now)>Count(before);
    }
    // t = seconds into the gesture, seconds = its whole length.
    internal static void ConflictPose(Node3D art,object owner,ChaoConflictGesture gesture,float t,float seconds,float irritable)
    {
        if(!Pose(art,ChaoPoseKind.Interaction))return;
        ApplyGait(art,0,false,false);
        CloseEyes(art,false);
        StandForAction(art);
        var model=art as ImportedChao;
        if(model!=null)model.alignSoles=false;
        var head=art.FindChild("HeadPivot",true,false) as Node3D;
        var left=art.FindChild("PaddleL",true,false) as Node3D;
        var right=art.FindChild("PaddleR",true,false) as Node3D;
        var footL=art.FindChild("FootL",true,false) as Node3D;
        var footR=art.FindChild("FootR",true,false) as Node3D;
        float w=Mathf.SmoothStep(0,.20f,t)*(1-.85f*Mathf.SmoothStep(seconds-.18f,seconds,t));
        float heat=.8f+.5f*irritable;
        Vector3 at=Vector3.Up*.008f,turn=Vector3.Zero,look=Vector3.Zero,pawL=Vector3.Zero,pawR=Vector3.Zero;
        float mouth=0;
        void Paws(Vector3 r){pawR=r;pawL=new(r.X,-r.Y,-r.Z);}
        void Raise(Node3D? foot,float lift)
        {
            if(foot==null || model==null || !model.feet.TryGetValue(foot,out var rest))return;
            foot.Position=rest+new Vector3(0,.075f*lift,.030f*lift);foot.Rotation=new(-.45f*lift,0,0);
        }
        switch(gesture)
        {
            case ChaoConflictGesture.Notice:
                // A small start: the head comes up, the paws part.
                at+=Vector3.Up*.020f*Mathf.Sin(Mathf.Clamp(t/.28f,0,1)*Mathf.Pi);
                look=new(-.16f*w,0,0);Paws(new Vector3(-.25f,.10f,.32f)*w);
                break;
            case ChaoConflictGesture.Reach:
                // Both paws stretch for the other's toy.
                turn=new(.20f*w,0,0);look=new(-.05f*w,0,0);
                Paws(new Vector3(-1.30f-.12f*Mathf.Sin(t*9),.10f,.16f)*w);
                break;
            case ChaoConflictGesture.Grumble:
            {
                // Chin down, paws pressed to the sides, the whole body mutters.
                float mutter=Mathf.Sin(t*13);
                turn=new(.09f*w,0,.025f*mutter*w);look=new(.20f*w,.10f*Mathf.Sin(t*3.2f)*w,.03f*mutter*w);
                Paws(new Vector3(.34f,.10f,.62f)*w);mouth=.35f*Mathf.Max(0,mutter)*w;
                break;
            }
            case ChaoConflictGesture.Stomp:
            {
                // Two stomps with one foot, then one with the other; the body drops with every one.
                float cycle=StompCycle(seconds),beat=t/cycle;int n=(int)beat;float u=beat-n;
                float lift=n<3 ? (u<.62f ? Mathf.Sin(u/.62f*Mathf.Pi*.5f) : Mathf.Max(0,1-(u-.62f)/.12f)) : 0;
                float drop=n<3 && u>.74f ? Mathf.Sin((u-.74f)/.26f*Mathf.Pi) : 0;
                bool rightFoot=n!=1;
                Raise(rightFoot ? footR : footL,lift*w);
                at+=Vector3.Down*.010f*drop;
                turn=new(.07f*w+.05f*drop,0,(rightFoot ? 1 : -1)*.10f*lift*w);look=new((.12f+.10f*drop)*w,0,0);
                Paws(new Vector3(.20f-.65f*lift,.05f,.70f-.10f*drop)*w*heat);
                break;
            }
            case ChaoConflictGesture.ShakePaw:
            {
                // One raised paw shaken at the other, the free one on the side.
                float shake=Mathf.Sin(t*15);
                turn=new(.13f*w,0,-.05f*w);look=new((.02f+.05f*shake)*w,0,.05f*w);
                pawR=new((-2.05f+.34f*shake*heat)*w,-.12f*w,.30f*w);pawL=new(.30f*w,-.08f*w,-.62f*w);
                mouth=(.45f+.35f*shake)*w;
                break;
            }
            case ChaoConflictGesture.Scold:
            {
                // Leans in on every syllable and beats the air with both paws.
                float beat=Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*11)),1.5f);
                turn=new((.07f+.10f*beat)*w*heat,0,.03f*Mathf.Sin(t*5.5f)*w);look=new((-.10f+.16f*beat)*w,0,0);
                Paws(new Vector3(-1.15f+.70f*beat,.12f,.42f)*w);mouth=(.25f+.70f*beat)*w;
                break;
            }
            case ChaoConflictGesture.Listen:
            {
                // Waits its turn: arms folded, a slow breath, head a little on one side.
                float breath=Mathf.Sin(t*3);
                turn=new(-.05f*w,0,.012f*breath*w);look=new(-.05f*w,0,.09f*w);
                Fold(w);
                break;
            }
            case ChaoConflictGesture.Startled:
            {
                // A hop backwards on the spot with both paws in front.
                float hop=Mathf.Sin(Mathf.Clamp(t/.30f,0,1)*Mathf.Pi);
                at+=new Vector3(0,.045f*hop,-.030f*w);turn=new(-.20f*w,0,.03f*Mathf.Sin(t*30)*w);look=new(.12f*w,0,0);
                Paws(new Vector3(-1.45f,.30f,.18f)*w);
                break;
            }
            case ChaoConflictGesture.Flustered:
            {
                // Does not know where to look or what to do with its paws.
                float side=Mathf.Sin(t*5.2f);
                turn=new(.05f*w,.10f*side*w,.035f*Mathf.Sin(t*10.4f)*w);look=new(.10f*w,.42f*side*w,0);
                pawL=new((-1.10f+.25f*side)*w,.42f*w,-.12f*w);pawR=new((-1.10f-.25f*side)*w,-.42f*w,.12f*w);
                break;
            }
            case ChaoConflictGesture.TurnedAway:
                // Nose in the air, arms folded, one impatient toe.
                turn=new(-.08f*w,0,0);look=new(-.26f*w,.14f*w,0);Fold(w);
                Raise(footR,.28f*Mathf.Max(0,Mathf.Sin(t*11))*w);
                break;
        }
        void Fold(float k){pawL=new(-1.02f*k,.62f*k,-.10f*k);pawR=new(-.88f*k,-.62f*k,.10f*k);}
        if(model is {crawls:true})
        {
            // Not standing yet: seated, and without stomping.
            at=new(0,-.025f,0);
            foreach(var (foot,side) in new[]{(footL,-1),(footR,1)})
                if(foot!=null && model.feet.TryGetValue(foot,out var rest)){foot.Position=rest;foot.Rotation=new(-.9f,0,side*.12f);}
        }
        art.Position=at;art.Rotation=turn;
        if(head!=null)head.Rotation=look;
        if(left!=null)left.Rotation=pawL;
        if(right!=null)right.Rotation=pawR;
        SetMouth(art,owner,mouth);
        Express(art,owner,ConflictFace(gesture,irritable),.25f,gesture==ChaoConflictGesture.Listen ? .75f : 1);
    }
    internal static void EndConflictPose(Node3D art,object owner)
    {
        ReleaseMouth(art,owner);
        ClearExpression(art,owner);
        if(art is ImportedChao model && model.PoseKind!=ChaoPoseKind.Interaction)return;
        MovePose(art,0,false,false,false,false,false,false);
    }
}
