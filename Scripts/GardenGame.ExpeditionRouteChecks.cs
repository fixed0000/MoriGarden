using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private async Task CheckExpeditionRouteRuntime(ExpeditionTeam team)
    {
        SetPhysicsProcess(false);
        var nav=team.Navigation;
        var camp=nav.Nearest(new(0,0,18));
        var destination=nav.Nearest(new(4.8f,0,18));
        var otherEnd=nav.Nearest(new(-6.4f,0,21));
        team.Reposition(camp);
        var first=team.Members[0];
        var second=team.Members[1];
        first.Body.Position=camp;
        second.Body.Position=nav.Nearest(new(-3.2f,0,21));
        var graphPath=nav.Path(camp,destination);
        if(graphPath.Length<2 || nav.EdgeAt(graphPath[0],graphPath[1]) is not {} edge)
            throw new InvalidOperationException("Expected a real graph edge at the route fixture");
        var otherPlan=nav.Plan(first.Body,destination,Exclude,out _);
        if(otherPlan.Length==0 || !graphPath.SequenceEqual(nav.Path(camp,destination)))
            throw new InvalidOperationException("A per-query edge exclusion modified the team's graph");
        bool Exclude(long a,long b)=>(Math.Min(a,b),Math.Max(a,b))==edge;

        var wall=new StaticBody3D { Position=destination+Vector3.Up*.7f };
        wall.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(.9f,1.4f,.9f) } });
        world.AddChild(wall);
        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        first.Pet.State.Run=35;
        second.Pet.State.Run=667;
        first.SetIntent(ExpeditionIntent.Follow,destination,60);
        second.SetIntent(ExpeditionIntent.Explore,otherEnd,60);
        const float dt=1f/60;
        for(int i=0;i<2400 && !second.AtGoal;i++)
        {
            first.Step(dt,nav,camera,camp);
            second.Step(dt,nav,camera,camp);
        }
        if(first.AtGoal || first.Goal!=destination || first.NavigationFailure<8 || !second.AtGoal)
            throw new InvalidOperationException($"Possibly shared failure or false arrival: {first.RouteDebug}; {second.RouteDebug}");

        wall.QueueFree();
        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        float maxStep=0;
        for(int i=0;i<4200 && !first.AtGoal;i++)
        {
            var before=first.Body.Position;
            first.Step(dt,nav,camera,camp);
            maxStep=Mathf.Max(maxStep,first.Body.Position.DistanceTo(before));
        }
        if(!first.AtGoal || first.Goal!=destination || maxStep>.12f)
            throw new InvalidOperationException($"The original destination did not recover after the block: {first.RouteDebug}");

        // The player standing on the straight line back to camp: the companion steps around
        // the player (never through), keeps its original goal and still arrives.
        var blocker=destination.Lerp(camp,.5f);
        first.SetIntent(ExpeditionIntent.Explore,camp,60);
        float closest=float.MaxValue;
        for(int i=0;i<3600 && !first.AtGoal;i++)
        {
            first.Step(dt,nav,camera,blocker);
            closest=Mathf.Min(closest,ExpeditionCompanion.Flat(first.Body.Position,blocker));
        }
        if(!first.AtGoal || first.Goal!=camp || closest<.44f)
            throw new InvalidOperationException($"Player on the route: arrived {first.AtGoal}, closest {closest:F2} m: {first.RouteDebug}");
        GD.Print($"EXPEDITION_PLAYER_BLOCK: passed the player at {closest:F2} m and arrived");

        // The seed-31 route passed between the player and another Tamagochi. Use actual
        // team contacts, with Wait keeping the test's Follow destination fixed.
        var laneGoal=nav.Nearest(new(-1.6f,0,17.6f));
        team.Command("Wait",camp);
        player.Position=camp;
        first.Body.Position=new(.735f,nav.Height(.735f,17.01f),17.01f);
        second.Body.Position=new(.38f,nav.Height(.38f,16.91f),16.91f);
        second.SetIntent(ExpeditionIntent.Observe,second.Body.Position,60);
        team.Members[2].SetIntent(ExpeditionIntent.Observe,team.Members[2].Body.Position,60);
        first.SetIntent(ExpeditionIntent.Follow,laneGoal,60);
        float greatestFailure=0;
        for(int i=0;i<720 && !first.AtGoal;i++)
        {
            team.Step(dt,player.Position,camera);
            greatestFailure=Mathf.Max(greatestFailure,first.NavigationFailure);
        }
        if(!first.AtGoal || first.Goal!=laneGoal)
            throw new InvalidOperationException($"Crowded Follow route did not reach its original destination: {first.RouteDebug}");
        GD.Print($"EXPEDITION_CROWDED_FOLLOW_OK: peak no-progress {greatestFailure:F2} s");
        first.BeginHeld();
        if(first.AtGoal)throw new InvalidOperationException("Pickup kept a finished route");

        team.Reposition(camp);
        first.EndHeld(camp);
        team.Command("Wait",camp);
        float travel=0;
        for(int i=0;i<21600;i++)
        {
            var before=team.Members.Select(m=>m.Body.Position).ToArray();
            team.Step(dt,camp,camera);
            for(int index=0;index<team.Members.Count;index++)
            {
                var at=team.Members[index].Body.Position;
                float step=at.DistanceTo(before[index]);
                travel+=step;
                if(step>.25f || nav.Water.Contains(at))
                    throw new InvalidOperationException($"Autonomy left the dry camp or relocated a companion: {at}");
            }
            if(i%900==0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        }
        if(travel<6 || team.Members.Any(m=>m.Recoveries!=0) || team.Members.Count!=3)
            throw new InvalidOperationException("Camp did not retain an autonomous three-Tamagochi team");
        GD.Print($"EXPEDITION_NAVIGATION_OK: local block, unchanged goal, retry, player on the route, pickup and 360 seconds of camp autonomy ({travel:F1} m)");
    }
}
