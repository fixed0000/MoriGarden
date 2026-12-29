using System;
using System.Collections.Generic;

namespace Mori;

internal enum TamagochiActionPhase { Planning, Preparing, Reserved, Approaching, Executing, Evaluating, Recovering, Completed, Failed, Cancelled }
internal enum TamagochiActionOutcome { Success, PeriodElapsed, StartFailed, ExecutionFailed, Declined, Cancelled, Interrupted }

internal sealed class TamagochiAction
{
    internal Guid Id { get; }=Guid.NewGuid();
    internal string TamagochiId { get; }
    internal TamagochiActionLifecycle? Lifecycle { get; init; }
    internal Guid SessionId { get; }
    internal Guid? SharedSessionId { get; private set; }
    internal string SharedRole { get; set; }="";
    internal string Area { get; }
    internal string Type { get; }
    internal string Target { get; set; }
    internal string Owner { get; }
    internal TamagochiDecision? Decision { get; }
    internal TamagochiActivity? Category { get; set; }
    internal string ExecutionPhase { get; set; }="";
    internal Action<TamagochiActionOutcome,string>? CancelExecutor { get; set; }
    internal double StartedAt { get; }
    internal bool Confirmed { get; set; }
    internal string StartReason { get; }
    internal TamagochiActionPhase Phase { get; set; }
    internal ActivityInterruptibility Interruptibility { get; set; }
    internal TamagochiActionOutcome? Outcome { get; set; }
    internal string EndReason { get; set; }="";
    internal string? PendingInterruption { get; set; }
    internal string Cleanup { get; set; }="Not started";
    internal string Navigation { get; set; }="";
    internal int NavigationReplans { get; set; }
    internal readonly List<Action> Resources=new();
    internal TamagochiAction(string tamagochiId,Guid sessionId,Guid? sharedSessionId,string area,string type,string target,
        string owner,TamagochiDecision? decision,ActivityInterruptibility interruptibility,double now,string reason)
    {
        TamagochiId=tamagochiId;SessionId=sessionId;SharedSessionId=sharedSessionId;Area=area;Type=type;Target=target;
        Owner=owner;Decision=decision;Interruptibility=interruptibility;StartedAt=now;StartReason=reason;
    }
    // A shared session adopts this action once; the ActionId and its cleanup stay the same.
    internal bool BindShared(Guid shared)
    {
        if(SharedSessionId!=null || Outcome!=null)return false;
        SharedSessionId=shared;return true;
    }
    // Undo of a handover that never became a registered session (rollback only).
    internal bool UnbindShared(Guid shared)
    {
        if(SharedSessionId!=shared || Outcome!=null)return false;
        SharedSessionId=null;SharedRole="";return true;
    }
    internal object Snapshot()=>new{Id,TamagochiId,SessionId,SharedSessionId,SharedRole,Area,Type,Target,Owner,Decision,Category,ExecutionPhase,
        Phase=Phase.ToString(),Interruptibility=Interruptibility.ToString(),StartedAt,Confirmed,StartReason,
        PendingInterruption,Outcome=Outcome?.ToString(),EndReason,Cleanup,Navigation,NavigationReplans};
}

// One slot per stable actor in the live session. Executors keep their physical state machines.
internal sealed class TamagochiActionLifecycle
{
    private readonly string tamagochiId;
    private readonly Guid sessionId;
    internal Guid SessionId=>sessionId;
    private bool cleaning;
    internal TamagochiAction? Current { get; private set; }
    internal TamagochiAction? Last { get; private set; }
    internal int ConfirmedStarts { get; private set; }
    internal Dictionary<TamagochiActionOutcome,int> Results { get; }=new();
    internal TamagochiActionLifecycle(string tamagochiId,Guid sessionId){this.tamagochiId=tamagochiId;this.sessionId=sessionId;}
    internal bool Owns(TamagochiAction? action)=>action!=null && ReferenceEquals(Current,action) && action.Outcome==null;
    internal TamagochiAction? TryPlan(string area,string type,string target,string owner,TamagochiDecision? decision,
        ActivityInterruptibility interruptibility,double now,string reason,Guid? sharedSession=null)
    {
        if(Current!=null)return null;
        return Current=new(tamagochiId,sessionId,sharedSession,area,type,target,owner,decision,interruptibility,now,reason){Lifecycle=this};
    }
    // Handover of an existing individual action into a shared session.
    internal bool AttachShared(TamagochiAction action,Guid shared)=>Owns(action) && action.BindShared(shared);
    internal bool DetachShared(TamagochiAction action,Guid shared)=>Owns(action) && action.UnbindShared(shared);
    internal bool Transition(TamagochiAction action,TamagochiActionPhase next)
    {
        if(!Owns(action) || next>=TamagochiActionPhase.Completed)return false;
        var from=action.Phase;
        bool cycle=(from is TamagochiActionPhase.Approaching or TamagochiActionPhase.Executing or TamagochiActionPhase.Evaluating) &&
            (next is TamagochiActionPhase.Approaching or TamagochiActionPhase.Executing or TamagochiActionPhase.Evaluating);
        if(next<from && !cycle)return false;
        action.Phase=next;
        return true;
    }
    // Same conditions as Confirm, without changing anything.
    internal bool CanConfirm(TamagochiAction action,TamagochiActionPhase firstExecutionPhase)
    {
        if(!Owns(action) || action.Confirmed || firstExecutionPhase is not (TamagochiActionPhase.Approaching or TamagochiActionPhase.Executing))return false;
        var from=action.Phase;
        bool cycle=from is TamagochiActionPhase.Approaching or TamagochiActionPhase.Executing or TamagochiActionPhase.Evaluating;
        return firstExecutionPhase>=from || cycle;
    }
    internal bool Confirm(TamagochiAction action,TamagochiActionPhase firstExecutionPhase)
    {
        if(action.Confirmed || firstExecutionPhase is not (TamagochiActionPhase.Approaching or TamagochiActionPhase.Executing) ||
           !Transition(action,firstExecutionPhase))return false;
        action.Confirmed=true;ConfirmedStarts++;return true;
    }
    internal bool AddCleanup(TamagochiAction action,Action cleanup)
    {
        if(!Owns(action))return false;
        action.Resources.Add(cleanup);return true;
    }
    internal bool Interrupt(TamagochiAction action,string reason,bool mandatory=false)
    {
        if(!Owns(action))return false;
        if(!mandatory && action.Interruptibility==ActivityInterruptibility.Atomic)return false;
        if(!mandatory && action.Interruptibility==ActivityInterruptibility.ShortSafe)
        {action.PendingInterruption??=reason;return false;}
        return End(action,TamagochiActionOutcome.Interrupted,reason);
    }
    internal bool SafePoint(TamagochiAction action)=>Owns(action) && action.PendingInterruption is {} reason &&
        End(action,TamagochiActionOutcome.Interrupted,reason);
    internal bool End(TamagochiAction action,TamagochiActionOutcome outcome,string reason)
    {
        if(!Owns(action))return false;
        if((outcome is TamagochiActionOutcome.Success or TamagochiActionOutcome.PeriodElapsed) &&
           (!action.Confirmed || action.Phase<TamagochiActionPhase.Executing))return false;
        action.Outcome=outcome;action.EndReason=reason;action.PendingInterruption=null;
        action.Phase=outcome switch
        {
            TamagochiActionOutcome.Success or TamagochiActionOutcome.PeriodElapsed=>TamagochiActionPhase.Completed,
            TamagochiActionOutcome.StartFailed or TamagochiActionOutcome.ExecutionFailed=>TamagochiActionPhase.Failed,
            _=>TamagochiActionPhase.Cancelled
        };
        Last=action;
        Results[outcome]=Results.GetValueOrDefault(outcome)+1;
        action.CancelExecutor=null;
        RetryCleanup(action);
        return true;
    }
    internal bool RetryCleanup(TamagochiAction action)
    {
        if(!ReferenceEquals(Current,action) || action.Outcome==null || cleaning)return false;
        cleaning=true;action.Cleanup="Running";
        try
        {
            // Remove only confirmed operations. Failed operations retain the slot until retried.
            for(int i=action.Resources.Count-1;i>=0;i--)
            {
                try{action.Resources[i]();action.Resources.RemoveAt(i);}
                catch(Exception){/* The executor may retry this operation without repeating the others. */}
            }
            action.Cleanup=action.Resources.Count==0 ? "Released" : $"Pending ({action.Resources.Count})";
            if(action.Resources.Count!=0)return false;
            Current=null;return true;
        }
        finally{cleaning=false;}
    }
    internal object Snapshot()=>new{Active=Current?.Snapshot(),Last=Last?.Snapshot()};
}
