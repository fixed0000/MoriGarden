using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// Technical scene with its own physics surface. No GardenGame or save service.
public partial class TamagochiAutonomyFixture : Node3D
{
    public override async void _Ready()
    {
        ExpeditionTeam? team=null;
        try
        {
            var floor=new StaticBody3D { Position=new(0,-.5f,0),CollisionLayer=1 };
            floor.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(24,1,24) } });
            AddChild(floor);
            var camera=new Camera3D { Position=new(0,5,8),RotationDegrees=new(-29,0,0) };
            AddChild(camera);
            var player=new Node3D { Position=new(0,.02f,3) };
            AddChild(player);
            var item=new DiscoveryInterest
            {
                Position=new(2,.02f,-1),
                Definition=new("fixture-stone",DiscoveryKind.Stone,new(2,.02f,-1),2,1,
                    DiscoveryReaction.Watch | DiscoveryReaction.Inspect,AreaId:"fixture")
            };
            AddChild(item);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);

            var dry=new NaturalWaterBody("dry",new(-12,-12,24,24),-2,(_,_)=>0);
            var nav=new ExpeditionNavigation(this,"fixture",dry.Bounds,dry,(_,_)=>0);
            var pet=new PetState { IsEgg=false,Run=320,Energy=80,Fullness=80,Bond=90 };
            pet.GardenEggs.Add(new() { Id="fixture-peer",Hatched=true,Color="White",Tamagochi=new PetState { IsEgg=false,Run=320,Energy=80,Fullness=80,Bond=90 } });
            pet.Expedition.LastTeamIds=new(){"main","fixture-peer"};
            team=new(this,pet,player.Position,nav);
            team.Discoveries.AutoScan=false;team.Plays=false;
            var first=team.Members[0];
            await Frames(360);
            Require(team.Members.Count==2 && team.Members.All(m=>m.ActionsStarted>0 && m.Pet.State.Physiology.Steps==360),"autonomous decisions and one physiology step per frame");

            first.Body.Position=nav.Nearest(new(-4,0,-4));
            var start=first.Body.Position;
            team.Command("Call",player.Position);
            await Frames(240);
            Require(first.Body.Position.DistanceTo(start)>1 && first.Body.Position.DistanceTo(player.Position)<start.DistanceTo(player.Position),"player call and ground route");

            team.Hold(first);
            await Frames(3);
            Require(first.Held && first.Action==null,"pickup interrupted the action");
            first.EndHeld(nav.Nearest(new(-.5f,0,-.5f)));
            await Frames(75);
            Require(!first.Held && !first.Pet.State.Carry.Recovering,"set-down recovery completed");

            first.Pet.State.Energy=10;
            first.SetIntent(ExpeditionIntent.Sleep,first.Body.Position,20);
            await Frames(240);
            Require(first.Sleeping && first.Pet.State.Energy>10,"rest on the floor without a bed");

            first.SetIntent(ExpeditionIntent.Observe,first.Body.Position,90);
            await Frames(120);
            first.Pet.State.Energy=5;
            await Frames(1);
            Require(TamagochiDecisionEngine.CriticalNeed(first.Pet.State),"critical-fatigue input is active");
            var previousAction=first.Action;
            Require(!team.Discoveries.Start(first,item,new(DiscoveryChoice.Approach,0,false,false),true) &&
                ReferenceEquals(previousAction,first.Action) && team.Discoveries.Reservations.Count==0,
                "critical fatigue refuses a study before acquiring its action and reservation");
            first.Pet.State.Energy=80;
            await Frames(1);
            item.Available=false;
            Require(!team.Discoveries.Start(first,item,new(DiscoveryChoice.Approach,1,false,false),true) &&
                ReferenceEquals(previousAction,first.Action),"an unavailable object does not change the current action");
            item.Available=true;
            Require(team.Discoveries.Start(first,item,new(DiscoveryChoice.Approach,1,false,false),true),"available object uses the study session");
            var action=first.Action;
            for(int i=0;i<35 && team.Discoveries.HasSession(first);i++)await Frames(60);
            Require(action?.Outcome==TamagochiActionOutcome.Success && team.Discoveries.StudiesGranted==1 && team.Discoveries.Reservations.Count==0,
                $"one object result with resources released ({action?.Outcome}: {action?.EndReason}, {first.RouteDebug})");

            var observation=new DiscoveryPlan(DiscoveryChoice.Observe,1,false,false);
            Require(team.Discoveries.Start(first,item,observation,false,requested:true),"observation uses a lifecycle slot even without a spatial reservation");
            var staleCallback=first.Action!.CancelExecutor!;
            first.SetIntent(ExpeditionIntent.Investigate,first.Body.Position,20);
            var replacement=first.Action;
            await Frames(1);
            Require(!team.Discoveries.HasSession(first) && ReferenceEquals(replacement,first.Action),"stale observation stops without changing its replacement");
            first.SetIntent(ExpeditionIntent.Observe,first.Body.Position,20);
            Require(team.Discoveries.Start(first,item,observation,false,requested:true),"observation can start again");
            var current=first.Action;
            staleCallback(TamagochiActionOutcome.Cancelled,"old test callback");
            Require(team.Discoveries.HasSession(first) && ReferenceEquals(current,first.Action) && first.Lifecycle.Owns(current),
                "a stale callback cannot cancel a new observation");
            team.End("test finished");
            Require(team.Members.All(m=>m.Lifecycle.Current==null),"all actions released on exit");
            GD.Print("TAMAGOCHI_AUTONOMY_FIXTURE_OK");
            GetTree().Quit();

            async Task Frames(int count)
            {
                for(int i=0;i<count;i++)
                {
                    team.Step(1f/60,player.Position,camera);
                    if(i%12==0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                }
            }
        }
        catch(Exception error)
        {
            team?.End("test failed");
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private static void Require(bool condition,string detail)
    {
        if(!condition)throw new InvalidOperationException(detail);
        GD.Print($"TAMAGOCHI_AUTONOMY_FIXTURE: {detail}");
    }
}
