using System;
using System.Linq;
using Godot;

namespace Mori;

// The weather of the meadow: clear for a while, clouds gather, a shower, and after it wet grass and a rainbow. Its time
// is the time of the garden: WeatherPlan writes it down for every day. Every other place keeps its clear sky.
internal static class MeadowWeather
{
    internal enum Phase { Clear,Gathering,Rain,Clearing,Overcast,Fog,Windy }
    private static float cloud,rain,wet,rainbow,flash,left=200;
    private static Random random=new(5);
    private static bool here,garden;
    private static float mist,breeze,gust;
    // Fog and a windy spell come in the gardens; the meadow has its own wind.
    internal static float Mist=>here ? mist : 0;
    internal static float Breeze=>here ? breeze*(.55f+.45f*gust) : 0;
    internal static bool OverGarden=>here && garden;
    internal static bool Stormy { get; private set; }
    // Counts the changes of the sky that a Pet can answer.
    internal static int Turns { get; private set; }
    private static SkyKind? seen;
    internal static SkyKind? Sky
    {
        get
        {
            if(!here)return null;
            if(Raining)return Stormy ? SkyKind.Storm : SkyKind.Rain;
            if(mist>.5f)return SkyKind.Fog;
            if(breeze>.5f || !garden && MeadowWind.Strong)return SkyKind.Wind;
            if(cloud>.6f)return SkyKind.Cloudy;
            return MeadowNight.Dark<.45f && cloud<.35f ? SkyKind.Sunny : null;
        }
    }
    // Where drops fall: the height, and whether it is water. Set by the place; the meadow knows its own ground.
    internal static Func<Vector3,(float Y,bool Pool)>? Surface { get; set; }
    private static bool rumbled;
    internal static Phase Now { get; private set; }
    internal static float Cloud=>here ? cloud : 0;
    internal static float Rain=>here ? rain : 0;
    internal static float Wet=>here ? wet : 0;
    internal static float Rainbow=>here ? rainbow*(1-MeadowNight.Dark) : 0;
    internal static float Flash=>here ? flash : 0;
    internal static bool Raining=>Rain>.35f;
    internal static int Showers { get; private set; }
    internal static int Thunders { get; private set; }
    internal static float Clock { get; private set; }
    internal static ShaderMaterial? Ground { get; set; }
    // In the game the weather follows the plan of the day (WeatherPlan): Plan tells what the sky does at a second of the garden's
    // clock. Without a plan (the checks) it goes its own way.
    private static Func<double,(WeatherSpell Kind,float Gone,float Left)>? plan;private static Func<double>? clock;private static double planned;
    internal static void Follow(Func<double,(WeatherSpell Kind,float Gone,float Left)>? spells,Func<double>? seconds){plan=spells;clock=seconds;if(plan!=null && here)CatchUp();}
    // Somewhere else, or after a night: the sky is as it would be if one had been there the whole time.
    private static void CatchUp()
    {
        double now=clock!();Now=Phase.Clear;cloud=rain=wet=rainbow=flash=mist=breeze=0;Stormy=false;
        for(double t=Math.Max(0,now-260);t<now;t+=1){planned=t;Keep(plan!(t));Drift(1);}
        planned=now;flash=0;seen=Sky;
    }
    private static void Keep((WeatherSpell Kind,float Gone,float Left) spell)
    {
        var phase=spell.Kind switch
        {
            WeatherSpell.Rain or WeatherSpell.Storm=>spell.Gone<WeatherPlan.GatherSeconds ? Phase.Gathering : spell.Left>WeatherPlan.ClearSeconds ? Phase.Rain : Phase.Clearing,
            WeatherSpell.Overcast=>Phase.Overcast,WeatherSpell.Fog=>Phase.Fog,WeatherSpell.Wind=>Phase.Windy,_=>Phase.Clear
        };
        if(phase!=Now)Turn(phase,spell.Left);left=spell.Left;if(phase==Phase.Rain){Stormy=spell.Kind==WeatherSpell.Storm;left-=WeatherPlan.ClearSeconds;}
    }
    // Called with every change of the place.
    internal static void Enter(bool meadow,bool overGarden=false)
    {
        here=meadow || overGarden;garden=overGarden && !meadow;Surface=null;seen=Sky;if(!here)flash=0;
        if(!garden && Now is Phase.Fog or Phase.Windy or Phase.Overcast)Turn(Phase.Clear,120);
    }
    internal static void Begin(int seed){random=new(seed);if(Now==Phase.Clear)left=Math.Max(left,150+130*(float)random.NextDouble());}
    internal static void Turn(Phase phase,float seconds)
    {
        Now=phase;left=seconds;if(phase==Phase.Rain){Showers++;rumbled=false;Stormy=garden && random.NextDouble()<.28;}
    }
    internal static void Clear(){Turn(Phase.Clear,400);cloud=rain=wet=rainbow=flash=mist=breeze=0;Stormy=false;seen=Sky;}
    internal static void Advance(float dt)
    {
        if(!here)return;
        Clock+=dt;
        if(plan!=null)
        {
            double now=clock!();if(Math.Abs(now-planned)>6){CatchUp();return;}
            planned=now;Keep(plan(now));Drift(dt);return;
        }
        left-=dt;
        if(left<=0)
            switch(Now)
            {
                case Phase.Clear when garden: {double d=random.NextDouble();Turn(d<.46 ? Phase.Gathering : d<.64 ? Phase.Windy : d<.82 ? Phase.Fog : Phase.Overcast,d<.46 ? 16 : 80+60*(float)random.NextDouble());break;}
                case Phase.Overcast or Phase.Fog or Phase.Windy: Turn(Phase.Clear,170+150*(float)random.NextDouble());break;
                case Phase.Clear: Turn(Phase.Gathering,16);break;
                case Phase.Gathering: Turn(Phase.Rain,70+55*(float)random.NextDouble());break;
                case Phase.Rain: Turn(Phase.Clearing,18);break;
                case Phase.Clearing: Turn(Phase.Clear,300+240*(float)random.NextDouble());break;
            }
        Drift(dt);
    }
    // The sky moves slowly towards what the weather is now.
    private static void Drift(float dt)
    {
        static float To(float value,float goal,float step)=>Mathf.MoveToward(value,goal,step);
        cloud=To(cloud,Now is Phase.Gathering or Phase.Rain ? 1 : Now==Phase.Overcast ? .78f : Now==Phase.Fog ? .45f : 0,dt/15);
        mist=To(mist,Now==Phase.Fog ? 1 : 0,dt/14);breeze=To(breeze,Now==Phase.Windy || Now==Phase.Rain && Stormy ? 1 : 0,dt/7);gust=.5f+.5f*Mathf.Sin(Clock*.55f)*Mathf.Sin(Clock*.23f+1.3f);
        rain=To(rain,Now==Phase.Rain ? 1 : 0,dt/(Now==Phase.Rain ? 9 : 12));
        wet=To(wet,rain>.2f ? 1 : 0,dt/(rain>.2f ? 28 : 200));
        // The arch stands while the ground is still wet and the sun is back.
        rainbow=To(rainbow,Now is Phase.Clearing or Phase.Clear && wet>.62f && rain<.35f ? 1 : 0,dt/9);
        flash=To(flash,0,dt*2.2f);
        if(Now==Phase.Rain && !rumbled && left<48){rumbled=true;if(random.NextDouble()<.6)Thunder();}
        if(Now==Phase.Rain && Stormy && rain>.8f && random.NextDouble()<dt*.055)Thunder();
        if(Sky is {} sky && sky!=seen){seen=sky;Turns++;}
        Ground?.SetShaderParameter("wet",wet);
    }
    internal static void Thunder(){Thunders++;flash=1;}
}

// What of the weather can be seen: streaks around the camera and rings where drops fall.
internal partial class MeadowRainfall : Node3D
{
    private const int Streaks=1900,Rings=90;
    private MultiMeshInstance3D? fall;
    private MultiMesh? rings;
    private bool sheltered;private float coverAt;
    private readonly Vector3[] ringAt=new Vector3[Rings];
    private readonly float[] ringAge=new float[Rings],ringSize=new float[Rings];
    private readonly ShaderMaterial skin=new(){ Shader=new Shader { Code="""
        shader_type spatial;
        render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, skip_vertex_transform;
        uniform float amount=0.0;
        uniform float clock=0.0;
        uniform vec3 tint=vec3(.80,.88,.95);
        uniform vec4 covers[24];
        varying float fade;
        void vertex() {
            vec3 box=vec3(17.0,11.0,17.0);
            vec3 way=normalize(vec3(-1.3,-12.0,.6));
            vec3 eye=INV_VIEW_MATRIX[3].xyz;
            vec3 at=mod(INSTANCE_CUSTOM.xyz*box+way*(10.0+INSTANCE_CUSTOM.w*3.0)*clock-eye,box)-box*.5+eye;
            vec3 from=at-eye; float far=length(from);
            vec3 side=normalize(cross(way,from));
            vec3 v=at+way*VERTEX.y*.42+side*VERTEX.x*(.0065+.0014*far);
            // Under a crown or a roof no drop falls: it has stopped on top.
            float open=1.0;
            for(int i=0;i<24;i++)if(at.y<covers[i].y+.12*sin(at.x*5.0+at.z*7.0) && distance(at.xz,covers[i].xz)<covers[i].w)open=0.0;
            fade=open*smoothstep(.7,2.0,far)*(1.0-smoothstep(6.0,8.4,far))*step(fract(INSTANCE_CUSTOM.w*7.31),amount);
            VERTEX=(VIEW_MATRIX*vec4(v,1.0)).xyz;
            NORMAL=vec3(0.0,0.0,1.0);
        }
        void fragment() { ALBEDO=tint; ALPHA=fade*.62*(1.0-abs(UV.y-.5)*2.0); }
        """ } };
    internal static MeadowRainfall Build(Node3D world){var rain=new MeadowRainfall{Name="MeadowRainfall"};world.AddChild(rain);return rain;}
    public override void _Ready()
    {
        if(DisplayServer.GetName()=="headless"){SetProcess(false);return;}
        var streaks=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseCustomData=true,Mesh=new QuadMesh{Size=Vector2.One},InstanceCount=Streaks };
        for(int i=0;i<Streaks;i++){streaks.SetInstanceTransform(i,Transform3D.Identity);streaks.SetInstanceCustomData(i,new(GD.Randf(),GD.Randf(),GD.Randf(),GD.Randf()));}
        AddChild(fall=new(){ Multimesh=streaks,MaterialOverride=skin,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,CustomAabb=new(new(-2000,-200,-2000),new(4000,500,4000)),Visible=false });
        var ring=new GradientTexture2D { Width=48,Height=48,Fill=GradientTexture2D.FillEnum.Radial,FillFrom=new(.5f,.5f),FillTo=new(.5f,0),
            Gradient=new(){Offsets=new[]{0f,.52f,.76f,1f},Colors=new[]{new Color(1,1,1,.10f),new Color(1,1,1,.05f),new Color(1,1,1,.9f),new Color(1,1,1,0)}} };
        rings=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseColors=true,Mesh=new QuadMesh{Size=Vector2.One,Orientation=PlaneMesh.OrientationEnum.Y},InstanceCount=Rings,VisibleInstanceCount=0 };
        AddChild(new MultiMeshInstance3D { Multimesh=rings,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,CustomAabb=new(new(-2000,-200,-2000),new(4000,500,4000)),
            MaterialOverride=new StandardMaterial3D { VertexColorUseAsAlbedo=true,ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,Transparency=BaseMaterial3D.TransparencyEnum.Alpha,AlbedoTexture=ring } });
        for(int i=0;i<Rings;i++)ringAge[i]=GD.Randf()*.5f;
    }
    public override void _Process(double delta)
    {
        if(fall==null || GetViewport().GetCamera3D() is not {} camera)return;
        float rain=MeadowWeather.Rain,dt=(float)delta;fall.Visible=rain>.01f;rings!.VisibleInstanceCount=rain>.05f ? Rings : 0;if(!fall.Visible){sheltered=false;return;}
        if(!sheltered){sheltered=true;RainCover.Gather(GetParent<Node3D>());coverAt=0;}
        if((coverAt-=dt)<=0){coverAt=.25f;skin.SetShaderParameter("covers",RainCover.Near(camera.GlobalPosition));}
        float light=Mathf.Lerp(1,.34f,MeadowNight.Dark);
        skin.SetShaderParameter("amount",rain);skin.SetShaderParameter("clock",MeadowWeather.Clock);skin.SetShaderParameter("tint",new Vector3(.80f,.88f,.95f)*light);
        var eye=camera.GlobalPosition;var ahead=-camera.GlobalBasis.Z;
        for(int i=0;i<Rings;i++)
        {
            ringAge[i]+=dt;float life=ringSize[i]>.2f ? .75f : .32f;
            if(ringAge[i]>life)
            {
                float a=GD.Randf()*Mathf.Tau,r=Mathf.Sqrt(GD.Randf())*7.5f;var p=new Vector2(eye.X+ahead.X*5+Mathf.Sin(a)*r,eye.Z+ahead.Z*5+Mathf.Cos(a)*r);
                bool pool;float ground;if(MeadowWeather.Surface is {} surface)(ground,pool)=surface(new(p.X,eye.Y+3,p.Y));else{pool=WindfallMeadow.Water.Depth(p)>.02f;ground=pool ? WindfallMeadow.Water.LevelAt(p) : WindfallMeadow.Height(p.X,p.Y);}ringAge[i]=0;ringSize[i]=pool ? .30f+.16f*GD.Randf() : .07f+.06f*GD.Randf();
                ringAt[i]=new(p.X,RainCover.Over(new(p.X,ground+.02f,p.Y)) ? -500 : ground+.018f,p.Y);
            }
            float k=Mathf.Clamp(ringAge[i]/life,0,1),size=ringSize[i]*Mathf.Lerp(.25f,1,k);
            rings.SetInstanceTransform(i,new(Basis.Identity.Scaled(new(size,1,size)),ringAt[i]));rings.SetInstanceColor(i,new(light,light,light,rain*(1-k)*.55f));
        }
    }
}
