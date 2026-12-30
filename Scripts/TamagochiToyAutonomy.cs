using System;
using System.Runtime.CompilerServices;

namespace Mori;

// Beach-ball play variant, chosen once per session (TamagochiBallGame).
internal enum BallVariant { Ground, Toss }

// Item-family pacing only. Categories, needs, favorite fields and learning remain unchanged.
internal sealed class TamagochiToyAutonomy
{
    private static readonly ConditionalWeakTable<PetState,TamagochiToyAutonomy> states=new();
    internal static TamagochiToyAutonomy For(PetState pet)=>states.GetValue(pet,_=>new());
    internal static void Rebind(PetState before,PetState after)
    {if(ReferenceEquals(before,after))return;var value=For(before);states.Remove(after);states.Add(after,value);}
    internal Random Random {get;private set;}=new();
    // A separate stream for the per-session ball variant, so choosing it never shifts the
    // invitation/reception draws of the main stream.
    internal Random VariantRandom {get;private set;}=new();
    internal Random AssessmentRandom {get;private set;}=new(721);
    // Checks feed controlled draws to the real chooser; returns the stream it replaces.
    internal Random UseRandomForCheck(Random random){var before=Random;Random=random;return before;}
    private bool bound;
    internal void Bind(string id)
    {if(bound)return;bound=true;uint seed=2166136261;foreach(char c in id){seed^=c;seed*=16777619;}Random=new(unchecked((int)seed));VariantRandom=new(unchecked((int)(seed^0x5bd1e995u)));AssessmentRandom=new(unchecked((int)(seed^0x3284ce1fu)));}
    internal const float ToyRepeatInterval = 20;
    private string? lastToy;
    private double repeatAfter;
    internal void FinishedToy(PetState pet, string id)
    {
        lastToy = id;
        repeatAfter = pet.History.Seconds + ToyRepeatInterval;
    }
    internal bool CanRepeatToy(PetState pet, string id) => lastToy != id || pet.History.Seconds >= repeatAfter;

    internal static float ToyMotivation(PetState pet, bool ball, bool instrument)
    {
        var personality = TamagochiPersonalityActivityWeights.Normalize(pet.Personality);
        var mood = pet.Mood.Snapshot;
        return ball ? 1 + .16f * personality.Energetic + .15f * mood.Arousal
            : instrument ? 1 + .14f * personality.Skillful - .12f * mood.Arousal
            : 1 + .12f * personality.Curious + .08f * mood.Valence;
    }

    internal double InstrumentUntil {get;private set;}
    internal double InvitationUntil {get;private set;}
    internal bool CanChooseMusic(PetState pet)=>pet.History.Seconds>=InstrumentUntil;
    internal void FinishedMusic(PetState pet,bool completed)
    {InstrumentUntil=Math.Max(InstrumentUntil,pet.History.Seconds+(completed ? MusicInterval(pet) : 45));}
    internal static double MusicInterval(PetState pet)=>180-30*(pet.Personality?.Solitude ?? 0)/100.0+20*(pet.Personality?.Fickle ?? 0)/100.0;
    internal static float TargetMultiplier(PetState pet,bool instrument,bool ball)=>instrument ? .58f : ball ? 1.55f : 1;
    internal static float BallDuration(PetState pet)=>Math.Clamp(27+.07f*(pet.Personality?.Energetic ?? 0)+.035f*(pet.Personality?.Curious ?? 0)-.04f*(pet.Personality?.Fickle ?? 0)+.08f*(pet.Joy-50)-.1f*Math.Max(0,60-pet.Energy),16,44);
    internal bool WantsInvitation(PetState pet)=>pet.History.Seconds>=InvitationUntil && Random.NextDouble()<Math.Clamp(.35+.004*pet.Sociability-.0018*(pet.Personality?.Solitude ?? 0)+.001*(pet.Personality?.Energetic ?? 0),.12,.85);
    internal void Asked(PetState pet)=>InvitationUntil=pet.History.Seconds+90;
    // Leaning toward vertical toss-and-catch rather than ground kicking: skilful, curious and
    // dexterous Tamagochi like handling the ball, energetic ones like chasing a rolling ball, clumsy
    // ones prefer the ground. Stats and abilities are only read, never changed.
    internal static float TossLeaning(PetState pet)
    {
        var p=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);
        return Math.Clamp(.5f+.22f*p.Skillful+.1f*p.Curious-.15f*p.Energetic+
            (pet.Dexterous ? .12f : 0)-(pet.Clumsy ? .15f : 0),.2f,.8f);
    }

    internal BallVariant? ChooseBallVariant(PetState pet,bool groundRoom,bool tossRoom)
    {
        float tossChance=TossLeaning(pet);
        bool toss=tossRoom && (!groundRoom || TamagochiDecisionEngine.PassesProbability(VariantRandom.NextDouble(),tossChance));
        var ground=new TamagochiOption(nameof(BallVariant.Ground),null,groundRoom ? TamagochiFeasibility.Routine : TamagochiFeasibility.Unavailable,
            groundRoom ? "Clear rolling corridor" : "No safe rolling corridor",0);
        var vertical=new TamagochiOption(nameof(BallVariant.Toss),null,tossRoom ? TamagochiFeasibility.Routine : TamagochiFeasibility.Unavailable,
            tossRoom ? "Clear toss and usable grip" : "No safe toss space or grip",0);
        var rows=new[]{
            TamagochiDecisionEngine.Evaluate(ground,new(.5f,0,groundRoom && tossRoom ? .5f-tossChance : .5f)),
            TamagochiDecisionEngine.Evaluate(vertical,new(.5f,0,groundRoom && tossRoom ? tossChance-.5f : .5f))};
        pet.RecordGardenDecision(GardenDecisionStage.Ball,new("Ball session variant",new(toss ? vertical : groundRoom ? ground : null,
            groundRoom && tossRoom ? "Dedicated variant roll" : groundRoom || tossRoom ? "Only physically available variant" : "Both variants blocked"),
            System.Array.AsReadOnly(rows),Measure:"Absolute toss chance",Probability:groundRoom && tossRoom ? tossChance : null));
        return toss ? BallVariant.Toss : groundRoom ? BallVariant.Ground : null;
    }
}
