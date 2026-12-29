using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pet=Mori.TamagochiIntroductions.Candidate;

namespace Mori;

// G.8: the garden notices the occasions of a conflict (toys, bumps, too much attention, a bad day, an old
// grudge). Every occasion is judged once by the offended Pet's own character, mood and relationship; most of
// them pass without a word. Nothing here moves, chooses an activity or owns an item.
public partial class GardenGame
{
    private readonly TamagochiConflicts conflicts=new();
    private float conflictScan;
    private Random? conflictRandom;
    private readonly Dictionary<string,float> crowding=new(StringComparer.Ordinal);
    private readonly HashSet<string> close=new(StringComparer.Ordinal);
    private readonly List<(CharacterBody3D A,CharacterBody3D B)> touches=new();
    // For long simulations: how many occasions of every cause were judged, and how many of them for toys were let be.
    internal readonly SortedDictionary<string,int> ConflictOccasions=new(StringComparer.Ordinal);
    private void CountOccasion(string kind)=>ConflictOccasions[kind]=ConflictOccasions.GetValueOrDefault(kind)+1;
    // A stream of its own: judging a conflict never shifts the social, toy or wander choices.
    private Random ConflictRandom
    {
        get
        {
            if(conflictRandom!=null)return conflictRandom;
            int seed=(int)(pet.GardenSeconds*20)%1000003;
            foreach(var link in pet.SocialLinks)foreach(char c in link.First+link.Second)seed=unchecked(seed*31+c);
            return conflictRandom=new(seed);
        }
    }
    private void ConflictTouched(CharacterBody3D a,CharacterBody3D b)=>touches.Add((a,b));
    private bool ConflictReady(Pet c)=>CasualReady(c,continuing:true);
    private TamagochiMotion ConflictMotion(Pet c)=>LayerOf(c.Actor)!.Motion;

    private void AdvanceConflicts(float dt)
    {
        conflicts.Memory.Clock(pet.GardenSeconds);
        socialReactions.Declined ??=conflicts.Memory.Refused;
        conflicts.Advance(dt,pet,ConflictReady,(a,b,plan)=>
        {
            if(plan is TamagochiReconciliationPlan){Save();return;}
            socialReactions.Policy.KeepApart(pet.GardenSeconds,a.Id,b.Id,plan.Mutual ? TamagochiConflictPolicy.MutualCoolness : TamagochiConflictPolicy.SpatCoolness);
            Save();
        });
        AdvanceReconciliation(dt);
        conflictScan-=dt;
        if(conflictScan>0 && touches.Count==0)return;
        float elapsed=.5f-Math.Min(conflictScan,.5f);
        bool full=conflictScan<=0;
        if(full)conflictScan=.5f;
        // Physically able Pets outside shared activities; the free ones are only roaming.
        var able=SocialCandidates(true,false).Where(c=>!conflicts.Involves(c.Actor)).ToArray();
        // Watching a dance or a drawing is a shared moment too, and nobody picks a quarrel beside a performance.
        var stages=GardenTamagochi().Where(c=>c.Autonomy.Leisure is {} l && (l.Dancing.Active || l.Singing.Active || l.Drawing.Active)).Select(c=>c.Body.Position).ToArray();
        var free=able.Where(c=>AdapterFor(c.Actor).Coordinator.CanJoinSocial && LayerOf(c.Actor)!.Autonomy is {DanceWatcher.Watching:false,DrawingWatcher.Watching:false} &&
            !stages.Any(at=>at.DistanceTo(c.Actor.Position)<TamagochiConflictPolicy.PerformancePeace)).ToArray();
        NoticeBumps(free);
        if(!full)return;
        NoticeToys(able,free);
        NoticePairs(free,elapsed);
    }

    private void NoticeBumps(Pet[] free)
    {
        foreach(var (x,y) in touches)
        {
            var a=free.FirstOrDefault(c=>c.Actor==x);var b=free.FirstOrDefault(c=>c.Actor==y);
            if(a==null || b==null)continue;
            float speedA=ConflictMotion(a).GroundSpeed,speedB=ConflictMotion(b).GroundSpeed;
            // One collision is one occasion, however many frames the bodies stay together.
            if(!conflicts.Memory.FirstTime("bump|"+TamagochiConflictMemory.Pair(a.Id,b.Id),3) || Math.Max(speedA,speedB)<.2f)continue;
            var (offended,offender)=speedA<speedB ? (a,b) : (b,a);
            TryConflict(TamagochiConflictCause.Bump,offended,offender);
        }
        touches.Clear();
    }

    // Two occasions with toys. A Pet sees somebody play with a toy it would like, walks over and reaches for it: the
    // owner may object. Or two Pets are after the same free toy: the one that comes second may object.
    private void NoticeToys(Pet[] able,Pet[] free)
    {
        if(free.Length==0)return;
        foreach(var toy in GardenToys)
        {
            // The ball and an ensemble are shared by design; a toy in the player's hands belongs to nobody here.
            if(toy.IsBeachBall)continue;
            var owner=toy.PlayActor is {} player ? musicGroup.Uses(player) ? null : BallParticipants().FirstOrDefault(c=>c.Actor==player) :
                able.FirstOrDefault(c=>Heading(c,toy));
            if(owner==null || conflicts.Involves(owner.Actor))continue;
            bool playing=toy.PlayedBy(owner.Actor);
            foreach(var c in free)
            {
                if(c.Actor==owner.Actor || !toy.UsableBy(c.Pet) || !Near(c.Actor.Position,toy.Position,TamagochiConflictPolicy.WishRange))continue;
                if(!conflicts.Memory.FirstTime($"toy|{c.Id}|{owner.Id}|{toy.GetInstanceId()}",45))continue;
                if(ConflictRandom.NextDouble()>=TamagochiConflictPolicy.WantsItem(c.Pet)){CountOccasion("Left the toy alone");continue;}
                var cause=playing ? TamagochiConflictCause.TakingItem : TamagochiConflictCause.SameToy;
                if(conflicts.GoAfter(pet,cause,c,owner,ConflictMotion(c),ReleaseForConflict,
                    ()=>IsInstanceValid(toy) && (toy.PlayedBy(owner.Actor) || Heading(owner,toy)),(who,with)=>
                {
                    // Judged as it is on arrival: by now the other one may have begun to play.
                    if(toy.PlayedBy(with.Actor))TryConflict(TamagochiConflictCause.TakingItem,with,who,toy);
                    else TryConflict(TamagochiConflictCause.SameToy,who,with);
                }))return;
            }
        }
    }
    private bool Heading(Pet c,ToyCar toy)=>LayerOf(c.Actor)?.Autonomy.Interests is {Busy:true,CanPauseForSocial:true} i && i.Target==toy;

    private void NoticePairs(Pet[] free,float dt)
    {
        for(int i=0;i<free.Length;i++)for(int j=i+1;j<free.Length;j++)
        {
            var a=free[i];var b=free[j];string pair=TamagochiConflictMemory.Pair(a.Id,b.Id);
            float gap=a.Actor.Position.DistanceTo(b.Actor.Position);
            if(gap>TamagochiConflictPolicy.ApartRange){close.Remove(pair);crowding.Remove(pair);continue;}
            foreach(var (self,peer) in new[]{(a,b),(b,a)})
            {
                // Asking again and again after a refusal, or standing at the side of somebody who wants to be alone.
                if(conflicts.Memory.Refusals(peer.Id,self.Id)>=TamagochiConflictPolicy.PesterRefusals &&
                    conflicts.Memory.FirstTime($"ask|{peer.Id}|{self.Id}",TamagochiConflictPolicy.PesterWindow) &&
                    TryConflict(TamagochiConflictCause.Pestering,self,peer))return;
                string key=self.Id+"|"+peer.Id;
                if(!TamagochiConflictPolicy.WantsPeace(self.Pet) || gap>TamagochiConflictPolicy.CrowdingRange){crowding.Remove(key);continue;}
                crowding[key]=crowding.GetValueOrDefault(key)+dt;
                if(crowding[key]<TamagochiConflictPolicy.CrowdingSeconds)continue;
                crowding.Remove(key);
                if(conflicts.Memory.FirstTime("crowd|"+key,120) && TryConflict(TamagochiConflictCause.Pestering,self,peer))return;
            }
            if(gap>TamagochiConflictPolicy.NoticeRange || !close.Add(pair))continue;
            // They have just come close to each other: one look per meeting, whoever is in the worse temper first.
            foreach(var (self,peer) in TamagochiConflictPolicy.Temper(a.Pet).Irritable>=TamagochiConflictPolicy.Temper(b.Pet).Irritable ? new[]{(a,b),(b,a)} : new[]{(b,a),(a,b)})
            {
                if(pet.SocialLink(self.Id,peer.Id,false)?.ScoreFrom(self.Id)<=-10 && TryConflict(TamagochiConflictCause.OldGrudge,self,peer))return;
                if(TamagochiConflictPolicy.InBadMood(self.Pet) && TryConflict(TamagochiConflictCause.BadMood,self,peer))return;
            }
        }
    }
    private static bool Near(Vector3 a,Vector3 b,float range)=>Mathf.Abs(a.Y-b.Y)<.5f && new Vector2(a.X-b.X,a.Z-b.Z).Length()<range;

    // One occasion, one judgement: a single draw decides whether anything is said, a single plan decides all of it.
    private bool TryConflict(TamagochiConflictCause cause,Pet offended,Pet offender,ToyCar? toy=null)
    {
        string refusal=conflicts.Unavailable(pet,offended,offender);
        CountOccasion(cause+(refusal=="" ? "" : ": "+refusal.Split('(')[0].Trim()));
        float chance=refusal=="" ? TamagochiConflictPolicy.Chance(pet,cause,offended.Id,offended.Pet,offender.Id) : 0;
        bool upset=refusal=="" && ConflictRandom.NextDouble()<chance;
        conflicts.Occasion(offended.Id,$"{cause} with {offender.Id}: {(refusal!="" ? refusal : upset ? $"upset (chance {chance:P0})" : $"let it go (chance {chance:P0})")}");
        if(!upset)return false;
        if(BeginConflict(TamagochiConflictPolicy.Plan(pet,cause,offended.Id,offended.Pet,offender.Id,offender.Pet,ConflictRandom),offended,offender,toy))return true;
        CountOccasion(cause+": could not begin");conflicts.Occasion(offended.Id,$"{cause} with {offender.Id}: could not begin ({SharedSessions.LastRefusal})");
        return false;
    }
    private bool BeginConflict(TamagochiConflictPlan plan,Pet offended,Pet offender,ToyCar? toy=null)
    {
        bool plays=toy!=null && toy.PlayedBy(offended.Actor);
        return conflicts.Start(pet,plan,offended,offender,ConflictMotion(offended),ConflictMotion(offender),plays,ReleaseForConflict,
            // The toy stays reserved for its owner until the quarrel is over: arguing does not hand it to anybody.
            action=>{if(toy!=null && IndividualActionFor(offended.Actor) is {} slot)activityClaims.Acquire(toy,offended.Actor,slot.Lifecycle,action);});
    }
    // The previous optional activity ends through its own executor, exactly as for a shared invitation.
    private bool ReleaseForConflict(Pet c)
    {
        AdapterFor(c.Actor).YieldForShared("Conflict with another Pet");
        LayerOf(c.Actor)?.PauseForSocial();
        return IndividualActionFor(c.Actor)?.Lifecycle.Current==null;
    }
    private object ConflictView(string id,PetState state)=>conflicts.Diagnostic(pet,id,state);
    private void ResetConflictSenses(){crowding.Clear();close.Clear();touches.Clear();conflictScan=0;ResetReconciliation();}
}
