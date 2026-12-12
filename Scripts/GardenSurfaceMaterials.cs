using System.Collections.Generic;
using Godot;

namespace Mori;

// Textured surfaces of the main Mori Garden. Every material here is built once and shared;
// other zones keep their own materials (GardenArt.Material is unchanged).
internal static class GardenSurfaceMaterials
{
    internal static Texture2D T(string name) => GardenTextureLibrary.Get(name);

    // Open landscapes outside the garden (race valleys): the garden's grass, packed earth and sand
    // textures, plus weathered rock on steep ground. Vertex colour gives the blend: R earth path,
    // G rock, B sand; plain grass elsewhere. `tint` shifts the grass for each place.
    internal static ShaderMaterial Terrain(Color grass,Color rock)
    {
        var material=new ShaderMaterial { Shader=terrainShader ??= new Shader { Code=TerrainCode } };
        material.SetShaderParameter("grass_tex",T("grass_albedo")); material.SetShaderParameter("path_tex",T("path_albedo"));
        material.SetShaderParameter("sand_tex",T("sand_albedo")); material.SetShaderParameter("macro",T("macro_noise"));
        material.SetShaderParameter("grass_tint",new Vector3(grass.R,grass.G,grass.B));
        material.SetShaderParameter("rock_tint",new Vector3(rock.R,rock.G,rock.B));
        return material;
    }
    private static Shader? terrainShader;
    private const string TerrainCode = """
        shader_type spatial;
        uniform sampler2D grass_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D path_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D sand_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D macro : filter_linear_mipmap, repeat_enable;
        uniform vec3 grass_tint = vec3(1.0);
        uniform vec3 rock_tint = vec3(.56,.53,.46);
        varying vec3 world;
        varying vec3 weights;
        void vertex() { world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; weights=COLOR.rgb; }
        void fragment() {
            vec2 p=world.xz;
            vec4 broad=texture(macro,p/52.0);
            vec4 near=texture(macro,p/13.0+vec2(.31,.17));
            vec3 grass=texture(grass_tex,p/2.3).rgb*grass_tint*(.92+.14*broad.r);
            vec3 dirt=texture(path_tex,p/2.7).rgb*(.94+.10*broad.g);
            vec3 sand=texture(sand_tex,p/1.7).rgb*vec3(.97,.95,.90);
            float strata=sin(world.y*4.6+near.r*3.0)*.09+sin(world.y*13.0+p.x*.7)*.035;
            vec3 rock=rock_tint*(.84+.24*texture(macro,vec2(p.x-p.y,world.y*1.3)/3.0).b+strata);
            float fine=texture(macro,p/.85).b-.5;
            float path=smoothstep(.25,.75,weights.r+fine*.30);
            float stone=smoothstep(.30,.70,weights.g+fine*.25);
            float shore=smoothstep(.25,.75,weights.b+fine*.30);
            vec3 albedo=mix(grass,dirt,path);
            albedo=mix(albedo,sand,shore);
            albedo=mix(albedo,rock,stone);
            ALBEDO=albedo;
            ROUGHNESS=.95;
        }
        """;

    // Normal maps are OpenGL-style (green = up in the picture); these helpers turn a texel into a
    // world-space tilt for top (XZ) and side (XY / ZY) projections.
    private const string Common = """
        varying vec3 world;
        vec3 decode(vec4 texel) { return texel.rgb*2.0-1.0; }
        """;

    // ---------------------------------------------------------------- lawn, paths and the dry shore
    private static readonly string GroundCode = """
        shader_type spatial;
        uniform sampler2D grass_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D grass_nrm : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D path_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D path_nrm : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D sand_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D macro : filter_linear_mipmap, repeat_enable;
        uniform vec2 pond_center;
        uniform float pond_radius;
        """ + Common + """
        void vertex() { world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; }
        // The garden's existing trails (same formulas and widths as before the texture pass).
        float trails(vec2 p) {
            float path=1.0-smoothstep(.65,1.6,abs(p.x-sin(p.y*.29)*.85));
            path*=1.0-smoothstep(6.0,11.0,p.y);
            float side_path=(1.0-smoothstep(.6,1.55,abs(p.y+4.0+p.x*.54)))*smoothstep(1.0,5.0,p.x);
            path=max(path,side_path);
            float cross_path=(1.0-smoothstep(.65,1.85,abs(p.y-5.5-sin(p.x*.095)*2.3)))*
                smoothstep(9.0,18.0,abs(p.x))*(1.0-smoothstep(90.0,110.0,abs(p.x)));
            float long_path=(1.0-smoothstep(.65,1.6,abs(p.x-2.0-sin(p.y*.11)*4.5)))*smoothstep(13.0,26.0,abs(p.y));
            return max(max(path,cross_path*.75),long_path*.77);
        }
        void fragment() {
        """ + MountainInterior.VoidDiscard + """

            vec2 p=world.xz;
            vec4 broad=texture(macro,p/52.0);
            vec4 near=texture(macro,p/13.0+vec2(.31,.17));
            // One simple, saturated lawn (Refinement 1.1): a fine low-contrast texture at two scales (one turned)
            // so no square repeats, and only a faint brightness drift - no coloured patches.
            vec2 g1=p/2.3;
            vec2 g2=mat2(vec2(.80,-.60),vec2(.60,.80))*p/3.2+vec2(.5,.13);
            float turn=smoothstep(.36,.64,near.g);
            vec3 grass=mix(texture(grass_tex,g1).rgb,texture(grass_tex,g2).rgb,turn);
            vec3 gn=mix(decode(texture(grass_nrm,g1)),decode(texture(grass_nrm,g2)),turn);
            grass*=.975+.05*broad.r;
            // Edge noise for the trail and the shore (a soft, slightly ragged outline).
            float fine=texture(macro,p/.85).b-.5;
            // Trails: packed earth.
            vec2 pu=p/2.7;
            vec3 dirt=texture(path_tex,pu).rgb*mix(.94,1.05,broad.g);
            vec3 dn=decode(texture(path_nrm,pu));
            float wobble=(near.r-.5)*.50+(texture(macro,p/2.1).b-.5)*.30;
            float trail=smoothstep(.30,.72,trails(p)+wobble-fine*.35);
            // Dry sand ring around the pond, darker where it is wet.
            float d=distance(p,pond_center);
            float ring=1.0-smoothstep(pond_radius+.75,pond_radius+1.75,d+(near.b-.5)*1.0);
            float shore=smoothstep(.25,.75,ring-fine*.30);
            vec3 sand=texture(sand_tex,p/1.7).rgb*vec3(.97,.95,.90);
            vec3 albedo=mix(grass,dirt,trail);
            albedo=mix(albedo,sand,shore);
            albedo*=mix(.80,1.0,smoothstep(pond_radius+.55,pond_radius+1.15,d));
            float fade=1.0-smoothstep(18.0,60.0,length(VERTEX));
            vec3 tilt=mix(mix(gn*.6,dn*.9,trail),vec3(0.0,0.0,1.0),shore);
            vec3 nw=normalize(vec3(tilt.x*fade*.9,1.0,-tilt.y*fade*.9));
            NORMAL=normalize((VIEW_MATRIX*vec4(nw,0.0)).xyz);
            ALBEDO=albedo;
            ROUGHNESS=mix(.96,.88,trail);
            METALLIC=0.0;
            SPECULAR=mix(.20,.28,trail);
        }
        """;

    // ---------------------------------------------------------------- pond floor (below the water)
    private static readonly string PondFloorCode = """
        shader_type spatial;
        uniform sampler2D floor_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D sand_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D macro : filter_linear_mipmap, repeat_enable;
        uniform vec2 pond_center;
        uniform float pond_radius;
        uniform float pond_depth;
        """ + Common + """
        varying vec3 wnormal;
        void vertex() { world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; wnormal=MODEL_NORMAL_MATRIX*NORMAL; }
        void fragment() {
            vec3 up=normalize(wnormal);
            if (up.y<0.0) up=-up;
            NORMAL=normalize((VIEW_MATRIX*vec4(up,0.0)).xyz);
            vec2 p=world.xz;
            float d=distance(p,pond_center);
            vec3 bed=texture(floor_tex,p/2.6).rgb;
            vec3 sand=texture(sand_tex,p/1.7).rgb*vec3(.93,.90,.83);
            float rim=smoothstep(pond_radius-1.4,pond_radius+.2,d+(texture(macro,p/9.0).g-.5)*1.3);
            vec3 col=mix(bed,sand,rim);
            float depth=clamp(-world.y/pond_depth,0.0,1.0);
            col*=mix(vec3(.92,.90,.84),vec3(.60,.80,.82),depth);
            float a=texture(macro,p/1.15+vec2(TIME*.020,TIME*.012)).b;
            float b=texture(macro,p/0.95-vec2(TIME*.015,-TIME*.018)).b;
            float caustic=1.0-smoothstep(0.0,.075,abs(a-b));
            col+=vec3(.15,.18,.16)*caustic*smoothstep(.10,.45,depth);
            ALBEDO=col;
            ROUGHNESS=.86;
            SPECULAR=.25;
        }
        """;

    // ---------------------------------------------------------------- rock: tri-planar, only on rock
    // Sides use the layered cliff (or stone) picture, tops the stone picture, optionally with grass
    // patches on flat tops. Only the projections that matter are sampled (sharp blend weights).
    private static readonly string RockCode = """
        shader_type spatial;
        uniform sampler2D side_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D side_nrm : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D top_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D top_nrm : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D moss_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D macro : filter_linear_mipmap, repeat_enable;
        uniform float side_scale=3.2;
        uniform float top_scale=2.4;
        uniform float moss=0.0;
        uniform float normal_strength=1.0;
        uniform float ground_blend=1.0;
        uniform vec3 tint : source_color=vec3(1.0);
        uniform bool carve_void=true;
        uniform bool carve_gate=false;
        uniform bool use_vertex_color=false;
        """ + Common + """
        varying vec3 wnormal;
        varying vec3 vcolor;
        void vertex() {
            world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;
            wnormal=normalize(MODEL_NORMAL_MATRIX*NORMAL);
            vcolor=use_vertex_color ? COLOR.rgb : vec3(1.0);
        }
        void fragment() {
            if (carve_void) {
        """ + MountainInterior.VoidDiscard + """
            }
            if (carve_gate) {
                vec2 gate=vec2(world.x+18.45,world.y-.43);
                float arch=max(0.0,gate.y-2.53);
                if (world.z>-17.65 && world.y<5.03 && gate.y>0.0 && length(vec2(gate.x,arch))<2.25) discard;
            }
            vec3 n=normalize(wnormal);
            vec3 w=pow(abs(n),vec3(4.0)); w/=(w.x+w.y+w.z);
            vec3 col=vec3(0.0), tilt=vec3(0.0);
            if (w.x>.01) {
                float sx=n.x>=0.0 ? 1.0 : -1.0;
                vec2 uv=vec2(-world.z*sx,-world.y)/side_scale+vec2(.23,.0);
                col+=texture(side_tex,uv).rgb*w.x;
                vec3 t=decode(texture(side_nrm,uv));
                tilt+=(t.x*vec3(0.0,0.0,-sx)+t.y*vec3(0.0,1.0,0.0))*w.x;
            }
            if (w.z>.01) {
                float sz=n.z>=0.0 ? 1.0 : -1.0;
                vec2 uv=vec2(world.x*sz,-world.y)/side_scale;
                col+=texture(side_tex,uv).rgb*w.z;
                vec3 t=decode(texture(side_nrm,uv));
                tilt+=(t.x*vec3(sz,0.0,0.0)+t.y*vec3(0.0,1.0,0.0))*w.z;
            }
            if (w.y>.01) {
                vec2 uv=world.xz/top_scale;
                vec3 top=texture(top_tex,uv).rgb;
                vec3 t=decode(texture(top_nrm,uv));
                if (moss>0.0 && n.y>0.0) {
                    float m=smoothstep(.50,.85,n.y)*smoothstep(.40,.62,texture(macro,world.xz/6.5).g+moss-.5);
                    top=mix(top,texture(moss_tex,world.xz/2.3).rgb*vec3(.96,1.0,.92),m);
                    t*=1.0-m*.5;
                }
                col+=top*w.y;
                tilt+=(t.x*vec3(1.0,0.0,0.0)-t.y*vec3(0.0,0.0,1.0))*w.y;
            }
            col*=.88+.24*texture(macro,world.xz/31.0+world.y*.013).r;
            float foot=1.0-smoothstep(0.0,1.1,world.y);
            col=mix(col,col*vec3(.80,.82,.72),foot*ground_blend);
            ALBEDO=col*vcolor*tint;
            float fade=.35+.65*(1.0-smoothstep(30.0,90.0,length(VERTEX)));
            vec3 nw=normalize(n+tilt*normal_strength*fade);
            NORMAL=normalize((VIEW_MATRIX*vec4(nw,0.0)).xyz);
            ROUGHNESS=.88;
            SPECULAR=.22;
        }
        """;

    // ---------------------------------------------------------------- bark (cylinder UV around, height along)
    // Refinement 1.1: one plain, matte medium brown for trunks, limbs and roots alike; the texture adds only a
    // faint grain and the normal map barely tilts the light.
    private const string BarkCode = """
        shader_type spatial;
        uniform sampler2D bark_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D bark_nrm : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform float around=3.0;
        uniform float along=1.3;
        uniform vec3 tint : source_color=vec3(1.0);
        varying float height;
        void vertex() { height=VERTEX.y; }
        void fragment() {
            vec2 uv=vec2(UV.x*around,-height/along);
            ALBEDO=texture(bark_tex,uv).rgb*tint;
            NORMAL_MAP=texture(bark_nrm,uv).rgb;
            NORMAL_MAP_DEPTH=.5;
            ROUGHNESS=.95;
            METALLIC=0.0;
            SPECULAR=.15;
        }
        """;

    // ---------------------------------------------------------------- leaves: a dense core and a cut-out leafy shell
    private static string CrownCode(bool shell) => (shell ? """
        shader_type spatial;
        render_mode cull_disabled;
        """ : """
        shader_type spatial;
        """) + """
        uniform sampler2D leaves : source_color, filter_linear_mipmap, repeat_enable;
        uniform sampler2D macro : filter_linear_mipmap, repeat_enable;
        uniform float leaf_scale=1.3;
        uniform float puff=.55;
        uniform float phase=0.0;
        uniform vec3 tint : source_color=vec3(.88,.92,.84);
        varying vec3 lp;
        varying vec3 ln;
        void vertex() {
            vec3 s=vec3(length(MODEL_MATRIX[0].xyz),length(MODEL_MATRIX[1].xyz),length(MODEL_MATRIX[2].xyz));
            vec3 p=VERTEX*s;
            float bump=textureLod(macro,p.xz*.42+vec2(p.y*.37+phase),0.0).b;
            // Lumpy outline on the top and sides; the underside stays put so hanging fruit stays visible.
            float side=smoothstep(-.70,.15,NORMAL.y);
            VERTEX+=NORMAL*((bump-.42)*puff*side)/s;
            lp=VERTEX*s;
            ln=normalize(NORMAL/s);
        }
        void fragment() {
            vec3 n=normalize(ln);
            vec3 w=pow(abs(n),vec3(3.0)); w/=(w.x+w.y+w.z);
            vec4 tx=texture(leaves,lp.zy/leaf_scale)*w.x+texture(leaves,lp.xy/leaf_scale+.31)*w.z+
                texture(leaves,lp.xz/leaf_scale+.57)*w.y;
            tx.rgb=mix(vec3(dot(tx.rgb,vec3(.30,.59,.11))),tx.rgb,.86);
        """ + (shell ? "    if (tx.a<.55) discard;\n" : "") + """
            float up=n.y*.5+.5;
            vec3 col=tx.rgb*mix(.70,1.06,up);
        """ + (shell ? "    col*=1.05;\n" : "") + """
            ALBEDO=col*tint;
            ROUGHNESS=.84;
            SPECULAR=.12;
        }
        """;

    // ---------------------------------------------------------------- ferns and broad tropical leaves (GardenFern)
    // Vertex colours only (a small green palette baked in the mesh), both sides lit (the back a little darker),
    // and a barely visible sway that grows toward the leaf tips. COLOR.a carries the per-plant wind phase.
    private const string FernCode = """
        shader_type spatial;
        render_mode cull_disabled;
        uniform float sway=.028;
        void vertex() {
            vec3 o=MODEL_MATRIX[3].xyz;
            float ph=o.x*.37+o.z*.23+COLOR.a*6.283;
            float s=sin(TIME*1.15+ph)*.65+sin(TIME*1.9+ph*1.7)*.35;
            float t=UV.y;
            VERTEX.xz+=vec2(s,s*.55)*sway*t*t;
        }
        void fragment() {
            vec3 col=COLOR.rgb;
            if (!FRONT_FACING) col*=.84;
            ALBEDO=col;
            ROUGHNESS=.82;
            METALLIC=0.0;
            SPECULAR=.22;
        }
        """;

    private static readonly Dictionary<string,Shader> shaders=new();
    private static Shader Code(string key,string code)
    {
        if (!shaders.TryGetValue(key,out var shader)) shaders[key]=shader=new Shader { Code=code };
        return shader;
    }

    private static ShaderMaterial? ground, pondFloor, mountain, backdrop, stone, island, bark, crown, crownShell, palmBark, fern;
    internal static ShaderMaterial Fern => fern ??= Make("fern",FernCode,_ => { });
    private static StandardMaterial3D? reed;
    private static readonly Dictionary<Color,StandardMaterial3D> decor=new();

    internal static ShaderMaterial Ground => ground ??= Make("ground",GroundCode,m =>
    {
        m.SetShaderParameter("grass_tex",T("grass_albedo")); m.SetShaderParameter("grass_nrm",T("grass_normal"));
        m.SetShaderParameter("path_tex",T("path_albedo")); m.SetShaderParameter("path_nrm",T("path_normal"));
        m.SetShaderParameter("sand_tex",T("sand_albedo")); m.SetShaderParameter("macro",T("macro_noise"));
        m.SetShaderParameter("pond_center",new Vector2(GardenArt.Pond.X,GardenArt.Pond.Z));
        m.SetShaderParameter("pond_radius",GardenArt.PondRadius);
    });

    internal static ShaderMaterial PondFloor => pondFloor ??= Make("pond-floor",PondFloorCode,m =>
    {
        m.SetShaderParameter("floor_tex",T("pond_floor_albedo")); m.SetShaderParameter("sand_tex",T("sand_albedo"));
        m.SetShaderParameter("macro",T("macro_noise"));
        m.SetShaderParameter("pond_center",new Vector2(GardenArt.Pond.X,GardenArt.Pond.Z));
        m.SetShaderParameter("pond_radius",GardenArt.PondRadius);
        m.SetShaderParameter("pond_depth",GardenArt.PondDepth);
    });

    // The waterfall mountain, its ledges, balcony and doorway (carves the hidden room and the Plaza arch).
    internal static ShaderMaterial Mountain => mountain ??= Rock("mountain","cliff",3.4f,2.6f,.30f,1f,carveGate:true);
    // The tall boundary cliffs around the garden: larger layers, grassy tops.
    internal static ShaderMaterial Backdrop => backdrop ??= Rock("backdrop","cliff",7.5f,5f,.65f,.8f,tint:new Color(.94f,.95f,.93f));
    // Loose rocks, stepping stones, slabs and pillars: the finer stone picture on every side.
    internal static ShaderMaterial Stone => stone ??= Rock("stone","stone",1.7f,1.7f,.12f,1f,vertexColor:true);
    // The pond island: stone banks with a grassy top.
    internal static ShaderMaterial Island => island ??= Rock("island","stone",1.6f,2f,1.2f,1f);

    internal static ShaderMaterial Bark => bark ??= Make("bark",BarkCode,m =>
    {
        m.SetShaderParameter("bark_tex",T("bark_albedo")); m.SetShaderParameter("bark_nrm",T("bark_normal"));
    });
    internal static ShaderMaterial PalmBark => palmBark ??= Make("bark",BarkCode,m =>
    {
        m.SetShaderParameter("bark_tex",T("bark_albedo")); m.SetShaderParameter("bark_nrm",T("bark_normal"));
        m.SetShaderParameter("around",2f); m.SetShaderParameter("along",.55f); m.SetShaderParameter("tint",new Color(1.08f,1f,.9f));
    });
    internal static ShaderMaterial Crown => crown ??= Make("crown",CrownCode(false),m =>
    {
        m.SetShaderParameter("leaves",T("leaves_albedo")); m.SetShaderParameter("macro",T("macro_noise"));
    });
    internal static ShaderMaterial CrownShell => crownShell ??= Make("crown-shell",CrownCode(true),m =>
    {
        m.SetShaderParameter("leaves",T("leaves_albedo")); m.SetShaderParameter("macro",T("macro_noise"));
        m.SetShaderParameter("phase",.5f); m.SetShaderParameter("puff",.70f);
    });
    // Reeds and other small plants drawn in one MultiMesh: per-instance colour.
    internal static StandardMaterial3D Reed => reed ??= new StandardMaterial3D
    {
        VertexColorUseAsAlbedo=true, Roughness=.9f, MetallicSpecular=.15f, CullMode=BaseMaterial3D.CullModeEnum.Disabled
    };

    // Plain painted garden props (feeder, bed, sign post): one shared material per colour.
    internal static StandardMaterial3D Decor(Color color)
    {
        if (!decor.TryGetValue(color,out var material)) decor[color]=material=GardenArt.Material(color);
        return material;
    }

    private static ShaderMaterial Rock(string key,string side,float sideScale,float topScale,float moss,float normal,
        bool carveGate=false,bool vertexColor=false,Color? tint=null) => Make("rock",RockCode,m =>
    {
        m.SetShaderParameter("side_tex",T(side+"_albedo")); m.SetShaderParameter("side_nrm",T(side+"_normal"));
        m.SetShaderParameter("top_tex",T("stone_albedo")); m.SetShaderParameter("top_nrm",T("stone_normal"));
        m.SetShaderParameter("moss_tex",T("grass_albedo")); m.SetShaderParameter("macro",T("macro_noise"));
        m.SetShaderParameter("side_scale",sideScale); m.SetShaderParameter("top_scale",topScale);
        m.SetShaderParameter("moss",moss); m.SetShaderParameter("normal_strength",normal);
        m.SetShaderParameter("carve_gate",carveGate); m.SetShaderParameter("use_vertex_color",vertexColor);
        m.SetShaderParameter("tint",tint ?? Colors.White);
    });

    private static ShaderMaterial Make(string key,string code,System.Action<ShaderMaterial> setup)
    {
        var material=new ShaderMaterial { Shader=Code(key,code) };
        setup(material);
        return material;
    }
}
