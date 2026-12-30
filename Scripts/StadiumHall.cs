using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The place in front of the competitions: a paved star, the desk, pictures of all the courses with what has been won there,
// and the crescent of the six jewel medals.
internal sealed partial class StadiumHall : Node3D
{
    private static readonly Color Marble=new("efe9da"),Edge=new("cfc4ab"),Teal=new("2f7f86"),Gold=new("e8b84a"),Wood=new("8a5a3a"),Coral=new("e0705c");
    private readonly List<(Node3D Spin,string Medal,Label3D Name,MeshInstance3D Plate)> crescent=new();
    private readonly List<(string Course,MeshInstance3D[] Stars)> boards=new();
    private float time;private Material? faded;

    internal static StadiumHall Build(Node3D root)
    {
        var hall=new StadiumHall { Name="StadiumHall" };root.AddChild(hall);hall.Ground();hall.Desk();hall.Stands();hall.Flags();hall.Park();
        string[] left=SportsCatalog.In(SportsCatalog.Beginner).Select(c=>c.Id).Append("karate").ToArray(),right=SportsCatalog.In(SportsCatalog.Jewel).Select(c=>c.Id).ToArray();
        for(int i=0;i<left.Length;i++)hall.Board(left[i],new(-9.4f,0,-5.4f+i*4.1f),1);
        for(int i=0;i<right.Length;i++)hall.Board(right[i],new(9.4f,0,-6.2f+i*3.5f),-1);
        for(int i=0;i<JewelMedals.All.Length;i++){float a=Mathf.DegToRad(-50+i*20);hall.Pedestal(JewelMedals.All[i],new(Mathf.Sin(a)*8.6f,0,6.2f+Mathf.Cos(a)*7.6f),a);}
        return hall;
    }
    private MeshInstance3D Put(Mesh mesh,Vector3 at,Color color,Vector3? turn=null,Node3D? to=null)
    {var node=GardenArt.Shape(to ?? this,mesh,at,Vector3.One,color);if(turn is {} t)node.Rotation=t;return node;}
    private static BoxMesh Box(float x,float y,float z)=>new() { Size=new(x,y,z) };
    private static CylinderMesh Post(float top,float bottom,float high,int sides=20)=>new() { TopRadius=top,BottomRadius=bottom,Height=high,RadialSegments=sides };

    // Lawn in mown stripes, a red running track in the distance, and the paved way with its star; one surface.
    private void Ground()
    {
        var paint=new ShaderMaterial { Shader=new Shader { Code="""
            shader_type spatial;
            varying vec3 at;
            void vertex(){ at=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; }
            float hash(vec2 p){ return fract(sin(dot(p,vec2(41.3,289.1)))*43758.5); }
            float noise(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.0-2.0*f); return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y); }
            float line(float d,float w){ float a=fwidth(d)+.0001; return 1.0-smoothstep(w-a,w+a,abs(d)); }
            float inside(float d){ float a=fwidth(d)+.0001; return 1.0-smoothstep(-a,a,d); }
            float star(vec2 p,float r){ float a=atan(p.x,p.y),n=6.28318/5.0; a=mod(a+n*.5,n)-n*.5; p=length(p)*vec2(abs(sin(a)),cos(a)); vec2 tip=vec2(0.0,r),dent=vec2(sin(n*.5),cos(n*.5))*r*.46; vec2 e=dent-tip,q=p-tip; return dot(q,normalize(vec2(e.y,-e.x)))*-1.0; }
            void fragment(){
                vec2 p=at.xz;
                float stripe=smoothstep(.46,.54,fract((p.x+p.y)*.16)); float blades=noise(p*9.0)*.55+noise(p*23.0)*.45;
                vec3 color=mix(vec3(.243,.443,.176),vec3(.302,.506,.208),stripe)*(.82+.34*blades);
                float rough=.95;
                // The track: two straights and two bends round the field.
                vec2 q=p-vec2(0.0,33.0); q.x=max(abs(q.x)-6.0,0.0)*sign(q.x); float ring=length(q)-9.5;
                float lane=inside(abs(ring)-2.4); vec3 clay=vec3(.612,.278,.208)*(.88+.20*noise(p*14.0));
                clay=mix(clay,vec3(.93,.90,.84),max(line(fract((ring+2.4)/1.2+.5)*1.2-.6,.03),line(abs(ring)-2.36,.05))*.85); color=mix(color,clay,lane);
                // The way: from the gate to the crescent of medals, a round place in the middle.
                float way=min(abs(p.x)-3.0,0.0+abs(p.x)-3.0); float place=length(p-vec2(0.0,.4))-6.3; float bow=length((p-vec2(0.0,7.6))*vec2(.82,1.0))-8.6;
                float pave=min(max(way,max(-10.8-p.y,p.y-6.0)),min(place,bow)); float side=min(max(abs(abs(p.x)-8.6)-1.7,max(-8.0-p.y,p.y-13.0)),1e3); pave=min(pave,side);
                float stone=inside(pave);
                vec2 g=p/vec2(1.15,.78); g.x+=.5*mod(floor(g.y),2.0); vec2 cell=floor(g),f=abs(fract(g)-.5); float joint=max(smoothstep(.470,.492,f.x),smoothstep(.462,.488,f.y));
                vec3 slab=mix(vec3(.80,.762,.668),vec3(.875,.845,.765),hash(cell))*(.93+.12*noise(p*5.0)); slab=mix(slab,vec3(.60,.555,.47),joint*.8);
                float r=length(p-vec2(0.0,.4));
                slab=mix(slab,mix(vec3(.16,.42,.44),vec3(.20,.48,.50),hash(floor(p*7.0))),inside(r-3.5)); slab=mix(slab,vec3(.88,.68,.28),max(line(r-3.5,.09),line(r-5.7,.07)));
                float d=star(p-vec2(0.0,.4),3.1); float facet=step(.5,fract((atan(p.x,p.y-.4)/6.28318)*5.0)); slab=mix(slab,mix(vec3(.93,.76,.36),vec3(.82,.62,.22),facet),inside(d));
                color=mix(color,slab,stone); color=mix(color,vec3(.62,.59,.51),line(pave,.09)); rough=mix(rough,.72,stone);
                ALBEDO=pow(color,vec3(1.45)); ROUGHNESS=rough; SPECULAR=.25;
            }
            """ } };
        AddChild(new MeshInstance3D { Name="HallGround",Mesh=new PlaneMesh { Size=new(150,150) },Position=new(0,-.02f,20),MaterialOverride=paint });
    }

    // The desk where a competition is chosen: its box keeps the old size, a striped roof stands over it.
    private void Desk()
    {
        ZoneArt.Solid(this,new(0,.45f,5),new(3.5f,.9f,1.3f));
        Put(Box(3.3f,.78f,1.1f),new(0,.40f,5),Teal);Put(Box(3.6f,.12f,1.4f),new(0,.86f,5),Wood);Put(Box(3.4f,.10f,1.2f),new(0,.05f,5),Edge);
        for(int i=-2;i<=2;i++)Put(Box(.10f,.62f,.04f),new(i*.70f,.42f,4.43f),Gold);
        foreach(int side in new[]{-1,1}){Put(Post(.07f,.07f,2.9f),new(side*1.85f,1.45f,5.45f),Marble);Put(Post(.13f,.16f,.16f),new(side*1.85f,.08f,5.45f),Edge);GardenArt.Ball(this,new(side*1.85f,2.98f,5.45f),Vector3.One*.20f,Gold);}
        // Eight strips of cloth, each hanging a little in front.
        for(int i=0;i<8;i++)
        {
            float x=(i-3.5f)*.5f;var tint=i%2==0 ? Marble : Coral;Put(Box(.5f,.045f,1.9f),new(x,2.72f,4.62f),tint,new(-.16f,0,0));
            var tail=Put(Post(.25f,.25f,.045f,24),new(x,2.55f,3.68f),tint,new(Mathf.Pi/2,0,0));tail.Scale=new(1,1,.8f);
        }
        Put(Box(3.9f,.62f,.10f),new(0,3.25f,5.42f),new("27494d"));Put(Box(4.02f,.74f,.06f),new(0,3.25f,5.46f),Gold);StadiumRaceArt.Lettering(this,"TAMAGOCHI STADIUM",new(0,3.33f,5.355f),GardenArt.Cream,true,.0052f);
        StadiumRaceArt.Lettering(this,"RACES   ·   KARATE",new(0,3.07f,5.355f),Gold,true,.0034f);
        // On the desk: a bell, a stack of start numbers, a small cup.
        GardenArt.Ball(this,new(-1.15f,.965f,4.75f),new(.20f,.15f,.20f),Gold);Put(Post(.13f,.13f,.03f),new(-1.15f,.935f,4.75f),Wood);
        for(int i=0;i<3;i++)Put(Box(.34f,.018f,.26f),new(.05f+i*.02f,.93f+i*.02f,4.82f),i==2 ? Marble : new("b9d6d2"),new(0,i*.13f,0));StadiumRaceArt.Lettering(this,"8",new(.09f,1.0f,4.80f),Teal,true,.0030f);
        Put(Post(.11f,.05f,.17f),new(1.15f,1.09f,4.85f),Gold);Put(Post(.02f,.02f,.08f),new(1.15f,.97f,4.85f),Gold);Put(Post(.08f,.09f,.03f),new(1.15f,.935f,4.85f),Wood);
    }

    // Seats in five colours under a light roof, and the lamps that stood here before.
    private void Stands()
    {
        var seats=new[]{new Color("d9705e"),new Color("e6b655"),new Color("5da59b"),new Color("5f87b8"),new Color("9a7ab5")};
        for(int side=-1;side<=1;side+=2)
        {
            for(int row=0;row<4;row++)
            {
                var at=new Vector3(side*(22+row*.8f),.3f+row*.5f,22);Put(Box(1.1f,.55f,27),at,row%2==0 ? Edge : Marble);ZoneArt.Solid(this,at,new(1.1f,.55f,27));
                var seat=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,UseColors=true,Mesh=Box(.52f,.16f,.66f),InstanceCount=34 };
                for(int i=0;i<34;i++){seat.SetInstanceTransform(i,new(Basis.Identity,new(at.X,at.Y+.36f,8.9f+i*.79f)));seat.SetInstanceColor(i,seats[(i/7+row)%5]);}
                AddChild(new MultiMeshInstance3D { Multimesh=seat,MaterialOverride=new StandardMaterial3D { VertexColorUseAsAlbedo=true,VertexColorIsSrgb=true,Roughness=.7f } });
            }
            for(int i=0;i<4;i++){float z=10+i*8;Put(Post(.09f,.11f,4.6f),new(side*25.4f,2.3f,z),Marble);}
            Put(Box(4.6f,.10f,27.4f),new(side*23.7f,4.55f,22),Marble,new(0,0,side*.13f));Put(Box(.10f,.34f,27.4f),new(side*21.45f,4.22f,22),Teal);
            for(int z=4;z<=40;z+=12)
            {
                Put(Post(.13f,.19f,8.4f),new(side*27.2f,4.2f,z),new("6f8783"));var lamp=Put(Box(1.5f,.62f,.24f),new(side*26.9f,8.4f,z),new("55706c"),new(0,side*Mathf.Pi/2,0));
                for(int k=0;k<6;k++){var bulb=GardenArt.Shape(lamp,new SphereMesh { Radius=.10f,Height=.20f,RadialSegments=10,Rings=6 },new((k%3-1)*.44f,(k/3-.5f)*.28f,-.12f),Vector3.One,new("fff2c4"));bulb.MaterialOverride=GardenArt.Material(new("fff2c4"),true);}
            }
        }
    }

    // Long flags that move in the wind; they carry the colours of the jewels.
    private void Flags()
    {
        var wind=new Shader { Code="""
            shader_type spatial; render_mode cull_disabled;
            uniform vec3 tint : source_color; uniform float shift;
            void vertex(){ float k=UV.x; VERTEX.z+=sin(TIME*2.6+shift+k*5.0)*.13*k; VERTEX.y+=sin(TIME*1.9+shift+k*3.0)*.05*k; }
            void fragment(){ float hem=step(abs(UV.y-.5),.09); ALBEDO=mix(tint,vec3(.93,.87,.72),hem*.85)*(.86+.14*UV.x); ROUGHNESS=.9; if(UV.x>.80 && abs(UV.y-.5)<(UV.x-.80)*2.4)discard; }
            """ };
        for(int i=0;i<12;i++)
        {
            int side=i%2==0 ? -1 : 1;float z=-8+i/2*4.6f,x=side*12.6f;Put(Post(.045f,.06f,5.4f,12),new(x,2.7f,z),Marble);GardenArt.Ball(this,new(x,5.46f,z),Vector3.One*.17f,Gold);
            var cloth=new ShaderMaterial { Shader=wind };cloth.SetShaderParameter("tint",JewelMedalArt.Tint(JewelMedals.All[i/2].Id));cloth.SetShaderParameter("shift",i*1.7f);
            AddChild(new MeshInstance3D { Mesh=new PlaneMesh { Size=new(1.7f,.85f),SubdivideWidth=14,SubdivideDepth=1,Orientation=PlaneMesh.OrientationEnum.Z },Position=new(x+.89f,4.85f,z),MaterialOverride=cloth });
        }
    }

    // Trees and hedges round the whole place, so it does not end at an edge.
    private void Park()
    {
        var random=new RandomNumberGenerator { Seed=1509 };var places=new List<Transform3D>[3];for(int i=0;i<3;i++)places[i]=new();
        for(int i=0;i<150;i++)
        {
            float a=random.Randf()*Mathf.Tau,r=random.RandfRange(0,1);var at=new Vector3(Mathf.Cos(a)*(33+r*22),-.05f,20+Mathf.Sin(a)*(37+r*18));
            places[i%3].Add(new(new Basis(Vector3.Up,random.Randf()*Mathf.Tau).Scaled(Vector3.One*random.RandfRange(.75f,1.2f)),at));
        }
        for(int kind=0;kind<3;kind++)
        {
            var (trunk,crown)=NatureModels.Tree(kind==2 ? 0 : kind,71+kind*13);
            foreach(var (mesh,material) in new[]{(trunk,NatureModels.Stiff(new("7a5a41"))),(crown,NatureModels.Foliage(new(kind==1 ? "4d7f45" : kind==2 ? "7fa04a" : "5f9148")))})
            {
                var many=new MultiMesh { TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,Mesh=mesh,InstanceCount=places[kind].Count };for(int i=0;i<places[kind].Count;i++)many.SetInstanceTransform(i,places[kind][i]);
                AddChild(new MultiMeshInstance3D { Multimesh=many,MaterialOverride=material });
            }
        }
        // Clipped hedges behind the boards.
        foreach(int side in new[]{-1,1})for(int i=0;i<6;i++){var hedge=GardenArt.Ball(this,new(side*11.4f,.42f,-6.6f+i*3.9f),new(1.2f,1.15f,3.7f),new("4c7d3e"));hedge.MaterialOverride=new StandardMaterial3D { AlbedoColor=new("4c7d3e"),Roughness=1 };Barrier.Box(this,hedge.Position with { Y=0 },new(.86f,3.3f));}
    }

    // A picture of a course on two posts; below it one star for every level.
    private void Board(string id,Vector3 at,int facing)
    {
        var board=new Node3D { Position=at,Rotation=new(0,facing*Mathf.Pi/2-facing*.22f,0) };AddChild(board);var info=SportsCatalog.Course(id);bool jewel=info?.Category==SportsCatalog.Jewel;
        foreach(int side in new[]{-1,1}){Put(Post(.05f,.06f,2.45f,12),new(side*1.18f,1.22f,-.05f),Wood,null,board);GardenArt.Ball(board,new(side*1.18f,2.50f,-.05f),Vector3.One*.15f,jewel ? Gold : Marble);}
        Put(Box(2.28f,1.66f,.08f),new(0,1.55f,-.04f),jewel ? new("27494d") : Wood,null,board);Put(Box(2.14f,1.36f,.02f),new(0,1.66f,.005f),Marble,null,board);
        if(StadiumPictures.Get(id) is {} picture)board.AddChild(new MeshInstance3D { Mesh=new QuadMesh { Size=new(2.02f,1.24f) },Position=new(0,1.66f,.02f),MaterialOverride=new StandardMaterial3D { AlbedoTexture=picture,Roughness=.6f,MetallicSpecular=.2f,Uv1Scale=new(1,1,1) } });
        var name=new Label3D { Text=(info?.Title ?? "Karate").ToUpperInvariant(),Position=new(0,2.14f,.035f),FontSize=52,PixelSize=.0028f,Modulate=GardenArt.Cream,OutlineSize=14,OutlineModulate=new("1f3a3a") };board.AddChild(name);
        int levels=info?.Ratings.Length ?? 4;var stars=new MeshInstance3D[levels];
        for(int i=0;i<levels;i++){stars[i]=new MeshInstance3D { Mesh=Star(),Position=new((i-(levels-1)/2f)*.30f,.86f,.03f),Scale=Vector3.One*.115f };board.AddChild(stars[i]);}
        ZoneArt.Solid(board,new(0,1.2f,-.02f),new(2.5f,2.4f,.18f));boards.Add((id,stars));
    }
    private static ArrayMesh? star;
    internal static ArrayMesh Star()
    {
        if(star!=null && IsInstanceValid(star))return star;
        var tool=new SurfaceTool();tool.Begin(Mesh.PrimitiveType.Triangles);
        for(int i=0;i<10;i++)
        {
            Vector3 Of(int k){float a=k*Mathf.Pi/5,r=k%2==0 ? 1 : .46f;return new(Mathf.Sin(a)*r,Mathf.Cos(a)*r,0);}
            tool.AddVertex(new(0,0,.32f));tool.AddVertex(Of(i));tool.AddVertex(Of(i+1));tool.AddVertex(new(0,0,-.32f));tool.AddVertex(Of(i+1));tool.AddVertex(Of(i));
        }
        tool.GenerateNormals();return star=tool.Commit();
    }

    // A jewel turns over its stone once somebody of the garden has won it; before, only its shape in frosted glass.
    private void Pedestal(JewelMedal medal,Vector3 at,float angle)
    {
        var stand=new Node3D { Position=at,Rotation=new(0,angle+Mathf.Pi,0) };AddChild(stand);
        Put(Post(.44f,.50f,.14f,6),new(0,.07f,0),Edge,null,stand);Put(Post(.29f,.35f,.92f,6),new(0,.58f,0),Marble,null,stand);Put(Post(.40f,.33f,.12f,6),new(0,1.08f,0),Edge,null,stand);
        var tint=JewelMedalArt.Tint(medal.Id);var plate=Put(Post(.33f,.33f,.02f,6),new(0,1.15f,0),tint,null,stand);
        var spin=new Node3D { Position=new(0,1.95f,0) };stand.AddChild(spin);spin.AddChild(JewelMedalArt.Build(medal.Id,17f,false));
        var name=new Label3D { Text=medal.Title,Position=new(0,.66f,.36f),FontSize=52,PixelSize=.0024f,Modulate=GardenArt.Ink,OutlineSize=0,HorizontalAlignment=HorizontalAlignment.Center };stand.AddChild(name);
        ZoneArt.Solid(stand,new(0,.6f,0),new(.8f,1.2f,.8f));crescent.Add((spin,medal.Id,name,plate));
    }
    // What this garden has won so far.
    internal void Show(PetState owner)
    {
        var pets=new[]{owner}.Concat(owner.GardenEggs.Where(e=>e.Tamagochi!=null).Select(e=>e.Tamagochi!)).ToArray();
        faded??=new StandardMaterial3D { AlbedoColor=new(.80f,.86f,.86f,.42f),Transparency=BaseMaterial3D.TransparencyEnum.Alpha,Roughness=.35f,CullMode=BaseMaterial3D.CullModeEnum.Disabled };
        foreach(var (spin,id,name,plate) in crescent)
        {
            var holders=pets.Where(p=>p.Athletics.Medals.Contains(id)).Select(p=>p.Name).ToArray();bool won=holders.Length>0;
            foreach(var mesh in spin.FindChildren("*",nameof(MeshInstance3D),true,false).OfType<MeshInstance3D>())
            {
                if(!mesh.HasMeta("own"))mesh.SetMeta("own",mesh.MaterialOverride);
                mesh.MaterialOverride=won ? mesh.GetMeta("own").As<Material>() : faded;mesh.CastShadow=won ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
            }
            string title=JewelMedals.Of(id)!.Title;name.Text=won ? title+"\n"+string.Join(", ",holders.Take(2))+(holders.Length>2 ? $" +{holders.Length-2}" : "") : title;spin.SetMeta("won",won);
            if(plate.MaterialOverride is StandardMaterial3D skin){skin.AlbedoColor=won ? JewelMedalArt.Tint(id) : new("bdb8a8");skin.EmissionEnabled=won;skin.Emission=JewelMedalArt.Tint(id);skin.EmissionEnergyMultiplier=.5f;}
        }
        foreach(var (course,stars) in boards)for(int i=0;i<stars.Length;i++)stars[i].MaterialOverride=Won(owner,pets,course,i+1) ? StarWon : StarOpen;
    }
    private static bool Won(PetState owner,PetState[] pets,string course,int level)=>course=="karate"
        ? pets.Any(p=>p.Athletics.Results.TryGetValue("karate-"+SportsCatalog.KarateRanks[level-1].ToLowerInvariant(),out var r) && r.Wins>0) : SportsCatalog.Won(owner,$"race-{course}-{level}");
    private static readonly StandardMaterial3D StarWon=new() { AlbedoColor=new("f2c14b"),Metallic=.5f,Roughness=.32f,EmissionEnabled=true,Emission=new("b77a1c"),EmissionEnergyMultiplier=.35f },StarOpen=new() { AlbedoColor=new("7d7363"),Roughness=.9f };
    internal int MedalsShown=>crescent.Count(c=>c.Spin.GetMeta("won",false).AsBool());
    internal int StarsShown=>boards.Sum(b=>b.Stars.Count(s=>s.MaterialOverride==StarWon));
    public override void _Process(double delta)
    {
        time+=(float)delta;for(int i=0;i<crescent.Count;i++){var spin=crescent[i].Spin;spin.Rotation=new(0,.75f*Mathf.Sin(time*.6f+i*.9f),0);spin.Position=new(0,1.95f+.04f*Mathf.Sin(time*1.5f+i*1.1f),0);}
    }
}
