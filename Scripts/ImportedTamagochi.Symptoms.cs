using Godot;

namespace Mori;

// G.3B: the gestures of illness symptoms. One pose function draws every illness from its gesture kind
// (TamagochiIllnessCatalog configures which). They are ordinary ground gestures (Interaction pose, never a
// protected base): a carry, a fall, sleep or swimming keep priority over them, and the face is a
// short Express lease of the symptom's owner, released with it.
public partial class ImportedTamagochi
{
    internal static void SymptomPose(Node3D art,TamagochiSymptomGesture gesture,float k,object owner)
    {
        if(!Pose(art,TamagochiPoseKind.Interaction))return;
        ApplyGait(art,0,false,false);
        CloseEyes(art,false);
        k=Mathf.Clamp(k,0,1);
        float t=k*Mathf.Tau;
        var head=art.FindChild("HeadPivot",true,false) as Node3D;
        var left=art.FindChild("PaddleL",true,false) as Node3D;
        var right=art.FindChild("PaddleR",true,false) as Node3D;
        // Envelope: ease into the gesture and back out of it.
        float w=Mathf.Sin(k*Mathf.Pi);
        art.Rotation=Vector3.Zero;art.Position=Vector3.Zero;
        switch(gesture)
        {
            case TamagochiSymptomGesture.Cough:
            {
                // Two small coughs: the head and body dip forward, a paw near the mouth.
                float pulse=Mathf.Max(0,Mathf.Sin(t*2))*w;
                art.Rotation=new(.10f*pulse,0,0);
                if(head!=null)head.Rotation=new(.32f*pulse,0,0);
                if(right!=null)right.Rotation=new(-1.25f*w,-.30f*w,.40f*w);
                Express(art,owner,TamagochiExpression.Annoyed,.25f,.6f);
                break;
            }
            case TamagochiSymptomGesture.Sneeze:
            {
                // Breath in (head back), a sneeze (snap forward), then a short shiver.
                float snap=k<.45f ? -.30f*(k/.45f) : k<.55f ? .45f : .45f*Mathf.Max(0,1-(k-.55f)/.2f);
                float shiver=k>.6f ? Mathf.Sin(k*90)*.06f*(1-k)/.4f : 0;
                art.Rotation=new(.08f*Mathf.Max(0,snap),0,shiver);
                if(head!=null)head.Rotation=new(snap,0,0);
                Express(art,owner,k<.5f ? TamagochiExpression.Surprised : TamagochiExpression.Sad,.25f,.7f);
                break;
            }
            case TamagochiSymptomGesture.Scratch:
            {
                // A paw scratches the side; the body leans into it.
                float rub=Mathf.Sin(t*4);
                art.Rotation=new(0,0,-.10f*w);
                if(left!=null)left.Rotation=new(-.55f*w,.25f*w,(-.95f+.25f*rub)*w);
                if(head!=null)head.Rotation=new(.10f*w,-.30f*w,0);
                Express(art,owner,TamagochiExpression.Annoyed,.25f,.6f);
                break;
            }
            case TamagochiSymptomGesture.WipeNose:
            {
                // A paw goes up to the nose and wipes side to side.
                float wipe=Mathf.Sin(t*3)*.25f;
                if(right!=null)right.Rotation=new(-1.50f*w,(-.55f+wipe)*w,.55f*w);
                if(head!=null)head.Rotation=new(.15f*w,.12f*w,0);
                Express(art,owner,TamagochiExpression.Sad,.25f,.5f);
                break;
            }
            case TamagochiSymptomGesture.Hiccup:
            {
                // Three short, rhythmic jolts.
                float jolt=Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*3)),8);
                art.Position=new(0,.035f*jolt,0);
                if(head!=null)head.Rotation=new(-.18f*jolt,0,0);
                if(left!=null)left.Rotation=new(-.30f*jolt,0,-.25f*jolt);
                if(right!=null)right.Rotation=new(-.30f*jolt,0,.25f*jolt);
                Express(art,owner,TamagochiExpression.Surprised,.25f,.5f*jolt+.2f);
                break;
            }
            case TamagochiSymptomGesture.HoldBelly:
            {
                // Both paws on the tummy, the head bowed, a displeased face; a slow sway.
                art.Rotation=new(.12f*w,0,Mathf.Sin(t)*.05f*w);
                if(head!=null)head.Rotation=new(.35f*w,0,0);
                if(left!=null)left.Rotation=new(-.85f*w,.55f*w,-.35f*w);
                if(right!=null)right.Rotation=new(-.85f*w,-.55f*w,.35f*w);
                Express(art,owner,TamagochiExpression.Sad,.25f,.8f);
                break;
            }
        }
    }

    // The gesture ended or was interrupted: its face lease goes, the body returns to an ordinary stand.
    internal static void EndSymptomPose(Node3D art,object owner)
    {
        ClearExpression(art,owner);
        if(art is ImportedTamagochi model && model.PoseKind!=TamagochiPoseKind.Interaction)return; // another owner already posed it
        MovePose(art,0,false,false,false,false,false,false);
    }
}
