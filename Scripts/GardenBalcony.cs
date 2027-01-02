using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The dressed stonework of the balcony over the waterfall: the stair on the old incline, the paved floor, cornice and
// balustrade. The ledges below stay bare rock to climb and jump on; only two short guards are new solid things.
internal static class GardenBalcony
{
    private static readonly Color Light=new(1.02f,.98f,.90f), Floor=new(.93f,.90f,.83f), Dark=new(.70f,.68f,.63f), Edge=new(.80f,.78f,.72f);

    internal sealed class Mason
    {
        private readonly SurfaceTool tool=new();
        internal Mason(){tool.Begin(Mesh.PrimitiveType.Triangles);tool.SetSmoothGroup(uint.MaxValue);}
        private void Face(Transform3D at,Color color,Vector3 middle,params Vector3[] p)
        {
            for(int i=1;i<p.Length-1;i++)
            {
                var (a,b,c)=(p[0],p[i],p[i+1]);
                if((c-a).Cross(b-a).Dot((a+b+c)/3-middle)<0)(b,c)=(c,b);
                foreach(var v in new[]{a,b,c}){tool.SetColor(color);tool.AddVertex(at*v);}
            }
        }
        // A block with chamfered edges, given by its centre.
        internal void Block(Transform3D at,Vector3 size,float bevel,Color color)
        {
            var h=size*.5f;var k=h-Vector3.One*Mathf.Min(bevel,Mathf.Min(h.X,Mathf.Min(h.Y,h.Z))*.8f);
            Vector3 Point(int axis,int x,int y,int z)=>new(x*(axis==0 ? h.X : k.X),y*(axis==1 ? h.Y : k.Y),z*(axis==2 ? h.Z : k.Z));
            Vector3 On(int axis,int s,int u,int v)=>axis switch{0=>Point(0,s,u,v),1=>Point(1,u,s,v),_=>Point(2,u,v,s)};
            for(int axis=0;axis<3;axis++)foreach(int s in new[]{-1,1})Face(at,color,default,On(axis,s,-1,-1),On(axis,s,1,-1),On(axis,s,1,1),On(axis,s,-1,1));
            foreach(int s in new[]{-1,1})foreach(int t in new[]{-1,1})
            {
                Face(at,color,default,Point(1,-1,s,t),Point(1,1,s,t),Point(2,1,s,t),Point(2,-1,s,t));
                Face(at,color,default,Point(0,s,-1,t),Point(0,s,1,t),Point(2,s,1,t),Point(2,s,-1,t));
                Face(at,color,default,Point(0,s,t,-1),Point(0,s,t,1),Point(1,s,t,1),Point(1,s,t,-1));
                foreach(int u in new[]{-1,1})Face(at,color,default,Point(0,s,t,u),Point(1,s,t,u),Point(2,s,t,u));
            }
        }
        internal void Block(Vector3 centre,Vector3 size,float bevel,Color color)=>Block(new Transform3D(Basis.Identity,centre),size,bevel,color);
        // Top centre instead of the middle, the way the old slabs are given.
        internal void Slab(Vector3 top,Vector3 size,float bevel,Color color)=>Block(top-Vector3.Up*size.Y*.5f,size,bevel,color);
        internal void Turned(Vector3 foot,(float Y,float R)[] line,Color color,int sides=12)
        {
            tool.SetSmoothGroup(1);
            for(int i=0;i<line.Length-1;i++)for(int k=0;k<sides;k++)
            {
                Vector3 P(int j,int s){float a=s*Mathf.Tau/sides;return new(Mathf.Cos(a)*line[j].R,line[j].Y,Mathf.Sin(a)*line[j].R);}
                Face(new(Basis.Identity,foot),color,new(0,(line[i].Y+line[i+1].Y)*.5f,0),P(i,k),P(i,k+1),P(i+1,k+1),P(i+1,k));
            }
            tool.SetSmoothGroup(uint.MaxValue);
        }
        internal MeshInstance3D Place(Node3D root,string name){tool.GenerateNormals();var node=GardenArt.Surface(root,tool.Commit(),Vector3.Zero,Vector3.One,GardenPlace.Masonry);node.Name=name;return node;}
    }

    // The visible ledge: the same outline as its collider with a worn, rounded lip.
    internal static Mesh LedgeMesh(Vector3 size)
    {
        var h=size*.5f;var top=new Vector2[]{new(-h.X,-h.Z),new(h.X,-h.Z),new(h.X,h.Z-.26f),new(h.X-.46f,h.Z),new(-h.X+.34f,h.Z-.06f),new(-h.X,h.Z-.42f)};
        var tool=new SurfaceTool();tool.Begin(Mesh.PrimitiveType.Triangles);
        (float In,float Y)[] rings={(.17f,h.Y),(.05f,h.Y-.035f),(0,h.Y-.12f),(.03f,h.Y-.24f),(.05f,-h.Y)};
        Vector3 P(int ring,int i){var p=top[(i+6)%6];var (inset,y)=rings[ring];return new(p.X-Mathf.Sign(p.X)*inset,y,p.Y-Mathf.Sign(p.Y)*inset);}
        void Tri(Vector3 a,Vector3 b,Vector3 c){tool.AddVertex(a);tool.AddVertex(b);tool.AddVertex(c);}
        for(int i=0;i<6;i++)
        {
            tool.SetSmoothGroup(uint.MaxValue);Tri(Vector3.Up*h.Y,P(0,i),P(0,i+1));
            for(int r=0;r<rings.Length-1;r++){Tri(P(r,i),P(r+1,i),P(r,i+1));Tri(P(r,i+1),P(r+1,i),P(r+1,i+1));}
        }
        tool.GenerateNormals();return tool.Commit();
    }

    private static Color Shade(Color color,int i)=>(color*(.94f+.035f*(i*7%5))) with { A=1 };

    internal static void Build(Node3D root)
    {
        var stone=new Mason();
        // The stair to the balcony, cut into the rock over the old incline.
        var start=GardenArt.BalconyRampStart+Vector3.Forward*GardenArt.BalconyRampSouthShift;var axis=GardenArt.BalconyRampEnd-GardenArt.BalconyRampStart;
        float length=Mathf.Abs(axis.X),climb=axis.Y,wide=GardenArt.BalconyRampWidth;
        Steps(stone,start,Vector3.Left,wide-.30f,length,climb,13,.03f);
        var slope=new Basis(Vector3.Back,-Mathf.Atan2(climb,length));
        foreach(float z in new[]{-1f,1f})stone.Block(new Transform3D(slope,start+axis*.5f+new Vector3(0,-.02f,z*(wide*.5f-.10f))),new(new Vector2(length,climb).Length()+.10f,.34f,.20f),.05f,Edge);
        Floors(stone);Balustrade(root,stone);
        stone.Place(root,"BalconyStonework");
        // Small ferns in the corners nobody walks through.
        var ferns=new System.Collections.Generic.List<(Transform3D,Color)>();
        foreach(var (at,scale,turn) in new (Vector3,float,float)[]{(new Vector3(-3.10f,.78f,-10.72f),.46f,.4f),(new(-3.18f,1.58f,-13.45f),.52f,1.9f),(new(-6.25f,3.18f,-16.05f),.50f,2.6f),(new(-2.72f,3.18f,-18.45f),.55f,.9f),
            (new(-5.52f,3.98f,-19.62f),.44f,3.7f),(new(-9.72f,5.44f,-21.30f),.55f,5.1f),(new(-13.36f,7.47f,-20.88f),.55f,1.2f)})
        {
            ferns.Add((new(new Basis(Vector3.Up,turn).Scaled(Vector3.One*scale*1.25f),at),new(.75f,.75f,.75f,turn%1)));
        }
        GardenPlace.Place.Sow(root,"fern",ferns);
    }

    private static void Steps(Mason stone,Vector3 foot,Vector3 dir,float width,float run,float rise,int steps,float lip,float deep=9)
    {
        float tread=run/steps;bool alongX=Mathf.Abs(dir.X)>.5f;
        for(int i=0;i<=steps;i++)
        {
            float half=i==steps ? .5f : 1;float top=i==steps ? rise-.004f : rise*(i+.5f)/steps;float height=Mathf.Min(top+.12f,deep),span=tread*half+lip;
            var centre=foot+dir*(tread*i-lip+span*.5f)+Vector3.Up*(top-height*.5f);float w=width-.02f*(i%2);
            stone.Block(centre,alongX ? new(span,height,w) : new(w,height,span),.028f,Shade(Light,i));
        }
    }

    private static void Floors(Mason stone)
    {
        var top=GardenArt.Balcony;var land=GardenArt.BalconyLanding;
        stone.Slab(top+Vector3.Down*.014f,new(4.58f,.35f,2.84f),.03f,Dark);
        stone.Slab(land+Vector3.Down*.014f,GardenArt.BalconyLandingSize,.03f,Dark);
        const float x0=-14.01f,z0=-21.23f,w=4.58f/8,d=4.91f/9;
        for(int i=0;i<8;i++)for(int j=0;j<9;j++)
        {
            float x=x0+w*(i+.5f),z=z0+d*(j+.5f);if(j<4 && i>=4)continue;
            // Every second course is shifted by half a stone.
            stone.Slab(new(x,top.Y,z),new(w-.022f,.10f,d-.022f),.012f,Shade(Floor,i*3+j*2));
        }
        // Cornice and brackets carry the edge over the fall.
        stone.Slab(new(top.X,7.44f,-16.25f),new(4.86f,.13f,.26f),.04f,Light);
        stone.Slab(new(top.X,7.32f,-16.29f),new(4.72f,.13f,.18f),.04f,Edge);
        for(int i=0;i<6;i++)
        {
            float x=Mathf.Lerp(-13.78f,-9.66f,i/5f);
            stone.Slab(new(x,7.20f,-16.24f),new(.26f,.17f,.30f),.04f,Light);stone.Slab(new(x,7.04f,-16.30f),new(.22f,.17f,.20f),.04f,Shade(Light,1));
        }
        // West edge, over the gate.
        stone.Slab(new(-14.06f,7.44f,-18.70f),new(.24f,.13f,4.70f),.04f,Light);
        for(int i=0;i<4;i++)stone.Slab(new(-14.06f,7.32f,-16.75f-i*1.15f),new(.26f,.26f,.24f),.05f,Light);
    }

    private static void Balustrade(Node3D root,Mason stone)
    {
        float floor=GardenArt.Balcony.Y,top=GardenArt.BalconyRail.Y;
        const float south=-16.64f,west=-13.76f,east=-9.60f,north=-18.62f;
        void Post(float x,float z,bool ball)
        {
            stone.Slab(new(x,floor+.10f,z),new(.42f,.12f,.42f),.03f,Edge);stone.Slab(new(x,top+.05f,z),new(.32f,.58f,.32f),.035f,Light);
            stone.Slab(new(x,top+.12f,z),new(.44f,.09f,.44f),.03f,Shade(Light,2));
            if(ball)stone.Turned(new(x,top+.12f,z),new[]{(0f,.10f),(.03f,.07f),(.06f,.11f),(.12f,.145f),(.19f,.145f),(.25f,.105f),(.29f,.045f),(.30f,.002f)},Light);
        }
        void Rail(Vector3 a,Vector3 b,float deep)
        {
            var way=b-a;bool alongX=Mathf.Abs(way.X)>Mathf.Abs(way.Z);float length=way.Length();var middle=(a+b)*.5f;Vector3 Size(float y,float z)=>alongX ? new(length,y,z) : new(z,y,length);
            stone.Slab(middle with { Y=top },Size(.10f,deep),.035f,Light);stone.Slab(middle with { Y=top-.095f },Size(.05f,deep-.12f),.012f,Edge);
            stone.Slab(middle with { Y=floor+.08f },Size(.10f,.24f),.02f,Edge);
            int n=Mathf.Max(1,Mathf.RoundToInt(length/.30f));
            for(int i=0;i<n;i++)stone.Turned((a+way*((i+.5f)/n)) with { Y=floor+.07f },new[]{(0f,.062f),(.03f,.062f),(.055f,.038f),(.12f,.070f),(.19f,.074f),(.27f,.040f),(.32f,.034f),(.335f,.056f),(.37f,.056f)},Shade(Light,i),10);
        }
        Rail(new(west,0,south),new(east,0,south),.46f);Rail(new(west,0,south),new(west,0,-20.62f),.36f);
        Rail(new(east,0,south),new(east,0,north),.32f);Rail(new(east,0,north),new(-10.95f,0,north),.30f);
        Post(west,south,true);Post(east,south,true);Post(west,-20.62f,true);Post(east,north,true);Post(-10.95f,north,true);
        // The two new guards are as solid as the old ones.
        void Guard(Vector3 centre,Vector3 size)
        {
            var body=new StaticBody3D { Name="BalconyGuard",Position=centre with { Y=floor+.275f } };body.SetMeta("stone",true);body.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=size with { Y=.55f } } });root.AddChild(body);
        }
        Guard(new(east,0,(south+north)*.5f),new(.30f,0,south-north));Guard(new((east-10.95f)*.5f,0,north),new(-10.95f-east<0 ? east+10.95f : 0,0,.28f));
    }
}
