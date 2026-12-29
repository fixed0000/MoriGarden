using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Mori;
using Mori.Tiny;

// Pure checks of the 2D prototype's rules (no Godot): layout, behaviour, save session and transfer packages.
internal static class TinyGardenChecks
{
    private static PetState Garden()
    {
        // U.9.1b: seeded generated Tamagochi, the same every run.
        var random=new Random(9101);
        var root=PetState.NewEgg(random);root.Hatch();root.Name="Mori";root.GardenEggs.Clear();
        var resident=PetState.NewEgg(random);resident.Hatch();resident.Name="Pebble";root.GardenEggs.Add(new(){Id="pebble",Hatched=true,Tamagochi=resident,X=3,Z=-2});
        root.Validate();return root;
    }
    internal static void Run(Action<bool,string> check)
    {
        var nav=TinyWorldRegistry.Default.Navigation("garden");var area=nav.Area;var pond=area.Water.First(w=>w.Id=="pond");
        var trunk=area.Props.First(p=>p.Art.StartsWith("shared/plants/tree_fruit")).Footprint!;var rest=area.RestSpots[0];
        check(!nav.Clear((pond.Shape.Min+pond.Shape.Max)/2) && !nav.Clear((trunk.Min+trunk.Max)/2) && !nav.Clear(new(20,20)) && nav.Clear(rest),"Tiny Garden: pond, trunks and the edge of the garden are not walkable; the rest spot is");
        var west=new Vector2(pond.Shape.Min.X-40,(pond.Shape.Min.Y+pond.Shape.Max.Y)/2);var east=new Vector2(pond.Shape.Max.X+40,west.Y);
        check(!nav.SegmentClear(west,east),"Tiny Garden: a straight line through the pond is not a clear walk");

        var pet=Garden();var brain=new TinyTamagochiBrain(nav,rest,5);bool onLawn=true;var seen=new System.Collections.Generic.HashSet<TinyAction>();
        for(int i=0;i<12000;i++){pet.Tick(.05f,brain.Sleeping);brain.Update(.05f,pet);onLawn&=nav.Clear(brain.Position,TinyAreas.ActorRadius-.5f);seen.Add(brain.Action);}
        check(onLawn && seen.Contains(TinyAction.Walk) && seen.Contains(TinyAction.Idle),"Tiny Garden: ten minutes of autonomous life walk and idle without leaving walkable ground");

        var tired=Garden();tired.Energy=10;var sleeper=new TinyTamagochiBrain(nav,rest,1);sleeper.Choose(tired);bool slept=false;
        for(int i=0;i<4000 && !(slept && sleeper.Action!=TinyAction.Sleep);i++){tired.Tick(.05f,sleeper.Sleeping);sleeper.Update(.05f,tired);slept|=sleeper.Sleeping;}
        check(slept && tired.Energy>=TinyTamagochiBrain.WakeAtEnergy && sleeper.Action!=TinyAction.Sleep,"Tiny Garden: a tired Tamagochi sleeps until PetState.Tick restores Energy, then wakes");

        var hungry=Garden();hungry.Fullness=30;var eater=new TinyTamagochiBrain(nav,rest+new Vector2(-100,0),2);float before=hungry.Fullness;int bond=hungry.Bond;
        check(eater.OfferFruit(FruitKinds.Garden,eater.Position+new Vector2(40,0)) && !eater.OfferFruit(FruitKinds.Garden,eater.Position),"Tiny Garden: only one fruit can be offered at a time");
        for(int i=0;i<400 && eater.FruitKind!=null;i++)eater.Update(.05f,hungry);
        check(eater.FruitKind==null && eater.BitesTaken==TinyTamagochiBrain.Bites && Math.Abs(hungry.Fullness-before-24)<.01f && hungry.Bond==bond+1,"Tiny Garden: an offered fruit is eaten in four FeedBite calls (+24 Fullness, Bond once)");
        var happy=new TinyTamagochiBrain(nav,rest,3);check(happy.ReactHappy() && happy.Action==TinyAction.Happy,"Tiny Garden: petting shows a happy reaction");
        var asleep=new TinyTamagochiBrain(nav,rest,3);asleep.Force(TinyAction.Sleep,pet);asleep.Update(1,pet);check(!asleep.ReactHappy(),"Tiny Garden: a sleeping Tamagochi is not woken by petting");

        string root=Path.Combine(Path.GetTempPath(),"mori-tiny-"+Guid.NewGuid().ToString("N"));
        try
        {
            string source=Path.Combine(root,"3d","pet.json"),work=Path.Combine(root,"tiny");Directory.CreateDirectory(Path.GetDirectoryName(source)!);
            var garden=Garden();SaveStore.Save(source,garden);byte[] original=File.ReadAllBytes(source);
            using(var session=TinySaveSession.Open(work,source,DateTime.UtcNow))
            {
                check(session.Writable && session.Unsaved && session.Residents.Select(r=>r.Id).SequenceEqual(new[]{"main","pebble"}) && session.ChooseId("pebble")=="pebble" && session.ChooseId("nobody")=="main","Tiny Garden: a session lists Tamagochi by stable ID and picks the requested one");
                session.Find("pebble")!.Pet();session.Save();
                using(var second=TinySaveSession.Open(work,source,DateTime.UtcNow))check(!second.Writable,"Tiny Garden: a second window on the same Tiny save is read-only");
            }
            check(File.ReadAllBytes(source).SequenceEqual(original),"Tiny Garden: the 3D source save is never written");
            var saved=SaveStore.LoadSlot(Path.Combine(work,"pet.json"))!;
            check(saved.GardenEggs.Single().Tamagochi!.Bond==1 && saved.GardenEggs.Single().X==3 && saved.GardenEggs.Single().Z==-2,"Tiny Garden: the saved copy keeps the change and the 3D positions");
            using(var reopened=TinySaveSession.Open(work,source,DateTime.UtcNow))check(reopened.Writable && !reopened.Unsaved && reopened.Garden!.GardenEggs.Single().Tamagochi!.Bond==1,"Tiny Garden: the lock is released on close and the Tiny save is reopened");
            using(var stale=TinySaveSession.Open(work,source,DateTime.UtcNow))
                using(var later=TinySaveSession.Open(work,source,DateTime.UtcNow+TinySaveSession.LockStale+TimeSpan.FromSeconds(5)))check(!stale.Equals(later) && later.Writable,"Tiny Garden: an abandoned lock older than two minutes no longer blocks saving");
            string corrupt=Path.Combine(root,"corrupt");Directory.CreateDirectory(corrupt);File.WriteAllText(Path.Combine(corrupt,"pet.json"),"not json");
            using(var bad=TinySaveSession.Open(corrupt,null,DateTime.UtcNow)){bool refused=false;try{bad.Save();}catch(InvalidOperationException){refused=true;}check(bad.Problem!=null && refused && File.ReadAllText(Path.Combine(corrupt,"pet.json"))=="not json","Tiny Garden: an unreadable save is never overwritten");}
            using(var same=TinySaveSession.Open(Path.GetDirectoryName(source)!,source,DateTime.UtcNow))check(same.Problem!=null && same.Garden==null,"Tiny Garden: it refuses to work inside the 3D save folder");
            using(var demo=TinySaveSession.Open(Path.Combine(root,"empty"),Path.Combine(root,"missing.json"),DateTime.UtcNow))check(demo.Demo && !demo.Writable && demo.Residents.Count==1,"Tiny Garden: without any save a demo Tamagochi appears and saving stays off");

            string package=TinyTransfer.Export(saved,"pebble","phone",DateTime.UtcNow);
            check(TinyTransfer.Inspect(package,saved,out string id)==TransferVerdict.AlreadyHere && id=="pebble","Tiny Garden transfer: the same Tamagochi is recognised as already present");
            var elsewhere=Garden();elsewhere.GardenEggs.Clear();check(TinyTransfer.Inspect(package,elsewhere,out _)==TransferVerdict.NewTamagochi,"Tiny Garden transfer: a garden without that ID sees a new Tamagochi");
            var newer=SaveStore.Snapshot(saved);newer.GardenEggs.Single().Tamagochi!.AgeSeconds+=60;check(TinyTransfer.Inspect(package,newer,out _)==TransferVerdict.OlderThanHere,"Tiny Garden transfer: an older copy cannot replace a newer one");
            var advanced=SaveStore.Snapshot(saved);var later2=TinyTransfer.Export(advanced.GardenEggs.Single().Tamagochi is {} c ? Bump(advanced) : advanced,"pebble","pc",DateTime.UtcNow);
            check(TinyTransfer.Inspect(later2,saved,out _)==TransferVerdict.Ready,"Tiny Garden transfer: a newer copy of the same Tamagochi is ready to import");
            check(TinyTransfer.Inspect(package.Replace("\"FormatVersion\": 1","\"FormatVersion\": 9"),saved,out _)==TransferVerdict.UnsupportedFormat && TinyTransfer.Inspect("{]",saved,out _)==TransferVerdict.Corrupt,"Tiny Garden transfer: unknown versions and damaged files are refused");
        }
        finally{try{Directory.Delete(root,true);}catch(IOException){}}
    }
    private static PetState Bump(PetState garden){garden.GardenEggs.Single().Tamagochi!.AgeSeconds+=30;return garden;}
}
