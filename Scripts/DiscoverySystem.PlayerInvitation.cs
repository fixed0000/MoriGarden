using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

internal sealed partial class DiscoverySystem
{
    internal static bool PlayerInvitationsEnabled { get; }=
        System.Environment.GetEnvironmentVariable("MORI_DISABLE_DISCOVERY_INVITATIONS")!="1";
    private sealed record Approach(ExpeditionCompanion Pet,TamagochiAction Action,Vector3 Spot);
    private sealed record Invitation(DiscoveryInterest Item,Vector3 Origin,double Deadline,List<Approach> Approaches);
    private Invitation? playerInvitation;
    private DiscoverySession? playerStudy;
    private (DiscoveryInterest Item,string Text,double Until)? invitationFeedback;
    internal string? PlayerInvitationButton=>!Enabled || !PlayerInvitationsEnabled ? null :
        playerInvitation!=null || playerStudy!=null ? "Cancel invitation · U" :
        indicator.Current!=null ? "Invite to explore · U" : null;

    private bool IsUsable(DiscoveryInterest item)=>GodotObject.IsInstanceValid(item) &&
        item.IsInsideTree() && !item.IsQueuedForDeletion() && item.Usable(owner());

    private bool Eligible(ExpeditionCompanion pet,DiscoveryInterest item,Vector3 player)=>
        !pet.Busy && pet.ReadyForDiscovery && !pet.Sleeping &&
        !sessions.ContainsKey(pet.Pet.Id) && pet.Pet.State.CanAct &&
        !Pressed(pet.Pet.State,item) && pet.Pet.State.RelationshipWith()>=-50 &&
        ExpeditionCompanion.Flat(pet.Body.Position,player)<=16 &&
        (item.Interaction is BerryBush {Berries:>=BerryBush.Handful} && pet.Pet.State.Fullness<90 || Memory(pet).CanConsider(item.Definition,Now) &&
        DiscoveryDecisions.Appeal(item.Definition,pet.Pet.State,Memory(pet),Now)>.06f);

    private bool CanInviteAt(DiscoveryInterest item,Vector3 player)=>Enabled && PlayerInvitationsEnabled &&
        IsUsable(item) && item.HasImplementedInteraction && item.Interaction?.Study!=false && playerInvitation==null && playerStudy==null &&
        !sessions.Values.Any(s=>s.Item==item) && team.Any(pet=>Eligible(pet,item,player) &&
            Reservations.Reserve(item,pet,nav,team,commit:false)!=null);

    internal string? TogglePlayerInvitation(Vector3 player)
    {
        if(!PlayerInvitationsEnabled || !Enabled)return null;
        if(playerInvitation!=null)
        {
            EndPlayerApproach("Player cancelled invitation");
            return "Invitation cancelled";
        }
        if(playerStudy is {} study)
        {
            playerStudy=null;
            Cancel(study.Pet,"player cancelled invitation");
            return "Exploration cancelled";
        }
        return indicator.Current is {} item ? BeginPlayerInvitation(item,player) : null;
    }

    internal string? BeginPlayerInvitation(DiscoveryInterest item,Vector3 player)
    {
        if(!CanInviteAt(item,player) ||
            item.GlobalPosition.DistanceSquaredTo(player)>5.5f*5.5f)return null;

        var invitation=new Invitation(item,item.GlobalPosition,Now+45,new());
        foreach(var pet in team)
        {
            if(!Eligible(pet,item,player) ||
                Reservations.Reserve(item,pet,nav,team,commit:false) is not {} spot)continue;
            pet.SetIntent(ExpeditionIntent.Investigate,spot,45,owner:nameof(Invitation));
            if(pet.Action is {} action && pet.Lifecycle.Owns(action))
                invitation.Approaches.Add(new(pet,action,spot));
        }
        if(invitation.Approaches.Count==0)return "Nobody could reach it";
        playerInvitation=invitation;
        return "On the way: "+string.Join(", ",invitation.Approaches.Select(a=>a.Pet.Pet.State.Name));
    }

    private void EndPlayerApproach(string reason,bool restore=true)
    {
        if(playerInvitation is not {} invitation)return;
        playerInvitation=null;
        foreach(var approach in invitation.Approaches)
            if(approach.Pet.EndAction(approach.Action,TamagochiActionOutcome.Interrupted,reason) && restore)resume(approach.Pet);
    }

    private void AdvancePlayerInvitation(Vector3 player)
    {
        if(playerStudy is {} study && (!sessions.TryGetValue(study.Pet.Pet.Id,out var current) || current!=study))
            playerStudy=null;
        if(invitationFeedback is {} feedback && (Now>=feedback.Until || !IsUsable(feedback.Item)))invitationFeedback=null;
        if(playerInvitation is not {} invitation)return;
        var item=invitation.Item;
        if(!IsUsable(item) || Now>=invitation.Deadline ||
            item.GlobalPosition.DistanceSquaredTo(invitation.Origin)>.75f*.75f ||
            ExpeditionCompanion.Flat(player,item.GlobalPosition)>19)
        {
            EndPlayerApproach("Invitation expired or object unavailable");
            return;
        }
        foreach(var approach in invitation.Approaches.ToArray())
        {
            var pet=approach.Pet;
            if(pet.Lifecycle.Owns(approach.Action) && !pet.Held && !pet.InFlight &&
                pet.Pet.State.CanAct && !Pressed(pet.Pet.State,item) &&
                pet.NavigationFailure<8)continue;
            invitation.Approaches.Remove(approach);
            if(pet.EndAction(approach.Action,TamagochiActionOutcome.Interrupted,"Invitation approach interrupted"))resume(pet);
        }
        if(invitation.Approaches.Count==0){EndPlayerApproach("No participants");return;}

        // All contenders are sampled after the previous physics step.
        var winner=invitation.Approaches.Where(a=>a.Pet.AtGoal &&
            ExpeditionCompanion.Flat(a.Pet.Body.Position,a.Spot)<=a.Pet.TargetTolerance)
            .OrderBy(a=>a.Pet.Pet.Id,StringComparer.Ordinal).FirstOrDefault();
        if(winner==null)return;
        EndPlayerApproach("Participant reached the object");
        var actor=winner.Pet;
        Log(actor,item,"player invitation arrival");
        var plan=Choose(actor,item);
        // It has come all the way because it was asked: it hardly ever turns away without a look.
        for(int i=0;i<5 && plan.Choice==DiscoveryChoice.Ignore;i++)plan=Choose(actor,item);
        bool treat=item.Interaction is BerryBush;if(treat)plan=plan with { Choice=DiscoveryChoice.Approach };
        if(Start(actor,item,plan,Memory(actor).Find(item.Definition.Id)==null,forage:treat))
            playerStudy=sessions[actor.Pet.Id];
        else invitationFeedback=(item,actor.Pet.State.Name+" · Not interested",Now+4);
    }

    private string? PlayerInvitationLabel(DiscoveryInterest item)
    {
        if(playerInvitation is {} invitation && invitation.Item==item)
            return "On the way · "+string.Join(", ",invitation.Approaches.Select(a=>a.Pet.Pet.State.Name))+"\nU · Cancel";
        return invitationFeedback is {} feedback && feedback.Item==item ? feedback.Text : null;
    }
}
