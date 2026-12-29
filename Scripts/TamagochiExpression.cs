using System;

namespace Mori;

public enum TamagochiExpression { Neutral,Happy,Delighted,Curious,Surprised,Sad,Afraid,Annoyed,Sleepy,Focused,Angry }
// Eyes for poses driven by sport clips: what the clip asks of the common expression layer (TamagochiExpressionLayer.Sport).
public enum SportFace { Neutral,Focused,Closed,Happy,Sad,Tired,Hurt,Surprised }
internal enum TamagochiPoseKind { Idle,Walk,Crawl,Water,Air,Rest,Sleep,Rise,Thought,Interaction,Grip,Distress,Held }
public static class TamagochiExpressiveness
{
    // Mood mapping is shared by free Idle and Walk; action/physical faces keep priority.
    public static TamagochiExpression FromMood(TamagochiMoodSnapshot mood) => mood.DominantEmotion switch
    {
        TamagochiEmotion.Happy=>TamagochiExpression.Happy,TamagochiEmotion.Excited=>TamagochiExpression.Delighted,
        TamagochiEmotion.Curious=>TamagochiExpression.Curious,TamagochiEmotion.Sad or TamagochiEmotion.Lonely=>TamagochiExpression.Sad,
        TamagochiEmotion.Frustrated=>TamagochiExpression.Annoyed,TamagochiEmotion.Afraid=>TamagochiExpression.Afraid,
        TamagochiEmotion.Sleepy=>TamagochiExpression.Sleepy,_=>TamagochiExpression.Neutral
    };
    public static float PersonalityMultiplier(TamagochiExpression expression,TamagochiPersonality? personality)=>expression switch
    {
        TamagochiExpression.Happy or TamagochiExpression.Delighted=>1+.12f*Math.Clamp(personality?.Energetic ?? 0,-100,100)/100f,
        TamagochiExpression.Curious=>1+.10f*Math.Clamp(personality?.Curious ?? 0,-100,100)/100f,
        _=>1
    };
    public static float VisualIntensity(float moodIntensity,TamagochiExpression expression,TamagochiPersonality? personality)
        =>Math.Clamp(moodIntensity*PersonalityMultiplier(expression,personality),0,1);
    // A mood that comes only from the slow meters (low Joy, loneliness, tiredness, hunger) and not from something
    // that just happened is a background state: like SA2, the Tamagochi keeps its ordinary face with only a light
    // tint of it. Reactions to events keep their full strength; positive moods are not limited.
    // Stable pickup comfort, kept separately from the current accepted emotional reactions.
    // Being lifted is not a bad thing in itself. The expression layer still shows a fresh upset; here the
    // Tamagochi's relationship with the player, a few kindly/solitary traits and its mood decide between a smile,
    // its ordinary face and a cross one. The slow Joy meter only nudges the choice.
    public static (TamagochiExpression Face,float Intensity,string Reason) HeldReaction(PetState? state)
    {
        if(state==null)return (TamagochiExpression.Neutral,0,"No bound Tamagochi");
        float like=.6f*Math.Clamp(state.RelationshipWith()/100,-1,1)+.4f*Math.Clamp(state.Bond,0,30)/30f;
        var p=state.Personality;
        float traits=p==null ? 0 : Math.Clamp((.4f*p.Kindness+.3f*p.Charm-.4f*p.Solitude)/100f,-1,1);
        float moodTerm=.1f*Math.Clamp((state.Joy-50)/50,-1,1);
        float score=.55f*like+.2f*traits+moodTerm;
        if(score>=.25f)return (TamagochiExpression.Happy,Math.Clamp(.35f+score,.35f,.9f),$"Likes being held ({score:0.00})");
        // A cross face in the arms needs a concrete reason: a Tamagochi that has really come to dislike this player.
        // An unfriendly character alone (or a low Joy meter) is not one.
        if(state.TrustIn()<=PetState.WaryBelow && score<.1f)return (TamagochiConflictPolicy.Temper(state).Timid>.3f ? TamagochiExpression.Afraid : TamagochiExpression.Annoyed,Math.Clamp(.45f-score,.35f,.8f),$"Does not trust these hands ({score:0.00})");
        if(score<=-.25f && state.RelationshipWith()<=DislikedPlayer)return (TamagochiExpression.Annoyed,Math.Clamp(.3f-score,.35f,.8f),$"Dislikes being held ({score:0.00})");
        return (TamagochiExpression.Neutral,0,$"Calm in the arms ({score:0.00})");
    }
    public const float DislikedPlayer=-20;
    // A long upset (a rude awakening lasts a minute) is a strong face first and then fades towards the ordinary
    // one, instead of staying at full strength until its last frame.
    public static float ReactionStrength(TamagochiEmotionReaction? reaction,double now)=>reaction==null || reaction.Duration<=10 ? 1 :
        Math.Clamp((float)(reaction.ExpiresAt-now)/(reaction.Duration*.5f),.3f,1);
    public static float BackgroundCap(TamagochiExpression expression)=>expression switch
    {
        TamagochiExpression.Sad=>.35f,TamagochiExpression.Sleepy=>.5f,TamagochiExpression.Annoyed=>.5f,TamagochiExpression.Afraid=>.5f,_=>1
    };
    // Retained compatibility helpers; free expression amplitude uses VisualIntensity.
    public static float Intensity(PetState state)=>.7f+state.Sociability*.002f+state.Initiative/990f*.12f;
    public static float Response(PetState state)=>5+state.Initiative/990f*3;
    public static float BlinkDelay(Random random,PetState? state)=>2.7f+(float)random.NextDouble()*4.4f-(state?.Energy<25 ? .8f : 0);
    public static TamagochiExpression Resolve(bool closed,bool squint,bool upset,bool happy,float energy,TamagochiExpression request)
        =>closed ? TamagochiExpression.Sleepy : squint ? TamagochiExpression.Afraid : upset ? TamagochiExpression.Annoyed : request is TamagochiExpression.Afraid or TamagochiExpression.Sad ? request :
            happy ? request==TamagochiExpression.Delighted ? request : TamagochiExpression.Happy : request!=TamagochiExpression.Neutral ? request : energy<22 ? TamagochiExpression.Sleepy : TamagochiExpression.Neutral;
}

internal enum TamagochiExpressionSource { Forced, Action, Mood, Neutral }
internal sealed record TamagochiExpressionDecision(TamagochiExpression Expression,TamagochiExpressionSource Source,
    float PersonalityMultiplier,float VisualIntensity,bool ProtectedAnimation,string SuppressionReason);
public sealed record TamagochiExpressionDiagnostic(TamagochiEmotion? DominantEmotion,float EmotionIntensity,float Valence,float Arousal,
    string CurrentExpression,string CurrentPose,string Source,float AppliedPersonalityMultiplier,
    float FinalVisualIntensity,float SmoothedVisualIntensity,float BlinkAmount,bool ProtectedAnimation,string SuppressionReason,IdleGestureDiagnostic? IdleGestures=null,TamagochiVocalDiagnostic? Voice=null,
    string Reason="",string Controller="",float? RemainingSeconds=null,string EyePicture="Open",string ActiveAction="None");

// G.5A: how a mood that comes only from the slow meters is shown. Low Joy, loneliness, tiredness and hunger have
// no end of their own, so shown continuously they became the Tamagochi's permanent face. A Tamagochi shows such a state now
// and then: a short episode, then its ordinary open eyes until the next one. The state itself is untouched (needs,
// choices and voice read the mood as before); only the picture rests. Deterministic: no random source, no save data.
internal sealed class TamagochiBackgroundMoodRhythm
{
    private readonly System.Collections.Generic.Dictionary<TamagochiExpression,(double Until,double Next)> episodes=new();
    // Seconds shown and seconds of the ordinary face after it. An irritable Tamagochi shows a real discomfort more
    // often (never without one); an exhausted one hardly hides it.
    internal static (float Show,float Pause) Timing(TamagochiExpression expression,TamagochiPersonality? personality,float energy)
    {
        float irritable=personality==null ? 0 : Math.Clamp((-.6f*personality.Kindness-.4f*personality.Carefree)/100f,-1,1);
        return expression switch
        {
            TamagochiExpression.Sad=>(7,48),
            TamagochiExpression.Sleepy=>energy<=10 ? (14,8) : (9,22),
            TamagochiExpression.Annoyed or TamagochiExpression.Angry=>(5,40*(1-.35f*irritable)),
            TamagochiExpression.Afraid=>(5,30),
            _=>(float.PositiveInfinity,0)
        };
    }
    internal bool Shown(TamagochiExpression expression,double now,TamagochiPersonality? personality,float energy,float individual=.5f)
    {
        var (show,rest)=Timing(expression,personality,energy);
        if(float.IsInfinity(show))return true;
        if(episodes.TryGetValue(expression,out var e) && now<e.Next)return now<e.Until;
        episodes[expression]=(now+show,now+show+rest*(.85f+.3f*individual));
        return true;
    }
    internal double Remaining(TamagochiExpression expression,double now)=>episodes.TryGetValue(expression,out var e) ? Math.Max(0,e.Until-now) : 0;
    internal double NextIn(TamagochiExpression expression,double now)=>episodes.TryGetValue(expression,out var e) ? Math.Max(0,e.Next-now) : 0;
    internal void Clear()=>episodes.Clear();
}

// Pure arbitration only. No needs, mood writes, movement, random source or saved state.
internal static class TamagochiExpressionLayer
{
    // Karate and other sport clips decide their face by the rules of the bout; it is still one decision of this layer.
    internal static TamagochiExpressionDecision Sport(SportFace face)
    {
        var (expression,reason)=face switch
        {
            SportFace.Focused=>(TamagochiExpression.Focused,"Concentrates on the bout"),SportFace.Closed=>(TamagochiExpression.Neutral,"Eyes closed by the sport pose"),
            SportFace.Happy=>(TamagochiExpression.Delighted,"Won"),SportFace.Sad=>(TamagochiExpression.Sad,"Lost"),SportFace.Tired=>(TamagochiExpression.Sleepy,"Exhausted by the bout"),
            SportFace.Hurt=>(TamagochiExpression.Afraid,"Takes a blow"),SportFace.Surprised=>(TamagochiExpression.Surprised,"Missed or thrown off balance"),
            _=>(TamagochiExpression.Neutral,"Ordinary face in the sport")
        };
        return new(expression,expression==TamagochiExpression.Neutral ? TamagochiExpressionSource.Neutral : TamagochiExpressionSource.Action,1,expression==TamagochiExpression.Neutral ? 0 : 1,true,reason);
    }
    internal static bool IsFree(TamagochiPoseKind pose)=>pose is TamagochiPoseKind.Idle or TamagochiPoseKind.Walk;
    internal static TamagochiExpressionDecision Evaluate(TamagochiPoseKind pose,bool closed,bool squint,bool half,bool happy,bool held,
        TamagochiMoodSnapshot? mood,TamagochiPersonality? personality,TamagochiExpression? explicitExpression=null,
        float explicitIntensity=1,TamagochiPoseKind explicitPose=TamagochiPoseKind.Idle,bool moodFromReaction=true,
        TamagochiExpression heldComfort=TamagochiExpression.Neutral,float heldComfortIntensity=0,
        bool angry=false,bool backgroundShown=true,float reactionStrength=1)
    {
        // The mood's own face: two offences at once are anger, not just irritation.
        TamagochiExpression FaceOf(TamagochiMoodSnapshot m)=>TamagochiExpressiveness.FromMood(m) is var f && f==TamagochiExpression.Annoyed && angry && moodFromReaction ? TamagochiExpression.Angry : f;
        bool protectedPose=!IsFree(pose) || held;
        TamagochiExpressionDecision Fixed(TamagochiExpression e,TamagochiExpressionSource source,string reason,float intensity=1)=>new(e,source,1,intensity,protectedPose,reason);
        if(closed)return Fixed(pose==TamagochiPoseKind.Distress ? TamagochiExpression.Sad : TamagochiExpression.Sleepy,TamagochiExpressionSource.Forced,"Physical closed eyes");
        if(squint)return Fixed(pose==TamagochiPoseKind.Distress ? TamagochiExpression.Annoyed : TamagochiExpression.Afraid,TamagochiExpressionSource.Forced,"Protective squint");
        if(half)return Fixed(angry && pose==TamagochiPoseKind.Distress ? TamagochiExpression.Angry : TamagochiExpression.Annoyed,TamagochiExpressionSource.Action,"Action eyelid flag");
        if(happy)return Fixed(explicitExpression==TamagochiExpression.Delighted ? TamagochiExpression.Delighted : TamagochiExpression.Happy,TamagochiExpressionSource.Action,"Action smile flag");
        if(pose==TamagochiPoseKind.Held)
        {
            if(explicitExpression is {} heldAction && explicitPose==TamagochiPoseKind.Held)
                return Fixed(heldAction,TamagochiExpressionSource.Forced,"Held event expression",Math.Clamp(explicitIntensity,0,1));
            var current=mood==null ? TamagochiExpression.Neutral : FaceOf(mood);
            if(!moodFromReaction && !backgroundShown)current=TamagochiExpression.Neutral;
            bool currentWins=mood!=null && (moodFromReaction || heldComfort==TamagochiExpression.Neutral || current is TamagochiExpression.Sleepy or TamagochiExpression.Annoyed);
            var face=currentWins ? current : heldComfort;
            float heldValue=currentWins ? mood!.EmotionIntensity*(moodFromReaction ? reactionStrength : 1) : heldComfortIntensity;
            if(currentWins && !moodFromReaction)heldValue=Math.Min(heldValue,TamagochiExpressiveness.BackgroundCap(face));
            return new(face,currentWins ? TamagochiExpressionSource.Mood : TamagochiExpressionSource.Neutral,
                TamagochiExpressiveness.PersonalityMultiplier(face,personality),face==TamagochiExpression.Neutral ? 0 : TamagochiExpressiveness.VisualIntensity(heldValue,face,personality),
                true,currentWins ? "Held pose protected; current mood remains available" : "Stable pickup comfort; physical pose protected");
        }
        if(protectedPose)
        {
            // An expression authored by this same action remains its face channel;
            // a free-pose lease cannot leak into a later protected animation.
            if(explicitExpression is {} action && explicitPose==pose && pose is not (TamagochiPoseKind.Sleep or TamagochiPoseKind.Rise))
                return Fixed(action,TamagochiExpressionSource.Action,"Action-owned expression",Math.Clamp(explicitIntensity,0,1));
            // Doing something is not an emotion: an action that says nothing about the face keeps the ordinary one.
            // Thinking is concentration (open eyes, never a lowered lid).
            return Fixed(pose switch{TamagochiPoseKind.Thought=>TamagochiExpression.Focused,
                TamagochiPoseKind.Sleep=>TamagochiExpression.Sleepy,_=>TamagochiExpression.Neutral},TamagochiExpressionSource.Action,"Protected "+pose+(held ? " / held" : ""));
        }
        TamagochiExpression expression;float intensity;TamagochiExpressionSource source;
        if(explicitExpression is {} forced && IsFree(explicitPose)){expression=forced;intensity=explicitIntensity;source=TamagochiExpressionSource.Forced;}
        else if(mood!=null)
        {
            expression=FaceOf(mood);intensity=mood.EmotionIntensity*(moodFromReaction ? reactionStrength : 1);source=expression==TamagochiExpression.Neutral ? TamagochiExpressionSource.Neutral : TamagochiExpressionSource.Mood;
            if(!moodFromReaction && source==TamagochiExpressionSource.Mood)
            {
                if(!backgroundShown)return new(TamagochiExpression.Neutral,TamagochiExpressionSource.Neutral,1,0,false,"Background mood resting (ordinary face between episodes)");
                float visual=Math.Min(TamagochiExpressiveness.VisualIntensity(intensity,expression,personality),TamagochiExpressiveness.BackgroundCap(expression));
                return new(expression,source,TamagochiExpressiveness.PersonalityMultiplier(expression,personality),visual,false,"Background mood (meters)");
            }
        }
        else return Fixed(TamagochiExpression.Neutral,TamagochiExpressionSource.Neutral,"No bound mood",0);
        return new(expression,source,TamagochiExpressiveness.PersonalityMultiplier(expression,personality),
            expression==TamagochiExpression.Neutral ? 0 : TamagochiExpressiveness.VisualIntensity(intensity,expression,personality),false,source==TamagochiExpressionSource.Forced ? "Temporary free-pose Express lease" : "");
    }
}
