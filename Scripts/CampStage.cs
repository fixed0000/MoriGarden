using System;
using System.Collections.Generic;
using Godot;

namespace Mori;

// The camp as a scene of its own, far away from every other place: a piece of the country it is made in, seen from the side
// and near. Two canvas tents, a stone to sit on, a cloth on poles over the fire, and what one carries on a hike.
internal sealed partial class CampStage : Node3D
{
    internal static readonly Vector3 Away=new(1500,400,1500);
    internal Camera3D Lens { get; }=new() { Name="CampCamera",Fov=37 };
    internal Vector3 Seat => At(-1.02f,.06f);
    // The hero faces the camera, a little towards the fire.
    internal Vector3 Front => new Vector3(.30f,0,1).Normalized();
    internal const float SeatHeight=.36f;
    internal int Tents { get; private set; }
    internal Campfire Fire { get; private set; }=null!;
    internal CampKind Kind { get; private set; }
    private readonly List<OmniLight3D> lamps=new();
    private OmniLight3D? tentLight;
    private CpuParticles3D? rain;
    private float clock,near,up;
    private Node3D? under,roof;
    // Out from under the cloth, and the view goes up to the sky.
    internal bool Skyward { get=>roof?.Visible==false;set{if(roof!=null)roof.Visible=!value;up=0;} }
    private readonly List<MeshInstance3D> logs=new();
    private MeshInstance3D? water;
    private Node3D? cooking;
    internal bool Cooking { set{if(cooking!=null)cooking.Visible=value;} }
    internal void Show(CampStock stock){for(int i=0;i<logs.Count;i++)logs[i].Visible=i<stock.Wood;if(water!=null)water.Visible=stock.Water>0;Fire.Keep(stock.Wood>0);}
    // What a Pet carries home, or eats from: held in front of it.
    internal static Node3D Load(string what)
    {
        if(Armful(what) is {} armful)return armful;
        var load=new Node3D { Name="CampLoad" };void Add(Mesh mesh,Material skin,Transform3D at)=>load.AddChild(new MeshInstance3D { Mesh=mesh,MaterialOverride=skin,Transform=at });
        if(what=="wood")for(int i=0;i<4;i++)Add(new CylinderMesh { TopRadius=.026f,BottomRadius=.03f,Height=.40f+.03f*i,RadialSegments=8 },Skin(i%2==0 ? "6b4f35" : "7c5f41"),new(new Basis(Vector3.Up,.10f*(i-1.5f))*new Basis(Vector3.Back,Mathf.Pi/2),new(0,.05f*(i/2),.045f*(i%2))));
        else if(what=="water"){Add(new CylinderMesh { TopRadius=.085f,BottomRadius=.065f,Height=.13f,RadialSegments=16 },Skin("7d8789",.45f),Transform3D.Identity);Add(new CylinderMesh { TopRadius=.077f,BottomRadius=.077f,Height=.01f,RadialSegments=16 },Skin("5f93a8",.08f),new(Basis.Identity,new(0,.064f,0)));}
        else if(what=="bowl"){Add(new CylinderMesh { TopRadius=.075f,BottomRadius=.045f,Height=.06f,RadialSegments=16 },Skin("8a6a45"),Transform3D.Identity);Add(new CylinderMesh { TopRadius=.066f,BottomRadius=.066f,Height=.01f,RadialSegments=16 },Skin("b9703c",.4f),new(Basis.Identity,new(0,.029f,0)));}
        else for(int i=0;i<(what=="fruits" ? 2 : 1);i++)Add(new SphereMesh { Radius=.075f,Height=.15f,RadialSegments=14,Rings=7 },Skin(FruitTree.FruitColor(FruitKinds.Garden).ToHtml(false),.5f),new(Basis.Identity,new(what=="fruits" ? (i-.5f)*.14f : 0,0,0)));
        return load;
    }
    // Everybody in the tents and on the mats; the camera comes a little nearer.
    internal bool Night { get; set; }
    // The plan lies over the lower part of the picture: the camp moves up.
    internal bool Planning { set=>Lens.VOffset=value ? -.62f : 0; }

    internal static CampStage Build(Node3D game,CampSite site)
    {
        var stage=new CampStage { Name="CampStage",Kind=site.Kind,Position=Away };game.AddChild(stage);stage.Fill(site);return stage;
    }
    internal Vector3 At(float x,float z,float up=0)=>Away+new Vector3(x,up,z);
    internal Vector3 At(CampPlace p)=>At(p.X,p.Z);
    private static Transform3D Pose(float x,float z,float yaw=0,float up=0)=>new(new Basis(Vector3.Up,yaw),new(x,up,z));
    private static StandardMaterial3D Skin(string color,float rough=.92f)=>new() { AlbedoColor=new(color),Roughness=rough,MetallicSpecular=.18f };
    private MeshInstance3D Piece(Mesh mesh,Material skin,Transform3D at,bool shadow=true)
    {
        var item=new MeshInstance3D { Mesh=mesh,MaterialOverride=skin,Transform=at,CastShadow=shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off };(under ?? this).AddChild(item);return item;
    }

    private void Fill(CampSite site)
    {
        var (cloth,edge,inside)=site.Kind switch
        {
            CampKind.Shore=>("a89a78","8b7d5e","5b5240"),CampKind.Mountain=>("8f7a52","75633f","4a3f2b"),CampKind.Snow=>("8c6f52","6d553e","463729"),CampKind.Ruins=>("8d8a6c","716e54","4a4838"),_=>("7b8058","636846","3f422f")
        };
        // The floor everybody stands on.
        var floor=new StaticBody3D();floor.AddChild(new CollisionShape3D { Shape=new BoxShape3D { Size=new(40,1,24) },Position=new(0,-.5f,0) });AddChild(floor);
        cloths=(cloth,edge,inside);Ground(site.Kind);
        if(DisplayServer.GetName()!="headless"){Backdrop(site);Tufts(site.Kind);Weather();}
        var rock=Skin(site.Kind switch { CampKind.Shore=>"a39680",CampKind.Snow=>"8f9aa3",CampKind.Ruins=>"a5a08c",_=>"85898a" });var seat=Seat-Away;
        Piece(new SphereMesh { Radius=.36f,Height=.72f,RadialSegments=18,Rings=9 },rock,new(new Basis(Vector3.Up,.6f).Scaled(new(1.08f,.92f,.95f)),seat+Vector3.Up*(SeatHeight-.33f)));
        // A folded blanket on the stone.
        Piece(new BoxMesh { Size=new(.46f,.035f,.40f) },Skin(edge),new(new Basis(Vector3.Up,.15f),seat+Vector3.Up*(SeatHeight+.002f)));
        foreach(var (x,z,yaw,w,h,l) in new[]{(-2.35f,-2.55f,.50f,1.85f,1.45f,2.3f),(2.05f,-2.85f,-.42f,1.55f,1.05f,1.7f)}){Tents++;AddChild(Tent(Pose(x,z,yaw),w,h,l,new(cloth),new(edge),new(inside),site.Kind));}
        tentLight=new OmniLight3D { LightColor=new("ffb765"),OmniRange=1.9f,LightEnergy=0,Position=new(-2.3f,.7f,-2.4f) };AddChild(tentLight);
        for(int i=0;i<CampScript.Mats.Length;i++)
        {
            var p=CampScript.Mats[i];var skin=Skin(new[]{"8a5f4c","5f6f74","8b7748"}[i]);Piece(new CylinderMesh { TopRadius=.26f,BottomRadius=.275f,Height=.03f,RadialSegments=26 },skin,Pose(p.X,p.Z,i*.4f,.012f),false);
            Piece(new TorusMesh { InnerRadius=.21f,OuterRadius=.27f,Rings=26,RingSegments=8 },skin,Pose(p.X,p.Z,i*.4f,.02f),false);
        }
        Shelter(cloth,edge);Lamp(-.62f,-1.32f,1.12f);under=null;Pack();Decor(site.Kind);
        Fire=Campfire.Stand(this,site);
        Lens.Near=.05f;AddChild(Lens);Aim();
    }
    private void Aim()
    {
        near=Mathf.MoveToward(near,Night ? 1 : 0,.004f);float k=Mathf.SmoothStep(0,1,near);
        Lens.Position=new(.20f+.05f*Mathf.Sin(clock*.23f)+.35f*k,1.18f+.02f*Mathf.Sin(clock*.31f),4.95f-.35f*k);if(Skyward)up=Mathf.MoveToward(up,1,.0035f);float sky=Skyward ? Mathf.SmoothStep(0,1,up) : 0;Lens.LookAt(At(.20f+.45f*k,-.35f,.80f+1.75f*sky));
    }
    internal void Film(Camera3D like){Lens.Far=like.Far;Lens.CullMask=like.CullMask;Lens.Environment=like.Environment;Lens.Attributes=like.Attributes;Lens.MakeCurrent();}
    public override void _Process(double delta)
    {
        clock+=(float)delta;Aim();
        foreach(var lamp in lamps)lamp.LightEnergy=(.05f+.95f*MeadowNight.Dark)*(Night ? .35f : 1)*(.94f+.06f*Mathf.Sin(clock*7+lamp.GetIndex()));
        if(tentLight!=null)tentLight.LightEnergy=Mathf.MoveToward(tentLight.LightEnergy,Night ? 1.1f : 0,(float)delta);
        if(rain!=null){bool pours=MeadowWeather.Rain>.15f;if(rain.Emitting!=pours)rain.Emitting=pours;}
    }

    // ---- The country round it ----
    private void Ground(CampKind kind)
    {
        var (one,two,bare)=kind switch { CampKind.Shore=>("d6bf8f","c9ae7a","dcc79a"),CampKind.Mountain=>("77835a","8a8268","8d7c62"),CampKind.Snow=>("eaf0f5","d6e2ec","c9cdd0"),CampKind.Ruins=>("9a9682","868370","8f8a76"),_=>("667c42","57703a","8a7350") };
        var skin=new ShaderMaterial { Shader=new Shader { Code="""
            shader_type spatial;
            uniform vec3 one : source_color; uniform vec3 two : source_color; uniform vec3 bare : source_color; uniform float slabs = 0.0;
            varying vec3 at;
            void vertex(){ at=VERTEX; }
            float hash(vec2 p){ p=fract(p*vec2(123.34,345.45)); p+=dot(p,p+34.345); return fract(p.x*p.y); }
            float noise(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.0-2.0*f); return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y); }
            void fragment(){
                vec2 p=at.xz; float n=noise(p*1.7)*.6+noise(p*6.0)*.3+noise(p*19.0)*.1; vec3 c=mix(one,two,smoothstep(.3,.7,n));
                float worn=1.0-smoothstep(1.0,2.5,length(p*vec2(.62,.95))+noise(p*2.6)*.8); c=mix(c,bare*(.92+.14*noise(p*13.0)),worn*(1.0-slabs));
                vec2 g=p*vec2(.85,1.1)+vec2(floor(p.y*1.1)*.37,0.0); vec2 f=abs(fract(g)-.5); float joint=smoothstep(.45,.485,max(f.x,f.y)+.02*noise(p*9.0)); c=mix(c,c*(.90+.2*hash(floor(g))),slabs); c=mix(c,vec3(.13,.16,.08),joint*slabs*.8);
                c*=1.0-.55*(1.0-smoothstep(.25,.62,length(p))); ALBEDO=c; ROUGHNESS=.95; SPECULAR=.15;
            }
            """ } };
        skin.SetShaderParameter("one",new Color(one));skin.SetShaderParameter("two",new Color(two));skin.SetShaderParameter("bare",new Color(bare));skin.SetShaderParameter("slabs",kind==CampKind.Ruins ? 1f : 0f);
        float back=kind switch { CampKind.Shore=>8.5f,CampKind.Mountain=>8,_=>42 };
        Piece(new PlaneMesh { Size=new(90,back+12),CenterOffset=new(0,0,(12-back)/2) },skin,Transform3D.Identity,false);
    }
    private void Tufts(CampKind kind)
    {
        if(kind is CampKind.Snow)return;
        var random=new Random(21);var blades=new SurfaceTool();blades.Begin(Mesh.PrimitiveType.Triangles);
        var tint=new Color(kind switch { CampKind.Shore=>"a9a566",CampKind.Mountain=>"7f8a55",CampKind.Ruins=>"6f8450",_=>"6f8f45" });int count=kind switch { CampKind.Shore=>150,CampKind.Mountain=>900,CampKind.Ruins=>420,_=>2600 };
        for(int i=0;i<count;i++)
        {
            float x=((float)random.NextDouble()-.5f)*13,z=2.9f-(float)random.NextDouble()*10.5f;if(new Vector2(x*.62f,z*.95f).Length()<1.75f)continue;
            float tall=(.07f+.12f*(float)random.NextDouble())*(z<-3 ? 1.6f : z>1.9f ? .6f : 1),turn=(float)random.NextDouble()*Mathf.Tau;
            for(int b=0;b<4;b++)
            {
                float a=turn+b*1.6f;var foot=new Vector3(x+.03f*Mathf.Cos(a*2),0,z+.03f*Mathf.Sin(a*2));var side=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.010f;var tip=foot+new Vector3(Mathf.Sin(a)*.05f,tall*(.7f+.1f*b),Mathf.Cos(a)*.05f);
                var low=tint.Darkened(.30f+.1f*(float)random.NextDouble());foreach(var (p,c) in new[]{(foot-side,low),(foot+side,low),(tip,tint.Lightened(.10f))}){blades.SetNormal(Vector3.Up);blades.SetColor(c);blades.AddVertex(p);}
            }
        }
        Piece(blades.Commit(),new StandardMaterial3D { VertexColorUseAsAlbedo=true,VertexColorIsSrgb=true,Roughness=1,MetallicSpecular=0,CullMode=BaseMaterial3D.CullModeEnum.Disabled },Transform3D.Identity,false);
    }
    private void Backdrop(CampSite site)
    {
        var random=new Random(site.Id.Length*31+(int)site.X);float R(float low,float high)=>low+(high-low)*(float)random.NextDouble();
        void Hill(float x,float z,float wide,float high,string color)=>Piece(new SphereMesh { Radius=1,Height=2,RadialSegments=36,Rings=14 },Skin(color),new(Basis.Identity.Scaled(new(wide,high,wide*.45f)),new(x,-.4f,z)),false);
        void Grow((Mesh Trunk,Mesh Crown) tree,Material bark,string leaf,float x,float z,float size)
        {
            var pose=new Transform3D(new Basis(Vector3.Up,R(0,6)).Scaled(Vector3.One*size),new(x,-.03f,z));Piece(tree.Trunk,bark,pose);Piece(tree.Crown,NatureModels.Foliage(new Color(leaf).Lerp(new Color("8fa45a"),R(0,.25f))),pose);
        }
        void Peak(float x,float z,float wide,float high,string stone,float snow)
        {
            Piece(new CylinderMesh { TopRadius=0,BottomRadius=wide,Height=high,RadialSegments=9,Rings=1 },Skin(stone),new(new Basis(Vector3.Up,x),new(x,high/2-3,z)),false);
            if(snow>0)Piece(new CylinderMesh { TopRadius=0,BottomRadius=wide*snow*1.03f,Height=high*snow,RadialSegments=9,Rings=1 },Skin("f1f5f8"),new(new Basis(Vector3.Up,x),new(x,high-high*snow/2-2.94f,z)),false);
        }
        switch(site.Kind)
        {
            case CampKind.Forest:
            {
                bool birch=site.Area==WorldCatalog.Birches;Material bark=birch ? Skin("ded9cc") : GardenSurfaceMaterials.Bark;var kinds=birch ? new[]{NatureModels.Tree(1,377),NatureModels.Tree(1,412)} : new[]{NatureModels.Tree(0,154),NatureModels.Tree(1,377),NatureModels.Tree(0,911)};
                // Two trees near, a wood behind them.
                Grow(kinds[0],bark,"5d8a45",-4.4f,-4.6f,.62f);Grow(kinds[1],bark,"6a9448",4.3f,-5.2f,.62f);
                for(int i=0;i<26;i++)Grow(kinds[i%kinds.Length],bark,birch ? "8fae58" : "55803f",-19+i*1.55f+R(-.6f,.6f),-8.5f-(i*7%5)*2.4f+R(-.8f,.8f),R(.62f,.92f));
                for(int i=0;i<9;i++){var bush=NatureModels.Understory(i%3);Piece(bush,NatureModels.Foliage(new("5f8a48")),new(new Basis(Vector3.Up,R(0,6)).Scaled(Vector3.One*R(.8f,1.4f)),new(-6+i*1.5f+R(-.4f,.4f),0,-4.8f-R(0,2.5f))));}
                Hill(-16,-36,26,4.2f,"55744a");Hill(18,-39,30,3.4f,"5f7d54");break;
            }
            case CampKind.Shore:
            {
                var sea=new ShaderMaterial { Shader=new Shader { Code="""
                    shader_type spatial;
                    varying vec3 at;
                    void vertex(){ at=VERTEX; }
                    void fragment(){
                        float far=clamp((-at.z-8.0)/40.0,0.0,1.0); float w=sin(at.x*.9+at.z*2.6+TIME*.9)+sin(at.x*-1.7+at.z*4.1-TIME*1.3)*.6+sin(at.x*3.9+TIME*2.0)*.25;
                        vec3 c=mix(vec3(.20,.52,.53),vec3(.06,.22,.34),pow(far,.45)); c+=vec3(.10,.13,.13)*smoothstep(1.1,1.8,w)*(1.0-far*.6);
                        float edge=-8.35+.35*sin(TIME*.55+at.x*.12)+.10*sin(at.x*1.4); float foam=1.0-smoothstep(0.0,.28,abs(at.z-edge)); c=mix(c,vec3(.86,.92,.90),foam*.85);
                        ALBEDO=c; ROUGHNESS=.22; SPECULAR=.45; ALPHA=smoothstep(edge+.12,edge-.12,at.z);
                    }
                    """ } };
                Piece(new PlaneMesh { Size=new(300,230),CenterOffset=new(0,0,-122),SubdivideDepth=2 },sea,new(Basis.Identity,Vector3.Up*.02f),false);
                Piece(new PlaneMesh { Size=new(90,3),CenterOffset=new(0,0,-9.5f) },Skin("b79c69"),new(new Basis(Vector3.Right,-.03f),new(0,-.27f,0)),false);
                Grow(NatureModels.Palm(23),GardenSurfaceMaterials.Bark,"5f9650",-4.7f,-4.3f,.62f);Grow(NatureModels.Palm(57),GardenSurfaceMaterials.Bark,"6a9b52",4.9f,-5.0f,.58f);
                Hill(-34,-60,20,5,"6f8a68");Hill(38,-75,24,7,"78907a");for(int i=0;i<5;i++)Piece(NatureModels.Rock(40+i),NatureModels.StoneMaterial(),new(new Basis(Vector3.Up,R(0,6)).Scaled(new(R(.6f,1.3f),R(.4f,.8f),R(.6f,1.1f))),new(-9+i*4.4f,-.1f,-11-R(0,5))));break;
            }
            case CampKind.Mountain:
                Peak(-22,-52,20,27,"7c8288",.36f);Peak(6,-66,25,36,"858b92",.42f);Peak(30,-50,18,22,"757b80",.30f);Peak(-46,-60,22,24,"838990",.34f);Peak(52,-68,26,30,"8a9097",.38f);
                Hill(-12,-34,22,3.2f,"5e7550");Hill(20,-30,20,2.4f,"68805a");
                for(int i=0;i<8;i++)Piece(NatureModels.Rock(60+i),NatureModels.StoneMaterial(),new(new Basis(Vector3.Up,R(0,6)).Scaled(new(R(.7f,1.5f),R(.6f,1.3f),R(.6f,1.2f))),new(-6.5f+i*1.9f,-.1f,-6.1f-R(0,1.6f))));break;
            case CampKind.Snow:
            {
                var pines=new[]{SnowPass.Pine(3),SnowPass.Pine(8)};var wood=GardenSurfaceMaterials.Bark;
                void Spruce(float x,float z,float size,int kind){var (w,g,s)=pines[kind%2];var pose=new Transform3D(new Basis(Vector3.Up,R(0,6)).Scaled(Vector3.One*size),new(x,0,z));Piece(w,wood,pose);Piece(g,new StandardMaterial3D { AlbedoColor=new("3d6350"),VertexColorUseAsAlbedo=true,Roughness=1,CullMode=BaseMaterial3D.CullModeEnum.Disabled },pose);Piece(s,new StandardMaterial3D { AlbedoColor=new("eef4f9"),Roughness=.9f,CullMode=BaseMaterial3D.CullModeEnum.Disabled },pose);}
                Spruce(-4.4f,-4.7f,.62f,0);Spruce(4.4f,-5.0f,.66f,1);for(int i=0;i<18;i++)Spruce(-17+i*2+R(-.6f,.6f),-9-(i*5%4)*2.6f,R(.7f,1.1f),i);
                Peak(-24,-54,22,26,"8d99a4",.62f);Peak(10,-64,26,34,"97a3ae",.66f);Peak(38,-56,22,25,"8d99a4",.60f);Hill(-10,-30,24,3.4f,"dfe8f0");Hill(20,-28,22,2.6f,"e6eef4");break;
            }
            case CampKind.Ruins:
            {
                // The ribs of the old greenhouse, some of its glass, beds gone wild and the wood behind.
                var iron=Skin("4d6158",.6f);var glass=new StandardMaterial3D { AlbedoColor=new(.70f,.84f,.80f,.16f),Transparency=BaseMaterial3D.TransparencyEnum.Alpha,Roughness=.12f,CullMode=BaseMaterial3D.CullModeEnum.Disabled };
                void Rod(Vector3 a,Vector3 b,float r){var line=b-a;Piece(new CylinderMesh { TopRadius=r,BottomRadius=r,Height=line.Length(),RadialSegments=7 },iron,new(new Basis(new Quaternion(Vector3.Up,line.Normalized())),(a+b)*.5f));}
                for(int i=-4;i<=4;i++)
                {
                    float x=i*1.9f;Rod(new(x,0,-6.6f),new(x,3.2f,-6.6f),.045f);Rod(new(x,3.2f,-6.6f),new(x,4.6f,-3.6f),.035f);
                    if(i<4){foreach(float y in new[]{1.05f,2.1f,3.2f})Rod(new(x,y,-6.6f),new(x+1.9f,y,-6.6f),.022f);Rod(new(x,4.6f,-3.6f),new(x+1.9f,4.6f,-3.6f),.03f);if((i+4)%3!=1)Piece(new QuadMesh { Size=new(1.85f,2.1f) },glass,new(Basis.Identity,new(x+.95f,2.12f,-6.6f)),false);}
                }
                foreach(float x in new[]{-5.0f,4.6f}){Piece(new BoxMesh { Size=new(3.0f,.45f,1.1f) },Skin("8b8873"),Pose(x,-5.2f,0,.22f));for(int i=0;i<7;i++)Piece(NatureModels.Understory(i%3),NatureModels.Foliage(new("6c8f50")),new(new Basis(Vector3.Up,R(0,6)).Scaled(Vector3.One*R(.5f,.9f)),new(x-1.2f+i*.4f,.42f,-5.2f+R(-.3f,.3f))));}
                var trees=new[]{NatureModels.Tree(0,154),NatureModels.Tree(1,377)};for(int i=0;i<16;i++)Grow(trees[i%2],GardenSurfaceMaterials.Bark,"5b8446",-17+i*2.2f+R(-.6f,.6f),-10-(i*5%4)*2.2f,R(.65f,.95f));break;
            }
        }
    }
    // Drops behind the shelter and at its sides; under the cloth it stays dry.
    private void Weather()
    {
        rain=new CpuParticles3D { Amount=420,Lifetime=.62f,Emitting=false,LocalCoords=true,EmissionShape=CpuParticles3D.EmissionShapeEnum.Box,EmissionBoxExtents=new(7,.2f,2.6f),Position=new(0,4.6f,-4.2f),Direction=Vector3.Down,Spread=1,InitialVelocityMin=7,InitialVelocityMax=8,Gravity=Vector3.Zero,
            Mesh=new QuadMesh { Size=new(.008f,.30f) },MaterialOverride=new StandardMaterial3D { AlbedoColor=new(.80f,.88f,.94f,.42f),Transparency=BaseMaterial3D.TransparencyEnum.Alpha,ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,BillboardMode=BaseMaterial3D.BillboardModeEnum.FixedY },CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(rain);
    }
    // A cloth on four poles, slanting to the back: the fire goes on burning in the rain.
    private void Shelter(string cloth,string edge)
    {
        under=roof=new Node3D { Name="Shelter" };AddChild(roof);
        var wood=Skin("6d5236");var corners=new Vector3[4];int k=0;
        foreach(var (x,z,y) in new[]{(-2.15f,-1.42f,1.58f),(2.40f,-1.42f,1.50f),(2.46f,.52f,2.02f),(-2.20f,.52f,2.08f)})
        {
            Piece(new CylinderMesh { TopRadius=.018f,BottomRadius=.026f,Height=y+.08f,RadialSegments=8 },wood,Pose(x,z,0,(y+.08f)/2));corners[k++]=new(x,y,z);
            var foot=new Vector3(x*1.25f,.01f,z<0 ? z-.55f : z+.35f);var top=new Vector3(x,y,z);var line=foot-top;Piece(new CylinderMesh { TopRadius=.005f,BottomRadius=.005f,Height=line.Length(),RadialSegments=4 },Skin("b8ac90"),new(new Basis(new Quaternion(Vector3.Up,line.Normalized())),(foot+top)*.5f),false);
        }
        var tool=new SurfaceTool();tool.Begin(Mesh.PrimitiveType.Triangles);const int n=12;var light=new Color(cloth);var dark=new Color(edge);
        Vector3 On(float u,float v)=>corners[0].Lerp(corners[1],u).Lerp(corners[3].Lerp(corners[2],u),v)+Vector3.Down*(.13f*Mathf.Sin(u*Mathf.Pi)*(.35f+.65f*Mathf.Sin(v*Mathf.Pi))+.03f*Mathf.Sin(u*Mathf.Pi*2)*Mathf.Sin(v*Mathf.Pi));
        for(int i=0;i<n;i++)for(int j=0;j<n;j++)
        {
            float a=(float)i/n,b=(i+1f)/n,c=(float)j/n,d=(j+1f)/n;var color=i is 0 or n-1 || j is 0 or n-1 ? dark : light.Lerp(dark,.12f*((i*5+j*3)%3));
            foreach(var p in new[]{On(a,c),On(b,c),On(b,d),On(a,c),On(b,d),On(a,d)}){tool.SetColor(color);tool.SetSmoothGroup(0);tool.AddVertex(p);}
        }
        tool.GenerateNormals();Piece(tool.Commit(),new StandardMaterial3D { VertexColorUseAsAlbedo=true,VertexColorIsSrgb=true,Roughness=.95f,MetallicSpecular=.08f,CullMode=BaseMaterial3D.CullModeEnum.Disabled,BacklightEnabled=true,Backlight=light.Darkened(.55f) },Transform3D.Identity);
    }

    // ---- Tents ----
    private static Node3D Tent(Transform3D at,float width,float height,float length,Color cloth,Color stripe,Color inside,CampKind kind)
    {
        var tent=new Node3D { Name="Tent",Transform=at };const int U=8,V=16;
        // One half of the cloth hangs from the ridge to the ground and gives way a little in the middle.
        Vector3 On(float side,float u,float v)
        {
            float sag=.055f*height*Mathf.Sin(u*Mathf.Pi)*(.65f+.35f*Mathf.Cos(v*Mathf.Tau*2)),ridge=-.045f*height*Mathf.Sin(v*Mathf.Pi);
            return new(side*(u*width*.5f-sag*.8f),height*(1-u)+ridge*(1-u)-sag*.6f-.02f*u,(v-.5f)*length*(1+.05f*u));
        }
        var tool=new SurfaceTool();tool.Begin(Mesh.PrimitiveType.Triangles);
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color){foreach(var p in new[]{a,b,c,a,c,d}){tool.SetColor(color);tool.AddVertex(p);}}
        foreach(float side in new[]{-1f,1f})
            for(int v=0;v<V;v++)for(int u=0;u<U;u++)
            {
                var color=v is 0 or V-1 ? stripe : cloth.Lerp(stripe,.10f*((v*7+u*3)%4)/3f);float a=(float)u/U,b=(float)(u+1)/U,c=(float)v/V,d=(float)(v+1)/V;
                if(side<0)Quad(On(side,a,c),On(side,a,d),On(side,b,d),On(side,b,c),color);else Quad(On(side,a,d),On(side,a,c),On(side,b,c),On(side,b,d),color);
            }
        // The back wall, and in front two flaps tied to the sides.
        for(int u=0;u<U;u++){float a=(float)u/U,b=(float)(u+1)/U;Quad(On(1,a,0),On(-1,a,0),On(-1,b,0),On(1,b,0),cloth.Darkened(.12f));}
        foreach(float side in new[]{-1f,1f})
        {
            var top=new Vector3(side*.012f*width,height*.965f,length*.5f);var foot=On(side,1,1);var near=new Vector3(side*width*.30f,0,length*.5f+.10f);var tie=new Vector3(side*width*.335f,height*.40f,length*.5f+.05f);
            var edge=On(side,.6f,1);Color flap=stripe.Darkened(.04f);
            void Tri(Vector3 a,Vector3 b,Vector3 c){foreach(var p in side<0 ? new[]{a,b,c} : new[]{a,c,b}){tool.SetColor(flap);tool.AddVertex(p);}}
            Tri(top,edge,tie);Tri(tie,edge,foot);Tri(tie,foot,near);
        }
        tool.GenerateNormals();var skin=new StandardMaterial3D { VertexColorUseAsAlbedo=true,VertexColorIsSrgb=true,Roughness=.95f,MetallicSpecular=.1f,CullMode=BaseMaterial3D.CullModeEnum.Disabled };
        tent.AddChild(new MeshInstance3D { Mesh=tool.Commit(),MaterialOverride=skin });
        void Part(Mesh mesh,Color color,Transform3D pose)=>tent.AddChild(new MeshInstance3D { Mesh=mesh,MaterialOverride=new StandardMaterial3D { AlbedoColor=color,Roughness=.9f },Transform=pose });
        Part(new BoxMesh { Size=new(width*.90f,.03f,length*.94f) },inside,new(Basis.Identity,Vector3.Up*.015f));
        Part(new BoxMesh { Size=new(width*.42f,.10f,length*.70f) },stripe.Lerp(inside,.25f),new(Basis.Identity,new(0,.07f,-.04f*length)));
        Part(new SphereMesh { Radius=.13f*width,Height=.13f*width,RadialSegments=16,Rings=8 },stripe,new(Basis.Identity.Scaled(new(1.3f,.7f,.8f)),new(0,.15f,-.32f*length)));
        var wood=new Color("7a5a3a");foreach(float end in new[]{-.5f,.5f})Part(new CylinderMesh { TopRadius=.022f,BottomRadius=.028f,Height=height*1.10f,RadialSegments=10 },wood,new(Basis.Identity,new(0,height*.53f,end*length)));
        // Ropes and pegs.
        foreach(float side in new[]{-1f,1f})foreach(float end in new[]{-.42f,.42f})
        {
            var from=On(side,.45f,end+.5f);var to=new Vector3(side*(width*.5f+.30f),.02f,end*length*1.12f);var line=to-from;
            Part(new CylinderMesh { TopRadius=.006f,BottomRadius=.006f,Height=line.Length(),RadialSegments=5 },new("e8dfc6"),new(new Basis(new Quaternion(Vector3.Up,line.Normalized())),(from+to)*.5f));
            Part(new CylinderMesh { TopRadius=.018f,BottomRadius=.01f,Height=.12f,RadialSegments=6 },wood,new(new Basis(Vector3.Back,-side*.35f),to+Vector3.Up*.03f));
        }
        if(kind==CampKind.Snow)
            for(int i=0;i<9;i++)
            {
                // Snow has settled on the ridge and slides down the cloth.
                float v=(i+.5f)/9;var p=On(i%2==0 ? 1 : -1,.05f+.05f*(i%3),v);Part(new SphereMesh { Radius=.15f,Height=.30f,RadialSegments=14,Rings=7 },new("f4f8fc"),new(Basis.Identity.Scaled(new(1.0f,.42f,1.25f)),p with { X=p.X*.6f }+Vector3.Up*.015f));
            }
        return tent;
    }
    // ---- Small things ----
    private void Lamp(float x,float z,float up)
    {
        var wood=Skin("6d5236");var pole=Pose(x,z);
        // On a cord from the edge of the shelter.
        var hang=pole*new Vector3(0,up,0);Piece(new CylinderMesh { TopRadius=.005f,BottomRadius=.005f,Height=.30f,RadialSegments=5 },wood,new(Basis.Identity,hang+Vector3.Up*.21f),false);var glass=new StandardMaterial3D { AlbedoColor=new("ffdf9a"),EmissionEnabled=true,Emission=new("ffb95a"),EmissionEnergyMultiplier=.55f,Roughness=.4f };
        Piece(new CylinderMesh { TopRadius=.055f,BottomRadius=.055f,Height=.10f,RadialSegments=12 },glass,new(Basis.Identity,hang),false);
        foreach(float y in new[]{-.062f,.062f})Piece(new CylinderMesh { TopRadius=y>0 ? .03f : .068f,BottomRadius=y>0 ? .070f : .06f,Height=.026f,RadialSegments=12 },Skin("4a4238"),new(Basis.Identity,hang+Vector3.Up*y),false);
        var light=new OmniLight3D { LightColor=new("ffc476"),OmniRange=3.6f,OmniAttenuation=1.4f,LightEnergy=.1f,ShadowEnabled=false,Position=hang };AddChild(light);lamps.Add(light);
    }
    private void Pack()
    {
        // A rucksack against the stone, a rolled mat on it, a pot by the fire and a bottle.
        var side=new Vector3(-1.55f,0,-.42f);var lean=new Basis(Vector3.Up,.5f)*new Basis(Vector3.Right,-.18f);
        Piece(new CapsuleMesh { Radius=.18f,Height=.50f,RadialSegments=16,Rings=6 },Skin("6f5a3c"),new(lean.Scaled(new(1,1,.8f)),side+Vector3.Up*.24f));Piece(new BoxMesh { Size=new(.22f,.15f,.09f) },Skin("87704c"),new(lean,side+new Vector3(.06f,.17f,.12f)));
        Piece(new CylinderMesh { TopRadius=.075f,BottomRadius=.075f,Height=.42f,RadialSegments=14 },Skin("5f6b62"),new(lean*new Basis(Vector3.Back,Mathf.Pi/2),side+Vector3.Up*.52f));
        var pot=new Vector3(.66f,0,-.02f);var iron=Skin("3d4043",.5f);Piece(new SphereMesh { Radius=.12f,Height=.20f,RadialSegments=18,Rings=9 },iron,new(Basis.Identity,pot+Vector3.Up*.10f));
        Piece(new CylinderMesh { TopRadius=.035f,BottomRadius=.07f,Height=.03f,RadialSegments=12 },iron,new(Basis.Identity,pot+Vector3.Up*.20f));Piece(new CylinderMesh { TopRadius=.012f,BottomRadius=.022f,Height=.13f,RadialSegments=8 },iron,new(new Basis(Vector3.Back,-.9f),pot+new Vector3(.13f,.13f,0)));
        // The camp's wood and water, as much as there is.
        for(int i=0;i<CampStock.Most;i++)logs.Add(Piece(new CylinderMesh { TopRadius=.045f,BottomRadius=.05f,Height=.48f,RadialSegments=9 },Skin(i%2==0 ? "6b4f35" : "7c5f41"),new(new Basis(Vector3.Up,.12f*(i%3))*new Basis(Vector3.Back,Mathf.Pi/2),new(-.42f+.01f*i,.05f+(i/3)*.085f,-1.05f+(i%3)*.10f+(i/3)*.05f))));
        var tin=Skin("7d8789",.45f);var stand=new Vector3(-.02f,0,-1.0f);Piece(new CylinderMesh { TopRadius=.13f,BottomRadius=.10f,Height=.22f,RadialSegments=18,CapTop=false },new StandardMaterial3D { AlbedoColor=new("7d8789"),Roughness=.45f,Metallic=.3f,CullMode=BaseMaterial3D.CullModeEnum.Disabled },new(Basis.Identity,stand+Vector3.Up*.11f));Piece(new TorusMesh { InnerRadius=.122f,OuterRadius=.138f,Rings=20,RingSegments=6 },tin,new(Basis.Identity,stand+Vector3.Up*.22f));
        water=Piece(new CylinderMesh { TopRadius=.12f,BottomRadius=.12f,Height=.01f,RadialSegments=18 },Skin("5f93a8",.08f),new(Basis.Identity,stand+Vector3.Up*.18f),false);
        // The big pot on its rod over the fire, only while something cooks.
        cooking=new Node3D { Visible=false };AddChild(cooking);void Hang(Mesh mesh,Material skin,Transform3D at)=>cooking.AddChild(new MeshInstance3D { Mesh=mesh,MaterialOverride=skin,Transform=at });
        foreach(float x in new[]{-.62f,.62f})Hang(new CylinderMesh { TopRadius=.018f,BottomRadius=.024f,Height=1.02f,RadialSegments=8 },Skin("6d5236"),new(new Basis(Vector3.Back,-x*.06f),new(x,.51f,0)));
        Hang(new CylinderMesh { TopRadius=.016f,BottomRadius=.016f,Height=1.34f,RadialSegments=8 },iron,new(new Basis(Vector3.Back,Mathf.Pi/2),new(0,1.0f,0)));Hang(new CylinderMesh { TopRadius=.005f,BottomRadius=.005f,Height=.24f,RadialSegments=5 },iron,new(Basis.Identity,new(0,.88f,0)));
        Hang(new CylinderMesh { TopRadius=.19f,BottomRadius=.15f,Height=.20f,RadialSegments=22 },iron,new(Basis.Identity,new(0,.66f,0)));Hang(new CylinderMesh { TopRadius=.172f,BottomRadius=.172f,Height=.01f,RadialSegments=22 },Skin("b9703c",.4f),new(Basis.Identity,new(0,.765f,0)));
        if(DisplayServer.GetName()!="headless")cooking.AddChild(new CpuParticles3D { Amount=16,Lifetime=1.8f,Position=new(0,.80f,0),EmissionShape=CpuParticles3D.EmissionShapeEnum.Sphere,EmissionSphereRadius=.10f,Direction=Vector3.Up,Spread=14,Gravity=Vector3.Up*.10f,InitialVelocityMin=.10f,InitialVelocityMax=.22f,ScaleAmountMin=.6f,ScaleAmountMax=1.4f,Mesh=new SphereMesh { Radius=.05f,Height=.10f,RadialSegments=8,Rings=4 },MaterialOverride=new StandardMaterial3D { AlbedoColor=new(1,1,1,.13f),Transparency=BaseMaterial3D.TransparencyEnum.Alpha,ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded },CastShadow=GeometryInstance3D.ShadowCastingSetting.Off });
    }
    private void Decor(CampKind kind)
    {
        var random=new Random(7);float R(float low,float high)=>low+(high-low)*(float)random.NextDouble();
        void Rock(float x,float z,float size,string color,float flat=.7f)=>Piece(new SphereMesh { Radius=size,Height=size*2,RadialSegments=12,Rings=6 },Skin(color),new(new Basis(Vector3.Up,R(0,6)).Scaled(new(1.15f,flat,.95f)),new(x,size*flat*.35f,z)));
        void Log(float x,float z,float yaw,float length,float r,string bark,float up=0)
        {
            var at=Pose(x,z,yaw,r+up);var lying=new Transform3D(at.Basis*new Basis(Vector3.Back,Mathf.Pi/2),at.Origin);Piece(new CylinderMesh { TopRadius=r*.94f,BottomRadius=r,Height=length,RadialSegments=12 },Skin(bark),lying);
            foreach(float end in new[]{-.5f,.5f})Piece(new CylinderMesh { TopRadius=r*.80f,BottomRadius=r*.80f,Height=.012f,RadialSegments=12 },Skin("d9b98a"),lying.TranslatedLocal(Vector3.Up*end*(length+.01f)),false);
        }
        void Find(string name,float x,float z,float yaw,float scale){if(MeadowFindArt.Has(name)){var item=new Node3D { Transform=Pose(x,z,yaw) };AddChild(item);MeadowFindArt.Attach(item,name,new(Basis.Identity.Scaled(Vector3.One*scale),Vector3.Zero));}}
        switch(kind)
        {
            case CampKind.Forest:Find("mushroom-ring",3.15f,-.9f,.4f,.6f);Log(-3.1f,-.55f,.5f,.9f,.13f,"5f4a33");Rock(3.2f,1.3f,.16f,"7f857f");break;
            case CampKind.Shore:Log(3.05f,.55f,.7f,1.0f,.07f,"b9a88a");foreach(var (x,z) in new[]{(-2.7f,1.9f),(2.7f,1.8f),(-.9f,2.2f)})Piece(new SphereMesh { Radius=.05f,Height=.10f,RadialSegments=14,Rings=7 },Skin(x>0 ? "d9bfae" : "e6dcc6",.6f),new(new Basis(Vector3.Up,x).Scaled(new(1,.42f,.8f)),new(x,.015f,z)),false);break;
            case CampKind.Mountain:Rock(-3.1f,-.5f,.34f,"85837d");Rock(3.1f,-1.1f,.40f,"7f7d77");Rock(2.95f,1.35f,.13f,"938f86");foreach(float up in new[]{.03f,.07f})Piece(new TorusMesh { InnerRadius=.11f,OuterRadius=.17f,Rings=22,RingSegments=8 },Skin("a28b56"),Pose(-2.55f,.25f,0,up));break;
            case CampKind.Snow:foreach(var (x,z,size) in new[]{(-3.3f,-.9f,.55f),(3.3f,-1.2f,.60f),(-3.2f,1.4f,.36f),(3.4f,1.1f,.34f)})Rock(x,z,size,"f1f6fb",.42f);break;
            case CampKind.Ruins:
                foreach(var (x,z,up,lie) in new[]{(-3.2f,-.7f,.24f,false),(3.15f,.9f,.24f,true)})
                {
                    var at=Pose(x,z,.5f,up);if(lie)at=new(at.Basis*new Basis(Vector3.Back,Mathf.Pi/2),at.Origin);
                    Piece(new CylinderMesh { TopRadius=.25f,BottomRadius=.26f,Height=.46f,RadialSegments=14 },Skin("b5ae98"),at);
                }
                break;
        }
    }
}
