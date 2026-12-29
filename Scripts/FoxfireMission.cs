using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// "The fox lights". An old red gate stands in the forest, and bamboo has grown shut behind it. Its three lanterns are
// dark: the lights have run away, and they like to be chased. One is quick, one is high, one is three. Whoever brings
// them all back and greets the gate the old way (two bows, two claps) finds the way to the Hidden Shrine.
internal sealed partial class FoxfireMission : PlaceMission
{
    internal static readonly Vector2 Gate=new(-54,54.5f);
    private const float Yaw=2.486f,Speed=5.0f,Tired=7;
    internal const int Count=3;
    internal enum Doing { Rest,Run,Spent,Home }
    internal readonly record struct Mark(string Title,Vector2 At,bool Gate);
    // What the painted map knows of it.
    internal static IReadOnlyList<Mark> OnMap { get; private set; }=Array.Empty<Mark>();
    // The quick one runs along the forest path, there and back again.
    private static readonly Vector2[] Track=NatureTerrain.SmoothPath(new(-44,50.2f),new(-35,51.6f),new(-25,53),new(-13,55.6f),new(-2,58),new(8,61),new(17,64));
    private static readonly Vector2 Clearing=new(-62,13),Round=new(-13.4f,43.5f);
    internal sealed class Light
    {
        internal Node3D Art=null!;
        internal Doing Now;
        internal Vector3 At,From;
        internal float Time,Along=.12f,Way=1,Breath,Bob;
        internal int Touched;
        internal Node3D[] Copies=Array.Empty<Node3D>();
        internal int True;
        internal float Turn,Swirl;
    }
    private readonly Light[] lights=new Light[Count];
    private readonly StandardMaterial3D[] fires=new StandardMaterial3D[Count];
    private readonly OmniLight3D[] glows=new OmniLight3D[Count];
    private readonly Vector3[] lanterns=new Vector3[Count];
    private readonly Node3D[] leaves=new Node3D[2];
    private StaticBody3D? thicket;
    private readonly Random random=new();
    private float time,opening=-1,open,told;
    internal bool Opening=>opening>=0;
    internal static Vector3 GatePlace=>On(Gate);
    private AudioStreamPlayer? sound;
    internal override string Area=>WorldCatalog.Shrine;
    internal IReadOnlyList<Light> Lights=>lights;
    internal bool Lit(int i)=>Progress.Completed || Progress.Element("light-"+i).Value>0;
    internal int LitCount=>Enumerable.Range(0,Count).Count(Lit);
    internal bool Open=>open>=1;
    internal static Vector3 On(Vector2 p,float up=0)=>new(p.X,WindfallMeadow.Water.Bed(p.X,p.Y)+up,p.Y);
    private static Vector2 Place(float x,float z)=>Gate+new Vector2(Mathf.Cos(Yaw)*x+Mathf.Sin(Yaw)*z,-Mathf.Sin(Yaw)*x+Mathf.Cos(Yaw)*z);
    internal static Vector3 Threshold=>On(Place(0,2.3f));

    internal void BuildParts()
    {
        var stone=BambooShrine.Stone();var root=new Node3D{Name="FoxGate"};AddChild(root);
        var middle=On(Gate);BambooShrine.Torii(root,middle,Yaw,3.1f,3.5f,BambooShrine.Vermilion(middle.Y),new StandardMaterial3D{AlbedoColor=new("26231f"),Roughness=.7f},tablet:true);
        BambooShrine.Rope(root,On(Place(-1.4f,.05f),2.62f) with{Y=middle.Y+2.62f},On(Place(1.4f,.05f)) with{Y=middle.Y+2.62f},.15f,4,.16f);
        foreach(int side in new[]{-1,1})BambooShrine.StoneFox(root,On(Place(side*2.75f,.55f)),Yaw-side*.3f,stone,.9f);
        var spots=new[]{Place(-3.9f,2.3f),Place(3.9f,2.3f),Place(-5.0f,.5f)};
        for(int i=0;i<Count;i++)
        {
            lanterns[i]=On(spots[i]);fires[i]=BambooShrine.StoneLantern(root,lanterns[i],1,stone);fires[i].Emission=new("8fd8ff");lanterns[i]+=Vector3.Up*1.2f;
            glows[i]=new OmniLight3D{LightColor=new("8fd0ff"),OmniRange=5,LightEnergy=0,Position=lanterns[i],ShadowEnabled=false,Visible=false};root.AddChild(glows[i]);
        }
        // The bamboo behind the gate: thick at the sides for ever, in the middle two halves that can part.
        var canes=Enumerable.Range(0,4).Select(i=>BambooShrine.Bamboo(960+i)).ToArray();var green=new[]{"6f9a3a","5a8433"}.Select(BambooShrine.Cane).ToArray();var leaf=new[]{"6f9b3b","82ad48"}.Select(c=>NatureModels.Foliage(new(c))).ToArray();
        var fixedOnes=new NatureModels(root);var chance=new RandomNumberGenerator{Seed=3311};
        for(int half=0;half<2;half++){leaves[half]=new Node3D{Name="Bamboo"+half,Position=middle};root.AddChild(leaves[half]);}
        var parting=leaves.Select(l=>new NatureModels(l)).ToArray();
        for(int i=0;i<64;i++)
        {
            float x=chance.RandfRange(-4.6f,4.6f),z=chance.RandfRange(-4.4f,-.9f);bool centre=Mathf.Abs(x)<1.5f;if(!centre && z>-1.2f && Mathf.Abs(x)<2.4f)continue;
            var at=On(Place(x,z));float size=chance.RandfRange(.62f,.86f);int kind=i%4;var basis=Basis.FromEuler(new(0,chance.Randf()*Mathf.Tau,0)).Scaled(Vector3.One*size);
            var where=centre ? parting[x<0 ? 0 : 1] : fixedOnes;if(centre)at-=middle;
            where.Instance("GateCane"+kind,canes[kind].Cane,green[i%2],new(basis,at));where.Instance("GateLeaves"+kind,canes[kind].Leaves,leaf[i%2],new(basis,at));
            if(!centre)ExpeditionSite.Solid(root,new CylinderShape3D{Radius=.14f,Height=5},new(Basis.Identity,at+Vector3.Up*2.4f));
        }
        fixedOnes.Flush();foreach(var p in parting)p.Flush();
        thicket=ExpeditionSite.Solid(root,new BoxShape3D{Size=new(3.2f,5,.7f)},new(new Basis(Vector3.Up,Yaw),On(Place(0,-.75f),2.4f)));ExpeditionSite.Solid(root,new BoxShape3D{Size=new(3.4f,5,.5f)},new(new Basis(Vector3.Up,Yaw),On(Place(0,-3.6f),2.4f)));
        root.AddChild(new DiscoveryInterest{Definition=new("hidden-shrine/gate",DiscoveryKind.Unknown,new(Threshold.X,Threshold.Y,Threshold.Z),9,1.2f,DiscoveryReaction.Inspect|DiscoveryReaction.Share,LookHeight:1.1f,AreaId:WorldCatalog.Meadow),VisibilityRoot=root,LabelHeight=1.8f,Position=Threshold});
        for(int i=0;i<Count;i++)
        {
            var light=lights[i]=new Light{Bob=i*2.1f};light.Art=Flame(true);AddChild(light.Art);
            if(i==2){light.Copies=new[]{light.Art,Flame(false),Flame(false)};AddChild(light.Copies[1]);AddChild(light.Copies[2]);light.True=0;}
            light.At=i==0 ? On(Track[0],.9f) : i==1 ? On(Clearing,2.5f) : On(Round,.9f);
        }
        if(DisplayServer.GetName()!="headless"){sound=new AudioStreamPlayer{Name="GateSound",VolumeDb=-9};AddChild(sound);}
    }
    // A cold little flame. A false one gives no light to the grass.
    private static Node3D Flame(bool real)
    {
        var flame=new Node3D{Name=real ? "FoxLight" : "FalseLight"};
        var core=new ShaderMaterial{Shader=new(){Code="""
            shader_type spatial;
            render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;
            float hash(vec2 p){return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453);}
            float noise(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*(3.0-2.0*f);return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);}
            void vertex(){ MODELVIEW_MATRIX=VIEW_MATRIX*mat4(INV_VIEW_MATRIX[0],vec4(0.0,1.0,0.0,0.0),INV_VIEW_MATRIX[2],MODEL_MATRIX[3]); }
            void fragment(){
                vec2 p=vec2(UV.x-.5,1.0-UV.y);float lick=(noise(vec2(p.x*5.0,p.y*4.0-TIME*2.6))-.5)*.20*p.y;p.x+=lick;
                float wide=.20*sqrt(clamp(p.y*3.0,0.0,1.0))*pow(clamp(1.0-p.y,0.0,1.0),.75)*1.7;
                float body=smoothstep(wide,wide*.35,abs(p.x))*smoothstep(.02,.12,p.y),heart=smoothstep(wide*.55,.0,abs(p.x))*smoothstep(.55,.12,p.y);
                float halo=exp(-14.0*dot(vec2(p.x,p.y-.33)*vec2(1.0,.8),vec2(p.x,p.y-.33)*vec2(1.0,.8)));
                ALBEDO=vec3(.10,.42,1.0)*body*1.3+vec3(.75,.95,1.0)*heart*1.2+vec3(.10,.30,.75)*halo*.55;ALPHA=clamp(body+halo*.6,0.0,1.0);
            }
            """}};
        flame.AddChild(new MeshInstance3D{Mesh=new QuadMesh{Size=new(.95f,1.15f)},Position=new(0,.16f,0),MaterialOverride=core,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off});
        if(real)flame.AddChild(new OmniLight3D{Name="Glow",LightColor=new("7fc4ff"),LightEnergy=1.5f,OmniRange=4.2f,ShadowEnabled=false});
        if(DisplayServer.GetName()!="headless")flame.AddChild(new CpuParticles3D{Amount=18,Lifetime=1.1f,LocalCoords=false,EmissionShape=CpuParticles3D.EmissionShapeEnum.Sphere,EmissionSphereRadius=.10f,Direction=Vector3.Up,Spread=35,InitialVelocityMin=.1f,InitialVelocityMax=.35f,Gravity=new(0,.25f,0),ScaleAmountMin=.4f,ScaleAmountMax=1,
            Mesh=new QuadMesh{Size=new(.05f,.05f)},CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,MaterialOverride=new StandardMaterial3D{AlbedoColor=new(.45f,.78f,1,.8f),ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,BlendMode=BaseMaterial3D.BlendModeEnum.Add,BillboardMode=BaseMaterial3D.BillboardModeEnum.Particles,Transparency=BaseMaterial3D.TransparencyEnum.Alpha}});
        return flame;
    }
    internal override void Bind(PetState owner)
    {
        base.Bind(owner);bool done=Progress.Completed;if(done)owner.Expedition.UnlockedAreas.Add(WorldCatalog.Shrine);
        open=done ? 1 : 0;opening=-1;Part();for(int i=0;i<Count;i++)if(Lit(i)){lights[i].Now=Doing.Home;foreach(var c in lights[i].Copies.Append(lights[i].Art))c.Visible=false;}
        ShowOnMap();
    }
    private void ShowOnMap()
    {
        if(!Progress.Completed && Progress.Element("read").Value==0){OnMap=Array.Empty<Mark>();return;}
        OnMap=Enumerable.Range(0,Count).Where(i=>!Lit(i)).Select(i=>new Mark("",i==2 ? Round : new(lights[i].At.X,lights[i].At.Z),false)).Append(new(Progress.Completed ? "Hidden shrine" : "Old gate",Gate,true)).ToArray();
    }
    private void Part()
    {
        float k=Mathf.SmoothStep(0,1,open);
        for(int half=0;half<2;half++)
        {
            int side=half==0 ? -1 : 1;var across=new Vector3(Mathf.Cos(Yaw),0,-Mathf.Sin(Yaw))*side;var ahead=new Vector3(Mathf.Sin(Yaw),0,Mathf.Cos(Yaw));
            leaves[half].Position=On(Gate)+across*1.45f*k;leaves[half].Basis=new Basis(ahead,-side*.20f*k);
        }
        if(open>=1 && thicket!=null){thicket.QueueFree();thicket=null;}
    }

    // ---- The keys ----
    private bool AtGate(Vector3 p)=>Flat(p,Threshold)<3.1f;
    internal override bool Interact(CharacterBody3D player)
    {
        if(!AtGate(player.Position) || opening>=0)return false;
        if(Progress.Completed)return false;
        if(LitCount==Count)
        {
            opening=0;player.Rotation=new(0,Mathf.Atan2(On(Gate).X-player.Position.X,On(Gate).Z-player.Position.Z),0);Message("Two bows. Two claps. One more bow.",4);return true;
        }
        bool first=Progress.Element("read").Value==0;Progress.Element("read").Value=1;ShowOnMap();if(first)SaveRequested();
        Message(LitCount==0 ? "On the tablet, almost washed away: “Three lights have run off from here. The first is quick, the second is high, the third is three. They do not come to somebody who waits.”"
            : $"{(Count-LitCount==1 ? "One lantern is" : "Two lanterns are")} still dark. "+Riddle(Enumerable.Range(0,Count).First(i=>!Lit(i))),12);
        return true;
    }
    private static string Riddle(int light)=>light switch
    {
        0=>"The quick one runs along the forest path east of here. It only tires when somebody keeps up with it.",
        1=>"The high one dances over the clearing in the west forest. Three times it wants to be touched, and it never comes down.",
        _=>"The third plays beside the path that leads home, with two that are not real. Two of them give no light to the grass, and a Pet is not fooled at all."
    };
    internal override bool Ask(CharacterBody3D player,ExpeditionTeam team)=>false;
    internal override string Hint(CharacterBody3D player,ExpeditionTeam? team)
    {
        var p=player.Position;
        if(AtGate(p) && opening<0 && !Progress.Completed)return LitCount==Count ? "E: Bow twice, clap twice" : "E: Read the old tablet";
        if(lights[0] is {Now:Doing.Run} quick && Flat(p,quick.At)<18)return Flat(p,quick.At)<6.5f ? "Keep up with it!" : "It is getting away. Run!";
        if(lights[0].Now==Doing.Spent && Flat(p,lights[0].At)<6)return "It is out of breath. Touch it";
        if(!Lit(1) && Flat(p,lights[1].At)<7)return $"Jump and touch it · {lights[1].Touched}/3";
        if(!Lit(2) && Flat(p,On(Round))<8)return lights[2].Swirl>0 ? "Watch closely..." : $"Touch the real one · {lights[2].Touched}/2";
        return "";
    }

    // ---- The lights ----
    internal override void Advance(float dt,CharacterBody3D player,ExpeditionTeam? team)
    {
        if(SaveData==null)return;time+=dt;told-=dt;
        for(int i=0;i<Count;i++)
        {
            bool lit=Lit(i) && lights[i].Now==Doing.Home;float glow=Mathf.MoveToward(fires[i].EmissionEnergyMultiplier,lit ? 1.9f+.35f*Mathf.Sin(time*3.1f+i*2) : 0,dt*2.4f);
            fires[i].EmissionEnergyMultiplier=glow;glows[i].LightEnergy=glow*.55f;glows[i].Visible=glow>.02f;
        }
        Quick(lights[0],dt,player,team);High(lights[1],dt,player,team);Three(lights[2],dt,player,team);
        for(int i=0;i<Count;i++)if(lights[i].Now==Doing.Home && lights[i].Art.Visible)FlyHome(i,dt);
        if((time%1)<dt)ShowOnMap();
        if(opening>=0)
        {
            float before=opening;opening+=dt;foreach(float clap in new[]{1.5f,2.05f})if(before<clap && opening>=clap)Hear(Clap(),-7);
            if(before<3.1f && opening>=3.1f){Hear(BellTone(196,5),-8);Message("The bamboo bows back.",5);}
            open=Mathf.Clamp((opening-3.1f)/3.4f,0,1);Part();
            if(open>=1)
            {
                opening=-1;Progress.Completed=true;Progress.Restoration=1;Progress.Revision++;SaveData.Expedition.UnlockedAreas.Add(WorldCatalog.Shrine);
                if(!SaveData.Expedition.AreaFlags.TryGetValue(Area,out var flags))SaveData.Expedition.AreaFlags[Area]=flags=new();flags.Add("fox-lights-home");
                RememberAll(team,"fox-lights","The fox lights went home, and the bamboo opened a way.",11);ShowOnMap();SaveRequested();Message("Behind the gate a path climbs through the bamboo. It smells of rain and old wood.",10);
            }
        }
    }
    private void Hear(AudioStreamWav stream,float volume){if(sound==null)return;sound.Stream=stream;sound.VolumeDb=volume;sound.Play();}
    private static Vector3 Hand(CharacterBody3D player)=>player.Position+Vector3.Up*1.05f;
    // A Pet beside it makes it nervous, and somebody who can run helps most.
    private static float Company(ExpeditionTeam? team,Vector3 at)=>team==null ? 0 : team.Members.Where(m=>!m.Held && Flat(m.Body.Position,at)<3.5f).Select(m=>.25f+.45f*m.Pet.State.RunAbility/990f).DefaultIfEmpty(0).Max();
    private void Look(ExpeditionTeam? team,Vector3 at,float far)
    {
        if(team==null)return;
        foreach(var pet in team.Members)if(!pet.Held && !pet.Sleeping && !pet.InFlight && pet.Pet.State.CanAct && Flat(pet.Body.Position,at)<far)ImportedTamagochi.Attend(pet.Art,Eyes,at,72);
    }
    private float length;
    private static readonly TamagochiAttentionOwner Eyes=TamagochiAttentionOwner.Runtime("FoxLights");
    private Vector2 OnTrack(float metres)
    {
        if(length<=0)for(int i=1;i<Track.Length;i++)length+=Track[i].DistanceTo(Track[i-1]);
        float left=Mathf.Clamp(metres,0,length);for(int i=1;i<Track.Length;i++){float part=Track[i].DistanceTo(Track[i-1]);if(left<=part)return Track[i-1].Lerp(Track[i],part<=0 ? 0 : left/part);left-=part;}
        return Track[^1];
    }
    private void Quick(Light l,float dt,CharacterBody3D player,ExpeditionTeam? team)
    {
        if(l.Now==Doing.Home)return;l.Time+=dt;var p=player.Position;float far=Flat(p,l.At);OnTrack(0);Look(team,l.At,12);
        switch(l.Now)
        {
            case Doing.Rest: // it waits, hopping on the spot, until somebody comes near
                l.Breath=Mathf.Max(0,l.Breath-dt*.5f);if(far>5.5f || l.Time<.7f)break;
                l.Way=Ahead(l,1,p)>Ahead(l,-1,p) ? 1 : -1;Enter(l,Doing.Run);if(told<=0){told=20;Message("Off it goes!",3);}TamagochiSounds.Play(l.Art,"rattle");break;
            case Doing.Run:
                l.Along+=l.Way*dt*Mathf.Lerp(Speed,3.4f,Mathf.Clamp(l.Breath/Tired,0,1))*(far>11 ? .55f : 1);
                if(l.Along<=0 || l.Along>=length){l.Along=Mathf.Clamp(l.Along,0,length);l.Way*=-1;}
                if(far<6.5f)l.Breath+=dt*(1+Company(team,l.At));else if(far>11)l.Breath=Mathf.Max(0,l.Breath-dt*.35f);
                if(l.Breath>=Tired)Enter(l,Doing.Spent);else if(far>20)Enter(l,Doing.Rest);break;
            case Doing.Spent:
                if(l.At.DistanceTo(Hand(player))<1.35f || far<.8f){Catch(0,team,"It crackles with laughter in your hands, and flies home.");return;}
                if(l.Time>14){l.Breath=Tired*.6f;Enter(l,Doing.Rest);}break;
        }
        float hop=l.Now==Doing.Spent ? .38f+.06f*Mathf.Sin(time*9) : .95f+.22f*Mathf.Abs(Mathf.Sin(time*(l.Now==Doing.Run ? 7 : 2.4f)));
        var goal=On(OnTrack(l.Along),hop);l.At=l.At.Lerp(goal,1-Mathf.Exp(-9*dt));l.Art.Position=l.At;l.Art.Scale=Vector3.One*(l.Now==Doing.Spent ? .68f : 1);
    }
    private float Ahead(Light l,float way,Vector3 player){var q=OnTrack(l.Along+way*4);return new Vector2(player.X,player.Z).DistanceTo(q);}
    private static void Enter(Light l,Doing now){l.Now=now;l.Time=0;}
    private void High(Light l,float dt,CharacterBody3D player,ExpeditionTeam? team)
    {
        if(l.Now==Doing.Home)return;l.Time+=dt;Look(team,l.At,9);
        if(l.Now==Doing.Rest && l.From==default)l.From=On(Clearing,2.45f);
        var goal=l.From+new Vector3(.35f*Mathf.Sin(time*1.1f),.12f*Mathf.Sin(time*2.3f),.35f*Mathf.Cos(time*.9f));l.At=l.At.Lerp(goal,1-Mathf.Exp(-3.2f*dt));l.Art.Position=l.At;
        // Only a jump reaches it: on the ground it is out of reach.
        float feet=player.Position.Y-WindfallMeadow.Water.Bed(player.Position.X,player.Position.Z);
        if(l.Time<.8f || feet<.28f || Flat(player.Position,l.At)>.95f || Mathf.Abs(l.At.Y-player.Position.Y-1.45f)>.85f)return;
        l.Touched++;l.Time=0;TamagochiSounds.Play(l.Art,"rattle");
        if(l.Touched>=3){Catch(1,team,"The third time it lets itself fall into your hands, and flies home.");return;}
        float turn=random.NextSingle()*Mathf.Tau;for(int k=0;k<12;k++,turn+=.8f)
        {
            var next=Clearing+new Vector2(Mathf.Cos(turn),Mathf.Sin(turn))*(2.2f+2.6f*random.NextSingle());if(new Vector2(l.At.X,l.At.Z).DistanceTo(next)<3.4f)continue;l.From=On(next,2.40f+.12f*l.Touched);break;
        }
        Message(l.Touched==1 ? "It tickles. Again!" : "Once more!",3);
    }
    internal Vector3 TrueOne=>lights[2].Copies[lights[2].True].Position;
    private void Three(Light l,float dt,CharacterBody3D player,ExpeditionTeam? team)
    {
        if(l.Now==Doing.Home)return;l.Time+=dt;var middle=On(Round);
        if(l.Swirl>0){l.Swirl-=dt;l.Turn+=dt*(5.5f*Mathf.Clamp(l.Swirl,.2f,1));}else l.Turn+=dt*.16f;
        for(int i=0;i<3;i++)
        {
            float a=l.Turn+i*Mathf.Tau/3,r=l.Swirl>0 ? Mathf.Lerp(3.1f,1.1f,Mathf.Sin(Mathf.Clamp(l.Swirl/2.4f,0,1)*Mathf.Pi)) : 3.1f;var at=Round+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r;
            l.Copies[i].Position=On(at,.92f+.10f*Mathf.Sin(time*2.2f+i*2));
        }
        l.At=TrueOne;if(l.Swirl>0)return;Look(team,TrueOne,9);
        for(int i=0;i<3;i++)
        {
            if(Flat(player.Position,l.Copies[i].Position)>.95f)continue;
            if(i==l.True)
            {
                l.Touched++;TamagochiSounds.Play(l.Art,"rattle");if(l.Touched>=2){foreach(int k in new[]{1,2})l.Copies[k].Visible=false;Catch(2,team,"That was it. The other two go out like breath on glass, and it flies home.");return;}
                Message("That was the real one! It wants to see whether you can do it again.",5);
            }
            else Message("Your hand goes right through it. All three laugh.",5);
            Mix(l);break;
        }
    }
    // The lights change places. The real one is the first copy; what changes is where it comes to stand.
    private void Mix(Light l){l.Swirl=2.4f;l.Turn+=Mathf.Tau/3*random.Next(1,3);}
    private void Catch(int i,ExpeditionTeam? team,string text)
    {
        var l=lights[i];l.Now=Doing.Home;l.Time=0;l.From=l.Copies.Length>0 ? TrueOne : l.At;l.Art.Position=l.From;l.Art.Visible=true;
        Progress.Element("light-"+i).Value=1;Progress.Restoration=LitCount/(float)Count*.9f;Progress.Revision++;ShowOnMap();
        Message(text+(LitCount==Count ? " All three lanterns burn again." : ""),8);RememberAll(team,"fox-light-"+i,"We caught a blue light, and it laughed.",6);SaveRequested();
        if(team!=null)foreach(var pet in team.Members)if(!pet.Held && !pet.Sleeping && pet.Pet.State.CanAct){pet.Art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.Celebrate();TamagochiSounds.Play(pet.Art,"cheer");}
    }
    private void FlyHome(int i,float dt)
    {
        var l=lights[i];l.Time+=dt;float k=Mathf.Clamp(l.Time/3.2f,0,1),s=Mathf.SmoothStep(0,1,k);l.Art.Scale=Vector3.One*Mathf.Lerp(1,.4f,s);
        l.Art.Position=l.From.Lerp(lanterns[i],s)+Vector3.Up*9*Mathf.Sin(k*Mathf.Pi);l.At=l.Art.Position;if(k>=1)l.Art.Visible=false;
    }
    // For checks: put a light somewhere it can be met at once.
    internal void CatchForCheck(int i,ExpeditionTeam? team)=>Catch(i,team,"");

    // ---- Sounds ----
    internal static AudioStreamWav Tone(float[] data){var bytes=new byte[data.Length*2];for(int i=0;i<data.Length;i++){short v=(short)(Mathf.Clamp(data[i],-1,1)*30000);bytes[i*2]=(byte)v;bytes[i*2+1]=(byte)(v>>8);}return new(){Format=AudioStreamWav.FormatEnum.Format16Bits,MixRate=22050,Data=bytes};}
    internal static AudioStreamWav Clap()
    {
        var noise=new Random(3);var data=new float[22050/4];float low=0;for(int i=0;i<data.Length;i++){float t=i/22050f,n=(float)noise.NextDouble()*2-1;low+=(n-low)*.35f;data[i]=low*(Mathf.Exp(-t*70)+.35f*Mathf.Exp(-Mathf.Abs(t-.012f)*160)+.10f*Mathf.Exp(-t*16))*1.5f;}
        return Tone(data);
    }
    // A bronze bell: a few partials that are not quite in tune, each with its own breath.
    internal static AudioStreamWav BellTone(float low,float seconds)
    {
        var data=new float[(int)(22050*seconds)];var parts=new[]{(.5f,.30f,.55f),(1f,.55f,.85f),(1.19f,.22f,1.3f),(1.56f,.20f,1.9f),(2.0f,.26f,2.2f),(2.66f,.12f,3.4f),(3.76f,.07f,5f)};
        for(int i=0;i<data.Length;i++){float t=i/22050f,v=0;foreach(var (ratio,loud,fade) in parts)v+=loud*Mathf.Exp(-t*fade)*Mathf.Sin(Mathf.Tau*low*ratio*t+.3f*Mathf.Sin(t*3.1f));data[i]=v*Mathf.Min(1,t*300)*Mathf.Min(1,(seconds-t)*3)*.55f;}
        return Tone(data);
    }
    public override void _ExitTree()=>OnMap=Array.Empty<Mark>();
}
