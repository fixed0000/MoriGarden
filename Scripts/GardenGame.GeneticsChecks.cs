using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool geneticsStarted;
    private async void RunGeneticsChecks()
    {
        if(geneticsStarted)return;geneticsStarted=true;
        try
        {
            SetPhysicsProcess(false);string input=OS.GetEnvironment("MORI_GENETICS_INPUT");if(!File.Exists(input))throw new Exception("Copied profile required");
            string dir=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(dir);int checks=0;
            void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("GENETICS: "+text);}
            pet=SaveStore.Load(input,out _);mainActivity=null;carrying=sleeping=false;petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
            friend.Visible=true;friend.Position=new(20,0,14);friendArt.QueueFree();friendArt=BuildLifeArt();player.Position=new(45,0,30);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var parent=world.GetChildren().OfType<GardenEgg>().First(e=>e.Data.Hatched && e.Tamagochi!=null && e.Data.Color!="White");parent.Position=new(21.1f,0,14);
            foreach(var e in world.GetChildren().OfType<GardenEgg>().Where(e=>e!=parent))e.Position=new(40,0,25);
            var traits=typeof(TamagochiPersonality).GetProperties().Where(p=>p.PropertyType==typeof(int)).ToArray();
            foreach(var trait in traits){trait.SetValue(pet.Personality,80);trait.SetValue(parent.Tamagochi!.Personality,-40);}
            foreach(string name in TamagochiStatistics.Names)
            {pet.Stat(name).Grade=TamagochiStatistics.Hidden(name) ? 200 : 5;parent.Tamagochi!.Stat(name).Grade=TamagochiStatistics.Hidden(name) ? 80 : 1;}
            pet.CourtshipReadiness=parent.Tamagochi!.CourtshipReadiness=100;pet.BloomRemaining=parent.Tamagochi.BloomRemaining=0;
            string ParentTraits()=>JsonSerializer.Serialize(new[]{pet,parent.Tamagochi}.Select(p=>new{p!.Statistics,p.Personality,p.Sociability,p.Clumsy,p.Dexterous,p.FavoriteFruit,p.FavoriteToy,p.FavoriteInstrument}));
            string parentsBefore=ParentTraits();int count=pet.GardenEggs.Count;
            Check(courtship.Sit(friend,friendArt,pet,"White",world,.5f) && courtship.Sit(parent,parent.Art,parent.Tamagochi,parent.Data.Color,world,.5f),"real eligible parents enter existing courtship");
            courtship.PutDown(parent);courtship.Advance(1,true,LayGardenEgg,PairTamagochi,LayInheritedEgg);courtship.Advance(1.8f,true,LayGardenEgg,PairTamagochi,LayInheritedEgg);
            var egg=pet.GardenEggs.Last();var baby=egg.Tamagochi!;string childId=egg.Id,parentId=parent.Data.Id;
            Check(pet.GardenEggs.Count==count+1 && baby is {IsEgg:true} && !egg.Hatched && egg.ParentIds!.Contains("main") && egg.ParentIds!.Contains(parentId),"actual courtship lays one pre-generated offspring with both real stable parent IDs");
            Check(egg.Color=="White" || egg.Color==parent.Data.Color,"offspring uses one of the actual parental colors");
            Check(TamagochiStatistics.Names.All(n=>baby.Stat(n).Level==0 && baby.Stat(n).Points==0 && baby.Stat(n).Progress==0),"real offspring inherits Grades without trained levels or points");
            Check(traits.All(t=>{int v=(int)t.GetValue(baby.Personality)!;return Math.Abs(v-80)<=10 || Math.Abs(v+40)<=10 || Math.Abs(v-20)<=10;}),"real offspring personality uses parental values or a bounded blend across all 13 traits");
            Check(ParentTraits()==parentsBefore,"genetics itself changes neither parent's characteristics or preferences");
            courtship.Advance(5,true,LayGardenEgg,PairTamagochi,LayInheritedEgg);courtship.Advance(1,true,LayGardenEgg,PairTamagochi,LayInheritedEgg);
            Check(pet.GardenEggs.Count==count+1 && GardenTamagochiSlots.Capture(pet).Single(s=>s.Index==egg.Slot).Id==childId,"courtship cannot duplicate its egg and the child occupies exactly one free editor slot");
            string Attributes(PetState p)=>JsonSerializer.Serialize(new{p.Name,p.Statistics,p.Personality,p.Sociability,p.Clumsy,p.Dexterous,p.LikesToyCars,p.FavoriteFruit,p.FavoriteToy,p.FavoriteInstrument});
            string prepared=Attributes(baby);Save();var loaded=SaveStore.Load(savePath,out _);SaveStore.Save(savePath,loaded);loaded=SaveStore.Load(savePath,out _);
            Check(Attributes(loaded.GardenEggs.Single(e=>e.Id==childId).Tamagochi!)==prepared,"actual egg save/load preserves all pre-generated offspring features");
            loaded.GardenEggs.RemoveAll(e=>e.Id==parentId);string orphan=Path.Combine(dir,"parent-absent.json");SaveStore.Save(orphan,loaded);
            pet=SaveStore.Load(orphan,out _);mainActivity=null;SwitchZone(GardenZone.Garden,restoring:true);friendArt.QueueFree();friendArt=BuildLifeArt();
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var actor=world.GetChildren().OfType<GardenEgg>().Single(e=>e.Data.Id==childId);int shells=pet.GardenEggShells.Count;actor.AdvanceGrowth(28);
            Check(actor.Data.Hatched && actor.Tamagochi!.CanAct && Attributes(actor.Tamagochi)==prepared && pet.GardenEggShells.Count==shells+1,"real hatching after parent removal keeps every inherited feature and leaves one shell pair");
            actor.RefreshArt();Check(Attributes(actor.Tamagochi!)==prepared && actor.Data.ParentIds!.Contains(parentId) && !pet.GardenEggs.Any(e=>e.Id==parentId),"model refresh keeps lineage without recreating a missing parent");
            pet.Stars=100;shopColor=0;BuyShopItem();var bought=pet.GardenEggs.Last();
            Check(bought.Id!=childId && bought.ParentIds==null && !bought.Hatched,"real shop still delivers an ordinary unrelated egg");
            SwitchZone(GardenZone.Garden,restoring:true);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var ordinary=world.GetChildren().OfType<GardenEgg>().Single(e=>e.Data.Id==bought.Id);ordinary.AdvanceGrowth(.01f);string ordinaryTraits=Attributes(ordinary.Tamagochi!);ordinary.AdvanceGrowth(28);
            Check(ordinary.Data.Hatched && ordinary.Data.ParentIds==null && Attributes(ordinary.Tamagochi!)==ordinaryTraits && TamagochiStatistics.Names.All(n=>ordinary.Tamagochi!.Stat(n).Level==0),"ordinary bought egg uses existing random generation once, without inheriting from nearby parents");
            Save();Check(SaveStore.Load(savePath,out _).GardenEggs.Single(e=>e.Id==childId).ParentIds!.Contains(parentId),"lineage and hatched offspring remain valid in the canonical save");
            File.WriteAllText(Path.Combine(dir,"genetics-check.json"),JsonSerializer.Serialize(new{passed=true,checks,childId,parentId}));GD.Print("GENETICS_SCENE_OK");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("GENETICS_SCENE_FAILED: "+e);GetTree().Quit(1);}
    }
}
