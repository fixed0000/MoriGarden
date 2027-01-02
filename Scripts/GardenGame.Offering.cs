using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public partial class GardenGame
{
    private readonly object offeringThought=new();
    private const float OfferReach=.70f;
    private void UpdateOffering(float dt)
    {
        if ((offerTime>0 || thinkTime>0 || eatTime>0) &&
            offeredTamagochi is { InWaterForOffer:true })
        {
            FinishOffer();
            heldFruit?.Hold(HandPosition()); heldToy?.Hold(HandPosition()); heldShell?.Hold(HandPosition());
            return;
        }

        bool walking=!Camping && MovementAxes().LengthSquared()>.01f;
        bool Faces(Vector3 at,float range)
        {
            Vector3 delta=at-player.Position; delta.Y=0;
            Vector3 forward=Vector3.Back.Rotated(Vector3.Up,player.Rotation.Y);
            return player.Position.DistanceTo(at)<range && delta.LengthSquared()>.04f &&
                forward.Dot(delta.Normalized())>.76f;
        }
        if (offerTime>0 && offeredTamagochi is {} turned && (walking || !Faces(turned.Body.Position,1.4f)))
        {
            if (heldFruit!=null)
            {
                turned.State?.ChangeRelationship(-.28f);
                Save();
            }
            turned.ConfuseOverOffer();
            offerTime=0;
            FinishOffer();
            var hands=HandPosition();
            heldFruit?.Hold(hands);
            heldToy?.Hold(hands);heldShell?.Hold(hands);
            if (heldAnimal!=null) heldAnimal.Position=hands;
            return;
        }
        if (offerTime<=0 && eatTime<=0 && thinkTime<=0 && (heldFruit!=null || heldAnimal!=null || heldToy!=null || heldShell!=null) &&
            !racing && !HandsHoldTamagochi && !pickingItem && releasePose<=0 && machineLoad<=0 && !walking)
        {
            // U.8.5г: one rule for every Tamagochi: the nearest one that can receive and faces the player
            // (on a tie the first listed, the main Tamagochi). A temporarily unwilling nearest receiver
            // does not send the gift past it.
            var candidate=(heldFruit!=null ? PlayerCareTamagochi() : GardenTamagochi())
                .Where(tamagochi=>(!Camping || tamagochi==campGuest?.Layer) && tamagochi.State is { CanAct:true } && tamagochi.CanReceive &&
                    Faces(tamagochi.Body.Position,1.25f))
                .OrderBy(tamagochi=>player.Position.DistanceSquaredTo(tamagochi.Body.Position)).FirstOrDefault();
            // Whoever is awake answers, busy or not: a game, a meal or a stroll stops for it. Only up on a perch or on the
            // rocks nobody can put on a shell.
            if (heldShell!=null && candidate!=null && (candidate.Autonomy.Perch.Active || candidate.Motion.OnCliffRoute)) candidate=null;
            if (candidate==null) LookAtGift(dt);
            if (candidate!=null)
            {
                offeredTamagochi=candidate;
                offerTime=HandoffDuration;
                welcomeFruit=heldFruit!=null && candidate.AnticipatesFruit;
                if (welcomeFruit) candidate.Upset=0;
                rejectFruit=heldFruit!=null && candidate.State!.Fullness>=99.9f;
                rejectToy=heldToy!=null && candidate.State!.Fun>=99.9f;
                CharacterBody3D receiver=candidate.Body;
                tamagochiGreeting.Begin(candidate.Art); preparingGift=true; offerLean=0;
                foreach(var item in GardenToys) item.CancelPlay(receiver);
                CancelSharedFor(receiver,"Player offered an item"); introductions.Cancel(receiver,"Player offered an item"); CanInGarden?.Cancel(receiver);
                candidate.ReserveForOffer();
            }
        }
        if (offeredTamagochi is not { State:{} recipient } target)
        {
            // No receiver: nothing is handed over; the hands keep what they carry.
            offerTime=thinkTime=eatTime=0;
            heldFruit?.Hold(CarryPoint(HandPosition(),.18f));
            heldToy?.Hold(CarryPoint(HandPosition()));heldShell?.Hold(CarryPoint(HandPosition(),.26f));
            return;
        }
        CharacterBody3D subject=target.Body;
        Node3D art=target.Art;
        Vector3 mouth=subject.Position+new Vector3(0,.225f,.135f).Rotated(Vector3.Up,subject.Rotation.Y);
        if (offerTime>0)
        {
            if (preparingGift)
            {
                if (!tamagochiGreeting.Step(subject,art,player.Position,dt))
                {
                    heldFruit?.Hold(HandPosition()); heldToy?.Hold(HandPosition()); heldShell?.Hold(HandPosition());
                    if (heldAnimal!=null) heldAnimal.Position=HandPosition();
                    return;
                }
                preparingGift=false;
            }
            offerTime=Math.Max(0,offerTime-dt);
            float progress=1-offerTime/HandoffDuration;
            // A short step nearer: the hands must come to the paws.
            var toReceiver=subject.Position-player.Position;toReceiver.Y=0;
            float nearer=Mathf.Clamp(toReceiver.Length()-OfferReach,0,Mathf.Min(dt,.05f)*1.6f);
            if(nearer>0 && !Camping)player.MoveAndCollide(toReceiver.Normalized()*nearer);
            if (heldFruit!=null)
            {
                Vector3 toPlayer=player.Position-subject.Position;
                subject.Rotation=new(0,Mathf.LerpAngle(subject.Rotation.Y,
                    Mathf.Atan2(toPlayer.X,toPlayer.Z),1-Mathf.Exp(-21*dt)),0);
            }
            offerLean=Mathf.SmoothStep(0,1,Mathf.Clamp(progress/.83f,0,1));
            if(!Camping)
            {
                avatarWalk?.UpperBody(.80f*offerLean,0);
                playerArt.Position=new(0,-BodyDrop(.54f)*offerLean,0);
                avatarWalk?.Crouch(-playerArt.Position.Y);
            }
            var receiverFront=Vector3.Back.Rotated(Vector3.Up,subject.Rotation.Y);
            var pawGrip=subject.Position+Vector3.Up*.16f+receiverFront*.19f;
            ImportedTamagochi.ReceivePose(art,Mathf.SmoothStep(0,1,Mathf.Clamp((progress-.50f)/.46f,0,1)));
            avatarWalk?.Arms(true,0,0);
            avatarWalk?.ReachWithHands(pawGrip,Vector3.Right.Rotated(Vector3.Up,player.Rotation.Y),offerLean,.065f);SwayScarf(dt);
            var handoff=HandPosition();
            heldFruit?.Hold(handoff);
            heldToy?.Hold(handoff);heldShell?.Hold(handoff);
            if (heldAnimal!=null) heldAnimal.Position=handoff;
            if (offerTime==0)
            {
                heldFruit?.Hold(pawGrip);
                if (heldToy!=null) heldToy.HoldByTamagochi(subject,art);
                if (heldAnimal!=null) heldAnimal.Position=pawGrip;
                if(heldShell!=null)BeginShellThought(recipient);
                else if (heldAnimal!=null || heldToy!=null)
                {
                    if (heldAnimal!=null)
                    {
                        thinkTime=2; // Petting animation after the handoff.
                        ImportedTamagochi.PetAnimalPose(art,thinkTime);
                    }
                    else
                    {
                        string itemId=heldToy!.PreferenceId;
                        float familiarity=recipient.LearnedPreferences.ToyPreferences.TryGetValue(itemId,out var learned)
                            ? Mathf.Clamp(.55f+.13f*learned.ExperienceCount,0,1) : .4f;
                        float experience=recipient.LearnedPreferences.EffectiveBias(LearnedItemGroup.Toy,
                            itemId,recipient.History.Seconds);
                        var profile=TamagochiDecisionEngine.Deliberate(recipient,new(itemId,
                            "Consider offered toy",1-familiarity,familiarity,experience,.15f,.08f,rejectToy ? 2 : 1));
                        TamagochiDecisionEngine.BeginThought(recipient,offeringThought,profile);
                        thinkTime=Math.Max(float.Epsilon,profile.Seconds);
                        if(profile.Seconds>0)art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.SetThinking(true);
                    }
                }
                else if (heldFruit!=null)
                {
                    fruitMeal.Begin(heldFruit,recipient,pawGrip,rejectFruit,GameContext.ActiveCharacter);
                    eatTime=fruitMeal.Duration;
                    (art.FindChild("MoodOrb",true,false) as EmotionOrb)?.Celebrate();
                }
            }
        }
        else if (thinkTime>0)
        {
            thinkTime=Math.Max(0,thinkTime-dt);
            if(heldToy!=null || heldShell!=null)
                TamagochiDecisionEngine.AdvanceThought(recipient,offeringThought,dt);
            Vector3 item=subject.Position+new Vector3(-.085f,.16f,.14f).Rotated(Vector3.Up,subject.Rotation.Y);
            heldToy?.Hold(item);
            if (heldAnimal!=null)
                heldAnimal.Position=subject.Position+new Vector3(.04f,.16f,.14f).Rotated(Vector3.Up,subject.Rotation.Y);
            if (thinkTime>0)
            {
                if(heldShell!=null)ShellThoughtPose(art,subject);
                else if (heldAnimal!=null) ImportedTamagochi.PetAnimalPose(art,thinkTime);
                else
                {
                    heldToy?.HoldByTamagochi(subject,art);
                    if(TamagochiDecisionEngine.OwnsThought(recipient,offeringThought))
                        art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.SetThinking(true);
                }
            }
            else
            {
                TamagochiThought.Clear(art,recipient,offeringThought);
                CompleteShellOffer(subject,recipient,art);
                if (heldToy!=null)
                {
                    if (!rejectToy && heldToy.BeginReservedPlay(subject,recipient,null,GardenGame.ActionSlotOf(subject)))
                        Notify($"{recipient.Name} is playing with the {heldToy.ItemName}.");
                    else
                    {
                        heldToy.ReleaseCarryGrip();
                        heldToy.Hold(subject.Position-subject.GlobalBasis.Z*.25f+Vector3.Up*.38f);
                        ImportedTamagochi.DiscardPose(art);
                        heldToy.Toss(RejectImpulse(subject));
                        Notify($"{recipient.Name} threw the {heldToy.ItemName} away.");
                    }
                    heldToy=null;
                }
                if (heldAnimal!=null)
                {
                    ConsumeBagAnimal(heldAnimal);
                    string gained=recipient.TrainWithSpecies(heldAnimal.SpeciesId);
                    recipient.History.Record(TamagochiMemoryKind.AnimalSeen,"animal-"+heldAnimal.SpeciesId,recipient.History.LastArea,$"Became acquainted with a {heldAnimal.AnimalName.ToLowerInvariant()}.",.7f,.75f);
                    GardenEgg.ShellBurst(subject,Colors.White,sparkles:true);
                    heldAnimal.ReturnToHabitat(); heldAnimal=null;
                    Notify(gained.Length>0 ? $"{recipient.Name} learned from the animal: {gained} points." : $"{recipient.Name} learned from the animal.");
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
                if (heldFruit.Bites>bites) recipient.ChangeRelationship(.12f*(heldFruit.Bites-bites),fruitMeal.Giver);
            }
            eatTime=heldFruit!=null ? fruitMeal.Remaining : 0;
            if (heldFruit!=null && fruitMeal.Rejected)
            {
                fruitMeal.ThrowBehind(heldFruit,subject,art);
                heldFruit=null;
                target.ShowUpset(fruitMeal.RejectedForTaste ? 1 : 5);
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
                    ImportedTamagochi.SetHappy(art,false);
                    recipient.Delight(6,"welcome fruit");
                }
                Notify(heldFruit.Berry is {} berry ? $"{recipient.Name} ate the {berry.Name}." : $"{recipient.Name} ate the fruit. Stamina progress increased.");
                Save();
                heldFruit.Regrow(); heldFruit=null;
                FinishOffer(true);
            }
            else if (heldFruit!=null && player.Position.DistanceTo(subject.Position)>1.5f)
            {
                // The receiver keeps the meal; the player can pick up and offer another item.
                var food=heldFruit; var progress=fruitMeal;
                FinishOffer(); heldFruit=null; eatTime=0; fruitMeal=new();
                target.ContinueGivenMeal(food,progress);
            }
        }
        else
        {
            heldFruit?.Hold(CarryPoint(HandPosition(),.18f));
            heldToy?.Hold(CarryPoint(HandPosition()));heldShell?.Hold(CarryPoint(HandPosition(),.26f));
        }
    }

    private void FinishOffer(bool completed=false)
    {
        fruitMeal.ReleaseGrip();
        ReleaseShellGrip();
        heldToy?.ReleaseCarryGrip();
        if(!completed){heldShell?.ResetHeldMesh();shellAccepted=false;}
        preparingGift=false;
        if (offeredTamagochi is {} target)
        {
            var art=target.Art;
            if(!completed && target.State is {} receiver &&
                receiver.Deliberation?.Profile.Context.Reason is "Consider offered toy" or "Consider offered shell")
            {
                TamagochiDecisionEngine.CancelThought(receiver,offeringThought,"Handoff interrupted");
                TamagochiThought.Clear(art,receiver,offeringThought);
            }
            art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.SetMealHappy(false);
            if (completed) ImportedTamagochi.PauseAfterAction(art);
            target.FinishOffer(); // U.8.5г: the receiver's wander restarts (every Tamagochi)
        }
        offeredTamagochi=null;
    }

    // Awake, but unable to take anything just now (it swims, is being comforted, is falling in love): it looks at the gift
    // and the player is told why nothing happens. A sleeping one does not notice.
    private float giftNotice;
    private bool InFrontOfPlayer(Vector3 at)
    {
        var way=(at-player.Position) with{Y=0};
        return player.Position.DistanceTo(at)<1.5f && way.LengthSquared()>.04f && way.Normalized().Dot(Vector3.Back.Rotated(Vector3.Up,player.Rotation.Y))>.45f;
    }
    private void LookAtGift(float dt)
    {
        giftNotice=Math.Max(0,giftNotice-dt);
        var near=GardenTamagochi().Where(t=>t.State is {CanAct:true} && !t.CanReceive && !t.Asleep && !t.Autonomy.IslandNap.IsNapping && !t.Held && !t.InFlight && InFrontOfPlayer(t.Body.Position))
            .OrderBy(t=>player.Position.DistanceSquaredTo(t.Body.Position)).FirstOrDefault();
        if(near==null)return;
        ImportedTamagochi.Attend(near.Art,this,HandPosition(),70,.4f);
        if(giftNotice>0 || near.Autonomy.Rising.Active || near.Autonomy.Touch.Active)return;
        giftNotice=6;
        Notify(near.Motion.IsSwimmingAt(near.Body) ? $"{near.State!.Name} looks at it, but needs its paws to swim." : $"{near.State!.Name} looks at it, but cannot take it just now.");
    }
    private bool UsingItem(CharacterBody3D actor) =>
        GardenToys.Any(toy=>toy.PlayedBy(actor)) ||
        CanInGarden?.IsUsing(actor)==true || ballGame.Uses(actor) || musicGroup.Uses(actor) || casualSocial.Uses(actor) || tag.Uses(actor) || together.Uses(actor) || conflicts.Uses(actor) || companionWalk.Uses(actor) || sharedRest.Uses(actor) || care.Uses(actor) ||
        LayerOf(actor)?.Autonomy.Interests.HasMeal==true;

    private static Vector3 RejectImpulse(CharacterBody3D tamagochi) =>
        -tamagochi.GlobalBasis.Z.Normalized()*2.8f+Vector3.Up*2.4f;

    private ToyCar? NearbyToy() => GardenToys
        .Where(toy=>toy.PlayerCanTake && toy.Position.DistanceTo(player.Position)<1.55f)
        .OrderBy(toy=>toy.Position.DistanceSquaredTo(player.Position)).FirstOrDefault();

    private bool CanStoreFruit() => !racing && !pickingItem && releasePose<=0 && offerTime<=0 &&
        eatTime<=0 && heldFruit is { Bites:0,Berry:null } && pet.FruitCount(heldFruit.Kind)<12;
    private bool CanOfferBagFruit(bool heart=false) => !racing && (heart ? pet.BagHeartFruit : pet.BagFruit)>0 && heldFruit==null &&
        heldAnimal==null && heldShell==null && !HandsHoldTamagochi && heldToy==null && offerTime<=0 && thinkTime<=0 && eatTime<=0 &&
        TamagochiReadyNearby(2.1f);
    // U.8.5г: a Tamagochi that can act and receive is within range (the same rule for every Tamagochi).
    private bool TamagochiReadyNearby(float range) => PlayerCareTamagochi().Any(tamagochi=>tamagochi.CanReceive && tamagochi.State is { CanAct:true } &&
        player.Position.DistanceTo(tamagochi.Body.Position)<range);
    internal void SaveExpeditionCare()=>Save();

    private void Face(Vector3 target)
    {
        Vector3 delta=target-player.Position;
        if (delta.X*delta.X+delta.Z*delta.Z>.001f)
            player.Rotation=new(0,Mathf.Atan2(delta.X,delta.Z),0);
    }
}
