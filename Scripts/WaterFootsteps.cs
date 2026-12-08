using Godot;

namespace Mori;

// Small pooled surface meshes, using the garden's existing mesh/material effects.
// TopLevel keeps emitted rings fixed in world space when their owner turns or moves.
internal partial class WaterFootsteps : Node3D
{
    internal const int Capacity=10;
    internal const float Lifetime=1.05f;
    private readonly MeshInstance3D[] rings=new MeshInstance3D[Capacity];
    private readonly float[] ages=new float[Capacity];
    private readonly float[] strengths=new float[Capacity];
    private int cursor;
    private float sinceContact=1;
    private GardenZone? area;
    internal int Emitted {get;private set;}
    internal int ActiveCount {get;private set;}
    internal Vector3 LastContact {get;private set;}
    internal MeshInstance3D Ring(int index)=>rings[index];
    public override void _Ready()
    {
        TopLevel=true;PhysicsInterpolationMode=PhysicsInterpolationModeEnum.Off;GlobalTransform=Transform3D.Identity;
        var shader=new Shader {Code="""
            shader_type spatial;
            render_mode unshaded, cull_disabled, depth_draw_never;
            uniform float age=1.0;
            uniform float strength=0.0;
            void fragment() {
                float r=length(UV-vec2(0.5))*2.0;
                float edge=1.0-smoothstep(0.025,0.075,abs(r-0.80));
                float fade=smoothstep(0.0,0.09,age)*(1.0-smoothstep(0.18,1.0,age));
                ALBEDO=vec3(0.73,0.87,0.89);
                ALPHA=edge*fade*(0.24+0.10*strength);
            }
            """};
        var mesh=new PlaneMesh {Size=Vector2.One};
        for(int i=0;i<Capacity;i++)
        {
            ages[i]=Lifetime;
            rings[i]=new MeshInstance3D {Name="WaterStep"+i,Mesh=mesh,Visible=false,
                MaterialOverride=new ShaderMaterial {Shader=shader,RenderPriority=2},
                CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            AddChild(rings[i]);
        }
    }
    public override void _Process(double delta)=>Advance((float)delta);
    internal void Advance(float dt)
    {
        sinceContact+=dt;ActiveCount=0;
        for(int i=0;i<Capacity;i++)
        {
            if(!rings[i].Visible)continue;
            ages[i]+=dt;
            if(ages[i]>=Lifetime){rings[i].Hide();continue;}
            ActiveCount++;
            float t=ages[i]/Lifetime;
            float radius=Mathf.Lerp(.075f,.30f+.09f*strengths[i],Mathf.Sqrt(t));
            rings[i].Scale=new(radius*2,1,radius*2);
            ((ShaderMaterial)rings[i].MaterialOverride).SetShaderParameter("age",t);
        }
    }
    internal void SetArea(GardenZone zone)
    {
        if(area==zone)return;area=zone;
        foreach(var ring in rings)ring.Hide();ActiveCount=0;sinceContact=1;
    }
    internal bool Contact(Vector3 foot,float waterLevel,float speed)
    {
        if(speed<=.2f || sinceContact<.16f)return false;
        int i=cursor;cursor=(cursor+1)%Capacity;sinceContact=0;ages[i]=0;
        strengths[i]=Mathf.Clamp((speed-1)/4.5f,0,1);
        var ring=rings[i];ring.GlobalPosition=new(foot.X,waterLevel+.018f,foot.Z);
        ring.Rotation=Vector3.Zero;ring.Scale=new(.15f,1,.15f);
        var material=(ShaderMaterial)ring.MaterialOverride;
        material.SetShaderParameter("age",0f);material.SetShaderParameter("strength",strengths[i]);ring.Show();
        LastContact=ring.GlobalPosition;Emitted++;return true;
    }
}
