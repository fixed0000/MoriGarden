using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

public partial class GardenEgg : CharacterBody3D, IChaoLayerOwner
{
    public static readonly string[] Colors = { "White","Red","Orange","Yellow","Green","Cyan","Blue","Purple","Pink","Brown","Gray","Black" };
    public GardenEggState Data { get; init; } = null!;
    // U.8.5б: the player's hands, flight, offers, petting, call, voice and the autonomy loop live in the
    // shared interaction layer (one per Chao); the names below are the owner's views of it.
    private readonly ChaoInteractionLayer layer;
    internal ChaoInteractionLayer Layer=>layer;
    public GardenEgg(){ layer=new ChaoInteractionLayer(this); }
    public bool InFlight => layer.InFlight;
    public bool Cracked => layer.Cracked;
    public PetState? Chao => Data.Chao;
    public Node3D Art => visual;
    // U.6 FIX: the shared impact contract decides rock bumps, hard landings and throws; upset is its display timer only.
    internal ChaoImpact Impact=>layer.Impact;
    public void ShowUpset(float duration=5) => layer.ShowUpset(duration);
    public float ShakeTime => layer.ShakeTime;
    private Node3D visual = null!;
    private Label3D? nameLabel;
    // G.3B: the name sign is hidden while the exam camera looks at the Chao in the arms.
    internal void ShowNameSign(bool visible){if(nameLabel?.GetParent() is ProximitySign sign){sign.Suppressed=!visible;if(!visible)sign.Visible=false;}}
    // U.8.1: the autonomy loop and its executors live in ChaoAutonomyExecutor; the names below are the
    // owner's views of them (player interaction and checks still use them as before).
    private ChaoAutonomyExecutor autonomy=>layer.Autonomy;
    private float gait=>autonomy.GaitPhase; // read-only view (diagnostic probes read it by name)
    private ChaoInterests interests=>autonomy.Interests;
    private ChaoPillarVisit pillar=>autonomy.Perch;
    private ChaoWander wander=>autonomy.Wander;
    private ChaoSwimOuting swimOuting=>autonomy.SwimOuting;
    internal ChaoSwimOuting SwimOuting=>swimOuting;
    private ChaoWanderPause wanderPause=>autonomy.WanderPause;
    private ChaoLeisure leisure=>autonomy.Leisure;
    internal ChaoLeisure LeisureExecutor=>leisure;
    internal Vector3 WanderGoal=>autonomy.WanderGoal;
    internal ChaoMotion Motion=>layer.Motion;
    internal Node3D Visual=>visual;
    internal bool CalledByPlayer=>autonomy.Called;
    // Test hook: hand ordinary Wander a specific goal, as the regular goal picker would.
    internal void SetWanderGoal(Vector3 goal,float seconds)=>autonomy.SetWanderGoal(goal,seconds);
    internal ChaoWander Wander=>wander;
    private bool reserved=>layer.Reserved;
    private ChaoRest rest=>autonomy.Rest;
    private IslandNap islandNap=>autonomy.IslandNap;
    private FruitReaction fruitReaction=>autonomy.FruitReaction;
    internal ChaoReservations BedSpaces { set=>rest.Spaces=value; }
    internal ChaoReservations IslandSpaces { set => islandNap.Spaces=value; }
    internal void ConfuseOverOffer() => fruitReaction.Confuse();
    internal bool CanAcceptFruit => Chao!=null && fruitReaction.CanAcceptFruit(Chao);
    internal bool AnticipatesFruit => fruitReaction.AnticipatesFruit;
    internal void ClearUpset() => layer.Upset=0;
    private ChaoMotion motion=>layer.Motion;
    internal bool Distressed=>layer.Distress.Busy;
    private GardenActivityAdapter? activityAdapter;
    internal GardenActivityAdapter ActivityAdapter=>activityAdapter ??=new(this,()=>visual,interests,rest,leisure,motion,Data.Id,
        IsInsideTree() ? (GetTree().CurrentScene as GardenGame)?.ActionSession : null);
    internal void EndGardenActions()
    {
        activityAdapter?.Reset();rest.Cancel();islandNap.Cancel(visual);pillar.Cancel();
    }
    internal void CancelItemApproach(Node3D item)=>activityAdapter?.CancelTarget(item);
    internal void PrepareActivityFrame(float dt)=>layer.PrepareActivityFrame(dt);
    private bool held => layer.Held;
    internal bool IsCarried => held;
    internal GardenCourtship? Courtship { get; set; }
    internal ChaoPillarVisit Perch => pillar; // test hook: start a chosen perch directly
    private ChaoRising rising=>autonomy.Rising; // view (the twin probe reads it by name)
    private ChaoTouch touch=>autonomy.Touch;
    internal bool BeingPetted=>touch.Active;
    internal void ContinuePetting(bool held) => touch.Held=held;
    private AudioStreamPlayer3D swimSound = null!;
    // U.6: the resident's sleep is a view of the shared rest cycle (owner: its ChaoRest executor).
    public bool Asleep
    {
        get=>layer.Asleep;
        private set=>layer.Asleep=value;
    }
    internal bool SleepingView => Asleep || islandNap.IsNapping;
    // The garden loop sets its context for the duration of one garden step; a direct call outside
    // that loop (a check driving one resident) is a standalone step of its own.
    internal ChaoSimulationContext? GardenPhysiology { get; set; }
    private readonly ChaoSimulationContext standalonePhysiology=new("resident (direct)",ChaoRestContext.Garden);
    private void StepPhysiology(float dt)
    {
        if(Data.Chao is not {} state)return;
        var context=GardenPhysiology;
        if(context==null){context=standalonePhysiology;context.BeginStep();}
        state.Physiology.Step(context,dt);
    }
    public bool CanReceive => layer.CanReceive;
    internal bool CanSocialize => layer.SocialReady(false);
    internal bool CanJoinPlay => layer.SocialReady(true);
    internal void PauseForSocial()=>layer.PauseForSocial();
    public bool CanPet => layer.CanPet;

    // U.8.5б: what this owner gives the interaction layer (its node, model, state and neighbours).
    CharacterBody3D IChaoLayerOwner.Body=>this;
    Node3D IChaoLayerOwner.Art=>visual;
    PetState? IChaoLayerOwner.State=>Data.Chao;
    bool IChaoLayerOwner.Hatched=>Data.Hatched;
    string IChaoLayerOwner.Id=>Data.Id;
    string IChaoLayerOwner.Color=>Data.Color;
    private GardenGame? SceneGarden=>IsInsideTree() ? GetTree().CurrentScene as GardenGame : null;
    IChaoAutonomyLocation? IChaoLayerOwner.Location=>SceneGarden;
    GardenActivityContext? IChaoLayerOwner.ActivityContext=>SceneGarden?.ActivityContext;
    bool IChaoLayerOwner.WateringUsesBody=>SceneGarden?.GardenWateringUses(this)==true;
    Node3D IChaoLayerOwner.World=>GetParent() as Node3D ?? this;
    GardenActivityAdapter IChaoLayerOwner.Adapter=>ActivityAdapter;
    GardenActivityAdapter? IChaoLayerOwner.AdapterIfCreated=>activityAdapter;
    GardenCourtship? IChaoLayerOwner.Courtship=>Courtship;
    AudioStreamPlayer3D IChaoLayerOwner.SwimSound=>swimSound;
    ChaoAutonomyEnvironment IChaoLayerOwner.Environment=>SceneGarden?.ChaoEnvironment ?? ChaoAutonomyEnvironment.Garden;
    void IChaoLayerOwner.StepPhysiology(float dt)=>StepPhysiology(dt);
    void IChaoLayerOwner.Place(Vector3 at){ Position=at; Data.X=at.X; Data.Y=at.Y; Data.Z=at.Z; }
    void IChaoLayerOwner.Hatch()
    {
        bool was=Data.Hatched;
        Hatch();
        if (!was && Data.Hatched && IsInsideTree() && GetTree().CurrentScene is GardenGame game) game.ResidentHatched(this);
    }

    public static Color Pigment(string name) => new(name switch
    {
        "Red"=>"d8475a", "Orange"=>"f0803f", "Yellow"=>"f2b32c", "Green"=>"2f9e77",
        "Cyan"=>"78cbd4", "Blue"=>"3d62c9", "Purple"=>"7d55b8", "Pink"=>"eaa6ba",
        "Brown"=>"a37b61", "Gray"=>"a9afb0", "Black"=>"090a0c", _=>"eee5d1"
    });

    public override void _Ready()
    {
        rest.Actor=this;
        rest.ChaoId=Data.Id;
        CollisionLayer=0;
        AddToGroup("GardenChao");
        AddChild(ChaoBodyShape.For(Data.Chao,Vector3.One).Collider());
        swimSound=SwimAudio.Attach(this);
        if (Data.Hatched) MakeHatchling();
        else
        {
            visual=new Node3D(); AddChild(visual);
            DrawShell(visual,Pigment(Data.Color),new(.31f,.43f,.31f),.215f);
        }
    }

    // A check holds this body directly: one frame in the hands (physiology once, no fallback), as Advance.
    public void Hold(Vector3 at,bool shaking,float dt)=>layer.AdvanceCarriedFrame(at,shaking,dt);
    public void Release(Vector3 impulse,bool thrown)=>layer.Release(impulse,thrown);
    public void Call(Vector3 at)=>layer.Call(at);
    public void Pet(bool eatingGift=false)=>layer.Pet(eatingGift);

    public bool HasMeal => interests.HasMeal;
    internal void ContinueGivenMeal(FruitTree fruit,FruitMeal progress) => interests.ContinueGivenMeal(fruit,progress);
    public FruitTree? TakeMeal()=>layer.TakeMeal();

    public void ReserveForOffer()=>layer.ReserveForOffer();
    public void FinishOffer()=>layer.FinishOffer();
    public void EatPose(float remaining) => ImportedChao.EatPose(visual,remaining);

    // The last step of the layer (the garden tells a hard bump of any Chao).
    internal ChaoLayerStep LastStep { get; private set; }
    public bool Advance(float dt,IEnumerable<FruitTree>? fruitSlots=null,ToyCar? toy=null,Vector3? fruitCarrier=null,
        ToyCar? rattle=null,ToyCar? flute=null,WateringCan? wateringCan=null,IEnumerable<ToyCar>? extraToys=null)
    {
        var toys=extraToys ?? new[]{toy,rattle,flute}.OfType<ToyCar>();
        // A check drives this body directly: one frame of its layer (physiology once, no fallback).
        var step=LastStep=layer.Advance(dt,new(fruitSlots,toys,fruitCarrier,wateringCan));
        layer.EndPhysiologyFrame(dt,stepIfMissing:false);
        if (step.Landed) { Data.X=Position.X; Data.Y=Position.Y; Data.Z=Position.Z; }
        if (step.Hatch) Hatch();
        return step.Changed;
    }

    public void AdvanceGrowth(float dt)
    {
        if(!Data.Hatched)
        {
            if(held || InFlight)return;
            Data.Chao ??= CreateNewborn(true);
            if(Data.Chao.AdvanceLife(dt))Hatch();
            return;
        }
        if(Data.Chao is not {} state)return;
        ImportedChao.ApplyDevelopment(visual,state);
        bool wasEgg=state.IsEgg,wasCocoon=state.InCocoon;string form=state.Form;
        if(!state.AdvanceLife(dt))return;
        if(!wasEgg && !wasCocoon && state.CanAct && state.Form!="seed" && form==state.Form){ImportedChao.ApplyDevelopment(visual,state);return;}
        if(wasEgg && !state.IsEgg && GetTree().CurrentScene is GardenGame game)game.LeaveEggShells(this,Data.Color,false);
        RefreshArt();
    }

    private void Hatch()
    {
        if(Data.Hatched)return;
        Data.Hatched=true;
        Data.Chao?.Hatch();
        if(GetTree().CurrentScene is GardenGame game)game.LeaveEggShells(this,Data.Color,false);
        visual.QueueFree();
        MakeHatchling();
    }

    public static void DrawShell(Node3D parent,Color color,Vector3 size,float height)
    {
        var shell=GardenArt.Ball(parent,new(0,height,0),size,Godot.Colors.White);
        shell.MaterialOverride=ShellMaterial(color);
    }

    internal static ShaderMaterial ShellMaterial(Color color)
    {
        var material=new ShaderMaterial { Shader=new Shader { Code="""
            shader_type spatial;
            uniform vec4 shell_color : source_color;
            void fragment() {
                vec2 cell=UV*vec2(7.0,4.0);
                cell.x+=mod(floor(cell.y),2.0)*.5;
                float spot=1.0-smoothstep(.165,.19,length(fract(cell)-.5));
                float band=smoothstep(.14,.21,UV.y)*(1.0-smoothstep(.75,.88,UV.y));
                ALBEDO=mix(shell_color.rgb,shell_color.rgb*.64,spot*band);
                ROUGHNESS=.88;
            }
            """ } };
        material.SetShaderParameter("shell_color",color);
        return material;
    }

    public void Park(Vector3 at)=>layer.ParkAt(at);

    public static void ShellBurst(Node3D parent,Color color,bool sparkles=false)
    {
        var shell=new CpuParticles3D
        {
            Position=Vector3.Up*.18f, OneShot=true, Emitting=false, Explosiveness=1,
            Amount=18, Lifetime=.72f, Direction=Vector3.Up, Spread=74, Gravity=new(0,-5.5f,0),
            InitialVelocityMin=.7f,InitialVelocityMax=2.25f,
            Mesh=new BoxMesh { Size=sparkles ? new(.028f,.028f,.028f) : new(.052f,.024f,.073f),
                Material=GardenArt.Material(color,sparkles) }
        };
        parent.AddChild(shell);
        shell.Finished += shell.QueueFree;
        shell.Emitting=true;
    }

    // preserve: an acting Chao stays an acting Chao (form or stage edited). Its executors, actions,
    // pose authority and paw contacts carry on with the new model; only a change of what the
    // body is (egg, hatching, death) ends what it was doing.
    public void RefreshArt(bool preserve=false)
    {
        if(!preserve)
        {
            activityAdapter?.CancelAction("Physical state changed");
            layer.Reset();
            if(GetTree().CurrentScene is GardenGame game)game.CancelLifeActivities(this);
        }
        var previousArt=visual;
        RemoveChild(previousArt);
        if (nameLabel!=null)
        {
            var label=nameLabel.GetParent();
            RemoveChild(label);
            label.QueueFree();
        }
        MakeHatchling();
        ImportedChao.RebindPresentation(previousArt,visual,preserveInteraction:preserve);
        if(Data.Chao is {} state)ImportedChao.BindPresentation(visual,state,id:Data.Id);
        previousArt.QueueFree();
    }

    private PetState CreateNewborn(bool egg)
    {
        var state=new PetState { Name=Data.Color+" Chao",GardenEggs=new(),IsEgg=egg,EggSeconds=egg ? 28 : 0,
            LikesToyCars=Data.Color is "Red" or "Yellow" or "White" or "Black",
            Sociability=(int)GD.RandRange(15,90),ActivityPreference=(int)GD.RandRange(1,5),
            Clumsy=GD.Randf()<.2f,Dexterous=GD.Randf()<.2f };
        state.InitializeFreshStatistics();state.InitializeFreshPersonality();return state;
    }

    private void MakeHatchling()
    {
        Data.Chao ??= CreateNewborn(false);
        visual=BuildChaoArt(this,Data.Chao,Data.Color);
        nameLabel=GardenArt.Sign(this,Data.Chao.Name,new(0,.63f,0),GardenArt.Cream);
    }

    internal static Node3D BuildChaoArt(Node3D parent,PetState state,string color)
    {
        if(state.IsEgg)
        {var eggArt=new Node3D();parent.AddChild(eggArt);DrawShell(eggArt,Pigment(color),new(.31f,.43f,.31f),.215f);return eggArt;}
        var art=state.CanAct ? ImportedChao.Build(parent,state.Form) : GardenArt.LifeShell(parent,state.IsEgg);
        if(color=="Default"){ImportedChao.ApplyDevelopment(art,state);return art;}
        ImportedChao.ApplyDevelopment(art,state);ImportedChao.SetIris(art,ImportedChao.IrisFor(color));
        var bodyPaint=GardenArt.Material(Pigment(color));
        if (color=="Black")
        {
            bodyPaint.EmissionEnabled=true;
            bodyPaint.Emission=new Color("343743");
            bodyPaint.EmissionEnergyMultiplier=ImportedChao.FirstModel ? .19f : .6f; // enough to see the round shapes
        }
        foreach (var mesh in art.FindChildren("*","MeshInstance3D",true,false))
        {
            if (mesh is not MeshInstance3D part || part.GetParent() is EmotionOrb) continue;
            string name=part.Name;
            if (ImportedChao.IsFacePart(name))
            {
                // The eyes of the first model are dark to the edge; those of Pelmeshek have white around them.
                if (color=="Black" && ImportedChao.FirstModel) AddEyeRim(part);
                continue;
            }
            // "Entirely one colour": the wings too. The first model keeps its own wing picture.
            if (!ImportedChao.IsWingMesh(name) || !ImportedChao.FirstModel) part.MaterialOverride=bodyPaint;
        }
        return art;
    }

    private static void AddEyeRim(MeshInstance3D eye)
    {
        var center=eye.GetAabb().GetCenter();
        var scale=new Vector3(1.16f,1.12f,1);
        var rim=new MeshInstance3D { Mesh=eye.Mesh, Scale=scale,
            Position=center-center*scale-Vector3.Back*.002f,
            MaterialOverride=GardenArt.Material(new Color("e0d7c6")) };
        eye.AddChild(rim);
    }
}
