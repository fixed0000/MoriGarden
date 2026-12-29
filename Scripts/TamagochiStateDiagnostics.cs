using System;
using System.Linq;
using System.Text;

namespace Mori;

public static class TamagochiStateDiagnostics
{
    public static object Capture(PetState pet,TamagochiExpressionDiagnostic? expression=null) => new
    {
        expression,
        deliberation=pet.Deliberation,
        gardenDecisions=pet.GardenDecisionDiagnostics(),
        dailyRhythm=TamagochiDailyRhythmScorer.Capture(pet,pet.DailyRhythm),
        physiology=pet.Physiology.Snapshot(),
        meters=new {pet.Fullness,Hunger=pet.Needs.Hunger,pet.Energy,Fatigue=pet.Needs.Fatigue,
            pet.Fun,Boredom=pet.Needs.Boredom,pet.Joy,pet.SocialNeed},
        mood=pet.Mood.Snapshot,
        learnedPreferences=pet.LearnedPreferenceDiagnostics(),
        activityHabits=pet.ActivityHabitDiagnostics(),
        placePreferences=pet.PlacePreferenceDiagnostics(),
        socialPartners=new{pet.SocialSelection.LastInteraction,pet.SocialSelection.LastChosenPartner,pet.SocialSelection.LastCompletedPartner,pet.SocialSelection.LastCandidates},
        priorities=pet.Needs.Evaluate(NeedActionContext.LongOptional).Priorities,
        activity=pet.GardenActivity==null ? null : new{pet.GardenActivity.SelectedActivity,pet.GardenActivity.StartedAt,pet.GardenActivity.MinimumRemaining,pet.GardenActivity.LastFailureReason,pet.GardenActivity.CurrentExecutor,pet.GardenActivity.Scores,pet.GardenActivity.History,pet.GardenActivity.LastFinishedActivity,pet.GardenActivity.LastOutcome,pet.GardenActivity.LastOutcomeReason,pet.GardenActivity.LastDecision,pet.GardenActivity.DecisionScores,lifecycle=pet.GardenActivity.Lifecycle?.Snapshot()},
        reactions=pet.Mood.ActiveReactions.Select(r=>new{r.Emotion,r.Intensity,r.Source,r.Priority,
            r.Duration,r.ExpiresAt,Remaining=Math.Max(0,r.ExpiresAt-pet.Mood.Now)}).ToArray()
    };
    public static string Describe(PetState pet,TamagochiExpressionDiagnostic? expression=null)
    {
        var mood=pet.Mood.Snapshot;var text=new StringBuilder();
        if(pet.DailyRhythm is {Enabled:true} rhythm)
        {
            var d=GardenDayCycle.Evaluate(rhythm.GardenSeconds);
            text.AppendLine($"Daily rhythm: garden {rhythm.GardenSeconds:F1}s / cycle {d.CyclePosition:F2} / {d.CurrentPhase}\nDaylight {d.DaylightIntensity:F3}, night {d.NightIntensity:F3}, personal offset {rhythm.PersonalPhaseOffset:+0.00;-0.00;0.00}s");
            text.AppendLine("Sleep: "+TamagochiDailyRhythmScorer.RestEligibility(pet.Energy,rhythm).Reason+" / "+pet.GardenSleepAvailability);
        }
        var physiology=pet.Physiology;
        text.AppendLine($"Physiology: {physiology.Resolve()} · {physiology.ActiveContext} · rest {pet.RestCycle.Kind}/{pet.RestCycle.Phase}"+(pet.Carry.Held ? $" · held by {pet.Carry.CarrierName} {pet.Carry.HeldSeconds:F0}s" : ""));
        text.AppendLine($"Energy: {(physiology.EnergyRecoverySource.Length>0 ? physiology.EnergyRecoverySource : physiology.EnergyDrainSource)} · last step {physiology.LastNet.Energy:+0.000;-0.000}");
        text.AppendLine($"Fullness {pet.Fullness:F1} / Hunger {pet.Needs.Hunger:F1}");
        text.AppendLine($"Energy {pet.Energy:F1} / Fatigue {pet.Needs.Fatigue:F1}");
        text.AppendLine($"Fun {pet.Fun:F1} / Boredom {pet.Needs.Boredom:F1}");
        text.AppendLine($"Joy {pet.Joy:F1} / SocialNeed {pet.SocialNeed:F1}\n");
        text.AppendLine($"Emotion: {mood.DominantEmotion} ({mood.EmotionIntensity:F2})");
        text.AppendLine($"Valence {mood.Valence:F2} / Arousal {mood.Arousal:F2}\n");
        if(expression!=null)text.AppendLine($"Face: {expression.CurrentExpression} (eyes: {expression.EyePicture})\nWhy: {expression.Reason}\nControlled by: {expression.Controller}{(expression.RemainingSeconds is {} left ? $", {left:F1}s left" : "")}\nAction: {expression.ActiveAction}\n");
        if(expression!=null)text.AppendLine($"Expression: {expression.CurrentExpression} / {expression.CurrentPose} / {expression.Source}\nVisual {expression.FinalVisualIntensity:F3} (smoothed {expression.SmoothedVisualIntensity:F3}) × personality {expression.AppliedPersonalityMultiplier:F3}\nBlink {expression.BlinkAmount:F3}; protected {expression.ProtectedAnimation}\n{expression.SuppressionReason}\n");
        else text.AppendLine("Expression: no active visual model\n");
        if(expression?.IdleGestures is {} gesture)text.AppendLine($"Idle gesture: {gesture.CurrentIdleGesture} / {gesture.CurrentPose}\nElapsed {gesture.GestureElapsed:F2}s / {gesture.GestureDuration:F2}s, next attempt {gesture.TimeUntilNextGesture:F2}s\nAmplitude {gesture.CurrentGestureAmplitude:F4}, C/E/F bonuses {gesture.CuriousContribution:F3}/{gesture.EnergeticContribution:F3}/{gesture.CarefreeContribution:F3}\nSolitude {gesture.SolitudePoseAdjustment:F4}; suppressed {gesture.Suppressed}: {gesture.SuppressionReason}\n");
        if(expression?.Voice is {} voice)text.AppendLine("Voice and vocal reactions (actual executor)\n"+System.Text.Json.JsonSerializer.Serialize(voice)+"\n");
        text.AppendLine("Need urgency and interruption eligibility");
        foreach(var need in pet.Needs.Evaluate(NeedActionContext.LongOptional).Priorities)
            text.AppendLine($"{need.Need}: {need.Level} / {need.Weight:F2}\n  {need.LevelSeconds:F0}s; interrupt long optional: {need.CanInterruptCurrentAction}");
        text.AppendLine("\nActive temporary reactions");
        foreach(var r in pet.Mood.ActiveReactions)
            text.AppendLine($"{r.Emotion} {r.Intensity:F2} / priority {r.Priority}\n  {Math.Max(0,r.ExpiresAt-pet.Mood.Now):F1}s left / {r.Source}");
        if(pet.Mood.ActiveReactions.Count==0)text.AppendLine("None");
        if(pet.GardenActivity!=null)text.AppendLine(pet.GardenActivity.Describe());
        text.AppendLine("\nInnate personality (unchanged)\n"+string.Join(", ",typeof(TamagochiPersonality).GetProperties().Select(p=>$"{p.Name}: {p.GetValue(pet.Personality ?? new TamagochiPersonality())}")));
        text.AppendLine($"\nFixed favorites\nToy: {pet.PreferredToy}; car compatibility: {pet.LikesToyCars}\nFruit: {pet.FavoriteFruit}; instrument: {pet.FavoriteInstrument}");
        text.AppendLine("\nLearned preferences");
        foreach(var group in Enum.GetValues<LearnedItemGroup>())
            foreach(var (id,entry) in group==LearnedItemGroup.Toy ? pet.LearnedPreferences.ToyPreferences : pet.LearnedPreferences.FruitPreferences)
                text.AppendLine($"{group} / {id}: {pet.LearnedPreferences.EffectiveBias(group,id,pet.History.Seconds):+0.000;-0.000;0.000}, experiences {entry.ExperienceCount}, last credit {entry.LastCreditSeconds:0.0}s");
        text.AppendLine("\nActivity habits вЂ” read-only");
        foreach(var a in TamagochiActivityHabits.Supported)
            text.AppendLine($"{a}: {pet.ActivityHabits.EffectiveBias(a,pet.History.Seconds):+0.000;-0.000;0.000}");
        text.AppendLine($"Last credit: {pet.ActivityHabits.LastCreditedCategory?.ToString() ?? "None"} @ {pet.ActivityHabits.LastCreditTime?.ToString("0.0") ?? "вЂ”"}s\nLast rejected credit: {pet.ActivityHabits.LastRejectedReason}");
        text.AppendLine("\nLeisure destination preferences");
        var leisure=pet.LeisureSelection;
        text.AppendLine($"Current: {leisure?.CurrentId ?? "None"} / {LeisureDestinationCatalog.Find(leisure?.CurrentId)?.Type.ToString() ?? "None"}\nArea: {leisure?.AreaId ?? "Inactive"}\nLast outcome: {leisure?.Outcome ?? "None"}\nRecent route: {leisure?.RecentRoute ?? "None"}; sky: {leisure?.RecentSky ?? "None"}");
        foreach(var score in TamagochiLeisurePreferenceScorer.Candidates(pet.History,LeisureDestinationCatalog.HasArea(leisure?.AreaId) ? leisure!.AreaId : LeisureDestinationCatalog.Area,
            leisure?.Destinations.Where(d=>d.Available).Select(d=>d.Id) ?? Array.Empty<string>(),leisure?.RecentRoute,leisure?.RecentSky))
            text.AppendLine($"{score.Id} / {score.Type} / {(score.Available ? "available" : "unavailable")}\n  learned {score.LearnedBias:0.000}, spatial {score.SpatialBias:+0.000;-0.000;0.000}, total {score.TotalBias:+0.000;-0.000;0.000}, weight {score.SelectionWeight:0.000}");
        text.AppendLine($"\nSocial partner preferences\nInteraction: {pet.SocialSelection.LastInteraction}; choice: {pet.SocialSelection.LastChosenPartner ?? "None"}; last completed: {pet.SocialSelection.LastCompletedPartner ?? "None"}");
        foreach(var score in pet.SocialSelection.LastCandidates)
            text.AppendLine($"{score.Id}: relation {score.Relationship} ({score.RelationshipContribution:+0.000;-0.000;0}), memory {score.PartnerBias:+0.000;-0.000;0} ({score.MemoryContribution:+0.000;-0.000;0})\n  eligible {score.Available}; partner {score.PartnerWeight:0.000} Г— distance {score.DistanceWeight:0.000} Г— recent {score.RecentMultiplier:0.00} = {score.FinalWeight:0.000}");
        return text.ToString();
    }
}
