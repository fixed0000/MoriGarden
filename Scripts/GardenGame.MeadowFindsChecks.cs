using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --meadow-finds-check: every find of the meadow has its model, stands on free ground, can be reached from the gate and
// is examined by a Pet. --meadow-finds-review (graphical) takes a picture of each.
public partial class GardenGame
{
    private bool meadowFindsStarted;
    private void RunMeadowFindsCheck(){if(meadowFindsStarted)return;meadowFindsStarted=true;CheckMeadowFinds();}
    private async void CheckMeadowFinds()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            bool review=OS.GetCmdlineUserArgs().Contains("--meadow-finds-review") && DisplayServer.GetName()!="headless";
            GetWindow().Title="MoriGarden — Isolated finds check";int checks=0;const float dt=1f/60;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("MEADOW_FINDS: "+description);}
            pet.GardenEggs.Clear();
            pet.GardenEggs.Add(new(){Id="finds-a",Hatched=true,Color="Yellow",Tamagochi=new(){Name="Fern",Personality=new(){Energetic=-40,Kindness=40}}});
            pet.GardenEggs.Add(new(){Id="finds-b",Hatched=true,Color="Blue",Tamagochi=new(){Name="Pip",Personality=new(){Curious=60}}});
            foreach(var p in new[]{pet}.Concat(pet.GardenEggs.Select(e=>e.Tamagochi!))){p.Run=400;p.Swim=300;p.Bond=90;p.Energy=p.Fullness=95;p.Joy=p.Fun=60;p.Curiosity=80;p.Initiative=500;}
            pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToList();
            SwitchZone(GardenZone.Expedition);GD.Seed(5);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var team=expeditionTeam!;var nav=team.Navigation;var finds=team.Discoveries;finds.AutoScan=false;team.Plays=false;
            var items=MeadowDiscoveries.All.Select(f=>(Find:f,Item:finds.Perception.Interests.Single(i=>i.Definition.Id==f.Id))).ToArray();
            Check(items.Length==23 && items.Select(i=>i.Find.Title).Distinct().Count()==23 && items.All(i=>i.Find.Note.Length>10 && MeadowFindArt.Has(i.Find.Model)),"23 finds, each with a model, a name and a line for the journal");
            Check(items.All(a=>items.All(b=>a==b || ExpeditionCompanion.Flat(a.Item.GlobalPosition,b.Item.GlobalPosition)>4.5f)),"They are spread over the meadow");
            var gate=nav.Nearest(new(0,0,23));
            foreach(var (find,item) in items)
            {
                var at=item.GlobalPosition;var way=nav.Path(gate,at);float end=way.Length==0 ? 99 : ExpeditionCompanion.Flat(way[^1],at);
                // The bank with the bottle and the hills lie behind the river: a swimmer, the bridge or the long way leads there.
                bool beyond=way.Length==0 && nav.Path(nav.Nearest(new(60,0,12)),at) is {Length:>0} east && ExpeditionCompanion.Flat(east[^1],at)<3;
                if(end>=3 && !beyond)throw new Exception($"No way to {find.Id} at {at}: ends {end:0.0} m away");
                if(way.Any(p=>!nav.Safe(p)))throw new Exception($"The way to {find.Id} leads through something at {way.First(p=>!nav.Safe(p))}");
                if(find.Kind!=DiscoveryKind.Water && nav.Water.Depth(new(at.X,at.Z))>.02f)throw new Exception($"{find.Id} stands in the water");
            }
            Check(true,"A way leads to every one of them");
            if(review)
            {
                teamUi.Visible=false;foreach(var layer in GetChildren().OfType<CanvasLayer>())layer.Visible=false;
                foreach(var (find,item) in items)
                {
                    var at=item.GlobalPosition;float size=Mathf.Max(.75f,find.Look*1.4f);player.Position=nav.Nearest(at+new Vector3(-4,0,14));
                    for(int i=0;i<3;i++){var m=team.Members[i];m.Body.Position=nav.Nearest(at+new Vector3(i==0 ? -item.Reach-.1f : 9+i,0,i==0 ? .25f : 9));m.Body.ResetPhysicsInterpolation();var to=at-m.Body.Position;m.Body.Rotation=new(0,Mathf.Atan2(to.X,to.Z),0);m.SetIntent(ExpeditionIntent.Observe,m.Body.Position,60);}
                    for(int i=0;i<12;i++)
                    {
                        camera.GlobalPosition=at+new Vector3(-.6f,.75f,1.5f)*size*1.25f+Vector3.Up*.25f;camera.LookAt(at+new Vector3(-.12f,find.Look*.62f,0));
                        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    }
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,"find-"+find.Model+".jpg"),.92f);
                }
                GD.Print("MEADOW_FINDS_REVIEW_OK");GetTree().Quit();return;
            }
            var plan=new DiscoveryPlan(DiscoveryChoice.Approach,0,false,false);var feelings=new HashSet<TamagochiFindFeeling>();int turn=0;
            foreach(var (find,item) in items)
            {
                finds.CancelAll("Fixture");var at=item.GlobalPosition;var observer=nav.Nearest(at+new Vector3(-1,0,3.6f));player.Position=observer;
                var member=team.Members[turn++%3];
                for(int i=0;i<3;i++)
                {
                    var m=team.Members[i];m.Pet.State.Energy=m.Pet.State.Fullness=95;
                    m.Body.Position=nav.Nearest(m==member ? at+new Vector3(-1.2f,0,2.3f) : observer+new Vector3(i*.9f-1,0,1.2f));m.Body.ResetPhysicsInterpolation();m.SetIntent(ExpeditionIntent.Observe,m.Body.Position,300);
                }
                for(int i=0;i<900 && member.Busy;i++)team.Step(dt,observer,camera);
                if(!finds.Start(member,item,plan,true))throw new Exception($"{find.Id}: {finds.WhyNot(member,item)}");
                var session=finds.Sessions.Single(s=>s.Pet==member);float stood=99;
                for(int i=0;i<60*50 && finds.HasSession(member);i++)
                {
                    team.Step(dt,observer,camera);if(session.Phase==DiscoveryPhase.Inspect)stood=Mathf.Min(stood,ExpeditionCompanion.Flat(member.Body.Position,at));
                    if(i%400==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                var record=pet.Expedition.Memory(member.Pet.Id).Find(find.Id);
                if(record?.Feeling is not {} feeling)throw new Exception($"{member.Pet.State.Name} formed no opinion of {find.Id}: {session.Phase} {member.RouteDebug}");
                if(stood>item.Reach+.65f)throw new Exception($"{find.Id} was examined from {stood:0.00} m");
                feelings.Add(feeling);GD.Print($"MEADOW_FIND {find.Id} {member.Pet.State.Name} {feeling} from {stood:0.00} m");
            }
            Check(true,"A Pet walked up to every find and made up its mind");
            Check(feelings.Count>=4,"Their feelings differ: "+string.Join(", ",feelings));
            GD.Print($"MEADOW_FINDS_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("MEADOW_FINDS_CHECK_FAILED: "+error);GD.Print("MEADOW_FINDS_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
