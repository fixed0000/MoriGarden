using Godot;

namespace Mori;

internal static class WaterfallArt
{
    private static Shader? sheetShader, inletShader;

    // The falling sheet: streaks scroll down and stretch as the water speeds up, a white lip at the top,
    // churned water at the foot. One transparent surface; the rock behind stays visible through it.
    internal static ShaderMaterial SheetMaterial()
    {
        sheetShader ??= new Shader { Code="""
            shader_type spatial;
            render_mode cull_disabled, shadows_disabled;
            uniform sampler2D streaks : source_color, filter_linear_mipmap, repeat_enable;
            uniform sampler2D foam_tex : filter_linear_mipmap, repeat_enable;
            void fragment() {
                vec2 uv=UV;
                float s=uv.y*1.5+uv.y*uv.y*1.1;
                vec4 a=texture(streaks,vec2(uv.x*1.5,s-TIME*1.05));
                vec4 b=texture(streaks,vec2(uv.x*2.2+.37,s*1.25-TIME*1.55));
                vec3 col=(a.rgb+b.rgb)*.5;
                float body=(a.a+b.a)*.5;
                float lip=1.0-smoothstep(0.0,.08,uv.y);
                float base=smoothstep(.76,1.0,uv.y);
                float churn=texture(foam_tex,vec2(uv.x*2.0,uv.y*1.5-TIME*.9)).a;
                col=mix(col,vec3(.95,.98,1.0),clamp(lip*.55+base*(.35+churn*.65),0.0,1.0));
                float sides=smoothstep(0.0,.07,uv.x)*smoothstep(1.0,.93,uv.x);
                ALBEDO=col;
                ALPHA=clamp((.40+body*.50+base*.25)*sides,0.0,.95);
                ROUGHNESS=.18;
                SPECULAR=.45;
            }
            """ };
        var material=new ShaderMaterial { Shader=sheetShader };
        material.SetShaderParameter("streaks",GardenTextureLibrary.Get("waterfall_streaks"));
        material.SetShaderParameter("foam_tex",GardenTextureLibrary.Get("foam"));
        return material;
    }

    // The channel on the crest, flowing toward the lip (+Z) with the same streak picture.
    internal static ShaderMaterial InletMaterial()
    {
        inletShader ??= new Shader { Code="""
            shader_type spatial;
            uniform sampler2D streaks : source_color, filter_linear_mipmap, repeat_enable;
            varying vec3 world;
            void vertex() { world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; }
            void fragment() {
                vec4 a=texture(streaks,vec2(world.x/1.3,world.z/1.1-TIME*.75));
                vec4 b=texture(streaks,vec2(world.x/0.9+.4,world.z/0.8-TIME*1.05));
                vec3 col=mix(vec3(.15,.40,.46),(a.rgb+b.rgb)*.5,.55);
                float edge=smoothstep(-17.0,-16.62,world.z);
                ALBEDO=mix(col,vec3(.90,.96,.98),edge*.6);
                ALPHA=.90;
                ROUGHNESS=.08;
                SPECULAR=.5;
            }
            """ };
        var material=new ShaderMaterial { Shader=inletShader };
        material.SetShaderParameter("streaks",GardenTextureLibrary.Get("waterfall_streaks"));
        return material;
    }

    public static void Build(Node3D root, Vector3 pool, ShaderMaterial water)
    {
        const float height = 7.1f;
        const float width = 4.3f;
        var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 Point(int lane, int row)
        {
            float x = lane/12f-.5f;
            float t = row/14f;
            return new(x*width*(1+.12f*t*t),height*(1-t),
                .10f*Mathf.Sin(lane*1.7f+row*.45f)+.24f*t+.42f*t*t*t);
        }
        void Corner(int lane,int row) { mesh.SetUV(new(lane/12f,row/14f)); mesh.AddVertex(Point(lane,row)); }
        for (int lane=0;lane<12;lane++)
            for (int row=0;row<14;row++)
            {
                Corner(lane,row); Corner(lane+1,row); Corner(lane,row+1);
                Corner(lane+1,row); Corner(lane+1,row+1); Corner(lane,row+1);
            }
        mesh.GenerateNormals();
        var sheet = GardenArt.Surface(root,mesh.Commit(),pool,Vector3.One,water);
        sheet.Name="WaterfallSheet";
        sheet.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;

        var drops = new CpuParticles3D
        {
            Name="WaterfallDrops",
            Position=pool+new Vector3(0,height-.02f,.09f),
            Amount=220, Lifetime=.87, Preprocess=.9,
            EmissionShape=CpuParticles3D.EmissionShapeEnum.Box,
            EmissionBoxExtents=new(width*.45f,.04f,.15f),
            Direction=new(0,-1,.07f), Spread=3, Gravity=new(0,-17,0),
            InitialVelocityMin=1.0f, InitialVelocityMax=2.0f,
            Mesh=new BoxMesh { Size=new(.03f,.34f,.03f),
                Material=new StandardMaterial3D { AlbedoColor=new(.86f,.94f,.97f,.62f),
                    Transparency=BaseMaterial3D.TransparencyEnum.Alpha,Roughness=.2f } }
        };
        drops.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
        root.AddChild(drops);

        var splash = new CpuParticles3D
        {
            Name="WaterfallSplash",
            Position=pool+new Vector3(0,.055f,.68f),
            Amount=90, Lifetime=.47, Preprocess=.5,
            EmissionShape=CpuParticles3D.EmissionShapeEnum.Box,
            EmissionBoxExtents=new(width*.48f,.025f,.36f),
            Direction=new(0,1,.55f), Spread=56, Gravity=new(0,-6,0),
            InitialVelocityMin=.65f, InitialVelocityMax=2.3f,
            ScaleAmountMin=.65f, ScaleAmountMax=1.45f,
            Mesh=new SphereMesh { Radius=.043f, Height=.086f, RadialSegments=6, Rings=3,
                Material=GardenSurfaceMaterials.Decor(new Color("c4dadc")) }
        };
        splash.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
        root.AddChild(splash);

        // Soft spray rising from the foot of the fall.
        var fade=new Gradient();
        fade.SetColor(0,new Color(1,1,1,0)); fade.SetColor(1,new Color(1,1,1,0));
        fade.AddPoint(.25f,new Color(1,1,1,.55f)); fade.AddPoint(.7f,new Color(1,1,1,.25f));
        var mist = new CpuParticles3D
        {
            Name="WaterfallMist",
            Position=pool+new Vector3(0,.25f,.75f),
            Amount=40, Lifetime=1.6, Preprocess=1.6,
            EmissionShape=CpuParticles3D.EmissionShapeEnum.Box,
            EmissionBoxExtents=new(width*.42f,.10f,.30f),
            Direction=new(0,1,.6f), Spread=35, Gravity=new(0,.25f,0),
            InitialVelocityMin=.25f, InitialVelocityMax=.75f,
            ScaleAmountMin=.7f, ScaleAmountMax=1.7f, ColorRamp=fade,
            Mesh=new QuadMesh { Size=new(.9f,.9f), Material=new StandardMaterial3D {
                AlbedoTexture=GardenTextureLibrary.Get("mist_sprite"), VertexColorUseAsAlbedo=true,
                Transparency=BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,
                BillboardMode=BaseMaterial3D.BillboardModeEnum.Particles, BillboardKeepScale=true,
                AlbedoColor=new(.93f,.97f,1f,.8f) } }
        };
        mist.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
        root.AddChild(mist);

        var sound = AudioStreamWav.LoadFromFile(ProjectSettings.GlobalizePath("res://Audio/waterfall.wav"));
        if (sound == null) return;
        sound.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        sound.LoopEnd = Mathf.RoundToInt((float)sound.GetLength()*sound.MixRate);
        root.AddChild(new AudioStreamPlayer3D
        {
            Name="WaterfallSound", Position=pool+new Vector3(0,1.15f,.62f), Stream=sound,
            Autoplay=true, VolumeDb=-16, UnitSize=5, MaxDistance=35
        });
    }
}
