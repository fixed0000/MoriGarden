using Godot;

namespace Mori;

// Камера вращается вокруг героя. Её направление также определяет направление WASD.
public partial class ThirdPersonCamera : Node3D
{
    public float Yaw { get; set; }
    public float Pitch { get; set; } = .22f;
    internal float MinimumPitch=>WaterArt.HasWaterColumn(waterZone,focus) || WaterArt.HasWaterColumn(waterZone,View.GlobalPosition) ? -.39f : -.08f;
    public float Distance { get; set; } = 6.5f;
    internal const float Farthest=9, Closest=.98f, PortraitStart=3;
    // Closer than PortraitStart the camera rises to the hero's face and its lens gets longer, until only the face and
    // the shoulders are in the picture. Everything else it follows (a race) keeps the usual nearest distance.
    internal Node3D? PortraitOf { get; set; }
    internal float PortraitHeight { get; set; } = 1.22f;
    internal float Portrait { get; private set; }
    private const float WideLens=65, LongLens=42;
    internal void Zoom(int steps) => Distance=Mathf.Clamp(Distance+steps*(Distance+steps*.01f>PortraitStart ? .5f : .3f),Closest,Farthest);
    public Camera3D View { get; private set; } = null!;
    private readonly SphereShape3D immersedClearance=new() { Radius=.105f };
    private readonly SphereShape3D clearance = new() { Radius = .34f };
    private Vector3 focus;
    private float cameraDistance;
    private bool tracking;
    private GardenZone waterZone;
    private UnderwaterView underwater=null!;
    internal void SetWaterPresentation(GardenZone zone)
    {
        if(waterZone==zone)return;
        waterZone=zone;
        underwater.Update(zone,View.GlobalPosition,0,snap:true);
    }
    internal float UnderwaterAmount=>underwater.Immersion;
    internal void UpdateWaterPresentation(float dt,bool snap=false)=>underwater.Update(waterZone,View.GlobalPosition,dt,snap);
    public override void _Ready()
    {
        View = new Camera3D { Current = true, Fov = 65, Near = .15f, Far = 200 };
        AddChild(View);
        underwater=new(View);
    }
    public Vector3 RelativeDirection(Vector2 input) =>
        new Vector3(input.X, 0, input.Y).Rotated(Vector3.Up, Yaw).Normalized();

    public void Follow(Vector3 target, float dt, bool snap = false)
    {
        bool hero=PortraitOf is {} person && person.GlobalPosition.DistanceTo(target)<1;
        float wanted=hero ? Distance : Mathf.Max(PortraitStart,Distance);
        float portrait=1-Mathf.SmoothStep(Closest,PortraitStart,wanted);
        Portrait=snap || !tracking ? portrait : Mathf.Lerp(Portrait,portrait,1-Mathf.Exp(-9*dt));
        View.Fov=Mathf.Lerp(WideLens,LongLens,Portrait);
        Vector3 desired = target + Vector3.Up * Mathf.Lerp(1.16f,PortraitHeight,Portrait);
        bool cut=snap || !tracking || focus.DistanceTo(desired)>5;
        focus=cut ? desired : focus.Lerp(desired,1-Mathf.Exp(-17*dt));
        tracking=true;
        Pitch=Mathf.Clamp(Pitch,MinimumPitch,.7f);
        Vector3 offset = new Vector3(0, Mathf.Sin(Pitch), Mathf.Cos(Pitch)).Rotated(Vector3.Up, Yaw) * wanted;
        var desiredEye=focus+offset;
        bool submerged=WaterArt.HasWaterColumn(waterZone,desiredEye) &&
            desiredEye.Y<WaterArt.Level(waterZone,desiredEye)-.02f;
        using var sweep = new PhysicsShapeQueryParameters3D
        {
            Shape = submerged ? immersedClearance : clearance, CollisionMask = 1,
            Transform = new Transform3D(Basis.Identity, focus), Motion = offset
        };
        var safe = GetWorld3D().DirectSpaceState.CastMotion(sweep);
        float free=safe[0];
        // Not through a gate either: behind it there is only the back of its picture. In the gate itself this does not count.
        sweep.CollisionMask=PortalArt.CameraLayer;float gate=GetWorld3D().DirectSpaceState.CastMotion(sweep)[0];if(gate>.02f)free=Mathf.Min(free,gate);
        float distance = Mathf.Max(.06f, wanted * free - .04f);
        cameraDistance=cut || distance<cameraDistance ? distance :
            Mathf.Lerp(cameraDistance,distance,1-Mathf.Exp(-13*dt));
        View.GlobalPosition = focus + offset.Normalized()*cameraDistance;
        View.LookAt(focus);
        UpdateWaterPresentation(dt,cut);
        View.Near=Mathf.Lerp(.15f,.075f,UnderwaterAmount);
    }
    public void Orbit(Vector2 motion)
    {
        Yaw -= motion.X * .004f;
        Pitch = Mathf.Clamp(Pitch + motion.Y * .003f, MinimumPitch, .7f);
    }
}
