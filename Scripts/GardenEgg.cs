using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

public partial class GardenEgg : CharacterBody3D, ITamagochiLayerOwner
{
    public static readonly string[] Colors = { "White","Red","Orange","Yellow","Green","Cyan","Blue","Purple","Pink","Brown","Gray","Black","Lime Green","Normal" };
    public GardenEggState Data { get; init; } = null!;
    // U.8.5б: the player's hands, flight, offers, petting, call, voice and the autonomy loop live in the
    // shared interaction layer (one per Tamagochi); the names below are the owner's views of it.
    private readonly TamagochiInteractionLayer layer;
    internal TamagochiInteractionLayer Layer=>layer;
    public GardenEgg(){ layer=new TamagochiInteractionLayer(this); }
    public bool InFlight => layer.InFlight;
    public bool Cracked => layer.Cracked;
    public PetState? Tamagochi => Data.Tamagochi;
    public Node3D Art => visual;
    // U.6 FIX: the shared impact contract decides rock bumps, hard landings and throws; upset is its display timer only.
    internal TamagochiImpact Impact=>layer.Impact;
    public void ShowUpset(float duration=5) => layer.ShowUpset(duration);
    public float ShakeTime => layer.ShakeTime;
    private Node3D visual = null!;
    private Label3D? nameLabel;
    // G.3B: the name sign is hidden while the exam camera looks at the Tamagochi in the arms.
    internal void ShowNameSign(bool visible){if(nameLabel?.GetParent() is ProximitySign sign){sign.Suppressed=!visible;if(!visible)sign.Visible=false;}}
    // U.8.1: the autonomy loop and its executors live in TamagochiAutonomyExecutor; the names below are the
    // owner's views of them (player interaction and checks still use them as before).
    private TamagochiAutonomyExecutor autonomy=>layer.Autonomy;
    private float gait=>autonomy.GaitPhase; // read-only view (diagnostic probes read it by name)
    private TamagochiInterests interests=>autonomy.Interests;
    private TamagochiPillarVisit pillar=>autonomy.Perch;
    private TamagochiWander wander=>autonomy.Wander;
    private TamagochiSwimOuting swimOuting=>autonomy.SwimOuting;
    internal TamagochiSwimOuting SwimOuting=>swimOuting;
    private TamagochiWanderPause wanderPause=>autonomy.WanderPause;
    private TamagochiLeisure leisure=>autonomy.Leisure;
    internal TamagochiLeisure LeisureExecutor=>leisure;
    internal Vector3 WanderGoal=>autonomy.WanderGoal;
    internal TamagochiMotion Motion=>layer.Motion;
    internal Node3D Visual=>visual;
    internal bool CalledByPlayer=>autonomy.Called;
    // Test hook: hand ordinary Wander a specific goal, as the regular goal picker would.
    internal void SetWanderGoal(Vector3 goal,float seconds)=>autonomy.SetWanderGoal(goal,seconds);
    internal TamagochiWander Wander=>wander;
    private bool reserved=>layer.Reserved;
    private TamagochiRest rest=>autonomy.Rest;
    private IslandNap islandNap=>autonomy.IslandNap;
    private FruitReaction fruitReaction=>autonomy.FruitReaction;
    internal TamagochiReservations BedSpaces { set=>rest.Spaces=value; }
    internal TamagochiReservations IslandSpaces { set => islandNap.Spaces=value; }
    internal void ConfuseOverOffer() => fruitReaction.Confuse();
    internal bool CanAcceptFruit => Tamagochi!=null && fruitReaction.CanAcceptFruit(Tamagochi);
    internal bool AnticipatesFruit => fruitReaction.AnticipatesFruit;
    internal void ClearUpset() => layer.Upset=0;
    private TamagochiMotion motion=>layer.Motion;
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
    internal TamagochiPillarVisit Perch => pillar; // test hook: start a chosen perch directly
    private TamagochiRising rising=>autonomy.Rising; // view (the twin probe reads it by name)
    private TamagochiTouch touch=>autonomy.Touch;
    internal bool BeingPetted=>touch.Active;
    internal void ContinuePetting(bool held) => touch.Held=held;
    private AudioStreamPlayer3D swimSound = null!;
    // U.6: the resident's sleep is a view of the shared rest cycle (owner: its TamagochiRest executor).
    public bool Asleep
    {
        get=>layer.Asleep;
        private set=>layer.Asleep=value;
    }
    internal bool SleepingView => Asleep || islandNap.IsNapping;
    // The garden loop sets its context for the duration of one garden step; a direct call outside
    // that loop (a check driving one resident) is a standalone step of its own.
    internal TamagochiSimulationContext? GardenPhysiology { get; set; }
    private readonly TamagochiSimulationContext standalonePhysiology=new("resident (direct)",TamagochiRestContext.Garden);
    private void StepPhysiology(float dt)
    {
        if(Data.Tamagochi is not {} state)return;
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
    CharacterBody3D ITamagochiLayerOwner.Body=>this;
    Node3D ITamagochiLayerOwner.Art=>visual;
    PetState? ITamagochiLayerOwner.State=>Data.Tamagochi;
    bool ITamagochiLayerOwner.Hatched=>Data.Hatched;
    string ITamagochiLayerOwner.Id=>Data.Id;
    string ITamagochiLayerOwner.Color=>Data.Color;
    private GardenGame? SceneGarden=>IsInsideTree() ? GetTree().CurrentScene as GardenGame : null;
    ITamagochiAutonomyLocation? ITamagochiLayerOwner.Location=>SceneGarden;
    GardenActivityContext? ITamagochiLayerOwner.ActivityContext=>SceneGarden?.ActivityContext;
    bool ITamagochiLayerOwner.WateringUsesBody=>SceneGarden?.GardenWateringUses(this)==true;
    Node3D ITamagochiLayerOwner.World=>GetParent() as Node3D ?? this;
    GardenActivityAdapter ITamagochiLayerOwner.Adapter=>ActivityAdapter;
    GardenActivityAdapter? ITamagochiLayerOwner.AdapterIfCreated=>activityAdapter;
    GardenCourtship? ITamagochiLayerOwner.Courtship=>Courtship;
    AudioStreamPlayer3D ITamagochiLayerOwner.SwimSound=>swimSound;
    TamagochiAutonomyEnvironment ITamagochiLayerOwner.Environment=>SceneGarden?.TamagochiEnvironment ?? TamagochiAutonomyEnvironment.Garden;
    void ITamagochiLayerOwner.StepPhysiology(float dt)=>StepPhysiology(dt);
    void ITamagochiLayerOwner.Place(Vector3 at){ Position=at; Data.X=at.X; Data.Y=at.Y; Data.Z=at.Z; }
    void ITamagochiLayerOwner.Hatch()
    {
        bool was=Data.Hatched;
        Hatch();
        if (!was && Data.Hatched && IsInsideTree() && GetTree().CurrentScene is GardenGame game) game.ResidentHatched(this);
    }

    public static Color Pigment(string name) => new(TamagochiGenome.Pigment(name));

    public override void _Ready()
    {
        rest.Actor=this;
        rest.TamagochiId=Data.Id;
        CollisionLayer=0;CollisionMask=Barrier.Walkers;
        AddToGroup("GardenTamagochi");
        AddChild(TamagochiBodyShape.For(Data.Tamagochi,Vector3.One).Collider());
        swimSound=SwimAudio.Attach(this);
        if (Data.Hatched) MakeHatchling();
        else
        {
            visual=new Node3D(); AddChild(visual);
            DrawShell(visual,Pigment(Data.Color),new(.31f,.43f,.31f),.215f,Data.Tamagochi?.Genome?.Shiny.Shown==true);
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
    public void EatPose(float remaining) => ImportedTamagochi.EatPose(visual,remaining);

    // The last step of the layer (the garden tells a hard bump of any Tamagochi).
    internal TamagochiLayerStep LastStep { get; private set; }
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
            Data.Tamagochi ??= CreateNewborn(true);
            if(Data.Tamagochi.AdvanceLife(dt))Hatch();
            return;
        }
        if(Data.Tamagochi is not {} state)return;
        ImportedTamagochi.ApplyDevelopment(visual,state);
        bool wasEgg=state.IsEgg,wasCocoon=state.InCocoon;string form=state.Form;
        if(!state.AdvanceLife(dt))return;
        if(!wasEgg && !wasCocoon && state.CanAct && state.Grown && form==state.Form){ImportedTamagochi.ApplyDevelopment(visual,state);return;}
        if(GetTree().CurrentScene is GardenGame game)
        {
            if(wasEgg && !state.IsEgg)game.LeaveEggShells(this,Data.Color,false);
            else if(wasCocoon!=state.InCocoon)game.TellEvolution(state);
            if(!state.InCocoon && (wasEgg || wasCocoon))game.ShowLifeMoment(state,this,wasEgg);
        }
        RefreshArt();
    }

    private void Hatch()
    {
        if(Data.Hatched)return;
        Data.Hatched=true;
        Data.Tamagochi?.Hatch();
        if(GetTree().CurrentScene is GardenGame game)game.LeaveEggShells(this,Data.Color,false);
        visual.QueueFree();
        MakeHatchling();
        if(Data.Tamagochi is {} born && GetTree().CurrentScene is GardenGame garden)garden.ShowLifeMoment(born,this,true);
    }

    public static void DrawShell(Node3D parent,Color color,Vector3 size,float height,bool shiny=false)
    {
        var shell=GardenArt.Ball(parent,new(0,height,0),size,Godot.Colors.White);
        shell.MaterialOverride=ShellMaterial(color,shiny);
    }

    internal static ShaderMaterial ShellMaterial(Color color,bool shiny=false)
    {
        var material=new ShaderMaterial { Shader=new Shader { Code="""
            shader_type spatial;
            uniform vec4 shell_color : source_color;
            uniform float gloss=0.0;
            void fragment() {
                vec2 cell=UV*vec2(7.0,4.0);
                cell.x+=mod(floor(cell.y),2.0)*.5;
                float spot=1.0-smoothstep(.165,.19,length(fract(cell)-.5));
                float band=smoothstep(.14,.21,UV.y)*(1.0-smoothstep(.75,.88,UV.y));
                ALBEDO=mix(shell_color.rgb,shell_color.rgb*.64,spot*band);
                ROUGHNESS=mix(.88,.16,gloss);SPECULAR=mix(.5,.85,gloss);METALLIC=.25*gloss;RIM=.6*gloss;RIM_TINT=.3;
            }
            """ } };
        material.SetShaderParameter("shell_color",color);material.SetShaderParameter("gloss",shiny ? 1f : 0f);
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

    // preserve: an acting Tamagochi stays an acting Tamagochi (form or stage edited). Its executors, actions,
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
        ImportedTamagochi.RebindPresentation(previousArt,visual,preserveInteraction:preserve);
        if(Data.Tamagochi is {} state)ImportedTamagochi.BindPresentation(visual,state,id:Data.Id);
        previousArt.QueueFree();
    }

    private PetState CreateNewborn(bool egg)=>Newborn(Data.Color,false,egg);
    // Whoever comes out of an egg nobody laid. Its genes are drawn here, once.
    internal static PetState Newborn(string color,bool shiny,bool egg)
    {
        var state=new PetState { Name=TamagochiGenome.NameFor(color),GardenEggs=new(),IsEgg=egg,EggSeconds=egg ? 28 : 0,
            LikesToyCars=color is "Red" or "Yellow" or "White" or "Black",
            Sociability=(int)GD.RandRange(15,90),ActivityPreference=(int)GD.RandRange(1,5),
            Clumsy=GD.Randf()<.2f,Dexterous=GD.Randf()<.2f };
        state.InitializeFreshStatistics();state.InitializeFreshPersonality();
        state.Genome=TamagochiGenome.Fresh(state.Statistics!,color,shiny,System.Random.Shared);return state;
    }

    private void MakeHatchling()
    {
        Data.Tamagochi ??= CreateNewborn(false);
        visual=BuildTamagochiArt(this,Data.Tamagochi,Data.Color);
        nameLabel=GardenArt.Sign(this,Data.Tamagochi.Name,new(0,TamagochiFigure.SignOver(Data.Tamagochi),0),GardenArt.Cream);
    }

    internal static Node3D BuildTamagochiArt(Node3D parent,PetState state,string color)
    {
        if(state.IsEgg)
        {var eggArt=new Node3D();parent.AddChild(eggArt);DrawShell(eggArt,Pigment(CoatColour(state,color)),new(.31f,.43f,.31f),.215f,state.Genome?.Shiny.Shown==true);return eggArt;}
        var art=state.CanAct ? ImportedTamagochi.Build(parent,state.Form) : GardenArt.LifeShell(parent,state.IsEgg);
        return Paint(art,state,color);
    }
    // The colour its genes show; the name kept beside it counts only while it has none.
    internal static string CoatColour(PetState state,string color)=>state.Genome?.Colour.Shown ?? color;
    // The coat of a Pet: colour, Mono-tone or Two-tone, Shiny or not.
    internal static Node3D Paint(Node3D art,PetState state,string color)
    {
        color=CoatColour(state,color);bool shiny=state.Genome?.Shiny.Shown==true;
        if(color is "Default" or TamagochiGenome.Normal)
        {
            ImportedTamagochi.ApplyDevelopment(art,state);ImportedTamagochi.SetCoat(art,null,state.Genome?.TwoTone!=false,shiny);return art;
        }
        ImportedTamagochi.ApplyDevelopment(art,state);ImportedTamagochi.SetIris(art,ImportedTamagochi.IrisFor(color));
        var bodyPaint=GardenArt.Material(Pigment(color));
        if (color=="Black")
        {
            bodyPaint.EmissionEnabled=true;
            bodyPaint.Emission=new Color("343743");
            bodyPaint.EmissionEnergyMultiplier=ImportedTamagochi.FirstModel ? .19f : .6f; // enough to see the round shapes
        }
        foreach (var mesh in art.FindChildren("*","MeshInstance3D",true,false))
        {
            if (mesh is not MeshInstance3D part || part.GetParent() is EmotionOrb) continue;
            string name=part.Name;
            if (ImportedTamagochi.IsFacePart(name))
            {
                // The eyes of the first model are dark to the edge; those of Pelmeshek have white around them.
                if (color=="Black" && ImportedTamagochi.FirstModel) AddEyeRim(part);
                continue;
            }
            // "Entirely one colour": the wings too. The first model keeps its own wing picture.
            if (!ImportedTamagochi.IsWingMesh(name) || !ImportedTamagochi.FirstModel) part.MaterialOverride=bodyPaint;
        }
        ImportedTamagochi.SetCoat(art,Pigment(color),state.Genome?.TwoTone==true,shiny);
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
