using System;
using System.Collections.Generic;
using Godot;

namespace Mori;

// What the travellers put up for one rest: two tents, mats, a stone to sit on, lamps and a few things that belong to
// this kind of country. It is built when the camp begins and taken away with it; the fire stays.
internal sealed partial class CampStage : Node3D
{
    internal Camera3D Lens { get; }=new() { Name="CampCamera",Fov=44 };
    internal Vector3 Seat { get; private set; }
    internal const float SeatHeight=.36f;
    internal int Tents { get; private set; }
    private readonly List<(Vector3 At,float Room)> pitched=new();
    internal bool InTheWay(Vector3 p)=>pitched.Exists(t=>ExpeditionCompanion.Flat(t.At,p)<t.Room) || ExpeditionCompanion.Flat(Seat,p)<.55f;
    private readonly List<OmniLight3D> lamps=new();
    private ExpeditionNavigation nav=null!;
    private Vector3 centre;
    private Basis turn;
    private float clock;
    private Vector3 eye,look;

    internal static CampStage Build(Node3D world,CampSite site,Vector3 fire,ExpeditionNavigation nav)
    {
        var stage=new CampStage { Name="CampStage" };world.AddChild(stage);stage.nav=nav;stage.centre=fire;stage.turn=new(Vector3.Up,site.Yaw);
        stage.Fill(site);return stage;
    }
    private Vector3 At(float x,float z,float up=0){var p=centre+turn*new Vector3(x,0,z);p.Y=nav.Height(p.X,p.Z)+up;return p;}
    private Transform3D Pose(float x,float z,float yaw=0,float up=0)=>new(turn*new Basis(Vector3.Up,yaw),At(x,z,up));
    private static StandardMaterial3D Skin(string color,float rough=.92f)=>new() { AlbedoColor=new(color),Roughness=rough,MetallicSpecular=.18f };
    private MeshInstance3D Piece(Mesh mesh,Material skin,Transform3D at,bool shadow=true)
    {
        var item=new MeshInstance3D { Mesh=mesh,MaterialOverride=skin,Transform=at,CastShadow=shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off };AddChild(item);return item;
    }
    private void Solid(Shape3D shape,Transform3D at){var body=new StaticBody3D { Transform=at };body.SetMeta("no_step",true);body.AddChild(new CollisionShape3D { Shape=shape });AddChild(body);}

    private void Fill(CampSite site)
    {
        var (cloth,stripe,inside)=site.Kind switch
        {
            CampKind.Shore=>("4f94a8","f4ecd6","2f5a66"),CampKind.Mountain=>("d9793a","f2c98a","7a3f22"),CampKind.Snow=>("b5443f","f0e3cf","6a2a2a"),CampKind.Ruins=>("b99a5e","e9dcb6","64502d"),_=>("6f9150","efe6c4","3c5232")
        };
        // The stone the hero sits on: to the left of the fire, never on a log or in it.
        foreach(var (x,z) in new[]{(-1.85f,.30f),(-1.75f,.75f),(-1.95f,-.20f),(-1.55f,1.15f),(-1.9f,1.0f)}){Seat=At(x,z);if(nav.Safe(Seat+Vector3.Up*.02f))break;}
        var stone=new SphereMesh { Radius=.36f,Height=.72f,RadialSegments=18,Rings=9 };var rock=Skin(site.Kind switch { CampKind.Shore=>"b8a98c",CampKind.Snow=>"98a3ab",CampKind.Ruins=>"b3ad97",_=>"8c918a" });
        Piece(stone,rock,new(new Basis(Vector3.Up,.6f).Scaled(new(1.08f,.92f,.95f)),Seat+Vector3.Up*(SeatHeight-.33f)));
        Piece(new CylinderMesh { TopRadius=.24f,BottomRadius=.27f,Height=.05f,RadialSegments=20 },Skin(stripe),new(turn,Seat+Vector3.Up*(SeatHeight+.005f)));
        // The hero's tent and the smaller one for the Pets, behind the fire where the ground is free.
        PlaceTent(new[]{(-2.0f,-4.3f,.22f),(-2.6f,-3.9f,.35f),(-1.4f,-4.6f,.12f),(-3.2f,-3.2f,.55f),(-1.0f,-5.0f,.1f)},1.95f,1.55f,2.4f,cloth,stripe,inside,site.Kind);
        PlaceTent(new[]{(1.95f,-4.35f,-.20f),(2.5f,-4.1f,-.3f),(1.5f,-4.6f,-.1f),(2.9f,-3.6f,-.5f),(1.0f,-5.0f,-.05f)},1.65f,1.05f,1.6f,stripe,cloth,inside,site.Kind);
        int mat=0;foreach(var (x,z) in CampLife.Beds)
        {
            var skin=Skin(new[]{"d98f73","7fa7b8","d8b95e"}[mat]);Piece(new CylinderMesh { TopRadius=.36f,BottomRadius=.38f,Height=.035f,RadialSegments=26 },skin,Pose(x,z,mat*.4f,.012f),false);
            Piece(new TorusMesh { InnerRadius=.30f,OuterRadius=.375f,Rings=26,RingSegments=8 },skin,Pose(x,z,mat*.4f,.022f),false);mat++;
        }
        Lamp(-2.75f,-1.35f,1.15f);Lamp(3.1f,-1.75f,1.0f);Flags(cloth,stripe);Pack();Decor(site.Kind);
        // The view of the camp: from in front of the fire, a little above a sitting person's eyes; nearer when a trunk is in the way.
        look=centre+turn*new Vector3(-.10f,.62f,-.65f);
        foreach(var (x,y,z) in new[]{(.55f,1.75f,6.4f),(1.3f,1.8f,6.1f),(-.5f,1.8f,6.2f),(2.1f,1.9f,5.7f),(.6f,1.9f,5.4f),(.4f,2.3f,4.9f)})
        {
            eye=centre+turn*new Vector3(x,0,z);eye.Y=Mathf.Max(centre.Y+y,nav.Height(eye.X,eye.Z)+.85f);
            var space=GetWorld3D().DirectSpaceState;bool Open(Vector3 to)=>space.IntersectRay(PhysicsRayQueryParameters3D.Create(to,eye,1)).Count==0;
            using var probe=new PhysicsShapeQueryParameters3D { Shape=new SphereShape3D { Radius=.45f },CollisionMask=1,Transform=new(Basis.Identity,eye) };
            if(space.IntersectShape(probe,1).Count==0 && Open(Seat+Vector3.Up*1.1f) && Open(centre+Vector3.Up*.9f) && Open(At(1.9f,0,.7f)))break;
        }
        AddChild(Lens);Aim();
    }
    private void Aim(){Lens.GlobalPosition=eye+turn*new Vector3(.05f*Mathf.Sin(clock*.23f),.03f*Mathf.Sin(clock*.31f),0);Lens.LookAt(look);}
    internal void Film(Camera3D like){Lens.Near=like.Near;Lens.Far=like.Far;Lens.CullMask=like.CullMask;Lens.Environment=like.Environment;Lens.Attributes=like.Attributes;Lens.MakeCurrent();}
    public override void _Process(double delta)
    {
        clock+=(float)delta;Aim();
        foreach(var lamp in lamps)lamp.LightEnergy=(.10f+1.15f*MeadowNight.Dark)*(.94f+.06f*Mathf.Sin(clock*7+lamp.GetIndex()));
    }

    // ---- Tents ----
    private void PlaceTent((float X,float Z,float Yaw)[] places,float width,float height,float length,string cloth,string stripe,string inside,CampKind kind)
    {
        int best=-1;float free=-1;
        for(int i=0;i<places.Length;i++)
        {
            var (x,z,yaw)=places[i];int ok=0,all=0;var way=new Basis(Vector3.Up,yaw);
            foreach(float a in new[]{-.5f,0,.5f})foreach(float b in new[]{-.5f,-.2f,.2f,.5f}){var by=way*new Vector3(a*width,0,b*length);all++;if(nav.Safe(At(x+by.X,z+by.Z,.02f)))ok++;}
            float share=(float)ok/all;if(share>free+.01f){free=share;best=i;}if(share>=1)break;
        }
        if(free<.6f)return; // no room for it here
        var (px,pz,turned)=places[best];var at=Pose(px,pz,turned);
        // It stands level on uneven ground: as high as the lower side allows.
        Tents++;pitched.Add((at.Origin,length*.5f+.45f));AddChild(Tent(at,width,height,length,new(cloth),new(stripe),new(inside),kind));
        Solid(new BoxShape3D { Size=new(width*.8f,height,length*.96f) },at.TranslatedLocal(Vector3.Up*height*.45f));
    }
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
                var color=v is 1 or 2 or V-3 or V-2 ? stripe : cloth;float a=(float)u/U,b=(float)(u+1)/U,c=(float)v/V,d=(float)(v+1)/V;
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
        Part(new SphereMesh { Radius=.045f,Height=.09f,RadialSegments=12,Rings=6 },stripe,new(Basis.Identity,new(0,height*1.10f,length*.5f)));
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
        var wood=Skin("6d5236");var pole=Pose(x,z);Piece(new CylinderMesh { TopRadius=.020f,BottomRadius=.028f,Height=up+.18f,RadialSegments=9 },wood,pole.TranslatedLocal(Vector3.Up*(up+.18f)*.5f));
        float inward=x<0 ? 1 : -1;Piece(new CylinderMesh { TopRadius=.012f,BottomRadius=.012f,Height=.26f,RadialSegments=7 },wood,new(pole.Basis*new Basis(Vector3.Back,Mathf.Pi/2),pole*new Vector3(inward*.11f,up+.13f,0)));
        var hang=pole*new Vector3(inward*.21f,up,0);var glass=new StandardMaterial3D { AlbedoColor=new("ffdf9a"),EmissionEnabled=true,Emission=new("ffb95a"),EmissionEnergyMultiplier=.55f,Roughness=.4f };
        Piece(new CylinderMesh { TopRadius=.055f,BottomRadius=.055f,Height=.10f,RadialSegments=12 },glass,new(Basis.Identity,hang),false);
        foreach(float y in new[]{-.062f,.062f})Piece(new CylinderMesh { TopRadius=y>0 ? .03f : .068f,BottomRadius=y>0 ? .070f : .06f,Height=.026f,RadialSegments=12 },Skin("4a4238"),new(Basis.Identity,hang+Vector3.Up*y),false);
        var light=new OmniLight3D { LightColor=new("ffc476"),OmniRange=3.6f,OmniAttenuation=1.4f,LightEnergy=.1f,ShadowEnabled=false,Position=hang };AddChild(light);lamps.Add(light);
    }
    // A cord with small flags between the lamp and the tents.
    private void Flags(string one,string two)
    {
        var a=At(-2.75f,-1.35f,1.30f);var b=At(-.2f,-3.9f,1.75f);var c=At(3.1f,-1.75f,1.15f);var cord=Skin("e8dfc6");
        Piece(new CylinderMesh { TopRadius=.02f,BottomRadius=.03f,Height=1.85f,RadialSegments=8 },Skin("6d5236"),new(Basis.Identity,At(-.2f,-3.9f,.9f)));
        void Hang(Vector3 from,Vector3 to)
        {
            const int count=9;Vector3 P(float k)=>from.Lerp(to,k)-Vector3.Up*.26f*Mathf.Sin(k*Mathf.Pi);
            for(int i=0;i<count;i++)
            {
                var p=P((float)i/count);var q=P((i+1f)/count);var line=q-p;Piece(new CylinderMesh { TopRadius=.004f,BottomRadius=.004f,Height=line.Length(),RadialSegments=4 },cord,new(new Basis(new Quaternion(Vector3.Up,line.Normalized())),(p+q)*.5f),false);
                var flag=new PrismMesh { Size=new(.13f,.15f,.006f) };var mid=(p+q)*.5f;float yaw=Mathf.Atan2(-line.Z,line.X);Piece(flag,Skin(new[]{one,two,"d98f73"}[i%3]),new(new Basis(Vector3.Up,yaw)*new Basis(Vector3.Right,Mathf.Pi),mid-Vector3.Up*.075f),false);
            }
        }
        Hang(a,b);Hang(b,c);
    }
    private void Pack()
    {
        // A rucksack against the stone and a kettle by the fire.
        var side=Seat+turn*new Vector3(-.52f,0,-.30f);side.Y=nav.Height(side.X,side.Z);var lean=turn*new Basis(Vector3.Up,.5f)*new Basis(Vector3.Right,-.18f);
        Piece(new CapsuleMesh { Radius=.16f,Height=.44f,RadialSegments=16,Rings=6 },Skin("8a6a44"),new(lean.Scaled(new(1,1,.8f)),side+Vector3.Up*.21f));Piece(new BoxMesh { Size=new(.20f,.13f,.08f) },Skin("a5835a"),new(lean,side+turn*new Vector3(.06f,0,.10f)+Vector3.Up*.15f));
        Piece(new CylinderMesh { TopRadius=.07f,BottomRadius=.07f,Height=.36f,RadialSegments=14 },Skin("7f9fae"),new(lean*new Basis(Vector3.Back,Mathf.Pi/2),side+Vector3.Up*.46f));
        var pot=At(.58f,-.50f);var iron=Skin("44484c",.5f);Piece(new SphereMesh { Radius=.12f,Height=.20f,RadialSegments=18,Rings=9 },iron,new(turn,pot+Vector3.Up*.10f));
        Piece(new CylinderMesh { TopRadius=.035f,BottomRadius=.07f,Height=.03f,RadialSegments=12 },iron,new(turn,pot+Vector3.Up*.20f));Piece(new CylinderMesh { TopRadius=.012f,BottomRadius=.022f,Height=.13f,RadialSegments=8 },iron,new(turn*new Basis(Vector3.Back,-.9f),pot+turn*new Vector3(.13f,.13f,0)));
    }
    private void Decor(CampKind kind)
    {
        var random=new Random(7);float R(float low,float high)=>low+(high-low)*(float)random.NextDouble();
        void Rock(float x,float z,float size,string color,float flat=.7f)=>Piece(new SphereMesh { Radius=size,Height=size*2,RadialSegments=12,Rings=6 },Skin(color),new(turn*new Basis(Vector3.Up,R(0,6)).Scaled(new(1.15f,flat,.95f)),At(x,z,size*flat*.35f)));
        void Log(float x,float z,float yaw,float length,float r,string bark,float up=0)
        {
            var at=Pose(x,z,yaw,r+up);var lying=new Transform3D(at.Basis*new Basis(Vector3.Back,Mathf.Pi/2),at.Origin);Piece(new CylinderMesh { TopRadius=r*.94f,BottomRadius=r,Height=length,RadialSegments=12 },Skin(bark),lying);
            foreach(float end in new[]{-.5f,.5f})Piece(new CylinderMesh { TopRadius=r*.80f,BottomRadius=r*.80f,Height=.012f,RadialSegments=12 },Skin("d9b98a"),lying.TranslatedLocal(Vector3.Up*end*(length+.01f)),false);
        }
        void Find(string name,float x,float z,float yaw,float scale){if(MeadowFindArt.Has(name)){var item=new Node3D { Transform=Pose(x,z,yaw) };AddChild(item);MeadowFindArt.Attach(item,name,new(Basis.Identity.Scaled(Vector3.One*scale),Vector3.Zero));}}
        void Pile(string bark){Log(3.35f,.15f,1.35f,.62f,.075f,bark);Log(3.51f,.17f,1.30f,.60f,.075f,bark);Log(3.19f,.13f,1.40f,.60f,.07f,bark);Log(3.43f,.16f,1.36f,.58f,.07f,bark,.125f);Log(3.27f,.14f,1.30f,.58f,.07f,bark,.125f);Log(3.35f,.15f,1.35f,.56f,.065f,bark,.245f);}
        switch(kind)
        {
            case CampKind.Forest:
                Pile("7d5b3c");Find("mushroom-ring",-3.9f,.2f,.4f,.8f);Log(-3.6f,-2.3f,.7f,.42f,.17f,"74583e");break;
            case CampKind.Shore:
                Log(3.4f,.3f,1.1f,1.5f,.085f,"cdb999");Log(3.25f,.75f,.6f,.7f,.05f,"d9c8aa");
                foreach(var (x,z) in new[]{(-3.4f,1.6f),(2.9f,2.3f),(-2.9f,2.6f),(1.3f,3.2f)})Piece(new SphereMesh { Radius=.07f,Height=.14f,RadialSegments=14,Rings=7 },Skin(x>0 ? "f2c9b8" : "f4e7cf",.5f),new(turn*new Basis(Vector3.Up,x).Scaled(new(1,.42f,.8f)),At(x,z,.02f)),false);
                Piece(new BoxMesh { Size=new(.62f,.012f,1.15f) },Skin("e27f6a"),Pose(-3.5f,.9f,.35f,.02f),false);Piece(new BoxMesh { Size=new(.16f,.014f,1.16f) },Skin("f7efdc"),Pose(-3.5f,.9f,.35f,.021f),false);break;
            case CampKind.Mountain:
                Rock(-3.7f,-1.9f,.42f,"8d8a84");Rock(-3.25f,-2.3f,.24f,"9a968e");Rock(3.7f,.2f,.36f,"87857f");Rock(3.95f,.75f,.20f,"a19c92");
                // A cairn, and a coil of rope with a pick.
                for(int i=0;i<5;i++)Piece(new SphereMesh { Radius=.21f-.032f*i,Height=.42f-.064f*i,RadialSegments=12,Rings=6 },Skin(i%2==0 ? "9a968e" : "86837c"),new(new Basis(Vector3.Up,i*1.1f).Scaled(new(1,.5f,.85f)),At(-3.6f,.35f,.09f+.155f*i)));
                foreach(float up in new[]{.035f,.085f})Piece(new TorusMesh { InnerRadius=.13f,OuterRadius=.20f,Rings=22,RingSegments=8 },Skin("d9b25a"),Pose(3.2f,.75f,0,up));break;
            case CampKind.Snow:
                foreach(var (x,z,size) in new[]{(-3.6f,-2.2f,.62f),(3.8f,-.5f,.55f),(-3.9f,.6f,.45f),(3.9f,.7f,.38f),(-.2f,-5.0f,.6f)})Rock(x,z,size,"f1f6fb",.42f);
                // A sledge with the wood on it.
                foreach(float dx in new[]{-.17f,.17f})Log(3.2f+dx,.35f,1.48f,1.0f,.022f,"8a5a34");for(int i=0;i<5;i++)Piece(new BoxMesh { Size=new(.42f,.02f,.13f) },Skin("b9803f"),Pose(3.2f,.35f+(i-2)*.19f,-.09f,.11f));
                Log(3.12f,.35f,1.48f,.62f,.065f,"74583e",.12f);Log(3.28f,.35f,1.48f,.62f,.065f,"74583e",.12f);Log(3.20f,.35f,1.48f,.60f,.06f,"74583e",.235f);break;
            case CampKind.Ruins:
                // Drums of a fallen column and a cracked slab.
                foreach(var (x,z,up,lie) in new[]{(-3.6f,-1.9f,.24f,false),(3.7f,.1f,.24f,true)})
                {
                    var at=Pose(x,z,.5f,up);if(lie)at=new(at.Basis*new Basis(Vector3.Back,Mathf.Pi/2),at.Origin);
                    Piece(new CylinderMesh { TopRadius=.25f,BottomRadius=.26f,Height=.46f,RadialSegments=14 },Skin("cfc7ae"),at);for(int i=0;i<10;i++){float a=i*Mathf.Tau/10;Piece(new CylinderMesh { TopRadius=.03f,BottomRadius=.03f,Height=.47f,RadialSegments=6 },Skin("b9b198"),at.TranslatedLocal(new(Mathf.Cos(a)*.25f,0,Mathf.Sin(a)*.25f)),false);}
                }
                Piece(new BoxMesh { Size=new(.85f,.10f,.55f) },Skin("c3bba3"),Pose(-3.5f,.5f,.6f,.05f));Pile("6f5a42");break;
        }
    }
}
