using System;
using System.IO;
using System.Text.Json;
using Mori;

internal static class StatNormalizationChecks
{
    internal static void Run(Action<bool,string> check)
    {
        foreach(string name in TamagochiStatistics.Names)
        {
            bool hidden=TamagochiStatistics.Hidden(name);
            int cap=hidden ? 4000 : 3266;
            check(TamagochiStatistics.Ability(-1,hidden)==0 && TamagochiStatistics.Ability(0,hidden)==0,name+" minimum");
            check(TamagochiStatistics.Ability(cap,hidden)==990 && TamagochiStatistics.Ability(cap+1,hidden)==990,name+" maximum");
            int previous=0;
            for(int points=0;points<=cap;points++)
            {
                int value=TamagochiStatistics.Ability(points,hidden);
                if(value<previous || value!=(int)Math.Round(points*990d/cap))
                    throw new Exception(name+" conversion at "+points);
                previous=value;
            }
            check(true,name+" exhaustive Points to Ability conversion");
        }
        var pet=new PetState();
        pet.EnsureStatistics();
        foreach(int points in new[]{49,50,51})
        {
            pet.Run=points;
            check(TamagochiWalkingPace.Crawls(pet.Run)==(points<50),"Run boundary "+points);
        }
        foreach(int points in new[]{0,50,99,100,101,200,250,400,600,666,667,668,3266})
        {
            pet.Swim=points;
            check(TamagochiTraversalProfile.CanSwim(pet)==(points>=100),"Swim boundary "+points);
        }
        float previousFree=0,previousRace=0;
        foreach(int points in new[]{0,50,99,100,101,200,250,400,600,666,667,668,3266})
        {
            pet.Swim=points;
            pet.Energy=pet.Joy=100;
            int ability=pet.SwimAbility;
            float t=Math.Clamp((points-50)/200f,0,1);
            float paddle=.30f+ability*.001f;
            float swim=.65f+ability*.0019f;
            float free=TamagochiTraversalProfile.FreeSwimPace(pet);
            float race=TamagochiRace.Pace(pet,RaceSurface.Swim,1);
            check(free>=previousFree && Math.Abs(free-(paddle+(swim-paddle)*(t*t*(3-2*t))))<.00001f,
                $"Free swim keeps the calibrated continuous pace at {points}");
            check(race>=previousRace && Math.Abs(race-(.36f+ability*.0042f))<.00001f,
                $"Race keeps the calibrated swim pace at {points}");
            check(Math.Abs(TamagochiRace.Pace(pet,RaceSurface.Swim,0)-race*.18f)<.00001f,
                $"Race exhaustion remains independent of swimming proficiency at {points}");
            previousFree=free;
            previousRace=race;
        }
        pet.Swim=100;pet.Energy=10;
        float pace=TamagochiTraversalProfile.FreeSwimPace(pet);
        float shortCrossing=TamagochiTraversalProfile.WaterTravelSeconds(1,pace);
        float wideCrossing=TamagochiTraversalProfile.WaterTravelSeconds(25,pace);
        check(TamagochiTraversalProfile.CanStartSwimCrossing(pet,true,true,shortCrossing),"A short crossing fits the low-energy travel window");
        check(!TamagochiTraversalProfile.CanStartSwimCrossing(pet,true,true,wideCrossing),"A long crossing exceeds the same travel window");
        check(!TamagochiTraversalProfile.CanStartSwimCrossing(pet,false,true,shortCrossing) &&
            !TamagochiTraversalProfile.CanStartSwimCrossing(pet,true,false,shortCrossing),"Blocked water and unsafe exits reject crossings");
        pet.Energy=100;
        check(TamagochiTraversalProfile.CanStartSwimCrossing(pet,true,true,wideCrossing),"Energy extends the available crossing time");
        check(TamagochiStatistics.Ability(99)==TamagochiStatistics.Ability(100),"Ability rounding merges Swim boundary values");
        pet.Swim=99;
        check(!TamagochiTraversalProfile.CanSwim(pet),"Rounded Ability cannot grant swimming");
        pet.Swim=100;
        check(TamagochiTraversalProfile.CanSwim(pet),"Exact Points grants swimming");
        for(int points=0;points<=4000;points++)
        {
            pet.Intelligence=points;
            float normalized=pet.IntelligenceAbility/990f;
            if(normalized<0 || normalized>1 || Math.Abs(normalized-points/4000f)>.00051f)
                throw new Exception("Intelligence normalization at "+points);
        }
        check(true,"Intelligence exhaustive normalized range and rounding error");
        pet.Fly=0;pet.Energy=0;
        check(TamagochiTraversalProfile.CanSwim(pet),"Basic swimming independent of energy and flight");
        check(TamagochiTraversalProfile.FlightSkill(pet)==0,"Swimming does not grant flight skill");
        pet.Fly=3266;pet.Power=3266;
        check(TamagochiTraversalProfile.FlightSkill(pet)==1,"Shared bounded flight skill");
        check(TamagochiTraversalProfile.ClimbSpeed(pet)>.19f,"Shared Power climbing development");
        pet.Run=50;
        float speed50=TamagochiWalkingPace.Evaluate(pet.Run,pet.RunAbility,false);
        pet.Run=49;
        check(Math.Abs(speed50-TamagochiWalkingPace.Evaluate(pet.Run,pet.RunAbility,false))<.01,"Walking transition remains continuous");
        string before=JsonSerializer.Serialize(pet);
        var roundtrip=JsonSerializer.Deserialize<PetState>(before)!;
        check(JsonSerializer.Serialize(roundtrip)==before,"Current save round trip preserves state");
        var legacy=JsonSerializer.Deserialize<PetState>("{\"Run\":50,\"Swim\":100,\"Intelligence\":990}")!;
        legacy.EnsureStatistics();
        check(legacy.RunAbility==50 && legacy.SwimAbility==100 && legacy.IntelligenceAbility==990,"Legacy Ability-scale aliases migrate by existing rules");
        check(TamagochiTraversalProfile.CanSwim(legacy),"Legacy swimmer remains capable");
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        if(!Directory.Exists(Path.Combine(root,"Scripts")))root=Directory.GetCurrentDirectory();
        foreach(var pair in new[]{
            ("TamagochiBallGame.cs","TamagochiWalkingPace.Crawls(hitter.Pet.Run)"),
            ("TamagochiInterests.cs","TamagochiWalkingPace.Crawls(tamagochi.Run)"),
            ("TamagochiPillarVisit.cs","TamagochiWalkingPace.Crawls(pet.Run)"),
            ("TamagochiCompanionWalkPolicy.cs","TamagochiWalkingPace.Evaluate(first.Run,first.RunAbility,false)"),
            ("ExpeditionCompanion.Water.cs","skill=p.IntelligenceAbility/990f")})
            check(File.ReadAllText(Path.Combine(root,"Scripts",pair.Item1)).Contains(pair.Item2),"Consumer "+pair.Item1);
        foreach(string file in new[]{"TamagochiInterests.cs","TamagochiPillarVisit.cs","FruitReaction.cs","WateringCan.cs","ExpeditionCompanion.Water.cs"})
            check(File.ReadAllText(Path.Combine(root,"Scripts",file)).Contains("TamagochiTraversalProfile.CanSwim("),"Swimming consumer "+file);
    }
}
