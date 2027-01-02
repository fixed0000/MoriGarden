using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Mori;

internal sealed partial class TamagochiEditorBridge
{
    private readonly string directory;
    private readonly string session=Guid.NewGuid().ToString("N");
    private string lastRequest="";
    private string status="Ready";
    private long publication;
    private readonly HashSet<string> processed=new(StringComparer.Ordinal);
    private readonly Dictionary<string,double> rhythmOffsets=new(StringComparer.Ordinal);
    private static readonly PropertyInfo[] fields=typeof(PetState).GetProperties()
        .Where(p=>p.CanWrite && (p.PropertyType.IsPrimitive || p.PropertyType==typeof(string)) && p.Name!=nameof(PetState.SpecialFruitBag) && p.Name!=nameof(PetState.SeedBag) && p.Name!=nameof(PetState.GardenTrees) && p.Name!=nameof(PetState.Version) && p.Name!=nameof(PetState.ManualLocation) && p.Name!=nameof(PetState.GardenEggs)
            && p.Name!=nameof(PetState.SocialLinks) && p.Name!=nameof(PetState.Expedition) && p.Name!=nameof(PetState.CharacterRelationships) && p.Name!=nameof(PetState.GardenSeconds)
            // Each person has a relationship of its own: the "characters" section edits them (TamagochiEditorCharacters).
            && p.Name!=nameof(PetState.Bond) && p.Name!=nameof(PetState.CharacterTies)
            && p.Name!=nameof(PetState.Stadium) && p.Name!=nameof(PetState.Athletics)
            // Started by the "evolution" request only; the timer itself stays editable.
            && p.Name!=nameof(PetState.ChaosCocoon)
            // Follows the Alignment set here, or the last cocoon.
            && p.Name!=nameof(PetState.LookAlignment)
            // The star balance belongs to the player, not to one Tamagochi: only the separate "player" request edits it.
            && p.Name!=nameof(PetState.Stars)
            && p.Name!=nameof(PetState.Statistics) && p.Name!=nameof(PetState.StatSchemaVersion) && p.Name!=nameof(PetState.StatReincarnations)
            && p.Name!=nameof(PetState.PersonalitySchemaVersion) && !TamagochiStatistics.Names.Contains(p.Name)).ToArray();

    public TamagochiEditorBridge(string directory){this.directory=directory;Duplicate=AnotherLiveOwner();ownershipChecked=true;}

    // Liveness: every publication carries this process id and a wall-clock heartbeat, so the
    // editor can tell a running game from a snapshot left behind by a closed one.
    internal const long LiveMilliseconds=5000;
    private readonly int processId=Environment.ProcessId;
    private bool ownershipChecked;
    internal static long NowMilliseconds=>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    // Another running Mori already serves this profile: stay silent, never answer requests.
    internal bool Duplicate { get; private set; }
    internal string DuplicateOwner { get; private set; }="";
    private bool AnotherLiveOwner()
    {
        string path=Path.Combine(directory,"tamagochi-editor-state.json");
        if(!File.Exists(path))return false;
        try
        {
            using var document=JsonDocument.Parse(File.ReadAllText(path));var root=document.RootElement;
            if(!root.TryGetProperty("session",out var other) || other.GetString()==session)return false;
            if(!root.TryGetProperty("pid",out var pid) || !root.TryGetProperty("heartbeat",out var beat))return false;
            int owner=pid.GetInt32();
            if(owner==processId || NowMilliseconds-beat.GetInt64()>LiveMilliseconds)return false;
            try{using var process=System.Diagnostics.Process.GetProcessById(owner);if(process.HasExited)return false;}
            catch(ArgumentException){return false;}
            DuplicateOwner=$"process {owner}";return true;
        }
        catch(Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException or InvalidOperationException or FormatException){return false;}
    }

    public string EditedTarget { get; private set; } = "main";
    public string? CreatedId {get;private set;}
    // Set when a "player" request changed the live star balance; the game saves and clears it.
    public bool PlayerChanged {get;set;}

    private GardenRhythmContext? RhythmFor(string id,GardenRhythmContext? world)
    {
        if(world==null)return null;
        if(!rhythmOffsets.TryGetValue(id,out double offset))rhythmOffsets[id]=offset=GardenRhythmContext.OffsetFor(id);
        return world with{StableTamagochiId=id,PersonalPhaseOffset=offset};
    }
    public PetState? Poll(Dictionary<string,PetState> roster,bool canEdit,GardenRhythmContext? worldRhythm=null,IReadOnlyDictionary<string,TamagochiExpressionDiagnostic>? expressions=null,IReadOnlyDictionary<string,CasualSocialDiagnostic>? casual=null,IReadOnlyDictionary<string,object>? navigation=null,IReadOnlyDictionary<string,CompanionWalkDiagnostic>? walks=null,bool canCreate=true)
    {
        if(!ownershipChecked){ownershipChecked=true;Duplicate=AnotherLiveOwner();}
        if(Duplicate)return null;
        foreach(var pet in roster.Values){pet.EnsureStatistics();pet.EnsurePersonality();}
        Directory.CreateDirectory(directory);
        string command=Path.Combine(directory,"tamagochi-editor-request.json");
        PetState? updated=null;
        if (File.Exists(command))
        {
            try
            {
                var request=JsonNode.Parse(File.ReadAllText(command))!.AsObject();
                string id=request["id"]?.GetValue<string>() ?? "";
                if (request["session"]?.GetValue<string>()==session && id.Length>0 && id!=lastRequest)
                {
                    CreatedId=null;
                    lastRequest=id;
                    if(!processed.Add(id)){status="Duplicate request ignored.";Publish();return null;}
                    if(request.Any(p=>p.Key is not ("session" or "id" or "target" or "patch" or "statistics" or "relationship" or "personality" or "personalityRevision" or "learnedAdjustments" or "learnedRevision" or "skills" or "health" or "evolution" or "genome" or "create" or "player" or "characters" or "plant")))
                        throw new ArgumentException("Unknown editor request section.");
                    if(request.ContainsKey("plant"))
                    {
                        if(!canEdit)throw new ArgumentException("Plants cannot be edited during a protected action.");
                        if(request.Any(p=>p.Key is not ("session" or "id" or "plant")) ||
                            request["plant"] is not JsonObject edit || edit.Count!=3 ||
                            edit["id"]?.GetValue<string>() is not {} plantId ||
                            edit["growth"] is not JsonValue growth || !growth.TryGetValue(out float progress) ||
                            edit["moisture"] is not JsonValue moisture || !moisture.TryGetValue(out float wet) ||
                            !float.IsFinite(progress) || progress is <0 or >1 || !float.IsFinite(wet) || wet is <0 or >1)
                            throw new ArgumentException("Growth and soil moisture must be between 0 and 100 percent.");
                        var plant=roster["main"].GardenTrees?.Find(p=>p.Id==plantId);
                        if(plant==null)throw new ArgumentException("This plant no longer exists.");
                        plant.GrowthSeconds=progress*plant.Species.Growth;
                        plant.Moisture=wet;
                        PlayerChanged=true;status="Applied";
                        Publish();return null;
                    }
                    if(request.ContainsKey("player"))
                    {
                        // Player data only: the star balance of the profile owner, set on the live state (no
                        // other field, no PetState copy). The game stays the owner and saves it as usual.
                        if(request.Any(p=>p.Key is not ("session" or "id" or "player")) || request["player"] is not JsonObject player ||
                            player.Count!=1 || player["stars"] is not JsonValue starsValue)throw new ArgumentException("A player edit sets Stars only.");
                        if(starsValue.GetValueKind()!=JsonValueKind.Number || !starsValue.TryGetValue(out long stars) ||
                            !decimal.TryParse(starsValue.ToJsonString(),System.Globalization.NumberStyles.Integer,System.Globalization.CultureInfo.InvariantCulture,out _))
                            throw new ArgumentException("Stars must be a whole number.");
                        if(stars<0 || stars>PetState.MaxStars)throw new ArgumentException($"Stars must be between 0 and {PetState.MaxStars}.");
                        roster["main"].Stars=(int)stars;PlayerChanged=true;EditedTarget="main";status="Applied";
                        Publish();return null;
                    }
                    if(request.ContainsKey("create"))
                    {
                        if(!canEdit || !canCreate)throw new ArgumentException("Return to a free garden before creating a Tamagochi.");
                        if(request.Any(p=>p.Key is not ("session" or "id" or "create")) || request["create"] is not JsonObject create ||
                            create.Any(p=>p.Key is not ("slot" or "kind")))throw new ArgumentException("Creation cannot be mixed with other edits.");
                        int slot=create["slot"]?.GetValue<int>() ?? -1;string kind=create["kind"]?.GetValue<string>() ?? "";
                        var entry=GardenTamagochiSlots.Create(roster["main"],slot,kind);
                        var root=roster["main"];
                        var next=JsonSerializer.Deserialize<PetState>(JsonSerializer.Serialize(root))!;
                        next.GardenEggs=new(root.GardenEggs){entry};next.GardenTrees=root.GardenTrees;next.KeepCurrentRuntimeFrom(root);SaveIntegrity.Validate(next);
                        updated=next;EditedTarget="main";CreatedId=entry.Id;roster["main"]=next;roster[entry.Id]=entry.Tamagochi!;status="Applied";
                        Publish();return updated;
                    }
                    string target=request["target"]?.GetValue<string>() ?? "main";
                    if (!roster.TryGetValue(target,out var current))
                        status="This Tamagochi is no longer in the garden.";
                    else if (!canEdit) status="Finish the current race or transition first.";
                    else
                    {
                        var values=JsonSerializer.SerializeToNode(current)!.AsObject();
                        var next=values.Deserialize<PetState>() ?? throw new ArgumentException("Empty editor update");
                        JsonObject Section(string key)=>!request.ContainsKey(key) || request[key]==null && key is "statistics" or "relationship" ? new() : request[key] as JsonObject ?? throw new ArgumentException("Invalid editor section: "+key);
                        var patch=Section("patch");var stats=Section("statistics");var personality=Section("personality");var relation=Section("relationship");
                        string? revision=request["personalityRevision"]?.GetValue<string>();
                        // The stage first: it starts its own timers, which the same request may then set.
                        foreach (var (key,value) in patch.OrderBy(p=>p.Key==nameof(PetState.Stage) ? 0 : 1).ToArray())
                        {
                            if(key==nameof(PetState.Stage)){next.MoveToStage(value?.GetValue<string>() ?? "");continue;}
                            if(key==nameof(PetState.Specialization) && !next.Grown)throw new ArgumentException("An egg or a child has no specialization yet: the first cocoon decides it.");
                            if(key==nameof(PetState.Specialization) && string.IsNullOrEmpty(value?.GetValue<string>()))throw new ArgumentException("A grown Pet always has a specialization.");
                            if(key==nameof(PetState.AlignmentValue) && value?.GetValue<double>() is not (>=-100 and <=100))throw new ArgumentException("Alignment must be between -100 and 100.");
                            if(key==nameof(PetState.FavoriteToy) && value?.GetValue<string>() is not ("" or "Toy Car" or "Rattle" or "Beach Ball" or "Building Blocks"))
                                throw new ArgumentException("Select a supported favorite toy.");
                            if (!fields.Any(field=>field.Name==key)) throw new ArgumentException("Unknown parameter: "+key);
                            var field=fields.Single(f=>f.Name==key);
                            if(value==null && field.PropertyType!=typeof(string))throw new ArgumentException("Missing parameter: "+key);
                            field.SetValue(next,value?.Deserialize(field.PropertyType));
                            if(key==nameof(PetState.Specialization))next.SpecializationByHand=next.Specialization!=PetState.Normal;
                        }
                        if(patch.ContainsKey(nameof(PetState.AlignmentValue)))next.SettleLook(); // set by hand: shown at once
                        foreach(var (name,record) in stats)
                            {
                                var old=JsonSerializer.SerializeToNode(next.Stat(name))!.AsObject();
                                if(record is not JsonObject changes)throw new ArgumentException("Invalid stat update");
                                foreach(var (field,value) in changes)
                                {
                                    if(field is not ("Grade" or "Level" or "Points" or "Progress" or "Early"))throw new ArgumentException("Unknown stat field");
                                    old[field]=value?.DeepClone();
                                }
                                var updatedStat=old.Deserialize<TamagochiStat>() ?? throw new ArgumentException("Empty stat update");
                                TamagochiStatistics.ValidateEditor(name,updatedStat,next.Stat(name));
                                var destination=next.Stat(name);destination.Grade=updatedStat.Grade;destination.Level=updatedStat.Level;destination.Points=updatedStat.Points;destination.Progress=updatedStat.Progress;destination.Early=Math.Clamp(updatedStat.Early,0,updatedStat.Points);
                            }
                        TamagochiPersonalityEditor.Apply(next,current,personality,revision,patch);
                        TamagochiLearnedEditor.Apply(next,current,Section("learnedAdjustments"),request["learnedRevision"]?.GetValue<string>());
                        // G.3A: learned lesson levels (implemented lessons only, shared validation). The
                        // academy session itself is read-only here; a lesson finishing later never adds
                        // to a level set here (TamagochiAcademy.Complete grants max(current, booked)).
                        foreach(var (lesson,value) in Section("skills"))
                        {
                            if(value is not JsonValue number || number.GetValueKind()!=JsonValueKind.Number || !number.TryGetValue(out int level))
                                throw new ArgumentException("Skill level must be a whole number.");
                            TamagochiAcademy.ValidateEditor(lesson,level);
                            if(level==0)next.Skills.Remove(lesson);else next.Skills[lesson]=level;
                        }
                        // G.3B: health (one illness or healthy, its total duration within the editor range).
                        // TamagochiHealth.ApplyEditor is the only writer: never two illnesses, a cure ends the
                        // symptom (the gesture stops on the next frame when the illness is gone).
                        var health=Section("health");
                        if(health.Count>0)
                        {
                            if(health.Any(p=>p.Key is not ("illness" or "durationSeconds")))throw new ArgumentException("Unknown health field.");
                            if(health["illness"] is not JsonValue illnessValue || illnessValue.GetValueKind()!=JsonValueKind.String)throw new ArgumentException("Choose an illness or Healthy.");
                            float? duration=null;
                            if(health.ContainsKey("durationSeconds"))
                            {
                                if(health["durationSeconds"] is not JsonValue d || d.GetValueKind()!=JsonValueKind.Number || !d.TryGetValue(out double seconds) || !double.IsFinite(seconds))
                                    throw new ArgumentException("Illness duration must be a number of seconds.");
                                duration=(float)seconds;
                            }
                            TamagochiHealth.ApplyEditor(next,illnessValue.GetValue<string>(),duration);
                        }
                        // G.9A: the cocoons of evolution, started on request ("grow": a child's, "chaos": a grown Pet's).
                        var evolution=Section("evolution");
                        if(evolution.Count>0)
                        {
                            if(evolution.Count!=1 || evolution["cocoon"] is not JsonValue cocoon || cocoon.GetValueKind()!=JsonValueKind.String)throw new ArgumentException("Unknown evolution field.");
                            switch(cocoon.GetValue<string>())
                            {
                                case "grow":if(!next.BeginGrowingCocoon())throw new ArgumentException("Only a child can grow up in a cocoon.");break;
                                case "chaos":
                                    var chaos=ChaosEvolution.Check(next,ChaosEvolutionSource.Editor);
                                    if(!next.BeginChaosCocoon(ChaosEvolutionSource.Editor))throw new ArgumentException(chaos.Reason);
                                    break;
                                default:throw new ArgumentException("Unknown cocoon.");
                            }
                        }
                        // G.10: the alleles and what shows of them; the abilities themselves stay as they are.
                        var owned=target=="main" ? null : roster["main"].GardenEggs.Find(e=>e.Id==target);
                        TamagochiEditorDna.Apply(next,owned?.Color ?? TamagochiGenome.Normal,Section("genome"));
                        TamagochiEditorCharacters.Apply(next,Section("characters"));
                        // Prepare shared relationships independently, including resident-target requests.
                        List<TamagochiRelationship>? preparedLinks=null;
                        TamagochiRelationship? preparedLink=null;
                        if(relation.Count>0)
                        {
                            if(relation.Any(p=>p.Key is not ("other" or "met" or "score")))throw new ArgumentException("Unknown relationship field");
                            string other=relation["other"]?.GetValue<string>() ?? "";
                            if(other==target || !roster.ContainsKey(other))throw new ArgumentException("Choose a different Tamagochi in the garden.");
                            bool? met=relation.ContainsKey("met") ? relation["met"]?.GetValue<bool>() ?? throw new ArgumentException("Invalid introduction flag") : null;
                            int? score=relation.ContainsKey("score") ? relation["score"]?.GetValue<int>() ?? throw new ArgumentException("Invalid relationship score") : null;
                            if(score is < -100 or >100)throw new ArgumentException("Affinity must be between -100 and 100.");
                            preparedLinks=JsonSerializer.Deserialize<List<TamagochiRelationship>>(JsonSerializer.Serialize(roster["main"].SocialLinks))!;
                            var link=preparedLinks.Find(item=>item.Matches(target,other));
                            if(link==null){link=new TamagochiRelationship{First=target,Second=other};preparedLinks.Add(link);}
                            if(met is bool flag){link.Met=flag;link.Introduced|=flag;}
                            if(score is int n)link.SetScoreFrom(target,n);
                            preparedLink=link;
                        }
                        next.Validate();
                        if(target=="main" && preparedLinks!=null)next.SocialLinks=preparedLinks;
                        next.GardenEggs=current.GardenEggs;
                        next.GardenTrees=current.GardenTrees;
                        next.KeepCurrentRuntimeFrom(current);
                        // Commit only after all validation/runtime preparation. Preserve existing link
                        // identities used by the garden's relation views and social executors.
                        if(target!="main" && preparedLink!=null)
                        {
                            var live=roster["main"].SocialLinks.Find(item=>item.Matches(preparedLink.First,preparedLink.Second));
                            if(live==null)roster["main"].SocialLinks.Add(preparedLink);
                            else {live.Score=preparedLink.Score;live.ReverseScore=preparedLink.ReverseScore;live.Met=preparedLink.Met;live.Introduced=preparedLink.Introduced;live.Partner=preparedLink.Partner;}
                        }
                        // The colour kept beside a resident is always the one its genes show.
                        if(owned!=null && request.ContainsKey("genome"))owned.Color=next.Genome!.Colour.Shown;
                        updated=next;
                        EditedTarget=target;
                        roster[target]=next;
                        status="Applied";
                    }
                }
            }
            catch(Exception ex) when (ex is IOException or JsonException or ArgumentException or InvalidOperationException)
            { status=ex.Message; }
        }
        Publish();return updated;
        void Publish()
        {
        var ownerState=roster["main"];
        var tamagochi=roster.Select(entry=>new { id=entry.Key,
            // G.2B: the roster row (name, shell colour, life stage, last area) and the G.2A courtship
            // lifecycle of the PetState (the garden adds its flowers and pair under navigation).
            summary=new{name=entry.Value.Name,color=TamagochiGenome.ColourTitle(TamagochiGenome.Of(entry.Value,ownerState.GardenEggs.FirstOrDefault(e=>e.Id==entry.Key)?.Color ?? TamagochiGenome.Normal).Colour.Shown),
                stage=entry.Value.LifeStage,location=entry.Value.History.LastArea.Length>0 ? entry.Value.History.LastArea : "unknown",
                parents=ownerState.GardenEggs.FirstOrDefault(e=>e.Id==entry.Key)?.ParentIds ?? Array.Empty<string>(),
                children=ownerState.GardenEggs.Where(e=>e.ParentIds?.Contains(entry.Key)==true).Select(e=>e.Id).ToArray()},
            genome=TamagochiEditorDna.Capture(entry.Value,ownerState.GardenEggs.FirstOrDefault(e=>e.Id==entry.Key),roster),
            courtship=new{phase=entry.Value.CourtshipPhase,readiness=entry.Value.CourtshipReadiness,blooming=entry.Value.CourtshipBlooming,
                secondsLeft=entry.Value.CourtshipBlooming ? entry.Value.CourtshipReadiness/TamagochiPhysiology.BloomDecayPerSecond : 0f,
                secondsToReady=!entry.Value.CourtshipBlooming && entry.Value.CanAct ? Math.Max(0,100-entry.Value.CourtshipReadiness)/TamagochiPhysiology.CourtshipPerSecond : 0f,
                bloomSeconds=TamagochiPhysiology.BloomSeconds,decayPerSecond=TamagochiPhysiology.BloomDecayPerSecond,accumulationPerSecond=TamagochiPhysiology.CourtshipPerSecond},
            lifeCycle=new{stage=entry.Value.LifeStage,ageSeconds=entry.Value.AgeSeconds,ageYears=entry.Value.AgeYears,adultSeconds=entry.Value.AdultSeconds,secondEvolutionProgress=entry.Value.SecondEvolutionProgress,
                // G.9A: the independent parameters of evolution and what decides them.
                form=entry.Value.Stage,cocoon=entry.Value.InCocoon ? entry.Value.ChaosCocoon ? "chaos" : "grow" : "",cocoonSecondsLeft=entry.Value.CocoonSeconds,
                evolutionProgress=entry.Value.EvolutionProgress,specialization=entry.Value.Specialization,dominantAbility=entry.Value.DominantAbility,
                development=PetState.Specializations.Skip(1).ToDictionary(name=>name,name=>entry.Value.Development(name)),
                specializationRule=new{floor=PetState.SpecializationFloor,lead=PetState.SpecializationLead,share=PetState.SpecializationShare},
                alignment=entry.Value.Alignment,alignmentValue=entry.Value.AlignmentValue,alignmentThreshold=PetState.AlignmentThreshold,
                chaosEditor=ChaosEvolution.Check(entry.Value,ChaosEvolutionSource.Editor),chaosNatural=ChaosEvolution.Check(entry.Value,ChaosEvolutionSource.Natural)},
            parameters=fields.ToDictionary(field=>field.Name,field=>field.GetValue(entry.Value)),
            statistics=entry.Value.Statistics,
            personalitySchemaVersion=entry.Value.PersonalitySchemaVersion,
            personality=entry.Value.Personality,
            personalityRevision=TamagochiPersonalityEditor.Revision(entry.Value),
            learnedRevision=TamagochiLearnedEditor.Revision(entry.Value),
            learnedEditor=TamagochiLearnedEditor.Capture(entry.Value),
            lessons=new{
                skills=TamagochiLessonCatalog.All.Select(l=>new{id=l.Id,title=l.Title,category=l.Category.ToString(),maxLevel=l.MaxLevel,
                    implemented=l.Implemented,stage=l.Stage,oneTime=l.OneTime,level=TamagochiAcademy.Level(entry.Value,l.Id),
                    creative=CreativeSnapshot(entry.Value,entry.Key,l.Id,directory)}).ToArray(),
                enrollment=TamagochiAcademy.Enrollment(ownerState,entry.Key) is {} pupil ? new{lessonId=pupil.LessonId,
                    lessonTitle=TamagochiLessonCatalog.Find(pupil.LessonId)?.Title ?? pupil.LessonId,level=pupil.Level,seat=pupil.Seat+1,
                    progressSeconds=pupil.ProgressSeconds,lessonSeconds=AcademyConfig.Default.LessonSeconds,
                    secondsLeft=TamagochiAcademy.Remaining(pupil),status=pupil.Status.ToString(),granted=pupil.Granted,homeArea=pupil.HomeArea} : null},
            health=HealthSnapshot(entry.Value),
            memoryDiagnostics=TamagochiMemoryDiagnostics.Capture(entry.Value,entry.Key,roster),
            casualSocial=casual?.GetValueOrDefault(entry.Key),
            companionWalk=walks?.GetValueOrDefault(entry.Key),
            navigation=navigation?.GetValueOrDefault(entry.Key),
            learnedPreferences=entry.Value.LearnedPreferenceDiagnostics(),
            specialMarks=entry.Value.SpecialMarkDiagnostics().ToArray(),
            activityHabits=entry.Value.ActivityHabitDiagnostics(),
            dailyRhythm=TamagochiDailyRhythmScorer.Capture(entry.Value,RhythmFor(entry.Key,worldRhythm)),
            placePreferences=entry.Value.PlacePreferenceDiagnostics(),
            socialPreferences=entry.Value.SocialPreferenceDiagnostics(ownerState,entry.Key,roster),
            expression=expressions?.GetValueOrDefault(entry.Key),
            voice=expressions?.GetValueOrDefault(entry.Key)?.Voice,
            idleGestures=expressions?.GetValueOrDefault(entry.Key)?.IdleGestures,
            currentState=TamagochiStateDiagnostics.Capture(entry.Value,expressions?.GetValueOrDefault(entry.Key)),
            characters=TamagochiEditorCharacters.Capture(entry.Value),sharedMemories=TamagochiEditorCharacters.Shared(entry.Value),
            relationships=roster.Where(peer=>peer.Key!=entry.Key && !peer.Value.IsEgg).Select(peer=>
            {
                var link=ownerState.SocialLink(entry.Key,peer.Key);
                return new { id=peer.Key, name=peer.Value.Name, met=link?.Met ?? false,
                    score=link?.ScoreFrom(entry.Key) ?? 0, status=link?.StatusFrom(entry.Key) ?? "Stranger" };
            }).ToArray() }).ToArray();
        string path=Path.Combine(directory,"tamagochi-editor-state.json");
        var slots=GardenTamagochiSlots.Capture(ownerState);
        var player=new { stars=ownerState.Stars,maxStars=PetState.MaxStars };
        var healthConfig=TamagochiHealthConfig.Default;
        var healthCatalog=new { illnesses=TamagochiIllnessCatalog.All.Select(i=>new{id=i.Id,title=i.Title,symptom=i.Symptom,treatment=i.Treatment}).ToArray(),
            minDuration=healthConfig.MinDuration,maxDuration=healthConfig.MaxDuration,editorMinDuration=healthConfig.EditorMinDuration,editorMaxDuration=healthConfig.EditorMaxDuration,
            baseChancePer30Minutes=healthConfig.BaseChancePer30Minutes,checkSeconds=healthConfig.CheckSeconds,chancePerCheck=healthConfig.ChancePerCheck(),protectionSeconds=healthConfig.ProtectionSeconds };
        var scheduled=TamagochiAcademy.Scheduled(ownerState);
        var academy=new { activeSeconds=ownerState.Academy.ActiveSeconds,lessonSeconds=AcademyConfig.Default.LessonSeconds,
            scheduleSeconds=AcademyConfig.Default.ScheduleSeconds,seats=AcademyConfig.Default.Seats,pupils=ownerState.Academy.Students.Count,
            currentLesson=scheduled.Id,currentTitle=scheduled.Title,nextChangeIn=TamagochiAcademy.NextChangeIn(ownerState) };
        var plants=(roster["main"].GardenTrees ?? new()).Select(p=>new { id=p.Id,area=p.Area,title=p.Species.Title,
            stage=p.Species.StageName(p.Stage),growth=p.Progress,moisture=p.Moisture });
        string snapshotJson=JsonSerializer.Serialize(new { plants,session,pid=processId,heartbeat=NowMilliseconds,status,lastRequest,createdId=CreatedId,canCreate=canEdit && canCreate && slots.Any(s=>s.Id==null),slots,dnaCatalogue=TamagochiEditorDna.Catalogue(),publication=++publication,profileDirectory=Path.GetFullPath(directory),player,academy,healthCatalog,tamagochi });
        // Windows readers/OneDrive can briefly deny replacement of the snapshot.
        // Keep an already applied edit authoritative and retry publication next
        // Poll; never replay the command or touch the actual garden save here.
        try{File.WriteAllText(path+".tmp",snapshotJson);File.Move(path+".tmp",path,true);}
        catch(IOException) { }
        catch(UnauthorizedAccessException) { }
        }
    }

    // G.4: shared creative-skill details (singing, drawing, dancing: one shape).
    private static object? CreativeSnapshot(PetState pet,string id,string lessonId,string directory)
    {
        if(TamagochiCreativeSkills.Find(lessonId) is not {} skill)return null;
        int level=TamagochiCreativeSkills.Level(pet,skill);var m=TamagochiCreativeSkills.Mastery(level);
        bool performing=TamagochiCreativeSkills.Performing(id,skill);
        return new{action=skill.Action,maxLevel=TamagochiCreativeSkills.MaxLevel,performing,
            accuracy=m.Accuracy,rhythm=m.RhythmStability,length=m.Length,complexity=m.Complexity,confidence=m.Confidence,expressiveness=m.Expressiveness,
            cooldownSeconds=skill.CooldownSeconds,
            drawing=skill==TamagochiCreativeSkills.Drawing ? DrawingSnapshot(pet,id,level,directory) : null,
            dance=skill==TamagochiCreativeSkills.Dancing ? DanceSnapshot(id,level) : null};
    }

    // G.6: the dancing side of the Lessons tab: what the level means, the favourite dance and the dance
    // in progress (read-only; the level itself is changed like every other skill).
    private static object DanceSnapshot(string id,int level)
    {
        var active=TamagochiDanceBook.InProgress?.Invoke(id);
        return new{description=TamagochiDanceBook.LevelText(level),favourite=TamagochiDanceBook.FamilyTitle(TamagochiDanceBook.Favourite(id)),
            active=active==null ? null : new{title=active.Title,phase=active.Phase,progress=active.Progress,level=active.Level,sitting=active.Sitting,watchers=active.Watchers}};
    }

    // G.5: the drawing side of the Lessons tab: what the level means, what is being drawn now and the
    // album. Each kept drawing is rendered once to a small PNG in the profile's cache (named by id and
    // algorithm version, so a stored drawing always shows the same picture); the editor only reads them.
    private static readonly HashSet<string> writtenPreviews=new(StringComparer.OrdinalIgnoreCase);
    private static object DrawingSnapshot(PetState pet,string id,int level,string directory)
    {
        var active=TamagochiAlbum.InProgress?.Invoke(id);
        string folder=Path.Combine(directory,"drawing-previews");
        var album=pet.Drawings.OrderByDescending(r=>r.CreatedAt).ThenByDescending(r=>r.Id,StringComparer.Ordinal).Select(r=>
        {
            string file=Path.Combine(folder,$"{Safe(r.Id)}-v{r.Version}-chalk.png");
            if(!writtenPreviews.Contains(file))
            {
                try
                {
                    if(!File.Exists(file))
                    {
                        Directory.CreateDirectory(folder);
                        var png=DrawingCanvas.Render(TamagochiDrawingComposer.Present(r),192,144).Png();
                        File.WriteAllBytes(file+".tmp",png);File.Move(file+".tmp",file,true);
                    }
                    writtenPreviews.Add(file);
                }
                catch(Exception ex) when (ex is IOException or UnauthorizedAccessException) { file=""; }
            }
            return new{id=r.Id,title=r.Title,theme=r.Theme,themeTitle=TamagochiDrawingThemes.ThemeLabel(r.Theme),level=r.Level,author=r.AuthorName,
                createdAt=r.CreatedAt,seed=r.Seed,version=r.Version,memory=r.MemoryText ?? "",story=TamagochiDrawingComposer.Story(r),preview=file};
        }).ToArray();
        return new{description=TamagochiDrawingThemes.LevelText(level),count=pet.Drawings.Count,capacity=TamagochiAlbum.Capacity,
            active=active==null ? null : new{title=active.Title,theme=active.Theme,phase=active.Phase,progress=active.Progress,level=active.Level},
            album};
        static string Safe(string text)=>string.Concat(text.Select(c=>char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_'));
    }

    // G.3B: the health record of one Tamagochi for the editor (read from PetState.Health only).
    private static object HealthSnapshot(PetState pet)
    {
        var h=TamagochiHealth.Ensure(pet);var kind=h.Definition;
        return new{illness=h.Illness ?? "none",title=kind?.Title ?? "Healthy",symptom=kind?.Symptom ?? "",ill=h.Ill,
            illForSeconds=h.IllFor,durationSeconds=h.IllnessDuration,remainingSeconds=h.RemainingIllness,
            symptomActive=h.ShowingSymptom!=null,symptomShowing=h.ShowingSymptom,nextSymptomIn=h.Ill ? Math.Max(0,h.NextSymptomAt-h.ActiveSeconds) : 0,
            symptomsShown=h.Symptoms,activeSeconds=h.ActiveSeconds,nextCheckIn=Math.Max(0,h.NextCheckAt-h.ActiveSeconds),checks=h.Checks,
            protectedFor=h.Protected ? h.ProtectedUntil-h.ActiveSeconds : 0,lastIllness=h.LastIllness,lastOutcome=h.LastOutcome.ToString(),
            lastEndedAgo=h.LastEndedAt>=0 ? h.ActiveSeconds-h.LastEndedAt : -1,examinations=h.Examinations,status=TamagochiHealth.Status(pet)};
    }
}
