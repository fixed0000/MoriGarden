using System;
using Godot;

namespace Mori;

// Adapts existing executor callbacks to the same slot the garden coordinator already owns.
internal sealed class ChaoIndividualAction
{
    private readonly ChaoActivityCoordinator coordinator;
    private readonly Func<(string Area,double Seconds)> context;
    internal ChaoActionLifecycle Lifecycle=>coordinator.Lifecycle!;
    internal ChaoIndividualAction(ChaoActivityCoordinator coordinator,Func<(string,double)> context)
    {this.coordinator=coordinator;this.context=context;}

    internal static ChaoIndividualAction? Get(CharacterBody3D actor)=>
        actor.IsInsideTree() && actor.GetTree().CurrentScene is GardenGame game ? game.IndividualActionFor(actor) : null;

    internal ChaoAction? Plan(string owner,string type,string target,ChaoActivity category,
        ActivityInterruptibility policy,string reason,Action<ChaoActionOutcome,string> cancel,
        ChaoDecision? decision=null,bool replaceWander=false)
    {
        if(replaceWander && Lifecycle.Current is {Type:"Wander",Outcome:null} wander)
            Lifecycle.End(wander,ChaoActionOutcome.Cancelled,"Individual executor took over");
        ObserveResult();
        var (area,now)=context();
        var action=Lifecycle.TryPlan(area,type,target,owner,decision,policy,now,reason);
        if(action!=null){action.Category=category;action.CancelExecutor=cancel;}
        return action;
    }

    internal void Confirm(ChaoAction action,ChaoActionPhase phase)
    {
        if(Lifecycle.Confirm(action,phase) && action.Category is {} category)coordinator.AdoptManaged(action,category);
    }

    internal void Progress(ChaoAction? action,ChaoActionPhase phase,string detail,ActivityInterruptibility? policy=null)
    {
        if(action==null || !Lifecycle.Transition(action,phase))return;
        action.ExecutionPhase=detail;
        if(policy is {} value)action.Interruptibility=value;
    }

    internal bool End(ChaoAction? action,ChaoActionOutcome outcome,string reason)=>
        action!=null && Lifecycle.End(action,outcome,reason);

    internal bool ObserveResult()=>Lifecycle.Current==null && Lifecycle.Last is {} ended && coordinator.ApplyActionResult(ended);
}
