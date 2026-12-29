using System.Collections.Generic;
using System.Numerics;

namespace Mori.Tiny;

public static partial class TinyAreas
{
    // TAMAGOCHI ACADEMY — the school off Garden Plaza (3D: entrance hall with benches and the lesson
    // board, the class desk, four pupil seats facing the teacher, a closed door reserved for the
    // doctor's office). Lessons stay in the 3D game: in 2D the school is a place to walk through.
    public static TinyAreaDefinition Academy()
    {
        var walk=new TinyRect(V(180,170),V(1220,900));
        var props=new List<TinyProp>
        {
            new("areas/academy/entrance",V(700,160),1,null,Label:"TAMAGOCHI ACADEMY"),
            new("areas/academy/shop_stall",V(470,560),1,new TinyRect(V(380,510),V(560,572)),Label:"CLASS DESK"),
            new("areas/academy/notice_board",V(940,560),1,new TinyEllipse(V(940,554),V(40,14)),Label:"LESSON BOARD"),
            Flat("areas/academy/doorway",230,640),
        };
        props.Add(new TinyProp("areas/academy/sundial",V(700,300),1,new TinyCircle(V(700,296),26),Label:"Teacher"));
        foreach(var x in new[]{460f,620f,780f,940f})props.Add(new TinyProp("shared/props/bench",V(x,400),1,new TinyEllipse(V(x,390),V(56,18))));
        foreach(var (x,y) in new[]{(250f,240f),(1150f,240f),(250f,840f),(1150f,840f),(1150f,640f)})
            props.Add(new TinyProp("areas/academy/pot_plant",V(x,y),1,new TinyCircle(V(x,y-4),18)));
        foreach(var (x,y) in new[]{(560f,760f),(840f,760f)})props.Add(new TinyProp("shared/props/lamp",V(x,y),1,new TinyCircle(V(x,y-4),12)));
        props.Add(new TinyProp("areas/academy/planter_big",V(330,420),1,new TinyEllipse(V(330,412),V(52,24))));
        props.Add(new TinyProp("areas/academy/planter_big",V(1070,420),1,new TinyEllipse(V(1070,412),V(52,24))));
        props.AddRange(Arch("shared/props/arch_wood",700,915,58));
        return new TinyAreaDefinition
        {
            Id="tamagochi-academy",Title="TAMAGOCHI ACADEMY",Size=V(1400,1000),DefaultSpawn=V(700,700),Base=TinySurface.Floor,Walkable=walk,
            Patches=new[]{
                new TinyPatch(TinySurface.Wood,TinyRect.At(200,190,1000,700),6),
                new TinyPatch(TinySurface.Moss,new TinyEllipse(V(700,420),V(330,120)),10),
                new TinyPatch(TinySurface.Stone,TinyRect.At(600,640,200,260),6)},
            Props=props,
            Gates=new[]{new TinyGate("academy-plaza",V(700,880),46,V(0,1))},
            Arrivals=new[]{new TinyArrival("plaza-academy",V(700,760),V(0,-1))},
            RestSpots=new[]{V(420,820),V(980,820)},
            TamagochiSlots=new[]{V(460,460),V(620,460),V(780,460),V(940,460),V(700,620),V(380,700),V(1020,700)},
            CameraZoom=1,EdgeColour="8a6a4c"
        };
    }
}
