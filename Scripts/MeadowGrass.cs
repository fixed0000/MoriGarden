using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The grass of the meadow around the camera: thousands of tufts that stand where the ground is green, wear the colour of
// that ground, bend in the wind and part before everybody who walks through them.
internal partial class MeadowGrass : Node3D
{
    internal const int Tufts=48000,Walkers=8;
    internal const float Box=42;
    private static readonly Rect2I Ground=new(-110,-90,220,180);
    private const int Fine=4; // clear places: texels per metre
    private MultiMesh? tufts;
    private MultiMeshInstance3D? field;
    private readonly Vector4[] walkers=new Vector4[Walkers];
    private static float amount=1;
    // The setting of the render distance also decides how thick the grass stands.
    internal static void Thickness(RenderDistance distance)=>amount=distance switch{RenderDistance.Low=>.30f,RenderDistance.Medium=>.60f,_=>1};
    internal bool Shown { get => field?.Visible==true; set { if(field!=null)field.Visible=value; } }
    internal int Standing=>tufts?.VisibleInstanceCount ?? 0;
    internal static MeadowGrass Build(Node3D world,ShaderMaterial ground)
    {var grass=new MeadowGrass { Name="MeadowGrass" };grass.masks=ground.GetShaderParameter("masks").As<Texture2D>();world.AddChild(grass);return grass;}
    private Texture2D masks=null!;

    // 1 = nothing grows here: fires, finds, bushes, trunks and rocks keep their place free.
    internal static byte[] Bare()
    {
        int width=Ground.Size.X*Fine,depth=Ground.Size.Y*Fine;var data=new byte[width*depth];
        void Spot(Vector2 at,float inner,float outer)
        {
            int x0=Math.Max(0,(int)((at.X-outer-Ground.Position.X)*Fine)),x1=Math.Min(width-1,(int)((at.X+outer-Ground.Position.X)*Fine)+1),z0=Math.Max(0,(int)((at.Y-outer-Ground.Position.Y)*Fine)),z1=Math.Min(depth-1,(int)((at.Y+outer-Ground.Position.Y)*Fine)+1);
            for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
            {float d=new Vector2(Ground.Position.X+(x+.5f)/Fine,Ground.Position.Y+(z+.5f)/Fine).DistanceTo(at);byte value=(byte)(255*(1-Mathf.SmoothStep(inner,outer,d)));int i=z*width+x;if(value>data[i])data[i]=value;}
        }
        foreach(var (at,radius) in WindfallMeadow.Covers)Spot(at,Mathf.Max(radius*.8f,.26f),radius+.42f);
        foreach(var camp in Campfire.Places)Spot(camp.At,1.15f,2.1f);
        foreach(var camp in CampSites.In(WorldCatalog.Meadow))if(camp.OwnFire)Spot(new(camp.X,camp.Z),1.15f,2.1f);
        foreach(var bush in BerryBush.Places)Spot(bush.At,.5f,1.2f);
        foreach(var find in MeadowDiscoveries.All.Where(f=>f.Id.StartsWith("meadow/",StringComparison.Ordinal)))Spot(MeadowDiscoveries.Spot(find),.7f,1.7f);
        for(float x=77;x<86;x+=1.5f)for(float z=48;z<59;z+=1.5f)Spot(new(x,z),1.2f,1.9f);
        return data;
    }
    private static Mesh Tuft()
    {
        var rng=new RandomNumberGenerator { Seed=77 };var mesh=new SurfaceTool();mesh.Begin(Mesh.PrimitiveType.Triangles);
        for(int i=0;i<6;i++)
        {
            float yaw=i*Mathf.Tau/6+rng.RandfRange(-.4f,.4f),tall=rng.RandfRange(.62f,1);var at=Vector2.Right.Rotated(rng.Randf()*Mathf.Tau)*Mathf.Sqrt(rng.Randf())*.17f;
            var side=new Vector2(Mathf.Cos(yaw),Mathf.Sin(yaw));var lean=new Vector2(-side.Y,side.X)*rng.RandfRange(.10f,.34f);
            // UV: across the blade, height; UV2: the root.
            void Point(float across,float up){var p=at+lean*up*up;mesh.SetUV(new(across,up));mesh.SetUV2(side);mesh.SetNormal(Vector3.Up);mesh.AddVertex(new(p.X,up*tall,p.Y));}
            foreach(var (across,up) in new[]{(-1f,0f),(-.72f,.52f),(1f,0f), (1f,0f),(-.72f,.52f),(.72f,.52f), (-.72f,.52f),(0f,1f),(.72f,.52f)})Point(across,up);
        }
        mesh.Index();return mesh.Commit();
    }
    private readonly ShaderMaterial skin=new(){ Shader=new Shader { Code="""
        shader_type spatial;
        render_mode cull_disabled;
        global uniform vec4 wind_flow;
        global uniform vec4 wind_gust;
        uniform sampler2D heights : filter_nearest, repeat_disable;
        uniform sampler2D masks : filter_linear, repeat_disable;
        uniform sampler2D bare : filter_linear, repeat_disable;
        uniform vec2 origin;
        uniform vec2 extent;
        uniform float box=42.0;
        uniform float wet=0.0;
        uniform vec4 walkers[8];
        varying vec3 tint;
        varying float up;
        varying vec3 lift;
        float hash(vec2 p) { return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453); }
        float noise(vec2 p) {
            vec2 i=floor(p),f=fract(p); f=f*f*(3.0-2.0*f);
            return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);
        }
        void vertex() {
            // The field moves with the camera, each tuft keeps its own place in the world.
            vec3 eye=INV_VIEW_MATRIX[3].xyz; vec2 ahead2=-INV_VIEW_MATRIX[2].xz;
            vec2 middle=eye.xz+ahead2/max(length(ahead2),.25)*box*.36;
            vec2 root=mod(INSTANCE_CUSTOM.xy*box-middle,box)-box*.5+middle;
            vec2 place=(root-origin)/extent;
            vec4 mask=textureLod(masks,place,0.0);
            float grown=(1.0-smoothstep(.10,.55,mask.r))*(1.0-smoothstep(.02,.16,mask.a))*(1.0-.55*mask.g)*(1.0-.6*mask.b)*(1.0-textureLod(bare,place,0.0).r);
            grown*=step(0.0,place.x)*step(place.x,1.0)*step(0.0,place.y)*step(place.y,1.0);
            // The same two triangles as the ground under it.
            vec2 cell=root-origin; ivec2 c=ivec2(floor(cell)); vec2 f=fract(cell);
            float a=texelFetch(heights,c,0).r,b=texelFetch(heights,c+ivec2(1,0),0).r,d=texelFetch(heights,c+ivec2(0,1),0).r,e=texelFetch(heights,c+ivec2(1,1),0).r;
            bool near=f.x+f.y<1.0;
            float ground=near ? a+f.x*(b-a)+f.y*(d-a) : e+(1.0-f.x)*(d-e)+(1.0-f.y)*(b-e);
            vec2 slope=near ? vec2(b-a,d-a) : vec2(e-d,e-b);
            float seed=INSTANCE_CUSTOM.z,far=distance(vec3(root.x,ground,root.y),eye);
            vec2 border=abs(root-middle)/box;
            float size=smoothstep(seed*.8,seed*.8+.2,grown)*(1.0-smoothstep(.40,.5,max(border.x,border.y)))*smoothstep(.5,1.4,far);
            float height=(.11+.11*INSTANCE_CUSTOM.w+.12*smoothstep(.45,.8,noise(root*.31)))*size;
            float turn=seed*6.2832; mat2 spin=mat2(vec2(cos(turn),sin(turn)),vec2(-sin(turn),cos(turn)));
            up=UV.y;
            vec2 wide=spin*UV2*UV.x*(1.0-up)*(.0105+.0009*far)*min(1.0,size*3.0);
            vec2 at=root+spin*VERTEX.xz*vec2(1.0)*mix(1.0,height/.2,up*.6)+wide*(up<.9 ? 1.0 : 0.0);
            float bendable=up*up*height;
            // Wind: MeadowWind.GustAt.
            float along=dot(root,wind_flow.xy),before=along-wind_gust.x,across=dot(root,vec2(-wind_flow.y,wind_flow.x));
            float gust=wind_gust.y*(1.0-smoothstep(0.0,4.0,before))*smoothstep(-24.0,-7.0,before),blow=wind_flow.z+gust;
            float roll=.5+.5*sin(wind_flow.w-along*.55+sin(across*.35)*1.2);
            at+=wind_flow.xy*bendable*blow*(.35+1.15*roll)+vec2(cos(turn),sin(turn))*bendable*(.10+.25*blow)*sin(wind_flow.w*2.3+seed*40.0);
            float down=.35*blow*roll*up;
            // Whoever walks here pushes the blades aside.
            for(int i=0;i<8;i++) {
                vec2 off=root-walkers[i].xz; float room=walkers[i].w,gap=length(off);
                if(gap<room && abs(ground-walkers[i].y)<.7) {
                    float press=1.0-smoothstep(room*.35,room,gap); at+=off/max(gap,.02)*press*up*(.10+height*.7); down=max(down,press*.78*up);
                }
            }
            VERTEX=vec3(at.x,ground+VERTEX.y*height*(1.0-down)-.012,at.y);
            NORMAL=normalize(vec3(-slope.x,1.0,-slope.y)); lift=(VIEW_MATRIX*vec4(NORMAL,0.0)).xyz;
            float broad=noise(root*.23);
            tint=mix(vec3(.23,.31,.16),vec3(.38,.44,.24),broad); tint=mix(tint,vec3(.22,.24,.14),mask.g*.7);
            tint*=(1.0-.26*wet)*(.90+.22*fract(seed*7.7));
            tint+=vec3(.05,.045,.0)*step(.86,fract(seed*13.3));
            tint*=1.0+.24*gust*roll;
        }
        void fragment() {
            ALBEDO=tint*mix(.80,1.24,up);
            ROUGHNESS=.95; SPECULAR=.15;
            NORMAL=normalize(lift); // lit like the ground it stands on, from both sides
        }
        """ } };
    public override void _Ready()
    {
        if(DisplayServer.GetName()=="headless"){SetProcess(false);return;}
        int w=Ground.Size.X+1,h=Ground.Size.Y+1;var heights=new float[w*h];
        for(int z=0;z<h;z++)for(int x=0;x<w;x++)heights[z*w+x]=WindfallMeadow.Height(Ground.Position.X+x,Ground.Position.Y+z);
        var bytes=new byte[heights.Length*4];Buffer.BlockCopy(heights,0,bytes,0,bytes.Length);
        skin.SetShaderParameter("heights",ImageTexture.CreateFromImage(Image.CreateFromData(w,h,false,Image.Format.Rf,bytes)));
        skin.SetShaderParameter("bare",ImageTexture.CreateFromImage(Image.CreateFromData(Ground.Size.X*Fine,Ground.Size.Y*Fine,false,Image.Format.R8,Bare())));
        skin.SetShaderParameter("masks",masks);skin.SetShaderParameter("origin",(Vector2)Ground.Position);skin.SetShaderParameter("extent",(Vector2)Ground.Size);skin.SetShaderParameter("box",Box);
        tufts=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseCustomData=true,Mesh=Tuft(),InstanceCount=Tufts };
        var rng=new RandomNumberGenerator { Seed=4417 };
        for(int i=0;i<Tufts;i++){tufts.SetInstanceTransform(i,Transform3D.Identity);tufts.SetInstanceCustomData(i,new(rng.Randf(),rng.Randf(),rng.Randf(),rng.Randf()));}
        AddChild(field=new(){ Name="Blades",Multimesh=tufts,MaterialOverride=skin,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,CustomAabb=new(new(-2000,-200,-2000),new(4000,500,4000)) });
    }
    private readonly List<Node3D> near=new();
    public override void _Process(double delta)
    {
        if(tufts==null || GetViewport().GetCamera3D() is not {} camera)return;
        tufts.VisibleInstanceCount=(int)(Tufts*amount);skin.SetShaderParameter("wet",MeadowWeather.Wet);
        // The nearest who walk here: the player, the Pets and the animals of the meadow.
        var eye=camera.GlobalPosition;near.Clear();
        foreach(string group in Parting)foreach(var node in GetTree().GetNodesInGroup(group))if(node is Node3D {Visible:true} body && body.GlobalPosition.DistanceSquaredTo(eye)<900)near.Add(body);
        near.Sort((a,b)=>a.GlobalPosition.DistanceSquaredTo(eye).CompareTo(b.GlobalPosition.DistanceSquaredTo(eye)));
        for(int i=0;i<Walkers;i++)
        {
            if(i<near.Count){var p=near[i].GlobalPosition;walkers[i]=new(p.X,p.Y,p.Z,near[i].IsInGroup("garden_player") ? .62f : .46f);}else walkers[i]=new(0,-1000,0,.01f);
        }
        skin.SetShaderParameter("walkers",walkers);
    }
    private static readonly string[] Parting={"garden_player","GardenTamagochi"};
}
