using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// Keeping together on the way: who falls behind comes after, who is far away calls, who has no way stays where it is safe.
// And the gathering: before a change of place, a scene or a camp everybody comes to the player first.
internal sealed partial class ExpeditionTeam
{
    internal const float Gathered=5.5f;
    internal CampLife? Camp { get; private set; }
    internal bool Gathering { get; private set; }
    private ExpeditionOrder before;
    internal void BeginGathering(string why)
    {
        if(Gathering || Ended)return;
        Gathering=true;before=Order;Order=ExpeditionOrder.Follow;Plays=false;Message=why;
        if(Photo.Active)Photo.Cancel();if(Hide.Active)Hide.Cancel("The team gathers");
        Discoveries.CancelAll("gathering");
        foreach(var m in Members)m.Follow.TryAgain();
    }
    internal void EndGathering(bool arrived)
    {
        if(!Gathering)return;
        Gathering=false;Plays=Camp==null;if(!arrived){Order=before;if(before==ExpeditionOrder.Wait)anchor=nav.Nearest(lastPlayer);Message=before==ExpeditionOrder.Wait ? "Wait here · Exploring nearby" : "Follow · Travelling together";}
    }
    internal bool Assembled(ExpeditionCompanion m,Vector3 player)=>m.Held || !m.InFlight && !m.Crossing && !m.ControllingWaterGoal && !m.MotionForCheck.Airborne &&
        ExpeditionCompanion.Flat(m.Body.Position,player)<Gathered && Mathf.Abs(m.Body.Position.Y-player.Y)<2.4f && nav.Water.Depth(new(m.Body.Position.X,m.Body.Position.Z))<.02f;
    internal IEnumerable<ExpeditionCompanion> Missing(Vector3 player)=>Members.Where(m=>!Assembled(m,player));

    private void StepFollowing(ExpeditionCompanion m,Vector3 player,float moved,float dt)
    {
        var follow=m.Follow;var state=m.Pet.State;
        if(m.Held || m.InFlight){follow.Reset();return;}
        float distance=ExpeditionCompanion.Flat(m.Body.Position,player);var reach=ExpeditionFollowing.Reach(state);var was=follow.Stage;
        bool crossing=m.ControllingWaterGoal || m.Crossing;
        bool blocked=!crossing && m.Intent==ExpeditionIntent.Follow && m.NavigationFailure>5;
        if(crossing && was==FollowStage.Cut)follow.TryAgain();
        follow.Step(dt,distance,reach,Order==ExpeditionOrder.Wait || Camp!=null,blocked,moved);
        if(follow.Stage==FollowStage.Cut && was!=FollowStage.Cut)m.StayInSafety(nav);
        else if(Order==ExpeditionOrder.Follow && Camp==null && !crossing)
        {
            // Whatever pleasant thing it was at, being left alone is worse. Only the exhausted go on sleeping.
            bool lost=Gathering ? distance>Gathered-1 : follow.Stage==FollowStage.Calling && !TamagochiDecisionEngine.CriticalNeed(state);
            bool idle=m.Intent is ExpeditionIntent.Rest or ExpeditionIntent.Sleep or ExpeditionIntent.Social || Gathering && m.Play!=null;
            if(lost && idle && follow.Stage!=FollowStage.Cut && !m.AnsweringCall && !m.Layer.PlayerCareActive)
            {
                m.Cancel(TamagochiActionOutcome.Interrupted,Gathering ? "The team gathers" : "Left behind");m.Partner=null;
                m.SetIntent(ExpeditionIntent.Follow,Formation(m,player),10);
            }
            else if(was==FollowStage.Cut && follow.Stage!=FollowStage.Cut && !m.Busy)m.SetIntent(ExpeditionIntent.Follow,Formation(m,player),10);
        }
        if(follow.CallsNow)m.CryOut();
    }
    // Where the thoughts of a companion turn round: the player, the place it waits at, or where it is stuck.
    private Vector3 Centre(ExpeditionCompanion m,Vector3 player)=>Order==ExpeditionOrder.Wait ? anchor : m.Follow.Stage==FollowStage.Cut ? m.Body.Position : player;
    internal bool MayFollow(ExpeditionCompanion m)=>Camp==null && Order==ExpeditionOrder.Follow && m.Follow.Stage!=FollowStage.Cut;
    internal bool MustFollow(ExpeditionCompanion m)=>MayFollow(m) && (Gathering || playerSpeed>1.2f);
}
