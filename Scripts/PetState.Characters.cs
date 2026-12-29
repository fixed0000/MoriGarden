using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Mori;

// The people the player can be, as one Pet knows them: each of them separately.
public sealed partial class PetState
{
    public Dictionary<string,CharacterTie> CharacterTies {get;set;}=new();
    public Dictionary<string,float> CharacterRelationships {get;set;}=new();

    public const int CallBondThreshold=6;
    // A Pet is wary of somebody it distrusts or dislikes; it takes a good deal to come to that.
    public const float WaryBelow=-20;

    public CharacterTie? Tie(string? character=null)=>CharacterTies.GetValueOrDefault(character ?? GameContext.ActiveCharacter);
    private CharacterTie OwnTie(string character)
    {
        if(!CharacterTies.TryGetValue(character,out var tie))CharacterTies[character]=tie=new();
        return tie;
    }
    // Attachment to whoever the player is just now.
    [JsonIgnore] public int Bond {get=>BondWith();set=>SetBond(value);}
    public int BondWith(string? character=null)=>Tie(character)?.Bond ?? 0;
    public void SetBond(int value,string? character=null)
    {
        character??=GameContext.ActiveCharacter;if(value==0 && !CharacterTies.ContainsKey(character))return;
        OwnTie(character).Bond=value;
    }
    private void ChangeBond(int by,string character)
    {
        if(!GameCharacters.Known(character))return;
        SetBond(Math.Max(0,BondWith(character)+by),character);
    }
    // A shared adventure brings them closer, but never past what daily care can reach further.
    internal void GrowBond(int by,string? character=null){int bond=BondWith(character);SetBond(Math.Max(bond,Math.Min(100,bond+by)),character);}
    public float TrustIn(string? character=null)=>Tie(character)?.Trust ?? 0;
    public float FamiliarityWith(string? character=null)=>Tie(character)?.Familiarity ?? 0;
    public float RelationshipWith(string? character=null)=>CharacterRelationships.GetValueOrDefault(character ?? GameContext.ActiveCharacter);
    public bool WaryOf(string? character=null)=>TrustIn(character)<=WaryBelow || RelationshipWith(character)<=WaryBelow;
    public CharacterAttitude AttitudeTo(string? character=null)
    {
        if(WaryOf(character))return CharacterAttitude.Wary;
        int bond=BondWith(character);
        return bond>=70 && TrustIn(character)>=0 ? CharacterAttitude.Devoted : bond>=25 ? CharacterAttitude.Friend :
            FamiliarityWith(character)>=5 || bond>=CallBondThreshold ? CharacterAttitude.Acquaintance : CharacterAttitude.Stranger;
    }
    // Somebody new for a Pet that already knows another of them.
    public bool NewFace(string? character=null)
    {
        character??=GameContext.ActiveCharacter;
        return AttitudeTo(character)==CharacterAttitude.Stranger && CharacterTies.Any(t=>t.Key!=character && t.Value.Familiarity>=5);
    }
    // A wary Pet still comes to somebody it is used to, unless it has lost all trust in them.
    public bool RespondsTo(string character)=>BondWith(character)>=CallBondThreshold && (!WaryOf(character) || BondWith(character)>=25 && TrustIn(character)>-50 && RelationshipWith(character)>-50);
    [JsonIgnore] public bool RespondsToCall=>RespondsTo(GameContext.ActiveCharacter);

    public void ChangeRelationship(float amount,string? character=null)
    {
        character??=GameContext.ActiveCharacter;bool person=GameCharacters.Known(character),newFace=person && NewFace(character);
        CharacterRelationships[character]=Math.Clamp(RelationshipWith(character)+amount,-100,100);
        if(person)
        {
            ShiftAlignment(amount);
            if(amount!=0)
            {
                var tie=OwnTie(character);tie.Trust=Math.Clamp(tie.Trust+(amount>0 ? .6f*amount : 1.6f*amount),-CharacterTie.MaxTrust,CharacterTie.MaxTrust);
                Acquaint(character,1);if(amount>0)tie.Good=Math.Min(1000000,tie.Good+1);else tie.Bad=Math.Min(1000000,tie.Bad+1);
            }
        }
        if(amount!=0)ObserveEvent(amount>0 ? TamagochiStateEvent.PlayerContact : TamagochiStateEvent.UnpleasantContact,"player-"+character,amount>0 ? NewContactId("player-care") : null);
        if(History.LastArea.Length==0 || !person && Math.Abs(amount)<.2f)return;
        if(newFace && amount!=0)History.Record(TamagochiMemoryKind.Introduction,"met-character",History.LastArea,"Met "+GameCharacters.Named(character)+".",amount>0 ? .4f : -.3f,.6f,new[]{character});
        if(Math.Abs(amount)<.2f)return;
        string who=GameCharacters.Named(character);
        History.Record(amount>0 ? TamagochiMemoryKind.Pleasant : TamagochiMemoryKind.Unpleasant,"player-care",History.LastArea,
            amount>0 ? $"Enjoyed spending time with {who}." : $"Had an upsetting moment with {who}.",amount>0 ? .6f : -.6f,.45f,new[]{character});
    }
    // Every meeting makes a person a little better known, a pleasant one or not.
    public void Acquaint(string character,float by)
    {
        if(!GameCharacters.Known(character) || !(by>0))return;
        var tie=OwnTie(character);tie.Familiarity=Math.Min(CharacterTie.MaxFamiliarity,tie.Familiarity+by);
    }
    // The hands of somebody it is wary of are no comfort. Costs no affection by itself, so nothing turns into a spiral.
    public void LiftedBy(string character)
    {
        if(!CanAct || !GameCharacters.Known(character))return;
        if(WaryOf(character))ObserveEvent(TamagochiStateEvent.UnpleasantContact,"held-"+character);
        Acquaint(character,.3f);
    }
    // Memories with one person, and those from the time when nobody noted who it was.
    public IEnumerable<TamagochiMemoryEvent> MemoriesOf(string character)=>History.Events.Where(e=>e.Participants.Contains(character));
    public IEnumerable<TamagochiMemoryEvent> SharedMemories()=>MemoriesOf(GameCharacters.Shared);

    private void ValidateCharacters()
    {
        CharacterRelationships??=new();
        foreach(var value in CharacterRelationships.Values)if(!float.IsFinite(value) || value is < -100 or > 100)throw new ArgumentException("Unsupported character relationship");
        CharacterTies??=new();
        foreach(var (id,tie) in CharacterTies){if(!DiscoveryMemory.ValidId(id) || tie==null)throw new ArgumentException("Unsupported relationship with a character");tie.Validate();}
    }

    // A save from before the hero and the heroine were separate people has one Bond and one affection for "the player".
    // They go to the person the player is now, and to nobody else: the other one starts as a stranger. The memories
    // keep the old name and stay shared.
    internal static void SeparateCharacters(JsonObject pet)
    {
        if(pet.ContainsKey(nameof(CharacterTies))){pet.Remove("Bond");return;}
        string now=GameContext.ActiveCharacter;int bond=0;float affection=0;
        if(pet["Bond"] is JsonValue b && !b.TryGetValue(out bond))throw new ArgumentException("Unsupported or corrupt save");
        var relations=pet[nameof(CharacterRelationships)] as JsonObject;
        if(relations?[GameCharacters.Shared] is JsonValue a)
        {
            if(!a.TryGetValue(out affection) || !float.IsFinite(affection))throw new ArgumentException("Unsupported character relationship");
            relations.Remove(GameCharacters.Shared);relations[now]=affection;
        }
        pet.Remove("Bond");var ties=new JsonObject();
        if(bond!=0 || affection!=0)ties[now]=new JsonObject
        {
            [nameof(CharacterTie.Bond)]=bond,
            [nameof(CharacterTie.Trust)]=Math.Clamp(affection*.8f+Math.Clamp(bond,0,100)*.2f,-100,100),
            [nameof(CharacterTie.Familiarity)]=Math.Clamp(Math.Max(bond*1.5f,Math.Abs(affection)*1.5f),1,100)
        };
        pet[nameof(CharacterTies)]=ties;
    }
}
