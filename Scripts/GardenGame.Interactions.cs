using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private GodotObject? NearestPickup()
    {
        var options=new List<(GodotObject Target,Vector3 At)>();
        if(NearbyShell() is {} shell)options.Add((shell,shell.GlobalPosition));
        if(NearbyToy() is {} toy) options.Add((toy,toy.Position));
        if(NearbyChao() is {} chao) options.Add((chao.Body,chao.Body.Position));
        if(NearbyAnimal() is {} animal) options.Add((animal,animal.Position));
        if(NearbyCompanion() is {} companion) options.Add((companion.Body,companion.Body.Position));
        if(zone==GardenZone.Garden && NearbyTree() is {} tree)
            options.Add((tree,tree.HasFruitOnGround ? tree.FruitPosition : tree.Position));
        return options.OrderBy(item=>player.Position.DistanceSquaredTo(item.At)).Select(item=>item.Target).FirstOrDefault();
    }
}
