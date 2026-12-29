using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --hide-check: counting, hiding places out of sight, looking out, creeping round, finding, giving away, the end; --hide-review keeps pictures.
public partial class GardenGame
{
    private bool hideCheckStarted;
    private void RunHideCheck(){if(hideCheckStarted)return;hideCheckStarted=true;CheckHide();}
    private async void CheckHide()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);bool drawn=DisplayServer.GetName()!="headless",review=drawn && OS.GetCmdlineUserArgs().Contains("--hide-review");
            GetWindow().Title="MoriGarden — Isolated hide and seek check";int checks=0;const float dt=1f/60;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("HIDE: "+description);}
            void Press(Key key)=>_UnhandledKeyInput(new InputEventKey { Pressed=true,PhysicalKeycode=key });
            var shy=new PetState{Name="Pip",Personality=new(){Energetic=-60,Kindness=30},Bond=30,Aggressiveness=-80};var wild=new PetState{Name="Fern",Personality=new(){Energetic=90,Carefree=60}};
            pet.GardenEggs.Clear();pet.GardenEggs.Add(new(){Id="snap-a",Hatched=true,Color="Yellow",Tamagochi=wild});pet.GardenEggs.Add(new(){Id="snap-b",Hatched=true,Color="Blue",Tamagochi=shy});
            void Fresh(){foreach(var p in new[]{pet,wild,shy}){p.Run=400;p.Energy=p.Fullness=90;p.Joy=p.Fun=60;}}
            Fresh();pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToList();SwitchZone(GardenZone.Expedition);GD.Seed(4);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var team=expeditionTeam!;var nav=team.Navigation;var game=team.Hide;team.Discoveries.AutoScan=false;team.Plays=false;MeadowWeather.Clear();transition=-1;messageTime=0;pet.GardenSeconds=60;
            async System.Threading.Tasks.Task Frame()
            {
                team.Step(dt,player.Position,camera);AdvanceHide(dt);
                if(drawn){gardenSky.Advance(pet.GardenSeconds,false);cameraRig.Follow(player.Position,dt);UpdateUi();AdvancePhoto(dt);avatarWalk?.Step(dt,0,true,false,0,false,player,false);await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
                else if((hideFrames++&31)==0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            async System.Threading.Tasks.Task<bool> Until(Func<bool> done,float seconds){for(int i=0;i<seconds*60;i++){await Frame();if(done())return true;}return false;}
            async System.Threading.Tasks.Task Shot(string name)
            {if(!review)return;await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,name+".jpg"),.92f);}
            void Stand(Vector3 at){player.Position=nav.Nearest(at);player.Velocity=Vector3.Zero;cameraRig.Follow(player.Position,dt,true);}
            void Place(Vector2 at){Stand(new(at.X,0,at.Y));team.Reposition(player.Position);for(int i=0;i<3;i++){team.Members[i].Body.Position=nav.Nearest(player.Position+new Vector3(-2+2*i,0,-2));team.Members[i].Body.ResetPhysicsInterpolation();}}
            bool Seen(ExpeditionCompanion m){using var ray=PhysicsRayQueryParameters3D.Create(player.Position+Vector3.Up*1.15f,m.Body.Position+Vector3.Up*.3f,1);return gameWorld().DirectSpaceState.IntersectRay(ray).Count==0;}
            World3D gameWorld()=>player.GetWorld3D();
            // The camera looks from the player to a Pet.
            void Turn(Vector3 to){var d=to-player.Position;cameraRig.Yaw=Mathf.Atan2(-d.X,-d.Z);cameraRig.Pitch=.12f;cameraRig.Follow(player.Position,dt,true);}

            Check(WindfallMeadow.Covers.Count>120,$"{WindfallMeadow.Covers.Count} trunks and rocks to hide behind");
            Check(HideAndSeek.Restless("snap-a",wild)>.7f && HideAndSeek.Restless("snap-b",shy)<.3f,"Fern cannot sit still, Pip can");
            var home=new Vector2(-9,12);Place(home);await Frame();
            Press(Key.O);Check(HideCounting && game.Hiders.Count==3 && game.Runners.Count==3,"O: the player counts, everybody runs");
            Check(game.Runners.Select(r=>r.Spot).Distinct().Count()==3 && game.Hiders.Select(h=>h.Cover).Distinct().Count()==3,$"Each has a place of its own out of {game.Covers}");
            float fernWay=ExpeditionCompanion.Flat(game.Runners.First(r=>r.Pet.Pet.Id=="snap-a").Spot,player.Position),pipWay=ExpeditionCompanion.Flat(game.Runners.First(r=>r.Pet.Pet.Id=="snap-b").Spot,player.Position);
            GD.Print($"HIDE: Fern hides {fernWay:0.0} m away, Pip {pipWay:0.0} m");
            await Until(()=>game.Digit==5,6);Check(!drawn || hideDark.Color.A>.9f && hideNumber.Visible,"The eyes are closed");await Shot("1-count");
            Check(await Until(()=>game.Now==HideAndSeek.Phase.Seek,8),"Ready or not, here I come");
            Check(await Until(()=>game.Hiders.All(h=>h.Ready),14),"Everybody has reached the place");
            Check(game.Runners.Where(r=>r.Stage==MeadowPlay.Stage.Hidden).All(r=>!Seen(r.Pet)) && game.Found==0,"From where the player counted nobody can be seen");
            Check(HideBoardText.Contains("? Fern") && HideBoardText.Contains(':'),"The board names them: "+HideBoardText);
            // Looking out.
            var fern=team.Members.First(m=>m.Pet.Id=="snap-a");var pip=team.Members.First(m=>m.Pet.Id=="snap-b");
            Turn(fern.Body.Position);await Until(()=>hideDark.Color.A<=0,2);await Shot("2-seek");
            bool peek=await Until(()=>game.Runners.Any(r=>r.Pet==fern && r.Stage==MeadowPlay.Stage.PeekOut && r.Turn==1 && r.Time>.5f),25);Check(peek,"Fern cannot help looking out");
            if(review){var d=(fern.Body.Position-player.Position).Normalized();var back=player.Position;Stand(fern.Body.Position-d*4.4f+d.Cross(Vector3.Up)*1.3f);Turn(fern.Body.Position);cameraRig.Distance=3.2f;cameraRig.Follow(player.Position,dt,true);await Shot("3-peek");cameraRig.Distance=6.5f;Stand(back);}
            await Until(()=>game.Runners.Any(r=>r.Pet==fern && r.Stage==MeadowPlay.Stage.Hidden),8);
            // Found: walk up to it from the open side.
            async System.Threading.Tasks.Task Approach(ExpeditionCompanion who)
            {var hider=game.Hiders.First(h=>h.Pet==who);var side=(new Vector2(who.Body.Position.X,who.Body.Position.Z)-hider.Cover).Normalized();var at=new Vector2(who.Body.Position.X,who.Body.Position.Z)+side*1.9f;Stand(new(at.X,0,at.Y));Turn(who.Body.Position);await Frame();}
            await Approach(fern);Check(game.Hiders.First(h=>h.Pet==fern).Found && game.Found==1 && game.Runners.First(r=>r.Pet==fern).Stage==MeadowPlay.Stage.Found,"Found Fern");
            await Until(()=>false,.45f);cameraRig.Yaw+=.75f;cameraRig.Distance=4.2f;cameraRig.Follow(player.Position,dt,true);await Shot("4-found");
            Check(await Until(()=>fern.Play==null,6) && wild.History.Events.Any(e=>e.Source=="hide-and-seek"),"It laughs, comes along and remembers it");
            Check(HideBoardText.Contains("✓ Fern") && HideBoardText.Contains("? Pip"),"The board has a tick");
            // The player cannot find the others: Fern helps.
            Stand(new(home.X,0,home.Y));fern.Body.Position=nav.Nearest(player.Position+new Vector3(1.5f,0,0));fern.Body.ResetPhysicsInterpolation();
            Check(await Until(()=>game.Runners.Any(r=>r.Pet==fern && r.Stage==MeadowPlay.Stage.Tell && r.Time>1.6f),60) && game.Tips==1 && game.Found==1,"After a while Fern gives a friend away");cameraRig.Yaw+=.5f;cameraRig.Follow(player.Position,dt,true);await Shot("5-tell");cameraRig.Distance=6.5f;
            // The end of a round.
            await Until(()=>game.Runners.All(r=>r.Pet!=fern),6);foreach(var other in game.Hiders.Where(h=>!h.Found).Select(h=>h.Pet).ToArray()){await Until(()=>game.Runners.Any(r=>r.Pet==other && r.Stage==MeadowPlay.Stage.Hidden),8);await Approach(other);}
            Check(game.Found==3 && await Until(()=>!HidePlaying,8) && game.Result?.StartsWith("All three are found in",StringComparison.Ordinal)==true,"Result: "+game.Result);
            // Nobody comes: they win.
            Fresh();Place(home);await Until(()=>team.Members.All(m=>m.ReadyForDiscovery && !m.Busy),25);Press(Key.O);Check(HideCounting,"Another round");await Until(()=>game.Now==HideAndSeek.Phase.Seek,10);
            pip.Pet.State.Energy=90;Check(await Until(()=>!HidePlaying,HideAndSeek.SeekSeconds+40),"Time runs out");Check(game.Result?.EndsWith("hid too well!",StringComparison.Ordinal)==true && new[]{pet,wild,shy}.All(p=>p.History.Events.Any(e=>e.Source=="hid-too-well")),"They come out proud: "+game.Result);
            Check(game.Peeks>=3,$"{game.Peeks} looks out from behind the trunks");
            // Ways out.
            Fresh();Place(home);await Until(()=>team.Members.All(m=>m.ReadyForDiscovery && !m.Busy),25);Press(Key.O);await Until(()=>false,1);Press(Key.Escape);Check(!HidePlaying && !paused && team.Members.All(m=>m.Play==null),"Esc: never mind");
            await Until(()=>team.Members.All(m=>m.ReadyForDiscovery && !m.Busy),25);Press(Key.O);await Until(()=>game.Now==HideAndSeek.Phase.Seek,11);team.Command("Call",player.Position);await Frame();Check(!HidePlaying && team.Members.Any(m=>m.AnsweringCall),"The player's call ends the game and they come");
            await Until(()=>team.Members.All(m=>m.ReadyForDiscovery && !m.Busy),25);Place(home);Press(Key.O);await Until(()=>game.Now==HideAndSeek.Phase.Seek,11);team.Hold(pip);await Frame();Check(HidePlaying && game.Hiders.First(h=>h.Pet==pip).Found && pip.Held,"A Pet that is picked up has been found");pip.EndHeld(nav.Nearest(player.Position+new Vector3(1,0,0)));team.Hide.Cancel();
            Check(team.Members.All(m=>m.CancelConflicts==0 && m.PlanRefusals==0),"No action is left behind");
            GD.Print($"HIDE_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("HIDE_CHECK_FAILED: "+error);GD.Print("HIDE_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
    private int hideFrames;
}
