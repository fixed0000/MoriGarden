using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public enum RaceAction { Ready,Move,Fall,Prone,Rise,Finish }
public sealed class RaceEntrant
{
    public RaceTraversal Traversal {get;}=new();
    public string Id {get;}
    public string Color {get;}
    public PetState Pet {get;}
    public float Distance {get;internal set;}
    // Race Stamina (the energy bar). Starts full, only goes down during the race and never refills.
    public float Fatigue {get;internal set;}
    public float Capacity=>30+Pet.StaminaAbility*.10f;
    // What the HUD bar shows: the real share of the bar left, never above full.
    public float StaminaFraction=>Math.Clamp(Fatigue/Capacity,0,1);
    // The exhausted state the HUD and the tired pose show: only while still on the course.
    public bool OutOfEnergy=>Winded && FinishedAt<0;
    public float FinishedAt {get;internal set;}=-1;
    // Sideways offset of this entrant's lane from the course line (fixed for the race).
    public float Lane {get;internal set;}
    public float Speed {get;internal set;}
    public float Delay {get;internal set;}
    public int Place {get;internal set;}
    public string Reaction {get;internal set;}="";
    public RaceAction Action {get;internal set;}
    public float TripAge {get;internal set;}
    public float BoostRemaining {get;internal set;}
    // Out of energy: follows the bar itself, so an empty bar can never stop being exhausted mid-race.
    public bool Winded=>Fatigue<=0;
    public bool Blocked=>Delay>0;
    internal float ReactionTime,Decision,Form;
    internal readonly Random Random;
    internal int LastPosition;
    public RaceEntrant(string id,string color,PetState pet,int seed){Id=id;Color=color;Pet=pet;Random=new(seed);Form=.98f+(float)Random.NextDouble()*.04f;Fatigue=Capacity;}
}
public sealed class TamagochiRace
{
    public RaceCourse Course {get;}
    public List<RaceEntrant> Entrants {get;}
    public float Time {get;private set;}
    public float Countdown=>Math.Max(0,3-Time);
    public bool Finished {get;private set;}
    public float CheerCooldown {get;private set;}
    public int Cheers {get;private set;}
    // Racing seconds (after the countdown) before the race is closed. Taken from the course itself:
    // long enough for the slowest possible Tamagochi, exhausted from the start line, to crawl home.
    public float TimeLimit {get;}
    public IReadOnlyList<RaceEntrant> Standings=>Entrants.OrderBy(e=>e.FinishedAt<0 ? 1 : 0).ThenBy(e=>e.FinishedAt<0 ? -e.Distance : e.FinishedAt).ToArray();
    public TamagochiRace(SportsEvent competition,IEnumerable<RaceEntrant> entrants)
    {
        Course=new(competition);Entrants=entrants.ToList();if(Entrants.Count is <2 or >8 || Entrants.Select(e=>e.Id).Distinct().Count()!=Entrants.Count)throw new ArgumentException("A race needs 2–8 distinct entrants.");
        int place=1;foreach(var racer in Entrants){racer.Place=place;racer.Lane=(place-1-(Entrants.Count-1)*.5f)*RaceCourse.LaneSpacing;racer.Traversal.Place(Course,racer,racer.Lane);place++;}
        TimeLimit=CrawlLimit(Course);
    }
    // Time to cover the course at the exhausted pace of a Tamagochi with no trained skills, no garden Energy
    // and the slowest form, plus a margin for obstacle actions and falls. Nothing about it speeds anyone up.
    public static float CrawlLimit(RaceCourse course)
    {
        var none=new PetState{Energy=0,Joy=0};const float step=.05f;double seconds=0;
        for(float d=0;d<course.Length;d+=step){
            var surface=course.TravelSurface(d,none);float pace=Pace(none,surface,0)*.98f*.985f;
            seconds+=step*course.MovementScale(d,none)/course.Carry(surface,d,none,pace);
        }
        return (float)Math.Ceiling(seconds*1.15f+60+course.Tasks.Sum(t=>t.Worst));
    }
    public static float Pace(PetState pet,RaceSurface surface,float staminaFraction)
    {
        int skill=surface switch{RaceSurface.Power=>pet.PowerAbility,_=>pet.RunAbility};
        float speed=surface switch{RaceSurface.Swim=>TamagochiTraversalProfile.RaceSwimPace(pet),RaceSurface.Power=>TamagochiTraversalProfile.ClimbSpeed(pet),RaceSurface.Fly=>TamagochiTraversalProfile.RaceFlightPace(pet),_=>staminaFraction<=0 ? TamagochiWalkingPace.CrawlPace(skill) : TamagochiWalkingPace.Evaluate(pet.Run,skill,skill>=650)};
        // Running out of race energy removes at least 80% of the normal pace.
        float tired=staminaFraction<=0 ? .18f : .82f+.18f*Math.Clamp(staminaFraction*3,0,1);
        return speed*tired*(.82f+.18f*pet.Energy/100)*(.98f+.02f*pet.Joy/100);
    }
    // Stamina spent per second of race time: a steady cost plus a cost of the current speed, more
    // while a cheer boost lasts. The same rule for every entrant; there is no refill term.
    public const float DrainBase=.34f,DrainPerSpeed=.085f,BoostDrain=2.4f,CheerCost=2.5f,CheerBoost=1.65f,BoostSeconds=.65f;
    private const float RaceStep=1f/60;
    public static float DrainRate(float speed,bool boosted)=>(DrainBase+Math.Max(0,speed)*DrainPerSpeed)*(boosted ? BoostDrain : 1);
    // Spends one step of Stamina from the state the entrant had at the start of the step.
    internal static void Spend(RaceEntrant racer,float dt)
    {
        if(racer.FinishedAt>=0 || !(dt>0))return;
        racer.Fatigue=Math.Max(0,racer.Fatigue-dt*DrainRate(racer.Speed,racer.BoostRemaining>0));
        if(racer.Winded)racer.BoostRemaining=0;
    }
    public bool CanCheer(string id)
    {
        var runner=Entrants.FirstOrDefault(e=>e.Id==id);
        // Advance spends the first boosted step before applying the boost to movement.
        return !Finished && Countdown<=0 && CheerCooldown<=0 && runner!=null && runner.FinishedAt<0
            && runner.Fatigue-CheerCost>RaceStep*DrainRate(runner.Speed,true)
            && !runner.Blocked && !runner.Traversal.BlocksCheer(runner.Distance)
            && Course.TravelSurface(runner.Distance,runner.Pet,runner.Lane) is not (RaceSurface.Puzzle or RaceSurface.Choice);
    }
    public bool Cheer(string id)
    {
        if(!CanCheer(id))return false;var runner=Entrants.First(e=>e.Id==id);
        runner.Fatigue-=CheerCost;runner.BoostRemaining=BoostSeconds;runner.Reaction="cheer";runner.ReactionTime=.7f;CheerCooldown=.16f;Cheers++;return true;
    }
    public void Trip(RaceEntrant racer)=>Stumble(racer);
    internal static void Stumble(RaceEntrant racer){if(racer.FinishedAt>=0)return;racer.Delay=1.8f;racer.TripAge=0;racer.Reaction="stumble";racer.ReactionTime=1.8f;racer.BoostRemaining=0;racer.Action=RaceAction.Fall;racer.Speed=0;}
    private double pendingTime;
    public void Step(float dt)
    {
        if(Finished || dt<=0 || !float.IsFinite(dt))return;
        pendingTime+=dt;
        while(pendingTime+1e-8>=RaceStep && !Finished)
        {
            Advance(RaceStep);
            pendingTime-=RaceStep;
        }
    }
    private void Advance(float dt)
    {
        Time+=dt;CheerCooldown=Math.Max(0,CheerCooldown-dt);if(Countdown>0)return;
        foreach(var racer in Entrants)
        {
            racer.ReactionTime=Math.Max(0,racer.ReactionTime-dt);if(racer.ReactionTime==0)racer.Reaction="";
            if(racer.FinishedAt>=0){racer.Action=RaceAction.Finish;continue;}
            Spend(racer,dt);
            if(racer.Blocked){racer.Delay=Math.Max(0,racer.Delay-dt);racer.TripAge+=dt;racer.Action=racer.TripAge<.35f ? RaceAction.Fall : racer.TripAge<1.2f ? RaceAction.Prone : RaceAction.Rise;racer.Speed=0;continue;}
            racer.Action=RaceAction.Move;
            if(racer.Traversal.Tick(Course,racer,dt)){racer.Traversal.Place(Course,racer,racer.Lane);continue;}
            var surface=Course.TravelSurface(racer.Distance,racer.Pet,racer.Lane);racer.Decision-=dt;
            if(racer.Decision<=0)
            {
                racer.Decision=4+(float)racer.Random.NextDouble()*3;
                if(surface==RaceSurface.Run && racer.Random.NextDouble()<.045f*(1-racer.Pet.RunAbility/1100f)){Trip(racer);continue;}
            }
            float pace=Pace(racer.Pet,surface,racer.Winded ? 0 : racer.Fatigue/racer.Capacity)*racer.Form*(.985f+racer.Pet.Initiative/990f*.03f);
            if(racer.BoostRemaining>0 && !racer.Winded)pace*=CheerBoost;
            pace=Course.Carry(surface,racer.Distance,racer.Pet,pace);
            racer.BoostRemaining=Math.Max(0,racer.BoostRemaining-dt);racer.Action=RaceAction.Move;
            racer.Speed+=(pace-racer.Speed)*(1-MathF.Exp(-6*dt));float previous=racer.Distance;float metric=Course.MovementScale(racer.Distance,racer.Pet);
            racer.Distance=racer.Traversal.Limit(Course,racer,Math.Min(Course.Length,racer.Distance+racer.Speed*dt/metric));
            racer.Traversal.Place(Course,racer,racer.Lane);
            if(racer.Distance>=Course.Length){racer.FinishedAt=Time-3-dt+(Course.Length-previous)*metric/Math.Max(.001f,racer.Speed);racer.Action=RaceAction.Finish;}
        }
        int place=1;foreach(var racer in Standings){if(racer.LastPosition>0 && place<racer.LastPosition && racer.ReactionTime<=0){racer.Reaction="overtake";racer.ReactionTime=.6f;}racer.LastPosition=place;racer.Place=place++;}
        if(Entrants.All(e=>e.FinishedAt>=0) || Time-3>=TimeLimit)Finished=true;
    }
}
