using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --chao-pair-matrix (U.9.1b, measurement): Mori, a garden resident and an expedition companion side by side.
// One PetState profile (AutonomyTwinProbe.Twin("Twin")), one seed, the same player input (E, throw, Q, F, H)
// and matching input distances on level ground in each zone. Every role is read through
// its ChaoInteractionLayer. Writes pair-matrix.json with the measured values.
public partial class GardenGame
{
    private bool pairMatrixStarted;
    private int pairMatrixFrames;
    private void RunPairMatrix(){if(pairMatrixStarted || ++pairMatrixFrames<3)return;pairMatrixStarted=true;PairMatrix();}

    private async void PairMatrix()
    {
        try
        {
            SetPhysicsProcess(false);
            GetWindow().Title="MoriGarden — GENERATED CHAO PAIR MATRIX";
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            const float dt=1f/60;const ulong seed=1450;
            int simulatedFrames=0;
            async Task Frames(int count)
            {
                for(int f=0;f<count;f++)
                {
                    pet.GardenSeconds+=dt;
                    _PhysicsProcess(dt);
                    if(++simulatedFrames%30==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
            }
            async Task<int> Until(Func<bool> done,int limit){int f=0;while(f<limit && !done()){await Frames(1);f++;}return f;}
            float Floor(Vector3 at)
            {
                var hit=GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.5f,at+Vector3.Down*3,1,new(){player.GetRid()}));
                return hit.Count>0 ? ((Vector3)hit["position"]).Y : float.NaN;
            }
            bool adult=OS.GetEnvironment("MORI_PAIR_ADULT")=="1";
            bool contactPad=OS.GetEnvironment("MORI_PAIR_CONTACT_PAD")=="1";
            PetState Subject()
            {
                var s=AutonomyTwinProbe.Twin("Twin");
                s.Bond=90;
                if(adult)s.Form="tide";
                return s;
            }

            // This mode owns its own clock. Skip the smoke fixture's pinned-body
            // window without running any of its scripted player inputs.
            frame=300;
            var results=new Dictionary<string,Dictionary<string,object?>>();
            foreach(string role in new[]{"Mori","Resident","Companion"})
            {
                var row=results[role]=new();
                ChaoInteractionLayer layer=null!;ExpeditionTeam? team=null;Vector3 start=default,dir=Vector3.Right;
                float? padY=null;
                async Task Fixture()
                {
                    GD.Seed(seed);
                    CancelSharedSessions("Fixture reset");casualSocial.Cancel();introductions.Cancel();ballGame.Cancel();musicGroup.Cancel();moriPillar.Cancel();
                    pet=role=="Mori" ? Subject() : AutonomyTwinProbe.Twin("Host");pet.GardenEggs.Clear();pet.BagFruit=3;
                    if(role=="Mori")pet.GardenEggs.Add(new(){Id="pm-host",Hatched=true,Color="White",X=60,Z=40,Chao=AutonomyTwinProbe.Twin("Host")});
                    else pet.GardenEggs.Add(new(){Id="pm-twin",Hatched=true,Color="White",X=60,Z=40,Chao=Subject()});
                    petZone=GardenZone.Garden;heldChao=null;heldCompanion=null;mainActivity=null;
                    SwitchZone(GardenZone.Garden,restoring:true);
                    if(role=="Mori")
                    {
                        friendArt.QueueFree();
                        friendArt=BuildLifeArt();
                    }
                    await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                    if(role=="Companion")
                    {
                        pet.Expedition.LastTeamIds=new(){"pm-twin"};travel.ExpeditionArea=WorldCatalog.Meadow;
                        SwitchZone(GardenZone.Expedition,restoring:true);await Frames(5);
                        team=expeditionTeam!;team.Discoveries.Enabled=false;
                        var line=StraightExpeditionLine(team.Navigation,18) ?? throw new Exception("no straight level 18 m line on the meadow");
                        start=line.From;dir=line.Direction;layer=team.Members.Single(m=>m.Pet.Id=="pm-twin").Layer;
                    }
                    else
                    {
                        start=new(14,0,16);dir=Vector3.Right;
                        if(role=="Resident"){friend.Visible=false;layer=GardenResidents.Single(e=>e.Data.Id=="pm-twin").Layer;MainLayer.ParkAt(new(60,0,44));}
                        else{layer=MainLayer;GardenResidents.Single().Layer.ParkAt(new(60,0,40));}
                    }
                    if(contactPad)
                    {
                        // Identical translated floor and orientation for the take/put/throw fixture.
                        // Long calls and free autonomy still extend into the real terrain.
                        dir=Vector3.Right;
                        float top=Enumerable.Range(-3,10).SelectMany(x=>Enumerable.Range(-3,7).Select(z=>
                            Floor(start+new Vector3(x,0,z)))).Where(float.IsFinite).DefaultIfEmpty(start.Y).Max()+.08f;
                        ZoneArt.Solid(world,new(start.X+1.5f,top-.15f,start.Z),new(10,.30f,7));
                        padY=top;
                        start.Y=top;
                        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                    }
                }
                ExpeditionCompanion? Member()=>team?.Members.Single(m=>m.Pet.Id=="pm-twin");
                float SurfaceAt(Vector3 at)=>padY is float y && at.X>=start.X-3.5f && at.X<=start.X+6.5f && Mathf.Abs(at.Z-start.Z)<=3.5f
                    ? y : role=="Companion" ? team!.Navigation.Height(at.X,at.Z) : 0;
                async Task Place(Vector3 at)
                {
                    at.Y=SurfaceAt(at);
                    if(Member() is {} m){m.AbortFlight();m.SetIntent(ExpeditionIntent.Observe,at,30);}
                    else layer.Park();
                    layer.Body.Position=at;layer.Body.Rotation=new(0,Mathf.Atan2(-dir.X,-dir.Z),0);layer.Body.ResetPhysicsInterpolation();
                    await Frames(2);
                }
                void PlayerAt(Vector3 at)
                {
                    at.Y=SurfaceAt(at);
                    player.Position=at;player.ResetPhysicsInterpolation();Face(layer.Body.Position);
                }
                void Call(){if(role=="Companion")team!.Command("Call",player.Position);else CallChao();}

                await Fixture();
                var state=layer.State!;
                row["start"]=start.ToString();row["direction"]=dir.ToString();
                row["contactPad"]=padY is float pad ? new{height=pad,width=10,length=7} : null;
                row["body"]=new{stage=state.LifeStage,shape=ChaoBody.Collider(layer.Body)?.Shape?.GetClass(),
                    soleOffset=ChaoBody.FeetY(layer.Body)-layer.Body.Position.Y};
                row["levelAlong18m"]=Enumerable.Range(0,19).Select(i=>start+dir*i).Select(p=>role=="Companion" ? team!.Navigation.Height(p.X,p.Z) : Floor(p))
                    .Aggregate((min:float.MaxValue,max:float.MinValue),(a,h)=>(Mathf.Min(a.min,h),Mathf.Max(a.max,h))) is var lv ? lv.max-lv.min : 0;

                // 1. Pickup and set-down.
                await Place(start);
                PlayerAt(start-dir*1.1f);await Frames(2);
                bool offered=NearestPickup()==layer.Body;
                Interact();await Frames((int)(PickupDuration/dt)+5);
                bool held=layer.Held;string? heldPose=(layer.Art as ImportedChao)?.PoseKind.ToString();
                throwForCheck=false;Interact();throwForCheck=null;
                int release=await Until(()=>!layer.Held,240);
                float recoveryAtRelease=state.Carry.RecoveryRemaining;
                bool movedWhileRecovering=false;
                int recoveryFrames=await Until(()=>
                {
                    if(!state.Carry.Recovering)return true;
                    movedWhileRecovering|=layer.Motion.GroundSpeed>.1f;
                    return false;
                },90);
                int resume=await Until(()=>layer.Motion.GroundSpeed>.1f,60*20);
                row["pickup"]=new{offered,held,heldPose,releaseFrames=release,setDown=state.Carry.LastSetDown,
                    floorGap=layer.Body.Position.Y-Floor(layer.Body.Position),feetGap=ChaoBody.FeetY(layer.Body)-Floor(layer.Body.Position),
                    recoveryAtRelease,recoveryFrames,movedWhileRecovering,firstStepFrames=recoveryFrames+resume};
                if(recoveryFrames is <71 or >72 || movedWhileRecovering)
                    throw new Exception($"{role}: set-down recovery was {recoveryFrames} frames, moved={movedWhileRecovering}");

                // 2. Throw on level ground.
                await Until(()=>releasePose<=0 && !pickingItem,240);
                await Place(start);
                PlayerAt(start-dir*1.1f);await Frames(2);
                Interact();
                await Until(()=>layer.Held && !pickingItem,240);
                if(!layer.Held)throw new Exception($"{role}: pickup for the throw did not complete");
                float joy=state.Joy,relation=state.RelationshipWith();int upsets=layer.Impact.Upsets;
                throwForCheck=true;Interact();throwForCheck=null;
                bool flying=layer.InFlight;
                if(!flying)throw new Exception($"{role}: throw input did not start flight");
                int flight=await Until(()=>!layer.InFlight,600);
                bool lying=layer.Distress.Busy;string? pose=(layer.Art as ImportedChao)?.PoseKind.ToString();
                var landed=layer.Body.Position;
                int reaction=await Until(()=>!layer.Distress.Busy,900);
                row["throw"]=new{flying,flightFrames=flight,lying,pose,reactionFrames=reaction,joyChange=state.Joy-joy,relationshipChange=state.RelationshipWith()-relation,
                    upsets=layer.Impact.Upsets-upsets,distance=new Vector3(landed.X-start.X,0,landed.Z-start.Z).Length(),floorGap=landed.Y-Floor(landed)};

                // 3. The call from 8, 15 and 17 m.
                var calls=new List<object>();
                foreach(float distance in new[]{8f,15f,17f})
                {
                    await Place(start);state.Energy=80;state.Fullness=80;
                    PlayerAt(start+dir*distance);await Frames(1);
                    string refusal=$"canAct {state.CanAct} responds {state.RespondsToCall} flight {layer.InFlight} reserved {layer.Reserved} held {layer.Held}";
                    Call();bool answered=layer.Autonomy.Called;float maxSpeed=0;
                    int frames=await Until(()=>{maxSpeed=Mathf.Max(maxSpeed,layer.Motion.GroundSpeed);return !layer.Autonomy.Called;},60*16);
                    var gap=layer.Body.Position-player.Position;gap.Y=0;
                    calls.Add(new{distance,answered,callFrames=frames,maxSpeed,remaining=gap.Length(),before=refusal});
                }
                row["call"]=calls;

                // 4. Petting (after a call: petting clears it).
                await Place(start);
                PlayerAt(start-dir*1.0f);await Frames(1);
                Call();bool calledBefore=layer.Autonomy.Called;
                float bond=state.Bond;
                PetFriend();
                bool session=pettedChao?.Body==layer.Body;
                row["pet"]=new{session,calledBefore,calledAfter=layer.Autonomy.Called,bondChange=state.Bond-bond};
                await Until(()=>pettedChao==null,600);

                // 5. Offering a bag fruit.
                await Place(start);
                PlayerAt(start-dir*1.0f);await Frames(1);
                state.Fullness=55;float fullness=state.Fullness;pet.BagFruit=Math.Max(pet.BagFruit,1);
                bool canOffer=CanOfferBagFruit(false);
                if(canOffer)
                {
                    var fruit=new FruitTree { IsFeeder=true,SingleUse=true,Position=player.Position };
                    world.AddChild(fruit);heldFruit=fruit;fruit.Hold(HandPosition());pet.BagFruit--;
                }
                bool given=false;int bites=0;
                int firstBite=await Until(()=>{given|=offeredChao?.Body==layer.Body;bites=heldFruit?.Bites ?? bites;return bites>0 || heldFruit==null;},60*30);
                row["offer"]=new{canOffer,given,firstBiteFrames=firstBite,bites,fullnessChange=state.Fullness-fullness};
                if(offeredChao!=null)FinishOffer();
                if(heldFruit is {} rest){rest.Regrow();heldFruit=null;}
                eatTime=offerTime=thinkTime=0;

                // 6. Sleep and rest: a tired Chao left alone.
                await Place(start);PlayerAt(start-dir*6);
                state.Energy=8;state.Fullness=80;
                var sleepChoices=new List<object>();
                ChaoDecisionSnapshot? lastSleepChoice=state.ExpeditionDecision;
                int asleep=await Until(()=>
                {
                    if(state.ExpeditionDecision is {} choice && !ReferenceEquals(choice,lastSleepChoice))
                    {
                        lastSleepChoice=choice;
                        sleepChoices.Add(new{elapsed=simulatedFrames,energy=state.Energy,
                            what=choice.Decision.Selected?.ActionId,why=choice.Decision.Reason,
                            sleep=choice.Options.FirstOrDefault(o=>o.Option.ActionId=="Sleep")?.Option.AvailabilityReason});
                    }
                    return layer.Asleep;
                },60*90);
                float energy=state.Energy;await Frames(60*20);
                row["sleep"]=new{asleepFrames=asleep,asleep=layer.Asleep,phase=state.RestCycle.Phase.ToString(),energyPer20s=state.Energy-energy,
                    expeditionOrder=team?.Order.ToString(),decision=state.ExpeditionDecision?.Decision.Reason,
                    sleepRow=state.ExpeditionDecision?.Options.FirstOrDefault(o=>o.Option.ActionId=="Sleep")?.Option.AvailabilityReason,sleepChoices};

                // 7. Cocoon: needs and physiology steps.
                await Place(start);state.Energy=80;state.Fullness=80;state.Fun=60;
                state.CocoonSeconds=30;
                long steps=state.Physiology.Steps;float e0=state.Energy,f0=state.Fullness,u0=state.Fun;
                await Frames(600);
                row["cocoon"]=new{frames=600,physiologySteps=state.Physiology.Steps-steps,canAct=state.CanAct,
                    energyPerSecond=(state.Energy-e0)/10,fullnessPerSecond=(state.Fullness-f0)/10,funPerSecond=(state.Fun-u0)/10};
                state.CocoonSeconds=0;

                if(role=="Companion"){petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);await Frames(2);}
                friend.Visible=true;
            }
            string json=JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true});
            File.WriteAllText(Path.Combine(directory,"pair-matrix.json"),json);
            GD.Print("CHAO_PAIR_MATRIX_OK: "+Path.Combine(directory,"pair-matrix.json"));
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError("CHAO_PAIR_MATRIX_FAILED: "+error);GetTree().Quit(1);}
    }
}
