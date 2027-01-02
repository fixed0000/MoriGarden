using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public partial class GardenGame : Node3D
{
    private PetState pet = new();
    private TamagochiEditorBridge? editor;
    private float editorClock;
    private CharacterBody3D player = null!;
    private CharacterBody3D friend = null!;
    private Node3D friendArt = null!;
    private AvatarWalk? avatarWalk;
    private CpuParticles3D playerSplashes = null!;
    private WaterFootsteps playerWaterSteps = null!;
    private bool showBag;
    // The card belongs to the Pet in the arms (or just hatched); only the checks open it without one.
    private bool showStats;
    private float pettingTime, treeReachTime;
    // U.8.5г: the Tamagochi the player's hands are petting (the session itself is the Tamagochi's, PetSession).
    private TamagochiInteractionLayer? pettedTamagochi;
    private FruitTree? shakingTree;
    private const float TreeActionDuration=FruitTree.ShakeDuration+.94f;
    private Panel hintPanel = null!;
    private Control bagPanel = null!;
    private Label bagText = null!;
    private Label favoritesLabel = null!;
    private Label weatherLabel = null!;
    private readonly TamagochiIntroductions introductions=new();
    private TamagochiBallGame ballGame=new();
    private readonly TamagochiMusicGroup musicGroup=new();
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
    private readonly TamagochiGreeting tamagochiGreeting=new();
    private bool preparingGift;
    private FruitMeal fruitMeal=new();
    private bool rejectFruit, rejectToy, welcomeFruit;
    private AudioStreamPlayer3D mainSwimSound = null!, wadeSound = null!, impactSound = null!;
    private CpuParticles3D impactSpray = null!;
    private WateringCan? CanInGarden => world.GetNodeOrNull<WateringCan>(NodeNames.WateringCan);
    private float wadeStride;
    private ref float mainSwimBeat=>ref moriAutonomy.SwimBeat;
    private float offerLean;
    private const float HandoffDuration=.72f;
    private float pickupTime;
    private bool pickingItem;
    private Action? releaseObject;
    private Vector3 pickupStart;
    private const float PickupDuration = .58f;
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
    private GardenZone petZone = GardenZone.Garden;
    private Vector3 petZonePosition = new(1.8f,0,3);
    private Label formLabel = null!, hint = null!, toast = null!, raceLabel = null!;
    private Label controlsHint=null!,cameraHint=null!;
    private Control gardenHudRoot=null!;
    private TrainingAnimal? heldAnimal;
    private GardenEgg? recentHatch;
    // U.8.5г: the Tamagochi in the machine (frozen in its own layer, InMachine) and its live state.
    private TamagochiInteractionLayer? machineTamagochi;
    private PetState? machinePet=>machineTamagochi?.State;
    // U.8.5в: a held resident is what the hands hold (heldTamagochi) when it is a resident.
    private GardenEgg? heldEgg { get=>heldTamagochi?.Owner as GardenEgg; 
        // No resident in the hands: whoever else they hold (the main Pet) stays there.
        set{if(value!=null || heldTamagochi?.Owner is GardenEgg)heldTamagochi=value?.Layer;} }
    private float recentCardTime, groundHold;
    private Label3D mainName = null!;
    private bool machineOpen, machineOpening;
    private Control machinePanel = null!;
    private Label machineTitle = null!;
    private LineEdit renameInput = null!;
    private Button renameApply = null!;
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
    private static int ShopChoices=>ShopEggs.Length+1+FruitKinds.Special.Length+GardenPlants.Shop.Length+TamagochiWear.All.Count;
    private int ShopFruitIndex=>shopColor-ShopEggs.Length-1;
    private int ShopSeedIndex=>shopColor-ShopEggs.Length-1-FruitKinds.Special.Length;
    private OptionButton bagFruits = null!, bagSeeds = null!;
    private Button takeFruitButton = null!, plantSeedButton = null!;
    private string bagCatalogKey="";
    private bool HeartFruitSelected=>shopColor==ShopEggs.Length;
    private Control shopPanel = null!;
    private Label shopText = null!;
    private FruitTree? heldFruit;
    private ToyCar? heldToy;
    private readonly Dictionary<Vector3,(float Growth,Vector3? GroundPosition,int Bites)[]> fruitGrowth=new();
    // U.8.5г: the Tamagochi a gift is handed to (any Tamagochi; reserved in its own layer).
    private TamagochiInteractionLayer? offeredTamagochi;
    // U.8.2: Mori's autonomy loop and its executors live in TamagochiAutonomyExecutor, like a resident's.
    // It is created HERE, where Mori's leisure used to be: its leisure and perch draw GD.Randf at
    // construction (leisure first, as the old field order did); nothing between them draws.
    // Game code uses it directly; the old field names are views of it in GardenGame.CheckCompatibility.cs.
    private readonly TamagochiAutonomyExecutor moriAutonomy=new(){Rest={TamagochiId="main"}};
    private TamagochiReservations bedSpaces=>Reservations;
    private TamagochiReservations islandSpaces=>Reservations;
    private GardenSky gardenSky=null!;
    private Vector3? FruitCarrier => heldFruit!=null && offerTime<=0 && eatTime<=0
        ? player.Position : null;
    private float machineLoad;
    private Vector3 machineTossStart;
    private bool machineThrowStarted;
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
    private bool paused, testMode;
    // The garden simulation context (Mori Garden and Coastal Cove): one step per update loop.
    internal readonly TamagochiSimulationContext GardenPhysiology=new("garden",TamagochiRestContext.Garden);
    // U.8.5ж: the main Tamagochi's physiology steps once per physics frame through its layer, as a
    // resident's (TamagochiInteractionLayer.StepPhysiology / EndPhysiologyFrame). StepMoriPhysiology stays
    // for checks and probes that step it before _PhysicsProcess: the frame then does not step it again.
    internal void StepMoriPhysiology(float dt)=>MainLayer.StepPhysiologyForCheck(dt);
    private void StepMainPhysiology(float dt){GardenPhysiology.BeginStep();pet.Physiology.Step(GardenPhysiology,dt);}
    private int frame;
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
        "--life-cycle-check", "--evolution-check",
        "--garden-observation-check",
        "--perception-check",
        "--presentation-authority-check",
        "--social-reactions-check",
        "--shared-rest-shells-check",
        "--courtship-lifecycle-check",
        "--academy-check",
        "--health-center-check",
        "--singing-check",
        "--drawing-check",
        "--dancing-check",
        "--hero-model-check",
        "--face-audit",
        "--editor-fixes-check",
        "--balcony-review", "--village-papers-check","--village-works-check", "--care-check", "--care-autonomy-check", "--garden-dump", "--plant-growth-check", "--station-check", "--station-preview", "--arrival-check", "--arrival-preview", "--arrival-preview=station", "--arrival-preview=hillside", "--arrival-views", "--arrival-walk", "--arrival-quiet", "--first-meeting-check", "--first-meeting-film", "--first-meeting-views", "--village-check", "--village-views", "--village-life-check", "--pet-preferences-check", "--requests-check", "--tag-game-check", "--menu-check", "--opening-check", "--meeting-check", "--together-check", "--cinema-check", "--hall-review", "--plaza-review", "--firefly-check", "--pastime-check", "--sprout-check", "--forecast-check", "--solid-check", "--academy-review", "--following-check", "--camp-check","--camp-review", "--characters-check", "--championship-check", "--karate-style-check", "--jewel-review", "--jewel-check", "--social-conflict-check", "--reconciliation-check", "--find-reactions-check", "--meadow-crossing-check", "--bath-check", "--sand-check", "--garden-weather-check", "--wear-check", "--isle-check", "--beach-check", "--sites-check", "--shrine-check", "--meadow-finds-check", "--journal-check", "--forage-check", "--campfire-check", "--journey-check", "--night-check", "--chase-check", "--rain-check", "--puddle-check", "--photo-check", "--hide-check", "--wind-check", "--grass-check", "--gift-check", "--bird-check", "--star-check", "--fish-check", "--long-walk-check", "--companion-walk-check",
        "--casual-social-check",
        "--garden-navigation-check",
        "--south-terrace-check",
        "--courtyard-check",
        "--flight-pose-check",
        "--mountain-check",
        "--carry-check","--shore-check",
        "--physiology-check",
        "--social-memory-check",
        "--player-actions-check",
        "--tamagochi-pair-matrix",
        "--water-jump-check",
        "--player-stars-check",
        "--water-check",
        "--gardens-check",
        "--portal-visual-review",
        "--pond-check",
        "--blocks-check",
        "--race-audit",
        "--race-stamina-audit",
        "--karate-audit",
        "--memory-diagnostics-check",
        "--learned-editor-check",
        "--personality-editor-check",
        "--tamagochi-vocal-check",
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
    // scenes started in parallel never share pet.json or tamagochi-editor-state.json in one user://smoke folder.
    private static string SmokeProfilePath()
    {
        string mode=OS.GetCmdlineUserArgs().FirstOrDefault(SmokeProfileArgs.Contains)?.TrimStart('-') ?? "review";
        return $"user://smoke/{mode}-{OS.GetProcessId()}/pet.json";
    }

    public override void _Ready()
    {
        courtship.States=actor=>actor is GardenEgg egg ? egg.Tamagochi : actor==friend ? pet : null;
        BindDrawingWorld();
        GetWindow().Title = "Mori: Garden Adventure";
        Words.DressLetters();if(OS.HasEnvironment("MORI_LANGUAGE"))Words.Speak(OS.GetEnvironment("MORI_LANGUAGE"));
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
            ReadHeroChoice(); // who the player is, before the relationships of an old save are read
            pet = testMode ? new PetState() : SaveStore.Load(savePath, out loadWarning);
            if(!testMode && !ArrivalWanted && pet.BirthMark==null && pet.IsEgg)pet.Expedition.FirstMeeting??=new(){OnWay=true}; // the very first game begins with the story
            if(!testMode)pet.BirthMark??=Guid.NewGuid().ToString("N");
            saveLoaded=true;
            if(!string.IsNullOrWhiteSpace(OS.GetEnvironment("MORI_SAVE_DIRECTORY")))
                GetWindow().Title="MoriGarden — Recovery copy · "+pet.Name+" · "+System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(savePath));
        }
        catch(Exception error) when(error is System.IO.IOException or ArgumentException or UnauthorizedAccessException)
        {ShowLoadFailure(error);return;}
        pet.Stadium.Cancel(); // Interrupted competitions return safely to the stadium, never claim an unfinished result.
        if (!testMode) editor=new TamagochiEditorBridge(System.IO.Path.GetDirectoryName(savePath)!);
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
        AddChild(gardenSky);gardenSky.SetLiving(zone==GardenZone.Garden);
        moriAutonomy.Rest.Spaces=bedSpaces; moriAutonomy.Rest.Actor=friend; moriAutonomy.IslandNap.Spaces=islandSpaces;
        EnsureGardenTrees();
        world = new Node3D(); AddChild(world); travel.Build(world,zone,pet);
        PopulateCultivatedPlants();
        PopulateEggs();
        RestoreEggShells();
        player = new CharacterBody3D { Position = new(0,0,5), Rotation = new(0,Mathf.Pi,0), CollisionLayer = 2, CollisionMask = Barrier.Walkers|Barrier.HeroLayer };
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
        friend = new CharacterBody3D { Position = new(1.8f,0,3), CollisionLayer = 0, CollisionMask = Barrier.Walkers };
        friend.AddToGroup("GardenTamagochi");
        friend.AddChild(TamagochiBodyShape.For(pet,Vector3.One).Collider());
        AddChild(friend);
        moriAutonomy.WanderTarget=friend.Position+Vector3.Left*2.4f;
        moriAutonomy.Roam=4;
        // U.8.5д: the spare splash particles of the garden's Tamagochi, made here (where the main Tamagochi's own
        // splashes were made), so no Tamagochi draws the global random stream for them later.
        var spareSplashes=new Node3D { Name="SpareSplashes",Visible=false };
        AddChild(spareSplashes);
        TamagochiWaterEffects.Prepare(spareSplashes,16);
        friendArt = BuildLifeArt();
        mainSwimSound=SwimAudio.Attach(friend);
        mainName=GardenArt.Sign(friend,pet.Name,new(0,.64f,0),Colors.White);
        cameraRig = new ThirdPersonCamera(); AddChild(cameraRig);
        camera = cameraRig.View; cameraRig.Follow(player.Position, 0, true);
        BuildUi();
        BuildTeamUi(); BuildJournalUi();
        BuildNeedsDebug();
        GetTree().AutoAcceptQuit = false;
        Notify(pet.IsEgg ? "Pick up the egg with E. Hold X to rock it, then set it down." : "Welcome back to the garden.", 7);
        StartGardenPerformance();
        if (loadWarning.Length > 0) Notify(loadWarning, 12);
        RestoreAcademyPresence();
        UpdateUi();
        if(!testMode)RestoreJourney();
        if(ArrivalWanted)EnterArrivalPreview();
        if(!testMode && OS.GetCmdlineUserArgs().Length==0){OpenTitle();PlayOpeningFilm();}
    }

    public override void _Process(double delta)
    {
        music.Request(WorldMusicController.Context(travel.AreaId(zone),stadium?.Race!=null,stadium?.Fight!=null,stadium?.ResultsReady==true,
            titleOpen && titleLeave<0,GardenIsDark(),stadium?.Race?.Course.Shape!=null,stadium is {Race:not null,ResultsReady:true}));
        music.Hushed=together.Tuneful && zone==GardenZone.Garden && together.Middle.DistanceTo(player.Position)<TamagochiTogether.TuneRange*.75f;
        SampleGardenPerformance();
        UpdateFpsCounter(delta);
        UpdateNeedsDebug((float)delta);
        expeditionTeam?.Discoveries.UpdateIndicator((float)delta,player.Position,camera,
            discoveryIndicatorsEnabled && !CampBusy && !PhotoActive && !HidePlaying && !paused && transition<0 && !teamUi.Choosing);
        var invitation=OnWalk && !paused && transition<0 && !teamUi.Choosing &&
            !memoriesOpen && !albumOpen && !JournalOpen && relationshipSubject==null && thinkTime<=0
            ? expeditionTeam?.Discoveries.PlayerInvitationButton : null;
        discoveryInvitationButton.Visible=invitation!=null;
        if(invitation!=null)discoveryInvitationButton.Text=invitation;
        if (RunCheckModeFrame(delta)) return;
        float dt = Math.Min((float)delta, .1f);
        if (!ArrivalSites.Is(zone) && !AdvanceSmokeFrame()) return;
        var profileStart=PerformanceTimestamp();
        PollTamagochiEditor(dt);
        MeasureGardenPhase("editor",profileStart);
        UpdateCompass((float)delta);
        teamUi.Update(expeditionTeam,!paused && transition<0 && !PhotoActive && !CampBusy);
        if(transition>=0 && JournalOpen)journal.Close();
        if(OnWalk && transition<0)WatchJournal(dt);
        AdvanceTitle(dt);
        if(!paused){AdvanceCinema(dt);WatchBamboo();}
        if (paused || teamUi.Choosing) return;
        if (transition >= 0) { AdvanceTransition(dt); return; }
        // G.3A: the academy's clock runs in active game time in every area (not while paused,
        // choosing a team or changing areas).
        AdvanceAcademyFrame(dt);
        if (zone is GardenZone.Garden or GardenZone.CoastalCove or GardenZone.MarbleIsle or GardenZone.Village)
        {
            AdvanceGardenAges(dt);
        }
        portalCooldown = Math.Max(0, portalCooldown - dt);
        time += dt; saveTimer += dt; messageTime -= dt;
        RefreshWardrobe(dt);
        AdvanceGardenWeather(dt);
        gardenSky.Advance(camp?.Clock ?? pet.GardenSeconds,zone is GardenZone.Garden or GardenZone.CoastalCove or GardenZone.MarbleIsle or GardenZone.Village);
        UpdateHorizon(dt);
        ImportedTamagochi.ApplyDevelopment(friendArt,pet);
        dashCooldown = Math.Max(0, dashCooldown - dt);
        dashTime = Math.Max(0, dashTime - dt);
        if (Held(Key.J)) cameraRig.Yaw += dt * 1.8f;
        if (Held(Key.L)) cameraRig.Yaw -= dt * 1.8f;
        if (Held(Key.I)) cameraRig.Pitch = Math.Min(.7f, cameraRig.Pitch + dt);
        if (Held(Key.K)) cameraRig.Pitch = Math.Max(cameraRig.MinimumPitch, cameraRig.Pitch - dt);
        cameraRig.Follow(racing ? friend.Position : player.Position, dt);
        RefreshPlantUi(dt);
        AdvancePhoto(dt);AdvanceHide(dt);
        if (testMode) PoseSmokeFrame();
        MissionPlayerPose();
        CheckPortals();AdvanceGathering();
        UpdateTrainingAnimals(dt);
        if (racing) UpdateRace(dt);
        if (friend.Visible && zone is (GardenZone.Garden or GardenZone.CoastalCove or GardenZone.MarbleIsle or GardenZone.Village))
            AdvanceMoriLife(dt);
        CheckAutosaveResult();
        if (saveTimer >= 20)
        {
            profileStart=PerformanceTimestamp();
            Autosave();
            MeasureGardenPhase("save",profileStart);
        }
        profileStart=PerformanceTimestamp();
        UpdateUi();AdvanceCamp(dt);AdvanceSupplies(dt);
        MeasureGardenPhase("hud",profileStart);
    }

    private double reservationSweep;
    public override void _PhysicsProcess(double delta)
    {
        long profileStart;
        PauseIdleGesturePresentations(paused || teamUi.Choosing || transition>=0 || StadiumBlocking);
        if(OS.GetCmdlineUserArgs().Contains("--personality-review")){ReviewPersonalityPhysics((float)delta);return;}
        if (StadiumBlocking && !paused && !teamUi.Choosing && transition<0) MainLayer.EndPhysiologyFrame((float)delta,friend.Visible); // the main Tamagochi's step in the stadium
        if (paused || teamUi.Choosing || transition >= 0 || StadiumBlocking) return;
        // Sessions whose participants were ended by their own executor (or by leaving the garden) close here.
        sharedSessions?.Tick();
        reservationSweep-=delta;
        if(reservationSweep<=0){Reservations.InvalidateUnavailable();reservationSweep=.5;}
        if ((!ShowingScene || cinema.HandsBack) && !StadiumBlocking && !racing && !shopOpen && !machineOpen && !machineOpening && relationshipSubject==null && !memoriesOpen && !specialMarksPanel.Visible && !albumOpen && !JournalOpen && !AcademyUiBlocking && !PhotoActive && !HideCounting && !CampBusy && !inspectCamera) MovePlayer((float)delta);
        foreach (var toy in GardenToys) toy.Advance((float)delta);
        if (zone is GardenZone.Garden or GardenZone.Village && musicGroup.Active)
            musicGroup.Advance((float)delta,pet,BallParticipants(),Array.Empty<TamagochiIntroductions.Candidate>(),GardenToys,PauseForSocial,allowStart:false);
        if (zone is GardenZone.Garden or GardenZone.Village && (ballGame.Active || GardenToys.Any(t=>t.IsBeachBall && t.PlayActor!=null)))
            ballGame.Advance((float)delta,pet,BallParticipants(),BallInviteCandidates(),GardenToys,PauseForSocial,socialReactions.Policy);
        CanInGarden?.Advance((float)delta);
        UpdatePetSession((float)delta);
        AdvanceFirstMeeting((float)delta);
        if(firstMeeting?.Playing==true){}else if(Camping)CampHeroPose((float)delta);else UpdatePickupPose((float)delta);
        profileStart=PerformanceTimestamp();
        UpdateEggs((float)delta);
        MeasureGardenPhase("residents",profileStart);
        UpdateOffering((float)delta);
        profileStart=PerformanceTimestamp();
        StepMainTamagochi((float)delta);
        MeasureGardenPhase("mori",profileStart);
        expeditionTeam?.Step((float)delta,player.Position,camera);
        MarkSand();
        if(expeditionTeam?.Photo.Shutter==true)photoPending=true;
        UpdateHeldCompanion();SmoothHeld();
        if(!Camping)expeditionTeam?.PushPlayer(player);
        AdvanceSiteMission((float)delta);
        TamagochiGroundDrawings.Advance((float)delta);
        AdvanceWildlife((float)delta);
        if (LivingGarden)
        {
            introductions.Advance((float)delta,pet,SocialCandidates,Save,allowStart:false);
            casualSocial.Advance((float)delta,pet,c=>CasualReady(c,continuing:true));
            tag.Advance((float)delta,pet,c=>CasualReady(c,continuing:true));
            together.Present(pet.GardenSeconds);together.Advance((float)delta,pet,c=>CasualReady(c,continuing:true));
            companionWalk.Advance((float)delta,pet,c=>CasualReady(c,continuing:true));
            sharedRest.Advance((float)delta,pet,c=>CasualReady(c,continuing:true));
            care.Advance((float)delta,pet,c=>CasualReady(c,continuing:true),activityClaims);
            AdvanceConflicts((float)delta);
            socialReactions.Advance((float)delta,pet,FreeSocialReaction);
            if(zone==GardenZone.Garden)courtship.Advance((float)delta,pet.GardenEggs.Count<12,LayGardenEgg,PairTamagochi,LayInheritedEgg);
        }
        UpdateMachineLoad((float)delta);
        foreach (var tree in GardenTrees)
            foreach(var slot in tree.Slots) slot.UpdateFruit((float)delta,MeadowWeather.Rain);
        if(CanCultivate)foreach(var flower in GardenFlowers)flower.Advance((float)delta,MeadowWeather.Rain,time);
        NotePlay();PushEggShells((float)delta);SyncEggShells();
        profileStart=PerformanceTimestamp();
        ResolveTamagochiContacts();
        MeasureGardenPhase("contacts",profileStart);
        AdvanceTamagochiMemories((float)delta);
    }

    private void ResolveTamagochiContacts()
    {
        var bodies=new List<TamagochiContacts.Member>();
        if (friend.Visible && pet.CanAct) bodies.Add(ContactMember(friend,friendArt,MainLayer.Held));
        foreach(var egg in GardenResidents)
            if (egg.Tamagochi?.CanAct==true) bodies.Add(ContactMember(egg,egg.Art,egg.IsCarried));
        // In the train and the ring they stand paw in paw, closer than they otherwise come.
        if(together.Close)for(int i=0;i<bodies.Count;i++)if(together.Uses(bodies[i].Body))bodies[i]=bodies[i] with{Radius=.14f,Offset=Vector3.Zero};
        TamagochiContacts.Resolve(bodies,zone==GardenZone.Garden ? ConflictTouched : null);
    }

    private static TamagochiContacts.Member ContactMember(CharacterBody3D body,Node3D art,bool fixedBody)
    {
        var axis=body.GlobalBasis*art.Basis.Y.Normalized();
        bool lying=Mathf.Abs(axis.Y)<.6f;
        var offset=lying ? new Vector3(axis.X,0,axis.Z).Normalized()*.17f : Vector3.Zero;
        return new(body,fixedBody,lying ? .28f : .17f,offset);
    }

    private Node3D BuildLifeArt()
    {
        var art=pet.CanAct ? GardenEgg.Paint(GardenArt.Creature(friend,false,pet.Form),pet,"Default") : GardenArt.LifeShell(friend,pet.IsEgg,pet.Genome);
        ImportedTamagochi.ApplyDevelopment(art,pet);
        if(mainName?.GetParent() is Node3D sign && sign!=friend)sign.Position=new(0,TamagochiFigure.SignOver(pet),0);
        return art;
    }

    // What the player hears when a cocoon closes or opens, about Mori and every other Pet alike.
    internal static string EvolutionNews(PetState state)=>state.InCocoon ? $"{state.Name} formed a cocoon{(state.ChaosCocoon ? " once more" : "")}. Give it a quiet moment to grow." :
        state.InChaosForm ? $"{state.Name} took the Chaos form! {state.Specialization} type and {state.Alignment} stay with it." :
        $"{state.Name} grew up! {state.Specialization} type{(state.Specialization==PetState.Normal ? ", good at a little of everything" : "")} · {state.Alignment}";
    internal void TellEvolution(PetState state)=>Notify(EvolutionNews(state),8);

    private void OnLifeChanged()
    {
        CancelLifeActivities(friend);
        moriAutonomy.Interests.Cancel(friend,friendArt);moriAutonomy.Leisure.Cancel(friendArt);moriAutonomy.Rest.Cancel();moriAutonomy.IslandNap.Cancel(friendArt);
        moriAutonomy.Perch.Cancel();moriAutonomy.Rising.Cancel();moriAutonomy.Touch.Cancel();moriAutonomy.FruitReaction.Interrupt(friendArt);MainLayer.Distress.Reset();MainLayer.Motion.Reset();
        moriAutonomy.NapRemaining=0;EndPetSession();
        friendArt.QueueFree();
        friendArt = BuildLifeArt();
        MainLayer.Asleep = false;
        moriAutonomy.SwimPlanned = false;
        moriAutonomy.CallRemaining = 0;
        moriAutonomy.Roam = 0;
        if (pet.InCocoon)
        {
            friend.Position = KeepInGarden(friend.Position);
            moriAutonomy.Water.Hide();
            TellEvolution(pet);
        }
        else if (!pet.Grown)
        {
            recentHatch=null; recentCardTime=8;
            Notify($"The egg hatched! Meet {pet.Name}.",8);
        }
        else TellEvolution(pet);
        Save();
    }
}
