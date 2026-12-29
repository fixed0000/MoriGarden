using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The little mouth a Tamagochi is born with, as in SA2: none, a "v" or a "^", both with a soft point. It belongs to
// the Tamagochi for life (chosen by chance from its own id) and stays
// the same in every expression; only singing covers it. Drawn on the skin like the smile lines of the eyes,
// so it survives a change of the model underneath: it only needs a head surface and two eyes.
internal enum TamagochiMouth { None,Down,Up }
public partial class ImportedTamagochi
{
    private MeshInstance3D? bornMouth;
    internal TamagochiMouth Mouth { get; private set; }
    internal bool MouthShown=>bornMouth?.Visible==true;
    // The model's own muzzle: three raised plates in the body colour under the eyes. They stood out of the head
    // like a separate box in many expressions; the head behind them is whole.
    private static bool IsMuzzle(string name)=>name is "Center_Mouth" or "Left_Mouth" or "Right_Mouth";

    internal static TamagochiMouth MouthOf(string id,PetState? state)
    {
        // The first Tamagochi has the same id in every save: its own birth mark tells one from another.
        string key=state?.BirthMark is {Length:>0} mark ? id+"/"+mark : id;
        float u=TamagochiCreativeSkills.Individual(key,"mouth");
        return u<1/3f ? TamagochiMouth.None : u<2/3f ? TamagochiMouth.Down : TamagochiMouth.Up;
    }
    internal static void SetBornMouth(Node3D art,TamagochiMouth kind)
    {
        if(art is not ImportedTamagochi model || model.bornMouth!=null && model.Mouth==kind || model.bornMouth==null && kind==TamagochiMouth.None){if(art is ImportedTamagochi same)same.Mouth=kind;return;}
        model.Mouth=kind;
        if(model.bornMouth!=null){model.bornMouth.GetParent()?.RemoveChild(model.bornMouth);model.bornMouth.QueueFree();model.bornMouth=null;}
        if(kind!=TamagochiMouth.None)model.bornMouth=model.DrawMouth(kind);
    }
    private MeshInstance3D? DrawMouth(TamagochiMouth kind)
    {
        if(FindChild("HeadPivot",true,false) is not Node3D head)return null;
        var eyes=head.GetChildren().OfType<MeshInstance3D>().Where(m=>m.Name.ToString().EndsWith("_Eye")).Select(m=>m.Transform*m.GetAabb()).ToArray();
        if(eyes.Length==0)return null;
        float centre=eyes.Average(b=>b.GetCenter().X),bottom=eyes.Min(b=>b.Position.Y),tall=eyes.Average(b=>b.Size.Y),front=eyes.Max(b=>b.End.Z);
        // Between the eyes and just under them; a third as wide as the eyes are apart.
        float half=tall*.20f,rise=tall*.17f,soft=.30f,thick=tall*.030f;var at=new Vector2(centre,bottom+tall*.02f);
        float sign=kind==TamagochiMouth.Down ? 1 : -1;
        var surface=FaceSurface(head);const int steps=20;
        Vector2 Point(int i)
        {
            // A hyperbola: two straight sides meeting in a rounded corner.
            float x=-1+2f*i/steps,y=(MathF.Sqrt(x*x+soft*soft)-soft)/(MathF.Sqrt(1+soft*soft)-soft);
            return at+new Vector2(x*half,sign*(y-.5f)*rise);
        }
        Vector3 On(Vector2 p){float z=surface(p);return new(p.X,p.Y,(float.IsNegativeInfinity(z) ? front : z)+.0010f);}
        var ribbon=new SurfaceTool();ribbon.Begin(Mesh.PrimitiveType.Triangles);
        Vector2 Across(int i)=>(Point(Math.Min(steps,i+1))-Point(Math.Max(0,i-1))).Orthogonal().Normalized()*thick*(i is 0 or steps ? .45f : 1);
        for(int i=0;i<steps;i++)
        {
            var a=Point(i);var b=Point(i+1);var u=Across(i);var v=Across(i+1);
            foreach(var p in new[]{a-u,b-v,b+v,a-u,b+v,a+u})ribbon.AddVertex(On(p));
        }
        ribbon.GenerateNormals();
        var mouth=new MeshInstance3D{Name="BornMouth",Mesh=ribbon.Commit(),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride=FirstModel ? new StandardMaterial3D{AlbedoColor=new Color("8a1f2c"),CullMode=BaseMaterial3D.CullModeEnum.Disabled,ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded} : ink};
        head.AddChild(mouth);return mouth;
    }
    // The front of the head (its Head_* meshes) as a height over the face plane: z at (x, y), or negative
    // infinity beside it. In the space of the node the face hangs from.
    private static Func<Vector2,float> FaceSurface(Node3D parent)
    {
        var triangles=new List<(Vector3 A,Vector3 B,Vector3 C)>();
        foreach(var mesh in parent.FindChildren("Head_*","MeshInstance3D",true,false).OfType<MeshInstance3D>())
        {
            var relative=mesh.GetParent()==parent ? mesh.Transform : parent.GlobalTransform.AffineInverse()*mesh.GlobalTransform;
            for(int surface=0;surface<mesh.Mesh.GetSurfaceCount();surface++)
            {
                var arrays=mesh.Mesh.SurfaceGetArrays(surface);
                var vertices=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();var indices=arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                for(int i=0;i+2<indices.Length;i+=3)triangles.Add((relative*vertices[indices[i]],relative*vertices[indices[i+1]],relative*vertices[indices[i+2]]));
            }
        }
        return point=>
        {
            float front=float.NegativeInfinity;
            foreach(var (v0,v1,v2) in triangles)
            {
                float d=(v1.Y-v2.Y)*(v0.X-v2.X)+(v2.X-v1.X)*(v0.Y-v2.Y);
                if(Mathf.Abs(d)<.00000001f)continue;
                float u=((v1.Y-v2.Y)*(point.X-v2.X)+(v2.X-v1.X)*(point.Y-v2.Y))/d,v=((v2.Y-v0.Y)*(point.X-v2.X)+(v0.X-v2.X)*(point.Y-v2.Y))/d,w=1-u-v;
                if(Mathf.Min(u,Mathf.Min(v,w))>=-.0001f)front=Mathf.Max(front,u*v0.Z+v*v1.Z+w*v2.Z);
            }
            return front;
        };
    }
}
