using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Mori;

// G.3B deterministic checks of the unified health system (no engine): the catalog, the configured
// onset chance and its frame-rate independence, reload without re-rolls, one illness at a time,
// protection after treatment, no onset in a competition context, natural recovery, diagnosis and
// treatment, isolation from needs and abilities, old saves, the single physiology step, the chart's
// shared sources and the editor's validated changes through TamagochiEditorBridge.
internal static class TamagochiHealthChecks
{
    // A controlled source: every check rolls `onset` (draw 0), then picks the kind/duration draws.
    private sealed class Controlled(Func<long,int,double> next) : ITamagochiHealthRandom
    {
        internal int Calls;
        public double Next(TamagochiHealthState health,long index,int salt){Calls++;return next(index,salt);}
    }
    private static PetState Tamagochi(string name="Patient"){var p=new PetState{Name=name};p.GardenEggs.Clear();p.Validate();return p;}

    internal static void Run(Action<bool,string> check)
    {
        var config=TamagochiHealthConfig.Default.Checked();
        // ---- Catalog and configuration ----
        var ids=TamagochiIllnessCatalog.All.Select(i=>i.Id).ToArray();
        check(ids.SequenceEqual(new[]{"cough","cold","rash","runny-nose","hiccups","stomach-ache"}) &&
              TamagochiIllnessCatalog.All.Select(i=>i.Gesture).Distinct().Count()==6 && TamagochiIllnessCatalog.All.All(i=>i.MinInterval>i.SymptomSeconds && i.MaxInterval>=i.MinInterval),
            "six illnesses, each with its own symptom gesture and interval (configuration, not code)");
        double perCheck=config.ChancePerCheck();
        double per30=1-Math.Pow(1-perCheck,1800/config.CheckSeconds);
        check(Math.Abs(config.BaseChancePer30Minutes-.01)<1e-12 && Math.Abs(per30-.01)<1e-9,"base chance ≈1% per 30 min of eligible time; checks every 300 s compose back to exactly that");
        check(config.Modifiers.Count==0 && TamagochiHealth.Factor(Tamagochi(),config,new TamagochiHealthConditions(Raining:true,Cold:true))==1,"future weather/rest/trait factors have a hook but none is registered in G.3B");

        // ---- Frame-rate independence: the same active time gives the same checks and rolls ----
        long ChecksAfter(float dt,double seconds,out int calls)
        {
            var pet=Tamagochi();var rng=new Controlled((_,_)=>.99);double t=0;
            while(t<seconds-1e-9){float step=(float)Math.Min(dt,seconds-t);TamagochiHealth.Advance(pet,step,true,config,rng);t+=step;}
            calls=rng.Calls;return pet.Health!.Checks;
        }
        long c60=ChecksAfter(1/60f,3600,out int r60),c144=ChecksAfter(1/144f,3600,out int r144),c20=ChecksAfter(1/20f,3600,out int r20),cBig=ChecksAfter(900,3600,out int rBig);
        check(c60==12 && c144==12 && c20==12 && cBig==12 && r60==12 && r144==12 && r20==12 && rBig==12,"60, 144, 20 FPS and 15-minute steps all run exactly 12 checks (12 rolls) per active hour");
        // Statistical sanity of the default (hashed) source: ~1% per 30 min over many Tamagochi.
        int sick=0;const int population=4000;
        for(int i=0;i<population;i++)
        {
            var p=new PetState{Name="C"+i};p.Health=new TamagochiHealthState{Seed=TamagochiHealth.StableSeed("stat|"+i)};
            for(int k=0;k<6;k++)if(TamagochiHealth.Advance(p,300,true,config) is {Kind:"onset"}){sick++;break;}
        }
        double rate=sick/(double)population;
        check(rate>.004 && rate<.018,$"the default source makes about 1% of healthy Tamagochi ill in 30 minutes ({rate:P2} of {population})");

        // ---- Onset with a controlled generator; one illness at a time; never a re-roll on reload ----
        var a=Tamagochi("Kiki");
        var force=new Controlled((index,salt)=>salt==0 ? (index==2 ? 0 : .99) : salt==1 ? .5 : .25);
        TamagochiHealthEvent? onset=null;
        for(int i=0;i<40 && onset==null;i++)onset=TamagochiHealth.Advance(a,30,true,config,force);
        var h=a.Health!;
        check(onset is {Kind:"onset"} && h.Ill && h.Checks==3 && Math.Abs(onset.At-900)<1e-6 && h.Illness==TamagochiIllnessCatalog.All[3].Id &&
              Math.Abs(h.IllnessDuration-(config.MinDuration+.25f*(config.MaxDuration-config.MinDuration)))<.01f,
            "a controlled roll below the chance starts one illness at that check, with the configured kind and duration");
        int callsBefore=force.Calls;
        for(int i=0;i<20;i++)TamagochiHealth.Advance(a,60,true,config,new Controlled((_,_)=>0));
        check(a.Health!.Illness==TamagochiIllnessCatalog.All[3].Id && callsBefore==force.Calls,"while ill no onset check rolls: never a second illness");
        var reloaded=JsonSerializer.Deserialize<PetState>(JsonSerializer.Serialize(a))!;reloaded.Validate();
        check(reloaded.Health!.Illness==a.Health.Illness && reloaded.Health.ActiveSeconds==a.Health.ActiveSeconds && reloaded.Health.Checks==a.Health.Checks &&
              reloaded.Health.NextCheckAt==a.Health.NextCheckAt && reloaded.Health.Seed==a.Health.Seed && Math.Abs(reloaded.Health.IllnessStartedAt-a.Health.IllnessStartedAt)<1e-9,
            "save and load keep the illness, its timing, the clock and the check counter (a done check is never repeated)");
        // Determinism of the hashed source across a reload: the same check index gives the same answer.
        var b1=Tamagochi("Same");var b2=JsonSerializer.Deserialize<PetState>(JsonSerializer.Serialize(b1))!;b2.Validate();
        for(int i=0;i<400;i++){TamagochiHealth.Advance(b1,180,true,config);TamagochiHealth.Advance(b2,180,true,config);}
        check(b1.Health!.Seed==b2.Health!.Seed && b1.Health.Checks==b2.Health.Checks && b1.Health.Illness==b2.Health.Illness && b1.Health.LastIllness==b2.Health.LastIllness,
            "a reloaded copy follows exactly the same onset history (the roll is a function of seed and check number)");

        // ---- Symptoms: due times on the health clock ----
        var s=Tamagochi("Sneezy");TamagochiHealth.Infect(s,TamagochiIllnessCatalog.Cold);
        check(!TamagochiHealth.SymptomDue(s),"no symptom in the very first seconds of an illness");
        TamagochiHealth.Advance(s,TamagochiHealth.FirstSymptomDelay,true,config);
        bool due=TamagochiHealth.SymptomDue(s);TamagochiHealth.MarkSymptom(s);
        var cold=TamagochiIllnessCatalog.Find(TamagochiIllnessCatalog.Cold)!;double gap=s.Health!.NextSymptomAt-s.Health.ActiveSeconds;
        check(due && !TamagochiHealth.SymptomDue(s) && gap>=cold.MinInterval && gap<=cold.MaxInterval && s.Health.Symptoms==1,"a symptom is due after the first delay, then waits the illness's own interval");

        // ---- Natural recovery, protection, no stat/need change ----
        var r=Tamagochi("Rest");r.Fullness=40;r.Energy=20;r.Joy=33;var before=JsonSerializer.Serialize(r.Statistics);
        TamagochiHealth.Infect(r,TamagochiIllnessCatalog.Cough,600);
        TamagochiHealthEvent? recovered=null;for(int i=0;i<12 && recovered==null;i++)recovered=TamagochiHealth.Advance(r,60,true,config,new Controlled((_,_)=>0));
        check(recovered is {Kind:"recovered",Illness:"cough"} && !r.Health!.Ill && r.Health.LastOutcome==TamagochiHealthOutcome.Recovered && r.Health.Protected,"an untreated illness ends by itself after its duration and the Tamagochi is protected for a while");
        var protectedRng=new Controlled((_,_)=>0);
        for(int i=0;i<(int)(config.ProtectionSeconds/60)-1;i++)TamagochiHealth.Advance(r,60,true,config,protectedRng);
        check(!r.Health!.Ill,"no new illness during the protection period, even with a certain roll");
        for(int i=0;i<10 && !r.Health.Ill;i++)TamagochiHealth.Advance(r,60,true,config,protectedRng);
        check(r.Health.Ill,"after the protection period a certain roll makes the Tamagochi ill again");
        check(r.Fullness==40 && r.Energy==20 && r.Joy==33 && JsonSerializer.Serialize(r.Statistics)==before,"illness never changes Fullness, Energy, Joy or any ability by itself");

        // ---- No onset in a race or karate bout; the clock still runs ----
        var athlete=Tamagochi("Runner");var none=new Controlled((_,_)=>0);
        for(int i=0;i<40;i++)TamagochiHealth.Advance(athlete,60,false,config,none);
        check(!athlete.Health!.Ill && athlete.Health.Checks==8 && none.Calls==0 && Math.Abs(athlete.Health.ActiveSeconds-2400)<1e-6,"in a competition context checks pass without a roll: no illness starts in a race or karate");
        var stadium=new TamagochiSimulationContext("stadium",TamagochiRestContext.None,illnessOnset:false);
        check(!stadium.IllnessOnset && new TamagochiSimulationContext("garden",TamagochiRestContext.Garden).IllnessOnset,"the stadium's physiology context forbids onset; other contexts allow it");

        // ---- Physiology: one health step per accepted physiology step ----
        var p1=Tamagochi("Once");var garden=new TamagochiSimulationContext("garden",TamagochiRestContext.Garden);
        garden.BeginStep();p1.Physiology.Step(garden,.5f);double after1=p1.Health!.ActiveSeconds;
        p1.Physiology.Step(garden,.5f);
        var other=new TamagochiSimulationContext("academy",TamagochiRestContext.Garden);p1.Physiology.Enter(garden,()=>true);other.BeginStep();p1.Physiology.Step(other,.5f);
        check(Math.Abs(after1-.5)<1e-6 && Math.Abs(p1.Health.ActiveSeconds-.5)<1e-6,"a duplicate or foreign physiology step never advances the health clock");
        var egg=new PetState{Name="Egg",IsEgg=true};TamagochiHealth.Advance(egg,600,true,config,new Controlled((_,_)=>0));
        check(egg.Health==null || egg.Health.ActiveSeconds==0,"an egg (or a cocoon) has no health clock running");

        // ---- Diagnosis and treatment ----
        foreach(var kind in TamagochiIllnessCatalog.All)
        {
            var patient=Tamagochi("P-"+kind.Id);patient.Energy=12;patient.Fullness=8;
            TamagochiHealth.Infect(patient,kind.Id,1200);
            var d=TamagochiHealth.Diagnose(patient);
            bool cured=TamagochiHealth.Cure(patient);
            var again=TamagochiHealth.Diagnose(patient);
            check(!d.Healthy && d.Illness==kind.Id && d.Title==kind.Title && cured && again.Healthy && !patient.Health!.Ill && patient.Health.LastOutcome==TamagochiHealthOutcome.Treated &&
                  patient.Health.Protected && patient.Energy==12 && patient.Fullness==8 && patient.Health.Examinations==2,
                $"{kind.Title}: diagnosed, treated in one visit, healthy on a second examination; Energy and Fullness unchanged");
        }
        var well=Tamagochi("Well");var stats=JsonSerializer.Serialize(well.Statistics);
        check(TamagochiHealth.Diagnose(well).Healthy && !TamagochiHealth.Cure(well) && JsonSerializer.Serialize(well.Statistics)==stats,"a healthy Tamagochi is told it is healthy; nothing changes");

        // ---- Old saves ----
        var legacy=JsonNode.Parse(JsonSerializer.Serialize(Tamagochi("Legacy")))!.AsObject();legacy.Remove("Health");
        var loaded=legacy.Deserialize<PetState>()!;var statsBefore=JsonSerializer.Serialize(loaded.Statistics);double age=loaded.AgeSeconds;loaded.Validate();
        check(loaded.Health is {Ill:false,Version:1} lh && lh.Seed!=0 && lh.NextCheckAt>0 && JsonSerializer.Serialize(loaded.Statistics)==statsBefore && loaded.AgeSeconds==age,
            "an old save without health data loads healthy with a stable seed; stats and age unchanged");
        var owner=Tamagochi("Owner");owner.GardenEggs.Add(new GardenEggState{Id="res-1",Hatched=true,Tamagochi=new PetState{Name="Res"}});owner.Validate();
        check(owner.GardenEggs[0].Tamagochi!.Health!.Seed==TamagochiHealth.StableSeed("resident|res-1"),"a resident's seed comes from its stable record id");
        var bad=Tamagochi("Bad");bad.Health!.Illness="plague";bad.Validate();
        check(!bad.Health!.Ill,"an unknown illness in a save is dropped (the Tamagochi loads healthy)");

        // ---- Editor rules ----
        var e=Tamagochi("Edit");
        TamagochiHealth.ApplyEditor(e,TamagochiIllnessCatalog.Rash,900);
        TamagochiHealth.ApplyEditor(e,TamagochiIllnessCatalog.Hiccups,null);
        check(e.Health!.Illness==TamagochiIllnessCatalog.Hiccups,"the editor replaces an illness: never two at once");
        bool refused(Action act){try{act();return false;}catch(ArgumentException){return true;}}
        check(refused(()=>TamagochiHealth.ApplyEditor(e,"plague",null)) && refused(()=>TamagochiHealth.ApplyEditor(e,TamagochiIllnessCatalog.Hiccups,5)) &&
              refused(()=>TamagochiHealth.ApplyEditor(e,TamagochiIllnessCatalog.Hiccups,config.EditorMaxDuration+1)) && refused(()=>TamagochiHealth.ApplyEditor(e,"none",600)),
            "the editor refuses unknown illnesses, durations outside the range and a duration for a healthy Tamagochi");
        TamagochiHealth.ApplyEditor(e,TamagochiIllnessCatalog.Hiccups,3000);
        check(Math.Abs(e.Health.IllnessDuration-3000)<.01f,"the editor changes the duration of the current illness");
        TamagochiHealth.ApplyEditor(e,"none",null);
        check(!e.Health.Ill && e.Health.LastOutcome==TamagochiHealthOutcome.EditorCleared,"the editor makes the Tamagochi healthy");

        // ---- Medical chart: the shared sources ----
        var c=Tamagochi("Chart");c.EnsureStatistics();c.Stat("Run").Level=12;c.Stat("Run").Points=180;c.Stat("Run").Progress=45;c.Stat("Run").Grade=4;
        c.Personality!.Curious=85;c.Personality.Chatty=-60;c.Personality.Kindness=10;
        c.Athletics.Results["race-crab-pool-1"]=new SportsRecord{Entries=3,Wins=1,BestPlace=1,BestSeconds=41.5f};
        c.Athletics.Results["karate-beginner"]=new SportsRecord{Entries=2,Wins=1,BoutWins=7,BestBouts=5};
        c.Athletics.Medals.Add("karate-beginner-gold");c.Athletics.Cups.Add("karate-beginner");
        TamagochiHealth.Infect(c,TamagochiIllnessCatalog.StomachAche);
        var chart=TamagochiMedicalChart.Build("main","Default",c);
        var run=chart.Abilities.Single(x=>x.Name=="Run");
        check(chart.Abilities.Select(x=>x.Name).SequenceEqual(new[]{"Swim","Fly","Run","Power","Stamina"}) && run.Level==12 && run.Points==180 && run.Progress==45 && run.GradeLetter=="A" &&
              chart.Abilities.All(x=>x.Points==c.Stat(x.Name).Points && x.Level==c.Stat(x.Name).Level && x.Grade==c.Stat(x.Name).Grade),
            "chart: the five abilities are the shared statistics (level, points, progress, E–S grade), no formula of its own");
        check(chart.Traits.First().Label=="Curious" && chart.Traits.Any(t=>t.Label=="Quiet") && chart.Traits.All(t=>Math.Abs(t.Value)>=TamagochiMedicalChart.Marked) &&
              chart.Character.StartsWith("Curious") && !chart.Traits.Any(t=>t.Scale=="Kindness"),
            "chart: character and marked traits come from the innate personality scales the behaviour reads");
        check(chart.Alignment.Contains("Not implemented") && chart.Reincarnations.Contains("not implemented") && chart.Diagnosis=="Stomach Ache" && chart.FavoriteFruit==c.FavoriteFruit,
            "chart: alignment and reincarnation are marked as not implemented (no invented values); diagnosis and favourite fruit shown");
        check(chart.RaceWins==1 && chart.RaceLosses==2 && chart.KarateWins==1 && chart.KarateLosses==1 && chart.KarateBoutWins==7 && chart.KarateRank==c.Athletics.KarateRank &&
              chart.Medals.Single().StartsWith("Gold Medal") && chart.Cups.Single().Contains("Karate") && chart.Records.Count==2,
            "chart: records are the saved competition results (wins, losses, medals, cups, karate rank)");
        int resultsBefore=c.Athletics.Results.Count;TamagochiMedicalChart.Build("main","Default",c);
        check(c.Athletics.Results.Count==resultsBefore && JsonSerializer.Serialize(c).Contains("\"Athletics\""),"chart: building the chart keeps no copy and changes no history");

        // ---- Tamagochi Editor bridge: health published and edited ----
        string dir=Path.Combine(Path.GetTempPath(),"MoriHealthBridge-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        try
        {
            var host=Tamagochi("Mori");host.GardenEggs.Add(new GardenEggState{Id="r0",Hatched=true,Color="White",Tamagochi=new PetState{Name="Pip"}});host.Validate();
            Dictionary<string,PetState> Roster(){var d=new Dictionary<string,PetState>{{"main",host}};foreach(var g in host.GardenEggs)d[g.Id]=g.Tamagochi!;return d;}
            var roster=Roster();var bridge=new TamagochiEditorBridge(dir);bridge.Poll(roster,true);
            string statePath=Path.Combine(dir,"tamagochi-editor-state.json"),requestPath=Path.Combine(dir,"tamagochi-editor-request.json");
            JsonNode State()=>JsonNode.Parse(File.ReadAllText(statePath))!;
            JsonNode Row(string id)=>State()["tamagochi"]!.AsArray().First(x=>x!["id"]!.GetValue<string>()==id)!;
            check(Row("r0")["health"]!["illness"]!.GetValue<string>()=="none" && State()["healthCatalog"]!["illnesses"]!.AsArray().Count==6 &&
                  Math.Abs(State()["healthCatalog"]!["baseChancePer30Minutes"]!.GetValue<double>()-.01)<1e-9,"editor: health and the illness catalog are published");
            int n=0;
            PetState? Send(string target,JsonObject section)
            {
                var request=new JsonObject{["session"]=State()["session"]!.GetValue<string>(),["id"]="health-"+(++n),["target"]=target,["health"]=section};
                File.WriteAllText(requestPath,request.ToJsonString());
                var updated=bridge.Poll(roster,true);
                if(updated!=null){if(target=="main")host=updated;else host.GardenEggs.Single(g=>g.Id==target).Tamagochi=updated;roster=Roster();}
                return updated;
            }
            var ill=Send("r0",new JsonObject{["illness"]="cold",["durationSeconds"]=1800});
            check(ill?.Health is {Illness:"cold"} ih && Math.Abs(ih.IllnessDuration-1800)<.01f && Row("r0")["health"]!["title"]!.GetValue<string>()=="Cold" &&
                  State()["status"]!.GetValue<string>()=="Applied","editor: an illness with its duration is applied to the chosen Tamagochi (by id)");
            check(Send("r0",new JsonObject{["illness"]="cough"})?.Health is {Illness:"cough"} && Row("main")["health"]!["illness"]!.GetValue<string>()=="none","editor: a second illness replaces the first; other Tamagochi untouched");
            check(Send("r0",new JsonObject{["illness"]="cough",["durationSeconds"]=1})==null && State()["status"]!.GetValue<string>().Contains("duration"),"editor: an out-of-range duration is refused");
            check(Send("r0",new JsonObject{["illness"]="flu"})==null && State()["status"]!.GetValue<string>().Contains("Unknown illness"),"editor: an unknown illness is refused");
            check(Send("r0",new JsonObject{["illness"]="none",["extra"]=1})==null && State()["status"]!.GetValue<string>().Contains("Unknown health field"),"editor: unknown health fields are refused");
            var healed=Send("r0",new JsonObject{["illness"]="none"});
            check(healed?.Health is {Ill:false} && Row("r0")["health"]!["symptomActive"]!.GetValue<bool>()==false && Row("r0")["health"]!["lastOutcome"]!.GetValue<string>()=="EditorCleared",
                "editor: Healthy clears the illness and no symptom stays active");
        }
        finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
    }
}
