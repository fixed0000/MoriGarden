using Godot;

namespace Mori;

public partial class GardenGame
{
    private GreenhouseMission? SiteMission=>zone==GardenZone.Expedition && travel.ExpeditionArea==WorldCatalog.Greenhouse ? world.GetNodeOrNull<GreenhouseMission>("GreenhouseMission") : null;
    private PlaceMission? Place=>zone==GardenZone.Expedition ? world.GetNodeOrNull<PlaceMission>("PlaceMission") : null;
    private void ConfigureSiteMission()
    {
        if(Place is {} place){place.SaveRequested=Save;place.Message=(text,seconds)=>Notify(text,seconds);place.RefreshOwner(pet);}
        if(SiteMission is not {} mission)return;
        mission.SaveRequested=Save;mission.Message=text=>Notify(text,6);mission.RefreshOwner(pet);
    }
    private void AdvanceSiteMission(float dt)
    {
        if(Place is {} place){place.RefreshOwner(pet);CairnMission.Gloom=1-GardenDayCycle.Evaluate(pet.GardenSeconds).DaylightIntensity;place.Advance(dt,player,expeditionTeam);}
        if(SiteMission is {} mission){mission.RefreshOwner(pet);mission.Advance(dt,player,expeditionTeam);} }
    private void MissionPlayerPose()
    {
        if(SiteMission?.PlayerAction.Target is not {} element)return;
        float blend=SiteMission.PlayerAction.Blend;
        avatarWalk?.Crouch(BodyDrop(.28f)*blend);avatarWalk?.UpperBody(.25f*blend,0);
        avatarWalk?.ReachWithHands(element.Contact,element.GlobalBasis.X,blend,.15f);
        playerArt.Position=new(0,-BodyDrop(.28f)*blend,0);
    }
}
