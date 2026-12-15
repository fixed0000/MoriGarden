using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// U.8.1: the autonomy loop of one Chao, one instance per Chao. It owns the autonomous executors and
// their timers; the owner passes everything else in ChaoAutonomyContext each frame. There is no
// "Mori" or "resident" branch in here: differences come from the context.
//
// The order of steps is EXACTLY the resident's order before U.8.1 (GardenEgg.AdvanceChao), line for
// line; the canonical order of the U.8.0 audit (§7) comes only in U.8.2–U.8.3. Places where Mori's loop
// still differs are marked "// U.8.3" with the row of the U.8.0 table.
internal sealed class ChaoAutonomyExecutor
{
    // Construction order matters: ChaoPillarVisit and ChaoLeisure draw GD.Randf in their field
    // initializers (perch rest and decideIn, leisure delay). This is the order GardenEgg created them in.
    internal readonly ChaoInterests Interests=new();
    internal readonly ChaoPillarVisit Perch=new();
    internal readonly ChaoWander Wander=new();
    internal readonly ChaoSwimOuting SwimOuting=new();
    internal readonly ChaoWanderPause WanderPause=new();
    internal readonly ChaoLeisure Leisure=new();
    internal readonly ChaoRest Rest=new();
    internal readonly IslandNap IslandNap=new();
    internal readonly FruitReaction FruitReaction=new();
    internal readonly ChaoRising Rising=new();
    internal readonly ChaoTouch Touch=new();

    // Loop timers. roam: time to the next wander decision (also the wobble clock of a flight);
    // gait: walk-cycle phase; callRemaining/callTarget: an answered player call.
    internal float Roam, Gait, SleepDelay=14, CallRemaining, PetAnimation, NapRemaining, SwimBeat;
    internal Vector3 CallTarget, WanderTarget;
    internal bool LeapAfterRising;

    // Step 1–9 of the frame: physiology, distress, perch clock, rising, touch, toys, recovery,
    // displaced rest. True: the frame ends here (the owner returns "no change").
    internal bool StepFrame(in ChaoAutonomyContext c,float dt,out bool inWater)
    {
        var state=c.State;var visual=c.Visual;var motion=c.Motion;var body=c.Owner;
        inWater=false;
        if (c.Reserved || c.Courtship?.IsPaired(body)==true) { c.StepPhysiology(dt); return true; }
        c.StepPhysiology(dt);
        if (!state.CanAct || c.Distress.HoldPose(visual,state,dt)) return true;
        Perch.Tick(body,motion,dt);
        inWater=motion.IsSwimmingAt(body.Position);
        if (Rising.Active)
        {
            if (LeapAfterRising && !Rest.KeepSupport(body, motion, state, visual, dt, sleeping:false))
            {
                LeapAfterRising=false;
                Rising.Cancel();
                Rest.Cancel(ChaoActionOutcome.Interrupted,"Rising interrupted by loss of support");
                return true;
            }
            Rising.Step(visual,dt);
            if(!Rising.Active)Rest.FinishWake();
            if (!Rising.Active && LeapAfterRising) { LeapAfterRising=false; motion.LeapFromBed(body,state); }
            return true;
        }
        if (Touch.Step(visual,dt)) return true;
        if (c.Toys.Any(item=>item.PlayPose(body,visual))) return true;
        if (!inWater && motion.Recover(visual,dt)) return true;
        if (PetAnimation>0)
        {
            PetAnimation=Mathf.Max(0,PetAnimation-dt);
            visual.Rotation=new(0,0,Mathf.Sin(PetAnimation*22)*.10f);
            return true;
        }
        if (Rest.StepDisplaced(body, motion, state, visual, dt)) return true;
        return false;
    }

}
