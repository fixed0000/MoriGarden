using System;
using System.Linq;
using Mori;

// U.6 deterministic checks of the universal physiology (no engine): one update per context step,
// the published formulas in every state, interval partitions, sleep/rest/wake contracts, carry,
// one-shot physiological events, context ownership, editor rebind and an extra test context.
internal static class TamagochiPhysiologyChecks
{
    private static PetState Normal()=>new(){Energy=60,Fullness=80,Fun=70,Joy=50,SocialNeed=20,CourtshipReadiness=10};
    private static bool Near(float a,float b,float e=1e-4f)=>MathF.Abs(a-b)<=e;
    private static bool Same(PetState a,PetState b,float e=1e-4f)=>Near(a.Energy,b.Energy,e) && Near(a.Fullness,b.Fullness,e) && Near(a.Fun,b.Fun,e) && Near(a.Joy,b.Joy,e) && Near(a.SocialNeed,b.SocialNeed,e) && Near(a.CourtshipReadiness,b.CourtshipReadiness,e);

    internal static void Run(Action<bool,string> check)
    {
        var garden=new TamagochiSimulationContext("garden",TamagochiRestContext.Garden);
        var trip=new TamagochiSimulationContext("expedition/meadow",TamagochiRestContext.Expedition);

        // ---- Exactly one update per context step ----
        var p=Normal();garden.BeginStep();
        bool first=p.Physiology.Step(garden,1),second=p.Physiology.Step(garden,1);
        check(first && !second && p.Physiology.DuplicateRefusals==1 && Near((float)p.Mood.Now,1),"one physiological update per context step; the second call changes nothing (clock 1 s)");
        garden.BeginStep();check(p.Physiology.Step(garden,1) && Near((float)p.Mood.Now,2),"the next context step updates again");

        // ---- Published formulas in every physiological state ----
        float drain=TamagochiPhysiology.AwakeEnergyDrain/(1+Normal().StaminaAbility*.002f);
        var awake=Normal();awake.Physiology.Apply(2,TamagochiPhysiologicalState.Awake);
        check(Near(awake.Energy,60-2*drain) && Near(awake.Fullness,80-2*.035f) && Near(awake.Fun,70-2*.07f) && Near(awake.Joy,50-2*.018f) && Near(awake.CourtshipReadiness,10+2f/72),
            "awake: Energy -0.045/(1+Stamina·0.002), Fullness -0.035, Fun -0.07, Joy -0.018, courtship +1/72 per s");
        var asleep=Normal();asleep.Physiology.Apply(2,TamagochiPhysiologicalState.Sleeping);
        check(Near(asleep.Energy,70) && Near(asleep.Fun,70) && Near(asleep.Fullness,80-2*.035f),"sleep: Energy +5/s, Fun kept, hunger continues");
        var rest=Normal();rest.Physiology.Apply(2,TamagochiPhysiologicalState.Resting);
        check(Near(rest.Energy,60-2*drain+2*.15f) && Near(rest.Fun,70-2*.07f),"calm rest: the published net effect (ordinary awake drain, then +0.15 Energy/s)");
        var zero=new PetState{Energy=0.001f};zero.Physiology.Apply(1,TamagochiPhysiologicalState.Resting);
        check(Near(zero.Energy,.15f),"calm rest keeps the published clamp order (drain to 0, then +0.15)");
        var held=Normal();held.Physiology.Apply(2,TamagochiPhysiologicalState.Held);
        check(Same(held,awake),"held: the awake formulas (no hidden carry fatigue)");
        var legacy=Normal();legacy.Tick(2,true);
        check(Same(legacy,asleep),"PetState.Tick is the same implementation (no second formula)");

        // ---- G.2A: the courtship bloom period on the one CourtshipReadiness scale ----
        var bloom=new PetState{CourtshipReadiness=100};
        check(bloom.CourtshipPhase=="Ready" && bloom.BeginCourtshipBloom() && bloom.CourtshipBlooming && !bloom.BeginCourtshipBloom(),"G.2A: a ready Tamagochi begins one bloom (no second start)");
        bloom.Physiology.Apply(60,TamagochiPhysiologicalState.Awake);
        check(Near(bloom.CourtshipReadiness,80,1e-3f) && bloom.CourtshipBlooming,"G.2A: blooming readiness decays 100→0 over 300 s (−20 in 60 s), no accumulation");
        bloom.Physiology.Apply(60,TamagochiPhysiologicalState.Held);
        check(Near(bloom.CourtshipReadiness,60,1e-3f),"G.2A: the countdown also runs while held");
        bloom.Physiology.Apply(60,TamagochiPhysiologicalState.Sleeping);
        check(Near(bloom.CourtshipReadiness,40,1e-3f),"G.2A: and while sleeping");
        bloom.Physiology.Apply(400,TamagochiPhysiologicalState.Awake);
        check(bloom.CourtshipReadiness==0 && !bloom.CourtshipBlooming && bloom.CourtshipPhase=="Accumulating","G.2A: at 0 the period ends without an egg (back to accumulation)");
        bloom.Physiology.Apply(72,TamagochiPhysiologicalState.Awake);
        check(Near(bloom.CourtshipReadiness,1,1e-3f),"G.2A: accumulation restarts at +1/72 per s");
        var split=new PetState{CourtshipReadiness=100};split.BeginCourtshipBloom();
        for(int i=0;i<300;i++)split.Physiology.Apply(.5f,TamagochiPhysiologicalState.Awake);
        check(Near(split.CourtshipReadiness,50,1e-2f),"G.2A: the decay does not depend on the frame partition");
        var spent=new PetState{CourtshipReadiness=100};spent.BeginCourtshipBloom();spent.ResetCourtshipReadiness("egg laid");
        check(!spent.CourtshipBlooming && spent.CourtshipReadiness==0,"G.2A: an egg spends the readiness and ends the bloom");
        var eggState=new PetState{IsEgg=true,CourtshipReadiness=100};
        check(!eggState.BeginCourtshipBloom() && eggState.CourtshipPhase=="Not eligible","G.2A: an egg (or cocoon) never blooms");
        var old=new PetState{CourtshipReadiness=100,BloomRemaining=90};old.Validate();
        check(old.CourtshipBlooming && Near(old.CourtshipReadiness,30,1e-3f) && old.BloomRemaining==0,"G.2A: a legacy 90 s bloom migrates to blooming at 30");
        var stale=new PetState{CourtshipReadiness=0,CourtshipBlooming=true};stale.Validate();
        check(!stale.CourtshipBlooming,"G.2A: a bloom with no readiness left is not restored");
        var partial=new PetState{CourtshipReadiness=40,BloomRemaining=200};partial.Validate();
        check(!partial.CourtshipBlooming && Near(partial.CourtshipReadiness,40) && partial.BloomRemaining==0,"G.2A: a legacy timer without full readiness is dropped (no bloom invented)");

        // ---- Interval partitions (no dependence on the number of calls) ----
        PetState Partitioned(int parts,TamagochiPhysiologicalState state)
        {var x=Normal();for(int i=0;i<parts;i++)x.Physiology.Apply(6f/parts,state);return x;}
        foreach(var state in new[]{TamagochiPhysiologicalState.Awake,TamagochiPhysiologicalState.Sleeping,TamagochiPhysiologicalState.Resting})
            check(Same(Partitioned(1,state),Partitioned(60,state),2e-3f) && Same(Partitioned(3,state),Partitioned(360,state),2e-3f),$"{state}: 6 s give the same result in 1, 3, 60 or 360 steps");

        // ---- Classification independent of the role ----
        var a=new PetState{Energy=12,Fullness=20,Fun=40,SocialNeed=80};var b=new PetState{Energy=12,Fullness=20,Fun=40,SocialNeed=80,Name="Resident"};
        var c=new PetState{Energy=12,Fullness=20,Fun=40,SocialNeed=80,Name="Companion"};
        string Sig(PetState x)=>string.Join(",",x.Needs.Evaluate().Priorities.Select(n=>n.Need+":"+n.Level));
        check(Sig(a)==Sig(b) && Sig(b)==Sig(c) && TamagochiRestPolicy.CriticalFatigue(a) && TamagochiRestPolicy.CriticalHunger(a),"identical meters: identical need levels and critical hunger/fatigue for any role");
        var h=new PetState{Energy=20};h.Needs.Evaluate();h.Energy=27;
        check(h.Needs.Evaluate().Priorities[(int)TamagochiNeed.Fatigue].Level==NeedUrgency.Critical,"hysteresis: critical fatigue holds until Energy recovers past the 5-point band");
        h.Energy=31;check(h.Needs.Evaluate().Priorities[(int)TamagochiNeed.Fatigue].Level==NeedUrgency.High,"hysteresis: leaves critical beyond the band");

        // ---- Shared rest policy: explicit context parameters ----
        check(TamagochiDailyRhythmScorer.RestEligibility(57,null).Reason=="Ordinary fatigue: Energy < 58" && !TamagochiDailyRhythmScorer.RestEligibility(76,null).Allowed &&
              TamagochiDailyRhythmScorer.RestEligibility(70,null).Reason=="Ordinary daytime threshold: Energy must be < 58","garden readiness keeps its published thresholds and reasons");
        check(TamagochiRestPolicy.SleepReadiness(39,TamagochiRestContext.Expedition).Allowed && TamagochiRestPolicy.SleepReadiness(40,TamagochiRestContext.Expedition).Reason=="Not tired enough to sleep" &&
              Near(TamagochiRestPolicy.SleepNeed(30,TamagochiRestContext.Expedition),2),"expedition readiness keeps Energy < 40 and its need factor (40-Energy)/5");

        // ---- Sleep and rest contract ----
        var s=Normal();var bed=new object();
        s.RestCycle.Enter(bed,TamagochiRestKind.Sleep,TamagochiRestPhase.Approaching,"bed");
        check(s.Physiology.Resolve()==TamagochiPhysiologicalState.Awake,"approaching a bed is still awake");
        s.RestCycle.Progress(bed,TamagochiRestPhase.Preparing);check(s.Physiology.Resolve()==TamagochiPhysiologicalState.Awake,"preparing to sleep is still awake");
        s.RestCycle.Progress(bed,TamagochiRestPhase.Sleeping);check(s.Physiology.Resolve()==TamagochiPhysiologicalState.Sleeping,"actual sleep is the sleep state");
        check(!s.RestCycle.Progress(new object(),TamagochiRestPhase.Finished),"another executor cannot change the phase");
        check(!s.RestCycle.Enter(new object(),TamagochiRestKind.CalmRest,TamagochiRestPhase.Resting) &&
            s.RestCycle.IsSleeping(bed),"a second rest executor cannot replace the sleeping owner");
        int before=s.Mood.ActiveReactions.Count;
        s.RestCycle.Wake(bed,TamagochiWakeCause.Natural);
        check(s.RestCycle.Phase==TamagochiRestPhase.Rising && s.Physiology.Resolve()==TamagochiPhysiologicalState.Awake && s.Mood.ActiveReactions.Count==before && s.RestCycle.NaturalWakes==1,
            "natural wake: rising is awake, no unpleasant event");
        s.RestCycle.Finish(bed);check(!s.RestCycle.Active,"finishing after the rising releases the rest");
        var sky=Normal();var leisure=new object();sky.RestCycle.Enter(leisure,TamagochiRestKind.SkyWatch,TamagochiRestPhase.Resting,"sky");
        check(sky.Physiology.Resolve()==TamagochiPhysiologicalState.Awake,"watching the sky while lying is not sleep and not calm rest");
        sky.RestCycle.Enter(leisure,TamagochiRestKind.SharedRest,TamagochiRestPhase.Resting);check(sky.Physiology.Resolve()==TamagochiPhysiologicalState.Awake,"resting next to another Tamagochi is awake");
        sky.RestCycle.Enter(leisure,TamagochiRestKind.CalmRest,TamagochiRestPhase.Resting);check(sky.Physiology.Resolve()==TamagochiPhysiologicalState.Resting,"calm rest is the resting state");

        // Loss of support and pickup raise WakeDisturbed once, through the contract.
        var f=Normal();f.RestCycle.Enter(bed,TamagochiRestKind.Sleep,TamagochiRestPhase.Sleeping);
        check(f.RestCycle.Wake(bed,TamagochiWakeCause.LostSupport,rising:false) && f.RestCycle.DisturbedWakes==1 && f.Mood.ActiveReactions.Count(r=>r.Source.StartsWith("WakeDisturbed"))==1,"loss of support: one WakeDisturbed");
        check(!f.RestCycle.Wake(bed,TamagochiWakeCause.LostSupport,rising:false) && f.Mood.ActiveReactions.Count(r=>r.Source.StartsWith("WakeDisturbed"))==1,"a repeated wake call is not a second disturbance");

        // ---- Carry contract ----
        var k=Normal();int cancelled=0;var player=new object();var nap=new object();
        k.RestCycle.Enter(nap,TamagochiRestKind.IslandNap,TamagochiRestPhase.Sleeping,"island");
        check(k.Carry.PickUp(player,"Player",()=>cancelled++) && cancelled==1 && k.Carry.WokeOnPickup && !k.RestCycle.Active && k.Physiology.Resolve()==TamagochiPhysiologicalState.Held,
            "pickup: previous action cancelled once, sleep ended, Held");
        check(k.Mood.ActiveReactions.Count(r=>r.Source=="WakeDisturbed:picked-up")==1,"pickup of a sleeping Tamagochi: one WakeDisturbed");
        check(!k.Carry.PickUp(player,"Player",()=>cancelled++) && cancelled==1 && k.Carry.Pickups==1,"the same carrier again (area move): no second reaction, no reset");
        garden.BeginStep();k.Physiology.Step(garden,3);check(Near((float)k.Carry.HeldSeconds,3),"held time advances with the physiological step");
        k.Carry.Release(player,"set down");check(!k.Carry.Held && k.Physiology.Resolve()==TamagochiPhysiologicalState.Awake && k.Carry.LastSetDown=="set down","release returns autonomy");
        k.Carry.Settled();
        for(int i=0;i<71;i++){garden.BeginStep();k.Physiology.Step(garden,1f/60);}
        check(k.Carry.Recovering,"set-down recovery lasts through frame 71");
        garden.BeginStep();k.Physiology.Step(garden,1f/60);
        check(!k.Carry.Recovering,"set-down recovery completes on frame 72");
        k.Carry.Settled();
        check(k.Carry.PickUp(player,"Player") && !k.Carry.Recovering,"pickup can interrupt set-down recovery");
        bool holding=true;var adapter=Normal();adapter.Carry.PickUp(player,"Player",null,()=>holding);holding=false;adapter.Carry.Release(player,"set down");
        check(adapter.Carry.Phase==TamagochiCarryPhase.None && adapter.Carry.LastSetDown=="set down","the carrier's release works after its adapter dropped the hold flag");
        bool attached=true;var lost=Normal();lost.Carry.PickUp(player,"Player",null,()=>attached);attached=false;
        check(!lost.Carry.Held && lost.Carry.Phase!=TamagochiCarryPhase.None,"reading an ended attachment changes nothing (diagnostics are read-only)");
        garden.BeginStep();lost.Physiology.Step(garden,.1f);check(lost.Carry.Phase==TamagochiCarryPhase.None,"an ended attachment is released on the next step");

        // ---- One-shot and continuous physiological events ----
        var e=Normal();e.EnjoyPlay(3,"ball hit","pass-1");e.EnjoyPlay(3,"ball hit","pass-1");
        check(Near(e.Fun,73),"a repeated callback of the same completed event is applied once");
        e.EnjoyPlay(3,"ball hit","pass-2");check(Near(e.Fun,76),"several legal events of one action all count");
        e.EnjoyPlay(1.4f*.5f,"blocks");e.EnjoyPlay(1.4f*.5f,"blocks");check(Near(e.Fun,77.4f),"continuous play integrates its real interval");
        var meal=Normal();meal.FeedBite(false);meal.FeedBite(false);check(Near(meal.Fullness,92),"partial meal: each actual bite counts (+6)");
        var u1=Normal();var u2=Normal();u1.Upset(TamagochiUpset.Thrown);u2.Upset(TamagochiUpset.Thrown);check(Same(u1,u2) && Near(u1.Joy,46),"the same throw has the same rule for every Tamagochi");
        var sport=new PetState{Energy=50};sport.SpendEnergy(8,"karate result");check(Near(sport.Energy,42) && sport.Physiology.LastEvent.Contains("karate"),"competition results keep their explicit Energy cost and are recorded");

        // ---- Context ownership and transitions ----
        var t=Normal();t.Physiology.Enter(trip,()=>true);garden.BeginStep();trip.BeginStep();
        check(!t.Physiology.Step(garden,1) && t.Physiology.ForeignRefusals==1 && t.Physiology.Step(trip,1),"during an expedition only the trip updates the Tamagochi (no garden double update)");
        bool tripActive=true;var u=Normal();u.Physiology.Enter(trip,()=>tripActive);tripActive=false;garden.BeginStep();
        check(u.Physiology.Step(garden,1) && u.Physiology.ActiveContext=="garden","a finished trip releases the Tamagochi back to the garden");

        // ---- Editor rebind ----
        var sleeper=Normal();sleeper.Physiology.Enter(trip,()=>true);sleeper.RestCycle.Enter(bed,TamagochiRestKind.Sleep,TamagochiRestPhase.Sleeping,"trip bed");
        var edited=new PetState{Energy=33,Fullness=44,Fun=55};edited.KeepCurrentRuntimeFrom(sleeper);trip.BeginStep();
        check(edited.Physiology.ActiveContext==trip.Name && edited.RestCycle.IsSleeping(bed) && Near(edited.Energy,33) && Near(edited.Fullness,44),
            "rebind during sleep keeps the context and the sleep phase; the editor's meters stay");
        check(!sleeper.Physiology.Step(trip,1) && edited.Physiology.Step(trip,1) && Near(edited.Energy,38),"the replaced PetState never updates again; the successor sleeps on (+5)");
        var carried=Normal();carried.Carry.PickUp(player,"Player");var editedCarry=new PetState{Energy=20};editedCarry.KeepCurrentRuntimeFrom(carried);
        check(editedCarry.Carry.HeldBy(player) && editedCarry.Physiology.Resolve()==TamagochiPhysiologicalState.Held && !editedCarry.Carry.PickUp(player,"Player"),
            "rebind during carry keeps the same carry (no second pickup reaction)");

        // ---- Several Tamagochi are independent ----
        var one=Normal();var two=Normal();garden.BeginStep();one.Physiology.Step(garden,1);two.Physiology.Step(garden,1);
        check(Same(one,two) && one.Physiology.DuplicateRefusals==0 && two.Physiology.DuplicateRefusals==0,"the same context step updates each Tamagochi once");

        // ---- Extensibility: a new context only states its parameters ----
        var lake=new TamagochiSimulationContext("test-lake",new TamagochiRestContext("test-lake",50,null,0,false,"Lake: not tired"));
        var l=Normal();l.Physiology.Enter(lake,()=>true);var lakeBed=new object();l.RestCycle.Enter(lakeBed,TamagochiRestKind.Sleep,TamagochiRestPhase.Sleeping,"lake shore");
        lake.BeginStep();l.Physiology.Step(lake,2);var reference=Normal();reference.Physiology.Apply(2,TamagochiPhysiologicalState.Sleeping);
        check(Same(l,reference) && TamagochiRestPolicy.SleepReadiness(45,lake.Rest).Allowed && TamagochiRestPolicy.SleepReadiness(55,lake.Rest).Reason=="Lake: not tired",
            "a new test context uses the shared physiology, sleep and readiness with its own parameters only");
    }
}
