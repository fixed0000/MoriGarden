using System;
using System.Collections.Generic;
using Godot;

namespace Mori;

// A short swim in the garden pond, offered as a variant of the existing Leisure permission.
// Shared by Mori and the residents; runtime only, never saved. Non-swimmers never choose it.
internal sealed class ChaoSwimOuting
{
    private static readonly Vector3 Island=new(-13.2f,0,-10.8f);
    private readonly List<Vector3> waypoints=new(6);
    private int index;
    private bool trained;
    internal bool Active { get; private set; }
    internal bool Leaving { get; private set; }
    internal float Elapsed { get; private set; }
    internal float Duration { get; private set; }
    internal int Waypoints => waypoints.Count;
    internal string LastEnd { get; private set; }="";

    // 0 = just learned to swim (Swim 100), 1 = experienced (Swim 600+).
    internal static float Skill(PetState state) => Mathf.Clamp((state.Swim-100)/500f,0,1);

    // Chance to choose a swim when the Chao picks its next stroll: skill, character, mood, needs
    // and the Leisure habit all count, so Chao differ in how often they swim.
    internal static float Chance(PetState state)
    {
        if (!ChaoTraversalProfile.CanSwim(state) || state.Energy<45 || state.Fullness<25) return 0;
        float chance=.06f+.16f*Skill(state);
        if (state.Personality is {} p)
            chance*=Mathf.Clamp(1+p.Energetic*.004f+p.Curious*.003f+p.Carefree*.003f-p.Solitude*.001f,.4f,1.9f);
        chance*=Mathf.Lerp(.6f,1.15f,Mathf.Clamp(state.Joy/100f,0,1));
        chance*=Mathf.Clamp(1+state.ActivityHabits.EffectiveBias(ChaoActivity.Leisure,state.History.Seconds)*2,.5f,1.6f);
        return Mathf.Clamp(chance,0,.45f);
    }

    internal bool TryStart(PetState state,Func<float> random,bool force=false)
    {
        if (Active || !ChaoTraversalProfile.CanSwim(state) || !force && random()>=Chance(state)) return false;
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
        if (waypoints.Count==0) return false;
        Active=true;Leaving=false;Elapsed=0;index=0;trained=false;LastEnd="";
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
    // existing safe outlet (ChaoMotion then follows its shore-exit path).
    internal Vector3 Target(Vector3 at,bool inWater,PetState state,float dt)
    {
        if (inWater) Elapsed+=dt;
        if (!Leaving && (Elapsed>=Duration || state.Energy<25 || state.Fullness<15)) Leave(state);
        if (Leaving || waypoints.Count==0) { Leave(state); return GardenArt.SwimExit; }
        var goal=waypoints[index];
        if (new Vector2(at.X-goal.X,at.Z-goal.Z).Length()<.6f) index=(index+1)%waypoints.Count;
        return waypoints[index];
    }

    internal void Leave(PetState state)
    {
        if (!Active || Leaving) return;
        Leaving=true;
        if (!trained && Elapsed>1 && ChaoTraversalProfile.CanSwim(state)) { trained=true; state.TrainProgress("Swim",4); }
    }

    internal bool Finished(Vector3 at,bool inWater) =>
        Active && Leaving && !inWater && new Vector2(at.X-GardenArt.SwimExit.X,at.Z-GardenArt.SwimExit.Z).Length()<.6f;

    internal void End(string reason) { if (!Active) return; Active=Leaving=false; LastEnd=reason; }
}
