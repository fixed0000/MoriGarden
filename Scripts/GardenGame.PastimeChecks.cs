using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// `--pastime-check [--pastime-pictures]`: what a Pet does by itself, and how it answers the player's call.
public partial class GardenGame
{
    private bool pastimeCheckStarted;
    private void RunPastimeCheck(){if(pastimeCheckStarted)return;pastimeCheckStarted=true;CheckPastimes();}
    private async void CheckPastimes()
    {
        try
        {
            SetPhysicsProcess(false);bool pictures=OS.GetCmdlineUserArgs().Contains("--pastime-pictures");string folder=ProjectSettings.GlobalizePath("res://artifacts/pastimes/");Directory.CreateDirectory(folder);int checks=0;const float dt=1f/60;
            void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("PASTIME: "+text);}
            async System.Threading.Tasks.Task Shot(string name){if(!pictures)return;gardenHudRoot.Hide();fpsLabel?.Hide();await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SavePng(folder+name+".png");}
            pet.Run=400;pet.Energy=pet.Fullness=90;pet.Bond=80;pet.GardenSeconds=60;petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden);friend.Visible=true;
            var layer=MainLayer;var art=(ImportedTamagochi)layer.Art;ImportedTamagochi.ApplyDevelopment(art,pet);var leisure=layer.Autonomy.Leisure;var pastime=leisure.Pastime;var spot=new Vector3(4,.03f,6);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            void Put(Vector3 at,float turn){friend.Position=at;friend.Rotation=new(0,turn,0);layer.Motion.Reset();}
            Put(spot,0);player.Position=new(12,.02f,18);
            int saved=0;
            foreach(var (kind,slip) in new[]{(PastimeKind.Dandelion,false),(PastimeKind.Somersault,false),(PastimeKind.Somersault,true),(PastimeKind.Balance,false),(PastimeKind.Exercise,false)})
            {
                leisure.Cancel(art);Put(spot,.35f);pastime.Asked=kind;pastime.AskedSlip=slip;pet.Energy=90;float fun=pet.Fun=50;int before=pastime.Completed;bool began=false;
for(int i=0;i<60*20 && !began;i++){pet.Energy=90;pet.GardenSeconds+=dt;_PhysicsProcess(dt);if(i>30 && i%10==0 && !pastime.Active){layer.Owner.AdapterIfCreated?.CancelAction("Something else");leisure.Cancel(art);pastime.MaybeBegin(friend,art,pet);}began=pastime.Active;if(i%30==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}if(began)Put(friend.Position,.35f);spot=friend.Position;
                Check(began && pastime.Kind==kind,$"{kind}{(slip ? " with a slip" : "")} begins ({pastime.LastReason}, {layer.Owner.AdapterIfCreated?.Coordinator.Lifecycle?.Current?.Type} {leisure.CurrentDestinationId})");
                float jump=0,low=9;Vector3 last=friend.Position;string name=(int)kind+"-"+kind+(slip ? "-slip" : "");int seeds=0;float[] moments=Enumerable.Range(1,6).Select(k=>TamagochiPastimePlan.Seconds(kind)*k/7f).ToArray();int shot=0;var middle=new System.Collections.Generic.List<Vector3>();
                while(pastime.Active)
                {
                    pet.GardenSeconds+=dt;_PhysicsProcess(dt);jump=Mathf.Max(jump,friend.Position.DistanceTo(last));last=friend.Position;if(!pastime.Active)break;
                    var head=((Node3D)art.FindChild("HeadPivot",true,false)).GlobalPosition;low=Mathf.Min(low,head.Y-spot.Y);if(middle.Count>0)Check2(head.DistanceTo(middle[^1])<.06f,$"{name} the head never jumps ({head.DistanceTo(middle[^1]):0.000} at {pastime.Seconds:0.00})");middle.Add(head);
                    seeds=Math.Max(seeds,friend.GetParent().GetChildren().OfType<CpuParticles3D>().Count(p=>p.OneShot && p.Lifetime>5));
                    if(shot<moments.Length && pastime.Seconds>=moments[shot])
                    {
                        camera.Fov=26;camera.GlobalPosition=spot+new Vector3(kind==PastimeKind.Somersault ? 1.35f : .75f,.42f,kind==PastimeKind.Somersault ? .75f : 1.45f);camera.LookAt(spot+Vector3.Up*.19f);await Shot(name+"-"+shot++);saved++;
                    }
                    else if((int)(pastime.Seconds*60)%6==0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                }
                void Check2(bool ok,string text){if(!ok)throw new Exception(text);}
                Check(pastime.Completed==before+1,$"{name}: finished ({pastime.LastReason})");Check(jump<.02f,$"{name}: the body stays in its place");Check(low>.02f,$"{name}: the head never goes into the ground ({low:0.000} m)");Check(pet.Fun>fun,$"{name}: it was fun");
                if(kind==PastimeKind.Dandelion){Check(seeds==1,"the seeds fly");Check(friend.GetParent().GetChildren().OfType<Dandelion>().All(d=>d.IsQueuedForDeletion()),"the stalk is thrown away");}
            }
            // Something else comes: the pose ends and nothing remains.
            pastime.Asked=PastimeKind.Dandelion;for(int i=0;i<60*20 && !pastime.Active;i++){pet.GardenSeconds+=dt;_PhysicsProcess(dt);if(i%10==0 && !pastime.Active){layer.Owner.AdapterIfCreated?.CancelAction("Something else");leisure.Cancel(art);pastime.MaybeBegin(friend,art,pet);}}if(!pastime.Active)throw new Exception($"once more: {pastime.LastReason}, energy {pet.Energy:0} fullness {pet.Fullness:0}, {layer.Owner.AdapterIfCreated?.Coordinator.Lifecycle?.Current?.Type} {layer.Owner.AdapterIfCreated?.Coordinator.SelectedActivity}, asleep {layer.Asleep}, flying {layer.InFlight}, {friend.Position}, social {GardenSocialUses(friend)}, item {layer.Autonomy.Interests.HasMeal}");checks++;
            for(int i=0;i<100;i++)_PhysicsProcess(dt);leisure.Step(friend,art,pet,layer.Motion,dt,false);Check(!pastime.Active && !leisure.Active && friend.GetParent().GetChildren().OfType<Dandelion>().All(d=>d.IsQueuedForDeletion()),"an interruption ends it at once");
            // The player calls.
            foreach(var (bond,name) in new[]{(90,"friend"),(10,"stranger")})
            {
                pet.Bond=bond;pet.Initiative=500;pet.Energy=90;leisure.Cancel(art);Put(new(4,.03f,12),0);player.Position=new(4,.02f,7);int before=pastime.Answers;bool heard=false;
                for(int i=0;i<40 && !heard;i++)heard=layer.Call(player.Position);
                if(!heard && bond<25){Check(true,"a stranger may not even listen");continue;}
                Check(heard,name+": it hears the call");CallAnswer? given=null;int frame=0;SetPhysicsProcess(false);
                for(;frame<60*20 && pastime.Answers==before;frame++){pet.GardenSeconds+=dt;_PhysicsProcess(dt);given??=pastime.Answering;if(given!=null && frame%20==0 && bond>50){camera.Fov=32;camera.GlobalPosition=friend.Position+new Vector3(1.5f,.6f,-1.3f);camera.LookAt(friend.Position+Vector3.Up*.3f);await Shot("9-answer-"+frame);}if(frame%6==0)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
                Check(given!=null && pastime.Answers==before+1,$"{name}: it comes and answers with {given}");var way=player.Position-friend.Position;Check(Mathf.Abs(Mathf.AngleDifference(friend.Rotation.Y,Mathf.Atan2(way.X,way.Z)))<.35f,$"{name}: it looks at the player");
            }
            GD.Print($"PASTIME_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("PASTIME_CHECK_FAILED: "+e);GetTree().Quit(1);}
    }
}
