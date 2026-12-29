using System;
using System.Collections.Generic;
using System.Linq;
using Mori;

// Race Stamina (SA2B rules): a full bar at the start, spent over race time, never refilled,
// an empty bar costs at least 80% of the pace, and a cheer spends Stamina for a short boost.
internal static class RaceStaminaChecks
{
    internal static readonly string[] Courses={"crab-pool","stump-valley","mushroom-forest","block-canyon"};
    // Skill points that give the wanted ability (same conversion the other sports checks use).
    internal static PetState Athlete(int ability,float energy=100)
    {
        int points=ability;
        return new PetState{Run=points,Swim=points,Fly=points,Power=points,Stamina=points,Energy=energy,Joy=50};
    }
    internal static TamagochiRace Field(string eventId,PetState chosen,int seed=1)
    {
        var e=SportsCatalog.Find(eventId)!;
        return new(e,new[]{new RaceEntrant("chosen","White",chosen,seed)}.Concat(SportsRivals.All.Take(7).Select((r,i)=>new RaceEntrant(r.Id,r.Color,r.Create(e.Rating),seed+i+20))));
    }
    internal sealed record Outcome(float Finish,float WindedAt,float WindedFraction,float Winded,float Spent,bool Monotonic,bool Refilled);
    internal static Outcome Measure(TamagochiRace race,float dt=.05f,Func<TamagochiRace,bool>? cheer=null)
    {
        var me=race.Entrants[0];float last=me.Fatigue,windedAt=-1,fraction=-1,winded=0;bool monotonic=true,refilled=false,wasEmpty=false;
        while(!race.Finished)
        {
            if(cheer?.Invoke(race)==true)race.Cheer(me.Id);
            race.Step(dt);
            monotonic&=me.Fatigue<=last+1e-5f;if(wasEmpty && me.Fatigue>0)refilled=true;wasEmpty|=me.Fatigue<=0;last=me.Fatigue;
            if(me.Winded && me.FinishedAt<0){winded+=dt;if(windedAt<0){windedAt=race.Time-3;fraction=me.Distance/race.Course.Length;}}
        }
        return new(me.FinishedAt,windedAt,fraction,winded,me.Capacity-me.Fatigue,monotonic,refilled);
    }

    internal static void Run(Action<bool,string> check)
    {
        // 1. A full bar from Stamina alone: the garden Energy need does not shrink it.
        var tired=new RaceEntrant("t","White",Athlete(300,energy:5),1);var rested=new RaceEntrant("r","White",Athlete(300),1);
        check(tired.Fatigue==tired.Capacity && rested.Fatigue==rested.Capacity && tired.Capacity==30+tired.Pet.StaminaAbility*.10f,"Race Stamina starts full and is sized by the Stamina ability only");
        check(Athlete(600).StaminaAbility>Athlete(100).StaminaAbility && new RaceEntrant("a","White",Athlete(600),1).Capacity>new RaceEntrant("b","White",Athlete(100),1).Capacity,"More Stamina ability gives a bigger race bar");

        // 2-3, 7. Spent over time, never refilled after reaching zero, frozen after the finish; Winded follows the bar.
        var weak=Field("race-mushroom-forest-1",new PetState{Energy=100});var baby=weak.Entrants[0];
        weak.Step(2.9f);check(baby.Fatigue==baby.Capacity,"No Stamina is spent during the start countdown");
        var run=Measure(weak);
        check(run.Monotonic && !run.Refilled && run.WindedAt>0,"Stamina only goes down and an empty bar never refills (falls, obstacles and walking included)");
        check(baby.Winded==(baby.Fatigue<=0),"Winded state always matches the bar");
        var finished=weak.Entrants.Where(e=>e.FinishedAt>=0).ToArray();var left=finished.Select(e=>e.Fatigue).ToArray();
        for(int i=0;i<120;i++)weak.Step(1f/60);
        var strong=Field("race-crab-pool-1",Athlete(650));while(strong.Entrants[0].FinishedAt<0)strong.Step(.05f);float kept=strong.Entrants[0].Fatigue;
        while(!strong.Finished)strong.Step(.05f);
        check(finished.Select(e=>e.Fatigue).SequenceEqual(left) && strong.Entrants[0].Fatigue==kept,"No Stamina changes after an entrant finishes");

        // 4-5. Cheer: immediate cost and short boost; refused when it cannot be paid or the Tamagochi is down.
        var race=Field("race-crab-pool-1",Athlete(400));race.Step(4);var me=race.Entrants[0];
        float before=me.Fatigue;check(race.Cheer("chosen") && Math.Abs(me.Fatigue-(before-TamagochiRace.CheerCost))<1e-4f && me.BoostRemaining==TamagochiRace.BoostSeconds,"Cheer spends Stamina immediately and starts a short boost");
        check(!race.Cheer("chosen"),"A second press inside the cooldown is ignored");
        race.Step(.8f);me.Fatigue=TamagochiRace.CheerCost-.01f;float low=me.Fatigue;
        check(!race.CanCheer("chosen") && !race.Cheer("chosen") && me.Fatigue==low && me.BoostRemaining<=0,"Cheer is refused without enough Stamina and costs nothing");
        me.Fatigue=TamagochiRace.CheerCost;
        check(!race.CanCheer("chosen") && !race.Cheer("chosen") && me.Fatigue==TamagochiRace.CheerCost,
            "Race cheer cannot charge its fee when no Stamina would remain for even one boosted step");
        var atGate=Field("race-crab-pool-1",Athlete(650));
        var approaching=atGate.Entrants[0];
        float entry=atGate.Course.Lengths.TakeWhile((_,i)=>atGate.Course.Surfaces[i]!=RaceSurface.Swim).Sum()-.20f;
        while(approaching.Distance<entry-.0001f && !atGate.Finished)atGate.Step(1f/60);
        float gateBar=approaching.Fatigue;
        bool rejected=!atGate.CanCheer(approaching.Id) && !atGate.Cheer(approaching.Id);
        check(!approaching.Traversal.OwnsMovement && approaching.Distance>=entry-.0001f && rejected && approaching.Fatigue==gateBar,
            "A race cheer cannot charge Stamina on the frame before a water entrance takes ownership");
        me.Fatigue=0;check(!race.Cheer("chosen") && me.Winded,"An exhausted Tamagochi cannot be boosted");
        var fallen=Field("race-crab-pool-1",Athlete(400));fallen.Step(4);fallen.Trip(fallen.Entrants[0]);float spare=fallen.Entrants[0].Fatigue;
        check(!fallen.Cheer("chosen") && fallen.Entrants[0].BoostRemaining==0 && fallen.Entrants[0].Fatigue==spare,"A fallen Tamagochi is not boosted and is not charged");
        int presses=0;var mash=Field("race-crab-pool-1",Athlete(400));var masher=mash.Entrants[0];
        for(int i=0;i<600 && !mash.Finished;i++){if(mash.Cheer("chosen"))presses++;mash.Step(1f/60);}
        check(presses>0 && masher.Fatigue>=0 && (masher.Winded ? masher.BoostRemaining==0 : true),"Mashing cheer cannot boost past an empty bar");
        // The boost multiplies the pace of the current section: a strong swimmer gains more in water.
        var swimmer=new PetState{Swim=700,Energy=100};var runner=new PetState{Energy=100};
        check(TamagochiRace.Pace(swimmer,RaceSurface.Swim,1)*TamagochiRace.CheerBoost>TamagochiRace.Pace(runner,RaceSurface.Swim,1)*TamagochiRace.CheerBoost*3,"A cheer boosts the actual section pace, so strong Swim stays useful in water");

        // 6. Exhaustion: at least 80% slower, never stopped, and it does not wear off.
        var pet=Athlete(300);check(TamagochiRace.Pace(pet,RaceSurface.Run,0)<=TamagochiRace.Pace(pet,RaceSurface.Run,1)*.2f+1e-5f && TamagochiRace.Pace(pet,RaceSurface.Run,0)>0,"An empty bar removes at least 80% of the pace but the Tamagochi keeps moving");
        var slow=Field("race-crab-pool-1",new PetState{Energy=100});var crawler=slow.Entrants[0];while(!crawler.Winded)slow.Step(.05f);
        slow.Step(3);float early=crawler.Speed;slow.Step(20);
        check(crawler.Winded && crawler.FinishedAt<0 ? crawler.Speed<=early*1.05f && crawler.Speed>0 : crawler.FinishedAt>0,"Speed stays at the exhausted pace for the rest of the race");

        // 8. Different frame steps give the same race.
        var a=Measure(Field("race-crab-pool-1",Athlete(20)),1f/60);var b=Measure(Field("race-crab-pool-1",Athlete(20)),.1f);var c=Measure(Field("race-crab-pool-1",Athlete(20)),1f/144);
        Console.WriteLine($"RACE_STAMINA_DT: windedAt {a.WindedAt:0.00}/{b.WindedAt:0.00}/{c.WindedAt:0.00} finish {a.Finish:0.00}/{b.Finish:0.00}/{c.Finish:0.00}");
        check(a.WindedAt>0 && Math.Abs(a.WindedAt-b.WindedAt)<.2f && Math.Abs(a.WindedAt-c.WindedAt)<.2f && Math.Abs(a.Finish-b.Finish)<.3f && Math.Abs(a.Finish-c.Finish)<.3f,"Stamina and finish time do not depend on the frame step");

        // 9. Places and times are ordered; unfinished entrants are never reported as finishers.
        bool ordered=true,crawledHome=true;foreach(string course in Courses)
        {
            var trial=Field("race-"+course+"-1",new PetState{Energy=100});var weakRun=Measure(trial);
            // The untrained Tamagochi empties its bar, stays exhausted to the line and still gets a real finish time.
            crawledHome&=weakRun.WindedAt>0 && !weakRun.Refilled && weakRun.Finish>0 && weakRun.Finish<trial.TimeLimit && trial.Entrants[0].Winded && trial.Entrants[0].Place==8;
            var board=trial.Standings;ordered&=board.Select(e=>e.Place).SequenceEqual(Enumerable.Range(1,8));
            var done=board.Where(e=>e.FinishedAt>=0).ToArray();ordered&=done.Zip(done.Skip(1),(x,y)=>x.FinishedAt<=y.FinishedAt).All(v=>v) && board.Take(done.Length).SequenceEqual(done);
        }
        check(ordered,"Places follow finish times; any unfinished entrant ranks after every finisher");
        check(crawledHome,"An untrained Tamagochi runs out, crawls the rest without any refill and finishes inside the course limit");
        var cut=Field("race-crab-pool-1",new PetState{Energy=100});cut.Step(3+cut.TimeLimit*.1f);var cutoff=cut.Entrants[0];
        cut.Entrants.ForEach(e=>{if(e.FinishedAt<0 && e!=cutoff)e.FinishedAt=1;});typeof(TamagochiRace).GetProperty("Time")!.SetValue(cut,3+cut.TimeLimit-.001f);cut.Step(1f/60);
        check(cut.Finished && cutoff.FinishedAt<0 && cutoff.Place==8,"A Tamagochi still on the course at the time limit is not given a finish");

        // HUD values: the real share of the bar, never above full, empty at zero, no exhaustion banner after the line.
        var hud=new RaceEntrant("h","White",Athlete(300),1);bool shown=hud.StaminaFraction==1;hud.Fatigue=hud.Capacity*.4f;shown&=Math.Abs(hud.StaminaFraction-.4f)<1e-5f;
        hud.Fatigue=hud.Capacity*3;shown&=hud.StaminaFraction==1;hud.Fatigue=0;shown&=hud.StaminaFraction==0 && hud.OutOfEnergy;hud.FinishedAt=40;shown&=!hud.OutOfEnergy && hud.StaminaFraction==0;
        check(shown,"The Stamina bar shows the real share (0..100%) and OUT OF ENERGY only while still racing");

        // 10. The race never writes the Tamagochi's permanent stats or saved meters.
        var own=Athlete(250);string snapshot=System.Text.Json.JsonSerializer.Serialize(SaveStore.Snapshot(own));
        var real=Field("race-block-canyon-1",own);Measure(real,.05f,r=>r.Time>5);
        check(System.Text.Json.JsonSerializer.Serialize(SaveStore.Snapshot(own))==snapshot,"A race (with cheering) leaves the Tamagochi's stats and saved state unchanged");
    }

    // Balance table: weak / medium / strong on the four courses, each against the seven level rivals.
    internal static List<(string Who,string Course,int Level,Outcome Result,int Place)> Survey(IEnumerable<int>? levels=null)
    {
        var rows=new List<(string,string,int,Outcome,int)>();
        foreach(int level in levels ?? new[]{1})
        foreach(var (who,pet) in new[]{("weak",new PetState{Energy=100}),("medium",Athlete(250)),("strong",Athlete(650))})
        foreach(string course in Courses)
        {
            var race=Field($"race-{course}-{level}",SaveStore.Snapshot(pet));var result=Measure(race);
            rows.Add((who,course,level,result,race.Entrants[0].Place));
        }
        return rows;
    }
}
