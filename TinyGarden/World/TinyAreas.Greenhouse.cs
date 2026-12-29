using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Mori.Tiny;

public static partial class TinyAreas
{
    // FORGOTTEN GREENHOUSE — the overgrown glasshouse site of the meadow (3D: GreenhouseArt channels,
    // bridges and landmarks; the meadow gate south). Mapping X = 900 + 45·x, Y = 750 + 32·z; canals are
    // widened a little so they read at this scale. The songbird appears only after "greenhouse-restored".
    private static Vector2 G(float x,float z)=>new(900+x*45,750+z*32);
    public static TinyAreaDefinition ForgottenGreenhouse()
    {
        // Bridges (GreenhouseArt.Bridges) cut walkable crossings out of the canals.
        var bridges=new TinyShape[]{TinyRect.At(452,780,110,72),TinyRect.At(636,612,82,84),TinyRect.At(996,612,82,84),TinyRect.At(1250,744,110,72),TinyRect.At(852,560,96,52)};
        TinyWater Canal(string id,TinyRect r)=>new(id,new TinyCut(r,bridges),null);
        var canals=new[]{
            Canal("canal-west",TinyRect.At(470,650,72,360)),
            Canal("canal-main",TinyRect.At(505,622,830,62)),
            Canal("canal-north",TinyRect.At(866,540,68,90)),
            Canal("canal-east",TinyRect.At(1270,650,72,330))};
        var walls=new[]{
            new TinyBlocker("wall-north",new TinyStroke(P(330,240, 1470,240),26)),
            new TinyBlocker("wall-west",new TinyStroke(P(330,240, 330,1180),26)),
            new TinyBlocker("wall-east",new TinyStroke(P(1470,240, 1470,1180),26)),
            new TinyBlocker("wall-south-west",new TinyStroke(P(330,1180, 830,1180),26)),
            new TinyBlocker("wall-south-east",new TinyStroke(P(970,1180, 1470,1180),26))};
        var props=new List<TinyProp>();
        // Glass walls: the back wall and the side walls, the front wall with its open doorway.
        for(float x=380;x<1460;x+=150)props.Add(Decor("areas/forgotten-greenhouse/glass_wall",x+40,240));
        for(float y=300;y<1180;y+=140){props.Add(Decor("areas/forgotten-greenhouse/glass_side",330,y+120));props.Add(Decor("areas/forgotten-greenhouse/glass_side",1470,y+120,1,true));}
        foreach(float x in new[]{410f,560f,710f,1090f,1240f,1390f})props.Add(Decor("areas/forgotten-greenhouse/glass_wall",x,1180));
        props.Add(Decor("areas/forgotten-greenhouse/doorway",900,1180));
        foreach(var b in bridges)props.Add(Flat("areas/forgotten-greenhouse/bridge",(b.Min.X+b.Max.X)/2,(b.Min.Y+b.Max.Y)/2+10,(b.Max.X-b.Min.X)/100f));
        // Landmarks (GreenhouseArt.Landmarks) as overgrown planters and old fixtures.
        foreach(var (x,z,art) in new[]{(-11f,12f,"areas/forgotten-greenhouse/planter_big"),(11f,12f,"areas/forgotten-greenhouse/planter_big"),(-11f,-14f,"areas/forgotten-greenhouse/urn"),(10f,-15f,"areas/forgotten-greenhouse/urn"),(-4f,-7f,"areas/forgotten-greenhouse/sundial")})
        {
            var at=G(x,z);at=new(System.Math.Clamp(at.X,420,1380),System.Math.Clamp(at.Y,330,1110));
            props.Add(new TinyProp(art,at,1,new TinyEllipse(at-V(0,10),V(46,22))));
        }
        props.Add(new TinyProp("areas/forgotten-greenhouse/fountain",G(0,17)+V(300,0),1,new TinyEllipse(G(0,17)+V(300,-12),V(70,30))));
        foreach(var (x,y) in new[]{(420f,380f),(1380f,420f),(640f,960f),(1150f,1000f),(760f,360f),(1100f,380f)})props.Add(new TinyProp("areas/forgotten-greenhouse/pot_plant",V(x,y),1,new TinyCircle(V(x,y-6),20)));
        props.AddRange(Scatter(50,V(360,280),V(1440,1150),61,(i,at)=>canals.All(c=>!c.Shape.Touches(at,30)) && props.All(p=>p.Footprint==null || !p.Footprint.Touches(at,26)) ? Decor(i%3==0 ? "areas/forgotten-greenhouse/vine" : "shared/plants/grass_tuft",at.X,at.Y,1,i%2==0) : null));
        // Outside: overgrown grass, trees and the path to the meadow gate.
        props.AddRange(Arch("shared/props/arch_wood",900,1430,58));
        props.AddRange(Scatter(40,V(40,40),V(1760,1460),63,(i,at)=>(at.X<290 || at.X>1510 || at.Y<190) ? (i%2==0 ? Tree(i%4==0 ? "shared/plants/tree_oak" : "shared/plants/tree_pine",at.X,at.Y,1) : Bush(at.X,at.Y,1.1f,i%3==0)) : null));
        return new TinyAreaDefinition
        {
            Id=WorldCatalog.Greenhouse,Title="FORGOTTEN GREENHOUSE",Size=V(1800,1500),DefaultSpawn=V(900,1020),Base=TinySurface.Meadow,
            Walkable=new TinyRect(V(300,200),V(1500,1460)),
            Patches=new[]{
                new TinyPatch(TinySurface.Floor,TinyRect.At(330,240,1140,940),6),
                new TinyPatch(TinySurface.Moss,TinyPolygon.Blob(V(700,950),V(260,160),16,.2f,4),30),
                new TinyPatch(TinySurface.Moss,TinyPolygon.Blob(V(1150,420),V(240,130),16,.2f,8),30),
                new TinyPatch(TinySurface.Stone,TinyRect.At(460,600,900,110),4),
                new TinyPatch(TinySurface.Path,new TinyStroke(P(900,1180, 900,1420),80),10)},
            Water=canals,
            Blockers=walls,
            Props=props,
            Gates=new[]{new TinyGate("greenhouse-meadow",V(900,1400),44,V(0,1))},
            Arrivals=new[]{new TinyArrival("meadow-greenhouse",V(900,1270),V(0,-1))},
            RestSpots=new[]{V(700,1060),V(1150,880)},
            TamagochiSlots=new[]{V(880,1300),V(960,1300),V(900,1080)},
            Creatures=new[]{new TinyCreatureSpawn("songbird","greenhouse-songbird",G(-9,-10)+V(60,60),110,TinyCreatureMotion.Hover,"greenhouse-restored",true)},
            CameraZoom=1,EdgeColour="31593b",Tint="f4fff4"
        };
    }
}
