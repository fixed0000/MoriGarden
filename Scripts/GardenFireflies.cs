using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The gardens after sunset: fireflies in the grass, crickets, and now and then one firefly that comes to a Pet which has
// nothing to do. It circles, the Pet follows it with its eyes, it rests on its head for a moment and flies on.
// Nothing is remembered and nothing is decided here: a Pet that begins to do something simply sends the guest away.
internal partial class GardenFireflies : Node3D
{
    internal enum VisitStage { Away,Coming,Circling,Resting,Leaving }
    private const float Box=26;private const int Flies=54;
    private readonly Vector3[] home=new Vector3[Flies];private readonly Vector2I[] cell=new Vector2I[Flies];
    private MultiMesh? flies;private AudioStreamPlayer? crickets;private Node3D guest=null!;private OmniLight3D glow=null!;private float time,stage,pause=8;
    private ImportedTamagochi? host;private Vector3 at,from;private float turn;
    private readonly Random random=new();
    // Who may be visited: the art of every Pet of this place that is at leisure.
    internal Func<IEnumerable<Node3D>>? Hosts {get;init;}
    internal GardenZone Zone {get;init;}
    internal VisitStage Stage {get;private set;}
    internal ImportedTamagochi? Host=>host;
    internal Vector3 GuestAt=>at;
    internal int Visits {get;private set;}
    internal int Rests {get;private set;}
    internal int Lit {get;private set;}
    internal void Soon()=>pause=0;

    public override void _Ready()
    {
        var skin=new StandardMaterial3D { VertexColorUseAsAlbedo=true,ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,Transparency=BaseMaterial3D.TransparencyEnum.Alpha,BlendMode=BaseMaterial3D.BlendModeEnum.Add,
            BillboardMode=BaseMaterial3D.BillboardModeEnum.Enabled,BillboardKeepScale=true,AlbedoTexture=FindLife.Dot() };
        flies=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseColors=true,Mesh=new QuadMesh { Size=Vector2.One*.19f },InstanceCount=Flies };
        for(int i=0;i<Flies;i++)flies.SetInstanceColor(i,new Color("eaff8c").Lerp(new("ffe08a"),i%5*.18f));Array.Fill(cell,new Vector2I(int.MinValue,0));
        AddChild(new MultiMeshInstance3D { Multimesh=flies,MaterialOverride=skin,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,CustomAabb=new(new(-2000,-50,-2000),new(4000,200,4000)) });
        guest=new Node3D { Visible=false };AddChild(guest);var halo=(StandardMaterial3D)skin.Duplicate();halo.VertexColorUseAsAlbedo=false;halo.AlbedoColor=new("eaff8c");
        guest.AddChild(new MeshInstance3D { Mesh=new QuadMesh { Size=Vector2.One*.17f },MaterialOverride=halo,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off });
        var core=new StandardMaterial3D { AlbedoColor=new("fbffd6"),ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded };guest.AddChild(new MeshInstance3D { Mesh=new SphereMesh { Radius=.011f,Height=.022f,RadialSegments=8,Rings=4 },MaterialOverride=core,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off });
        glow=new OmniLight3D { LightColor=new("dcff86"),OmniRange=1.0f,OmniAttenuation=1.1f,LightEnergy=0,ShadowEnabled=false,LightSpecular=.2f };guest.AddChild(glow);
        if(DisplayServer.GetName()!="headless"){crickets=new() { Stream=MeadowSounds.Crickets,VolumeDb=-80 };AddChild(crickets);crickets.Play();}
    }
    // Over the ground, or over the water where there is some.
    private float Ground(float x,float z,float eye)
    {
        var hit=GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(new(x,eye+3,z),new(x,eye-9,z),1));
        var spot=new Vector3(x,0,z);float ground=hit.Count>0 ? ((Vector3)hit["position"]).Y : -50,level=WaterArt.Level(Zone,spot);
        bool pool=Zone==GardenZone.Garden ? GardenArt.IsPondWater(spot) : WaterArt.Body(Zone)?.Depth(new(x,z))>.02f;return pool ? Mathf.Max(level,ground) : ground;
    }
    private static float Wrap(float home,float centre)=>home+Mathf.Floor((centre-home)/Box+.5f)*Box;
    public override void _PhysicsProcess(double delta)
    {
        if(GetViewport().GetCamera3D() is not {} camera || flies==null)return;
        float dt=(float)delta,dark=Mathf.SmoothStep(.15f,.8f,MeadowNight.Dark)*(1-MeadowWeather.Rain);var eye=camera.GlobalPosition;time+=dt;
        if(crickets!=null)crickets.VolumeDb=MeadowVoices.Loudness(.045f*dark);
        flies.VisibleInstanceCount=Lit=dark>.03f ? Flies : 0;int looked=0;
        if(dark>.03f)
            for(int i=0;i<Flies;i++)
            {
                float o=i*2.399f,x=Wrap(Mathf.PosMod(i*7.13f,Box),eye.X),z=Wrap(Mathf.PosMod(i*11.71f+i*i*.37f,Box),eye.Z);var spot=new Vector2I(Mathf.RoundToInt(x),Mathf.RoundToInt(z));
                // A few of them a frame find new ground when the camera has moved on.
                if(spot!=cell[i]){if(looked++>6){flies.SetInstanceTransform(i,new(Basis.FromScale(Vector3.One*.001f),home[i]));continue;}cell[i]=spot;home[i]=new(x,Ground(x,z,eye.Y),z);}
                var where=home[i]+new Vector3(Mathf.Sin(time*.31f+o)*1.1f+.25f*Mathf.Sin(time*.9f+o*2),.28f+.60f*(.5f+.5f*Mathf.Sin(time*.27f+o*1.7f)),Mathf.Cos(time*.25f+o*1.3f)*1.1f);
                float blink=Mathf.Pow(.5f+.5f*Mathf.Sin(time*1.25f+o*3),2)*dark*Mathf.SmoothStep(.8f,2.2f,where.DistanceTo(eye));
                flies.SetInstanceTransform(i,new(Basis.Identity.Scaled(Vector3.One*Mathf.Max(.001f,blink)),where));
            }
        Visit(dt,dark,eye);
    }
    private static bool Alive(ImportedTamagochi? art)=>art!=null && GodotObject.IsInstanceValid(art) && art.IsInsideTree();
    private static bool Calm(ImportedTamagochi art)=>art.PoseKind==TamagochiPoseKind.Idle;
    // Just above the top of the head, wherever the head is turned; hats lift the guest a little.
    private static Vector3 Crown(ImportedTamagochi art)=>art.FindChild("HeadPivot",true,false) is Node3D head ? head.ToGlobal(head.ToLocal(art.VisualEyes)+Vector3.Zero)+art.GlobalBasis.Y.Normalized()*.135f-art.GlobalBasis.Z.Normalized()*.045f : art.GlobalPosition+Vector3.Up*.42f;
    private void Visit(float dt,float dark,Vector3 eye)
    {
        stage+=dt;
        if(Stage==VisitStage.Away)
        {
            guest.Visible=false;if(dark<.6f || (pause-=dt)>0)return;
            pause=4;var free=(Hosts?.Invoke() ?? Array.Empty<Node3D>()).OfType<ImportedTamagochi>().Where(a=>Alive(a) && Calm(a) && a.GlobalPosition.DistanceTo(eye)<16).ToArray();if(free.Length==0)return;
            host=free[random.Next(free.Length)];turn=(float)random.NextDouble()*Mathf.Tau;at=host.GlobalPosition+new Vector3(Mathf.Sin(turn)*3.2f,1.5f,Mathf.Cos(turn)*3.2f);from=at;Go(VisitStage.Coming);Visits++;return;
        }
        if(Stage!=VisitStage.Leaving && (!Alive(host) || !Calm(host!) || dark<.5f)){from=at;Go(VisitStage.Leaving);}
        guest.Visible=true;float shine=1;var before=at;
        if(Stage!=VisitStage.Leaving)
        {
            var pet=host!;var eyes=pet.VisualEyes;var crown=Crown(pet);var front=pet.GlobalBasis.Z.Normalized();float facing=Mathf.Atan2(front.X,front.Z);
            // It swings before the face, from one side to the other: a Pet does not turn its head all the way round.
            Vector3 Dance(float t)=>eyes+front.Rotated(Vector3.Up,.95f*Mathf.Sin(t*1.15f))*(.34f+.05f*Mathf.Sin(t*2.1f))+Vector3.Up*(.07f+.075f*Mathf.Sin(t*1.9f+1));
            switch(Stage)
            {
                case VisitStage.Coming:float k=Mathf.SmoothStep(0,1,stage/2.6f);at=from.Lerp(Dance(0),k)+Vector3.Up*.18f*Mathf.Sin(k*Mathf.Pi*3)*(1-k);if(stage>=2.6f)Go(VisitStage.Circling);break;
                case VisitStage.Circling:at=Dance(stage);if(stage>=7.5f){from=at;Go(VisitStage.Resting);Rests++;}break;
                case VisitStage.Resting:float land=Mathf.SmoothStep(0,1,stage/1.1f);at=from.Lerp(crown,land)+Vector3.Up*.10f*Mathf.Sin(land*Mathf.Pi);shine=.72f+.28f*Mathf.Sin(stage*2.2f);if(stage>=5.2f){from=at;Go(VisitStage.Leaving);}break;
            }
            // While it flies the eyes follow; on the head it cannot be seen, only felt.
            if(Stage is VisitStage.Coming or VisitStage.Circling)ImportedTamagochi.Attend(pet,this,at,1,.2f);
            else ImportedTamagochi.Attend(pet,this,eyes+front*.5f+Vector3.Up*.30f,1,.2f);
        }
        else
        {
            float k=stage/2.8f;at=from+new Vector3(Mathf.Sin(turn+stage*1.6f)*.55f*k,1.9f*k*k+.15f*k,Mathf.Cos(turn+stage*1.6f)*.55f*k);shine=1-k;
            if(k>=1){if(Alive(host))ImportedTamagochi.Attend(host!,this,at,1,.05f);host=null;pause=14+(float)random.NextDouble()*22;Go(VisitStage.Away);guest.Visible=false;return;}
            if(Alive(host) && Calm(host!) && k<.6f)ImportedTamagochi.Attend(host!,this,at,1,.2f);
        }
        guest.GlobalPosition=at;guest.Scale=Vector3.One*Mathf.Max(.02f,shine*dark);glow.LightEnergy=(Stage==VisitStage.Resting ? .07f : .13f)*shine*dark;
    }
    private void Go(VisitStage next){Stage=next;stage=0;}
}
