using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The landscapes of the six Jewel courses. The ground is laid by the true distance to the road, so a course may wind,
// climb and cross valleys; whatever a racer does on the way (blocks, tiles, bells, altars) is a thing that moves.
internal sealed partial class JewelArt
{
    private readonly RaceCourse course;
    private readonly JewelShape shape;
    private readonly Node3D root,still;
    private readonly Random random;
    private const float Valley=.6f,Bed=-1.25f;
    // Points of the ground the way runs over, with the part of the world they belong to.
    private readonly List<(float X,float Z,float Y,string Place)> land=new();
    private float[] xs=null!,zs=null!;private float[,] high=null!,far=null!;
    private static readonly FastNoiseLite relief=new(){Seed=9127,Frequency=.045f};
    private static Vector3 V(System.Numerics.Vector3 v)=>new(v.X,v.Y,v.Z);
    private JewelArt(Node3D root,RaceCourse course){this.root=root;this.course=course;shape=course.Shape!;random=new(911+course.Key.Length*37+course.Key[0]);still=new Node3D{Name="JewelStage"};root.AddChild(still);}
    internal static JewelArt Build(Node3D root,RaceCourse course){var art=new JewelArt(root,course);art.Make();return art;}

    private string PlaceOf(int section)=>shape.Places[section].Length>0 ? shape.Places[section] : course.Key switch{"aquamarine"=>"lagoon","topaz"=>"sky","peridot"=>"forest","garnet"=>"canyon",_=>"temple"};
    private float R(float a,float b)=>a+(b-a)*(float)random.NextDouble();
    private static float Step(float a,float b,float x)=>Mathf.SmoothStep(a,b,x);

    private void Make()
    {
        Survey();Grid();Ground();Roads();Walls();Water();Decks();Tasks();Marks();
        StadiumRaceArt.Gate(root,V(course.Anchors[0]),false);StadiumRaceArt.Gate(root,V(course.Anchors[^1]),true);
        StadiumRaceArt.Podium(root,V(course.Anchors[^1])+new Vector3(0,0,5));
        Dress();BambooShrine.Join(still);GardenHorizon.Build(root);
    }

    // ---- Ground. ----
    // Where they swim: the bed is kept out of the lanes there, also on the outside of a bend by the shore.
    private readonly List<(Vector2 At,Vector2 Way,float Y)> lanes=new();
    private void Survey()
    {
        for(int i=1;i<course.Samples.Count;i++)
        {
            var p=course.Samples[i].Point;var was=course.Samples[i-1].Point.Position;var way=new Vector2(p.Position.X-was.X,p.Position.Z-was.Z);
            if(p.Surface==RaceSurface.Swim && way.LengthSquared()>.000001f)lanes.Add((new(p.Position.X,p.Position.Z),way.Normalized(),p.Position.Y-.12f));
        }
        for(int i=0;i<course.Samples.Count;i++)
        {
            var p=course.Samples[i].Point;var at=p.Position;string place=PlaceOf(p.Section);bool built=shape.Built.Contains(p.Section);
            // The ground at the foot of a wall stays low until the wall has passed over it.
            if(p.Surface==RaceSurface.Power || p.Section>0 && course.Surfaces[p.Section-1]==RaceSurface.Power && p.Fraction*course.Lengths[p.Section]<.75f)continue;
            if(p.Surface is RaceSurface.Fly or RaceSurface.Swim || built && place=="sky")continue;
            land.Add((at.X,at.Z,at.Y-(built ? place=="temple" ? .98f : .30f : 0),place));
        }
        // The low roads are measured closely, so that the ground does not stand up through a steep one.
        foreach(var (section,road) in shape.Lower)for(int i=0;i+1<road.Length;i++)
        {
            float steep=Mathf.Abs(road[i+1].Y-road[i].Y)/Mathf.Max(.05f,new Vector2(road[i+1].X-road[i].X,road[i+1].Z-road[i].Z).Length());
            for(int k=0;k<5;k++){var p=System.Numerics.Vector3.Lerp(road[i],road[i+1],k/5f);land.Add((p.X,p.Z,p.Y-Mathf.Min(.30f,.32f*steep),PlaceOf(section)));}
        }
        // Room behind the start and for the podium.
        void Yard(System.Numerics.Vector3 at,int section,float from,float to)
        {
            string place=PlaceOf(section);if(place=="sky")return;float y=at.Y-(shape.Built.Contains(section) ? place=="temple" ? .98f : .30f : 0);
            for(float z=from;z<=to;z+=.8f)foreach(float x in new[]{-2.4f,0,2.4f})land.Add((at.X+x,at.Z+z,y,place));
        }
        Yard(course.Anchors[0],0,-5,-.4f);Yard(course.Anchors[^1],course.Surfaces.Length-1,.4f,8);
    }
    private float Lie(float x,float z,out float d)
    {
        float best=float.MaxValue;var near=land[0];
        foreach(var p in land){float dx=p.X-x,dz=p.Z-z,q=dx*dx+dz*dz;if(q<best){best=q;near=p;}}
        d=Mathf.Sqrt(best);float n=relief.GetNoise2D(x,z),broad=relief.GetNoise2D(x*.31f+40,z*.31f-17),y=near.Y-.035f;
        switch(near.Place)
        {
            case "lagoon":y=Mathf.Lerp(y,Bed+n*.25f,Step(3.0f,7.6f,d))+Step(34,72,d+n*5)*13*(1+.4f*broad);break;
            case "sky":y=Mathf.Lerp(y,Valley+.5f*n,Step(3.1f,7.4f,d))+Step(16,48,d+n*5)*17*(1+.4f*broad)+Step(9,16,d)*.8f*n;break;
            case "canyon":
                float rise=Step(3.5f,6.6f,d+n*.8f)*(5.2f+2.6f*broad)+Step(9,30,d+n*4)*10*(1+.3f*broad),ledge=1.7f;
                // The walls stand in layers.
                float whole=Mathf.Floor(rise/ledge)*ledge,part=rise-whole;y+=Mathf.Lerp(rise,whole+ledge*Step(.55f,1,part/ledge),.62f);break;
            case "temple":y=(course.Key=="diamond" ? Mathf.Lerp(y,Valley,Step(9,17,d)) : y+.45f*Step(6,9,d)+.3f*n*Step(6,10,d))+Step(18,52,d+n*5)*12*(1+.35f*broad);break;
            default:y+=Step(3.4f,13,d)*(1.1f+n*1.6f)+Step(15,56,d+n*4)*13*(1+.35f*broad);break;
        }
        foreach(var lane in lanes)
        {
            var off=new Vector2(x,z)-lane.At;if(y<=lane.Y || Mathf.Abs(off.Dot(lane.Way))>.35f)continue;
            y=Mathf.Lerp(lane.Y,y,Step(2.7f,3.8f,Mathf.Abs(off.Cross(lane.Way))));
        }
        return y;
    }
    private static float[] Lines(float a,float b,float fine)
    {
        var lines=new List<float>();void Span(float from,float to,float step){for(float v=from;v<to-.001f;v+=step)if(lines.Count==0 || v>lines[^1]+.001f)lines.Add(v);}
        Span(a-84,a-20,6);Span(a-20,a-7,1.6f);Span(a-7,b+7,fine);Span(b+7,b+20,1.6f);Span(b+20,b+84,6);lines.Add(b+84);return lines.ToArray();
    }
    private void Grid()
    {
        xs=Lines(land.Min(p=>p.X),land.Max(p=>p.X),.6f);zs=Lines(land.Min(p=>p.Z),land.Max(p=>p.Z),.5f);high=new float[xs.Length,zs.Length];far=new float[xs.Length,zs.Length];
        System.Threading.Tasks.Parallel.For(0,xs.Length,i=>{for(int j=0;j<zs.Length;j++)high[i,j]=Lie(xs[i],zs[j],out far[i,j]);});
    }
    private (int I,float T) Cell(float[] lines,float v)
    {int i=Array.BinarySearch(lines,v);if(i<0)i=~i-1;i=Math.Clamp(i,0,lines.Length-2);return(i,Mathf.Clamp((v-lines[i])/(lines[i+1]-lines[i]),0,1));}
    private float On(float[,] map,float x,float z)
    {
        var (i,s)=Cell(xs,x);var (j,t)=Cell(zs,z);float a=map[i,j],b=map[i+1,j],c=map[i,j+1],d=map[i+1,j+1];
        return s+t<=1 ? a+(b-a)*s+(c-a)*t : d+(c-d)*(1-s)+(b-d)*(1-t);
    }
    internal float Height(float x,float z)=>On(high,x,z);
    private float Clear(float x,float z)=>On(far,x,z);
    private string PlaceAt(float x,float z){float best=float.MaxValue;string place="";foreach(var p in land){float q=(p.X-x)*(p.X-x)+(p.Z-z)*(p.Z-z);if(q<best){best=q;place=p.Place;}}return place;}
    private readonly record struct Look(Color Grass,Color Rock,string Leaves,string Tuft);
    private Look Style=>course.Key switch
    {
        "aquamarine"=>new(new("dfeccb"),new("a8a698"),"4f9a63","8cb765"),"topaz"=>new(new("ecd790"),new("b08a5c"),"d39a3c","d8b257"),"peridot"=>new(new("b9d79a"),new("6f7461"),"4d8a3d","74a848"),
        "garnet"=>new(new("e2b48a"),new("a3543c"),"8d9a52","c39a5a"),"onyx"=>new(new("a9c39c"),new("57545f"),"3f7560","5f8d63"),_=>new(new("d5e4d4"),new("8f98a8"),"5d9a78","8bb48c")
    };
    private void Ground()
    {
        var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);var look=Style;bool sandy=course.Key is "aquamarine" or "diamond",red=course.Key=="garnet";
        for(int j=0;j<zs.Length;j++)for(int i=0;i<xs.Length;i++)
        {
            float slope=0;
            if(i>0 && i<xs.Length-1)slope=Mathf.Abs(high[i+1,j]-high[i-1,j])/(xs[i+1]-xs[i-1]);
            if(j>0 && j<zs.Length-1)slope=Mathf.Max(slope,Mathf.Abs(high[i,j+1]-high[i,j-1])/(zs[j+1]-zs[j-1]));
            float path=1-Step(2.7f,4.2f,far[i,j]),rock=Step(.70f,1.2f,slope),sand=sandy ? 1-Step(.02f,.42f,high[i,j]) : 0;if(red){path=Mathf.Max(path,.55f);rock=Mathf.Max(rock,.25f);}
            s.SetColor(new(path*(1-rock)*(1-sand),rock,sand*(1-rock)));s.AddVertex(new(xs[i],high[i,j],zs[j]));
        }
        int w=xs.Length;for(int j=0;j+1<zs.Length;j++)for(int i=0;i+1<w;i++){int a=j*w+i;foreach(int k in new[]{a,a+1,a+w,a+1,a+w+1,a+w})s.AddIndex(k);}
        s.GenerateNormals();var mesh=new MeshInstance3D{Name="JewelLand",Mesh=s.Commit(),MaterialOverride=GardenSurfaceMaterials.Terrain(look.Grass,look.Rock)};root.AddChild(mesh);mesh.CreateTrimeshCollision();
    }
    private Vector3 Edge(float distance,float side,float up=0)=>V(course.Position(distance,side,null))+Vector3.Up*up;
    private static void Quad(SurfaceTool s,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color){foreach(var p in new[]{a,b,c,b,d,c}){s.SetColor(color);s.AddVertex(p);}}
    private void Roads()
    {
        var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);
        for(int i=1;i<course.Samples.Count;i++)
        {
            var (from,_)=course.Samples[i-1];var (to,p)=course.Samples[i];if(p.Surface!=RaceSurface.Run || shape.Built.Contains(p.Section))continue;
            bool wet=p.Position.Y<-.06f;Quad(s,Edge(from,-2.6f,.015f),Edge(from,2.6f,.015f),Edge(to,-2.6f,.015f),Edge(to,2.6f,.015f),wet ? new(0,0,1) : new(1,0,0));
        }
        foreach(var road in shape.Lower.Values)for(int i=1;i<road.Length;i++)
        {
            Vector3 P(int k,float side){var d=road[Math.Min(road.Length-1,k+1)]-road[Math.Max(0,k-1)];var f=new Vector3(d.X,0,d.Z).Normalized();return V(road[k])+new Vector3(f.Z,0,-f.X)*side+Vector3.Up*.02f;}
            Quad(s,P(i-1,-2.3f),P(i-1,2.3f),P(i,-2.3f),P(i,2.3f),new(1,0,0));
        }
        s.GenerateNormals();if(s.Commit() is {} mesh && mesh.GetSurfaceCount()>0){var road=new MeshInstance3D{Name="JewelRoad",Mesh=mesh,MaterialOverride=GardenSurfaceMaterials.Terrain(Style.Grass,Style.Rock)};root.AddChild(road);road.CreateTrimeshCollision();}
    }
    private static string Of(Color c)=>FormattableString.Invariant($"vec3({c.R:0.000},{c.G:0.000},{c.B:0.000})");
    // A face to climb: layers of rock, with a ledge for the paws every half metre.
    private void Walls()
    {
        var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);bool any=false;
        for(int i=1;i<course.Samples.Count;i++)
        {
            var (from,_)=course.Samples[i-1];var (to,p)=course.Samples[i];if(p.Surface!=RaceSurface.Power)continue;any=true;
            Quad(s,Edge(from,-3.1f,.015f),Edge(from,3.1f,.015f),Edge(to,-3.1f,.015f),Edge(to,3.1f,.015f),Colors.White);
        }
        if(!any)return;s.GenerateNormals();var rock=Style.Rock;
        var skin=BambooShrine.Skin($"float n=noise(at*2.1),f=noise(at*11.0),layer=noise(vec3(3.0,at.y*3.1+n*.5,1.0));vec3 c=mix({Of(rock.Darkened(.18f))},{Of(rock.Lightened(.22f))},layer*.75+f*.25);float hold=smoothstep(.40,.47,abs(fract(at.y*2.0+n*.12)-.5));ALBEDO=c*(1.0-.34*hold)*(.86+.14*n);");
        skin.Shader=new(){Code=skin.Shader.Code.Replace("shader_type spatial;","shader_type spatial;\nrender_mode cull_disabled;")};
        var wall=new MeshInstance3D{Name="JewelWalls",Mesh=s.Commit(),MaterialOverride=skin};root.AddChild(wall);wall.CreateTrimeshCollision();
    }
    private void Water()
    {
        if(land.All(p=>p.Place!="lagoon"))return;float level=StadiumRaceArt.PoolLevel;
        var swim=course.Samples.Where(s=>s.Point.Surface==RaceSurface.Swim).Select(s=>s.Point.Position).ToArray();float from=swim.Min(p=>p.Z)-14,to=swim.Max(p=>p.Z)+14;if(course.Key=="aquamarine"){from-=60;to+=60;}
        var sheet=new MeshInstance3D{Name="JewelWater",Mesh=new PlaneMesh{Size=new(170,to-from),SubdivideWidth=30,SubdivideDepth=30},Position=new(0,level,(from+to)*.5f),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,MaterialOverride=Sea()};root.AddChild(sheet);
        // Where the stream runs, foam runs with it.
        var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);bool any=false;
        for(int i=1;i<course.Samples.Count;i++)
        {
            var (a,_)=course.Samples[i-1];var (b,p)=course.Samples[i];if(p.Surface!=RaceSurface.Swim || !shape.Current.TryGetValue(p.Section,out float speed))continue;any=true;
            void P(float d,float side){s.SetUV(new(side,d));s.SetUV2(new(speed,0));var at=Edge(d,side*3.4f);at.Y=level+.014f;s.AddVertex(at);}
            P(a,-1);P(a,1);P(b,-1);P(a,1);P(b,1);P(b,-1);
        }
        if(!any)return;s.GenerateNormals();
        root.AddChild(new MeshInstance3D{Name="JewelCurrent",Mesh=s.Commit(),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,MaterialOverride=new ShaderMaterial{Shader=new(){Code="""
            shader_type spatial;render_mode cull_disabled,depth_draw_never;varying float speed;
            float hash(vec2 p){p=fract(p*vec2(.3183,.3678)+.1);p*=17.0;return fract(p.x*p.y*(p.x+p.y));}
            float noise(vec2 x){vec2 i=floor(x),f=fract(x);f=f*f*(3.0-2.0*f);return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);}
            void vertex(){speed=UV2.x;}
            void fragment(){
                float run=UV.y-TIME*speed*3.2,streak=noise(vec2(UV.x*9.0,run*.55))*.65+noise(vec2(UV.x*21.0+3.0,run*1.1))*.35;
                float edge=smoothstep(1.0,.72,abs(UV.x));ALBEDO=vec3(.93,.99,1.0);ALPHA=smoothstep(.58,.80,streak)*edge*.62;ROUGHNESS=.3;
            }
            """}}});
    }

    // Warm clear water: turquoise where one looks across it, the drowned stones still to be seen where one looks down.
    private static ShaderMaterial Sea()=>new(){Shader=new(){Code="""
        shader_type spatial;render_mode cull_disabled;varying vec3 world;
        float hash(vec2 p){p=fract(p*vec2(.3183,.3678)+.1);p*=17.0;return fract(p.x*p.y*(p.x+p.y));}
        float noise(vec2 x){vec2 i=floor(x),f=fract(x);f=f*f*(3.0-2.0*f);return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);}
        void vertex(){world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;}
        void fragment(){
            vec2 p=world.xz;float a=noise(p*1.7+vec2(TIME*.32,TIME*.21)),b=noise(p*2.6-vec2(TIME*.27,TIME*.38));
            float net=1.0-abs(a+b-1.0)*2.2;float light=smoothstep(.80,.99,net);
            float across=pow(1.0-clamp(abs(dot(normalize(NORMAL),normalize(VIEW))),0.0,1.0),1.6);
            ALBEDO=mix(mix(vec3(.10,.55,.60),vec3(.05,.36,.52),across),vec3(.80,.97,.94),light*.42);
            ALPHA=clamp(.46+across*.42+light*.14,0.0,.93);ROUGHNESS=.16;SPECULAR=.55;
            NORMAL=normalize(NORMAL+vec3(a-.5,0.0,b-.5)*.10);
        }
        """}};

    // ---- Built road: terraces, bridge ends, halls. ----
    private ShaderMaterial Paving(string place)
    {
        var (a,b,gap)=course.Key switch{"aquamarine"=>("bccfc8","d9e3da","86a29e"),"topaz"=>("d8b778","f0dca6","a5814e"),"onyx"=>("28262f","403d4b","b9964a"),_=>place=="temple" ? ("8d93a4","b3b9c6","d7c27a") : ("c3d0e2","dfe8f3","90a7c0")};
        string gloss=course.Key=="onyx" ? "ROUGHNESS=.34;SPECULAR=.5;" : "ROUGHNESS=.7;";
        return BambooShrine.Skin($"vec2 t=at.xz*vec2(1.15,1.15);t.x+=.5*step(1.0,mod(floor(t.y),2.0));vec2 e=abs(fract(t)-.5);float seam=smoothstep(.465,.49,max(e.x,e.y))*step(.6,up.y),n=noise(at*1.6),f=noise(at*12.0),one=noise(vec3(floor(t),2.0)*3.7);ALBEDO=mix(mix({Of(new(a))},{Of(new(b))},one*.6+n*.3+f*.1),{Of(new(gap))},seam*.8);{gloss}");
    }
    private float Wide(int section)=>PlaceOf(section)=="temple" ? 4.5f : 2.95f;
    private void Slab(SurfaceTool s,Vector3 al,Vector3 ar,Vector3 bl,Vector3 br,float thick,bool front,bool back)
    {
        var down=Vector3.Down*thick;Quad(s,al,ar,bl,br,Colors.White);Quad(s,al+down,al,bl+down,bl,Colors.White);Quad(s,ar,ar+down,br,br+down,Colors.White);
        if(front)Quad(s,al+down,ar+down,al,ar,Colors.White);if(back)Quad(s,bl,br,bl+down,br+down,Colors.White);
    }
    private void Decks()
    {
        foreach(var group in Enumerable.Range(0,course.Surfaces.Length).Where(shape.Built.Contains).GroupBy(PlaceOf))
        {
            var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);bool temple=group.Key=="temple",sky=group.Key=="sky";float thick=temple ? 1.3f : .5f;
            foreach(int section in group)
            {
                float start=course.Lengths.Take(section).Sum(),end=start+course.Lengths[section],wide=Wide(section);var cuts=course.Tasks.Where(t=>t.Kind==RaceTaskKind.Trap && t.At>=start && t.At<end).Select(t=>(From:t.At+.12f,To:t.At+.80f)).ToArray();
                var marks=Enumerable.Range(0,(int)(course.Lengths[section]/.5f)+1).Select(i=>start+i*.5f).Append(end).Concat(cuts.SelectMany(c=>new[]{c.From,c.To})).Where(d=>d<=end).Distinct().OrderBy(d=>d).ToArray();
                bool first=section==0 || !shape.Built.Contains(section-1),last=section+1==course.Surfaces.Length || !shape.Built.Contains(section+1);
                for(int i=1;i<marks.Length;i++)
                {
                    float a=marks[i-1],b=marks[i];if(b-a<.002f)continue;bool hole=cuts.Any(c=>a>=c.From-.001f && b<=c.To+.001f);
                    if(!hole)Slab(s,Edge(a,-wide),Edge(a,wide),Edge(b,-wide),Edge(b,wide),thick,first && i==1 || cuts.Any(c=>Mathf.Abs(c.To-a)<.002f),last && i==marks.Length-1 || cuts.Any(c=>Mathf.Abs(c.From-b)<.002f));
                    else foreach(int side in new[]{-1,1}){float x=side*2.24f,y=side*wide;var (l,r)=side<0 ? (y,x) : (x,y);Slab(s,Edge(a,l),Edge(a,r),Edge(b,l),Edge(b,r),thick,false,false);}
                    if(hole)Quad(s,Edge(a,-2.3f,-.66f),Edge(a,2.3f,-.66f),Edge(b,-2.3f,-.66f),Edge(b,2.3f,-.66f),Colors.White);
                }
            }
            // Yards behind the start and round the podium.
            void Yard(System.Numerics.Vector3 at,int section,float from,float to)
            {
                if(!shape.Built.Contains(section) || PlaceOf(section)!=group.Key)return;var p=V(at);float w=Wide(section)+(to>0 ? 1.2f : 0);
                Slab(s,p+new Vector3(-w,0,from),p+new Vector3(w,0,from),p+new Vector3(-w,0,to),p+new Vector3(w,0,to),thick,true,true);if(sky)foreach(float z in new[]{from+1,to-1})foreach(float x in new[]{-w+.8f,w-.8f})Pier(p+new Vector3(x,-thick,z),.55f);
            }
            Yard(course.Anchors[0],0,-5,0);Yard(course.Anchors[^1],course.Surfaces.Length-1,0,8.6f);
            s.GenerateNormals();var skin=Paving(group.Key);skin.Shader=new(){Code=skin.Shader.Code.Replace("shader_type spatial;","shader_type spatial;\nrender_mode cull_disabled;")};
            var deck=new MeshInstance3D{Name="JewelDeck",Mesh=s.Commit(),MaterialOverride=skin};root.AddChild(deck);deck.CreateTrimeshCollision();
            if(sky)foreach(int section in group)
            {
                float start=course.Lengths.Take(section).Sum(),length=course.Lengths[section];
                for(float d=.7f;d<length;d+=Mathf.Max(2.4f,(length-1.4f)/2))foreach(int side in new[]{-1,1})Pier(Edge(start+d,side*2.2f,-thick),.42f);
            }
        }
    }
    private void Pier(Vector3 top,float radius)
    {
        float foot=Height(top.X,top.Z)-.4f,tall=top.Y-foot;if(tall<.5f)return;
        still.AddChild(new MeshInstance3D{Mesh=new CylinderMesh{TopRadius=radius,BottomRadius=radius*1.18f,Height=tall,RadialSegments=14},Position=new(top.X,foot+tall*.5f,top.Z),MaterialOverride=Trim});
        still.AddChild(new MeshInstance3D{Mesh=new BoxMesh{Size=new(radius*2.9f,.28f,radius*2.9f)},Position=top+Vector3.Down*.12f,MaterialOverride=Trim});
    }
    private ShaderMaterial? trim;
    // The plain stone of a course: piers, walls, frames.
    private ShaderMaterial Trim=>trim ??= course.Key switch{"aquamarine"=>MarbleIsle.Marble("e4efe9",.34f,.42f),"topaz"=>MarbleIsle.Marble("e6c98c",.22f,.62f),"onyx"=>MarbleIsle.Marble("5a5566",.5f,.30f),"garnet"=>MarbleIsle.Marble("b0644a",.28f,.72f),"peridot"=>BambooShrine.Stone(),_=>MarbleIsle.Marble("dde6f2",.30f,.26f)};
    private MeshInstance3D Piece(Mesh mesh,Vector3 at,Material skin,Vector3 turn=default,float size=1,bool solid=false)
    {var n=new MeshInstance3D{Mesh=mesh,Position=at,Rotation=turn,Scale=Vector3.One*size,MaterialOverride=skin};still.AddChild(n);if(solid){var body=new StaticBody3D{Position=at,Rotation=turn};body.AddChild(new CollisionShape3D{Shape=mesh.CreateConvexShape()});root.AddChild(body);}return n;}
    private static float Yaw(System.Numerics.Vector3 d)=>Mathf.Atan2(d.X,d.Z);

    // The signs in front of water, walls and air.
    private void Marks()
    {
        float start=0;
        for(int i=0;i<course.Surfaces.Length;i++)
        {
            var surface=course.Surfaces[i];
            if(surface is RaceSurface.Swim or RaceSurface.Fly or RaceSurface.Power && (i==0 || course.Surfaces[i-1]!=surface))
            {
                var (color,word)=surface switch{RaceSurface.Swim=>("4f9fd8","SWIM"),RaceSurface.Power=>("e0703a","CLIMB"),_=>("f2c94c","FLY")};float d=Mathf.Max(0,start-(surface==RaceSurface.Power ? .9f : 1.5f)),yaw=Yaw(course.Tangent(d));
                foreach(int side in new[]{-1,1})
                {
                    var foot=Edge(d,side*2.85f);var pole=new Node3D{Position=foot,Rotation=new(0,yaw,0)};root.AddChild(pole);
                    GardenArt.Cylinder(pole,Vector3.Up*.8f,.035f,1.6f,new("e8e1cc"));GardenArt.Shape(pole,new BoxMesh(),new(side*.26f,1.38f,0),new(.48f,.30f,.025f),new(color));
                    if(side>0)pole.AddChild(new Label3D{Text=word,Position=new(0,1.8f,0),FontSize=56,PixelSize=.0045f,Billboard=BaseMaterial3D.BillboardModeEnum.FixedY,Modulate=new Color(color).Darkened(.15f),OutlineSize=8,OutlineModulate=new("fff8e4")});
                }
            }
            start+=course.Lengths[i];
        }
    }
}
