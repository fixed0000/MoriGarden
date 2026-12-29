using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Mori;

internal static class StadiumStatChecks
{
    private const int Seed=193;
    private const float RaceStep=1f/60;
    private static readonly int[] Tiers={0,80,330,700,990};

    private static PetState Profile(string stat,int ability,string form)
    {
        var pet=new PetState{Form=form,Energy=100,Joy=100,Statistics=new(),StatSchemaVersion=1};
        foreach(string name in TamagochiStatistics.Names)
        {
            var value=pet.Stat(name);
            int cap=TamagochiStatistics.Hidden(name) ? 4000 : 3266;
            value.Grade=TamagochiStatistics.Hidden(name) ? 255 : 5;
            int target=name==stat ? ability : stat=="Stamina" && name=="Run" ? 0 : 330;
            value.Points=(int)Math.Round(target*cap/990d);
            value.Level=value.Points==0 ? 0 : Math.Clamp(value.Points/30,1,99);
            TamagochiStatistics.ValidateEditor(name,value);
        }
        return SaveStore.Snapshot(pet);
    }

    private static bool Increasing(float[] values)=>values.Zip(values.Skip(1),(a,b)=>a<b).All(v=>v);

    private static RaceStaminaChecks.Outcome Race(string stat,PetState pet)
    {
        string track=stat switch{"Swim"=>"crab-pool","Fly"=>"stump-valley","Power"=>"block-canyon",_=>"mushroom-forest"};
        return RaceStaminaChecks.Measure(RaceStaminaChecks.Field($"race-{track}-1",pet,Seed));
    }

    internal static void Run(Action<bool,string> check)
    {
        EditorRoundTrip(check);
        foreach(string stat in TamagochiStatistics.Names)
        {
            var races=Tiers.Select(tier=>Race(stat,Profile(stat,tier,"seed"))).ToArray();
            var adults=Tiers.Select(tier=>Race(stat,Profile(stat,tier,"bloom"))).ToArray();
            check(races.SequenceEqual(adults) && races.All(r=>r.Finish>0 && r.Monotonic && !r.Refilled),
                $"Five {stat} race profiles finish without a refill and stage alone does not change their results");
            if(stat is "Intelligence" or "Luck")
                check(races.All(r=>r==races[0]),$"Beginner courses have no {stat} gate or ordinary trip modifier");
            else if(stat=="Stamina")
                check(races[^1].WindedAt<0 && races[0].WindedAt>0 && races[0].Finish>races[^1].Finish,
                    "Raising only Stamina prevents a previously observed loss of race pace");
            else
                check(races[^1].Finish<races[0].Finish,$"Raising only {stat} improves the actual result on its course");

            var karate=Tiers.Select(tier=>Bout(stat,Profile(stat,tier,"seed"))).ToArray();
            check(karate.SequenceEqual(Tiers.Select(tier=>Bout(stat,Profile(stat,tier,"bloom")))),
                $"Five {stat} Karate profiles have equal numeric outcomes at equal Points across ages");
            float[] effects=karate.Select(b=>b.Primary).ToArray();
            check(Increasing(effects) || Increasing(effects.Reverse().ToArray()),
                $"{stat} changes the expected Karate mechanic monotonically over five tiers");
            for(int i=0;i<Tiers.Length;i++)
                Console.WriteLine(FormattableString.Invariant(
                    $"STADIUM_STAT {stat} {Profile(stat,Tiers[i],"seed").Stat(stat).Points}pts A={Tiers[i]} finish={races[i].Finish:F3} empty={races[i].WindedAt:F3} spent={races[i].Spent:F3} karate={karate[i].Primary:F4} secondary={karate[i].Secondary:F4}"));
        }

        var roadPhases=new HashSet<RaceAction>();
        var obstaclePhases=new HashSet<RaceObstaclePhase>();
        bool budget=true;
        // The tasks (logs, blocks, questions, traps) are met on the Jewel courses only.
        foreach(string course in RaceStaminaChecks.Courses.Concat(new[]{"peridot","garnet","onyx"}))
        {
            int run=course=="mushroom-forest" ? 0 : 330;
            var race=RaceStaminaChecks.Field($"race-{course}-1",Profile("Run",run,"seed"),Seed);
            var racer=race.Entrants[0];
            while(racer.FinishedAt<0 && !race.Finished)
            {
                float expected=Math.Max(0,racer.Fatigue-RaceStep*TamagochiRace.DrainRate(racer.Speed,racer.BoostRemaining>0));
                bool charging=race.Countdown<=0 && !racer.Winded;
                race.Step(RaceStep);
                if(charging)
                {
                    budget&=Math.Abs(racer.Fatigue-expected)<.00001f;
                    roadPhases.Add(racer.Action);
                    obstaclePhases.Add(racer.Traversal.Phase);
                }
            }
        }
        check(budget && new[]{RaceAction.Move,RaceAction.Fall,RaceAction.Prone,RaceAction.Rise}.All(roadPhases.Contains)
            && Enum.GetValues<RaceObstaclePhase>().All(obstaclePhases.Contains),
            "A fixed race frame charges once across moving, falling, rising and every obstacle phase");

        var road=SportsCatalog.Find("race-mushroom-forest-1")!;
        int[] trips=new int[Tiers.Length];
        int[] expectedTrips=new int[Tiers.Length];
        for(int i=0;i<Tiers.Length;i++)
        {
            var pet=Profile("Run",Tiers[i],"seed");
            for(int batch=0;batch<32;batch++)
            {
                var entrants=Enumerable.Range(0,8).Select(lane=>new RaceEntrant(lane.ToString(CultureInfo.InvariantCulture),"White",pet,batch*8+lane)).ToArray();
                foreach(var runner in entrants)
                {
                    var random=new Random(batch*8+int.Parse(runner.Id,CultureInfo.InvariantCulture));
                    random.NextDouble(); // Form
                    random.NextDouble(); // Decision interval
                    if(random.NextDouble()<.045f*(1-pet.RunAbility/1100f))expectedTrips[i]++;
                }
                var trials=new TamagochiRace(road,entrants);
                trials.Step(3.1f);
                trips[i]+=entrants.Count(r=>r.Blocked);
            }
        }
        check(trips.SequenceEqual(expectedTrips) && trips[0]>trips[^1],"256 matched random draws per Run tier agree with the ground trip probability");
        Console.WriteLine("STADIUM_TRIPS 256 per tier: "+string.Join("/",trips));

        foreach(int fly in Tiers.Take(3))
        {
            var valley=RaceStaminaChecks.Field("race-stump-valley-1",Profile("Fly",fly,"seed"),Seed);
            var athlete=valley.Entrants[0];
            var phaseSeconds=new Dictionary<RaceObstaclePhase,float>();
            float tripped=0;
            while(athlete.FinishedAt<0 && !valley.Finished)
            {
                valley.Step(RaceStep);
                if(valley.Countdown>0)continue;
                if(athlete.Blocked)tripped+=RaceStep;
                else
                {
                    var phase=athlete.Traversal.Phase;
                    phaseSeconds[phase]=phaseSeconds.GetValueOrDefault(phase)+RaceStep;
                }
            }
            Console.WriteLine(FormattableString.Invariant($"STADIUM_FLIGHT_ROUTE A={fly} trips={tripped:F3}s ")+
                string.Join(" ",phaseSeconds.Select(p=>FormattableString.Invariant($"{p.Key}={p.Value:F3}s"))));
        }
    }

    private static void EditorRoundTrip(Action<bool,string> check)
    {
        var profile=Directory.CreateTempSubdirectory("MoriStadiumStats-");
        try
        {
            var owner=new PetState{Energy=100};
            var athlete=Profile("Stamina",0,"bloom");
            owner.GardenEggs.Clear();
            owner.GardenEggs.Add(new(){Id="g1-athlete",Hatched=true,Tamagochi=athlete});
            var roster=new Dictionary<string,PetState>{{"main",owner},{"g1-athlete",athlete}};
            var bridge=new TamagochiEditorBridge(profile.FullName);
            bridge.Poll(roster,true);
            var snapshot=JsonNode.Parse(File.ReadAllText(Path.Combine(profile.FullName,"tamagochi-editor-state.json")))!;
            var editedStats=TamagochiStatistics.Names.ToDictionary(name=>name,name=>Profile(name,700,"bloom").Stat(name));
            var request=new {session=snapshot["session"]!.GetValue<string>(),id="g1-edit",target="g1-athlete",statistics=editedStats};
            File.WriteAllText(Path.Combine(profile.FullName,"tamagochi-editor-request.json"),JsonSerializer.Serialize(request));
            var edited=bridge.Poll(roster,true);
            check(edited!=null,"Editor bridge accepts all seven canonical athlete stat records");
            if(edited==null)return;
            owner.GardenEggs[0].Tamagochi=edited;
            string save=Path.Combine(profile.FullName,"pet.json");
            SaveStore.Save(save,owner);
            var loaded=SaveStore.Load(save,out string warning);
            var selected=ExpeditionRoster.Available(loaded).Single(p=>p.Id=="g1-athlete").State;
            var entrant=new RaceEntrant("g1-athlete","White",selected,Seed);
            var fighter=new KarateFighter("g1-athlete","White",selected,Vector2.Zero,Seed);
            check(warning=="" && TamagochiStatistics.Names.All(name=>selected.Stat(name).Points==editedStats[name].Points) &&
                loaded.Run==0 && entrant.Fatigue==100 && fighter.Health==125 &&
                TamagochiKarate.AttackDuration(fighter.Pet)<1 && TamagochiKarate.CheerRecovery(fighter.Pet)>6,
                "Edited and reloaded resident supplies the real race and Karate stats without changing the save owner");
        }
        finally{profile.Delete(true);}
    }

    private static (float Primary,float Secondary) Bout(string stat,PetState pet)
    {
        var fight=stat=="Swim" ? KarateChecks.Contact(defender:pet) : KarateChecks.Contact(attacker:pet);
        fight.Step(3.02f);
        var self=fight.A;
        switch(stat)
        {
            case "Run":
                var move=new TamagochiKarate(new("a","White",pet,new(-.65f,0),Seed),
                    new("b","White",new(),new(.65f,0),Seed+1));
                move.A.Action=KarateAction.Approach;
                move.A.Duration=10;
                move.B.Duration=10;
                move.Step(3.18f);
                return(TamagochiKarate.AttackDuration(pet),move.A.Travelled);
            case "Swim":
                return(fight.B.MaxHealth-fight.B.Health,TamagochiKarate.Defence(pet));
            case "Power":
                return(fight.B.MaxHealth-fight.B.Health,fight.B.Knockback.Length());
            case "Stamina":
                var miss=KarateChecks.Contact(attacker:pet,distance:.8f);
                miss.Step(3.02f);
                return(self.MaxHealth,100-miss.A.Zeal);
            case "Fly":
                return((float)TamagochiKarate.Weight(KarateAction.Dodge,self,fight.B),self.Hits);
            case "Intelligence":
                return(TamagochiKarate.ZealDrain(pet),fight.B.Health);
            default:
                self.Zeal=50;
                fight.Cheer(self.Id);
                return(self.Zeal-50,TamagochiKarate.CheerRecovery(pet));
        }
    }
}
