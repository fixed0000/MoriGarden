using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Godot;

namespace Mori;

// G.3B: the Health Center and the shared health record in the running game, on a copied profile
// (MORI_HEALTH_INPUT, an old save without health data): old saves load healthy; a controlled onset
// through the real physiology step; every illness's symptom in the garden for a young resident and the
// adult main Tamagochi; symptoms never overlap meals, sleep, toys or movement and stop at a cure; carrying a
// sick Tamagochi and travelling; the doctor (no roster member); an interrupted examination; diagnosis and
// treatment of all six illnesses; a healthy examination; no duplicate, no double physiology step, no
// orphan reservation; the medical chart against the game and the editor; health edited through the
// real editor bridge; save/reload; competition results; a pupil cannot leave through the doctor.
public partial class GardenGame
{
    private sealed class FixedHealthRandom(double onset,double kind,double duration) : ITamagochiHealthRandom
    {
        internal double Onset=onset;
        internal int Calls;
        public double Next(TamagochiHealthState health,long index,int salt){Calls++;return salt==0 ? Onset : salt==1 ? kind : duration;}
    }

    private bool healthCheckStarted;
    private async void RunHealthCenterChecks()
    {
        if(healthCheckStarted)return;healthCheckStarted=true;
        try
        {
            SetPhysicsProcess(false);string input=OS.GetEnvironment("MORI_HEALTH_INPUT");
            if(!File.Exists(input))throw new Exception("Explicit copied profile required (MORI_HEALTH_INPUT)");
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);int checks=0;
            var log=new System.Collections.Generic.List<string>();
            void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;log.Add(message);GD.Print("HEALTH_CHECK: "+message);}
            var raw=JsonNode.Parse(File.ReadAllText(input))!.AsObject();
            pet=SaveStore.Load(input,out _);mainActivity=null;carrying=sleeping=false;petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
            friend.Visible=true;friend.Position=new(2,0,3);friendArt.QueueFree();friendArt=BuildLifeArt();
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var residents=pet.GardenEggs.Where(e=>e.Hatched && e.Tamagochi is {CanAct:true}).OrderBy(e=>e.Id,StringComparer.Ordinal).ToArray();
            if(residents.Length<2 || !pet.CanAct)throw new Exception("The copied profile needs Mori and two hatched residents");
            var a=residents[0];var b=residents[1];
            foreach(var s in residents.Select(r=>r.Tamagochi!).Append(pet)){s.Energy=90;s.Fullness=90;s.Joy=70;s.Fun=80;}
            async System.Threading.Tasks.Task Shot(string name)
            {
                if(DisplayServer.GetName()=="headless")return;
                for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,name+".png"));
            }
            void View(Vector3 eye,Vector3 target){cameraRig.Follow(player.Position,0,true);camera.GlobalPosition=eye;camera.LookAt(target);}
            GardenEgg Node(GardenEggState record)=>GardenResidents.Single(e=>e.Data.Id==record.Id);
            PetState A()=>TamagochiAcademy.Resolve(pet,a.Id)!;PetState B()=>TamagochiAcademy.Resolve(pet,b.Id)!;
            // One frame of the garden as _PhysicsProcess runs it: the toys' own clocks and the ball/music
            // sessions included (a toy session ends by itself), then the residents and the main Tamagochi.
            void GardenFrame(float dt)
            {
                foreach(var toy in GardenToys)toy.Advance(dt);
                if(zone==GardenZone.Garden && musicGroup.Active)
                    musicGroup.Advance(dt,pet,BallParticipants(),Array.Empty<TamagochiIntroductions.Candidate>(),GardenToys,PauseForSocial,allowStart:false);
                if(zone==GardenZone.Garden && (ballGame.Active || GardenToys.Any(t=>t.IsBeachBall && t.PlayActor!=null)))
                    ballGame.Advance(dt,pet,BallParticipants(),BallInviteCandidates(),GardenToys,PauseForSocial,socialReactions.Policy);
                UpdateEggs(dt);StepMainTamagochi(dt);AdvanceAcademyFrame(dt);
            }
            void AcademyFrames(float seconds,float dt=.05f){for(float t=0;t<seconds-1e-4f;t+=dt){UpdateEggs(dt);StepMainTamagochi(dt);AdvanceAcademyFrame(dt);}}

            // ---- 1. Old save: no health data; everyone loads healthy, nothing else changes ----
            Check(!raw.ContainsKey("Health") && raw["GardenEggs"]!.AsArray().All(e=>e?["Tamagochi"]?.AsObject().ContainsKey("Health")!=true),"the copied profile is an old save without health data");
            Check(residents.Select(r=>r.Tamagochi!).Append(pet).All(s=>s.Health is {Ill:false,Version:1} h && h.Seed!=0),"an old save loads with every Tamagochi healthy and a stable health seed");
            var rawStats=raw["Statistics"]?.ToJsonString();
            Check(rawStats==null || JsonNode.DeepEquals(JsonNode.Parse(rawStats),JsonSerializer.SerializeToNode(pet.Statistics)),"loading the old save keeps the main Tamagochi's statistics as saved");
            Check(Math.Abs(pet.AgeSeconds-(raw["AgeSeconds"]?.GetValue<double>() ?? pet.AgeSeconds))<1e-6 && pet.Name==raw["Name"]!.GetValue<string>(),"age and name unchanged by the health migration");
            var statsBefore=residents.Select(r=>JsonSerializer.Serialize(r.Tamagochi!.Statistics)).Append(JsonSerializer.Serialize(pet.Statistics)).ToArray();

            // ---- 2. Frame-rate independence in the game's own physiology step ----
            long ChecksAt(float dt)
            {
                var clone=JsonSerializer.Deserialize<PetState>(JsonSerializer.Serialize(pet))!;clone.Validate();var ctx=new TamagochiSimulationContext("check: fps",TamagochiRestContext.Garden);
                int frames=(int)Math.Round(1810/dt);for(int i=0;i<frames;i++){ctx.BeginStep();clone.Physiology.Step(ctx,dt);}
                return clone.Health!.Checks-pet.Health!.Checks;
            }
            long at30=ChecksAt(1/30f),at60=ChecksAt(1/60f),at144=ChecksAt(1/144f);
            Check(at30==6 && at60==6 && at144==6,$"30, 60 and 144 FPS make the same 6 onset checks in 30 active minutes (+10 s; {at30}/{at60}/{at144})");

            // ---- 3. A controlled onset through the real garden physiology step ----
            var stateA=A();var forced=new FixedHealthRandom(0,(0+.5)/6,.5);stateA.Physiology.HealthRandom=forced;
            stateA.Health!.NextCheckAt=stateA.Health.ActiveSeconds+.5;
            for(int i=0;i<30 && !stateA.Health.Ill;i++)GardenFrame(.05f);
            Check(stateA.Health.Illness==TamagochiIllnessCatalog.Cough && forced.Calls==3,"a controlled roll at the next check makes the resident ill (cough) through its own physiology step");
            Check(toast.Text.Contains("seems unwell") && toast.Text.Contains(stateA.Name),"the player is told the Tamagochi seems unwell");
            stateA.Physiology.HealthRandom=null;
            Check(stateA.Fullness>80 && stateA.Energy>80,"falling ill changes no need by itself");

            // ---- 4. Every illness's symptom in the garden (young resident, adult main Tamagochi) ----
            TamagochiSymptomPlayer SymptomOf(TamagochiInteractionLayer layer)=>layer==MainLayer ? moriAutonomy.Symptom : layer.Autonomy.Symptom;
            async System.Threading.Tasks.Task<bool> ShowSymptom(TamagochiInteractionLayer layer,PetState state,string kind,string? shot)
            {
                // The scene check steps frames itself (a toy's own _Process clock does not run here), so a
                // toy session in progress is ended the way a pick-up ends it: the gesture needs free time.
                layer.YieldBody("health check: free time");
                TamagochiHealth.Infect(state,kind,3600);state.Health!.NextSymptomAt=state.Health.ActiveSeconds;
                var player=SymptomOf(layer);bool seen=false,poseOk=false,hosted=false;
                var busy=new System.Collections.Generic.Dictionary<string,int>();
                for(float t=0;t<150 && !seen;t+=.05f)
                {
                    GardenFrame(.05f);
                    string why=$"{(layer.Art as ImportedTamagochi)?.PoseKind}/{AdapterFor(layer.Body).Coordinator.Lifecycle?.Current?.Type ?? "-"}/{AdapterFor(layer.Body).Coordinator.Lifecycle?.Current?.ExecutionPhase}/due:{TamagochiHealth.SymptomDue(state)}/asleep:{layer.Asleep}/int:{layer.Autonomy.Interests.Busy}";
                    busy.TryGetValue(why,out var seenCount);busy[why]=seenCount+1;
                    if(player.Playing==kind && player.Elapsed>=player.Length*.45f)
                    {
                        seen=true;
                        poseOk=layer.Art is not ImportedTamagochi model || model.PoseKind==TamagochiPoseKind.Interaction;
                        hosted=AdapterFor(layer.Body).Coordinator.Lifecycle?.Current is not {Type:"Wander" or "Leisure route"} walk || walk.ExecutionPhase.StartsWith("Symptom: ");
                    }
                }
                if(seen && shot!=null){View(layer.Body.Position+new Vector3(1.0f,.75f,1.3f),layer.Body.Position+Vector3.Up*.25f);await Shot(shot);}
                bool showing=state.Health.ShowingSymptom==kind;
                // A cure mid-gesture: the gesture ends on the next frame, nothing stays animated.
                TamagochiHealth.Cure(state);
                // The frame right after the cure releases the gesture (a later frame may pose the body for a new action).
                GardenFrame(.05f);
                bool released=layer.Art is not ImportedTamagochi m || m.PoseKind!=TamagochiPoseKind.Interaction;
                for(int i=0;i<2;i++)GardenFrame(.05f);
                bool stopped=!player.Active && state.Health.ShowingSymptom==null && released && player.LastEnd=="illness ended";
                if(!seen)GD.Print("HEALTH_BUSY_DEBUG "+string.Join(" | ",busy.OrderByDescending(p=>p.Value).Take(8).Select(p=>p.Key+"="+p.Value)));
                if(!(seen && poseOk && hosted && showing && stopped))GD.Print($"HEALTH_SYMPTOM_DEBUG {kind} seen={seen} pose={poseOk} hosted={hosted} showing={showing} stopped={stopped} active={player.Active} playing={player.Playing} shown={player.Shown} cancelled={player.Cancelled} last={player.LastEnd} "+
                    $"due={TamagochiHealth.SymptomDue(state)} action={AdapterFor(layer.Body).Coordinator.Lifecycle?.Current?.Type} pose={(layer.Art as ImportedTamagochi)?.PoseKind} asleep={layer.Asleep} interests={layer.Autonomy.Interests.Busy}");
                Check(seen && poseOk && hosted && showing && stopped,$"{TamagochiIllnessCatalog.Find(kind)!.Title}: the {(state==pet ? "adult main Tamagochi" : "young resident")} shows its symptom gesture in free time, and a cure stops it at once");
                state.Health.ProtectedUntil=0;
                return seen;
            }
            var nodeA=Node(a);
            foreach(var kind in TamagochiIllnessCatalog.All)await ShowSymptom(nodeA.Layer,A(),kind.Id,"health-symptom-"+kind.Id);
            foreach(var kind in new[]{TamagochiIllnessCatalog.Hiccups,TamagochiIllnessCatalog.Cold})await ShowSymptom(MainLayer,pet,kind,null);
            Check(A().Fullness>0 && JsonSerializer.Serialize(A().Statistics)==statsBefore[0],"symptoms and cures leave the resident's abilities unchanged");

            // ---- 5. Symptoms with meals, toys, movement and sleep ----
            var sick=A();TamagochiHealth.Infect(sick,TamagochiIllnessCatalog.StomachAche,7200);sick.Health!.NextSymptomAt=sick.Health.ActiveSeconds;
            sick.Fullness=18;sick.Fun=12;sick.Energy=70;
            int shown0=SymptomOf(nodeA.Layer).Shown,violations=0;float fullnessMin=sick.Fullness,fullnessMax=0;bool played=false;string firstViolation="none";
            for(float t=0;t<360;t+=.05f)
            {
                GardenFrame(.05f);
                var sp=SymptomOf(nodeA.Layer);var ex=nodeA.Layer.Autonomy;
                if(sp.Active && (ex.Interests.Busy || ex.IsAsleep(sick) || nodeA.Layer.Motion.Airborne || nodeA.Layer.Motion.IsSwimmingAt(nodeA) || nodeA.Layer.Held ||
                    LiveGardenToys().Any(toy=>toy.PlayActor==nodeA) || AdapterFor(nodeA).Coordinator.Lifecycle?.Current is {Type: not ("Wander" or "Leisure route"),Outcome:null}) && violations++==0)
                    firstViolation=$"t={t:0.00} busy={ex.Interests.Busy} asleep={ex.IsAsleep(sick)} air={nodeA.Layer.Motion.Airborne} swim={nodeA.Layer.Motion.IsSwimmingAt(nodeA)} held={nodeA.Layer.Held} toy={LiveGardenToys().Any(toy=>toy.PlayActor==nodeA)} action={AdapterFor(nodeA).Coordinator.Lifecycle?.Current?.Type}";
                fullnessMax=Math.Max(fullnessMax,sick.Fullness);played|=LiveGardenToys().Any(toy=>toy.PlayActor==nodeA);
            }
            int shownLive=SymptomOf(nodeA.Layer).Shown-shown0;
            Check(violations==0 && shownLive>=3,$"over 6 minutes a sick Tamagochi shows its symptom {shownLive} times, never during a meal, play, sleep, flight, swim or another action"+(violations>0 ? $" (violations {violations}, first: {firstViolation})" : ""));
            Check(fullnessMax>fullnessMin+5,"the sick Tamagochi still eats when hungry (Fullness rose)");
            GD.Print($"HEALTH_CHECK_INFO played={played} fullness {fullnessMin:0}->{fullnessMax:0}");
            nodeA.Layer.YieldBody("health check: bedtime");SymptomOf(nodeA.Layer).Cancel(nodeA.Layer.Art,"bedtime");
            nodeA.Layer.Autonomy.FallAsleep(sick);sick.Energy=8;sick.Health.NextSymptomAt=sick.Health.ActiveSeconds;
            // Asleep: no gesture starts, and the Tamagochi wakes only the way it always does (rested), never early.
            int sleepSymptoms=0,earlyWake=0;float slept=0,wakeEnergy=-1;
            for(float t=0;t<45;t+=.05f)
            {
                bool wasAsleep=nodeA.Layer.Autonomy.IsAsleep(sick);int before=SymptomOf(nodeA.Layer).Shown;
                GardenFrame(.05f);
                if(!wasAsleep)continue;
                if(SymptomOf(nodeA.Layer).Shown>before)sleepSymptoms++;
                if(nodeA.Layer.Autonomy.IsAsleep(sick))slept+=.05f;
                else if(wakeEnergy<0){wakeEnergy=sick.Energy;if(sick.Energy<60)earlyWake++;}
            }
            GD.Print($"HEALTH_CHECK_INFO slept {slept:0.0}s woke at energy {wakeEnergy:0}");
            Check(slept>=5 && sleepSymptoms==0 && earlyWake==0,"a sleeping sick Tamagochi is not woken by symptoms and shows none while asleep");
            nodeA.Layer.Autonomy.Rest.Wake(sick);sick.Energy=90;sick.Fullness=90;sick.Fun=80;
            for(int i=0;i<60;i++)GardenFrame(.05f);

            // ---- 6. Carrying a sick Tamagochi (mid-gesture), travelling ----
            var spA=SymptomOf(nodeA.Layer);sick.Health.NextSymptomAt=sick.Health.ActiveSeconds;
            for(float t=0;t<120 && !spA.Active;t+=.05f)GardenFrame(.05f);
            bool wasActive=spA.Active;
            heldEgg=nodeA;nodeA.Layer.PickUp();pickingItem=false;pickupTime=PickupDuration;
            GardenFrame(.05f);
            Check(wasActive && !spA.Active && sick.Health.ShowingSymptom==null && sick.Health.Illness==TamagochiIllnessCatalog.StomachAche,"picking up a Tamagochi mid-symptom ends the gesture; the illness stays");
            var phys=sick.Physiology;long steps0=phys.Steps,dup0=phys.DuplicateRefusals;double clock0=sick.Health.ActiveSeconds;
            for(int i=0;i<40;i++)GardenFrame(.05f);
            Check(phys.Steps-steps0==40 && phys.DuplicateRefusals==dup0 && Math.Abs(sick.Health.ActiveSeconds-clock0-2)<1e-3,"in the arms physiology and the health clock advance exactly once per frame");
            // (Section 5 fed the resident for real: fruit raised its abilities. The visits are compared from here.)
            string statsBeforeVisits=JsonSerializer.Serialize(A().Statistics);
            var home=new Vector3(a.X,a.Y,a.Z);int records=pet.GardenEggs.Count;int rosterCount=ExpeditionRoster.Available(pet).Count;
            SwitchZone(GardenZone.Lobby);AcademyFrames(1);
            Check(heldEgg?.Data.Id==a.Id && A().Health!.Illness==TamagochiIllnessCatalog.StomachAche && A().Health!.ActiveSeconds>clock0+2.9,"on Garden Plaza the carried Tamagochi is still ill and its health clock keeps running");
            SwitchZone(GardenZone.Academy);AcademyFrames(.5f);
            Check(zone==GardenZone.Academy && heldEgg?.Data.Id==a.Id && A().Health!.Ill,"in the academy the Tamagochi is still ill in the arms");

            // ---- 7. The Health Center and the doctor ----
            UpdateAcademyScene(.1f);
            var doctor=world.GetNodeOrNull<Node3D>("AcademyClass/Doctor");
            Check(doctor!=null && doctor.GetNodeOrNull("DoctorArt")!=null && world.FindChild("HealthCenterSign",true,false)!=null,"the Health Center is open in the academy's west room with the doctor at the desk");
            Check(ExpeditionRoster.Available(pet).Count==rosterCount && pet.GardenEggs.Count==records && GardenResidents.Length==1,
                "the doctor is no Tamagochi of the garden: not in the Tamagochi list, the expedition or competition rosters, never a resident");
            player.Position=AcademyArt.ExamSpot+new Vector3(.2f,0,-.3f);
            Check(NearDoctor && AcademyHint().Contains(DoctorName) && AcademyHint().Contains(A().Name),"by the exam table the prompt offers the doctor for the carried Tamagochi");
            // G.4: the doctor stands on a raised step behind the table (not scaled up); the head mirror
            // sits on the doctor's head and the magnifier in its right paw.
            var doctorArt=doctor.GetNode<Node3D>("DoctorArt");var doctorHead=doctorArt.FindChild("HeadPivot",true,false) as Node3D;
            var mirror=doctorArt.FindChild("HeadMirror",true,false) as Node3D;var glassNode=doctor.GetNodeOrNull<Node3D>("Magnifier");
            Check(Mathf.IsEqualApprox(doctor.Position.Y,AcademyArt.DoctorStep) && doctor.Scale.IsEqualApprox(Vector3.One) &&
                  world.GetNodeOrNull<Node3D>("AcademyClass/Teacher/TeacherArt") is {} teacherArt && doctorArt.Scale.IsEqualApprox(teacherArt.Scale),
                "the doctor stands on its raised step behind the table at its normal size");
            Check(mirror!=null && doctorHead!=null && mirror.GetParent()==doctorHead,"the head mirror is attached to the doctor's head (it follows every head movement)");
            float headY=doctorHead!.GlobalPosition.Y;
            // The hands as they really are with the Tamagochi in them (this check steps no player frames: without this
            // the model would still stand in the pose it was built in).
            UpdatePickupPose(1f/60);
            float handY=HandPosition().Y;
            log.Add($"doctor head at {headY:0.00} m, player's hands at {handY:0.00} m, exam table top {AcademyArt.ExamTableTop:0.00} m");
            // A patient of the same size on the table has its head DoctorStep-ExamTableTop lower: the doctor looks slightly down at it.
            Check(AcademyArt.DoctorStep-AcademyArt.ExamTableTop is >.04f and <.2f && Math.Abs(headY-handY)<.12f,
                $"the doctor's head ({headY:0.00} m) is at the player's interaction level (hands {handY:0.00} m), a little above a patient on the table");
            Check(RefuseSetDownHere(),"the Tamagochi cannot be put on the floor in the office (it stays in the arms)");
            View(new Vector3(-5.9f,2.35f,-8.3f),new Vector3(-5.5f,.45f,-2.9f));await Shot("health-01-office");
            OpenDoctorPanel();
            Check(doctorPanel.Visible && !doctorHand.Disabled && doctorSee.Disabled && !doctorChart.Disabled && !doctorTalk.Disabled && doctorMessage.Text.Contains(A().Name),
                "the doctor's panel offers Hand Tamagochi Over and Medical Chart for the carried Tamagochi (Examine waits for the table)");

            // G.4: the Tamagochi is handed to the doctor and placed on the raised exam table.
            var carriedLayer=heldEgg!.Layer;var carriedState=A();
            Check(HandToDoctor() && heldTamagochi==null && heldEgg==null && doctorPatient is {Phase:HandoffPhase.ToStaff,TamagochiId:var pid} && pid==a.Id && carriedState.Carry.HeldBy(doctorPatient),
                "Hand Tamagochi Over gives the Tamagochi to the doctor: the player's hands are free, the doctor holds it (one carry contract)");
            AcademyFrames(1.2f);
            var onTable=doctorPatient!.Layer.Body.Position;
            Check(doctorPatient is {Phase:HandoffPhase.WithStaff,HeldByStaff:true} && ReferenceEquals(doctorPatient.Layer,carriedLayer) && onTable.DistanceTo(AcademyArt.ExamPatient)<.05f &&
                  GardenResidents.Length==1 && pet.GardenEggs.Count==records,
                $"the same Tamagochi sits on the raised exam table (y {onTable.Y:0.00}), one body, one record");
            Check(NearDoctor && AcademyHint().Contains("exam table") && RefuseSetDownHere()==false,"the prompt names the Tamagochi on the table; the player's hands are empty");
            doctorPanel.Hide();Notify("",0);
            View(AcademyArt.ExamTable+new Vector3(1.9f,1.35f,-1.6f),AcademyArt.ExamTable+new Vector3(0,.75f,.25f));await Shot("health-01b-on-the-table");

            // Interrupted examination: nothing applied, the Tamagochi stays on the table.
            Check(StartDoctorVisit() && Examining && examCamera!=null && examCamera.Current,"Examine starts the examination with the exam camera");
            AcademyFrames(1.6f);
            AcademyKey(Key.Escape);
            Check(!Examining && A().Health!.Ill && doctorPatient is {HeldByStaff:true} && camera.Current && doctor.Position.IsEqualApprox(AcademyArt.DoctorSpot) && doctorMessage.Text.Contains("not treated"),
                "Escape stops the examination: no treatment, the Tamagochi still on the table, the doctor in place, the camera restored");

            // Diagnosis and treatment of every illness; a second examination after each.
            int resBefore=Reservations.ActiveFor(a.Id);
            async System.Threading.Tasks.Task Examine(string? kind,string? shotExam,string? shotTreat)
            {
                var state=A();float energy=state.Energy,fullness=state.Fullness;string statsJson=JsonSerializer.Serialize(state.Statistics);long exams=state.Health!.Examinations;
                long frames=0;long physBefore=state.Physiology.Steps,dupBefore=state.Physiology.DuplicateRefusals;
                Check(StartDoctorVisit(),"the examination starts");
                bool examShot=false,treatShot=false;float lensAim=-1,lensLow=9,gripGap=0;
                for(float t=0;Examining && t<20;t+=.05f)
                {
                    UpdateEggs(.05f);StepMainTamagochi(.05f);AdvanceAcademyFrame(.05f);frames++;
                    if(doctorVisit is {Time:>1.4f and <2.8f} && glassNode!=null && doctorArt.FindChild("PaddleR",true,false) is Node3D rightPaw)
                    {
                        // The magnifier is in the paw, its lens faces the patient, never below the table top.
                        var toPatient=(doctorPatient!.Layer.Body.Position+Vector3.Up*.28f-glassNode.GlobalPosition).Normalized();
                        lensAim=Math.Max(lensAim,glassNode.GlobalBasis.Z.Normalized().Dot(toPatient));
                        lensLow=Math.Min(lensLow,glassNode.GlobalPosition.Y);
                        gripGap=Math.Max(gripGap,glassNode.GlobalPosition.DistanceTo(PawGrip(rightPaw)));
                    }
                    if(shotExam!=null && !examShot && doctorVisit?.Time>2.2f){examShot=true;await Shot(shotExam);}
                    if(shotTreat!=null && !treatShot && doctorVisit?.Time>ExamCure-.35f){treatShot=true;await Shot(shotTreat);}
                }
                var after=A();
                bool sameTamagochi=doctorPatient is {HeldByStaff:true} p && p.TamagochiId==a.Id && ReferenceEquals(p.State,state) && ReferenceEquals(after,state) && GardenResidents.Length==1 && pet.GardenEggs.Count==records;
                if(shotExam!=null)
                {
                    log.Add($"magnifier: lens aim {lensAim:0.00}, lowest {lensLow:0.00} m, grip gap {gripGap:0.000} m");
                    Check(lensAim>.85f && lensLow>AcademyArt.ExamTableTop+.05f && gripGap<.01f,"during the exam the magnifier stays in the doctor's paw, points at the patient and never dips into the table");
                }
                bool physOk=state.Physiology.Steps-physBefore==frames && state.Physiology.DuplicateRefusals==dupBefore;
                string title=kind==null ? "a healthy Tamagochi" : TamagochiIllnessCatalog.Find(kind)!.Title;
                Check(!Examining && sameTamagochi && physOk && state.Health.Examinations==exams+1 && JsonSerializer.Serialize(state.Statistics)==statsJson &&
                      state.Energy<=energy+.001f && state.Fullness<=fullness+.001f && Reservations.ActiveFor(a.Id)==resBefore,
                    $"examining {title}: the same Tamagochi on the table throughout, one physiology step per frame, stats unchanged, no need restored, no reservation");
                if(kind==null)Check(!state.Health.Ill && doctorMessage.Text.Contains("perfectly healthy"),"the doctor tells a healthy Tamagochi it is healthy");
                else Check(!state.Health.Ill && state.Health.LastIllness==kind && state.Health.LastOutcome==TamagochiHealthOutcome.Treated && doctorMessage.Text.Contains(TamagochiIllnessCatalog.Find(kind)!.Title.ToLowerInvariant()),
                    $"{title}: diagnosed and treated in one visit");
                doctorPanel.Hide();
            }
            TamagochiHealth.Ensure(A());
            await Examine(TamagochiIllnessCatalog.StomachAche,"health-02-examination","health-03-treatment");
            await Examine(null,null,null);
            foreach(var kind in TamagochiIllnessCatalog.All.Where(k=>k.Id!=TamagochiIllnessCatalog.StomachAche))
            {
                TamagochiHealth.Infect(A(),kind.Id,3000);
                await Examine(kind.Id,null,null);
                await Examine(null,null,null);
            }
            Check(JsonSerializer.Serialize(A().Statistics)==statsBeforeVisits && new Vector3(a.X,a.Y,a.Z)==home,"after all visits the Tamagochi's abilities and garden home are unchanged");
            Check(TakeBackFromDoctor() && heldEgg?.Data.Id==a.Id && ReferenceEquals(heldEgg.Layer,carriedLayer) && doctorPatient==null && carriedState.Carry.HeldBy(ImportedTamagochi.PlayerCarry),
                "Take Tamagochi Back returns the very same Tamagochi to the player's arms");
            // Leaving the office with the Tamagochi still on the table gives it back first (never left behind).
            Check(HandToDoctor(),"handed over again");AcademyFrames(1.2f);
            var officeSpot=player.Position;player.Position=AcademyArt.ClassDesk+new Vector3(.9f,0,-.6f);AcademyFrames(.1f);
            Check(doctorPatient==null && heldEgg?.Data.Id==a.Id && GardenResidents.Length==1,"walking out of the office takes the patient back into the arms");
            player.Position=officeSpot;

            // ---- 8. The medical chart: game, chart and editor agree ----
            OpenDoctorPanel();OpenMedicalChart();
            var chart=TamagochiMedicalChart.Build(a.Id,a.Color,A());
            Check(chartPanel.Visible && chartTabs.GetTabCount()==3 && chartTabs.GetTabTitle(0)=="Stats" && chartTabs.GetTabTitle(1)=="Personality & Health" && chartTabs.GetTabTitle(2)=="Records",
                "the medical chart has the tabs Stats, Personality & Health and Records");
            var labels=chartAbilities.GetChildren().OfType<Label>().Select(l=>l.Text).ToArray();
            Check(chart.Abilities.All(x=>x.Points==A().Stat(x.Name).Points && x.Level==A().Stat(x.Name).Level && x.Progress==A().Stat(x.Name).Progress && labels.Contains(x.Points.ToString()) && labels.Contains($"Lv {x.Level}") && labels.Contains(x.GradeLetter)) &&
                  chartAbilities.GetChildren().OfType<ProgressBar>().Count()==5,
                "Stats shows level, points, level progress and grade of the five abilities from the shared statistics");
            Check(chartIdentity.Text.Contains(A().Name) && chartIdentity.Text.Contains(A().LifeStage) && chartIdentity.Text.Contains("Alignment: Not implemented"),"Stats names the Tamagochi, its stage and type and marks alignment as not implemented");
            await Shot("health-04-chart-stats");
            chartTabs.CurrentTab=1;
            Check(chartPersonality.Text.Contains(chart.Character) && chartPersonality.Text.Contains("Favourite fruit: "+A().FavoriteFruit) && chartPersonality.Text.Contains("Reincarnations: 0 (reincarnation is not implemented yet)") &&
                  chartPersonality.Text.Contains("Current diagnosis: Healthy") && chartPersonality.Text.Contains("treated by the doctor"),
                "Personality & Health shows the character from the real traits, the favourite fruit, age, reincarnations (marked) and the diagnosis");
            await Shot("health-05-chart-personality");
            CloseMedicalChart();

            // ---- 9. Competition results stay the saved ones (a sick Tamagochi may still compete) ----
            var athlete=B();TamagochiHealth.Infect(athlete,TamagochiIllnessCatalog.Cold,3000);
            string race="race-crab-pool-1",karate="karate-beginner";
            var ticket=pet.Stadium.Begin(b.Id,race);var racePrize=SportsRewards.Apply(pet,new SportsOutcome(ticket,b.Id,race,1,38.5f));
            ticket=pet.Stadium.Begin(b.Id,karate);var karatePrize=SportsRewards.Apply(pet,new SportsOutcome(ticket,b.Id,karate,1,0,BoutWins:5));
            ticket=pet.Stadium.Begin(b.Id,race);SportsRewards.Apply(pet,new SportsOutcome(ticket,b.Id,race,3,44f));
            athlete=B();
            Check(racePrize!=null && karatePrize!=null && athlete.Athletics.Results[race].Entries==2 && athlete.Athletics.Results[race].Wins==1 && athlete.Athletics.Results[karate].Wins==1 &&
                  athlete.Health!.Illness==TamagochiIllnessCatalog.Cold,"a sick Tamagochi's race and karate results are recorded as usual; the illness stays");
            var stadiumCtx=new TamagochiSimulationContext("stadium",TamagochiRestContext.None,illnessOnset:false);var healthyRunner=pet;healthyRunner.Physiology.HealthRandom=new FixedHealthRandom(0,.5,.5);
            healthyRunner.Physiology.Enter(stadiumCtx,()=>true);
            for(int i=0;i<1200;i++){stadiumCtx.BeginStep();healthyRunner.Physiology.Step(stadiumCtx,.5f);}
            healthyRunner.Physiology.Leave(stadiumCtx);healthyRunner.Physiology.HealthRandom=null;
            Check(!pet.Health!.Ill,"10 minutes in the stadium context with a certain roll start no illness (no onset in a race or bout)");
            var chartB=TamagochiMedicalChart.Build(b.Id,b.Color,athlete);
            Check(chartB.RaceWins==1 && chartB.RaceLosses==1 && chartB.KarateWins==1 && chartB.KarateBoutWins==5 && chartB.Medals.Count==athlete.Athletics.Medals.Count && chartB.KarateRank==athlete.Athletics.KarateRank,
                "Records reads the saved results (wins, losses, bouts, medals, rank)");
            player.Position=AcademyArt.ExamSpot;
            var carriedA=heldEgg;var nodeB=CarriedResidentNode(b.Id)!; // the zone change rebuilt the carried node: the one in the arms now
            if(carriedA!=null && IsInstanceValid(carriedA)){carriedA.Layer.LeaveHands("check");world.RemoveChild(carriedA);carriedA.QueueFree();}
            heldEgg=nodeB;nodeB.Layer.PickUp();pickingItem=false;
            AdvanceAcademyFrame(.05f);UpdateUi(); // the HUD and the hint follow the Tamagochi now in the arms
            Notify("",0); // the previous visit's message has faded by the time a new chart is read
            OpenMedicalChart();chartTabs.CurrentTab=2;
            Check(chartRecords.Text.Contains("Tamagochi Race: 1 won · 1 not won") && chartRecords.Text.Contains("Tamagochi Karate: 1 tournaments won") && chartRecords.Text.Contains("Karate rank: "+athlete.Athletics.KarateRank),
                "the Records tab shows the Tamagochi's own saved competition results");
            await Shot("health-06-chart-records");
            CloseMedicalChart();doctorPanel.Hide();
            // The editor publishes the same statistics the chart shows.
            editor=new TamagochiEditorBridge(directory);
            void Poll(){editorClock=1;PollTamagochiEditor(0);}
            JsonNode Snapshot()=>JsonNode.Parse(File.ReadAllText(Path.Combine(directory,"tamagochi-editor-state.json")))!;
            JsonNode Row(string id)=>Snapshot()["tamagochi"]!.AsArray().First(x=>x!["id"]!.GetValue<string>()==id)!;
            int sent=0;
            void Send(string target,JsonObject health)
            {var request=new JsonObject{["session"]=Snapshot()["session"]!.DeepClone(),["id"]="health-check-"+(++sent),["target"]=target,["health"]=health};
             File.WriteAllText(Path.Combine(directory,"tamagochi-editor-request.json"),request.ToJsonString());Poll();}
            Poll();
            var published=Row(b.Id)["statistics"]!;
            Check(chartB.Abilities.All(x=>published[x.Name]!["Points"]!.GetValue<int>()==x.Points && published[x.Name]!["Level"]!.GetValue<int>()==x.Level && published[x.Name]!["Grade"]!.GetValue<int>()==x.Grade),
                "the chart's abilities equal the editor's published statistics (one source)");
            Check(Row(b.Id)["health"]!["illness"]!.GetValue<string>()=="cold","the editor sees the same illness the game has");

            // ---- 10. Health edited through the real editor bridge ----
            Send(b.Id,new JsonObject{["illness"]="none"});
            Check(!B().Health!.Ill && B().Health!.LastOutcome==TamagochiHealthOutcome.EditorCleared && Snapshot()["status"]!.GetValue<string>()=="Applied","Healthy from the editor clears the illness of exactly that Tamagochi");
            Send(b.Id,new JsonObject{["illness"]="hiccups",["durationSeconds"]=1500});
            Check(B().Health is {Illness:"hiccups"} hb && Math.Abs(hb.IllnessDuration-1500)<.01f && heldEgg?.Tamagochi==B(),"the editor gives an illness with its duration to the carried Tamagochi (the carried body follows the new state)");
            Send(b.Id,new JsonObject{["illness"]="rash"});
            Check(B().Health!.Illness=="rash" && GardenResidents.Length==1,"a second illness from the editor replaces the first (never two), no extra body");
            Send(b.Id,new JsonObject{["illness"]="rash",["durationSeconds"]=5});
            Check(B().Health!.Illness=="rash" && Snapshot()["status"]!.GetValue<string>().Contains("duration"),"an out-of-range duration is refused by the game");
            var editorShot=Path.Combine(directory,"editor-health-state.json");File.Copy(Path.Combine(directory,"tamagochi-editor-state.json"),editorShot,true);

            // ---- 11. Save and reload keep the illness and its timing ----
            Save();var reload=SaveStore.Load(savePath,out _);
            var rb=reload.GardenEggs.Single(e=>e.Id==b.Id).Tamagochi!.Health!;var lb=B().Health!;
            Check(rb.Illness=="rash" && Math.Abs(rb.ActiveSeconds-lb.ActiveSeconds)<1e-3 && Math.Abs(rb.IllnessStartedAt-lb.IllnessStartedAt)<1e-3 && rb.Checks==lb.Checks && rb.Seed==lb.Seed &&
                  reload.GardenEggs.Single(e=>e.Id==a.Id).Tamagochi!.Health!.Examinations==A().Health!.Examinations,
                "save and reload keep the illness, its start, the health clock, the checks and the examination count");
            Check(reload.GardenEggs.Single(e=>e.Id==b.Id).Tamagochi!.Athletics.Results[race].Entries==2,"save and reload keep the competition results");

            // ---- 12. A pupil cannot leave the class through the doctor ----
            player.Position=AcademyArt.ClassDesk+new Vector3(.9f,0,-.6f);OpenAcademyDesk();LeaveTamagochiAtSchool();LeaveTamagochiAtSchool();AcademyFrames(1.2f);CloseAcademyDesk();
            Check(TamagochiAcademy.Learning(pet,b.Id) && heldTamagochi==null && deskHandoff==null,"the carried Tamagochi is handed over and enrolled at the class desk");
            player.Position=AcademyArt.ExamSpot;OpenDoctorPanel();
            Check(doctorPanel.Visible && !doctorTalk.Disabled && !doctorAbout.Disabled && !doctorGuide.Disabled && doctorHand.Disabled,"with empty hands the doctor can still be talked to");
            TalkToDoctor();bool talked=doctorMessage.Text.StartsWith(DoctorName);AboutTheOffice();bool about=doctorMessage.Text.Contains("Health Center");
            IllnessGuide();bool guide=TamagochiIllnessCatalog.All.All(k=>doctorMessage.Text.Contains(k.Title));
            Check(talked && about && guide,"Talk, About the Office and the Illness Guide work without a Tamagochi");
            Check(doctorSee.Disabled && !StartDoctorVisit() && doctorMessage.Text.Contains("Hand a Tamagochi over") && TamagochiAcademy.Learning(pet,b.Id),"with empty hands the doctor examines nobody: a pupil is never fetched from class");
            doctorPanel.Hide();
            var forcedPupil=CarriedResidentNode(b.Id)!;heldEgg=forcedPupil;
            Check(HandToDoctorProblem()?.Contains("in class")==true && TamagochiAcademy.Learning(pet,b.Id),"even a pupil forced into the arms is refused by the doctor (no way around G.3A)");
            heldEgg=null;world.RemoveChild(forcedPupil);forcedPupil.QueueFree();
            OpenAcademyDesk();academyPupils.Select(academyPupilIds.IndexOf(b.Id));TakeTamagochiFromSchool();
            Check(TamagochiAcademy.Learning(pet,b.Id) && academyMessage.Text.Contains("still learning"),"the class desk still refuses an early pickup");
            CloseAcademyDesk();

            File.WriteAllText(Path.Combine(directory,"health-center-check.json"),JsonSerializer.Serialize(new{passed=true,checks,log},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"HEALTH_CENTER_CHECK_OK checks={checks}");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("HEALTH_CENTER_CHECK_FAILED: "+e);GetTree().Quit(1);}
    }
}
