using System;
using System.Collections.Generic;
using Godot;

namespace Mori;

[Flags]
internal enum ChaoVisualChannels { None=0, Body=1, Head=2, Legs=4, LeftArm=8, RightArm=16, Wings=32 }

internal sealed class ChaoVisualOwnership(Node3D model)
{
    internal sealed record Lease(ChaoVisualOwnership Scope,string Source,Guid Id,ChaoAction? Action,Func<bool>? Active);
    private readonly Dictionary<ChaoVisualChannels,Lease> owners=new();
    private static readonly ChaoVisualChannels[] channels=
        [ChaoVisualChannels.Body,ChaoVisualChannels.Head,ChaoVisualChannels.Legs,ChaoVisualChannels.LeftArm,ChaoVisualChannels.RightArm,ChaoVisualChannels.Wings];

    private bool Current(Lease lease)=>ReferenceEquals(lease.Scope,this) && GodotObject.IsInstanceValid(model) &&
        model.IsInsideTree() && !model.IsQueuedForDeletion() && (lease.Action==null || lease.Action.Lifecycle?.Owns(lease.Action)==true) &&
        (lease.Active?.Invoke() ?? true);

    // Still valid apart from the model's own presence (a model being replaced is already detached).
    internal bool Live(Lease lease)=>ReferenceEquals(lease.Scope,this) && GodotObject.IsInstanceValid(model) &&
        (lease.Action==null || lease.Action.Lifecycle?.Owns(lease.Action)==true) && (lease.Active?.Invoke() ?? true);
    internal bool Held(Lease lease,ChaoVisualChannels mask)
    {
        if(!Live(lease) || mask==ChaoVisualChannels.None)return false;
        foreach(var channel in channels)
            if((mask&channel)!=0 && !ReferenceEquals(owners.GetValueOrDefault(channel),lease))return false;
        return true;
    }
    internal Lease Create(string source,ChaoAction? action=null,Func<bool>? active=null)=>new(this,source,Guid.NewGuid(),action,active);
    internal bool CanAcquire(Lease lease,ChaoVisualChannels mask)
    {
        if(!Current(lease) || mask==ChaoVisualChannels.None)return false;
        foreach(var channel in channels)
            if((mask&channel)!=0 && owners.TryGetValue(channel,out var owner) && Current(owner) && !ReferenceEquals(owner,lease))return false;
        return true;
    }
    internal bool TryAcquire(Lease lease,ChaoVisualChannels mask)
    {
        if(!CanAcquire(lease,mask))return false;
        Assign(lease,mask);
        return true;
    }
    internal bool Owns(Lease lease,ChaoVisualChannels mask)
    {
        if(!Current(lease) || mask==ChaoVisualChannels.None)return false;
        foreach(var channel in channels)
            if((mask&channel)!=0 && !ReferenceEquals(owners.GetValueOrDefault(channel),lease))return false;
        return true;
    }
    // A physical pose authority takes its channels from whoever holds them (grips included).
    internal bool Seize(Lease lease,ChaoVisualChannels mask)
    {
        if(!Current(lease) || mask==ChaoVisualChannels.None)return false;
        Assign(lease,mask);
        return true;
    }
    internal bool TryTransfer(Lease old,Lease next,ChaoVisualChannels mask)
    {
        if(!Owns(old,mask) || !Current(next))return false;
        Assign(next,mask);
        return true;
    }
    private void Assign(Lease lease,ChaoVisualChannels mask)
    {
        foreach(var channel in channels)
            if((mask&channel)!=0)owners[channel]=lease;
    }
    internal void Release(Lease lease,ChaoVisualChannels mask)
    {
        foreach(var channel in channels)
            if((mask&channel)!=0 && ReferenceEquals(owners.GetValueOrDefault(channel),lease))owners.Remove(channel);
    }
    internal bool Occupied(ChaoVisualChannels channel)=>owners.TryGetValue(channel,out var owner) && Current(owner);
    internal Dictionary<string,object> Snapshot()
    {
        var result=new Dictionary<string,object>();
        foreach(var (channel,lease) in owners)
            if(Current(lease))result[channel.ToString()]=new{lease.Source,lease.Id,ActionId=lease.Action?.Id,
                SessionId=lease.Action?.SessionId,lease.Action?.ChaoId,lease.Action?.SharedSessionId};
        return result;
    }
}
