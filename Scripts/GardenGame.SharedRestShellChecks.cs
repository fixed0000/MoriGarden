using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool sharedRestCheckStarted;
    private async void RunSharedRestShellChecks()
    {
        if(sharedRestCheckStarted)return;sharedRestCheckStarted=true;
        try
        {
            SetPhysicsProcess(false);string input=OS.GetEnvironment("MORI_REST_INPUT");
            if(!File.Exists(input))throw new Exception("Explicit copied profile required");
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);int checks=0;
            void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;GD.Print("SHARED_REST_SHELL: "+message);}
            pet=SaveStore.Load(input,out _);mainActivity=null;petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
            friend.Visible=true;friend.Position=new(20,0,14);friendArt.QueueFree();friendArt=BuildLifeArt();player.Position=new(40,0,30);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var actors=BallParticipants().OrderBy(c=>c.Id=="main" ? "" : c.Id,StringComparer.Ordinal).ToArray();
            for(int i=1;i<actors.Length;i++)actors[i].Actor.Position=i==1 ? new(20,0,15.4f) : new(36+i*3,0,20);
            foreach(var c in actors){c.Pet.Fullness=c.Pet.Energy=85;c.Pet.Fun=100;c.Pet.SocialNeed=90;c.Pet.CourtshipReadiness=0;c.Pet.BloomRemaining=0;AdapterFor(c.Actor).Coordinator.Suspend("");ImportedTamagochi.ClearActionPause(c.Art);}
            var a=actors[0];var b=actors[1];var link=pet.SocialLink(a.Id,b.Id,true)!;link.Met=link.Introduced=true;link.SetScoreFrom(a.Id,0);link.SetScoreFrom(b.Id,0);
            TamagochiMotion Motion(TamagochiIntroductions.Candidate c)=>c.Actor is GardenEgg egg ? egg.Motion : tamagochiMotion;
            string Persistent()=>JsonSerializer.Serialize(new{pet.SocialLinks,pets=actors.Select(c=>new{c.Pet.Personality,c.Pet.History,c.Pet.ActivityHabits,c.Pet.LearnedPreferences,c.Pet.Joy})});
            AdvanceTamagochiMemories(0);quietRest[a.Art]=quietRest[b.Art]=19;
            string before=Persistent();float need=pet.SocialNeed;int done=sharedRest.Completed;
            Check(sharedRest.TryStart(pet,a,b,Motion(a),Motion(b),CasualReady(a,initiator:true),CasualReady(b)),"two familiar free Tamagochi voluntarily acquire checked, separate resting slots");
            PauseForSocial(a);PauseForSocial(b);float resting=0;bool screenshot=false;
            for(int i=0;i<1100 && sharedRest.Active;i++)
            {
                if(sharedRest.Phase=="Resting")resting+=.05f;
                pet.GardenSeconds+=.05f;sharedRest.Advance(.05f,pet,c=>CasualReady(c,continuing:true));AdvanceTamagochiMemories(.05f);
                if(!screenshot && resting>2)
                {
                    screenshot=true;camera.GlobalPosition=new(22,2.5f,18);camera.LookAt(new Vector3(20,.2f,14.7f));
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,"shared-rest.png"));
                }
            }
            GD.Print($"REST_RESULT done={sharedRest.Completed} resting={resting} need={pet.SocialNeed}/{b.Pet.SocialNeed} reason={sharedRest.LastCancellationReason}");
            Check(sharedRest.Completed==done+1 && resting>=10 && resting<=25.1f && pet.SocialNeed==need-4 && b.Pet.SocialNeed==86,"real approach, 10–25 second awake rest, rising and small one-time SocialNeed relief");
            Check(Persistent()==before,"joint rest changes no memory, relationship, personality, preference or habit");
            Check(!sharedRest.CanStart(pet,a,b,true,true),"completion cooldown prevents immediate repetition");
            bool autonomous=false;
            for(int attempt=0;attempt<32 && !autonomous;attempt++)
            {
                pet.GardenSeconds+=300;
                foreach(var c in new[]{a,b}){AdapterFor(c.Actor).Coordinator.Suspend("");ImportedTamagochi.ClearActionPause(c.Art);}
                StartSocialActivity(friend);autonomous=sharedRest.Active;
                if(!autonomous){casualSocial.Cancel();companionWalk.Cancel();introductions.Cancel();musicGroup.Cancel();ballGame.Cancel();}
            }
            Check(autonomous,"existing Socialize starter and partner scorer can autonomously choose shared rest");sharedRest.Cancel();
            pet.GardenSeconds+=300;friend.Position=new(20,0,14);b.Actor.Position=new(20,0,15.4f);
            foreach(var c in new[]{a,b}){AdapterFor(c.Actor).Coordinator.Suspend("");ImportedTamagochi.ClearActionPause(c.Art);}
            Check(!sharedRest.TryStart(pet,a,b,Motion(a),Motion(b),true,false),"unwilling or busy recipient cannot be reserved");
            Check(sharedRest.TryStart(pet,a,b,Motion(a),Motion(b),true,true),"rest may start again after cooldown");PauseForSocial(a);PauseForSocial(b);
            need=pet.SocialNeed;player.Position=friend.Position+Vector3.Back*.6f;Interact();
            Check(carrying && !sharedRest.Active && !GardenSocialUses(b.Actor) && pet.SocialNeed==need,"actual pickup cancels and releases both without a completion benefit");
            carrying=false;player.Position=new(40,0,30);pet.GardenSeconds+=300;
            int initial=pet.GardenEggShells.Count;
            pet.Form="seed";pet.CocoonSeconds=0;pet.IsEgg=true;pet.EggSeconds=28;OnLifeChanged();friend.Position=new(20,0,20);
            // U.8.5в: the egg is rocked in the hands and set down the shared way; it hatches when it lands.
            carrying=true;mainEggShake=6;ReleaseMori(false);FinishSetDownForCheck();for(int f=0;f<60 && moriInFlight;f++)MoveFriend(1f/60);
            Check(!pet.IsEgg && pet.GardenEggShells.Count==initial+1,"Mori gentle release after rocking leaves exactly one pair");
            Check(!HatchMori() && pet.GardenEggShells.Count==initial+1,"repeated hatch and visual rebuilding cannot create a second pair");OnLifeChanged();
            foreach(bool thrown in new[]{false,true})
            {
                var data=new GardenEggState{Color="Blue",Tamagochi=PetState.NewEgg()};data.Tamagochi.GardenEggs.Clear();
                var egg=new GardenEgg{Data=data,Position=new(24,.6f,20)};world.AddChild(egg);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                if(!thrown)egg.Hold(egg.Position,true,6);
                egg.Release(thrown ? Vector3.Down*3 : Vector3.Zero,thrown);
                int count=pet.GardenEggShells.Count;for(int i=0;i<100 && !data.Hatched;i++)egg.Advance(.02f);
                Check(data.Hatched && !data.Tamagochi!.IsEgg && pet.GardenEggShells.Count==count+1,"resident "+(thrown ? "thrown-impact" : "rocked ordinary")+" hatching leaves exactly two colored pieces");
                egg.RefreshArt();Check(pet.GardenEggShells.Count==count+1,"resident art refresh never creates shell duplicates");egg.Free();
            }
            pet.Form="seed";pet.CocoonSeconds=0;pet.IsEgg=true;pet.EggSeconds=28;OnLifeChanged();friend.Position=new(20,.8f,20);moriInFlight=tossedMori=true;throwVelocity=Vector3.Down*3;
            int prior=pet.GardenEggShells.Count;for(int i=0;i<100 && pet.IsEgg;i++)MoveFriend(.02f);
            Check(!pet.IsEgg && pet.GardenEggShells.Count==prior+1,"actual thrown Mori impact leaves one pair independent of emerging Tamagochi");moriInFlight=tossedMori=false;
            var tree=new FruitTree{Position=new(24,0,14)};world.AddChild(tree);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var treeEgg=new GardenEgg{Data=new GardenEggState{Color="Green"},Position=new(22,1,14)};world.AddChild(treeEgg);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            prior=pet.GardenEggShells.Count;treeEgg.Release(Vector3.Right*6,true);for(int i=0;i<100 && !treeEgg.Data.Hatched;i++)treeEgg.Advance(.02f);
            Check(treeEgg.Data.Hatched && pet.GardenEggShells.Count==prior+1,"resident hitting a real tree leaves one persistent pair");treeEgg.Free();
            pet.IsEgg=true;pet.EggSeconds=28;OnLifeChanged();friend.Position=new(22,1,14);moriInFlight=tossedMori=true;throwVelocity=Vector3.Right*6;
            prior=pet.GardenEggShells.Count;for(int i=0;i<100 && pet.IsEgg;i++)MoveFriend(.02f);
            Check(!pet.IsEgg && pet.GardenEggShells.Count==prior+1,"Mori hitting a real tree leaves one persistent pair");moriInFlight=tossedMori=false;
            pet.IsEgg=true;pet.EggSeconds=.01f;OnLifeChanged();prior=pet.GardenEggShells.Count;AdvanceMoriLife(.02f);
            Check(!pet.IsEgg && pet.GardenEggShells.Count==prior+1,"life-timer transition shares the same shell creation path");
            var timerEgg=new GardenEgg{Data=new GardenEggState{Hatched=true,Tamagochi=PetState.NewEgg()},Position=new(27,0,20)};timerEgg.Data.Tamagochi!.GardenEggs.Clear();timerEgg.Data.Tamagochi.EggSeconds=.01f;world.AddChild(timerEgg);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);prior=pet.GardenEggShells.Count;timerEgg.AdvanceGrowth(.02f);
            Check(timerEgg.Tamagochi!.CanAct && pet.GardenEggShells.Count==prior+1,"resident life-timer transition leaves one pair, distinct from evolution refresh");timerEgg.Free();
            int pairCount=pet.GardenEggShells.Count;
            Check(world.GetChildren().OfType<GardenEggShell>().Count()==pairCount && world.GetChildren().OfType<GardenEggShell>().All(s=>s.GetChildren().Count==2 && s.GetChildren().All(c=>c is EggShellBody h && h.GetChildren().OfType<CollisionShape3D>().Count()==1 && h.GetChildren().OfType<MeshInstance3D>().Count()==1)),"each pair has exactly two independent physical halves, each with a thick mesh and convex collider");
            CaptureGardenState();string shells=JsonSerializer.Serialize(pet.GardenEggShells);Save();var loaded=SaveStore.Load(savePath,out _);
            Check(JsonSerializer.Serialize(loaded.GardenEggShells)==shells,"save/load preserves both final transforms, original pigment and stable pair IDs");
            pet=loaded;mainActivity=null;SwitchZone(GardenZone.CoastalCove,restoring:true);
            Check(!world.GetChildren().OfType<GardenEggShell>().Any(),"shells remain in their original area when travelling away");
            SwitchZone(GardenZone.Garden,restoring:true);RestoreEggShells();RestoreEggShells();
            Check(world.GetChildren().OfType<GardenEggShell>().Count()==pairCount && JsonSerializer.Serialize(pet.GardenEggShells)==shells,"return and repeated restoration do not duplicate or move shells");
            camera.GlobalPosition=new(22,2.5f,24);camera.LookAt(new Vector3(22,.1f,20));
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,"eggshells.png"));
            var original=SaveStore.Load(input,out _);
            Check(original.GardenEggs.Select(e=>e.Id).SequenceEqual(pet.GardenEggs.Select(e=>e.Id)),"all existing pet IDs remain intact");
            File.WriteAllText(Path.Combine(directory,"shared-rest-shells-check.json"),JsonSerializer.Serialize(new{passed=true,checks,resting,pairCount}));
            GD.Print("SHARED_REST_SHELLS_OK");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("SHARED_REST_SHELLS_FAILED: "+e);GetTree().Quit(1);}
    }
}
