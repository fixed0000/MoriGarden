using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The weather over the gardens as it is seen and heard: rain, thunder, wind with leaves in it. MeadowWeather decides what
// comes next, GardenSky darkens the sky and makes the fog, TamagochiWeatherPlay is what the Pets make of it.
internal partial class GardenWeather : Node3D
{
    private AudioStreamPlayer rain=null!,rumble=null!,wind=null!;private int thunders;private float rumbleIn=-1;private CpuParticles3D leaves=null!;
    internal static void Build(Node3D world,GardenZone zone)
    {
        if(!MeadowWeather.OverGarden)return;
        world.AddChild(new GardenWeather{Name="GardenWeather"});MeadowRainfall.Build(world);
        MeadowWeather.Surface=at=>
        {
            if(!GodotObject.IsInstanceValid(world) || !world.IsInsideTree())return (0,false);
            var hit=world.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at+Vector3.Up*2,at+Vector3.Down*14,1));
            float ground=hit.Count>0 ? ((Vector3)hit["position"]).Y : -50,level=WaterArt.Level(zone,at);
            bool pool=zone==GardenZone.Garden ? GardenArt.IsPondWater(at) : WaterArt.Body(zone)?.Depth(new(at.X,at.Z))>.02f;
            return pool && level>ground-.02f ? (level,true) : (ground,false);
        };
    }
    public override void _Ready()
    {
        rain=new(){Stream=MeadowSounds.Rain,VolumeDb=-80};wind=new(){Stream=MeadowSounds.Wind,VolumeDb=-80};rumble=new(){Stream=MeadowSounds.Thunder,VolumeDb=-7};
        foreach(var player in new[]{rain,wind,rumble})AddChild(player);rain.Play();wind.Play(2);thunders=MeadowWeather.Thunders;
        leaves=new CpuParticles3D
        {
            Emitting=false,Amount=26,Lifetime=4.2f,LocalCoords=false,EmissionShape=CpuParticles3D.EmissionShapeEnum.Box,EmissionBoxExtents=new(9,1.6f,9),Direction=new(1,.05f,.35f),Spread=9,Gravity=new(0,-.35f,0),
            InitialVelocityMin=3.2f,InitialVelocityMax=5.6f,AngleMin=-180,AngleMax=180,AngularVelocityMin=-260,AngularVelocityMax=260,ScaleAmountMin=.7f,ScaleAmountMax=1.35f,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,
            Mesh=new QuadMesh{Size=new(.075f,.045f),Material=new StandardMaterial3D{VertexColorUseAsAlbedo=true,CullMode=BaseMaterial3D.CullModeEnum.Disabled,BillboardMode=BaseMaterial3D.BillboardModeEnum.Particles}},
            ColorInitialRamp=new Gradient{Offsets=new[]{0f,.4f,.7f,1f},Colors=new[]{new Color("7fa24c"),new Color("a8b85a"),new Color("d9b25a"),new Color("f3d9df")}}
        };
        AddChild(leaves);
    }
    public override void _Process(double delta)
    {
        if(GetViewport().GetCamera3D() is not {} camera)return;
        float dt=(float)delta;rain.VolumeDb=MeadowVoices.Loudness(.17f*MeadowWeather.Rain);wind.VolumeDb=MeadowVoices.Loudness(.26f*MeadowWeather.Breeze+.03f*MeadowWeather.Mist);
        if(thunders!=MeadowWeather.Thunders){thunders=MeadowWeather.Thunders;rumbleIn=1.1f;}
        if(rumbleIn>0 && (rumbleIn-=dt)<=0)rumble.Play();
        leaves.Emitting=MeadowWeather.Breeze>.3f;leaves.GlobalPosition=camera.GlobalPosition-camera.GlobalBasis.Z*5+new Vector3(-5,.6f,-1.5f);
    }
}

public partial class GardenGame
{
    // Checks run under the clear sky they were written for; the weather has its own.
    private static readonly bool GardenWeatherRuns=OS.GetCmdlineUserArgs() is var args && (args.Length==0 || args.Contains("--garden-weather-check") || args.Contains("--village-life-check") || args.Contains("--forecast-check") || args.Contains("--garden-weather-review"));
    private static readonly bool WeatherPlanned=OS.GetCmdlineUserArgs() is var args && (args.Length==0 || args.Contains("--forecast-check"));
    private int WeatherSeed { get { if(pet.WeatherSeed==0)pet.WeatherSeed=Random.Shared.Next(1,int.MaxValue);return pet.WeatherSeed; } }
    private void PlanWeather(){string area=travel.AreaId(zone);if(WeatherPlanned && WeatherPlan.Changes(area))MeadowWeather.Follow(s=>WeatherPlan.At(WeatherSeed,area,s),()=>camp?.Clock ?? pet.GardenSeconds);else MeadowWeather.Follow(null,null);}
    private bool OutdoorGarden=>zone is GardenZone.Garden or GardenZone.CoastalCove or GardenZone.MarbleIsle or GardenZone.Village;
    private float weatherTick;
    private void AdvanceGardenWeather(float dt)
    {
        if(MeadowWeather.OverGarden)MeadowWeather.Advance(dt);
        if((weatherTick+=dt)<1)return;
        float seconds=weatherTick;weatherTick=0;
        string area=travel.AreaId(zone);if(WeatherTaste.SeasonOf(area)==null || !GardenWeatherRuns)return;
        var sky=MeadowWeather.Sky;
        foreach(var (id,state) in PetsOutside())state.Joy=WeatherTaste.Drift(state.Joy,WeatherTaste.For(id,state).Feeling(area,sky),seconds);
    }
    private IEnumerable<(string Id,PetState State)> PetsOutside()
    {
        if(expeditionTeam!=null){foreach(var m in expeditionTeam.Members)if(m.Pet.State.CanAct)yield return (m.Pet.Id,m.Pet.State);}
        if(friend.Visible && petZone==zone && pet.CanAct)yield return ("main",pet);
        foreach(var egg in GardenResidents)if(egg.Visible && egg.Tamagochi is {CanAct:true} state)yield return (egg.Data.Id,state);
    }
    private string WeatherCard(PetState state)
    {
        string id=state==pet ? "main" : pet.GardenEggs.FirstOrDefault(e=>e.Tamagochi==state)?.Id ?? "main";var t=WeatherTaste.For(id,state);
        return $"Loves   {WeatherTaste.Name(t.Loved)} · {t.LovedSeason}\nDislikes   {WeatherTaste.Name(t.Disliked)} · {t.DislikedSeason}";
    }
}
