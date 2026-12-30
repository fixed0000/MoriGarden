using System;
using System.IO;
using System.Linq;
using Mori;

// The languages of the game: how a text is put together from the book, and that the Japanese book itself is sound.
internal static class WordBookChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var book=WordBook.Read(new[]{"# note","Rain\t雨","Run\tはしる","Lake shore\t湖","{0} is here\t{0}はここ","Seats {0:d} of {1:d}\t席 {0}／{1}","Hello!\tこんにちは！","{0} and {1}\t{0}と{1}","Dr. Sana\tサナ先生","Waiting for {0}\t{0}をまっています","Loves   {0}\tすき　{0}","Ab\\nCd\tあ\\nい"});
        void Says(string text,string other)=>check(book.Turn(text)==other,$"Words: \"{text.Replace("\n","\\n")}\" becomes \"{other.Replace("\n","\\n")}\" ({book.Turn(text)})");
        Says("Rain","雨");Says("RAIN","雨");Says("Pip is here","Pipはここ");Says("Seats 2 of 4","席 2／4");Says("Seats two of 4","Seats two of 4");
        Says("Rain · Run","雨 · はしる");Says("  Rain ","  雨 ");Says("Rain and Run","雨とはしる");Says("Ab\nCd","あ\nい");
        Says("Dr. Sana: Hello! Pip is here","サナ先生: こんにちは！Pipはここ");
        Says("Waiting for Pip · Rain","Pipをまっています · 雨");
        Says("We go there now and then we come home again","We go there now and then we come home again");
        Says("12:30","12:30");Says("雨","雨");
        string gone="";book.Missing=t=>gone+=t;book.Turn("Unknown words");check(gone=="Unknown words","Words: what is not in the book is reported once and stays as it is");
        bool twice=false;try{WordBook.Read(new[]{"Rain\t雨","Rain\tあめ"});}catch(FormatException){twice=true;}check(twice,"Words: the same line twice is refused");
        string file=new[]{"Assets/Words/ja.txt","../Assets/Words/ja.txt","../../../../Assets/Words/ja.txt"}.Select(p=>Path.Combine(AppContext.BaseDirectory.Contains("bin") && p.StartsWith("../../") ? AppContext.BaseDirectory : Directory.GetCurrentDirectory(),p)).First(File.Exists);
        var japanese=WordBook.Read(File.ReadAllLines(file));check(japanese.Count>2000,$"Words: the Japanese book opens with {japanese.Count} entries");
        foreach(string text in new[]{"Опоздал. Мама будет злиться…","Ну и морока…","И каникулы кончились. Завтра в школу.","Всё-таки как уезжаешь из Токио, за окном ничего не видно.","Почему не объявили станцию?","Мне же не до конечной!","Где я?.."})
            check(!japanese.Turn(text).Any(c=>c is >='А' and <='я'),"Words: the film speaks Japanese: "+text);
        var english=WordBook.Read(File.ReadAllLines(file.Replace("ja.txt","en.txt")));check(english.Count==7,"Words: the seven lines of the film are there in English");
        check(!File.ReadAllText(file).Contains("チャオ"),"Words: the old name of the Pets is nowhere in the book");
    }
}
