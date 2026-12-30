using Godot;
using System;
using System.Linq;

namespace Mori;

// G.3B: the Health Center in the Tamagochi Academy's west room. The illness rules and the saved record are
// TamagochiHealth / PetState.Health; the chart's data is TamagochiMedicalChart. This part only presents them.
// G.4: the doctor can be talked to with or without a Tamagochi (talk, the office, the illness guide); a
// carried Tamagochi is handed to the doctor through the shared TamagochiHandoff onto the exam table (the
// player's hands are free), examined and treated there by the doctor (the very Tamagochi on the table, by
// its id and live PetState), and taken back afterwards. Leaving the office or the school with a Tamagochi
// still on the table gives it back to the player first. The doctor works from a raised step behind the
// table; the magnifier is held in its paw and the head mirror sits on its head.
public partial class GardenGame
{
    private Panel doctorPanel=null!;
    private Label doctorMessage=null!;
    private Button doctorSee=null!, doctorChart=null!, doctorHand=null!, doctorBack=null!, doctorTalk=null!, doctorAbout=null!, doctorGuide=null!;
    private Panel chartPanel=null!;
    private TabContainer chartTabs=null!;
    private Label chartHeader=null!;
    private Label chartIdentity=null!;
    private GridContainer chartAbilities=null!;
    private RichTextLabel chartPersonality=null!, chartRecords=null!;
    private SubViewport chartPreview=null!;
    private Node3D? chartPreviewRoot;
    private Node3D? chartPreviewArt;
    private PetState? chartState;
    private Camera3D? examCamera;
    private DoctorVisit? doctorVisit;
    // G.4: the Tamagochi the doctor has on the exam table (null: nobody).
    private TamagochiHandoff? doctorPatient;
    private int doctorTalkLine;
    internal const string DoctorName="Dr. Sana";

    // One examination of the Tamagochi on the table: its stable id and its own PetState (never a copy).
    private sealed class DoctorVisit
    {
        internal required string TamagochiId;
        internal required PetState State;
        internal required TamagochiInteractionLayer Layer;
        internal float Time;
        internal TamagochiDiagnosis? Diagnosis;
        internal bool Treated;
        internal string Result="";
    }
    // Scene timing of the examination (seconds): raise the magnifier, look, diagnose, treat, rest.
    private const float ExamApproach=.9f, ExamDiagnose=3.1f, ExamTreatStart=3.9f, ExamCure=5.1f, ExamTreatEnd=5.8f, ExamWalkBack=.8f;

    private bool HealthUiBlocking=>doctorPanel.Visible || chartPanel.Visible || doctorVisit!=null;
    private bool NearDoctor=>zone==GardenZone.Academy && (FlatDistance(player.Position,AcademyArt.ExamSpot)<1.0f || FlatDistance(player.Position,AcademyArt.ExamTable)<1.25f);
    internal bool Examining=>doctorVisit!=null;
    private static bool InDoctorsOffice(Vector3 at)=>at.X<-4.05f && at.Z>-9.9f && at.Z<-1.3f;
    private TamagochiInteractionLayer? PatientLayer=>doctorPatient?.Layer;

    private void BuildHealthCenterUi(Control ui)
    {
        doctorPanel=Panel(ui,new(300,140,680,420),new Color(.95f,.97f,.94f,.97f));doctorPanel.Hide();
        doctorPanel.MouseFilter=Control.MouseFilterEnum.Stop;
        Text(doctorPanel,"TAMAGOCHI ACADEMY · HEALTH CENTER",22,new(22,14,620,34),GardenArt.Ink);
        doctorMessage=Text(doctorPanel,"",17,new(24,58,632,210),GardenArt.Ink);doctorMessage.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        Button Add(string text,int x,int y,int width,Action pressed)
        {var b=new Button{Text=text,Position=new(x,y),Size=new(width,42)};doctorPanel.AddChild(b);b.Pressed+=pressed;return b;}
        // Always: talk to the doctor, ask about the office, read the illness guide, leave.
        doctorTalk=Add("Talk",24,276,150,TalkToDoctor);
        doctorAbout=Add("About the Office",184,276,180,AboutTheOffice);
        doctorGuide=Add("Illness Guide",374,276,150,IllnessGuide);
        Add("Exit",534,276,122,CloseDoctorPanel);
        // With a patient: hand over, examine and treat, chart, take back.
        doctorHand=Add("Hand Tamagochi Over",24,326,150,()=>HandToDoctor());
        doctorSee=Add("Examine",184,326,150,()=>StartDoctorVisit());
        doctorChart=Add("Medical Chart",344,326,150,()=>OpenMedicalChart());
        doctorBack=Add("Take Tamagochi Back",504,326,152,()=>TakeBackFromDoctor());

        chartPanel=Panel(ui,new(150,40,980,640),new Color(.98f,.96f,.9f,.98f));chartPanel.Hide();
        chartPanel.MouseFilter=Control.MouseFilterEnum.Stop;
        chartHeader=Text(chartPanel,"MEDICAL CHART",23,new(22,12,700,34),GardenArt.Ink);
        var close=new Button{Text="Close",Position=new(836,12),Size=new(120,38)};chartPanel.AddChild(close);close.Pressed+=CloseMedicalChart;
        chartTabs=new TabContainer{Position=new(18,58),Size=new(944,566)};chartPanel.AddChild(chartTabs);
        // Light paper behind the dark writing (the engine's own tabs are dark grey).
        StyleBoxFlat Paper(string colour,int radius,int bottom){var box=new StyleBoxFlat{BgColor=new(colour),ContentMarginLeft=12,ContentMarginRight=12,ContentMarginTop=6,ContentMarginBottom=6,CornerRadiusTopLeft=radius,CornerRadiusTopRight=radius,CornerRadiusBottomLeft=bottom,CornerRadiusBottomRight=bottom};return box;}
        chartTabs.AddThemeStyleboxOverride("panel",Paper("eef3e4",0,10));chartTabs.AddThemeStyleboxOverride("tab_selected",Paper("eef3e4",9,0));
        chartTabs.AddThemeStyleboxOverride("tab_unselected",Paper("cfdccb",9,0));chartTabs.AddThemeStyleboxOverride("tab_hovered",Paper("dde8d6",9,0));
        foreach(string part in new[]{"font_selected_color","font_unselected_color","font_hovered_color"})chartTabs.AddThemeColorOverride(part,new("24433f"));
        // Stats: the Tamagochi's own look, its identity and the five abilities from the shared statistics.
        var stats=new Control{Name="Stats"};chartTabs.AddChild(stats);
        var frame=new SubViewportContainer{Position=new(12,14),Size=new(230,300),Stretch=true};stats.AddChild(frame);
        chartPreview=new SubViewport{Size=new(230,300),OwnWorld3D=true,TransparentBg=true,RenderTargetUpdateMode=SubViewport.UpdateMode.Always};frame.AddChild(chartPreview);
        chartIdentity=Text(stats,"",16,new(262,12,660,160),GardenArt.Ink);
        chartAbilities=new GridContainer{Columns=5,Position=new(262,182),Size=new(660,300)};
        chartAbilities.AddThemeConstantOverride("h_separation",22);chartAbilities.AddThemeConstantOverride("v_separation",12);
        stats.AddChild(chartAbilities);
        RichTextLabel Page(string name)
        {
            var page=new RichTextLabel{Name=name,BbcodeEnabled=false,ScrollActive=true};
            page.AddThemeColorOverride("default_color",GardenArt.Ink);page.AddThemeFontSizeOverride("normal_font_size",16);
            chartTabs.AddChild(page);return page;
        }
        chartPersonality=Page("Personality & Health");
        chartRecords=Page("Records");
    }

    // ---- The doctor's panel ---------------------------------------------------------------------
    private void OpenDoctorPanel()
    {
        doctorMessage.Text=doctorPatient is {State:{} onTable}
            ? $"{DoctorName}: {onTable.Name} is on the exam table. Shall I examine {onTable.Name}?"
            : heldTamagochi?.State is {} held
            ? $"{DoctorName}: Hello! Is {held.Name} feeling unwell? Hand {held.Name} over to me and I will take a look."
            : $"{DoctorName}: Hello and welcome to the Health Center! How can I help?";
        RefreshDoctorButtons();
        doctorPanel.Show();
        Face(AcademyArt.ExamTable);
    }
    private void RefreshDoctorButtons()
    {
        bool onTable=doctorPatient is {Phase:not HandoffPhase.Ended};
        bool ready=doctorPatient is {Phase:HandoffPhase.WithStaff};
        doctorHand.Disabled=onTable || heldTamagochi?.State==null;
        doctorSee.Disabled=!ready || doctorVisit!=null;
        doctorChart.Disabled=!onTable && heldTamagochi?.State==null;
        doctorBack.Disabled=!onTable || doctorVisit!=null || HandsBusyForPatient;
    }
    private bool HandsBusyForPatient=>HandsHoldTamagochi || heldFruit!=null || heldToy!=null || heldShell!=null || heldAnimal!=null;
    private void CloseDoctorPanel(){doctorPanel.Hide();UpdateUi();}

    private static readonly string[] DoctorLines=
    {
        "A Tamagochi that eats well, plays and sleeps enough rarely gets ill.",
        "If a Tamagochi coughs, sneezes or holds its tummy, bring it to me. Treatment is always free.",
        "Most little illnesses pass on their own, but medicine makes them go away at once.",
        "After a treatment a Tamagochi is protected for a while.",
        "I work up on this step so I can see my patients eye to eye!"
    };
    private void TalkToDoctor(){doctorMessage.Text=$"{DoctorName}: {DoctorLines[doctorTalkLine++%DoctorLines.Length]}";RefreshDoctorButtons();}
    private void AboutTheOffice()
    {
        doctorMessage.Text=$"{DoctorName}: This is the Health Center of the Tamagochi Academy. Hand your Tamagochi over to me: I examine it on the table, "+
            "treat an illness with one free visit and keep its medical chart. When we are done, you take your Tamagochi back.";
        RefreshDoctorButtons();
    }
    private void IllnessGuide()
    {
        doctorMessage.Text="Illness guide: "+string.Join(" ",TamagochiIllnessCatalog.All.Select(k=>$"{k.Title}: {k.Symptom.TrimEnd('.')}."));
        RefreshDoctorButtons();
    }

    // ---- Handing the patient over and back (the shared TamagochiHandoff) ------------------------------
    private string? HandToDoctorProblem()
    {
        if(doctorPatient!=null)return $"{DoctorName}: I already have {doctorPatient.State.Name} on the table.";
        if(heldTamagochi is not {State:{} state} || HeldTamagochiId is not {} id)return "Carry a Tamagochi to the doctor first.";
        if(TamagochiAcademy.AtSchool(pet,id))return $"{state.Name} is in class and cannot leave before the lesson ends.";
        return TamagochiHandoff.Problem(heldTamagochi,id);
    }
    internal bool HandToDoctor()
    {
        if(HandToDoctorProblem() is {} problem){doctorMessage.Text=problem;RefreshDoctorButtons();return false;}
        var layer=heldTamagochi!;string id=HeldTamagochiId!;
        heldTamagochi=null;
        doctorPatient=TamagochiHandoff.Begin(layer,id,"health-center",DoctorName,AcademyArt.ExamPatient,0);
        doctorMessage.Text=$"{DoctorName}: Thank you. Let me put {layer.State!.Name} on the table.";
        RefreshDoctorButtons();
        UpdateUi();
        return true;
    }
    // Back into the player's arms through the ordinary pick-up.
    internal bool TakeBackFromDoctor(string? note=null)
    {
        if(doctorPatient is not {} handoff)return false;
        if(doctorVisit!=null)CancelDoctorVisit("The examination was stopped.");
        if(HandsBusyForPatient){doctorMessage.Text="Your hands are full.";return false;}
        doctorPatient=null;
        var layer=handoff.Layer;
        handoff.End("taken back by the player");
        if(GodotObject.IsInstanceValid(layer.Body))
        {
            heldTamagochi=layer;layer.PickUp();BeginPickup(layer.Body.Position);
        }
        doctorMessage.Text=note ?? $"You took {handoff.State.Name} back.";
        RefreshDoctorButtons();
        UpdateUi();
        return true;
    }
    // Leaving the office (or the school) with a patient still on the table: the patient comes back first.
    private void KeepPatientWithPlayer()
    {
        if(doctorPatient==null || zone!=GardenZone.Academy || InDoctorsOffice(player.Position))return;
        string name=doctorPatient.State.Name;
        if(TakeBackFromDoctor($"You took {name} back as you left the office."))Notify($"You took {name} back from {DoctorName}.",4);
    }

    // Why the patient on the table cannot be examined now (null: it can).
    private string? DoctorProblem()
    {
        if(doctorPatient is not {} handoff)return "Hand a Tamagochi over to the doctor first.";
        if(handoff.Phase!=HandoffPhase.WithStaff)return $"{handoff.State.Name} is still being put on the table.";
        if(!handoff.State.CanAct)return $"{handoff.State.Name} cannot be examined right now.";
        if(doctorVisit!=null)return "The doctor is already examining a Tamagochi.";
        return null;
    }

    private bool StartDoctorVisit()
    {
        // Convenience: a Tamagochi still in the arms is handed over first; the exam starts once it is on the table.
        if(doctorPatient==null && heldTamagochi?.State!=null && !HandToDoctor())return false;
        if(doctorPatient is {Phase:HandoffPhase.ToStaff}){examQueued=true;doctorPanel.Hide();BeginExamView();return true;}
        if(DoctorProblem() is {} problem){doctorMessage.Text=problem;return false;}
        var handoff=doctorPatient!;
        doctorVisit=new(){TamagochiId=handoff.TamagochiId,State=handoff.State,Layer=handoff.Layer};
        examQueued=false;
        doctorPanel.Hide();
        BeginExamView();
        Notify($"{DoctorName} examines {handoff.State.Name}. Escape: stop the examination.",4);
        return true;
    }
    private bool examQueued;
    private void BeginExamView()
    {
        if(examCamera!=null)return;
        player.Position=new(AcademyArt.ExamSpot.X,player.Position.Y,AcademyArt.ExamSpot.Z);player.ResetPhysicsInterpolation();
        Face(AcademyArt.ExamTable);
        examCamera=new Camera3D{Name="ExamCamera",Fov=58};world.AddChild(examCamera);
        examCamera.LookAtFromPosition(AcademyArt.ExamEye,AcademyArt.ExamTarget,Vector3.Up);examCamera.MakeCurrent();
        ShowExamSigns(false); // the close exam view shows the Tamagochi, not its name sign or the floor label
    }

    // The office, one active frame at a time (only in the academy, paused with the game): the patient
    // leaves with the player, a queued exam starts once the Tamagochi is on the table, the doctor's props.
    private void StepDoctorVisit(float dt)
    {
        KeepPatientWithPlayer();
        if(doctorPatient is {Phase:HandoffPhase.Ended})doctorPatient=null;
        if(examQueued && doctorPatient is {Phase:HandoffPhase.WithStaff})StartDoctorVisit();
        var doctor=world.GetNodeOrNull<Node3D>("AcademyClass/Doctor");
        var art=doctor?.GetNodeOrNull<Node3D>("DoctorArt");
        if(doctorPanel.Visible)RefreshDoctorButtons();
        if(doctorVisit is not {} visit)
        {
            if(art!=null)
            {
                ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);
                art.Rotation=Vector3.Zero;
                HoldMagnifier(doctor!,art,null,0);
                if(doctorPatient is {} waiting)ImportedTamagochi.Attend(art,this,waiting.Layer.Body.Position+Vector3.Up*.3f,3,.3f);
                else if(FlatDistance(player.Position,AcademyArt.ExamTable)<3)ImportedTamagochi.Attend(art,this,player.Position+Vector3.Up*1.0f,2,.3f);
            }
            return;
        }
        // The examined Tamagochi must still be the one on the table.
        if(!ReferenceEquals(doctorPatient?.Layer,visit.Layer) || !ReferenceEquals(visit.Layer.State,visit.State) || doctorPatient is not {HeldByStaff:true})
        {CancelDoctorVisit("The Tamagochi left the examination.");return;}
        visit.Time+=dt;float t=visit.Time;
        var tamagochiArt=visit.Layer.Art;
        Vector3 tamagochi=visit.Layer.Body.Position+Vector3.Up*.28f;
        bool ill=visit.Diagnosis is {Healthy:false};
        float end=ill ? ExamTreatEnd : ExamDiagnose+1.2f;
        if(doctor!=null && art!=null)
        {
            // Lean over the table, look through the magnifier, treat with the spoon, straighten up.
            float reach=t<ExamApproach ? t/ExamApproach : t<end ? 1 : 1-Mathf.Clamp((t-end)/ExamWalkBack,0,1);
            reach=Mathf.SmoothStep(0,1,reach);
            ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);
            art.Rotation=new(.16f*reach,0,0);
            bool looking=t>=ExamApproach*.5f && t<ExamDiagnose;
            HoldMagnifier(doctor,art,tamagochi,looking ? reach : 0,t);
            ImportedTamagochi.Attend(art,this,tamagochi,3,.3f);
            if(t>=ExamApproach && t<ExamDiagnose)ImportedTamagochi.Express(art,this,TamagochiExpression.Focused,.3f,.7f);
            if(doctor.GetNodeOrNull<Node3D>("Spoon") is {} spoon)
            {
                spoon.Visible=ill && t>=ExamTreatStart && t<ExamTreatEnd;
                float give=Mathf.Clamp((t-ExamTreatStart)/(ExamCure-ExamTreatStart),0,1);
                var paw=art.FindChild("PaddleL",true,false) as Node3D;
                var from=paw!=null ? PawGrip(paw) : doctor.GlobalPosition+new Vector3(0,.32f,-.2f);
                spoon.GlobalPosition=from.Lerp(tamagochi+Vector3.Up*.02f,Mathf.SmoothStep(0,1,give));
                if(paw!=null && spoon.Visible)paw.Rotation=new(-1.2f*Mathf.SmoothStep(0,1,give),.2f,-.3f);
            }
        }
        // The patient: curious while looked at; its illness's face while it is diagnosed; happy once treated.
        if(t>=ExamApproach && t<ExamDiagnose)ImportedTamagochi.Express(tamagochiArt,this,TamagochiExpression.Curious,.3f,.6f);
        if(visit.Diagnosis==null && t>=ExamDiagnose)
        {
            visit.Diagnosis=TamagochiHealth.Diagnose(visit.State);
            Notify($"{DoctorName}: {visit.Diagnosis.Text}",5);
        }
        if(ill && t<ExamCure)ImportedTamagochi.Express(tamagochiArt,this,TamagochiExpression.Sad,.3f,.6f);
        if(ill && !visit.Treated && t>=ExamCure)
        {
            var kind=TamagochiIllnessCatalog.Find(visit.Diagnosis!.Illness);
            visit.Treated=TamagochiHealth.Cure(visit.State);if(visit.Treated)visit.State.ShiftAlignment(2); // being taken to the doctor is care
            visit.Result=$"{visit.State.Name} had {kind?.Title.ToLowerInvariant() ?? "an illness"}. Treated with {kind?.Treatment.TrimEnd('.').ToLowerInvariant() ?? "medicine"}. All better now!";
            Notify($"{DoctorName}: {visit.Result}",5);
        }
        if(visit.Treated || visit.Diagnosis is {Healthy:true})ImportedTamagochi.Express(tamagochiArt,this,TamagochiExpression.Happy,.3f,.8f);
        if(t>=end+ExamWalkBack)FinishDoctorVisit();
    }

    // The magnifier rides in the doctor's right paw. At rest the lens points forward and down beside
    // the body; while examining, the paw comes up over the table and the lens faces the patient.
    private static Vector3 PawGrip(Node3D paw)
    {
        var mesh=paw.GetChildren().OfType<MeshInstance3D>().FirstOrDefault();
        var center=mesh!=null ? mesh.Transform*mesh.GetAabb().GetCenter() : Vector3.Down*.08f;
        return paw.ToGlobal(center*1.35f);
    }
    private static void Aim(Node3D node,Vector3 handle,Vector3 lens)
    {
        var y=handle.Normalized();var z=(lens-y*lens.Dot(y));
        if(z.LengthSquared()<1e-4f)z=y.Cross(Vector3.Right);
        z=z.Normalized();var x=y.Cross(z).Normalized();
        node.GlobalBasis=new Basis(x,y,z);
    }
    private void HoldMagnifier(Node3D doctor,Node3D art,Vector3? patient,float reach,float time=0)
    {
        if(doctor.GetNodeOrNull<Node3D>("Magnifier") is not {} glass || art.FindChild("PaddleR",true,false) is not Node3D paw)return;
        var forward=doctor.GlobalBasis.Z;var right=-doctor.GlobalBasis.X;
        if(patient is {} target && reach>0)
        {
            // Raise the paw toward the patient; small circles while looking.
            paw.Rotation=paw.Rotation.Lerp(new(-1.25f,-.15f,.30f),reach);
            var grip=PawGrip(paw);
            var toward=(target+new Vector3(Mathf.Sin(time*3.2f)*.03f,Mathf.Cos(time*2.6f)*.025f,0)-grip).Normalized();
            glass.GlobalPosition=grip;
            Aim(glass,(Vector3.Up*.75f+toward*.25f).Lerp(Vector3.Up*.6f+forward*.4f,1-reach),toward);
        }
        else
        {
            var grip=PawGrip(paw);
            glass.GlobalPosition=grip;
            Aim(glass,forward*.75f+right*.25f-Vector3.Up*.25f,Vector3.Up*.7f+forward*.3f);
        }
    }

    private void FinishDoctorVisit()
    {
        if(doctorVisit is not {} visit)return;
        string text=visit.Diagnosis is {Healthy:true} healthy ? $"{DoctorName}: {healthy.Text}" : visit.Treated ? $"{DoctorName}: {visit.Result}" : "The examination ended.";
        EndDoctorVisit();
        Save();
        doctorMessage.Text=text+$" You can take {visit.State.Name} back now.";
        RefreshDoctorButtons();
        doctorPanel.Show();
    }

    // Stopped early (Escape, a lost Tamagochi): nothing is applied that was not finished; the Tamagochi stays on the table.
    private void CancelDoctorVisit(string reason)
    {
        if(doctorVisit is not {} visit){if(examQueued){examQueued=false;EndExamView();}return;}
        bool treated=visit.Treated;
        EndDoctorVisit();
        if(treated)Save();
        doctorMessage.Text=reason+(treated ? "" : $" {visit.State.Name} was not treated.");
        RefreshDoctorButtons();
        doctorPanel.Show();
    }

    private void ShowExamSigns(bool visible)
    {
        if(world.FindChild("ExamSpotLabel",true,false) is Node3D label)label.Visible=visible;
        foreach(var egg in GardenResidents.Where(IsInstanceValid))egg.ShowNameSign(visible);
        if(mainName.GetParent() is ProximitySign sign){sign.Suppressed=!visible;if(!visible)sign.Visible=false;}
        if(world.GetNodeOrNull<Node3D>("AcademyClass/Doctor") is {} doctor)
            foreach(var tag in doctor.GetChildren().OfType<Label3D>())tag.Visible=visible;
    }

    private void EndDoctorVisit()
    {
        var visit=doctorVisit;doctorVisit=null;examQueued=false;
        if(visit!=null)ImportedTamagochi.ClearExpression(visit.Layer.Art,this);
        if(world.GetNodeOrNull<Node3D>("AcademyClass/Doctor") is {} doctor)
        {
            if(doctor.GetNodeOrNull<Node3D>("Spoon") is {} spoon)spoon.Visible=false;
            if(doctor.GetNodeOrNull<Node3D>("DoctorArt") is {} art){art.Rotation=Vector3.Zero;ImportedTamagochi.ClearExpression(art,this);HoldMagnifier(doctor,art,null,0);}
        }
        EndExamView();
    }
    private void EndExamView()
    {
        if(examCamera!=null && IsInstanceValid(examCamera))examCamera.QueueFree();
        examCamera=null;camera.MakeCurrent();
        ShowExamSigns(true);
        UpdateUi();
    }

    // The doctor in the office: an academy character built once with the class (never in a roster),
    // standing on its step behind the exam table. Its head mirror is fitted to its own head and the
    // magnifier rides in its right paw (both follow the head and paw through every movement).
    private void BuildDoctor(Node3D root)
    {
        var doctor=new Node3D{Name="Doctor",Position=AcademyArt.DoctorSpot,Rotation=new(0,Mathf.Pi,0)};root.AddChild(doctor);
        var art=ImportedTamagochi.Build(doctor,"tide");art.Name="DoctorArt";Barrier.Round(doctor,Vector3.Zero,.20f);
        FitHeadMirror(art);
        var glass=new Node3D{Name="Magnifier"};doctor.AddChild(glass);
        GardenArt.Cylinder(glass,new(0,.045f,0),.011f,.09f,new("6b4b32"));                               // handle (grip at the origin)
        var ring=GardenArt.Shape(glass,new TorusMesh{InnerRadius=.040f,OuterRadius=.050f,Rings=24,RingSegments=10},new(0,.135f,0),Vector3.One,new("c9a227"));
        ring.RotationDegrees=new(90,0,0);
        var lens=GardenArt.Shape(glass,new CylinderMesh{TopRadius=.041f,BottomRadius=.041f,Height=.004f,RadialSegments=24},new(0,.135f,0),Vector3.One,new("cfe8f3"));
        lens.RotationDegrees=new(90,0,0);
        lens.MaterialOverride=new StandardMaterial3D{AlbedoColor=new Color(.85f,.95f,1f,.35f),Transparency=BaseMaterial3D.TransparencyEnum.Alpha,Roughness=.05f};
        var spoon=new Node3D{Name="Spoon",Visible=false};doctor.AddChild(spoon);
        GardenArt.Shape(spoon,new BoxMesh(),new(0,0,.07f),new(.02f,.01f,.14f),new("c9ced6"));
        GardenArt.Shape(spoon,new SphereMesh{Radius=.03f,Height=.025f},Vector3.Zero,Vector3.One,new("e9c46a"));
        ClassLabel(doctor,DoctorName,new(0,.82f,0),new Color("d7f0c8"));
    }

    // A white head band with a round mirror, sized from the doctor's own head (child of its head pivot).
    private static void FitHeadMirror(Node3D art)
    {
        if(art.FindChild("HeadPivot",true,false) is not Node3D head)return;
        var box=new Aabb();bool any=false;
        foreach(var mesh in head.FindChildren("Head_*","MeshInstance3D",true,false).OfType<MeshInstance3D>())
        {
            var local=head.GlobalTransform.AffineInverse()*mesh.GlobalTransform;
            var b=local*mesh.GetAabb();box=any ? box.Merge(b) : b;any=true;
        }
        if(!any)box=new Aabb(new(-.12f,-.05f,-.12f),new(.24f,.24f,.24f));
        var center=box.GetCenter();float radius=Mathf.Max(box.Size.X,box.Size.Z)/2;
        float h=center.Y+box.Size.Y*.18f;
        // The band hugs the head where it is a little narrower than its widest part.
        float r=Mathf.Sqrt(Mathf.Max(.0001f,radius*radius-Mathf.Pow(h-center.Y,2)))*1.02f;
        var mirror=new Node3D{Name="HeadMirror",Position=new(center.X,h,center.Z)};head.AddChild(mirror);
        GardenArt.Shape(mirror,new TorusMesh{InnerRadius=r,OuterRadius=r+.014f,Rings=32,RingSegments=8},Vector3.Zero,new(1,1.6f,1),new("f6f2ea"));
        var disc=GardenArt.Shape(mirror,new CylinderMesh{TopRadius=.034f,BottomRadius=.034f,Height=.008f,RadialSegments=24},new(0,.012f,r+.01f),Vector3.One,new("dfe6ea"));
        disc.RotationDegrees=new(80,0,0);
        GardenArt.Shape(mirror,new CylinderMesh{TopRadius=.012f,BottomRadius=.012f,Height=.01f,RadialSegments=12},new(0,.014f,r+.016f),Vector3.One,new("3b4a56")).RotationDegrees=new(80,0,0);
    }

    // ---- The medical chart ----------------------------------------------------------------------
    private void OpenMedicalChart()
    {
        // The Tamagochi on the exam table, else the Tamagochi in the arms (G.4).
        PetState? state=doctorPatient?.State ?? heldTamagochi?.State;string? id=doctorPatient?.TamagochiId ?? HeldTamagochiId;
        if(state==null || id==null){doctorMessage.Text="Hand a Tamagochi to the doctor (or carry one) to see its medical chart.";return;}
        string color=id=="main" ? "Default" : pet.GardenEggs.FirstOrDefault(e=>e.Id==id)?.Color ?? "Default";
        var chart=TamagochiMedicalChart.Build(id,color,state);
        doctorPanel.Hide();
        FillMedicalChart(chart,state);
        chartTabs.CurrentTab=0;
        chartPanel.Show();
    }
    private void CloseMedicalChart()
    {
        chartPanel.Hide();
        if(chartPreviewRoot!=null){chartPreview.RemoveChild(chartPreviewRoot);chartPreviewRoot.QueueFree();chartPreviewRoot=null;chartPreviewArt=null;}
        chartState=null;
        if(zone==GardenZone.Academy)OpenDoctorPanel();else UpdateUi();
    }

    private void FillMedicalChart(TamagochiMedicalChart chart,PetState state)
    {
        chartHeader.Text=$"MEDICAL CHART · {chart.Name}";
        chartIdentity.Text=$"Name: {chart.Name}\nLife stage: {chart.LifeStage}\nEvolution type: {chart.EvolutionType}\nAlignment: {chart.Alignment}\nHealth: {chart.HealthNote}";
        chartIdentity.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        foreach(var child in chartAbilities.GetChildren()){chartAbilities.RemoveChild(child);child.QueueFree();}
        void Cell(string text,int size=16,int width=90)
        {var l=new Label{Text=text,CustomMinimumSize=new(width,30)};l.AddThemeFontSizeOverride("font_size",size);l.AddThemeColorOverride("font_color",GardenArt.Ink);chartAbilities.AddChild(l);}
        foreach(var head in new[]{"Ability","Level","Points","Level progress","Grade"})Cell(head,15,head=="Level progress" ? 200 : 90);
        foreach(var a in chart.Abilities)
        {
            Cell(a.Name);Cell($"Lv {a.Level}");Cell(a.Points.ToString());
            static StyleBoxFlat Paper(string colour){var box=new StyleBoxFlat{BgColor=new(colour)};box.SetCornerRadiusAll(6);return box;}
            var bar=new ProgressBar{MinValue=0,MaxValue=100,Value=a.Progress,CustomMinimumSize=new(200,24),ShowPercentage=true,Name="Progress_"+a.Name};bar.AddThemeStyleboxOverride("background",Paper("cfdccb"));bar.AddThemeStyleboxOverride("fill",Paper("7fb58a"));bar.AddThemeColorOverride("font_color",new("24433f"));
            chartAbilities.AddChild(bar);
            Cell(a.GradeLetter,18);
        }
        var traits=chart.Traits.Count==0 ? "  none marked (all scales within ±40)" : string.Join("\n",chart.Traits.Select(t=>$"  • {t.Label} ({t.Scale} {t.Value:+0;-0;0})"));
        var health=TamagochiHealth.Ensure(state);
        string last=health.LastIllness is {} lastId ? $"{TamagochiIllnessCatalog.Find(lastId)?.Title ?? lastId} — {health.LastOutcome switch{TamagochiHealthOutcome.Treated=>"treated by the doctor",TamagochiHealthOutcome.Recovered=>"got well on its own",_=>"cleared"}}" : "none on record";
        chartPersonality.Text=$"Character\n  {chart.Character}\n\nMarked traits\n{traits}\n\nFavourite fruit: {chart.FavoriteFruit}\nAge: {chart.Age}\nReincarnations: {chart.Reincarnations}\n\n"+
            $"Current diagnosis: {chart.Diagnosis}\nStatus: {chart.HealthNote}\nLast illness: {last}\nExaminations: {health.Examinations}";
        var lines=new System.Collections.Generic.List<string>
        {
            $"Tamagochi Race: {chart.RaceWins} won · {chart.RaceLosses} not won",
            $"Tamagochi Karate: {chart.KarateWins} tournaments won · {chart.KarateLosses} lost · {chart.KarateBoutWins} bouts won",
            $"Karate rank: {chart.KarateRank}",
            "",
            "Medals: "+(chart.Medals.Count==0 ? "none yet" : ""),
        };
        lines.AddRange(chart.Medals.Select(m=>"  • "+m));
        lines.Add("Cups: "+(chart.Cups.Count==0 ? "none yet" : string.Join(", ",chart.Cups)));
        lines.Add("");
        lines.Add("Competitions entered: "+(chart.Records.Count==0 ? "none yet" : ""));
        foreach(var r in chart.Records)
            lines.Add(r.Mode=="Karate" ? $"  • {r.Title}: {r.Entries} entered, {r.Wins} won, {r.Losses} lost, best {r.BestBouts} bouts in a row"
                : $"  • {r.Title}: {r.Entries} entered, {r.Wins} won, best place {r.BestPlace}"+(r.BestSeconds>0 ? $", best time {r.BestSeconds:0.0} s" : ""));
        chartRecords.Text=string.Join("\n",lines);
        BuildChartPreview(state,chart.Color);
    }

    private void BuildChartPreview(PetState state,string color)
    {
        if(chartPreviewRoot!=null){chartPreview.RemoveChild(chartPreviewRoot);chartPreviewRoot.QueueFree();}
        chartPreviewRoot=new Node3D();chartPreview.AddChild(chartPreviewRoot);chartState=state;
        chartPreviewRoot.AddChild(new WorldEnvironment{Environment=new Godot.Environment{BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new("e4efe2"),
            AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightEnergy=.8f,AmbientLightColor=Colors.White}});
        chartPreviewRoot.AddChild(new DirectionalLight3D{RotationDegrees=new(-35,-25,0),LightEnergy=.7f});
        chartPreviewArt=GardenEgg.BuildTamagochiArt(chartPreviewRoot,state,color);
        var cam=new Camera3D{Position=new(.5f,.36f,.85f),Current=true};chartPreviewRoot.AddChild(cam);cam.LookAt(new Vector3(0,.24f,0));
    }
    private void StepChartPreview()
    {
        if(!chartPanel.Visible || chartPreviewArt==null || chartState==null)return;
        ImportedTamagochi.ApplyDevelopment(chartPreviewArt,chartState);
        ImportedTamagochi.MovePose(chartPreviewArt,0,false,false,false,false,false,false);
    }

    // ---- Notices of the shared health record -----------------------------------------------------
    // An onset or a natural recovery (from any context's physiology step) is told to the player once.
    private void AnnounceHealthEvents()
    {
        void Read(PetState? state)
        {
            if(state?.Physiology.HealthEvent is not {} e)return;
            state.Physiology.HealthEvent=null;
            var kind=TamagochiIllnessCatalog.Find(e.Illness);
            Notify(e.Kind=="onset" ? $"{state.Name} seems unwell ({kind?.Title.ToLowerInvariant()}). The doctor at the Tamagochi Academy can help."
                : $"{state.Name} got over the {kind?.Title.ToLowerInvariant() ?? "illness"}.",6);
        }
        Read(pet);
        foreach(var egg in pet.GardenEggs)Read(egg.Tamagochi);
    }
}
