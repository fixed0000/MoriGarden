using System;
using System.Linq;
using Mori;

internal static class TamagochiReservationChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var registry=new TamagochiReservations();
        var a=registry.Begin("Mori","Approach");
        var b=registry.Begin("Resident","Play");
        var again=registry.Begin("Mori","Approach");
        var key=registry.Key("garden","Toy","11");
        var input=new ResourceRequest(key);
        check(registry.IsAvailable(input) && !registry.Entries.Any(),"Preflight leaves reservation state untouched");
        var first=registry.Acquire(input,a)!;
        check(registry.Owns(first) && registry.Acquire(input,b)==null && registry.Acquire(input,again)==null &&
            ReferenceEquals(registry.Acquire(input,a),first) && registry.Entries.Count()==1,
            "A physical item is exclusive, a duplicate acquisition is idempotent, and a new launch has a different token");
        check(registry.Transfer(first,b,()=>false)==null && registry.Owns(first),"A rejected handoff preserves the current owner");
        var shared=registry.Begin("Mori","Ball game",Guid.NewGuid());
        var moved=registry.Transfer(first,shared)!;
        check(registry.Owns(moved) && moved.ReservationId!=first.ReservationId && registry.Acquire(input,b)==null &&
            registry.Release(first)==ReservationRelease.Stale,"Handoff replaces the token while the resource stays occupied");
        var seat=new ResourceRequest(registry.Key("garden","Bed","2"));
        var existing=registry.Acquire(seat,b)!;
        var free=new ResourceRequest(registry.Key("garden","Bed","3"));
        check(registry.AcquireGroup(new[]{seat,free,input},b)==null && registry.Owns(existing) && registry.Find(free.Key)==null,
            "Group rollback preserves previously held slots and releases only this attempt");
        var slots=registry.AcquireGroup(new[]{seat,free},b)!;
        check(slots.Count==2 && slots.All(registry.Owns) && registry.Owns(moved),"Multiple independent slots and a shared resource coexist");
        check(registry.Release(existing)==ReservationRelease.Released && registry.Owns(moved),
            "Releasing an individual resource leaves the shared one in place");
        check(registry.Release(moved)==ReservationRelease.Released && registry.Release(moved)==ReservationRelease.Missing,
            "Repeated release distinguishes an absent lease");
        var successor=registry.Acquire(input,again)!;
        check(registry.Release(moved)==ReservationRelease.Stale && registry.Owns(successor),"A late callback cannot release reacquired property");

        ResourceRequest Space(string area,string name,float x)=>new(registry.Key(area,"Ground",name),x,
            Conflicts:row=>row.Request.Key.Kind=="Ground" && row.Request.Data is float other && Math.Abs(other-x)<.72f);
        check(registry.Acquire(Space("garden","one",0),a)!=null && registry.Acquire(Space("garden","two",.5f),b)==null &&
            registry.Acquire(Space("cove","one",.5f),b)!=null,"Different keys still conflict spatially within their area");
        var otherSession=new TamagochiReservations();
        check(otherSession.Acquire(input,otherSession.Begin("Mori","Approach"))==null &&
            otherSession.Acquire(new(otherSession.Key("garden","Toy","11")),otherSession.Begin("Mori","Approach"))!=null,
            "Session IDs isolate identical world keys");
        bool alive=true;
        var removable=registry.Acquire(new(registry.Key("garden","Fruit","17"),Valid:()=>alive),a)!;
        alive=false;
        check(registry.Owns(removable),"Read-only ownership does not run invalidation");
        int notifications=0;registry.InvalidateUnavailable(lease=>{if(lease==removable)notifications++;});
        check(!registry.Owns(removable) && notifications==1,"Controlled invalidation informs the owner exactly once");

        var lifecycle=new TamagochiActionLifecycle("Mori",registry.SessionId);
        var action=lifecycle.TryPlan("garden","Leisure route","test","Route",null,ActivityInterruptibility.LongOptional,0,"fixture")!;
        lifecycle.Confirm(action,TamagochiActionPhase.Executing);
        var controlled=registry.AcquireForAction(new(registry.Key("garden","Rest","fixture")),lifecycle,action)!;
        var coordinator=new TamagochiActivityCoordinator(new Random(1)){Lifecycle=lifecycle};
        var state=new PetState{GardenActivity=coordinator};
        var changed=new PetState();changed.KeepCurrentRuntimeFrom(state);
        check(ReferenceEquals(changed.GardenActivity?.Lifecycle?.Current,action) && registry.Owns(controlled) &&
            controlled.Owner.ActionId==action.Id,"Editor rebind preserves the action and its existing lease");
        int cleanup=0;
        lifecycle.AddCleanup(action,()=>{if(++cleanup==1)throw new InvalidOperationException("Fixture failure");});
        check(lifecycle.End(action,TamagochiActionOutcome.Cancelled,"test") && !registry.Owns(controlled) &&
            lifecycle.Current==action && lifecycle.RetryCleanup(action) && cleanup==2,
            "Reservation cleanup runs even if another operation fails and is not repeated after confirmation");
        var play=lifecycle.TryPlan("garden","Individual toy","rattle","Approach",null,ActivityInterruptibility.Atomic,1,"fixture")!;
        lifecycle.Confirm(play,TamagochiActionPhase.Approaching);
        var approach=registry.AcquireForAction(new(registry.Key("garden","Toy","rattle")),lifecycle,play)!;
        var execution=registry.TransferForAction(approach,lifecycle,play,"ToyCar")!;
        check(execution.Owner.ActionId==play.Id && registry.Release(approach)==ReservationRelease.Stale && registry.Owns(execution),
            "Approach hands its property to playback without replacing the action");
        var performance=registry.Begin("Mori","Ensemble",Guid.NewGuid());
        var ensemble=registry.Transfer(execution,performance)!;
        check(lifecycle.End(play,TamagochiActionOutcome.Cancelled,"Handed to ensemble") && registry.Owns(ensemble) &&
            registry.Release(ensemble)==ReservationRelease.Released,"Old action cleanup cannot release ensemble playback");
        var next=lifecycle.TryPlan("garden","Individual toy","rattle","Approach",null,ActivityInterruptibility.Atomic,2,"fixture")!;
        lifecycle.Confirm(next,TamagochiActionPhase.Executing);
        var newApproach=registry.AcquireForAction(approach.Request,lifecycle,next)!;
        var currentPlay=registry.TransferForAction(newApproach,lifecycle,next,"ToyCar")!;
        check(lifecycle.End(next,TamagochiActionOutcome.Success,"Completed play") && !registry.Owns(currentPlay) &&
            !lifecycle.End(play,TamagochiActionOutcome.Success,"Late callback"),"Completion releases the current transfer exactly once");
    }
}
