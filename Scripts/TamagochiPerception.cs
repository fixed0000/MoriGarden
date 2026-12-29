using System.Runtime.CompilerServices;
using Godot;

namespace Mori;

internal enum TamagochiVisibility { Visible, ObserverUnavailable, TargetUnavailable, InvalidQuery, OutOfRange, OutsideFieldOfView, Occluded }

internal readonly record struct TamagochiSightResult(TamagochiVisibility Status, Vector3 Eyes)
{
    internal bool Visible => Status == TamagochiVisibility.Visible;
}

// Physical sight only. Callers keep their own scan budgets, detection and decision rules.
internal static class TamagochiPerception
{
    private sealed class LastCheck { internal TamagochiSightResult Result; }
    private static readonly ConditionalWeakTable<CharacterBody3D,LastCheck> lastChecks=new();
    internal static string? LastStatus(CharacterBody3D actor)=>
        lastChecks.TryGetValue(actor,out var last) ? last.Result.Status.ToString() : null;
    internal static string? LastEyes(CharacterBody3D actor)=>
        lastChecks.TryGetValue(actor,out var last) ? last.Result.Eyes.ToString() : null;

    private static bool Live(Node? node) =>
        GodotObject.IsInstanceValid(node) && node!.IsInsideTree() && !node.IsQueuedForDeletion();

    internal static Vector3 Eyes(CharacterBody3D actor, Vector3? position = null)
    {
        foreach (var child in actor.GetChildren())
            if (child is ImportedTamagochi art && !art.IsQueuedForDeletion())
                return (position ?? actor.GlobalPosition) + actor.GlobalBasis.Orthonormalized() * art.SimulationEyeOffset;
        return (position ?? actor.GlobalPosition) + Vector3.Up * .30f;
    }

    internal static bool SeesPeer(CharacterBody3D observer, CharacterBody3D target) =>
        Live(target) && Check(observer, Eyes(target), target).Visible;

    internal static TamagochiSightResult Check(CharacterBody3D observer, Vector3 point, Node3D? target = null,
        Vector3? observerPosition = null, Vector3? facing = null, float range = float.PositiveInfinity,
        float? minimumDot = null, float nearOmnidirectional = 0)
    {
        if (!Live(observer)) return new(TamagochiVisibility.ObserverUnavailable, default);
        var eyes = Eyes(observer, observerPosition);
        TamagochiSightResult Record(TamagochiVisibility status)
        {
            var result=new TamagochiSightResult(status,eyes);
            lastChecks.GetValue(observer,_=>new LastCheck()).Result=result;
            return result;
        }
        if (!point.IsFinite() || (target != null && (!Live(target) || target.GetWorld3D() != observer.GetWorld3D())))
            return Record(TamagochiVisibility.TargetUnavailable);
        var direction=facing ?? observer.GlobalBasis.Z;
        if(!eyes.IsFinite() || float.IsNaN(range) || range<0 || !float.IsFinite(nearOmnidirectional) ||
            nearOmnidirectional<0 || minimumDot is float limit &&
            (!float.IsFinite(limit) || limit is < -1 or > 1 || !direction.IsFinite() || direction.LengthSquared()==0))
            return Record(TamagochiVisibility.InvalidQuery);
        var delta = point - eyes;
        var flat = new Vector3(delta.X, 0, delta.Z);
        if (flat.LengthSquared() > range * range) return Record(TamagochiVisibility.OutOfRange);
        if (minimumDot is float dot && flat.LengthSquared() > nearOmnidirectional * nearOmnidirectional &&
            direction.Normalized().Dot(flat.Normalized()) < dot)
            return Record(TamagochiVisibility.OutsideFieldOfView);
        var query = PhysicsRayQueryParameters3D.Create(eyes, point, 1);
        query.Exclude = new Godot.Collections.Array<Rid> { observer.GetRid() };
        var space = observer.GetWorld3D().DirectSpaceState;
        var hit = space.IntersectRay(query);
        // A railing hides nothing: one looks between its posts.
        for (int i = 0; i < 4 && hit.Count > 0 && hit["collider"].AsGodotObject() is CollisionObject3D rail && rail.HasMeta("see_through"); i++)
        {
            var past = query.Exclude; past.Add(rail.GetRid()); query.Exclude = past;
            hit = space.IntersectRay(query);
        }
        bool visible = hit.Count == 0 || target != null && hit["collider"].AsGodotObject() is Node node &&
            (target == node || target.IsAncestorOf(node));
        return Record(visible ? TamagochiVisibility.Visible : TamagochiVisibility.Occluded);
    }
}
