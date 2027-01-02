using System.Collections.Generic;
using Godot;

namespace Mori;

internal static class GardenHorizon
{
    // Only the open side rims need fences. The north ridgeline and the southern cliffs already close the garden.
    internal static void Fence(Node3D root,float x,float from,float to)
    {
        var models=new NatureModels(root,24);
        var timber=GardenArt.Material(new("8b6c48"));
        var ends=GardenArt.Material(new("a88659"));
        var mesh=new BoxMesh { Size=Vector3.One };
        var fence=new StaticBody3D { Name=x<0 ? "GardenRimFenceWest" : "GardenRimFenceEast" };
        fence.SetMeta("no_step",true);
        fence.SetMeta("unclimbable",true);
        void Piece(string key,Vector3 at,Vector3 size,Material material,bool collision=true)
        {
            models.Instance(key,mesh,material,new(Basis.FromScale(size),at));
            if(collision)fence.AddChild(new CollisionShape3D { Position=at,Shape=new BoxShape3D { Size=size } });
        }
        int bays=Mathf.CeilToInt((to-from)/2.65f);
        float segment=(to-from)/bays;
        for(int i=0;i<=bays;i++)
        {
            float z=from+i*segment;
            Piece("RimFencePosts",new(x,.49f,z),new(.16f,1.05f,.17f),timber);
            Piece("RimFenceCaps",new(x,1.02f,z),new(.195f,.065f,.205f),ends,collision:false);
            if(i==bays)continue;
            foreach(float y in new[]{.30f,.72f})
                Piece("RimFenceRails",new(x,y,z+segment*.5f),new(.12f,.14f,segment),timber);
        }
        root.AddChild(fence);
        models.Flush();
    }

    internal static void Build(Node3D root)
    {
        var backdrop=new Node3D { Name="GardenHorizon" };
        root.AddChild(backdrop);
        var land=new SurfaceTool();
        land.Begin(Mesh.PrimitiveType.Triangles);
        var palette=new FastNoiseLite { Seed=50283,Frequency=.011f };
        const int radius=1080,cell=18;
        (float Height,float Trees,float Valley) Relief(float x,float z)
        {
            float distance=new Vector2(x,z).Length();
            float valley=palette.GetNoise2D(x,z);
            float hill=palette.GetNoise2D(x*1.61f+52,z*1.61f-71);
            float mountain=Mathf.Pow(Mathf.Max(0,palette.GetNoise2D(x*.53f+662,z*.52f)),1.45f);
            float rise=Mathf.SmoothStep(100,530,distance);
            float height=-64+valley*23+hill*12+mountain*265*rise;
            float trees=Mathf.SmoothStep(-.05f,.13f,palette.GetNoise2D(x*3.1f,z*3.1f)-valley*.27f);
            return (height,trees,valley);
        }
        void Vertex(float x,float z)
        {
            var (height,trees,_)=Relief(x,z);
            var tint=new Color("77816a").Lerp(new("4e6d5a"),trees*.84f).Lerp(new("849396"),Mathf.SmoothStep(4,82,height));
            land.SetColor(tint);
            land.AddVertex(new(x,height,z));
        }
        for(int x=-radius;x<radius;x+=cell)for(int z=-radius;z<radius;z+=cell)
        {
            Vertex(x,z);Vertex(x+cell,z);Vertex(x,z+cell);
            Vertex(x+cell,z);Vertex(x+cell,z+cell);Vertex(x,z+cell);
        }
        land.Index();
        land.GenerateNormals();
        var terrainMaterial=new ShaderMaterial { Shader=new Shader { Code="""
            shader_type spatial;
            render_mode unshaded, fog_disabled;
            varying vec3 world;
            varying vec3 tint;
            uniform vec3 horizon=vec3(.66,.85,.98);
            uniform float daylight=1.0;
            uniform float far_limit=930.0;
            uniform bool canopy=false;
            void vertex(){
                world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;
                tint=canopy ? vec3(.27,.40,.32)+sin(world.z*.28)*.038 : COLOR.rgb;
            }
            void fragment(){
                float range=length(world.xz-CAMERA_POSITION_WORLD.xz);
                vec3 normal=normalize((INV_VIEW_MATRIX*vec4(NORMAL,0.0)).xyz);
                float light=.79+.21*max(dot(normal,normalize(vec3(-.48,.85,-.25))),0.0);
                float haze=.26+.74*smoothstep(92.0,far_limit*.87,range);
                ALBEDO=mix(tint*light*mix(.29,.98,daylight),horizon,haze);
            }
            """ } };
        backdrop.AddChild(new MeshInstance3D { Name="DistantValleys",Mesh=land.Commit(),MaterialOverride=terrainMaterial,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off });
        var stands=new List<Transform3D>();
        var random=new RandomNumberGenerator { Seed=600181 };
        for(int i=0;i<3200;i++)
        {
            float x=random.RandfRange(-455,455),z=random.RandfRange(-455,455);
            var distance=new Vector2(x,z).Length();
            if(distance<95 || distance>475)continue;
            var (height,cover,valley)=Relief(x,z);
            if(cover<.68f || valley>.5f || height>-24)continue;
            // Anchor the small canopy to the same piecewise planar terrain it is drawn on.
            float a=Mathf.Floor(x/cell)*cell,b=Mathf.Floor(z/cell)*cell,u=(x-a)/cell,v=(z-b)/cell;
            float h00=Relief(a,b).Height,h10=Relief(a+cell,b).Height,h01=Relief(a,b+cell).Height,h11=Relief(a+cell,b+cell).Height;
            float bed=u+v<=1 ? h00+(h10-h00)*u+(h01-h00)*v : h11+(h01-h11)*(1-u)+(h10-h11)*(1-v);
            float tall=random.RandfRange(4.3f,9.2f),wide=tall*random.RandfRange(.41f,.73f);
            var size=new Vector3(wide,tall,wide);
            stands.Add(new(Basis.FromEuler(new(0,random.Randf()*Mathf.Tau,0)).Scaled(size),new(x,bed+tall*.32f,z)));
        }
        var forest=new MultiMesh { Mesh=new CylinderMesh { TopRadius=.025f,BottomRadius=.5f,Height=1,RadialSegments=5 },
            TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,InstanceCount=stands.Count };
        for(int i=0;i<stands.Count;i++)forest.SetInstanceTransform(i,stands[i]);
        var canopyMaterial=new ShaderMaterial { Shader=terrainMaterial.Shader };
        canopyMaterial.SetShaderParameter("canopy",true);
        backdrop.AddChild(new MultiMeshInstance3D { Name="DistantForest",Multimesh=forest,MaterialOverride=canopyMaterial,
            CastShadow=GeometryInstance3D.ShadowCastingSetting.Off });
        Clouds(backdrop);
    }

    // Clouds that lie in the valleys below.
    internal static void Clouds(Node3D backdrop)
    {
        var cloudShader=new Shader { Code="""
            shader_type spatial;
            render_mode unshaded,cull_disabled,depth_draw_never,fog_disabled;
            uniform float layer=0.0;
            uniform vec3 horizon=vec3(.66,.85,.98);
            uniform float daylight=1.0;
            uniform float far_limit=930.0;
            varying vec3 world;
            float hash(vec2 a){return fract(sin(dot(a,vec2(17.17,123.14)))*43758.54);}
            float noise(vec2 a){
                vec2 cell=floor(a),f=fract(a); f=f*f*(3.0-2.0*f);
                return mix(mix(hash(cell),hash(cell+vec2(1,0)),f.x),mix(hash(cell+vec2(0,1)),hash(cell+1.0),f.x),f.y);
            }
            void vertex(){world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;}
            void fragment(){
                vec2 p=world.xz*vec2(.013,.020)+vec2(layer*9.1,layer*3.1)+vec2(-TIME*.010,TIME*.004);
                float cover=noise(p)*.55+noise(p*2.07)*.27+noise(p*4.11)*.12+noise(p*8.29)*.06;
                float distance_to_camera=length(world.xz-CAMERA_POSITION_WORLD.xz);
                float opacity=smoothstep(.48,.69,cover)*(1.0-smoothstep(far_limit*.42,far_limit*.88,distance_to_camera));
                ALBEDO=mix(horizon,mix(vec3(.22,.26,.34),vec3(.94,.98,1.0),daylight),.56+smoothstep(.50,.78,cover)*.36);
                ALPHA=opacity*mix(.66,.53,layer);
            }
            """ };
        for(int i=0;i<2;i++)
        {
            var clouds=new ShaderMaterial { Shader=cloudShader,RenderPriority=i-2 };
            clouds.SetShaderParameter("layer",(float)i);
            backdrop.AddChild(new MeshInstance3D { Name=$"LowerClouds{i}",Position=new(0,-49+i*17,0),
                Mesh=new PlaneMesh { Size=new(1870,1870) },MaterialOverride=clouds,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off });
        }
    }

    internal static void Lighting(Node3D root,GardenDaySnapshot day,float far)
    {
        // The garden's own horizon, or one inside a sub-scene (a race valley).
        if((root.GetNodeOrNull<Node3D>("GardenHorizon") ?? root.FindChild("GardenHorizon",true,false) as Node3D) is not {} horizon)return;
        var tint=new Color("131b33").Lerp(new Color("a8d9fa").Lerp(new("a9b4ba"),Mathf.Max(MeadowWeather.Cloud,MeadowWeather.Mist)),day.DaylightIntensity);far*=1-.86f*MeadowWeather.Mist-.25f*MeadowWeather.Rain;
        foreach(var child in horizon.GetChildren())
            if(child is GeometryInstance3D mesh && mesh.MaterialOverride is ShaderMaterial material)
            {
                material.SetShaderParameter("horizon",new Vector3(tint.R,tint.G,tint.B));
                material.SetShaderParameter("daylight",day.DaylightIntensity);
                material.SetShaderParameter("far_limit",far);
            }
    }
}
