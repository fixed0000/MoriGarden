using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// What the endless water shows: by day two dolphins pass and leap, by night a small light drifts out for everybody who lives on the island.
internal partial class IsleWonders : Node3D
{
    internal const float NightFrom=.55f;
    // The colours of those who live here; asked again each evening.
    internal Func<IEnumerable<Color>> Residents { get; init; }=()=>Array.Empty<Color>();
    internal Random Random { get; init; }=new();
    internal int Leaps { get; private set; }
    internal int Lights=>boats.Count;
    internal Vector3? Dolphin=>pod.FirstOrDefault(d=>d.Body.Visible)?.Body.Position;
    internal IEnumerable<Vector3> LightPlaces=>boats.Select(b=>b.Boat.Position);

    private sealed class Swimmer { internal Node3D Body=null!;internal CpuParticles3D Foam=null!;internal float Delay;internal bool In,Out; }
    private readonly List<Swimmer> pod=new();
    private readonly List<(Node3D Boat,StandardMaterial3D Paper,OmniLight3D Glow,float Angle,float Phase,int Order)> boats=new();
    private float wait=9,leap=-1,night,time;
    private Vector3 from,along;
    private const float Flight=1.5f,Reach=5.2f,High=2.5f;

    public override void _Ready()
    {
        var skin=new StandardMaterial3D{VertexColorUseAsAlbedo=true,VertexColorIsSrgb=true,Roughness=.28f};
        for(int i=0;i<2;i++)
        {
            var body=new MeshInstance3D{Mesh=DolphinMesh(),MaterialOverride=skin,Visible=false,Scale=Vector3.One*(i==0 ? 1 : .78f)};AddChild(body);
            var foam=new CpuParticles3D{Emitting=false,OneShot=true,Amount=34,Lifetime=.9,Explosiveness=.92f,Direction=Vector3.Up,Spread=38,InitialVelocityMin=1.6f,InitialVelocityMax=3.6f,Gravity=Vector3.Down*8,ScaleAmountMin=.5f,ScaleAmountMax=1.3f,
                Mesh=new SphereMesh{Radius=.05f,Height=.1f,RadialSegments=6,Rings=3,Material=new StandardMaterial3D{AlbedoColor=new("f2fbff"),ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded}}};AddChild(foam);
            pod.Add(new(){Body=body,Foam=foam,Delay=i*.42f});
        }
    }
    // Somebody at the balustrade looks out: a dolphin catches the eye first, at night the nearest light. Dolphins like to be watched.
    internal Vector3? Catch(Vector3 stand)
    {
        var way=(stand with{Y=0}).Normalized();watcher=Mathf.Atan2(way.X,way.Z);watchedAt=time;bool Before(Vector3 p)=>((p-stand) with{Y=0}).Normalized().Dot(way)>.45f;
        if(Dolphin is {} leaping && Before(leaping))return leaping;
        return boats.Where(b=>b.Boat.Visible && Before(b.Boat.Position)).OrderBy(b=>b.Boat.Position.DistanceSquaredTo(stand)).Select(b=>(Vector3?)b.Boat.Position).FirstOrDefault();
    }
    private float watcher,watchedAt=-99;
    public override void _Process(double delta)=>Advance((float)delta,MarbleWaters.Dark);
    internal void Advance(float dt,float dark)
    {
        time+=dt;
        if(leap>=0)Fly(dt);
        else if(dark<NightFrom && (wait-=dt)<=0)LeapNow(time-watchedAt<1 ? watcher+Random.NextSingle()*.5f-.25f : Random.NextSingle()*Mathf.Tau);
        Drift(dt,dark);
    }
    // They pass along the shore, never towards it.
    internal void LeapNow(float angle)
    {
        float far=MarbleIsle.Edge+7.6f+Random.NextSingle()*7;from=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*far+Vector3.Up*(MarbleIsle.SeaLevel-.35f);
        along=new Vector3(Mathf.Cos(angle),0,-Mathf.Sin(angle))*(Random.Next(2)*2-1);leap=0;foreach(var d in pod)d.In=d.Out=false;
    }
    private void Fly(float dt)
    {
        leap+=dt;bool over=true;var aside=along.Cross(Vector3.Up);
        for(int i=0;i<pod.Count;i++)
        {
            var d=pod[i];float t=(leap-d.Delay)/Flight;d.Body.Visible=t is >0 and <1;if(t<1)over=false;if(t<=0)continue;
            float x=Mathf.Min(t,1);Vector3 At(float u)=>from+aside*(1.3f*i)+along*(Reach*(u-.5f)-1.1f*i)+Vector3.Up*(4*High*(1-.18f*i)*u*(1-u)-.25f);
            var here=At(x);d.Body.Position=here;var way=(At(x+.02f)-At(x-.02f)).Normalized();d.Body.Basis=Basis.LookingAt(way,Vector3.Up,true).Scaled(Vector3.One*(i==0 ? 1 : .78f));
            if(!d.Out){d.Out=true;Splash(d,here);}if(t>=.93f && !d.In){d.In=true;Splash(d,here);}
        }
        if(!over)return;
        // Often they come up once more, a little further on.
        Leaps++;leap=-1;wait=22+Random.NextSingle()*30;from+=along*(Reach+2.6f);
        if(Random.Next(3)==0 || new Vector2(from.X,from.Z).Length()>MarbleIsle.Edge+27.6f)return;
        leap=0;foreach(var d in pod)d.In=d.Out=false;
    }
    private static void Splash(Swimmer d,Vector3 at){d.Foam.Position=at with{Y=MarbleIsle.SeaLevel};d.Foam.Restart();}

    // One light for each: they start at the balustrade and are far out before the morning.
    private void Drift(float dt,float dark)
    {
        if(dark<NightFrom-.1f && night>0 && boats.All(b=>b.Glow.LightEnergy<.02f)){foreach(var b in boats)b.Boat.QueueFree();boats.Clear();night=0;}
        if(dark>=NightFrom && boats.Count==0)
        {
            int order=0;foreach(var colour in Residents().Take(12))
            {
                var boat=new Node3D();AddChild(boat);
                var paper=new StandardMaterial3D{AlbedoColor=colour.Lerp(Colors.White,.45f),EmissionEnabled=true,Emission=colour.Lerp(new("ffcf8a"),.22f),EmissionEnergyMultiplier=0,Roughness=.9f};
                boat.Scale=Vector3.One*1.45f;
                // Its shine on the water: the sea takes no light of its own.
                var shine=new MeshInstance3D{Mesh=new QuadMesh{Size=new(4.2f,4.2f)},Rotation=new(-Mathf.Pi/2,0,0),Position=Vector3.Up*.03f,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,MaterialOverride=Shine(paper.Emission)};boat.AddChild(shine);
                boat.AddChild(new MeshInstance3D{Mesh=Lantern,MaterialOverride=paper,Position=Vector3.Up*.10f});
                boat.AddChild(new MeshInstance3D{Mesh=MarbleIsle.Lathe(new[]{(0f,0f),(.20f,.02f),(.34f,.12f),(.30f,.13f),(0,.07f)},8),MaterialOverride=new StandardMaterial3D{AlbedoColor=new("efe6d6"),Roughness=.95f}});
                var glow=new OmniLight3D{Position=Vector3.Up*.5f,OmniRange=4.5f,LightColor=paper.Emission,LightEnergy=0,ShadowEnabled=false};boat.AddChild(glow);
                boats.Add((boat,paper,glow,(order%2==0 ? 1 : -1)*Mathf.Pi*.5f+.15f*((order/2%2==0 ? 1 : -1)*(order/2+1)/2+.3f),order*1.7f,order));order++;
            }
        }
        if(boats.Count==0)return;
        night+=dt;
        foreach(var (boat,paper,glow,angle,phase,order) in boats)
        {
            float gone=Mathf.Max(0,night-order*1.6f),far=MarbleIsle.Edge+3.2f+(16+order*2.3f%7)*(1-Mathf.Exp(-gone*.012f)),a=angle+.05f*Mathf.Sin(time*.07f+phase)+gone*.0006f;
            boat.Position=new Vector3(Mathf.Sin(a)*far,MarbleIsle.SeaLevel+.05f+.05f*Mathf.Sin(time*1.1f+phase),Mathf.Cos(a)*far);boat.Rotation=new(.06f*Mathf.Sin(time*.9f+phase),time*.12f+phase,.06f*Mathf.Cos(time*.8f+phase));
            float lit=dark>=NightFrom-.1f && gone>0 ? 1 : 0,energy=Mathf.MoveToward(glow.LightEnergy,lit*(1.0f+.12f*Mathf.Sin(time*5.1f+phase*3)),dt*.7f);glow.LightEnergy=energy;paper.EmissionEnergyMultiplier=energy*1.25f;((ShaderMaterial)((MeshInstance3D)boat.GetChild(0)).MaterialOverride).SetShaderParameter("power",energy);boat.Visible=gone>0 && (lit>0 || energy>.02f);
        }
    }
    private static Shader? shine;
    private static ShaderMaterial Shine(Color colour)
    {
        shine??=new(){Code="shader_type spatial;\nrender_mode unshaded,blend_add,depth_draw_never,cull_disabled,fog_disabled;uniform vec3 tint;uniform float power=0.0;\nvoid fragment(){float d=length(UV-.5)*2.0;float w=.8+.2*sin(UV.x*60.0+TIME*2.0)*sin(UV.y*47.0-TIME*1.6);ALBEDO=tint*pow(max(0.0,1.0-d),2.2)*w*power*.55;}"};
        var m=new ShaderMaterial{Shader=shine};m.SetShaderParameter("tint",new Vector3(colour.R,colour.G,colour.B));return m;
    }
    private static Mesh? lantern,dolphin;
    private static Mesh Lantern=>GodotObject.IsInstanceValid(lantern) ? lantern! : lantern=MarbleIsle.Lathe(new[]{(.13f,0f),(.19f,.10f),(.20f,.22f),(.15f,.34f),(.07f,.36f)},10);
    // Swims along +Z: a round body, a short beak, fins and a flat fluke, dark above and light below.
    private static Mesh DolphinMesh()
    {
        if(GodotObject.IsInstanceValid(dolphin))return dolphin!;
        var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);s.SetSmoothGroup(0);
        var line=new (float Z,float R,float Y)[]{(1.16f,.012f,-.06f),(1.12f,.045f,-.06f),(.98f,.062f,-.05f),(.90f,.10f,-.025f),(.80f,.175f,0),(.62f,.235f,.015f),(.35f,.275f,.02f),(.05f,.270f,.02f),(-.28f,.215f,.01f),(-.60f,.135f,-.01f),(-.86f,.070f,-.03f),(-1.04f,.040f,-.045f),(-1.10f,.006f,-.05f)};
        var dark=new Color("4d6f8f");var light=new Color("e6eef2");const int n=18;
        Color Paint(float up)=>light.Lerp(dark,Mathf.SmoothStep(-.35f,.12f,up));
        Vector3 P(int i,int j){float a=j*Mathf.Tau/n;var l=line[i];return new(Mathf.Sin(a)*l.R*.92f,l.Y+Mathf.Cos(a)*l.R,l.Z);}
        for(int i=0;i+1<line.Length;i++)for(int j=0;j<n;j++)
            foreach(var (k,l) in new[]{(i,j),(i,j+1),(i+1,j),(i,j+1),(i+1,j+1),(i+1,j)}){s.SetColor(Paint(Mathf.Cos(l*Mathf.Tau/n)));s.AddVertex(P(k,l));}
        // Fins are thin wedges, seen from both sides.
        void Fin(Vector3 a,Vector3 b,Vector3 tip,Vector3 thick)
        {
            var mid=(a+b)*.5f;foreach(int side in new[]{-1,1}){var m=mid+thick*side;foreach(var (u,v) in new[]{(a,tip),(tip,b)}){var normal=(v-u).Cross(m-u);bool flip=normal.Dot(thick*side)>0;s.SetColor(dark);s.AddVertex(u);s.AddVertex(flip ? m : v);s.AddVertex(flip ? v : m);}}
        }
        Fin(new(0,.27f,.14f),new(0,.22f,-.22f),new(0,.53f,-.26f),Vector3.Right*.035f);
        foreach(int side in new[]{-1,1})
        {
            Fin(new(side*.20f,-.09f,.50f),new(side*.18f,-.11f,.24f),new(side*.52f,-.27f,.08f),Vector3.Up*.03f);
            Fin(new(0,-.045f,-.96f),new(0,-.045f,-1.10f),new(side*.38f,-.045f,-1.26f),Vector3.Up*.025f);
        }
        s.Index();s.GenerateNormals();return dolphin=s.Commit();
    }
}
