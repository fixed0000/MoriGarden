using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Mori.Tiny;

public static partial class TinyAreas
{
    // COASTAL COVE — the beach garden (3D: sea to the west with broad shallows ending at an offshore reef
    // and dark water, a sand beach, palms, the gate to the plaza in the north). The lagoon is the sheltered
    // shallow bay inside the beach. Shallow and deep water are painted apart; both block walking.
    public static TinyAreaDefinition CoastalCove()
    {
        var sea=new TinyWater("sea",new TinyPolygon(P(0,0, 860,0, 800,280, 690,600, 740,900, 930,1180, 1260,1500, 0,1500)),
            new TinyPolygon(P(0,0, 560,0, 480,380, 420,780, 600,1200, 860,1500, 0,1500)),true);
        var lagoon=new TinyWater("lagoon",TinyPolygon.Blob(V(1240,880),V(190,105),20,.08f,3),new TinyEllipse(V(1235,885),V(90,45)));
        var walk=new TinyPolygon(P(60,60, 2340,60, 2340,1440, 60,1440));
        var path=new TinyStroke(P(1950,150, 1900,330, 1760,520, 1560,680),60);
        var props=new List<TinyProp>();
        props.AddRange(Arch("shared/props/arch_wood",1950,105,58));
        foreach(var (x,y,s,f) in new[]{(1150f,360f,1f,false),(1420f,560f,1.1f,true),(1700f,860f,.95f,false),(1120f,1260f,1.05f,true),(1520f,1220f,1f,false),(2020f,1020f,1.1f,true),(960f,620f,.9f,true),(2250f,760f,1f,false)})
            props.Add(Tree("areas/coastal-cove/palm",x,y,s,18,f));
        foreach(var (x,y,s) in new[]{(980f,1040f,1f),(1460f,960f,.8f),(1850f,1300f,1f),(2200f,1320f,.9f)})props.Add(Rock("shared/props/rock_flat",x,y,46,20,s));
        // Rocks of the lagoon mouth and the offshore reef (in the water).
        foreach(var (x,y) in new[]{(1040f,860f),(1060f,960f),(1430f,840f)})props.Add(Rock("shared/props/rock_small",x,y,30,14));
        foreach(var at in new[]{V(500,200),V(430,520),V(390,860),V(520,1150),V(700,1420)})props.Add(Decor("areas/coastal-cove/reef_rock",at.X,at.Y));
        props.Add(Decor("areas/coastal-cove/driftwood",1300,700));
        foreach(var (x,y) in new[]{(1000f,480f),(1180f,1080f),(1640f,1080f),(1350f,1360f),(900f,820f)})props.Add(Flat("areas/coastal-cove/shell",x,y));
        bool sand(Vector2 at)=>!sea.Shape.Touches(at,40) && !lagoon.Shape.Touches(at,30) && path.Distance(at)>10;
        props.AddRange(Scatter(40,V(900,100),V(2300,1400),41,(i,at)=>sand(at) ? Decor("areas/coastal-cove/beach_grass",at.X,at.Y,1,i%2==0) : null));
        // Grass slope behind the beach (north-east).
        props.AddRange(Scatter(18,V(1600,80),V(2340,560),43,(i,at)=>at.Y<520-(at.X-1600)*.1f && path.Distance(at)>70 && Vector2.Distance(at,V(1950,150))>140 ? (i%3==0 ? Tree("shared/plants/tree_round",at.X,at.Y,.9f) : Bush(at.X,at.Y,1,i%2==0)) : null));
        return new TinyAreaDefinition
        {
            Id="coastal-cove",Title="COASTAL COVE",Size=V(2400,1500),DefaultSpawn=V(1500,700),Base=TinySurface.Sand,Walkable=walk,
            Patches=new[]{
                new TinyPatch(TinySurface.Grass,new TinyPolygon(P(1500,0, 2400,0, 2400,720, 2150,640, 1850,540, 1620,330)),40),
                new TinyPatch(TinySurface.WetSand,new TinyStroke(P(860,0, 800,280, 690,600, 740,900, 930,1180, 1260,1500),150),30),
                new TinyPatch(TinySurface.WetSand,TinyPolygon.Blob(V(1240,880),V(245,150),20,.08f,3),26),
                new TinyPatch(TinySurface.Dirt,path,14)},
            Water=new[]{sea,lagoon},
            Props=props,
            Gates=new[]{new TinyGate("coast-plaza",V(1950,140),44,V(0,-1))},
            Arrivals=new[]{new TinyArrival("plaza-coast",V(1920,300),V(0,1))},
            RestSpots=new[]{V(1300,750),V(1700,1150)},
            TamagochiSlots=new[]{V(1300,560),V(1500,760),V(1650,980),V(1100,700),V(1420,1120),V(1800,700),V(1250,1260),V(2000,1180),V(1600,420),V(2150,900)},
            CameraZoom=1,EdgeColour="2f7aa8",Tint="fffaf0"
        };
    }
}
