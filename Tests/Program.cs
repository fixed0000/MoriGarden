using System.Linq;
using System;
using System.IO;
using Mori;

if(args.Length==3 && args[0]=="--audit-recovery") { SaveRecoveryChecks.Audit(args[1],args[2]);return; }
if(Array.IndexOf(args,"--expedition-distribution")>=0){Console.WriteLine(ExpeditionDecisionDistribution.Run());return;}
if(Array.IndexOf(args,"--garden-subtype-distribution")>=0){GardenSubtypeDistribution.Run();return;}
if(args.Length>0 && args[0]=="--jewel-balance"){JewelBalance.Report(args.Length>1 ? int.Parse(args[1]) : 40,args.Length>2 ? args[2] : "");return;}
int checks = 0;
void Check(bool condition, string label)
{
    if (!condition) throw new Exception(label);
    Console.WriteLine("PASS " + label); checks++;
}
if(Array.IndexOf(args,"--care-check")>=0){TamagochiCareChecks.Run(Check);Console.WriteLine($"CARE_UNIT_OK {checks}");return;}
if(Array.IndexOf(args,"--plant-growth-check")>=0){GardenPlantChecks.Run(Check);Console.WriteLine($"PLANT_UNIT_OK {checks}");return;}
if(Array.IndexOf(args,"--singing-check")>=0){TamagochiSingingChecks.Run(Check);Console.WriteLine($"SINGING_UNIT_OK {checks}");return;}
if(args.Length==2 && args[0]=="--drawing-sheets"){TamagochiDrawingChecks.ModelDemo(args[1]);return;}
if(Array.IndexOf(args,"--drawing-check")>=0){TamagochiDrawingChecks.Run(Check);Console.WriteLine($"DRAWING_UNIT_OK {checks}");return;}
if(Array.IndexOf(args,"--dancing-check")>=0){TamagochiDancingChecks.Run(Check);Console.WriteLine($"DANCING_UNIT_OK {checks}");return;}
if(Array.IndexOf(args,"--decision-integration-check")>=0)
{
    TamagochiDecisionIntegrationChecks.Run(Check);
    TamagochiDeliberationChecks.Run(Check);ExpeditionCoreChecks.Run(Check);GardenDecisionChecks.Run(Check);
    Console.WriteLine($"DECISION_INTEGRATION_OK {checks}");return;
}
if(Array.IndexOf(args,"--action-lifecycle-check")>=0)
{
    TamagochiActionLifecycleChecks.Run(Check);
    Console.WriteLine($"ACTION_LIFECYCLE_OK {checks}");return;
}
if(Array.IndexOf(args,"--shared-action-check")>=0)
{
    TamagochiSharedActionChecks.Run(Check);
    Console.WriteLine($"SHARED_ACTION_OK {checks}");return;
}
if(Array.IndexOf(args,"--reservation-check")>=0)
{
    TamagochiReservationChecks.Run(Check);
    Console.WriteLine($"RESERVATION_OK {checks}");return;
}
if(Array.IndexOf(args,"--garden-core-check")>=0)
{
    GardenDecisionChecks.Run(Check);
    IndividualityChecks.Run(Check);ObservationChecks.Run(Check);ToyAutonomyChecks.Run(Check);EggShellEquipmentChecks.Run(Check);
    Console.WriteLine($"GARDEN_CORE_OK {checks}");return;
}
if(Array.IndexOf(args,"--expedition-core-check")>=0)
{
    ExpeditionCoreChecks.Run(Check);
    DiscoveryChecks.Run(Check); GreenhouseChecks.Run(Check);
    Console.WriteLine($"EXPEDITION_CORE_OK {checks}");return;
}
if(Array.IndexOf(args,"--deliberation-check")>=0)
{
    TamagochiDeliberationChecks.Run(Check);
    DiscoveryChecks.Run(Check); GreenhouseChecks.Run(Check);
    Console.WriteLine($"DELIBERATION_OK {checks}");return;
}
if(Array.IndexOf(args,"--decision-engine-check")>=0)
{
    TamagochiDecisionChecks.Run(Check);
    PersonalityModelChecks.Run(Check); PersonalityDecisionChecks.Run(Check);
    ActivitySelectionChecks.Run(Check); ActivityHabitChecks.Run(Check); DailyRhythmChecks.Run(Check);
    SocialReactionChecks.Run(Check); TamagochiCompanionWalkChecks.Run(Check); TagChecks.Run(Check); ConflictChecks.Run(Check); ReconciliationChecks.Run(Check); FindReactionChecks.Run(Check); JournalChecks.Run(Check); ToyAutonomyChecks.Run(Check);
    TamagochiGroundNavigationChecks.Run(Check); PersonalityEditorChecks.Run(Check); EditorFixChecks.Run(Check);
    Console.WriteLine($"DECISION_ENGINE_OK {checks}");return;
}
if(Array.IndexOf(args,"--garden-decision-baseline")>=0){Console.WriteLine(GardenDecisionBaseline.Run());return;}
if(Array.IndexOf(args,"--navigation-check")>=0){TamagochiGroundNavigationChecks.Run(Check);Console.WriteLine($"NAVIGATION_OK {checks}");return;}
if(Array.IndexOf(args,"--jump-profile-check")>=0){JumpProfileChecks.Run(Check);Console.WriteLine($"JUMP_PROFILE_OK {checks}");return;}
if(Array.IndexOf(args,"--ground-movement-check")>=0){GroundMovementChecks.Run(Check);Console.WriteLine($"GROUND_MOVEMENT_OK {checks}");return;}
if(Array.IndexOf(args,"--stat-normalization-check")>=0){StatNormalizationChecks.Run(Check);Console.WriteLine($"STAT_NORMALIZATION_OK {checks}");return;}
if(Array.IndexOf(args,"--climbing-check")>=0){ClimbingChecks.Run(Check);SportsChecks.Run(Check);Console.WriteLine($"CLIMBING_PURE_OK {checks}");return;}
if(Array.IndexOf(args,"--toy-autonomy-check")>=0){ToyAutonomyChecks.Run(Check);Console.WriteLine($"TOY_AUTONOMY_PURE_OK {checks}");return;}
if(Array.IndexOf(args,"--shell-equipment-check")>=0){EggShellEquipmentChecks.Run(Check);Console.WriteLine($"SHELL_EQUIPMENT_PURE_OK {checks}");return;}
if(args.Length==3 && args[0]=="--tiny-make-save"){var made=TinyGardenSimulationChecks.Garden(int.Parse(args[2]),int.Parse(args[2])<=10);for(int i=0;i<8;i++)made.AddFruit(FruitKinds.Garden,1);SaveStore.Save(args[1],made);Console.WriteLine($"TINY_SAVE_MADE {args[1]} members {made.GardenEggs.Count+1}");return;}
if(Array.IndexOf(args,"--tiny-world-check")>=0){TinyWorldChecks.Run(Check);Console.WriteLine($"TINY_WORLD_PURE_OK {checks}");return;}
if(Array.IndexOf(args,"--tiny-garden-check")>=0){TinyWorldChecks.Run(Check);TinyGardenChecks.Run(Check);TinyGardenSimulationChecks.Run(Check);Console.WriteLine($"TINY_GARDEN_PURE_OK {checks}");return;}
if(Array.IndexOf(args,"--race-stamina-check")>=0)
{
    RaceStaminaChecks.Run(Check);
    foreach(var row in RaceStaminaChecks.Survey(Array.IndexOf(args,"--all-levels")>=0 ? new[]{1,2,3} : null))
        Console.WriteLine($"RACE_STAMINA: {row.Who,-6} {row.Course,-15} L{row.Level} finish {(row.Result.Finish<0 ? "DNF" : row.Result.Finish.ToString("0.0")),6}s place {row.Place} empty at {(row.Result.WindedAt<0 ? "-" : row.Result.WindedAt.ToString("0.0")+"s / "+(row.Result.WindedFraction*100).ToString("0")+"%"),-14} exhausted {row.Result.Winded:0.0}s spent {row.Result.Spent:0.0}");
    Console.WriteLine($"RACE_STAMINA_OK {checks}");return;
}
if(Array.IndexOf(args,"--stadium-stat-check")>=0)
{
    int failures=0;
    void Report(bool pass,string label)
    {
        if(pass)Check(true,label);
        else{Console.WriteLine("FAIL "+label);failures++;}
    }
    RaceStaminaChecks.Run(Report);
    KarateChecks.Run(Report);
    StadiumStatChecks.Run(Report);
    Console.WriteLine($"STADIUM_STAT_CHECK {checks} passed, {failures} failed");
    Environment.ExitCode=failures==0 ? 0 : 1;
    return;
}
if(Array.IndexOf(args,"--shared-rest-shells-check")>=0){SharedRestShellChecks.Run(Check);Console.WriteLine($"SHARED_REST_SHELL_PURE_OK {checks}");return;}
if(Array.IndexOf(args,"--social-reactions-check")>=0){SocialReactionChecks.Run(Check);Console.WriteLine($"SOCIAL_REACTIONS_PURE_OK {checks}");return;}
if(Array.IndexOf(args,"--garden-observation-check")>=0){ObservationChecks.Run(Check);Console.WriteLine($"GARDEN_OBSERVATION_PURE_OK {checks}");return;}
if(Array.IndexOf(args,"--life-cycle-check")>=0){LifeCycleChecks.Run(Check);Console.WriteLine($"LIFE_CYCLE_PURE_OK {checks}");return;}
if(Array.IndexOf(args,"--individuality-check")>=0){IndividualityChecks.Run(Check);Console.WriteLine($"INDIVIDUALITY_PURE_OK {checks}");return;}
if(Array.IndexOf(args,"--karate-measure")>=0){KarateMeasure.Run(Array.IndexOf(args,"styles")>=0);return;}
if(Array.IndexOf(args,"--championship-check")>=0){ChampionshipChecks.Run(Check);Console.WriteLine($"CHAMPIONSHIPS_PURE_OK {checks}");return;}
if(Array.IndexOf(args,"--character-check")>=0){CharacterChecks.Run(Check);Console.WriteLine($"CHARACTERS_PURE_OK {checks}");return;}
if(Array.IndexOf(args,"--evolution-check")>=0){EvolutionChecks.Run(Check);Console.WriteLine($"EVOLUTION_PURE_OK {checks}");return;}
if(Array.IndexOf(args,"--following-check")>=0){FollowingChecks.Run(Check);Console.WriteLine($"FOLLOWING_PURE_OK {checks}");return;}
if(Array.IndexOf(args,"--camp-check")>=0){CampChecks.Run(Check);Console.WriteLine($"CAMP_PURE_OK {checks}");return;}
if(Array.IndexOf(args,"--weather-check")>=0){WeatherPlanChecks.Run(Check);Console.WriteLine($"WEATHER_PURE_OK {checks}");return;}
if(Array.IndexOf(args,"--genetics-check")>=0){GeneticsChecks.Run(Check);Console.WriteLine($"GENETICS_PURE_OK {checks}");return;}
ToyAutonomyChecks.Run(Check);
GeneticsChecks.Run(Check);
TogetherChecks.Run(Check); PastimeChecks.Run(Check); CharacterChecks.Run(Check); ChampionshipChecks.Run(Check); MeetingChecks.Run(Check);
IndividualityChecks.Run(Check);
LifeCycleChecks.Run(Check);
ObservationChecks.Run(Check);
SocialReactionChecks.Run(Check);
SharedRestShellChecks.Run(Check);
EditorFixChecks.Run(Check);
ActivitySelectionChecks.Run(Check);
PersonalityDecisionChecks.Run(Check);
LearnedPreferenceChecks.Run(Check);
PlacePreferenceChecks.Run(Check);
SocialPartnerPreferenceChecks.Run(Check);
ActivityHabitChecks.Run(Check);
DailyRhythmChecks.Run(Check);
TamagochiExpressionIntegrationChecks.Run(Check);
TamagochiIdleGestureChecks.Run(Check);
TamagochiVocalChecks.Run(Check);
NeedsMoodChecks.Run(Check);
TamagochiPhysiologyChecks.Run(Check);
TamagochiPhysiologyFixChecks.Run(Check);
TamagochiAcademyChecks.Run(Check);
TamagochiHealthChecks.Run(Check);
TamagochiSingingChecks.Run(Check);
TamagochiDrawingChecks.Run(Check);
TamagochiDancingChecks.Run(Check);
TamagochiSocialMemoryChecks.Run(Check);
TamagochiPlayerActionsChecks.Run(Check);
EvolutionChecks.Run(Check);
FollowingChecks.Run(Check);
CampChecks.Run(Check);ResourceChecks.Run(Check);
FirstMeetingChecks.Run(Check);
WeatherPlanChecks.Run(Check);
PersonalityModelChecks.Run(Check);
PersonalityEditorChecks.Run(Check);
LearnedEditorChecks.Run(Check);
TamagochiMemoryDiagnosticChecks.Run(Check);
TamagochiCasualSocialChecks.Run(Check);
TamagochiCompanionWalkChecks.Run(Check); TagChecks.Run(Check);
SpecialMarkChecks.Run(Check); ConflictChecks.Run(Check); ReconciliationChecks.Run(Check); FindReactionChecks.Run(Check); JournalChecks.Run(Check);
TamagochiGroundNavigationChecks.Run(Check);
StatDevelopmentChecks.Run(Check);
SaveRecoveryChecks.Run(Check);
var pet = new PetState { Fullness = 90, Energy = 90 };
Check(pet.Feed() && pet.Fullness == 100, "Food clamps at 100");
Check(!pet.Feed() && pet.Care == 1, "Full pet cannot farm care by feeding");
pet.Tick(10000, false);
Check(pet.Fullness == 0 && pet.Energy == 0 && pet.Joy == 0, "Needs never become negative");
pet.Tick(1000, true);
Check(pet.Energy == 100, "Sleeping restores energy up to 100");
pet = new PetState { Care = 9 };
Check(!pet.Evolve(), "Evolution requires full growth");
pet.Pet(); Check(pet.Evolve() && pet.Form == "bloom", "Care creates Bloom");
Check(!pet.Evolve(), "Evolution triggers only once");
pet = new PetState();
for (int i = 0; i < 4; i++) pet.CompleteRace(8);
Check(pet.Evolve() && pet.Form == "bloom" && pet.Stars == 32, "Races award stars; so little running practice leaves the Normal type");
pet.CompleteRace(0);
Check(pet.BestScore == 8 && pet.Agility == 12, "Empty race gives no agility and preserves record");
var dir = Path.Combine(Path.GetTempPath(), "MoriTests-" + Guid.NewGuid());
var path = Path.Combine(dir, "pet.json");
try
{
    SaveStore.Save(path, pet);
    var restored = SaveStore.Load(path, out var warning);
    Check(warning == "" && restored.Form == "bloom" && restored.Stars == 32, "Progress survives save/load");
    pet.Stars = 40; SaveStore.Save(path, pet);
    File.WriteAllText(path, "{broken");
    restored = SaveStore.Load(path, out warning);
    Check(restored.Stars == 32 && warning.Length > 0, "Corrupt save recovers backup");
    File.WriteAllText(path + ".bak", "null");
    bool protectedSave=false;try{SaveStore.Load(path,out _);}catch(SaveLoadException){protectedSave=true;}
    Check(protectedSave && File.ReadAllText(path)=="{broken" && File.ReadAllText(path+".bak")=="null", "Unreadable saves stop loading without synthesizing a replacement garden");
    File.WriteAllText(path, "{\"Version\":99}");
    protectedSave=false;try{SaveStore.Load(path,out _);}catch(SaveLoadException){protectedSave=true;}
    Check(protectedSave, "Unsupported version is reported without replacing pets");
}
finally
{
    // РЈРґР°Р»СЏСЋС‚СЃСЏ С‚РѕР»СЊРєРѕ С„Р°Р№Р»С‹, СЃРѕР·РґР°РЅРЅС‹Рµ СЌС‚РёРј С‚РµСЃС‚РѕРј, Р±РµР· СЂРµРєСѓСЂСЃРёРІРЅРѕРіРѕ СѓРґР°Р»РµРЅРёСЏ.
    foreach (var file in Directory.GetFiles(dir)) File.Delete(file);
    Directory.Delete(dir);
}
var egg = PetState.NewEgg();
Check(!egg.CanAct && !egg.AdvanceLife(10), "Egg remains until hatch time");
Check(egg.AdvanceLife(18) && egg.LifeStage == "Child", "Egg hatches while time advances");
var child = new PetState { Care = 10 };
for (int i = 0; i < 30; i++) child.TrainWithAnimal("Swim");
Check(!child.AdvanceLife(PetState.FirstEvolutionSeconds-1) && child.LifeStage == "Child", "Child remains young before three garden hours");
Check(child.AdvanceLife(1) && child.InCocoon && !child.Feed(), "Growing child enters cocoon");
Check(child.AdvanceLife(9) && child.LifeStage == "Adult" && child.Form == "tide", "The practice of the whole childhood shapes the adult form");
Check(!child.AdvanceLife(PetState.SecondEvolutionSeconds-1), "Second evolution is gradual before twelve adult hours");
Check(child.AdvanceLife(1) && child.LifeStage=="Second evolution", "Second evolution matures after twelve adult hours without a cocoon");
Check(PetState.BallMissChance(new() { Clumsy=true })>PetState.BallMissChance(new() { Dexterous=true,ActivityPreference=5 }), "Personality affects missed catches");
var relation=new TamagochiRelationship { First="a",Second="b",Score=10 };
relation.SetScoreFrom("b",-40);
Check(relation.ScoreFrom("a")==10 && relation.ScoreFrom("b")==-40,"Tamagochi can have different attitudes toward each other");
var natural=new PetState();
Check(natural.AdvanceLife(PetState.FirstEvolutionSeconds) && natural.AdvanceLife(9) && natural.LifeStage=="Adult", "Natural growth does not require care points");
var fed=new PetState();
for (int i=0;i<4;i++) fed.FeedBite(i==3);
Check(fed.AdvanceLife(PetState.FirstEvolutionSeconds-210), "Four bites bring first evolution forward by three and a half minutes");
var personality=new PetState { ActivityPreference=5,Clumsy=true,AdultSeconds=1234,FavoriteInstrument="Synthesizer" };
personality.SocialLinks.Add(relation);
var restoredPersonality=System.Text.Json.JsonSerializer.Deserialize<PetState>(System.Text.Json.JsonSerializer.Serialize(personality))!;
restoredPersonality.Validate();
Check(restoredPersonality.AdultSeconds==1234 && restoredPersonality.Clumsy && restoredPersonality.ActivityPreference==5 && restoredPersonality.FavoriteInstrument=="Synthesizer" && restoredPersonality.SocialLinks[0].ScoreFrom("b")==-40, "Development, personality and directed attitudes survive serialization");
var oldSave=System.Text.Json.JsonSerializer.Deserialize<PetState>("{\"Version\":1,\"Name\":\"Old Mori\",\"ManualLocation\":{\"Zone\":0,\"MoriZone\":0,\"PlayerX\":1,\"PlayerY\":0,\"PlayerZ\":2,\"MoriX\":3,\"MoriY\":0,\"MoriZ\":4}}")!;
oldSave.Validate();
Check(oldSave.Expedition.VisitedAreas.Count==0 && oldSave.ManualLocation!.AreaId==null && oldSave.Name=="Old Mori", "Old garden saves load without expedition fields");
var catalog=WorldCatalog.Default;
Check(catalog.IsOpen(WorldCatalog.Village,oldSave.Expedition) &&
    !WorldCatalog.Flat.Areas.ContainsKey(WorldCatalog.Village) &&
    catalog.Exits("plaza",oldSave.Expedition).Any(r=>r.To==WorldCatalog.Village) &&
    catalog.Exits(WorldCatalog.Village,oldSave.Expedition).Single().To=="plaza",
    "The village is a round-trip link in the 3D world only");
var villageState=new PetState();
int originalEggSlots=villageState.GardenEggs.Count;
var villageIds=TamagochiVillage.Residents(villageState).Select(local=>local.Id).ToArray();
SaveIntegrity.Validate(villageState);
var villageRoundTrip=SaveStore.Snapshot(villageState);
Check(villageIds.Length==4 && villageState.GardenEggs.Count==originalEggSlots &&
    villageRoundTrip.VillageResidents!.Select(local=>local.Id).SequenceEqual(villageIds),
    "Village resident IDs survive a snapshot without taking player roster slots");
Check(LeisureDestinationCatalog.Village.Count==11 && LeisureDestinationCatalog.Village.All(d=>d.Area==WorldCatalog.Village && LeisureDestinationCatalog.Find(d.Id)==d) &&
    LeisureDestinationCatalog.HasArea(WorldCatalog.Village) && LeisureDestinationCatalog.All.Count==8,
    "The village has its own walks and seats; those of Mori Garden are unchanged");
var villageWalk=new TamagochiMemory();
Check(TamagochiLeisurePreferenceScorer.RecordSuccess(villageWalk,WorldCatalog.Village,"tamagochi-village/leisure/grove-walk") &&
    !TamagochiLeisurePreferenceScorer.RecordSuccess(villageWalk,"garden","tamagochi-village/leisure/grove-walk"),
    "A walk through the village is remembered as a walk there");
Check(WeatherPlan.Changes(WorldCatalog.Village),"The village has weather of its own");
Check(catalog.IsOpen(WorldCatalog.Meadow,oldSave.Expedition) && !catalog.IsExpedition("garden") && catalog.IsExpedition(WorldCatalog.Meadow), "Expeditions are available separately from permanent gardens");
var extension=new WorldCatalog(new[]{new WorldArea("region-a","Region A",WorldAreaKind.ExpeditionRegion,InitiallyOpen:true),
    new WorldArea("region-b","Region B",WorldAreaKind.ExpeditionRegion),new WorldArea("site-a","Site A",WorldAreaKind.ExpeditionSite,"region-a")},
    new[]{new WorldRoute("a-b","region-a","region-b",new(0,0,0),new(1,0,0)),new WorldRoute("a-site","region-a","site-a",new(2,0,0),new(0,0,1))});
var progress=new ExpeditionProgress();
Check(!System.Linq.Enumerable.Any(extension.Exits("region-a",progress)), "Locked regions and sites cannot be entered");
progress.UnlockedAreas.Add("region-b"); progress.UnlockedAreas.Add("site-a");
Check(System.Linq.Enumerable.Count(extension.Exits("region-a",progress))==2,"New regions and nested sites unlock through data without new travel code");
progress.VisitedAreas.Add("region-b"); progress.AreaFlags["region-b"]=new() { "route-opened" }; progress.UnlockedAreas.Add("future-id");
var expeditionSave=new PetState { Expedition=progress,ManualLocation=new(4,0,1,0,2,3,0,4,AreaId:"region-b") };
var expeditionDir=Path.Combine(Path.GetTempPath(),"MoriExpeditionTests-"+Guid.NewGuid());
try {
    var expeditionPath=Path.Combine(expeditionDir,"pet.json"); SaveStore.Save(expeditionPath,expeditionSave);
    var loaded=SaveStore.Load(expeditionPath,out var notice);
    Check(notice=="" && loaded.ManualLocation?.AreaId=="region-b" && loaded.Expedition.VisitedAreas.Contains("region-b") &&
        loaded.Expedition.AreaFlags["region-b"].Contains("route-opened") && loaded.Expedition.UnlockedAreas.Contains("future-id"),"Expedition unlocks, progress and location survive disk save/load, including future IDs");
} finally { if(Directory.Exists(expeditionDir)) Directory.Delete(expeditionDir,true); }
var invalid=false;
try { _=new WorldCatalog(new[]{new WorldArea("bad","Bad",WorldAreaKind.ExpeditionSite,"missing")},Array.Empty<WorldRoute>()); }
catch(ArgumentException) { invalid=true; }
Check(invalid,"Catalog rejects orphan expedition sites");
var rosterOwner=new PetState();
rosterOwner.GardenEggs.Add(new() { Id="black",Hatched=true,Color="Black",Tamagochi=new PetState { Name="Mori" } });
rosterOwner.GardenEggs.Add(new() { Id="shell",Hatched=false,Tamagochi=new PetState() });
rosterOwner.GardenEggs.Add(new() { Id="cocoon",Hatched=true,Tamagochi=new PetState { CocoonSeconds=10 } });
Check(ExpeditionRoster.Available(rosterOwner).Count==2,"Only active hatched Tamagochi enter a team, regardless of matching names");
var chosen=ExpeditionRoster.Resolve(rosterOwner,new[]{"black","black","missing","main"});
Check(chosen.Count==2 && chosen[0]=="black" && chosen[1]=="main","Team IDs exclude duplicates and missing pets");
var real=ExpeditionRoster.Available(rosterOwner)[1].State;real.Energy=23;
Check(ReferenceEquals(real,rosterOwner.GardenEggs.Find(e=>e.Id=="black")!.Tamagochi) && rosterOwner.GardenEggs.Find(e=>e.Id=="black")!.Tamagochi!.Energy==23,"Team modifies live pet state without copies");
for(int i=0;i<3;i++)rosterOwner.GardenEggs.Add(new() { Id="extra-"+i,Hatched=true,Tamagochi=new PetState() });
Check(ExpeditionRoster.Resolve(rosterOwner,new[]{"main","black","extra-0","extra-1","extra-2"}).Count==3,"A party never exceeds three eligible identities");
var outgoing=new PetState { Curiosity=100,Initiative=990,Sociability=100,Kindness=100,Aggressiveness=-100,Energy=90 };
var cautious=new PetState { Curiosity=-100,Initiative=0,Sociability=0,Kindness=-100,Aggressiveness=100,Energy=90 };
Check(ExpeditionDecisions.Weight(ExpeditionIntent.Explore,outgoing,false)>ExpeditionDecisions.Weight(ExpeditionIntent.Explore,cautious,false)*3 &&
    ExpeditionDecisions.Weight(ExpeditionIntent.Social,outgoing,true)>ExpeditionDecisions.Weight(ExpeditionIntent.Social,cautious,true),"Continuous curiosity, initiative and social traits change decision weights");
Check(ExpeditionDecisions.Weight(ExpeditionIntent.Sleep,new PetState { Energy=3 },false)>5 &&
    ExpeditionDecisions.Weight(ExpeditionIntent.Sleep,outgoing,false)==0 && ExpeditionDecisions.Weight(ExpeditionIntent.Social,outgoing,false)==0,"Sleep requires fatigue and social actions require a suitable companion");
rosterOwner.Expedition.LastTeamIds=new() { "black","main","black" };rosterOwner.Validate();
var teamDir=Path.Combine(Path.GetTempPath(),"MoriTeamTests-"+Guid.NewGuid());
try {
    var file=Path.Combine(teamDir,"team.json");SaveStore.Save(file,rosterOwner);var read=SaveStore.Load(file,out var note);
    Check(note=="" && read.Expedition.LastTeamIds.Count==2 && read.Expedition.LastTeamIds[0]=="black" &&
        ReferenceEquals(ExpeditionRoster.Available(read)[1].State,read.GardenEggs.Find(e=>e.Id=="black")!.Tamagochi),"Team survives save/load and rebinds existing identities");
} finally { if(Directory.Exists(teamDir))Directory.Delete(teamDir,true); }
Check(ExpeditionRoster.Resolve(new PetState(),null).Count==0,"Old saves require no new party fields");
FormerNameChecks.Run(Check);
ExpeditionCoreChecks.Run(Check);
DiscoveryChecks.Run(Check);
GreenhouseChecks.Run(Check);
WildlifeChecks.Run(Check);
MemoryChecks.Run(Check);
SportsChecks.Run(Check);
RaceStaminaChecks.Run(Check);StadiumStatChecks.Run(Check);TinyWorldChecks.Run(Check);TinyGardenChecks.Run(Check);TinyGardenSimulationChecks.Run(Check);WordBookChecks.Run(Check);GardenPlantChecks.Run(Check);TamagochiCareChecks.Run(Check);
Console.WriteLine($"{checks} checks passed.");
