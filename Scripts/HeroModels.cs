namespace Mori;

// Which model file shows which hero. The heroine joins this list (and PersonLooks, for the drawings) when she is made.
internal static class HeroModels
{
    private static readonly System.Collections.Generic.Dictionary<string,string> files=new(){[PersonLooks.Boy]="res://Assets/hero-boy.glb"};
    internal static string Of(string? hero)=>hero!=null && files.TryGetValue(hero,out var file) ? file : files[PersonLooks.Boy];
}
