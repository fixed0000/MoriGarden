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
        GroveHands();
        if(Place is {} place){place.RefreshOwner(pet);CairnMission.Gloom=1-GardenDayCycle.Evaluate(pet.GardenSeconds).DaylightIntensity;place.Advance(dt,player,expeditionTeam);}
        if(SiteMission is {} mission){mission.RefreshOwner(pet);mission.Advance(dt,player,expeditionTeam);} }
    // A handful from the birch grove is a thing in the hands like every fruit; the story only knows which one it is.
    private FruitTree? groveFruit;
    private BirchGrove.Food groveKind;
    private bool GroveFood=>groveFruit!=null && heldFruit==groveFruit && !pickingItem && releasePose<=0 && offerTime<=0 && thinkTime<=0 && eatTime<=0;
    private void GroveHands()
    {
        if(Place is not FawnMission fawn){groveFruit=null;return;}
        fawn.RealHands=true;
        if(groveFruit!=null && heldFruit!=groveFruit){groveFruit=null;if(fawn.InHand==groveKind)fawn.EmptyHand();}
        if(groveFruit!=null && fawn.InHand!=groveKind){groveFruit.QueueFree();heldFruit=groveFruit=null;}
        if(fawn.InHand==BirchGrove.Food.None || groveFruit!=null)return;
        if(heldFruit!=null){fawn.EmptyHand();return;}
        groveKind=fawn.InHand;var from=player.Position+player.GlobalBasis.Z*.5f+Vector3.Up*.35f;
        heldFruit=groveFruit=new FruitTree { IsFeeder=true,SingleUse=true,Berry=BirchGrove.InHands[groveKind],Position=player.Position };world.AddChild(groveFruit);
        BeginPickup(from);groveFruit.Hold(from);
    }
    private void MissionPlayerPose()
    {
        if(SiteMission?.PlayerAction.Target is not {} element)return;
        float blend=SiteMission.PlayerAction.Blend;
        avatarWalk?.Crouch(BodyDrop(.28f)*blend);avatarWalk?.UpperBody(.25f*blend,0);
        avatarWalk?.ReachWithHands(element.Contact,element.GlobalBasis.X,blend,.15f);
        playerArt.Position=new(0,-BodyDrop(.28f)*blend,0);
    }
}
