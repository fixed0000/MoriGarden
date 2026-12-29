using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// On a clear night a star falls now and then. The Pets look after it: a lively one jumps to catch it, another shuts its
// eyes and makes a wish.
internal sealed class MeadowStars : MeadowPlay
{
    internal const float Far=190,Lasts=1.35f;
    private readonly Dictionary<string,float> readyAt=new(StringComparer.Ordinal);
    private readonly HashSet<string> told=new(StringComparer.Ordinal);
    private FallingStar? star;
    private float clock,next;
    internal int Fallen { get; private set; }
    internal int Wishes { get; private set; }
    internal int Jumps { get; private set; }
    internal bool Falling=>star!=null;
    // Where the star is, seen from the middle of the team.
    internal Vector3 Head { get; private set; }
    internal MeadowStars(Node3D world,ExpeditionNavigation nav,IReadOnlyList<ExpeditionCompanion> team,DiscoverySystem finds,int seed):base(world,nav,team,finds,seed){room=9;next=Pause();}
    private float Pause()=>35+55*(float)random.NextDouble();
    internal static bool Clear=>MeadowNight.Dark>.8f && MeadowWeather.Rain<.05f && MeadowWeather.Cloud<.55f;
    // A quiet dreamer wishes, a lively one jumps.
    internal static bool Dreams(string id,PetState pet)
    { var t=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);return .5f*(TamagochiCreativeSkills.Individual(id,"taste/stars")*2-1)-.8f*t.Energetic>-.05f; }

    // Falls in front of the camera, so that the player can see it as well.
    internal bool Fall(Vector3 middle,Vector3 looking)
    {
        if(nav.Area!=WorldCatalog.Meadow || star!=null)return false;
        looking.Y=0;looking=looking.LengthSquared()<.01f ? Vector3.Forward : looking.Normalized();
        float side=random.Next(2)==0 ? 1 : -1;var from=looking.Rotated(Vector3.Up,side*(.12f+.3f*(float)random.NextDouble()));var to=from.Rotated(Vector3.Up,-side*(.30f+.12f*(float)random.NextDouble()));
        float high=.46f+.12f*(float)random.NextDouble();
        centre=middle;star=new(middle+(from+Vector3.Up*high).Normalized()*Far,middle+(to+Vector3.Up*(high-.20f)).Normalized()*Far);Head=star.From;world.AddChild(star);Fallen++;return true;
    }
    internal void Step(float dt,Vector3 middle,bool calm)
    {
        if(nav.Area!=WorldCatalog.Meadow)return;
        centre=middle;clock+=dt;
        if(star!=null)
        {
            star.Time+=dt;Head=star.At(star.Time/Lasts);star.Draw();
            if(star.Time is >.18f && calm && Enabled)foreach(var pet in team)
            {
                string id=pet.Pet.Id;if(clock<readyAt.GetValueOrDefault(id) || !Free(pet,20))continue;
                readyAt[id]=clock+40;var runner=Begin(pet,"looking at a falling star","LookUp","sky","A falling star","A star fell from the sky");
                runner.Stage=Stage.LookUp;runner.Time=-.35f*(float)random.NextDouble();runner.Lucky=Dreams(id,pet.Pet.State);runner.Spot=star.To;
            }
            if(star.Time>Lasts+.5f){star.QueueFree();star=null;}
        }
        else if(!Clear)next=Mathf.Max(next,8);
        else if(Enabled && (next-=dt)<=0){next=Pause();Fall(middle,world.GetViewport()?.GetCamera3D() is {} eye ? -eye.GlobalBasis.Z : Vector3.Forward);}
        foreach(var runner in runners.ToArray())Play(runner,dt);
        runners.RemoveAll(r=>r.Dropped);
    }
    private void Play(Runner runner,float dt)
    {
        var pet=runner.Pet;var state=pet.Pet.State;
        if(runner.Dropped || Broken(runner,room+4,"The player has gone on"))return;
        runner.Time+=dt;pet.HoldSocial(6);float t=runner.Time;if(t<0)return;
        switch(runner.Stage)
        {
            case Stage.LookUp:
                pet.Face(star!=null ? Head : runner.Spot,dt*3.4f);Show(runner,TamagochiFindGesture.Gaze,t,2.7f,dt);if(t is >.3f and <.4f)Idea(runner,"!",true);
                if(t<2.7f)break;
                Idea(runner,null);Enter(runner,runner.Lucky ? Stage.Tell : Stage.Leap);break;
            case Stage.Tell: // Shuts its eyes. What does it wish for? It does not say.
                Show(runner,TamagochiFindGesture.Hug,t,3.0f,dt);if(t<3.0f)break;
                Wishes++;Remember(pet,"star-wish","Made a wish on a falling star.",.75f,.55f,6,"Made a wish",TamagochiFindFeeling.Loves);Finish(runner,"Made a wish",1);break;
            case Stage.Leap: // It fell just over there!
                pet.Face(runner.Spot,dt*2);
                if(runner.Turn<2){Show(runner,TamagochiFindGesture.Leap,t,1.0f,dt);if(t>=1.0f){runner.Turn++;Enter(runner,Stage.Leap);}break;}
                Show(runner,TamagochiFindGesture.Puzzle,t,1.8f,dt);if(t<1.8f)break;
                Jumps++;Remember(pet,"star-catch","Tried to catch a falling star.",.6f,.5f,7,"Nearly had it!",TamagochiFindFeeling.Amazed);Finish(runner,"Nearly had it",1);break;
        }
    }
    private void Remember(ExpeditionCompanion pet,string source,string text,float valence,float importance,float fun,string says,TamagochiFindFeeling feeling)
    {
        var state=pet.Pet.State;state.EnjoyPlay(fun,"stars",EventId(source,pet));state.History.Record(TamagochiMemoryKind.Pleasant,source,nav.Area,text,valence,importance);
        if(told.Add(pet.Pet.Id+"/"+source))finds.Tell(state.Name+" · "+says,feeling);
    }
    internal override void End(){base.End();if(GodotObject.IsInstanceValid(star))star!.QueueFree();star=null;}
}

// A bright head with a long thin tail, far behind the hills.
internal sealed partial class FallingStar : MeshInstance3D
{
    internal Vector3 From { get; }
    internal Vector3 To { get; }
    internal float Time;
    private readonly ImmediateMesh line=new();
    private static StandardMaterial3D? skin;
    public FallingStar():this(Vector3.Zero,Vector3.Forward){}
    internal FallingStar(Vector3 from,Vector3 to)
    {
        From=from;To=to;Name="FallingStar";Mesh=line;TopLevel=true;CastShadow=ShadowCastingSetting.Off;ExtraCullMargin=400;
        if(!GodotObject.IsInstanceValid(skin))skin=new(){ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,Transparency=BaseMaterial3D.TransparencyEnum.Alpha,BlendMode=BaseMaterial3D.BlendModeEnum.Add,CullMode=BaseMaterial3D.CullModeEnum.Disabled,VertexColorUseAsAlbedo=true,DisableFog=true,DisableReceiveShadows=true};
        MaterialOverride=skin;
    }
    internal Vector3 At(float k)=>From.Lerp(To,Mathf.Clamp(k,0,1));
    internal void Draw()
    {
        line.ClearSurfaces();float k=Time/MeadowStars.Lasts;
        // The head slows down and goes out, then the tail catches up.
        float head=1-Mathf.Pow(1-Mathf.Clamp(k,0,1),1.35f),tail=Mathf.Clamp(head-.42f*Mathf.SmoothStep(0,.25f,k)+.42f*Mathf.SmoothStep(.8f,1.35f,k),0,head);
        float light=Mathf.SmoothStep(0,.12f,k)*(1-Mathf.SmoothStep(.75f,1.3f,k));if(light<=.002f || head-tail<.002f || GetViewport()?.GetCamera3D() is not {} eye)return;
        Vector3 a=At(tail),b=At(head),way=(b-a).Normalized(),wide=way.Cross((eye.GlobalPosition-b).Normalized()).Normalized();
        line.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
        for(int i=0;i<=8;i++)
        {
            float u=i/8f;var p=a.Lerp(b,u);line.SurfaceSetColor(new Color(.72f+.28f*u,.86f+.12f*u,1,light*u*u));
            line.SurfaceAddVertex(p-wide*(.05f+.42f*u));line.SurfaceSetColor(new Color(.72f+.28f*u,.86f+.12f*u,1,light*u*u));line.SurfaceAddVertex(p+wide*(.05f+.42f*u));
        }
        line.SurfaceEnd();
        // The glow around the head.
        line.SurfaceBegin(Mesh.PrimitiveType.Triangles);var up=wide.Cross((eye.GlobalPosition-b).Normalized()).Normalized();const int parts=12;
        foreach(var (radius,power) in new[]{(2.6f,.35f),(.85f,1f)})for(int i=0;i<parts;i++)
        {
            Vector3 Rim(int n)=>b+(wide*Mathf.Cos(n*Mathf.Tau/parts)+up*Mathf.Sin(n*Mathf.Tau/parts))*radius;
            line.SurfaceSetColor(new Color(1,.98f,.9f,light*power));line.SurfaceAddVertex(b);line.SurfaceSetColor(new Color(.7f,.85f,1,0));line.SurfaceAddVertex(Rim(i));line.SurfaceSetColor(new Color(.7f,.85f,1,0));line.SurfaceAddVertex(Rim(i+1));
        }
        line.SurfaceEnd();
    }
}
