using System;
using Godot;
using Plan=Mori.TamagochiPastimePlan;

namespace Mori;

// A short branch of leisure: a Pet that has nothing to do blows a dandelion, turns a somersault, stands on one foot or does
// its exercises. The same branch answers the player's call once the Pet has arrived. Anything else may interrupt it.
internal sealed class TamagochiPastime
{
    private TamagochiIndividualAction? individual;private TamagochiAction? action;private Random random=new(1);private Node3D? world;private string area="";private bool bound;
    private double now,next;private float time,whole;private PastimeKind? last;private Vector3? calledTo;private double calledAt;private string caller=GameCharacters.Hero;private Dandelion? flower;private bool blown;
    internal bool Active {get;private set;}
    internal PastimeKind Kind {get;private set;}
    internal CallAnswer? Answering {get;private set;}
    internal bool Slips {get;private set;}
    internal float Seconds=>time;
    internal int Completed {get;private set;}
    internal int Answers {get;private set;}
    internal string LastReason {get;private set;}="None";
    // Checks ask for one of them; the garden never does.
    internal PastimeKind? Asked {get;set;}
    internal bool? AskedSlip {get;set;}
    internal ActivityInterruptibility Interruptibility=>ActivityInterruptibility.ShortSafe;
    internal void BindLifecycle(TamagochiIndividualAction binding)=>individual=binding;
    internal void Bind(Node3D? scene,string areaId,string stableId,double seconds)
    {
        if(!bound){int seed=7207;foreach(char c in stableId)seed=unchecked(seed*31+c);random=new(seed);bound=true;}
        if(world!=scene || area!=areaId || seconds<now-1 || seconds>now+30)next=seconds+Plan.First+Plan.Spread*random.NextDouble();
        world=scene;area=areaId;now=seconds;
    }
    // The player called and the Pet has come.
    internal void Arrived(Vector3 player,string character){calledTo=player;calledAt=now;caller=character;}
    internal bool Calls=>!Active && calledTo!=null && now-calledAt<2;
    internal bool TryAnswer(CharacterBody3D actor,Node3D art,PetState state)
    {
        if(!Calls)return false;
        var answer=Plan.Answer(state,random.NextDouble(),caller);if(!Begin(actor,art,state,"Answer the call",answer.ToString()))return false;
        Answering=answer;whole=answer switch{CallAnswer.Jump=>1.9f,CallAnswer.Twirl=>2.0f,CallAnswer.Nuzzle=>2.4f,CallAnswer.Wave=>1.8f,_=>1.7f};if(answer is CallAnswer.Jump or CallAnswer.Nuzzle)state.Mood.React(TamagochiEmotion.Happy,.3f,3,"call",20);return true;
    }
    internal bool MaybeBegin(CharacterBody3D actor,Node3D art,PetState state)
    {
        if(Active || now<next && Asked==null || state.Energy<Plan.MinimumEnergy || state.Fullness<=20)return false;
        next=now+Plan.Pause+Plan.Spread*random.NextDouble();bool wet=MeadowWeather.OverGarden && MeadowWeather.Rain>.1f;var kind=Asked ?? Plan.Choose(state,wet,last,random.NextDouble());
        if(!Begin(actor,art,state,"Pass the time",kind.ToString()))return false;
        Answering=null;Kind=kind;last=kind;Asked=null;whole=Plan.Seconds(kind);Slips=AskedSlip ?? kind==PastimeKind.Somersault && random.NextDouble()<Plan.SlipChance(state);return true;
    }
    private bool Begin(CharacterBody3D actor,Node3D art,PetState state,string why,string what)
    {
        calledTo=null;
        if(individual!=null)
        {
            var choice=new TamagochiDecision(new(why,what,TamagochiFeasibility.Routine,why,8),why);
            action=individual.Plan(nameof(TamagochiPastime),"Pastime",what,TamagochiActivity.Leisure,ActivityInterruptibility.ShortSafe,why,(result,reason)=>Cancel(art,reason,result),choice,replaceWander:true);
            if(action==null){next=now+5;return false;}
            if(!individual.Confirm(action,TamagochiActionPhase.Executing)){individual.End(action,TamagochiActionOutcome.StartFailed,"Refused");action=null;next=now+5;return false;}
        }
        Active=true;time=0;blown=false;return true;
    }
    internal void Step(CharacterBody3D actor,Node3D art,PetState state,TamagochiMotion motion,float dt,Vector3? player)
    {
        if(!Active)return;float before=time;time+=dt;
        if(motion.Airborne || motion.IsSwimmingAt(actor)){Cancel(art,"Not on the ground",TamagochiActionOutcome.ExecutionFailed);return;}
        motion.Step(actor,Vector3.Zero,state,false,false,dt,false,out _);bool At(float t)=>before<t && time>=t;
        if(Answering is {} answer)
        {
            if(player is {} who){var way=(who-actor.Position) with{Y=0};if(way.LengthSquared()>.01f)actor.Rotation=new(0,Mathf.LerpAngle(actor.Rotation.Y,Mathf.Atan2(way.X,way.Z),1-Mathf.Exp(-9*dt)),0);ImportedTamagochi.Attend(art,this,who+Vector3.Up*1.1f,60,action:action);}
            var gesture=answer switch{CallAnswer.Jump=>TamagochiFindGesture.Cheer,CallAnswer.Twirl=>TamagochiFindGesture.Twirl,CallAnswer.Wave=>TamagochiFindGesture.Wave,CallAnswer.Nuzzle=>TamagochiFindGesture.Hug,CallAnswer.LookUp=>TamagochiFindGesture.Smile,_=>TamagochiFindGesture.Shrug};
            ImportedTamagochi.FindPose(art,this,gesture,time,whole,action);if(At(.25f) && answer is not (CallAnswer.Shrug or CallAnswer.LookUp))TamagochiSounds.Play(art,answer==CallAnswer.Nuzzle ? "coo" : "cheer");
        }
        else
        {
            ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);TamagochiPastimePose.Apply(art,this,Kind,Slips,time);state.EnjoyPlay(dt*.35f,"pastime");
            switch(Kind)
            {
                case PastimeKind.Dandelion:
                    if(At(1.0f)){flower=new Dandelion();actor.GetParent().AddChild(flower);}
                    if(flower is {} held && GodotObject.IsInstanceValid(held))held.Hold(TamagochiPastimePose.PawPoint(art)+Vector3.Down*.008f,art.GlobalBasis.Orthonormalized(),blown);
                    if(!blown && time>=TamagochiPastimePose.Blow){blown=true;TamagochiSounds.Play(art,"breath");if(flower!=null)Dandelion.Scatter(actor.GetParent<Node3D>(),TamagochiPastimePose.PawPoint(art)+Vector3.Up*.055f,art.GlobalBasis.Z.Normalized());}
                    if(At(4.4f))TamagochiSounds.Play(art,"coo");if(At(5.0f))Drop();break;
                case PastimeKind.Somersault:if(At(.55f))TamagochiSounds.Play(art,"huff");if(At(Slips ? 2.1f : 2.9f))TamagochiSounds.Play(art,Slips ? "yelp" : "cheer");break;
                case PastimeKind.Balance:if(At(4.6f))TamagochiSounds.Play(art,"cheer");break;
                default:if(At(1.0f) || At(2.6f) || At(4.2f))TamagochiSounds.Play(art,"huff");if(At(6.2f))TamagochiSounds.Play(art,"cheer");break;
            }
        }
        if(time<whole)return;
        LastReason="Succeeded";if(Answering!=null)Answers++;else Completed++;End(art,TamagochiActionOutcome.Success,"Done");
    }
    private void Drop(){if(flower!=null && GodotObject.IsInstanceValid(flower))flower.QueueFree();flower=null;}
    internal void Cancel(Node3D art,string reason="Interrupted",TamagochiActionOutcome result=TamagochiActionOutcome.Cancelled){if(!Active){calledTo=null;return;}LastReason=reason;End(art,result,reason);}
    private void End(Node3D art,TamagochiActionOutcome result,string reason)
    {
        Active=false;Answering=null;Drop();
        if(GodotObject.IsInstanceValid(art)){ImportedTamagochi.EndFindPose(art,this);ImportedTamagochi.ReleaseAttention(art,this);ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);}
        var done=action;action=null;individual?.End(done,result,reason);
    }
}

// The ball of down on its stalk, and what remains of it on the wind.
internal partial class Dandelion : Node3D
{
    private Node3D ball=null!;private static Mesh? fluff;private static StandardMaterial3D? white,green,brown;
    private static Mesh Fluff()
    {
        if(fluff!=null)return fluff;var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);var random=new RandomNumberGenerator{Seed=41};
        for(int i=0;i<70;i++)
        {
            float y=1-2*(i+.5f)/70,a=i*2.399f,r=Mathf.Sqrt(1-y*y);var way=new Vector3(r*Mathf.Cos(a),y,r*Mathf.Sin(a));var side=way.Cross(Mathf.Abs(y)>.9f ? Vector3.Right : Vector3.Up).Normalized();var up=way.Cross(side);float far=random.RandfRange(.027f,.033f);
            foreach(var (u,v) in new[]{(side,up),(up,-side)}){var c=way*far;s.AddVertex(way*.006f);s.AddVertex(c+u*.0052f);s.AddVertex(c-u*.0052f);}
        }
        s.GenerateNormals();return fluff=s.Commit();
    }
    private static StandardMaterial3D White()=>white??=new(){AlbedoColor=new("fbfaf2"),Roughness=1,CullMode=BaseMaterial3D.CullModeEnum.Disabled,EmissionEnabled=true,Emission=new("d9d7cc"),EmissionEnergyMultiplier=.25f};
    public override void _Ready()
    {
        green??=GardenArt.Material(new("6fa050"));brown??=GardenArt.Material(new("8a7550"));AddChild(new MeshInstance3D{Mesh=new CylinderMesh{TopRadius=.0035f,BottomRadius=.0045f,Height=.10f,RadialSegments=6},Position=new(0,.02f,0),MaterialOverride=green});
        AddChild(new MeshInstance3D{Mesh=new SphereMesh{Radius=.0085f,Height=.017f,RadialSegments=8,Rings=4},Position=new(0,.072f,0),MaterialOverride=brown});ball=new MeshInstance3D{Mesh=Fluff(),Position=new(0,.074f,0),MaterialOverride=White()};AddChild(ball);
    }
    internal void Hold(Vector3 at,Basis basis,bool bare){GlobalTransform=new(basis,at);if(bare)ball.Visible=false;}
    internal static void Scatter(Node3D world,Vector3 at,Vector3 way)
    {
        var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);for(int i=0;i<5;i++){float a=i*Mathf.Tau/5;var d=new Vector3(Mathf.Cos(a),.55f,Mathf.Sin(a))*.011f;var side=new Vector3(-Mathf.Sin(a),0,Mathf.Cos(a))*.0035f;s.AddVertex(Vector3.Zero);s.AddVertex(d+side);s.AddVertex(d-side);}
        foreach(var x in new[]{Vector3.Right,Vector3.Back}){s.AddVertex(Vector3.Zero);s.AddVertex(Vector3.Down*.014f+x*.0009f);s.AddVertex(Vector3.Down*.014f-x*.0009f);}s.GenerateNormals();
        var wind=MeadowWind.Along*(.18f+.5f*MeadowWind.Breeze);var seeds=new CpuParticles3D{Mesh=s.Commit(),MaterialOverride=White(),Amount=36,OneShot=true,Explosiveness=.82f,Lifetime=5.5f,EmissionShape=CpuParticles3D.EmissionShapeEnum.Sphere,EmissionSphereRadius=.026f,
            Direction=way+Vector3.Up*.25f,Spread=26,InitialVelocityMin=.30f,InitialVelocityMax=.85f,DampingMin=.35f,DampingMax=.6f,Gravity=new(wind.X*.20f,.055f,wind.Z*.20f),AngularVelocityMin=-30,AngularVelocityMax=30,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
        var fade=new Curve();fade.AddPoint(new(0,1));fade.AddPoint(new(.75f,1));fade.AddPoint(new(1,0));seeds.ScaleAmountCurve=fade;world.AddChild(seeds);seeds.GlobalPosition=at;seeds.Emitting=true;world.GetTree().CreateTimer(6.2).Timeout+=()=>{if(IsInstanceValid(seeds))seeds.QueueFree();};
    }
}
