using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private async Task CheckExpeditionWater(ExpeditionTeam team)
    {
        var nav=team.Navigation;
        const float z=1.6f;
        var bank=nav.Nearest(new(7,0,z));
        team.Reposition(bank);
        var follower=team.Members[0];
        follower.Body.Position=bank;
        follower.Body.ResetPhysicsInterpolation();
        follower.CheckCrossingSwimBoundary(nav,bank);
        follower.Pet.State.Swim=950;
        follower.Pet.State.Initiative=950;
        follower.Pet.State.Intelligence=890;
        follower.Pet.State.Name="Strong swimmer";
        follower.Pet.State.Personality ??=new TamagochiPersonality();
        follower.Pet.State.Personality.Carefree=85;
        follower.Pet.State.Personality.Energetic=60;
        var goal=new Vector3(21,nav.Height(21,z)+.025f,z);
        player.Position=goal;
        player.ResetPhysicsInterpolation();
        team.Command("Call",goal);
        bool thought=false,wet=false,thoughtShot=false,swimShot=false,published=false;
        bool graphical=DisplayServer.GetName()!="headless";
        async Task Shot(string name)
        {
            cameraRig.Yaw=Mathf.Pi*.75f;
            cameraRig.Distance=5;
            cameraRig.Follow(follower.Body.Position,0,true);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(savePath)!,name+".png"));
        }
        float maxStep=0;
        for(int i=0;i<4800 && !follower.Pet.State.History.Events.Any(e=>e.Source=="crossing/pond" && e.Valence>0);i++)
        {
            var previous=follower.Body.Position;
            team.Step(1f/60,goal,camera);
            maxStep=Mathf.Max(maxStep,ExpeditionCompanion.Flat(previous,follower.Body.Position));
            thought|=follower.WaterDebug.StartsWith("Think",StringComparison.Ordinal);
            wet|=WindfallMeadow.Water.Contains(follower.Body.Position);
            if(thought && !published)
            {
                published=true;
                var roster=ExpeditionRoster.Available(pet).ToDictionary(entry=>entry.Id,entry=>entry.State);
                if(!roster.ContainsKey("main"))roster["main"]=pet;
                var views=team.Members.ToDictionary(member=>member.Pet.Id,member=>member.NavigationDiagnostic);
                var bridge=new TamagochiEditorBridge(System.IO.Path.GetDirectoryName(savePath)!);
                bridge.Poll(roster,false,navigation:views,canCreate:false);
                var snapshot=follower.Pet.State.ExpeditionDecision;
                if(snapshot?.Options.Count!=9 || snapshot.Thought!=follower.Pet.State.Deliberation?.Profile ||
                    !snapshot.Options.Any(r=>r.Assessment!=null))
                    throw new Exception("The crossing diagnostic is missing the committed choice or its actual estimates");
                var prior=follower.Pet.State;
                var priorThought=prior.Deliberation;
                var actionBefore=follower.Action;var targetBefore=actionBefore?.Target;
                var goalBefore=follower.Goal;
                var requestDirectory=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(savePath)!,"water-rebind");
                var requestBridge=new TamagochiEditorBridge(requestDirectory);
                requestBridge.Poll(roster,true);
                var header=System.Text.Json.Nodes.JsonNode.Parse(System.IO.File.ReadAllText(
                    System.IO.Path.Combine(requestDirectory,"tamagochi-editor-state.json")))!;
                var request=new System.Text.Json.Nodes.JsonObject{
                    ["session"]=header["session"]!.DeepClone(),["id"]="water-name-edit",["target"]=follower.Pet.Id,
                    ["patch"]=new System.Text.Json.Nodes.JsonObject{["Name"]="Edited swimmer"}};
                System.IO.File.WriteAllText(System.IO.Path.Combine(requestDirectory,"tamagochi-editor-request.json"),request.ToJsonString());
                var edited=requestBridge.Poll(roster,true) ?? throw new Exception("Crossing editor edit was not applied");
                if(follower.Pet.Id=="main")pet=edited;
                else pet.GardenEggs.Single(egg=>egg.Id==follower.Pet.Id).Tamagochi=edited;
                team.RefreshStates(pet);
                if(ReferenceEquals(prior,follower.Pet.State) || !ReferenceEquals(priorThought,edited.Deliberation) ||
                    !ReferenceEquals(snapshot,edited.ExpeditionDecision) || !ReferenceEquals(prior.ThoughtOwner,edited.ThoughtOwner) ||
                    follower.Goal!=goalBefore)
                    throw new Exception("Crossing rebind replaced the trajectory, decision or thought owner");
                if(actionBefore==null || !ReferenceEquals(follower.Action,actionBefore) || !follower.Lifecycle.Owns(actionBefore) ||
                    actionBefore.Target!=targetBefore || !actionBefore.ExecutionPhase.StartsWith("Water",StringComparison.Ordinal))
                    throw new Exception($"Crossing rebind replaced the action or lost its water phase ({actionBefore?.ExecutionPhase})");
                GD.Print("EXPEDITION_WATER_REBIND_OK");

            }
            if(graphical && thought && !thoughtShot){thoughtShot=true;await Shot("shore-thought");}
            if(graphical && wet && !swimShot){swimShot=true;await Shot("pond-crossing");}
            if(i%600==0)GD.Print($"WATER_TRACE {i}: {follower.Body.Position} {follower.WaterDebug} {follower.RouteDebug}");
            if(i%120==0) await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        }
        if(!thought || !wet || maxStep>.35f || !follower.Pet.State.History.Events.Any(e=>e.Source=="crossing/pond" && e.Valence>0))
            throw new Exception($"Water crossing was not completed by physical motion: thought={thought} wet={wet} step={maxStep} {follower.RouteDebug} {follower.WaterDebug}");
        if(team.Members.Skip(1).Any(m=>m.Recoveries!=0))throw new Exception("Companion teleported");
        GD.Print("EXPEDITION_WATER_OK: thought, shallow approach, physically swam, exited, recorded result");

        team.Reposition(bank);
        var novice=team.Members[1];
        novice.Body.Position=bank;
        novice.Body.ResetPhysicsInterpolation();
        novice.Pet.State.Energy=29;
        novice.Pet.State.Swim=0;
        novice.Pet.State.Intelligence=60;
        novice.Pet.State.Initiative=0;
        novice.Pet.State.Personality ??=new TamagochiPersonality();
        novice.Pet.State.Personality.Carefree=-100;
        novice.Pet.State.Personality.Energetic=-100;
        novice.Pet.State.Bond=90;
        var wetGoal=new Vector3(13,WindfallMeadow.Water.Level,z);
        player.Position=wetGoal;
        team.Command("Call",wetGoal);
        bool rejected=false;
        for(int i=0;i<1500;i++)
        {
            team.Step(1f/60,wetGoal,camera);
            if(novice.WaterDebug.StartsWith("Wait",StringComparison.Ordinal) || novice.WaterDebug.StartsWith("Detour",StringComparison.Ordinal))
                rejected=true;
            if(WindfallMeadow.Water.Contains(novice.Body.Position))throw new Exception("Cautious, exhausted non-swimmer entered deep water");
            if(i%120==0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        }
        if(!rejected || novice.Pet.State.History.Events.Any(e=>e.Source=="crossing/pond" && e.Valence>0))
            throw new Exception("Safe refusal/detour was not selected when called into water");
        GD.Print("WATER_CALL_OK: weak non-swimmer stayed dry without false experience");

        team.Reposition(bank);
        follower.Body.Position=bank;
        follower.Body.ResetPhysicsInterpolation();
        follower.Pet.State.Energy=100;
        player.Position=goal;
        team.Command("Follow",goal);
        bool tiredInWater=false;
        for(int i=0;i<4200 && !follower.Pet.State.History.Events.Any(e=>e.Source=="crossing/pond" && e.Kind==TamagochiMemoryKind.FailedAttempt);i++)
        {
            team.Step(1f/60,goal,camera);
            if(!tiredInWater && follower.WaterDebug.StartsWith("Cross",StringComparison.Ordinal) &&
                WindfallMeadow.Water.Contains(follower.Body.Position) &&
                WindfallMeadow.Water.Depth(new(follower.Body.Position.X,follower.Body.Position.Z))>.17f)
            {
                tiredInWater=true;
                follower.Pet.State.Energy=4;
            }
            if(i%120==0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        }
        if(!tiredInWater || WindfallMeadow.Water.Contains(follower.Body.Position) ||
            follower.Pet.State.History.Events.Count(e=>e.Source=="crossing/pond" && e.Kind==TamagochiMemoryKind.FailedAttempt)!=1)
            throw new Exception($"Failed crossing did not retreat safely and record one result (exhausted={tiredInWater}): {follower.Body.Position} {follower.WaterDebug}");
        GD.Print("WATER_RETREAT_OK: exhausted in water, reached a bank and recorded one failed attempt");

        team.Reposition(bank);
        var drop=new Vector2(10,z);
        var water=nav.Water;
        if(water.Depth(drop)<=.12f)throw new Exception("Accidental-entry fixture is not deep");
        novice.Body.Position=new(drop.X,water.LevelAt(drop)-.10f,drop.Y);
        novice.Body.ResetPhysicsInterpolation();
        novice.ResetWaterTravel();
        team.Command("Wait",bank);
        float rescueStep=0;
        bool flailed=false;
        for(int i=0;i<2400 && water.Contains(novice.Body.Position);i++)
        {
            var previous=novice.Body.Position;
            team.Step(1f/60,bank,camera);
            rescueStep=Mathf.Max(rescueStep,ExpeditionCompanion.Flat(previous,novice.Body.Position));
            flailed|=novice.Art.Position.Y<-.03f && novice.WaterDebug.StartsWith("Retreat",StringComparison.Ordinal);
            if(i%120==0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        }
        if(!flailed || rescueStep>.1f || water.Contains(novice.Body.Position))
            throw new Exception($"Accidental entry did not yield physical paddling to shore: {novice.Body.Position} {novice.WaterDebug}");
        GD.Print("WATER_ACCIDENTAL_ENTRY_OK: non-swimmer flailed and paddled to land without relocation");

        // Give a second swimmer an opportunity to choose the existing peer
        // crossing while the first one is in the water on the same route.
        var peer=team.Members[2];
        team.Reposition(bank);
        follower.Body.Position=bank;
        follower.Pet.State.Energy=100;follower.Pet.State.Swim=3266;
        follower.StageLeadCrossingFixture(nav,goal);
        peer.Pet.State.Energy=100;peer.Pet.State.Fullness=90;peer.Pet.State.Swim=950;
        peer.Pet.State.Initiative=950;peer.Pet.State.Intelligence=990;
        peer.Pet.State.Sociability=100;peer.Pet.State.Manners=100;peer.Pet.State.Bond=90;
        peer.Pet.State.Personality=new TamagochiPersonality { Solitude=-100,Kindness=100,Energetic=60,Carefree=85 };
        peer.StagePeerCrossingFixture(follower,goal);
        bool followedPeer=false;
        for(int i=0;i<3600 && !(followedPeer && peer.Body.Position.X>16.5f && peer.WaterDebug=="none");i++)
        {
            team.Step(1f/60,goal,camera);
            followedPeer|=peer.WaterDebug.StartsWith("Cross/FollowPeer",StringComparison.Ordinal);
            if(i%120==0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        }
        if(!followedPeer || peer.Body.Position.X<=16.5f || !peer.Pet.State.History.Events.Any(e=>e.Source=="crossing/pond" && e.Valence>0))
            throw new Exception($"The candidate did not choose and finish the real peer crossing: {peer.WaterDebug}");
        GD.Print("EXPEDITION_FOLLOW_PEER_OK: accepted the live swimmer and reached land");

        // An isolated ledge on the departure bank gives the flight fixture
        // enough height to cross the real pond at the existing flight pace.
        var ledge=new StaticBody3D { Position=new(8.05f,2.79f,z) };
        ledge.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(.55f,.4f,1) } });
        world.AddChild(ledge);
        var launch=ledge.Position+Vector3.Up*.21f;
        var flier=new ExpeditionCompanion(world,new("flight-fixture","White",new PetState {
            Fly=3266,Run=400,Energy=100,Initiative=950,Bond=90 }),launch,team.Members.Count);
        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        flier.CheckActualCrossingFlight(nav);
        flier.Body.QueueFree();
        ledge.QueueFree();

        var detour=new ExpeditionCompanion(world,new("detour-fixture","White",new PetState {
            Run=900,Energy=100,Fullness=100,Initiative=950,Bond=90 }),bank,team.Members.Count);
        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        detour.CheckDryBypass(nav,camera,goal);
        detour.Body.QueueFree();
        var shortCrossing=new ExpeditionCompanion(world,new("short-water-fixture","White",new PetState {
            Run=1100,Power=1200,Energy=100,Fullness=100,Initiative=950 }),bank,team.Members.Count);
        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        shortCrossing.CheckShortCrossings(nav,camera);
        shortCrossing.Body.QueueFree();
        await CheckJumpAcceptance();
    }

    private async Task CheckJumpAcceptance()
    {
        const float dt=1f/60, height=40, startX=-.43f;
        foreach(string scenario in new[]{"Jump","Short reach","Blocked bank","Changed bank","Another choice"})
        {
            var fixture=new Node3D();
            world.AddChild(fixture);
            var state=new PetState{Run=1100,Power=scenario=="Short reach" ? 0 : 1200,
                Energy=100,Fullness=100,Initiative=900,Intelligence=950};
            var strong=new PetState{Run=1100,Power=1200};
            float predicted=TamagochiTraversalProfile.WaterJump(strong).LandingRange(0,dt);
            float farEdge=Mathf.Floor((startX+predicted-.53f)*4)/4;
            if(scenario=="Another choice"){state.Initiative=0;state.Energy=30;state.Bond=0;}
            const float depth=.9f;
            float level=height-.03f;
            Vector3 start=new(startX,height+.025f,0), goal=new(farEdge+.9f,height+.025f,0);
            StaticBody3D Box(Vector3 center,Vector3 size)
            {
                var body=new StaticBody3D{Position=center};
                body.AddChild(new CollisionShape3D{Shape=new BoxShape3D{Size=size}});
                fixture.AddChild(body);
                return body;
            }
            Box(new(-3,height-.5f,0),new(6,1,8));
            Box(new(farEdge+3,height-.5f,0),new(6,1,8));
            Box(new(farEdge/2,level-depth-.5f,0),new(farEdge,1,8));
            void BlockBank()=>Box(new(farEdge+.57f,height+.4f,0),new(.17f,.8f,2));
            if(scenario=="Blocked bank")BlockBank();
            var crossing=new ExpeditionCompanion(fixture,new("jump-acceptance","White",state),start,0);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var bounds=new Rect2(-5,-3,farEdge+10,6);
            float Floor(float x,float z)=>x>0 && x<farEdge ? level-depth : height;
            var water=new NaturalWaterBody("jump-acceptance",bounds,level,(_,_)=>level-depth,
                Area:at=>at.X>0 && at.X<farEdge);
            var nav=new ExpeditionNavigation(fixture,WorldCatalog.Meadow,bounds,water,Floor);
            await crossing.CheckJumpAcceptance(nav,camera,goal,scenario,BlockBank,
                async ()=>{await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);});
            fixture.QueueFree();
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        }
    }
}

internal sealed partial class ExpeditionCompanion
{
    internal async Task CheckJumpAcceptance(ExpeditionNavigation nav,Camera3D camera,Vector3 goal,
        string scenario,Action blockBank,Func<Task> syncPhysics)
    {
        const float dt=1f/60;
        bool blocked=scenario is "Short reach" or "Blocked bank";
        void Require(bool ok,string reason)
        {
            if(!ok)throw new InvalidOperationException($"{scenario}: {reason}; {WaterDebug}; {Body.Position}; {Pet.State.ExpeditionDecision?.Outcome}");
        }
        ConsiderWater(dt,nav,goal,new[]{this},Pet.State);
        if(scenario=="Blocked bank" && waterTrip==null)
        {
            GD.Print("JUMP_ACCEPTANCE: Blocked bank rejected at discovery");
            return;
        }
        Require(waterTrip!=null,"Water obstacle was discovered");
        var trip=waterTrip!;
        Step(dt,nav,camera,goal);
        var decision=Pet.State.ExpeditionDecision!;
        var jump=decision.Options.Single(row=>row.Option.ActionId=="Jump");
        Require((jump.FinalScore==0)==blocked,"Jump feasibility disagreed with the real bank or jump range");
        string? selected=decision.Decision.Selected?.ActionId;
        if(blocked)
        {
            Require(selected!="Jump","An unavailable jump was selected");
            GD.Print($"JUMP_ACCEPTANCE: {scenario} rejected ({jump.Option.AvailabilityReason})");
            return;
        }
        if(scenario=="Another choice")
        {
            Require(selected=="Refuse","The low-energy Tamagochi did not prefer staying on shore");
            for(int tick=0;tick<600 && waterTrip!=null;tick++)
            {
                Step(dt,nav,camera,goal);
                Require(!motion.Airborne && !nav.Water.Contains(Body.Position),"Refusal entered the water");
            }
            Require(waterTrip==null,"Refusal never resolved");
            GD.Print($"JUMP_ACCEPTANCE: {scenario}, selected={selected}, jumpScore={jump.FinalScore:F3}, stayed dry");
            return;
        }
        else Require(selected=="Jump",$"Expected Jump, selected {selected}");
        Require(TamagochiDecisionEngine.OwnsThought(Pet.State,trip),"Crossing kept its committed decision during thought");
        if(scenario=="Changed bank")
        {
            blockBank();
            await syncPhysics();
        }
        bool airborne=false,landed=false,reboundInAir=false;
        for(int tick=0;tick<600 && waterTrip!=null;tick++)
        {
            Step(dt,nav,camera,goal);
            airborne|=motion.Airborne;
            if(motion.Airborne && !reboundInAir)
            {
                // Editor rebind in flight: the same action, crossing phase and trajectory continue.
                reboundInAir=true;
                var before=Action;var current=Lifecycle.Current;var oldState=Pet.State;var velocityTrip=waterTrip;
                var copy=SaveStore.Snapshot(oldState);copy.KeepCurrentRuntimeFrom(oldState);
                Rebind(new(Pet.Id,Pet.Color,copy));
                Require(ReferenceEquals(Action,before) && ReferenceEquals(Lifecycle.Current,current) && ReferenceEquals(waterTrip,velocityTrip) &&
                    motion.Airborne && ReferenceEquals(Pet.State,copy) && !ReferenceEquals(oldState,copy),"Mid-air rebind replaced the action or the flight");
                GD.Print($"JUMP_ACCEPTANCE: {scenario} rebound in flight, action {(before?.Id.ToString() ?? "none")} kept");
            }
            landed|=airborne && !motion.Airborne && nav.Safe(Body.Position);
        }
        var result=Pet.State.ExpeditionDecision!;
        Require(ReferenceEquals(result.Decision,decision.Decision),"The committed action was replaced");
        if(scenario=="Changed bank")
            Require(!airborne && result.Status=="Cancelled","Recheck did not cancel before launch");
        else
            Require(result.Status=="Completed" && !nav.Water.Contains(Body.Position) && landed,"Crossing did not reach a safe landing");
        GD.Print($"JUMP_ACCEPTANCE: {scenario}, selected={selected}, jumpScore={jump.FinalScore:F3}, status={result.Status}, airborne={airborne}, landed={landed}");
    }

    internal void CheckDryBypass(ExpeditionNavigation nav,Camera3D camera,Vector3 goal)
    {
        if(FindWater(nav,goal) is not {} route || route.Detour>=179)
            throw new InvalidOperationException("A real dry bypass is required");
        Body.Position=route.Near;
        SetIntent(ExpeditionIntent.Follow,route.Near,130);
        waterTrip=new(route,goal);
        bool selected=false;
        for(int i=0;i<4800 && waterTrip!=null;i++)
        {
            Step(1f/60,nav,camera,goal);
            selected|=waterTrip?.Stage==WaterStage.Detour;
            if(nav.Water.Contains(Body.Position))
                throw new InvalidOperationException("An expedition bypass entered water");
        }
        if(!selected || Pet.State.ExpeditionDecision is not { Status:"Completed",Decision.Selected.ActionId:"Detour" })
            throw new InvalidOperationException($"A dry bypass was not selected and completed ({WaterDebug}; {Pet.State.ExpeditionDecision?.Decision})");
        GD.Print("EXPEDITION_DETOUR_OK: evaluated, chose and walked the pond bypass");
    }

    internal void CheckShortCrossings(ExpeditionNavigation nav,Camera3D camera)
    {
        const float dt=1f/60;
        foreach(var method in new[]{WaterChoice.Wade,WaterChoice.Jump})
        {
            bool tested=false;
            int feasible=0;
            for(float z=-5;z<=9 && !tested;z+=.5f)
            for(float x=5;x<=20 && !tested;x+=.5f)
            foreach(var direction in new[]{Vector3.Right,Vector3.Back,Vector3.Left,Vector3.Forward})
            {
                var from=new Vector3(x,nav.Height(x,z)+.025f,z);
                if(nav.Water.Depth(new(x,z))>.004f || !nav.Safe(from))continue;
                float depth=0;Vector3? far=null;
                for(float metres=.25f;metres<=4;metres+=.25f)
                {
                    var at=from+direction*metres;
                    float wet=nav.Water.Depth(new(at.X,at.Z));
                    if(wet>.018f)depth=Mathf.Max(depth,wet);
                    else if(depth>0)
                    {
                        at.Y=nav.Height(at.X,at.Z)+.025f;
                        if(metres>=1.15f && nav.Safe(at))far=at;
                        break;
                    }
                }
                if(far is not {} goal || (method==WaterChoice.Wade ? depth>=.18f : depth<.18f))continue;
                ResetWaterTravel();Body.Position=from;Body.ResetPhysicsInterpolation();
                if(FindWater(nav,goal) is not {} route)continue;
                Body.Position=route.Near;Body.ResetPhysicsInterpolation();
                var candidate=new WaterTrip(route,goal);
                if(CrossingFacts(method,candidate,nav,dt).Blocked!=null)continue;
                feasible++;
                var previous=Pet.State.ExpeditionDecision;
                SetIntent(ExpeditionIntent.Follow,route.Near,45);
                waterTrip=candidate;
                for(int tick=0;tick<1800 && waterTrip!=null;tick++)
                {
                    Step(dt,nav,camera,goal);
                    var current=Pet.State.ExpeditionDecision;
                    if(!ReferenceEquals(previous,current) && current?.Decision.Selected?.ActionId!=method.ToString())break;
                }
                if(Pet.State.ExpeditionDecision?.Decision.Selected?.ActionId!=method.ToString())continue;
                if(Pet.State.ExpeditionDecision is not { Status:"Completed",Decision.Selected: {} selected } ||
                    selected.ActionId!=method.ToString())
                    throw new InvalidOperationException($"A real {method} failed to execute ({WaterDebug}; {Pet.State.ExpeditionDecision?.Outcome})");
                GD.Print($"EXPEDITION_{method.ToString().ToUpperInvariant()}_OK: evaluated and crossed the real shore");
                tested=true;break;
            }
            if(!tested)GD.Print($"EXPEDITION_COVERAGE_LIMIT: {feasible} objectively available {method} routes, none selected in this fixture");
        }
    }

    internal void StageLeadCrossingFixture(ExpeditionNavigation nav,Vector3 goal)
    {
        if(FindWater(nav,goal) is not {} route || !route.Swimmable)
            throw new InvalidOperationException("The fixture requires a real swimmable route");
        SetIntent(ExpeditionIntent.Follow,route.Far,45);
        Body.Position=route.Near;
        Body.ResetPhysicsInterpolation();
        waterTrip=new(route,goal){ Stage=WaterStage.Cross,Choice=WaterChoice.Swim };
    }

    internal void StagePeerCrossingFixture(ExpeditionCompanion leader,Vector3 goal)
    {
        if(leader.waterTrip is not { Stage:WaterStage.Cross } lead)
            throw new InvalidOperationException("The fixture requires an actively crossing partner");
        ResetWaterTravel();
        Body.Position=lead.Route.Near;
        Body.ResetPhysicsInterpolation();
        SetIntent(ExpeditionIntent.Follow,lead.Route.Near,45);
        waterTrip=new(lead.Route,goal){ Peer=leader };
    }

    internal void CheckActualCrossingFlight(ExpeditionNavigation nav)
    {
        const float dt=1f/60;
        var state=Pet.State;
        var bank=Body.Position;
        bool Wet(Vector3 at)
        {
            var p=new Vector2(at.X,at.Z);
            return TamagochiTraversalProfile.InWater(nav.Water.Depth(p),at.Y,nav.Water.LevelAt(p));
        }
        var flight=TamagochiTraversalProfile.Flight(state);
        if(!TamagochiMotion.TryFlightLanding(Body,flight,Vector3.Right,dt,out var far,Wet) ||
            far.X<17.5f || !nav.Safe(far))
            throw new InvalidOperationException($"The expedition flight fixture needs a clear landing across the pond: {far}");

        float width=Flat(bank,far);
        var route=new WaterRoute(bank,far,Vector3.Right,width,.3f,false,false,180,"flight-fixture");
        var trip=new WaterTrip(route,far);
        if(ChooseCrossing(new WaterTrip(route with { Far=far+Vector3.Right*3 },far),nav)==WaterChoice.Fly)
            throw new InvalidOperationException("A companion accepted a target beyond its actual flight range");
        if(ChooseCrossing(trip,nav)!=WaterChoice.Fly)
            throw new InvalidOperationException("A trained companion did not choose the clear flight");

        waterTrip=trip;
        trip.Choice=WaterChoice.Fly;
        trip.Stage=WaterStage.Cross;
        bool launched=false;
        var trace=new TamagochiFlightPoseTrace();
        var model=(ImportedTamagochi)Art;
        for(int i=0;i<240 && waterTrip!=null;i++)
        {
            StepWater(dt,nav,far);
            model._PhysicsProcess(dt);
            trace.Sample(model,motion.AirPhase==TamagochiAirPhase.GuidedFlight);
            launched|=motion.Flying;
        }
        if(!launched || waterTrip!=null || motion.Flying || motion.Airborne || Flat(Body.Position,far)>.02f ||
            !state.History.Events.Any(e=>e.Source==route.Source && e.Valence>0))
            throw new InvalidOperationException($"Companion flight did not finish at the predicted dry landing: {Body.Position} vs {far}");
        if(!trace.Steady)throw new InvalidOperationException("Companion's final flight pose: "+trace);
        GD.Print("EXPEDITION_FLIGHT_POSE_OK: "+trace);
        GD.Print($"EXPEDITION_FLIGHT_OK: real companion and pond, {width:F2} m to the predicted landing");
    }

    // An available short, deep route isolates swimming from wading, jumping and flying.
    internal void CheckCrossingSwimBoundary(ExpeditionNavigation nav,Vector3 bank)
    {
        var state=Pet.State;
        int originalSwim=state.Swim, originalInitiative=state.Initiative;
        float originalEnergy=state.Energy;
        try
        {
            state.Energy=100;
            state.Initiative=950;
            var far=nav.Nearest(bank);
            if(!nav.Safe(far))throw new InvalidOperationException("Crossing fixture must have a dry bank");
            var route=new WaterRoute(bank,far,Vector3.Right,.6f,.6f,true,false,180,"swim-boundary");
            foreach(int points in new[]{0,50,99,100,101,200,250,400,600,666,667,668,3266})
            {
                state.Swim=points;
                bool choseSwim=ChooseCrossing(new WaterTrip(route,far),nav)==WaterChoice.Swim;
                if(choseSwim!=(points>=100))
                    throw new InvalidOperationException($"Expedition crossing choice disagrees at Swim {points}");
            }
            state.Swim=950;
            if(ChooseCrossing(new WaterTrip(route with { Width=6 },far),nav)!=WaterChoice.Swim)
                throw new InvalidOperationException("Experienced companion declined a reachable medium crossing");
            if(ChooseCrossing(new WaterTrip(route with { Swimmable=false },far),nav)==WaterChoice.Swim)
                throw new InvalidOperationException("A blocked water corridor was accepted");
            state.Swim=100;
            state.Energy=10;
            if(ChooseCrossing(new WaterTrip(route with { Width=25 },far),nav)==WaterChoice.Swim)
                throw new InvalidOperationException("Low energy could not sustain the wide crossing");
            GD.Print("EXPEDITION_SWIM_BOUNDARIES_OK");
        }
        finally
        {
            state.Swim=originalSwim;
            state.Initiative=originalInitiative;
            state.Energy=originalEnergy;
        }
    }
}
