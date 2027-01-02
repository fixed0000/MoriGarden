using System;
using Godot;

namespace Mori;

// Ground, turf, pond and distance of Mori Garden. They share the light and the air of ArrivalShaders.Live.
internal static class GardenShaders
{
    private const string MapCode="""
        uniform sampler2D garden_map : filter_linear, repeat_disable;
        vec4 mapped(vec2 p) { return textureLod(garden_map,(p-vec2(-56.0,-34.5))/vec2(134.0,82.5),0.0); }
        """;
    private static readonly string GroundCode=ArrivalShaders.Head+MapCode+"""
        uniform sampler2D meadow : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D meadow_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D earth : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D earth_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D gravel : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D gravel_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D sand : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D macro : filter_linear_mipmap, repeat_enable;
        void vertex() { world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; up_n=vec3(0.0,1.0,0.0); soft_light=pow(vec3(1.0),vec3(1.0)); sunlit=1.0; data=vec4(0.0); eye_far=0.0; }
        void fragment() {
        """+MountainInterior.VoidDiscard+"""

            vec2 p=world.xz; vec4 here=mapped(p); float far=length(VERTEX);
            vec4 wide=texture(macro,p/47.0),near=texture(macro,p/9.0),fine=texture(macro,p/1.3);
            vec4 g=texture(meadow,p/3.1),g2=texture(meadow,p.yx/5.3+.37); g=mix(g,g2,smoothstep(.35,.65,near.g));
            vec3 grass=mix(g.rgb,vec3(.098,.165,.036),.35+.35*smoothstep(8.0,50.0,far))*mix(vec3(.74,1.02,.76),vec3(1.02,1.08,.78),smoothstep(.3,.75,wide.r))*(.84+.32*near.b);
            vec4 e=texture(earth,p/2.3),v=texture(gravel,p/1.7); vec3 dirt=mix(e.rgb*vec3(.92,.86,.78),v.rgb*vec3(.84,.81,.75),smoothstep(.45,.75,near.r+(fine.b-.5)*.5)*.65)*(.80+.34*near.r); dirt=mix(dirt,grass*1.15,smoothstep(.60,.80,g.a*.5+fine.r*.5)*(1.0-smoothstep(.55,1.0,here.r))*.8);
            vec3 beach=texture(sand,p/2.0).rgb*vec3(.74,.70,.62)*(.84+.25*near.g);
            beach=mix(beach,v.rgb*1.1,smoothstep(.50,.72,fine.r*.6+near.b*.4)*.55);
            float way=smoothstep(.30,.72,here.r+(e.a-g.a)*.40+(fine.b-.5)*.42+(near.g-.5)*.25),shore=smoothstep(.36,.62,here.g+(fine.g-.5)*.34);
            vec3 c=mix(mix(grass,dirt,way),beach,shore);
            vec3 tg=texture(meadow_n,p/3.1).xyz*2.0-1.0,te=texture(earth_n,p/2.3).xyz*2.0-1.0,tv=texture(gravel_n,p/1.7).xyz*2.0-1.0;
            vec2 f=mix(tg.xy*.9,te.xy*1.1+tv.xy*.35,way); f=mix(f,tv.xy*.35,shore);
            float d=distance(p,vec2(-10.0,-10.0)),damp=1.0-smoothstep(11.55,12.15,d+(fine.r-.5)*.5); c*=mix(1.0,.55,damp);
            vec3 nn=normalize(vec3(f.x*.8,1.0,-f.y*.8)); NORMAL=normalize((VIEW_MATRIX*vec4(nn,0.0)).xyz);
            float light=here.a*1.1; vec3 glow=soft_light*pow(light,.74); ALBEDO=c; ROUGHNESS=mix(.95,.38,damp); SPECULAR=.35;
            EMISSION=c*glow*clamp(.92+(nn.x*.25+nn.z*.2)*.9,.5,1.3);
            FOG=through_air(world,CAMERA_POSITION_WORLD);
        }
        """+ArrivalShaders.Body;
    private const string BedCode=ArrivalShaders.Head+MapCode+"""
        uniform sampler2D gravel : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D gravel_n : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D sand : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D macro : filter_linear_mipmap, repeat_enable;
        void vertex() { world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; up_n=vec3(0.0,1.0,0.0); soft_light=pow(vec3(1.0),vec3(1.0)); sunlit=1.0; data=vec4(0.0); eye_far=0.0; }
        void fragment() {
            vec2 p=world.xz; vec4 near=texture(macro,p/7.0),fine=texture(macro,p/1.4); float depth=clamp(-world.y/.30,0.0,1.0);
            vec3 v=mix(texture(gravel,p/1.9).rgb,texture(gravel,p.yx/3.1+.3).rgb,.4),s=texture(sand,p/2.0).rgb*vec3(.80,.77,.68);
            vec3 c=mix(s,v*vec3(.95,.98,.86),smoothstep(.35,.62,near.r*.6+fine.g*.4)); c=mix(c,vec3(.10,.145,.06)*(.6+near.b),smoothstep(.50,.78,near.g+(fine.b-.5)*.4)*.55*depth);
            c*=mix(vec3(.72,.70,.64),vec3(.48,.66,.64),depth);
            float a=texture(macro,p/1.15+vec2(TIME*.020,TIME*.012)).b,b=texture(macro,p/.95-vec2(TIME*.015,-TIME*.018)).b;
            float ripple=(1.0-smoothstep(0.0,.07,abs(a-b)))*smoothstep(.10,.45,depth);
            vec3 t=texture(gravel_n,p/1.9).xyz*2.0-1.0; NORMAL=normalize((VIEW_MATRIX*vec4(normalize(vec3(t.x*.6,1.0,-t.y*.6)),0.0)).xyz);
            ALBEDO=c*(1.0+ripple*1.6); ROUGHNESS=.8; SPECULAR=.25; EMISSION=c*soft_light*pow(mapped(p).a*1.1,.74)*(1.0+ripple*.25);
            FOG=through_air(world,CAMERA_POSITION_WORLD);
        }
        """+ArrivalShaders.Body;
    private const string GrassCode="""
        shader_type spatial;
        render_mode cull_disabled, ambient_light_disabled, shadows_disabled_placeholder;
        global uniform vec4 wind_flow; global uniform vec4 wind_gust;
        uniform float reach=14.0; uniform float inner=0.0; uniform float cell=1.0; uniform vec4 feet[12];
        uniform sampler2D macro : filter_linear_mipmap, repeat_enable;
        varying vec3 world; varying vec3 soft_light; varying vec3 tone; varying float rise;
        """+ArrivalShaders.Air+MapCode+"""
        float chance(vec2 a) { vec3 q=fract(vec3(a.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
        void vertex() {
            vec2 tile=MODEL_MATRIX[3].xz; float turn=floor(chance(tile)*4.0)*1.5707963; mat2 R=mat2(vec2(cos(turn),sin(turn)),vec2(-sin(turn),cos(turn)));
            vec2 root=tile+R*UV2; vec2 off=R*(VERTEX.xz-UV2); vec4 here=mapped(root); float tall=here.b*.5,a=chance(root*13.7),far=distance(root,CAMERA_POSITION_WORLD.xz);
            vec4 wide=textureLod(macro,root/47.0,0.0),near=textureLod(macro,root/9.0,0.0);
            float here_grows=smoothstep(.02,.055,tall)*step(a*.25,tall*3.0)*(1.0-smoothstep(reach*.72,reach,far+a*3.0))*smoothstep(inner-3.0,inner,far+a*2.0-1.0+.001);
            if(inner<.5) here_grows=smoothstep(.02,.055,tall)*(1.0-smoothstep(reach*.72,reach,far+a*3.0));
            float h=(tall*(.52+.56*a)+.016)*(.75+.5*near.b)*here_grows; rise=VERTEX.y; off*=step(.001,here_grows);
            vec3 at=vec3(root.x+off.x*(.55+here_grows*.45),VERTEX.y*h,root.y+off.y*(.55+here_grows*.45));
            at.xz+=off*VERTEX.y*h*3.0;
            float along=dot(root,wind_flow.xy),roll=.5+.5*sin(TIME*1.25-along*.42+sin(dot(root,vec2(-wind_flow.y,wind_flow.x))*.3)*1.3),breeze=.22+wind_flow.z*.6+wind_gust.y*.3;
            float bend=breeze*(.3+.7*roll)*rise*rise*h*.9; at.xz+=wind_flow.xy*bend+vec2(sin(TIME*3.1+a*40.0),cos(TIME*2.7+a*31.0))*.012*rise*breeze; at.y-=bend*.35;
            for(int i=0;i<12;i++) { vec3 f=feet[i].xyz; if(abs(f.y)>.45) continue; vec2 away=root-f.xz; float q=1.0-smoothstep(feet[i].w*.35,feet[i].w,length(away)); at.xz+=normalize(away+.001)*q*h*rise*.9; at.y*=1.0-.72*q; }
            world=at; VERTEX=(inverse(MODEL_MATRIX)*vec4(at,1.0)).xyz;
            soft_light=pow(vec3(here.a*1.1),vec3(.74));
            vec3 low=vec3(.078,.122,.036),high=mix(vec3(.112,.178,.058),vec3(.150,.200,.070),smoothstep(.3,.75,wide.r)); high=mix(high,vec3(.24,.24,.11),step(.96,a)*.35);
            tone=mix(low,high*(.90+.20*fract(a*7.0)),.35+.65*rise)*(.88+.24*near.b);
            NORMAL=normalize(vec3(off.x*6.0,1.0,off.y*6.0)+vec3(a-.5,0.0,fract(a*9.0)-.5)*.35);
        }
        void fragment() {
            vec3 up=(VIEW_MATRIX*vec4(0.0,1.0,0.0,0.0)).xyz; NORMAL=normalize(mix(FRONT_FACING ? NORMAL : NORMAL,up,.80));
            ALBEDO=tone; ROUGHNESS=.95; SPECULAR=.08; EMISSION=tone*soft_light*mix(.88,1.05,rise); BACKLIGHT=tone*.12;
            FOG=through_air(world,CAMERA_POSITION_WORLD);
        }
        """;
    // Land beyond the garden: woods on its slopes, stone and snow above, all of it dissolving where the eye's reach ends.
    internal const string Distance=ArrivalShaders.Head+"""
        uniform sampler2D tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D macro : filter_linear_mipmap, repeat_enable;
        uniform vec3 horizon=vec3(.66,.85,.98); uniform float daylight=1.0; uniform float far_limit=930.0;
        void vertex() { world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; up_n=normalize(mat3(MODEL_MATRIX)*NORMAL); soft_light=pow(vec3(1.0),vec3(1.0)); sunlit=1.0; data=vec4(UV,UV2); eye_far=distance(world,CAMERA_POSITION_WORLD); }
        void fragment() {
            vec3 n=normalize(up_n); vec3 w=pow(abs(n),vec3(4.0)); w/=w.x+w.y+w.z; vec3 p=world/64.0;
            vec4 t=texture(tex,p.zy)*w.x+texture(tex,p.xz)*w.y+texture(tex,p.xy)*w.z; vec4 m=texture(macro,world.xz/170.0),k=texture(macro,world.xz/23.0),q=texture(macro,world.xz/7.0);
            float green=smoothstep(.48,.80,n.y+(m.r-.5)*.5+(t.a-.5)*.3)*(1.0-smoothstep(20.0,95.0,world.y+m.g*40.0)),wood=green*smoothstep(.38,.56,m.b*.55+k.r*.45);
            t.rgb=mix(vec3(.50,.49,.47),t.rgb,.42); vec3 albedo=mix(t.rgb*.66*mix(vec3(.9,.92,1.0),vec3(1.06,1.0,.9),data.y),vec3(.17,.21,.08)*(.7+.7*m.g),green); albedo=mix(albedo,vec3(.050,.085,.034)*(.55+.9*q.b),wood); albedo=mix(albedo,vec3(.44,.49,.56),data.z*smoothstep(.35,.75,n.y+t.a*.3));
            ALBEDO=albedo; ROUGHNESS=.95; SPECULAR=.1; EMISSION=albedo*soft_light;
            vec4 f=through_air(world,CAMERA_POSITION_WORLD); f.a=1.0-pow(1.0-f.a,1.7); float end=smoothstep(.45,.93,eye_far/far_limit); FOG=vec4(f.rgb,max(f.a,end));
        }
        """+ArrivalShaders.Body;

    // Clear shallow water: the bed shines through it, sky and cliffs lie on it, the fall keeps it white and moving.
    private static readonly string PondCode="""
        shader_type spatial;
        render_mode cull_disabled, ambient_light_disabled, shadows_disabled;
        uniform sampler2D water_nrm : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D foam_tex : filter_linear_mipmap, repeat_enable;
        uniform sampler2D mirror : source_color, filter_linear, repeat_disable;
        uniform sampler2D macro : filter_linear_mipmap, repeat_enable;
        uniform float has_mirror=0.0; uniform float mirror_gain=2.0;
        varying vec3 world;
        """+ArrivalShaders.Air+"""
        void vertex() { world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; }
        void fragment() {
        """+MountainInterior.VoidDiscard+"""

            vec2 p=world.xz,c=vec2(-10.0),fall=vec2(-11.0,-15.95); float d=distance(p,c),R=11.4; if(d>R+.45) discard;
            vec2 away=p-fall; float fd=length(away); vec2 dir=away/max(fd,.001);
            vec3 a=texture(water_nrm,p/3.6+vec2(TIME*.018,TIME*.011)).xyz*2.0-1.0,b=texture(water_nrm,p/1.7-vec2(TIME*.014,-TIME*.019)).xyz*2.0-1.0;
            vec2 s=(a.xy*.55+b.xy*.35)*.30+dir*cos(fd*5.5-TIME*3.4)*exp(-fd*.34)*.20; vec3 n=normalize(vec3(s.x,1.0,-s.y)); bool below=CAMERA_POSITION_WORLD.y<world.y;
            vec3 v=normalize(CAMERA_POSITION_WORLD-world); float fres=.03+.97*pow(1.0-clamp(dot(n,below ? -v : v),0.0,1.0),4.2);
            vec3 r=reflect(-v,n); vec3 sky=mix(haze*1.05,garden_soft*vec3(.55,.85,1.25),smoothstep(0.0,.6,r.y));
            vec3 seen=texture(mirror,clamp(vec2(SCREEN_UV.x,1.0-SCREEN_UV.y)+s*vec2(.055,.085),vec2(.002),vec2(.998))).rgb*mirror_gain; sky=mix(sky,seen,has_mirror);
            float deep=1.0-smoothstep(R-2.4,R+.2,d); float lit=dot(garden_soft,vec3(.33))*1.45;
            vec3 body=mix(vec3(.16,.34,.29),vec3(.034,.235,.245),deep)*lit;
            float ph=fract(TIME*.22),w1=1.0-abs(ph*2.0-1.0),churn=mix(texture(foam_tex,p/1.5+vec2(.37,.11)-dir*fract(ph+.5)*.9).a,texture(foam_tex,p/1.5-dir*ph*.9).a,w1)*(1.0-smoothstep(.5,4.0,fd));
            float lace=smoothstep(R-.5,R+.05,d)*texture(foam_tex,p/1.1+vec2(TIME*.01,0.0)).a*.35,foam=clamp(churn*1.3+lace+(1.0-smoothstep(.4,1.5,fd))*.35,0.0,1.0);
            float alpha=mix(.14,.48,deep),glint=pow(max(0.0,dot(r,sun_way)),600.0)*8.0+pow(max(0.0,dot(r,sun_way)),70.0)*.25;
            vec3 col=mix(body,sky,fres)+vec3(1.0,.88,.68)*glint*step(.02,sun_way.y); alpha=mix(alpha,1.0,fres); col=mix(col,vec3(.90,.95,.97)*lit*1.15,foam); alpha=mix(alpha,.95,foam);
            if(below) { col=mix(vec3(.10,.30,.32),vec3(.35,.62,.64),fres)*lit; alpha=.55; }
            ALBEDO=vec3(0.0); ROUGHNESS=1.0; SPECULAR=0.0; EMISSION=col; ALPHA=alpha*(1.0-smoothstep(R+.12,R+.45,d)); FOG=through_air(world,CAMERA_POSITION_WORLD);
        }
        """;
    // The stream that runs under the balcony to the fall.
    internal static ShaderMaterial Inlet()=>Of("inlet",PondCode.Replace("c=vec2(-10.0),fall=vec2(-11.0,-15.95)","c=vec2(-11.0,-17.5),fall=vec2(-11.0,-19.6)").Replace("R=11.4","R=40.0")).With("water_nrm",GardenTextureLibrary.Get("water_normal")).With("foam_tex",GardenTextureLibrary.Get("foam"));
    // The old fountain keeps a little rain water.
    internal static ShaderMaterial Basin()=>Of("basin",PondCode.Replace("c=vec2(-10.0),fall=vec2(-11.0,-15.95)","c=vec2(37.0,-1.0),fall=vec2(900.0)").Replace("R=11.4","R=3.42")).With("water_nrm",GardenTextureLibrary.Get("water_normal")).With("foam_tex",GardenTextureLibrary.Get("foam"));
    internal static ShaderMaterial Pond()=>Of("pond",PondCode).With("water_nrm",GardenTextureLibrary.Get("water_normal")).With("foam_tex",GardenTextureLibrary.Get("foam"));

    private static ShaderMaterial Of(string name,string code)
    {
        var made=new ShaderMaterial{Shader=ArrivalShaders.LiveShade(name,code)};made.SetShaderParameter("macro",GardenTextureLibrary.Get("macro_noise"));made.SetShaderParameter("garden_map",GardenPlace.Map);return made;
    }
    private static ShaderMaterial With(this ShaderMaterial made,string key,Variant value){made.SetShaderParameter(key,value);return made;}
    internal static ShaderMaterial Ground()=>Of("lawn",GroundCode).With("meadow",ArrivalShaders.Picture("meadow")).With("meadow_n",ArrivalShaders.Picture("meadow_n")).With("earth",ArrivalShaders.Picture("earth")).With("earth_n",ArrivalShaders.Picture("earth_n"))
        .With("gravel",ArrivalShaders.Picture("gravel")).With("gravel_n",ArrivalShaders.Picture("gravel_n")).With("sand",GardenTextureLibrary.Get("sand_albedo"));
    internal static ShaderMaterial PondBed()=>Of("bed",BedCode).With("gravel",ArrivalShaders.Picture("gravel")).With("gravel_n",ArrivalShaders.Picture("gravel_n")).With("sand",GardenTextureLibrary.Get("sand_albedo"));
    internal static ShaderMaterial Grass(float cell,float reach,float inner)=>Of("turf",GrassCode.Replace(", shadows_disabled_placeholder","")).With("cell",cell).With("reach",reach).With("inner",inner);

    // A square of turf; every corner of a blade remembers its root.
    internal static Mesh Turf(int blades,float side,float wide,bool bent,int seed)
    {
        var r=new RandomNumberGenerator{Seed=(ulong)seed};var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);int n=Mathf.CeilToInt(Mathf.Sqrt(blades));
        for(int i=0;i<n*n;i++)
        {
            var root=new Vector2((i%n+r.Randf())/n-.5f,(i/n+r.Randf())/n-.5f)*side;float a=r.Randf()*Mathf.Tau,lean=r.RandfRange(.02f,.08f);var along=new Vector2(Mathf.Cos(a),Mathf.Sin(a));var out_=new Vector2(-along.Y,along.X)*lean*(r.Randf()<.5f ? 1 : -1);float w=wide*r.RandfRange(.7f,1.2f);
            Vector3 P(float t,float side_)=>new(root.X+along.X*w*side_+out_.X*t*t,t,root.Y+along.Y*w*side_+out_.Y*t*t);
            void V(float t,float side_){s.SetUV2(root);s.SetNormal(Vector3.Up);s.AddVertex(P(t,side_));}
            if(bent){V(0,-1);V(0,1);V(.55f,.72f);V(0,-1);V(.55f,.72f);V(.55f,-.72f);V(.55f,-.72f);V(.55f,.72f);V(1,0);}else{V(0,-1);V(0,1);V(1,0);}
        }
        return s.Commit();
    }
}
