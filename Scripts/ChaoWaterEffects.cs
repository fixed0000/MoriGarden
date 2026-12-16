using Godot;

namespace Mori;

// U.8.5д: the water presentation of one Chao — the wake ring around the body and the paddling
// splashes — the same component on every Chao (the executor shows it, the layer hides it every frame
// before the step). The nodes are made on the Chao's body the first time it touches water.
internal sealed class ChaoWaterEffects
{
    private Node3D? body;
    private MeshInstance3D? ring;
    private CpuParticles3D? drops;

    private bool Attached(Node3D at)=>body==at && GodotObject.IsInstanceValid(ring) && GodotObject.IsInstanceValid(drops);

    private void Attach(Node3D at)
    {
        if (Attached(at)) return;
        body=at;
        ring=GardenArt.Shape(at,new TorusMesh { InnerRadius=.14f,OuterRadius=.17f },new(0,.017f,0),Vector3.One,new("92bac2"));
        ring.Hide();
        drops=GardenGame.CreateSplashes(at);
    }

    // The ring node (made if missing): what a check looks at.
    internal MeshInstance3D RingOn(Node3D at){ Attach(at); return ring!; }

    // Before the step: nothing shows unless the step shows it again.
    internal void Hide()
    {
        if (GodotObject.IsInstanceValid(ring)) ring!.Visible=false;
        if (GodotObject.IsInstanceValid(drops)) drops!.Emitting=false;
    }

    // visible: the body is in the water; pulse: the ring also breathes (time: the garden's clock).
    internal void Ring(Node3D at,bool visible,bool pulse,float time)
    {
        if (!visible && !Attached(at)) return;
        Attach(at);
        ring!.Visible=visible;
        if (pulse) ring.Scale=new Vector3(1,1,1)*(1 + .14f*Mathf.Sin(time*4));
    }

    // Splashes at the water line while paddling.
    internal void Splash(Node3D at,bool on)
    {
        if (!on && !Attached(at)) return;
        Attach(at);
        GardenGame.SetSplashes(drops!,on,at.Position.Y);
    }
}
