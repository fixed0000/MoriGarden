using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// Optional measurement of the existing --windfall-meadow-check --expedition-sim.
// A sample reads the simulation after a tick and never advances or seeds it.
internal sealed class ExpeditionAuditProbe(ExpeditionTeam team)
{
    private sealed record RouteWindow(int StartTick,int EndTick,string StartIntent,bool StartedDuringCall,
        string EndIntent,bool EndedDuringCall,
        float Failure,string Body,string Goal,string Detail,
        string StartBody="",float MaxDisplacement=0,string Player="",float PlayerDistance=0,float NearestMember=0,string Water="");

    private sealed class Member(long previousSteps)
    {
        internal long PreviousSteps=previousSteps;
        internal int StationaryRouteTicks;
        internal int LongestStationaryRouteTicks;
        internal int ExtraStepsAfterYield;
        internal int ExtraStepsOutsideYield;
        internal RouteWindow? WorstRoute;
        internal string RouteStartIntent="";
        internal bool RouteStartCall;
        internal Vector3 RouteStartBody;
        internal float RouteDisplacement;
        internal readonly SortedDictionary<string,int> Intents=new(StringComparer.Ordinal);
        internal readonly SortedDictionary<string,int> StepsPerState=new(StringComparer.Ordinal);
    }

    private readonly Dictionary<string,Member> members=team.Members.ToDictionary(
        m=>m.Pet.Id,m=>new Member(m.Pet.State.Physiology.Steps));
    private readonly bool routeDetail=OS.GetCmdlineUserArgs().Contains("--expedition-core-route-detail");
    private int tick;

    internal void Sample(ExpeditionTeam team,bool afterYield)
    {
        tick++;
        foreach(var companion in team.Members)
        {
            var sample=members[companion.Pet.Id];
            var state=companion.Pet.State;
            string intent=companion.Intent.ToString();
            sample.Intents[intent]=sample.Intents.GetValueOrDefault(intent)+1;
            long steps=state.Physiology.Steps-sample.PreviousSteps;
            if(steps>1)
            {
                if(afterYield)sample.ExtraStepsAfterYield++;
                else sample.ExtraStepsOutsideYield++;
            }
            var at=companion.Body.Position;
            var xz=new Vector2(at.X,at.Z);
            var water=team.Navigation.Water;
            bool submerged=!companion.MotionForCheck.Airborne &&
                TamagochiTraversalProfile.InDeepWater(water.Depth(xz),at.Y,water.LevelAt(xz));
            string phase=companion.Held ? "Held" : companion.InFlight ? "Thrown" :
                !state.CanAct ? "CannotAct" : state.Deliberation is {State:"Thinking"} ? "Thinking" :
                submerged ? "DeepWater" : companion.MotionForCheck.Airborne ? "Airborne" :
                state.Physiology.State.ToString();
            string key=$"{phase}/{steps}";
            sample.StepsPerState[key]=sample.StepsPerState.GetValueOrDefault(key)+1;
            sample.PreviousSteps=state.Physiology.Steps;
            sample.StationaryRouteTicks=!companion.AtGoal && companion.NavigationFailure>0 &&
                !companion.Held && !companion.InFlight ? sample.StationaryRouteTicks+1 : 0;
            if(routeDetail && sample.StationaryRouteTicks==1)
            {
                sample.RouteStartIntent=intent;
                sample.RouteStartCall=companion.AnsweringCall;
                sample.RouteStartBody=at;sample.RouteDisplacement=0;
            }
            if(routeDetail && sample.StationaryRouteTicks>0)
                sample.RouteDisplacement=Math.Max(sample.RouteDisplacement,ExpeditionCompanion.Flat(at,sample.RouteStartBody));
            if(sample.StationaryRouteTicks>sample.LongestStationaryRouteTicks)
            {
                sample.LongestStationaryRouteTicks=sample.StationaryRouteTicks;
                if(routeDetail)
                    sample.WorstRoute=new(tick-sample.StationaryRouteTicks+1,tick,sample.RouteStartIntent,
                        sample.RouteStartCall,intent,companion.AnsweringCall,
                        companion.NavigationFailure,at.ToString(),companion.Goal.ToString(),companion.RouteDebug,
                        sample.RouteStartBody.ToString(),sample.RouteDisplacement,team.LastPlayerForCheck.ToString(),
                        ExpeditionCompanion.Flat(at,team.LastPlayerForCheck),
                        team.Members.Where(o=>o!=companion).Select(o=>ExpeditionCompanion.Flat(at,o.Body.Position)).DefaultIfEmpty(99).Min(),
                        companion.WaterDebug);
            }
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
                    sample.ExtraStepsAfterYield,sample.ExtraStepsOutsideYield,
                    state.Energy,state.Fullness,state.Fun,state.SocialNeed,state.Joy,state.Bond,m.Throws,m.Landings,m.Recoveries };
            }).ToArray()
        };
        string directory=Path.GetDirectoryName(savePath)!;
        File.WriteAllText(Path.Combine(directory,$"expedition-audit-{seed}.json"),
            JsonSerializer.Serialize(report));
        if(routeDetail)
            File.WriteAllText(Path.Combine(directory,$"expedition-route-detail-{seed}.json"),
                JsonSerializer.Serialize(members.OrderBy(kv=>kv.Key,StringComparer.Ordinal)
                    .ToDictionary(kv=>kv.Key,kv=>kv.Value.WorstRoute)));
    }

    // Two shape configurations on the same test floor, started at matching heights.
    // Collision layer 16 isolates the fixture from the expedition geometry.
    internal static async Task MeasureThrow(SceneTree tree,string savePath,int seed)
    {
        const uint fixtureLayer=1u<<15;
        const float dt=1f/60;
        var root=new Node3D { Name="ExpeditionAuditThrow",Position=new(0,500,0) };
        var floor=new StaticBody3D { CollisionLayer=fixtureLayer,CollisionMask=0,Position=new(0,-.5f,0) };
        floor.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(30,1,30) } });
        root.AddChild(floor);
        tree.CurrentScene.AddChild(root);
        try
        {
            var state=new PetState { FavoriteFruit=FruitKinds.Special[0],Bond=60,Energy=80,Fullness=80 };
            async Task<object> Run(Shape3D shape,float center)
            {
                var body=new CharacterBody3D { CollisionLayer=0,CollisionMask=fixtureLayer,Position=new(0,1,0) };
                body.AddChild(new CollisionShape3D { Shape=shape,Position=Vector3.Up*center });
                var art=new Node3D();
                body.AddChild(art);
                root.AddChild(body);
                await tree.ToSignal(tree,SceneTree.SignalName.PhysicsFrame);
                var distress=new TamagochiDistress();
                TamagochiPlayerThrow.Begin(state,true,true,distress,new TamagochiImpact());
                var velocity=new Vector3(5,4,0);
                int contact=0,landing=0;
                for(int tick=1;tick<=120;tick++)
                {
                    float priorY=velocity.Y;
                    bool landed=distress.ThrowStep(body,art,ref velocity,dt,false,state);
                    if(contact==0 && priorY<0 && velocity.Y>0)contact=tick;
                    if(landed){landing=tick;break;}
                }
                var result=new { contact,landing,seconds=landing==0 ? (float?)null : landing*dt,groundOffset=body.Position.Y };
                root.RemoveChild(body);
                body.QueueFree();
                return result;
            }
            var capsule=await Run(new CapsuleShape3D { Radius=.14f,Height=.41f },.235f);
            var sphere=await Run(new SphereShape3D { Radius=.17f },.18f);
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(savePath)!,$"expedition-throw-{seed}.json"),
                JsonSerializer.Serialize(new { seed,ticksPerSecond=60,capsule,sphere }));
        }
        finally { root.QueueFree(); }
    }
}

public partial class GardenGame
{
    // Unlike the manual simulation this branch never invokes Team.Step. Each
    // sample spans one actual physics frame of the normal game loop.
    private async Task MeasureLiveExpedition(ExpeditionTeam team)
    {
        const int ticks=1200;
        var member=team.Members.First(m=>m.Pet.Id=="main");
        var companion=team.Members.First(m=>m!=member);
        var swimmer=team.Members.First(m=>m!=member && m!=companion);
        var audit=new ExpeditionAuditProbe(team);
        team.Discoveries.Enabled=false;
        team.Command("Wait",player.Position);
        ulong start=Engine.GetPhysicsFrames();
        for(int tick=0;tick<ticks;tick++)
        {
            switch(tick)
            {
                case 60:
                    member.SetIntent(ExpeditionIntent.Observe,member.Body.Position,6,idea:true);
                    break;
                case 240:
                    PickUpCompanion(member);
                    break;
                case 360:
                    ReleaseCompanion(true);
                    break;
                case 480:
                    // Enter the existing lake immersed, so the normal water recovery branch runs.
                    var point=new Vector2(49,-47);
                    swimmer.SetIntent(ExpeditionIntent.Observe,swimmer.Body.Position,12);
                    swimmer.Body.Position=new(point.X,team.Navigation.Water.LevelAt(point)-.25f,point.Y);
                    swimmer.Body.ResetPhysicsInterpolation();
                    break;
                case 720:
                    if(!member.Held && !member.InFlight)
                        member.SetIntent(ExpeditionIntent.Sleep,member.Body.Position,10);
                    companion.Pet.State.CocoonSeconds=10;
                    break;
            }
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            audit.Sample(team,false);
        }
        audit.Write(savePath,-1,ticks/60f,team);
        GD.Print($"EXPEDITION_AUDIT_LIVE: {ticks} samples, {Engine.GetPhysicsFrames()-start} physics frames");
    }
}
