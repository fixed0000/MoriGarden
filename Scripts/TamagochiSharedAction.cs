using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

internal enum TamagochiSharedRole { Initiator, Invited, Joined }
internal enum TamagochiSharedPhase { Forming, Active, Ending, Ended }

// One seat in a start or join request. Existing hands over an action that the
// participant already owns (it keeps its ActionId and becomes shared).
internal sealed record TamagochiSharedSeat(string TamagochiId,TamagochiIndividualAction Slot,TamagochiSharedRole Role,string Target,
    TamagochiActivity Category,TamagochiAction? Existing=null,bool Consented=true);

// Index of live shared sessions for one garden visit plus bounded counters.
// Membership and roles live in each session; individual actions stay in their
// lifecycle slots and resources stay in TamagochiReservations.
internal sealed class TamagochiSharedSessions
{
    private readonly List<TamagochiSharedAction> active=new();
    private readonly Queue<object> recent=new();
    internal TamagochiSharedSessions(Guid actionSession,TamagochiReservations? reservations=null)
    {ActionSession=actionSession;Reservations=reservations;}
    internal Guid ActionSession { get; }
    internal TamagochiReservations? Reservations { get; }
    // Frees the participant's previous activity once every participant was found
    // available. Returns whether the slot became free. Null: lifecycle-only yield.
    internal Func<string,TamagochiIndividualAction,string,bool>? Yield { get; set; }
    internal IReadOnlyList<TamagochiSharedAction> Active=>active;
    internal int Started { get; private set; }
    internal int Refused { get; private set; }
    internal int RolledBack { get; private set; }
    internal int Handovers { get; private set; }
    internal int Joins { get; private set; }
    internal int JoinsRefused { get; private set; }
    internal int Leaves { get; private set; }
    internal int StaleCalls { get; private set; }
    internal int CleanupFailures { get; private set; }
    internal int OwnershipConflicts { get; private set; }
    internal Dictionary<TamagochiActionOutcome,int> Results { get; }=new();
    internal string LastRefusal { get; private set; }="";
    // Set while the garden cancels whole sessions (zone change, recall): every participant gets the same outcome and reason.
    internal bool Broadcasting { get; private set; }
    internal void Broadcast(Action cancel){bool was=Broadcasting;Broadcasting=true;try{cancel();}finally{Broadcasting=was;}}
    internal TamagochiSharedAction? For(string tamagochiId)=>active.FirstOrDefault(s=>s.MemberFor(tamagochiId)!=null);
    internal void Refuse(string reason){Refused++;LastRefusal=reason;}
    internal void CountRollback()=>RolledBack++;
    internal void CountHandover()=>Handovers++;
    internal void CountJoin(bool ok,string reason=""){if(ok)Joins++;else{JoinsRefused++;LastRefusal=reason;}}
    internal void CountLeave()=>Leaves++;
    internal void CountStale()=>StaleCalls++;
    internal void CountCleanupFailure()=>CleanupFailures++;
    internal void CountConflict()=>OwnershipConflicts++;
    internal void Add(TamagochiSharedAction session){active.Add(session);Started++;}
    // U.7: the context's social contract is told once per session, after it left the index.
    internal Action<TamagochiSharedAction>? Concluded { get; set; }
    internal void Ended(TamagochiSharedAction session)
    {
        if(!active.Remove(session))return;
        if(session.Outcome is {} outcome)Results[outcome]=Results.GetValueOrDefault(outcome)+1;
        recent.Enqueue(session.Snapshot());while(recent.Count>8)recent.Dequeue();
        Concluded?.Invoke(session);
    }
    // Sessions whose participants still hold unconfirmed cleanup retry without forcing removal.
    internal void RetryCleanup(){foreach(var session in active.ToArray())session.RetryCleanup();}
    // Once per frame: observe participants ended by their own executor and retry pending cleanup.
    internal void Tick(){foreach(var session in active.ToArray()){session.Sync();session.RetryCleanup();}}
    internal object Metrics()=>new{Started,Refused,RolledBack,Handovers,Joins,JoinsRefused,Leaves,StaleCalls,CleanupFailures,
        OwnershipConflicts,Results=Results.ToDictionary(r=>r.Key.ToString(),r=>r.Value),Active=active.Count,LastRefusal};
    internal object Diagnostic(string tamagochiId)=>new
    {
        Current=For(tamagochiId)?.Snapshot(tamagochiId),
        Recent=recent.ToArray().Reverse().Take(3).ToArray(),
        Registry=Metrics()
    };
}

internal sealed class TamagochiSharedAction
{
    internal sealed class Member
    {
        internal Member(string tamagochiId,TamagochiIndividualAction slot,TamagochiAction action,TamagochiSharedRole role,bool handover)
        {TamagochiId=tamagochiId;Slot=slot;Action=action;Role=role;Handover=handover;}
        internal string TamagochiId { get; }
        internal TamagochiIndividualAction Slot { get; }
        internal TamagochiAction Action { get; }
        internal TamagochiSharedRole Role { get; set; }
        internal bool Handover { get; }
        internal bool Consented { get; set; }
        internal TamagochiActionOutcome? Outcome { get; set; }
        internal string Reason { get; set; }="";
        internal bool Present=>Outcome==null;
        // Reentrancy guard for the unified cancel of this participant.
        internal bool Cancelling { get; set; }
        // Handover only: the executor's own stop, restored if the start rolls back.
        internal Action<TamagochiActionOutcome,string>? PreviousCancel { get; init; }
        internal object Snapshot()=>new{TamagochiId,ActionId=Action.Id,Role=Role.ToString(),Handover,Consented,
            Phase=Action.Phase.ToString(),Action.ExecutionPhase,Outcome=Outcome?.ToString(),Reason,Action.PendingInterruption,Action.Cleanup};
    }

    private readonly TamagochiSharedSessions registry;
    private readonly List<Member> members=new();
    private readonly Action<Member,TamagochiActionOutcome,string> cancel;
    private readonly ActivityInterruptibility policy;
    private bool ending;
    internal Guid Id { get; }=Guid.NewGuid();
    internal string Type { get; }
    internal string Executor { get; }
    internal TamagochiSharedPhase Phase { get; private set; }=TamagochiSharedPhase.Forming;
    internal TamagochiActionOutcome? Outcome { get; private set; }
    internal string EndReason { get; private set; }="";
    internal string Detail { get; private set; }="";
    internal int RoleChanges { get; private set; }
    internal IReadOnlyList<Member> Members=>members;
    internal IEnumerable<Member> Present=>members.Where(m=>m.Present);
    // Every participant reached the natural end of the shared action (no one was interrupted or cancelled).
    internal bool CompletedTogether=>members.Count>=2 && members.All(m=>m.Outcome is TamagochiActionOutcome.Success or TamagochiActionOutcome.PeriodElapsed);
    internal Member? MemberFor(string tamagochiId)=>members.FirstOrDefault(m=>m.TamagochiId==tamagochiId && m.Present);
    internal bool Includes(TamagochiAction? action)=>action!=null && members.Any(m=>ReferenceEquals(m.Action,action) && m.Present);

    private TamagochiSharedAction(TamagochiSharedSessions registry,string type,string executor,
        Action<Member,TamagochiActionOutcome,string> cancel,ActivityInterruptibility policy)
    {this.registry=registry;Type=type;Executor=executor;this.cancel=cancel;this.policy=policy;}

    // Availability only: never changes any participant.
    internal static string? Unavailable(TamagochiSharedSessions registry,IReadOnlyList<TamagochiSharedSeat> seats)
    {
        if(seats.Count==0)return "No participants";
        if(seats.Select(s=>s.TamagochiId).Distinct().Count()!=seats.Count ||
           seats.Select(s=>s.Slot.Lifecycle).Distinct().Count()!=seats.Count)return "Duplicate participant";
        foreach(var seat in seats)if(SeatUnavailable(registry,seat) is {} reason)return seat.TamagochiId+": "+reason;
        return null;
    }
    private static string? SeatUnavailable(TamagochiSharedSessions registry,TamagochiSharedSeat seat)
    {
        var slot=seat.Slot.Lifecycle;
        if(slot.SessionId!=registry.ActionSession)return "Different action session";
        if(registry.For(seat.TamagochiId)!=null)return "Already in a shared session";
        if(seat.Existing is {} existing)
            return slot.Owns(existing) && existing.SharedSessionId==null ? null : "Existing action not transferable";
        return slot.Current switch
        {
            null=>null,
            {Outcome:not null}=>"Previous cleanup pending",
            {SharedSessionId:not null}=>"Already in a shared session",
            {Interruptibility:ActivityInterruptibility.Atomic}=>"Current action is protected",
            _=>null
        };
    }

    // Transactional start: availability → yield previous optional activities →
    // plan or hand over individual actions → register. Executors confirm afterwards.
    internal static TamagochiSharedAction? TryStart(TamagochiSharedSessions registry,string type,string executor,
        IReadOnlyList<TamagochiSharedSeat> seats,Action<Member,TamagochiActionOutcome,string> cancel,
        ActivityInterruptibility policy=ActivityInterruptibility.Atomic,string reason="Shared start accepted")
    {
        if(Unavailable(registry,seats) is {} refusal){registry.Refuse(refusal);return null;}
        var session=new TamagochiSharedAction(registry,type,executor,cancel,policy);
        // The pre-check does not guarantee the later steps: every step is checked and any
        // failure (including an exception from a yield callback) rolls back this attempt only.
        try
        {
            foreach(var seat in seats.Where(s=>s.Existing==null))
                if(!session.YieldSeat(seat)){session.Rollback("Previous activity did not release");return null;}
            foreach(var seat in seats.Where(s=>s.Existing==null))
                if(!session.PlanSeat(seat,reason)){session.Rollback("Participant slot unavailable");return null;}
            // Handovers run last; each one is undone again if a later step fails.
            foreach(var seat in seats.Where(s=>s.Existing!=null))
                if(!session.Attach(seat)){session.Rollback("Handover refused");return null;}
        }
        catch(Exception error){registry.CountCleanupFailure();session.Rollback("Start failed: "+error.Message);return null;}
        registry.Add(session);
        return session;
    }

    private bool YieldSeat(TamagochiSharedSeat seat)
    {
        var lifecycle=seat.Slot.Lifecycle;
        // The initiator chose this activity itself; there is nothing of its own to yield.
        if(seat.Role==TamagochiSharedRole.Initiator && lifecycle.Current==null)return true;
        if(registry.Yield is {} yield)return yield(seat.TamagochiId,seat.Slot,"Shared activity took over") && lifecycle.Current==null;
        if(lifecycle.Current is {Outcome:null} previous)
        {
            if(previous.CancelExecutor is {} stop)stop(TamagochiActionOutcome.Cancelled,"Shared activity took over");
            else lifecycle.End(previous,TamagochiActionOutcome.Cancelled,"Shared activity took over");
        }
        seat.Slot.ObserveResult();
        return lifecycle.Current==null;
    }

    private bool PlanSeat(TamagochiSharedSeat seat,string reason)
    {
        Member? member=null;
        var action=seat.Slot.Plan(Executor,Type,seat.Target,seat.Category,policy,reason,
            (outcome,why)=>RequestCancel(member,outcome,why),sharedSession:Id);
        if(action==null)return false;
        action.SharedRole=seat.Role.ToString();
        seat.Slot.Progress(action,TamagochiActionPhase.Preparing,"Joining "+Type);
        member=new(seat.TamagochiId,seat.Slot,action,seat.Role,false){Consented=seat.Consented};
        members.Add(member);return true;
    }

    private bool Attach(TamagochiSharedSeat seat)
    {
        var action=seat.Existing!;
        var lifecycle=seat.Slot.Lifecycle;
        var previousCancel=action.CancelExecutor;
        Member? member=null;
        if(!lifecycle.AttachShared(action,Id))return false;
        // Every held lease must follow the action, or the handover is undone at once.
        if(registry.Reservations is {} reservations && !reservations.RebindForAction(lifecycle,action))
        {lifecycle.DetachShared(action,Id);return false;}
        action.SharedRole=seat.Role.ToString();
        // The executor that already runs the action keeps its own stop; the session
        // records the participant result after that executor ends the action.
        action.CancelExecutor=(outcome,why)=>
        {
            if(member==null || !member.Present || member.Cancelling){registry.CountStale();return;}
            member.Cancelling=true;
            try{previousCancel?.Invoke(outcome,why);}
            catch(Exception){registry.CountCleanupFailure();}
            finally{member.Cancelling=false;}
            if(member.Present && !lifecycle.Owns(action))Departed(member);
            else if(member.Present)RequestCancel(member,outcome,why);
        };
        member=new(seat.TamagochiId,seat.Slot,action,seat.Role,true){Consented=true,PreviousCancel=previousCancel};
        members.Add(member);registry.CountHandover();
        return true;
    }

    // registered: the session was already indexed (an executor aborted before confirming it).
    private void Rollback(string reason,bool registered=false)
    {
        registry.Refuse(reason);registry.CountRollback();
        ending=true;
        // Handed-over actions return to their executor unchanged: no shared id, the executor's
        // own stop, leases back under the individual action. They are not members any more.
        foreach(var member in members.Where(m=>m.Handover).ToArray())
        {
            var lifecycle=member.Slot.Lifecycle;
            if(lifecycle.Owns(member.Action))
            {
                member.Action.CancelExecutor=member.PreviousCancel;
                if(!lifecycle.DetachShared(member.Action,Id) ||
                   registry.Reservations?.RebindForAction(lifecycle,member.Action)==false)registry.CountConflict();
            }
            members.Remove(member);
        }
        // New actions end as failed starts; their slots are free for an independent choice.
        // Activities that were already yielded are not restored artificially.
        foreach(var member in members.Where(m=>m.Present))
        {member.Outcome=TamagochiActionOutcome.StartFailed;member.Reason=reason;EndAction(member,TamagochiActionOutcome.StartFailed,reason);}
        Outcome=TamagochiActionOutcome.StartFailed;EndReason=reason;Phase=TamagochiSharedPhase.Ended;
        if(registered)registry.Ended(this);
    }

    // The executor confirms once its own preparation (reservations, runtime) succeeded.
    // All or nothing for the consented participants: each must still own its current
    // action of this session and be confirmable; otherwise the start fails as a whole.
    // Participants without consent stay unconfirmed until Accept.
    internal bool Confirm(TamagochiActionPhase firstPhase,string detail)
    {
        if(Phase!=TamagochiSharedPhase.Forming || ending){registry.CountStale();return false;}
        var pending=Present.Where(m=>m.Consented && !m.Action.Confirmed).ToArray();
        foreach(var member in pending)
            if(!Confirmable(member,firstPhase))
            {Rollback(member.TamagochiId+": participant could not confirm its action",registered:true);return false;}
        foreach(var member in pending)
        {
            if(!member.Slot.Confirm(member.Action,firstPhase))
            {Rollback(member.TamagochiId+": confirmation refused",registered:true);return false;}
            member.Slot.Progress(member.Action,firstPhase,detail);
        }
        Phase=TamagochiSharedPhase.Active;Detail=detail;return true;
    }
    private bool Confirmable(Member member,TamagochiActionPhase phase)=>members.Contains(member) && member.Present &&
        member.Action.SharedSessionId==Id && member.Action.Outcome==null && member.Slot.Lifecycle.CanConfirm(member.Action,phase);
    // Preparation failed after the start: only the new attempt is rolled back.
    // Before confirmation this is a rollback: handed-over actions return to their executor.
    internal void Abort(string reason)
    {
        if(Phase==TamagochiSharedPhase.Forming && !ending)Rollback(reason,registered:true);
        else Finish(TamagochiActionOutcome.StartFailed,reason);
    }

    internal Member? TryJoin(TamagochiSharedSeat seat,string reason="Joined shared activity")
    {
        if(ending || Phase>=TamagochiSharedPhase.Ending){registry.CountJoin(false,"Session ending");return null;}
        var refusal=seat.Existing!=null ? "Handover on join" : SeatUnavailable(registry,seat);
        if(refusal!=null){registry.CountJoin(false,refusal);return null;}
        if(!YieldSeat(seat)){registry.CountJoin(false,"Previous activity did not release");return null;}
        if(!PlanSeat(seat,reason)){registry.CountJoin(false,"Participant slot unavailable");return null;}
        registry.CountJoin(true);
        return members[^1];
    }
    // Consent arrived for an invited participant: it starts its own action now.
    // Only a present member of this session whose own current action is still live can accept.
    // Before the session is confirmed, consent is recorded and Confirm starts the action.
    internal bool Accept(Member member,TamagochiActionPhase phase,string detail)
    {
        if(!members.Contains(member) || !member.Present || ending || Phase>=TamagochiSharedPhase.Ending ||
           !member.Slot.Lifecycle.Owns(member.Action) || member.Action.SharedSessionId!=Id){registry.CountStale();return false;}
        if(member.Action.Confirmed){member.Consented=true;return true;}
        if(Phase==TamagochiSharedPhase.Forming){member.Consented=true;return true;}
        if(!Confirmable(member,phase) || !member.Slot.Confirm(member.Action,phase))
        {Leave(member,TamagochiActionOutcome.StartFailed,"Consent arrived but the action could not start");return false;}
        member.Consented=true;
        member.Slot.Progress(member.Action,phase,detail);
        return true;
    }

    internal void Progress(TamagochiActionPhase phase,string detail,ActivityInterruptibility? next=null)
    {
        if(ending || Phase>=TamagochiSharedPhase.Ending)return;
        Detail=detail;
        // Handed-over actions keep the phase reported by their own executor.
        foreach(var member in Present.Where(m=>m.Consented && !m.Handover))member.Slot.Progress(member.Action,phase,detail,next);
    }
    internal void Progress(Member? member,TamagochiActionPhase phase,string detail)
    {
        if(member==null || !member.Present || ending)return;
        member.Slot.Progress(member.Action,phase,detail);
    }

    // Unified cancel entry from the individual action owner. Stale tokens do nothing.
    private void RequestCancel(Member? member,TamagochiActionOutcome outcome,string reason)
    {
        if(member==null || !member.Present || ending || member.Cancelling){registry.CountStale();return;}
        member.Cancelling=true;
        try{cancel(member,outcome,reason);}
        catch(Exception){registry.CountCleanupFailure();}
        finally{member.Cancelling=false;}
        // A mandatory cancel always ends this participant. An executor that kept it (or threw)
        // is an ownership conflict: it is recorded, and the slot and leases are still released.
        if(!member.Present || ending)return;
        if(!member.Slot.Lifecycle.Owns(member.Action)){Departed(member);return;}
        registry.CountConflict();Leave(member,outcome,reason);
    }
    // The participant's own executor ended its action: record its real result and continue.
    private void Departed(Member member)
    {
        if(!member.Present || ending)return;
        Observed(member);registry.CountLeave();
        if(Present.Any())Promote(member);
        else Close(member.Outcome ?? TamagochiActionOutcome.Cancelled,member.Reason);
    }

    // One participant ends; the others continue. The last leaving participant ends the session.
    internal bool Leave(Member? member,TamagochiActionOutcome outcome,string reason)
    {
        if(member==null || !member.Present || !members.Contains(member)){registry.CountStale();return false;}
        if(ending)return false;
        Record(member,outcome,reason);
        EndAction(member,outcome,reason);
        registry.CountLeave();
        if(!Present.Any()){Close(outcome,reason);return true;}
        // The remaining participants continue; the longest-standing one leads from now on.
        Promote(member);
        return true;
    }
    // The remaining participants continue; the longest-standing one leads from now on.
    private void Promote(Member left)
    {
        if(left.Role!=TamagochiSharedRole.Initiator || Present.FirstOrDefault() is not {} next)return;
        next.Role=TamagochiSharedRole.Initiator;next.Action.SharedRole=next.Role.ToString();RoleChanges++;
    }
    private void Record(Member member,TamagochiActionOutcome outcome,string reason){member.Outcome=outcome;member.Reason=reason;}
    private void Observed(Member member)
    {
        Record(member,member.Action.Outcome ?? TamagochiActionOutcome.Cancelled,
            member.Action.Outcome==null ? "Action left its lifecycle slot" : member.Action.EndReason);
        member.Slot.ObserveResult();
    }
    // Records participants whose own executor already ended their action (for example
    // an instrument that finished its prescribed time). The last one closes the session.
    internal void Sync()
    {
        if(ending || Phase>=TamagochiSharedPhase.Ending)return;
        foreach(var member in members.Where(m=>m.Present && !m.Slot.Lifecycle.Owns(m.Action)).ToArray())Departed(member);
    }

    // Idempotent: reason → block conflicts → executor already stopped physically →
    // individual outcomes (each slot runs its cleanup) → session outcome → index removal.
    internal bool Finish(TamagochiActionOutcome outcome,string reason,Func<Member,TamagochiActionOutcome?>? perMember=null)
    {
        if(ending || Phase>=TamagochiSharedPhase.Ending){registry.CountStale();return false;}
        ending=true;Phase=TamagochiSharedPhase.Ending;
        foreach(var member in members.Where(m=>m.Present).ToArray())
        {
            if(!member.Slot.Lifecycle.Owns(member.Action)){Observed(member);continue;}
            var result=perMember?.Invoke(member) ?? outcome;
            Record(member,result,reason);
            EndAction(member,result,reason);
        }
        Close(outcome,reason);
        return true;
    }
    // Pair activities: the participant whose action was cancelled gets the cancel outcome,
    // the partner is interrupted. Without a requester every participant gets the outcome.
    internal bool FinishFor(string? requester,TamagochiActionOutcome outcome,string reason)=>
        Finish(outcome,reason,requester==null || registry.Broadcasting ? null : m=>m.TamagochiId==requester ? outcome :
            outcome is TamagochiActionOutcome.Success or TamagochiActionOutcome.PeriodElapsed ? outcome : TamagochiActionOutcome.Interrupted);
    private void Close(TamagochiActionOutcome outcome,string reason)
    {
        ending=true;Outcome=outcome;EndReason=reason;Phase=TamagochiSharedPhase.Ending;
        RetryCleanup();
    }
    internal void RetryCleanup()
    {
        if(Outcome==null)return;
        foreach(var member in members)
        {
            // A recorded result whose individual end did not happen yet (the end failed) is retried.
            if(member.Outcome is {} recorded && member.Slot.Lifecycle.Owns(member.Action))
                EndAction(member,recorded,member.Reason);
            if(member.Slot.Lifecycle.Current is {} current && ReferenceEquals(current,member.Action) && current.Outcome!=null &&
               member.Slot.Lifecycle.RetryCleanup(current))member.Slot.ObserveResult();
        }
        if(members.Any(m=>ReferenceEquals(m.Slot.Lifecycle.Current,m.Action)))return;
        Phase=TamagochiSharedPhase.Ended;registry.Ended(this);
    }

    private void EndAction(Member member,TamagochiActionOutcome outcome,string reason)
    {
        var lifecycle=member.Slot.Lifecycle;
        if(!lifecycle.Owns(member.Action))return;
        try
        {
            if(!member.Slot.End(member.Action,outcome,reason))
            {
                // Success is refused for a participant that never executed: record it as a cancellation.
                var fallback=outcome is TamagochiActionOutcome.Success or TamagochiActionOutcome.PeriodElapsed
                    ? TamagochiActionOutcome.Cancelled : TamagochiActionOutcome.ExecutionFailed;
                member.Outcome=fallback;member.Reason=reason+" (participant had not started)";
                member.Slot.End(member.Action,fallback,member.Reason);
            }
            // The participant's category result is applied now, once (the coordinator guards repeats).
            member.Slot.ObserveResult();
        }
        catch(Exception){registry.CountCleanupFailure();}
    }

    internal object Snapshot(string? viewer=null)=>new
    {
        Id,Type,Executor,Phase=Phase.ToString(),Detail,Outcome=Outcome?.ToString(),EndReason,
        Role=viewer==null ? null : members.LastOrDefault(m=>m.TamagochiId==viewer)?.Role.ToString(),
        Participants=members.Select(m=>m.Snapshot()).ToArray()
    };
}
