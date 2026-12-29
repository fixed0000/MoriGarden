using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private GodotObject? NearestPickup()
    {
        if(NearbyGift() is {} gift)return gift;
        var options=new List<(GodotObject Target,Vector3 At)>();
        if(NearbyShell() is {} shell)options.Add((shell,shell.GlobalPosition));
        if(NearbyToy() is {} toy) options.Add((toy,toy.Position));
        if(NearbyTamagochi() is {} tamagochi) options.Add((tamagochi.Body,tamagochi.Body.Position));
        if(NearbyAnimal() is {} animal) options.Add((animal,animal.Position));
        if(NearbyCompanion() is {} companion) options.Add((companion.Body,companion.Body.Position));
        if(NearbyFire() is {} fire)options.Add((fire,fire.GlobalPosition));
        if(NearbyBerries() is {} bush)options.Add((bush,bush.GlobalPosition));
        if(zone is GardenZone.Garden or GardenZone.Expedition && NearbyTree() is {} tree)
            options.Add((tree,tree.HasFruitOnGround ? tree.FruitPosition : tree.Position));
        return options.OrderBy(item=>player.Position.DistanceSquaredTo(item.At)).Select(item=>item.Target).FirstOrDefault();
    }

    // Berries for the player: a handful into the free hands, for whoever looks hungry.
    private BerryBush? NearbyBerries()=>zone!=GardenZone.Expedition || !HandsAvailable ? null : expeditionTeam?.Discoveries.Bushes
        .Where(b=>b.Berries>=BerryBush.Handful && FlatDistance(player.Position,b.GlobalPosition)<1.45f).OrderBy(b=>FlatDistance(player.Position,b.GlobalPosition)).FirstOrDefault();
    private Campfire? NearbyFire()=>zone!=GardenZone.Expedition || !HandsAvailable ? null : expeditionTeam?.Discoveries.Fires
        .FirstOrDefault(f=>f.Left<Campfire.Burns*.6f && FlatDistance(player.Position,f.GlobalPosition)<1.5f);
    private MeadowGifts.Item? NearbyGift()=>zone!=GardenZone.Expedition || !HandsAvailable || expeditionTeam?.Gifts.Offered is not {} gift || FlatDistance(player.Position,gift.Giver.Pet.Body.Position)>MeadowGifts.Reach ? null : gift;
    // Something a Pet has brought: it goes into the journal, the hands stay free.
    private void TakeGift(MeadowGifts.Item gift)
    {
        string name=gift.Giver.Pet.Pet.State.Name;Face(gift.GlobalPosition);StartReleasePose(false);
        if(expeditionTeam!.Gifts.Take() is not {} got){Notify(name+" pulls it back. Not so fast!",3);return;}
        Notify(got.Fresh ? $"{name} gave you {got.Thing.Called}!   ·   N: Gifts {ExpeditionKeepsakes.Seen(pet.Expedition)} of {ExpeditionKeepsakes.All.Count}" : $"{name} gave you {got.Thing.Called}!",5);Save();
    }
    private void TendFire(Campfire fire)
    {
        bool fresh=!fire.Lit;Face(fire.GlobalPosition);StartReleasePose(false);fire.Light();
        Notify(fresh ? "The fire is burning. Stay near it and the Pets will gather around." : "You added some wood.");
    }
    private void PickBerries(BerryBush bush)
    {
        if(bush.Take(player.Position+Vector3.Up*.6f)==0)return;
        var berries=new FruitTree { IsFeeder=true,SingleUse=true,Berry=bush.Kind,Position=player.Position };world.AddChild(berries);
        heldFruit=berries;var from=bush.GlobalPosition+Vector3.Up*.4f;BeginPickup(from);berries.Hold(from);
        Notify($"You picked {bush.Kind.Name}. Face a Pet to offer them.");
    }
}
