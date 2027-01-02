using Godot;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// Вся графика прототипа строится из простых фигур — без платных моделей.
public static class GardenArt
{
    public static readonly Color Mint = new("8edac2");
    public static readonly Color Cream = new("fff2cc");
    public static readonly Color Ink = new("253e43");
    public static readonly Vector3 Pond = new(-10,0,-10);
    public const float GardenHalfWidth = 74;
    public const float GardenMinX=-52;
    public const float GardenHalfDepth = 44;
    public const float RearBoundary=-26.5f;
    // Legacy save positions only: never use this rescue during movement.
    public static Vector3 RelocateFromRear(Vector3 at)
    {
        at=MountainInterior.RestorePosition(at);
        if (at.Z<RearBoundary+.5f) at=new(at.X,0,19);
        if (at.X<GardenMinX+2 || at.X>GardenHalfWidth-2 || at.Z>GardenHalfDepth-2)
            at=new(Mathf.Clamp(at.X,GardenMinX+2,GardenHalfWidth-2),0,Mathf.Min(at.Z,GardenHalfDepth-2));
        return at;
    }
    public const float PondRadius = 11.4f;
    // Tips of the tall shore reeds, recorded while the garden is built (dragonfly perches).
    private static readonly List<Vector3> reedTips=new();
    internal static IReadOnlyList<Vector3> ReedTips=>reedTips;
    public const float PondDepth = .30f;
    internal static bool PondEnabled { get; set; }=true;
    public static bool IsPondWater(Vector3 at) =>
        PondEnabled && !MarbleIsle.Here && !MountainInterior.Contains(at) && at.Y<.11f && new Vector2(at.X-Pond.X,at.Z-Pond.Z).LengthSquared()<PondRadius*PondRadius;
    public static readonly Vector3 SwimExit = Pond + new Vector3(9.25f,0,9.2f);
    public static readonly Vector3[] TreePositions = { new(-7,0,3), new(8,0,7), new(19,0,-7), new(-23,0,-4), new(7,0,-14), new(-17,0,7), new(17,0,2) };
    public static readonly (Vector3 Center, Vector3 Size)[] Ledges = {
        (new(-2,.4f,-10),new(2.8f,.8f,3.4f)),
        (new(-2,.8f,-12.7f),new(3.0f,1.6f,3.4f)),
        (new(-2.5f,1.2f,-15.3f),new(3.7f,2.4f,3.2f)),
        (new(-4.5f,1.6f,-17.2f),new(4.3f,3.2f,3.2f)),
        (new(-7,2,-18.3f),new(3.6f,4f,3.4f)),
        // The former 1.46 m step to the upper terrace is split by a broad middle shelf, so no rise on
        // the route is taller than the lower terraces' 0.8 m and each one has room to land and turn.
        (new(-6.95f,2.365f,-20.375f),new(2.1f,4.73f,2.55f)),
        (new(-9.05f,2.73f,-20.0f),new(2.1f,5.46f,3.3f)),
    };
    // A flat stone in the water between the shore and the first rock: one short hop to it, one to the rock.
    public static readonly Vector3 SteppingStone=new(.40f,.28f,-9.55f);
    internal static readonly Vector3 FirstRockStep=new(-1.05f,.8f,-9.75f);
    // The incline keeps its endpoints; its tread is widened toward the mountain (away from the
    // balcony slab and the waterfall shelf above its north edge).
    public const float BalconyRampWidth=2.53f, BalconyRampSouthShift=.30f;
    public static readonly Vector3 Balcony = new(-11.72f,7.49f,-17.74f);
    public static readonly Vector3 BalconyRampStart=new(-8.90f,5.46f,-19.67f);
    public static readonly Vector3 BalconyRampEnd=new(-11.70f,7.49f,-19.67f);
    // Broad, level return at the head of the unchanged 1.93 m inclined stair flight.
    public static readonly Vector3 BalconyLanding=new(-12.83f,7.49f,-19.29f);
    public static readonly Vector3 BalconyLandingSize=new(2.28f,.36f,3.88f);
    public static readonly Vector3 BalconyLandingTurn=BalconyRampEnd+Vector3.Left*.78f;
    public static readonly Vector3 BalconyEntry=new(-12.48f,7.49f,-18.45f);
    public static readonly Vector3 BalconyRampExit=BalconyRampStart+Vector3.Right*.35f;
    public static readonly Vector3 WaterfallExit=new(-9.15f,5.46f,-18.64f);
    public static Vector3 BalconyRail => Balcony+new Vector3(0,.55f,1.10f);
    public static StandardMaterial3D Material(Color color, bool glow = false) => new()
    {
        AlbedoColor = color, Roughness = .85f, MetallicSpecular = .15f,
        EmissionEnabled = glow, Emission = color, EmissionEnergyMultiplier = glow ? .45f : 0
    };

    public static MeshInstance3D Shape(Node3D parent, Mesh mesh, Vector3 position, Vector3 scale, Color color)
    {
        var node = new MeshInstance3D { Mesh = mesh, Position = position, Scale = scale, MaterialOverride = Material(color) };
        parent.AddChild(node);
        return node;
    }

    public static MeshInstance3D Surface(Node3D parent, Mesh mesh, Vector3 position, Vector3 scale, Material material)
    {
        var node = new MeshInstance3D { Mesh = mesh, Position = position, Scale = scale, MaterialOverride = material };
        parent.AddChild(node);
        return node;
    }

    // A rock mass whose collider keeps its original simple shape (an invisible copy that the mountain carving
    // also uses), while a chiselled boulder that never reaches past that shape is drawn in its place.
    internal static MeshInstance3D RockMass(Node3D parent, Mesh colliderShape, Vector3 position, Vector3 scale,
        Vector3 rotationDegrees, Material material, int variant, bool climbable=false, bool noStep=false)
    {
        var collider=Surface(parent,colliderShape,position,scale,material);
        collider.Name="RockCollider"; collider.RotationDegrees=rotationDegrees; collider.Visible=false;
        StoneCollision(collider,climbable);
        if (noStep) foreach (var body in collider.GetChildren().OfType<StaticBody3D>()) body.SetMeta("no_step",true);
        var rock=Surface(parent,GardenRockMesh.Boulder(variant),position,scale,material);
        rock.RotationDegrees=rotationDegrees;
        return rock;
    }

    public static void StoneCollision(MeshInstance3D mesh,bool climbable=false)
    {
        mesh.CreateConvexCollision();
        foreach (var node in mesh.GetChildren())
            if (node is StaticBody3D body)
            {
                body.SetMeta("stone",true);
                if (!climbable) body.SetMeta("unclimbable",true);
            }
    }

    public static MeshInstance3D Ball(Node3D parent, Vector3 pos, Vector3 scale, Color color) =>
        Shape(parent, new SphereMesh { Radius = .5f, Height = 1, RadialSegments = 24, Rings = 12 }, pos, scale, color);

    public static MeshInstance3D Cylinder(Node3D parent, Vector3 pos, float radius, float height, Color color) =>
        Shape(parent, new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = height, RadialSegments = 48 }, pos, Vector3.One, color);

    public static Label3D Sign(Node3D parent, string text, Vector3 pos, Color color)
    {
        var sign=new ProximitySign { Position=pos,Visible=false };
        parent.AddChild(sign);
        const int size=52;
        const float pixels=.0045f;
        float width=Words.Strong.GetStringSize(Words.In(text),fontSize:size).X*pixels+.095f;
        var plate = Shape(sign,new QuadMesh { Size=new(width,.26f) },Vector3.Zero,Vector3.One,Colors.White);
        plate.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
        var background=new ShaderMaterial { RenderPriority=-1, Shader=new Shader { Code="""
            shader_type spatial;
            render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;
            uniform vec2 card_size;
            void vertex() {
                MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1],
                    INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
            }
            void fragment() {
                vec2 p=abs((UV-.5)*card_size)-(card_size*.5-vec2(.037));
                float d=length(max(p,vec2(0)))+min(max(p.x,p.y),0.0)-.037;
                ALBEDO=vec3(.035,.055,.064);
                ALPHA=.52*(1.0-smoothstep(-.009,.002,d));
            }
            """ } };
        background.SetShaderParameter("card_size",new Vector2(width,.26f));
        plate.MaterialOverride=background;
        var label=new Label3D { Text=text,FontSize=size,PixelSize=pixels,Modulate=new("fbf4df"),
            OutlineSize=0,Billboard=BaseMaterial3D.BillboardModeEnum.Enabled,RenderPriority=1 };
        sign.AddChild(label);
        return label;
    }

    public static Node3D Creature(Node3D parent, bool player, string form = "seed")
    {
        if (!player) return ImportedTamagochi.Build(parent,form);
        var root = new Node3D();
        parent.AddChild(root);
        AvatarArt.Build(root);
        return root;
    }

    public static Node3D LifeShell(Node3D parent, bool egg, TamagochiGenome? genome=null)
    {
        var root = new Node3D();
        parent.AddChild(root);
        if (egg) GardenEgg.DrawShell(root,GardenEgg.Pigment(genome?.Colour.Shown is {} shown and not TamagochiGenome.Normal ? shown : "White"),new(.42f,.55f,.42f),.275f,genome?.Shiny.Shown==true);
        else
        {
            // The cocoon: a little larger than the Pet inside, wound round with soft threads.
            var size=new Vector3(.60f,.80f,.57f);const float middle=.39f;
            Shape(root,new SphereMesh{Radius=.5f,Height=1,RadialSegments=40,Rings=24},new(0,middle,0),size,new("b8d7c9"));
            var thread=new TorusMesh{InnerRadius=.482f,OuterRadius=.518f,Rings=40,RingSegments=10};
            foreach(var (height,tilt,turn) in new[]{(-.24f,.10f,.4f),(-.08f,-.13f,1.7f),(.09f,.12f,2.9f),(.25f,-.09f,4.3f)})
            {
                float round=Mathf.Sqrt(1-4*height*height);var band=Shape(root,thread,new(0,middle+height*size.Y,0),Vector3.One,new("dcebd2"));
                band.Basis=Basis.FromEuler(new(tilt,turn,0))*Basis.FromScale(new(size.X*round,.9f,size.X*round));
            }
        }
        return root;
    }

    public static void BuildGarden(Node3D root,IReadOnlyList<GardenTreeState>? trees=null)
    {
        BuildPondTerrain(root);
        var waterReach=PondRadius+.5f;
        var water = Surface(root,new PlaneMesh { Size = new(waterReach*2,waterReach*2) },
            Pond+Vector3.Up*.004f,Vector3.One,WaterArt.PondMaterial(new(Pond.X,Pond.Z),PondRadius,new(-11,-15.95f)));
        water.Name="PondWater";
        water.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
        var stone=GardenSurfaceMaterials.Stone;
        // A light scatter of pebbles on the pond floor (one draw for all of them).
        var gravel = new RandomNumberGenerator { Seed=802 };
        var pebbles=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseColors=true,
            Mesh=GardenRockMesh.Boulder(5),InstanceCount=26 };
        for (int i=0;i<pebbles.InstanceCount;i++)
        {
            float angle=gravel.Randf()*Mathf.Tau;
            float radius=Mathf.Sqrt(gravel.Randf())*(PondRadius-1.4f);
            var spot=Pond+new Vector3(Mathf.Cos(angle)*radius,-PondDepth+.02f,Mathf.Sin(angle)*radius);
            var size=new Vector3(gravel.RandfRange(.16f,.40f),.11f,gravel.RandfRange(.13f,.34f));
            pebbles.SetInstanceTransform(i,new Transform3D(Basis.FromEuler(new(0,gravel.Randf()*Mathf.Tau,0)).Scaled(size),spot));
            pebbles.SetInstanceColor(i,i%2==0 ? new Color(.80f,.79f,.74f) : Colors.White);
        }
        root.AddChild(new MultiMeshInstance3D { Name="PondPebbles",Multimesh=pebbles,MaterialOverride=stone,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off });
        // Bank stones: the same colliders as before, drawn as rounded field stones.
        var bank=new List<(Transform3D,Color)>();
        for (int i=0;i<24;i++)
        {
            float angle = i*Mathf.Tau/24;
            if (angle is >.46f and <1.12f or >2.92f and <3.35f) continue;
            var at=Pond+new Vector3(Mathf.Cos(angle)*(PondRadius+.15f),.035f,Mathf.Sin(angle)*(PondRadius+.15f));
            var scale=new Vector3(1+(i%3)*.17f,1,.81f);
            var collider=Surface(root,new CylinderMesh { RadialSegments=9,TopRadius=.13f,BottomRadius=.53f,
                Height=.27f+(i%3)*.022f },at,scale,stone);
            collider.Name="BankStoneCollider"; collider.RotationDegrees=new(0,i*19,0); collider.Visible=false;
            StoneCollision(collider);
            var look=new Vector3(scale.X*.98f,.40f+(i%3)*.04f,scale.Z*1.05f);
            bank.Add((new Transform3D(Basis.FromEuler(new(0,Mathf.DegToRad(i*19+7),0)).Scaled(look),at+Vector3.Up*.02f),
                i%3==0 ? new Color(.86f,.85f,.80f) : i%3==1 ? Colors.White : new Color(.93f,.90f,.84f)));
        }
        var bankStones=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseColors=true,
            Mesh=GardenRockMesh.Boulder(2),InstanceCount=bank.Count };
        for (int i=0;i<bank.Count;i++) { bankStones.SetInstanceTransform(i,bank[i].Item1); bankStones.SetInstanceColor(i,bank[i].Item2); }
        root.AddChild(new MultiMeshInstance3D { Name="PondBankStones",Multimesh=bankStones,MaterialOverride=stone });
        var strata = GardenSurfaceMaterials.Mountain;
        for (int i=0;i<8;i++)
            RockMass(root,new SphereMesh { RadialSegments=7,Rings=4 },
                new(-17+i*1.65f,3.0f,i>=4 ? -24.5f : i==3 ? -23.55f : i<2 ? -21.6f : -19.60f),new(4.8f,8.4f+(i%3)*.9f,5.15f),
                new(0,i*39,0),strata,i);
        // One continuous stone mass behind the fall and its doorway.
        for (int i=0;i<6;i++)
            RockMass(root,new SphereMesh { RadialSegments=5,Rings=3 },
                new(-23.2f+i*3.8f,2.8f+(i%3)*.43f,(i>=3 ? -25.2f : -22.1f)+(i%2)*.42f),
                new(7.9f,10.35f+(i%3)*1.2f,6.6f),new(4-i*2,19+i*23,i%2==0 ? -11 : 14),strata,i+2);
        RockMass(root,new SphereMesh { RadialSegments=7,Rings=4 },
            ZoneArt.GardenLobbyGate+new Vector3(0,5.95f,-2.65f),new(7.2f,3.6f,4.4f),Vector3.Zero,strata,4);
        void BalconyStone(Vector3 top,Vector3 size)
        {
            var slab=Surface(root,new BoxMesh(),top-Vector3.Up*size.Y*.5f,size,strata);
            StoneCollision(slab,climbable:true);
        }
        BalconyStone(Balcony,new(4.58f,.37f,2.84f));
        BalconyStone(BalconyLanding,BalconyLandingSize);
        Vector3 rampAxis=BalconyRampEnd-BalconyRampStart;
        var ramp=Surface(root,new BoxMesh(),(BalconyRampEnd+BalconyRampStart)*.5f,
            new(BalconyRampWidth,.24f,rampAxis.Length()),strata);
        ramp.LookAt(ramp.Position+rampAxis);
        ramp.Position-=ramp.Basis.Orthonormalized().Y*.12f;
        ramp.Position+=Vector3.Forward*BalconyRampSouthShift;
        StoneCollision(ramp);
        // The incline rests on solid rock: a wedge under its whole tread and a block below its upper
        // half, so it reads as a path cut into the mountain rather than a slab in the air.
        float rampSouth=BalconyRampStart.Z-BalconyRampSouthShift, rampRun=Mathf.Abs(rampAxis.X);
        float underside=BalconyRampStart.Y-.32f;
        var wedge=Surface(root,new PrismMesh { LeftToRight=0 },
            new((BalconyRampStart.X+BalconyRampEnd.X)*.5f,underside+rampAxis.Y*.5f,rampSouth),
            new(rampRun,rampAxis.Y,BalconyRampWidth),strata);
        StoneCollision(wedge,climbable:false);
        var footing=Surface(root,new BoxMesh(),new((BalconyRampEnd.X-10.1f)*.5f,(underside+2.65f)*.5f,rampSouth),
            new(Mathf.Abs(BalconyRampEnd.X+10.1f),underside-2.65f,BalconyRampWidth),strata);
        StoneCollision(footing,climbable:false);
        // The upper terraces are embedded in the mountain. The walls stand behind the whole upper
        // passage (not at the middle terrace's edge), so the way up stays open between the rocks.
        var rearWalls=new (float West,float East,float Rear,float Top,int Variant)[]{
            (-5.9f,-2.35f,Ledges[3].Center.Z-Ledges[3].Size.Z*.5f,Ledges[3].Center.Y+Ledges[3].Size.Y*.5f,3),
            (-8.0f,-5.9f,-21.65f,Ledges[5].Center.Y+Ledges[5].Size.Y*.5f,4),
            (-10.1f,-8.0f,-21.65f,Ledges[6].Center.Y+Ledges[6].Size.Y*.5f,5),
        };
        foreach (var (west,east,rear,top,i) in rearWalls)
        {
            float width=east-west, x=(east+west)*.5f;
            float wallHeight=top+5.4f+(i%2)*.6f;
            var face=Surface(root,new BoxMesh(),new(x,wallHeight*.5f,rear-1.09f),
                new(width,wallHeight,2.26f),strata);
            StoneCollision(face,climbable:false);
            RockMass(root,new SphereMesh { RadialSegments=6,Rings=4 },
                new(x-.25f,wallHeight-.40f,rear-1.65f),
                new(width+.62f,2.6f+(i%2)*.55f,2.48f),new(0,13+i*17,0),strata,i);
        }
        BalconyStone(BalconyRail,new(4.08f,.14f,.61f));
        for (int i=-2;i<=2;i++)
            BalconyStone(BalconyRail+new Vector3(i*.94f,-.11f,0),new(.19f,.46f,.24f));
        // The same stone guard continues around the enlarged outer edge, outside the passage.
        BalconyStone(new(-13.73f,Balcony.Y+.55f,-18.75f),new(.50f,.55f,3.78f));
        var fallBack=Surface(root,new BoxMesh(),new(-11,3.54f,-17.11f),
            new(4.65f,7.1f,.57f),strata);
        StoneCollision(fallBack);
        // A split rock shelf feeds the visible sheet from behind the cliff.
        var crest = Surface(root,new BoxMesh(),new(-11,6.88f,-17.48f),new(5.05f,.46f,2.23f),strata);
        StoneCollision(crest);
        var inlet=Surface(root,new PlaneMesh { Size=new(4.32f,1.78f) },
            new(-11,7.13f,-17.48f),Vector3.One,WaterfallArt.InletMaterial());
        inlet.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
        WaterfallArt.Build(root,new(-11,0,-16.64f),WaterfallArt.SheetMaterial());
        {
            var step=Surface(root,new CylinderMesh { TopRadius=.47f,BottomRadius=.60f,Height=.72f,RadialSegments=11,Rings=1 },SteppingStone+Vector3.Down*.36f,Vector3.One,strata);
            step.Name="SteppingStone";step.Rotation=new(0,.4f,0);StoneCollision(step,climbable:true);
        }
        foreach (var (center,size) in Ledges)
        {
            var terrace=Surface(root,TerraceMesh(size),center,Vector3.One,strata);
            StoneCollision(terrace,climbable:true);
            // Boulders at the foot of the face, at its corners only: the middle of the face stays a clean,
            // even climbing lane. They keep their collision (what is seen also stops the body).
            for (int i=0;i<2;i++)
            {
                var skirt=Surface(root,GardenRockMesh.Boulder(i*2+(int)(center.Y*3)),
                    center+new Vector3((i*2-1)*size.X*.38f,-size.Y*.15f,size.Z*.47f),
                    new(size.X*.3f,size.Y*.76f,.57f),strata);
                skirt.RotationDegrees=new(0,i*82,0);
                StoneCollision(skirt,climbable:true);
            }
        }
        var orchard=trees ?? TreePositions.Select(position=>new GardenTreeState { X=position.X,Z=position.Z }).ToArray();
        foreach (var tree in orchard.Where(t=>t.Area==GardenPlants.MainGarden && !t.Species.Flower))
            root.AddChild(new FruitTree { Position=new(tree.X,tree.Y,tree.Z),FruitKind=tree.FruitKind,TreeState=tree });
        GardenLandscape.Build(root);
        // Decorative ferns and broad tropical plants (visual only, no colliders), clear of the trees above.
        GardenFern.Build(root,orchard.Select(tree=>new Vector2(tree.X,tree.Z)).ToArray());
        // Rounded supporting shoulders enclose the enlarged room without exposing its lining.
        int shoulderIndex=0;
        // The east shoulder is kept below the foot of the incline, so it no longer bulges into the passage.
        foreach(var (at,scale) in new[]{(new Vector3(-15.3f,3.2f,-22.9f),new Vector3(5.5f,8.2f,6.0f)),
            (new Vector3(-8.1f,2.6f,-22.9f),new Vector3(5.5f,7.0f,6.0f)),(new Vector3(-11.7f,3.5f,-25.6f),new Vector3(5.5f,8.2f,6.0f))})
            RockMass(root,new SphereMesh { RadialSegments=7,Rings=5 },at,scale,
                new(0,shoulderIndex*57,0),strata,shoulderIndex++ +3);
        MountainInterior.Build(root,strata);
        // The rock round the landing is cut open there and hollow: the stone guard goes on along the cut, and behind it
        // nobody gets into the rock. The gap under the balcony rail is closed to small ones too.
        foreach(var (at,size) in new[]{(new Vector3(-13.73f,BalconyLanding.Y+.275f,-20.95f),new Vector3(.50f,.55f,.66f)),(new Vector3(-12.83f,BalconyLanding.Y+.275f,-21.436f),new Vector3(2.30f,.55f,.40f))})
            StoneCollision(Surface(root,new BoxMesh(),at,size,strata));
        foreach(var (at,size) in new[]{(new Vector3(-13.73f,BalconyLanding.Y+1.2f,-20.95f),new Vector3(.50f,2.4f,.76f)),(new Vector3(-12.83f,BalconyLanding.Y+1.2f,-21.43f),new Vector3(2.30f,2.4f,.40f)),
            (BalconyRail+Vector3.Down*.32f,new Vector3(4.08f,.40f,.50f))})
        {
            var guard=new StaticBody3D { Name="BalconyGuard",Position=at };guard.SetMeta("stone",true);guard.SetMeta("unclimbable",true);
            guard.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=size } });root.AddChild(guard);
        }
        // Shore reeds: one MultiMesh, same blades (and dragonfly perches) as before.
        var details = new RandomNumberGenerator { Seed = 731 };
        reedTips.Clear();
        var reeds=new List<(Transform3D,Color)>();
        for (int i=0;i<28;i++)
        {
            float angle = details.RandfRange(0,Mathf.Tau);
            if (Mathf.Sin(angle)<-.65f || Mathf.Cos(angle)>.74f) continue;
            var shore = Pond + new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*details.RandfRange(PondRadius+.05f,PondRadius+1.05f);
            for (int reed=0;reed<4;reed++)
            {
                float height = details.RandfRange(.28f,.83f);
                var bladeCenter=shore+new Vector3(reed*.11f,height*.5f,details.RandfRange(-.2f,.2f));
                var lean=Basis.FromEuler(new(0,0,Mathf.DegToRad(details.RandfRange(-23,23))));
                var placed=new Transform3D(lean,bladeCenter);
                reeds.Add((new Transform3D(lean*Basis.FromScale(new(1,height,1)),bladeCenter),
                    new Color(reed%2==0 ? "5f7a45" : "7d8f55")));
                // Tall blades become dragonfly perches (same random sequence as before).
                if (height>.55f) reedTips.Add(placed*(Vector3.Up*height*.5f));
            }
        }
        var reedMesh=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseColors=true,
            Mesh=GardenRockMesh.ReedBlade,InstanceCount=reeds.Count };
        for (int i=0;i<reeds.Count;i++) { reedMesh.SetInstanceTransform(i,reeds[i].Item1); reedMesh.SetInstanceColor(i,reeds[i].Item2); }
        root.AddChild(new MultiMeshInstance3D { Name="ShoreReeds",Multimesh=reedMesh,MaterialOverride=GardenSurfaceMaterials.Reed,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off });
        // Living pond: fish schools and dragonflies (scenery, rebuilt with the garden, never saved).
        root.AddChild(new GardenPondLife());
        // A worn trail marker at the fork.
        var post=GardenSurfaceMaterials.Bark;
        Surface(root,new BoxMesh(),new(2,.72f,-5.15f),new(.15f,1.44f,.15f),post);
        Surface(root,new BoxMesh(),new(2,1.40f,-5),new(.98f,.38f,.13f),GardenSurfaceMaterials.Decor(new("72634e")));
        var boardText=new Label3D { Text="MORI GARDEN",Position=new(2,1.4f,-4.927f),
            FontSize=54,PixelSize=.0018f,Modulate=Cream,OutlineSize=0 };
        root.AddChild(boardText);
        ZoneArt.Solid(root,new(2,.72f,-5.15f),new(.15f,1.44f,.15f));Barrier.Box(root,new(2,0,-5),new(.96f,.14f));
        MeshInstance3D Disc(Vector3 at,float radius,float height,string color) =>
            Surface(root,new CylinderMesh { TopRadius=radius,BottomRadius=radius,Height=height,RadialSegments=48 },at,Vector3.One,
                GardenSurfaceMaterials.Decor(new(color)));
        // Кормушка слева спереди.
        Surface(root,new CylinderMesh { TopRadius=1,BottomRadius=1,Height=.26f,RadialSegments=48 },new(-5,.13f,4),Vector3.One,stone);
        Disc(new(-5,.31f,4),1.12f,.13f,"a29878");
        var feeder=new StaticBody3D { Position=new(-5,.1875f,4) };
        feeder.SetMeta("no_step",true); feeder.SetMeta("jumpable",true);
        feeder.AddChild(new CollisionShape3D { Shape=new CylinderShape3D { Radius=1.10f,Height=.375f } });
        root.AddChild(feeder);

        // Мягкая постель питомца.
        Surface(root,new CylinderMesh { TopRadius=1.6f,BottomRadius=1.6f,Height=.23f,RadialSegments=48 },new(5,.12f,4),Vector3.One,stone)
            .CreateConvexCollision();
        Surface(root,new SphereMesh { Radius=.5f,Height=1,RadialSegments=24,Rings=12 },new(5,.26f,4),new(2.8f,.35f,2.4f),
            GardenSurfaceMaterials.Decor(new("9a9277"))).CreateConvexCollision();
        Surface(root,new SphereMesh { Radius=.5f,Height=1,RadialSegments=24,Rings=12 },new(5,.4f,3.3f),new(1.3f,.25f,.65f),
            GardenSurfaceMaterials.Decor(new("ada78c"))).CreateConvexCollision();

    }
    private static Mesh TerraceMesh(Vector3 size)
    {
        var half=size*.5f;
        Vector3[] edge={
            new(-half.X,half.Y,-half.Z),new(half.X,half.Y,-half.Z),
            new(half.X,half.Y,half.Z-.26f),new(half.X-.46f,half.Y,half.Z),
            new(-half.X+.34f,half.Y,half.Z-.06f),new(-half.X,half.Y,half.Z-.42f)
        };
        var mesh=new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        var depth=Vector3.Down*size.Y;
        for (int i=0;i<edge.Length;i++)
        {
            var a=edge[i]; var b=edge[(i+1)%edge.Length];
            mesh.AddVertex(Vector3.Up*half.Y); mesh.AddVertex(a); mesh.AddVertex(b);
            mesh.AddVertex(a); mesh.AddVertex(a+depth); mesh.AddVertex(b);
            mesh.AddVertex(b); mesh.AddVertex(a+depth); mesh.AddVertex(b+depth);
        }
        mesh.GenerateNormals();
        return mesh.Commit();
    }

    private static MeshInstance3D BuildPondTerrain(Node3D root)
    {
        const int sides=144;
        Vector3 Ring(int i,int ring)
        {
            float a=i*Mathf.Tau/sides;
            var direction=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            if (ring == 2) return Pond+direction*(PondRadius-1.15f)-Vector3.Up*PondDepth;
            if (ring == 1) return Pond+direction*(PondRadius+.55f);
            float toX=(direction.X>=0 ? GardenHalfWidth+4-Pond.X : -GardenMinX+4+Pond.X)/Mathf.Max(.0001f,Mathf.Abs(direction.X));
            float toZ=(direction.Z>=0 ? GardenHalfDepth+4-Pond.Z : -RearBoundary+8+Pond.Z)/Mathf.Max(.0001f,Mathf.Abs(direction.Z));
            return Pond+direction*Mathf.Min(toX,toZ);
        }

        var turf=new SurfaceTool();
        turf.Begin(Mesh.PrimitiveType.Triangles);
        var bed=new SurfaceTool();
        bed.Begin(Mesh.PrimitiveType.Triangles);
        for(int i=0;i<sides;i++)
        {
            for(int ring=0;ring<2;ring++)
            {
                var surface=ring==0 ? turf : bed;
                var a=Ring(i,ring); var b=Ring(i+1,ring);
                var c=Ring(i,ring+1); var d=Ring(i+1,ring+1);
                surface.AddVertex(a); surface.AddVertex(b); surface.AddVertex(c);
                surface.AddVertex(b); surface.AddVertex(d); surface.AddVertex(c);
            }
            bed.AddVertex(Ring(i,2)); bed.AddVertex(Ring(i+1,2));
            bed.AddVertex(Pond-Vector3.Up*PondDepth);
        }
        turf.GenerateNormals();
        bed.GenerateNormals();
        var grass=Surface(root,turf.Commit(),Vector3.Zero,Vector3.One,GardenSurfaceMaterials.Ground);
        grass.Name="GardenLawn"; grass.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
        // A few continuous solid slabs avoid the long triangle seams under the lawn.
        float r=PondRadius+.55f, x0=GardenMinX-4,x1=GardenHalfWidth+4,z0=RearBoundary-8,z1=GardenHalfDepth+4;
        void Flat(float left,float right,float front,float back)
        {
            var body=new StaticBody3D { Name="SolidGardenFloor",Position=new((left+right)/2,-.25f,(front+back)/2) };
            body.SetMeta("plant_soil",true);
            body.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(right-left,.5f,back-front) } }); root.AddChild(body);
        }
        Flat(x0,x1,z0,Pond.Z-r); Flat(x0,x1,Pond.Z+r,z1);
        Flat(x0,Pond.X-r,Pond.Z-r,Pond.Z+r); Flat(Pond.X+r,x1,Pond.Z-r,Pond.Z+r);
        var rim=new SurfaceTool(); rim.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 Square(int i)
        {
            float a=i*Mathf.Tau/sides; var dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
            return Pond+dir*(r/Mathf.Max(Mathf.Abs(dir.X),Mathf.Abs(dir.Z)));
        }
        for(int i=0;i<sides;i++) foreach(var point in new[]{Square(i),Square(i+1),Ring(i,1),Square(i+1),Ring(i+1,1),Ring(i,1)}) rim.AddVertex(point);
        var rimBody=new StaticBody3D { Name="PondGrassRim" };
        rimBody.AddChild(new CollisionShape3D { Shape=rim.Commit().CreateTrimeshShape() }); root.AddChild(rimBody);
        var bottom=Surface(root,bed.Commit(),Vector3.Zero,Vector3.One,GardenSurfaceMaterials.PondFloor);
        bottom.Name="PondFloor"; bottom.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
        bottom.CreateTrimeshCollision();
        return grass;
    }
}
