using System;

namespace Mori;

public enum ChaoImpactSurface { Ground, Stone }
public enum ChaoImpactOutcome { None, Hatch, Crack, Upset }
// U.7: where a physical event happened, so it becomes experience bound to a place or an object.
// Source names the object ("perch-pillar2" during a perch visit); null means the generic event name.
public sealed record ChaoExperienceSite(string Area,WorldPoint? Place,string? Source=null);

// U.6 FIX: the one rule set for a thrown Chao touching something, a hard landing and the throw itself.
// Mori, garden residents and expedition companions only pass their physical events in (ThrowMotion
// contacts, ChaoMotion landings); this contract decides egg cracking, the upset, the display time and
// the repeat cooldown, and raises PetState.Upset at most once per episode. An adapter keeps only the
// physical consequences (hatching, a notification, saving) and shows ShowSeconds.
public sealed class ChaoImpact
{
    // The published values: a rock bump shows 12 s, a hard landing 9 s; a rock bump repeats only once
    // the previous display fell below 10 s.
    public const float RockBumpSeconds=12, HardLandingSeconds=9, RepeatBelowSeconds=10;

    // Presentation only: how long the upset face/orb still shows. Other reactions (a refused fruit,
    // ignored petting) may set or clear it through Show/Clear; it never changes a meter.
    public float ShowSeconds { get; private set; }
    public int Upsets { get; private set; }
    public int Episodes { get; private set; }
    public ChaoImpactOutcome LastOutcome { get; private set; }
    public string LastSource { get; private set; }="";
    private bool flightUpset;

    // A throw starts a new flight episode. Only a hatched Chao is upset by being thrown (an egg has
    // nothing to feel yet); the reaction itself is the shared PetState.Upset.
    public void Thrown(PetState? chao,bool hatched)
    {
        BeginFlight();
        if(!hatched || chao==null)return;
        chao.Upset(ChaoUpset.Thrown);Upsets++;LastOutcome=ChaoImpactOutcome.Upset;LastSource="thrown";
        // The throw is already remembered once through PetState.Upset -> ChangeRelationship ("player-care",
        // Unpleasant, the player as participant); U.7 adds no second record of the same event.
    }
    // Any other flight (a drop, the hatching impulse) is an episode of its own as well.
    public void BeginFlight(){Episodes++;flightUpset=false;}
    // The flight came to rest: the next contact belongs to a new episode.
    public void FlightEnded()=>flightUpset=false;

    // One contact of a flying (thrown or dropped) Chao. normalSpeed is the approach speed along the
    // contact normal, surface what was hit.
    public ChaoImpactOutcome Contact(PetState? chao,bool hatched,bool tossed,float normalSpeed,ChaoImpactSurface surface,ChaoExperienceSite? site=null)
    {
        if(!hatched && EggImpact.Breaks(tossed,normalSpeed))return Report(ChaoImpactOutcome.Hatch,"egg impact");
        if(surface!=ChaoImpactSurface.Stone)return ChaoImpactOutcome.None;
        if(!hatched)return Report(ChaoImpactOutcome.Crack,"egg on a rock");
        if(chao==null || flightUpset || ShowSeconds>=RepeatBelowSeconds)return ChaoImpactOutcome.None;
        flightUpset=true;ShowSeconds=RockBumpSeconds;
        chao.Upset(ChaoUpset.RockBump);Upsets++;
        if(site!=null)ChaoExperience.Bumped(chao,site);
        return Report(ChaoImpactOutcome.Upset,"rock bump");
    }

    // ChaoMotion reports a hard landing once per landing; that landing is its own episode.
    public bool Landing(PetState chao,bool hard,ChaoExperienceSite? site=null)
    {
        if(!hard)return false;
        Episodes++;ShowSeconds=HardLandingSeconds;
        chao.Upset(ChaoUpset.HardLanding);Upsets++;
        if(site!=null)ChaoExperience.HardLanding(chao,site);
        Report(ChaoImpactOutcome.Upset,"hard landing");
        return true;
    }

    public void Show(float seconds)=>ShowSeconds=Math.Max(ShowSeconds,seconds);
    public void SetShown(float seconds)=>ShowSeconds=Math.Max(0,seconds);
    public void Advance(float seconds)=>ShowSeconds=Math.Max(0,ShowSeconds-seconds);
    public bool Showing=>ShowSeconds>0;
    internal ChaoImpact BetweenScenes()
    {
        var copy=(ChaoImpact)MemberwiseClone();
        copy.FlightEnded();
        return copy;
    }

    private ChaoImpactOutcome Report(ChaoImpactOutcome outcome,string source){LastOutcome=outcome;LastSource=source;return outcome;}
    public object Snapshot()=>new{showSeconds=Math.Round(ShowSeconds,1),upsets=Upsets,episodes=Episodes,lastOutcome=LastOutcome.ToString(),lastSource=LastSource};
}
