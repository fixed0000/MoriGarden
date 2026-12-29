using System;
using System.Text.Json.Serialization;

namespace Mori;

// Unpleasant interactions with one shared rule each (previously copied into Mori's and the
// residents' executors). The amounts are the published values.
public enum TamagochiUpset { Thrown, RockBump, HardLanding, MealInterrupted, FruitDisappointment }

public sealed partial class PetState
{
    private TamagochiPhysiology? physiology;
    private TamagochiRestCycle? restCycle;
    private TamagochiCarryState? carry;
    [JsonIgnore] public TamagochiPhysiology Physiology=>physiology??=new(this);
    [JsonIgnore] public TamagochiRestCycle RestCycle=>restCycle??=new(this);
    [JsonIgnore] public TamagochiCarryState Carry=>carry??=new(this);

    // Editor rebind / reload: the successor continues the same physiological runtime (context,
    // step, sleep phase, carry) while the meters are the successor's own. The source is retired.
    private void KeepPhysiologyFrom(PetState source)
    {
        physiology=source.physiology?.CopyFor(this);restCycle=source.restCycle?.CopyFor(this);carry=source.carry?.CopyFor(this);
        source.Physiology.Retire();
    }

    private void Physical(string text)=>Physiology.Record(text);

    // ---- Play and pleasure ----
    // Fun from play: continuous play passes its real interval in `amount` (rate × seconds).
    public void EnjoyPlay(float amount,string source,string? eventId=null)
    {
        if(!float.IsFinite(amount) || amount<0)throw new ArgumentException("Invalid play amount");
        if(!Physiology.Accept("play:"+source,eventId))return;
        float before=Fun;Fun=Math.Min(100,Fun+amount);
        if(eventId!=null)Physical($"Play {source}: Fun {before:0.0}→{Fun:0.0}");
    }
    // Joy from a pleasant moment (a welcome gift, a training animal, a meal from the player's hand).
    public void Delight(float joy,string source,string? eventId=null)
    {
        if(!float.IsFinite(joy) || joy<0)throw new ArgumentException("Invalid joy amount");
        if(!Physiology.Accept("delight:"+source,eventId))return;
        float before=Joy;Joy=Math.Min(100,Joy+joy);
        Physical($"Delight {source}: Joy {before:0.0}→{Joy:0.0}");
    }
    // The first bite of a favourite fruit given by another Tamagochi or the player.
    public void ReceiveFavoriteGift(string giver,string? eventId=null)
    {
        if(!Physiology.Accept("gift:"+giver,eventId))return;
        ChangeBond(1,giver);ChangeRelationship(1,giver);Joy=Math.Min(100,Joy+4); // from another Pet it is no attachment to the player
        Physical($"Favourite gift from {giver}: Bond {BondWith(giver)}, Joy {Joy:0.0}");
    }
    public void BecomeReadyForCourtship(string source)
    {CourtshipReadiness=100;Physical($"Courtship readiness from {source}");}
    public void ResetCourtshipReadiness(string source)
    {CourtshipReadiness=0;CourtshipBlooming=false;Physical($"Courtship readiness spent: {source}");}
    // G.2A: the flowers appear: from now on the readiness decays to 0 (also held, alone or elsewhere).
    public bool BeginCourtshipBloom()
    {
        if(CourtshipBlooming)return false;
        if(CourtshipReadiness<100 || !CanAct)return false;
        CourtshipBlooming=true;Physical("Courtship bloom began");return true;
    }
    // G.2A: the readiness period ended without an egg; accumulation starts again from 0.
    public void EndCourtshipBloom(string reason)
    {
        if(!CourtshipBlooming)return;
        CourtshipBlooming=false;CourtshipReadiness=0;Physical($"Courtship bloom ended: {reason}");
    }
    // G.2A: the lifecycle phase as the Tamagochi Editor and the checks see it (the garden adds Courting/Waiting).
    [System.Text.Json.Serialization.JsonIgnore] public string CourtshipPhase=>!CanAct ? "Not eligible" : CourtshipBlooming ? "Blooming" : CourtshipReadiness>=100 ? "Ready" : "Accumulating";

    // ---- Unpleasant interactions ----
    // Who did it: the player of this moment, unless the caller remembers somebody else.
    public void Upset(TamagochiUpset kind,string? eventId=null,string? character=null)
    {
        character??=GameContext.ActiveCharacter;
        if(!Physiology.Accept("upset:"+kind,eventId))return;
        switch(kind)
        {
            case TamagochiUpset.Thrown:
                if(CanAct)ChangeRelationship(-1.25f,character);
                Joy=Math.Max(0,Joy-4);ChangeBond(-1,character);break;
            case TamagochiUpset.RockBump:
                Joy=Math.Max(0,Joy-8);ObserveEvent(TamagochiStateEvent.UnpleasantContact,"rock-bump");break;
            case TamagochiUpset.HardLanding:
                Joy=Math.Max(0,Joy-5);ObserveEvent(TamagochiStateEvent.UnpleasantContact,"hard-landing");break;
            case TamagochiUpset.MealInterrupted:
                Joy=Math.Max(0,Joy-4);ChangeRelationship(-.25f,character);ChangeBond(-1,character);break;
            case TamagochiUpset.FruitDisappointment:
                Joy=Math.Max(0,Joy-4);ChangeRelationship(-.35f,character);ChangeBond(-1,character);break;
            default:throw new ArgumentException("Unknown upset");
        }
        Physical($"Upset {kind}: Joy {Joy:0.0}, Bond {BondWith(character)}");
    }

    // ---- Physical effort (an explicit mode rule, e.g. a finished competition) ----
    public void SpendEnergy(float amount,string source,string? eventId=null)
    {
        if(!float.IsFinite(amount) || amount<0)throw new ArgumentException("Invalid effort");
        if(!Physiology.Accept("effort:"+source,eventId))return;
        float before=Energy;Energy=Math.Max(0,Energy-amount);
        Physical($"Effort {source}: Energy {before:0.0}→{Energy:0.0}");
    }
}
