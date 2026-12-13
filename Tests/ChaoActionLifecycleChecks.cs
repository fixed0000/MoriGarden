using System;
using System.Linq;
using Mori;

internal static class ChaoActionLifecycleChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var session=Guid.NewGuid();
        var slot=new ChaoActionLifecycle("main",session);
        ChaoAction? Plan(ActivityInterruptibility policy=ActivityInterruptibility.LongOptional)=>
            slot.TryPlan("garden","Wander","route","executor",null,policy,7,"Selected");
        var first=Plan()!;
        check(first.ChaoId=="main" && first.SessionId==session && first.Phase==ChaoActionPhase.Planning &&
            Plan()==null && !slot.End(first,ChaoActionOutcome.Success,"Early"),"Planning reserves only one actor slot and cannot succeed before execution");
        check(slot.Transition(first,ChaoActionPhase.Reserved) && slot.Confirm(first,ChaoActionPhase.Approaching) &&
            !slot.Confirm(first,ChaoActionPhase.Executing) && !slot.Transition(first,ChaoActionPhase.Planning) &&
            slot.Transition(first,ChaoActionPhase.Executing) && slot.Transition(first,ChaoActionPhase.Approaching) &&
            slot.Transition(first,ChaoActionPhase.Executing),"Optional phases may be skipped and an itinerary may repeat approach");
        var coordinator=new ChaoActivityCoordinator(new Random(2)){Lifecycle=slot};
        coordinator.AdoptManaged(first,ChaoActivity.Wander);
        var state=new PetState{GardenActivity=coordinator};
        var copy=new PetState();copy.KeepCurrentRuntimeFrom(state);
        check(ReferenceEquals(copy.GardenActivity?.Lifecycle?.Current,first),"State rebind retains the exact action and its decision owner");
        int release=0,retry=0,reentrant=0;
        slot.AddCleanup(first,()=>{release++;if(!slot.End(first,ChaoActionOutcome.Cancelled,"Reentrant") && Plan()==null)reentrant++;});
        slot.AddCleanup(first,()=>{if(++retry==1)throw new InvalidOperationException("Fixture release failure");});
        check(slot.End(first,ChaoActionOutcome.PeriodElapsed,"Window elapsed") && release==1 && retry==1 &&
            reentrant==1 && slot.Current==first && first.Cleanup.StartsWith("Pending") && Plan()==null,
            "Failed cleanup retains ownership and independent cleanup still runs once");
        coordinator.Complete();
        check(!coordinator.History.Any() && !coordinator.ApplyActionResult(first),"Legacy completion cannot publish a result during pending cleanup");
        check(slot.RetryCleanup(first) && retry==2 && release==1 && first.Cleanup=="Released" &&
            !slot.RetryCleanup(first) && slot.Current==null,"Confirmed releases are not retried");
        check(coordinator.ApplyActionResult(first) && !coordinator.ApplyActionResult(first) &&
            coordinator.History.Count()==1,"A completed roaming period is registered exactly once");
        var second=Plan(ActivityInterruptibility.ShortSafe)!;
        check(second.Id!=first.Id && !slot.End(first,ChaoActionOutcome.Cancelled,"Stale") &&
            !slot.Transition(first,ChaoActionPhase.Recovering) && !slot.AddCleanup(first,()=>release++),
            "Stale callbacks cannot affect a replacement action");
        check(slot.Confirm(second,ChaoActionPhase.Executing) && !slot.Interrupt(second,"Wait for safe point") &&
            second.PendingInterruption!=null && slot.SafePoint(second) && second.Outcome==ChaoActionOutcome.Interrupted,
            "Short-safe actions defer voluntary interruption to a safe point");
        var third=Plan(ActivityInterruptibility.Atomic)!;
        check(!slot.Interrupt(third,"Competition") && slot.Interrupt(third,"Pickup",mandatory:true) &&
            third.Phase==ChaoActionPhase.Cancelled,"Mandatory pickup can interrupt an atomic action");
        var fourth=Plan()!;
        var peer=new ChaoActionLifecycle("resident",session);
        check(peer.TryPlan("garden","Wander","route","executor",null,ActivityInterruptibility.LongOptional,7,"Selected")!=null &&
            slot.End(fourth,ChaoActionOutcome.StartFailed,"Reservation refused") && peer.Current!=null &&
            fourth.Phase==ChaoActionPhase.Failed,"Partial start failure does not affect a different Chao");
        coordinator.ApplyActionResult(fourth);
        var sleep=slot.TryPlan("garden","Sleep","Bed slot","ChaoRest",null,ActivityInterruptibility.Atomic,10,"Tired")!;
        sleep.Category=ChaoActivity.Sleep;
        coordinator.AdoptManaged(sleep,ChaoActivity.Sleep);
        slot.Confirm(sleep,ChaoActionPhase.Approaching);
        slot.Transition(sleep,ChaoActionPhase.Executing);
        coordinator.Complete();
        check(coordinator.SelectedActivity==ChaoActivity.Sleep && slot.Owns(sleep),
            "Reaching the bed cannot complete the managed sleep category");
        slot.Transition(sleep,ChaoActionPhase.Recovering);
        check(slot.End(sleep,ChaoActionOutcome.Success,"Woke naturally") && coordinator.ApplyActionResult(sleep) &&
            !coordinator.ApplyActionResult(sleep) && coordinator.History.Count(c=>c.Activity==ChaoActivity.Sleep)==1,
            "Only the waking result completes Sleep, exactly once");
    }
}
