using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// G.4/G.5/G.6: the shared mechanics of creative skills (singing, drawing, dancing).
// A creative skill is an Academy lesson with mastery levels 1..MaxLevel stored in PetState.Skills under
// its lesson id (the one learned-skills record the school, autonomy and the Tamagochi Editor share). This
// file owns only what every creative skill has in common:
//  · the mastery table: what a level means as qualities of a performance (accuracy, rhythm, length,
//    complexity, confidence, expressiveness), the same scale for every creative skill;
//  · the free-time policy: whether a Tamagochi feels like performing now (character, mood, boredom,
//    tiredness, recent activity, its own habit, the place, needs) and the configurable re-use period;
//  · the catalog of creative skills (lesson id, autonomy action, cooldown, energy floor).
// A specific skill turns a mastery into its own performance (TamagochiSongbook for singing, TamagochiDrawingComposer
// for drawing, TamagochiDanceBook for dancing); its runtime executor (TamagochiSinging, TamagochiDrawing, TamagochiDancing) runs it as one lifecycle action of the
// Leisure category.

// The qualities of one mastery level, each 0..1. Level 0 = not learned (no performance).
public sealed record CreativeMastery(int Level,float Accuracy,float RhythmStability,float Length,float Complexity,
    float Confidence,float Expressiveness)
{
    public bool Learned=>Level>0;
}

// One creative skill: its Academy lesson, its autonomous action name, the re-use period (seconds of
// the Tamagochi's own simulated time) and the energy below which nobody performs it.
public sealed record CreativeSkillDefinition(string LessonId,string Title,string Action,float CooldownSeconds,float CooldownVariation,
    float MinimumEnergy,float MinimumFullness);

// What the policy saw when it judged one admission (diagnostics, checks).
public sealed record CreativeDesire(float Probability,string Reason,IReadOnlyList<(string Factor,float Value)> Factors)
{
    public bool Wants=>Probability>0;
}

// What the place and the recent past look like for one admission. NearbyTamagochi counts awake Tamagochi within
// AudienceRadius; RecentlyPerformed: the previous finished leisure of this Tamagochi was this same skill.
public readonly record struct CreativeContext(double Now,double ReadyAt,int NearbyTamagochi,bool SuitablePlace,bool RecentlyPerformed);

public static class TamagochiCreativeSkills
{
    public const int MaxLevel=5;
    public const float AudienceRadius=4.5f;
    // G.4 start values. Singing: about once in a few minutes at most for an eager singer.
    public static readonly CreativeSkillDefinition Singing=new("singing","Singing","sing",CooldownSeconds:150,CooldownVariation:.25f,
        MinimumEnergy:30,MinimumFullness:25);
    // G.5 start values. Drawing takes longer than a song, so it comes back less often.
    public static readonly CreativeSkillDefinition Drawing=new("drawing","Drawing","draw",CooldownSeconds:240,CooldownVariation:.3f,
        MinimumEnergy:25,MinimumFullness:25);
    // G.6 start values: 180–240 s between two dances, each Pet a little different. Dancing is the most
    // active of the three, so it needs a little more energy.
    public static readonly CreativeSkillDefinition Dancing=new("dancing","Dancing","dance",CooldownSeconds:210,CooldownVariation:.14f,
        MinimumEnergy:35,MinimumFullness:25);
    public static readonly IReadOnlyList<CreativeSkillDefinition> All=new[]{Singing,Drawing,Dancing};
    public static CreativeSkillDefinition? Find(string? lessonId)=>All.FirstOrDefault(s=>s.LessonId==lessonId);

    // The one mastery scale of every creative skill. Every quality grows with the level, so two levels
    // differ in all of them at once (never only in loudness or speed).
    private static readonly CreativeMastery[] Table=
    {
        new(0,0,0,0,0,0,0),
        new(1,.35f,.40f,.30f,.20f,.25f,.15f),
        new(2,.58f,.62f,.50f,.40f,.45f,.32f),
        new(3,.80f,.84f,.70f,.62f,.68f,.52f),
        new(4,.92f,.94f,.85f,.82f,.85f,.75f),
        new(5,1.0f,1.0f,1.0f,1.0f,1.0f,1.0f)
    };
    // Who is performing which creative action right now (runtime only, never saved): the editor and
    // diagnostics read it; the stages (singing, drawing, dancing) write it.
    private static readonly Dictionary<string,string> performing=new();
    public static void MarkPerforming(string stableId,CreativeSkillDefinition skill,bool on)
    {
        lock(performing){if(on)performing[stableId]=skill.LessonId;else if(performing.TryGetValue(stableId,out var l) && l==skill.LessonId)performing.Remove(stableId);}
    }
    public static void SetPerformers(CreativeSkillDefinition skill,IEnumerable<string> stableIds)
    {
        lock(performing)
        {
            foreach(var id in performing.Where(p=>p.Value==skill.LessonId).Select(p=>p.Key).ToArray())performing.Remove(id);
            foreach(var id in stableIds)performing[id]=skill.LessonId;
        }
    }
    public static bool Performing(string stableId,CreativeSkillDefinition skill){lock(performing)return performing.TryGetValue(stableId,out var l) && l==skill.LessonId;}
    public static CreativeMastery Mastery(int level)=>Table[Math.Clamp(level,0,MaxLevel)];
    // The level a pupil shows in class while learning: its own level, or the booked one once the lesson
    // is half done (presentation only; the skill changes only when the lesson is finished).
    public static int ClassAttemptLevel(int current,int booked,double progress)=>
        Math.Clamp(progress>=.5 ? booked : Math.Max(1,current),1,MaxLevel);
    public static int Level(PetState tamagochi,CreativeSkillDefinition skill)=>Math.Clamp(TamagochiAcademy.Level(tamagochi,skill.LessonId),0,MaxLevel);

    // A stable 0..1 number of a Tamagochi for a purpose (its own habit, a favourite melody): never a shared
    // random stream, the same in every session.
    public static float Individual(string stableId,string purpose)
    {
        uint h=2166136261;
        foreach(char c in "MoriGarden/creative/"+purpose+"/"+stableId){h=unchecked((h^(byte)c)*16777619);h=unchecked((h^(byte)(c>>8))*16777619);}
        return (h%100000)/100000f;
    }

    // The re-use period after a performance (configurable per skill; each Tamagochi a little different).
    public static double Cooldown(CreativeSkillDefinition skill,string stableId)=>
        skill.CooldownSeconds*(1+skill.CooldownVariation*(Individual(stableId,"cooldown/"+skill.LessonId)*2-1));
}

// Whether a Tamagochi feels like performing a creative skill now. A probability, judged once per free
// leisure moment (not per note or frame), in the same way as the existing observation branch. The
// skill level shapes the performance, not the wish: it changes the chance only a little.
public static class TamagochiCreativePolicy
{
    public const float MaximumProbability=.65f;

    public static CreativeDesire Evaluate(PetState state,string stableId,CreativeSkillDefinition skill,in CreativeContext context)
    {
        var factors=new List<(string,float)>();
        CreativeDesire No(string reason)=>new(0,reason,factors);
        int level=TamagochiCreativeSkills.Level(state,skill);
        if(level<=0)return No($"{skill.Title} not learned");
        if(!state.CanAct)return No("Cannot act");
        if(state.Mood.Sleeping || state.RestCycle.IsSleeping())return No("Asleep");
        if(state.Energy<=skill.MinimumEnergy)return No("Too tired");
        if(state.Fullness<=skill.MinimumFullness)return No("Too hungry");
        if(context.Now<context.ReadyAt)return No("Re-use period");
        if(!context.SuitablePlace)return No("No suitable place");
        var needs=state.Needs.Evaluate().Priorities.ToDictionary(n=>n.Need);
        if(needs[TamagochiNeed.Hunger].Level>=NeedUrgency.High || needs[TamagochiNeed.Fatigue].Level>=NeedUrgency.High)return No("A stronger need comes first");
        // Illness: for singing, a sore throat, a cold, a runny nose or hiccups take the voice away; any
        // other illness (and every illness for a quiet skill such as drawing) only lowers the wish. A
        // symptom being shown always comes first (one action system).
        var health=TamagochiHealth.Ensure(state);
        if(health.ShowingSymptom!=null)return No("Showing a symptom");
        var illness=health.Ill ? health.Definition : null;
        if(skill==TamagochiCreativeSkills.Singing && illness?.Gesture is TamagochiSymptomGesture.Cough or TamagochiSymptomGesture.Sneeze or TamagochiSymptomGesture.WipeNose or TamagochiSymptomGesture.Hiccup)
            return No("Unwell: "+illness.Title);
        var mood=state.Mood.Snapshot;
        if(mood.DominantEmotion is TamagochiEmotion.Afraid or TamagochiEmotion.Frustrated && mood.EmotionIntensity>.45f)return No("Upset");
        var t=TamagochiPersonalityActivityWeights.Normalize(state.Personality);
        float Add(string name,float value){factors.Add((name,value));return value;}
        float p=Add("base",.40f);
        p*=Add("level",.85f+.06f*level);
        p*=Add("character",Character(skill,t));
        float moodFactor=mood.DominantEmotion is TamagochiEmotion.Sad or TamagochiEmotion.Lonely ? .6f : mood.DominantEmotion==TamagochiEmotion.Sleepy ? .5f : 1+.35f*Math.Clamp(mood.Valence,-1,1);
        p*=Add("mood",Math.Clamp(moodFactor,.3f,1.4f));
        p*=Add("boredom",.7f+.6f*Math.Clamp(needs[TamagochiNeed.Boredom].Weight,0,1));
        p*=Add("tiredness",Math.Clamp((state.Energy-skill.MinimumEnergy)/40f,0,1));
        // Calm, solitary Tamagochi prefer to sing alone; sociable ones enjoy an audience. Drawing is quiet
        // work: a crowd around makes it a little less likely for everyone, more so for solitary Tamagochi.
        int near=Math.Min(3,Math.Max(0,context.NearbyTamagochi));
        float audience=skill==TamagochiCreativeSkills.Drawing ? 1-.06f*near-.12f*Math.Max(0,t.Solitude)*near+.04f*Math.Max(0,-t.Solitude)*near :
            t.Solitude>=0 ? 1-.22f*t.Solitude*near : 1+.12f*(-t.Solitude)*near+.06f*Math.Max(0,t.Chatty)*near;
        p*=Add("place",Math.Clamp(audience,.25f,1.5f));
        p*=Add("habit",.8f+.4f*TamagochiCreativeSkills.Individual(stableId,"habit/"+skill.LessonId));
        if(context.RecentlyPerformed)p*=Add("recent",.5f);
        // An ill Pet moves about even less than it sings or draws.
        if(illness!=null)p*=Add("illness",skill==TamagochiCreativeSkills.Dancing ? .25f : .4f);
        p=Math.Clamp(p,0,MaximumProbability);
        return new(p,p>0 ? "Feels like "+skill.Action : "No positive wish",factors);
    }
    // Who enjoys a skill by character: lively, chatty Tamagochi sing; curious, skilful, calm ones draw;
    // energetic, carefree, charming ones dance.
    private static float Character(CreativeSkillDefinition skill,NormalizedTamagochiPersonality t)=>skill==TamagochiCreativeSkills.Drawing
        ? Math.Clamp(1+.25f*t.Curious+.15f*t.Skillful-.12f*t.Energetic+.08f*t.Solitude+.08f*t.Naive,.35f,1.7f)
        : skill==TamagochiCreativeSkills.Dancing ? Math.Clamp(1+.28f*t.Energetic+.12f*t.Carefree+.12f*t.Charm+.06f*t.Naive-.06f*t.Solitude,.35f,1.7f)
        : Math.Clamp(1+.25f*t.Chatty+.15f*t.Energetic+.10f*t.Charm+.10f*t.Carefree,.35f,1.7f);
}
