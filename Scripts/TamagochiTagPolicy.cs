using System;

namespace Mori;

internal static class TamagochiTagPolicy
{
    internal const float Duration=28, InviteRange=4, MaxGap=8, Touch=.48f, Grace=1.25f,
        PursuitInterval=.24f, EscapeInterval=1.45f, EscapeDistance=3, Cooldown=150,
        Greeting=1.2f, Contact=.32f, PauseGap=3.4f, Pause=.55f, MinimumEnergy=50;
    internal static bool Ready(PetState p)=>p.CanAct && p.SocialNeed>=20 && p.Energy>=MinimumEnergy && p.Fun<92 && !TamagochiCompanionWalkPolicy.Critical(p);
    internal static float Willingness(PetState p)=>Math.Clamp(.48f+.002f*(p.Energy+p.Joy+100-p.Fun)
        +.001f*((p.Personality?.Kindness ?? 0)-(p.Personality?.Solitude ?? 0)),.25f,1);
    internal static bool CanTouch(float gap,float since,bool separated)=>separated && since>=Grace && gap<=Touch;
}
