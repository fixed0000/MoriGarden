using System.Linq;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private void AdvanceGardenAges(float dt)
    {
        pet.GardenSeconds+=dt;
        if(friend.Visible && !pet.IsEgg)pet.AgeSeconds+=dt;
        foreach(var egg in pet.GardenEggs)
            if(zone==GardenZone.Garden && egg.Hatched && egg.Chao is {IsEgg:false} chao)chao.AgeSeconds+=dt;
        foreach(var resident in world.GetChildren().OfType<GardenEgg>())resident.AdvanceGrowth(dt);
    }
    // Release the existing owners before replacing a life-stage model; preserve the PetState itself.
    internal void CancelLifeActivities(CharacterBody3D actor)
    {
        if((offeredResident is null ? friend : offeredResident)==actor && (offerTime>0 || thinkTime>0 || eatTime>0))
        {FinishOffer();offerTime=thinkTime=eatTime=0;}
        introductions.Cancel(actor);ballGame.Cancel(actor);musicGroup.Cancel(actor);CancelCasualSocial(actor,"Life model replaced");
        CanInGarden?.Cancel(actor);courtship.Suspend(actor);AdapterFor(actor).Reset();
        foreach(var toy in world.GetChildren().OfType<ToyCar>())toy.CancelPlay(actor);
    }
}
