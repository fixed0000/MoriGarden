using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// `--garden-dump`: every solid thing of Mori Garden as triangles, for the Blender script that models its stone round them.
public partial class GardenGame
{
    private bool gardenDumpStarted;
    private void RunGardenDump(){if(gardenDumpStarted)return;gardenDumpStarted=true;DumpGarden();}
    private async void DumpGarden()
    {
        try
        {
            SetPhysicsProcess(false);SetupStadiumDemo();stadium?.Leave();petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden);
            for(int i=0;i<3;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            string folder=ProjectSettings.GlobalizePath("res://artifacts/garden-dump/");Directory.CreateDirectory(folder);
            using var data=new BinaryWriter(File.Create(folder+"solids.bin"));using var list=new StreamWriter(folder+"solids.txt");int offset=0;
            void Write(string kind,string name,string meta,Vector3[] faces,Transform3D at)
            {
                list.WriteLine(FormattableString.Invariant($"{kind}\t{name.Replace('\t',' ')}\t{meta}\t{offset}\t{faces.Length}\t{at.Origin.X:0.###},{at.Origin.Y:0.###},{at.Origin.Z:0.###}"));
                foreach(var p in faces){var q=at*p;data.Write(q.X);data.Write(q.Y);data.Write(q.Z);}offset+=faces.Length;
            }
            foreach(var body in world.FindChildren("*","StaticBody3D",true,false).OfType<StaticBody3D>())
            {
                string meta=string.Join(",",body.GetMetaList().Select(m=>m.ToString()))+$";layer={body.CollisionLayer}";
                string owner=body.Name.ToString();if(owner.StartsWith("@") || owner.StartsWith("_"))owner=(body.GetParent()?.Name.ToString() ?? "")+"/"+owner;
                foreach(var shape in body.GetChildren().OfType<CollisionShape3D>())
                    if(shape.Shape!=null && !shape.Disabled)Write("solid",owner,meta+";"+shape.Shape.GetClass(),shape.Shape.GetDebugMesh() is {} m && shape.Shape is not ConcavePolygonShape3D && m.GetSurfaceCount()>0 ? Hull(shape.Shape) : shape.Shape is ConcavePolygonShape3D c ? c.Data : Array.Empty<Vector3>(),shape.GlobalTransform);
            }
            foreach(var mesh in world.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>())
                if(mesh.Mesh!=null && mesh.IsVisibleInTree())Write("mesh",mesh.GetPath().ToString().Split("/root/")[^1],mesh.MaterialOverride==GardenSurfaceMaterials.Mountain ? "mountain" : mesh.MaterialOverride==GardenSurfaceMaterials.Stone ? "stone" : mesh.MaterialOverride is ShaderMaterial ? "shader" : "plain",mesh.Mesh.GetFaces(),mesh.GlobalTransform);
            foreach(var many in world.FindChildren("*","MultiMeshInstance3D",true,false).OfType<MultiMeshInstance3D>())
                list.WriteLine($"multi\t{many.GetPath()}\t{many.Multimesh.InstanceCount}\t{many.Multimesh.Mesh?.GetFaces().Length}");
            GD.Print("GARDEN_DUMP_OK");GetTree().Quit();
        }
        catch(Exception e){GD.PrintErr("GARDEN_DUMP_FAILED: "+e);GetTree().Quit(1);}
        static Vector3[] Hull(Shape3D shape)
        {
            return shape switch
            {
                BoxShape3D b=>new BoxMesh { Size=b.Size }.GetFaces(),
                SphereShape3D s=>new SphereMesh { Radius=s.Radius,Height=s.Radius*2 }.GetFaces(),
                CylinderShape3D c=>new CylinderMesh { TopRadius=c.Radius,BottomRadius=c.Radius,Height=c.Height }.GetFaces(),
                CapsuleShape3D c=>new CapsuleMesh { Radius=c.Radius,Height=c.Height }.GetFaces(),
                ConvexPolygonShape3D p=>p.Points,   // a cloud; Blender makes the hull
                _=>Array.Empty<Vector3>()
            };
        }
    }
}
