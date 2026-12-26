using Godot;
using System.Linq;

namespace Mori;

// G.5: the body of a drawing Chao and the sheet in front of it. Every drawer (the garden's own drawing,
// a pupil in class, the teacher's demonstration) uses one seated pose: legs forward, leaning over the
// paper, the right paw holding the crayon where the line is being drawn, the left paw resting on the
// sheet, the eyes on the crayon. The level makes the body sure and still or a little fidgety. A Chao
// that cannot stand yet draws in exactly this seated pose. Everything is a lease of its owner.
public partial class ImportedChao
{
    // Grip: where the paw holds the crayon (its upper end); Rest: where the left paw lies; Look: what
    // the eyes follow; Lean: forward lean (radians); Weight: 0 at rest … 1 fully drawing.
    internal readonly record struct DrawFrame(Vector3 Grip,Vector3 Rest,Vector3 Look,float Lean,float Weight,int Level,float Time,bool Drawing);

    // The arms are held through the shared paw grip (ChaoGrip): while drawing no idle, gesture or
    // blending layer moves them, so the paw stays on the crayon. The seated body leans over the paper
    // after the crayon (a child shifting over its sheet), so the short arm reaches every part of it;
    // the free paw rests where it can on the paper. Returns false when another owner holds the arms.
    internal static bool DrawPose(Node3D art,object owner,in DrawFrame f)
    {
        var grip=ChaoGrip.For(art);
        var lease=grip.IsOwner(owner) ? grip.Token : grip.Claim(owner,ChaoGrip.Hands.Both);
        if(lease==null){LastDrawRefusal="arms held by "+(grip.Owner?.GetType().Name ?? "another owner");DrawRefusals++;return false;}
        if(!Pose(art,ChaoPoseKind.Grip)){LastDrawRefusal="pose refused: "+(art is ImportedChao im ? im.rejectedPose : "");DrawRefusals++;return false;}
        ApplyGait(art,0,false,false);
        CloseEyes(art,false);
        StandForAction(art);
        if(art is ImportedChao m)m.alignSoles=false;
        float w=Mathf.Clamp(f.Weight,0,1);
        float s=Mathf.Max(.4f,art.GlobalBasis.Scale.Y);
        var mastery=ChaoCreativeSkills.Mastery(f.Level);
        // A beginner shifts about a little; a master sits still and sure.
        float fidget=(1-mastery.Confidence)*(.5f*Mathf.Sin(f.Time*5.3f)+.5f*Mathf.Sin(f.Time*8.9f))*(f.Drawing ? 1 : .4f);
        art.Position=new(0,-.025f*w,0);
        art.Rotation=new((f.Lean+.02f*fidget)*w,0,.03f*fidget*w);
        foreach(string side in new[]{"L","R"})
            if(art.FindChild("Foot"+side,true,false) is Node3D foot)foot.Rotation=new(-.9f*w,0,(side=="L" ? -.12f : .12f)*w);
        // Lean toward the crayon: move the seated body (within a small range) so the drawing paw's
        // target lies inside what the arm can reach (not beyond its length, not closer than it folds).
        if(w>0 && art.GetParent() is Node3D body && ArmReach(art) is {} arm)
        {
            var shift=Toward(arm.Shoulder,arm.Reach,f.Grip);
            var local=body.GlobalBasis.Inverse()*shift;
            var flat=new Vector2(local.X,local.Z).LimitLength(DrawFollow*s);
            art.Position+=new Vector3(flat.X,Mathf.Clamp(local.Y,-.03f*s,.012f*s),flat.Y)*w;
        }
        if(art.FindChild("PaddleR",true,false) is Node3D right)ReachPaw(art,right,f.Grip,w,ArmGive);
        if(art.FindChild("PaddleL",true,false) is Node3D left)
        {
            var rest=f.Rest;
            if(ArmReach(art,false) is {} other)rest+=Toward(other.Shoulder,other.Reach,rest,flatOnly:true)*-1;
            ReachPaw(art,left,rest,w,ArmGive);
        }
        Attend(art,owner,f.Look,45,.2f);
        return true;
    }
    // Diagnostics (checks): how often and why a drawing pose could not be applied.
    internal static int DrawRefusals;
    internal static string LastDrawRefusal="";
    // How far the seated body may shift over its sheet (body scales).
    internal const float DrawFollow=.075f;
    // The move that brings a shoulder within reach of a point: zero when the point is already between
    // the folded and the stretched arm (with a little margin); otherwise along the line to the point.
    // flatOnly: the move in the ground plane only (the free paw's rest is pulled in toward the body).
    internal static Vector3 Toward(Vector3 shoulder,float reach,Vector3 target,bool flatOnly=false)
    {
        float fold=reach*(1-ArmFold)/(1+ArmGive),margin=.06f*reach;
        var d=target-shoulder;if(flatOnly)d.Y=0;
        float length=d.Length();if(length<1e-5f)return Vector3.Zero;
        float far=reach-margin,near=fold+margin;
        if(flatOnly)
        {
            // Keep the rest point at its height: the reachable ring in its plane.
            float dy=target.Y-shoulder.Y;
            far=Mathf.Sqrt(Mathf.Max(0,far*far-dy*dy));near=Mathf.Sqrt(Mathf.Max(0,near*near-dy*dy));
        }
        float wanted=Mathf.Clamp(length,near,Mathf.Max(near,far));
        return d/length*(length-wanted);
    }
    internal static void EndDrawPose(Node3D art,object owner)
    {
        ReleaseAttention(art,owner);
        ClearExpression(art,owner);
        var grip=ChaoGrip.For(art);
        if(!grip.IsOwner(owner))return;
        grip.Release(grip.Token,null,resetPose:false);
        // Only the drawing's own pose is undone (a pick-up or another owner has already taken over).
        if(art is ImportedChao model && model.PoseKind!=ChaoPoseKind.Grip)return;
        art.Position=Vector3.Zero;art.Rotation=Vector3.Zero;
        MovePose(art,0,false,false,false,false,false,false);
    }
    // Where the right shoulder is and how far the arm reaches (world), for placing the sheet.
    internal static (Vector3 Shoulder,float Reach)? ArmReach(Node3D art,bool rightPaw=true)
    {
        if(art.FindChild(rightPaw ? "PaddleR" : "PaddleL",true,false) is not Node3D paw || paw.GetParent() is not Node3D shoulder)return null;
        var (pivot,_,length)=ArmAtRest(art,paw);
        return (shoulder.ToGlobal(pivot),length*shoulder.GlobalBasis.Scale.Y*(1+ArmGive));
    }
    internal static Vector3? PawTip(Node3D art,bool rightPaw=true)=>
        art.FindChild(rightPaw ? "PaddleR" : "PaddleL",true,false) is Node3D paw ? paw.ToGlobal(PaddleTipLocal(paw)) : null;
}

// The paper and the crayon of one drawing: a thin sheet lying on the ground (its picture grows on a
// texture as the crayon moves) and the crayon between the paper and the paw. Built for one drawing and
// freed with it; nothing stays in the world after the drawing ends or is interrupted.
internal sealed partial class DrawingSheet : Node3D
{
    internal float SheetWidth { get; private set; }
    internal float SheetDepth => SheetWidth*.75f;
    internal DrawingCanvas Canvas { get; }
    internal DrawingComposition Composition { get; }
    private Image image=null!;
    private ImageTexture texture=null!;
    private MeshInstance3D paper=null!, crayon=null!;
    private StandardMaterial3D crayonMaterial=null!;
    internal float CrayonLength { get; private set; }
    internal Vector3 CrayonTip { get; private set; }
    internal Vector3 CrayonTop { get; private set; }

    public DrawingSheet(){Composition=null!;Canvas=new DrawingCanvas(8,6);}
    internal DrawingSheet(DrawingComposition composition,float width,int pixels=192)
    {
        Name="DrawingSheet";Composition=composition;SheetWidth=width;
        Canvas=new DrawingCanvas(pixels,pixels*3/4);Canvas.Begin(composition);
        CrayonLength=Mathf.Clamp(width*.3f,.035f,.075f);
    }
    public override void _Ready()
    {
        image=Image.CreateFromData(Canvas.Width,Canvas.Height,false,Image.Format.Rgba8,Canvas.Pixels);
        texture=ImageTexture.CreateFromImage(image);
        // A quad whose UVs are the paper's own coordinates: (0,0) at the far left corner as the drawer
        // sees it, so the picture is upright for the Chao drawing it.
        var st=new SurfaceTool();st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 P(float x,float y)=>Local(new DrawPoint(x,y));
        void V(float x,float y){st.SetNormal(Vector3.Up);st.SetUV(new Vector2(x,y));st.AddVertex(P(x,y));}
        V(0,0);V(1,0);V(1,1);V(0,0);V(1,1);V(0,1);
        paper=new MeshInstance3D{Name="Paper",Mesh=st.Commit(),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride=new StandardMaterial3D{AlbedoTexture=texture,Roughness=.95f,CullMode=BaseMaterial3D.CullModeEnum.Disabled,TextureFilter=BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps}};
        AddChild(paper);
        crayonMaterial=new StandardMaterial3D{AlbedoColor=Colors.White,Roughness=.7f};
        crayon=new MeshInstance3D{Name="Crayon",Mesh=new CylinderMesh{TopRadius=1,BottomRadius=1,Height=1,RadialSegments=8,Rings=1},MaterialOverride=crayonMaterial,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,Visible=false};
        AddChild(crayon);
    }
    // Paper coordinates (0..1 across, 0..1 from the far edge to the near edge) in the sheet's space:
    // the drawer sits at the sheet's -Z side facing +Z; across goes from its left to its right (-X).
    internal Vector3 Local(DrawPoint p)=>new(-(p.X-.5f)*SheetWidth,.004f,(.5f-p.Y)*SheetDepth);
    internal Vector3 World(DrawPoint p)=>ToGlobal(Local(p));
    // The picture as drawn by time t (only what is new is painted; the texture is updated when it changed).
    internal void Advance(float t)
    {
        Canvas.AdvanceTo(t);
        if(Canvas.Changed && texture!=null){image.SetData(Canvas.Width,Canvas.Height,false,Image.Format.Rgba8,Canvas.Pixels);texture.Update(image);}
    }
    internal void Complete(){Advance(Composition.Seconds+1);}
    // The crayon from its tip on the paper (or lifted above it) up to where the paw holds it.
    internal void PlaceCrayon(Vector3 tip,Vector3 top,DrawColor color,bool visible)
    {
        CrayonTip=tip;CrayonTop=top;
        if(crayon==null)return;
        crayon.Visible=visible;
        if(!visible)return;
        var axis=top-tip;float length=axis.Length();
        if(length<1e-4f){crayon.Visible=false;return;}
        var up=axis/length;
        var side=Mathf.Abs(up.Dot(Vector3.Up))>.95f ? Vector3.Right : Vector3.Up.Cross(up).Normalized();
        var basis=new Basis(side,up,side.Cross(up)).Orthonormalized();
        float radius=Mathf.Clamp(CrayonLength*.11f,.0035f,.008f);
        crayon.GlobalTransform=new Transform3D(basis.Scaled(new Vector3(radius,length,radius)),tip+axis*.5f);
        crayonMaterial.AlbedoColor=new Color(color.R/255f,color.G/255f,color.B/255f);
    }
    internal void HideCrayon(){if(crayon!=null)crayon.Visible=false;}
    internal bool CrayonShown=>crayon?.Visible==true;
    // The sheet appears (k 0 → 1) and goes away into the album (k 1 → 0).
    internal void Appear(float k){if(paper!=null)paper.Scale=Vector3.One*Mathf.Lerp(.35f,1,Mathf.Clamp(k,0,1));Visible=k>.01f;}
}
