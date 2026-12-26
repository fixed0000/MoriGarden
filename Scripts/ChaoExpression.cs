using System;

namespace Mori;

public enum ChaoExpression { Neutral,Happy,Delighted,Curious,Surprised,Sad,Afraid,Annoyed,Sleepy,Focused,Angry }
// Eyes for poses driven by sport clips: what the clip asks of the common expression layer (ChaoExpressionLayer.Sport).
public enum SportFace { Neutral,Focused,Closed,Happy,Sad,Tired,Hurt,Surprised }
internal enum ChaoPoseKind { Idle,Walk,Crawl,Water,Air,Rest,Sleep,Rise,Thought,Interaction,Grip,Distress,Held }
public static class ChaoExpressiveness
{
    // Mood mapping is shared by free Idle and Walk; action/physical faces keep priority.
    public static ChaoExpression FromMood(ChaoMoodSnapshot mood) => mood.DominantEmotion switch
    {
        ChaoEmotion.Happy=>ChaoExpression.Happy,ChaoEmotion.Excited=>ChaoExpression.Delighted,
        ChaoEmotion.Curious=>ChaoExpression.Curious,ChaoEmotion.Sad or ChaoEmotion.Lonely=>ChaoExpression.Sad,
        ChaoEmotion.Frustrated=>ChaoExpression.Annoyed,ChaoEmotion.Afraid=>ChaoExpression.Afraid,
        ChaoEmotion.Sleepy=>ChaoExpression.Sleepy,_=>ChaoExpression.Neutral
    };
    public static float PersonalityMultiplier(ChaoExpression expression,ChaoPersonality? personality)=>expression switch
    {
        ChaoExpression.Happy or ChaoExpression.Delighted=>1+.12f*Math.Clamp(personality?.Energetic ?? 0,-100,100)/100f,
        ChaoExpression.Curious=>1+.10f*Math.Clamp(personality?.Curious ?? 0,-100,100)/100f,
        _=>1
    };
    public static float VisualIntensity(float moodIntensity,ChaoExpression expression,ChaoPersonality? personality)
        =>Math.Clamp(moodIntensity*PersonalityMultiplier(expression,personality),0,1);
    // A mood that comes only from the slow meters (low Joy, loneliness, tiredness, hunger) and not from something
    // that just happened is a background state: like SA2, the Chao keeps its ordinary face with only a light
    // tint of it. Reactions to events keep their full strength; positive moods are not limited.
    // Stable pickup comfort, kept separately from the current accepted emotional reactions.
    // Being lifted is not a bad thing in itself. The expression layer still shows a fresh upset; here the
    // Chao's relationship with the player, a few kindly/solitary traits and its mood decide between a smile,
    // its ordinary face and a cross one. The slow Joy meter only nudges the choice.
    public static (ChaoExpression Face,float Intensity,string Reason) HeldReaction(PetState? state)
    {
        if(state==null)return (ChaoExpression.Neutral,0,"No bound Chao");
        float like=.6f*Math.Clamp(state.RelationshipWith()/100,-1,1)+.4f*Math.Clamp(state.Bond,0,30)/30f;
        var p=state.Personality;
        float traits=p==null ? 0 : Math.Clamp((.4f*p.Kindness+.3f*p.Charm-.4f*p.Solitude)/100f,-1,1);
        float moodTerm=.1f*Math.Clamp((state.Joy-50)/50,-1,1);
        float score=.55f*like+.2f*traits+moodTerm;
        if(score>=.25f)return (ChaoExpression.Happy,Math.Clamp(.35f+score,.35f,.9f),$"Likes being held ({score:0.00})");
        // A cross face in the arms needs a concrete reason: a Chao that has really come to dislike this player.
        // An unfriendly character alone (or a low Joy meter) is not one.
        if(score<=-.25f && state.RelationshipWith()<=DislikedPlayer)return (ChaoExpression.Annoyed,Math.Clamp(.3f-score,.35f,.8f),$"Dislikes being held ({score:0.00})");
        return (ChaoExpression.Neutral,0,$"Calm in the arms ({score:0.00})");
    }
    public const float DislikedPlayer=-20;
    // A long upset (a rude awakening lasts a minute) is a strong face first and then fades towards the ordinary
    // one, instead of staying at full strength until its last frame.
    public static float ReactionStrength(ChaoEmotionReaction? reaction,double now)=>reaction==null || reaction.Duration<=10 ? 1 :
        Math.Clamp((float)(reaction.ExpiresAt-now)/(reaction.Duration*.5f),.3f,1);
    public static float BackgroundCap(ChaoExpression expression)=>expression switch
    {
        ChaoExpression.Sad=>.35f,ChaoExpression.Sleepy=>.5f,ChaoExpression.Annoyed=>.5f,ChaoExpression.Afraid=>.5f,_=>1
    };
    // Retained compatibility helpers; free expression amplitude uses VisualIntensity.
    public static float Intensity(PetState state)=>.7f+state.Sociability*.002f+state.Initiative/990f*.12f;
    public static float Response(PetState state)=>5+state.Initiative/990f*3;
    public static float BlinkDelay(Random random,PetState? state)=>2.7f+(float)random.NextDouble()*4.4f-(state?.Energy<25 ? .8f : 0);
    public static ChaoExpression Resolve(bool closed,bool squint,bool upset,bool happy,float energy,ChaoExpression request)
        =>closed ? ChaoExpression.Sleepy : squint ? ChaoExpression.Afraid : upset ? ChaoExpression.Annoyed : request is ChaoExpression.Afraid or ChaoExpression.Sad ? request :
            happy ? request==ChaoExpression.Delighted ? request : ChaoExpression.Happy : request!=ChaoExpression.Neutral ? request : energy<22 ? ChaoExpression.Sleepy : ChaoExpression.Neutral;
}

internal enum ChaoExpressionSource { Forced, Action, Mood, Neutral }
internal sealed record ChaoExpressionDecision(ChaoExpression Expression,ChaoExpressionSource Source,
    float PersonalityMultiplier,float VisualIntensity,bool ProtectedAnimation,string SuppressionReason);
public sealed record ChaoExpressionDiagnostic(ChaoEmotion? DominantEmotion,float EmotionIntensity,float Valence,float Arousal,
    string CurrentExpression,string CurrentPose,string Source,float AppliedPersonalityMultiplier,
    float FinalVisualIntensity,float SmoothedVisualIntensity,float BlinkAmount,bool ProtectedAnimation,string SuppressionReason,IdleGestureDiagnostic? IdleGestures=null,ChaoVocalDiagnostic? Voice=null,
    string Reason="",string Controller="",float? RemainingSeconds=null,string EyePicture="Open",string ActiveAction="None");

// G.5A: how a mood that comes only from the slow meters is shown. Low Joy, loneliness, tiredness and hunger have
// no end of their own, so shown continuously they became the Chao's permanent face. A Chao shows such a state now
// and then: a short episode, then its ordinary open eyes until the next one. The state itself is untouched (needs,
// choices and voice read the mood as before); only the picture rests. Deterministic: no random source, no save data.
internal sealed class ChaoBackgroundMoodRhythm
{
    private readonly System.Collections.Generic.Dictionary<ChaoExpression,(double Until,double Next)> episodes=new();
    // Seconds shown and seconds of the ordinary face after it. An irritable Chao shows a real discomfort more
    // often (never without one); an exhausted one hardly hides it.
    internal static (float Show,float Pause) Timing(ChaoExpression expression,ChaoPersonality? personality,float energy)
    {
        float irritable=personality==null ? 0 : Math.Clamp((-.6f*personality.Kindness-.4f*personality.Carefree)/100f,-1,1);
        return expression switch
        {
            ChaoExpression.Sad=>(7,48),
            ChaoExpression.Sleepy=>energy<=10 ? (14,8) : (9,22),
            ChaoExpression.Annoyed or ChaoExpression.Angry=>(5,40*(1-.35f*irritable)),
            ChaoExpression.Afraid=>(5,30),
            _=>(float.PositiveInfinity,0)
        };
    }
    internal bool Shown(ChaoExpression expression,double now,ChaoPersonality? personality,float energy,float individual=.5f)
    {
        var (show,rest)=Timing(expression,personality,energy);
        if(float.IsInfinity(show))return true;
        if(episodes.TryGetValue(expression,out var e) && now<e.Next)return now<e.Until;
        episodes[expression]=(now+show,now+show+rest*(.85f+.3f*individual));
        return true;
    }
    internal double Remaining(ChaoExpression expression,double now)=>episodes.TryGetValue(expression,out var e) ? Math.Max(0,e.Until-now) : 0;
    internal double NextIn(ChaoExpression expression,double now)=>episodes.TryGetValue(expression,out var e) ? Math.Max(0,e.Next-now) : 0;
    internal void Clear()=>episodes.Clear();
}

// Pure arbitration only. No needs, mood writes, movement, random source or saved state.
internal static class ChaoExpressionLayer
{
    // Karate and other sport clips decide their face by the rules of the bout; it is still one decision of this layer.
    internal static ChaoExpressionDecision Sport(SportFace face)
    {
        var (expression,reason)=face switch
        {
            SportFace.Focused=>(ChaoExpression.Focused,"Concentrates on the bout"),SportFace.Closed=>(ChaoExpression.Neutral,"Eyes closed by the sport pose"),
            SportFace.Happy=>(ChaoExpression.Delighted,"Won"),SportFace.Sad=>(ChaoExpression.Sad,"Lost"),SportFace.Tired=>(ChaoExpression.Sleepy,"Exhausted by the bout"),
            SportFace.Hurt=>(ChaoExpression.Afraid,"Takes a blow"),SportFace.Surprised=>(ChaoExpression.Surprised,"Missed or thrown off balance"),
            _=>(ChaoExpression.Neutral,"Ordinary face in the sport")
        };
        return new(expression,expression==ChaoExpression.Neutral ? ChaoExpressionSource.Neutral : ChaoExpressionSource.Action,1,expression==ChaoExpression.Neutral ? 0 : 1,true,reason);
    }
    internal static bool IsFree(ChaoPoseKind pose)=>pose is ChaoPoseKind.Idle or ChaoPoseKind.Walk;
    internal static ChaoExpressionDecision Evaluate(ChaoPoseKind pose,bool closed,bool squint,bool half,bool happy,bool held,
        ChaoMoodSnapshot? mood,ChaoPersonality? personality,ChaoExpression? explicitExpression=null,
        float explicitIntensity=1,ChaoPoseKind explicitPose=ChaoPoseKind.Idle,bool moodFromReaction=true,
        ChaoExpression heldComfort=ChaoExpression.Neutral,float heldComfortIntensity=0,
        bool angry=false,bool backgroundShown=true,float reactionStrength=1)
    {
        // The mood's own face: two offences at once are anger, not just irritation.
        ChaoExpression FaceOf(ChaoMoodSnapshot m)=>ChaoExpressiveness.FromMood(m) is var f && f==ChaoExpression.Annoyed && angry && moodFromReaction ? ChaoExpression.Angry : f;
        bool protectedPose=!IsFree(pose) || held;
        ChaoExpressionDecision Fixed(ChaoExpression e,ChaoExpressionSource source,string reason,float intensity=1)=>new(e,source,1,intensity,protectedPose,reason);
        if(closed)return Fixed(pose==ChaoPoseKind.Distress ? ChaoExpression.Sad : ChaoExpression.Sleepy,ChaoExpressionSource.Forced,"Physical closed eyes");
        if(squint)return Fixed(pose==ChaoPoseKind.Distress ? ChaoExpression.Annoyed : ChaoExpression.Afraid,ChaoExpressionSource.Forced,"Protective squint");
        if(half)return Fixed(angry && pose==ChaoPoseKind.Distress ? ChaoExpression.Angry : ChaoExpression.Annoyed,ChaoExpressionSource.Action,"Action eyelid flag");
        if(happy)return Fixed(explicitExpression==ChaoExpression.Delighted ? ChaoExpression.Delighted : ChaoExpression.Happy,ChaoExpressionSource.Action,"Action smile flag");
        if(pose==ChaoPoseKind.Held)
        {
            if(explicitExpression is {} heldAction && explicitPose==ChaoPoseKind.Held)
                return Fixed(heldAction,ChaoExpressionSource.Forced,"Held event expression",Math.Clamp(explicitIntensity,0,1));
            var current=mood==null ? ChaoExpression.Neutral : FaceOf(mood);
            if(!moodFromReaction && !backgroundShown)current=ChaoExpression.Neutral;
            bool currentWins=mood!=null && (moodFromReaction || heldComfort==ChaoExpression.Neutral || current is ChaoExpression.Sleepy or ChaoExpression.Annoyed);
            var face=currentWins ? current : heldComfort;
            float heldValue=currentWins ? mood!.EmotionIntensity*(moodFromReaction ? reactionStrength : 1) : heldComfortIntensity;
            if(currentWins && !moodFromReaction)heldValue=Math.Min(heldValue,ChaoExpressiveness.BackgroundCap(face));
            return new(face,currentWins ? ChaoExpressionSource.Mood : ChaoExpressionSource.Neutral,
                ChaoExpressiveness.PersonalityMultiplier(face,personality),face==ChaoExpression.Neutral ? 0 : ChaoExpressiveness.VisualIntensity(heldValue,face,personality),
                true,currentWins ? "Held pose protected; current mood remains available" : "Stable pickup comfort; physical pose protected");
        }
        if(protectedPose)
        {
            // An expression authored by this same action remains its face channel;
            // a free-pose lease cannot leak into a later protected animation.
            if(explicitExpression is {} action && explicitPose==pose && pose is not (ChaoPoseKind.Sleep or ChaoPoseKind.Rise))
                return Fixed(action,ChaoExpressionSource.Action,"Action-owned expression",Math.Clamp(explicitIntensity,0,1));
            // Doing something is not an emotion: an action that says nothing about the face keeps the ordinary one.
            // Thinking is concentration (open eyes, never a lowered lid).
            return Fixed(pose switch{ChaoPoseKind.Thought=>ChaoExpression.Focused,
                ChaoPoseKind.Sleep=>ChaoExpression.Sleepy,_=>ChaoExpression.Neutral},ChaoExpressionSource.Action,"Protected "+pose+(held ? " / held" : ""));
        }
        ChaoExpression expression;float intensity;ChaoExpressionSource source;
        if(explicitExpression is {} forced && IsFree(explicitPose)){expression=forced;intensity=explicitIntensity;source=ChaoExpressionSource.Forced;}
        else if(mood!=null)
        {
            expression=FaceOf(mood);intensity=mood.EmotionIntensity*(moodFromReaction ? reactionStrength : 1);source=expression==ChaoExpression.Neutral ? ChaoExpressionSource.Neutral : ChaoExpressionSource.Mood;
            if(!moodFromReaction && source==ChaoExpressionSource.Mood)
            {
                if(!backgroundShown)return new(ChaoExpression.Neutral,ChaoExpressionSource.Neutral,1,0,false,"Background mood resting (ordinary face between episodes)");
                float visual=Math.Min(ChaoExpressiveness.VisualIntensity(intensity,expression,personality),ChaoExpressiveness.BackgroundCap(expression));
                return new(expression,source,ChaoExpressiveness.PersonalityMultiplier(expression,personality),visual,false,"Background mood (meters)");
            }
        }
        else return Fixed(ChaoExpression.Neutral,ChaoExpressionSource.Neutral,"No bound mood",0);
        return new(expression,source,ChaoExpressiveness.PersonalityMultiplier(expression,personality),
            expression==ChaoExpression.Neutral ? 0 : ChaoExpressiveness.VisualIntensity(intensity,expression,personality),false,source==ChaoExpressionSource.Forced ? "Temporary free-pose Express lease" : "");
    }
}
