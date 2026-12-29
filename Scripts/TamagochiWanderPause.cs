using System;

namespace Mori;

// A bounded idle interval at a reached Wander goal, never a new activity or speed modifier.
internal sealed class TamagochiWanderPause
{
    private Random? random;
    private double until,nextAllowed,lastNow;
    private bool travelled;
    internal int Stops {get;private set;}
    internal static float Duration(PetState state,double variation)
    {
        var traits=TamagochiPersonalityActivityWeights.Normalize(state.Personality);
        return Math.Clamp(.75f-.45f*traits.Energetic+.20f*traits.Carefree+
            .15f*(1-state.Mood.Snapshot.Arousal)+((float)variation-.5f)*.24f,.20f,1.6f);
    }
    internal static double Interval(PetState state,double variation)=>Math.Clamp(12+4*TamagochiPersonalityActivityWeights.Normalize(state.Personality).Energetic+variation*3,8,19);
    internal bool Step(PetState state,string id,bool nearGoal,double now)
    {
        if(!double.IsFinite(now) || now<0)return false;
        if(random==null){int seed=4867;foreach(char c in id)seed=unchecked(seed*31+c);random=new(seed);}
        if(now<lastNow){until=0;nextAllowed=now+4;travelled=false;}lastNow=now;
        if(!state.CanAct || state.Energy<=25 || state.Fullness<=25){until=0;return false;}
        if(now<until)return true;
        if(!nearGoal){travelled=true;return false;}
        if(!travelled || now<nextAllowed)return false;
        travelled=false;until=now+Duration(state,random.NextDouble());nextAllowed=until+Interval(state,random.NextDouble());Stops++;return true;
    }
}
