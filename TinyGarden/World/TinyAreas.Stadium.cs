using System.Collections.Generic;
using System.Numerics;

namespace Mori.Tiny;

public static partial class TinyAreas
{
    // STAR STADIUM — the forecourt and grounds of the Tamagochi Stadium (3D: entrance block with the
    // TAMAGOCHI STADIUM / RACE · KARATE signs, long stands on both sides, light poles, the plaza gate south).
    // Race and Karate are not moved to 2D in this stage: the entrance is a landmark only.
    public static TinyAreaDefinition Stadium()
    {
        var walk=new TinyRect(V(250,300),V(1550,1340));
        var props=new List<TinyProp>
        {
            new("areas/stadium/entrance",V(900,290),1,null,Label:"TAMAGOCHI STADIUM"),
            new("areas/stadium/notice_board",V(1130,360),1,new TinyEllipse(V(1130,354),V(40,14)),Label:"RACE · KARATE\nin the 3D stadium"),
            new("areas/stadium/stands",V(140,1180),1,null),
            new("areas/stadium/stands",V(1660,1180),1,null,true),
        };
        props.AddRange(Arch("shared/props/arch_stone",900,1345,62));
        foreach(var (x,y) in new[]{(300f,360f),(1500f,360f),(300f,1250f),(1500f,1250f)})props.Add(new TinyProp("areas/stadium/light_pole",V(x,y),1,new TinyCircle(V(x,y-4),14)));
        foreach(var (x,y) in new[]{(560f,330f),(1240f,330f),(420f,640f),(1380f,640f),(420f,960f),(1380f,960f)})props.Add(new TinyProp("areas/stadium/flag",V(x,y),1,new TinyCircle(V(x,y-4),10)));
        foreach(var (x,y) in new[]{(700f,1180f),(1100f,1180f)})props.Add(new TinyProp("shared/props/planter",V(x,y),1,new TinyEllipse(V(x,y-8),V(44,22))));
        // The outer park.
        props.AddRange(Scatter(30,V(40,40),V(1760,1360),9,(i,at)=>at.X<230 || at.X>1570 ? (i%3==0 ? Tree("shared/plants/tree_round",at.X,at.Y,.95f) : Bush(at.X,at.Y,1.1f)) : null));
        return new TinyAreaDefinition
        {
            Id="stadium",Title="STAR STADIUM",Size=V(1800,1400),DefaultSpawn=V(900,560),Base=TinySurface.Grass,Walkable=walk,
            Patches=new[]{
                new TinyPatch(TinySurface.Track,new TinyEllipse(V(900,720),V(640,330)),6),
                new TinyPatch(TinySurface.Lawn,new TinyEllipse(V(900,720),V(530,225)),6),
                new TinyPatch(TinySurface.Plaza,TinyRect.At(560,1000,680,400),8),
                new TinyPatch(TinySurface.Plaza,TinyRect.At(520,230,760,170),8),
                new TinyPatch(TinySurface.Path,new TinyStroke(P(900,1000, 900,400),90),6)},
            Blockers=new[]{
                new TinyBlocker("entrance",new TinyRect(V(540,60),V(1260,282))),
                new TinyBlocker("stands-west",new TinyRect(V(0,180),V(250,1400))),
                new TinyBlocker("stands-east",new TinyRect(V(1550,180),V(1800,1400)))},
            Props=props,
            Gates=new[]{new TinyGate("stadium-plaza",V(900,1300),46,V(0,1))},
            Arrivals=new[]{new TinyArrival("plaza-stadium",V(900,1140),V(0,-1))},
            RestSpots=new[]{V(600,1230),V(1200,1230)},
            TamagochiSlots=new[]{V(700,1100),V(1100,1100),V(900,1000),V(600,720),V(1200,720),V(900,560),V(760,880),V(1040,880)},
            CameraZoom=1,EdgeColour="4f8a52"
        };
    }
}
