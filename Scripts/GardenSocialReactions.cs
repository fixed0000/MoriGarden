using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// Presentation and occasional Wander goal filtering, never an independent mover or activity owner.
internal sealed class GardenSocialReactions
{
    internal readonly TamagochiSocialReactions Policy=new();
    private sealed record Decline(TamagochiIntroductions.Candidate Receiver,Vector3 Away,double Until);
    private sealed class AvoidState
    {
        internal double NextScan,Until,NextAvoid;
        internal Vector3 Goal;
    }
    private readonly Dictionary<string,Decline> declines=new(StringComparer.Ordinal);
    private readonly Dictionary<string,AvoidState> avoids=new(StringComparer.Ordinal);
    internal Action<string,string>? Declined; // G.8: repeated requests after a refusal are too much attention
    internal int Accepted {get;private set;}
    internal int Refused {get;private set;}
    internal int Avoided {get;private set;}
    internal int Reconciled {get;private set;}
    internal SocialContactPermission? Invite(PetState root,TamagochiIntroductions.Candidate a,TamagochiIntroductions.Candidate b,bool freeA,bool freeB,bool play=false)
    {
        var permission=Policy.Invite(root,a.Id,a.Pet,b.Id,b.Pet,freeA,freeB,a.Pet.SocialSelection.RandomFor(a.Id),b.Pet.SocialSelection.RandomFor(b.Id),play ? TamagochiTagPolicy.Willingness(b.Pet) : 1,play);
        if(permission!=null)return permission;
        if(!Policy.RecipientResponded)return null;
        Refused++;Declined?.Invoke(a.Id,b.Id);
        // No ownership is acquired and no movement starts. Protected recipients do not animate a refusal.
        if(freeB)ShowDecline(root,a,b);
        return null;
    }
    internal void ShowDecline(PetState root,TamagochiIntroductions.Candidate a,TamagochiIntroductions.Candidate b)
    {
        if(b.Pet.CanAct && !b.Pet.Mood.Sleeping)
        {
            var away=b.Actor.Position-a.Actor.Position;away.Y=0;
            declines[b.Id]=new(b,away.Normalized(),root.GardenSeconds+1.2);
            while(declines.Count>16)declines.Remove(declines.MinBy(x=>x.Value.Until).Key);
        }
    }
    internal void Began(PetState root,TamagochiIntroductions.Candidate a,TamagochiIntroductions.Candidate b,SocialContactPermission permission)
    {
        Accepted++;
        foreach(var pair in new[]{(a,b),(b,a)})
        {
            var response=TamagochiSocialReactions.Evaluate(root,pair.Item2.Id,pair.Item1.Id,pair.Item1.Pet,true);
            ImportedTamagochi.Attend(pair.Item1.Art,this,pair.Item2.Actor.Position+Vector3.Up*.25f,55);
            if(response.Response==SocialResponse.Friendly || permission.Reconciliation)
                pair.Item1.Pet.Mood.React(permission.Reconciliation ? TamagochiEmotion.Curious : TamagochiEmotion.Happy,
                    permission.Reconciliation ? .18f : .32f,2.5f,"social-welcome",26);
        }
    }
    internal bool Completed(PetState root,SocialContactPermission permission,TamagochiIntroductions.Candidate a,TamagochiIntroductions.Candidate b)
    {
        if(!Policy.Complete(permission,root,a.Id,b.Id))return false;
        Reconciled++;
        a.Pet.Mood.React(TamagochiEmotion.Happy,.18f,3,"social-reconciliation",26);
        b.Pet.Mood.React(TamagochiEmotion.Happy,.18f,3,"social-reconciliation",26);return true;
    }
    internal void Advance(float dt,PetState root,Func<TamagochiIntroductions.Candidate,bool> free)
    {
        Policy.Clock(root.GardenSeconds);
        foreach(var entry in declines.ToArray())
        {
            var d=entry.Value;
            if(root.GardenSeconds>=d.Until || !GodotObject.IsInstanceValid(d.Receiver.Actor) || !GodotObject.IsInstanceValid(d.Receiver.Art) || !free(d.Receiver))
            {declines.Remove(entry.Key);continue;}
            var body=d.Receiver.Actor;var away=d.Away;
            body.Rotation=new(0,Mathf.LerpAngle(body.Rotation.Y,Mathf.Atan2(away.X,away.Z),1-Mathf.Exp(-4*dt)),0);
        }
    }
    internal Vector3 WanderGoal(PetState root,TamagochiIntroductions.Candidate self,Vector3 original,TamagochiWander route,Func<IEnumerable<TamagochiIntroductions.Candidate>> peers,Func<bool> free)
    {
        Policy.Clock(root.GardenSeconds);
        if(TamagochiCompanionWalkPolicy.Critical(self.Pet))return original;
        if(!avoids.TryGetValue(self.Id,out var state))
        {
            if(avoids.Count>=64)avoids.Remove(avoids.First().Key);
            avoids[self.Id]=state=new();
        }
        if(state.Until>Policy.Now)return state.Goal;
        if(state.NextScan>Policy.Now || state.NextAvoid>Policy.Now)return original;
        state.NextScan=Policy.Now+1;if(!free())return original;
        foreach(var peer in peers().Where(p=>p.Id!=self.Id && GodotObject.IsInstanceValid(p.Actor)).OrderBy(p=>p.Actor.Position.DistanceSquaredTo(self.Actor.Position)))
        {
            var offset=peer.Actor.Position-self.Actor.Position;offset.Y=0;
            if(offset.LengthSquared()>3.24f || offset.LengthSquared()<.05f)continue;
            var toward=original-self.Actor.Position;toward.Y=0;
            if(toward.Dot(offset)<=0)continue; // Already heading away: do not redirect an ordinary walk.
            float chance=TamagochiSocialReactions.AvoidanceProbability(root,self.Id,self.Pet,peer.Id);
            if(chance<=0 || !TamagochiCasualSocial.Visible(self.Actor,peer.Actor))continue;
            state.NextAvoid=Policy.Now+35;
            if(self.Pet.SocialSelection.RandomFor(self.Id).NextDouble()>=chance)return original;
            foreach(float turn in new[]{0f,.65f,-.65f})
            {
                var goal=self.Actor.Position-offset.Normalized().Rotated(Vector3.Up,turn)*1.3f;
                var probe=TamagochiGroundNavigation.CheckPoint(self.Actor,goal,NavigationContext.Garden,self.Actor.Position.Y);
                if(!probe.Ok || TamagochiGroundNavigation.CheckSegment(self.Actor,self.Actor.Position,probe.Floor,NavigationContext.Garden)!=GroundRejection.None)continue;
                route.ClearRoute();state.Goal=probe.Floor;state.Until=Policy.Now+2;Avoided++;
                return state.Goal;
            }
            return original;
        }
        return original;
    }
    internal void ClearPresentation(){declines.Clear();avoids.Clear();}
}
