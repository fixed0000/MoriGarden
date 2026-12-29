using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// Over the bridge or the stones: the route graph leads the companion to one bank, this carries it to the other. Every
// step and jump is made by its own body, so it can also fall in; then the ordinary rescue from the water takes over.
internal sealed partial class ExpeditionCompanion
{
    private enum CrossingStage { Ponder,Go,Air,Rejoice }
    private sealed class CrossingTrip
    {
        internal required ExpeditionCrossing Way;
        internal required IReadOnlyList<CrossingLeg> Legs;
        internal bool Eastward,First,Jumped,Timid;
        internal int Leg;
        internal float Lane,Time,Total,Stall,Best=float.MaxValue;
        internal CrossingStage Stage=CrossingStage.Go;
        internal (TamagochiFindGesture Gesture,float Seconds)[] Show=Array.Empty<(TamagochiFindGesture,float)>();
        internal readonly HashSet<int> Pondered=new();
    }
    private CrossingTrip? crossing;
    internal bool Crossing=>crossing!=null;
    internal string CrossingDebug=>crossing is {} c ? $"{c.Way.Name} {(c.Eastward ? "east" : "west")} leg {c.Leg}/{c.Legs.Count} {c.Stage} {c.Time:0.0}s stall {c.Stall:0.0} at {Body.Position}" : "none";
    internal int CrossingsMade { get; private set; }
    internal int CrossingFalls { get; private set; }

    // How a companion feels about using a structure: null when it cannot, otherwise how much longer the way seems to it.
    internal float? CrossingCost(ExpeditionCrossing way,string area)
    {
        if(dryOnly || stayAway>0 && !AnsweringCall || TamagochiWalkingPace.Crawls(Pet.State.Run) || Pet.State.Energy<8)return null;
        var temper=TamagochiConflictPolicy.Temper(Pet.State);
        // Who has been over it before does not run round the river the next time.
        if(KnowsCrossing(way) && Pet.State.History.ObjectBias(way.Id,area)>=0)return .9f;
        float cost=1+1.1f*temper.Timid-1.6f*Mathf.Min(0,Pet.State.History.ObjectBias(way.Id,area));
        return Mathf.Clamp(cost*(way.HopImpulse<5 ? 1.25f : 1),.9f,4);
    }
    private bool KnowsCrossing(ExpeditionCrossing way)=>Pet.State.History.Events.Any(e=>e.Source==way.Id && e.Valence>0);

    private bool BeginCrossing(ExpeditionCrossing way,bool eastward,int leg=0)
    {
        if(crossing!=null || Held || InFlight || motion.Airborne)return false;
        var temper=TamagochiConflictPolicy.Temper(Pet.State);
        crossing=new(){Way=way,Eastward=eastward,Legs=way.Way(eastward),Leg=leg,First=!KnowsCrossing(way),Timid=temper.Timid>.45f,
            // Side by side on the wide deck, in single file over the stones.
            Lane=way.HalfWidth>1 ? (TamagochiCreativeSkills.Individual(Pet.Id,"lane")-.5f)*1.1f : 0};
        ResetGroundRoute("on the "+way.Name);
        return true;
    }
    private void StopCrossing()
    {
        if(crossing is not {} c)return;
        crossing=null;ImportedTamagochi.EndFindPose(Art,c);Orb?.SetIdea(this,null,false);
    }
    // Set down or left standing on the structure: walk off it, towards the goal if there is one.
    private void LeaveStructure(ExpeditionNavigation nav)
    {
        if(crossing!=null || motion.Airborne || nav.CrossingUnder(Body.Position,TamagochiBody.FeetY(Body)) is not {} way)return;
        int leg=way.LegUnder(Body.Position);if(leg<0)return;
        var target=Flat(Goal,Body.Position)>1.2f ? Goal : Body.Position;
        bool east=Flat(way.East,target)<Flat(way.West,target);
        BeginCrossing(way,east,east ? leg : way.Legs.Count-1-leg);
    }
    private static Vector3 Beside(CrossingLeg leg,Vector3 at,float lane)
    {
        var along=leg.To-leg.From;along.Y=0;var side=along.Normalized().Cross(Vector3.Up);
        return at+side*lane;
    }

    private bool StepCrossing(float dt,ExpeditionNavigation nav,ExpeditionTeam? team)
    {
        if(crossing is not {} trip){LeaveStructure(nav);if((trip=crossing!)==null)return false;}
        var state=Pet.State;trip.Time+=dt;trip.Total+=dt;
        if(trip.Stage is CrossingStage.Ponder or CrossingStage.Rejoice)
        {
            var (gesture,seconds)=trip.Show[0];
            Move(Vector3.Zero,state,false,false,dt);
            Face(trip.Legs[Math.Min(trip.Leg,trip.Legs.Count-1)].To,dt*2.4f);
            ImportedTamagochi.FindPose(Art,trip,gesture,trip.Time,seconds,Action);
            if(ImportedTamagochi.FindSound(gesture,trip.Time-dt,trip.Time) is {} cue)TamagochiSounds.Play(Art,cue);
            if(trip.Time<seconds)return true;
            trip.Time=0;trip.Show=trip.Show[1..];
            if(trip.Show.Length>0)return true;
            ImportedTamagochi.EndFindPose(Art,trip);
            if(trip.Stage==CrossingStage.Rejoice){StopCrossing();return true;}
            trip.Stage=CrossingStage.Go;return true;
        }
        if(trip.Leg>=trip.Legs.Count){Arrive(trip,nav,team);return true;}
        var leg=trip.Legs[trip.Leg];
        if(trip.Stage==CrossingStage.Air)
        {
            Move(Vector3.Zero,state,false,false,dt);
            ImportedTamagochi.MovePose(Art,phase,false,false,false,false,motion.Airborne,false);
            if(motion.Airborne)return true;
            TamagochiSounds.Play(Art,"stomp");
            // Down again: on the far side, or it has to try once more from where it stands.
            trip.Jumped=true;trip.Stage=CrossingStage.Go;trip.Time=trip.Stall=0;trip.Best=float.MaxValue;
            trip.Leg=Flat(Body.Position,leg.To)<Flat(Body.Position,leg.From) ? trip.Leg+1 : trip.Leg;
            return true;
        }
        if(leg.Jump)
        {
            var from=Beside(leg,leg.From,trip.Lane);
            if(Flat(Body.Position,from)>.13f && trip.Time<2.5f){WalkCrossing(from,dt,false);return true;}
            if(trip.Pondered.Add(trip.Leg) && Thoughts(trip) is {Length:>0} thoughts)
            {
                trip.Show=thoughts;trip.Stage=CrossingStage.Ponder;trip.Time=0;
                if(trip.Timid)Orb?.SetIdea(this,"spring",false);
                return true;
            }
            // One after another on the stones: wait until the next place is free.
            if(trip.Lane==0 && team!=null && trip.Way.HalfWidth<1 && trip.Time<6 && trip.Leg<trip.Legs.Count-2 &&
                team.Members.Any(m=>m!=this && m.crossing is {} other && other.Way==trip.Way && Flat(m.Body.Position,leg.To)<.75f))
            {
                WalkCrossing(Body.Position,dt,false);Face(leg.To,dt*3);return true;
            }
            Orb?.SetIdea(this,null,false);
            var to=Beside(leg,leg.To,trip.Lane);
            if(!motion.LaunchHop(Body,to,trip.Way.HopImpulse,dt)){WalkCrossing(from,dt,false);if(trip.Time>6)GiveUp(trip,nav);return true;}
            var ahead=to-Body.Position;Body.Rotation=new(0,Mathf.Atan2(ahead.X,ahead.Z),0);
            trip.Stage=CrossingStage.Air;trip.Time=0;return true;
        }
        var goal=Beside(leg,leg.To,trip.Leg==trip.Legs.Count-1 ? trip.Lane*.5f : trip.Lane);
        float left=Flat(Body.Position,goal);
        if(left<.20f){trip.Leg++;trip.Time=trip.Stall=0;trip.Best=float.MaxValue;return true;}
        if(left<trip.Best-.02f){trip.Best=left;trip.Stall=0;}else trip.Stall+=dt;
        if(trip.Stall>5){GiveUp(trip,nav);return true;}
        WalkCrossing(goal,dt,!trip.Timid && trip.Total<60 && left>1.5f && Intent==ExpeditionIntent.Follow);
        return true;
    }
    private void WalkCrossing(Vector3 to,float dt,bool running)
    {
        var toward=to-Body.Position;toward.Y=0;
        bool moving=Move(toward,Pet.State,running,false,dt);
        phase+=motion.GroundSpeed*dt*5.4f;
        ImportedTamagochi.MovePose(Art,phase,moving,false,false,motion.Sprinting,motion.Airborne,false);
    }
    // Before the first jump a Pet looks down; how long it takes to dare depends on its character and on what it knows.
    private static (TamagochiFindGesture,float)[] Thoughts(CrossingTrip trip)
    {
        if(trip.Jumped)return Array.Empty<(TamagochiFindGesture,float)>();
        if(trip.Timid)return trip.First ? new[]{(TamagochiFindGesture.Peek,1.8f),(TamagochiFindGesture.Cower,2.3f),(TamagochiFindGesture.Peek,1f)} : new[]{(TamagochiFindGesture.Peek,1.5f)};
        return trip.First ? new[]{(TamagochiFindGesture.Peek,1.3f)} : Array.Empty<(TamagochiFindGesture,float)>();
    }
    private void Arrive(CrossingTrip trip,ExpeditionNavigation nav,ExpeditionTeam? team)
    {
        bool whole=trip.Jumped;
        if(!whole){StopCrossing();return;}
        CrossingsMade++;Pet.State.EnjoyPlay(8,"crossing");
        if(team!=null){team.Discoveries.Mark(this,trip.Way.HopImpulse<5 ? "stones" : "bridge");if(trip.Timid && trip.First)team.Discoveries.Mark(this,"dared");}
        string how=trip.Way.HopImpulse<5 ? $"Hopped across the river on the {trip.Way.Name}." : trip.Timid ? $"Was scared, but jumped over the gap in the {trip.Way.Name}." : $"Jumped over the gap in the {trip.Way.Name}.";
        if(Pet.State.History.Record(TamagochiMemoryKind.IndependentStudy,trip.Way.Id,nav.Area,how,trip.Timid ? .75f : .6f,.6f,place:new(Body.Position.X,Body.Position.Y,Body.Position.Z)))
            Pet.State.ObserveEvent(TamagochiStateEvent.DiscoveryFinished,trip.Way.Id);
        team?.Discoveries.Tell(Pet.State.Name+" · "+char.ToUpperInvariant(trip.Way.Name[0])+trip.Way.Name[1..]+": "+(trip.First ? trip.Timid ? "Dared to jump!" : "Made it across!" : "Across again"),trip.First ? TamagochiFindFeeling.Proud : TamagochiFindFeeling.Likes);
        if(!trip.First && !trip.Timid){StopCrossing();return;}
        Orb?.SetIdea(this,"!",true);
        trip.Show=new[]{(trip.First ? TamagochiFindGesture.Cheer : TamagochiFindGesture.Smile,1.7f)};trip.Stage=CrossingStage.Rejoice;trip.Time=0;
    }
    private void FellIn(CrossingTrip trip,ExpeditionNavigation nav)
    {
        CrossingFalls++;StopCrossing();
        Pet.State.ObserveEvent(TamagochiStateEvent.Frightened,trip.Way.Id);
        Pet.State.History.Record(TamagochiMemoryKind.Unpleasant,trip.Way.Id,nav.Area,$"Fell into the river from the {trip.Way.Name}.",-.5f,.55f,place:new(Body.Position.X,Body.Position.Y,Body.Position.Z));
    }
    private void GiveUp(CrossingTrip trip,ExpeditionNavigation nav)
    {
        // Something stands in the way: back to the ordinary routes from the nearer bank.
        StopCrossing();
        var bank=nav.Nearest(Flat(Body.Position,trip.Way.West)<Flat(Body.Position,trip.Way.East) ? trip.Way.West : trip.Way.East);
        Body.Position=bank;Body.ResetPhysicsInterpolation();motion.Reset();Recoveries++;
    }
}
