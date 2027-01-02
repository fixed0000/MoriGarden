using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public partial class GardenGame
{
    private bool CanReachMeal(Vector3 position)
    {
        var toward=position-player.Position;
        toward.Y=0;
        return player.Position.DistanceTo(position)<1.35f && toward.LengthSquared()>.04f &&
            Vector3.Back.Rotated(Vector3.Up,player.Rotation.Y).Dot(toward.Normalized())>.7f;
    }

    // U.8.5г: the meal the hands can take back: the first Tamagochi within reach that has one (every Tamagochi).
    private TamagochiInteractionLayer? TamagochiMeal() => GardenTamagochi()
        .FirstOrDefault(tamagochi=>tamagochi.Autonomy.Interests.HasMeal && CanReachMeal(tamagochi.Body.Position));

    private bool CanTakeMeal() =>
        LivingGarden && heldTamagochi==null && heldShell==null && heldToy==null && heldAnimal==null &&
        !pickingItem && releasePose<=0 && offerTime<=0 && thinkTime<=0 && !machineOpen && !machineOpening && machineLoad<=0 &&
        (eatTime>0 && heldFruit!=null ? offeredTamagochi!=null && CanReachMeal(offeredTamagochi.Body.Position)
            : heldFruit==null && TamagochiMeal()!=null);

    private void TakeMeal()
    {
        if (eatTime>0 && heldFruit!=null && offeredTamagochi is {} eater)
        {
            eater.State?.ChangeRelationship(-.65f);
            (eater.Art.FindChild("MoodOrb",true,false) as EmotionOrb)?.SetMealUpset(false);
            eater.ShowUpset();
            eatTime=0;
            FinishOffer();
        }
        else heldFruit=TamagochiMeal()?.TakeMeal();
        if (heldFruit==null) return;
        BeginPickup(heldFruit.FruitPosition);
        Save();
    }

    // E throws instead of setting down while the player moves, or (a Tamagochi that can act) jumps.
    private bool? throwForCheck;
    private bool PlayerThrows(bool tamagochiInArms)=>throwForCheck ?? (MovementAxes().LengthSquared()>0 || tamagochiInArms && IsPlayerAirborne());

    private bool IsPlayerAirborne() => verticalSpeed>.05f ||
        player.MoveAndCollide(Vector3.Down*.10f,testOnly:true) is not { } floor || floor.GetNormal().Y<.58f;

    private void Interact()
    {
        // A carried expedition companion: the same set-down or throw as a garden resident.
        if (heldCompanion!=null) { if(!pickingItem && releasePose<=0)ReleaseCompanion(PlayerThrows(heldCompanion.Pet.State.CanAct)); return; }
        if(Wildlife?.Interact(player)==true)return;
        if(SiteMission?.Interact(player)==true)return;
        if((HandsAvailable || GroveFood) && Place?.Interact(player)==true)return;
        if (CanTakeMeal())
        {
            TakeMeal();
            return;
        }
        if (pickingItem || machineOpening || machineLoad>0 || treeReachTime>0 || releasePose>0 || MainLayer.InFlight || offerTime>0 || thinkTime>0 || eatTime>0) return;
        if (SpeakToCaretaker() || AcademyInteract()) return;
        if(NearestPickup()==null && UseSupplies())return;
        var pickup=NearestPickup();
        bool throwItem=PlayerThrows(heldTamagochi is {Hatched:true,State:not null});
        // U.8.5в: any held Tamagochi (the main one too) is set down or thrown the same way.
        if(pickup is MeadowGifts.Item present){TakeGift(present);return;}
        if (heldTamagochi!=null) { if(!RefuseSetDownHere())ReleaseHeldTamagochi(throwItem); return; }
        if (heldShell!=null)
        {
            var shell=heldShell;
            ReleaseObject(shell.GlobalPosition,throwItem,impulse=>
            {if(shell.Release(throwItem ? shell.GlobalPosition : setDownTo+Vector3.Up*.31f,impulse,travel.AreaId(zone)))heldShell=null;else Notify("There is not enough room to put the shell down here.");Save();});
            return;
        }
        if (heldToy!=null)
        {
            ReleaseObject(heldToy.Position,throwItem,impulse=>
            {
                if (!throwItem) heldToy.Hold(setDownTo);
                heldToy.Toss(impulse);
                heldToy=null;
            });
            return;
        }
        if (zone==GardenZone.Lobby && FlatDistance(player.Position,ZoneArt.PlazaShop)<2.5f && !HandsHoldTamagochi)
        { shopOpen=true; return; }
        if (CanOpenEmptyMachine()) { OpenMachine(null); return; }
        if (!HandsHoldTamagochi && heldAnimal==null && heldFruit==null && pickup is EggShellBody shellBody)
        {heldShell=shellBody;BeginPickup(shellBody.GlobalPosition);shellBody.Hold(pickupStart);Notify("Face a free Tamagochi to offer the shell. E: set down or throw.");return;}
        if (!HandsHoldTamagochi && heldAnimal==null && heldFruit==null && pickup is ToyCar toy)
        {
            heldToy=toy;
            CancelItemApproach(toy);
            if (toy.TakeFromPlay(()=>ballGame.CancelToy(toy))) Save();
            BeginPickup(toy.Position);
            toy.Hold(pickupStart);
            Notify($"Face a Tamagochi to offer the {toy.ItemName}.");
            return;
        }
        if (!HandsHoldTamagochi && heldAnimal==null && heldFruit==null && CompanionOf(pickup) is {} companion)
        { PickUpCompanion(companion); return; }
        if (!racing && heldAnimal==null && heldFruit==null && LayerOf(pickup) is {} tamagochi)
        {
            // U.8.5в: the same pick-up for every Tamagochi (the main one too).
            AdapterFor(tamagochi.Body).CancelAction("Picked up by player");
            heldTamagochi=tamagochi; tamagochi.PickUp();
            BeginPickup(tamagochi.Body.Position);
            Notify(tamagochi.Hatched ? $"You picked up {NameOf(tamagochi)}. E: set down, or throw while moving." : "Hold X to rock the egg. E to set it down or throw while moving.");
            return;
        }
        if (heldAnimal != null && throwItem)
        {
            heldAnimal.Throw(ThrowImpulse());
            StartReleasePose(true);
            heldAnimal = null;
            Notify("Animal thrown.");
            return;
        }
        if (heldFruit != null)
        {
            ReleaseObject(heldFruit.FruitPosition,throwItem,impulse=>
            {
                if (!throwItem) heldFruit.Place(setDownTo+Vector3.Up*.18f);
                else heldFruit.Release(impulse);
                heldFruit=null;
            });
            Notify(throwItem ? "Fruit thrown." : "You set down the fruit.");
            return;
        }
        if (racing) { FinishRace(0,cancelled:true); Notify("Race cancelled."); return; }
        if (zone == GardenZone.Stadium && FlatDistance(player.Position, new(0,0,5)) < 2.5f) { EmptyHandsOfTamagochi(); StartRace(); return; }
        if (heldAnimal != null)
        {
            ReleaseObject(heldAnimal.Position,false,_=>
            {
                heldAnimal.Position=setDownTo;
                heldAnimal.ReleaseHere(setDownTo.Y);
                heldAnimal=null;
            });
            Notify("You set the animal down here.");
            return;
        }
        if (!HandsHoldTamagochi && pickup is TrainingAnimal animal)
        {
            heldAnimal = animal;
            BeginPickup(animal.Position);
            Notify($"Picked up {animal.AnimalName}. Bring it to Mori and press E.");
            return;
        }
        if(pickup is Campfire fire){TendFire(fire);return;}
        if(pickup is BerryBush bush){PickBerries(bush);return;}
        if (zone is GardenZone.Garden or GardenZone.Expedition or GardenZone.MarbleIsle or GardenZone.Village && !HandsHoldTamagochi && pickup is FruitTree tree)
        {
            care.InterruptFruit(tree,activityClaims);
            CancelItemApproach(tree);
            if (!tree.HasFruitOnGround)
            {
                shakingTree=tree;
                treeReachTime=TreeActionDuration;
                Face(tree.Position);
            }
            else
            {
                heldFruit = tree;
                BeginPickup(tree.FruitPosition);
                heldFruit.Hold(pickupStart);
                Notify("Face Mori to offer the fruit.");
            }
            return;
        }
        Notify("Press E near a Tamagochi to pick it up. Walk through an arch to change areas.");
    }

    private System.Collections.Generic.IEnumerable<FruitTree> FruitSlots() =>
        GardenTrees.SelectMany(tree=>tree.Slots)
            .Where(slot=>!slot.IsQueuedForDeletion());

    private FruitTree? NearbyTree()
    {
        var trees=GardenTrees.Where(tree => !tree.IsQueuedForDeletion());
        return FruitSlots().Where(tree => tree.HasFruitOnGround && player.Position.DistanceTo(tree.FruitPosition)<2.05f)
            .OrderBy(tree => player.Position.DistanceSquaredTo(tree.FruitPosition)).FirstOrDefault()
            ?? trees.FirstOrDefault(tree => tree.CanShake &&
                FlatDistance(player.Position,tree.Position)<2.35f);
    }

    private void StartReleasePose(bool toss)
    {
        releasePose = SetDownDuration;
        throwingPose = toss;
    }

    private void BeginPickup(Vector3 at)
    {
        pickupStart=at;
        pickupTime=0;
        pickingItem=true;
        Face(at);
    }

    private Vector3 PickupPoint(Vector3 hands)
    {
        if (pickupTime<PickupDuration) hands.Y=Mathf.Max(hands.Y,pickupStart.Y);
        return pickupStart.Lerp(hands,
            Mathf.SmoothStep(0,1,Mathf.Clamp((pickupTime/PickupDuration-.38f)/.62f,0,1)));
    }

    private Vector3 CarryPoint(Vector3 hands, float height=0)
    {
        if (pickingItem) return PickupPoint(hands);
        if (releaseObject==null) return hands;
        float progress=1-releasePose/SetDownDuration;
        return setDownFrom.Lerp(setDownTo+Vector3.Up*height,Mathf.SmoothStep(0,1,Mathf.Min(1,progress*2)));
    }

    private void ReleaseObject(Vector3 at,bool toss,Action<Vector3> release)
    {
        StartReleasePose(toss);
        if (toss) { release(ThrowImpulse()); return; }
        setDownFrom=at;
        var ray=PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.25f,at+Vector3.Down*4,1);
        var hit=GetWorld3D().DirectSpaceState.IntersectRay(ray);
        setDownTo=new(at.X,hit.Count>0 ? ((Vector3)hit["position"]).Y : player.Position.Y,at.Z);
        if (heldFruit!=null && FlatDistance(at,kitchen)<1.2f)
            setDownTo=new(at.X,.375f,at.Z);
        releaseObject=()=>release(Vector3.Zero);
    }


}
