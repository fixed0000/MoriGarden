using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// One pile of pieces that all wear the same material: blocks, boards, blades of straw. Every piece has its own colour and
// a worn edge; together they are a single mesh, so a wall of five hundred stones costs no more than one.
internal sealed class PieceMesh
{
    private readonly List<Vector3> at=new(),normal=new();private readonly List<Color> color=new();private readonly List<Vector2> uv=new();private readonly List<int> index=new();
    internal bool Empty=>index.Count==0;
    private int Add(Vector3 p,Vector3 n,Color c,Vector2 t){at.Add(p);normal.Add(n.Normalized());color.Add(c);uv.Add(t);return at.Count-1;}
    private void Tri(int a,int b,int c)
    {
        // Godot shows the clockwise side.
        var face=(at[b]-at[a]).Cross(at[c]-at[a]);if(face.LengthSquared()<1e-12f)return;
        if(face.Dot(normal[a]+normal[b]+normal[c])>0)(b,c)=(c,b);
        index.Add(a);index.Add(b);index.Add(c);
    }
    private void Quad(int a,int b,int c,int d){Tri(a,b,c);Tri(a,c,d);}
    // A block with bevelled edges; the smooth normals make them look worn.
    internal void Block(Transform3D pose,Vector3 size,Color tint,float bevel=.03f,Func<Vector3,Vector3>? bend=null)
    {
        var h=size*.5f;bevel=MathF.Min(bevel,MathF.Min(h.X,MathF.Min(h.Y,h.Z))*.8f);
        var ids=new int[8,3];
        for(int c=0;c<8;c++)
        {
            var s=new Vector3((c&1)==0 ? -1 : 1,(c&2)==0 ? -1 : 1,(c&4)==0 ? -1 : 1);
            for(int axis=0;axis<3;axis++)
            {
                var p=new Vector3(s.X*(h.X-(axis==0 ? 0 : bevel)),s.Y*(h.Y-(axis==1 ? 0 : bevel)),s.Z*(h.Z-(axis==2 ? 0 : bevel)));
                if(bend!=null)p=bend(p);
                var n=axis==0 ? new Vector3(s.X,0,0) : axis==1 ? new Vector3(0,s.Y,0) : new Vector3(0,0,s.Z);
                var t=size.Y>=size.X && size.Y>=size.Z ? new Vector2(axis==0 ? p.Z : p.X,p.Y) : size.X>=size.Z ? new Vector2(axis==1 ? p.Z : p.Y,p.X) : new Vector2(axis==1 ? p.X : p.Y,p.Z);
                ids[c,axis]=Add(pose*p,pose.Basis*n,tint,t);
            }
        }
        for(int axis=0;axis<3;axis++)
        {
            int u=1<<((axis+1)%3),v=1<<((axis+2)%3),w=1<<axis;
            foreach(int side in new[]{0,w})Quad(ids[side,axis],ids[side|u,axis],ids[side|u|v,axis],ids[side|v,axis]);
            // The four edges along this axis.
            int a1=(axis+1)%3,a2=(axis+2)%3;
            foreach(int su in new[]{0,u})foreach(int sv in new[]{0,v})Quad(ids[su|sv,a1],ids[su|sv|w,a1],ids[su|sv|w,a2],ids[su|sv,a2]);
        }
        for(int c=0;c<8;c++)Tri(ids[c,0],ids[c,1],ids[c,2]);
    }
    internal void Beam(Vector3 a,Vector3 b,float wide,float high,Color tint,float bevel=.02f,float roll=0)
    {
        var way=b-a;float length=way.Length();if(length<.01f)return;way/=length;
        var side=way.Cross(MathF.Abs(way.Y)>.95f ? Vector3.Forward : Vector3.Up).Normalized();var up=side.Cross(way);
        Block(new(new Basis(way,roll)*new Basis(side,up,-way),(a+b)*.5f),new(wide,high,length),tint,bevel);
    }
    // A round stick that gets thinner.
    internal void Stick(Vector3 a,Vector3 b,float ra,float rb,Color tint,int sides=7)
    {
        var way=(b-a).Normalized();var side=way.Cross(MathF.Abs(way.Y)>.95f ? Vector3.Forward : Vector3.Up).Normalized();var up=side.Cross(way);float length=(b-a).Length();
        int first=at.Count;
        for(int i=0;i<=sides;i++){float turn=i*MathF.Tau/sides;var n=side*MathF.Cos(turn)+up*MathF.Sin(turn);Add(a+n*ra,n,tint,new(i*.1f,0));Add(b+n*rb,n,tint,new(i*.1f,length));}
        for(int i=0;i<sides;i++)Quad(first+i*2,first+i*2+1,first+i*2+3,first+i*2+2);
        foreach(var (p,r,n) in new[]{(a,ra,-way),(b,rb,way)}){int mid=Add(p,n,tint,Vector2.Zero);for(int i=0;i<sides;i++){float q=i*MathF.Tau/sides,w=(i+1)*MathF.Tau/sides;Tri(mid,Add(p+(side*MathF.Cos(q)+up*MathF.Sin(q))*r,n,tint,new(.05f,.05f)),Add(p+(side*MathF.Cos(w)+up*MathF.Sin(w))*r,n,tint,new(.05f,.1f)));}}
    }
    // A single blade of straw or a leaf: a thin strip seen from both sides.
    internal void Blade(Vector3 a,Vector3 middle,Vector3 b,float wide,Color tint)
    {
        var side=(b-a).Cross(Vector3.Up);side=side.LengthSquared()<1e-6f ? Vector3.Right : side.Normalized();side*=wide*.5f;var n=Vector3.Up;
        int p=Add(a,n,tint,new(0,0)),q=Add(middle-side,n,tint,new(0,.5f)),r=Add(middle+side,n,tint,new(1,.5f)),s=Add(b,n,tint,new(0,1));
        Tri(p,q,r);Tri(q,s,r);
    }
    // A soft lump: a pillow, a fruit, a pebble, the filling of a bed.
    internal void Lump(Transform3D pose,Vector3 half,Color tint,int around=14,int up=8,float square=1,float dent=0)
    {
        int first=at.Count;float P(float v)=>MathF.Sign(v)*MathF.Pow(MathF.Abs(v),square);
        for(int j=0;j<=up;j++)for(int i=0;i<=around;i++)
        {
            float a=i*MathF.Tau/around,b=-MathF.PI/2+j*MathF.PI/up;float x=P(MathF.Cos(a))*P(MathF.Cos(b)),z=P(MathF.Sin(a))*P(MathF.Cos(b)),y=P(MathF.Sin(b));
            float low=dent>0 && y>0 ? dent*(1-MathF.Min(1,(x*x+z*z)*1.4f)) : 0;
            var p=new Vector3(x,y-low,z)*half;var n=new Vector3(MathF.Cos(a)*MathF.Cos(b)/half.X,MathF.Sin(b)/half.Y,MathF.Sin(a)*MathF.Cos(b)/half.Z);
            Add(pose*p,pose.Basis*n,tint,new(i/(float)around,j/(float)up));
        }
        for(int j=0;j<up;j++)for(int i=0;i<around;i++){int k=first+j*(around+1)+i;Quad(k,k+1,k+around+2,k+around+1);}
    }
    // Something turned: a bowl, a pot, a basket.
    internal void Turned(Transform3D pose,(float R,float Y)[] line,Color tint,int around=18,Func<float,float,float>? wave=null)
    {
        int first=at.Count;
        for(int j=0;j<line.Length;j++)
        {
            var before=line[Math.Max(0,j-1)];var after=line[Math.Min(line.Length-1,j+1)];var slope=new Vector2(after.Y-before.Y,before.R-after.R).Normalized();
            for(int i=0;i<=around;i++){float a=i*MathF.Tau/around,r=line[j].R*(1+(wave?.Invoke(a,line[j].Y) ?? 0));Add(pose*new Vector3(MathF.Sin(a)*r,line[j].Y,MathF.Cos(a)*r),pose.Basis*new Vector3(MathF.Sin(a)*slope.X,slope.Y,MathF.Cos(a)*slope.X),tint,new(i/(float)around*4,line[j].Y*4));}
        }
        for(int j=0;j+1<line.Length;j++)for(int i=0;i<around;i++){int k=first+j*(around+1)+i;Quad(k,k+1,k+around+2,k+around+1);}
    }
    // A loose cloth or a large leaf over a grid of points.
    internal void Sheet(Func<float,float,Vector3> shape,int nu,int nv,Func<float,float,Color> tint)
    {
        int first=at.Count;
        for(int j=0;j<=nv;j++)for(int i=0;i<=nu;i++)
        {
            float u=i/(float)nu,v=j/(float)nv;var n=(shape(MathF.Min(1,u+.01f),v)-shape(MathF.Max(0,u-.01f),v)).Cross(shape(u,MathF.Min(1,v+.01f))-shape(u,MathF.Max(0,v-.01f)));
            Add(shape(u,v),n.LengthSquared()<1e-9f ? Vector3.Up : n,tint(u,v),new(u*4,v*4));
        }
        for(int j=0;j<nv;j++)for(int i=0;i<nu;i++){int k=first+j*(nu+1)+i;Quad(k,k+1,k+nu+2,k+nu+1);}
    }
    internal MeshInstance3D? Put(Node3D root,string name,Material skin,bool shadow=true)
    {
        if(Empty)return null;
        var data=new Godot.Collections.Array();data.Resize((int)Mesh.ArrayType.Max);data[(int)Mesh.ArrayType.Vertex]=at.ToArray();data[(int)Mesh.ArrayType.Normal]=normal.ToArray();data[(int)Mesh.ArrayType.Color]=color.ToArray();data[(int)Mesh.ArrayType.TexUV]=uv.ToArray();data[(int)Mesh.ArrayType.Index]=index.ToArray();
        var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,data);
        var piece=new MeshInstance3D{Name=name,Mesh=mesh,MaterialOverride=skin,CastShadow=shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off};root.AddChild(piece);return piece;
    }
}

// What the village is made of.
internal static class VillageSkin
{
    private static ShaderMaterial Make(string code)=>new(){Shader=new Shader{Code=code}};
    private static ShaderMaterial Rock(Color tint,float moss)
    {
        var skin=(ShaderMaterial)GardenSurfaceMaterials.Stone.Duplicate();skin.SetShaderParameter("carve_void",false);skin.SetShaderParameter("tint",tint);skin.SetShaderParameter("moss",moss);skin.SetShaderParameter("ground_blend",.12f);return skin;
    }
    private static readonly Dictionary<string,ShaderMaterial> known=new();
    private static ShaderMaterial Once(string key,Func<ShaderMaterial> make){if(known.TryGetValue(key,out var skin) && GodotObject.IsInstanceValid(skin))return skin;return known[key]=make();}
    internal static ShaderMaterial Old=>Once("old",()=>Rock(new(1.36f,1.31f,1.18f),.12f));
    internal static ShaderMaterial Dark=>Once("dark",()=>Rock(new(1.12f,1.10f,1.0f),.30f));
    internal static ShaderMaterial Floor=>Once("floor",()=>Rock(new(1.34f,1.27f,1.12f),.0f));
    // Boards and beams: the grain runs along every piece, the colour of the piece says how old it is.
    internal static ShaderMaterial Wood=>Once("wood",()=>Make("""
        shader_type spatial;
        varying vec3 world;
        float hash(vec2 p) { return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453); }
        float noise(vec2 p) { vec2 i=floor(p),f=fract(p); f=f*f*(3.0-2.0*f); return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y); }
        void vertex() { world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; }
        void fragment() {
            float own=COLOR.r*37.0+COLOR.b*91.0;
            vec2 p=vec2(UV.x+own,UV.y);
            float wave=noise(vec2(p.x*9.0,p.y*.9))*1.6,grain=noise(vec2(p.x*85.0+wave*3.0,p.y*2.2)),ring=.5+.5*sin(p.x*62.0+wave*6.0);
            float crack=smoothstep(.80,.93,noise(vec2(p.x*46.0,p.y*.75+own)));
            vec3 wood=COLOR.rgb*(.88+.13*grain+.08*ring);
            wood=mix(wood,vec3(dot(wood,vec3(.33)))*vec3(1.02,1.0,.95),.22*noise(world.xz*.9));
            wood=mix(wood,COLOR.rgb*.34,crack*.32);
            ALBEDO=wood; ROUGHNESS=.88; SPECULAR=.16;
        }
        """));
    // Straw, leaves and moss: every blade keeps its colour, both sides are lit.
    internal static ShaderMaterial Straw=>Once("straw",()=>Make("""
        shader_type spatial;
        render_mode cull_disabled;
        void fragment() { ALBEDO=COLOR.rgb*(.82+.3*UV.y); ROUGHNESS=.95; SPECULAR=.08; BACKLIGHT=COLOR.rgb*.12; }
        """));
    // Woven cloth: threads close by, soft folds from afar.
    internal static ShaderMaterial Cloth=>Once("cloth",()=>Make("""
        shader_type spatial;
        render_mode cull_disabled;
        float hash(vec2 p) { return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453); }
        void fragment() {
            vec2 t=UV*62.0; float over=step(.5,fract((floor(t.x)+floor(t.y))*.5));
            float thread=mix(abs(fract(t.x)-.5),abs(fract(t.y)-.5),over);
            float near=clamp(1.0-length(VERTEX)*.16,0.0,1.0);
            ALBEDO=COLOR.rgb*(1.0-near*.20*thread*2.0)*(.95+.08*hash(floor(t))*near); ROUGHNESS=.97; SPECULAR=.06;
        }
        """));
    // Glazed clay, polished pebbles, fruit.
    internal static ShaderMaterial Clay=>Once("clay",()=>Make("""
        shader_type spatial;
        void fragment() { ALBEDO=COLOR.rgb; ROUGHNESS=.52; SPECULAR=.35; }
        """));
}

// Everything one place is built of, in its own coordinates, with the solid parts beside it.
internal sealed class VillageBuilder
{
    internal readonly Node3D Root;internal readonly Random Chance;
    internal readonly PieceMesh Stone=new(),Dark=new(),Floor=new(),Wood=new(),Straw=new(),Cloth=new(),Clay=new();
    internal VillageBuilder(Node3D parent,string name,Transform3D at,int seed){Root=new Node3D{Name=name,Transform=at};parent.AddChild(Root);Chance=new(seed);}
    internal float R(float a,float b)=>a+(b-a)*(float)Chance.NextDouble();
    internal bool Maybe(float part)=>Chance.NextDouble()<part;
    internal Color Shade(string tint,float spread=.10f){var c=new Color(tint);float l=1+R(-spread,spread),w=R(-spread,spread)*.25f;return new(c.R*(l+w),c.G*l,c.B*(l-w));}
    internal Color StoneShade()=>Maybe(.12f) ? Shade("c9b48d",.10f) : Maybe(.14f) ? Shade("b6b9ae",.08f) : Shade("dcd4c3",.13f);
    internal Color OldWood()=>Shade("6f6152",.16f);
    internal Color NewWood()=>Shade("ad7f50",.13f);
    internal static Transform3D T(float x,float y,float z,float yaw=0,float pitch=0,float roll=0)=>new(Basis.FromEuler(new(pitch,yaw,roll)),new(x,y,z));
    internal void Finish(bool shadow=true)
    {
        Stone.Put(Root,"Stones",VillageSkin.Old);Dark.Put(Root,"OldStones",VillageSkin.Dark);Floor.Put(Root,"Floor",VillageSkin.Floor,false);Wood.Put(Root,"Timber",VillageSkin.Wood);
        Straw.Put(Root,"Straw",VillageSkin.Straw,false);Cloth.Put(Root,"Cloth",VillageSkin.Cloth);Clay.Put(Root,"Small",VillageSkin.Clay,shadow);
    }
    private StaticBody3D? solid;
    internal void Solid(Shape3D shape,Transform3D at)
    {
        if(solid==null){solid=new StaticBody3D{Name="Solid"};solid.SetMeta("stone",true);solid.SetMeta("unclimbable",true);Root.AddChild(solid);}
        solid.AddChild(new CollisionShape3D{Shape=shape,Transform=at});
    }
    internal void SolidBox(Vector3 middle,Vector3 size,float yaw=0)=>Solid(new BoxShape3D{Size=size},new(new Basis(Vector3.Up,yaw),middle));
    // Small furniture: nobody walks through it, the camera does not mind it.
    internal void Furniture(Vector3 foot,Vector2 size,float yaw=0,float high=1)=>Barrier.Box(Root,foot,size,yaw,high);

    internal readonly record struct Gap(float At,float Wide,float Low,float High,bool Arch=false,bool Frame=true);
    // Courses of uneven stones along a line; openings are left free, the top breaks off where the wall has fallen.
    internal void Wall(PieceMesh into,Func<float,(Vector3 P,Vector3 Along)> line,float length,float thick,Func<float,float> top,Gap[] gaps,float course=.34f,bool solid=true,float block=.72f,float from=0)
    {
        float highest=0;for(float u=0;u<=length;u+=.25f)highest=MathF.Max(highest,top(u));
        var marks=new SortedSet<float>{from,highest+.2f};foreach(var g in gaps){if(g.Low>from)marks.Add(g.Low);marks.Add(g.High);}
        // No splinters between two heights that nearly agree.
        var even=new List<float>();foreach(float m in marks)if(even.Count==0 || m-even[^1]>.17f)even.Add(m);
        var levels=new List<float>();var list=even.ToArray();
        for(int i=0;i+1<list.Length;i++){float span=list[i+1]-list[i];int n=Math.Max(1,(int)MathF.Round(span/course));for(int k=0;k<n;k++)levels.Add(list[i]+span*k/n);}
        levels.Add(list[^1]);
        bool Open(Gap g,float y,out float half)
        {
            half=g.Wide*.5f;if(y<=g.Low || y>=g.High)return false;if(!g.Arch)return true;
            float spring=g.High-half;if(y>spring){float q=(y-spring)/half;half*=MathF.Sqrt(MathF.Max(0,1-q*q));}
            return half>.04f;
        }
        for(int row=0;row+1<levels.Count;row++)
        {
            float y0=levels[row],y1=levels[row+1],y=(y0+y1)*.5f;if(y1-y0<.03f)continue;
            float u=-R(0,block*.6f);
            while(u<length)
            {
                float wide=block*R(.62f,1.35f),a=MathF.Max(0,u),b=MathF.Min(length,u+wide);u+=wide;
                var parts=new List<(float A,float B)>{(a,b)};
                foreach(var g in gaps)if(Open(g,y,out float half))
                    parts=parts.SelectMany(p=>{var rest=new List<(float,float)>();float l=g.At-half,r=g.At+half;if(p.B<=l || p.A>=r)rest.Add(p);else{if(p.A<l)rest.Add((p.A,l));if(p.B>r)rest.Add((r,p.B));}return rest;}).ToList();
                foreach(var (pa,pb) in parts)
                {
                    if(pb-pa<.07f)continue;float mid=(pa+pb)*.5f,limit=top(mid);if(y>limit+R(-.12f,.10f))continue;
                    var (at,along)=line(mid);var out_=along.Cross(Vector3.Up);bool edge=y1>limit-.3f;
                    float yaw=MathF.Atan2(-along.Z,along.X);
                    into.Block(new(Basis.FromEuler(new(edge ? R(-.03f,.03f) : 0,yaw+R(-.012f,.012f),edge ? R(-.04f,.04f) : 0)),at+Vector3.Up*y+out_*R(-.022f,.022f)),new(pb-pa-.016f,y1-y0-.014f,thick*R(.965f,1.03f)),StoneShade(),R(.022f,.045f));
                }
            }
        }
        foreach(var g in gaps.Where(g=>g.Arch && g.Frame))
        {
            // The ring of wedge stones over a round opening.
            float half=g.Wide*.5f,spring=g.High-half;int n=Math.Max(5,(int)(MathF.PI*(half+.13f)/.30f));
            for(int i=0;i<n;i++)
            {
                float turn=MathF.PI*(i+.5f)/n,c=MathF.Cos(turn),s=MathF.Sin(turn);var (at,along)=line(g.At+c*(half+.13f));float yaw=MathF.Atan2(-along.Z,along.X);
                into.Block(new(new Basis(Vector3.Up,yaw)*new Basis(Vector3.Back,turn-MathF.PI/2),at+Vector3.Up*(spring+s*(half+.13f))),new(MathF.PI*(half+.13f)/n-.012f,i==n/2 ? .36f : .27f,thick+.09f),StoneShade(),.03f);
            }
        }
        if(!solid)return;
        // The same wall for whoever runs into it: as few boxes as the openings allow.
        var cuts=new SortedSet<float>{0,length};foreach(var g in gaps){cuts.Add(Math.Clamp(g.At-g.Wide*.5f,0,length));cuts.Add(Math.Clamp(g.At+g.Wide*.5f,0,length));}
        var us=cuts.ToArray();
        for(int i=0;i+1<us.Length;i++)
        {
            int n=Math.Max(1,(int)MathF.Ceiling((us[i+1]-us[i])/1.3f));
            for(int k=0;k<n;k++)
            {
                float a=Mathf.Lerp(us[i],us[i+1],k/(float)n),b=Mathf.Lerp(us[i],us[i+1],(k+1f)/n);if(b-a<.02f)continue;float mid=(a+b)*.5f,limit=top(mid);
                var (pa,_)=line(a);var (pb,_)=line(b);var chord=pb-pa;float yaw=MathF.Atan2(-chord.Z,chord.X);float y=from;
                foreach(var g in gaps.Where(g=>mid>g.At-g.Wide*.5f && mid<g.At+g.Wide*.5f).OrderBy(g=>g.Low))
                {if(g.Low-y>.05f)SolidBox((pa+pb)*.5f+Vector3.Up*(y+g.Low)*.5f,new(chord.Length()+.02f,g.Low-y,thick),yaw);y=g.High-(g.Arch ? MathF.Min(.12f,g.Wide*.1f) : 0);}
                if(limit-y>.1f)SolidBox((pa+pb)*.5f+Vector3.Up*(y+limit)*.5f,new(chord.Length()+.02f,limit-y,thick),yaw);
            }
        }
    }
    internal static Func<float,(Vector3,Vector3)> Line(Vector3 a,Vector3 b){var way=(b-a).Normalized();return u=>(a+way*u,way);}
    internal static Func<float,(Vector3,Vector3)> Ring(Vector3 middle,float radius,float start)=>u=>{float a=start+u/radius;return (middle+new Vector3(MathF.Sin(a),0,MathF.Cos(a))*radius,new(MathF.Cos(a),0,-MathF.Sin(a)));};

    // Split shingles in rows, each a little different; `keep` leaves out what is not done yet.
    internal void Shingles(Transform3D slope,float wide,float length,Func<float,float,bool>? keep=null,string tint="8a6a4a",float row=.33f)
    {
        int rows=(int)MathF.Ceiling(length/row);
        // Boards under the shingles: no light and no drop comes through.
        for(float b=0;b<wide-.01f;b+=.5f)for(float c=0;c<length-.01f;c+=length/8)if(keep==null || keep(b+.25f,c+length/16))Wood.Block(slope*T(MathF.Min(b,wide-.5f)+.25f,.012f,-(c+length/16)),new(.5f,.018f,length/8+.004f),NewWood(),.002f);
        for(int j=0;j<rows;j++)
        {
            float v=j*length/rows;float u=-R(0,.2f);
            while(u<wide)
            {
                float w=R(.19f,.38f),a=MathF.Max(0,u),b=MathF.Min(wide,u+w);u+=w;if(b-a<.06f || keep!=null && !keep((a+b)*.5f,v))continue;
                float along=row*1.55f+R(-.03f,.05f);
                Wood.Block(slope*T((a+b)*.5f,.045f+R(0,.014f),-(v+along*.5f-.06f),R(-.02f,.02f),-.085f),new(b-a-.012f,.030f,along),Maybe(.1f) ? Shade("b08c60",.1f) : Maybe(.18f) ? Shade("7c7466",.12f) : Shade(tint,.17f),.008f);
            }
        }
    }
    // Flat stones laid without mortar.
    internal void Paving(PieceMesh into,float x0,float x1,float z0,float z1,Func<Vector2,bool>? keep=null,float size=.8f,float y=0,float thick=.10f)
    {
        float z=z0;
        while(z<z1-.05f)
        {
            float deep=MathF.Min(size*R(.7f,1.2f),z1-z);if(z1-(z+deep)<.25f)deep=z1-z;float x=x0;
            while(x<x1-.05f)
            {
                float wide=MathF.Min(size*R(.75f,1.6f),x1-x);if(x1-(x+wide)<.25f)wide=x1-x;
                if(keep==null || keep(new(x+wide*.5f,z+deep*.5f)))into.Block(T(x+wide*.5f,y-thick*.5f+R(-.004f,.002f),z+deep*.5f,R(-.008f,.008f)),new(wide-.018f,thick,deep-.018f),StoneShade(),.022f);
                x+=wide;
            }
            z+=deep;
        }
    }

    // ---- What makes it a home ----
    // Dry grass, leaves and moss in a ring, as a Pet would push them together.
    internal void Nest(Vector3 at,float radius,bool mossy=false,float oval=1,float yaw=0)
    {
        var turn=new Basis(Vector3.Up,yaw);string[] tints=mossy ? new[]{"6f7f3d","8c8a47","b79f5e","59692f"} : new[]{"cfae62","b8924a","dcc07c","a4854a","c4a05a"};
        Straw.Lump(new(turn,at+Vector3.Up*.012f),new(radius*.92f,.034f,radius*.92f*oval),new(mossy ? "7c7a40" : "a98a4c"),18,4);
        int blades=(int)(430*radius*radius*oval)+150;
        for(int i=0;i<blades;i++)
        {
            float a=R(0,MathF.Tau),q=MathF.Sqrt(R(0,1));bool rim=i%3!=0;float far=rim ? R(.74f,1.06f) : q*.86f;var p=new Vector3(MathF.Cos(a)*far*radius,0,MathF.Sin(a)*far*radius*oval);
            float way=a+MathF.PI/2+(rim ? R(-.5f,.5f) : R(-1.6f,1.6f)),l=R(.12f,.30f)*(rim ? 1.1f : 1),up=rim ? R(.03f,.115f) : R(.035f,.058f);var d=new Vector3(MathF.Cos(way),0,MathF.Sin(way))*l*.5f;
            Straw.Blade(at+turn*(p-d)+Vector3.Up*MathF.Max(.02f,up-.035f),at+turn*p+Vector3.Up*(up+.02f),at+turn*(p+d)+Vector3.Up*MathF.Max(.02f,up-.02f),R(.010f,.024f),Shade(tints[Chance.Next(tints.Length)],.12f));
        }
        for(int i=0;i<(mossy ? 26 : 12);i++)Leaf(at+turn*new Vector3(R(-1,1)*radius*.8f,0,R(-1,1)*radius*.8f*oval)+Vector3.Up*R(.05f,.075f),R(.05f,.10f),mossy ? "7f9a45" : Maybe(.5f) ? "b9783b" : "93953f");
    }
    internal void Leaf(Vector3 at,float size,string tint)
    {
        float a=R(0,MathF.Tau);var d=new Vector3(MathF.Cos(a),R(-.1f,.1f),MathF.Sin(a))*size;Straw.Blade(at-d,at+Vector3.Up*.012f,at+d,size*.95f,Shade(tint,.16f));
    }
    internal void Pebble(Vector3 at,float size,string tint)=>Clay.Lump(T(at.X,at.Y+size*.55f,at.Z,R(0,6)),new(size*R(.9f,1.3f),size*.6f,size),Shade(tint,.08f),9,5);
    internal void Fruit(Vector3 at,float size,string tint){Clay.Lump(T(at.X,at.Y+size*.9f,at.Z,R(0,6)),new(size,size*.92f,size),Shade(tint,.08f),11,6,1,.16f);Clay.Stick(at+Vector3.Up*size*1.5f,at+Vector3.Up*size*2.15f+Vector3.Right*size*.2f,size*.09f,size*.06f,new("6b4a2c"),5);}
    // What a Pet brings home: shells, cones, feathers, smooth stones, a flower.
    internal void Treasure(Vector3 at,float spread,int count)
    {
        for(int i=0;i<count;i++)
        {
            float a=i*2.39996f+R(0,.5f),q=spread*MathF.Sqrt((i+.5f)/count);var p=at+new Vector3(MathF.Cos(a)*q,0,MathF.Sin(a)*q);
            switch(i%5)
            {
                case 0:Pebble(p,R(.028f,.05f),new[]{"8fb1b5","c98f74","e5dcc4","7d86a5"}[Chance.Next(4)]);break;
                case 1:for(int k=0;k<5;k++)Clay.Lump(T(p.X,p.Y+.012f+k*.009f,p.Z,0),new(.040f-k*.0068f,.011f,.040f-k*.0068f),Shade(k%2==0 ? "efd9c2" : "dba98c",.05f),9,4);break;
                case 2:for(int k=0;k<4;k++)Clay.Turned(T(p.X,p.Y+k*.020f,p.Z,k*.7f),new[]{(.008f,.0f),(.034f-k*.006f,.008f),(.010f,.028f)},Shade("7a5836",.1f),9);break;
                case 3:{float yaw=R(0,6);var d=new Vector3(MathF.Cos(yaw),.12f,MathF.Sin(yaw))*.10f;Straw.Blade(p-d+Vector3.Up*.02f,p+Vector3.Up*.03f,p+d+Vector3.Up*.02f,.042f,Shade(Maybe(.5f) ? "dfe6ea" : "7fa3c9",.06f));break;}
                default:{var c=new Color(new[]{"f0b9c4","f6dd7a","c9b2ea"}[Chance.Next(3)]);for(int k=0;k<6;k++){float t=k*MathF.Tau/6;Clay.Lump(T(p.X+MathF.Cos(t)*.026f,p.Y+.014f,p.Z+MathF.Sin(t)*.026f),new(.018f,.006f,.018f),c,7,4);}Clay.Lump(T(p.X,p.Y+.018f,p.Z),new(.013f,.009f,.013f),new("d99a38"),7,4);break;}
            }
        }
    }
    // A low basket of willow: whoever stands on the floor can look into it.
    internal void Basket(Vector3 at,float radius,float high,string tint="b38a52")
    {
        int rows=Math.Max(4,(int)(high/.028f));
        for(int j=0;j<rows;j++){float y=high*j/rows;float r=radius*(.84f+.16f*j/rows);int odd=j;Wood.Turned(T(at.X,at.Y+y,at.Z),new[]{(r-.012f,0f),(r+.014f,.014f),(r-.012f,.030f)},Shade(tint,.10f),26,(a,_)=>.022f*MathF.Sin(a*13+odd*MathF.PI));}
        Wood.Turned(T(at.X,at.Y+high,at.Z),new[]{(radius-.03f,-.01f),(radius-.015f,.022f),(radius+.015f,.022f),(radius+.028f,-.01f)},Shade(tint,.06f),26);Wood.Turned(T(at.X,at.Y+.012f,at.Z),new[]{(0f,0f),(radius*.86f,0)},Shade(tint,.05f),22);
        Barrier.Round(Root,at,radius*.92f,.9f);
    }
    // A round bed: a thick rim and a soft middle one can walk into.
    internal void Bed(Vector3 at,float radius,string rim,string middle,float oval=1,float yaw=0)
    {
        var turn=new Basis(Vector3.Up,yaw);int parts=(int)(13*radius/.5f);
        for(int i=0;i<parts;i++)
        {
            float a=i*MathF.Tau/parts;var p=turn*new Vector3(MathF.Cos(a)*radius,.045f,MathF.Sin(a)*radius*oval);
            Cloth.Lump(new(turn*new Basis(Vector3.Up,-a),at+p),new(.075f,.058f,MathF.PI*radius/parts*1.25f),Shade(rim,.045f),10,6,.85f);
        }
        Cloth.Lump(new(turn,at+Vector3.Up*.02f),new(radius*.97f,.036f,radius*.97f*oval),new(middle),28,6,1);
        for(int i=0;i<3;i++){float a=R(0,6);Cloth.Lump(new(turn*Basis.FromEuler(new(0,a,0)),at+turn*new Vector3(MathF.Cos(a)*radius*.55f,.05f,MathF.Sin(a)*radius*.55f*oval)),new(.12f,.022f,.07f),Shade(middle,.10f),10,5,.8f);}
    }
    internal void Cushion(Vector3 at,float size,string tint,float yaw=0,float oval=.8f)
    {
        Cloth.Lump(T(at.X,at.Y+.045f,at.Z,yaw),new(size,.050f,size*oval),Shade(tint,.04f),18,7,.62f,.18f);
        foreach(int sx in new[]{-1,1})foreach(int sz in new[]{-1,1}){var p=T(at.X,at.Y+.045f,at.Z,yaw)*new Vector3(sx*size*.80f,0,sz*size*oval*.80f);Cloth.Lump(T(p.X,p.Y,p.Z),new(.016f,.016f,.016f),new("efe0bd"),6,4);}
    }
    internal void Rug(Vector3 at,Vector2 size,float yaw,params string[] bands)
    {
        var turn=new Basis(Vector3.Up,yaw);float w=size.X*.5f,d=size.Y*.5f;
        Cloth.Sheet((u,v)=>{float x=(u*2-1),z=(v*2-1);return at+turn*new Vector3(x*w*(1+.02f*MathF.Sin(z*9)),.012f+.005f*MathF.Sin(x*7+z*5),z*d);},40,28,(u,v)=>{int band=(int)(MathF.Abs(u*2-1)*bands.Length*.999f);float zig=MathF.Abs((v*9)%1-.5f);if(MathF.Abs(MathF.Abs(u*2-1)-.55f)<.05f+.05f*zig)band=(band+1)%bands.Length;return new(bands[band]);});
        for(int i=0;i<34;i++){float z=(i/33f*2-1)*d;foreach(int s in new[]{-1,1})Straw.Blade(at+turn*new Vector3(s*w,.014f,z),at+turn*new Vector3(s*(w+.04f),.016f,z),at+turn*new Vector3(s*(w+.09f),.010f,z+R(-.01f,.01f)),.012f,new("e8d9b4"));}
    }
    // A low board with things on it: everything within reach of a small paw.
    internal void LowShelf(Vector3 at,float wide,float yaw,int boards=2)
    {
        var pose=T(at.X,at.Y,at.Z,yaw);
        foreach(int s in new[]{-1,0,1})Wood.Block(pose*T(s*(wide*.5f-.06f),.02f+boards*.11f,0),new(.06f,.06f+boards*.22f,.30f),NewWood(),.012f);
        for(int i=0;i<boards;i++)Wood.Block(pose*T(0,.06f+i*.23f,.01f),new(wide,.034f,.36f),NewWood(),.010f);
        Furniture(at,new(wide,.34f),yaw);
    }
    internal Vector3 On(Vector3 at,float yaw,float x,float y,float z)=>T(at.X,at.Y,at.Z,yaw)*new Vector3(x,y,z);
    // Toys a small one can carry: a stuffed ball, a wooden animal on wheels, rings.
    internal void Toy(Vector3 at,int kind,float yaw=0)
    {
        var p=T(at.X,at.Y,at.Z,yaw);
        if(kind%4==0){string[] c={"d9785c","efe0bd","6f9aa8"};for(int i=0;i<6;i++)Cloth.Lump(p*T(0,.075f,0,i*MathF.Tau/6),new(.074f,.074f,.030f),new(c[i%3]),12,8);}
        else if(kind%4==1)
        {
            Wood.Lump(p*T(0,.085f,0),new(.045f,.040f,.075f),Shade("c99a5e",.05f),12,7,.8f);Wood.Lump(p*T(0,.135f,.065f),new(.032f,.034f,.036f),Shade("c99a5e",.05f),10,6);foreach(int s in new[]{-1,1}){Wood.Lump(p*T(s*.022f,.175f,.055f,0,0,s*.3f),new(.010f,.026f,.012f),Shade("a8763e",.05f),7,5);foreach(int f in new[]{-1,1})Wood.Turned(p*T(s*.052f,.030f,f*.045f,0,0,MathF.PI/2),new[]{(0f,-.010f),(.030f,-.010f),(.030f,.010f),(0,.010f)},new("9c4f3c"),12);}
        }
        else if(kind%4==2){string[] c={"c8554a","e3a84a","79a05a","5f8fb3"};Wood.Stick(p*Vector3.Zero,p*new Vector3(0,.17f,0),.012f,.012f,NewWood(),7);for(int i=0;i<4;i++)Clay.Turned(p*T(0,.022f+i*.032f,0),new[]{(.014f,-.014f),(.072f-i*.012f,-.014f),(.078f-i*.012f,0f),(.072f-i*.012f,.014f),(.014f,.014f)},new(c[i]),16);}
        else for(int i=0;i<5;i++)Wood.Block(p*T((i%3-1)*.075f,.030f+(i/3)*.058f,R(-.02f,.02f),R(-.3f,.3f)),new(.055f,.055f,.055f),new(new[]{"d9785c","e3b85a","7fa36a","6a94b5","efe6d0"}[i]),.008f);
    }
    // A drawing on a piece of bark paper, leaning on or hanging at a wall; the same hand as in the album.
    internal void Drawing(Vector3 at,float yaw,string theme,int level,int seed,float wide=.34f,float tilt=0,string subject="")
    {
        var record=new TamagochiDrawingRecord{Id="village-"+seed,Theme=theme,Level=level,Seed=seed,Version=TamagochiDrawingComposer.Version,Subject=subject,AuthorTint=new[]{"Green","Yellow","Blue","Pink"}[seed%4]};
        var composition=TamagochiDrawingComposer.Compose(record);
        var canvas=DrawingCanvas.Render(composition,192,144);
        var picture=ImageTexture.CreateFromImage(Image.CreateFromData(canvas.Width,canvas.Height,false,Image.Format.Rgba8,canvas.Pixels));
        var pose=T(at.X,at.Y,at.Z,yaw,-tilt,R(-.05f,.05f));
        Root.AddChild(new MeshInstance3D{Name="PetDrawing",Mesh=new QuadMesh{Size=new(wide,wide*.75f)},Transform=pose*T(0,0,.012f),MaterialOverride=new StandardMaterial3D{AlbedoTexture=picture,Roughness=.95f,TextureFilter=BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps},CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
        Wood.Block(pose*T(0,0,0),new(wide+.03f,wide*.75f+.03f,.014f),Shade("cdb58a",.05f),.006f);
    }
    // A lamp the people hung up: horn in a wooden frame, lit when it gets dark.
    internal (OmniLight3D Light,StandardMaterial3D Glow) Lamp(Vector3 at,float cord,float range=6.5f)
    {
        Wood.Stick(at+Vector3.Up*.17f,at+Vector3.Up*(.17f+cord),.008f,.008f,new("8a7a5a"),5);foreach(float y in new[]{-.14f,.14f})Wood.Block(T(at.X,at.Y+y,at.Z,.4f),new(.23f,.028f,.23f),NewWood(),.008f);
        foreach(int sx in new[]{-1,1})foreach(int sz in new[]{-1,1})Wood.Block(T(at.X,at.Y,at.Z,.4f)*T(sx*.095f,0,sz*.095f),new(.022f,.27f,.022f),NewWood(),.005f);
        var glow=new StandardMaterial3D{AlbedoColor=new("d9bd86"),EmissionEnabled=true,Emission=new("ffb765"),EmissionEnergyMultiplier=0,Roughness=.9f};
        Root.AddChild(new MeshInstance3D{Mesh=new BoxMesh{Size=new(.165f,.25f,.165f)},Transform=T(at.X,at.Y,at.Z,.4f),MaterialOverride=glow,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
        var light=new OmniLight3D{Position=at-Vector3.Up*.05f,LightColor=new("ffc98a"),LightEnergy=0,OmniRange=range,OmniAttenuation=1.1f,ShadowEnabled=false};Root.AddChild(light);return (light,glow);
    }
}
