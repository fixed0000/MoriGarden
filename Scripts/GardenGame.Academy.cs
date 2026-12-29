using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// G.3A: the Tamagochi Academy in the running game. The lesson rules (catalog, schedule, enrolment, progress,
// the single grant) live in TamagochiAcademy and the saved AcademyState; this part only presents them:
// the class desk, the clock in active game time, the pupils at their seats, the observation view and
// a resident carried in the player's arms between the garden, Garden Plaza and the school.
public partial class GardenGame
{
    // The academy is the pupils' only simulation context while they are at school: the garden never
    // steps them (no garden body), the academy steps them once per active frame.
    internal readonly TamagochiSimulationContext AcademyPhysiology=new("academy",new TamagochiRestContext("academy",30,null,0,false,"In class"));
    private Panel academyPanel=null!;
    private RichTextLabel academyInfo=null!;
    private OptionButton academyPupils=null!;
    private Label academyMessage=null!;
    private Button academyLeave=null!, academyTake=null!, academyCheck=null!, academyCancel=null!;
    private readonly List<string> academyPupilIds=new();
    private bool academyObserving;
    private Camera3D? academyCamera;
    private string academySceneKey="";
    private float academyBoardClock;
    private GardenZone moriHome=GardenZone.Garden;
    private string? carriedResidentId;

    private bool AcademyUiBlocking=>academyPanel.Visible || academyObserving || HealthUiBlocking;
    private bool MoriAtSchool=>TamagochiAcademy.AtSchool(pet,"main");
    private bool NearClassDesk=>zone==GardenZone.Academy && FlatDistance(player.Position,AcademyArt.ClassDesk)<1.9f;
    private bool NearObservation=>zone==GardenZone.Academy && FlatDistance(player.Position,AcademyArt.ObservationSpot)<1.3f;

    private void BuildAcademyDesk(Control ui)
    {
        academyPanel=Panel(ui,new(300,100,680,520),new Color(.97f,.94f,.86f,.96f));academyPanel.Hide();
        academyPanel.MouseFilter=Control.MouseFilterEnum.Stop;
        Text(academyPanel,"TAMAGOCHI ACADEMY · CLASS DESK",23,new(22,14,520,34),GardenArt.Ink);
        academyInfo=new RichTextLabel{Position=new(24,56),Size=new(632,180),ScrollActive=true,BbcodeEnabled=false};
        academyInfo.AddThemeColorOverride("default_color",GardenArt.Ink);academyInfo.AddThemeFontSizeOverride("normal_font_size",16);
        academyPanel.AddChild(academyInfo);
        Text(academyPanel,"Pupils",16,new(24,240,120,26),GardenArt.Ink);
        academyPupils=new OptionButton{Position=new(24,264),Size=new(632,34)};academyPanel.AddChild(academyPupils);
        academyMessage=Text(academyPanel,"",16,new(24,304,632,70),new Color("8a4b2a"));academyMessage.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        Button Add(string text,int x,int y,int width,Action pressed)
        {var b=new Button{Text=text,Position=new(x,y),Size=new(width,40)};academyPanel.AddChild(b);b.Pressed+=pressed;return b;}
        // G.4: everything that needs no Tamagochi in the arms (talk, schedule, seats, pupils, observe).
        Add("Talk",24,380,118,TalkToDesk);
        Add("Schedule",148,380,118,()=>{academyMessage.Text=ScheduleText();});
        Add("Seats",272,380,118,()=>{academyMessage.Text=SeatsText();});
        Add("Pupils",396,380,118,()=>{academyMessage.Text=PupilsText();});
        Add("Observe Class",520,380,136,StartObservation);
        // With a Tamagochi in the arms: ask about the current lesson, hand the Tamagochi over, confirm.
        academyCheck=Add("Check Lesson",24,430,140,CheckLessonForHeld);
        academyLeave=Add("Hand Tamagochi Over",170,430,160,LeaveTamagochiAtSchool);
        academyCancel=Add("Cancel",336,430,96,CancelEnrolment);
        academyTake=Add("Take Tamagochi",438,430,110,TakeTamagochiFromSchool);
        Add("Exit",554,430,102,CloseAcademyDesk);
    }

    private string CurrentLessonText()
    {
        var lesson=TamagochiAcademy.Scheduled(pet);
        var next=TimeSpan.FromSeconds(Math.Ceiling(TamagochiAcademy.NextChangeIn(pet)));
        int seats=AcademyConfig.Default.Seats-pet.Academy.Students.Count;
        return $"Now teaching: {lesson.Title} ({lesson.Category}, up to level {lesson.MaxLevel}). "+
            $"The schedule changes in {next:mm\\:ss}. Free seats: {Math.Max(0,seats)} of {AcademyConfig.Default.Seats}. Lessons are free.";
    }

    private void OpenAcademyDesk()
    {
        pendingEnrolment=null;
        RefreshAcademyDesk();
        academyMessage.Text=heldTamagochi?.State is {} held
            ? $"{DeskStaffName}: Hello! Would {held.Name} like to join the {TamagochiAcademy.Scheduled(pet).Title} lesson? Check Lesson tells you, Hand Tamagochi Over enrols."
            : $"{DeskStaffName}: Hello! I keep the class register. Ask me about the schedule, the seats or our pupils.";
        academyPanel.Show();
        Face(AcademyArt.ClassDesk);
    }

    private void CloseAcademyDesk(){academyPanel.Hide();UpdateUi();}

    private void RefreshAcademyDesk()
    {
        var config=AcademyConfig.Default;
        var lesson=TamagochiAcademy.Scheduled(pet);
        var lines=new List<string>
        {
            $"Current lesson: {lesson.Title} · {config.LessonSeconds/60:0} min · next change in {TimeSpan.FromSeconds(Math.Ceiling(TamagochiAcademy.NextChangeIn(pet))):mm\\:ss}",
            $"Seats: {pet.Academy.Students.Count} of {config.Seats} taken",
            ""
        };
        foreach(var s in pet.Academy.Students.OrderBy(s=>s.Seat))
        {
            var tamagochi=TamagochiAcademy.Resolve(pet,s.TamagochiId);
            var title=TamagochiLessonCatalog.Find(s.LessonId)?.Title ?? s.LessonId;
            lines.Add($"Seat {s.Seat+1}: {tamagochi?.Name ?? s.TamagochiId} · {title} level {s.Level} · "+(s.Status==AcademyStudentStatus.Learning
                ? $"learning {100*s.ProgressSeconds/config.LessonSeconds:0}% ({TimeSpan.FromSeconds(Math.Ceiling(TamagochiAcademy.Remaining(s,config))):mm\\:ss} left)"
                : "finished, ready to go home"));
        }
        if(pet.Academy.Students.Count==0)lines.Add("No pupils at the moment.");
        academyInfo.Text=string.Join("\n",lines);
        string selected=academyPupils.Selected>=0 && academyPupils.Selected<academyPupilIds.Count ? academyPupilIds[academyPupils.Selected] : "";
        academyPupilIds.Clear();academyPupils.Clear();
        foreach(var s in pet.Academy.Students.OrderBy(s=>s.Status==AcademyStudentStatus.Completed ? 0 : 1).ThenBy(s=>s.Seat))
        {
            academyPupilIds.Add(s.TamagochiId);
            academyPupils.AddItem($"{TamagochiAcademy.Resolve(pet,s.TamagochiId)?.Name ?? s.TamagochiId} · "+(s.Status==AcademyStudentStatus.Completed ? "ready" : "learning"));
        }
        int index=academyPupilIds.IndexOf(selected);
        if(academyPupilIds.Count>0)academyPupils.Select(Math.Max(0,index));
        academyLeave.Disabled=heldTamagochi?.State==null || deskHandoff!=null;
        academyLeave.Text=pendingEnrolment!=null ? "Confirm Enrolment" : "Hand Tamagochi Over";
        academyCheck.Disabled=heldTamagochi?.State==null;
        academyCancel.Visible=pendingEnrolment!=null;
        academyTake.Disabled=academyPupilIds.Count==0 || HandsHoldTamagochi || heldFruit!=null || heldToy!=null || heldShell!=null || heldAnimal!=null;
    }

    private string? HeldTamagochiId=>heldTamagochi==null ? null : heldTamagochi==MainLayer ? "main" : heldEgg?.Data.Id;

    // G.4: the first press asks (what lesson, which level, a confirmation); the second hands the Tamagochi
    // over to the desk through the shared TamagochiHandoff; the booking is made once the Tamagochi is on the desk.
    private void LeaveTamagochiAtSchool()
    {
        if(heldTamagochi is not {State:{} state} tamagochi || HeldTamagochiId is not {} id){academyMessage.Text="Carry a Tamagochi to the desk first.";return;}
        if(TamagochiAcademy.EnrollProblem(pet,id) is {} problem){academyMessage.Text=problem;pendingEnrolment=null;RefreshAcademyDesk();return;}
        var lesson=TamagochiAcademy.Scheduled(pet);
        if(pendingEnrolment is not {} pending || pending.Id!=id || pending.Lesson!=lesson.Id)
        {
            pendingEnrolment=(id,lesson.Id);
            academyMessage.Text=$"{DeskStaffName}: {state.Name} will learn {lesson.Title} (level {TamagochiAcademy.Level(state,lesson.Id)+1}) for {AcademyConfig.Default.LessonSeconds/60:0} minutes. "+
                "Pupils stay until the lesson ends. Confirm Enrolment to hand them over.";
            RefreshAcademyDesk();return;
        }
        pendingEnrolment=null;
        if(TamagochiHandoff.Problem(tamagochi,id) is {} handProblem){academyMessage.Text=handProblem;RefreshAcademyDesk();return;}
        heldTamagochi=null;
        deskHandoff=TamagochiHandoff.Begin(tamagochi,id,"class-desk",DeskStaffName,AcademyArt.DeskDrop,Mathf.Pi);
        deskLesson=lesson.Id;
        academyMessage.Text=$"{DeskStaffName}: Thank you! {state.Name} is coming to class.";
        RefreshAcademyDesk();
    }

    // The handed Tamagochi arrived on the desk: the booking, the school context, its walk to the seat.
    private void FinishDeskHandoff()
    {
        if(deskHandoff is not {Phase:HandoffPhase.WithStaff} handoff)return;
        var tamagochi=handoff.Layer;var state=handoff.State;string id=handoff.TamagochiId;
        if(TamagochiAcademy.EnrollProblem(pet,id) is {} problem || TamagochiAcademy.Scheduled(pet).Id!=deskLesson)
        {
            ReturnFromDesk(TamagochiAcademy.EnrollProblem(pet,id) ?? "The lesson changed just now. Please check the new lesson.");
            return;
        }
        deskHandoff=null;
        handoff.End("enrolled");
        string home=id=="main" ? travel.AreaId(moriHome) : travel.AreaId(GardenZone.Garden);
        var enrollment=TamagochiAcademy.Enroll(pet,id,home);
        // Every garden action it held ends through its layer and adapter (reservations and items are
        // released there); the desk let go of the carry above.
        AdapterFor(tamagochi.Body).CancelAction("Enrolled at the Tamagochi Academy");
        CancelSharedFor(tamagochi.Body,"Enrolled at the Tamagochi Academy");
        state.RestCycle.Interrupt(TamagochiWakeCause.Replaced);
        if(id=="main")
        {
            moriAutonomy.Interests.Cancel(friend,friendArt);moriAutonomy.Leisure.Cancel(friendArt);moriAutonomy.Rest.Cancel();
            petZone=GardenZone.Academy;friend.Visible=false;
        }
        else if(tamagochi.Owner is GardenEgg node)
        {
            node.EndGardenActions();
            world.RemoveChild(node);node.QueueFree();
        }
        state.Physiology.Enter(AcademyPhysiology,()=>TamagochiAcademy.AtSchool(pet,id));
        academySceneKey="";
        pupilArrivals[id]=0;
        Save();
        var lesson=TamagochiLessonCatalog.Find(enrollment.LessonId)!;
        academyMessage.Text=$"{state.Name} goes to seat {enrollment.Seat+1} for {lesson.Title} (level {enrollment.Level}). Come back in {AcademyConfig.Default.LessonSeconds/60:0} minutes.";
        Notify($"{state.Name} joined the {lesson.Title} lesson.");
        RefreshAcademyDesk();
    }

    // Back to the player's arms from the desk (a refusal, leaving the school, a cancelled handover).
    private void ReturnFromDesk(string message)
    {
        if(deskHandoff is not {} handoff)return;
        deskHandoff=null;
        var layer=handoff.Layer;
        handoff.End("returned to the player");
        if(GodotObject.IsInstanceValid(layer.Body) && !HandsBusyForPatient){heldTamagochi=layer;layer.PickUp();BeginPickup(layer.Body.Position);}
        academyMessage.Text=message;
        RefreshAcademyDesk();
    }
    private void CancelEnrolment(){pendingEnrolment=null;academyMessage.Text=$"{DeskStaffName}: All right, maybe another time.";RefreshAcademyDesk();}
    private void CheckLessonForHeld()
    {
        if(heldTamagochi?.State is not {} state || HeldTamagochiId is not {} id){academyMessage.Text="Carry a Tamagochi to the desk to check the lesson for it.";return;}
        var lesson=TamagochiAcademy.Scheduled(pet);
        academyMessage.Text=TamagochiAcademy.EnrollProblem(pet,id) is {} problem ? $"{DeskStaffName}: {problem}" :
            $"{DeskStaffName}: Yes! {state.Name} can join {lesson.Title} now and will learn level {TamagochiAcademy.Level(state,lesson.Id)+1} of {lesson.MaxLevel}.";
    }

    private void TakeTamagochiFromSchool()
    {
        if(academyPupils.Selected<0 || academyPupils.Selected>=academyPupilIds.Count){academyMessage.Text="No pupil selected.";return;}
        if(HandsHoldTamagochi || heldFruit!=null || heldToy!=null || heldShell!=null || heldAnimal!=null){academyMessage.Text="Your hands are full.";return;}
        string id=academyPupilIds[academyPupils.Selected];
        var tamagochi=TamagochiAcademy.Resolve(pet,id);
        if(TamagochiAcademy.CollectProblem(pet,id) is {} problem){academyMessage.Text=problem;return;}
        var finished=TamagochiAcademy.Collect(pet,id);
        tamagochi!.Physiology.Leave(AcademyPhysiology);
        var layer=CarryOutOfSchool(id);
        if(layer!=null){heldTamagochi=layer;layer.PickUp();BeginPickup(layer.Body.Position);}
        academySceneKey="";
        Save();
        var lesson=TamagochiLessonCatalog.Find(finished.LessonId);
        Notify($"{tamagochi.Name} learned {lesson?.Title ?? "a lesson"}! Carry them home to the garden.",6);
        CloseAcademyDesk();
    }

    // The collected pupil gets a body again in the player's arms: the main Tamagochi's own body, or a
    // resident's node built from its saved record (the same PetState, never a copy).
    private TamagochiInteractionLayer? CarryOutOfSchool(string id)
    {
        if(id=="main")
        {
            petZone=zone;friend.Visible=true;friend.Position=player.Position+Vector3.Right*.4f;friend.ResetPhysicsInterpolation();
            return MainLayer;
        }
        return CarriedResidentNode(id)?.Layer;
    }

    private GardenEgg? CarriedResidentNode(string id)
    {
        if(GardenResidents.FirstOrDefault(e=>e.Data.Id==id) is {} existing)return existing;
        if(pet.GardenEggs.FirstOrDefault(e=>e.Id==id) is not {} record)return null;
        var node=new GardenEgg{Data=record,Position=player.Position+Vector3.Up*.6f,BedSpaces=bedSpaces,IslandSpaces=islandSpaces,Courtship=courtship};
        world.AddChild(node);
        return node;
    }

    // A resident carried through a portal keeps riding in the arms (garden, Garden Plaza, the academy).
    private void RememberCarriedResident(GardenZone next)=>
        carriedResidentId=heldEgg is {Tamagochi.CanAct:true} egg && next is GardenZone.Garden or GardenZone.Lobby or GardenZone.Academy or GardenZone.MarbleIsle ? egg.Data.Id : null;

    private void RestoreCarriedResident()
    {
        if(carriedResidentId is not {} id)return;
        carriedResidentId=null;
        if(TamagochiAcademy.AtSchool(pet,id) || CarriedResidentNode(id) is not {} node)return;
        if(LivingGarden)node.Data.Home=zone==GardenZone.MarbleIsle ? WorldCatalog.Isle : null;
        heldEgg=node;node.Layer.PickUp();
        node.Position=HandPosition()-Vector3.Up*TamagochiBody.CarryOffset(node,true);node.ResetPhysicsInterpolation();
        pickupTime=PickupDuration;pickingItem=false;
    }

    // A resident may only be set down in the garden; anywhere else it waits in the arms.
    private bool RefuseSetDownHere()
    {
        if(heldTamagochi==null || zone is GardenZone.Garden or GardenZone.CoastalCove or GardenZone.MarbleIsle)return false;
        if(heldEgg==null && zone!=GardenZone.Academy)return false; // the main Tamagochi keeps its old freedom in the plaza
        Notify(zone==GardenZone.Academy ? $"Leave {NameOf(heldTamagochi)} at the class desk, or carry them home." : $"Carry {NameOf(heldTamagochi)} back to the garden before setting them down.");
        return true;
    }

    private bool RefuseResidentRoute(string to)
    {
        if(to==WorldCatalog.Isle && heldTamagochi is {State:{CanAct:true} heart} && !MarbleIsle.Welcomes(heart))
        {Notify($"{heart.Name} stops before the gate. The island waits for a kinder heart.");return true;}
        if(heldEgg==null || WorldTravel.Zone(to) is GardenZone.Garden or GardenZone.Lobby or GardenZone.Academy or GardenZone.MarbleIsle)return false;
        Notify($"{heldEgg.Tamagochi?.Name ?? "This Tamagochi"} can only be carried between the garden, the plaza and the Tamagochi Academy.");
        return true;
    }

    // The frame's guard, the same as the update loop's: no academy time while paused, while a team is
    // being chosen or while an area is loading (the transition).
    private bool AdvanceAcademyFrame(float dt)
    {
        if(paused || teamUi.Choosing || transition>=0)return false;
        AdvanceAcademy(dt);return true;
    }

    // One active-time step of the school: the shared clock, every pupil's lesson and physiology.
    private void AdvanceAcademy(float dt)
    {
        if(zone is GardenZone.Garden or GardenZone.CoastalCove or GardenZone.MarbleIsle && friend.Visible && !MainLayer.Held)moriHome=zone;
        var grants=TamagochiAcademy.Advance(pet,dt);
        if(pet.Academy.Students.Count>0)
        {
            AcademyPhysiology.BeginStep();
            foreach(var student in pet.Academy.Students)
                if(TamagochiAcademy.Resolve(pet,student.TamagochiId) is {} tamagochi)
                {
                    string id=student.TamagochiId;
                    tamagochi.Physiology.Enter(AcademyPhysiology,()=>TamagochiAcademy.AtSchool(pet,id));
                    tamagochi.Physiology.Step(AcademyPhysiology,dt);
                }
        }
        foreach(var grant in grants)
        {
            var lesson=TamagochiLessonCatalog.Find(grant.Enrollment.LessonId);
            Notify($"{grant.Tamagochi.Name} finished the {lesson?.Title ?? "lesson"} lesson! Collect them at the Tamagochi Academy.",7);
            academySceneKey="";
        }
        if(grants.Count>0)Save();
        AnnounceHealthEvents();
        if(zone==GardenZone.Academy){FinishDeskHandoff();UpdateAcademyScene(dt);StepDoctorVisit(dt);StepChartPreview();}
        if(zone==GardenZone.Garden)SyncLearnedFlutes(dt);
        if(academyPanel.Visible)RefreshAcademyDeskTimed(dt);
    }

    private float academyDeskRefresh;
    private void RefreshAcademyDeskTimed(float dt)
    {
        academyDeskRefresh-=dt;
        if(academyDeskRefresh>0)return;
        academyDeskRefresh=.5f;
        int selected=academyPupils.Selected;
        RefreshAcademyDesk();
        if(selected>=0 && selected<academyPupils.ItemCount)academyPupils.Select(selected);
    }

    // The class as the player sees it: the teacher, the pupils at their seats (their own art from their
    // own PetState), the boards. Rebuilt only when the roster changes.
    private void UpdateAcademyScene(float dt)
    {
        string key=string.Join("|",pet.Academy.Students.Select(s=>$"{s.TamagochiId}:{s.Seat}:{s.Status}:{TamagochiAcademy.Resolve(pet,s.TamagochiId)?.Form}"));
        var root=world.GetNodeOrNull<Node3D>("AcademyClass");
        if(root==null)
        {
            root=new Node3D{Name="AcademyClass"};world.AddChild(root);
            var teacher=new Node3D{Name="Teacher",Position=AcademyArt.TeacherSpot,Rotation=new(0,Mathf.Pi,0)};root.AddChild(teacher);
            var art=ImportedTamagochi.Build(teacher,"bloom");art.Name="TeacherArt";
            var flute=GardenArt.Cylinder(teacher,new(0,.25f,.2f),.02f,.28f,new("d5bd81"));flute.RotationDegrees=new(0,0,90);flute.Name="TeacherFlute";
            ClassLabel(teacher,"Teacher Lumi",new(0,.7f,0),GardenArt.Cream);
            BuildDoctor(root);
            BuildDeskStaff(root);
            academySceneKey="";
        }
        if(key!=academySceneKey)
        {
            academySceneKey=key;
            if(root.GetNodeOrNull("Pupils") is {} old){root.RemoveChild(old);old.QueueFree();}
            var pupils=new Node3D{Name="Pupils"};root.AddChild(pupils);
            foreach(var s in pet.Academy.Students)
            {
                if(TamagochiAcademy.Resolve(pet,s.TamagochiId) is not {} tamagochi)continue;
                var seat=new Node3D{Name="Pupil_"+s.TamagochiId,Position=SeatPoint(s)};
                pupils.AddChild(seat);
                string color=s.TamagochiId=="main" ? "Default" : pet.GardenEggs.FirstOrDefault(e=>e.Id==s.TamagochiId)?.Color ?? "Default";
                var art=s.TamagochiId=="main" ? GardenArt.Creature(seat,false,tamagochi.Form) : GardenEgg.BuildTamagochiArt(seat,tamagochi,color);
                if(s.TamagochiId=="main")ImportedTamagochi.ApplyDevelopment(art,tamagochi);
                art.Name="Art";
                ClassLabel(seat,tamagochi.Name,new(0,.66f,0),GardenArt.Cream);
                if(s.Status==AcademyStudentStatus.Completed)ClassLabel(seat,"Lesson finished!",new(0,.82f,0),new Color("ffe7b0"));
            }
        }
        // Simple class presentation: pupils listen to the teacher, now and then think or brighten
        // with an idea; finished pupils wait cheerfully. Gaze uses the shared attention system.
        var teacherArt=root.GetNodeOrNull<Node3D>("Teacher/TeacherArt");
        var pupilsRoot=root.GetNodeOrNull<Node3D>("Pupils");
        StepDeskStaff(root,dt);
        if(pupilsRoot!=null)StepArrivals(pupilsRoot,dt);
        bool singingClass=pupilsRoot!=null && teacherArt!=null && StepSingingClass(root,teacherArt,pupilsRoot,dt);
        bool drawingClass=pupilsRoot!=null && teacherArt!=null && !singingClass && StepDrawingClass(root,teacherArt,pupilsRoot,dt);
        bool dancingClass=pupilsRoot!=null && teacherArt!=null && !singingClass && !drawingClass && StepDancingClass(root,teacherArt,pupilsRoot,dt);
        if(root.GetNodeOrNull<Node3D>("Teacher/TeacherFlute") is {} teacherFlute)
            teacherFlute.Visible=!singingClass && !drawingClass && !dancingClass;
        if(pupilsRoot!=null)
            foreach(var s in pet.Academy.Students)
            {
                if(pupilsRoot.GetNodeOrNull<Node3D>($"Pupil_{s.TamagochiId}/Art") is not {} art)continue;
                if(pupilArrivals.ContainsKey(s.TamagochiId) || singingClass && s.LessonId==TamagochiLessonCatalog.Singing && s.Status==AcademyStudentStatus.Learning ||
                   drawingClass && s.LessonId==TamagochiLessonCatalog.Drawing && s.Status==AcademyStudentStatus.Learning ||
                   dancingClass && s.LessonId==TamagochiLessonCatalog.Dancing && s.Status==AcademyStudentStatus.Learning)continue;
                float phase=(time+s.Seat*2.3f)%9f;
                if(s.Status==AcademyStudentStatus.Learning)
                {
                    ImportedTamagochi.Attend(art,this,phase<6 ? AcademyArt.TeacherSpot+Vector3.Up*.45f : AcademyArt.Seats[(s.Seat+1)%AcademyArt.Seats.Length]+Vector3.Up*.4f,2,.4f);
                    if(phase is >6.5f and <7.6f)ImportedTamagochi.IdeaPose(art,Mathf.Sin((phase-6.5f)/1.1f*Mathf.Pi));
                    else if(phase is >3.2f and <4.4f)ImportedTamagochi.ThinkPose(art,4.4f-phase);
                }
                else
                {
                    ImportedTamagochi.Attend(art,this,player.Position+Vector3.Up*1.2f,2,.4f);
                    ImportedTamagochi.IdeaPose(art,.6f+.4f*Mathf.Sin(time*2.4f+s.Seat));
                }
            }
        if(teacherArt!=null && pet.Academy.Students.Count>0 && !singingClass && !dancingClass)
            ImportedTamagochi.Attend(teacherArt,this,AcademyArt.Seats[(int)(time/3)%AcademyArt.Seats.Length]+Vector3.Up*.4f,2,.4f);
        academyBoardClock-=dt;
        if(academyBoardClock>0)return;
        academyBoardClock=.25f;
        var lesson=TamagochiAcademy.Scheduled(pet);
        var next=TimeSpan.FromSeconds(Math.Ceiling(TamagochiAcademy.NextChangeIn(pet)));
        int learning=pet.Academy.Students.Count(s=>s.Status==AcademyStudentStatus.Learning);
        if(world.FindChild("LessonBoard",true,false) is Label3D board)board.Text=$"Today: {lesson.Title}";
        if(world.FindChild("LessonClock",true,false) is Label3D clock)
            clock.Text=learning>0 ? $"Class in session · {learning} learning" : "Waiting for pupils";
        if(world.FindChild("HallSchedule",true,false) is Label3D schedule)
            schedule.Text=$"Now: {lesson.Title}\nNext change {next:mm\\:ss}\nSeats {pet.Academy.Students.Count}/{AcademyConfig.Default.Seats}";
    }

    // A small name tag for the classroom (the garden's proximity signs are sized for open spaces).
    private static void ClassLabel(Node3D parent,string text,Vector3 at,Color color)=>parent.AddChild(new Label3D{Text=text,Position=at,FontSize=30,
        PixelSize=.0034f,OutlineSize=7,Modulate=color,OutlineModulate=new Color("3b2c1f"),Billboard=BaseMaterial3D.BillboardModeEnum.Enabled,NoDepthTest=false});

    private void StartObservation()
    {
        academyPanel.Hide();
        academyObserving=true;
        academyCamera=new Camera3D{Name="ObserveCamera",Fov=58};
        world.AddChild(academyCamera);
        academyCamera.LookAtFromPosition(AcademyArt.ObserveEye,AcademyArt.ObserveTarget,Vector3.Up);
        academyCamera.MakeCurrent();
        Notify("Observing the class. E or Escape: stop observing.",6);
    }

    private void StopObservation()
    {
        if(!academyObserving)return;
        academyObserving=false;
        if(academyCamera!=null && IsInstanceValid(academyCamera)){academyCamera.QueueFree();}
        academyCamera=null;
        camera.MakeCurrent();
        UpdateUi();
    }

    // Keys while the class desk or the observation view is open.
    private bool AcademyKey(Key code)
    {
        if(doctorVisit==null && examQueued){if(code==Key.Escape)CancelDoctorVisit("The examination was stopped.");return true;}
        if(academyObserving){if(code is Key.Escape or Key.E)StopObservation();return true;}
        if(doctorVisit!=null){if(code==Key.Escape)CancelDoctorVisit("The examination was stopped.");return true;}
        if(chartPanel.Visible){if(code==Key.Escape)CloseMedicalChart();return true;}
        if(doctorPanel.Visible){if(code==Key.Escape)CloseDoctorPanel();return true;}
        if(academyPanel.Visible){if(code==Key.Escape)CloseAcademyDesk();return true;}
        return false;
    }

    private string AcademyHint()
    {
        if(zone!=GardenZone.Academy)return "";
        if(NearClassDesk)return heldTamagochi?.State is {} held ? $"E: Class desk ({DeskStaffName}: enrol {held.Name})" : $"E: Talk to {DeskStaffName} at the class desk";
        if(NearObservation && !HandsHoldTamagochi)return "E: Observe class";
        if(NearDoctor)return doctorPatient is {State:{} onTable} ? $"E: {DoctorName} ({onTable.Name} is on the exam table)" : heldTamagochi?.State is {} patient ? $"E: {DoctorName} (hand {patient.Name} over for an exam)" : $"E: Talk to {DoctorName}";
        return "";
    }

    private bool AcademyInteract()
    {
        if(zone!=GardenZone.Academy || pickingItem || releasePose>0)return false;
        if(NearClassDesk){OpenAcademyDesk();return true;}
        if(NearObservation && !HandsHoldTamagochi){StartObservation();return true;}
        if(NearDoctor){OpenDoctorPanel();return true;}
        return false;
    }

    // Leaving the academy closes its views (the clock keeps running everywhere).
    private void LeaveAcademyViews()
    {
        // G.4: a Tamagochi still with the doctor or on the desk comes back to the player's arms first.
        if(doctorPatient!=null)TakeBackFromDoctor();
        if(deskHandoff!=null)ReturnFromDesk("");
        StopSingingClass();
        StopDrawingClass();
        StopDancingClass();
        pupilArrivals.Clear();
        StopObservation();
        if(academyPanel.Visible)academyPanel.Hide();
        if(doctorVisit!=null)CancelDoctorVisit("The examination was stopped.");
        if(chartPanel.Visible)CloseMedicalChart();
        doctorPanel.Hide();
        academySceneKey="";
    }

    // On load: a pupil has no body outside the school.
    private void RestoreAcademyPresence()
    {
        if(MoriAtSchool){petZone=GardenZone.Academy;friend.Visible=false;}
    }

    // A Tamagochi that learned the flute carries its own flute in the garden (built for that Tamagochi only).
    private float learnedFluteSync;
    private void SyncLearnedFlutes(float dt)
    {
        learnedFluteSync-=dt;
        if(learnedFluteSync>0)return;
        learnedFluteSync=1;
        var owners=new System.Collections.Generic.HashSet<string>();
        if(friend.Visible && pet.CanAct && TamagochiAcademy.Level(pet,TamagochiLessonCatalog.Flute)>0)owners.Add("main");
        foreach(var egg in GardenResidents)
            if(egg.Tamagochi is {CanAct:true} tamagochi && TamagochiAcademy.Level(tamagochi,TamagochiLessonCatalog.Flute)>0)owners.Add(egg.Data.Id);
        foreach(var flute in GardenToys.OfType<LearnedFlute>())
            if(!owners.Remove(flute.OwnerId) && flute.PlayActor==null){world.RemoveChild(flute);flute.QueueFree();}
        foreach(var id in owners)
        {
            var flute=new LearnedFlute{OwnerId=id,Name="LearnedFlute_"+id,Owner=LearnedFluteOwner};
            world.AddChild(flute);flute.Visible=false;
        }
    }
    private (CharacterBody3D? Body,PetState? State) LearnedFluteOwner(string id)
    {
        if(id=="main")return (friend.Visible ? friend : null,pet);
        var node=GardenResidents.FirstOrDefault(e=>e.Data.Id==id);
        return (node,node?.Tamagochi);
    }
}
