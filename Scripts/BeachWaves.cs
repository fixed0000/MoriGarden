using System;
using Godot;

namespace Mori;

// Small waves that run up the sand of Coastal Cove and slide back. Front() says where the edge of the water is now, for
// the Pets that play with it and for the prints it washes away; the thin sheet drawn over the sand follows the same rule.
internal partial class BeachWaves : Node3D
{
    internal const float Period=8.5f,Low=-.9f,Farthest=1.45f;
    private const float RiseEnd=.26f,HoldEnd=.36f,FallEnd=.82f;
    private ShaderMaterial? skin;
    // Runs with the game and is not saved.
    internal static float Clock { get; private set; }
    private static float Phase(float z,float clock)=>clock/Period+z*.018f+.07f*Mathf.Sin(z*.35f);
    private static float Reach(float wave,float z)=>1.05f+.40f*Mathf.Sin(wave*2.4f+z*.2f);
    // How far inland of the still waterline the edge of the wave stands; Low while it is out at sea.
    internal static float Front(float z,float? at=null)
    {
        float phase=Phase(z,at ?? Clock),wave=Mathf.Floor(phase),u=phase-wave,far=Reach(wave,z);
        if(u<RiseEnd){float left=1-u/RiseEnd;return Mathf.Lerp(Low,far,1-left*left);}
        return u<HoldEnd ? far : Mathf.Lerp(far,Low,Mathf.SmoothStep(HoldEnd,FallEnd,u));
    }
    internal static bool Rising(float z)=>Mathf.PosMod(Phase(z,Clock),1)<RiseEnd;
    // Whether the water stands over this place now.
    internal static bool Covers(Vector3 at)=>at.X-CoastalCove.Shore(at.Z)<Front(at.Z);
    // At night the foam shines; 0 by day, 1 in the dark.
    internal static float Glow=>Mathf.SmoothStep(.35f,.9f,MeadowNight.Dark);
    internal static void Advance(float dt)=>Clock=(Clock+dt)%(Period*4096);

    internal static void Build(Node3D root)=>root.AddChild(new BeachWaves{Name="BeachWaves"});
    public override void _Ready()
    {
        if(DisplayServer.GetName()=="headless")return;
        const float from=-1.5f,to=1.8f,wide=21.5f;const int across=15,along=86;
        var mesh=new SurfaceTool();mesh.Begin(Mesh.PrimitiveType.Triangles);
        void Corner(int i,int k)
        {
            float d=Mathf.Lerp(from,to,i/(float)across),z=Mathf.Lerp(-wide,wide,k/(float)along),x=CoastalCove.Shore(z)+d;
            mesh.SetUV(new(d,z));mesh.SetNormal(Vector3.Up);mesh.AddVertex(new(x,Mathf.Max(CoastalCove.Height(x,z),CoastalCove.SeaLevel)+.012f,z));
        }
        for(int k=0;k<along;k++)for(int i=0;i<across;i++){Corner(i,k);Corner(i+1,k);Corner(i+1,k+1);Corner(i,k);Corner(i+1,k+1);Corner(i,k+1);}
        skin=new(){Shader=new(){Code="""
            shader_type spatial;
            render_mode cull_disabled,shadows_disabled;
            uniform float clock=0.0;
            uniform float night=0.0;
            uniform sampler2D foam_tex : filter_linear_mipmap,repeat_enable;
            varying vec3 world;
            float reach(float wave,float z){return 1.05+.40*sin(wave*2.4+z*.2);}
            void vertex(){world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;}
            void fragment(){
                float d=UV.x,z=UV.y;
                float phase=clock/8.5+z*.018+.07*sin(z*.35),wave=floor(phase),u=phase-wave,far=reach(wave,z);
                float left=1.0-u/.26;
                float front=u<.26 ? mix(-.9,far,1.0-left*left) : u<.36 ? far : mix(far,-.9,smoothstep(.36,.82,u));
                // The edge is not a straight line.
                float ragged=.05*sin(z*3.1+wave)+.035*sin(z*7.3-wave*2.0);
                float behind=front+ragged*smoothstep(-.6,.2,front)-d;
                float lace=texture(foam_tex,world.xz*.55+vec2(front*.10,wave*.37)).a,fine=texture(foam_tex,world.xz*1.3-vec2(front*.16,wave*.21)).a;
                float water=smoothstep(0.0,.05,behind);
                float falling=smoothstep(.36,.60,u);
                float edge=water*(1.0-smoothstep(.04,.24,behind))*(1.0-.55*falling);
                float trail=water*smoothstep(.35,.8,lace)*(1.0-smoothstep(.25,1.5,behind))*.75;
                float foam=clamp(edge*(.62+.5*fine)+trail,0.0,1.0);
                // Sand the wave has left stays dark for a while.
                float since=u>.36 ? u-.36 : u+.64;
                float mark=u>.36 ? far : max(far*step(.26,u),reach(wave-1.0,z));
                float wet=(1.0-smoothstep(mark-.12,mark+.02,d))*(1.0-smoothstep(.25,.95,since))*smoothstep(-.1,.2,d);
                float film=water*mix(.20,.42,smoothstep(.0,1.1,behind));
                ALBEDO=mix(mix(vec3(.24,.21,.14),vec3(.36,.60,.60),water),vec3(.93,.96,.94),foam);
                ALPHA=max(max(film,foam*.88),wet*.24*(1.0-water))*smoothstep(-1.45,-.75,d)*(1.0-smoothstep(18.5,21.3,abs(z)));
                ROUGHNESS=mix(.75,mix(.16,.8,foam),max(water,wet*.6));
                SPECULAR=.35;
                // Tiny things that live in the sea light up where the water is stirred.
                float sparks=smoothstep(.55,.95,fine)*water*(1.0-smoothstep(.3,1.6,behind));
                EMISSION=vec3(.10,.72,.86)*(foam*.85+sparks*.5)*night;
            }
            """}};
        skin.SetShaderParameter("foam_tex",GardenTextureLibrary.Get("foam"));skin.SetShaderParameter("clock",Clock);mesh.SetMaterial(skin);
        AddChild(new MeshInstance3D{Name="WaveSheet",Mesh=mesh.Commit(),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
    }
    public override void _Process(double delta){Advance((float)delta);skin?.SetShaderParameter("clock",Clock);skin?.SetShaderParameter("night",Glow);}
}

// Prints of shoes and paws in the sand. They fade by themselves, and a wave that reaches them takes them at once.
internal partial class SandPrints : MultiMeshInstance3D
{
    private const int Most=320;
    private const float Lasts=46;
    private readonly (Vector3 At,float Yaw,float Wide,float Long,float Age,float Washed)[] prints=new (Vector3,float,float,float,float,float)[Most];
    private int next,used;
    private float tick;
    private static SandPrints? current;
    internal static int Live { get; private set; }
    internal static int Washed { get; private set; }
    internal static void Build(Node3D root)=>root.AddChild(new SandPrints{Name="SandPrints"});
    public override void _EnterTree(){current=this;Live=Washed=0;}
    public override void _ExitTree(){if(current==this)current=null;}
    public override void _Ready()
    {
        CastShadow=ShadowCastingSetting.Off;CustomAabb=new(new(-30,-1,-25),new(62,8,50));
        var quad=new QuadMesh{Size=Vector2.One,Orientation=PlaneMesh.OrientationEnum.Y};
        quad.Material=new ShaderMaterial{RenderPriority=1,Shader=new(){Code="""
            shader_type spatial;
            render_mode unshaded,blend_mul,cull_disabled,shadows_disabled,depth_draw_never;
            varying float left;
            varying flat float shoe;
            void vertex(){left=INSTANCE_CUSTOM.x;shoe=INSTANCE_CUSTOM.y;}
            void fragment(){
                vec2 p=(UV-.5)*2.0;
                float r=length(p*vec2(1.0+.22*p.y,1.0));
                float hollow=1.0-smoothstep(.50,.80,r);
                float rim=smoothstep(.66,.82,r)*(1.0-smoothstep(.84,1.0,r));
                if(shoe>.5){
                    // A sole: the broad front, the heel, a narrower waist between them, and the grooves across.
                    float front=length((p-vec2(0,.30))/vec2(.94,.66)),heel=length((p-vec2(0,-.58))/vec2(.74,.38)),waist=length((p-vec2(0,-.22))/vec2(.60,.42));
                    float sole=min(front,min(heel,waist));
                    hollow=1.0-smoothstep(.86,.97,sole);
                    rim=smoothstep(.90,.98,sole)*(1.0-smoothstep(1.0,1.12,sole));
                    hollow*=1.0-.34*smoothstep(.35,.75,sin(p.y*17.0))*(1.0-smoothstep(.62,.80,sole));
                }
                ALBEDO=mix(vec3(1.0),vec3(.66,.60,.52),hollow*left)+vec3(.10,.09,.07)*rim*left;
            }
            """}};
        Multimesh=new(){TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseCustomData=true,InstanceCount=Most,VisibleInstanceCount=0,Mesh=quad};
    }
    // False where nothing would be seen of it.
    internal static bool Press(Vector3 at,float yaw,float wide,float length)
    {
        if(current is not {} here || !IsInstanceValid(here))return false;
        float d=at.X-CoastalCove.Shore(at.Z);if(d<.05f || at.X>27 || BeachWaves.Covers(at))return false;
        here.prints[here.next]=(new(at.X,CoastalCove.Height(at.X,at.Z)+.009f,at.Z),yaw,wide,length,0,-1);here.next=(here.next+1)%Most;here.used=Math.Min(Most,here.used+1);return true;
    }
    public override void _Process(double delta)
    {
        if((tick+=(float)delta)<.1f)return;float dt=tick;tick=0;int live=0;
        for(int i=0;i<used;i++)
        {
            ref var p=ref prints[i];if(p.Age>=Lasts)continue;
            p.Age+=dt;if(p.Washed<0 && BeachWaves.Covers(p.At)){p.Washed=0;Washed++;}
            if(p.Washed>=0 && (p.Washed+=dt)>.5f)p.Age=Lasts;
            float strength=p.Age>=Lasts ? 0 : (1-Mathf.SmoothStep(Lasts*.55f,Lasts,p.Age))*(p.Washed<0 ? 1 : 1-p.Washed/.5f);if(strength<=0)continue;
            var up=new Vector3(CoastalCove.Height(p.At.X-.1f,p.At.Z)-CoastalCove.Height(p.At.X+.1f,p.At.Z),.2f,CoastalCove.Height(p.At.X,p.At.Z-.1f)-CoastalCove.Height(p.At.X,p.At.Z+.1f)).Normalized();
            Multimesh.SetInstanceTransform(live,new(new Basis(new Quaternion(Vector3.Up,up))*Basis.FromEuler(new(0,p.Yaw,0))*Basis.FromScale(new(p.Wide,1,p.Long)),p.At));
            Multimesh.SetInstanceCustomData(live++,new(strength,p.Long>.4f ? 1 : 0,0));
        }
        Multimesh.VisibleInstanceCount=live;Live=live;
    }
    // The round prints of somebody small on its way: one foot after the other, as far apart as it steps.
    internal sealed class Trail
    {
        private Vector3 last;private bool left,begun;
        internal void Follow(Vector3 at,float yaw,float size,bool onSand)
        {
            if(!begun || at.DistanceSquaredTo(last)>4){begun=true;last=at;return;}
            var way=at-last;way.Y=0;if(way.LengthSquared()<.0196f)return;last=at;if(!onSand)return;
            float turn=Mathf.Atan2(way.X,way.Z);left=!left;var side=new Vector3(Mathf.Cos(turn),0,-Mathf.Sin(turn))*(left ? .052f : -.052f)*size;
            Press(at+side,turn,.066f*size,.088f*size);
        }
    }
}
