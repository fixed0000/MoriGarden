using System;
using System.Linq;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private ChaoSharedSessions? sharedSessions;
    // One index of live shared sessions for this garden visit (same action session as reservations).
    internal ChaoSharedSessions SharedSessions=>sharedSessions ??=new(ActionSession,Reservations){Yield=YieldForShared};
    internal static ChaoIndividualAction? ActionSlotOf(CharacterBody3D actor)=>
        actor.IsInsideTree() && actor.GetTree().CurrentScene is GardenGame game ? game.IndividualActionFor(actor) : null;
    internal static ChaoSharedSessions? SessionsOf(CharacterBody3D actor)=>
        actor.IsInsideTree() && actor.GetTree().CurrentScene is GardenGame game && game.GardenActivitiesEnabled ? game.SharedSessions : null;
    // The slot identifies the participant; the id is only a fallback (fixtures may use their own candidate ids).
    private CharacterBody3D? SharedActor(string chaoId,ChaoIndividualAction slot)=>
        ReferenceEquals(MainActivity.Individual,slot) ? friend :
        world.GetChildren().OfType<GardenEgg>().FirstOrDefault(e=>ReferenceEquals(e.ActivityAdapter.Individual,slot)) ??
        (chaoId=="main" ? friend : GardenResidents.FirstOrDefault(e=>e.Data.Id==chaoId));
    // Runs only after every participant was found available: frees the previous optional activity.
    private bool YieldForShared(string chaoId,ChaoIndividualAction slot,string reason)
    {
        if(SharedActor(chaoId,slot) is not {} actor)return false;
        AdapterFor(actor).YieldForShared(reason);
        if(actor is GardenEgg egg)egg.PauseForSocial();
        else{moriInterests.Cancel(friend,friendArt);moriLeisure.Cancel(friendArt);ImportedChao.ClearActionPause(friendArt);}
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
                        member.Action.CancelExecutor?.Invoke(ChaoActionOutcome.Cancelled,reason);
                    }
            });
            sharedSessions.Tick();
        }
        // Executors always open a session in an active garden; anything left here ran without one.
        if(introductions.Active || ballGame.Active || musicGroup.Active || casualSocial.Active || companionWalk.Active || sharedRest.Active)
        {
            LegacySocialCancels++;
            introductions.Cancel();ballGame.Cancel();musicGroup.Cancel();casualSocial.Cancel();companionWalk.Cancel();sharedRest.Cancel();
        }
    }
    internal int LegacySocialCancels { get; private set; }
    internal object SharedSessionDiagnostic(string chaoId)=>sharedSessions?.Diagnostic(chaoId) ?? new{Current=(object?)null};
}

// Garden-side helpers that build seats from executor candidates.
internal static class ChaoSharedGarden
{
    internal static ChaoSharedSeat? Seat(ChaoIntroductions.Candidate c,ChaoSharedRole role,string target,
        ChaoActivity category=ChaoActivity.Socialize,bool consented=true,ChaoAction? existing=null)=>
        GardenGame.ActionSlotOf(c.Actor) is {} slot ? new(c.Id,slot,role,target,category,existing,consented) : null;
    // Pair activities whose consent was obtained before the start (introduction, greeting, walk, rest).
    internal static ChaoSharedAction? StartPair(ChaoIntroductions.Candidate initiator,ChaoIntroductions.Candidate partner,
        string type,string executor,Action<ChaoSharedAction.Member,ChaoActionOutcome,string> cancel)
    {
        if(GardenGame.SessionsOf(initiator.Actor) is not {} registry)return null;
        var first=Seat(initiator,ChaoSharedRole.Initiator,partner.Id);
        var second=Seat(partner,ChaoSharedRole.Invited,initiator.Id);
        if(first==null || second==null){registry.Refuse("Participant has no action slot");return null;}
        return ChaoSharedAction.TryStart(registry,type,executor,new[]{first,second},cancel);
    }
}
