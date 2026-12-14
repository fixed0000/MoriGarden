using System;
using System.Collections.Generic;
using Godot;

namespace Mori;

internal readonly record struct ChaoAttentionOwner(string Source, Guid Lifetime)
{
    internal static ChaoAttentionOwner Runtime(string source) => new(source, Guid.NewGuid());
}

internal sealed class ChaoAttention
{
    private sealed record Request(Vector3 Point, Node3D? Target, float Until, int Priority, ChaoAction? Action)
    {
        internal bool Current(float now) => now < Until && Action?.Outcome == null &&
            (Target == null || GodotObject.IsInstanceValid(Target) && Target.IsInsideTree() && !Target.IsQueuedForDeletion());
        internal Vector3 Position => Target == null ? Point : Target.GlobalPosition + Point;
    }

    private readonly Dictionary<ChaoAttentionOwner, Request> requests = new();
    private readonly List<ChaoAttentionOwner> expired = new();
    internal string? Owner { get; private set; }
    internal int? Priority { get; private set; }

    internal void Set(ChaoAttentionOwner owner, Vector3 point, Node3D? target, float until, int priority, ChaoAction? action) =>
        requests[owner] = new(point, target, until, priority, action);

    internal bool Release(ChaoAttentionOwner owner) => requests.Remove(owner);

    internal Vector3? Resolve(float now)
    {
        Request? best = null;
        ChaoAttentionOwner bestOwner = default;
        foreach (var (owner, request) in requests)
        {
            if (!request.Current(now)) { expired.Add(owner); continue; }
            if (best != null && (request.Priority < best.Priority ||
                request.Priority == best.Priority && Compare(owner,bestOwner) >= 0)) continue;
            best = request;
            bestOwner = owner;
        }
        foreach (var owner in expired) requests.Remove(owner);
        expired.Clear();
        Owner=best==null ? null : bestOwner.Source;
        Priority=best?.Priority;
        return best?.Position;
    }

    private static int Compare(ChaoAttentionOwner left, ChaoAttentionOwner right)
    {
        int source = string.CompareOrdinal(left.Source, right.Source);
        return source != 0 ? source : left.Lifetime.CompareTo(right.Lifetime);
    }
}
