using Godot;

namespace Mori;

// G.9A: the figure of each stage, on MoriGarden's own model: the size of the whole Pet, the stretch of its body and the
// size of its head against that body. A child is small with a large head; a grown Pet is taller, longer in body and
// limbs with a smaller head (which takes back the stretch of the body, so it stays round); the Chaos form is the tallest and slimmest. How each specialization and Alignment looks is
// the work of G.9B: the one place to extend is For().
internal readonly record struct TamagochiFigure(float Size,Vector3 Body,Vector3 Head)
{
    internal static readonly TamagochiFigure Child=new(.91f,Vector3.One,Vector3.One);
    internal static readonly TamagochiFigure Adult=new(1.06f,new(1,1.08f,1),new(.94f,.89f,.94f));
    internal static readonly TamagochiFigure Chaos=new(1.12f,new(.96f,1.17f,.96f),new(.98f,.83f,.98f));

    // Height of a name sign over the feet: clear of the drop above the head at every stage.
    private float SignHeight=>.63f+Size*(.235f*Body.Y+.262f)-.91f*.497f;
    internal static float SignOver(PetState state)=>state.InCocoon ? .92f : Of(state).SignHeight;
    internal static TamagochiFigure Of(PetState state)=>state.InChaosForm ? Chaos : state.Grown ? Adult : Child;
    internal static TamagochiFigure OfForm(string form)=>form=="seed" ? Child : Adult;

    // The stretch of the body right now: the figure of the stage and the slow adult development on top of it (a Power
    // Pet grows broader, a Fly Pet taller).
    internal static Vector3 Development(PetState state)
    {
        var body=Of(state).Body;float progress=state.SecondEvolutionProgress;
        return body*new Vector3(1+progress*(state.Specialization=="Power" ? .12f : .025f),1+progress*(state.Specialization=="Fly" ? .10f : .035f),1+progress*.025f);
    }
}

public partial class ImportedTamagochi
{
    private float figureSize=1;
    private Vector3 figureHead=Vector3.One;
    private Vector3 authoredEyeLocal;
    // Size, head and the eyes used for sight, together. The live scale is multiplied: a pose may be squeezing the model.
    private void TakeFigure(TamagochiFigure figure)
    {
        if(!Mathf.IsEqualApprox(figureSize,figure.Size)){Scale*=figure.Size/figureSize;figureSize=figure.Size;}
        if(!figureHead.IsEqualApprox(figure.Head) && FindChild("HeadPivot",true,false) is Node3D head)
        {
            head.Scale=figure.Head;figureHead=figure.Head;
            if(sportJoints.TryGetValue("HeadPivot",out var home))sportJoints["HeadPivot"]=(home.Node,new(home.Home.Basis.Orthonormalized().ScaledLocal(figure.Head),home.Home.Origin));
        }
        restEyeLocal=restHeadLocal+(authoredEyeLocal-restHeadLocal)*figureHead;restEyeHeight=restEyeLocal.Y;
    }
}
