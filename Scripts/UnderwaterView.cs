using Godot;

namespace Mori;

internal sealed class UnderwaterView
{
    private readonly MeshInstance3D overlay;
    private readonly ShaderMaterial material;
    private float immersion;
    internal float Immersion=>immersion;

    internal UnderwaterView(Camera3D camera)
    {
        material=new ShaderMaterial { RenderPriority=110,Shader=new Shader { Code="""
            shader_type spatial;
            render_mode unshaded, cull_disabled, depth_test_disabled, depth_draw_never, fog_disabled;
            uniform sampler2D scene_depth : hint_depth_texture, filter_nearest;
            uniform float immersion=0.0;
            void vertex(){ POSITION=vec4(VERTEX.xy,1.0,1.0); }
            void fragment(){
                float depth=texture(scene_depth,SCREEN_UV).r;
                vec3 ndc=vec3(SCREEN_UV,depth)*2.0-1.0;
                vec4 point=INV_PROJECTION_MATRIX*vec4(ndc,1.0);
                float distance=length(point.xyz)/max(abs(point.w),.0001);
                float absorption=1.0-exp(-distance*.082);
                float upper=1.0-SCREEN_UV.y;
                ALBEDO=mix(vec3(.09,.26,.30),vec3(.21,.46,.47),upper*.78);
                ALPHA=immersion*(.10+.62*absorption);
            }
            """ } };
        overlay=new MeshInstance3D { Name="UnderwaterAtmosphere",Mesh=new QuadMesh { Size=new(2,2) },
            MaterialOverride=material,ExtraCullMargin=1500,Visible=false,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
        camera.AddChild(overlay);
    }

    internal void Update(GardenZone zone,Vector3 position,float dt,bool snap=false)
    {
        float depth=WaterArt.CameraSubmersion(zone,position);
        float target=Mathf.SmoothStep(.018f,.26f,depth);
        immersion=snap ? target : Mathf.Lerp(immersion,target,1-Mathf.Exp(-8*Mathf.Max(0,dt)));
        overlay.Visible=immersion>.002f;
        if(overlay.Visible)material.SetShaderParameter("immersion",immersion);
    }
}
