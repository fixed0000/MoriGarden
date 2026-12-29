using System;
using Godot;
using System.Linq;

namespace Mori;

// G.5: the body of a drawing Tamagochi and the sheet in front of it. Every drawer (the garden's own drawing,
// a pupil in class, the teacher's demonstration) uses one seated pose: legs forward, leaning over the
// paper, the right paw holding the crayon where the line is being drawn, the left paw resting on the
// sheet, the eyes on the crayon. The level makes the body sure and still or a little fidgety. A Tamagochi
// that cannot stand yet draws in exactly this seated pose. Everything is a lease of its owner.
public partial class ImportedTamagochi
{
    // Grip: where the paw holds the crayon (its upper end); Rest: where the left paw lies; Look: what
    // the eyes follow; Lean: forward lean (radians); Weight: 0 at rest … 1 fully drawing.
    internal readonly record struct DrawFrame(Vector3 Grip,Vector3 Rest,Vector3 Look,float Lean,float Weight,int Level,float Time,bool Drawing,float Follow=DrawFollow);

    // The arms are held through the shared paw grip (TamagochiGrip): while drawing no idle, gesture or
    // blending layer moves them, so the paw stays on the crayon. The seated body leans over the paper
    // after the crayon (a child shifting over its sheet), so the short arm reaches every part of it;
    // the free paw rests where it can on the paper. Returns false when another owner holds the arms.
    internal static bool DrawPose(Node3D art,object owner,in DrawFrame f)
    {
        var grip=TamagochiGrip.For(art);
        var lease=grip.IsOwner(owner) ? grip.Token : grip.Claim(owner,TamagochiGrip.Hands.Both);
        if(lease==null){LastDrawRefusal="arms held by "+(grip.Owner?.GetType().Name ?? "another owner");DrawRefusals++;return false;}
        if(!Pose(art,TamagochiPoseKind.Grip)){LastDrawRefusal="pose refused: "+(art is ImportedTamagochi im ? im.rejectedPose : "");DrawRefusals++;return false;}
        ApplyGait(art,0,false,false);
        CloseEyes(art,false);
        StandForAction(art);
        if(art is ImportedTamagochi m)m.alignSoles=false;
        float w=Mathf.Clamp(f.Weight,0,1);
        float s=Mathf.Max(.4f,art.GlobalBasis.Scale.Y);
        var mastery=TamagochiCreativeSkills.Mastery(f.Level);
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
            var flat=new Vector2(local.X,local.Z).LimitLength(f.Follow*s);
            art.Position+=new Vector3(flat.X,Mathf.Clamp(local.Y,-.03f*s,.012f*s),flat.Y)*w;
        }
        if(art.FindChild("PaddleR",true,false) is Node3D right)ReachPaw(art,right,f.Grip,w,ArmGive);
        if(art.FindChild("PaddleL",true,false) is Node3D left)
        {
            var rest=f.Rest;
            if(ArmReach(art,false) is {} other)rest=RestInReach(other.Shoulder,other.Reach,rest,(art.GetParent() as Node3D ?? art).GlobalBasis.Z);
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
    // Where the free paw rests: its place on the paper, pulled in when it is too far. When the leaning
    // body has come too close to it, the place moves on forward over the paper (never back off its edge).
    internal static Vector3 RestInReach(Vector3 shoulder,float reach,Vector3 rest,Vector3 forward)
    {
        var shift=Toward(shoulder,reach,rest,flatOnly:true);
        var d=rest-shoulder;d.Y=0;forward.Y=0;
        if(shift.Dot(d)>=0 || forward.LengthSquared()<1e-8f)return rest-shift;
        forward=forward.Normalized();
        float wanted=(d-shift).Length(),along=d.Dot(forward);
        return rest+forward*(-along+Mathf.Sqrt(Mathf.Max(0,along*along+wanted*wanted-d.LengthSquared())));
    }
    internal static void EndDrawPose(Node3D art,object owner)
    {
        ReleaseAttention(art,owner);
        ClearExpression(art,owner);
        var grip=TamagochiGrip.For(art);
        if(!grip.IsOwner(owner))return;
        grip.Release(grip.Token,null,resetPose:false);
        // Only the drawing's own pose is undone (a pick-up or another owner has already taken over).
        if(art is ImportedTamagochi model && model.PoseKind!=TamagochiPoseKind.Grip)return;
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

// The picture and the crayon of one drawing. In class it is a sheet of paper on the desk. In the garden
// (ground mode, G.5A) there is no paper: the same picture grows on the ground itself, on a transparent
// layer that follows the relief under it and shows nothing where nothing is drawn. (Its picture grows on a
// texture as the crayon moves) and the crayon between the paper and the paw. Built for one drawing and
// freed with it; a garden drawing stays on the ground for its time (TamagochiGroundDrawings).
internal sealed partial class DrawingSheet : Node3D
{
    internal float SheetWidth { get; private set; }
    internal float SheetDepth => SheetWidth*.75f;
    internal DrawingCanvas Canvas { get; }
    internal DrawingComposition Composition { get; }
    // A new drawing (version 3) on the ground comes out as in the original games: the whole picture is there
    // faintly almost from the start and grows stronger step by step, every few seconds. The crayon draws only
    // some of its lines meanwhile; those are strong at once.
    internal bool Stepwise { get; }
    internal float Reveal { get; private set; }=1;
    // How much of the picture can be seen (0..1 of the page), however it comes out.
    internal float Shown=>Stepwise ? Canvas.Inked*Reveal : Canvas.Inked;
    private readonly DrawingCanvas? lines;
    private Image? linesImage;
    private ImageTexture? linesTexture;
    private Image image=null!;
    private ImageTexture texture=null!;
    private MeshInstance3D paper=null!, crayon=null!;
    private StandardMaterial3D crayonMaterial=null!;
    internal float CrayonLength { get; private set; }
    internal Vector3 CrayonTip { get; private set; }
    internal Vector3 CrayonTop { get; private set; }

    public DrawingSheet(){Composition=null!;Canvas=new DrawingCanvas(8,6);}
    // On the ground: no paper at all.
    internal bool OnGround { get; }
    // A finished or abandoned garden drawing nobody works on any more (TamagochiGroundDrawings owns it).
    internal bool Lying { get; private set; }
    internal DrawingSheet(DrawingComposition composition,float width,int pixels=192,bool ground=false)
    {
        Name="DrawingSheet";Composition=composition;SheetWidth=width;OnGround=ground;
        Canvas=new DrawingCanvas(pixels,pixels*3/4,transparent:ground);Canvas.Begin(composition);
        if(ground && composition.Hand is {} hand)
        {
            Stepwise=true;Reveal=0;Canvas.Complete();
            lines=new DrawingCanvas(pixels,pixels*3/4,transparent:true);
            lines.Begin(new DrawingComposition(composition.Record,hand.Strokes.Where(s=>!s.Fill).ToList(),new(),composition.Seconds));
        }
        CrayonLength=Mathf.Clamp(width*.3f,.035f,.075f);
    }
    public override void _Ready()
    {
        image=Image.CreateFromData(Canvas.Width,Canvas.Height,false,Image.Format.Rgba8,Canvas.Pixels);
        texture=ImageTexture.CreateFromImage(image);
        if(lines!=null){linesImage=Image.CreateFromData(lines.Width,lines.Height,false,Image.Format.Rgba8,lines.Pixels);linesTexture=ImageTexture.CreateFromImage(linesImage);}
        if(!OnGround)BuildPaper();
        crayonMaterial=new StandardMaterial3D{AlbedoColor=Colors.White,Roughness=.7f};
        crayon=new MeshInstance3D{Name="Crayon",Mesh=new CylinderMesh{TopRadius=1,BottomRadius=1,Height=1,RadialSegments=8,Rings=1},MaterialOverride=crayonMaterial,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,Visible=false};
        AddChild(crayon);
    }
    private void BuildPaper()
    {
        // A quad whose UVs are the paper's own coordinates: (0,0) at the far left corner as the drawer
        // sees it, so the picture is upright for the Tamagochi drawing it.
        var st=new SurfaceTool();st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 P(float x,float y)=>Local(new DrawPoint(x,y));
        void V(float x,float y){st.SetNormal(Vector3.Up);st.SetUV(new Vector2(x,y));st.AddVertex(P(x,y));}
        V(0,0);V(1,0);V(1,1);V(0,0);V(1,1);V(0,1);
        paper=new MeshInstance3D{Name="Paper",Mesh=st.Commit(),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride=new StandardMaterial3D{AlbedoTexture=texture,Roughness=.95f,CullMode=BaseMaterial3D.CullModeEnum.Disabled,TextureFilter=BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps}};
        AddChild(paper);
    }

    // ---- On the ground ------------------------------------------------------------------------
    // The drawn layer lies exactly on the surface (its vertices are the surface's own points) and is pulled a
    // little toward the eye along the line of sight. That moves nothing on the screen but always wins the depth
    // test against the ground below it, at any distance and angle: no flicker, and no gap to float over.
    private static readonly Shader GroundInk=new() { Code="""
        shader_type spatial;
        render_mode blend_mix, depth_draw_never, cull_disabled, skip_vertex_transform, specular_disabled;
        uniform sampler2D ink : source_color, filter_linear_mipmap, repeat_disable;
        uniform sampler2D lines : source_color, filter_linear, repeat_disable, hint_default_transparent;
        uniform float strength=1.0;
        uniform float reveal=1.0;
        void vertex() {
            VERTEX=(MODELVIEW_MATRIX*vec4(VERTEX,1.0)).xyz*0.996;
            NORMAL=normalize((MODELVIEW_MATRIX*vec4(NORMAL,0.0)).xyz);
        }
        void fragment() {
            vec4 c=texture(ink,UV);c.a*=reveal;
            // The lines the crayon has drawn so far, until the picture itself is as strong as they are.
            vec4 l=texture(lines,UV);l.a*=1.0-smoothstep(0.7,1.0,reveal);
            float all=l.a+c.a*(1.0-l.a);
            c=vec4(mix(c.rgb,l.rgb,all>0.0 ? l.a/all : 0.0),all);
            // Chalky: a little lighter than on paper, so it reads on grass, earth and sand alike
            // (the dark outline stays dark, as in the original).
            ALBEDO=mix(c.rgb,vec3(1.0),0.13*smoothstep(0.03,0.30,max(c.r,max(c.g,c.b))));
            ALPHA=c.a*strength;
            ROUGHNESS=1.0;
        }
        """ };
    internal const int GroundColumns=16, GroundRows=12;
    // How far the ground under a drawing may rise or fall from its middle and still be followed.
    internal const float GroundRelief=.09f;
    private readonly float[,] relief=new float[GroundColumns+1,GroundRows+1];
    private ShaderMaterial? groundInk;
    // Diagnostics: ground points found under the drawing, and the height range it follows.
    internal int GroundHits { get; private set; }
    internal (float Low,float High) GroundRange { get; private set; }
    // Reads the relief under the drawing (once, where it is placed) and builds the drawn layer on it.
    internal void LayOnGround()
    {
        var space=GetWorld3D().DirectSpaceState;GroundHits=0;float low=0,high=0;
        for(int x=0;x<=GroundColumns;x++)for(int y=0;y<=GroundRows;y++)
        {
            relief[x,y]=float.NaN;
            var flat=Flat(new DrawPoint(x/(float)GroundColumns,y/(float)GroundRows));
            var at=ToGlobal(flat);var skip=new Godot.Collections.Array<Rid>();
            for(int tries=0;tries<4;tries++)
            {
                var query=PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.30f,at-Vector3.Up*.30f,1);query.Exclude=skip;
                var hit=space.IntersectRay(query);
                if(hit.Count==0)break;
                // A Tamagochi or a toy standing there is not the ground.
                if((GodotObject)hit["collider"] is CharacterBody3D or RigidBody3D){skip.Add((Rid)hit["rid"]);continue;}
                float h=ToLocal((Vector3)hit["position"]).Y;
                if(Mathf.Abs(h)<=GroundRelief){relief[x,y]=h;GroundHits++;low=Mathf.Min(low,h);high=Mathf.Max(high,h);}
                break;
            }
        }
        for(int x=0;x<=GroundColumns;x++)for(int y=0;y<=GroundRows;y++)if(float.IsNaN(relief[x,y]))relief[x,y]=0;
        GroundRange=(low,high);
        var st=new SurfaceTool();st.Begin(Mesh.PrimitiveType.Triangles);
        void V(int x,int y)
        {
            var p=new DrawPoint(x/(float)GroundColumns,y/(float)GroundRows);
            float dx=(Relief(x+1,y)-Relief(x-1,y))/(2*SheetWidth/GroundColumns),dz=(Relief(x,y+1)-Relief(x,y-1))/(2*SheetDepth/GroundRows);
            st.SetNormal(new Vector3(dx,1,dz).Normalized());st.SetUV(new Vector2(p.X,p.Y));st.AddVertex(Flat(p)+Vector3.Up*relief[x,y]);
        }
        for(int x=0;x<GroundColumns;x++)for(int y=0;y<GroundRows;y++){V(x,y);V(x+1,y);V(x+1,y+1);V(x,y);V(x+1,y+1);V(x,y+1);}
        groundInk=new ShaderMaterial{Shader=GroundInk,RenderPriority=-1};groundInk.SetShaderParameter("ink",texture);groundInk.SetShaderParameter("reveal",Reveal);
        if(linesTexture!=null)groundInk.SetShaderParameter("lines",linesTexture);
        if(paper==null)
        {
            paper=new MeshInstance3D{Name="GroundInk",CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            AddChild(paper);
        }
        paper.Mesh=st.Commit();paper.MaterialOverride=groundInk;
    }
    private float Relief(int x,int y)=>relief[Math.Clamp(x,0,GroundColumns),Math.Clamp(y,0,GroundRows)];
    private float ReliefAt(DrawPoint p)
    {
        float x=Mathf.Clamp(p.X,0,1)*GroundColumns,y=Mathf.Clamp(p.Y,0,1)*GroundRows;int i=Math.Min((int)x,GroundColumns-1),j=Math.Min((int)y,GroundRows-1);
        return Mathf.Lerp(Mathf.Lerp(relief[i,j],relief[i+1,j],x-i),Mathf.Lerp(relief[i,j+1],relief[i+1,j+1],x-i),y-j);
    }
    // Nobody works on it any more: the crayon goes, the picture stays (with smaller copies for a view from afar).
    internal void PutDown()
    {
        Lying=true;HideCrayon();
        if(image==null)return;
        image.SetData(Canvas.Width,Canvas.Height,false,Image.Format.Rgba8,Canvas.Pixels);image.GenerateMipmaps();
        texture=ImageTexture.CreateFromImage(image);groundInk?.SetShaderParameter("ink",texture);
    }
    internal float Strength { get; private set; }=1;
    internal void Fade(float strength){Strength=strength;groundInk?.SetShaderParameter("strength",strength);}
    // Paper coordinates (0..1 across, 0..1 from the far edge to the near edge) in the sheet's space:
    // the drawer sits at the sheet's -Z side facing +Z; across goes from its left to its right (-X).
    internal Vector3 Local(DrawPoint p)=>OnGround ? Flat(p)+Vector3.Up*ReliefAt(p) : Flat(p)+Vector3.Up*.004f;
    private Vector3 Flat(DrawPoint p)=>new(-(p.X-.5f)*SheetWidth,0,(.5f-p.Y)*SheetDepth);
    internal Vector3 World(DrawPoint p)=>ToGlobal(Local(p));
    // The picture as drawn by time t (only what is new is painted; the texture is updated when it changed).
    internal void Advance(float t)
    {
        if(Stepwise)
        {
            Reveal=TamagochiDrawingComposer.RevealAt(t,Composition.Seconds);groundInk?.SetShaderParameter("reveal",Reveal);
            lines!.AdvanceTo(t);
            if(lines.Changed && linesTexture!=null){linesImage!.SetData(lines.Width,lines.Height,false,Image.Format.Rgba8,lines.Pixels);linesTexture.Update(linesImage);}
            return;
        }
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
    internal void Appear(float k){if(OnGround)return;if(paper!=null)paper.Scale=Vector3.One*Mathf.Lerp(.35f,1,Mathf.Clamp(k,0,1));Visible=k>.01f;}
}
