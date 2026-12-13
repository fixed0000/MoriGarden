using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Mori;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ChaoActivity { Eat, Sleep, Play, Socialize, Leisure, Wander }
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum ActivityInterruptibility { Atomic, ShortSafe, LongOptional }
public sealed record ActivityAvailability(ChaoActivity Activity,bool Available,string Reason,float EstimatedDuration,
    ActivityInterruptibility Interruptibility,int AvailableTargetCount);
public sealed record ActivityScore(ActivityAvailability Availability,float Score)
{
    public ChaoOptionScore? Assessment { get; init; }
    public float BaseScore { get; init; }
    public float PersonalityAdjustment { get; init; }
    public float HabitAdjustment { get; init; }
    public float RhythmAdjustment { get; init; }
    public float FinalScore { get; init; }
    public float RepeatPenalty { get; init; }
    public float RandomVariation { get; init; }
    public IReadOnlyList<PersonalityContribution> Contributions { get; init; }=Array.Empty<PersonalityContribution>();
}
public sealed record ActivityCompletion(ChaoActivity Activity,double At);

// Category selection and commitment. No Godot dependency, targets, animation, movement,
// memories or relationships. Personality scoring is a separate pure component.
public sealed class ChaoActivityCoordinator
{
    private readonly Random random;
    private ChaoPersonality? cachedPersonality;
    private ChaoPersonalityActivityWeights personalityWeights=new(null);
    public int PersonalityRefreshes { get; private set; }
    private readonly Queue<ActivityCompletion> history=new();
    private readonly Dictionary<ChaoActivity,(string Reason,int Count,double Until)> failures=new();
    public ChaoActivity? SelectedActivity { get; private set; }
    public double Now { get; private set; }
    public double StartedAt { get; private set; }
    public double MinimumCommitment { get; private set; }
    public double MinimumRemaining=>Math.Max(0,StartedAt+MinimumCommitment-Now);
    public double CooldownUntil=>SelectedActivity is {} a && failures.TryGetValue(a,out var f) ? f.Until : 0;
    public string LastFailureReason { get; private set; }="";
    public string CurrentExecutor { get; private set; }="";
    public ActivityInterruptibility Interruptibility { get; private set; }=ActivityInterruptibility.LongOptional;
    public IReadOnlyList<ActivityScore> Scores { get; private set; }=Array.Empty<ActivityScore>();
    public ChaoDecision? LastDecision { get; private set; }
    public IReadOnlyList<ActivityScore> DecisionScores { get; private set; }=Array.Empty<ActivityScore>();
    public IReadOnlyList<ActivityCompletion> History=>history.ToArray();
    public int Selections { get; private set; }
    public int Interruptions { get; private set; }
    public int FailedAttempts { get; private set; }
    public int CompletedRepeats { get; private set; }
    public string LastCancellation { get; private set; }="";
    public ChaoActivity? LastFinishedActivity { get; private set; }
    public string LastOutcome { get; private set; }="";
    public string LastOutcomeReason { get; private set; }="";

    private void SetOutcome(string outcome,string reason)
    {
        if(SelectedActivity is not {} activity)return;
        LastFinishedActivity=activity;LastOutcome=outcome;LastOutcomeReason=reason;
    }
    public ChaoActivityCoordinator(Random random) => this.random=random;
    public void Advance(float seconds)
    {if(!float.IsFinite(seconds) || seconds<0)throw new ArgumentException("Invalid activity interval");Now+=seconds;}
    private static ChaoNeed? NeedFor(ChaoActivity a)=>a switch
    {ChaoActivity.Eat=>ChaoNeed.Hunger,ChaoActivity.Sleep=>ChaoNeed.Fatigue,ChaoActivity.Play=>ChaoNeed.Boredom,ChaoActivity.Socialize=>ChaoNeed.SocialNeed,_=>null};
    public IReadOnlyList<ActivityScore> Evaluate(PetState pet,IEnumerable<ActivityAvailability> available,GardenRhythmContext? rhythm=null)
    {
        if(!(cachedPersonality?.Equals(pet.Personality) ?? pet.Personality==null))
        {cachedPersonality=pet.Personality?.Copy();personalityWeights=new(cachedPersonality);PersonalityRefreshes++;}
        var needs=pet.Needs.Evaluate().Priorities.ToDictionary(n=>n.Need);
        var options=available.ToArray();
        var previous=history.LastOrDefault();
        Scores=options.Select(a=>
        {
            ActivityScore Unavailable(ActivityAvailability status,string reason) => new(status,0) {
                Assessment=ChaoDecisionEngine.Evaluate(
                    new(a.Activity.ToString(),null,ChaoFeasibility.Unavailable,reason,a.EstimatedDuration),
                    new(0,0,0)) };
            if(!a.Available || a.AvailableTargetCount<=0)
                return Unavailable(a,!a.Available ? a.Reason : "No available targets");
            if(failures.TryGetValue(a.Activity,out var failure) && Now<failure.Until)
            {
                string reason=$"Retry at {failure.Until:0.0}s: {failure.Reason}";
                return Unavailable(a with{Available=false,Reason=reason},reason);
            }
            ChaoNeed? need=NeedFor(a.Activity);
            float baseline=a.Activity switch {ChaoActivity.Leisure or ChaoActivity.Wander=>.15f,ChaoActivity.Play=>.12f,_=>.10f};
            float needWeight=a.Activity==ChaoActivity.Leisure ? needs[ChaoNeed.Boredom].Weight*.25f :
                need is {} activeNeed ? needs[activeNeed].Weight*.75f : 0;
            float score=baseline+needWeight;
            bool criticalPhysiology=a.Activity is ChaoActivity.Eat or ChaoActivity.Sleep && needs[need!.Value].Level==NeedUrgency.Critical;
            bool alternatives=options.Any(o=>o.Activity!=a.Activity && o.Available && o.AvailableTargetCount>0 && (!failures.TryGetValue(o.Activity,out var f) || f.Until<=Now));
            var personality=personalityWeights.Evaluate(a.Activity,score,need is {} n ? needs[n].Level : NeedUrgency.Low);
            float habit=pet.ActivityHabits.EffectiveBias(a.Activity,pet.History.Seconds);
            float daily=ChaoDailyRhythmScorer.Evaluate(a.Activity,rhythm).Adjustment;
            float penalty=previous?.Activity==a.Activity && !criticalPhysiology && alternatives ? .15f : 0;
            var option=new ChaoOption(a.Activity.ToString(),null,ChaoFeasibility.Routine,a.Reason,a.EstimatedDuration,
                NeedSatisfaction:need is {} relevant ? needs[relevant].Weight :
                    a.Activity==ChaoActivity.Leisure ? needs[ChaoNeed.Boredom].Weight : null);
            var factors=new ChaoDecisionFactors(baseline,needWeight,personality.Adjustment,Habit:habit,Rhythm:daily);
            var evaluated=ChaoDecisionEngine.Evaluate(option,factors,penalty);
            return new ActivityScore(a,evaluated.FinalScore)
            {Assessment=evaluated,BaseScore=score,PersonalityAdjustment=personality.Adjustment,HabitAdjustment=habit,RhythmAdjustment=daily,
                FinalScore=evaluated.BeforeRepeat,RepeatPenalty=penalty,Contributions=personality.Contributions};
        }).ToArray();
        return Scores;
    }
    public ChaoActivity? Choose(PetState pet,IEnumerable<ActivityAvailability> available,GardenRhythmContext? rhythm=null)
    {
        Evaluate(pet,available,rhythm);
        if(SelectedActivity!=null)return SelectedActivity;
        float best=Scores.Where(s=>s.Availability.Available).Select(s=>s.Score).DefaultIfEmpty(0).Max();
        // A critical available physiological need is deterministic; never gamble
        // away starvation/rest to a nearby optional score or Fickle jitter.
        var critical=pet.Needs.Evaluate().Priorities.Where(n=>n.Need is ChaoNeed.Hunger or ChaoNeed.Fatigue && n.Level==NeedUrgency.Critical)
            .OrderByDescending(n=>n.Weight).ThenBy(n=>n.Need).Select(n=>n.Need==ChaoNeed.Hunger ? ChaoActivity.Eat : ChaoActivity.Sleep)
            .Select(a=>Scores.FirstOrDefault(s=>s.Availability.Activity==a && s.Availability.Available && s.Score>0)).FirstOrDefault(s=>s!=null);
        ActivityAvailability selected;
        string reason;
        if(critical!=null){selected=critical.Availability;reason="Critical physiological need";}
        else
        {
            var close=Scores.Where(s=>s.Availability.Available && s.Score>0 && best-s.Score<=.12f+.000001f).ToArray();
            if(close.Length==0)
            {
                RecordDecision(null,"No eligible action with a positive score");
                return null;
            }
            if(close.Length==1){selected=close[0].Availability;reason="Only candidate within the close-choice window";}
            else
            {
                float baseBest=Scores.Where(s=>s.Availability.Available).Max(s=>s.BaseScore);
                close=close.Select(s=>s with{RandomVariation=baseBest-s.BaseScore<=.10f+.000001f && personalityWeights.MaximumVariation>0
                    ? ChaoDecisionEngine.Variation(random,personalityWeights.MaximumVariation) : 0}).ToArray();
                Scores=Scores.Select(s=>close.FirstOrDefault(c=>c.Availability.Activity==s.Availability.Activity) ?? s).ToArray();
                float Weight(ActivityScore row)=>Math.Max(.000001f,row.Score+row.RandomVariation);
                selected=ChaoDecisionEngine.PickWeighted(close,Weight,close.Sum(Weight),random).Availability;
                reason="Weighted choice among close candidates";
            }
        }
        RecordDecision(selected.Activity,reason);
        Adopt(selected.Activity,"pending start",selected.Interruptibility);
        return SelectedActivity;
    }
    private void RecordDecision(ChaoActivity? selected,string reason)
    {
        DecisionScores=Array.AsReadOnly(Scores.ToArray());
        LastDecision=new(selected is {} activity
            ? DecisionScores.First(row=>row.Availability.Activity==activity).Assessment?.Option : null,reason);
    }

    internal ChaoActionLifecycle? Lifecycle { get; set; }
    private ChaoAction? lastAppliedAction;
    private bool ExecutionOwned=>Lifecycle?.Current!=null ||
        Lifecycle?.Last is {} last && !ReferenceEquals(last,lastAppliedAction);
    internal bool Applied(ChaoAction action)=>ReferenceEquals(lastAppliedAction,action);
    internal bool ApplyActionResult(ChaoAction action)
    {
        if(Lifecycle?.Current!=null || !ReferenceEquals(Lifecycle?.Last,action) ||
            ReferenceEquals(lastAppliedAction,action) || action.Outcome==null)return false;
        lastAppliedAction=action;
        var expected=action.Category ?? (action.Type=="Wander" ? ChaoActivity.Wander : ChaoActivity.Leisure);
        if(SelectedActivity!=expected)return false;
        switch(action.Outcome)
        {
            case ChaoActionOutcome.Success:
            case ChaoActionOutcome.PeriodElapsed:Complete();break;
            case ChaoActionOutcome.ExecutionFailed:
            case ChaoActionOutcome.StartFailed:Fail(action.EndReason);break;
            case ChaoActionOutcome.Interrupted:Interrupt(action.EndReason);break;
            default:Suspend(action.EndReason);break;
        }
        return true;
    }
    public void Adopt(ChaoActivity activity,string executor,ActivityInterruptibility interruptibility)
    {
        if(ExecutionOwned && SelectedActivity!=activity)return;
        SetExecutor(activity,executor,interruptibility);
    }
    internal void AdoptManaged(ChaoAction action,ChaoActivity category)
    {
        if(Lifecycle?.Owns(action)==true)SetExecutor(category,action.Owner,action.Interruptibility);
    }
    private void SetExecutor(ChaoActivity activity,string executor,ActivityInterruptibility interruptibility)
    {
        if(SelectedActivity!=activity)
        {
            SelectedActivity=activity;StartedAt=Now;Selections++;
            MinimumCommitment=activity switch{ChaoActivity.Sleep=>35,ChaoActivity.Leisure=>8,ChaoActivity.Wander=>5,_=>0};
        }
        CurrentExecutor=executor;Interruptibility=interruptibility;
    }
    public bool CanJoinSocial => Interruptibility!=ActivityInterruptibility.Atomic && (SelectedActivity==null || SelectedActivity is ChaoActivity.Wander or ChaoActivity.Leisure &&
        Interruptibility==ActivityInterruptibility.LongOptional && MinimumRemaining<=0);
    public void ProtectTransition(string executor){CurrentExecutor=executor;Interruptibility=ActivityInterruptibility.Atomic;}
    private static float InterruptionScore(ActivityScore score)=>Math.Max(0,Math.Clamp(score.BaseScore+score.PersonalityAdjustment,0,1)-score.RepeatPenalty);
    public bool ShouldInterrupt(PetState pet,IEnumerable<ActivityAvailability> available,GardenRhythmContext? rhythm=null)
    {
        Evaluate(pet,available,rhythm);
        if(SelectedActivity==null || Interruptibility!=ActivityInterruptibility.LongOptional)return false;
        foreach(var need in pet.Needs.Evaluate().Priorities.Where(n=>n.Need is ChaoNeed.Hunger or ChaoNeed.Fatigue))
        {
            var target=need.Need==ChaoNeed.Hunger ? ChaoActivity.Eat : ChaoActivity.Sleep;
            // Preserve the pre-habit physiological interruption comparison.
            // Habits and rhythms rank the next choice; neither changes a live lease.
            float current=Scores.FirstOrDefault(s=>s.Availability.Activity==SelectedActivity) is {} active ? InterruptionScore(active) : 0;
            if(target==SelectedActivity || !Scores.Any(s=>s.Availability.Activity==target && s.Availability.Available && InterruptionScore(s)>current+.000001f))continue;
            if(need.Level==NeedUrgency.Critical || need.Level==NeedUrgency.High && MinimumRemaining<=0)return true;
        }
        return false;
    }
    public void Interrupt(string reason)
    {if(ExecutionOwned)return;SetOutcome("Cancelled",reason);LastCancellation=reason;Interruptions++;Clear();}
    public void Complete()
    {
        if(ExecutionOwned || SelectedActivity is not {} a)return;
        SetOutcome("Completed","Executor completed");
        if(history.LastOrDefault()?.Activity==a)CompletedRepeats++;
        history.Enqueue(new(a,Now));while(history.Count>5)history.Dequeue();failures.Remove(a);Clear();
    }
    public void Fail(string reason)
    {
        if(ExecutionOwned || SelectedActivity is not {} a)return;
        SetOutcome("Failed",reason);
        FailedAttempts++;
        var old=failures.GetValueOrDefault(a);int count=old.Reason==reason ? old.Count+1 : 1;
        failures[a]=(reason,count,Now+(count>=3 ? 12 : 4));LastFailureReason=$"{a}: {reason}";Clear();
    }
    public double RetryAt(ChaoActivity a)=>failures.TryGetValue(a,out var f) ? f.Until : 0;
    public void Suspend(string reason){if(ExecutionOwned)return;SetOutcome("Cancelled",reason);LastCancellation=reason;Clear();}
    private void Clear(){SelectedActivity=null;CurrentExecutor="";MinimumCommitment=0;Interruptibility=ActivityInterruptibility.LongOptional;}
    public string Describe()=>
        $"\nActivity: {SelectedActivity?.ToString() ?? "Idle"}\nExecutor: {CurrentExecutor}\nCommitment left: {MinimumRemaining:0.0}s\n"+
        string.Join('\n',Scores.Select(s=>$"{s.Availability.Activity}: base {s.BaseScore:0.00}, personality {s.PersonalityAdjustment:+0.00;-0.00;0.00}, habit {s.HabitAdjustment:+0.00;-0.00;0.00}, rhythm {s.RhythmAdjustment:+0.000;-0.000;0.000}, final {s.FinalScore:0.00}, repeat -{s.RepeatPenalty:0.00}, choice {s.Score:0.00}, variation {s.RandomVariation:+0.000;-0.000;0.000}\n  "+
            (s.Availability.Available ? string.Join(", ",s.Contributions.Select(c=>$"{c.Trait}={c.Normalized:0.00}: {c.Contribution:+0.00;-0.00;0.00}")) : s.Availability.Reason)))+
        $"\nLast completed: {history.LastOrDefault()?.Activity.ToString() ?? "None"}\nLast failure: {LastFailureReason}\nCancellation: {LastCancellation}\nSelections {Selections}, interruptions {Interruptions}";
}
