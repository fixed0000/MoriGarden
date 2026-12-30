using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// What makes the plaza a place to stay: the inlaid floor with a way to every gate, lanterns and ivy under the beams, benches
// and trees in pots, the shop with its eggs, and a gallery: the newest drawings of the Pets and pictures from walks.
internal sealed partial class PlazaHall : Node3D
{
    private readonly record struct Frame(MeshInstance3D Picture,Label3D Title,string Place);
    private readonly List<Frame> frames=new();private readonly List<Node3D> lanterns=new();private float time;
    private static readonly Color Oak=new("6d523c"),Brass=new("cfa04c"),Cream=new("fff2cc"),Coral=new("dd7461");
    internal int Shown {get;private set;}
    // Chalk takes its time: drawings are made on another thread and hung when they are ready; made once, they stay for the next visit.
    private static readonly Dictionary<string,ImageTexture> done=new();private System.Threading.Tasks.Task<(int Frame,string Id,DrawingCanvas Canvas)>? chalk;private readonly Queue<(int Frame,TamagochiDrawingRecord Record)> waiting=new();
    internal bool Ready=>chalk==null && waiting.Count==0;

    internal static PlazaHall Build(Node3D root)
    {
        var hall=new PlazaHall { Name="PlazaHall" };root.AddChild(hall);hall.Floor();hall.Lights();hall.Ivy();hall.Shop();hall.Seats();
        // Where a wall is free between the gates; until there is something of one's own, pictures of the places hang there.
        (Vector3 At,float Yaw,string Place)[] walls={(new(-12.52f,3.05f,0),Mathf.Pi/2,"garden"),(new(12.52f,3.05f,0),-Mathf.Pi/2,"coastal-cove"),(new(-6,3.35f,-11.62f),0,WorldCatalog.Academy),(new(6,3.35f,-11.62f),0,WorldCatalog.Meadow),
            (new(-11,3.35f,-11.62f),0,"stadium"),(new(11,3.35f,-11.62f),0,WorldCatalog.Isle),(new(-11,3.35f,11.62f),Mathf.Pi,WorldCatalog.Meadow),(new(11,3.35f,11.62f),Mathf.Pi,"garden")};
        foreach(var (at,yaw,place) in walls)hall.Hang(at,yaw,place);
        return hall;
    }
    private MeshInstance3D Put(Mesh mesh,Vector3 at,Color color,Vector3? turn=null,Node3D? to=null){var node=GardenArt.Shape(to ?? this,mesh,at,Vector3.One,color);if(turn is {} t)node.Rotation=t;return node;}
    private static BoxMesh Box(float x,float y,float z)=>new() { Size=new(x,y,z) };
    private static CylinderMesh Post(float top,float bottom,float high,int sides=16)=>new() { TopRadius=top,BottomRadius=bottom,Height=high,RadialSegments=sides };

    private void Floor()
    {
        var floor=GardenArt.Shape(this,new BoxMesh(),new(0,-.10f,0),new(27,.20f,25),Colors.White);
        floor.MaterialOverride=new ShaderMaterial { Shader=new Shader { Code="""
            shader_type spatial;
            varying vec3 at;
            void vertex(){ at=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; }
            float hash(vec2 p){ return fract(sin(dot(p,vec2(41.3,289.1)))*43758.5); }
            float noise(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.0-2.0*f); return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y); }
            float inside(float d){ float a=fwidth(d)+.0001; return 1.0-smoothstep(-a,a,d); }
            float line(float d,float w){ return inside(abs(d)-w); }
            float road(vec2 p,vec2 to,float w){ float k=clamp(dot(p,to)/dot(to,to),0.0,1.0); return length(p-to*k)-w; }
            void way(inout vec3 c,vec2 p,vec2 to,vec3 tint){
                float d=road(p,to,.62); float r=length(p); vec2 u=to/length(to); vec2 q=vec2(dot(p,vec2(-u.y,u.x)),dot(p,u));
                float tile=max(smoothstep(.46,.49,abs(fract(q.y/.62)-.5)),0.0); vec3 stone=mix(tint,vec3(.93,.88,.76),.55)*(.94+.10*hash(floor(vec2(q.y/.62,3.0)))); stone=mix(stone,stone*.72,tile);
                float on=inside(d)*step(2.9,r); c=mix(c,stone,on); c=mix(c,vec3(.72,.55,.28),line(d,.035)*step(2.9,r));
            }
            void fragment(){
                vec2 p=at.xz; vec2 g=p/1.24; vec2 cell=floor(g),f=abs(fract(g)-.5); float joint=max(smoothstep(.476,.494,f.x),smoothstep(.476,.494,f.y));
                float tone=hash(cell); vec3 c=mix(vec3(.72,.70,.60),vec3(.79,.77,.67),tone)*(.95+.08*noise(p*6.0));
                // Every second slab carries a small diamond.
                float dia=abs(fract(g.x)-.5)+abs(fract(g.y)-.5); c=mix(c,vec3(.55,.62,.55),inside(dia-.13)*step(.5,fract((cell.x+cell.y)*.5))*.8); c=mix(c,c*.70,joint);
                way(c,p,vec2(0.0,-10.4),vec3(.45,.66,.38)); way(c,p,vec2(0.0,10.4),vec3(.62,.79,.88)); way(c,p,vec2(11.2,5.75),vec3(.42,.70,.76));
                way(c,p,vec2(-11.2,5.75),vec3(.66,.72,.36)); way(c,p,vec2(11.2,-5.75),vec3(.86,.62,.30)); way(c,p,vec2(-11.2,-5.75),vec3(.80,.55,.36));
                // The compass: a ring, and a ray for each of the six gates.
                float r=length(p); c=mix(c,vec3(.17,.36,.36)*(.92+.14*noise(p*14.0)),inside(r-3.0)); c=mix(c,vec3(.83,.64,.30),max(line(r-3.0,.055),line(r-2.62,.022)));
                vec2 to[6]=vec2[](vec2(0.0,-1.0),vec2(0.0,1.0),vec2(.8896,.4567),vec2(-.8896,.4567),vec2(.8896,-.4567),vec2(-.8896,-.4567));
                vec3 tint[6]=vec3[](vec3(.49,.72,.40),vec3(.70,.85,.93),vec3(.45,.76,.82),vec3(.74,.80,.38),vec3(.93,.68,.32),vec3(.85,.58,.38));
                for(int i=0;i<6;i++){ vec2 q=vec2(dot(p,vec2(-to[i].y,to[i].x)),dot(p,to[i])); float w=.36*(1.0-q.y/2.5); float ray=max(abs(q.x)-w,-q.y); c=mix(c,tint[i]*(q.x>0.0 ? 1.0 : .74),inside(ray)*step(q.y,2.5)); }
                c=mix(c,vec3(.93,.80,.48),inside(r-.46)); c=mix(c,vec3(.17,.36,.36),line(r-.46,.03));
                ALBEDO=pow(c,vec3(1.38))*vec3(1.05,1.0,.93); ROUGHNESS=mix(.42,.75,joint); SPECULAR=.35;
            }
            """ } };
    }

    // Paper lanterns that swing a little, on long cords.
    private void Lights()
    {
        var glow=GardenArt.Material(new("ffd58a"),true);glow.EmissionEnergyMultiplier=.75f;
        Vector3[] places={new(-6.4f,4.55f,-7),new(6.4f,4.55f,-7.4f),new(-6.2f,4.55f,1),new(6.2f,4.55f,1.4f),new(-4.2f,4.55f,8.6f),new(4.2f,4.55f,8.6f),new(-11,4.35f,-9.4f),new(11,4.35f,-9.4f),new(-11,4.35f,9.4f),new(11,4.35f,9.4f)};
        for(int i=0;i<places.Length;i++)
        {
            var swing=new Node3D { Position=places[i] with { Y=6.2f } };AddChild(swing);lanterns.Add(swing);float drop=6.2f-places[i].Y;
            Put(Post(.008f,.008f,drop-.2f,5),new(0,-(drop-.2f)/2,0),Oak,null,swing);var paper=GardenArt.Shape(swing,new SphereMesh { Radius=.27f,Height=.60f,RadialSegments=14,Rings=8 },new(0,-drop,0),Vector3.One,Colors.White);paper.MaterialOverride=glow;paper.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
            foreach(float y in new[]{.28f,-.28f})Put(Post(.12f,.12f,.05f,14),new(0,y-drop,0),Oak,null,swing);
            for(int rib=0;rib<4;rib++){float y=-.18f+rib*.12f;var ring=GardenArt.Shape(swing,new TorusMesh { InnerRadius=.262f*Mathf.Sqrt(1-y*y/.092f),OuterRadius=.272f*Mathf.Sqrt(1-y*y/.092f),Rings=18,RingSegments=5 },new(0,y-drop,0),Vector3.One,new("d99b52"));ring.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;}
        }
        // Little flags across the open middle of the roof.
        var colors=new[]{Coral,new Color("e8bd5a"),new Color("7fb39a"),new Color("7aa7c9"),new Color("c99ac4")};var flag=new PrismMesh { Size=new(.26f,.30f,.012f) };
        foreach(var (from,to) in new[]{(new Vector3(-5.2f,6.1f,-5.4f),new Vector3(5.2f,6.1f,5.4f)),(new Vector3(5.2f,6.1f,-5.4f),new Vector3(-5.2f,6.1f,5.4f))})
            for(int i=1;i<22;i++)
            {
                float k=i/22f;var at=from.Lerp(to,k)+Vector3.Down*(1.1f*4*k*(1-k));var node=Put(flag,at,colors[i%5],new(Mathf.Pi,Mathf.Atan2(to.X-from.X,to.Z-from.Z)+Mathf.Pi/2,0));node.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
            }
    }

    // Leaves along the edge of the skylight and down the wooden posts.
    private void Ivy()
    {
        var random=new RandomNumberGenerator { Seed=311 };var leaves=new SurfaceTool();leaves.Begin(Mesh.PrimitiveType.Triangles);
        void Grow(Vector3 from,Vector3 to,int count,float wide,float hang)
        {
            for(int i=0;i<count;i++)
            {
                float k=random.Randf();var at=from.Lerp(to,k)+new Vector3(random.RandfRange(-wide,wide),-random.Randf()*random.Randf()*hang,random.RandfRange(-wide,wide));
                float green=random.RandfRange(.82f,1.1f);NatureModels.Leaf(leaves,at,random.RandfRange(.10f,.19f),random.Randf()*Mathf.Tau,random.RandfRange(-1.1f,-.2f),new(green*.95f,green,green*.85f));
            }
        }
        foreach(int side in new[]{-1,1})
        {
            Grow(new(side*5.25f,6.25f,-5.4f),new(side*5.25f,6.25f,5.4f),420,.16f,.95f);Grow(new(-5.2f,6.25f,side*5.45f),new(5.2f,6.25f,side*5.45f),380,.16f,.85f);
            foreach(float z in new[]{-9f,9f})Grow(new(side*12.35f,6,z),new(side*12.35f,2.6f,z),150,.20f,.4f);
        }
        leaves.GenerateNormals();AddChild(new MeshInstance3D { Mesh=leaves.Commit(),MaterialOverride=NatureModels.Foliage(new("5f9a52")) });
    }

    private void Shop()
    {
        var shop=new Node3D { Position=ZoneArt.PlazaShop,Rotation=new(0,Mathf.Pi,0) };AddChild(shop);
        foreach(int x in new[]{-1,1})foreach(float z in new[]{-.62f,.62f})Put(Post(.045f,.05f,2.4f),new(x*1.34f,1.2f,z),Oak,null,shop);
        for(int i=0;i<9;i++)
        {
            float x=(i-4)*.325f;var tint=i%2==0 ? Cream : Coral;Put(Box(.325f,.035f,1.15f),new(x,2.50f,.50f),tint,new(.32f,0,0),shop);Put(Box(.325f,.035f,1.0f),new(x,2.52f,-.50f),tint,new(-.30f,0,0),shop);
            var tail=Put(Post(.1625f,.1625f,.035f),new(x,2.28f,1.03f),tint,new(Mathf.Pi/2,0,0),shop);tail.Scale=new(1,1,.85f);
        }
        // Eggs in their nests, each in one of the colours a Pet may have.
        var straw=new StandardMaterial3D { AlbedoColor=new("cfa95c"),Roughness=1 };string[] shells={"f3a7bd","f2cf4a","62a8e0","72c07a","e8574f","f4f1e8","8d6bc0"};
        for(int i=0;i<7;i++)
        {
            float x=(i-3)*.33f,z=i%2==0 ? .24f : -.20f;var nest=GardenArt.Shape(shop,new TorusMesh { InnerRadius=.055f,OuterRadius=.135f,Rings=14,RingSegments=8 },new(x,1.075f,z),new(1,.75f,1),Colors.White);nest.MaterialOverride=straw;
            var egg=GardenArt.Shape(shop,new SphereMesh { Radius=.095f,Height=.25f,RadialSegments=16,Rings=10 },new(x,1.18f,z),Vector3.One,new(shells[i]));egg.Rotation=new(.10f*Mathf.Sin(i*2),0,.12f*Mathf.Cos(i*3));
            for(int spot=0;spot<4;spot++){float a=spot*1.7f+i,y=-.04f+spot*.03f;GardenArt.Ball(shop,new(x+Mathf.Sin(a)*.083f,1.18f+y,z+Mathf.Cos(a)*.083f),new(.035f,.04f,.035f),new Color(shells[i]).Darkened(.28f));}
        }
        // The cloth before the counter, and a basket beside it.
        for(int i=0;i<7;i++){var piece=Put(Post(.175f,.175f,.02f),new((i-3)*.35f,.86f,.60f),i%2==0 ? Coral : Cream,new(Mathf.Pi/2,0,0),shop);piece.Scale=new(1,1,1.25f);}
        Put(Post(.26f,.20f,.30f),new(1.75f,.15f,.35f),new("b98a4d"),null,shop);Barrier.Round(shop,new(1.75f,0,.35f),.25f);for(int i=0;i<5;i++)GardenArt.Ball(shop,new(1.75f+Mathf.Sin(i*1.3f)*.12f,.33f+i%2*.03f,.35f+Mathf.Cos(i*1.3f)*.12f),new(.13f,.16f,.13f),new(shells[(i*3)%7]));
    }

    private void Seats()
    {
        foreach(var (at,yaw,tint) in new[]{(new Vector3(-11.9f,0,0),Mathf.Pi/2,Coral),(new Vector3(11.9f,0,0),-Mathf.Pi/2,new Color("6f9fb8")),(new Vector3(6,0,7.4f),0f,new Color("e0b352")),(new Vector3(-6,0,-11),0f,new Color("7fae8c")),(new Vector3(6,0,-11),0f,new Color("b893c4"))})
        {
            var bench=new Node3D { Position=at,Rotation=new(0,yaw,0) };AddChild(bench);Put(Box(2,.09f,.52f),new(0,.42f,0),Oak.Lightened(.10f),null,bench);foreach(int x in new[]{-1,1})Put(Box(.12f,.40f,.44f),new(x*.82f,.20f,0),Oak,null,bench);
            Put(Box(2,.38f,.07f),new(0,.72f,-.24f),Oak.Lightened(.10f),new(-.12f,0,0),bench);Put(new CapsuleMesh { Radius=.09f,Height=1.75f,RadialSegments=10,Rings=4 },new(0,.50f,.02f),tint,new(0,0,Mathf.Pi/2),bench).Scale=new(1,1,2.6f);ZoneArt.Solid(bench,new(0,.45f,-.04f),new(2,.9f,.55f));
        }
        // Small trees in painted pots, where the round planters stood.
        var (trunk,crown)=NatureModels.Tree(2,907);var bark=NatureModels.Stiff(new("7a5a41"));int n=0;
        foreach(int side in new[]{-1,1})foreach(float z in new[]{-2.75f,2.75f})
        {
            var at=new Vector3(side*11.6f,0,z);var tint=new[]{new Color("c4694f"),new Color("4f8a86"),new Color("d3a045"),new Color("7a78ad")}[n];var pot=Put(Post(.66f,.46f,.70f,24),at+Vector3.Up*.35f,tint);pot.CreateConvexCollision();Put(Post(.72f,.72f,.12f,24),at+Vector3.Up*.68f,tint.Lightened(.16f));Put(Post(.60f,.60f,.03f,24),at+Vector3.Up*.745f,new("4a3a2c"));
            for(int i=0;i<12;i++){float a=i*Mathf.Tau/12;Put(Box(.10f,.10f,.02f),at+new Vector3(Mathf.Sin(a)*.575f,.40f,Mathf.Cos(a)*.575f),Cream,new(0,a,Mathf.Pi/4));}
            var leaf=NatureModels.Foliage(new(n%2==0 ? "6da553" : "88b04e"));foreach(var (mesh,material) in new[]{(trunk,bark),(crown,leaf)})AddChild(new MeshInstance3D { Mesh=mesh,Position=at+Vector3.Up*.72f,Scale=Vector3.One*.62f,Rotation=new(0,n*1.3f,0),MaterialOverride=material });n++;
        }
    }

    private void Hang(Vector3 at,float yaw,string place)
    {
        var frame=new Node3D { Position=at,Rotation=new(0,yaw,0) };AddChild(frame);const float wide=2.6f,high=1.95f;
        Put(Box(wide+.26f,high+.26f,.07f),new(0,0,-.01f),Oak.Darkened(.12f),null,frame);Put(Box(wide+.14f,high+.14f,.07f),new(0,0,.012f),Brass,null,frame);Put(Box(wide+.06f,high+.06f,.07f),new(0,0,.022f),Cream,null,frame);
        var picture=new MeshInstance3D { Mesh=new QuadMesh { Size=new(wide,high) },Position=new(0,0,.062f),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };frame.AddChild(picture);
        Put(Box(1.6f,.24f,.04f),new(0,-high/2-.32f,.02f),Oak.Darkened(.2f),null,frame);var title=new Label3D { Position=new(0,-high/2-.32f,.045f),FontSize=44,PixelSize=.0032f,OutlineSize=0,Modulate=Cream };frame.AddChild(title);
        frames.Add(new(picture,title,place));
    }
    // The newest first, never two of one hand side by side while others have drawn too; then pictures from walks.
    internal void Show(PetState owner,string photos)
    {
        var pets=new[]{owner}.Concat(owner.GardenEggs.Where(e=>e.Tamagochi!=null).Select(e=>e.Tamagochi!)).ToArray();
        var drawings=pets.SelectMany(p=>p.Drawings.OrderByDescending(d=>d.CreatedAt).Take(4).Select((d,turn)=>(d,turn))).OrderBy(x=>x.turn).ThenByDescending(x=>x.d.CreatedAt).Select(x=>x.d).ToArray();
        waiting.Clear();if(done.Count>40)done.Clear();
        var walks=ExpeditionPhotos.List(photos).Take(4).ToArray();int free=frames.Count,own=Math.Min(drawings.Length,free-Math.Min(walks.Length,3)),pictures=Math.Min(walks.Length,free-own);Shown=own+pictures;
        for(int i=0;i<frames.Count;i++)
        {
            var frame=frames[i];Texture2D? texture=null;string title="";
            if(i<own)
            {
                title=drawings[i].AuthorName;if(done.TryGetValue(drawings[i].Id,out var ready))texture=ready;
                else{waiting.Enqueue((i,drawings[i]));frame.Picture.MaterialOverride=new StandardMaterial3D { AlbedoColor=new("f2ead8"),Roughness=.9f };frame.Title.Text=title.Length>22 ? title[..21]+"…" : title;continue;}
            }
            else if(i<Shown && ExpeditionPhotos.Read(walks[i-own]) is {} image){image.Resize(800,600);image.GenerateMipmaps();texture=ImageTexture.CreateFromImage(image);title=ExpeditionPhotos.Note(walks[i-own])?.Place ?? "";title=System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(title.ToLowerInvariant());}
            bool view=texture==null;if(view){texture=PortalArt.GateView(frame.Place);title=GardenGame.PlaceName(frame.Place);}
            if(title.Length>22)title=title[..21]+"…";frame.Title.Text=title;
            // The view of a place is an upright picture: only its middle is hung here.
            frame.Picture.MaterialOverride=Paint(texture,view);
        }
    }
    private static StandardMaterial3D Paint(Texture2D? texture,bool view=false)=>new() { AlbedoTexture=texture,Roughness=.8f,MetallicSpecular=.1f,Uv1Scale=view ? new(1,.64f,1) : Vector3.One,Uv1Offset=view ? new(0,.22f,0) : Vector3.Zero };
    private void HangDrawings()
    {
        if(chalk is { IsCompleted:true })
        {
            if(chalk.IsCompletedSuccessfully){var (at,id,canvas)=chalk.Result;var image=Image.CreateFromData(canvas.Width,canvas.Height,false,Image.Format.Rgba8,canvas.Pixels);image.GenerateMipmaps();frames[at].Picture.MaterialOverride=Paint(done[id]=ImageTexture.CreateFromImage(image));}
            else GD.PushWarning("A drawing could not be hung: "+chalk.Exception?.GetBaseException().Message);
            chalk=null;
        }
        if(chalk==null && waiting.TryDequeue(out var next)){var (at,record)=next;chalk=System.Threading.Tasks.Task.Run(()=>(at,record.Id,DrawingCanvas.Render(TamagochiDrawingComposer.Compose(record),512,384)));}
    }
    public override void _Process(double delta){HangDrawings();time+=(float)delta;for(int i=0;i<lanterns.Count;i++)lanterns[i].Rotation=new(.035f*Mathf.Sin(time*.9f+i*1.7f),0,.045f*Mathf.Sin(time*.7f+i*2.3f));}
}
