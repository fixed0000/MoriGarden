using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// U.8.5: the main Tamagochi of the save is an ordinary garden Tamagochi with a name. Its body is the node
// `friend`, its model `friendArt`, its state the root PetState; it lives through the same interaction
// layer as every resident (TamagochiInteractionLayer). Only these data differ.
public partial class GardenGame
{
    // The colour of its shells and of what is said about it: that of its genes; an unpainted (Normal) first Pet came from a white egg.
    internal string MainTamagochiColor=>pet.Genome?.Colour.Shown is {} shown and not TamagochiGenome.Normal ? shown : "White";
    private bool MainUnpainted=>pet.Genome?.Colour.Shown is null or TamagochiGenome.Normal;

    private sealed class MainTamagochiOwner(GardenGame game) : ITamagochiLayerOwner
    {
        public CharacterBody3D Body=>game.friend;
        public Node3D Art=>game.friendArt;
        public PetState? State=>game.pet;
        public bool Hatched=>!game.pet.IsEgg;
        public string Id=>"main";
        public string Color=>game.MainTamagochiColor;
        public ITamagochiAutonomyLocation Location=>game;
        public Node3D World=>game.world;
        public GardenActivityAdapter Adapter=>game.MainActivity;
        public GardenActivityContext ActivityContext=>game.ActivityContext;
        public bool WateringUsesBody=>game.GardenWateringUses(Body);
        public GardenActivityAdapter? AdapterIfCreated=>game.mainActivity;
        public GardenCourtship? Courtship=>game.courtship;
        public AudioStreamPlayer3D SwimSound=>game.mainSwimSound;
        public TamagochiAutonomyEnvironment Environment=>game.TamagochiEnvironment;
        public void StepPhysiology(float dt)=>game.StepMainPhysiology(dt);
        public void Place(Vector3 at)=>game.friend.Position=at;
        public void Hatch()=>game.HatchMori();
    }
    // Created on first use, after the fields: the executor (moriAutonomy) was created where Mori's
    // leisure used to be (its construction draws GD.Randf).
    private TamagochiInteractionLayer? mainLayer;
    internal TamagochiInteractionLayer MainLayer=>mainLayer ??=new TamagochiInteractionLayer(new MainTamagochiOwner(this),moriAutonomy);

    // The garden Tamagochi bodies of this area: the main Tamagochi (when its body is here) and the residents.
    private IEnumerable<TamagochiInteractionLayer> GardenTamagochi()
    {
        if (friend.Visible) yield return MainLayer;
        foreach (var egg in GardenResidents) yield return egg.Layer;
    }
    private IEnumerable<TamagochiInteractionLayer> PlayerCareTamagochi()
    {
        if(expeditionTeam is {} team)
            return team.Members.Select(member=>member.Layer).Concat(GardenTamagochi());
        return GardenTamagochi();
    }
    private IEnumerable<TamagochiInteractionLayer> ZoneInteractionLayers()=>
        expeditionTeam is {} team ? team.Members.Select(member=>member.Layer).Concat(GardenTamagochi()) : GardenTamagochi();
    private TamagochiInteractionLayer? LayerOf(GodotObject? body)=>body==friend ? MainLayer : body is GardenEgg egg ? egg.Layer : null;
    private static string NameOf(TamagochiInteractionLayer tamagochi)=>tamagochi.State?.Name ?? "the Tamagochi";

    // U.8.5в: what the player's hands hold (any garden Tamagochi, the main one too).
    private TamagochiInteractionLayer? heldTamagochi;

    // The player's hands hold a Tamagochi: a garden Tamagochi (heldTamagochi) or an expedition companion. Every Tamagochi
    // the same (U.8.5з; before, only the main Tamagochi's carry contract counted, in the expedition too).
    private bool HandsHoldTamagochi=>heldTamagochi!=null || heldCompanion!=null;

    // The hands let go of whatever Tamagochi they hold, where it is (a race, a loaded save): any Tamagochi.
    private void EmptyHandsOfTamagochi()
    {
        if (heldTamagochi is not {} tamagochi) return;
        tamagochi.LeaveHands("set down");
        heldTamagochi=null;
    }

    // One frame of a Tamagochi in the player's hands (the same for every Tamagochi).
    private void HoldInHands(TamagochiInteractionLayer tamagochi,float dt)
    {
        tamagochi.Hold(CarryPoint(HandPosition()-Vector3.Up*TamagochiBody.CarryOffset(tamagochi.Body,tamagochi.Hatched)),!tamagochi.Hatched && Held(Key.X),dt);
        tamagochi.Body.Rotation=player.Rotation; tamagochi.PrepareActivityFrame(dt);
    }

    // The hands put the Tamagochi down (thrown: it flies). The same set-down for every Tamagochi.
    private void ReleaseHeldTamagochi(bool toss)
    {
        var tamagochi=heldTamagochi!;
        ReleaseObject(tamagochi.Body.Position,toss,impulse=>
        {
            // Shared set-down contract, asked again right before the release.
            if (heldTamagochi==tamagochi) heldTamagochi=null;
            if (toss) { tamagochi.Release(impulse,true); return; }
            if (tamagochi.Hatched) setDownTo=SafeTamagochiSetDown(tamagochi.Body,tamagochi.State,setDownTo);
            tamagochi.Body.Position=setDownTo;
            ApplyLayerStep(tamagochi,tamagochi.SetDownHere());
        });
        if (!toss)
        {
            // The spot is kept in the area (around trunks and rocks, water allowed), then on its ground.
            setDownTo=KeepInGarden(tamagochi.Body.Position,allowWater:true);
            var ray=PhysicsRayQueryParameters3D.Create(setDownTo+Vector3.Up*(tamagochi.Body.Position.Y+1),setDownTo+Vector3.Down*3,1);
            var ground=GetWorld3D().DirectSpaceState.IntersectRay(ray);
            if (ground.Count>0) setDownTo.Y=((Vector3)ground["position"]).Y;
            if (tamagochi.Hatched) setDownTo=SafeTamagochiSetDown(tamagochi.Body,tamagochi.State,setDownTo);
        }
        Notify(toss ? $"{NameOf(tamagochi)} was thrown." : $"You set {NameOf(tamagochi)} down.");
    }

    // What a step of any Tamagochi's layer asks of its owner and the garden: a landing is recorded, a hatched
    // egg gets its new body, a hard bump is told, anything changed is saved.
    private void ApplyLayerStep(TamagochiInteractionLayer tamagochi,TamagochiLayerStep step)
    {
        if (step.Landed) tamagochi.Owner.Place(tamagochi.Body.Position);
        if (step.Hatch) tamagochi.Owner.Hatch();
        if (step.Upset) TellBump(tamagochi);
        if (step.Changed) Save();
    }
    internal void ResidentHatched(GardenEgg egg){ recentHatch=egg; recentCardTime=8; Notify("The shell cracked. A new Tamagochi hatched!"); }

    // U.8.5ж: one physics frame of any Tamagochi of the area — the residents' loop and the main Tamagochi's call
    // (at their old places in the frame) take the same one. Frozen by the machine, used by a social
    // session, in the hands, else its own frame (autonomy or flight); physiology once.
    private void StepTamagochi(TamagochiInteractionLayer tamagochi,float dt)
    {
        if (tamagochi.InMachine) tamagochi.StepFrozen(dt);
        else if (tamagochi.Handoff is {} handoff) handoff.Step(dt); // G.4: with a member of staff
        else if (GardenSocialUses(tamagochi.Body)) tamagochi.SocialFrame(dt);
        else if (tamagochi==heldTamagochi) HoldInHands(tamagochi,dt);
        else ApplyLayerStep(tamagochi,tamagochi.Advance(dt,new(FruitSlots(),GardenToys,FruitCarrier,CanInGarden)));
        tamagochi.EndPhysiologyFrame(dt);
    }

    // The main Tamagochi's body is in this area unless it is elsewhere (not visible) or racing in the
    // stadium (the race owns it). Test fixture, not a Tamagochi rule: the smoke check holds the body still
    // in a few opening frames.
    private void StepMainTamagochi(float dt)
    {
        bool here=friend.Visible;
        bool fixtureHold=testMode && (frame is >=15 and <=44 || frame is >=95 and <=114 || frame is >=132 and <=145 || frame is >=166 and <=209 || frame is >=240 and <=289);
        if (here && !racing && !fixtureHold) StepTamagochi(MainLayer,dt);
        else MainLayer.EndPhysiologyFrame(dt,stepIfMissing:here);
    }

    // What one step of a Tamagochi's layer asks of the garden: a hard rock bump is told (at most once in
    // 10 s per Tamagochi), anything changed is saved.
    private readonly Dictionary<TamagochiInteractionLayer,float> bumpNotices=new();
    private bool TellBump(TamagochiInteractionLayer tamagochi)
    {
        if (bumpNotices.TryGetValue(tamagochi,out float last) && time-last<10) return false;
        bumpNotices[tamagochi]=time;
        Notify($"{NameOf(tamagochi)} bumped into a rock and is upset.");
        return true;
    }
}
