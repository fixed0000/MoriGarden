using System;
using System.Collections.Generic;
using System.Linq;
using Mori;

// U.4.4: shared session contract over the individual action slots (no Godot objects).
internal static class TamagochiSharedActionChecks
{
    private sealed class Tamagochi
    {
        internal readonly string Id;
        internal readonly TamagochiActivityCoordinator Coordinator;
        internal readonly TamagochiIndividualAction Slot;
        internal TamagochiActionLifecycle Lifecycle=>Slot.Lifecycle;
        internal Tamagochi(string id,Guid session,Func<double> now)
        {
            Id=id;
            Coordinator=new TamagochiActivityCoordinator(new Random(id.Length*31+7)){Lifecycle=new TamagochiActionLifecycle(id,session)};
            Slot=new TamagochiIndividualAction(Coordinator,()=>("garden",now()));
        }
        internal TamagochiSharedSeat Seat(TamagochiSharedRole role,string target,bool consented=true,TamagochiAction? existing=null,TamagochiActivity category=TamagochiActivity.Socialize)=>
            new(Id,Slot,role,target,category,existing,consented);
        internal TamagochiAction Wander()
        {
            var action=Lifecycle.TryPlan("garden","Wander","route","TamagochiWander",null,ActivityInterruptibility.LongOptional,0,"Roaming")!;
            Lifecycle.Confirm(action,TamagochiActionPhase.Executing);Coordinator.AdoptManaged(action,TamagochiActivity.Wander);return action;
        }
    }

    internal static void Run(Action<bool,string> check)
    {
        double clock=0;
        var reservations=new TamagochiReservations();
        var registry=new TamagochiSharedSessions(reservations.SessionId,reservations);
        Tamagochi New(string id)=>new(id,reservations.SessionId,()=>clock);
        var a=New("a");var b=New("b");var c=New("c");
        var cancels=new List<(string,TamagochiActionOutcome,string)>();
        // Like the garden executors: stop physically, then release the participant from its session.
        void Cancel(TamagochiSharedAction.Member m,TamagochiActionOutcome o,string r)
        {cancels.Add((m.TamagochiId,o,r));registry.Active.FirstOrDefault(s=>s.Members.Contains(m))?.Leave(m,o,r);}

        // Successful start: one shared id, separate tokens and roles, confirmed by the executor.
        var wander=b.Wander();
        var pair=TamagochiSharedAction.TryStart(registry,"Greeting","Fixture",new[]{a.Seat(TamagochiSharedRole.Initiator,"b"),b.Seat(TamagochiSharedRole.Invited,"a")},Cancel)!;
        check(pair!=null && wander.Outcome==TamagochiActionOutcome.Cancelled && b.Lifecycle.Last==wander,"start yields the partner's optional roaming only after both were available");
        var first=pair!.MemberFor("a")!;var second=pair.MemberFor("b")!;
        check(first.Action.SharedSessionId==pair.Id && second.Action.SharedSessionId==pair.Id && first.Action.Id!=second.Action.Id &&
            first.Action.SharedRole=="Initiator" && second.Action.SharedRole=="Invited" && pair.Phase==TamagochiSharedPhase.Forming &&
            !first.Action.Confirmed,"each participant owns its own planned action in one forming session");
        check(pair.Confirm(TamagochiActionPhase.Approaching,"Approach") && first.Action.Confirmed && second.Action.Confirmed &&
            a.Coordinator.SelectedActivity==TamagochiActivity.Socialize && b.Coordinator.SelectedActivity==TamagochiActivity.Socialize &&
            !pair.Confirm(TamagochiActionPhase.Approaching,"Again"),"the executor confirms the start once; categories come from the actions");

        // Refusal: a protected partner refuses before anything changes.
        var protectedAction=c.Lifecycle.TryPlan("garden","Eat","fruit","Fixture",null,ActivityInterruptibility.Atomic,0,"Eating")!;
        int refused=registry.Refused;
        check(TamagochiSharedAction.TryStart(registry,"Greeting","Fixture",new[]{a.Seat(TamagochiSharedRole.Initiator,"c"),c.Seat(TamagochiSharedRole.Invited,"a")},Cancel)==null &&
            registry.Refused==refused+1 && c.Lifecycle.Current==protectedAction && protectedAction.Outcome==null && a.Lifecycle.Current==first.Action,
            "availability check refuses without mutating either participant");
        check(TamagochiSharedAction.TryStart(registry,"Walk","Fixture",new[]{a.Seat(TamagochiSharedRole.Initiator,"x")},Cancel)==null,
            "a Tamagochi already in a shared session cannot start another one");
        c.Lifecycle.End(protectedAction,TamagochiActionOutcome.Cancelled,"Fixture");

        // Single step progress and success for both participants.
        pair.Progress(TamagochiActionPhase.Executing,"Exchange");
        check(pair.Finish(TamagochiActionOutcome.Success,"Greeting completed") && first.Outcome==TamagochiActionOutcome.Success &&
            second.Outcome==TamagochiActionOutcome.Success && a.Lifecycle.Current==null && b.Lifecycle.Current==null &&
            pair.Phase==TamagochiSharedPhase.Ended && registry.Active.Count==0 && registry.Results[TamagochiActionOutcome.Success]==1,
            "finish ends every participant once and removes the session from the index");
        int stale=registry.StaleCalls;
        check(!pair.Finish(TamagochiActionOutcome.Cancelled,"Repeated") && !pair.Leave(second,TamagochiActionOutcome.Cancelled,"Late leave") &&
            registry.StaleCalls==stale+2 && second.Outcome==TamagochiActionOutcome.Success,"repeated finish and late leave are stale");
        check(!a.Slot.ObserveResult() && !b.Slot.ObserveResult() && a.Coordinator.SelectedActivity==null && b.Coordinator.CanJoinSocial &&
            a.Coordinator.History.Count()==1 && b.Coordinator.History.Count()==1,"each participant's category result is applied exactly once, at the end");

        // Availability lost after consent: the start re-checks and rolls nothing forward.
        var late=c.Lifecycle.TryPlan("garden","Rest","bed","Fixture",null,ActivityInterruptibility.Atomic,1,"Rest after the answer")!;
        check(TamagochiSharedAction.TryStart(registry,"Walk","Fixture",new[]{a.Seat(TamagochiSharedRole.Initiator,"c"),c.Seat(TamagochiSharedRole.Invited,"a")},Cancel)==null &&
            a.Lifecycle.Current==null && c.Lifecycle.Current==late && registry.Active.Count==0,"availability lost after consent refuses the whole start");
        c.Lifecycle.End(late,TamagochiActionOutcome.Cancelled,"Fixture");c.Slot.ObserveResult();

        // Partial start: the partner's previous activity does not release, only the new attempt rolls back.
        var yieldRegistry=new TamagochiSharedSessions(reservations.SessionId,reservations){Yield=(id,slot,_)=>id!="c" && slot.Lifecycle.Current==null};
        c.Wander();
        check(TamagochiSharedAction.TryStart(yieldRegistry,"Walk","Fixture",new[]{a.Seat(TamagochiSharedRole.Initiator,"c"),c.Seat(TamagochiSharedRole.Invited,"a")},Cancel)==null &&
            yieldRegistry.RolledBack==1 && yieldRegistry.Active.Count==0 && a.Lifecycle.Current==null && c.Lifecycle.Current is {Type:"Wander",Outcome:null},
            "a failed yield rolls back the attempt and leaves nobody busy in a missing session");
        c.Lifecycle.End(c.Lifecycle.Current!,TamagochiActionOutcome.Cancelled,"Fixture");c.Slot.ObserveResult();

        // Solo session with a shared resource; a partner joins (invited), declines; another joins and leaves; the initiator continues.
        var ball=TamagochiSharedAction.TryStart(registry,"BallPlay","Fixture",new[]{a.Seat(TamagochiSharedRole.Initiator,"ball",category:TamagochiActivity.Play)},Cancel)!;
        var owner=ball.MemberFor("a")!;
        var lease=reservations.AcquireForAction(new(reservations.Key("garden","Toy","ball")),a.Lifecycle,owner.Action)!;
        ball.Confirm(TamagochiActionPhase.Approaching,"Consider");ball.Progress(TamagochiActionPhase.Executing,"Solo");
        var ballAction=owner.Action;
        check(lease.Owner.SharedSessionId==ball.Id && lease.Owner.ActionId==ballAction.Id,"the shared resource is held by the initiator's action under the session id");
        var invited=ball.TryJoin(b.Seat(TamagochiSharedRole.Invited,"a",consented:false))!;
        check(!invited.Action.Confirmed && invited.Action.Phase==TamagochiActionPhase.Preparing && b.Lifecycle.Current==invited.Action &&
            invited.Action.SharedSessionId==ball.Id,"an invited partner holds an unconfirmed action while it considers");
        check(ball.Leave(invited,TamagochiActionOutcome.Declined,"Declined") && invited.Outcome==TamagochiActionOutcome.Declined &&
            b.Lifecycle.Current==null && a.Lifecycle.Current==ballAction && ball.Phase==TamagochiSharedPhase.Active && reservations.Owns(lease),
            "a refusal ends only the invitation; the solo play and its lease continue");
        b.Slot.ObserveResult();
        var joined=ball.TryJoin(b.Seat(TamagochiSharedRole.Invited,"a",consented:false))!;
        check(ball.Accept(joined,TamagochiActionPhase.Approaching,"Answer") && joined.Action.Confirmed && joined.Consented &&
            ball.Id==joined.Action.SharedSessionId && a.Lifecycle.Current==ballAction && ballAction.Phase==TamagochiActionPhase.Executing,
            "joining keeps the session and the initiator's action identity and progress");
        ball.Progress(TamagochiActionPhase.Executing,"Fetch");
        var oldPartnerCancel=joined.Action.CancelExecutor!;
        oldPartnerCancel(TamagochiActionOutcome.Cancelled,"Player picked the partner up");
        check(cancels.Last()==("b",TamagochiActionOutcome.Cancelled,"Player picked the partner up") && joined.Outcome==TamagochiActionOutcome.Cancelled &&
            b.Lifecycle.Current==null && a.Lifecycle.Current==ballAction && reservations.Owns(lease) && ball.Present.Count()==1,
            "a mandatory cancel through the partner's action owner ends only that participant");
        b.Slot.ObserveResult();
        int staleBefore=registry.StaleCalls;oldPartnerCancel(TamagochiActionOutcome.Cancelled,"Late callback");
        check(registry.StaleCalls==staleBefore+1 && a.Lifecycle.Current==ballAction,"a stale partner callback cannot touch the continuing session");
        int released=reservations.Released;
        check(ball.Finish(TamagochiActionOutcome.Success,"Ball play completed") && owner.Outcome==TamagochiActionOutcome.Success &&
            reservations.Released==released+1 && !reservations.Owns(lease) && reservations.Entries.Count()==0 && registry.Active.Count==0,
            "the shared resource is released once at the session end");
        a.Slot.ObserveResult();

        // Handover: an existing individual performance becomes the initiator of an ensemble.
        var perform=a.Slot.Plan("ToyCar","Individual toy","flute",TamagochiActivity.Play,ActivityInterruptibility.Atomic,"Playing",(o,r)=>cancels.Add(("toy",o,r)))!;
        a.Slot.Confirm(perform,TamagochiActionPhase.Executing);
        var flute=reservations.AcquireForAction(new(reservations.Key("garden","Toy","flute")),a.Lifecycle,perform)!;
        var ensemble=TamagochiSharedAction.TryStart(registry,"MusicEnsemble","Fixture",
            new[]{a.Seat(TamagochiSharedRole.Initiator,"flute",existing:perform,category:TamagochiActivity.Play),c.Seat(TamagochiSharedRole.Joined,"a")},Cancel)!;
        var moved=reservations.Find(flute.Request.Key)!;
        check(ensemble!=null && a.Lifecycle.Current==perform && perform.SharedSessionId==ensemble.Id && perform.Phase==TamagochiActionPhase.Executing &&
            !reservations.Owns(flute) && moved.Owner.ActionId==perform.Id && moved.Owner.SharedSessionId==ensemble.Id && registry.Handovers==1,
            "a handover keeps the ActionId and phase and re-issues its lease under the session");
        check(ensemble!.Confirm(TamagochiActionPhase.Approaching,"Joining") && perform.Phase==TamagochiActionPhase.Executing,
            "confirming the visitor never moves the performer back");
        int beforeRelease=reservations.Released;
        a.Slot.End(perform,TamagochiActionOutcome.Success,"Finished prescribed play time");
        ensemble.Sync();
        var visitor=ensemble.MemberFor("c")!;
        check(ensemble.MemberFor("a")==null && reservations.Released==beforeRelease+1 && reservations.Find(flute.Request.Key)==null &&
            visitor.Role==TamagochiSharedRole.Initiator && visitor.Action.SharedRole=="Initiator" && ensemble.RoleChanges==1 && ensemble.Phase==TamagochiSharedPhase.Active,
            "the performer's own end releases its lease once; the remaining musician leads on");
        visitor.Action.CancelExecutor!(TamagochiActionOutcome.Interrupted,"Player picked the musician up");
        check(visitor.Outcome==TamagochiActionOutcome.Interrupted && ensemble.Phase==TamagochiSharedPhase.Ended && registry.Active.Count==0 &&
            registry.Results.Values.Sum()==3,"the last leaving participant closes the session and registers one session result");
        a.Slot.ObserveResult();c.Slot.ObserveResult();

        // Rebind keeps the same action, session and roles (no re-consent).
        var rest=TamagochiSharedAction.TryStart(registry,"SharedRest","Fixture",new[]{a.Seat(TamagochiSharedRole.Initiator,"b"),b.Seat(TamagochiSharedRole.Invited,"a")},Cancel)!;
        rest.Confirm(TamagochiActionPhase.Approaching,"Approach");
        var state=new PetState{GardenActivity=a.Coordinator};var copy=new PetState();copy.KeepCurrentRuntimeFrom(state);
        check(ReferenceEquals(copy.GardenActivity?.Lifecycle?.Current,rest.MemberFor("a")!.Action) && rest.MemberFor("a")!.Consented &&
            registry.For("a")==rest,"editor rebind keeps the participant's action, session and consent");
        // Cancel order: a participant whose cleanup fails does not block the other.
        rest.MemberFor("a")!.Action.Resources.Add(()=>throw new InvalidOperationException("Fixture cleanup failure"));
        check(rest.FinishFor("a",TamagochiActionOutcome.Cancelled,"Zone changed") && b.Lifecycle.Current==null &&
            a.Lifecycle.Current is {Outcome:TamagochiActionOutcome.Cancelled} && rest.Phase==TamagochiSharedPhase.Ending && registry.Active.Count==1 &&
            rest.Members.Single(m=>m.TamagochiId=="b").Outcome==TamagochiActionOutcome.Interrupted,
            "one participant's failed cleanup keeps only that slot pending; the partner is interrupted and released");
        a.Lifecycle.Current!.Resources.Clear();registry.Tick();
        check(a.Lifecycle.Current==null && registry.Active.Count==0 && rest.Phase==TamagochiSharedPhase.Ended,"retried cleanup closes the session without forcing the index");
        check(registry.OwnershipConflicts==0 && registry.CleanupFailures==0,"no ownership conflicts or swallowed cleanup failures in the contract run");
        RunU45(check,reservations,New);
    }

    // U.4.5 audit: partial handover, stale confirmation, reentrant and failing cancel handlers.
    private static void RunU45(Action<bool,string> check,TamagochiReservations reservations,Func<string,Tamagochi> New)
    {
        var a=New("pa");var b=New("pb");var c=New("pc");
        var cancels=new List<(string,TamagochiActionOutcome,string)>();
        TamagochiSharedSessions? live=null;
        void Cancel(TamagochiSharedAction.Member m,TamagochiActionOutcome o,string r)
        {cancels.Add((m.TamagochiId,o,r));live?.Active.FirstOrDefault(s=>s.Members.Contains(m))?.Leave(m,o,r);}
        TamagochiAction Perform(Tamagochi tamagochi,string item,out ResourceReservation lease,Func<bool>? valid=null)
        {
            var action=tamagochi.Slot.Plan("ToyCar","Individual toy",item,TamagochiActivity.Play,ActivityInterruptibility.Atomic,"Playing",(o,r)=>
            {cancels.Add((tamagochi.Id+"-toy",o,r));tamagochi.Slot.End(tamagochi.Lifecycle.Current,o,r);})!;
            tamagochi.Slot.Confirm(action,TamagochiActionPhase.Executing);
            lease=reservations.AcquireForAction(new(reservations.Key("garden","Toy",item),Valid:valid),tamagochi.Lifecycle,action)!;
            return action;
        }

        // 1. Two handovers; the second fails after the first succeeded (the yield of a new seat ended it).
        var fluteAction=Perform(a,"u45-flute",out var flute);
        var drumAction=Perform(b,"u45-drums",out var drums);
        var fluteCancel=fluteAction.CancelExecutor;
        var registry=new TamagochiSharedSessions(reservations.SessionId,reservations)
        {Yield=(id,slot,_)=>
        {
            if(slot.Lifecycle.Current is {Outcome:null} previous)slot.Lifecycle.End(previous,TamagochiActionOutcome.Cancelled,"Shared activity took over");
            if(id=="pc")b.Slot.End(drumAction,TamagochiActionOutcome.Interrupted,"Fixture: ended during the start");
            return slot.Lifecycle.Current==null;
        }};
        live=registry;
        c.Wander();
        var failed=TamagochiSharedAction.TryStart(registry,"MusicEnsemble","Fixture",new[]{a.Seat(TamagochiSharedRole.Initiator,"flute",existing:fluteAction,category:TamagochiActivity.Play),
            c.Seat(TamagochiSharedRole.Joined,"pa"),b.Seat(TamagochiSharedRole.Joined,"pa",existing:drumAction,category:TamagochiActivity.Play)},Cancel);
        var fluteNow=reservations.Find(flute.Request.Key);
        check(failed==null && registry.RolledBack==1 && registry.LastRefusal=="Handover refused" && registry.Active.Count==0 && a.Lifecycle.Current==fluteAction && fluteAction.Outcome==null &&
            fluteAction.SharedSessionId==null && fluteAction.SharedRole=="" && ReferenceEquals(fluteAction.CancelExecutor,fluteCancel) &&
            fluteNow!=null && fluteNow.Owner.ActionId==fluteAction.Id && fluteNow.Owner.SharedSessionId==null,
            "a failed later handover undoes the earlier one: no shared id, the executor's own stop, the lease back under the action");
        check(c.Lifecycle.Current==null && c.Lifecycle.Last?.Outcome==TamagochiActionOutcome.StartFailed && b.Lifecycle.Current==null &&
            !reservations.Entries.Any(r=>r.Owner.SharedSessionId!=null),"the new seat's planned action failed to start and its slot is free; no lease names the missing session");
        c.Slot.ObserveResult();b.Slot.ObserveResult();
        var solo=TamagochiSharedAction.TryStart(registry,"MusicEnsemble","Fixture",new[]{a.Seat(TamagochiSharedRole.Initiator,"flute",existing:fluteAction,category:TamagochiActivity.Play)},Cancel);
        check(solo!=null && fluteAction.SharedSessionId==solo.Id && reservations.Find(flute.Request.Key)!.Owner.SharedSessionId==solo.Id,
            "after the rollback the same action can be handed over again");
        int released=reservations.Released;
        fluteAction.CancelExecutor!(TamagochiActionOutcome.Cancelled,"Fixture end");
        check(a.Lifecycle.Current==null && reservations.Find(flute.Request.Key)==null && reservations.Released==released+1 && registry.Active.Count==0 &&
            cancels.Count(x=>x.Item1=="pa-toy")==1,"the executor's stop runs once and the lease is released once");
        a.Slot.ObserveResult();

        // 2. A held lease that became unavailable: the handover is refused as a whole.
        bool valid=true;
        var guitar=Perform(a,"u45-guitar",out var guitarLease,()=>valid);
        valid=false;
        check(TamagochiSharedAction.TryStart(registry,"MusicEnsemble","Fixture",new[]{a.Seat(TamagochiSharedRole.Initiator,"guitar",existing:guitar,category:TamagochiActivity.Play)},Cancel)==null &&
            guitar.SharedSessionId==null && reservations.Owns(guitarLease) && a.Lifecycle.Current==guitar,
            "a lease that cannot follow refuses the handover without moving the action or any lease");
        valid=true;a.Slot.End(guitar,TamagochiActionOutcome.Cancelled,"Fixture");a.Slot.ObserveResult();

        // 3. Confirmation only for live, consented members of this session.
        var pair=TamagochiSharedAction.TryStart(registry,"Greeting","Fixture",new[]{a.Seat(TamagochiSharedRole.Initiator,"pb"),b.Seat(TamagochiSharedRole.Invited,"pa")},Cancel)!;
        var other=TamagochiSharedAction.TryStart(registry,"Walk","Fixture",new[]{c.Seat(TamagochiSharedRole.Initiator,"x")},Cancel)!;
        var foreign=other.MemberFor("pc")!;
        int stale=registry.StaleCalls;
        check(!pair.Accept(foreign,TamagochiActionPhase.Approaching,"Wrong session") && registry.StaleCalls==stale+1 && !foreign.Action.Confirmed,
            "a member of another session cannot accept here");
        var partner=pair.MemberFor("pb")!;
        b.Lifecycle.End(partner.Action,TamagochiActionOutcome.Cancelled,"Fixture: cancelled underneath");
        int confirmed=a.Lifecycle.ConfirmedStarts;
        check(!pair.Confirm(TamagochiActionPhase.Approaching,"Approach") && a.Lifecycle.ConfirmedStarts==confirmed && pair.Phase>=TamagochiSharedPhase.Ending &&
            a.Lifecycle.Current==null && a.Lifecycle.Last?.Outcome==TamagochiActionOutcome.StartFailed && registry.For("pa")==null,
            "a partner whose action was already cancelled fails the confirmation; nobody is registered as started");
        a.Slot.ObserveResult();b.Slot.ObserveResult();
        other.Finish(TamagochiActionOutcome.Cancelled,"Fixture");c.Slot.ObserveResult();

        // 4. Stale consent: the invited member left; accepting later changes nothing.
        var ball=TamagochiSharedAction.TryStart(registry,"BallPlay","Fixture",new[]{a.Seat(TamagochiSharedRole.Initiator,"ball",category:TamagochiActivity.Play)},Cancel)!;
        ball.Confirm(TamagochiActionPhase.Approaching,"Consider");
        var invited=ball.TryJoin(b.Seat(TamagochiSharedRole.Invited,"pa",consented:false))!;
        ball.Leave(invited,TamagochiActionOutcome.Declined,"Declined");b.Slot.ObserveResult();
        stale=registry.StaleCalls;
        check(!ball.Accept(invited,TamagochiActionPhase.Approaching,"Late answer") && registry.StaleCalls==stale+1 && !invited.Action.Confirmed &&
            b.Lifecycle.Current==null,"a late consent from a departed member is stale");
        var rejoin=ball.TryJoin(b.Seat(TamagochiSharedRole.Invited,"pa",consented:false))!;
        int bStarts=b.Lifecycle.ConfirmedStarts;
        b.Lifecycle.End(rejoin.Action,TamagochiActionOutcome.Cancelled,"Fixture: cancelled underneath");
        check(!ball.Accept(rejoin,TamagochiActionPhase.Approaching,"Answer") && !rejoin.Action.Confirmed && b.Lifecycle.ConfirmedStarts==bStarts,
            "consent for an action that is no longer live does not confirm it");
        ball.Sync();b.Slot.ObserveResult();
        check(ball.MemberFor("pb")==null && a.Lifecycle.Current is {Outcome:null},"the initiator continues after the stale answer");

        // 5. An executor that keeps a cancelled participant is an ownership conflict; the slot is still released.
        int conflicts=registry.OwnershipConflicts;
        var kept=TamagochiSharedAction.TryStart(registry,"Walk","Fixture",new[]{b.Seat(TamagochiSharedRole.Initiator,"pc"),c.Seat(TamagochiSharedRole.Invited,"pb")},(m,o,r)=>{})!;
        kept.Confirm(TamagochiActionPhase.Executing,"Walk");
        kept.MemberFor("pc")!.Action.CancelExecutor!(TamagochiActionOutcome.Cancelled,"Picked up by player");
        check(registry.OwnershipConflicts==conflicts+1 && c.Lifecycle.Current==null && kept.MemberFor("pb")!=null,
            "a mandatory cancel ignored by the executor is recorded as a conflict and still ends that participant");
        c.Slot.ObserveResult();kept.Finish(TamagochiActionOutcome.Cancelled,"Fixture");b.Slot.ObserveResult();

        // 6. Reentrant and failing cancel handlers.
        int calls=0;TamagochiAction? reentered=null;
        var walk=TamagochiSharedAction.TryStart(registry,"Walk","Fixture",new[]{b.Seat(TamagochiSharedRole.Initiator,"pc"),c.Seat(TamagochiSharedRole.Invited,"pb")},
            (m,o,r)=>{calls++;reentered=m.Action;m.Action.CancelExecutor?.Invoke(o,"Reentered");})!;
        walk.Confirm(TamagochiActionPhase.Executing,"Walk");
        walk.MemberFor("pb")!.Action.CancelExecutor!(TamagochiActionOutcome.Cancelled,"Picked up by player");
        check(calls==1 && walk.Members.Single(m=>m.TamagochiId=="pb").Outcome==TamagochiActionOutcome.Cancelled && b.Lifecycle.Current==null &&
            walk.MemberFor("pc")!=null,"a reentrant cancel reaches the executor once and ends only that participant");
        b.Slot.ObserveResult();
        walk.Finish(TamagochiActionOutcome.Cancelled,"Fixture");c.Slot.ObserveResult();
        int failures=registry.CleanupFailures;
        var rest=TamagochiSharedAction.TryStart(registry,"SharedRest","Fixture",new[]{b.Seat(TamagochiSharedRole.Initiator,"pc"),c.Seat(TamagochiSharedRole.Invited,"pb")},
            (m,o,r)=>throw new InvalidOperationException("Fixture handler failure"))!;
        rest.Confirm(TamagochiActionPhase.Approaching,"Rest");
        rest.MemberFor("pc")!.Action.CancelExecutor!(TamagochiActionOutcome.Cancelled,"Zone changed");
        check(registry.CleanupFailures==failures+1 && c.Lifecycle.Current==null && rest.MemberFor("pb")!=null && b.Lifecycle.Current is {Outcome:null},
            "a throwing executor handler is recorded; the cancelled participant is still released and the other is not blocked");
        c.Slot.ObserveResult();
        rest.Finish(TamagochiActionOutcome.Cancelled,"Fixture");b.Slot.ObserveResult();
        ball.Finish(TamagochiActionOutcome.Cancelled,"Fixture");a.Slot.ObserveResult();
        check(registry.Active.Count==0 && a.Lifecycle.Current==null && b.Lifecycle.Current==null && c.Lifecycle.Current==null &&
            !reservations.Entries.Any(),"after the audit scenarios no session, slot or lease is left");
    }
}
