using System.Linq;
using Godot;

namespace Mori;

internal partial class GardenSky : Node3D
{
    private readonly Environment environment;
    private readonly ShaderMaterial sky=new() { Shader=new Shader { Code="""
        shader_type sky;
        uniform float day=1.0;
        uniform float dusk=0.0;
        uniform float seconds=0.0;
        uniform float rain=0.0;
        uniform float warm=0.0;
        uniform float flash=0.0;
        uniform float rainbow=0.0;
        uniform vec3 arch_dir=vec3(0.0,0.0,1.0);
        uniform vec3 sun_dir;
        uniform vec3 moon_dir;
        float hash(vec2 p) { return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453); }
        float noise(vec2 p) {
            vec2 i=floor(p), f=fract(p);
            f=f*f*(3.0-2.0*f);
            return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);
        }
        void sky() {
            float h=max(EYEDIR.y,0.0);
            vec3 horizon=mix(vec3(.075,.105,.20),vec3(.66,.85,.98),day);
            horizon=mix(horizon,vec3(.92,.48,.29),dusk*.44);
            COLOR=mix(horizon,mix(vec3(.021,.036,.095),vec3(.20,.52,.86),day),smoothstep(0.0,.82,h));
            COLOR=mix(COLOR,mix(vec3(1.0,.68,.44),vec3(.34,.44,.68),smoothstep(0.0,.55,h)),warm*.80);
            vec3 grey=mix(vec3(.050,.062,.095),mix(vec3(.62,.68,.72),vec3(.40,.46,.52),smoothstep(0.0,.6,h)),day);
            COLOR=mix(COLOR,grey,rain*.90);
            vec2 p=EYEDIR.xz/(h+.22)*4.3+vec2(seconds*.018,seconds*.006);
            vec2 drift=vec2(seconds*.004,-seconds*.003); p+=(vec2(noise(p*1.7+drift),noise(p*1.7+9.0-drift))-.5)*.55;
            float cloud=noise(p)*.50+noise(p*2.03+3.1)*.25+noise(p*4.1+drift)*.125+noise(p*8.3)*.0625+noise(p*16.7)*.035+noise(p*33.0)*.02;
            float cover=smoothstep(mix(.53,.30,rain),mix(.69,.74,rain),cloud)*smoothstep(.02,.19,h);
            vec2 to_sun=normalize(sun_dir.xz+.0001)*.32; float deep=noise(p+to_sun)*.55+noise((p+to_sun)*2.03+3.1)*.30,body=clamp(.5+(cloud-deep)*2.6-smoothstep(.62,.95,cloud)*.35,0.0,1.0);
            COLOR=mix(COLOR,mix(mix(vec3(.12,.16,.25),mix(mix(vec3(.66,.72,.82),vec3(.62,.50,.55),dusk),mix(vec3(1.0,.995,.98),vec3(1.0,.80,.62),max(dusk,warm*.8)),body),day),mix(vec3(.07,.085,.12),vec3(.50,.55,.60),day),rain),cover*.91);
            COLOR+=vec3(.55,.60,.72)*flash*(.35+.65*cloud);
            if(rainbow>.001) {
                // Forty-two degrees around the point opposite the sun, red outside; a faint second arch the other way round.
                float around=degrees(acos(clamp(dot(EYEDIR,arch_dir),-1.0,1.0)));
                float t=(around-39.6)/3.4,u=(54.0-around)/4.6;
                vec3 inner=vec3(smoothstep(.45,.80,t),smoothstep(.12,.42,t)*(1.0-smoothstep(.62,.95,t)),1.0-smoothstep(.18,.50,t))*smoothstep(-.12,.12,t)*(1.0-smoothstep(.90,1.15,t));
                vec3 outer=vec3(smoothstep(.45,.80,u),smoothstep(.12,.42,u)*(1.0-smoothstep(.62,.95,u)),1.0-smoothstep(.18,.50,u))*smoothstep(-.12,.12,u)*(1.0-smoothstep(.90,1.15,u));
                float seen=rainbow*smoothstep(-.02,.10,EYEDIR.y);
                float band=smoothstep(-.10,.16,t)*(1.0-smoothstep(.88,1.14,t)),faint=smoothstep(-.10,.16,u)*(1.0-smoothstep(.88,1.14,u));
                // Light in the haze, not paint: the colours are pale and the sky stays visible through them.
                inner=mix(vec3(dot(inner,vec3(.34))),inner,.62);outer=mix(vec3(dot(outer,vec3(.34))),outer,.5);
                COLOR=mix(COLOR,COLOR*.80+inner*.30+.07,band*seen*.66);COLOR=mix(COLOR,COLOR*.86+outer*.18+.04,faint*seen*.30);
            }
            vec2 stars=SKY_COORDS*vec2(490,245);
            float star=(1.0-smoothstep(.07,.19,length(fract(stars)-.5)))*step(.993,hash(floor(stars)));
            COLOR+=vec3(.85,.90,1.0)*star*(1.0-day)*(1.0-cover)*smoothstep(.05,.24,h);
            float sun_distance=distance(EYEDIR,sun_dir);
            float sun_disk=1.0-smoothstep(.023,.028,sun_distance);
            float sun_glow=(1.0-smoothstep(.022,.17,sun_distance))*.37;
            COLOR+=mix(vec3(1.0,.77,.43),vec3(1.0,.95,.77),day)*
                (sun_disk+sun_glow)*(1.0-cover*.78)*smoothstep(-.032,.012,sun_dir.y);
            float moon_distance=distance(EYEDIR,moon_dir);
            float moon_disk=1.0-smoothstep(.028,.032,moon_distance);
            float moon_mottling=.80+.20*noise(EYEDIR.xz*340.0+EYEDIR.y*198.0);
            COLOR+=vec3(.76,.86,1.0)*moon_disk*moon_mottling*
                (1.0-cover*.68)*(1.0-day*.62)*smoothstep(-.03,.014,moon_dir.y);
        }
        """ } };
    private DirectionalLight3D sun=null!;
    private DirectionalLight3D moon=null!;
    private bool natureAtmosphere;
    internal void SetNatureAtmosphere(bool active)
    {
        natureAtmosphere=active;
        sun.ShadowBlur=active ? 1.6f : 1;
        sun.LightAngularDistance=active ? .8f : 0;
        environment.FogEnabled=active;
        environment.FogDensity=.0022f;
        environment.FogLightColor=new("899d99");
        environment.FogSkyAffect=.10f;
    }
    private readonly Node3D[] gulls=new Node3D[3];
    private readonly Node3D[,] wings=new Node3D[3,2];
    private readonly MeshInstance3D[] gullShadows=new MeshInstance3D[3];
    private readonly ShaderMaterial softShadow=new() { Shader=new Shader { Code="""
        shader_type spatial;
        render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;
        void fragment() {
            vec2 p=(UV-.5)*2.0;
            float blur=1.0-smoothstep(.05,1.0,length(p));
            ALBEDO=vec3(.11,.14,.15);
            ALPHA=blur*blur*.21;
        }
        """ } };

    public GardenSky(Environment environment) => this.environment=environment;

    public override void _Ready()
    {
        environment.BackgroundMode=Environment.BGMode.Sky;
        environment.Sky=new Sky { SkyMaterial=sky, ProcessMode=Sky.ProcessModeEnum.Realtime };
        sun=new DirectionalLight3D { ShadowEnabled=true, DirectionalShadowMaxDistance=70 };
        AddChild(sun);
        moon=new DirectionalLight3D { LightColor=new Color("889bd7"),ShadowEnabled=false };
        AddChild(moon);
        for (int i=0;i<gulls.Length;i++)
        {
            var gull=new Node3D { Visible=false };
            gulls[i]=gull;
            AddChild(gull);
            var shadow=new MeshInstance3D { Mesh=new QuadMesh { Size=new(3.9f,2.55f) },
                MaterialOverride=softShadow, CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,Visible=false };
            AddChild(shadow);
            gullShadows[i]=shadow;
            GardenArt.Ball(gull,Vector3.Zero,new(.26f,.23f,.82f),new("e8edf1"));
            for (int side=0;side<2;side++)
            {
                int sign=side==0 ? -1 : 1;
                var wing=new Node3D();
                wings[i,side]=wing;
                gull.AddChild(wing);
                GardenArt.Ball(wing,new(sign*.40f,0,0),new(.90f,.065f,.35f),new("e8edf1"));
                GardenArt.Ball(wing,new(sign*.83f,0,-.09f),new(.48f,.05f,.19f),new("485268"));
            }
            foreach (var mesh in gull.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>())
                mesh.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
        }
        Advance(0,true);
    }

    // The arrival places stand in one fixed hour; their stones carry baked light, so here the sun is stronger and the
    // ambient light is only for those who walk there.
    private ArrivalSite? arrival;private Color arrivalLight=new(.5f,.6f,.7f);private float arrivalExposure=.5f;
    internal void SetArrival(ArrivalSite? site)
    {
        if(arrival==site)return;arrival=site;bool on=site!=null;
        environment.TonemapMode=on ? Environment.ToneMapper.Filmic : Environment.ToneMapper.Linear;environment.TonemapWhite=on ? 3.2f : 1;environment.TonemapExposure=1;environment.BackgroundEnergyMultiplier=on ? 1.5f : 1;
        sun.DirectionalShadowMaxDistance=on ? 78 : 70;sun.DirectionalShadowPancakeSize=on ? 70 : 20;sun.DirectionalShadowBlendSplits=on;sun.ShadowBias=on ? .06f : .1f;sun.ShadowNormalBias=on ? 1.4f : 2;
    }
    // Mori Garden has the same lens as the arrival places, but the hours pass over it.
    private bool living;
    internal void SetLiving(bool on)
    {
        if(living==on)return;living=on;if(!on){sky.SetShaderParameter("warm",0f);moon.LightSpecular=.5f;moon.LightColor=new("889bd7");}if(arrival!=null)return;
        environment.TonemapMode=on ? Environment.ToneMapper.Filmic : Environment.ToneMapper.Linear;environment.TonemapWhite=on ? 3.2f : 1;environment.TonemapExposure=1;environment.BackgroundEnergyMultiplier=on ? 1.5f : 1;
        sun.DirectionalShadowMaxDistance=on ? 84 : 70;sun.DirectionalShadowPancakeSize=on ? 70 : 20;sun.DirectionalShadowBlendSplits=on;sun.ShadowBias=on ? .06f : .1f;sun.ShadowNormalBias=on ? 1.4f : 2;
    }
    private void Living(GardenDaySnapshot day,Vector3 towardSun)
    {
        float light=day.DaylightIntensity,dusk=day.Twilight,cloud=MeadowWeather.Cloud,mist=MeadowWeather.Mist,low=Mathf.SmoothStep(.02f,.42f,day.Altitude);
        Vector3 Mix(Vector3 a,Vector3 b,float t)=>a.Lerp(b,Mathf.Clamp(t,0,1));
        var clear=Mix(new(.64f,.58f,.68f),new(.74f,.84f,.99f),low);var soft=Mix(new(.150f,.200f,.37f),Mix(clear,new(.50f,.55f,.60f),cloud),light)+Vector3.One*MeadowWeather.Flash*.9f;
        var haze=Mix(new(.045f,.070f,.15f),Mix(Mix(new(.76f,.62f,.58f),new(.53f,.68f,.85f),low),new(.52f,.57f,.60f),Mathf.Max(cloud,mist)),light);
        if(living)
        {
            sun.LightEnergy=1.50f*light*Mathf.SmoothStep(-.025f,.10f,day.Altitude)*(1-.80f*cloud)*(1-.6f*mist);sun.LightColor=new Color("ffb07c").Lerp(new("fff0da"),low);sun.ShadowBlur=1.8f+1.2f*(1-low);sun.LightSpecular=.5f;
            // By day the second lamp is the light of the open sky from the side away from the sun: it gives shape to what stands in shadow.
            float night=1-light;sky.SetShaderParameter("warm",(1-low)*light*(1-cloud));moon.LightEnergy=.80f*night+.22f*light*(1-.4f*cloud);moon.LightSpecular=.5f*night;
            moon.LightColor=new Color("889bd7").Lerp(new("b9d2ff"),light);if(light>.5f)moon.LookAt(-new Vector3(-towardSun.X,.75f,-towardSun.Z).Normalized());
environment.AmbientLightColor=new(soft.X,soft.Y,soft.Z);environment.AmbientLightEnergy=1;environment.TonemapExposure=Mathf.Lerp(1.3f,Mathf.Lerp(.80f,.68f,low),light);environment.FogEnabled=false;
        }
        else {var a=environment.AmbientLightColor;soft=new Vector3(a.R,a.G,a.B)*environment.AmbientLightEnergy;}
        RenderingServer.GlobalShaderParameterSet("garden_soft",soft);RenderingServer.GlobalShaderParameterSet("garden_haze",haze);RenderingServer.GlobalShaderParameterSet("garden_haze_sun",Mix(haze,Mix(new(1.15f,.62f,.36f),new(1f,.90f,.74f),low)*light,light*(1-cloud)));
        RenderingServer.GlobalShaderParameterSet("garden_air",living ? .0017f+.0045f*cloud+.022f*mist : 0f);RenderingServer.GlobalShaderParameterSet("garden_sun_way",towardSun);
    }
    internal void SetArrivalLight(Color light,float exposure){arrivalLight=light;arrivalExposure=exposure;if(arrival!=null)Lit();}
    private void Lit()
    {
        environment.FogEnabled=false;environment.AmbientLightColor=arrivalLight;environment.AmbientLightEnergy=1;environment.TonemapExposure=arrivalExposure;
        sun.LightEnergy=2.35f*arrival!.SunStrength;sun.LightColor=new("ffeccd");sun.ShadowOpacity=1;sun.ShadowBlur=1.1f;sun.LightSpecular=.5f;moon.LightEnergy=0;
    }
    public void Advance(double seconds,bool garden)
    {
        if(arrival!=null){seconds=arrival.Seconds;garden=false;}
        var day=GardenDayCycle.Evaluate(seconds);
        float angle=day.Angle,altitude=day.Altitude;
        var sunDirection=new Vector3(Mathf.Cos(angle),altitude*.76f,living ? .52f : -.25f).Normalized();
        var moonDirection=new Vector3(-sunDirection.X,-sunDirection.Y,.15f).Normalized();
        SunDirection=sunDirection;float light=day.DaylightIntensity;MeadowNight.Set(day.NightIntensity);
        float dusk=day.Twilight;
        sky.SetShaderParameter("day",light);
        sky.SetShaderParameter("dusk",dusk);
        sky.SetShaderParameter("seconds",(float)seconds);
        float cloud=MeadowWeather.Cloud,flash=MeadowWeather.Flash;
        sky.SetShaderParameter("rain",cloud);sky.SetShaderParameter("flash",flash);sky.SetShaderParameter("rainbow",MeadowWeather.Rainbow);
        sky.SetShaderParameter("arch_dir",RainbowDirection(sunDirection));
        sky.SetShaderParameter("sun_dir",sunDirection);
        sky.SetShaderParameter("moon_dir",moonDirection);
        // Near the horizon the light still comes a little from above: a sun lying on the lawn would draw every shadow
        // across the whole garden in hard moving stripes. They grow out of the dawn softly and go into the dusk so.
        float high=Mathf.SmoothStep(.02f,.34f,altitude);
        sun.LookAt(-(sunDirection with{Y=Mathf.Lerp(.40f,Mathf.Max(.40f,sunDirection.Y),high)}).Normalized());
        if(!natureAtmosphere)sun.ShadowBlur=Mathf.Lerp(2.6f,1,high);
        moon.LookAt(-moonDirection);
        sun.LightEnergy=.46f*light*Mathf.SmoothStep(-.025f,.065f,altitude);
        sun.LightEnergy*=1-.72f*cloud;sun.ShadowOpacity=(1-.78f*cloud)*Mathf.Lerp(.25f,1,Mathf.SmoothStep(0,.30f,altitude));sun.LightSpecular=.18f;
        moon.LightEnergy=(natureAtmosphere ? .30f : .19f)*(1-light);
        if(natureAtmosphere){environment.FogLightColor=new Color("22304e").Lerp(new Color("899d99").Lerp(new Color("8b979c"),cloud),light);environment.FogDensity=.0022f+.0075f*cloud;environment.FogSkyAffect=.10f+.25f*cloud;}
        else
        {
            // The gardens have clear air, except in rain and fog.
            float mist=MeadowWeather.Mist,thick=.004f*cloud+.034f*mist;environment.FogEnabled=thick>.0004f;
            if(environment.FogEnabled){environment.FogLightColor=new Color("22304e").Lerp(new Color("9fb0b6").Lerp(new Color("cfd8da"),mist),light);environment.FogDensity=thick;environment.FogSkyAffect=Mathf.Clamp(.15f*cloud+.75f*mist,0,1);}
        }
        sun.LightColor=new Color("fff3dd").Lerp(new Color("ffad7a"),dusk*.55f);
        environment.AmbientLightColor=new Color("9dabdd").Lerp(new Color("eaf3ff"),light);
        environment.AmbientLightEnergy=Mathf.Lerp(.27f,.43f,light)+(natureAtmosphere ? Mathf.Lerp(.10f,.035f,light) : 0)+.05f*cloud*light+.9f*flash;
        if(arrival!=null)Lit();else Living(day,sunDirection);
        float flight=Mathf.PosMod((float)seconds+51,83);
        for (int i=0;i<gulls.Length;i++)
        {
            var gull=gulls[i];
            gull.Visible=garden && light>.6f && flight<15;
            if (!gull.Visible) { gullShadows[i].Hide(); continue; }
            gull.Position=new(-34+flight*4.4f-i*2.7f,24+i*1.4f+Mathf.Sin(flight*.6f+i)*.4f,-9+i*3.8f);
            gull.RotationDegrees=new(0,90,6*Mathf.Sin(flight*.6f));
            MoveGullShadow(gullShadows[i],gull.GlobalPosition,sunDirection);
            float flap=Mathf.Sin(flight*9+i)*.45f;
            wings[i,0].Rotation=new(0,0,flap);
            wings[i,1].Rotation=new(0,0,-flap);
        }
    }
    internal static Vector3 SunDirection { get; private set; }=Vector3.Up;
    // Low over the horizon, away from the sun.
    internal static Vector3 RainbowDirection(Vector3 sun)=>new Vector3(-sun.X,-.03f,Mathf.Max(.22f,-sun.Z)).Normalized();
    private void MoveGullShadow(MeshInstance3D shadow,Vector3 from,Vector3 towardSun)
    {
        var ray=PhysicsRayQueryParameters3D.Create(from,from-towardSun*80,1);
        var surface=GetWorld3D().DirectSpaceState.IntersectRay(ray);
        shadow.Visible=surface.Count>0;
        if (!shadow.Visible) return;
        var normal=(Vector3)surface["normal"];
        var at=(Vector3)surface["position"];
        shadow.GlobalPosition=at+normal*.027f;
        shadow.Quaternion=new Quaternion(Vector3.Back,normal);
        shadow.Scale=Vector3.One*Mathf.Clamp(from.DistanceTo(at)/23,.85f,1.55f);
    }

}
