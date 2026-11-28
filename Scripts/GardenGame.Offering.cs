using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;
public partial class GardenGame
{
    private void UpdateOffering(float dt)
    {
        if ((offerTime>0 || thinkTime>0 || eatTime>0) &&
            GardenArt.IsPondWater(offeredResident?.Position ?? friend.Position))
        {
            FinishOffer();
            heldFruit?.Hold(HandPosition()); heldToy?.Hold(HandPosition());
            return;
        }

        bool walking=MovementAxes().LengthSquared()>.01f;
        bool Faces(Vector3 at,float range)
        {
            Vector3 delta=at-player.Position; delta.Y=0;
            Vector3 forward=Vector3.Back.Rotated(Vector3.Up,player.Rotation.Y);
            return player.Position.DistanceTo(at)<range && delta.LengthSquared()>.04f &&
                forward.Dot(delta.Normalized())>.76f;
        }
        if (offerTime>0 && (walking || !Faces(offeredResident?.Position ?? friend.Position,1.4f)))
        {
            if (heldFruit!=null)
            {
                (offeredResident?.Chao ?? pet).ChangeRelationship(-.28f);
                Save();
            }
            if (offeredResident!=null) offeredResident.ConfuseOverOffer();
            else moriFruitReaction.Confuse();
            offerTime=0;
            FinishOffer();
            var hands=HandPosition();
            heldFruit?.Hold(hands);
            heldToy?.Hold(hands);
            if (heldAnimal!=null) heldAnimal.Position=hands;
            return;
        }
        if (offerTime<=0 && eatTime<=0 && thinkTime<=0 && (heldFruit!=null || heldAnimal!=null || heldToy!=null) &&
            !racing && !carrying && !pickingItem && releasePose<=0 && machineLoad<=0 && !walking)
        {
            GardenEgg? candidate=zone==GardenZone.Garden ? world.GetChildren().OfType<GardenEgg>()
                .Where(egg=>egg.Chao is { CanAct:true } && egg.CanReceive && !introductions.Uses(egg) &&
                    Faces(egg.Position,1.25f))
                .OrderBy(egg=>player.Position.DistanceSquaredTo(egg.Position)).FirstOrDefault() : null;
            bool mainReady=!moriRising.Active && !moriTouch.Active && !chaoMotion.IsSwimmingAt(friend.Position) && friend.Visible && !introductions.Uses(friend) && !courtship.IsBlooming(friend) && !moriDistress.Busy && !sleeping && !moriIslandNap.IsNapping && pet.CanAct && !moriInFlight &&
                Faces(friend.Position,1.25f);
            if (candidate!=null && mainReady && player.Position.DistanceSquaredTo(friend.Position)<=
                player.Position.DistanceSquaredTo(candidate.Position)) candidate=null;
            mainReady=mainReady && candidate==null;
            // Choose the closest receiver first; a temporarily unwilling neighbour must not send the gift past it.
            if (heldFruit is { IsHeartFruit:false })
            {
                if (candidate!=null && !UsingItem(candidate) && !candidate.CanAcceptFruit) candidate=null;
                if (mainReady && zone==GardenZone.Garden && !UsingItem(friend) && !moriFruitReaction.CanAcceptFruit(pet)) mainReady=false;
            }
            if (candidate!=null || mainReady)
            {
                offeredResident=candidate;
                offerTime=HandoffDuration;
                welcomeFruit=heldFruit!=null && (candidate?.AnticipatesFruit ?? moriFruitReaction.AnticipatesFruit);
                if (welcomeFruit)
                {
                    if (candidate!=null) candidate.ClearUpset();
                    else upsetTime=0;
                }
                rejectFruit=heldFruit!=null && (candidate?.Chao ?? pet).Fullness>=99.9f;
                rejectToy=heldToy!=null && (candidate?.Chao ?? pet).Fun>=99.9f;
                CharacterBody3D receiver=candidate!=null ? candidate : friend;
                chaoGreeting.Begin(candidate?.Art ?? friendArt); preparingGift=true; offerLean=0;
                foreach(var item in world.GetChildren().OfType<ToyCar>()) item.CancelPlay(receiver);
                casualSocial.Cancel(receiver); ballGame.Cancel(receiver); musicGroup.Cancel(receiver); CanInGarden?.Cancel(receiver);

                if (candidate!=null) candidate.ReserveForOffer();
                else
                {
                    moriInterests.Cancel(friend,friendArt); moriLeisure.Cancel(friendArt); moriIslandNap.Cancel(friendArt);
                    moriFruitReaction.Interrupt(friendArt);
                    friendArt.Rotation=Vector3.Zero; friendArt.Position=Vector3.Zero;
                    wake.Hide(); petSplashes.Emitting=false;
                }
            }
        }
        CharacterBody3D subject=offeredResident!=null ? offeredResident : friend;
        PetState recipient=offeredResident?.Chao ?? pet;
        Node3D art=offeredResident?.Art ?? friendArt;
        Vector3 mouth=subject.Position+new Vector3(0,.225f,.135f).Rotated(Vector3.Up,subject.Rotation.Y);
        if (offerTime>0)
        {
            if (preparingGift)
            {
                if (!chaoGreeting.Step(subject,art,player.Position,dt))
                {
                    heldFruit?.Hold(HandPosition()); heldToy?.Hold(HandPosition());
                    if (heldAnimal!=null) heldAnimal.Position=HandPosition();
                    return;
                }
                preparingGift=false;
            }
            offerTime=Math.Max(0,offerTime-dt);
            float progress=1-offerTime/HandoffDuration;
            if (heldFruit!=null)
            {
                Vector3 toPlayer=player.Position-subject.Position;
                subject.Rotation=new(0,Mathf.LerpAngle(subject.Rotation.Y,
                    Mathf.Atan2(toPlayer.X,toPlayer.Z),1-Mathf.Exp(-21*dt)),0);
            }
            offerLean=Mathf.SmoothStep(0,1,Mathf.Clamp(progress/.83f,0,1));
            avatarWalk?.UpperBody(.48f*offerLean,0);
            playerArt.Position=new(0,-.47f*offerLean,0);
            avatarWalk?.Crouch(offerLean);
            var receiverFront=Vector3.Back.Rotated(Vector3.Up,subject.Rotation.Y);
            var pawGrip=subject.Position+Vector3.Up*.16f+receiverFront*.19f;
            ImportedChao.ReceivePose(art,Mathf.SmoothStep(0,1,Mathf.Clamp((progress-.50f)/.46f,0,1)));
            avatarWalk?.Arms(true,0,0);
            avatarWalk?.ReachWithHands(pawGrip,Vector3.Right.Rotated(Vector3.Up,player.Rotation.Y),offerLean,.065f);
            var handoff=HandPosition();
            heldFruit?.Hold(handoff);
            heldToy?.Hold(handoff);
            if (heldAnimal!=null) heldAnimal.Position=handoff;
            if (offerTime==0)
            {
                heldFruit?.Hold(pawGrip);
                if (heldToy!=null) heldToy.HoldByChao(subject,art);
                if (heldAnimal!=null) heldAnimal.Position=pawGrip;
                if (heldAnimal!=null || heldToy!=null)
                {
                    thinkTime=heldAnimal!=null ? 2 : ChaoThought.Minimum;
                    if (heldAnimal!=null) ImportedChao.PetAnimalPose(art,thinkTime);
                    else { ImportedChao.ThinkPose(art,thinkTime); heldToy?.HoldByChao(subject,art); }
                }
                else if (heldFruit!=null)
                {
                    fruitMeal.Begin(heldFruit,recipient,pawGrip,rejectFruit,PetState.CurrentHero);
                    eatTime=fruitMeal.Duration;
                    (art.FindChild("MoodOrb",true,false) as EmotionOrb)?.Celebrate();
                }
            }
        }
        else if (thinkTime>0)
        {
            thinkTime=Math.Max(0,thinkTime-dt);
            Vector3 item=subject.Position+new Vector3(-.085f,.16f,.14f).Rotated(Vector3.Up,subject.Rotation.Y);
            heldToy?.Hold(item);
            if (heldAnimal!=null)
                heldAnimal.Position=subject.Position+new Vector3(.04f,.16f,.14f).Rotated(Vector3.Up,subject.Rotation.Y);
            if (thinkTime>0)
            {
                if (heldAnimal!=null) ImportedChao.PetAnimalPose(art,thinkTime);
                else { ImportedChao.ThinkPose(art,thinkTime); heldToy?.HoldByChao(subject,art); }
            }
            else
            {
                ImportedChao.EndThink(art);
                if (heldToy!=null)
                {
                    if (!rejectToy && heldToy.BeginPlay(subject,recipient)) Notify($"{recipient.Name} is playing with the {heldToy.ItemName}.");
                    else
                    {
                        heldToy.Hold(subject.Position-subject.GlobalBasis.Z*.25f+Vector3.Up*.38f);
                        ImportedChao.DiscardPose(art);
                        heldToy.Toss(RejectImpulse(subject));
                        Notify($"{recipient.Name} threw the {heldToy.ItemName} away.");
                    }
                    heldToy=null;
                }
                if (heldAnimal!=null)
                {
                    ConsumeBagAnimal(heldAnimal);
                    recipient.TrainWithSpecies(heldAnimal.SpeciesId);
                    recipient.History.Record(ChaoMemoryKind.AnimalSeen,"animal-"+heldAnimal.SpeciesId,recipient.History.LastArea,$"Became acquainted with a {heldAnimal.AnimalName.ToLowerInvariant()}.",.7f,.75f);
                    GardenEgg.ShellBurst(subject,Colors.White,sparkles:true);
                    heldAnimal.ReturnToHabitat(); heldAnimal=null;
                    Notify($"{recipient.Name} learned from the animal.");
                }
                FinishOffer(true);
                Save();
            }
        }
        else if (eatTime>0)
        {
            if (heldFruit!=null)
            {
                int bites=heldFruit.Bites;
                fruitMeal.Advance(dt,heldFruit,recipient,art,mouth);
                if (heldFruit.Bites>bites) recipient.ChangeRelationship(.12f*(heldFruit.Bites-bites));
            }
            eatTime=heldFruit!=null ? fruitMeal.Remaining : 0;
            if (heldFruit!=null && fruitMeal.Rejected)
            {
                fruitMeal.ThrowBehind(heldFruit,subject,art);
                heldFruit=null;
                if (offeredResident!=null) offeredResident.ShowUpset(fruitMeal.RejectedForTaste ? 1 : 5);
                else upsetTime=fruitMeal.RejectedForTaste ? 1 : 5;
                Notify(fruitMeal.RejectedForTaste ? $"{recipient.Name} does not like this fruit." :
                    $"{recipient.Name} is full and threw the fruit away.");
                FinishOffer(true);
                Save();
            }
            else if (heldFruit is { Bites: FruitTree.BiteCount })
            {
                eatTime=0;
                if (welcomeFruit)
                {
                    ImportedChao.SetHappy(art,false);
                    recipient.Joy=Math.Min(100,recipient.Joy+6);
                }
                Notify($"{recipient.Name} ate the fruit. Stamina progress increased.");
                Save();
                heldFruit.Regrow(); heldFruit=null;
                FinishOffer(true);
            }
            else if (heldFruit!=null && player.Position.DistanceTo(subject.Position)>1.5f)
            {
                // The receiver keeps the meal; the player can pick up and offer another item.
                var food=heldFruit; var progress=fruitMeal; var resident=offeredResident;
                FinishOffer(); heldFruit=null; eatTime=0; fruitMeal=new();
                if (resident!=null) resident.ContinueGivenMeal(food,progress);
                else moriInterests.ContinueGivenMeal(food,progress);
            }
        }
        else
        {
            heldFruit?.Hold(CarryPoint(HandPosition(),.18f));
            heldToy?.Hold(CarryPoint(HandPosition()));
        }
    }

    private void FinishOffer(bool completed=false)
    {
        preparingGift=false;
        var art=offeredResident?.Art ?? friendArt;
        art.GetNodeOrNull<EmotionOrb>("MoodOrb")?.SetMealHappy(false);
        if (completed) { ImportedChao.PauseAfterAction(art); if (offeredResident==null) wanderTime=0; }
        offeredResident?.FinishOffer();
        offeredResident=null;
    }

    private bool UsingItem(CharacterBody3D actor) =>
        world.GetChildren().OfType<ToyCar>().Any(toy=>toy.PlayedBy(actor)) ||
        CanInGarden?.IsUsing(actor)==true || ballGame.Uses(actor) || musicGroup.Uses(actor) || casualSocial.Uses(actor) ||
        (actor==friend ? moriInterests.HasMeal : actor is GardenEgg egg && egg.HasMeal);

    private static Vector3 RejectImpulse(CharacterBody3D chao) =>
        -chao.GlobalBasis.Z.Normalized()*2.8f+Vector3.Up*2.4f;

    private ToyCar? NearbyToy() => world.GetChildren().OfType<ToyCar>()
        .Where(toy=>toy.CanPickUp && toy.Position.DistanceTo(player.Position)<1.55f)
        .OrderBy(toy=>toy.Position.DistanceSquaredTo(player.Position)).FirstOrDefault();

    private bool MoriNearby(float range) => friend.Visible && player.Position.DistanceTo(friend.Position)<range;
    private bool CanPetMori() => !moriRising.Active && !chaoMotion.IsSwimmingAt(friend.Position) && !(GardenSocialUses(friend)) && !courtship.IsBlooming(friend) && !moriDistress.Busy && !carrying && !racing && !sleeping && !moriInFlight &&
        heldAnimal == null && (heldFruit == null || eatTime>0) && heldEgg==null && heldToy==null && pet.CanAct && (petCooldown<=0 || moriInterests.HasMeal || eatTime>0 && offeredResident==null) && MoriNearby(1.65f);
    private bool CanStoreFruit() => !racing && !pickingItem && releasePose<=0 && offerTime<=0 &&
        eatTime<=0 && heldFruit is { Bites:0 } && pet.FruitCount(heldFruit.Kind)<12;
    private bool CanOfferBagFruit(bool heart=false) => !racing && (heart ? pet.BagHeartFruit : pet.BagFruit)>0 && heldFruit==null &&
        heldAnimal==null && heldEgg==null && heldToy==null && !carrying && offerTime<=0 && thinkTime<=0 && eatTime<=0 &&
        ((!chaoMotion.IsSwimmingAt(friend.Position) && !sleeping && !moriInFlight && pet.CanAct && MoriNearby(2.1f)) ||
            (zone==GardenZone.Garden && world.GetChildren().OfType<GardenEgg>().Any(egg=>
                egg.CanReceive && egg.Chao is { CanAct:true } &&
                player.Position.DistanceTo(egg.Position)<2.1f)));

    private void Face(Vector3 target)
    {
        Vector3 delta=target-player.Position;
        if (delta.X*delta.X+delta.Z*delta.Z>.001f)
            player.Rotation=new(0,Mathf.Atan2(delta.X,delta.Z),0);
    }

    private void UpdatePetSession(float dt)
    {
        if (!petSession) return;
        bool active=pettedResident?.BeingPetted ?? moriTouch.Active;
        if (!active) { petSession=false; pettingTime=0; pettedResident=null; return; }
        petHoldElapsed+=dt;
        var at=pettedResident?.Position ?? friend.Position;
        bool held=Held(Key.F) && MovementAxes().IsZeroApprox() && player.Position.DistanceTo(at)<1.8f;
        if (pettedResident!=null) pettedResident.ContinuePetting(held); else moriTouch.Held=held;
        pettingTime=.95f-Mathf.PosMod(petHoldElapsed,.90f);
    }

    private void PetFriend()
    {
        if (petSession) return;
        bool eatingGift=eatTime>0 && heldFruit!=null;
        GardenEgg? mealResident=eatingGift ? offeredResident : null;
        bool ateMori=eatingGift && mealResident==null;
        if (eatingGift)
        {
            var body=(CharacterBody3D?)mealResident ?? friend;
            if (player.Position.DistanceTo(body.Position)>1.65f || GardenArt.IsPondWater(body.Position)) return;
            heldFruit!.Place(body.Position+body.Basis.Z*.55f+Vector3.Up*.18f);
            heldFruit=null; eatTime=offerTime=thinkTime=0; FinishOffer();
        }
        if (!ateMori && zone==GardenZone.Garden && !carrying && heldEgg==null && heldFruit==null && heldAnimal==null && heldToy==null)
        {
            var resident=mealResident ?? world.GetChildren().OfType<GardenEgg>().Where(egg=>egg.CanPet &&
                !(GardenSocialUses(egg)) && egg.Position.DistanceTo(player.Position)<1.65f)
                .OrderBy(egg=>egg.Position.DistanceSquaredTo(player.Position)).FirstOrDefault();
            if (resident!=null && (!CanPetMori() || resident==mealResident || resident.Position.DistanceSquaredTo(player.Position)<friend.Position.DistanceSquaredTo(player.Position)))
            {
                Face(resident.Position); resident.Pet(eatingGift); pettedResident=resident;
                petSession=true; petHoldElapsed=0; pettingTime=.95f;
                Notify(eatingGift ? $"{resident.Chao?.Name} did not want its meal interrupted." : $"{resident.Chao?.Name} enjoyed being petted."); Save(); return;
            }
        }
        if (!CanPetMori() && !ateMori) return;
        bool eating=moriInterests.InterruptMeal(friend,friendArt) || ateMori;
        if (moriLeisure.WatchingSky) moriRising.Begin(friendArt);
        moriLeisure.Cancel(friendArt);
        Face(friend.Position); petSession=true; pettedResident=null; petHoldElapsed=0; pettingTime=.95f;
        wanderTarget=friend.Position; wanderTime=0; callTime=0; swimmingTrip=false;
        moriTouch.Begin(pet,friendArt,eating); petCooldown=12;
        Notify(eating ? "Mori did not want his meal interrupted." : "Mori enjoyed being petted. Care +1."); Save();
    }

    private TrainingAnimal? NearbyAnimal() => zone == GardenZone.Garden
        ? world.GetChildren().OfType<TrainingAnimal>().Where(animal =>
            animal.Available && FlatDistance(player.Position,animal.Position)<1.65f)
            .OrderBy(animal=>player.Position.DistanceSquaredTo(animal.Position)).FirstOrDefault()
        : null;
}
