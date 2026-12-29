using System.Linq;

namespace Mori;

// Which model file shows which hero, and what the menu calls them: all of it comes from GameCharacters.
internal static class HeroModels
{
    internal static (string Id,string Title)[] Choices=>GameCharacters.All.Select(c=>(c.Id,c.Title)).ToArray();
    // A choice from a newer game, from before the hero had an id of his own, or a damaged one becomes the hero.
    internal static string Known(string? hero)=>GameCharacters.Checked(hero);
    internal static string Of(string? hero)=>GameCharacters.Find(GameCharacters.Checked(hero))!.Model;
}
