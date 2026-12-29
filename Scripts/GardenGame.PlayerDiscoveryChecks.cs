using System;
using System.Linq;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private void CheckPlayerDiscoveryInvitation(ExpeditionTeam team)
    {
        var discoveries=team.Discoveries;
        discoveries.AutoScan=false;
        var item=discoveries.Perception.Interests.First(i=>i.HasImplementedInteraction &&
            i.Definition.Kind==DiscoveryKind.Plant && i.Usable(pet));
        var center=item.GlobalPosition;
        var observer=team.Navigation.Nearest(center+Vector3.Back*2);
        void Prepare()
        {
            discoveries.CancelAll("New invitation fixture");
            for(int i=0;i<team.Members.Count;i++)
            {
                var member=team.Members[i];
                member.Pet.State.Run=i==0 ? 0 : 200;
                member.Pet.State.Energy=member.Pet.State.Fullness=95;
                member.Pet.State.Bond=100;
                member.Pet.State.Curiosity=100;
                member.Pet.State.Initiative=900;
                pet.Expedition.Memory(member.Pet.Id).Objects.Clear();
                member.Body.Position=team.Navigation.Nearest(center+Vector3.Back*(2+i)+Vector3.Right*i);
                member.SetIntent(ExpeditionIntent.Observe,member.Body.Position,60);
            }
        }
        Prepare();
        if(!DiscoverySystem.PlayerInvitationsEnabled)
        {
            if(discoveries.BeginPlayerInvitation(item,observer)!=null)throw new Exception("Disabled player invitation was accepted");
            discoveries.AutoScan=true;
            for(int i=0;i<720;i++)team.Step(1f/60,observer,camera);
            GD.Print("PLAYER_DISCOVERY_INVITATION_DISABLED_OK");
            return;
        }

        int awards=discoveries.StudiesGranted;
        foreach(var member in team.Members)member.Pet.State.Energy=4;
        if(discoveries.BeginPlayerInvitation(item,observer)!=null)
            throw new Exception("Exhausted participants accepted a player invitation");
        Prepare();
        var incumbent=team.Members[0];
        if(!discoveries.Start(incumbent,item,new(DiscoveryChoice.Approach,4,false,false),true) ||
            discoveries.BeginPlayerInvitation(item,observer)!=null ||
            discoveries.Sessions.SingleOrDefault()?.Pet!=incumbent)
            throw new Exception("A player invitation replaced autonomous research");

        Prepare();
        if(discoveries.BeginPlayerInvitation(item,observer)==null)throw new Exception("Pickup fixture could not start");
        var carried=team.Members.First(m=>m.Intent==ExpeditionIntent.Investigate);
        var approach=carried.Action;
        team.Hold(carried);
        team.Step(1f/60,observer,camera);
        if(!carried.Held || approach!=null && carried.Lifecycle.Owns(approach))
            throw new Exception("Pickup did not release the invitation approach");
        carried.EndHeld(team.Navigation.Nearest(observer+Vector3.Right));
        discoveries.TogglePlayerInvitation(observer);
        for(int i=0;i<120;i++)team.Step(1f/60,observer,camera);
        Prepare();
        if(discoveries.BeginPlayerInvitation(item,observer)==null ||
            team.Members.Count(m=>m.Intent==ExpeditionIntent.Investigate)<2 ||
            discoveries.Sessions.Count!=0 || discoveries.Reservations.Count!=0)
            throw new Exception("Eligible team did not approach under the shared invitation");
        discoveries.TogglePlayerInvitation(observer);
        if(team.Members.Any(m=>m.Intent==ExpeditionIntent.Investigate) || discoveries.Reservations.Count!=0)
            throw new Exception("Cancelling the invitation left an approacher or a reservation");

        Prepare();
        if(discoveries.BeginPlayerInvitation(item,observer)==null)throw new Exception("Unavailable-target fixture could not start");
        item.Available=false;
        try{team.Step(1f/60,observer,camera);}
        finally{item.Available=true;}
        if(team.Members.Any(m=>m.Intent==ExpeditionIntent.Investigate) || discoveries.Reservations.Count!=0)
            throw new Exception("An unavailable target left an invitation approach active");

        Prepare();
        if(discoveries.BeginPlayerInvitation(item,observer)==null)throw new Exception("Blocked route fixture could not start");
        var blocked=team.Members.First(m=>m.Intent==ExpeditionIntent.Investigate);
        blocked.UpdateGoal(observer+Vector3.Right*500);
        for(int i=0;i<60 && blocked.Intent==ExpeditionIntent.Investigate;i++)team.Step(1f/60,observer,camera);
        if(blocked.Intent==ExpeditionIntent.Investigate ||
            !team.Members.Any(m=>m!=blocked && m.Intent==ExpeditionIntent.Investigate))
            throw new Exception($"One blocked route did not resolve independently: {blocked.RouteDebug}; "+
                string.Join(", ",team.Members.Select(m=>$"{m.Pet.Id}/{m.Intent}")));

        Prepare();
        if(discoveries.BeginPlayerInvitation(item,observer)==null)throw new Exception("Same-step arrival fixture could not start");
        var contenders=team.Members.Where(m=>m.Intent==ExpeditionIntent.Investigate)
            .OrderBy(m=>m.Pet.Id,StringComparer.Ordinal).ToArray();
        if(contenders.Length<2)throw new Exception("Same-step arrival needs two contenders");
        discoveries.Events.Clear();
        foreach(var contender in contenders)
        {
            contender.Body.Position=contender.Goal;
            contender.Body.ResetPhysicsInterpolation();
        }
        for(int i=0;i<8;i++)team.Step(1f/60,observer,camera);
        var arrivals=discoveries.Events.Where(e=>e.Action=="player invitation arrival").ToArray();
        if(arrivals.Length!=1 || arrivals[0].Pet!=contenders[0].Pet.Id || discoveries.Reservations.Count>1)
            throw new Exception("Two physically eligible bodies did not share one deterministic arrival result");

        int attempts=0;var labels=new System.Collections.Generic.HashSet<string>();
        while(discoveries.StudiesGranted==awards && attempts++<8)
        {
            Prepare();
            if(discoveries.BeginPlayerInvitation(item,observer)==null)throw new Exception("Restarting invitation failed");
            bool resolved=false;
            for(int i=0;i<5400;i++)
            {
                team.Step(1f/60,observer,camera);
                foreach(var live in discoveries.Sessions)labels.Add(DiscoveryPresentation.Label(live));
                if(!resolved && team.Members.Count(m=>m.Intent==ExpeditionIntent.Investigate)<=1)
                {
                    resolved=true;
                    if(discoveries.Sessions.Count>1)throw new Exception("Two participants started individual research");
                }
            }
            if(!resolved || discoveries.Reservations.Count!=0)
                throw new Exception("Invitation did not resolve and release its reservations");
        }
        if(discoveries.StudiesGranted==awards || discoveries.StudiesGranted-awards>2 ||
            discoveries.StaleCompletions!=0 || team.Members.Any(m=>
                (pet.Expedition.Memory(m.Pet.Id).Find(item.Definition.Id)?.Visits ?? 0)>1))
            throw new Exception("The arrival did not produce a single study result per accepted participant");
        // Visual clarity: every label names the object and the Tamagochi, the visible phase shows the
        // object's manner while studying and the outcome after it.
        GD.Print("PLAYER_DISCOVERY_LABELS "+string.Join(" | ",labels.Select(l=>l.Replace("\n"," / "))));
        if(labels.Count==0 || labels.Any(l=>!l.StartsWith(DiscoveryPresentation.Title(item)+" · ") || !team.Members.Any(m=>l.Contains(m.Pet.State.Name))) ||
            !labels.Any(l=>Enum.GetValues<TamagochiFindGesture>().Any(g=>l.EndsWith("\n"+TamagochiFindReactions.Doing(g)) && TamagochiFindReactions.Doing(g)!="Studies it")) ||
            !labels.Any(l=>Enum.GetValues<TamagochiFindFeeling>().Any(f=>l.Contains("\n"+TamagochiFindReactions.Says(f,item.Definition.Kind)))))
            throw new Exception("Research labels do not show the object, the Tamagochi, its manner and the result");
        foreach(var interest in discoveries.Perception.Interests)
            GD.Print($"DISCOVERY_TITLE {interest.Definition.Id} {interest.Definition.Reactions} -> \"{DiscoveryPresentation.Title(interest)}\"");
        if(discoveries.Perception.Interests.Any(i=>DiscoveryPresentation.Title(i)==i.Name || DiscoveryPresentation.Title(i) is "Find" or "Hidden thing"))
            throw new Exception("A research object has no player-facing name");
        GD.Print($"PLAYER_DISCOVERY_INVITATION_OK: first arrival resolved, {discoveries.StudiesGranted-awards} study results");
    }
}
