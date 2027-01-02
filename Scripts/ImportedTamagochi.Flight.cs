using System.Collections.Generic;
using Godot;

namespace Mori;

// (U.4.5) Guided flight: one pose for Mori, residents, expedition companions and race flight
// segments. The body leans slightly forward, both legs trail back and hold still relative to the
// body, the head lifts a little so the face looks ahead, the arms hang relaxed and the two real
// wings beat in small symmetric strokes about their own roots. The layer is applied inside
// MovePose after the gait, eased in on takeoff and out on landing, and only when the caller says
// the Tamagochi is in guided flight (TamagochiMotion.GuidedFlight: a glide by a Tamagochi that passes the
// existing flight predicate). A jump or a fall keeps the ordinary air pose.
public partial class ImportedTamagochi
{
    internal const float FlightBodyPitchDegrees=24, FlightHeadLiftDegrees=8, FlightLegTrail=.95f;
    internal const float WingBeatRadians=.20f, WingBeatHz=2.4f, FlightEaseRate=9f;
    internal static readonly Vector3 FlightFootOffset=new(0,.012f,-.024f);
    private static readonly string[] WingNames={"WingL","WingR"};
    private float flightWeight, flightClock=-1, flightBeat;
    private readonly Dictionary<Node3D,Transform3D> wingRest=new();
    internal float FlightWeight=>flightWeight;
    internal float WingBeatAngle { get; private set; }

    // The supplied "Wings" mesh holds both wings in one surface with no bones. Each half becomes its
    // own mesh under a joint at that wing's root, placed so the rest look is unchanged; the beat
    // then turns each wing about its root instead of swinging both wings as one plate.
    private static void SplitWings(Node scene)
    {
        if (scene.FindChild("Wings",false,false) is not MeshInstance3D wings || wings.Mesh is not ArrayMesh mesh ||
            mesh.GetSurfaceCount()!=1) return;
        var arrays=mesh.SurfaceGetArrays(0);
        var vertices=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var indices=arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        if (vertices.Length==0 || indices.Length==0) return;
        var material=mesh.SurfaceGetMaterial(0);
        var halves=new List<(string Suffix,Vector3 Root,ArrayMesh Mesh)>(2);
        foreach (var (suffix,side) in new[]{("L",-1f),("R",1f)})
        {
            var map=new Dictionary<int,int>();var picked=new List<int>();var triangles=new List<int>();
            for (int t=0;t+2<indices.Length;t+=3)
            {
                if (vertices[indices[t]].X*side<=0 || vertices[indices[t+1]].X*side<=0 || vertices[indices[t+2]].X*side<=0) continue;
                for (int k=0;k<3;k++)
                {
                    int source=indices[t+k];
                    if (!map.TryGetValue(source,out int target)){target=picked.Count;map[source]=target;picked.Add(source);}
                    triangles.Add(target);
                }
            }
            if (triangles.Count==0) return;
            // The root: the mean of this wing's inner edge (its vertices nearest the body's midline).
            float inner=float.MaxValue;foreach (int i in picked) inner=Mathf.Min(inner,Mathf.Abs(vertices[i].X));
            Vector3 root=Vector3.Zero;int count=0;
            foreach (int i in picked) if (Mathf.Abs(vertices[i].X)<inner+.025f){root+=vertices[i];count++;}
            root/=Mathf.Max(1,count);
            var half=new Godot.Collections.Array();half.Resize((int)Mesh.ArrayType.Max);
            for (int a=0;a<(int)Mesh.ArrayType.Max;a++)
            {
                if (a==(int)Mesh.ArrayType.Index) continue;
                var source=arrays[a];
                half[a]=source.VariantType switch
                {
                    Variant.Type.PackedVector3Array=>Pick(source.AsVector3Array(),picked,1),
                    Variant.Type.PackedVector2Array=>Pick(source.AsVector2Array(),picked,1),
                    Variant.Type.PackedColorArray=>Pick(source.AsColorArray(),picked,1),
                    Variant.Type.PackedFloat32Array=>Pick(source.AsFloat32Array(),picked,source.AsFloat32Array().Length/vertices.Length),
                    _=>default
                };
            }
            half[(int)Mesh.ArrayType.Index]=triangles.ToArray();
            var wingMesh=new ArrayMesh();wingMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,half);
            if(wingMesh.GetSurfaceCount()!=1)return;
            wingMesh.SurfaceSetMaterial(0,material);
            halves.Add((suffix,root,wingMesh));
        }
        foreach(var (suffix,root,wingMesh) in halves)
        {
            var joint=new Node3D{Name="Wing"+suffix,Transform=wings.Transform*new Transform3D(Basis.Identity,root)};
            scene.AddChild(joint);
            joint.AddChild(new MeshInstance3D{Name="Wings"+suffix,Mesh=wingMesh,MaterialOverride=wings.MaterialOverride,
                CastShadow=wings.CastShadow,Position=-root});
        }
        scene.RemoveChild(wings);wings.QueueFree();
    }
    private static T[] Pick<T>(T[] source,List<int> picked,int stride)
    {
        if (stride<1 || source.Length<picked.Count*stride) return System.Array.Empty<T>();
        var result=new T[picked.Count*stride];
        for (int i=0;i<picked.Count;i++) for (int s=0;s<stride;s++) result[i*stride+s]=source[picked[i]*stride+s];
        return result;
    }
    internal static bool IsWingMesh(string name)=>name=="Wings" || name=="WingsL" || name=="WingsR";

    // Applied by MovePose after the gait and the ordinary air pose. Weight eases to 1 while guided
    // flight lasts (takeoff) and back to 0 after it (landing), so the pose never snaps.
    private void FlightLayer(bool guided)
    {
        float elapsed=presentationClock-flightClock;
        // MovePose can be requested repeatedly before the next presentation update.
        // Reapply the pose against the new gait, but advance easing and phase only once.
        float dt=flightClock<0 || elapsed>.1f ? 1f/60 : Mathf.Max(0,elapsed);
        flightClock=presentationClock;
        flightWeight=Mathf.MoveToward(flightWeight,guided ? 1 : 0,dt*FlightEaseRate*(guided ? .5f : 1));
        if (flightWeight<=0)
        {
            if (WingBeatAngle!=0 || flightBeat!=0) RestoreWings();
            return;
        }
        float w=Mathf.SmoothStep(0,1,flightWeight);
        alignSoles=false;
        var body=RotationDegrees;
        RotationDegrees=new(Mathf.Lerp(body.X,FlightBodyPitchDegrees,w),body.Y*(1-w),body.Z*(1-w));
        if (FindChild("HeadPivot",true,false) is Node3D head)
        {
            // Counter the body's lean and lift a little: the face looks ahead, slightly up.
            var target=Quaternion.FromEuler(new(Mathf.DegToRad(-FlightBodyPitchDegrees-FlightHeadLiftDegrees),0,0));
            head.Quaternion=head.Quaternion.Normalized().Slerp(target,w).Normalized();
        }
        foreach (var (suffix,side) in new[]{("L",-1),("R",1)})
        {
            if (FindChild("Foot"+suffix,true,false) is Node3D foot)
            {
                if (!feet.TryGetValue(foot,out var rest)) feet[foot]=rest=foot.Position;
                // Trailing back and held: no step phase reaches the feet in flight.
                var trail=new Transform3D(new Basis(Vector3.Right,FlightLegTrail),rest+FlightFootOffset);
                foot.Transform=foot.Transform.InterpolateWith(trail,w);
            }
            if (FindChild("Paddle"+suffix,true,false) is Node3D paddle)
            {
                if (!paddleRest.TryGetValue(paddle,out var restPaddle)) paddleRest[paddle]=restPaddle=(paddle.Position,paddle.Scale);
                var relaxed=new Transform3D(Basis.FromEuler(new(-.12f,0,side*.30f)).Scaled(restPaddle.Scale),restPaddle.Position);
                paddle.Transform=paddle.Transform.InterpolateWith(relaxed,w);
            }
        }
        flightBeat+=dt*WingBeatHz*Mathf.Tau;if (flightBeat>Mathf.Tau) flightBeat-=Mathf.Tau;
        WingBeatAngle=WingBeatRadians*w*Mathf.Sin(flightBeat);
        SetWings(WingBeatAngle);
    }
    // Each wing turns about its root's forward axis from its rest transform: left and right mirror
    // each other (both tips up together) and nothing accumulates between frames.
    // Opened wide (above 0): an actor unfolds its wings before the jump. Everybody else keeps 0.
    private float spread;
    internal static void OpenWings(Node3D art,float open){if(art is ImportedTamagochi model)model.spread=open;}
    private void SetWings(float angle)
    {
        for (int i=0;i<WingNames.Length;i++)
            if (FindChild(WingNames[i],true,false) is Node3D wing)
            {
                if (!wingRest.TryGetValue(wing,out var rest)) wingRest[wing]=rest=wing.Transform;
                float side=i==0 ? -1 : 1;
                wing.Transform=new Transform3D(rest.Basis*new Basis(Vector3.Back,side*angle).Scaled(Vector3.One*(1+spread)),rest.Origin);
            }
    }
    private void RestoreWings(){flightBeat=0;WingBeatAngle=0;SetWings(0);}
    internal Transform3D? WingRestTransform(string name)=>FindChild(name,true,false) is Node3D wing && wingRest.TryGetValue(wing,out var rest) ? rest : null;
}
