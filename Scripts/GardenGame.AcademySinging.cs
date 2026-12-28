using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// G.4: the class desk's assistant, the walk of a newly handed pupil to its seat, and the singing
// lesson as the player sees it. The lesson rules stay in ChaoAcademy (booked level, 600 s, one grant);
// this is presentation only and never changes a skill: the teacher sings the lesson's phrase, the
// pupils listen, then one pupil at a time tries it at its own level (its current level, or the booked
// one once the lesson is half done), pauses between exercises, and everyone reacts in their own way.
// One voice at a time in the classroom; all of it stops when the player leaves the school.
public partial class GardenGame
{
    internal const string DeskStaffName="Nori";
    private (string Id,string Lesson)? pendingEnrolment;
    private ChaoHandoff? deskHandoff;
    private string deskLesson="";
    private readonly Dictionary<string,float> pupilArrivals=new();
    private int deskTalkLine;
    private const float ArrivalHop=.5f, ArrivalSpeed=.8f;

    private static readonly string[] DeskLines=
    {
        "Lessons are free. Every finished lesson teaches one level.",
        "Flute, Singing, Drawing and Dancing take turns: the lesson changes every thirty minutes.",
        "A pupil stays in class until the lesson is over, then you can take it home.",
        "Singing, Drawing and Dancing have five levels. A Chao can come back until it reaches level five.",
        "You can watch the class from the bench at the back."
    };
    private void TalkToDesk(){academyMessage.Text=$"{DeskStaffName}: {DeskLines[deskTalkLine++%DeskLines.Length]}";}
    private string ScheduleText()
    {
        var config=AcademyConfig.Default;var now=ChaoAcademy.Scheduled(pet);
        var next=ChaoAcademy.ScheduledAt(pet.Academy.ActiveSeconds+ChaoAcademy.NextChangeIn(pet)+1);
        var change=TimeSpan.FromSeconds(Math.Ceiling(ChaoAcademy.NextChangeIn(pet)));
        return $"{DeskStaffName}: Now: {now.Title} (up to level {now.MaxLevel}). Next: {next.Title} in {change:mm\\:ss}. "+
            $"The lessons take turns every {config.ScheduleSeconds/60:0} minutes; each lesson lasts {config.LessonSeconds/60:0} minutes.";
    }
    private string SeatsText()
    {
        int free=Math.Max(0,AcademyConfig.Default.Seats-pet.Academy.Students.Count);
        return free==0 ? $"{DeskStaffName}: The class is full right now ({AcademyConfig.Default.Seats} pupils)." : $"{DeskStaffName}: {free} of {AcademyConfig.Default.Seats} seats are free.";
    }
    private string PupilsText()
    {
        if(pet.Academy.Students.Count==0)return $"{DeskStaffName}: No pupils at the moment.";
        return $"{DeskStaffName}: "+string.Join(" ",pet.Academy.Students.OrderBy(s=>s.Seat).Select(s=>
        {
            var chao=ChaoAcademy.Resolve(pet,s.ChaoId);var lesson=ChaoLessonCatalog.Find(s.LessonId);
            return s.Status==AcademyStudentStatus.Learning
                ? $"{chao?.Name} learns {lesson?.Title} level {s.Level} ({100*s.ProgressSeconds/AcademyConfig.Default.LessonSeconds:0}%)."
                : $"{chao?.Name} finished {lesson?.Title} and is ready to go home.";
        }));
    }

    // ---- The desk assistant ---------------------------------------------------------------------
    private void BuildDeskStaff(Node3D root)
    {
        var staff=new Node3D{Name="DeskStaff",Position=AcademyArt.DeskStaff,Rotation=new(0,Mathf.Pi,0)};root.AddChild(staff);
        var art=ImportedChao.Build(staff,"stone");art.Name="DeskStaffArt";
        ClassLabel(staff,DeskStaffName,new(0,.72f,0),new Color("ffe7b0"));
    }
    private void StepDeskStaff(Node3D root,float dt)
    {
        if(root.GetNodeOrNull<Node3D>("DeskStaff/DeskStaffArt") is not {} art)return;
        ImportedChao.MovePose(art,0,false,false,false,false,false,false);
        if(deskHandoff is {} handed)
        {
            // Reaches for the handed Chao and looks at it.
            ImportedChao.Attend(art,this,handed.Layer.Body.Position+Vector3.Up*.3f,3,.3f);
            foreach(var (side,name) in new[]{(-1,"PaddleL"),(1,"PaddleR")})
                if(art.FindChild(name,true,false) is Node3D paw)paw.Rotation=new(-.9f,0,side*.25f);
        }
        else if(FlatDistance(player.Position,AcademyArt.ClassDesk)<3)ImportedChao.Attend(art,this,player.Position+Vector3.Up*1.0f,2,.3f);
    }

    // Where a pupil sits (its seat on the cushion).
    private static Vector3 SeatPoint(AcademyEnrollment s)=>AcademyArt.Seats[Math.Clamp(s.Seat,0,AcademyArt.Seats.Length-1)]+Vector3.Up*AcademyArt.SeatHeight;

    // A newly handed pupil hops down from the desk and walks (or crawls) to its seat.
    private void StepArrivals(Node3D pupils,float dt)
    {
        foreach(var id in pupilArrivals.Keys.ToArray())
        {
            var s=ChaoAcademy.Enrollment(pet,id);
            if(s==null || pupils.GetNodeOrNull<Node3D>("Pupil_"+id) is not {} seat || seat.GetNodeOrNull<Node3D>("Art") is not {} art){pupilArrivals.Remove(id);continue;}
            float t=pupilArrivals[id]+=dt;
            var end=SeatPoint(s);var floor=AcademyArt.DeskExit;
            float walk=floor.DistanceTo(end)/ArrivalSpeed;
            if(t<ArrivalHop)
            {
                float k=t/ArrivalHop;
                seat.Position=AcademyArt.DeskDrop.Lerp(floor,k)+Vector3.Up*Mathf.Sin(k*Mathf.Pi)*.15f;
                ImportedChao.MovePose(art,0,false,false,false,false,true,false);
            }
            else if(t<ArrivalHop+walk)
            {
                float k=(t-ArrivalHop)/walk;
                var from=floor;var to=end;
                seat.Position=from.Lerp(to,k);
                var heading=to-from;seat.Rotation=new(0,Mathf.Atan2(heading.X,heading.Z),0);
                ImportedChao.MovePose(art,t*7,true,false,false,false,false,false);
            }
            else
            {
                seat.Position=end;seat.Rotation=Vector3.Zero;
                ImportedChao.MovePose(art,0,false,false,false,false,false,false);
                pupilArrivals.Remove(id);
            }
        }
    }

    // ---- The singing lesson ---------------------------------------------------------------------
    private sealed class SingingClass
    {
        internal string Phase="Pause";
        internal float Time;
        internal int Turn;
        internal Node3D? Singer;
        internal string? SingerId;
        internal SongAudio? Audio;
        internal int Level;
        internal int Demos, Attempts;
        internal readonly Dictionary<string,SongAudio> Songs=new();
        internal readonly object TeacherVoice=new();
    }
    private SingingClass? singingClass;
    internal string SingingClassPhase=>singingClass?.Phase ?? "None";
    internal (int Demos,int Attempts) SingingClassCounts=>singingClass==null ? (0,0) : (singingClass.Demos,singingClass.Attempts);
    internal string? SingingClassSinger=>singingClass?.SingerId;
    internal int SingingClassLevel=>singingClass?.Level ?? 0;

    private SongTheme ClassTheme=>ChaoSongbook.Themes[(int)(pet.Academy.ActiveSeconds/AcademyConfig.Default.ScheduleSeconds/2)%ChaoSongbook.Themes.Count];

    // True while a singing lesson is in session (the singing pupils are then posed here).
    private bool StepSingingClass(Node3D root,Node3D teacherArt,Node3D pupilsRoot,float dt)
    {
        var learners=pet.Academy.Students.Where(s=>s.LessonId==ChaoLessonCatalog.Singing && s.Status==AcademyStudentStatus.Learning && !pupilArrivals.ContainsKey(s.ChaoId))
            .OrderBy(s=>s.Seat).ToArray();
        if(learners.Length==0){StopSingingClass();return false;}
        var c=singingClass??=new SingingClass();
        c.Time+=dt;
        Node3D? Art(string id)=>pupilsRoot.GetNodeOrNull<Node3D>($"Pupil_{id}/Art");
        SongAudio Song(string who,SongVoice voice,int level,string variantId)
        {
            string key=$"{who}/{ClassTheme.Id}/{level}";
            if(!c.Songs.TryGetValue(key,out var audio))
            {
                if(c.Songs.Count>16)c.Songs.Clear();
                c.Songs[key]=audio=ChaoSongbook.Render(ChaoSongbook.Perform(ClassTheme,level,voice,variantId),voice);
            }
            return audio;
        }
        var teacherHead=teacherArt.GlobalPosition+Vector3.Up*.4f;
        switch(c.Phase)
        {
            case "Pause":
                // Between exercises: pupils look at the teacher, now and then think.
                if(c.Time>=2.2f){c.Phase="Demo";c.Time=0;c.Audio=Song("teacher-lumi",SongVoice.For("teacher-lumi",null),5,"teacher-lumi");c.Singer=teacherArt;c.SingerId="teacher";c.Level=5;
                    ImportedChao.PlaySong(teacherArt,c.TeacherVoice,c.Audio);c.Demos++;}
                break;
            case "Demo":
            {
                float t=ImportedChao.SongPosition(teacherArt,c.TeacherVoice,c.Time);
                ImportedChao.SingPose(teacherArt,c.TeacherVoice,new(t,c.Audio!.MouthAt(t),.5f+.5f*MathF.Sin(t*1.7f),5,false,Mathf.Clamp(c.Time*3,0,1),false));
                if(c.Time>=c.Audio.Seconds+.3f){ImportedChao.EndSingPose(teacherArt,c.TeacherVoice);ImportedChao.StopSong(teacherArt,c.TeacherVoice);c.Phase="Listen";c.Time=0;c.Singer=null;c.SingerId=null;}
                break;
            }
            case "Listen":
                if(c.Time>=1.2f)
                {
                    var pupil=learners[c.Turn++%learners.Length];
                    var chao=ChaoAcademy.Resolve(pet,pupil.ChaoId);var art=Art(pupil.ChaoId);
                    if(chao==null || art==null){c.Phase="Pause";c.Time=0;break;}
                    int level=ChaoSongbook.ClassAttemptLevel(ChaoAcademy.Level(chao,ChaoLessonCatalog.Singing),pupil.Level,pupil.ProgressSeconds/AcademyConfig.Default.LessonSeconds);
                    c.Audio=Song(pupil.ChaoId,SongVoice.For(pupil.ChaoId,chao.Personality),level,pupil.ChaoId);
                    c.Singer=art;c.SingerId=pupil.ChaoId;c.Level=level;c.Phase="Attempt";c.Time=0;c.Attempts++;
                    ImportedChao.PlaySong(art,c,c.Audio);
                }
                break;
            case "Attempt":
            {
                if(c.Singer==null || !GodotObject.IsInstanceValid(c.Singer)){c.Phase="Pause";c.Time=0;break;}
                float t=ImportedChao.SongPosition(c.Singer,c,c.Time);
                ImportedChao.SingPose(c.Singer,c,new(t,c.Audio!.MouthAt(t),.5f+.5f*MathF.Sin(t*1.7f),c.Level,ImportedChao.CrawlsByNature(c.Singer),Mathf.Clamp(c.Time*3,0,1),false));
                if(c.Time>=c.Audio.Seconds+.25f)
                {
                    ImportedChao.EndSingPose(c.Singer,c);ImportedChao.StopSong(c.Singer,c);
                    c.Phase="React";c.Time=0;
                }
                break;
            }
            case "React":
                if(c.Time>=2.0f){c.Phase="Pause";c.Time=0;c.Singer=null;c.SingerId=null;}
                break;
        }
        // Everyone else: attention and their own small reactions (shared attention, faces, poses).
        foreach(var s in learners)
        {
            if(Art(s.ChaoId) is not {} art || s.ChaoId==c.SingerId && c.Phase=="Attempt")continue;
            var chao=ChaoAcademy.Resolve(pet,s.ChaoId);
            float own=ChaoCreativeSkills.Individual(s.ChaoId,"class/"+c.Attempts);
            ImportedChao.MovePose(art,0,false,false,false,false,false,false);
            switch(c.Phase)
            {
                case "Demo":
                    ImportedChao.Attend(art,this,teacherHead,2,.4f);
                    ImportedChao.Express(art,this,own<.5f ? ChaoExpression.Curious : ChaoExpression.Focused,.3f,.6f);
                    break;
                case "Attempt" when c.Singer!=null:
                    ImportedChao.Attend(art,this,c.Singer.GlobalPosition+Vector3.Up*.35f,2,.4f);
                    break;
                case "React" when s.ChaoId==c.SingerId:
                    // The singer's own feeling about its try.
                    bool proud=c.Level>=Math.Max(3,s.Level);
                    ImportedChao.Express(art,this,proud ? ChaoExpression.Delighted : own<.5f ? ChaoExpression.Happy : ChaoExpression.Focused,.3f,.8f);
                    if(proud)ImportedChao.IdeaPose(art,Mathf.Sin(Mathf.Clamp(c.Time/1.2f,0,1)*Mathf.Pi));
                    break;
                case "React":
                    ImportedChao.Attend(art,this,c.Singer!=null && GodotObject.IsInstanceValid(c.Singer) ? c.Singer.GlobalPosition+Vector3.Up*.35f : teacherHead,2,.4f);
                    if(chao!=null && (chao.Personality?.Kindness ?? 0)+50*own>40)ImportedChao.Express(art,this,ChaoExpression.Happy,.3f,.6f);
                    break;
                default:
                    ImportedChao.Attend(art,this,teacherHead,2,.4f);
                    if(own>.7f)ImportedChao.ThinkPose(art,Mathf.Clamp(2.2f-c.Time,0,1));
                    break;
            }
        }
        if(c.Phase!="Demo")
        {
            ImportedChao.MovePose(teacherArt,0,false,false,false,false,false,false);
            ImportedChao.Attend(teacherArt,this,c.Singer!=null && GodotObject.IsInstanceValid(c.Singer) ? c.Singer.GlobalPosition+Vector3.Up*.35f : AcademyArt.Seats[1]+Vector3.Up*.4f,2,.4f);
            if(c.Phase=="React")ImportedChao.Express(teacherArt,this,ChaoExpression.Happy,.3f,.7f);
        }
        return true;
    }

    // The lesson is over for now (no singing pupil, the player left): every voice fades, poses are freed.
    private void StopSingingClass()
    {
        if(singingClass is not {} c)return;
        singingClass=null;
        var teacher=world.GetNodeOrNull<Node3D>("AcademyClass/Teacher/TeacherArt");
        if(teacher!=null){ImportedChao.StopSong(teacher,c.TeacherVoice);ImportedChao.EndSingPose(teacher,c.TeacherVoice);}
        if(c.Singer!=null && GodotObject.IsInstanceValid(c.Singer)){ImportedChao.StopSong(c.Singer,c);ImportedChao.EndSingPose(c.Singer,c);}
    }
}
