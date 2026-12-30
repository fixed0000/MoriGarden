using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --campfire-check: the camps have room, the player lights a fire with E, the Pets come and sit down around it, tell about
// their finds, sing and rest, and leave when it has burnt down. --campfire-review takes pictures.
public partial class GardenGame
{
    private bool campfireStarted;
    private void RunCampfireCheck(){if(campfireStarted)return;campfireStarted=true;CheckCampfire();}
    private async void CheckCampfire()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            bool review=OS.GetCmdlineUserArgs().Contains("--campfire-review") && DisplayServer.GetName()!="headless";
            GetWindow().Title="MoriGarden — Isolated campfire check";int checks=0;const float dt=1f/60;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("CAMPFIRE: "+description);}
            pet.GardenEggs.Clear();
            pet.GardenEggs.Add(new(){Id="camp-a",Hatched=true,Color="Yellow",Tamagochi=new(){Name="Fern",Personality=new(){Energetic=-40,Chatty=60}}});
            pet.GardenEggs.Add(new(){Id="camp-b",Hatched=true,Color="Blue",Tamagochi=new(){Name="Pip",Personality=new(){Curious=60}}});
            foreach(var p in new[]{pet}.Concat(pet.GardenEggs.Select(e=>e.Tamagochi!))){p.Run=400;p.Swim=300;p.Bond=90;p.Energy=70;p.Fullness=95;p.Joy=p.Fun=40;p.Curiosity=80;p.Initiative=500;}
            var pip=pet.GardenEggs[1].Tamagochi!;pip.Skills[TamagochiCreativeSkills.Singing.LessonId]=3;
            pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToList();
            void Knows(string who,string id,TamagochiFindFeeling feeling,float liking)=>pet.Expedition.Memory(who).Complete(new(id,MeadowDiscoveries.Find(id)!.Kind,new(0,0,0),10,1,DiscoveryReaction.Inspect),pet,1,new TamagochiFindPlan(feeling,liking,Array.Empty<TamagochiFindBeat>(),Array.Empty<TamagochiFindBeat>()));
            var tales=MeadowDiscoveries.All.Where(f=>f.Model is "sunflowers" or "old-well" or "giant-snail-shell").ToArray();
            Knows("camp-a",tales[0].Id,TamagochiFindFeeling.Loves,.9f);Knows("camp-b",tales[0].Id,TamagochiFindFeeling.Dislikes,-.6f);Knows("camp-a",tales[1].Id,TamagochiFindFeeling.Amazed,.6f);Knows("camp-b",tales[2].Id,TamagochiFindFeeling.Likes,.4f);
            SwitchZone(GardenZone.Expedition);GD.Seed(5);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var team=expeditionTeam!;var nav=team.Navigation;var finds=team.Discoveries;var gate=nav.Nearest(new(0,0,23));
            Check(finds.Fires.Length==CampSites.In(WorldCatalog.Meadow).Count() && finds.Fires.All(f=>!f.Lit && !f.Interest.Available),"Every camp of the meadow is there, no fire is burning");
            var failed=new System.Collections.Generic.HashSet<string>();int spares=0;
            foreach(var f in finds.Fires)
            {
                var at=f.GlobalPosition;var way=nav.Path(gate,nav.Nearest(at+new Vector3(-.5f,0,.95f)));float slope=0;var flat=new Vector2(at.X,at.Z);
                for(int i=0;i<16;i++){float a=i*Mathf.Tau/16;slope=Mathf.Max(slope,Mathf.Abs(WindfallMeadow.Height(at.X+Mathf.Sin(a)*1.7f,at.Z+Mathf.Cos(a)*1.7f)-at.Y));}
                int free=Enumerable.Range(0,24).Count(i=>nav.Safe(new(at.X+Mathf.Sin(i*.2618f)*Campfire.Circle,nav.Height(at.X+Mathf.Sin(i*.2618f)*Campfire.Circle,at.Z+Mathf.Cos(i*.2618f)*Campfire.Circle)+.02f,at.Z+Mathf.Cos(i*.2618f)*Campfire.Circle)));
                float tree=WindfallMeadow.Trees.Min(t=>t.At.DistanceTo(flat)),find=MeadowDiscoveries.All.Min(d=>MeadowDiscoveries.Spot(d).DistanceTo(flat)),bush=BerryBush.Places.Min(b=>b.At.DistanceTo(flat)),trail=WindfallMeadow.RouteDistance(flat);
                GD.Print($"CAMP {f.Title} {at} slope {slope:0.00} free {free}/24 tree {tree:0.0} find {find:0.0} bush {bush:0.0} trail {trail:0.0} way {way.Length}");
                if(way.Length==0 || way.Any(p=>!nav.Safe(p)) || slope>.35f || free<14 || tree<2.4f || find<4 || bush<4 || trail<2.2f || nav.Water.Depth(flat)>.01f)failed.Add(f.Title);
                if(failed.Contains(f.Title))
                    foreach(var spare in from x in Enumerable.Range(-6,13) from z in Enumerable.Range(-6,13) let p=flat+new Vector2(x,z)*1.5f where WindfallMeadow.RouteDistance(p) is >2.6f and <8 && WindfallMeadow.Trees.Min(t=>t.At.DistanceTo(p))>3 &&
                        MeadowDiscoveries.All.Min(d=>MeadowDiscoveries.Spot(d).DistanceTo(p))>5 && BerryBush.Places.Min(b=>b.At.DistanceTo(p))>5 && nav.Water.Depth(p)<=0 && Enumerable.Range(0,12).All(i=>Mathf.Abs(WindfallMeadow.Height(p.X+Mathf.Sin(i*.52f)*1.7f,p.Y+Mathf.Cos(i*.52f)*1.7f)-WindfallMeadow.Height(p.X,p.Y))<.2f) orderby p.DistanceTo(flat) select p)
                    {GD.Print("CAMP_SPARE "+f.Title+" "+spare);if(++spares%4==0)break;}
            }
            if(failed.Count>0)throw new Exception("No good place: "+string.Join(", ",failed));
            Check(true,"Every camp stands on flat free ground and can be reached safely");
            int shots=0;
            async System.Threading.Tasks.Task Shot(string name,Vector3 at,Vector3 from)
            {
                if(!review)return;
                for(int i=0;i<3;i++){camera.GlobalPosition=at+from;camera.LookAt(at+Vector3.Up*.38f);await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,name+".jpg"),.92f);
            }
            if(review)
            {
                teamUi.Visible=false;foreach(var layer in GetChildren().OfType<CanvasLayer>())layer.Visible=false;
                foreach(var f in finds.Fires){player.Position=nav.Nearest(f.GlobalPosition+new Vector3(-4,0,14));for(int i=0;i<8;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await Shot("camp-"+f.Interest.Definition.Id.Replace('/','-'),f.GlobalPosition,new(-1.6f,2.0f,4.0f));}
            }
            var fire=finds.Fires[0];var spot=fire.GlobalPosition;
            player.Position=spot+(nav.Nearest(spot+new Vector3(.2f,0,1.3f))-spot).Normalized()*1.3f;player.Position=new(player.Position.X,nav.Height(player.Position.X,player.Position.Z),player.Position.Z);
            for(int i=0;i<3;i++){var m=team.Members[i];m.Body.Position=nav.Nearest(spot+new Vector3(-3.5f+i*3.4f,0,4.5f));m.Body.ResetPhysicsInterpolation();m.SetIntent(ExpeditionIntent.Observe,m.Body.Position,.5f);m.Pet.State.Energy=i==2 ? 34 : 70;}
            string hint=ContextActions();Check(hint.Contains("E: Light the campfire"),"E is offered at the camp: "+hint);
            Interact();Check(fire.Lit && fire.Interest.Available && !ContextActions().Contains("campfire"),"E lights the fire");
            var observer=nav.Nearest(spot+new Vector3(2.6f,0,2.4f));player.Position=observer;for(int i=0;i<90;i++)UpdatePickupPose(dt);
            float energy=team.Members[2].Pet.State.Energy,fun=team.Members[0].Pet.State.Fun;int most=0,together=0;float near=9,far=0;var heads=new System.Collections.Generic.HashSet<string>();
            int step=0;
            for(;step<60*200 && (fire.Lit || fire.Seated>0);step++)
            {
                team.Step(dt,observer,camera);most=Math.Max(most,fire.Seated);if(fire.Seated>=2)together++;
                if(fire.Seated>0)heads.Add(fire.Headline);
                foreach(var s in finds.Sessions.Where(s=>s.Item==fire.Interest && s.Phase==DiscoveryPhase.Inspect && s.PhaseTime>2)){float d=ExpeditionCompanion.Flat(s.Pet.Body.Position,spot);near=Mathf.Min(near,d);far=Mathf.Max(far,d);}
                if(step%300==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                if(review && fire.Seated>=2 && step%150==0 && shots<26)await Shot($"sit-{shots++:00}",spot,(shots%3) switch{0=>new(-1.5f,1.25f,2.6f),1=>new(-1.9f,.75f,.9f),_=>new(.3f,.9f,-2.3f)});
            }
            foreach(string h in heads)GD.Print("CAMP_HEADLINE "+h);foreach(var n in finds.Notes)GD.Print("CAMP_NOTE "+n.Text);
            Check(most==3 && together>60*20,$"All three sat down, {together/60} s together");
            Check(near>.75f && far<1.9f,$"They sit around the fire, {near:0.00}–{far:0.00} m from it");
            Check(fire.Stories>=1 && fire.Songs>=1,$"{fire.Stories} stories and {fire.Songs} songs");
            Check(finds.Notes.Any(n=>n.Text.Contains(" told about the ") || n.Text.Contains("Rested by the fire")),"The team panel tells about the evening");
            Check(team.Members.All(m=>!m.Pet.State.RestCycle.Active || m.RestingHere || m.Sleeping) && team.Members[2].Pet.State.Energy>energy-2 && team.Members[0].Pet.State.Fun>fun-6,$"They rested: energy {energy:0} -> {team.Members[2].Pet.State.Energy:0}, fun {fun:0} -> {team.Members[0].Pet.State.Fun:0}, and nobody keeps resting");
            Check(!fire.Lit && !fire.Interest.Available && fire.Seated==0,"The fire has burnt down and everybody got up");
            Check(team.Members.All(m=>pet.Expedition.Memory(m.Pet.Id).Find("camp/gate")==null),"A camp takes no room in the memory of finds");
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            Check(team.Members.All(m=>m.Body.FindChild("StoryBubble",true,false)==null && ImportedTamagochi.MouthOpening(m.Art)==0),"No bubble and no open mouth is left");
            // Taken away in the middle of it.
            fire.Light(); // They may be having a nap of their own first; the fire burns long enough.
            for(int i=0;i<60*160 && fire.Seated<2;i++){team.Step(dt,observer,camera);if(i%300==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            Check(fire.Seated>=2,$"The fire can be lit again, {fire.Seated} sit there: "+string.Join(" | ",team.Members.Select(m=>$"{m.Pet.State.Name} {m.Intent} {ExpeditionCompanion.Flat(m.Body.Position,spot):0.0} m, tired {fire.Tired(m.Pet.Id)}, rest {m.RestingHere}, ready {m.ReadyForDiscovery}, energy {m.Pet.State.Energy:0}, {finds.Sessions.FirstOrDefault(s=>s.Pet==m)?.Phase} {finds.Sessions.FirstOrDefault(s=>s.Pet==m)?.Item.Definition.Id}")));
            team.Command("Call",observer);for(int i=0;i<12;i++)team.Step(dt,observer,camera); // at once: whoever stands beside the player already may lie down again later
            Check(fire.Seated==0 && team.Members.All(m=>!m.Pet.State.RestCycle.Active),"A call gets them up at once: "+string.Join(" | ",team.Members.Select(m=>$"{m.Pet.State.Name} {m.BusyWith} {m.Pet.State.RestCycle.Active} {m.AnsweringCall} responds {m.Pet.State.RespondsToCall} E{m.Pet.State.Energy:0} J{m.Pet.State.Joy:0} rest {m.Pet.State.RestCycle.PhaseSeconds:0.0} bond {m.Pet.State.Bond} at {ExpeditionCompanion.Flat(m.Body.Position,observer):0.0} m"))+" seated "+fire.Seated);
            GD.Print($"CAMPFIRE_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("CAMPFIRE_CHECK_FAILED: "+error);GD.Print("CAMPFIRE_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
