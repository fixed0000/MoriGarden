using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The letters and the language of the game. All texts are written in English in the code; everything that is shown by a
// label, a button or a sign goes through the translation server by itself, what a picture draws itself asks Words.In.
internal static partial class Words
{
    internal const string English="en";
    internal static readonly (string Id,string Title)[] Choices={ (English,"English"),("ja","日本語") };
    internal static string Language { get;private set; }=English;
    internal static Font Plain { get;private set; }=null!;
    internal static Font Strong { get;private set; }=null!;
    private static WordBook? book;
    private static Pages? pages;

    // One round family for the whole game; it has Latin, Cyrillic and Japanese letters.
    internal static void DressLetters()
    {
        if(Plain!=null)return;
        Font Letters(string name){var font=new FontFile();var error=font.LoadDynamicFont($"res://Assets/Fonts/MPLUSRounded1c-{name}.ttf");if(error!=Error.Ok)throw new InvalidOperationException($"Font {name}: {error}");return font;}
        Plain=Letters("Medium");Strong=Letters("ExtraBold");
        var theme=ThemeDB.GetDefaultTheme();theme.DefaultFont=Plain;ThemeDB.FallbackFont=Plain;
        foreach(string kind in new[]{"Button","Label3D","TabContainer","TabBar"})theme.SetFont("font",kind,Strong);
    }
    internal static void Speak(string id)
    {
        if(Choices.All(c=>c.Id!=id))id=English;
        if(pages!=null){TranslationServer.RemoveTranslation(pages);pages=null;}
        Language=id;book=null;
        // The game is written in English, only the film is not: its few lines have a small book of their own.
        book=WordBook.Read(FileAccess.GetFileAsString($"res://Assets/Words/{id}.txt").Split('\n'));
        string log=OS.GetEnvironment("MORI_WORDS_LOG");
        if(log.Length>0 && id!=English){var met=new HashSet<string>();book.Missing=text=>{if(met.Add(text))System.IO.File.AppendAllText(log+"."+OS.GetProcessId(),text.Replace("\n","\\n")+"\n");};}
        pages=new Pages { Locale=id };TranslationServer.AddTranslation(pages);
        TranslationServer.SetLocale(id);
    }
    internal static string In(string text)=>book==null || Language==English && !text.Any(c=>c is >='\u0400' and <='\u04ff') ? text : book.Turn(text);

    private sealed partial class Pages : Translation
    {
        public override StringName _GetMessage(StringName srcMessage,StringName context)
        {
            string text=srcMessage.ToString(),turned=In(text);return turned==text ? "" : turned;
        }
    }
}
