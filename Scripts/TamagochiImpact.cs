using System;

namespace Mori;

public enum TamagochiImpactSurface { Ground, Stone }
public enum TamagochiImpactOutcome { None, Hatch, Crack, Upset }
// U.7: where a physical event happened, so it becomes experience bound to a place or an object.
// Source names the object ("perch-pillar2" during a perch visit); null means the generic event name.
public sealed record TamagochiExperienceSite(string Area,WorldPoint? Place,string? Source=null);

// U.6 FIX: the one rule set for a thrown Tamagochi touching something, a hard landing and the throw itself.
// Mori, garden residents and expedition companions only pass their physical events in (ThrowMotion
// contacts, TamagochiMotion landings); this contract decides egg cracking, the upset, the display time and
// the repeat cooldown, and raises PetState.Upset at most once per episode. An adapter keeps only the
// physical consequences (hatching, a notification, saving) and shows ShowSeconds.
public sealed class TamagochiImpact
{
    // The published values: a rock bump shows 12 s, a hard landing 9 s; a rock bump repeats only once
    // the previous display fell below 10 s.
    public const float RockBumpSeconds=12, HardLandingSeconds=9, RepeatBelowSeconds=10;

    // Presentation only: how long the upset face/orb still shows. Other reactions (a refused fruit,
    // ignored petting) may set or clear it through Show/Clear; it never changes a meter.
    public float ShowSeconds { get; private set; }
    public int Upsets { get; private set; }
    public int Episodes { get; private set; }
    public TamagochiImpactOutcome LastOutcome { get; private set; }
    public string LastSource { get; private set; }="";
    private bool flightUpset;

    // A throw starts a new flight episode. Only a hatched Tamagochi is upset by being thrown (an egg has
    // nothing to feel yet); the reaction itself is the shared PetState.Upset.
    public void Thrown(PetState? tamagochi,bool hatched)
    {
        BeginFlight();
        if(!hatched || tamagochi==null)return;
        tamagochi.Upset(TamagochiUpset.Thrown);Upsets++;LastOutcome=TamagochiImpactOutcome.Upset;LastSource="thrown";
        // The throw is already remembered once through PetState.Upset -> ChangeRelationship ("player-care",
        // Unpleasant, the player as participant); U.7 adds no second record of the same event.
    }
    // Any other flight (a drop, the hatching impulse) is an episode of its own as well.
    public void BeginFlight(){Episodes++;flightUpset=false;}
    // The flight came to rest: the next contact belongs to a new episode.
    public void FlightEnded()=>flightUpset=false;

    // One contact of a flying (thrown or dropped) Tamagochi. normalSpeed is the approach speed along the
    // contact normal, surface what was hit.
    public TamagochiImpactOutcome Contact(PetState? tamagochi,bool hatched,bool tossed,float normalSpeed,TamagochiImpactSurface surface,TamagochiExperienceSite? site=null)
    {
        if(!hatched && EggImpact.Breaks(tossed,normalSpeed))return Report(TamagochiImpactOutcome.Hatch,"egg impact");
        if(surface!=TamagochiImpactSurface.Stone)return TamagochiImpactOutcome.None;
        if(!hatched)return Report(TamagochiImpactOutcome.Crack,"egg on a rock");
        if(tamagochi==null || flightUpset || ShowSeconds>=RepeatBelowSeconds)return TamagochiImpactOutcome.None;
        flightUpset=true;ShowSeconds=RockBumpSeconds;
        tamagochi.Upset(TamagochiUpset.RockBump);Upsets++;
        if(site!=null)TamagochiExperience.Bumped(tamagochi,site);
        return Report(TamagochiImpactOutcome.Upset,"rock bump");
    }

    // TamagochiMotion reports a hard landing once per landing; that landing is its own episode.
    public bool Landing(PetState tamagochi,bool hard,TamagochiExperienceSite? site=null)
    {
        if(!hard)return false;
        Episodes++;ShowSeconds=HardLandingSeconds;
        tamagochi.Upset(TamagochiUpset.HardLanding);Upsets++;
        if(site!=null)TamagochiExperience.HardLanding(tamagochi,site);
        Report(TamagochiImpactOutcome.Upset,"hard landing");
        return true;
    }

    public void Show(float seconds)=>ShowSeconds=Math.Max(ShowSeconds,seconds);
    public void SetShown(float seconds)=>ShowSeconds=Math.Max(0,seconds);
    public void Advance(float seconds)=>ShowSeconds=Math.Max(0,ShowSeconds-seconds);
    public bool Showing=>ShowSeconds>0;
    internal TamagochiImpact BetweenScenes()
    {
        var copy=(TamagochiImpact)MemberwiseClone();
        copy.FlightEnded();
        return copy;
    }

    private TamagochiImpactOutcome Report(TamagochiImpactOutcome outcome,string source){LastOutcome=outcome;LastSource=source;return outcome;}
    public object Snapshot()=>new{showSeconds=Math.Round(ShowSeconds,1),upsets=Upsets,episodes=Episodes,lastOutcome=LastOutcome.ToString(),lastSource=LastSource};
}
