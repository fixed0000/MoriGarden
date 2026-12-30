using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// `--academy-review`: the teacher in all four lessons, a class that empties when its pupils are fetched, and a hero who walks
// round the furniture instead of over it.
public partial class GardenGame
{
    private bool academyReviewStarted;
    private void RunAcademyReview(){if(academyReviewStarted)return;academyReviewStarted=true;ReviewAcademy();}
    private async void ReviewAcademy()
    {
        try
        {
            SetPhysicsProcess(false);string folder=ProjectSettings.GlobalizePath("res://artifacts/academypics/");Directory.CreateDirectory(folder);Directory.CreateDirectory(Path.GetDirectoryName(savePath)!);int checks=0;
            void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("ACADEMY: "+text);}
            async System.Threading.Tasks.Task Shot(string name,Vector3 from,Vector3 to,float fov=40)
            {
                camera.Fov=fov;for(int i=0;i<4;i++){camera.GlobalPosition=from;camera.LookAt(to);gardenHudRoot.Hide();fpsLabel?.Hide();await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
                if(DisplayServer.GetName()=="headless")return;await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SavePng(folder+name+".png");
            }
            SetupStadiumDemo();stadium?.Leave();petZone=GardenZone.Garden;pet.GardenSeconds=60;friend.Visible=false;SwitchZone(GardenZone.Academy);
            for(int i=0;i<3;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var spot=AcademyArt.TeacherSpot;Node3D Teacher()=>world.GetNode<Node3D>("AcademyClass/Teacher");Node3D? Pupils()=>world.GetNodeOrNull<Node3D>("AcademyClass/Pupils");
            void Run(float seconds){for(float t=0;t<seconds;t+=.05f){time+=.05f;AdvanceAcademyFrame(.05f);}}
            Run(1);
            foreach(string part in new[]{"TeacherCap","TeacherTie","TeacherKnot","TeacherFlute"})Check(Teacher().FindChild(part,true,false)!=null,"Lumi has "+part);
            float Paw(bool right){var flute=Teacher().GetNode<Node3D>("TeacherFlute");return ImportedTamagochi.PawTip(Teacher().GetNode<Node3D>("TeacherArt"),right) is {} tip ? Mathf.Abs(flute.ToLocal(tip).Y)+Mathf.Abs(flute.ToLocal(tip).Z) : 9;}
            GD.Print($"ACADEMY: paws at the flute {Paw(false):0.000} {Paw(true):0.000}");Check(Paw(false)<.05f && Paw(true)<.05f,"both paws are at the flute");
            player.Visible=false;await Shot("teacher-front",spot+new Vector3(.05f,.42f,-1.25f),spot+Vector3.Up*.30f);await Shot("teacher-side",spot+new Vector3(-1.0f,.50f,-.75f),spot+Vector3.Up*.30f);await Shot("teacher-back",spot+new Vector3(.7f,.75f,1.0f),spot+Vector3.Up*.32f);
            await Shot("class",AcademyArt.ObserveEye,AcademyArt.ObserveTarget,58);
            // Every lesson with two pupils; then they are fetched one by one and nobody is left behind.
            var ids=pet.GardenEggs.Where(e=>e.Hatched && e.Tamagochi is {CanAct:true}).Take(2).Select(e=>e.Id).ToArray();Check(ids.Length==2,"two pupils for the class");
            foreach(string lesson in new[]{TamagochiLessonCatalog.Singing,TamagochiLessonCatalog.Drawing,TamagochiLessonCatalog.Dancing,TamagochiLessonCatalog.Flute})
            {
                for(int i=0;i<ids.Length;i++)pet.Academy.Students.Add(new AcademyEnrollment { TamagochiId=ids[i],LessonId=lesson,Seat=i+1,Level=1,HomeArea="garden",Status=AcademyStudentStatus.Learning });
                Run(lesson==TamagochiLessonCatalog.Dancing ? 7 : 5.5f);Check(Pupils()?.GetChildCount()==2,$"{lesson}: two pupils in class");
                Check(Teacher().GetNode<Node3D>("TeacherFlute").Visible==(lesson==TamagochiLessonCatalog.Flute),$"{lesson}: the flute is {(lesson==TamagochiLessonCatalog.Flute ? "in the paws" : "put away")}");
                await Shot("lesson-"+lesson,spot+new Vector3(-1.5f,.95f,-4.6f),spot+new Vector3(-.2f,.25f,-1.2f),46);await Shot("lesson-"+lesson+"-teacher",spot+new Vector3(.35f,.50f,-1.35f),spot+Vector3.Up*.28f);
                pet.Academy.Students.RemoveAt(1);Run(.2f);Check(Pupils()?.GetChildCount()==1,$"{lesson}: one is fetched, one stays");
                pet.Academy.Students.Clear();Run(.2f);Check((Pupils()?.GetChildCount() ?? 0)==0,$"{lesson}: the last one is fetched and the class is empty");
            }
            // The hero pushes against everything from every side, walking and jumping, and stays on the floor.
            player.Visible=true;float highest=0;string where="";var things=new (string Name,Vector3 At)[]{("cushion",AcademyArt.Seats[1]),("little desk",AcademyArt.Seats[2]+Vector3.Back*.42f),("teacher",spot),("lectern",spot+new Vector3(.95f,0,.15f)),("class desk",AcademyArt.ClassDesk),("Nori's step",AcademyArt.DeskStaff),
                ("hall bench",new(-3.3f,0,-7.4f)),("observation bench",AcademyArt.ObservationSpot+new Vector3(0,0,-.55f)),("exam table",AcademyArt.ExamTable),("doctor",AcademyArt.DoctorSpot),("cot",new(-6.25f,0,-8.6f)),("plant",new(-3.4f,0,-1.8f)),("shelf",new(5.9f,0,8.6f))};
            foreach(var (name,at) in things)
            {
                float nearest=9;
                for(int k=0;k<8;k++)
                {
                    float a=k*Mathf.Tau/8;var from=at with { Y=0 }+new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*1.5f;player.Position=from+Vector3.Up*.02f;verticalSpeed=0;
                    using var shape=new CapsuleShape3D { Radius=.29f,Height=1.6f };using var free=new PhysicsShapeQueryParameters3D { Shape=shape,CollisionMask=Barrier.Walkers,Transform=new(Basis.Identity,from+Vector3.Up*.95f) };
                    if(Mathf.Abs(from.X)>6.6f || from.Z is >8.9f or <-9.9f || world.GetWorld3D().DirectSpaceState.IntersectShape(free,1).Count>0)continue;
                    for(int i=0;i<110;i++){var way=(at-player.Position) with { Y=0 };if(i==20)verticalSpeed=7;MovePlayer(1/60f,way.Length()>.05f ? way.Normalized() : Vector3.Zero);if(i==109)if(player.Position.Y>highest){highest=player.Position.Y;where=name;}nearest=Mathf.Min(nearest,FlatDistance(player.Position,at));}
                }
                GD.Print($"ACADEMY: {name}: no nearer than {nearest:0.00}");Check(nearest>.30f,$"nobody stands on the {name}");
            }
            Check(highest<.10f,$"the hero stays on the floor (highest {highest:0.00} at {where})");
            GD.Print($"ACADEMY_REVIEW_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("ACADEMY_REVIEW_FAILED: "+e);GetTree().Quit(1);}
    }
}
