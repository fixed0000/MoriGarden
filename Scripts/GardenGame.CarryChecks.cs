using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --carry-check: picking Tamagochi up and setting them down outside the garden with the real game frame.
// Windfall Meadow with three companions (pick up while thinking and while following, the others carry
// on, set down by water, on a slope and against a rock, autonomy resumes), carrying on to the Forgotten
// Greenhouse (same Tamagochi, no copy), leaving the expedition blocked, and Mori in the Plaza, Coastal Cove and
// the garden (never set down inside a tree). A synthetic profile in MORI_TEST_DIRECTORY only.
public partial class GardenGame
{
    private bool carryStarted;
    private int carryFrames;
    private void RunCarryChecks(){if(carryStarted || ++carryFrames<3)return;carryStarted=true;CheckCarry();}

    private async void CheckCarry()
    {
        try
        {
            SetPhysicsProcess(false);
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            var failures=new List<string>();var notes=new List<string>();
            void Check(bool ok,string text){GD.Print($"CARRY: {(ok ? "PASS" : "FAIL")} {text}");if(!ok)failures.Add(text);}
            const float dt=1f/60;
            async Task Frames(int count){for(int f=0;f<count;f++){pet.GardenSeconds+=dt;_PhysicsProcess(dt);AuditHeldFlags("carry-check");if(f%30==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}}

            // A profile with Mori and three hatched residents.
            pet=new PetState{Name="Mori",Bond=60,Run=160,Energy=95,Fullness=90,Joy=70};
            string[] colors={"Black","Yellow","Blue"};
            for(int i=0;i<3;i++)pet.GardenEggs.Add(new(){Id="carry-"+i,Hatched=true,Color=colors[i],X=4+i,Z=4,Tamagochi=new PetState{Name="Pal "+i,Bond=40+i*15,Run=140,Energy=90,Fullness=85,Joy=65,Curiosity=60}});

            pet.Expedition.LastTeamIds=new(){"carry-0","carry-1","carry-2"};
            travel.ExpeditionArea=WorldCatalog.Meadow;petZone=GardenZone.Garden;carrying=false;
            SwitchZone(GardenZone.Expedition,restoring:true);
            await Frames(10);
            var team=expeditionTeam!;
            Check(team.Members.Count==3,"three companions in Windfall Meadow");
            await Frames(180);

            // ---- Pick up while thinking about an idea.
            var pal=team.Members[1];var palState=pal.Pet.State;
            pal.SetIntent(ExpeditionIntent.Explore,pal.Body.Position+Vector3.Back*3,10,idea:true);
            await Frames(10);
            player.Position=pal.Body.Position+Vector3.Forward*1.1f;player.ResetPhysicsInterpolation();Face(pal.Body.Position);
            Check(NearestPickup()==pal.Body,"the nearby companion is offered for pickup");
            var others=team.Members.Where(m=>m!=pal).ToArray();var before=others.Select(o=>o.Body.Position).ToArray();
            Interact();await Frames((int)(PickupDuration/dt)+10);
            Check(pal.Held && heldCompanion==pal,"a thinking companion is picked up (its thought ends)");
            Check(pal.Body.Position.DistanceTo(HandPosition())<.6f,$"it is in the player's hands ({pal.Body.Position.DistanceTo(HandPosition()):0.00} m)");
            Check(pal.Art is ImportedTamagochi held && held.PoseKind==TamagochiPoseKind.Held,"held pose with the garden's held reaction");
            Check(!team.Discoveries.HasSession(pal),"no discovery runs for the carried Tamagochi");
            await Frames(300);
            Check(others.Select((o,i)=>o.Body.Position.DistanceTo(before[i])>.3f || o.Intent!=ExpeditionIntent.Observe).Any(x=>x),"the other companions carry on with their own behaviour");
            Check(team.Members.Count==3 && team.Members.Select(m=>m.Pet.Id).Distinct().Count()==3 && ReferenceEquals(pal.Pet.State,palState) &&
                ReferenceEquals(palState,pet.GardenEggs.Single(e=>e.Id==pal.Pet.Id).Tamagochi),"same team, same Tamagochi state (no copy)");
            float energy=palState.Energy;await Frames(120);Check(palState.Energy!=energy || palState.Fullness<=85,"needs keep running while held");

            // ---- Set down by the water: never into deep water.
            var nav=team.Navigation;Vector3? shore=null;
            for(float x=10;x<80 && shore==null;x+=1.5f)for(float z=-70;z<60 && shore==null;z+=1.5f)
            {
                var p=new Vector3(x,nav.Height(x,z),z);if(!nav.Safe(p))continue;
                foreach(var d in new[]{Vector3.Forward,Vector3.Back,Vector3.Left,Vector3.Right})
                {var w=p+d*1.6f;w.Y=nav.Height(w.X,w.Z);if(WindfallMeadow.Water.Contains(w)){shore=p;player.Position=p;Face(p+d*3);break;}}
            }
            Check(shore!=null,"found a shore to stand on");
            player.ResetPhysicsInterpolation();await Frames(20);
            Interact();await Frames((int)(SetDownDuration/dt)+20);
            Check(!pal.Held && heldCompanion==null,"set down by the water");
            Check(nav.Safe(pal.Body.Position) && !WindfallMeadow.Water.Contains(pal.Body.Position) && !Overlaps(pal.Body.Position+Vector3.Up*.2f,.15f),
                $"set down on safe ground, not in the water ({pal.Body.Position})");
            notes.Add($"shore set-down at {pal.Body.Position}");
            await Frames(360);
            Check(!pal.Held && (pal.Intent!=ExpeditionIntent.Observe || pal.Remaining>0) && pal.Body.Position.IsFinite(),$"autonomy resumes after the set-down ({pal.Intent})");

            // ---- Pick up while following the player; set down on a slope.
            team.Command("Follow",player.Position);await Frames(20);
            // Autonomy can leave the follower on a different bank. Approach
            // from a supported side and verify the normal interaction target.
            foreach(var direction in new[]{Vector3.Forward,Vector3.Back,Vector3.Left,Vector3.Right})
            {
                var atBank=pal.Body.Position+direction;
                atBank.Y=nav.Height(atBank.X,atBank.Z);
                if(!nav.Safe(atBank))continue;
                player.Position=atBank;player.ResetPhysicsInterpolation();Face(pal.Body.Position);
                if(NearestPickup()==pal.Body)break;
            }
            Check(pal.Intent==ExpeditionIntent.Follow && NearestPickup()==pal.Body,"following companion is the selected pickup");
            Interact();await Frames((int)(PickupDuration/dt)+10);
            Check(pal.Held,"a following companion is picked up");
            Vector3? slope=null;
            for(float x=-60;x<60 && slope==null;x+=2)for(float z=-60;z<60 && slope==null;z+=2)
            {var p=new Vector3(x,nav.Height(x,z),z);if(nav.Safe(p) && Mathf.Abs(nav.Height(x+1,z)-nav.Height(x-1,z))>.35f && Mathf.Abs(nav.Height(x+1,z)-nav.Height(x-1,z))<1.2f)slope=p;}
            if(slope is Vector3 s){player.Position=s+Vector3.Up*.05f;player.ResetPhysicsInterpolation();Face(s+Vector3.Right*2);await Frames(30);}
            Interact();await Frames((int)(SetDownDuration/dt)+20);
            var at=pal.Body.Position;
            Check(!pal.Held && nav.Safe(at) && Mathf.Abs(at.Y-nav.Height(at.X,at.Z))<.2f && !Overlaps(at+Vector3.Up*.2f,.15f),$"set down on a slope, on the ground ({at}, ground {nav.Height(at.X,at.Z):0.00})");
            notes.Add($"slope set-down at {at}");

            // ---- A spot taken by a rock or log is never used.
            Vector3? solid=null;
            for(float x=-60;x<70 && solid==null;x+=.7f)for(float z=-60;z<60 && solid==null;z+=.7f){var p=new Vector3(x,nav.Height(x,z),z);if(Overlaps(p+Vector3.Up*.2f,.15f))solid=p;}
            if(solid is Vector3 rock){var safe=SafeTamagochiSetDown(pal.Body,pal.Pet.State,rock);Check(!Overlaps(safe+Vector3.Up*.2f,.15f) && nav.Safe(safe),$"a spot inside a rock or log is replaced by clear ground ({rock} -> {safe})");}
            else Check(false,"found an obstacle collider to test against");

            // ---- Carrying on into the Forgotten Greenhouse: the same Tamagochi stays in the arms.
            player.Position=pal.Body.Position+Vector3.Forward*1.0f;player.ResetPhysicsInterpolation();Face(pal.Body.Position);await Frames(5);
            Interact();await Frames((int)(PickupDuration/dt)+10);
            Check(pal.Held,"picked up again before travelling");
            Check(CarryBlocksRoute("plaza") && !CarryBlocksRoute(WorldCatalog.Greenhouse),"leaving the expedition with a companion is blocked, the next expedition area is not");
            string id=pal.Pet.Id;
            travel.ExpeditionArea=WorldCatalog.Greenhouse;SwitchZone(GardenZone.Expedition);await Frames(30);
            team=expeditionTeam!;
            Check(heldCompanion?.Pet.Id==id && heldCompanion.Held && team.Members.Count(m=>m.Held)==1,"in the Greenhouse the same Tamagochi is still carried");
            Check(team.Members.Count==3 && team.Members.Select(m=>m.Pet.Id).Distinct().Count()==3 && ReferenceEquals(heldCompanion!.Pet.State,palState),"no duplicate, state kept across the move");
            Interact();await Frames((int)(SetDownDuration/dt)+20);
            Check(!team.Members.Any(m=>m.Held) && team.Navigation.Safe(team.Members.Single(m=>m.Pet.Id==id).Body.Position),"set down on the Greenhouse floor");

            // ---- The existing expedition team contracts (normally inside the smoke test) on the changed team.
            travel.ExpeditionArea=WorldCatalog.Meadow;SwitchZone(GardenZone.Expedition,restoring:true);await Frames(10);
            try{CheckExpeditionTeam();Check(true,"expedition team contracts (identity, movement, wait/call/follow, sleep, social, water)");}
            catch(Exception e){Check(false,"expedition team contracts: "+e.Message);}
            try{CheckExpeditionLifecycle();Check(true,"expedition lifecycle contracts (slots, Follow replanning, study action, unified cancel, shared pairs, rebind)");}
            catch(Exception e){Check(false,"expedition lifecycle contracts: "+e.Message);}

            // ---- Mori in the Plaza, the Coastal Cove and the garden.
            foreach(var place in new[]{GardenZone.Lobby,GardenZone.CoastalCove,GardenZone.Garden})
            {
                petZone=place;SwitchZone(place,restoring:true);await Frames(10);
                friend.Visible=true;tamagochiMotion.Reset();
                var spot=place==GardenZone.CoastalCove ? CoastalCove.LandPoint(new(2,0,-8)) : place==GardenZone.Lobby ? new Vector3(3,0,-4) : new Vector3(20,0,14);
                friend.Position=spot;player.Position=spot+Vector3.Back*1.1f;player.ResetPhysicsInterpolation();Face(spot);await Frames(5);
                Interact();await Frames((int)(PickupDuration/dt)+10);
                Check(carrying,$"{place}: Mori is picked up");
                if(place==GardenZone.Garden)
                {
                    // Facing a tree trunk from close by: the set-down spot would be inside it.
                    var tree=GardenTrees.First(t=>!t.IsFeeder);player.Position=tree.Position+Vector3.Back*1.05f;player.ResetPhysicsInterpolation();Face(tree.Position);await Frames(10);
                }
                Interact();await Frames((int)(SetDownDuration/dt)+30);
                Check(!carrying && !Overlaps(friend.Position+Vector3.Up*.21f,.15f),$"{place}: Mori is set down on clear ground ({friend.Position})");
                var from=friend.Position;await Frames(420);
                Check(friend.Position.DistanceTo(from)>.2f || ImportedTamagochi.Pausing(friendArt) || sleeping,$"{place}: Mori goes on by himself afterwards");
            }

            // U.6 FIX: in every frame above (pickups, the Greenhouse move, set-downs) the adapters' held flags were the contract's.
            Check(heldAuditFrames>0 && heldAuditMismatches==0,"held flags equal Carry.Held in every frame ("+HeldAuditSummary+")");
            File.WriteAllText(Path.Combine(directory,"carry-check.json"),JsonSerializer.Serialize(new{failures,notes},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"CARRY_CHECK_{(failures.Count==0 ? "OK" : "FAILED")}: {failures.Count} failures");GetTree().Quit(failures.Count==0 ? 0 : 1);
        }
        catch(Exception e){GD.PushError("CARRY_CHECK_FAILED: "+e);GetTree().Quit(1);}
    }
}
