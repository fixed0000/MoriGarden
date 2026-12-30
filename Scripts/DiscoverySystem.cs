using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

internal readonly record struct DiscoveryEvent(double Time,string Pet,string Object,string Action);
internal sealed partial class DiscoverySystem
{
    private readonly DiscoveryIndicator indicator;
    internal void UpdateIndicator(float dt,Vector3 player,Camera3D camera,bool enabled)=>
        indicator.Update(dt,player,camera,enabled && Enabled,owner(),Perception,sessions.Values,
            PlayerInvitationsEnabled,DiscoveryLabel,CanInviteAt);

    internal DiscoveryPerception Perception { get; }
    internal DiscoveryReservations Reservations { get; }
    internal IReadOnlyCollection<DiscoverySession> Sessions=>sessions.Values;
    internal List<DiscoveryEvent> Events { get; }=new();
    internal List<object>? Trace { get; set; }
    private int droppedTraceRows;
    internal int DroppedTraceRows=>droppedTraceRows;
    internal bool Enabled { get; set; }=true;
    internal bool AutoScan { get; set; }=true;
    private readonly Func<PetState> owner;
    private readonly ExpeditionNavigation nav;
    private readonly IReadOnlyList<ExpeditionCompanion> team;
    private readonly Action<ExpeditionCompanion> resume;
    private readonly TamagochiSharedSessions? shared;
    internal int StudiesGranted { get; private set; }
    internal int StaleCompletions { get; private set; }
    internal int SharedStudies { get; private set; }
    private readonly Dictionary<string,DiscoverySession> sessions=new();
    private readonly Dictionary<string,double> scanAt=new(),deferred=new();
    private readonly Dictionary<(string,string),double> occluded=new();
    private double lastAttention=-1000,nextIndex;
    internal double Now=>owner().Expedition.ExplorationSeconds;
    private DiscoveryMemory Memory(ExpeditionCompanion pet)=>owner().Expedition.Memory(pet.Pet.Id);
    internal DiscoverySystem(Node3D world,Func<PetState> owner,ExpeditionNavigation nav,IReadOnlyList<ExpeditionCompanion> team,Action<ExpeditionCompanion> resume,
        TamagochiReservations? registry=null,TamagochiSharedSessions? shared=null)
    {
        this.owner=owner;this.nav=nav;this.team=team;this.resume=resume;this.shared=shared;Perception=new(world);indicator=new(world);
        Reservations=new(registry ?? (world.GetTree().CurrentScene as GardenGame)?.Reservations ?? new(),nav.Area);
    }
    private void Log(ExpeditionCompanion pet,DiscoveryInterest item,string action)
    {
        if(Events.Count>=128)Events.RemoveAt(0);Events.Add(new(Now,pet.Pet.Id,item.Definition.Id,action));
        if(Trace!=null)TraceStage(pet,item,action);
    }
    private void TraceStage(ExpeditionCompanion pet,DiscoveryInterest item,string phase,object? facts=null)
    {
        if(Trace is not {} trace)return;
        if(trace.Count>=8192){droppedTraceRows++;return;}
        trace.Add(new{time=Now,tamagochi=pet.Pet.Id,item=item.Definition.Id,kind=item.Definition.Kind.ToString(),phase,
            actionId=pet.Action?.Id,owner=pet.Action?.Owner,facts});
    }
    private string? DiscoveryLabel(DiscoveryInterest item)
    {
        var live=sessions.Values.FirstOrDefault(s=>s.Item==item);
        return live!=null ? DiscoveryPresentation.Label(live) : PlayerInvitationLabel(item);
    }
    internal void BeginFrame(float dt,Vector3 player)
    {
        if(!Enabled)return;
        owner().Expedition.ExplorationSeconds+=dt;
        if(Now>=nextIndex){Perception.Reindex();nextIndex=Now+2;}
        foreach(var bush in Bushes)bush.Grow(dt);
        foreach(var fire in Fires)fire.Tend(dt,owner(),owner().Expedition.Memory,Tell);
        AdvancePlayerInvitation(player);
        // These participants will exit the executor before the object-action phase.
        foreach(var session in sessions.Values.Where(s=>!s.Pet.Pet.State.CanAct || s.Pet.Held || s.Pet.InFlight).ToArray())
            Cancel(session.Pet,"priority",false);
    }

    internal void StepMember(ExpeditionCompanion pet,int index,float dt,Vector3 player,bool mayChoose,Vector3? waitAnchor)
    {
        if(!Enabled)return;
        string id=pet.Pet.Id;
        if(sessions.TryGetValue(id,out var session))
        {
            if(!pet.Lifecycle.Owns(session.Action)) { Cancel(pet,"action replaced",false);return; }
            if(pet.Intent!=ExpeditionIntent.Investigate || !pet.Pet.State.CanAct) { Cancel(pet,"priority",false);return; }
            if(session.Phase is DiscoveryPhase.Notice or DiscoveryPhase.Near or DiscoveryPhase.Think && Pressed(pet.Pet.State,session.Item))
            { Cancel(pet,"Critical physiological need");return; }
            if(!GodotObject.IsInstanceValid(session.Item) || !session.Item.Usable(owner()) ||
                session.Reservation is {} lease && !Reservations.HeldBy(lease,session.Action)) { Cancel(pet,"unavailable");return; }
            if(pet.Pet.State.Energy<15 || ExpeditionCompanion.Flat(pet.Body.Position,player)>19 || session.Age>110)
            { Cancel(pet,pet.Pet.State.Energy<15 ? "tired" : "group left");return; }
            var phase=session.Phase;
            bool done=session.Advance(dt,player,this);
            if(Trace!=null && phase!=session.Phase)
                TraceStage(pet,session.Item,session.Phase.ToString(),new{route=pet.RouteDebug,reserved=session.Reservation!=null});
            if(done)Finish(session);
        }
        if(!mayChoose || !AutoScan)return;
        if(Forage(pet,index,player,waitAnchor) || Gather(pet,index,player))return;
        if(!scanAt.ContainsKey(id)){scanAt[id]=Now+.65+index*.37;return;}
        if(Now<scanAt[id] || Now<deferred.GetValueOrDefault(id))return;
        scanAt[id]=Now+1.1+index*.17;
        if(sessions.ContainsKey(id) || pet.Busy || pet.FollowingOrder || !pet.ReadyForDiscovery ||
            pet.Pet.State.Energy<20 || pet.Intent==ExpeditionIntent.Follow && ExpeditionCompanion.Flat(pet.Body.Position,player)>9 ||
            Now-Memory(pet).LastFinished<24)return;
        Scan(pet,waitAnchor,pet.Intent==ExpeditionIntent.Follow ? player : null);
    }
    // A critical need keeps a Pet away from everything except what eases it.
    private static bool Pressed(PetState pet,DiscoveryInterest item)=>pet.Needs.Evaluate().Priorities.Any(p=>
        p.Level==NeedUrgency.Critical && p.Need is TamagochiNeed.Hunger or TamagochiNeed.Fatigue && item.Interaction?.Eases(p.Need)!=true);
    private readonly Dictionary<string,double> forageAt=new();
    private BerryBush[]? bushes;
    internal BerryBush[] Bushes=>bushes??=Perception.Interests.Select(i=>i.Interaction).OfType<BerryBush>().ToArray();
    internal const float HungryBelow=55;
    // Hunger looks for food before curiosity looks for anything: the hungrier, the sooner and the further.
    private bool Forage(ExpeditionCompanion pet,int index,Vector3 player,Vector3? waitAnchor)
    {
        string id=pet.Pet.Id;var state=pet.Pet.State;
        if(state.Fullness>=HungryBelow || sessions.ContainsKey(id) || Now<forageAt.GetValueOrDefault(id))return false;
        forageAt[id]=Now+1.6+index*.3;
        if(pet.Busy || pet.FollowingOrder || !pet.ReadyForDiscovery || state.Energy<15)return false;
        bool starving=state.Fullness<=25;
        if(!starving && pet.Random.NextDouble()>.12+(HungryBelow-state.Fullness)/60)return false;
        foreach(var item in Perception.Nearby(pet.Body.Position,starving ? 15 : 9).Where(i=>i.Interaction is BerryBush {Berries:>=BerryBush.Handful} && i.Usable(owner()) && i!=playerInvitation?.Item && i!=playerStudy?.Item &&
            ExpeditionCompanion.Flat(i.GlobalPosition,player)<16 && (waitAnchor==null || ExpeditionCompanion.Flat(waitAnchor.Value,i.GlobalPosition)<6))
            .OrderBy(i=>ExpeditionCompanion.Flat(i.GlobalPosition,pet.Body.Position)).Take(2))
        {
            if(Pressed(state,item))continue;
            var thought=TamagochiDecisionEngine.Deliberate(state,new("Forage","Hunger",.1f,.8f,0,.1f,.03f,1));
            var plan=new DiscoveryPlan(DiscoveryChoice.Approach,thought,false,state.Sociability>20)
                { Decision=new("Expedition / Hunger",new(new("Forage",item.Definition.Id,TamagochiFeasibility.Routine,"Berries within reach",20),starving ? "Critical hunger: goes to the berries" : "Hungry: goes to the berries"),Array.Empty<TamagochiOptionScore>(),thought,Status:"Committed") };
            if(!Start(pet,item,plan,false,forage:true))continue;
            state.ExpeditionDecision=plan.Decision;forageAt[id]=Now+25;return true;
        }
        return false;
    }
    private Campfire[]? fires;
    internal Campfire[] Fires=>fires??=Perception.Interests.Select(i=>i.Interaction).OfType<Campfire>().ToArray();
    private readonly Dictionary<string,double> gatherAt=new();
    // A burning fire calls everybody near it: the sociable and the tired at once, the loners after a while.
    private bool Gather(ExpeditionCompanion pet,int index,Vector3 player)
    {
        string id=pet.Pet.Id;var state=pet.Pet.State;
        if(sessions.ContainsKey(id) || Now<gatherAt.GetValueOrDefault(id))return false;
        gatherAt[id]=Now+1.3+index*.4;
        if(Fires.FirstOrDefault(f=>f.Lit && f.Left>20 && ExpeditionCompanion.Flat(f.GlobalPosition,player)<12 && ExpeditionCompanion.Flat(f.GlobalPosition,pet.Body.Position)<16) is not {} fire || fire.Tired(id) ||
            pet.Busy || pet.FollowingOrder || !pet.ReadyForDiscovery || state.Energy<15 || Pressed(state,fire.Interest))return false;
        var t=TamagochiPersonalityActivityWeights.Normalize(state.Personality);
        if(pet.Random.NextDouble()>Math.Clamp(.42+.16*t.Chatty-.22*t.Solitude-.12*t.Energetic+(60-state.Energy)*.006+.22*MeadowNight.Dark,.08,.9))return false;
        return SitByFire(pet,fire);
    }
    // Sits down by a burning fire with whoever is there already.
    internal bool SitByFire(ExpeditionCompanion pet,Campfire fire)
    {
        var state=pet.Pet.State;if(sessions.ContainsKey(pet.Pet.Id) || !fire.Lit || fire.Tired(pet.Pet.Id) || Pressed(state,fire.Interest))return false;
        var thought=TamagochiDecisionEngine.Deliberate(state,new("Campfire","Company",.1f,.8f,0,.05f,.02f,1));
        var plan=new DiscoveryPlan(DiscoveryChoice.Approach,thought,false,false)
            { Decision=new("Expedition / Campfire",new(new("Campfire",fire.Interest.Definition.Id,TamagochiFeasibility.Routine,"A fire is burning",Campfire.Stay(state)),state.Energy<45 ? "Tired: rests by the fire" : "Sits down with the others by the fire"),Array.Empty<TamagochiOptionScore>(),thought,Status:"Committed") };
        if(!Start(pet,fire.Interest,plan,false,forage:true))return false;
        state.ExpeditionDecision=plan.Decision;return true;
    }
    internal void Scan(ExpeditionCompanion pet,Vector3? waitAnchor=null,Vector3? leader=null)
    {
        if(TamagochiDecisionEngine.CriticalNeed(pet.Pet.State))return;
        var memory=Memory(pet);
        var candidates=Perception.Nearby(pet.Body.Position,Perception.SearchRadius).Where(item=>item!=playerInvitation?.Item &&
            item!=playerStudy?.Item && item.Usable(owner()) && item.Interaction?.Study!=false &&
            ExpeditionCompanion.Flat(pet.Body.Position,item.GlobalPosition)<=DiscoveryDecisions.DetectionRadius(item.Definition,pet.Pet.State) &&
            (leader==null || ExpeditionCompanion.Flat(leader.Value,item.GlobalPosition)<12) && // on the way: nothing the player has left behind
            (waitAnchor==null || ExpeditionCompanion.Flat(waitAnchor.Value,item.GlobalPosition)<4) &&
            Now>=occluded.GetValueOrDefault((pet.Pet.Id,item.Definition.Id)) && memory.CanConsider(item.Definition,Now))
            .Select(item=>(Item:item,Score:DiscoveryDecisions.Appeal(item.Definition,pet.Pet.State,memory,Now)*(item.Shines ? 1+.8f*MeadowNight.Dark : 1)/(1+.035f*pet.Body.Position.DistanceTo(item.GlobalPosition))))
            .Where(p=>p.Score>.06f).OrderByDescending(p=>p.Score).ThenBy(p=>p.Item.Definition.Id,StringComparer.Ordinal).ToArray();
        if(candidates.Length==0)return;
        var target=candidates[0].Item;
        if(Trace!=null)TraceStage(pet,target,"detected",new{candidates=candidates.Select(x=>new{id=x.Item.Definition.Id,x.Score}).ToArray()});
        if(!Perception.Visible(pet,target)) { occluded[(pet.Pet.Id,target.Definition.Id)]=Now+6;
            if(Trace!=null)TraceStage(pet,target,"occluded");return; }
        var plan=Choose(pet,target,ranked:true);
        bool novel=memory.Find(target.Definition.Id)==null;
        if(target.Interaction is WildAnimal animal)
        {
            novel=!pet.Pet.State.History.KnowsAnimal(animal.Species.Id);
            pet.Pet.State.History.Record(TamagochiMemoryKind.AnimalSeen,"animal-"+animal.Species.Id,target.Definition.AreaId,$"Met a {animal.Species.Name.ToLowerInvariant()}.",.45f,.75f);
        }
        if(plan.Choice==DiscoveryChoice.Ignore){memory.Notice(target.Definition.Id,Now,target.Definition.Revision);Log(pet,target,"ignored");deferred[pet.Pet.Id]=Now+8;return;}
        Start(pet,target,plan,novel);
    }
    private DiscoveryPlan Choose(ExpeditionCompanion pet,DiscoveryInterest item,bool invited=false,bool requested=false,bool ranked=false)
    {
        var actor=pet.Pet.State;
        bool safe=Reservations.Reserve(item,pet,nav,team,commit:false)!=null;
        var interaction=item.Interaction;
        var plan=DiscoveryDecisions.Choose(item.Definition,actor,Memory(pet),Now,pet.Random,invited,
            safe,pet.AssessmentRandom,interaction?.Difficulty ?? .35f,
            interaction?.Risk ?? .12f,interaction?.Familiarity(actor),requested,ranked);
        actor.ExpeditionDecision=plan.Decision;
        if(Trace!=null)TraceStage(pet,item,"choice",new{safe,requested,invited,actor.Energy,actor.Fullness,plan.Decision});
        return plan;
    }
    internal bool Start(ExpeditionCompanion pet,DiscoveryInterest item,DiscoveryPlan plan,bool novel,bool invited=false,bool requested=false,bool ranked=false,bool forage=false)
    {
        if(item==playerInvitation?.Item || item==playerStudy?.Item && !invited)return false;
        bool firstStudyInvitation=invited && Memory(pet).Find(item.Definition.Id)?.Visits==0;
        if(sessions.ContainsKey(pet.Pet.Id) || pet.Busy || !pet.Pet.State.CanAct || Pressed(pet.Pet.State,item) || !item.Usable(owner()) ||
            !requested && !firstStudyInvitation && !forage && !Memory(pet).CanConsider(item.Definition,Now) || plan.Choice==DiscoveryChoice.Ignore)return false;
        ResourceReservation? lease=null;
        var point=plan.Choice==DiscoveryChoice.Approach ? Reservations.Reserve(item,pet,nav,team,out lease) : pet.Body.Position;
        if(point==null){if(Trace!=null)TraceStage(pet,item,"reservation rejected");return false;}
        try
        {
            if(item.Interaction?.Study!=false)
            {
                Memory(pet).Notice(item.Definition.Id,Now,item.Definition.Revision);
                pet.Pet.State.ObserveEvent(TamagochiStateEvent.DiscoveryNoticed,item.Definition.Id);
            }
            // The study is the companion's own action; this system is its cancel executor.
            DiscoverySession? session=null;
            session=new DiscoverySession(pet,item,plan,point.Value,novel,requested,(outcome,why)=>
            {
                if(sessions.TryGetValue(pet.Pet.Id,out var current) && ReferenceEquals(current,session))
                    Cancel(pet,why,false,outcome);
            });
            var held=lease==null || session.Action==null ? lease : Reservations.Adopt(lease,pet,session.Action);
            if(session.Action==null || lease!=null && held==null)
            {
                Reservations.Release(lease);
                pet.EndAction(session.Action,TamagochiActionOutcome.StartFailed,"Discovery slot could not join the action");
                resume(pet);return false;
            }
            session.Reservation=held;
            sessions[pet.Pet.Id]=session;
            if(Trace!=null)TraceStage(pet,item,"session started",new{spot=point.ToString(),reserved=held!=null});
        }
        catch{Reservations.Release(lease);throw;}
        Log(pet,item,plan.Choice==DiscoveryChoice.Approach ? "approach" : "observe");return true;
    }
    // For checks: the first reason a study could not begin.
    internal string WhyNot(ExpeditionCompanion pet,DiscoveryInterest item)=>
        pet.Busy ? "busy with "+pet.Intent+": "+pet.BusyWith : !pet.Pet.State.CanAct ? "cannot act" : TamagochiDecisionEngine.CriticalNeed(pet.Pet.State) ? "critical need" : !item.Usable(owner()) ? "not usable" :
        !Memory(pet).CanConsider(item.Definition,Now) ? "already knows it" : Reservations.Reserve(item,pet,nav,team,commit:false)==null ? "no free place: "+Reservations.WhyNot(item,pet,nav) : "action refused";
    internal bool Request(ExpeditionCompanion pet,DiscoveryInterest item)
    {
        if(pet.Sleeping || pet.Pet.State.Energy<15 || Pressed(pet.Pet.State,item) ||
            pet.Pet.State.Joy<10 || pet.Pet.State.RelationshipWith()<-50 ||
            item.Interaction==null || !Perception.Visible(pet,item,false))return false;
        if(sessions.ContainsKey(pet.Pet.Id))Cancel(pet,"player request");
        var plan=Choose(pet,item,requested:true);
        return Start(pet,item,plan,false,requested:true);
    }
    internal void Present(ExpeditionCompanion pet,Vector3 player,float dt)
    {
        if(!pet.Transitioning && sessions.TryGetValue(pet.Pet.Id,out var session) && pet.Lifecycle.Owns(session.Action))
            DiscoveryPresentation.Pose(session,player,dt);
    }
    // How likely a Pet is to walk up to an unknown thing after watching it from afar: the curious and lively nearly always,
    // the timid often stay where they are and come back to it another time.
    internal static float Daring(PetState pet)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);
        return Math.Clamp(.50f+.35f*(DiscoveryDecisions.Curiosity(pet)*2-1)+.15f*t.Energetic-.40f*TamagochiFindReactions.Temper(pet).Timid,.10f,.92f);
    }
    internal bool Dares(DiscoverySession session)
    {
        var pet=session.Pet;var item=session.Item;
        if(item.Interaction!=null || session.Requested || Memory(pet).Find(item.Definition.Id) is not {Visits:0} || Pressed(pet.Pet.State,item) ||
            pet.Random.NextDouble()>=Daring(pet.Pet.State) || Reservations.Reserve(item,pet,nav,team,out var lease) is not {} spot)return false;
        if(lease==null || Reservations.Adopt(lease,pet,session.Action!) is not {} held){Reservations.Release(lease);return false;}
        session.Reservation=held;session.Dare(spot);Log(pet,item,"dared");return true;
    }
    // The place on the way from which it can see the thing well enough to think about it; null when it stands near enough already.
    internal Vector3? Nearer(DiscoverySession session)
    {
        var item=session.Item.GlobalPosition;var from=session.Pet.Body.Position;
        float reach=session.Plan.Choice==DiscoveryChoice.Approach ? DiscoverySession.ThinksWithin : DiscoverySession.WatchesWithin;
        if(ExpeditionCompanion.Flat(from,item)<=reach+.4f)return null;
        foreach(var next in nav.Plan(session.Pet.Body,session.Plan.Choice==DiscoveryChoice.Approach ? session.Spot : nav.Nearest(item),null,out _))
        {
            for(float length=ExpeditionCompanion.Flat(from,next),along=0;along<=length;along+=.25f)
            {
                var at=nav.Nearest(from.Lerp(next,length<.01f ? 1 : along/length));
                if(ExpeditionCompanion.Flat(at,item)<=reach && nav.Safe(at))return at;
            }
            from=next;
        }
        return null;
    }
    internal bool CanReach(DiscoverySession session)=>nav.Safe(session.Spot) &&
        nav.Plan(session.Pet.Body,session.Spot,null,out _).Length>0;
    // Arrived at the object: from here on the whole reaction is settled, nothing is thought over again.
    internal TamagochiFindPlan? Consider(DiscoverySession session)
    {
        var item=session.Item;
        if(item.Interaction?.Opinion(session.Pet,session.Pet.Random) is {} opinion)return opinion;
        if(item.Interaction!=null && item.Definition.Kind!=DiscoveryKind.Animal)return null;
        var known=Memory(session.Pet).Find(item.Definition.Id);
        return TamagochiFindReactions.Plan(session.Pet.Pet.Id,session.Pet.Pet.State,item.Definition,known,session.Pet.Random,wonder:item.Shines && MeadowNight.IsNight);
    }
    // What the last finds meant to the team, for the panel: newest last.
    internal readonly record struct FindNote(double Time,string Text,TamagochiFindFeeling Feeling);
    internal ExpeditionProgress Progress=>owner().Expedition;
    internal List<FindNote> Notes { get; }=new();
    internal void Mark(ExpeditionCompanion pet,string moment)=>ExpeditionMoments.Mark(owner().Expedition,pet.Pet.Id,moment);
    internal void Tell(string text,TamagochiFindFeeling feeling){if(Notes.Count>=6)Notes.RemoveAt(0);Notes.Add(new(Now,text,feeling));}
    internal bool Complete(DiscoverySession session)
    {
        var pet=session.Pet;var item=session.Item.Definition;
        // Only the live study action may record a result; a cancelled or replaced one is not a success.
        if(!pet.Lifecycle.Owns(session.Action) || !sessions.TryGetValue(pet.Pet.Id,out var current) ||
            current!=session || session.ResultAttempted){StaleCompletions++;return false;}
        session.ResultAttempted=true;
        bool first=Memory(pet).Find(item.Id)?.Visits is null or 0;
        bool study=session.Item.Interaction?.Study!=false;
        bool completed=study && Memory(pet).Complete(item,pet.Pet.State,Now,session.Find);
        if(completed){TamagochiExperience.Study(pet.Pet.State,item,session.Requested,session.Guide?.Pet.State.Name,session.Find,DiscoveryPresentation.Title(session.Item));StudiesGranted++;}
        // U.7: one completed study is one event; help and shared study go through the shared contract.
        string studyEvent="study-"+item.Id+"-"+pet.Pet.Id+"-"+Now.ToString("R",System.Globalization.CultureInfo.InvariantCulture);
        if(completed && session.Guide is {} guide)
            TamagochiSocial.Helped(owner(),guide.Pet.Id,guide.Pet.State,pet.Pet.Id,pet.Pet.State,item.Id,item.AreaId,studyEvent);
        bool acted=session.Item.Interaction?.Inspected(pet,session.Requested)==true;
        if(Trace!=null)TraceStage(pet,session.Item,"result",new{experience=completed,mechanism=acted,visits=Memory(pet).Find(item.Id)?.Visits,rewards=StudiesGranted});
        if(session.Find==null)session.Conclude(TamagochiFindReactions.Mechanism(acted,pet.Random));
        var find=session.Find!;
        string learned=completed && first ? TamagochiFindReactions.Learned(find.Feeling,item.Kind) : "";
        string says=session.Item.Interaction?.Says(pet.Pet.State,find) ?? (session.Item.Shines && MeadowNight.IsNight && find.Feeling is (TamagochiFindFeeling.Loves or TamagochiFindFeeling.Amazed) ? "It glows in the dark!" : null) ?? TamagochiFindReactions.Says(find.Feeling,item.Kind);
        // A find is also play: a dull walk cheers up with everything that pleases.
        if(completed)pet.Pet.State.EnjoyPlay(TamagochiFindReactions.Fun(find.Feeling),"find",studyEvent);
        session.Result=says+(learned.Length>0 ? "\n"+learned : "");
        if(completed || acted)
        {
            Tell(pet.Pet.State.Name+" · "+DiscoveryPresentation.Title(session.Item)+": "+says+(learned.Length>0 ? "\n    "+learned : ""),find.Feeling);
        }
        if(acted)Log(pet,session.Item,"mechanism action");
        if(!completed && !acted)return false;
        if(session.Item.Interaction is BerryBush)Mark(pet,"berries");
        else if(item.Kind==DiscoveryKind.Animal)Mark(pet,"animal");
        else if(completed && session.Item.Shines && MeadowNight.IsNight)Mark(pet,"night");
        Log(pet,session.Item,"studied");
        foreach(var peer in team.Where(p=>p!=pet && ExpeditionCompanion.Flat(p.Body.Position,pet.Body.Position)<5))
        {
            var record=Memory(peer).Find(item.Id);var relation=owner().SocialLink(pet.Pet.Id,peer.Pet.Id);
            if(record?.Visits>0 && Now-record.StudiedAt<90 && relation?.Met==true && relation.ScoreFrom(pet.Pet.Id)>=0 && relation.ScoreFrom(peer.Pet.Id)>=0)
            {
                Mark(pet,"together");
                int mine=Memory(pet).ShareSuccess(item.Id,peer.Pet.Id),theirs=Memory(peer).ShareSuccess(item.Id,pet.Pet.Id);
                TamagochiSocial.SharedStudy(owner(),pet.Pet.Id,pet.Pet.State,mine,peer.Pet.Id,peer.Pet.State,theirs,item.Id,item.AreaId,studyEvent);
            }
        }
        return true;
    }
    internal bool TryAttention(DiscoverySession session)
    {
        var memory=Memory(session.Pet);
        if(!session.Completed || Now-lastAttention<60 || Now-memory.LastAttention<120)return false;
        lastAttention=memory.LastAttention=Now;Log(session.Pet,session.Item,"called player");return true;
    }
    internal void Acknowledge(DiscoverySession session)
    {
        var state=session.Pet.Pet.State;var item=session.Item.Definition;Mark(session.Pet,"called");
        if(state.History.Record(TamagochiMemoryKind.PlayerDiscovery,item.Id,item.AreaId,$"Showed you a discovery in {TamagochiExperience.AreaTitle(item.AreaId)}.",.8f,.7f,new[]{GameContext.ActiveCharacter},item.Position))
            state.History.Grow(state,item.Id,"Bond",.16f);
    }
    internal bool Invite(DiscoverySession source)
    {
        bool Watching(ExpeditionCompanion p)=>sessions.TryGetValue(p.Pet.Id,out var s) && s.Item==source.Item && s.Plan.Choice==DiscoveryChoice.Observe && s.Phase==DiscoveryPhase.Observe;
        foreach(var peer in team.Where(p=>p!=source.Pet && (!p.Busy && !sessions.ContainsKey(p.Pet.Id) || Watching(p)) && p.ReadyForDiscovery &&
            !p.FollowingOrder && p.Pet.State.Energy>30 && !TamagochiDecisionEngine.CriticalNeed(p.Pet.State) &&
            ExpeditionCompanion.Flat(p.Body.Position,source.Pet.Body.Position)<7)
            .OrderByDescending(p=>p.Pet.State.Sociability+p.Pet.State.Curiosity))
        {
            var relation=owner().SocialLink(source.Pet.Pet.Id,peer.Pet.Id);
            if(relation?.Met!=true || relation.ScoreFrom(source.Pet.Pet.Id)<0 || relation.ScoreFrom(peer.Pet.Id)<0 ||
                Now-Memory(peer).LastInvitation<90 || !(Memory(peer).Find(source.Item.Definition.Id)?.Visits==0 || Memory(peer).CanConsider(source.Item.Definition,Now)) || !Perception.Visible(peer,source.Item,false))continue;
            Memory(peer).LastInvitation=Now;
            var plan=Choose(peer,source.Item,true) with { SharePlayer=false,InvitePeer=false };
            bool novel=Memory(peer).Find(source.Item.Definition.Id)==null;
            if(plan.Choice==DiscoveryChoice.Ignore){Memory(peer).Notice(source.Item.Definition.Id,Now,source.Item.Definition.Revision);Log(peer,source.Item,"declined invitation");return true;}
            source.NoticePeer(peer.Body.Position+Vector3.Up*.3f);
            if(Watching(peer))
            {
                if(plan.Choice==DiscoveryChoice.Observe)
                {
                    sessions[peer.Pet.Id].NoticePeer(source.Pet.Body.Position+Vector3.Up*.3f);
                    Log(source.Pet,source.Item,"invited peer");TamagochiSounds.Play(source.Pet.Art,"voice");return true;
                }
                Cancel(peer,"joining peer");
            }
            if(Start(peer,source.Item,plan,novel,true))
            {
                sessions[peer.Pet.Id].Guide=source.Pet;ShareStudy(source,sessions[peer.Pet.Id]);
                Log(source.Pet,source.Item,"invited peer");TamagochiSounds.Play(source.Pet.Art,"voice");return true;
            }
        }
        return false;
    }
    // Shared exploration: both existing study actions are handed over (they keep their ids,
    // executors and slot leases). Each participant still finishes or cancels individually.
    private void ShareStudy(DiscoverySession source,DiscoverySession peer)
    {
        if(shared==null || source.Action==null || peer.Action==null)return;
        shared.Tick();
        var seats=new[]{
            new TamagochiSharedSeat(source.Pet.Pet.Id,source.Pet.Individual,TamagochiSharedRole.Initiator,peer.Pet.Pet.Id,TamagochiActivity.Leisure,source.Action),
            new TamagochiSharedSeat(peer.Pet.Pet.Id,peer.Pet.Individual,TamagochiSharedRole.Invited,source.Pet.Pet.Id,TamagochiActivity.Leisure,peer.Action)};
        var session=TamagochiSharedAction.TryStart(shared,"ExpeditionSharedStudy",nameof(DiscoverySystem),seats,
            (member,outcome,why)=>team.FirstOrDefault(p=>p.Pet.Id==member.TamagochiId)?.Cancel(outcome,why),
            ActivityInterruptibility.ShortSafe,"Invited to a discovery");
        if(session?.Confirm(TamagochiActionPhase.Executing,"Studying together")==true)SharedStudies++;
    }
    internal void Cancel(ExpeditionCompanion pet,string reason,bool restore=true,TamagochiActionOutcome? outcome=null)
    {
        if(!sessions.Remove(pet.Pet.Id,out var session))return;
        // Resource loss and unreachable spots are failures; everything else is a cancel by its source.
        // A study already completed (and rewarded once) stays a success when only its reaction is cut short.
        if(session.Completed)outcome=TamagochiActionOutcome.Success;
        pet.EndAction(session.Action,outcome ?? (reason is "blocked" or "occluded" or "unavailable" or "another decision owns the thought"
            ? TamagochiActionOutcome.ExecutionFailed : reason=="priority" ? TamagochiActionOutcome.Interrupted : TamagochiActionOutcome.Cancelled),"Discovery: "+reason);
        TamagochiDecisionEngine.CancelThought(pet.Pet.State,session,reason);
        if(session.Plan.Decision is {} planned && ReferenceEquals(planned,pet.Pet.State.ExpeditionDecision))
            pet.Pet.State.ExpeditionDecision=planned with { Status=session.Completed ? "Completed" : "Cancelled",
                Outcome=session.Completed ? "Study completed" : reason };
        invitationFeedback=(session.Item,session.Completed ? "Finished exploring" : "Stopped exploring",Now+4);
        if(reason is "blocked" or "occluded" && session.Age>6)
        {
            pet.Pet.State.History.Record(TamagochiMemoryKind.FailedAttempt,session.Item.Definition.Id,session.Item.Definition.AreaId,"Could not reach something interesting.",-.55f,.45f);
            ImportedTamagochi.Express(pet.Art,this,TamagochiExpression.Sad,2);
        }
        Reservations.Release(session.Reservation);DiscoveryPresentation.Clear(session);Log(pet,session.Item,"cancelled: "+reason);deferred[pet.Pet.Id]=Now+12;
        if(restore)resume(pet);
    }
    internal bool HasSession(ExpeditionCompanion pet)=>sessions.ContainsKey(pet.Pet.Id);
    internal void CancelAll(string reason,bool restore=true)
    {
        EndPlayerApproach(reason,restore);
        playerStudy=null;
        foreach(var session in sessions.Values.ToArray())Cancel(session.Pet,reason,restore);
        foreach(var pet in team)deferred[pet.Pet.Id]=Now+12;
    }
    private void Finish(DiscoverySession session)
    {
        var pet=session.Pet;
        if(!sessions.TryGetValue(pet.Pet.Id,out var current) || !ReferenceEquals(session,current))return;
        Reservations.Release(session.Reservation);sessions.Remove(pet.Pet.Id);
        string result=session.Completed ? "Study completed" :
            session.ResultAttempted ? "Study produced no result" : "Observation session ended";
        pet.EndAction(session.Action,session.Completed ? TamagochiActionOutcome.Success :
            session.ResultAttempted ? TamagochiActionOutcome.ExecutionFailed : TamagochiActionOutcome.PeriodElapsed,result);
        if(session.Plan.Decision is {} planned && ReferenceEquals(planned,pet.Pet.State.ExpeditionDecision))
            pet.Pet.State.ExpeditionDecision=planned with { Status="Completed",
                Outcome=result };
        invitationFeedback=(session.Item,session.Completed ? "Finished exploring" :
            session.ResultAttempted ? "Nothing came of it" : "Finished watching",Now+4);
        DiscoveryPresentation.Clear(session);Log(pet,session.Item,"finished");deferred[pet.Pet.Id]=Now+(session.Completed ? 24 : 12);resume(pet);
    }
}
