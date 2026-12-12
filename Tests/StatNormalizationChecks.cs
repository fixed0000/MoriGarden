using System;
using System.IO;
using System.Text.Json;
using Mori;

internal static class StatNormalizationChecks
{
    internal static void Run(Action<bool,string> check)
    {
        foreach(string name in ChaoStatistics.Names)
        {
            bool hidden=ChaoStatistics.Hidden(name);
            int cap=hidden ? 4000 : 3266;
            check(ChaoStatistics.Ability(-1,hidden)==0 && ChaoStatistics.Ability(0,hidden)==0,name+" minimum");
            check(ChaoStatistics.Ability(cap,hidden)==990 && ChaoStatistics.Ability(cap+1,hidden)==990,name+" maximum");
            int previous=0;
            for(int points=0;points<=cap;points++)
            {
                int value=ChaoStatistics.Ability(points,hidden);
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
            check(ChaoWalkingPace.Crawls(pet.Run)==(points<50),"Run boundary "+points);
        }
        foreach(int points in new[]{0,99,100,101,666,667,3266})
        {
            pet.Swim=points;
            check(ChaoTraversalProfile.CanSwim(pet)==(points>=100),"Swim boundary "+points);
        }
        check(ChaoStatistics.Ability(99)==ChaoStatistics.Ability(100),"Ability rounding merges Swim boundary values");
        pet.Swim=99;
        check(!ChaoTraversalProfile.CanSwim(pet),"Rounded Ability cannot grant swimming");
        pet.Swim=100;
        check(ChaoTraversalProfile.CanSwim(pet),"Exact Points grants swimming");
        for(int points=0;points<=4000;points++)
        {
            pet.Intelligence=points;
            float normalized=pet.IntelligenceAbility/990f;
            if(normalized<0 || normalized>1 || Math.Abs(normalized-points/4000f)>.00051f)
                throw new Exception("Intelligence normalization at "+points);
        }
        check(true,"Intelligence exhaustive normalized range and rounding error");
        pet.Fly=0;pet.Energy=0;
        check(ChaoTraversalProfile.CanSwim(pet),"Basic swimming independent of energy and flight");
        check(ChaoTraversalProfile.FlightSkill(pet)==0,"Swimming does not grant flight skill");
        pet.Fly=3266;pet.Power=3266;
        check(ChaoTraversalProfile.FlightSkill(pet)==1,"Shared bounded flight skill");
        check(ChaoTraversalProfile.ClimbSpeed(pet)>.19f,"Shared Power climbing development");
        pet.Run=50;
        float speed50=ChaoWalkingPace.Evaluate(pet.Run,pet.RunAbility,false);
        pet.Run=49;
        check(Math.Abs(speed50-ChaoWalkingPace.Evaluate(pet.Run,pet.RunAbility,false))<.01,"Walking transition remains continuous");
        string before=JsonSerializer.Serialize(pet);
        var roundtrip=JsonSerializer.Deserialize<PetState>(before)!;
        check(JsonSerializer.Serialize(roundtrip)==before,"Current save round trip preserves state");
        var legacy=JsonSerializer.Deserialize<PetState>("{\"Run\":50,\"Swim\":100,\"Intelligence\":990}")!;
        legacy.EnsureStatistics();
        check(legacy.RunAbility==50 && legacy.SwimAbility==100 && legacy.IntelligenceAbility==990,"Legacy Ability-scale aliases migrate by existing rules");
        check(ChaoTraversalProfile.CanSwim(legacy),"Legacy swimmer remains capable");
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../"));
        if(!Directory.Exists(Path.Combine(root,"Scripts")))root=Directory.GetCurrentDirectory();
        foreach(var pair in new[]{
            ("ChaoBallGame.cs","ChaoWalkingPace.Crawls(hitter.Pet.Run)"),
            ("ChaoInterests.cs","ChaoWalkingPace.Crawls(chao.Run)"),
            ("ChaoPillarVisit.cs","ChaoWalkingPace.Crawls(pet.Run)"),
            ("ChaoCompanionWalkPolicy.cs","ChaoWalkingPace.Evaluate(first.Run,first.RunAbility,false)"),
            ("ExpeditionCompanion.Water.cs","skill=p.IntelligenceAbility/990f")})
            check(File.ReadAllText(Path.Combine(root,"Scripts",pair.Item1)).Contains(pair.Item2),"Consumer "+pair.Item1);
        foreach(string file in new[]{"ChaoInterests.cs","ChaoPillarVisit.cs","FruitReaction.cs","WateringCan.cs","ExpeditionCompanion.Water.cs"})
            check(File.ReadAllText(Path.Combine(root,"Scripts",file)).Contains("ChaoTraversalProfile.CanSwim("),"Swimming consumer "+file);
    }
}
