using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// What the teacher of the academy wears and holds: a square cap with a tassel, a small tie, and the flute of the flute
// lesson in both paws. Cap and tie are measured on the model itself and follow its head and body through every movement.
public partial class GardenGame
{
    private readonly TamagochiGripHolder teacherHold=new(new object());

    private static (Aabb Box,Vector3[] Points) Measure(Node3D joint,IEnumerable<MeshInstance3D> parts)
    {
        var back=joint.GlobalTransform.AffineInverse();var points=parts.Where(p=>p.Mesh!=null).SelectMany(p=>{var to=back*p.GlobalTransform;return p.Mesh.GetFaces().Select(v=>to*v);}).ToArray();
        if(points.Length==0)return (new(new(-.12f,-.05f,-.12f),new(.24f,.24f,.24f)),points);
        var box=new Aabb(points[0],Vector3.Zero);foreach(var p in points)box=box.Expand(p);return (box,points);
    }

    private static void DressTeacher(Node3D teacher,Node3D art)
    {
        var felt=new StandardMaterial3D { AlbedoColor=new("27364f"),Roughness=.95f,MetallicSpecular=.15f };var gold=new StandardMaterial3D { AlbedoColor=new("d8a440"),Roughness=.6f,MetallicSpecular=.3f };
        if(art.FindChild("HeadPivot",true,false) is Node3D head)
        {
            var (box,points)=Measure(head,head.FindChildren("Head_*","MeshInstance3D",true,false).OfType<MeshInstance3D>());
            // The band sits where the crown of the head is as wide as a cap: measured from the top down.
            float wide=box.Size.X*.29f,rim=box.End.Y;var middle=new Vector2(box.GetCenter().X,box.GetCenter().Z);
            foreach(var p in points)if(p.Y>box.GetCenter().Y && new Vector2(p.X,p.Z).DistanceTo(middle)>=wide)rim=Mathf.Min(rim,p.Y);
            float top=points.Where(p=>new Vector2(p.X,p.Z).DistanceTo(middle)<wide).Select(p=>p.Y).DefaultIfEmpty(box.End.Y).Max();rim=Mathf.Clamp(rim,top-.10f,top-.02f);
            float high=top-rim+.030f;
            var cap=new Node3D { Name="TeacherCap",Position=new(middle.X,rim,middle.Y),Rotation=new(-.10f,0,.09f) };head.AddChild(cap);
            void Put(Mesh mesh,Vector3 at,Material skin,Vector3 turn=default){cap.AddChild(new MeshInstance3D { Mesh=mesh,Position=at,Rotation=turn,MaterialOverride=skin });}
            Put(new CylinderMesh { TopRadius=wide*.98f,BottomRadius=wide*1.06f,Height=high,RadialSegments=36 },new(0,high/2-.006f,0),felt);
            Put(new TorusMesh { InnerRadius=wide*1.02f,OuterRadius=wide*1.02f+.008f,Rings=36,RingSegments=8 },new(0,.002f,0),gold);
            float side=wide*3.1f;Put(new BoxMesh { Size=new(side,.011f,side) },new(0,high,0),felt,new(0,Mathf.Pi/4,0));
            Put(new SphereMesh { Radius=.011f,Height=.013f,RadialSegments=14,Rings=7 },new(0,high+.009f,0),gold);
            // The cord runs over the board to its corner; the tassel hangs there.
            var corner=new Vector3(side*.60f,high+.008f,.02f);Put(new CylinderMesh { TopRadius=.0028f,BottomRadius=.0028f,Height=corner.X,RadialSegments=8 },new(corner.X/2,corner.Y,corner.Z/2),gold,new(0,-Mathf.Atan2(corner.Z,corner.X),Mathf.Pi/2));
            Put(new CylinderMesh { TopRadius=.0028f,BottomRadius=.0028f,Height=.045f,RadialSegments=8 },corner+Vector3.Down*.022f,gold);
            Put(new SphereMesh { Radius=.0075f,Height=.015f,RadialSegments=12,Rings=6 },corner+Vector3.Down*.047f,gold);Put(new CylinderMesh { TopRadius=.0055f,BottomRadius=.012f,Height=.036f,RadialSegments=12 },corner+Vector3.Down*.068f,gold);
        }
        if(art.FindChild("Body_1",true,false) is MeshInstance3D body && body.GetParent() is Node3D frame)
        {
            var (box,points)=Measure(frame,new[]{body});float height=box.Size.Y,centre=box.GetCenter().X;
            // How far the belly stands out in the middle, at each height.
            float Front(float y){float best=float.MinValue;foreach(var p in points)if(Mathf.Abs(p.X-centre)<.030f && Mathf.Abs(p.Y-y)<height*.09f)best=Mathf.Max(best,p.Z);return best==float.MinValue ? box.End.Z : best;}
            float high=box.End.Y-height*.17f,low=box.Position.Y+height*.33f;var red=new StandardMaterial3D { AlbedoColor=new("b8413a"),Roughness=.85f,MetallicSpecular=.2f,CullMode=BaseMaterial3D.CullModeEnum.Disabled };
            var tool=new SurfaceTool();tool.Begin(Mesh.PrimitiveType.Triangles);const int rows=14;
            float Half(float k)=>k<.80f ? Mathf.Lerp(.011f,.024f,k/.80f) : .024f*(1-k)/.20f;
            Vector3 P(int i,int s){float k=i/(float)rows,y=Mathf.Lerp(high,low,k);return new(centre+s*Half(k),y,Front(y)+(s==0 ? .011f : .004f));}
            for(int i=0;i<rows;i++)foreach(int s in new[]{-1,0})foreach(var (r,c) in new[]{(i,s),(i,s+1),(i+1,s+1),(i,s),(i+1,s+1),(i+1,s)})tool.AddVertex(P(r,c));
            tool.GenerateNormals();frame.AddChild(new MeshInstance3D { Name="TeacherTie",Mesh=tool.Commit(),MaterialOverride=red });
            frame.AddChild(new MeshInstance3D { Name="TeacherKnot",Mesh=new SphereMesh { Radius=.017f,Height=.028f,RadialSegments=16,Rings=8 },Position=new(centre,high+.004f,Front(high)+.007f),Scale=new(1.05f,1,.7f),MaterialOverride=red });
            foreach(int s in new[]{-1,1})frame.AddChild(new MeshInstance3D { Name="TeacherCollar",Mesh=new PrismMesh { Size=new(.050f,.026f,.008f),LeftToRight=s<0 ? 1 : 0 },Position=new(centre+s*.032f,high+.012f,Front(high)+.002f),Rotation=new(-.25f,s*.42f,Mathf.Pi+s*.30f),MaterialOverride=new StandardMaterial3D { AlbedoColor=new("f3ede0"),Roughness=.9f } });
        }
        var flute=new Node3D { Name="TeacherFlute" };teacher.AddChild(flute);
        var tube=GardenArt.Cylinder(flute,Vector3.Zero,.0135f,.30f,new("d5bd81"));tube.RotationDegrees=new(0,0,90);
        foreach(float x in new[]{-.146f,.146f}){var ring=GardenArt.Cylinder(flute,new(x,0,0),.0155f,.010f,new("9c7440"));ring.RotationDegrees=new(0,0,90);}
        for(int i=0;i<5;i++)GardenArt.Ball(flute,new(-.066f+i*.034f,.0128f,.002f),new(.013f,.004f,.013f),new("665540"));
    }

    // Held as a Pet of the garden holds its flute: before the belly, a paw at either side. While the teacher sings, draws or
    // dances it is put away, and the paws are free.
    private void StepTeacherFlute(Node3D art,Node3D flute,bool held)
    {
        flute.Visible=held;if(!held){teacherHold.Release();return;}
        var size=ToyCar.BodySize(art);float breath=Mathf.Sin(time*1.6f);
        flute.Position=(ToyCar.FluteHoldOffset+new Vector3(0,.039f+.003f*breath,0))*size;flute.Rotation=new(0,0,.10f+.03f*breath);
        if(teacherHold.Hold(art) is {} grip)TamagochiGrip.TwoPaws(art,flute.ToGlobal(new(-.065f,0,0)),flute.ToGlobal(new(.085f,0,0)),1,grip);
    }
}
