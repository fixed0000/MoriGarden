using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --hero-model-check (G.5B): the hero's model in the real game. Its bones and shadow; feet that stay on the ground and do
// not slide while it walks and runs; hands that reach a pet on the ground, carry it, hand it a fruit and shake a tree;
// petting, jumping and wading. A generated profile in MORI_TEST_DIRECTORY; screenshots when there is a window.
public partial class GardenGame
{
    private bool heroCheckStarted;private int heroCheckFrames;
    private void RunHeroModelChecks(){if(heroCheckStarted || ++heroCheckFrames<3)return;heroCheckStarted=true;CheckHeroModel();}
    private async void CheckHeroModel()
    {
        try
        {
            SetPhysicsProcess(false);GetWindow().Title="MoriGarden - GENERATED HERO MODEL TEST";
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            var failures=new List<string>();int passed=0;const float dt=1f/60;
            void Check(bool ok,string text){GD.Print($"HERO_MODEL: {(ok ? "PASS" : "FAIL")} {text}");if(ok)passed++;else failures.Add(text);}
            pet=PlayerActionState("Mori",57);pet.GardenEggs.Clear();petZone=GardenZone.Garden;carrying=false;mainActivity=null;sleeping=false;following=false;
            SwitchZone(GardenZone.Garden,restoring:true);friend.Visible=true;friendArt.QueueFree();friendArt=BuildLifeArt();
            for(int i=0;i<3;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            int frame=0;
            async Task Film(int tick)
            {
                if(tick%3==0 && OS.HasEnvironment("MORI_HERO_FILM") && DisplayServer.GetName()!="headless")
                    await Shot($"frame{frame++:0000}",1.6f);
            }
            async Task Shot(string name,float side=1,float distance=2.6f)
            {
                if(DisplayServer.GetName()=="headless")return;
                HideNameTags();
                foreach(var layer in FindChildren("*","CanvasLayer",true,false).OfType<CanvasLayer>())layer.Visible=false;
                gardenSky.Advance(60,true);GardenHorizon.Lighting(world,GardenDayCycle.Evaluate(60),camera.Far);
                var front=Vector3.Back.Rotated(Vector3.Up,player.Rotation.Y);var across=Vector3.Right.Rotated(Vector3.Up,player.Rotation.Y);
                cameraRig.Follow(player.Position,0,true);
                camera.GlobalPosition=player.Position+(front*.75f+across*side).Normalized()*distance+Vector3.Up*1.15f;camera.LookAt(player.Position+Vector3.Up*.72f);
                for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,name+".png"));
            }
            // ---- The choice in the pause menu: the other model takes the place of this one, and the choice is kept.
            var choice=settingsPage.GetNode<OptionButton>("Gardener");string wished=OS.GetEnvironment("MORI_HERO")=="heroine" ? PersonLooks.Girl : PersonLooks.Boy;
            float Eyes()=>avatarWalk!.Skeleton.GetBoneGlobalRest(avatarWalk.Skeleton.FindBone("eye.L")).Origin.Y;
            var eyeHeights=new Dictionary<string,float>{[gardener]=Eyes()};
            foreach(var other in HeroModels.Choices.Where(c=>c.Id!=wished).Concat(HeroModels.Choices.Where(c=>c.Id==wished)))
            {
                int index=Array.FindIndex(HeroModels.Choices,c=>c.Id==other.Id);choice.Select(index);choice.EmitSignal(OptionButton.SignalName.ItemSelected,index);
                for(int i=0;i<2;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                using var stored=new ConfigFile();stored.Load(DisplaySettingsPath);
                Check(gardener==other.Id && TamagochiDrawing.Gardener==other.Id && stored.GetValue("hero","look","").AsString()==other.Id && playerArt.GetChildren().OfType<Node3D>().Count(n=>n.Visible)==1,$"the menu dresses the gardener as the {other.Title}; the choice is saved, one figure is shown");
                eyeHeights[other.Id]=Eyes();
            }
            if(DisplayServer.GetName()!="headless")
            {
                paused=true;UpdateUi();
                for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,"menu.png"));
                paused=false;UpdateUi();
            }
            Check(eyeHeights[PersonLooks.Girl] is var small && small<eyeHeights[PersonLooks.Boy]*.97f && small>eyeHeights[PersonLooks.Boy]*.88f,$"the heroine is a little shorter: eyes at {small:0.00} m, the hero's at {eyeHeights[PersonLooks.Boy]:0.00} m");
            // ---- The model.
            Check(importedAvatar!=null && avatarWalk!=null,"the hero's model and its leg rig are loaded: "+HeroModels.Of(gardener));
            var walk=avatarWalk!;var bones=walk.Skeleton;
            foreach(string bone in new[]{"spine.001","UpperLeg_L","LowerLeg_L","Foot_L","toe.L","UpperLeg_R","LowerLeg_R","Foot_R","toe.R","UpperArm_L","LowerArm_L","hand.L","UpperArm_R","LowerArm_R","hand.R"})
                if(bones.FindBone(bone)<0)Check(false,"the skeleton has "+bone);
            var meshes=importedAvatar!.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>().ToArray();
            Check(meshes.Count(m=>m.CastShadow==GeometryInstance3D.ShadowCastingSetting.ShadowsOnly)==1 && meshes.Any(m=>m.CastShadow==GeometryInstance3D.ShadowCastingSetting.Off),"one simple figure casts the shadow, the drawn ones do not");
            float Rest(string b)=>bones.GetBoneGlobalRest(bones.FindBone(b)).Origin.Y;
            Vector3 At(string b)=>bones.ToGlobal(bones.GetBoneGlobalPose(bones.FindBone(b)).Origin);
            float arm=bones.GetBoneGlobalRest(bones.FindBone("UpperArm_L")).Origin.DistanceTo(bones.GetBoneGlobalRest(bones.FindBone("hand.L")).Origin);
            GD.Print($"HERO_MODEL_INFO arm {arm:0.000} leg scale {walk.LegScale:0.000} shoulder {Rest("UpperArm_L"):0.00} hip {Rest("UpperLeg_L"):0.00}");
            void Stand(Vector3 at,float turn){player.Position=at;player.Rotation=new(0,turn,0);verticalSpeed=0;playerArt.Position=Vector3.Zero;for(int i=0;i<30;i++){MovePlayer(dt,Vector3.Zero);UpdatePickupPose(dt);}}
            var open=new Vector3(0,0,5);
            friend.Position=new(6,0,9);
            Stand(open,0);float ground=player.Position.Y;
            foreach(string side in new[]{"L","R"})Check(Mathf.Abs(At("Foot_"+side).Y-ground-Rest("Foot_"+side))<.03f,$"standing, the {side} foot is on the ground ({At("Foot_"+side).Y-ground-Rest("Foot_"+side):0.000})");
            await Shot("stand",.35f);
            if(walk.HasScarf)await ScarfMoves();else Check(gardener==PersonLooks.Girl,"only the heroine has no loose scarf");
            async Task ScarfMoves()
            {
                float worst=0;Vector3 Ends(){worst=Math.Max(worst,Math.Max(walk.ScarfGap(0),walk.ScarfGap(1)));return (walk.ScarfEnd(0)+walk.ScarfEnd(1))/2;}
                Stand(open+Vector3.Left*4,Mathf.Pi/2);var calm=Vector3.Zero;float drift=0;for(int i=0;i<120;i++){MovePlayer(dt,Vector3.Zero);UpdatePickupPose(dt);var e=Ends();if(i==0)calm=e;drift=Math.Max(drift,e.DistanceTo(calm));}
                Check(Ends().Length()<.06f && drift is >.001f and <.05f,$"standing, the scarf hangs and only stirs ({Ends().Length():0.000} m from its place, {drift:0.000} m of movement)");
                float back=0;for(int i=0;i<90;i++){MovePlayer(dt,Vector3.Right);UpdatePickupPose(dt);var e=Ends();if(i is >=30 and <60)back+=e.Z/30;if(i==60)await Shot("scarf-walk",-1.6f);}
                Check(back<-.05f,$"walking, its ends stay behind ({-back:0.00} m)");
                Input.ParseInputEvent(new InputEventKey{PhysicalKeycode=Key.Shift,Keycode=Key.Shift,Pressed=true});Input.FlushBufferedEvents();float fast=0;Stand(open+Vector3.Left*4,Mathf.Pi/2);
                for(int i=0;i<90;i++){MovePlayer(dt,Vector3.Right);UpdatePickupPose(dt);var e=Ends();if(i is >=30 and <60)fast+=e.Z/30;if(i==60)await Shot("scarf-run",-1.6f);}
                Input.ParseInputEvent(new InputEventKey{PhysicalKeycode=Key.Shift,Keycode=Key.Shift,Pressed=false});Input.FlushBufferedEvents();
                Check(fast<back-.02f,$"running, they stream further back ({-fast:0.00} m)");
                verticalSpeed=7;float up=0;for(int i=0;i<45;i++){MovePlayer(dt,Vector3.Zero);UpdatePickupPose(dt);up=Math.Max(up,Ends().Y);if(i==36)await Shot("scarf-fall",-1.6f);}
                Check(up>.02f,$"in a fall they lift ({up:0.00} m)");
                for(int i=0;i<150;i++){MovePlayer(dt,Vector3.Zero);UpdatePickupPose(dt);Ends();}
                Check(Ends().Length()<.06f && worst<.012f,$"standing again, they hang as before ({Ends().Length():0.000} m); never inside the back ({worst:0.000} m)");
            }
            // ---- Walking and running: feet on the ground, without sliding, bending knees.
            async Task Gait(string name,bool run,bool carry)
            {
                Input.ParseInputEvent(new InputEventKey{PhysicalKeycode=Key.Shift,Keycode=Key.Shift,Pressed=run});Input.FlushBufferedEvents();
                Stand(open+Vector3.Left*4,Mathf.Pi/2);float lowest=9,highest=0,slide=0,speed=0;float surfaceError=0;int samples=0;int still=0,steps=0;var last=new Dictionary<string,Vector3>();
                for(int i=0;i<110;i++)
                {
                    var before=player.Position;MovePlayer(dt,Vector3.Right);UpdatePickupPose(dt);if(carry)MoveFriend(dt);if(i<35){await Film(i);continue;}await Film(i);
                    speed=FlatDistance(before,player.Position)/dt;float low=9;string? foot=null;steps+=System.Numerics.BitOperations.PopCount((uint)walk.FootContacts);
                    foreach(string s in new[]{"L","R"})
                    {
                        float up=At("Foot_"+s).Y-player.Position.Y-Rest("Foot_"+s);highest=Math.Max(highest,up);
                        if(up<.012f)
                        {
                            var ankle=At("Foot_"+s);
                            var ray=PhysicsRayQueryParameters3D.Create(ankle+Vector3.Up*.16f,ankle-Vector3.Up*.5f,1,new(){player.GetRid()});
                            var floor=GetWorld3D().DirectSpaceState.IntersectRay(ray);
                            if(floor.Count>0)
                            {
                                samples++;
                                surfaceError+=Mathf.Abs(ankle.Y-((Vector3)floor["position"]).Y-Rest("Foot_"+s));
                            }
                        }
                        if(up<low){low=up;foot=s;}
                        if(up<.012f && last.TryGetValue(s,out var was) && was.Y<.012f){slide+=FlatDistance(At("Foot_"+s),was)/dt;still++;}
                        last[s]=At("Foot_"+s) with{Y=up};
                    }
                    lowest=Math.Min(lowest,low);
                    if(i==58 || i==66)await Shot(name+(i==58 ? "-1" : "-2"),1.6f);
                }
                Input.ParseInputEvent(new InputEventKey{PhysicalKeycode=Key.Shift,Keycode=Key.Shift,Pressed=false});Input.FlushBufferedEvents();
                Check(samples>0 && surfaceError/samples<.04f,$"{name} mean ankle clearance error {surfaceError/samples:0.0000} m");
                float mean=still>0 ? slide/still : 9;
                Check(lowest>-.05f && highest>.04f && highest<.50f,$"{name} at {speed:0.0} m/s: feet between {lowest:0.000} and {highest:0.000} m above the ground");
                Check(still>6 && mean<speed*.22f,$"{name}: a foot on the ground slides {mean:0.00} m/s of {speed:0.0} ({still} frames, {steps} steps)");
            }
            await Gait("walk",false,false);await Gait("run",true,false);
            // ---- Picking up, carrying and setting down the pet.
            Stand(open,0);friend.Position=open+Vector3.Back*.95f;friend.Rotation=new(0,Mathf.Pi,0);friend.ResetPhysicsInterpolation();
            float Hands(Vector3 at)=>Math.Min(At("hand.L").DistanceTo(at),At("hand.R").DistanceTo(at));
            Interact();Check(carrying,"the pet is picked up");
            float nearest=9,feet=0;
            for(int i=0;i<60;i++)
            {
                UpdatePlayerForCheck(dt);MoveFriend(dt);await Film(i);nearest=Math.Min(nearest,Hands(pickupStart+Vector3.Up*.26f));
                foreach(string s in new[]{"L","R"})feet=Math.Min(feet,At("Foot_"+s).Y-player.Position.Y-Rest("Foot_"+s));
                if(i==15)await Shot("pick-up");
            }
            // The bones are wrists: a palm is .16 m long, the pet about .20 m from its middle to its side.
            Check(nearest<.38f,$"the hands reach the pet on the ground (wrist {nearest:0.00} m from its middle)");
            Check(feet>-.05f,$"the feet do not sink while it bends down ({feet:0.000})");
            await Shot("carry",.5f);
            var held=friend.Position;float gap=Math.Max(At("hand.L").DistanceTo(held+Vector3.Up*.15f),At("hand.R").DistanceTo(held+Vector3.Up*.15f));
            Check(gap<.42f && held.Y-player.Position.Y>.25f,$"the pet is held in both hands (farther hand {gap:0.00} m, {held.Y-player.Position.Y:0.00} m up)");
            await Gait("carry-walk",false,true);
            throwForCheck=false;Interact();
            for(int i=0;i<60;i++){UpdatePlayerForCheck(dt);MoveFriend(dt);await Film(i);if(i==13)await Shot("set-down");}
            throwForCheck=null;Check(!carrying && friend.Position.Y-player.Position.Y<.15f,"the pet is set down on the ground");
            // ---- A fruit from hand to paws.
            for(int i=0;i<90;i++)MoveFriend(dt);AdapterFor(friend).CancelAction("Hero check");Stand(open,0);pet.Fullness=50;friend.Position=open+Vector3.Back*1.05f;friend.Rotation=new(0,Mathf.Pi,0);
            var fruit=new FruitTree{IsFeeder=true,Position=open+Vector3.Right};world.AddChild(fruit);heldFruit=fruit;pickingItem=false;pickupTime=1;
            bool given=false;nearest=9;
            for(int i=0;i<240 && !(given && offerTime<=0);i++)
            {
                UpdatePlayerForCheck(dt);UpdateOffering(dt);await Film(i);friendArt._PhysicsProcess(dt);
                if(offerTime>0 && !preparingGift && offerLean>.9f){nearest=Math.Min(nearest,Hands(friend.Position+Vector3.Up*.16f+Vector3.Forward*.19f));if(!given && offerTime<.08f){given=true;await Shot("offer");}}
            }
            GD.Print($"HERO_MODEL_INFO receive {MainLayer.CanReceive} fruit {MainLayer.CanAcceptFruit} using {UsingItem(friend)} act {pet.CanAct} racing {racing} arms {HandsHoldTamagochi} release {releasePose} offer {offerTime:0.00} preparing {preparingGift} lean {offerLean:0.00} candidate {offeredTamagochi!=null}");Check(given && nearest<.40f,$"the fruit is handed into the paws (wrist {nearest:0.00} m from them)");
            offerTime=thinkTime=eatTime=0;heldFruit=null;FinishOffer();if(GodotObject.IsInstanceValid(fruit))fruit.QueueFree();
            // ---- Petting.
            Stand(open,0);friend.Position=open+Vector3.Back*.85f;friend.Rotation=new(0,Mathf.Pi,0);
            PetFriend();nearest=9;
            for(int i=0;i<40;i++){UpdatePlayerForCheck(dt);friendArt._PhysicsProcess(dt);nearest=Math.Min(nearest,Hands(friend.Position+Vector3.Up*.45f));await Film(i);if(i==22)await Shot("petting");}
            Check(nearest<.40f,$"the petting hand comes to the head (nearest {nearest:0.00} m)");
            for(int i=0;i<90;i++)UpdatePlayerForCheck(dt);
            EndPetSession();
            // ---- Shaking a tree.
            if(GardenTrees.FirstOrDefault(t=>t.CanShake) is {} tree)
            {
                friend.Position=new(6,0,9);var side=(open-tree.Position) with{Y=0};Stand(tree.Position+side.Normalized()*1.5f,0);Face(tree.Position);
                shakingTree=tree;treeReachTime=TreeActionDuration;nearest=9;
                for(int i=0;i<(int)(TreeActionDuration/dt);i++)
                {
                    UpdatePlayerForCheck(dt);var trunk=tree.Position with{Y=0};
                    if(treeReachTime>0)nearest=Math.Min(nearest,Math.Max(FlatDistance(At("hand.L"),trunk),FlatDistance(At("hand.R"),trunk)));
                    await Film(i);if(i==(int)(.62f/dt))await Shot("tree",1.4f,3.1f);
                }
                Check(nearest<.58f+.18f,$"both hands take hold of the trunk (farther hand {nearest:0.00} m from its middle)");
            }
            else Check(false,"a tree to shake");
            // ---- A jump.
            Stand(open,0);verticalSpeed=6.2f;float top=0;
            for(int i=0;i<60;i++){MovePlayer(dt,Vector3.Zero);UpdatePickupPose(dt);await Film(i);top=Math.Max(top,player.Position.Y-ground);if(i==16)await Shot("jump");}
            Check(top>.6f && Mathf.Abs(player.Position.Y-ground)<.03f,$"it jumps {top:0.00} m and lands");
            // ---- The wheel brings the camera to the face and the shoulders, and back.
            Stand(open,0);
            float usual=cameraRig.Distance,usualPitch=cameraRig.Pitch;
            void Wheel(MouseButton button,int notches)
            {
                for(int i=0;i<notches;i++)_UnhandledInput(new InputEventMouseButton{ButtonIndex=button,Pressed=true});
                for(int i=0;i<90;i++)cameraRig.Follow(player.Position,dt);
            }
            Vector2 Seen(Vector3 point)=>camera.UnprojectPosition(point)/GetViewport().GetVisibleRect().Size;
            cameraRig.Yaw=0;cameraRig.Pitch=.08f;
            Wheel(MouseButton.WheelUp,40);
            var eyes=Seen((At("eye.L")+At("eye.R"))*.5f);var leftArm=Seen(At("UpperArm_L"));var rightArm=Seen(At("UpperArm_R"));var belt=Seen(At("spine"));
            float gapToFace=camera.GlobalPosition.DistanceTo((At("eye.L")+At("eye.R"))*.5f);
            Check(eyes.Y>.15f && eyes.Y<.55f && Mathf.Abs(eyes.X-.5f)<.06f && leftArm.Y<1 && rightArm.Y<1 && belt.Y>1 && gapToFace>.5f,
                $"the closest view shows the face ({eyes.Y:0.00}) and the shoulders ({leftArm.Y:0.00}), not the belt ({belt.Y:0.00}); {gapToFace:0.00} m from the eyes");
            if(DisplayServer.GetName()!="headless")
                foreach(float yaw in new[]{0f,.7f,Mathf.Pi})
                {
                    HideNameTags();cameraRig.Yaw=yaw;cameraRig.Follow(player.Position,0,true);
                    for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,$"zoom-{yaw:0.0}.png"));
                }
            var elsewhere=player.Position+Vector3.Right*4;
            cameraRig.Follow(elsewhere,0,true);
            Check(cameraRig.Portrait==0 && camera.GlobalPosition.DistanceTo(elsewhere)>2.4f,"somebody else (a race) is never filmed that close");
            cameraRig.Follow(player.Position,0,true);Wheel(MouseButton.WheelDown,60);
            Check(cameraRig.Distance==ThirdPersonCamera.Farthest && cameraRig.Portrait<.001f && Mathf.Abs(camera.Fov-65)<.1f,"the wheel takes the camera all the way back");
            cameraRig.Distance=usual;cameraRig.Pitch=usualPitch;cameraRig.Follow(player.Position,0,true);
            Stand(open,0);
            float worstKnee=0,worstChange=0,turnLift=0;
            var previous=new Dictionary<string,float>();
            for(int i=0;i<150;i++)
            {
                if(i<24)player.RotateY(Mathf.Pi/24);
                var diagonal=(Vector3.Left+Vector3.Forward).Normalized();
                MovePlayer(dt,i<30 || i>=110 ? Vector3.Zero : i<70 ? diagonal : -diagonal);
                UpdatePickupPose(dt);
                foreach(string side in new[]{"_L","_R"})
                {
                    var knee=At("LowerLeg"+side);
                    var ankle=At("Foot"+side);
                    float angle=Mathf.RadToDeg((knee-At("UpperLeg"+side)).AngleTo(ankle-knee));
                    if(i<24)turnLift=Mathf.Max(turnLift,ankle.Y-player.Position.Y-Rest("Foot"+side));
                    worstKnee=Mathf.Max(angle,worstKnee);
                    if(previous.TryGetValue(side,out float last))worstChange=Mathf.Max(worstChange,Mathf.Abs(last-angle));
                    previous[side]=angle;
                }
            }
            Check(turnLift>.015f,$"turn in place lifts a foot {turnLift:0.000} m");
            Check(worstKnee<=145.1f && worstChange<60,$"diagonal, reverse, stop: peak knee {worstKnee:0.0} degrees, peak delta {worstChange:0.0} degrees/frame");
            Stand(open,0);
            float scan=0,wait=0,narrow=0,raised=-9,hips=9;
            // The fingers: how far each closes and opens while the hero only stands there, and how fast it moves.
            Check(walk.FingerJoints==30,$"all thirty finger joints are moved, {walk.FingerJoints}");
            var widest=new float[2,5];var tightest=new float[2,5];for(int s=0;s<2;s++)for(int f=0;f<5;f++){widest[s,f]=9;tightest[s,f]=-9;}
            float quickest=0,joined=9;var before=new float[2,5];int shown=0;
            async Task Hand(string name,bool right)
            {
                if(DisplayServer.GetName()=="headless")return;
                var at=At(right ? "f_middle.01.R" : "f_middle.01.L");HideNameTags();foreach(var layer in FindChildren("*","CanvasLayer",true,false).OfType<CanvasLayer>())layer.Visible=false;
                var outward=(at-At("spine")) with{Y=0};camera.GlobalPosition=at+(outward.Normalized()*.55f+Vector3.Back.Rotated(Vector3.Up,player.Rotation.Y)*.75f).Normalized()*.55f+Vector3.Up*.08f;camera.LookAt(at);
                for(int k=0;k<3;k++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,name+".png"));
            }
            walk.ClearSupport();
            for(int i=0;i<1490;i++)
            {
                UpdatePlayerForCheck(dt);
                for(int s=0;s<2;s++)for(int f=0;f<5;f++)
                {
                    float now=walk.FingerBend(s==1,f);if(i>10)quickest=Mathf.Max(quickest,Mathf.Abs(now-before[s,f]));before[s,f]=now;
                    widest[s,f]=Mathf.Min(widest[s,f],now);tightest[s,f]=Mathf.Max(tightest[s,f],now);
                }
                if(shown==0 && i>60){shown=1;await Hand("hand-loose",false);}
                if(shown==1 && walk.FingerBend(false,1)<-.18f){shown=2;await Hand("hand-open",false);}
                if(shown==2 && walk.FingerBend(false,1)>.5f && walk.FingerBend(false,4)<.45f){shown=3;await Hand("hand-closing",false);}
                if(shown==3 && walk.FingerBend(false,4)>.66f){shown=4;await Hand("hand-fist",false);}
                if(shown==4 && walk.ScanWeight>.97f){shown=5;await Hand("hand-shade",true);}
                if(shown==5 && walk.WaitingWeight>.97f && i%8==0){shown=6;await Hand("hand-hip",true);}
                if(walk.ScanWeight>.8f && walk.BlinkClosure<.01f)narrow=Mathf.Max(narrow,walk.LidAmount);
                if(i>=390 && i<720 && i%2==0 && OS.HasEnvironment("MORI_LID_FILM") && DisplayServer.GetName()!="headless")
                {
                    var point=(At("eye.L")+At("eye.R"))*.5f-Vector3.Up*.03f;
                    camera.GlobalPosition=point+new Vector3(.175f,.013f,.61f);
                    camera.LookAt(point);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,$"scan-{(i-390)/2:000}.png"));
                }
                if(i>=390 && i<690 || i>=1350)await Film(i);
                if(scan<.95f && walk.ScanWeight>=.95f)await Shot("scan",.38f);
                if(wait<.95f && walk.WaitingWeight>=.95f){await Shot("waiting",.38f);await Shot("waiting-side",2.4f);await Shot("waiting-back",-6);}
                if(walk.WaitingWeight>.95f)
                    foreach(string side in new[]{"L","R"})
                    {
                        raised=Mathf.Max(raised,At("hand."+side).Y-At("UpperArm_"+side).Y);
                        hips=Mathf.Min(hips,Mathf.Abs(At("hand."+side).X-At("spine").X)-Mathf.Abs(At("UpperLeg_"+side).X-At("spine").X));
                    }
                scan=Mathf.Max(scan,walk.ScanWeight);
                wait=Mathf.Max(wait,walk.WaitingWeight);
            }
            Check(narrow>.26f && narrow<.5f,$"scan narrows lids independently of blinking: {narrow:0.00}");
            bool live=true;for(int s=0;s<2;s++)for(int f=0;f<5;f++){live&=tightest[s,f]>.45f && widest[s,f]<0;joined=Mathf.Min(joined,tightest[s,f]-widest[s,f]);}
            Check(live && quickest<.12f,$"while waiting every finger opens and closes (range at least {joined:0.00}) without a jerk ({quickest:0.000} a frame)");
            Check(scan>.95f && wait>.95f && walk.WaitingWeight>.8f,"both long idle variations play");
            Check(raised<-.08f && hips>.04f,$"while waiting the hands rest on the hips: {-raised:0.00} m under the shoulders, {hips:0.00} m outside the legs");
            for(int i=0;i<15;i++){MovePlayer(dt,Vector3.Right);UpdatePickupPose(dt);}
            Check(walk.ScanWeight==0 && walk.WaitingWeight==0,"movement clears idle");
            Stand(open,0);
            int left=bones.FindBone("eye.L"),right=bones.FindBone("eye.R");
            if(OS.HasEnvironment("MORI_PORTRAIT") && DisplayServer.GetName()!="headless")
            {
                foreach(float angle in new[]{0f,42f,86f})
                {
                    var point=(At("eye.L")+At("eye.R"))*.5f-Vector3.Up*.035f-Vector3.Back*.035f;
                    camera.GlobalPosition=point+Vector3.Back.Rotated(Vector3.Up,Mathf.DegToRad(angle))*.64f;
                    camera.LookAt(point);
                    for(int tick=0;tick<3;tick++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,$"portrait-{angle}.png"));
                }
            }
            var startEye=bones.GetBonePoseRotation(left);
            float peak=0,closed=0;
            for(int i=0;i<300;i++)
            {
                UpdatePlayerForCheck(dt);
                peak=Mathf.Max(peak,startEye.AngleTo(bones.GetBonePoseRotation(left)));
                closed=Mathf.Max(closed,walk.BlinkClosure);
                if(i%2==0 && OS.HasEnvironment("MORI_EYE_FILM") && DisplayServer.GetName()!="headless")
                {
                    var point=(At("eye.L")+At("eye.R"))*.5f;
                    camera.GlobalPosition=point+Vector3.Back*.44f;
                    camera.LookAt(point);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,$"eyes-{i/2:000}.png"));
                }
            }
            Check(peak>.04f && peak<.6f && closed>.95f,$"gaze excursion {peak:0.000} rad, blink {closed:0.00}");
            walk.ClearSupport();
            Check(new[]{left,right}.All(i=>bones.GetBonePoseRotation(i).AngleTo(bones.GetBoneRest(i).Basis.GetRotationQuaternion())<.002f)
                && walk.BlinkClosure==0,"both eyes reset on scene change");
            File.WriteAllLines(Path.Combine(directory,"hero-model.txt"),failures.Prepend($"passed {passed}, failed {failures.Count}"));
            if(failures.Count>0)throw new Exception(string.Join("; ",failures));
            GD.Print("HERO_MODEL_OK "+passed);GetTree().Quit();
        }
        catch(Exception ex){GD.PushError("HERO_MODEL_FAILED: "+ex);GetTree().Quit(1);}
    }
    // For pictures: the names over the pets, with the plate behind the text.
    private void HideNameTags()
    {
        foreach(var body in GetTree().Root.FindChildren("*","CharacterBody3D",true,false).OfType<CharacterBody3D>())
            foreach(var tag in body.FindChildren("*","Label3D",true,false).OfType<Label3D>())
                foreach(var part in tag.GetParent().GetChildren().OfType<VisualInstance3D>())part.Layers=0;
    }
    private void UpdatePlayerForCheck(float dt){MovePlayer(dt,Vector3.Zero);UpdatePickupPose(dt);}
}
