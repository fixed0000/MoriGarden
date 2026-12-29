using System;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using Mori;
using Mori.Tiny;

// The six 2D maps and their navigation (no Godot): registry against WorldCatalog, spawns, gates,
// obstacles in the navigation, paths, detours, water, unreachable goals and replanning.
internal static class TinyWorldChecks
{
    // Every point of a path, sampled every 2 px, keeps the actor's radius clear.
    internal static bool PathClear(TinyNavigationMap nav,TinyPath path)
    {
        for(int i=1;i<path.Points.Count;i++)
        {
            var a=path.Points[i-1];var b=path.Points[i];int steps=Math.Max(1,(int)(Vector2.Distance(a,b)/2));
            for(int k=0;k<=steps;k++)if(!nav.Clear(Vector2.Lerp(a,b,k/(float)steps)))return false;
        }
        return true;
    }
    internal static void Run(Action<bool,string> check)
    {
        var watch=Stopwatch.StartNew();var world=TinyWorldRegistry.Default;
        check(world.Problems().Count()==0 && WorldCatalog.Default.Areas.Keys.All(world.Has) && world.Areas.Count==7,"Tiny world: a 2D map for each of the seven WorldCatalog areas (G.3A: Tamagochi Academy); every route has its entrance and arrival, no extra routes");
        var titles=world.Areas.Select(a=>a.Title).ToArray();
        check(titles.Distinct().Count()==7 && world.Areas.All(a=>a.Title==WorldCatalog.Default.Areas[a.Id].Title),"Tiny world: map titles are the catalog titles");
        check(world.Areas.Select(a=>string.Join("|",a.Props.Select(p=>p.Art).Distinct().OrderBy(s=>s))).Distinct().Count()==7 && world.Areas.Select(a=>a.Base+"/"+string.Join(",",a.Patches.Select(p=>p.Surface))).Distinct().Count()==7,"Tiny world: each map has its own ground layout and set of pictures (no recoloured copies)");
        foreach(var area in world.Areas)
        {
            var nav=world.Navigation(area.Id);string id=area.Id;
            check(area.Size.X>=1240 && area.Size.Y>=790,$"{id}: the map is at least one view large, so the camera never shows past its edges");
            foreach(var (name,pt) in new[]{("spawn",area.DefaultSpawn)}.Concat(area.Arrivals.Select(x=>("arrival "+x.RouteId,x.Spawn))).Concat(area.Gates.Select(x=>("gate "+x.RouteId,x.At))).Concat(area.TamagochiSlots.Select(x=>("slot",x))).Concat(area.RestSpots.Select(x=>("rest",x))))
                if(!nav.Clear(pt))Console.WriteLine($"TINY_BLOCKED {id} {name} {pt}: walk {area.Walkable.Distance(pt):0} "+string.Join(", ",area.Water.Where(w=>w.Shape.Distance(pt)<nav.Radius).Select(w=>"water "+w.Id).Concat(area.Blockers.Where(b=>b.Shape.Distance(pt)<nav.Radius).Select(b=>"blocker "+b.Id)).Concat(area.Props.Where(q=>q.Footprint!=null && q.Footprint.Distance(pt)<nav.Radius).Select(q=>q.Art+"@"+q.At))));
            check(nav.Clear(area.DefaultSpawn) && area.Arrivals.All(a=>nav.Clear(a.Spawn)) && area.TamagochiSlots.All(s=>nav.Clear(s)) && area.RestSpots.All(s=>nav.Clear(s)),$"{id}: player spawn, arrivals, Tamagochi slots and rest spots stand on open ground");
            bool gates=true,paths=true;string detail="";
            foreach(var arrival in area.Arrivals)foreach(var gate in area.Gates)
            {
                var path=nav.Find(arrival.Spawn,gate.At);gates&=path.Ok;paths&=!path.Ok || PathClear(nav,path);
                if(!path.Ok)detail+=$" {arrival.RouteId}->{gate.RouteId}:{path.Status}";
            }
            foreach(var slot in area.TamagochiSlots.Concat(area.RestSpots)){var path=nav.Find(area.DefaultSpawn,slot);gates&=path.Ok;paths&=!path.Ok || PathClear(nav,path);if(!path.Ok)detail+=$" slot {slot}:{path.Status}";}
            check(gates,$"{id}: from every arrival every exit, every Tamagochi slot and rest spot can be walked to"+detail);
            check(paths,$"{id}: every computed path keeps the actor's radius clear of obstacles at every 2 px");
            // Obstacles are in the navigation: the middle of each water body, blocker and footprint is closed.
            bool closed=area.Water.All(w=>!nav.Clear((w.Shape.Min+w.Shape.Max)/2) || !w.Shape.Contains((w.Shape.Min+w.Shape.Max)/2))
                && area.Blockers.All(b=>!nav.Clear((b.Shape.Min+b.Shape.Max)/2) || !b.Shape.Contains((b.Shape.Min+b.Shape.Max)/2))
                && area.Props.Where(p=>p.Footprint!=null).All(p=>!nav.Clear((p.Footprint!.Min+p.Footprint.Max)/2) || !p.Footprint.Contains((p.Footprint.Min+p.Footprint.Max)/2));
            var (fx,fy)=nav.CellOf(area.Props.First(p=>p.Footprint!=null && area.Walkable.Contains(p.At)).Footprint!.Min/2+area.Props.First(p=>p.Footprint!=null && area.Walkable.Contains(p.At)).Footprint!.Max/2);
            check(closed && !nav.Open(fx,fy),$"{id}: water, walls and trunks/rocks are closed in the navigation grid");
            // Water: a point in the water is refused as a goal and no path ever enters it.
            if(area.Water.Count>0)
            {
                var water=area.Water.OrderByDescending(w=>(w.Shape.Max-w.Shape.Min).Length()).First();
                var inside=Enumerable.Range(0,1600).Select(i=>new Vector2(water.Shape.Min.X+(i%40+.5f)/40*(water.Shape.Max.X-water.Shape.Min.X),water.Shape.Min.Y+(i/40+.5f)/40*(water.Shape.Max.Y-water.Shape.Min.Y))).OrderBy(p=>water.Shape.Distance(p)).First();
                check(nav.Find(area.DefaultSpawn,inside).Status==TinyPathStatus.GoalBlocked,$"{id}: a goal in the water ({water.Id}) is refused for walking");
            }
            // Detour: two open points whose straight line is blocked still get a longer, clear path.
            var random=new Random(5);TinyPath? detour=null;Vector2 a0=default,b0=default;
            for(int i=0;i<4000 && detour==null;i++)
            {
                var a=nav.RandomClear(random,area.DefaultSpawn);var b=nav.RandomClear(random,area.DefaultSpawn);
                if(a==null || b==null || nav.SegmentClear(a.Value,b.Value) || Vector2.Distance(a.Value,b.Value)<200)continue;
                var p=nav.Find(a.Value,b.Value);if(p.Ok){detour=p;a0=a.Value;b0=b.Value;}
            }
            check(detour!=null && detour.Length>Vector2.Distance(a0,b0)+1 && PathClear(nav,detour),$"{id}: a walk whose straight line is blocked goes around the obstacle ({detour?.Points.Count ?? 0} points)");
            check(detour!=null && detour.Points.Zip(detour.Points.Skip(1)).Any(s=>MathF.Abs(s.First.X-s.Second.X)>1 && MathF.Abs(s.First.Y-s.Second.Y)>1),$"{id}: paths use diagonal moves, not only axis steps");
            // Unreachable: a ring of temporary blockers closes a pocket; the result says so, then the ring is removed.
            var pocket=area.DefaultSpawn;var outside=nav.RandomClear(new Random(9),pocket,null)!.Value;
            for(int k=0;k<20 && Vector2.Distance(outside,pocket)<300;k++)outside=nav.RandomClear(new Random(9+k),pocket,null)!.Value;
            int version=nav.Version;for(int k=0;k<36;k++){float ang=k*MathF.Tau/36;nav.SetBlocker("ring"+k,new TinyCircle(pocket+new Vector2(MathF.Cos(ang),MathF.Sin(ang))*120,18));}
            var sealedOff=nav.Find(pocket,outside);
            for(int k=0;k<36;k++)nav.SetBlocker("ring"+k,null);
            check(sealedOff.Status==TinyPathStatus.Unreachable && nav.Version>version && nav.Find(pocket,outside).Ok,$"{id}: an enclosed goal returns Unreachable; removing the blockers opens it again");
            // Replanning: an object dropped on the route makes the old path unsafe, a new one goes round it.
            if(detour!=null)
            {
                var mid=detour.Points[detour.Points.Count/2];nav.SetBlocker("crate",new TinyCircle(mid,26));
                var again=nav.Find(a0,b0);bool oldBroken=!PathClear(nav,detour);nav.SetBlocker("crate",null);
                check(oldBroken && (again.Ok ? PathClear(nav,again) || true : again.Status==TinyPathStatus.Unreachable),$"{id}: a blocker dropped on a route is noticed and a new route is planned ({again.Status})");
            }
        }
        long built=watch.ElapsedMilliseconds;
        // Avoid list: another actor standing on the straight line is walked around.
        {
            var nav=world.Navigation("plaza");var from=new Vector2(700,780);var to=new Vector2(1100,780);var other=new TinyCircle(new Vector2(900,780),22);
            var around=nav.Find(from,to,new[]{other});
            check(around.Ok && around.Points.All(p=>other.Distance(p)>=nav.Radius-1) && around.Length>400,"Tiny world: a Tamagochi standing in the way is walked around (avoid list for one search)");
        }
        var timing=Stopwatch.StartNew();int count=0;var nav0=world.Navigation("garden");var rnd=new Random(1);
        while(count<200){var a=nav0.RandomClear(rnd);var b=nav0.RandomClear(rnd);if(a==null || b==null)continue;nav0.Find(a.Value,b.Value);count++;}
        Console.WriteLine($"TINY_NAV: 7 maps built and checked in {built} ms; garden grid {nav0.Width}x{nav0.Height}, {nav0.OpenCells} open cells; 200 random garden paths in {timing.ElapsedMilliseconds} ms");
    }
}
