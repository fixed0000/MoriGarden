using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// G.4: who is singing right now (the garden's stage). Singers register for the length of their song;
// listeners and the audience count read it. Presentation registry only: no simulation state.
internal static class ChaoSongStage
{
    internal sealed record Singer(CharacterBody3D Body,Node3D Art,string Id,int Song,int Level);
    private static readonly List<Singer> singers=new();
    private static int songs;
    // At most this many Chao sing at once in one area (no choir of overlapping voices).
    internal const int MaximumSingers=2;
    internal static int NextSong()=>++songs;
    private static void Clean(){singers.RemoveAll(s=>!GodotObject.IsInstanceValid(s.Body) || !s.Body.IsInsideTree() || !GodotObject.IsInstanceValid(s.Art));Publish();}
    private static void Publish()=>ChaoCreativeSkills.SetPerformers(ChaoCreativeSkills.Singing,singers.Select(s=>s.Id));
    internal static IReadOnlyList<Singer> Active{get{Clean();return singers.ToArray();}}
    internal static int ActiveIn(World3D? world){Clean();return singers.Count(s=>s.Body.GetWorld3D()==world);}
    internal static void Begin(Singer singer){Clean();singers.RemoveAll(s=>s.Body==singer.Body);singers.Add(singer);Publish();}
    internal static void End(CharacterBody3D body){singers.RemoveAll(s=>s.Body==body || !GodotObject.IsInstanceValid(s.Body));Publish();}
    // Awake Chao around a point (the audience a singer would have).
    internal static int Audience(CharacterBody3D actor,float radius)
    {
        if(!actor.IsInsideTree())return 0;
        int count=0;
        foreach(var node in actor.GetTree().GetNodesInGroup("GardenChao"))
            if(node is CharacterBody3D other && other!=actor && other.Visible && other.IsInsideTree() && other.GetWorld3D()==actor.GetWorld3D() &&
               other.Position.DistanceTo(actor.Position)<=radius)count++;
        return count;
    }
}

// G.4: a Chao sings on its own: a short branch of ChaoLeisure (like observation), one lifecycle action
// "Singing" of the Leisure category: the coordinator chose Leisure (character, boredom, habits, rhythm,
// repetition), and in a free leisure moment the creative policy decides whether this Chao feels like
// singing (ChaoCreativePolicy). It then prepares (a breath), sings one whole performance of its level
// (ChaoSongbook) and ends calmly; no new thought per note, phrase or movement. A pick-up, sleep, a
// critical need, a zone change, a higher-priority action or a level set to 0 ends it at once, with a
// short fade of the voice. A Chao without the skill never draws a random number here, so its garden
// life is exactly what it was before G.4.
internal sealed class ChaoSinging
{
    private ChaoIndividualAction? individual;
    private ChaoAction? action;
    private CharacterBody3D? body;
    private Node3D? art;
    private PetState? state;
    private string id="";
    private Random random=new(4421);
    private bool bound;
    private double now,readyAt,lastCompletedAt=double.NegativeInfinity;
    private SongAudio? audio;
    private float elapsed,phaseTime;
    private int performances,song;
    private bool sitting;
    internal void BindLifecycle(ChaoIndividualAction binding)=>individual=binding;
    internal void Bind(string stableId,double seconds)
    {
        if(!bound)
        {
            int seed=4421;foreach(char c in stableId)seed=unchecked(seed*31+c);random=new(seed);bound=true;id=stableId;
            readyAt=seconds+20+random.NextDouble()*25; // not straight after loading
        }
        if(seconds<now)readyAt=Math.Min(readyAt,seconds+20);
        now=seconds;
    }
    internal bool Active=>audio!=null;
    // A song is one action of this Chao's own frame: if its autonomy frames keep passing without the
    // song being stepped (another part of the frame took the body: a short pause after an action is
    // tolerated), the song ends cleanly instead of hanging in the air.
    private bool stepped;
    private float unstepped;
    internal const float UnsteppedLimit=.6f;
    internal void BeginFrame(float dt)
    {
        unstepped=stepped || audio==null ? 0 : unstepped+dt;
        stepped=false;
        if(audio!=null && unstepped>UnsteppedLimit)Cancel("Another action took the body",ChaoActionOutcome.Interrupted);
    }
    internal string Phase { get; private set; }="Inactive";
    internal int Completed { get; private set; }
    internal int Cancelled { get; private set; }
    internal int Started { get; private set; }
    // Free leisure moments that reached the wish (diagnostics: how often singing was considered).
    internal int Considered { get; private set; }
    internal int Wished { get; private set; }
    internal string LastReason { get; private set; }="None";
    internal string LastAdmission { get; private set; }="Not evaluated";
    internal CreativeDesire? LastDesire { get; private set; }
    internal SongPerformance? Current=>audio?.Performance;
    internal int Level=>audio?.Performance.Level ?? 0;
    internal float Elapsed=>elapsed;
    internal bool Sitting=>sitting;
    internal double ReadyIn=>Math.Max(0,readyAt-now);
    internal ActivityInterruptibility Interruptibility=>Phase=="Sing" ? ActivityInterruptibility.ShortSafe : ActivityInterruptibility.LongOptional;
    private static bool Valid(Node? node)=>node!=null && GodotObject.IsInstanceValid(node) && node.IsInsideTree();

    // Whether the place lets a Chao sing: dry, ordinary ground of the area.
    internal static bool SuitablePlace(CharacterBody3D actor,ChaoMotion motion,string area)=>
        !motion.IsSwimmingAt(actor) && !motion.Airborne && !motion.WallClimbing && LeisureAreas.OnGround(area,actor.Position);

    // Counted as a leisure target: only a Chao that knows how to sing, outside its re-use period.
    internal int Targets(PetState chao)=>ChaoCreativeSkills.Level(chao,ChaoCreativeSkills.Singing)>0 && now>=readyAt ? 1 : 0;

    internal CreativeDesire Desire(CharacterBody3D actor,PetState chao,ChaoMotion motion,string area)=>
        ChaoCreativePolicy.Evaluate(chao,id,ChaoCreativeSkills.Singing,new CreativeContext(now,readyAt,
            ChaoSongStage.Audience(actor,ChaoCreativeSkills.AudienceRadius),SuitablePlace(actor,motion,area),now-lastCompletedAt<2*ChaoCreativeSkills.Singing.CooldownSeconds));

    // A free leisure moment: maybe sing. No random draw at all for a Chao without the skill.
    internal bool MaybeBegin(CharacterBody3D actor,Node3D visual,PetState chao,ChaoMotion motion,string area)
    {
        if(Active || ChaoCreativeSkills.Level(chao,ChaoCreativeSkills.Singing)<=0){LastAdmission="Singing not learned";return false;}
        if(now<readyAt){LastAdmission="Re-use period";return false;}
        if(ChaoSongStage.ActiveIn(actor.GetWorld3D())>=ChaoSongStage.MaximumSingers){LastAdmission="Enough singers nearby";return false;}
        var desire=Desire(actor,chao,motion,area);LastDesire=desire;Considered++;
        if(!desire.Wants){LastAdmission=desire.Reason;return false;}
        Wished++;
        if(!ChaoDecisionEngine.PassesProbability(random.NextDouble(),desire.Probability)){LastAdmission="Chose something else";readyAt=now+8;return false;}
        return TryBegin(actor,visual,chao,desire,motion,area);
    }

    // Starts a song now (checks call it directly with a fixed desire): only on dry, ordinary ground.
    internal bool TryBegin(CharacterBody3D actor,Node3D visual,PetState chao,CreativeDesire? desire,ChaoMotion motion,string area)
    {
        int level=ChaoCreativeSkills.Level(chao,ChaoCreativeSkills.Singing);
        if(Active || level<=0){LastAdmission=Active ? "Already singing" : "Singing not learned";return false;}
        if(!SuitablePlace(actor,motion,area) || motion.LeavingPond){LastAdmission="No suitable place";return false;}
        if(chao.Health?.ShowingSymptom!=null){LastAdmission="Showing a symptom";return false;}
        var theme=ChaoSongbook.ThemeFor(id,performances);
        var option=new ChaoOption("Singing",theme.Id,ChaoFeasibility.Routine,"Knows how to sing (level "+level+")",0,NeedSatisfaction:chao.Needs.Evaluate().Priorities.First(n=>n.Need==ChaoNeed.Boredom).Weight);
        var decision=new ChaoDecision(option,desire?.Reason ?? "Feels like singing");
        if(individual!=null)
        {
            action=individual.Plan(nameof(ChaoSinging),"Singing",theme.Title,ChaoActivity.Leisure,ActivityInterruptibility.LongOptional,
                "Feels like singing",(result,reason)=>Cancel(reason,result),decision,replaceWander:true);
            if(action==null){LastAdmission="Action slot unavailable";return false;}
            // The lifecycle starts an action in Approaching or Executing; the breath before the song is
            // the first part of the execution (one whole action, no separate thought).
            if(!individual.Confirm(action,ChaoActionPhase.Executing))
            {individual.End(action,ChaoActionOutcome.StartFailed,"Singing confirmation refused");action=null;LastAdmission="Confirmation refused";return false;}
            action.ExecutionPhase="Taking a breath";
        }
        body=actor;art=visual;state=chao;
        var voice=SongVoice.For(id,chao.Personality);
        audio=ChaoSongbook.Render(ChaoSongbook.Perform(theme,level,voice,id,performances),voice);
        performances++;Started++;song=ChaoSongStage.NextSong();
        sitting=ImportedChao.CrawlsByNature(visual);
        elapsed=phaseTime=0;Phase="Prepare";LastAdmission="Accepted";LastReason="None";
        ChaoSongStage.Begin(new(actor,visual,id,song,level));
        stepped=true;
        return true;
    }

    // One frame of the song. Returns false once the branch has ended.
    internal bool Step(CharacterBody3D actor,Node3D visual,PetState chao,ChaoMotion motion,float dt)
    {
        if(audio==null)return false;
        stepped=true;
        if(!ReferenceEquals(actor,body) || !Valid(actor) || !GodotObject.IsInstanceValid(visual)){Cancel("Body changed",ChaoActionOutcome.Interrupted);return false;}
        art=visual;state=chao;
        if(ChaoCreativeSkills.Level(chao,ChaoCreativeSkills.Singing)<=0){Cancel("Singing level set to 0",ChaoActionOutcome.Cancelled);return false;}
        if(chao.RestCycle.IsSleeping() || ChaoDecisionEngine.CriticalNeed(chao) || chao.Energy<=ChaoCreativeSkills.Singing.MinimumEnergy-8 ||
           motion.Airborne || motion.IsSwimmingAt(actor) || chao.Carry.Held)
        {Cancel("Urgent physical state",ChaoActionOutcome.Interrupted);return false;}
        motion.Step(actor,Vector3.Zero,chao,false,false,dt,false,out _);
        phaseTime+=dt;
        const float prepare=.7f, finish=.65f;
        switch(Phase)
        {
            case "Prepare":
            {
                float k=Mathf.Clamp(phaseTime/prepare,0,1);
                ImportedChao.SingPose(visual,this,new(phaseTime,0,.6f,audio.Performance.Level,sitting,Mathf.SmoothStep(0,1,k),Breath:k>.3f));
                if(phaseTime>=prepare)
                {
                    Phase="Sing";phaseTime=0;
                    ImportedChao.PlaySong(visual,this,audio);
                    individual?.Progress(action,ChaoActionPhase.Executing,"Singing "+ChaoSongbook.Theme(audio.Performance.ThemeId).Title+" (level "+audio.Performance.Level+")",ActivityInterruptibility.ShortSafe);
                }
                return true;
            }
            case "Sing":
            {
                elapsed=ImportedChao.SongPosition(visual,this,phaseTime);
                float t=Math.Max(elapsed,phaseTime>.05f && !ImportedChao.SongPlaying(visual,this) ? phaseTime : elapsed);
                ImportedChao.SingPose(visual,this,new(t,audio.MouthAt(t),Contour(audio.Performance,t),audio.Performance.Level,sitting,1,InBreath(audio.Performance,t)));
                Face(visual,audio.Performance,t);
                if(t>=audio.Seconds-.02f)
                {
                    Phase="Finish";phaseTime=0;
                    individual?.Progress(action,ChaoActionPhase.Evaluating,"Finishing the song",ActivityInterruptibility.LongOptional);
                }
                return true;
            }
            default:
            {
                float k=Mathf.Clamp(phaseTime/finish,0,1);
                ImportedChao.SingPose(visual,this,new(phaseTime+audio.Seconds,0,.5f,audio.Performance.Level,sitting,1-Mathf.SmoothStep(0,1,k),false));
                ImportedChao.Express(visual,this,audio.Performance.Level>=3 ? ChaoExpression.Happy : ChaoExpression.Neutral,.3f,.5f+.1f*audio.Performance.Level);
                if(phaseTime<finish)return true;
                int level=audio.Performance.Level;
                Completed++;lastCompletedAt=now;
                readyAt=now+ChaoCreativeSkills.Cooldown(ChaoCreativeSkills.Singing,id);
                chao.Mood.React(ChaoEmotion.Happy,.12f+.04f*level,6,"singing",15);
                End(ChaoActionOutcome.Success,"Finished the song");LastReason="Succeeded";
                return false;
            }
        }
    }

    // The melody's height at a moment (0 lowest … 1 highest note of the song).
    private static float Contour(SongPerformance p,float t)
    {
        var note=p.Notes.LastOrDefault(n=>n.Start<=t) ?? p.Notes[0];
        float low=p.Notes.Min(n=>n.Semitones),high=p.Notes.Max(n=>n.Semitones);
        return high>low ? (note.Semitones-low)/(high-low) : .5f;
    }
    private static bool InBreath(SongPerformance p,float t)=>p.Notes.Any(n=>n.Gap>.1f && t>=n.Start-n.Gap && t<n.Start);
    // The face of a singer: concentration at the first level, a light smile from the third, a happy
    // smile on the long notes of a master. One owner (this executor), released with the song.
    private void Face(Node3D visual,SongPerformance p,float t)
    {
        var note=p.Notes.LastOrDefault(n=>n.Start<=t);
        bool longNote=note!=null && note.Seconds>=.8f && t-note.Start>.25f;
        var face=p.Level switch{1=>ChaoExpression.Focused,2=>ChaoExpression.Neutral,3=>ChaoExpression.Happy,_=>longNote ? ChaoExpression.Delighted : ChaoExpression.Happy};
        ImportedChao.Express(visual,this,face,.3f,.35f+.12f*p.Level);
    }

    internal void Cancel(string reason="Interrupted",ChaoActionOutcome result=ChaoActionOutcome.Cancelled)
    {
        if(audio==null)return;
        Cancelled++;LastReason=reason;readyAt=Math.Max(readyAt,now+45);
        End(result,reason);
    }
    private void End(ChaoActionOutcome result,string reason)
    {
        var visual=art;var actor=body;
        audio=null;Phase="Inactive";elapsed=phaseTime=0;
        if(visual!=null && GodotObject.IsInstanceValid(visual)){ImportedChao.StopSong(visual,this);ImportedChao.EndSingPose(visual,this);}
        if(actor!=null)ChaoSongStage.End(actor);
        body=null;art=null;
        var ended=action;action=null;
        individual?.End(ended,result,reason);
    }
    internal object Snapshot()=>new{active=Active,phase=Phase,level=Level,theme=audio?.Performance.ThemeId,elapsed=MathF.Round(elapsed,2),
        seconds=audio==null ? 0 : MathF.Round(audio.Seconds,2),sitting,started=Started,completed=Completed,cancelled=Cancelled,lastReason=LastReason,
        lastAdmission=LastAdmission,readyIn=Math.Round(ReadyIn,1),probability=LastDesire?.Probability ?? 0,considered=Considered,wished=Wished};
}

// G.4: how a Chao takes a song it hears (phase 8c of its own autonomy frame, after a symptom). Hearing
// is the existing sight/eye system plus distance: once per song it decides, by its own character, mood
// and what it is doing, to stop and listen for a moment (only on a free walk or between actions, its
// walk paused like for a greeting), to turn its head to the singer (any action continues), or to carry
// on. Nobody is forced: many Chao ignore a song, and no reaction ever cancels an action.
internal sealed class ChaoSongListener
{
    internal const float HearingRadius=7.5f;
    private float scan;
    private int reactedSong=-1;
    private ChaoSongStage.Singer? listening;
    private float listenLeft,glanceLeft;
    private ChaoAction? host;
    private string hostPhase="";
    private ChaoSongStage.Singer? glancing;
    private bool steppedThisFrame,steppedLastFrame;
    internal int Listened { get; private set; }
    internal int Glanced { get; private set; }
    internal int Ignored { get; private set; }
    internal string LastChoice { get; private set; }="None";
    internal bool Listening=>listening!=null;
    private readonly object glanceOwner=new();

    internal void BeginFrame(Node3D? art)
    {
        steppedLastFrame=steppedThisFrame;steppedThisFrame=false;
        if(listening!=null && !steppedLastFrame)Stop(art,"interrupted");
    }

    // True: the listening pause owns this frame.
    internal bool Step(in ChaoAutonomyContext c,IChaoFrameEnvironment env,float dt,bool bodyFree)
    {
        var self=c.Owner;
        if(listening!=null)
        {
            if(!bodyFree || !ChaoSongStage.Active.Contains(listening) || !GodotObject.IsInstanceValid(listening.Body)){Stop(c.Visual,"song over");return false;}
            listenLeft-=dt;
            if(listenLeft<=0){Stop(c.Visual,"listened");return false;}
            steppedThisFrame=true;
            var toward=listening.Body.Position-self.Position;toward.Y=0;
            if(toward.LengthSquared()>.01f)self.Rotation=new(0,Mathf.LerpAngle(self.Rotation.Y,Mathf.Atan2(toward.X,toward.Z),1-Mathf.Exp(-3*dt)),0);
            ImportedChao.MovePose(c.Visual,0,false,false,false,false,false,false);
            ImportedChao.Attend(c.Visual,this,listening.Body.Position+Vector3.Up*.35f,40,.3f);
            ImportedChao.Express(c.Visual,this,c.State.Mood.Snapshot.Valence>=0 ? ChaoExpression.Happy : ChaoExpression.Curious,.3f,.55f);
            return true;
        }
        if(glancing!=null)
        {
            glanceLeft-=dt;
            if(glanceLeft<=0 || !GodotObject.IsInstanceValid(glancing.Body))glancing=null;
            else ImportedChao.Attend(c.Visual,glanceOwner,glancing.Body.Position+Vector3.Up*.35f,25,.3f);
        }
        scan-=dt;
        if(scan>0)return false;
        scan=.5f;
        if(c.State.RestCycle.IsSleeping() || ImportedChao.Sings(c.Visual))return false;
        var singer=ChaoSongStage.Active.Where(s=>s.Body!=self && s.Body.GetWorld3D()==self.GetWorld3D() && s.Body.Position.DistanceTo(self.Position)<=HearingRadius)
            .OrderBy(s=>s.Body.Position.DistanceSquaredTo(self.Position)).FirstOrDefault();
        if(singer==null || singer.Song==reactedSong)return false;
        reactedSong=singer.Song;
        bool free=bodyFree && env.SymptomAllowed;
        var choice=Choose(c.State,c.Id,singer,free,ChaoPerception.SeesPeer(self,singer.Body));
        LastChoice=choice;
        switch(choice)
        {
            case "listen":
                Listened++;listening=singer;listenLeft=2.4f+3f*ChaoCreativeSkills.Individual(c.Id+"/"+singer.Song,"listen/length");
                host=env.SymptomHost;
                if(host!=null){hostPhase=host.ExecutionPhase;host.ExecutionPhase="Listening to a song";host.Navigation="Paused";}
                c.State.Mood.React(ChaoEmotion.Happy,.06f+.03f*singer.Level,6,"heard-singing",12);
                steppedThisFrame=true;
                return true;
            case "glance":
                Glanced++;glancing=singer;glanceLeft=1.2f+1.2f*ChaoCreativeSkills.Individual(c.Id+"/"+singer.Song,"glance/length");
                if(c.State.Mood.Snapshot.Valence>=0)c.State.Mood.React(ChaoEmotion.Curious,.05f,4,"heard-singing",10);
                return false;
            default:
                Ignored++;return false;
        }
    }

    // Each Chao decides once per song by its own character and mood; a busy Chao at most glances.
    internal static string Choose(PetState state,string listenerId,ChaoSongStage.Singer singer,bool free,bool sees)
    {
        var mood=state.Mood.Snapshot;
        if(mood.DominantEmotion is ChaoEmotion.Afraid or ChaoEmotion.Frustrated or ChaoEmotion.Sleepy && mood.EmotionIntensity>.4f)return "ignore";
        var t=ChaoPersonalityActivityWeights.Normalize(state.Personality);
        float listen=free ? Math.Max(0,.22f+.20f*t.Curious+.15f*t.Kindness-.15f*t.Solitude+.10f*Math.Max(0,mood.Valence)+.04f*singer.Level) : 0;
        float glance=Math.Max(.05f,.40f+.15f*t.Curious-.10f*t.Solitude+(sees ? .05f : 0));
        float ignore=Math.Max(.08f,.30f+.25f*t.Solitude-.10f*t.Curious+(free ? 0 : .20f));
        float u=ChaoCreativeSkills.Individual(listenerId+"/"+singer.Id+"/"+singer.Song,"listener")*(listen+glance+ignore);
        return u<listen ? "listen" : u<listen+glance ? "glance" : "ignore";
    }

    private void Stop(Node3D? art,string reason)
    {
        if(host is {Outcome:null} walk && walk.ExecutionPhase=="Listening to a song")walk.ExecutionPhase=hostPhase;
        host=null;hostPhase="";listening=null;listenLeft=0;
        if(art!=null && GodotObject.IsInstanceValid(art)){ImportedChao.ReleaseAttention(art,this);ImportedChao.ClearExpression(art,this);}
    }
    internal void Cancel(Node3D? art){Stop(art,"cancelled");glancing=null;}
    internal object Snapshot()=>new{listening=Listening,listened=Listened,glanced=Glanced,ignored=Ignored,lastChoice=LastChoice};
}
