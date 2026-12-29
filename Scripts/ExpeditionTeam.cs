using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

internal enum ExpeditionOrder { Follow, Wait }
internal readonly record struct ExpeditionIntentTarget(ExpeditionIntent Intent,Vector3 Goal,float Seconds,
    TamagochiDeliberationProfile? Thought=null,ExpeditionCompanion? Partner=null,Vector3 PartnerGoal=default);
internal sealed partial class ExpeditionTeam
{
    internal List<ExpeditionCompanion> Members { get; }=new();
    internal DiscoverySystem Discoveries { get; }
    internal MeadowChase Chase { get; }
    internal MeadowRain Rain { get; }
    internal MeadowPuddlePlay Puddles { get; }
    internal BeachWavePlay Waves { get; }
    internal SandBuilding Sand { get; }
    internal MeadowWindPlay Wind { get; }
    internal MeadowStars Stars { get; }
    internal MeadowFish Fish { get; }
    internal MeadowGifts Gifts { get; }
    internal MeadowBirds Birds { get; }
    internal TeamPhoto Photo { get; }
    internal HideAndSeek Hide { get; }
    // Null when the game has begun, otherwise why not.
    internal string? StartHide(Vector3 player){if(Photo.Active || Ended)return "Not now.";
        // Like any other signal of the player, the invitation ends looking at finds: else nobody would be free among many of them.
        if(!Hide.Active && HideAndSeek.Possible(nav))Discoveries.CancelAll("hide and seek");
        string? refusal=Hide.Begin(player);if(refusal==null)Message="Hide and seek · Find everybody";return refusal;}
    // Everybody who hears the call comes and poses.
    internal bool TakePhoto(Vector3 player,Vector3 from){if(!Photo.Begin(player,from))return false;Command("Call",player);Message="Photo · Everybody together!";return true;}
    // Off for a scene that follows one task only: nobody runs off to play in the middle of it.
    internal bool Plays { set { Chase.Enabled=Rain.Enabled=Puddles.Enabled=Waves.Enabled=Sand.Enabled=Wind.Enabled=Gifts.Enabled=Birds.Enabled=Stars.Enabled=Fish.Enabled=value; } }
    internal ExpeditionOrder Order { get; private set; }
    internal string Message { get; private set; }="Following · Free to explore";
    private PetState owner;
    private readonly ExpeditionNavigation nav;
    internal ExpeditionNavigation Navigation=>nav;
    private Vector3 anchor,lastPlayer;
    // Read-only, for the expedition audit probe (U.9.1b route windows).
    internal Vector3 LastPlayerForCheck=>lastPlayer;
    private readonly Dictionary<string,(Vector3 Desired,Vector3 Goal)> formation=new();
    private float playerSpeed;
    // The trip is a context: one action session (the garden's reservations) and one index of
    // shared sessions for this team. Every companion owns its own action slot.
    internal TamagochiReservations Reservations { get; }
    internal TamagochiSharedSessions Shared { get; }
    internal bool Ended { get; private set; }
    // The trip's simulation context: it owns the physiological updates of its members while the
    // trip lasts and the member is present (no garden update in between, no copy of PetState).
    internal TamagochiSimulationContext Physiology { get; }
    internal string EndReason { get; private set; }="";
    internal ExpeditionTeam(Node3D world,PetState owner,Vector3 player,ExpeditionNavigation? navigation=null,IEnumerable<string>? members=null)
    {
        this.owner=owner; nav=navigation ?? new(world); lastPlayer=anchor=player;
        Physiology=new("expedition/"+nav.Area,TamagochiRestContext.Expedition);
        Reservations=(world.GetTree().CurrentScene as GardenGame)?.Reservations ?? new();
        Shared=new(Reservations.SessionId,Reservations){Concluded=SessionConcluded};
        var selected=ExpeditionRoster.Resolve(owner,members ?? owner.Expedition.LastTeamIds);
        foreach(var id in selected)
        {
            var entry=ExpeditionRoster.Free(owner).First(p=>p.Id==id);
            var spawn=Spawn(player,Members.Count,Members.Select(m=>m.Body.Position));
            Members.Add(new(world,entry,spawn,Members.Count,Reservations.SessionId,nav){ActionArea="expedition/"+nav.Area});
        }
        nav.CrossingCost=(body,way)=>Members.FirstOrDefault(m=>m.Body==body)?.CrossingCost(way,nav.Area);
        foreach(var m in Members)
        {
            m.PhysiologyContext=Physiology;var member=m;
            m.Pet.State.Physiology.Enter(Physiology,()=>!Ended && Members.Contains(member) && member.PhysiologyContext==Physiology && GodotObject.IsInstanceValid(member.Body));
        }
        Discoveries=new(world,()=>this.owner,nav,Members,m=>m.SetIntent(m.Pet.State.Energy<15 ? ExpeditionIntent.Sleep : ExpeditionIntent.Observe,m.Body.Position,m.Pet.State.Energy<15 ? 30 : 2),
            Reservations,Shared);
        int seed=17+(int)(owner.Expedition.ExplorationSeconds*10%100000);
        Waves=new(world,nav,Members,Discoveries,seed+10){Taken=z=>Sand!.Works.Any(w=>Mathf.Abs(w.At.Z-z)<.55f)};Sand=new(world,nav,Members,Discoveries,seed+11);Chase=new(world,nav,Members,Discoveries,seed);Rain=new(world,nav,Members,Discoveries,seed+1);Puddles=new(world,nav,Members,Discoveries,seed+2);Photo=new(world,nav,Members,Discoveries,seed+3);Hide=new(world,nav,Members,Discoveries,seed+4);Wind=new(world,nav,Members,Discoveries,seed+5);Gifts=new(world,nav,Members,Discoveries,seed+6);Birds=new(world,nav,Members,Discoveries,seed+7);Stars=new(world,nav,Members,Discoveries,seed+8);Fish=new(world,nav,Members,Discoveries,seed+9);
    }
    private ExpeditionCompanion? MemberOf(string tamagochiId)=>Members.FirstOrDefault(m=>m.Pet.Id==tamagochiId);
    // U.7: sessions whose pair actually met (rested side by side, set off walking together). The trace of a
    // shared action is written once, when every participant ends it naturally (PeriodElapsed); an
    // interrupted one (pickup, regroup, sleep, end of trip) leaves no memory for anyone.
    private readonly HashSet<System.Guid> restContact=new(), walkContact=new();
    private void SessionConcluded(TamagochiSharedAction session)
    {
        if(TamagochiSocial.ActivityOf(session.Type) is not {} activity)return;
        var parts=session.Members.Select(m=>MemberOf(m.TamagochiId)).Where(m=>m!=null).Select(m=>(m!.Pet.Id,m.Pet.State)).ToArray();
        bool contact=activity==TamagochiSocialActivity.SharedRest ? restContact.Remove(session.Id) :
            activity==TamagochiSocialActivity.CompanionWalk ? walkContact.Remove(session.Id) : true;
        if(activity is TamagochiSocialActivity.SharedRest or TamagochiSocialActivity.CompanionWalk && session.CompletedTogether && contact && parts.Length==2)
            TamagochiSocial.SpentTimeTogether(owner,activity,parts,activity==TamagochiSocialActivity.SharedRest ? "rest-"+nav.Area : "walk-"+nav.Area,nav.Area,
                (activity==TamagochiSocialActivity.SharedRest ? "rest-" : "walk-")+session.Id);
        else if(!session.CompletedTogether)
        {var (outcome,reason)=TamagochiSocial.EarlyEnd(session);TamagochiSocial.Interrupted(parts,activity,outcome,reason);}
        else if(!contact)TamagochiSocial.Interrupted(parts,activity,"PeriodElapsed","Ended before the pair met");
    }
    // Pair activities (social walk, shared rest): both companions already chose and started
    // their own actions; those actions are handed over into one shared session.
    internal void StartPair(ExpeditionCompanion first,ExpeditionCompanion second,string type)
    {
        if(first.Action==null || second.Action==null){Shared.Refuse("Participant has no action");return;}
        Shared.Tick(); // previous pair actions that SetIntent just ended leave their sessions first
        var seats=new[]{
            new TamagochiSharedSeat(first.Pet.Id,first.Individual,TamagochiSharedRole.Initiator,second.Pet.Id,ExpeditionCompanion.CategoryFor(first.Intent),first.Action),
            new TamagochiSharedSeat(second.Pet.Id,second.Individual,TamagochiSharedRole.Invited,first.Pet.Id,ExpeditionCompanion.CategoryFor(second.Intent),second.Action)};
        TamagochiSharedAction.TryStart(Shared,type,"ExpeditionTeam",seats,(member,outcome,why)=>MemberOf(member.TamagochiId)?.Cancel(outcome,why),
            ActivityInterruptibility.LongOptional,"Pair accepted")?.Confirm(TamagochiActionPhase.Approaching,"Meeting");
    }
    internal void StartPairForCheck(ExpeditionCompanion first,ExpeditionCompanion second,string type="ExpeditionSocial")=>StartPair(first,second,type);
    // Team replacement and the end of the trip: every companion's action and every shared
    // session ends with the same reason; discoveries release their slots without resuming.
    internal void End(string reason)
    {
        if(Ended)return;
        Ended=true;EndReason=reason;
        Shared.Broadcast(()=>{foreach(var m in Members)m.Cancel(TamagochiActionOutcome.Cancelled,reason);});
        Discoveries.CancelAll(reason,restore:false);Chase.End();Rain.End();Puddles.End();Waves.End();Sand.End();Photo.End();Hide.End();Wind.End();Gifts.End();Birds.End();Stars.End();Fish.End();
        foreach(var session in Shared.Active.ToArray())session.Finish(TamagochiActionOutcome.Cancelled,reason);
        foreach(var member in Members)
            member.Pet.State.RestCycle.Release(member);
        Shared.Tick();
    }
    internal object LifecycleDiagnostic(string tamagochiId)=>new
    {
        companion=MemberOf(tamagochiId)?.LifecycleView,
        shared=Shared.Diagnostic(tamagochiId),
        discovery=new{Discoveries.StudiesGranted,Discoveries.StaleCompletions,Discoveries.SharedStudies,active=Discoveries.Sessions.Where(s=>s.Pet.Pet.Id==tamagochiId)
            .Select(s=>new{item=s.Item.Definition.Id,phase=s.Phase.ToString(),actionId=s.Action?.Id,lease=s.Reservation?.ReservationId}).FirstOrDefault()},
        team=new{Ended,EndReason,Order=Order.ToString()}
    };
    private Vector3 Spawn(Vector3 center,int slot,IEnumerable<Vector3> occupied)
    {
        var placed=occupied.ToArray();
        for(int attempt=0;attempt<80;attempt++)
        {
            float angle=slot*Mathf.Tau/3+attempt*.63f,radius=1.8f+attempt/12*.8f;
            var candidate=nav.Nearest(center+new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*radius);
            if(placed.All(p=>ExpeditionCompanion.Flat(p,candidate)>.75f))return candidate;
        }
        return nav.Nearest(center+Vector3.Left*(4+slot*2));
    }
    internal void RefreshStates(PetState current)
    {
        // The editor replaces a validated state object. Rebind views immediately, without moving actors.
        owner=current;
        foreach(var member in Members)
        {
            if(member.Pet.Id=="main")member.Rebind(new("main","Default",current));
            else if(current.GardenEggs.FirstOrDefault(e=>e.Id==member.Pet.Id && e.Hatched)?.Tamagochi is {} state)
            {
                var egg=current.GardenEggs.First(e=>e.Id==member.Pet.Id);
                member.Rebind(new(egg.Id,egg.Color,state));
            }
        }
    }
    internal void Command(string command,Vector3 player)
    {
        if(Photo.Active && Photo.Time>0)Photo.Cancel();
        if(Hide.Active)Hide.Cancel("The player calls");
        if(command=="Wait") { Order=ExpeditionOrder.Wait;anchor=nav.Nearest(player);Message="Wait here · Exploring nearby"; }
        else if(command=="Follow") { Order=ExpeditionOrder.Follow;Message="Follow · Travelling together"; }
        else { Message="Come here · Calling the team";if(Order==ExpeditionOrder.Wait)anchor=nav.Nearest(player); }
        int heard=0;
        foreach(var member in Members)
        {
            if(member.Held || member.InFlight)continue; // in the player's arms or in the air
            float hears=ExpeditionFollowing.CallSeconds(member.Pet.State,ExpeditionCompanion.Flat(member.Body.Position,player));
            if(command=="Call" && !member.Layer.Call(player,hears))continue;
            if(command=="Call")heard++;
            member.Follow.TryAgain();
            // Unified cancel with individual readiness: only companions that respond stop their action.
            member.Cancel(TamagochiActionOutcome.Interrupted,"command");
            member.Partner=null;
            member.CancelWaterPlanning();if(!member.Bathing)member.StopBath();
            if(command=="Call")member.NoteWaterCall();
            var intent=command=="Wait" ? ExpeditionIntent.Observe : ExpeditionIntent.Follow;
            float seconds=command=="Wait" ? 3 : command=="Call" ? hears : 5;
            member.Pet.State.ExpeditionDecision=new("Expedition command",
                new(new(intent.ToString(),null,TamagochiFeasibility.Routine,"Accepted command",seconds),command),
                System.Array.Empty<TamagochiOptionScore>());
            if(command=="Wait")member.SetIntent(intent,member.Body.Position,seconds);
            else
            {
                bool call=command=="Call";
                member.SetIntent(intent,call ? CallGoal(player) : Formation(member,player),seconds,keepCall:call);
                if(!call)member.HonorFollowOrder(seconds);
                member.Art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.Celebrate();
                TamagochiSounds.Play(member.Art,"voice");
            }
        }
        // The team's signal ends research independently of whether a Companion
        // accepts the player's call and begins approaching.
        Discoveries.CancelAll("command");
        Shared.Tick();
        if(command=="Call")Message=$"Come here · {heard}/{Members.Count} responded";
    }
    private Vector3 CallGoal(Vector3 player)=>nav.Safe(player) ? player : nav.Nearest(player);
    private Vector3 Formation(ExpeditionCompanion m,Vector3 player)
    {
        int i=Members.IndexOf(m);float angle=i*Mathf.Tau/3+.5f;
        float radius=1.2f+(m.Pet.State.Curiosity+100)*.004f+(100-Mathf.Clamp(m.Pet.State.Bond,0,100))*.009f;radius*=MeadowNight.Closer(m.Pet.State);if(m.Pet.State.WaryOf())radius+=1.1f; // it follows, but at a distance
        var desired=player+new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*radius;
        if(formation.TryGetValue(m.Pet.Id,out var prior) && desired.DistanceSquaredTo(prior.Desired)<.12f)return prior.Goal;
        var goal=nav.Nearest(desired);
        formation[m.Pet.Id]=(desired,goal);
        return goal;
    }
    internal void Step(float dt,Vector3 player,Camera3D camera)
    {
        if(Camp!=null){Camp.Step(dt);Shared.Tick();return;}
        Physiology.BeginStep();
        Shared.Tick();
        float moved=ExpeditionCompanion.Flat(player,lastPlayer);
        playerSpeed=Mathf.Lerp(playerSpeed,moved/Mathf.Max(dt,.001f),1-Mathf.Exp(-4*dt));lastPlayer=player;
        foreach(var m in Members)StepFollowing(m,player,moved,dt);
        Discoveries.BeginFrame(dt,player);
        foreach(var m in Members)
            if(m.Partner is {} other && other.Partner==m && m.Intent==ExpeditionIntent.Social && other.Intent==ExpeditionIntent.Social && !m.WalkedTogether)
            {
                m.SocialApproach+=dt;
                // Allow time for turning, thought and slow crawlers; a failed approach still times out.
                if(m.SocialApproach<55)m.HoldSocial();
            }
        foreach(var m in Members)
        {
            if(!m.Advance(dt,nav,player,this))continue;
            Discoveries.Present(m,player,dt);
        }
        Photo.Step(dt,player);Hide.Step(dt,player);
        Rain.Step(dt,Order==ExpeditionOrder.Wait ? anchor : player,Order==ExpeditionOrder.Wait,playerSpeed<=1.6f);
        Wind.Step(dt,Order==ExpeditionOrder.Wait ? anchor : player,Order==ExpeditionOrder.Wait,playerSpeed<=1.6f);
        Puddles.Step(dt,Order==ExpeditionOrder.Wait ? anchor : player,Order==ExpeditionOrder.Wait,playerSpeed<=1.6f);
        Waves.Step(dt,Order==ExpeditionOrder.Wait ? anchor : player,Order==ExpeditionOrder.Wait,playerSpeed<=1.6f && !Photo.Active && !Hide.Active);
        Sand.Step(dt,Order==ExpeditionOrder.Wait ? anchor : player,Order==ExpeditionOrder.Wait,playerSpeed<=1.6f && !Photo.Active && !Hide.Active);
        Chase.Step(dt,Order==ExpeditionOrder.Wait ? anchor : player,Order==ExpeditionOrder.Wait,playerSpeed<=1.6f);
        // By a burning fire everybody would rather sit down: nothing new calls them away.
        bool free=!Photo.Active && !Hide.Active && !Discoveries.Fires.Any(f=>f.Lit && ExpeditionCompanion.Flat(f.GlobalPosition,player)<6);
        Gifts.Step(dt,player,Order!=ExpeditionOrder.Wait && free);Birds.Step(dt,player,playerSpeed<=1.6f && free,playerSpeed);Stars.Step(dt,player,free);Fish.Step(dt,player,playerSpeed<=1.6f && free);
        TamagochiContacts.Resolve(Members.Where(m=>!m.Held && !m.InFlight).Select(m=>new TamagochiContacts.Member(m.Body,false,m.Sleeping || m.Intent==ExpeditionIntent.Rest ? .28f : .17f)).ToList());
        foreach(var m in Members)
            if(m.Partner is {} peer && string.CompareOrdinal(m.Pet.Id,peer.Pet.Id)<0 && m.RestingHere && peer.RestingHere && ExpeditionCompanion.Flat(m.Body.Position,peer.Body.Position)<2 &&
                Shared.For(m.Pet.Id) is {Type:"ExpeditionSharedRest"} rest && rest.MemberFor(peer.Pet.Id)!=null)
                restContact.Add(rest.Id);
        foreach(var m in Members)
        {
            if(m.Partner is not {} other || string.CompareOrdinal(m.Pet.Id,other.Pet.Id)>=0 ||
                m.Intent!=ExpeditionIntent.Social || other.Intent!=ExpeditionIntent.Social || m.WalkedTogether)continue;
            if(!m.AtGoal || !other.AtGoal)continue;
            m.SocialContact+=dt;
            if(m.SocialContact<3)continue;
            var center=(m.Body.Position+other.Body.Position)*.5f;
            var axis=new Vector3(Mathf.Sin((float)m.Random.NextDouble()*Mathf.Tau),0,1).Normalized();
            var target=center+axis*3;
            if(Order==ExpeditionOrder.Wait)target=anchor+(target-anchor).LimitLength(4);
            var side=axis.Cross(Vector3.Up)*.6f;
            var firstGoal=nav.Nearest(target-side);
            var secondGoal=nav.Nearest(target+side);
            float travel=PairTravelSeconds(m,firstGoal,other,secondGoal);
            if(!float.IsFinite(travel)){m.SocialContact=0;continue;}
            m.UpdateGoal(firstGoal);other.UpdateGoal(secondGoal);
            m.HoldSocial(travel+8);other.HoldSocial(travel+8);
            m.WalkedTogether=other.WalkedTogether=true;
            if(Shared.For(m.Pet.Id) is {Type:"ExpeditionSocial"} walk && walk.MemberFor(other.Pet.Id)!=null)walkContact.Add(walk.Id);
            m.ReportWalkTogether();other.ReportWalkTogether();
            m.Pet.State.ObserveEvent(TamagochiStateEvent.PositiveSocial,"expedition-walk");
            other.Pet.State.ObserveEvent(TamagochiStateEvent.PositiveSocial,"expedition-walk");
        }
    }
    internal void StepMemberDiscovery(ExpeditionCompanion member,Vector3 player,float dt,bool mayChoose)=>
        Discoveries.StepMember(member,Members.IndexOf(member),dt,player,mayChoose && playerSpeed<=1.6f,
            Order==ExpeditionOrder.Wait ? anchor : null);

    internal Vector3? RegroupTarget(ExpeditionCompanion m,Vector3 player)
    {
        float distance=ExpeditionCompanion.Flat(m.Body.Position,player);
        bool mustRegroup=MayFollow(m) && distance>(Gathering ? Gathered-1 : ExpeditionFollowing.Reach(m.Pet.State).CatchUp);
        return mustRegroup && m.Intent!=ExpeditionIntent.Follow ? Formation(m,player) : null;
    }

    internal void RefreshMemberTarget(ExpeditionCompanion m,Vector3 player,float dt)
    {
        if(m.Intent==ExpeditionIntent.Follow)
        {
            if(!m.ConsiderBath(dt,nav,player))m.ConsiderWater(dt,nav,player,Members,owner);
            if(!m.ControllingWaterGoal)
            {
                if(m.AnsweringCall)m.UpdateGoal(CallGoal(player));
                else if(Order==ExpeditionOrder.Follow)m.UpdateGoal(Formation(m,player));
            }
        }
        else if(m.Follow.Stage==FollowStage.Cut && Order==ExpeditionOrder.Follow && !m.Busy)
        {
            // It may still find the courage or a way to cross the water in between.
            m.ConsiderWater(dt,nav,player,Members,owner);
            if(m.ControllingWaterGoal){var bank=m.Goal;m.Follow.TryAgain();m.SetIntent(ExpeditionIntent.Follow,bank,20);}
        }
        if(m.Partner is {} partner && (partner.Partner!=m || partner.Remaining<=0))m.Partner=null;
    }

    private float PairTravelSeconds(ExpeditionCompanion first,Vector3 firstGoal,ExpeditionCompanion second,Vector3 secondGoal)
    {
        float RouteLength(ExpeditionCompanion member,Vector3 goal)
        {
            var path=nav.Plan(member.Body,goal,null,out _);
            if(path.Length==0)return float.PositiveInfinity;
            var start=member.Body.Position;
            float distance=0;
            foreach(var point in path)
            {
                distance+=ExpeditionCompanion.Flat(start,point);
                start=point;
            }
            return distance+ExpeditionCompanion.Flat(start,goal);
        }
        float firstDistance=RouteLength(first,firstGoal), secondDistance=RouteLength(second,secondGoal);
        if(!float.IsFinite(firstDistance) || !float.IsFinite(secondDistance))return float.PositiveInfinity;
        return TamagochiCompanionWalkPolicy.ExpeditionTravelSeconds(first.Pet.State,firstDistance,second.Pet.State,secondDistance);
    }

    internal (SocialCandidateFacts[] Peers,bool AnyFriend) DecisionCompany(ExpeditionCompanion m)
    {
        // U.7: the shared eligibility filter (context values: 9 m, acquainted, no negative direction,
        // line of sight through TamagochiPerception), then the shared partner scorer. The meeting point's
        // reachability and safety depend on the pair and are checked once the partner is chosen.
        var facts=Members.Where(n=>n!=m).OrderBy(n=>n.Pet.Id,System.StringComparer.Ordinal).Select(n=>
        {
            float distance=ExpeditionCompanion.Flat(n.Body.Position,m.Body.Position);
            bool free=!n.Busy && n.Partner==null;
            return new SocialCandidateFacts(n.Pet.Id,distance,free,free && distance<SocialContextRules.Expedition.Radius && TamagochiPerception.SeesPeer(m.Body,n.Body));
        }).ToArray();
        bool anyFriend=TamagochiSocial.Eligible(owner,m.Pet.Id,facts,SocialContextRules.Expedition).Any(e=>e.Eligible);
        return (facts,anyFriend);
    }

    // A check starts one intent directly (outside the frame and its admission).
    internal void DecideForCheck(ExpeditionCompanion m,Vector3 player)=>m.ChooseIntent(this,player);

    // Resolve group formation and social places for an already selected intention.
    internal ExpeditionIntentTarget PlanIntentTarget(ExpeditionCompanion m,Vector3 player,ExpeditionIntent intent,
        TamagochiDecisionSnapshot decision,SocialCandidateFacts[] facts,bool anyFriend)
    {
        var center=Centre(m,player);
        if(intent==ExpeditionIntent.Social && anyFriend &&
            MemberOf(TamagochiSocial.ChoosePartner(owner,m.Pet.Id,m.Pet.State,facts,SocialContextRules.Expedition,"ExpeditionSocial") ?? "") is {} other)
        {
            bool resting=m.Pet.State.Energy<50 && other.Pet.State.Energy<65;
            var point=nav.Nearest((m.Body.Position+other.Body.Position)*.5f);
            var occupied=Members.Where(n=>n!=m && n!=other).Select(n=>n.Body.Position).ToArray();
            if(occupied.Any(p=>ExpeditionCompanion.Flat(p,point)<1.1f))point=Spawn(point,0,occupied);
            var beside=nav.Nearest(point+Vector3.Right*1.2f);
            if(ExpeditionCompanion.Flat(point,beside)<.75f || occupied.Any(p=>ExpeditionCompanion.Flat(p,beside)<1.1f))
                beside=Spawn(point,1,occupied.Append(point));
            float duration=25+PairTravelSeconds(m,point,other,beside);
            if(!float.IsFinite(duration) || !nav.Safe(point) || !nav.Safe(beside))
            {
                m.Pet.State.ExpeditionDecision=decision with { Decision=new(null,"Social route no longer reachable") };
                return new(ExpeditionIntent.Observe,m.Body.Position,3);
            }
            intent=resting ? ExpeditionIntent.Rest : intent;
            return new(intent,point,duration,DescribeIntent(m,intent,decision,other.Pet.Id,duration),other,beside);
        }
        if(intent==ExpeditionIntent.Follow && !MayFollow(m))intent=ExpeditionIntent.Observe;
        Vector3 goal=m.Body.Position;
        if(intent==ExpeditionIntent.Explore)
        {
            float radius=Order==ExpeditionOrder.Wait ? 4 : m.Follow.Stage==FollowStage.Cut ? 2.5f : 3+(m.Pet.State.Curiosity+100)*.035f;
            float angle=(float)m.Random.NextDouble()*Mathf.Tau;
            goal=nav.Nearest(center+new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*radius);
            var landmarks=nav.Landmarks.Select(p=>nav.Nearest(new(p.X,0,p.Y)))
                .Where(p=>ExpeditionCompanion.Flat(p,center)<radius && ExpeditionCompanion.Flat(p,m.Body.Position)>1).ToArray();
            if(landmarks.Length>0 && m.Random.NextDouble()<.35+(m.Pet.State.Curiosity+100)/400d)
                goal=landmarks.OrderByDescending(p=>m.Random.NextDouble()*(1+m.Pet.State.History.PlaceBias(nav.Area,new(p.X,p.Y,p.Z)))).First();
            if(m.Pet.State.History.FavoritePlace(nav.Area)?.Place is {} favorite && m.Random.NextDouble()<.28)
            {
                var remembered=nav.Nearest(new(favorite.X,favorite.Y,favorite.Z));
                if(ExpeditionCompanion.Flat(remembered,center)<radius && nav.Safe(remembered) && nav.Plan(m.Body,remembered,null,out _).Length>0)goal=remembered;
            }
        }
        else if(intent==ExpeditionIntent.Follow)goal=Formation(m,player);
        float seconds=intent==ExpeditionIntent.Sleep ? 30 : intent==ExpeditionIntent.Rest ? 22 : 9+(float)m.Random.NextDouble()*13;
        if(intent==ExpeditionIntent.Observe)seconds+=(100-m.Pet.State.Curiosity)*.035f;
        return new(intent,goal,seconds,DescribeIntent(m,intent,decision,null,seconds));
    }

    private static TamagochiDeliberationProfile? DescribeIntent(ExpeditionCompanion member,ExpeditionIntent intent,
        TamagochiDecisionSnapshot decision,string? target,float duration)
    {
        var selected=decision.Decision.Selected;
        if(selected!=null)selected=selected with { TargetId=target,DurationSeconds=duration,ExpectedOutcome=target!=null && intent==ExpeditionIntent.Rest ? "Shared rest" : null };
        var thought=intent==ExpeditionIntent.Explore || target!=null
            ? TamagochiDecisionEngine.Deliberate(member.Pet.State,new(intent.ToString(),"Choose expedition intent",
                selected?.Novelty ?? .45f,1-(selected?.Novelty ?? .45f),0,
                selected?.Difficulty ?? .25f,selected?.Risk ?? .12f,decision.Options.Count(row=>row.FinalScore>0))) : null;
        member.Pet.State.ExpeditionDecision=decision with { Decision=decision.Decision with { Selected=selected },Thought=thought };
        return thought;
    }
    // The player picks a companion up: its discovery (if any) and partner are released first.
    internal void Hold(ExpeditionCompanion m)
    {
        // The study session (if any) is the action's own cancel executor: one call stops both.
        m.Cancel(TamagochiActionOutcome.Interrupted,"picked up");
        if(m.Partner is {} partner && partner.Partner==m)partner.Partner=null;
        foreach(var other in Members)if(other.Partner==m)other.Partner=null;
        m.BeginHeld();
    }
    internal void PushPlayer(CharacterBody3D player)
    {
        var list=Members.Where(m=>!m.Held && !m.InFlight).Select(m=>new TamagochiContacts.Member(m.Body,false,m.Sleeping || m.Intent==ExpeditionIntent.Rest ? .28f : .17f)).ToList();
        list.Add(new(player,true,.26f));TamagochiContacts.Resolve(list);
    }
    internal void Reposition(Vector3 player)
    {
        foreach(var m in Members.Where(m=>!m.Held))m.Cancel(TamagochiActionOutcome.Cancelled,"relocated");
        Discoveries.CancelAll("relocated");
        formation.Clear();
        lastPlayer=player;
        var placed=new List<Vector3>();
        foreach(var m in Members.Where(m=>!m.Held)) { m.AbortFlight();m.ResetWaterTravel();m.Body.Position=Spawn(player,placed.Count,placed);placed.Add(m.Body.Position);m.Body.ResetPhysicsInterpolation();m.SetIntent(ExpeditionIntent.Observe,m.Body.Position,3); }
    }
}
