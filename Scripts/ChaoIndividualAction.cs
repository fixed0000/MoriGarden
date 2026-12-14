using System;

namespace Mori;

// Adapts existing executor callbacks to the same slot the garden coordinator already owns.
internal sealed class ChaoIndividualAction
{
    private readonly ChaoActivityCoordinator coordinator;
    private readonly Func<(string Area,double Seconds)> context;
    internal ChaoActionLifecycle Lifecycle=>coordinator.Lifecycle!;
    internal ChaoIndividualAction(ChaoActivityCoordinator coordinator,Func<(string,double)> context)
    {this.coordinator=coordinator;this.context=context;}

    internal ChaoActivityCoordinator Coordinator=>coordinator;

    internal ChaoAction? Plan(string owner,string type,string target,ChaoActivity category,
        ActivityInterruptibility policy,string reason,Action<ChaoActionOutcome,string> cancel,
        ChaoDecision? decision=null,bool replaceWander=false,Guid? sharedSession=null)
    {
        if(replaceWander && Lifecycle.Current is {Type:"Wander",Outcome:null} wander)
            Lifecycle.End(wander,ChaoActionOutcome.Cancelled,"Individual executor took over");
        ObserveResult();
        var (area,now)=context();
        var action=Lifecycle.TryPlan(area,type,target,owner,decision,policy,now,reason,sharedSession);
        if(action!=null){action.Category=category;action.CancelExecutor=cancel;}
        return action;
    }

    internal bool Confirm(ChaoAction action,ChaoActionPhase phase)
    {
        if(!Lifecycle.Confirm(action,phase))return false;
        if(action.Category is {} category)coordinator.AdoptManaged(action,category);
        return true;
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
