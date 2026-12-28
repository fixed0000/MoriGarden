using System;
using System.Collections.Generic;
using Godot;

namespace Mori;

// Shared terrain and path tools. A region supplies relief, paths and material masks.
internal static class NatureTerrain
{
    internal static Vector2[] SmoothPath(params Vector2[] controls)
    {
        var result=new List<Vector2>();
        for(int i=0;i<controls.Length-1;i++)
        {
            var a=controls[Math.Max(0,i-1)]; var b=controls[i]; var c=controls[i+1]; var d=controls[Math.Min(i+2,controls.Length-1)];
            int count=Mathf.CeilToInt(b.DistanceTo(c)*1.5f);
            for(int j=0;j<count;j++)
            {
                float t=(float)j/count;
                result.Add(.5f*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t*t+(-a+3*b-3*c+d)*t*t*t));
            }
        }
        result.Add(controls[^1]); return result.ToArray();
    }
    internal static float PathDistance(Vector2 at,IEnumerable<Vector2[]> paths)
    {
        float best=float.MaxValue;
        foreach(var path in paths) for(int i=1;i<path.Length;i++)
        {
            var delta=path[i]-path[i-1];
            float t=Mathf.Clamp((at-path[i-1]).Dot(delta)/Mathf.Max(.0001f,delta.LengthSquared()),0,1);
            best=Mathf.Min(best,at.DistanceTo(path[i-1]+delta*t));
        }
        return best;
    }
    internal static MeshInstance3D Build(Node3D root,Func<float,float,float> height,Func<Vector2,Color> masks,ShaderMaterial? surfaceMaterial=null,string name="MeadowTerrain")
    {
        var bounds=new Rect2I(-40,-32,80,64);
        return BuildTile(root,height,bounds,CreateMaterial(masks,bounds,new(256,208),surfaceMaterial),name);
    }

    internal static MeshInstance3D BuildTile(Node3D root,Func<float,float,float> height,Rect2I bounds,Material material,string name)
    {
        var surface=new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        var vertices=new Vector3[bounds.Size.X+1,bounds.Size.Y+1];
        var normals=new Vector3[bounds.Size.X+1,bounds.Size.Y+1];
        for(int x=0;x<=bounds.Size.X;x++) for(int z=0;z<=bounds.Size.Y;z++)
        {
            float wx=bounds.Position.X+x,wz=bounds.Position.Y+z;
            vertices[x,z]=new(wx,height(wx,wz),wz);
            normals[x,z]=new Vector3(height(wx-1,wz)-height(wx+1,wz),2,height(wx,wz-1)-height(wx,wz+1)).Normalized();
        }
        void Add(int x,int z)
        {
            surface.SetNormal(normals[x,z]);
            surface.AddVertex(vertices[x,z]);
        }
        for(int x=0;x<bounds.Size.X;x++) for(int z=0;z<bounds.Size.Y;z++)
        {
            Add(x,z); Add(x+1,z); Add(x,z+1);
            Add(x+1,z); Add(x+1,z+1); Add(x,z+1);
        }
        surface.Index();
        var terrain=new MeshInstance3D { Name=name,Mesh=surface.Commit(),MaterialOverride=material };
        root.AddChild(terrain);
        terrain.CreateTrimeshCollision();
        return terrain;
    }

    internal static Material CreateMaterial(Func<Vector2,Color> masks,Rect2I bounds,Vector2I resolution,ShaderMaterial? surfaceMaterial=null)
    {
        var image=Image.CreateEmpty(resolution.X,resolution.Y,false,Image.Format.Rgba8);
        for(int x=0;x<resolution.X;x++) for(int y=0;y<resolution.Y;y++)
            image.SetPixel(x,y,masks(bounds.Position+new Vector2(x*(float)bounds.Size.X/(resolution.X-1),y*(float)bounds.Size.Y/(resolution.Y-1))));
        var material=new ShaderMaterial { Shader=new Shader { Code="""
            shader_type spatial;
            uniform sampler2D masks : filter_linear, repeat_disable;
            uniform vec2 mask_origin;
            uniform vec2 mask_size;
            uniform float wet=0.0;
            global uniform vec4 wind_flow;
            global uniform vec4 wind_gust;
            uniform sampler2D pools : filter_linear, repeat_disable, hint_default_black;
            varying vec3 world;
            float hash(vec2 p) { return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453); }
            float noise(vec2 p) {
                vec2 i=floor(p),f=fract(p); f=f*f*(3.0-2.0*f);
                return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);
            }
            void vertex() { world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; }
            void fragment() {
                vec4 mask=texture(masks,(world.xz-mask_origin)/mask_size);
                float broad=noise(world.xz*.23), grain=noise(world.xz*16.0);
                vec3 grass=mix(vec3(.23,.31,.16),vec3(.38,.44,.24),broad);
                grass=mix(grass,vec3(.22,.24,.14),mask.g*.7);
                vec3 dirt=mix(vec3(.40,.32,.22),vec3(.56,.46,.32),broad);
                vec3 rock=mix(vec3(.34,.36,.31),vec3(.48,.47,.39),grain);
                vec3 base=mix(grass,dirt,smoothstep(.04,.97,mask.r));
                base=mix(base,rock,mask.b*.75);
                base=mix(base,vec3(.30,.27,.20),mask.a*.94);
                // After rain the ground is darker, and puddles stand in the hollows of the trails.
                float hollow=texture(pools,(world.xz-mask_origin)/mask_size).r,rim=mix(1.02,.30,wet*(2.0-wet));
                float pool=step(.004,hollow)*smoothstep(rim-.01,rim+.09,hollow+(noise(world.xz*2.6)-.5)*.22);
                base*=1.0-.26*wet;
                // A gust runs over the grass as light bands.
                float along=dot(world.xz,wind_flow.xy),ahead=along-wind_gust.x,across=dot(world.xz,vec2(-wind_flow.y,wind_flow.x));
                float gust=wind_gust.y*(1.0-smoothstep(0.0,4.0,ahead))*smoothstep(-24.0,-7.0,ahead),roll=.5+.5*sin(wind_flow.w-along*.55+sin(across*.35)*1.2+noise(world.xz*.6)*1.4);
                base*=1.0+.20*gust*roll*roll*(1.0-smoothstep(.04,.6,mask.r))*(1.0-mask.a);
                ALBEDO=mix(base*(.94+grain*.12),mix(vec3(.16,.19,.20),vec3(.56,.68,.77),pow(1.0-clamp(dot(normalize((INV_VIEW_MATRIX*vec4(VIEW,0.0)).xyz),vec3(0.0,1.0,0.0)),0.0,1.0),2.6)),pool*.82); ROUGHNESS=mix(.97-.12*wet,.20,pool); SPECULAR=mix(.5,.34,pool);
                NORMAL=normalize(mix(NORMAL,(VIEW_MATRIX*vec4(0.0,1.0,0.0,0.0)).xyz,pool));
            }
            """ } };
        material=surfaceMaterial ?? material;
        material.SetShaderParameter("masks",ImageTexture.CreateFromImage(image));
        if(surfaceMaterial==null)
        {
            material.SetShaderParameter("mask_origin",(Vector2)bounds.Position);
            material.SetShaderParameter("mask_size",(Vector2)bounds.Size);
        }
        return material;
    }
    internal static void DistantHills(Node3D root,Func<float,float,float> height)
    {
        var mesh=new SurfaceTool(); mesh.Begin(Mesh.PrimitiveType.Triangles); mesh.SetSmoothGroup(0);
        Vector3 At(float x,float z)
        {
            float outside=Mathf.Max(Mathf.Abs(x)-40,Mathf.Abs(z)-32);
            float ridge=Mathf.SmoothStep(0,18,outside)*(8+Mathf.Sin(x*.13f+z*.09f)*2.5f);
            return new(x,height(Mathf.Clamp(x,-40,40),Mathf.Clamp(z,-32,32))+ridge,z);
        }
        for(int x=-76;x<76;x++) for(int z=-66;z<66;z++)
        {
            if(x>=-40 && x<40 && z>=-32 && z<32)continue;
            foreach(var p in new[]{At(x,z),At(x+1,z),At(x,z+1),At(x+1,z),At(x+1,z+1),At(x,z+1)}) mesh.AddVertex(p);
        }
        mesh.Index(); mesh.GenerateNormals();
        root.AddChild(new MeshInstance3D { Name="DistantWoodedSlopes",Mesh=mesh.Commit(),MaterialOverride=GardenArt.Material(new("566c50")) });
    }
}
