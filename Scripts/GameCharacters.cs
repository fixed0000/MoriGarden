using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// A person the player can be. The id is written into every save (relationships, memories, drawings) and never changes.
public sealed record GameCharacter(string Id,string Title,string Named,string Model);

// Everybody the player can be. A new person needs one line here and a look in PersonLooks; the relationships, the
// memories, the settings, the editor and the drawings take the rest from this list.
public static class GameCharacters
{
    public const string Hero="hero",Heroine="heroine";
    // How saves from before the two became separate people named "the player", whoever it was. Memories with this name
    // stay shared: nobody can tell any more which of the two was there.
    public const string Shared="player";
    private static readonly List<GameCharacter> all=new()
    {
        new(Hero,"Hero","the hero","res://Assets/hero-boy.glb"),
        new(Heroine,"Heroine","the heroine","res://Assets/hero-girl.glb"),
    };
    public static IReadOnlyList<GameCharacter> All=>all;
    public static bool Known(string? id)=>id!=null && all.Any(c=>c.Id==id);
    public static GameCharacter? Find(string? id)=>all.FirstOrDefault(c=>c.Id==id);
    // A choice from an older save becomes the hero; so does an unknown or damaged one.
    public static string Checked(string? id)=>Known(id) ? id! : Hero;
    public static string Named(string id)=>Find(id)?.Named ?? "you";
    internal static void Add(GameCharacter character){if(!Known(character.Id))all.Add(character);}
    internal static void Remove(string id){if(id is not (Hero or Heroine))all.RemoveAll(c=>c.Id==id);}
}

// The one place that knows who the player is just now. Whatever happens between a Pet and the player asks here once,
// when it begins, and keeps the id for as long as it lasts (a call, a given meal, a bath together).
public static class GameContext
{
    public static string ActiveCharacter {get;private set;}=GameCharacters.Hero;
    public static event Action<string>? CharacterChanged;
    public static void Activate(string? id)
    {
        string next=GameCharacters.Checked(id);if(next==ActiveCharacter)return;
        ActiveCharacter=next;CharacterChanged?.Invoke(next);
    }
}

public enum CharacterAttitude { Stranger,Acquaintance,Friend,Devoted,Wary }

// What one Pet has with one person. Affection (how much it likes the person) is kept beside it in
// PetState.CharacterRelationships, where Pets that gave each other presents have theirs as well.
public sealed class CharacterTie
{
    public const float MaxTrust=100,MaxFamiliarity=100;
    public int Bond {get;set;}            // attachment: grows with care, meals and presents
    public float Trust {get;set;}         // -100..100: is hurt more by one bad moment than one good moment mends
    public float Familiarity {get;set;}   // 0..100: how well it knows the person, liked or not
    public int Good {get;set;}            // how many pleasant and unpleasant moments there have been
    public int Bad {get;set;}
    public void Validate()
    {
        if(Bond<0 || !float.IsFinite(Trust) || Trust is < -100 or > 100 || !float.IsFinite(Familiarity) || Familiarity is < 0 or > 100 || Good<0 || Bad<0)
            throw new ArgumentException("Unsupported relationship with a character");
    }
}
