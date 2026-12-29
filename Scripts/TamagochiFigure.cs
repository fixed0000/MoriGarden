using Godot;

namespace Mori;

// The figure of each stage: the size of the whole Pet, the stretch of its body and the size of its head against that
// body. It changes only when a cocoon opens and is the same all the time between two cocoons. A child is small with a
// large head; an adult is larger and longer in body and limbs; the Chaos form is the tallest. The build of the body
// follows the specialization (a Power Pet is broad, a Fly Pet slender).
internal readonly record struct TamagochiFigure(float Size,Vector3 Body,Vector3 Head)
{
    internal static readonly TamagochiFigure Child=new(.91f,Vector3.One,Vector3.One);
    internal static readonly TamagochiFigure Adult=Grown(1.06f,Vector3.One,.95f,1.08f);
    internal static readonly TamagochiFigure Chaos=Grown(1.12f,new(.97f,1,.97f),.96f,1.17f);

    // The head takes the stretch of the body back, so it keeps the round shape of the child's head.
    private static TamagochiFigure Grown(float size,Vector3 build,float head,float tall)
    {
        var body=build*new Vector3(1,tall,1);return new(size,body,new(head/body.X,head/body.Y,head/body.Z));
    }
    private static Vector3 Build(string type)=>type switch
    {
        "Swim"=>new(1.03f,1,1.04f),"Fly"=>new(.95f,1.02f,.95f),"Run"=>new(.96f,1.01f,.97f),"Power"=>new(1.12f,.99f,1.06f),_=>Vector3.One
    };

    // Height of a name sign over the feet: clear of the light above the head at every stage.
    private float SignHeight=>.63f+Size*(.235f*Body.Y+.262f)-.91f*.497f;
    internal static float SignOver(PetState state)=>state.InCocoon ? .92f : Of(state).SignHeight+(state.InChaosForm ? .18f : state.Grown ? .06f : 0); // over the crest and the light
    // A portrait camera set up for a child, moved back and up until a grown Pet fits in with its crest and its light.
    internal static void Portrait(Camera3D camera,Vector3 eye,Vector3 at,PetState state)
    {
        float back=state.InChaosForm ? 1.56f : !state.Grown ? 1 : state.Specialization=="Fly" ? 1.64f : 1.18f;
        var centre=at+Vector3.Up*(state.InChaosForm ? .12f : state.Grown ? .045f : 0);camera.LookAtFromPosition(centre+(eye-at)*back,centre);
    }
    internal static TamagochiFigure Of(PetState state)=>state.InChaosForm ? Chaos : state.Grown ? Grown(Adult.Size,Build(state.Specialization),.95f,1.08f) : Child;
    // Without the build of the specialization.
    internal static TamagochiFigure Common(PetState state)=>state.InChaosForm ? Chaos : state.Grown ? Adult : Child;
    internal static TamagochiFigure OfForm(string form)=>form=="seed" ? Child : Adult;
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
