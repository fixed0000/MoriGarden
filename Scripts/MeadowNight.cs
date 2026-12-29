using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// Day and night on the meadow. The clock is the garden's own (GardenDayCycle); this only tells the finds, the small life
// and the Pets how dark it is.
internal static partial class MeadowNight
{
    // 0 in the daytime, 1 in the middle of the night.
    internal static float Dark { get; private set; }
    internal static bool IsNight=>Dark>.5f;
    internal static void Set(float dark){if(Mathf.Abs(dark-Dark)<.004f && dark is not (0 or 1))return;Dark=dark;MeadowFindArt.Night(dark);}

    // What shines by itself after sunset, how brightly and how far.
    private static readonly Dictionary<string,(string Color,float Energy,float Range,float Height)> shining=new(StringComparer.Ordinal)
    {
        ["lantern-plant"]=("ffb45a",1.9f,4.2f,.62f),["crystal-cluster"]=("8fe6ff",1.6f,4.0f,.45f),["veined-stone"]=("7fe0d2",1.0f,2.8f,.42f),["mushroom-ring"]=("c8f0a8",.9f,2.8f,.34f)
    };
    internal static bool Shines(string model)=>shining.ContainsKey(model);
    internal static OmniLight3D? Lamp(string model)
    {
        if(!shining.TryGetValue(model,out var lamp))return null;
        return new NightLamp { Name="NightLamp",Full=lamp.Energy,LightColor=new(lamp.Color),OmniRange=lamp.Range,OmniAttenuation=1.4f,LightEnergy=0,Visible=false,Position=Vector3.Up*lamp.Height,ShadowEnabled=false,
            DistanceFadeEnabled=true,DistanceFadeBegin=30,DistanceFadeLength=10,LightSpecular=.2f };
    }
    private sealed partial class NightLamp : OmniLight3D
    {
        internal float Full { get; init; }
        private float time=GD.Randf()*20;
        public override void _Process(double delta)
        {
            Visible=Dark>.02f;if(!Visible)return;
            time+=(float)delta;LightEnergy=Full*Dark*(.88f+.12f*Mathf.Sin(time*1.1f));
        }
    }
    // Timid Pets stay closer to the player in the dark.
    internal static float Closer(PetState pet)=>1-.45f*Dark*TamagochiFindReactions.Temper(pet).Timid;
}

// The air of the meadow around the camera: drifting seeds by day, fireflies in the grass by night, and its sounds.
internal partial class MeadowAir : Node3D
{
    private const float Box=30;
    private const int Flies=70,Seeds=34;
    private MultiMesh? flies,seeds;
    private readonly Vector3[] flyAt=new Vector3[Flies],seedAt=new Vector3[Seeds];
    private readonly Vector2I[] flyCell=new Vector2I[Flies];
    private float time;
    internal static MeadowAir Build(Node3D world){var air=new MeadowAir { Name="MeadowAir" };world.AddChild(air);return air;}
    public override void _Ready()
    {
        if(DisplayServer.GetName()=="headless"){SetProcess(false);return;}
        MultiMesh Add(int count,float size,Color color,bool shine)
        {
            var skin=new StandardMaterial3D { VertexColorUseAsAlbedo=true,ShadingMode=shine ? BaseMaterial3D.ShadingModeEnum.Unshaded : BaseMaterial3D.ShadingModeEnum.PerPixel,Transparency=BaseMaterial3D.TransparencyEnum.Alpha,
                BillboardMode=BaseMaterial3D.BillboardModeEnum.Enabled,BillboardKeepScale=true,AlbedoTexture=FindLife.Dot() };
            var multi=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseColors=true,Mesh=new QuadMesh{Size=Vector2.One*size},InstanceCount=count };
            for(int i=0;i<count;i++)multi.SetInstanceColor(i,color);
            AddChild(new MultiMeshInstance3D { Multimesh=multi,MaterialOverride=skin,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,CustomAabb=new(new(-2000,-50,-2000),new(4000,200,4000)) });
            return multi;
        }
        flies=Add(Flies,.13f,new("eaff8c"),true);seeds=Add(Seeds,.030f,new(1,1,.96f,.75f),false);
        Array.Fill(flyCell,new Vector2I(int.MinValue,0));
        for(int i=0;i<Seeds;i++)seedAt[i]=new(GD.Randf()*Box,GD.Randf()*2.6f+.3f,GD.Randf()*Box);
        voices=new MeadowVoices();AddChild(voices);
    }
    private MeadowVoices? voices;
    private static float Wrap(float home,float centre)=>home+Mathf.Floor((centre-home)/Box+.5f)*Box;
    public override void _Process(double delta)
    {
        if(GetViewport().GetCamera3D() is not {} camera || flies==null)return;
        float dt=(float)delta,dark=MeadowNight.Dark*(1-MeadowWeather.Rain);bool dry=MeadowWeather.Rain<.5f;time+=dt;var eye=camera.GlobalPosition;
        flies.VisibleInstanceCount=dark>.03f ? Flies : 0;seeds!.VisibleInstanceCount=MeadowNight.Dark<.6f && dry ? Seeds : 0;
        if(dark>.03f)
            for(int i=0;i<Flies;i++)
            {
                float o=i*2.399f,homeX=Mathf.PosMod(i*7.13f,Box),homeZ=Mathf.PosMod(i*11.71f+i*i*.37f,Box),x=Wrap(homeX,eye.X),z=Wrap(homeZ,eye.Z);
                var cell=new Vector2I(Mathf.RoundToInt(x),Mathf.RoundToInt(z));
                if(cell!=flyCell[i])
                {
                    // It lives in the grass; over the water it dances just above it.
                    flyCell[i]=cell;float ground=WindfallMeadow.Height(x,z);var p=new Vector2(x,z);
                    if(WindfallMeadow.Water.Depth(p)>0)ground=WindfallMeadow.Water.LevelAt(p);
                    flyAt[i]=new(x,ground,z);
                }
                var at=flyAt[i]+new Vector3(Mathf.Sin(time*.31f+o)*1.1f+.25f*Mathf.Sin(time*.9f+o*2),.30f+.55f*(.5f+.5f*Mathf.Sin(time*.27f+o*1.7f)),Mathf.Cos(time*.25f+o*1.3f)*1.1f);
                float blink=Mathf.Pow(.5f+.5f*Mathf.Sin(time*1.25f+o*3),2)*dark*Mathf.SmoothStep(.8f,2.2f,at.DistanceTo(eye));
                flies.SetInstanceTransform(i,new(Basis.Identity.Scaled(Vector3.One*Mathf.Max(.001f,blink)),at));
            }
        if(MeadowNight.Dark<.6f && dry)
        {
            float fade=(1-MeadowNight.Dark/.6f)*(1-2*MeadowWeather.Rain);
            for(int i=0;i<Seeds;i++)
            {
                float o=i*1.7f;seedAt[i]+=(new Vector3(.10f*Mathf.Sin(time*.4f+o),0,.10f*Mathf.Cos(time*.33f+o))+MeadowWind.Along*(.9f*MeadowWind.Breeze+4.5f*MeadowWind.GustAt(eye)))*dt;
                float x=Wrap(seedAt[i].X,eye.X),z=Wrap(seedAt[i].Z,eye.Z);var at=new Vector3(x,eye.Y-1.6f+seedAt[i].Y+.18f*Mathf.Sin(time*.5f+o*2),z);
                seeds.SetInstanceTransform(i,new(Basis.Identity.Scaled(Vector3.One*Mathf.Max(.001f,fade*Mathf.SmoothStep(.6f,1.6f,at.DistanceTo(eye)))),at));
            }
        }
        voices?.Step(eye,dt);
    }
}

// Wind, birds, crickets, frogs, an owl and the river. All of it is made here; nothing is recorded.
internal partial class MeadowVoices : Node3D
{
    private AudioStreamPlayer rustle=null!,wind=null!,crickets=null!,rain=null!,rumble=null!;
    private int thunders;
    private float rumbleIn=-1,loud;
    private AudioStreamPlayer3D river=null!,caller=null!,second=null!;
    private static List<Vector3>? shore;
    private float birdAt=2,nightAt=6,search;
    private Vector3 riverTo;
    public override void _Ready()
    {
        rain=new AudioStreamPlayer { Stream=MeadowSounds.Rain,VolumeDb=-60 };rumble=new AudioStreamPlayer { Stream=MeadowSounds.Thunder,VolumeDb=-7 };AddChild(rain);AddChild(rumble);rain.Play();thunders=MeadowWeather.Thunders;
        rustle=new AudioStreamPlayer { Stream=MeadowSounds.Wind,VolumeDb=-60,PitchScale=2.1f };AddChild(rustle);rustle.Play(3);
        wind=new AudioStreamPlayer { Stream=MeadowSounds.Wind,VolumeDb=-60 };crickets=new AudioStreamPlayer { Stream=MeadowSounds.Crickets,VolumeDb=-60 };
        river=new AudioStreamPlayer3D { Stream=MeadowSounds.River,VolumeDb=-13,UnitSize=5,MaxDistance=26 };
        caller=new AudioStreamPlayer3D { UnitSize=9,MaxDistance=60 };second=new AudioStreamPlayer3D { UnitSize=9,MaxDistance=60 };
        foreach(var player in new Node[]{wind,crickets,river,caller,second})AddChild(player);
        wind.Play();crickets.Play();river.Play();
    }
    // Every few metres one point of the water's surface.
    private static List<Vector3> Shore()
    {
        if(shore!=null)return shore;
        shore=new();var water=WindfallMeadow.Water;
        for(float x=2;x<84;x+=3)for(float z=-74;z<64;z+=3){var p=new Vector2(x,z);if(water.Depth(p)>.05f)shore.Add(new(x,water.LevelAt(p),z));}
        return shore;
    }
    internal static float Loudness(float share)=>share<=.001f ? -80 : Mathf.LinearToDb(share);
    internal void Step(Vector3 eye,float dt)
    {
        float dark=MeadowNight.Dark,t=Time.GetTicksMsec()*.001f;
        float gust=MeadowWind.GustAt(eye);loud=Mathf.Lerp(loud,gust,1-Mathf.Exp(-dt*1.8f));rustle.VolumeDb=Loudness(.24f*loud);
        wind.VolumeDb=Loudness((.10f*(.75f+.25f*Mathf.Sin(t*.11f))+.30f*loud)*Mathf.Lerp(1,.7f,dark));crickets.VolumeDb=Loudness(.075f*dark*(1-MeadowWeather.Rain));
        rain.VolumeDb=Loudness(.17f*MeadowWeather.Rain);
        // The flash comes first.
        if(thunders!=MeadowWeather.Thunders){thunders=MeadowWeather.Thunders;rumbleIn=1.3f;}
        if(rumbleIn>0 && (rumbleIn-=dt)<=0)rumble.Play();
        if(MeadowWeather.Rain>.3f){birdAt=Mathf.Max(birdAt,3);nightAt=Mathf.Max(nightAt,4);}
        search-=dt;
        if(search<=0){search=.5f;riverTo=Shore().MinBy(p=>p.DistanceSquaredTo(eye));}
        river.GlobalPosition=river.GlobalPosition.DistanceTo(riverTo)>20 ? riverTo : river.GlobalPosition.Lerp(riverTo,1-Mathf.Exp(-dt*2));
        birdAt-=dt;nightAt-=dt;
        if(birdAt<=0 && dark<.45f)
        {
            // Somewhere up in the trees, sometimes with an answer from the other side.
            var song=MeadowSounds.Birds[(int)(GD.Randi()%(uint)MeadowSounds.Birds.Length)];birdAt=2.5f+GD.Randf()*7;
            Call(caller,song,Around(eye,9,18,4),-15,.92f+GD.Randf()*.2f);if(GD.Randf()<.35f && !second.Playing)Call(second,song,Around(eye,14,24,5),-19,.85f+GD.Randf()*.12f);
        }
        if(nightAt<=0 && dark>.45f)
        {
            nightAt=5+GD.Randf()*9;bool wet=riverTo.DistanceTo(eye)<22;
            if(wet && GD.Randf()<.6f)Call(caller,MeadowSounds.Frog,riverTo+new Vector3(GD.Randf()*4-2,0,GD.Randf()*4-2),-14,.9f+GD.Randf()*.3f);
            else if(GD.Randf()<.5f)Call(second,MeadowSounds.Owl,Around(eye,16,28,6),-12,.95f+GD.Randf()*.08f);
        }
    }
    private static Vector3 Around(Vector3 eye,float near,float far,float up){float a=GD.Randf()*Mathf.Tau,r=Mathf.Lerp(near,far,GD.Randf());return eye+new Vector3(Mathf.Sin(a)*r,up,Mathf.Cos(a)*r);}
    private static void Call(AudioStreamPlayer3D player,AudioStream sound,Vector3 at,float volume,float pitch){player.GlobalPosition=at;player.Stream=sound;player.VolumeDb=volume;player.PitchScale=pitch;player.Play();}
}

internal static class MeadowSounds
{
    private static AudioStreamWav? flutter;
    // Many small wings at once: short soft puffs, quicker and quieter as they get away.
    internal static AudioStreamWav Flutter=>GodotObject.IsInstanceValid(flutter) ? flutter! : flutter=Wings();
    private static AudioStreamWav Wings()
    {
        var random=new Random(77);var samples=new float[(int)(1.5f*Rate)];float soft=0;
        for(int bird=0;bird<6;bird++)
        {
            float start=.05f*bird+.05f*(float)random.NextDouble(),beat=17+5*(float)random.NextDouble();
            for(int i=(int)(start*Rate);i<samples.Length;i++)
            {
                float t=(float)i/Rate-start,puff=Mathf.Pow(Mathf.Max(0,Mathf.Sin(Mathf.Tau*beat*t)),3);soft+=(((float)random.NextDouble()*2-1)-soft)*.34f;
                samples[i]+=soft*puff*Mathf.Exp(-t*2.9f);
            }
        }
        return Pack(samples,false,.8f);
    }
    private const int Rate=22050;
    private static AudioStreamWav? wind,crickets,river,owl,frog,rainfall,thunder;
    private static AudioStreamWav[]? birds;
    private static AudioStreamWav Pack(float[] samples,bool loop,float peak)
    {
        float top=samples.Max(Mathf.Abs);var data=new byte[samples.Length*2];
        for(int i=0;i<samples.Length;i++){short v=(short)(samples[i]/Mathf.Max(top,.0001f)*peak*32000);data[2*i]=(byte)v;data[2*i+1]=(byte)(v>>8);}
        var stream=new AudioStreamWav { MixRate=Rate,Format=AudioStreamWav.FormatEnum.Format16Bits,Data=data };
        if(loop){stream.LoopMode=AudioStreamWav.LoopModeEnum.Forward;stream.LoopEnd=samples.Length;}
        return stream;
    }
    // The last second is laid over the first one, so the loop has no seam.
    private static float[] Seamless(float seconds,Func<float,float,float> signal)
    {
        int n=(int)(seconds*Rate),over=Rate;var random=new Random(4711);var raw=new float[n+over];
        for(int i=0;i<raw.Length;i++)raw[i]=signal((float)i/Rate,(float)random.NextDouble()*2-1);
        for(int i=0;i<over;i++){float a=(float)i/over;raw[i]=raw[i]*Mathf.Sin(a*Mathf.Pi/2)+raw[n+i]*Mathf.Cos(a*Mathf.Pi/2);}
        return raw[..n];
    }
    private static float[] Once(float seconds,Func<float,float> signal){var raw=new float[(int)(seconds*Rate)];for(int i=0;i<raw.Length;i++)raw[i]=signal((float)i/Rate);return raw;}
    internal static AudioStreamWav Wind { get { if(wind!=null)return wind;float a=0,b=0;return wind=Pack(Seamless(11,(t,n)=>{float open=.012f+.010f*Mathf.Sin(t*Mathf.Tau/11*2)+.006f*Mathf.Sin(t*Mathf.Tau/11*5);a+=(n-a)*(open+.01f);b+=(a-b)*.08f;return b*(1+.45f*Mathf.Sin(t*Mathf.Tau/11*3));}),true,.9f); } }
    // A soft hiss with many small drops in it.
    internal static AudioStreamWav Rain
    {
        get
        {
            if(rainfall!=null)return rainfall;float a=0,b=0,c=0;var random=new Random(77);
            var drops=new float[(int)(8*Rate)];for(int i=0;i<2600;i++){int at=random.Next(drops.Length-600);float loud=.10f+.5f*MathF.Pow((float)random.NextDouble(),3),hz=1400+3200*(float)random.NextDouble();for(int k=0;k<420;k++)drops[at+k]+=loud*Mathf.Exp(-k/70f)*Mathf.Sin(Mathf.Tau*hz*k/Rate);}
            return rainfall=Pack(Seamless(7,(t,n)=>{a+=(n-a)*.42f;b+=(a-b)*.05f;c+=(n-c)*.02f;return (a-b)*.50f+c*.8f+drops[Math.Min(drops.Length-1,(int)(t*Rate))]*.8f;}),true,.7f);
        }
    }
    // Far away, rolling out slowly.
    internal static AudioStreamWav Thunder
    {
        get
        {
            if(thunder!=null)return thunder;float a=0,b=0;var random=new Random(31);
            return thunder=Pack(Once(5.5f,t=>{float n=(float)random.NextDouble()*2-1;a+=(n-a)*.030f;b+=(a-b)*.030f;float roll=Mathf.SmoothStep(0,.25f,t)*Mathf.Exp(-t*.75f)*(.65f+.35f*Mathf.Sin(t*5.1f)*Mathf.Sin(t*2.3f+1));return b*roll*(1-Mathf.SmoothStep(4.5f,5.5f,t));}),false,.75f);
        }
    }
    internal static AudioStreamWav River
    {
        get
        {
            if(river!=null)return river;
            var random=new Random(12);var drops=Enumerable.Range(0,70).Select(_=>(At:(float)random.NextDouble()*6.9f,Hz:380+700*(float)random.NextDouble(),Loud:.15f+.5f*(float)random.NextDouble())).ToArray();float a=0,b=0;
            return river=Pack(Seamless(6,(t,n)=>
            {
                a+=(n-a)*.16f;b+=(a-b)*.03f;float sound=(a-b)*.55f;
                foreach(var (at,hz,loud) in drops){float after=t-at;if(after>=0 && after<.09f)sound+=loud*.30f*Mathf.Sin(Mathf.Tau*(hz*after+hz*3.2f*after*after))*Mathf.Sin(Mathf.Pi*after/.09f);}
                return sound;
            }),true,.8f);
        }
    }
    // Two of them, not quite together.
    internal static AudioStreamWav Crickets=>crickets??=Pack(Seamless(5,(t,_)=>
    {
        float One(float t,float every,float hz,float loud){float beat=Mathf.PosMod(t,every);int pulse=(int)(beat/.045f);if(pulse>2)return 0;float p=beat-pulse*.045f;return p<.030f ? loud*Mathf.Sin(Mathf.Pi*p/.030f)*Mathf.Sin(Mathf.Tau*hz*t) : 0;}
        return One(t,.5f,4350,1)+One(t+.21f,.625f,3920,.6f)+One(t+.4f,1.25f,4700,.35f);
    }),true,.7f);
    internal static AudioStreamWav[] Birds
    {
        get
        {
            if(birds!=null)return birds;
            // Each note: when it starts, how long it is, from which pitch to which, and how much it trills.
            AudioStreamWav Song(float seconds,params (float At,float Length,float From,float To,float Trill)[] notes)=>Pack(Once(seconds,t=>
            {
                float sound=0;
                foreach(var n in notes)
                {
                    float p=t-n.At;if(p<0 || p>=n.Length)continue;float k=p/n.Length;
                    float phase=Mathf.Tau*(n.From*p+(n.To-n.From)*p*p/(2*n.Length))+n.Trill*Mathf.Sin(Mathf.Tau*27*p);
                    sound+=Mathf.Pow(Mathf.Sin(Mathf.Pi*k),.7f)*(Mathf.Sin(phase)+.16f*Mathf.Sin(phase*2));
                }
                return sound;
            }),false,.6f);
            return birds=new[]
            {
                Song(1.0f,(0,.14f,3300,4100,0),(.20f,.12f,3900,3300,0),(.38f,.34f,3500,3700,9)),
                Song(.9f,(0,.22f,4300,3500,0),(.30f,.42f,3300,3150,0)),
                Song(1.1f,(0,.07f,4600,5200,0),(.12f,.07f,4600,5200,0),(.24f,.07f,4600,5200,0),(.36f,.07f,4600,5200,0),(.55f,.30f,4900,3600,4)),
                Song(1.3f,(0,.18f,2700,3100,0),(.26f,.18f,3100,2900,0),(.52f,.16f,2900,3500,0),(.76f,.40f,3500,2800,6))
            };
        }
    }
    internal static AudioStreamWav Owl=>owl??=Pack(Once(1.9f,t=>
    {
        float sound=0;foreach(var (at,length,hz) in new[]{(0f,.36f,372f),(.62f,.20f,385f),(.90f,.70f,366f)}){float p=t-at;if(p<0 || p>=length)continue;float k=p/length;sound+=Mathf.Pow(Mathf.Sin(Mathf.Pi*k),.8f)*(Mathf.Sin(Mathf.Tau*(hz*p-12*p*p)+.5f*Mathf.Sin(Mathf.Tau*5*p))+.10f*Mathf.Sin(Mathf.Tau*hz*2*p));}
        return sound;
    }),false,.55f);
    internal static AudioStreamWav Frog=>frog??=Pack(Once(.75f,t=>
    {
        float sound=0;foreach(var (at,length,hz) in new[]{(0f,.17f,560f),(.27f,.30f,620f)}){float p=t-at;if(p<0 || p>=length)continue;float k=p/length;sound+=Mathf.Sin(Mathf.Pi*k)*(.35f+.65f*Mathf.Abs(Mathf.Sin(Mathf.Tau*31*p)))*(Mathf.Sin(Mathf.Tau*hz*p)+.5f*Mathf.Sin(Mathf.Tau*hz*1.93f*p));}
        return sound;
    }),false,.5f);
}
