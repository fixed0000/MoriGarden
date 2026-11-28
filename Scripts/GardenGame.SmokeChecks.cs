using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;
public partial class GardenGame
{
    private void RunSmokeChecks()
    {
        var start=friend.Position; float firstWalk=0; var last=start;
        for (int i=0;i<240;i++) { MoveFriend(1f/60); firstWalk+=FlatDistance(last,friend.Position); last=friend.Position; }
        if (firstWalk<.4f)
            throw new Exception($"Mori first walk: {start}/{friend.Position}, target={wanderTarget}, speed={chaoMotion.GroundSpeed}, blocked={chaoMotion.BlockedTime}, air={chaoMotion.Airborne}, yaw={friend.Rotation.Y}, time={wanderTime}, hit={friend.MoveAndCollide(Vector3.Left*.1f,testOnly:true)?.GetCollider()}, normal={friend.MoveAndCollide(Vector3.Left*.1f,testOnly:true)?.GetNormal()}");
        var fruit=world.GetChildren().OfType<FruitTree>().First(tree=>tree.IsFeeder);
        var hungryTaster=new PetState { Fullness=18,Glutton=true };
        var tasterMeal=new FruitMeal();
        tasterMeal.Begin(fruit,new PetState { Fullness=75 },fruit.FruitPosition);
        float slowMeal=tasterMeal.Duration;
        tasterMeal.Begin(fruit,hungryTaster,fruit.FruitPosition);
        if (tasterMeal.Duration>=slowMeal) throw new Exception("Hunger and appetite did not speed up eating");
        tasterMeal.Advance(.9f,fruit,hungryTaster,friendArt,fruit.FruitPosition);
        if (fruit.Bites!=0) throw new Exception("Fruit shrank before the first chewing animation ended");
        tasterMeal.Advance(tasterMeal.Remaining-.1f,fruit,hungryTaster,friendArt,fruit.FruitPosition);
        if (fruit.Bites!=3 || hungryTaster.Care!=0)
            throw new Exception("Fruit was not kept through the third bite");
        tasterMeal.Advance(.15f,fruit,hungryTaster,friendArt,fruit.FruitPosition);
        if (fruit.Bites!=4 || hungryTaster.Care!=1)
            throw new Exception("The fourth bite did not finish the meal");
        fruit.Regrow();
        var swimCheck=new ChaoMotion();
        var shoreSwimmer=new PetState { Swim=250 };
        friend.Position=new(-2,0,-8.05f);
        for (int i=0;i<80;i++) swimCheck.Step(friend,Vector3.Forward*3,shoreSwimmer,false,true,1f/60,true,out _);
        if (Mathf.Abs(friend.Position.X+2)<.30f)
            throw new Exception("Swimming Chao got stuck against the ledge");
        foreach (var radial in new[]{Vector3.Back,Vector3.Left,Vector3.Right})
        {
            swimCheck.Reset();
            friend.Position=GardenArt.Pond+radial*(GardenArt.PondRadius-.25f);
            int transitions=0;
            bool wet=true;
            for (int i=0;i<3200 && (wet || FlatDistance(friend.Position,GardenArt.SwimExit)>.25f);i++)
            {
                var path=GardenArt.SwimExit-friend.Position; path.Y=0;
                swimCheck.Step(friend,path,shoreSwimmer,false,wet,1f/60,true,out _);
                bool nextWet=swimCheck.IsSwimmingAt(friend.Position);
                if (wet!=nextWet) transitions++;
                wet=nextWet;
            }
            if (transitions!=1 || wet || FlatDistance(friend.Position,GardenArt.SwimExit)>.25f)
                throw new Exception($"Chao could not leave the pond smoothly from {radial}: {friend.Position} ({transitions} transitions)");
        }
        var novice=new PetState();
        foreach (var entry in new[]{GardenArt.Pond+Vector3.Left*10,new Vector3(-1.55f,-.15f,-2.79f),
            GardenArt.Pond+Vector3.Back*11})
        {
            swimCheck.Reset();
            friend.Position=entry;
            float deepest=FlatDistance(entry,GardenArt.Pond);
            int struggleFrames=0;
            while (struggleFrames<7200 && (swimCheck.IsSwimmingAt(friend.Position) || swimCheck.LeavingPond))
            {
                bool wet=swimCheck.IsSwimmingAt(friend.Position);
                swimCheck.Step(friend,Vector3.Forward,novice,false,wet,1f/60,true,out _);
                if (wet) deepest=Mathf.Min(deepest,FlatDistance(friend.Position,GardenArt.Pond));
                struggleFrames++;
            }
            if (struggleFrames==7200 || deepest>8 || FlatDistance(friend.Position,GardenArt.SwimExit)>.40f)
                throw new Exception($"Novice Chao did not explore deep water and reach dry shore from {entry}: {friend.Position}, deepest radius {deepest}, {struggleFrames/60}s");
        }
        player.Position=new(8,0,6);
        friend.Position=new(9,0,6);
        Face(friend.Position);
        heldFruit=fruit;
        UpdateOffering(1f/60);
        if (offerTime<=0) throw new Exception("Fruit handoff did not begin");
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=Key.W,Keycode=Key.W,Pressed=true });
        Input.FlushBufferedEvents();
        var before=player.Position;
        MovePlayer(.05f);
        UpdateOffering(1f/60);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=Key.W,Keycode=Key.W,Pressed=false });
        Input.FlushBufferedEvents();
        if (offerTime>0 || heldFruit!=fruit || !moriFruitReaction.IsConfused || FlatDistance(before,player.Position)<.03f)
            throw new Exception("Walking away did not keep the fruit and confuse the Chao");
        Face(friend.Position);
        UpdateOffering(1f/60);
        if (offerTime<=0) throw new Exception("Chao did not resume the handoff when the player turned back");
        offerTime=0;
        FinishOffer();
        moriFruitReaction.Interrupt(friendArt);
        heldFruit=null; fruit.Regrow();
        var reaction=new FruitReaction();
        var hungry=new PetState { Fullness=20,Crybaby=true,Bond=2 };
        var run=new ChaoMotion();
        friend.Position=new(8,0,6);
        var carrier=new Vector3(12,0,6);
        bool noticed=false;
        for (int i=0;i<2700 && hungry.Bond==2;i++)
        {
            reaction.Step(friend,friendArt,hungry,run,carrier,1f/60);
            noticed|=friendArt.GetNode<EmotionOrb>("MoodOrb").CurrentGlyph=="!";
        }
        reaction.Step(friend,friendArt,hungry,run,carrier,1f/60);
        if (!noticed || hungry.Bond!=1 || FlatDistance(friend.Position,carrier)>1.35f ||
            friendArt.GetNodeOrNull<Node3D>("Tears") is not { Visible:true })
            throw new Exception($"Hungry Chao reaction: noticed={noticed}, bond={hungry.Bond}, at={friend.Position}, tears={friendArt.GetNodeOrNull<Node3D>("Tears")?.Visible}, airborne={run.Airborne}, hit={friend.MoveAndCollide(Vector3.Right*.1f,testOnly:true)?.GetCollider()}, normal={friend.MoveAndCollide(Vector3.Right*.1f,testOnly:true)?.GetNormal()}");
        reaction.Interrupt(friendArt);
        friend.Position=new(9,0,6);
        player.Position=new(8,0,6);
        Face(friend.Position);
        float originalJoy=pet.Joy, originalFullness=pet.Fullness;
        pet.Fullness=20;
        heldFruit=fruit;
        moriFruitReaction.Step(friend,friendArt,pet,chaoMotion,player.Position,1f/60);
        moriFruitReaction.Step(friend,friendArt,pet,chaoMotion,player.Position+Vector3.Left*2,1f/60);
        for (int i=0;i<280;i++)
            moriFruitReaction.Step(friend,friendArt,pet,chaoMotion,player.Position+Vector3.Left*2,1f/60);
        if (pet.Joy!=originalJoy || !moriFruitReaction.AnticipatesFruit)
            throw new Exception("Chao reacted negatively before five seconds");
        for (int i=0;i<190;i++) UpdateOffering(1f/60);
        if (eatTime<=0 || friendArt.FindChild("Heart",true,false) is not MeshInstance3D { Visible:true })
            throw new Exception("Chao did not welcome the returning fruit");
        RunOfferCheck();
        pet.Joy=originalJoy; pet.Fullness=originalFullness;
        pet.Bond--; pet.Care--; pet.Stamina-=2;
        var secondRest=new ChaoRest { Spaces=bedSpaces };
        moriRest.Request(ChaoRest.Bed+Vector3.Back*1.9f);
        secondRest.Request(ChaoRest.Bed+Vector3.Back*1.9f);
        if (bedSpaces.Count!=2) throw new Exception("Two Chao reserved the same bed space");
        moriRest.Cancel(); moriLeisure.Cancel(friendArt);
        secondRest.Cancel();
        foreach (float height in new[]{.9f,2.4f,3.3f})
            foreach (float across in new[]{-1.18f,0,1.18f})
            {
                Vector3 entrance=ZoneArt.GardenLobbyGate+new Vector3(across,height,.015f);
                var probe=PhysicsRayQueryParameters3D.Create(entrance+Vector3.Back*2.5f,entrance,1);
                if (GetWorld3D().DirectSpaceState.IntersectRay(probe).Count>0)
                    throw new Exception("Something blocks the front of the garden gate");
            }
        var balconyMotion=new ChaoMotion();
        var climber=new PetState { Run=120,Fly=20,Power=130 };
        friend.Position=new(1.6f,0,-9.4f);
        bool reachedRail=false, jumpedRail=false;
        float balconyPeak=0;
        for (int i=0;i<2400 && !jumpedRail;i++)
        {
            var goal=balconyMotion.CliffTarget(friend.Position,1f/60,i==0);
            if (goal==null) break;
            var offset=goal.Value-friend.Position; offset.Y=0;
            balconyMotion.Step(friend,offset,climber,false,false,1f/60,true,out _);
            balconyPeak=Math.Max(balconyPeak,friend.Position.Y);
            if (friend.Position.Y is >5.85f and <7.36f &&
                FlatDistance(friend.Position,(GardenArt.BalconyRampStart+GardenArt.BalconyRampEnd)*.5f)<.62f &&
                balconyMotion.Airborne)
                throw new Exception($"Chao jumped while walking up the balcony ramp at {friend.Position}, toward {goal}");
            if (friend.Position.Y>=GardenArt.BalconyRail.Y-.12f &&
                FlatDistance(friend.Position,GardenArt.BalconyRail)<.40f) reachedRail=true;
            if (reachedRail && friend.Position.Z>GardenArt.BalconyRail.Z+.45f &&
                balconyMotion.Airborne) jumpedRail=true;
        }
        if (!jumpedRail) throw new Exception($"Chao did not climb and jump from the balcony rail: {friend.Position}, peak {balconyPeak}");
        player.Position=ZoneArt.MachineStep;
        Interact();
        if (machinePanel.Visible || !machineOpening)
            throw new Exception("Machine menu appeared before the hatch opened");
        for (int i=0;i<40 && !machineOpen;i++) UpdateMachineLoad(1f/60);
        if (!machineOpen || !renameButton.Disabled || machinePet!=null || !machineChime.Playing)
            throw new Exception("Empty machine did not open with disabled actions and a chime");
        CloseMachine();
        var toy=world.GetNode<ToyCar>("ToyCar");
        friend.Position=toy.Position-Vector3.Back*.40f;
        var preference=new PetState { LikesToyCars=false };
        if (toy.Use(friend,friendArt,preference,out _))
            throw new Exception("Chao played with a toy it does not like");
        preference.LikesToyCars=true;
        if (!toy.Use(friend,friendArt,preference,out _))
            throw new Exception("Chao could not play with a toy it likes");
        toy.Advance(5);
        if (toy.PlayPose(friend,friendArt) || (toy.Position-friend.Position).Dot(Vector3.Back)<.45f ||
            Mathf.Abs(toy.Position.Y-friend.Position.Y)>.07f)
            throw new Exception("Chao did not leave the toy on the ground in front");
        player.Position=new(7,0,6);
        friend.Position=new(8,0,6);
        Face(friend.Position);
        pet.LikesToyCars=false;
        heldToy=toy;
        UpdateOffering(1f/60);
        player.Rotation+=Vector3.Up*Mathf.Pi;
        UpdateOffering(1f/60);
        if (offerTime>0 || heldToy!=toy || !moriFruitReaction.IsConfused)
            throw new Exception("Turning away did not cancel the toy handoff");
        moriFruitReaction.Interrupt(friendArt);
        Face(friend.Position);
        UpdateOffering(1f/60);
        for(int i=0;i<180 && preparingGift;i++) UpdateOffering(1f/60);
        for (int i=0;i<37;i++) UpdateOffering(1f/60);
        if (offerLean<.7f || offerTime<=0 || heldToy.Position.DistanceTo(HandPosition())>.015f ||
            heldToy.Position.DistanceTo(friend.Position+Vector3.Up*.16f)>.60f)
            throw new Exception($"The item did not follow the avatar's hands to the Chao: {heldToy.Position} / {friend.Position}");
        for (int i=0;i<25;i++) UpdateOffering(1f/60);
        if (thinkTime<=0 || heldToy!=toy || friendArt.GetNode<EmotionOrb>("MoodOrb").CurrentGlyph!="?")
            throw new Exception("Chao did not think about the toy before rejecting it");
        RunOfferCheck();
        if (heldToy!=null || toy.CanPickUp) throw new Exception("Rejected toy was not thrown");
        for (int i=0;i<150;i++) toy.Advance(1f/60);
        if (!toy.CanPickUp) throw new Exception("Rejected toy could not be picked back up");
        pet.LikesToyCars=true; pet.Fun=30;
        heldToy=toy; RunOfferCheck();
        if (heldToy!=null || pet.Fun<=30 || !toy.PlayPose(friend,friendArt))
            throw new Exception("Chao did not play with the offered toy");
        toy.Advance(5);
        var rejectedFruit=world.GetChildren().OfType<FruitTree>().First(tree=>tree.IsFeeder);
        heldFruit=rejectedFruit; pet.Fullness=100;
        for (int i=0;i<170;i++) UpdateOffering(1f/60);
        if (heldFruit!=rejectedFruit || rejectedFruit.Bites!=0 || eatTime<=0)
            throw new Exception("A full Chao skipped the slow chewing animation");
        RunOfferCheck();
        if (heldFruit!=null || upsetTime<=0 || rejectedFruit.HasFruitOnGround ||
            rejectedFruit.Bites>1 || (rejectedFruit.FruitPosition-friend.Position).Dot(friend.GlobalBasis.Z)>=0)
            throw new Exception("Full Chao did not throw away the fruit with an upset reaction");
        rejectedFruit.Regrow();
        pet.Fullness=72; upsetTime=0;
        var age=new PetState { AgeSeconds=2*PetState.SecondsPerChaoYear+1 };
        if (age.AgeYears!=2) throw new Exception("Chao age conversion failed");
        float splashBeat=0;
        SwimAudio.Paddle(mainSwimSound,1f/60,true,ref splashBeat);
        if (!mainSwimSound.Playing || splashBeat<=0)
            throw new Exception("Swimming did not trigger a splash sound");
        var bonusEgg=world.GetChildren().OfType<GardenEgg>().First();
        bonusEgg.Hold(bonusEgg.Position+Vector3.Up*.7f,true,5.1f);
        bonusEgg.Release(Vector3.Zero,false);
        for(int i=0;i<180 && bonusEgg.InFlight;i++) UpdateEggs(1f/60);
        UpdateUi();
        if (!details.Visible || bonusEgg.Chao==null || !formLabel.Text.Contains(bonusEgg.Chao.Name))
            throw new Exception("Hatchling did not get its card");
        player.Position=bonusEgg.Position+Vector3.Right*.8f;
        Interact();
        if (heldEgg!=bonusEgg) throw new Exception("Could not pick up the hatchling");
        UpdatePickupPose(PickupDuration);
        player.Position=ZoneArt.MachineStep+Vector3.Up*.13f;
        for(int i=0;i<90 && !machineOpen;i++) UpdateMachineLoad(1f/60);
        if (!machineOpen || machinePet!=bonusEgg.Chao) throw new Exception("Machine did not accept the hatchling");
        RenameChao("Pebble");
        if (bonusEgg.Chao.Name!="Pebble" || machineOpen) throw new Exception("Machine did not rename the hatchling");
        bonusEgg.Park(ChaoRest.Bed+Vector3.Up*.85f);
        bonusEgg.Release(Vector3.Zero,false);
        for (int i=0;i<120 && bonusEgg.InFlight;i++) bonusEgg.Advance(1f/60);
        if (bonusEgg.InFlight || bonusEgg.Position.Y<.39f)
            throw new Exception("Placed Chao clipped through the cushion");
        bonusEgg.Park(ZoneArt.ChaoMachine+Vector3.Back*2.5f);
        foreach (string color in new[]{"Black","Yellow"})
        {
            var sample=new GardenEgg { Data=new GardenEggState { Color=color,Hatched=true } };
            world.AddChild(sample);
            foreach (string part in new[]{"Body_2","FootL","PaddleR","Center_Mouth"})
                if (sample.FindChild(part,true,false) is not MeshInstance3D mesh ||
                    mesh.MaterialOverride is not StandardMaterial3D paint || paint.AlbedoColor!=GardenEgg.Pigment(color))
                    throw new Exception($"{color} Chao did not color {part}");
            if (sample.FindChild("Left_Eye",true,false) is not MeshInstance3D eye ||
                eye.MaterialOverride!=null || (color=="Black" && eye.GetChildCount()==0))
                throw new Exception($"{color} Chao did not preserve its eye material and contrast");
            if (sample.FindChild("Wings",true,false) is not MeshInstance3D wings || wings.MaterialOverride!=null)
                throw new Exception($"{color} Chao wings lost their original material");
            if (color=="Black" && sample.FindChild("FootL",true,false) is Node3D foot)
            {
                var rest=foot.Position;
                ImportedChao.Gait(sample.Art,Mathf.Pi*.5f,true,false);
                if (foot.Position.DistanceTo(rest)<.02f)
                    throw new Exception("Black Chao foot did not stride");
            }
            world.RemoveChild(sample);
            sample.QueueFree();
        }
        if (!bonusEgg.Data.Hatched) throw new Exception("Garden egg did not hatch after being rocked and set down");
        var testRock=new Node3D();
        AddChild(testRock);
        ZoneArt.Solid(testRock,new(-1,.85f,8),new(1.3f,1.7f,.4f),stone:true);
        var tossed=new GardenEgg { Data=new GardenEggState(),Position=new(-1,.55f,9.4f) };
        world.AddChild(tossed);
        tossed.Release(Vector3.Forward*5,true);
        for(int i=0;i<180 && tossed.InFlight;i++) tossed.Advance(1f/60);
        if (!tossed.Data.Hatched) throw new Exception("Egg did not hatch after hitting stone");
        tossed.QueueFree();
        friend.Position=new(-1,.55f,9.4f);
        throwVelocity=Vector3.Forward*5;
        moriInFlight=true;
        float joyBefore=pet.Joy;
        for(int i=0;i<180 && moriInFlight;i++) MoveFriend(1f/60);
        if (upsetTime<=0 || pet.Joy>=joyBefore ||
            friendArt.FindChild("MoodOrb",true,false) is not EmotionOrb)
            throw new Exception("Mori did not react to the stone impact");
        upsetTime=0;
        RemoveChild(testRock);
        testRock.QueueFree();
        friend.Position=new(-13.6f,2,-14.5f);
        throwVelocity=Vector3.Forward*8;
        moriInFlight=true;
        for(int i=0;i<180 && moriInFlight;i++) MoveFriend(1f/60);
        if (upsetTime<=0 || friend.Position.Z < -18.1f)
            throw new Exception($"Waterfall solid wall did not stop a thrown Chao: {friend.Position}, upset={upsetTime}");
        upsetTime=0;
        string editorDirectory=System.IO.Path.GetDirectoryName(savePath)!;
        var bridge=new ChaoEditorBridge(editorDirectory);
        bridge.Poll(new Dictionary<string,PetState> { ["main"]=pet,[bonusEgg.Data.Id]=bonusEgg.Chao },true);
        using (var json=System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(
            System.IO.Path.Combine(editorDirectory,"chao-editor-state.json"))))
        {
            var session=json.RootElement.GetProperty("session").GetString();
            if (json.RootElement.GetProperty("chao").GetArrayLength()!=2)
                throw new Exception("Editor roster omitted the hatchling");
            System.IO.File.WriteAllText(System.IO.Path.Combine(editorDirectory,"chao-editor-request.json"),
                System.Text.Json.JsonSerializer.Serialize(new { session,id="smoke",target=bonusEgg.Data.Id,patch=new { Joy=77.5f },statistics=new { Swim=new { Grade=2,Level=12,Points=345,Progress=25 } } }));
            var edited=bridge.Poll(new Dictionary<string,PetState> { ["main"]=pet,[bonusEgg.Data.Id]=bonusEgg.Chao },true);
            if (edited==null || edited.Swim!=345 || edited.Joy!=77.5f || pet.Swim==345 || bridge.EditedTarget!=bonusEgg.Data.Id)
                throw new Exception("Live editor patch failed");
        }
        var motionCheck=new ChaoMotion();
        var gaitCheck=new PetState { Run=750 };
        friend.Position=new(8,.01f,0); friend.Rotation=new(0,Mathf.Pi/2,0);
        for (int i=0;i<75;i++) motionCheck.Step(friend,Vector3.Right*12,gaitCheck,true,false,1f/60,true,out _);
        if (!motionCheck.Sprinting) throw new Exception("High Run Chao did not accelerate into a sprint");
        motionCheck.Reset();
        friend.Position=new(-2,.82f,-10); friend.Rotation=new(0,Mathf.Pi,0);
        for (int i=0;i<600;i++)
        {
            var goal=new Vector3(-2,0,-12.7f)-friend.Position; goal.Y=0;
            motionCheck.Step(friend,goal,new PetState(),false,false,1f/60,true,out _);
        }
        if (friend.Position.Y<1.54f) throw new Exception($"Chao did not jump onto the cliff ledge: {friend.Position}");
        motionCheck.Reset();
        friend.Position=new(8,2.5f,0);
        bool hardLanding=false;
        for (int i=0;i<120 && !hardLanding;i++)
            motionCheck.Step(friend,Vector3.Zero,gaitCheck,false,false,1f/60,true,out hardLanding);
        if (!hardLanding || !motionCheck.Recover(friendArt,.1f))
            throw new Exception("Tall fall did not trigger a tumble");
        motionCheck.Reset();
        friend.Position=new(8,2.5f,0);
        gaitCheck.Fly=300;
        motionCheck.Step(friend,Vector3.Right*3,gaitCheck,false,false,1f/60,true,out _);
        if (motionCheck.Flying || friend.Position.Y>=2.5f)
            throw new Exception("Falling Chao floated instead of descending");
        motionCheck.Reset();
        friend.Position=new(-2,.77f,-8.50f); friend.Rotation=Vector3.Zero;
        for (int i=0;i<25 && !motionCheck.Airborne;i++)
            motionCheck.Step(friend,Vector3.Back*2,new PetState(),false,false,1f/60,true,out _);
        if (!motionCheck.Airborne || friend.Position.Y<=.77f)
            throw new Exception($"Chao stepped off a high ledge without jumping: {friend.Position}");
        float headingBefore=friend.Rotation.Y;
        for (int i=0;i<10;i++)
            motionCheck.Step(friend,Vector3.Right*3,new PetState(),false,false,1f/60,true,out _);
        if (!motionCheck.Airborne || Mathf.Abs(Mathf.AngleDifference(headingBefore,friend.Rotation.Y))>.05f)
            throw new Exception("Chao turned during a jump");
        bool descended=false, bounced=false;
        for (int i=0;i<150 && motionCheck.Airborne;i++)
        {
            float beforeLanding=friend.Position.Y;
            motionCheck.Step(friend,Vector3.Right*3,new PetState(),false,false,1f/60,true,out _);
            if (friend.Position.Y<beforeLanding-.005f) descended=true;
            if (descended && friend.Position.Y>beforeLanding+.005f) bounced=true;
        }
        if (bounced || !motionCheck.IsSwimmingAt(friend.Position))
            throw new Exception("Chao did not start swimming on entering the pond");
        var dryLedge=new Node3D();
        world.AddChild(dryLedge);
        ZoneArt.Solid(dryLedge,new(10,.4f,0),new(1,.8f,1));
        motionCheck.Reset();
        friend.Position=new(10,.77f,.38f);
        descended=bounced=false;
        for (int i=0;i<100;i++)
        {
            float beforeLanding=friend.Position.Y;
            motionCheck.Step(friend,Vector3.Back*2,new PetState(),false,false,1f/60,true,out _);
            if (friend.Position.Y<beforeLanding-.005f) descended=true;
            if (descended && friend.Position.Y>beforeLanding+.005f) bounced=true;
        }
        if (!bounced) throw new Exception("Dry landing did not produce a small rebound");
        dryLedge.QueueFree();
        // Интеграционная проверка настоящей сцены в отдельном тестовом сохранении.
        player.Position = kitchen; friend.Position = kitchen + Vector3.Right;
        Face(friend.Position);
        float oldFood = pet.Fullness;
        Interact();
        if (heldFruit?.IsFeeder!=true) throw new Exception("Feeder fruit is not usable");
        RunOfferCheck();
        if (pet.Fullness <= oldFood) throw new Exception("Automatic feeding did not work");
        PetFriend();
        if (pet.Care != 2) throw new Exception("Petting did not work");
        if (camera.Projection != Camera3D.ProjectionType.Perspective) throw new Exception("Not third person perspective");
        cameraRig.Yaw = Mathf.Pi/2;
        if (cameraRig.RelativeDirection(new(0,-1)).X > -.99f) throw new Exception("Movement not relative to camera");
        cameraRig.Yaw = 0;
        // Поднять питомца и пройти через выход без нажатия кнопки перехода.
        player.Position = new(0,0,0); friend.Position = new(1,0,0); Interact();
        if (!carrying) throw new Exception("Pickup failed");
        UpdateUi();
        if (!details.Visible) throw new Exception("Pickup did not open Mori stats");
        Vector3 liftedFrom = friend.Position;
        UpdatePickupPose(.29f);
        MoveFriend(.02f);
        if (playerArt.Position.Y>=-.05f) throw new Exception("Pickup did not begin with a crouch");
        UpdatePickupPose(.23f);
        MoveFriend(.02f);
        if (friend.Position.Y<=liftedFrom.Y+.12f) throw new Exception("Pickup did not animate the lift");
        player.Position = ZoneArt.GardenLobbyGate; portalCooldown = 0; CheckPortals();
        if (transition < 0) throw new Exception("Portal did not trigger by walking");
        AdvanceTransition(.36f); AdvanceTransition(.36f);
        if (zone != GardenZone.Lobby || !friend.Visible || !carrying || pet.Care != 2) throw new Exception("Lobby transition lost pet");
        CheckPortals();
        if (transition >= 0) throw new Exception("Portal bounced on arrival");
        player.Position=ZoneArt.PlazaShop;
        carrying=false;
        pet.Stars=3;
        int eggsBefore=pet.GardenEggs.Count;
        Interact();
        if (!shopOpen) throw new Exception("Egg Shop did not open");
        _UnhandledKeyInput(new InputEventKey { PhysicalKeycode=Key.Right,Pressed=true });
        _UnhandledKeyInput(new InputEventKey { PhysicalKeycode=Key.Enter,Pressed=true });
        if (pet.Stars!=0 || pet.GardenEggs.Count!=eggsBefore+1 || pet.GardenEggs[^1].Color!="Red")
            throw new Exception("Egg Shop purchase failed");
        _UnhandledKeyInput(new InputEventKey { PhysicalKeycode=Key.Escape,Pressed=true });
        carrying=true;

        player.Position = ZoneArt.PlazaStadiumPad; portalCooldown = 0; CheckPortals();
        AdvanceTransition(.36f); AdvanceTransition(.36f);
        if (zone != GardenZone.Stadium) throw new Exception("Stadium entrance failed");
        carrying = false;
        CheckStadium();
        carrying = true; SwitchZone(GardenZone.Garden); carrying = false;
        cameraRig.Yaw = 0;
        player.Position = bed;
        _UnhandledKeyInput(new InputEventKey { PhysicalKeycode = Key.R, Pressed = true });
        if (!moriRest.Requested || sleeping) throw new Exception("Rest command teleported Mori");
        friend.Position=bed+Vector3.Back*1.9f;
        moriRest.Cancel(); moriLeisure.Cancel(friendArt); moriRest.Request(friend.Position);
        for(int i=0;i<650 && !sleeping;i++) MoveFriend(1f/60);
        if (!sleeping || friend.Position.Y<.40f) throw new Exception("Mori did not walk onto the bed");
        pet.Energy=100;
        for(int i=0;i<60;i++) MoveFriend(1f/60);
        if (!sleeping || napRemaining<ChaoRest.MinimumSleep-1.1f ||
            Mathf.Abs(friendArt.GlobalBasis.Y.Normalized().Dot(Vector3.Up))>.02f)
            throw new Exception("Mori did not settle into a full nap on the bed");
        _UnhandledKeyInput(new InputEventKey { PhysicalKeycode = Key.Q, Pressed = true });
        if (!sleeping || following) throw new Exception("Low bond should not wake Mori");
        pet.Bond = PetState.CallBondThreshold;
        _UnhandledKeyInput(new InputEventKey { PhysicalKeycode = Key.Q, Pressed = true });
        if (sleeping || !following) throw new Exception("Wake key failed at high bond");
        for(int i=0;i<120;i++) MoveFriend(1f/60);
        _UnhandledKeyInput(new InputEventKey { PhysicalKeycode = Key.Escape, Pressed = true });
        if (!paused) throw new Exception("Pause key failed");
        player.Position = new(0,0,5);
        var oldPosition = player.Position;
        _Process(.1);
        if (player.Position != oldPosition) throw new Exception("Pause changed position");
        _UnhandledKeyInput(new InputEventKey { PhysicalKeycode = Key.Escape, Pressed = true });
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.W, Keycode = Key.W, Pressed = true });
        Input.FlushBufferedEvents();
        MovePlayer(.2f);
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.W, Keycode = Key.W, Pressed = false });
        Input.FlushBufferedEvents();
        if (player.Position.Z >= oldPosition.Z) throw new Exception("Keyboard movement failed");
        _UnhandledKeyInput(new InputEventKey { PhysicalKeycode = Key.Space, Pressed = true });
        MovePlayer(.1f);
        if (player.Position.Y <= 0) throw new Exception("Jump failed");
        for (int i=0;i<20;i++) MovePlayer(.1f);
        if (Mathf.Abs(player.Position.Y) > .025f) throw new Exception("Jump did not land");
        Save(); var loaded = SaveStore.Load(savePath, out _);
        if (loaded.Stars != pet.Stars || loaded.Name!=pet.Name) throw new Exception("Save failed");
        pet = new PetState { Care = 10 };
        if (!pet.Evolve() || pet.Form != "bloom") throw new Exception("Evolution failed");
        var tree = world.GetChildren().OfType<FruitTree>().First(t=>!t.IsFeeder);
        player.Position = tree.Position - Vector3.Right*1.5f;
        friend.Position = tree.FruitPosition;
        pet.Fullness = 50;
        Interact();
        for (int i=0;i<90;i++) { UpdatePickupPose(1f/60); tree.UpdateFruit(1f/60); }
        if (tree.HasFruitOnGround || tree.FruitPosition.Y<3.4f)
            throw new Exception("Fruit fell before the shaking finished");
        for (int i=0;i<180;i++) { UpdatePickupPose(1f/60); tree.UpdateFruit(1f/60); }
        if (!tree.HasFruitOnGround) throw new Exception("Tree did not drop fruit");
        player.Position=tree.FruitPosition+Vector3.Left*.75f;
        friend.Position=player.Position+Vector3.Right;
        Face(friend.Position);
        Interact();
        RunOfferCheck();
        if (tree.HasFruitOnGround || pet.Fullness <= 50) throw new Exception("Tree fruit did not feed pet");
        if (pet.Stat("Stamina").Level*100+pet.Stat("Stamina").Progress < 40) throw new Exception("Fruit did not train Stamina");
        tree.Shake();
        for (int i=0;i<90;i++) tree.UpdateFruit(1f/60);
        if (tree.HasFruitOnGround) throw new Exception("Unripe fruit fell from tree");
        foreach (var slot in tree.Slots) slot.UpdateFruit(140);
        tree.Shake();
        for (int i=0;i<240;i++)
            foreach (var slot in tree.Slots) slot.UpdateFruit(1f/60);
        if (tree.Slots.Count(slot=>slot.HasFruitOnGround)!=3)
            throw new Exception("Three mature fruits did not fall");
        var smartChao=world.GetChildren().OfType<GardenEgg>().First(egg=>egg.Chao!=null);
        var smartStart=smartChao.Position;
        smartChao.Chao!.Stat("Intelligence").Points=324;
        smartChao.Chao.Initiative=65;
        smartChao.Chao.Fullness=50;
        smartChao.Park(tree.FruitPosition+Vector3.Right*.35f);
        int priorCare=smartChao.Chao.Care;
        for (int i=0;i<1750 && smartChao.Chao.Care==priorCare;i++)
            smartChao.Advance(1f/60,FruitSlots());
        if (smartChao.Chao.Fullness<=50 || tree.Slots.Count(slot=>slot.HasFruitOnGround)==3)
            throw new Exception("A hungry Chao with high intelligence and initiative did not eat a fallen fruit");
        smartChao.Park(smartStart);
        foreach (var slot in tree.Slots) slot.Regrow();
        var bagFruit=world.GetChildren().OfType<FruitTree>().First(t=>t.IsFeeder);
        heldFruit=bagFruit;
        bagFruit.Hold(HandPosition());
        _UnhandledKeyInput(new InputEventKey { PhysicalKeycode=Key.G,Pressed=true });
        if (heldFruit!=null || pet.BagFruit!=1) throw new Exception("Inventory did not store the fruit");
        if (SaveStore.Load(savePath,out _).BagFruit!=1) throw new Exception("Inventory was not saved");
        player.Position=friend.Position+Vector3.Right;
        pet.Fullness=50;
        _UnhandledKeyInput(new InputEventKey { PhysicalKeycode=Key.H,Pressed=true });
        Face(friend.Position);
        RunOfferCheck();
        if (pet.BagFruit!=0 || pet.Fullness<=50) throw new Exception("Inventory fruit did not feed Mori");
        var bird = world.GetChildren().OfType<TrainingAnimal>().First(a => a.Skill == AnimalSkill.Fly);
        int oldFly = pet.Stat("Fly").Level*100+pet.Stat("Fly").Progress;
        player.Position = bird.Position + Vector3.Right;
        Interact();
        if (heldAnimal != bird) throw new Exception("Could not pick up a training animal");
        UpdatePickupPose(PickupDuration);
        player.Position = new(7,0,10);
        friend.Position = new(1,0,2);
        UpdateTrainingAnimals(0);
        Vector3 release = bird.Position;
        Interact();
        for (int i=0;i<30;i++) { UpdateTrainingAnimals(1f/60); UpdatePickupPose(1f/60); }
        if (heldAnimal != null || FlatDistance(bird.Position,release)>.8f)
            throw new Exception("Released animal teleported away");
        player.Position = bird.Position + Vector3.Right;
        Interact();
        friend.Position = player.Position + Vector3.Forward;
        Face(friend.Position);
        RunOfferCheck();
        if (heldAnimal != null || bird.Available || pet.Stat("Fly").Level*100+pet.Stat("Fly").Progress != oldFly+40)
            throw new Exception("Training animal did not grant Fly XP");
        friend.Position = GardenArt.SwimExit;
        following = false;
        callTime = 0;
        swimmingTrip = true;
        leavingWater = false;
        swimTime = 0;
        pet.Stat("Swim").Points=Math.Max(330,pet.Swim);
        int oldSwim = pet.Stat("Swim").Level*100+pet.Stat("Swim").Progress;
        bool sawWake = false;
        for (int i=0; i<3000 && swimmingTrip; i++)
        {
            MoveFriend(1f/60);
            sawWake |= wake.Visible;
        }
        if (!sawWake || swimmingTrip || pet.Stat("Swim").Level*100+pet.Stat("Swim").Progress <= oldSwim)
            throw new Exception("Mori did not complete a swim and return to shore");

        var cameraWall = new Node3D();
        AddChild(cameraWall);
        ZoneArt.Solid(cameraWall,new(0,1.5f,9),new(4,3,.5f));
        cameraRig.Yaw = 0;
        cameraRig.Follow(new(0,0,7),0,true);
        if (camera.GlobalPosition.Z >= 8.65f)
            throw new Exception("Camera entered an obstacle");
        RemoveChild(cameraWall);
        cameraWall.QueueFree();
        player.Position = GardenArt.Pond+new Vector3(0,0,4);
        for (int i=0;i<45;i++) MovePlayer(1f/60);
        if (!playerWake.Visible || Mathf.Abs(player.Position.Y+GardenArt.PondDepth)>.025f ||
            FlatDistance(player.Position,GardenArt.Pond)>GardenArt.PondRadius)
            throw new Exception("Player could not stand in the pond");
        player.Position = GardenArt.Pond+new Vector3(9.65f,0,9.65f);
        cameraRig.Yaw = 0;
        DriveShoreCheck(210,Key.W,Key.A);
        if (player.Position.Y > -.265f) throw new Exception("Could not wade down the shore");
        DriveShoreCheck(240,Key.S,Key.D);
        if (player.Position.Y < -.045f || FlatDistance(player.Position,GardenArt.Pond)<GardenArt.PondRadius)
            throw new Exception($"Could not walk back out of the pond: {player.Position}");
        var testStone = new Node3D();
        AddChild(testStone);
        ZoneArt.Solid(testStone,new(0,.13f,10),new(1,.26f,.95f));
        player.Position = new(0,.015f,9.15f);
        verticalSpeed = 0;
        var smallHit = player.MoveAndCollide(Vector3.Back*.28f);
        bool stepped = smallHit != null && TryStepUp(smallHit.GetRemainder());
        if (!stepped || player.Position.Y<.19f)
            throw new Exception($"Low obstacle: contact={smallHit != null}, stepped={stepped}, position={player.Position}, verticalSpeed={verticalSpeed}");
        RemoveChild(testStone);
        testStone.QueueFree();

        player.Position = new(-12.6f,-GardenArt.PondDepth,-7.45f);
        verticalSpeed=0;
        DriveShoreCheck(85,Key.W);
        if (player.Position.Y<.28f)
            throw new Exception($"Could not walk onto the island without jumping: {player.Position}");
        var islandNap=new IslandNap();
        var swimmer=new PetState { Swim=120,Energy=60 };
        var islandMotion=new ChaoMotion();
        friend.Position=new(-8.7f,0,-10.39f);
        for (int i=0;i<5500 && !islandNap.IsNapping;i++)
            islandNap.Step(friend,friendArt,swimmer,islandMotion,1f/60);
        // Sleeping eyes now crossfade; let the visual transition complete after the nap starts.
        for(int i=0;i<45 && islandNap.IsNapping;i++){ImportedChao.SleepPose(friendArt,i/60f);friendArt._PhysicsProcess(1f/60);}
        if (!islandNap.IsNapping || friendArt.FindChild("Left_Eye",true,false) is not MeshInstance3D { Visible:false })
            throw new Exception($"Chao did not reach the island and close its eyes: {friend.Position}");
        islandNap.Cancel(friendArt);
        if (importedAvatar == null || avatarWalk == null) throw new Exception("The supplied avatar and leg rig did not load");

        var firstLedge = GardenArt.Ledges[0];
        player.Position = new(firstLedge.Center.X,.01f,firstLedge.Center.Z+2.6f);
        var cliffHit = player.MoveAndCollide(Vector3.Forward*2.6f);
        if (cliffHit == null || cliffHit.GetNormal().Z < .7f)
            throw new Exception("Player passed through the side of a ledge");
        player.Position = new(firstLedge.Center.X,1.1f,firstLedge.Center.Z);
        for (int i=0;i<12;i++) MovePlayer(.04f);
        if (Mathf.Abs(player.Position.Y-.8f) > .025f) throw new Exception("Could not land on ledge");
        _UnhandledKeyInput(new InputEventKey { PhysicalKeycode = Key.Space, Pressed = true });
        MovePlayer(.05f);
        if (player.Position.Y <= .85f) throw new Exception("Could not jump from ledge");
        verticalSpeed = 0;
        pet = new PetState(); petZone = GardenZone.Garden; petZonePosition = new(1.8f,0,3);
        pet = PetState.NewEgg();
        casualSocial.Cancel(friend, "Visual model replaced");
        friendArt.QueueFree();
        friendArt = BuildLifeArt();
        player.Position = new(0,0,5);
        friend.Position = new(1,0,5);
        Interact();
        if (!carrying || !pet.IsEgg) throw new Exception("Egg pickup failed");
        UpdatePickupPose(PickupDuration);
        MoveFriend(.02f);
        mainEggShake=5.1f;
        Interact();
        UpdatePickupPose(SetDownDuration);
        if (pet.IsEgg || !pet.CanAct) throw new Exception("Rocked egg did not hatch on placement");
        pet.Care = 10;
        pet.TrainWithAnimal("Power");
        if (!pet.AdvanceLife(PetState.FirstEvolutionSeconds) || !pet.InCocoon) throw new Exception("Cocoon did not form");
        OnLifeChanged();
        var cocoonSave = SaveStore.Load(savePath,out _);
        if (!cocoonSave.InCocoon || cocoonSave.RecentAnimalSkill != "Power")
            throw new Exception("Cocoon did not survive save/load");
        if (!pet.AdvanceLife(9) || pet.Form != "stone") throw new Exception("Adult form did not emerge");
        OnLifeChanged();
        pet = new PetState();
        casualSocial.Cancel(friend, "Visual model replaced");
        friendArt.QueueFree();
        friendArt = BuildLifeArt();
        player.Position = new(0,0,4);
        friend.Position = new(1,0,4);
        Interact();
        if (!carrying) throw new Exception("Could not pick up Mori for release checks");
        UpdatePickupPose(PickupDuration);
        MoveFriend(.02f);
        float carriedHeight = friend.Position.Y;
        Interact();
        UpdatePickupPose(.14f);
        if (carrying || releasePose<=0 || friend.Position.Y>=carriedHeight || friend.Position.Y<=.04f)
            throw new Exception("Mori did not lower gradually");
        UpdatePickupPose(.34f);
        if (Mathf.Abs(friend.Position.Y-setDownTo.Y)>.025f) throw new Exception("Set-down did not reach the surface");
        Interact();
        UpdatePickupPose(PickupDuration);
        MoveFriend(.02f);
        Vector3 launchPosition = friend.Position;
        verticalSpeed=4;
        Interact();
        verticalSpeed=0;
        if (!moriInFlight || carrying) throw new Exception("Releasing Mori while jumping did not throw him");
        for (int i=0;i<180 && moriInFlight;i++) MoveFriend(1f/60);
        if (moriInFlight || FlatDistance(launchPosition,friend.Position)<1)
            throw new Exception("Thrown Mori did not land at a new position");
        if (pet.RelationshipWith()>=0 || friendArt.RotationDegrees.X<85)
            throw new Exception("Throw did not affect the relationship or land face down");
        UpdatePickupPose(SetDownDuration);
        var landing=friend.Position;
        MoveFriend(2.9f);
        if (friend.Position!=landing || friendArt.RotationDegrees.X<85)
            throw new Exception("Thrown Chao got up too early");
        MoveFriend(.2f);
        MoveFriend(.02f);
        MoveFriend(.42f);
        MoveFriend(.02f);
        if (friendArt.GetNodeOrNull<Node3D>("Tears") is not { Visible:true })
            throw new Exception("Thrown Chao did not cry after lying still");
        moriDistress.PickUp(friendArt,true);
        moriDistress.PutDown();
        MoveFriend(29f);
        if (friend.Position!=landing || !moriDistress.Upset || !moriDistress.Busy)
            throw new Exception("Woken Chao did not stay upset and stand still");
        MoveFriend(32f);
        if (moriDistress.Upset || moriDistress.Busy)
            throw new Exception("Woken Chao did not finish sulking");
        MoveFriend(.02f);
        if (music == null || music.Stream is not AudioStreamWav { LoopMode: AudioStreamWav.LoopModeEnum.Forward })
            throw new Exception("Music loop did not load");
        var orb = friendArt.GetChildren().OfType<EmotionOrb>().Single();
        orb._PhysicsProcess(1f/60);
        friend.Position += Vector3.Right*.12f;
        orb._PhysicsProcess(1f/60);
        if (orb.GlobalPosition.DistanceTo(orb.TargetPoint)<.025f)
            throw new Exception("Orb did not lag behind motion");
        for (int i=0;i<120;i++) orb._PhysicsProcess(1f/60);
        if (orb.GlobalPosition.DistanceTo(orb.TargetPoint)>.005f)
            throw new Exception("Orb did not return to rest");
        if (world.GetNodeOrNull<AudioStreamPlayer3D>("WaterfallSound")?.Stream is not AudioStreamWav)
            throw new Exception("Waterfall spatial audio did not load");
        CheckHeartFruitAndCourtship();
        CheckWaterInteractions();
        CheckChaoInterests();
        CheckIslandAndGlide();
        CheckSleepAndWandering();
        CheckIntroductions();
        CheckContactsRoutesAndFruitFall();
        CheckBallAndInstruments();
        CheckMusicAndSwimmingRestrictions();
        CheckFruitVarietiesAndSeeds();
        CheckSaveSlots();
        CheckGardenExpansionAndRest();
        CheckInstrumentContactAndMountainRoom();
        CheckGiftSwitchingAndWaterGait();
        CheckCaveFurnishingAndWaterContacts();
        CheckCrawlingTurnsAndNewItems();
        CheckSocialAndAnimationCorrections();
        CheckLandscapeRefinements();
        CheckNaturalWaterAndCoast();
        CheckExpeditionFoundation();
        CheckGreenhouse();
        CheckWildlife();
        CheckPersonality();
        SetPreviewPosition();
        Notify("Explore the garden. Carry Mori through an arch to visit another area.", 30);
    }
}
