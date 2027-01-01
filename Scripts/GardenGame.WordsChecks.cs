using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --requests-check --part=words: the language is chosen in the settings and kept, every place, sign and window is in it,
// and the longer words do not run over what stands beside them.
public partial class GardenGame
{
    // Names, keys and the title of the game stay in Latin letters.
    private static readonly Regex Foreign=new(@"(?<![A-Za-z])(?!(?:Mori|MoriGarden|WASD|IJKL|Shift|Space|Ctrl|Esc|Tab|Enter|FPS|English|Zed|Lv|pt|slot|cm|km)(?![A-Za-z]))[A-Za-z]{3,}",RegexOptions.Compiled);
    private async Task AskWords()
    {
        var left=new SortedSet<string>();var tight=new SortedSet<string>();string folder=Path.GetDirectoryName(savePath)!;
        void Look(string where)
        {
            void Walk(Node node)
            {
                if(node is CanvasItem {Visible:false} or Node3D {Visible:false} or CanvasLayer {Visible:false})return;
                string text=node switch{Label l=>l.Text,Label3D s=>s.Text,Button b=>b.Text,_=>""};
                bool own=node.AutoTranslateMode==AutoTranslateModeEnum.Disabled;
                if(text.Length>0 && !own && Words.Language!=Words.English){string other=Words.In(text);foreach(Match m in Foreign.Matches(other)){left.Add($"{where}: {m.Value} | {other.Replace("\n","\\n")}");break;}}
                // A label of one line inside a card, and buttons in a row.
                if(node is Label {AutowrapMode:TextServer.AutowrapMode.Off,HorizontalAlignment:HorizontalAlignment.Left} line && line.Text.Length>0 && line.GetParent() is Panel card)
                {
                    float wide=Words.In(line.Text).Split('\n').Max(t=>line.GetThemeFont("font").GetStringSize(t,fontSize:line.GetThemeFontSize("font_size")).X);
                    if(line.Position.X+wide>card.Size.X+2)tight.Add($"{where}: {Words.In(line.Text)} is {line.Position.X+wide-card.Size.X:0} too long");
                }
                if(node is Button one && one.Text.Length>0 && node.GetParent() is {} row)
                    foreach(var two in row.GetChildren().OfType<Button>())
                        if(two!=one && two.Text.Length>0 && two.Visible && one.GetRect().Grow(-2).Intersects(two.GetRect().Grow(-2)))tight.Add($"{where}: {Words.In(one.Text)} lies over {Words.In(two.Text)}");
                foreach(var child in node.GetChildren())Walk(child);
            }
            Walk(GetTree().Root);
        }
        async Task Shot(string name)
        {
            for(int i=0;i<8;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            Look(name);if(!Pictures)return;
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SavePng(Path.Combine(folder,name+".png"));
        }
        pet.Name="Zed";Hatch(pet);pet.Stars=300;
        Words.Speak("de");Asked(Words.Language==Words.English && Words.In("Settings")=="Settings","A language that is not there leaves the game English");
        OpenTitle(true);await Live(.5f);TurnMenu(MenuPage.Settings);await Live(.2f);
        var choice=settingsPage.GetNode<OptionButton>("Language");Asked(choice.ItemCount==Words.Choices.Length && choice.Selected==0,"The settings offer every language");
        choice.Select(1);choice.EmitSignal(OptionButton.SignalName.ItemSelected,1);
        Asked(Words.Language=="ja" && Words.In("Settings")=="設定" && Words.Plain.HasChar('設') && Words.Plain.HasChar('Ж') && Words.Strong.HasChar('庭'),"Japanese at one click, and the letters have it");
        await Tour();
        foreach(string line in left)GD.Print("WORDS_LEFT "+line);foreach(string line in tight)GD.Print("WORDS_TIGHT "+line);
        Asked(left.Count==0,$"Everything is Japanese ({left.Count} texts are not, first {left.FirstOrDefault()})");
        Asked(tight.Count==0,$"Everything fits ({tight.Count} do not, first {tight.FirstOrDefault()})");
        choice.Select(0);choice.EmitSignal(OptionButton.SignalName.ItemSelected,0);Asked(Words.In("Settings")=="Settings","And back to English");
        SwitchZone(GardenZone.Garden);await Live(.5f);OpenTitle(true);await Live(.5f);TurnMenu(MenuPage.Settings);await Live(.2f);await Tour();
        foreach(string line in tight)GD.Print("WORDS_TIGHT "+line);Asked(tight.Count==0,$"English fits with the new letters too ({tight.Count} do not, first {tight.FirstOrDefault()})");
        async Task Tour()
        {
            await Shot(Words.Language+"-title-settings");TurnMenu(MenuPage.Controls);await Shot(Words.Language+"-title-controls");
            EndTitle();await Live(.4f);
            await Shot(Words.Language+"-garden");
            Press(Key.Escape);await Shot(Words.Language+"-pause");Press(Key.Escape);
            Press(Key.B);await Shot(Words.Language+"-inventory");Press(Key.Escape);if(paused)Press(Key.Escape);
            OpenJournal();await Shot(Words.Language+"-journal");Press(Key.Escape);if(paused)Press(Key.Escape);
            foreach(var place in new[]{GardenZone.Lobby,GardenZone.Academy,GardenZone.CoastalCove,GardenZone.MarbleIsle,GardenZone.Stadium,GardenZone.Village})
            {
                SwitchZone(place);await Live(.8f);await Shot(Words.Language+"-place-"+place);
            }
        }
    }
}
