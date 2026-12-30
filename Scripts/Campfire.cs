using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

internal enum CampPose { Settle, Warm, Rub, Hum, Tell, Listen, Laugh, Ew, Long, Doze, Sing }

// A resting place of the meadow. The player lights the fire; the Pets come by themselves, sit down around it, get warm,
// sing, nod off and tell each other about what they have found. The fire burns down after a while.
internal partial class Campfire : Node3D,IDiscoveryInteraction
{
    internal static readonly (string Id,string Name,Vector2 At,float Turn)[] Places=
    {
        ("camp/gate","Meadow camp",new(-9.5f,17),.4f),("camp/clearing","Forest camp",new(-51,15.5f),2.1f),("camp/south","South camp",new(24,62),1.2f)
    };
    internal const float Burns=170,Circle=1.08f,Bench=1.85f;
    internal static bool Reserved(Vector2 at,float extra)=>Places.Any(p=>p.At.DistanceTo(at)<2.5f+extra);
    internal string Title { get; init; }="Campfire";
    internal DiscoveryInterest Interest { get; private set; }=null!;
    internal float Left { get; private set; }
    internal bool Lit=>Left>0;
    internal int Stories { get; private set; }
    internal int Songs { get; private set; }

    internal static void Build(Node3D world)
    {
        foreach(var (id,name,at,turn) in Places)Put(world,id,name,at,turn,WorldCatalog.Meadow);
    }
    // The fires that are there only for camps.
    internal static void BuildCamps(Node3D world,string area)
    {
        foreach(var site in CampSites.In(area))if(site.OwnFire)Put(world,site.Id,site.Title,new(site.X,site.Z),site.Yaw,area);
    }
    private static void Put(Node3D world,string id,string name,Vector2 at,float turn,string area)=>
        CampRoof.Raise(Make(world,id,name,new(at.X,area==WorldCatalog.Cove ? CoastalCove.Height(at.X,at.Y) : ExpeditionArt.Height(at.X,at.Y,area),at.Y),turn,area),CampSites.Find(id)?.Kind ?? CampKind.Forest);
    // The fire on the stage of a camp: nobody has to find it.
    internal static Campfire Stand(Node3D stage,CampSite site)=>Make(stage,site.Id+"/stage",site.Title,Vector3.Zero,1.047f,site.Area);
    private static Campfire Make(Node3D world,string id,string name,Vector3 at,float turn,string area)
    {
        var fire=new Campfire { Name="Campfire",Title=name,Position=at,Rotation=new(0,turn,0) };
        fire.Interest=new DiscoveryInterest { Name="Fire",Near=Circle,Spark=new("ffb45a"),LabelHeight=1.72f,Interaction=fire,VisibilityRoot=fire,Available=false,
            Definition=new(id,DiscoveryKind.Shelter,new(at.X,at.Y,at.Z),14,.9f,DiscoveryReaction.Inspect|DiscoveryReaction.Share,LookHeight:.30f,AreaId:area) };
        void Solid(Shape3D shape,Vector3 position,float yaw)
        {
            var body=new StaticBody3D { Position=position,Rotation=new(0,yaw,0) };body.AddChild(new CollisionShape3D { Shape=shape });fire.AddChild(body);
        }
        Solid(new CylinderShape3D { Radius=.44f,Height=.5f },Vector3.Up*.25f,0);
        foreach(var (place,yaw) in Benches)Solid(new BoxShape3D { Size=new(1.45f,.5f,.40f) },place+Vector3.Up*.25f,yaw);
        fire.AddChild(fire.Interest);world.AddChild(fire);return fire;
    }
    // Two logs to sit on, opposite each other; the same places as in Tools/meadow_finds.py.
    internal static readonly (Vector3 At,float Yaw)[] Benches={(new(0,0,-Bench),0),(new(Bench*.94f,0,Bench*.34f),1.92f)};

    private MeshInstance3D? flame;
    private OmniLight3D? glow;
    private AudioStreamPlayer3D? crackle;
    private CpuParticles3D? embers,smoke;
    private float size;
    public override void _Ready()
    {
        MeadowFindArt.Attach(Interest,"campfire",Transform3D.Identity);
        if(DisplayServer.GetName()=="headless"){SetProcess(false);return;}
        flame=new MeshInstance3D { Name="Flame",Mesh=new QuadMesh{Size=new(.86f,1.02f),CenterOffset=new(0,.47f,0)},MaterialOverride=FlameSkin,Position=Vector3.Up*.07f,Visible=false,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off };
        glow=new OmniLight3D { LightColor=new("ff9d4d"),OmniRange=5.5f,OmniAttenuation=1.3f,LightEnergy=0,Position=Vector3.Up*.5f,Visible=false,ShadowEnabled=false };
        crackle=new AudioStreamPlayer3D { Stream=TamagochiSounds.FireLoop,VolumeDb=-14,MaxDistance=14,UnitSize=4 };
        CpuParticles3D Specks(int amount,float life,float rise,Vector2 wide,Color from,Color to,float grow,bool shine)
        {
            var fade=new Gradient { Offsets=new[]{0,.25f,1},Colors=new[]{new Color(from,0),from,new Color(to,0)} };
            var curve=new Curve();curve.AddPoint(new(0,.4f));curve.AddPoint(new(1,1));
            return new() { Amount=amount,Lifetime=life,Emitting=false,LocalCoords=false,EmissionShape=CpuParticles3D.EmissionShapeEnum.Sphere,EmissionSphereRadius=.13f,Direction=Vector3.Up,Spread=16,InitialVelocityMin=rise*.7f,InitialVelocityMax=rise*1.3f,
                Gravity=new(.10f,.10f,.03f),ScaleAmountMin=.6f,ScaleAmountMax=1.2f,ScaleAmountCurve=grow>1 ? curve : null,ColorRamp=fade,Mesh=new QuadMesh{Size=wide},Position=Vector3.Up*(shine ? .3f : .75f),CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride=new StandardMaterial3D { VertexColorUseAsAlbedo=true,ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,Transparency=BaseMaterial3D.TransparencyEnum.Alpha,BillboardMode=BaseMaterial3D.BillboardModeEnum.Enabled,BillboardKeepScale=true,AlbedoTexture=Soft } };
        }
        embers=Specks(9,1.7f,.75f,Vector2.One*.035f,new("ffd27a"),new("ff7a2e"),1,true);smoke=Specks(8,3.4f,.42f,Vector2.One*.42f,new(.86f,.86f,.88f,.20f),new(.8f,.8f,.84f,.10f),2,false);
        foreach(Node part in new Node[]{flame,glow,crackle,embers,smoke})AddChild(part);
        SetProcess(false);
    }
    private static Texture2D? soft;
    private static Texture2D Soft=>GodotObject.IsInstanceValid(soft) ? soft! : soft=new GradientTexture2D { Width=48,Height=48,Fill=GradientTexture2D.FillEnum.Radial,FillFrom=new(.5f,.5f),FillTo=new(.5f,0),
        Gradient=new(){Offsets=new[]{0f,.35f,1f},Colors=new[]{Colors.White,new Color(1,1,1,.62f),new Color(1,1,1,0)}} };
    private static ShaderMaterial? flameSkin;
    private static ShaderMaterial FlameSkin=>GodotObject.IsInstanceValid(flameSkin) ? flameSkin! : flameSkin=new() { Shader=new() { Code="""
        shader_type spatial;
        render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never;
        instance uniform float power = 1.0;
        global uniform vec4 wind_flow;
        global uniform vec4 wind_gust;
        varying float lean;
        float hash(vec2 p) { p = fract(p * vec2(123.34, 345.45)); p += dot(p, p + 34.345); return fract(p.x * p.y); }
        float noise(vec2 p) {
            vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
            return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
        }
        void vertex() {
            vec3 right = normalize(cross(vec3(0.0, 1.0, 0.0), INV_VIEW_MATRIX[2].xyz));
            MODELVIEW_MATRIX = VIEW_MATRIX * mat4(vec4(right, 0.0), vec4(0.0, 1.0, 0.0, 0.0), vec4(cross(right, vec3(0.0, 1.0, 0.0)), 0.0), MODEL_MATRIX[3]);
            // The wind lays the flame over (MeadowWind.GustAt).
            float before = dot(MODEL_MATRIX[3].xz, wind_flow.xy) - wind_gust.x;
            float gust = wind_gust.y * (1.0 - smoothstep(0.0, 4.0, before)) * smoothstep(-24.0, -7.0, before);
            lean = dot(wind_flow.xy, right.xz) * (0.10 * wind_flow.z + 0.62 * gust);
        }
        void fragment() {
            float y = 1.0 - UV.y, x = UV.x * 2.0 - 1.0;
            float t = TIME * 1.7;
            float curl = noise(vec2(x * 1.7 + 7.0, y * 2.3 - t)) - 0.5;
            float lick = noise(vec2(x * 4.2, y * 3.4 - t * 1.9)) - 0.5;
            x -= lean * y * (0.7 + 0.8 * y) * (1.0 + 0.3 * sin(TIME * 11.0));
            x += curl * 0.75 * y + sin(TIME * 2.3 + y * 5.0) * 0.05 * y;
            float tall = (0.66 + 0.16 * sin(TIME * 3.1) * 0.5 + 0.34 * lick) * mix(0.35, 1.0, power);
            // Three tongues: one tall in the middle and two lower ones beside it.
            float a = 1.0 - pow(abs(x) / 0.40, 1.7) - pow(y / (tall * 1.28), 1.5);
            float b = 1.0 - pow(abs(x + 0.34) / 0.25, 1.7) - pow(y / (tall * 0.74), 1.5);
            float c = 1.0 - pow(abs(x - 0.32) / 0.25, 1.7) - pow(y / (tall * 0.85), 1.5);
            float f = max(a, max(b, c)) + lick * 0.35 * y;
            f *= smoothstep(0.0, 0.17, y + 0.05 * cos(x * 3.0));
            vec3 outer = vec3(0.95, 0.30, 0.08), middle = vec3(1.0, 0.60, 0.13), inner = vec3(1.0, 0.90, 0.50);
            ALBEDO = mix(mix(outer, middle, smoothstep(0.14, 0.34, f)), inner, smoothstep(0.46, 0.68, f));
            ALPHA = smoothstep(0.02, 0.12, f) * 0.94;
        }
        """ } };
    public override void _Process(double delta)
    {
        float want=Lit ? Mathf.Lerp(.35f,1,Mathf.Min(1,Left/45)) : 0;size=Mathf.MoveToward(size,want,(float)delta*(want>size ? .7f : .25f));
        bool on=size>.01f;flame!.Visible=glow!.Visible=on;embers!.Emitting=on && Lit;smoke!.Emitting=on || Left>-14;
        float blow=.12f*MeadowWind.Breeze+1.5f*MeadowWind.GustAt(GlobalPosition);smoke.Gravity=new Vector3(0,.10f-.05f*blow,0)+MeadowWind.Along*blow;embers.Gravity=new Vector3(0,.10f,0)+MeadowWind.Along*blow*1.2f;
        if(on)
        {
            float t=Time.GetTicksMsec()*.001f;flame.Scale=Vector3.One*size;flame.SetInstanceShaderParameter("power",size);
            glow.OmniRange=5.5f+3*MeadowNight.Dark;glow.LightEnergy=size*(1+.8f*MeadowNight.Dark)*(1.5f+.25f*Mathf.Sin(t*9.1f)+.18f*Mathf.Sin(t*14.7f+1));
            if(!crackle!.Playing)crackle.Play();crackle.VolumeDb=Mathf.Lerp(-34,-14,size);
        }
        else{if(crackle!.Playing)crackle.Stop();if(Left<-14)SetProcess(false);}
    }
    // The fire of a camp lives on its wood: a good blaze, or only embers with a small flame.
    internal void Keep(bool fed)=>Left=fed ? 100 : 4;
    internal void Light()
    {
        bool fresh=!Lit;Left=Burns;Interest.Available=true;if(DisplayServer.GetName()!="headless")SetProcess(true);
        FindSparks.Burst(Interest,DiscoveryKind.Shelter,fresh ? 1.6f : 1);
        if(fresh){moment=default;told.Clear();together.Clear();nextMoment=clock+6;}
    }

    // ---- Around the fire ----
    internal enum Happening { None, Story, Song }
    private readonly record struct Moment(Happening What,Seat? Who,double At,float Length,MeadowFind? Find,SongAudio? Song);
    private sealed class Seat
    {
        internal ExpeditionCompanion Pet=null!;internal double Since,Seen;internal int Turn;internal float Length;
        internal (TamagochiFindFeeling? Feeling,double Until) Answer;internal bool Dozes;
    }
    private readonly Dictionary<string,Seat> seats=new(StringComparer.Ordinal);
    private readonly HashSet<string> told=new(StringComparer.Ordinal),together=new(StringComparer.Ordinal);
    private readonly Dictionary<string,double> leftAt=new(StringComparer.Ordinal);
    private Moment moment;
    private double clock,nextMoment;
    private int count;
    private Node3D? bubble;
    internal int Seated=>seats.Count;
    // The camp is over: the fire has burnt down, and nobody sits down again at once.
    internal void BreakUp(IEnumerable<string> ids){foreach(string id in ids)leftAt[id]=clock+120;Left=Math.Min(Left,25);}
    internal Happening Now=>moment.What;
    // The camp is over: they have sat here long enough and the fire is left to go out.
    internal bool Tired(string id)=>clock<leftAt.GetValueOrDefault(id,-1);
    internal string Headline=>moment.What switch
    {
        Happening.Story=>$"{moment.Who!.Pet.Pet.State.Name} tells about the {moment.Find!.Title.ToLowerInvariant()}",
        Happening.Song=>$"{moment.Who!.Pet.Pet.State.Name} sings",
        _=>seats.Values.FirstOrDefault(s=>s.Dozes) is {} sleepy ? sleepy.Pet.Pet.State.Name+" nods off" : seats.Count>1 ? "Warm and cosy together" : "Warm and cosy"
    };
    // One physics step of the evening: who sits here, what happens now, what the company leaves behind.
    internal void Tend(float dt,PetState owner,Func<string,DiscoveryMemory> memory,Action<string,TamagochiFindFeeling> tell)
    {
        clock+=dt;
        if(Left>-60)Left-=dt;
        if(!Lit && Interest.Available){Interest.Available=false;}
        foreach(var (id,seat) in seats.ToArray())if(clock-seat.Seen>.4)Leave(id);
        if(seats.Count==0)return;
        var pets=seats.Values.OrderBy(s=>s.Pet.Pet.Id,StringComparer.Ordinal).ToArray();
        for(int i=0;i<pets.Length;i++)for(int j=i+1;j<pets.Length;j++)
        {
            string pair=pets[i].Pet.Pet.Id+"/"+pets[j].Pet.Pet.Id;
            if(clock-Math.Max(pets[i].Since,pets[j].Since)<22 || !together.Add(pair))continue;
            TamagochiSocial.SpentTimeTogether(owner,TamagochiSocialActivity.SharedRest,new[]{(pets[i].Pet.Pet.Id,pets[i].Pet.Pet.State),(pets[j].Pet.Pet.Id,pets[j].Pet.Pet.State)},
                Interest.Definition.Id,Interest.Definition.AreaId,$"campfire-{Interest.Definition.Id}-{pair}-{clock:0}");
        }
        if(moment.What!=Happening.None)
        {
            float t=(float)(clock-moment.At);
            if(!seats.ContainsValue(moment.Who!) || t>=moment.Length){EndMoment();nextMoment=clock+5+count%3*1.5;return;}
            if(moment.What==Happening.Story && t>=4.4f && moment.Who!.Answer.Until<moment.At)
            {
                // The others answer with what they think of the same thing.
                moment.Who.Answer=(null,clock);var words=new List<string>();var teller=memory(moment.Who.Pet.Pet.Id).Find(moment.Find!.Id);
                foreach(var other in pets.Where(s=>s!=moment.Who && !s.Dozes))
                {
                    var mine=memory(other.Pet.Pet.Id).Find(moment.Find.Id);string name=other.Pet.Pet.State.Name;
                    var feeling=mine is {Visits:>0,Feeling:{} known} ? known : (TamagochiFindFeeling?)null;other.Answer=(feeling,clock+3.6);
                    bool same=feeling!=null && teller?.Feeling!=null && Good(feeling.Value)==Good(teller.Feeling.Value);
                    words.Add(feeling==null ? name+" wants to see it too" : same ? name+" agrees" : name+" thinks otherwise");
                    if(feeling==null && owner.SocialLink(moment.Who.Pet.Pet.Id,other.Pet.Pet.Id,create:false)?.Met==true){var m=memory(other.Pet.Pet.Id);m.Affinity[moment.Find.Kind]=Math.Clamp(m.Affinity.GetValueOrDefault(moment.Find.Kind)+.015f,0,1);}
                }
                tell($"{moment.Who.Pet.Pet.State.Name} told about the {moment.Find.Title.ToLowerInvariant()}"+(words.Count>0 ? ". "+string.Join(", ",words) : ""),teller?.Feeling ?? TamagochiFindFeeling.Likes);
            }
            return;
        }
        if(clock<nextMoment)return;
        nextMoment=clock+5;count++;
        // The talkative ones tell stories, those who have learned to sing sing; two different things in a row.
        var awake=pets.Where(s=>!s.Dozes && clock-s.Since>3).ToArray();
        (Seat Seat,MeadowFind Find)? story=awake.Select(s=>(Seat:s,Find:Tale(s,memory(s.Pet.Pet.Id)))).Where(x=>x.Find!=null).OrderByDescending(x=>TamagochiPersonalityActivityWeights.Normalize(x.Seat.Pet.Pet.State.Personality).Chatty+x.Seat.Pet.Random.NextDouble()*1.4)
            .Select(x=>((Seat,MeadowFind)?)(x.Seat,x.Find!)).FirstOrDefault();
        var singer=awake.Where(s=>TamagochiCreativeSkills.Level(s.Pet.Pet.State,TamagochiCreativeSkills.Singing)>0 && !told.Contains("song/"+s.Pet.Pet.Id)).OrderByDescending(s=>s.Pet.Random.NextDouble()).FirstOrDefault();
        if(singer!=null && (story==null || count%2==0))
        {
            var state=singer.Pet.Pet.State;var voice=SongVoice.For(singer.Pet.Pet.Id,state.Personality);int level=TamagochiCreativeSkills.Level(state,TamagochiCreativeSkills.Singing);
            var audio=TamagochiSongbook.Render(TamagochiSongbook.Perform(TamagochiSongbook.ThemeFor(singer.Pet.Pet.Id,count),level,voice,singer.Pet.Pet.Id,count),voice);
            told.Add("song/"+singer.Pet.Pet.Id);moment=new(Happening.Song,singer,clock,audio.Seconds+1.4f,null,audio);Songs++;ExpeditionMoments.Mark(owner.Expedition,singer.Pet.Pet.Id,"song");
            if(DisplayServer.GetName()!="headless")ImportedTamagochi.PlaySong(singer.Pet.Art,this,audio);
        }
        else if(story is {} s)
        {
            told.Add(s.Seat.Pet.Pet.Id+"/"+s.Find.Id);moment=new(Happening.Story,s.Seat,clock,8.4f,s.Find,null);Stories++;ExpeditionMoments.Mark(owner.Expedition,s.Seat.Pet.Pet.Id,"story");ShowBubble(s.Seat.Pet,s.Find);
        }
    }
    private static bool Good(TamagochiFindFeeling f)=>f is TamagochiFindFeeling.Loves or TamagochiFindFeeling.Likes or TamagochiFindFeeling.Amazed or TamagochiFindFeeling.Proud;
    // The strongest impression it has not told tonight.
    private MeadowFind? Tale(Seat seat,DiscoveryMemory memory)=>memory.Objects.Where(r=>r.Visits>0 && r.Feeling!=null && !told.Contains(seat.Pet.Pet.Id+"/"+r.Id))
        .OrderByDescending(r=>Math.Abs(r.Liking ?? 0)).Select(r=>MeadowDiscoveries.Find(r.Id)).FirstOrDefault(f=>f!=null);
    private void EndMoment()
    {
        if(moment.What==Happening.Song && GodotObject.IsInstanceValid(moment.Who!.Pet.Art)){ImportedTamagochi.StopSong(moment.Who.Pet.Art,this);ImportedTamagochi.ReleaseMouth(moment.Who.Pet.Art,this);}
        if(bubble!=null && IsInstanceValid(bubble))bubble.QueueFree();
        bubble=null;moment=default;
    }
    private void Leave(string id)
    {
        if(!seats.Remove(id,out var seat))return;
        if(moment.Who==seat){EndMoment();nextMoment=clock+4;}
        leftAt[id]=clock+45;seat.Pet.Pet.State.RestCycle.Release(seat.Pet);
    }
    // What it talks about floats over its head.
    private void ShowBubble(ExpeditionCompanion pet,MeadowFind find)
    {
        if(DisplayServer.GetName()=="headless")return;
        bubble=new Node3D { Name="StoryBubble",Position=Vector3.Up*.94f };pet.Body.AddChild(bubble);
        var skin=new StandardMaterial3D { AlbedoColor=new(1,.99f,.94f,.34f),ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,Transparency=BaseMaterial3D.TransparencyEnum.Alpha };
        void Ball(Vector3 at,float r)=>bubble.AddChild(new MeshInstance3D { Mesh=new SphereMesh{Radius=r,Height=r*2,RadialSegments=28,Rings=14},MaterialOverride=skin,Position=at,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off });
        Ball(Vector3.Zero,.27f);Ball(new(.10f,-.33f,0),.045f);Ball(new(.05f,-.42f,0),.026f);
        var box=MeadowFindArt.Bounds(find.Model);float scale=.36f/Mathf.Max(box.Size.Y,Mathf.Max(box.Size.X,box.Size.Z));
        var model=new Node3D { Name="Model",Scale=Vector3.One*scale };bubble.AddChild(model);MeadowFindArt.Attach(model,find.Model,new(Basis.Identity,-box.GetCenter()));
        foreach(var mesh in model.FindChildren("*","MeshInstance3D",true,false))((MeshInstance3D)mesh).CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
    }

    // ---- The visit of one Pet ----
    public float Difficulty=>.05f;
    public float Risk=>.02f;
    public Vector3? ApproachPoint=>null;
    public bool Study=>false;
    public bool Eases(TamagochiNeed need)=>need==TamagochiNeed.Fatigue;
    // Calm and tired Pets stay long, lively ones get up sooner.
    internal static float Stay(PetState pet)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);
        return Math.Clamp(58+10*t.Carefree-16*t.Energetic+.3f*(60-pet.Energy),36,78);
    }
    public float InspectSeconds(PetState state)
    {
        var seat=seats.Values.FirstOrDefault(s=>s.Pet.Pet.State==state);
        return seat==null ? Stay(state) : Lit ? seat.Length : 0;
    }
    public void Work(ExpeditionCompanion pet,float time,float dt)
    {
        if(!seats.TryGetValue(pet.Pet.Id,out var seat))seats[pet.Pet.Id]=seat=new(){Pet=pet,Since=clock,Length=Stay(pet.Pet.State),Turn=seats.Count};
        seat.Seen=clock;var state=pet.Pet.State;
        state.RestCycle.Enter(pet,TamagochiRestKind.CalmRest,TamagochiRestPhase.Resting,"campfire");
        state.EnjoyPlay(.16f*dt,"campfire");
        seat.Dozes=time>16 && state.Energy<45 && moment.Who!=seat && time<seat.Length-4;
    }
    public TamagochiFindPlan? Opinion(ExpeditionCompanion pet,Random random)=>new(TamagochiFindFeeling.Likes,.4f,new TamagochiFindBeat[]{new(TamagochiFindGesture.Gaze,3)},new TamagochiFindBeat[]{new(TamagochiFindGesture.Smile,1.8f)});
    public string? Says(PetState pet,TamagochiFindPlan find)=>"Rested by the fire";
    public string? Doing(PetState pet)=>Headline;
    public bool Inspected(ExpeditionCompanion pet,bool requested){pet.Pet.State.Delight(3,"campfire");Leave(pet.Pet.Id);return true;}
    public void Pose(ExpeditionCompanion pet,float time){}
    public void EndPose(ExpeditionCompanion pet)=>Leave(pet.Pet.Id);
    public bool Draw(DiscoverySession session,float dt)
    {
        var pet=session.Pet;if(!seats.TryGetValue(pet.Pet.Id,out var seat))return false;
        float time=session.PhaseTime,t=(float)(clock-moment.At);bool mine=moment.Who==seat;var orb=pet.Art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb);
        CampPose pose;TamagochiExpression face;float level=0;Vector3 look=Interest.LookPoint;
        if(time<1.1f)(pose,face)=(CampPose.Settle,TamagochiExpression.Neutral);
        else if(mine && moment.What==Happening.Song)
        {
            var song=moment.Song!;(pose,face)=(CampPose.Sing,TamagochiExpression.Happy);level=t<song.Seconds ? song.MouthAt(Math.Max(0,t)) : 0;
            ImportedTamagochi.SetMouth(pet.Art,this,level);
        }
        else if(mine){(pose,face)=(CampPose.Tell,t<4.4f ? TamagochiExpression.Curious : TamagochiExpression.Delighted);if(moment.Find is {} find && bubble?.GetNodeOrNull<Node3D>("Model") is {} model){model.RotateY(dt*.9f);bubble.Scale=Vector3.One*Mathf.SmoothStep(0,.45f,t)*(1-Mathf.SmoothStep(moment.Length-.4f,moment.Length,t));}
            if(Passed(t,dt,.2f,2.1f,3.7f,5.6f))TamagochiSounds.Play(pet.Art,"voice");}
        else if(seat.Dozes)(pose,face)=(CampPose.Doze,TamagochiExpression.Sleepy);
        else if(clock<seat.Answer.Until)
        {
            var feeling=seat.Answer.Feeling;look=moment.Who is {} who ? who.Pet.Body.GlobalPosition+Vector3.Up*.35f : look;
            (pose,face)=feeling==null ? (CampPose.Long,TamagochiExpression.Surprised) : Good(feeling.Value) ? (CampPose.Laugh,TamagochiExpression.Delighted) : (CampPose.Ew,TamagochiExpression.Annoyed);
            orb?.SetIdea(session.AttentionOwner,feeling==null ? "!" : Good(feeling.Value) ? "♥" : "spring",feeling==null || Good(feeling.Value),session.Action);
            if(Passed((float)(3.6-(seat.Answer.Until-clock)),dt,.3f+.2f*seat.Turn))TamagochiSounds.Play(pet.Art,feeling==null ? "voice" : Good(feeling.Value) ? "cheer" : "huff");
        }
        else if(moment.What!=Happening.None){look=moment.Who!.Pet.Body.GlobalPosition+Vector3.Up*.38f;(pose,face)=moment.What==Happening.Song ? (CampPose.Hum,TamagochiExpression.Happy) : (CampPose.Listen,TamagochiExpression.Curious);}
        else
        {
            // Between the events everybody has its own habits.
            int beat=(int)(time/5.5f)+seat.Turn;pose=(beat%3) switch{0=>CampPose.Warm,1=>CampPose.Rub,_=>CampPose.Hum};face=pose==CampPose.Rub ? TamagochiExpression.Neutral : TamagochiExpression.Happy;
            if(pose==CampPose.Hum && Passed(time%5.5f,dt,1.2f))TamagochiSounds.Play(pet.Art,"coo");
        }
        if(clock>=seat.Answer.Until && !mine)orb?.SetIdea(session.AttentionOwner,null,false,session.Action);
        float weight=Mathf.SmoothStep(0,1.1f,time)*(1-Mathf.SmoothStep(seat.Length-.6f,seat.Length,time));
        ImportedTamagochi.CampfirePose(pet.Art,session,pose,(float)clock+seat.Turn*1.7f,weight);
        ImportedTamagochi.Express(pet.Art,session,face,.3f,action:session.Action);
        if(pose==CampPose.Doze)ImportedTamagochi.ReleaseAttention(pet.Art,session.AttentionOwner);else ImportedTamagochi.Attend(pet.Art,session.AttentionOwner,look,80,action:session.Action);
        return true;
    }
    private static bool Passed(float t,float dt,params float[] moments)=>moments.Any(m=>t-dt<m && t>=m);
}
