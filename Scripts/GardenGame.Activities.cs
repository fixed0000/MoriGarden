using System.Linq;
using Godot;

namespace Mori;

public partial class GardenGame : ITamagochiAutonomyLocation
{
    Vector3 ITamagochiAutonomyLocation.PlayerPosition=>PlayerPosition;
    float ITamagochiAutonomyLocation.PresentationTime=>PresentationTime;
    double ITamagochiAutonomyLocation.ActivitySeconds=>CurrentGardenSeconds;
    bool ITamagochiAutonomyLocation.SocialOwns(CharacterBody3D body)=>GardenSocialUses(body);
    Vector3 ITamagochiAutonomyLocation.ConstrainGoal(GardenZone area,Vector3 point,bool allowWater)=>KeepInZone(area,point,allowWater);
    Vector3 ITamagochiAutonomyLocation.SocialWanderGoal(CharacterBody3D body,Node3D art,PetState state,string id,Vector3 goal,TamagochiWander route)=>
        SocialWanderGoal(body,art,state,id,goal,route);

    private GardenActivityAdapter? mainActivity;
    internal TamagochiReservations Reservations { get; }=new();
    internal bool IsMoriActor(CharacterBody3D actor)=>actor==friend;
    internal string ReservationArea=>travel.AreaId(zone);
    private void CancelItemApproach(Node3D item)
    {
        mainActivity?.CancelTarget(item);
        foreach(var resident in GardenResidents)resident.CancelItemApproach(item);
    }
    private GardenActivityClaims? claims;
    private GardenActivityClaims activityClaims=>claims ??=new(Reservations,()=>travel.AreaId(zone));
    internal GardenActivityClaims GroundRestClaims=>activityClaims;
    private readonly TamagochiCasualSocial casualSocial=new();
    private readonly TamagochiTagGame tag=new();
    // Three to six Pets in one circle.
    private readonly TamagochiTogether together=new();
    private readonly TamagochiCompanionWalk companionWalk=new();
    private readonly TamagochiSharedRest sharedRest=new();
    private readonly TamagochiCare care=new();
    internal double CurrentGardenSeconds=>pet.GardenSeconds;
    private readonly GardenSocialReactions socialReactions=new();
    private int socialStartAttempts,casualStarts,firstIntroductionStarts,musicJoinStarts;
    internal bool GardenSocialUses(CharacterBody3D actor)=>introductions.Uses(actor) || ballGame.Uses(actor) || musicGroup.Uses(actor) || casualSocial.Uses(actor) || tag.Uses(actor) || together.Uses(actor) || conflicts.Uses(actor) || companionWalk.Uses(actor) || sharedRest.Uses(actor) || care.Uses(actor);
    private bool CasualReady(TamagochiIntroductions.Candidate c,bool continuing=false,bool initiator=false)
    {
        if(!LivingGarden || !SocialCandidates(true,false,continuing).Any(p=>p.Actor==c.Actor && p.Art==c.Art))return false;
        var coordinator=AdapterFor(c.Actor).Coordinator;
        return continuing || coordinator.CanJoinSocial || initiator && coordinator.SelectedActivity==TamagochiActivity.Socialize && coordinator.CurrentExecutor=="pending start";
    }
    // Read-only navigation snapshot per Tamagochi for the editor; never saved.
    private string[] HeldItems(CharacterBody3D actor)=>GardenToys.Where(toy=>toy.PhysicallyHeldBy(actor))
        .Select(toy=>toy.ItemName).ToArray();
    // G.2A: the garden side of the courtship lifecycle (flowers, pair) for the Tamagochi Editor; read-only.
    private object CourtshipView(CharacterBody3D actor,PetState state)=>new{phase=courtship.Phase(actor,state),flowers=courtship.IsBlooming(actor),
        paired=courtship.IsPaired(actor),lastEvent=courtship.LastEvent,started=courtship.BloomsStarted,resumed=courtship.BloomsResumed,
        expired=courtship.BloomsExpired,pairs=courtship.PairsStarted,cancelledPairs=courtship.PairsCancelled,eggs=courtship.EggsLaid};
    private System.Collections.Generic.Dictionary<string,object> NavigationDiagnostics
    {
        get
        {
            var rows=new System.Collections.Generic.Dictionary<string,object>
            {
                ["main"]=new{owner=conflicts.Uses(friend) ? "Conflict" : tag.Uses(friend) ? "Tag" : together.Uses(friend) ? "Together" : companionWalk.Uses(friend) ? "CompanionWalk" : moriAutonomy.Leisure.Active ? "Leisure" : "Wander",activity=MainActivity.Coordinator.SelectedActivity?.ToString() ?? "None",
                    wander=moriAutonomy.Wander.Diagnostic("Wander",MainLayer.Motion.BlockedTime),leisure=moriAutonomy.Leisure.Diagnostic(),
                    reservations=Reservations.Diagnostic("main"),heldItems=HeldItems(friend),shared=SharedSessionDiagnostic("main"),
                    visual=ImportedTamagochi.VisualSnapshot(friendArt,friend,MainLayer.Motion.AirPhase),courtship=CourtshipView(friend,pet),conflict=ConflictView("main",pet),reconciliation=ReconciliationView("main",pet)}
            };
            foreach(var egg in GardenResidents.Where(e=>e.Tamagochi!=null))
                rows[egg.Data.Id]=new{owner=conflicts.Uses(egg) ? "Conflict" : tag.Uses(egg) ? "Tag" : together.Uses(egg) ? "Together" : companionWalk.Uses(egg) ? "CompanionWalk" : egg.LeisureExecutor.Active ? "Leisure" : "Wander",activity=egg.ActivityAdapter.Coordinator.SelectedActivity?.ToString() ?? "None",
                    wander=egg.Wander.Diagnostic("Wander",egg.Motion.BlockedTime),leisure=egg.LeisureExecutor.Diagnostic(),
                    reservations=Reservations.Diagnostic(egg.Data.Id),heldItems=HeldItems(egg),shared=SharedSessionDiagnostic(egg.Data.Id),
                    visual=ImportedTamagochi.VisualSnapshot(egg.Art,egg,egg.Motion.AirPhase),courtship=CourtshipView(egg,egg.Tamagochi!),conflict=ConflictView(egg.Data.Id,egg.Tamagochi!),reconciliation=ReconciliationView(egg.Data.Id,egg.Tamagochi!)};
            if(expeditionTeam!=null)foreach(var member in expeditionTeam.Members)
                rows[member.Pet.Id]=member.NavigationView(Reservations.Diagnostic(member.Pet.Id),expeditionTeam.LifecycleDiagnostic(member.Pet.Id));
            return rows;
        }
    }
    private System.Collections.Generic.Dictionary<string,CasualSocialDiagnostic> CasualSocialDiagnostics=>
        pet.GardenEggs.Where(e=>e.Hatched && e.Tamagochi!=null).Select(e=>e.Id).Prepend("main").ToDictionary(id=>id,id=>casualSocial.Diagnostic(id));
    private System.Collections.Generic.Dictionary<string,CompanionWalkDiagnostic> CompanionWalkDiagnostics=>
        pet.GardenEggs.Where(e=>e.Hatched && e.Tamagochi!=null).Select(e=>e.Id).Prepend("main").ToDictionary(id=>id,id=>companionWalk.Diagnostic(id) with {Tag=tag.Describe(id)});
    internal bool GardenWateringUses(CharacterBody3D actor)=>CanInGarden?.IsUsing(actor)==true;
    // Navigation scenarios measure plain Wander, so they can hold the coordinator off.
    private bool navigationWanderOnly;
    // U.8.3а: the autonomy environment of this area for a resident (residents live only in Mori Garden).
    // U.8.5в: the area's environment, the same for every Tamagochi in it (the navigation fixture suspends its
    // coordinator: GardenGame.navigationWanderOnly).
    internal TamagochiAutonomyEnvironment TamagochiEnvironment=>TamagochiAutonomyEnvironment.For(zone,navigationWanderOnly);
    // U.8.4д: the player's position now (the live leader of a call), for every Tamagochi's frame.
    internal Vector3 PlayerPosition=>player.Position;
    // U.8.4г (decision 1): the ground filter of an area, a service of the environment for every Tamagochi
    // (and the player's own walk): Mori Garden keeps a point out of the pond (unless water is allowed),
    // the trees and the kitchen; Coastal Cove on its land; other areas inside their circle.
    internal Vector3 KeepInZone(GardenZone area,Vector3 point,bool allowWater=false,bool allowFeeder=false)
    {
        if (ArrivalSites.Of(area) is {} arrival) return arrival.Constrain(point);
        point.Y = 0;
        if (area==GardenZone.Expedition) return point; // Physical cliffs bound expedition terrain.
        if (area==GardenZone.Village) return VillageArt.Keep(point);
        if (area==GardenZone.MarbleIsle)return MarbleIsle.Keep(point);
        if (area==GardenZone.CoastalCove)
        {
            point=new(Mathf.Clamp(point.X,-29,29),0,Mathf.Clamp(point.Z,-22,22));
            return allowWater ? point : CoastalCove.LandPoint(point);
        }
        // The plaza is a rectangular hall: free up to its walls and the pots, so every corner can be walked into.
        if (area==GardenZone.Lobby) return new(Mathf.Clamp(point.X,-12.2f,12.2f),0,Mathf.Clamp(point.Z,-11.5f,11.5f));
        if (area != GardenZone.Garden)
            return point.Length() > 11.7f ? point.Normalized()*11.7f : point;
        point.X = Mathf.Clamp(point.X,GardenArt.GardenMinX,GardenArt.GardenHalfWidth);
        point.Z = Mathf.Clamp(point.Z,GardenArt.RearBoundary+.20f,GardenArt.GardenHalfDepth);
        Vector3 pond = GardenArt.Pond;
        Vector3 fromPond = point - pond;
        if (!allowWater && fromPond.Length() < GardenArt.PondRadius+.3f)
            point = pond + (fromPond.LengthSquared() < .001f ? Vector3.Right : fromPond.Normalized()) * (GardenArt.PondRadius+.3f);
        foreach (var tree in GardenTrees.Where(tree=>!tree.IsFeeder))
            point=AvoidCircle(point,tree.Position,.90f*tree.Scale.X);
        if (!allowFeeder) point = AvoidCircle(point, kitchen, 1.35f);
        return point;
    }
    // The current area's filter (the player's walk, set-down spots, Mori's area changes).
    private Vector3 KeepInGarden(Vector3 point, bool allowWater = false,bool allowFeeder=false)=>KeepInZone(zone,point,allowWater,allowFeeder);

    private static Vector3 AvoidCircle(Vector3 point, Vector3 center, float radius)
    {
        Vector3 offset = point-center; offset.Y=0;
        return offset.Length() >= radius ? point : center + (offset.LengthSquared() < .001f ? Vector3.Right : offset.Normalized()) * radius;
    }
    private bool GardenActivitiesEnabled=>!navigationWanderOnly && zone is GardenZone.Garden or GardenZone.CoastalCove or GardenZone.MarbleIsle or GardenZone.Village;
    private void RebindGardenExecutors(string id,PetState updated)
    {
        if(!GardenActivitiesEnabled)return;
        CharacterBody3D? actor=id=="main" ? friend : GardenResidents.FirstOrDefault(e=>e.Data.Id==id);
        if(actor==null)return;Node3D art=actor is GardenEgg egg ? egg.Art : friendArt;
        AdapterFor(actor).RebindState(updated);
        foreach(var toy in GardenToys)toy.RebindPlayer(actor,updated,art);
        CanInGarden?.RebindPlayer(actor,updated,art);
        ballGame.RebindPlayer(actor,updated,art);musicGroup.RebindPlayer(actor,updated,art);
        introductions.RebindPlayer(actor,updated,art);
        casualSocial.RebindPlayer(actor,updated,art);
        tag.Rebind(actor,updated,art);together.Rebind(actor,updated,art);
        conflicts.Rebind(actor,updated,art);
        companionWalk.RebindPlayer(actor,updated,art);
        sharedRest.RebindPlayer(actor,updated,art);
        if(care.Uses(actor))CancelSharedFor(actor,"Care participant rebound");
    }
    internal System.Guid ActionSession=>Reservations.SessionId;
    private GardenActivityAdapter MainActivity=>mainActivity ??=new(friend,()=>friendArt,moriAutonomy.Interests,moriAutonomy.Rest,moriAutonomy.Leisure,MainLayer.Motion,"main",ActionSession);
    private GardenRhythmContext EditorRhythmContext=>new(pet.GardenSeconds,travel.AreaId(zone),"main",GardenActivitiesEnabled);
    // Adapters keep the context between frames; toys are enumerated from the current index
    // when used, so a toy freed since the last frame is never touched.
    private System.Collections.Generic.IEnumerable<ToyCar> LiveGardenToys(){foreach(var toy in GardenToys)if(IsInstanceValid(toy))yield return toy;}
    internal GardenActivityContext ActivityContext=>new(world,zone==GardenZone.Garden,travel.AreaId(zone),FruitSlots(),LiveGardenToys(),activityClaims,SocialActivityTargets,StartSocialActivity,pet.GardenSeconds,GardenActivitiesEnabled);
    private GardenActivityAdapter AdapterFor(CharacterBody3D actor)=>actor is GardenEgg egg ? egg.ActivityAdapter : MainActivity;
    internal TamagochiIndividualAction? IndividualActionFor(CharacterBody3D actor)=>
        GardenActivitiesEnabled && (actor==friend || actor is GardenEgg) ? AdapterFor(actor).Individual : null;
    private System.Collections.Generic.IReadOnlyList<TamagochiIntroductions.Candidate> BallInviteCandidates()=>
        SocialCandidates(true,false).Where(c=>
        {
            var selector=AdapterFor(c.Actor).Coordinator;
            return c.Pet.WantsPlay(pet.GardenSeconds) && (selector.CanJoinSocial || selector.Interruptibility==ActivityInterruptibility.LongOptional);
        }).ToArray();
    // Whoever plays now will want something else for a while afterwards (PetState.WantsPlay).
    private void NotePlay()
    {
        foreach(var layer in GardenTamagochi())if(layer.State is {} state && (tag.Uses(layer.Body) || ballGame.Uses(layer.Body) || together.Uses(layer.Body) || GardenToys.Any(t=>t.PlayedBy(layer.Body))))state.PlayedAt=pet.GardenSeconds;
    }
    private bool SocialLeaseable(TamagochiIntroductions.Candidate c)=>AdapterFor(c.Actor).Coordinator.CanJoinSocial && socialReactions.Policy.CanReceive(c.Id);
    private int SocialActivityTargets(CharacterBody3D actor)
    {
        if(!LivingGarden)return 0;
        var raw=SocialCandidates(true,false);var self=raw.FirstOrDefault(c=>c.Actor==actor);if(self==null)return 0;
        var peers=raw.Where(c=>c.Actor!=actor && SocialLeaseable(c)).ToArray();
        int count=peers.Count(c=>introductions.CanStart(pet,self,c));
        if(peers.Any(c=>CarePair(self,c)))count++;
        if(peers.Any(c=>TagAvailable(self,c)))count++;
        count+=peers.Count(c=>InvitationAvailable(self,c) && casualSocial.CanStart(pet,self,c,CasualReady(self,initiator:true),CasualReady(c),allowReconciliation:true));
        count+=peers.Count(c=>InvitationAvailable(self,c) && companionWalk.CanStart(pet,self,c,CasualReady(self,initiator:true),CasualReady(c)));
        count+=peers.Count(c=>InvitationAvailable(self,c) && sharedRest.CanStart(pet,self,c,CasualReady(self,initiator:true),CasualReady(c)));
        var props=GardenToys.Where(t=>activityClaims.Free(t,actor)).ToArray();
        count+=musicGroup.JoinTargetCount(pet,self,BallParticipants(),props);
        if(props.Any(t=>t.IsBeachBall && t.Available(actor,self.Pet) && AdapterFor(actor).CanUseTarget(t)))
            count+=peers.Count(c=>c.Pet.Fun<100 && c.Actor.Position.DistanceTo(actor.Position)<5 &&
                pet.SocialLink(self.Id,c.Id) is {Met:true} link && link.ScoreFrom(self.Id)>=0);
        return count;
    }
    private bool TagAvailable(TamagochiIntroductions.Candidate a,TamagochiIntroductions.Candidate b)=>
        a.Actor!=b.Actor && a.Pet.WantsPlay(pet.GardenSeconds) && b.Pet.WantsPlay(pet.GardenSeconds) && tag.Available(pet,a,b) && InvitationAvailable(a,b) && CasualReady(a,initiator:true) && CasualReady(b);

    private bool InviteTag(TamagochiIntroductions.Candidate a,TamagochiIntroductions.Candidate b)
    {
        if(!TagAvailable(a,b))return false;
        var permission=socialReactions.Invite(pet,a,b,true,true,play:true);
        if(permission==null)return false;
        if(!tag.Start(pet,a,b,LayerOf(a.Actor)!.Motion,LayerOf(b.Actor)!.Motion,
            (x,y)=>CompleteSocialReaction(permission,x,y)))return false;
        socialReactions.Began(pet,a,b,permission);
        return true;
    }
    private bool StartTogether(TamagochiIntroductions.Candidate self,System.Collections.Generic.IEnumerable<TamagochiIntroductions.Candidate> raw)
    {
        if(zone!=GardenZone.Garden || !CasualReady(self,initiator:true))return false;
        var others=raw.Where(c=>c.Actor!=self.Actor && SocialLeaseable(c) && InvitationAvailable(self,c) && CasualReady(c)).ToArray();
        return others.Length>=TamagochiTogetherPlan.Fewest-1 && together.TryStart(pet,self,others,c=>LayerOf(c.Actor)?.Motion,GardenIsDark(),MeadowWeather.OverGarden && MeadowWeather.Sky is SkyKind.Rain or SkyKind.Storm);
    }
    private bool StartSocialActivity(CharacterBody3D actor)=>StartSocialActivity(actor,null);
    // with: only with this partner (G.8A: two Pets that have just made up).
    private bool StartSocialActivity(CharacterBody3D actor,string? with)
    {
        socialStartAttempts++;
        var raw=SocialCandidates(true,false);if(with!=null)raw=raw.Where(c=>c.Actor==actor || c.Id==with).ToArray();var self=raw.FirstOrDefault(c=>c.Actor==actor);if(self==null)return false;
        if(with==null && TryCare(self,raw))return true;
        var eligible=raw.Where(c=>c.Actor!=actor && SocialLeaseable(c) && introductions.CanStart(pet,self,c)).ToList();
        while(eligible.Count>0)
        {
            string? chosen=self.Pet.SocialSelection.Select(pet,self.Id,self.Pet,eligible.Select(c=>new SocialPartnerCandidate(c.Id,c.Actor.Position.DistanceTo(actor.Position))),"Introduction",false);
            var peer=eligible.FirstOrDefault(c=>c.Id==chosen);if(peer==null)break;
            eligible.Remove(peer);
            if(SocialLeaseable(peer) && introductions.TryStart(pet,self,peer))
            {firstIntroductionStarts++;return true;}
        }
        var props=GardenToys.Where(t=>activityClaims.Free(t,actor)).ToArray();
        var socialBall=props.Where(t=>t.IsBeachBall && t.Available(actor,self.Pet) && AdapterFor(actor).CanUseTarget(t)).ToArray();
        if(with==null && socialBall.Length>0 && self.Pet.WantsPlay(pet.GardenSeconds) && TamagochiToyAutonomy.For(self.Pet).Random.NextDouble()<.30 && AdapterFor(actor).TrySocialBall())return true;
        if(with==null && musicGroup.TryJoin(pet,BallParticipants(),new[]{self},props)){musicJoinStarts++;return true;}
        if(with==null && self.Pet.WantsPlay(pet.GardenSeconds) && together.Due(pet.GardenSeconds) && together.Feels() && StartTogether(self,raw))return true;
        var players=raw.Where(c=>TagAvailable(self,c)).ToList();
        bool StartTag()
        {
            string? selected=self.Pet.SocialSelection.Select(pet,self.Id,self.Pet,
                players.Select(c=>new SocialPartnerCandidate(c.Id,c.Actor.Position.DistanceTo(actor.Position))),"Tag");
            return players.FirstOrDefault(c=>c.Id==selected) is {} partner && InviteTag(self,partner);
        }
        var rests=raw.Where(c=>c.Actor!=actor && InvitationAvailable(self,c) && sharedRest.CanStart(pet,self,c,CasualReady(self,initiator:true),CasualReady(c))).ToList();
        bool StartRest()
        {
            rests.RemoveAll(c=>!InvitationAvailable(self,c));if(rests.Count==0)return false;
            string? id=self.Pet.SocialSelection.Select(pet,self.Id,self.Pet,rests.Select(c=>new SocialPartnerCandidate(c.Id,c.Actor.Position.DistanceTo(actor.Position))),"SharedRest");
            var peer=rests.FirstOrDefault(c=>c.Id==id);if(peer==null)return false;
            TamagochiMotion Motion(CharacterBody3D body)=>LayerOf(body)!.Motion;
            var permission=RequestSocial(self,peer);if(permission==null)return false;
            if(!sharedRest.TryStart(pet,self,peer,Motion(actor),Motion(peer.Actor),CasualReady(self,initiator:true),CasualReady(peer),(a,b)=>CompleteSocialReaction(permission,a,b)))return false;
            try{socialReactions.Began(pet,self,peer,permission);return true;}
            catch{sharedRest.Cancel(reason:"Reservation failed",outcome:TamagochiActionOutcome.StartFailed);return false;}
        }
        var greetings=raw.Where(c=>
        {
            if(c.Actor==actor)return false;
            if(greetingAudit!=null)greetingAudit.Candidates++;
            if(!InvitationAvailable(self,c)){greetingAudit?.Reject("Invitation gate");return false;}
            bool canStart=casualSocial.CanStart(pet,self,c,CasualReady(self,initiator:true),CasualReady(c),allowReconciliation:true);
            if(!canStart)greetingAudit?.Reject(casualSocial.LastAvailability);
            return canStart;
        }).ToList();
        if(greetingAudit is {} audit)
        {
            audit.Eligible+=greetings.Count;
            if(greetings.Count>0)audit.Opportunities++;
        }
        var walks=raw.Where(c=>c.Actor!=actor && InvitationAvailable(self,c) && companionWalk.CanStart(pet,self,c,CasualReady(self,initiator:true),CasualReady(c))).ToList();
        bool StartWalk()
        {
            walks.RemoveAll(c=>!InvitationAvailable(self,c));if(walks.Count==0)return false;
            string? id=self.Pet.SocialSelection.Select(pet,self.Id,self.Pet,walks.Select(c=>new SocialPartnerCandidate(c.Id,c.Actor.Position.DistanceTo(actor.Position))),"CompanionWalk");
            var peer=walks.FirstOrDefault(c=>c.Id==id);if(peer==null)return false;
            TamagochiMotion MotionFor(CharacterBody3D body)=>LayerOf(body)!.Motion;
            var permission=RequestSocial(self,peer);if(permission==null)return false;
            if(!companionWalk.TryStart(pet,self,peer,MotionFor(self.Actor),MotionFor(peer.Actor),CasualReady(self,initiator:true),CasualReady(peer),onCompleted:(a,b)=>CompleteSocialReaction(permission,a,b)))return false;
            try
            {
                socialReactions.Began(pet,self,peer,permission);
                foreach(var c in new[]{self,peer})LayerOf(c.Actor)?.Autonomy.Wander.ClearRoute();
                return true;
            }
            catch{companionWalk.Cancel(reason:"Reservation failed",outcome:TamagochiActionOutcome.StartFailed);return false;}
        }
        bool StartGreeting()
        {
            greetings.RemoveAll(c=>!InvitationAvailable(self,c));if(greetings.Count==0)return false;
            string? chosen=self.Pet.SocialSelection.Select(pet,self.Id,self.Pet,greetings.Select(c=>new SocialPartnerCandidate(c.Id,c.Actor.Position.DistanceTo(actor.Position))),"CasualGreeting");
            var peer=greetings.FirstOrDefault(c=>c.Id==chosen);
            if(greetingAudit!=null)greetingAudit.Choices++;
            var permission=peer==null ? null : RequestSocial(self,peer);
            if(peer!=null && greetingAudit is {} audit)
            {
                if(socialReactions.Policy.RecipientResponded)audit.Invitations++;
                if(permission!=null)audit.Accepted++;
                else if(socialReactions.Policy.RecipientResponded)audit.Refused++;
                if(permission==null)audit.Reject(socialReactions.Policy.LastReception?.Reason ?? "No invitation");
            }
            if(peer!=null && permission!=null && casualSocial.TryStart(pet,self,peer,CasualReady(self,initiator:true),CasualReady(peer),(a,b)=>CompleteSocialReaction(permission,a,b),allowReconciliation:permission.Reconciliation))
            {
                try{socialReactions.Began(pet,self,peer,permission);casualStarts++;return true;}
                catch{casualSocial.Cancel(reason:"Reservation failed",outcome:TamagochiActionOutcome.StartFailed);return false;}
            }
            return false;
        }
        var available=new System.Collections.Generic.List<TamagochiSocialActivityKind>();
        if(players.Count>0)available.Add(TamagochiSocialActivityKind.Tag);
        if(greetings.Count>0)available.Add(TamagochiSocialActivityKind.Greeting);
        if(walks.Count>0)available.Add(TamagochiSocialActivityKind.Walk);
        if(rests.Count>0)available.Add(TamagochiSocialActivityKind.Rest);
        var ordered=TamagochiSocialActivityChoice.Order(self.Pet,available,self.Pet.SocialSelection.RandomFor(self.Id),out var scores);
        System.Collections.Generic.List<string>? attempts=null;
        System.Collections.Generic.List<string>? starts=null;
        if(greetingAudit is {} draws)
        {
            attempts=new();starts=new();
            draws.SubtypeDraws.Add(new{Time=pet.GardenSeconds,Actor=self.Id,Partners=greetings.Select(c=>c.Id).ToArray(),
                Weights=scores.ToDictionary(row=>row.Option.ActionId,row=>row.FinalScore),
                Order=ordered.Select(kind=>kind.ToString()).ToArray(),Attempts=attempts,Starts=starts});
        }
        foreach(var kind in ordered)
        {
            attempts?.Add(kind.ToString());
            if(!(kind switch { TamagochiSocialActivityKind.Greeting=>StartGreeting(),
                TamagochiSocialActivityKind.Tag=>StartTag(), TamagochiSocialActivityKind.Walk=>StartWalk(),_=>StartRest() }))continue;
            starts?.Add(kind.ToString());
            var selected=scores.First(row=>row.Option.ActionId==kind.ToString()).Option;
            self.Pet.RecordGardenDecision(GardenDecisionStage.Social,new("Social activity subtype",
                new(selected,"First successful start in weighted order: "+string.Join(", ",ordered)),
                System.Array.AsReadOnly(scores.ToArray()),Measure:"Relative weight without replacement"));
            return true;
        }
        return false;
    }
}
