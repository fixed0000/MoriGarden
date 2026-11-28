using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Mori;

internal static class GeneticsChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var a=PetState.NewEgg();var b=PetState.NewEgg();a.GardenEggs.Clear();b.GardenEggs.Clear();a.Hatch();b.Hatch();
        foreach(string name in ChaoStatistics.Names)
        {a.Stat(name).Grade=ChaoStatistics.Hidden(name) ? 180 : 4;b.Stat(name).Grade=ChaoStatistics.Hidden(name) ? 100 : 1;a.Stat(name).Level=b.Stat(name).Level=50;a.Stat(name).Points=b.Stat(name).Points=1000;a.Stat(name).Progress=b.Stat(name).Progress=55;}
        foreach(var trait in typeof(ChaoPersonality).GetProperties().Where(p=>p.PropertyType==typeof(int)))
        {trait.SetValue(a.Personality,70);trait.SetValue(b.Personality,-60);}
        a.AgeSeconds=40000;a.Stars=100;a.History.Record(ChaoMemoryKind.Pleasant,"parent-experience","garden","Parent memory",.7f,.8f,new[]{"other"});
        a.ActivityHabits.Credit(ChaoActivity.Play,100,"parent-play");a.SocialLink("a","b",true)!.Score=50;
        string original=JsonSerializer.Serialize(new[]{a,b});var child=ChaoGenetics.Create(new("a",a,"Blue"),new("b",b,"Yellow"),new Random(23));var p=child.Chao!;
        check(child.ParentIds!.SequenceEqual(new[]{"a","b"}) && p.IsEgg && !child.Hatched,"offspring carries two stable parent IDs and fully generated egg state immediately");
        check(child.Color is "Blue" or "Yellow","offspring color comes from an actual parent");
        check(ChaoStatistics.Names.All(name=>p.Stat(name).Level==0 && p.Stat(name).Points==0 && p.Stat(name).Progress==0),"all seven inherited Grades start with zero levels, points and progress");
        check(ChaoStatistics.Names.All(name=>Math.Abs(p.Stat(name).Grade-a.Stat(name).Grade)<=1 || Math.Abs(p.Stat(name).Grade-b.Stat(name).Grade)<=1),"each Grade derives from one parent with at most one rank variation");
        check(typeof(ChaoPersonality).GetProperties().Where(t=>t.PropertyType==typeof(int)).All(t=>{int v=(int)t.GetValue(p.Personality)!;return v is >=-100 and <=100 && (Math.Abs(v-70)<=10 || Math.Abs(v+60)<=10 || Math.Abs(v-5)<=10);}),"all 13 personality traits are inherited or blended with bounded variation");
        check(p.History.Events.Count==0 && p.ActivityHabits.Entries.Count==0 && p.SocialLinks.Count==0 && p.AgeSeconds==0 && p.Stars==0,"memory, relationships, age, learned habits and prizes are not inherited");
        check(JsonSerializer.Serialize(new[]{a,b})==original,"inheritance does not normalize or mutate either parent");
        var root=SaveStore.Snapshot(a);root.GardenEggs.Clear();root.GardenEggs.Add(child);int free=GardenChaoSlots.Capture(root).Count(s=>s.Id==null);
        string dir=Path.Combine(Path.GetTempPath(),"MoriGenetics-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        try
        {
            string path=Path.Combine(dir,"pet.json");SaveStore.Save(path,root);string prepared=JsonSerializer.Serialize(child);
            for(int i=0;i<3;i++){root=SaveStore.Load(path,out _);SaveStore.Save(path,root);}
            var loaded=root.GardenEggs.Single();
            check(JsonSerializer.Serialize(loaded)==prepared,"repeated egg save/load does not regenerate any future traits or lineage");
            check(GardenChaoSlots.Capture(root).Count(s=>s.Id==null)==free,"offspring occupies exactly one existing editor slot");
            string traits=JsonSerializer.Serialize(new{loaded.Chao!.Statistics,loaded.Chao.Personality,loaded.Chao.Sociability,loaded.Chao.Clumsy,loaded.Chao.Dexterous,loaded.Chao.FavoriteFruit,loaded.Chao.FavoriteToy,loaded.Chao.FavoriteInstrument});
            loaded.Chao.Hatch();loaded.Hatched=true;
            check(JsonSerializer.Serialize(new{loaded.Chao.Statistics,loaded.Chao.Personality,loaded.Chao.Sociability,loaded.Chao.Clumsy,loaded.Chao.Dexterous,loaded.Chao.FavoriteFruit,loaded.Chao.FavoriteToy,loaded.Chao.FavoriteInstrument})==traits,"hatching uses prepared statistics, personality and fixed preferences unchanged");
            check(loaded.ParentIds!.SequenceEqual(new[]{"a","b"}),"lineage survives even with both parents absent from the current roster");
            var ordinary=GardenChaoSlots.Create(root,Array.FindIndex(GardenChaoSlots.Capture(root),s=>s.Id==null),"egg");
            check(ordinary.ParentIds==null && ordinary.Chao!.IsEgg,"editor egg keeps ordinary unrelated generation");
            loaded.ParentIds=new[]{"a","a"};bool rejected=false;string saved=File.ReadAllText(path);
            try{SaveStore.Save(path,root);}catch(ArgumentException){rejected=true;}
            check(rejected && File.ReadAllText(path)==saved,"invalid lineage cannot overwrite a valid existing garden");
        }
        finally{Directory.Delete(dir,true);}
    }
}
