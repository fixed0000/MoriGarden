using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool InvitationAvailable(TamagochiIntroductions.Candidate a,TamagochiIntroductions.Candidate b)
    {
        socialReactions.Policy.Clock(pet.GardenSeconds);
        return socialReactions.Policy.CanInvite(pet,a.Id,b.Id);
    }
    private SocialContactPermission? RequestSocial(TamagochiIntroductions.Candidate a,TamagochiIntroductions.Candidate b)=>
        socialReactions.Invite(pet,a,b,CasualReady(a,initiator:true),CasualReady(b));
    private void CompleteSocialReaction(SocialContactPermission permission,TamagochiIntroductions.Candidate a,TamagochiIntroductions.Candidate b)
    {
        if(socialReactions.Completed(pet,permission,a,b))Save();
    }
    private bool FreeSocialReaction(TamagochiIntroductions.Candidate c)=>
        AdapterFor(c.Actor).Coordinator.SelectedActivity is null or TamagochiActivity.Wander && CasualReady(c,continuing:true);
    internal Vector3 SocialWanderGoal(CharacterBody3D actor,Node3D art,PetState state,string id,Vector3 goal,TamagochiWander route)
    {
        if(zone!=GardenZone.Garden || AdapterFor(actor).Coordinator.SelectedActivity!=TamagochiActivity.Wander)return goal;
        var self=new TamagochiIntroductions.Candidate(id,actor,art,state);
        return socialReactions.WanderGoal(pet,self,goal,route,()=>BallParticipants(),()=>CasualReady(self,continuing:true));
    }
}
