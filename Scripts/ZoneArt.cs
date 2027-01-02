using System.Linq;
using Godot;

namespace Mori;

// Saved as numbers (GardenSaveLocation): new zones are only appended.
public enum GardenZone { Garden, Lobby, Stadium, CoastalCove, Expedition, Academy, MarbleIsle, Village, FloodedStation, ForgottenHillside }

public static class ZoneArt
{
    public static readonly Vector3 GardenLobbyGate = new(-18.45f,.43f,-16.85f);
    public static readonly Vector3 PlazaStadiumPad = new(11.7f,0,-6);
    public static readonly Vector3 TamagochiMachine = new(-23.25f,0,-16.0f);
    public static Vector3 MachineStep => TamagochiMachine+Vector3.Back*1.42f;
    public static readonly Vector3 PlazaCoastalGate=new(11.7f,0,6);
    public static readonly Vector3 PlazaMeadowGate=new(-11.7f,0,6);
    public static readonly Vector3 PlazaGardenGate=new(0,0,-11);
    public static readonly Vector3 PlazaIsleGate=new(0,0,11);
    public static readonly Vector3 PlazaShop = new(-6,0,10);
    public static readonly Vector3 PlazaAcademyGate = new(-11.7f,0,-6);
    public static string Title(GardenZone zone) => zone switch
    {
        GardenZone.Garden => "MORI GARDEN",
        GardenZone.Lobby => "GARDEN PLAZA",
        GardenZone.CoastalCove => "COASTAL COVE",
        GardenZone.Academy => "TAMAGOCHI ACADEMY",
        GardenZone.MarbleIsle => "MARBLE ISLE",
        GardenZone.FloodedStation => "FLOODED STATION",
        GardenZone.ForgottenHillside => "FORGOTTEN HILLSIDE",
        GardenZone.Village => "TAMAGOCHI VILLAGE",
        _ => "TAMAGOCHI STADIUM"
    };

    public static void Portal(Node3D root,Vector3 position,string title,Color color,float scale=1,
        Material? stone=null,float yaw=0,string? view=null)
        => PortalArt.Build(root,position,yaw,title,new(2.8f*scale,3.35f*scale,.46f*scale,
            .78f*scale,color,new("719b9b"),stone,View:view));

    public static void Solid(Node3D root, Vector3 pos, Vector3 size,bool stone=false)
    {
        var body = new StaticBody3D { Position = pos };
        if (stone) body.SetMeta("stone",true);
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } }); root.AddChild(body);
    }

    public static void Build(Node3D root, GardenZone zone,System.Collections.Generic.IReadOnlyList<GardenTreeState>? trees=null)
    {
        if(zone==GardenZone.Stadium){StadiumArt.Build(root);return;}
        if(zone==GardenZone.Academy){AcademyArt.Build(root);return;}
        if (zone==GardenZone.CoastalCove) { GardenLandscape.BuildCoastal(root); return; }
        if (ArrivalSites.Of(zone) is {} arrival) { arrival.Build(root); return; }
        if (zone==GardenZone.Village) { VillageArt.Build(root); return; }
        if (zone==GardenZone.MarbleIsle) { MarbleIsle.Build(root); return; }
        if (zone != GardenZone.Garden) Solid(root,new(0,-.25f,0),new(76,.5f,76));
        if (zone == GardenZone.Garden)
        {
            GardenArt.BuildGarden(root,trees);
            root.AddChild(new WateringCan { Name="WateringCan" });
            root.AddChild(new ToyCar { Name="ToyCar" });
            root.AddChild(new ToyCar { Name="Rattle",IsRattle=true });
            root.AddChild(new ToyCar { Name="Flute",IsFlute=true });
            root.AddChild(new ToyCar { Name="ElectricGuitar",IsElectricGuitar=true });
            root.AddChild(new ToyCar { Name="Synthesizer",IsSynthesizer=true });
            root.AddChild(new ToyCar { Name="Drums",IsDrums=true });
            root.AddChild(new ToyCar { Name="BeachBall",IsBeachBall=true });
            root.AddChild(new BuildingBlocks());
            GardenArt.Cylinder(root,MachineStep+Vector3.Up*.065f,.94f,.13f,new("91a99a")).CreateConvexCollision();
            GardenArt.Cylinder(root,TamagochiMachine+Vector3.Up*.10f,1.0f,.20f,new("586c65")).CreateConvexCollision();
            var casing=GardenArt.Shape(root,new CapsuleMesh { Radius=.31f,Height=1.79f,RadialSegments=16,Rings=6 },
                TamagochiMachine+new Vector3(0,1.10f,-.67f),new(1,1,.70f),new("647d77"));
            casing.RotationDegrees=new(0,0,90);
            casing.CreateConvexCollision();
            GardenArt.Shape(root,new BoxMesh(),TamagochiMachine+new Vector3(0,.51f,-.70f),
                new(1.58f,.99f,.39f),new("647d77")).CreateConvexCollision();
            foreach(int side in new[]{-1,1})
                GardenArt.Shape(root,new BoxMesh(),TamagochiMachine+new Vector3(side*.71f,.46f,-.21f),
                    new(.23f,.81f,.90f),new("647d77")).CreateConvexCollision();
            var hatch=new Node3D { Name="MachineHatch",Position=TamagochiMachine+new Vector3(0,.25f,.39f) };
            root.AddChild(hatch);Barrier.Add(root,new BoxShape3D { Size=new(1.2f,2.4f,1.0f) },new(Basis.Identity,TamagochiMachine+new Vector3(0,1.2f,-.05f)),heroOnly:true);
            GardenArt.Shape(hatch,new BoxMesh(),new(0,.34f,0),new(1.20f,.68f,.10f),new("91b7a9"));
            GardenArt.Shape(root,new BoxMesh(),TamagochiMachine+new Vector3(0,1.51f,-.61f),
                new(.15f,.49f,.18f),new("556357"));
            GardenArt.Shape(root,new BoxMesh(),TamagochiMachine+new Vector3(0,1.89f,-.51f),
                new(1.75f,.38f,.13f),new("e4ba53"));
            root.AddChild(new Label3D { Text="TAMAGOCHI MACHINE",Position=TamagochiMachine+new Vector3(0,1.89f,-.438f),
                FontSize=48,PixelSize=.0020f,OutlineSize=0,Modulate=new Color("40372a") });
            root.AddChild(new TrainingAnimal { Skill=AnimalSkill.Swim, Home=new(-11,0,-2.2f), Position=new(-11,0,-2.2f) });
            root.AddChild(new TrainingAnimal { Skill=AnimalSkill.Fly, Home=new(5,0,-6), Position=new(5,0,-6) });
            root.AddChild(new TrainingAnimal { Name="Parrot",IsParrot=true,Skill=AnimalSkill.Fly, Home=new(11,0,3), Position=new(11,0,3) });
            root.AddChild(new TrainingAnimal { Name="Gorilla",IsGorilla=true,Skill=AnimalSkill.Power,Home=new(9,0,12),Position=new(9,0,12) });
            root.AddChild(new TrainingAnimal { Skill=AnimalSkill.Run, Home=new(3,0,9), Position=new(3,0,9) });
            root.AddChild(new TrainingAnimal { Skill=AnimalSkill.Power, Home=new(-4,0,-7), Position=new(-4,0,-7) });
            var gardenStone=GardenPlace.Masonry;
            Portal(root,GardenLobbyGate,"PLAZA",new("8f8c7e"),1.33f,gardenStone);
            // The name hangs before the rock, so that no angle hides its letters.
            if(root.FindChildren("*","Label3D",true,false).OfType<Label3D>().LastOrDefault(l=>l.Text=="PLAZA") is {} plate)plate.Position+=new Vector3(0,.05f,1.15f);
            for (int i=0;i<5;i++)
            {
                var at=new Vector3(-22.20f+i*.94f,.06f+i*.09f,-14.28f-i*.52f);
                var step=GardenArt.Surface(root,new CylinderMesh { TopRadius=1.16f,BottomRadius=1.26f,
                    Height=.72f,RadialSegments=7 },at+Vector3.Down*.36f,new(1.05f,1,.86f),gardenStone);
                step.RotationDegrees=new(0,12+i*17,0);
                GardenArt.StoneCollision(step);
            }
            GardenArt.StoneCollision(GardenArt.Surface(root,new BoxMesh(),
                GardenLobbyGate+new Vector3(0,-.24f,.08f),new(4.38f,.48f,1.82f),gardenStone));
            return;
        }
        PlazaArt.Build(root);
    }
}
