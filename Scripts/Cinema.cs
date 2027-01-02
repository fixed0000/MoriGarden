using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// One take: the camera goes from one place to another while looking from one point to another.
// With a subject both are counted from where the subject stands at that moment.
internal readonly record struct CinemaShot(Vector3 From,Vector3 Look,Vector3 To,Vector3 ToLook,float Seconds,float Fov=50,Node3D? Subject=null);

// A scene that is played by actors. It has one clock for everything: the bodies, the camera, the words and the sounds.
internal interface ICinemaStage
{
    bool Over { get; }
    // The camera at this moment of the clock.
    (Transform3D Eye,float Fov) Lens { get; }
    (string Words,float Clear) Spoken { get; }
    // The scene is over or has been left: in both cases the world is put into the same state. Called once.
    void Finish(bool skipped);
}

// Short scenes: two dark bars, a title, a few takes one after another, and back to the player's own camera.
// Any key or click ends a scene. The world goes on meanwhile; only the player waits.
internal sealed partial class Cinema : CanvasLayer
{
    private const float Bar=78,OpenSeconds=.55f,BackSeconds=.85f,CutSeconds=.16f;
    private readonly Camera3D lens=new() { Name="CinemaCamera" };
    private readonly ColorRect top=new() { Color=new("10201d") },bottom=new() { Color=new("10201d") },veil=new() { Color=new(.06f,.12f,.11f,0) };
    private Control root=null!;
    private Label title=null!,line=null!,hint=null!,spoken=null!;
    private ICinemaStage? stage;private float leaving=-1,returnSeconds=BackSeconds;
    // A played scene ends with Esc only: the player may still hold the key he walked with.
    internal bool EscapeOnly=>stage!=null;
    // The camera is already on its way back to the player: he may walk again.
    internal bool HandsBack=>Active && back>=0 && stage!=null;
    internal string SpokenWords=>spoken.Text;
    private IReadOnlyList<CinemaShot> shots=Array.Empty<CinemaShot>();
    private Camera3D? home;
    private Action? done;
    private float age,back=-1,whole;private int at=-1;private bool returns;
    private Transform3D last;
    internal bool Active {get;private set;}
    internal int Shot=>at;
    internal float Age=>age;
    internal float Seconds=>whole;
    internal string Title=>title.Text;
    internal Camera3D Lens=>lens;

    public override void _Ready()
    {
        Layer=11;Visible=false;AddChild(lens);
        root=new Control { MouseFilter=Control.MouseFilterEnum.Stop };AddChild(root);root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.GuiInput+=e=>{if(stage==null && e is InputEventMouseButton { Pressed:true })Skip();};
        foreach(var box in new[]{veil,top,bottom}){box.MouseFilter=Control.MouseFilterEnum.Ignore;root.AddChild(box);}
        veil.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        Label Text(int size,Color color)
        {
            var label=new Label { MouseFilter=Control.MouseFilterEnum.Ignore };label.AddThemeFontSizeOverride("font_size",size);label.AddThemeColorOverride("font_color",color);
            label.AddThemeColorOverride("font_shadow_color",new(.03f,.09f,.08f,.75f));label.AddThemeConstantOverride("shadow_offset_y",2);label.AddThemeConstantOverride("shadow_outline_size",6);root.AddChild(label);return label;
        }
        title=Text(40,GameMenu.Cream);line=Text(19,new("f1e6c6"));hint=Text(14,new(GameMenu.Cream,.62f));hint.Text="Any key  Skip";hint.HorizontalAlignment=HorizontalAlignment.Right;
        spoken=Text(27,new("f6f1e2"));spoken.HorizontalAlignment=HorizontalAlignment.Center;
    }

    internal void Play(Camera3D from,IEnumerable<CinemaShot> takes,string name,string words,Action? after=null,bool goBack=true)
    {
        if(Active)Close();stage=null;spoken.Text="";hint.Text="Any key  Skip";returnSeconds=BackSeconds;
        shots=takes.ToArray();if(shots.Count==0){after?.Invoke();return;}
        home=from;done=after;returns=goBack;title.Text=name;line.Text=words;age=0;back=-1;at=-1;whole=shots.Sum(s=>s.Seconds);Active=true;Visible=true;
        lens.Near=from.Near;lens.Far=from.Far;lens.CullMask=from.CullMask;lens.Environment=from.Environment;lens.Attributes=from.Attributes;last=from.GlobalTransform;lens.Fov=from.Fov;
        Place(0);Layout();lens.MakeCurrent();
    }
    internal void Direct(Camera3D from,ICinemaStage play,float homeward=1.25f)
    {
        if(Active)Close();
        stage=play;leaving=-1;returnSeconds=homeward;shots=Array.Empty<CinemaShot>();home=from;done=null;returns=true;title.Text=line.Text="";spoken.Text="";hint.Text="Esc   Skip";age=0;back=-1;at=-1;whole=0;Active=true;Visible=true;
        lens.Near=.05f;lens.Far=from.Far;lens.CullMask=from.CullMask;lens.Environment=from.Environment;lens.Attributes=from.Attributes;last=from.GlobalTransform;lens.GlobalTransform=last;lens.Fov=from.Fov;veil.Color=new(veil.Color,0);Layout();lens.MakeCurrent();
    }
    internal void Skip()
    {
        if(!Active || back>=0)return;
        if(stage!=null){if(leaving<0)leaving=0;return;}
        if(returns)back=0;else Close();
    }
    internal void Close()
    {
        if(!Active)return;Active=false;Visible=false;shots=Array.Empty<CinemaShot>();
        if(stage is {} left){stage=null;spoken.Text="";if(back<0)left.Finish(true);}
        if(home!=null && IsInstanceValid(home))home.MakeCurrent();var next=done;done=null;home=null;next?.Invoke();
    }
    internal void Advance(float dt)
    {
        if(!Active)return;
        if(home==null || !IsInstanceValid(home)){Active=false;Visible=false;stage=null;return;}
        if(stage!=null && back<0){Play(dt);return;}
        if(back>=0)
        {
            back+=dt;float k=Mathf.SmoothStep(0,1,back/returnSeconds);var end=home.GlobalTransform;
            // Far away the camera does not fly through the hills, the picture closes and opens again.
            if(last.Origin.DistanceTo(end.Origin)<26){lens.GlobalTransform=new(new Basis(last.Basis.GetRotationQuaternion().Slerp(end.Basis.GetRotationQuaternion(),k)),last.Origin.Lerp(end.Origin,k));lens.Fov=Mathf.Lerp(lens.Fov,home.Fov,k);veil.Color=new(veil.Color,0);}
            else {veil.Color=new(veil.Color,1-Mathf.Abs(2*k-1));if(k>=.5f){lens.GlobalTransform=end;lens.Fov=home.Fov;}}
            Layout();if(back>=returnSeconds)Close();return;
        }
        age+=dt;if(age>=whole){if(returns){back=0;Advance(0);}else Close();return;}
        Place(dt);Layout();
    }
    // A played scene: the stage says where the camera is. Esc closes the picture, and it opens again in the game.
    private void Play(float dt)
    {
        age+=dt;const float shut=.28f;
        if(leaving>=0)
        {
            bool before=leaving<shut;leaving+=dt;veil.Color=new(veil.Color,leaving<shut ? leaving/shut : 1-Mathf.Clamp((leaving-shut-.12f)/.45f,0,1));spoken.Modulate=new(1,1,1,0);
            if(before && leaving>=shut){var left=stage!;left.Finish(true);home!.MakeCurrent();age=-10;}
            if(leaving>=shut+.57f){stage=null;Active=Visible=false;home=null;veil.Color=new(veil.Color,0);spoken.Text="";}
            Layout();return;
        }
        var (eye,fov)=stage!.Lens;lens.GlobalTransform=eye;lens.Fov=fov;last=eye;var (words,clear)=stage.Spoken;if(spoken.Text!=words)spoken.Text=words;spoken.Modulate=new(1,1,1,clear);
        if(stage.Over){stage.Finish(false);back=0;spoken.Text="";}
        Layout();
    }
    private void Place(float dt)
    {
        float start=0;int index=0;while(index<shots.Count-1 && age>=start+shots[index].Seconds)start+=shots[index++].Seconds;at=index;
        var shot=shots[index];float left=age-start,k=Mathf.Clamp(left/shot.Seconds,0,1);k=k*k*(3-2*k)*.45f+k*.55f; // soft at both ends, never still
        var origin=shot.Subject!=null && IsInstanceValid(shot.Subject) && shot.Subject.IsInsideTree() ? shot.Subject.GlobalPosition : Vector3.Zero;
        Vector3 look=origin+shot.Look.Lerp(shot.ToLook,k),eye=origin+shot.From.Lerp(shot.To,k);
        if(shot.Subject!=null && dt>0 && at==index && last.Origin.DistanceTo(eye)<1.5f)eye=last.Origin.Lerp(eye,1-Mathf.Exp(-7*dt));
        if(shot.Subject!=null)
        {
            // Beside a Pet there may be a wall or a trunk: the camera stays on this side of it.
            var hit=lens.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(look+Vector3.Up*.12f,eye,1));
            if(hit.Count>0){var wall=hit["position"].AsVector3();if(wall.DistanceTo(look)>.4f)eye=look.Lerp(wall,.88f);}
        }
        lens.GlobalPosition=eye;if(eye.DistanceSquaredTo(look)>.001f)lens.LookAt(look);lens.Fov=shot.Fov;last=lens.GlobalTransform;
        // A soft blink between two takes, not at the beginning: there the game's own fade ends.
        float edge=index>0 ? left : 1,tail=index<shots.Count-1 ? shot.Seconds-left : 1;veil.Color=new(veil.Color,1-Mathf.Clamp(Mathf.Min(edge,tail)/CutSeconds,0,1));
    }
    private void Layout()
    {
        var size=root.GetViewportRect().Size;float open=Mathf.SmoothStep(0,1,age/OpenSeconds);if(back>=0)open*=1-Mathf.SmoothStep(0,1,back/returnSeconds);
        top.Position=new(0,(open-1)*Bar);top.Size=new(size.X,Bar);bottom.Position=new(0,size.Y-Bar*open);bottom.Size=new(size.X,Bar);
        float words=Mathf.SmoothStep(.35f,1.1f,age)*open,shift=(1-Mathf.SmoothStep(.35f,1.3f,age))*18;
        title.Position=new(56,size.Y-Bar-104+shift);line.Position=new(58,size.Y-Bar-48+shift*1.5f);title.Modulate=line.Modulate=new(1,1,1,words);
        spoken.Size=new(size.X,40);spoken.Position=new(0,size.Y-Bar+18);
        hint.Size=new(300,24);hint.Position=new(size.X-332,size.Y-Bar*open+28);hint.Modulate=new(1,1,1,open);
    }

    // Light bursting out of a shell or a cocoon.
    internal static void Burst(Node3D world,Vector3 at,Color color,int amount=46)
    {
        var glow=new StandardMaterial3D { ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,Transparency=BaseMaterial3D.TransparencyEnum.Alpha,VertexColorUseAsAlbedo=true,BillboardMode=BaseMaterial3D.BillboardModeEnum.Particles,CullMode=BaseMaterial3D.CullModeEnum.Disabled };
        var round=new Gradient();round.SetColor(0,Colors.White);round.SetColor(1,new(1,1,1,0));round.SetOffset(0,.25f);round.SetOffset(1,.95f);
        glow.AlbedoTexture=new GradientTexture2D { Gradient=round,Width=32,Height=32,Fill=GradientTexture2D.FillEnum.Radial,FillFrom=new(.5f,.5f),FillTo=new(1,.5f) };
        var fade=new Gradient();fade.SetColor(0,color.Lightened(.35f));fade.SetColor(1,new(color,0));var small=new Curve();small.AddPoint(new(0,.4f));small.AddPoint(new(.15f,1));small.AddPoint(new(1,.1f));
        var burst=new CpuParticles3D { Name="LightBurst",Amount=amount,OneShot=true,Explosiveness=.86f,Lifetime=1.7f,Mesh=new QuadMesh { Size=new(.055f,.055f) },MaterialOverride=glow,EmissionShape=CpuParticles3D.EmissionShapeEnum.Sphere,EmissionSphereRadius=.16f,
            Direction=Vector3.Up,Spread=78,InitialVelocityMin=.5f,InitialVelocityMax=1.5f,Gravity=new(0,-.55f,0),DampingMin=.5f,DampingMax=1.1f,ColorRamp=fade,ScaleAmountCurve=small,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
        world.AddChild(burst);burst.GlobalPosition=at;burst.Emitting=true;burst.Finished+=burst.QueueFree;
    }
}
