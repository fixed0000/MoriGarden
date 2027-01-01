using Godot;

namespace Mori;

// Every zone uses the garden's water palette, moving ripples and transparency.
internal static class WaterArt
{
    internal static string CurrentExpeditionArea { get; set; }=WorldCatalog.Meadow;
    internal static NaturalWaterBody? SiteWater { get; set; }
    internal static NaturalWaterBody? Body(GardenZone zone)=>zone switch {
        GardenZone.Expedition=>CurrentExpeditionArea==WorldCatalog.Greenhouse ? SiteWater : ExpeditionSite.Of(CurrentExpeditionArea)?.Water ?? WindfallMeadow.Water, GardenZone.CoastalCove=>CoastalCove.Water,GardenZone.Village=>VillagePlan.Water,GardenZone.FloodedStation or GardenZone.ForgottenHillside=>ArrivalSites.Of(zone)!.Water,_=>null };
    internal static float Level(GardenZone zone)=>Body(zone)?.Level ?? .004f;
    internal static float Level(GardenZone zone,Vector3 at)=>Body(zone)?.LevelAt(new(at.X,at.Z)) ?? .004f;
    internal static bool PlayerWet(GardenZone zone,Vector3 at)=>zone switch {
        GardenZone.Garden=>GardenArt.IsPondWater(at),
        _=>Body(zone)?.Contains(at)==true };
    internal static bool HasWaterColumn(GardenZone zone,Vector3 at)
    {
        if(Body(zone) is {} body)return body.Depth(new(at.X,at.Z))>.07f;
        if(zone!=GardenZone.Garden)return false;
        at.Y=-.1f;
        return GardenArt.IsPondWater(at);
    }

    internal static float CameraSubmersion(GardenZone zone,Vector3 at)
    {
        Vector2 point=new(at.X,at.Z);
        if(Body(zone) is {} body)
            return body.Depth(point)>.01f ? Mathf.Min(body.Depth(point),body.LevelAt(point)-at.Y) : 0;
        if(zone!=GardenZone.Garden)return 0;
        if(!MountainInterior.Contains(at) && point.DistanceTo(new(GardenArt.Pond.X,GardenArt.Pond.Z))<GardenArt.PondRadius+.12f && at.Y>-.46f)
            return .004f-at.Y;
        if(at.Y>.43f && point.DistanceTo(new(56,-1))<3.43f)return .525f-at.Y;
        return 0;
    }

    internal static ShaderMaterial Material(bool waterfall=false,bool transparent=true,bool gardenCutout=false,bool refractive=false)
    {
        var material=new ShaderMaterial { Shader=new Shader { Code="""
            shader_type spatial;
            render_mode cull_disabled;
            uniform bool waterfall=false;
            uniform bool transparent_pond=true;
            uniform bool garden_cutout=false;
            uniform bool natural_surface=false;
            uniform bool sea=false;
            uniform sampler2D depth_map : filter_linear, repeat_disable;
            uniform vec2 water_origin;
            uniform vec2 water_size=vec2(1.0);
            uniform vec2 pond_center=vec2(0.0);
            uniform float pond_radius=100000.0;
            varying vec3 world;
            """+(refractive ? "uniform sampler2D coast_screen : hint_screen_texture, filter_linear;" : "")+"""
            void vertex() {
                world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;
                if(natural_surface) VERTEX.y+=(sin(world.x*.9+TIME*.75)+sin(world.z*1.3-TIME*.55))*(sea ? .006 : .002)*smoothstep(.01,.20,COLOR.r);
            }
            void fragment() {
                float bands=sin(world.x*12.0+sin(world.x*2.8)*3.0);
                float streak=waterfall ? sin(world.y*1.8+TIME*9.0+bands*.45) : sin(world.z*7.0-TIME*2.0+bands*1.8);
                float whitewater=waterfall ? smoothstep(-.25,.92,bands*.78+streak*.22) : smoothstep(.3,1.0,streak*.65+bands*.35);
                ALBEDO=mix(vec3(.19,.38,.43),vec3(.67,.79,.79),whitewater*(waterfall ? .87 : .36));
                if(garden_cutout) {
            """+MountainInterior.VoidDiscard+"""
                }
                if(transparent_pond && distance(world.xz,pond_center)>pond_radius) discard;
                ALPHA=transparent_pond ? .39+whitewater*.13 : waterfall ? .61+whitewater*.25 : 1.0;
                ROUGHNESS=.35;
                if(natural_surface) {
                    float depth=texture(depth_map,(world.xz-water_origin)/water_size).r*8.0;
                    if(depth<.002) discard;
                    float ripple=sin(world.x*3.2+world.z*2.1+TIME*.7)*sin(world.z*4.7-TIME*.55);
                    float crest=smoothstep(.90,.99,sin(world.x*3.0+sin(world.z*1.6)*.65+TIME*.65))*(.5+.5*sin(world.z*2.7-TIME*.4));
                    vec3 shallow=sea ? vec3(.20,.50,.49) : vec3(.18,.34,.34), deep=sea ? vec3(.075,.20,.25) : vec3(.13,.27,.27);
                    ALBEDO=mix(shallow,deep,smoothstep(.15,sea ? 3.5 : .7,depth))+ripple*.014+crest*.035;
                    float foam=(1.0-smoothstep(.015,.12,depth))*smoothstep(.1,.65,sin(world.x*1.8+world.z*2.7-TIME*.7));
                    ALBEDO=mix(ALBEDO,vec3(.70,.73,.66),foam*(sea ? .35 : .10));
                    ALPHA=mix(sea ? .44 : .29,sea ? .90 : .54,smoothstep(0.0,sea ? 1.6 : .40,depth))*smoothstep(.002,sea ? .11 : .045,depth);
                    ROUGHNESS=.30; SPECULAR=.2;
                    NORMAL=normalize(NORMAL+vec3(ripple*.014,0.0,cos(world.x*3.2+TIME*.7)*.014));
                }
                float underside=waterfall ? 0.0 : smoothstep(-.025,.14,world.y-CAMERA_POSITION_WORLD.y);
                float ribbons=sin(world.x*3.4+sin(world.z*2.1+TIME*.63)*.74+TIME*.88);
                float shimmer=smoothstep(.78,.98,ribbons)*(.46+.54*sin(world.z*4.2-TIME*.56)*sin(world.z*4.2-TIME*.56));
                ALBEDO=mix(ALBEDO,vec3(.23,.51,.55)+shimmer*.17,underside*.54);
                EMISSION=ALBEDO*underside*(.16+shimmer*.14);
                ALPHA=mix(ALPHA,max(ALPHA,.43+shimmer*.10),underside);
            """+(refractive ? """
                if(natural_surface && underside<.1) {
                    float coast_depth=texture(depth_map,(world.xz-water_origin)/water_size).r*8.0;
                    vec2 ripple_offset=vec2(sin(world.z*2.1+TIME*.75),cos(world.x*2.4-TIME*.6))*.0016;
                    float clear_water=(1.0-smoothstep(.25,2.5,coast_depth));
                    vec3 behind=texture(coast_screen,clamp(SCREEN_UV+ripple_offset*clear_water,vec2(.001),vec2(.999))).rgb;
                    float grazing=pow(1.0-clamp(dot(normalize(NORMAL),normalize(VIEW)),0.0,1.0),4.0);
                    EMISSION+=behind*vec3(.72,.93,.91)*clear_water*.24*(1.0-grazing);
                    ROUGHNESS=mix(.20,.42,clear_water);
                    SPECULAR=.42;
                    ALPHA=mix(ALPHA,max(ALPHA,.66),grazing*.58);
                }
            """ : "")+"""
            }
            """ } };
        material.SetShaderParameter("waterfall",waterfall);
        material.SetShaderParameter("transparent_pond",transparent);
        material.SetShaderParameter("garden_cutout",gardenCutout);
        return material;
    }
    // Mori Garden pond only: clear shallow water over the textured floor, rippling normals, fresnel,
    // churned foam where the fall lands and a thin lace along the bank. Other zones keep Material().
    private static Shader? pondShader;
    internal static ShaderMaterial PondMaterial(Vector2 center,float radius,Vector2 fallLanding)
    {
        pondShader ??= new Shader { Code="""
            shader_type spatial;
            render_mode cull_disabled;
            uniform sampler2D water_nrm : hint_normal, filter_linear_mipmap, repeat_enable;
            uniform sampler2D foam_tex : filter_linear_mipmap, repeat_enable;
            uniform vec2 pond_center;
            uniform float pond_radius;
            uniform vec2 fall_center;
            varying vec3 world;
            void vertex() { world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz; }
            void fragment() {
            """+MountainInterior.VoidDiscard+"""

                vec2 p=world.xz;
                float d=distance(p,pond_center);
                float reach=pond_radius+.45;
                if (d>reach) discard;
                vec3 a=texture(water_nrm,p/3.6+vec2(TIME*.018,TIME*.011)).rgb*2.0-1.0;
                vec3 b=texture(water_nrm,p/2.2-vec2(TIME*.014,-TIME*.019)).rgb*2.0-1.0;
                vec2 slope=(a.xy+b.xy)*.5;
                vec2 away=p-fall_center;
                float fd=length(away);
                vec2 dir=away/max(fd,.001);
                slope+=dir*cos(fd*5.5-TIME*3.4)*exp(-fd*.30)*.55;
                vec3 nw=normalize(vec3(slope.x*.30,1.0,-slope.y*.30));
                NORMAL=normalize((VIEW_MATRIX*vec4(nw*(FRONT_FACING ? 1.0 : -1.0),0.0)).xyz);
                float deep=1.0-smoothstep(pond_radius-1.7,pond_radius+.3,d);
                vec3 col=mix(vec3(.34,.70,.68),vec3(.08,.36,.46),deep*.9);
                float fres=pow(1.0-clamp(dot(NORMAL,VIEW),0.0,1.0),4.0);
                col=mix(col,vec3(.62,.80,.90),fres*.55);
                float ph=fract(TIME*.22);
                float w1=1.0-abs(ph*2.0-1.0);
                float f1=texture(foam_tex,p/1.5-dir*ph*.9).a;
                float f2=texture(foam_tex,p/1.5+vec2(.37,.11)-dir*fract(ph+.5)*.9).a;
                float churn=mix(f2,f1,w1)*(1.0-smoothstep(.6,4.2,fd));
                float lace=smoothstep(pond_radius-.45,pond_radius+.05,d)*texture(foam_tex,p/1.1+vec2(TIME*.01,0.0)).a*.55;
                float foam=clamp(churn*1.25+lace,0.0,1.0);
                ALBEDO=mix(col,vec3(.93,.97,.98),foam);
                ALPHA=clamp(mix(.20,.62,deep)+fres*.30+foam*.7,0.0,.94)*(1.0-smoothstep(pond_radius+.15,reach,d));
                float underside=smoothstep(-.025,.14,world.y-CAMERA_POSITION_WORLD.y);
                ALBEDO=mix(ALBEDO,mix(vec3(.17,.40,.46),vec3(.50,.75,.77),fres),underside*.58);
                EMISSION=ALBEDO*underside*.19;
                ALPHA=mix(ALPHA,max(ALPHA,.52)*(1.0-smoothstep(pond_radius+.15,reach,d)),underside);
                ROUGHNESS=mix(.05,.5,foam);
                SPECULAR=.55;
            }
            """ };
        var material=new ShaderMaterial { Shader=pondShader };
        material.SetShaderParameter("water_nrm",GardenTextureLibrary.Get("water_normal"));
        material.SetShaderParameter("foam_tex",GardenTextureLibrary.Get("foam"));
        material.SetShaderParameter("pond_center",center);
        material.SetShaderParameter("pond_radius",radius);
        material.SetShaderParameter("fall_center",fallLanding);
        return material;
    }
    internal static MeshInstance3D Build(Node3D root,NaturalWaterBody body,bool refractive=false)
    {
        var mesh=new SurfaceTool(); mesh.Begin(Mesh.PrimitiveType.Triangles);
        void Triangle(Vector2 a,Vector2 b,Vector2 c)
        {
            var input=new[]{a,b,c}; var polygon=new System.Collections.Generic.List<Vector2>();
            for(int i=0;i<3;i++)
            {
                var p=input[i]; var q=input[(i+1)%3];
                float dp=body.SignedVertexDepth(p)-.001f,dq=body.SignedVertexDepth(q)-.001f;
                if(dp>=0) polygon.Add(p);
                if((dp>=0)!=(dq>=0))polygon.Add(p.Lerp(q,dp/(dp-dq)));
            }
            for(int i=1;i+1<polygon.Count;i++)foreach(var p in new[]{polygon[0],polygon[i],polygon[i+1]})
            {
                mesh.SetColor(new Color(Mathf.Clamp(body.Depth(p),0,1),0,0));
                mesh.AddVertex(new(p.X,body.LevelAt(p),p.Y));
            }
        }
        for(float x=body.Bounds.Position.X;x<body.Bounds.End.X;x++)for(float z=body.Bounds.Position.Y;z<body.Bounds.End.Y;z++)
        { Triangle(new(x,z),new(x+1,z),new(x,z+1)); Triangle(new(x+1,z),new(x+1,z+1),new(x,z+1)); }
        mesh.GenerateNormals();
        var map=Image.CreateEmpty(body.Sea ? 384 : 256,body.Sea ? 384 : 256,false,Image.Format.Rf);
        for(int x=0;x<map.GetWidth();x++)for(int y=0;y<map.GetHeight();y++)
        {
            var p=body.Bounds.Position+body.Bounds.Size*new Vector2((float)x/(map.GetWidth()-1),(float)y/(map.GetHeight()-1));
            map.SetPixel(x,y,new Color(body.Depth(p)/8,0,0));
        }
        var material=Material(refractive:refractive); material.SetShaderParameter("natural_surface",true); material.SetShaderParameter("sea",body.Sea);
        material.SetShaderParameter("water_origin",body.Bounds.Position); material.SetShaderParameter("water_size",body.Bounds.Size);
        material.SetShaderParameter("depth_map",ImageTexture.CreateFromImage(map));
        var water=new MeshInstance3D { Name=body.Id,Mesh=mesh.Commit(),MaterialOverride=material,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
        root.AddChild(water); return water;
    }
    internal static MeshInstance3D Ellipse(Node3D root,Vector3 center,Vector2 radii,string name)
    {
        var surface=new SurfaceTool(); surface.Begin(Mesh.PrimitiveType.Triangles);
        for(int i=0;i<96;i++)
            foreach(var p in new[]{Vector3.Zero,new Vector3(Mathf.Cos(i*Mathf.Tau/96)*radii.X,0,Mathf.Sin(i*Mathf.Tau/96)*radii.Y),
                new Vector3(Mathf.Cos((i+1)*Mathf.Tau/96)*radii.X,0,Mathf.Sin((i+1)*Mathf.Tau/96)*radii.Y)}) surface.AddVertex(p);
        surface.GenerateNormals();
        var water=new MeshInstance3D { Name=name,Position=center,Mesh=surface.Commit(),MaterialOverride=Material(),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
        root.AddChild(water); return water;
    }
}
