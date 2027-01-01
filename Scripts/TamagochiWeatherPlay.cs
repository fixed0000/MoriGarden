using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The fifth short branch of leisure in the gardens: when the weather turns, a Pet looks up and shows what it thinks of
// it. Rain makes one dance and sends another under a tree; fog, wind, thunder and the sun have friends and enemies too.
internal sealed class TamagochiWeatherPlay
{
    internal enum Part { Notice,Go,Enjoy,Bear,Look,After }
    private TamagochiIndividualAction? individual;private TamagochiAction? action;
    private readonly TamagochiWander route=new();
    private Node3D? world;private string area="",id="";private Random random=new(1);private bool bound;
    private double now,nextTry,archFrom;private bool archSeen;private int answered=-1,arch=-1,noticed=-1;private float time,total,gait,length;private Vector3 goal;private int turn;private SkyKind sky;private float feeling;
    internal bool Active { get; private set; }
    internal Part Now { get; private set; }
    internal int Completed { get; private set; }
    internal int Dances { get; private set; }
    internal int Shelters { get; private set; }
    internal string LastReason { get; private set; }="None";
    internal SkyKind Answering=>sky;
    internal bool AtRainbow { get; private set; }
    internal float Feels=>feeling;
    internal Vector3? Goal=>Active && Now==Part.Go ? goal : null;
    internal ActivityInterruptibility Interruptibility=>ActivityInterruptibility.ShortSafe;
    internal void BindLifecycle(TamagochiIndividualAction binding)=>individual=binding;
    internal void Bind(Node3D? scene,string areaId,string stableId,double seconds)
    {
        if(!bound){int seed=3301;foreach(char c in stableId)seed=unchecked(seed*31+c);random=new(seed);bound=true;}
        if(world!=scene || area!=areaId){answered=MeadowWeather.Turns;arch=MeadowWeather.Showers;nextTry=seconds+4;}
        // Not all of them look up at the same moment.
        if(noticed!=MeadowWeather.Turns){noticed=MeadowWeather.Turns;nextTry=Math.Max(world==scene ? 0 : nextTry,seconds+1+6*random.NextDouble());}
        if(Arch!=archSeen){archSeen=Arch;if(archSeen)archFrom=seconds+.5+5*random.NextDouble();}
        world=scene;area=areaId;id=stableId;now=seconds;route.GardenLandmarks=area==LeisureDestinationCatalog.Area;route.ContextOverride=LeisureAreas.Context(areaId);
    }
    private bool Arch=>MeadowWeather.Rainbow>.55f && arch!=MeadowWeather.Showers;
    // Something new in the sky that it has not answered yet.
    internal bool Calls=>!Active && MeadowWeather.OverGarden && (Arch && now>=archFrom || now>=nextTry && answered!=MeadowWeather.Turns && MeadowWeather.Sky!=null);
    internal bool TryBegin(CharacterBody3D actor,Node3D art,PetState state)
    {
        if(!Calls)return false;
        if(state.Energy<=20 || state.Fullness<=20){nextTry=now+30;return false;}
        bool rainbow=Arch && now>=archFrom;AtRainbow=rainbow;sky=MeadowWeather.Sky ?? SkyKind.Sunny;var taste=WeatherTaste.For(id,state);feeling=rainbow ? .6f : taste.Weather[sky]+(sky==taste.Loved ? .35f : sky==taste.Disliked ? -.35f : 0);
        string what=rainbow ? "Rainbow" : sky.ToString();
        var choice=new TamagochiDecision(new(rainbow ? "Look at the rainbow" : feeling>.18f ? "Enjoy the weather" : feeling<-.18f ? "Bear the weather" : "Look at the weather",what,TamagochiFeasibility.Routine,"The weather has turned",14),$"Feels {feeling:+0.00;-0.00} about it");
        if(individual!=null)
        {
            action=individual.Plan(nameof(TamagochiWeatherPlay),"Weather",what,TamagochiActivity.Leisure,ActivityInterruptibility.ShortSafe,"The weather has turned",(result,reason)=>Cancel(art,reason,result),choice,replaceWander:true);
            if(action==null){nextTry=now+3;return false;}
            if(!individual.Confirm(action,TamagochiActionPhase.Executing)){individual.End(action,TamagochiActionOutcome.StartFailed,"Refused");action=null;nextTry=now+3;return false;}
        }
        if(rainbow)arch=MeadowWeather.Showers;answered=MeadowWeather.Turns;
        Active=true;Now=Part.Notice;time=total=0;turn=0;goal=actor.Position;length=rainbow ? 7 : feeling>.18f ? 13+7*(float)random.NextDouble() : feeling<-.18f ? 11+5*(float)random.NextDouble() : 4.5f;
        if(rainbow)Now=Part.Look;
        else if(feeling<-.18f && sky is SkyKind.Rain or SkyKind.Storm && Roof(actor) is {} dry)goal=dry;
        state.Mood.React(feeling>.18f ? TamagochiEmotion.Happy : feeling<-.18f ? sky==SkyKind.Storm ? TamagochiEmotion.Afraid : TamagochiEmotion.Sad : TamagochiEmotion.Curious,Math.Clamp(.2f+.3f*MathF.Abs(feeling),0,.6f),14,"weather",24);
        return true;
    }
    private static float Flat(Vector3 v)=>new Vector2(v.X,v.Z).Length();
    // Under a tree close by, on the side it comes from.
    private Queue<Vector3>? way;private float walk;
    private Vector3? Roof(CharacterBody3D actor)
    {
        way=null;walk=0;
        if(world==null || !GodotObject.IsInstanceValid(world))return null;
        var context=LeisureAreas.Context(area);
        // Among houses: in under the nearest roof, through the door.
        if(GroundMap.For(area) is {} map)
        {
            var dry=map.Reach(actor,context,p=>p.Roof,26).OrderBy(p=>p.Far-4*TamagochiCreativeSkills.Individual(id,"roof/"+p.Place.Id)).FirstOrDefault(p=>p.Far<.3f || GroundMap.Free(actor,p.Place.Spot));
            if(dry.Place==null)return null;
            way=new(dry.Way);walk=dry.Far;return dry.Place.Spot;
        }
        foreach(var at in Roofs(world).Where(p=>Flat(p-actor.Position)<17).OrderBy(p=>Flat(p-actor.Position)).Take(4))
            for(int i=0;i<5;i++)
            {
                var from=(actor.Position-at) with{Y=0};if(from.LengthSquared()<.01f)from=Vector3.Back;
                var spot=at+from.Normalized().Rotated(Vector3.Up,(i%2==0 ? 1 : -1)*.5f*((i+1)/2)+.5f*(TamagochiCreativeSkills.Individual(id,"lane")-.5f))*1.0f;
                var probe=TamagochiGroundNavigation.CheckPoint(actor,spot,context,actor.Position.Y);if(!probe.Ok)continue;
                if(TamagochiGroundNavigation.CheckSegment(actor,actor.Position,probe.Floor,context)==GroundRejection.None || TamagochiGroundNavigation.FindDetour(actor,actor.Position,probe.Floor,context)!=null)return probe.Floor;
            }
        return null;
    }
    internal static IEnumerable<Vector3> Roofs(Node3D world)
    {
        foreach(var node in world.GetChildren().OfType<Node3D>())
            if(node is FruitTree {IsFeeder:false,IsBranchSlot:false} tree)yield return tree.Position;
            else if(node.HasMeta("rain_roof"))yield return node.Position;
            else if(node.HasMeta("coastal_palm"))yield return node.Position+Vector3.Down*1.55f;
    }
    internal void Step(CharacterBody3D actor,Node3D art,PetState state,TamagochiMotion motion,float dt)
    {
        if(!Active)return;
        time+=dt;total+=dt;
        if(total>95+walk*.8f || state.Energy<=15 || motion.Airborne || motion.IsSwimmingAt(actor)){Cancel(art,"Something more important",TamagochiActionOutcome.ExecutionFailed);return;}
        if(Now==Part.Go)
        {
            if(Flat(goal-actor.Position)<.28f){Enter(art,Part.Bear);Shelters++;}
            else
            {
                while(way is {Count:>0} && Flat(way.Peek()-actor.Position)<.3f){way.Dequeue();route.ClearRoute("next corner");}
                var aim=route.Next(actor,way is {Count:>0} ? way.Peek() : goal);var toward=aim-actor.Position;toward.Y=0;toward=TamagochiMotion.AvoidNeighbors(actor,route.Steer(actor,toward,dt));
                bool moved=motion.Step(actor,toward,state,true,false,dt,false,out _);gait+=dt*Mathf.Clamp(motion.GroundSpeed*9,4,19);
                ImportedTamagochi.MovePose(art,gait,moved,false,false,motion.Sprinting,false,false);
                if(time>16+walk*.8f || route.Track(actor,aim,true,dt,TamagochiWalkingPace.Evaluate(state.Run,state.RunAbility,true))==WanderStatus.Failed)Enter(art,Part.Bear);
                return;
            }
        }
        motion.Step(actor,Vector3.Zero,state,false,false,dt,false,out _);
        void Pose(TamagochiFindGesture gesture,float t,float seconds)
        {
            ImportedTamagochi.FindPose(art,this,gesture,t,seconds,action);
            if(ImportedTamagochi.FindSound(gesture,t-dt,t) is {} cue && gesture is not (TamagochiFindGesture.Splash or TamagochiFindGesture.Knock))TamagochiSounds.Play(art,cue);
        }
        switch(Now)
        {
            case Part.Notice:
                Pose(TamagochiFindGesture.Gaze,time,1.7f);
                if(time>=1.7f)Enter(art,feeling>.18f ? Part.Enjoy : feeling<-.18f ? Flat(goal-actor.Position)>.5f ? Part.Go : Part.Bear : Part.Look);
                if(Now==Part.Enjoy)Dances++;
                break;
            case Part.Look:
                if(sky==SkyKind.Sunny || MeadowWeather.Rainbow>.3f)Turn(actor,-GardenSky.SunDirection,dt);
                Pose(turn%2==0 ? TamagochiFindGesture.Wonder : TamagochiFindGesture.Smile,time,2.4f);
                if(time>=2.4f){turn++;Again(art);if(total>=length)Finish(art,state);}
                break;
            case Part.Enjoy:
            {
                var list=sky switch
                {
                    SkyKind.Rain=>new[]{TamagochiFindGesture.Twirl,TamagochiFindGesture.Splash,TamagochiFindGesture.Gaze,TamagochiFindGesture.Cheer},
                    SkyKind.Storm=>new[]{TamagochiFindGesture.Cheer,TamagochiFindGesture.Wonder,TamagochiFindGesture.Splash},
                    SkyKind.Wind=>new[]{TamagochiFindGesture.Twirl,TamagochiFindGesture.Wave,TamagochiFindGesture.Cheer},
                    SkyKind.Fog=>new[]{TamagochiFindGesture.Peek,TamagochiFindGesture.Listen,TamagochiFindGesture.Wonder,TamagochiFindGesture.Twirl},
                    SkyKind.Cloudy=>new[]{TamagochiFindGesture.Gaze,TamagochiFindGesture.Smile,TamagochiFindGesture.Yawn},
                    _=>new[]{TamagochiFindGesture.Smile,TamagochiFindGesture.Twirl,TamagochiFindGesture.Gaze,TamagochiFindGesture.Cheer}
                };
                Pose(list[turn%list.Length],time,1.9f);state.EnjoyPlay(dt*.5f,"weather");
                if(time>=1.9f){turn++;Again(art);if(total>=length || Over)Finish(art,state);}
                break;
            }
            case Part.Bear:
            {
                // Under its tree it waits for the end of the shower, but not for ever.
                bool roofed=Flat(goal-actor.Position)<.5f && sky is SkyKind.Rain or SkyKind.Storm;
                var list=sky switch
                {
                    SkyKind.Storm=>new[]{TamagochiFindGesture.Cower,TamagochiFindGesture.CoverEars,TamagochiFindGesture.Peek},
                    SkyKind.Rain=>new[]{TamagochiFindGesture.ShakeOff,TamagochiFindGesture.Peek,TamagochiFindGesture.Cower},
                    SkyKind.Wind=>new[]{TamagochiFindGesture.CoverEars,TamagochiFindGesture.Cower},
                    SkyKind.Fog=>new[]{TamagochiFindGesture.Peek,TamagochiFindGesture.Cower,TamagochiFindGesture.Puzzle},
                    SkyKind.Sunny=>new[]{TamagochiFindGesture.Yawn,TamagochiFindGesture.CoverEars,TamagochiFindGesture.Shrug},
                    _=>new[]{TamagochiFindGesture.Yawn,TamagochiFindGesture.Shrug}
                };
                Pose(list[turn%list.Length],time,2.3f);
                if(time>=2.3f){turn++;Again(art);if(Over || total>=(roofed ? 70+walk*.8f : length)){if(roofed)Enter(art,Part.After);else Finish(art,state);}}
                break;
            }
            default:
                Pose(TamagochiFindGesture.ShakeOff,time,1.4f);if(time>=1.4f)Finish(art,state);break;
        }
    }
    private bool Drenched=>!AtRainbow && feeling<-.18f && (sky is SkyKind.Rain or SkyKind.Storm) && !Over;
    private bool Over=>sky is SkyKind.Rain or SkyKind.Storm && MeadowWeather.Rain<.3f;
    private static void Turn(CharacterBody3D actor,Vector3 way,float dt){way.Y=0;if(way.LengthSquared()>.01f)actor.Rotation=new(0,Mathf.LerpAngle(actor.Rotation.Y,Mathf.Atan2(way.X,way.Z),1-Mathf.Exp(-4*dt)),0);}
    private void Again(Node3D art){time=0;ImportedTamagochi.EndFindPose(art,this);}
    private void Enter(Node3D art,Part part){Now=part;time=0;ImportedTamagochi.EndFindPose(art,this);individual?.Progress(action,TamagochiActionPhase.Executing,part.ToString(),ActivityInterruptibility.ShortSafe);}
    private void Finish(Node3D art,PetState state)
    {
        Completed++;LastReason="Succeeded";nextTry=now+(feeling>.5f && sky is SkyKind.Rain or SkyKind.Fog or SkyKind.Wind ? 40 : 12);
        // Whoever loves it comes out to it again.
        if(feeling>.5f && !Over)answered=-1;
        // And whoever hates to be wet looks for a roof again while it goes on pouring.
        else if(Drenched){answered=-1;nextTry=now+20;}
        End(art,TamagochiActionOutcome.Success,"Had enough of the weather");
    }
    internal void Cancel(Node3D art,string reason="Interrupted",TamagochiActionOutcome result=TamagochiActionOutcome.Cancelled)
    {if(!Active)return;LastReason=reason;nextTry=archFrom=now+15;if(Drenched)answered=-1;End(art,result,reason);}
    private void End(Node3D art,TamagochiActionOutcome result,string reason)
    {
        Active=false;route.ClearRoute();
        if(GodotObject.IsInstanceValid(art)){ImportedTamagochi.EndFindPose(art,this);ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);}
        var done=action;action=null;individual?.End(done,result,reason);
    }
}
