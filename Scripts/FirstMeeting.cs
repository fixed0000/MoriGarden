using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// What the first meeting needs from the game around it.
internal interface IFirstMeetingHost
{
    CharacterBody3D Hero { get; }
    AvatarWalk? Walk { get; }
    ThirdPersonCamera Eye { get; }
    void MoveHero(float dt,Vector3 direction);
    void PlaceHero(Vector3 at,float yaw);
    void Direct(ICinemaStage stage);
    void Keep();
    void Say(string words,float seconds);
}

// The first meeting of the hero with a wild Pet in the court of the Flooded Station, and the run after it to the shore.
// One episode with one Pet and one clock: looking round (Explore), the scene, following, and the end.
internal sealed partial class FirstMeeting
{
    // The stone emblem in the court is the middle of the stage; the hero comes from +X.
    internal static readonly Vector3 Emblem=new(-32.2f,0,-52);
    internal const string StoryGroup="StoryPet";
    internal const float Notice=5.2f,Facing=-Mathf.Pi/2;
    private readonly IFirstMeetingHost host;private readonly Node3D world;private readonly Frame frame;
    internal FirstMeetingState State { get; }
    internal ExpeditionCompanion Pet { get; }
    internal Node3D Root { get; }
    internal bool Playing=>stage!=null;
    private Stage? stage;
    private float age,phase,ground,squash,open,rise;private OmniLight3D? own;
    private Vector2 head;
    private CharacterBody3D Body=>Pet.Body;
    internal Node3D Art=>Pet.Art;

    internal FirstMeeting(Node3D world,IFirstMeetingHost host,FirstMeetingState state)
    {
        this.world=world;this.host=host;State=state;State.Validate();Root=new Node3D{Name="FirstMeeting"};world.AddChild(Root);
        var look=new TamagochiEditorLook("Default",false,false,"Chaos","Fly","Neutral").Sitter();look.Name="";
        // Grown up in the wild: it runs on its feet, and its wings have been used a great deal.
        foreach(var (ability,level,points) in new[]{("Fly",32,1700),("Run",12,520),("Swim",3,90),("Power",3,90)}){var stat=look.Stat(ability);stat.Level=level;stat.Points=points;}
        look.Specialization="Fly";look.SettleLook();
        Pet=new ExpeditionCompanion(Root,new(State.PetId,"Default",look),Seat,0);frame=new(this);
        Body.AddToGroup(StoryGroup);Body.PhysicsInterpolationMode=Node.PhysicsInterpolationModeEnum.On;foreach(var sign in Body.FindChildren("*","",true,false).OfType<ProximitySign>()){sign.Suppressed=true;sign.Visible=false;}
        BuildSounds();Restore();
    }
    internal void Close(){if(Root.IsInsideTree() || GodotObject.IsInstanceValid(Root))Root.QueueFree();}
    // Everybody stands where the kept state says.
    private void Restore()
    {
        stage=null;age=0;speed=0;squash=0;
        if(State.Phase==FirstMeetingPhase.Explore){leg=0;along=0;Put(Seat,Facing);return;}
        leg=State.Perch;along=Legs[leg].Way.Length;mode=Mode.Wait;waited=0;var (at,to)=Stands[leg];
        var end=Legs[leg].Way.Point(along);Put(end with{Y=Floor(end)},Mathf.Atan2(at.X-end.X,at.Z-end.Z));
        host.PlaceHero(at,Mathf.Atan2(to.X-at.X,to.Z-at.Z));
    }
    private void Put(Vector3 at,float yaw){Body.Position=at;Body.Rotation=new(0,yaw,0);ground=at.Y;Body.ResetPhysicsInterpolation();}

    internal void Step(float dt)
    {
        age+=dt;
        if(stage!=null)stage.Advance(dt);
        else if(State.Phase==FirstMeetingPhase.Explore && Near())Begin();
        Pet.AdvanceInCamp(dt,frame);HearHero();Air(dt);
    }
    private bool Near()
    {
        var at=host.Hero.Position;var off=(at-Emblem) with{Y=0};return off.Length()<Notice && MathF.Abs(at.Y)<.5f && at.X<-26.4f;
    }
    internal void Begin()
    {
        if(stage!=null || State.Phase!=FirstMeetingPhase.Explore)return;stage=new(this);Shine(true);host.Direct(stage);
    }
    // The court lies half in the shade: for the scene the eye opens wider, and light from the sunny wall reaches the faces.
    private OmniLight3D? glow;
    private void Shine(bool on)
    {
        if(Root.GetParent()?.FindChild("ArrivalAir",true,false) is ArrivalAir air)air.Lift=on ? 1.8f : 1;if(!on){if(glow is {} old){glow=null;var fade=old.CreateTween();fade.TweenProperty(old,"light_energy",0f,.8f);fade.TweenCallback(Callable.From(old.QueueFree));}return;}
        glow=new OmniLight3D{Name="SceneGlow",Position=Emblem+new Vector3(.6f,2.3f,3.2f),OmniRange=10,OmniAttenuation=.7f,LightColor=new("ffedc9"),LightEnergy=0,LightSpecular=.25f,ShadowEnabled=false};Root.AddChild(glow);glow.CreateTween().TweenProperty(glow,"light_energy",1.1f,1.6f);
    }
    // The same end for who has watched and for who has pressed Esc.
    private void AfterScene(bool skipped)
    {
        if(stage==null)return;stage=null;Shine(false);host.Walk?.EndAct();State.Phase=FirstMeetingPhase.Following;State.Perch=0;
        leg=1;along=Stage.PetAtEnd;speed=Stage.PetPace;mode=Mode.Go;waited=0;
        if(skipped){host.PlaceHero(Stage.HeroAtEnd,-Facing);var at=Legs[1].Way.Point(along);var way=Legs[1].Way.Direction(along);Put(at,Mathf.Atan2(way.X,way.Z));Body.Position=at;}
        host.Eye.Yaw=Facing;host.Eye.Pitch=.17f;host.Eye.Follow(host.Hero.Position,0,true);host.Keep();host.Say("Follow it!",3.2f);
    }

    // ---- The Pet's own frame ----
    private void Act(float dt)
    {
        // A wild one shows its mood with its body, not with the sign over the head.
        if(Art.GetNodeOrNull<Node3D>(NodeNames.MoodOrb) is {} orb)orb.Visible=false;
        squash=Mathf.MoveToward(squash,0,dt*1.5f);
        // A little light that falls on it alone, so that it can be found in the dark halls.
        if(own==null){own=new OmniLight3D{Name="PetGlow",OmniRange=2.1f,OmniAttenuation=.8f,LightColor=new("fff0d8"),LightEnergy=0,LightSpecular=0,ShadowEnabled=false,LightCullMask=1u<<18};Root.AddChild(own);foreach(var part in Art.FindChildren("*","VisualInstance3D",true,false).OfType<VisualInstance3D>())part.Layers|=1u<<18;}
        bool indoors=Body.Position.X<20.5f;own.LightEnergy=Mathf.MoveToward(own.LightEnergy,State.Phase==FirstMeetingPhase.Explore && stage is not {T:>Stage.Dash+1.4f} ? 0 : indoors ? 1.0f : .7f,dt*.9f);own.Position=Body.Position+new Vector3(0,.95f,0)+(host.Hero.Position-Body.Position with{Y=host.Hero.Position.Y}).Normalized()*.75f;
        // The wings lie small on the back and open before the jump.
        bool opens=Flying || stage==null && mode==Mode.Go && State.Phase==FirstMeetingPhase.Following && Legs[leg].ToEdge(along,true)<.7f || stage is {T:>Stage.Dash+.75f} && leg==0 && along<Legs[0].Way.Length-.1f || stage is {T:>42.4f and <42.85f};
        open=Mathf.MoveToward(open,opens ? 1 : 0,dt*(opens ? 6 : 2.6f));ImportedTamagochi.OpenWings(Art,1.9f*Mathf.SmoothStep(0,1,open));
        if(stage!=null)stage.ActPet(dt);
        else if(State.Phase==FirstMeetingPhase.Explore)AtTheEmblem(dt);
        else Follow(dt);
        phase+=dt;
    }
    private static Vector3 Seat=>Emblem+new Vector3(.28f,0,.04f);
    // Alone in the court: it taps at the golden heart of the emblem, listens, and taps again.
    private void AtTheEmblem(float dt)
    {
        Body.Position=Seat;Body.Rotation=new(0,Facing,0);ImportedTamagochi.ActPose(Art,Busy(age),GemTip,Tap(age));ImportedTamagochi.Express(Art,this,TamagochiExpression.Curious,.3f);
    }
    private static Vector3 GemTip=>Emblem+new Vector3(.02f,.06f,.02f);
    private static float Tap(float t){float k=Mathf.PosMod(t,2.6f);return k<1.5f ? Mathf.SmoothStep(0,.25f,k)*(1-Mathf.SmoothStep(1.2f,1.5f,k))*(.78f+.22f*Mathf.Cos(k*13)) : 0;}
    private static PetPose Busy(float t)
    {
        float k=Mathf.PosMod(t,2.6f),low=Mathf.SmoothStep(0,.3f,k)*(1-Mathf.SmoothStep(1.3f,1.7f,k));
        return new(){Turn=new(4+20*low,0,2.5f*Mathf.Sin(t*1.1f)),Head=new(14*low-4,14*Mathf.Sin(t*.8f)*(1-low),9*Mathf.Sin(t*.55f)),PawL=new(-10*low,0,-14),PawR=new(-10*low,0,14),Wings=4*Mathf.Sin(t*1.7f),Squash=.015f*Mathf.Sin(t*3)};
    }
    // The head turned to a place in the world, on top of the written pose; X down, Y to the left.
    private Vector3 Toward(Vector3 at,float dt,float quick=9)
    {
        var local=Body.ToLocal(at)-Vector3.Up*.30f;var want=new Vector2(Mathf.Clamp(-Mathf.Atan2(local.Y,new Vector2(local.X,local.Z).Length()),-.62f,.5f),Mathf.Clamp(Mathf.Atan2(local.X,local.Z),-1.05f,1.05f));
        head=head.Lerp(want,1-Mathf.Exp(-quick*dt));return new(Mathf.RadToDeg(head.X),Mathf.RadToDeg(head.Y),0);
    }
    private void TurnTo(Vector3 at,float step){var d=at-Body.Position;if(new Vector2(d.X,d.Z).LengthSquared()>.01f)Body.Rotation=new(0,Mathf.RotateToward(Body.Rotation.Y,Mathf.Atan2(d.X,d.Z),step),0);}
    private Vector3 HeroFace=>host.Walk?.EyesPoint ?? host.Hero.Position+Vector3.Up*1.25f;

    // The height of the floor under a place. Water counts as no floor: a wild Pet does not wade.
    private float Floor(Vector3 at)
    {
        using var ray=PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.55f,at+Vector3.Down*1.4f,1);var hit=Body.GetWorld3D().DirectSpaceState.IntersectRay(ray);return hit.Count>0 ? hit["position"].AsVector3().Y : at.Y;
    }

    // The frame of the shared core: the episode is the action, nothing is chosen freely meanwhile.
    private sealed class Frame(FirstMeeting show) : ITamagochiFrameEnvironment
    {
        public void ValidateRestSupport(){}
        public void AdvanceActivityTime(float dt){}
        public bool PoseSupported=>true;
        public bool InWater=>false;
        public void RouteInterrupted(string reason){}
        public void CallEnded(){}
        public bool TraverseWater(float dt)=>false;
        public bool StepPlayerCare(float dt,out bool changed){changed=false;return false;}
        public bool StepCurrentAction(float dt,bool mayChoose)=>false;
        public ITamagochiDecisionSource? Decisions=>null;
        public object? ThoughtOwner=>null;
        public void FaceThought(float dt){}
        public void ThoughtInterrupted(){}
        public Vector3 PlayerPosition=>show.host.Hero.Position;
        public bool Rehearsed=>true;
        public bool Execute(float dt,bool inWater,bool called,ref bool usingGroundRoute){show.Act(dt);return false;}
    }
}
