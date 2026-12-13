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
        follower.Pet.State.Personality ??=new ChaoPersonality();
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
                var bridge=new ChaoEditorBridge(System.IO.Path.GetDirectoryName(savePath)!);
                bridge.Poll(roster,false,navigation:views,canCreate:false);
                var snapshot=follower.Pet.State.ExpeditionDecision;
                if(snapshot?.Options.Count!=9 || snapshot.Thought!=follower.Pet.State.Deliberation?.Profile ||
                    !snapshot.Options.Any(r=>r.Assessment!=null))
                    throw new Exception("The crossing diagnostic is missing the committed choice or its actual estimates");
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
        novice.Pet.State.Personality ??=new ChaoPersonality();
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
        for(int i=0;i<4200 && !follower.Pet.State.History.Events.Any(e=>e.Source=="crossing/pond" && e.Kind==ChaoMemoryKind.FailedAttempt);i++)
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
            follower.Pet.State.History.Events.Count(e=>e.Source=="crossing/pond" && e.Kind==ChaoMemoryKind.FailedAttempt)!=1)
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
        peer.Pet.State.Personality=new ChaoPersonality { Solitude=-100,Kindness=100,Energetic=60,Carefree=85 };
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


    }
}

internal sealed partial class ExpeditionCompanion
{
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
            return ChaoTraversalProfile.InWater(nav.Water.Depth(p),at.Y,nav.Water.LevelAt(p));
        }
        var flight=ChaoTraversalProfile.Flight(state);
        if(!ChaoMotion.TryFlightLanding(Body,flight,Vector3.Right,dt,out var far,Wet) ||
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
        for(int i=0;i<240 && waterTrip!=null;i++)
        {
            StepWater(dt,nav,far);
            launched|=motion.Flying;
        }
        if(!launched || waterTrip!=null || motion.Flying || motion.Airborne || Flat(Body.Position,far)>.02f ||
            !state.History.Events.Any(e=>e.Source==route.Source && e.Valence>0))
            throw new InvalidOperationException($"Companion flight did not finish at the predicted dry landing: {Body.Position} vs {far}");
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
