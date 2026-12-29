using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --gait-check: measures how far the planted foot (or paw, for crawlers) slides over the
// floor while the model walks at a constant speed, compares the old time-driven gait with
// the distance-driven one, and captures side-view frames. Standalone scene, no saves.
public partial class TamagochiAnimationReview
{
    private bool gaitCheck;

    private ImportedTamagochi GaitModel(PetState pet,string color)
    {
        if (art!=null) { actor.RemoveChild(art); art.Free(); }
        actor.Position=Vector3.Zero; actor.Rotation=Vector3.Zero;
        art=(ImportedTamagochi)GardenEgg.BuildTamagochiArt(actor,pet,color);
        ImportedTamagochi.ApplyDevelopment(art,pet);
        ImportedTamagochi.BindPresentation(art,pet,false,"gait-check-"+color);
        art.Visible=true;
        return art;
    }

    // Ratio of contact-point slide to body travel: 0 means perfectly planted.
    private float GaitSlip(PetState pet,string color,float speed,bool sprint,Func<float,float>? oldPhase)
    {
        var model=GaitModel(pet,color);
        bool crawler=TamagochiWalkingPace.Crawls(pet.Run);
        var limbs=(crawler ? new[]{"PaddleL","PaddleR","FootL","FootR"} : new[]{"FootL","FootR"})
            .Select(n=>(Node3D)model.FindChild(n,true,false)).Where(n=>n!=null).ToArray();
        var vertices=limbs.ToDictionary(l=>l,l=>
        {
            var meshes=new List<MeshInstance3D>();if (l is MeshInstance3D own) meshes.Add(own);
            meshes.AddRange(l.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>());
            return meshes.Select(m=>(m,m.Mesh.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex].AsVector3Array())).ToArray();
        });
        Vector3 Lowest(Node3D limb)
        {
            var best=new Vector3(0,float.MaxValue,0);
            foreach (var (mesh,points) in vertices[limb]) foreach (var v in points) { var w=mesh.GlobalTransform*v; if (w.Y<best.Y) best=w; }
            return best;
        }
        const float dt=1f/60;
        float slip=0,travel=0;Node3D? previousLimb=null;Vector3 previousPoint=default;
        var limbFrames=new Dictionary<string,int>();var limbSlip=new Dictionary<string,float>();
        for (int f=0;f<60*6;f++)
        {
            actor.Position+=Vector3.Back*speed*dt;
            float t=f*dt;
            if (oldPhase!=null) ImportedTamagochi.MovePose(model,oldPhase(t),true,false,false,sprint,false,false,authoredPhase:true);
            else ImportedTamagochi.MovePose(model,0,true,false,false,sprint,false,false);
            model._PhysicsProcess(dt);
            if (f<60) continue;
            Node3D? contact=null;Vector3 point=default;
            foreach (var limb in limbs) { var p=Lowest(limb); if (contact==null || p.Y<point.Y) { contact=limb; point=p; } }
            travel+=speed*dt;
            if (contact==null || point.Y>.015f) { previousLimb=null; continue; }
            if (contact==previousLimb) { var d=point-previousPoint; d.Y=0; slip+=d.Length(); limbSlip[contact.Name]=limbSlip.GetValueOrDefault(contact.Name)+d.Length(); }
            limbFrames[contact.Name]=limbFrames.GetValueOrDefault(contact.Name)+1;
            previousLimb=contact;previousPoint=point;
        }
        if (crawler) GD.Print($"GAIT_CONTACTS crawl {speed} m/s: "+string.Join(", ",limbFrames.Select(e=>$"{e.Key} {e.Value} frames, slide {limbSlip.GetValueOrDefault(e.Key)/travel:0.00}")));
        return travel>0 ? slip/travel : 0;
    }

    private async void RunGaitCheck()
    {
        try
        {
            if (OS.GetEnvironment("MORI_CRAWL") is {Length:>0} crawlTuning) { await CaptureCrawlPose(crawlTuning); return; }
            // MORI_CRAWL_SWEEP="0.4,0.6,...": paw slide at 0.4 m/s for each crawl arm swing (tuning only).
            if (OS.GetEnvironment("MORI_CRAWL_SWEEP") is {Length:>0} sweep)
            {
                foreach (var pair in sweep.Split(','))
                {
                    var parts=pair.Split(':').Select(x=>float.Parse(x,System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                    ImportedTamagochi.CrawlArmSwing=parts[0];if(parts.Length>1)ImportedTamagochi.CrawlArmLift=parts[1];
                    GD.Print($"CRAWL_SWEEP swing {parts[0]:0.00} lift {ImportedTamagochi.CrawlArmLift:0.00}: slide {GaitSlip(new PetState{Run=0,Energy=100},"Blue",.4f,false,null):0.000}");
                }
                GetTree().Quit();return;
            }
            string directory=ProjectSettings.GlobalizePath("res://artifacts/gait-check");Directory.CreateDirectory(directory);
            var walker=new PetState{Run=600,Energy=100};var crawler=new PetState{Run=0,Energy=100};
            var results=new Dictionary<string,object>();
            float Old(float v,float t)=>t*Mathf.Clamp(v*9,4,19);
            void Compare(string name,PetState pet,float[] speeds,bool sprint,bool hasOld)
            {
                var now=speeds.Select(v=>(v,GaitSlip(pet,"Blue",v,sprint,null))).ToArray();
                var old=hasOld ? speeds.Select(v=>GaitSlip(pet,"Blue",v,sprint,t=>Old(v,t))).ToArray() : null;
                results[name]=new{speeds,oldTimeDrivenSlip=old?.Select(x=>MathF.Round(x,3)),distanceDrivenSlip=now.Select(x=>MathF.Round(x.Item2,3))};
                GD.Print($"GAIT {name}: old {(old==null ? "n/a" : string.Join(" ",old.Select(x=>x.ToString("0.000"))))} -> now {string.Join(" ",now.Select(x=>x.Item2.ToString("0.000")))} at {string.Join(" ",speeds)} m/s");
            }
            Compare("walk",walker,new[]{.6f,1.0f,1.5f},false,true);
            Compare("sprint",walker,new[]{3.3f},true,true);
            Compare("crawl",crawler,new[]{.25f,.4f,.55f},false,false);
            // Side-view frames over one stride for a visual check.
            foreach (var (name,pet,speed) in new[]{("walk",walker,1.0f),("crawl",crawler,.4f)})
            {
                var model=GaitModel(pet,"Blue");
                for (int f=0;f<150;f++)
                {
                    actor.Position+=Vector3.Back*speed/60;ImportedTamagochi.MovePose(model,0,true,false,false,false,false,false);model._PhysicsProcess(1f/60);
                    camera.Position=actor.Position+new Vector3(1.05f,.28f,0);camera.HOffset=0;camera.LookAt(actor.Position+Vector3.Up*.17f);
                    if (f>=110 && f%5==0)
                    {
                        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                        GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,$"{name}-{f:000}.png"));
                    }
                }
            }
            if(OS.HasEnvironment("MORI_HERO_FILM"))
            {
                var model=GaitModel(walker,"Blue");
                foreach(var ui in GetChildren().OfType<CanvasLayer>())ui.Visible=false;
                var rise=new TamagochiRising();
                for(int f=0;f<360;f++)
                {
                    if(f<100)
                    {
                        float t=Mathf.Clamp((f-50)/40f,0,1);
                        actor.Position=new(0,1.64f*t*(1-t),Mathf.Min(90,f)/75f);
                        ImportedTamagochi.MovePose(model,0,f<90,false,false,false,f>50 && f<90,false);
                    }
                    else if(f<185)ImportedTamagochi.LieDown(model,(f-100)/84f);
                    else if(f<240)ImportedTamagochi.SleepPose(model,(f-185)/60f);
                    else if(f<330){if(f==240)rise.Begin(model);rise.Step(model,1f/60);}
                    else ImportedTamagochi.MovePose(model,0,false,false,false,false,false,false);
                    model._PhysicsProcess(1f/60);
                    if(f%2!=0)continue;
                    camera.Position=(actor.Position with {Y=0})+new Vector3(1.42f,.42f,.56f);
                    camera.LookAt((actor.Position with {Y=0})+Vector3.Up*.34f);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,$"motion-{f/2:000}.png"));
                }
            }
            File.WriteAllText(Path.Combine(directory,"gait-check.json"),JsonSerializer.Serialize(results,new JsonSerializerOptions{WriteIndented=true}));
            GD.Print("GAIT_CHECK_OK: no saves opened");GetTree().Quit();
        }
        catch (Exception error) { GD.PushError("GAIT_CHECK_FAILED: "+error);GetTree().Quit(1); }
    }

    // MORI_CRAWL="pitch,chin,height,pawReach": capture the crawl from the reference angles.
    private async Task CaptureCrawlPose(string tuning)
    {
        var v=tuning.Split(',').Select(x=>float.Parse(x,System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        ImportedTamagochi.CrawlPitch=v[0];ImportedTamagochi.CrawlChin=v[1];ImportedTamagochi.CrawlHeight=v[2];if(v.Length>3)ImportedTamagochi.CrawlPawReach=v[3];if(v.Length>4)ImportedTamagochi.CrawlFootTuck=v[4];
        string directory=ProjectSettings.GlobalizePath("res://artifacts/crawl-pose");Directory.CreateDirectory(directory);
        var model=GaitModel(new PetState{Run=0,Energy=100},"Blue");
        int shot=0;
        for (int f=0;f<160;f++)
        {
            actor.Position+=Vector3.Back*.4f/60;ImportedTamagochi.MovePose(model,0,true,false,false,false,false,false);model._PhysicsProcess(1f/60);
            var view=f<120 ? new Vector3(1.5f,.40f,1.25f) : new Vector3(1.9f,.22f,0);
            camera.Position=actor.Position+view;camera.HOffset=0;camera.LookAt(actor.Position+Vector3.Up*.10f);
            if (f is 100 or 110 or 140 or 150)
            {
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,$"pose-{shot++}.png"));
            }
        }
        GD.Print("CRAWL_POSE_OK "+tuning);GetTree().Quit();
    }
}
