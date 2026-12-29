using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --player-actions-check (FIX.U7B): the player's actions on a Tamagochi through the real adapters of
// Mori, a garden resident and an expedition companion.
//  1. The call (Q): the measured approach pace from 3, 8 and 15 m for the three roles with the same
//     Run/RunAbility, three seeds. MORI_PLAYER_ACTIONS_MEASURE_ONLY=1 only measures and writes the
//     table (the "before" run on the unfixed build).
//  2. Pickup, set-down and throw for all three roles (impulse, Distress, landing, cancelled actions,
//     released reservations, no orphans).
//  3. The roster: the expedition list is the garden's residents; a Tamagochi created from the editor on an
//     expedition gets no node in the expedition world and appears once in the garden; a resident saved
//     inside the world's geometry is placed through the shared set-down contract.
// A generated in-memory profile in MORI_TEST_DIRECTORY only.
public partial class GardenGame
{
    private bool playerActionsStarted;
    private int playerActionsFrames;
    private void RunPlayerActionsChecks(){if(playerActionsStarted || ++playerActionsFrames<3)return;playerActionsStarted=true;CheckPlayerActions();}

    internal sealed record CallMeasure(string Role,int Seed,int RunPoints,int RunAbility,float Distance,float WalkPace,float RunPace,
        float MaxSpeed,float MeanSpeed,float SprintShare,float Seconds,bool Arrived,float MaxWhileAnswering=0,float AnswerSeconds=0);

    private static PetState PlayerActionState(string name,int runPoints)
    {
        var state=new PetState{Name=name,Fullness=90,Energy=90,Fun=60,Joy=70,SocialNeed=10,Bond=80,Sociability=20,
            ActivityPreference=5,Personality=new(),PersonalitySchemaVersion=1};
        state.EnsureStatisticsTree();state.Stat("Run").Points=runPoints;
        return state;
    }

    private async void CheckPlayerActions()
    {
        try
        {
            SetPhysicsProcess(false);
            GetWindow().Title="MoriGarden — GENERATED PLAYER ACTIONS TEST";
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            bool measureOnly=OS.GetEnvironment("MORI_PLAYER_ACTIONS_MEASURE_ONLY")=="1";
            var failures=new List<string>();
            void Check(bool ok,string text){GD.Print($"PLAYER_ACTIONS: {(ok ? "PASS" : "FAIL")} {text}");if(!ok)failures.Add(text);}
            const float dt=1f/60;

            // ---- 1. The call: measured pace per role, seed, Run/RunAbility and distance.
            var measures=new List<CallMeasure>();
            int[] seeds={1450,31,172};int[] runs={57,188,1320,3266};float[] distances={3,8,15};
            async Task GardenFixture(int runPoints)
            {
                CancelSharedSessions("Fixture reset");casualSocial.Cancel();introductions.Cancel();ballGame.Cancel();musicGroup.Cancel();moriPillar.Cancel();
                pet=PlayerActionState("Mori",runPoints);pet.GardenEggs.Clear();
                pet.GardenEggs.Add(new(){Id="pa-bea",Hatched=true,Color="White",X=60,Z=40,Tamagochi=PlayerActionState("Bea",runPoints)});
                petZone=GardenZone.Garden;carrying=false;heldEgg=null;callTime=0;mainActivity=null;sleeping=false;moriInFlight=false;following=false;
                SwitchZone(GardenZone.Garden,restoring:true);
                friend.Visible=true;tamagochiMotion.Reset();tamagochiMotion.StopCliffRoute();
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            CallMeasure Measure(string role,int seed,PetState state,float distance,Func<Vector3> position,Func<float> speed,Func<bool> sprinting,Action step,Vector3 player,Func<bool>? answering=null)
            {
                float max=0,sprint=0,moving=0,travelled=0,seconds=0,maxAnswering=0,answer=0;var last=position();bool arrived=false;
                for(int f=0;f<60*25;f++)
                {
                    step();seconds+=dt;
                    var now=position();var d=now-last;d.Y=0;last=now;travelled+=d.Length();
                    float v=speed();max=Mathf.Max(max,v);if(v>.1f)moving+=dt;if(sprinting())sprint+=dt;
                    if(answering?.Invoke()==true){maxAnswering=Mathf.Max(maxAnswering,v);answer+=dt;}
                    var gap=now-player;gap.Y=0;
                    if(gap.Length()<1.7f){arrived=true;break;}
                }
                return new(role,seed,state.Run,state.RunAbility,distance,TamagochiWalkingPace.Evaluate(state.Run,state.RunAbility,false),
                    TamagochiWalkingPace.Evaluate(state.Run,state.RunAbility,true),max,moving>0 ? travelled/moving : 0,moving>0 ? sprint/moving : 0,seconds,arrived,maxAnswering,answer);
            }
            var start=new Vector3(14,0,16);
            foreach(int seed in seeds)foreach(int run in runs)foreach(float distance in distances)
            {
                // Mori in the garden.
                GD.Seed((ulong)seed);await GardenFixture(run);
                friend.Position=start;friend.Rotation=new(0,Mathf.Pi/2,0);friend.ResetPhysicsInterpolation();
                player.Position=start+Vector3.Right*distance;
                CallTamagochi();
                measures.Add(Measure("Mori",seed,pet,distance,()=>friend.Position,()=>tamagochiMotion.GroundSpeed,()=>tamagochiMotion.Sprinting,()=>{StepMoriPhysiology(dt);MoveFriend(dt);},player.Position,()=>following && callTime>0));
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                // A garden resident (Mori stays away: not visible, he does not answer).
                GD.Seed((ulong)seed);await GardenFixture(run);
                friend.Visible=false;var bea=GardenResidents.Single(e=>e.Data.Id=="pa-bea");
                bea.Position=start;bea.Rotation=new(0,Mathf.Pi/2,0);bea.ResetPhysicsInterpolation();
                player.Position=start+Vector3.Right*distance;
                CallTamagochi();
                measures.Add(Measure("Resident",seed,bea.Tamagochi!,distance,()=>bea.Position,()=>bea.Motion.GroundSpeed,()=>bea.Motion.Sprinting,()=>UpdateEggs(dt),player.Position,()=>bea.CalledByPlayer));
                friend.Visible=true;
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            // An expedition companion with the same states, on a straight safe line of the meadow.
            foreach(int seed in seeds)foreach(int run in runs)foreach(float distance in distances)
            {
                GD.Seed((ulong)seed);await GardenFixture(run);
                pet.Expedition.LastTeamIds=new(){"pa-bea"};
                travel.ExpeditionArea=WorldCatalog.Meadow;carrying=false;
                SwitchZone(GardenZone.Expedition,restoring:true);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                var team=expeditionTeam!;var nav=team.Navigation;var member=team.Members.Single(m=>m.Pet.Id=="pa-bea");
                var line=StraightExpeditionLine(nav,15.5f) ?? throw new Exception("no straight safe line of 15.5 m on the meadow");
                member.Body.Position=line.From;member.Body.ResetPhysicsInterpolation();member.SetIntent(ExpeditionIntent.Observe,line.From,4);
                var target=nav.Nearest(line.From+line.Direction*distance);
                player.Position=target;
                team.Command("Call",target);
                var motion=member.MotionForCheck;
                measures.Add(Measure("Companion",seed,member.Pet.State,distance,()=>member.Body.Position,()=>motion.GroundSpeed,()=>motion.Sprinting,
                    ()=>team.Step(dt,target,camera),target,()=>member.AnsweringCall));
                petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            var table=measures.Select(m=>$"{m.Role,-9} seed {m.Seed,4} Run {m.RunPoints,3} ability {m.RunAbility,3} d {m.Distance,2:0} | walk {m.WalkPace:0.00} run {m.RunPace:0.00} | max {m.MaxSpeed:0.00} mean {m.MeanSpeed:0.00} sprint {m.SprintShare:0.00} | {m.Seconds:0.0} s {(m.Arrived ? "arrived" : "NOT ARRIVED")} | answering {m.AnswerSeconds:0.0} s max {m.MaxWhileAnswering:0.00}").ToArray();
            foreach(var row in table)GD.Print("PLAYER_ACTIONS_CALL: "+row);
            File.WriteAllLines(Path.Combine(directory,"call-pace.txt"),table);
            File.WriteAllText(Path.Combine(directory,"call-pace.json"),JsonSerializer.Serialize(measures,new JsonSerializerOptions{WriteIndented=true}));
            if(measureOnly){GD.Print("PLAYER_ACTIONS_MEASURED: "+measures.Count+" call approaches");GetTree().Quit();return;}

            // ---- The call: the same pace in the garden and on the expedition for the same Run/RunAbility.
            foreach(var group in measures.GroupBy(m=>(m.Seed,m.RunPoints,m.Distance)))
            {
                var rows=group.ToDictionary(m=>m.Role);
                var mori=rows["Mori"];var resident=rows["Resident"];var companion=rows["Companion"];
                float walk=mori.WalkPace;
                // While answering the call; afterwards an expedition companion left far behind may regroup
                // at the team's travel pace (the Follow order), which is not the call.
                Check(Math.Abs(mori.MaxWhileAnswering-resident.MaxWhileAnswering)<.02f && companion.MaxWhileAnswering<=walk+.02f && mori.MaxWhileAnswering<=walk+.02f &&
                    companion.AnswerSeconds>0 && mori.AnswerSeconds>0 && resident.AnswerSeconds>0,
                    $"call seed {group.Key.Seed} Run {group.Key.RunPoints} d {group.Key.Distance}: walking pace for all roles while answering (max Mori {mori.MaxWhileAnswering:0.00}, resident {resident.MaxWhileAnswering:0.00}, companion {companion.MaxWhileAnswering:0.00}, walk {walk:0.00}, run {mori.RunPace:0.00})");
                Check((mori.SprintShare>0)==(companion.SprintShare>0) || Math.Abs(mori.SprintShare-companion.SprintShare)<.35f,
                    $"call seed {group.Key.Seed} Run {group.Key.RunPoints} d {group.Key.Distance}: the same sprint presentation rule (Mori {mori.SprintShare:0.00}, companion {companion.SprintShare:0.00})");
            }
            Check(measures.Where(m=>m.RunAbility<650).All(m=>m.SprintShare==0),"no sprint presentation below RunAbility 650 in any role (TamagochiWalkingPace.Sprints)");

            async Task Frames(int count){for(int f=0;f<count;f++){pet.GardenSeconds+=dt;_PhysicsProcess(dt);AuditHeldFlags("player-actions-check");if(f%30==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}}
            async Task<int> FramesUntil(Func<bool> done,int limit){int f=0;while(f<limit && !done()){await Frames(1);f++;}return f;}
            float Floor(Vector3 at)
            {
                var hit=GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.5f,at+Vector3.Down*3,1,new(){player.GetRid()}));
                return hit.Count>0 ? ((Vector3)hit["position"]).Y : float.NaN;
            }
            var throws=new Dictionary<string,object>();
            var joyDrops=new Dictionary<string,float>();
            var careRecords=new Dictionary<string,int>();
            int Care(PetState s)=>s.History.Events.Count(e=>e.Source=="player-care");

            // ---- 2a. Garden: Mori and a resident picked up mid-walk, then thrown.
            {
                await GardenFixture(1320);
                pet.GardenEggs.Single().X=16.5f;pet.GardenEggs.Single().Z=16;
                SwitchZone(GardenZone.Garden,restoring:true);await Frames(3);
                friend.Position=new(14,0,16);friend.ResetPhysicsInterpolation();
                var bea=GardenResidents.Single();bea.Position=new(14,0,17.3f);bea.Rotation=friend.Rotation;bea.ResetPhysicsInterpolation();
                foreach(var s in new[]{pet,bea.Tamagochi!}){s.SocialNeed=90;s.Sociability=90;s.Fun=20;s.Energy=80;s.Fullness=80;}
                player.Position=new(40,0,30);player.ResetPhysicsInterpolation();callTime=0;releasePose=0;following=false;
                var actors=BallParticipants().OrderBy(c=>c.Id=="main" ? 0 : 1).ToArray();
                foreach(var c in actors){AdapterFor(c.Actor).Begin(0,c.Pet,ActivityContext,false,false,false,false);AdapterFor(c.Actor).Coordinator.Suspend("");ImportedTamagochi.ClearActionPause(c.Art);}
                bool walk=introductions.TryStart(pet,actors[0],actors[1]);
                Check(walk,"an introduction of Mori and the resident starts (the shared action the pickup must cancel)");
                await Frames(10);

                // Mori: pickup cancels the walk for both; the throw goes through Distress.
                StandBesideForPickup(friend,friend.Position);Interact();await Frames((int)(PickupDuration/dt)+5);
                Check(carrying && pet.Carry.Held && !introductions.Active && !GardenSocialUses(friend) && !GardenSocialUses(bea) &&
                    pet.SocialSelection.Journal.LastOrDefault() is {Kind:"Interrupted"} a && bea.Tamagochi!.SocialSelection.Journal.LastOrDefault() is {Kind:"Interrupted"} b && a.Detail==b.Detail,
                    $"Mori picked up: carried, the shared introduction ended the same way for both ({pet.SocialSelection.Journal.LastOrDefault()?.Detail})");
                float joy=pet.Joy;int upsets=moriImpact.Upsets,care=Care(pet);
                throwForCheck=true;Interact();throwForCheck=null;
                Check(moriInFlight && tossedMori && !carrying && !pet.Carry.Held && pet.Carry.LastSetDown=="thrown",$"Mori thrown: released as thrown, in the air (release '{pet.Carry.LastSetDown}')");
                int flight=await FramesUntil(()=>!moriInFlight,600);
                bool lying=moriDistress.Busy;
                Check(!moriInFlight && lying && moriImpact.Upsets==upsets+1 && Math.Abs(friend.Position.Y-Floor(friend.Position))<.12f && EmbeddedIn(friend,.08f).Length==0,
                    $"Mori landed after {flight} frames: lying (Distress) {lying}, one Thrown upset ({moriImpact.Upsets-upsets}, {moriImpact.LastSource}), on the ground ({friend.Position}, floor {Floor(friend.Position):0.00}, inside {string.Join(",",EmbeddedIn(friend,.08f))})");
                joyDrops["Mori"]=joy-pet.Joy;careRecords["Mori"]=Care(pet)-care;
                await FramesUntil(()=>!moriDistress.Busy,600);
                Check(!moriDistress.Busy && Reservations.ActiveFor("main")==0 && SharedSessions.For("main")==null,"Mori: the reaction ends; no reservation or shared session left");
                throws["Mori"]=new{flight,lying,landed=friend.Position.ToString()};

                // The resident: the same pickup and throw.
                StandBesideForPickup(bea,bea.Position);Interact();await Frames((int)(PickupDuration/dt)+5);
                Check(heldEgg==bea && bea.IsCarried && bea.Tamagochi!.Carry.Held,"the resident picked up");
                joy=bea.Tamagochi!.Joy;upsets=bea.Impact.Upsets;care=Care(bea.Tamagochi);
                throwForCheck=true;Interact();throwForCheck=null;
                Check(bea.InFlight && heldEgg==null && !bea.Tamagochi.Carry.Held && bea.Tamagochi.Carry.LastSetDown=="thrown","the resident thrown: released as thrown, in the air");
                flight=await FramesUntil(()=>!bea.InFlight,600);
                lying=bea.Distressed;
                Check(!bea.InFlight && lying && bea.Impact.Upsets==upsets+1 && Math.Abs(bea.Position.Y-Floor(bea.Position))<.12f && EmbeddedIn(bea,.08f).Length==0,
                    $"the resident landed after {flight} frames: lying (Distress), one Thrown upset, on the ground ({bea.Position})");
                joyDrops["Resident"]=joy-bea.Tamagochi.Joy;careRecords["Resident"]=Care(bea.Tamagochi)-care;
                await FramesUntil(()=>!bea.Distressed,600);
                Check(!bea.Distressed && Reservations.ActiveFor("pa-bea")==0 && SharedSessions.For("pa-bea")==null,"the resident: the reaction ends; no reservation or shared session left");
                throws["Resident"]=new{flight,lying,landed=bea.Position.ToString()};

                // Set down (no throw) for both.
                StandBesideForPickup(friend,friend.Position);Interact();await Frames((int)(PickupDuration/dt)+5);
                throwForCheck=false;Interact();throwForCheck=null;await Frames((int)(SetDownDuration/dt)+20);
                Check(!carrying && !pet.Carry.Held && pet.Carry.LastSetDown=="set down" && !moriInFlight && Math.Abs(friend.Position.Y-Floor(friend.Position))<.12f,"Mori set down on the ground");
                StandBesideForPickup(bea,bea.Position);Interact();await Frames((int)(PickupDuration/dt)+5);
                throwForCheck=false;Interact();throwForCheck=null;await Frames((int)(SetDownDuration/dt)+60);
                Check(heldEgg==null && !bea.IsCarried && bea.Tamagochi.Carry.LastSetDown=="set down" && !bea.InFlight,"the resident set down");
            }

            // ---- 2b. Expedition: a companion picked up while thinking, thrown, landing, reaction.
            {
                await GardenFixture(1320);
                pet.GardenEggs.Add(new(){Id="pa-cid",Hatched=true,Color="Black",X=60,Z=38,Tamagochi=PlayerActionState("Cid",1320)});
                pet.Expedition.LastTeamIds=new(){"pa-bea","pa-cid"};
                travel.ExpeditionArea=WorldCatalog.Meadow;carrying=false;
                SwitchZone(GardenZone.Expedition,restoring:true);await Frames(10);
                var team=expeditionTeam!;var nav=team.Navigation;
                var line=StraightExpeditionLine(nav,15.5f)!.Value;
                var pal=team.Members.Single(m=>m.Pet.Id=="pa-bea");var palState=pal.Pet.State;
                pal.Body.Position=line.From;pal.Body.ResetPhysicsInterpolation();
                pal.SetIntent(ExpeditionIntent.Explore,pal.Body.Position+line.Direction*3,10,idea:true);
                await Frames(5);
                var action=pal.Action;
                player.Position=pal.Body.Position-line.Direction*1.1f;player.ResetPhysicsInterpolation();Face(pal.Body.Position);await Frames(2);
                Check(NearestPickup()==pal.Body,"the companion is offered for pickup");
                Interact();await Frames((int)(PickupDuration/dt)+5);
                Check(pal.Held && heldCompanion==pal && !TamagochiDecisionEngine.OwnsThought(palState,pal) && action!=null && action.Outcome==TamagochiActionOutcome.Interrupted,
                    $"the companion picked up: held, its thought and action ended ({action?.Outcome}: {action?.EndReason})");
                float joy=palState.Joy;int upsets=pal.Impact.Upsets,care=Care(palState);
                throwForCheck=true;Interact();throwForCheck=null;
                Check(pal.InFlight && !pal.Held && heldCompanion==null && palState.Carry.LastSetDown=="thrown" && pal.Throws==1,
                    $"the companion thrown: released as thrown, in the air (release '{palState.Carry.LastSetDown}')");
                int flight=await FramesUntil(()=>!pal.InFlight,600);
                bool lying=pal.Distressed;
                Check(!pal.InFlight && lying && pal.Landings==1 && pal.Impact.Upsets==upsets+1 && nav.Safe(pal.Body.Position) && EmbeddedIn(pal.Body,.08f).Length==0,
                    $"the companion landed after {flight} frames: lying (Distress), one Thrown upset, on safe ground ({pal.Body.Position})");
                Check(pal.Art is ImportedTamagochi art && art.PoseKind==TamagochiPoseKind.Distress,$"the landing pose belongs to Distress ({(pal.Art as ImportedTamagochi)?.PoseKind})");
                joyDrops["Companion"]=joy-palState.Joy;careRecords["Companion"]=Care(palState)-care;
                int reaction=await FramesUntil(()=>!pal.Distressed,900);
                Check(!pal.Distressed && Reservations.ActiveFor("pa-bea")==0 && team.Shared.For("pa-bea")==null && !team.Discoveries.HasSession(pal),
                    $"the companion: the reaction ends after {reaction} frames; no reservation, shared session or discovery left");
                await Frames(240);
                Check(pal.Body.Position.IsFinite() && !pal.Busy || pal.Intent!=ExpeditionIntent.Observe || pal.Remaining>0,$"the companion's autonomy resumes ({pal.Intent})");
                throws["Companion"]=new{flight,lying,reaction,landed=pal.Body.Position.ToString()};

                // A team call while it flies: the flying companion is not commanded.
                player.Position=pal.Body.Position-line.Direction*1.1f;player.ResetPhysicsInterpolation();Face(pal.Body.Position);await Frames(2);
                Interact();await Frames((int)(PickupDuration/dt)+5);
                throwForCheck=true;Interact();throwForCheck=null;
                team.Command("Call",player.Position);
                Check(pal.InFlight && !pal.AnsweringCall,"a call during the flight does not command the flying companion");
                await FramesUntil(()=>!pal.InFlight && !pal.Distressed,1500);
                // Set down (no throw).
                player.Position=pal.Body.Position-line.Direction*1.1f;player.ResetPhysicsInterpolation();Face(pal.Body.Position);await Frames(2);
                Interact();await Frames((int)(PickupDuration/dt)+5);
                throwForCheck=false;Interact();throwForCheck=null;await Frames((int)(SetDownDuration/dt)+20);
                Check(!pal.Held && heldCompanion==null && palState.Carry.LastSetDown=="set down" && !pal.InFlight && nav.Safe(pal.Body.Position),"the companion set down on safe ground");
                Check(team.Members.Count==2 && team.Members.Select(m=>m.Pet.Id).Distinct().Count()==2 && ReferenceEquals(pal.Pet.State,pet.GardenEggs.Single(e=>e.Id=="pa-bea").Tamagochi),
                    "the same team and the same Tamagochi state after the throws (no copy, no orphan)");
                petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
            }
            Check(joyDrops.Count==3 && joyDrops.Values.All(v=>Math.Abs(v-joyDrops["Mori"])<.05f) && joyDrops["Mori"]>0,
                $"the same Thrown reaction for the three roles (Joy -{joyDrops.GetValueOrDefault("Mori"):0.00} / -{joyDrops.GetValueOrDefault("Resident"):0.00} / -{joyDrops.GetValueOrDefault("Companion"):0.00})");
            Check(careRecords.Count==3 && careRecords.Values.Distinct().Count()==1,
                $"the throw is remembered the same way by every role (player-care records +{string.Join("/",careRecords.Values)})");
            Check(heldAuditMismatches==0,"held flags are views of the carry contract in every frame: "+HeldAuditSummary);

            // ---- 3. The roster.
            var roster=new Dictionary<string,object>();
            {
                await GardenFixture(400);
                pet.GardenEggs.Add(new(){Id="pa-egg",Hatched=false,Color="Blue",X=8,Z=10});
                // A resident saved inside the world's geometry (the spot of the real save's white Tamagochi).
                pet.GardenEggs.Add(new(){Id="pa-rock",Hatched=true,Color="White",X=-5.661f,Y=0,Z=-16.928f,Tamagochi=PlayerActionState("Rocky",400)});
                pet.GardenEggs.Single(e=>e.Id=="pa-bea").X=12;pet.GardenEggs.Single(e=>e.Id=="pa-bea").Z=14;
                ResidentPlacements.Clear();
                SwitchZone(GardenZone.Garden,restoring:true);await Frames(6);
                var nodes=world.GetChildren().OfType<GardenEgg>().ToArray();
                Check(pet.GardenEggs.All(e=>nodes.Count(n=>n.Data==e)==1) && nodes.Length==pet.GardenEggs.Count,"one garden node per record");
                var available=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToArray();
                var expected=pet.GardenEggs.Where(e=>e.Hatched && e.Tamagochi?.CanAct==true).Select(e=>e.Id).Prepend("main").ToArray();
                Check(available.SequenceEqual(expected) && nodes.Where(n=>n.Data.Hatched).All(n=>available.Contains(n.Data.Id)),
                    $"the expedition list is the garden's hatched residents and Mori ({string.Join(",",available)})");
                var rock=nodes.Single(n=>n.Data.Id=="pa-rock");var bea=nodes.Single(n=>n.Data.Id=="pa-bea");
                Check(ResidentPlacements.Any(p=>p.StartsWith("pa-rock")) && EmbeddedIn(rock,.08f).Length==0 && !GardenArt.IsPondWater(rock.Position) &&
                    TamagochiSetDown.Check(GetWorld3D().DirectSpaceState,TamagochiBodySize.Of(rock),rock.Position,new GardenSetDownArea(this),new(){player.GetRid(),rock.GetRid()},Array.Empty<TamagochiSetDown.Other>(),out _)==null,
                    $"a resident saved inside the rocks of the pond floor is placed on valid ground ({rock.Position}; {string.Join(" | ",ResidentPlacements)})");
                Check(!ResidentPlacements.Any(p=>p.StartsWith("pa-bea")) && bea.Position.DistanceTo(new Vector3(12,0,14))<.3f,"a resident saved on valid ground keeps its spot");
                roster["garden"]=new{records=pet.GardenEggs.Count,nodes=nodes.Length,available,placements=ResidentPlacements.ToArray()};

                // The editor creates a Tamagochi while the player is on an expedition: no node there, one node back home.
                pet.Expedition.LastTeamIds=new(){"pa-bea"};
                travel.ExpeditionArea=WorldCatalog.Meadow;carrying=false;
                SwitchZone(GardenZone.Expedition,restoring:true);await Frames(5);
                int slot=GardenTamagochiSlots.Capture(pet).First(s=>s.Id==null).Index;
                var created=GardenTamagochiSlots.Create(pet,slot,"tamagochi");pet.GardenEggs.Add(created);
                var made=AddEditorCreatedResident(created.Id);
                int inExpedition=world.FindChildren("*","",true,false).OfType<GardenEgg>().Count();
                Check(made==null && inExpedition==0,$"an editor-created Tamagochi gets no node in the expedition world ({inExpedition} garden nodes there)");
                Check(ExpeditionRoster.Available(pet).Count(p=>p.Id==created.Id)==1 && expeditionTeam!.Members.All(m=>m.Pet.Id!=created.Id),
                    "it is listed once for the next expedition and does not join the current team");
                petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);await Frames(4);
                nodes=world.GetChildren().OfType<GardenEgg>().ToArray();
                Check(nodes.Count(n=>n.Data.Id==created.Id)==1 && nodes.Length==pet.GardenEggs.Count,$"back in the garden the editor-created Tamagochi has exactly one node ({nodes.Count(n=>n.Data.Id==created.Id)})");
                Check(AddEditorCreatedResident(created.Id)==null && world.GetChildren().OfType<GardenEgg>().Count(n=>n.Data.Id==created.Id)==1,"a repeated editor notification adds no duplicate");
                roster["editor"]=new{created=created.Id,inExpedition,gardenNodes=nodes.Length,records=pet.GardenEggs.Count};
            }
            File.WriteAllText(Path.Combine(directory,"player-actions-check.json"),JsonSerializer.Serialize(new{passed=failures.Count==0,failures,measures,throws,joyDrops,careRecords,roster},
                new JsonSerializerOptions{WriteIndented=true}));
            if(failures.Count>0){GD.PushError("PLAYER_ACTIONS_FAILED: "+string.Join(" | ",failures));GetTree().Quit(1);return;}
            GD.Print("PLAYER_ACTIONS_OK: call pace of three roles, pickup, set-down and throw of Mori, a resident and a companion, roster and editor creation");
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError("PLAYER_ACTIONS_FAILED: "+error);GetTree().Quit(1);}
    }

    // A straight line of safe, dry expedition ground (for measuring a run-up without obstacles).
    private static (Vector3 From,Vector3 Direction)? StraightExpeditionLine(ExpeditionNavigation nav,float length)
    {
        foreach(var direction in new[]{Vector3.Right,Vector3.Back,Vector3.Left,Vector3.Forward})
            for(float x=-30;x<=40;x+=1)for(float z=-30;z<=40;z+=1)
            {
                var from=new Vector3(x,nav.Height(x,z),z);bool ok=true;
                for(float s=0;s<=length && ok;s+=.5f)
                {
                    var p=from+direction*s;p.Y=nav.Height(p.X,p.Z);
                    ok=nav.Safe(p) && !WindfallMeadow.Water.Contains(p) && Mathf.Abs(p.Y-from.Y)<.25f;
                }
                if(ok)return (from,direction);
            }
        return null;
    }
}
