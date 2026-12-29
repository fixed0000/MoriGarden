using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Mori.Tiny;

public static partial class TinyAreas
{
    // GARDEN PLAZA — the round stone square between the areas (3D: ring of 24 pillars, the garden gate
    // north, the stadium pad north-east, Coastal Cove south-east, Windfall Meadow south-west, the egg shop
    // west, stepping stones north–south and the MORI WORLD sign). Services stay in the 3D game.
    public static TinyAreaDefinition Plaza()
    {
        var c=V(900,700);
        var walk=new TinyEllipse(c,V(650,470));
        var props=new List<TinyProp>();
        // Pillars on the rim, with openings at the four exits (as the 3D ring leaves gaps).
        var gates=new[]{V(900,285),V(1335,430),V(1335,985),V(465,985),V(320,490)};
        foreach(var at in Ring(c,V(612,438),28,MathF.PI/28))
            if(gates.All(g=>Vector2.Distance(g,at)>150))props.Add(new TinyProp("areas/plaza/pillar",at,1,new TinyCircle(at-V(0,4),22)));
        props.AddRange(Arch("shared/props/arch_stone",900,250,62));
        props.AddRange(Arch("shared/props/arch_wood",1350,1010,58));
        props.AddRange(Arch("shared/props/arch_wood",450,1010,58));
        props.Add(Flat("areas/plaza/stadium_pad",1335,430));
        props.Add(Flat("shared/props/stepping_stone",395,490)); // G.3A: the way west to the Tamagochi Academy
        props.Add(new TinyProp("areas/plaza/monument",V(900,640),1,new TinyEllipse(V(900,632),V(70,32)),Label:"MORI WORLD"));
        props.Add(new TinyProp("areas/plaza/shop_stall",V(470,640),1,new TinyRect(V(380,590),V(560,652)),Label:"EGG SHOP"));
        for(int i=0;i<8;i++)props.Add(Flat("shared/props/stepping_stone",900+(i%2==0 ? -14 : 14),330+i*38));
        foreach(var (x,y) in new[]{(640f,470f),(1160f,470f),(620f,930f),(1180f,930f)})props.Add(new TinyProp("shared/props/lamp",V(x,y),1,new TinyCircle(V(x,y-4),12)));
        foreach(var (x,y,f) in new[]{(720f,830f,false),(1080f,830f,true),(1180f,640f,true)})props.Add(new TinyProp("shared/props/bench",V(x,y),1,new TinyEllipse(V(x,y-10),V(56,18)),f));
        foreach(var (x,y) in new[]{(760f,560f),(1040f,560f),(640f,1100f),(1160f,1100f)})props.Add(new TinyProp("shared/props/planter",V(x,y),1,new TinyEllipse(V(x,y-8),V(44,22))));
        // Outside the ring: lawns, trees and hedges.
        props.AddRange(Border(Ring(c,V(720,540),26),120,(i,at)=>at.Y<1250 && (i%2==0) ? Tree(i%4==0 ? "shared/plants/tree_round" : "shared/plants/tree_oak",at.X,at.Y,1) : Bush(at.X,at.Y,1.1f,i%3==0),31));
        props.AddRange(Scatter(40,V(40,40),V(1760,1260),5,(i,at)=>walk.Distance(at)>50 ? Flower(at.X,at.Y,i) : null));
        return new TinyAreaDefinition
        {
            Id="plaza",Title="GARDEN PLAZA",Size=V(1800,1300),DefaultSpawn=V(900,820),Base=TinySurface.Grass,Walkable=walk,
            Patches=new[]{
                new TinyPatch(TinySurface.Plaza,new TinyEllipse(c,V(640,460)),8),
                new TinyPatch(TinySurface.Stone,new TinyEllipse(c+V(0,10),V(200,120)),6),
                new TinyPatch(TinySurface.Path,new TinyStroke(P(900,240, 900,700),70),6),
                new TinyPatch(TinySurface.Path,new TinyStroke(P(900,700, 1335,430),60),6),
                new TinyPatch(TinySurface.Path,new TinyStroke(P(900,700, 1350,1010),60),6),
                new TinyPatch(TinySurface.Path,new TinyStroke(P(900,700, 450,1010),60),6)},
            Props=props,
            Gates=new[]{
                new TinyGate("plaza-garden",V(900,290),46,V(0,-1)),
                new TinyGate("plaza-stadium",V(1335,430),50,V(1,-1)),
                new TinyGate("plaza-coast",V(1340,975),46,V(1,1)),
                new TinyGate("plaza-meadow",V(460,975),46,V(-1,1)),
                new TinyGate("plaza-academy",V(345,490),46,V(-1,0))},
            Arrivals=new[]{
                new TinyArrival("garden-plaza",V(900,420),V(0,1)),
                new TinyArrival("stadium-plaza",V(1230,540),V(-1,1)),
                new TinyArrival("coast-plaza",V(1230,880),V(-1,-1)),
                new TinyArrival("meadow-plaza",V(570,880),V(1,-1)),
                new TinyArrival("academy-plaza",V(500,470),V(1,0))},
            RestSpots=new[]{V(720,860),V(1080,860)},
            TamagochiSlots=new[]{V(780,760),V(1020,760),V(900,880),V(700,700),V(1100,700),V(820,960),V(980,960),V(620,760),V(1180,760),V(900,470)},
            CameraZoom=1,EdgeColour="4d8648"
        };
    }
}
