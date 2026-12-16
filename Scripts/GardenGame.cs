using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public partial class GardenGame : Node3D
{
    private PetState pet = new();
    private ChaoEditorBridge? editor;
    private float editorClock;
    private CharacterBody3D player = null!;
    private CharacterBody3D friend = null!;
    private Node3D friendArt = null!;
    private AvatarWalk? avatarWalk;
    private CpuParticles3D playerSplashes = null!;
    private float chaoGait { get=>moriAutonomy.Gait; set=>moriAutonomy.Gait=value; }
    private ChaoMotion chaoMotion=>MainLayer.Motion;
    private bool tossedMori { get=>MainLayer.Tossed; set=>MainLayer.Tossed=value; }
    private WaterFootsteps playerWaterSteps = null!;
    private bool showStats, showBag;
    private float pettingTime, treeReachTime;
    // U.8.5г: the Chao the player's hands are petting (the session itself is the Chao's, PetSession).
    private ChaoInteractionLayer? pettedChao;
    private ChaoTouch moriTouch=>moriAutonomy.Touch;
    private ChaoRising moriRising=>moriAutonomy.Rising;
    private bool leapAfterRising { get=>moriAutonomy.LeapAfterRising; set=>moriAutonomy.LeapAfterRising=value; }
    private FruitTree? shakingTree;
    private const float TreeActionDuration=FruitTree.ShakeDuration+.94f;
    private Panel hintPanel = null!;
    private Control bagPanel = null!;
    private Label bagText = null!;
    private Label favoritesLabel = null!;
    private readonly ChaoIntroductions introductions=new();
    private ChaoBallGame ballGame=new();
    private readonly ChaoMusicGroup musicGroup=new();
    private Panel relationshipPanel = null!;
    private OptionButton relationshipPeers = null!;
    private ProgressBar relationshipMeter = null!;
    private Label relationshipHeading = null!, relationshipSummary = null!, relationshipDetail = null!;
    private Button relationshipDetailButton = null!;
    private string? relationshipSubject;
    private bool relationshipDetailsOpen;
    private readonly List<string> relationshipIds=new();
    private Node3D? importedAvatar;
    private float offerTime, eatTime, thinkTime;
    private readonly ChaoGreeting chaoGreeting=new();
    private bool preparingGift;
    private FruitMeal fruitMeal=new();
    private bool rejectFruit, rejectToy, welcomeFruit;
    private AudioStreamPlayer3D mainSwimSound = null!, wadeSound = null!, impactSound = null!;
    private CpuParticles3D impactSpray = null!;
    private WateringCan? CanInGarden => world.GetNodeOrNull<WateringCan>("WateringCan");
    private float wadeStride;
    private ref float mainSwimBeat=>ref moriAutonomy.SwimBeat;
    private float offerLean;
    private const float HandoffDuration=.72f;
    private float pickupTime;
    private bool pickingItem;
    private Action? releaseObject;
    private Vector3 pickupStart;
    private const float PickupDuration = .58f;
    private float callTime { get=>moriAutonomy.CallRemaining; set=>moriAutonomy.CallRemaining=value; }
    private float swimTime { get=>moriAutonomy.SwimTime; set=>moriAutonomy.SwimTime=value; }
    private int activity { get=>moriAutonomy.Decisions; set=>moriAutonomy.Decisions=value; }
    // U.8.4е: Mori swims through the shared SwimOuting; the old names are views of it (checks and the
    // twin probe read and write them): true requests a swim (planned at the next step, as before), false
    // ends it; leaving = the outing heads back to the shore.
    private bool swimmingTrip { get=>moriSwim.Active || moriAutonomy.SwimRequested;
        set{ if(value) moriAutonomy.RequestSwim(); else { moriAutonomy.SwimRequested=false; moriSwim.End("interrupted"); } } }
    private bool leavingWater { get=>moriSwim.Leaving; set{ if(value) moriSwim.Leave(pet); } }
    private Node3D playerArt = null!;
    private Camera3D camera = null!;
    private ThirdPersonCamera cameraRig = null!;
    private Node3D world = null!;
    private GardenZone zone = GardenZone.Garden, destination;
    private readonly WorldTravel travel=new();
    private Label zoneLabel = null!;
    private ColorRect fade = null!;
    private Control details = null!;
    private float transition = -1, portalCooldown = 2, verticalSpeed;
    private bool zoneSwapped;
    // U.6: carrying Mori is a view of the shared carry contract (carrier: the player); U.8.5в: of the
    // main Chao's interaction layer (an egg has no contract: the hands hold it).
    private bool carrying
    {
        get=>MainLayer.Held;
        set{if(value){MainLayer.TakeIntoHands();heldChao=MainLayer;}else{MainLayer.LeaveHands("set down");if(heldChao==MainLayer)heldChao=null;}}
    }
    private GardenZone petZone = GardenZone.Garden;
    private Vector3 petZonePosition = new(1.8f,0,3);
    private Label stats = null!, formLabel = null!, hint = null!, toast = null!, raceLabel = null!;
    private Label controlsHint=null!,cameraHint=null!;
    private Control gardenHudRoot=null!;
    private TrainingAnimal? heldAnimal;
    private GardenEgg? recentHatch;
    // U.8.5г: the Chao in the machine (frozen in its own layer, InMachine) and its live state.
    private ChaoInteractionLayer? machineChao;
    private PetState? machinePet=>machineChao?.State;
    // U.8.5в: a held resident is what the hands hold (heldChao) when it is a resident.
    private GardenEgg? heldEgg { get=>heldChao?.Owner as GardenEgg; set=>heldChao=value?.Layer; }
    private float recentCardTime, groundHold;
    private Label3D mainName = null!;
    private bool machineOpen, machineOpening;
    private Control machinePanel = null!;
    private Label machineTitle = null!;
    private LineEdit renameInput = null!;
    private Button renameApply = null!;
    private float mainEggShake { get=>MainLayer.ShakeTime; set=>MainLayer.ShakeTime=value; }
    // U.6 FIX: throw contacts, rock bumps and hard landings go through the shared impact contract;
    // upsetTime is only its display timer (other reactions may still show or clear it).
    private ChaoImpact moriImpact=>MainLayer.Impact;
    private float upsetTime { get=>moriImpact.ShowSeconds; set=>moriImpact.SetShown(value); }
    private bool mainEggCracked { get=>MainLayer.Cracked; set=>MainLayer.Cracked=value; }
    private bool shopOpen, pausedByFocus;
    private const int SaveSlotCount=20;
    private Panel pauseMenu = null!;
    private ItemList saveSlots = null!;
    private Panel slotMenu = null!;
    private Label slotTitle = null!;
    private Button slotAction = null!;
    private enum SlotMode { Closed,Save,Load }
    private SlotMode slotMode;
    private Label slotMessage = null!;
    private readonly GardenCourtship courtship=new();
    private int shopColor;
    private const int HeartFruitPrice=2;
    private static int ShopChoices=>GardenEgg.Colors.Length+1+FruitKinds.Special.Length+FruitKinds.ShopSeeds.Length;
    private int ShopFruitIndex=>shopColor-GardenEgg.Colors.Length-1;
    private int ShopSeedIndex=>shopColor-GardenEgg.Colors.Length-1-FruitKinds.Special.Length;
    private const int TreeLimit=7;
    private OptionButton bagFruits = null!, bagSeeds = null!;
    private Button takeFruitButton = null!, plantSeedButton = null!;
    private string bagCatalogKey="";
    private bool HeartFruitSelected=>shopColor==GardenEgg.Colors.Length;
    private Control shopPanel = null!;
    private Label shopText = null!;
    private FruitTree? heldFruit;
    private ToyCar? heldToy;
    private readonly Dictionary<Vector3,(float Growth,Vector3? GroundPosition,int Bites)[]> fruitGrowth=new();
    // U.8.5г: the Chao a gift is handed to (any Chao; reserved in its own layer).
    private ChaoInteractionLayer? offeredChao;
    // U.8.2: Mori's autonomy loop and its executors live in ChaoAutonomyExecutor, like a resident's.
    // It is created HERE, where Mori's leisure used to be: its leisure and perch draw GD.Randf at
    // construction (leisure first, as the old field order did); nothing between them draws.
    // The old names below are views of it (checks, player actions and probes use them by name).
    private readonly ChaoAutonomyExecutor moriAutonomy=new(){Rest={ChaoId="main"}};
    private ChaoRest moriRest=>moriAutonomy.Rest;
    private ChaoLeisure moriLeisure=>moriAutonomy.Leisure;
    private IslandNap moriIslandNap=>moriAutonomy.IslandNap;
    private ChaoDistress moriDistress=>MainLayer.Distress;
    private ChaoVocal moriVoice=>MainLayer.Voice;
    private ChaoReservations bedSpaces=>Reservations;
    private ChaoReservations islandSpaces=>Reservations;
    private FruitReaction moriFruitReaction=>moriAutonomy.FruitReaction;
    private GardenSky gardenSky=null!;
    private Vector3? FruitCarrier => heldFruit!=null && offerTime<=0 && eatTime<=0
        ? player.Position : null;
    private ChaoInterests moriInterests=>moriAutonomy.Interests;
    private ChaoPillarVisit moriPillar=>moriAutonomy.Perch;
    private ChaoWander moriWander=>moriAutonomy.Wander;
    private float machineLoad;
    private Vector3 machineTossStart;
    private bool machineThrowStarted;
    private Vector3 throwVelocity { get=>MainLayer.Velocity; set=>MainLayer.Velocity=value; }
    private bool moriInFlight { get=>MainLayer.InFlight; set=>MainLayer.InFlight=value; }
    private float releasePose;
    private bool throwingPose;
    private Vector3 setDownFrom, setDownTo;
    private const float SetDownDuration = .46f;
    private WorldMusicController music = null!;
    private AudioStreamPlayer machineChime = null!;
    private Button renameButton = null!;
    private readonly Vector3 kitchen = new(-5,0,4), bed = new(5,0,4);
    private float pushResistance;
    // The garden's presentation clock (the wake ring's breathing, U.8.5д).
    internal float PresentationTime=>time;
    private float time, saveTimer, dashTime, dashCooldown, messageTime;
    private float wanderTime { get=>moriAutonomy.Roam; set=>moriAutonomy.Roam=value; }
    private bool paused, testMode;
    private bool following { get=>moriAutonomy.Following; set=>moriAutonomy.Following=value; }
    // U.6: Mori's sleep is a view of the shared rest cycle (owner: Mori's ChaoRest executor).
    private bool sleeping
    {
        get=>pet.RestCycle.IsSleeping(moriRest);
        set{if(value)pet.RestCycle.Enter(moriRest,ChaoRestKind.Sleep,ChaoRestPhase.Sleeping,moriRest.GroundRest ? "ground" : "bed");else if(pet.RestCycle.IsSleeping(moriRest))pet.RestCycle.Release(moriRest);}
    }
    // The garden simulation context (Mori Garden and Coastal Cove): one step per update loop.
    internal readonly ChaoSimulationContext GardenPhysiology=new("garden",ChaoRestContext.Garden);
    // U.8.3д (decision 7): Mori's physiology is a step of its physics frame, like a resident's: the
    // executor's StepFrame steps it (ChaoAutonomyContext.StepPhysiology), the end of MoveFriend covers the
    // layer's early returns (flight, held, offer, machine, race, pair, social use), _PhysicsProcess the
    // stadium. Exactly one step per physics frame. StepMoriPhysiology stays for checks and probes that step
    // it themselves before _PhysicsProcess: the frame then does not step it again.
    private bool moriPhysiologyStepped;
    internal void StepMoriPhysiology(float dt){GardenPhysiology.BeginStep();pet.Physiology.Step(GardenPhysiology,dt);moriPhysiologyStepped=true;}
    // U.8.3д2: no CanAct condition, as a resident's: Mori's needs drain in the cocoon too.
    private void StepMoriFramePhysiology(float dt){ if (!moriPhysiologyStepped && friend.Visible) StepMoriPhysiology(dt); }
    private void EndMoriPhysiologyFrame(float dt){ StepMoriFramePhysiology(dt); moriPhysiologyStepped=false; }
    private float napRemaining { get=>moriAutonomy.NapRemaining; set=>moriAutonomy.NapRemaining=value; }
    private int frame;
    private Vector3 wanderTarget { get=>moriAutonomy.WanderTarget; set=>moriAutonomy.WanderTarget=value; }
    private string savePath = "";

    // Check/review modes that run on a fresh in-memory pet with the user://smoke profile (never the real save).
    private static readonly string[] SmokeProfileArgs =
    {
        "--garden-display-check",
        "--music-pause-check",
        "--windfall-meadow-check",
        "--crawl-held-check",
        "--staircase-check",
        "--water-footsteps-check",
        "--toy-autonomy-check",
        "--shell-equipment-check",
        "--genetics-check",
        "--individuality-check",
        "--life-cycle-check",
        "--garden-observation-check",
        "--perception-check",
        "--presentation-authority-check",
        "--social-reactions-check",
        "--shared-rest-shells-check",
        "--editor-fixes-check",
        "--companion-walk-check",
        "--casual-social-check",
        "--garden-navigation-check",
        "--south-terrace-check",
        "--courtyard-check",
        "--flight-pose-check",
        "--mountain-check",
        "--carry-check",
        "--physiology-check",
        "--social-memory-check",
        "--player-actions-check",
        "--water-jump-check",
        "--player-stars-check",
        "--water-check",
        "--gardens-check",
        "--pond-check",
        "--blocks-check",
        "--race-audit",
        "--race-stamina-audit",
        "--karate-audit",
        "--memory-diagnostics-check",
        "--learned-editor-check",
        "--personality-editor-check",
        "--chao-vocal-check",
        "--idle-gesture-check",
        "--expression-integration-check",
        "--daily-rhythm-check",
        "--sleep-support-check",
        "--activity-habits-check",
        "--partner-preferences-check",
        "--shared-actions-check",
        "--place-preferences-check",
        "--learned-check",
        "--personality-decisions-check",
        "--autonomy-twin-probe",
        "--activity-check",
        "--needs-check",
        "--stats-inspect",
        "--smoke-test",
        "--team-review",
        "--discovery-review",
        "--greenhouse-review",
        "--greenhouse-inspect",
        "--greenhouse-check",
    };

    // Without MORI_TEST_DIRECTORY every generic test scene still gets its own folder (mode + process id), so
    // scenes started in parallel never share pet.json or chao-editor-state.json in one user://smoke folder.
    private static string SmokeProfilePath()
    {
        string mode=OS.GetCmdlineUserArgs().FirstOrDefault(SmokeProfileArgs.Contains)?.TrimStart('-') ?? "review";
        return $"user://smoke/{mode}-{OS.GetProcessId()}/pet.json";
    }

    public override void _Ready()
    {
        GetWindow().Title = "Mori: Garden Adventure";
        music = new WorldMusicController { Name="WorldMusic" };
        AddChild(music);
        meadowReview=OS.GetCmdlineUserArgs().Contains("--meadow-review") || OS.GetCmdlineUserArgs().Contains("--water-review");
        string? wildlifeMode=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a is "--wildlife-check" or "--wildlife-review" or "--wildlife-inspect");
        string? personalityMode=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a is "--personality-check" or "--personality-review" or "--personality-inspect");
        string? stadiumMode=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a is "--stadium-check" or "--stadium-review" or "--stadium-inspect");
        testMode = OS.GetCmdlineUserArgs().Any(SmokeProfileArgs.Contains) || stadiumMode!=null || personalityMode!=null || wildlifeMode!=null || meadowReview;
        savePath = ProjectSettings.GlobalizePath(personalityMode!=null ? $"user://{personalityMode[2..]}/pet.json" : wildlifeMode!=null ? $"user://{wildlifeMode[2..]}/pet.json" : OS.GetCmdlineUserArgs().Contains("--greenhouse-check") ? "user://greenhouse-check/pet.json" : OS.GetCmdlineUserArgs().Contains("--greenhouse-inspect") ? "user://greenhouse-inspect/pet.json" : OS.GetCmdlineUserArgs().Contains("--greenhouse-review") ? "user://greenhouse-review/pet.json" : OS.GetCmdlineUserArgs().Contains("--discovery-review") ? "user://discovery-review/pet.json" : testMode ? SmokeProfilePath() : "user://pet.json");
        string loadWarning = "";
        if(OS.GetCmdlineUserArgs().Contains("--stats-inspect"))savePath=ProjectSettings.GlobalizePath("user://stats-preview/pet.json");
        if(stadiumMode!=null)savePath=ProjectSettings.GlobalizePath(OS.GetCmdlineUserArgs().Contains("--outcomes-only") ? "user://stadium-outcomes/pet.json" : $"user://{stadiumMode[2..]}/pet.json");
        try
        {
            ResolveRecoveryDirectory();
            pet = testMode ? new PetState() : SaveStore.Load(savePath, out loadWarning);
            saveLoaded=true;
            if(!string.IsNullOrWhiteSpace(OS.GetEnvironment("MORI_SAVE_DIRECTORY")))
                GetWindow().Title="MoriGarden — Recovery copy · "+pet.Name+" · "+System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(savePath));
        }
        catch(Exception error) when(error is System.IO.IOException or ArgumentException or UnauthorizedAccessException)
        {ShowLoadFailure(error);return;}
        pet.Stadium.Cancel(); // Interrupted competitions return safely to the stadium, never claim an unfinished result.
        if (!testMode) editor=new ChaoEditorBridge(System.IO.Path.GetDirectoryName(savePath)!);
        RenderingServer.SetDefaultClearColor(new Color("849da7"));
        var environment = new WorldEnvironment { Environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new Color("849da7"),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = Colors.White, AmbientLightEnergy = .4f,
            TonemapMode = Godot.Environment.ToneMapper.Linear
        }};
        AddChild(environment);
        gardenSky=new GardenSky(environment.Environment);
        AddChild(gardenSky);
        moriRest.Spaces=bedSpaces; moriRest.Actor=friend; moriIslandNap.Spaces=islandSpaces;
        EnsureGardenTrees();
        world = new Node3D(); AddChild(world); travel.Build(world,zone,pet);
        PopulateEggs();
        RestoreEggShells();
        player = new CharacterBody3D { Position = new(0,0,5), Rotation = new(0,Mathf.Pi,0), CollisionLayer = 2 };
        PhysicsInterpolationMode=PhysicsInterpolationModeEnum.Off;
        player.PhysicsInterpolationMode=PhysicsInterpolationModeEnum.On;
        player.AddChild(new CollisionShape3D { Position = new(0,.85f,0),
            Shape = new CapsuleShape3D { Radius=.30f, Height=1.70f } });
        AddChild(player);
        player.AddToGroup("garden_player");
        playerArt = new Node3D();
        player.AddChild(playerArt);
        LoadAvatar();
        playerWaterSteps=new WaterFootsteps {Name="PlayerWaterSteps"};player.AddChild(playerWaterSteps);
        playerSplashes = CreateSplashes(player);
        playerSplashes.OneShot=true;playerSplashes.Explosiveness=.95f;playerSplashes.Amount=6;
        playerSplashes.Lifetime=.24f;playerSplashes.InitialVelocityMin=.22f;playerSplashes.InitialVelocityMax=.55f;
        impactSpray=CreateSplashes(player);
        impactSpray.Name="WaterImpactSpray";
        impactSpray.OneShot=true;
        impactSpray.Explosiveness=.95f;
        impactSpray.Amount=82;
        impactSpray.Lifetime=.73f;
        impactSpray.Spread=83;
        impactSpray.InitialVelocityMin=2.2f;
        impactSpray.InitialVelocityMax=5.2f;
        wadeSound=SwimAudio.Attach(player);
        impactSound=SwimAudio.Attach(player,impact:true);
        friend = new CharacterBody3D { Position = new(1.8f,0,3), CollisionLayer = 0 };
        friend.AddToGroup("GardenChao");
        friend.AddChild(new CollisionShape3D { Position = new(0,.235f,0),
            Shape = new CapsuleShape3D { Radius=.14f, Height=.41f } });
        AddChild(friend);
        wanderTarget=friend.Position+Vector3.Left*2.4f;
        wanderTime=4;
        // U.8.5д: the spare splash particles of the garden's Chao, made here (where the main Chao's own
        // splashes were made), so no Chao draws the global random stream for them later.
        var spareSplashes=new Node3D { Name="SpareSplashes",Visible=false };
        AddChild(spareSplashes);
        ChaoWaterEffects.Prepare(spareSplashes,16);
        friendArt = BuildLifeArt();
        mainSwimSound=SwimAudio.Attach(friend);
        mainName=GardenArt.Sign(friend,pet.Name,new(0,.64f,0),Colors.White);
        cameraRig = new ThirdPersonCamera(); AddChild(cameraRig);
        camera = cameraRig.View; cameraRig.Follow(player.Position, 0, true);
        BuildUi();
        BuildTeamUi();
        BuildNeedsDebug();
        GetTree().AutoAcceptQuit = false;
        Notify(pet.IsEgg ? "Pick up the egg with E. Hold X to rock it, then set it down." : "Welcome back to the garden.", 7);
        StartGardenPerformance();
        if (loadWarning.Length > 0) Notify(loadWarning, 12);
        UpdateUi();
    }

    public override void _Process(double delta)
    {
        music.Request(WorldMusicController.Context(travel.AreaId(zone),stadium?.Race!=null,stadium?.Fight!=null,stadium?.ResultsReady==true));
        SampleGardenPerformance();
        UpdateFpsCounter(delta);
        UpdateNeedsDebug((float)delta);
        expeditionTeam?.Discoveries.UpdateIndicator((float)delta,player.Position,camera,
            discoveryIndicatorsEnabled && !paused && transition<0 && !teamUi.Choosing);
        if (RunCheckModeFrame(delta)) return;
        float dt = Math.Min((float)delta, .1f);
        if (!AdvanceSmokeFrame()) return;
        var profileStart=PerformanceTimestamp();
        PollChaoEditor(dt);
        MeasureGardenPhase("editor",profileStart);
        teamUi.Update(expeditionTeam,!paused && transition<0);
        if (paused || teamUi.Choosing) return;
        if (transition >= 0) { AdvanceTransition(dt); return; }
        if (zone is GardenZone.Garden or GardenZone.CoastalCove)
        {
            AdvanceGardenAges(dt);
        }
        portalCooldown = Math.Max(0, portalCooldown - dt);
        time += dt; saveTimer += dt; messageTime -= dt;
        gardenSky.Advance(pet.GardenSeconds,zone is GardenZone.Garden or GardenZone.CoastalCove);
        UpdateHorizon(dt);
        ImportedChao.ApplyDevelopment(friendArt,pet);
        dashCooldown = Math.Max(0, dashCooldown - dt);
        dashTime = Math.Max(0, dashTime - dt);
        if (Held(Key.J)) cameraRig.Yaw += dt * 1.8f;
        if (Held(Key.L)) cameraRig.Yaw -= dt * 1.8f;
        if (Held(Key.I)) cameraRig.Pitch = Math.Min(.7f, cameraRig.Pitch + dt);
        if (Held(Key.K)) cameraRig.Pitch = Math.Max(cameraRig.MinimumPitch, cameraRig.Pitch - dt);
        cameraRig.Follow(racing ? friend.Position : player.Position, dt);
        if (testMode) PoseSmokeFrame();
        MissionPlayerPose();
        CheckPortals();
        UpdateTrainingAnimals(dt);
        if (racing) UpdateRace(dt);
        if (friend.Visible && zone is (GardenZone.Garden or GardenZone.CoastalCove))
            AdvanceMoriLife(dt);
        CheckAutosaveResult();
        if (saveTimer >= 20)
        {
            profileStart=PerformanceTimestamp();
            Autosave();
            MeasureGardenPhase("save",profileStart);
        }
        profileStart=PerformanceTimestamp();
        UpdateUi();
        MeasureGardenPhase("hud",profileStart);
    }

    private double reservationSweep;
    public override void _PhysicsProcess(double delta)
    {
        long profileStart;
        PauseIdleGesturePresentations(paused || teamUi.Choosing || transition>=0 || StadiumBlocking);
        if(OS.GetCmdlineUserArgs().Contains("--personality-review")){ReviewPersonalityPhysics((float)delta);return;}
        if (StadiumBlocking && !paused && !teamUi.Choosing && transition<0) EndMoriPhysiologyFrame((float)delta); // U.8.3д: Mori's step in the stadium
        if (paused || teamUi.Choosing || transition >= 0 || StadiumBlocking) return;
        // Sessions whose participants were ended by their own executor (or by leaving the garden) close here.
        sharedSessions?.Tick();
        reservationSweep-=delta;
        if(reservationSweep<=0){Reservations.InvalidateUnavailable();reservationSweep=.5;}
        if (!StadiumBlocking && !racing && !shopOpen && !machineOpen && !machineOpening && relationshipSubject==null && !memoriesOpen) MovePlayer((float)delta);
        foreach (var toy in GardenToys) toy.Advance((float)delta);
        if (zone==GardenZone.Garden && musicGroup.Active)
            musicGroup.Advance((float)delta,pet,BallParticipants(),Array.Empty<ChaoIntroductions.Candidate>(),GardenToys,PauseForSocial,allowStart:false);
        if (zone==GardenZone.Garden && (ballGame.Active || GardenToys.Any(t=>t.IsBeachBall && t.PlayActor!=null)))
            ballGame.Advance((float)delta,pet,BallParticipants(),BallInviteCandidates(),GardenToys,PauseForSocial,socialReactions.Policy);
        CanInGarden?.Advance((float)delta);
        UpdatePetSession((float)delta);
        UpdatePickupPose((float)delta);
        profileStart=PerformanceTimestamp();
        UpdateEggs((float)delta);
        MeasureGardenPhase("residents",profileStart);
        UpdateOffering((float)delta);
        profileStart=PerformanceTimestamp();
        MoveFriend((float)delta);
        MeasureGardenPhase("mori",profileStart);
        expeditionTeam?.Step((float)delta,player.Position,camera);
        UpdateHeldCompanion();
        expeditionTeam?.PushPlayer(player);
        AdvanceSiteMission((float)delta);
        AdvanceWildlife((float)delta);
        if (zone==GardenZone.Garden)
        {
            introductions.Advance((float)delta,pet,SocialCandidates,Save,allowStart:false);
            casualSocial.Advance((float)delta,pet,c=>CasualReady(c,continuing:true));
            companionWalk.Advance((float)delta,pet,c=>CasualReady(c,continuing:true));
            sharedRest.Advance((float)delta,pet,c=>CasualReady(c,continuing:true));
            socialReactions.Advance((float)delta,pet,FreeSocialReaction);
            courtship.Advance((float)delta,pet.GardenEggs.Count<12,LayGardenEgg,PairChao,LayInheritedEgg);
        }
        UpdateMachineLoad((float)delta);
        foreach (var tree in GardenTrees)
            foreach(var slot in tree.Slots) slot.UpdateFruit((float)delta);
        PushEggShells((float)delta);SyncEggShells();
        profileStart=PerformanceTimestamp();
        ResolveChaoContacts();
        MeasureGardenPhase("contacts",profileStart);
        AdvanceChaoMemories((float)delta);
    }

    private void ResolveChaoContacts()
    {
        var bodies=new List<ChaoContacts.Member>();
        if (friend.Visible && pet.CanAct) bodies.Add(ContactMember(friend,friendArt,carrying));
        foreach(var egg in GardenResidents)
            if (egg.Chao?.CanAct==true) bodies.Add(ContactMember(egg,egg.Art,egg.IsCarried));
        ChaoContacts.Resolve(bodies);
    }

    private static ChaoContacts.Member ContactMember(CharacterBody3D body,Node3D art,bool fixedBody)
    {
        var axis=body.GlobalBasis*art.Basis.Y.Normalized();
        bool lying=Mathf.Abs(axis.Y)<.6f;
        var offset=lying ? new Vector3(axis.X,0,axis.Z).Normalized()*.17f : Vector3.Zero;
        return new(body,fixedBody,lying ? .28f : .17f,offset);
    }

    private Node3D BuildLifeArt()
    {
        var art=pet.CanAct ? GardenArt.Creature(friend,false,pet.Form) : GardenArt.LifeShell(friend,pet.IsEgg);
        ImportedChao.ApplyDevelopment(art,pet);return art;
    }

    private static string FormName(string form) => form switch
    {
        "tide" => "Tide", "swift" => "Swift", "stone" => "Stone",
        "comet" => "Comet", "bloom" => "Blossom", _ => "Sprout"
    };

    private void OnLifeChanged()
    {
        CancelLifeActivities(friend);
        moriInterests.Cancel(friend,friendArt);moriLeisure.Cancel(friendArt);moriRest.Cancel();moriIslandNap.Cancel(friendArt);
        moriPillar.Cancel();moriRising.Cancel();moriTouch.Cancel();moriFruitReaction.Interrupt(friendArt);moriDistress.Reset();chaoMotion.Reset();
        napRemaining=0;EndPetSession();
        friendArt.QueueFree();
        friendArt = BuildLifeArt();
        sleeping = false;
        swimmingTrip = false;
        callTime = 0;
        wanderTime = 0;
        if (pet.InCocoon)
        {
            friend.Position = KeepInGarden(friend.Position);
            moriAutonomy.Water.Hide();
            Notify("Mori formed a cocoon. Give him a moment to grow.",8);
        }
        else if (pet.Form == "seed")
        {
            recentHatch=null; recentCardTime=8;
            Notify($"The egg hatched! Meet {pet.Name}.",8);
        }
        else Notify($"Mori emerged as {FormName(pet.Form)}!",8);
        Save();
    }
}
