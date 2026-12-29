using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Mori;

internal static class GeneticsChecks
{
    // Genes alone: the rules, many times over.
    private static TamagochiGenome Pet(string c1,string c2,string t1=TamagochiGenome.Mono,string t2=TamagochiGenome.Mono,bool s1=false,bool s2=false,int r1=0,int r2=0)
    {
        var random=new Random(5);var g=new TamagochiGenome{Colour=new(c1,c2,TamagochiGenome.ShowColour(c1,c2,random)),Tone=new(t1,t2,t1),Shiny=new(s1,s2,s1 || s2)};
        foreach(string name in TamagochiStatistics.Names)g.Ranks[name]=new(r1,r2,Math.Max(r1,r2));return g;
    }
    private static void Rules(Action<bool,string> check)
    {
        const int many=20000;var random=new Random(12345);
        double Share(TamagochiGenome a,TamagochiGenome b,Func<TamagochiGenome,bool> what)=>Enumerable.Range(0,many).Count(_=>what(TamagochiGenome.Child(a,b,random)))/(double)many;
        bool Near(double got,double want)=>Math.Abs(got-want)<.02;
        check(TamagochiGenome.Colours.Length==14 && TamagochiGenome.Colours.Distinct().Count()==14 && TamagochiGenome.Colours.Select(TamagochiGenome.ColourTitle).SequenceEqual(new[]{"Normal","White","Red","Blue","Yellow","Pink","Purple","Sky Blue","Orange","Green","Brown","Grey","Lime Green","Black"}),"the fourteen colours");
        check(TamagochiGenome.Colours.All(c=>TamagochiGenome.NameFor(c).Length<=18),"every newborn has a name that fits");
        // Colour.
        double red=Share(Pet("Red","Red"),Pet("Blue","Blue"),g=>g.Colour.Shown=="Red");
        check(Near(red,.5),$"two colours are equal: a red and a blue parent have red and blue children, half and half ({red:0.000})");
        check(Share(Pet("Red","Red"),Pet("Blue","Blue"),g=>g.Colour.Shown is not ("Red" or "Blue"))==0,"red and blue never mix into purple");
        check(Share(Pet("Normal","Normal"),Pet("Green","Green"),g=>g.Colour.Shown=="Green")==1,"Normal is recessive: with one other colour that one always shows");
        double hidden=Share(Pet("Normal","Green"),Pet("Normal","Green"),g=>g.Colour.Shown=="Normal");
        check(Near(hidden,.25),$"two green parents who carry Normal have a Normal child in one case of four ({hidden:0.000})");
        // Tone and Shiny, each by itself.
        double two=Share(Pet("Red","Red",TamagochiGenome.Two,TamagochiGenome.Two),Pet("Red","Red"),g=>g.TwoTone);check(Near(two,.5),$"Mono-tone and Two-tone are equal ({two:0.000})");
        double shiny=Share(Pet("Red","Red",s1:true),Pet("Red","Red"),g=>g.Shiny.Shown);check(Near(shiny,.5),$"one shiny allele: half of the children are shiny ({shiny:0.000})");
        check(Share(Pet("Red","Red",s1:true,s2:true),Pet("Red","Red"),g=>g.Shiny.Shown && !g.Shiny.Pure)==1,"Shiny is dominant: every child of a pure shiny parent shines and carries the other allele");
        double both=Share(Pet("Red","Red",TamagochiGenome.Two,TamagochiGenome.Two,true),Pet("Red","Red"),g=>g.TwoTone && g.Shiny.Shown);check(Near(both,.25),$"tone and shine are inherited independently ({both:0.000})");
        // Ranks.
        double high=Share(Pet("Red","Red",r1:5,r2:5),Pet("Red","Red",r1:1,r2:1),g=>g.Ranks["Run"].Shown==5);check(Near(high,.75),$"of two different ranks the higher shows in three cases of four ({high:0.000})");
        check(Share(Pet("Red","Red",r1:5,r2:5),Pet("Red","Red",r1:1,r2:1),g=>TamagochiStatistics.Names.Any(n=>g.Ranks[n].Shown is not (1 or 5)))==0,"no rank appears that neither parent carries");
        check(Share(Pet("Red","Red",r1:3,r2:3),Pet("Red","Red",r1:3,r2:3),g=>g.Ranks["Swim"].Shown==3)==1,"parents of one rank have children of that rank");
        double luck=Share(Pet("Red","Red",r1:200,r2:200),Pet("Red","Red",r1:40,r2:40),g=>g.Ranks["Luck"].Shown==200);check(Near(luck,.75),$"Luck and Intelligence follow the same rule ({luck:0.000})");
        // A trait that was not seen for generations comes out again: grandparent Normal, two green generations, a Normal grandchild.
        var elder=Pet("Normal","Normal",r1:5,r2:5);var green=Pet("Green","Green");bool found=false;
        for(int i=0;i<200 && !found;i++)
        {
            var son=TamagochiGenome.Child(elder,green,random);var daughter=TamagochiGenome.Child(elder,green,random);
            check(son.Colour.Shown=="Green" && daughter.Colour.Shown=="Green","the second generation hides Normal");
            var next=Enumerable.Range(0,8).Select(_=>TamagochiGenome.Child(son,daughter,random)).ToArray();
            found=next.Any(g=>g.Colour.Shown=="Normal" && g.Colour.Pure);
        }
        check(found,"a hidden colour comes out again in the third generation");
        // Every colour reaches any later generation only from somebody who carried it.
        var line=new List<TamagochiGenome>{Pet("Red","Black"),Pet("Normal","Lime Green"),Pet("Cyan","Pink",TamagochiGenome.Two,TamagochiGenome.Mono,true)};var allowed=line.SelectMany(g=>new[]{g.Colour.First,g.Colour.Second}).ToHashSet();
        for(int i=0;i<400;i++){int x=random.Next(line.Count),y=random.Next(line.Count);if(x!=y)line.Add(TamagochiGenome.Child(line[x],line[y],random));}
        check(line.All(g=>allowed.Contains(g.Colour.First) && allowed.Contains(g.Colour.Second) && (g.Colour.Shown==g.Colour.First || g.Colour.Shown==g.Colour.Second)),"through many generations no colour appears from nowhere");
        // Growing up.
        foreach(var (skill,ability) in new[]{("Swim","Swim"),("Fly","Fly"),("Run","Run"),("Power","Power"),("","Stamina")})
        {
            var pet=PetState.NewEgg();pet.Hatch();pet.EnsureStatistics();foreach(string n in TamagochiStatistics.Names)pet.Stat(n).Grade=TamagochiStatistics.Hidden(n) ? 90 : 2;
            pet.Genome=TamagochiGenome.Founder(pet,"Red");if(skill.Length>0)pet.TrainProgress(skill,3000,new Random(1));pet.ChildSeconds=PetState.FirstEvolutionSeconds;
            check(pet.Evolve() && pet.Stat(ability).Grade==3 && TamagochiStatistics.Names.Where(n=>n!=ability).All(n=>pet.Stat(n).Grade==(TamagochiStatistics.Hidden(n) ? 90 : 2)),$"the first cocoon raises {ability} by one rank ({pet.Specialization})");
            check(pet.Genome.Raised==ability && pet.Genome.Ranks[ability] is {First:3,Second:2,Shown:2},"the raised rank can be inherited; the rank it was born with stays written down");
            check(TamagochiGenome.Child(pet.Genome,pet.Genome,new Random(2)).Raised=="","a child has its own cocoon before it");
        }
        var best=PetState.NewEgg();best.Hatch();best.EnsureStatistics();best.Stat("Run").Grade=5;best.Genome=TamagochiGenome.Founder(best,"Red");best.TrainProgress("Run",13000,new Random(1));best.ChildSeconds=PetState.FirstEvolutionSeconds;
        check(best.Evolve() && best.Stat("Run").Grade==5 && best.Genome.Ranks["Run"].First==5,"S is the highest rank");
        int[] Now(PetState p)=>TamagochiStatistics.Names.Select(n=>p.Stat(n).Grade).ToArray();var before=Now(best);best.MoveToStage(PetState.Chaos);check(Now(best).SequenceEqual(before),"the Chaos form raises nothing a second time");
        best.MoveToStage(PetState.Child);best.ChildSeconds=PetState.FirstEvolutionSeconds;best.Evolve();check(Now(best).SequenceEqual(before),"nobody is raised twice in one life");
        // Older saves.
        var old=PetState.NewEgg();old.Hatch();old.EnsureStatistics();old.Genome=null;old.GardenEggs.Clear();old.GardenEggs.Add(new(){Id="r1",Color="Cyan",Hatched=true,Tamagochi=new PetState()});old.GardenEggs[0].Tamagochi!.GardenEggs.Clear();
        SaveIntegrity.Validate(old);var given=old.GardenEggs[0].Tamagochi!.Genome!;
        check(old.Genome is {TwoTone:true,Shiny.Shown:false,Colour:{Pure:true,Shown:"Normal"}} && given is {TwoTone:false,Shiny.Shown:false,Colour:{Pure:true,Shown:"Cyan"}} && TamagochiStatistics.Names.All(n=>given.Ranks[n].Pure && given.Ranks[n].First==old.GardenEggs[0].Tamagochi!.Stat(n).Grade),"a garden from before the genes gets them from what its Pets are, and none of them looks different");
        string once=JsonSerializer.Serialize(old);SaveIntegrity.Validate(old);check(JsonSerializer.Serialize(old)==once,"written once, the genes are not drawn again");
        old.GardenEggs[0].Tamagochi!.Genome!.Colour.Shown="Plaid";old.GardenEggs[0].Tamagochi!.Genome!.Ranks["Run"].First=99;old.GardenEggs[0].Tamagochi!.Genome!.Ranks.Remove("Fly");SaveIntegrity.Validate(old);
        check(given.Colour.Shown=="Cyan" && given.Ranks["Run"].First==5 && given.Ranks.ContainsKey("Fly"),"damaged genes are put right without touching the Pet");
        old.GardenEggs[0].Color="Red";SaveIntegrity.Validate(old);check(given.Colour is {First:"Red",Second:"Red",Shown:"Red"},"a colour set by an older editor is the one that shows");
        // The editor: alleles are set by hand, what shows still follows the rules, and nothing else of the Pet changes.
        var edited=PetState.NewEgg();edited.Hatch();edited.EnsureStatistics();edited.Stat("Run").Grade=2;edited.GardenEggs.Clear();edited.Genome=TamagochiGenome.Founder(edited,"Red");string body=JsonSerializer.Serialize(edited.Statistics);
        void Edit(string json)=>TamagochiEditorDna.Apply(edited,"Red",System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject());
        bool Refused(string json){string was=JsonSerializer.Serialize(edited.Genome);try{Edit(json);}catch(ArgumentException){edited.Genome=JsonSerializer.Deserialize<TamagochiGenome>(was);return true;}return false;}
        Edit("{\"colour\":{\"first\":\"Normal\",\"second\":\"Cyan\"},\"shiny\":{\"second\":true},\"tone\":{\"second\":\"Two-tone\",\"shown\":\"Two-tone\"},\"ranks\":{\"Fly\":{\"first\":5,\"second\":0,\"shown\":0},\"Luck\":{\"first\":250}}}");
        check(edited.Genome is {TwoTone:true,Shiny:{First:false,Second:true,Shown:true},Colour:{First:"Normal",Second:"Cyan",Shown:"Cyan"}} && edited.Genome.Ranks["Fly"] is {First:5,Second:0,Shown:0} && edited.Genome.Ranks["Luck"].First==250 && JsonSerializer.Serialize(edited.Statistics)==body,"the editor writes both alleles; the abilities stay");
        check(Refused("{\"colour\":{\"shown\":\"Normal\"}}") && Refused("{\"colour\":{\"first\":\"Gold\"}}") && Refused("{\"shiny\":{\"shown\":false}}") && Refused("{\"tone\":{\"first\":\"Three-tone\"}}") && Refused("{\"ranks\":{\"Run\":{\"first\":6}}}") && Refused("{\"ranks\":{\"Run\":{\"first\":1,\"second\":1,\"shown\":4}}}") && Refused("{\"colour\":3}") && Refused("{\"colour\":{\"first\":null}}") && Refused("{\"horns\":{}}"),"genes the rules do not allow are refused");
        foreach(string colour in TamagochiGenome.Colours)foreach(string stage in PetState.Stages)
        {var look=new TamagochiEditorLook(colour,true,false,stage,stage is "Adult" or "Chaos" ? "Fly" : "Normal",stage=="Egg" ? "Neutral" : "Dark");var sitter=look.Sitter();check(TamagochiEditorLook.Parse(look.Key)==look && TamagochiEditorLook.Of(sitter,sitter.Genome!)==look,"a look and its picture have one name: "+look.Key);}
        check(TamagochiEditorLook.Parse("..\\x_two_plain_Child_Normal_Light")==null && TamagochiEditorLook.Parse("Red_two_plain_Child_Normal")==null,"a look nobody knows has no file");
        // A shop egg is pure in its coat.
        var shop=TamagochiGenome.Fresh(TamagochiStatistics.Fresh(new Random(3)),"Black",true,new Random(4));check(shop is {TwoTone:false,Colour:{Pure:true,Shown:"Black"},Shiny:{Pure:true,Shown:true}},"an egg from the shop is pure and Mono-tone, a shiny one pure shiny");
    }
    internal static void Run(Action<bool,string> check)
    {
        Rules(check);
        var a=PetState.NewEgg();var b=PetState.NewEgg();a.GardenEggs.Clear();b.GardenEggs.Clear();a.Hatch();b.Hatch();
        foreach(string name in TamagochiStatistics.Names)
        {a.Stat(name).Grade=TamagochiStatistics.Hidden(name) ? 180 : 4;b.Stat(name).Grade=TamagochiStatistics.Hidden(name) ? 100 : 1;a.Stat(name).Level=b.Stat(name).Level=50;a.Stat(name).Points=b.Stat(name).Points=1000;a.Stat(name).Progress=b.Stat(name).Progress=55;}
        foreach(var trait in typeof(TamagochiPersonality).GetProperties().Where(p=>p.PropertyType==typeof(int)))
        {trait.SetValue(a.Personality,70);trait.SetValue(b.Personality,-60);}
        a.AgeSeconds=40000;a.Stars=100;a.History.Record(TamagochiMemoryKind.Pleasant,"parent-experience","garden","Parent memory",.7f,.8f,new[]{"other"});
        a.ActivityHabits.Credit(TamagochiActivity.Play,100,"parent-play");a.SocialLink("a","b",true)!.Score=50;
        string original=JsonSerializer.Serialize(new[]{a,b});var child=TamagochiGenetics.Create(new("a",a,"Blue"),new("b",b,"Yellow"),new Random(23));var p=child.Tamagochi!;
        check(child.ParentIds!.SequenceEqual(new[]{"a","b"}) && p.IsEgg && !child.Hatched,"offspring carries two stable parent IDs and fully generated egg state immediately");
        check(child.Color is "Blue" or "Yellow","offspring colour comes from an actual parent");
        check(TamagochiStatistics.Names.All(name=>p.Stat(name).Level==0 && p.Stat(name).Points==0 && p.Stat(name).Progress==0),"all seven inherited Grades start with zero levels, points and progress");
        check(TamagochiStatistics.Names.All(name=>p.Stat(name).Grade==a.Stat(name).Grade || p.Stat(name).Grade==b.Stat(name).Grade),"each Grade is exactly one a parent carries: no random change");
        check(p.Genome is {} genes && TamagochiStatistics.Names.All(name=>genes.Ranks[name] is {} g && g.First==a.Stat(name).Grade && g.Second==b.Stat(name).Grade && g.Shown==p.Stat(name).Grade) && genes.Colour.First=="Blue" && genes.Colour.Second=="Yellow" && genes.Colour.Shown==child.Color && !ReferenceEquals(genes,a.Genome),"the child keeps both alleles, one of each parent, beside the one that shows");
        check(typeof(TamagochiPersonality).GetProperties().Where(t=>t.PropertyType==typeof(int)).All(t=>{int v=(int)t.GetValue(p.Personality)!;return v is >=-100 and <=100 && (Math.Abs(v-70)<=10 || Math.Abs(v+60)<=10 || Math.Abs(v-5)<=10);}),"all 13 personality traits are inherited or blended with bounded variation");
        check(p.History.Events.Count==0 && p.ActivityHabits.Entries.Count==0 && p.SocialLinks.Count==0 && p.AgeSeconds==0 && p.Stars==0,"memory, relationships, age, learned habits and prizes are not inherited");
        check(JsonSerializer.Serialize(new[]{a,b})==original,"inheritance does not normalize or mutate either parent");
        var root=SaveStore.Snapshot(a);root.GardenEggs.Clear();root.GardenEggs.Add(child);int free=GardenTamagochiSlots.Capture(root).Count(s=>s.Id==null);
        string dir=Path.Combine(Path.GetTempPath(),"MoriGenetics-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        try
        {
            string path=Path.Combine(dir,"pet.json");SaveStore.Save(path,root);string prepared=JsonSerializer.Serialize(child);
            for(int i=0;i<3;i++){root=SaveStore.Load(path,out _);SaveStore.Save(path,root);}
            var loaded=root.GardenEggs.Single();
            check(JsonSerializer.Serialize(loaded)==prepared,"repeated egg save/load does not regenerate any future traits or lineage");
            check(GardenTamagochiSlots.Capture(root).Count(s=>s.Id==null)==free,"offspring occupies exactly one existing editor slot");
            string traits=JsonSerializer.Serialize(new{loaded.Tamagochi!.Statistics,loaded.Tamagochi.Personality,loaded.Tamagochi.Sociability,loaded.Tamagochi.Clumsy,loaded.Tamagochi.Dexterous,loaded.Tamagochi.FavoriteFruit,loaded.Tamagochi.FavoriteToy,loaded.Tamagochi.FavoriteInstrument,loaded.Tamagochi.Genome});
            loaded.Tamagochi.Hatch();loaded.Hatched=true;
            check(JsonSerializer.Serialize(new{loaded.Tamagochi.Statistics,loaded.Tamagochi.Personality,loaded.Tamagochi.Sociability,loaded.Tamagochi.Clumsy,loaded.Tamagochi.Dexterous,loaded.Tamagochi.FavoriteFruit,loaded.Tamagochi.FavoriteToy,loaded.Tamagochi.FavoriteInstrument,loaded.Tamagochi.Genome})==traits,"hatching uses prepared statistics, personality and fixed preferences unchanged");
            check(loaded.ParentIds!.SequenceEqual(new[]{"a","b"}),"lineage survives even with both parents absent from the current roster");
            var ordinary=GardenTamagochiSlots.Create(root,Array.FindIndex(GardenTamagochiSlots.Capture(root),s=>s.Id==null),"egg");
            check(ordinary.ParentIds==null && ordinary.Tamagochi!.IsEgg,"editor egg keeps ordinary unrelated generation");
            loaded.ParentIds=new[]{"a","a"};bool rejected=false;string saved=File.ReadAllText(path);
            try{SaveStore.Save(path,root);}catch(ArgumentException){rejected=true;}
            check(rejected && File.ReadAllText(path)==saved,"invalid lineage cannot overwrite a valid existing garden");
        }
        finally{Directory.Delete(dir,true);}
    }
}
