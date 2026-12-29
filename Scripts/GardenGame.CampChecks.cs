using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --camp-check: the camps with one, two and three Pets of different age, character and skill: gathering, the stage, the
// evening's script, food, petting, the deeds together and their limit, the night, the journal, the way on, and the save. --camp-review: pictures of every camp (graphical).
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
                    UpdatePetSession(dt);if(Camping)CampHeroPose(dt);else{if(film)MovePlayer(dt,Vector3.Zero);UpdatePickupPose(dt);}UpdateOffering(dt);expeditionTeam?.Step(dt,player.Position,camera);sharedSessions?.Tick();time+=dt;messageTime-=dt;AdvanceGathering();AdvanceCamp(dt);if(Camping && i%4==0)gardenSky.Advance(camp!.Clock,true);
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
                await Turned(()=>Camping && campTurn<0);string tag=site.Id.Replace('/','-');
                var home=team.Members.ToDictionary(m=>m.Pet.Id,m=>camp!.HomeOf(m).At);
                Check(Camping && camp!.Fire.Lit && campStage!.Lens.Current && campStage.Tents==2 && !gardenHudRoot.Visible && CampBusy && FlatDistance(campStage.Position,stood)>500,$"The camp is a scene of its own with {campStage?.Tents} tents, a fire and its own view");
                Check(FlatDistance(player.Position,campStage!.Seat)<.01f && playerArt.Position.Y<-.1f,$"The hero sits {-playerArt.Position.Y:0.00} m lower on the stone");
                var feet=new[]{avatarWalk!.FootPosition(false),avatarWalk.FootPosition(true)};float ground=CampStage.Away.Y;
                Check(feet.All(f=>f.Y-ground is >-.02f and <.24f),$"The feet stand on the ground: {feet[0].Y-ground:0.00} and {feet[1].Y-ground:0.00} m");
                async Task Together(Key key,string name)
                {
                    int left=camp!.Left,written=camp.Written;CampKey(key);await Turned(()=>camp.Deed!=null && campTurn<0);
                    Check(camp.Deed!=null && camp.Left==left-1,$"{name}: together at the fire, {camp.Left} deeds left");
                    await Steps(camp.DeedLength*.45f);if(review)await Shot(tag+"-"+name);
                    await Steps(40,()=>camp.Deed==null && campTurn<0);Check(camp.Deed==null && camp.Written==written+1,"Afterwards the next hours are written anew");
                }
                async Task Care(Key key,string name)
                {
                    var mine=team.Members[0];mine.Pet.State.Fullness=30;mine.Pet.State.Energy=80;float hunger=30,bond=mine.Pet.State.BondWith();int fruit=pet.BagFruit,left=camp!.Left;
                    campUi.Choose(0);CampKey(key);Check(campCall!=null,$"{mine.Pet.State.Name} is called: {campUi.Line} {toast.Text}");
                    if(key==Key.H)
                    {
                        await Steps(45,()=>offerTime>0);if(offerTime<=0)GD.Print($"CAMP_FEED held {heldFruit!=null} guest {campGuest?.Pet.State.Name} call {campCall?.Pet.Pet.State.Name} there {camp.Of(mine).GuestThere} at {mine.Body.Position-CampStage.Away} receives {mine.Layer.CanReceive} hand {mine.Layer.Handoff!=null} rising {mine.Layer.Autonomy.Rising.Active} touch {mine.Layer.Autonomy.Touch.Active} distress {mine.Layer.Distress.Busy} reserved {mine.Layer.Reserved} nap {mine.Layer.Autonomy.IslandNap.IsNapping} swims {mine.Layer.Motion.IsSwimmingAt(mine.Body)} away {FlatDistance(mine.Body.Position,player.Position):0.00} turned {campFacing:0.00} act {mine.Pet.State.CanAct} asleep {mine.Layer.Asleep} picking {pickingItem} release {releasePose} petted {pettedTamagochi!=null} time {eatTime} {thinkTime}");if(review)await Shot(tag+"-feed");await Steps(45,()=>campGuest==null && campCall==null);
                        Check(mine.Pet.State.Fullness>hunger+8 && pet.BagFruit==fruit-1 && heldFruit==null,$"It ate from the hand: {hunger:0} -> {mine.Pet.State.Fullness:0}, {pet.BagFruit} fruit left ({toast.Text})");
                    }
                    else
                    {
                        await Steps(45,()=>pettedTamagochi!=null);Check(pettedTamagochi==mine.Layer,$"It comes to be petted ({toast.Text})");await Steps(.8f);if(review)await Shot(tag+"-cuddle");
                        await Steps(20,()=>campGuest==null && campCall==null);Check(mine.Pet.State.BondWith()>bond,$"The bond with {GameContext.ActiveCharacter} grew: {bond:0.0} -> {mine.Pet.State.BondWith():0.0}");
                    }
                    Check(camp.Left==left-1 && campGuest==null,$"{name} is one deed, {camp.Left} left");
                }
                if(film)
                {
                    await Steps(15);await Care(Key.H,"Food");await Steps(5);await Together(Key.P,"game");await Steps(7);await Together(Key.G,"song");await Steps(5);await Together(Key.W,"fetch");await Steps(4);await Together(Key.C,"cook");await Care(Key.F,"Cuddling");await Together(Key.T,"story");await Steps(5);await Together(Key.L,"sky");await Steps(8);
                    CampKey(Key.B);await Steps(40,()=>!Camping && campTurn<0);await Steps(3);Check(!Camping,"The film is taken");GD.Print("CAMP_CHECK_OK: "+checks+" checks");GetTree().Quit();return;
                }
                if(!review)
                {
                    // Only a look: away again at once, and the walk stands where it stood.
                    CampKey(Key.R);await Turned(()=>!Camping && campTurn<0);
                    Check(camera.Current && player.Position.DistanceTo(stood)<.35f && playerArt.Position==Vector3.Zero && team.Camp==null && team.Members.All(m=>m.Body.Position.DistanceTo(home[m.Pet.Id])<.6f),"Leaving at once: the hero and everybody else stand where they stood");
                    await Steps(1);MakeCamp(site);await Steps(60,()=>Camping && campTurn<0);Check(Camping && camp!.Left==CampScript.Deeds,"The camp can be made again");
                }
                // The evening as it is written: everybody has something to do, nobody the place of another.
                foreach(var m in team.Members){m.Pet.State.Energy=78;m.Pet.State.Fun=50;m.Pet.State.Fullness=70;}
                camp!.Write();
                foreach(var round in camp.Script)GD.Print("CAMP_ROUND "+string.Join(" | ",round.Select(b=>$"{b.Key}: {b.Value.What} at {b.Value.Place.Spot}{b.Value.Place.Index}{(b.Value.Peer is {} p ? " with "+p : "")}")));
                Check(camp.Script.Count==CampScript.Rounds && camp.Script.All(r=>r.Count==count && r.Values.All(a=>r.Values.Where(b=>b!=a).All(b=>a.Place.To(b.Place)>=.45f))),"Everybody has something to do in every round and a place of its own");
                var kinds=team.Members.ToDictionary(m=>m,_=>new HashSet<CampActivity>());float nearest=9,hot=9;var fastest=team.Members.ToDictionary(m=>m,_=>0f);var last=team.Members.ToDictionary(m=>m,m=>m.Body.Position);var still=team.Members.ToDictionary(m=>m,_=>0f);float worst=0;int first=camp.Written;
                for(int s=0;s<(review ? 60 : 125)*4;s++)
                {
                    await Steps(.25f);
                    foreach(var m in team.Members)
                    {
                        var a=camp.Of(m);if(a.There && a.Beat is {} beat)kinds[m].Add(beat.What);
                        float moved=FlatDistance(m.Body.Position,last[m]);last[m]=m.Body.Position;if(!a.There)fastest[m]=Mathf.Max(fastest[m],moved/.25f/CampScript.Pace(m.Pet.State,true,0));
                        still[m]=!a.There && a.Beat?.Peer==null && moved<.01f ? still[m]+.25f : 0;worst=Mathf.Max(worst,still[m]);if(still[m] is 3)GD.Print($"CAMP_STILL {m.Pet.State.Name} {a.Beat} at {m.Body.Position-CampStage.Away} asleep {m.Layer.Asleep}");
                        hot=Mathf.Min(hot,FlatDistance(m.Body.Position,camp.Fire.GlobalPosition));foreach(var other in team.Members)if(other!=m && FlatDistance(m.Body.Position,other.Body.Position)<Mathf.Min(nearest,.30f))GD.Print($"CAMP_NEAR {FlatDistance(m.Body.Position,other.Body.Position):0.00} {m.Pet.State.Name} {a.Beat?.What} {a.There} and {other.Pet.State.Name} {camp.Of(other).Beat?.What} {camp.Of(other).There}");foreach(var other in team.Members)if(other!=m)nearest=Mathf.Min(nearest,FlatDistance(m.Body.Position,other.Body.Position));
                        if(!m.Body.Position.IsFinite() || FlatDistance(m.Body.Position,CampStage.Away)>4)throw new Exception($"{m.Pet.State.Name} left the stage: {m.Body.Position-CampStage.Away}");
                    }
                    if(review && s%40==20)await Shot(tag+$"-life-{s/4:00}");
                }
                foreach(var (m,did) in kinds)GD.Print($"CAMP_LIFE {site.Id} {m.Pet.State.Name}: "+string.Join(", ",did)+$" fastest {fastest[m]:0.00} of its pace");
                Check(kinds.SelectMany(k=>k.Value).Distinct().Count()>=(review ? 1 : Math.Min(4,count+1)),"They find different things to do: "+string.Join(" | ",kinds.Select(k=>k.Key.Pet.State.Name+" "+k.Value.Count)));
                Check(review || camp.Repeats>=1 && camp.Written==first,$"Left alone the evening begins again ({camp.Repeats} times) and nothing new is thought up");
                Check(fastest.Values.All(v=>v<1.08f) && worst<4,$"Nobody walks faster than its legs or stands on the spot ({fastest.Values.Max():0.00} of the pace, {worst:0.0} s)");
                Check(hot>.55f && nearest>.24f,$"Nobody walks through the fire ({hot:0.00} m) or through another ({nearest:0.00} m)");
                float early=team.Members.Average(m=>camp.Sleepy(m));double noon=camp.Clock;
                await Care(Key.H,"Food");CampKey(Key.N);Check(JournalOpen,"The journal opens in the camp");journal.Close();
                await Together(Key.P,"game");
                // Supplies: the pot needs water, wood and fruit; what is brought is really there afterwards.
                var had=camp.Stock;await Together(Key.W,"fetch");Check(camp.Stock.Wood+camp.Stock.Water>had.Wood+had.Water,$"Wood and water: {had} -> {camp.Stock}");
                int before=pet.BagFruit;await Together(Key.O,"forage");Check(pet.BagFruit>before && pet.BagFruit<=before+2*count,$"Food for the bag: {before} -> {pet.BagFruit}");
                foreach(var m in team.Members)m.Pet.State.Fullness=40;var pot=camp.Stock;before=pet.BagFruit;await Together(Key.C,"cook");
                Check(pet.BagFruit==before-CampStock.Meal && camp.Stock.Water==pot.Water-1 && team.Members.All(m=>m.Pet.State.Fullness>60),$"A meal for everybody from {CampStock.Meal} fruit and water: fullness 40 -> "+string.Join(", ",team.Members.Select(m=>$"{m.Pet.State.Fullness:0}")));
                pet.BagFruit=1;CampKey(Key.C);await Steps(1.2f);Check(camp.Deed==null && toast.Text.Contains("fruit"),"Without fruit nothing is cooked: "+toast.Text);pet.BagFruit=before;
                // The save in the middle of the evening, and the game opened again.
                CaptureGardenState();var party=pet.Expedition.Party!;int bag=pet.BagFruit,used=camp.Used;float seconds=camp.Seconds;
                Check(party.Camp==site.Id && party.CampDeeds==used && party.CampWood==camp.Stock.Wood && party.CampWater==camp.Stock.Water && party.Members.Count==count && new Vector3(party.X,party.Y,party.Z).DistanceTo(campFrom)<.01f && party.Members.All(m=>new Vector3(m.X,m.Y,m.Z).DistanceTo(campFrom)<20),"The camp, the deeds and everybody's place on the way are in the save");
                string file=Path.Combine(directory,"journey.json");SaveStore.Save(file,pet);var energy=team.Members.ToDictionary(m=>m.Pet.Id,m=>m.Pet.State.Energy);
                var again=SaveStore.Load(file,out string warning);Check(warning.Length==0 && again.Expedition.Party?.Camp==site.Id,"The save reads back");
                SwitchZone(GardenZone.Garden,restoring:true);Check(!Camping && camera.Current && playerArt.Visible,"Leaving the place takes the camp away");
                pet=again;RestoreJourney();await Steps(.1f);team=expeditionTeam!;
                Check(Camping && camp!.Site==site && camp.Used==used && team.Members.Count==count && campStage!.Lens.Current,"The game goes on in the same camp with the same deeds left");
                Check(camp.Seconds>=seconds && pet.BagFruit==bag && team.Members.All(m=>Mathf.Abs(m.Pet.State.Energy-energy[m.Pet.Id])<1.5f),"Time, bag and needs are the same");
                if(review){await Together(Key.L,"sky");await Shot(tag+"-evening");}await Care(Key.F,"Cuddling");if(!review)await Together(Key.G,"song");await Together(Key.T,"story");
                // The last deed is done.
                gardenSky.Advance(camp.Clock,true);float late=team.Members.Average(m=>camp.Sleepy(m));await Steps(review ? 14 : 20);
                Check(camp.Left==0 && late>early+.4f && camp.Clock>noon && GardenDayCycle.Evaluate(camp.Clock).NightIntensity>.5f,$"After {CampScript.Deeds} deeds it is night and everybody is sleepy: {early:0.00} -> {late:0.00}");
                Check(camp.Script.SelectMany(r=>r.Values).Count(b=>b.What is CampActivity.Sleep or CampActivity.Doze or CampActivity.Rest)*2>=camp.Script.Sum(r=>r.Count),"Most of them doze, rest or sleep: "+string.Join(", ",camp.Script.SelectMany(r=>r.Values).Select(b=>b.What)));
                if(review)await Shot(tag+"-late");
                CampKey(Key.T);await Steps(1.2f);Check(camp.Deed==null && toast.Text.Contains("sleep"),"No story any more: "+toast.Text);CampKey(Key.R);await Steps(1.2f);Check(Camping,"Nobody walks on that tired: "+toast.Text);
                foreach(var m in team.Members)m.Pet.State.Energy=22;var back=campFrom;double evening=camp.Clock;CampKey(Key.B);await Turned(()=>camp.Asleep && campTurn<0);await Steps(3);
                Check(team.Members.All(m=>m.Layer.Asleep) && !playerArt.Visible,"Everybody sleeps on its mat, the hero in the tent");if(review)await Shot(tag+"-sleep");
                await Turned(()=>!Camping && campTurn<0);
                Check(!Camping && playerArt.Visible && pet.GardenSeconds>evening && !(GardenDayCycle.Evaluate(pet.GardenSeconds).NightIntensity>.5f),$"It is morning ({GardenDayCycle.GetCyclePosition(pet.GardenSeconds):0} s of the day)");
                Check(team.Members.All(m=>m.Pet.State.Energy>60 && !m.Layer.Asleep),"Everybody has slept well: "+string.Join(", ",team.Members.Select(m=>$"{m.Pet.State.Name} 22 -> {m.Pet.State.Energy:0}")));
                Check(camera.Current && player.Position.DistanceTo(back)<.05f && playerArt.Position==Vector3.Zero && team.Camp==null,"The walk goes on from the same place");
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
