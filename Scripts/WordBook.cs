using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Mori;

// One language: the English words of the game and what they are in it. A line of the file is "English<tab>translation";
// \n is a new line, {0} stands for anything (it is translated too, if it is in the book), {0:d} for a number.
// What is not there as a whole is looked for piece by piece; what is not there at all stays English.
internal sealed class WordBook
{
    private sealed record Pattern(Regex Shape,string Longest,string Other,int Weight);
    private readonly Dictionary<string,string> whole=new(StringComparer.Ordinal),loose=new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Pattern> patterns=new();
    private readonly Dictionary<string,string> known=new(StringComparer.Ordinal);
    private static readonly Regex Hole=new(@"\{(\d)(:d)?\}",RegexOptions.Compiled),Letters=new(@"[A-Za-zА-Яа-яЁё]{2}",RegexOptions.Compiled),Seam=new(@"\n|\s·\s|\s{2,}",RegexOptions.Compiled);
    // Where a text made of several can be taken apart, the wider seams first.
    private static readonly Regex[] Seams={ new(@"(\n+)"),new(@"(\s*·\s*)"),new(@"(\s{2,})"),new(@"(?<=[.!?…])(?<!Dr\.)(\s)(?=[\p{Lu}\d“""])"),new(@"(; )"),new(@"(: )"),new(@"(, )") };
    internal int Count=>whole.Count+patterns.Count;
    internal Action<string>? Missing;
    private bool lacking;

    internal static WordBook Read(IEnumerable<string> lines)
    {
        var book=new WordBook();int number=0;
        foreach(string raw in lines)
        {
            number++;string line=raw.TrimEnd('\r');if(line.Length==0 || line[0]=='#')continue;
            int tab=line.IndexOf('\t');if(tab<1 || tab==line.Length-1 || line.IndexOf('\t',tab+1)>=0)throw new FormatException($"Line {number}: English, one tab, translation");
            book.Add(line[..tab].Replace("\\n","\n"),line[(tab+1)..].Replace("\\n","\n"),number);
        }
        book.patterns.Sort((a,b)=>b.Weight-a.Weight);return book;
    }
    private void Add(string english,string other,int number)
    {
        var holes=Hole.Matches(english);
        if(holes.Count==0){if(!whole.TryAdd(english,other))throw new FormatException($"Line {number}: \"{english}\" is there twice");loose.TryAdd(english,other);return;}
        var ids=holes.Select(h=>h.Groups[1].Value).ToHashSet();
        if(Hole.Matches(other).Any(h=>!ids.Contains(h.Groups[1].Value)))throw new FormatException($"Line {number}: a {{number}} that the English does not have");
        var shape=new StringBuilder("^");int at=0;string longest="";int weight=0;var met=new HashSet<string>();
        void Plain(string s){shape.Append(Regex.Escape(s));weight+=s.Length;if(s.Length>longest.Length)longest=s;}
        foreach(Match h in holes)
        {
            Plain(english[at..h.Index]);string id=h.Groups[1].Value;
            shape.Append(!met.Add(id) ? $@"\k<n{id}>" : h.Groups[2].Success ? $@"(?<n{id}>[-+]?\d[\d.,:]*)" : $"(?<n{id}>.+?)");at=h.Index+h.Length;
        }
        Plain(english[at..]);shape.Append('$');
        patterns.Add(new(new Regex(shape.ToString(),RegexOptions.Singleline|RegexOptions.CultureInvariant),longest,Hole.Replace(other,"{$1}"),weight*4-holes.Count));
    }

    internal string Turn(string text)
    {
        if(text.Length==0 || !Letters.IsMatch(text))return text;
        if(known.TryGetValue(text,out var before))return before;
        lacking=false;string turned=Find(text,0) ?? text;if(lacking)Missing?.Invoke(text);
        if(known.Count>4000)known.Clear();known[text]=turned;return turned;
    }
    private string? Find(string text,int depth)
    {
        if(whole.TryGetValue(text,out var exact) || loose.TryGetValue(text,out exact))return exact;
        if(depth>5 || !Letters.IsMatch(text))return null;
        foreach(var p in patterns)
        {
            if(!text.Contains(p.Longest,StringComparison.Ordinal))continue;
            var hit=p.Shape.Match(text);if(!hit.Success)continue;
            // A hole takes one piece, never the neighbours beyond a wide seam; "{0} and {1}" joins names, not sentences.
            if(hit.Groups.Cast<Group>().Any(g=>g.Name[0]=='n' && (Seam.IsMatch(g.Value) || p.Weight<24 && g.Value.Count(c=>c==' ')>2)))continue;
            return Regex.Replace(p.Other,@"\{(\d)\}",m=>{string part=hit.Groups["n"+m.Groups[1].Value].Value;return Find(part,depth+1) ?? part;});
        }
        string bare=text.Trim();if(bare.Length!=text.Length && Find(bare,depth+1) is {} inner)return text.Replace(bare,inner);
        foreach(var seam in Seams)
        {
            if(!seam.IsMatch(text))continue;
            var parts=seam.Split(text);bool any=false;
            for(int i=0;i<parts.Length;i+=2)if(Find(parts[i],depth+1) is {} part){parts[i]=part;any=true;}
            if(!any)continue;
            // Sentences of a language without spaces stand close together.
            for(int i=1;i<parts.Length;i+=2)if(parts[i]==" " && parts[i-1].Length>0 && parts[i-1][^1]>0x2fff)parts[i]="";
            return string.Concat(parts);
        }
        lacking=true;return null;
    }
}
