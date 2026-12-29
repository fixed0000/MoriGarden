using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Godot;

namespace Mori;

// --evolution-check: G.9A in the living garden. Five children with different practice grow up in real cocoons, live as adults,
// take the Chaos form on the editor's request and go on living; every body, eye and collision is that of its stage.
public partial class GardenGame
{
    private bool evolutionCheckStarted;
    private void RunEvolutionCheck(){if(evolutionCheckStarted)return;evolutionCheckStarted=true;CheckEvolution();}
    private async void CheckEvolution()
    {
        try
        {
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);bool pictures=DisplayServer.GetName()!="headless";
            int checks=0;void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("EVOLUTION: "+text);}
            async System.Threading.Tasks.Task Steps(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            async System.Threading.Tasks.Task Until(Func<bool> done){for(int i=0;i<300 && !done();i++){AdvanceGardenAges(1/60f);AdvanceMoriLife(1/60f);await Steps(1);}await Steps(2);} // a check mode has no garden clock of its own
            var plan=new[]{("fern","Fern","Green","Swim",70f),("pip","Pip","Pink","Fly",-60f),("reed","Reed","Blue","Run",0f),("lily","Lily","White","Power",45f),("grim","Grim","Purple","Normal",-90f)};
            pet.GardenEggs.Clear();
            foreach(var (id,name,color,type,value) in plan)
            {
                var s=PetState.NewEgg(new Random(name.Length+name[0]));s.Hatch();s.GardenEggs.Clear();s.Name=name;s.Energy=s.Fullness=s.Joy=92;s.AlignmentValue=value;s.Run=400;
                foreach(string a in TamagochiStatistics.Names)s.Stat(a).Level=3;if(type!="Normal")s.Stat(type).Level=14;
                pet.GardenEggs.Add(new GardenEggState{Id=id,Color=color,Hatched=true,Tamagochi=s,X=15+Array.FindIndex(plan,p=>p.Item1==id)*1.3f,Z=14});
            }
            SwitchZone(GardenZone.Lobby);SwitchZone(GardenZone.Garden);await Steps(4);friend.Visible=false;player.Position=new(17.6f,.02f,20);
            GardenEgg Node(string id)=>GardenResidents.Single(e=>e.Data.Id==id);PetState State(string id)=>Node(id).Tamagochi!;
            float Tall(string id)=>((CapsuleShape3D)TamagochiBody.Collider(Node(id))!.Shape).Height;
            float Size(string id)=>Node(id).Art.Scale.Y;
            // The eyes the simulation uses are the eyes on the picture (a standing model without a pose).
            void Eyes(string stage)
            {
                foreach(var (id,_,_,_,_) in plan)
                {
                    var actor=new Node3D{Position=new(0,40,0)};world.AddChild(actor);var art=(ImportedTamagochi)GardenEgg.BuildTamagochiArt(actor,State(id),"Default");
                    float gap=Mathf.Abs(art.VisualEyes.Y-40-art.SimulationEyeHeight);actor.QueueFree();
                    if(gap>.012f)throw new Exception($"{stage} {id}: the eyes for sight are {gap:0.000} m away from the painted ones");
                }
                Check(true,stage+": sight begins at the painted eyes");
            }
            Check(plan.All(p=>State(p.Item1).Stage=="Child" && TamagochiBody.Collider(Node(p.Item1))?.Shape is SphereShape3D && Mathf.IsEqualApprox(Size(p.Item1),.91f)),"Five children, small and with a ball for a body");Eyes("Child");
            foreach(var p in plan)State(p.Item1).ChildSeconds=PetState.FirstEvolutionSeconds-.05f;
            await Until(()=>plan.All(p=>State(p.Item1).InCocoon));Check(plan.All(p=>State(p.Item1).InCocoon && Node(p.Item1).Art is not ImportedTamagochi),"All five close in cocoons");
            if(pictures)await EvolutionShot("cocoons");
            foreach(var p in plan)State(p.Item1).CocoonSeconds=.05f;await Until(()=>plan.All(p=>!State(p.Item1).InCocoon));
            Check(plan.All(p=>State(p.Item1) is var s && s.Stage=="Adult" && s.Specialization==p.Item4 && s.AlignmentValue==p.Item5),"Each emerges with the type it practised: "+string.Join(", ",plan.Select(p=>$"{p.Item2} {State(p.Item1).Specialization} {State(p.Item1).Alignment}")));
            Check(plan.All(p=>Mathf.IsEqualApprox(Size(p.Item1),1.06f) && Tall(p.Item1)>.43f) && plan.Select(p=>Tall(p.Item1)).Distinct().Count()==1,"New adults are larger, taller in proportion and equal among the types");Eyes("Adult");
            // The design: a head for each type and Alignment, decided when the cocoon opened.
            Mesh? Crest(string id)=>Node(id).Art.FindChild(ImportedTamagochi.CrestedHead,true,false) is MeshInstance3D m ? m.Mesh : null;
            Check(plan.All(p=>Crest(p.Item1)==TamagochiForms.Mesh("Head"+p.Item4+State(p.Item1).Alignment)) && plan.Select(p=>Crest(p.Item1)).Distinct().Count()==5,"Five types, five different heads");
            foreach(var p in plan)
            {
                var s=State(p.Item1);var (size,head)=(Size(p.Item1),Crest(p.Item1));float value=s.AlignmentValue,seconds=s.AdultSeconds;s.AdultSeconds=PetState.SecondEvolutionSeconds*1.2f;s.AlignmentValue=value>0 ? -90 : 90;
                ImportedTamagochi.ApplyDevelopment(Node(p.Item1).Art,s);if(Size(p.Item1)!=size || Crest(p.Item1)!=head)throw new Exception(p.Item2+" changed outside a cocoon");s.AdultSeconds=seconds;s.AlignmentValue=value;
                // A Pet from a coloured egg keeps that colour everywhere, whatever its Alignment.
                foreach(string part in new[]{"Body_1",ImportedTamagochi.CrestedHead})if(((MeshInstance3D)Node(p.Item1).Art.FindChild(part,true,false)).MaterialOverride is not StandardMaterial3D {AlbedoTexture:null} paint || paint.AlbedoColor!=GardenEgg.Pigment(p.Item3))throw new Exception($"{p.Item2}: {part} lost the colour of its egg");
            }
            Check(true,"Size and looks stay between two cocoons, and so do the colours of the eggs");
            if(pictures)await EvolutionShot("adults");
            float adultHeight=Tall("reed");
            // Life goes on: a minute as adults.
            async System.Threading.Tasks.Task Live(string stage)
            {
                int speed=6;Engine.PhysicsTicksPerSecond=60*speed;Engine.TimeScale=speed;Engine.MaxPhysicsStepsPerFrame=12;
                var last=plan.ToDictionary(p=>p.Item1,p=>Node(p.Item1).Position);var walked=plan.ToDictionary(p=>p.Item1,_=>0f);var does=new HashSet<string>();
                foreach(var p in plan)State(p.Item1).Fullness=30;float fed=0;foreach(var t in GardenTrees)t.Shake();var full=plan.ToDictionary(p=>p.Item1,_=>30f);
                for(int i=0;i<60*60;i++)
                {
                    await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);AdvanceGardenAges(1/60f);if(i%15!=0)continue;
                    foreach(var p in plan)
                    {
                        var e=Node(p.Item1);walked[p.Item1]+=e.Position.DistanceTo(last[p.Item1]);last[p.Item1]=e.Position;does.Add(e.ActivityAdapter.Coordinator.SelectedActivity?.ToString() ?? "-");
                        float now=e.Tamagochi!.Fullness;if(now>full[p.Item1]+1)fed++;full[p.Item1]=now;
                    }
                }
                Engine.PhysicsTicksPerSecond=60;Engine.TimeScale=1;
                Check(walked.Values.Sum()>30 && walked.Values.Count(v=>v>1)>=4 && plan.All(p=>Node(p.Item1).Position.Y>-1.5f) && fed>0,$"{stage}: a minute of ordinary life (walked {string.Join(" ",walked.Select(w=>w.Key+" "+w.Value.ToString("0")))} m, bites {fed}, does {string.Join(", ",does.OrderBy(x=>x))})");
            }
            await Live("Adult");
            // Training as an adult changes the ability, not the type.
            foreach(string a in new[]{"Power","Run"})State("fern").Stat(a).Level=60;AdvanceGardenAges(1);
            Check(State("fern").DominantAbility!="Swim" && State("fern").Specialization=="Swim","Later training does not change Fern's type");
            // The Chaos form on the editor's request, one after another, through the game's own polling.
            editor=new TamagochiEditorBridge(directory);editorClock=1;PollTamagochiEditor(0);string statePath=Path.Combine(directory,"tamagochi-editor-state.json");
            string Ask(string target,object body)
            {
                var request=JsonSerializer.SerializeToNode(body)!.AsObject();request["session"]=JsonNode.Parse(File.ReadAllText(statePath))!["session"]!.GetValue<string>();request["id"]=Guid.NewGuid().ToString("N");request["target"]=target;
                File.WriteAllText(Path.Combine(directory,"tamagochi-editor-request.json"),request.ToJsonString());editorClock=1;PollTamagochiEditor(0);return JsonNode.Parse(File.ReadAllText(statePath))!["status"]!.GetValue<string>();
            }
            foreach(var p in plan){string status=Ask(p.Item1,new{evolution=new{cocoon="chaos"}});if(status!="Applied" || !State(p.Item1).ChaosCocoon || Node(p.Item1).Art is ImportedTamagochi)throw new Exception($"{p.Item2}: {status}");}
            Check(true,"The editor closes all five in Chaos cocoons in the running garden");
            Save();var saved=SaveStore.Load(savePath,out _);Check(saved.GardenEggs.All(e=>e.Tamagochi is {ChaosCocoon:true,CanAct:false,Stage:"Adult"}),"The Chaos cocoons are in the save");
            foreach(var p in plan)State(p.Item1).CocoonSeconds=.05f;await Until(()=>plan.All(p=>!State(p.Item1).InCocoon));
            Check(plan.All(p=>State(p.Item1) is var s && s.Stage=="Chaos" && s.LifeStage=="Chaos" && s.Specialization==p.Item4 && s.AlignmentValue==p.Item5 && s.CanAct),"All five take the Chaos form and keep type and Alignment");
            Check(plan.All(p=>Mathf.IsEqualApprox(Size(p.Item1),1.12f) && Tall(p.Item1)>adultHeight+.03f),$"The Chaos form is taller than an adult ({Tall("reed"):0.00} against {adultHeight:0.00} m)");Eyes("Chaos");
            Check(plan.All(p=>Crest(p.Item1)==TamagochiForms.Mesh("HeadChaos"+State(p.Item1).Alignment)),"The Chaos form has a look of its own for each Alignment");
            if(pictures)await EvolutionShot("chaos");
            await Live("Chaos");
            Save();saved=SaveStore.Load(savePath,out _);Check(saved.GardenEggs.All(e=>e.Tamagochi is {Stage:"Chaos"} t && plan.Single(p=>p.Item1==e.Id) is var p && t.Specialization==p.Item4 && t.Alignment==State(e.Id).Alignment),"Saved and loaded in the Chaos form");
            // Every combination set by hand in the editor changes the model at once and keeps the place.
            var stand=Node("reed").Position;int shown=0;
            foreach(string stage in new[]{"Adult","Chaos"})foreach(string type in PetState.Specializations)foreach(float value in new[]{80f,0f,-80f})
            {
                string status=Ask("reed",new{patch=new{Stage=stage,Specialization=type,AlignmentValue=value}});var s=State("reed");string look=(stage=="Chaos" ? "HeadChaos" : "Head"+type)+s.Alignment;if(Crest("reed")!=TamagochiForms.Mesh(look))throw new Exception("Not the look "+look);
                if(status!="Applied" || s.Stage!=stage || s.Specialization!=type || s.AlignmentValue!=value || !Mathf.IsEqualApprox(Size("reed"),stage=="Adult" ? 1.06f : 1.12f))throw new Exception($"{stage} {type} {value}: {status} {Size("reed")}");shown++;
            }
            Check(shown==30 && Node("reed").Position.DistanceTo(stand)<.2f,"All 30 combinations can be set in the running garden");
            Check(Ask("reed",new{patch=new{Stage="Child"}})=="Applied" && Mathf.IsEqualApprox(Size("reed"),.91f) && State("reed").Specialization=="" && ((Node3D)Node("reed").Art.FindChild("HeadPivot",true,false)).Scale.IsEqualApprox(Vector3.One),"Back to a child, small again with a large head");
            // Mori the same way, and the player's card names the parameters.
            pet.Form="swift";pet.AlignmentValue=-55;friend.Visible=true;OnLifeChanged();Check(Ask("main",new{evolution=new{cocoon="chaos"}})=="Applied" && pet.InCocoon && friendArt is not ImportedTamagochi,"Mori closes in a Chaos cocoon");
            pet.CocoonSeconds=.05f;await Until(()=>!pet.InCocoon);Check(pet.InChaosForm && pet.Specialization=="Run" && friendArt is ImportedTamagochi && Mathf.IsEqualApprox(friendArt.Scale.Y,1.12f) && toast.Text.Contains("Chaos form"),"Mori emerges: "+toast.Text);
            recentCardTime=0;showStats=true;UpdateUi();Check(formLabel.Text.Contains("Chaos · Run · Dark"),"The card reads: "+formLabel.Text);
            pet.Form="seed";foreach(string a in PetState.Specializations.Skip(1)){pet.Stat(a).Level=0;pet.Stat(a).Progress=0;}pet.Stat("Power").Level=14;UpdateUi();Check(formLabel.Text.Contains("Child → Power · Dark"),"And of a child: "+formLabel.Text);showStats=false;
            File.WriteAllText(Path.Combine(directory,"evolution-check.json"),JsonSerializer.Serialize(new{passed=true,checks}));GD.Print($"EVOLUTION_CHECK_OK {checks}");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("EVOLUTION_CHECK_FAILED: "+e);GetTree().Quit(1);}

        async System.Threading.Tasks.Task EvolutionShot(string name)
        {
            var row=GardenResidents.ToArray();var was=row.Select(e=>(e.Position,e.Rotation)).ToArray();SetPhysicsProcess(false);
            var view=new Camera3D{Fov=30,Position=new(17.6f,1.0f,19.2f)};world.AddChild(view);view.LookAt(new(17.6f,.32f,14));view.Current=true;gardenHudRoot.Visible=false;
            for(int i=0;i<row.Length;i++){row[i].Position=new(16+i*.8f,row[i].Position.Y,14);row[i].Rotation=Vector3.Zero;if(row[i].Art is ImportedTamagochi art)ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);}
            for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(Path.GetDirectoryName(savePath)!,name+".png"));
            for(int i=0;i<row.Length;i++)(row[i].Position,row[i].Rotation)=was[i];view.QueueFree();gardenHudRoot.Visible=true;SetPhysicsProcess(true);
        }
    }
}
