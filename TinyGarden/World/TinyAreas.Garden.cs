using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Mori.Tiny;

public static partial class TinyAreas
{
    // MORI GARDEN — the home garden: a rock wall with a waterfall into the pond in the north-west,
    // the stone archway to the plaza in the cliff, fruit trees on the lawn and the rest cushion.
    // Composition follows the 3D garden (pond and waterfall in the back left, gate beside them,
    // trees spread over the lawn); positions are authored for 2D, not copied from 3D metres.
    public static TinyAreaDefinition Garden()
    {
        var walk=new TinyPolygon(P(170,600, 330,470, 560,430, 900,470, 1100,450, 1200,452, 1200,398, 1300,398, 1300,452, 1400,455, 1750,410, 2100,450, 2380,590, 2430,900, 2390,1250, 2200,1440, 1700,1500, 1100,1500, 600,1470, 260,1330, 150,1000));
        var pond=new TinyWater("pond",TinyPolygon.Blob(V(700,660),V(330,185),28,.06f,11),new TinyEllipse(V(690,670),V(205,105)));
        var fall=new TinyWater("waterfall-pool",new TinyStroke(P(722,330, 716,420, 704,500),70));
        var path=new TinyStroke(P(1250,440, 1270,560, 1330,700, 1380,860, 1460,1000, 1520,1080),64);
        var props=new List<TinyProp>();
        // Cliff wall (north) with the waterfall and the archway; trees and bushes on top.
        foreach(var (x,y,flip) in new[]{(90f,470f,false),(330f,390f,true),(560f,365f,false),(900f,385f,true),(1080f,370f,false),(1440f,375f,true),(1640f,345f,false),(1870f,350f,true),(2110f,380f,false),(2350f,450f,true),(2520f,520f,false)})
            props.Add(Decor("areas/garden/cliff_face",x,y,1,flip));
        props.Add(Decor("areas/garden/waterfall",720,440));
        props.AddRange(Arch("shared/props/arch_stone",1250,405,62));
        foreach(var (x,y) in new[]{(150f,160f),(420f,120f),(760f,110f),(1500f,140f),(1900f,120f),(2250f,170f),(2480f,260f),(1180f,150f)})props.Add(Tree("shared/plants/tree_pine",x,y,.9f));
        props.AddRange(Scatter(26,V(40,20),V(2520,300),71,(i,at)=>Bush(at.X,at.Y,.8f,i%5==0)));
        // Lawn: the fruit trees (their pictures are also read from the old garden/tree_0.png, tree_1.png).
        foreach(var (x,y,k) in new[]{(1620f,640f,0),(1960f,780f,1),(2200f,600f,0),(470f,1000f,1),(1150f,1240f,0),(1960f,1290f,1),(820f,1340f,0)})
            props.Add(Tree("shared/plants/tree_fruit_"+k,x,y,1,24,k==1));
        props.Add(Rock("shared/props/rock_big",1030,560,70,30));
        props.Add(Rock("shared/props/rock_big",2290,880,64,28,.9f));
        props.Add(Rock("shared/props/rock_small",330,1240,40,18));
        props.Add(Rock("shared/props/rock_small",1780,560,34,16));
        props.Add(Rock("shared/props/rock_small",2080,1380,36,16));
        props.Add(Bush(560,1430,1,true));props.Add(Bush(2330,1250,1.1f));props.Add(Bush(230,780,.9f,true));
        // Pond edge: reeds and lily pads (on the water, walk-through).
        foreach(var (x,y) in new[]{(420f,610f),(455f,700f),(980f,720f),(940f,600f),(820f,820f),(560f,800f)})props.Add(Decor("shared/plants/reeds",x,y));
        foreach(var (x,y) in new[]{(600f,700f),(820f,610f),(760f,740f),(520f,640f)})props.Add(Flat("shared/plants/lily_pad",x,y));
        props.Add(Flat("areas/garden/rest_spot",1500,1100));
        for(int i=0;i<6;i++)props.Add(Flat("shared/props/stepping_stone",1252+i*8,470+i*40,.8f));
        // Hedge and trees around the lawn (outside the walkable outline).
        props.AddRange(Border(walk.Points.Skip(11).Append(walk.Points[0]).ToArray(),110,(i,at)=>i%3==0 ? Tree("shared/plants/tree_round",at.X,at.Y,1.05f) : Bush(at.X,at.Y,1.2f,i%4==0),17,false,V(1300,950),75));
        bool open(Vector2 at)=>walk.Distance(at)< -30 && !pond.Shape.Touches(at,30) && !fall.Shape.Touches(at,30) && path.Distance(at)>10 && props.All(p=>p.Footprint==null || !p.Footprint.Touches(at,26));
        props.AddRange(Scatter(90,V(200,480),V(2400,1480),23,(i,at)=>open(at) ? i%3==2 ? Tuft(at.X,at.Y,i%2==0) : Flower(at.X,at.Y,i) : null));
        return new TinyAreaDefinition
        {
            Id="garden",Title="MORI GARDEN",Size=V(2560,1600),DefaultSpawn=V(1300,820),Base=TinySurface.Grass,Walkable=walk,
            Patches=new[]{
                new TinyPatch(TinySurface.Lawn,TinyPolygon.Blob(V(1550,950),V(820,430),24,.08f,4),40),
                new TinyPatch(TinySurface.Cliff,new TinyPolygon(P(0,0, 2560,0, 2560,520, 2300,460, 2000,390, 1750,370, 1400,410, 1150,400, 950,420, 700,380, 450,400, 250,460, 0,560)),6),
                new TinyPatch(TinySurface.Grass,new TinyPolygon(P(0,0, 2560,0, 2560,230, 2000,180, 1400,200, 800,170, 300,210, 0,280)),18),
                new TinyPatch(TinySurface.Dirt,path,14),
                new TinyPatch(TinySurface.Sand,TinyPolygon.Blob(V(700,670),V(372,222),28,.05f,12),16),
                new TinyPatch(TinySurface.Moss,new TinyEllipse(V(1500,1095),V(120,60)),20)},
            Water=new[]{pond,fall},
            Props=props,
            Gates=new[]{new TinyGate("garden-plaza",V(1250,450),44,V(0,-1))},
            Arrivals=new[]{new TinyArrival("plaza-garden",V(1265,585),V(0,1))},
            RestSpots=new[]{V(1500,1095),V(560,1160)},
            TamagochiSlots=new[]{V(1360,800),V(1600,900),V(1800,1010),V(1200,1010),V(1450,1250),V(1720,1180),V(1020,850),V(2050,960),V(900,1160),V(2210,1110),V(1560,720),V(1270,1360)},
            Creatures=new[]{
                // The six training animals of the 3D garden (TrainingAnimal: a slow circle around home).
                new TinyCreatureSpawn("penguin","garden-swim",V(640,700),38,TinyCreatureMotion.Orbit),
                new TinyCreatureSpawn("songbird","garden-fly",V(1380,770),40,TinyCreatureMotion.Orbit),
                new TinyCreatureSpawn("parrot","garden-parrot",V(1700,1060),40,TinyCreatureMotion.Orbit),
                new TinyCreatureSpawn("gorilla","garden-gorilla",V(1560,1340),40,TinyCreatureMotion.Orbit),
                new TinyCreatureSpawn("rabbit","garden-run",V(1290,1250),40,TinyCreatureMotion.Orbit),
                new TinyCreatureSpawn("bear-cub","garden-power",V(980,740),40,TinyCreatureMotion.Orbit),
                // GardenPondLife: three fish schools and three dragonflies around the pond.
                new TinyCreatureSpawn("fish","pond-school-0",V(600,640),90,TinyCreatureMotion.Swim),
                new TinyCreatureSpawn("fish","pond-school-1",V(800,690),80,TinyCreatureMotion.Swim),
                new TinyCreatureSpawn("fish","pond-school-2",V(700,590),70,TinyCreatureMotion.Swim),
                new TinyCreatureSpawn("dragonfly","pond-fly-0",V(430,560),70,TinyCreatureMotion.Hover),
                new TinyCreatureSpawn("dragonfly","pond-fly-1",V(1010,610),70,TinyCreatureMotion.Hover),
                new TinyCreatureSpawn("dragonfly","pond-fly-2",V(780,870),70,TinyCreatureMotion.Hover)},
            CameraZoom=1,EdgeColour="3f7a3c",
            // The old one-screen garden (1280 × 800) maps onto the open lawn east of the pond.
            LegacyOrigin=V(1060,500),LegacyScale=1
        };
    }
}
