using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --find-reactions-check: what Pets do and feel at every kind of find, in the real meadow on an isolated save.
// --find-reactions-review (graphical) writes a picture of every gesture and the frames of a short film.
public partial class GardenGame
{
    private bool findCheckStarted;
    private void RunFindReactionCheck(){if(findCheckStarted)return;findCheckStarted=true;CheckFindReactions();}
    private async void CheckFindReactions()
    {
        try
        {
            SetPhysicsProcess(false);string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            bool review=OS.GetCmdlineUserArgs().Contains("--find-reactions-review") && DisplayServer.GetName()!="headless";
            GetWindow().Title="MoriGarden — Isolated find reactions check";
            int checks=0;const float dt=1f/60;
            void Check(bool ok,string description){if(!ok)throw new Exception(description);checks++;GD.Print("FINDS: "+description);}
            pet.GardenEggs.Clear();pet.Personality=new(){Kindness=70,Curious=50,Naive=30};
            pet.GardenEggs.Add(new(){Id="find-timid",Hatched=true,Color="Yellow",Tamagochi=new(){Name="Fern",Run=170,Personality=new(){Energetic=-90,Kindness=10},Aggressiveness=-60}});
            pet.GardenEggs.Add(new(){Id="find-grumpy",Hatched=true,Color="Black",Tamagochi=new(){Name="Pip",Run=190,Personality=new(){Kindness=-80,Energetic=40},Aggressiveness=60}});
            foreach(var p in new[]{pet}.Concat(pet.GardenEggs.Select(e=>e.Tamagochi!))){p.Run=200;p.Bond=90;p.Energy=p.Fullness=90;p.Joy=60;p.Fun=60;p.Curiosity=80;p.Initiative=500;}
            pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToList();
            SwitchZone(GardenZone.Expedition);GD.Seed(77);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var team=expeditionTeam!;var finds=team.Discoveries;finds.AutoScan=false;team.Plays=false;
            Check(team.Members.Count==3,"Three Pets went on the expedition");
            var items=finds.Perception.Interests.Where(i=>i.Definition.Id.StartsWith("windfall/") && i.Interaction==null).OrderBy(i=>i.Definition.Id,StringComparer.Ordinal).ToArray();
            Check(items.Length==7,"The meadow has its seven natural finds");
            Vector3 observer=default;
            void Frame(){team.Step(dt,observer,camera);}
            void Place(DiscoveryInterest item)
            {
                finds.CancelAll("Fixture");observer=team.Navigation.Nearest(item.GlobalPosition+Vector3.Back*3.4f);player.Position=observer;
                for(int i=0;i<3;i++)
                {
                    var m=team.Members[i];m.Pet.State.Energy=m.Pet.State.Fullness=90;
                    m.Body.Position=team.Navigation.Nearest(item.GlobalPosition+new Vector3(-2.2f+2.2f*i,0,i==1 ? 2.4f : 1.7f));m.Body.ResetPhysicsInterpolation();
                    m.SetIntent(ExpeditionIntent.Observe,m.Body.Position,300);
                }
            }
            var plan=new DiscoveryPlan(DiscoveryChoice.Approach,0,false,false);
            if(review){await ReviewFinds(items,observer,plan);GD.Print($"FIND_REACTIONS_REVIEW_OK");GetTree().Quit();return;}

            var feelings=new HashSet<TamagochiFindFeeling>();var gestures=new HashSet<TamagochiFindGesture>();var perItem=new Dictionary<string,List<string>>();int frames=0,mouthless=0,swayed=0,distant=0;var labels=new HashSet<string>();
            foreach(var item in items)
            {
                Place(item);perItem[item.Definition.Id]=new();
                foreach(var member in team.Members)
                {
                    var art=(ImportedTamagochi)member.Art;ImportedTamagochi.SetBornMouth(art,TamagochiMouth.Up);
                    int notes=finds.Notes.Count;
                    for(int i=0;i<3;i++)if(team.Members[i]!=member)team.Members[i].Body.Position=team.Navigation.Nearest(observer+new Vector3(-1.4f+1.4f*i,0,1.2f));
                    for(int i=0;i<900 && member.Busy;i++)Frame(); // a Pet that lay down gets up first
                    if(!finds.Start(member,item,plan,true))throw new Exception($"{member.Pet.State.Name} could not start at {item.Definition.Id}: {finds.WhyNot(member,item)}");
                    var session=finds.Sessions.Single(s=>s.Pet==member);TamagochiFindPlan? decided=null;bool reacted=false;var shown=new HashSet<TamagochiFindGesture>();
                    var rests=item.GetChildren().OfType<MeshInstance3D>().Select(m=>(m,m.Rotation)).ToArray();bool moved=false;
                    for(int i=0;i<60*60 && finds.HasSession(member);i++)
                    {
                        Frame();
                        if(!finds.HasSession(member))break;
                        labels.Add(DiscoveryPresentation.Label(session));
                        if(session.Find is {} now){if(decided!=null && !ReferenceEquals(decided,now))throw new Exception("The Pet changed its mind in the middle");decided=now;}
                        if(session.Phase is DiscoveryPhase.Inspect or DiscoveryPhase.React)
                        {
                            var beats=session.Phase==DiscoveryPhase.Inspect ? session.Find!.Examine : session.Find!.Verdict;
                            shown.Add(TamagochiFindPlan.At(beats,session.PhaseTime).Beat.Gesture);
                            if(!ImportedTamagochi.ShowsFind(art,session))throw new Exception($"No gesture at {item.Definition.Id} in {session.Phase}");
                            frames++;if(art.EyesSmile && !art.MouthShown)mouthless++;
                            if(session.Phase==DiscoveryPhase.Inspect && session.PhaseTime<.1f && ExpeditionCompanion.Flat(member.Body.Position,item.GlobalPosition)>item.Reach+.62f){distant++;GD.Print($"FINDS_FAR {item.Definition.Id} {ExpeditionCompanion.Flat(member.Body.Position,item.GlobalPosition):0.00} of {item.Reach}");}
                            reacted|=session.Phase==DiscoveryPhase.React;
                        }
                        foreach(var (mesh,rest) in rests)moved|=mesh.Rotation.DistanceTo(rest)>.004f;
                        if(i%240==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    }
                    if(decided==null || !reacted)throw new Exception($"{member.Pet.State.Name} never reacted to {item.Definition.Id}: {member.RouteDebug}");
                    if(!decided.Examine.Concat(decided.Verdict).All(b=>shown.Contains(b.Gesture)))throw new Exception("A planned gesture was not shown");
                    if(ImportedTamagochi.ShowsFind(art,session))throw new Exception("The gesture did not end with the visit");
                    var record=pet.Expedition.Memory(member.Pet.Id).Find(item.Definition.Id)!;
                    if(record.Visits!=1 || record.Feeling!=decided.Feeling || record.Liking!=decided.Liking)throw new Exception("The opinion was not remembered");
                    var memory=member.Pet.State.History.Events.Single(e=>e.Source==item.Definition.Id && e.Kind==TamagochiMemoryKind.IndependentStudy);
                    if(memory.Valence!=TamagochiFindReactions.Feels(decided.Feeling).Valence)throw new Exception("The memory does not match the feeling");
                    if(finds.Notes.Count==0 || !finds.Notes[^1].Text.StartsWith(member.Pet.State.Name+" · "))throw new Exception("The team panel was not told");
                    feelings.Add(decided.Feeling);gestures.UnionWith(shown);perItem[item.Definition.Id].Add($"{member.Pet.State.Name}: {decided.Feeling} ({string.Join(">",decided.Examine.Concat(decided.Verdict).Select(b=>b.Gesture))})");
                    if(moved)swayed++;
                }
                GD.Print("FINDS_AT "+item.Definition.Id+" · "+string.Join(" · ",perItem[item.Definition.Id]));
            }
            Check(true,"Every Pet walked up to every find, examined it, reacted and remembered it (21 visits)");
            Check(distant==0,"They stand close enough to touch what they examine");
            Check(feelings.Count>=5,$"The feelings differ: {string.Join(", ",feelings)}");
            Check(gestures.Count>=12,$"{gestures.Count} different gestures were seen");
            Check(perItem.Values.Count(v=>v.Select(t=>t.Split(": ")[1].Split(' ')[0]).Distinct().Count()>1)>=4,"Different Pets feel differently about the same find");
            Check(mouthless==0 && frames>3000,$"Happy eyes keep the mouth of birth ({frames} frames)");
            Check(labels.Any(l=>l.Contains("Interest in ")) && labels.All(l=>l.All(c=>c<0x400 || c>0x4ff)),"The labels tell what was learned, in English");
            teamUi.Update(team,true);Check(teamUi.NotesText.Contains(" · "),"The team panel shows the last finds");

            // Interrupted in the middle: nothing is left behind.
            var flower=items.First(i=>i.Definition.Kind==DiscoveryKind.Plant);Place(flower);var first=team.Members[0];pet.Expedition.Memory(first.Pet.Id).Objects.Clear();
            finds.Start(first,flower,plan,true);var cut=finds.Sessions.Single();for(int i=0;i<3600 && cut.Phase!=DiscoveryPhase.Inspect;i++)Frame();for(int i=0;i<40;i++)Frame();
            Check(ImportedTamagochi.ShowsFind(first.Art,cut),"A Pet is examining the flower");
            team.Hold(first);Frame();
            Check(!ImportedTamagochi.ShowsFind(first.Art,cut) && !finds.HasSession(first) && pet.Expedition.Memory(first.Pet.Id).Find(flower.Definition.Id)!.Feeling==null,"Picking it up ends the gesture and records no opinion");
            first.EndHeld(team.Navigation.Nearest(observer));

            // Saves.
            string json=JsonSerializer.Serialize(pet.Expedition);var again=JsonSerializer.Deserialize<ExpeditionProgress>(json)!;
            Check(again.Memory(team.Members[1].Pet.Id).Objects.Count(o=>o.Feeling!=null)==7,"The opinions are saved with the expedition");
            GD.Print($"FIND_REACTIONS_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("FIND_REACTIONS_CHECK_FAILED: "+error);GD.Print("FIND_REACTIONS_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }

    private async Task ReviewFinds(DiscoveryInterest[] items,Vector3 observer,DiscoveryPlan plan)
    {
        string folder=Path.GetDirectoryName(savePath)!;const float dt=1f/60;var team=expeditionTeam!;var finds=team.Discoveries;
        teamUi.Visible=false;foreach(var layer in GetChildren().OfType<CanvasLayer>())if(layer!=teamUi)layer.Visible=false;
        DiscoveryKind At(TamagochiFindGesture g)=>g switch{TamagochiFindGesture.Knock or TamagochiFindGesture.Hug=>DiscoveryKind.Stone,TamagochiFindGesture.CallInside or TamagochiFindGesture.Peek or TamagochiFindGesture.Cower or TamagochiFindGesture.Recoil=>DiscoveryKind.Shelter,
            TamagochiFindGesture.DipPaw or TamagochiFindGesture.Splash or TamagochiFindGesture.ShakeOff=>DiscoveryKind.Water,TamagochiFindGesture.Listen or TamagochiFindGesture.CoverEars or TamagochiFindGesture.Pat=>DiscoveryKind.Sound,TamagochiFindGesture.Gaze or TamagochiFindGesture.Wonder=>DiscoveryKind.Vista,_=>DiscoveryKind.Plant};
        async Task Shot(string name,bool jpg=false)
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            var image=GetViewport().GetTexture().GetImage();if(jpg)image.SaveJpg(Path.Combine(folder,name+".jpg"),.9f);else image.SavePng(Path.Combine(folder,name+".png"));
        }
        void Aim(Node3D actor,DiscoveryInterest item)
        {
            var middle=(actor.GlobalPosition+item.GlobalPosition)*.5f;var along=(item.GlobalPosition-actor.GlobalPosition) with{Y=0};along=along.Normalized();
            var side=along.Cross(Vector3.Up);player.Position=middle+side*30;
            camera.GlobalPosition=middle+side*1.75f+along*.55f+Vector3.Up*.75f;camera.LookAt(middle+Vector3.Up*.28f);
        }
        var owner=new object();var me=team.Members[0];
        foreach(var g in Enum.GetValues<TamagochiFindGesture>())
        {
            var item=items.First(i=>i.Definition.Kind==At(g));var from=team.Navigation.Nearest(item.GlobalPosition+new Vector3(-item.Reach,0,.1f));
            foreach(var other in team.Members)if(other!=me)other.Body.Position=team.Navigation.Nearest(item.GlobalPosition+new Vector3(12,0,12));
            me.Body.Position=from;var to=item.GlobalPosition-from;me.Body.Rotation=new(0,Mathf.Atan2(to.X,to.Z),0);me.Body.ResetPhysicsInterpolation();Aim(me.Body,item);
            float at=g switch{TamagochiFindGesture.Sneeze=>.86f,TamagochiFindGesture.Recoil=>.25f,TamagochiFindGesture.Poke=>.62f,TamagochiFindGesture.Twirl=>.75f,TamagochiFindGesture.Cower=>1f,TamagochiFindGesture.Queasy=>1.5f,TamagochiFindGesture.CallInside=>.55f,_=>.95f};
            for(float t=0;t<=at;t+=dt){ImportedTamagochi.FindPose(me.Art,owner,g,t,2.6f);if(((int)(t*60))%4==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
            await Shot($"gesture-{g}");
        }
        ImportedTamagochi.EndFindPose(me.Art,owner);
        foreach(var plant in finds.Perception.Interests.Where(i=>i.Definition.Kind==DiscoveryKind.Plant && i.Interaction==null).Take(6).ToArray())
            foreach(var g in new[]{TamagochiFindGesture.Sniff,TamagochiFindGesture.Queasy})
            {
                var from=plant.GlobalPosition+new Vector3(-plant.Reach,0,.1f);from.Y=team.Navigation.Nearest(from).Y;me.Body.Position=from;var to=plant.GlobalPosition-from;me.Body.Rotation=new(0,Mathf.Atan2(to.X,to.Z),0);me.Body.ResetPhysicsInterpolation();
                float seen=camera.Fov;Aim(me.Body,plant);camera.Fov=40;
                for(float t=0;t<=.9f;t+=dt){if(g==TamagochiFindGesture.Sniff)plant.DrawTo(me.Body.Position,dt);ImportedTamagochi.FindHeight(me.Art,plant.LookPoint.Y-me.Art.GlobalPosition.Y);ImportedTamagochi.FindPose(me.Art,owner,g,t,2.6f);if(((int)(t*60))%4==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
                await Shot($"plant-{plant.Definition.Id.Split('/')[^1]}-{g}",true);camera.Fov=seen;ImportedTamagochi.EndFindPose(me.Art,owner);
            }
        if(OS.GetCmdlineUserArgs().Contains("--find-plants-only"))return;
        // The film: one after the other at the flower, as the game plays it.
        var flower=items.First(i=>i.Definition.Kind==DiscoveryKind.Plant);int frame=0;
        foreach(var member in team.Members)
        {
            finds.CancelAll("Film");foreach(var other in team.Members){other.Pet.State.Energy=90;other.Body.Position=team.Navigation.Nearest(flower.GlobalPosition+new Vector3(other==member ? -1.3f : 9,0,other==member ? .4f : 9));other.Body.ResetPhysicsInterpolation();other.SetIntent(ExpeditionIntent.Observe,other.Body.Position,300);}
            for(int i=0;i<900 && member.Busy;i++)team.Step(dt,member.Body.Position+Vector3.Back*3,camera);
            if(!finds.Start(member,flower,plan,true))throw new Exception(finds.WhyNot(member,flower));var session=finds.Sessions.Single(s=>s.Pet==member);var stand=member.Body.Position+Vector3.Back*3;
            for(int i=0;i<2400 && finds.HasSession(member);i++)
            {
                team.Step(dt,stand,camera);Aim(member.Body,flower);
                if(session.Phase>=DiscoveryPhase.Travel && i%4==0)await Shot($"film-{frame++:0000}",true);
            }
            GD.Print($"FILM {member.Pet.State.Name} {session.Find?.Feeling} until {frame}");
        }
    }
}
