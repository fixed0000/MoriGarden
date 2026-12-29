using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Mori;

// G.3A Tamagochi Academy: one learning system for every kind of lesson. The catalog describes what can be
// learned; the shared configuration sets lesson length, schedule period and seats; AcademyState (on the
// profile owner's PetState) is the one saved record of the school; each Tamagochi keeps what it learned in
// PetState.Skills. Time is the school's own active game time (AcademyState.ActiveSeconds), advanced
// only by unpaused game frames, never by the system clock: no category has its own timer, save format
// or completion code.
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum LessonCategory { Singing, Drawing, Dancing, Instrument, Exercise }

// The one completion rule: a finished lesson grants the level it was booked for, exactly once.
public enum LessonCompletion { GrantBookedLevel }

// Id is a stable save key (PetState.Skills, AcademyEnrollment.LessonId). MaxLevel 1 is a one-time
// ability (an instrument); higher values are multi-level skills (singing, drawing, dancing).
// Autonomy names the autonomous action that uses the skill. Implemented lessons have a complete game
// behaviour and are the only ones the schedule may offer; the rest are planned stages (Stage).
public sealed record LessonDefinition(string Id,string Title,LessonCategory Category,int MaxLevel,string Autonomy,
    bool Implemented,string Stage,LessonCompletion Completion=LessonCompletion.GrantBookedLevel)
{
    public bool OneTime=>MaxLevel==1;
}

public static class TamagochiLessonCatalog
{
    public const string Flute="instrument-flute";
    public const string Singing="singing";
    public const string Drawing="drawing";
    public const string Dancing="dancing";
    public static readonly IReadOnlyList<LessonDefinition> All=new LessonDefinition[]
    {
        new(Singing,"Singing",LessonCategory.Singing,5,"sing",true,"G.4"),
        new(Drawing,"Drawing",LessonCategory.Drawing,5,"draw",true,"G.5"),
        // G.6: one skill of five levels (the two one-time dances planned in G.3A became its phrases).
        new(Dancing,"Dancing",LessonCategory.Dancing,5,"dance",true,"G.6"),
        new(Flute,"Flute",LessonCategory.Instrument,1,"play-learned-flute",true,"G.3A"),
        new("instrument-drums","Drums",LessonCategory.Instrument,1,"play-learned-drums",false,"later"),
        new("instrument-guitar","Electric Guitar",LessonCategory.Instrument,1,"play-learned-guitar",false,"later"),
        new("instrument-synthesizer","Synthesizer",LessonCategory.Instrument,1,"play-learned-synthesizer",false,"later"),
        new("exercise-gymnastics","Gymnastics",LessonCategory.Exercise,1,"exercise",false,"later")
    };
    public static LessonDefinition? Find(string? id)=>All.FirstOrDefault(l=>l.Id==id);
    public static IEnumerable<LessonDefinition> Implemented=>All.Where(l=>l.Implemented);
}

// Shared configuration of the school (MoriGarden start values). Schedule lists the lessons in their
// cyclic order; only implemented lessons are accepted. G.4–G.6: the flute (first, as in G.3A), singing,
// drawing and dancing take turns every period.
public sealed record AcademyConfig(float LessonSeconds,float ScheduleSeconds,int Seats,IReadOnlyList<string> Schedule)
{
    public static readonly AcademyConfig Default=new(600,1800,4,new[]{TamagochiLessonCatalog.Flute,TamagochiLessonCatalog.Singing,TamagochiLessonCatalog.Drawing,TamagochiLessonCatalog.Dancing});
    public AcademyConfig Checked()
    {
        if(!float.IsFinite(LessonSeconds) || LessonSeconds<=0 || !float.IsFinite(ScheduleSeconds) || ScheduleSeconds<=0 || Seats is <1 or >8 ||
           Schedule.Count==0 || Schedule.Any(id=>TamagochiLessonCatalog.Find(id) is not {Implemented:true}))
            throw new ArgumentException("The academy needs a positive lesson length and period, 1–8 seats and a schedule of implemented lessons.");
        return this;
    }
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AcademyStudentStatus { Learning, Completed, Collected }

// One booking of one Tamagochi. Level is the level this lesson grants (the Tamagochi's level at enrolment + 1);
// Granted is set together with the grant and never cleared, so a completion can never pay twice.
public sealed class AcademyEnrollment
{
    public string Id { get; set; }=Guid.NewGuid().ToString("N");
    public string TamagochiId { get; set; }="";
    public string LessonId { get; set; }="";
    public int Level { get; set; }
    public int Seat { get; set; }
    public double ProgressSeconds { get; set; }
    public AcademyStudentStatus Status { get; set; }
    public bool Granted { get; set; }
    // Where the Tamagochi lived when it was enrolled ("garden" for residents; Mori's area for the main Tamagochi).
    public string HomeArea { get; set; }="garden";
    public double EnrolledAt { get; set; }
}

// The school's saved state (profile owner only).
public sealed class AcademyState
{
    public double ActiveSeconds { get; set; }
    public List<AcademyEnrollment> Students { get; set; }=new();
    // Enrollment ids whose result was granted (kept after collection): a replayed save or an edited
    // enrollment cannot pay a second time.
    public List<string> Receipts { get; set; }=new();
    public void Validate(PetState owner,AcademyConfig? config=null)
    {
        config??=AcademyConfig.Default;
        ActiveSeconds=double.IsFinite(ActiveSeconds) ? Math.Clamp(ActiveSeconds,0,1e12) : 0;
        Receipts=(Receipts ?? new()).Where(DiscoveryMemory.ValidId).Distinct(StringComparer.Ordinal).TakeLast(256).ToList();
        var seats=new HashSet<int>();var tamagochi=new HashSet<string>(StringComparer.Ordinal);
        Students=(Students ?? new()).Where(s=>s!=null && DiscoveryMemory.ValidId(s.Id) && TamagochiLessonCatalog.Find(s.LessonId) is {} lesson &&
                s.Level>=1 && s.Level<=lesson.MaxLevel && s.Status!=AcademyStudentStatus.Collected &&
                TamagochiAcademy.Resolve(owner,s.TamagochiId) is {CanAct:true} && tamagochi.Add(s.TamagochiId))
            .Take(config.Seats).ToList();
        foreach(var student in Students)
        {
            student.ProgressSeconds=double.IsFinite(student.ProgressSeconds) ? Math.Clamp(student.ProgressSeconds,0,config.LessonSeconds) : 0;
            if(student.Granted || Receipts.Contains(student.Id)){student.Granted=true;student.Status=AcademyStudentStatus.Completed;}
            if(student.Seat<0 || student.Seat>=config.Seats || seats.Contains(student.Seat))student.Seat=Enumerable.Range(0,config.Seats).First(i=>!seats.Contains(i));
            seats.Add(student.Seat);
            student.HomeArea=string.IsNullOrWhiteSpace(student.HomeArea) ? "garden" : student.HomeArea;
        }
    }
}

public sealed record AcademyGrant(AcademyEnrollment Enrollment,PetState Tamagochi,int Before,int After);

public static class TamagochiAcademy
{
    // The live state of a Tamagochi by its stable id: the owner is "main", residents by their egg id. Never a copy.
    public static PetState? Resolve(PetState owner,string? id)=>id=="main" ? owner :
        owner.GardenEggs.FirstOrDefault(e=>e.Id==id && e.Hatched)?.Tamagochi;

    public static AcademyEnrollment? Enrollment(PetState owner,string id)=>owner.Academy.Students.FirstOrDefault(s=>s.TamagochiId==id);
    // Learning or finished but not yet collected: the Tamagochi is at the school.
    public static bool AtSchool(PetState owner,string id)=>Enrollment(owner,id)!=null;
    public static bool Learning(PetState owner,string id)=>Enrollment(owner,id)?.Status==AcademyStudentStatus.Learning;

    public static LessonDefinition Scheduled(PetState owner,AcademyConfig? config=null)=>ScheduledAt(owner.Academy.ActiveSeconds,config);
    public static LessonDefinition ScheduledAt(double activeSeconds,AcademyConfig? config=null)
    {
        config??=AcademyConfig.Default;
        int index=(int)(Math.Floor(Math.Max(0,activeSeconds)/config.ScheduleSeconds)%config.Schedule.Count);
        return TamagochiLessonCatalog.Find(config.Schedule[index])!;
    }
    public static double NextChangeIn(PetState owner,AcademyConfig? config=null)
    {
        config??=AcademyConfig.Default;
        return config.ScheduleSeconds-owner.Academy.ActiveSeconds%config.ScheduleSeconds;
    }
    public static int Level(PetState tamagochi,string lessonId)=>tamagochi.Skills.TryGetValue(lessonId,out int level) ? level : 0;
    public static double Remaining(AcademyEnrollment student,AcademyConfig? config=null)=>
        Math.Max(0,(config ?? AcademyConfig.Default).LessonSeconds-student.ProgressSeconds);

    // Every refusal names its reason. Null: the Tamagochi may join the current lesson.
    public static string? EnrollProblem(PetState owner,string id,AcademyConfig? config=null)
    {
        config??=AcademyConfig.Default;
        var tamagochi=Resolve(owner,id);
        if(tamagochi==null)return "This Tamagochi is not in your garden.";
        if(Enrollment(owner,id) is {} booked)
            return booked.Status==AcademyStudentStatus.Learning ? $"{tamagochi.Name} is already in a lesson." : $"{tamagochi.Name} is waiting to be taken home.";
        if(tamagochi.IsEgg)return "An egg cannot attend lessons.";
        if(!tamagochi.CanAct)return $"{tamagochi.Name} cannot attend lessons right now ({tamagochi.LifeStage}).";
        if(owner.Academy.Students.Count>=config.Seats)return $"The class is full ({config.Seats} pupils).";
        var lesson=Scheduled(owner,config);
        if(!lesson.Implemented)return $"{lesson.Title} lessons are not available yet.";
        int level=Level(tamagochi,lesson.Id);
        if(level>=lesson.MaxLevel)return lesson.OneTime ? $"{tamagochi.Name} has already learned {lesson.Title}." : $"{tamagochi.Name} already knows {lesson.Title} at the top level ({lesson.MaxLevel}).";
        return null;
    }

    public static AcademyEnrollment Enroll(PetState owner,string id,string homeArea,AcademyConfig? config=null)
    {
        config??=AcademyConfig.Default;
        if(EnrollProblem(owner,id,config) is {} problem)throw new InvalidOperationException(problem);
        var lesson=Scheduled(owner,config);var tamagochi=Resolve(owner,id)!;
        var taken=owner.Academy.Students.Select(s=>s.Seat).ToHashSet();
        var student=new AcademyEnrollment{TamagochiId=id,LessonId=lesson.Id,Level=Level(tamagochi,lesson.Id)+1,Seat=Enumerable.Range(0,config.Seats).First(i=>!taken.Contains(i)),
            Status=AcademyStudentStatus.Learning,HomeArea=string.IsNullOrWhiteSpace(homeArea) ? "garden" : homeArea,EnrolledAt=owner.Academy.ActiveSeconds};
        owner.Academy.Students.Add(student);
        return student;
    }

    // One active-time step of the school: the clock, every lesson's progress and the completions
    // (granted once). The lesson of a started booking never changes with the schedule.
    public static List<AcademyGrant> Advance(PetState owner,float seconds,AcademyConfig? config=null)
    {
        config??=AcademyConfig.Default;
        if(!float.IsFinite(seconds) || seconds<0)throw new ArgumentException("Invalid academy interval");
        var grants=new List<AcademyGrant>();
        if(seconds==0)return grants;
        owner.Academy.ActiveSeconds+=seconds;
        foreach(var student in owner.Academy.Students)
        {
            if(student.Status!=AcademyStudentStatus.Learning)continue;
            student.ProgressSeconds=Math.Min(config.LessonSeconds,student.ProgressSeconds+seconds);
            if(student.ProgressSeconds>=config.LessonSeconds && Complete(owner,student) is {} grant)grants.Add(grant);
        }
        return grants;
    }

    private static AcademyGrant? Complete(PetState owner,AcademyEnrollment student)
    {
        student.Status=AcademyStudentStatus.Completed;
        if(student.Granted || owner.Academy.Receipts.Contains(student.Id)){student.Granted=true;return null;}
        var tamagochi=Resolve(owner,student.TamagochiId);var lesson=TamagochiLessonCatalog.Find(student.LessonId);
        student.Granted=true;owner.Academy.Receipts.Add(student.Id);
        if(owner.Academy.Receipts.Count>256)owner.Academy.Receipts.RemoveAt(0);
        if(tamagochi==null || lesson==null)return null;
        // An editor change during the lesson already set the level: the booked level is never added on top.
        int before=Level(tamagochi,lesson.Id),after=Math.Clamp(Math.Max(before,student.Level),0,lesson.MaxLevel);
        if(after>0)tamagochi.Skills[lesson.Id]=after;
        return new(student,tamagochi,before,after);
    }

    // The player takes a Tamagochi home: only after its lesson has finished.
    public static string? CollectProblem(PetState owner,string id,AcademyConfig? config=null)
    {
        var student=Enrollment(owner,id);var tamagochi=Resolve(owner,id);
        if(student==null || tamagochi==null)return "This Tamagochi is not at the academy.";
        if(student.Status==AcademyStudentStatus.Learning)
            return $"{tamagochi.Name} is still learning ({Math.Ceiling(Remaining(student,config)/60):0} min left).";
        return null;
    }
    public static AcademyEnrollment Collect(PetState owner,string id,AcademyConfig? config=null)
    {
        if(CollectProblem(owner,id,config) is {} problem)throw new InvalidOperationException(problem);
        var student=Enrollment(owner,id)!;
        owner.Academy.Students.Remove(student);
        student.Status=AcademyStudentStatus.Collected;
        return student;
    }

    // Skills of one Tamagochi: known ids, levels 0..MaxLevel, zero levels dropped.
    public static void ValidateSkills(PetState tamagochi)
    {
        tamagochi.Skills??=new();
        foreach(var key in tamagochi.Skills.Keys.ToArray())
        {
            var lesson=TamagochiLessonCatalog.Find(key);
            if(lesson==null){tamagochi.Skills.Remove(key);continue;}
            int level=Math.Clamp(tamagochi.Skills[key],0,lesson.MaxLevel);
            if(level==0)tamagochi.Skills.Remove(key);else tamagochi.Skills[key]=level;
        }
    }
    // The Tamagochi Editor's shared validation of a skill level.
    public static void ValidateEditor(string id,int level)
    {
        var lesson=TamagochiLessonCatalog.Find(id) ?? throw new ArgumentException("Unknown skill: "+id);
        if(!lesson.Implemented)throw new ArgumentException($"{lesson.Title} is not implemented yet.");
        if(level<0 || level>lesson.MaxLevel)throw new ArgumentException($"{lesson.Title} level must be between 0 and {lesson.MaxLevel}.");
    }
}
