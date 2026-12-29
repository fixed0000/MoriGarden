using System;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Mori;

// Pure navigation runtime checks. Physical footing, obstacles, slopes, water and real
// walking are verified in the Godot --garden-navigation-check scene.
internal static class TamagochiGroundNavigationChecks
{
    internal static void Run(Action<bool,string> check)
    {
        const float dt=.05f;
        // P — steady walking is progress.
        var progress=new TamagochiNavigationProgress();var goal=new Vector2(10,0);var at=Vector2.Zero;bool stalled=false;
        for(int i=0;i<200;i++){at+=new Vector2(.04f,0);stalled|=progress.Update(at,0,goal,true,dt)!=NavigationProgressState.Moving;}
        check(!stalled && progress.StallTime==0,"Nav P steady walking is never a stall");
        // Q — turning in place is not a failure, even for several seconds.
        progress.Reset();stalled=false;float yaw=0;
        for(int i=0;i<80;i++){yaw+=1.65f*dt;stalled|=progress.Update(at,yaw,goal,true,dt)==NavigationProgressState.Stalled;}
        check(!stalled,"Nav Q a four-second turn in place is not a stall");
        // Intentional standing (no movement request) is idle, not stuck.
        progress.Reset();for(int i=0;i<200;i++)progress.Update(at,0,goal,false,dt);
        check(progress.State==NavigationProgressState.Idle && progress.StallTime==0,"Nav Q intentional standing is idle");
        // R — a body that asks to move but stays put is detected after the 2.5 s window, not before.
        progress.Reset();int first=-1;
        for(int i=0;i<80;i++)if(progress.Update(at,0,goal,true,dt)==NavigationProgressState.Stalled && first<0)first=i;
        check(first>=49 && first<=51,"Nav R true stall detected at the 2.5 s window");
        // D (Route D) — a correct detour that moves away from the final goal still counts as progress.
        progress.Reset();var detour=new Vector2(0,3);stalled=false;at=Vector2.Zero;
        for(int i=0;i<60;i++){at+=new Vector2(0,.045f);stalled|=progress.Update(at,0,detour,true,dt)!=NavigationProgressState.Moving;}
        check(!stalled,"Nav Route D progress is measured toward the detour point, not the far goal");
        // A walker circling without getting closer is reported after the route window.
        progress.Reset();var center=new Vector2(0,0);var seen=NavigationProgressState.Moving;
        for(int i=0;i<200;i++){float angle=i*.08f;var p=center+new Vector2(MathF.Cos(angle),MathF.Sin(angle))*1.5f;var s=progress.Update(p,angle,new Vector2(8,0),true,dt);if(s==NavigationProgressState.NoRouteProgress)seen=s;}
        check(seen==NavigationProgressState.NoRouteProgress,"Nav R circling without approaching is detected as no route progress");

        // L — deterministic choice with a controlled RNG; J/K — selection bounds.
        float[] distances={2.1f,2.6f,3.3f,4.0f,4.6f,5.1f};
        int Pick(int seed){var r=new Random(seed);return TamagochiWanderChoice.Choose(distances,5.4f,()=>(float)r.NextDouble());}
        check(Enumerable.Range(0,20).All(s=>Pick(s)==Pick(s)),"Nav L fixed seed repeats the same choice");
        var picks=Enumerable.Range(0,600).Select(Pick).ToArray();
        check(picks.All(i=>i>=0 && i<distances.Length),"Nav J chosen index is always one of the verified candidates");
        check(TamagochiWanderChoice.Choose(Array.Empty<float>(),5.4f,()=>.5f)==-1,"Nav K no candidates returns an explicit no-route result");
        var bands=picks.Select(i=>TamagochiWanderChoice.Band(distances[i],5.4f)).GroupBy(b=>b).ToDictionary(g=>g.Key,g=>g.Count());
        check(bands.Count==3 && bands.Values.All(c=>c>120),"Nav J soft distance diversity: near, middle and far are all chosen");
        check(picks.Count(i=>i==distances.Length-1)<300,"Nav J the farthest point is not chosen automatically");

        // N — side memory: no left/right flip every frame, and repeated flips exhaust the route.
        var sides=new DetourSideMemory();sides.Choose(1);sides.Tick(dt);
        check(sides.Holding && sides.Preferred(-1)==1,"Nav N held detour side is preferred over the natural side");
        for(int i=0;i<30;i++)sides.Tick(dt);
        check(!sides.Holding && sides.Preferred(-1)==1,"Nav N recent side remains the first try after the hold");
        sides.Reset();sides.Choose(1);sides.Choose(-1);sides.Choose(1);
        check(!sides.Exhausted && sides.Flips==2,"Nav N two flips are tolerated");
        sides.Choose(-1);check(sides.Exhausted,"Nav N left/right/left/right exhausts the local detour");
        sides.Reset();sides.Choose(1);for(int i=0;i<100;i++)sides.Tick(dt);sides.Choose(-1);
        check(sides.Flips==0,"Nav N a side change after a long, successful hold is not an oscillation");
        sides.Reset();sides.Choose(1);sides.Choose(-1);for(int i=0;i<100;i++)sides.Tick(dt);
        check(sides.Flips==0,"Nav N flip count decays after the window");

        // S/T — failed goals are avoided briefly and forgotten afterwards.
        var problems=new ProblemGoalMemory();problems.Add(new Vector2(3,4),10);
        check(problems.IsProblem(new Vector2(3.5f,4),15) && !problems.IsProblem(new Vector2(6,4),15),"Nav S a failed goal is avoided nearby only");
        check(!problems.IsProblem(new Vector2(3,4),10+ProblemGoalMemory.Cooldown+.1f),"Nav S problem goals expire after the cooldown");
        for(int i=0;i<20;i++)problems.Add(new Vector2(i*5,0),20);
        check(problems.Count==ProblemGoalMemory.Capacity,"Nav T problem memory is bounded");
        problems.Clear();check(problems.Count==0,"Nav T failure cleanup releases remembered goals");

        // U — two walkers never share mutable route state.
        var a=new TamagochiNavigationProgress();var b=new TamagochiNavigationProgress();
        for(int i=0;i<60;i++){a.Update(Vector2.Zero,0,goal,true,dt);b.Update(new Vector2(i*.05f,0),0,goal,true,dt);}
        check(a.State==NavigationProgressState.Stalled && b.State==NavigationProgressState.Moving,"Nav U independent Tamagochi keep independent progress state");
        var sa=new DetourSideMemory();var sb=new DetourSideMemory();sa.Choose(1);sa.Choose(-1);sa.Choose(1);sa.Choose(-1);
        check(sa.Exhausted && !sb.Exhausted && sb.Side==0,"Nav U independent Tamagochi keep independent detour sides");

        var route=new TamagochiRoute<Vector3>(point=>point);
        var original=new Vector3(5,1,0);
        route.SetGoal(original);
        route.SetPath(new[]{new Vector3(2,1,0)});
        check(route.Aim(new(2,1,0),.45f)==null && !route.Complete(new(2,1,0),.45f) &&
            route.Goal==original,"A partial route does not replace or complete the original goal");
        check(!route.Complete(new(5,0,0),.45f) && route.Complete(original,.45f),"Route completion checks height as well as lateral proximity");
        route.Cancel("pickup");
        check(route.Goal==null && route.CancelReason=="pickup" && route.Remaining==0,"Cancellation releases the path and records its reason");
        route.SetGoal(original);
        route.SetPath(new[]{original});
        check(route.Retry("block") && route.Retry("block") && !route.Retry("blocked again") &&
            route.IsProblem(original) && route.Status==TamagochiRouteStatus.Unreachable,"Repeated block has bounded, local recovery");
        check(!new TamagochiRoute<Vector3>(point=>point).IsProblem(original),"A different Tamagochi can still plan to a blocked Tamagochi's goal");
        // W (U.4.5) — a waypoint without progress is not chosen again; the goal itself is left to the retry limit.
        var guarded=new TamagochiRoute<Vector3>(point=>point);guarded.SetGoal(new(10,0,0));guarded.SetPath(new[]{new Vector3(4,0,2),new Vector3(10,0,0)});
        var occupied=new Vector3(4,0,2);var destination=new Vector3(10,0,0);
        var bypass=new TamagochiRoute<Vector3>(point=>point);
        bypass.SetGoal(destination);bypass.SetPath(new[]{occupied,destination});
        check(!bypass.TryBypassWaypoint((_,_)=>false) && bypass.Waypoint==occupied,
            "A blocked bypass keeps the current waypoint");
        check(bypass.TryBypassWaypoint((current,next)=>current==occupied && next==destination) &&
            bypass.Waypoint==destination && bypass.Goal==destination && bypass.Retries==0,
            "A safe bypass skips the occupied waypoint without replacing the goal or consuming a retry");
        check(!bypass.TryBypassWaypoint((_,_)=>true) && bypass.Waypoint==destination,
            "A bypass cannot skip the final waypoint");
        guarded.MarkBlocked(new(4,0,2));guarded.MarkBlocked(new(10.3f,0,0));
        check(guarded.IsProblem(new(4.5f,0,2)) && !guarded.IsProblem(new(4,0,-2)) && !guarded.IsProblem(new(10,0,0)),
            "Nav W a blocked detour spot is avoided on replanning while the goal stays plannable");
        progress.Reset();stalled=false;
        for(int i=0;i<240;i++)stalled|=progress.Update(new(i*.0015f,0),0,goal,true,dt,.03f)!=NavigationProgressState.Moving;
        check(!stalled,"Measured slow crawling remains progress");

        // Route G — saved leisure identities and geometry are unchanged by navigation work.
        string catalog=string.Join(";",LeisureDestinationCatalog.All.Select(d=>d.Id+"="+string.Join("|",d.Points.Select(p=>$"{p.X},{p.Y},{p.Z}"))));
        check(catalog=="garden/leisure/route-0=12,0,12|23,0,12|34,0,12|45,0,12;garden/leisure/route-1=-15,0,14|-25,0,14|-35,0,14|-45,0,14;"+
            "garden/leisure/route-2=36,0,5|36,0,17|36,0,29|36,0,36;garden/leisure/route-3=-10,0,25|-22,0,30|-34,0,35|-46,0,40;"+
            "garden/leisure/sky-0=0,0,12;garden/leisure/sky-1=11,0,10;garden/leisure/sky-2=-2,0,4;garden/leisure/sky-3=14,0,-1","Nav Route G all eight leisure IDs and order are preserved; route-0 follows the moved courtyard (U.4.5)");

        // V — the navigation runtime never touches serialized pet state.
        var pet=new PetState{Personality=new(),PersonalitySchemaVersion=1};pet.EnsureStatisticsTree();
        string before=JsonSerializer.Serialize(pet);
        var p2=new TamagochiNavigationProgress();for(int i=0;i<100;i++)p2.Update(Vector2.Zero,0,goal,true,dt);
        new ProblemGoalMemory().Add(Vector2.One,0);
        check(JsonSerializer.Serialize(pet)==before && !before.Contains("Navigation") && !before.Contains("Detour"),"Nav V no save mutation and no runtime navigation fields in JSON");
    }
}
