using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// What the racers touch on a Jewel course, moved by what the race says and by nothing else.
internal sealed partial class JewelArt
{
    private readonly Dictionary<int,Node3D[]> blocks=new(),tiles=new(),bells=new(),gifts=new();
    private readonly Dictionary<int,float[]> swing=new();
    private readonly List<StandardMaterial3D> lamps=new();
    private static float LaneOf(int k)=>(k-3.5f)*RaceCourse.LaneSpacing;
    // Local place of a task: x to the side, z along the way.
    private Node3D Frame(RaceTask task,Node3D parent)
    {
        var at=V(course.Position(task.At,0,null));var way=V(course.Position(Mathf.Min(course.Length,task.At+Mathf.Max(1,task.Span)),0,null))-at;
        // On a slope the things of the task lie on the road, not level above it.
        float slope=Mathf.Atan2(way.Y,new Vector2(way.X,way.Z).Length());
        var node=new Node3D{Position=at,Rotation=new(-slope,Yaw(course.Tangent(task.At+.1f)),0)};parent.AddChild(node);return node;
    }
    private static MeshInstance3D Part(Node3D root,Mesh mesh,Vector3 at,Material skin,Vector3 turn=default,Vector3? size=null)
    {var n=new MeshInstance3D{Mesh=mesh,Position=at,Rotation=turn,Scale=size ?? Vector3.One,MaterialOverride=skin};root.AddChild(n);return n;}
    private static StandardMaterial3D Glow(string color,float energy=1.1f)=>new(){AlbedoColor=new(color),EmissionEnabled=true,Emission=new(color),EmissionEnergyMultiplier=energy,Roughness=.4f};
    private static readonly string[] GiftNames={"pear","shell","star"},BellColors={"d8564f","e2b23c","4fa05e","4b7fc4"};

    private void Tasks()
    {
        for(int i=0;i<course.Tasks.Count;i++)
        {
            var task=course.Tasks[i];
            switch(task.Kind){case RaceTaskKind.Hop:Log(task);break;case RaceTaskKind.Push:Blocks(i,task);break;case RaceTaskKind.Fork:Fork(task);break;case RaceTaskKind.Pick:Altars(i,task);break;case RaceTaskKind.Echo:Bells(i,task);break;default:Floor(i,task);break;}
        }
    }
    private void Log(RaceTask task)
    {
        var f=Frame(task,still);var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);float bend=R(-.05f,.05f);
        for(int k=0;k<14;k++){Vector3 P(int j){float t=j/14f*2-1;return new(t*3.3f,.13f+bend*(1-t*t),.55f+.05f*Mathf.Sin(t*3+bend*40));}float W(int j)=>.165f-.02f*(j/14f)+.008f*Mathf.Sin(j*2.1f);NatureModels.Tube(s,P(k),P(k+1),W(k),W(k+1),14);}
        s.GenerateNormals();Part(f,s.Commit(),Vector3.Zero,GardenSurfaceMaterials.Bark);
        foreach(int side in new[]{-1,1})Part(f,new CylinderMesh{TopRadius=.16f,BottomRadius=.16f,Height=.02f},new(side*3.31f,.13f,.55f+.05f*Mathf.Sin(side*3)),GardenArt.Material(new("c9a878")),new(0,0,Mathf.Pi/2));
        for(int k=0;k<5;k++){float x=R(-3,3);Part(f,new SphereMesh{Radius=.5f,Height=1,RadialSegments=12,Rings=6},new(x,.27f,.55f+.05f*Mathf.Sin(x)),GardenArt.Material(new(k%2==0 ? "6f8f3f" : "88a24b")),default,new(R(.16f,.34f),.05f,.13f));}
        Part(f,new CylinderMesh{TopRadius=.035f,BottomRadius=.055f,Height=.5f,RadialSegments=8},new(-2.6f,.42f,.52f),GardenSurfaceMaterials.Bark,new(.2f,0,-.4f));
    }
    private void Blocks(int index,RaceTask task)
    {
        var f=Frame(task,root);var row=blocks[index]=new Node3D[8];var stone=course.Key=="garnet" ? MarbleIsle.Marble("c08a6c",.3f,.75f) : MarbleIsle.Marble("aab2c0",.3f,.7f);var mark=GardenArt.Material(new("7c3b30"));
        // The groove the blocks fall into.
        Part(f,new BoxMesh{Size=new(4.7f,.02f,.62f)},new(0,.012f,3.02f),GardenArt.Material(new("5a4a42")));
        for(int k=0;k<8;k++)
        {
            var block=new Node3D{Position=new(LaneOf(k),0,.45f)};f.AddChild(block);row[k]=block;
            Part(block,new BoxMesh{Size=new(.49f,.46f,.46f)},new(0,.24f,0),stone);Part(block,new BoxMesh{Size=new(.52f,.06f,.49f)},new(0,.46f,0),stone);Part(block,new BoxMesh{Size=new(.52f,.05f,.49f)},new(0,.03f,0),stone);
            Part(block,new TorusMesh{InnerRadius=.085f,OuterRadius=.115f,Rings=20,RingSegments=8},new(0,.25f,-.232f),mark,new(Mathf.Pi/2,0,0));
        }
    }
    private void Fork(RaceTask task)
    {
        var f=Frame(task,still);const float tall=.86f;int right=task.Answer[0];
        Part(f,new BoxMesh{Size=new(.34f,tall,3.7f)},new(0,tall*.5f,3.15f),Trim);
        foreach(int side in new[]{-1,1})
        {
            Part(f,new BoxMesh{Size=new(.26f,tall,3.9f)},new(side*2.62f,tall*.5f,3.15f),Trim);
            foreach(float z in new[]{1.25f,5.05f})Part(f,MarbleIsle.Lathe(new[]{(0f,0f),(.21f,0),(.21f,.08f),(.16f,.12f),(.14f,.95f),(.20f,1.02f),(.20f,1.10f),(0,1.10f)},20),new(side*2.62f,0,z),Trim);
            // Over one passage the sun, over the other the moon; the tablet in the middle tells which to follow.
            Part(f,new BoxMesh{Size=new(2.5f,.16f,.24f)},new(side*1.42f,1.12f,1.25f),Trim);Emblem(f,new(side*1.42f,1.42f,1.22f),side<0,.19f);
        }
        Part(f,MarbleIsle.Lathe(new[]{(0f,0f),(.24f,0),(.24f,.08f),(.17f,.12f),(.15f,.95f),(.22f,1.02f),(.22f,1.10f),(0,1.10f)},20),new(0,0,1.25f),Trim);
        Part(f,new BoxMesh{Size=new(.62f,.62f,.08f)},new(0,1.48f,1.25f),Trim,new(-.12f,0,0));Emblem(f,new(0,1.48f,1.19f),right<0,.21f);
        Part(f,new BoxMesh{Size=new(2.5f,tall,.24f)},new(-right*1.42f,tall*.5f,4.95f),Trim);
        for(int k=0;k<3;k++)Part(f,NatureModels.Rock(40+k),new(-right*(.75f+k*.65f),.10f,4.70f),Trim,new(0,k,0),Vector3.One*.17f);
    }
    // A sun with rays or a crescent, in gold.
    private void Emblem(Node3D f,Vector3 at,bool sun,float size)
    {
        var gold=Gold;
        if(sun)
        {
            Part(f,new SphereMesh{Radius=.5f,Height=1,RadialSegments=20,Rings=10},at,gold,default,new(size*1.1f,size*1.1f,size*.35f));
            for(int k=0;k<8;k++){float a=k*Mathf.Tau/8;Part(f,new SphereMesh{Radius=.5f,Height=1,RadialSegments=8,Rings=5},at+new Vector3(Mathf.Sin(a),Mathf.Cos(a),0)*size*.86f,gold,new(0,0,-a),new(size*.2f,size*.42f,size*.2f));}
        }
        else for(int k=0;k<11;k++){float t=k/10f,a=Mathf.Lerp(-2.2f,2.2f,t);Part(f,new SphereMesh{Radius=.5f,Height=1,RadialSegments=10,Rings=6},at+new Vector3(-Mathf.Cos(a),Mathf.Sin(a),0)*size*.62f,gold,default,Vector3.One*size*(.16f+.42f*Mathf.Sin(t*Mathf.Pi)));}
    }
    private StandardMaterial3D? gilt;
    private StandardMaterial3D Gold=>gilt ??= new(){AlbedoColor=new("e3b653"),Metallic=.55f,Roughness=.32f};
    private Node3D Gift(int kind,float size)
    {
        var g=new Node3D{Scale=Vector3.One*size};
        if(kind==0)
        {
            Part(g,MarbleIsle.Lathe(new[]{(0f,-.42f),(.22f,-.40f),(.36f,-.24f),(.37f,-.06f),(.27f,.14f),(.17f,.30f),(.11f,.40f),(0,.43f)},24),Vector3.Zero,GardenArt.Material(new("a9c34a")));
            Part(g,new CylinderMesh{TopRadius=.025f,BottomRadius=.03f,Height=.2f},new(.02f,.50f,0),GardenArt.Material(new("6b4a2c")),new(0,0,-.25f));Part(g,new SphereMesh{Radius=.5f,Height=1},new(.16f,.52f,0),GardenArt.Material(new("5d9443")),new(0,0,.5f),new(.26f,.05f,.13f));
        }
        else if(kind==1){for(int k=0;k<7;k++){float a=(k-3)*.36f;Part(g,new SphereMesh{Radius=.5f,Height=1,RadialSegments=12,Rings=8},new(Mathf.Sin(a)*.21f,Mathf.Cos(a)*.24f-.05f,0),GardenArt.Material(new(k%2==0 ? "f0b9a4" : "fbe3d2")),new(0,0,-a),new(.17f,.62f,.22f));}Part(g,new SphereMesh{Radius=.5f,Height=1},new(0,-.33f,0),GardenArt.Material(new("e79f8b")),default,new(.3f,.16f,.2f));}
        else
        {
            var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);Vector3 P(int k){float a=k*Mathf.Pi/5,r=k%2==0 ? .48f : .22f;return new(Mathf.Sin(a)*r,Mathf.Cos(a)*r,0);}
            for(int k=0;k<10;k++)foreach(int side in new[]{-1,1}){var top=new Vector3(0,0,side*.16f);if(side>0){s.AddVertex(P(k+1));s.AddVertex(P(k));s.AddVertex(top);}else{s.AddVertex(P(k));s.AddVertex(P(k+1));s.AddVertex(top);}}
            s.GenerateNormals();var gold=GardenArt.Material(new("f3cf55"));gold.CullMode=BaseMaterial3D.CullModeEnum.Disabled;Part(g,s.Commit(),Vector3.Zero,gold);
        }
        return g;
    }
    private void Altars(int index,RaceTask task)
    {
        var f=Frame(task,root);var row=gifts[index]=new Node3D[3];
        for(int k=0;k<3;k++)
        {
            var at=new Vector3((k-1)*1.65f,0,1.28f);Part(f,MarbleIsle.Lathe(new[]{(0f,0f),(.33f,0),(.33f,.06f),(.25f,.10f),(.22f,.24f),(.30f,.30f),(.30f,.35f),(0,.35f)},28),at,Trim);
            var gift=Gift(k,.30f);gift.Position=at+Vector3.Up*.50f;f.AddChild(gift);row[k]=gift;
        }
        // The picture that says which gift is meant: a tablet on each side, where every lane can see it.
        foreach(int side in new[]{-1,1})
        {
            Part(f,new BoxMesh{Size=new(1.0f,1.25f,.14f)},new(side*2.95f,.75f,2.0f),Trim,new(0,-side*.32f,0));
            var shown=Gift(task.Answer[0],.68f);shown.Position=new(side*2.93f,.80f,1.90f);shown.Rotation=new(0,-side*.32f,0);f.AddChild(shown);
        }
    }
    private void Bells(int index,RaceTask task)
    {
        var f=Frame(task,root);var row=bells[index]=new Node3D[4];swing[index]=new float[4];var bronze=new StandardMaterial3D{AlbedoColor=new("a8793a"),Metallic=.5f,Roughness=.38f};var wood=course.Key=="onyx" ? Trim : BambooShrine.Timber();
        foreach(int side in new[]{-1,1})Part(f,new CylinderMesh{TopRadius=.075f,BottomRadius=.095f,Height=1.34f},new(side*2.55f,.67f,1.2f),wood);
        Part(f,new BoxMesh{Size=new(5.7f,.13f,.17f)},new(0,1.36f,1.2f),wood);Part(f,new BoxMesh{Size=new(6.0f,.05f,.27f)},new(0,1.45f,1.2f),wood);
        for(int k=0;k<4;k++)
        {
            var bell=new Node3D{Position=new((k-1.5f)*1.2f,1.29f,1.2f)};f.AddChild(bell);row[k]=bell;
            Part(bell,new CylinderMesh{TopRadius=.012f,BottomRadius=.012f,Height=.34f},new(0,-.17f,0),GardenArt.Material(new(BellColors[k])));
            Part(bell,MarbleIsle.Lathe(new[]{(0f,0f),(.05f,-.01f),(.09f,-.05f),(.115f,-.14f),(.13f,-.24f),(.175f,-.33f),(.165f,-.345f),(.10f,-.30f),(0,-.28f)},26),new(0,-.32f,0),bronze);
            Part(bell,new TorusMesh{InnerRadius=.112f,OuterRadius=.140f,Rings=26,RingSegments=8},new(0,-.49f,0),GardenArt.Material(new(BellColors[k])));Part(bell,new SphereMesh{Radius=.035f,Height=.07f},new(0,-.66f,0),bronze);
        }
        // The order, painted on the board above: four dots from left to right.
        Part(f,new BoxMesh{Size=new(1.7f,.42f,.07f)},new(0,1.76f,1.2f),wood);
        for(int k=0;k<4;k++)Part(f,new SphereMesh{Radius=.5f,Height=1},new(-(k-1.5f)*-.38f,1.76f,1.15f),Glow(BellColors[task.Answer[k]],.5f),default,new(.21f,.21f,.05f));
    }
    private void Floor(int index,RaceTask task)
    {
        var f=Frame(task,root);var row=tiles[index]=new Node3D[8];var skin=course.Key=="onyx" ? MarbleIsle.Marble("6a6072",.5f,.35f) : MarbleIsle.Marble("9aa0ae",.4f,.4f);
        for(int k=0;k<8;k++)
        {
            var tile=new Node3D{Position=new(LaneOf(k),0,.80f)};f.AddChild(tile);row[k]=tile;
            Part(tile,new BoxMesh{Size=new(.545f,.05f,.665f)},new(0,-.025f,-.34f),skin);Part(tile,new TorusMesh{InnerRadius=.12f,OuterRadius=.145f,Rings=20,RingSegments=6},new(0,.001f,-.34f),Gold,default,new(1,.10f,1));
        }
        for(int k=0;k<9;k++)Part(f,new BoxMesh{Size=new(.03f,.62f,.68f)},new((k-4)*RaceCourse.LaneSpacing,-.36f,.46f),Trim);
    }

    // For the check: how far the way of the blocks is from the road, at its beginning, middle and end.
    internal float BlockGap()
    {
        float worst=0;foreach(var (index,row) in blocks){var f=(Node3D)row[0].GetParent();foreach(float z in new[]{.45f,1.7f,2.9f}){var p=f.Transform*new Vector3(0,0,z);worst=Mathf.Max(worst,Mathf.Abs(p.Y-course.Position(course.Tasks[index].At+z,0,null).Y));}}
        return worst;
    }
    // ---- Every frame. ----
    private float clock;
    internal void Update(TamagochiRace race,float dt)
    {
        clock+=dt;
        foreach(var lamp in lamps)lamp.EmissionEnergyMultiplier=1.5f+.35f*Mathf.Sin(clock*9)+.25f*Mathf.Sin(clock*23.7f);
        for(int k=0;k<race.Entrants.Count;k++)
        {
            var racer=race.Entrants[k];var states=racer.Traversal.Tasks;if(states.Length==0)continue;
            foreach(var (index,row) in blocks)
            {
                float moved=states[index].Moved;var at=row[k].Position;at.Z=.45f+2.45f*moved;if(moved>=1)at.Y=Mathf.MoveToward(at.Y,-.49f,dt*1.9f);row[k].Position=at;
            }
            foreach(var (index,row) in tiles)
            {
                float age=states[index].PitAge;float open=age<0 ? 0 : age<.18f ? age/.18f : age<4.5f ? 1 : Mathf.Max(0,1-(age-4.5f)/.6f);row[k].Rotation=new(-1.5f*open,0,0);
            }
            int task=racer.Traversal.TaskIndex,stone=racer.Traversal.Stone;
            if(task>=0 && stone>=0 && racer.Traversal.Phase==RaceObstaclePhase.Touch && swing.TryGetValue(task,out var push))push[stone]=1;
        }
        foreach(var (index,row) in bells)for(int b=0;b<4;b++){swing[index][b]=Mathf.Max(0,swing[index][b]-dt*.7f);row[b].Rotation=new(Mathf.Sin(clock*11+b)*.42f*swing[index][b],0,0);}
        foreach(var row in gifts.Values)for(int g=0;g<3;g++)row[g].Rotation=new(0,Mathf.Sin(clock*.8f+g)*.5f,0);
    }
}
