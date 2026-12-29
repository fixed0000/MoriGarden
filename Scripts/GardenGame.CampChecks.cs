using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --camp-check: the camps with one, two and three Pets of different age, character and skill: gathering, places, what
// they choose, food, petting, the journal, the way on, and the save. --camp-review: pictures of every camp (graphical).
// --camp-film: a short film of one evening, picture by picture.
public partial class GardenGame
{
    private bool campCheckStarted;
    private void RunCampCheck(){if(campCheckStarted)return;campCheckStarted=true;CheckCamp();}
    private void CampPets(int count)
    {
        pet.GardenEggs.Clear();pet.Name="Mori";pet.Personality=new(){Energetic=10,Kindness=60,Chatty=40};pet.Bond=80;
        // A quick grown-up of the water, a lively child that can sing and dance, and a shy one that does not trust anybody.
        pet.GardenEggs.Add(new(){Id="camp-lively",Hatched=true,Color="Yellow",Tamagochi=new(){Name="Pip",Personality=new(){Energetic=90,Chatty=70,Naive=60,Curious=40}}});
        pet.GardenEggs.Add(new(){Id="camp-shy",Hatched=true,Color="Blue",Tamagochi=new(){Name="Fern",Personality=new(){Energetic=-70,Solitude=90,Curious=70,Chatty=-60}}});
        foreach(var p in new[]{pet}.Concat(pet.GardenEggs.Select(e=>e.Tamagochi!))){p.Run=300;p.Energy=78;p.Fullness=70;p.Joy=60;p.Fun=50;p.Bond=Math.Max(p.Bond,40);p.Initiative=300;}
        var pip=pet.GardenEggs[0].Tamagochi!;pip.Skills[TamagochiCreativeSkills.Singing.LessonId]=3;pip.Skills[TamagochiCreativeSkills.Dancing.LessonId]=2;pip.Bond=55;
        pet.BagFruit=9;pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).Take(count).ToList();pet.Expedition.BeachTeamIds=pet.Expedition.LastTeamIds.ToList();
        foreach(var a in new[]{"main","camp-lively"})foreach(var b in new[]{"camp-lively","camp-shy"})if(a!=b && pet.SocialLink(a,b) is {} link){link.Met=true;link.SetScoreFrom(a,30);link.SetScoreFrom(b,30);}
    }
    private async Task CampGo(CampSite site,int count)
    {
        CampPets(count);
        if(site.Area==WorldCatalog.Cove)SwitchZone(GardenZone.CoastalCove,restoring:true);else{travel.ExpeditionArea=site.Area;SwitchZone(GardenZone.Expedition,restoring:true);}
        for(int i=0;i<3;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
    }
    private async void CheckCamp()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            bool review=OS.GetCmdlineUserArgs().Contains("--camp-review") && DisplayServer.GetName()!="headless",film=OS.GetCmdlineUserArgs().Contains("--camp-film");
            GetWindow().Title="MoriGarden — Isolated camp check";int checks=0;const float dt=1f/60;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("CAMP: "+description);}
            async Task Steps(float seconds,Func<bool>? until=null)
            {
                for(int i=0;i<seconds*60 && until?.Invoke()!=true;i++)
                {
                    UpdatePetSession(dt);if(Camping)CampHeroPose(dt);else{if(film)MovePlayer(dt,Vector3.Zero);UpdatePickupPose(dt);}UpdateOffering(dt);expeditionTeam?.Step(dt,player.Position,camera);sharedSessions?.Tick();time+=dt;messageTime-=dt;AdvanceGathering();AdvanceCamp(dt);
                    if(i%(film ? 2 : review ? 4 : 240)==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
            }
            async Task Turned(Func<bool> until){await Steps(40,until);}
            async Task Shot(string name)
            {
                if(!review)return;
                fpsLabel?.Hide();for(int i=0;i<4;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,name+".jpg"),.92f);
            }
            void Clock(float at){pet.GardenSeconds=at;gardenSky.Advance(at,true);}
            string only=OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--camp-only="))?[12..] ?? OS.GetEnvironment("MORI_CAMP");
            int number=0;
            foreach(var site in CampSites.All.Where(s=>string.IsNullOrEmpty(only) || s.Id.EndsWith(only)))
            {
                int count=int.TryParse(OS.GetCmdlineUserArgs().FirstOrDefault(a=>a.StartsWith("--camp-count="))?[13..],out int asked) ? asked : only is {Length:>0} ? 3 : 1+number%3;number++;await CampGo(site,count);GD.Seed((ulong)(40+number));var team=expeditionTeam!;var nav=team.Navigation;
                Check(team.Members.Count==count,$"{site.Title}: {count} in the team");
                var fire=team.Discoveries.Fires.Single(f=>f.Interest.Definition.Id==site.Id);player.Position=nav.Nearest(fire.GlobalPosition+new Basis(Vector3.Up,site.Yaw)*new Vector3(.3f,0,2.1f));player.Rotation=new(0,1,0);team.Reposition(player.Position);
                await Steps(1);var stood=player.Position;
                Check(NearbyCamp()==site && ContextActions().Contains("R: Make camp"),"The camp is offered: "+ContextActions());
                // One of them is still far away: the camp waits for it.
                var far=team.Members[^1];if(count>1){far.Body.Position=nav.Nearest(stood+new Vector3(8,0,3));far.Body.ResetPhysicsInterpolation();}
                MakeCamp(site);Check(count==1 || GatheringTeam && !Camping,"Nobody is left out: "+(GatheringTeam ? "waiting for "+far.Pet.State.Name : "everybody is here"));
                await Turned(()=>Camping && campTurn<0);
                Check(Camping && fire.Lit && campStage!.Lens.Current && campStage.Tents==2 && !gardenHudRoot.Visible && CampBusy,$"The camp stands with {campStage?.Tents} tents, a fire and its own view");
                Check(FlatDistance(player.Position,campStage!.Seat)<.01f && FlatDistance(player.Position,fire.GlobalPosition) is >1.2f and <2.6f && playerArt.Position.Y<-.1f,$"The hero sits {FlatDistance(player.Position,fire.GlobalPosition):0.0} m from the fire, {-playerArt.Position.Y:0.00} m lower");
                var feet=new[]{avatarWalk!.FootPosition(false),avatarWalk.FootPosition(true)};float ground=nav.Height(feet[0].X,feet[0].Z);
                Check(feet.All(f=>f.Y-ground is >-.02f and <.24f),$"The feet stand on the ground: {feet[0].Y-ground:0.00} and {feet[1].Y-ground:0.00} m");
                if(film)
                {
                    // One evening for the film: the day, the dusk, the fire at night, food, petting, and the way on.
                    var first=team.Members[0];first.Pet.State.Fullness=30;Clock(60);await Steps(16);
                    campUi!.Choose(0);CampKey(Key.H);await Steps(30,()=>offerTime>0);await Steps(14,()=>heldFruit==null && campCall==null && eatTime<=0);await Steps(3);
                    for(int s=0;s<60;s++){Clock(Mathf.Lerp(240,355,s/59f));await Steps(.1f);}
                    await Steps(12);campUi.Choose(0);CampKey(Key.F);await Steps(20,()=>pettedTamagochi!=null);await Steps(8,()=>pettedTamagochi==null);await Steps(12);
                    CampKey(Key.R);await Turned(()=>!Camping && campTurn<0);await Steps(3);
                    Check(!Camping,"The film is taken");GD.Print("CAMP_CHECK_OK: "+checks+" checks");GetTree().Quit();return;
                }
                if(review){Clock(60);await Steps(14);await Shot(site.Id.Replace('/','-')+"-day");Clock(355);await Steps(12);await Shot(site.Id.Replace('/','-')+"-night");}
                // An evening: what they do, and that nobody runs on the spot or stands inside something.
                foreach(var m in team.Members){m.Pet.State.Energy=78;m.Pet.State.Fun=50;}
                var kinds=team.Members.ToDictionary(m=>m,_=>new Dictionary<CampActivity,float>());var still=team.Members.ToDictionary(m=>m,_=>0f);float worst=0;var place=team.Members.ToDictionary(m=>m,m=>m.Body.Position);
                Clock(60);
                for(int s=0;s<(review ? 60 : 210);s++)
                {
                    if(s==105)Clock(355);
                    await Steps(1);
                    foreach(var m in team.Members)
                    {
                        if(camp!.Of(m) is {There:true} act)kinds[m][act.What]=kinds[m].GetValueOrDefault(act.What)+1;else if(m.Sleeping)kinds[m][CampActivity.Sleep]=kinds[m].GetValueOrDefault(CampActivity.Sleep)+1;else if(team.Discoveries.Sessions.Any(x=>x.Pet==m))kinds[m][CampActivity.Fireside]=kinds[m].GetValueOrDefault(CampActivity.Fireside)+1;
                        bool stuck=!m.AtGoal && m.Intent!=ExpeditionIntent.Observe && ExpeditionCompanion.Flat(place[m],m.Body.Position)<.03f && (m.MotionForCheck.GroundSpeed>.2f || m.NavigationFailure>2);still[m]=stuck ? still[m]+1 : 0;if(still[m] is 3 or 10)GD.Print($"CAMP_STILL {s} s {m.Pet.State.Name} {m.Intent} {camp!.Of(m)?.What} {m.BusyWith} energy {m.Pet.State.Energy:0} fail {m.NavigationFailure:0.0} at {m.Body.Position} {m.RouteDebug}");worst=Mathf.Max(worst,still[m]);place[m]=m.Body.Position;
                        if(!m.Body.Position.IsFinite() || ExpeditionCompanion.Flat(m.Body.Position,fire.GlobalPosition)>7.5f)throw new Exception($"{m.Pet.State.Name} left the camp: {m.Body.Position}");
                    }
                    if(review && s%12==6)await Shot(site.Id.Replace('/','-')+$"-life-{s:00}");
                }
                foreach(var (m,did) in kinds)GD.Print($"CAMP_LIFE {site.Id} {m.Pet.State.Name}: "+string.Join(", ",did.OrderByDescending(d=>d.Value).Select(d=>$"{d.Key} {d.Value:0} s")));
                Check(kinds.All(k=>k.Value.Count>=(review ? 1 : 2)) && kinds.SelectMany(k=>k.Value.Keys).Distinct().Count()>=(review ? 1 : Math.Min(4,count+2)),"Everybody finds several things to do: "+string.Join(" | ",kinds.Select(k=>k.Key.Pet.State.Name+" "+k.Value.Count)));
                Check(worst<4,$"Nobody runs on the spot ({worst:0} s at most), given up {camp!.GaveUp}");
                // Care: the chosen one comes, is fed, is petted.
                var mine=team.Members[0];if(mine.Sleeping)mine.Cancel(TamagochiActionOutcome.Interrupted,"check");mine.Pet.State.Energy=80;mine.Pet.State.Fullness=30;float hunger=mine.Pet.State.Fullness,bond=mine.Pet.State.BondWith();int fruit=pet.BagFruit;
                campUi.Choose(0);CampKey(Key.H);Check(campCall!=null || heldFruit!=null,$"{mine.Pet.State.Name} is called to eat: {campUi.Line} {toast.Text}");
                await Steps(45,()=>offerTime>0);if(review)await Shot(site.Id.Replace('/','-')+"-feed");
                await Steps(45,()=>heldFruit==null && campCall==null && eatTime<=0);
                Check(mine.Pet.State.Fullness>hunger+8 && pet.BagFruit==fruit-1,$"It ate from the hand: {hunger:0} -> {mine.Pet.State.Fullness:0}, {pet.BagFruit} fruit left ({toast.Text})");
                await Steps(3);campUi.Choose(0);CampKey(Key.F);await Steps(40,()=>pettedTamagochi!=null);Check(pettedTamagochi==mine.Layer,$"It comes to be petted ({toast.Text})");
                await Steps(.6f);if(review)await Shot(site.Id.Replace('/','-')+"-pet");await Steps(12,()=>pettedTamagochi==null);
                Check(mine.Pet.State.BondWith()>bond,$"The bond with {GameContext.ActiveCharacter} grew: {bond:0.0} -> {mine.Pet.State.BondWith():0.0}");
                CampKey(Key.N);Check(JournalOpen,"The journal opens in the camp");journal.Close();
                // The sleeping one is left alone.
                var sleepy=team.Members[^1];sleepy.Cancel(TamagochiActionOutcome.Interrupted,"check");sleepy.Pet.State.Energy=12;camp.Begin(sleepy,CampActivity.Sleep);await Steps(40,()=>sleepy.Sleeping);
                Check(sleepy.Sleeping,sleepy.Pet.State.Name+" sleeps on its mat");if(review)await Shot(site.Id.Replace('/','-')+"-sleep");
                campUi.Choose(count-1);CampKey(Key.F);Check(sleepy.Sleeping && campCall==null && toast.Text.Contains("Let it rest"),"It is not woken: "+toast.Text);
                float rest=sleepy.Pet.State.Energy;await Steps(10);Check(sleepy.Pet.State.Energy>rest,$"It recovers: {rest:0.0} -> {sleepy.Pet.State.Energy:0.0}");
                // The save in the middle of the camp, and the game opened again.
                CaptureGardenState();var party=pet.Expedition.Party!;var where=team.Members.ToDictionary(m=>m.Pet.Id,m=>m.Body.Position);float seconds=camp.Seconds;int bag=pet.BagFruit;
                Check(party.Camp==site.Id && party.Members.Count==count && new Vector3(party.X,party.Y,party.Z).DistanceTo(campFrom)<.01f,"The camp and everybody's place are in the save");
                string file=Path.Combine(directory,"journey.json");SaveStore.Save(file,pet);var energy=team.Members.ToDictionary(m=>m.Pet.Id,m=>m.Pet.State.Energy);
                var again=SaveStore.Load(file,out string warning);Check(warning.Length==0 && again.Expedition.Party?.Camp==site.Id,"The save reads back");
                SwitchZone(GardenZone.Garden,restoring:true);Check(!Camping && camera.Current,"Leaving the place takes the camp away");
                pet=again;RestoreJourney();await Steps(.1f);team=expeditionTeam!;
                Check(Camping && camp!.Site==site && team.Members.Count==count && campStage!.Lens.Current,"The game goes on in the same camp");
                Check(camp.Seconds>=seconds && pet.BagFruit==bag && team.Members.All(m=>Mathf.Abs(m.Pet.State.Energy-energy[m.Pet.Id])<1.5f),"Time, bag and needs are the same");
                Check(team.Members.All(m=>ExpeditionCompanion.Flat(m.Body.Position,where[m.Pet.Id])<1.6f),"Everybody is where it was: "+string.Join(", ",team.Members.Select(m=>$"{ExpeditionCompanion.Flat(m.Body.Position,where[m.Pet.Id]):0.0} m")));
                await Steps(5);var back=campFrom;CampKey(Key.R);await Turned(()=>!Camping && campTurn<0);
                Check(camera.Current && player.Position.DistanceTo(back)<.05f && back.DistanceTo(stood)<.35f && playerArt.Position==Vector3.Zero && expeditionTeam!.Camp==null,"The walk goes on from the same place");
                // The player walks on: the whole group comes along.
                nav=team.Navigation;var road=Enumerable.Range(0,16).Select(i=>nav.Path(player.Position,nav.Nearest(player.Position+new Vector3(Mathf.Sin(i*.3927f),0,Mathf.Cos(i*.3927f))*15))).Where(p=>p.Length>0).OrderByDescending(p=>FlatDistance(p[^1],player.Position)).First();
                foreach(var m in team.Members)m.Pet.State.Energy=80;
                foreach(var next in road)for(int i=0;i<900 && FlatDistance(player.Position,next)>.05f;i++){player.Position=player.Position.MoveToward(next,1.3f*dt);await Steps(dt);}
                await Steps(40,()=>team.Members.All(m=>ExpeditionCompanion.Flat(m.Body.Position,player.Position)<9));
                Check(FlatDistance(player.Position,back)>6 && team.Members.All(m=>ExpeditionCompanion.Flat(m.Body.Position,player.Position)<(m.Play!=null ? 11.5f : 9.5f)),$"The group comes along, {FlatDistance(player.Position,back):0} m from the camp: "+string.Join(", ",team.Members.Select(m=>$"{m.Pet.State.Name} {ExpeditionCompanion.Flat(m.Body.Position,player.Position):0.0} m {m.Intent}{(FlatDistance(m.Body.Position,player.Position)>9 ? $" {m.BusyWith} rest {m.Pet.State.RestCycle.Phase} rising {m.Layer.Autonomy.Rising.Active} touch {m.Layer.Autonomy.Touch.Active} pause {ImportedTamagochi.Pausing(m.Art)} sleep {m.Layer.Asleep} symptom {m.Layer.Autonomy.Symptom.Active} listens {m.Layer.Autonomy.SongListener.Listening} watches {m.Layer.Autonomy.DrawingWatcher.Watching} {m.Layer.Autonomy.DanceWatcher.Watching} thinks {m.Pet.State.Deliberation?.State} {m.Follow.Stage} energy {m.Pet.State.Energy:0} speed {m.MotionForCheck.GroundSpeed:0.0} {m.RouteDebug} pace {TamagochiWalkingPace.Evaluate(m.Pet.State.Run,m.Pet.State.RunAbility,true):0.0}" : "")}")));
            }
            GD.Print($"CAMP_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("CAMP_CHECK_FAILED: "+error);GD.Print("CAMP_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
