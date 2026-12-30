using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// Footprints of everybody who walks over the sand of Coastal Cove.
public partial class GardenGame
{
    private readonly Dictionary<ulong,SandPrints.Trail> sandTrails=new();
    private void MarkSand()
    {
        if(zone!=GardenZone.CoastalCove){if(sandTrails.Count>0)sandTrails.Clear();return;}
        void Follow(Node3D body,Node3D art,bool walks)
        {
            if(!sandTrails.TryGetValue(body.GetInstanceId(),out var trail))sandTrails[body.GetInstanceId()]=trail=new();
            var at=body.GlobalPosition;trail.Follow(at,body.Rotation.Y,art.Scale.X,walks && at.Y<CoastalCove.Height(at.X,at.Z)+.12f);
        }
        if(expeditionTeam!=null)foreach(var m in expeditionTeam.Members)Follow(m.Body,m.Art,!m.Held && !m.InFlight && !m.Bathing);
        if(friend.Visible && !carrying)Follow(friend,friendArt,true);
    }

    // --sand-check: the waves, tag with them and the prints; --sand-review also takes pictures.
    private bool sandCheckStarted;
    private void RunSandCheck(){if(sandCheckStarted)return;sandCheckStarted=true;CheckSand();}
    private async void CheckSand()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);bool drawn=DisplayServer.GetName()!="headless",review=drawn && OS.GetCmdlineUserArgs().Contains("--sand-review");
            GetWindow().Title="MoriGarden — Isolated sand check";int checks=0;const float dt=1f/60;
            void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("SAND: "+text);}
            async System.Threading.Tasks.Task Frames(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            // The rule of the waves.
            float highest=-9,lowest=9,jump=0;
            foreach(float z in new[]{-15f,-6f,0f,7f,16f})
            {
                float last=BeachWaves.Front(z,0);
                for(float t=0;t<BeachWaves.Period*12;t+=.02f){float f=BeachWaves.Front(z,t);highest=Mathf.Max(highest,f);lowest=Mathf.Min(lowest,f);jump=Mathf.Max(jump,Mathf.Abs(f-last));last=f;}
            }
            Check(highest<=BeachWaves.Farthest+.001f && highest>1.2f && Mathf.IsEqualApprox(lowest,BeachWaves.Low) && jump<.06f,$"The waves run up to {highest:0.00} m, slide back and never jump ({jump:0.000})");

            PetState Make(string name,int energetic,int swim)=>new(){Name=name,Personality=new(){Energetic=energetic},Swim=swim};
            string Id(PetState state,Func<float,bool> wanted){for(int i=0;;i++)if(wanted(MeadowRain.Liking("sand-"+state.Name+i,state)))return "sand-"+state.Name+i;}
            var lover=Make("Fern",40,500);var hater=Make("Pip",-20,0);string loverId=Id(lover,l=>l>.45f),haterId=Id(hater,l=>l<-.5f);
            pet.GardenEggs.Clear();pet.GardenEggs.Add(new(){Id=loverId,Hatched=true,Color="Yellow",Tamagochi=lover});pet.GardenEggs.Add(new(){Id=haterId,Hatched=true,Color="Blue",Tamagochi=hater});
            void Fresh(){foreach(var p in new[]{pet,lover,hater}){p.Run=400;p.Bond=90;p.Energy=p.Fullness=90;p.Joy=p.Fun=45;p.Curiosity=60;p.Initiative=500;}}
            Fresh();pet.Expedition.BeachTeamIds=new(){"main",loverId,haterId};SwitchZone(GardenZone.CoastalCove);GD.Seed(4);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var team=expeditionTeam!;var play=team.Waves;team.Discoveries.AutoScan=false;team.Birds.Enabled=team.Sand.Enabled=false;var fern=team.Members[1];var pip=team.Members[2];
            var waves=world.GetNode<BeachWaves>("BeachWaves");waves.SetProcess(false); // the check moves them with its own steps
            float home=CoastalCove.Shore(3)+3.4f;player.Position=new(home,CoastalCove.Height(home,3)+.03f,3);
            foreach(var m in team.Members)m.Body.Position=team.Navigation.Nearest(player.Position+new Vector3(-.8f,0,-1+m.Body.GetIndex()%3));
            async System.Threading.Tasks.Task<bool> Until(Func<bool> done,float seconds)
            {
                for(int i=0;i<seconds*60;i++)
                {
                    BeachWaves.Advance(dt);if(drawn)waves._Process(0);team.Step(dt,player.Position,camera);MarkSand();if(done())return true;
                    if(i%(drawn ? review ? 1 : 3 : 90)==0)await Frames(1);
                }
                return false;
            }
            async System.Threading.Tasks.Task Shot(string name,Vector3 from,Vector3 to)
            {
                if(!review)return;camera.GlobalPosition=from;camera.LookAt(to);await Frames(2);camera.GlobalPosition=from;camera.LookAt(to);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,name+".jpg"),.92f);
            }
            if(review)foreach(var layer in GetChildren().OfType<CanvasLayer>())layer.Visible=false;

            Check(BeachWavePlay.Wish(loverId,lover)>.4f && BeachWavePlay.Wish(haterId,hater)==0,"Fern would like to play with the waves, Pip would not");
            Check(await Until(()=>play.Runners.Any(r=>r.Pet==fern),420),"Fern begins by itself");float glad=lover.Fun;
            float nearest=9,farthest=0;bool wet=false;int seen=0;
            async System.Threading.Tasks.Task<bool> Game(ExpeditionCompanion who,float seconds)
            {
                var stages=new HashSet<MeadowPlay.Stage>();
                bool over=await Until(()=>
                {
                    var r=play.Runners.FirstOrDefault(r=>r.Pet==who);if(r==null)return true;stages.Add(r.Stage);
                    float inland=who.Body.Position.X-CoastalCove.Shore(who.Body.Position.Z);
                    if(r.Stage is MeadowPlay.Stage.Creep or MeadowPlay.Stage.Run){nearest=Math.Min(nearest,inland);farthest=Math.Max(farthest,inland);}
                    if(CoastalCove.Water.Depth(new(who.Body.Position.X,who.Body.Position.Z))>.015f)wet=true;return false;
                },seconds);
                seen=stages.Count;return over && stages.Contains(MeadowPlay.Stage.Creep) && stages.Contains(MeadowPlay.Stage.Run);
            }
            if(review){await Until(()=>play.Runners.Any(r=>r.Pet==fern && r.Stage==MeadowPlay.Stage.Creep && r.Time>1.6f),40);var p=fern.Body.Position;await Shot("sand-creep",p+new Vector3(2.3f,1.25f,1.9f),p+new Vector3(-.5f,.1f,0));
                await Until(()=>play.Runners.Any(r=>r.Pet==fern && r.Stage==MeadowPlay.Stage.Run && r.Time>.45f),40);p=fern.Body.Position;await Shot("sand-run",p+new Vector3(2.3f,1.25f,1.9f),p+new Vector3(-.5f,.1f,0));}
            Check(await Game(fern,90) && lover.History.Events.Any(e=>e.Source=="wave-tag") && play.Escapes+play.Caught>=2,$"It runs after the water and away from it: {play.Escapes} escapes, caught {play.Caught}");
            Check(nearest<1.1f && farthest>nearest+.7f && !wet,$"It goes as far as {nearest:0.0} m from the sea, runs up to {farthest:0.0} m and stays out of the deep");
            Check(lover.Fun>glad+2 && ExpeditionJournal.Ways(lover.History).Contains("Runs from the waves"),$"It was fun ({glad:0} -> {lover.Fun:0}), and the journal knows it: {string.Join(", ",ExpeditionJournal.Ways(lover.History))}");
            Fresh();var mori=team.Members[0];await Until(()=>play.Send(mori),25);bool friendJoins=await Until(()=>play.Send(fern),25);
            Check(friendJoins && play.Runners.Count==2 && Mathf.Abs(play.Runners[0].Spot.Z-play.Runners[1].Spot.Z)>.7f,"Two play side by side, not on the same spot");
            await Until(()=>play.Runners.Any(r=>r.Stage==MeadowPlay.Stage.Creep),40);player.Position=team.Navigation.Nearest(player.Position+new Vector3(16,0,0))+Vector3.Up*.03f;
            Check(await Until(()=>play.Runners.Count==0,14) && fern.Play==null && mori.Play==null,"When the player goes on they leave the waves");
            Fresh();int visits=play.Visits;player.Position=new(home,CoastalCove.Height(home,3)+.03f,3);await Until(()=>false,30);
            Check(!play.Runners.Any(r=>r.Pet==pip) && !hater.History.Events.Any(e=>e.Source=="wave-tag"),"Pip never goes by itself");
            if(drawn)
            {
                await Until(()=>false,2);await Frames(8);Check(SandPrints.Live>12,$"Everybody leaves prints in the sand: {SandPrints.Live}");
                Check(SandPrints.Washed>0,$"The waves take those they reach: {SandPrints.Washed}");
                float d=CoastalCove.Shore(9)+2.2f;for(int i=0;i<14;i++)SandPrints.Press(new(d+(i%2)*.24f+.05f*i,0,8+i*.42f),.1f,.115f,.25f);
                await Until(()=>false,.5f);await Frames(8);await Shot("sand-prints",new(d+3.6f,2.4f,13.4f),new(d-1.2f,.1f,8.8f));
            }
            // ---- Building in the sand ----
            var sand=team.Sand;play.Enabled=false;play.End();float Inland(Vector3 at)=>at.X-CoastalCove.Shore(at.Z);
            int fits=0,near=0;for(int i=0;i<200;i++){float w=SandBuilding.Inland("sand-who"+i,lover);if(w is >=1.05f and <=2.5f)fits++;if(w<BeachWaves.Farthest)near++;}
            Check(fits==200 && near is >20 and <180,$"Some build within reach of the waves ({near} of 200), others higher up");
            // Everybody in turn: what it makes stands where its character wants it.
            var made=new List<SandBuilding.Work>();
            foreach(var m in team.Members)
            {
                Fresh();player.Position=new(home,CoastalCove.Height(home,3)+.03f,3);team.Command("Call",player.Position);int before=sand.Built;
                bool sent=await Until(()=>sand.Send(m),40);
                if(review && m==fern){await Until(()=>sand.Works.Any(w=>w.Builder==m.Pet.Id && w.Built>.55f),30);var p=fern.Body.Position;await Shot("sand-build",p+new Vector3(.25f,.75f,1.5f),p+new Vector3(-.35f,.12f,0));}
                bool done=await Until(()=>sand.Built>before || sent && m.Play==null,45);var work=sand.Works.LastOrDefault(w=>w.Builder==m.Pet.Id);
                if(work!=null)made.Add(work);
                Check(sent && done && (sand.Built>before && work!=null && Mathf.Abs(Inland(work.At)-SandBuilding.Inland(m.Pet.Id,m.Pet.State))<.25f && work.Kind==SandBuilding.Taste(m.Pet.Id) || sand.Mourners>0 || sand.Washed>0),
                    $"{m.Pet.State.Name} (sent {sent}, built {sand.Built}, washed {sand.Washed}, at work {m.Play}): {(work==null ? "nothing there" : $"{work.Kind} {Inland(work.At):0.0} m from the sea, built {work.Built:0.0}")}");
            }
            Check(sand.Built>=2 && made.Count>=2,$"{sand.Built} are finished");
            await Until(()=>false,1);{var c=made[0].At;await Shot("sand-works",c+new Vector3(1.0f,.62f,1.15f),c+new Vector3(0,.10f,0));}
            // One right at the edge: the waves take it, and its builder sees that.
            var low=made.OrderBy(w=>Inland(w.At)).First();low.At=low.At with{X=CoastalCove.Shore(low.At.Z)+.55f};low.Left=1;low.Finished=true;low.Mourned=false;
            var high=made.OrderByDescending(w=>Inland(w.At)).First();high.At=high.At with{X=CoastalCove.Shore(high.At.Z)+BeachWaves.Farthest+.4f};high.Left=1;int gone=sand.Washed;
            var owner=team.Members.First(m=>m.Pet.Id==low.Builder);team.Command("Follow",player.Position);
            bool washed=await Until(()=>sand.Washed>gone && !sand.Works.Contains(low),BeachWaves.Period*8);
            Check(washed && sand.Works.Contains(high) && high.Left==1,$"The sea takes the one at the edge, the other one stays; {sand.Mourners} saw it");
            Check(team.Members.Any(m=>m.Pet.State.History.Events.Any(e=>e.Source=="sand-built")) && ExpeditionJournal.Ways(team.Members.First(m=>m.Pet.State.History.Events.Any(e=>e.Source=="sand-built")).Pet.State.History,20).Contains("Builds in the sand"),"The journal knows who builds");
            sand.End();Check(sand.Works.Count==0 && team.Members.All(m=>m.Play==null),"Nothing is left over");

            // ---- Gulls ----
            Fresh();play.Enabled=false;player.Position=new(home,CoastalCove.Height(home,3)+.03f,3);team.Command("Call",player.Position);await Until(()=>team.Members.All(m=>ExpeditionCompanion.Flat(m.Body.Position,player.Position)<3.5f),20);
            var gulls=team.Birds;bool landed=false;for(int i=0;i<30 && !landed;i++){landed=gulls.Land();if(!landed)await Until(()=>false,1);}
            Check(landed && gulls.Flock.Count is >=3 and <=5,$"Gulls come down on the sand: {gulls.Flock.Count}");
            Check(await Until(()=>gulls.Flock.All(b=>b.Mood==MeadowBirds.Mood.Ground),6) && gulls.Flock.All(b=>b.At.X-CoastalCove.Shore(b.At.Z)>BeachWaves.Farthest && Mathf.Abs(b.At.Y-CoastalCove.Height(b.At.X,b.At.Z))<.08f),"They stand on dry sand, out of reach of the waves");
            await Until(()=>false,2.5f);await Shot("sand-gulls",gulls.Spot+new Vector3(2.1f,1.0f,1.7f),gulls.Spot+Vector3.Up*.1f);
            await Until(()=>fern.Play!=null || gulls.Join(fern,true) || !gulls.Sitting,12);bool rushed=await Until(()=>gulls.Startled>0,25);
            Check(rushed && await Until(()=>gulls.Flock.Count==0,10),"A Pet runs at them and they fly away");play.Enabled=true;

            // ---- The shining sea ----
            Fresh();void Hour(double seconds){pet.GardenSeconds=seconds;gardenSky.Advance(seconds,true);}
            Hour(60);Check(BeachWaves.Glow==0,"By day the foam is white");Hour(355);Check(BeachWaves.Glow==1,"At night it shines");
            player.Position=new(home,CoastalCove.Height(home,3)+.03f,3);team.Command("Call",player.Position);
            bool all=await Until(()=>play.Wonders>=3 && play.Runners.All(r=>r.Stage is not (MeadowPlay.Stage.LookUp or MeadowPlay.Stage.Smell or MeadowPlay.Stage.Watch)),110);
            Check(all && hater.History.Events.Any(e=>e.Source=="sea-glow") && lover.History.Events.Any(e=>e.Source=="sea-glow"),"Everybody stops once before it, also Pip");
            if(review){float at=CoastalCove.Shore(5);await Shot("sand-night",new(at+4.2f,1.5f,7.5f),new(at-1.6f,.1f,1.5f));}
            SwitchZone(GardenZone.Lobby);await Frames(2);MarkSand();Check(sandTrails.Count==0 && !SandPrints.Press(Vector3.Zero,0,.1f,.2f),"Nothing of it remains elsewhere");
            GD.Print($"SAND_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("SAND_CHECK_FAILED: "+error);GD.Print("SAND_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
