using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pet=Mori.TamagochiIntroductions.Candidate;

namespace Mori;

// G.8A: the garden lets a Pet notice the one it has quarrelled with. Now and then it looks over once and decides, by
// its character, the relationship, the cause, its mood and the time that has passed, whether to go and make up.
public partial class GardenGame
{
    private float peaceScan;
    private bool grievancesAdopted;
    private Pet? togetherA,togetherB;
    private double togetherUntil;
    internal readonly SortedDictionary<string,int> PeaceOccasions=new(StringComparer.Ordinal);
    private void CountPeace(string kind)=>PeaceOccasions[kind]=PeaceOccasions.GetValueOrDefault(kind)+1;
    // The rest between two dances and other optional doings is over, and nothing else owns the Pet.
    private bool FreeForPeace(Pet c)=>AdapterFor(c.Actor).Coordinator.CanJoinSocial && !conflicts.Involves(c.Actor) && ConflictReady(c) &&
        LayerOf(c.Actor)!.Autonomy is {DanceWatcher.Watching:false,DrawingWatcher.Watching:false};
    // The one somebody comes to: a stroll or a rest just begun is no reason to leave the other standing there.
    private bool ListensForPeace(Pet c)=>FreeForPeace(c) || !conflicts.Involves(c.Actor) && ConflictReady(c) &&
        LayerOf(c.Actor)!.Autonomy is {DanceWatcher.Watching:false,DrawingWatcher.Watching:false} &&
        AdapterFor(c.Actor).Coordinator is {Interruptibility:not ActivityInterruptibility.Atomic,SelectedActivity:null or TamagochiActivity.Wander or TamagochiActivity.Leisure};
    // Still about: awake, on its feet and not carried. Busy with something of its own is no reason to turn back.
    private bool AboutForPeace(Pet c)=>TamagochiConflicts.Valid(c) && TamagochiConflictPolicy.Ready(c.Pet) && LayerOf(c.Actor) is {Held:false,InFlight:false} && !conflicts.Involves(c.Actor);

    private void AdvanceReconciliation(float dt)
    {
        ContinueTogether();
        peaceScan-=dt;if(peaceScan>0)return;peaceScan=1;
        if(!grievancesAdopted){grievancesAdopted=true;AdoptGrievances();}
        if(pet.SocialLinks.TrueForAll(l=>l.Grievance==null))return;
        foreach(var link in pet.SocialLinks)
            if(link.Grievance is {} old && pet.GardenSeconds-old.At>=TamagochiReconciliationPolicy.Fade(old))
            {link.Grievance=null;CountPeace("Faded by itself");}
        var about=SocialCandidates(true,false).Where(AboutForPeace).ToArray();
        foreach(var link in pet.SocialLinks.ToArray())
        {
            if(link.Grievance is not {} g || g.Attempts>=TamagochiReconciliationPolicy.MaxAttempts || pet.GardenSeconds<g.RetryAt)continue;
            var a=about.FirstOrDefault(c=>c.Id==link.First);var b=about.FirstOrDefault(c=>c.Id==link.Second);
            if(a==null || b==null || !Near(a.Actor.Position,b.Actor.Position,TamagochiReconciliationPolicy.Range) || !TamagochiPerception.SeesPeer(a.Actor,b.Actor))continue;
            // Either of the two may be the first to come over; whoever feels it more strongly looks up first.
            var order=new[]{(Self:a,Peer:b),(Self:b,Peer:a)}.Select(p=>(p.Self,p.Peer,Wish:TamagochiReconciliationPolicy.Desire(pet,p.Self.Id,p.Self.Pet,p.Peer.Id)))
                .Where(p=>p.Wish>0 && FreeForPeace(p.Self)).OrderByDescending(p=>p.Wish).ToArray();
            foreach(var (self,peer,wish) in order)
            {
                if(!conflicts.Memory.FirstTimeIn($"peace|{self.Id}|{peer.Id}",TamagochiReconciliationPolicy.JudgeEvery))continue;
                bool goes=ConflictRandom.NextDouble()<wish;
                CountPeace(goes ? "Went over" : "Not yet");
                conflicts.PeaceOccasion(self.Id,$"Thought of making up with {peer.Id}: {(goes ? "goes over" : "not yet")} (chance {wish:P0})");
                if(goes && BeginReconciliation(self,peer))return;
            }
        }
    }
    private bool BeginReconciliation(Pet self,Pet peer,TamagochiReconciliationReply? forced=null)
    {
        conflicts.ReleaseForPeace=ReleaseForConflict;
        return conflicts.GoToMakeUp(pet,self,peer,ConflictMotion(self),TamagochiReconciliationPolicy.Approach(self.Pet,ConflictRandom),ReleaseForConflict,
            ()=>AboutForPeace(peer),()=>ListensForPeace(peer),
            (who,with)=>MeetForPeace(who,with,forced));
    }
    // The one question of the whole meeting, asked through the usual consent of social activities.
    private TamagochiMeeting? MeetForPeace(Pet who,Pet with,TamagochiReconciliationReply? forced)
    {
        if(!ListensForPeace(with) || pet.SocialLink(who.Id,with.Id,false)?.Grievance is not {} g)return null;
        var permission=socialReactions.Policy.AskForPeace(pet,who.Id,who.Pet,with.Id,with.Pet,ConflictRandom,out var reply,forced);
        var plan=TamagochiReconciliationPolicy.Plan(g.Cause,reply,who.Pet,with.Pet,ConflictRandom);
        return new(pet,plan,ConflictMotion(with),()=>permission!=null && socialReactions.Policy.MadePeace(permission),
            ()=>{if(plan.Accepted && plan.Together){togetherA=who;togetherB=with;togetherUntil=pet.GardenSeconds+6;}});
    }
    // They stayed side by side: whatever they do next is an ordinary social activity with its own invitation.
    private void ContinueTogether()
    {
        if(togetherA is not {} a || togetherB is not {} b)return;
        if(pet.GardenSeconds>togetherUntil || !TamagochiConflicts.Valid(a) || !TamagochiConflicts.Valid(b)){togetherA=togetherB=null;CountPeace("Parted after all");return;}
        if(!CasualReady(a) || !CasualReady(b))return;
        togetherA=togetherB=null;
        CountPeace(StartSocialActivity(a.Actor,b.Id) || StartSocialActivity(b.Actor,a.Id) ? "Went on together" : "Parted after all");
    }
    // Saves of G.8 remember their recent quarrels but not that they are still open.
    private void AdoptGrievances()
    {
        foreach(var link in pet.SocialLinks)
            if(link is {Grievance:null,Met:true} && PetOf(link.First) is {} first && PetOf(link.Second) is {} second)
                link.Grievance=TamagochiReconciliationPolicy.FromMemories(pet,link,first,second);
        PetState? PetOf(string id)=>id=="main" ? pet : pet.GardenEggs.FirstOrDefault(e=>e.Id==id)?.Tamagochi;
    }
    private object ReconciliationView(string id,PetState state)=>conflicts.Reconciliation(pet,id,state);
    private void ResetReconciliation(){togetherA=togetherB=null;peaceScan=0;}
}
