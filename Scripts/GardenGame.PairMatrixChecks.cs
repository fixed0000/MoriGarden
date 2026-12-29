using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --tamagochi-pair-matrix (U.9.1b, measurement): Mori, a garden resident and an expedition companion side by side.
// One PetState profile (AutonomyTwinProbe.Twin("Twin")), one seed, the same player input (E, throw, Q, F, H)
// and matching input distances on level ground in each zone. Every role is read through
// its TamagochiInteractionLayer. Writes pair-matrix.json with the measured values.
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
            GetWindow().Title="MoriGarden — GENERATED TAMAGOCHI PAIR MATRIX";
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
                TamagochiInteractionLayer layer=null!;ExpeditionTeam? team=null;Vector3 start=default,dir=Vector3.Right;
                float? padY=null;Node3D? pad=null;
                async Task Fixture()
                {
                    GD.Seed(seed);
                    CancelSharedSessions("Fixture reset");casualSocial.Cancel();introductions.Cancel();ballGame.Cancel();musicGroup.Cancel();moriPillar.Cancel();
                    pet=role=="Mori" ? Subject() : AutonomyTwinProbe.Twin("Host");pet.GardenEggs.Clear();pet.BagFruit=3;
                    if(role=="Mori")pet.GardenEggs.Add(new(){Id="pm-host",Hatched=true,Color="White",X=60,Z=40,Tamagochi=AutonomyTwinProbe.Twin("Host")});
                    else pet.GardenEggs.Add(new(){Id="pm-twin",Hatched=true,Color="White",X=60,Z=40,Tamagochi=Subject()});
                    petZone=GardenZone.Garden;heldTamagochi=null;heldCompanion=null;mainActivity=null;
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
                        ZoneArt.Solid(world,new(start.X+1.5f,top-.15f,start.Z),new(10,.30f,7));pad=world.GetChild<Node3D>(world.GetChildCount()-1);
                        padY=top;
                        start.Y=top;
                        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                    }
                }
                ExpeditionCompanion? Member()=>team?.Members.Single(m=>m.Pet.Id=="pm-twin");
                float SurfaceAt(Vector3 at)=>padY is float y && at.X>=start.X-3.5f && at.X<=start.X+6.5f && Mathf.Abs(at.Z-start.Z)<=3.5f
                    ? y : role=="Companion" ? team!.Navigation.Height(at.X,at.Z) : 0;
                async Task Place(Vector3 at,bool idle=false)
                {
                    at.Y=SurfaceAt(at);
                    if(Member() is {} m){m.AbortFlight();m.SetIntent(ExpeditionIntent.Observe,at,idle ? 0 : 30);}
                    else layer.Park();
                    layer.Body.Position=at;layer.Body.Rotation=new(0,Mathf.Atan2(-dir.X,-dir.Z),0);layer.Body.ResetPhysicsInterpolation();
                    await Frames(2);
                }
                void PlayerAt(Vector3 at)
                {
                    at.Y=SurfaceAt(at);
                    player.Position=at;player.ResetPhysicsInterpolation();Face(layer.Body.Position);
                }
                void Call(){if(role=="Companion")team!.Command("Call",player.Position);else CallTamagochi();}

                await Fixture();
                var state=layer.State!;
                row["start"]=start.ToString();row["direction"]=dir.ToString();
                row["contactPad"]=padY is float padTop ? new{height=padTop,width=10,length=7} : null;
                row["body"]=new{stage=state.LifeStage,shape=TamagochiBody.Collider(layer.Body)?.Shape?.GetClass(),
                    soleOffset=TamagochiBody.FeetY(layer.Body)-layer.Body.Position.Y};
                row["levelAlong18m"]=Enumerable.Range(0,19).Select(i=>start+dir*i).Select(p=>role=="Companion" ? team!.Navigation.Height(p.X,p.Z) : Floor(p))
                    .Aggregate((min:float.MaxValue,max:float.MinValue),(a,h)=>(Mathf.Min(a.min,h),Mathf.Max(a.max,h))) is var lv ? lv.max-lv.min : 0;

                // 1. Pickup and set-down.
                await Place(start);
                PlayerAt(start-dir*1.1f);await Frames(2);
                bool offered=NearestPickup()==layer.Body;
                Interact();await Frames((int)(PickupDuration/dt)+5);
                bool held=layer.Held;string? heldPose=(layer.Art as ImportedTamagochi)?.PoseKind.ToString();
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
                    floorGap=layer.Body.Position.Y-Floor(layer.Body.Position),feetGap=TamagochiBody.FeetY(layer.Body)-Floor(layer.Body.Position),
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
                bool lying=layer.Distress.Busy;string? pose=(layer.Art as ImportedTamagochi)?.PoseKind.ToString();
                string emotionAfterThrow=state.Mood.Snapshot.DominantEmotion.ToString();
                var landed=layer.Body.Position;
                int reaction=await Until(()=>!layer.Distress.Busy,900);
                row["throw"]=new{flying,flightFrames=flight,lying,pose,reactionFrames=reaction,emotion=emotionAfterThrow,joyChange=state.Joy-joy,relationshipChange=state.RelationshipWith()-relation,
                    upsets=layer.Impact.Upsets-upsets,distance=new Vector3(landed.X-start.X,0,landed.Z-start.Z).Length(),floorGap=landed.Y-Floor(landed)};

                // The pad is a physics body only: the expedition route graph does not know it, so a
                // young companion correctly refuses its edge (HeightStep). Calls, crawling and rest use
                // each zone's own straight level line.
                if(pad!=null){pad.QueueFree();pad=null;padY=null;await Frames(2);await Place(start);await Frames(30);}
                // 3. The call from 8, 15 and 17 m.
                var calls=new List<object>();
                foreach(float distance in new[]{8f,15f,17f})
                {
                    await Place(start);state.Energy=80;state.Fullness=80;
                    PlayerAt(start+dir*distance);await Frames(1);
                    string refusal=$"canAct {state.CanAct} responds {state.RespondsToCall} flight {layer.InFlight} reserved {layer.Reserved} held {layer.Held}";
                    Call();bool answered=layer.Autonomy.Called;float maxSpeed=0;string? routeAtHalf=null;int seen=0;
                    int frames=await Until(()=>{maxSpeed=Mathf.Max(maxSpeed,layer.Motion.GroundSpeed);if(++seen==60)routeAtHalf=Member() is {} m ? $"{m.RouteDebug}; intent {m.Intent}; busy {m.Busy}; pose {(layer.Art as ImportedTamagochi)?.PoseKind}; distress {layer.Distress.Busy}" : null;return !layer.Autonomy.Called;},60*16);
                    var gap=layer.Body.Position-player.Position;gap.Y=0;
                    calls.Add(new{distance,answered,callFrames=frames,maxSpeed,meanSpeed=frames>0 ? (distance-gap.Length())/(frames/60f) : 0,remaining=gap.Length(),before=refusal,route=routeAtHalf});
                }
                row["call"]=calls;
                // 3b. The same 8 m call answered by crawling (Run below the walking threshold).
                {
                    int run=state.Run;state.Run=10;
                    await Place(start);state.Energy=80;state.Fullness=80;
                    PlayerAt(start+dir*8);await Frames(1);
                    Call();bool answered=layer.Autonomy.Called;float maxSpeed=0;bool crawled=false;
                    int frames=await Until(()=>{maxSpeed=Mathf.Max(maxSpeed,layer.Motion.GroundSpeed);crawled|=(layer.Art as ImportedTamagochi)?.PoseKind==TamagochiPoseKind.Crawl;return !layer.Autonomy.Called;},60*30);
                    var gap=layer.Body.Position-player.Position;gap.Y=0;
                    row["crawlCall"]=new{answered,callFrames=frames,maxSpeed,meanSpeed=frames>0 ? (8-gap.Length())/(frames/60f) : 0,crawled,remaining=gap.Length()};
                    state.Run=run;
                }

                // 4. Petting (after a call: petting clears it).
                await Place(start);
                PlayerAt(start-dir*1.0f);await Frames(1);
                Call();bool calledBefore=layer.Autonomy.Called;
                float bond=state.Bond;
                PetFriend();
                bool session=pettedTamagochi?.Body==layer.Body;
                row["pet"]=new{session,calledBefore,calledAfter=layer.Autonomy.Called,bondChange=state.Bond-bond};
                await Until(()=>pettedTamagochi==null,600);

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
                int firstBite=await Until(()=>{given|=offeredTamagochi?.Body==layer.Body;bites=heldFruit?.Bites ?? bites;return bites>0 || heldFruit==null;},60*30);
                row["offer"]=new{canOffer,given,firstBiteFrames=firstBite,bites,fullnessChange=state.Fullness-fullness};
                if(offeredTamagochi!=null)FinishOffer();
                if(heldFruit is {} rest){rest.Regrow();heldFruit=null;}
                eatTime=offerTime=thinkTime=0;

                // 6. Sleep and rest: a tired Tamagochi left alone.
                // The player is placed first and stands still, so the expedition does not read the
                // placement as a moving player (Follow order); then the Tamagochi starts idle.
                PlayerAt(start-dir*6);await Frames(60);state.Energy=8;state.Fullness=80;await Place(start,idle:true);
                var sleepChoices=new List<object>();
                TamagochiDecisionSnapshot? lastSleepChoice=state.ExpeditionDecision;var sleepTrace=new List<string>();int sleepWatch=0;
                int asleep=await Until(()=>
                {
                    if(state.ExpeditionDecision is {} choice && !ReferenceEquals(choice,lastSleepChoice))
                    {
                        lastSleepChoice=choice;
                        sleepChoices.Add(new{elapsed=simulatedFrames,energy=state.Energy,
                            what=choice.Decision.Selected?.ActionId,why=choice.Decision.Reason,
                            sleep=choice.Options.FirstOrDefault(o=>o.Option.ActionId=="Sleep")?.Option.AvailabilityReason});
                    }
                    if(Member() is {} sm && (sleepWatch++)%60==0 && sleepTrace.Count<20)
                        sleepTrace.Add($"{sleepWatch/60}s intent {sm.Intent} rem {sm.Remaining:0.0} busy {sm.Busy} call {sm.AnsweringCall} care {sm.Layer.PlayerCareActive} carry {state.Carry.Recovering} held {sm.Held} rest {state.RestCycle.Phase}");
                    return layer.Asleep;
                },60*90);
                float energy=state.Energy;await Frames(60*20);
                row["sleep"]=new{asleepFrames=asleep,asleep=layer.Asleep,phase=state.RestCycle.Phase.ToString(),energyPer20s=state.Energy-energy,
                    expeditionOrder=team?.Order.ToString(),decision=state.ExpeditionDecision?.Decision.Reason,
                    sleepRow=state.ExpeditionDecision?.Options.FirstOrDefault(o=>o.Option.ActionId=="Sleep")?.Option.AvailabilityReason,sleepChoices,sleepTrace};

                // 7. Cocoon: needs and physiology steps.
                await Place(start);state.Energy=80;state.Fullness=80;state.Fun=60;
                state.CocoonSeconds=30;
                long steps=state.Physiology.Steps;float e0=state.Energy,f0=state.Fullness,u0=state.Fun;
                await Frames(600);
                row["cocoon"]=new{frames=600,physiologySteps=state.Physiology.Steps-steps,canAct=state.CanAct,
                    energyPerSecond=(state.Energy-e0)/10,fullnessPerSecond=(state.Fullness-f0)/10,funPerSecond=(state.Fun-u0)/10};
                state.CocoonSeconds=0;

                // 8. Scene change: the same PetState survives the zone switch unchanged.
                await Place(start);
                var before=(state.Energy,state.Fullness,state.Fun,state.Bond,state.Run,state.Joy);var sameState=state;bool freeGrip=!TamagochiGrip.Owned(layer.Art);
                if(role=="Companion"){petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);await Frames(2);}
                else{SwitchZone(GardenZone.Garden,restoring:true);await Frames(2);}
                var after=role=="Mori" ? pet : pet.GardenEggs.Single(e=>e.Id=="pm-twin").Tamagochi!;
                row["sceneChange"]=new{sameState=ReferenceEquals(after,sameState),
                    drift=Mathf.Abs(after.Energy-before.Energy)+Mathf.Abs(after.Fullness-before.Fullness)+Mathf.Abs(after.Fun-before.Fun)+Mathf.Abs(after.Bond-before.Bond)+Mathf.Abs(after.Joy-before.Joy),
                    runKept=after.Run==before.Run,gripsFree=freeGrip};
                friend.Visible=true;
            }
            string json=JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true});
            File.WriteAllText(Path.Combine(directory,"pair-matrix.json"),json);
            if(contactPad)ComparePairMatrix(json,adult);
            GD.Print("TAMAGOCHI_PAIR_MATRIX_OK: "+Path.Combine(directory,"pair-matrix.json"));
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError("TAMAGOCHI_PAIR_MATRIX_FAILED: "+error);GetTree().Quit(1);}
    }

    // Numeric tolerances between Mori, resident and companion on the identical contact pad.
    private static void ComparePairMatrix(string json,bool adult)
    {
        using var doc=JsonDocument.Parse(json);var roles=doc.RootElement.EnumerateObject().ToArray();
        var failures=new List<string>();var lines=new List<string>();
        JsonElement At(JsonElement row,string path){foreach(var part in path.Split('.'))row=int.TryParse(part,out int i) ? row[i] : row.GetProperty(part);return row;}
        void Same(string path)
        {
            var values=roles.Select(r=>At(r.Value,path).ToString()).ToArray();
            lines.Add($"{path}: {string.Join(" / ",values)}");
            if(values.Distinct().Count()!=1)failures.Add($"{path} differs: {string.Join(" / ",values)}");
        }
        void Near(string path,double tolerance,bool relative=false)
        {
            var values=roles.Select(r=>At(r.Value,path).GetDouble()).ToArray();
            double spread=values.Max()-values.Min(),limit=relative ? tolerance*Math.Max(1e-6,values.Select(Math.Abs).Max()) : tolerance;
            lines.Add($"{path}: {string.Join(" / ",values.Select(v=>v.ToString("0.####")))} (spread {spread:0.####}, limit {limit:0.####})");
            if(spread>limit)failures.Add($"{path} spread {spread:0.####} > {limit:0.####}");
        }
        void Each(string path,Func<JsonElement,bool> ok,string what)
        {
            foreach(var r in roles)if(!ok(At(r.Value,path)))failures.Add($"{r.Name}: {path} {what} ({At(r.Value,path)})");
        }
        Same("body.stage");Same("body.shape");Near("body.soleOffset",.001);
        Same("pickup.offered");Same("pickup.held");Same("pickup.heldPose");Same("pickup.setDown");
        Near("pickup.releaseFrames",2);Near("pickup.feetGap",.005);Each("pickup.recoveryFrames",v=>v.GetInt32() is 71 or 72,"is not the 1.2 s set-down");
        Same("throw.flying");Same("throw.lying");Same("throw.pose");Same("throw.emotion");Same("throw.upsets");
        Near("throw.flightFrames",3);Near("throw.distance",.1);Near("throw.joyChange",.01);Near("throw.relationshipChange",.01);Near("throw.reactionFrames",10);
        for(int i=0;i<3;i++)
        {
            Same($"call.{i}.answered");
            if(At(roles[0].Value,$"call.{i}.answered").GetBoolean())
            {Near($"call.{i}.callFrames",.1,true);Near($"call.{i}.meanSpeed",.1,true);Each($"call.{i}.remaining",v=>v.GetDouble()<1.6,"stopped too far from the player");}
        }
        Same("crawlCall.answered");Same("crawlCall.crawled");Near("crawlCall.callFrames",.1,true);Near("crawlCall.meanSpeed",.15,true);
        Each("crawlCall.answered",v=>v.GetBoolean(),"did not answer by crawling");Each("crawlCall.crawled",v=>v.GetBoolean(),"did not crawl");
        Same("pet.session");Same("pet.calledAfter");Near("pet.bondChange",.01);
        Same("offer.canOffer");Same("offer.given");Same("offer.bites");Near("offer.firstBiteFrames",5);Near("offer.fullnessChange",.05);
        Same("sleep.asleep");Same("sleep.phase");Near("sleep.asleepFrames",120);Near("sleep.energyPer20s",2);
        Each("cocoon.physiologySteps",v=>v.GetInt32()==600,"is not one physiology step per frame");
        Near("cocoon.energyPerSecond",1e-4);Near("cocoon.fullnessPerSecond",1e-4);Near("cocoon.funPerSecond",1e-4);
        Same("sceneChange.sameState");Same("sceneChange.runKept");Same("sceneChange.gripsFree");Near("sceneChange.drift",1e-4);Each("sceneChange.drift",v=>v.GetDouble()<.05,"state drifted beyond two physiology frames across the zone switch");
        foreach(var line in lines)GD.Print("TAMAGOCHI_PAIR_COMPARE "+(adult ? "adult " : "young ")+line);
        if(failures.Count>0)throw new Exception("pair matrix tolerances: "+string.Join("; ",failures));
    }
}
