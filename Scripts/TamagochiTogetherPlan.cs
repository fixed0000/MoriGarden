using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// What three to six Pets do in a circle: a ring dance, a train, a word whispered from ear to ear, a wave that goes round,
// and lying with their heads together to look at the sky.
public enum TogetherKind { RingDance,Train,Whispers,WaveRound,SkyGazing }

// The rules without the engine: who may come, what is chosen, where everybody stands at a moment. Nothing here is saved,
// and the choice draws from a hash of its own, so no other decision of the garden moves.
internal static class TamagochiTogetherPlan
{
    internal const int Fewest=3,Most=6;
    internal const float InviteRange=4.2f,Pause=240,FirstPause=100,Wish=.45f,MinimumEnergy=45,Gathering=18,Closing=1.4f;
    internal static bool Ready(PetState p)=>p.CanAct && p.SocialNeed>=20 && p.Energy>=MinimumEnergy && p.Fun<95 && !TamagochiCompanionWalkPolicy.Critical(p);
    // One who likes to be alone comes only now and then.
    internal static bool Comes(string id,PetState p,int gathering)=>Ready(p) && Hash("comes|"+id+"|"+gathering)>=Math.Clamp((p.Personality?.Solitude ?? 0)/100f*.85f,0,.85f);
    internal static float Seconds(TogetherKind kind,int count)=>kind switch{TogetherKind.RingDance=>16,TogetherKind.Train=>17,TogetherKind.Whispers=>count*1.7f+3.4f,TogetherKind.WaveRound=>11,_=>22};
    // The circle keeps bodies at least .36 m apart; those who lie need more, with their heads towards the middle.
    internal static float Radius(TogetherKind kind,int count)=>kind switch
    {
        TogetherKind.Train=>.95f,TogetherKind.SkyGazing=>.30f+.16f/MathF.Sin(MathF.PI/count),TogetherKind.WaveRound=>.25f/MathF.Sin(MathF.PI/count),TogetherKind.RingDance=>.183f/MathF.Sin(MathF.PI/count),_=>.20f/MathF.Sin(MathF.PI/count)
    };
    internal static float Clear(TogetherKind kind,int count)=>Radius(kind,count)+.72f;
    internal const float Wagon=.315f,DanceSpeed=.34f,TrainSpeed=.44f;
    // Where number `index` is at second `t` of the game: the angle on the circle and the distance from its middle.
    internal static (float Angle,float Radius) Place(TogetherKind kind,int count,int index,float t)
    {
        float radius=Radius(kind,count),whole=Seconds(kind,count);
        if(kind==TogetherKind.Train)return (-index*Wagon/radius+Travelled(t,whole)*TrainSpeed/radius,radius);
        float angle=index*MathF.Tau/count;
        if(kind==TogetherKind.RingDance)
        {
            // Six seconds one way, six the other, then together to the middle and out again.
            float there=Smooth(t,0,.6f,5.4f,6),back=Smooth(t,6.4f,7,11.8f,12.4f);angle+=(there-back)*DanceSpeed/radius;
            float step=t>12.4f ? MathF.Sin((t-12.4f)/(whole-12.4f)*MathF.Tau-MathF.PI/2)*.5f+.5f : 0;radius+=.02f*step;
        }
        return (angle,radius);
    }
    // Seconds travelled at full speed when it starts and stops softly.
    private static float Travelled(float t,float whole)=>Smooth(t,0,1,whole-1.2f,whole);
    private static float Smooth(float t,float from,float full,float slow,float end)
    {
        if(t<=from)return 0;float way=0,a=full-from,b=end-slow;
        float up=Math.Min(t,full)-from;way+=up*up/(2*a);if(t>full)way+=Math.Min(t,slow)-full;if(t>slow){float down=Math.Min(t,end)-slow;way+=down-down*down/(2*b);}return way;
    }
    internal static IReadOnlyList<(TogetherKind Kind,float Weight)> Weights(IReadOnlyList<PetState> pets,bool dark,bool wet)
    {
        float Mean(Func<NormalizedTamagochiPersonality,float> of)=>pets.Average(p=>of(TamagochiPersonalityActivityWeights.Normalize(p.Personality)));
        float energetic=Mean(v=>v.Energetic),chatty=Mean(v=>v.Chatty),carefree=Mean(v=>v.Carefree),energy=pets.Average(p=>p.Energy)/100;
        float W(float value)=>Math.Clamp(value,.05f,4);
        return new[]
        {
            (TogetherKind.RingDance,W((dark ? .4f : 1f)+.6f*energetic+.4f*energy)),
            (TogetherKind.Train,W((dark ? .2f : .9f)+.9f*energetic)),
            (TogetherKind.Whispers,W(.8f+.9f*chatty-.3f*energetic)),
            (TogetherKind.WaveRound,W((dark ? .2f : .7f)+.5f*energetic)),
            (TogetherKind.SkyGazing,wet ? 0 : W((dark ? 2.4f : .5f)+.5f*carefree-.4f*energetic+.6f*(1-energy)))
        };
    }
    internal static TogetherKind Choose(IReadOnlyList<PetState> pets,bool dark,bool wet,int gathering,TogetherKind? last=null)
    {
        var offered=Weights(pets,dark,wet).Where(w=>w.Weight>0 && w.Kind!=last).ToArray();float at=Hash("kind|"+gathering+"|"+pets.Count)*offered.Sum(w=>w.Weight);
        foreach(var (kind,weight) in offered){at-=weight;if(at<=0)return kind;}return offered[^1].Kind;
    }
    internal static float Hash(string text)
    {
        uint hash=2166136261;foreach(char c in text)hash=(hash^c)*16777619;hash^=hash>>15;hash*=2246822519;hash^=hash>>13;hash*=3266489917;hash^=hash>>16;return hash/(float)uint.MaxValue;
    }
}
