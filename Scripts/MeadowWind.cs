using System;
using Godot;

namespace Mori;

// The wind of Windfall Meadow: always a light breeze, and now and then a gust that crosses the meadow as a front. The
// grass, the crowns, the leaves in the air, the sound and the Pets all read the same wind.
internal static class MeadowWind
{
    internal const float Speed=9.5f,Reach=46,Lead=4,Tail=24,Rest=7;
    private static readonly StringName Flow="wind_flow",Gust="wind_gust";
    private static Random random=new(9);
    private static bool here;
    private static float next=22,angle=.9f,swing,basis=.3f,phase,front,strength,origin;
    internal static bool Blowing { get; private set; }
    internal static int Gusts { get; private set; }
    // Where it blows to.
    internal static Vector2 Way { get; private set; }=Vector2.Right.Rotated(.9f);
    internal static Vector3 Along=>new(Way.X,0,Way.Y);
    internal static float Breeze=>here ? basis : 0;
    internal static bool Strong=>here && strength>.5f;
    internal static void Enter(bool meadow,int seed)
    {
        here=meadow;random=new(seed);Blowing=false;strength=0;next=20+12*(float)random.NextDouble();angle=(float)random.NextDouble()*Mathf.Tau;Turn();Send();
    }
    private static void Turn(){Way=Vector2.Right.Rotated(angle+.35f*Mathf.Sin(swing));}
    // The gust begins behind the horizon of the player and runs over them.
    internal static void Blow(Vector3 middle,float power=1)
    {
        if(!here)return;
        Turn();origin=Way.Dot(new(middle.X,middle.Z));front=origin-Reach;strength=Mathf.Clamp(power,.3f,1);Blowing=true;Gusts++;Send();
    }
    internal static void Still(){Blowing=false;strength=0;next=1e6f;Send();}
    internal static void Advance(float dt,Vector3 middle)
    {
        if(!here)return;
        // The direction turns only between the gusts, so that a front stays straight.
        if(!Blowing){swing+=dt*.05f;Turn();}
        basis=Mathf.MoveToward(basis,.26f+.10f*Mathf.Sin(phase*.07f)+.22f*MeadowWeather.Cloud,dt*.05f);
        phase+=dt*(1.5f+3.2f*At(middle));
        if(Blowing)
        {
            front+=Speed*dt;if(front>origin+Reach+Tail){Blowing=false;strength=0;}
        }
        else if((next-=dt)<=0)
        {next=(MeadowWeather.Raining ? 9 : 24)+(MeadowWeather.Raining ? 9 : 34)*(float)random.NextDouble();Blow(middle,.62f+.38f*(float)random.NextDouble());}
        Send();
    }
    private static void Send()
    {
        // In every other place the plants keep their old quiet sway.
        RenderingServer.GlobalShaderParameterSet(Flow,new Vector4(Way.X,Way.Y,here ? basis : 0,phase));
        RenderingServer.GlobalShaderParameterSet(Gust,new Vector4(front,here && Blowing ? strength : 0,0,0));
    }
    // 0..1: how hard the gust blows at a place. The shader has the same curve.
    internal static float GustAt(Vector3 at)
    {
        if(!here || !Blowing)return 0;
        float ahead=Way.Dot(new(at.X,at.Z))-front;return strength*(1-Mathf.SmoothStep(0,Lead,ahead))*Mathf.SmoothStep(-Tail,-Rest,ahead);
    }
    internal static float At(Vector3 at)=>here ? basis+GustAt(at) : 0;
}

// Leaves that a gust carries along.
internal partial class MeadowLeaves : Node3D
{
    private const int Count=90;
    private const float Box=26;
    private MultiMesh? leaves;
    private readonly Vector3[] at=new Vector3[Count],axis=new Vector3[Count];
    private readonly float[] lift=new float[Count],turn=new float[Count],size=new float[Count];
    private float time;
    internal static MeadowLeaves Build(Node3D world){var node=new MeadowLeaves { Name="MeadowLeaves" };world.AddChild(node);return node;}
    internal int Flying { get; private set; }
    public override void _Ready()
    {
        if(DisplayServer.GetName()=="headless"){SetProcess(false);return;}
        var one=new SurfaceTool();one.Begin(Mesh.PrimitiveType.Triangles);NatureModels.Leaf(one,Vector3.Zero,.068f,0,0,Colors.White);one.GenerateNormals();
        leaves=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseColors=true,Mesh=one.Commit(),InstanceCount=Count,VisibleInstanceCount=0 };
        var tints=new[]{new Color("6f8a45"),new Color("8f9a4c"),new Color("c79a48"),new Color("b8763f"),new Color("5d7a42")};
        for(int i=0;i<Count;i++)
        {
            leaves.SetInstanceColor(i,tints[i%tints.Length]);at[i]=new(GD.Randf()*Box,0,GD.Randf()*Box);lift[i]=GD.Randf();turn[i]=GD.Randf()*Mathf.Tau;
            axis[i]=new Vector3(GD.Randf()-.5f,.4f,GD.Randf()-.5f).Normalized();
        }
        AddChild(new MultiMeshInstance3D { Multimesh=leaves,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,CustomAabb=new(new(-2000,-200,-2000),new(4000,500,4000)),
            MaterialOverride=new StandardMaterial3D { VertexColorUseAsAlbedo=true,VertexColorIsSrgb=true,Roughness=.9f,CullMode=BaseMaterial3D.CullModeEnum.Disabled } });
    }
    private static float Wrap(float home,float centre)=>home+Mathf.Floor((centre-home)/Box+.5f)*Box;
    public override void _Process(double delta)
    {
        if(leaves==null || GetViewport().GetCamera3D() is not {} camera)return;
        float dt=(float)delta;time+=dt;Flying=0;var eye=camera.GlobalPosition;var way=MeadowWind.Along;var side=new Vector3(-way.Z,0,way.X);
        if(!MeadowWind.Blowing && leaves.VisibleInstanceCount==0)return;
        bool any=false;
        for(int i=0;i<Count;i++)
        {
            float x=Wrap(at[i].X,eye.X),z=Wrap(at[i].Z,eye.Z);var here=new Vector3(x,0,z);float gust=MeadowWind.GustAt(here);
            // It is lifted when the gust comes and sinks when it is over.
            size[i]=Mathf.MoveToward(size[i],gust>.16f ? 1 : 0,dt*(gust>.16f ? 2.6f : .55f));if(size[i]<=0){leaves.SetInstanceTransform(i,new(Basis.Identity.Scaled(Vector3.One*.0001f),eye+Vector3.Down*50));continue;}
            any=true;Flying++;
            at[i]+=(way*(.6f+(5.2f+2.6f*lift[i])*gust)+side*Mathf.Sin(time*1.7f+i)*.7f)*dt;turn[i]+=dt*(1.2f+9*gust);
            float ground=WindfallMeadow.Height(x,z);var plane=new Vector2(x,z);if(WindfallMeadow.Water.Depth(plane)>0)ground=WindfallMeadow.Water.LevelAt(plane);
            float up=.10f+(.25f+2.5f*lift[i]*lift[i])*Mathf.SmoothStep(0,1,size[i])*(.55f+.45f*gust)+.22f*Mathf.Sin(time*2.3f+i*1.9f)*size[i];
            float edge=1-Mathf.SmoothStep(Box*.40f,Box*.5f,Mathf.Max(Mathf.Abs(x-eye.X),Mathf.Abs(z-eye.Z)));edge*=Mathf.SmoothStep(1.3f,3,new Vector3(x,ground+up,z).DistanceTo(eye));
            leaves.SetInstanceTransform(i,new(new Basis(axis[i],turn[i]).Scaled(Vector3.One*Mathf.Max(.0001f,Mathf.Min(1,size[i]*2)*edge)),new(x,ground+Mathf.Max(.04f,up),z)));
        }
        leaves.VisibleInstanceCount=any ? Count : 0;
    }
}
