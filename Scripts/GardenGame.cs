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
    private CpuParticles3D playerSplashes = null!, petSplashes = null!;
    private float chaoGait;
    private readonly ChaoMotion chaoMotion=new();
    private bool tossedMori;
    private MeshInstance3D playerWake = null!;
    private bool showStats, showBag;
    private float pettingTime, treeReachTime, petHoldElapsed;
    private bool petSession;
    private GardenEgg? pettedResident;
    private readonly ChaoTouch moriTouch=new();
    private readonly ChaoRising moriRising=new();
    private bool leapAfterRising;
    private FruitTree? shakingTree;
    private const float TreeActionDuration=FruitTree.ShakeDuration+.94f;
    private Panel hintPanel = null!;
    private Control bagPanel = null!;
    private Label bagText = null!;
    private Label favoritesLabel = null!;
    private readonly ChaoIntroductions introductions=new();
    private readonly ChaoBallGame ballGame=new();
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
    private float mainSwimBeat;
    private float offerLean;
    private const float HandoffDuration=.72f;
    private float pickupTime;
    private bool pickingItem;
    private Action? releaseObject;
    private Vector3 pickupStart;
    private const float PickupDuration = .58f;
    private MeshInstance3D wake = null!;
    private float callTime, swimTime;
    private int activity;
    private bool swimmingTrip, leavingWater;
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
    private bool zoneSwapped, carrying;
    private GardenZone petZone = GardenZone.Garden;
    private Vector3 petZonePosition = new(1.8f,0,3);
    private Label stats = null!, formLabel = null!, hint = null!, toast = null!, raceLabel = null!;
    private Label controlsHint=null!,cameraHint=null!;
    private Control gardenHudRoot=null!;
    private TrainingAnimal? heldAnimal;
    private GardenEgg? heldEgg, recentHatch, machineResident;
    private float recentCardTime, groundHold;
    private Label3D mainName = null!;
    private bool machineOpen, machineOpening;
    private PetState? machinePet;
    private Control machinePanel = null!;
    private Label machineTitle = null!;
    private LineEdit renameInput = null!;
    private Button renameApply = null!;
    private float mainEggShake, upsetTime;
    private bool mainEggCracked;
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
    private GardenEgg? offeredResident;
    private readonly ChaoRest moriRest=new();
    private readonly ChaoLeisure moriLeisure=new();
    private readonly IslandNap moriIslandNap=new();
    private readonly ChaoDistress moriDistress=new();
    private readonly ChaoVocal moriVoice=new();
    private readonly Dictionary<int,ChaoRest> bedSpaces=new();
    private readonly Dictionary<int,IslandNap> islandSpaces=new();
    private readonly FruitReaction moriFruitReaction=new();
    private GardenSky gardenSky=null!;
    private Vector3? FruitCarrier => heldFruit!=null && offerTime<=0 && eatTime<=0
        ? player.Position : null;
    private readonly ChaoInterests moriInterests=new();
    private readonly ChaoPillarVisit moriPillar=new();
    private readonly ChaoWander moriWander=new();
    private float balconyDelay=40;
    private float machineLoad;
    private Vector3 machineTossStart;
    private bool machineThrowStarted;
    private Vector3 throwVelocity;
    private bool moriInFlight;
    private float releasePose;
    private bool throwingPose, loweringMori;
    private Vector3 setDownFrom, setDownTo;
    private const float SetDownDuration = .46f;
    private AudioStreamPlayer music = null!;
    private AudioStreamPlayer machineChime = null!;
    private Button renameButton = null!;
    private readonly Vector3 kitchen = new(-5,0,4), bed = new(5,0,4);
    private float pushResistance;
    private float time, saveTimer, petCooldown, dashTime, dashCooldown, messageTime, wanderTime;
    private bool sleeping, following, paused, testMode;
    private float napRemaining;
    private int frame;
    private Vector3 wanderTarget;
    private string savePath = "";

    public override void _Ready()
    {
        GetWindow().Title = "Mori: Garden Adventure";
        var loop = AudioStreamWav.LoadFromFile(ProjectSettings.GlobalizePath("res://Audio/garden-loop.wav"));
        if (loop != null)
        {
            loop.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            loop.LoopEnd = loop.GetLength() > 0 ? Mathf.RoundToInt((float)loop.GetLength()*loop.MixRate) : 0;
            music = new AudioStreamPlayer { Stream=loop, VolumeDb=-18, Autoplay=true };
            AddChild(music);
        }
        meadowReview=OS.GetCmdlineUserArgs().Contains("--meadow-review") || OS.GetCmdlineUserArgs().Contains("--water-review");
        string? wildlifeMode=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a is "--wildlife-check" or "--wildlife-review" or "--wildlife-inspect");
        string? personalityMode=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a is "--personality-check" or "--personality-review" or "--personality-inspect");
        string? stadiumMode=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a is "--stadium-check" or "--stadium-review" or "--stadium-inspect");
        testMode = OS.GetCmdlineUserArgs().Contains("--casual-social-check") || OS.GetCmdlineUserArgs().Contains("--memory-diagnostics-check") || OS.GetCmdlineUserArgs().Contains("--learned-editor-check") || OS.GetCmdlineUserArgs().Contains("--personality-editor-check") || OS.GetCmdlineUserArgs().Contains("--chao-vocal-check") || OS.GetCmdlineUserArgs().Contains("--idle-gesture-check") || OS.GetCmdlineUserArgs().Contains("--expression-integration-check") || OS.GetCmdlineUserArgs().Contains("--daily-rhythm-check") || OS.GetCmdlineUserArgs().Contains("--activity-habits-check") || OS.GetCmdlineUserArgs().Contains("--partner-preferences-check") || OS.GetCmdlineUserArgs().Contains("--place-preferences-check") || OS.GetCmdlineUserArgs().Contains("--learned-check") || OS.GetCmdlineUserArgs().Contains("--personality-decisions-check") || OS.GetCmdlineUserArgs().Contains("--activity-check") || OS.GetCmdlineUserArgs().Contains("--needs-check") || OS.GetCmdlineUserArgs().Contains("--stats-inspect") || stadiumMode!=null || personalityMode!=null || wildlifeMode!=null || meadowReview || OS.GetCmdlineUserArgs().Contains("--smoke-test") || OS.GetCmdlineUserArgs().Contains("--team-review") || OS.GetCmdlineUserArgs().Contains("--discovery-review") || OS.GetCmdlineUserArgs().Contains("--greenhouse-review") || OS.GetCmdlineUserArgs().Contains("--greenhouse-inspect") || OS.GetCmdlineUserArgs().Contains("--greenhouse-check");
        savePath = ProjectSettings.GlobalizePath(personalityMode!=null ? $"user://{personalityMode[2..]}/pet.json" : wildlifeMode!=null ? $"user://{wildlifeMode[2..]}/pet.json" : OS.GetCmdlineUserArgs().Contains("--greenhouse-check") ? "user://greenhouse-check/pet.json" : OS.GetCmdlineUserArgs().Contains("--greenhouse-inspect") ? "user://greenhouse-inspect/pet.json" : OS.GetCmdlineUserArgs().Contains("--greenhouse-review") ? "user://greenhouse-review/pet.json" : OS.GetCmdlineUserArgs().Contains("--discovery-review") ? "user://discovery-review/pet.json" : testMode ? "user://smoke/pet.json" : "user://pet.json");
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
        moriRest.Spaces=bedSpaces; moriIslandNap.Spaces=islandSpaces;
        EnsureGardenTrees();
        world = new Node3D(); AddChild(world); travel.Build(world,zone,pet);
        PopulateEggs();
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
        playerWake = GardenArt.Shape(player,new TorusMesh { InnerRadius=.48f,OuterRadius=.52f },
            new(0,.116f,0),Vector3.One,new("92bac2"));
        playerWake.Hide();
        playerSplashes = CreateSplashes(player);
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
        wake = GardenArt.Shape(friend,new TorusMesh { InnerRadius=.14f,OuterRadius=.17f },new(0,.017f,0),Vector3.One,new("92bac2"));
        wake.Hide();
        petSplashes = CreateSplashes(friend);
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
        if (loadWarning.Length > 0) Notify(loadWarning, 12);
        UpdateUi();
    }

    public override void _Process(double delta)
    {
        UpdateNeedsDebug((float)delta);
        if(OS.GetCmdlineUserArgs().Contains("--casual-social-check")){RunCasualSocialChecks();return;}
        if(OS.GetCmdlineUserArgs().Contains("--memory-diagnostics-check")){RunMemoryDiagnosticChecks();return;}
        if(OS.GetCmdlineUserArgs().Contains("--learned-editor-check")){RunLearnedEditorChecks();return;}
        if(OS.GetCmdlineUserArgs().Contains("--personality-editor-check")){RunPersonalityEditorChecks();return;}
        if(OS.GetCmdlineUserArgs().Contains("--chao-vocal-check")){RunVocalChecks();return;}
        if(OS.GetCmdlineUserArgs().Contains("--idle-gesture-check")){RunIdleGestureChecks();return;}
        if(OS.GetCmdlineUserArgs().Contains("--expression-integration-check")){RunExpressionIntegrationCheck();return;}
        if(OS.GetCmdlineUserArgs().Contains("--daily-rhythm-check")){RunDailyRhythmChecks();return;}
        if(OS.GetCmdlineUserArgs().Contains("--activity-habits-check") || OS.GetCmdlineUserArgs().Contains("--partner-preferences-check")){RunPartnerChecks();return;}
        if(OS.GetCmdlineUserArgs().Contains("--place-preferences-check")){RunPlaceChecks();return;}
        if(OS.GetCmdlineUserArgs().Contains("--learned-check")){RunLearnedCheckMode();return;}
        if(OS.GetCmdlineUserArgs().Contains("--personality-decisions-check")){RunPersonalityDecisionCheck();return;}
        if(OS.GetCmdlineUserArgs().Contains("--activity-check")){RunActivityCheckMode();return;}
        if(OS.GetCmdlineUserArgs().Contains("--needs-check")){RunNeedsSceneCheck();return;}
        if(OS.GetCmdlineUserArgs().Contains("--recovery-check") && CheckRecoveryScene())return;
        if(OS.GetCmdlineUserArgs().Contains("--stats-inspect"))InspectStatistics();
        if(OS.GetCmdlineUserArgs().Contains("--stadium-inspect"))InspectStadium();
        if(OS.GetCmdlineUserArgs().Contains("--stadium-review")){try{ReviewStadium((float)delta);}catch(Exception ex){GD.PushError("STADIUM_REVIEW_FAILED: "+ex);GetTree().Quit(1);}return;}
        if(OS.GetCmdlineUserArgs().Contains("--stadium-check")){RunStadiumCheckMode();return;}
        if(OS.GetCmdlineUserArgs().Contains("--personality-inspect"))InspectPersonality();
        if(OS.GetCmdlineUserArgs().Contains("--personality-review"))
        {try{ReviewPersonality((float)delta);}catch(Exception ex){GD.PushError("PERSONALITY_REVIEW_FAILED: "+ex);GetTree().Quit(1);}return;}
        if(OS.GetCmdlineUserArgs().Contains("--personality-check")){RunPersonalityCheckMode();return;}
        if(OS.GetCmdlineUserArgs().Contains("--wildlife-inspect"))InspectWildlife();
        if(OS.GetCmdlineUserArgs().Contains("--wildlife-review"))
        {
            try{ReviewWildlife((float)delta);}catch(Exception ex){GD.PushError("WILDLIFE_REVIEW_FAILED: "+ex);GetTree().Quit(1);}return;
        }
        if(OS.GetCmdlineUserArgs().Contains("--wildlife-check")){RunWildlifeCheckMode();return;}
        if(OS.GetCmdlineUserArgs().Contains("--greenhouse-check")){RunGreenhouseCheckMode();return;}
        if(OS.GetCmdlineUserArgs().Contains("--greenhouse-inspect"))InspectGreenhouse();
        if(OS.GetCmdlineUserArgs().Contains("--greenhouse-review")) { ReviewGreenhouse((float)delta);return; }
        if(OS.GetCmdlineUserArgs().Contains("--discovery-review")) { ReviewDiscoveries((float)delta);return; }
        if(OS.GetCmdlineUserArgs().Contains("--team-review")) { ReviewExpeditionTeam((float)delta);return; }
        if(meadowReview)
        {
            if(OS.GetCmdlineUserArgs().Contains("--water-review")) { ReviewWaters(); return; }
            if(reviewFrame==0) { carrying=false; SwitchZone(GardenZone.Expedition); }
            ReviewMeadow(); return;
        }
        float dt = Math.Min((float)delta, .1f);
        if (testMode && ++frame == 12)
        {
            try { RunSmokeChecks(); }
            catch (Exception ex) { GD.PushError("SMOKE_FAILED: " + ex); GetTree().Quit(1); return; }
        }
        if (testMode && frame == 90)
        {
            GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://artifacts/garden.png"));
        }
        if (testMode && frame is 104 or 114)
            GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath(
                $"res://artifacts/{(frame==104 ? "synthesizer" : "electric-guitar")}.png"));
        if (testMode && frame==120)
        {
            carrying=true; SwitchZone(GardenZone.CoastalCove); carrying=false;
            player.Position=new(1,0,-3); cameraRig.Yaw=Mathf.Pi-.35f; cameraRig.Distance=10; cameraRig.Follow(player.Position,0,true);
        }
        if (testMode && frame==130)
        {
            GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://artifacts/coastal-cove.png"));
        }
        if (testMode && frame==131) { carrying=true; SwitchZone(GardenZone.Garden); carrying=false; }
        if (testMode && frame is 145 or 155 or 165)
            GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath(
                $"res://artifacts/{(frame==145 ? "flute-grip" : frame==155 ? "mountain-room" : "waterfall-passage")}.png"));
        if (testMode && frame is 177 or 189 or 201 or 209)
            GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath(
                $"res://artifacts/{(frame==177 ? "rattle-grip" : frame==189 ? "parrot" : frame==201 ? "wading-steps" : "happy-eyes")}.png"));
        if (testMode && frame is 220 or 239)
            GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath(
                $"res://artifacts/cave-exterior-{(frame==220 ? "left" : "right")}.png"));
        if (testMode && frame is 254 or 269 or 289)
            GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath(
                $"res://artifacts/{(frame==254 ? "gorilla" : frame==269 ? "drums" : "crawling-chao")}.png"));
        if (testMode) PreviewExpedition();
        if (testMode && frame==311)
        {
            GD.Print("SMOKE_OK: scene, interactions, evolution, music, swimming, save, grips, petting, mountain room; screenshots captured");
            GetTree().Quit();
        }
        if (testMode && frame is 24 or 34 or 44)
            GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath(
                $"res://artifacts/{(frame==24 ? "sleep-left" : frame==34 ? "sleep-right" : "sky-rest")}.png"));
        if (testMode && frame == 45) { SwitchZone(GardenZone.Lobby); SetPreviewPosition(); }
        if (testMode && frame == 55)
        {
            GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://artifacts/lobby.png"));
            SwitchZone(GardenZone.Stadium); SetPreviewPosition();
        }
        if (testMode && frame == 65)
        {
            GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://artifacts/stadium.png"));
            SwitchZone(GardenZone.Garden); SetPreviewPosition();
        }
        editorClock+=dt;
        if (editor!=null && editorClock>=.45f)
        {
            editorClock=0;
            try
            {
                var roster=new Dictionary<string,PetState> { ["main"]=pet };
                foreach (var egg in pet.GardenEggs)
                    if (egg.Hatched && egg.Chao!=null) roster.TryAdd(egg.Id,egg.Chao);
                var edited=editor.Poll(roster,!introductions.Active && !racing && transition<0 && offerTime<=0 && thinkTime<=0 && eatTime<=0 && !moriInFlight,EditorRhythmContext,ExpressionDiagnostics,CasualSocialDiagnostics);
                if (edited!=null)
                {
                    if (editor.EditedTarget!="main")
                    {
                        var entry=pet.GardenEggs.Find(egg=>egg.Id==editor.EditedTarget);
                        if (entry!=null)
                        {
                            bool changedArt=entry.Chao?.Form!=edited.Form || entry.Chao?.LifeStage!=edited.LifeStage;
                            entry.Chao=edited;
                            if (changedArt)
                                world.GetChildren().OfType<GardenEgg>().FirstOrDefault(egg=>egg.Data==entry)?.RefreshArt();
                            if (machineResident?.Data==entry) machinePet=edited;
                        }
                    }
                    else
                    {
                        bool changedArt=pet.Form!=edited.Form || pet.LifeStage!=edited.LifeStage;
                        pet=edited;
                        if (machinePet!=null && machineResident==null) machinePet=pet;
                        if (changedArt)
                        {
                            casualSocial.Cancel(friend, "Visual model replaced");
                            friendArt.QueueFree();
                            friendArt=BuildLifeArt();
                        }
                    }
                    RebindGardenExecutors(editor.EditedTarget,edited);
                    expeditionTeam?.RefreshStates(pet);
                    SiteMission?.RefreshOwner(pet);
                    Save();
                    UpdateUi();
                }
            }
            catch (System.IO.IOException ex) { GD.PushWarning(ex.Message); }
        }
        teamUi.Update(expeditionTeam,!paused && transition<0);
        if (paused || teamUi.Choosing) return;
        if (transition >= 0) { AdvanceTransition(dt); return; }
        if (zone is GardenZone.Garden or GardenZone.CoastalCove)
        {
            pet.GardenSeconds+=dt;
            if (friend.Visible && !pet.IsEgg) pet.AgeSeconds+=dt;
            foreach (var egg in pet.GardenEggs)
                if (zone==GardenZone.Garden && egg.Hatched && egg.Chao is { IsEgg:false } chao) chao.AgeSeconds+=dt;
            foreach (var resident in world.GetChildren().OfType<GardenEgg>()) resident.AdvanceGrowth(dt);
        }
        portalCooldown = Math.Max(0, portalCooldown - dt);
        time += dt; saveTimer += dt; messageTime -= dt;
        gardenSky.Advance(pet.GardenSeconds,zone is GardenZone.Garden or GardenZone.CoastalCove);
        ImportedChao.ApplyDevelopment(friendArt,pet);
        petCooldown = Math.Max(0, petCooldown - dt);
        dashCooldown = Math.Max(0, dashCooldown - dt);
        dashTime = Math.Max(0, dashTime - dt);
        if (friend.Visible && pet.CanAct) pet.Tick(dt,sleeping || moriIslandNap.IsNapping);
        if (Held(Key.J)) cameraRig.Yaw += dt * 1.8f;
        if (Held(Key.L)) cameraRig.Yaw -= dt * 1.8f;
        if (Held(Key.I)) cameraRig.Pitch = Math.Min(.7f, cameraRig.Pitch + dt);
        if (Held(Key.K)) cameraRig.Pitch = Math.Max(-.08f, cameraRig.Pitch - dt);
        cameraRig.Follow(racing ? friend.Position : player.Position, dt);
        if (testMode && frame is >=15 and <=44)
        {
            friend.Position=new(13,0,12); friend.Rotation=Vector3.Zero;
            if (frame<35) ImportedChao.SleepPose(friendArt,frame<25 ? 8 : 20,90);
            else ImportedChao.CloudPose(friendArt,frame/10f);
            camera.GlobalPosition=friend.Position+new Vector3(.62f,.65f,.67f);
            camera.LookAt(friend.Position+Vector3.Up*.17f);
        }
        if (testMode && frame is >=95 and <=114)
        {
            friend.Position=new(13,0,12); friend.Rotation=Vector3.Zero;
            string name=frame<105 ? "Synthesizer" : "ElectricGuitar";
            var prop=world.GetNode<ToyCar>(name);
            if (frame is 95 or 105)
            {
                foreach(var item in world.GetChildren().OfType<ToyCar>()) item.CancelPlay(friend);
                prop.BeginPlay(friend,new PetState { Fun=30 });
            }
            prop.PlayPose(friend,friendArt);
            friendArt.GetNode<EmotionOrb>("MoodOrb").SetIdea("",true);
            camera.GlobalPosition=friend.Position+new Vector3(.55f,.72f,.67f);
            camera.LookAt(friend.Position+new Vector3(0,.18f,.05f));
        }
        if (testMode && frame is >=132 and <=145)
        {
            friend.Position=new(13,0,12); friend.Rotation=Vector3.Zero;
            var prop=world.GetNode<ToyCar>("Flute");
            if (frame==132) prop.BeginPlay(friend,new PetState { Fun=20 });
            prop.PlayPose(friend,friendArt);
            camera.GlobalPosition=friend.Position+new Vector3(.5f,.46f,.55f);
            camera.LookAt(friend.Position+new Vector3(0,.20f,.05f));
        }
        if (testMode && frame is >=146 and <=165)
        {
            player.Position=new(-10.8f,0,-22.8f);
            camera.GlobalPosition=frame<=155 ? new(-10.1f,1.45f,-21.6f) : new(-8,2,-13.6f);
            camera.LookAt(frame<=155 ? new(-12.6f,.5f,-23) : new(-11,1.2f,-18));
        }
        if (testMode && frame is >=166 and <=177)
        {
            friend.Position=new(13,0,12); friend.Rotation=Vector3.Zero;
            var prop=world.GetNode<ToyCar>("Rattle");
            if (frame==166)
            {
                foreach(var item in world.GetChildren().OfType<ToyCar>()) item.CancelPlay(friend);
                prop.BeginPlay(friend,new PetState { Fun=20 });
            }
            prop.PlayPose(friend,friendArt);
            camera.GlobalPosition=friend.Position+new Vector3(.5f,.44f,.6f);
            camera.LookAt(friend.Position+Vector3.Up*.20f);
        }
        if (testMode && frame is >=178 and <=189)
        {
            var parrot=world.GetNode<TrainingAnimal>("Parrot");
            if (frame==178) parrot.UpdateAnimal(40,time,false);
            camera.GlobalPosition=parrot.Position+parrot.Basis*new Vector3(.39f,.33f,.48f);
            camera.LookAt(parrot.Position+Vector3.Up*.17f);
        }
        if (testMode && frame is >=190 and <=201)
        {
            player.Position=GardenArt.Pond+new Vector3(4,-.30f,4); player.Rotation=Vector3.Zero;
            playerArt.Position=playerArt.Rotation=Vector3.Zero;
            avatarWalk?.Step(.10f,2.33f,true,false,0,true); avatarWalk?.Arms(false,0,0);
            camera.GlobalPosition=player.Position+new Vector3(1.7f,1.0f,2.2f);
            camera.LookAt(player.Position+Vector3.Up*.65f);
        }
        if (testMode && frame is >=202 and <=209)
        {
            if (frame==202) foreach(var item in world.GetChildren().OfType<ToyCar>()) item.CancelPlay(friend);
            friend.Position=new(13,0,12); friend.Rotation=Vector3.Zero;
            var orb=friendArt.GetNode<EmotionOrb>("MoodOrb");
            orb.SetDistressed(false); orb.WaitForPetting(); orb.SetIdea("",true);
            ImportedChao.MovePose(friendArt,0,false,false,false,false,false,false);
            camera.GlobalPosition=friend.Position+new Vector3(.22f,.34f,.58f);
            camera.LookAt(friend.Position+Vector3.Up*.26f);
        }
        if (testMode && frame is >=210 and <=239)
        {
            player.Position=new(0,0,5);
            camera.GlobalPosition=frame<=220 ? new(-21,3,-16) : new(-3,4,-14);
            camera.LookAt(new(-11,2.4f,-22));
        }
        if (testMode && frame is >=240 and <=254)
        {
            var animal=world.GetNode<TrainingAnimal>("Gorilla");
            if (frame==240) animal.UpdateAnimal(40,time,false);
            camera.GlobalPosition=animal.Position+animal.Basis*new Vector3(.5f,.38f,.62f);
            camera.LookAt(animal.Position+Vector3.Up*.18f);
        }
        if (testMode && frame is >=255 and <=269)
        {
            friend.Position=new(13,0,12); friend.Rotation=Vector3.Zero;
            var drums=world.GetNode<ToyCar>("Drums");
            if (frame==255)
            {
                foreach(var item in world.GetChildren().OfType<ToyCar>()) item.CancelPlay(friend);
                pet.Run=80; drums.BeginPlay(friend,new PetState { Fun=20 });
                friendArt.GetNode<EmotionOrb>("MoodOrb").WaitForPetting();
            }
            drums.PlayPose(friend,friendArt);
            camera.GlobalPosition=friend.Position+new Vector3(.55f,.58f,.67f);
            camera.LookAt(friend.Position+Vector3.Up*.17f);
        }
        if (testMode && frame is >=270 and <=289)
        {
            if (frame==270) foreach(var item in world.GetChildren().OfType<ToyCar>()) item.CancelPlay(friend);
            pet.Run=0; ImportedChao.ApplyDevelopment(friendArt,pet);
            friend.Position=new(13,0,12+(frame-270)*.006f); friend.Rotation=Vector3.Zero;
            ImportedChao.MovePose(friendArt,(frame-270)*.20f,true,false,false,false,false,false);
            camera.GlobalPosition=friend.Position+new Vector3(.50f,.40f,.67f);
            camera.LookAt(friend.Position+new Vector3(0,.18f,.15f));
        }
        MissionPlayerPose();
        CheckPortals();
        UpdateTrainingAnimals(dt);
        if (racing) UpdateRace(dt);
        if (friend.Visible && zone is (GardenZone.Garden or GardenZone.CoastalCove) && !pet.IsEgg && pet.AdvanceLife(dt))
            OnLifeChanged();
        if (saveTimer >= 20) Save();
        UpdateUi();
    }

    public override void _PhysicsProcess(double delta)
    {
        PauseIdleGesturePresentations(paused || teamUi.Choosing || transition>=0 || StadiumBlocking);
        if(OS.GetCmdlineUserArgs().Contains("--personality-review")){ReviewPersonalityPhysics((float)delta);return;}
        if (paused || teamUi.Choosing || transition >= 0 || StadiumBlocking) return;
        if (!StadiumBlocking && !racing && !shopOpen && !machineOpen && !machineOpening && relationshipSubject==null && !memoriesOpen) MovePlayer((float)delta);
        foreach (var toy in world.GetChildren().OfType<ToyCar>()) toy.Advance((float)delta);
        if (zone==GardenZone.Garden)
            musicGroup.Advance((float)delta,pet,BallParticipants(),SocialCandidates(true),world.GetChildren().OfType<ToyCar>(),PauseForSocial,allowStart:false);
        if (zone==GardenZone.Garden)
            ballGame.Advance((float)delta,pet,BallParticipants(),SocialCandidates(true),world.GetChildren().OfType<ToyCar>(),PauseForSocial);
        CanInGarden?.Advance((float)delta);
        UpdatePetSession((float)delta);
        UpdatePickupPose((float)delta);
        UpdateEggs((float)delta);
        UpdateOffering((float)delta);
        MoveFriend((float)delta);
        expeditionTeam?.Step((float)delta,player.Position,camera);
        expeditionTeam?.PushPlayer(player);
        AdvanceSiteMission((float)delta);
        AdvanceWildlife((float)delta);
        if (zone==GardenZone.Garden)
        {
            introductions.Advance((float)delta,pet,SocialCandidates,Save,allowStart:false);
            casualSocial.Advance((float)delta,pet,c=>CasualReady(c,continuing:true));
            courtship.Advance((float)delta,pet.GardenEggs.Count<12,LayGardenEgg,PairChao);
        }
        UpdateMachineLoad((float)delta);
        foreach (var tree in world.GetChildren().OfType<FruitTree>())
            foreach(var slot in tree.Slots) slot.UpdateFruit((float)delta);
        ResolveChaoContacts();
        AdvanceChaoMemories((float)delta);
    }

    private void ResolveChaoContacts()
    {
        var bodies=new List<ChaoContacts.Member>();
        if (friend.Visible && pet.CanAct) bodies.Add(ContactMember(friend,friendArt,carrying));
        foreach(var egg in world.GetChildren().OfType<GardenEgg>())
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

    private Node3D BuildLifeArt() => pet.CanAct
        ? GardenArt.Creature(friend,false,pet.Form) : GardenArt.LifeShell(friend,pet.IsEgg);

    private static string FormName(string form) => form switch
    {
        "tide" => "Tide", "swift" => "Swift", "stone" => "Stone",
        "comet" => "Comet", "bloom" => "Blossom", _ => "Sprout"
    };

    private void OnLifeChanged()
    {
        moriInterests.Cancel(friend,friendArt); moriLeisure.Cancel(friendArt);
        casualSocial.Cancel(friend, "Visual model replaced");
        friendArt.QueueFree();
        friendArt = BuildLifeArt();
        sleeping = false;
        swimmingTrip = false;
        callTime = 0;
        wanderTime = 0;
        if (pet.InCocoon)
        {
            friend.Position = KeepInGarden(friend.Position);
            wake.Hide();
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

    private static bool Held(Key key) => Input.IsPhysicalKeyPressed(key);
    private static Vector2 MovementAxes() => new(
        (Held(Key.D) || Held(Key.Right) ? 1 : 0) - (Held(Key.A) || Held(Key.Left) ? 1 : 0),
        (Held(Key.S) || Held(Key.Down) ? 1 : 0) - (Held(Key.W) || Held(Key.Up) ? 1 : 0));

    private Vector3 HandPosition()
    {
        Vector3 forward=Vector3.Back.Rotated(Vector3.Up,player.Rotation.Y);
        return avatarWalk?.Grip() is Vector3 grip ? grip+forward*.075f+Vector3.Up*.025f :
            player.Position+new Vector3(0,.86f,.69f).Rotated(Vector3.Up,player.Rotation.Y);
    }

    private Vector3 ThrowImpulse()
    {
        Vector3 direction = cameraRig.RelativeDirection(MovementAxes());
        if (direction.IsZeroApprox()) direction=player.Basis.Z;
        return direction*6.2f+Vector3.Up*4.6f;
    }

    private void LoadAvatar()
    {
        const string path = "res://Assets/player-city.glb";
        var document = new GltfDocument();
        var state = new GltfState();
        if (document.AppendFromFile(ProjectSettings.GlobalizePath(path),state) != Error.Ok)
        {
            GD.PushError("The new player model could not be loaded.");
            return;
        }
        var scene = document.GenerateScene(state) as Node3D;
        if (scene == null) return;
        foreach (var child in playerArt.GetChildren().OfType<Node3D>()) child.Hide();
        importedAvatar = new Node3D { Name = "ImportedAvatar" };
        playerArt.AddChild(importedAvatar);
        importedAvatar.AddChild(scene);
        avatarWalk = AvatarWalk.FromScene(scene);
        // The avatar's bind-pose soles are 8.6 cm above its authored origin.
        importedAvatar.Position=Vector3.Down*.086f;
    }

}
