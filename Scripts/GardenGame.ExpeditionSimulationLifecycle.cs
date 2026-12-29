using System.Collections.Generic;
using System.Linq;

namespace Mori;

// U.4.5 lifecycle counters for the seeded expedition simulation (absent on older commits).
public partial class GardenGame
{
    private readonly Dictionary<string,(System.Guid? Action,object? Thought)> simThoughts=new();
    private readonly HashSet<System.Guid> simThinkingActions=new();
    private int simRepeatedThinking,simThinkingStarts,simDoubleLeases;
    // U.7: partners of every shared session (counted once per session).
    private readonly SortedDictionary<string,int> simPartners=new(System.StringComparer.Ordinal);
    private readonly HashSet<System.Guid> simSeenSessions=new();
    partial void ExpeditionSimulationTick(ExpeditionTeam team)
    {
        SampleExpeditionPhysiology(team,1f/60);
        foreach(var session in team.Shared.Active)
            if(session.Members.Count>1 && simSeenSessions.Add(session.Id)){string key=SocialSimProbe.PairKey(session.Type,session.Members.Select(m=>m.TamagochiId));simPartners[key]=simPartners.GetValueOrDefault(key)+1;}
        foreach(var m in team.Members)
        {
            var thought=m.Pet.State.Deliberation;
            var prior=simThoughts.GetValueOrDefault(m.Pet.Id);
            if(thought is {State:"Thinking"} && !ReferenceEquals(thought.Profile,(prior.Thought as TamagochiDeliberationSnapshot)?.Profile))
            {
                simThinkingStarts++;
                // A second thought inside the same action would be a repeated deliberation.
                if(m.Action is {} action && !simThinkingActions.Add(action.Id))simRepeatedThinking++;
            }
            simThoughts[m.Pet.Id]=(m.Action?.Id,thought);
        }
        // More than one live discovery-slot lease for the same companion is a double reservation.
        simDoubleLeases+=team.Reservations.Entries.Where(e=>e.Request.Key.Kind=="Discovery slot")
            .GroupBy(e=>e.Owner.TamagochiId).Count(g=>g.Count()>1);
    }
    partial void ExpeditionSimulationExtra(ExpeditionTeam team,Dictionary<string,object> report)
    {
        var liveActions=team.Members.Select(m=>m.Lifecycle.Current?.Id).Where(id=>id!=null).ToHashSet();
        var orphans=team.Reservations.Entries.Count(e=>e.Request.Key.Area==team.Navigation.Area && !liveActions.Contains(e.Owner.ActionId));
        var ids=team.Members.Select(m=>m.Pet.Id).ToHashSet();
        report["social"]=new
        {
            partners=simPartners,
            relationships=pet.SocialLinks.Where(l=>ids.Contains(l.First) && ids.Contains(l.Second)).OrderBy(l=>l.First,System.StringComparer.Ordinal).ThenBy(l=>l.Second,System.StringComparer.Ordinal)
                .Select(l=>new{pair=l.First+"+"+l.Second,forward=l.ScoreFrom(l.First),reverse=l.ScoreFrom(l.Second)}).ToArray()
        };
        report["lifecycle"]=new
        {
            actions=team.Members.ToDictionary(m=>m.Pet.Id,m=>new{m.ActionsStarted,m.GoalUpdates,m.PlanRefusals,m.CancelRequests,m.StaleCancels,m.CancelConflicts,
                results=m.Lifecycle.Results.ToDictionary(r=>r.Key.ToString(),r=>r.Value)}),
            shared=team.Shared.Metrics(),
            studies=new{team.Discoveries.StudiesGranted,team.Discoveries.StaleCompletions,team.Discoveries.SharedStudies},
            physiology=physiologyProbe?.Result(),
            repeatedThinking=simRepeatedThinking,thinkingStarts=simThinkingStarts,doubleLeaseTicks=simDoubleLeases,orphanLeases=orphans
        };
    }
}
