using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// `--solid-check`: what can be seen at the height of the hero's body can also be felt. Every drawn thing of every place is
// sampled where the hero could stand in it; a thing without a collider near those samples is named with its place and size.
public partial class GardenGame
{
    private bool solidCheckStarted;
    private void RunSolidChecks(){if(solidCheckStarted)return;solidCheckStarted=true;CheckSolids();}
    private sealed record SolidFinding(string Area,string Node,Vector3 At,Vector3 Size,int Open,int All);

    // Where the hero can really stand: a walk from the arrival over the whole place, cell by cell, with his own body.
    // What gives way by its nature: grass, ferns, reeds, flowers, hanging leaves, ivy flat on a wall, the pictures in the gates,
    // small finds on the ground and light that has no body.
    private static readonly string[] Soft={ "Grass0","Grass1","Blades","DetailGrass","IsleGrass","Fern","Rushes","Flowers","Bloom","Fungi","Ivy","Leaves","Crown","Needles","PineSnow","Portal","NaturalInterest","_sway","FoxLight","FalseLight","Wisp","RecoveringPlants","Particles","WaterfallSheet","MeadowWater" };
    private const float SolidCell=.3f;
    private Dictionary<Vector2I,List<float>> Walkable(IEnumerable<Vector3> starts)
    {
        var space=world.GetWorld3D().DirectSpaceState;var stands=new Dictionary<Vector2I,List<float>>();var queue=new Queue<Vector3>();
        using var body=new CapsuleShape3D { Radius=.27f,Height=1.62f };using var probe=new PhysicsShapeQueryParameters3D { Shape=body,CollisionMask=Barrier.Walkers|Barrier.HeroLayer };
        bool Stand(Vector3 at,out Vector3 feet)
        {
            feet=at;if(new Vector2((KeepInZone(zone,at,allowWater:true)-at).X,(KeepInZone(zone,at,allowWater:true)-at).Z).Length()>.05f)return false;
            var hit=space.IntersectRay(PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.45f,at+Vector3.Down*.6f,1));if(hit.Count==0 || hit["normal"].AsVector3().Y<.58f)return false;
            feet=hit["position"].AsVector3();probe.Transform=new(Basis.Identity,feet+Vector3.Up*(.81f+.13f));return space.IntersectShape(probe,1).Count==0;
        }
        void Add(Vector3 at)
        {
            var key=new Vector2I(Mathf.RoundToInt(at.X/SolidCell),Mathf.RoundToInt(at.Z/SolidCell));if(!stands.TryGetValue(key,out var levels))stands[key]=levels=new();
            if(levels.Any(y=>Mathf.Abs(y-at.Y)<.5f))return;var there=new Vector3(key.X*SolidCell,at.Y,key.Y*SolidCell);if(!Stand(there,out var feet))return;levels.Add(feet.Y);queue.Enqueue(feet);
        }
        foreach(var s in starts)foreach(var d in new[]{Vector3.Zero,Vector3.Right,Vector3.Left,Vector3.Back,Vector3.Forward})Add(s+d*.6f);
        while(queue.TryDequeue(out var from) && stands.Count<400000)foreach(var d in new[]{Vector3.Right,Vector3.Left,Vector3.Back,Vector3.Forward})Add(from+d*SolidCell);
        return stands;
    }

    private List<SolidFinding> OpenThings(string area)
    {
        var found=new List<SolidFinding>();var stands=Walkable(WorldCatalog.Default.Routes.Where(r=>r.To==area).Select(r=>WorldTravel.Point(r.Arrival)).Append(player.Position).Concat(zone==GardenZone.Garden ? new[]{new Vector3(0,0,5),new Vector3(3,0,8)} : Array.Empty<Vector3>()));
        if(stands.Count==0)throw new Exception(area+": nowhere to stand");
        GD.Print($"SOLID_WALK {area}: {stands.Values.Sum(v=>v.Count)*SolidCell*SolidCell:0} square metres");
        void Sample(Node node,Mesh mesh,Transform3D at,string name)
        {
            var box=at*mesh.GetAabb();if(box.Size.Y<.30f || Mathf.Max(box.Size.X,box.Size.Z)<.12f)return;
            var middle=new Vector2I(Mathf.RoundToInt(box.GetCenter().X/SolidCell),Mathf.RoundToInt(box.GetCenter().Z/SolidCell));int reach=Mathf.CeilToInt(Mathf.Max(box.Size.X,box.Size.Z)/2/SolidCell)+1;
            if(reach<12){bool any=false;for(int x=-reach;x<=reach && !any;x++)for(int z=-reach;z<=reach && !any;z++)any=stands.TryGetValue(middle+new Vector2I(x,z),out var here) && here.Count>0;if(!any)return;}
            var faces=mesh.GetFaces();if(faces.Length<3)return;var cells=new HashSet<Vector3I>();int stride=Math.Max(1,faces.Length/3/3000);
            for(int i=0;i+2<faces.Length;i+=3*stride)
            {
                var a=at*faces[i];var b=at*faces[i+1];var c=at*faces[i+2];float size=(b-a).Cross(c-a).Length()/2;int n=Math.Clamp((int)Mathf.Ceil(Mathf.Sqrt(size)/.18f),1,60);
                for(int u=0;u<=n;u++)for(int v=0;v<=n-u;v++){var p=a+(b-a)*u/n+(c-a)*v/n;cells.Add(new(Mathf.RoundToInt(p.X/.1f),Mathf.RoundToInt(p.Y/.2f),Mathf.RoundToInt(p.Z/.1f)));}
                if(cells.Count>40000)break;
            }
            int open=0;var first=Vector3.Zero;
            foreach(var cell in cells)
            {
                var p=new Vector3(cell.X*.1f,cell.Y*.2f,cell.Z*.1f);var key=new Vector2I(Mathf.RoundToInt(p.X/SolidCell),Mathf.RoundToInt(p.Z/SolidCell));
                if(!stands.TryGetValue(key,out var levels) || new Vector2(p.X-key.X*SolidCell,p.Z-key.Y*SolidCell).Length()>.19f || !levels.Any(y=>p.Y-y is >.38f and <1.45f))continue;
                if(open++==0)first=p;
            }
            if(open>=8 && open>cells.Count*.10f)found.Add(new(area,name,first,box.Size,open,cells.Count));
        }
        // Every find can still be walked up to.
        foreach(var find in world.FindChildren("*","",true,false).OfType<DiscoveryInterest>())
        {
            var at=find.GlobalPosition;float nearest=stands.Where(s=>Math.Abs(s.Key.X*SolidCell-at.X)<4 && Math.Abs(s.Key.Y*SolidCell-at.Z)<4 && s.Value.Count>0).Select(s=>new Vector2(s.Key.X*SolidCell-at.X,s.Key.Y*SolidCell-at.Z).Length()).DefaultIfEmpty(99).Min();
            GD.Print($"SOLID_FIND {area} {find.Definition.Id} {nearest:0.00} of {find.Definition.Radius:0.00}");
        }
        void Walk(Node node)
        {
            if(node is CharacterBody3D or Label3D or RigidBody3D || node is Node3D { Visible:false } || node.Name=="AcademyClass" || node is SubViewport || Soft.Any(node.Name.ToString().Contains))return;
            string Name(){string path=world.GetPathTo(node).ToString();return path.Contains('@') ? string.Join('/',path.Split('/').Select(s=>s.StartsWith('@') ? "*" : s))+"#"+node.GetIndex() : path;}
            if(node is MeshInstance3D { Mesh:not null and not QuadMesh } m && !m.IsInGroup("passable"))Sample(m,m.Mesh,m.GlobalTransform,Name());
            else if(node is MultiMeshInstance3D { Multimesh:{ Mesh:not null } many } mm && !mm.IsInGroup("passable"))
                for(int i=0;i<(many.VisibleInstanceCount<0 ? many.InstanceCount : many.VisibleInstanceCount) && i<1500;i++)Sample(mm,many.Mesh,mm.GlobalTransform*many.GetInstanceTransform(i),Name()+":"+i);
            foreach(var child in node.GetChildren())Walk(child);
        }
        Walk(world);return found;
    }

    private async void CheckSolids()
    {
        try
        {
            SetPhysicsProcess(false);Directory.CreateDirectory(Path.GetDirectoryName(savePath)!);var all=new List<SolidFinding>();
            string? only=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--solid-only="))?.Split('=')[1];
            foreach(var area in WorldCatalog.Default.Areas.Keys.Where(a=>only==null || a==only))
            {
                if(WorldCatalog.Default.IsExpedition(area))travel.ExpeditionArea=area;SwitchZone(WorldTravel.Zone(area));
                for(int i=0;i<4;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                var here=OpenThings(area);all.AddRange(here);GD.Print($"SOLID: {area}: {here.Count} open things");
                foreach(var f in here.OrderByDescending(f=>f.Open))GD.Print($"SOLID_OPEN {area} {f.Node} at {f.At:0.0} size {f.Size:0.00} open {f.Open}/{f.All}");
            }
            if(all.Count>0)throw new Exception($"{all.Count} things can be walked through, first {all[0].Node} in {all[0].Area}");
            GD.Print("SOLID_CHECK_OK");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("SOLID_CHECK_FAILED: "+e);GetTree().Quit(1);}
    }
}
