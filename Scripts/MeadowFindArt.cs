using System.Collections.Generic;
using Godot;

namespace Mori;

// The models of Tools/meadow_finds.py. "<name>" stands still, "<name>_sway" moves in the wind and bends under a paw.
internal static class MeadowFindArt
{
    private static readonly string[] Files={"res://Assets/meadow-finds.glb","res://Assets/beach-finds.glb","res://Assets/keepsakes.glb","res://Assets/meadow-birds.glb","res://Assets/meadow-fish.glb","res://Assets/tamagochi-wear.glb","res://Assets/birch-fawn.glb"};
    private static Dictionary<string,Mesh>? meshes;
    private static ShaderMaterial? matte,sway;
    private const string Code="""
        shader_type spatial;
        render_mode cull_disabled;
        uniform float wind=0.0;
        uniform float night=0.0;
        varying float glow;
        void vertex() {
            vec3 at=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;
            float gust=sin(TIME*1.3+at.x*.9+at.z*.6)+.45*sin(TIME*2.9+at.x*2.1);
            VERTEX.x+=gust*.022*UV.x*wind;
            VERTEX.z+=cos(TIME*1.05+at.z*.8)*.014*UV.x*wind;
            glow=1.0-COLOR.a;
        }
        void fragment() {
            vec3 tint=pow(COLOR.rgb,vec3(1.0/2.2)); // the file keeps linear colours, the garden is painted in sRGB
            ALBEDO=tint;
            ROUGHNESS=mix(.88,.35,glow);
            SPECULAR=.25;
            EMISSION=tint*glow*(.6+.9*night);
            BACKLIGHT=tint*.18*step(.001,wind);
        }
        """;
    private static ShaderMaterial Matte=>GodotObject.IsInstanceValid(matte) ? matte! : matte=new(){Shader=new(){Code=Code}};
    private static ShaderMaterial Swaying(){if(GodotObject.IsInstanceValid(sway))return sway!;sway=new(){Shader=Matte.Shader};sway.SetShaderParameter("wind",1.0f);sway.SetShaderParameter("night",MeadowNight.Dark);return sway;}
    // What glows a little by day shines at night.
    internal static void Night(float dark){foreach(var skin in new[]{matte,sway})if(GodotObject.IsInstanceValid(skin))skin!.SetShaderParameter("night",dark);}
    private static Dictionary<string,Mesh> Meshes()
    {
        if(meshes!=null)return meshes;
        // Read like the heroes and the Tamagochi: straight from the file, so nothing has to be imported first.
        var all=new Dictionary<string,Mesh>();
        void Visit(Node node){if(node is MeshInstance3D {Mesh:{} mesh})all[node.Name.ToString()]=mesh;foreach(var child in node.GetChildren())Visit(child);}
        foreach(string file in Files)
        {
            var document=new GltfDocument();var state=new GltfState();
            if(document.AppendFromFile(ProjectSettings.GlobalizePath(file),state)!=Error.Ok)throw new System.InvalidOperationException("Could not load "+file);
            var scene=document.GenerateScene(state);Visit(scene);scene.Free();
        }
        return meshes=all;
    }
    internal static bool Has(string name)=>Meshes().ContainsKey(name) || Meshes().ContainsKey(name+"_sway");
    // The space a model takes up, for its picture in the journal.
    internal static Aabb Bounds(string name)
    {
        Aabb? all=null;
        foreach(var key in new[]{name,name+"_sway"})if(Meshes().TryGetValue(key,out var mesh))all=all?.Merge(mesh.GetAabb()) ?? mesh.GetAabb();
        return all ?? throw new System.ArgumentException("No model for the find "+name);
    }
    // The other shoe of a pair: turned over in the mesh itself, a mirrored node would be lit from the wrong side.
    private static Mesh Mirrored(string name)
    {
        string key=name+"_mirrored";if(Meshes().TryGetValue(key,out var made))return made;
        var mesh=new ArrayMesh();
        for(int s=0;s<Meshes()[name].GetSurfaceCount();s++)
        {
            var parts=Meshes()[name].SurfaceGetArrays(s);
            foreach(int part in new[]{(int)Mesh.ArrayType.Vertex,(int)Mesh.ArrayType.Normal})
            {var points=parts[part].AsVector3Array();for(int i=0;i<points.Length;i++)points[i].X=-points[i].X;parts[part]=points;}
            var order=parts[(int)Mesh.ArrayType.Index].AsInt32Array();for(int i=0;i+2<order.Length;i+=3)(order[i],order[i+1])=(order[i+1],order[i]);parts[(int)Mesh.ArrayType.Index]=order;
            parts[(int)Mesh.ArrayType.Tangent]=default;mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,parts);
        }
        return Meshes()[key]=mesh;
    }
    internal static void Attach(Node3D item,string name,Transform3D pose,bool mirrored)
    {
        if(!mirrored){Attach(item,name,pose);return;}
        var root=new Node3D { Name="Still",Transform=pose };item.AddChild(root);
        root.AddChild(new MeshInstance3D { Name=name,Mesh=Mirrored(name),MaterialOverride=Matte,VisibilityRangeEnd=70 });
    }
    internal static void Attach(Node3D item,string name,Transform3D pose)
    {
        if(!Has(name))throw new System.ArgumentException("No model for the find "+name);
        // Only direct children bend when the object is touched.
        if(Meshes().TryGetValue(name,out var still))
        {
            var root=new Node3D { Name="Still",Transform=pose };item.AddChild(root);
            root.AddChild(new MeshInstance3D { Name=name,Mesh=still,MaterialOverride=Matte,VisibilityRangeEnd=70 });
        }
        if(Meshes().TryGetValue(name+"_sway",out var moving))
            item.AddChild(new MeshInstance3D { Name=name+"_sway",Mesh=moving,MaterialOverride=Swaying(),Transform=pose,VisibilityRangeEnd=70 });
    }
}
