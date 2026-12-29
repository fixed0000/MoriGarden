using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Mori.BambooShrine;

namespace Mori;

// The karate court: a platform of tatami on a floor of polished boards, a dojo hall behind it, raked sand and cherry trees all round.
// The size of the platform and the height of the floor belong to the rules (Ring Out); everything else is only to look at.
internal static class StadiumKarateArt
{
    private const float Floor=-.062f;
    internal static void Build(Node3D root)
    {
        var random=new RandomNumberGenerator{Seed=40417};
        ZoneArt.Solid(root,new(0,Floor-.10f,-1),new(30,.2f,30));ZoneArt.Solid(root,new(0,.11f,0),new(2.5f,.28f,2.5f));
        var still=new Node3D{Name="KarateCourt"};root.AddChild(still);
        var stone=Skin("float n=noise(at*2.1),f=noise(at*17.0);vec3 grey=mix(vec3(.44,.44,.42),vec3(.62,.61,.57),n*.7+f*.3);float moss=smoothstep(.62,.9,up.y*.45+n*.6);ALBEDO=mix(grey,mix(vec3(.24,.34,.13),vec3(.36,.46,.19),f),moss*.6);");
        var lacquer=Skin("float n=noise(at*2.7),f=noise(at*vec3(23.0,3.0,23.0));ALBEDO=mix(vec3(.60,.12,.08),vec3(.74,.21,.13),n*.6+f*.4);ROUGHNESS=.48;SPECULAR=.45;");
        var wood=Timber("4a3022","71503a");var pale=Timber("8a6a48","b08c62");var dark=Plain("241f1e",.6f);var gold=new StandardMaterial3D{AlbedoColor=new("dba63a"),Metallic=.3f,MetallicSpecular=.4f,Roughness=.42f};
        Ground(root);Deck(root,still,stone,wood,lacquer,dark);Platform(still,stone,wood,gold);
        foreach(int side in new[]{-1,1})
        {
            Lamp(still,new(side*4.75f,-.05f,1.35f),.66f,stone);Lamp(still,new(side*4.75f,-.05f,-3.6f),.74f,stone);
            Guardian(still,new(side*2.75f,Floor,-2.95f),-side*.30f,side<0 ? "karate_kick" : "karate_punch",stone);Bench(still,new(side*2.62f,Floor+.02f,1.55f),-side*(Mathf.Pi/2-.32f),wood);
            Banner(root,new(side*4.05f,-.05f,-4.35f),side<0 ? "b8322c" : "2f4f7d",dark,side*.9f);Banner(root,new(side*4.70f,-.05f,-1.3f),side<0 ? "2f4f7d" : "b8322c",dark,side*1.7f);
        }
        Hall(still,stone,lacquer,wood,pale,dark,gold);Plants(root,random,stone);Join(still);
        foreach(var mesh in still.FindChildren("Joined*","MeshInstance3D",true,false).Cast<MeshInstance3D>())mesh.CastShadow=GeometryInstance3D.ShadowCastingSetting.On;
        Referee(root);Spectators(root);
        root.AddChild(new OmniLight3D{Position=new(0,1.5f,-4.8f),OmniRange=3.4f,LightEnergy=.5f,LightSpecular=.05f,LightColor=new("ffc98a"),ShadowEnabled=false});
        if(DisplayServer.GetName()!="headless")
            root.AddChild(new CpuParticles3D{Name="FallingPetals",Amount=46,Lifetime=8,Preprocess=8,LocalCoords=true,Position=new(0,3.3f,-1.6f),EmissionShape=CpuParticles3D.EmissionShapeEnum.Box,EmissionBoxExtents=new(4.8f,.5f,3.4f),
                Direction=new(.4f,-1,.1f),Spread=20,InitialVelocityMin=.16f,InitialVelocityMax=.34f,Gravity=new(.03f,-.05f,.01f),AngularVelocityMin=-120,AngularVelocityMax=120,AngleMin=0,AngleMax=360,ScaleAmountMin=.7f,ScaleAmountMax=1.2f,
                Mesh=new QuadMesh{Size=new(.045f,.030f)},CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,MaterialOverride=new StandardMaterial3D{AlbedoColor=new("f3c3d2"),BillboardMode=BaseMaterial3D.BillboardModeEnum.Particles,CullMode=BaseMaterial3D.CullModeEnum.Disabled,Roughness=1}});
    }

    // ---- The land ----
    private static float Height(float x,float z)
    {
        float away=new Vector2(x,(z+1)*1.05f).Length(),hill=Mathf.SmoothStep(8.5f,26,away)*(3.1f+1.5f*Mathf.Sin(x*.21f+1)+1.2f*Mathf.Cos(z*.17f+x*.09f));if(z>4)hill*=Mathf.SmoothStep(22,6,z);
        return -.085f+hill+.02f*Mathf.Sin(x*1.3f)*Mathf.Cos(z*1.1f)*Mathf.SmoothStep(4.6f,6,Mathf.Max(Mathf.Abs(x),Mathf.Abs(z)));
    }
    private static void Ground(Node3D root)
    {
        // Close together in the middle, wide apart on the hills.
        const int n=130;float Line(int i){float t=i/(float)n*2-1;return 7.5f*t+29*t*t*t;}
        var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);
        for(int j=0;j<=n;j++)for(int i=0;i<=n;i++){float x=Line(i),z=Line(j)-1;s.AddVertex(new(x,Height(x,z),z));}
        for(int j=0;j<n;j++)for(int i=0;i<n;i++){int a=j*(n+1)+i,b=a+n+1;foreach(int k in new[]{a,a+1,b,a+1,b+1,b})s.AddIndex(k);}
        s.GenerateNormals();
        var skin=Skin("""
            vec2 p=at.xz+vec2(100.0,0.0);float n=noise(at*.55),f=noise(at*9.0),ff=noise(at*31.0);
            vec3 grass=mix(vec3(.20,.33,.11),vec3(.37,.50,.19),n*.55+f*.3+ff*.15);
            // Raked sand round the floor: long lines that follow its edge.
            vec2 q=abs(p-vec2(0.0,-.6))-vec2(4.35,3.75);float out_=length(max(q,0.0))+min(max(q.x,q.y),0.0);float wave=.13*sin(p.x*1.5+1.0)+.12*sin(p.y*1.9);
            float court=smoothstep(1.95,1.80,out_+wave);float line=.5+.5*sin(out_*58.0+1.2*sin(p.x*.9)*sin(p.y*.8));
            vec3 sand=mix(vec3(.67,.62,.51),vec3(.78,.74,.63),ff*.6+f*.4)*(.84+.16*line);
            ALBEDO=mix(grass,sand,court);
            """);
        root.AddChild(new MeshInstance3D{Name="KarateGround",Mesh=s.Commit(),MaterialOverride=skin,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
    }
    // The floor of the court: boards of polished wood in a frame of stone, with a low red rail at both sides.
    private static void Deck(Node3D root,Node3D still,Material stone,Material wood,Material red,Material cap)
    {
        root.AddChild(new MeshInstance3D{Name="ShrineGroundFloor",Mesh=new BoxMesh{Size=new(8.5f,.10f,7.3f)},Position=new(0,Floor-.05f,-.6f),MaterialOverride=Skin("""
            float row=at.z/.235+20.0,board=floor(row),shift=fract(sin(board*12.9898)*43758.5),length_=1.9,along=at.x/length_+shift*3.0+20.0,piece=floor(along);
            float own=fract(sin(board*7.13+piece*31.7)*2713.3),grain=noise(vec3(at.x*2.4+own*40.0,at.z*34.0,own*9.0)),fine=noise(vec3(at.x*9.0,at.z*95.0,3.0)),worn=noise(at*.8+4.0);
            vec3 honey=mix(vec3(.43,.25,.13),vec3(.62,.40,.22),grain*.55+own*.45);honey*=.92+.13*fine;honey=mix(honey,honey*1.12,worn);
            float seam=min(fract(row),1.0-fract(row))*.235,end=min(fract(along),1.0-fract(along))*length_;
            ALBEDO=honey*mix(.42,1.0,smoothstep(.0,.007,min(seam,end)));ROUGHNESS=.40+.18*fine;SPECULAR=.42;
            """,local:true)});
        foreach(int side in new[]{-1,1})
        {
            Box(still,new(side*4.36f,Floor-.02f,-.6f),new(.24f,.17f,7.76f),stone);Box(still,new(0,Floor-.02f,-.6f+side*3.76f),new(8.5f,.17f,.24f),stone);
            for(int i=0;i<=7;i++){bool end=i is 0 or 7;var foot=new Vector3(side*4.12f,Floor,-4.05f+i*.86f);Post(still,foot,end ? .46f : .34f,end ? .036f : .026f,red,0,12);if(end)Turned(still,new[]{(0f,0f),(.042f,0),(.042f,.030f),(.028f,.040f),(.038f,.075f),(.020f,.115f),(0,.135f)},foot+Vector3.Up*.46f,cap,14);}
            Box(still,new(side*4.12f,Floor+.33f,-1.04f),new(.05f,.04f,6.02f),red);Box(still,new(side*4.12f,Floor+.18f,-1.04f),new(.028f,.028f,6.02f),red);
        }
        for(int i=0;i<5;i++)Box(still,new(.06f*Mathf.Sin(i*2.1f),-.075f,3.62f+i*.46f),new(1.25f-.08f*(i%2),.07f,.36f),stone,.05f*Mathf.Sin(i*3f));
    }

    // ---- The platform ----
    private static void Platform(Node3D root,Material stone,Material wood,Material gold)
    {
        const float half=TamagochiKarate.HalfExtent;
        Box(root,new(0,-.12f,0),new(2.86f,.22f,2.86f),stone);Box(root,new(0,.115f,0),new(2.44f,.27f,2.44f),wood);
        foreach(int side in new[]{-1,1})
        {
            Box(root,new(side*(half+.02f),.205f,0),new(.075f,.115f,2.515f),wood);Box(root,new(0,.205f,side*(half+.02f)),new(2.515f,.115f,.075f),wood);
            foreach(int other in new[]{-1,1}){Box(root,new(side*(half+.02f),.205f,other*(half+.02f)),new(.095f,.130f,.095f),gold);Box(root,new(side*1.22f,-.0f,other*1.22f),new(.13f,.30f,.13f),wood);}
        }
        // Eight mats of rush with bands of cloth; the red band is the border of the ring.
        root.AddChild(new MeshInstance3D{Name="ShrineGroundTatami",Mesh=new BoxMesh{Size=new(2.40f,.028f,2.40f)},Position=new(0,.262f,0),MaterialOverride=Skin("""
            vec2 p=at.xz+vec2(1.2);vec2 mat=vec2(mod(p.x,.6),mod(p.y,1.2));float odd=mod(floor(p.x/.6)+floor(p.y/1.2),2.0),side=min(mat.x,.6-mat.x),end=min(mat.y,1.2-mat.y);
            float weave=.5+.5*sin(p.y*430.0),straw=noise(vec3(p.x*46.0,p.y*5.0,1.0)),worn=noise(at*2.2);
            vec3 rush=mix(vec3(.45,.48,.27),vec3(.57,.57,.35),straw*.55+worn*.45)*(.95+.05*weave)*mix(.94,1.03,odd);
            vec3 cloth=mix(vec3(.10,.17,.15),vec3(.45,.38,.18),step(.80,sin(p.y*92.0)*sin(side*320.0)));
            rush=mix(rush,cloth,smoothstep(.030,.027,side));rush*=mix(.70,1.0,smoothstep(.0,.010,end));
            vec2 c=abs(at.xz);float rim=max(c.x,c.y);rush=mix(rush,vec3(.60,.13,.10)*(.9+.1*weave),smoothstep(1.075,1.080,rim)*smoothstep(1.150,1.145,rim));
            float start=step(abs(c.x-.62),.014)*step(c.y,.17);rush=mix(rush,vec3(.86,.84,.76),start);
            float r=length(at.xz);float crest=smoothstep(.150,.146,r)*smoothstep(.126,.130,r)+smoothstep(.045,.041,length(at.xz-vec2(0.0,.045)))+smoothstep(.030,.026,length(at.xz-vec2(-.058,-.028)))+smoothstep(.030,.026,length(at.xz-vec2(.0,-.060)))+smoothstep(.030,.026,length(at.xz-vec2(.058,-.028)));
            ALBEDO=mix(rush,vec3(.60,.13,.10),clamp(crest,0.0,1.0)*.85);ROUGHNESS=.95;SPECULAR=.1;
            """,local:true)});
        // Two stone steps in front.
        Box(root,new(0,.00f,1.45f),new(.9f,.13f,.30f),stone);
    }
    // ---- The hall ----
    private static void Hall(Node3D root,Material stone,Material red,Material wood,Material pale,Material dark,Material gold)
    {
        var hall=new Node3D{Name="Dojo",Position=new(0,0,-5.75f)};root.AddChild(hall);
        Box(hall,new(0,.06f,0),new(6.3f,.34f,2.9f),stone);Box(hall,new(0,.27f,0),new(6.0f,.10f,2.7f),pale);for(int i=0;i<2;i++)Box(hall,new(0,.02f+i*.11f,1.62f-i*.14f),new(1.5f,.13f,.26f),i==1 ? pale : stone);
        float[] posts={-2.75f,-1.62f,1.62f,2.75f};
        foreach(float x in posts){Turned(hall,new[]{(0f,0f),(.125f,0),(.125f,.05f),(.09f,.08f),(0,.08f)},new(x,.31f,1.15f),dark,16);Post(hall,new(x,.36f,1.15f),1.62f,.075f,red,0,18);Post(hall,new(x,.32f,-1.15f),1.7f,.07f,wood);Box(hall,new(x,1.99f,0),new(.11f,.12f,2.9f),wood);foreach(int side in new[]{-1,1})Box(hall,new(x+side*.15f,1.88f,1.15f),new(.20f,.07f,.09f),red);}
        Box(hall,new(0,1.96f,1.15f),new(6.0f,.13f,.12f),red);Box(hall,new(0,1.76f,1.15f),new(5.7f,.06f,.07f),red);
        // Paper windows with a warm light behind them, and an open middle with a dark back wall.
        var paper=Skin("vec2 q=at.xy;float fibre=noise(at*vec3(9.0,26.0,1.0));ALBEDO=mix(vec3(.80,.72,.56),vec3(.90,.84,.70),fibre);EMISSION=vec3(.42,.27,.12)*(.55+.45*noise(at*1.3));");
        foreach(int side in new[]{-1,1})
        {
            float middle=side*2.18f;Box(hall,new(middle,.56f,.42f),new(1.10f,.50f,.06f),wood);Box(hall,new(middle,1.26f,.41f),new(1.10f,.92f,.03f),paper);Box(hall,new(middle,1.84f,.42f),new(1.16f,.22f,.06f),wood);
            for(int i=0;i<=4;i++)Box(hall,new(middle-.55f+i*.275f,1.26f,.435f),new(i%4==0 ? .05f : .022f,.94f,.035f),wood);for(int i=0;i<=3;i++)Box(hall,new(middle,.81f+i*.30f,.435f),new(1.12f,i%3==0 ? .045f : .020f,.035f),wood);
            Box(hall,new(side*1.55f,1.13f,-.35f),new(.07f,1.66f,1.6f),wood);Box(hall,new(side*2.92f,1.13f,-.35f),new(.07f,1.66f,1.6f),wood);
            // Lamps of paper under the eaves.
            var glow=new StandardMaterial3D{AlbedoColor=new("d94a38"),EmissionEnabled=true,Emission=new("e8532c"),EmissionEnergyMultiplier=.42f,Roughness=.85f};
            foreach(float x in new[]{side*1.32f,side*2.18f}){var at=new Vector3(x,1.42f,1.42f);Turned(hall,new[]{(0f,0f),(.06f,0),(.105f,.05f),(.122f,.14f),(.105f,.23f),(.06f,.28f),(0,.28f)},at,glow,20);foreach(float y in new[]{-.012f,.27f})Turned(hall,new[]{(0f,0f),(.064f,0),(.064f,.022f),(0,.022f)},at+Vector3.Up*y,dark,16);Post(hall,at+Vector3.Up*.29f,.26f,.006f,dark,0,6);Post(hall,at+Vector3.Down*.10f,.09f,.012f,gold,0,6);}
            // The rail of the veranda.
            Box(hall,new(side*2.18f,.66f,1.15f),new(1.10f,.035f,.04f),red);Box(hall,new(side*2.18f,.50f,1.15f),new(1.10f,.025f,.03f),red);
        }
        Box(hall,new(0,1.13f,-1.10f),new(6.0f,1.7f,.06f),wood);Box(hall,new(0,1.12f,-1.02f),new(3.0f,1.62f,.04f),Skin("ALBEDO=mix(vec3(.27,.17,.11),vec3(.36,.24,.15),noise(at*vec3(16.0,2.0,16.0)));"));
        // The altar: a scroll with the crest and the golden Pet before it.
        Box(hall,new(0,.42f,-.62f),new(1.5f,.20f,.62f),dark);Box(hall,new(0,.535f,-.62f),new(1.56f,.03f,.68f),gold);
        foreach(int side in new[]{-1,1}){Box(hall,new(side*.98f,1.18f,-.98f),new(.46f,1.12f,.02f),Plain(side<0 ? "a93029" : "30507c",.95f));Box(hall,new(side*.98f,1.18f,-.968f),new(.36f,.92f,.02f),Plain("eadfc6",.95f));Turned(hall,new[]{(0f,0f),(.105f,0),(.105f,.016f),(0,.016f)},new(side*.98f,1.30f,-.955f),Plain(side<0 ? "a93029" : "30507c",.95f),24).Rotation=new(Mathf.Pi/2,0,0);foreach(float y in new[]{.60f,1.76f}){var rod=Post(hall,new(side*.98f-.27f,y,-.965f),.54f,.018f,dark,-Mathf.Pi/2,8);rod.Position=new(side*.98f,y,-.965f);}}
        Turned(hall,new[]{(0f,0f),(.27f,0),(.30f,.05f),(.24f,.08f),(.26f,.12f),(0,.12f)},new(0,.55f,-.60f),gold,24);Statue(hall,new(0,.665f,-.60f),0,1.45f,"karate_meditate",true);
        // The board over the entrance.
        Box(hall,new(0,1.81f,1.27f),new(2.14f,.36f,.06f),gold);Box(hall,new(0,1.81f,1.285f),new(2.06f,.29f,.06f),dark);
        hall.AddChild(new Label3D{Text="TAMAGOCHI KARATE",Position=new(0,1.81f,1.32f),FontSize=64,PixelSize=.0029f,OutlineSize=0,Modulate=new("f0cb74")});
        Rope(hall,new(-1.55f,1.80f,1.24f),new(-1.12f,1.74f,1.24f),.05f,1,.01f);Rope(hall,new(1.12f,1.74f,1.24f),new(1.55f,1.80f,1.24f),.05f,1,.01f);
        Drum(hall,new(-1.98f,.32f,.86f),red,wood,gold);Gong(hall,new(1.98f,.32f,.86f),red,gold);
        // The roof: long eaves turned up at the corners, rows of tiles, a heavy ridge.
        var tiles=Skin("float row=fract(at.x*5.2),n=noise(at*3.0);float round_=sin(row*3.14159);float step_=fract(at.z*4.6);vec3 blue=mix(vec3(.13,.21,.25),vec3(.24,.34,.38),n*.4+round_*.6);ALBEDO=blue*(.72+.28*smoothstep(.0,.25,step_));ROUGHNESS=.55;SPECULAR=.35;");
        hall.AddChild(new MeshInstance3D{Name="DojoRoof",Mesh=Roof(7.5f,2.15f,2.0f,1.15f,.16f),Position=new(0,2.02f,0),MaterialOverride=tiles});
        for(int i=0;i<29;i++)Box(hall,new(-3.36f+i*.24f,2.02f,1.72f),new(.05f,.05f,.52f),wood);
        Box(hall,new(0,3.20f,0),new(7.1f,.20f,.24f),dark);Box(hall,new(0,3.32f,0),new(7.3f,.06f,.32f),dark);foreach(int side in new[]{-1,1}){Turned(hall,new[]{(0f,0f),(.16f,0),(.19f,.10f),(.10f,.26f),(.03f,.42f),(0,.44f)},new(side*3.55f,3.28f,0),gold,18);}
    }
    private static void Drum(Node3D root,Vector3 at,Material red,Material wood,Material gold)
    {
        var drum=new Node3D{Position=at,Rotation=new(0,.25f,0)};root.AddChild(drum);
        foreach(int side in new[]{-1,1}){Box(drum,new(side*.20f,.13f,0),new(.045f,.28f,.045f),red,0,side*.12f);Box(drum,new(side*.13f,.02f,0),new(.30f,.035f,.30f),red);}
        var body=Turned(drum,new[]{(0f,-.17f),(.150f,-.17f),(.185f,-.08f),(.195f,0),(.185f,.08f),(.150f,.17f),(0,.17f)},new(0,.36f,0),wood,24);body.Rotation=new(Mathf.Pi/2,0,0);
        foreach(int side in new[]{-1,1}){var skin=Turned(drum,new[]{(0f,0f),(.152f,0),(.152f,.012f),(0,.012f)},new(0,.36f,side*.168f),Plain("e9dcc0",.9f),24);skin.Rotation=new(Mathf.Pi/2,0,0);for(int i=0;i<14;i++){float a=i*Mathf.Tau/14;Box(drum,new(Mathf.Cos(a)*.157f,.36f+Mathf.Sin(a)*.157f,side*.155f),new(.016f,.016f,.016f),gold);}}
    }
    private static void Gong(Node3D root,Vector3 at,Material red,Material gold)
    {
        var gong=new Node3D{Position=at,Rotation=new(0,-.25f,0)};root.AddChild(gong);
        foreach(int side in new[]{-1,1}){Post(gong,new(side*.24f,0,0),.62f,.022f,red);Box(gong,new(side*.24f,.02f,0),new(.06f,.04f,.24f),red);}Box(gong,new(0,.62f,0),new(.62f,.045f,.045f),red);
        var disc=Turned(gong,new[]{(0f,-.012f),(.17f,-.012f),(.175f,.02f),(.150f,.012f),(.06f,.012f),(.045f,.03f),(0,.034f)},new(0,.36f,0),gold,30);disc.Rotation=new(Mathf.Pi/2,0,0);foreach(int side in new[]{-1,1})Post(gong,new(side*.09f,.50f,0),.12f,.005f,Plain("3a2a22"),0,6);
    }
    // A Pet of bronze or gold, cast from a real one in a pose of the art itself: darker in the folds, green where the rain stays.
    private static ShaderMaterial Cast(bool golden)=>golden
        ? Skin("float n=noise(at*7.0),f=noise(at*31.0);float low=smoothstep(-.9,.5,up.y);ALBEDO=mix(vec3(.50,.29,.07),vec3(.93,.68,.24),low*.75+n*.25)*(.94+.10*f);METALLIC=.12;ROUGHNESS=.42;SPECULAR=.45;EMISSION=vec3(.10,.06,.012);")
        : Skin("float n=noise(at*4.0),f=noise(at*26.0);float low=smoothstep(-.9,.7,up.y);vec3 bronze=mix(vec3(.24,.15,.09),vec3(.66,.45,.24),low*.75+f*.25);float green=smoothstep(.48,.76,n*.75+f*.25+.12*(1.0-low));ALBEDO=mix(bronze,vec3(.27,.46,.38),green*.72);METALLIC=.15;ROUGHNESS=mix(.40,.85,green);SPECULAR=.5;");
    private static void Statue(Node3D root,Vector3 at,float yaw,float size,string pose,bool golden)
    {
        var place=new Node3D{Name="CastPet",Position=at,Rotation=new(0,yaw,0),Scale=Vector3.One*size};root.AddChild(place);var art=(ImportedTamagochi)GardenEgg.BuildTamagochiArt(place,new PetState{Run=100},"White");
        ImportedTamagochi.CastPose(art,pose);art.ProcessMode=Node.ProcessModeEnum.Disabled;var skin=Cast(golden);var eye=Plain(golden ? "5a3a12" : "20160f",.5f);
        foreach(var mesh in art.FindChildren("*","MeshInstance3D",true,false).Cast<MeshInstance3D>())mesh.MaterialOverride=mesh.Name.ToString().Contains("Eye",StringComparison.Ordinal) || mesh.Name.ToString().Contains("Pupil",StringComparison.Ordinal) ? eye : skin;
        if(art.FindChild(NodeNames.MoodOrb,true,false) is Node3D orb)orb.Hide();
    }
    // Two guardians keep the court, one in the middle of a kick, one of a blow, on steps of stone with a bronze plate.
    private static void Guardian(Node3D root,Vector3 at,float yaw,string pose,Material stone)
    {
        var base_=new Node3D{Position=at,Rotation=new(0,yaw,0)};root.AddChild(base_);
        Box(base_,new(0,.05f,0),new(.92f,.12f,.92f),stone);Box(base_,new(0,.24f,0),new(.70f,.30f,.70f),stone);Box(base_,new(0,.42f,0),new(.80f,.07f,.80f),stone);
        Box(base_,new(0,.24f,.352f),new(.40f,.17f,.02f),Plain("7c5a2c",.45f));Box(base_,new(0,.24f,.360f),new(.35f,.12f,.02f),Plain("a87f42",.4f));
        Rope(base_,new(-.36f,.36f,.40f),new(.36f,.36f,.40f),.045f,2,.02f);Statue(base_,new(0,.455f,0),0,1.75f,pose,false);
    }
    private static void Lamp(Node3D root,Vector3 at,float size,Material stone){var fire=StoneLantern(root,at,size,stone,false);fire.AlbedoColor=new("f1d9a4");fire.EmissionEnergyMultiplier=.55f;}
    private static void Bench(Node3D root,Vector3 at,float yaw,Material wood)
    {
        var bench=new Node3D{Position=at,Rotation=new(0,yaw,0)};root.AddChild(bench);Box(bench,new(0,.10f,0),new(1.35f,.045f,.42f),wood);foreach(int side in new[]{-1,1})Box(bench,new(side*.52f,.03f,0),new(.06f,.12f,.34f),wood);
        foreach(int side in new[]{-1,1})Turned(bench,new[]{(0f,0f),(.15f,0),(.165f,.02f),(.15f,.045f),(0,.05f)},new(side*.33f,.122f,0),Plain(side<0 ? "8e3b46" : "3c5577",.95f),20);
    }
    // A tall flag of cloth that moves a little in the wind.
    private static void Banner(Node3D root,Vector3 at,string colour,Material dark,float phase)
    {
        var flag=new Node3D{Name="KarateBanner",Position=at};root.AddChild(flag);Post(flag,Vector3.Zero,2.45f,.022f,dark);Box(flag,new(.20f,2.38f,0),new(.46f,.022f,.022f),dark);
        var c=new Color(colour);var cloth=new ShaderMaterial{Shader=new Shader{Code="""
            shader_type spatial;render_mode cull_disabled;uniform vec3 dye : source_color;uniform float phase;
            void vertex(){float free=UV.x;VERTEX.z+=free*(.035*sin(TIME*1.9+phase+VERTEX.y*3.2)+.02*sin(TIME*3.1+phase*2.0+VERTEX.y*6.0));}
            void fragment(){vec2 q=(UV-vec2(.5,.24))*vec2(.40,1.9);float r=length(q);float mark=smoothstep(.140,.134,r)*smoothstep(.108,.114,r)+smoothstep(.062,.056,r);
                float band=step(.90,UV.y)*step(UV.y,.93)+step(UV.y,.06)*step(.03,UV.y);ALBEDO=mix(dye*(.92+.08*sin(UV.y*190.0)),vec3(.90,.86,.76),clamp(mark+band,0.0,1.0));ROUGHNESS=.95;SPECULAR=.1;}
            """}};cloth.SetShaderParameter("dye",c);cloth.SetShaderParameter("phase",phase);
        flag.AddChild(new MeshInstance3D{Mesh=new PlaneMesh{Size=new(.40f,1.9f),SubdivideDepth=16,SubdivideWidth=4,Orientation=PlaneMesh.OrientationEnum.Z},Position=new(.225f,1.40f,0),MaterialOverride=cloth});
    }

    // ---- What grows ----
    // A cherry tree: crooked boughs and soft clouds of small petals, lit as round shapes and darker below.
    private static (Mesh Trunk,Mesh Crown) Cherry(int seed)
    {
        var random=new RandomNumberGenerator{Seed=(ulong)seed};var bark=new SurfaceTool();bark.Begin(Mesh.PrimitiveType.Triangles);var bloom=new SurfaceTool();bloom.Begin(Mesh.PrimitiveType.Triangles);var clouds=new List<(Vector3 At,float Size)>();
        void Bough(Vector3 from,Vector3 way,float length,float thick,int depth)
        {
            var at=from;const int parts=5;for(int i=0;i<parts;i++){way=(way+new Vector3(random.RandfRange(-.32f,.32f),random.RandfRange(-.10f,.22f),random.RandfRange(-.32f,.32f))).Normalized();var next=at+way*length/parts;NatureModels.Tube(bark,at,next,thick*(1-i*.11f),thick*(1-(i+1)*.11f),depth==0 ? 10 : 6);at=next;
                if(depth==1 && i==3)clouds.Add((at+Vector3.Up*.1f,random.RandfRange(.42f,.56f)));}
            if(depth==2){clouds.Add((at,random.RandfRange(.46f,.70f)));return;}
            int arms=depth==0 ? 4 : 3;float turn=random.Randf()*Mathf.Tau;for(int i=0;i<arms;i++){float a=turn+i*Mathf.Tau/arms+random.RandfRange(-.3f,.3f);Bough(at,(way*.55f+new Vector3(Mathf.Cos(a),random.RandfRange(.10f,.45f),Mathf.Sin(a))).Normalized(),length*random.RandfRange(.62f,.80f),thick*.52f,depth+1);}
        }
        Bough(Vector3.Down*.15f,new(random.RandfRange(-.25f,.25f),1,random.RandfRange(-.2f,.2f)),1.5f,.15f,0);for(int i=0;i<5;i++){float a=i*Mathf.Tau/5+.3f;NatureModels.Tube(bark,new(0,.16f,0),new(Mathf.Cos(a)*.42f,-.06f,Mathf.Sin(a)*.42f),.10f,.02f,6);}
        foreach(var (centre,size) in clouds)Cloud(bloom,random,centre,new(size,size*.72f,size),340,.062f);
        bark.GenerateNormals();return(bark.Commit(),bloom.Commit());
    }
    // A cloud of leaves or petals whose light is that of a round body.
    private static void Cloud(SurfaceTool mesh,RandomNumberGenerator random,Vector3 centre,Vector3 size,int count,float leaf)
    {
        for(int i=0;i<count;i++)
        {
            var way=new Vector3(random.RandfRange(-1,1),random.RandfRange(-1,1),random.RandfRange(-1,1));if(way.LengthSquared() is <.01f or >1){i--;continue;}
            way=way.Normalized();float deep=Mathf.Pow(random.Randf(),.35f);var at=centre+way*size*deep;var normal=(way+new Vector3(random.RandfRange(-.5f,.5f),random.RandfRange(-.3f,.6f),random.RandfRange(-.5f,.5f))).Normalized();
            var u=normal.Cross(Mathf.Abs(normal.Y)>.9f ? Vector3.Right : Vector3.Up).Normalized().Rotated(normal,random.Randf()*Mathf.Tau)*leaf*random.RandfRange(.75f,1.3f);var v=normal.Cross(u)*.72f;
            float light=(.70f+.22f*(way.Y*.5f+.5f)+.10f*random.Randf())*(.72f+.28f*deep);var tint=new Color(light,light*random.RandfRange(.90f,1.02f),light);
            foreach(var (p,uv) in new[]{(at-u,new Vector2(0,.5f)),(at+v,new(.5f,1)),(at+u,new(1,.5f)),(at-u,new(0,.5f)),(at+u,new(1,.5f)),(at-v,new(.5f,0))}){mesh.SetColor(tint);mesh.SetUV(uv);mesh.SetNormal((way+normal*.35f).Normalized());mesh.AddVertex(p);}
        }
    }
    private static void Plants(Node3D root,RandomNumberGenerator random,Material stone)
    {
        var models=new NatureModels(root,200);var bark=Skin("float n=noise(at*3.0),f=noise(at*vec3(14.0,30.0,14.0));ALBEDO=mix(vec3(.20,.14,.13),vec3(.38,.29,.26),n*.5+f*.5);");
        var trees=new[]{Cherry(31),Cherry(58),Cherry(77)};var pinks=new[]{"f3bccd","f8d3dc","eea6bf"}.Select(c=>NatureModels.Foliage(new(c))).ToArray();
        Vector3 On(float x,float z,float up=0)=>new(x,Height(x,z)+up,z);
        void Tree(float x,float z,float size,int kind,float turn){var pose=new Transform3D(Basis.FromEuler(new(0,turn,0)).Scaled(Vector3.One*size),On(x,z));models.Instance("KarateSakuraTrunk"+kind%3,trees[kind%3].Trunk,bark,pose);models.Instance("KarateSakuraBlossom"+kind%3,trees[kind%3].Crown,pinks[kind%3],pose);}
        int k=0;foreach(var p in new Vector3[]{new(-5.7f,-4.0f,.90f),new(5.8f,-4.2f,.94f),new(-6.9f,-.9f,.98f),new(7.0f,-1.2f,.96f),new(-5.0f,-7.2f,1.08f),new(4.9f,-7.5f,1.1f),new(-7.8f,-4.6f,1.1f),new(7.9f,-5.0f,1.1f),new(-6.4f,3.0f,.95f),new(6.6f,2.8f,.98f),new(-9.8f,-1.0f,1.2f),new(10.0f,-1.6f,1.2f),new(-1.8f,-8.6f,1.15f),new(2.2f,-9.0f,1.2f)})Tree(p.X,p.Y,p.Z,k,k++*1.31f);
        // Bamboo and dark trees close the view behind the hall.
        var canes=Enumerable.Range(0,4).Select(i=>Bamboo(940+i)).ToArray();var cane=Cane("7c9f48");var leaves=NatureModels.Foliage(new("7aa446"));
        for(int i=0,made=0;i<900 && made<96;i++){float a=random.RandfRange(-2.75f,-.39f),r=random.RandfRange(10.2f,15.5f),x=Mathf.Cos(a)*r*1.15f,z=Mathf.Sin(a)*r-.6f;if(Mathf.Sin(x*.8f)<-.55f)continue;made++;int kind=made%4;var pose=new Transform3D(Basis.FromEuler(new(0,random.Randf()*Mathf.Tau,0)).Scaled(Vector3.One*random.RandfRange(.42f,.62f)),On(x,z));models.Instance("KarateCane"+kind,canes[kind].Cane,cane,pose);models.Instance("KarateBambooLeaves"+kind,canes[kind].Leaves,leaves,pose);}
        // Clipped bushes, grass, ferns.
        Mesh Bush(int seed){var r=new RandomNumberGenerator{Seed=(ulong)seed};var s=new SurfaceTool();s.Begin(Mesh.PrimitiveType.Triangles);Cloud(s,r,new(0,.24f,0),new(.44f,.30f,.44f),520,.050f);return s.Commit();}
        var bushes=new[]{Bush(5),Bush(6)};var greens=new[]{NatureModels.Foliage(new("5f8c3c")),NatureModels.Foliage(new("c7587f"))};var core=NatureModels.Stiff(new("35502a"));k=0;
        foreach(var p in new Vector3[]{new(-5.2f,-5.3f,1.1f),new(5.3f,-5.4f,1.15f),new(-6.1f,-4.4f,.85f),new(6.2f,-4.2f,.85f),new(-6.6f,-2.6f,1.1f),new(6.7f,-3.0f,1.1f),new(-6.7f,.6f,.95f),new(6.7f,-.5f,1),new(-6.4f,3.4f,1.1f),new(6.3f,3.2f,1.1f),new(-4.1f,-6.2f,.9f),new(4.2f,-6.3f,.95f)}){int kind=k++%3==1 ? 1 : 0;models.Instance("KarateBush"+kind,bushes[kind],greens[kind],new(Basis.FromEuler(new(0,k*1.7f,0)).Scaled(Vector3.One*p.Z),On(p.X,p.Y,-.03f)));models.Instance("KarateBushCore",new SphereMesh{Radius=.36f,Height=.52f,RadialSegments=14,Rings=8},core,new(Basis.Identity.Scaled(Vector3.One*p.Z),On(p.X,p.Y,.20f*p.Z)));}
        var blades=NatureModels.Foliage(new("5c8a35"));for(int i=0;i<620;i++){float x=random.RandfRange(-11,11),z=random.RandfRange(-11,8);bool sand=Mathf.Abs(x)<6.1f && z is >-7.6f and <5.1f;if(sand)continue;models.Instance("KarateGrass",NatureModels.Understory(0),blades,new(Basis.FromEuler(new(0,random.Randf()*Mathf.Tau,0)).Scaled(Vector3.One*random.RandfRange(.35f,.75f)),On(x,z,-.01f)));}
        // Stones that stand in the sand by threes, as in a garden of raked sand, and a line of them where the grass begins.
        var rocks=Enumerable.Range(0,4).Select(i=>NatureModels.Rock(610+i)).ToArray();
        foreach(var p in new Vector3[]{new(-5.35f,-1.7f,.40f),new(-5.75f,-1.15f,.24f),new(-5.15f,-.95f,.17f),new(5.40f,-2.3f,.36f),new(5.80f,-1.7f,.27f),new(5.25f,.25f,.30f),new(5.65f,.65f,.18f),new(-5.45f,1.75f,.28f),new(-5.10f,2.2f,.17f)})models.Instance("KarateRocks"+(int)(p.Z*100)%4,rocks[(int)(p.Z*100)%4],stone,new(Basis.FromEuler(new(.04f,p.X*1.7f,.03f)).Scaled(new(p.Z,p.Z*1.15f,p.Z*.82f)),On(p.X,p.Y,p.Z*.30f)));
        // Fallen petals on the grass, the sand and the boards.
        var petal=new QuadMesh{Size=new(.050f,.034f),Orientation=PlaneMesh.OrientationEnum.Y};var pink=new StandardMaterial3D{AlbedoColor=new("efb9ca"),Roughness=.95f,CullMode=BaseMaterial3D.CullModeEnum.Disabled};
        for(int i=0;i<520;i++){float x=random.RandfRange(-6.5f,6.5f),z=random.RandfRange(-5.5f,4);if(Mathf.Abs(x)<1.45f && Mathf.Abs(z)<1.45f || Mathf.Abs(x)<3.2f && z<-4.2f)continue;models.Instance("MeadowDetailPetals",petal,pink,new(Basis.FromEuler(new(random.RandfRange(-.12f,.12f),random.Randf()*Mathf.Tau,random.RandfRange(-.12f,.12f))),new(x,Mathf.Abs(x)<4.25f && z is >-4.25f and <3.05f ? Floor+.006f : Height(x,z)+.014f,z)));}
        models.Flush();
        foreach(var node in root.GetChildren().OfType<MultiMeshInstance3D>())if(!node.Name.ToString().StartsWith("KarateRocks",StringComparison.Ordinal))node.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
    }

    // ---- The Pets of the place ----
    private static void Referee(Node3D root)
    {
        var actor=new Node3D{Name="Referee",Position=new(0,.0f,-1.75f)};root.AddChild(actor);
        // It stands on a round step of its own.
        Turned(actor,new[]{(0f,-.07f),(.33f,-.07f),(.33f,-.03f),(.28f,-.02f),(.28f,.12f),(.32f,.14f),(.32f,.19f),(0,.19f)},Vector3.Zero,Timber("4a3022","71503a"),24);
        var body=new Node3D{Name="RefereeBody",Position=new(0,.19f,0)};actor.AddChild(body);var state=new PetState{Name="Referee",Run=100};var art=(ImportedTamagochi)GardenEgg.BuildTamagochiArt(body,state,"Blue");art.Name="RefereeArt";ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);
        art.ProcessMode=Node.ProcessModeEnum.Disabled; // its paws belong to the flags (Judge), no idle gesture takes them back
        foreach(int side in new[]{-1,1})
        {
            // The foot of the stick is in the paw; the cloth hangs from its upper half, away from the head.
            var flag=new Node3D{Name=side<0 ? "RefereeFlagL" : "RefereeFlagR"};actor.AddChild(flag);GardenArt.Cylinder(flag,new(0,.10f,0),.0085f,.30f,new("d8c08a"));GardenArt.Shape(flag,new SphereMesh{Radius=.013f,Height=.026f},new(0,.255f,0),Vector3.One,new("d9a93f"));
            var cloth=GardenArt.Shape(flag,new BoxMesh(),new(side*.075f,.187f,0),new(.15f,.115f,.006f),new(side<0 ? "c8372f" : "f1ede2"));cloth.Name="Cloth";
        }
    }
    // The left flag belongs to the fighter that begins on the left and wears its colour, the right one to the other. A flag points
    // down and outwards while they fight; for the winner it goes up, for a draw both go up half way.
    internal static void Judge(Node3D root,TamagochiKarate fight,float dt)
    {
        if(root.FindChild("Referee",true,false) is not Node3D actor || actor.FindChild("RefereeArt",true,false) is not ImportedTamagochi art)return;
        float age=(actor.HasMeta("age") ? actor.GetMeta("age").AsSingle() : 0)+dt;actor.SetMeta("age",age);
        // It follows the fight with its head and body, and gives a little at the knees when it lifts a flag.
        if(art.GetParent() is Node3D body){float look=Mathf.Clamp(Mathf.Atan2((fight.A.Position.X+fight.B.Position.X)*.5f,1.75f),-.45f,.45f);body.Rotation=new(0,Mathf.LerpAngle(body.Rotation.Y,look,1-Mathf.Exp(-3*dt)),.018f*Mathf.Sin(age*1.7f));}
        foreach(int side in new[]{-1,1})
        {
            if(actor.FindChild(side<0 ? "RefereeFlagL" : "RefereeFlagR",true,false) is not Node3D flag)continue;var fighter=side<0 ? fight.A : fight.B;
            if(!flag.HasMeta("lift")){flag.SetMeta("lift",0f);if(flag.FindChild("Cloth",true,false) is MeshInstance3D cloth)cloth.MaterialOverride=GardenArt.Material(fight.A.Color==fight.B.Color ? new(side<0 ? "c8372f" : "f1ede2") : ClothOf(fighter.Color));}
            float wanted=!fight.Finished ? 0 : fight.Winner==null ? .5f : fight.Winner==fighter.Id ? 1 : 0,lift=Mathf.Lerp(flag.GetMeta("lift").AsSingle(),wanted,1-Mathf.Exp(-7*dt));flag.SetMeta("lift",lift);
            // From 118 degrees off the vertical (down, outwards) to 12 (up).
            float wave=lift*lift*.20f*Mathf.Sin(age*8.5f);float lean=Mathf.DegToRad(Mathf.Lerp(108,8,lift))+wave;bool right=art.FindChild("PaddleR",true,false) is Node3D r && actor.ToLocal(r.GlobalPosition).X*side>0;
            if(art.FindChild(right ? "PaddleR" : "PaddleL",true,false) is not Node3D paw)continue;
            var reach=ImportedTamagochi.ArmReach(art,right);if(reach is not {} arm)continue;var along=(actor.GlobalBasis*new Vector3(side*Mathf.Sin(Mathf.Lerp(1.95f,1.32f,lift)-wave),Mathf.Cos(Mathf.Lerp(1.95f,1.32f,lift)-wave),.42f-.22f*lift)).Normalized();
            ImportedTamagochi.ReachPaw(art,paw,arm.Shoulder+along*arm.Reach);
            if(ImportedTamagochi.PawTip(art,right) is {} tip){flag.Position=actor.ToLocal(tip.Lerp(arm.Shoulder,.16f));flag.Rotation=new(0,0,-side*lean);}
        }
    }
    private static Color ClothOf(string colour)=>colour switch{"White"=>new("f1ede2"),"Red"=>new("c8372f"),"Orange"=>new("e07b33"),"Yellow"=>new("e8b62e"),"Green"=>new("2f8a5b"),"Cyan"=>new("4fb9cc"),"Blue"=>new("2f55c8"),"Purple"=>new("7a4cc0"),"Pink"=>new("e58fae"),"Brown"=>new("7c5638"),"Gray"=>new("8b8f94"),"Black"=>new("2a2a30"),"Lime Green"=>new("93cc3e"),_=>new("f1ede2")};
    private static void Spectators(Node3D root)
    {
        var colours=new[]{"White","Yellow","Pink","Cyan","Lime Green","Orange"};int k=0;
        foreach(int side in new[]{-1,1})
        {
            float yaw=-side*(Mathf.Pi/2-.32f);var seat=new Basis(Vector3.Up,yaw);
            foreach(int s in new[]{-1,1})Sit(new Vector3(side*2.62f,.125f,1.55f)+seat*new Vector3(s*.33f,0,.02f),yaw);
            Sit(new(side*1.42f,.33f,-4.62f),-side*.35f);
        }
        void Sit(Vector3 at,float yaw)
        {
            var actor=new Node3D{Position=at,Rotation=new(0,yaw,0),Scale=Vector3.One*.92f};root.AddChild(actor);var art=(ImportedTamagochi)GardenEgg.BuildTamagochiArt(actor,new PetState{Run=100},colours[k++%6]);ImportedTamagochi.MeditationPose(art,0,false);
        }
    }
}
