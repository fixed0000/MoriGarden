using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// G.6: the dancing lesson as the player sees it. The lesson rules stay in TamagochiAcademy (booked level,
// 600 s, one grant); this is presentation only and never changes a skill. The pupils come from their
// cushions to four places on the rug, well apart; each round the teacher shows one lesson phrase, then
// all pupils repeat it together on the shared beat, each at its own level (its current one, or the
// booked one once the lesson is half done), and finally everyone takes a breath in its own way. A pupil
// that cannot stand yet joins in sitting. Everything stops when the player leaves the school.
public partial class GardenGame
{
    private sealed class DancingClass
    {
        internal string Phase="Gather";
        internal float Time;
        internal int Round;
        internal int Demos,Attempts,Reactions;
        internal DancePerformance? Demo;
        internal readonly Dictionary<string,DancePerformance> Tries=new();
        internal readonly object Pose=new();
    }
    private DancingClass? dancingClass;
    internal string DancingClassPhase=>dancingClass?.Phase ?? "None";
    internal float DancingClassTime=>dancingClass?.Time ?? 0;
    internal (int Demos,int Attempts,int Reactions) DancingClassCounts=>dancingClass==null ? (0,0,0) : (dancingClass.Demos,dancingClass.Attempts,dancingClass.Reactions);
    internal DancePerformance? DancingClassDemo=>dancingClass?.Demo;
    internal IReadOnlyDictionary<string,DancePerformance> DancingClassTries=>dancingClass?.Tries ?? new Dictionary<string,DancePerformance>();
    // The pupils' places on the open part of the rug, behind the cushions: 1.5 m apart.
    internal const float DanceRowZ=2.5f, ClassWalkSpeed=.6f;
    internal static Vector3 PupilDancePlace(AcademyEnrollment s)=>new(AcademyArt.Seats[Math.Clamp(s.Seat,0,AcademyArt.Seats.Length-1)].X,RugTop,DanceRowZ);

    // True while a dancing lesson is in session (the dancing pupils are then posed here).
    private bool StepDancingClass(Node3D root,Node3D teacherArt,Node3D pupilsRoot,float dt)
    {
        var learners=pet.Academy.Students.Where(s=>s.LessonId==TamagochiLessonCatalog.Dancing && s.Status==AcademyStudentStatus.Learning && !pupilArrivals.ContainsKey(s.TamagochiId))
            .OrderBy(s=>s.Seat).ToArray();
        if(learners.Length==0){StopDancingClass();return false;}
        var c=dancingClass??=new DancingClass();
        c.Time+=dt;
        Node3D? Art(string id)=>pupilsRoot.GetNodeOrNull<Node3D>($"Pupil_{id}/Art");
        var teacher=(Node3D)teacherArt.GetParent();
        const float teacherHeading=Mathf.Pi; // the teacher faces the class (-Z); pupils face +Z
        var teacherSpot=AcademyArt.TeacherSpot+Vector3.Up*RugTop;
        var still=TamagochiDanceBook.PerformLesson(0,1,"still");
        bool everyoneHere=learners.All(s=>Art(s.TamagochiId)?.GetParent() is Node3D body && new Vector2(body.Position.X-PupilDancePlace(s).X,body.Position.Z-PupilDancePlace(s).Z).Length()<.2f);
        switch(c.Phase)
        {
            case "Gather":
                if(everyoneHere && c.Time>=1.6f)
                {c.Demo=TamagochiDanceBook.PerformLesson(c.Round,5,"teacher-lumi");c.Phase="Demo";c.Time=0;c.Demos++;}
                break;
            case "Demo":
                if(c.Time>=c.Demo!.Seconds+.6f){c.Phase="Ready";c.Time=0;}
                break;
            case "Ready":
                if(c.Time>=1.4f)
                {
                    c.Tries.Clear();
                    foreach(var s in learners)
                    {
                        var tamagochi=TamagochiAcademy.Resolve(pet,s.TamagochiId);if(tamagochi==null || Art(s.TamagochiId) is not {} art)continue;
                        int level=TamagochiCreativeSkills.ClassAttemptLevel(TamagochiAcademy.Level(tamagochi,TamagochiLessonCatalog.Dancing),s.Level,s.ProgressSeconds/AcademyConfig.Default.LessonSeconds);
                        c.Tries[s.TamagochiId]=TamagochiDanceBook.PerformLesson(c.Round,level,s.TamagochiId,ImportedTamagochi.CrawlsByNature(art));c.Attempts++;
                    }
                    c.Phase="Try";c.Time=0;
                }
                break;
            case "Try":
                if(c.Tries.Count==0 || c.Time>=c.Tries.Values.Max(t=>t.Seconds)+.4f){c.Phase="React";c.Time=0;c.Reactions+=c.Tries.Count;}
                break;
            case "React":
                if(c.Time>=2.6f){c.Phase="Gather";c.Time=0;c.Round++;}
                break;
        }
        foreach(var s in learners)
        {
            if(Art(s.TamagochiId) is not {} art || art.GetParent() is not Node3D body)continue;
            var tamagochi=TamagochiAcademy.Resolve(pet,s.TamagochiId);
            var place=PupilDancePlace(s);bool sits=ImportedTamagochi.CrawlsByNature(art);
            if(c.Phase=="Try" && c.Tries.TryGetValue(s.TamagochiId,out var dance))
            {
                float t=Mathf.Min(c.Time,dance.Seconds);
                ClassDance(art,body,c.Pose,dance,t,Mathf.SmoothStep(0,1,Mathf.Clamp(c.Time/.4f,0,1))*(1-Mathf.SmoothStep(0,1,Mathf.Clamp((c.Time-dance.Seconds)/.35f,0,1))),place,0);
                ImportedTamagochi.ReleaseAttention(art,this);
                ImportedTamagochi.Express(art,c.Pose,dance.Level<=2 ? TamagochiExpression.Focused : TamagochiExpression.Happy,.3f,.6f);
                continue;
            }
            var way=place-body.Position;way.Y=0;
            if(way.Length()>.02f && c.Phase=="Gather")
            {
                // From the cushion to its place on the rug (walking, or crawling for a Pet that crawls).
                ImportedTamagochi.EndDancePose(art,c.Pose);
                body.Position=body.Position.MoveToward(place,ClassWalkSpeed*dt);
                body.Rotation=new(0,Mathf.LerpAngle(body.Rotation.Y,Mathf.Atan2(way.X,way.Z),1-Mathf.Exp(-9*dt)),0);
                ImportedTamagochi.MovePose(art,c.Time*7,true,false,false,false,false,false);
                continue;
            }
            // Watching the teacher (or resting) on its place.
            body.Rotation=new(0,Mathf.LerpAngle(body.Rotation.Y,0,1-Mathf.Exp(-7*dt)),0);
            ImportedTamagochi.DancePose(art,c.Pose,new(still.At(0),body.GlobalPosition,body.Rotation.Y,sits,0,RugTop,sits ? 1 : 0));
            ImportedTamagochi.Attend(art,this,(c.Phase=="Demo" ? teacher.GlobalPosition : teacherSpot)+Vector3.Up*.25f,2,.4f);
            if(c.Phase=="Demo")ImportedTamagochi.Express(art,c.Pose,TamagochiCreativeSkills.Individual(s.TamagochiId,"dance-class/"+c.Round)<.5f ? TamagochiExpression.Curious : TamagochiExpression.Focused,.3f,.6f);
            else if(c.Phase=="React" && tamagochi!=null && c.Tries.TryGetValue(s.TamagochiId,out var done))
                ImportedTamagochi.Express(art,c.Pose,TamagochiDancing.Content(tamagochi,done.Level) ? TamagochiExpression.Happy : TamagochiExpression.Neutral,.3f,.6f);
        }
        if(c.Phase=="Demo")
        {
            float t=Mathf.Min(c.Time,c.Demo!.Seconds);
            ClassDance(teacherArt,teacher,c.Pose,c.Demo,t,Mathf.SmoothStep(0,1,Mathf.Clamp(c.Time/.4f,0,1))*(1-Mathf.SmoothStep(0,1,Mathf.Clamp((c.Time-c.Demo.Seconds)/.5f,0,1))),teacherSpot,teacherHeading);
            ImportedTamagochi.ReleaseAttention(teacherArt,this);
            ImportedTamagochi.Express(teacherArt,c.Pose,TamagochiExpression.Happy,.3f,.7f);
        }
        else
        {
            teacher.Position=AcademyArt.TeacherSpot;teacher.Rotation=new(0,teacherHeading,0);
            ImportedTamagochi.DancePose(teacherArt,c.Pose,new(still.At(0),teacherSpot,teacherHeading,false,0,RugTop));
            var round=learners[(int)(c.Time/2.5f)%learners.Length];
            ImportedTamagochi.Attend(teacherArt,this,PupilDancePlace(round)+Vector3.Up*.3f,2,.4f);
            if(c.Phase is "Try" or "React")ImportedTamagochi.Express(teacherArt,c.Pose,TamagochiExpression.Happy,.3f,.6f);
        }
        return true;
    }
    // One dancer of the class: the same pose and steps as in the garden, on the rug.
    private static void ClassDance(Node3D art,Node3D body,object owner,DancePerformance dance,float t,float weight,Vector3 spot,float heading)
    {
        var sample=dance.At(t);
        if(!dance.Sitting)
        {
            var (at,yaw)=ImportedTamagochi.DancePlace(art,sample,spot,heading);
            body.Position=at;body.Rotation=new(0,yaw,0);
        }
        ImportedTamagochi.DancePose(art,owner,new(sample,spot,heading,dance.Sitting,weight,RugTop,dance.Sitting ? 1 : 0));
    }

    // The lesson is over for now (no dancing pupil, the player left): poses are freed, everyone is back
    // on its cushion.
    private void StopDancingClass()
    {
        if(dancingClass is not {} c)return;
        dancingClass=null;
        if(world.GetNodeOrNull<Node3D>("AcademyClass/Teacher") is {} teacher)
        {
            teacher.Position=AcademyArt.TeacherSpot;teacher.Rotation=new(0,Mathf.Pi,0);
            if(teacher.GetNodeOrNull<Node3D>("TeacherArt") is {} teacherArt)ImportedTamagochi.EndDancePose(teacherArt,c.Pose);
        }
        if(world.GetNodeOrNull<Node3D>("AcademyClass/Pupils") is {} pupils)
            foreach(var s in pet.Academy.Students)
                if(!pupilArrivals.ContainsKey(s.TamagochiId) && pupils.GetNodeOrNull<Node3D>("Pupil_"+s.TamagochiId) is {} body)
                {
                    if(body.GetNodeOrNull<Node3D>("Art") is {} art)ImportedTamagochi.EndDancePose(art,c.Pose);
                    body.Position=SeatPoint(s);body.Rotation=Vector3.Zero;
                }
    }
}
