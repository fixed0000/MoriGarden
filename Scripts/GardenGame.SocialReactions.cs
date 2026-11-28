using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool InvitationAvailable(ChaoIntroductions.Candidate a,ChaoIntroductions.Candidate b)
    {
        socialReactions.Policy.Clock(pet.GardenSeconds);
        return socialReactions.Policy.CanInvite(pet,a.Id,b.Id);
    }
    private SocialContactPermission? RequestSocial(ChaoIntroductions.Candidate a,ChaoIntroductions.Candidate b)=>
        socialReactions.Invite(pet,a,b,CasualReady(a,initiator:true),CasualReady(b));
    private void CompleteSocialReaction(SocialContactPermission permission,ChaoIntroductions.Candidate a,ChaoIntroductions.Candidate b)
    {
        if(socialReactions.Completed(pet,permission,a,b))Save();
    }
    private bool FreeSocialReaction(ChaoIntroductions.Candidate c)=>
        AdapterFor(c.Actor).Coordinator.SelectedActivity is null or ChaoActivity.Wander && CasualReady(c,continuing:true);
    internal Vector3 SocialWanderGoal(CharacterBody3D actor,Node3D art,PetState state,string id,Vector3 goal,ChaoWander route)
    {
        if(zone!=GardenZone.Garden || AdapterFor(actor).Coordinator.SelectedActivity!=ChaoActivity.Wander)return goal;
        var self=new ChaoIntroductions.Candidate(id,actor,art,state);
        return socialReactions.WanderGoal(pet,self,goal,route,()=>BallParticipants(),()=>CasualReady(self,continuing:true));
    }
}
