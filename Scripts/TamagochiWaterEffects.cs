using Godot;

namespace Mori;

// U.8.5д: the water presentation of one Tamagochi — the wake ring around the body and the paddling
// splashes — the same component on every Tamagochi (the executor shows it, the layer hides it every frame
// before the step). The ring is made on the Tamagochi's body the first time it touches water, the splash
// particles the first time they are switched on. Godot's particle constructor draws its seed from the
// global random stream (the one GD.Randf uses): a presentation node must not change behaviour, so the
// particles come from a spare set the garden makes once at its start (Prepare), where the main Tamagochi's
// own splashes were made before U.8.5; only past that set is a new one made.
internal sealed class TamagochiWaterEffects
{
    private Node3D? body;
    private MeshInstance3D? ring;
    private CpuParticles3D? drops;

    private static readonly System.Collections.Generic.Stack<CpuParticles3D> spare=new();

    // At the garden's start: the spare splash particles (hidden, not emitting) under holder.
    internal static void Prepare(Node3D holder,int count)
    {
        spare.Clear();
        for (int i=0;i<count;i++) spare.Push(GardenGame.CreateSplashes(holder));
    }

    private static CpuParticles3D Take(Node3D at)
    {
        while (spare.Count>0)
        {
            var drops=spare.Pop();
            if (!GodotObject.IsInstanceValid(drops)) continue;
            drops.GetParent()?.RemoveChild(drops);
            at.AddChild(drops);
            return drops;
        }
        return GardenGame.CreateSplashes(at);
    }

    private bool Attached(Node3D at)=>body==at && GodotObject.IsInstanceValid(ring);

    private void Attach(Node3D at)
    {
        if (Attached(at)) return;
        body=at;
        ring=GardenArt.Shape(at,new TorusMesh { InnerRadius=.14f,OuterRadius=.17f },new(0,.017f,0),Vector3.One,new("92bac2"));
        ring.Hide();
        drops=null;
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
        if (!on && (!Attached(at) || !GodotObject.IsInstanceValid(drops))) return;
        Attach(at);
        if (!GodotObject.IsInstanceValid(drops)) drops=Take(at);
        GardenGame.SetSplashes(drops!,on,at.Position.Y);
    }
}
