namespace Mori;

// Which model file shows which hero, and what the menu calls them. Their looks in the drawings are in PersonLooks.
internal static class HeroModels
{
    private static readonly System.Collections.Generic.Dictionary<string,string> files=new(){[PersonLooks.Boy]="res://Assets/hero-boy.glb",[PersonLooks.Girl]="res://Assets/hero-girl.glb"};
    internal static readonly (string Id,string Title)[] Choices={(PersonLooks.Boy,"Hero"),(PersonLooks.Girl,"Heroine")};
    // A choice from a newer game, or a damaged one, becomes the hero.
    internal static string Known(string? hero)=>hero!=null && files.ContainsKey(hero) ? hero : PersonLooks.Boy;
    internal static string Of(string? hero)=>hero!=null && files.TryGetValue(hero,out var file) ? file : files[PersonLooks.Boy];
}
