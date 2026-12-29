using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori;
public partial class GardenGame
{
    private bool crawlHeldStarted;
    private async void RunCrawlHeldChecks()
    {
        if(crawlHeldStarted)return;crawlHeldStarted=true;
        try
        {
            SetPhysicsProcess(false);string input=OS.GetEnvironment("MORI_CRAWL_INPUT");
            if(!File.Exists(input))throw new Exception("A copied garden is required");
            string dir=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(dir);
            pet=SaveStore.Load(input,out _);SwitchZone(GardenZone.Garden,restoring:true);
            player.Position=new(40,0,30);friend.Position=new(20,0,14);
            foreach(var egg in world.GetChildren().OfType<GardenEgg>()){egg.SetPhysicsProcess(false);egg.Position=new(40,0,28);}
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var art=(ImportedTamagochi)friendArt;art.SetPhysicsProcess(false);var state=new PetState {Run=0,Fullness=90,Energy=90,Joy=50,Fun=70,SocialNeed=20};
            ImportedTamagochi.BindPresentation(art,state,false,"crawl-check");ImportedTamagochi.ApplyDevelopment(art,state);
            for(int f=0;f<150;f++){friend.Position+=Vector3.Back*.4f/60;ImportedTamagochi.MovePose(art,0,true,false,false,false,false,false);art._PhysicsProcess(1f/60);}
            foreach(string name in new[]{"FootL","FootR","PaddleL","PaddleR"})
            {
                var limb=(Node3D)art.FindChild(name,true,false);var mesh=ImportedTamagochi.LimbMesh(limb)!;
                GD.Print($"CRAWL_GEOMETRY {name}: joint={friend.ToLocal(limb.GlobalPosition)} center={friend.ToLocal(mesh.ToGlobal(mesh.GetAabb().GetCenter()))} axisY={friend.GlobalBasis.Inverse()*limb.GlobalBasis.Y} rotation={limb.Rotation} parent={limb.GetParent().Name}");
            }
            async Task Shot(string name,Vector3 view)
            {
                camera.GlobalPosition=friend.Position+view;camera.LookAt(friend.Position+Vector3.Up*.12f);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(dir,name+".png"));
            }
            string prefix=OS.GetEnvironment("MORI_CRAWL_BEFORE")=="1" ? "before" : "after";
            await Shot(prefix+"-front",new(0,.27f,1));await Shot(prefix+"-side",new(1,.25f,0));await Shot(prefix+"-rear",new(0,.26f,-1));
            if(prefix=="after")await CheckFinalCrawlAndHeld(dir);
            GD.Print("CRAWL_HELD_OK");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("CRAWL_HELD_FAILED: "+error);GetTree().Quit(1);}
    }
    private async Task CheckFinalCrawlAndHeld(string dir)
    {
        const float dt=1f/60;int checks=0;
        void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;GD.Print("CRAWL_HELD: "+message);}
        async Task Frame(){await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
        async Task Shot(string name,Node3D actor,Vector3 view)
        {
            camera.GlobalPosition=actor.GlobalPosition+view;camera.LookAt(actor.GlobalPosition+Vector3.Up*.14f);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(dir,name+".png"));
        }
        var reports=new List<object>();
        foreach(var (color,form) in new[]{("Blue","seed"),("White","stone"),("Black","comet")})
        {
            var actor=new Node3D {Position=new(23,0,14)};world.AddChild(actor);
            var state=new PetState {Run=0,Form=form,Fullness=90,Energy=90,Joy=50,Fun=70,SocialNeed=20,Personality=new(),PersonalitySchemaVersion=1};
            var model=(ImportedTamagochi)GardenEgg.BuildTamagochiArt(actor,state,color);model.SetPhysicsProcess(false);
            ImportedTamagochi.BindPresentation(model,state,false,"crawl-"+color);ImportedTamagochi.ApplyDevelopment(model,state);
            var limbs=new[]{"FootL","FootR","PaddleL","PaddleR"}.Select(n=>(Node3D)model.FindChild(n,true,false)).ToArray();
            var scales=limbs.Select(l=>l.Scale).ToArray();string saved=JsonSerializer.Serialize(state);
            float minFloor=100,maxGap=0,maxSlip=0;int contacts=0,opposite=0;var slips=new List<float>();var last=new Dictionary<string,(Vector3 Target,Vector3 Actual)>();
            for(int f=0;f<360;f++)
            {
                if(f>180 && f<240)actor.Rotation+=Vector3.Up*.008f;
                actor.Position+=actor.Basis.Z*.4f*dt;
                ImportedTamagochi.MovePose(model,0,true,false,false,false,false,false);model._PhysicsProcess(dt);
                if(f<60)continue;
                minFloor=Math.Min(minFloor,model.LowestPoint());
                var diagnostics=model.CrawlContactDiagnostics().ToArray();
                if(diagnostics.Single(d=>d.Name=="FootL").Planted!=diagnostics.Single(d=>d.Name=="FootR").Planted)opposite++;
                foreach(var d in diagnostics.Where(d=>d.Planted))
                {
                    maxGap=Math.Max(maxGap,d.Target.DistanceTo(d.Actual));contacts++;
                    if(last.TryGetValue(d.Name,out var old) && old.Target.DistanceTo(d.Target)<.00001f)
                    {float slip=new Vector2(d.Actual.X-old.Actual.X,d.Actual.Z-old.Actual.Z).Length();maxSlip=Math.Max(maxSlip,slip);slips.Add(slip);}
                    last[d.Name]=(d.Target,d.Actual);
                }
            }
            GD.Print($"CRAWL_FINAL {color}/{form} floor={minFloor:0.0000} maxGap={maxGap:0.0000} slip/frame={maxSlip:0.0000} mean={slips.Average():0.0000} contacts={contacts} opposite={opposite}");
            Check(contacts>300 && opposite>280,"actual final poses alternate diagonal contacts for "+color+"/"+form);
            Check(minFloor>-.001f,"visible crawl geometry stays above the ground for "+color);
            Check(maxGap<.045f && maxSlip<.006f && slips.Average()<.0015f,"bounded contact error and planted-limb movement after all pose passes for "+color);
            Check(limbs.Select((l,i)=>l.Scale.DistanceTo(scales[i])<.00001f).All(v=>v),"crawl never stretches limb scales for "+color);
            Check(model.CrawlContactDiagnostics().Where(d=>d.Name.StartsWith("Foot")).All(d=>d.HipShift.Length()<.065f),"hip anchors remain within the pelvis for "+color);
            await Shot(color+"-crawl-side",actor,new(1,.24f,0));await Shot(color+"-crawl-rear",actor,new(0,.24f,-1));await Shot(color+"-crawl-front",actor,new(0,.24f,1));
            for(int f=0;f<60;f++){ImportedTamagochi.MovePose(model,0,false,false,false,false,false,false);model._PhysicsProcess(dt);}
            Check(model.PoseKind==TamagochiPoseKind.Crawl && model.CrawlContactDiagnostics().Count()==4,"stopped crawl keeps its supported, attached pose for "+color);
            var rising=new TamagochiRising();rising.Begin(model);
            for(int f=0;f<100;f++){rising.Step(model,dt);model._PhysicsProcess(dt);}
            Check(!rising.Active && model.PoseKind==TamagochiPoseKind.Idle,"existing rising animation returns to standing for "+color);
            state.Run=55;ImportedTamagochi.ApplyDevelopment(model,state);
            for(int f=0;f<60;f++){actor.Position+=actor.Basis.Z*.4f*dt;ImportedTamagochi.MovePose(model,0,true,false,false,false,false,false);model._PhysicsProcess(dt);}
            Check(model.PoseKind==TamagochiPoseKind.Walk && !ImportedTamagochi.IsCrawling(model),"existing Run threshold selects walking for "+color);
            state.Run=0;ImportedTamagochi.ApplyDevelopment(model,state);
            for(int f=0;f<45;f++){actor.Position+=actor.Basis.Z*.4f*dt;ImportedTamagochi.MovePose(model,0,true,false,false,false,false,false);model._PhysicsProcess(dt);}
            ImportedTamagochi.BindPresentation(model,state,true,"crawl-"+color);
            ImportedTamagochi.HalfEyes(model,true);ImportedTamagochi.HeldPose(model,0);model._PhysicsProcess(dt);
            Check(model.PoseKind==TamagochiPoseKind.Held && !ImportedTamagochi.IsCrawling(model) && model.Expression==TamagochiExpression.Neutral,"pickup clears crawl and stale action lids for "+color);
            state.Run=0;Check(saved==JsonSerializer.Serialize(state),"visual animation does not change saved Tamagochi data for "+color);
            foreach(var (name,relation,kindness,solitude,expected) in new[]{("calm",0,0,0,TamagochiExpression.Neutral),("friendly",80,50,-30,TamagochiExpression.Happy),("reluctant",-90,-80,90,TamagochiExpression.Annoyed)})
            {
                var held=new PetState {Run=0,Fullness=90,Energy=90,Joy=50,SocialNeed=20,Personality=new(){Kindness=kindness,Solitude=solitude}};
                held.CharacterRelationships[GameContext.ActiveCharacter]=relation;
                ImportedTamagochi.BindPresentation(model,held,false,"crawl-"+color);ImportedTamagochi.MovePose(model,0,false,false,false,false,false,false);model._PhysicsProcess(dt);
                ImportedTamagochi.BindPresentation(model,held,true,"crawl-"+color);float blink=0;
                for(int f=0;f<720;f++){held.AdvanceCurrentState(dt,false);ImportedTamagochi.HeldPose(model,f*dt);model._PhysicsProcess(dt);blink=Math.Max(blink,model.BlinkAmount);CheckEye(model);}
                Check(model.Expression==expected,"stable "+name+" pickup face on "+color);
                await Shot(color+"-held-"+name,actor,new(.35f,.28f,1));
                if(name=="calm")Check(blink>.5f && model.LidWeight<.02f,"long neutral hold blinks and has no automatic lowered lids on "+color);
                held.ObserveEvent(TamagochiStateEvent.Frightened,"held-check");
                for(int f=0;f<5;f++){ImportedTamagochi.HeldPose(model,0);model._PhysicsProcess(dt);}
                Check(model.Expression==TamagochiExpression.Afraid,"a real accepted fright overrides pickup comfort on "+color);
                for(int f=0;f<220;f++){held.AdvanceCurrentState(dt,false);ImportedTamagochi.HeldPose(model,0);model._PhysicsProcess(dt);}
                Check(model.Expression==expected,"expired fright returns to current comfort, with no frozen reaction on "+color);
                if(name=="calm")
                {
                    held.ObserveEvent(TamagochiStateEvent.WakeDisturbed,"held-wake-check");
                    for(int f=0;f<30;f++){held.AdvanceCurrentState(dt,false);ImportedTamagochi.HeldPose(model,0);model._PhysicsProcess(dt);}
                    Check(model.Expression==TamagochiExpression.Annoyed,"disturbed wakeup has its existing emotional priority while held on "+color);
                    for(int f=0;f<3700;f++){held.AdvanceCurrentState(dt,false);ImportedTamagochi.HeldPose(model,0);model._PhysicsProcess(dt);CheckEye(model);}
                    Check(model.Expression==TamagochiExpression.Neutral,"long hold outlives wake discomfort and returns to neutral on "+color);
                    var rebound=SaveStore.Snapshot(held);rebound.KeepCurrentRuntimeFrom(held);ImportedTamagochi.BindPresentation(model,rebound,true,"crawl-"+color);
                    ImportedTamagochi.HeldPose(model,0);model._PhysicsProcess(dt);
                    Check(model.Expression==TamagochiExpression.Neutral && model.VisibleEyeLayers()==1,"editor-style state rebind preserves the same held controller on "+color);
                    held=rebound;
                }
                held.ObserveEvent(TamagochiStateEvent.PlayerContact,"held-check");
                for(int f=0;f<10;f++){ImportedTamagochi.HeldPose(model,0);model._PhysicsProcess(dt);}
                Check(model.Expression==TamagochiExpression.Happy,"accepted positive contact changes held expression on "+color);
                ImportedTamagochi.BindPresentation(model,held,false,"crawl-"+color);
                for(int f=0;f<45;f++){ImportedTamagochi.MovePose(model,0,false,false,false,false,false,false);model._PhysicsProcess(dt);}
                Check(model.PoseKind==TamagochiPoseKind.Idle && model.HeldReason=="" && model.Expression==TamagochiExpressiveness.FromMood(held.Mood.Snapshot),"putdown clears held state and keeps actual mood for "+color);
            }
            reports.Add(new {color,form,contacts,opposite,minFloor,maxGap,maxSlip});actor.QueueFree();await Frame();
        }
        // Exercise the actual main-character pickup executor, not just the pose entry point.
        friend.Position=new(20,0,18.7f);player.Position=new(20,0,18);player.Rotation=Vector3.Zero;
        pet=new PetState {Name="Held integration",Run=0,Joy=50,Fullness=90,Energy=90,SocialNeed=20,Personality=new()};
        carrying=false;heldEgg=null;pickupTime=0;petCooldown=0;releasePose=0;
        ImportedTamagochi.BindPresentation(friendArt,pet,false,"main");ImportedTamagochi.ApplyDevelopment(friendArt,pet);
        Interact();Check(carrying,"real Interact picks up Mori");
        for(int f=0;f<150;f++){UpdatePickupPose(dt);MoveFriend(dt);ImportedTamagochi.BindPresentation(friendArt,pet,true,"main");((ImportedTamagochi)friendArt)._PhysicsProcess(dt);}
        Check(((ImportedTamagochi)friendArt).PoseKind==TamagochiPoseKind.Held && ((ImportedTamagochi)friendArt).Expression==TamagochiExpression.Neutral,"real held Mori keeps the physical pose and a calm face");
        await Shot("real-Mori-in-arms",friend,new(.7f,.5f,1.7f));
        pet.ObserveEvent(TamagochiStateEvent.PlayerContact,"real-held-check");
        for(int f=0;f<90;f++){MoveFriend(dt);((ImportedTamagochi)friendArt)._PhysicsProcess(dt);}
        Check(((ImportedTamagochi)friendArt).Expression==TamagochiExpression.Happy,"real Mori smiles at accepted positive contact while physically held");
        await Shot("real-Mori-happy-in-arms",friend,new(.7f,.5f,1.7f));
        pet.ObserveEvent(TamagochiStateEvent.UnpleasantContact,"real-held-check");
        for(int f=0;f<90;f++){MoveFriend(dt);((ImportedTamagochi)friendArt)._PhysicsProcess(dt);}
        Check(((ImportedTamagochi)friendArt).Expression==TamagochiExpression.Annoyed,"real Mori shows an accepted unpleasant reaction without dropping the held pose");
        await Shot("real-Mori-upset-in-arms",friend,new(.7f,.5f,1.7f));
        ReleaseMori(false);for(int f=0;f<120;f++)UpdatePickupPose(dt);
        ImportedTamagochi.BindPresentation(friendArt,pet,false,"main");ImportedTamagochi.MovePose(friendArt,0,false,false,false,false,false,false);((ImportedTamagochi)friendArt)._PhysicsProcess(dt);
        Check(!carrying && ((ImportedTamagochi)friendArt).HeldReason=="","real putdown clears temporary carrying expression state");
        var resident=world.GetChildren().OfType<GardenEgg>().First(e=>e.Tamagochi?.CanAct==true);
        var residentArt=(ImportedTamagochi)resident.Art;residentArt.SetPhysicsProcess(false);
        ImportedTamagochi.BindPresentation(residentArt,resident.Tamagochi!,true,resident.Data.Id);
        for(int f=0;f<90;f++){resident.Hold(HandPosition()-Vector3.Up*.15f,false,dt);residentArt._PhysicsProcess(dt);}
        Check(residentArt.PoseKind==TamagochiPoseKind.Held && residentArt.VisibleEyeLayers()==1,"real resident Hold uses the same protected body and exclusive eye channel");
        resident.Release(Vector3.Zero,false);ImportedTamagochi.BindPresentation(residentArt,resident.Tamagochi!,false,resident.Data.Id);
        ImportedTamagochi.MovePose(residentArt,0,false,false,false,false,false,false);residentArt._PhysicsProcess(dt);
        Check(residentArt.PoseKind==TamagochiPoseKind.Idle && residentArt.HeldReason=="","real resident release clears the held expression state");
        File.WriteAllText(Path.Combine(dir,"crawl-held-check.json"),JsonSerializer.Serialize(new {checks,reports}));
        void CheckEye(ImportedTamagochi model){if(model.VisibleEyeLayers()>1)throw new Exception("Overlapping eye states during hold");}
    }
}
