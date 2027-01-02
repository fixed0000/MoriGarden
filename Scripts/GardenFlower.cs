using System;
using System.Collections.Generic;
using Godot;

namespace Mori;

internal partial class GardenFlower : Node3D
{
    internal required GardenTreeState State { get; init; }
    private PlantShoot shoot=null!;
    internal Vector3 Focus=>GlobalPosition+Vector3.Up*shoot.Height;
    internal bool InBloom=>State.Stage==4;

    public override void _Ready()
    {
        shoot=new PlantShoot(State.Species);
        AddChild(shoot.Root);
        Advance(0,0,0);
    }

    internal void Advance(float dt,float rain,float clock)
    {
        GardenPlants.Step(State,dt,rain);
        shoot.Pose(State.Progress,clock+Position.X,MeadowWeather.Breeze);
    }
}

// Small established growth is built from a stem and successive leaves, with a separate opening corolla.
internal sealed class PlantShoot
{
    internal Node3D Root { get; }=new();
    private readonly Node3D bend=new(), head=new();
    private readonly MeshInstance3D seed,stem,bud;
    private readonly List<MeshInstance3D> leaves=new(), petals=new();
    private readonly GardenPlantSpecies kind;
    internal float Height {get;private set;}
    private static readonly SphereMesh oval=new() { Radius=.5f,Height=1,RadialSegments=12,Rings=5 };
    private static readonly CylinderMesh stalk=new() { TopRadius=.33f,BottomRadius=.56f,Height=1,RadialSegments=8 };

    internal PlantShoot(GardenPlantSpecies species)
    {
        kind=species;
        Root.AddChild(bend);
        seed=Part(Root,oval,"a3815e",new(0,.018f,0),new(.105f,.05f,.077f));
        stem=Part(bend,stalk,"587849",Vector3.Zero,Vector3.One);
        for(int i=0;i<6;i++)leaves.Add(Part(bend,oval,i%2==0 ? "758f52" : "516e42",Vector3.Zero,Vector3.One));
        bend.AddChild(head);
        string tint=kind.Id switch {"tide-bell"=>"849dc8","amber-pinwheel"=>"e8b053",_=>"dfa1aa"};
        bud=Part(head,oval,tint,Vector3.Zero,new(.105f,.15f,.105f));
        int count=kind.Id=="amber-pinwheel" ? 8 : 5;
        for(int i=0;i<count;i++)
            petals.Add(Part(head,oval,tint,Vector3.Zero,Vector3.One));
        Part(head,oval,kind.Id=="tide-bell" ? "ece3b0" : "ac713b",new(0,.022f,0),new(.095f,.045f,.095f));
    }

    private static MeshInstance3D Part(Node3D parent,Mesh mesh,string color,Vector3 at,Vector3 size)=>
        GardenArt.Surface(parent,mesh,at,size,new StandardMaterial3D { AlbedoColor=new(color),Roughness=.84f });

    internal void Pose(float p,float time,float breeze)
    {
        Height=kind.Height*Mathf.Lerp(.08f,1,Mathf.SmoothStep(.04f,.85f,p));
        if(!kind.Flower)Height=.47f*Mathf.SmoothStep(.04f,.28f,p);
        seed.Visible=p<kind.Start(1)+.035f;
        bend.Visible=p>kind.Start(1)*.7f;
        bend.Rotation=new(Mathf.Sin(time*1.55f)*(.03f+.09f*breeze),0,Mathf.Sin(time*1.24f)*(.035f+.12f*breeze));
        stem.Position=Vector3.Up*Height*.5f;
        stem.Scale=new(.035f,Mathf.Max(.015f,Height),.035f);
        for(int i=0;i<leaves.Count;i++)
        {
            float open=Mathf.SmoothStep(.10f+i*.055f,.30f+i*.073f,p);
            var leaf=leaves[i];leaf.Visible=open>.025f && (kind.Flower || i<3);
            float angle=i*2.39f;
            var way=new Vector3(Mathf.Cos(angle),.13f+(i%2)*.18f,Mathf.Sin(angle));
            leaf.Position=Vector3.Up*Height*(.21f+i*.102f)+way*(.08f*open);
            leaf.Basis=new Basis(Vector3.Up,-angle)*new Basis(Vector3.Back,.29f);
            leaf.Scale=new(.27f*open+.001f,.029f,.095f*open+.001f);
        }
        float opened=Mathf.SmoothStep(.70f,1,p);
        head.Visible=kind.Flower && p>=kind.Start(3);
        head.Position=Vector3.Up*Height;
        bud.Visible=opened<.96f;
        bud.Scale=new(.085f+.025f*opened,.14f*(1-opened)+.02f,.085f+.025f*opened);
        for(int i=0;i<petals.Count;i++)
        {
            float angle=i*Mathf.Tau/petals.Count;
            var petal=petals[i];petal.Visible=opened>.02f;
            float spread=kind.Id=="tide-bell" ? .095f : .142f;
            petal.Position=new(Mathf.Cos(angle)*spread*opened,kind.Id=="tide-bell" ? -.045f*opened : .028f,Mathf.Sin(angle)*spread*opened);
            petal.Basis=new Basis(Vector3.Up,-angle)*new Basis(Vector3.Back,kind.Id=="tide-bell" ? -.64f : .24f+(1-opened)*.8f);
            petal.Scale=new(.23f*opened+.001f,.035f,.095f*opened+.001f);
        }
    }
}
