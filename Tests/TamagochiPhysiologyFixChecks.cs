using System;
using System.Linq;
using Mori;

// U.6 FIX deterministic checks: the shared impact contract (throw contacts, rock bumps, hard landings,
// throws), expedition sleep readiness on the TamagochiNeeds Fatigue scale with hysteresis, and the
// critical-hunger expedition choice.
internal static class TamagochiPhysiologyFixChecks
{
    private static PetState Normal()=>new(){Energy=60,Fullness=80,Fun=70,Joy=50,SocialNeed=20,Bond=20};
    private static bool Near(float a,float b,float e=1e-4f)=>MathF.Abs(a-b)<=e;

    internal static void Run(Action<bool,string> check)
    {
        // ---- Impact contract: one reaction per episode, cooldown, egg and hatched ----
        var tamagochi=Normal();var impact=new TamagochiImpact();
        impact.BeginFlight();
        var first=impact.Contact(tamagochi,true,false,3,TamagochiImpactSurface.Stone);
        var again=impact.Contact(tamagochi,true,false,3,TamagochiImpactSurface.Stone);
        check(first==TamagochiImpactOutcome.Upset && again==TamagochiImpactOutcome.None && Near(tamagochi.Joy,42) && Near(impact.ShowSeconds,12) && impact.Upsets==1,
            "rock bump: one upset per flight (Joy -8 once), 12 s display");
        check(impact.Contact(tamagochi,true,false,3,TamagochiImpactSurface.Ground)==TamagochiImpactOutcome.None && Near(tamagochi.Joy,42),"a contact with ordinary ground is no upset");
        impact.FlightEnded();impact.BeginFlight();impact.Advance(1);
        check(impact.Contact(tamagochi,true,false,3,TamagochiImpactSurface.Stone)==TamagochiImpactOutcome.None && Near(tamagochi.Joy,42),"cooldown: a new flight bumps again only after the display fell below 10 s");
        impact.Advance(1.5f);
        check(impact.Contact(tamagochi,true,false,3,TamagochiImpactSurface.Stone)==TamagochiImpactOutcome.Upset && Near(tamagochi.Joy,34) && Near(impact.ShowSeconds,12),"after the cooldown (display < 10 s) the next flight's bump counts");

        var eggImpact=new TamagochiImpact();var egg=Normal();
        check(eggImpact.Contact(egg,false,false,3,TamagochiImpactSurface.Stone)==TamagochiImpactOutcome.Crack && Near(egg.Joy,50) && eggImpact.ShowSeconds==0,"an egg on a rock cracks, no upset");
        check(eggImpact.Contact(egg,false,true,1.6f,TamagochiImpactSurface.Ground)==TamagochiImpactOutcome.Hatch && eggImpact.Contact(egg,false,true,1.4f,TamagochiImpactSurface.Ground)==TamagochiImpactOutcome.None,
            "a thrown egg hatches from an impact of at least 1.5 m/s along the normal");
        check(eggImpact.Contact(egg,false,false,9,TamagochiImpactSurface.Ground)==TamagochiImpactOutcome.None,"a dropped (not thrown) egg does not hatch from the impact");

        var land=Normal();var landing=new TamagochiImpact();
        check(!landing.Landing(land,false) && Near(land.Joy,50),"an ordinary landing is nothing");
        check(landing.Landing(land,true) && Near(land.Joy,45) && Near(landing.ShowSeconds,9) && land.Mood.ActiveReactions.Count(r=>r.Source.Contains("hard-landing"))==1,
            "hard landing: one HardLanding upset (Joy -5), 9 s display");
        landing.Show(5);check(Near(landing.ShowSeconds,9),"another reaction never shortens the display");

        var thrown=Normal();var throwImpact=new TamagochiImpact();throwImpact.Thrown(thrown,true);
        check(Near(thrown.Joy,46) && Near(thrown.Bond,19),"a thrown hatched Tamagochi: the shared Thrown upset (Joy -4, Bond -1)");
        var thrownEgg=Normal();new TamagochiImpact().Thrown(thrownEgg,false);
        check(Near(thrownEgg.Joy,50) && Near(thrownEgg.Bond,20),"a thrown egg is not upset (Mori's egg now matches a resident's egg)");

        // Same events, same result for every role (Mori, resident, companion landings).
        PetState Episode(string role)
        {
            var p=new PetState{Name=role,Energy=60,Fullness=80,Fun=70,Joy=50,Bond=20};var x=new TamagochiImpact();
            x.Thrown(p,true);x.Contact(p,true,true,4,TamagochiImpactSurface.Stone);x.Contact(p,true,true,4,TamagochiImpactSurface.Stone);x.FlightEnded();x.Landing(p,true);
            return p;
        }
        var mori=Episode("Mori");var resident=Episode("Resident");var companion=Episode("Companion");
        check(Near(mori.Joy,resident.Joy) && Near(resident.Joy,companion.Joy) && Near(mori.Joy,50-4-8-5) && mori.Bond==resident.Bond,"identical impact events give identical results for every role");

        // ---- Expedition sleep: a point on the shared Fatigue scale with hysteresis ----
        var trip=TamagochiRestContext.Expedition;
        check(Near(trip.FatiguePoint,60) && Near(trip.FatigueHysteresis,TamagochiNeeds.HysteresisBand),"the expedition states a point on the shared scale (Fatigue 60) and the needs' 5-point band");
        var s=new PetState{Energy=41};
        check(TamagochiRestPolicy.SleepReadiness(s,trip).Reason=="Not tired enough to sleep","Fatigue 59: not ready");
        s.Energy=39;var tired=TamagochiRestPolicy.SleepReadiness(s,trip);
        check(tired.Allowed && tired.Reason=="Tired: Fatigue > 60" && s.Needs.Latched(TamagochiNeed.Fatigue,60),"Fatigue 61: ready from TamagochiNeeds");
        s.Energy=43;var still=TamagochiRestPolicy.SleepReadiness(s,trip);
        check(still.Allowed && still.Reason.StartsWith("Still tired"),"Fatigue 57 after passing 60: still ready (hysteresis)");
        s.Energy=46;check(!TamagochiRestPolicy.SleepReadiness(s,trip).Allowed,"Fatigue 54: below the band, not ready");
        s.Energy=43;check(!TamagochiRestPolicy.SleepReadiness(s,trip).Allowed,"Fatigue 57 again without passing 60: not ready");
        foreach(float energy in new[]{0f,12,25,39.5f,40,55})
        {
            var x=new PetState{Energy=energy};
            check(Near(TamagochiRestPolicy.SleepNeed(x,trip),TamagochiRestPolicy.SleepNeed(energy,trip)),$"need factor on the Fatigue scale equals the former (40-Energy)/5 at Energy {energy}");
        }
        // The latch follows the physiological steps; reading diagnostics between steps decides nothing.
        var read=new PetState{Energy=39.95f};var context=new TamagochiSimulationContext("trip",trip);read.Physiology.Enter(context,()=>true);
        TamagochiRestPolicy.SleepReadiness(read,trip);read.RestCycle.Enter(new object(),TamagochiRestKind.Sleep,TamagochiRestPhase.Sleeping);
        context.BeginStep();read.Physiology.Step(context,3.5f);
        check(!read.Needs.Latched(TamagochiNeed.Fatigue,60) && !TamagochiRestPolicy.SleepReadiness(read,trip).Allowed,"sleep past the band clears the latch on the step itself");
        var garden=new PetState{Energy=57};
        check(TamagochiRestPolicy.SleepReadiness(garden,TamagochiRestContext.Garden).Reason=="Ordinary fatigue: Energy < 58","the garden keeps its published readiness and text");
        var copy=new PetState{Energy=43};var latched=new PetState{Energy=39};TamagochiRestPolicy.SleepReadiness(latched,trip);latched.Energy=43;copy.KeepCurrentRuntimeFrom(latched);
        check(TamagochiRestPolicy.SleepReadiness(copy,trip).Allowed,"an editor rebind keeps the latched fatigue point");

        // ---- Expedition hunger: critical hunger keeps the companion with the player ----
        var hungry=new PetState{Energy=80,Fullness=10,Fun=60,Bond=20};
        var chosen=ExpeditionDecisions.Choose(hungry,true,new Random(3),true,true,false,out var snapshot);
        check(chosen==ExpeditionIntent.Follow && snapshot.Decision.Reason=="Critical hunger: keeps to the player, no food here","critical hunger: Follow, with its reason");
        var waiting=ExpeditionDecisions.Choose(hungry,true,new Random(3),true,false,false,out var waitSnapshot);
        check(waiting is not (ExpeditionIntent.Follow or ExpeditionIntent.Explore or ExpeditionIntent.Social),"under a Wait order a hungry companion stays (no Follow, no Explore/Social)");
        var both=new PetState{Energy=10,Fullness=10,Bond=20};
        check(ExpeditionDecisions.Choose(both,true,new Random(3),true,true,false,out _) is ExpeditionIntent.Sleep or ExpeditionIntent.Rest,"critical fatigue still goes first (sleep or rest on a safe surface)");
        var fed=new PetState{Energy=80,Fullness=40,Bond=20};int follows=0;var random=new Random(11);
        for(int i=0;i<200;i++)if(ExpeditionDecisions.Choose(fed,true,random)==ExpeditionIntent.Follow)follows++;
        check(follows<200,"without critical hunger the choice stays the weighted lottery");
    }
}
