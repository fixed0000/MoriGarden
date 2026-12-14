using System.Runtime.CompilerServices;
using Godot;

namespace Mori;

internal enum ChaoVisibility { Visible, ObserverUnavailable, TargetUnavailable, OutOfRange, OutsideFieldOfView, Occluded }

internal readonly record struct ChaoSightResult(ChaoVisibility Status, Vector3 Eyes)
{
    internal bool Visible => Status == ChaoVisibility.Visible;
}

// Physical sight only. Callers keep their own scan budgets, detection and decision rules.
internal static class ChaoPerception
{
    private sealed class LastCheck { internal ChaoVisibility Status; }
    private static readonly ConditionalWeakTable<CharacterBody3D,LastCheck> lastChecks=new();
    internal static string? LastStatus(CharacterBody3D actor)=>
        lastChecks.TryGetValue(actor,out var last) ? last.Status.ToString() : null;

    private static bool Live(Node? node) =>
        GodotObject.IsInstanceValid(node) && node!.IsInsideTree() && !node.IsQueuedForDeletion();

    internal static Vector3 Eyes(CharacterBody3D actor, Vector3? position = null)
    {
        foreach (var child in actor.GetChildren())
            if (child is ImportedChao art && !art.IsQueuedForDeletion())
                return (position ?? actor.GlobalPosition) + Vector3.Up * art.SimulationEyeHeight;
        return (position ?? actor.GlobalPosition) + Vector3.Up * .30f;
    }

    internal static bool SeesPeer(CharacterBody3D observer, CharacterBody3D target) =>
        Live(target) && Check(observer, Eyes(target), target).Visible;

    internal static ChaoSightResult Check(CharacterBody3D observer, Vector3 point, Node3D? target = null,
        Vector3? observerPosition = null, Vector3? facing = null, float range = float.PositiveInfinity,
        float? minimumDot = null, float nearOmnidirectional = 0)
    {
        if (!Live(observer)) return new(ChaoVisibility.ObserverUnavailable, default);
        var eyes = Eyes(observer, observerPosition);
        ChaoSightResult Record(ChaoVisibility status)
        {
            lastChecks.GetValue(observer,_=>new LastCheck()).Status=status;
            return new(status,eyes);
        }
        if (!point.IsFinite() || (target != null && (!Live(target) || target.GetWorld3D() != observer.GetWorld3D())))
            return Record(ChaoVisibility.TargetUnavailable);
        var delta = point - eyes;
        var flat = new Vector3(delta.X, 0, delta.Z);
        if (flat.LengthSquared() > range * range) return Record(ChaoVisibility.OutOfRange);
        if (minimumDot is float dot && flat.LengthSquared() > nearOmnidirectional * nearOmnidirectional &&
            (facing ?? observer.GlobalBasis.Z).Normalized().Dot(flat.Normalized()) < dot)
            return Record(ChaoVisibility.OutsideFieldOfView);
        var query = PhysicsRayQueryParameters3D.Create(eyes, point, 1);
        query.Exclude = new Godot.Collections.Array<Rid> { observer.GetRid() };
        var hit = observer.GetWorld3D().DirectSpaceState.IntersectRay(query);
        bool visible = hit.Count == 0 || target != null && hit["collider"].AsGodotObject() is Node node &&
            (target == node || target.IsAncestorOf(node));
        return Record(visible ? ChaoVisibility.Visible : ChaoVisibility.Occluded);
    }
}
