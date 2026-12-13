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

    private bool MoriMealNearby => moriInterests.HasMeal && CanReachMeal(friend.Position);

    private GardenEgg? ResidentMeal() => GardenResidents
        .FirstOrDefault(egg=>egg.HasMeal && CanReachMeal(egg.Position));

    private bool CanTakeMeal() =>
        zone==GardenZone.Garden && !carrying && heldShell==null && heldEgg==null && heldToy==null && heldAnimal==null &&
        !pickingItem && releasePose<=0 && offerTime<=0 && thinkTime<=0 && !machineOpen && !machineOpening && machineLoad<=0 &&
        (eatTime>0 && heldFruit!=null ? CanReachMeal(offeredResident?.Position ?? friend.Position)
            : heldFruit==null && (MoriMealNearby || ResidentMeal()!=null));

    private void TakeMeal()
    {
        if (eatTime>0 && heldFruit!=null)
        {
            (offeredResident?.Chao ?? pet).ChangeRelationship(-.65f);
            var art=offeredResident?.Art ?? friendArt;
            (art.FindChild("MoodOrb",true,false) as EmotionOrb)?.SetMealUpset(false);
            if (offeredResident!=null) offeredResident.ShowUpset();
            else upsetTime=5;
            eatTime=0;
            FinishOffer();
        }
        else if (MoriMealNearby)
        {
            heldFruit=moriInterests.TakeMeal(friendArt,pet);
            upsetTime=5;
        }
        else heldFruit=ResidentMeal()?.TakeMeal();
        if (heldFruit==null) return;
        BeginPickup(heldFruit.FruitPosition);
        Save();
    }

    private bool IsPlayerAirborne() => verticalSpeed>.05f ||
        player.MoveAndCollide(Vector3.Down*.10f,testOnly:true) is not { } floor || floor.GetNormal().Y<.58f;

    private void Interact()
    {
        // A carried expedition companion: E sets it down (no throwing a companion).
        if (heldCompanion!=null) { if(!pickingItem && releasePose<=0)SetCompanionDown(); return; }
        if(Wildlife?.Interact(player)==true)return;
        if(SiteMission?.Interact(player)==true)return;
        if (CanTakeMeal())
        {
            TakeMeal();
            return;
        }
        if (pickingItem || machineOpening || machineLoad>0 || treeReachTime>0 || releasePose>0 || moriInFlight || offerTime>0 || thinkTime>0 || eatTime>0) return;
        var pickup=NearestPickup();
        bool throwItem=MovementAxes().LengthSquared()>0 ||
            ((carrying && pet.CanAct || heldEgg is {Data.Hatched:true,Chao:not null}) && IsPlayerAirborne());
        if (heldEgg!=null)
        {
            ReleaseObject(heldEgg.Position,throwItem,impulse=>
            {
                if (!throwItem) heldEgg.Position=setDownTo;
                heldEgg.Release(impulse,throwItem);
                heldEgg=null;
            });
            if (!throwItem && heldEgg.Data.Hatched) setDownTo=ClearSetDown(setDownTo);
            return;
        }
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
        if (zone==GardenZone.Lobby && FlatDistance(player.Position,ZoneArt.PlazaShop)<2.5f && !carrying)
        { shopOpen=true; return; }
        if (CanOpenEmptyMachine()) { OpenMachine(null,null); return; }
        if (!carrying && heldAnimal==null && heldFruit==null && pickup is EggShellBody shellBody)
        {heldShell=shellBody;BeginPickup(shellBody.GlobalPosition);shellBody.Hold(pickupStart);Notify("Face a free Chao to offer the shell. E: set down or throw.");return;}
        if (!carrying && heldAnimal==null && heldFruit==null && pickup is ToyCar toy)
        {
            heldToy=toy;
            CancelItemApproach(toy);
            if (toy.TakeFromPlay(()=>ballGame.CancelToy(toy))) Save();
            BeginPickup(toy.Position);
            toy.Hold(pickupStart);
            Notify($"Face a Chao to offer the {toy.ItemName}.");
            return;
        }
        if (!carrying && heldAnimal==null && heldFruit==null && CompanionOf(pickup) is {} companion)
        { PickUpCompanion(companion); return; }
        if (!carrying && heldAnimal==null && heldFruit==null && pickup is GardenEgg egg)
        {
            introductions.Cancel(egg); ballGame.Cancel(egg); musicGroup.Cancel(egg); casualSocial.Cancel(egg); companionWalk.Cancel(egg); sharedRest.Cancel(egg);
            heldEgg=egg;
            BeginPickup(egg.Position);
            Notify(egg.Data.Hatched ? $"You picked up {egg.Chao?.Name}." : "Hold X to rock the egg. E to set it down or throw while moving.");
            return;
        }
        if (carrying && throwItem)
        {
            ReleaseMori(true);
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
        if (pickup==friend && !pet.CanAct)
        {
            if (pet.IsEgg && !carrying)
            {
                carrying=true; pickupStart=friend.Position; pickupTime=0; mainEggShake=0;
                Face(friend.Position);
                Notify("Hold X to rock the egg. E to set it down.");
            }
            else if (pet.IsEgg) ReleaseMori(false);
            else Notify("Mori is still growing inside the cocoon.");
            return;
        }
        if (zone == GardenZone.Stadium && FlatDistance(player.Position, new(0,0,5)) < 2.5f) { carrying = false; StartRace(); return; }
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
        if (!carrying && pickup is TrainingAnimal animal)
        {
            heldAnimal = animal;
            BeginPickup(animal.Position);
            Notify($"Picked up {animal.AnimalName}. Bring it to Mori and press E.");
            return;
        }
        if (zone == GardenZone.Garden && !carrying && pickup is FruitTree tree)
        {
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
        if (carrying)
        {
            ReleaseMori(false);
            return;
        }
        if (pickup==friend && pet.CanAct)
        {
            MainActivity.CancelAction("Picked up by player");
            CanInGarden?.Cancel(friend);
            introductions.Cancel(friend); ballGame.Cancel(friend); musicGroup.Cancel(friend); casualSocial.Cancel(friend); companionWalk.Cancel(friend); sharedRest.Cancel(friend);
            courtship.Suspend(friend);
            moriPillar.Cancel(); chaoMotion.StopCliffRoute();
            moriInterests.Cancel(friend,friendArt); moriLeisure.Cancel(friendArt);
            moriDistress.PickUp(friendArt,sleeping || moriIslandNap.IsNapping,pet);
            sleeping = false;
            leapAfterRising=false;
            moriRest.Cancel(); moriLeisure.Cancel(friendArt);
            moriIslandNap.Cancel(friendArt);
            ImportedChao.CloseEyes(friendArt,false);
            moriFruitReaction.Interrupt(friendArt);
            moriRising.Cancel(); moriTouch.Cancel(); ImportedChao.ClearActionPause(friendArt); petSession=false; pettedResident=null;
            carrying = true;
            pickupStart = friend.Position;
            pettingTime = 0;
            pickupTime = 0;
            Vector3 toward = friend.Position-player.Position;
            player.Rotation = new(0,Mathf.Atan2(toward.X,toward.Z),0);
            Notify("You picked up Mori. Press E to set him down or carry him through an arch."); return;
        }
        Notify("Press E near Mori to pick him up. Walk through an arch to change areas.");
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
        loweringMori = false;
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

    // A Chao is never set down inside a rock, trunk or wall: if the spot in front of the player is taken,
    // it is set down at the player's own feet (where the player stands, so on valid ground).
    private Vector3 ClearSetDown(Vector3 at)
    {
        if (!Overlaps(at+Vector3.Up*.21f,.15f)) return at;
        var feet=player.Position;
        var hit=GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(feet+Vector3.Up*.5f,feet+Vector3.Down*2,1,new(){player.GetRid()}));
        if (hit.Count>0) feet.Y=((Vector3)hit["position"]).Y;
        return feet;
    }

    private void ReleaseMori(bool toss)
    {
        carrying = false;
        chaoMotion.Reset();
        tossedMori=toss;
        StartReleasePose(toss);
        loweringMori = !toss;
        following = false; callTime = 0; wanderTime = 3;
        setDownFrom = friend.Position;
        setDownTo = KeepInGarden(friend.Position,allowWater:true);
        var ray = PhysicsRayQueryParameters3D.Create(setDownTo+Vector3.Up*(friend.Position.Y+1),setDownTo+Vector3.Down*3,1);
        var ground = GetWorld3D().DirectSpaceState.IntersectRay(ray);
        if (ground.Count>0) setDownTo.Y=((Vector3)ground["position"]).Y;
        if (!toss) setDownTo=ClearSetDown(setDownTo);
        wanderTarget = setDownTo;
        moriInFlight = toss;
        mainEggCracked = pet.IsEgg && !toss && mainEggShake>5;
        mainEggShake=0;
        if (toss)
        {
            throwVelocity = ThrowImpulse();
            if (pet.CanAct)
            {
                moriDistress.BeginThrow();
                pet.ChangeRelationship(-1.25f);
                Save();
            }
            pet.Joy = Math.Max(0,pet.Joy-4);
            pet.Bond = Math.Max(0,pet.Bond-1);
        }
        Notify(toss ? "Mori was thrown." : "You set Mori down.");
    }
}
