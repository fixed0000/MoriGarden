using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --photo-check: the team gathers for a picture, poses by character, the file and the journal page; --photo-review keeps pictures.
public partial class GardenGame
{
    private bool photoCheckStarted;
    private void RunPhotoCheck(){if(photoCheckStarted)return;photoCheckStarted=true;CheckPhoto();}
    private async void CheckPhoto()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);bool drawn=DisplayServer.GetName()!="headless",review=drawn && OS.GetCmdlineUserArgs().Contains("--photo-review");
            GetWindow().Title="MoriGarden — Isolated photo check";int checks=0;const float dt=1f/60;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("PHOTO: "+description);}
            void Press(Key key)=>_UnhandledKeyInput(new InputEventKey { Pressed=true,PhysicalKeycode=key });
            var shy=new PetState{Name="Pip",Personality=new(){Energetic=-60,Kindness=30},Bond=30,Aggressiveness=-80};var wild=new PetState{Name="Fern",Personality=new(){Energetic=90}};
            pet.GardenEggs.Clear();pet.GardenEggs.Add(new(){Id="snap-a",Hatched=true,Color="Yellow",Tamagochi=wild});pet.GardenEggs.Add(new(){Id="snap-b",Hatched=true,Color="Blue",Tamagochi=shy});
            foreach(var p in new[]{pet,wild,shy}){p.Run=400;p.Energy=p.Fullness=90;p.Joy=p.Fun=60;}
            pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToList();SwitchZone(GardenZone.Expedition);GD.Seed(4);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var team=expeditionTeam!;var nav=team.Navigation;var photo=team.Photo;team.Discoveries.AutoScan=false;team.Plays=false;MeadowWeather.Clear();transition=-1;messageTime=0;
            async System.Threading.Tasks.Task Frame()
            {
                team.Step(dt,player.Position,camera);if(photo.Shutter)photoPending=true;
                if(drawn){gardenSky.Advance(pet.GardenSeconds,false);cameraRig.Follow(player.Position,dt);UpdateUi();team.Discoveries.UpdateIndicator(dt,player.Position,camera,!PhotoActive);AdvancePhoto(dt);avatarWalk?.Step(dt,0,true,false,0,false,player,false);await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
                else{AdvancePhoto(dt);if(Engine.GetProcessFrames()%60==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            }
            async System.Threading.Tasks.Task<bool> Until(Func<bool> done,float seconds){for(int i=0;i<seconds*60;i++){await Frame();if(done())return true;}return false;}
            async System.Threading.Tasks.Task Shot(string name)
            {if(!review)return;await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,name+".jpg"),.92f);}
            void Place(Vector2 at){player.Position=nav.Nearest(new(at.X,0,at.Y));player.Velocity=Vector3.Zero;team.Reposition(player.Position);for(int i=0;i<3;i++){team.Members[i].Body.Position=nav.Nearest(player.Position+new Vector3(-3+3*i,0,-3));team.Members[i].Body.ResetPhysicsInterpolation();}cameraRig.Yaw=.4f;cameraRig.Follow(player.Position,dt,true);}
            string folder=ExpeditionPhotos.Folder(savePath);
            pet.GardenSeconds=60;Place(new(-7,14));
            Check(TeamPhoto.PoseOf("snap-a",wild)==TamagochiFindGesture.Leap && TeamPhoto.PoseOf("snap-b",shy)==TamagochiFindGesture.Wonder,"Fern leaps, shy Pip hides its cheeks");
            await Frame();Press(Key.P);Check(PhotoActive && photo.Now==TeamPhoto.Phase.Gather,"P calls the team together");
            Check(await Until(()=>photo.Now==TeamPhoto.Phase.Count,9) && photo.Runners.Count==3 && team.Members.All(m=>ExpeditionCompanion.Flat(m.Body.Position,player.Position)<1.8f),"All three come and look into the camera");
            await Until(()=>photo.Digit==2,3);Check(photo.Digit==2,"It counts down");await Shot("1-count");
            Check(await Until(()=>photo.Shutter,4) && photo.InPicture.Count==3 && photo.Runners.All(r=>r.Stage==MeadowPlay.Stage.Dance),"Everybody poses when the picture is taken");
            if(drawn){await Until(()=>LastPhoto!=null && !photoTaking,3);Check(LastPhoto!=null && File.Exists(LastPhoto) && ExpeditionPhotos.Read(LastPhoto) is {} image && image.GetWidth()==1200 && image.GetHeight()==900,"A file of 1200 by 900 lies next to the save");}
            Check(await Until(()=>!PhotoActive,5) && team.Members.All(m=>m.Play==null) && new[]{pet,wild,shy}.All(p=>p.History.Events.Any(e=>e.Source=="team-photo")),"Then they go on and remember it");
            if(drawn){Check(photoCard.Visible && photoTitle.Text.Contains("Fern") && photoBelow.Text.StartsWith("Windfall Meadow",StringComparison.Ordinal),"The picture slides in with a caption");await Until(()=>photoCardTime>1,3);await Shot("2-card");}
            // Ways out.
            await Until(()=>team.Members.All(m=>m.ReadyForDiscovery),10);int files=ExpeditionPhotos.List(folder).Count;Press(Key.P);await Until(()=>photo.Runners.Count>0,4);Press(Key.Escape);Check(!PhotoActive && !paused && team.Members.All(m=>m.Play==null),"Esc: never mind");
            Press(Key.P);await Until(()=>photo.Runners.Count>0,4);team.Command("Wait",player.Position);await Frame();Check(!PhotoActive,"An order ends it");team.Command("Follow",player.Position);
            Check(ExpeditionPhotos.List(folder).Count==files,"No picture is taken then");Check(team.Members.All(m=>m.CancelConflicts==0 && m.PlanRefusals==0),"No action is left behind");
            var json=System.Text.Json.JsonSerializer.Serialize(pet);Check(!json.Contains("photos",StringComparison.OrdinalIgnoreCase),"The save knows nothing of the files");
            if(drawn)
            {
                // Other times of the day fill the page.
                foreach(var (seconds,at,what) in new[]{(262.0,new Vector2(-8,7),""),(355.0,new Vector2(-7,14),"fire"),(60.0,new Vector2(-24,16),"rain"),(110.0,new Vector2(2,-19),"")})
                {
                    pet.GardenSeconds=seconds;MeadowWeather.Clear();if(what=="rain"){MeadowWeather.Turn(MeadowWeather.Phase.Rain,200);for(int i=0;i<60*12;i++)MeadowWeather.Advance(dt);}
                    if(what=="fire")foreach(var fire in team.Discoveries.Fires)fire.Light();Place(at);await Until(()=>team.Members.All(m=>m.ReadyForDiscovery),10);Press(Key.P);Check(PhotoActive,$"A picture at {seconds:0} s of the day {what}");await Until(()=>!PhotoActive && !photoTaking,16);
                }
                MeadowWeather.Clear();pet.GardenSeconds=60;var all=ExpeditionPhotos.List(folder);Check(all.Count==5,"Five pictures are kept");
                OpenJournal();journal.TurnToPhotos();for(int i=0;i<8;i++)await Frame();
                Check(journal.PhotosOpen && journal.PhotoCount==5 && journal.PhotoText.Contains("Fern") && journal.ProgressText=="5 pictures","The journal shows them, the newest first");await Shot("3-album");journal.SelectPhoto(all[2]);await Frame();await Shot("4-album");
                journal.RemovePhoto();Check(File.Exists(all[2]),"The first press only asks");journal.RemovePhoto();Check(!File.Exists(all[2]) && journal.PhotoCount==4,"The second one removes that picture only");
                journal.Turn(false);Check(!journal.PhotosOpen && journal.ProgressText.Contains("of 23"),"The other pages come back");journal.Close();
            }
            GD.Print($"PHOTO_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("PHOTO_CHECK_FAILED: "+error);GD.Print("PHOTO_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
