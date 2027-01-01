using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// G.5: the drawing lesson as the player sees it. The lesson rules stay in TamagochiAcademy (booked level,
// 600 s, one grant); this is presentation only and never changes a skill or an album. Each round the
// teacher draws the round's subject on a sheet in front of the class (line by line), the pupils watch,
// then every pupil draws its own try on the sheet on its little desk at its own level (its current
// level, or the booked one once the lesson is half done), looking at its own paper, and finally looks at
// its result and reacts in its own way; the teacher looks round the class. Class sheets are never kept.
// Everything stops and every sheet is removed when the player leaves the school.
public partial class GardenGame
{
    private sealed class DrawingClass
    {
        internal string Phase="Pause";
        internal float Time;
        internal int Round;
        internal DrawingSheet? TeacherSheet;
        internal readonly Dictionary<string,DrawingSheet> Sheets=new();
        internal readonly Dictionary<string,int> Levels=new();
        internal int Demos,Attempts,Reactions;
        internal readonly object Pose=new();
    }
    private DrawingClass? drawingClass;
    internal string DrawingClassPhase=>drawingClass?.Phase ?? "None";
    internal float DrawingClassTime=>drawingClass?.Time ?? 0;
    internal (int Demos,int Attempts,int Reactions) DrawingClassCounts=>drawingClass==null ? (0,0,0) : (drawingClass.Demos,drawingClass.Attempts,drawingClass.Reactions);
    internal IReadOnlyDictionary<string,DrawingSheet> DrawingClassSheets=>drawingClass?.Sheets ?? new Dictionary<string,DrawingSheet>();
    internal DrawingSheet? DrawingClassTeacherSheet=>drawingClass?.TeacherSheet;
    internal IReadOnlyDictionary<string,int> DrawingClassLevels=>drawingClass?.Levels ?? new Dictionary<string,int>();

    private static readonly (string Theme,string Subject)[] ClassSubjects={("flower",""),("tree",""),("fruit",FruitKinds.Heart),("tamagochi",""),("garden",""),("imagination","rainbow")};
    internal const float ClassDemoSeconds=14, ClassTrySeconds=16;
    // The pupil's sheet lies along the near edge of its little desk, sized for its arm as in the garden;
    // the pupil shuffles up to the desk to draw (Scoot) and back to its cushion to watch the teacher.
    private const float DeskNearEdge=.27f,DeskTop=.194f,RugTop=.019f;
    // The desk is as high as a Tamagochi's shoulders: a pupil sits upright at it (no bowing onto the paper).
    internal const float DeskLean=-.09f;
    private static (float Width,Vector3 Centre,float Scoot) PupilPlace(AcademyEnrollment s,Node3D art)
    {
        var (width,forward,side)=TamagochiDrawing.Layout(art);
        float z=DeskNearEdge+.005f+width*.375f;
        return (width,AcademyArt.Seats[Math.Clamp(s.Seat,0,AcademyArt.Seats.Length-1)]+new Vector3(side,DeskTop,z),Math.Max(0,z-forward));
    }

    private DrawingSheet ClassSheet(Node3D root,TamagochiDrawingRecord record,float seconds,Vector3 centre,Vector3 facing,float width)
    {
        var sheet=new DrawingSheet(TamagochiDrawingComposer.Present(record,seconds),width){Name="DrawingSheet_Class"};
        root.AddChild(sheet);
        sheet.GlobalTransform=new Transform3D(Basis.LookingAt(-facing,Vector3.Up),centre);
        return sheet;
    }
    private void ClearClassSheets(DrawingClass c)
    {
        foreach(var sheet in c.Sheets.Values.Append(c.TeacherSheet))
            if(sheet!=null && GodotObject.IsInstanceValid(sheet)){sheet.GetParent()?.RemoveChild(sheet);sheet.QueueFree();}
        c.Sheets.Clear();c.TeacherSheet=null;c.Levels.Clear();
    }
    // A drawer at its sheet: the crayon follows the pen, the right paw holds it, the left paw rests on
    // the sheet, the eyes are on the crayon (the same pose as in the garden).
    private static void ClassDraw(Node3D art,object owner,DrawingSheet sheet,float t,int level,Vector3 facing,float lean=.42f)
    {
        var c=sheet.Composition;var pen=c.PenAt(t);
        sheet.Advance(t);
        var tip=sheet.World(pen.At)+Vector3.Up*(.002f+.088f*pen.Lift*sheet.SheetWidth);
        var grip=tip+Vector3.Up*sheet.CrayonLength*.82f-facing*sheet.CrayonLength*.5f;
        var rest=sheet.World(TamagochiDrawing.RestCorner)+Vector3.Up*.012f;
        bool drawing=t<c.Seconds;
        bool posed=ImportedTamagochi.DrawPose(art,owner,new(drawing ? grip : rest+facing*-.03f+Vector3.Up*.04f,rest,drawing ? tip : sheet.World(new(.5f,.5f)),lean,1,level,t,pen.Down));
        if(drawing)sheet.PlaceCrayon(tip,ImportedTamagochi.PawTip(art) ?? grip,pen.Stroke>=0 && pen.Stroke<c.Strokes.Count ? c.Strokes[pen.Stroke].Color : DrawingCanvas.Paper,posed);
        else sheet.HideCrayon();
    }

    // True while a drawing lesson is in session (the drawing pupils are then posed here).
    private bool StepDrawingClass(Node3D root,Node3D teacherArt,Node3D pupilsRoot,float dt)
    {
        var learners=pet.Academy.Students.Where(s=>s.LessonId==TamagochiLessonCatalog.Drawing && s.Status==AcademyStudentStatus.Learning && !pupilArrivals.ContainsKey(s.TamagochiId))
            .OrderBy(s=>s.Seat).ToArray();
        if(learners.Length==0){StopDrawingClass();return false;}
        var c=drawingClass??=new DrawingClass();
        c.Time+=dt;
        Node3D? Art(string id)=>pupilsRoot.GetNodeOrNull<Node3D>($"Pupil_{id}/Art");
        var subject=ClassSubjects[c.Round%ClassSubjects.Length];
        var teacherFacing=Vector3.Forward; // the teacher faces the class (-Z); pupils face +Z
        switch(c.Phase)
        {
            case "Pause":
                if(c.Time>=2f)
                {
                    ClearClassSheets(c);
                    var demo=new TamagochiDrawingRecord{Id="class-demo-"+c.Round,AuthorId="teacher-lumi",AuthorName="Lumi",Theme=subject.Theme,Subject=subject.Subject,Level=5,Seed=9000+c.Round,Version=TamagochiDrawingComposer.Version,Tint="e6ce61"};
                    if(subject.Theme==TamagochiDrawingThemes.Tamagochi){demo.SubjectLook=PetLook.Plain(demo.Tint);ImportedTamagochi.ReadLook(teacherArt,demo.SubjectLook);}
                    var (width,ahead,side)=TamagochiDrawing.Layout(teacherArt);
                    c.TeacherSheet=ClassSheet(root,demo,ClassDemoSeconds,AcademyArt.TeacherSpot+new Vector3(-side,RugTop+.004f,-ahead),teacherFacing,width);
                    c.Phase="Demo";c.Time=0;c.Demos++;
                }
                break;
            case "Demo":
                if(c.TeacherSheet!=null)ClassDraw(teacherArt,c.Pose,c.TeacherSheet,c.Time,5,teacherFacing);
                if(c.Time>=ClassDemoSeconds+1.2f)
                {
                    if(c.TeacherSheet!=null){c.TeacherSheet.Complete();c.TeacherSheet.HideCrayon();}
                    ImportedTamagochi.EndDrawPose(teacherArt,c.Pose);
                    foreach(var s in learners)
                    {
                        var tamagochi=TamagochiAcademy.Resolve(pet,s.TamagochiId);if(tamagochi==null || Art(s.TamagochiId) is not {} pupilArt)continue;
                        int level=TamagochiCreativeSkills.ClassAttemptLevel(TamagochiAcademy.Level(tamagochi,TamagochiLessonCatalog.Drawing),s.Level,s.ProgressSeconds/AcademyConfig.Default.LessonSeconds);
                        var attempt=new TamagochiDrawingRecord{Id=$"class-{s.TamagochiId}-{c.Round}",AuthorId=s.TamagochiId,AuthorName=tamagochi.Name,Theme=subject.Theme,Subject=subject.Subject,
                            Level=level,Version=TamagochiDrawingComposer.Version,Seed=unchecked(c.Round*7349+s.Seat*31+(int)(pet.Academy.ActiveSeconds/600)),Tint=DrawingTint(s.TamagochiId),SubjectLook=subject.Theme==TamagochiDrawingThemes.Tamagochi ? DrawingLook(s.TamagochiId) : null};
                        var place=PupilPlace(s,pupilArt);
                        c.Sheets[s.TamagochiId]=ClassSheet(root,attempt,ClassTrySeconds*(.8f+.05f*level),place.Centre,Vector3.Back,place.Width);
                        c.Levels[s.TamagochiId]=level;c.Attempts++;
                    }
                    c.Phase="Try";c.Time=0;
                }
                break;
            case "Try":
                if(c.Time>=ClassTrySeconds+.6f){c.Phase="React";c.Time=0;c.Reactions+=c.Sheets.Count;}
                break;
            case "React":
                if(c.Time>=3f){c.Phase="Pause";c.Time=0;c.Round++;}
                break;
        }
        // The pupils: watching the teacher, drawing their own try, looking at their result.
        foreach(var s in learners)
        {
            if(Art(s.TamagochiId) is not {} art)continue;
            var tamagochi=TamagochiAcademy.Resolve(pet,s.TamagochiId);
            if(art.GetParent() is Node3D cushion)
            {
                bool atDesk=c.Phase is "Try" or "React" || c.Phase=="Demo" && c.Time>=ClassDemoSeconds+.3f;
                var home=SeatPoint(s);var at=home+Vector3.Back*(atDesk ? PupilPlace(s,art).Scoot : 0);
                cushion.Position=cushion.Position.MoveToward(at,.25f*dt);
            }
            switch(c.Phase)
            {
                case "Try" when c.Sheets.TryGetValue(s.TamagochiId,out var sheet):
                    ClassDraw(art,c.Pose,sheet,c.Time,c.Levels.GetValueOrDefault(s.TamagochiId,1),Vector3.Back,DeskLean);
                    ImportedTamagochi.Express(art,c.Pose,c.Levels.GetValueOrDefault(s.TamagochiId,1)<=2 ? TamagochiExpression.Focused : TamagochiExpression.Happy,.3f,.6f);
                    break;
                case "React" when c.Sheets.TryGetValue(s.TamagochiId,out var done) && tamagochi!=null:
                {
                    done.Complete();done.HideCrayon();
                    var reaction=TamagochiDrawing.Reaction(tamagochi,new TamagochiDrawingRecord{Id=$"class-{s.TamagochiId}-{c.Round}",Level=c.Levels.GetValueOrDefault(s.TamagochiId,1)},s.TamagochiId);
                    ImportedTamagochi.DrawPose(art,c.Pose,new(done.World(new(.3f,.95f))+Vector3.Up*.05f,done.World(TamagochiDrawing.RestCorner)+Vector3.Up*.012f,done.World(new(.5f,.5f)),DeskLean,1,1,c.Time,false));
                    ImportedTamagochi.Express(art,c.Pose,reaction.Face,.3f,reaction.Intensity);
                    if(reaction.Proud)ImportedTamagochi.IdeaPose(art,Mathf.Sin(Mathf.Clamp(c.Time/1.2f,0,1)*Mathf.Pi)*.8f);
                    break;
                }
                default:
                {
                    ImportedTamagochi.EndDrawPose(art,c.Pose);
                    ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);
                    var look=c.Phase=="Demo" && c.TeacherSheet!=null ? c.TeacherSheet.World(c.TeacherSheet.Composition.PenAt(c.Time).At) : teacherArt.GlobalPosition+Vector3.Up*.4f;
                    ImportedTamagochi.Attend(art,this,look,2,.4f);
                    if(c.Phase=="Demo")ImportedTamagochi.Express(art,this,TamagochiCreativeSkills.Individual(s.TamagochiId,"class/"+c.Round)<.5f ? TamagochiExpression.Curious : TamagochiExpression.Focused,.3f,.6f);
                    break;
                }
            }
        }
        if(c.Phase!="Demo")
        {
            ImportedTamagochi.MovePose(teacherArt,0,false,false,false,false,false,false);
            var round=learners[(int)(c.Time/2.5f)%learners.Length];
            ImportedTamagochi.Attend(teacherArt,this,c.Phase is "Try" or "React" && c.Sheets.TryGetValue(round.TamagochiId,out var watched) ? watched.GlobalPosition : AcademyArt.Seats[1]+Vector3.Up*.4f,2,.4f);
            if(c.Phase=="React")ImportedTamagochi.Express(teacherArt,this,TamagochiExpression.Happy,.3f,.7f);
        }
        return true;
    }

    // The lesson is over for now (no drawing pupil, the player left): sheets go, poses are freed.
    private void StopDrawingClass()
    {
        if(drawingClass is not {} c)return;
        drawingClass=null;
        ClearClassSheets(c);
        if(world.GetNodeOrNull<Node3D>("AcademyClass/Teacher/TeacherArt") is {} teacher)ImportedTamagochi.EndDrawPose(teacher,c.Pose);
        if(world.GetNodeOrNull<Node3D>("AcademyClass/Pupils") is {} pupils)
        {
            foreach(var art in pupils.FindChildren("Art","Node3D",true,false).OfType<Node3D>())ImportedTamagochi.EndDrawPose(art,c.Pose);
            foreach(var s in pet.Academy.Students)
                if(!pupilArrivals.ContainsKey(s.TamagochiId) && pupils.GetNodeOrNull<Node3D>("Pupil_"+s.TamagochiId) is {} cushion)cushion.Position=SeatPoint(s);
        }
    }
}
