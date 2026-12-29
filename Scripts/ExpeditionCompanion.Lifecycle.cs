using System;
using Godot;

namespace Mori;

// U.4.5: every expedition companion owns one action slot of the shared lifecycle.
// The trip is only a context (area, team session); each intent is the companion's
// own individual action, discovery sessions and water crossings are phases of it.
internal sealed partial class ExpeditionCompanion
{
    internal const string Executor="Expedition";
    internal TamagochiActivityCoordinator Coordinator { get; private set; }=null!;
    internal TamagochiIndividualAction Individual { get; private set; }=null!;
    internal TamagochiActionLifecycle Lifecycle=>Individual.Lifecycle;
    // The action this companion currently executes (null while held or before the first intent).
    internal TamagochiAction? Action { get; private set; }
    internal string ActionArea { get; set; }="expedition";
    internal int ActionsStarted { get; private set; }
    internal int PlanRefusals { get; private set; }
    internal int GoalUpdates { get; private set; }
    internal int CancelRequests { get; private set; }
    internal int StaleCancels { get; private set; }
    internal int CancelConflicts { get; private set; }
    private string actionPhase="";

    private void InitLifecycle(int seed,Guid session)
    {
        // Own generator: the coordinator only keeps lifecycle bookkeeping here and never draws
        // from the companion's decision generators.
        Coordinator=new(new Random(seed^0x2C4F61)){Lifecycle=new(Pet.Id,session)};
        Individual=new(Coordinator,()=>(ActionArea,clock));
    }

    internal static TamagochiActivity CategoryFor(ExpeditionIntent intent)=>intent switch
    {
        ExpeditionIntent.Rest or ExpeditionIntent.Sleep=>TamagochiActivity.Sleep,
        ExpeditionIntent.Social=>TamagochiActivity.Socialize,
        ExpeditionIntent.Follow or ExpeditionIntent.Explore=>TamagochiActivity.Wander,
        _=>TamagochiActivity.Leisure
    };
    private static string TargetOf(Vector3 goal)=>$"{goal.X:0.0},{goal.Z:0.0}";

    // Following is executed from the first step; Observe happens in place. Other intents
    // approach their goal first and execute once there.
    private void BeginAction(ExpeditionIntent intent,Vector3 goal,string owner,Action<TamagochiActionOutcome,string>? cancel,string reason)
    {
        var action=Individual.Plan(owner,intent.ToString(),TargetOf(goal),CategoryFor(intent),
            intent==ExpeditionIntent.Investigate ? ActivityInterruptibility.ShortSafe : ActivityInterruptibility.LongOptional,
            reason,cancel ?? StopAction,Pet.State.ExpeditionDecision?.Decision);
        if(action==null){PlanRefusals++;Action=null;return;}
        var first=intent is ExpeditionIntent.Observe or ExpeditionIntent.Follow ? TamagochiActionPhase.Executing : TamagochiActionPhase.Approaching;
        if(!Individual.Confirm(action,first))
        {
            PlanRefusals++;Individual.End(action,TamagochiActionOutcome.StartFailed,"Confirmation refused");Individual.ObserveResult();
            Action=null;return;
        }
        actionPhase=first==TamagochiActionPhase.Executing ? intent.ToString() : "Approach";
        action.ExecutionPhase=actionPhase;
        Action=action;ActionsStarted++;
    }

    // The companion's own executor ends its action. Success and PeriodElapsed need an executed
    // action; an action whose time ran out before it reached execution ends as interrupted.
    internal bool EndAction(TamagochiActionOutcome outcome,string reason)
    {
        if(Action is not {} action)return false;
        Action=null;
        if(!Lifecycle.Owns(action))return false;
        bool ended=Individual.End(action,outcome,reason) || Individual.End(action,TamagochiActionOutcome.Interrupted,reason);
        Individual.ObserveResult();
        return ended;
    }
    // Ends only the given action (a stale owner, for example a cancelled discovery session, does nothing).
    internal bool EndAction(TamagochiAction? action,TamagochiActionOutcome outcome,string reason)=>
        action!=null && ReferenceEquals(Action,action) && EndAction(outcome,reason);

    // Default cancel executor of an individual expedition action: stop thinking and the
    // route, then end the action with the caller's outcome. Water crossings keep running
    // unless the caller cancels them itself (the emergency retreat must stay available).
    private void StopAction(TamagochiActionOutcome outcome,string reason)
    {
        TamagochiDecisionEngine.CancelThought(Pet.State,this,reason);
        TamagochiThought.Clear(Art,Pet.State,this);
        ResetGroundRoute(reason);
        EndAction(outcome,reason);
    }

    // Unified cancel entry for every outside source (pickup, commands, relocation, team
    // replacement, session end, participant removal). The action's owner stops it physically.
    internal bool Cancel(TamagochiActionOutcome outcome,string reason)
    {
        CancelRequests++;
        if(Action is not {} action || !Lifecycle.Owns(action)){StaleCancels++;Action=null;return false;}
        try{action.CancelExecutor?.Invoke(outcome,reason);}
        catch(Exception){CancelConflicts++;}
        if(Lifecycle.Owns(action))
        {
            // The executor kept its action: recorded as a conflict, and the slot is still released.
            CancelConflicts++;
            if(ReferenceEquals(Action,action))EndAction(outcome,reason);
            else if(Individual.End(action,outcome,reason) || Individual.End(action,TamagochiActionOutcome.Interrupted,reason))Individual.ObserveResult();
        }
        else if(ReferenceEquals(Action,action))Action=null;
        return true;
    }

    private void ReportPhase(TamagochiActionPhase phase,string detail)
    {
        if(Action is not {} action)return;
        actionPhase=detail;
        Individual.Progress(action,phase,detail);
        action.ExecutionPhase=detail;
    }
    internal void ReportPhase(TamagochiAction? action,TamagochiActionPhase phase,string detail)
    {
        if(action!=null && ReferenceEquals(Action,action))ReportPhase(phase,detail);
    }
    // Water crossing is an auxiliary phase of the current action; it never replaces it.
    private void SyncActionPhase()
    {
        if(Action is not {} action)return;
        action.ExecutionPhase=waterTrip is {} trip ? "Water: "+trip.Stage : actionPhase;
        action.Navigation=route.Status.ToString();
    }
    private void ArrivedAtGoal()
    {
        if(Action is {Phase:TamagochiActionPhase.Approaching} && Intent is not ExpeditionIntent.Investigate)
            ReportPhase(TamagochiActionPhase.Executing,Intent switch
            {
                ExpeditionIntent.Rest or ExpeditionIntent.Sleep=>"Resting",
                ExpeditionIntent.Social=>"Together",
                _=>"At goal"
            });
    }

    internal void ReportWalkTogether()=>ReportPhase(TamagochiActionPhase.Executing,"Walking together");
    internal object LifecycleView=>new
    {
        lifecycle=Lifecycle.Snapshot(),
        intent=Intent.ToString(),remaining=Remaining,held=Held,
        water=waterTrip is {} trip ? new{stage=trip.Stage.ToString(),choice=trip.Choice.ToString(),recoveryOnly=trip.RecoveryOnly} : null,
        counters=new{ActionsStarted,PlanRefusals,GoalUpdates,CancelRequests,StaleCancels,CancelConflicts,
            results=Lifecycle.Results}
    };
}
