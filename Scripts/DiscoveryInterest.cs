using Godot;

namespace Mori;

// A common component for every category. Scenery and availability can change independently of the AI.
internal partial class DiscoveryInterest : Node3D
{
    internal DiscoveryDefinition Definition { get; set; }=null!;
    internal IDiscoveryInteraction? Interaction { get; init; }
    internal Node3D? VisibilityRoot { get; init; }
    internal bool Available { get; set; }=true;
    internal bool HasImplementedInteraction=>Interaction!=null || Definition.Reactions!=0;
    internal Vector3 LookPoint=>GlobalPosition+Vector3.Up*Definition.LookHeight;
    // How far from the middle a Pet stands to reach it: close enough for a nose or a paw.
    internal float? Near { get; init; }
    internal Color? Spark { get; init; }
    internal float? LabelHeight { get; init; }
    internal bool Shines { get; init; } // by itself, after sunset
    internal float Reach=>Near ?? (Interaction!=null ? .62f : Definition.Kind switch
        {DiscoveryKind.Plant=>.48f,DiscoveryKind.Hidden=>.58f,DiscoveryKind.Sound=>.62f,DiscoveryKind.Stone=>.70f,DiscoveryKind.Shelter=>.74f,_=>.85f});
    internal bool Usable(PetState owner)=>GodotObject.IsInstanceValid(this) && IsInsideTree() && Available &&
        (Definition.RequiredFlag==null || owner.Expedition.AreaFlags.TryGetValue(Definition.AreaId,out var flags) && flags.Contains(Definition.RequiredFlag));

    // The object answers: it bends under a paw or a nose and swings back, and gives off a few petals, drops or crumbs.
    private Vector2 lean,leanSpeed;
    private readonly System.Collections.Generic.Dictionary<Node3D,Quaternion> upright=new();
    internal void Answer(TamagochiFindGesture gesture,float time,float dt)
    {
        bool Passed(params float[] moments){foreach(float m in moments)if(time-dt<m && time>=m)return true;return false;}
        float push=gesture switch
        {
            TamagochiFindGesture.Sniff when Passed(.45f,1.75f)=>.5f,TamagochiFindGesture.Poke when Passed(.60f,1.52f)=>1,TamagochiFindGesture.Knock when Passed(.40f,.72f,1.04f)=>.25f,
            TamagochiFindGesture.Pat when Passed(.40f,1.24f,2.08f)=>.6f,TamagochiFindGesture.Nuzzle when Passed(.40f,1.03f,1.66f)=>.7f,TamagochiFindGesture.Sneeze when Passed(.80f)=>1.6f,
            TamagochiFindGesture.DipPaw when Passed(.70f,1.75f)=>.6f,TamagochiFindGesture.Pick when Passed(.50f)=>.7f,TamagochiFindGesture.Splash when Passed(.15f,.72f,1.29f,1.86f)=>1,TamagochiFindGesture.Hug when Passed(.55f)=>.3f,_=>0
        };
        if(push<=0)return;
        Nudge(push);
        FindSparks.Burst(this,Definition.Kind,push);
    }
    // A tall flower is drawn down to the nose that smells it, and let go again.
    private Vector2 drawn;private float drawnFor;
    internal void DrawTo(Vector3 nose,float dt)
    {
        if(Definition.Kind!=DiscoveryKind.Plant)return;
        var way=nose-GlobalPosition;way.Y=0;float far=way.Length();float bend=Mathf.Clamp(Mathf.Atan2(far-.26f,Mathf.Max(.3f,Definition.LookHeight)),0,.60f);
        if(bend<.03f || far<.05f)return;
        if(upright.Count==0)foreach(var child in GetChildren())if(child is MeshInstance3D mesh)upright[mesh]=mesh.Quaternion;
        way=GlobalBasis.Inverse()*(way/far);drawn=new Vector2(way.Z,-way.X)*bend;drawnFor=.15f;SetProcess(true);
    }
    private void Nudge(float push)
    {
        if(Definition.Kind is not (DiscoveryKind.Plant or DiscoveryKind.Sound or DiscoveryKind.Hidden))return;
        if(upright.Count==0)foreach(var child in GetChildren())if(child is MeshInstance3D mesh)upright[mesh]=mesh.Quaternion;
        float angle=GD.Randf()*Mathf.Tau;leanSpeed+=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*push*2.2f;SetProcess(true);
    }
    public override void _Ready()=>SetProcess(false);
    public override void _Process(double delta)
    {
        float dt=Mathf.Min((float)delta,.05f);
        if((drawnFor-=dt)<=0)drawn=Vector2.Zero;
        leanSpeed+=(-90*(lean-drawn)-(drawnFor>0 ? 13 : 5)*leanSpeed)*dt;lean+=leanSpeed*dt;
        bool still=drawnFor<=0 && lean.LengthSquared()<.00002f && leanSpeed.LengthSquared()<.0004f;if(still)lean=leanSpeed=Vector2.Zero;
        var tilt=Quaternion.FromEuler(new(lean.X,0,lean.Y));
        foreach(var (mesh,rest) in upright)if(IsInstanceValid(mesh))
        {
            // Everything bends about the root of the plant.
            mesh.Quaternion=tilt*rest;
            if(!mesh.HasMeta("rest_at"))mesh.SetMeta("rest_at",mesh.Position);
            mesh.Position=tilt*mesh.GetMeta("rest_at").AsVector3();
        }
        foreach(var part in Along)if(IsInstanceValid(part))part.Quaternion=tilt;
        if(still)SetProcess(false);
    }
    // Whatever else hangs on the plant (berries drawn on their own) and stands on the same root bends with it.
    internal readonly System.Collections.Generic.List<Node3D> Along=new();
}
