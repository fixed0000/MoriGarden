using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Mori.Tiny;

// One garden member in the 2D world, by its stable save ID ("main" or GardenEggState.Id).
// State is the shared PetState (null only for an unhatched egg). A member that can act has its own
// brain (behaviour, random source, timers, facing, path); eggs and cocoons stand still with their status.
public sealed class TinyTamagochiActor
{
    public string Id {get;}
    public PetState? State {get;}
    public string Color {get;}
    public TinyTamagochiBrain? Brain {get;internal set;}
    public string AreaId {get;internal set;}="garden";
    internal Vector2 RestingAt;
    public bool Alive=>Brain!=null;
    public Vector2 Position=>Brain?.Position ?? RestingAt;
    public string Name=>State?.Name ?? "Egg";
    public string Status=>State==null ? "Egg" : State.LifeStage;
    internal TinyTamagochiActor(string id,PetState? state,string color){Id=id;State=state;Color=color;}
}

// The answer to a player command: whether it happened and a short line for the interface.
public readonly record struct TinyCommandResult(bool Done,string Message)
{
    public static TinyCommandResult Ok(string message)=>new(true,message);
    public static TinyCommandResult No(string message)=>new(false,message);
}

// The 2D world's game rules and clock, without Godot. TinyGardenGame draws it and sends it the player's
// input and commands. It is the only place where PetState.Tick, age, the Tamagochi brains and the player advance.
// Every living garden member is updated once per step wherever it is; selecting a Tamagochi only chooses
// whom the player's actions are for.
public sealed class TinyGardenSimulation
{
    // Fixed simulation step. A frame never carries more than MaxFrameSeconds of game time,
    // so a stall (window dragged, debugger, slow phone) cannot fast-forward the Tamagochi's lives.
    public const float StepSeconds=1f/60,MaxFrameSeconds=.25f,PetCooldownSeconds=1f;
    // The player must stand this close, with nothing in between, to pet or feed a Tamagochi.
    public const float InteractRange=140;
    // ExpeditionRoster.Resolve takes at most three Tamagochi to an expedition region; the 2D world keeps it.
    public const int ExpeditionTeamLimit=3;
    public const float TravelSeconds=.6f;
    public static readonly string[] FeedableFruit={FruitKinds.Garden,FruitKinds.Blue,FruitKinds.Yellow,FruitKinds.Red,FruitKinds.Green,FruitKinds.Moonblossom};
    private readonly TinySaveSession session;
    private readonly TinyWorldRegistry world;
    private readonly Func<string,int> seedFor;
    private readonly List<TinyTamagochiActor> actors=new();
    private double pending;
    private float petCooldown,travelAge;
    private bool gateArmed=true,switched;
    public TinyPlayer Player {get;}=new();
    public string CurrentAreaId=>Player.AreaId;
    public TinyWorldRegistry World=>world;
    public IReadOnlyList<TinyTamagochiActor> Actors=>actors;
    public TinyTamagochiActor? Active {get;private set;}
    // Direction input for the player this step (keys or a stick), length up to 1.
    public Vector2 MoveInput {get;set;}
    // While paused no game time passes and no command changes the Tamagochi.
    public bool Paused {get;set;}
    public const string PausedText="The garden is paused.";
    public long Steps {get;private set;}
    public double SimulatedSeconds=>Steps*(double)StepSeconds;
    public int PetsGiven {get;private set;}
    public long TamagochiUpdates {get;private set;}
    // Travel through a gate: the route being taken, and how far the short fade has got (0..1).
    public WorldRoute? Travelling {get;private set;}
    public float TravelProgress=>Travelling==null ? 0 : Math.Clamp(travelAge/TravelSeconds,0,1);
    // Increases whenever the shown map changes (the scene then rebuilds the area).
    public int AreaVersion {get;private set;}
    public string? LastTravelProblem {get;private set;}
    public int Travels {get;private set;}

    public TinyGardenSimulation(TinySaveSession session,TinyWorldRegistry world,Func<string,int> seedFor)
    {
        this.session=session;this.world=world;this.seedFor=seedFor;
        if(session.Garden==null)return;
        var layout=session.Layout;
        foreach(var (id,tamagochi) in session.Residents)actors.Add(new TinyTamagochiActor(id,tamagochi,session.ColorOf(id)));
        foreach(var (id,_,color,state) in session.Resting)actors.Add(new TinyTamagochiActor(id,state,color));
        var progress=session.Garden.Expedition;
        // Player: saved map if it still exists and is open, else the garden.
        if(layout.Player is {} p && world.Has(p.AreaId) && world.IsOpen(p.AreaId,progress) && world.Navigation(p.AreaId).Clear(new(p.X,p.Y),TinyPlayer.Radius))Player.Place(p.AreaId,new(p.X,p.Y),Vector2.UnitY);
        else Player.Place("garden",world.Area("garden").DefaultSpawn,Vector2.UnitY);
        // Tamagochi: their saved map and spot; unknown or invalid places go to the garden. No Tamagochi is moved
        // between maps here except back to the garden when its saved map is closed or over the team limit.
        var taken=new List<Vector2>();
        foreach(var actor in actors)
        {
            string area="garden";Vector2? at=null;
            if(layout.Tamagochi.TryGetValue(actor.Id,out var place) && place.Valid)
            {
                var spot=place.Legacy ? world.Area("garden").LegacyToMap(new(place.X,place.Y)) : new Vector2(place.X,place.Y);
                bool allowed=world.Has(place.AreaId) && world.IsOpen(place.AreaId,progress) && (actor.State?.CanAct==true || place.AreaId=="garden")
                    && (!world.Catalog.IsExpedition(place.AreaId) || ExpeditionCount()<ExpeditionTeamLimit);
                if(allowed){area=place.AreaId;at=spot;}
            }
            actor.AreaId=area;var nav=world.Navigation(area);
            var position=at is {} wanted && nav.Clear(wanted) ? wanted : at is {} near ? nav.NearestClear(near,null,500) : FreeSlot(area,taken);
            taken.Add(position);
            if(actor.State is {CanAct:true})actor.Brain=new TinyTamagochiBrain(nav,position,seedFor(actor.Id));
            else actor.RestingAt=position;
        }
        string? selected=layout.SelectedId;
        Active=actors.FirstOrDefault(a=>a.Id==selected) ?? actors.FirstOrDefault(a=>a.Id=="main") ?? actors.FirstOrDefault();
    }
    private int ExpeditionCount(string? except=null)=>actors.Count(a=>a.Alive && a.Id!=except && world.Catalog.IsExpedition(a.AreaId));
    private Vector2 FreeSlot(string area,List<Vector2> taken)
    {
        var map=world.Area(area);var nav=world.Navigation(area);
        foreach(var slot in map.TamagochiSlots)if(taken.All(t=>Vector2.Distance(t,slot)>60) && nav.Clear(slot))return slot;
        var random=new Random(taken.Count+17);
        for(int i=0;i<60;i++)if(nav.RandomClear(random,map.DefaultSpawn,map.DefaultSpawn,500) is {} p && taken.All(t=>Vector2.Distance(t,p)>60))return p;
        return map.DefaultSpawn;
    }

    // Player commands change the shared Tamagochi only when the result can be saved (or in the
    // clearly labelled demo garden). A read-only window shows the garden but changes nothing.
    public string? ReadOnlyReason=>session.Garden==null ? session.Problem ?? "No garden is open." : session.Writable || session.Demo ? null : session.Status;
    // Living Tamagochi by stable ID (TinySaveSession.Residents skips duplicates).
    public IReadOnlyList<(string Id,PetState Tamagochi)> Roster=>session.Residents;
    public TinyTamagochiActor? Find(string id)=>actors.FirstOrDefault(a=>a.Id==id);
    public IEnumerable<TinyTamagochiActor> InArea(string areaId)=>actors.Where(a=>a.AreaId==areaId);
    public TinyNavigationMap Navigation(string areaId)=>world.Navigation(areaId);

    // ---- Clock ----
    public int Advance(float frameSeconds)
    {
        if(Paused || !float.IsFinite(frameSeconds) || frameSeconds<=0){if(Paused)pending=0;return 0;}
        pending+=Math.Min(frameSeconds,MaxFrameSeconds);int ran=0;
        while(pending>=StepSeconds-1e-6){pending-=StepSeconds;Step();ran++;}
        if(pending<0)pending=0;
        return ran;
    }
    private void Step()
    {
        const float dt=StepSeconds;
        Steps++;petCooldown=Math.Max(0,petCooldown-dt);
        if(Travelling!=null)StepTravel(dt);else{Player.Step(world.Navigation(CurrentAreaId),MoveInput,dt);DetectGate();}
        // Every living member, wherever it is: shared needs and life rules, age, then its own 2D behaviour.
        foreach(var actor in actors)
        {
            if(actor.Brain is not {} brain || actor.State is not {} state)continue;
            if(state.CanAct){state.Tick(dt,brain.Sleeping);state.AgeSeconds+=dt;TamagochiUpdates++;}
            brain.Update(dt,state);
            if(brain.TakeReturnedFruit() is {} kind)session.Garden!.AddFruit(kind,1);
        }
        KeepApart(dt);
        session.Unsaved=true;
    }

    // ---- Several Tamagochi in one map: wait, then go round; overlapping idle Tamagochi drift apart ----
    private void KeepApart(float dt)
    {
        const float personal=TinyAreas.ActorRadius*2+6;
        foreach(var group in actors.Where(a=>a.Alive).GroupBy(a=>a.AreaId))
        {
            var list=group.ToList();if(list.Count<2)continue;
            foreach(var a in list)
            {
                var brain=a.Brain!;
                var near=list.Where(b=>b!=a && Vector2.Distance(b.Position,a.Position)<personal).ToList();
                if(near.Count==0)continue;
                if(brain.Walking)
                {
                    var step=brain.NextWaypoint-a.Position;if(step.LengthSquared()<1)continue;var dir=Vector2.Normalize(step);
                    bool InFront(TinyTamagochiActor b)=>Vector2.Dot(dir,Vector2.Normalize(b.Position-a.Position+new Vector2(1e-3f)))>.3f;
                    var blocking=near.Where(InFront).ToList();if(blocking.Count==0)continue;
                    var circles=blocking.Select(b=>new TinyCircle(b.Position,TinyAreas.ActorRadius+2)).ToList();
                    // Head-on with another walker: the one later by ID steps round at once, the other waits.
                    bool headOn=blocking.Any(b=>b.Brain!.Walking && Vector2.Dot(Vector2.Normalize(b.Brain.NextWaypoint-b.Position+new Vector2(1e-3f)),-dir)>.3f && string.CompareOrdinal(a.Id,b.Id)>0);
                    if(headOn && brain.CanReplan){brain.Detour(circles);continue;}
                    brain.Hold(.25f);
                    if(brain.HoldTime>1f)brain.Detour(circles);
                }
                else foreach(var b in near)
                {
                    var away=a.Position-b.Position;if(away.LengthSquared()<1e-4f)away=new Vector2(string.CompareOrdinal(a.Id,b.Id)<0 ? -1 : 1,0);
                    brain.Nudge(Vector2.Normalize(away)*30*dt);
                }
            }
        }
    }

    // ---- Travel between maps: only through a gate of a WorldCatalog route whose destination is open ----
    private void DetectGate()
    {
        var area=world.Area(CurrentAreaId);TinyGate? inside=null;
        foreach(var gate in area.Gates)if(Vector2.Distance(Player.Position,gate.At)<gate.Radius){inside=gate;break;}
        if(inside==null){gateArmed=true;return;}
        if(!gateArmed)return;
        gateArmed=false;
        if(world.TravelProblem(inside.RouteId,CurrentAreaId,session.Garden?.Expedition ?? new()) is {} problem){LastTravelProblem=problem;return;}
        LastTravelProblem=null;Travelling=world.Route(inside.RouteId);travelAge=0;switched=false;Player.StopPath();
    }
    private void StepTravel(float dt)
    {
        travelAge+=dt;
        if(!switched && travelAge>=TravelSeconds/2)
        {
            var route=Travelling!;RememberPositions();
            var arrival=world.Area(route.To).Arrival(route.Id)!;
            Player.Place(route.To,arrival.Spawn,arrival.Facing);session.Layout.CurrentAreaId=route.To;
            switched=true;AreaVersion++;Travels++;gateArmed=false;
        }
        if(travelAge>=TravelSeconds){Travelling=null;travelAge=0;}
    }

    // ---- Commands ----
    public TinyCommandResult Select(string id)
    {
        if(session.Garden==null)return TinyCommandResult.No(session.Problem ?? "No garden is open.");
        if(Paused)return TinyCommandResult.No(PausedText);
        var actor=Find(id);if(actor==null)return TinyCommandResult.No("That Tamagochi cannot be found in this garden.");
        Active=actor;session.Layout.SelectedId=id;
        return TinyCommandResult.Ok(actor.AreaId==CurrentAreaId ? actor.Name : $"{actor.Name} is in {world.Title(actor.AreaId)}.");
    }
    public TinyCommandResult SelectNext()
    {
        if(actors.Count<2 || Active==null)return TinyCommandResult.No("There is no other Tamagochi here.");
        int index=actors.IndexOf(Active);return Select(actors[(index+1)%actors.Count].Id);
    }
    // Who the player can reach: same map, close enough and nothing (wall, water, trunk) in between.
    public string? ReachProblem(TinyTamagochiActor? tamagochi)
    {
        if(tamagochi==null)return "No Tamagochi selected.";
        if(tamagochi.AreaId!=CurrentAreaId)return $"{tamagochi.Name} is in {world.Title(tamagochi.AreaId)}.";
        if(Travelling!=null)return "You are on the way.";
        if(Vector2.Distance(tamagochi.Position,Player.Position)>InteractRange)return $"Walk closer to {tamagochi.Name}.";
        if(!world.Navigation(CurrentAreaId).SegmentClear(Player.Position,tamagochi.Position,4))return $"{tamagochi.Name} is on the other side.";
        return null;
    }
    // Petting: PetState.Pet once per accepted command, then a short cooldown.
    public TinyCommandResult Pet()
    {
        if(Active is not {} tamagochi)return TinyCommandResult.No("No Tamagochi here.");
        if(ReadOnlyReason is {} locked)return TinyCommandResult.No(locked);
        if(Paused)return TinyCommandResult.No(PausedText);
        if(tamagochi.Brain is not {} brain || tamagochi.State is not {} state)return TinyCommandResult.No($"This {tamagochi.Status.ToLowerInvariant()} rests quietly.");
        if(ReachProblem(tamagochi) is {} far)return TinyCommandResult.No(far);
        if(petCooldown>0)return TinyCommandResult.No("");
        if(!brain.CanBePetted)return TinyCommandResult.No(brain.Sleeping || brain.Action==TinyAction.Sleep ? $"{state.Name} is asleep." : $"{state.Name} is busy eating.");
        if(!state.CanAct)return TinyCommandResult.No($"{state.Name} cannot be petted now.");
        state.Pet();brain.ReactHappy();PetsGiven++;petCooldown=PetCooldownSeconds;session.Unsaved=true;
        return TinyCommandResult.Ok($"{state.Name} loves that!");
    }
    public string? FeedProblem(string? kind=null)
    {
        if(Active is not {} tamagochi || session.Garden==null)return "No Tamagochi here.";
        if(ReadOnlyReason is {} locked)return locked;
        if(Paused)return PausedText;
        if(tamagochi.Brain is not {} brain || tamagochi.State is not {} state)return $"This {tamagochi.Status.ToLowerInvariant()} cannot eat.";
        if(ReachProblem(tamagochi) is {} far)return far;
        if(!state.CanAct)return "This Tamagochi cannot eat now.";
        if(brain.FruitKind!=null)return $"{state.Name} is already eating.";
        if(brain.Sleeping || brain.Action==TinyAction.Sleep)return $"{state.Name} is asleep.";
        if(state.Fullness>=96)return $"{state.Name} is full.";
        if(kind==null ? FeedableFruit.All(k=>session.Garden.FruitCount(k)<=0) : !FeedableFruit.Contains(kind) || session.Garden.FruitCount(kind)<=0)return "No fruit in the bag.";
        return null;
    }
    // Offer Fruit: exactly one fruit leaves the shared bag and is put down on open ground the Tamagochi can
    // reach (between the Tamagochi and the player). If no such place exists the fruit stays in the bag.
    public TinyCommandResult OfferFruit(string kind)
    {
        if(FeedProblem(kind) is {} problem)return TinyCommandResult.No(problem);
        var garden=session.Garden!;var tamagochi=Active!;var brain=tamagochi.Brain!;int before=garden.FruitCount(kind);
        garden.AddFruit(kind,-1);
        if(garden.FruitCount(kind)!=before-1){garden.AddFruit(kind,before-garden.FruitCount(kind));return TinyCommandResult.No("The bag could not be updated.");}
        var toward=Player.Position-tamagochi.Position;var wish=tamagochi.Position+(toward.LengthSquared()>1 ? Vector2.Normalize(toward)*46 : new Vector2(brain.FacingLeft ? -46 : 46,10));
        if(!brain.OfferFruit(kind,wish)){garden.AddFruit(kind,1);return TinyCommandResult.No($"There is no place {tamagochi.Name} can reach for the fruit.");}
        session.Unsaved=true;
        return TinyCommandResult.Ok($"You offered {kind.ToLowerInvariant()}.");
    }
    // Call the selected Tamagochi to the player's map (the only way a Tamagochi changes maps). The map must be
    // open, the Tamagochi free (not eating or asleep), and expedition maps keep the three-Tamagochi team limit.
    public TinyCommandResult CallHere()
    {
        if(Active is not {} tamagochi)return TinyCommandResult.No("No Tamagochi selected.");
        if(ReadOnlyReason is {} locked)return TinyCommandResult.No(locked);
        if(Paused)return TinyCommandResult.No(PausedText);
        if(tamagochi.Brain is not {} brain || tamagochi.State is not {} state)return TinyCommandResult.No($"An {tamagochi.Status.ToLowerInvariant()} stays in the garden.");
        if(tamagochi.AreaId==CurrentAreaId)return TinyCommandResult.No($"{state.Name} is already here.");
        if(Travelling!=null)return TinyCommandResult.No("You are on the way.");
        if(brain.Busy)return TinyCommandResult.No($"{state.Name} is eating. Try again after the meal.");
        if(brain.Action==TinyAction.Sleep)return TinyCommandResult.No($"{state.Name} is asleep in {world.Title(tamagochi.AreaId)}.");
        if(!world.IsOpen(CurrentAreaId,session.Garden!.Expedition))return TinyCommandResult.No(world.Title(CurrentAreaId)+" is not open.");
        if(world.Catalog.IsExpedition(CurrentAreaId) && ExpeditionCount(tamagochi.Id)>=ExpeditionTeamLimit)
            return TinyCommandResult.No($"An expedition team has at most {ExpeditionTeamLimit} Tamagochi.");
        var nav=world.Navigation(CurrentAreaId);
        var spot=nav.NearestClear(Player.Position+new Vector2(Player.FacingLeft ? -60 : 60,30),Player.Position,300);
        string from=tamagochi.AreaId;tamagochi.AreaId=CurrentAreaId;brain.MoveTo(nav,spot);
        if(brain.TakeReturnedFruit() is {} kind)session.Garden.AddFruit(kind,1);
        session.Unsaved=true;
        return TinyCommandResult.Ok($"{state.Name} came from {world.Title(from)}.");
    }
    // 2D places are kept in the session's tiny-layout.json, never in PetState.
    public void RememberPositions()
    {
        var layout=session.Layout;layout.CurrentAreaId=CurrentAreaId;layout.SelectedId=Active?.Id;
        layout.Player=new TinyPlace{AreaId=Player.AreaId,X=Player.Position.X,Y=Player.Position.Y};
        foreach(var actor in actors)layout.Tamagochi[actor.Id]=new TinyPlace{AreaId=actor.AreaId,X=actor.Position.X,Y=actor.Position.Y};
    }
    public TinyCommandResult Save()
    {
        try{RememberPositions();session.Save();return TinyCommandResult.Ok("Saved: "+session.WorkingPath);}
        catch(Exception error) when(error is InvalidOperationException or System.IO.IOException or UnauthorizedAccessException or ArgumentException){return TinyCommandResult.No("Not saved: "+error.Message);}
    }
}
