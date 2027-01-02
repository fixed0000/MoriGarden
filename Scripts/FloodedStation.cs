using System;
using System.Linq;
using Godot;

namespace Mori;

// Two places made for the arrival of the train. Flooded Station is the chosen one; Forgotten Hillside is kept for another
// location. Both are only reached with --arrival-preview so far, nothing in the game leads here.
internal static class ArrivalSites
{
    internal static bool Is(GardenZone zone)=>zone is GardenZone.FloodedStation or GardenZone.ForgottenHillside;
    internal static ArrivalSite? Of(GardenZone zone)=>zone switch{GardenZone.FloodedStation=>FloodedStation.Site,GardenZone.ForgottenHillside=>ForgottenHillside.Site,_=>null};
    internal static string Area(GardenZone zone)=>zone==GardenZone.ForgottenHillside ? WorldCatalog.Hillside : WorldCatalog.Station;
}

// Variant A: an immense drowned hall near the ocean.
internal static class FloodedStation
{
    private static ArrivalSite? site;
    internal static ArrivalSite Site=>site??=new(new("flooded-station.bin.gz"){Air=.0019f,Haze=new(.60f,.71f,.78f)},"StationWater",170.8,.90f,.46f,3.1f);
}

// Variant B: the train stands on an old terrace of a mountainside, in the middle of nowhere.
internal static class ForgottenHillside
{
    private static ArrivalSite? site;
    internal static ArrivalSite Site=>site??=new(new("forgotten-hillside.bin.gz"){Air=.00125f,Haze=new(.61f,.73f,.84f)},"HillsideWater",118,.86f,.50f,.95f);
}

// What the game needs to know about one of them: where one stands, walks and gets wet, and what light there is.
internal sealed class ArrivalSite
{
    internal ArrivalPlace Place { get; }
    internal NaturalWaterBody Water { get; }
    internal NavigationContext Ground { get; }
    internal double Seconds { get; }
    internal float SunStrength { get; }
    private readonly float exposureOut,exposureIn;
    internal ArrivalSite(ArrivalPlace place,string id,double seconds,float sun,float bright,float dark)
    {
        Place=place;Seconds=seconds;SunStrength=sun;exposureOut=bright;exposureIn=dark;
        Water=new(id,place.Bounds,place.Water,place.Bed,Sea:true,Surface:place.Level);Ground=new(false,null,Water:p=>Water.Contains(p));
    }
    internal Vector3 Arrival=>Place["Train"]+Vector3.Up*.02f;
    internal Vector3 Constrain(Vector3 p)=>new(Mathf.Clamp(p.X,Place.Bounds.Position.X,Place.Bounds.End.X),p.Y,Mathf.Clamp(p.Z,Place.Bounds.Position.Y,Place.Bounds.End.Y));
    // The eye gets used to the dark of the hall and to the light outside.
    internal float Exposure(Color light)=>Mathf.Lerp(Mathf.Lerp(exposureIn*2.1f,exposureIn,Mathf.SmoothStep(.04f,.16f,light.Luminance)),exposureOut,Mathf.SmoothStep(.20f,.46f,light.Luminance));
    internal Node3D Build(Node3D world)
    {
        var root=Place.Build(world);
        if(Place.StillWater.Length>0)
        {
            var skin=(ShaderMaterial)ArrivalShaders.Make("still",Place);
            foreach(var r in Place.StillWater)
                root.AddChild(new MeshInstance3D{Name="StillWater",Mesh=new PlaneMesh{Size=new(r[2]-r[0],r[3]-r[1]),SubdivideWidth=4,SubdivideDepth=8},Position=new((r[0]+r[2])/2,r.Length>4 ? r[4] : Place.Water,(r[1]+r[3])/2),MaterialOverride=skin,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,Layers=2});
            if(Place.Mirrored==null)skin.SetShaderParameter("has_mirror",0f);
            if(Place.Mirrored is {} m)root.AddChild(new ArrivalMirror{Name="StillWaterMirror",Level=Place.Water,Water=skin,Near=p=>p.X>m[0] && p.X<m[2] && p.Z>m[1] && p.Z<m[3]});
        }
        root.AddChild(new ArrivalAir{Name="ArrivalAir",Site=this});return root;
    }
}

// Characters have no baked light: they are lit with what the stones around them remember.
internal partial class ArrivalAir : Node
{
    internal ArrivalSite Site { get; init; }=null!;
    private Color light;private float exposure,lift=1;private bool ready;
    // A scene may open the eye a little further than the game does.
    internal float Lift { get; set; }=1;
    public override void _Ready(){ProcessPriority=50;Advance(1,true);}
    public override void _Process(double delta)=>Advance((float)delta,!ready);
    private void Advance(float dt,bool snap)
    {
        if(GetViewport().GetCamera3D() is not {} camera || GetTree().CurrentScene is not GardenGame game)return;
        ready=true;var person=game.ArrivalPerson;var near=Site.Place.Light((person.DistanceTo(camera.GlobalPosition)<14 ? person : camera.GlobalPosition)+Vector3.Up*.9f);var eye=Site.Place.Light(camera.GlobalPosition);
        float k=snap ? 1 : 1-MathF.Exp(-dt*3),e=snap ? 1 : 1-MathF.Exp(-dt*1.1f);light=light.Lerp(near,k);exposure=Mathf.Lerp(exposure,Site.Exposure(eye.Lerp(near,.4f)),e);
        lift=Mathf.Lerp(lift,Lift,snap ? 1 : 1-MathF.Exp(-dt*1.6f));game.SetArrivalLight(light,exposure*lift);
    }
}
