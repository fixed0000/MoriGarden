using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private Panel memoriesPanel=null!;
    private OptionButton memoryPetPicker=null!;
    private RichTextLabel memoryText=null!;
    private bool memoriesOpen;
    private readonly List<ExpeditionPet> memoryRoster=new();
    private readonly Dictionary<Node3D,float> quietRest=new();
    private void BuildMemoriesUi(Control ui)
    {
        var open=new Button { Text="Memories",Position=new(43,492),Size=new(105,32) };details.AddChild(open);open.Pressed+=OpenMemories;
        memoriesPanel=Panel(ui,new(330,135,620,465),new Color(.97f,.95f,.89f,.94f));memoriesPanel.MouseFilter=Control.MouseFilterEnum.Stop;memoriesPanel.Hide();
        Text(memoriesPanel,"TAMAGOCHI MEMORIES",23,new(22,16,470,35),GardenArt.Ink);
        var close=new Button {Text="Close",Position=new(500,18),Size=new(96,32)};memoriesPanel.AddChild(close);close.Pressed+=()=>{memoriesOpen=false;memoriesPanel.Hide();};
        memoryPetPicker=new OptionButton {Position=new(22,63),Size=new(570,38)};memoriesPanel.AddChild(memoryPetPicker);memoryPetPicker.ItemSelected+=_=>RefreshMemories();
        memoryText=new RichTextLabel {Position=new(24,116),Size=new(568,326),BbcodeEnabled=false,ScrollActive=true};
        memoryText.AddThemeColorOverride("default_color",GardenArt.Ink);memoryText.AddThemeFontSizeOverride("normal_font_size",16);memoriesPanel.AddChild(memoryText);
    }
    private void OpenMemories()
    {
        if(albumOpen)CloseAlbum();
        memoryRoster.Clear();memoryRoster.AddRange(ExpeditionRoster.Available(pet));memoryPetPicker.Clear();
        foreach(var member in memoryRoster)memoryPetPicker.AddItem(member.State.Name);
        int selected=heldEgg?.Tamagochi is {} held ? memoryRoster.FindIndex(m=>ReferenceEquals(m.State,held)) : 0;
        if(memoryRoster.Count>0)memoryPetPicker.Select(Math.Max(0,selected));
        memoriesOpen=true;memoriesPanel.Show();RefreshMemories();memoryPetPicker.GrabFocus();
    }
    private void RefreshMemories()
    {
        if(memoryPetPicker.Selected<0 || memoryPetPicker.Selected>=memoryRoster.Count){memoryText.Text="Memories will grow through life together.";return;}
        var selected=memoryRoster[memoryPetPicker.Selected];var history=selected.State.History;
        var friendNames=pet.SocialLinks.Where(link=>link.Met && (link.First==selected.Id || link.Second==selected.Id) && link.ScoreFrom(selected.Id)>=25)
            .OrderByDescending(link=>link.ScoreFrom(selected.Id)).Select(link=>memoryRoster.FirstOrDefault(m=>m.Id==(link.First==selected.Id ? link.Second : link.First))?.State.Name).Where(n=>n!=null).Take(3).ToArray();
        var lines=new List<string>{string.Join("     ",GameCharacters.All.Select(c=>c.Title+":  "+Attitude(selected.State.AttitudeTo(c.Id))))+"\n"};
        if(friendNames.Length>0)lines.Add("Close friends: "+string.Join(", ",friendNames)+".\n");
        var favorite=history.Events.Where(e=>e.Place!=null && e.Valence>.2f).OrderByDescending(e=>e.Valence*e.Influence(history.Seconds)).FirstOrDefault();
        if(favorite!=null)lines.Add("Favorite places: "+TamagochiExperience.AreaTitle(favorite.Area)+".\n");
        lines.Add("Important moments\n");
        var important=history.Events.OrderByDescending(e=>e.Importance*.6f+e.Influence(history.Seconds)*.4f).Take(5).ToArray();
        lines.AddRange(important.Select(e=>"• "+e.Description));
        var recent=history.Events.Except(important).OrderByDescending(e=>e.LastAt).Take(4).ToArray();
        if(recent.Length>0){lines.Add("\nRecent experiences\n");lines.AddRange(recent.Select(e=>"• "+e.Description));}
        else if(important.Length==0)lines.Add("Your Tamagochi will remember meaningful moments as you spend time together.");
        memoryText.Text=string.Join("\n",lines);
    }
    private static string Attitude(CharacterAttitude attitude)=>attitude switch{CharacterAttitude.Devoted=>"devoted",CharacterAttitude.Friend=>"friends",CharacterAttitude.Acquaintance=>"getting to know each other",CharacterAttitude.Wary=>"wary",_=>"strangers"};
    private Dictionary<string,TamagochiExpressionDiagnostic> ExpressionDiagnostics
    {
        get
        {
            var result=new Dictionary<string,TamagochiExpressionDiagnostic>(StringComparer.Ordinal);
            // The face and what the Tamagochi is doing are shown together: one line answers "why does it look like that".
            void Add(string id,Node3D art,TamagochiAction? action)
            {
                if(art is ImportedTamagochi model)result[id]=model.ExpressionDiagnostics with{ActiveAction=action==null ? "None" : string.IsNullOrEmpty(action.ExecutionPhase) ? action.Type.ToString()! : $"{action.Type} · {action.ExecutionPhase}"};
            }
            if(expeditionTeam!=null){foreach(var member in expeditionTeam.Members)Add(member.Pet.Id,member.Art,member.Lifecycle.Current);}
            {
                if(friend.Visible)Add("main",friendArt,IndividualActionFor(friend)?.Lifecycle.Current);
                foreach(var egg in GardenResidents)if(egg.Tamagochi!=null)Add(egg.Data.Id,egg.Art,IndividualActionFor(egg)?.Lifecycle.Current);
            }
            return result;
        }
    }
    private void PauseIdleGesturePresentations(bool value)
    {
        if(expeditionTeam!=null){foreach(var member in expeditionTeam.Members)ImportedTamagochi.PauseIdleGestures(member.Art,value);}
        {
            if(friendArt!=null)ImportedTamagochi.PauseIdleGestures(friendArt,value);
            if(world!=null)foreach(var egg in GardenResidents)ImportedTamagochi.PauseIdleGestures(egg.Art,value);
        }
    }
    private void AdvanceTamagochiMemories(float dt)
    {
        string area=travel.AreaId(zone),title=TamagochiExperience.AreaTitle(area);
        void Bind(PetState state,Node3D art,CharacterBody3D actor,bool held,string id)
        {
            if(!state.CanAct)return;
            state.History.Visit(area,title,expeditionTeam?.Members.Where(m=>m.Pet.State!=state).Select(m=>m.Pet.Id).ToArray());
            ImportedTamagochi.BindPresentation(art,state,held,id);
            if(!sharedRest.Uses(actor) && art is ImportedTamagochi model && model.PoseKind is TamagochiPoseKind.Rest or TamagochiPoseKind.Sleep)
            {
                quietRest[art]=quietRest.GetValueOrDefault(art)+dt;
                if(quietRest[art]>20)state.History.Record(TamagochiMemoryKind.Pleasant,"quiet-rest",area,$"Enjoyed a quiet rest in {title}.",.6f,.5f,place:new(actor.Position.X,actor.Position.Y,actor.Position.Z));
            }
            else quietRest[art]=0;
            if(!held && player.Position.DistanceTo(actor.Position)<2)ImportedTamagochi.Attend(art,player,player.Position+Vector3.Up,20);
            if(held)ImportedTamagochi.Attend(art,ImportedTamagochi.PlayerCarry,player.Position+Vector3.Up*1.4f,90);
        }
        if(expeditionTeam!=null)
        {foreach(var member in expeditionTeam.Members)Bind(member.Pet.State,member.Art,member.Body,false,member.Pet.Id);}
        {
            if(friend.Visible)Bind(pet,friendArt,friend,MainLayer.Held,"main");
            foreach(var egg in GardenResidents)if(egg.Tamagochi is {} state)Bind(state,egg.Art,egg,egg.IsCarried,egg.Data.Id);
        }
        foreach(var node in quietRest.Keys.Where(n=>!GodotObject.IsInstanceValid(n) || !n.IsInsideTree()).ToArray())quietRest.Remove(node);
    }
}
