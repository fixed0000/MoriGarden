using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The page of the championships in the stadium menu: choosing one, going on with it, and who has won before.
internal partial class StadiumUi
{
    private bool cups,past;private Button cupMode=null!;private string championship="championship-sprout";private bool sure;
    private ChampionshipTable table=null!;private KarateTree tree=null!;private Panel treePanel=null!;
    internal Action<string,string>? StartChampionship;
    internal Action<string>? GiveUp;
    internal string Championship=>championship;
    internal bool OnChampionships=>cups;
    internal ChampionshipTable Table=>table;
    internal KarateTree Tree=>tree;
    internal string Info=>info.Text;
    internal bool CanEnter=>!enter.Disabled;
    internal string EnterText=>enter.Text;
    internal void OpenChampionship(string id,bool history=false){cups=true;past=history;if(SportsChampionships.Title(id).Length>0)championship=id;sure=false;Refresh();}

    private void RefreshChampionships()
    {
        var garden=owner();var stadium=garden.Stadium;
        Button Chip(string text,float x,bool on,Action action){var chip=Choice(chips,text,new(x,0,150,34),action);chip.SetPressedNoSignal(on);return chip;}
        Chip("Championships",0,!past,()=>{past=false;Refresh();}).Name="ChipCurrent";Chip("History",160,past,()=>{past=true;Refresh();}).Name="ChipHistory";
        if(past){History(stadium);}
        else
        {
            var ids=SportsChampionships.All.Select(c=>c.Id).Append(KarateChampionship.Id).ToArray();
            Lay(ids.Length,(i,at)=>
            {
                string id=ids[i];var c=SportsChampionships.Find(id);bool karate=c==null,open=karate ? Pet is {} p && KarateChampionship.Open(p.State) : SportsChampionships.Open(c!,garden);
                bool running=karate ? stadium.KarateChampionship!=null : stadium.Championship?.Id==id;int done=karate ? (stadium.KarateChampionship?.Round ?? 0) : running ? stadium.Championship!.Race : 0;
                var card=new StadiumCard{Position=at.Position,Size=at.Size,Name="Card-"+id,Title=SportsChampionships.Title(id).Replace(" Championship",""),Picture=StadiumPictures.Get(karate ? "karate" : SportsCatalog.Find(c!.Races[^1])!.Course),Open=open || running,Chosen=id==championship,
                    Levels=Enumerable.Range(0,karate ? 4 : c!.Races.Length).Select(r=>running && r<done).ToArray(),Cup=CupArt.Place(Pet?.State.Athletics.Championships.GetValueOrDefault(id)?.Cup ?? ""),HasCup=true,Running=running};
                cards.AddChild(card);card.Pressed+=()=>{championship=id;sure=false;Refresh();};
            });
        }
        var pet=Pet;var info=SportsChampionships.Find(championship);var lines=new List<string>();Clear(levels);levelTitle.Text="";Chosen=null;
        picture.Texture=StadiumPictures.Get(info==null ? "karate" : SportsCatalog.Find(info.Races[^1])!.Course);courseTitle.Text=SportsChampionships.Title(championship);courseTitle.AddThemeFontSizeOverride("font_size",courseTitle.Text.Length>22 ? 21 : 24);
        courseNote.Text=info?.Note ?? "Eight fighters, three rounds, and the champion of the stadium at the end.";
        goodAt.Text=info==null ? "Every fighter has a style of its own" : info.Races.Length+" races  ·  eight racers";
        var record=pet?.State.Athletics.Championships.GetValueOrDefault(championship);
        if(info!=null)
        {
            lines.Add("Races:  "+string.Join(", ",info.Races.Select(r=>SportsCatalog.Course(SportsCatalog.Find(r)!.Course)!.Title)));
            if(stadium.Championship is {} run && run.Id==championship)
            {
                var row=run.Row(run.PetId);var athlete=SportsChampionships.Athlete(garden);
                lines.Add($"{row.Name}:  {Place(run.Place(run.PetId))}, {row.Points} points");lines.Add($"Next:  race {run.Race+1} of {info.Races.Length}, {SportsCatalog.Course(run.Next.Course)!.Title}");
                if(athlete!=null){lines.Add($"Stamina at the start:  {SportsChampionships.StartShare(row,athlete.State,run.Race)*100:0}%  ·  Energy {athlete.State.Energy:0}");if(athlete.State.Energy<SportsChampionships.LeastEnergy)lines.Add(row.Name+" needs a rest in the garden first.");}
                else lines.Add(row.Name+" cannot race just now.");
                Continue(athlete?.State);
            }
            else Fresh(SportsChampionships.Refusal(garden,pet?.Id ?? "",championship));
        }
        else if(stadium.KarateChampionship is {} now)
        {
            var athlete=KarateChampionship.Athlete(garden);var rival=KarateChampionship.Find(now.Opponent);
            lines.Add($"{now.PetName}:  {KarateChampionship.Rounds[now.Round]}");if(rival!=null)lines.Add($"Against {rival.Name}, {rival.Style}:  {KarateStyles.Note(rival.Style)}");
            if(athlete==null)lines.Add(now.PetName+" cannot fight just now.");else lines.Add($"Energy {athlete.State.Energy:0} / 100"+(athlete.State.Energy<SportsChampionships.LeastEnergy ? "  ·  needs a rest first" : ""));
            Continue(athlete?.State);
        }
        else
        {
            if(pet!=null){var style=KarateStyles.StyleOf(pet.State);lines.Add($"{pet.State.Name} fights {style}:  {KarateStyles.Note(style)}");}
            Fresh(KarateChampionship.Refusal(garden,pet?.Id ?? ""));
        }
        this.info.Text=string.Join("\n",lines);
        void Fresh(string? refusal)
        {
            if(record is {Entries:>0})lines.Add($"Best:  {Place(record.BestPlace)}  ·  cups {record.Gold} gold, {record.Silver} silver, {record.Bronze} bronze");else lines.Add("Best:  not entered yet");
            lines.Add("For the first three:  a cup and stars");if(refusal!=null)lines.Add(refusal);enter.Text="Enter";enter.Disabled=refusal!=null;
        }
        void Continue(PetState? athlete)
        {
            enter.Text="Continue";enter.Disabled=athlete==null || athlete.Energy<SportsChampionships.LeastEnergy;
            var leave=new Button{Text=sure ? "Really give it up?" : "Give up",Size=new(294,38),Name="GiveUp"};GameMenu.Dress(leave,false,15);levels.AddChild(leave);
            leave.Pressed+=()=>{if(!sure){sure=true;Refresh();return;}sure=false;GiveUp?.Invoke(championship);Refresh();};
        }
    }
    private void History(StadiumProgress stadium)
    {
        var box=new Panel{Size=cards.Size};box.AddThemeStyleboxOverride("panel",GameMenu.Style(new("f4ead0"),16,GameMenu.Line,1));cards.AddChild(box);
        GameMenu.Say(box,"Championships of this garden",20,new(20,12,500,30),GameMenu.Ink);
        var list=new HistoryList{Position=new(14,50),Size=new(cards.Size.X-28,cards.Size.Y-62),Entries=stadium.ChampionshipHistory.AsEnumerable().Reverse().Take(11).ToArray(),Name="HistoryList"};box.AddChild(list);
        if(list.Entries.Length==0)GameMenu.Say(box,"Nobody has finished a championship yet.",16,new(20,60,500,30),GameMenu.Faint);
    }

    // ---- After a race or a bout of a championship. ----
    private void BuildBoards()
    {
        table=new ChampionshipTable{Position=new(24,58),Size=new(382,270),MouseFilter=Control.MouseFilterEnum.Ignore};resultsPanel.AddChild(table);
        treePanel=Box(result,new(170,226,940,310));treePanel.AddThemeStyleboxOverride("panel",GameMenu.Style(new("fbf4de"),16,GameMenu.Line,1));tree=new KarateTree{Position=new(20,12),Size=new(900,286),MouseFilter=Control.MouseFilterEnum.Ignore};treePanel.AddChild(tree);
    }
    private void HideBoards(){table.Hide();treePanel.Hide();}
    internal void ChampionshipResults(ChampionshipRun run,string text,bool more)
    {
        Results(text,more,"Next race");resultsTitle.Text=run.Info.Title.ToUpperInvariant();table.Show(run);resultText.Position=new(24,336);resultText.Size=new(382,104);
    }
    internal void KarateChampionshipResults(KarateChampionshipRun run,string text,bool more,string action,string champion="")
    {
        Results(text,more,action);tree.Show(run,champion);treePanel.Show();
    }
}

// One line for every finished championship: the day, the cup, who stood on the podium.
internal partial class HistoryList : Control
{
    internal ChampionshipEntry[] Entries=Array.Empty<ChampionshipEntry>();
    public override void _Draw()
    {
        var font=ThemeDB.FallbackFont;const float line=42;
        for(int i=0;i<Entries.Length && (i+1)*line<=Size.Y;i++)
        {
            var e=Entries[i];float y=i*line;DrawStyleBox(GameMenu.Style(i%2==0 ? new("fbf4de") : new("f2e8cd"),8),new(0,y,Size.X,line-3));CupArt.Draw(this,new(22,y+19),e.Place<=3 ? e.Place : 0,.85f);
            DrawString(font,new(46,y+17),Words.In(SportsChampionships.Title(e.Id)),HorizontalAlignment.Left,330,15,GameMenu.Ink);DrawString(font,new(46,y+33),Words.In("Podium:")+"  "+string.Join(", ",e.Podium.Select(Words.In)),HorizontalAlignment.Left,380,12,GameMenu.Faint);
            DrawString(font,new(Size.X-160,y+17),$"{e.Pet}  ·  {Words.In(StadiumUi.Place(e.Place))}",HorizontalAlignment.Right,150,14,GameMenu.Leaf);DrawString(font,new(Size.X-160,y+33),Words.In($"Day {e.Day}"),HorizontalAlignment.Right,150,12,GameMenu.Faint);
        }
    }
}
