using System;
using Godot;

namespace Mori;

// Small life around a find: bees at the hive, butterflies over flowers, fireflies and sparkles. Decoration only.
internal partial class FindLife : Node3D
{
    internal enum Kind { None,Bees,Butterflies,Fireflies,Sparkles }
    internal Kind Show { get; init; }
    internal float Height { get; init; }=.3f;
    private const float Range=22;
    private MultiMesh? left,right;
    private float time;
    private int Count=>Show switch{Kind.Bees=>6,Kind.Butterflies=>3,Kind.Fireflies=>7,_=>6};
    internal static readonly Color[] Wings={new("f4b6c8"),new("f7dc7a"),new("9fd3ec"),new("f3f0e6")};
    public override void _Ready()
    {
        if(DisplayServer.GetName()=="headless"){SetProcess(false);return;}
        time=GD.Randf()*50;
        bool wings=Show==Kind.Butterflies;
        var material=new StandardMaterial3D { VertexColorUseAsAlbedo=true,CullMode=BaseMaterial3D.CullModeEnum.Disabled,Roughness=.8f };
        if(Show is Kind.Fireflies or Kind.Sparkles)
        {
            material.ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded;material.Transparency=BaseMaterial3D.TransparencyEnum.Alpha;
            material.BillboardMode=BaseMaterial3D.BillboardModeEnum.Enabled;material.BillboardKeepScale=true;material.AlbedoTexture=Dot();
        }
        Mesh mesh=Show switch{Kind.Bees=>new SphereMesh{Radius=.011f,Height=.030f,RadialSegments=8,Rings=4},Kind.Butterflies=>Wing(1),_=>new QuadMesh{Size=Vector2.One*(Show==Kind.Fireflies ? .05f : .07f)}};
        MultiMesh Add(Mesh m)
        {
            var multi=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseColors=true,Mesh=m,InstanceCount=Count };
            AddChild(new MultiMeshInstance3D { Multimesh=multi,MaterialOverride=material,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,VisibilityRangeEnd=Range,CustomAabb=new(new(-1.2f,-.2f,-1.2f),new(2.4f,2,2.4f)) });
            return multi;
        }
        left=Add(mesh);if(wings)right=Add(Wing(-1));
        for(int i=0;i<Count;i++)
        {
            var color=Show switch{Kind.Bees=>new Color("f0b429"),Kind.Butterflies=>Wings[i%Wings.Length],Kind.Fireflies=>new Color("f4ff9a"),_=>new Color("e4fbff")};
            left.SetInstanceColor(i,color);right?.SetInstanceColor(i,color);
        }
    }
    internal static Texture2D Dot()=>new GradientTexture2D { Width=32,Height=32,Fill=GradientTexture2D.FillEnum.Radial,FillFrom=new(.5f,.5f),FillTo=new(.5f,0),
        Gradient=new(){Offsets=new[]{0f,.22f,1f},Colors=new[]{Colors.White,new Color(1,1,1,.75f),new Color(1,1,1,0)}} };
    internal static Mesh Wing(float side)
    {
        var mesh=new SurfaceTool();mesh.Begin(Mesh.PrimitiveType.Triangles);mesh.SetColor(Colors.White);
        // A big fore wing and a smaller hind wing, both hinged at the body.
        void Fan(params Vector2[] rim){for(int i=1;i<rim.Length-1;i++)foreach(var p in new[]{rim[0],rim[i],rim[i+1]})mesh.AddVertex(new(p.X*side,0,p.Y));}
        Fan(new(0,0),new(.012f,-.036f),new(.036f,-.046f),new(.048f,-.030f),new(.040f,-.006f));Fan(new(0,0),new(.034f,.006f),new(.034f,.026f),new(.016f,.034f),new(.002f,.018f));
        mesh.GenerateNormals();return mesh.Commit();
    }
    public override void _Process(double delta)
    {
        var camera=GetViewport().GetCamera3D();
        if(left==null || camera==null || camera.GlobalPosition.DistanceSquaredTo(GlobalPosition)>Range*Range)return;
        // Bees and butterflies sleep at night; fireflies wait for the dark.
        float awake=Show switch{Kind.Bees or Kind.Butterflies=>1-Mathf.SmoothStep(.25f,.7f,MeadowNight.Dark),Kind.Fireflies=>Mathf.Lerp(.35f,1.5f,MeadowNight.Dark),_=>1+.5f*MeadowNight.Dark}*(Show==Kind.Sparkles ? 1 : 1-MeadowWeather.Rain);
        Visible=awake>.02f;if(!Visible)return;
        time+=(float)delta;
        for(int i=0;i<Count;i++)
        {
            float o=i*2.399f;
            Vector3 At(float t)=>Show switch
            {
                Kind.Bees=>new(Mathf.Sin(t*1.9f+o)*(.30f+.12f*Mathf.Sin(t*.7f+o)),Height+.12f*Mathf.Sin(t*2.7f+o*2),Mathf.Cos(t*1.6f+o*1.3f)*(.34f+.1f*Mathf.Sin(t+o))),
                Kind.Butterflies=>new(Mathf.Sin(t*.55f+o)*.48f+Mathf.Sin(t*1.7f+o)*.08f,Height+.24f+.13f*Mathf.Sin(t*.9f+o)+.03f*Mathf.Sin(t*5+o),Mathf.Cos(t*.47f+o*1.4f)*.48f),
                Kind.Fireflies=>new(Mathf.Sin(t*.31f+o)*.62f,.16f+Height*.8f+.22f*Mathf.Sin(t*.43f+o*1.7f),Mathf.Cos(t*.27f+o*1.3f)*.62f),
                _=>new(Mathf.Sin(o*5)*.24f,Height*(.55f+.9f*Mathf.PosMod(o*.37f,1)),Mathf.Cos(o*7)*.22f)
            };
            var at=At(time);
            if(Show is Kind.Bees or Kind.Butterflies)
            {
                var way=At(time+.05f)-at;way.Y*=.3f;var basis=(way.LengthSquared()<1e-8f ? Basis.Identity : Basis.LookingAt(way.Normalized(),Vector3.Up)).Scaled(Vector3.One*awake);
                if(Show==Kind.Bees){left.SetInstanceTransform(i,new(basis*new Basis(Vector3.Right,Mathf.Pi/2),at));continue;}
                float flap=.15f+1.05f*Mathf.Abs(Mathf.Sin(time*(9+i)+o));
                left.SetInstanceTransform(i,new(basis*new Basis(Vector3.Back,flap),at));right!.SetInstanceTransform(i,new(basis*new Basis(Vector3.Back,-flap),at));
            }
            else
            {
                float shine=Show==Kind.Fireflies ? Mathf.Pow(.5f+.5f*Mathf.Sin(time*1.6f+o*3),2) : Mathf.Pow(Mathf.Max(0,Mathf.Sin(time*1.1f+o*3)),10);
                left.SetInstanceTransform(i,new(Basis.Identity.Scaled(Vector3.One*Mathf.Max(.01f,shine*awake)),at));
            }
        }
    }
}
