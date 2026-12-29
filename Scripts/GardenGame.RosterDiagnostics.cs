using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Mori;

// --roster-diagnostics (FIX.U7B): one table "save record <-> garden node <-> zone" for every resident,
// next to the expedition roster built from the same records. Runs only on a copied save inside the
// project artifacts (MORI_SAVE_DIRECTORY); the garden runs normally for a few seconds, a screenshot is
// taken at every resident that has no visible node or stands where the player cannot see it.
public partial class GardenGame
{
    private int rosterFrame=-1;
    private readonly List<object> rosterSnapshots=new();
    private string rosterFolder="";
    private bool RosterDiagnosticsActive=>OS.GetCmdlineUserArgs().Contains("--roster-diagnostics");

    internal object RosterTable(string moment)
    {
        var roster=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToHashSet();
        var nodes=world.GetChildren().OfType<GardenEgg>().ToArray();
        var rows=pet.GardenEggs.Select(e=>
        {
            var node=nodes.FirstOrDefault(n=>n.Data==e);
            var at=node?.GlobalPosition;
            bool pond=at is {} p && GardenArt.IsPondWater(p);
            var screen=at is {} q && camera.IsPositionInFrustum(q+Vector3.Up*.3f);
            return new
            {
                id=e.Id,color=e.Color,slot=e.Slot,hatched=e.Hatched,name=e.Tamagochi?.Name,canAct=e.Tamagochi?.CanAct,
                energy=e.Tamagochi?.Energy,run=e.Tamagochi?.Run,swim=e.Tamagochi?.Swim,respondsToCall=e.Tamagochi?.RespondsToCall,
                saved=$"{e.X:0.00},{e.Y:0.00},{e.Z:0.00}",
                node=node!=null,duplicateNodes=nodes.Count(n=>n.Data==e || n.Data.Id==e.Id),
                visibleInTree=node?.IsVisibleInTree(),position=at is {} r ? $"{r.X:0.00},{r.Y:0.00},{r.Z:0.00}" : null,
                inPond=pond,belowWaterSurface=pond && at!.Value.Y<-.05f,asleep=node?.Asleep,inFlight=node?.InFlight,onScreen=screen,
                inExpeditionRoster=roster.Contains(e.Id),
                embeddedIn=node==null ? null : EmbeddedIn(node),
                setDownAtSaved=node==null ? null : TamagochiSetDown.Check(GetWorld3D().DirectSpaceState,TamagochiBodySize.Of(node),new(e.X,e.Y,e.Z),SetDownArea(),
                    new Godot.Collections.Array<Rid>{player.GetRid(),node.GetRid()},System.Array.Empty<TamagochiSetDown.Other>(),out var savedFloor) ?? $"ok, floor {savedFloor}",
                executor=node==null ? null : ExecutorState(node),
                navigation=node!=null && NavigationDiagnostics.TryGetValue(e.Id,out var nav) ? nav : null,
            };
        }).ToArray();
        var orphanNodes=nodes.Where(n=>!pet.GardenEggs.Contains(n.Data)).Select(n=>new{id=n.Data.Id,color=n.Data.Color,position=n.GlobalPosition.ToString()}).ToArray();
        return new{moment,zone=zone.ToString(),records=pet.GardenEggs.Count,nodes=nodes.Length,roster=roster.ToArray(),rows,orphanNodes};
    }

    // The resident's own collision sphere against the static world: what it is stuck inside, if anything.
    // sink: how far into the ground a body may sit before it counts (resting contact is a few cm).
    internal string[] EmbeddedIn(CharacterBody3D body,float sink=0)
    {
        using var probe=new SphereShape3D{Radius=.16f};
        using var query=new PhysicsShapeQueryParameters3D{Shape=probe,CollisionMask=1,Transform=new(Basis.Identity,body.GlobalPosition+Vector3.Up*(.18f+sink)),
            Exclude=new(){body.GetRid(),player.GetRid()}};
        return GetWorld3D().DirectSpaceState.IntersectShape(query,8).Select(hit=>hit["collider"].AsGodotObject() is Node n ? n.GetPath().ToString() : "?").ToArray();
    }

    // Read-only: which early exit of GardenEgg.AdvanceTamagochi owns the frame (private executor state, via reflection).
    private object ExecutorState(GardenEgg node)
    {
        object? Field(object owner,string name)=>owner.GetType().GetField(name,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public)?.GetValue(owner);
        object? Prop(object? owner,string name)=>owner?.GetType().GetProperty(name,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public)?.GetValue(owner);
        // U.8.1: the loop's executors and timers live in the resident's TamagochiAutonomyExecutor ("autonomy").
        var autonomy=Field(node,"autonomy");
        var distress=Field(node,"distress");var rest=Field(autonomy!,"Rest");var rising=Field(autonomy!,"Rising");
        return new{machine=LayerOf(node)?.InMachine==true,intro=introductions.Uses(node),ball=ballGame.Uses(node),music=musicGroup.Uses(node),casual=casualSocial.Uses(node),together=together.Uses(node),walk=companionWalk.Uses(node),sharedRest=sharedRest.Uses(node),held=node==heldEgg,reserved=Field(node,"reserved"),paired=courtship.IsPaired(node),distressBusy=Prop(distress,"Busy"),distressUpset=Prop(distress,"Upset"),
            rising=Prop(rising,"Active"),callRemaining=Field(autonomy!,"CallRemaining"),
            restRequested=Prop(rest,"Requested"),restDisplaced=Prop(rest,"Displaced"),swimming=node.Motion.IsSwimmingAt(node),
            airborne=node.Motion.Airborne,leavingPond=node.Motion.LeavingPond,groundSpeed=node.Motion.GroundSpeed,blocked=node.Motion.BlockedTime,
            steps=node.Motion.StepCount,lastRequest=node.Motion.LastRequest.ToString(),
            motionFields=new[]{"wall","shoreExit","waterTime","speed","recovery","cliffLeg","airborne","bankTime","shoreRest","driftingToIsland","deepWaterTarget","climbing","flying"}.ToDictionary(n=>n,n=>Field(node.Motion,n)?.ToString()),
            pose=ImportedTamagochi.VisualSnapshot(node.Art,node,node.Motion.AirPhase)};
    }

    private void RunRosterDiagnostics()
    {
        rosterFrame++;
        if(rosterFrame==0)
        {
            string copy=OS.GetEnvironment("MORI_SAVE_DIRECTORY");
            string artifacts=Path.GetFullPath(ProjectSettings.GlobalizePath("res://artifacts"));
            if(string.IsNullOrWhiteSpace(copy) || !Path.GetFullPath(copy).StartsWith(artifacts,System.StringComparison.OrdinalIgnoreCase))
            { GD.PushError("ROSTER_DIAGNOSTICS_FAILED: run it on a copied save inside artifacts (MORI_SAVE_DIRECTORY)."); GetTree().Quit(1); return; }
            rosterFolder=copy;
            rosterSnapshots.Add(RosterTable("loaded"));
            if(zone!=GardenZone.Garden){carrying=false;SwitchZone(GardenZone.Garden);}
            return;
        }
        if(rosterFrame==3)rosterSnapshots.Add(RosterTable("garden entered"));
        if(rosterFrame==600)
        {
            rosterSnapshots.Add(RosterTable("after 10 s"));
            int shot=0;
            foreach(var node in world.GetChildren().OfType<GardenEgg>())
            {
                var at=node.GlobalPosition;
                camera.GlobalPosition=at+new Vector3(0,2.4f,3.2f);camera.LookAt(at+Vector3.Up*.2f);
                RenderingServer.ForceDraw();
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(rosterFolder,$"resident-{shot++}-{node.Data.Color}-{node.Data.Id[..6]}.png"));
            }
            File.WriteAllText(Path.Combine(rosterFolder,"roster-diagnostics.json"),JsonSerializer.Serialize(rosterSnapshots,new JsonSerializerOptions{WriteIndented=true}));
            GD.Print("ROSTER_DIAGNOSTICS_OK: "+JsonSerializer.Serialize(rosterSnapshots));
            GetTree().Quit();
        }
    }
}
