using System;
using System.Collections.Generic;
using Godot;

namespace Mori;

// A short swim in the garden pond, offered as a variant of the existing Leisure permission.
// Shared by Mori and the residents; runtime only, never saved. Non-swimmers never choose it.
internal sealed class TamagochiSwimOuting
{
    private static readonly Vector3 Island=new(-13.2f,0,-10.8f);
    private readonly List<Vector3> waypoints=new(6);
    private int index;
    private bool trained;
    private TamagochiIndividualAction? individual;
    private TamagochiAction? action;
    private bool earlyExit,interruptionRequested;
    internal bool Active { get; private set; }
    internal bool Leaving { get; private set; }
    internal float Elapsed { get; private set; }
    internal float Duration { get; private set; }
    internal int Waypoints => waypoints.Count;
    internal string LastEnd { get; private set; }="";

    // 0 = just learned to swim (Swim 100), 1 = experienced (Swim 600+).
    internal static float Skill(PetState state) => Mathf.Clamp((state.Swim-100)/500f,0,1);

    // A fixed reference outing makes the advantage measurable in world seconds.
    // The actual outing still uses its existing skill-dependent route and duration.
    private static TamagochiOption Option(PetState state)
    {
        bool available=TamagochiTraversalProfile.CanSwim(state) && state.Energy>=45 && state.Fullness>=25;
        float seconds=TamagochiTraversalProfile.WaterTravelSeconds(8,TamagochiTraversalProfile.FreeSwimPace(state));
        return new("Swim outing",null,available ? TamagochiFeasibility.Routine : TamagochiFeasibility.Unavailable,
            available ? "Can swim and needs allow an outing" : "Swimming capability or needs",seconds,Effort:seconds);
    }

    private static TamagochiDecisionFactors Factors(PetState state,TamagochiOption option)
    {
        var traits=TamagochiPersonalityActivityWeights.Normalize(state.Personality);
        // Approximately 18 s at acquisition, 6 s for the faster reference swim.
        float saving=Mathf.Clamp((18-option.DurationSeconds)/12,0,1);
        float baseline=.06f+.16f*saving;
        float personality=baseline*Mathf.Clamp(1+.4f*traits.Energetic+.3f*traits.Curious+
            .3f*traits.Carefree-.1f*traits.Solitude,.4f,1.9f);
        float current=personality*Mathf.Lerp(.6f,1.15f,Mathf.Clamp(state.Joy/100,0,1));
        float final=current*Mathf.Clamp(1+state.ActivityHabits.EffectiveBias(TamagochiActivity.Leisure,state.History.Seconds)*2,.5f,1.6f);
        return new(baseline,current-personality,personality-baseline,Habit:final-current);
    }

    internal static float Chance(PetState state)
    {
        var option=Option(state);
        var factors=Factors(state,option);
        return Probability(option,factors);
    }

    private static float Probability(TamagochiOption option,TamagochiDecisionFactors factors) =>
        TamagochiDecisionEngine.Probability(option,factors.Baseline+factors.Need+factors.Personality+factors.Habit,0,.45f);

    internal bool TryStart(PetState state,Func<float> random,bool force=false,TamagochiIndividualAction? binding=null)
    {
        if(Active || !TamagochiTraversalProfile.CanSwim(state))return false;
        var option=Option(state);
        var factors=Factors(state,option);
        float chance=Probability(option,factors);
        if(!force && !TamagochiDecisionEngine.PassesProbability(random(),chance))return false;
        var decision=!force ? TamagochiDecisionEngine.ProbabilityDecision(
            "Swim outing",option,factors,chance,true,"Voluntary roll passed") : null;
        if(!force && binding!=null)
        {
            individual=binding;
            action=binding.Plan(nameof(TamagochiSwimOuting),"Swim outing","Main pond",TamagochiActivity.Leisure,
                ActivityInterruptibility.Atomic,"Voluntary swim",(outcome,reason)=>
                {
                    if(outcome==TamagochiActionOutcome.Interrupted)interruptionRequested=true;
                    else End(reason);
                },decision!.Decision);
            if(action==null)return false;
        }
        float skill=Skill(state);
        Duration=Mathf.Lerp(7,26,skill)*(.8f+.4f*random());
        waypoints.Clear();
        int count=2+Mathf.RoundToInt(skill*3);
        for (int tries=0;tries<60 && waypoints.Count<count;tries++)
        {
            // Experienced swimmers range over more of the pond; beginners stay nearer the outlet side.
            float reach=Mathf.Lerp(4.5f,GardenArt.PondRadius-2.2f,skill);
            float angle=random()*Mathf.Tau;
            var point=GardenArt.Pond+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*Mathf.Lerp(2.5f,reach,random());
            if (!OpenWater(point)) continue;
            if (waypoints.Count>0 && waypoints[^1].DistanceTo(point)<2.2f) continue;
            waypoints.Add(point);
        }
        if (waypoints.Count==0)
        {individual?.End(action,TamagochiActionOutcome.StartFailed,"No safe swim waypoints");action=null;return false;}
        Active=true;Leaving=false;Elapsed=0;index=0;trained=earlyExit=interruptionRequested=false;LastEnd="";
        if(action!=null)individual!.Confirm(action,TamagochiActionPhase.Approaching);
        if(decision!=null)state.RecordGardenDecision(GardenDecisionStage.Swim,decision);
        return true;
    }

    // Open pond water away from the island and the mountain rocks standing in the pond.
    internal static bool OpenWater(Vector3 point)
    {
        if (!GardenArt.IsPondWater(point) || point.DistanceTo(Island)<4.2f) return false;
        if ((point-GardenArt.Pond).Length()>GardenArt.PondRadius-1.6f) return false;
        foreach (var (center,size) in GardenArt.Ledges)
            if (Mathf.Abs(point.X-center.X)<size.X*.5f+1.4f && Mathf.Abs(point.Z-center.Z)<size.Z*.5f+1.4f) return false;
        return true;
    }

    // Where to swim now. Once the time is up, or a need becomes pressing, the target is the
    // existing safe outlet (TamagochiMotion then follows its shore-exit path).
    internal Vector3 Target(Vector3 at,bool inWater,PetState state,float dt)
    {
        if (inWater)
        {
            Elapsed+=dt;
            if(!Leaving)individual?.Progress(action,TamagochiActionPhase.Executing,"Swimming");
        }
        if (!Leaving && (interruptionRequested || Elapsed>=Duration || !TamagochiTraversalProfile.CanSwim(state) || state.Energy<25 || state.Fullness<15)) Leave(state);
        if (Leaving || waypoints.Count==0) { Leave(state); return GardenArt.SwimExit; }
        var goal=waypoints[index];
        if (new Vector2(at.X-goal.X,at.Z-goal.Z).Length()<.6f) index=(index+1)%waypoints.Count;
        return waypoints[index];
    }

    internal void Leave(PetState state)
    {
        if (!Active || Leaving) return;
        Leaving=true;
        earlyExit=Elapsed<Duration;
        individual?.Progress(action,TamagochiActionPhase.Recovering,"Returning to shore",ActivityInterruptibility.Atomic);
        if (!trained && Elapsed>1 && TamagochiTraversalProfile.CanSwim(state)) { trained=true; state.TrainProgress("Swim",4); }
    }

    internal bool Finished(Vector3 at,bool inWater) =>
        Active && Leaving && !inWater && new Vector2(at.X-GardenArt.SwimExit.X,at.Z-GardenArt.SwimExit.Z).Length()<.6f;

    internal void ArrivedOnShore()=>End("returned to the shore",earlyExit ? TamagochiActionOutcome.Interrupted : TamagochiActionOutcome.Success);
    internal void End(string reason,TamagochiActionOutcome result=TamagochiActionOutcome.Cancelled)
    {
        if(!Active)return;
        Active=Leaving=false;LastEnd=reason;
        individual?.End(action,result,reason);action=null;
    }
}
