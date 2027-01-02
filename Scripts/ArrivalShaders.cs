using System.Collections.Generic;
using Godot;

namespace Mori;

// Surfaces of the two arrival places. The soft light of sky and stone is baked into the corners of every block
// (Tools/arrival_kit.py); the sun and its shadows are live, and far away the baked sunlit places take over from them.
internal static class ArrivalShaders
{
    private static readonly Dictionary<string,Texture2D> pictures=new();
    private static readonly Dictionary<string,Shader> shaders=new();
    internal static Texture2D Picture(string name)
    {
        if(pictures.TryGetValue(name,out var known))return known;
        string path="res://Assets/Arrival/"+name+".webp",file=ProjectSettings.GlobalizePath(path);Texture2D? made=null;
        if(System.IO.File.Exists(file)){var image=Image.LoadFromFile(file);if(image!=null && !image.IsEmpty()){image.GenerateMipmaps();made=ImageTexture.CreateFromImage(image);}}
        if(made==null && ResourceLoader.Exists(path))made=ResourceLoader.Load<Texture2D>(path);
        return pictures[name]=made ?? GardenTextureLibrary.Get("macro_noise");
    }
    // The same surfaces under the garden's own sky: its light, its air and its sun come from GardenSky, every moment anew.
    // The light that comes from everywhere: blue from above, warm and green back from the lawn, a little more on the sun's side.
    private const string Around="vec3 around(vec3 n) { return garden_soft*(mix(vec3(.78,.74,.56),vec3(1.02,1.05,1.12),n.y*.5+.5)+vec3(.24,.21,.15)*clamp(dot(n,garden_sun_way)*.6+.4,0.0,1.0)); }\n";
    internal static string Live(string code)=>code
        .Replace("uniform vec3 haze=vec3(.62,.72,.78);","global uniform vec3 garden_haze; global uniform vec3 garden_soft;\n#define haze garden_haze\n")
        .Replace("uniform vec3 haze_sun=vec3(1.0,.86,.66);","global uniform vec3 garden_haze_sun;\n#define haze_sun garden_haze_sun\n")
        .Replace("uniform float air=.0016;","global uniform float garden_air;\n#define air garden_air\n")
        .Replace("uniform vec3 sun_way=vec3(0.0,1.0,0.0);","global uniform vec3 garden_sun_way;\n#define sun_way garden_sun_way\n"+Around)
        .Replace("world.y<water_y-.015","world.y<-.01").Replace("vec3(1.75,1.52,1.05)","vec3(.80,.88,.62)").Replace("vec3(1.10,1.16,1.0)","vec3(.66,.80,.56)")
        .Replace("soft_light=pow(","soft_light=around(normalize(mat3(MODEL_MATRIX)*NORMAL))*pow(").Replace("BACKLIGHT=trunk ? vec3(0.0) : c*.55","BACKLIGHT=trunk ? vec3(0.0) : c*.18")
        .Replace("            if(LIGHT_IS_DIRECTIONAL) reach=min(reach,mix(1.0,smoothstep(.25,.75,sunlit),smoothstep(48.0,66.0,eye_far)));\n","")
        .Replace("float salt=smoothstep(.16,.0,abs(over-1.55-edge*.6))*.28","float salt=0.0");
    internal static Shader LiveShade(string name,string code)=>Shade("garden-"+name,Live(code));
    private static Shader Shade(string name,string code)=>shaders.TryGetValue(name,out var known) ? known : shaders[name]=new Shader{Code=code};

    // The air: thicker low over the land and the water, golden towards the sun.
    internal const string Air="""
        uniform vec3 haze=vec3(.62,.72,.78);
        uniform vec3 haze_sun=vec3(1.0,.86,.66);
        uniform float air=.0016;
        uniform vec3 sun_way=vec3(0.0,1.0,0.0);
        vec4 through_air(vec3 at,vec3 eye) {
            vec3 ray=at-eye; float far=length(ray);
            float low=exp(-max(0.0,mix(eye.y,at.y,.65)+6.0)*.011);
            float thick=1.0-exp(-pow(far*air,1.25)*(.35+.65*low));
            float toward=pow(max(0.0,dot(ray/max(far,.01),sun_way)),5.0);
            return vec4(mix(haze,haze_sun,toward*.65),thick);
        }
        """;
    internal const string Head="""
        shader_type spatial;
        render_mode ambient_light_disabled, specular_schlick_ggx;
        uniform float water_y=-1000.0;
        varying vec3 world; varying vec3 up_n; varying vec3 soft_light; varying vec4 data; varying float sunlit; varying float eye_far;
        """+Air;
    internal const string Body="""
        void light() {
            float reach=ATTENUATION;
            if(LIGHT_IS_DIRECTIONAL) reach=min(reach,mix(1.0,smoothstep(.25,.75,sunlit),smoothstep(48.0,66.0,eye_far)));
            float l=clamp(dot(NORMAL,LIGHT),0.0,1.0);
            DIFFUSE_LIGHT+=LIGHT_COLOR*reach*l/PI;
            vec3 h=normalize(LIGHT+VIEW); float nh=max(dot(NORMAL,h),0.0),a=max(ROUGHNESS*ROUGHNESS,.02),a2=a*a,d=nh*nh*(a2-1.0)+1.0;
            SPECULAR_LIGHT+=LIGHT_COLOR*reach*l*min(a2/(PI*d*d),12.0)*.045*SPECULAR_AMOUNT/PI;
        }
        """;
    private const string Mirror="        if(world.y<water_y-.015 && (CAMERA_VISIBLE_LAYERS & 2u)==0u) discard;\n";
    internal const string Triplanar="""
        uniform sampler2D tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D nrm : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D moss_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D macro : filter_linear_mipmap, repeat_enable;
        uniform vec3 tint=vec3(1.0); uniform vec3 flat_color=vec3(.1,.35,.34); uniform float flat_share=0.0;
        uniform float size=2.6; uniform float rough=.9; uniform float bump=1.0; uniform float mossy=1.0; uniform float wets=1.0; uniform float shine=.5;
        vec4 three(sampler2D t,vec3 p,vec3 w) { return texture(t,p.zy)*w.x+texture(t,p.xz)*w.y+texture(t,p.xy)*w.z; }
        vec3 tilt(vec3 p,vec3 w,vec3 n) {
            vec3 a=texture(nrm,p.zy).xyz*2.0-1.0,b=texture(nrm,p.xz).xyz*2.0-1.0,c=texture(nrm,p.xy).xyz*2.0-1.0;
            return normalize(n+(vec3(0.0,a.y,a.x)*w.x+vec3(b.x,0.0,-b.y)*w.y+vec3(c.x,c.y,0.0)*w.z)*bump);
        }
        """;
    private const string Surface=Head+Triplanar+"""
        void vertex() { world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; up_n=normalize(mat3(MODEL_MATRIX)*NORMAL); soft_light=pow(COLOR.rgb*COLOR.rgb*4.0,vec3(.74)); sunlit=COLOR.a; data=vec4(UV,UV2); eye_far=distance(world,CAMERA_POSITION_WORLD); }
        void fragment() {
        """+Mirror+"""
            vec3 n=normalize(up_n); vec3 w=pow(abs(n),vec3(5.0)); w/=w.x+w.y+w.z;
            float own=floor(data.x*63.0); vec3 p=world/size+vec3(fract(own*.37),fract(own*.71),fract(own*.53));
            vec4 t=three(tex,p,w); vec3 nn=tilt(p,w,n);
            vec4 wide=texture(macro,world.xz/11.0+world.y*.05),thin=texture(macro,vec2(world.x+world.z,world.y*.22)/1.7);
            vec3 albedo=mix(t.rgb*tint,flat_color*(.55+.9*t.a),flat_share)*mix(.72,1.24,data.x)*mix(vec3(.92,.98,1.06),vec3(1.08,1.0,.90),data.y);
            float r=rough-.10*t.a;
            if(wets>0.0) {
                float over=world.y-water_y,edge=(wide.r-.5)*.5+(thin.g-.5)*.35;
                albedo*=mix(vec3(1.0),vec3(.60,.58,.52),smoothstep(.52,.78,thin.r)*.55*(1.0-abs(n.y))*wets);
                float salt=smoothstep(.16,.0,abs(over-1.55-edge*.6))*.28,green=smoothstep(1.5,.25,over+edge)*.55;
                albedo=mix(albedo,vec3(.80,.77,.68)*(.7+.5*t.a),salt*(1.0-abs(n.y)*.7)*wets);
                albedo=mix(albedo,albedo*vec3(.52,.62,.40),green*wets);
                float damp=smoothstep(.55,.05,over+edge*.5)*wets;
                albedo*=mix(1.0,.50,damp); r=mix(r,.20,damp*.85); nn=normalize(mix(nn,n,damp*.45));
            }
            vec4 m=three(moss_tex,world/1.15,w);
            float cover=smoothstep(.46,.68,data.z*(.80+.38*n.y)+(m.a-.5)*.34+(wide.g-.5)*.75+(thin.b-.5)*.25-(1.0-t.a)*.14)*mossy;
            albedo=mix(albedo,m.rgb*mix(vec3(1.10,1.16,1.0),vec3(1.75,1.52,1.05),wide.b),cover); r=mix(r,.97,cover); nn=normalize(mix(nn,n+(m.a-.5)*.5,cover*.6));
            NORMAL=normalize((VIEW_MATRIX*vec4(nn,0.0)).xyz);
            float side=clamp(.86+dot(nn-n,vec3(.25,.9,.2))*.9,.45,1.35);
            float graze=pow(1.0-clamp(dot(NORMAL,VIEW),0.0,1.0),4.0)*(1.0-r);
            ALBEDO=albedo; ROUGHNESS=r; SPECULAR=shine; METALLIC=0.0;
            EMISSION=albedo*soft_light*side+soft_light*graze*.55;
            FOG=through_air(world,CAMERA_POSITION_WORLD);
        }
        """+Body;
    private const string Ground=Head+Triplanar+"""
        uniform sampler2D meadow : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D meadow_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D earth : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D earth_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D sand : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform float sea_y=-1000.0;
        void vertex() { world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; up_n=normalize(mat3(MODEL_MATRIX)*NORMAL); soft_light=pow(COLOR.rgb*COLOR.rgb*4.0,vec3(.74)); sunlit=COLOR.a; data=vec4(UV,UV2); eye_far=distance(world,CAMERA_POSITION_WORLD); }
        void fragment() {
        """+Mirror+"""
            vec3 n=normalize(up_n); vec3 w=pow(abs(n),vec3(4.0)); w/=w.x+w.y+w.z; vec2 p=world.xz;
            vec4 wide=texture(macro,p/47.0),near=texture(macro,p/9.0),fine=texture(macro,p/1.3);
            vec4 g=texture(meadow,p/3.1),g2=texture(meadow,p.yx/5.3+.37); g=mix(g,g2,smoothstep(.35,.65,near.g));
            float far=length(VERTEX);
            vec3 grass=mix(g.rgb,vec3(.155,.185,.055),smoothstep(10.0,70.0,far)*.55)*mix(vec3(.86,1.0,.80),vec3(1.14,1.10,.84),smoothstep(.3,.75,wide.r*.6+data.y*.5))*(.86+.3*near.b);
            vec4 e=texture(earth,p/2.3); vec3 dirt=e.rgb*(.86+.22*near.r);
            vec3 c=world/4.6; vec4 k=three(tex,c,w); vec4 k2=three(tex,c*.27+.4,w); vec3 rock=mix(k.rgb,k2.rgb,.42)*tint*(.80+.35*k2.a);
            vec3 beach=texture(sand,p/2.0).rgb*vec3(.90,.88,.84);
            float path=smoothstep(.34,.62,data.x+(e.a-g.a)*.28+(fine.b-.5)*.22),stone=smoothstep(.36,.60,data.z+(k.a-.5)*.35+(fine.r-.5)*.12),shore=smoothstep(.35,.65,data.w+(fine.g-.5)*.30);
            vec3 albedo=mix(mix(mix(grass,dirt,path),beach,shore),rock,stone);
            vec3 tg=texture(meadow_n,p/3.1).xyz*2.0-1.0,te=texture(earth_n,p/2.3).xyz*2.0-1.0; vec2 flatn=mix(tg.xy*.8,te.xy,path)*(1.0-shore);
            vec3 soil=normalize(n+vec3(flatn.x,0.0,-flatn.y)*.8); vec3 nn=normalize(mix(soil,tilt(c,w,n),stone));
            float damp=smoothstep(1.1,.15,world.y-sea_y)+smoothstep(.45,.0,world.y-water_y); damp=clamp(damp,0.0,1.0); albedo*=mix(1.0,.52,damp);
            NORMAL=normalize((VIEW_MATRIX*vec4(nn,0.0)).xyz); ALBEDO=albedo; ROUGHNESS=mix(.95,.35,damp); SPECULAR=.35;
            EMISSION=albedo*soft_light*clamp(.9+dot(nn-n,vec3(.2,.9,.2))*.8,.5,1.3);
            FOG=through_air(world,CAMERA_POSITION_WORLD);
        }
        """+Body;
    private const string Paint=Head+"""
        uniform float rough=.5; uniform float shine=.5; uniform float lamps=1.6;
        void vertex() { world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; up_n=normalize(mat3(MODEL_MATRIX)*NORMAL); soft_light=pow(COLOR.rgb*COLOR.rgb*4.0,vec3(.74)); sunlit=COLOR.a; data=vec4(UV,UV2); eye_far=distance(world,CAMERA_POSITION_WORLD); }
        void fragment() {
            vec3 albedo=data.rgb*data.rgb;
            float dust=smoothstep(.2,1.0,up_n.y)*.10; albedo=mix(albedo,vec3(.36,.33,.27),dust);
            ALBEDO=albedo; ROUGHNESS=rough; SPECULAR=shine;
            float graze=pow(1.0-clamp(dot(NORMAL,VIEW),0.0,1.0),4.0)*(1.0-rough);
            EMISSION=albedo*soft_light+soft_light*graze*.5+albedo*data.a*lamps;
            FOG=through_air(world,CAMERA_POSITION_WORLD);
        }
        """+Body;
    private const string Far=Head+"""
        uniform sampler2D tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D macro : filter_linear_mipmap, repeat_enable;
        void vertex() { world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; up_n=normalize(mat3(MODEL_MATRIX)*NORMAL); soft_light=pow(COLOR.rgb*COLOR.rgb*4.0,vec3(.74)); sunlit=COLOR.a; data=vec4(UV,UV2); eye_far=distance(world,CAMERA_POSITION_WORLD); }
        void fragment() {
            vec3 n=normalize(up_n); vec3 w=pow(abs(n),vec3(4.0)); w/=w.x+w.y+w.z; vec3 p=world/64.0;
            vec4 t=texture(tex,p.zy)*w.x+texture(tex,p.xz)*w.y+texture(tex,p.xy)*w.z; vec4 m=texture(macro,world.xz/170.0);
            float green=smoothstep(.50,.80,n.y+(m.r-.5)*.5+(t.a-.5)*.3)*(1.0-data.w);
            vec3 albedo=mix(t.rgb*mix(vec3(.9,.92,1.0),vec3(1.06,1.0,.9),data.y),vec3(.15,.19,.07)*(.7+.7*m.g),green); albedo=mix(albedo,vec3(.72,.76,.80),data.z*smoothstep(.35,.75,n.y+t.a*.3));
            ALBEDO=albedo; ROUGHNESS=.95; SPECULAR=.1; EMISSION=albedo*vec3(.40,.48,.56);
            FOG=through_air(world,CAMERA_POSITION_WORLD);
        }
        """+Body;
    private const string Sea="""
        shader_type spatial;
        render_mode ambient_light_disabled, cull_disabled;
        uniform sampler2D wave_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D foam_tex : filter_linear_mipmap, repeat_enable;
        uniform vec3 sky_low=vec3(.66,.80,.88); uniform vec3 sky_high=vec3(.22,.46,.72); uniform float bright=1.0; uniform float calm=1.0;
        varying vec3 world; varying float deep;
        """+Air+"""
        void vertex() { world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; deep=UV.x*8.0; VERTEX.y+=(sin(world.x*.21+TIME*.8)+sin(world.z*.16-TIME*.6+world.x*.07))*.055*smoothstep(.2,2.0,deep); }
        void fragment() {
            vec2 p=world.xz; float far=length(VERTEX),soft=1.0/(1.0+far*.012);
            vec3 a=texture(wave_n,p/3.4+TIME*vec2(.020,.012)).xyz*2.0-1.0,b=texture(wave_n,p/9.0-TIME*vec2(.011,-.017)).xyz*2.0-1.0,c=texture(wave_n,p/37.0+TIME*vec2(-.006,.008)).xyz*2.0-1.0;
            vec2 s=(a.xy*.20*soft+b.xy*.26*soft+c.xy*.24)*calm*1.5; vec3 n=normalize(vec3(s.x,1.0,-s.y));
            vec3 v=normalize(CAMERA_POSITION_WORLD-world); float fres=.02+.98*pow(1.0-clamp(dot(n,v),0.0,1.0),5.0);
            vec3 r=reflect(-v,n); vec3 sky=mix(sky_low,sky_high,smoothstep(0.0,.55,r.y))*1.15;
            float d=clamp(deep,0.0,8.0); vec3 body=mix(mix(vec3(.30,.47,.40),vec3(.055,.27,.30),smoothstep(.1,2.2,d)),vec3(.018,.105,.165),smoothstep(1.6,7.5,d));
            vec3 col=mix(body,sky,fres);
            float glint=pow(max(0.0,dot(r,sun_way)),420.0)*6.0+pow(max(0.0,dot(r,sun_way)),60.0)*.35; col+=vec3(1.0,.88,.68)*glint;
            float beat=.5+.5*sin(d*5.0-TIME*.9+texture(foam_tex,p/21.0).a*5.0),lace=texture(foam_tex,p/3.6+s*.2).a*.6+texture(foam_tex,p/1.5-s*.3).a*.5;
            float foam=clamp(smoothstep(.62,.06,d)*(.35+.65*beat)*smoothstep(.22,.75,lace)+smoothstep(.95,1.0,beat)*smoothstep(1.5,.5,d)*lace*.7,0.0,1.0);
            col=mix(col,vec3(.90,.93,.92),foam*.85);
            vec4 f=through_air(world,CAMERA_POSITION_WORLD); ALBEDO=vec3(0.0); ROUGHNESS=1.0; SPECULAR=0.0; EMISSION=mix(col*bright,f.rgb,f.a);
            ALPHA=clamp(smoothstep(.0,.10,d)*mix(.62,1.0,smoothstep(.1,1.3,d))+foam,0.0,1.0); FOG=vec4(0.0);
        }
        """;
    // Water that nobody has stirred for a very long time: it gives back the hall above it, and close by one sees the floor.
    private const string Still="""
        shader_type spatial;
        render_mode unshaded, cull_disabled, shadows_disabled;
        uniform sampler2D mirror : source_color, filter_linear, repeat_disable;
        uniform sampler2D seen : hint_screen_texture, filter_linear, repeat_disable;
        uniform sampler2D dist : hint_depth_texture, filter_nearest, repeat_disable;
        uniform sampler2D wave_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D macro : filter_linear_mipmap, repeat_enable;
        uniform float mirror_gain=2.0; uniform float has_mirror=1.0; uniform vec3 murk=vec3(.030,.070,.062); uniform vec3 clear=vec3(.62,.30,.34); uniform vec3 plain=vec3(.35,.42,.44);
        varying vec3 world;
        void vertex() { world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; }
        void fragment() {
            vec2 p=world.xz; vec2 a=texture(wave_n,p/2.7+TIME*vec2(.010,.006)).xy*2.0-1.0,b=texture(wave_n,p/7.3-TIME*vec2(.005,-.008)).xy*2.0-1.0;
            float calm=.35+.9*smoothstep(.35,.75,texture(macro,p/23.0+TIME*.002).r); vec2 s=(a*.5+b)*calm;
            vec4 q=INV_PROJECTION_MATRIX*vec4(SCREEN_UV*2.0-1.0,texture(dist,SCREEN_UV).r*2.0-1.0,1.0); float thick=clamp(length(q.xyz/q.w)-length(VERTEX),0.0,40.0);
            vec2 uv=SCREEN_UV+s*.010*min(thick,1.0); vec4 q2=INV_PROJECTION_MATRIX*vec4(uv*2.0-1.0,texture(dist,uv).r*2.0-1.0,1.0); float t2=length(q2.xyz/q2.w)-length(VERTEX); if(t2<0.0) { uv=SCREEN_UV; t2=thick; } t2=clamp(t2,0.0,40.0);
            vec3 keep=exp(-t2*clear*.95); vec3 below=texture(seen,uv).rgb*keep+murk*(1.0-keep);
            vec3 n=normalize(vec3(s.x*.045,1.0,-s.y*.045)); vec3 v=normalize(CAMERA_POSITION_WORLD-world); float fres=.045+.955*pow(1.0-clamp(dot(n,v),0.0,1.0),4.2);
            vec2 m=vec2(SCREEN_UV.x,1.0-SCREEN_UV.y)+vec2(s.x,-s.y*1.6)*.0085; vec3 back=mix(plain,texture(mirror,clamp(m,vec2(.002),vec2(.998))).rgb*mirror_gain,has_mirror);
            vec3 col=mix(below,back,clamp(fres*1.12,0.0,.96)); col=mix(texture(seen,SCREEN_UV).rgb,col,smoothstep(.0,.035,thick));
            if(!FRONT_FACING) col=texture(seen,SCREEN_UV+s*.02).rgb*vec3(.55,.80,.78);
            ALBEDO=col; FOG=vec4(0.0);
        }
        """;
    internal const string Leaves="""
        shader_type spatial;
        render_mode cull_disabled, ambient_light_disabled;
        global uniform vec4 wind_flow; global uniform vec4 wind_gust;
        uniform vec3 tint : source_color; uniform vec3 tint2 : source_color; uniform float supple=1.0; uniform float tall=.6; uniform float glow=0.0; uniform float fade_far=1000.0; uniform bool trunk=false;
        varying vec3 world; varying vec3 soft_light; varying float hue; varying float rise;
        """+Air+"""
        void vertex() {
            world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; soft_light=pow(max(INSTANCE_CUSTOM.rgb,vec3(0.0)),vec3(.74)); hue=INSTANCE_CUSTOM.a;
            rise=clamp(VERTEX.y/tall,0.0,1.0);
            float hi=max(0.0,world.y-MODEL_MATRIX[3].y),near=1.0-smoothstep(fade_far*.72,fade_far,distance(CAMERA_POSITION_WORLD,MODEL_MATRIX[3].xyz));
            VERTEX*=mix(1.0,near,step(fade_far,900.0));
            float along=dot(world.xz,wind_flow.xy),roll=.5+.5*sin(TIME*1.15-along*.42+sin(dot(world.xz,vec2(-wind_flow.y,wind_flow.x))*.3)*1.3),breeze=(.22+wind_flow.z*.6+wind_gust.y*.3)*supple;
            float bend=breeze*(.25+.75*roll)*.26*(1.0-exp(-hi*1.4)),shake=breeze*.030*sin(TIME*3.4+world.x*3.1+world.z*2.3+world.y*1.9)*min(hi,1.0);
            vec3 push=vec3(.8*(bend+shake),-bend*.20*min(hi,1.0),.6*(bend+shake)); VERTEX+=(push*mat3(MODEL_MATRIX))/max(dot(MODEL_MATRIX[0].xyz,MODEL_MATRIX[0].xyz),.0001);
        }
        void fragment() {
            float eye=length(VERTEX); if(eye<1.9 && fract(52.98*fract(dot(floor(FRAGCOORD.xy),vec2(.0671,.00584))))>smoothstep(.7,1.9,eye)) discard;
            vec3 c=mix(tint,tint2,clamp(hue*.75+rise*.35,0.0,1.0))*COLOR.rgb*(trunk ? 1.0 : mix(.42,1.16,rise));
            if(!FRONT_FACING) NORMAL=-NORMAL;
            vec3 up=(VIEW_MATRIX*vec4(0.0,1.0,0.0,0.0)).xyz; if(!trunk) NORMAL=normalize(mix(NORMAL,up,.45));
            ALBEDO=c; ROUGHNESS=.82; SPECULAR=.22; EMISSION=c*soft_light*(trunk ? .8 : mix(.55,1.12,rise))+c*glow; BACKLIGHT=trunk ? vec3(0.0) : c*.55;
            FOG=through_air(world,CAMERA_POSITION_WORLD);
        }
        """;
    private const string Beam="""
        shader_type spatial;
        render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
        uniform sampler2D dist : hint_depth_texture, filter_nearest, repeat_disable;
        uniform sampler2D macro : filter_linear_mipmap, repeat_enable;
        uniform vec3 tone=vec3(1.0,.90,.68); uniform float strength=.10; uniform float flip=0.0;
        varying vec3 world; varying vec3 side;
        void vertex() { world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; side=normalize(mat3(MODEL_MATRIX)*NORMAL); }
        void fragment() {
            vec3 v=normalize(CAMERA_POSITION_WORLD-world); float face=pow(abs(dot(v,side)),1.5);
            float x=abs(UV.x*2.0-1.0),s=texture(macro,vec2(UV.x*.55+flip*.37,UV.y*.06+TIME*.004)).r*.7+texture(macro,vec2(UV.x*1.9+flip*.61,UV.y*.10-TIME*.006)).g*.5;
            vec4 q=INV_PROJECTION_MATRIX*vec4(SCREEN_UV*2.0-1.0,texture(dist,SCREEN_UV).r*2.0-1.0,1.0); float gap=length(q.xyz/q.w)-length(VERTEX);
            float a=smoothstep(1.0,.15,x)*smoothstep(.28,.85,s)*smoothstep(0.0,.06,UV.y)*mix(1.0,.35,UV.y)*face*smoothstep(0.0,1.6,gap)*smoothstep(.6,4.0,length(VERTEX));
            ALBEDO=tone*a*strength; FOG=vec4(0.0);
        }
        """;

    internal static ShaderMaterial Make(string kind,ArrivalPlace place)
    {
        ShaderMaterial Of(string name,string code,params (string Name,Variant Value)[] more)
        {
            var made=new ShaderMaterial{Shader=place.Living ? LiveShade(name,code) : Shade(name,code)};
            made.SetShaderParameter("macro",GardenTextureLibrary.Get("macro_noise"));if(!place.Living){made.SetShaderParameter("sun_way",place.Sun);made.SetShaderParameter("air",place.Air);made.SetShaderParameter("haze",place.Haze);}made.SetShaderParameter("water_y",place.WetLine);
            foreach(var (key,value) in more)made.SetShaderParameter(key,value);return made;
        }
        ShaderMaterial Stone(string picture,float size,params (string Name,Variant Value)[] more)
        {
            var made=Of("surface",Surface,("tex",Picture(picture)),("nrm",Picture(picture+"_n")),("moss_tex",Picture("moss")),("size",size));
            foreach(var (key,value) in more)made.SetShaderParameter(key,value);return made;
        }
        if(kind.StartsWith("paint"))return Of("paint",Paint,("rough",kind.Contains("metal") ? .34f : kind.Contains("gloss") ? .24f : .62f),("shine",kind.Contains("metal") ? 1f : .5f));
        return kind switch
        {
            "stone"=>Stone("ancient",2.7f,("tint",place.Name=="forgotten-hillside" ? new Vector3(.98f,.97f,.95f) : place.Living ? new Vector3(1.12f,1.09f,1.02f) : new Vector3(1.38f,1.33f,1.24f))),"rock"=>place.Living ? Stone("cliff",3.9f,("tint",new Vector3(1.04f,1.00f,.93f))) : Stone("cliff",3.4f),
            "gravel"=>Stone("gravel",1.5f,("mossy",.8f),("bump",1.3f)),"bed"=>Stone("gravel",2.1f,("tint",new Vector3(.72f,.74f,.62f)),("mossy",1f)),
            "wood"=>Stone("earth",.9f,("tint",new Vector3(.52f,.47f,.42f)),("wets",.6f)),"iron"=>Stone("rust",1.1f,("rough",.62f),("mossy",0f),("shine",.9f)),
            "inlay"=>Stone("ancient",1.9f,("flat_color",new Vector3(.055f,.30f,.30f)),("flat_share",.90f),("rough",.34f),("bump",.35f),("mossy",.6f),("shine",1f)),
            "gold"=>Stone("ancient",1.9f,("flat_color",new Vector3(.62f,.40f,.13f)),("flat_share",.88f),("rough",.36f),("bump",.35f),("mossy",.5f),("shine",1.4f)),
            "ground" or "isle"=>Of("ground",Ground,("tex",Picture("cliff")),("nrm",Picture("cliff_n")),("meadow",Picture("meadow")),("meadow_n",Picture("meadow_n")),("earth",Picture("earth")),("earth_n",Picture("earth_n")),("sand",GardenTextureLibrary.Get("sand_albedo")),("sea_y",place.Sea)),
            "far"=>Of("far",Far,("tex",Picture("cliff"))),
            "sea"=>Of("sea",Sea,("wave_n",GardenTextureLibrary.Get("water_normal")),("foam_tex",GardenTextureLibrary.Get("foam")),("bright",1.15f)),
            "still"=>Of("still",Still,("wave_n",GardenTextureLibrary.Get("water_normal"))),
            "beam"=>Of("beam",Beam),
            _=>Stone("ancient",2.7f)
        };
    }
    // Cut stone that the game itself puts together (gate, balcony, bed): its corners were never baked.
    private static ShaderMaterial? masonry;
    internal static ShaderMaterial Masonry(ArrivalPlace place)
    {
        if(masonry!=null)return masonry;masonry=new ShaderMaterial{Shader=LiveShade("masonry",Surface.Replace("soft_light=pow(COLOR.rgb*COLOR.rgb*4.0,vec3(.74)); sunlit=COLOR.a; data=vec4(UV,UV2);","soft_light=pow(vec3(.62+.20*up_n.y),vec3(1.0)); sunlit=1.0; data=vec4(.5+(COLOR.g-.9)*.35,.5,.30,0.0);"))};
        foreach(var (key,value) in new (string,Variant)[]{("macro",GardenTextureLibrary.Get("macro_noise")),("tex",Picture("ancient")),("nrm",Picture("ancient_n")),("moss_tex",Picture("moss")),("size",1.9f),("tint",new Vector3(1.04f,1.0f,.92f)),("water_y",place.WetLine)})masonry.SetShaderParameter(key,value);return masonry;
    }
    internal static ShaderMaterial Leaf(ArrivalPlace place,Color tint,Color tint2,float supple=1,float tall=.6f,float glow=0,float far=1000,bool trunk=false)
    {
        var made=new ShaderMaterial{Shader=place.Living ? LiveShade("leaves",Leaves) : Shade("leaves",Leaves)};
        made.SetShaderParameter("tint",tint);made.SetShaderParameter("tint2",tint2);made.SetShaderParameter("supple",supple);made.SetShaderParameter("tall",tall);made.SetShaderParameter("glow",glow);made.SetShaderParameter("fade_far",far);made.SetShaderParameter("trunk",trunk);
        if(!place.Living){made.SetShaderParameter("sun_way",place.Sun);made.SetShaderParameter("air",place.Air);made.SetShaderParameter("haze",place.Haze);}return made;
    }
}
