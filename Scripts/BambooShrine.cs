using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The Hidden Shrine: an old Shinto shrine in a bamboo forest, as they stand in the hills round Kyoto. A path of red
// torii climbs through the bamboo to a mossy court. Nobody keeps it any more; only wild Pets live here.
internal static class BambooShrine
{
    internal static readonly Rect2 Bounds=new(-23,-33,46,58);
    internal const float Court=2.4f;
    internal static readonly Vector2 Hall=new(0,-26.2f),Bell=new(0,-22.0f),Basin=new(7.4f,-13.2f),Persimmon=new(-8.6f,-12.6f),Cedar=new(12.4f,-24.6f),Fox=new(3.0f,-20.6f),Small=new(-11.6f,-23.2f),Wishes=new(8.6f,-20.4f);
    private static readonly Vector2[] Way=NatureTerrain.SmoothPath(new(0,25),new(0,17),new(1.5f,11),new(1.2f,5),new(-1.3f,0),new(-1.0f,-5),new(0,-10),new(0,-15),new(0,-21));
    private static readonly Vector2[][] Paths={Way,NatureTerrain.SmoothPath(new(0,-14),new(3.6f,-14),new(6,-13.4f)),NatureTerrain.SmoothPath(new(0,-13),new(-4,-12.6f),new(-7,-12.8f)),NatureTerrain.SmoothPath(new(0,-18),new(-6,-20),new(-10.2f,-21.6f)),NatureTerrain.SmoothPath(new(0,-18),new(6,-18.6f),new(10.6f,-22.4f))};
    private static float Open(Vector2 p)=>((p-new Vector2(0,-18.6f))/new Vector2(14.2f,10.2f)).Length();
    internal static float Height(float x,float z)
    {
        var p=new Vector2(x,z);float climb=Court*Mathf.SmoothStep(12,-7,z);
        float roll=.34f*Mathf.Sin(x*.27f+.8f)*Mathf.Cos(z*.21f)+.12f*Mathf.Sin(x*.61f+z*.43f);
        roll*=Mathf.SmoothStep(1.4f,5,NatureTerrain.PathDistance(p,new[]{Way}))*Mathf.SmoothStep(.85f,1.35f,Open(p));
        float bank=.55f*Mathf.SmoothStep(2.2f,6,NatureTerrain.PathDistance(p,new[]{Way}))*Mathf.SmoothStep(-9,-3,z)*Mathf.SmoothStep(16,10,z);
        float edge=Mathf.Max(Mathf.SmoothStep(18,34,Mathf.Abs(x)),Mathf.Max(Mathf.SmoothStep(29,44,-z),Mathf.SmoothStep(26,38,z)));
        return climb+roll+bank+edge*3.6f;
    }
    private static float Bed(float x,float z)=>Site.Water.Bed(x,z);
    internal static Vector3 On(Vector2 p,float up=0)=>new(p.X,Bed(p.X,p.Y)+up,p.Y);
    internal static readonly ExpeditionSite Site=new(Bounds,(x,z)=>Bed(x,z),ExpeditionSite.Dry("HiddenShrine",Bounds,Height),
        new Vector2[]{new(0,17),new(1,6),new(-1,-5),new(-5,-17),new(5,-17),new(9,-14)},Build,new(0,.03f,18));

    // ---- What it is made of ----
    private const string Grain="""
        float hash(vec3 p){p=fract(p*.3183+vec3(.1,.17,.13));p*=17.0;return fract(p.x*p.y*p.z*(p.x+p.y+p.z));}
        float noise(vec3 x){vec3 i=floor(x),f=fract(x);f=f*f*(3.0-2.0*f);
            return mix(mix(mix(hash(i),hash(i+vec3(1,0,0)),f.x),mix(hash(i+vec3(0,1,0)),hash(i+vec3(1,1,0)),f.x),f.y),
                mix(mix(hash(i+vec3(0,0,1)),hash(i+vec3(1,0,1)),f.x),mix(hash(i+vec3(0,1,1)),hash(i+vec3(1,1,1)),f.x),f.y),f.z);}
        """;
    internal static ShaderMaterial Skin(string body,bool local=false,string head="")=>new(){Shader=Shared("shader_type spatial;\n"+head+"varying vec3 at;varying vec3 up;\nvoid vertex(){at="+(local ? "VERTEX" : "(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz")+";up=normalize((MODEL_MATRIX*vec4(NORMAL,0.0)).xyz);}\n"+Grain+"void fragment(){ROUGHNESS=.93;SPECULAR=.18;\n"+body+"}")};
    // One shader for one text, however many pieces wear it.
    private static readonly Dictionary<string,Shader> shaders=new();
    private static Shader Shared(string code)=>shaders.TryGetValue(code,out var known) ? known : shaders[code]=new(){Code=code};
    // Old lacquer: faded vermilion, worn at the edges, green near the ground.
    internal static ShaderMaterial Vermilion(float ground=0)
    {
        var skin=Skin("float n=noise(at*2.3),f=noise(at*vec3(17.0,3.0,17.0));vec3 red=mix(vec3(.62,.16,.09),vec3(.78,.27,.14),n);red=mix(red,vec3(.42,.27,.20),smoothstep(.62,.86,f*.7+n*.4));float moss=smoothstep(.75,.0,at.y-foot+n*.5);ALBEDO=mix(red,vec3(.20,.28,.12),moss*.75);ROUGHNESS=.78;",head:"uniform float foot;");
        skin.SetShaderParameter("foot",ground);return skin;
    }
    internal static ShaderMaterial Stone()=>Skin("float n=noise(at*1.7),f=noise(at*13.0);vec3 grey=mix(vec3(.36,.37,.35),vec3(.55,.55,.51),n*.7+f*.3);float moss=smoothstep(.42,.75,up.y*.55+n*.65)+.5*smoothstep(.55,.8,noise(at*3.1+7.0));ALBEDO=mix(grey,mix(vec3(.19,.29,.10),vec3(.33,.43,.16),f),clamp(moss,0.0,1.0)*.85);");
    internal static ShaderMaterial Timber(string dark="4a3426",string light="6d5039")
    {var a=new Color(dark);var b=new Color(light);string V(Color c)=>FormattableString.Invariant($"vec3({c.R:0.000},{c.G:0.000},{c.B:0.000})");return Skin($"float n=noise(at*vec3(5.0,5.0,5.0)),f=noise(at*vec3(31.0,4.0,31.0));ALBEDO=mix({V(a)},{V(b)},n*.5+f*.5);");}
    // Layers of cypress bark, mossy where it stays wet.
    private static ShaderMaterial Bark()=>Skin("float n=noise(at*.9),f=noise(at*vec3(22.0,9.0,22.0)),line=smoothstep(.30,.0,abs(fract(at.y*7.5+n*.4)-.5));vec3 bark=mix(vec3(.21,.16,.12),vec3(.36,.29,.22),f)*(1.0-.32*line);float moss=smoothstep(.48,.72,noise(at*1.4+3.0)*.8+.25*f)*smoothstep(.2,.7,up.y);ALBEDO=mix(bark,mix(vec3(.20,.30,.10),vec3(.36,.46,.17),f),moss*.9);");
    private static readonly StandardMaterial3D black=new(){AlbedoColor=new("26231f"),Roughness=.7f};
    private static readonly Dictionary<(string,float),StandardMaterial3D> plain=new();
    internal static StandardMaterial3D Plain(string color,float rough=.85f)=>plain.TryGetValue((color,rough),out var known) ? known : plain[(color,rough)]=new(){AlbedoColor=new(color),Roughness=rough};

    // ---- Pieces ----
    // Hundreds of small beams, stones and ropes that never move become one piece for every material and stretch of the way.
    internal static void Join(Node3D root)
    {
        var groups=new Dictionary<(Material Skin,int Part,bool Shadow,bool Indexed),List<(Mesh Mesh,int Surface,Transform3D Pose)>>();var gone=new List<MeshInstance3D>();
        void Visit(Node n,Transform3D pose)
        {
            foreach(var child in n.GetChildren())
            {
                if(child is not Node3D c || child is PlaceMission)continue;
                var at=pose*c.Transform;Visit(c,at);if(c is not MeshInstance3D{Mesh:{} mesh} m || c.GetChildCount()>0 || m.Name.ToString().StartsWith("ShrineGround",StringComparison.Ordinal) || m.MaterialOverride is ShaderMaterial{Shader:{} worn} && worn.Code.Contains("at=VERTEX") || mesh.GetFaces().Length>9000)continue;
                for(int s=0;s<mesh.GetSurfaceCount();s++)
                {
                    var skin=m.MaterialOverride ?? mesh.SurfaceGetMaterial(s);var key=(skin,Mathf.FloorToInt((at.Origin.Z+40)/12),m.CastShadow!=GeometryInstance3D.ShadowCastingSetting.Off,
                        mesh.SurfaceGetArrays(s)[(int)Mesh.ArrayType.Index].VariantType!=Variant.Type.Nil); // the two kinds do not mix in one SurfaceTool
                    if(!groups.TryGetValue(key,out var list))groups[key]=list=new();list.Add((mesh,s,at));
                }
                gone.Add(m);
            }
        }
        Visit(root,Transform3D.Identity);foreach(var m in gone){m.GetParent().RemoveChild(m);m.Free();}
        foreach(var (key,list) in groups)
        {
            var one=new SurfaceTool();foreach(var (mesh,surface,at) in list)one.AppendFrom(mesh,surface,at);
            root.AddChild(new MeshInstance3D{Name="Joined",Mesh=one.Commit(),MaterialOverride=key.Skin,CastShadow=key.Shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off});
        }
    }
    internal static MeshInstance3D Box(Node3D root,Vector3 at,Vector3 size,Material material,float yaw=0,float roll=0)
    {var n=new MeshInstance3D{Mesh=new BoxMesh{Size=size},Position=at,Rotation=new(0,yaw,roll),MaterialOverride=material};root.AddChild(n);return n;}
    internal static MeshInstance3D Post(Node3D root,Vector3 foot,float height,float radius,Material material,float lean=0,int sides=12)
    {var n=new MeshInstance3D{Mesh=new CylinderMesh{TopRadius=radius*.92f,BottomRadius=radius,Height=height,RadialSegments=sides},Position=foot+Vector3.Up*height*.5f,Rotation=new(0,0,lean),MaterialOverride=material};root.AddChild(n);return n;}
    internal static MeshInstance3D Turned(Node3D root,(float R,float Y)[] line,Vector3 at,Material material,int around=6,float yaw=0)
    {var n=new MeshInstance3D{Mesh=MarbleIsle.Lathe(line,around),Position=at,Rotation=new(0,yaw,0),MaterialOverride=material};root.AddChild(n);return n;}
    // The upper beam of a torii rises towards its ends.
    private static Mesh Kasagi(float wide,float thick,float deep,float rise)
    {
        var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);const int n=14;
        Vector3 P(int i,int c){float k=i/(float)n*2-1,y=rise*k*k*Mathf.Abs(k);float flare=1+.06f*Mathf.Abs(k);return new(k*wide*.5f+(c is 1 or 2 ? .06f*Mathf.Sign(k)*Mathf.Abs(k) : 0),y+(c is 1 or 2 ? thick : 0),(c is 0 or 1 ? -1 : 1)*deep*.5f*flare);}
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d){foreach(var v in new[]{a,b,c,a,c,d})s.AddVertex(v);}
        for(int i=0;i<n;i++)for(int c=0;c<4;c++){int e=(c+1)%4;Quad(P(i,c),P(i+1,c),P(i+1,e),P(i,e));}
        Quad(P(0,3),P(0,2),P(0,1),P(0,0));Quad(P(n,0),P(n,1),P(n,2),P(n,3));s.GenerateNormals();return s.Commit();
    }
    internal static Node3D Torii(Node3D root,Vector3 at,float yaw,float wide,float high,Material red,Material top,bool solid=true,bool tablet=false)
    {
        var gate=new Node3D{Name="Torii",Position=at,Rotation=new(0,yaw,0)};root.AddChild(gate);float r=.052f*high;
        foreach(int side in new[]{-1,1})
        {
            Post(gate,new(side*wide*.5f,-.25f,0),high+.25f,r,red,side*.035f);Post(gate,new(side*(wide*.5f+.01f),-.2f,0),.2f+.10f*high,r*1.32f,top);
            if(solid)ExpeditionSite.Solid(gate,new CylinderShape3D{Radius=r*1.4f,Height=high},new(Basis.Identity,new(side*wide*.5f,high*.5f,0)));
        }
        gate.AddChild(new MeshInstance3D{Mesh=Kasagi(wide*1.52f,.055f*high,.105f*high,.055f*high),Position=new(0,high*.985f,0),MaterialOverride=red});
        gate.AddChild(new MeshInstance3D{Mesh=Kasagi(wide*1.60f,.030f*high,.135f*high,.060f*high),Position=new(0,high*1.04f,0),MaterialOverride=top});
        Box(gate,new(0,high*.80f,0),new(wide*1.22f,.065f*high,.050f*high),red);
        if(tablet){Box(gate,new(0,high*.905f,.03f),new(.13f*high,.17f*high,.05f),top);Box(gate,new(0,high*.905f,.06f),new(.10f*high,.14f*high,.03f),Plain("b99a55",.5f));}
        return gate;
    }
    // A rope of rice straw with white paper lightning.
    internal static Node3D Rope(Node3D root,Vector3 a,Vector3 b,float thick,int papers,float sag)
    {
        var rope=new Node3D{Name="Shimenawa"};root.AddChild(rope);var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);const int n=26;
        Vector3 At(float t)=>a.Lerp(b,t)+Vector3.Down*sag*4*t*(1-t);var along=(b-a).Normalized();var out_=along.Cross(Vector3.Up).Normalized();
        for(int strand=0;strand<2;strand++)for(int i=0;i<n;i++)
        {
            Vector3 Twist(int k){float t=k/(float)n,turn=t*Mathf.Tau*5+strand*Mathf.Pi,w=thick*(.45f+.55f*Mathf.Sin(t*Mathf.Pi));return At(t)+(Vector3.Up*Mathf.Cos(turn)+out_*Mathf.Sin(turn))*w*.45f;}
            float W(int k)=>thick*(.45f+.55f*Mathf.Sin(k/(float)n*Mathf.Pi))*.62f;NatureModels.Tube(s,Twist(i),Twist(i+1),W(i),W(i+1),7);
        }
        s.GenerateNormals();rope.AddChild(new MeshInstance3D{Mesh=s.Commit(),MaterialOverride=Plain("b79a5e",.95f)});
        var paper=new StandardMaterial3D{AlbedoColor=new("f1eee4"),Roughness=.9f,CullMode=BaseMaterial3D.CullModeEnum.Disabled};
        for(int i=0;i<papers;i++)
        {
            var hang=new Node3D{Position=At((i+.5f)/papers)+Vector3.Down*thick*.6f,Rotation=new(0,Mathf.Atan2(out_.X,out_.Z),0)};rope.AddChild(hang);float size=Mathf.Clamp(thick*1.6f,.09f,.17f);
            for(int k=0;k<4;k++)Box(hang,new((k%2==0 ? -1 : 1)*size*.32f,-size*(.42f+k*.72f),.004f*k),new(size*.72f,size*.86f,.004f),paper,0,(k%2==0 ? 1 : -1)*.32f);
        }
        return rope;
    }
    // A stone lantern. The fire in it is lit by the wild ones, one more for every friend.
    internal static StandardMaterial3D StoneLantern(Node3D root,Vector3 at,float size,Material stone,bool solid=true)
    {
        var lamp=new Node3D{Name="StoneLantern",Position=at,Scale=Vector3.One*size,Rotation=new(0,at.X*1.7f,0)};root.AddChild(lamp);
        Turned(lamp,new[]{(0f,-.2f),(.36f,-.2f),(.36f,.08f),(.27f,.17f),(.15f,.20f),(.125f,.30f),(.125f,.80f),(.16f,.86f),(.30f,.98f),(.30f,1.05f),(0,1.05f)},Vector3.Zero,stone,6);
        var fire=new StandardMaterial3D{AlbedoColor=new("6d5a42"),EmissionEnabled=true,Emission=new("ffb35c"),EmissionEnergyMultiplier=0,Roughness=.9f};
        Turned(lamp,new[]{(0f,1.05f),(.155f,1.05f),(.155f,1.36f),(0,1.36f)},Vector3.Zero,fire,6);
        for(int i=0;i<6;i++){float a=i*Mathf.Tau/6;Box(lamp,new(Mathf.Sin(a)*.18f,1.205f,Mathf.Cos(a)*.18f),new(.07f,.31f,.07f),stone,a);}
        Turned(lamp,new[]{(0f,1.35f),(.40f,1.33f),(.43f,1.40f),(.24f,1.52f),(.09f,1.62f),(.06f,1.66f),(.10f,1.72f),(.085f,1.80f),(0,1.89f)},Vector3.Zero,stone,6);
        if(solid)ExpeditionSite.Solid(lamp,new CylinderShape3D{Radius=.34f,Height=2},new(Basis.Identity,Vector3.Up));
        return fire;
    }
    // The fox of the shrine: sits upright, its tail along its back, a red bib round its neck.
    internal static Node3D StoneFox(Node3D root,Vector3 at,float yaw,Material stone,float size=1,bool plinth=true)
    {
        var fox=new Node3D{Name="StoneFox",Position=at,Rotation=new(0,yaw,0),Scale=Vector3.One*size};root.AddChild(fox);float up=plinth ? .72f : 0;
        if(plinth){Box(fox,new(0,.20f,0),new(.92f,.56f,1.1f),stone);Box(fox,new(0,.58f,0),new(.74f,.28f,.92f),stone);ExpeditionSite.Solid(fox,new BoxShape3D{Size=new(.92f,2.2f,1.1f)},new(Basis.Identity,Vector3.Up));}
        var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);Vector3 P(float x,float y,float z)=>new(x,up+y,z);
        void Limb(float ra,float rb,params Vector3[] line){for(int i=0;i+1<line.Length;i++){float a=Mathf.Lerp(ra,rb,i/(line.Length-1f)),b=Mathf.Lerp(ra,rb,(i+1)/(line.Length-1f));NatureModels.Tube(s,line[i],line[i+1],a,b,10);}}
        Limb(.23f,.125f,P(0,.10f,-.24f),P(0,.24f,-.20f),P(0,.44f,-.07f),P(0,.62f,.05f),P(0,.80f,.10f));
        foreach(int side in new[]{-1,1}){Limb(.075f,.050f,P(side*.10f,.50f,.10f),P(side*.105f,.24f,.17f),P(side*.105f,.02f,.17f));Limb(.12f,.09f,P(side*.17f,.20f,-.16f),P(side*.19f,.10f,.02f),P(side*.17f,.05f,.14f));Limb(.045f,.045f,P(side*.105f,.03f,.15f),P(side*.105f,.03f,.25f));}
        Limb(.10f,.022f,P(0,.10f,-.42f),P(0,.34f,-.50f),P(.03f,.62f,-.42f),P(.05f,.86f,-.34f),P(.06f,1.02f,-.40f));Limb(.02f,.11f,P(0,.04f,-.34f),P(0,.10f,-.42f));
        Limb(.030f,.030f,P(0,.80f,.10f),P(0,.82f,.13f));foreach(int side in new[]{-1,1})Limb(.062f,.006f,P(side*.080f,.94f,.08f),P(side*.115f,1.16f,.05f));Limb(.095f,.030f,P(0,.86f,.17f),P(0,.82f,.29f),P(0,.80f,.38f));
        s.GenerateNormals();fox.AddChild(new MeshInstance3D{Mesh=s.Commit(),MaterialOverride=stone});var ball=new SphereMesh{Radius=1,Height=2,RadialSegments=16,Rings=9};
        void Round(Vector3 p,Vector3 r,Material m){fox.AddChild(new MeshInstance3D{Mesh=ball,Position=p,Scale=r,MaterialOverride=m});}
        Round(P(0,.88f,.12f),new(.135f,.115f,.14f),stone);Round(P(0,.12f,-.24f),new(.25f,.16f,.24f),stone);
        var red=Plain("a8302a",.9f);Round(P(0,.70f,.075f),new(.165f,.055f,.150f),red);var bib=new MeshInstance3D{Mesh=new CylinderMesh{TopRadius=.10f,BottomRadius=.165f,Height=.26f,RadialSegments=14},Position=P(0,.57f,.125f),Scale=new(1,1,.55f),Rotation=new(.34f,0,0),MaterialOverride=red};fox.AddChild(bib);
        foreach(int side in new[]{-1,1}){var eye=new MeshInstance3D{Mesh=new BoxMesh{Size=new(.055f,.012f,.012f)},Position=P(side*.060f,.905f,.238f),Rotation=new(0,side*.5f,side*.45f),MaterialOverride=black};fox.AddChild(eye);}
        return fox;
    }
    internal static (Mesh Cane,Mesh Leaves) Bamboo(int seed)
    {
        var random=new RandomNumberGenerator{Seed=(ulong)seed};var cane=new SurfaceTool();var leaves=new SurfaceTool();cane.Begin(Mesh.PrimitiveType.Triangles);leaves.Begin(Mesh.PrimitiveType.Triangles);
        float tall=random.RandfRange(8.4f,11.8f),lean=random.RandfRange(.3f,1.5f),thick=random.RandfRange(.052f,.080f);
        Vector3 At(float t)=>new(lean*t*t*t+.05f*Mathf.Sin(t*5),tall*t-lean*.35f*t*t*t*t,.4f*lean*t*t*t*Mathf.Sin(seed));
        const int parts=6;for(int i=0;i<parts;i++)NatureModels.Tube(cane,At(i/(float)parts)-(i==0 ? Vector3.Up*.3f : Vector3.Zero),At((i+1f)/parts),thick*(1-.13f*i),thick*(1-.13f*(i+1)),7);
        for(int i=0;i<15;i++)
        {
            float t=.42f+.58f*i/14f,turn=i*2.39996f+random.Randf()*.5f,reach=(1.35f-1.0f*Mathf.Abs(t-.68f)*1.8f)*random.RandfRange(.7f,1.1f);var from=At(t);var way=new Vector3(Mathf.Cos(turn),.42f,Mathf.Sin(turn)).Normalized();var tip=from+way*reach-Vector3.Up*.18f*reach;
            NatureModels.Tube(cane,from,tip,.012f,.004f,3);
            for(int k=0;k<17;k++)
            {
                var p=from.Lerp(tip,.28f+.72f*random.Randf())+new Vector3(random.RandfRange(-.24f,.24f),random.RandfRange(-.22f,.10f),random.RandfRange(-.24f,.24f));float yaw=random.Randf()*Mathf.Tau,drop=random.RandfRange(.15f,.85f),length=random.RandfRange(.26f,.44f);
                var along=new Vector3(Mathf.Cos(yaw)*Mathf.Cos(drop),-Mathf.Sin(drop),Mathf.Sin(yaw)*Mathf.Cos(drop))*length;var side=along.Cross(Vector3.Up).Normalized()*length*.085f;float light=random.RandfRange(.78f,1.12f);var tint=new Color(light*random.RandfRange(.92f,1.16f),light,light*.9f);
                void V(Vector3 v,Vector2 uv){leaves.SetColor(tint);leaves.SetUV(uv);leaves.AddVertex(v);}
                var mid=p+along*.38f+Vector3.Up*.012f;V(p,new(.5f,0));V(mid+side,new(1,.4f));V(p+along,new(.5f,1));V(p,new(.5f,0));V(p+along,new(.5f,1));V(mid-side,new(0,.4f));
            }
        }
        cane.GenerateNormals();leaves.GenerateNormals();return (cane.Commit(),leaves.Commit());
    }
    // Every half a metre a joint with a pale ring under it.
    internal static ShaderMaterial Cane(string tint)
    {
        var c=new Color(tint);var skin=Skin(FormattableString.Invariant($"float joint=abs(fract(at.y/.52)-.5)*2.0,n=noise(at*vec3(3.0,.8,3.0));vec3 green=vec3({c.R:0.000},{c.G:0.000},{c.B:0.000})*(.78+.34*n);green=mix(green,vec3(.62,.66,.40),smoothstep(.86,.93,joint)*.8);green=mix(green,vec3(.20,.24,.10),smoothstep(.965,.985,joint));ALBEDO=mix(vec3(.38,.36,.20),green,smoothstep(-.2,1.1,at.y));ROUGHNESS=.52;SPECULAR=.35;"),local:true);return skin;
    }
    // Long eaves that rise towards the corners.
    internal static Mesh Roof(float wide,float front,float back,float high,float thick)
    {
        var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);const int nu=18,nv=9;
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d){foreach(var q in new[]{a,b,c,a,c,d})s.AddVertex(q);}
        for(int i=0;i<nu;i++)for(int j=0;j<nv*2;j++){Quad(P2(i,j,false),P2(i+1,j,false),P2(i+1,j+1,false),P2(i,j+1,false));Quad(P2(i,j+1,true),P2(i+1,j+1,true),P2(i+1,j,true),P2(i,j,true));}
        Vector3 P2(int i,int j,bool under)
        {
            float u=i/(float)nu*2-1,v=j/(float)(nv*2)*2-1,k=Mathf.Abs(v),z=v>0 ? front*k : -back*k;
            return new(u*wide*.5f*(1+.03f*k),high*Mathf.Pow(1-k,1.55f)+.42f*Mathf.Pow(Mathf.Abs(u),3.2f)*k*k-(under ? thick*(.55f+.45f*k) : 0),z);
        }
        for(int i=0;i<nu;i++){Quad(P2(i,nv*2,false),P2(i+1,nv*2,false),P2(i+1,nv*2,true),P2(i,nv*2,true));Quad(P2(i+1,0,false),P2(i,0,false),P2(i,0,true),P2(i+1,0,true));}
        for(int j=0;j<nv*2;j++){Quad(P2(0,j,false),P2(0,j+1,false),P2(0,j+1,true),P2(0,j,true));Quad(P2(nu,j+1,false),P2(nu,j,false),P2(nu,j,true),P2(nu,j+1,true));}
        s.GenerateNormals();return s.Commit();
    }

    private static readonly List<StandardMaterial3D> fires=new();
    internal static IReadOnlyList<StandardMaterial3D> Fires=>fires;

    private static void HallArt(Node3D root,Material stone,Material red)
    {
        var hall=new Node3D{Name="Hall",Position=On(Hall)};root.AddChild(hall);var wood=Timber();var pale=Timber("6b5440","8d7355");var bark=Bark();var white=Plain("cfc7b2",.95f);
        Box(hall,new(0,.10f,0),new(9.0f,.70f,6.2f),stone);Box(hall,new(0,.72f,-.1f),new(7.8f,.16f,5.2f),pale);
        for(int i=0;i<3;i++)Box(hall,new(0,.06f+i*.20f,3.62f-i*.34f),new(2.8f,.24f,.42f),i==2 ? pale : stone);
        ExpeditionSite.Solid(hall,new BoxShape3D{Size=new(9.0f,1.6f,6.2f)},new(Basis.Identity,new(0,0,0)));ExpeditionSite.Solid(hall,new BoxShape3D{Size=new(6.2f,3,3.6f)},new(Basis.Identity,new(0,2.3f,-.8f)));
        foreach(float x in new[]{-3.4f,-1.55f,1.55f,3.4f}){foreach(float z in new[]{2.1f,-2.3f})Post(hall,new(x,.78f,z),2.75f,.13f,red);Box(hall,new(x,3.46f,0),new(.16f,.18f,5.0f),wood);}
        // Walls of boards, white plaster over them, a lattice door in the middle.
        foreach(int side in new[]{-1,1}){Box(hall,new(side*2.45f,1.55f,.9f),new(1.7f,1.5f,.08f),wood);Box(hall,new(side*2.45f,2.72f,.9f),new(1.7f,.75f,.07f),white);Box(hall,new(side*3.36f,2.0f,-.7f),new(.08f,2.4f,3.2f),wood);}
        Box(hall,new(0,2.0f,-2.3f),new(6.7f,2.4f,.08f),wood);Box(hall,new(0,1.95f,.80f),new(3.0f,2.3f,.05f),Plain("2b2119"));
        for(int i=0;i<=8;i++)Box(hall,new(-1.45f+i*.3625f,1.95f,.87f),new(.045f,2.3f,.05f),pale);for(int i=0;i<=5;i++)Box(hall,new(0,.88f+i*.43f,.885f),new(2.95f,.04f,.05f),pale);
        foreach(float y in new[]{3.02f,3.36f})Box(hall,new(0,y,2.1f),new(7.5f,.15f,.14f),red);
        // The railing of the veranda.
        foreach(int side in new[]{-1,1}){Box(hall,new(side*2.75f,1.30f,2.42f),new(2.2f,.07f,.07f),red);Box(hall,new(side*2.75f,1.08f,2.42f),new(2.2f,.05f,.05f),red);foreach(float x in new[]{1.68f,2.75f,3.82f})Post(hall,new(side*x,.78f,2.42f),.62f,.05f,red,0,8);Box(hall,new(side*3.82f,1.30f,.4f),new(.07f,.07f,4.0f),red);}
        var roof=new MeshInstance3D{Name="Roof",Mesh=Roof(10.2f,4.6f,3.7f,2.35f,.36f),Position=new(0,3.45f,0),MaterialOverride=bark};hall.AddChild(roof);
        Box(hall,new(0,5.80f,0),new(9.6f,.26f,.42f),wood);for(int i=0;i<5;i++){var billet=Post(hall,new(-3.2f+i*1.6f,5.98f,0),.95f,.10f,wood);billet.Rotation=new(Mathf.Pi/2,0,0);billet.Position=new(-3.2f+i*1.6f,6.02f,0);}
        foreach(int side in new[]{-1,1})foreach(int lean in new[]{-1,1}){var horn=Box(hall,new(side*4.55f,6.25f,lean*.30f),new(.10f,1.7f,.16f),wood);horn.Rotation=new(lean*.72f,0,0);}
        // The bell with its thick cord, the box for offerings and paper lamps under the eaves.
        Rope(hall,new(-1.6f,3.05f,2.35f),new(1.6f,3.05f,2.35f),.17f,4,.16f);
        Box(hall,new(0,1.03f,2.15f),new(1.3f,.46f,.62f),pale);for(int i=0;i<7;i++)Box(hall,new(-.54f+i*.18f,1.28f,2.15f),new(.05f,.05f,.62f),wood);
        foreach(int side in new[]{-1,1})
        {
            var paper=new StandardMaterial3D{AlbedoColor=new("d9c7a2"),EmissionEnabled=true,Emission=new("ff9b4a"),EmissionEnergyMultiplier=0,Roughness=.95f};fires.Add(paper);
            Turned(hall,new[]{(0f,0f),(.14f,0),(.25f,.10f),(.28f,.34f),(.25f,.58f),(.14f,.68f),(0,.68f)},new(side*2.45f,2.28f,2.62f),paper,18);Turned(hall,new[]{(0f,0f),(.15f,0),(.15f,.05f),(0,.05f)},new(side*2.45f,2.95f,2.62f),black,14);Turned(hall,new[]{(0f,0f),(.15f,0),(.15f,.05f),(0,.05f)},new(side*2.45f,2.24f,2.62f),black,14);
        }
    }
    private static void Water(Node3D root,Material stone)
    {
        var place=new Node3D{Name="Temizuya",Position=On(Basin),Rotation=new(0,-1.1f,0)};root.AddChild(place);var wood=Timber();
        Box(place,new(0,.30f,0),new(1.7f,.86f,.95f),stone);Box(place,new(0,.735f,0),new(1.40f,.02f,.66f),new StandardMaterial3D{AlbedoColor=new("3d6a66"),Roughness=.06f,Metallic=.25f});
        foreach(var (at,size) in new[]{(new Vector3(0,.76f,.40f),new Vector3(1.7f,.12f,.14f)),(new Vector3(0,.76f,-.40f),new Vector3(1.7f,.12f,.14f)),(new Vector3(.78f,.76f,0),new Vector3(.14f,.12f,.95f)),(new Vector3(-.78f,.76f,0),new Vector3(.14f,.12f,.95f))})Box(place,at,size,stone);
        var spout=Post(place,new(-.72f,.30f,-.62f),1.05f,.055f,Cane("6f8f3c"));var pipe=Post(place,Vector3.Zero,.86f,.042f,Cane("7d9a45"));pipe.Position=new(-.42f,1.22f,-.36f);pipe.Rotation=new(1.32f,.85f,0);
        foreach(int side in new[]{-1,1}){var ladle=Post(place,Vector3.Zero,.62f,.014f,Plain("b8935a"));ladle.Position=new(side*.28f+.12f,.86f,.05f);ladle.Rotation=new(1.45f,side*.12f,0);var cup=Turned(place,new[]{(0f,0f),(.07f,0),(.075f,.10f),(.06f,.10f),(.055f,.02f),(0,.02f)},new(side*.28f+.12f,.80f,-.30f),Plain("c7a267"),14);cup.Name="Ladle";}
        foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1}){Post(place,new(x*1.25f,-.1f,z*.85f),2.35f,.07f,wood);ExpeditionSite.Solid(place,new CylinderShape3D{Radius=.09f,Height=2.4f},new(Basis.Identity,new(x*1.25f,1.1f,z*.85f)));}
        place.AddChild(new MeshInstance3D{Mesh=Roof(3.6f,1.55f,1.55f,.85f,.16f),Position=new(0,2.28f,0),MaterialOverride=Bark()});ExpeditionSite.Solid(place,new BoxShape3D{Size=new(1.75f,1.7f,1.0f)},new(Basis.Identity,Vector3.Zero));
        if(DisplayServer.GetName()=="headless")return;
        place.AddChild(new CpuParticles3D{Name="Trickle",Amount=26,Lifetime=.42f,Position=new(-.10f,1.10f,-.08f),Direction=new(.5f,-.2f,.5f),Spread=4,InitialVelocityMin=.25f,InitialVelocityMax=.35f,Gravity=new(0,-6,0),Mesh=new SphereMesh{Radius=.018f,Height=.05f,RadialSegments=6,Rings=3},MaterialOverride=new StandardMaterial3D{AlbedoColor=new("cfe6e4"),Roughness=.1f},CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
    }
    private static float Free(Vector2 p)=>new[]{NatureTerrain.PathDistance(p,Paths)-1.75f,(Open(p)-1)*9,p.DistanceTo(Cedar)-3,p.DistanceTo(Small)-2.6f}.Min();

    internal static void Build(Node3D root)
    {
        fires.Clear();var random=new RandomNumberGenerator{Seed=71205};var around=new Rect2I(-42,-52,84,98);
        var ground=ExpeditionSite.Ground("""
            vec3 moss=mix(vec3(.17,.26,.09),vec3(.31,.41,.15),broad*.6+fine*.4);
            float litter=smoothstep(.45,.85,noise(world.xz*1.7)*.6+fine*.5);
            base=mix(moss,mix(vec3(.45,.38,.20),vec3(.62,.54,.30),fine),litter*(1.0-mask.g)*.62);
            base=mix(base,mix(vec3(.47,.46,.41),vec3(.60,.58,.52),fine)*(.92+.10*sin(length(world.xz-vec2(0.0,-18.6))*11.0)),mask.g*.80*(1.0-smoothstep(.52,.8,broad+noise(world.xz*.8)*.35)));
            base=mix(base,mix(vec3(.30,.25,.17),vec3(.42,.35,.24),fine),mask.r*.7);
            """,p=>new Color(1-Mathf.SmoothStep(.6f,1.5f,NatureTerrain.PathDistance(p,Paths)+.15f*Mathf.Sin(p.X*2.1f+p.Y*1.3f)),1-Mathf.SmoothStep(.72f,.98f,Open(p)+.05f*Mathf.Sin(p.X*1.3f+p.Y)),0),around);
        NatureTerrain.BuildTile(root,Bed,around,ground,"ShrineGround");
        var models=new NatureModels(root,24);var stone=Stone();var red=Vermilion();var top=Skin("ALBEDO=vec3(.12,.11,.10)*(.8+.5*noise(at*9.0));ROUGHNESS=.75;");
        // Bamboo, in clumps as it grows, thick enough to hide the edge of the world.
        var canes=Enumerable.Range(0,7).Select(i=>Bamboo(900+i)).ToArray();var greens=new[]{"6f9a3a","5a8433","87a548"}.Select(Cane).ToArray();var leaves=new[]{"6f9b3b","82ad48","5b8a35"}.Select(c=>NatureModels.Foliage(new(c))).ToArray();var stand=new List<Vector2>();
        for(int i=0;i<7000 && stand.Count<840;i++)
        {
            var p=new Vector2(random.RandfRange(-37,37),random.RandfRange(-46,36));bool inside=Bounds.Grow(1).HasPoint(p);
            if(p.Y>18.5f && Mathf.Abs(p.X)<4.5f || Free(p)<0 || stand.Any(q=>q.DistanceSquaredTo(p)<(inside ? .85f : 1.6f)) || Mathf.Sin(p.X*.7f)*Mathf.Cos(p.Y*.6f+1)<-.35f)continue;
            stand.Add(p);int kind=random.RandiRange(0,6);float size=random.RandfRange(.80f,1.18f);var pose=new Transform3D(Basis.FromEuler(new(0,random.Randf()*Mathf.Tau,0)).Scaled(new(size*1.1f,size,size*1.1f)),On(p));
            models.Instance("BambooCane"+kind+"_"+i%3,canes[kind].Cane,greens[i%3],pose);models.Instance("BambooLeaves"+kind+"_"+i%3,canes[kind].Leaves,leaves[i%3],pose);
            if(inside)ExpeditionSite.Solid(root,new CylinderShape3D{Radius=.10f,Height=5},new(Basis.Identity,On(p,2.4f)));
        }
        // Fallen leaves, ferns and moss-grown stones.
        var fallen=new QuadMesh{Size=new(.19f,.034f),Orientation=PlaneMesh.OrientationEnum.Y};var dry=new[]{"b39a52","d0bb74","8c7a3e"}.Select(c=>new StandardMaterial3D{AlbedoColor=new(c),Roughness=.95f,CullMode=BaseMaterial3D.CullModeEnum.Disabled}).ToArray();
        for(int i=0;i<4600;i++)
        {
            var p=new Vector2(random.RandfRange(-23,23),random.RandfRange(-33,25));if(Open(p)<.9f && random.Randf()<.72f)continue;
            models.Instance("MeadowDetailLeaves"+i%3,fallen,dry[i%3],new(Basis.FromEuler(new(random.RandfRange(-.25f,.25f),random.Randf()*Mathf.Tau,random.RandfRange(-.25f,.25f))),On(p,.02f)));
        }
        var fern=NatureModels.Foliage(new("4f7a33"));for(int i=0;i<330;i++)
        {
            var p=new Vector2(random.RandfRange(-23,23),random.RandfRange(-33,24));if(NatureTerrain.PathDistance(p,Paths)<1.35f || Open(p)<1.0f)continue;
            var pose=new Transform3D(Basis.FromEuler(new(0,random.Randf()*Mathf.Tau,0)).Scaled(Vector3.One*random.RandfRange(.45f,.95f)),On(p));models.Instance("ShrineGrass"+i%3,NatureModels.Understory(i%3),fern,pose);if(i%3==2)Barrier.Bush(root,pose);
        }
        var rocks=Enumerable.Range(0,4).Select(i=>NatureModels.Rock(720+i)).ToArray();
        void Rock(Vector2 p,Vector3 size,int kind){var pose=new Transform3D(Basis.FromEuler(new(.05f,p.X*2,.04f)).Scaled(size),On(p,size.Y*.3f));models.Instance("ShrineRocks"+kind,rocks[kind],stone,pose);ExpeditionSite.Solid(root,new CylinderShape3D{Radius=Mathf.Max(size.X,size.Z)*.92f,Height=size.Y*2},new(Basis.Identity,pose.Origin));}
        int turn=0;foreach(var p in new Vector2[]{new(-12.4f,-17),new(-11.2f,-18.6f),new(11.6f,-16.4f),new(4.4f,8.6f),new(-3.4f,3.4f),new(3.0f,-2.6f),new(-5.2f,-7.6f),new(5.4f,-8.8f),new(-15,6),new(14,2),new(15.4f,-19.4f)})Rock(p,new(random.RandfRange(.5f,1.05f),random.RandfRange(.4f,.8f),random.RandfRange(.5f,.9f)),turn++%4);
        // The way: worn slabs, and shallow steps where it climbs.
        for(float z=22;z>-20.6f;z-=.84f)
        {
            var at=Way.MinBy(p=>Mathf.Abs(p.Y-z));bool step=z is <12 and >-7;float wide=step ? 2.3f : 1.55f+.2f*Mathf.Sin(z*3);
            var slab=new Transform3D(Basis.FromEuler(new(0,.05f*Mathf.Sin(z*2.7f),0)).Scaled(new(wide,step ? .22f : .13f,step ? .52f : .66f)),On(new(at.X+(step ? 0 : .10f*Mathf.Sin(z*5)),z),step ? -.045f : -.035f));models.Instance("ShrineSlabs",new BoxMesh(),stone,slab);
        }
        models.Flush();
        // Red gates over the climb, close together, as pilgrims have given them one after another.
        Torii(root,On(new(0,15.2f)),0,3.4f,3.9f,stone,stone);Rope(root,On(new(-1.6f,15.2f),2.95f),On(new(1.6f,15.2f),2.95f),.15f,4,.16f);
        for(int i=0;i<15;i++)
        {
            float z=11.4f-i*1.18f;var at=Way.MinBy(p=>Mathf.Abs(p.Y-z));var next=Way.MinBy(p=>Mathf.Abs(p.Y-(z-1.2f)));if(i==9)continue; // one has fallen long ago
            var foot=On(new(at.X,z));Torii(root,foot,Mathf.Atan2(next.X-at.X,-1.2f)+Mathf.Pi+(i==4 ? .06f : 0),2.55f,2.62f+.06f*Mathf.Sin(i*2.3f),Vermilion(foot.Y),top);
        }
        var broken=new Node3D{Name="FallenTorii",Position=On(new(-3.9f,.4f),.12f),Rotation=new(Mathf.Pi/2-.12f,.5f,0)};root.AddChild(broken);Post(broken,new(-1.1f,0,0),2.4f,.13f,red);Post(broken,new(1.1f,0,0),1.5f,.13f,red);
        // Two posts on the ground: walked round, not through.
        foreach(var (x,length) in new[]{(-1.1f,2.4f),(1.1f,1.5f)})Barrier.Add(broken,new BoxShape3D{Size=new(.30f,length,3)},new(Basis.Identity,new(x,length/2,0)));
        // Two foxes keep the court; lanterns stand along the way.
        foreach(int side in new[]{-1,1})StoneFox(root,On(Fox with{X=side*Fox.X}),-side*.35f,stone);
        foreach(var p in new Vector2[]{new(2.6f,13.2f),new(-2.6f,13.2f),new(-3.2f,-9.0f),new(3.2f,-9.0f),new(-5.6f,-22.0f),new(5.6f,-22.0f)})fires.Add(StoneLantern(root,On(p),p.Y>0 ? 1 : 1.08f,stone));
        HallArt(root,stone,Vermilion(On(Hall).Y+.7f));Water(root,stone);CedarArt(root);SmallShrine(root,stone);WishBoard(root);Kaki(root);
        Join(root);
        ExpeditionSite.Fence(root,Bounds);
        if(DisplayServer.GetName()!="headless")
            root.AddChild(new CpuParticles3D{Name="FallingBambooLeaves",Amount=70,Lifetime=10,Preprocess=10,LocalCoords=false,Position=new(0,10.5f,-6),EmissionShape=CpuParticles3D.EmissionShapeEnum.Box,EmissionBoxExtents=new(20,1.5f,24),
                Direction=new(.3f,-1,.2f),Spread=18,InitialVelocityMin=.35f,InitialVelocityMax=.7f,Gravity=new(.04f,-.10f,.02f),AngularVelocityMin=-110,AngularVelocityMax=110,AngleMin=0,AngleMax=360,ScaleAmountMin=.7f,ScaleAmountMax=1.2f,
                Mesh=new QuadMesh{Size=new(.22f,.04f)},CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,MaterialOverride=new StandardMaterial3D{AlbedoColor=new("bfae5c"),BillboardMode=BaseMaterial3D.BillboardModeEnum.Particles,CullMode=BaseMaterial3D.CullModeEnum.Disabled,Roughness=1}});
        var wild=new WildPets{Name="PlaceMission"};root.AddChild(wild);
    }
    // The oldest tree of the place wears a rope: somebody is said to live in it.
    private static void CedarArt(Node3D root)
    {
        var at=On(Cedar);var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);NatureModels.Tube(s,new(0,-.4f,0),new(.1f,3,0),1.05f,.82f,16);NatureModels.Tube(s,new(.1f,3,0),new(.2f,15,.2f),.82f,.42f,14);
        for(int i=0;i<9;i++){float a=i*Mathf.Tau/9;NatureModels.Tube(s,new(Mathf.Cos(a)*.6f,.9f,Mathf.Sin(a)*.6f),new(Mathf.Cos(a)*(1.7f+.4f*(i%2)),-.25f,Mathf.Sin(a)*(1.7f+.4f*(i%2))),.32f,.07f,7);}
        s.GenerateNormals();root.AddChild(new MeshInstance3D{Name="Cedar",Mesh=s.Commit(),Position=at,MaterialOverride=Skin("float a=atan(at.x-12.4,at.z+24.6),f=noise(vec3(a*9.0,at.y*.7,1.0)),n=noise(at*1.2);vec3 bark=mix(vec3(.22,.13,.09),vec3(.42,.28,.20),f);ALBEDO=mix(bark,vec3(.21,.31,.11),smoothstep(3.4,.2,at.y-2.4+n*2.2)*.8);")});
        ExpeditionSite.Solid(root,new CylinderShape3D{Radius=1.05f,Height=8},new(Basis.Identity,at+Vector3.Up*3.5f));
        Rope(root,at+new Vector3(-1.0f,2.1f,.55f),at+new Vector3(1.0f,2.1f,.55f),.17f,4,.04f);
        var needles=NatureModels.Foliage(new("3f6034"));var random=new RandomNumberGenerator{Seed=77};var crown=new SurfaceTool();crown.Begin(Mesh.PrimitiveType.Triangles);
        for(int i=0;i<900;i++){float up=random.RandfRange(6.5f,15.5f),far=Mathf.Lerp(3.6f,.7f,(up-6.5f)/9)*Mathf.Sqrt(random.Randf()),a=random.Randf()*Mathf.Tau;float light=random.RandfRange(.7f,1.15f);NatureModels.Leaf(crown,new(Mathf.Cos(a)*far,up-far*.25f,Mathf.Sin(a)*far),random.RandfRange(.30f,.55f),a,random.RandfRange(-.6f,.6f),new(light,light,light));}
        crown.GenerateNormals();root.AddChild(new MeshInstance3D{Name="CedarCrown",Mesh=crown.Commit(),Position=at,MaterialOverride=needles});
    }
    private static void SmallShrine(Node3D root,Material stone)
    {
        var place=new Node3D{Name="SmallShrine",Position=On(Small),Rotation=new(0,.75f,0)};root.AddChild(place);var red=Vermilion(On(Small).Y);var wood=Timber();
        Box(place,new(0,.22f,0),new(1.5f,.7f,1.3f),stone);Box(place,new(0,1.02f,-.05f),new(.95f,.92f,.80f),wood);Box(place,new(0,1.02f,.36f),new(.62f,.72f,.04f),Plain("c8b58c"));Box(place,new(0,1.02f,.385f),new(.03f,.72f,.03f),wood);
        place.AddChild(new MeshInstance3D{Mesh=Roof(1.9f,.95f,.75f,.55f,.12f),Position=new(0,1.42f,0),MaterialOverride=Bark()});ExpeditionSite.Solid(place,new BoxShape3D{Size=new(1.6f,3,1.4f)},new(Basis.Identity,Vector3.Zero));
        // Little gates and little foxes, left with a wish.
        Barrier.Box(place,new(-.98f,0,1.10f),new(1.05f,.55f));Barrier.Box(place,new(.90f,0,.93f),new(.60f,.55f));
        var top=Plain("25211d");for(int i=0;i<5;i++)Torii(place,new(-1.35f+.18f*i,-.02f,.95f+.16f*(i%3)),.3f-.12f*i,.24f,.36f+.05f*(i%2),red,top,false);
        for(int i=0;i<4;i++)StoneFox(place,new(.75f+.30f*(i%2),-.02f,.78f+.30f*(i/2)),-.4f+.2f*i,Plain("e6e1d4",.6f),.26f,false);
    }
    // Wooden tablets with wishes. The newest ones have been written by paws.
    private static void WishBoard(Node3D root)
    {
        var place=new Node3D{Name="WishBoard",Position=On(Wishes),Rotation=new(0,-.9f,0)};root.AddChild(place);var wood=Timber();
        foreach(int side in new[]{-1,1})Post(place,new(side*.95f,-.2f,0),1.95f,.055f,wood);foreach(float y in new[]{.75f,1.20f,1.60f})Box(place,new(0,y,0),new(2.0f,.06f,.05f),wood);
        place.AddChild(new MeshInstance3D{Mesh=Roof(2.5f,.42f,.42f,.28f,.07f),Position=new(0,1.74f,0),MaterialOverride=Bark()});ExpeditionSite.Solid(place,new BoxShape3D{Size=new(2.1f,2,.2f)},new(Basis.Identity,Vector3.Up));
        for(int row=0;row<2;row++)for(int i=0;i<6;i++)
        {
            var tablet=new Node3D{Position=new(-.78f+i*.31f+.03f*Mathf.Sin(i*3+row),1.02f+row*.42f,.05f),Rotation=new(0,0,.10f*Mathf.Sin(i*2.1f+row*4))};place.AddChild(tablet);Box(tablet,Vector3.Zero,new(.23f,.17f,.02f),Plain(i%2==0 ? "caa56e" : "b98f58"));
            var ink=Plain("4a2d22");if((i+row)%3==0){Box(tablet,new(0,-.02f,.012f),new(.05f,.045f,.004f),ink);foreach(int k in new[]{-1,0,1})Box(tablet,new(k*.035f,.028f,.012f),new(.022f,.026f,.004f),ink);}else for(int k=0;k<3;k++)Box(tablet,new(-.07f+k*.06f,.0f,.012f),new(.010f,.11f-.02f*k,.004f),ink);
        }
    }
    private static void Kaki(Node3D root)
    {
        var tree=NatureModels.Tree(0,861);var at=On(Persimmon);var pose=new Transform3D(Basis.Identity.Scaled(Vector3.One*.62f),at);
        root.AddChild(new MeshInstance3D{Name="PersimmonWood",Mesh=tree.Trunk,MaterialOverride=GardenArt.Material(new("4d4036")),Transform=pose});root.AddChild(new MeshInstance3D{Name="PersimmonCrown",Mesh=tree.Crown,MaterialOverride=NatureModels.Foliage(new("a8883a")),Transform=pose});
        ExpeditionSite.Solid(root,new CylinderShape3D{Radius=.28f,Height=4},new(Basis.Identity,at+Vector3.Up*2));var fruit=new StandardMaterial3D{AlbedoColor=new("ec7a26"),Roughness=.38f};var ball=new SphereMesh{Radius=1,Height=1.7f,RadialSegments=12,Rings=7};
        // They hang under the leaves, where the twigs end.
        var hung=new List<Vector3>();foreach(var v in tree.Crown.GetFaces().OrderBy(v=>v.Y).Take(tree.Crown.GetFaces().Length*2/5))if(hung.Count<24 && hung.All(h=>h.DistanceTo(v)>.62f))hung.Add(v);
        foreach(var v in hung)root.AddChild(new MeshInstance3D{Mesh=ball,Position=pose*v+Vector3.Down*.08f,Scale=Vector3.One*.095f,MaterialOverride=fruit});
        for(int i=0;i<6;i++){float a=i*2.39996f,r=1.0f+.28f*i;root.AddChild(new MeshInstance3D{Mesh=ball,Position=On(Persimmon+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r,.075f),Scale=Vector3.One*.095f,MaterialOverride=fruit});}
    }
}
