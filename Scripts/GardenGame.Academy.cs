using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// G.3A: the Chao Academy in the running game. The lesson rules (catalog, schedule, enrolment, progress,
// the single grant) live in ChaoAcademy and the saved AcademyState; this part only presents them:
// the class desk, the clock in active game time, the pupils at their seats, the observation view and
// a resident carried in the player's arms between the garden, Garden Plaza and the school.
public partial class GardenGame
{
    // The academy is the pupils' only simulation context while they are at school: the garden never
    // steps them (no garden body), the academy steps them once per active frame.
    internal readonly ChaoSimulationContext AcademyPhysiology=new("academy",new ChaoRestContext("academy",30,null,0,false,"In class"));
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
    private bool MoriAtSchool=>ChaoAcademy.AtSchool(pet,"main");
    private bool NearClassDesk=>zone==GardenZone.Academy && FlatDistance(player.Position,AcademyArt.ClassDesk)<1.9f;
    private bool NearObservation=>zone==GardenZone.Academy && FlatDistance(player.Position,AcademyArt.ObservationSpot)<1.3f;

    private void BuildAcademyDesk(Control ui)
    {
        academyPanel=Panel(ui,new(300,100,680,520),new Color(.97f,.94f,.86f,.96f));academyPanel.Hide();
        academyPanel.MouseFilter=Control.MouseFilterEnum.Stop;
        Text(academyPanel,"CHAO ACADEMY · CLASS DESK",23,new(22,14,520,34),GardenArt.Ink);
        academyInfo=new RichTextLabel{Position=new(24,56),Size=new(632,180),ScrollActive=true,BbcodeEnabled=false};
        academyInfo.AddThemeColorOverride("default_color",GardenArt.Ink);academyInfo.AddThemeFontSizeOverride("normal_font_size",16);
        academyPanel.AddChild(academyInfo);
        Text(academyPanel,"Pupils",16,new(24,240,120,26),GardenArt.Ink);
        academyPupils=new OptionButton{Position=new(24,264),Size=new(632,34)};academyPanel.AddChild(academyPupils);
        academyMessage=Text(academyPanel,"",16,new(24,304,632,70),new Color("8a4b2a"));academyMessage.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        Button Add(string text,int x,int y,int width,Action pressed)
        {var b=new Button{Text=text,Position=new(x,y),Size=new(width,40)};academyPanel.AddChild(b);b.Pressed+=pressed;return b;}
        // G.4: everything that needs no Chao in the arms (talk, schedule, seats, pupils, observe).
        Add("Talk",24,380,118,TalkToDesk);
        Add("Schedule",148,380,118,()=>{academyMessage.Text=ScheduleText();});
        Add("Seats",272,380,118,()=>{academyMessage.Text=SeatsText();});
        Add("Pupils",396,380,118,()=>{academyMessage.Text=PupilsText();});
        Add("Observe Class",520,380,136,StartObservation);
        // With a Chao in the arms: ask about the current lesson, hand the Chao over, confirm.
        academyCheck=Add("Check Lesson",24,430,140,CheckLessonForHeld);
        academyLeave=Add("Hand Chao Over",170,430,160,LeaveChaoAtSchool);
        academyCancel=Add("Cancel",336,430,96,CancelEnrolment);
        academyTake=Add("Take Chao",438,430,110,TakeChaoFromSchool);
        Add("Exit",554,430,102,CloseAcademyDesk);
    }

    private string CurrentLessonText()
    {
        var lesson=ChaoAcademy.Scheduled(pet);
        var next=TimeSpan.FromSeconds(Math.Ceiling(ChaoAcademy.NextChangeIn(pet)));
        int seats=AcademyConfig.Default.Seats-pet.Academy.Students.Count;
        return $"Now teaching: {lesson.Title} ({lesson.Category}, up to level {lesson.MaxLevel}). "+
            $"The schedule changes in {next:mm\\:ss}. Free seats: {Math.Max(0,seats)} of {AcademyConfig.Default.Seats}. Lessons are free.";
    }

    private void OpenAcademyDesk()
    {
        pendingEnrolment=null;
        RefreshAcademyDesk();
        academyMessage.Text=heldChao?.State is {} held
            ? $"{DeskStaffName}: Hello! Would {held.Name} like to join the {ChaoAcademy.Scheduled(pet).Title} lesson? Check Lesson tells you, Hand Chao Over enrols."
            : $"{DeskStaffName}: Hello! I keep the class register. Ask me about the schedule, the seats or our pupils.";
        academyPanel.Show();
        Face(AcademyArt.ClassDesk);
    }

    private void CloseAcademyDesk(){academyPanel.Hide();UpdateUi();}

    private void RefreshAcademyDesk()
    {
        var config=AcademyConfig.Default;
        var lesson=ChaoAcademy.Scheduled(pet);
        var lines=new List<string>
        {
            $"Current lesson: {lesson.Title} · {config.LessonSeconds/60:0} min · next change in {TimeSpan.FromSeconds(Math.Ceiling(ChaoAcademy.NextChangeIn(pet))):mm\\:ss}",
            $"Seats: {pet.Academy.Students.Count} of {config.Seats} taken",
            ""
        };
        foreach(var s in pet.Academy.Students.OrderBy(s=>s.Seat))
        {
            var chao=ChaoAcademy.Resolve(pet,s.ChaoId);
            var title=ChaoLessonCatalog.Find(s.LessonId)?.Title ?? s.LessonId;
            lines.Add($"Seat {s.Seat+1}: {chao?.Name ?? s.ChaoId} · {title} level {s.Level} · "+(s.Status==AcademyStudentStatus.Learning
                ? $"learning {100*s.ProgressSeconds/config.LessonSeconds:0}% ({TimeSpan.FromSeconds(Math.Ceiling(ChaoAcademy.Remaining(s,config))):mm\\:ss} left)"
                : "finished, ready to go home"));
        }
        if(pet.Academy.Students.Count==0)lines.Add("No pupils at the moment.");
        academyInfo.Text=string.Join("\n",lines);
        string selected=academyPupils.Selected>=0 && academyPupils.Selected<academyPupilIds.Count ? academyPupilIds[academyPupils.Selected] : "";
        academyPupilIds.Clear();academyPupils.Clear();
        foreach(var s in pet.Academy.Students.OrderBy(s=>s.Status==AcademyStudentStatus.Completed ? 0 : 1).ThenBy(s=>s.Seat))
        {
            academyPupilIds.Add(s.ChaoId);
            academyPupils.AddItem($"{ChaoAcademy.Resolve(pet,s.ChaoId)?.Name ?? s.ChaoId} · "+(s.Status==AcademyStudentStatus.Completed ? "ready" : "learning"));
        }
        int index=academyPupilIds.IndexOf(selected);
        if(academyPupilIds.Count>0)academyPupils.Select(Math.Max(0,index));
        academyLeave.Disabled=heldChao?.State==null || deskHandoff!=null;
        academyLeave.Text=pendingEnrolment!=null ? "Confirm Enrolment" : "Hand Chao Over";
        academyCheck.Disabled=heldChao?.State==null;
        academyCancel.Visible=pendingEnrolment!=null;
        academyTake.Disabled=academyPupilIds.Count==0 || HandsHoldChao || heldFruit!=null || heldToy!=null || heldShell!=null || heldAnimal!=null;
    }

    private string? HeldChaoId=>heldChao==null ? null : heldChao==MainLayer ? "main" : heldEgg?.Data.Id;

    // G.4: the first press asks (what lesson, which level, a confirmation); the second hands the Chao
    // over to the desk through the shared ChaoHandoff; the booking is made once the Chao is on the desk.
    private void LeaveChaoAtSchool()
    {
        if(heldChao is not {State:{} state} chao || HeldChaoId is not {} id){academyMessage.Text="Carry a Chao to the desk first.";return;}
        if(ChaoAcademy.EnrollProblem(pet,id) is {} problem){academyMessage.Text=problem;pendingEnrolment=null;RefreshAcademyDesk();return;}
        var lesson=ChaoAcademy.Scheduled(pet);
        if(pendingEnrolment is not {} pending || pending.Id!=id || pending.Lesson!=lesson.Id)
        {
            pendingEnrolment=(id,lesson.Id);
            academyMessage.Text=$"{DeskStaffName}: {state.Name} will learn {lesson.Title} (level {ChaoAcademy.Level(state,lesson.Id)+1}) for {AcademyConfig.Default.LessonSeconds/60:0} minutes. "+
                "Pupils stay until the lesson ends. Confirm Enrolment to hand them over.";
            RefreshAcademyDesk();return;
        }
        pendingEnrolment=null;
        if(ChaoHandoff.Problem(chao,id) is {} handProblem){academyMessage.Text=handProblem;RefreshAcademyDesk();return;}
        heldChao=null;
        deskHandoff=ChaoHandoff.Begin(chao,id,"class-desk",DeskStaffName,AcademyArt.DeskDrop,Mathf.Pi);
        deskLesson=lesson.Id;
        academyMessage.Text=$"{DeskStaffName}: Thank you! {state.Name} is coming to class.";
        RefreshAcademyDesk();
    }

    // The handed Chao arrived on the desk: the booking, the school context, its walk to the seat.
    private void FinishDeskHandoff()
    {
        if(deskHandoff is not {Phase:HandoffPhase.WithStaff} handoff)return;
        var chao=handoff.Layer;var state=handoff.State;string id=handoff.ChaoId;
        if(ChaoAcademy.EnrollProblem(pet,id) is {} problem || ChaoAcademy.Scheduled(pet).Id!=deskLesson)
        {
            ReturnFromDesk(ChaoAcademy.EnrollProblem(pet,id) ?? "The lesson changed just now. Please check the new lesson.");
            return;
        }
        deskHandoff=null;
        handoff.End("enrolled");
        string home=id=="main" ? travel.AreaId(moriHome) : travel.AreaId(GardenZone.Garden);
        var enrollment=ChaoAcademy.Enroll(pet,id,home);
        // Every garden action it held ends through its layer and adapter (reservations and items are
        // released there); the desk let go of the carry above.
        AdapterFor(chao.Body).CancelAction("Enrolled at the Chao Academy");
        CancelSharedFor(chao.Body,"Enrolled at the Chao Academy");
        state.RestCycle.Interrupt(ChaoWakeCause.Replaced);
        if(id=="main")
        {
            moriAutonomy.Interests.Cancel(friend,friendArt);moriAutonomy.Leisure.Cancel(friendArt);moriAutonomy.Rest.Cancel();
            petZone=GardenZone.Academy;friend.Visible=false;
        }
        else if(chao.Owner is GardenEgg node)
        {
            node.EndGardenActions();
            world.RemoveChild(node);node.QueueFree();
        }
        state.Physiology.Enter(AcademyPhysiology,()=>ChaoAcademy.AtSchool(pet,id));
        academySceneKey="";
        pupilArrivals[id]=0;
        Save();
        var lesson=ChaoLessonCatalog.Find(enrollment.LessonId)!;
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
        if(GodotObject.IsInstanceValid(layer.Body) && !HandsBusyForPatient){heldChao=layer;layer.PickUp();BeginPickup(layer.Body.Position);}
        academyMessage.Text=message;
        RefreshAcademyDesk();
    }
    private void CancelEnrolment(){pendingEnrolment=null;academyMessage.Text=$"{DeskStaffName}: All right, maybe another time.";RefreshAcademyDesk();}
    private void CheckLessonForHeld()
    {
        if(heldChao?.State is not {} state || HeldChaoId is not {} id){academyMessage.Text="Carry a Chao to the desk to check the lesson for it.";return;}
        var lesson=ChaoAcademy.Scheduled(pet);
        academyMessage.Text=ChaoAcademy.EnrollProblem(pet,id) is {} problem ? $"{DeskStaffName}: {problem}" :
            $"{DeskStaffName}: Yes! {state.Name} can join {lesson.Title} now and will learn level {ChaoAcademy.Level(state,lesson.Id)+1} of {lesson.MaxLevel}.";
    }

    private void TakeChaoFromSchool()
    {
        if(academyPupils.Selected<0 || academyPupils.Selected>=academyPupilIds.Count){academyMessage.Text="No pupil selected.";return;}
        if(HandsHoldChao || heldFruit!=null || heldToy!=null || heldShell!=null || heldAnimal!=null){academyMessage.Text="Your hands are full.";return;}
        string id=academyPupilIds[academyPupils.Selected];
        var chao=ChaoAcademy.Resolve(pet,id);
        if(ChaoAcademy.CollectProblem(pet,id) is {} problem){academyMessage.Text=problem;return;}
        var finished=ChaoAcademy.Collect(pet,id);
        chao!.Physiology.Leave(AcademyPhysiology);
        var layer=CarryOutOfSchool(id);
        if(layer!=null){heldChao=layer;layer.PickUp();BeginPickup(layer.Body.Position);}
        academySceneKey="";
        Save();
        var lesson=ChaoLessonCatalog.Find(finished.LessonId);
        Notify($"{chao.Name} learned {lesson?.Title ?? "a lesson"}! Carry them home to the garden.",6);
        CloseAcademyDesk();
    }

    // The collected pupil gets a body again in the player's arms: the main Chao's own body, or a
    // resident's node built from its saved record (the same PetState, never a copy).
    private ChaoInteractionLayer? CarryOutOfSchool(string id)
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
        carriedResidentId=heldEgg is {Chao.CanAct:true} egg && next is GardenZone.Garden or GardenZone.Lobby or GardenZone.Academy ? egg.Data.Id : null;

    private void RestoreCarriedResident()
    {
        if(carriedResidentId is not {} id)return;
        carriedResidentId=null;
        if(ChaoAcademy.AtSchool(pet,id) || CarriedResidentNode(id) is not {} node)return;
        heldEgg=node;node.Layer.PickUp();
        node.Position=HandPosition()-Vector3.Up*ChaoBody.CarryOffset(node,true);node.ResetPhysicsInterpolation();
        pickupTime=PickupDuration;pickingItem=false;
    }

    // A resident may only be set down in the garden; anywhere else it waits in the arms.
    private bool RefuseSetDownHere()
    {
        if(heldChao==null || zone is GardenZone.Garden or GardenZone.CoastalCove)return false;
        if(heldEgg==null && zone!=GardenZone.Academy)return false; // the main Chao keeps its old freedom in the plaza
        Notify(zone==GardenZone.Academy ? $"Leave {NameOf(heldChao)} at the class desk, or carry them home." : $"Carry {NameOf(heldChao)} back to the garden before setting them down.");
        return true;
    }

    private bool RefuseResidentRoute(string to)
    {
        if(heldEgg==null || WorldTravel.Zone(to) is GardenZone.Garden or GardenZone.Lobby or GardenZone.Academy)return false;
        Notify($"{heldEgg.Chao?.Name ?? "This Chao"} can only be carried between the garden, the plaza and the Chao Academy.");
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
        if(zone is GardenZone.Garden or GardenZone.CoastalCove && friend.Visible && !MainLayer.Held)moriHome=zone;
        var grants=ChaoAcademy.Advance(pet,dt);
        if(pet.Academy.Students.Count>0)
        {
            AcademyPhysiology.BeginStep();
            foreach(var student in pet.Academy.Students)
                if(ChaoAcademy.Resolve(pet,student.ChaoId) is {} chao)
                {
                    string id=student.ChaoId;
                    chao.Physiology.Enter(AcademyPhysiology,()=>ChaoAcademy.AtSchool(pet,id));
                    chao.Physiology.Step(AcademyPhysiology,dt);
                }
        }
        foreach(var grant in grants)
        {
            var lesson=ChaoLessonCatalog.Find(grant.Enrollment.LessonId);
            Notify($"{grant.Chao.Name} finished the {lesson?.Title ?? "lesson"} lesson! Collect them at the Chao Academy.",7);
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
        string key=string.Join("|",pet.Academy.Students.Select(s=>$"{s.ChaoId}:{s.Seat}:{s.Status}:{ChaoAcademy.Resolve(pet,s.ChaoId)?.Form}"));
        var root=world.GetNodeOrNull<Node3D>("AcademyClass");
        if(root==null)
        {
            root=new Node3D{Name="AcademyClass"};world.AddChild(root);
            var teacher=new Node3D{Name="Teacher",Position=AcademyArt.TeacherSpot,Rotation=new(0,Mathf.Pi,0)};root.AddChild(teacher);
            var art=ImportedChao.Build(teacher,"bloom");art.Name="TeacherArt";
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
                if(ChaoAcademy.Resolve(pet,s.ChaoId) is not {} chao)continue;
                var seat=new Node3D{Name="Pupil_"+s.ChaoId,Position=SeatPoint(s)};
                pupils.AddChild(seat);
                string color=s.ChaoId=="main" ? "Default" : pet.GardenEggs.FirstOrDefault(e=>e.Id==s.ChaoId)?.Color ?? "Default";
                var art=s.ChaoId=="main" ? GardenArt.Creature(seat,false,chao.Form) : GardenEgg.BuildChaoArt(seat,chao,color);
                if(s.ChaoId=="main")ImportedChao.ApplyDevelopment(art,chao);
                art.Name="Art";
                ClassLabel(seat,chao.Name,new(0,.66f,0),GardenArt.Cream);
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
                if(pupilsRoot.GetNodeOrNull<Node3D>($"Pupil_{s.ChaoId}/Art") is not {} art)continue;
                if(pupilArrivals.ContainsKey(s.ChaoId) || singingClass && s.LessonId==ChaoLessonCatalog.Singing && s.Status==AcademyStudentStatus.Learning ||
                   drawingClass && s.LessonId==ChaoLessonCatalog.Drawing && s.Status==AcademyStudentStatus.Learning ||
                   dancingClass && s.LessonId==ChaoLessonCatalog.Dancing && s.Status==AcademyStudentStatus.Learning)continue;
                float phase=(time+s.Seat*2.3f)%9f;
                if(s.Status==AcademyStudentStatus.Learning)
                {
                    ImportedChao.Attend(art,this,phase<6 ? AcademyArt.TeacherSpot+Vector3.Up*.45f : AcademyArt.Seats[(s.Seat+1)%AcademyArt.Seats.Length]+Vector3.Up*.4f,2,.4f);
                    if(phase is >6.5f and <7.6f)ImportedChao.IdeaPose(art,Mathf.Sin((phase-6.5f)/1.1f*Mathf.Pi));
                    else if(phase is >3.2f and <4.4f)ImportedChao.ThinkPose(art,4.4f-phase);
                }
                else
                {
                    ImportedChao.Attend(art,this,player.Position+Vector3.Up*1.2f,2,.4f);
                    ImportedChao.IdeaPose(art,.6f+.4f*Mathf.Sin(time*2.4f+s.Seat));
                }
            }
        if(teacherArt!=null && pet.Academy.Students.Count>0 && !singingClass && !dancingClass)
            ImportedChao.Attend(teacherArt,this,AcademyArt.Seats[(int)(time/3)%AcademyArt.Seats.Length]+Vector3.Up*.4f,2,.4f);
        academyBoardClock-=dt;
        if(academyBoardClock>0)return;
        academyBoardClock=.25f;
        var lesson=ChaoAcademy.Scheduled(pet);
        var next=TimeSpan.FromSeconds(Math.Ceiling(ChaoAcademy.NextChangeIn(pet)));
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
        if(NearClassDesk)return heldChao?.State is {} held ? $"E: Class desk ({DeskStaffName}: enrol {held.Name})" : $"E: Talk to {DeskStaffName} at the class desk";
        if(NearObservation && !HandsHoldChao)return "E: Observe class";
        if(NearDoctor)return doctorPatient is {State:{} onTable} ? $"E: {DoctorName} ({onTable.Name} is on the exam table)" : heldChao?.State is {} patient ? $"E: {DoctorName} (hand {patient.Name} over for an exam)" : $"E: Talk to {DoctorName}";
        return "";
    }

    private bool AcademyInteract()
    {
        if(zone!=GardenZone.Academy || pickingItem || releasePose>0)return false;
        if(NearClassDesk){OpenAcademyDesk();return true;}
        if(NearObservation && !HandsHoldChao){StartObservation();return true;}
        if(NearDoctor){OpenDoctorPanel();return true;}
        return false;
    }

    // Leaving the academy closes its views (the clock keeps running everywhere).
    private void LeaveAcademyViews()
    {
        // G.4: a Chao still with the doctor or on the desk comes back to the player's arms first.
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

    // A Chao that learned the flute carries its own flute in the garden (built for that Chao only).
    private float learnedFluteSync;
    private void SyncLearnedFlutes(float dt)
    {
        learnedFluteSync-=dt;
        if(learnedFluteSync>0)return;
        learnedFluteSync=1;
        var owners=new System.Collections.Generic.HashSet<string>();
        if(friend.Visible && pet.CanAct && ChaoAcademy.Level(pet,ChaoLessonCatalog.Flute)>0)owners.Add("main");
        foreach(var egg in GardenResidents)
            if(egg.Chao is {CanAct:true} chao && ChaoAcademy.Level(chao,ChaoLessonCatalog.Flute)>0)owners.Add(egg.Data.Id);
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
        return (node,node?.Chao);
    }
}
