using Godot;

namespace Mori;

// G.8: the body and face of a quarrel. One pose function for every Pet: gestures are ordinary ground gestures
// (Interaction pose, so a carry, a fall, sleep or water keep priority) and the face is a short lease of the
// executor that lapses by itself. A Pet that cannot stand yet shows the same feelings sitting.
public partial class ImportedTamagochi
{
    internal static TamagochiExpression ConflictFace(TamagochiConflictGesture gesture,float irritable)=>gesture switch
    {
        TamagochiConflictGesture.Notice=>TamagochiExpression.Surprised,TamagochiConflictGesture.Reach=>TamagochiExpression.Curious,
        TamagochiConflictGesture.Stomp or TamagochiConflictGesture.ShakePaw=>TamagochiExpression.Angry,
        TamagochiConflictGesture.Scold=>irritable>.45f ? TamagochiExpression.Angry : TamagochiExpression.Annoyed,
        TamagochiConflictGesture.Startled or TamagochiConflictGesture.Flustered=>TamagochiExpression.Afraid,
        // G.8A: making up. Every face lapses by itself into the usual one.
        TamagochiConflictGesture.Hesitate or TamagochiConflictGesture.Hope or TamagochiConflictGesture.Shy=>TamagochiExpression.Curious,
        TamagochiConflictGesture.Offer or TamagochiConflictGesture.Relief or TamagochiConflictGesture.Wave or TamagochiConflictGesture.Welcome=>TamagochiExpression.Happy,
        TamagochiConflictGesture.Cheer=>TamagochiExpression.Delighted,TamagochiConflictGesture.Downcast=>TamagochiExpression.Sad,
        TamagochiConflictGesture.Leave=>TamagochiExpression.Neutral,_=>TamagochiExpression.Annoyed
    };
    private static float StompCycle(float seconds)=>Mathf.Max(.36f,seconds/3.4f);
    // The foot meets the ground between two moments of the gesture (for its sound).
    internal static bool StompLanded(float before,float now,float seconds)
    {
        float cycle=StompCycle(seconds);int Count(float t)=>Mathf.Clamp(Mathf.FloorToInt(t/cycle+.26f),0,3);
        return Count(now)>Count(before);
    }
    // t = seconds into the gesture, seconds = its whole length.
    internal static void ConflictPose(Node3D art,object owner,TamagochiConflictGesture gesture,float t,float seconds,float irritable)
    {
        if(!Pose(art,TamagochiPoseKind.Interaction))return;
        ApplyGait(art,0,false,false);
        CloseEyes(art,false);
        StandForAction(art);
        var model=art as ImportedTamagochi;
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
            case TamagochiConflictGesture.Notice:
                // A small start: the head comes up, the paws part.
                at+=Vector3.Up*.020f*Mathf.Sin(Mathf.Clamp(t/.28f,0,1)*Mathf.Pi);
                look=new(-.16f*w,0,0);Paws(new Vector3(-.25f,.10f,.32f)*w);
                break;
            case TamagochiConflictGesture.Reach:
                // Both paws stretch for the other's toy.
                turn=new(.20f*w,0,0);look=new(-.05f*w,0,0);
                Paws(new Vector3(-1.30f-.12f*Mathf.Sin(t*9),.10f,.16f)*w);
                break;
            case TamagochiConflictGesture.Grumble:
            {
                // Chin down, paws pressed to the sides, the whole body mutters.
                float mutter=Mathf.Sin(t*13);
                turn=new(.09f*w,0,.025f*mutter*w);look=new(.20f*w,.10f*Mathf.Sin(t*3.2f)*w,.03f*mutter*w);
                Paws(new Vector3(.34f,.10f,.62f)*w);mouth=.35f*Mathf.Max(0,mutter)*w;
                break;
            }
            case TamagochiConflictGesture.Stomp:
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
            case TamagochiConflictGesture.ShakePaw:
            {
                // One raised paw shaken at the other, the free one on the side.
                float shake=Mathf.Sin(t*15);
                turn=new(.13f*w,0,-.05f*w);look=new((.02f+.05f*shake)*w,0,.05f*w);
                pawR=new((-2.05f+.34f*shake*heat)*w,-.12f*w,.30f*w);pawL=new(.30f*w,-.08f*w,-.62f*w);
                mouth=(.45f+.35f*shake)*w;
                break;
            }
            case TamagochiConflictGesture.Scold:
            {
                // Leans in on every syllable and beats the air with both paws.
                float beat=Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*11)),1.5f);
                turn=new((.07f+.10f*beat)*w*heat,0,.03f*Mathf.Sin(t*5.5f)*w);look=new((-.10f+.16f*beat)*w,0,0);
                Paws(new Vector3(-1.15f+.70f*beat,.12f,.42f)*w);mouth=(.25f+.70f*beat)*w;
                break;
            }
            case TamagochiConflictGesture.Listen:
            {
                // Waits its turn: arms folded, a slow breath, head a little on one side.
                float breath=Mathf.Sin(t*3);
                turn=new(-.05f*w,0,.012f*breath*w);look=new(-.05f*w,0,.09f*w);
                Fold(w);
                break;
            }
            case TamagochiConflictGesture.Startled:
            {
                // A hop backwards on the spot with both paws in front.
                float hop=Mathf.Sin(Mathf.Clamp(t/.30f,0,1)*Mathf.Pi);
                at+=new Vector3(0,.045f*hop,-.030f*w);turn=new(-.20f*w,0,.03f*Mathf.Sin(t*30)*w);look=new(.12f*w,0,0);
                Paws(new Vector3(-1.45f,.30f,.18f)*w);
                break;
            }
            case TamagochiConflictGesture.Flustered:
            {
                // Does not know where to look or what to do with its paws.
                float side=Mathf.Sin(t*5.2f);
                turn=new(.05f*w,.10f*side*w,.035f*Mathf.Sin(t*10.4f)*w);look=new(.10f*w,.42f*side*w,0);
                pawL=new((-1.10f+.25f*side)*w,.42f*w,-.12f*w);pawR=new((-1.10f-.25f*side)*w,-.42f*w,.12f*w);
                break;
            }
            case TamagochiConflictGesture.TurnedAway:
                // Nose in the air, arms folded, one impatient toe.
                turn=new(-.08f*w,0,0);look=new(-.26f*w,.14f*w,0);Fold(w);
                Raise(footR,.28f*Mathf.Max(0,Mathf.Sin(t*11))*w);
                break;
            case TamagochiConflictGesture.Hesitate:
            {
                // Rocks from one foot to the other, paws together in front, looks at the ground and up again.
                float sway=Mathf.Sin(t*4.4f),up=Mathf.Max(0,Mathf.Sin(t*3.1f-.6f));
                turn=new(.06f*w,.09f*sway*w,.055f*sway*w);look=new((.26f-.34f*up)*w,.16f*sway*w,.05f*sway*w);
                pawL=new((-.92f+.12f*sway)*w,.72f*w,-.06f*w);pawR=new((-.92f-.12f*sway)*w,-.72f*w,.06f*w);
                Raise(sway>0 ? footL : footR,.22f*Mathf.Abs(sway)*w);
                break;
            }
            case TamagochiConflictGesture.Offer:
            {
                // One paw is held out, the other stays at the chest; the head tilts and the paw comes a little closer.
                float reach=Mathf.SmoothStep(.10f,.55f,t),ask=Mathf.Sin(t*5.5f);
                turn=new((.05f+.09f*reach)*w,0,-.045f*w);look=new((.10f-.12f*reach)*w,0,(.13f+.03f*ask)*w);
                pawR=new((-1.18f-.10f*ask)*reach*w,-.10f*w,(.30f-.12f*reach)*w);pawL=new(-.80f*w,.66f*w,-.08f*w);
                
                break;
            }
            case TamagochiConflictGesture.Hope:
            {
                // Waits for an answer with the paw still half out.
                float breath=Mathf.Sin(t*3.6f);
                turn=new(.07f*w,0,-.03f*w);look=new((-.08f+.03f*breath)*w,0,.10f*w);
                pawR=new((-.92f-.06f*breath)*w,-.12f*w,.20f*w);pawL=new(-.72f*w,.60f*w,-.08f*w);
                break;
            }
            case TamagochiConflictGesture.Welcome:
            {
                // Holds out both paws and nods twice.
                float nod=Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*8)),1.3f);
                turn=new((.06f+.04f*nod)*w,0,0);look=new((-.08f+.24f*nod)*w,0,0);
                Paws(new Vector3(-1.12f+.10f*nod,.06f,.24f)*w);
                break;
            }
            case TamagochiConflictGesture.Shy:
            {
                // Taken by surprise: hides behind its paws, peeks out sideways, then nods a little.
                float peek=Mathf.SmoothStep(.55f,.95f,t/Mathf.Max(seconds,.1f)),side=Mathf.Sin(t*3.4f);
                turn=new(.05f*w,(-.16f*(1-peek)+.03f*side)*w,.03f*side*w);look=new((.24f-.26f*peek)*w,(-.30f*(1-peek)+.05f*side)*w,.08f*w);
                pawL=new((-1.95f+1.0f*peek)*w,.52f*w,-.02f*w);pawR=new((-1.95f+1.0f*peek)*w,-.52f*w,.02f*w);
                break;
            }
            case TamagochiConflictGesture.Cheer:
            {
                // Three small hops with both paws up.
                float hop=Mathf.Abs(Mathf.Sin(t*Mathf.Pi/Mathf.Max(seconds/3,.2f)));
                at+=Vector3.Up*.052f*hop*w;turn=new(-.05f*w,0,.05f*Mathf.Sin(t*7)*w);look=new((-.16f+.08f*hop)*w,0,0);
                Paws(new Vector3(-2.35f-.25f*hop,.05f,.42f+.12f*hop)*w);
                break;
            }
            case TamagochiConflictGesture.Relief:
            {
                // One deep breath out, shoulders down, a calm nod.
                float breath=Mathf.Sin(Mathf.Clamp(t/1.1f,0,1)*Mathf.Pi);
                at+=Vector3.Up*.010f*breath*w;turn=new((-.05f*breath+.02f)*w,0,.02f*Mathf.Sin(t*2.6f)*w);look=new((-.14f*breath+.10f*Mathf.SmoothStep(.9f,1.3f,t))*w,0,.06f*w);
                Paws(new Vector3(-.18f*breath,.05f,.16f+.22f*breath)*w);
                break;
            }
            case TamagochiConflictGesture.Downcast:
            {
                // Head and paws hang; it looks up once more and lets it be.
                float glance=Mathf.Sin(Mathf.Clamp((t-.55f*seconds)/(.3f*seconds),0,1)*Mathf.Pi);
                at+=Vector3.Down*.006f*w;turn=new(.12f*w,0,.015f*Mathf.Sin(t*2.4f)*w);look=new((.38f-.34f*glance)*w,.08f*w,0);
                Paws(new Vector3(.12f,.04f,.05f)*w);
                break;
            }
            case TamagochiConflictGesture.Wave:
            {
                float wave=Mathf.Sin(t*13);
                turn=new(-.02f*w,0,-.04f*w);look=new(-.10f*w,0,(.06f+.03f*wave)*w);
                pawR=new(-2.45f*w,-.05f*w,(.30f+.34f*wave)*w);pawL=new(0,0,-.12f*w);
                break;
            }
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
        // Making up keeps the mouth the Pet was born with, happy eyes or not; only a scolding mouth opens.
        SetMouth(art,owner,mouth);
        Express(art,owner,ConflictFace(gesture,irritable),.25f,gesture==TamagochiConflictGesture.Listen ? .75f : 1);
    }
    internal static void EndConflictPose(Node3D art,object owner)
    {
        ReleaseMouth(art,owner);
        ClearExpression(art,owner);
        if(art is ImportedTamagochi model && model.PoseKind!=TamagochiPoseKind.Interaction)return;
        MovePose(art,0,false,false,false,false,false,false);
    }
}
