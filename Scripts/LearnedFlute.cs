using Godot;
using System;

namespace Mori;

// G.3A: the flute a Chao learned at the Chao Academy. It belongs to that one Chao: it rides along
// out of sight and appears in the Chao's paws when the Chao decides to play it (the usual toy play
// session, autonomy, habits and learned preferences). No other Chao and not the player can take it.
public partial class LearnedFlute : ToyCar
{
    internal string OwnerId { get; init; }="";
    internal Func<string,(CharacterBody3D? Body,PetState? State)>? Owner { get; set; }
    private const float FollowDistance=4.5f;
    public LearnedFlute(){IsFlute=true;}
    internal override bool PlayerCanTake=>false;
    internal override bool UsableBy(PetState chao)=>Owner?.Invoke(OwnerId).State is {} state && ReferenceEquals(state,chao) &&
        ChaoAcademy.Level(chao,ChaoLessonCatalog.Flute)>0;
    public override void Advance(float dt)
    {
        base.Advance(dt);
        bool inPaws=player!=null;
        // Out of play it stays near its Chao (out of sight), so the Chao can play wherever it wanders.
        // It moves only when the Chao is far away, never while the Chao walks up to it.
        if(!inPaws && cooldown<=0 && Owner?.Invoke(OwnerId).Body is {} body && IsInstanceValid(body) && body.Position.DistanceTo(Position)>FollowDistance)
        {Position=body.Position+Vector3.Back*.60f;Rotation=Vector3.Zero;}
        Visible=inPaws;
    }
}
