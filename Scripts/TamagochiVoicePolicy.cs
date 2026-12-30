using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public enum TamagochiVocalKind { Neutral, Happy, Excited, Curious, Sad, Frustrated, Startled, SleepBreath, Snore, Grumble, Scold, Huff, Yelp, Coo, Cheer, Sigh }
internal enum TamagochiVocalPriority { Sleep=1, Ambient=2, Emotional=3, Important=4, Animation=5 }
public sealed record TamagochiVoiceProfile(float BasePitchMultiplier,float ChattyMultiplier,float EnergeticAdjustment,float CuriousAdjustment)
{
    internal static uint Hash(string id){uint h=2166136261;foreach(char c in "MoriGarden/voice/v1/"+id){h=unchecked((h^(byte)c)*16777619);h=unchecked((h^(byte)(c>>8))*16777619);}return h;}
    public static TamagochiVoiceProfile For(string id,TamagochiPersonality? p)=>new(.94f+.12f*(Hash(id)/(float)uint.MaxValue),1-.20f*T(p?.Chatty),1+.08f*T(p?.Energetic),1+.06f*T(p?.Curious));
    private static float T(int? x)=>Math.Clamp((x ?? 0)/100f,-1,1);
    public float Pitch(TamagochiVocalKind kind,float variation=0)=>Math.Clamp(BasePitchMultiplier*(1+Math.Clamp(variation,-.025f,.025f))*
        (kind is TamagochiVocalKind.Happy or TamagochiVocalKind.Excited ? EnergeticAdjustment : kind==TamagochiVocalKind.Curious ? CuriousAdjustment : 1),.80f,1.35f);
}
internal sealed record TamagochiVocalSignal(TamagochiVocalKind Kind,TamagochiVocalPriority Priority,string Source,double At);
// Accepted Mood events only. Private PetState runtime ownership; editor rebind carries this same bounded mailbox.
internal sealed class TamagochiVocalSignals
{
    private readonly List<TamagochiVocalSignal> pending=new();
    private readonly HashSet<string> seen=new(StringComparer.Ordinal);
    private readonly Queue<string> order=new();
    internal int Count=>pending.Count;
    internal void Accept(TamagochiStateEvent kind,string source,string? contact,double now)
    {
        TamagochiVocalKind? voice=kind switch {
            TamagochiStateEvent.MealFinished or TamagochiStateEvent.PlayerContact or TamagochiStateEvent.PositiveSocial or TamagochiStateEvent.DiscoveryFinished=>TamagochiVocalKind.Happy,
            TamagochiStateEvent.PlayFinished=>TamagochiVocalKind.Excited,TamagochiStateEvent.DiscoveryNoticed=>TamagochiVocalKind.Curious,
            TamagochiStateEvent.UnpleasantContact or TamagochiStateEvent.WakeDisturbed=>TamagochiVocalKind.Frustrated,TamagochiStateEvent.Frightened=>TamagochiVocalKind.Startled,_=>null};
        if(voice==null)return;
        Expire(now);string key=kind+":"+(contact ?? source+"@"+now.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
        if(!seen.Add(key))return;order.Enqueue(key);while(order.Count>128)seen.Remove(order.Dequeue());
        if(pending.Count==8)pending.RemoveAt(0);
        pending.Add(new(voice.Value,kind is TamagochiStateEvent.Frightened or TamagochiStateEvent.UnpleasantContact or TamagochiStateEvent.WakeDisturbed ? TamagochiVocalPriority.Important : TamagochiVocalPriority.Emotional,kind+":"+source,now));
    }
    internal void Expire(double now)=>pending.RemoveAll(s=>now-s.At>3 || now<s.At);
    internal TamagochiVocalSignal? Take(double now,bool importantOnly=false){Expire(now);var s=pending.Where(s=>!importantOnly || s.Priority==TamagochiVocalPriority.Important).OrderByDescending(s=>s.Priority).ThenByDescending(s=>s.At).FirstOrDefault();if(s!=null)pending.Clear();return s;}
    internal void Clear()=>pending.Clear();
}
public sealed record TamagochiVocalDiagnostic(string StableTamagochiId,float BasePitchMultiplier,float ChattyMultiplier,float EnergeticVocalAdjustment,
    string CurrentVocalKind,string LastVocalKind,string LastVocalSource,int CurrentPriority,double TimeUntilNextAmbientVoice,
    double EmotionalCooldownRemaining,string CurrentAudioChannel,bool WhetherVocalIsPlaying,string SuppressionReason,int NumberOfPendingSignals,
    int AmbientCount,int EmotionalCount,int SpecialCount,int SleepCount,int PriorityConflicts,float MaximumPitch);
internal sealed record TamagochiVoiceDecision(TamagochiVocalKind Kind,TamagochiVocalPriority Priority,string Source,float Pitch,float Duration);
// One executor's pure scheduling/arbitration. No gameplay writes and no shared random stream.
internal sealed class TamagochiVoicePolicy
{
    internal const double MinimumAmbientInterval=15,MinimumEmotionalInterval=4,SameReactionCooldown=10;
    private readonly Random random;
    private readonly Dictionary<TamagochiVocalKind,double> lastReaction=new();
    private bool initialized,wasSleeping;
    private double now,nextAmbient,lastEmotion=double.NegativeInfinity,busyUntil,lastAmbient=double.NegativeInfinity;
    private TamagochiVoiceDecision? current,last;
    private int ambient,emotional,special,sleep,conflicts;
    private float maxPitch;
    internal string Id {get;}
    internal string Suppression {get;private set;}="Not stepped";
    internal TamagochiVoiceProfile Profile {get;private set;}
    internal TamagochiVoicePolicy(string id,int? seed=null){Id=id;random=new(seed ?? unchecked((int)TamagochiVoiceProfile.Hash(id)));Profile=TamagochiVoiceProfile.For(id,null);}
    internal double Interval(TamagochiPersonality? p)=>Math.Max(15,(19+20*random.NextDouble())*TamagochiVoiceProfile.For(Id,p).ChattyMultiplier);
    internal static TamagochiVocalKind? FromMood(TamagochiEmotion emotion)=>emotion switch {
        TamagochiEmotion.Happy=>TamagochiVocalKind.Happy,TamagochiEmotion.Excited=>TamagochiVocalKind.Excited,TamagochiEmotion.Curious=>TamagochiVocalKind.Curious,
        TamagochiEmotion.Sad or TamagochiEmotion.Lonely=>TamagochiVocalKind.Sad,TamagochiEmotion.Frustrated=>TamagochiVocalKind.Frustrated,TamagochiEmotion.Afraid=>TamagochiVocalKind.Startled,
        TamagochiEmotion.Sleepy=>null,_=>TamagochiVocalKind.Neutral};
    internal const float SnoreSeconds=1.65f;
    internal static float Duration(TamagochiVocalKind kind)=>kind switch {TamagochiVocalKind.Startled=>.24f,TamagochiVocalKind.SleepBreath=>.82f,TamagochiVocalKind.Snore=>SnoreSeconds,TamagochiVocalKind.Frustrated=>.55f,TamagochiVocalKind.Grumble=>.62f,TamagochiVocalKind.Scold=>.66f,TamagochiVocalKind.Huff=>.30f,TamagochiVocalKind.Yelp=>.26f,TamagochiVocalKind.Coo=>.52f,TamagochiVocalKind.Cheer=>.58f,TamagochiVocalKind.Sigh=>.60f,TamagochiVocalKind.Sad=>.36f,_=>.36f};
    internal TamagochiVoiceDecision? Request(TamagochiVocalKind kind,TamagochiVocalPriority priority,string source,TamagochiPersonality? p)
    {
        Profile=TamagochiVoiceProfile.For(Id,p);
        if(!initialized){initialized=true;nextAmbient=now+Interval(p);}
        if(now<busyUntil && current!=null && priority!=TamagochiVocalPriority.Animation){conflicts++;Suppression="Voice finishing / priority protected";return null;}
        if(priority is TamagochiVocalPriority.Emotional or TamagochiVocalPriority.Important && (now-lastEmotion<4 || lastReaction.TryGetValue(kind,out double at) && now-at<10))
        {Suppression="Emotional/same-reaction cooldown";return null;}
        if(priority==TamagochiVocalPriority.Ambient && lastReaction.TryGetValue(kind,out double repeated) && now-repeated<10)
        {Suppression="Same-reaction cooldown";return null;}
        if(priority==TamagochiVocalPriority.Ambient && now-lastAmbient<15){Suppression="Ambient minimum interval";return null;}
        var d=new TamagochiVoiceDecision(kind,priority,source,Profile.Pitch(kind,(float)(random.NextDouble()-.5)*.04f),Duration(kind));
        current=last=d;busyUntil=now+d.Duration/d.Pitch;maxPitch=Math.Max(maxPitch,d.Pitch);Suppression="";
        if(priority==TamagochiVocalPriority.Ambient){ambient++;lastAmbient=now;}
        else if(priority==TamagochiVocalPriority.Animation)special++;
        else if(priority==TamagochiVocalPriority.Sleep)sleep++;
        else {emotional++;lastEmotion=now;}
        if(priority is TamagochiVocalPriority.Ambient or TamagochiVocalPriority.Emotional or TamagochiVocalPriority.Important)lastReaction[kind]=now;
        return d;
    }
    internal TamagochiVoiceDecision? Step(float dt,TamagochiPersonality? p,TamagochiMoodSnapshot mood,bool sleeping,bool snore,bool allowed,string reason,TamagochiVocalSignals signals,double eventNow,bool importantAllowed=false)
    {
        if(!float.IsFinite(dt) || dt<0)throw new ArgumentException("Invalid vocal interval");
        now+=dt;Profile=TamagochiVoiceProfile.For(Id,p);if(now>=busyUntil)current=null;Suppression="";signals.Expire(eventNow);
        if(!initialized || sleeping!=wasSleeping)
        {bool transition=initialized;initialized=true;wasSleeping=sleeping;nextAmbient=now+(sleeping ? .8 : Interval(p));if(transition || sleeping)signals.Clear();current=null;busyUntil=now;Suppression="State transition warm-up";return null;}
        if(sleeping)
        {
            signals.Clear();if(!allowed){Suppression=reason;return null;}
            if(now<nextAmbient)return null;
            nextAmbient=now+(snore ? 3.5+random.NextDouble()*1.5 : 5+random.NextDouble()*3);
            return Request(snore ? TamagochiVocalKind.Snore : TamagochiVocalKind.SleepBreath,TamagochiVocalPriority.Sleep,"sleep",p);
        }
        if(now<busyUntil){Suppression="Existing voice owns channel";return null;}
        var signal=allowed ? signals.Take(eventNow) : importantAllowed ? signals.Take(eventNow,true) : null;
        if(signal!=null){var d=Request(signal.Kind,signal.Priority,signal.Source,p);if(d!=null)return d;}
        if(!allowed){Suppression=reason;if(now>=nextAmbient)nextAmbient=now+Interval(p);return null;}
        if(now<nextAmbient)return null;
        nextAmbient=now+Interval(p);var kind=FromMood(mood.DominantEmotion);
        if(kind==null){Suppression="Awake Sleepy";return null;}
        return Request(kind.Value,TamagochiVocalPriority.Ambient,"ambient mood",p);
    }
    internal TamagochiVocalDiagnostic Diagnostic(int pending)=>new(Id,Profile.BasePitchMultiplier,Profile.ChattyMultiplier,Profile.EnergeticAdjustment,
        current?.Kind.ToString() ?? "None",last?.Kind.ToString() ?? "None",last?.Source ?? "None",current==null ? 0 : (int)current.Priority,
        Math.Max(0,nextAmbient-now),Math.Max(0,4-(now-lastEmotion)),"TamagochiVoice",current!=null,Suppression,pending,ambient,emotional,special,sleep,conflicts,maxPitch);
}
