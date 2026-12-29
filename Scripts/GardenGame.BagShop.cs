using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public partial class GardenGame
{
    private void LayGardenEgg(Vector3 position,string color)
    {
        if (pet.GardenEggs.Count>=12) return;
        var state=new GardenEggState { Color=color,X=position.X,Y=position.Y,Z=position.Z };
        pet.GardenEggs.Add(state);
        AddResidentNode(state,position);
        Notify($"A {color.ToLowerInvariant()} egg appeared!");
        Save();
    }

    private void LayInheritedEgg(Vector3 position,CharacterBody3D first,CharacterBody3D second,string firstColor,string secondColor)
    {
        if(pet.GardenEggs.Count>=12)return;
        TamagochiParent Parent(CharacterBody3D actor,string color)=>actor==friend ? new("main",pet,color) :
            actor is GardenEgg {Tamagochi:{} state} egg ? new(egg.Data.Id,state,color) : throw new ArgumentException("Missing parent state");
        var child=TamagochiGenetics.Create(Parent(first,firstColor),Parent(second,secondColor),Random.Shared);
        child.X=position.X;child.Y=position.Y;child.Z=position.Z;
        child.Slot=GardenTamagochiSlots.Capture(pet).First(s=>s.Id==null).Index;
        while(pet.GardenEggs.Any(e=>e.Id==child.Id))child.Id=Guid.NewGuid().ToString("N");
        pet.GardenEggs.Add(child);
        AddResidentNode(child,position);
        Notify($"A {(child.Tamagochi!.Genome!.Shiny.Shown ? "shiny " : "")}{TamagochiGenome.ColourTitle(child.Color).ToLowerInvariant()} egg appeared!");Save();
    }

    private void EnsureGardenTrees()
    {
        pet.GardenTrees ??= GardenArt.TreePositions.Select(position=>
            new GardenTreeState { X=position.X,Z=position.Z }).ToList();
        foreach(var tree in pet.GardenTrees)
        {
            var at=GardenArt.RelocateFromRear(new(tree.X,0,tree.Z));
            float dx=at.X-tree.X,dz=at.Z-tree.Z;
            if (dx==0 && dz==0) continue;
            tree.X=at.X; tree.Z=at.Z;
            if (tree.Fruits!=null) tree.Fruits=tree.Fruits.Select(slot=>slot with {
                X=slot.X.HasValue ? slot.X+dx : null,Z=slot.Z.HasValue ? slot.Z+dz : null }).ToArray();
        }
    }

    private void CaptureGardenState()
    {
        CaptureEggShells();CaptureJourney();
        if (zone!=GardenZone.Garden || world==null) return;
        foreach (var tree in GardenTrees.Where(tree=>!tree.IsFeeder))
        {
            tree.CaptureState();
            var saved=pet.GardenTrees?.FirstOrDefault(entry=>entry.X==tree.Position.X && entry.Z==tree.Position.Z);
            if (saved!=null && tree.TreeState!=null)
            {
                saved.GrowthSeconds=tree.TreeState.GrowthSeconds;
                saved.Fruits=tree.TreeState.Fruits;
                saved.FruitKind=tree.Kind;
            }
        }
    }

    private bool HandsAvailable => heldShell==null && heldCompanion==null && !paused && !racing && !shopOpen && relationshipSubject==null && transition<0 && heldTamagochi==null && heldFruit==null && heldAnimal==null && heldToy==null && heldEgg==null &&
        !pickingItem && releasePose<=0 && offerTime<=0 && thinkTime<=0 && eatTime<=0 && !machineOpen && !machineOpening;

    private void RefreshBagCatalog()
    {
        if (!showBag) return;
        string key=string.Join(",",FruitKinds.BagKinds.Select(pet.FruitCount))+"|"+
            string.Join(",",FruitKinds.Growable.Select(pet.SeedCount));
        if (key==bagCatalogKey) return;
        int fruit=Math.Max(0,bagFruits.Selected), seed=Math.Max(0,bagSeeds.Selected);
        bagFruits.Clear();
        bagSeeds.Clear();
        foreach (string kind in FruitKinds.BagKinds) bagFruits.AddItem($"{kind}   ×{pet.FruitCount(kind)}");
        foreach (string kind in FruitKinds.Growable) bagSeeds.AddItem($"{kind} Seed   ×{pet.SeedCount(kind)}");
        bagFruits.Select(fruit);
        bagSeeds.Select(seed);
        bagCatalogKey=key;
    }

    private void TakeSelectedFruit()
    {
        if (bagFruits.Selected<0 || !HandsAvailable) { Notify("Free your hands first."); return; }
        string kind=FruitKinds.BagKinds[bagFruits.Selected];
        if (pet.FruitCount(kind)<=0) { Notify("Buy this fruit in the Garden Shop."); return; }
        var fruit=new FruitTree { IsFeeder=true,SingleUse=true,FruitKind=kind,Position=player.Position };
        world.AddChild(fruit);
        heldFruit=fruit;
        fruit.Hold(HandPosition());
        pet.AddFruit(kind,-1);
        showBag=false;
        bagCatalogKey="";
        Save();
        UpdateUi();
        Notify($"You took out {kind.ToLowerInvariant()}.");
    }

    private void PlantSelectedSeed()
    {
        if (zone!=GardenZone.Garden || !HandsAvailable || bagSeeds.Selected<0 || IsPlayerAirborne() ||
            player.Position.Y is >.15f or <-.07f)
        { Notify("Stand on grass in the garden with free hands."); return; }
        string kind=FruitKinds.Growable[bagSeeds.Selected];
        if (pet.SeedCount(kind)<=0) { Notify("Buy this seed in the Garden Shop."); return; }
        EnsureGardenTrees();
        var nearby=GardenTrees.Where(tree=>!tree.IsFeeder &&
            FlatDistance(tree.Position,player.Position)<2.4f).OrderBy(tree=>tree.Position.DistanceSquaredTo(player.Position)).FirstOrDefault();
        if (nearby?.HasActiveFruit==true)
        { Notify("Wait until this tree's fruit is no longer being used."); return; }
        if (nearby==null && pet.GardenTrees!.Count>=TreeLimit)
        { Notify("All 7 tree places are occupied. Stand beside a tree to replant it."); return; }
        Vector3 at=nearby?.Position ?? player.Position+player.Basis.Z*1.3f;
        if (nearby==null)
        {
            var ray=PhysicsRayQueryParameters3D.Create(at+Vector3.Up,at+Vector3.Down*1.3f,1);
            var ground=GetWorld3D().DirectSpaceState.IntersectRay(ray);
            if (ground.Count==0 || ((Vector3)ground["normal"]).Y<.92f)
            { Notify("Find a clear, level patch of grass."); return; }
            at=(Vector3)ground["position"];
            if (GardenArt.IsPondWater(at) || Mathf.Abs(at.Y)>.12f ||
                GardenTrees.Any(tree=>!tree.IsFeeder && FlatDistance(tree.Position,at)<3) ||
                FlatDistance(at,kitchen)<2 || FlatDistance(at,bed)<2.7f)
            { Notify("Plant on clear grass away from water and other objects."); return; }
            at.Y=0;
        }
        var state=new GardenTreeState { FruitKind=kind,X=at.X,Z=at.Z,GrowthSeconds=0 };
        if (nearby?.TreeState!=null)
        {
            int index=pet.GardenTrees!.FindIndex(entry=>entry.X==nearby.Position.X && entry.Z==nearby.Position.Z);
            if (index<0) { Notify("This tree cannot be replanted."); return; }
            pet.GardenTrees[index]=state;
            fruitGrowth.Remove(nearby.Position);
            RemoveTree(nearby);
        }
        else pet.GardenTrees!.Add(state);
        world.AddChild(new FruitTree { Position=at,FruitKind=kind,TreeState=state });
        pet.SeedBag[kind]--;
        bagCatalogKey="";
        Save();
        UpdateUi();
        Notify($"{kind.Replace(" Fruit","")} seed planted. Trees {pet.GardenTrees.Count}/7.");
    }

    private void RemoveTree(FruitTree tree)
    {
        world.RemoveChild(tree);
        tree.QueueFree();
    }

    private string ShopItemLabel => ShopWear is {} wear ? $"{wear.Title} · {wear.Price} stars"+(pet.WearCount(wear.Id) is >0 and var have ? $"   (in bag {have})" : "") : HeartFruitSelected ? $"Heart Fruit · {HeartFruitPrice} stars" :
        ShopFruitIndex>=0 && ShopFruitIndex<FruitKinds.Special.Length ? $"{FruitKinds.Special[ShopFruitIndex]} · 2 stars" :
        ShopSeedIndex>=0 && ShopSeedIndex<FruitKinds.ShopSeeds.Length ? $"{FruitKinds.ShopSeeds[ShopSeedIndex]} Seed · 3 stars" :
        ShopEggs[Math.Clamp(shopColor,0,ShopEggs.Length-1)] is var egg ? $"{EggTitle(egg)} egg · {PriceOf(egg)} stars" : "";

    private const int EggPrice=3,ShinyEggPrice=12;
    // Every colour, first plain, then shiny. What comes out of a shop egg is pure: both its colour genes are the same.
    private static readonly (string Color,bool Shiny)[] ShopEggs=new[]{false,true}.SelectMany(shiny=>GardenEgg.Colors.Select(color=>(color,shiny))).ToArray();
    private static string EggTitle((string Color,bool Shiny) egg)=>(egg.Shiny ? "Shiny " : "")+TamagochiGenome.ColourTitle(egg.Color);
    private static int PriceOf((string Color,bool Shiny) egg)=>egg.Shiny ? ShinyEggPrice : EggPrice;
    private void BuyShopItem()
    {
        if(ShopWear is {} wear){BuyWear(wear);return;}
        if (ShopSeedIndex>=0 && ShopSeedIndex<FruitKinds.ShopSeeds.Length)
        {
            string kind=FruitKinds.ShopSeeds[ShopSeedIndex];
            if (pet.SeedCount(kind)>=12) { Notify("Your bag is full of this seed."); return; }
            if (pet.Stars<3) { Notify("You need 3 stars for this seed."); return; }
            pet.Stars-=3;
            pet.SeedBag[kind]=pet.SeedCount(kind)+1;
            Save();
            bagCatalogKey="";
            Notify("Seed added to your bag. B opens planting.");
            return;
        }
        if (ShopFruitIndex>=0 && ShopFruitIndex<FruitKinds.Special.Length)
        {
            string kind=FruitKinds.Special[ShopFruitIndex];
            if (pet.FruitCount(kind)>=12) { Notify("Your bag is full of this fruit."); return; }
            if (pet.Stars<2) { Notify("You need 2 stars for this fruit."); return; }
            pet.Stars-=2;
            pet.AddFruit(kind,1);
            Save();
            bagCatalogKey="";
            Notify("Fruit added to your bag. B opens the fruit selection.");
            return;
        }
        if (HeartFruitSelected)
        {
            if (pet.BagHeartFruit>=12) { Notify("Your bag is full of Heart Fruit."); return; }
            if (pet.Stars<HeartFruitPrice) { Notify("You need 2 stars to buy Heart Fruit."); return; }
            pet.Stars-=HeartFruitPrice;
            pet.BagHeartFruit++;
            Notify("Heart Fruit added to your bag. Press V to take one out.");
            Save();
            return;
        }
        if (pet.GardenEggs.Count>=12) { Notify("The garden is full."); return; }
        var chosen=ShopEggs[shopColor];
        if (pet.Stars<PriceOf(chosen)) { Notify("Earn stars in the stadium to buy an egg."); return; }
        pet.Stars-=PriceOf(chosen);
        pet.GardenEggs.Add(new GardenEggState { Color=chosen.Color,Tamagochi=GardenEgg.Newborn(chosen.Color,chosen.Shiny,true),X=-2-pet.GardenEggs.Count%4*.85f,Z=6+pet.GardenEggs.Count/4*.95f });
        Notify($"{EggTitle(chosen)} egg delivered to the garden.");
        Save();
    }

    private void UpdateTrainingAnimals(float dt)
    {
        if (zone != GardenZone.Garden) return;
        foreach (var animal in GardenAnimals)
            animal.UpdateAnimal(dt,time,animal == heldAnimal);
        if (heldAnimal != null && offerTime<=0 && thinkTime<=0)
        {
            heldAnimal.Position = CarryPoint(HandPosition()-Vector3.Up*.12f);
            heldAnimal.Rotation = player.Rotation;
        }
    }
}
