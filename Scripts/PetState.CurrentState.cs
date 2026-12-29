using System;
using System.Linq;
using System.Text.Json.Serialization;

namespace Mori;

public enum TamagochiStateEvent { FoodBite, MealFinished, PlayStarted, PlayFinished, PlayerContact,
    PositiveSocial, UnpleasantContact, DiscoveryNoticed, DiscoveryFinished, WakeDisturbed, Frightened }

public sealed partial class PetState
{
    public float SocialNeed { get; set; }=20;
    private TamagochiNeeds? needs;
    private TamagochiMood? mood;
    private long contactSequence;
    private TamagochiVocalSignals vocalSignals=new();
    internal TamagochiVocalSignals VocalSignals=>vocalSignals;
    private readonly System.Collections.Generic.Queue<string> contactOrder=new();
    private readonly System.Collections.Generic.HashSet<string> contacts=new(StringComparer.Ordinal);
    [JsonIgnore] public TamagochiDecisionSnapshot? ExpeditionDecision { get; internal set; }
    private readonly System.Collections.Generic.Dictionary<GardenDecisionStage,TamagochiDecisionSnapshot> gardenDecisions=new();
    internal void RecordGardenDecision(GardenDecisionStage stage,TamagochiDecisionSnapshot snapshot) => gardenDecisions[stage]=snapshot;
    internal TamagochiDecisionSnapshot? GardenDecisionAt(GardenDecisionStage stage)=>gardenDecisions.TryGetValue(stage,out var snapshot) ? snapshot : null;
    internal object GardenDecisionDiagnostics() => gardenDecisions.ToDictionary(entry=>entry.Key.ToString(),entry=>entry.Value);
    internal object? ThoughtOwner { get; set; }
    [JsonIgnore] public TamagochiDeliberationSnapshot? Deliberation { get; internal set; }
    [JsonIgnore] public TamagochiActivityCoordinator? GardenActivity { get; internal set; }
    [JsonIgnore] public GardenRhythmContext? DailyRhythm { get; internal set; }
    [JsonIgnore] public string GardenSleepAvailability { get; internal set; }="Not probed in an active garden";
    [JsonIgnore] public TamagochiNeeds Needs => needs ??=new(this);
    [JsonIgnore] public TamagochiMood Mood => mood ??=new(this);

    internal void AdvanceCurrentState(float seconds,bool sleeping)
    {
        if(!float.IsFinite(seconds) || seconds<0)throw new ArgumentException("Invalid state update interval");
        Needs.Advance(seconds,sleeping);Mood.Advance(seconds,sleeping);
    }
    internal void KeepCurrentRuntimeFrom(PetState source)
    {
        TamagochiToyAutonomy.Rebind(source,this);
        LearnedPreferences.KeepRuntimeFrom(source.LearnedPreferences);LeisureSelection=source.LeisureSelection;SocialSelection=source.SocialSelection;
        ActivityHabits.KeepRuntimeFrom(source.ActivityHabits);
        vocalSignals=source.vocalSignals;
        Deliberation=source.Deliberation; ThoughtOwner=source.ThoughtOwner; ExpeditionDecision=source.ExpeditionDecision;
        foreach(var entry in source.gardenDecisions)gardenDecisions[entry.Key]=entry.Value;
        KeepPhysiologyFrom(source);
        needs=source.needs?.CopyFor(this);mood=source.mood?.CopyFor(this);GardenActivity=source.GardenActivity;DailyRhythm=source.DailyRhythm;GardenSleepAvailability=source.GardenSleepAvailability;contactSequence=source.contactSequence;
        foreach(var id in source.contactOrder){contactOrder.Enqueue(id);contacts.Add(id);}
    }
    public string NewContactId(string source)=>source+":"+(++contactSequence).ToString(System.Globalization.CultureInfo.InvariantCulture);

    public bool ObserveEvent(TamagochiStateEvent kind,string source,string? contactId=null)
    {
        if(string.IsNullOrWhiteSpace(source) || source.Length>128)throw new ArgumentException("Invalid Tamagochi state event source");
        if(contactId!=null && (string.IsNullOrWhiteSpace(contactId) || contactId.Length>256))throw new ArgumentException("Invalid completed contact identity");
        var rule=kind switch
        {
            TamagochiStateEvent.FoodBite=>(TamagochiEmotion.Happy,.35f,3f,30,0f),
            TamagochiStateEvent.MealFinished=>(TamagochiEmotion.Happy,.6f,8f,40,0f),
            TamagochiStateEvent.PlayStarted=>(TamagochiEmotion.Happy,.45f,6f,35,0f),
            TamagochiStateEvent.PlayFinished=>(TamagochiEmotion.Excited,.65f,8f,45,0f),
            TamagochiStateEvent.PlayerContact=>(TamagochiEmotion.Happy,.55f,6f,40,6f),
            TamagochiStateEvent.PositiveSocial=>(TamagochiEmotion.Happy,.6f,8f,42,8f),
            TamagochiStateEvent.UnpleasantContact=>(TamagochiEmotion.Frustrated,.65f,8f,75,0f),
            TamagochiStateEvent.DiscoveryNoticed=>(TamagochiEmotion.Curious,.55f,6f,35,0f),
            TamagochiStateEvent.DiscoveryFinished=>(TamagochiEmotion.Happy,.6f,8f,40,0f),
            TamagochiStateEvent.WakeDisturbed=>(TamagochiEmotion.Frustrated,.7f,60f,80,0f),
            TamagochiStateEvent.Frightened=>(TamagochiEmotion.Afraid,.8f,3f,95,0f),
            _=>throw new ArgumentException("Unknown Tamagochi state event")
        };
        bool physical=false;
        if(rule.Item5>0)
        {
            // Explicit completion IDs are independent of the emotion source's cooldown.
            // Legacy callers receive frame-level idempotency, never one relief per call.
            string id=kind+":"+(contactId ?? source+"@"+Mood.Now.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
            if(id.Length>300)throw new ArgumentException("Invalid contact identity");
            if(contacts.Add(id))
            {
                contactOrder.Enqueue(id);while(contactOrder.Count>256)contacts.Remove(contactOrder.Dequeue());
                Needs.PositiveContact(rule.Item5);physical=true;
            }
        }
        bool emotion=Mood.React(rule.Item1,rule.Item2,rule.Item3,kind+":"+source,rule.Item4);
        if(emotion)vocalSignals.Accept(kind,source,contactId,Mood.Now);
        if(kind==TamagochiStateEvent.WakeDisturbed)Mood.WakeDisturbed();
        return physical || emotion;
    }
}
