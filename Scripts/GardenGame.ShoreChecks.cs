using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --shore-check: the player stands in the garden pond; called Pets come to the bank and wait, others may come and look.
public partial class GardenGame
{
    private bool shoreCheckStarted;
    private void RunShoreCheck(){if(shoreCheckStarted)return;shoreCheckStarted=true;CheckShore();}
    private async void CheckShore()
    {
        try
        {
            int checks=0;void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("SHORE: "+text);}
            bool pictures=DisplayServer.GetName()!="headless";GetWindow().Title="MoriGarden — Isolated bank check";
            pet.GardenEggs.Clear();pet.Name="Mori";
            pet.GardenEggs.Add(new(){Id="shore-swim",Hatched=true,Color="Blue",Tamagochi=new(){Name="Fern"}});
            pet.GardenEggs.Add(new(){Id="shore-alone",Hatched=true,Color="Yellow",Tamagochi=new(){Name="Pip",Personality=new(){Solitude=90,Curious=-60}}});
            void Rested(){foreach(var p in new[]{pet}.Concat(pet.GardenEggs.Select(e=>e.Tamagochi!))){p.Energy=p.Fullness=95;p.Joy=p.Fun=70;}}
            Rested();pet.Bond=100;pet.GardenEggs[0].Tamagochi!.Bond=100;pet.GardenEggs[1].Tamagochi!.Bond=5;pet.Run=150;pet.GardenEggs[0].Tamagochi!.Run=150;pet.GardenEggs[0].Tamagochi!.Swim=600;
            petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);GD.Seed(5);
            async Task Run(float seconds,Func<bool>? until=null){for(int i=0;i<seconds*60 && until?.Invoke()!=true;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            await Run(.2f);var fern=GardenResidents.First(e=>e.Tamagochi?.Name=="Fern");var pip=GardenResidents.First(e=>e.Tamagochi?.Name=="Pip");
            Vector3 dry=GardenArt.Pond+new Vector3(5,0,15.5f),wet=GardenArt.Pond+new Vector3(4.6f,-.25f,7.2f);
            void Place(CharacterBody3D body,Vector3 at){body.Position=at;body.Velocity=Vector3.Zero;body.ResetPhysicsInterpolation();}
            float Away(Node3D body)=>FlatDistance(body.Position,player.Position);float Radial(Node3D body)=>FlatDistance(body.Position,GardenArt.Pond);
            float Turned(Node3D body){var to=player.Position-body.Position;return Mathf.Abs(Mathf.AngleDifference(body.Rotation.Y,Mathf.Atan2(to.X,to.Z)));}
            Check(!TamagochiTraversalProfile.CanSwim(pet) && TamagochiTraversalProfile.CanSwim(fern.Tamagochi!),"Mori cannot swim, Fern can");

            // ---- Called from the water ----
            Place(friend,dry);Place(fern,GardenArt.Pond+new Vector3(8,0,14));Place(pip,new(16,0,14));player.Position=wet;Rested();
            Check(GardenArt.IsPondWater(player.Position),"The player stands in the pond");
            Check(MainLayer.Call(player.Position),"Mori hears the call");var mori=MainLayer.Autonomy.Shore;
            await Run(25,()=>mori.Waiting);
            Check(mori.Waiting && !GardenArt.IsPondWater(friend.Position) && Radial(friend)-GardenArt.PondRadius<1.1f,$"It comes to the bank and stays dry ({Away(friend):0.0} m from the player, at {friend.Position}, wants {mori.Place}, {mori.Came} times, called {MainLayer.Autonomy.Called}, {mori.State})");
            float walked=0;var at=friend.Position;for(int i=0;i<12;i++){await Run(1);Rested();walked+=FlatDistance(at,friend.Position);at=friend.Position;}
            Check(mori.Waiting && walked<.25f && Turned(friend)<.25f,$"There it waits, turned to the player ({walked:0.00} m in twelve seconds, not round and round)");
            if(pictures)
            {
                cameraRig.Yaw=.35f+Mathf.Pi;cameraRig.Distance=5;UpdateUi();for(int i=0;i<8;i++){cameraRig.Follow(player.Position,0,true);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);}
                string folder=System.IO.Path.GetDirectoryName(savePath)!;GetViewport().GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(folder,"bank.jpg"),.9f);
            }
            player.Position=dry+new Vector3(-3,0,1);await Run(20,()=>Away(friend)<1.6f);
            Check(Away(friend)<1.6f && !mori.Active,"The player comes out of the water: it runs up to them");

            // ---- One that swims ----
            player.Position=wet;Rested();Place(fern,dry);fern.Call(player.Position);var swims=fern.Layer.Autonomy.Shore;bool entered=false;
            await Run(40,()=>{entered|=GardenArt.IsPondWater(fern.Position);return entered && Away(fern)<1.7f;});
            Check(entered && Away(fern)<1.9f,$"Who can swim goes in after the player ({Away(fern):0.0} m)");

            // ---- Nobody called ----
            int came=0,looked=0;float dearly=TamagochiShoreCompany.Interest(pet),coldly=TamagochiShoreCompany.Interest(pip.Tamagochi!);
            int rounds=0;
            for(int round=0;round<16 && (round<6 || came==0);round++)
            {
                rounds++;
                // It has just been called to the bank and has nothing else to do; then the player wades in.
                player.Position=dry;Rested();pet.GardenSeconds+=100;Place(friend,dry+new Vector3(1.6f,0,.6f));MainLayer.Call(player.Position);await Run(6,()=>!MainLayer.Autonomy.Called);await Run(1.5f);
                int before=mori.Came,glances=mori.Glances;player.Position=wet;await Run(16,()=>mori.Came>before || mori.Glances>glances);if(mori.Came>before)came++;else if(mori.Glances>glances)looked++;GD.Print($"SHORE: round {round}, {mori.LastSeen}, does {mainActivity?.Individual.Lifecycle.Current?.Type}");
                if(mori.Active){await Run(30,()=>!mori.Active);Check(!mori.Active,"After a while it goes about its own things again");}
            }
            Check(came>0 && dearly>coldly+.3f,$"Without a call {came} times of {rounds} it came to the bank, {looked} times it looked over ({dearly:0.00} for who loves the player, {coldly:0.00} for a loner)");
            // ---- Taken up in between ----
            player.Position=wet;Rested();Place(friend,dry);MainLayer.Call(player.Position);await Run(1);MainLayer.Autonomy.PickedUp();Check(!mori.Active,"Taken up, it waits for nobody any more");
            GD.Print($"SHORE_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PrintErr("SHORE_CHECK_FAILED: "+error);GD.Print("SHORE_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
