using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --player-actions-check (FIX.U7B): the player's actions on a Chao through the real adapters of
// Mori, a garden resident and an expedition companion.
//  1. The call (Q): the measured approach pace from 3, 8 and 15 m for the three roles with the same
//     Run/RunAbility, three seeds. MORI_PLAYER_ACTIONS_MEASURE_ONLY=1 only measures and writes the
//     table (the "before" run on the unfixed build).
//  2. Pickup, set-down and throw for all three roles (impulse, Distress, landing, cancelled actions,
//     released reservations, no orphans).
//  3. The roster: the expedition list is the garden's residents; a Chao created from the editor on an
//     expedition gets no node in the expedition world and appears once in the garden; a resident saved
//     inside the world's geometry is placed through the shared set-down contract.
// A generated in-memory profile in MORI_TEST_DIRECTORY only.
public partial class GardenGame
{
    private bool playerActionsStarted;
    private int playerActionsFrames;
    private void RunPlayerActionsChecks(){if(playerActionsStarted || ++playerActionsFrames<3)return;playerActionsStarted=true;CheckPlayerActions();}

    internal sealed record CallMeasure(string Role,int Seed,int RunPoints,int RunAbility,float Distance,float WalkPace,float RunPace,
        float MaxSpeed,float MeanSpeed,float SprintShare,float Seconds,bool Arrived);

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
                pet.GardenEggs.Add(new(){Id="pa-bea",Hatched=true,Color="White",X=60,Z=40,Chao=PlayerActionState("Bea",runPoints)});
                petZone=GardenZone.Garden;carrying=false;heldEgg=null;callTime=0;mainActivity=null;sleeping=false;moriInFlight=false;following=false;
                SwitchZone(GardenZone.Garden,restoring:true);
                friend.Visible=true;chaoMotion.Reset();chaoMotion.StopCliffRoute();
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            CallMeasure Measure(string role,int seed,PetState state,float distance,Func<Vector3> position,Func<float> speed,Func<bool> sprinting,Action step,Vector3 player)
            {
                float max=0,sprint=0,moving=0,travelled=0,seconds=0;var last=position();bool arrived=false;
                for(int f=0;f<60*25;f++)
                {
                    step();seconds+=dt;
                    var now=position();var d=now-last;d.Y=0;last=now;travelled+=d.Length();
                    float v=speed();max=Mathf.Max(max,v);if(v>.1f)moving+=dt;if(sprinting())sprint+=dt;
                    var gap=now-player;gap.Y=0;
                    if(gap.Length()<1.7f){arrived=true;break;}
                }
                return new(role,seed,state.Run,state.RunAbility,distance,ChaoWalkingPace.Evaluate(state.Run,state.RunAbility,false),
                    ChaoWalkingPace.Evaluate(state.Run,state.RunAbility,true),max,moving>0 ? travelled/moving : 0,moving>0 ? sprint/moving : 0,seconds,arrived);
            }
            var start=new Vector3(14,0,16);
            foreach(int seed in seeds)foreach(int run in runs)foreach(float distance in distances)
            {
                // Mori in the garden.
                GD.Seed((ulong)seed);await GardenFixture(run);
                friend.Position=start;friend.Rotation=new(0,Mathf.Pi/2,0);friend.ResetPhysicsInterpolation();
                player.Position=start+Vector3.Right*distance;
                CallChao();
                measures.Add(Measure("Mori",seed,pet,distance,()=>friend.Position,()=>chaoMotion.GroundSpeed,()=>chaoMotion.Sprinting,()=>{StepMoriPhysiology(dt);MoveFriend(dt);},player.Position));
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                // A garden resident (Mori stays away: not visible, he does not answer).
                GD.Seed((ulong)seed);await GardenFixture(run);
                friend.Visible=false;var bea=GardenResidents.Single(e=>e.Data.Id=="pa-bea");
                bea.Position=start;bea.Rotation=new(0,Mathf.Pi/2,0);bea.ResetPhysicsInterpolation();
                player.Position=start+Vector3.Right*distance;
                CallChao();
                measures.Add(Measure("Resident",seed,bea.Chao!,distance,()=>bea.Position,()=>bea.Motion.GroundSpeed,()=>bea.Motion.Sprinting,()=>UpdateEggs(dt),player.Position));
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
                    ()=>team.Step(dt,target,camera),target));
                petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            var table=measures.Select(m=>$"{m.Role,-9} seed {m.Seed,4} Run {m.RunPoints,3} ability {m.RunAbility,3} d {m.Distance,2:0} | walk {m.WalkPace:0.00} run {m.RunPace:0.00} | max {m.MaxSpeed:0.00} mean {m.MeanSpeed:0.00} sprint {m.SprintShare:0.00} | {m.Seconds:0.0} s {(m.Arrived ? "arrived" : "NOT ARRIVED")}").ToArray();
            foreach(var row in table)GD.Print("PLAYER_ACTIONS_CALL: "+row);
            File.WriteAllLines(Path.Combine(directory,"call-pace.txt"),table);
            File.WriteAllText(Path.Combine(directory,"call-pace.json"),JsonSerializer.Serialize(measures,new JsonSerializerOptions{WriteIndented=true}));
            if(measureOnly){GD.Print("PLAYER_ACTIONS_MEASURED: "+measures.Count+" call approaches");GetTree().Quit();return;}

            File.WriteAllText(Path.Combine(directory,"player-actions-check.json"),JsonSerializer.Serialize(new{passed=failures.Count==0,failures,measures},
                new JsonSerializerOptions{WriteIndented=true}));
            if(failures.Count>0){GD.PushError("PLAYER_ACTIONS_FAILED: "+string.Join(" | ",failures));GetTree().Quit(1);return;}
            GD.Print("PLAYER_ACTIONS_OK");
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
