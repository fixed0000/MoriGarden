using System;
using System.Collections.Generic;

namespace Mori;

// G.5B: what somebody in a drawing looks like. A drawing keeps the look of the moment it was made, so it never
// changes when its subject grows, is repainted or gets another model. Pure data: the garden fills it from the real
// model (GardenGame.Drawing), the composer draws it (TamagochiDrawingModels).
public sealed class PetLook
{
    // Colours as the model has them (hex): the body, the paws and feet, the iris.
    public string Body { get; set; }="e8adba";
    public string Paws { get; set; }="f8ebe5";
    public string Iris { get; set; }="2c2b38";
    // The mouth it was born with: 0 none, 1 "v", 2 "^".
    public int Mouth { get; set; }
    public bool Child { get; set; }
    // The design of a grown one: its specialization or "Chaos" (empty: a round head without a crest), the Alignment it
    // took in its cocoon and the colour of the crest.
    public string Crest { get; set; }="";
    public string Mood { get; set; }="";
    public string CrestColour { get; set; }="";
    // The model's own size and how it has grown in width and height (1 = as hatched).
    public float Size { get; set; }=1;
    public float Wide { get; set; }=1;
    public float Tall { get; set; }=1;

    // A drawing without a stored look: one colour all over (a coloured egg), or the default pet.
    public static PetLook Plain(string? tint)=>string.IsNullOrEmpty(tint) ? new() : new(){Body=tint,Paws=tint};
    internal PetLook Checked()
    {
        static float Near1(float v)=>float.IsFinite(v) ? Math.Clamp(v,.6f,1.5f) : 1;
        return new(){Body=Body ?? "e8adba",Paws=Paws ?? Body ?? "f8ebe5",Iris=Iris ?? "2c2b38",Mouth=Math.Clamp(Mouth,0,2),Child=Child,Crest=Crest ?? "",Mood=Mood ?? "",CrestColour=string.IsNullOrEmpty(CrestColour) ? Body ?? "e8adba" : CrestColour,Size=Near1(Size),Wide=Near1(Wide),Tall=Near1(Tall)};
    }
}

// The hero or heroine of the game as the pets draw them: colours and a few proportions, no drawing code. Every
// composition works with any look.
public sealed record PersonLook
{
    public required string Hair { get; init; }
    public required string Skin { get; init; }
    public required string Eyes { get; init; }
    public required string Jacket { get; init; }
    public required string Shirt { get; init; }
    public required string Shorts { get; init; }
    public required string Shoes { get; init; }
    // Shares of the whole height: the head with its hair, the legs from the hem to the ground.
    public float Head { get; init; }=.36f;
    public float Legs { get; init; }=.25f;
    // Hair: how many points stand up, how high (in heads), how far it falls below the ears (in heads).
    public int HairPoints { get; init; }=5;
    public float HairRise { get; init; }=.22f;
    public float HairFall { get; init; }=.10f;
    // Things not everybody wears (null: none).
    public string? Visor { get; init; }
    public string? VisorFrame { get; init; }
    public string? Scarf { get; init; }
    public string? Trim { get; init; }
    public string? Sleeves { get; init; }
    public string? Gloves { get; init; }
    public string? Stockings { get; init; }
    public string? ShoeStrap { get; init; }
    // Hair wound into two pointed horns, held by ties; a closed shirt with a star and the straps of a backpack; rings on the stockings.
    public string? Horns { get; init; }
    public string? Star { get; init; }
    public string? Straps { get; init; }
    public string? Rings { get; init; }
}

// Everybody the pets can draw. A look is named by the id the memories and relationships of a pet use for the
// person, and by its edition: when somebody's clothes change, a new edition is added and the old one stays, so old
// drawings stay as they are. The heroine is one more entry here (and in HeroModels).
public static class PersonLooks
{
    public const string Boy=GameCharacters.Hero;
    public const string Girl=GameCharacters.Heroine;
    private static readonly Dictionary<string,PersonLook[]> all=new()
    {
        [Boy]=new[]{new PersonLook
        {
            Hair="1f8376",Skin="f2c39b",Eyes="d98a1e",Jacket="8ea3b8",Shirt="2a2733",Shorts="5a2560",Shoes="5a2560",
            Visor="f6b32c",VisorFrame="4a4d57",Scarf="ee7d1a",Trim="ee7d1a",Sleeves="2a2733",Gloves="f4f0e6",Stockings="2a2733",ShoeStrap="ee7d1a"
        }},
        [Girl]=new[]{new PersonLook
        {
            Hair="e9e6cf",Skin="f2c39b",Eyes="a5573c",Jacket="ece6d6",Shirt="ece6d6",Shorts="3b3a4a",Shoes="3b3a4a",
            Trim="8fdcc4",Sleeves="2c2b38",Gloves="3b3a4a",Stockings="f1f1ea",Rings="2c2b38",ShoeStrap="f0bd2c",
            Horns="2c2b38",Star="1f7f80",Straps="3b3a4a",HairPoints=5,HairRise=.05f,HairFall=.62f
        }}
    };
    // Pictures from before the heroine had her own id name the hero "player".
    private static string? Now(string? id)=>id==GameCharacters.Shared ? Boy : id;
    public static bool Known(string? id)=>id!=null && all.ContainsKey(id);
    public static IReadOnlyCollection<string> Ids=>all.Keys;
    public static int Edition(string? id)=>Now(id) is {} who && all.TryGetValue(who,out var looks) ? looks.Length : all[Boy].Length;
    // An unknown person (a save from a newer game) is drawn as the hero rather than failing.
    public static PersonLook Of(string? id,int edition)
    {
        var looks=Now(id) is {} who && all.TryGetValue(who,out var known) ? known : all[Boy];
        return looks[Math.Clamp(edition<=0 ? looks.Length : edition,1,looks.Length)-1];
    }
    internal static void Add(string id,PersonLook look)=>all[id]=all.TryGetValue(id,out var looks) ? [..looks,look] : [look];
    internal static void Remove(string id){if(id!=Boy && id!=Girl)all.Remove(id);}
}
