using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// Hollows of the trails where the rain stays. They are always in the same places, grow while the ground gets wet and dry
// up again (MeadowWeather.Wet). The terrain draws them from Mask; this node adds the rings, the drops and the sound.
internal partial class MeadowPuddles : Node3D
{
    internal readonly record struct Puddle(Vector2 At,float Radius);
    private static List<Puddle>? places;
    private const int Width=1024,Depth=832;
    private static MeadowPuddles? current;
    private readonly CpuParticles3D[] drops=new CpuParticles3D[4];
    private readonly AudioStreamPlayer3D[] sounds=new AudioStreamPlayer3D[2];
    private WaterFootsteps? rings;
    private int next,voice;
    internal static int Splashes { get; private set; }
    internal static IReadOnlyList<Puddle> Places=>places??=Find();
    private static List<Puddle> Find()
    {
        var random=new Random(9041);var found=new List<Puddle>();
        foreach(var path in WindfallMeadow.Trail)
            for(int i=2;i<path.Length-2;i+=3)
            {
                float radius=.42f+.42f*(float)random.NextDouble(),turn=(float)random.NextDouble()*Mathf.Tau,off=.55f*(float)random.NextDouble();var at=path[i]+Vector2.Right.Rotated(turn)*off;
                if(random.NextDouble()<.45 || !WindfallMeadow.Bounds.Grow(-6).HasPoint(at) || found.Any(p=>p.At.DistanceTo(at)<4.5f))continue;
                // Water stays only where it is level, and away from the river, the bridges and the fires.
                float low=float.MaxValue,high=float.MinValue;for(int k=0;k<8;k++){var p=at+Vector2.Right.Rotated(k*Mathf.Tau/8)*radius;float h=WindfallMeadow.Height(p.X,p.Y);low=Mathf.Min(low,h);high=Mathf.Max(high,h);}
                if(high-low>.13f || !WindfallMeadow.DryLand(at) || MeadowObstacles.Reserved(at,1.2f) || Campfire.Reserved(at,radius) || BerryBush.Reserved(at,radius))continue;
                found.Add(new(at,radius));
            }
        return found;
    }
    // 1 in the middle of a puddle, .30 at its edge when it is full. The shader and Size cut it at the same level.
    internal static Image Mask(Rect2I bounds)
    {
        var data=new byte[Width*Depth];float sx=(float)bounds.Size.X/(Width-1),sz=(float)bounds.Size.Y/(Depth-1);
        foreach(var (at,radius) in Places)
        {
            float reach=radius/.70f;int x0=(int)((at.X-reach-bounds.Position.X)/sx),x1=(int)((at.X+reach-bounds.Position.X)/sx)+1,z0=(int)((at.Y-reach-bounds.Position.Y)/sz),z1=(int)((at.Y+reach-bounds.Position.Y)/sz)+1;
            for(int z=Math.Max(0,z0);z<=Math.Min(Depth-1,z1);z++)for(int x=Math.Max(0,x0);x<=Math.Min(Width-1,x1);x++)
            {
                float value=1-new Vector2(bounds.Position.X+x*sx,bounds.Position.Y+z*sz).DistanceTo(at)/reach;
                if(value>0)data[z*Width+x]=Math.Max(data[z*Width+x],(byte)(value*255));
            }
        }
        return Image.CreateFromData(Width,Depth,false,Image.Format.R8,data);
    }
    // How far the water reaches from the middle at the moment; 0 = dry.
    internal static float Size(Puddle puddle)=>Mathf.Max(0,puddle.Radius/.70f*(1-Mathf.Lerp(1.02f,.30f,MeadowWeather.Wet*(2-MeadowWeather.Wet))));
    internal static Puddle? Under(Vector3 at)
    {
        if(MeadowWeather.Wet<=.05f)return null;
        var flat=new Vector2(at.X,at.Z);foreach(var puddle in Places)if(puddle.At.DistanceTo(flat)<Size(puddle) && Mathf.Abs(at.Y-WindfallMeadow.Height(at.X,at.Z))<.25f)return puddle;
        return null;
    }
    internal static void Build(Node3D world)=>world.AddChild(new MeadowPuddles{Name="MeadowPuddles"});
    public override void _EnterTree()=>current=this;
    public override void _ExitTree(){if(current==this)current=null;}
    public override void _Ready()
    {
        if(DisplayServer.GetName()=="headless")return;
        rings=new WaterFootsteps{Name="PuddleRings"};AddChild(rings);
        for(int i=0;i<drops.Length;i++)
        {
            var d=drops[i]=GardenGame.CreateSplashes(this);d.OneShot=true;d.Explosiveness=.95f;d.Amount=22;d.Lifetime=.55f;d.Spread=52;
        }
        for(int i=0;i<sounds.Length;i++)sounds[i]=SwimAudio.Attach(this);
    }
    // strength: .2 a careful step, 1 both feet at once.
    internal static void Splash(Vector3 at,float strength)
    {
        Splashes++;Throw(at,WindfallMeadow.Height(at.X,at.Z),strength);
    }
    // The same drops, rings and sound on any water.
    internal static void Throw(Vector3 at,float ground,float strength)
    {
        if(current is not {rings:{} rings} here || !IsInstanceValid(here))return;
        var spot=new Vector3(at.X,ground,at.Z);
        rings.Contact(spot,ground,1+4.5f*strength);
        var d=here.drops[here.next++%here.drops.Length];d.GlobalPosition=spot+Vector3.Up*.03f;d.InitialVelocityMin=.5f+.7f*strength;d.InitialVelocityMax=.9f+1.6f*strength;d.Restart();d.Emitting=true;
        var sound=here.sounds[here.voice++%here.sounds.Length];sound.GlobalPosition=spot;sound.PitchScale=1.28f-.36f*strength+GD.Randf()*.12f;sound.VolumeDb=-19+8*strength;sound.Play();
    }
}
