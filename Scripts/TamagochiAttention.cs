using System;
using System.Collections.Generic;
using Godot;

namespace Mori;

internal readonly record struct TamagochiAttentionOwner(string Source, Guid Lifetime)
{
    internal static TamagochiAttentionOwner Runtime(string source) => new(source, Guid.NewGuid());
}

internal sealed class TamagochiAttention
{
    private sealed record Request(Vector3 Point, Node3D? Target, float Until, int Priority, TamagochiAction? Action)
    {
        internal bool Current(float now) => now < Until && (Action == null || Action.Lifecycle?.Owns(Action)==true) &&
            (Target == null || GodotObject.IsInstanceValid(Target) && Target.IsInsideTree() && !Target.IsQueuedForDeletion());
        internal Vector3 Position => Target == null ? Point : Target.GlobalPosition + Point;
    }

    private readonly Dictionary<TamagochiAttentionOwner, Request> requests = new();
    private readonly List<TamagochiAttentionOwner> expired = new();
    internal string? Owner { get; private set; }
    internal Guid? Token { get; private set; }
    internal int? Priority { get; private set; }

    internal void Set(TamagochiAttentionOwner owner, Vector3 point, Node3D? target, float until, int priority, TamagochiAction? action)
    {
        if(action!=null && (owner.Lifetime!=action.Id || action.Lifecycle?.Owns(action)!=true))return;
        requests[owner] = new(point, target, until, priority, action);
    }

    internal bool Release(TamagochiAttentionOwner owner) => requests.Remove(owner);

    internal void MoveCurrentTo(TamagochiAttention next,float now)
    {
        foreach(var (owner,request) in requests)
            if(request.Current(now) && owner.Lifetime!=Guid.Empty)
                next.requests[owner]=request;
        requests.Clear();
    }

    internal Vector3? Resolve(float now)
    {
        Request? best = null;
        TamagochiAttentionOwner bestOwner = default;
        foreach (var (owner, request) in requests)
        {
            if (!request.Current(now)) { expired.Add(owner); continue; }
            if (best != null && (request.Priority < best.Priority ||
                request.Priority == best.Priority && Compare(owner,request,bestOwner,best) >= 0)) continue;
            best = request;
            bestOwner = owner;
        }
        foreach (var owner in expired) requests.Remove(owner);
        expired.Clear();
        Owner=best==null ? null : bestOwner.Source;
        Token=best==null ? null : bestOwner.Lifetime;
        Priority=best?.Priority;
        return best?.Position;
    }

    private static int Compare(TamagochiAttentionOwner leftOwner,Request left,TamagochiAttentionOwner rightOwner,Request right)
    {
        int source=string.CompareOrdinal(leftOwner.Source,rightOwner.Source);
        if(source!=0)return source;
        int target=string.CompareOrdinal(left.Target?.GetPath().ToString(),right.Target?.GetPath().ToString());
        if(target!=0)return target;
        var a=left.Position;var b=right.Position;
        int x=a.X.CompareTo(b.X);if(x!=0)return x;
        int y=a.Y.CompareTo(b.Y);return y!=0 ? y : a.Z.CompareTo(b.Z);
    }
}
