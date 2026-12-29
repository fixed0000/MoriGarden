using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Mori;

// G.3A: the Tamagochi Academy in the running game, on a copied profile (MORI_ACADEMY_INPUT): a resident
// carried garden → plaza → academy, enrolment at the class desk, four seats and a refused fifth, no
// early pickup, the clock in active time only (not paused, not loading), learning while the player is
// elsewhere, one physiology context, save/reload, the single grant, taking the Tamagochi home, refusing a
// mastered one-time lesson, the rosters, and the learned flute played in the garden.
public partial class GardenGame
{
    private bool academyCheckStarted;
    private async void RunAcademyChecks()
    {
        if(academyCheckStarted)return;academyCheckStarted=true;
        try
        {
            SetPhysicsProcess(false);string input=OS.GetEnvironment("MORI_ACADEMY_INPUT");
            if(!File.Exists(input))throw new Exception("Explicit copied profile required (MORI_ACADEMY_INPUT)");
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);int checks=0;
            var log=new System.Collections.Generic.List<string>();
            void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;log.Add(message);GD.Print("ACADEMY_CHECK: "+message);}
            pet=SaveStore.Load(input,out _);mainActivity=null;carrying=sleeping=false;petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
            friend.Visible=true;friend.Position=new(2,0,3);friendArt.QueueFree();friendArt=BuildLifeArt();
            // A fifth Tamagochi for the full-class refusal (created the way the Tamagochi Editor creates one).
            int free=GardenTamagochiSlots.Capture(pet).First(s=>s.Id==null).Index;
            var fifth=GardenTamagochiSlots.Create(pet,free,"tamagochi");pet.GardenEggs.Add(fifth);fifth.Tamagochi!.Name="Fifth";
            SwitchZone(GardenZone.Garden,restoring:true);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var residents=pet.GardenEggs.Where(e=>e.Hatched && e.Tamagochi is {CanAct:true} && e!=fifth).OrderBy(e=>e.Id,StringComparer.Ordinal).ToArray();
            if(residents.Length<3 || !pet.CanAct)throw new Exception("The copied profile needs Mori and three hatched residents");
            foreach(var s in residents.Select(r=>r.Tamagochi!).Append(pet).Append(fifth.Tamagochi!)){s.Energy=90;s.Fullness=90;s.Joy=70;s.Fun=80;}
            var a=residents[0];var b=residents[1];var c=residents[2];
            Check(pet.Academy.Students.Count==0 && TamagochiAcademy.Level(a.Tamagochi!,TamagochiLessonCatalog.Flute)==0,"the copied profile starts with an empty academy and no flute skill");
            Check(WorldCatalog.Default.Areas.ContainsKey(WorldCatalog.Academy) && WorldCatalog.Default.Routes.Any(r=>r.From=="plaza" && r.To==WorldCatalog.Academy) &&
                WorldTravel.Zone(WorldCatalog.Academy)==GardenZone.Academy,"Tamagochi Academy is a catalogue area reached from Garden Plaza");
            Check(TamagochiAcademy.Scheduled(pet).Id==TamagochiLessonCatalog.Flute && AcademyConfig.Default is {LessonSeconds:600,ScheduleSeconds:1800,Seats:4},
                "the schedule teaches only implemented lessons (flute) with the shared 600 s / 1800 s / 4 seats config");

            async System.Threading.Tasks.Task Shot(string name)
            {
                if(DisplayServer.GetName()=="headless")return;
                for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,name+".png"));
            }
            void View(Vector3 eye,Vector3 target){cameraRig.Follow(player.Position,0,true);camera.GlobalPosition=eye;camera.LookAt(target);}
            GardenEgg Node(GardenEggState record)=>GardenResidents.Single(e=>e.Data.Id==record.Id);
            void Carry(GardenEggState record){var node=Node(record);heldEgg=node;node.Layer.PickUp();pickingItem=false;pickupTime=PickupDuration;}
            void CarryHere(GardenEggState record){var node=CarriedResidentNode(record.Id)!;heldEgg=node;node.Layer.PickUp();pickingItem=false;}
            void AtDesk(){player.Position=AcademyArt.ClassDesk+new Vector3(.9f,0,-.6f);}
            float Clock()=>(float)pet.Academy.ActiveSeconds;
            void Advance(float seconds){for(float t=0;t<seconds;t+=.5f)AdvanceAcademyFrame(Math.Min(.5f,seconds-t));}
            // G.4: the desk asks first (Confirm Enrolment), then Nori takes the Tamagochi (TamagochiHandoff) and the
            // booking is made once it sits on the desk; never in the player's arms afterwards.
            bool Enrol()
            {
                LeaveTamagochiAtSchool();
                if(pendingEnrolment==null)return false;
                LeaveTamagochiAtSchool();
                if(deskHandoff==null)return false;
                for(int i=0;i<40 && deskHandoff!=null;i++){StepMainTamagochi(.05f);UpdateEggs(.05f);AdvanceAcademyFrame(.05f);}
                return deskHandoff==null;
            }

            // 1. Carry a resident from the garden through Garden Plaza into the academy.
            var home=new Vector3(a.X,a.Y,a.Z);
            Carry(a);
            SwitchZone(GardenZone.Lobby);
            Check(zone==GardenZone.Lobby && heldEgg?.Data.Id==a.Id && GardenResidents.Length==1 && heldEgg.IsCarried,"a resident carried out of the garden stays in the arms on Garden Plaza (one body)");
            Check(RefuseSetDownHere(),"a resident cannot be set down on the plaza (it would leave its garden)");
            Check(RefuseResidentRoute("coastal-cove") && !RefuseResidentRoute(WorldCatalog.Academy),"a carried resident may go to the academy but not to other areas");
            SwitchZone(GardenZone.Academy);
            Check(zone==GardenZone.Academy && heldEgg?.Data.Id==a.Id && GardenResidents.Length==1 && world.FindChild("AcademySign",true,false)!=null,
                "the resident arrives in the academy in the player's arms");
            Check(new Vector3(a.X,a.Y,a.Z)==home,"the resident's garden home spot is unchanged by the trip");
            AtDesk();
            Check(AcademyHint().Contains("Class desk") && AcademyHint().Contains(a.Tamagochi!.Name),"at the class desk the prompt offers the desk for the carried Tamagochi");
            Check(RefuseSetDownHere(),"inside the academy a carried Tamagochi is left at the desk, never dropped on the floor");
            await Shot("academy-01-arrival");

            // 2. Enrol at the desk (Leave Tamagochi): the Tamagochi leaves the hands and the world, no copy is made.
            int eggs=pet.GardenEggs.Count;
            OpenAcademyDesk();Check(academyPanel.Visible && !academyLeave.Disabled,"the class desk opens with Hand Tamagochi Over available for the carried Tamagochi");
            View(player.Position+new Vector3(1.8f,1.6f,-2.2f),AcademyArt.ClassDesk+Vector3.Up*.6f);await Shot("academy-02-class-desk");
            LeaveTamagochiAtSchool();
            Check(pendingEnrolment!=null && academyLeave.Text=="Confirm Enrolment" && heldEgg?.Data.Id==a.Id && !TamagochiAcademy.AtSchool(pet,a.Id),
                "the first press only asks: the lesson and level are shown, the Tamagochi stays in the arms until confirmed");
            LeaveTamagochiAtSchool();
            Check(deskHandoff is {Phase:HandoffPhase.ToStaff} && heldTamagochi==null && heldEgg==null && a.Tamagochi!.Carry.HeldBy(deskHandoff),
                "Confirm Enrolment hands the Tamagochi to the desk staff (the player's hands are free)");
            for(int i=0;i<40 && deskHandoff!=null;i++){UpdateEggs(.05f);AdvanceAcademyFrame(.05f);}
            var enrolA=TamagochiAcademy.Enrollment(pet,a.Id);
            Check(enrolA is {Status:AcademyStudentStatus.Learning,Level:1,LessonId:TamagochiLessonCatalog.Flute,HomeArea:"garden"} && heldTamagochi==null && GardenResidents.Length==0 && pet.GardenEggs.Count==eggs,
                "Leave Tamagochi enrols the carried resident in the flute lesson (level 1, garden home) and removes its body; no copy");
            Check(TamagochiAcademy.EnrollProblem(pet,a.Id)?.Contains("already in a lesson")==true,"the same Tamagochi cannot be enrolled twice");
            academyPupils.Select(0);TakeTamagochiFromSchool();
            Check(TamagochiAcademy.Learning(pet,a.Id) && academyMessage.Text.Contains("still learning"),"Take Tamagochi refuses an early pickup while the lesson runs");
            Check(!ExpeditionRoster.Free(pet).Any(p=>p.Id==a.Id) && ExpeditionRoster.Available(pet).Any(p=>p.Id==a.Id),
                "a pupil is out of the expedition and competition rosters but still in the Tamagochi list");

            // 3. Three more pupils: Mori and two residents; the fifth Tamagochi is refused.
            friend.Visible=true;petZone=GardenZone.Academy;friend.Position=player.Position+Vector3.Right*.5f;heldTamagochi=MainLayer;MainLayer.PickUp();
            Check(Enrol(),"Mori is handed over at the desk");
            Check(MoriAtSchool && !friend.Visible && petZone==GardenZone.Academy,"Mori enrols too and leaves the area's body hidden");
            foreach(var r in new[]{b,c}){CarryHere(r);Check(Enrol(),$"{r.Tamagochi!.Name} is handed over at the desk");}
            Check(pet.Academy.Students.Count==4 && pet.Academy.Students.Select(s=>s.Seat).Distinct().Count()==4,"four pupils sit on four different seats");
            CarryHere(fifth);LeaveTamagochiAtSchool();
            Check(pet.Academy.Students.Count==4 && !TamagochiAcademy.AtSchool(pet,fifth.Id) && academyMessage.Text.StartsWith("The class is full") && heldEgg?.Data.Id==fifth.Id,
                "a fifth Tamagochi is refused (class is full) and stays in the arms");
            CloseAcademyDesk();
            UpdateAcademyScene(.1f);
            var pupils=world.GetNodeOrNull<Node3D>("AcademyClass/Pupils");
            Check(pupils!=null && pupils.GetChildCount()==4 && world.GetNodeOrNull("AcademyClass/Teacher")!=null,"the classroom shows the teacher and four pupils at their seats");
            // 4. Observation does not pause, interrupt or duplicate anything.
            float before=Clock();double progress=enrolA.ProgressSeconds;
            heldEgg=null;fifth.Tamagochi!.Carry.Release(ImportedTamagochi.PlayerCarry,"check");
            StartObservation();
            Check(academyObserving && academyCamera!=null && academyCamera.Current,"Observe Class switches to the observation camera");
            for(int i=0;i<20;i++){AdvanceAcademyFrame(.5f);UpdateAcademyScene(.5f);}
            await Shot("academy-03-observe-class");
            Check(Clock()-before>9.9f && enrolA.ProgressSeconds-progress>9.9f && pet.Academy.Students.Count==4 && GardenResidents.Count(e=>e.Data.Id!=fifth.Id)==0,
                "observing keeps the lesson running: no pause, no pickup, no extra bodies");
            StopObservation();
            Check(!academyObserving && camera.Current,"leaving the observation returns to the player camera");

            // 5. Active time only: paused, loading and team choice stop the clock.
            before=Clock();paused=true;Advance(30);paused=false;
            Check(Mathf.IsEqualApprox(Clock(),before),"no academy time passes while the game is paused");
            transition=.1f;Advance(30);transition=-1;
            Check(Mathf.IsEqualApprox(Clock(),before),"no academy time passes while an area is loading");

            // 6. Learning goes on while the player is elsewhere; one physiology context (the academy).
            var phys=a.Tamagochi!.Physiology;long steps=phys.Steps;
            SwitchZone(GardenZone.Lobby);Advance(60);SwitchZone(GardenZone.Garden);
            Check(GardenResidents.All(e=>!TamagochiAcademy.AtSchool(pet,e.Data.Id)) && !friend.Visible,"in the garden the pupils have no bodies (Mori is hidden)");
            for(int i=0;i<120;i++){AdvanceAcademyFrame(.5f);StepMainTamagochi(.5f);UpdateEggs(.5f);}
            Check(phys.ActiveContext=="academy" && phys.Steps-steps==240 && phys.DuplicateRefusals==0,
                $"a pupil's physiology is stepped only by the academy (steps {phys.Steps-steps} for 240 frames, active {phys.ActiveContext})");
            Check(enrolA.ProgressSeconds>=129.9f,"the lesson progresses while the player is on the plaza and in the garden");

            // 7. The schedule turning over mid-lesson does not change a started lesson.
            pet.Academy.ActiveSeconds=AcademyConfig.Default.ScheduleSeconds-5;Advance(10);
            Check(pet.Academy.Students.All(s=>s.LessonId==TamagochiLessonCatalog.Flute && s.Status==AcademyStudentStatus.Learning),"a schedule turnover keeps every started lesson");

            // 8. Save and reload mid-lesson.
            Save();var reload=SaveStore.Load(savePath,out _);
            var saved=reload.Academy.Students.Single(s=>s.TamagochiId==a.Id);
            Check(Math.Abs(saved.ProgressSeconds-enrolA.ProgressSeconds)<.01 && saved.HomeArea=="garden" && reload.Academy.Students.Count==4 && Math.Abs(reload.Academy.ActiveSeconds-pet.Academy.ActiveSeconds)<.01,
                "save/reload keeps the clock, the four pupils, their progress and garden home");
            pet=reload;friend.Visible=true;SwitchZone(GardenZone.Garden,restoring:true);RestoreAcademyPresence();
            enrolA=TamagochiAcademy.Enrollment(pet,a.Id)!;
            Check(!friend.Visible && GardenResidents.All(e=>!TamagochiAcademy.AtSchool(pet,e.Data.Id)),"after reload the pupils are still at school, not in the garden");
            // The editor sets b's level mid-lesson (shared validation): the lesson never adds to it.
            TamagochiAcademy.ValidateEditor(TamagochiLessonCatalog.Flute,1);TamagochiAcademy.Resolve(pet,b.Id)!.Skills[TamagochiLessonCatalog.Flute]=1;

            // 9. Completion after the set time; exactly one grant each; the Tamagochi waits at school.
            Advance(AcademyConfig.Default.LessonSeconds);
            Check(pet.Academy.Students.All(s=>s.Status==AcademyStudentStatus.Completed && s.Granted) && pet.Academy.Receipts.Count==4,"every lesson completes after 600 s of active time, one receipt each");
            Check(new[]{"main",a.Id,b.Id,c.Id}.All(id=>TamagochiAcademy.Level(TamagochiAcademy.Resolve(pet,id)!,TamagochiLessonCatalog.Flute)==1),"each pupil learned the flute (level 1; the editor's level was not added to)");
            Advance(120);
            Check(pet.Academy.Receipts.Count==4 && pet.Academy.Students.Count==4 && new[]{"main",a.Id,b.Id,c.Id}.All(id=>TamagochiAcademy.Level(TamagochiAcademy.Resolve(pet,id)!,TamagochiLessonCatalog.Flute)==1),
                "finished pupils wait at school (no auto return, no next lesson, no second grant)");

            // 10. Take the Tamagochi home.
            SwitchZone(GardenZone.Lobby);SwitchZone(GardenZone.Academy);AtDesk();
            OpenAcademyDesk();UpdateAcademyScene(.1f);
            View(AcademyArt.ObserveEye+new Vector3(0,.2f,-1.2f),AcademyArt.ObserveTarget);await Shot("academy-04-lesson-finished");
            academyPupils.Select(academyPupilIds.IndexOf(a.Id));TakeTamagochiFromSchool();
            Check(heldEgg?.Data.Id==a.Id && !TamagochiAcademy.AtSchool(pet,a.Id) && GardenResidents.Length==1 && pet.Academy.Receipts.Count==4,
                "Take Tamagochi hands the finished pupil back (one body, the receipt kept)");
            SwitchZone(GardenZone.Lobby);SwitchZone(GardenZone.Garden);
            Check(heldEgg?.Data.Id==a.Id && GardenResidents.Count(e=>e.Data.Id==a.Id)==1 && pet.GardenEggs.Count(e=>e.Id==a.Id)==1,"carried back into the garden: still one record and one body");
            var spot=new Vector3(a.X,a.Y,a.Z);
            heldEgg!.Layer.LeaveHands("check");heldTamagochi=null;Node(a).Position=spot;Node(a).Layer.SetDownHere();
            Check(!Node(a).IsCarried && pet.GardenEggs.Count==eggs,"the Tamagochi is home in its garden, nothing duplicated");
            // Re-enrolling a mastered one-time lesson is refused.
            var fluteOnly=new AcademyConfig(600,1800,4,new[]{TamagochiLessonCatalog.Flute});
            Check(TamagochiAcademy.EnrollProblem(pet,a.Id,fluteOnly)?.Contains("already learned")==true,"a mastered one-time lesson cannot be booked again");
            var singingNow=new AcademyConfig(600,1800,4,new[]{TamagochiLessonCatalog.Singing});
            Check(TamagochiAcademy.EnrollProblem(pet,a.Id,singingNow)==null,"G.4: the other lesson (singing) is still open to a Tamagochi that learned the flute");

            // 11. Mori is collected the same way.
            SwitchZone(GardenZone.Lobby);SwitchZone(GardenZone.Academy);AtDesk();OpenAcademyDesk();
            academyPupils.Select(academyPupilIds.IndexOf("main"));TakeTamagochiFromSchool();
            Check(heldTamagochi==MainLayer && friend.Visible && !MoriAtSchool,"Mori comes back into the arms from the academy");
            SwitchZone(GardenZone.Lobby);SwitchZone(GardenZone.Garden);
            Check(friend.Visible && petZone==GardenZone.Garden,"Mori is back in the garden");
            EmptyHandsOfTamagochi();

            // 12. The learned flute: a personal instrument, played autonomously in the garden.
            SyncLearnedFlutes(2);
            var flutes=GardenToys.OfType<LearnedFlute>().ToArray();
            Check(flutes.Any(f=>f.OwnerId==a.Id) && flutes.Any(f=>f.OwnerId=="main") && !flutes.Any(f=>f.OwnerId==fifth.Id),"each Tamagochi that learned the flute carries its own flute; others have none");
            // (after the reload the records are the reloaded ones: look them up by id)
            var aFlute=flutes.Single(f=>f.OwnerId==a.Id);var nodeA=Node(a);var aState=nodeA.Tamagochi!;var fifthState=TamagochiAcademy.Resolve(pet,fifth.Id)!;
            Check(!aFlute.PlayerCanTake && !aFlute.UsableBy(fifthState) && aFlute.UsableBy(aState) && !aFlute.Visible,"the learned flute is the owner's only, hidden until played");
            foreach(var t in GardenToys.Where(t=>t is not LearnedFlute))t.Position+=new Vector3(80,0,80); // only the learned flute nearby
            foreach(var e in GardenResidents.Where(e=>e!=nodeA))e.Position=new(40,0,25);
            nodeA.Position=new(2,0,8);aState.Fun=15;aState.Energy=95;aState.Fullness=95;aState.SocialNeed=0;
            var items=FruitSlots().ToArray();bool played=false;
            for(float t=0;t<240 && !played;t+=.1f)
            {
                foreach(var toy in LiveGardenToys())toy.Advance(.1f);
                nodeA.Advance(.1f,items,extraToys:LiveGardenToys().ToArray());
                played=aFlute.PlayActor==nodeA;
            }
            for(int i=0;i<12 && played;i++){aFlute.Advance(.1f);nodeA.Advance(.1f,items,extraToys:LiveGardenToys().ToArray());} // a moment of play: in the paws
            if(!played)GD.Print($"ACADEMY_FLUTE_DEBUG available={aFlute.Available(nodeA,aState)} music={TamagochiToyAutonomy.For(aState).CanChooseMusic(aState)} fun={aState.Fun:0} "+
                $"dist={nodeA.Position.DistanceTo(aFlute.Position):0.00} history={aState.History.Seconds:0} activity={AdapterFor(nodeA).Coordinator.SelectedActivity}");
            Check(played && aFlute.Visible,"back in the garden the Tamagochi chooses to play its learned flute by itself (it appears in the paws)");
            camera.GlobalPosition=nodeA.Position+new Vector3(1.1f,.9f,1.6f);camera.LookAt(nodeA.Position+Vector3.Up*.25f);await Shot("academy-05-learned-flute");

            File.WriteAllText(Path.Combine(directory,"academy-check.json"),JsonSerializer.Serialize(new{passed=true,checks,log,
                academySeconds=pet.Academy.ActiveSeconds,receipts=pet.Academy.Receipts.Count},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"ACADEMY_CHECK_OK checks={checks}");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("ACADEMY_CHECK_FAILED: "+e);GetTree().Quit(1);}
    }
}
