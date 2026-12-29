using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --physiology-check (U.6): the universal physiology through the real adapters of Mori, a garden
// resident and an expedition companion. Nine identical cases per role (awake time, one update per
// step, sleep, natural wake, pickup of a sleeping Tamagochi, carried time, set-down, calm rest, critical
// needs) must give the same physiological result; then the shared set-down contract (obstacle,
// slope, outside the area, recheck), rebind during sleep and during carry, context changes, a test
// location context and the decision RNG. A synthetic profile in MORI_TEST_DIRECTORY only.
public partial class GardenGame
{
    private bool physiologyStarted;
    private int physiologyFrames;
    private void RunPhysiologyChecks(){if(physiologyStarted || ++physiologyFrames<3)return;physiologyStarted=true;CheckPhysiology();}

    private readonly record struct Meters(float Energy,float Fullness,float Fun,float Joy,float Courtship)
    {
        public static Meters Of(PetState s)=>new(s.Energy,s.Fullness,s.Fun,s.Joy,s.CourtshipReadiness);
        public Meters To(Meters after)=>new(after.Energy-Energy,after.Fullness-Fullness,after.Fun-Fun,after.Joy-Joy,after.Courtship-Courtship);
        public bool Near(Meters o,float e=.002f)=>Math.Abs(Energy-o.Energy)<=e && Math.Abs(Fullness-o.Fullness)<=e && Math.Abs(Fun-o.Fun)<=e &&
            Math.Abs(Joy-o.Joy)<=e && Math.Abs(Courtship-o.Courtship)<=e;
        public override string ToString()=>$"E{Energy:+0.000;-0.000;0} F{Fullness:+0.000;-0.000;0} Fun{Fun:+0.000;-0.000;0} J{Joy:+0.000;-0.000;0} C{Courtship:+0.000;-0.000;0}";
    }
    private sealed class PhysiologyRole
    {
        public string Name="";
        public Func<PetState> State=null!;
        public TamagochiSimulationContext Context=null!;
        public Action<float> Step=null!, HeldStep=null!;
        public Action Sleep=null!, WakeNaturally=null!, PickUp=null!, SetDown=null!;
        public object RestOwner=null!;
    }

    private async void CheckPhysiology()
    {
        try
        {
            SetPhysicsProcess(false);
            GetWindow().Title="MoriGarden — GENERATED PHYSIOLOGY TEST";
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            var failures=new List<string>();var notes=new List<string>();
            void Check(bool ok,string text){GD.Print($"PHYSIOLOGY: {(ok ? "PASS" : "FAIL")} {text}");if(!ok)failures.Add(text);}
            const float dt=1f/60;
            async Task Frames(int count){for(int f=0;f<count;f++){pet.GardenSeconds+=dt;_PhysicsProcess(dt);AuditHeldFlags("physiology-check");if(f%30==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}}
            var impacts=new Dictionary<string,ImpactResult>();
            static void Reset(PetState s){s.Energy=60;s.Fullness=80;s.Fun=70;s.Joy=50;s.CourtshipReadiness=10;}
            static Meters Reference(PetState s,TamagochiPhysiologicalState state,int frames)
            {var r=SaveStore.Snapshot(s);Reset(r);var a=Meters.Of(r);for(int i=0;i<frames;i++)r.Physiology.Apply(dt,state);return a.To(Meters.Of(r));}
            static int Disturbed(PetState s)=>s.Mood.ActiveReactions.Count(r=>r.Source.StartsWith("WakeDisturbed"));

            // A profile: Mori, one resident and one companion with the same meters and abilities.
            PetState Tamagochi(string name)=>new(){Name=name,IsEgg=false,Run=150,Bond=40,Energy=60,Fullness=80,Fun=70,Joy=50,SocialNeed=20,CourtshipReadiness=10};
            pet=Tamagochi("Mori");
            pet.GardenEggs.Add(new(){Id="phys-resident",Hatched=true,Color="Blue",X=22,Z=19,Tamagochi=Tamagochi("Resident")});
            pet.GardenEggs.Add(new(){Id="phys-companion",Hatched=true,Color="Yellow",X=-12,Z=16,Tamagochi=Tamagochi("Companion")});
            pet.GardenEggs.Add(new(){Id="phys-temp",Hatched=true,Color="Green",X=30,Z=-10,Tamagochi=Tamagochi("Temporary")});
            petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            friend.Visible=true;friend.Position=new(12,0,9);friend.ResetPhysicsInterpolation();
            var resident=GardenResidents.Single(e=>e.Data.Id=="phys-resident");
            Check(resident.Tamagochi!=null && resident.Tamagochi.CanAct && pet.CanAct,"Mori and a hatched garden resident are in the garden");

            var results=new Dictionary<string,Dictionary<string,string>>();
            var deltas=new Dictionary<string,Dictionary<string,Meters>>();
            var readiness=new Dictionary<string,string>();
            void Run(PhysiologyRole role)
            {
                var s=role.State();var row=new Dictionary<string,Meters>();
                // 1. Ordinary awake time: one update per frame, the published formulas.
                Reset(s);var before=Meters.Of(s);long steps=s.Physiology.Steps;int dup=s.Physiology.DuplicateRefusals;
                for(int i=0;i<300;i++)role.Step(dt);
                row["awake"]=before.To(Meters.Of(s));
                Check(row["awake"].Near(Reference(s,TamagochiPhysiologicalState.Awake,300)),$"{role.Name}: 5 s awake follow the published formulas ({row["awake"]})");
                Check(s.Physiology.Steps-steps==300 && s.Physiology.DuplicateRefusals==dup,$"{role.Name}: exactly one physiological update per frame ({s.Physiology.Steps-steps}/300)");
                // 2. A second call in the same context step changes nothing.
                role.Context.BeginStep();var m0=Meters.Of(s);bool first=s.Physiology.Step(role.Context,dt);var m1=Meters.Of(s);bool second=s.Physiology.Step(role.Context,dt);
                Check(first && !second && Meters.Of(s)==m1 && !m0.Equals(m1),$"{role.Name}: a repeated update in the same step is refused");
                // 3. Sleep through the role's own rest executor.
                Reset(s);role.Sleep();
                Check(s.Physiology.Resolve()==TamagochiPhysiologicalState.Sleeping && s.RestCycle.Owns(role.RestOwner),$"{role.Name}: its rest executor reports actual sleep");
                before=Meters.Of(s);for(int i=0;i<240;i++)role.Step(dt);row["sleep"]=before.To(Meters.Of(s));
                Check(row["sleep"].Near(Reference(s,TamagochiPhysiologicalState.Sleeping,240)),$"{role.Name}: 4 s asleep (+5 Energy/s, Fun kept) ({row["sleep"]})");
                // 4. Natural wake: no unpleasant event.
                int natural=s.RestCycle.NaturalWakes,disturbed=Disturbed(s),disturbedWakes=s.RestCycle.DisturbedWakes;
                role.WakeNaturally();
                Check(s.RestCycle.NaturalWakes==natural+1 && Disturbed(s)==disturbed && s.RestCycle.DisturbedWakes==disturbedWakes &&
                    s.Physiology.Resolve()==TamagochiPhysiologicalState.Awake,$"{role.Name}: natural wake is awake at once and not unpleasant ({s.RestCycle.Phase})");
                s.RestCycle.Finish(role.RestOwner);
                // 5. Picked up while asleep: the carry contract wakes once.
                role.Sleep();disturbed=Disturbed(s);disturbedWakes=s.RestCycle.DisturbedWakes;
                role.PickUp();
                Check(s.Carry.Held && s.Carry.WokeOnPickup && s.RestCycle.DisturbedWakes==disturbedWakes+1 && Disturbed(s)==disturbed+1 && !s.RestCycle.Active &&
                    s.Physiology.Resolve()==TamagochiPhysiologicalState.Held,$"{role.Name}: pickup of a sleeping Tamagochi ends sleep with exactly one WakeDisturbed");
                // 6. Carried time: the awake formulas, the held time.
                Reset(s);before=Meters.Of(s);double held=s.Carry.HeldSeconds;
                for(int i=0;i<120;i++)role.HeldStep(dt);row["held"]=before.To(Meters.Of(s));
                Check(row["held"].Near(Reference(s,TamagochiPhysiologicalState.Held,120)) && Math.Abs(s.Carry.HeldSeconds-held-2)<.02,$"{role.Name}: 2 s carried ({row["held"]}, held {s.Carry.HeldSeconds-held:0.00} s)");
                Check(Disturbed(s)==disturbed+1,$"{role.Name}: carrying raises no further WakeDisturbed");
                // 7. Set down: autonomy again.
                role.SetDown();
                Check(!s.Carry.Held && s.Physiology.Resolve()==TamagochiPhysiologicalState.Awake && s.Carry.LastSetDown=="set down",$"{role.Name}: set-down returns to autonomy (held {s.Carry.Held}, {s.Physiology.Resolve()}, rest {s.RestCycle.Kind}/{s.RestCycle.Phase}, set-down {s.Carry.LastSetDown})");
                // 8. Calm rest through the shared contract.
                Reset(s);s.RestCycle.Enter(role.RestOwner,TamagochiRestKind.CalmRest,TamagochiRestPhase.Resting,"check");
                before=Meters.Of(s);for(int i=0;i<180;i++)role.Step(dt);row["calm"]=before.To(Meters.Of(s));
                Check(row["calm"].Near(Reference(s,TamagochiPhysiologicalState.Resting,180)),$"{role.Name}: 3 s calm rest (awake drain + 0.15/s) ({row["calm"]})");
                s.RestCycle.Release(role.RestOwner);
                // 9. Critical needs: the shared classification; sleep readiness by context parameters.
                s.Energy=10;s.Fullness=10;
                Check(TamagochiRestPolicy.CriticalFatigue(s) && TamagochiRestPolicy.CriticalHunger(s),$"{role.Name}: critical fatigue and hunger from the shared needs");
                string tiredReason=TamagochiRestPolicy.SleepReadiness(s,role.Context.Rest).Reason;s.Energy=50;
                readiness[role.Name]=tiredReason+" / "+TamagochiRestPolicy.SleepReadiness(s,role.Context.Rest).Reason;
                Reset(s);
                deltas[role.Name]=row;results[role.Name]=row.ToDictionary(p=>p.Key,p=>p.Value.ToString());
            }

            // ---- Mori: StepMoriPhysiology is its garden adapter (the _Process step).
            Run(new PhysiologyRole{Name="Mori",State=()=>pet,Context=GardenPhysiology,RestOwner=moriRest,
                Step=StepMoriPhysiology,HeldStep=StepMoriPhysiology,
                Sleep=()=>{moriRest.Cancel();sleeping=true;napRemaining=35;},
                WakeNaturally=()=>moriRest.Wake(pet),
                PickUp=()=>{StandBesideForPickup(friend,friend.Position);Interact();},
                SetDown=()=>ReleaseMori(false)});
            // ---- A resident: the garden loop's step, Hold and Release.
            Run(new PhysiologyRole{Name="Resident",State=()=>resident.Tamagochi!,Context=GardenPhysiology,RestOwner=resident.PhysiologyRestOwner,
                Step=d=>{GardenPhysiology.BeginStep();resident.GardenPhysiology=GardenPhysiology;resident.PhysiologyFixtureStep(d);resident.GardenPhysiology=null;},
                HeldStep=d=>resident.Hold(resident.Position,false,d),
                Sleep=resident.PhysiologyFixtureSleep,WakeNaturally=resident.PhysiologyFixtureWake,
                PickUp=()=>resident.Hold(resident.Position+Vector3.Up*.6f,false,dt),
                SetDown=()=>resident.Release(Vector3.Zero,false)});

            // ---- Set-down contract in the garden (real collision, real body size).
            var space=GetWorld3D().DirectSpaceState;var size=TamagochiBodySize.Of(friend);
            var exclude=new Godot.Collections.Array<Rid>{player.GetRid(),friend.GetRid()};
            var gardenArea=new GardenSetDownArea(this);
            Vector3? Find(ITamagochiSetDownArea area,Func<string?,bool> wanted,Vector3 centre,float radius)
            {
                for(float r=0;r<=radius;r+=.5f)for(float a=0;a<Mathf.Tau;a+=r<.1f ? 10 : .5f/Math.Max(r,.5f))
                {var p=centre+new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r);if(wanted(TamagochiSetDown.Check(space,size,p,area,exclude,OtherTamagochi(friend),out _)))return p;}
                return null;
            }
            player.Position=friend.Position+Vector3.Left*1.2f;
            var blocked=Find(gardenArea,r=>r=="inside a wall, rock or log",friend.Position,40);
            Check(blocked!=null,$"found an obstacle in the garden ({blocked})");
            if(blocked is {} obstacle)
            {
                var point=SafeTamagochiSetDown(friend,pet,obstacle);
                Check(LastSetDown is {AsWanted:false} && TamagochiSetDown.Check(space,size,point,gardenArea,exclude,OtherTamagochi(friend),out _)==null && pet.Carry.LastRefusal.StartsWith("inside"),
                    $"a set-down point inside an obstacle is replaced by a valid one ({LastSetDown?.Reason})");
            }
            var steep=Find(gardenArea,r=>r=="surface too steep",friend.Position,45);
            if(steep is {} slope)
            {
                var point=SafeTamagochiSetDown(friend,pet,slope);
                Check(LastSetDown is {AsWanted:false} && TamagochiSetDown.Check(space,size,point,gardenArea,exclude,OtherTamagochi(friend),out _)==null,$"a too steep set-down point is replaced ({LastSetDown?.Reason})");
            }
            else notes.Add("no surface steeper than 35° in the garden; slope checked in Windfall Meadow");
            {
                var point=SafeTamagochiSetDown(friend,pet,new(400,0,400));
                Check(LastSetDown is {AsWanted:false} && TamagochiSetDown.Check(space,size,point,gardenArea,exclude,OtherTamagochi(friend),out _)==null && point.Length()<120,
                    $"a point outside the area becomes the nearest valid point ({point}, {LastSetDown?.Reason})");
            }
            var clear=Find(gardenArea,r=>r==null,friend.Position+Vector3.Right*1.5f,6);
            Check(clear!=null,"found free ground for a set-down");
            if(clear is {} free)
            {
                var first=SafeTamagochiSetDown(friend,pet,free);bool asWanted=LastSetDown?.AsWanted==true;
                resident.Position=first;resident.ResetPhysicsInterpolation();
                var again=SafeTamagochiSetDown(friend,pet,first);
                Check(asWanted && LastSetDown is {AsWanted:false} && LastSetDown.Reason.StartsWith("another Tamagochi") && again.DistanceTo(first)>.2f,
                    $"the recheck before release finds the place taken and chooses another ({LastSetDown?.Reason})");
            }

            // ---- Rebind during sleep (the editor path): runtime kept, the old state never updates.
            {
                moriRest.Cancel();sleeping=true;napRemaining=35;
                var old=pet;var edited=SaveStore.Snapshot(pet);edited.Energy=33;edited.KeepCurrentRuntimeFrom(old);pet=edited;RebindGardenExecutors("main",pet);
                Check(sleeping && Math.Abs(pet.Energy-33)<.001f,"rebind during sleep keeps Mori asleep with the editor's Energy");
                StepMoriPhysiology(1);GardenPhysiology.BeginStep();
                Check(Math.Abs(pet.Energy-38)<.001f && !old.Physiology.Step(GardenPhysiology,1),"the new state sleeps on (+5) and the replaced state never updates");
                moriRest.Wake(pet);pet.RestCycle.Finish(moriRest);
            }

            // ---- Decision RNG: presentation frames consume none of it.
            {
                GD.Seed(4242);float expected=GD.Randf();GD.Seed(4242);
                sleeping=true;for(int i=0;i<90;i++)AdvanceVisualCheck(friendArt,dt);
                moriRest.Wake(pet);pet.RestCycle.Finish(moriRest);for(int i=0;i<90;i++)AdvanceVisualCheck(friendArt,dt);
                Check(GD.Randf()==expected,"visual updates (sleep pose, idle) do not consume the decision RNG");
            }

            // ---- A test location context: only its parameters differ.
            {
                var lake=new TamagochiSimulationContext("test-lake",new TamagochiRestContext("test-lake",50,null,0,false,"Lake: not tired enough"));
                var s=resident.Tamagochi!;bool lakeActive=true;s.Physiology.Enter(lake,()=>lakeActive);
                resident.PhysiologyFixtureSleep();Reset(s);lake.BeginStep();s.Physiology.Step(lake,1);
                GardenPhysiology.BeginStep();bool gardenRefused=!s.Physiology.Step(GardenPhysiology,1);
                Check(Math.Abs(s.Energy-65)<.001f && gardenRefused && s.Physiology.ActiveContext=="test-lake","a new test context steps the same physiology (sleep +5) and owns the Tamagochi exclusively");
                Check(TamagochiRestPolicy.SleepReadiness(45,lake.Rest).Allowed && TamagochiRestPolicy.SleepReadiness(55,lake.Rest).Reason=="Lake: not tired enough","its sleep readiness comes from its own parameters");
                lakeActive=false;resident.PhysiologyFixtureWake();s.RestCycle.Finish(resident.PhysiologyRestOwner);
                GardenPhysiology.BeginStep();Check(s.Physiology.Step(GardenPhysiology,dt) && s.Physiology.ActiveContext=="garden","leaving the test context returns the Tamagochi to the garden");
            }

            // ---- U.6 FIX: impacts and held flags in the garden.
            await CheckPhysiologyFixGarden(Check,notes,resident,Frames,impacts);

            // ---- Expedition: the companion through its team.
            pet.Expedition.LastTeamIds=new(){"phys-companion"};
            travel.ExpeditionArea=WorldCatalog.Meadow;carrying=false;
            SwitchZone(GardenZone.Expedition,restoring:true);
            await Frames(10);
            SetPhysicsProcess(false);
            var team=expeditionTeam!;var member=team.Members.Single();var companionEntry=pet.GardenEggs.Single(e=>e.Id=="phys-companion");
            Check(ReferenceEquals(member.Pet.State,companionEntry.Tamagochi),"the companion is the same Tamagochi state (no copy)");
            Check(member.Pet.State.Physiology.ActiveContext==team.Physiology.Name,$"the expedition owns the companion's updates ({member.Pet.State.Physiology.ActiveContext})");
            {
                var s=member.Pet.State;int foreign=s.Physiology.ForeignRefusals;GardenPhysiology.BeginStep();
                Check(!s.Physiology.Step(GardenPhysiology,dt) && s.Physiology.ForeignRefusals==foreign+1,"the garden cannot update a companion on an expedition (no double time)");
            }
            Run(new PhysiologyRole{Name="Companion",State=()=>member.Pet.State,Context=team.Physiology,RestOwner=member,
                Step=d=>{team.Physiology.BeginStep();member.PhysiologyFixtureStep(d);},
                HeldStep=d=>{team.Physiology.BeginStep();member.StepHeld(d);},
                Sleep=member.PhysiologyFixtureSleep,
                WakeNaturally=()=>member.SetIntent(ExpeditionIntent.Observe,member.Body.Position,1),
                PickUp=()=>team.Hold(member),
                SetDown=()=>member.EndHeld(member.Body.Position)});

            // Rebind during carry: the same carry continues on the new state.
            {
                team.Hold(member);var old=member.Pet.State;int pickups=old.Carry.Pickups;
                var copy=SaveStore.Snapshot(old);copy.KeepCurrentRuntimeFrom(old);companionEntry.Tamagochi=copy;team.RefreshStates(pet);
                Check(ReferenceEquals(member.Pet.State,copy) && copy.Carry.HeldBy(ImportedTamagochi.PlayerCarry) && copy.Carry.Pickups==pickups,"rebind during carry keeps the carry");
                long steps=copy.Physiology.Steps;team.Physiology.BeginStep();member.StepHeld(dt);
                Check(copy.Physiology.Steps==steps+1 && !old.Physiology.Step(team.Physiology,dt),"the carried new state updates; the replaced one never does");
                team.Hold(member);Check(copy.Carry.Pickups==pickups,"carrying on (a moved area) is no second pickup");
                member.EndHeld(member.Body.Position);
            }
            // U.6 FIX: companion landing, sleep from TamagochiNeeds, critical hunger, held flag on rebind.
            await CheckPhysiologyFixExpedition(Check,notes,team,member,Frames,impacts);

            // A steep surface in the meadow, if the garden had none.
            if(steep==null)
            {
                var meadowArea=new ExpeditionSetDownArea(team.Navigation);var bodySize=TamagochiBodySize.Of(member.Body);
                var ex=new Godot.Collections.Array<Rid>{player.GetRid(),member.Body.GetRid()};Vector3? found=null;space=GetWorld3D().DirectSpaceState;
                for(float x=-60;x<80 && found==null;x+=1)for(float z=-70;z<60 && found==null;z+=1)
                {var p=new Vector3(x,team.Navigation.Height(x,z),z);if(TamagochiSetDown.Check(space,bodySize,p,meadowArea,ex,OtherTamagochi(member.Body),out _)=="surface too steep")found=p;}
                if(found is {} meadowSlope)
                {
                    player.Position=member.Body.Position+Vector3.Left*1.2f;
                    var point=SafeTamagochiSetDown(member.Body,member.Pet.State,meadowSlope);
                    Check(LastSetDown is {AsWanted:false} && TamagochiSetDown.Check(space,bodySize,point,meadowArea,ex,OtherTamagochi(member.Body),out _)==null,
                        $"a too steep set-down point is replaced by a valid one ({LastSetDown?.Reason})");
                }
                else notes.Add("no surface steeper than 35° found in Windfall Meadow either");
            }

            // ---- Back to the garden: the trip ends, the garden updates the companion again.
            {
                var s=companionEntry.Tamagochi!;
                petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
                long steps=s.Physiology.Steps;int duplicates=s.Physiology.DuplicateRefusals;
                await Frames(30);
                Check(s.Physiology.ActiveContext=="garden" && s.Physiology.Steps-steps==30 && s.Physiology.DuplicateRefusals==duplicates,
                    $"after the trip the garden loop updates the Tamagochi once per frame ({s.Physiology.ActiveContext}, {s.Physiology.Steps-steps}/30 steps)");
            }

            // ---- The same results for every role.
            foreach(var key in new[]{"awake","sleep","held","calm"})
                Check(deltas["Mori"][key].Near(deltas["Resident"][key]) && deltas["Resident"][key].Near(deltas["Companion"][key]),
                    $"{key}: Mori, resident and companion give the same physiological result");
            Check(heldAuditFrames>0 && heldAuditMismatches==0,"every audited frame: each adapter's held flag equals Carry.Held ("+HeldAuditSummary+")");
            Check(readiness["Mori"]==readiness["Resident"] && readiness["Companion"]!=readiness["Mori"],$"sleep readiness differs only by explicit context parameters ({readiness["Mori"]} | {readiness["Companion"]})");

            File.WriteAllText(Path.Combine(directory,"physiology-check.json"),JsonSerializer.Serialize(new{passed=failures.Count==0,failures,notes,results,readiness,
                impacts=impacts.ToDictionary(p=>p.Key,p=>new{joy=p.Value.Joy,upsets=p.Value.Upsets,source=p.Value.Source,shown=p.Value.Shown}),heldAudit=HeldAuditSummary},new JsonSerializerOptions{WriteIndented=true}));
            if(failures.Count>0){GD.PushError("PHYSIOLOGY_FAILED: "+string.Join(" | ",failures));GetTree().Quit(1);return;}
            GD.Print("PHYSIOLOGY_OK: Mori, resident and companion share one physiology (9 cases), set-down contract, rebind in sleep and carry, context ownership, test location, decision RNG untouched; U.6 FIX: impacts, held flags as views ("+HeldAuditSummary+"), expedition sleep from TamagochiNeeds, critical hunger");
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError("PHYSIOLOGY_FAILED: "+error);GetTree().Quit(1);}
    }
}

public partial class GardenEgg
{
    internal object PhysiologyRestOwner=>rest;
    internal void PhysiologyFixtureStep(float dt)=>StepPhysiology(dt);
    internal void PhysiologyFixtureSleep(){rest.Cancel();autonomy.FallAsleep(Data.Tamagochi);}
    internal void PhysiologyFixtureWake()=>rest.Wake(Data.Tamagochi);
}

internal sealed partial class ExpeditionCompanion
{
    internal void PhysiologyFixtureStep(float dt)=>Layer.AdvanceUncontrolledFrame(dt);
    internal void PhysiologyFixtureSleep()
    {
        Pet.State.RestCycle.Enter(this,TamagochiRestKind.Sleep,TamagochiRestPhase.Sleeping,"check");
        lying=true;Intent=ExpeditionIntent.Sleep;Remaining=0;
    }
}
