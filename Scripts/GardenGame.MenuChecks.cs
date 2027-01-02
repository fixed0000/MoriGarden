using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --menu-check: the title screen, the pause menu, a new garden that keeps the old one. --menu-review also takes pictures.
public partial class GardenGame
{
    private bool menuCheckStarted;
    private async void RunMenuCheck()
    {
        if(menuCheckStarted)return;menuCheckStarted=true;
        try
        {
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);int checks=0;bool review=OS.GetCmdlineUserArgs().Contains("--menu-review") && DisplayServer.GetName()!="headless";
            void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("MENU: "+text);}
            async System.Threading.Tasks.Task Wait(double seconds)=>await ToSignal(GetTree().CreateTimer(seconds),SceneTreeTimer.SignalName.Timeout);
            async System.Threading.Tasks.Task Look(string name)
            {
                if(!review)return;await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);using var picture=GetViewport().GetTexture().GetImage();picture.SavePng(Path.Combine(directory,name+".png"));
            }
            void Press(Key key)=>_UnhandledKeyInput(new InputEventKey{PhysicalKeycode=key,Pressed=true});
            Button Choice(Control column,string name)=>column.GetNode<Button>(name);
            void Click(Button button){if(!button.IsVisibleInTree() || button.Disabled)throw new Exception(button.Name+" cannot be pressed");button.EmitSignal(BaseButton.SignalName.Pressed);}
            Control? Focus()=>GetViewport().GuiGetFocusOwner();
            pet=new PetState{Name="Mori",IsEgg=false,Stars=7,BirthMark="menu-check"};
            foreach(var (id,name,colour,type) in new[]{("m-a","Fern","Green","Run"),("m-b","Pip","Pink","Fly"),("m-c","Dune","Orange","Power")})
                pet.GardenEggs.Add(new(){Id=id,Hatched=true,Color=colour,X=2+pet.GardenEggs.Count*1.3f,Z=3,Tamagochi=new PetState{Name=name,IsEgg=false,Stage="Adult",Specialization=type}});
            pet.GardenEggs.Add(new(){Id="m-d",Color="Black",X=-2,Z=4});
            PopulateEggs();int lives=pet.GardenEggs.Count;player.Position=new(0,0,5);cameraRig.Follow(player.Position,0,true);await Wait(.5);

            // ---- The title ----
            OpenTitle();await Wait(.25);await Look("1-title-writing");await Wait(3);
            Check(titleOpen && titleCamera.Current && menuRoot.Visible && titleColumn.Visible && !gardenHudRoot.Visible && !pauseMenu.Visible && !slotMenu.Visible,"The title stands over the garden and the garden's own signs are gone");
            Check(logo.Written && Focus()==Choice(titleColumn,"Continue") && continueNote.Text.Contains("Mori"),"The name is written, and Continue waits for Enter");
            await Look("1-title");double age=pet.GardenSeconds;var stood=player.Position;await Wait(1);Check(pet.GardenSeconds>age && player.Position.DistanceTo(stood)<.2f && !paused,"The garden goes on living behind it, the player stands still");
            Press(Key.B);Press(Key.Escape);Press(Key.E);Check(!showBag && !paused && titleOpen,"The keys of the garden do nothing here");
            Click(Choice(titleColumn,"Settings"));Check(pauseMenu.Visible && settingsPage.Visible && !controlsPage.Visible,"Settings open beside it");await Wait(.1);await Look("2-settings");
            var overall=settingsPage.GetNode<HSlider>("OverallVolume");overall.Value=50;Check(Mathf.Abs(AudioServer.GetBusVolumeDb(0)-Mathf.LinearToDb(.5f))<.01f && !AudioServer.IsBusMute(0),"The overall volume can be halved");
            overall.Value=0;Check(AudioServer.IsBusMute(0),"and turned off");overall.Value=100;Check(!AudioServer.IsBusMute(0) && Mathf.Abs(AudioServer.GetBusVolumeDb(0))<.01f,"and back");
            using(var kept=new ConfigFile()){kept.Load(DisplaySettingsPath);Check(kept.GetValue("audio","overall_volume",0).AsInt32()==100,"The setting is written down");}
            Click(Choice(titleColumn,"Controls"));await Wait(.1);await Look("2-controls");Check(controlsPage.Visible && !settingsPage.Visible,"The keys have a page of their own");
            Press(Key.Escape);Check(titleOpen && !pauseMenu.Visible,"Esc closes the page, not the title");
            Click(Choice(titleColumn,"LoadGame"));Check(slotMenu.Visible && !pauseMenu.Visible && slotAction.Disabled,"An empty slot cannot be loaded");await Wait(.1);await Look("2-slots");Press(Key.Escape);Check(!slotMenu.Visible && titleOpen,"Esc closes the slots");
            foreach(var column in new[]{titleColumn,pauseColumn})
            {
                var ring=column.GetChildren().OfType<Button>().ToArray();var at=ring[0];for(int i=0;i<ring.Length;i++)at=at.GetNode<Button>(at.FocusNeighborBottom);Check(at==ring[0] && at.GetNode<Button>(at.FocusNeighborTop)==ring[^1],$"The arrows go round {ring.Length} choices");
            }

            // ---- Into the garden, pause, back ----
            Click(Choice(titleColumn,"Continue"));Check(!menuRoot.Visible && titleOpen,"The words go first");await Wait(.55);await Look("3-flying");await Wait(.9);
            Check(!titleOpen && camera.Current && gardenHudRoot.Visible && !paused,"The camera has flown to the player");
            Press(Key.Escape);Check(paused && pauseMenu.Visible && overviewPage.Visible && pagePets.GetChildCount()==lives+1 && pageNumbers.Text.Contains($"{lives+1} Pets"),"The pause menu tells who lives here");await Wait(.1);await Look("4-pause");
            Check(Focus()==Choice(pauseColumn,"Resume"),"Resume waits for Enter");Click(Choice(pauseColumn,"Settings"));Check(settingsPage.Visible && !overviewPage.Visible,"The same settings are here");
            Press(Key.Escape);Check(paused && overviewPage.Visible,"The first Esc goes back a page");Press(Key.Escape);Check(!paused && !menuRoot.Visible,"the second one to the garden");
            Press(Key.Escape);Click(Choice(pauseColumn,"TitleScreen"));Check(titleOpen && !paused && titleColumn.Visible && !pauseColumn.Visible,"The title can be opened again");

            // ---- A new garden ----
            Click(Choice(titleColumn,"NewGarden"));Check(newGardenPage.Visible && !newGardenButton.Disabled && newGardenText.Text.Contains("slot 01"),"A new garden is asked about first, and says where the old one goes");await Wait(.1);await Look("5-new");
            Click(newGardenButton);await Wait(.5);
            Check(openingFilm!=null && !titleOpen && StoryOpen && zone==GardenZone.FloodedStation && firstMeeting!=null && pet.IsEgg,"A new game begins with the film, and the station waits behind it");
            void Esc(){foreach(bool down in new[]{true,false})GetViewport().PushInput(new InputEventKey{PhysicalKeycode=Key.Escape,Keycode=Key.Escape,Pressed=down});}
            for(int i=0;i<60 && !openingFilm!.Running;i++)await Wait(.1);Esc();await Wait(1.2);
            Check(openingFilm==null && !paused && !GetTree().Paused && zone==GardenZone.FloodedStation && camera.Current,"Esc leaves the film, not the story");await Look("6-station");
            Check(SaveStore.Load(savePath,out _).Expedition.FirstMeeting is {OnWay:true,Phase:FirstMeetingPhase.Explore},"The way is written down");
            SwitchZone(GardenZone.Garden,restoring:true);await Wait(.3);OpenTitle();await Wait(.3);Click(Choice(titleColumn,"Continue"));await Wait(.6);
            Check(zone==GardenZone.FloodedStation && firstMeeting!=null && openingFilm==null && !titleOpen,"Closed on the way, Continue leads back to the station without the film");
            pet.Expedition.FirstMeeting!.Phase=FirstMeetingPhase.Done;BeginFirstMeeting();await Wait(2);Check(zone==GardenZone.FloodedStation,"At the end of the way the two have a moment to look out");
            for(int i=0;i<120 && (zone!=GardenZone.Garden || transition>=0);i++)await Wait(.1);await Wait(.3);
            Check(!StoryOpen && firstMeeting==null && player.Position.DistanceTo(new(0,0,5))<1.5f && SaveStore.Load(savePath,out _).Expedition.FirstMeeting is {OnWay:false,Phase:FirstMeetingPhase.Done},"Where the story is not made yet, the garden opens, once");await Look("6-home");
            Check(!titleOpen && !paused && pet.IsEgg && pet.GardenEggs.Count==new PetState().GardenEggs.Count && pet.GardenEggs.All(e=>!e.Hatched) && pet.Stars!=7 && zone==GardenZone.Garden && camera.Current && pet.BirthMark is {Length:>0} and not "menu-check","An egg in an empty garden");await Wait(.3);await Look("6-new-garden");
            Check(SlotExists(SlotPath(0)) && SaveStore.LoadSlot(SlotPath(0)) is {Name:"Mori",Stars:7} old && old.GardenEggs.Count==lives,"The old garden lies whole in slot 01");
            Press(Key.Escape);Click(Choice(pauseColumn,"LoadGame"));saveSlots.Select(0);RefreshSlotButton();Click(slotAction);await Wait(.3);
            Check(!paused && pet.Stars==7 && pet.BirthMark=="menu-check" && pet.GardenEggs.Count==lives && GardenResidents.Count()==lives,"and comes back as it was");
            OpenTitle();for(int i=0;i<SaveSlotCount;i++)if(!SlotExists(SlotPath(i))){saveSlots.Select(i);SaveToSlot();}
            Click(Choice(titleColumn,"NewGarden"));Check(FreeSlot()<0 && newGardenButton.Disabled && pet.Stars==7,"With every slot in use nothing can be lost");
            Press(Key.Escape);SwitchZone(GardenZone.Lobby);await Wait(1.6);OpenTitle();await Wait(.4);Check(titleCamera.Current,"The title opens on the plaza too");await Look("7-plaza");
            GD.Print($"MENU_CHECK_OK {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("MENU_CHECK_FAILED "+error);GetTree().Quit(1);}
    }
}
