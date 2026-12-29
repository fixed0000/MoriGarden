using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// -- --windfall-meadow-check --expedition-sim: a seeded autonomous trip in Windfall Meadow.
// MORI_EXPEDITION_SIM_SEED (default 1450) fixes the companions' personalities, relations and the
// player's route, commands and pickups; MORI_EXPEDITION_SIM_SECONDS (default 600) its length.
// Only API that predates U.4.5 is used, so the same file runs on the base commit for comparison;
// lifecycle counters are added through ExpeditionSimulationExtra where they exist.
public partial class GardenGame
{
    partial void ExpeditionSimulationExtra(ExpeditionTeam team,Dictionary<string,object> report);
    partial void ExpeditionSimulationTick(ExpeditionTeam team);

    private async Task SimulateExpedition(ExpeditionTeam team)
    {
        string seedText=OS.GetEnvironment("MORI_EXPEDITION_SIM_SEED"),lengthText=OS.GetEnvironment("MORI_EXPEDITION_SIM_SECONDS");
        int seed=int.TryParse(seedText,out int s) ? s : 1450;
        float seconds=float.TryParse(lengthText,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out float l) ? l : 600;
        var audit=OS.GetCmdlineUserArgs().Contains("--expedition-audit-probe") ? new ExpeditionAuditProbe(team) : null;
        var random=new Random(seed);
        // MORI_EXPEDITION_SIM_TIRED=1 starts tired and hungry (Energy 35–50, Fullness 20–40) with the same draws.
        bool tiredStart=OS.GetEnvironment("MORI_EXPEDITION_SIM_TIRED")=="1";
        bool auditTwin=audit!=null && OS.GetCmdlineUserArgs().Contains("--expedition-audit-twin");
        var nav=team.Navigation;
        foreach(var m in team.Members)
        {
            if(auditTwin && m.Pet.Id=="main")
            {
                // Keep the input fixture and consume the legacy setup draws so the player script
                // and the remaining members receive the same sequence for this seed.
                random.Next(-100,101);random.Next(-100,101);random.Next(0,1001);
                random.Next(0,45);random.Next(0,40);
                random.Next(0,900);random.Next(0,500);random.Next(100,900);
                continue;
            }
            var st=m.Pet.State;
            st.Curiosity=random.Next(-100,101);st.Sociability=random.Next(-100,101);st.Initiative=random.Next(0,1001);
            int energyDraw=random.Next(0,45),fullnessDraw=random.Next(0,40);
            st.Energy=tiredStart ? 35+energyDraw/3f : 55+energyDraw;st.Fullness=tiredStart ? 20+fullnessDraw/2f : 60+fullnessDraw;
            st.Swim=random.Next(0,900);st.Fly=random.Next(0,500);st.Run=random.Next(100,900);
            owner(m).Expedition.Memory(m.Pet.Id).Objects.Clear();
        }
        PetState owner(ExpeditionCompanion _) => pet;
        var ids=team.Members.Select(m=>m.Pet.Id).ToArray();
        for(int a=0;a<ids.Length;a++)for(int b=a+1;b<ids.Length;b++)
        {var link=pet.SocialLink(ids[a],ids[b],true)!;link.Met=true;link.Score=random.Next(-20,81);}
        var sites=new[]{new Vector2(0,18),new(-20,10),new(12,30),new(-35,25),new(20,8),new(5,-5),new(-10,-15),new(28,20)};
        var waypoints=Enumerable.Range(0,40).Select(_=>sites[random.Next(sites.Length)]+new Vector2((float)random.NextDouble()*6-3,(float)random.NextDouble()*6-3)).ToArray();
        // Command and pickup schedule (seconds) fixed by the seed.
        var commands=new SortedDictionary<int,string>();
        for(int t=30+random.Next(0,40);t<seconds;t+=45+random.Next(0,60))commands[t]=new[]{"Follow","Wait","Call","Follow"}[random.Next(4)];
        var pickups=new SortedDictionary<int,int>();
        for(int t=50+random.Next(0,60);t<seconds;t+=90+random.Next(0,90))pickups[t]=random.Next(team.Members.Count);
        team.Discoveries.Enabled=true;team.Discoveries.AutoScan=true;
        if(OS.GetCmdlineUserArgs().Contains("--expedition-discovery-trace"))team.Discoveries.Trace=new();
        var playerAt=nav.Nearest(new(0,0,18));
        team.Reposition(playerAt);
        team.Command("Follow",playerAt);
        int waypoint=0;float pause=0;
        const float dt=1f/60;int ticks=(int)(seconds/dt);
        var intents=team.Members.ToDictionary(m=>m.Pet.Id,_=>new Dictionary<string,int>());
        var events=new Dictionary<string,int>();
        var lastIntent=team.Members.ToDictionary(m=>m.Pet.Id,m=>(m.Intent,m.Remaining));
        var thoughts=team.Members.ToDictionary(m=>m.Pet.Id,_=>0);
        var lastThought=team.Members.ToDictionary(m=>m.Pet.Id,m=>(object?)m.Pet.State.Deliberation);
        var water=new Dictionary<string,int>();var lastWater=team.Members.ToDictionary(m=>m.Pet.Id,m=>m.WaterDebug);
        var memoryBefore=team.Members.ToDictionary(m=>m.Pet.Id,m=>m.Pet.State.History.Events.Count);
        var decisionReasons=new SortedDictionary<string,int>(StringComparer.Ordinal);var sleepRowReasons=new SortedDictionary<string,int>(StringComparer.Ordinal);
        var lastDecision=team.Members.ToDictionary(m=>m.Pet.Id,m=>(object?)null);
        float distance=0,maxSpread=0;int sleeping=0,held=0;
        ExpeditionCompanion? carried=null;float carryLeft=0;
        var clock=System.Diagnostics.Stopwatch.StartNew();
        for(int i=0;i<ticks;i++)
        {
            float time=i*dt;int whole=(int)time;
            if(i%60==0 && commands.TryGetValue(whole,out var command)){team.Command(command,playerAt);events["command:"+command]=events.GetValueOrDefault("command:"+command)+1;}
            if(i%60==0 && carried==null && pickups.TryGetValue(whole,out int slot) && !team.Members[slot].Held)
            {carried=team.Members[slot];team.Hold(carried);carryLeft=6;held++;}
            if(carried!=null && (carryLeft-=dt)<=0){carried.EndHeld(nav.Nearest(playerAt+Vector3.Right));carried=null;}
            // The player walks the seeded route at 2.4 m/s, pausing 10–40 s at each point.
            if(pause>0)pause-=dt;
            else
            {
                var goal=nav.Nearest(new(waypoints[waypoint%waypoints.Length].X,0,waypoints[waypoint%waypoints.Length].Y));
                var delta=goal-playerAt;delta.Y=0;
                if(delta.Length()<.3f){waypoint++;pause=10+(float)random.NextDouble()*30;}
                else{var step=delta.Normalized()*Math.Min(2.4f*dt,delta.Length());playerAt=nav.Nearest(playerAt+step);distance+=step.Length();}
            }
            team.Step(dt,playerAt,camera);
            ExpeditionSimulationTick(team);
            audit?.Sample(team,i%240==1);
            if(carried!=null)carried.Body.Position=playerAt+Vector3.Up*.9f;
            foreach(var ev in team.Discoveries.Events)
            {string key="discovery:"+(ev.Action.StartsWith("cancelled",StringComparison.Ordinal) ? ev.Action : ev.Action.Split(':')[0]);events[key]=events.GetValueOrDefault(key)+1;}
            team.Discoveries.Events.Clear();
            foreach(var m in team.Members)
            {
                var id=m.Pet.Id;var prior=lastIntent[id];
                if(m.Intent!=prior.Intent || m.Remaining>prior.Remaining+.5f)
                {var counts=intents[id];counts[m.Intent.ToString()]=counts.GetValueOrDefault(m.Intent.ToString())+1;}
                lastIntent[id]=(m.Intent,m.Remaining);
                var thought=m.Pet.State.Deliberation;
                if(thought is {State:"Thinking"} && !ReferenceEquals(thought,lastThought[id]) && (lastThought[id] as TamagochiDeliberationSnapshot)?.Profile!=thought.Profile)thoughts[id]++;
                lastThought[id]=thought;
                if(m.Pet.State.ExpeditionDecision is {} made && !ReferenceEquals(made.Options,lastDecision[id]))
                {
                    lastDecision[id]=made.Options;
                    string picked=(made.Decision.Selected?.ActionId ?? "none")+": "+made.Decision.Reason;decisionReasons[picked]=decisionReasons.GetValueOrDefault(picked)+1;
                    if(made.Options.FirstOrDefault(o=>o.Option.ActionId=="Sleep") is {} sleepRow){string why=sleepRow.Option.AvailabilityReason;sleepRowReasons[why]=sleepRowReasons.GetValueOrDefault(why)+1;}
                }
                string stage=m.WaterDebug.Split(' ')[0];
                if(stage!=lastWater[id] && stage!="none"){water[stage]=water.GetValueOrDefault(stage)+1;}
                lastWater[id]=stage;
                if(m.Sleeping && i%60==0)sleeping++;
                maxSpread=Math.Max(maxSpread,ExpeditionCompanion.Flat(m.Body.Position,playerAt));
            }
            if(i%240==0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        }
        if(carried!=null)carried.EndHeld(nav.Nearest(playerAt+Vector3.Right));
        var kinds=team.Members.SelectMany(m=>m.Pet.State.History.Events.Skip(memoryBefore[m.Pet.Id])).GroupBy(e=>e.Kind.ToString()).ToDictionary(g=>g.Key,g=>g.Count());
        var report=new Dictionary<string,object>
        {
            ["seed"]=seed,["seconds"]=seconds,["wallSeconds"]=Math.Round(clock.Elapsed.TotalSeconds,1),
            ["playerDistance"]=Math.Round(distance,1),["maxSpread"]=Math.Round(maxSpread,1),
            ["intents"]=intents,["events"]=new SortedDictionary<string,int>(events),["thoughtStarts"]=thoughts,
            ["waterStages"]=new SortedDictionary<string,int>(water),["memory"]=new SortedDictionary<string,int>(kinds),
            ["tiredStart"]=tiredStart,["decisionReasons"]=decisionReasons,["sleepRowReasons"]=sleepRowReasons,
            ["sleepingSeconds"]=sleeping,["pickups"]=held,["recoveries"]=team.Members.Sum(m=>m.Recoveries),
            ["visits"]=team.Members.ToDictionary(m=>m.Pet.Id,m=>pet.Expedition.Memory(m.Pet.Id).Objects.Sum(o=>o.Visits))
        };
        ExpeditionSimulationExtra(team,report);
        if(team.Discoveries.Trace!=null)
        {
            int activeBefore=team.Reservations.Entries.Count();
            team.End("Simulation finished");
            report["cleanup"]=new{activeBefore,reservations=team.Reservations.Entries.Count(),
                discoverySessions=team.Discoveries.Sessions.Count,sharedSessions=team.Shared.Active.Count,
                activeActions=team.Members.Count(m=>m.Lifecycle.Current!=null)};
        }
        string json=JsonSerializer.Serialize(report);
        GD.Print("EXPEDITION_SIM: "+json);
        System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(savePath)!,$"expedition-sim-{seed}.json"),json);
        audit?.Write(savePath,seed,seconds,team);
        if(team.Discoveries.Trace is {} trace)
            System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(savePath)!,$"expedition-discovery-{seed}.json"),
                JsonSerializer.Serialize(new{seed,dropped=team.Discoveries.DroppedTraceRows,events=trace}));
        if(audit!=null && OS.GetCmdlineUserArgs().Contains("--expedition-audit-throw"))
            await ExpeditionAuditProbe.MeasureThrow(GetTree(),savePath,seed);
    }
}
