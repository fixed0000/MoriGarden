using System;
using System.Runtime.CompilerServices;

namespace Mori;

// Beach-ball play variant, chosen once per session (ChaoBallGame).
internal enum BallVariant { Ground, Toss }

// Item-family pacing only. Categories, needs, favorite fields and learning remain unchanged.
internal sealed class ChaoToyAutonomy
{
    private static readonly ConditionalWeakTable<PetState,ChaoToyAutonomy> states=new();
    internal static ChaoToyAutonomy For(PetState pet)=>states.GetValue(pet,_=>new());
    internal static void Rebind(PetState before,PetState after)
    {if(ReferenceEquals(before,after))return;var value=For(before);states.Remove(after);states.Add(after,value);}
    internal Random Random {get;private set;}=new();
    // A separate stream for the per-session ball variant, so choosing it never shifts the
    // invitation/reception draws of the main stream.
    internal Random VariantRandom {get;private set;}=new();
    private bool bound;
    internal void Bind(string id)
    {if(bound)return;bound=true;uint seed=2166136261;foreach(char c in id){seed^=c;seed*=16777619;}Random=new(unchecked((int)seed));VariantRandom=new(unchecked((int)(seed^0x5bd1e995u)));}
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
    // dexterous Chao like handling the ball, energetic ones like chasing a rolling ball, clumsy
    // ones prefer the ground. Stats and abilities are only read, never changed.
    internal static float TossLeaning(PetState pet)=>Math.Clamp(.5f+.0022f*(pet.Personality?.Skillful ?? 0)+.001f*(pet.Personality?.Curious ?? 0)-.0015f*(pet.Personality?.Energetic ?? 0)+
        (pet.Dexterous ? .12f : 0)-(pet.Clumsy ? .15f : 0),.2f,.8f);
    // Chosen once when a ball session starts; space decides when only one variant fits.
    internal BallVariant ChooseBallVariant(PetState pet,bool groundRoom,bool tossRoom)=>
        !tossRoom ? BallVariant.Ground : !groundRoom ? BallVariant.Toss : VariantRandom.NextDouble()<TossLeaning(pet) ? BallVariant.Toss : BallVariant.Ground;
}
