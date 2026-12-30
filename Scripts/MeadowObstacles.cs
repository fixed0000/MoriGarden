using System;
using System.Collections.Generic;
using Godot;

namespace Mori;

internal enum MeadowObstacleKind { BrokenBridge, SteppingStones, FallenTree, ClimbableRock }

// Scene data for future trials. The bridge and the stones are links of the route graph (ExpeditionCrossing); none of it enters discovery selection or a garden save.
internal sealed record MeadowObstacle(string Id,MeadowObstacleKind Kind,Vector3 Notice,Vector3 Inspect,
    Vector3[] Approaches,Vector3[] Takeoffs,Vector3[] Landings,Vector3 Size,float LargestGap,
    Vector3[] Bypass,Vector3[] Recovery,Vector3[] Stages,Vector3? FlightDirection=null);

internal sealed partial class MeadowObstacleSite : Node3D
{
    internal MeadowObstacle Data { get; init; }=null!;
}

internal static class MeadowObstacles
{
    private const float BridgeZ=12;
    private const float StonesZ=-1;
    // Existing TamagochiMotion ledge launch uses 6.9 m/s up, gravity 18, and at least 2 m/s forward.
    // A .9 m gap leaves room for a .2 m rise and the two feet clear of the lip.
    internal const float Gap=.9f;
    private static readonly Vector2[] Trunks={new(-59,34),new(-79,-16),new(82,33)};
    private static readonly Vector2[] Crags={new(-48,-48),new(-63,-49)};
    private static readonly Vector2[] DryCrossing={new(20,64),new(43,66),new(61,61)};

    internal static bool Reserved(Vector2 at,float extra=0)
    {
        if(at.X>32-extra && at.X<65+extra &&
            (Mathf.Abs(at.Y-BridgeZ)<2.6f+extra || Mathf.Abs(at.Y-StonesZ)<2+extra))return true;
        foreach(var p in Trunks)if(at.DistanceSquaredTo(p)<Mathf.Pow(4.4f+extra,2))return true;
        foreach(var p in Crags)if(at.DistanceSquaredTo(p)<Mathf.Pow(3.5f+extra,2))return true;
        return false;
    }

    internal static void Build(Node3D root,NatureModels models,Action<Shape3D,Transform3D> solid,Material bark,Material rock)
    {
        var board=new BoxMesh { Size=Vector3.One };
        var wood=GardenArt.Material(new("887052"));
        var paleWood=GardenArt.Material(new("a08761"));
        var cylinder=new CylinderMesh { TopRadius=.45f,BottomRadius=.5f,Height=1,RadialSegments=8 };
        var rockMesh=FlatStone();
        var rockPoints=rockMesh.CreateConvexShape().Points;
        var logMesh=new CylinderMesh { TopRadius=.42f,BottomRadius=.5f,Height=1,RadialSegments=10 };
        var roots=NatureModels.Rock(538);
        var water=WindfallMeadow.Water;
        Vector3 Ground(Vector2 p)=>new(p.X,water.Bed(p.X,p.Y),p.Y);
        Vector3[] OnGround(Vector2[] points)=>Array.ConvertAll(points,Ground);
        void Site(MeadowObstacle data)=>root.AddChild(new MeadowObstacleSite { Name=data.Kind.ToString(),Data=data });
        void Box(string key,Vector3 at,Vector3 size,Basis rotation,Material material,bool collision=true)
        {
            models.Instance(key,board,material,new(rotation*Basis.FromScale(size),at));
            if(collision)solid(new BoxShape3D { Size=size },new(rotation,at));
        }
        void RoundStone(string key,Vector3 top,float radius,float bottom)
        {
            float h=top.Y-bottom;
            var center=top-Vector3.Up*h*.5f;
            var scale=new Vector3(radius,h,radius);
            models.Instance(key,rockMesh,rock,new(Basis.FromScale(scale),center));
            solid(new ConvexPolygonShape3D { Points=Array.ConvertAll(rockPoints,p=>p*scale) },new(Basis.Identity,center));
        }
        (Vector3 West,Vector3 East) Shores(float z)
        {
            float west=33,east=64;
            while(west<64 && water.Depth(new(west+.25f,z))<=.025f)west+=.25f;
            while(east>33 && water.Depth(new(east-.25f,z))<=.025f)east-=.25f;
            return (Ground(new(west-1.2f,z)),Ground(new(east+1.2f,z)));
        }
        Vector3[] CrossBypass(Vector3 west,Vector3 east)=>OnGround(new[]{new Vector2(west.X-7,west.Z+4),
            new Vector2(26,36),DryCrossing[0],DryCrossing[1],DryCrossing[2],new Vector2(69,41),new Vector2(east.X+5,east.Z+3)});

        var (left,right)=Shores(BridgeZ);
        float width=3.1f,level=Mathf.Max(left.Y,right.Y)+.25f,mid=(left.X+right.X)*.5f;
        const float lipInset=.06f;
        float gapWest=mid-Gap/2+lipInset,gapEast=mid+Gap/2-lipInset;
        void Deck(float start,float end,bool west)
        {
            int count=Mathf.CeilToInt((end-start)/.38f);
            float span=(end-start)/count;
            for(int i=0;i<count;i++)
            {
                float x=start+(i+.5f)*span;
                Box(i%3==0 ? "BridgeFadedPlank" : "BridgePlank",new(x,level-.09f,BridgeZ),new(span-.014f,.18f,width),
                    Basis.Identity,i%3==0 ? paleWood : wood,collision:false);
            }
            solid(new BoxShape3D { Size=new(end-start,.18f,width) },
                new(Basis.Identity,new((start+end)*.5f,level-.09f,BridgeZ)));
            foreach(float side in new[]{-1f,1f})
            {
                Box("BridgeBeams",new((start+end)*.5f,level-.24f,BridgeZ+side*.91f),
                    new(end-start,.16f,.18f),Basis.Identity,bark);
                float z=BridgeZ+side*(width*.5f-.1f);
                for(int i=0;i<3;i++)
                {
                    float x=Mathf.Lerp(start+.18f,end-.18f,i*.5f);
                    Box("BridgePosts",new(x,level+.24f,z),new(.13f,.72f,.15f),Basis.Identity,bark);
                    if(i==1)
                    {
                        float baseY=water.Bed(x,z)-.15f;
                        Box("BridgePiers",new(x,(baseY+level)*.5f,z),new(.19f,level-baseY,.19f),Basis.Identity,bark);
                    }
                }
                float railLength=(end-start)*.80f;
                Box("BridgeRails",new((start+end)*.5f,level+.44f,z),new(railLength,.11f,.13f),Basis.Identity,wood);
            }
            float lip=west ? end : start;
            for(int i=0;i<3;i++)
            {
                float z=BridgeZ+(i-1)*1.1f;
                var tilt=Basis.FromEuler(new(.12f*(i-1),0,(west ? -.23f : .23f)));
                Box("BridgeSplinters",new(lip+(west ? -.12f : .12f),level+.02f,z),
                    new(.31f,.12f,.37f+i*.1f),tilt,paleWood,collision:false);
            }
        }
        void Ramp(Vector3 ground,float x)
        {
            var end=new Vector3(x,level,BridgeZ);
            var delta=end-ground;
            var rotation=Basis.FromEuler(new(0,0,Mathf.Atan2(delta.Y,delta.X)));
            // It begins under the ground: no edge stands up where the first step is made.
            var foot=ground-delta.Normalized()*.45f-Vector3.Up*.02f;delta=end-foot;rotation=Basis.FromEuler(new(0,0,Mathf.Atan2(delta.Y,delta.X)));
            Box("BridgeApproach",foot.Lerp(end,.5f)-rotation.Y*.12f*Mathf.Sign(rotation.Y.Y),new(delta.Length(),.24f,width),rotation,wood);
        }
        Deck(left.X+.8f,gapWest,true);
        Deck(gapEast,right.X-.8f,false);
        Ramp(left,left.X+.82f);
        Ramp(right,right.X-.82f);
        var lipA=new Vector3(gapWest-lipInset,level,BridgeZ);var lipB=new Vector3(gapEast+lipInset,level,BridgeZ);
        var (bridgeExitWest,bridgeExitEast)=Shores(BridgeZ-2.8f);
        Site(new("windfall/obstacle/broken-bridge",MeadowObstacleKind.BrokenBridge,left,left,
            new[]{left,right},new[]{lipA,lipB},new[]{lipB,lipA},new(right.X-left.X,level-water.LevelAt(new(mid,BridgeZ)),width),
            Gap,CrossBypass(left,right),new[]{bridgeExitWest,bridgeExitEast},new[]{lipA,lipB}));

        var (stoneWest,stoneEast)=Shores(StonesZ);
        var (stoneExitWest,stoneExitEast)=Shores(StonesZ-2.2f);
        const float radius=.68f;
        int stones=Mathf.Max(2,Mathf.CeilToInt((stoneEast.X-stoneWest.X)/1.64f)-1);
        var pads=new List<Vector3> { stoneWest };
        for(int i=1;i<=stones;i++)
        {
            float x=Mathf.Lerp(stoneWest.X,stoneEast.X,i/(float)(stones+1));
            float z=StonesZ+Mathf.Sin(i*1.45f)*.16f;
            float y=water.LevelAt(new(x,z))+.22f+.10f*(i%3);
            Vector3 top=new(x,y,z);
            RoundStone("MeadowSteppingStone",top,radius+.07f*(i%2),Mathf.Min(water.Bed(x,z)-.18f,y-.42f));
            pads.Add(top);
        }
        pads.Add(stoneEast);
        float widest=0;
        var launches=new Vector3[pads.Count-1];var arrivals=new Vector3[launches.Length];
        for(int i=0;i<launches.Length;i++)
        {
            var flat=pads[i+1]-pads[i];flat.Y=0;var along=flat.Normalized();
            launches[i]=pads[i]+along*(i==0 ? .56f : .49f);
            arrivals[i]=pads[i+1]-along*(i==launches.Length-1 ? .56f : .49f);
            widest=Mathf.Max(widest,ExpeditionCompanion.Flat(launches[i],arrivals[i]));
        }
        Site(new("windfall/obstacle/stepping-stones",MeadowObstacleKind.SteppingStones,stoneWest,stoneWest,
            new[]{stoneWest,stoneEast},launches,arrivals,new(stoneEast.X-stoneWest.X,.42f,radius*2),widest,
            CrossBypass(stoneWest,stoneEast),new[]{stoneExitWest,stoneExitEast},pads.ToArray()));

        for(int i=0;i<Trunks.Length;i++)
        {
            var p=Trunks[i];float length=4.4f+i*.55f,r=.41f;
            bool raised=i==1;
            float yaw=.35f+i*1.1f;
            var axis=new Vector3(Mathf.Cos(yaw),0,Mathf.Sin(yaw));
            var side=new Vector2(-axis.Z,axis.X);
            var along=new Vector2(axis.X,axis.Z);
            var ground=Ground(p);
            float yA=Ground(p-along*length*.5f).Y,yB=Ground(p+along*length*.5f).Y;
            if(!raised)axis=(axis*length+Vector3.Up*(yB-yA)).Normalized();
            var sideAxis=axis.Cross(Vector3.Up).Normalized();
            var turn=new Basis(sideAxis,axis,sideAxis.Cross(axis));
            var center=ground+Vector3.Up*(raised ? 2.30f : Mathf.Lerp(0,(yA+yB)*.5f-ground.Y,.7f)+r-.065f);
            models.Instance("MeadowFallenTree",logMesh,bark,new(turn*Basis.FromScale(new(2*r,length,2*r)),center));
            solid(new CylinderShape3D { Radius=r*.92f,Height=length },new(turn,center));
            foreach(int sign in new[]{-1,1})
            {
                var end=center+axis*(sign*length*.50f);
                models.Instance("MeadowFallenEnd",cylinder,paleWood,new(turn*Basis.FromScale(new(r*1.65f,.10f,r*1.65f)),end));
                if(raised)
                {
                    var post=p+new Vector2(axis.X,axis.Z)*(sign*length*.38f);
                    float bottom=Ground(post).Y;
                    RoundStone("MeadowLogSupport",new(post.X,center.Y-.32f,post.Y),.75f,bottom-.18f);
                }
            }
            var a=Ground(p+side*1.6f);var b=Ground(p-side*1.6f);
            var detour=p+new Vector2(axis.X,axis.Z)*(length*.5f+1.6f);
            Site(new($"windfall/obstacle/fallen-tree-{i+1}",MeadowObstacleKind.FallenTree,a,a,new[]{a,b},new[]{a,b},new[]{b,a},
                new(length,center.Y+r-ground.Y,2*r),0,OnGround(new[]{p+side*1.6f,detour+side*1.6f,detour-side*1.6f,p-side*1.6f}),
                new[]{a,b},new[]{center+Vector3.Up*r}));
        }
        for(int i=0;i<Crags.Length;i++)
        {
            var p=Crags[i];var floor=Ground(p);
            float rise=1.15f+i*.42f;
            var low=Ground(p+new Vector2(-1.65f,.30f))+Vector3.Up*rise;
            var high=floor+Vector3.Up*(rise+1.36f);
            RoundStone("MeadowClimbShelf",low,1.18f,water.Bed(low.X,low.Z)-.5f);
            RoundStone("MeadowClimbCrown",high,1.62f,floor.Y-.46f);
            models.Instance("MeadowCragFoot",roots,rock,new(Basis.FromScale(new(1.22f,.43f,.72f)),floor+new Vector3(.71f,-.06f,.93f)));Barrier.Box(models.Root,floor+new Vector3(.71f,0,.93f),new(1.9f,1.0f),0,1.2f);
            var start=Ground(p+new Vector2(-3.4f,.3f));var other=Ground(p+new Vector2(2.8f,-.15f));
            Site(new($"windfall/obstacle/crag-{i+1}",MeadowObstacleKind.ClimbableRock,start,start,new[]{start,other},
                new[]{start},new[]{high},new(4,high.Y-start.Y,3.4f),0,
                OnGround(new[]{p+new Vector2(-3.4f,.3f),p+new Vector2(-3,3.8f),p+new Vector2(2.8f,3.8f),p+new Vector2(2.8f,-.15f)}),
                new[]{start,other},new[]{low,high},Vector3.Forward));
        }
    }
    private static ArrayMesh FlatStone()
    {
        const int sides=8;
        var surface=new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        float[] widths={1,.86f,1.07f,.92f,1.12f,.94f,.83f,1.06f};
        Vector3 Edge(int ring,int corner)
        {
            float a=corner*Mathf.Tau/sides+.14f;
            float y=ring==0 ? -.5f : ring==1 ? -.12f+Mathf.Sin(corner*2.4f)*.10f : .5f;
            float radius=widths[corner%sides]*(ring==0 ? .89f : ring==1 ? 1 : .85f);
            return new(Mathf.Cos(a)*radius+(ring==1 ? .10f : 0),y,Mathf.Sin(a)*radius);
        }
        for(int i=0;i<sides;i++)
        {
            for(int ring=0;ring<2;ring++)
            {
                var a=Edge(ring,i);var b=Edge(ring,i+1);var c=Edge(ring+1,i);var d=Edge(ring+1,i+1);
                foreach(var point in new[]{a,b,c,b,d,c})surface.AddVertex(point);
            }
            surface.AddVertex(new(0,.5f,0));surface.AddVertex(Edge(2,i));surface.AddVertex(Edge(2,i+1));
        }
        surface.GenerateNormals();
        return surface.Commit();
    }
}
