using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Mori;

// Optional measurement of the existing --windfall-meadow-check --expedition-sim.
// A sample reads the simulation after a tick and never advances or seeds it.
internal sealed class ExpeditionAuditProbe(ExpeditionTeam team)
{
    private sealed class Member(long previousSteps)
    {
        internal long PreviousSteps=previousSteps;
        internal int StationaryRouteTicks;
        internal int LongestStationaryRouteTicks;
        internal readonly SortedDictionary<string,int> Intents=new(StringComparer.Ordinal);
        internal readonly SortedDictionary<string,int> StepsPerState=new(StringComparer.Ordinal);
    }

    private readonly Dictionary<string,Member> members=team.Members.ToDictionary(
        m=>m.Pet.Id,m=>new Member(m.Pet.State.Physiology.Steps));

    internal void Sample(ExpeditionTeam team)
    {
        foreach(var companion in team.Members)
        {
            var sample=members[companion.Pet.Id];
            var state=companion.Pet.State;
            string intent=companion.Intent.ToString();
            sample.Intents[intent]=sample.Intents.GetValueOrDefault(intent)+1;
            long steps=state.Physiology.Steps-sample.PreviousSteps;
            string phase=companion.Held ? "Held" : companion.InFlight ? "Thrown" :
                !state.CanAct ? "CannotAct" : state.Deliberation is {State:"Thinking"} ? "Thinking" :
                state.Physiology.State.ToString();
            string key=$"{phase}/{steps}";
            sample.StepsPerState[key]=sample.StepsPerState.GetValueOrDefault(key)+1;
            sample.PreviousSteps=state.Physiology.Steps;
            sample.StationaryRouteTicks=!companion.AtGoal && companion.NavigationFailure>0 &&
                !companion.Held && !companion.InFlight ? sample.StationaryRouteTicks+1 : 0;
            sample.LongestStationaryRouteTicks=Math.Max(sample.LongestStationaryRouteTicks,sample.StationaryRouteTicks);
        }
    }

    internal void Write(string savePath,int seed,float seconds,ExpeditionTeam team)
    {
        var report=new
        {
            seed,seconds,ticksPerSecond=60,
            members=team.Members.OrderBy(m=>m.Pet.Id,StringComparer.Ordinal).Select(m=>
            {
                var sample=members[m.Pet.Id];
                var state=m.Pet.State;
                return new { id=m.Pet.Id, intentTicks=sample.Intents, physiologyTicks=sample.StepsPerState,
                    longestRouteFailureTicks=sample.LongestStationaryRouteTicks,
                    state.Energy,state.Fullness,state.Fun,state.Bond,m.Throws,m.Landings,m.Recoveries };
            }).ToArray()
        };
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(savePath)!,$"expedition-audit-{seed}.json"),
            JsonSerializer.Serialize(report));
    }
}
