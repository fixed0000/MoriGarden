using System;
using System.Collections.Generic;
using System.Linq;
using Mori;

// U.4.4: shared session contract over the individual action slots (no Godot objects).
internal static class ChaoSharedActionChecks
{
    private sealed class Chao
    {
        internal readonly string Id;
        internal readonly ChaoActivityCoordinator Coordinator;
        internal readonly ChaoIndividualAction Slot;
        internal ChaoActionLifecycle Lifecycle=>Slot.Lifecycle;
        internal Chao(string id,Guid session,Func<double> now)
        {
            Id=id;
            Coordinator=new ChaoActivityCoordinator(new Random(id.Length*31+7)){Lifecycle=new ChaoActionLifecycle(id,session)};
            Slot=new ChaoIndividualAction(Coordinator,()=>("garden",now()));
        }
        internal ChaoSharedSeat Seat(ChaoSharedRole role,string target,bool consented=true,ChaoAction? existing=null,ChaoActivity category=ChaoActivity.Socialize)=>
            new(Id,Slot,role,target,category,existing,consented);
        internal ChaoAction Wander()
        {
            var action=Lifecycle.TryPlan("garden","Wander","route","ChaoWander",null,ActivityInterruptibility.LongOptional,0,"Roaming")!;
            Lifecycle.Confirm(action,ChaoActionPhase.Executing);Coordinator.AdoptManaged(action,ChaoActivity.Wander);return action;
        }
    }

    internal static void Run(Action<bool,string> check)
    {
        double clock=0;
        var reservations=new ChaoReservations();
        var registry=new ChaoSharedSessions(reservations.SessionId,reservations);
        Chao New(string id)=>new(id,reservations.SessionId,()=>clock);
        var a=New("a");var b=New("b");var c=New("c");
        var cancels=new List<(string,ChaoActionOutcome,string)>();
        void Cancel(ChaoSharedAction.Member m,ChaoActionOutcome o,string r)=>cancels.Add((m.ChaoId,o,r));

        // Successful start: one shared id, separate tokens and roles, confirmed by the executor.
        var wander=b.Wander();
        var pair=ChaoSharedAction.TryStart(registry,"Greeting","Fixture",new[]{a.Seat(ChaoSharedRole.Initiator,"b"),b.Seat(ChaoSharedRole.Invited,"a")},Cancel)!;
        check(pair!=null && wander.Outcome==ChaoActionOutcome.Cancelled && b.Lifecycle.Last==wander,"start yields the partner's optional roaming only after both were available");
        var first=pair!.MemberFor("a")!;var second=pair.MemberFor("b")!;
        check(first.Action.SharedSessionId==pair.Id && second.Action.SharedSessionId==pair.Id && first.Action.Id!=second.Action.Id &&
            first.Action.SharedRole=="Initiator" && second.Action.SharedRole=="Invited" && pair.Phase==ChaoSharedPhase.Forming &&
            !first.Action.Confirmed,"each participant owns its own planned action in one forming session");
        check(pair.Confirm(ChaoActionPhase.Approaching,"Approach") && first.Action.Confirmed && second.Action.Confirmed &&
            a.Coordinator.SelectedActivity==ChaoActivity.Socialize && b.Coordinator.SelectedActivity==ChaoActivity.Socialize &&
            !pair.Confirm(ChaoActionPhase.Approaching,"Again"),"the executor confirms the start once; categories come from the actions");

        // Refusal: a protected partner refuses before anything changes.
        var protectedAction=c.Lifecycle.TryPlan("garden","Eat","fruit","Fixture",null,ActivityInterruptibility.Atomic,0,"Eating")!;
        int refused=registry.Refused;
        check(ChaoSharedAction.TryStart(registry,"Greeting","Fixture",new[]{a.Seat(ChaoSharedRole.Initiator,"c"),c.Seat(ChaoSharedRole.Invited,"a")},Cancel)==null &&
            registry.Refused==refused+1 && c.Lifecycle.Current==protectedAction && protectedAction.Outcome==null && a.Lifecycle.Current==first.Action,
            "availability check refuses without mutating either participant");
        check(ChaoSharedAction.TryStart(registry,"Walk","Fixture",new[]{a.Seat(ChaoSharedRole.Initiator,"x")},Cancel)==null,
            "a Chao already in a shared session cannot start another one");
        c.Lifecycle.End(protectedAction,ChaoActionOutcome.Cancelled,"Fixture");

        // Single step progress and success for both participants.
        pair.Progress(ChaoActionPhase.Executing,"Exchange");
        check(pair.Finish(ChaoActionOutcome.Success,"Greeting completed") && first.Outcome==ChaoActionOutcome.Success &&
            second.Outcome==ChaoActionOutcome.Success && a.Lifecycle.Current==null && b.Lifecycle.Current==null &&
            pair.Phase==ChaoSharedPhase.Ended && registry.Active.Count==0 && registry.Results[ChaoActionOutcome.Success]==1,
            "finish ends every participant once and removes the session from the index");
        int stale=registry.StaleCalls;
        check(!pair.Finish(ChaoActionOutcome.Cancelled,"Repeated") && !pair.Leave(second,ChaoActionOutcome.Cancelled,"Late leave") &&
            registry.StaleCalls==stale+2 && second.Outcome==ChaoActionOutcome.Success,"repeated finish and late leave are stale");
        check(!a.Slot.ObserveResult() && !b.Slot.ObserveResult() && a.Coordinator.SelectedActivity==null && b.Coordinator.CanJoinSocial &&
            a.Coordinator.History.Count()==1 && b.Coordinator.History.Count()==1,"each participant's category result is applied exactly once, at the end");

        // Availability lost after consent: the start re-checks and rolls nothing forward.
        var late=c.Lifecycle.TryPlan("garden","Rest","bed","Fixture",null,ActivityInterruptibility.Atomic,1,"Rest after the answer")!;
        check(ChaoSharedAction.TryStart(registry,"Walk","Fixture",new[]{a.Seat(ChaoSharedRole.Initiator,"c"),c.Seat(ChaoSharedRole.Invited,"a")},Cancel)==null &&
            a.Lifecycle.Current==null && c.Lifecycle.Current==late && registry.Active.Count==0,"availability lost after consent refuses the whole start");
        c.Lifecycle.End(late,ChaoActionOutcome.Cancelled,"Fixture");c.Slot.ObserveResult();

        // Partial start: the partner's previous activity does not release, only the new attempt rolls back.
        var yieldRegistry=new ChaoSharedSessions(reservations.SessionId,reservations){Yield=(id,slot,_)=>id!="c" && slot.Lifecycle.Current==null};
        c.Wander();
        check(ChaoSharedAction.TryStart(yieldRegistry,"Walk","Fixture",new[]{a.Seat(ChaoSharedRole.Initiator,"c"),c.Seat(ChaoSharedRole.Invited,"a")},Cancel)==null &&
            yieldRegistry.RolledBack==1 && yieldRegistry.Active.Count==0 && a.Lifecycle.Current==null && c.Lifecycle.Current is {Type:"Wander",Outcome:null},
            "a failed yield rolls back the attempt and leaves nobody busy in a missing session");
        c.Lifecycle.End(c.Lifecycle.Current!,ChaoActionOutcome.Cancelled,"Fixture");c.Slot.ObserveResult();

        // Solo session with a shared resource; a partner joins (invited), declines; another joins and leaves; the initiator continues.
        var ball=ChaoSharedAction.TryStart(registry,"BallPlay","Fixture",new[]{a.Seat(ChaoSharedRole.Initiator,"ball",category:ChaoActivity.Play)},Cancel)!;
        var owner=ball.MemberFor("a")!;
        var lease=reservations.AcquireForAction(new(reservations.Key("garden","Toy","ball")),a.Lifecycle,owner.Action)!;
        ball.Confirm(ChaoActionPhase.Approaching,"Consider");ball.Progress(ChaoActionPhase.Executing,"Solo");
        var ballAction=owner.Action;
        check(lease.Owner.SharedSessionId==ball.Id && lease.Owner.ActionId==ballAction.Id,"the shared resource is held by the initiator's action under the session id");
        var invited=ball.TryJoin(b.Seat(ChaoSharedRole.Invited,"a",consented:false))!;
        check(!invited.Action.Confirmed && invited.Action.Phase==ChaoActionPhase.Preparing && b.Lifecycle.Current==invited.Action &&
            invited.Action.SharedSessionId==ball.Id,"an invited partner holds an unconfirmed action while it considers");
        check(ball.Leave(invited,ChaoActionOutcome.Declined,"Declined") && invited.Outcome==ChaoActionOutcome.Declined &&
            b.Lifecycle.Current==null && a.Lifecycle.Current==ballAction && ball.Phase==ChaoSharedPhase.Active && reservations.Owns(lease),
            "a refusal ends only the invitation; the solo play and its lease continue");
        b.Slot.ObserveResult();
        var joined=ball.TryJoin(b.Seat(ChaoSharedRole.Invited,"a",consented:false))!;
        check(ball.Accept(joined,ChaoActionPhase.Approaching,"Answer") && joined.Action.Confirmed && joined.Consented &&
            ball.Id==joined.Action.SharedSessionId && a.Lifecycle.Current==ballAction && ballAction.Phase==ChaoActionPhase.Executing,
            "joining keeps the session and the initiator's action identity and progress");
        ball.Progress(ChaoActionPhase.Executing,"Fetch");
        var oldPartnerCancel=joined.Action.CancelExecutor!;
        oldPartnerCancel(ChaoActionOutcome.Cancelled,"Player picked the partner up");
        check(cancels.Last()==("b",ChaoActionOutcome.Cancelled,"Player picked the partner up") && joined.Outcome==ChaoActionOutcome.Cancelled &&
            b.Lifecycle.Current==null && a.Lifecycle.Current==ballAction && reservations.Owns(lease) && ball.Present.Count()==1,
            "a mandatory cancel through the partner's action owner ends only that participant");
        b.Slot.ObserveResult();
        int staleBefore=registry.StaleCalls;oldPartnerCancel(ChaoActionOutcome.Cancelled,"Late callback");
        check(registry.StaleCalls==staleBefore+1 && a.Lifecycle.Current==ballAction,"a stale partner callback cannot touch the continuing session");
        int released=reservations.Released;
        check(ball.Finish(ChaoActionOutcome.Success,"Ball play completed") && owner.Outcome==ChaoActionOutcome.Success &&
            reservations.Released==released+1 && !reservations.Owns(lease) && reservations.Entries.Count()==0 && registry.Active.Count==0,
            "the shared resource is released once at the session end");
        a.Slot.ObserveResult();

        // Handover: an existing individual performance becomes the initiator of an ensemble.
        var perform=a.Slot.Plan("ToyCar","Individual toy","flute",ChaoActivity.Play,ActivityInterruptibility.Atomic,"Playing",(o,r)=>cancels.Add(("toy",o,r)))!;
        a.Slot.Confirm(perform,ChaoActionPhase.Executing);
        var flute=reservations.AcquireForAction(new(reservations.Key("garden","Toy","flute")),a.Lifecycle,perform)!;
        var ensemble=ChaoSharedAction.TryStart(registry,"MusicEnsemble","Fixture",
            new[]{a.Seat(ChaoSharedRole.Initiator,"flute",existing:perform,category:ChaoActivity.Play),c.Seat(ChaoSharedRole.Joined,"a")},Cancel)!;
        var moved=reservations.Find(flute.Request.Key)!;
        check(ensemble!=null && a.Lifecycle.Current==perform && perform.SharedSessionId==ensemble.Id && perform.Phase==ChaoActionPhase.Executing &&
            !reservations.Owns(flute) && moved.Owner.ActionId==perform.Id && moved.Owner.SharedSessionId==ensemble.Id && registry.Handovers==1,
            "a handover keeps the ActionId and phase and re-issues its lease under the session");
        check(ensemble!.Confirm(ChaoActionPhase.Approaching,"Joining") && perform.Phase==ChaoActionPhase.Executing,
            "confirming the visitor never moves the performer back");
        int beforeRelease=reservations.Released;
        a.Slot.End(perform,ChaoActionOutcome.Success,"Finished prescribed play time");
        ensemble.Sync();
        var visitor=ensemble.MemberFor("c")!;
        check(ensemble.MemberFor("a")==null && reservations.Released==beforeRelease+1 && reservations.Find(flute.Request.Key)==null &&
            visitor.Role==ChaoSharedRole.Initiator && visitor.Action.SharedRole=="Initiator" && ensemble.RoleChanges==1 && ensemble.Phase==ChaoSharedPhase.Active,
            "the performer's own end releases its lease once; the remaining musician leads on");
        visitor.Action.CancelExecutor!(ChaoActionOutcome.Interrupted,"Player picked the musician up");
        check(visitor.Outcome==ChaoActionOutcome.Interrupted && ensemble.Phase==ChaoSharedPhase.Ended && registry.Active.Count==0 &&
            registry.Results.Values.Sum()==3,"the last leaving participant closes the session and registers one session result");
        a.Slot.ObserveResult();c.Slot.ObserveResult();

        // Rebind keeps the same action, session and roles (no re-consent).
        var rest=ChaoSharedAction.TryStart(registry,"SharedRest","Fixture",new[]{a.Seat(ChaoSharedRole.Initiator,"b"),b.Seat(ChaoSharedRole.Invited,"a")},Cancel)!;
        rest.Confirm(ChaoActionPhase.Approaching,"Approach");
        var state=new PetState{GardenActivity=a.Coordinator};var copy=new PetState();copy.KeepCurrentRuntimeFrom(state);
        check(ReferenceEquals(copy.GardenActivity?.Lifecycle?.Current,rest.MemberFor("a")!.Action) && rest.MemberFor("a")!.Consented &&
            registry.For("a")==rest,"editor rebind keeps the participant's action, session and consent");
        // Cancel order: a participant whose cleanup fails does not block the other.
        rest.MemberFor("a")!.Action.Resources.Add(()=>throw new InvalidOperationException("Fixture cleanup failure"));
        check(rest.FinishFor("a",ChaoActionOutcome.Cancelled,"Zone changed") && b.Lifecycle.Current==null &&
            a.Lifecycle.Current is {Outcome:ChaoActionOutcome.Cancelled} && rest.Phase==ChaoSharedPhase.Ending && registry.Active.Count==1 &&
            rest.Members.Single(m=>m.ChaoId=="b").Outcome==ChaoActionOutcome.Interrupted,
            "one participant's failed cleanup keeps only that slot pending; the partner is interrupted and released");
        a.Lifecycle.Current!.Resources.Clear();registry.Tick();
        check(a.Lifecycle.Current==null && registry.Active.Count==0 && rest.Phase==ChaoSharedPhase.Ended,"retried cleanup closes the session without forcing the index");
        check(registry.OwnershipConflicts==0 && registry.CleanupFailures==0,"no ownership conflicts or swallowed cleanup failures in the contract run");
    }
}
