using Godot;
using System;

namespace Mori;

// G.3A: the flute a Tamagochi learned at the Tamagochi Academy. It belongs to that one Tamagochi: it rides along
// out of sight and appears in the Tamagochi's paws when the Tamagochi decides to play it (the usual toy play
// session, autonomy, habits and learned preferences). No other Tamagochi and not the player can take it.
public partial class LearnedFlute : ToyCar
{
    internal string OwnerId { get; init; }="";
    internal Func<string,(CharacterBody3D? Body,PetState? State)>? Owner { get; set; }
    private const float FollowDistance=4.5f;
    public LearnedFlute(){IsFlute=true;}
    internal override bool PlayerCanTake=>false;
    internal override bool UsableBy(PetState tamagochi)=>Owner?.Invoke(OwnerId).State is {} state && ReferenceEquals(state,tamagochi) &&
        TamagochiAcademy.Level(tamagochi,TamagochiLessonCatalog.Flute)>0;
    public override void Advance(float dt)
    {
        base.Advance(dt);
        bool inPaws=player!=null;
        // Out of play it stays near its Tamagochi (out of sight), so the Tamagochi can play wherever it wanders.
        // It moves only when the Tamagochi is far away, never while the Tamagochi walks up to it.
        if(!inPaws && cooldown<=0 && Owner?.Invoke(OwnerId).Body is {} body && IsInstanceValid(body) && body.Position.DistanceTo(Position)>FollowDistance)
        {Position=body.Position+Vector3.Back*.60f;Rotation=Vector3.Zero;}
        Visible=inPaws;
    }
}
