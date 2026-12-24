using Godot;
using System;
using System.Linq;

namespace Mori;

// G.3B: the Health Center in the Chao Academy's west room. The illness rules and the saved record are
// ChaoHealth / PetState.Health; the chart's data is ChaoMedicalChart. This part only presents them:
// the doctor (an academy character, never a Chao of the garden), the doctor's panel (See the Doctor,
// Medical Chart), the examination scene and the chart window. The examined Chao stays in the player's
// arms the whole time: its carry contract, its single physiology step per frame (the held branch) and
// its home are untouched, and no second body is ever built for it.
public partial class GardenGame
{
    private Panel doctorPanel=null!;
    private Label doctorMessage=null!;
    private Button doctorSee=null!, doctorChart=null!;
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
    internal const string DoctorName="Dr. Sana";

    // One visit: the Chao by its stable id and its own PetState (never an index or a copy).
    private sealed class DoctorVisit
    {
        internal required string ChaoId;
        internal required PetState State;
        internal required ChaoInteractionLayer Layer;
        internal float Time;
        internal ChaoDiagnosis? Diagnosis;
        internal bool Treated;
        internal string Result="";
    }
    // Scene timing of the visit (seconds).
    private const float ExamApproach=1.1f, ExamDiagnose=3.3f, ExamTreatStart=4.3f, ExamCure=5.6f, ExamTreatEnd=6.4f, ExamWalkBack=1.1f;

    private bool HealthUiBlocking=>doctorPanel.Visible || chartPanel.Visible || doctorVisit!=null;
    private bool NearDoctor=>zone==GardenZone.Academy && (FlatDistance(player.Position,AcademyArt.ExamSpot)<1.0f || FlatDistance(player.Position,AcademyArt.DoctorSpot)<1.35f);
    internal bool Examining=>doctorVisit!=null;

    private void BuildHealthCenterUi(Control ui)
    {
        doctorPanel=Panel(ui,new(330,150,620,380),new Color(.95f,.97f,.94f,.97f));doctorPanel.Hide();
        doctorPanel.MouseFilter=Control.MouseFilterEnum.Stop;
        Text(doctorPanel,"CHAO ACADEMY · HEALTH CENTER",22,new(22,14,560,34),GardenArt.Ink);
        doctorMessage=Text(doctorPanel,"",17,new(24,62,572,220),GardenArt.Ink);doctorMessage.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        Button Add(string text,int x,int width,Action pressed)
        {var b=new Button{Text=text,Position=new(x,300),Size=new(width,44)};doctorPanel.AddChild(b);b.Pressed+=pressed;return b;}
        doctorSee=Add("See the Doctor",24,200,()=>StartDoctorVisit());
        doctorChart=Add("Medical Chart",236,200,()=>OpenMedicalChart());
        Add("Exit",448,148,CloseDoctorPanel);

        chartPanel=Panel(ui,new(150,40,980,640),new Color(.98f,.96f,.9f,.98f));chartPanel.Hide();
        chartPanel.MouseFilter=Control.MouseFilterEnum.Stop;
        chartHeader=Text(chartPanel,"MEDICAL CHART",23,new(22,12,700,34),GardenArt.Ink);
        var close=new Button{Text="Close",Position=new(836,12),Size=new(120,38)};chartPanel.AddChild(close);close.Pressed+=CloseMedicalChart;
        chartTabs=new TabContainer{Position=new(18,58),Size=new(944,566)};chartPanel.AddChild(chartTabs);
        // Stats: the Chao's own look, its identity and the five abilities from the shared statistics.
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
        doctorMessage.Text=heldChao?.State is {} held
            ? $"{DoctorName}: Hello! Is {held.Name} feeling unwell? I can examine {held.Name} or show the medical chart."
            : $"{DoctorName}: Hello! Bring a Chao in your arms and I will examine it.";
        doctorSee.Disabled=doctorChart.Disabled=heldChao?.State==null;
        doctorPanel.Show();
        Face(AcademyArt.DoctorSpot);
    }
    private void CloseDoctorPanel(){doctorPanel.Hide();UpdateUi();}

    // Why this carried Chao cannot be examined now (null: it can).
    private string? DoctorProblem()
    {
        if(heldChao is not {State:{} state} || HeldChaoId is not {} id)return "Carry a Chao to the doctor first.";
        if(ChaoAcademy.AtSchool(pet,id))return $"{state.Name} is in class and cannot leave before the lesson ends.";
        if(!state.CanAct)return $"{state.Name} cannot be examined right now.";
        if(doctorVisit!=null)return "The doctor is already examining a Chao.";
        return null;
    }

    private bool StartDoctorVisit()
    {
        if(DoctorProblem() is {} problem){doctorMessage.Text=problem;return false;}
        var layer=heldChao!;var state=layer.State!;
        doctorVisit=new(){ChaoId=HeldChaoId!,State=state,Layer=layer};
        doctorPanel.Hide();
        // The player presents the Chao from the exam mat, facing the doctor.
        player.Position=new(AcademyArt.ExamSpot.X,player.Position.Y,AcademyArt.ExamSpot.Z);player.ResetPhysicsInterpolation();
        Face(AcademyArt.ExamVisit);
        examCamera=new Camera3D{Name="ExamCamera",Fov=60};world.AddChild(examCamera);
        examCamera.LookAtFromPosition(AcademyArt.ExamEye,AcademyArt.ExamTarget,Vector3.Up);examCamera.MakeCurrent();
        ShowExamSigns(false); // the close exam view shows the Chao, not its name sign or the floor label
        Notify($"{DoctorName} examines {state.Name}. Escape: stop the examination.",4);
        return true;
    }

    // The examination, one active frame at a time (only in the academy, paused with the game).
    private void StepDoctorVisit(float dt)
    {
        if(doctorVisit is not {} visit)return;
        // The Chao must still be the one in the arms (it is: hands and movement are locked).
        if(!ReferenceEquals(heldChao,visit.Layer) || !ReferenceEquals(visit.Layer.State,visit.State)){CancelDoctorVisit("The Chao left the examination.");return;}
        visit.Time+=dt;float t=visit.Time;
        var doctor=world.GetNodeOrNull<Node3D>("AcademyClass/Doctor");
        var art=doctor?.GetNodeOrNull<Node3D>("DoctorArt");
        var chaoArt=visit.Layer.Art;
        Vector3 chao=visit.Layer.Body.Position+Vector3.Up*.25f;
        bool ill=visit.Diagnosis is {Healthy:false};
        float end=ill ? ExamTreatEnd : ExamDiagnose+1.3f;
        if(doctor!=null && art!=null)
        {
            // Walk to the patient, examine with the stethoscope, treat, walk back.
            float k=t<ExamApproach ? t/ExamApproach : t<end ? 1 : 1-Mathf.Clamp((t-end)/ExamWalkBack,0,1);
            doctor.Position=AcademyArt.DoctorSpot.Lerp(AcademyArt.ExamVisit,Mathf.SmoothStep(0,1,k));
            bool walking=t<ExamApproach || t>end;
            if(walking)ImportedChao.MovePose(art,t*6,true,false,false,false,false,false);
            else if(t<ExamDiagnose)ImportedChao.IdeaPose(art,.7f+.3f*Mathf.Sin(t*5));
            else ImportedChao.MovePose(art,0,false,false,false,false,false,false);
            ImportedChao.Attend(art,this,chao,3,.3f);
            if(doctor.GetNodeOrNull<Node3D>("Stethoscope") is {} scope)scope.Visible=t>=ExamApproach && t<ExamDiagnose;
            if(doctor.GetNodeOrNull<Node3D>("Spoon") is {} spoon)
            {
                spoon.Visible=ill && t>=ExamTreatStart && t<ExamTreatEnd;
                float reach=Mathf.Clamp((t-ExamTreatStart)/(ExamCure-ExamTreatStart),0,1);
                spoon.GlobalPosition=(doctor.GlobalPosition+new Vector3(0,.32f,-.2f)).Lerp(chao+Vector3.Up*.05f,Mathf.SmoothStep(0,1,reach));
            }
        }
        // The patient: curious while listened to; its illness's face while it is diagnosed; happy once treated.
        if(t>=ExamApproach && t<ExamDiagnose)ImportedChao.Express(chaoArt,this,ChaoExpression.Curious,.3f,.6f);
        if(visit.Diagnosis==null && t>=ExamDiagnose)
        {
            visit.Diagnosis=ChaoHealth.Diagnose(visit.State);
            Notify($"{DoctorName}: {visit.Diagnosis.Text}",5);
        }
        if(ill && t<ExamCure)ImportedChao.Express(chaoArt,this,ChaoExpression.Sad,.3f,.6f);
        if(ill && !visit.Treated && t>=ExamCure)
        {
            var kind=ChaoIllnessCatalog.Find(visit.Diagnosis!.Illness);
            visit.Treated=ChaoHealth.Cure(visit.State);
            visit.Result=$"{visit.State.Name} had {kind?.Title.ToLowerInvariant() ?? "an illness"}. Treated with {kind?.Treatment.TrimEnd('.').ToLowerInvariant() ?? "medicine"}. All better now!";
            Notify($"{DoctorName}: {visit.Result}",5);
        }
        if(visit.Treated || visit.Diagnosis is {Healthy:true})ImportedChao.Express(chaoArt,this,ChaoExpression.Happy,.3f,.8f);
        if(t>=end+ExamWalkBack)FinishDoctorVisit();
    }

    private void FinishDoctorVisit()
    {
        if(doctorVisit is not {} visit)return;
        string text=visit.Diagnosis is {Healthy:true} healthy ? $"{DoctorName}: {healthy.Text}" : visit.Treated ? $"{DoctorName}: {visit.Result}" : "The examination ended.";
        EndDoctorVisit();
        Save();
        doctorMessage.Text=text;
        doctorSee.Disabled=doctorChart.Disabled=heldChao?.State==null;
        doctorPanel.Show();
    }

    // Stopped early (Escape, a lost Chao): nothing is applied that was not finished; the Chao stays in the arms.
    private void CancelDoctorVisit(string reason)
    {
        if(doctorVisit is not {} visit)return;
        bool treated=visit.Treated;
        EndDoctorVisit();
        if(treated)Save();
        doctorMessage.Text=reason+(treated ? "" : $" {visit.State.Name} was not treated.");
        doctorSee.Disabled=doctorChart.Disabled=heldChao?.State==null;
        doctorPanel.Show();
    }

    private void ShowExamSigns(bool visible)
    {
        if(world.FindChild("ExamSpotLabel",true,false) is Node3D label)label.Visible=visible;
        foreach(var egg in GardenResidents.Where(IsInstanceValid))egg.ShowNameSign(visible);
        if(mainName.GetParent() is ProximitySign sign){sign.Suppressed=!visible;if(!visible)sign.Visible=false;}
    }

    private void EndDoctorVisit()
    {
        var visit=doctorVisit;doctorVisit=null;
        if(visit!=null)ImportedChao.ClearExpression(visit.Layer.Art,this);
        if(world.GetNodeOrNull<Node3D>("AcademyClass/Doctor") is {} doctor)
        {
            doctor.Position=AcademyArt.DoctorSpot;
            foreach(string prop in new[]{"Stethoscope","Spoon"})if(doctor.GetNodeOrNull<Node3D>(prop) is {} node)node.Visible=false;
        }
        if(examCamera!=null && IsInstanceValid(examCamera))examCamera.QueueFree();
        examCamera=null;camera.MakeCurrent();
        ShowExamSigns(true);
        UpdateUi();
    }

    // The doctor in the office: an academy character built once with the class (never in a roster).
    private void BuildDoctor(Node3D root)
    {
        var doctor=new Node3D{Name="Doctor",Position=AcademyArt.DoctorSpot,Rotation=new(0,Mathf.Pi,0)};root.AddChild(doctor);
        var art=ImportedChao.Build(doctor,"tide");art.Name="DoctorArt";
        // A white cap with a red cross, a stethoscope and a spoon of medicine (shown in the scene).
        var cap=GardenArt.Cylinder(doctor,new(0,.56f,0),.1f,.06f,new("f6f2ea"));cap.Name="Cap";
        GardenArt.Shape(doctor,new BoxMesh(),new(0,.565f,-.1f),new(.07f,.02f,.012f),new("d9534f"));
        GardenArt.Shape(doctor,new BoxMesh(),new(0,.565f,-.1f),new(.02f,.07f,.012f),new("d9534f"));
        var scope=new Node3D{Name="Stethoscope",Position=new(0,.3f,-.22f),Visible=false};doctor.AddChild(scope);
        GardenArt.Shape(scope,new TorusMesh{InnerRadius=.05f,OuterRadius=.065f},Vector3.Zero,Vector3.One,new("5f6f9e")).RotationDegrees=new(90,0,0);
        GardenArt.Shape(scope,new SphereMesh{Radius=.03f,Height=.04f},new(0,-.07f,-.02f),Vector3.One,new("c9ced6"));
        var spoon=new Node3D{Name="Spoon",Visible=false};doctor.AddChild(spoon);
        GardenArt.Shape(spoon,new BoxMesh(),new(0,0,.07f),new(.02f,.01f,.14f),new("c9ced6"));
        GardenArt.Shape(spoon,new SphereMesh{Radius=.03f,Height=.025f},Vector3.Zero,Vector3.One,new("e9c46a"));
        ClassLabel(doctor,DoctorName,new(0,.82f,0),new Color("d7f0c8"));
    }

    // ---- The medical chart ----------------------------------------------------------------------
    private void OpenMedicalChart()
    {
        if(heldChao?.State is not {} state || HeldChaoId is not {} id){doctorMessage.Text="Carry a Chao to see its medical chart.";return;}
        string color=id=="main" ? "Default" : pet.GardenEggs.FirstOrDefault(e=>e.Id==id)?.Color ?? "Default";
        var chart=ChaoMedicalChart.Build(id,color,state);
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

    private void FillMedicalChart(ChaoMedicalChart chart,PetState state)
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
            var bar=new ProgressBar{MinValue=0,MaxValue=100,Value=a.Progress,CustomMinimumSize=new(200,24),ShowPercentage=true,Name="Progress_"+a.Name};
            chartAbilities.AddChild(bar);
            Cell(a.GradeLetter,18);
        }
        var traits=chart.Traits.Count==0 ? "  none marked (all scales within ±40)" : string.Join("\n",chart.Traits.Select(t=>$"  • {t.Label} ({t.Scale} {t.Value:+0;-0;0})"));
        var health=ChaoHealth.Ensure(state);
        string last=health.LastIllness is {} lastId ? $"{ChaoIllnessCatalog.Find(lastId)?.Title ?? lastId} — {health.LastOutcome switch{ChaoHealthOutcome.Treated=>"treated by the doctor",ChaoHealthOutcome.Recovered=>"got well on its own",_=>"cleared"}}" : "none on record";
        chartPersonality.Text=$"Character\n  {chart.Character}\n\nMarked traits\n{traits}\n\nFavourite fruit: {chart.FavoriteFruit}\nAge: {chart.Age}\nReincarnations: {chart.Reincarnations}\n\n"+
            $"Current diagnosis: {chart.Diagnosis}\nStatus: {chart.HealthNote}\nLast illness: {last}\nExaminations: {health.Examinations}";
        var lines=new System.Collections.Generic.List<string>
        {
            $"Chao Race: {chart.RaceWins} won · {chart.RaceLosses} not won",
            $"Chao Karate: {chart.KarateWins} tournaments won · {chart.KarateLosses} lost · {chart.KarateBoutWins} bouts won",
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
        chartPreviewArt=GardenEgg.BuildChaoArt(chartPreviewRoot,state,color);
        var cam=new Camera3D{Position=new(.5f,.36f,.85f),Current=true};chartPreviewRoot.AddChild(cam);cam.LookAt(new Vector3(0,.24f,0));
    }
    private void StepChartPreview()
    {
        if(!chartPanel.Visible || chartPreviewArt==null || chartState==null)return;
        ImportedChao.ApplyDevelopment(chartPreviewArt,chartState);
        ImportedChao.MovePose(chartPreviewArt,0,false,false,false,false,false,false);
    }

    // ---- Notices of the shared health record -----------------------------------------------------
    // An onset or a natural recovery (from any context's physiology step) is told to the player once.
    private void AnnounceHealthEvents()
    {
        void Read(PetState? state)
        {
            if(state?.Physiology.HealthEvent is not {} e)return;
            state.Physiology.HealthEvent=null;
            var kind=ChaoIllnessCatalog.Find(e.Illness);
            Notify(e.Kind=="onset" ? $"{state.Name} seems unwell ({kind?.Title.ToLowerInvariant()}). The doctor at the Chao Academy can help."
                : $"{state.Name} got over the {kind?.Title.ToLowerInvariant() ?? "illness"}.",6);
        }
        Read(pet);
        foreach(var egg in pet.GardenEggs)Read(egg.Chao);
    }
}
