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
        public GardenGame? Garden=>game;
        public Node3D World=>game.world;
        public GardenActivityAdapter Adapter=>game.MainActivity;
        public GardenActivityAdapter? AdapterIfCreated=>game.mainActivity;
        public GardenCourtship? Courtship=>game.courtship;
        public AudioStreamPlayer3D SwimSound=>game.mainSwimSound;
        public ChaoAutonomyEnvironment Environment=>game.ChaoEnvironment;
        public void StepPhysiology(float dt)=>game.StepMoriFramePhysiology(dt);
        public void Place(Vector3 at)=>game.friend.Position=at;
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
    private ChaoInteractionLayer? LayerOf(GodotObject? body)=>body==friend ? MainLayer : body is GardenEgg egg ? egg.Layer : null;
    private static string NameOf(ChaoInteractionLayer chao)=>chao.State?.Name ?? "the Chao";

    // U.8.5в: what the player's hands hold (any garden Chao, the main one too).
    private ChaoInteractionLayer? heldChao;

    // One frame of a Chao in the player's hands (the same for every Chao).
    private void HoldInHands(ChaoInteractionLayer chao,float dt)
    {
        chao.Hold(CarryPoint(HandPosition()-Vector3.Up*(chao.Hatched ? .14f : .19f)),!chao.Hatched && Held(Key.X),dt);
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
        if (chao.Owner is GardenEgg egg)
        {
            bool wasHatched=egg.Data.Hatched;
            egg.ApplyStep(step);
            if (!wasHatched && egg.Data.Hatched) { recentHatch=egg; recentCardTime=8; Notify("The shell cracked. A new Chao hatched!"); }
        }
        else if (step.Hatch) HatchMori();
        if (step.Upset) TellBump(chao);
        if (step.Changed) Save();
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
