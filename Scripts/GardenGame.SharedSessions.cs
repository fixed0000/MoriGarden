using System;
using System.Linq;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private TamagochiSharedSessions? sharedSessions;
    // One index of live shared sessions for this garden visit (same action session as reservations).
    internal TamagochiSharedSessions SharedSessions=>sharedSessions ??=new(ActionSession,Reservations){Yield=YieldForShared,Concluded=SocialSessionEnded};
    // U.7: the root of relationships and the social ledger for every garden executor.
    internal PetState SocialRoot=>pet;
    internal PetState? SocialStateOf(string id)=>id=="main" ? pet : GardenResidents.FirstOrDefault(egg=>egg.Data.Id==id)?.Tamagochi;
    // Completions write their own semantic event from the executor; a session that ended any other
    // way (refusal, pickup, sleep, zone change) is reported identically to every participant.
    private void SocialSessionEnded(TamagochiSharedAction session)
    {
        // Garden executors end a completed activity with Success and write its event themselves; anything
        // else (a refusal mid-way, pickup, sleep, zone change, a timed-out walk) is an early end.
        if(session.Members.Count>=2 && session.Members.All(m=>m.Outcome==TamagochiActionOutcome.Success) || TamagochiSocial.ActivityOf(session.Type) is not {} activity)return;
        var parts=session.Members.Select(m=>(m.TamagochiId,SocialStateOf(m.TamagochiId))).Where(m=>m.Item2!=null).Select(m=>(m.TamagochiId,m.Item2!)).ToArray();
        var (outcome,reason)=TamagochiSocial.EarlyEnd(session);
        TamagochiSocial.Interrupted(parts,activity,outcome,reason);
    }
    internal static TamagochiIndividualAction? ActionSlotOf(CharacterBody3D actor)=>
        actor.IsInsideTree() && actor.GetTree().CurrentScene is GardenGame game ? game.IndividualActionFor(actor) : null;
    internal static TamagochiSharedSessions? SessionsOf(CharacterBody3D actor)=>
        actor.IsInsideTree() && actor.GetTree().CurrentScene is GardenGame game && game.GardenActivitiesEnabled ? game.SharedSessions : null;
    // The slot identifies the participant; the id is only a fallback (fixtures may use their own candidate ids).
    private CharacterBody3D? SharedActor(string tamagochiId,TamagochiIndividualAction slot)=>
        ReferenceEquals(MainActivity.Individual,slot) ? friend :
        world.GetChildren().OfType<GardenEgg>().FirstOrDefault(e=>ReferenceEquals(e.ActivityAdapter.Individual,slot)) ??
        (tamagochiId=="main" ? friend : GardenResidents.FirstOrDefault(e=>e.Data.Id==tamagochiId));
    // Runs only after every participant was found available: frees the previous optional activity.
    private bool YieldForShared(string tamagochiId,TamagochiIndividualAction slot,string reason)
    {
        if(SharedActor(tamagochiId,slot) is not {} actor)return false;
        AdapterFor(actor).YieldForShared(reason);
        LayerOf(actor)?.PauseForSocial();
        return slot.Lifecycle.Current==null;
    }
    // Unified cancel: the owner of each participant's action receives the concrete reason.
    internal void CancelSharedFor(CharacterBody3D actor,string reason,bool physiological=false)
    {
        if(GardenActivitiesEnabled)AdapterFor(actor).CancelSharedAction(reason,physiological);
    }
    // performers=false keeps instrument performances (as the call command always did);
    // only the ensemble invitation is cancelled then.
    private void CancelSharedSessions(string reason,bool performers=true)
    {
        if(sharedSessions!=null)
        {
            sharedSessions.Broadcast(()=>
            {
                foreach(var session in sharedSessions.Active.ToArray())
                    foreach(var member in session.Present.ToArray())
                    {
                        if(!performers && session.Type=="MusicEnsemble" && !musicGroup.Inviting(member))continue;
                        member.Action.CancelExecutor?.Invoke(TamagochiActionOutcome.Cancelled,reason);
                    }
            });
            sharedSessions.Tick();
        }
        // Executors always open a session in an active garden; anything left here ran without one.
        if(introductions.Active || ballGame.Active || musicGroup.Active || casualSocial.Active || tag.Active || together.Active || conflicts.Moving || companionWalk.Active || sharedRest.Active)
        {
            LegacySocialCancels++;
            introductions.Cancel();ballGame.Cancel();musicGroup.Cancel();casualSocial.Cancel();tag.Cancel();together.Cancel();conflicts.Cancel();companionWalk.Cancel();sharedRest.Cancel();
        }
    }
    internal int LegacySocialCancels { get; private set; }
    internal object SharedSessionDiagnostic(string tamagochiId)=>sharedSessions?.Diagnostic(tamagochiId) ?? new{Current=(object?)null};
}

// Garden-side helpers that build seats from executor candidates.
internal static class TamagochiSharedGarden
{
    internal static TamagochiSharedSeat? Seat(TamagochiIntroductions.Candidate c,TamagochiSharedRole role,string target,
        TamagochiActivity category=TamagochiActivity.Socialize,bool consented=true,TamagochiAction? existing=null)=>
        GardenGame.ActionSlotOf(c.Actor) is {} slot ? new(c.Id,slot,role,target,category,existing,consented) : null;
    // Pair activities whose consent was obtained before the start (introduction, greeting, walk, rest).
    internal static TamagochiSharedAction? StartPair(TamagochiIntroductions.Candidate initiator,TamagochiIntroductions.Candidate partner,
        string type,string executor,Action<TamagochiSharedAction.Member,TamagochiActionOutcome,string> cancel,TamagochiAction? existing=null)
    {
        if(GardenGame.SessionsOf(initiator.Actor) is not {} registry)return null;
        // existing: the action with which the initiator already came over goes on inside the session.
        var first=Seat(initiator,TamagochiSharedRole.Initiator,partner.Id,existing:existing);
        var second=Seat(partner,TamagochiSharedRole.Invited,initiator.Id);
        if(first==null || second==null){registry.Refuse("Participant has no action slot");return null;}
        return TamagochiSharedAction.TryStart(registry,type,executor,new[]{first,second},cancel);
    }
}
