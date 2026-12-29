using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The six jewel medals: every one has its own outline, its own cut, its own metal and its own ribbon. About five
// centimetres across as worn; the stone looks towards +Z.
internal static class JewelMedalArt
{
    private sealed record Kind(Vector2[] Outline,string Stone,string Metal,string Ribbon,float Metallic,float Rough,float Glow,float Thick);
    private static Vector2 Polar(float turn,float r)=>new(Mathf.Sin(turn*Mathf.Tau)*r,Mathf.Cos(turn*Mathf.Tau)*r);
    internal static Color Tint(string id)=>new(Of(id).Stone);
    private static Kind Of(string id)=>id switch
    {
        // A drop of clear blue water in silver.
        "jewel-aquamarine"=>new(Enumerable.Range(0,20).Select(i=>{float t=i/20f,a=t*Mathf.Tau;return new Vector2(Mathf.Sin(a)*.78f*Mathf.Pow(Mathf.Sin(a*.5f),1.1f)*1.12f,.95f*Mathf.Cos(a)-.10f);}).ToArray(),"5fd4e0","dfe8ee","2f86b5",.10f,.05f,.22f,.42f),
        // The sun: a round stone in a wreath of gold rays.
        "jewel-topaz"=>new(Enumerable.Range(0,16).Select(i=>Polar(i/16f,.70f)).ToArray(),"ffb52e","f0c04a","e8743a",.15f,.07f,.32f,.40f),
        // A leaf, pointed at both ends, in green gold.
        "jewel-peridot"=>new(Enumerable.Range(0,18).Select(i=>{float t=i/18f,a=t*Mathf.Tau;return new Vector2(Mathf.Sign(Mathf.Sin(a))*Mathf.Pow(Mathf.Abs(Mathf.Sin(a)),1.6f)*.62f,Mathf.Cos(a)*.98f).Rotated(-.35f);}).ToArray(),"9bd43a","b9b45a","4c8a3a",.05f,.10f,.20f,.38f),
        // A shield with eight corners, dark red in old copper.
        "jewel-garnet"=>new(new Vector2[]{new(-.62f,.80f),new(0,.92f),new(.62f,.80f),new(.80f,.30f),new(.58f,-.42f),new(0,-.95f),new(-.58f,-.42f),new(-.80f,.30f)},"a3142b","b5683c","5b1a24",.25f,.12f,.16f,.46f),
        // A black moon, polished, not cut; its rim is gold.
        "jewel-onyx"=>new(Enumerable.Range(0,26).Select(i=>{float t=i/26f;if(t<.62f){float a=Mathf.Lerp(-.36f,.36f,t/.62f)*Mathf.Tau;return new Vector2(-Mathf.Cos(a)*.92f+.12f,Mathf.Sin(a)*.92f);}else{float a=Mathf.Lerp(.27f,-.27f,(t-.62f)/.38f)*Mathf.Tau;return new Vector2(-Mathf.Cos(a)*.62f+.42f,Mathf.Sin(a)*.72f);}}).ToArray(),"17151c","d9b04a","3a3145",.0f,.04f,.0f,.34f),
        // A star of eight points, colourless, full of light, in white gold.
        _=>new(Enumerable.Range(0,16).Select(i=>Polar(i/16f,i%2==0 ? .98f : .60f)).ToArray(),"eef8ff","f4f2ea","8fb8f0",.30f,.02f,.45f,.52f)
    };
    private static readonly Dictionary<string,(Mesh Stone,Mesh Rim)> cut=new();
    private static (Mesh Stone,Mesh Rim) Cut(string id,Kind k)
    {
        if(cut.TryGetValue(id,out var known) && GodotObject.IsInstanceValid(known.Stone))return known;
        var o=k.Outline;int n=o.Length;var middle=o.Aggregate(Vector2.Zero,(a,b)=>a+b)/n;if(id=="jewel-onyx")middle=new(-.45f,0);
        Vector3 At(int i,float share,float z){var p=middle+(o[i%n]-middle)*share;return new(p.X,p.Y,z);}
        var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);void Tri(Vector3 a,Vector3 b,Vector3 c){if((b-a).Cross(c-a).Z<0)(b,c)=(c,b);s.AddVertex(a);s.AddVertex(c);s.AddVertex(b);}
        bool polished=id=="jewel-onyx";float top=k.Thick;
        for(int i=0;i<n;i++)
        {
            if(polished)
            {
                // Smooth: no facets, only a round back, along the crescent.
                Vector2 In(int j)=>o[j%n].MoveToward(Spine(o[j%n]),.12f);Vector3 P(int j,float z,bool inner){var p=inner ? In(j) : o[j%n];return new(p.X,p.Y,z);}
                Tri(P(i,.08f,false),P(i+1,.08f,false),P(i,top*.8f,true));Tri(P(i+1,.08f,false),P(i+1,top*.8f,true),P(i,top*.8f,true));var m=Spine((o[i]+o[(i+1)%n])*.5f);Tri(P(i,top*.8f,true),P(i+1,top*.8f,true),new(m.X,m.Y,top));continue;
            }
            // Crown facets, then star facets, then the table.
            var a=At(i,1,.08f);var b=At(i+1,1,.08f);var g=(At(i,.76f,top*.68f)+At(i+1,.76f,top*.68f))*.5f;var g0=(At(i+n-1,.76f,top*.68f)+At(i,.76f,top*.68f))*.5f;var t=At(i,.52f,top);var t1=At(i+1,.52f,top);
            Tri(a,b,g);Tri(a,g,g0);Tri(g0,g,t);Tri(t,g,t1);Tri(t,t1,new(middle.X,middle.Y,top));
        }
        s.GenerateNormals();var stone=s.Commit();
        // The setting: a rounded band round the outline.
        var r=new SurfaceTool();r.Begin(Mesh.PrimitiveType.Triangles);for(int i=0;i<n;i++){Vector3 A(int j){var p=o[j%n]+(o[j%n]-middle).Normalized()*.03f;return new(p.X,p.Y,.05f);}NatureModels.Tube(r,A(i),A(i+1),.085f,.085f,8);}
        r.GenerateNormals();return cut[id]=(stone,r.Commit());
    }
    // The middle line of the crescent.
    private static Vector2 Spine(Vector2 p){float a=Mathf.Atan2(p.Y,-(p.X-.2f));a=Mathf.Clamp(a,-1.75f,1.75f);return new(-Mathf.Cos(a)*.74f+.22f,Mathf.Sin(a)*.80f);}
    private static readonly Dictionary<string,Material[]> skins=new();
    private static Material[] Skins(string id,Kind k)
    {
        if(skins.TryGetValue(id,out var known) && GodotObject.IsInstanceValid(known[0]))return known;
        // Light that plays inside the stone: brighter where a facet looks at the eye.
        var stone=new ShaderMaterial{Shader=new(){Code="""
            shader_type spatial;uniform vec3 tint:source_color;uniform float metallic;uniform float rough;uniform float glow;varying vec3 place;
            void vertex(){place=VERTEX;}
            void fragment(){
                vec3 n=normalize(cross(dFdx(VERTEX),dFdy(VERTEX)));float facing=abs(dot(n,normalize(VIEW)));
                float fire=pow(abs(sin(dot(n,vec3(9.0,13.0,5.0))+place.x*2.0)),3.0);
                ALBEDO=mix(tint*.62,mix(tint,vec3(1.0),.55),fire*.8);METALLIC=metallic;ROUGHNESS=rough;SPECULAR=.9;
                EMISSION=tint*glow*(.35+.9*fire)+vec3(pow(1.0-facing,3.0))*.12;
            }
            """}};
        var c=new Color(k.Stone);stone.SetShaderParameter("tint",c);stone.SetShaderParameter("metallic",k.Metallic);stone.SetShaderParameter("rough",k.Rough);stone.SetShaderParameter("glow",k.Glow);
        return skins[id]=new Material[]{stone,new StandardMaterial3D{AlbedoColor=new(k.Metal),Metallic=.65f,Roughness=.26f},new StandardMaterial3D{AlbedoColor=new(k.Ribbon),Roughness=.85f,CullMode=BaseMaterial3D.CullModeEnum.Disabled}};
    }
    // The same medal flat, for the menus; one that has not been won is only a pale outline.
    internal static void Draw(CanvasItem canvas,string id,Vector2 centre,float radius,bool won)
    {
        var k=Of(id);int n=k.Outline.Length;Vector2 P(Vector2 p)=>centre+new Vector2(p.X,-p.Y)*radius*.92f;var around=k.Outline.Select(P).ToArray();var closed=around.Append(around[0]).ToArray();
        if(!won){canvas.DrawColoredPolygon(around,new Color(.35f,.33f,.28f,.10f));canvas.DrawPolyline(closed,new Color(.42f,.38f,.30f,.45f),Mathf.Max(1.2f,radius*.06f),true);return;}
        var metal=new Color(k.Metal);var tint=new Color(k.Stone);var ribbon=new Color(k.Ribbon);
        foreach(int side in new[]{-1,1})canvas.DrawColoredPolygon(new[]{P(new(side*.05f,.55f)),P(new(side*.45f,.45f)),P(new(side*.78f,1.32f)),P(new(side*.30f,1.42f))},side<0 ? ribbon : ribbon.Darkened(.18f));
        if(id=="jewel-topaz")for(int i=0;i<12;i++){var tip=Polar(i/12f,1.12f);var a=Polar(i/12f-.032f,.72f);var b=Polar(i/12f+.032f,.72f);canvas.DrawColoredPolygon(new[]{P(tip),P(a),P(b)},metal);}
        canvas.DrawPolyline(closed,metal.Darkened(.35f),radius*.30f,true);canvas.DrawPolyline(closed,metal,radius*.22f,true);canvas.DrawColoredPolygon(around,tint.Darkened(.12f));
        if(id=="jewel-onyx"){canvas.DrawArc(P(new(.12f,0)),radius*.68f,Mathf.Pi*.72f,Mathf.Pi*1.22f,18,new Color(1,1,1,.55f),radius*.09f,true);return;}
        var middle=k.Outline.Aggregate(Vector2.Zero,(a,b)=>a+b)/n;Vector2 In(int i)=>P(middle+(k.Outline[i%n]-middle)*.55f);
        for(int i=0;i<n;i++)
        {
            float light=.5f+.5f*Mathf.Sin(i*2.4f+.6f);var facet=new[]{around[i],around[(i+1)%n],In(i+1),In(i)};
            canvas.DrawColoredPolygon(facet,light>.5f ? tint.Lightened((light-.5f)*.9f) : tint.Darkened((.5f-light)*.55f));
        }
        canvas.DrawColoredPolygon(Enumerable.Range(0,n).Select(In).ToArray(),tint.Lightened(.34f));
    }
    private static Mesh? tail;
    internal static Node3D Build(string id,float size=1,bool ribbon=true)
    {
        var k=Of(id);var (stone,rim)=Cut(id,k);var skin=Skins(id,k);var root=new Node3D{Name="JewelMedal"};root.SetMeta("medal",id);var body=new Node3D{Scale=Vector3.One*.030f*size};root.AddChild(body);
        MeshInstance3D Add(Mesh mesh,Material material,Vector3 at=default,Vector3 turn=default,Vector3? scale=null){var m=new MeshInstance3D{Mesh=mesh,Position=at,Rotation=turn,Scale=scale ?? Vector3.One,MaterialOverride=material};body.AddChild(m);return m;}
        Add(stone,skin[0]);Add(rim,skin[1]);
        // The plate behind, and what belongs to the shape: rays, stem, rivets.
        Add(new CylinderMesh{TopRadius=.72f,BottomRadius=.72f,Height=.08f,RadialSegments=28},skin[1],new(0,0,-.03f),new(Mathf.Pi/2,0,0),id=="jewel-onyx" ? new(.35f,1,.35f) : id=="jewel-peridot" ? new(.62f,1,.9f) : null);
        if(id=="jewel-topaz")for(int i=0;i<12;i++){var p=Polar(i/12f,.98f);Add(new CylinderMesh{TopRadius=0,BottomRadius=.15f,Height=i%2==0 ? .42f : .28f,RadialSegments=8},skin[1],new(p.X,p.Y,.02f),new(0,0,-i/12f*Mathf.Tau));}
        if(id=="jewel-garnet")foreach(var p in k.Outline)Add(new SphereMesh{Radius=.10f,Height=.20f,RadialSegments=10,Rings=6},skin[1],new(p.X*1.05f,p.Y*1.05f,.10f));
        if(id=="jewel-peridot")Add(new CylinderMesh{TopRadius=.03f,BottomRadius=.05f,Height=.5f,RadialSegments=8},skin[1],new(-.42f,-1.02f,.03f),new(0,0,-.6f));
        if(id=="jewel-diamond")for(int i=0;i<8;i++){var p=Polar((i+.5f)/8,.90f);Add(new SphereMesh{Radius=.075f,Height=.15f,RadialSegments=10,Rings=6},skin[1],new(p.X,p.Y,.03f));}
        if(!ribbon)return root;
        // Two short ends of ribbon above, folded towards the neck.
        if(!GodotObject.IsInstanceValid(tail)){var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);foreach(var p in new[]{new Vector3(-.24f,0,0),new(-.30f,1,0),new(.24f,0,0),new(.24f,0,0),new(-.30f,1,0),new(.30f,1,0)})s.AddVertex(p);s.GenerateNormals();tail=s.Commit();}
        foreach(int side in new[]{-1,1})Add(tail!,skin[2],new(side*.12f,.72f,-.04f),new(-.35f,0,-side*.62f),new(1,1.05f,1));
        return root;
    }
    // On the chest of a Pet in the garden; the same place for every form, a little lower for a child.
    internal static void Sync(Node3D art,PetState state)
    {
        if(ImportedTamagochi.FirstModel)return;
        string wanted=state.CanAct ? state.Athletics.WornMedal : "";if(wanted.Length==0 && !art.HasMeta("jewel_medal"))return;
        if(art.FindChild("Body_1",true,false) is not MeshInstance3D torso || torso.Mesh==null)return;art.SetMeta("jewel_medal",true);
        var worn=torso.GetNodeOrNull<Node3D>("JewelMedal");
        if(worn!=null && worn.GetMeta("medal").AsString()!=wanted){torso.RemoveChild(worn);worn.QueueFree();worn=null;}
        if(wanted.Length==0 || worn!=null)return;
        var box=torso.Mesh.GetAabb();var medal=Build(wanted,1.35f);float high=box.Position.Y+box.Size.Y*.66f,z=Front(torso.Mesh,high,box.Size.Y*.05f,box.Size.X*.09f);
        medal.Position=new(box.GetCenter().X,high,z+.002f);medal.Rotation=new(-.16f,0,0);torso.AddChild(medal);
    }
    // How far the chest stands out at a height.
    private static float Front(Mesh mesh,float high,float band,float wide)
    {
        float front=float.MinValue,x=mesh.GetAabb().GetCenter().X;
        for(int s=0;s<mesh.GetSurfaceCount();s++)foreach(var v in mesh.SurfaceGetArrays(s)[(int)Mesh.ArrayType.Vertex].AsVector3Array())if(Mathf.Abs(v.Y-high)<band && Mathf.Abs(v.X-x)<wide)front=Mathf.Max(front,v.Z);
        return front>float.MinValue ? front : mesh.GetAabb().End.Z;
    }
}
