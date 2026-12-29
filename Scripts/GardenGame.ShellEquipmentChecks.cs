using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool shellEquipmentCheckStarted;
    private async void RunShellEquipmentChecks()
    {
        if(shellEquipmentCheckStarted)return;shellEquipmentCheckStarted=true;
        try
        {
            SetPhysicsProcess(false);shellRandom=new Random(23);
            string input=OS.GetEnvironment("MORI_SHELL_INPUT"),dir=Path.GetDirectoryName(savePath)!;
            if(!File.Exists(input))throw new Exception("An explicit copied profile is required");
            Directory.CreateDirectory(dir);int checks=0;
            void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;GD.Print("SHELL: "+message);}
            async Task Frames(int n){for(int i=0;i<n;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);}
            async Task Shot(string name)
            {
                bool playerShown=player.Visible;player.Hide();mainName.Hide();
                camera.GlobalPosition=friend.GlobalPosition+new Vector3(.58f,.58f,1.03f);camera.LookAt(friend.GlobalPosition+Vector3.Up*.23f);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(dir,name+".png"));player.Visible=playerShown;
            }
            pet=SaveStore.Load(input,out _);mainActivity=null;petZone=GardenZone.Garden;carrying=sleeping=false;
            SwitchZone(GardenZone.Garden,restoring:true);friend.Visible=true;friend.Position=new(20,0,14);
            friendArt.QueueFree();friendArt=BuildLifeArt();friendArt.SetPhysicsProcess(false);
            player.Position=new(20,0,15);player.Rotation=new(0,Mathf.Pi,0);
            foreach(var e in world.GetChildren().OfType<GardenEgg>())e.Position=new(38,0,25);
            await Frames(2);
            string[] ids=pet.GardenEggs.Select(e=>e.Id).ToArray();
            LeaveEggShells(friend,"Blue",true);var pair=pet.GardenEggShells.Last();
            var halves=ShellBodies.Where(h=>h.Pair.Data.Id==pair.Id).OrderBy(h=>h.Top).ToArray();
            await Frames(90);
            Check(halves.Length==2 && halves.All(h=>h.Visible && h.CollisionLayer==EggShellBody.ShellLayer && !h.Freeze),"hatching creates two independent dynamic bodies");
            Check(halves.All(h=>h.GlobalPosition.Y>-.02f && h.GlobalPosition.Y<.7f && h.LinearVelocity.Length()<.4f),"both halves settle on real garden terrain without excessive bounce");
            var shell=halves[1];Vector3 before=shell.GlobalPosition;
            shell.Push(before-Vector3.Right*.25f,new Vector3(.03f,0,0),.30f,.016f);await Frames(20);
            Check(shell.GlobalPosition.DistanceTo(before)>.01f,"real shell moves and rolls from player contact impulse");
            before=shell.GlobalPosition;shell.Push(before-Vector3.Right*.2f,new Vector3(.03f,0,0),.14f,.016f);await Frames(20);
            Check(shell.GlobalPosition.DistanceTo(before)>.01f,"Tamagochi contact also moves the independent shell");
            var wall=new StaticBody3D{Position=new(23,1,14),CollisionLayer=1};world.AddChild(wall);
            wall.AddChild(new CollisionShape3D{Shape=new BoxShape3D{Size=new(.12f,2,3)}});await Frames(2);
            shell.Hold(new(21.8f,.7f,14));shell.Release(shell.GlobalPosition,Vector3.Right*7,"garden");await Frames(45);
            Check(shell.GlobalPosition.X<22.98f && shell.GlobalPosition.Y>-.1f,"CCD throw collides with a thin wall and terrain");
            shell.Hold(player.Position+Vector3.Forward*.28f+Vector3.Up*.7f);
            Check(shell.Freeze && shell.CollisionLayer==0 && shell.CollisionMask==0,"carrying disables interfering collisions");
            Vector3 held=shell.GlobalPosition;await Frames(15);Check(shell.GlobalPosition.DistanceTo(held)<.001f,"held shell does not fall or fight the hands");
            shell.Release(new(20,.5f,14.8f),Vector3.Zero,"garden");await Frames(35);
            Check(!shell.Freeze && shell.CollisionLayer==EggShellBody.ShellLayer,"placing restores physics");
            Interact();Check(heldShell==shell,"normal nearest-object interaction picks up the chosen physical half");
            for(int i=0;i<90;i++)UpdatePickupPose(1f/60);
            Interact();for(int i=0;i<90;i++)UpdatePickupPose(1f/60);
            Check(heldShell==null && !shell.Held && !shell.Freeze,"normal E set-down animation releases the same half back to physics");
            pet.Intelligence=0;pet.Fun=40;pet.Energy=90;pet.Joy=65;pet.GardenSeconds=16000;
            void Offer(EggShellBody half)
            {
                player.Position=friend.Position+Vector3.Back*1.05f;player.Rotation=new(0,Mathf.Pi,0);
                heldShell=half;half.Hold(HandPosition());pickingItem=false;pickupTime=PickupDuration;releasePose=0;
                for(int i=0;i<600 && heldShell!=null;i++)UpdateOffering(1f/60);
            }
            Offer(shell);
            Check(shell.State.OwnerId==null && heldShell==null && !shell.Freeze,"actual handoff refuses an insufficiently intelligent Tamagochi and restores a physical half");
            pet.Intelligence=120;pet.Personality!.Curious=100;pet.Personality.Carefree=100;
            for(int i=0;i<20 && shell.State.OwnerId==null;i++)Offer(shell);
            Check(shell.State.OwnerId=="main" && shell.State.WornAtSeconds==16000 && !shell.Visible && shell.CollisionLayer==0,"actual receive-think-dress sequence transfers one upper half into equipment");
            pet.GardenSeconds+=60;for(int i=0;i<20 && halves[0].State.OwnerId==null;i++)Offer(halves[0]);SyncEggShells();
            Check(halves[0].State.OwnerId=="main" && halves[0].State.WornAtSeconds==16060,"lower shell can be worn independently at a separate time");
            var head=TamagochiShellAttachment.Anchor(friendArt,true)!;var body=TamagochiShellAttachment.Anchor(friendArt,false)!;
            Check(head.GetNode<Node3D>("WornUpperShell").HasNode("EyeLining") && body.HasNode("WornLowerShell"),"two black recessed eye apertures and lower-body attachment are present together");
            await Shot("shells-standing");
            pet.Run=300;ImportedTamagochi.ApplyDevelopment(friendArt,pet);
            var poses=new (string Name,Action Pose)[]{
                ("walk",()=>ImportedTamagochi.MovePose(friendArt,1,true,false,false,false,false,false,true)),
                ("run",()=>ImportedTamagochi.MovePose(friendArt,2,true,false,false,true,false,false,true)),
                ("crawl",()=>{pet.Run=0;ImportedTamagochi.ApplyDevelopment(friendArt,pet);ImportedTamagochi.MovePose(friendArt,1,true,false,false,false,false,false,true);}),
                ("sleep",()=>ImportedTamagochi.SleepPose(friendArt,2)),
                ("swim",()=>ImportedTamagochi.MovePose(friendArt,1,true,true,true,false,false,false,true)),
                ("climb",()=>ImportedTamagochi.ClimbPose(friendArt,1)),
                ("fly",()=>ImportedTamagochi.MovePose(friendArt,1,true,false,false,false,true,true,true)),
                ("held",()=>ImportedTamagochi.HeldPose(friendArt,1))};
            foreach(var pose in poses)
            {
                for(int i=0;i<24;i++){pose.Pose();((ImportedTamagochi)friendArt)._PhysicsProcess(1f/60);SyncEggShells();}
                foreach(bool top in new[]{false,true})
                {
                    var anchor=TamagochiShellAttachment.Anchor(friendArt,top)!;var node=anchor.GetNode<Node3D>(top ? "WornUpperShell" : "WornLowerShell");
                    Check(node.Transform.IsEqualApprox(TamagochiShellAttachment.Local(top)) && node.GetParent()==anchor,"attachment remains on its authored joint during "+pose.Name+(top ? " (head)" : " (body)"));
                }
                await Shot("shells-"+pose.Name);
            }
            ImportedTamagochi.MovePose(friendArt,0,false,false,false,false,false,false,true);pet.Run=100;ImportedTamagochi.ApplyDevelopment(friendArt,pet);
            // Keep unrelated development edits out of the persistence identity comparison.
            string BeforeIdentity()=>JsonSerializer.Serialize(new{pet.Name,pet.Personality,pet.History,pet.ActivityHabits,pet.LearnedPreferences,pet.SocialLinks,ids=pet.GardenEggs.Select(e=>e.Id)});
            string identity=BeforeIdentity();CaptureGardenState();string shells=JsonSerializer.Serialize(pet.GardenEggShells);Save();
            var loaded=SaveStore.Load(savePath,out _);Check(JsonSerializer.Serialize(loaded.GardenEggShells)==shells,"world poses, owners and independent equipped times round-trip exactly");
            pet=loaded;CaptureEggShells();SyncEggShells();Check(BeforeIdentity()==identity,"editor-style root rebind preserves IDs, personality, habits, preferences, relationships and memory");
            friendArt.QueueFree();friendArt=BuildLifeArt();friendArt.SetPhysicsProcess(false);SyncEggShells();
            Check(TamagochiShellAttachment.Anchor(friendArt,true)!.HasNode("WornUpperShell") && TamagochiShellAttachment.Anchor(friendArt,false)!.HasNode("WornLowerShell") && ShellBodies.Count(s=>s.Pair.Data.Id==pair.Id)==2,"life-model rebuild restores both attachments without new physical halves");
            pet.GardenSeconds=27000;player.Position=friend.Position+Vector3.Back*1.05f;player.Rotation=new(0,Mathf.Pi,0);
            RemoveShell(true);Check(heldShell==null && pair.Half(true).OwnerId=="main","expired upper half cannot be removed normally");
            pet.GardenSeconds=16080;RemoveShell(false);
            Check(heldShell!=null && WornShell("main",false)==null && WornShell("main",true)!=null,"removal restores exactly the lower half to the player's hands");
            SwitchZone(GardenZone.CoastalCove,restoring:true);
            Check(heldShell!=null && heldShell.State.Area==travel.AreaId(zone) && heldShell.Held,"a carried half crosses a garden gate in the same hands with its unique identity");
            SwitchZone(GardenZone.Garden,restoring:true);friend.Visible=true;friend.Position=new(20,0,14);
            var removed=heldShell!;removed.Release(friend.Position+Vector3.Right*.6f+Vector3.Up*.4f,Vector3.Zero,"garden");heldShell=null;pickingItem=false;
            var resident=world.GetChildren().OfType<GardenEgg>().First(e=>e.Tamagochi?.CanAct==true);resident.Position=friend.Position+Vector3.Right*3;
            resident.Tamagochi!.Intelligence=120;resident.Tamagochi.Personality!.Curious=100;resident.Tamagochi.Personality.Carefree=100;
            friend.Visible=false;
            for(int tries=0;tries<20 && removed.State.OwnerId==null;tries++)
            {
                player.Position=resident.Position+Vector3.Back*1.05f;player.Rotation=new(0,Mathf.Pi,0);heldShell=removed;removed.Hold(HandPosition());
                for(int i=0;i<600 && heldShell!=null;i++)UpdateOffering(1f/60);
            }
            Check(removed.State.OwnerId==resident.Data.Id,"removed half can be given to another real resident using its stable ID");
            friend.Visible=true;Save();var currentIds=pet.GardenEggs.Select(e=>e.Id).ToArray();
            SwitchZone(GardenZone.CoastalCove,restoring:true);SyncEggShells();
            Check(TamagochiShellAttachment.Anchor(friendArt,true)!.HasNode("WornUpperShell"),"worn head shell follows the existing model across garden transitions");
            SwitchZone(GardenZone.Garden,restoring:true);RestoreEggShells();RestoreEggShells();SyncEggShells();
            Check(ShellBodies.Count(s=>s.Pair.Data.Id==pair.Id)==2 && pet.GardenEggs.Select(e=>e.Id).SequenceEqual(currentIds),"return and repeated restoration create neither duplicate halves nor duplicate pets");
            File.WriteAllText(Path.Combine(dir,"shell-equipment-check.json"),JsonSerializer.Serialize(new{passed=true,checks,pair.Id,originalIds=ids}));
            GD.Print("SHELL_EQUIPMENT_SCENE_OK");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("SHELL_EQUIPMENT_SCENE_FAILED: "+e);GetTree().Quit(1);}
    }
}
