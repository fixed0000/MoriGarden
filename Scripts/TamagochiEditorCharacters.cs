using System;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Mori;

// What the Tamagochi Editor shows and changes between one Pet and each person the player can be. Changing one person
// never touches another.
internal static class TamagochiEditorCharacters
{
    private const int MostBond=100_000,MostMoments=1_000_000;
    internal static object Capture(PetState pet)=>GameCharacters.All.Select(person=>
    {
        var tie=pet.Tie(person.Id);
        return new{id=person.Id,title=person.Title,active=person.Id==GameContext.ActiveCharacter,known=tie!=null,
            attitude=pet.AttitudeTo(person.Id).ToString(),bond=tie?.Bond ?? 0,affection=pet.RelationshipWith(person.Id),trust=tie?.Trust ?? 0,
            familiarity=tie?.Familiarity ?? 0,good=tie?.Good ?? 0,bad=tie?.Bad ?? 0,answersCall=pet.RespondsTo(person.Id),
            memories=Memories(pet,person.Id)};
    }).ToArray();
    internal static object Shared(PetState pet)=>Memories(pet,GameCharacters.Shared);
    private static object[] Memories(PetState pet,string id)=>pet.MemoriesOf(id).OrderByDescending(e=>e.LastAt).Take(12)
        .Select(e=>(object)new{description=e.Description,area=e.Area,valence=e.Valence,occurrences=e.Occurrences,ageSeconds=Math.Max(0,pet.History.Seconds-e.LastAt)}).ToArray();

    // The section of a request: {"hero":{...},"heroine":{...}}, only what is to change.
    internal static void Apply(PetState pet,JsonObject people)
    {
        foreach(var (id,edit) in people)Apply(pet,id,edit as JsonObject ?? throw new ArgumentException("Invalid character relationship."));
    }
    private static void Apply(PetState pet,string id,JsonObject edit)
    {
        if(edit.Any(p=>p.Key is not ("bond" or "affection" or "trust" or "familiarity" or "good" or "bad")))throw new ArgumentException("Unknown character relationship field.");
        if(!GameCharacters.Known(id))throw new ArgumentException("Choose one of the playable characters.");
        if(edit.Count==0)throw new ArgumentException("Nothing to change for this character.");
        float? Number(string key,float low,float high,string title)
        {
            if(!edit.ContainsKey(key))return null;
            if(edit[key] is not JsonValue value || value.GetValueKind()!=JsonValueKind.Number || !value.TryGetValue(out double number) || !double.IsFinite(number) || number<low || number>high)
                throw new ArgumentException($"{title} must be a number between {low:0} and {high:0}.");
            return (float)number;
        }
        int? Whole(string key,int high,string title)
        {
            if(!edit.ContainsKey(key))return null;
            if(edit[key] is not JsonValue value || value.GetValueKind()!=JsonValueKind.Number || !value.TryGetValue(out int number) || number<0 || number>high)
                throw new ArgumentException($"{title} must be a whole number between 0 and {high}.");
            return number;
        }
        // Everything is read and checked first, then written.
        int? bond=Whole("bond",MostBond,"Bond"),good=Whole("good",MostMoments,"Good moments"),bad=Whole("bad",MostMoments,"Bad moments");
        float? affection=Number("affection",-100,100,"Affection"),trust=Number("trust",-100,100,"Trust"),familiarity=Number("familiarity",0,100,"Familiarity");
        if(!pet.CharacterTies.TryGetValue(id,out var tie))pet.CharacterTies[id]=tie=new();
        tie.Bond=bond ?? tie.Bond;tie.Trust=trust ?? tie.Trust;tie.Familiarity=familiarity ?? tie.Familiarity;tie.Good=good ?? tie.Good;tie.Bad=bad ?? tie.Bad;
        if(affection is {} liking)pet.CharacterRelationships[id]=liking;
    }
}
