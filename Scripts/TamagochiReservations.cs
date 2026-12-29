using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

internal readonly record struct ResourceKey(Guid SessionId,string Area,string Kind,string Identity);
internal readonly record struct ReservationOwner(Guid SessionId,string TamagochiId,Guid ActionId,string Executor,Guid? SharedSessionId=null)
{
    internal static ReservationOwner For(TamagochiAction action)=>new(action.SessionId,action.TamagochiId,action.Id,action.Owner,action.SharedSessionId);
}
internal sealed record ResourceRequest(ResourceKey Key,object? Data=null,Func<bool>? Valid=null,
    Func<ResourceReservation,bool>? Conflicts=null);
internal sealed record ResourceReservation(Guid ReservationId,ReservationOwner Owner,ResourceRequest Request);
internal enum ReservationRelease { Released, Missing, Stale }

internal sealed class TamagochiReservations
{
    private readonly Dictionary<ResourceKey,ResourceReservation> current=new();
    private readonly Dictionary<string,string> lastRefusal=new();
    private void RememberRefusal(string tamagochiId,string reason)
    {
        if(lastRefusal.Count>=64 && !lastRefusal.ContainsKey(tamagochiId))lastRefusal.Remove(lastRefusal.Keys.First());
        lastRefusal[tamagochiId]=reason;
    }
    internal Guid SessionId { get; }=Guid.NewGuid();
    internal int Acquired { get; private set; }
    internal int Released { get; private set; }
    internal int Transferred { get; private set; }
    internal int Rejected { get; private set; }
    internal int Invalidated { get; private set; }
    internal ResourceKey Key(string area,string kind,string identity)=>new(SessionId,area,kind,identity);
    internal ReservationOwner Begin(string tamagochiId,string executor,Guid? shared=null)=>new(SessionId,tamagochiId,Guid.NewGuid(),executor,shared);
    internal IEnumerable<ResourceReservation> Entries=>current.Values;
    internal ResourceReservation? Find(ResourceKey key)=>current.GetValueOrDefault(key);
    internal bool Owns(ResourceReservation lease)=>ReferenceEquals(Find(lease.Request.Key),lease);
    internal bool IsAvailable(ResourceRequest request,ReservationOwner? owner=null)=>
        request.Key.SessionId==SessionId && request.Valid?.Invoke()!=false &&
        (!current.TryGetValue(request.Key,out var existing) || existing.Owner==owner) &&
        (request.Conflicts==null || !current.Values.Any(other=>other.Request.Key!=request.Key &&
            other.Request.Key.Area==request.Key.Area && request.Conflicts(other)));

    internal ResourceReservation? Acquire(ResourceRequest request,ReservationOwner owner)
    {
        if(owner.SessionId!=SessionId || !IsAvailable(request,owner))
        {
            Rejected++;RememberRefusal(owner.TamagochiId,$"{request.Key.Kind}: occupied or unavailable");
            return null;
        }
        if(current.TryGetValue(request.Key,out var existing))return existing;
        var lease=new ResourceReservation(Guid.NewGuid(),owner,request);
        current.Add(request.Key,lease);Acquired++;return lease;
    }

    internal IReadOnlyList<ResourceReservation>? AcquireGroup(IEnumerable<ResourceRequest> requests,ReservationOwner owner)
    {
        var added=new List<ResourceReservation>();
        var leases=new List<ResourceReservation>();
        bool committed=false;
        try
        {
            foreach(var request in requests)
            {
                var previous=Find(request.Key);
                var lease=Acquire(request,owner);
                if(lease==null)return null;
                if(previous==null)added.Add(lease);
                if(!leases.Contains(lease))leases.Add(lease);
            }
            committed=true;return leases.AsReadOnly();
        }
        finally{if(!committed)foreach(var lease in added)Release(lease);}
    }

    internal ResourceReservation? AcquireForAction(ResourceRequest request,TamagochiActionLifecycle lifecycle,TamagochiAction action)
    {
        if(!lifecycle.Owns(action))return null;
        var previous=Find(request.Key);
        var lease=Acquire(request,ReservationOwner.For(action));
        if(lease==null || ReferenceEquals(lease,previous))return lease;
        // Missing and stale both confirm that this action no longer owns this key.
        if(lifecycle.AddCleanup(action,()=>
        {
            var result=Release(lease);
            if(Owns(lease))throw new InvalidOperationException($"Reservation cleanup unconfirmed ({result})");
        }))return lease;
        Release(lease);return null;
    }

    internal ResourceReservation? Transfer(ResourceReservation from,ReservationOwner to,Func<bool>? valid=null)
    {
        if(to.SessionId!=SessionId || !Owns(from) || from.Request.Valid?.Invoke()==false || valid?.Invoke()==false)
        {
            Rejected++;RememberRefusal(to.TamagochiId,$"{from.Request.Key.Kind}: transfer refused");
            return null;
        }
        if(from.Owner==to)return from;
        var next=new ResourceReservation(Guid.NewGuid(),to,from.Request);
        current[from.Request.Key]=next;Transferred++;return next;
    }
    internal ResourceReservation? TransferForAction(ResourceReservation from,TamagochiActionLifecycle lifecycle,
        TamagochiAction action,string executor)
    {
        if(!lifecycle.Owns(action) || from.Owner.ActionId!=action.Id)return null;
        ResourceReservation? next=null;
        if(!lifecycle.AddCleanup(action,()=>
        {
            if(next==null)return;
            var release=Release(next);
            if(Owns(next))throw new InvalidOperationException($"Reservation cleanup unconfirmed ({release})");
        }))return null;
        next=Transfer(from,from.Owner with {Executor=executor});
        return next;
    }

    // A held lease (for example an item claim taken before the action existed) becomes the
    // action's lease: new reservation id, released by the action's cleanup.
    internal ResourceReservation? AdoptForAction(ResourceReservation from,TamagochiActionLifecycle lifecycle,TamagochiAction action,string executor)
    {
        if(!lifecycle.Owns(action) || !Owns(from) || from.Owner.TamagochiId!=action.TamagochiId)return null;
        ResourceReservation? next=null;
        if(!lifecycle.AddCleanup(action,()=>
        {
            if(next==null)return;
            var release=Release(next);
            if(Owns(next))throw new InvalidOperationException($"Reservation cleanup unconfirmed ({release})");
        }))return null;
        next=Transfer(from,ReservationOwner.For(action) with {Executor=executor});
        return next;
    }
    // After a handover (or its rollback) the action's leases carry the action's current shared
    // session id. All or nothing: either every lease moves or none does. The old cleanup
    // closures then see a stale lease and do nothing; the new ones release once.
    internal bool RebindForAction(TamagochiActionLifecycle lifecycle,TamagochiAction action)
    {
        if(!lifecycle.Owns(action))return false;
        var leases=current.Values.Where(row=>row.Owner.ActionId==action.Id && row.Owner.SharedSessionId!=action.SharedSessionId).ToArray();
        if(leases.Any(lease=>lease.Request.Valid?.Invoke()==false))
        {Rejected++;RememberRefusal(action.TamagochiId,"Handover refused: a held resource became unavailable");return false;}
        var moved=new List<(ResourceReservation From,ResourceReservation To)>();
        foreach(var lease in leases)
        {
            var next=Transfer(lease,lease.Owner with {SharedSessionId=action.SharedSessionId});
            if(next==null)
            {
                // Put back what already moved; the action keeps exactly the leases it had.
                foreach(var (from,_) in moved){current[from.Request.Key]=from;Transferred--;}
                return false;
            }
            moved.Add((lease,next));
        }
        foreach(var (from,to) in moved)
        {
            lifecycle.AddCleanup(action,()=>
            {
                var release=Release(to);
                if(Owns(to))throw new InvalidOperationException($"Reservation cleanup unconfirmed ({release})");
            });
            Moved?.Invoke(from,to);
        }
        return true;
    }
    // Holders of a lease reference (toys) follow a handover transfer.
    internal event Action<ResourceReservation,ResourceReservation>? Moved;
    internal ReservationRelease Release(ResourceReservation lease)
    {
        if(!current.TryGetValue(lease.Request.Key,out var actual))return ReservationRelease.Missing;
        if(!ReferenceEquals(lease,actual))return ReservationRelease.Stale;
        current.Remove(lease.Request.Key);Released++;return ReservationRelease.Released;
    }

    internal void InvalidateUnavailable(Action<ResourceReservation>? notify=null)
    {
        foreach(var lease in current.Values.Where(row=>row.Request.Valid?.Invoke()==false).ToArray())
        {
            if(Release(lease)!=ReservationRelease.Released)continue;
            Invalidated++;RememberRefusal(lease.Owner.TamagochiId,$"{lease.Request.Key.Kind}: resource disappeared");
            notify?.Invoke(lease);
        }
    }

    internal object Metrics()=>new{Acquired,Released,Transferred,Rejected,Invalidated,Remaining=current.Count};

    internal int ActiveFor(string tamagochiId)=>current.Values.Count(row=>row.Owner.TamagochiId==tamagochiId);
    internal object Diagnostic(string tamagochiId)=>new
    {
        Active=current.Values.Where(row=>row.Owner.TamagochiId==tamagochiId).Select(row=>new
        {
            row.ReservationId,row.Request.Key,row.Owner,
            Scope=row.Owner.SharedSessionId==null ? "Individual" : "Shared session",
            Cleanup="Held"
        }).ToArray(),
        LastRefusal=lastRefusal.GetValueOrDefault(tamagochiId)
    };
}
