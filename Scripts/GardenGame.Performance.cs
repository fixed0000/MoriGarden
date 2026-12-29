using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private GardenFrameAudit? frameAudit;

    private void StartGardenPerformance()
    {
        string file=OS.GetEnvironment("MORI_PERFORMANCE_REPORT");
        if (file.Length==0 || testMode) return;
        if (string.IsNullOrWhiteSpace(OS.GetEnvironment("MORI_SAVE_DIRECTORY")))
            throw new InvalidOperationException("A performance run requires an isolated garden copy.");
        GD.Seed(78924);
        if (OS.GetEnvironment("MORI_PERFORMANCE_NIGHT")=="1")
            pet.GardenSeconds=600*Math.Floor(pet.GardenSeconds/600)+360;
        else
            pet.GardenSeconds=600*Math.Floor(pet.GardenSeconds/600)+60;
        if (OS.GetEnvironment("MORI_PERFORMANCE_NO_SHADOWS")=="1")
            foreach (var node in gardenSky.GetChildren())
                if (node is DirectionalLight3D light) light.ShadowEnabled=false;
        frameAudit=new GardenFrameAudit(file);
    }

    private void SampleGardenPerformance()
    {
        if (frameAudit?.Sample(this)==true)
        {
            CheckAutosaveResult(wait:true);
            GetTree().Quit();
        }
    }

    private long PerformanceTimestamp() => frameAudit==null ? 0 : Stopwatch.GetTimestamp();
    private void MeasureGardenPhase(string phase,long start)
    {
        if (start!=0) frameAudit!.Measure(phase,Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    private sealed class GardenFrameAudit
    {
        private readonly string path;
        private readonly Stopwatch clock=Stopwatch.StartNew();
        private readonly System.Diagnostics.Process process=System.Diagnostics.Process.GetCurrentProcess();
        private readonly List<double> frames=new(10000);
        private readonly Dictionary<string,(double Sum,double Max,int Count)> phases=new();
        private readonly int duration;
        private double last, periodStart, cpuStart;

        internal GardenFrameAudit(string path)
        {
            this.path=path;
            duration=int.TryParse(OS.GetEnvironment("MORI_PERFORMANCE_SECONDS"),out int seconds) ? Math.Max(25,seconds) : 25;
        }

        internal void Measure(string phase,double ms)
        {
            if (periodStart==0) return;
            var previous=phases.GetValueOrDefault(phase);
            phases[phase]=(previous.Sum+ms,Math.Max(previous.Max,ms),previous.Count+1);
        }

        internal bool Sample(GardenGame game)
        {
            double now=clock.Elapsed.TotalSeconds;
            if (now<7 || game.paused || game.transition>=0) {last=now;return false;}
            if (periodStart==0)
            {
                periodStart=last=now;
                cpuStart=process.TotalProcessorTime.TotalSeconds;
                return false;
            }
            frames.Add((now-last)*1000);
            last=now;
            if (now-periodStart<Math.Min(duration,60)) return false;
            frames.Sort();
            int tail=Math.Max(1,(int)Math.Ceiling(frames.Count*.01));
            double cpu=process.TotalProcessorTime.TotalSeconds;
            process.Refresh();
            var row=new
            {
                elapsed=now-7, frames=frames.Count, fps=frames.Count/(now-periodStart),
                low1=1000/frames.Skip(frames.Count-tail).Average(), meanMs=frames.Average(),
                p99Ms=frames[frames.Count-tail], maxMs=frames[^1], cpuCores=(cpu-cpuStart)/(now-periodStart),
                workingMiB=process.WorkingSet64/1048576d, privateMiB=process.PrivateMemorySize64/1048576d,
                nodes=game.GetTree().GetNodeCount(), tamagochi=game.pet.GardenEggs.Count+1,
                draws=RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame),
                primitives=RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame),
                physicsMs=Godot.Performance.GetMonitor(Godot.Performance.Monitor.TimePhysicsProcess)*1000,
                phases=phases.ToDictionary(p=>p.Key,p=>new { totalMs=p.Value.Sum, maxMs=p.Value.Max, calls=p.Value.Count })
            };
            File.AppendAllText(path,JsonSerializer.Serialize(row)+System.Environment.NewLine);
            frames.Clear();
            phases.Clear();
            periodStart=now;
            cpuStart=cpu;
            return now>=duration+7;
        }
    }
}
