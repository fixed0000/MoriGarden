using Godot;

namespace Mori;

internal sealed class TamagochiGreeting
{
    private readonly TamagochiRising rise=new();
    private float age;
    public void Begin(Node3D art)
    {
        age=0; rise.Cancel();
        if (art.Basis.Y.Normalized().Dot(Vector3.Up)<.8f) rise.Begin(art);
        else ImportedTamagochi.StandForAction(art);
    }
    public bool Step(CharacterBody3D actor,Node3D art,Vector3 player,float dt)
    {
        age+=dt;
        if (rise.Active) rise.Step(art,dt);
        var delta=player-actor.Position;
        float target=Mathf.Atan2(delta.X,delta.Z);
        actor.Rotation=new(0,Mathf.RotateToward(actor.Rotation.Y,target,dt*8),0);
        if (!rise.Active) ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);
        if (rise.Active || age<.18f || Mathf.Abs(Mathf.AngleDifference(actor.Rotation.Y,target))>.06f) return false;
        ImportedTamagochi.ClearActionPause(art);
        return true;
    }
}
