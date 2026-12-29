using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool lifeCheckStarted;
    private async void RunLifeCycleChecks()
    {
        if(lifeCheckStarted)return;lifeCheckStarted=true;
        try
        {
            SetPhysicsProcess(false);string input=OS.GetEnvironment("MORI_LIFE_INPUT");if(!File.Exists(input))throw new Exception("Copied garden input required");
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);int checks=0;
            void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("LIFE_CYCLE: "+text);}
            pet=SaveStore.Load(input,out _);mainActivity=null;carrying=sleeping=false;callTime=releasePose=0;petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
            friend.Visible=true;friend.Position=new(20,0,14);player.Position=new(45,0,30);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var resident=world.GetChildren().OfType<GardenEgg>().First(e=>e.Data.Hatched && e.Tamagochi!=null);resident.Position=new(20,0,15.4f);
            var main=pet;var other=resident.Tamagochi!;string residentId=resident.Data.Id,color=resident.Data.Color;
            var originalIds=pet.GardenEggs.Select(e=>e.Id).ToArray();
            void Prepare(PetState p,string skill)
            {p.Form="seed";p.IsEgg=true;p.EggSeconds=.05f;p.CocoonSeconds=p.ChildSeconds=p.AdultSeconds=p.EvolutionFoodSeconds=0;p.AgeSeconds=0;p.RecentAnimalSkill=skill;p.Stat(skill).Level=Math.Min(99,PetState.Specializations.Skip(1).Max(n=>p.Stat(n).Level)*2+13);p.Fullness=p.Energy=95;p.Fun=100;p.SocialNeed=85;p.CourtshipReadiness=0;p.BloomRemaining=0;}
            Prepare(main,"Swim");Prepare(other,"Power");resident.Data.Hatched=false;friendArt.QueueFree();friendArt=BuildLifeArt();resident.RefreshArt();
            string Identity(PetState p)=>JsonSerializer.Serialize(new{p.Name,p.Personality,p.LearnedPreferences,p.ActivityHabits,p.History,p.SocialLinks,p.Stadium,p.Athletics,p.Wildlife,p.FavoriteFruit,p.FavoriteToy,p.FavoriteInstrument,p.LikesToyCars});
            string x=Identity(main),y=Identity(other);int shells=pet.GardenEggShells.Count;
            Save();Check(SaveStore.Load(savePath,out _).IsEgg,"actual game save/load preserves egg stage");
            carrying=true;AdvanceMoriLife(.1f);Check(pet.IsEgg && pet.EggSeconds==.05f,"natural hatching pauses while egg is held");carrying=false;
            AdvanceGardenAges(.05f);AdvanceMoriLife(.05f);
            Check(!pet.IsEgg && resident.Data.Hatched && !other.IsEgg && ReferenceEquals(pet,main) && ReferenceEquals(other,resident.Tamagochi),"Mori and resident timer hatching preserve their exact existing PetState objects");
            Check(TamagochiBody.Collider(friend)?.Shape is SphereShape3D youngMain &&
                TamagochiBody.Collider(resident)?.Shape is SphereShape3D youngResident &&
                youngMain.Radius==youngResident.Radius,"the two children have the same collision profile");
            Check(pet.GardenEggShells.Count==shells+2 && world.GetChildren().OfType<GardenEggShell>().Count()==shells+2,"both real hatches leave exactly two independent shell pairs");
            Check(!HatchMori() && pet.GardenEggShells.Count==shells+2,"already hatched Mori cannot hatch or leave shells twice");
            Check(pet.AgeSeconds==0 && other.AgeSeconds==0,"egg incubation does not count as Tamagochi age");
            AdvanceGardenAges(1);Check(pet.AgeSeconds==1 && other.AgeSeconds==1,"both children advance age with the same active garden interval");
            Save();Check(SaveStore.Load(savePath,out _).LifeStage=="Child","child stage round-trips through the actual game save");
            var link=pet.SocialLink("main",residentId,true)!;link.Met=link.Introduced=true;link.SetScoreFrom("main",0);link.SetScoreFrom(residentId,0);x=Identity(main);y=Identity(other);
            var a=new TamagochiIntroductions.Candidate("main",friend,friendArt,pet);var b=new TamagochiIntroductions.Candidate(residentId,resident,resident.Art,other);
            Check(sharedRest.TryStart(pet,a,b,tamagochiMotion,resident.Motion,true,true),"existing shared activity can run before life transition");PauseForSocial(a);PauseForSocial(b);
            main.ChildSeconds=PetState.FirstEvolutionSeconds-.05f;other.ChildSeconds=PetState.FirstEvolutionSeconds-.05f;
            AdvanceGardenAges(.05f);AdvanceMoriLife(.05f);
            Check(main.InCocoon && other.InCocoon && !main.CanAct && !other.CanAct && friendArt is not ImportedTamagochi && resident.Art is not ImportedTamagochi,"both children form actual cocoon models and cannot act");
            Check(!sharedRest.Active && !GardenSocialUses(friend) && !GardenSocialUses(resident) && !resident.LeisureExecutor.Active,"cocoon transition releases old shared and autonomous activities");
            Save();var saved=SaveStore.Load(savePath,out _);Check(saved.InCocoon && saved.GardenEggs.Single(e=>e.Id==residentId).Tamagochi!.InCocoon,"both cocoon timers survive actual save/load");
            int mainPoints=main.Stat("Swim").Points,residentPoints=other.Stat("Power").Points;
            var lowCeiling=new Node3D();
            world.AddChild(lowCeiling);
            ZoneArt.Solid(lowCeiling,resident.Position+Vector3.Up*.42f,new(.75f,.08f,.75f));
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var originalSole=TamagochiBody.FeetY(resident);
            AdvanceGardenAges(9);AdvanceMoriLife(9);
            Check(main.Form=="tide" && other.Form=="stone" && main.CanAct && other.CanAct && friendArt is ImportedTamagochi && resident.Art is ImportedTamagochi,"both cocoons emerge into their existing experience-selected adult models");
            Check(TamagochiBody.Collider(resident)?.Shape is SphereShape3D &&
                Mathf.IsEqualApprox(originalSole,TamagochiBody.FeetY(resident)),
                "evolution completes under a low ceiling while the collision keeps its safe dimensions");
            world.RemoveChild(lowCeiling);
            lowCeiling.QueueFree();
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            ImportedTamagochi.ApplyDevelopment(resident.Art,other);
            Check(TamagochiBody.Collider(friend)?.Shape is CapsuleShape3D adultMain &&
                TamagochiBody.Collider(resident)?.Shape is CapsuleShape3D adultResident &&
                adultMain.Height==adultResident.Height && adultMain.Radius==adultResident.Radius,
                "new adults use the same collision profile in different evolution forms");
            Check(Identity(main)==x && Identity(other)==y && resident.Data.Id==residentId && resident.Data.Color==color && pet.GardenEggShells.Count==shells+2,"evolution preserves identity, color, traits, relationships, memory, habits and prizes without new shells");
            Check(main.Stat("Swim").Points==mainPoints && other.Stat("Power").Points==residentPoints,"sports points are not reset by adult evolution");
            MoveFriend(.05f);resident.Advance(.05f,FruitSlots(),extraToys:world.GetChildren().OfType<ToyCar>());
            Check(MainActivity.Coordinator.SelectedActivity!=null && resident.ActivityAdapter.Coordinator.SelectedActivity!=null,"both adults return to normal autonomous choice after emergence");
            Save();Check(SaveStore.Load(savePath,out _).LifeStage=="Adult","adult stage survives game save/load");
            main.AdultSeconds=other.AdultSeconds=PetState.SecondEvolutionSeconds-.05f;
            ImportedTamagochi.ApplyDevelopment(friendArt,main);ImportedTamagochi.ApplyDevelopment(resident.Art,other);
            var field=typeof(ImportedTamagochi).GetField("development",BindingFlags.NonPublic|BindingFlags.Instance)!;
            var before=(Vector3)field.GetValue(friendArt)!;var oldMain=friendArt;var oldResident=resident.Art;
            var sizes=(friendArt.Scale,resident.Art.Scale);AdvanceMoriLife(.1f);resident.AdvanceGrowth(.1f);
            Check(main.LifeStage=="Second evolution" && other.LifeStage=="Second evolution" && ReferenceEquals(friendArt,oldMain) && ReferenceEquals(resident.Art,oldResident),"second-evolution threshold never rebuilds or resets either live model");
            Check(before==(Vector3)field.GetValue(friendArt)! && sizes==(friendArt.Scale,resident.Art.Scale),"size and figure do not change outside a cocoon, across the second-evolution threshold too");
            main.AgeSeconds=2*PetState.SecondsPerTamagochiYear+12;other.AgeSeconds=3*PetState.SecondsPerTamagochiYear+7;Save();
            var roster=pet.GardenEggs.Where(e=>e.Tamagochi!=null).ToDictionary(e=>e.Id,e=>e.Tamagochi!);roster["main"]=pet;var bridge=new TamagochiEditorBridge(directory);bridge.Poll(roster,true);
            var snapshot=JsonNode.Parse(File.ReadAllText(Path.Combine(directory,"tamagochi-editor-state.json")))!;var row=snapshot["tamagochi"]!.AsArray().Single(r=>r!["id"]!.GetValue<string>()=="main")!["lifeCycle"]!;
            Check(row["ageYears"]!.GetValue<int>()==2 && row["stage"]!.GetValue<string>()=="Second evolution","Tamagochi Editor snapshot reports canonical years and stage");
            var previousProgress=main.SecondEvolutionProgress;pet=SaveStore.Load(savePath,out _);mainActivity=null;SwitchZone(GardenZone.Garden,restoring:true);friendArt.QueueFree();friendArt=BuildLifeArt();
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            Check(pet.SecondEvolutionProgress==previousProgress && before.IsEqualApprox((Vector3)field.GetValue(friendArt)!) && pet.GardenEggs.Select(e=>e.Id).SequenceEqual(originalIds),"loaded adult keeps its figure and every saved resident ID");
            Check(TamagochiBody.Collider(friend)?.Shape is CapsuleShape3D loaded &&
                loaded.Height>TamagochiBodyShape.Capsule.Height,"loading reapplies the grown collision profile");
            File.WriteAllText(Path.Combine(directory,"life-cycle-check.json"),JsonSerializer.Serialize(new{passed=true,checks}));GD.Print("LIFE_CYCLE_SCENE_OK");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("LIFE_CYCLE_SCENE_FAILED: "+e);GetTree().Quit(1);}
    }
}
