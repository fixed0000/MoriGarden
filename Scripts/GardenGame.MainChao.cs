using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// U.8.5: the main Chao of the save is an ordinary garden Chao with a name. Its body is the node
// `friend`, its model `friendArt`, its state the root PetState; it lives through the same interaction
// layer as every resident (ChaoInteractionLayer). Only these data differ.
public partial class GardenGame
{
    // The main Chao's real colour: its model is not painted (the unpainted model is white).
    internal const string MainChaoColor="White";

    private sealed class MainChaoOwner(GardenGame game) : IChaoLayerOwner
    {
        public CharacterBody3D Body=>game.friend;
        public Node3D Art=>game.friendArt;
        public PetState? State=>game.pet;
        public bool Hatched=>!game.pet.IsEgg;
        public string Id=>"main";
        public string Color=>MainChaoColor;
        public IChaoAutonomyLocation Location=>game;
        public Node3D World=>game.world;
        public GardenActivityAdapter Adapter=>game.MainActivity;
        public GardenActivityContext ActivityContext=>game.ActivityContext;
        public bool WateringUsesBody=>game.GardenWateringUses(Body);
        public GardenActivityAdapter? AdapterIfCreated=>game.mainActivity;
        public GardenCourtship? Courtship=>game.courtship;
        public AudioStreamPlayer3D SwimSound=>game.mainSwimSound;
        public ChaoAutonomyEnvironment Environment=>game.ChaoEnvironment;
        public void StepPhysiology(float dt)=>game.StepMainPhysiology(dt);
        public void Place(Vector3 at)=>game.friend.Position=at;
        public void Hatch()=>game.HatchMori();
    }
    // Created on first use, after the fields: the executor (moriAutonomy) was created where Mori's
    // leisure used to be (its construction draws GD.Randf).
    private ChaoInteractionLayer? mainLayer;
    internal ChaoInteractionLayer MainLayer=>mainLayer ??=new ChaoInteractionLayer(new MainChaoOwner(this),moriAutonomy);

    // The garden Chao bodies of this area: the main Chao (when its body is here) and the residents.
    private IEnumerable<ChaoInteractionLayer> GardenChao()
    {
        if (friend.Visible) yield return MainLayer;
        foreach (var egg in GardenResidents) yield return egg.Layer;
    }
    private IEnumerable<ChaoInteractionLayer> PlayerCareChao()
    {
        if(zone==GardenZone.Expedition && expeditionTeam is {} team)
            return team.Members.Select(member=>member.Layer);
        return GardenChao();
    }
    private IEnumerable<ChaoInteractionLayer> ZoneInteractionLayers()=>
        expeditionTeam is {} team ? team.Members.Select(member=>member.Layer) : GardenChao();
    private ChaoInteractionLayer? LayerOf(GodotObject? body)=>body==friend ? MainLayer : body is GardenEgg egg ? egg.Layer : null;
    private static string NameOf(ChaoInteractionLayer chao)=>chao.State?.Name ?? "the Chao";

    // U.8.5в: what the player's hands hold (any garden Chao, the main one too).
    private ChaoInteractionLayer? heldChao;

    // The player's hands hold a Chao: a garden Chao (heldChao) or an expedition companion. Every Chao
    // the same (U.8.5з; before, only the main Chao's carry contract counted, in the expedition too).
    private bool HandsHoldChao=>heldChao!=null || heldCompanion!=null;

    // The hands let go of whatever Chao they hold, where it is (a race, a loaded save): any Chao.
    private void EmptyHandsOfChao()
    {
        if (heldChao is not {} chao) return;
        chao.LeaveHands("set down");
        heldChao=null;
    }

    // One frame of a Chao in the player's hands (the same for every Chao).
    private void HoldInHands(ChaoInteractionLayer chao,float dt)
    {
        chao.Hold(CarryPoint(HandPosition()-Vector3.Up*ChaoBody.CarryOffset(chao.Body,chao.Hatched)),!chao.Hatched && Held(Key.X),dt);
        chao.Body.Rotation=player.Rotation; chao.PrepareActivityFrame(dt);
    }

    // The hands put the Chao down (thrown: it flies). The same set-down for every Chao.
    private void ReleaseHeldChao(bool toss)
    {
        var chao=heldChao!;
        ReleaseObject(chao.Body.Position,toss,impulse=>
        {
            // Shared set-down contract, asked again right before the release.
            if (heldChao==chao) heldChao=null;
            if (toss) { chao.Release(impulse,true); return; }
            if (chao.Hatched) setDownTo=SafeChaoSetDown(chao.Body,chao.State,setDownTo);
            chao.Body.Position=setDownTo;
            ApplyLayerStep(chao,chao.SetDownHere());
        });
        if (!toss)
        {
            // The spot is kept in the area (around trunks and rocks, water allowed), then on its ground.
            setDownTo=KeepInGarden(chao.Body.Position,allowWater:true);
            var ray=PhysicsRayQueryParameters3D.Create(setDownTo+Vector3.Up*(chao.Body.Position.Y+1),setDownTo+Vector3.Down*3,1);
            var ground=GetWorld3D().DirectSpaceState.IntersectRay(ray);
            if (ground.Count>0) setDownTo.Y=((Vector3)ground["position"]).Y;
            if (chao.Hatched) setDownTo=SafeChaoSetDown(chao.Body,chao.State,setDownTo);
        }
        Notify(toss ? $"{NameOf(chao)} was thrown." : $"You set {NameOf(chao)} down.");
    }

    // What a step of any Chao's layer asks of its owner and the garden: a landing is recorded, a hatched
    // egg gets its new body, a hard bump is told, anything changed is saved.
    private void ApplyLayerStep(ChaoInteractionLayer chao,ChaoLayerStep step)
    {
        if (step.Landed) chao.Owner.Place(chao.Body.Position);
        if (step.Hatch) chao.Owner.Hatch();
        if (step.Upset) TellBump(chao);
        if (step.Changed) Save();
    }
    internal void ResidentHatched(GardenEgg egg){ recentHatch=egg; recentCardTime=8; Notify("The shell cracked. A new Chao hatched!"); }

    // U.8.5ж: one physics frame of any Chao of the area — the residents' loop and the main Chao's call
    // (at their old places in the frame) take the same one. Frozen by the machine, used by a social
    // session, in the hands, else its own frame (autonomy or flight); physiology once.
    private void StepChao(ChaoInteractionLayer chao,float dt)
    {
        if (chao.InMachine) chao.StepFrozen(dt);
        else if (chao.Handoff is {} handoff) handoff.Step(dt); // G.4: with a member of staff
        else if (GardenSocialUses(chao.Body)) chao.SocialFrame(dt);
        else if (chao==heldChao) HoldInHands(chao,dt);
        else ApplyLayerStep(chao,chao.Advance(dt,new(FruitSlots(),GardenToys,FruitCarrier,CanInGarden)));
        chao.EndPhysiologyFrame(dt);
    }

    // The main Chao's body is in this area unless it is elsewhere (not visible) or racing in the
    // stadium (the race owns it). Test fixture, not a Chao rule: the smoke check holds the body still
    // in a few opening frames.
    private void StepMainChao(float dt)
    {
        bool here=friend.Visible;
        bool fixtureHold=testMode && (frame is >=15 and <=44 || frame is >=95 and <=114 || frame is >=132 and <=145 || frame is >=166 and <=209 || frame is >=240 and <=289);
        if (here && !racing && !fixtureHold) StepChao(MainLayer,dt);
        else MainLayer.EndPhysiologyFrame(dt,stepIfMissing:here);
    }

    // What one step of a Chao's layer asks of the garden: a hard rock bump is told (at most once in
    // 10 s per Chao), anything changed is saved.
    private readonly Dictionary<ChaoInteractionLayer,float> bumpNotices=new();
    private bool TellBump(ChaoInteractionLayer chao)
    {
        if (bumpNotices.TryGetValue(chao,out float last) && time-last<10) return false;
        bumpNotices[chao]=time;
        Notify($"{NameOf(chao)} bumped into a rock and is upset.");
        return true;
    }
}
