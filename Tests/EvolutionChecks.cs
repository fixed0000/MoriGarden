using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Mori;

// G.9A: stage, specialization, Alignment and abilities are independent; the first cocoon decides the specialization for
// good; the Chaos form keeps both; older saves open as before.
internal static class EvolutionChecks
{
    private static PetState Child(params (string Ability,int Practice)[] practice)
    {
        var p=PetState.NewEgg(new Random(5));p.GardenEggs.Clear();p.Hatch();
        foreach(var (ability,amount) in practice)p.TrainProgress(ability,amount,new Random(3));
        return p;
    }
    private static void Grow(PetState p){p.AdvanceLife(PetState.FirstEvolutionSeconds);p.AdvanceLife(9);}
    internal static void Run(Action<bool,string> check)
    {
        // ---- What the player is told about a child. ----
        var plain=Child(("Swim",900));var diver=Child(("Swim",1200));
        check(plain.LeaningTo==PetState.Normal && TamagochiMedicalChart.EvolutionTypeOf(plain).Contains("no clear gift") && diver.LeaningTo=="Swim" && TamagochiMedicalChart.EvolutionTypeOf(diver).Contains("towards Swim"),"the chart tells what a child is growing towards");
        diver.TrainProgress("Run",1800,new Random(3));check(diver.LeaningTo=="Run","other practice changes it while it is a child");
        Grow(diver);check(diver.LeaningTo=="" && diver.Specialization=="Run" && TamagochiMedicalChart.EvolutionTypeOf(diver)=="Swift · Run type","grown up, only the type remains");

        // ---- All fifteen combinations, grown and Chaos, through the real cocoons and a save. ----
        string dir=Path.Combine(Path.GetTempPath(),"MoriEvolution-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        try
        {
            foreach(string type in PetState.Specializations)
            foreach(var (alignment,value) in new[]{("Light",64f),("Neutral",-12f),("Dark",-71f)})
            {
                string who=type+"/"+alignment;
                var p=type==PetState.Normal ? Child() : Child((type,1050));p.AlignmentValue=value;
                bool ok=p.Stage=="Child" && p.Specialization=="" && p.Alignment==alignment;
                Grow(p);ok&=p.Stage=="Adult" && p.Specialization==type && p.Alignment==alignment && p.AlignmentValue==value && p.LifeStage=="Adult";
                check(ok,$"{who}: the first cocoon gives the type and leaves the Alignment alone");
                PetState Saved(string name){string path=Path.Combine(dir,name+".json");SaveStore.Save(path,p);var back=SaveStore.Load(path,out string warning);return warning=="" ? back : throw new Exception(warning);}
                var adult=Saved("adult");
                check(adult.Stage=="Adult" && adult.Specialization==type && adult.AlignmentValue==value && adult.Form==p.Form && JsonSerializer.Serialize(adult.Statistics)==JsonSerializer.Serialize(p.Statistics),$"{who}: the adult is the same after a save");
                string stats=JsonSerializer.Serialize(p.Statistics);
                check(p.BeginChaosCocoon(ChaosEvolutionSource.Test) && p.InCocoon && !p.CanAct && p.LifeStage=="Cocoon" && p.Stage=="Adult" && Saved("cocoon") is {InCocoon:true,ChaosCocoon:true,Stage:"Adult"},$"{who}: the Chaos cocoon closes and survives a save");
                check(!p.AdvanceLife(8.5f) && p.AdvanceLife(.5f) && p.Stage=="Chaos" && p.LifeStage=="Chaos" && p.CanAct && !p.ChaosCocoon,$"{who}: the Chaos form emerges after its cocoon");
                var chaos=Saved("chaos");
                check(new[]{p,chaos}.All(x=>x.Stage=="Chaos" && x.Specialization==type && x.Alignment==alignment && x.AlignmentValue==value) && JsonSerializer.Serialize(p.Statistics)==stats,$"{who}: the Chaos form keeps type, Alignment and abilities, also after a save");
            }
            // ---- Older saves: only the former field. ----
            foreach(var (form,stage,type) in new[]{("seed","Child",""),("bloom","Adult","Normal"),("tide","Adult","Swim"),("comet","Adult","Fly"),("swift","Adult","Run"),("stone","Adult","Power")})
            {
                string path=Path.Combine(dir,"old-"+form+".json");
                File.WriteAllText(path,"{\"Name\":\"Old\",\"Form\":\""+form+"\",\"Power\":700,\"AdultSeconds\":50,\"GardenEggs\":[{\"Id\":\"r1\",\"Hatched\":true,\"Color\":\"Red\",\"Tamagochi\":{\"Name\":\"Res\",\"Form\":\""+form+"\",\"Swim\":600}}]}");
                var old=SaveStore.Load(path,out string warning);var r=old.GardenEggs[0].Tamagochi!;
                string mine=type is "Swim" or "Fly" or "Run" ? "Normal" : type,theirs=type is "Power" or "Fly" or "Run" ? "Normal" : type; // Power 70 and Swim 60: the other types were never earned
                check(warning=="" && old.Stage==stage && old.Specialization==mine && r.Stage==stage && r.Specialization==theirs && old.Alignment=="Neutral" && old.AlignmentValue==0,$"an older save with the form {form} opens as {stage}: {mine} and {theirs}, a type only where the ability has its ten levels");
                SaveStore.Save(path,old);var again=JsonNode.Parse(File.ReadAllText(path))!;
                check(again["Form"]!.GetValue<string>()==old.Form && again["Stage"]!.GetValue<string>()==stage && again["ChaosCocoon"]==null,"the older field is still written for older versions");
            }
            // A type without its ten levels is taken back when the garden is opened; one that was earned, or set in the Editor, stays.
            foreach(var (level,hand,kept) in new[]{(2,false,false),(9,false,false),(10,false,true),(40,false,true),(2,true,true)})
            foreach(string stage in new[]{"Adult","Chaos"})
            {
                string path=Path.Combine(dir,"earned.json");var p=Child();p.Stat("Run").Level=level;p.Stat("Swim").Level=50;p.Stage=stage;p.Specialization="Run";p.SpecializationByHand=hand;string stats=JsonSerializer.Serialize(p.Statistics);
                SaveStore.Save(path,p);var back=SaveStore.Load(path,out string warning);
                check(warning=="" && back.Specialization==(kept ? "Run" : "Normal") && back.Stage==stage && back.Name==p.Name && JsonSerializer.Serialize(back.Statistics)==stats,$"{stage} with Run at level {level}{(hand ? ", set by hand" : "")}: the type {(kept ? "stays" : "goes back to Normal")}, the abilities stay");
            }
            foreach(string bad in new[]{"\"Form\":\"dragon\"","\"Form\":\"tide\",\"IsEgg\":true","\"Form\":\"tide\",\"CocoonSeconds\":4","\"Stage\":\"Elder\"","\"Form\":\"tide\",\"Specialization\":\"Stamina\""})
            {
                string path=Path.Combine(dir,"bad.json");string text="{\"Name\":\"Bad\",\"AgeSeconds\":1,"+bad+"}";File.WriteAllText(path,text);
                bool refused=false;try{SaveStore.Load(path,out _);}catch(SaveLoadException){refused=true;}
                check(refused && File.ReadAllText(path)==text,"a damaged stage is refused and the file is kept: "+bad);
            }
        }
        finally{Directory.Delete(dir,true);}

        // ---- What stands out clearly, and what does not. ----
        string Type(params (string,int)[] practice){var p=Child(practice);Grow(p);return p.Specialization;}
        check(Type()=="Normal","a child that practised nothing becomes Normal");
        check(Type(("Fly",400))=="Normal" && Type(("Fly",999))=="Normal" && Type(("Fly",1000))=="Fly","less than ten whole levels of practice are not a specialization");
        check(Type(("Fly",1400),("Run",1400))=="Normal" && Type(("Fly",1400),("Run",1350))=="Normal" && Type(("Fly",1400),("Run",1130))=="Normal","two abilities close to each other leave the Pet Normal");
        check(Type(("Fly",1400),("Run",1100))=="Fly" && Type(("Fly",1100),("Run",1400))=="Run","a clear lead decides, whichever ability it is");
        check(Type(("Fly",1000),("Run",850))=="Normal" && Type(("Fly",1000),("Run",800))=="Fly","at a high level the lead must be a fifth of the best ability");
        check(Type(("Swim",1300),("Fly",1300),("Run",1300),("Power",1300))=="Normal","an all-round child is Normal");
        check(Type(("Stamina",5000))=="Normal" && Type(("Stamina",5000),("Power",1000))=="Power","Stamina is no type and does not stand in the way of one");
        check(Type(("Luck",5000),("Intelligence",5000))=="Normal","the hidden abilities are no type either");
        var gifted=Child();gifted.Stat("Swim").Grade=5;foreach(string other in new[]{"Fly","Run","Power"})gifted.Stat(other).Grade=0;Grow(gifted);
        check(gifted.Specialization=="Normal","an inborn grade alone is not practice");
        var last=Child(("Run",1500));last.RecentAnimalSkill="Swim";Grow(last);check(last.Specialization=="Run","the last animal does not outweigh the whole childhood");
        var graded=Child(("Fly",1300));foreach(string n in TamagochiStatistics.Names)graded.Stat(n).Grade=2;Grow(graded);
        check(graded.Stat("Fly").Grade==3 && graded.Stat("Stamina").Grade==2,"the type's own grade rises once, as before");

        // ---- A child shows it little by little. ----
        TamagochiSprout Seen(float mood,params (string,int)[] practice){var p=Child(practice);p.AlignmentValue=mood;return TamagochiSprout.Of(p);}
        check(Seen(0)==default && Seen(0,("Swim",500),("Fly",500),("Run",500),("Power",500))==default,"a child with nothing ahead of the rest looks like any child");
        bool grows=true;float was=0;for(int level=1;level<=10;level++){float now=Seen(0,("Fly",level*100)).Fly;grows&=now>was && now-was<.11f;was=now;}
        check(grows && was==1,"every level shows a little more, up to the ten that make a type");
        check(Seen(0,("Fly",600),("Run",300)) is var both && both.Fly>both.Run && both.Fly<Seen(0,("Fly",600)).Fly && both.Swim==0,"what counts is how far an ability is ahead of the others");
        bool every=true;for(int v=0;v<40;v++)every&=Seen(v+1).Mood>Seen(v).Mood && Seen(-v-1).Mood<Seen(-v).Mood;check(every && Seen(100).Mood==1 && Seen(-100).Mood==-1,"every point of Alignment shows a little, both ways");
        var opened=Child(("Fly",1300));opened.AlignmentValue=60;Grow(opened);check(TamagochiSprout.Of(opened)==default,"the cocoon takes the look of a child away");

        // ---- Fixed for good. ----
        var firm=Child(("Fly",1300));Grow(firm);
        foreach(string ability in new[]{"Swim","Run","Power","Stamina"})for(int i=0;i<60;i++)firm.TrainProgress(ability,100,new Random(i));
        for(int i=0;i<40;i++)firm.TrainWithSpecies("bear-cub",new Random(i));
        firm.AdvanceLife(PetState.SecondEvolutionSeconds);
        check(firm.DominantAbility!="Fly" && firm.Specialization=="Fly" && firm.LifeStage=="Second evolution" && !firm.Evolve() && !firm.BeginGrowingCocoon(),"later training, animals and the second evolution never change the type");
        firm.BeginChaosCocoon(ChaosEvolutionSource.Test);firm.AdvanceLife(9);for(int i=0;i<30;i++)firm.TrainWithSpecies("penguin",new Random(i));
        check(firm.Stage=="Chaos" && firm.Specialization=="Fly" && !firm.AdvanceLife(500000) && firm.Stage=="Chaos","neither the Chaos form nor its later training changes it, and nothing comes after it");
        firm.AgeSeconds=PetState.SecondsPerTamagochiYear*50d;check(firm.CanAct && firm.StatReincarnations==0,"no death and no reincarnation");

        // ---- The Chaos form is never natural yet. ----
        var egg=PetState.NewEgg(new Random(1));var young=Child();
        check(!egg.BeginChaosCocoon(ChaosEvolutionSource.Test) && !young.BeginChaosCocoon(ChaosEvolutionSource.Editor) && egg.IsEgg && young.CanAct,"an egg and a child cannot take the Chaos form");
        var ripe=Child(("Swim",1300));Grow(ripe);ripe.AlignmentValue=100;ripe.Joy=ripe.Fullness=ripe.Energy=100;
        check(!ChaosEvolution.Check(ripe,ChaosEvolutionSource.Natural).Available && !ripe.BeginChaosCocoon(ChaosEvolutionSource.Natural),"the natural way is closed until its conditions are agreed");
        for(int i=0;i<200;i++)ripe.AdvanceLife(3600);
        check(ripe.Stage=="Adult" && !ripe.InCocoon,"two hundred garden hours never start a Chaos cocoon");
        check(ripe.BeginChaosCocoon(ChaosEvolutionSource.Editor) && !ripe.BeginChaosCocoon(ChaosEvolutionSource.Editor) && !ripe.Evolve(),"one Chaos cocoon at a time, and it cannot be opened early");

        // ---- Alignment: slowly, from what the player does. ----
        var kind=Child();for(int i=0;i<5;i++)kind.Pet();
        check(kind.AlignmentValue>1.5f && kind.Alignment=="Neutral","a few kindnesses are a beginning, not an Alignment");
        int days=5;for(;kind.Alignment!="Light" && days<1000;days++)kind.Pet();
        check(days is >50 and <120 && kind.RelationshipWith()>0,"steady care makes a Pet Light");
        var hurt=Child();int throws=0;for(;hurt.Alignment!="Dark" && throws<1000;throws++)hurt.Upset(TamagochiUpset.Thrown,"throw-"+throws);
        check(throws is >10 and <60,"being thrown again and again makes it Dark");
        for(int i=0;i<200 && hurt.Alignment=="Dark";i++)hurt.Pet();check(hurt.Alignment=="Neutral","care brings it back");
        var grown=Child();Grow(grown);grown.Pet();var small=Child();small.Pet();check(Math.Abs(grown.AlignmentValue*2-small.AlignmentValue)<1e-4f,"a grown Pet changes at half the pace");
        var friend=Child();friend.ChangeRelationship(20,"resident-1");check(friend.AlignmentValue==0,"other Pets do not form the Alignment");
        var set=Child();set.AlignmentValue=40;set.BeginGrowingCocoon();set.ChangeRelationship(-50);check(set.AlignmentValue==40,"nothing changes inside a cocoon");
        set.AdvanceLife(9);set.BeginChaosCocoon(ChaosEvolutionSource.Test);set.AdvanceLife(9);set.ChangeRelationship(-90);check(set.AlignmentValue==40,"the Chaos form keeps its Alignment");
        var before=Child(("Run",1200));string abilities=JsonSerializer.Serialize(before.Statistics);before.AlignmentValue=-80;check(JsonSerializer.Serialize(before.Statistics)==abilities && before.DominantAbility=="Run","the Alignment touches neither abilities nor type");

        // ---- The editor's bridge. ----
        // The look: decided when a cocoon opens, the same until the next one, kept in a save and found again for an old one.
        {
            var p=new PetState{IsEgg=false};p.Stat("Fly").Level=16;p.AlignmentValue=50;p.ChildSeconds=PetState.FirstEvolutionSeconds;
            check(p.FormAlignment=="Neutral" && p.LookAlignment==null,"a child has no look of an Alignment yet");
            p.AdvanceLife(.1f);p.AdvanceLife(9);check(p is {Stage:"Adult",Specialization:"Fly",FormAlignment:"Light"},"the look is that of the moment the cocoon opened");
            p.AlignmentValue=-80;p.AdvanceLife(60);check(p.Alignment=="Dark" && p.FormAlignment=="Light","later treatment changes the Alignment, not the look");
            var saved=JsonSerializer.Serialize(p);var again=JsonSerializer.Deserialize<PetState>(saved)!;again.Validate();check(again.FormAlignment=="Light" && again.Alignment=="Dark","the look is in the save");
            var node=JsonNode.Parse(saved)!.AsObject();node.Remove("LookAlignment");var old=JsonSerializer.Deserialize<PetState>(node.ToJsonString())!;old.Validate();old.AlignmentValue=90;check(old.FormAlignment=="Dark","a save from before the looks takes the one of its Alignment and keeps it");
            node["LookAlignment"]="Odd";var odd=JsonSerializer.Deserialize<PetState>(node.ToJsonString())!;odd.Validate();check(odd.FormAlignment=="Dark","an unknown look is replaced");
            check(p.BeginChaosCocoon(ChaosEvolutionSource.Test) && p.FormAlignment=="Light","a closed cocoon still keeps the old look");p.AdvanceLife(9);check(p is {Stage:"Chaos",Specialization:"Fly",FormAlignment:"Dark"},"the Chaos cocoon looks at the Alignment anew");
        }
        string box=Path.Combine(Path.GetTempPath(),"MoriEvolutionEditor-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(box);
        try
        {
            var owner=Child(("Power",1300));owner.GardenEggs.Add(new(){Id="r1",Hatched=true,Tamagochi=Child(("Run",1200))});
            var bridge=new TamagochiEditorBridge(box);var roster=new System.Collections.Generic.Dictionary<string,PetState>{["main"]=owner,["r1"]=owner.GardenEggs[0].Tamagochi!};
            bridge.Poll(roster,true);int n=0;
            JsonNode State()=>JsonNode.Parse(File.ReadAllText(Path.Combine(box,"tamagochi-editor-state.json")))!;
            string Send(string target,object body)
            {
                var request=JsonSerializer.SerializeToNode(body)!.AsObject();request["session"]=State()["session"]!.GetValue<string>();request["id"]="e"+n++;request["target"]=target;
                File.WriteAllText(Path.Combine(box,"tamagochi-editor-request.json"),request.ToJsonString());
                var next=bridge.Poll(roster,true);if(next!=null && target=="r1")owner.GardenEggs[0].Tamagochi=next;return State()["status"]!.GetValue<string>();
            }
            JsonNode Life(string id)=>State()["tamagochi"]!.AsArray().Single(t=>t!["id"]!.GetValue<string>()==id)!["lifeCycle"]!;
            check(Life("main")["form"]!.GetValue<string>()=="Child" && Life("main")["dominantAbility"]!.GetValue<string>()=="Power" && Life("main")["development"]!["Power"]!.GetValue<int>()==1300,"the editor sees stage, practice and what the cocoon would choose");
            check(Send("main",new{patch=new{Specialization="Fly"}}).Contains("cocoon decides") && roster["main"].Specialization=="","a child cannot be given a specialization");
            check(Send("main",new{evolution=new{cocoon="chaos"}}).Contains("Only an adult"),"the editor does not close a child in a Chaos cocoon");
            check(Send("main",new{evolution=new{cocoon="grow"}})=="Applied" && roster["main"].InCocoon,"the editor starts the growing-up cocoon");
            roster["main"].AdvanceLife(9);bridge.Poll(roster,true);check(roster["main"] is {Stage:"Adult",Specialization:"Power"} && Life("main")["specialization"]!.GetValue<string>()=="Power","it opens with the practised type");
            foreach(string type in PetState.Specializations)foreach(float value in new[]{90f,0f,-90f})foreach(string stage in new[]{"Adult","Chaos"})
            {
                string status=Send("r1",new{patch=new{Specialization=type,AlignmentValue=value,Stage=stage}});var r=roster["r1"];
                check(status=="Applied" && r.Stage==stage && r.Specialization==type && r.AlignmentValue==value && r.CanAct,$"the editor sets {stage} {type} {r.Alignment}");
            }
            check(Send("r1",new{patch=new{AlignmentValue=101}}).Contains("between") && Send("r1",new{patch=new{Specialization="Stamina"}})!="Applied" && Send("r1",new{patch=new{Stage="Elder"}})!="Applied" && Send("r1",new{evolution=new{cocoon="chaos"}}).Contains("Already"),"values outside the design are refused");
            check(Send("r1",new{patch=new{Stage="Child"}})=="Applied" && roster["r1"] is {Stage:"Child",Specialization:"",ChildSeconds:0} && !roster["r1"].AdvanceLife(1),"moved back to a child it starts its childhood anew and does not grow up at once");
            check(Send("r1",new{patch=new{Stage="Egg"}})=="Applied" && roster["r1"] is {IsEgg:true,EggSeconds:28} && Send("r1",new{patch=new{Stage="Adult"}})=="Applied" && roster["r1"] is {IsEgg:false,Specialization:"Run"},"an egg and a grown Pet of its practised type");
            check(Send("r1",new{evolution=new{cocoon="chaos"}})=="Applied" && roster["r1"].ChaosCocoon && Life("r1")["cocoon"]!.GetValue<string>()=="chaos","the editor starts the Chaos cocoon");
            roster["r1"].AdvanceLife(9);bridge.Poll(roster,true);check(Life("r1")["form"]!.GetValue<string>()=="Chaos" && Life("r1")["evolutionProgress"]!.GetValue<float>()==1 && roster["r1"].Specialization=="Run","the Chaos form of the same type emerges");
        }
        finally{Directory.Delete(box,true);}
    }
}
