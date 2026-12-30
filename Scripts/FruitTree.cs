using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

public partial class FruitTree : Node3D
{
    private Node3D crown = null!;
    private MeshInstance3D trunk = null!;
    private CharacterBody3D fruit = null!;
    public bool IsFeeder { get; init; }
    // A small tree for a small place; its fruit has the usual size.
    internal float Dwarf { get; init; }=1;
    private float Whole=>1/(host ?? this).Dwarf;
    public bool SingleUse { get; init; }
    public bool IsHeartFruit { get; init; }
    // A handful of berries from the meadow: eaten like a fruit, never stored or planted.
    internal BerryKind? Berry { get; init; }
    public string FruitKind { get; init; } = FruitKinds.Garden;
    public string Kind => IsHeartFruit ? FruitKinds.Heart : FruitKind;
    public bool IsSpecial => FruitKinds.IsSpecial(Kind);
    public GardenTreeState? TreeState { get; init; }
    public bool Mature => (host ?? this).TreeState?.GrowthSeconds is not <180;
    private FruitTree? host;
    private readonly List<FruitTree> extras=new();
    private MeshInstance3D fruitSkin=null!;
    private float ripening, ripeAfter=92;
    public const float RipeFallSeconds=600;
    internal bool OnBranch => !dropped;
    internal bool Pushable => HasFruitOnGround && Bites<BiteCount;
    internal void PushAside(Vector3 travel)
    {
        if (!Pushable) return;
        float beforeY=fruit.GlobalPosition.Y;
        var hit=fruit.MoveAndCollide(travel);
        if (hit!=null) fruit.MoveAndCollide(hit.GetRemainder().Slide(hit.GetNormal()));
        GardenContact.SupportItem(fruit,beforeY);
    }
    private float crownShake, ripeningStep;
    public const float ShakeDuration=2.05f;
    public float Sway { get; private set; }
    public IEnumerable<FruitTree> Slots => new[]{this}.Concat(extras);
    private bool Ripe => IsFeeder || (Mature && ripening>=ripeAfter);
    public bool CanShake => !IsFeeder && host==null && crownShake<=0 && Slots.Any(slot=>!slot.dropped && slot.Ripe);
    public bool IsBranchSlot => host!=null;
    private Vector3 branch = new(1.18f,4.02f,1.27f);
    private float elapsed;
    private bool dropped, settled;
    private float fallSpeed;
    private bool held, thrown;
    private Vector3 tossVelocity;
    private int tossBounces;
    public bool HasActiveFruit => Slots.Any(slot=>slot.held || slot.thrown);
    public bool HasFruitOnGround => dropped && settled && !held;
    // Diagnostics: a Tamagochi's paws hold this fruit now (a meal).
    internal bool HeldInPaws=>held;

    public void Hold(Vector3 position)
    {
        held = true;
        fruit.GlobalPosition = position;
    }

    public void Release(Vector3 velocity)
    {
        held = false;
        settled = false;
        thrown = true;
        tossVelocity = velocity; tossBounces=0;
    }
    public void Place(Vector3 position)
    {
        fruit.GlobalPosition=position;
        held=thrown=false;
        dropped=settled=true;
    }
    public bool CanInteract => CanShake || HasFruitOnGround;
    public const int BiteCount=4;
    public int Bites { get; private set; }
    public void TakeBite()
    {
        Bites++;
        fruit.Scale=Vector3.One*Whole*(1-.19f*Bites);
        fruit.Visible=Bites<BiteCount;
    }
    public Vector3 FruitPosition => fruit.GlobalPosition;
    // Half its width as it is now, bitten or whole: the paws lie on its sides.
    private float girth;
    internal float Girth
    {
        get
        {
            if(girth==0)
            {
                foreach(var mesh in fruit.FindChildren("*","MeshInstance3D",true,false))
                    if(mesh is MeshInstance3D{Mesh:not null} part){var t=Transform3D.Identity;for(Node n=part;n!=fruit && n is Node3D at;n=n.GetParent())t=at.Transform*t;var box=t*part.GetAabb();girth=Mathf.Max(girth,Mathf.Min(-box.Position.X,box.End.X));}
                if(girth<=0)girth=.12f;
            }
            return girth*fruit.Scale.X;
        }
    }

    public (float Growth, Vector3? GroundPosition, int Bites) CaptureGrowth() =>
        (dropped && !HasFruitOnGround ? 0 : ripening, HasFruitOnGround ? FruitPosition : null,Bites);

    public void RestoreGrowth(float growth, Vector3? groundPosition,int bites)
    {
        ripening=growth;
        RefreshGrowth();
        if (groundPosition is not Vector3 position) return;
        Place(position);
        while (Bites<bites) TakeBite();
    }

    public override void _Ready()
    {
        if (IsFeeder)
        {
            branch = new(0,.19f,0);
            dropped = settled = true;
        }
        else if (host==null)
        {
            ripening=TreeState?.GrowthSeconds<180 ? 0 : ripeAfter;
            var bark=GardenSurfaceMaterials.Bark;
            trunk=GardenArt.Surface(this,TrunkMesh,new(0,2.8f,0),Vector3.One,bark);
            crown=new Node3D { Position=new(0,3.6f,0) };
            AddChild(crown);
            for (int i=0;i<7;i++)
            {
                float a=i*Mathf.Tau/7+.78f;
                var start=new Vector3(0,.09f+i%2*.28f,0);
                var tip=new Vector3(Mathf.Cos(a)*(i==0?1.72f:2.02f),i==0?.65f:1.15f+i%3*.36f,Mathf.Sin(a)*(i==0?1.82f:2.02f));
                var axis=tip-start;
                var limb=GardenArt.Surface(crown,LimbMesh(i,axis.Length()),(start+tip)*.5f,Vector3.One,bark);
                limb.Quaternion=new Quaternion(Vector3.Up,axis.Normalized());
                // A dense leafy core, and a slightly lifted shell of cut-out leaves that breaks the outline.
                var leafScale=new Vector3(3.40f,2.25f,3.1f);
                GardenArt.Surface(crown,CrownMesh,tip+Vector3.Up*.82f,leafScale,GardenSurfaceMaterials.Crown);
                GardenArt.Surface(crown,CrownMesh,tip+Vector3.Up*.92f,leafScale*new Vector3(1.07f,1,1.07f),GardenSurfaceMaterials.CrownShell);
                if (i==0 || i==2 || i==4)
                {
                    Vector3 socket=tip+new Vector3(0,3.6f-.29f,0);
                    if (i==0) branch=socket;
                    else
                    {
                        var slot=new FruitTree { host=this,FruitKind=Kind,branch=socket,ripeAfter=92+i*9,
                            ripening=TreeState?.GrowthSeconds<180 ? 0 : i==2 ? 57 : 24 };
                        extras.Add(slot);
                        AddChild(slot);
                    }
                    GardenArt.Surface(crown,StemMesh,tip+Vector3.Down*.115f,Vector3.One,bark);
                }
            }
        }
        fruit = new CharacterBody3D { Position = branch, CollisionLayer = 0, CollisionMask = 1 };
        fruit.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius=.18f } });
        AddChild(fruit);
        if(Berry!=null){fruitSkin=BerryBush.Handfull(Berry);fruit.AddChild(fruitSkin);RefreshGrowth();return;}
        fruitSkin=DrawFruit(fruit,Kind);
        GardenArt.Ball(fruit,new(.05f,.15f,0),new(.12f,.035f,.07f),new("51663b"));
        RefreshGrowth();
        if (!IsFeeder && host==null)
        {
            var collider=new StaticBody3D { Position=Vector3.Up*2.65f };
            collider.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(.95f,5.3f,.95f) } });
            AddChild(collider);
            for (int i=0;i<6;i++)
            {
                float angle=i*Mathf.Tau/6;
                var root=GardenArt.Surface(this,RootMesh,new(Mathf.Cos(angle)*.6f,.09f,Mathf.Sin(angle)*.6f),
                    new(1.35f,.20f,.24f),GardenSurfaceMaterials.Bark);
                root.Rotation=new(0,-angle,0);
            }
            if (Dwarf!=1) Scale=Vector3.One*Dwarf;
            if (TreeState!=null)
            {
                Scale=Vector3.One*Mathf.Lerp(.20f,1,Mathf.Clamp(TreeState.GrowthSeconds/180,0,1));
                if (TreeState.Fruits!=null)
                    foreach (var (slot,state) in Slots.Zip(TreeState.Fruits))
                        slot.RestoreGrowth(state.Growth,state.X is float x && state.Y is float y && state.Z is float z ?
                            new Vector3(x,y,z) : null,state.Bites);
            }
        }
    }

    // Tree meshes are the same for every tree, so they are built once and shared.
    private static Mesh? trunkMesh, crownMesh, stemMesh, rootMesh;
    private static readonly Dictionary<int,Mesh> limbMeshes=new();
    private static Mesh TrunkMesh => trunkMesh ??= new CylinderMesh { TopRadius=.28f,BottomRadius=.68f,Height=5.6f,RadialSegments=12 };
    private static Mesh CrownMesh => crownMesh ??= new SphereMesh { RadialSegments=20,Rings=10 };
    private static Mesh StemMesh => stemMesh ??= new CylinderMesh { TopRadius=.029f,BottomRadius=.029f,Height=.23f,RadialSegments=6 };
    private static Mesh RootMesh => rootMesh ??= new SphereMesh { RadialSegments=12,Rings=6 };
    private static Mesh LimbMesh(int index,float length)
    {
        if (!limbMeshes.TryGetValue(index,out var mesh))
            limbMeshes[index]=mesh=new CylinderMesh { TopRadius=.08f,BottomRadius=.23f,Height=length,RadialSegments=8 };
        return mesh;
    }

    internal static Color FruitColor(string kind) => new(kind switch
    {
        FruitKinds.Blue=>"4e8bdf",FruitKinds.Yellow=>"e8cb50",FruitKinds.Red=>"de5a55",
        FruitKinds.Green=>"65b46a",FruitKinds.Heart=>"df486f",FruitKinds.Moonblossom=>"c1b1dd",_=>"ad7540"
    });

    private static MeshInstance3D DrawFruit(Node3D parent,string kind)
    {
        var color=FruitColor(kind);
        return kind switch
        {
            FruitKinds.Blue=>GardenArt.Shape(parent,new BoxMesh { Size=new(.29f,.28f,.29f) },
                Vector3.Zero,Vector3.One,color),
            FruitKinds.Yellow=>GardenArt.Shape(parent,new PrismMesh { Size=new(.30f,.28f,.29f),LeftToRight=.5f },
                Vector3.Zero,Vector3.One,color),
            FruitKinds.Green=>GardenArt.Shape(parent,DiamondMesh(),Vector3.Zero,Vector3.One,color),
            FruitKinds.Heart=>GardenArt.Shape(parent,HeartMesh(),Vector3.Zero,Vector3.One,color),
            _=>GardenArt.Ball(parent,Vector3.Zero,new(.30f,.28f,.29f),color)
        };
    }

    private static Mesh DiamondMesh()
    {
        var mesh=new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        for (int i=0;i<4;i++)
        {
            var a=Vector3.Back.Rotated(Vector3.Up,i*Mathf.Pi/2)*.145f;
            var b=Vector3.Back.Rotated(Vector3.Up,(i+1)*Mathf.Pi/2)*.145f;
            mesh.AddVertex(Vector3.Up*.14f); mesh.AddVertex(a); mesh.AddVertex(b);
            mesh.AddVertex(Vector3.Down*.14f); mesh.AddVertex(b); mesh.AddVertex(a);
        }
        mesh.GenerateNormals();
        return mesh.Commit();
    }

    public void CaptureState()
    {
        if (TreeState==null) return;
        TreeState.Fruits=Slots.Select(slot=>
        {
            var state=slot.CaptureGrowth();
            return new GardenFruitSlotSave(state.Growth,state.Bites,state.GroundPosition?.X,
                state.GroundPosition?.Y,state.GroundPosition?.Z);
        }).ToArray();
    }

    private static Mesh HeartMesh()
    {
        var mesh=new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 Point(int i)
        {
            float a=i*Mathf.Tau/32;
            float x=Mathf.Sin(a);
            float y=13*Mathf.Cos(a)-5*Mathf.Cos(2*a)-2*Mathf.Cos(3*a)-Mathf.Cos(4*a);
            return new Vector3(16*x*x*x,y+2,0)*.0085f;
        }
        for (int i=0;i<32;i++)
        {
            var a=Point(i); var b=Point(i+1);
            mesh.AddVertex(Vector3.Back*.098f); mesh.AddVertex(a); mesh.AddVertex(b);
            mesh.AddVertex(Vector3.Forward*.098f); mesh.AddVertex(b); mesh.AddVertex(a);
        }
        mesh.GenerateNormals();
        return mesh.Commit();
    }

    public void Shake()
    {
        if (!CanShake) return;
        crownShake=ShakeDuration;
    }

    private void DropRipeFruit()
    {
        foreach(var slot in Slots)
        {
            if (slot.dropped || !slot.Ripe) continue;
            slot.dropped=true;
            slot.elapsed=0;
        }
    }

    private void RefreshGrowth()
    {
        if (IsFeeder || dropped) return;
        float size=Mathf.Clamp(ripening/ripeAfter,0,1);
        fruit.Visible=Mature && size>.08f;
        fruit.Scale=Vector3.One*Whole*Mathf.Lerp(.35f,1,size);
        if (fruitSkin.MaterialOverride is StandardMaterial3D paint)
            paint.AlbedoColor=new Color("6c864c").Lerp(FruitColor(Kind),Mathf.SmoothStep(.5f,1,size));
    }

    public void UpdateFruit(float delta)
    {
        if (!IsFeeder && host==null)
        {
            ripeningStep=delta;
            if (TreeState!=null && !Mature)
            {
                ripeningStep=Mathf.Max(0,delta-(180-TreeState.GrowthSeconds));
                TreeState.GrowthSeconds=Mathf.Min(180,TreeState.GrowthSeconds+delta);
                Scale=Vector3.One*Mathf.Lerp(.20f,1,TreeState.GrowthSeconds/180);
            }
            bool shaking=crownShake>0;
            crownShake=Mathf.Max(0,crownShake-delta);
            float progress=1-crownShake/ShakeDuration;
            Sway=shaking ? Mathf.Sin(progress*Mathf.Tau*4)*Mathf.Sin(progress*Mathf.Pi) : 0;
            var rotation=new Vector3(0,0,Sway*.045f);
            var bend=Basis.FromEuler(rotation);
            trunk.Rotation=crown.Rotation=rotation;
            trunk.Position=bend*(Vector3.Up*2.8f);
            crown.Position=bend*(Vector3.Up*3.6f);
            if (shaking && crownShake==0) DropRipeFruit();
        }
        if (held) return;
        if (thrown)
        {
            settled=ThrowMotion.StepItem(fruit,ref tossVelocity,delta,ref tossBounces);
            thrown=!settled;
            return;
        }
        if (!dropped)
        {
            if (Mature) ripening=Mathf.Min(ripeAfter+RipeFallSeconds,ripening+(host ?? this).ripeningStep);
            var tree=host ?? this;
            fruit.Position=tree.crown.Transform*(branch-new Vector3(0,3.6f,0));
            RefreshGrowth();
            if (ripening>=ripeAfter+RipeFallSeconds && Mature) { dropped=true; elapsed=fallSpeed=0; }
            return;
        }
        if (settled) return;
        elapsed+=delta;
        if (elapsed<.17f)
        {
            var tree=host ?? this;
            fruit.Position=tree.crown.Transform*(branch-new Vector3(0,3.6f,0));
            return;
        }
        fallSpeed+=19*delta;
        if (fruit.MoveAndCollide(Vector3.Down*fallSpeed*delta)==null) return;
        if (fallSpeed>2) fallSpeed*=-.23f;
        else settled=true;
    }

    public void Regrow()
    {
        if (SingleUse) { QueueFree(); return; }
        dropped = IsFeeder;
        held = false;
        thrown = false;
        settled = IsFeeder;
        fallSpeed = 0;
        ripening=0;
        Bites=0;
        fruit.Visible=true;
        if (!IsFeeder && host==null) crown.Rotation = Vector3.Zero;
        fruit.Scale = Vector3.One;
        fruit.Position = branch;
        RefreshGrowth();
    }
}
