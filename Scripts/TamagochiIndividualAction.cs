using System;

namespace Mori;

// Adapts existing executor callbacks to the same slot the garden coordinator already owns.
internal sealed class TamagochiIndividualAction
{
    private readonly TamagochiActivityCoordinator coordinator;
    private readonly Func<(string Area,double Seconds)> context;
    internal TamagochiActionLifecycle Lifecycle=>coordinator.Lifecycle!;
    internal TamagochiIndividualAction(TamagochiActivityCoordinator coordinator,Func<(string,double)> context)
    {this.coordinator=coordinator;this.context=context;}

    internal TamagochiActivityCoordinator Coordinator=>coordinator;

    internal TamagochiAction? Plan(string owner,string type,string target,TamagochiActivity category,
        ActivityInterruptibility policy,string reason,Action<TamagochiActionOutcome,string> cancel,
        TamagochiDecision? decision=null,bool replaceWander=false,Guid? sharedSession=null)
    {
        if(replaceWander && Lifecycle.Current is {Type:"Wander",Outcome:null} wander)
            Lifecycle.End(wander,TamagochiActionOutcome.Cancelled,"Individual executor took over");
        ObserveResult();
        var (area,now)=context();
        var action=Lifecycle.TryPlan(area,type,target,owner,decision,policy,now,reason,sharedSession);
        if(action!=null){action.Category=category;action.CancelExecutor=cancel;}
        return action;
    }

    internal bool Confirm(TamagochiAction action,TamagochiActionPhase phase)
    {
        if(!Lifecycle.Confirm(action,phase))return false;
        if(action.Category is {} category)coordinator.AdoptManaged(action,category);
        return true;
    }

    internal void Progress(TamagochiAction? action,TamagochiActionPhase phase,string detail,ActivityInterruptibility? policy=null)
    {
        if(action==null || !Lifecycle.Transition(action,phase))return;
        action.ExecutionPhase=detail;
        if(policy is {} value)action.Interruptibility=value;
    }

    internal bool End(TamagochiAction? action,TamagochiActionOutcome outcome,string reason)=>
        action!=null && Lifecycle.End(action,outcome,reason);

    internal bool ObserveResult()=>Lifecycle.Current==null && Lifecycle.Last is {} ended && coordinator.ApplyActionResult(ended);
}
