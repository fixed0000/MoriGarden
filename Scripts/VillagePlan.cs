using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// Where everything stands in the village. First there were the ruins; the Pets moved into their low corners because
// of the fruit, the spring and the dry places; the people came much later and mended a few of the big buildings.
// The same numbers serve the builder (VillageArt), the walkers (GroundMap) and the checks.
internal static class VillagePlan
{
    internal static bool Here { get; set; }
    internal const float Radius=32,Plinth=.32f;
    internal static readonly Vector3 Gate=new(0,0,34),Arrival=new(0,0,28.5f),Keeper=new(13.2f,0,-3.0f);
    internal static readonly Vector2 Pool=new(16.5f,8);internal const float PoolRadius=3.7f;
    internal static readonly Vector3 Spout=new(20.6f,0,8);
    // Buildings: the middle of the room and the turn of its front.
    internal static readonly Transform3D Hall=new(Basis.Identity,new(1,Plinth,-18.5f));
    internal static readonly Vector3 Tower=new(-17.5f,0,-6);internal const float TowerDoor=1.241f,TowerWall=4.05f;
    internal static readonly Transform3D Half=new(new Basis(Vector3.Up,-1.107f),new(17,0,-8.5f));
    internal static readonly Transform3D OldWall=new(new Basis(Vector3.Up,2.046f),new(-17.5f,0,9));
    internal static readonly Transform3D Ruin=new(new Basis(Vector3.Up,.55f),new(-13,0,-20.5f));
    internal static readonly Transform3D Slab=new(new Basis(Vector3.Up,.9f),new(-7.6f,0,14.6f));
    internal static readonly Vector3 GreatTree=new(-25.2f,0,19.4f);
    internal static readonly Transform3D Workshop=new(new Basis(Vector3.Up,-.35f),new(19.4f,0,-20.6f));
    // The people's own house: the round hall is its middle, the door looks at the square.
    internal static readonly Transform3D Centre=new(new Basis(Vector3.Up,-2.837f),new(11,0,22.5f));
    internal const float Aqueduct=27;
    internal static readonly (float X,float Wide,float High)[] Niches={(-4.5f,1.25f,.95f),(-1.5f,1.1f,.85f),(1.5f,1.5f,1.05f),(4.5f,1.15f,.9f)};
    internal static readonly (float X,float Wide)[] HallNiches={(-5.0f,1.25f),(-3.2f,1.1f),(-1.0f,1.35f),(1.2f,1.15f),(3.2f,1.3f),(5.1f,1.1f)};
    internal static readonly (Vector2 At,float Dwarf)[] Orchard={(new(-9.2f,20.4f),0.64f),(new(-13.4f,20.8f),0.58f),(new(-17.2f,22.6f),0.67f),(new(-5.4f,24.2f),0.56f),(new(-10.4f,25.0f),0.69f),
        (new(-15,26.8f),0.59f),(new(-6.8f,28.6f),0.62f),(new(-20.4f,26.0f),0.55f),(new(-10.4f,13.0f),0.51f)};
    // Ground kept free for what the people may build one day.
    internal static readonly (Vector2 At,Vector2 Size,float Yaw)[] Plots={(new(-27.2f,-9),new(7.5f,9),.25f)};

    internal static Vector3 In(Transform3D house,float x,float z)=>house*new Vector3(x,0,z);
    internal static Vector3 Round(float turn,float far)=>Tower+new Vector3(MathF.Sin(TowerDoor+turn),0,MathF.Cos(TowerDoor+turn))*far;

    // ---- The ground ----
    internal static float Relief(float x,float z)
    {
        float far=new Vector2(x,z).Length(),south=Mathf.SmoothStep(4.5f,19,Mathf.Abs(x));if(z<0)south=1;else south=Mathf.Lerp(south,1,1-Mathf.SmoothStep(18,27,z));
        float rim=Mathf.SmoothStep(32.5f,52,far)*south,roll=.5f+.5f*Mathf.Sin(x*.11f+1.3f)*Mathf.Cos(z*.09f+.4f);
        float land=rim*(4.5f+5.5f*roll)+Mathf.SmoothStep(48,90,far)*(6+8*roll)*Mathf.Max(south,.35f);
        float pool=new Vector2(x,z).DistanceTo(Pool)+.35f*Mathf.Sin(Mathf.Atan2(z-Pool.Y,x-Pool.X)*3+.6f);
        return land-.42f*(1-Mathf.SmoothStep(PoolRadius-2.2f,PoolRadius+.35f,pool));
    }
    internal static readonly NaturalWaterBody Water=new("VillageSpring",new(Pool.X-7,Pool.Y-7,14,14),-.10f,Relief,Area:p=>p.DistanceTo(Pool)<PoolRadius+1.4f);
    // The floor under a point: the hall stands on its old plinth, two ramps lead up to it.
    internal static float Floor(float x,float z,float y=0)
    {
        if(x>0 && z>14){var l=Centre.AffineInverse()*new Vector3(x,0,z);if(l.X is >-11.4f and <5 && MathF.Abs(l.Z)<5)return VillageCentre.Floor(l,y);}
        float hx=x-Hall.Origin.X,hz=z-Hall.Origin.Z;
        if(MathF.Abs(hx)<7.7f && hz is <6.1f and >-5.4f)return Plinth;
        foreach(var r in Ramps)if(MathF.Abs(x-r.X)<r.Wide*.5f && z>=RampTop && z<r.Foot)return Plinth*(r.Foot-z)/(r.Foot-RampTop);
        return Water.Bed(x,z);
    }
    internal const float RampTop=-12.4f;
    internal static readonly (float X,float Wide,float Foot)[] Ramps={(-1.6f,2.5f,-9.5f),(5.2f,1.5f,-9.9f)};
    internal static Vector3 On(float x,float z,float y=0)=>new(x,Floor(x,z,y),z);
    internal static Vector3 Keep(Vector3 at)
    {
        if(at.Z>0 && MathF.Abs(at.X)<3.4f)return On(at.X,MathF.Min(at.Z,35.5f),at.Y);
        var flat=new Vector2(at.X,at.Z);if(flat.Length()>Radius)flat=flat.Normalized()*Radius;
        return On(flat.X,flat.Y,at.Y);
    }
    internal static readonly NavigationContext Ground=new(false,new Rect2(-31,-31,62,66),Water:p=>Water.Depth(new(p.X,p.Z))>.05f || new Vector2(p.X,p.Z).Length()>Radius+1 && MathF.Abs(p.X)>3.4f);

    // ---- The ways: outside, through every door and into every shelter ----
    private static GroundMap? map;
    internal static GroundMap Map=>map ??= Ways();
    private static GroundMap Ways()
    {
        var nodes=new List<Vector3>();var ways=new List<(int,int)>();var names=new Dictionary<string,int>();var places=new List<GroundPlace>();
        int N(string name,Vector3 at){names[name]=nodes.Count;nodes.Add(On(at.X,at.Z));return nodes.Count-1;}
        void W(params string[] line){for(int i=1;i<line.Length;i++)ways.Add((names[line[i-1]],names[line[i]]));}
        void P(string id,string node,Vector3 spot,bool bed=true,bool roof=true)=>places.Add(new(id,names[node],On(spot.X,spot.Z),bed,roof));
        N("middle",new(0,0,0));N("north",new(0,0,-7.4f));N("east",new(7.4f,0,0));N("south",new(0,0,7.6f));N("west",new(-7.6f,0,-1));
        W("north","middle","south");W("east","middle","west");W("north","east","south");W("north","west");
        // The long hall: two ramps, a wide door and a low passage on each side.
        N("ramp",new(-1.6f,0,-9.0f));N("porch",new(-1.6f,0,-13.1f));N("door",new(1.6f,0,-13.2f));N("doorway",new(1.6f,0,-15.6f));
        N("low-out",new(-2.6f,0,-13.1f));N("low-in",new(-2.6f,0,-15.9f));N("plank",new(5.2f,0,-9.2f));N("east-porch",new(5.2f,0,-13.1f));N("east-in",new(5.2f,0,-15.9f));
        N("hall",new(1.2f,0,-18.4f));N("hall-west",new(-3.0f,0,-18.6f));N("hall-east",new(5.0f,0,-18.6f));
        W("north","ramp","porch","door","doorway","hall","hall-west","low-in","low-out","porch");W("north","plank","east-porch","east-in","hall-east","hall");W("door","east-porch");W("doorway","low-in");W("doorway","east-in");
        for(int i=0;i<HallNiches.Length;i++){float x=HallNiches[i].X;N("hall-niche-"+i,In(Hall,x,-2.9f));W(x<-1.5f ? "hall-west" : x<2.5f ? "hall" : "hall-east","hall-niche-"+i);P("hall-niche-"+i,"hall-niche-"+i,In(Hall,x,-4.25f));}
        P("hall-nest","hall-west",In(Hall,-4.5f,-.6f));P("hall-window","hall-east",In(Hall,5.2f,1.2f));
        // The old tower under its new roof.
        N("tower-out",Round(0,6.0f));N("tower-door",Round(0,2.5f));N("tower",Tower);N("tower-south-out",Round(-1.25f,5.7f));N("tower-south",Round(-1.25f,2.6f));N("tower-north-out",Round(1.25f,5.7f));N("tower-north",Round(1.25f,2.6f));
        W("west","tower-out","tower-door","tower","tower-south","tower-south-out");W("tower","tower-north","tower-north-out");W("tower-out","tower-south-out");W("tower-out","tower-north-out");
        P("tower-bed-0","tower",Round(MathF.PI-.75f,2.75f));P("tower-bed-1","tower",Round(MathF.PI,2.85f));P("tower-bed-2","tower",Round(MathF.PI+.75f,2.75f));
        // The house that is only half mended.
        N("half-out",In(Half,-1.6f,5.0f));N("half-door",In(Half,-1.6f,1.5f));N("half-open-out",In(Half,2.6f,5.0f));N("half-open",In(Half,2.6f,1.5f));N("half-low-out",In(Half,-3.55f,5.0f));N("half-low",In(Half,-3.5f,1.5f));
        W("east","half-out","half-door","half-open","half-open-out","half-out");W("half-out","half-low-out","half-low","half-door");W("north","half-low-out");
        P("half-bed-0","half-low",In(Half,-3.2f,-1.9f));P("half-bed-1","half-door",In(Half,-1.1f,-2.0f));
        // What the Pets found for themselves: the niches of the old wall, the room without a front, the slab, the roots, the arches.
        N("wall",new(-10.2f,0,7.2f));N("south-west",new(-7.0f,0,10.2f));W("west","wall");W("south","south-west","wall");
        for(int i=0;i<Niches.Length;i++){N("niche-"+i,In(OldWall,Niches[i].X,2.2f));W("wall","niche-"+i);if(i>0)W("niche-"+(i-1),"niche-"+i);P("niche-"+i,"niche-"+i,In(OldWall,Niches[i].X,.32f));}
        N("slab",new(-5.4f,0,16.3f));P("slab","slab",In(Slab,0,.1f));
        N("grove",new(-13.4f,0,18.2f));N("grove-east",new(-7.2f,0,18.6f));N("roots",new(-20.9f,0,17.8f));N("grove-edge",new(-11.7f,0,15.5f));W("niche-0","grove-edge","grove","roots");W("slab","grove-east","grove");P("roots","roots",new(-23.1f,0,18.7f));
        N("north-west",new(-8.6f,0,-11.6f));N("ruin",In(Ruin,0,4.2f));N("ruin-in",In(Ruin,0,.9f));W("tower-out","north-west","ruin","ruin-in");W("north","north-west");W("tower-north-out","north-west");P("ruin","ruin-in",In(Ruin,-1.5f,-1.2f));
        N("bank",new(11.2f,0,6.4f));N("meadow",new(9.4f,0,14.6f));N("meadow-far",new(16.4f,0,15.6f));N("arch-south",new(24.0f,0,15.4f));
        N("east-out",new(10.4f,0,1.2f));W("east","east-out","bank","meadow","south");W("meadow","meadow-far","arch-south");P("arch-south","arch-south",new(27.2f,0,15.5f));
        N("yard",new(11.6f,0,-14.4f));N("workshop",In(Workshop,1.2f,3.6f));N("behind",new(23.9f,0,-14.6f));W("half-low-out","yard","workshop","behind");W("plank","yard");P("arch-north","behind",new(27.2f,0,-14.5f));P("workshop","workshop",In(Workshop,1.2f,.7f),bed:false);
        N("path",new(0,0,14));N("path-south",new(.5f,0,21));N("arrival",new(0,0,28.5f));W("south","path","path-south","arrival");W("path","meadow");W("path","slab");W("path-south","grove-east");
        // The research centre: hall, laboratory, and up the stair to the small home.
        void L(string name,float x,float z,float y=0){names[name]=nodes.Count;nodes.Add(On(In(Centre,x,z).X,In(Centre,x,z).Z,y));}
        void S(string id,string node,float x,float z,float y=0){var at=In(Centre,x,z);places.Add(new(id,names[node],On(at.X,at.Z,y),true,true));}
        L("centre-out",0,6.9f);L("centre-door",0,3.0f);L("centre-east",2.2f,1.5f);L("centre-low-out",3.7f,4.9f);L("centre-low-in",1.75f,2.4f);L("centre-west",-2.45f,.75f);L("lab-door",-3.5f,0);L("lab",-6.0f,-.05f);L("lab-west",-8.6f,.45f);L("lab-back",-7.0f,-2.1f);L("lab-low-in",-5.7f,1.15f);L("lab-low-out",-5.7f,3.6f);
        W("meadow","centre-out","centre-door","centre-east","centre-low-in","centre-low-out");W("centre-low-in","centre-door","centre-west","lab-door","lab","lab-west");W("lab","lab-back");W("lab","lab-low-in","lab-low-out");
        var foot=VillageCentre.At(2.08f,3.35f);L("stair-foot",foot.X,foot.Z);W("centre-east","stair-foot");string last="stair-foot";
        foreach(int turn in new[]{141,158,175,192,209,226,243,257}){var at=VillageCentre.At(turn*MathF.PI/180,3.55f);L("stair-"+turn,at.X,at.Z,VillageCentre.Up*.8f);W(last,"stair-"+turn);last="stair-"+turn;}
        L("balcony",-3.45f,.0f,VillageCentre.Up);L("home-door",-5.35f,0,VillageCentre.Up);L("home",-6.35f,-1.35f,VillageCentre.Up);W(last,"balcony","home-door","home");
        var rest=VillageCentre.At(73*MathF.PI/180,3.35f);S("centre-hall","centre-east",rest.X,rest.Z);S("centre-lab","lab-back",-8.9f,-2.25f);S("centre-home","home",-6.35f,-2.55f,VillageCentre.Up);
        return new(nodes.ToArray(),ways.ToArray(),places.ToArray(),names);
    }
    // Who sits down to look about looks out of the window, or over the spring, or back to the open place.
    internal static Vector3 Look(Vector3 from)
    {
        var hall=from-Hall.Origin;
        if(MathF.Abs(hall.X)<6 && MathF.Abs(hall.Z)<4)return from+new Vector3(hall.X>0 ? 6 : -6,.6f,0);
        if(new Vector2(from.X,from.Z).DistanceTo(Pool)<9)return new(Pool.X,.1f,Pool.Y);
        var out_=from-Tower;if(out_.Length()<3.8f)return from+out_.Normalized()*6+Vector3.Up*.6f;
        return new(0,.3f,0);
    }
    // Roofs for the drops: middle, height, radius.
    internal static IEnumerable<(Vector3 At,float Radius)> Covers()
    {
        for(int i=0;i<4;i++)yield return (In(Hall,-4.5f+i*3,0)+Vector3.Up*6.2f,4.8f);
        yield return (Tower+Vector3.Up*6.4f,4.9f);yield return (In(Half,-2.3f,0)+Vector3.Up*4.9f,3.3f);
        yield return (In(Ruin,-1.4f,-1.2f)+Vector3.Up*2.9f,1.8f);yield return (Slab.Origin+Vector3.Up*1,1.4f);yield return (In(Workshop,0,0)+Vector3.Up*3.2f,2.7f);
        yield return (Centre.Origin+Vector3.Up*9.0f,5.4f);foreach(float x in new[]{-5.6f,-7.6f,-9.6f})yield return (In(Centre,x,-.8f)+Vector3.Up*6.8f,3.2f);
        foreach(var n in Niches)yield return (In(OldWall,n.X,.3f)+Vector3.Up*3.4f,.8f);
        yield return (new(27,5.4f,15.5f),1.9f);yield return (new(27,5.4f,-14.5f),1.9f);yield return (new(-23.4f,1.3f,18.8f),1.3f);
    }
}
