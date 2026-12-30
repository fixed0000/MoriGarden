using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The second garden: a marble island for kind Pets. A white fountain and statues in the middle, a ring of columns,
// a small temple against the rain, and nothing but water all round, up to the sky.
internal static class MarbleIsle
{
    internal const float Edge=18.4f,Basin=4.35f,SeaLevel=-1.15f;
    // The one living garden of the moment is this one: the walks and the games of the Pets keep to it.
    internal static bool Here { get; set; }
    internal static readonly NavigationContext Ground=new(false,new Rect2(-Edge,-Edge,Edge*2,Edge*2),Water:p=>new Vector2(p.X,p.Z).Length() is var far && (far>Edge || far<Basin+.15f));
    internal static readonly Vector3[] Statues=Enumerable.Range(0,4).Select(i=>i*Mathf.Pi/2+Mathf.Pi/4).Select(a=>new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*7.4f).ToArray();
    // Two small fruit trees beside the walks to the sea feed those who live here.
    internal static readonly Vector3[] Trees={new(9.4f,0,-3.1f),new(-9.4f,0,3.1f)};
    internal static readonly Vector3 Temple=new(0,0,14.2f),Gate=new(0,0,-17.2f);
    // Who may live here: somebody kind, or at least not unkind and very fond of its player.
    internal static bool Welcomes(PetState pet)=>pet.Kindness>=12 || pet.Kindness>=0 && pet.Bond>=70;
    internal static Vector3 Keep(Vector3 point,bool strict=false)
    {
        var flat=new Vector2(point.X,point.Z);float far=flat.Length(),edge=strict ? Edge-.7f : Edge;
        if(far>edge)flat*=edge/far;else if(far<Basin+.45f)flat=far<.01f ? new(0,-Basin-.45f) : flat*((Basin+.45f)/far);
        return new(flat.X,point.Y,flat.Y);
    }
    internal static Vector3 SeaFocus(Vector3 from){var out_=new Vector3(from.X,0,from.Z).Normalized();return out_*(Edge+12)+Vector3.Up*(SeaLevel+.8f);}

    private const string Noise="""
        float hash(vec3 p){p=fract(p*.3183+vec3(.1,.17,.13));p*=17.0;return fract(p.x*p.y*p.z*(p.x+p.y+p.z));}
        float noise(vec3 x){vec3 i=floor(x),f=fract(x);f=f*f*(3.0-2.0*f);
            return mix(mix(mix(hash(i),hash(i+vec3(1,0,0)),f.x),mix(hash(i+vec3(0,1,0)),hash(i+vec3(1,1,0)),f.x),f.y),
                mix(mix(hash(i+vec3(0,0,1)),hash(i+vec3(1,0,1)),f.x),mix(hash(i+vec3(0,1,1)),hash(i+vec3(1,1,1)),f.x),f.y),f.z);}
        float vein(vec3 p){float w=noise(p*1.3)*.6+noise(p*2.9)*.3;return pow(1.0-abs(sin((p.x*.9+p.y*1.4+p.z*.6+w*3.2)*2.1)),9.0);}
        """;
    private static readonly Dictionary<string,ShaderMaterial> stones=new();
    internal static ShaderMaterial Marble(string tint="f6f3ee",float veins=.30f,float polish=.32f)
    {
        string key=tint+veins+polish;if(stones.TryGetValue(key,out var made) && GodotObject.IsInstanceValid(made))return made;
        made=new(){Shader=new(){Code="shader_type spatial;\nuniform vec3 tint;uniform float veins;uniform float polish;varying vec3 world;\nvoid vertex(){world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;}\n"+Noise+"""
            void fragment(){
                float v=vein(world*.85)*.75+vein(world.zxy*1.9+4.0)*.25,cloud=noise(world*.55);
                ALBEDO=mix(tint*(.84+.07*cloud),vec3(.52,.55,.62),v*veins);
                ROUGHNESS=polish;SPECULAR=.45;
            }
            """}};
        var c=new Color(tint);made.SetShaderParameter("tint",new Vector3(c.R,c.G,c.B));made.SetShaderParameter("veins",veins);made.SetShaderParameter("polish",polish);return stones[key]=made;
    }
    // A turned piece: radius and height from the axis; flutes are the grooves of a column.
    internal static Mesh Lathe((float R,float Y)[] line,int around=48,int flutes=0,float deep=.06f,int from=0,int to=0)
    {
        var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 At(int i,int j){float a=j*Mathf.Tau/around,r=line[i].R;if(flutes>0 && i>=from && i<=to)r*=1-deep*Mathf.Pow(Mathf.Abs(Mathf.Sin(a*flutes*.5f)),.7f);return new(Mathf.Sin(a)*r,line[i].Y,Mathf.Cos(a)*r);}
        for(int i=0;i+1<line.Length;i++)
        {
            var d=new Vector2(line[i+1].R-line[i].R,line[i+1].Y-line[i].Y).Normalized();
            for(int j=0;j<around;j++)
            {
                void V(int k,int l){float a=l*Mathf.Tau/around;s.SetNormal(new Vector3(Mathf.Sin(a)*d.Y,-d.X,Mathf.Cos(a)*d.Y).Normalized());s.AddVertex(At(k,l));}
                V(i,j);V(i+1,j);V(i,j+1);V(i,j+1);V(i+1,j);V(i+1,j+1);
            }
        }
        s.Index();return s.Commit();
    }
    private static MeshInstance3D Put(Node3D root,Mesh mesh,Vector3 at,Material material,float yaw=0,float scale=1)
    {var n=new MeshInstance3D{Mesh=mesh,Position=at,Rotation=new(0,yaw,0),Scale=Vector3.One*scale,MaterialOverride=material};root.AddChild(n);return n;}
    private static void Block(Node3D root,Vector3 at,Shape3D shape,float yaw=0,bool climb=false,string? meta=null)
    {
        var body=new StaticBody3D{Position=at,Rotation=new(0,yaw,0)};if(!climb){body.SetMeta("no_step",true);body.SetMeta("unclimbable",true);}if(meta!=null)body.SetMeta(meta,true);
        body.AddChild(new CollisionShape3D{Shape=shape});root.AddChild(body);
    }
    private static Mesh? column;
    internal static Mesh ColumnMesh=>GodotObject.IsInstanceValid(column) ? column! : column=Lathe(new[]{(0f,0f),(.44f,0),(.44f,.14f),(.38f,.16f),(.40f,.24f),(.33f,.30f),(.285f,.36f),(.29f,1.2f),(.27f,2.3f),(.245f,3.08f),(.28f,3.12f),(.27f,3.17f),(.36f,3.34f),(.42f,3.36f),(.42f,3.46f),(0,3.46f)},72,18,.075f,6,9);

    internal static void Build(Node3D root)
    {
        var white=Marble();var warm=Marble("efe9dd",.22f);var grey=Marble("d3d7dc",.36f);var gold=new StandardMaterial3D{AlbedoColor=new("e2bd62"),Metallic=.55f,Roughness=.34f};
        Floor(root);Sea(root);
        // The floor goes on under the water, where nothing may fall for ever; nobody's eyes stop at it.
        var ground=new StaticBody3D{Position=new(0,-.5f,0)};ground.AddChild(new CollisionShape3D{Shape=new BoxShape3D{Size=new(60,1,60)}});ground.SetMeta("see_through",true);root.AddChild(ground);
        // The rim of the island: a marble wall going down into the water and a balustrade to lean on.
        Put(root,Lathe(new[]{(Edge+.35f,-.02f),(Edge+.95f,.05f),(Edge+1.0f,-.18f),(Edge+.62f,-.30f),(Edge+.70f,-.95f),(Edge+1.5f,-1.05f),(Edge+1.6f,-1.6f)},160),Vector3.Zero,warm);
        var baluster=Lathe(new[]{(0f,0f),(.085f,0),(.085f,.05f),(.045f,.09f),(.088f,.24f),(.05f,.42f),(.04f,.50f),(.075f,.54f),(.075f,.58f),(0,.58f)},14);
        var posts=new MultiMesh{TransformFormat=MultiMesh.TransformFormatEnum.Transform3D,Mesh=baluster};var poses=new List<Transform3D>();
        const int bays=40;float ring=Edge+.62f;
        for(int i=0;i<bays;i++)
        {
            float a=(i+.5f)*Mathf.Tau/bays;var at=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*ring;float width=2*ring*Mathf.Sin(Mathf.Pi/bays);
            var rail=Put(root,new BoxMesh{Size=new(width+.05f,.09f,.24f)},at+Vector3.Up*.68f,white,a);rail.CastShadow=GeometryInstance3D.ShadowCastingSetting.On;
            Put(root,new BoxMesh{Size=new(width+.05f,.08f,.22f)},at+Vector3.Up*.08f,white,a);
            Block(root,at+Vector3.Up*.6f,new BoxShape3D{Size=new(width+.1f,1.2f,.26f)},a,meta:"see_through");
            for(int k=-3;k<=3;k++)poses.Add(new(Basis.Identity,at+new Vector3(Mathf.Cos(a),0,-Mathf.Sin(a))*(k*width/7.4f)+Vector3.Up*.10f));
            if(i%5==0)
            {
                var post=new Vector3(Mathf.Sin(i*Mathf.Tau/bays),0,Mathf.Cos(i*Mathf.Tau/bays))*ring;Put(root,new BoxMesh{Size=new(.36f,.92f,.36f)},post+Vector3.Up*.46f,white,i*Mathf.Tau/bays);
                Put(root,Lathe(new[]{(0f,0f),(.10f,0),(.05f,.05f),(.13f,.13f),(.24f,.30f),(.26f,.34f),(.22f,.33f),(0,.24f)},24),post+Vector3.Up*.92f,white);
                Lamp(root,post+Vector3.Up*1.26f,i%10==0);
            }
        }
        posts.InstanceCount=poses.Count;for(int i=0;i<poses.Count;i++)posts.SetInstanceTransform(i,poses[i]);
        root.AddChild(new MultiMeshInstance3D{Multimesh=posts,MaterialOverride=white});
        Fountain(root,white,grey,gold);
        // The ring of columns, open towards the four walks.
        const float circle=12.6f;
        for(int quarter=0;quarter<4;quarter++)
        {
            for(int i=0;i<4;i++)
            {
                float a=quarter*Mathf.Pi/2+Mathf.DegToRad(17+i*18.7f);var at=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*circle;
                // One of them has been broken for a very long time.
                bool broken=quarter==2 && i==3;
                if(broken)
                {
                    Put(root,Lathe(new[]{(0f,0f),(.44f,0),(.44f,.14f),(.38f,.16f),(.40f,.24f),(.33f,.30f),(.285f,.36f),(.29f,1.25f),(.12f,1.36f),(0,1.30f)},72,18,.075f,6,7),at,white);
                    var fallen=Put(root,Lathe(new[]{(0f,0f),(.26f,.05f),(.27f,.9f),(.25f,1.5f),(0,1.42f)},72,18,.075f,1,3),at+new Vector3(.9f,.25f,.5f),white);fallen.Rotation=new(Mathf.Pi/2,.7f,0);
                    Block(root,at+new Vector3(1.35f,.25f,1.0f),new BoxShape3D{Size=new(.5f,.5f,1.5f)},.7f,true);
                }
                else Put(root,ColumnMesh,at,white,a);
                Block(root,at+Vector3.Up*(broken ? .65f : 1.7f),new CylinderShape3D{Radius=.38f,Height=broken ? 1.3f : 3.4f});
                if(i<3 && !(quarter==2 && i==2))
                {
                    float b=a+Mathf.DegToRad(9.35f);float wide=2*circle*Mathf.Sin(Mathf.DegToRad(9.35f))+.66f;var over=new Vector3(Mathf.Sin(b),0,Mathf.Cos(b))*(circle*.992f);
                    Put(root,new BoxMesh{Size=new(wide,.30f,.62f)},over+Vector3.Up*3.61f,white,b);Put(root,new BoxMesh{Size=new(wide+.10f,.12f,.80f)},over+Vector3.Up*3.82f,warm,b);
                }
            }
            // Between the walks: a bed of white and pale flowers, a cypress on each side and a bench.
            float mid=quarter*Mathf.Pi/2+Mathf.Pi/4;Vector3 Out(float a,float r)=>new(Mathf.Sin(a)*r,0,Mathf.Cos(a)*r);
            foreach(int side in new[]{-1,1})Cypress(root,Out(mid+side*.30f,16.1f),2.9f+.35f*side*((quarter%2)*2-1),quarter*3+side);
            var bench=Out(mid,10.2f);
            Put(root,new BoxMesh{Size=new(1.9f,.10f,.56f)},bench+Vector3.Up*.36f,white,mid);foreach(int side in new[]{-1,1})Put(root,new BoxMesh{Size=new(.26f,.32f,.46f)},bench+Out(mid+Mathf.Pi/2,side*.62f)+Vector3.Up*.16f,grey,mid);
            Block(root,bench+Vector3.Up*.20f,new BoxShape3D{Size=new(1.9f,.41f,.56f)},mid,true);
            Statue(root,Out(mid,7.4f),mid,quarter,white,grey,gold);
        }
        foreach(var at in Trees)root.AddChild(new FruitTree{Position=at,Rotation=new(0,at.X,0),Dwarf=.6f});
        Flowers(root);TempleArt(root,white,warm,gold);Ruins(root,white,warm);
        root.AddChild(new MarbleWaters{Name="MarbleWaters"});
        ZoneArt.Portal(root,Gate,"PLAZA",new("ece8df"),1f,white);
    }

    private static void Floor(Node3D root)
    {
        var material=new ShaderMaterial{Shader=new(){Code="shader_type spatial;\nvarying vec3 world;\nvoid vertex(){world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;}\n"+Noise+"""
            void fragment(){
                vec2 p=world.xz;float r=length(p),a=atan(p.x,p.y);float walk=min(abs(p.x),abs(p.y));
                float n=noise(vec3(p*.45,1.0)),fine=noise(vec3(p*7.0,3.0)),blade=noise(vec3(p*vec2(38.0,31.0),2.0));
                // Lawn.
                vec3 lawn=mix(vec3(.28,.48,.20),vec3(.43,.62,.29),n)*(.84+.30*blade)*(.93+.12*fine);
                // Paving: rings of slabs round the fountain, straight slabs on the walks.
                float in_walk=1.0-smoothstep(1.36,1.42,walk);
                float court=1.0-smoothstep(9.05+.0*n,9.11,r);
                float rows=court>.5 ? r/1.05 : (abs(p.x)<abs(p.y) ? p.y : p.x)/1.15;
                float row=floor(rows);
                float count=court>.5 ? floor(max(1.0,row)*6.0) : 1.0;
                float cols=court>.5 ? (a/6.28318+.5)*count+mod(row,2.0)*.5 : (abs(p.x)<abs(p.y) ? p.x : p.y)/1.4+mod(row,2.0)*.5+.25;
                float slab=hash(vec3(floor(cols),row,court*9.0+step(abs(p.x),abs(p.y))));
                vec2 edge=min(fract(vec2(cols,rows)),1.0-fract(vec2(cols,rows)));
                float wide=court>.5 ? r*6.28318/count : 1.4;
                float joint=min(edge.x*wide,edge.y*1.05);
                float v=vein(vec3(p*.9,slab*20.0));
                vec3 stone=mix(vec3(.82,.80,.76),vec3(.71,.73,.77),step(.70,slab))*(.95+.08*slab);
                stone=mix(stone,vec3(.62,.65,.71),v*.34);
                // Two dark bands and a star of rays give the court its drawing.
                float band=smoothstep(.0,.03,.11-abs(r-8.55))+smoothstep(.0,.03,.08-abs(r-5.35));
                float ray=smoothstep(.0,.05,.42*(1.0-abs(r-6.95)/1.42)-abs(sin(a*8.0))*.42)*step(5.5,r)*step(r,8.4);
                stone=mix(stone,vec3(.47,.56,.66),clamp(band,0.0,1.0)*.72);stone=mix(stone,vec3(.86,.74,.50),clamp(ray,0.0,1.0)*.55);
                stone*=mix(.66,1.0,smoothstep(.006,.030,joint));
                float paved=max(court,in_walk*step(r,18.6));
                float kerb=(1.0-smoothstep(.07,.10,abs(walk-1.50)))*(1.0-court)*step(r,18.4);kerb=max(kerb,1.0-smoothstep(.09,.13,abs(r-9.2)));
                float rim=smoothstep(17.5,17.56,r);
                ALBEDO=mix(lawn,stone,paved);ALBEDO=mix(ALBEDO,vec3(.84,.83,.80)-v*.10,max(kerb*(1.0-in_walk),rim));
                ROUGHNESS=mix(.95,.42,max(paved,max(kerb,rim)));SPECULAR=.35;
            }
            """}};
        root.AddChild(new MeshInstance3D{Name="MarbleFloor",Mesh=new CylinderMesh{TopRadius=Edge+.9f,BottomRadius=Edge+.9f,Height=.4f,RadialSegments=128,Rings=1},Position=new(0,-.2f,0),MaterialOverride=material});
    }
    private static void Sea(Node3D root)
    {
        // The name and the uniforms are those of the other horizons: the sky passes its colours to them.
        var horizon=new Node3D{Name="GardenHorizon"};root.AddChild(horizon);
        var material=new ShaderMaterial{Shader=new(){Code="shader_type spatial;\nrender_mode unshaded,fog_disabled;\nuniform vec3 horizon=vec3(.66,.85,.98);uniform float daylight=1.0;uniform float far_limit=930.0;varying vec3 world;\nvoid vertex(){world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;}\n"+Noise+"""
            float wave(vec2 p,float t){return sin(p.x*.31+p.y*.12+t*.55)*.45+sin(p.x*-.17+p.y*.43+t*.47)*.35+(noise(vec3(p*.55,t*.22))-.5)*.9+(noise(vec3(p*1.7+vec2(t*.2,0.0),t*.35))-.5)*.45;}
            void fragment(){
                vec2 p=world.xz;float r=length(p),range=length(p-CAMERA_POSITION_WORLD.xz);float calm=1.0-smoothstep(25.0,260.0,range);
                float h=wave(p,TIME),e=.35;vec3 n=normalize(vec3((h-wave(p+vec2(e,0.0),TIME))*.55*calm,1.0,(h-wave(p+vec2(0.0,e),TIME))*.55*calm));
                vec3 view=normalize(CAMERA_POSITION_WORLD-world);float fresnel=pow(1.0-clamp(dot(n,view),0.0,1.0),3.5);
                float shoal=1.0-smoothstep(20.0,40.0,r+h*1.6);
                vec3 water=mix(vec3(.05,.33,.52),vec3(.25,.72,.74),shoal);water=mix(water,vec3(.09,.42,.60),smoothstep(.1,.9,h)*.45);
                vec3 sun=normalize(vec3(.42,.52,.74));float glint=pow(clamp(dot(reflect(-view,n),sun),0.0,1.0),90.0)*.85;
                float lap=smoothstep(.62,.95,sin((r-19.6)*3.0-TIME*1.1+h*2.4)*.5+.5)*(1.0-smoothstep(20.2,23.0,r))*.55;
                vec3 c=mix(water,horizon*.96,fresnel*.72)+vec3(1.0,.96,.84)*glint;c=mix(c,vec3(.95,.98,.98),lap);
                c*=mix(.16,1.0,daylight);
                ALBEDO=mix(c,horizon,smoothstep(120.0,far_limit*.84,range));
            }
            """}};
        horizon.AddChild(new MeshInstance3D{Name="EndlessWater",Position=new(0,SeaLevel,0),Mesh=new PlaneMesh{Size=new(2600,2600),SubdivideWidth=24,SubdivideDepth=24},MaterialOverride=material,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
    }
    private static void Fountain(Node3D root,Material white,Material grey,Material gold)
    {
        var f=new Node3D{Name="WhiteFountain"};root.AddChild(f);
        Put(f,Lathe(new[]{(Basin+.18f,0f),(Basin+.18f,.10f),(Basin+.02f,.14f),(Basin-.04f,.40f),(Basin+.12f,.48f),(Basin+.12f,.58f),(Basin-.30f,.58f),(Basin-.32f,.12f),(0,.10f)},96),Vector3.Zero,white);
        Put(f,Lathe(new[]{(0f,.1f),(1.05f,.1f),(1.0f,.35f),(.66f,.50f),(.50f,.95f),(.56f,1.25f),(.42f,1.42f),(.95f,1.62f),(1.95f,1.86f),(2.12f,2.02f),(2.12f,2.10f),(1.98f,2.10f),(1.75f,1.98f),(0,1.90f)},80,16,.05f,2,5),Vector3.Zero,white);
        Put(f,Lathe(new[]{(0f,1.9f),(.42f,1.95f),(.30f,2.12f),(.24f,2.55f),(.30f,2.72f),(.62f,2.86f),(1.02f,3.02f),(1.10f,3.12f),(1.10f,3.18f),(1.0f,3.18f),(.85f,3.10f),(0,3.06f)},64,12,.05f,2,4),Vector3.Zero,white);
        Put(f,Lathe(new[]{(0f,3.06f),(.26f,3.08f),(.20f,3.22f),(.16f,3.40f),(.30f,3.50f),(.30f,3.55f),(0,3.55f)},40),Vector3.Zero,grey);
        for(int i=0;i<16;i++){float a=i*Mathf.Tau/16;var s=Put(f,new SphereMesh{Radius=.085f,Height=.17f,RadialSegments=14,Rings=7},new(Mathf.Sin(a)*(Basin+.02f),.63f,Mathf.Cos(a)*(Basin+.02f)),gold);s.Scale=new(1,.8f,1);}
        // On the top a Pet with a lifted star; the water springs up behind it.
        var top=PetFigure(white,f,new(0,3.55f,0),Mathf.Pi,1.45f,1.9f,1.9f,0);Put(top,Star(),new(0,.62f,.02f),gold,0,.12f);
        Block(root,Vector3.Up*.9f,new CylinderShape3D{Radius=Basin+.16f,Height=1.8f});
        var pool=WaterSkin(false);
        f.AddChild(new MeshInstance3D{Name="FountainPool",Mesh=new CylinderMesh{TopRadius=Basin-.28f,BottomRadius=Basin-.28f,Height=.02f,RadialSegments=72},Position=new(0,.43f,0),MaterialOverride=pool,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
        f.AddChild(new MeshInstance3D{Mesh=new CylinderMesh{TopRadius=2.0f,BottomRadius=2.0f,Height=.02f,RadialSegments=56},Position=new(0,2.06f,0),MaterialOverride=pool,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
        f.AddChild(new MeshInstance3D{Mesh=new CylinderMesh{TopRadius=1.02f,BottomRadius=1.02f,Height=.02f,RadialSegments=40},Position=new(0,3.14f,0),MaterialOverride=pool,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
        var fall=WaterSkin(true);
        void Curtain((float,float)[] line){var m=Put(f,Lathe(line,72),Vector3.Zero,fall);m.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;}
        Curtain(new[]{(1.11f,3.17f),(1.20f,3.12f),(1.30f,2.92f),(1.38f,2.6f),(1.44f,2.07f)});Curtain(new[]{(2.13f,2.09f),(2.24f,2.03f),(2.38f,1.75f),(2.50f,1.2f),(2.58f,.44f)});
        // Twelve thin arcs from the rim to the middle.
        for(int i=0;i<12;i++)
        {
            float a=(i+.5f)*Mathf.Tau/12;var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);Vector3 P(float t)=>new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*Mathf.Lerp(Basin-.42f,2.75f,t)+Vector3.Up*(.5f+4*.95f*t*(1-t));
            for(int k=0;k<12;k++)NatureModels.Tube(s,P(k/12f),P((k+1)/12f),.030f-.001f*k,.030f-.001f*(k+1),7);s.GenerateNormals();var arc=new MeshInstance3D{Mesh=s.Commit(),MaterialOverride=fall,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};f.AddChild(arc);
        }
        f.AddChild(new AudioStreamPlayer3D{Name="FountainSound",Stream=GD.Load<AudioStream>("res://Audio/waterfall.wav"),Autoplay=true,VolumeDb=-15,UnitSize=4,MaxDistance=24,Position=Vector3.Up,PitchScale=1.45f});
    }
    private static ShaderMaterial WaterSkin(bool falling)
    {
        var m=new ShaderMaterial{Shader=new(){Code="shader_type spatial;\nrender_mode cull_disabled;\nuniform bool falling;varying vec3 world;\nvoid vertex(){world=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;}\n"+Noise+"""
            void fragment(){
                float a=atan(world.x,world.z),r=length(world.xz);
                if(falling){
                    float streak=noise(vec3(a*22.0,world.y*2.2+TIME*3.6,r))*.6+noise(vec3(a*60.0,world.y*5.0+TIME*6.0,2.0))*.4;
                    ALBEDO=mix(vec3(.62,.84,.92),vec3(1.0),smoothstep(.45,.75,streak));ALPHA=.22+.55*smoothstep(.38,.72,streak);EMISSION=ALBEDO*.10;ROUGHNESS=.2;
                }else{
                    float ring=sin(r*13.0-TIME*4.2)*exp(-abs(r-2.55)*1.6),n=noise(vec3(world.xz*2.6,TIME*.5));
                    ALBEDO=mix(vec3(.24,.64,.72),vec3(.70,.90,.93),smoothstep(.45,.9,n)*.45+max(0.0,ring)*.5);ALPHA=.80;ROUGHNESS=.08;SPECULAR=.7;
                    NORMAL=normalize(NORMAL+vec3((n-.5)*.18,0.0,ring*.10));
                }
            }
            """}};
        m.SetShaderParameter("falling",falling);return m;
    }
    // ---- Figures of Pets who did something kind once; nobody remembers their names, only what they carry. ----
    private static Dictionary<string,(Mesh Mesh,Vector3 At)>? parts;
    internal static Node3D PetFigure(Material stone,Node3D parent,Vector3 at,float yaw,float scale,float left,float right,float nod)
    {
        if(parts==null)
        {
            parts=new();var file=new GltfDocument();var state=new GltfState();file.AppendFromFile(ProjectSettings.GlobalizePath("res://Assets/pelmeshek.glb"),state);var scene=file.GenerateScene(state);
            void Visit(Node n){if(n is MeshInstance3D{Mesh:{} mesh} m && (m.Name.ToString() is var name) && (name is "Head_1" or "Body_1" or "Wings" or "Left_Eye" or "Right_Eye" || name.StartsWith("Foot") || name.StartsWith("Paddle")))parts[name]=(mesh,m.Position);foreach(var c in n.GetChildren())Visit(c);}
            Visit(scene);scene.Free();
        }
        var figure=new Node3D{Position=at,Rotation=new(0,yaw,0),Scale=Vector3.One*scale};parent.AddChild(figure);
        foreach(var (name,(mesh,place)) in parts)
        {
            var n=new MeshInstance3D{Mesh=mesh,Position=place,MaterialOverride=name.EndsWith("_Eye") ? Marble("8f97a6",.2f) : stone};
            if(name.StartsWith("Paddle"))
            {
                int side=name[^1]=='R' ? 1 : -1;var joint=new Node3D{Position=place+new Vector3(-side*.012f,.055f,0),Rotation=new(0,0,side*(side>0 ? right : left))};figure.AddChild(joint);n.Position=new(side*.012f,-.055f,0);joint.AddChild(n);continue;
            }
            if(name is "Head_1" or "Left_Eye" or "Right_Eye"){var head=figure.GetNodeOrNull<Node3D>("Head");if(head==null){head=new(){Name="Head",Position=new(0,.2f,0),Rotation=new(nod,0,0)};figure.AddChild(head);}n.Position=place-new Vector3(0,.2f,0);head.AddChild(n);continue;}
            figure.AddChild(n);
        }
        return figure;
    }
    private static Mesh Star()
    {
        var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);s.SetSmoothGroup(uint.MaxValue);
        for(int i=0;i<10;i++){Vector3 P(int k){float a=k*Mathf.Tau/10,r=k%2==0 ? 1 : .48f;return new(Mathf.Sin(a)*r,Mathf.Cos(a)*r,0);}foreach(int z in new[]{-1,1}){var c=new Vector3(0,0,.34f*z);if(z>0){s.AddVertex(c);s.AddVertex(P(i));s.AddVertex(P(i+1));}else{s.AddVertex(c);s.AddVertex(P(i+1));s.AddVertex(P(i));}}}
        s.GenerateNormals();return s.Commit();
    }
    private static Mesh Heart()
    {
        var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);const int n=28,m=9;
        Vector3 P(int i,int j){float t=i*Mathf.Tau/n,u=(j/(float)m-.5f)*Mathf.Pi,k=Mathf.Cos(u);float x=16*Mathf.Pow(Mathf.Sin(t),3)/17,y=(13*Mathf.Cos(t)-5*Mathf.Cos(2*t)-2*Mathf.Cos(3*t)-Mathf.Cos(4*t))/17;return new(x*k,y*k,.42f*Mathf.Sin(u));}
        for(int i=0;i<n;i++)for(int j=0;j<m;j++)foreach(var p in new[]{P(i,j),P(i,j+1),P(i+1,j),P(i+1,j),P(i,j+1),P(i+1,j+1)})s.AddVertex(p);
        s.Index();s.GenerateNormals();return s.Commit();
    }
    private static void Statue(Node3D root,Vector3 at,float yaw,int kind,Material white,Material grey,Material gold)
    {
        var plinth=Lathe(new[]{(0f,0f),(.62f,0),(.62f,.12f),(.50f,.17f),(.46f,.24f),(.46f,.74f),(.54f,.80f),(.54f,.88f),(0,.88f)},8);Put(root,plinth,at,grey,yaw+Mathf.Pi/8);
        Block(root,at+Vector3.Up*.8f,new CylinderShape3D{Radius=.60f,Height=1.6f});
        // They look at the fountain, and each of them holds something.
        var figure=PetFigure(white,root,at+Vector3.Up*.88f,yaw+Mathf.Pi,2.15f,kind switch{0=>.9f,1=>1.9f,2=>.35f,_=>.8f},kind switch{0=>.9f,1=>.2f,2=>.35f,_=>2.0f},kind switch{0=>.16f,1=>-.18f,2=>.22f,_=>-.08f});
        if(kind==0)Put(figure,Heart(),new(0,.145f,.125f),gold,0,.045f);
        if(kind==1){var bird=new Node3D{Position=new(-.155f,.235f,.02f),Scale=Vector3.One*.05f};figure.AddChild(bird);Put(bird,new SphereMesh{Radius=.7f,Height=1.15f},Vector3.Zero,white).Scale=new(.8f,.85f,1.25f);Put(bird,new SphereMesh{Radius=.44f,Height=.88f},new(0,.62f,.55f),white);Put(bird,new CylinderMesh{TopRadius=0,BottomRadius=.14f,Height=.4f},new(0,.60f,1.08f),gold).Rotation=new(Mathf.Pi/2,0,0);}
        if(kind==2){var small=PetFigure(white,figure,new(.105f,0,.075f),-.7f,.52f,.5f,1.4f,-.25f);small.Name="Small";}
        if(kind==3)Put(figure,Star(),new(.16f,.30f,.02f),gold,0,.05f);
    }
    private static void Lamp(Node3D root,Vector3 at,bool light)
    {
        var glow=new StandardMaterial3D{AlbedoColor=new("ffe2a6"),EmissionEnabled=true,Emission=new("ffc872"),EmissionEnergyMultiplier=.3f};
        var ball=new MeshInstance3D{Mesh=new SphereMesh{Radius=.13f,Height=.30f},Position=at+Vector3.Up*.08f,MaterialOverride=glow,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};ball.AddToGroup("marble_lamps");root.AddChild(ball);
        if(light){var l=new OmniLight3D{Position=at+Vector3.Up*.2f,LightColor=new("ffcf88"),LightEnergy=0,OmniRange=8,ShadowEnabled=false};l.AddToGroup("marble_lamps");root.AddChild(l);}
    }
    private static void Cypress(Node3D root,Vector3 at,float tall,int seed)
    {
        var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);var noise=new FastNoiseLite{Seed=seed+40,Frequency=2.1f};const int around=22,rows=16;
        Vector3 P(int i,int j){float t=i/(float)rows,a=j%around*Mathf.Tau/around;float r=.46f*Mathf.Pow(Mathf.Sin(Mathf.Pi*Mathf.Pow(.03f+t*.97f,.62f)),.85f)*(1+.30f*noise.GetNoise3D(Mathf.Sin(a)*1.2f,t*5,Mathf.Cos(a)*1.2f))*(j%2==0 ? 1.05f : .92f);return new(Mathf.Sin(a)*r,.22f+t*tall,Mathf.Cos(a)*r);}
        for(int i=0;i<rows;i++)for(int j=0;j<around;j++)foreach(var (k,l) in new[]{(i,j),(i+1,j),(i,j+1),(i,j+1),(i+1,j),(i+1,j+1)}){var p=P(k,l);s.SetColor(new Color("355b40").Lerp(new("6b9157"),Mathf.Clamp(.2f+.5f*k/rows+.6f*noise.GetNoise3Dv(p*1.7f),0,1)));s.AddVertex(p);}
        s.GenerateNormals();Put(root,s.Commit(),at,new StandardMaterial3D{VertexColorUseAsAlbedo=true,Roughness=1});
        Put(root,new CylinderMesh{TopRadius=.07f,BottomRadius=.10f,Height=.4f},at+Vector3.Up*.2f,GardenArt.Material(new("7a634b")));Block(root,at+Vector3.Up,new CylinderShape3D{Radius=.34f,Height=2});
    }
    private static void Flowers(Node3D root)
    {
        var models=new NatureModels(root);var random=new RandomNumberGenerator{Seed=77120};
        var blooms=new[]{("White",new Color("f7f4ea")),("Rose",new Color("eeb6c4")),("Blue",new Color("a9bfe8"))}.Select(c=>(c.Item1,NatureModels.Foliage(c.Item2))).ToArray();var green=NatureModels.Foliage(new("6f9550"));
        var flower=NatureModels.Understory(3);var grass=NatureModels.Understory(0);var shrub=NatureModels.Understory(2);
        for(int i=0;i<760;i++)
        {
            float a=random.Randf()*Mathf.Tau,r=random.RandfRange(9.7f,17.2f);var p=new Vector3(Mathf.Sin(a)*r,0,Mathf.Cos(a)*r);float walk=Mathf.Min(Mathf.Abs(p.X),Mathf.Abs(p.Z));
            if(walk<1.75f || p.DistanceTo(Temple)<3.4f || Trees.Any(t=>t.DistanceTo(p)<.75f))continue;float quarter=Mathf.PosMod(a,Mathf.Pi/2)/(Mathf.Pi/2);
            bool bed=r is >14.0f and <15.4f || r is >10.9f and <11.6f && quarter is >.2f and <.8f;
            var pose=new Transform3D(Basis.FromEuler(new(0,random.Randf()*Mathf.Tau,0)).Scaled(Vector3.One*random.RandfRange(.65f,1.05f)),p);
            if(bed){int c=(int)(quarter*6+random.Randf()*.6f)%3;models.Instance("IsleBloom"+blooms[c].Item1,flower,blooms[c].Item2,pose);if(i%3==0){models.Instance("IsleShrub",shrub,green,pose);Barrier.Bush(root,pose);}}
            else if(i%2==0)models.Instance("IsleGrass",grass,green,pose);
        }
        models.Flush();
    }
    private static void TempleArt(Node3D root,Material white,Material warm,Material gold)
    {
        var t=new Node3D{Name="MarbleTemple",Position=Temple};t.SetMeta("rain_roof",true);root.AddChild(t);
        const int count=8;for(int i=0;i<count;i++)
        {
            float a=(i+.5f)*Mathf.Tau/count;var at=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*2.55f;Put(t,ColumnMesh,at,white,a,.80f);Block(root,Temple+at+Vector3.Up*1.4f,new CylinderShape3D{Radius=.29f,Height=2.8f});
        }
        Put(t,Lathe(new[]{(2.28f,2.76f),(2.86f,2.76f),(2.86f,3.02f),(2.98f,3.05f),(2.98f,3.16f),(2.72f,3.20f),(2.62f,3.36f),(2.40f,3.95f),(1.85f,4.55f),(1.10f,4.95f),(.40f,5.10f),(.16f,5.14f),(.12f,5.35f),(0,5.36f)},72),Vector3.Zero,white);
        Put(t,Lathe(new[]{(0f,4.9f),(1.0f,4.75f),(1.7f,4.4f),(2.2f,3.85f),(2.32f,3.2f),(2.28f,2.76f)},72),Vector3.Zero,warm);
        Put(t,new SphereMesh{Radius=.17f,Height=.34f},new(0,5.5f,0),gold);Put(t,new CylinderMesh{TopRadius=2.30f,BottomRadius=2.30f,Height=.02f,RadialSegments=64},new(0,.012f,0),Marble("dfe6ee",.45f,.2f));
        t.AddChild(new OmniLight3D{Position=new(0,2.6f,0),LightColor=new("ffd79a"),LightEnergy=0,OmniRange=6});t.GetChild(t.GetChildCount()-1).AddToGroup("marble_lamps");
    }
    // Far out other islands went under; a few arches still stand in the water and show how far away everything is.
    private static void Ruins(Node3D root,Material white,Material warm)
    {
        foreach(var (x,z,yaw,size,kind) in new[]{(-46f,30f,.5f,1.5f,0),(58f,-14f,-.7f,1.9f,1),(34f,66f,1.2f,2.2f,0),(-78f,-42f,.2f,2.6f,1),(18f,-92f,-.3f,2.4f,0),(120f,70f,.9f,3.4f,1),(-130f,60f,-.5f,3.6f,0)})
        {
            var r=new Node3D{Position=new(x,SeaLevel-.7f*size,z),Rotation=new(0,yaw,0),Scale=Vector3.One*size};root.AddChild(r);
            for(int i=0;i<(kind==0 ? 3 : 4);i++)Put(r,ColumnMesh,new(i*1.7f,0,0),white);
            Put(r,new BoxMesh{Size=new(kind==0 ? 3.9f : 2.2f,.34f,.7f)},new(kind==0 ? 1.7f : .85f,3.6f,0),warm);if(kind==1){var slipped=Put(r,new BoxMesh{Size=new(2.0f,.32f,.7f)},new(4.2f,2.5f,.1f),warm);slipped.Rotation=new(0,0,-.75f);}
            Put(r,Lathe(new[]{(0f,.5f),(2.0f,.42f),(3.1f,.1f),(3.5f,-1)},28),new(2.4f,0,0),warm);
        }
    }
}

// Lamps at dusk, petals on the wind.
internal partial class MarbleWaters : Node3D
{
    internal static float Dark { get; set; }
    private float shown=-1;
    public override void _Ready()
    {
        var petals=new CpuParticles3D{Name="Petals",Amount=46,Lifetime=9,Preprocess=9,EmissionShape=CpuParticles3D.EmissionShapeEnum.Box,EmissionBoxExtents=new(15,1.2f,15),Position=Vector3.Up*3.2f,Direction=new(1,-.2f,.4f),Spread=25,InitialVelocityMin=.25f,InitialVelocityMax=.6f,Gravity=new(.02f,-.055f,0),
            AngularVelocityMin=-120,AngularVelocityMax=120,ScaleAmountMin=.6f,ScaleAmountMax=1.1f,Mesh=new QuadMesh{Size=new(.07f,.045f),Material=new StandardMaterial3D{AlbedoColor=new("f8dfe4"),CullMode=BaseMaterial3D.CullModeEnum.Disabled,BillboardMode=BaseMaterial3D.BillboardModeEnum.Particles,Roughness=1}}};
        AddChild(petals);
        AddChild(new CpuParticles3D{Name="Spray",Amount=70,Lifetime=.8,Position=Vector3.Up*.5f,EmissionShape=CpuParticles3D.EmissionShapeEnum.Ring,EmissionRingAxis=Vector3.Up,EmissionRingHeight=.05f,EmissionRingRadius=2.7f,EmissionRingInnerRadius=2.5f,Direction=Vector3.Up,Spread=28,InitialVelocityMin=.5f,InitialVelocityMax=1.3f,Gravity=Vector3.Down*4.5f,
            Mesh=new SphereMesh{Radius=.014f,Height=.028f,RadialSegments=5,Rings=3,Material=new StandardMaterial3D{AlbedoColor=new(1,1,1,.8f),Transparency=BaseMaterial3D.TransparencyEnum.Alpha,ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded}}});
    }
    public override void _Process(double delta)
    {
        if(Mathf.Abs(shown-Dark)<.01f)return;shown=Dark;
        foreach(var node in GetTree().GetNodesInGroup("marble_lamps"))
            if(node is OmniLight3D light)light.LightEnergy=1.5f*Dark;else if(node is MeshInstance3D{MaterialOverride:StandardMaterial3D glass})glass.EmissionEnergyMultiplier=.3f+1.7f*Dark;
    }
}
