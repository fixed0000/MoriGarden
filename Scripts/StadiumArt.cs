using System;
using System.Linq;
using Godot;

namespace Mori;

internal static class StadiumArt
{
    internal static readonly Vector3 Ring=new(0,.25f,0);
    internal static void Build(Node3D root)
    {
        ZoneArt.Solid(root,new(0,-.3f,20),new(58,.6f,86));
        ZoneArt.Portal(root,new(0,0,-10),"GARDEN PLAZA",new("91a99f"),1.3f);
        StadiumHall.Build(root);
    }
    internal static Node3D Race(Node3D world,RaceCourse course)
    {var root=new Node3D{Name="RaceLandscape"};world.AddChild(root);StadiumRaceArt.Build(root,course);return root;}
    internal static Node3D Karate(Node3D world)
    {var root=new Node3D{Name="KarateGarden"};world.AddChild(root);StadiumKarateArt.Build(root);return root;}
    internal static void PrizeToys(Node3D world,PetState owner)
    {
        if(owner.Stadium.Toys.Contains("champion-rattle")){var toy=new ToyCar{Name="ChampionRattle",IsRattle=true,StadiumPrize=true};world.AddChild(toy);toy.Position=new(-2,0,9);}
        if(owner.Stadium.Toys.Contains("canyon-car")){var toy=new ToyCar{Name="CanyonPrizeCar",StadiumPrize=true};world.AddChild(toy);toy.Position=new(-4,0,9);}
        if(owner.Stadium.Toys.Contains("karate-ball")){var toy=new ToyCar{Name="KaratePrizeBall",IsBeachBall=true,StadiumPrize=true};world.AddChild(toy);toy.Position=new(-3,0,9);}
    }
}
