using System.Collections.Generic;
using Godot;

namespace Mori;

// The two ends of the scarf hang free behind the back. Each is a short chain on the bones the model already has: it is
// pulled down by its weight, stays behind when the hero sets off, streams back at a run, flies up in a fall and moves
// a little in the wind. Only what is seen; nothing else reads it.
internal sealed partial class AvatarWalk
{
    private const float ScarfDrag=.22f,ScarfWeight=9,ScarfShape=48,ScarfCalm=3.2f;
    private sealed class Tail
    {
        internal int[] Bones=System.Array.Empty<int>();
        internal Vector3[] Rest=System.Array.Empty<Vector3>();   // the joints and the end, as the model was made
        internal Vector3[] At=System.Array.Empty<Vector3>(),Speed=System.Array.Empty<Vector3>();
        internal float Side;
    }
    private List<Tail>? tails;
    private int chest=-1;
    private bool scarfPlaced;
    internal bool HasScarf=>Tails.Count>0;
    // For the checks: where the end of one side is, in the hero's own space, seen from where it is tied.
    internal Vector3 ScarfEnd(int side)=>tails is {} all && side<all.Count && scarfPlaced ? skeleton.ToLocal(all[side].At[^1])-skeleton.ToLocal(all[side].At[0])-(all[side].Rest[^1]-all[side].Rest[0]) : Vector3.Zero;
    internal float ScarfGap(int side)
    {
        // Nowhere nearer to the back than it was made.
        var tail=Tails[side];var body=(skeleton.GlobalTransform*ChestFrame).AffineInverse();float worst=0;
        for(int i=1;i<tail.At.Length;i++)worst=Mathf.Max(worst,(body*tail.At[i]).Z-tail.Rest[i].Z);
        return worst;
    }
    private Transform3D ChestFrame=>skeleton.GetBoneGlobalPose(chest)*skeleton.GetBoneGlobalRest(chest).AffineInverse();
    private List<Tail> Tails
    {
        get
        {
            if(tails!=null)return tails;
            tails=new();chest=skeleton.FindBone("spine.003");if(chest<0)return tails;
            foreach(string side in new[]{"L","R"})
            {
                var bones=new List<int>();
                for(int i=1;skeleton.FindBone($"scarf.{i:00}.{side}") is >=0 and var bone;i++)bones.Add(bone);
                if(bones.Count<2)continue;
                var tail=new Tail{Bones=bones.ToArray(),Rest=new Vector3[bones.Count+1]};
                for(int i=0;i<bones.Count;i++)tail.Rest[i]=skeleton.GetBoneGlobalRest(bones[i]).Origin;
                var last=skeleton.GetBoneGlobalRest(bones[^1]);
                tail.Rest[^1]=last.Origin+last.Basis.Y.Normalized()*tail.Rest[^2].DistanceTo(tail.Rest[^3]);
                tail.Side=Mathf.Sign(tail.Rest[0].X);tail.At=new Vector3[tail.Rest.Length];tail.Speed=new Vector3[tail.Rest.Length];tails.Add(tail);
            }
            return tails;
        }
    }

    // After every other pose of the frame: the anchors have to be where the neck is now.
    internal void Scarf(float dt,Vector3 wind)
    {
        if(Tails.Count==0 || dt<=0)return;
        dt=Mathf.Min(dt,.034f);var chestPose=ChestFrame;var body=skeleton.GlobalTransform*chestPose;var back=body.AffineInverse();
        bool placed=scarfPlaced && tails![0].At[0].DistanceTo(body*tails[0].Rest[0])<.6f;scarfPlaced=true;
        for(int n=0;n<tails!.Count;n++)
        {
            var tail=tails[n];
            if(!placed)for(int i=0;i<tail.At.Length;i++){tail.At[i]=body*tail.Rest[i];tail.Speed[i]=Vector3.Zero;}
            float unrest=.35f*Mathf.Sin(clock*1.3f+n*1.9f)+.22f*Mathf.Sin(clock*2.9f+n);
            var anchor=body*tail.Rest[0];var carried=((anchor-tail.At[0])/dt).LimitLength(12);tail.At[0]=anchor;
            for(int i=1;i<tail.At.Length;i++)
            {
                var before=tail.At[i];float loose=i/(tail.At.Length-1f);
                var air=wind*(1+.5f*unrest)-tail.Speed[i];
                var pull=Vector3.Down*ScarfWeight*.35f+air*(.9f+air.Length()*ScarfDrag)+body.Basis.X.Normalized()*unrest*.4f;
                pull+=(body*tail.Rest[i]-before)*ScarfShape*Mathf.Lerp(1.5f,.7f,loose);
                tail.Speed[i]=carried+(tail.Speed[i]+pull*dt-carried)*Mathf.Exp(-ScarfCalm*dt);
                var at=before+tail.Speed[i]*dt;
                for(int pass=0;pass<5;pass++)
                {
                    // Outside the back, on its own side, and not over the shoulders.
                    var own=back*at;own.Z=Mathf.Min(own.Z,tail.Rest[i].Z+.004f);own.Y=Mathf.Min(own.Y,tail.Rest[0].Y-.01f*i);own.X=tail.Side*Mathf.Clamp(own.X*tail.Side,.018f,.19f);
                    at=body*own;
                    var from=tail.At[i-1];var along=at-from;
                    at=from+(along.LengthSquared()>1e-6f ? along.Normalized() : Vector3.Down)*tail.Rest[i].DistanceTo(tail.Rest[i-1]);
                }
                tail.Speed[i]=((at-before)/dt).LimitLength(9);tail.At[i]=at;
            }
            var toOwn=skeleton.GlobalTransform.AffineInverse();var turned=chestPose.Basis.Orthonormalized();
            for(int i=0;i<tail.Bones.Length;i++)
            {
                var made=(turned*(tail.Rest[i+1]-tail.Rest[i])).Normalized();var now=(toOwn.Basis*(tail.At[i+1]-tail.At[i])).Normalized();
                var desired=new Basis(new Quaternion(made,now))*turned*skeleton.GetBoneGlobalRest(tail.Bones[i]).Basis.Orthonormalized();
                desired=skeleton.GetBoneGlobalPose(skeleton.GetBoneParent(tail.Bones[i])).Basis.Orthonormalized().Inverse()*desired;
                skeleton.SetBonePoseRotation(tail.Bones[i],desired.GetRotationQuaternion());
            }
        }
    }
}
