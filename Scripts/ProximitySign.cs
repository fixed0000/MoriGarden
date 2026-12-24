using Godot;

namespace Mori;

public partial class ProximitySign : Node3D
{
    private Node3D? player;
    // G.3B: a close camera (the doctor's exam view) can hold the sign hidden.
    internal bool Suppressed;
    public override void _Process(double delta)
    {
        player ??= GetTree().GetFirstNodeInGroup("garden_player") as Node3D;
        Visible = !Suppressed && player != null && GlobalPosition.DistanceSquaredTo(player.GlobalPosition)<42;
    }
}
