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
// adult main Chao; symptoms never overlap meals, sleep, toys or movement and stop at a cure; carrying a
// sick Chao and travelling; the doctor (no roster member); an interrupted examination; diagnosis and
// treatment of all six illnesses; a healthy examination; no duplicate, no double physiology step, no
// orphan reservation; the medical chart against the game and the editor; health edited through the
// real editor bridge; save/reload; competition results; a pupil cannot leave through the doctor.
public partial class GardenGame
{
    private sealed class FixedHealthRandom(double onset,double kind,double duration) : IChaoHealthRandom
    {
        internal double Onset=onset;
        internal int Calls;
        public double Next(ChaoHealthState health,long index,int salt){Calls++;return salt==0 ? Onset : salt==1 ? kind : duration;}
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
            var residents=pet.GardenEggs.Where(e=>e.Hatched && e.Chao is {CanAct:true}).OrderBy(e=>e.Id,StringComparer.Ordinal).ToArray();
            if(residents.Length<2 || !pet.CanAct)throw new Exception("The copied profile needs Mori and two hatched residents");
            var a=residents[0];var b=residents[1];
            foreach(var s in residents.Select(r=>r.Chao!).Append(pet)){s.Energy=90;s.Fullness=90;s.Joy=70;s.Fun=80;}
            async System.Threading.Tasks.Task Shot(string name)
            {
                if(DisplayServer.GetName()=="headless")return;
                for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,name+".png"));
            }
            void View(Vector3 eye,Vector3 target){cameraRig.Follow(player.Position,0,true);camera.GlobalPosition=eye;camera.LookAt(target);}
            GardenEgg Node(GardenEggState record)=>GardenResidents.Single(e=>e.Data.Id==record.Id);
            PetState A()=>ChaoAcademy.Resolve(pet,a.Id)!;PetState B()=>ChaoAcademy.Resolve(pet,b.Id)!;
            // One frame of the garden as _PhysicsProcess runs it: the toys' own clocks and the ball/music
            // sessions included (a toy session ends by itself), then the residents and the main Chao.
            void GardenFrame(float dt)
            {
                foreach(var toy in GardenToys)toy.Advance(dt);
                if(zone==GardenZone.Garden && musicGroup.Active)
                    musicGroup.Advance(dt,pet,BallParticipants(),Array.Empty<ChaoIntroductions.Candidate>(),GardenToys,PauseForSocial,allowStart:false);
                if(zone==GardenZone.Garden && (ballGame.Active || GardenToys.Any(t=>t.IsBeachBall && t.PlayActor!=null)))
                    ballGame.Advance(dt,pet,BallParticipants(),BallInviteCandidates(),GardenToys,PauseForSocial,socialReactions.Policy);
                UpdateEggs(dt);StepMainChao(dt);AdvanceAcademyFrame(dt);
            }
            void AcademyFrames(float seconds,float dt=.05f){for(float t=0;t<seconds-1e-4f;t+=dt){UpdateEggs(dt);StepMainChao(dt);AdvanceAcademyFrame(dt);}}

            // ---- 1. Old save: no health data; everyone loads healthy, nothing else changes ----
            Check(!raw.ContainsKey("Health") && raw["GardenEggs"]!.AsArray().All(e=>e?["Chao"]?.AsObject().ContainsKey("Health")!=true),"the copied profile is an old save without health data");
            Check(residents.Select(r=>r.Chao!).Append(pet).All(s=>s.Health is {Ill:false,Version:1} h && h.Seed!=0),"an old save loads with every Chao healthy and a stable health seed");
            var rawStats=raw["Statistics"]?.ToJsonString();
            Check(rawStats==null || JsonNode.DeepEquals(JsonNode.Parse(rawStats),JsonSerializer.SerializeToNode(pet.Statistics)),"loading the old save keeps the main Chao's statistics as saved");
            Check(Math.Abs(pet.AgeSeconds-(raw["AgeSeconds"]?.GetValue<double>() ?? pet.AgeSeconds))<1e-6 && pet.Name==raw["Name"]!.GetValue<string>(),"age and name unchanged by the health migration");
            var statsBefore=residents.Select(r=>JsonSerializer.Serialize(r.Chao!.Statistics)).Append(JsonSerializer.Serialize(pet.Statistics)).ToArray();

            // ---- 2. Frame-rate independence in the game's own physiology step ----
            long ChecksAt(float dt)
            {
                var clone=JsonSerializer.Deserialize<PetState>(JsonSerializer.Serialize(pet))!;clone.Validate();var ctx=new ChaoSimulationContext("check: fps",ChaoRestContext.Garden);
                int frames=(int)Math.Round(1810/dt);for(int i=0;i<frames;i++){ctx.BeginStep();clone.Physiology.Step(ctx,dt);}
                return clone.Health!.Checks-pet.Health!.Checks;
            }
            long at30=ChecksAt(1/30f),at60=ChecksAt(1/60f),at144=ChecksAt(1/144f);
            Check(at30==6 && at60==6 && at144==6,$"30, 60 and 144 FPS make the same 6 onset checks in 30 active minutes (+10 s; {at30}/{at60}/{at144})");

            // ---- 3. A controlled onset through the real garden physiology step ----
            var stateA=A();var forced=new FixedHealthRandom(0,(0+.5)/6,.5);stateA.Physiology.HealthRandom=forced;
            stateA.Health!.NextCheckAt=stateA.Health.ActiveSeconds+.5;
            for(int i=0;i<30 && !stateA.Health.Ill;i++)GardenFrame(.05f);
            Check(stateA.Health.Illness==ChaoIllnessCatalog.Cough && forced.Calls==3,"a controlled roll at the next check makes the resident ill (cough) through its own physiology step");
            Check(toast.Text.Contains("seems unwell") && toast.Text.Contains(stateA.Name),"the player is told the Chao seems unwell");
            stateA.Physiology.HealthRandom=null;
            Check(stateA.Fullness>80 && stateA.Energy>80,"falling ill changes no need by itself");

            // ---- 4. Every illness's symptom in the garden (young resident, adult main Chao) ----
            ChaoSymptomPlayer SymptomOf(ChaoInteractionLayer layer)=>layer==MainLayer ? moriAutonomy.Symptom : layer.Autonomy.Symptom;
            async System.Threading.Tasks.Task<bool> ShowSymptom(ChaoInteractionLayer layer,PetState state,string kind,string? shot)
            {
                // The scene check steps frames itself (a toy's own _Process clock does not run here), so a
                // toy session in progress is ended the way a pick-up ends it: the gesture needs free time.
                layer.YieldBody("health check: free time");
                ChaoHealth.Infect(state,kind,3600);state.Health!.NextSymptomAt=state.Health.ActiveSeconds;
                var player=SymptomOf(layer);bool seen=false,poseOk=false,hosted=false;
                var busy=new System.Collections.Generic.Dictionary<string,int>();
                for(float t=0;t<150 && !seen;t+=.05f)
                {
                    GardenFrame(.05f);
                    string why=$"{(layer.Art as ImportedChao)?.PoseKind}/{AdapterFor(layer.Body).Coordinator.Lifecycle?.Current?.Type ?? "-"}/{AdapterFor(layer.Body).Coordinator.Lifecycle?.Current?.ExecutionPhase}/due:{ChaoHealth.SymptomDue(state)}/asleep:{layer.Asleep}/int:{layer.Autonomy.Interests.Busy}";
                    busy.TryGetValue(why,out var seenCount);busy[why]=seenCount+1;
                    if(player.Playing==kind && player.Elapsed>=player.Length*.45f)
                    {
                        seen=true;
                        poseOk=layer.Art is not ImportedChao model || model.PoseKind==ChaoPoseKind.Interaction;
                        hosted=AdapterFor(layer.Body).Coordinator.Lifecycle?.Current is not {Type:"Wander" or "Leisure route"} walk || walk.ExecutionPhase.StartsWith("Symptom: ");
                    }
                }
                if(seen && shot!=null){View(layer.Body.Position+new Vector3(1.0f,.75f,1.3f),layer.Body.Position+Vector3.Up*.25f);await Shot(shot);}
                bool showing=state.Health.ShowingSymptom==kind;
                // A cure mid-gesture: the gesture ends on the next frame, nothing stays animated.
                ChaoHealth.Cure(state);
                // The frame right after the cure releases the gesture (a later frame may pose the body for a new action).
                GardenFrame(.05f);
                bool released=layer.Art is not ImportedChao m || m.PoseKind!=ChaoPoseKind.Interaction;
                for(int i=0;i<2;i++)GardenFrame(.05f);
                bool stopped=!player.Active && state.Health.ShowingSymptom==null && released && player.LastEnd=="illness ended";
                if(!seen)GD.Print("HEALTH_BUSY_DEBUG "+string.Join(" | ",busy.OrderByDescending(p=>p.Value).Take(8).Select(p=>p.Key+"="+p.Value)));
                if(!(seen && poseOk && hosted && showing && stopped))GD.Print($"HEALTH_SYMPTOM_DEBUG {kind} seen={seen} pose={poseOk} hosted={hosted} showing={showing} stopped={stopped} active={player.Active} playing={player.Playing} shown={player.Shown} cancelled={player.Cancelled} last={player.LastEnd} "+
                    $"due={ChaoHealth.SymptomDue(state)} action={AdapterFor(layer.Body).Coordinator.Lifecycle?.Current?.Type} pose={(layer.Art as ImportedChao)?.PoseKind} asleep={layer.Asleep} interests={layer.Autonomy.Interests.Busy}");
                Check(seen && poseOk && hosted && showing && stopped,$"{ChaoIllnessCatalog.Find(kind)!.Title}: the {(state==pet ? "adult main Chao" : "young resident")} shows its symptom gesture in free time, and a cure stops it at once");
                state.Health.ProtectedUntil=0;
                return seen;
            }
            var nodeA=Node(a);
            foreach(var kind in ChaoIllnessCatalog.All)await ShowSymptom(nodeA.Layer,A(),kind.Id,"health-symptom-"+kind.Id);
            foreach(var kind in new[]{ChaoIllnessCatalog.Hiccups,ChaoIllnessCatalog.Cold})await ShowSymptom(MainLayer,pet,kind,null);
            Check(A().Fullness>0 && JsonSerializer.Serialize(A().Statistics)==statsBefore[0],"symptoms and cures leave the resident's abilities unchanged");

            // ---- 5. Symptoms with meals, toys, movement and sleep ----
            var sick=A();ChaoHealth.Infect(sick,ChaoIllnessCatalog.StomachAche,7200);sick.Health!.NextSymptomAt=sick.Health.ActiveSeconds;
            sick.Fullness=18;sick.Fun=12;sick.Energy=70;
            int shown0=SymptomOf(nodeA.Layer).Shown,violations=0;float fullnessMin=sick.Fullness,fullnessMax=0;bool played=false;
            for(float t=0;t<360;t+=.05f)
            {
                GardenFrame(.05f);
                var sp=SymptomOf(nodeA.Layer);var ex=nodeA.Layer.Autonomy;
                if(sp.Active && (ex.Interests.Busy || ex.IsAsleep(sick) || nodeA.Layer.Motion.Airborne || nodeA.Layer.Motion.IsSwimmingAt(nodeA) || nodeA.Layer.Held ||
                    LiveGardenToys().Any(toy=>toy.PlayActor==nodeA) || AdapterFor(nodeA).Coordinator.Lifecycle?.Current is {Type: not ("Wander" or "Leisure route"),Outcome:null}))violations++;
                fullnessMax=Math.Max(fullnessMax,sick.Fullness);played|=LiveGardenToys().Any(toy=>toy.PlayActor==nodeA);
            }
            int shownLive=SymptomOf(nodeA.Layer).Shown-shown0;
            Check(violations==0 && shownLive>=3,$"over 6 minutes a sick Chao shows its symptom {shownLive} times, never during a meal, play, sleep, flight, swim or another action");
            Check(fullnessMax>fullnessMin+5,"the sick Chao still eats when hungry (Fullness rose)");
            GD.Print($"HEALTH_CHECK_INFO played={played} fullness {fullnessMin:0}->{fullnessMax:0}");
            nodeA.Layer.YieldBody("health check: bedtime");SymptomOf(nodeA.Layer).Cancel(nodeA.Layer.Art,"bedtime");
            nodeA.Layer.Autonomy.FallAsleep(sick);sick.Energy=8;sick.Health.NextSymptomAt=sick.Health.ActiveSeconds;
            // Asleep: no gesture starts, and the Chao wakes only the way it always does (rested), never early.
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
            Check(slept>=5 && sleepSymptoms==0 && earlyWake==0,"a sleeping sick Chao is not woken by symptoms and shows none while asleep");
            nodeA.Layer.Autonomy.Rest.Wake(sick);sick.Energy=90;sick.Fullness=90;sick.Fun=80;
            for(int i=0;i<60;i++)GardenFrame(.05f);

            // ---- 6. Carrying a sick Chao (mid-gesture), travelling ----
            var spA=SymptomOf(nodeA.Layer);sick.Health.NextSymptomAt=sick.Health.ActiveSeconds;
            for(float t=0;t<120 && !spA.Active;t+=.05f)GardenFrame(.05f);
            bool wasActive=spA.Active;
            heldEgg=nodeA;nodeA.Layer.PickUp();pickingItem=false;pickupTime=PickupDuration;
            GardenFrame(.05f);
            Check(wasActive && !spA.Active && sick.Health.ShowingSymptom==null && sick.Health.Illness==ChaoIllnessCatalog.StomachAche,"picking up a Chao mid-symptom ends the gesture; the illness stays");
            var phys=sick.Physiology;long steps0=phys.Steps,dup0=phys.DuplicateRefusals;double clock0=sick.Health.ActiveSeconds;
            for(int i=0;i<40;i++)GardenFrame(.05f);
            Check(phys.Steps-steps0==40 && phys.DuplicateRefusals==dup0 && Math.Abs(sick.Health.ActiveSeconds-clock0-2)<1e-3,"in the arms physiology and the health clock advance exactly once per frame");
            // (Section 5 fed the resident for real: fruit raised its abilities. The visits are compared from here.)
            string statsBeforeVisits=JsonSerializer.Serialize(A().Statistics);
            var home=new Vector3(a.X,a.Y,a.Z);int records=pet.GardenEggs.Count;int rosterCount=ExpeditionRoster.Available(pet).Count;
            SwitchZone(GardenZone.Lobby);AcademyFrames(1);
            Check(heldEgg?.Data.Id==a.Id && A().Health!.Illness==ChaoIllnessCatalog.StomachAche && A().Health!.ActiveSeconds>clock0+2.9,"on Garden Plaza the carried Chao is still ill and its health clock keeps running");
            SwitchZone(GardenZone.Academy);AcademyFrames(.5f);
            Check(zone==GardenZone.Academy && heldEgg?.Data.Id==a.Id && A().Health!.Ill,"in the academy the Chao is still ill in the arms");

            // ---- 7. The Health Center and the doctor ----
            UpdateAcademyScene(.1f);
            var doctor=world.GetNodeOrNull<Node3D>("AcademyClass/Doctor");
            Check(doctor!=null && doctor.GetNodeOrNull("DoctorArt")!=null && world.FindChild("HealthCenterSign",true,false)!=null,"the Health Center is open in the academy's west room with the doctor at the desk");
            Check(ExpeditionRoster.Available(pet).Count==rosterCount && pet.GardenEggs.Count==records && GardenResidents.Length==1,
                "the doctor is no Chao of the garden: not in the Chao list, the expedition or competition rosters, never a resident");
            player.Position=AcademyArt.ExamSpot+new Vector3(.2f,0,-.3f);
            Check(NearDoctor && AcademyHint().Contains("Doctor") && AcademyHint().Contains(A().Name),"by the exam mat the prompt offers the doctor for the carried Chao");
            Check(RefuseSetDownHere(),"the Chao cannot be put on the floor in the office (it stays in the arms)");
            View(new Vector3(-5.9f,2.35f,-8.3f),new Vector3(-5.5f,.45f,-2.9f));await Shot("health-01-office");
            OpenDoctorPanel();
            Check(doctorPanel.Visible && !doctorSee.Disabled && !doctorChart.Disabled && doctorMessage.Text.Contains(A().Name),"the doctor's panel offers See the Doctor and Medical Chart for the carried Chao");

            // Interrupted examination: nothing applied, the Chao stays in the arms.
            Check(StartDoctorVisit() && Examining && examCamera!=null && examCamera.Current,"See the Doctor starts the examination with the exam camera");
            AcademyFrames(1.6f);
            AcademyKey(Key.Escape);
            Check(!Examining && A().Health!.Ill && heldEgg?.Data.Id==a.Id && camera.Current && doctor.Position.IsEqualApprox(AcademyArt.DoctorSpot) && doctorMessage.Text.Contains("not treated"),
                "Escape stops the examination: no treatment, the Chao still in the arms, the doctor back, the camera restored");

            // Diagnosis and treatment of every illness; a second examination after each.
            int resBefore=Reservations.ActiveFor(a.Id);
            async System.Threading.Tasks.Task Examine(string? kind,string? shotExam,string? shotTreat)
            {
                var state=A();float energy=state.Energy,fullness=state.Fullness;string statsJson=JsonSerializer.Serialize(state.Statistics);long exams=state.Health!.Examinations;
                long frames=0;long physBefore=state.Physiology.Steps,dupBefore=state.Physiology.DuplicateRefusals;
                Check(StartDoctorVisit(),"the examination starts");
                bool examShot=false,treatShot=false;
                for(float t=0;Examining && t<20;t+=.05f)
                {
                    UpdateEggs(.05f);StepMainChao(.05f);AdvanceAcademyFrame(.05f);frames++;
                    if(shotExam!=null && !examShot && doctorVisit?.Time>2.2f){examShot=true;await Shot(shotExam);}
                    if(shotTreat!=null && !treatShot && doctorVisit?.Time>ExamCure-.35f){treatShot=true;await Shot(shotTreat);}
                }
                var after=A();
                bool sameChao=heldEgg?.Data.Id==a.Id && ReferenceEquals(after,state) && GardenResidents.Length==1 && pet.GardenEggs.Count==records;
                bool physOk=state.Physiology.Steps-physBefore==frames && state.Physiology.DuplicateRefusals==dupBefore;
                string title=kind==null ? "a healthy Chao" : ChaoIllnessCatalog.Find(kind)!.Title;
                Check(!Examining && sameChao && physOk && state.Health.Examinations==exams+1 && JsonSerializer.Serialize(state.Statistics)==statsJson &&
                      state.Energy<=energy+.001f && state.Fullness<=fullness+.001f && Reservations.ActiveFor(a.Id)==resBefore,
                    $"examining {title}: one Chao in the arms throughout, one physiology step per frame, stats unchanged, no need restored, no reservation");
                if(kind==null)Check(!state.Health.Ill && doctorMessage.Text.Contains("perfectly healthy"),"the doctor tells a healthy Chao it is healthy");
                else Check(!state.Health.Ill && state.Health.LastIllness==kind && state.Health.LastOutcome==ChaoHealthOutcome.Treated && doctorMessage.Text.Contains(ChaoIllnessCatalog.Find(kind)!.Title.ToLowerInvariant()),
                    $"{title}: diagnosed and treated in one visit");
                doctorPanel.Hide();
            }
            ChaoHealth.Ensure(A());
            await Examine(ChaoIllnessCatalog.StomachAche,"health-02-examination","health-03-treatment");
            await Examine(null,null,null);
            foreach(var kind in ChaoIllnessCatalog.All.Where(k=>k.Id!=ChaoIllnessCatalog.StomachAche))
            {
                ChaoHealth.Infect(A(),kind.Id,3000);
                await Examine(kind.Id,null,null);
                await Examine(null,null,null);
            }
            Check(JsonSerializer.Serialize(A().Statistics)==statsBeforeVisits && new Vector3(a.X,a.Y,a.Z)==home,"after all visits the Chao's abilities and garden home are unchanged");

            // ---- 8. The medical chart: game, chart and editor agree ----
            OpenDoctorPanel();OpenMedicalChart();
            var chart=ChaoMedicalChart.Build(a.Id,a.Color,A());
            Check(chartPanel.Visible && chartTabs.GetTabCount()==3 && chartTabs.GetTabTitle(0)=="Stats" && chartTabs.GetTabTitle(1)=="Personality & Health" && chartTabs.GetTabTitle(2)=="Records",
                "the medical chart has the tabs Stats, Personality & Health and Records");
            var labels=chartAbilities.GetChildren().OfType<Label>().Select(l=>l.Text).ToArray();
            Check(chart.Abilities.All(x=>x.Points==A().Stat(x.Name).Points && x.Level==A().Stat(x.Name).Level && x.Progress==A().Stat(x.Name).Progress && labels.Contains(x.Points.ToString()) && labels.Contains($"Lv {x.Level}") && labels.Contains(x.GradeLetter)) &&
                  chartAbilities.GetChildren().OfType<ProgressBar>().Count()==5,
                "Stats shows level, points, level progress and grade of the five abilities from the shared statistics");
            Check(chartIdentity.Text.Contains(A().Name) && chartIdentity.Text.Contains(A().LifeStage) && chartIdentity.Text.Contains("Alignment: Not implemented"),"Stats names the Chao, its stage and type and marks alignment as not implemented");
            await Shot("health-04-chart-stats");
            chartTabs.CurrentTab=1;
            Check(chartPersonality.Text.Contains(chart.Character) && chartPersonality.Text.Contains("Favourite fruit: "+A().FavoriteFruit) && chartPersonality.Text.Contains("Reincarnations: 0 (reincarnation is not implemented yet)") &&
                  chartPersonality.Text.Contains("Current diagnosis: Healthy") && chartPersonality.Text.Contains("treated by the doctor"),
                "Personality & Health shows the character from the real traits, the favourite fruit, age, reincarnations (marked) and the diagnosis");
            await Shot("health-05-chart-personality");
            CloseMedicalChart();

            // ---- 9. Competition results stay the saved ones (a sick Chao may still compete) ----
            var athlete=B();ChaoHealth.Infect(athlete,ChaoIllnessCatalog.Cold,3000);
            string race="race-crab-pool-1",karate="karate-beginner";
            var ticket=pet.Stadium.Begin(b.Id,race);var racePrize=SportsRewards.Apply(pet,new SportsOutcome(ticket,b.Id,race,1,38.5f));
            ticket=pet.Stadium.Begin(b.Id,karate);var karatePrize=SportsRewards.Apply(pet,new SportsOutcome(ticket,b.Id,karate,1,0,BoutWins:5));
            ticket=pet.Stadium.Begin(b.Id,race);SportsRewards.Apply(pet,new SportsOutcome(ticket,b.Id,race,3,44f));
            athlete=B();
            Check(racePrize!=null && karatePrize!=null && athlete.Athletics.Results[race].Entries==2 && athlete.Athletics.Results[race].Wins==1 && athlete.Athletics.Results[karate].Wins==1 &&
                  athlete.Health!.Illness==ChaoIllnessCatalog.Cold,"a sick Chao's race and karate results are recorded as usual; the illness stays");
            var stadiumCtx=new ChaoSimulationContext("stadium",ChaoRestContext.None,illnessOnset:false);var healthyRunner=pet;healthyRunner.Physiology.HealthRandom=new FixedHealthRandom(0,.5,.5);
            healthyRunner.Physiology.Enter(stadiumCtx,()=>true);
            for(int i=0;i<1200;i++){stadiumCtx.BeginStep();healthyRunner.Physiology.Step(stadiumCtx,.5f);}
            healthyRunner.Physiology.Leave(stadiumCtx);healthyRunner.Physiology.HealthRandom=null;
            Check(!pet.Health!.Ill,"10 minutes in the stadium context with a certain roll start no illness (no onset in a race or bout)");
            var chartB=ChaoMedicalChart.Build(b.Id,b.Color,athlete);
            Check(chartB.RaceWins==1 && chartB.RaceLosses==1 && chartB.KarateWins==1 && chartB.KarateBoutWins==5 && chartB.Medals.Count==athlete.Athletics.Medals.Count && chartB.KarateRank==athlete.Athletics.KarateRank,
                "Records reads the saved results (wins, losses, bouts, medals, rank)");
            player.Position=AcademyArt.ExamSpot;
            var carriedA=heldEgg;var nodeB=CarriedResidentNode(b.Id)!; // the zone change rebuilt the carried node: the one in the arms now
            if(carriedA!=null && IsInstanceValid(carriedA)){carriedA.Layer.LeaveHands("check");world.RemoveChild(carriedA);carriedA.QueueFree();}
            heldEgg=nodeB;nodeB.Layer.PickUp();pickingItem=false;
            AdvanceAcademyFrame(.05f);UpdateUi(); // the HUD and the hint follow the Chao now in the arms
            Notify("",0); // the previous visit's message has faded by the time a new chart is read
            OpenMedicalChart();chartTabs.CurrentTab=2;
            Check(chartRecords.Text.Contains("Chao Race: 1 won · 1 not won") && chartRecords.Text.Contains("Chao Karate: 1 tournaments won") && chartRecords.Text.Contains("Karate rank: "+athlete.Athletics.KarateRank),
                "the Records tab shows the Chao's own saved competition results");
            await Shot("health-06-chart-records");
            CloseMedicalChart();doctorPanel.Hide();
            // The editor publishes the same statistics the chart shows.
            editor=new ChaoEditorBridge(directory);
            void Poll(){editorClock=1;PollChaoEditor(0);}
            JsonNode Snapshot()=>JsonNode.Parse(File.ReadAllText(Path.Combine(directory,"chao-editor-state.json")))!;
            JsonNode Row(string id)=>Snapshot()["chao"]!.AsArray().First(x=>x!["id"]!.GetValue<string>()==id)!;
            int sent=0;
            void Send(string target,JsonObject health)
            {var request=new JsonObject{["session"]=Snapshot()["session"]!.DeepClone(),["id"]="health-check-"+(++sent),["target"]=target,["health"]=health};
             File.WriteAllText(Path.Combine(directory,"chao-editor-request.json"),request.ToJsonString());Poll();}
            Poll();
            var published=Row(b.Id)["statistics"]!;
            Check(chartB.Abilities.All(x=>published[x.Name]!["Points"]!.GetValue<int>()==x.Points && published[x.Name]!["Level"]!.GetValue<int>()==x.Level && published[x.Name]!["Grade"]!.GetValue<int>()==x.Grade),
                "the chart's abilities equal the editor's published statistics (one source)");
            Check(Row(b.Id)["health"]!["illness"]!.GetValue<string>()=="cold","the editor sees the same illness the game has");

            // ---- 10. Health edited through the real editor bridge ----
            Send(b.Id,new JsonObject{["illness"]="none"});
            Check(!B().Health!.Ill && B().Health!.LastOutcome==ChaoHealthOutcome.EditorCleared && Snapshot()["status"]!.GetValue<string>()=="Applied","Healthy from the editor clears the illness of exactly that Chao");
            Send(b.Id,new JsonObject{["illness"]="hiccups",["durationSeconds"]=1500});
            Check(B().Health is {Illness:"hiccups"} hb && Math.Abs(hb.IllnessDuration-1500)<.01f && heldEgg?.Chao==B(),"the editor gives an illness with its duration to the carried Chao (the carried body follows the new state)");
            Send(b.Id,new JsonObject{["illness"]="rash"});
            Check(B().Health!.Illness=="rash" && GardenResidents.Length==1,"a second illness from the editor replaces the first (never two), no extra body");
            Send(b.Id,new JsonObject{["illness"]="rash",["durationSeconds"]=5});
            Check(B().Health!.Illness=="rash" && Snapshot()["status"]!.GetValue<string>().Contains("duration"),"an out-of-range duration is refused by the game");
            var editorShot=Path.Combine(directory,"editor-health-state.json");File.Copy(Path.Combine(directory,"chao-editor-state.json"),editorShot,true);

            // ---- 11. Save and reload keep the illness and its timing ----
            Save();var reload=SaveStore.Load(savePath,out _);
            var rb=reload.GardenEggs.Single(e=>e.Id==b.Id).Chao!.Health!;var lb=B().Health!;
            Check(rb.Illness=="rash" && Math.Abs(rb.ActiveSeconds-lb.ActiveSeconds)<1e-3 && Math.Abs(rb.IllnessStartedAt-lb.IllnessStartedAt)<1e-3 && rb.Checks==lb.Checks && rb.Seed==lb.Seed &&
                  reload.GardenEggs.Single(e=>e.Id==a.Id).Chao!.Health!.Examinations==A().Health!.Examinations,
                "save and reload keep the illness, its start, the health clock, the checks and the examination count");
            Check(reload.GardenEggs.Single(e=>e.Id==b.Id).Chao!.Athletics.Results[race].Entries==2,"save and reload keep the competition results");

            // ---- 12. A pupil cannot leave the class through the doctor ----
            player.Position=AcademyArt.ClassDesk+new Vector3(.9f,0,-.6f);OpenAcademyDesk();LeaveChaoAtSchool();CloseAcademyDesk();
            Check(ChaoAcademy.Learning(pet,b.Id) && heldChao==null,"the carried Chao is enrolled at the class desk");
            player.Position=AcademyArt.ExamSpot;OpenDoctorPanel();
            Check(doctorSee.Disabled && !StartDoctorVisit() && doctorMessage.Text.Contains("Carry a Chao") && ChaoAcademy.Learning(pet,b.Id),"with empty hands the doctor examines nobody: a pupil is never fetched from class");
            doctorPanel.Hide();
            var forcedPupil=CarriedResidentNode(b.Id)!;heldEgg=forcedPupil;
            Check(DoctorProblem()?.Contains("in class")==true && ChaoAcademy.Learning(pet,b.Id),"even a pupil forced into the arms is refused by the doctor (no way around G.3A)");
            heldEgg=null;world.RemoveChild(forcedPupil);forcedPupil.QueueFree();
            OpenAcademyDesk();academyPupils.Select(academyPupilIds.IndexOf(b.Id));TakeChaoFromSchool();
            Check(ChaoAcademy.Learning(pet,b.Id) && academyMessage.Text.Contains("still learning"),"the class desk still refuses an early pickup");
            CloseAcademyDesk();

            File.WriteAllText(Path.Combine(directory,"health-center-check.json"),JsonSerializer.Serialize(new{passed=true,checks,log},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"HEALTH_CENTER_CHECK_OK checks={checks}");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("HEALTH_CENTER_CHECK_FAILED: "+e);GetTree().Quit(1);}
    }
}
