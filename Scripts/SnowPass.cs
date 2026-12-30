using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// First Snow Pass: a white saddle between two ridges, up where the forest ends. The way winds past three cairns.
internal static class SnowPass
{
    internal static readonly Rect2 Bounds=new(-17,-29,34,54);
    internal static readonly Vector2[] Cairns={new(-6.5f,9),new(7,-4),new(-1,-21)};
    private static readonly Vector2[] Path=NatureTerrain.SmoothPath(new(0,25),new(0,18),new(-3,13),new(-6,7.6f),new(-2,2),new(5,-1.6f),new(5.6f,-7),new(0,-13),new(-1,-19),new(-1,-27));
    internal static float Height(float x,float z)
    {
        var p=new Vector2(x,z);
        float climb=6.2f*Mathf.SmoothStep(16,-22,z),roll=.22f*Mathf.Sin(x*.31f+z*.12f)+.16f*Mathf.Sin(z*.38f-x*.17f);
        foreach(var c in Cairns)roll*=1-.85f*Mathf.Exp(-p.DistanceSquaredTo(c)/9);
        roll*=Mathf.SmoothStep(21,14,z);
        float bend=2.5f*Mathf.Sin(z*.13f),side=Mathf.SmoothStep(10.5f,24,Mathf.Abs(x-bend));
        float end=Mathf.Max(Mathf.SmoothStep(25,40,z),Mathf.SmoothStep(27,46,-z)*.45f);
        return climb+roll+side*(8.5f+2.4f*Mathf.Sin(z*.21f+x*.1f))+end*6;
    }
    private static float Bed(float x,float z)=>Site.Water.Bed(x,z);
    internal static Vector3 On(Vector2 p,float up=0)=>new(p.X,Bed(p.X,p.Y)+up,p.Y);
    internal static readonly ExpeditionSite Site=new(Bounds,(x,z)=>Bed(x,z),ExpeditionSite.Dry("FirstSnowPass",Bounds,Height),
        new Vector2[]{new(-4,8),new(5,-2),new(1,-19),new(0,16),new(3,-9)},Build,new(0,.03f,18));

    internal static void Build(Node3D root)
    {
        var random=new RandomNumberGenerator { Seed=61283 };var around=new Rect2I(-46,-58,92,102);
        var ground=ExpeditionSite.Ground("""
            vec3 snow=mix(vec3(.60,.67,.77),vec3(.70,.75,.82),broad);
            vec3 rock=mix(vec3(.33,.35,.39),vec3(.46,.47,.50),fine);
            float steep=1.0-clamp(dot(normalize((INV_VIEW_MATRIX*vec4(NORMAL,0.0)).xyz),vec3(0.0,1.0,0.0)),0.0,1.0);
            base=mix(snow,rock,smoothstep(.20,.34,steep+(noise(world.xz*.9)-.5)*.16));
            base=mix(base,vec3(.48,.56,.68)*(.93+.12*fine),mask.r*.75);
            base+=vec3(.10)*step(.985,hash(floor(world.xz*26.0)))*(1.0-steep*3.0);
            """,p=>new Color(1-Mathf.SmoothStep(.35f,1.1f,NatureTerrain.PathDistance(p,new[]{Path})+.15f*Mathf.Sin(p.Y*2.1f)),0,0),around);
        NatureTerrain.BuildTile(root,Bed,around,ground,"SnowGround");
        var models=new NatureModels(root,24);var bark=GardenArt.Material(new("4b4038"));var needles=new[]{"4d6f66","5d7f74"}.Select(c=>NatureModels.Stiff(new(c))).ToArray();
        var white=new StandardMaterial3D { AlbedoColor=new("c2ccda"),Roughness=.95f };
        var pines=Enumerable.Range(0,3).Select(i=>Pine(40+i)).ToArray();var stand=new System.Collections.Generic.List<Vector2>();
        for(int i=0;i<1500 && stand.Count<170;i++)
        {
            var p=new Vector2(random.RandfRange(-38,38),random.RandfRange(-46,36));bool inside=Bounds.HasPoint(p);
            if(NatureTerrain.PathDistance(p,new[]{Path})<3.1f || Cairns.Any(c=>c.DistanceTo(p)<5) || p.Y>20 && Mathf.Abs(p.X)<6 || inside && random.Randf()>.45f || stand.Any(q=>q.DistanceSquaredTo(p)<6.5f))continue;
            stand.Add(p);int kind=random.RandiRange(0,2);float size=random.RandfRange(.75f,1.3f);var pose=new Transform3D(Basis.FromEuler(new(0,random.Randf()*Mathf.Tau,0)).Scaled(Vector3.One*size),On(p));
            models.Instance("PineWood"+kind,pines[kind].Wood,bark,pose);models.Instance("PineNeedles"+kind+i%2,pines[kind].Green,needles[i%2],pose);models.Instance("PineSnow"+kind,pines[kind].Snow,white,pose);
            if(inside)ExpeditionSite.Solid(root,new CylinderShape3D { Radius=.36f*size,Height=4 },new(Basis.Identity,On(p,2)));
            // The lowest boughs: one can brush past them, not walk through the tree.
            if(inside)Barrier.Round(root,On(p),.85f*size);
        }
        var stone=NatureModels.StoneMaterial();var rocks=Enumerable.Range(0,4).Select(i=>NatureModels.Rock(520+i)).ToArray();
        for(int i=0;i<46;i++)
        {
            var p=new Vector2(random.RandfRange(-20,20),random.RandfRange(-30,22));if(NatureTerrain.PathDistance(p,new[]{Path})<2.7f || Cairns.Any(c=>c.DistanceTo(p)<3.4f) || stand.Any(q=>q.DistanceTo(p)<1.6f))continue;
            var size=new Vector3(random.RandfRange(.5f,1.5f),random.RandfRange(.4f,1.3f),random.RandfRange(.5f,1.4f));var basis=Basis.FromEuler(new(.08f,random.Randf()*Mathf.Tau,.05f));
            models.Instance("PassRocks"+i%4,rocks[i%4],stone,new(basis.Scaled(size),On(p,size.Y*.3f)));models.Instance("RockSnow"+i%4,rocks[i%4],white,new(basis.Scaled(new(size.X*.88f,size.Y*.42f,size.Z*.88f)),On(p,size.Y*.98f)));
            ExpeditionSite.Solid(root,new CylinderShape3D { Radius=Mathf.Max(size.X,size.Z)*.95f,Height=size.Y*2.4f },new(Basis.Identity,On(p,size.Y*.3f)));
        }
        models.Flush();ExpeditionSite.Fence(root,Bounds);
        // A look-out at the top: two leaning stones and the sky between them.
        foreach(int side in new[]{-1,1})
        {
            var mesh=GardenArt.Surface(root,NatureModels.Rock(560+side),On(new(-1+side*3.4f,-25.5f),1.3f),new(.8f,2.3f,.7f),stone);mesh.Rotation=new(0,side*.5f,-side*.14f);
            ExpeditionSite.Solid(root,new CylinderShape3D { Radius=.8f,Height=4 },new(Basis.Identity,mesh.Position));GardenArt.Surface(root,NatureModels.Rock(570+side),mesh.Position+new Vector3(side*.32f,2.0f,0),new(.52f,.28f,.45f),white);
        }
        var mission=new CairnMission { Name="PlaceMission" };root.AddChild(mission);mission.BuildParts();
    }
    // A spruce in tiers, with snow lying on each of them.
    internal static (Mesh Wood,Mesh Green,Mesh Snow) Pine(int seed)
    {
        var random=new RandomNumberGenerator { Seed=(ulong)seed };var wood=new SurfaceTool();var green=new SurfaceTool();var snow=new SurfaceTool();foreach(var m in new[]{wood,green,snow})m.Begin(Mesh.PrimitiveType.Triangles);
        float tall=random.RandfRange(5.2f,7);NatureModels.Tube(wood,new(0,-.4f,0),new(0,tall*.95f,0),.22f,.03f,8);
        const int tiers=7,around=14;
        for(int i=0;i<tiers;i++)
        {
            float k=(float)i/tiers,low=.7f+k*(tall-1.1f),high=low+tall*.24f,wide=Mathf.Lerp(1.75f,.42f,k);
            void Skirt(SurfaceTool mesh,float scale,float lift,Color colour)
            {
                Vector3 Rim(int j){float a=j*Mathf.Tau/around+i,r=wide*scale*(j%2==0 ? 1 : .76f);return new(Mathf.Cos(a)*r,Mathf.Lerp(high,low,scale)+lift-(j%2==0 ? .16f : 0)*scale,Mathf.Sin(a)*r);}
                for(int j=0;j<around;j++)foreach(var v in new[]{new Vector3(0,high+lift,0),Rim(j),Rim(j+1)}){mesh.SetColor(colour);mesh.SetUV(new(.5f,.2f));mesh.AddVertex(v);}
            }
            Skirt(green,1,0,new Color(1,1,1).Darkened(.22f*(1-k)));Skirt(snow,.74f,.045f,Colors.White);
        }
        foreach(var m in new[]{wood,green,snow})m.GenerateNormals();return (wood.Commit(),green.Commit(),snow.Commit());
    }
}

// "What the mountain wants to hear". Each cairn says something that is true of one of the Pets who came along. Nothing
// but knowing them helps; the right paw warms the stone, and the storm loses its breath.
internal sealed partial class CairnMission : PlaceMission
{
    internal enum Trait { None,Timid,Curious,Kind,Restless,Solitary,Hungry,Chatty,Calm }
    internal override string Area=>WorldCatalog.SnowPass;
    internal const int Count=3;
    internal PawOnStone? Paw { get; private set; }
    internal int Misses { get; private set; }
    internal float Storm { get; private set; }=1;
    private ExpeditionTeam? team;
    private readonly Node3D[] cairns=new Node3D[Count];
    private readonly StandardMaterial3D[] warm=new StandardMaterial3D[Count];
    private readonly OmniLight3D[] lights=new OmniLight3D[Count];
    private readonly int[] wrong=new int[Count];
    private CpuParticles3D? flakes;
    private AudioStreamPlayer? wind;
    private ShaderMaterial? aurora;
    private float shine,time,ending=-1;

    // -1..1 and more: how much of it somebody has.
    internal static float Of(Trait trait,string id,PetState pet)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);var temper=TamagochiConflictPolicy.Temper(pet);float own=.10f*(TamagochiCreativeSkills.Individual(id,"cairn/"+trait)-.5f);
        return own+trait switch
        {
            Trait.Timid=>temper.Timid,Trait.Curious=>t.Curious,Trait.Kind=>t.Kindness,Trait.Restless=>.8f*t.Energetic+.3f*t.Carefree-.3f*temper.Calm,Trait.Solitary=>t.Solitude-.3f*t.Chatty,
            Trait.Hungry=>t.BigEater,Trait.Chatty=>t.Chatty-.2f*t.Solitude,Trait.Calm=>temper.Calm-.4f*t.Energetic,_=>0
        };
    }
    internal static string Says(Trait trait)=>trait switch
    {
        Trait.Timid=>"Only one of you had to be brave to come up here. For the others it was a walk.",
        Trait.Curious=>"I counted your tracks. One of you walked twice as far as the way is long.",
        Trait.Kind=>"In deep snow one of you keeps turning round to see whether the last one is still there.",
        Trait.Restless=>"I have stood still for a thousand years. Bring me the one who could not do it until noon.",
        Trait.Solitary=>"Up here nobody answers. One of you calls that peace.",
        Trait.Hungry=>"The wind smells of nothing but snow. One of you has already noticed, and is sad about it.",
        Trait.Chatty=>"It has been silent here all winter. One of you has been holding its breath since the gate.",
        _=>"The storm shakes everything that shakes. One of you it simply walks round."
    };
    private static string After(Trait trait)=>trait switch
    {
        Trait.Timid=>"{0} trembles and leaves its paw there all the same. The stone grows warm.",Trait.Curious=>"{0} has already looked behind the stone. It grows warm.",Trait.Kind=>"{0} wipes the snow off the stone first. It grows warm.",
        Trait.Restless=>"{0} keeps hopping from foot to foot. The stone almost laughs, and grows warm.",Trait.Solitary=>"{0} leans on the stone, and both are silent. It grows warm.",Trait.Hungry=>"{0} sighs for its supper. The stone understands, and grows warm.",
        Trait.Chatty=>"{0} tells the stone everything at once. It grows warm.",_=>"{0} breathes out slowly. So does the wind. The stone grows warm."
    };
    internal Trait Wants(int cairn)=>(Trait)Progress.Element("cairn-"+cairn).Value;
    internal bool Warm(int cairn)=>Progress.Completed || Progress.Element("warm-"+cairn).Value>0;
    internal int WarmCount=>Enumerable.Range(0,Count).Count(Warm);
    // Whom the cairn means among those who are here.
    internal ExpeditionCompanion? Meant(int cairn,ExpeditionTeam team)=>team.Members.OrderByDescending(m=>Of(Wants(cairn),m.Pet.Id,m.Pet.State)).FirstOrDefault();

    internal void BuildParts()
    {
        for(int i=0;i<Count;i++)
        {
            var place=new Node3D { Name="Cairn"+i,Position=SnowPass.On(SnowPass.Cairns[i]) };AddChild(place);cairns[i]=place;var stone=NatureModels.StoneMaterial();
            float[] sizes={.62f,.50f,.40f,.30f,.21f,.13f};float up=0;
            for(int k=0;k<sizes.Length;k++)
            {
                float thick=sizes[k]*.52f;var rock=GardenArt.Surface(place,NatureModels.Rock(610+i*7+k),new(.04f*Mathf.Sin(k*2.1f+i),up+thick*.8f,.04f*Mathf.Cos(k*1.7f+i)),new(sizes[k],thick,sizes[k]*.92f),stone);rock.Rotation=new(.04f*Mathf.Sin(k*3),k*1.3f,.05f*Mathf.Cos(k*2));up+=thick*1.55f;
            }
            // Between the stones it glows once somebody has touched it.
            warm[i]=new StandardMaterial3D { AlbedoColor=new("4a4a50"),EmissionEnabled=true,Emission=new("ff9a45"),EmissionEnergyMultiplier=0,Roughness=.8f };
            for(int k=0;k<4;k++)GardenArt.Surface(place,new SphereMesh { Radius=1,Height=2,RadialSegments=14,Rings=7 },new(0,.36f+k*.36f,0),new(sizes[k]*.74f,.10f,sizes[k]*.72f),warm[i]);
            lights[i]=new OmniLight3D { LightColor=new("ffa860"),OmniRange=7,LightEnergy=0,Position=new(0,1.1f,.9f),ShadowEnabled=false };place.AddChild(lights[i]);
            ExpeditionSite.Solid(place,new CylinderShape3D { Radius=.56f,Height=2 },new(Basis.Identity,Vector3.Up));
            // A flat stone leans against it, with old strokes cut into it and snow along its upper edge.
            var plate=new Node3D { Position=new(.30f,.36f,.82f),Rotation=new(-.42f,.18f,0) };place.AddChild(plate);var slab=GardenArt.Surface(plate,NatureModels.Rock(650+i),Vector3.Zero,new(.50f,.40f,.075f),stone);
            GardenArt.Surface(plate,NatureModels.Rock(660+i),new(.02f,.36f,-.01f),new(.36f,.075f,.10f),new StandardMaterial3D { AlbedoColor=new("c8d2df"),Roughness=.95f });
            Barrier.Box(place,new(.30f,0,.78f),new(.90f,.30f),.18f);
            for(int row=0;row<3;row++)for(int k=0;k<5-row%2;k++)
            {var cut=GreenhouseArt.Box(plate,new(-.23f+k*.115f+.02f*row,.16f-row*.14f,.092f),new(.014f,.085f,.012f),new("cfd6dc"));cut.Rotation=new(0,0,.55f*Mathf.Sin(k*2.3f+row*1.7f+i));}
            place.AddChild(new DiscoveryInterest { Definition=new("first-snow-pass/cairn-"+i,DiscoveryKind.Unknown,new(place.Position.X,place.Position.Y,place.Position.Z),9,1.2f,DiscoveryReaction.Inspect|DiscoveryReaction.Share,LookHeight:.8f,AreaId:WorldCatalog.SnowPass),VisibilityRoot=place });
        }
        if(DisplayServer.GetName()=="headless")return;
        flakes=new CpuParticles3D { Name="Snowfall",Amount=1400,Lifetime=5,Preprocess=5,LocalCoords=false,EmissionShape=CpuParticles3D.EmissionShapeEnum.Box,EmissionBoxExtents=new(13,.6f,13),Direction=new(1,-.55f,.25f),Spread=9,InitialVelocityMin=3,InitialVelocityMax=5,
            Gravity=Vector3.Zero,ScaleAmountMin=.5f,ScaleAmountMax=1.3f,Mesh=new QuadMesh { Size=new(.055f,.055f) },CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,
            MaterialOverride=new StandardMaterial3D { AlbedoColor=new(1,1,1,.9f),ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,BillboardMode=BaseMaterial3D.BillboardModeEnum.Particles,Transparency=BaseMaterial3D.TransparencyEnum.Alpha } };
        AddChild(flakes);
        wind=new AudioStreamPlayer { Name="PassWind",Stream=Wind(),VolumeDb=-60 };AddChild(wind);wind.Play();
        // Curtains of light far behind the pass.
        aurora=new ShaderMaterial { Shader=new Shader { Code="""
            shader_type spatial;
            render_mode unshaded, cull_disabled, blend_add, depth_draw_never, shadows_disabled, fog_disabled;
            uniform float power=0.0;
            float wave(float x,float t){ return sin(x*3.1+t*.21)*.5+sin(x*7.3-t*.33)*.28+sin(x*15.0+t*.6)*.13; }
            void vertex(){ VERTEX.z+=6.0*wave(UV.x*2.0,TIME); }
            void fragment(){
                float x=UV.x,y=1.0-UV.y,fold=.55+.45*sin(x*62.0+wave(x*2.0,TIME)*7.0+TIME*.35);
                float foot=.16+.10*wave(x*1.7+3.0,TIME*.8),up=smoothstep(foot,foot+.05,y)*exp(-(y-foot)*3.4);
                vec3 tint=mix(vec3(.18,.95,.55),vec3(.55,.35,.95),smoothstep(foot+.10,foot+.62,y));
                ALBEDO=tint*(.75+.8*fold); ALPHA=up*(.35+.65*fold)*power*smoothstep(.0,.12,x)*smoothstep(1.0,.88,x);
            }
            """ } };
        for(int i=0;i<2;i++)
            AddChild(new MeshInstance3D { Name="Aurora"+i,Mesh=new PlaneMesh { Size=new(150,46),SubdivideWidth=70,Orientation=PlaneMesh.OrientationEnum.Z },Position=new(-14+i*34,34+i*7,-86-i*16),Rotation=new(.18f,-.22f+i*.42f,0),MaterialOverride=aurora,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off });
    }
    private static AudioStreamWav Wind()
    {
        const int rate=22050;var random=new Random(5);int n=rate*8;var data=new float[n];float a=0,b=0;
        for(int pass=0;pass<2;pass++)for(int i=0;i<n;i++){float swell=.55f+.45f*Mathf.Sin(Mathf.Tau*i/n*2)*Mathf.Sin(Mathf.Tau*i/n+.7f),cut=.02f+.05f*swell;a+=((float)random.NextDouble()*2-1-a)*cut;b+=(a-b)*cut*2;data[i]=(a-b)*(.4f+swell)*2.6f;}
        var bytes=new byte[n*2];for(int i=0;i<n;i++){short v=(short)(Mathf.Clamp(data[i],-1,1)*30000);bytes[i*2]=(byte)v;bytes[i*2+1]=(byte)(v>>8);}
        return new(){Format=AudioStreamWav.FormatEnum.Format16Bits,MixRate=rate,Data=bytes,LoopMode=AudioStreamWav.LoopModeEnum.Forward,LoopEnd=n};
    }
    internal override void Bind(PetState owner)
    {
        base.Bind(owner);Storm=1-(float)WarmCount/Count;shine=Progress.Completed ? 1 : 0;
    }
    // The mountain looks at who has come before it speaks: three things that single somebody out, a different one each time if it can.
    private void Listen(ExpeditionTeam team)
    {
        if(Enumerable.Range(0,Count).All(i=>Wants(i) is >Trait.None and <=Trait.Calm) || team.Members.Count==0)return;
        var random=new Random();var used=new System.Collections.Generic.List<Trait>();var meant=new System.Collections.Generic.List<string>();
        for(int i=0;i<Count;i++)
        {
            var best=Enum.GetValues<Trait>().Where(t=>t!=Trait.None && !used.Contains(t)).Select(t=>
            {
                var order=team.Members.OrderByDescending(m=>Of(t,m.Pet.Id,m.Pet.State)).ToArray();float first=Of(t,order[0].Pet.Id,order[0].Pet.State),second=order.Length>1 ? Of(t,order[1].Pet.Id,order[1].Pet.State) : first-1;
                return (Trait:t,Pet:order[0].Pet.Id,Worth:Math.Min(first-second,.7f)+.4f*first-(meant.Contains(order[0].Pet.Id) ? .9f : 0)+.12f*random.NextSingle());
            }).MaxBy(t=>t.Worth);
            used.Add(best.Trait);meant.Add(best.Pet);Progress.Element("cairn-"+i).Value=(int)best.Trait;
        }
        SaveRequested();
    }
    internal void ChooseForCheck(params Trait[] traits){for(int i=0;i<Count;i++)Progress.Element("cairn-"+i).Value=(int)traits[i];}
    private int Near(Vector3 p,float far=2.6f)=>Array.FindIndex(cairns,c=>Flat(c.Position,p)<far);
    private static ExpeditionCompanion? Closest(ExpeditionTeam? team,Vector3 cairn)=>team?.Members.Where(m=>!m.Held && !m.InFlight && !m.Sleeping && m.Pet.State.CanAct && Flat(m.Body.Position,cairn)<6.5f).OrderBy(m=>Flat(m.Body.Position,cairn)).FirstOrDefault();
    internal override bool Interact(CharacterBody3D player)
    {
        int i=Near(player.Position);if(i<0)return false;
        if(Warm(i))Message("The stone is warm. The snow around it has melted a little.",5);else{Progress.Element("read-"+i).Value=1;Message("On the stone, under the snow: “"+Says(Wants(i))+"”",13);}
        return true;
    }
    internal override bool Ask(CharacterBody3D player,ExpeditionTeam team)
    {
        int i=Near(player.Position,3.4f);if(i<0 || Warm(i))return false;
        Ready(team);
        if(Closest(team,cairns[i].Position) is not {} pet){Message("Nobody is near enough. Call the Pets (Q) or carry one here.",5);return true;}
        // Somebody who only rests gets up for it.
        if(pet.Intent==ExpeditionIntent.Rest){pet.Cancel(TamagochiActionOutcome.Interrupted,"asked by the player");pet.SetIntent(ExpeditionIntent.Observe,pet.Body.Position,2);}
        asked=(pet,i,9);
        return true;
    }
    internal override string Hint(CharacterBody3D player,ExpeditionTeam? team)
    {
        int i=Near(player.Position);if(i<0)return "";
        if(Warm(i))return "E: Feel the stone";
        return "E: Brush the snow off and read"+(Closest(team,cairns[i].Position) is {} pet ? $"   |   F: Ask {pet.Pet.State.Name} to lay a paw on it" : "   |   Q: Call the Pets");
    }
    // It finishes its thought first and then comes.
    private (ExpeditionCompanion Pet,int Cairn,float Left)? asked;
    private void Remind(float dt,Vector3 player)
    {
        if(asked is not {} wish)return;
        if(Paw!.Touch(wish.Pet,wish.Cairn,cairns[wish.Cairn].Position,player)){asked=null;return;}
        asked=wish with{Left=wish.Left-dt};if(wish.Left>0)return;
        asked=null;Message(wish.Pet.Pet.State.Name+" has something else on its mind.",4);
    }
    private void Ready(ExpeditionTeam now)
    {
        if(team==now && Paw!=null)return;
        Paw?.End();asked=null;team=now;Paw=new(GetParent<Node3D>(),now.Navigation,now.Members,now.Discoveries,41);
    }
    // The paw lies on the stone.
    internal bool Answer(ExpeditionCompanion pet,int cairn)
    {
        if(team==null || Warm(cairn))return false;
        if(Meant(cairn,team)!=pet)
        {
            Misses++;wrong[cairn]++;Message(wrong[cairn]<2 ? $"{pet.Pet.State.Name} lays a paw on it. The stone stays cold." : $"The stone stays cold. {pet.Pet.State.Name} thinks of somebody else, and looks round.",7);return false;
        }
        Progress.Element("warm-"+cairn).Value=1;Progress.Restoration=(float)WarmCount/Count;Progress.Revision++;
        pet.Pet.State.History.Record(TamagochiMemoryKind.Pleasant,"warm-cairn",Area,"The cold stone knew who I am.",.9f,.8f);pet.Pet.State.EnjoyPlay(7,"cairn","cairn-"+cairn+"-"+pet.Pet.Id);
        Message(string.Format(After(Wants(cairn)),pet.Pet.State.Name),9);if(WarmCount==Count)ending=0;SaveRequested();return true;
    }
    internal override void Advance(float dt,CharacterBody3D player,ExpeditionTeam? now)
    {
        if(SaveData==null)return;
        if(now!=null && !now.Ended){Ready(now);Listen(now);}else{Paw?.End();Paw=null;team=null;}
        if(Paw!=null)Remind(dt,player.Position);
        time+=dt;Paw?.Step(dt,player.Position,this);
        if(ending>=0 && (ending+=dt)>8 && !Progress.Completed)
        {
            Progress.Completed=true;Progress.Restoration=1;Progress.Revision++;
            if(!SaveData.Expedition.AreaFlags.TryGetValue(Area,out var flags))SaveData.Expedition.AreaFlags[Area]=flags=new();flags.Add("pass-calm");
            RememberAll(team,"mountain-lights","The storm lay down, and the sky over the pass began to shine.",12);Paw?.LookUp(player.Position);
            Message("The wind lies down like an old dog. And then the sky begins to shine.",12);SaveRequested();
        }
        Storm=Mathf.MoveToward(Storm,1-(float)WarmCount/Count,dt*.12f);shine=Mathf.MoveToward(shine,Progress.Completed ? 1 : 0,dt*.12f);
        for(int i=0;i<Count;i++)
        {
            float glow=Mathf.MoveToward(warm[i].EmissionEnergyMultiplier,Warm(i) ? 1.5f+.25f*Mathf.Sin(time*1.7f+i) : 0,dt*.9f);warm[i].EmissionEnergyMultiplier=glow;lights[i].LightEnergy=glow*.85f;lights[i].Visible=glow>.01f;
        }
        if(flakes!=null)
        {
            float blow=.25f+.75f*Storm;flakes.GlobalPosition=player.GlobalPosition+new Vector3(-7*blow,6.5f,-2*blow);flakes.Direction=new Vector3(blow,-.55f,.25f*blow).Normalized();flakes.InitialVelocityMin=Mathf.Lerp(.8f,4,Storm);flakes.InitialVelocityMax=Mathf.Lerp(1.4f,7,Storm);
            flakes.Color=new(1,1,1,Mathf.Lerp(.55f,1,Storm));flakes.ScaleAmountMax=Mathf.Lerp(.7f,1.5f,Storm);
            wind!.VolumeDb=Mathf.Lerp(-34,-12,Storm);aurora!.SetShaderParameter("power",shine*Mathf.Lerp(.35f,1,Gloom));
        }
    }
    internal DiscoveryInterest Interest(int cairn)=>cairns[cairn].GetChildren().OfType<DiscoveryInterest>().First();
    internal int Wrong(int cairn)=>wrong[cairn];
    internal ExpeditionCompanion? MeantNow(int cairn)=>team==null ? null : Meant(cairn,team);
    internal float Shine=>shine;
    internal static float Gloom { get; set; } // night makes the lights stronger
    public override void _ExitTree(){Paw?.End();Paw=null;}
}

internal sealed class PawOnStone : MeadowPlay
{
    private Vector3 stone;
    private int cairn;
    private bool right;
    internal PawOnStone(Node3D world,ExpeditionNavigation nav,IReadOnlyList<ExpeditionCompanion> team,DiscoverySystem finds,int seed):base(world,nav,team,finds,seed){room=12;}
    internal bool Busy=>runners.Count>0;
    internal string Why { get; private set; }="";
    internal bool Touch(ExpeditionCompanion pet,int which,Vector3 at,Vector3 player)
    {
        if(runners.Any(r=>r.Pet==pet))return true;
        if(runners.Count>0 || pet.Busy && !pet.FollowingOrder || !pet.ReadyForDiscovery || !pet.Pet.State.CanAct || pet.Partner!=null && pet.WalkedTogether)return false;
        centre=player;var way=(pet.Body.Position-at) with{Y=0};var side=way.LengthSquared()<.01f ? Vector3.Back : way.Normalized();
        foreach(float turned in new[]{0f,.5f,-.5f,1,-1,1.7f,-1.7f,2.4f,-2.4f})
        {
            var p=at+side.Rotated(Vector3.Up,turned)*.92f;p.Y=nav.Height(p.X,p.Z)+.02f;if(!nav.Safe(p)){Why="unsafe "+p;continue;}if(nav.Plan(pet.Body,p,null,out string no).Length==0){Why=no+" "+p;continue;}
            var runner=Begin(pet,"going up to the cairn","Touch the cairn","cairn","The player asks","Wants to know what the stone says");runner.Stage=Stage.Run;runner.Spot=p;pet.Tiptoe=true;pet.UpdateGoal(p);stone=at;cairn=which;return true;
        }
        return false;
    }
    internal void LookUp(Vector3 player)
    {
        centre=player;
        foreach(var pet in team)
        {
            if(runners.Any(r=>r.Pet==pet) || pet.Held || pet.InFlight || pet.Sleeping || !pet.ReadyForDiscovery || !pet.Pet.State.CanAct)continue;
            Begin(pet,"looking at the lights","Look up","mountain-lights","The sky is shining","Has never seen anything like it").Stage=Stage.LookUp;
        }
    }
    protected override void Dropped(Runner runner){runner.Pet.Tiptoe=false;}
    internal void Step(float dt,Vector3 player,CairnMission mission)
    {
        centre=player;
        foreach(var runner in runners.ToArray())
        {
            var pet=runner.Pet;if(runner.Dropped || Broken(runner,room+6,"The player has gone on"))continue;
            runner.Time+=dt;pet.HoldSocial(6);float t=runner.Time;
            switch(runner.Stage)
            {
                case Stage.Run:
                    if(ExpeditionCompanion.Flat(pet.Body.Position,runner.Spot)<.45f || t>1 && pet.AtGoal && ExpeditionCompanion.Flat(pet.Body.Position,runner.Spot)<1.2f){Enter(runner,Stage.Smell);break;}
                    if(t>22 || pet.NavigationFailure>4)Abandon(runner,"Could not get there");break;
                case Stage.Smell: // the paw on the stone
                    pet.Face(stone,dt*5);if(t<.4f)break;Show(runner,TamagochiFindGesture.Pat,t-.4f,2.6f,dt);if(t<3)break;
                    right=mission.Answer(pet,cairn);if(right)FindSparks.Burst(mission.Interest(cairn),DiscoveryKind.Shelter,1.4f);Enter(runner,right ? Stage.Proud : Stage.Tell);break;
                case Stage.Proud:
                    pet.Face(stone,dt*3);if(t is >.1f and <.25f)Idea(runner,"♥",true);Show(runner,TamagochiFindGesture.Hug,t,3.2f,dt);if(t>3.2f){Idea(runner,null);Finish(runner,"The stone is warm",1);}break;
                case Stage.Tell: // not me
                {
                    var other=mission.Wrong(cairn)>1 && mission.MeantNow(cairn) is {} meant && meant!=pet ? meant.Body.Position : player;pet.Face(other,dt*4);Show(runner,t<2 ? TamagochiFindGesture.Shrug : TamagochiFindGesture.Gaze,t<2 ? t : t-2,2,dt);
                    if(t>3.8f)Finish(runner,"The stone stayed cold",1);break;
                }
                default:
                    pet.Face(new(pet.Body.Position.X*.5f,0,-60),dt*2);ImportedTamagochi.Attend(pet.Art,Owner(runner),pet.Body.Position+new Vector3(0,4,-6),80,action:runner.Action);
                    Show(runner,t<4 ? TamagochiFindGesture.Wonder : TamagochiFindGesture.Gaze,t<4 ? t : t-4,t<4 ? 4 : 6,dt);ImportedTamagochi.Express(pet.Art,runner,TamagochiExpression.Delighted,.3f,action:runner.Action);if(t>10)Finish(runner,"Looked at the lights",1);break;
            }
        }
        runners.RemoveAll(r=>r.Dropped);
    }
}
