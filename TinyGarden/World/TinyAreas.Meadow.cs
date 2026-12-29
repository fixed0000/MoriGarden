using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Mori.Tiny;

public static partial class TinyAreas
{
    // WINDFALL MEADOW — the expedition region (3D: open meadow in a ring of woods, a pond east of the
    // centre, an outcrop ridge in the north, forest groves, paths, quiet observation places; the plaza
    // gate south and the greenhouse gate north). 3D landmarks are placed with an explicit mapping
    // X = 1300 + 40·x, Y = 900 + 30·z (metres → map pixels), then adjusted by hand where needed.
    private static Vector2 M(float x,float z)=>new(1300+x*40,900+z*30);
    public static TinyAreaDefinition WindfallMeadow()
    {
        var walk=TinyPolygon.Blob(V(1300,900),V(1060,730),30,.05f,8);
        var pond=new TinyWater("meadow-pond",TinyPolygon.Blob(M(13,3),V(200,112),22,.06f,5),new TinyEllipse(M(13,3)+V(0,6),V(120,58)));
        var trails=new[]{
            new TinyStroke(P(1300,1640, 1280,1360, 1250,1080, 1290,820, 1360,560, 1420,280),60),
            new TinyStroke(P(1260,1100, 1450,1180, 1640,1180),52),
            new TinyStroke(P(1280,900, 1000,880, 720,820, 520,700),52)};
        var props=new List<TinyProp>();
        props.AddRange(Arch("shared/props/arch_wood",1420,200,58));
        props.AddRange(Arch("shared/props/arch_wood",1300,1655,58));
        // North outcrop ridge.
        foreach(var (x,y,s) in new[]{(700f,330f,1f),(900f,260f,1.2f),(1650f,240f,1.1f),(1900f,300f,1f),(2150f,380f,.9f)})props.Add(Rock("areas/windfall-meadow/outcrop",x,y,110,40,s));
        // Groves inside the meadow (3D forest centres (-21,-12) and the north-east wood edge).
        foreach(var (x,y,s) in new[]{(440f,520f,1.1f),(560f,610f,1f),(380f,690f,.95f),(2120f,640f,1f),(2240f,760f,1.1f)})props.Add(Tree("shared/plants/tree_oak",x,y,s));
        props.Add(Tree("areas/windfall-meadow/oak_big",1660,1420,1,30));           // songbird oak (9,17)
        foreach(var (x,y) in new[]{(980f,1060f),(1540f,1150f),(2100f,1170f)})props.Add(Rock("shared/props/stump",x,y,26,12));
        props.Add(Rock("shared/props/log",660,960,70,18));props.Add(Rock("shared/props/log",2330,540,64,16));
        foreach(var (x,y) in new[]{(1610f,940f),(1650f,1060f),(2010f,1000f),(1960f,900f)})props.Add(Decor("shared/plants/reeds",x,y));
        foreach(var (x,y) in new[]{(1780f,980f),(1880f,1010f)})props.Add(Flat("shared/plants/lily_pad",x,y));
        // The wood around the meadow.
        props.AddRange(Border(walk.Points,105,(i,at)=>i%4==3 ? Bush(at.X,at.Y,1.2f) : Tree(i%2==0 ? "shared/plants/tree_pine" : "shared/plants/tree_oak",at.X,at.Y,1+(i%3)*.08f),29,true,V(1300,900),70));
        props.AddRange(Border(TinyPolygon.Blob(V(1300,900),V(1240,880),24,.04f,9).Points,120,(i,at)=>Tree(i%3==0 ? "shared/plants/tree_oak" : "shared/plants/tree_pine",at.X,at.Y,1.1f),33));
        bool open(Vector2 at)=>walk.Distance(at)< -40 && !pond.Shape.Touches(at,40) && trails.All(t=>t.Distance(at)>8) && props.All(p=>p.Footprint==null || !p.Footprint.Touches(at,30));
        props.AddRange(Scatter(120,V(250,180),V(2350,1620),37,(i,at)=>open(at) ? i%2==0 ? Tuft(at.X,at.Y,i%4==0) : Flower(at.X,at.Y,i) : null));
        return new TinyAreaDefinition
        {
            Id=WorldCatalog.Meadow,Title="WINDFALL MEADOW",Size=V(2600,1800),DefaultSpawn=V(1270,1000),Base=TinySurface.Meadow,Walkable=walk,
            Patches=new[]{
                new TinyPatch(TinySurface.Grass,TinyPolygon.Blob(M(-12,-14),V(380,220),18,.1f,2),50),
                new TinyPatch(TinySurface.Grass,TinyPolygon.Blob(M(18,-13),V(330,200),18,.1f,6),50),
                new TinyPatch(TinySurface.Lawn,TinyPolygon.Blob(M(-4,6),V(260,150),18,.1f,7),40),
                new TinyPatch(TinySurface.Stone,TinyPolygon.Blob(V(1300,250),V(900,90),20,.15f,13),24),
                new TinyPatch(TinySurface.Dirt,trails[0],14),new TinyPatch(TinySurface.Dirt,trails[1],14),new TinyPatch(TinySurface.Dirt,trails[2],14),
                new TinyPatch(TinySurface.WetSand,TinyPolygon.Blob(M(13,3),V(236,140),22,.06f,5),18)},
            Water=new[]{pond},
            Props=props,
            Gates=new[]{
                new TinyGate("meadow-plaza",V(1300,1610),44,V(0,1)),
                new TinyGate("meadow-greenhouse",V(1420,245),44,V(0,-1))},
            Arrivals=new[]{
                new TinyArrival("plaza-meadow",V(1290,1450),V(0,-1)),
                new TinyArrival("greenhouse-meadow",V(1400,410),V(0,1))},
            RestSpots=new[]{M(-8,6)+V(0,55),V(1540,1215)},
            TamagochiSlots=new[]{V(1250,1250),V(1350,1300),V(1180,1400)},
            Creatures=new[]{
                // WildlifeHabitats (meadow): home and radius mapped from the 3D habitat.
                new TinyCreatureSpawn("rabbit","meadow-grass-rabbit",M(-7,15),150,TinyCreatureMotion.Wander,Collectable:true),
                new TinyCreatureSpawn("songbird","meadow-oak-songbird",M(9,17)+V(0,-40),120,TinyCreatureMotion.Hover,Collectable:true),
                new TinyCreatureSpawn("bear-cub","meadow-forest-cub",M(-19,-9)+V(120,40),140,TinyCreatureMotion.Wander,Collectable:true),
                new TinyCreatureSpawn("penguin","meadow-shore-penguin",M(14,9)+V(0,20),90,TinyCreatureMotion.Wander,Collectable:true)},
            CameraZoom=1,EdgeColour="35623a"
        };
    }
}
