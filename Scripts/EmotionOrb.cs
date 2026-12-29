using Godot;

namespace Mori;

public partial class EmotionOrb : Node3D
{
    public static readonly Color OrbColor=new("f3cd59");
    // Height over the head pivot (Pelmeshek's head ends lower than the pointed one of the first model).
    internal static readonly float OverHead=ImportedTamagochi.FirstModel ? .273f : .262f;
    private Vector3 rest;
    private Vector3 velocity;
    private Vector3 previousTarget;
    private Vector3 simulatedPosition;
    private bool initialized;
    internal Vector3 TargetPoint
    {
        get
        {
            var parent=(Node3D)GetParent();
            return parent.FindChild("HeadPivot",true,false) is Node3D head
                ? head.GlobalPosition+Vector3.Up*(OverHead*parent.GlobalBasis.Scale.Y)-((Node3D)parent.GetParent()).GlobalBasis.Z*.015f
                : parent.ToGlobal(rest);
        }
    }

    public override void _Ready()
    {
        rest=Position;
        var transform=GlobalTransform; TopLevel=true; GlobalTransform=transform;
    }

    private MeshInstance3D? spring, heart;
    // The small body of the light itself (its shape tells the Alignment of a grown Pet).
    internal MeshInstance3D? LightMesh { get; set; }
    private MeshInstance3D? mark;
    internal string CurrentGlyph => displayed;
    private bool thinking;
    private bool upset, distressed;
    private bool mealUpset, mealHappy, ideaJoy;
    private string? ideaSymbol;
    private TamagochiAttentionOwner? ideaOwner;
    private TamagochiAction? ideaAction;
    private float heartTime, reactionTime;
    private string symbol="?";
    private string displayed="";
    public void ReactUpset(float duration) { reactionTime=Mathf.Max(reactionTime,duration); Refresh(); }
    public void Celebrate() { heartTime=1.1f; Refresh(); }
    // Petting takes over the orb's own reactions; a symbol still held by a live owner is that
    // owner's to withdraw (it also lapses with its action or owner).
    public void WaitForPetting()
    {
        heartTime=reactionTime=0; thinking=mealHappy=mealUpset=upset=false; Refresh();
    }
    public void SetMealHappy(bool happy) { if (mealHappy==happy) return; mealHappy=happy; Refresh(); }
    public void SetMealUpset(bool value) { mealUpset=value; Refresh(); }
    public void SetHappy(bool value)
    {
        SetSymbol(value,"♥");
    }
    public void SetAlert(bool value)
    {
        SetSymbol(value,"!");
    }
    public void SetThinking(bool value) => SetSymbol(value,"?");

    private void SetSymbol(bool value,string glyph)
    {
        thinking=value;
        symbol=glyph;
        Refresh();
    }

    // (U.5) Every symbol has an owner: an executor object (one stable token per object) or, with an
    // action, that action's instance. Null withdraws only the caller's own symbol. A symbol lapses
    // when its action ends or its owning node is freed; there is no ownerless set or clear.
    internal void SetIdea(object owner,string? glyph,bool happy,TamagochiAction? action=null)
    {
        if(owner is TamagochiAttentionOwner key)SetIdea(key,glyph,happy,action);
        else SetIdea(ImportedTamagochi.AttentionOwnerFor(owner,action),glyph,happy,action,owner as GodotObject);
    }
    internal void SetIdea(TamagochiAttentionOwner owner,string? glyph,bool happy,TamagochiAction? action=null,GodotObject? node=null)
    {
        if(glyph==null && ideaOwner!=owner)return;
        if(glyph!=null && action!=null && (owner.Lifetime!=action.Id || action.Lifecycle?.Owns(action)!=true))return;
        ideaOwner=glyph!=null ? owner : null;
        ideaAction=glyph!=null ? action : null;
        ideaNode=glyph!=null ? node : null;
        ApplyIdea(glyph,happy);
    }
    private GodotObject? ideaNode;
    private bool IdeaLapsed=>ideaAction is {} action && action.Lifecycle?.Owns(action)!=true ||
        ideaNode!=null && !GodotObject.IsInstanceValid(ideaNode);
    internal string? IdeaOwner=>ideaOwner?.Source;
    private void ApplyIdea(string? glyph,bool happy)
    {
        if (ideaSymbol==glyph && ideaJoy==happy) return;
        ideaSymbol=glyph;
        ideaJoy=happy;
        Refresh();
    }

    internal void CopyReactionTo(EmotionOrb next)
    {
        next.heartTime=heartTime;
        next.reactionTime=reactionTime;
        next.upset=upset;
        next.distressed=distressed;
        next.distressWhy=distressWhy;
        next.mealUpset=mealUpset;
        next.mealHappy=mealHappy;
        next.thinking=thinking;
        next.symbol=symbol;
        next.ideaOwner=ideaOwner;
        next.ideaAction=ideaAction;
        next.ideaNode=ideaNode;
        next.ideaSymbol=ideaSymbol;
        next.ideaJoy=ideaJoy;
        next.Refresh(playSound:false);
    }

    private void Refresh(bool playSound=true)
    {
        if(IdeaLapsed)
        {ideaOwner=null;ideaAction=null;ideaNode=null;ideaSymbol=null;ideaJoy=false;}
        string next=distressed || reactionTime>0 ? "spring" : ideaSymbol ?? (thinking ? symbol : mealUpset ? "spring" : heartTime>0 ? "♥" : upset ? "spring" : "");
        if (GetParent() is Node3D tamagochi)
        {
            ImportedTamagochi.SmileEyes(tamagochi,((ideaJoy || mealHappy) && !distressed && reactionTime<=0) || next=="♥");
            ImportedTamagochi.HalfEyes(tamagochi,next=="spring" && (!ideaJoy || distressed || reactionTime>0),
                distressed ? distressWhy : reactionTime>0 ? "Unpleasant surprise" : mealUpset ? "Full: refuses the food" : "Hard landing or a disliked fruit");
        }
        if (next==displayed) return;
        displayed=next;
        bool punctuation=next is "?" or "!";
        if (punctuation && mark==null) BuildMark();
        if (next=="spring" && spring==null) BuildSpring();
        if (next=="♥" && heart==null) BuildHeart();
        foreach (var node in GetChildren())
            if (node is MeshInstance3D mesh)
                mesh.Visible=mesh==spring ? next=="spring" : mesh==heart ? next=="♥" :
                    mesh==mark ? punctuation : next.Length==0 || punctuation;
        if (punctuation)
            ((ShaderMaterial)mark!.MaterialOverride).SetShaderParameter("question",next=="?");
        if (playSound && next.Length>0) TamagochiSounds.Play(this,"mood");
    }
    private string distressWhy="Distress";
    public void SetDistressed(bool value,string why="Distress")
    {
        bool newWhy=value && why.Length>0 && why!=distressWhy;
        if(newWhy)distressWhy=why;
        if (distressed==value) { if(newWhy)Refresh(); return; }
        distressed=value;
        Refresh();
    }

    public void SetUpset(bool upset)
    {
        this.upset=upset;
        Refresh();
    }

    private void BuildMark()
    {
        var material=new ShaderMaterial { Shader=new Shader { Code="""
            shader_type spatial;
            render_mode unshaded, cull_disabled, depth_draw_never;
            uniform bool question=true;
            uniform vec4 ink : source_color;
            void vertex() {
                MODELVIEW_MATRIX=VIEW_MATRIX*mat4(INV_VIEW_MATRIX[0],INV_VIEW_MATRIX[1],
                    INV_VIEW_MATRIX[2],MODEL_MATRIX[3]);
            }
            float segment(vec2 p,vec2 a,vec2 b) {
                vec2 v=b-a;
                return length(p-a-v*clamp(dot(p-a,v)/dot(v,v),0.0,1.0));
            }
            void fragment() {
                vec2 p=vec2(UV.x,1.0-UV.y);
                float d=segment(p,vec2(.5,.16),vec2(.5,.85));
                if (question) {
                    d=segment(p,vec2(.27,.72),vec2(.36,.88));
                    d=min(d,segment(p,vec2(.36,.88),vec2(.59,.91)));
                    d=min(d,segment(p,vec2(.59,.91),vec2(.76,.80)));
                    d=min(d,segment(p,vec2(.76,.80),vec2(.77,.64)));
                    d=min(d,segment(p,vec2(.77,.64),vec2(.65,.52)));
                    d=min(d,segment(p,vec2(.65,.52),vec2(.51,.42)));
                    d=min(d,segment(p,vec2(.51,.42),vec2(.49,.20)));
                }
                ALBEDO=ink.rgb;
                ALPHA=1.0-smoothstep(.085,.101,d);
            }
            """ } };
        material.SetShaderParameter("ink",OrbColor);
        mark=new MeshInstance3D { Mesh=new QuadMesh { Size=new(.20f,.185f) },Position=Vector3.Up*.138f,
            MaterialOverride=material,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(mark);
    }

    private void BuildHeart()
    {
        var mesh=new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 Edge(int step)
        {
            float t=step*Mathf.Tau/48;
            float x=Mathf.Sin(t);
            float y=13*Mathf.Cos(t)-5*Mathf.Cos(2*t)-2*Mathf.Cos(3*t)-Mathf.Cos(4*t);
            return new Vector3(16*x*x*x*.0068f,(y+2)*.0088f,0);
        }
        for (int step=0;step<48;step++)
        {
            mesh.AddVertex(Vector3.Zero);
            mesh.AddVertex(Edge(step));
            mesh.AddVertex(Edge(step+1));
        }
        heart=new MeshInstance3D { Name="Heart", Position=Vector3.Up*.103f, Mesh=mesh.Commit(),
            MaterialOverride=new StandardMaterial3D
            {
                AlbedoColor=OrbColor, BillboardMode=BaseMaterial3D.BillboardModeEnum.Enabled,
                CullMode=BaseMaterial3D.CullModeEnum.Disabled, ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded
            } };
        AddChild(heart);
    }

    private void BuildSpring()
    {
        {
            var mesh=new SurfaceTool();
            mesh.Begin(Mesh.PrimitiveType.Triangles);
            Vector3 Point(int i,int k)
            {
                float t=i/48f;
                float a=t*Mathf.Tau*3;
                float b=k*Mathf.Tau/6;
                float radius=.047f+.0075f*Mathf.Cos(b);
                return new(radius*Mathf.Cos(a),-.052f+t*.104f+.0075f*Mathf.Sin(b),radius*Mathf.Sin(a));
            }
            for(int i=0;i<48;i++)
                for(int k=0;k<6;k++)
                {
                    var a=Point(i,k); var b=Point(i+1,k); var c=Point(i,k+1); var d=Point(i+1,k+1);
                    mesh.AddVertex(a); mesh.AddVertex(b); mesh.AddVertex(c);
                    mesh.AddVertex(c); mesh.AddVertex(b); mesh.AddVertex(d);
                }
            mesh.GenerateNormals();
            spring=GardenArt.Shape(this,mesh.Commit(),Vector3.Up*.10f,new(1.36f,2.18f,1.36f),OrbColor);
            ((StandardMaterial3D)spring.MaterialOverride).CullMode=BaseMaterial3D.CullModeEnum.Disabled;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if(IdeaLapsed)Refresh();
        float dt = (float)delta;
        if (reactionTime>0) { reactionTime=Mathf.Max(0,reactionTime-dt); if (reactionTime==0) Refresh(); }
        if (heartTime>0) { heartTime=Mathf.Max(0,heartTime-dt); if (heartTime==0) Refresh(); }
        Vector3 target = TargetPoint;
        if (!initialized || previousTarget.DistanceTo(target) > .75f)
        {
            initialized = true;
            simulatedPosition = target;
            velocity = Vector3.Zero;
        }
        previousTarget = target;
        GlobalBasis=Basis.Identity.Scaled(((Node3D)GetParent()).GlobalBasis.Scale);
        velocity += ((target-simulatedPosition)*112 - velocity*13)*dt;
        Vector3 offset = simulatedPosition+velocity*dt-target;
        simulatedPosition = target+offset.LimitLength(.19f);
        GlobalPosition = simulatedPosition;
    }
}
