using Godot;

namespace Mori;

// The flower one Pet gives another: upright at the end of the paw, and gone as soon as nobody holds it.
internal partial class MeetingFlower : Node3D
{
    private float kept;
    internal void Hold(Vector3 at,float open){kept=.12f;Visible=open>.02f;GlobalTransform=new(Basis.FromScale(Vector3.One*Mathf.Max(.02f,open)),at+Vector3.Up*.035f*open);}
    public override void _Process(double delta){kept-=(float)delta;if(kept<=0)QueueFree();}
}
