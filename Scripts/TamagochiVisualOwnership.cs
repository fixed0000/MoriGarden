using System;
using System.Collections.Generic;
using Godot;

namespace Mori;

[Flags]
internal enum TamagochiVisualChannels { None=0, Body=1, Head=2, Legs=4, LeftArm=8, RightArm=16, Wings=32 }

internal sealed class TamagochiVisualOwnership(Node3D model)
{
    internal sealed record Lease(TamagochiVisualOwnership Scope,string Source,Guid Id,TamagochiAction? Action,Func<bool>? Active);
    private readonly Dictionary<TamagochiVisualChannels,Lease> owners=new();
    private static readonly TamagochiVisualChannels[] channels=
        [TamagochiVisualChannels.Body,TamagochiVisualChannels.Head,TamagochiVisualChannels.Legs,TamagochiVisualChannels.LeftArm,TamagochiVisualChannels.RightArm,TamagochiVisualChannels.Wings];

    private bool Current(Lease lease)=>ReferenceEquals(lease.Scope,this) && GodotObject.IsInstanceValid(model) &&
        model.IsInsideTree() && !model.IsQueuedForDeletion() && (lease.Action==null || lease.Action.Lifecycle?.Owns(lease.Action)==true) &&
        (lease.Active?.Invoke() ?? true);

    // Still valid apart from the model's own presence (a model being replaced is already detached).
    internal bool Live(Lease lease)=>ReferenceEquals(lease.Scope,this) && GodotObject.IsInstanceValid(model) &&
        (lease.Action==null || lease.Action.Lifecycle?.Owns(lease.Action)==true) && (lease.Active?.Invoke() ?? true);
    internal bool Held(Lease lease,TamagochiVisualChannels mask)
    {
        if(!Live(lease) || mask==TamagochiVisualChannels.None)return false;
        foreach(var channel in channels)
            if((mask&channel)!=0 && !ReferenceEquals(owners.GetValueOrDefault(channel),lease))return false;
        return true;
    }
    internal Lease Create(string source,TamagochiAction? action=null,Func<bool>? active=null)=>new(this,source,Guid.NewGuid(),action,active);
    internal bool CanAcquire(Lease lease,TamagochiVisualChannels mask)
    {
        if(!Current(lease) || mask==TamagochiVisualChannels.None)return false;
        foreach(var channel in channels)
            if((mask&channel)!=0 && owners.TryGetValue(channel,out var owner) && Current(owner) && !ReferenceEquals(owner,lease))return false;
        return true;
    }
    internal bool TryAcquire(Lease lease,TamagochiVisualChannels mask)
    {
        if(!CanAcquire(lease,mask))return false;
        Assign(lease,mask);
        return true;
    }
    internal bool Owns(Lease lease,TamagochiVisualChannels mask)
    {
        if(!Current(lease) || mask==TamagochiVisualChannels.None)return false;
        foreach(var channel in channels)
            if((mask&channel)!=0 && !ReferenceEquals(owners.GetValueOrDefault(channel),lease))return false;
        return true;
    }
    // A physical pose authority takes its channels from whoever holds them (grips included).
    internal bool Seize(Lease lease,TamagochiVisualChannels mask)
    {
        if(!Current(lease) || mask==TamagochiVisualChannels.None)return false;
        Assign(lease,mask);
        return true;
    }
    internal bool TryTransfer(Lease old,Lease next,TamagochiVisualChannels mask)
    {
        if(!Owns(old,mask) || !Current(next))return false;
        Assign(next,mask);
        return true;
    }
    private void Assign(Lease lease,TamagochiVisualChannels mask)
    {
        foreach(var channel in channels)
            if((mask&channel)!=0)owners[channel]=lease;
    }
    internal void Release(Lease lease,TamagochiVisualChannels mask)
    {
        foreach(var channel in channels)
            if((mask&channel)!=0 && ReferenceEquals(owners.GetValueOrDefault(channel),lease))owners.Remove(channel);
    }
    internal bool Occupied(TamagochiVisualChannels channel)=>owners.TryGetValue(channel,out var owner) && Current(owner);
    internal Dictionary<string,object> Snapshot()
    {
        var result=new Dictionary<string,object>();
        foreach(var (channel,lease) in owners)
            if(Current(lease))result[channel.ToString()]=new{lease.Source,lease.Id,ActionId=lease.Action?.Id,
                SessionId=lease.Action?.SessionId,lease.Action?.TamagochiId,lease.Action?.SharedSessionId};
        return result;
    }
}
