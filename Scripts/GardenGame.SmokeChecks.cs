using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public partial class GardenGame
{
    // A hatch leaves its two shell halves beside the new Tamagochi, and E takes the nearest object (that rule
    // has its own check). Stand on the Tamagochi's side away from any shells so the Tamagochi is the nearest pickup.
    private void StandBesideForPickup(GodotObject target,Vector3 at)
    {
        var shells=ShellBodies.Where(b=>b.GlobalPosition.DistanceTo(at)<3).Select(b=>b.GlobalPosition).ToArray();
        var away=shells.Length==0 ? Vector3.Left : at-shells.Aggregate(Vector3.Zero,(a,b)=>a+b)/shells.Length;
        away.Y=0;away=away.LengthSquared()<.0001f ? Vector3.Left : away.Normalized();
        player.Position=new(at.X+away.X*.8f,player.Position.Y,at.Z+away.Z*.8f);
        if (NearestPickup()!=target) throw new Exception($"{target} is not the nearest pickup on its shell-free side");
    }

    private void RunSmokeChecks()
    {
        var start=friend.Position; float firstWalk=0; var last=start;
        for (int i=0;i<240;i++) { MoveFriend(1f/60); firstWalk+=FlatDistance(last,friend.Position); last=friend.Position; }
        if (firstWalk<.4f)
            throw new Exception($"Mori first walk: {start}/{friend.Position}, target={wanderTarget}, speed={tamagochiMotion.GroundSpeed}, blocked={tamagochiMotion.BlockedTime}, air={tamagochiMotion.Airborne}, yaw={friend.Rotation.Y}, time={wanderTime}, hit={friend.MoveAndCollide(Vector3.Left*.1f,testOnly:true)?.GetCollider()}, normal={friend.MoveAndCollide(Vector3.Left*.1f,testOnly:true)?.GetNormal()}");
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
        var swimCheck=new TamagochiMotion();
        var shoreSwimmer=new PetState { Swim=250 };
        friend.Position=new(-2,0,-8.05f);
        for (int i=0;i<80;i++) swimCheck.Step(friend,Vector3.Forward*3,shoreSwimmer,false,true,1f/60,true,out _);
        if (Mathf.Abs(friend.Position.X+2)<.30f)
            throw new Exception("Swimming Tamagochi got stuck against the ledge");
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
                bool nextWet=swimCheck.IsSwimmingAt(friend);
                if (wet!=nextWet) transitions++;
                wet=nextWet;
            }
            if (transitions!=1 || wet || FlatDistance(friend.Position,GardenArt.SwimExit)>.25f)
                throw new Exception($"Tamagochi could not leave the pond smoothly from {radial}: {friend.Position} ({transitions} transitions)");
        }
        var novice=new PetState();
        foreach (var entry in new[]{GardenArt.Pond+Vector3.Left*10,new Vector3(-1.55f,-.15f,-2.79f),
            GardenArt.Pond+Vector3.Back*11})
        {
            swimCheck.Reset();
            friend.Position=entry;
            float deepest=FlatDistance(entry,GardenArt.Pond);
            int struggleFrames=0;
            while (struggleFrames<7200 && (swimCheck.IsSwimmingAt(friend) || swimCheck.LeavingPond))
            {
                bool wet=swimCheck.IsSwimmingAt(friend);
                swimCheck.Step(friend,Vector3.Forward,novice,false,wet,1f/60,true,out _);
                if (wet) deepest=Mathf.Min(deepest,FlatDistance(friend.Position,GardenArt.Pond));
                struggleFrames++;
            }
            // Stage 3.3: a non-swimmer flails briefly and makes for the safe outlet instead of exploring deep water
            // (crossing the whole pond at paddling speed takes about 70 s; the old limit was 120 s).
            if (struggleFrames>100*60 || FlatDistance(friend.Position,GardenArt.SwimExit)>.40f)
                throw new Exception($"Novice Tamagochi did not reach the dry shore promptly from {entry}: {friend.Position}, deepest radius {deepest}, {struggleFrames/60}s");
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
            throw new Exception("Walking away did not keep the fruit and confuse the Tamagochi");
        Face(friend.Position);
        UpdateOffering(1f/60);
        if (offerTime<=0) throw new Exception("Tamagochi did not resume the handoff when the player turned back");
        offerTime=0;
        FinishOffer();
        moriFruitReaction.Interrupt(friendArt);
        heldFruit=null; fruit.Regrow();
        var reaction=new FruitReaction();
        var hungry=new PetState { Fullness=20,Crybaby=true,Bond=2 };
        var run=new TamagochiMotion();
        friend.Position=new(8,0,6);
        var carrier=new Vector3(12,0,6);
        bool noticed=false;
        for (int i=0;i<2700 && hungry.Bond==2;i++)
        {
            reaction.Step(friend,friendArt,hungry,run,carrier,1f/60);
            noticed|=friendArt.GetNode<EmotionOrb>(NodeNames.MoodOrb).CurrentGlyph=="!";
        }
        reaction.Step(friend,friendArt,hungry,run,carrier,1f/60);
        if (!noticed || hungry.Bond!=1 || FlatDistance(friend.Position,carrier)>1.35f ||
            friendArt.GetNodeOrNull<Node3D>(NodeNames.Tears) is not { Visible:true })
            throw new Exception($"Hungry Tamagochi reaction: noticed={noticed}, bond={hungry.Bond}, at={friend.Position}, tears={friendArt.GetNodeOrNull<Node3D>(NodeNames.Tears)?.Visible}, airborne={run.Airborne}, hit={friend.MoveAndCollide(Vector3.Right*.1f,testOnly:true)?.GetCollider()}, normal={friend.MoveAndCollide(Vector3.Right*.1f,testOnly:true)?.GetNormal()}");
        reaction.Interrupt(friendArt);
        friend.Position=new(9,0,6);
        player.Position=new(8,0,6);
        Face(friend.Position);
        float originalJoy=pet.Joy, originalFullness=pet.Fullness;
        pet.Fullness=20;
        heldFruit=fruit;
        moriFruitReaction.Step(friend,friendArt,pet,tamagochiMotion,player.Position,1f/60);
        moriFruitReaction.Step(friend,friendArt,pet,tamagochiMotion,player.Position+Vector3.Left*2,1f/60);
        for (int i=0;i<280;i++)
            moriFruitReaction.Step(friend,friendArt,pet,tamagochiMotion,player.Position+Vector3.Left*2,1f/60);
        if (pet.Joy!=originalJoy || !moriFruitReaction.AnticipatesFruit)
            throw new Exception("Tamagochi reacted negatively before five seconds");
        for (int i=0;i<190;i++) UpdateOffering(1f/60);
        if (eatTime<=0 || friendArt.FindChild("Heart",true,false) is not MeshInstance3D { Visible:true })
            throw new Exception("Tamagochi did not welcome the returning fruit");
        RunOfferCheck();
        pet.Joy=originalJoy; pet.Fullness=originalFullness;
        pet.Bond--; pet.Care--; pet.Stamina-=2;
        var secondRest=new TamagochiRest { Spaces=bedSpaces };
        moriRest.Request(TamagochiRest.Bed+Vector3.Back*1.9f);
        secondRest.Request(TamagochiRest.Bed+Vector3.Back*1.9f);
        if (bedSpaces.Entries.Count(row=>row.Request.Key.Kind=="Bed slot")!=2)
            throw new Exception("Two Tamagochi reserved the same bed space");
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
        var balconyMotion=new TamagochiMotion();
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
                throw new Exception($"Tamagochi jumped while walking up the balcony ramp at {friend.Position}, toward {goal}");
            if (friend.Position.Y>=GardenArt.BalconyRail.Y-.12f &&
                FlatDistance(friend.Position,GardenArt.BalconyRail)<.40f) reachedRail=true;
            if (reachedRail && friend.Position.Z>GardenArt.BalconyRail.Z+.45f &&
                balconyMotion.Airborne) jumpedRail=true;
        }
        if (!jumpedRail) throw new Exception($"Tamagochi did not climb and jump from the balcony rail: {friend.Position}, peak {balconyPeak}");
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
            throw new Exception("Tamagochi played with a toy it does not like");
        preference.LikesToyCars=true;
        if (!toy.Use(friend,friendArt,preference,out _))
            throw new Exception("Tamagochi could not play with a toy it likes");
        toy.Advance(5);
        if (toy.PlayPose(friend,friendArt) || (toy.Position-friend.Position).Dot(Vector3.Back)<.45f ||
            Mathf.Abs(toy.Position.Y-friend.Position.Y)>.07f)
            throw new Exception("Tamagochi did not leave the toy on the ground in front");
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
            throw new Exception($"The item did not follow the avatar's hands to the Tamagochi: {heldToy.Position} / {friend.Position}");
        for (int i=0;i<25;i++) UpdateOffering(1f/60);
        if (thinkTime<=0 || heldToy!=toy || friendArt.GetNode<EmotionOrb>(NodeNames.MoodOrb).CurrentGlyph!="?")
            throw new Exception("Tamagochi did not think about the toy before rejecting it");
        RunOfferCheck();
        if (heldToy!=null || toy.CanPickUp) throw new Exception("Rejected toy was not thrown");
        for (int i=0;i<150;i++) toy.Advance(1f/60);
        if (!toy.CanPickUp) throw new Exception("Rejected toy could not be picked back up");
        pet.LikesToyCars=true; pet.Fun=30;
        heldToy=toy; RunOfferCheck();
        if (heldToy!=null || pet.Fun<=30 || !toy.PlayPose(friend,friendArt))
            throw new Exception("Tamagochi did not play with the offered toy");
        toy.Advance(5);
        var rejectedFruit=world.GetChildren().OfType<FruitTree>().First(tree=>tree.IsFeeder);
        heldFruit=rejectedFruit; pet.Fullness=100;
        for (int i=0;i<170;i++) UpdateOffering(1f/60);
        if (heldFruit!=rejectedFruit || rejectedFruit.Bites!=0 || eatTime<=0)
            throw new Exception("A full Tamagochi skipped the slow chewing animation");
        RunOfferCheck();
        if (heldFruit!=null || upsetTime<=0 || rejectedFruit.HasFruitOnGround ||
            rejectedFruit.Bites>1 || (rejectedFruit.FruitPosition-friend.Position).Dot(friend.GlobalBasis.Z)>=0)
            throw new Exception("Full Tamagochi did not throw away the fruit with an upset reaction");
        rejectedFruit.Regrow();
        pet.Fullness=72; upsetTime=0;
        var age=new PetState { AgeSeconds=2*PetState.SecondsPerTamagochiYear+1 };
        if (age.AgeYears!=2) throw new Exception("Tamagochi age conversion failed");
        float splashBeat=0;
        SwimAudio.Paddle(mainSwimSound,1f/60,true,ref splashBeat);
        if (!mainSwimSound.Playing || splashBeat<=0)
            throw new Exception("Swimming did not trigger a splash sound");
        var bonusEgg=world.GetChildren().OfType<GardenEgg>().First();
        bonusEgg.Hold(bonusEgg.Position+Vector3.Up*.7f,true,5.1f);
        bonusEgg.Release(Vector3.Zero,false);
        for(int i=0;i<180 && bonusEgg.InFlight;i++) UpdateEggs(1f/60);
        UpdateUi();
        if (!details.Visible || bonusEgg.Tamagochi==null || !cardName.Text.Contains(bonusEgg.Tamagochi.Name))
            throw new Exception("Hatchling did not get its card");
        StandBesideForPickup(bonusEgg,bonusEgg.Position);
        Interact();
        if (heldEgg!=bonusEgg) throw new Exception("Could not pick up the hatchling");
        UpdatePickupPose(PickupDuration);
        player.Position=ZoneArt.MachineStep+Vector3.Up*.13f;
        for(int i=0;i<90 && !machineOpen;i++) UpdateMachineLoad(1f/60);
        if (!machineOpen || machinePet!=bonusEgg.Tamagochi) throw new Exception("Machine did not accept the hatchling");
        RenameTamagochi("Pebble");
        if (bonusEgg.Tamagochi.Name!="Pebble" || machineOpen) throw new Exception("Machine did not rename the hatchling");
        bonusEgg.Park(TamagochiRest.Bed+Vector3.Up*.85f);
        bonusEgg.Release(Vector3.Zero,false);
        for (int i=0;i<120 && bonusEgg.InFlight;i++) bonusEgg.Advance(1f/60);
        if (bonusEgg.InFlight || bonusEgg.Position.Y<.39f)
            throw new Exception("Placed Tamagochi clipped through the cushion");
        bonusEgg.Park(ZoneArt.TamagochiMachine+Vector3.Back*2.5f);
        foreach (string color in new[]{"Black","Yellow"})
        {
            var sample=new GardenEgg { Data=new GardenEggState { Color=color,Hatched=true } };
            world.AddChild(sample);
            foreach (string part in new[]{"Body_1","Head_1","FootLMesh","PaddleRMesh"})
                if (sample.FindChild(part,true,false) is not MeshInstance3D mesh ||
                    mesh.MaterialOverride is not StandardMaterial3D paint || paint.AlbedoColor!=GardenEgg.Pigment(color))
                    throw new Exception($"{color} Tamagochi did not color {part}");
            if (sample.FindChild("Left_Eye",true,false) is not MeshInstance3D eye ||
                eye.MaterialOverride!=null || (color=="Black" && !ImportedTamagochi.EyesStandOut(sample.Art,GardenEgg.Pigment(color))))
                throw new Exception($"{color} Tamagochi did not preserve its eye material and contrast");
            foreach (string wingName in new[]{"WingsL","WingsR"})
                if (sample.FindChild(wingName,true,false) is not MeshInstance3D wings ||
                    (ImportedTamagochi.FirstModel ? wings.MaterialOverride!=null : (wings.MaterialOverride as StandardMaterial3D)?.AlbedoColor!=GardenEgg.Pigment(color)))
                    throw new Exception($"{color} Tamagochi wings are not in their colour");
            if (color=="Black" && sample.FindChild("FootL",true,false) is Node3D foot)
            {
                var rest=foot.Position;
                ImportedTamagochi.Gait(sample.Art,Mathf.Pi*.5f,true,false);
                if (foot.Position.DistanceTo(rest)<.02f)
                    throw new Exception("Black Tamagochi foot did not stride");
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
            throw new Exception($"Waterfall solid wall did not stop a thrown Tamagochi: {friend.Position}, upset={upsetTime}");
        upsetTime=0;
        string editorDirectory=System.IO.Path.GetDirectoryName(savePath)!;
        var bridge=new TamagochiEditorBridge(editorDirectory);
        bridge.Poll(new Dictionary<string,PetState> { ["main"]=pet,[bonusEgg.Data.Id]=bonusEgg.Tamagochi },true);
        using (var json=System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(
            System.IO.Path.Combine(editorDirectory,"tamagochi-editor-state.json"))))
        {
            var session=json.RootElement.GetProperty("session").GetString();
            if (json.RootElement.GetProperty("tamagochi").GetArrayLength()!=2)
                throw new Exception("Editor roster omitted the hatchling");
            System.IO.File.WriteAllText(System.IO.Path.Combine(editorDirectory,"tamagochi-editor-request.json"),
                System.Text.Json.JsonSerializer.Serialize(new { session,id="smoke",target=bonusEgg.Data.Id,patch=new { Joy=77.5f },statistics=new { Swim=new { Grade=2,Level=12,Points=345,Progress=25 } } }));
            var edited=bridge.Poll(new Dictionary<string,PetState> { ["main"]=pet,[bonusEgg.Data.Id]=bonusEgg.Tamagochi },true);
            if (edited==null || edited.Swim!=345 || edited.Joy!=77.5f || pet.Swim==345 || bridge.EditedTarget!=bonusEgg.Data.Id)
                throw new Exception("Live editor patch failed");
        }
        var motionCheck=new TamagochiMotion();
        var gaitCheck=new PetState { Run=750 };
        friend.Position=new(8,.01f,0); friend.Rotation=new(0,Mathf.Pi/2,0);
        for (int i=0;i<75;i++) motionCheck.Step(friend,Vector3.Right*12,gaitCheck,true,false,1f/60,true,out _);
        if (!motionCheck.Sprinting) throw new Exception("High Run Tamagochi did not accelerate into a sprint");
        motionCheck.Reset();
        friend.Position=new(-2,.82f,-10); friend.Rotation=new(0,Mathf.Pi,0);
        for (int i=0;i<600;i++)
        {
            var goal=new Vector3(-2,0,-12.7f)-friend.Position; goal.Y=0;
            motionCheck.Step(friend,goal,new PetState(),false,false,1f/60,true,out _);
        }
        if (friend.Position.Y<1.54f) throw new Exception($"Tamagochi did not jump onto the cliff ledge: {friend.Position}");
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
            throw new Exception("Falling Tamagochi floated instead of descending");
        motionCheck.Reset();
        // Start at the same physical height over the ledge with either profile.
        friend.Position=new(-2,TamagochiBody.RootAtFeetY(friend,.80f),-8.50f); friend.Rotation=Vector3.Zero;
        for (int i=0;i<25 && !motionCheck.Airborne;i++)
            motionCheck.Step(friend,Vector3.Back*2,new PetState(),false,false,1f/60,true,out _);
        if (!motionCheck.Airborne || TamagochiBody.FeetY(friend)<=.80f)
            throw new Exception($"Tamagochi stepped off a high ledge without jumping: {friend.Position}");
        float headingBefore=friend.Rotation.Y;
        for (int i=0;i<10;i++)
            motionCheck.Step(friend,Vector3.Right*3,new PetState(),false,false,1f/60,true,out _);
        if (!motionCheck.Airborne || Mathf.Abs(Mathf.AngleDifference(headingBefore,friend.Rotation.Y))>.05f)
            throw new Exception("Tamagochi turned during a jump");
        bool descended=false, bounced=false;
        Vector3 bounceAt=default;
        for (int i=0;i<150 && motionCheck.Airborne;i++)
        {
            float beforeLanding=friend.Position.Y;
            motionCheck.Step(friend,Vector3.Right*3,new PetState(),false,false,1f/60,true,out _);
            if (friend.Position.Y<beforeLanding-.005f) descended=true;
            if (descended && friend.Position.Y>beforeLanding+.005f)
            {
                if(!bounced)bounceAt=friend.Position;
                bounced=true;
            }
        }
        if (bounced || !motionCheck.IsSwimmingAt(friend))
            throw new Exception($"Tamagochi did not start swimming on entering the pond: root={friend.Position}, soles={TamagochiBody.FeetY(friend)}, bounced={bounced}, bounce at={bounceAt}");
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
        // U.8.4ж: there is no R key (Mori sleeps like every Tamagochi, through the coordinator): R at the bed
        // does nothing; the rest request itself goes to the executor directly.
        bool restBeforeR=moriRest.Requested;string noticeBeforeR=toast.Text;
        _UnhandledKeyInput(new InputEventKey { PhysicalKeycode = Key.R, Pressed = true });
        if (moriRest.Requested!=restBeforeR || toast.Text!=noticeBeforeR || ContextActions().Contains("R:"))
            throw new Exception("R at the bed still requests rest, answers or is offered");
        if (!moriRest.Requested) { MainActivity.CancelAction("Rest requested by the check"); moriRest.Request(friend.Position); }
        if (!moriRest.Requested || sleeping) throw new Exception("Rest command teleported Mori");
        friend.Position=bed+Vector3.Back*1.9f;
        moriRest.Cancel(); moriLeisure.Cancel(friendArt); moriRest.Request(friend.Position);
        for(int i=0;i<650 && !sleeping;i++) MoveFriend(1f/60);
        if (!sleeping || friend.Position.Y<.40f) throw new Exception("Mori did not walk onto the bed");
        pet.Energy=100;
        for(int i=0;i<60;i++) MoveFriend(1f/60);
        if (!sleeping || napRemaining<TamagochiRest.MinimumSleep-1.1f ||
            SleepTiltError(friendArt)>.02f)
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
        var smartTamagochi=world.GetChildren().OfType<GardenEgg>().First(egg=>egg.Tamagochi!=null);
        var smartStart=smartTamagochi.Position;
        smartTamagochi.Tamagochi!.Stat("Intelligence").Points=324;
        smartTamagochi.Tamagochi.Initiative=65;
        smartTamagochi.Tamagochi.Fullness=50;
        smartTamagochi.Park(tree.FruitPosition+Vector3.Right*.35f);
        int priorCare=smartTamagochi.Tamagochi.Care;
        for (int i=0;i<1750 && smartTamagochi.Tamagochi.Care==priorCare;i++)
            smartTamagochi.Advance(1f/60,FruitSlots());
        if (smartTamagochi.Tamagochi.Fullness<=50 || tree.Slots.Count(slot=>slot.HasFruitOnGround)==3)
            throw new Exception("A hungry Tamagochi with high intelligence and initiative did not eat a fallen fruit");
        smartTamagochi.Park(smartStart);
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
        // A climb begun by chance before this has the right of way over a swim: it does not belong to this scene.
        MainLayer.Motion.StopCliffRoute();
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
            throw new Exception($"Mori did not complete a swim and return to shore: wake {sawWake}, trip {swimmingTrip}, leaving {leavingWater}, {swimTime:0.0} s at {friend.Position}, energy {pet.Energy:0}, on a rock route {MainLayer.Motion.OnCliffRoute}");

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
        int stillWaterSteps=playerWaterSteps.Emitted;
        for (int i=0;i<45;i++) MovePlayer(1f/60);
        if (playerWaterSteps.Emitted!=stillWaterSteps || Mathf.Abs(player.Position.Y+GardenArt.PondDepth)>.025f ||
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
        var islandMotion=new TamagochiMotion();
        friend.Position=new(-8.7f,0,-10.39f);
        for (int i=0;i<5500 && !islandNap.IsNapping;i++)
            islandNap.Step(friend,friendArt,swimmer,islandMotion,1f/60);
        // Sleeping eyes now crossfade; let the visual transition complete after the nap starts.
        for(int i=0;i<45 && islandNap.IsNapping;i++){ImportedTamagochi.SleepPose(friendArt,i/60f);friendArt._PhysicsProcess(1f/60);}
        if (!islandNap.IsNapping || friendArt.FindChild("Left_Eye",true,false) is not MeshInstance3D { Visible:false })
            throw new Exception($"Tamagochi did not reach the island and close its eyes: {friend.Position}");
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
        for (int f=0;f<120 && moriInFlight;f++) MoveFriend(1f/60); // U.8.5в: set down the shared way, it hatches as it lands
        if (pet.IsEgg || !pet.CanAct) throw new Exception("Rocked egg did not hatch on placement");
        pet.Care = 10;
        for (int i=0;i<30;i++) pet.TrainWithAnimal("Power");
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
        friend.Position = new(1,0,4);
        StandBesideForPickup(friend,friend.Position);
        Interact();
        if (!carrying) throw new Exception("Could not pick up Mori for release checks");
        UpdatePickupPose(PickupDuration);
        MoveFriend(.02f);
        float carriedHeight = friend.Position.Y;
        Interact();
        UpdatePickupPose(.14f);
        MoveFriend(.02f); // U.8.5в: the shared hands lower the Tamagochi in the Tamagochi's own step
        if (releasePose<=0 || friend.Position.Y>=carriedHeight || friend.Position.Y<=.04f)
            throw new Exception("Mori did not lower gradually");
        UpdatePickupPose(.34f);
        if (Mathf.Abs(friend.Position.Y-setDownTo.Y)>.025f) throw new Exception("Set-down did not reach the surface");
        for (int f=0;f<30 && moriInFlight;f++) MoveFriend(.02f);
        if (carrying || moriInFlight) throw new Exception("Set-down did not let go of Mori");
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
            throw new Exception("Thrown Tamagochi got up too early");
        MoveFriend(.2f);
        MoveFriend(.02f);
        MoveFriend(.42f);
        MoveFriend(.02f);
        if (friendArt.GetNodeOrNull<Node3D>(NodeNames.Tears) is not { Visible:true })
            throw new Exception("Thrown Tamagochi did not cry after lying still");
        moriDistress.PickUp(friendArt,true);
        moriDistress.PutDown();
        MoveFriend(29f);
        if (friend.Position!=landing || !moriDistress.Upset || !moriDistress.Busy)
            throw new Exception("Woken Tamagochi did not stay upset and stand still");
        MoveFriend(32f);
        if (moriDistress.Upset || moriDistress.Busy)
            throw new Exception("Woken Tamagochi did not finish sulking");
        MoveFriend(.02f);
        if (music == null || music.ActiveStream is not AudioStreamWav { LoopMode: AudioStreamWav.LoopModeEnum.Forward })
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
        CheckTamagochiInterests();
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

    private void CheckInstrumentContactAndMountainRoom()
    {
        friend.Position=new(13,0,12); friend.Rotation=Vector3.Zero;
        foreach(string name in new[]{"Flute","Synthesizer","Rattle"})
        {
            var instrument=world.GetNode<ToyCar>(name);
            // Past the short lift from the ground, every paw that holds the item touches its grip
            // (the rattle is held in one paw).
            var model=(ImportedTamagochi)friendArt;
            instrument.BeginPlay(friend,new PetState { Fun=20 });
            for(int f=0;f<30;f++){model.LastReach.Clear();instrument.Advance(1f/60);instrument.PlayPose(friend,friendArt);}
            if (model.LastReach.Count<(name=="Rattle" ? 1 : 2)) throw new Exception($"{name} is not held by the paws");
            foreach (var (paw,reach) in model.LastReach)
                if (reach.Gap>.025f) throw new Exception($"{name} {paw} missed its grip by {reach.Gap}");
            instrument.CancelPlay(friend);
            ImportedTamagochi.ThinkPose(friendArt,4); instrument.HoldByTamagochi(friend,friendArt);
            if (name=="Synthesizer" && TamagochiBodyGeometry.Capture(model).CountInside(TamagochiBodyGeometry.SurfacePoints(instrument))>0)
                throw new Exception("Held keyboard intersects the Tamagochi torso");
            instrument.Toss(Vector3.Up*.1f);
        }
        ImportedTamagochi.ClearActionPause(friendArt);
        // Exercise the actual input path while fruit is in the Tamagochi's hands.
        player.Position=friend.Position+Vector3.Back;
        var interruptedFruit=new FruitTree { IsFeeder=true,Position=friend.Position };
        world.AddChild(interruptedFruit); interruptedFruit.Hold(friend.Position+Vector3.Up*.2f);
        heldFruit=interruptedFruit; eatTime=10; offeredTamagochi=MainLayer; petCooldown=0;
        float mealJoy=pet.Joy,mealRelation=pet.RelationshipWith(); int mealCare=pet.Care;
        PetFriend();
        if (heldFruit!=null || eatTime!=0 || !moriTouch.Active || pet.Joy>=mealJoy ||
            pet.RelationshipWith()>=mealRelation || pet.Care!=mealCare || interruptedFruit.Bites!=0)
            throw new Exception("Pet input did not stop the meal without granting a petting bonus");
        moriTouch.Cancel(); petSession=false; pettingTime=0;
        world.RemoveChild(interruptedFruit); interruptedFruit.QueueFree();
        var touched=new PetState { Joy=60,Fullness=50 };
        var touch=new TamagochiTouch { Held=true };
        touch.Begin(touched,friendArt,false);
        int care=touched.Care;
        touch.Step(friendArt,1.99f);
        if (friendArt.GetNode<EmotionOrb>(NodeNames.MoodOrb).CurrentGlyph!="") throw new Exception("Petting happiness appeared before two seconds");
        touch.Step(friendArt,.02f);
        if (friendArt.GetNode<EmotionOrb>(NodeNames.MoodOrb).CurrentGlyph!="♥") throw new Exception("Petting happiness did not appear after two seconds");
        for(int i=0;i<178;i++) touch.Step(friendArt,1f/60);
        if (!touch.Active || touched.Care!=care) throw new Exception("Held petting ended early or repeated its bonus");
        for(int i=0;i<3;i++) touch.Step(friendArt,1f/60);
        if (touch.Active || !ImportedTamagochi.Pausing(friendArt)) throw new Exception("Held petting did not end after five seconds");
        float joy=touched.Joy,relation=touched.RelationshipWith();
        touch.Begin(touched,friendArt,true);
        if (touched.Joy>=joy || touched.RelationshipWith()>=relation || friendArt.GetNode<EmotionOrb>(NodeNames.MoodOrb).CurrentGlyph!="spring")
            throw new Exception("Interrupting a meal did not upset the Tamagochi");
        touch.Cancel(); ImportedTamagochi.ClearActionPause(friendArt);
        ImportedTamagochi.SleepPose(friendArt,12,60);
        var rising=new TamagochiRising(); rising.Begin(friendArt);
        rising.Step(friendArt,.3f);
        var hand=(Node3D)friendArt.FindChild("PaddleL",true,false);
        if (Mathf.Abs(friendArt.Basis.Y.Normalized().Y)>.1f || hand.GlobalPosition.Y>friend.Position.Y+.13f)
            throw new Exception("Getting up did not begin by bracing a paw on the ground");
        rising.Step(friendArt,1.3f);
        if (rising.Active || friendArt.Basis.Y.Normalized().Y<.99f) throw new Exception("Getting up did not finish upright");
        float Look(float t) { ImportedTamagochi.CloudPose(friendArt,t,1); return ((Node3D)friendArt.FindChild("HeadPivot",true,false)).Rotation.Y; }
        if (Look(1)!=Look(3) || Look(6)!=Look(8) || Look(12)!=0 || Look(4)==Look(4.4f))
            throw new Exception("Cloud watching has no pauses or changes of direction");
        player.Position=new(-11,0,-15.7f); verticalSpeed=0; cameraRig.Yaw=0;
        DriveShoreCheck(125,Key.W);
        if (!MountainInterior.Room.HasPoint(player.Position+Vector3.Up*.1f) || player.Position.Z>MountainInterior.Room.End.Z-.5f || player.Position.Y<-.05f || player.Position.Y>.1f)
            throw new Exception($"Hidden waterfall entrance is blocked: {player.Position}, hit={player.MoveAndCollide(Vector3.Forward*.1f,testOnly:true)?.GetCollider()}, normal={player.MoveAndCollide(Vector3.Forward*.1f,testOnly:true)?.GetNormal()}, yspeed={verticalSpeed}");
        foreach(var direction in new[]{Vector3.Left,Vector3.Right})
        {
            player.Position=new(-11.75f,0,-21.7f);
            for(int i=0;i<45;i++) player.MoveAndCollide(direction*.20f);
            float wall=direction.X<0 ? MountainInterior.Room.Position.X+.30f : MountainInterior.Room.End.X-.30f;
            if (Mathf.Abs(player.Position.X-wall)>.08f) throw new Exception($"The compact mountain room is obstructed: {player.Position}");
        }
        player.Position=new(30,0,GardenArt.RearBoundary+1); verticalSpeed=0;
        var previous=player.Position;
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=Key.W,Keycode=Key.W,Pressed=true }); Input.FlushBufferedEvents();
        for(int i=0;i<90;i++)
        {
            MovePlayer(1f/60);
            if (player.Position.DistanceTo(previous)>.20f || player.Position.Y>.15f)
                throw new Exception("Ridge collision teleported or lifted the player");
            previous=player.Position;
        }
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=Key.W,Keycode=Key.W,Pressed=false }); Input.FlushBufferedEvents();
        if (player.Position.Z<GardenArt.RearBoundary+.28f) throw new Exception("Player crossed the unclimbable ridge");
        ImportedTamagochi.ClearActionPause(friendArt);
    }

    private void CheckCrawlingTurnsAndNewItems()
    {
        friend.Position=new(20,0,18); friend.Rotation=Vector3.Zero;
        // Since 5.3B the step phase follows the distance actually travelled, so the pose checks move the Tamagochi.
        void Travel(float metres,int frames)
        {
            for(int i=0;i<frames;i++)
            {
                AdvanceVisualCheck(friendArt,1f/60);
                friend.Position+=Vector3.Back*(metres/frames);
                ImportedTamagochi.MovePose(friendArt,0,true,false,false,false,false,false);
            }
        }
        ImportedTamagochi.ApplyDevelopment(friendArt,new PetState { Run=49 });
        Travel(.08f,40);
        var paw=(Node3D)friendArt.FindChild("PaddleL",true,false);
        float firstPaw=paw.Rotation.X;
        // SA2-matched crawl (5.3B): on hands and knees, body pitched well forward (62°), low to the ground.
        if (friendArt.Basis.Y.Normalized().Y>.6f || friendArt.Position.Y>.05f) throw new Exception("A Tamagochi below Run Lv. 5 does not crawl on all fours");
        Travel(.17f,10);
        if (Mathf.Abs(paw.Rotation.X-firstPaw)<.1f) throw new Exception("Crawling does not alternate the paws");
        var greeting=new TamagochiGreeting(); greeting.Begin(friendArt);
        for(int i=0;i<120;i++) greeting.Step(friend,friendArt,friend.Position+Vector3.Right,1f/60);
        if (friendArt.Basis.Y.Normalized().Y<.99f || Mathf.Abs(Mathf.AngleDifference(friend.Rotation.Y,Mathf.Pi/2))>.07f)
            throw new Exception("A crawling Tamagochi did not rise and turn before receiving an item");
        ImportedTamagochi.ApplyDevelopment(friendArt,new PetState { Run=50 });
        Travel(.03f,3);
        float sway=paw.Rotation.Y;
        Travel(.045f,3);
        if (friendArt.Basis.Y.Normalized().Y<.99f || Mathf.Abs(paw.Rotation.Y-sway)<.08f)
            throw new Exception("Walking Tamagochi do not stand or sway their paws sideways");
        var turn=new TamagochiMotion(); friend.Rotation=Vector3.Zero;
        float oldYaw=0;
        for(int i=0;i<120;i++)
        {
            turn.Step(friend,Vector3.Forward*5,new PetState { Run=80 },false,false,1f/60,false,out _);
            if (Mathf.Abs(Mathf.AngleDifference(oldYaw,friend.Rotation.Y))>.03f) throw new Exception("A walking Tamagochi turned abruptly");
            oldYaw=friend.Rotation.Y;
        }
        var stroll=new TamagochiMotion(); friend.Position=new(19,0,18); friend.Rotation=Vector3.Zero;
        int stalled=0;
        for(int i=0;i<720;i++)
        {
            var before=friend.Position;
            stroll.Step(friend,Vector3.Back*3,new PetState { Run=80 },false,false,1f/60,false,out _);
            if (i>20 && FlatDistance(before,friend.Position)<.002f) stalled++;
            if (Mathf.Abs(friend.Position.Y)>.04f) throw new Exception("The South Terrace lawn is not level");
        }
        // Expected stroll length follows TamagochiWalkingPace (early walkers blend from the crawl pace since d49890f).
        var strollPet=new PetState { Run=80 };float expected=12*TamagochiWalkingPace.Evaluate(strollPet.Run,strollPet.RunAbility,false);
        if (stalled>3 || friend.Position.Z-18<expected*.85f) throw new Exception($"Tamagochi repeatedly stalls near South Terrace: {stalled} frames, {friend.Position}, expected {expected:0.0} m");
        foreach(string name in new[]{"ToyCar","Rattle","Flute","Drums"})
        {
            var item=world.GetNode<ToyCar>(name); item.CancelPlay(friend); item.Position=new(26,.05f,16); item.Rotation=Vector3.Zero;
            item.Toss(Vector3.Zero); for(int i=0;i<180;i++) item.Advance(1f/60);
            for(int i=0;i<600;i++) item.PushAside(Vector3.Right*.008f);
            if (item.Position.Y<-.012f || item.Position.Y>.025f || item.Position.X<30)
                throw new Exception($"{name} sank or became stuck when pushed: {item.Position}");
        }
        var fruit=new FruitTree { IsFeeder=true,SingleUse=true,Position=new(26,0,15) }; world.AddChild(fruit);
        fruit.Place(new(26,.18f,15));
        for(int i=0;i<500;i++) fruit.PushAside(Vector3.Right*.008f);
        if (fruit.FruitPosition.Y<.17f || fruit.FruitPosition.X<29) throw new Exception("A pushed fruit sank into the ground");
        world.RemoveChild(fruit); fruit.QueueFree();
        var orb=friendArt.GetNode<EmotionOrb>(NodeNames.MoodOrb);
        foreach(string glyph in new[]{"♥","?","!","spring"})
        {
            orb.WaitForPetting(); orb.SetDistressed(false); orb.SetIdea(this,glyph=="spring" ? null : glyph,false);
            if (glyph=="spring") orb.SetUpset(true);
            orb._PhysicsProcess(.016); friend.Position+=Vector3.Right*.12f; orb._PhysicsProcess(.016);
            if (orb.GlobalPosition.DistanceTo(orb.TargetPoint)<.025f)
                throw new Exception($"The {glyph} emotion does not preserve inertia");
        }
        var gorilla=world.GetNode<TrainingAnimal>("Gorilla");
        pet=new PetState { Run=80,Fullness=50 }; friend.Position=new(20,0,15); friend.Rotation=Vector3.Zero;
        player.Position=friend.Position+Vector3.Back; Face(friend.Position); heldAnimal=gorilla;
        RunOfferCheck();
        if (pet.Stat("Power").Progress!=40 || heldAnimal!=null || gorilla.Available) throw new Exception("Giving a gorilla does not train Power");
        var drums=world.GetNode<ToyCar>("Drums");
        var musician=new PetState { FavoriteInstrument="Drums",Fun=20 }; musician.Validate();
        if (musician.FavoriteInstrument!="Drums" || !drums.IsFavorite(musician) || !drums.BeginPlay(friend,musician))
            throw new Exception("Drums are unavailable or cannot be a favorite instrument");
        drums.PlayPose(friend,friendArt);
        if (drums.GetNodeOrNull<AudioStreamPlayer3D>(NodeNames.TamagochiCue)?.Stream is not AudioStreamWav || drums.PlayDuration!=60)
            throw new Exception("Drums do not play sound for the normal music duration");
        drums.CancelPlay(friend); ImportedTamagochi.ClearActionPause(friendArt);
    }

    private void CheckCaveFurnishingAndWaterContacts()
    {
        if (!MountainInterior.Room.HasPoint(GardenArt.RelocateFromRear(new(-20,0,-23))))
            throw new Exception("A save inside the old cave room would restore inside solid rock");
        var table=world.GetNode<Node3D>("TamagochiWoodenFurniture");
        var space=GetWorld3D().DirectSpaceState;
        var top=space.IntersectRay(PhysicsRayQueryParameters3D.Create(table.Position+Vector3.Up*.6f,table.Position,1));
        var seat=space.IntersectRay(PhysicsRayQueryParameters3D.Create(table.Position+new Vector3(0,.25f,.68f),table.Position+new Vector3(0,.05f,.68f),1));
        if (top.Count==0 || Mathf.Abs(((Vector3)top["position"]).Y-.3375f)>.01f ||
            seat.Count==0 || Mathf.Abs(((Vector3)seat["position"]).Y-.19f)>.01f)
            throw new Exception("Tamagochi-sized table or chair has no solid surface");
        foreach(string name in new[]{"CaveLeftWall","CaveRightWall","CaveBackWall","CaveCarpet"})
        {
            var panel=world.GetNode<MeshInstance3D>(name);
            if (panel.Mesh is not QuadMesh || panel.MaterialOverride is not ShaderMaterial)
                throw new Exception("Cave room lacks its inward-facing patterned surfaces");
        }
        player.Position=table.Position+Vector3.Left*.8f;
        if (player.MoveAndCollide(Vector3.Right*1.3f)==null) throw new Exception("Player can pass through cave furniture");
        friend.Position=new(30,0,15);
        var waterStart=GardenArt.Pond+new Vector3(5,-GardenArt.PondDepth,4);
        float Travel(params Key[] keys)
        {
            player.Position=waterStart; verticalSpeed=dashTime=pushResistance=0; cameraRig.Yaw=0;
            DriveShoreCheck(24,keys); return FlatDistance(waterStart,player.Position);
        }
        float walk=Travel(Key.D),run=Travel(Key.D,Key.Shift);
        if (walk<.8f || Mathf.Abs(walk-run)>.02f) throw new Exception($"Shift changes water speed: walk={walk}, run={run}");
        player.Position=waterStart; dashCooldown=dashTime=0;
        _UnhandledKeyInput(new InputEventKey { PhysicalKeycode=Key.Ctrl,Pressed=true });
        if (dashTime>0) throw new Exception("The player can dash in the pond");
        var swimmerAt=GardenArt.Pond+new Vector3(4,0,4);
        void Bump(CharacterBody3D swimmer)
        {
            swimmer.Position=swimmerAt; swimmer.Rotation=Vector3.Zero;
            player.Position=swimmerAt+new Vector3(0,-GardenArt.PondDepth,.85f); verticalSpeed=0; cameraRig.Yaw=0;
            var start=swimmer.Position; var playerStart=player.Position;
            DriveShoreCheck(28,Key.W);
            if (FlatDistance(start,swimmer.Position)<.4f || FlatDistance(playerStart,player.Position)<.6f || !GardenArt.IsPondWater(swimmer.Position))
                throw new Exception($"A swimming Tamagochi cannot be pushed aside: {start}/{swimmer.Position}");
        }
        Bump(friend); friend.Position=new(30,0,15);
        var guest=new GardenEgg { Data=new GardenEggState { Hatched=true,Tamagochi=new PetState { Swim=200 } } };
        world.AddChild(guest); Bump(guest); world.RemoveChild(guest); guest.QueueFree();
    }

    private void CheckGiftSwitchingAndWaterGait()
    {
        var skeleton=avatarWalk!.Skeleton;
        int ankle=skeleton.FindBone("Foot_L");
        float PeakFoot(bool wet)
        {
            var walk=AvatarWalk.FromScene(importedAvatar!)!; float peak=float.NegativeInfinity;
            for(int i=0;i<180;i++)
            {
                walk.Step(1f/60,2.3f,true,false,0,wet);
                peak=Mathf.Max(peak,skeleton.ToGlobal(skeleton.GetBoneGlobalPose(ankle).Origin).Y);
            }
            return peak;
        }
        float dry=PeakFoot(false),wet=PeakFoot(true);
        if (wet-dry<.20f) throw new Exception($"Water steps do not lift the feet above the water: {dry}/{wet}");
        pet=new PetState { Fullness=50,Fun=20 }; sleeping=false; following=false;
        moriInterests.Cancel(friend,friendArt); moriLeisure.Cancel(friendArt); moriTouch.Cancel();
        moriRising.Cancel(); tamagochiMotion.Reset();
        var car=world.GetNode<ToyCar>("ToyCar");
        friend.Position=new(30,0,15); friend.Rotation=Vector3.Zero;
        car.BeginPlay(friend,pet); car.PlayPose(friend,friendArt);
        var oldCar=car.Position;
        player.Position=car.Position+Vector3.Right*.15f;
        PushGardenObjects(player.Position+Vector3.Right*.3f);
        car.Advance(.1f); car.PlayPose(friend,friendArt);
        if (!car.Visible || car.Position.DistanceTo(oldCar)<.1f || car.Position.Y<-.03f)
            throw new Exception($"Pushing the played car lost it or reset its position: {oldCar}/{car.Position}");
        var food=new FruitTree { IsFeeder=true,Position=new(30,0,16) }; world.AddChild(food);
        player.Position=friend.Position+Vector3.Back; Face(friend.Position);
        heldFruit=food; food.Hold(HandPosition()); offerTime=eatTime=thinkTime=releasePose=0; pickingItem=false;
        UpdateOffering(.016f);
        if (offerTime<=0 || car.PlayActor!=null) throw new Exception("Giving fruit did not interrupt Mori's toy play");
        for(int i=0;i<160;i++) UpdateOffering(1f/60);
        if (eatTime<=0) throw new Exception("The replacement fruit was not accepted");
        player.Position=friend.Position+Vector3.Right*3; UpdateOffering(.016f);
        if (heldFruit!=null || eatTime>0 || !moriInterests.HasMeal) throw new Exception("The player did not get free hands while the Tamagochi kept eating");
        var flute=world.GetNode<ToyCar>("Flute");
        player.Position=friend.Position+Vector3.Back; Face(friend.Position);
        heldToy=flute; flute.Hold(HandPosition()); UpdateOffering(.016f);
        if (offerTime<=0 || moriInterests.HasMeal) throw new Exception("A new instrument did not interrupt the existing meal");
        offerTime=thinkTime=0; heldToy=null; flute.Toss(Vector3.Zero); FinishOffer();
        world.RemoveChild(food); food.QueueFree();
        var guest=new GardenEgg { Data=new GardenEggState { Hatched=true,Tamagochi=new PetState { Fullness=20,Fun=20 } },Position=new(40,0,15) };
        world.AddChild(guest);
        var rattle=world.GetNode<ToyCar>("Rattle"); rattle.BeginPlay(guest,guest.Tamagochi!); rattle.PlayPose(guest,guest.Art);
        player.Position=guest.Position+Vector3.Back; Face(guest.Position);
        heldToy=flute; flute.Hold(HandPosition()); UpdateOffering(.016f);
        if (offeredResident!=guest || offerTime<=0 || rattle.PlayActor!=null)
            throw new Exception("A resident Tamagochi did not switch from the rattle to a new gift");
        offerTime=thinkTime=0; heldToy=null; flute.Toss(Vector3.Zero); FinishOffer();
        world.RemoveChild(guest); guest.QueueFree();
        var parrot=world.GetNode<TrainingAnimal>("Parrot");
        if (parrot.AnimalName!="Parrot" || parrot.Skill!=AnimalSkill.Fly) throw new Exception("The parrot is missing or trains the wrong skill");
        player.Position=friend.Position+Vector3.Back; Face(friend.Position);
        heldAnimal=parrot; int flight=pet.Stat("Fly").Level*100+pet.Stat("Fly").Progress; RunOfferCheck();
        if (heldAnimal!=null || pet.Stat("Fly").Level*100+pet.Stat("Fly").Progress!=flight+48 || parrot.Available) throw new Exception("The parrot gift did not train flight");
        ImportedTamagochi.ClearActionPause(friendArt);
    }

    private void CheckGardenExpansionAndRest()
    {
        foreach(var route in TamagochiLeisure.Routes)
        {
            float distance=0;
            for(int i=1;i<route.Length;i++) distance+=route[i].DistanceTo(route[i-1]);
            if (distance<30 || route[0].DistanceTo(route[^1])/distance<.98f)
                throw new Exception("A walking route is short or doubles back");
        }
        var neighbors=new List<GardenEgg>();
        friend.Position=new(21,0,15);
        var contacts=new List<TamagochiContacts.Member> { new(friend,true) };
        for(int i=0;i<4;i++)
        {
            var actor=new GardenEgg { Data=new GardenEggState { Hatched=true,Tamagochi=new PetState() },Position=friend.Position };
            world.AddChild(actor); neighbors.Add(actor); contacts.Add(new(actor));
        }
        for(int i=0;i<6;i++) TamagochiContacts.Resolve(contacts);
        for(int i=0;i<contacts.Count;i++) for(int j=i+1;j<contacts.Count;j++)
            if (FlatDistance(contacts[i].Body.Position,contacts[j].Body.Position)<.338f)
                throw new Exception("Tamagochi bodies still overlap after pushing each other");
        foreach(var actor in neighbors) { world.RemoveChild(actor); actor.QueueFree(); }
        var guest=new GardenEgg { Data=new GardenEggState { Hatched=true,Tamagochi=new PetState() },Position=GardenLandscape.IslandLanding+Vector3.Right*.45f };
        world.AddChild(guest);
        MainActivity.CancelAction("Island rest fixture setup");
        var places=Reservations;
        var firstNap=new IslandNap { Spaces=places }; var secondNap=new IslandNap { Spaces=places };
        var firstMotion=new TamagochiMotion(); var secondMotion=new TamagochiMotion();
        var sleepyA=new PetState { Energy=45 }; var sleepyB=new PetState { Energy=45 };
        friend.Position=GardenLandscape.IslandLanding;
        bool settledA=false,settledB=false;
        for(int i=0;i<7200 && (!firstNap.IsNapping || !secondNap.IsNapping);i++)
        {
            if (!firstNap.IsNapping) firstNap.Step(friend,friendArt,sleepyA,firstMotion,1f/60);
            if (!secondNap.IsNapping) secondNap.Step(guest,guest.Art,sleepyB,secondMotion,1f/60);
            settledA|=firstNap.IsSettling; settledB|=secondNap.IsSettling;
            TamagochiContacts.Resolve(new TamagochiContacts.Member[]{new(friend),new(guest)});
        }
        if (!firstNap.IsNapping || !secondNap.IsNapping || !settledA || !settledB ||
            firstNap.NapSpot==secondNap.NapSpot || FlatDistance(friend.Position,guest.Position)<.60f)
            throw new Exception($"Island naps did not reserve separate places: {friend.Position}/{guest.Position}, settling={settledA}/{settledB}");
        var islandAction=MainActivity.Coordinator.Lifecycle!.Current;
        bool releasedWhileReturning=false;
        for(int frames=0;frames<7200 && firstNap.IsVisiting;frames++)
        {
            firstNap.Step(friend,friendArt,sleepyA,firstMotion,1f/60);
            if(islandAction is {Phase:TamagochiActionPhase.Recovering,Outcome:null} &&
                !Reservations.Entries.Any(lease=>lease.Owner.ActionId==islandAction.Id))releasedWhileReturning=true;
        }
        if(!releasedWhileReturning || islandAction is not {Type:"Island nap",Outcome:TamagochiActionOutcome.Success})
            throw new Exception("Island nap did not release its spot and retain ownership until returning");
        firstNap.Cancel(friendArt); secondNap.Cancel(guest.Art);
        var fullNap=new IslandNap(); var fullMotion=new TamagochiMotion(); var rested=new PetState { Energy=100 };
        for(int i=0;i<600;i++)
        {
            fullNap.Step(friend,friendArt,rested,fullMotion,1f/60);
            if (fullNap.IsNapping || fullNap.IsSettling) throw new Exception("Fully rested Tamagochi began a nap");
        }
        fullNap.Cancel(friendArt);
        var sky=new TamagochiLeisure(); var hungryTired=new PetState { Energy=5,Fullness=5 };
        friend.Position=new(11,0,10); sky.BeginSky(friend.Position);
        if (!sky.Step(friend,friendArt,hungryTired,new TamagochiMotion(),.02f,true) || !sky.WatchingSky)
            throw new Exception("Sky watching was incorrectly gated by energy or hunger");
        sky.Cancel(friendArt);
        world.RemoveChild(guest); guest.QueueFree();

        player.Position=kitchen+Vector3.Back*1.65f; verticalSpeed=0; cameraRig.Yaw=0;
        _UnhandledKeyInput(new InputEventKey { PhysicalKeycode=Key.Space,Pressed=true });
        DriveShoreCheck(27,Key.W);
        for(int i=0;i<110;i++) MovePlayer(1f/60);
        if (Mathf.Abs(player.Position.Y-.375f)>.035f)
            throw new Exception($"Player could not jump onto the feeder: {player.Position}");
        player.Position=GardenLandscape.IslandSteps[1]; verticalSpeed=0;
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=Key.D,Keycode=Key.D,Pressed=true }); Input.FlushBufferedEvents();
        float fallPose=0;
        for(int i=0;i<30;i++) { MovePlayer(1f/60); fallPose=Mathf.Max(fallPose,avatarWalk!.AirPose); }
        Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=Key.D,Keycode=Key.D,Pressed=false }); Input.FlushBufferedEvents();
        if (fallPose>.15f) throw new Exception("Stepping off a pond stone triggered the jumping/falling pose");
        player.Position=new(30,0,GardenArt.RearBoundary+1);
        if (player.MoveAndCollide(Vector3.Forward*3)==null)
            throw new Exception("The back of the waterfall mountain is still accessible");
        if (GardenArt.RelocateFromRear(new(-7,0,-45)).Z<GardenArt.RearBoundary)
            throw new Exception("An old rear-grove position was not relocated");
        carrying=true; SwitchZone(GardenZone.Lobby);
        portalCooldown=0; player.Position=ZoneArt.PlazaCoastalGate; CheckPortals();
        if (destination!=GardenZone.CoastalCove || transition<0) throw new Exception("Plaza did not open Coastal Cove");
        AdvanceTransition(.36f); AdvanceTransition(.36f);
        if (zone!=GardenZone.CoastalCove || !friend.Visible || ZoneArt.Title(zone)!="COASTAL COVE")
            throw new Exception("The separate coastal garden did not load with Mori");
        carrying=false; player.Position=new(2,0,-10);
        paused=true; slotMode=SlotMode.Save; RefreshSaveSlots(); saveSlots.Select(19); SaveToSlot();
        var coastSave=SaveStore.LoadSlot(SlotPath(19));
        if (coastSave?.ManualLocation?.Zone!=(int)GardenZone.CoastalCove) throw new Exception("Coastal save did not retain its zone");
        paused=false; slotMode=SlotMode.Closed;
        portalCooldown=0; player.Position=new(0,0,-18); CheckPortals(); AdvanceTransition(.36f); AdvanceTransition(.36f);
        if (zone!=GardenZone.Lobby) throw new Exception("Coastal garden had no return to the plaza");
        paused=true; slotMode=SlotMode.Load; RefreshSaveSlots(); saveSlots.Select(19); LoadFromSlot();
        if (zone!=GardenZone.CoastalCove || FlatDistance(player.Position,new(2,0,-10))>.03f)
            throw new Exception("Loading a coastal save did not restore the new garden and position");
        carrying=true; SwitchZone(GardenZone.Garden); carrying=false;
    }

    private void CheckContactsRoutesAndFruitFall()
    {
        player.Position=new(13,0,13); friend.Position=new(13,0,12.5f);
        cameraRig.Yaw=0; verticalSpeed=0; carrying=false;
        var tamagochiFrom=friend.Position;
        DriveShoreCheck(22,Key.W);
        if (FlatDistance(tamagochiFrom,friend.Position)<.35f || FlatDistance(player.Position,friend.Position)<.45f)
            throw new Exception("Player passed through the Tamagochi instead of pushing it");
        friend.Position=new(20,0,14);
        var fruit=new FruitTree { IsFeeder=true,SingleUse=true,Position=new(13,0,12.5f) };
        world.AddChild(fruit);
        player.Position=new(13,0,13.2f);
        var fruitFrom=fruit.FruitPosition;
        DriveShoreCheck(22,Key.W);
        if (FlatDistance(fruitFrom,fruit.FruitPosition)<.35f || FlatDistance(player.Position,fruit.FruitPosition)<.43f)
            throw new Exception("Player passed through a grounded fruit");
        fruit.QueueFree();
        var instrument=world.GetNode<ToyCar>("ElectricGuitar");
        instrument.FinishBall(); instrument.Position=new(13,0,12.5f);
        player.Position=new(13,0,13.2f);
        var itemFrom=instrument.Position;
        DriveShoreCheck(22,Key.W);
        if (FlatDistance(itemFrom,instrument.Position)<.35f)
            throw new Exception("Player passed through a grounded instrument");
        var full=new PetState { Fun=100,FavoriteToy="Beach Ball" };
        foreach(var item in world.GetChildren().OfType<ToyCar>())
            if (item.BeginPlay(friend,full) || item.Available(friend,full))
                throw new Exception("A Tamagochi without entertainment need started playing");
        var nearlyFull=new PetState { Fun=98 };
        if (!instrument.BeginPlay(friend,nearlyFull)) throw new Exception("A Tamagochi with entertainment need could not play");
        instrument.Advance(3);
        if (nearlyFull.Fun!=100 || !instrument.PlayedBy(friend))
            throw new Exception("Instrument play should finish its minute even after entertainment filled");
        instrument.Advance(57.5f);
        if (instrument.PlayedBy(friend)) throw new Exception("Instrument play exceeded its minute");

        var walk=new TamagochiMotion(); var leisure=new TamagochiLeisure(); var visitor=new PetState { Energy=90,Fullness=80 };
        friend.Position=new(0,0,12);
        leisure.BeginSky(friend.Position);
        if (!leisure.Step(friend,friendArt,visitor,walk,.02f,true) || !leisure.WatchingSky)
            throw new Exception("The unmarked sky-watching destination was not used");
        for(int i=0;i<100;i++){leisure.Step(friend,friendArt,visitor,walk,1f/60,true);friendArt._PhysicsProcess(1f/60);}
        if (Mathf.Abs(friendArt.GlobalBasis.Y.Normalized().Dot(Vector3.Up))>.55f)
            throw new Exception("Sky watcher did not recline supported by its paws");
        var eye=(MeshInstance3D)friendArt.FindChild("Left_Eye",true,false);
        // A blink in progress hides the eye for a moment too: let it finish, then the eyes must be open.
        for(int i=0;i<12 && friendArt is ImportedTamagochi { BlinkAmount:>0 };i++){leisure.Step(friend,friendArt,visitor,walk,1f/60,true);friendArt._PhysicsProcess(1f/60);}
        if (!eye.Visible) throw new Exception($"Sky watcher fell asleep instead of looking at the sky (blink {(friendArt as ImportedTamagochi)?.BlinkAmount:0.00}, pose {(friendArt as ImportedTamagochi)?.PoseKind})");
        leisure.Cancel(friendArt);
        friend.Position=TamagochiRest.Bed+new Vector3(-2.1f,0,0);
        var detour=new TamagochiWander(); var goal=TamagochiRest.Bed+new Vector3(2.4f,0,0);
        for(int i=0;i<1400 && FlatDistance(friend.Position,goal)>.3f;i++)
        {
            var heading=detour.Steer(friend,goal-friend.Position,1f/60);
            walk.Step(friend,heading,visitor,false,false,1f/60,false,out _);
        }
        if (FlatDistance(friend.Position,goal)>.35f)
            throw new Exception($"Tamagochi did not get around the bed: {friend.Position}");
        foreach (int route in new[]{0,1,2})
        {
            friend.Position=TamagochiLeisure.Routes[route][0];
            leisure.BeginRoute(route);
            for(int i=0;i<420;i++) leisure.Step(friend,friendArt,visitor,walk,1f/60,true);
            if (FlatDistance(friend.Position,TamagochiLeisure.Routes[route][0])<.5f)
                throw new Exception("A walking route left the Tamagochi standing still: "+route);
            leisure.Cancel(friendArt);
        }
        var treeState=new GardenTreeState { X=19,Z=13 };
        var tree=new FruitTree { Position=new(19,0,13),TreeState=treeState };
        world.AddChild(tree);
        tree.UpdateFruit(599);
        if (!tree.OnBranch) throw new Exception("Ripe fruit fell before ten minutes");
        tree.CaptureState();
        var restored=new FruitTree { Position=new(23,0,13),TreeState=treeState };
        world.AddChild(restored);
        restored.UpdateFruit(.9f);
        if (!restored.OnBranch) throw new Exception("Restored fruit timer did not preserve the boundary");
        restored.UpdateFruit(.11f);
        if (restored.OnBranch) throw new Exception("Ripe fruit did not fall after ten garden minutes");
        RemoveTree(tree); RemoveTree(restored);
    }

    private void CheckMusicAndSwimmingRestrictions()
    {
        var lead=new GardenEgg { Data=new GardenEggState { Hatched=true,Tamagochi=new PetState { Fun=20 } },Position=new(23,0,14) };
        world.AddChild(lead);
        friend.Position=new(22,0,14); player.Position=new(25,0,17);
        var first=new PetState { Fun=30,Energy=90,Fullness=80 };
        var second=lead.Tamagochi!;
        var root=new PetState();
        var guitar=world.GetNode<ToyCar>("ElectricGuitar");
        var piano=world.GetNode<ToyCar>("Synthesizer");
        guitar.FinishBall(); piano.FinishBall();
        piano.Position=new(22.3f,0,14);
        if (!guitar.BeginPlay(lead,second)) throw new Exception("Musician did not start playing");
        guitar.PlayPose(lead,lead.Art);
        var members=new TamagochiIntroductions.Candidate[]{new("main",friend,friendArt,first),new("lead",lead,lead.Art,second)};
        var link=root.SocialLink("main","lead",true)!; link.SetScoreFrom("main",-20);
        var group=new TamagochiMusicGroup();
        if (group.TryJoin(root,members,new[]{members[0]},new[]{guitar,piano}))
            throw new Exception("A Tamagochi joined a musician it dislikes");
        link.SetScoreFrom("main",0);
        if (!group.TryJoin(root,members,new[]{members[0]},new[]{guitar,piano}))
            throw new Exception("Neutral Tamagochi did not spontaneously join music");
        for(int i=0;i<1800 && group.Active;i++)
        {
            guitar.Advance(1f/60);
            group.Advance(1f/60,root,members,System.Array.Empty<TamagochiIntroductions.Candidate>(),new[]{guitar,piano});
        }
        if (group.Active || !piano.PlayedBy(friend) || !guitar.PlayedBy(lead))
            throw new Exception("The musical duet did not begin with separate instruments");
        piano.Advance(.4f); piano.PlayPose(friend,friendArt); // past the short lift from the ground
        if (piano.GetNodeOrNull<Node3D>("ShoulderStrap")?.Visible!=true || piano.Basis.Z.Dot(friend.Basis.Z)>-.9f)
            throw new Exception("Synthesizer strap or keyboard orientation is wrong");
        piano.Advance(59.5f);
        if (!piano.PlayedBy(friend)) throw new Exception("Music stopped before one minute");
        guitar.FinishBall();
        if (piano.Performing) throw new Exception("The ensemble kept playing after one member stopped");
        piano.Advance(.6f); guitar.Advance(65);
        if (piano.PlayedBy(friend)) throw new Exception("Music did not finish after one minute");
        world.RemoveChild(lead); lead.QueueFree();

        var bouncing=new ToyCar(); world.AddChild(bouncing); bouncing.Position=new(24,.45f,12);
        bouncing.Toss(Vector3.Forward*2.8f+Vector3.Up*2.4f);
        for(int i=0;i<400 && !bouncing.CanPickUp;i++) bouncing.Advance(1f/120);
        if (!bouncing.CanPickUp || bouncing.BounceCount!=2 || bouncing.Position.Z>=11.8f)
            throw new Exception("Discarded object did not land with exactly two bounces");
        world.RemoveChild(bouncing); bouncing.QueueFree();

        tamagochiMotion.Reset(); friend.Position=GardenArt.Pond+Vector3.Right*4;
        player.Position=friend.Position+Vector3.Back*.9f; Face(friend.Position);
        sleeping=false; carrying=false; petCooldown=0; pet.Fullness=30;
        FinishOffer();
        var food=new FruitTree { IsFeeder=true,SingleUse=true }; world.AddChild(food);
        heldFruit=food; food.Hold(HandPosition());
        UpdateOffering(.1f);
        if (offerTime>0 || thinkTime>0 || eatTime>0 || heldFruit!=food)
            throw new Exception("A swimming Tamagochi accepted a gift");
        heldFruit=null; world.RemoveChild(food); food.QueueFree();
        int care=pet.Care; float joy=pet.Joy;
        PetFriend();
        if (pet.Care!=care || pet.Joy!=joy || pettingTime>0 || CanPetMori())
            throw new Exception("Petting a swimming Tamagochi produced a reaction");
        var swimmer=new GardenEgg { Data=new GardenEggState { Hatched=true,Tamagochi=new PetState() },Position=friend.Position+Vector3.Left };
        world.AddChild(swimmer);
        if (swimmer.CanPet || swimmer.CanReceive) throw new Exception("Resident swimmer allowed petting or gifts");
        swimmer.Pet(); if (swimmer.Tamagochi!.Care!=0) throw new Exception("Resident swimmer reacted to petting");
        world.RemoveChild(swimmer); swimmer.QueueFree();
        pet.Bond=PetState.CallBondThreshold;
        _UnhandledKeyInput(new InputEventKey { PhysicalKeycode=Key.Q,Pressed=true });
        if (callTime<=0) throw new Exception("A swimming Tamagochi stopped responding to calls");
        callTime=0; following=false; friend.Position=new(27,0,12);
        var groundWalk=new TamagochiMotion(); var walkingPet=new PetState { Run=80 };
        ImportedTamagochi.ApplyDevelopment(friendArt,walkingPet);
        for(int i=0;i<180;i++)
        {
            groundWalk.Step(friend,Vector3.Back*2,walkingPet,false,false,1f/60,false,out _);
            ImportedTamagochi.MovePose(friendArt,i*.10f,true,false,false,false,false,false);
            ((ImportedTamagochi)friendArt)._PhysicsProcess(1f/60);
            if (i>2 && (Mathf.Abs(friend.Position.Y)>.04f || Mathf.Abs(((ImportedTamagochi)friendArt).LowestSole()-.003f)>.014f))
                throw new Exception($"Walking Tamagochi lost contact with flat grass: origin={friend.Position.Y}, sole={((ImportedTamagochi)friendArt).LowestSole()}");
        }
        if (details.FindChildren("*","Label",true,false).OfType<Label>().Any(l=>l.Text.Contains("readiness",StringComparison.OrdinalIgnoreCase)))
            throw new Exception("Hidden courtship readiness leaked into the card");
    }

    private void CheckBallAndInstruments()
    {
        var other=new GardenEgg { Data=new GardenEggState { Hatched=true,Tamagochi=new PetState() },Position=new(14,0,12) };
        world.AddChild(other);
        var prop=world.GetNode<ToyCar>("BeachBall");
        var root=new PetState();
        var first=new PetState { Sociability=80,Fun=0 };
        var second=other.Tamagochi!;
        var a=new TamagochiIntroductions.Candidate("a",friend,friendArt,first);
        var b=new TamagochiIntroductions.Candidate("b",other,other.Art,second);
        var both=new[]{a,b};
        var link=root.SocialLink("a","b",true)!; link.Met=link.Introduced=true;
        void Setup()
        {
            friend.Position=new(13,0,12); other.Position=new(14.3f,0,12);
            first.Fun=second.Fun=0; first.Joy=second.Joy=80; second.Energy=80;
            second.Manners=10; first.Energy=80; link.SetScoreFrom("a",20); link.SetScoreFrom("b",20);
            prop.FinishBall();
            if (!prop.BeginPlay(friend,first)) throw new Exception("Beach ball could not be picked up for play");
        }
        GD.Seed(914);TamagochiToyAutonomy.For(first).Bind("ball-smoke-a");TamagochiToyAutonomy.For(second).Bind("fixture-peer");
        Setup();prop.Position=friend.Position+Vector3.Back*.38f;second.SocialNeed=first.SocialNeed=80;first.Sociability=100;
        var test=new TamagochiBallGame(_=>true,BallVariant.Ground);
        bool thought=false,roll=false,chase=false,hit=false;
        for(int i=0;i<3000;i++)
        {
            prop.Advance(1f/30);test.Advance(1f/30,root,both,both,new[]{prop});
            thought|=test.Stage=="Consider";roll|=test.Stage=="Toss";chase|=test.Stage=="Fetch";hit|=test.Stage=="Hit";
            if(i>2 && !test.Active)break;
        }
        if(!thought || !roll || !chase || !hit || test.Active || second.Fun<=0 || test.HitsByPartner==0 || test.AlternationErrors!=0)
            throw new Exception($"Ground ball session failed: thought={thought}, roll={roll}, chase={chase}, hit={hit}, stage={test.Stage}, passes={test.CompletedPasses}, invites={test.Invitations}, accepted={test.Accepted}, refused={test.Refused}, free={test.FreePeersSeen}, eligible={test.EligiblePeersSeen}, reason={test.LastInvitationReason}");
        foreach(int response in new[]{0,1,2})
        {
            Setup();prop.Position=friend.Position+Vector3.Back*.38f;test=new TamagochiBallGame(_=>true,BallVariant.Ground);
            if(response==0)link.SetScoreFrom("b",-30);
            else{second.Energy=35;second.Joy=20;second.Manners=response==1 ? 90 : 10;}
            bool refused=false;string relations=System.Text.Json.JsonSerializer.Serialize(root.SocialLinks);
            for(int i=0;i<3000;i++)
            {
                prop.Advance(1f/30);test.Advance(1f/30,root,both,both,new[]{prop});refused|=test.Stage=="Refuse";
                if(i>2 && !test.Active)break;
            }
            if((!refused && response!=0) || test.SharedCompleted>0 || test.Active || relations!=System.Text.Json.JsonSerializer.Serialize(root.SocialLinks))
                throw new Exception("Receiver refusal must remain visible, bounded and relationship-neutral: "+response);
        }
        Setup();test=new TamagochiBallGame(null,BallVariant.Ground);test.Advance(.1f,root,both,both,new[]{prop});
        prop.TakeFromPlay();test.Advance(.1f,root,both,both,new[]{prop});
        if(test.Active)throw new Exception("Taking the ball did not free both Tamagochi");
        foreach (string name in new[]{"ElectricGuitar","Synthesizer"})
        {
            var instrument=world.GetNode<ToyCar>(name); first.Fun=0;
            if (!instrument.BeginPlay(friend,first) || !instrument.PlayPose(friend,friendArt) ||
                instrument.GetNodeOrNull<AudioStreamPlayer3D>(NodeNames.TamagochiCue)?.Stream==null)
                throw new Exception("Instrument animation or sound missing: "+name);
            instrument.Advance(instrument.PlayDuration+.5f);
            if (instrument.PlayedBy(friend)) throw new Exception("Instrument was not placed after playing");
        }
        other.QueueFree();
        ImportedTamagochi.ClearBallReaction(friendArt);
    }

    private void CheckFruitVarietiesAndSeeds()
    {
        foreach (string favorite in FruitKinds.Special)
        {
            var taster=new PetState { FavoriteFruit=favorite,Fullness=15,Glutton=true };
            foreach (string kind in FruitKinds.Special)
            {
                var food=new FruitTree { IsFeeder=true,SingleUse=true,FruitKind=kind };
                world.AddChild(food);
                var taste=new FruitMeal();
                int bond=taster.Bond;
                float affection=taster.RelationshipWith();
                float fullness=taster.Fullness;
                taste.Begin(food,taster,friend.Position,givenBy:GameContext.ActiveCharacter);
                taste.Advance(.90f,food,taster,friendArt,friend.Position+Vector3.Up*.22f);
                if (food.Bites!=0) throw new Exception("A special fruit shrank before the tasting animation");
                taste.Advance(.11f,food,taster,friendArt,friend.Position+Vector3.Up*.22f);
                if (kind==favorite)
                {
                    if (food.Bites!=1 || taster.Bond!=bond+1 || taster.RelationshipWith()!=affection+1 ||
                        taster.Fullness<=fullness || taste.Rejected)
                        throw new Exception("A favorite fruit did not award the giver one extra affection point");
                    taste.Begin(food,taster,friend.Position,givenBy:GameContext.ActiveCharacter);
                    taste.Advance(1.01f,food,taster,friendArt,friend.Position+Vector3.Up*.22f);
                    if (taster.RelationshipWith()!=affection+1) throw new Exception("A partially eaten fruit awarded the favorite bonus twice");
                }
                else
                {
                    if (!taste.Rejected || !taste.RejectedForTaste || food.Bites!=0 ||
                        taster.Fullness!=fullness || taster.Bond!=bond || taster.RelationshipWith()!=affection)
                        throw new Exception("A Tamagochi ate an unfavorite special fruit");
                    taste.ThrowBehind(food,friend,friendArt);
                    var orb=friendArt.GetNode<EmotionOrb>(NodeNames.MoodOrb);
                    if (orb.CurrentGlyph!="spring") throw new Exception("Taste refusal did not show a spring");
                    orb._PhysicsProcess(1.01f);
                    if (orb.CurrentGlyph=="spring") throw new Exception("Taste refusal spring lasted longer than one second");
                }
                food.QueueFree();
            }
        }
        foreach (var entry in new[]{pet}.Concat(pet.GardenEggs.Where(egg=>egg.Tamagochi!=null).Select(egg=>egg.Tamagochi!)))
            if (!FruitKinds.IsSpecial(entry.FavoriteFruit)) throw new Exception("A Tamagochi has no innate special fruit preference");

        showBag=true;
        pet.Stars=100;
        for (int i=0;i<FruitKinds.Special.Length;i++)
        {
            shopColor=ShopEggs.Length+1+i;
            int before=pet.FruitCount(FruitKinds.Special[i]);
            BuyShopItem();
            if (pet.FruitCount(FruitKinds.Special[i])!=before+1) throw new Exception("New shop fruit was not added to the bag");
        }
        for (int i=0;i<FruitKinds.ShopSeeds.Length;i++)
        {
            shopColor=ShopEggs.Length+1+FruitKinds.Special.Length+i;
            BuyShopItem();
            if (pet.SeedCount(FruitKinds.ShopSeeds[i])<=0) throw new Exception("Tree seed could not be bought");
        }
        if(pet.GardenTrees==null)
        {
            // This portion of the smoke suite installs a fresh PetState while exercising fruit tools.
            // Rebind the orchard before testing identity-based removal.
            EnsureGardenTrees();
            foreach(var old in GardenTrees.Where(t=>t.TreeState!=null).ToArray())RemoveTree(old);
            foreach(var state in pet.GardenTrees!)AddCultivatedPlant(state);
        }
        RefreshBagCatalog();
        player.Position=new(35,0,16);
        bagSeeds.Select(1);
        int seeds=pet.SeedCount(FruitKinds.Blue);
        PlantSelectedSeed();
        if (pet.GardenTrees!.Count!=7 || pet.SeedCount(FruitKinds.Blue)!=seeds)
            throw new Exception("Planting an eighth tree consumed a seed or exceeded the limit");
        ClosePlantUi();
        pet.SeedBag[FruitKinds.Moonblossom]=1; // Mission reward fixture also exercises the existing planting path.
        for (int i=0;i<FruitKinds.Growable.Length;i++)
        {
            var original=world.GetChildren().OfType<FruitTree>().First(tree=>!tree.IsFeeder && tree.TreeState!=null);
            var position=original.Position;
            player.Position=position+Vector3.Back*1.9f;
            var kind=GardenPlants.Inventory[i];
            seeds=pet.SeedCount(kind.Id);
            var removed=original.TreeState!;
            OpenPlantCard(removed);
            RemoveInspectedPlant();
            if(!pet.GardenTrees.Contains(removed))throw new Exception("Tree removal skipped confirmation");
            RemoveInspectedPlant();
            if(pet.GardenTrees.Contains(removed))throw new Exception("Tree removal did not clear the slot");
            var state=InstallPlant(kind,position);
            var planted=(FruitTree)PlantNode(state)!;
            if (pet.GardenTrees.Count!=7 || planted.Kind!=kind.Id || planted.Mature || planted.CanShake ||
                pet.SeedCount(kind.Id)!=seeds-1 ||
                world.GetChildren().OfType<FruitTree>().Count(tree=>!tree.IsFeeder)!=7)
                throw new Exception("Planting into a freed tree slot failed.");
            foreach (var slot in planted.Slots) slot.UpdateFruit(180,1);
            if (!planted.Mature || planted.CanShake) throw new Exception("New tree did not mature before fruit ripening");
        }
        Save();
        var loaded=SaveStore.Load(savePath,out _);
        if (loaded.GardenTrees?.Count!=7 || loaded.SeedBag.Keys.Any(key=>key==FruitKinds.Heart) ||
            loaded.SpecialFruitBag.Count!=4 || loaded.FavoriteFruit!=pet.FavoriteFruit)
            throw new Exception("Fruit inventory, innate taste, or planted trees did not survive save and reload");
        showBag=false;
    }

    private void CheckIntroductions()
    {
        var otherState=new PetState { Name="Hazel",Sociability=80 };
        var eggState=new GardenEggState { Hatched=true,Color="Pink",Tamagochi=otherState,X=14,Z=12 };
        var other=new GardenEgg { Data=eggState,Position=new(14,0,12) };
        world.AddChild(other);
        pet.GardenEggs.Add(eggState);
        pet.Sociability=25;
        friend.Position=new(13,0,12);
        var test=new TamagochiIntroductions();
        IReadOnlyList<TamagochiIntroductions.Candidate> Eligible() =>
            new TamagochiIntroductions.Candidate[]{new("main",friend,friendArt,pet),new(eggState.Id,other,other.Art,otherState)};
        int saves=0;
        bool thought=false, idea=false, smiled=false, touched=false;float nearest=9;
        var mainOrb=friendArt.GetNode<EmotionOrb>(NodeNames.MoodOrb);
        var eye=(MeshInstance3D)other.Art.FindChild("Left_Eye",true,false);
        var firstPaw=(Node3D)friendArt.FindChild("PaddleR",true,false);
        var secondPaw=(Node3D)other.Art.FindChild("PaddleR",true,false);
        for (int i=0;i<1050;i++)
        {
            test.Advance(1f/60,pet,Eligible,()=>saves++);
            friendArt._PhysicsProcess(1f/60);other.Art._PhysicsProcess(1f/60);
            thought|=mainOrb.CurrentGlyph=="?";
            idea|=mainOrb.CurrentGlyph=="!";
            smiled|=saves==1 && other.Art is ImportedTamagochi { Expression:TamagochiExpression.Happy };
            if(test.Active && saves==0)nearest=Mathf.Min(nearest,firstPaw.ToGlobal(ImportedTamagochi.PaddleTipLocal(firstPaw)).DistanceTo(secondPaw.ToGlobal(ImportedTamagochi.PaddleTipLocal(secondPaw))));
            touched|=test.Active && saves==0 &&
                firstPaw.ToGlobal(ImportedTamagochi.PaddleTipLocal(firstPaw)).DistanceTo(secondPaw.ToGlobal(ImportedTamagochi.PaddleTipLocal(secondPaw)))<.045f;
        }
        var link=pet.SocialLink(eggState.Id,"main");
        if (!thought || !idea || !smiled || !touched || saves!=1 || test.Active || link is not { Met:true,Introduced:true } ||
            link.Status!="Acquaintance" || FlatDistance(friend.Position,other.Position)>.375f)
            throw new Exception($"Tamagochi did not complete a single reciprocal introduction (thought {thought}, idea {idea}, smiled {smiled}, touched {touched}, saves {saves}, active {test.Active}, link {link?.Status}, apart {FlatDistance(friend.Position,other.Position):0.000}, nearest paws {nearest:0.000})");
        OpenRelationships();
        int index=relationshipIds.IndexOf(eggState.Id);
        if (index<0) throw new Exception("The other Tamagochi was missing from Relationships");
        relationshipPeers.Select(index);
        relationshipDetailsOpen=true;
        RefreshRelationshipDetail();
        if (!relationshipDetail.Text.StartsWith("✓") || relationshipMeter.Value!=link.Score)
            throw new Exception("Relationship details did not show the saved introduction");
        CloseRelationships();
        memoriesOpen=false;if(memoriesPanel!=null)memoriesPanel.Hide();specialMarksPanel?.Hide();
        if(albumOpen)CloseAlbum();

        string folder=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(savePath)!,"social-editor");
        var bridge=new TamagochiEditorBridge(folder);
        var roster=new Dictionary<string,PetState> { ["main"]=pet,[eggState.Id]=otherState };
        bridge.Poll(roster,true);
        var document=System.Text.Json.Nodes.JsonNode.Parse(System.IO.File.ReadAllText(
            System.IO.Path.Combine(folder,"tamagochi-editor-state.json")))!;
        string request=System.Text.Json.JsonSerializer.Serialize(new
        {
            session=document["session"]!.GetValue<string>(),id=Guid.NewGuid().ToString(),target=eggState.Id,
            patch=new Dictionary<string,int>(),relationship=new { other="main",met=false,score=-30 }
        });
        System.IO.File.WriteAllText(System.IO.Path.Combine(folder,"tamagochi-editor-request.json"),request);
        if (bridge.Poll(roster,true)==null || link.Met || !link.Introduced || link.StatusFrom(eggState.Id)!="Rival")
            throw new Exception("Editor could not change the reciprocal introduction checkbox and affinity");
        for (int i=0;i<240;i++) test.Advance(1f/60,pet,Eligible,()=>saves++);
        Save();
        var loaded=SaveStore.Load(savePath,out _).SocialLink(eggState.Id,"main");
        if (saves!=1 || test.Active || (loaded is not { Met:false,Introduced:true } || loaded.ScoreFrom(eggState.Id)!=-30))
            throw new Exception("A pair repeated its introduction or failed to save the editor change");
    }

    // A sleeping Tamagochi rests on its back and heels: the body leans up by .19 rad on the back and lies level on a side.
    private static float SleepRoll(Node3D art)=>Mathf.Asin(Mathf.Clamp(art.GlobalBasis.X.Normalized().Y,-1,1));
    private static float SleepRecline(Node3D art)=>.19f*(1-Mathf.Min(1,Mathf.Abs(SleepRoll(art))/Mathf.DegToRad(88)));
    private static float SleepTiltError(Node3D art)=>
        Mathf.Abs(art.GlobalBasis.Y.Normalized().Y-Mathf.Sin(SleepRecline(art))*Mathf.Cos(SleepRoll(art)));

    private void CheckSleepAndWandering()
    {
        friend.Rotation=new(0,1.1f,0);
        ImportedTamagochi.SleepPose(friendArt,0);
        Vector3 length=friendArt.GlobalBasis.Y.Normalized();length.Y=0;length=length.Normalized();
        foreach (float at in new[]{6.6f,12f,18.8f,23f,31.5f})
        {
            ImportedTamagochi.SleepPose(friendArt,at,15);
            var axis=friendArt.GlobalBasis.Y.Normalized();
            if (axis.Dot(length)<Mathf.Cos(SleepRecline(friendArt))-.001f || SleepTiltError(friendArt)>.01f)
                throw new Exception("A sleeping Tamagochi changed direction or sat up while rolling");
        }
        var paw=(Node3D)friendArt.FindChild("PaddleR",true,false);
        ImportedTamagochi.SleepPose(friendArt,23,15);
        float scratching=paw.Rotation.X;
        ImportedTamagochi.SleepPose(friendArt,23,90);
        if (scratching<.45f || paw.Rotation.X>0)
            throw new Exception("Manners did not control scratching in sleep");
        ImportedTamagochi.CloseEyes(friendArt,false);
        var recover=new TamagochiMotion();
        recover.Tumble();
        if (!recover.Recover(friendArt,2.99f) || friendArt.RotationDegrees.X<85)
            throw new Exception("Fallen Tamagochi did not stay prone for three seconds");
        recover.Recover(friendArt,.43f);
        if (!recover.Recover(friendArt,1.90f) || Mathf.Abs(friendArt.RotationDegrees.X)>.1f ||
            !recover.Recover(friendArt,.11f) || recover.Recover(friendArt,.02f))
            throw new Exception("Fallen Tamagochi did not wait upright before walking");

        var walker=new TamagochiMotion();
        var stroll=new TamagochiWander();
        var strollPet=new PetState { Run=180 };
        friend.Position=kitchen+Vector3.Back*2.2f;
        var goal=kitchen+Vector3.Forward*2.2f;
        for (int i=0;i<380;i++)
        {
            var toward=goal-friend.Position; toward.Y=0;
            walker.Step(friend,stroll.Steer(friend,toward,1f/60),strollPet,false,false,1f/60,true,out _);
            if (FlatDistance(friend.Position,kitchen)<1.18f)
                throw new Exception("Wandering Tamagochi tried to walk through the feeder");
        }
        if (FlatDistance(friend.Position,goal)>.65f) throw new Exception($"Tamagochi did not detour around the feeder: {friend.Position}");

        friend.Position=GardenArt.Pond+new Vector3(4,0,4);
        var from=friend.Position;
        walker.Step(friend,Vector3.Right*4,new PetState(),false,true,1f/60,true,out _);
        if (FlatDistance(from,friend.Position)>.0053f)
            throw new Exception("A Tamagochi carried its walking speed into struggling in water");
    }

    private void CheckSaveSlots()
    {
        paused=true;
        slotMode=SlotMode.Closed;
        UpdateUi();
        if (!pauseMenu.Visible || slotMenu.Visible) throw new Exception("Slots were visible before choosing Save or Load");
        ShowSlotMenu(SlotMode.Save);
        if (pauseMenu.Visible || !slotMenu.Visible) throw new Exception("Save did not open a separate slot screen");
        if (saveSlots.ItemCount!=20) throw new Exception("Save menu does not contain 20 slots");
        saveSlots.Select(19);
        pet.Stars=23;
        player.Position=new(7,0,9);
        friend.Position=new(8,0,9);
        SaveToSlot();
        pet.Stars=6;
        player.Position=new(3,0,8);
        ShowSlotMenu(SlotMode.Load);
        if (pauseMenu.Visible || !slotMenu.Visible || slotAction.Disabled) throw new Exception("Load did not open an active slot screen");
        LoadFromSlot();
        if (pet.Stars!=23 || player.Position.DistanceTo(new(7,0,9))>.02f ||
            friend.Position.DistanceTo(new(8,0,9))>.02f || zone!=GardenZone.Garden ||
            SaveStore.LoadSlot(SlotPath(19))?.Stars!=23)
            throw new Exception("Slot 20 did not restore the garden, progress, and positions");
    }

    private void CheckIslandAndGlide()
    {
        var visit=new IslandNap();
        var walker=new TamagochiMotion();
        var athlete=new PetState { Energy=72,Run=160,Power=190,Fly=450 };
        friend.Position=new(1.8f,0,3);
        bool hopped=false;
        for (int i=0;i<6300 && !visit.IsNapping;i++)
        {
            visit.Step(friend,friendArt,athlete,walker,1f/60);
            hopped|=friend.Position.X is >-21.9f and <-15.7f && friend.Position.Y>.45f;
        }
        if (!hopped || !visit.IsNapping) throw new Exception($"The island route did not hop over the stones: {friend.Position}");
        var napSpot=friend.Position;
        if (SleepTiltError(friendArt)>.02f)
            throw new Exception("Island nap used a standing pose");
        visit.Cancel(friendArt);
        visit.BeginReturn(true);
        bool returnHop=false;
        for (int i=0;i<1600 && visit.IsVisiting;i++)
        {
            visit.Step(friend,friendArt,athlete,walker,1f/60);
            returnHop|=friend.Position.X is >-21.9f and <-15.7f && friend.Position.Y>.45f;
        }
        if (!returnHop || visit.IsVisiting || FlatDistance(friend.Position,GardenLandscape.IslandBank)>.3f)
            throw new Exception($"Island return did not jump west across the stones: {friend.Position}");
        friend.Position=napSpot;
        walker.Reset();
        visit.BeginReturn(false);
        bool swam=false;
        for (int i=0;i<6600 && visit.IsVisiting;i++)
        {
            visit.Step(friend,friendArt,athlete,walker,1f/60);
            swam|=walker.IsSwimmingAt(friend);
        }
        if (!swam || visit.IsVisiting || FlatDistance(friend.Position,GardenArt.SwimExit)>.4f)
            throw new Exception($"Island return did not walk into the water and swim to the bank: {friend.Position}");
        var pillar=new TamagochiPillarVisit();
        walker.Reset();
        var top=GardenLandscape.SouthPillars[0];
        friend.Position=new(top.X-2,0,top.Z);
        bool climbed=false, flew=false, started=false;
        pillar.Begin(friend,athlete,walker,new(PerchKind.Pillar,0,"smoke"),()=>0f);
        for (int i=0;i<2400;i++)
        {
            pillar.Step(friend,friendArt,athlete,walker,1f/30);
            started|=pillar.Active;
            climbed|=friend.Position.Y>=top.Y-.04f;
            flew|=walker.Flying;
            if (started && !pillar.Active) break;
        }
        if (!climbed || !flew) throw new Exception($"A strong Tamagochi did not climb a southern pillar and glide: {friend.Position}");
        float GlideDistance(int fly)
        {
            walker.Reset();
            friend.Position=new(30,3,26);
            var glider=new PetState { Fly=fly };
            walker.GlideFromPerch(friend,Vector3.Right,glider);
            for (int i=0;i<600 && walker.Flying;i++)
                walker.Step(friend,Vector3.Right*5,glider,false,false,1f/60,true,out _);
            return friend.Position.X-30;
        }
        if (GlideDistance(900)<=GlideDistance(120)+3)
            throw new Exception("Higher flight skill did not produce a longer glide");
    }

    private void CheckTamagochiInterests()
    {
        // The preceding fixture authors a terminal reaction synchronously. Start this
        // independent scenario on the next presentation step, as a real choice would.
        AdvanceVisualCheck(friendArt,1f/60);
        var choices=new TamagochiInterests();
        var walker=new TamagochiMotion();
        var curious=new PetState { FavoriteToy="Rattle",FavoriteFruit="Heart Fruit",FavoriteInstrument="Flute",Fun=42 };
        var car=new ToyCar();
        var rattle=new ToyCar { IsRattle=true };
        world.AddChild(car);
        world.AddChild(rattle);
        friend.Position=new(13,0,8);
        car.Position=friend.Position+Vector3.Back*.28f;
        rattle.Position=friend.Position+Vector3.Back*.39f;
        var orb=friendArt.GetNode<EmotionOrb>(NodeNames.MoodOrb);
        orb.SetHappy(false);
        orb.SetUpset(false);
        orb.SetMealUpset(false);
        orb._PhysicsProcess(2);
        var eye=(MeshInstance3D)friendArt.FindChild("Left_Eye",true,false);
        bool HasGlyph(string glyph) => orb.CurrentGlyph==glyph;
        void Advance(float dt)
        {
            choices.Step(friend,friendArt,curious,walker,dt,true,System.Array.Empty<FruitTree>(),new[]{car,rattle},out _);
            AdvanceVisualCheck(friendArt,Mathf.Min(dt,.8f));
        }
        // The toy is a weighted draw (8e4313f, fe8fd6f): the favorite is much likelier, not certain. Check that share
        // over many draws, then follow the thought-to-play sequence on a draw that picked the favorite.
        int favoritePicks=0;const int draws=300;
        for(int n=0;n<draws;n++)
        {
            var probe=new TamagochiInterests();probe.Reconsider();
            probe.Step(friend,friendArt,curious,walker,0,true,System.Array.Empty<FruitTree>(),new[]{car,rattle},out _);
            if(probe.Target==rattle)favoritePicks++;
            probe.Cancel(friend,friendArt);
        }
        if(favoritePicks<draws*.65f) throw new Exception($"The favorite rattle is not the clearly preferred toy ({favoritePicks}/{draws} draws)");
        for(int attempt=0;attempt<40 && choices.Target!=rattle;attempt++)
        {
            choices.Cancel(friend,friendArt);choices=new TamagochiInterests();choices.Reconsider();
            choices.Step(friend,friendArt,curious,walker,0,true,System.Array.Empty<FruitTree>(),new[]{car,rattle},out _);
        }
        if(choices.Target!=rattle) throw new Exception("The favorite rattle was never drawn in 40 tries");
        Advance(0);
        if (curious.Deliberation is not { State:"Thinking" } thought || !HasGlyph("?") || rattle.PlayedBy(friend))
            throw new Exception($"An unfamiliar toy should prompt thought before play: thought={curious.Deliberation?.State}, glyph={orb.CurrentGlyph}, playing={rattle.PlayedBy(friend)}, grip={TamagochiGrip.Owned(friendArt)}, visual={System.Text.Json.JsonSerializer.Serialize(ImportedTamagochi.VisualSnapshot(friendArt,friend,tamagochiMotion.AirPhase))}");
        Advance(thought.Profile.Seconds-.02f);
        if (!HasGlyph("?") || rattle.PlayedBy(friend))
            throw new Exception("Toy play started before the recorded deliberation ended");
        Advance(.03f);
        if (HasGlyph("?") || HasGlyph("!") || !rattle.PlayedBy(friend) || car.PlayedBy(friend))
            throw new Exception("The chosen toy did not start immediately after thought cleared");
        rattle.Advance(5);
        AdvanceVisualCheck(friendArt,.8f);
        if (!eye.Visible) throw new Exception("Happy eyes remained after the interaction ended");
        choices.Cancel(friend,friendArt);
        car.QueueFree();
        rattle.QueueFree();
    }

    private void CheckWaterInteractions()
    {
        cameraRig.Yaw=0;
        player.Position=kitchen+Vector3.Back*2.4f;
        verticalSpeed=0;
        DriveShoreCheck(110,Key.W);
        if (player.Position.Y>.04f || FlatDistance(player.Position,kitchen)<1.22f)
            throw new Exception($"Walking into the feeder lifted the player: {player.Position}");
        player.Position=GardenArt.Pond+new Vector3(3,6,3);
        verticalSpeed=0;
        for (int i=0;i<90 && !impactSound.Playing;i++) MovePlayer(1f/60);
        if (!impactSound.Playing || !impactSpray.Emitting)
            throw new Exception("High fall into the pond did not trigger the large splash");
        player.Position=GardenArt.Pond+new Vector3(4,-GardenArt.PondDepth,4);
        verticalSpeed=0;
        DriveShoreCheck(60,Key.W);
        if (!wadeSound.Playing) throw new Exception("Walking in the pond did not trigger a water step");
        var bedJump=new TamagochiMotion();
        friend.Position=TamagochiRest.Bed+new Vector3(.39f,.43f,.33f);
        var novice=new PetState();
        bedJump.LeapFromBed(friend,novice);
        for (int i=0;i<90 && bedJump.Airborne;i++)
            bedJump.Step(friend,Vector3.Zero,novice,false,false,1f/60,true,out _);
        if (bedJump.Airborne || friend.Position.Y>.12f || FlatDistance(friend.Position,TamagochiRest.Bed)<1.55f)
            throw new Exception($"Tamagochi did not jump clear of the bed: {friend.Position}");
        var can=CanInGarden ?? throw new Exception("Watering can is missing");
        MainActivity.CancelAction("Watering fixture setup");
        friend.Position=can.Position+Vector3.Back;
        var route=new TamagochiMotion();
        can.Advance(200);
        if (can.Step(friend,friendArt,new PetState { Intelligence=240 },route,.016f,true))
            throw new Exception("Tamagochi without enough kindness took the watering can");
        var gardener=new PetState { Intelligence=240,Kindness=65 };
        var inside=can.GetNode<Node3D>("WaterInside");
        var drops=can.GetNode<CpuParticles3D>("WateringDrops");
        bool filled=false, poured=false, done=false;
        TamagochiGrip.Lease? canGrip=null;
        int canGripFrames=0;
        TamagochiAction? wateringAction=null;
        for (int i=0;i<4800;i++)
        {
            can.Advance(1f/30);
            if (!can.Step(friend,friendArt,gardener,route,1f/30,true)) { done=true; break; }
            wateringAction??=MainActivity.Coordinator.Lifecycle!.Current;
            if(TamagochiGrip.For(friendArt).Token is { Owner:WateringCan } current)
            {
                canGrip??=current;
                if(!ReferenceEquals(canGrip,current))throw new Exception("Watering unexpectedly replaced its visual grip");
                canGripFrames++;
            }
            filled|=inside.Visible;
            poured|=drops.Emitting;
        }
        if(wateringAction is not {Type:"Watering",Outcome:TamagochiActionOutcome.Success})
            throw new Exception("Watering did not publish its successful runtime outcome");
        if(canGripFrames<2 || TamagochiGrip.OwnedBy(friendArt,can))
            throw new Exception("Watering did not retain and release one visual grip");
        if (!filled || !poured || !done || inside.Visible || can.Position.DistanceTo(friend.Position)<.43f)
            throw new Exception($"Watering trip did not finish: filled={filled}, poured={poured}, done={done}, can={can.Position}, Tamagochi={friend.Position}");
    }

    private void CheckHeartFruitAndCourtship()
    {
        shopColor=ShopEggs.Length;
        pet.Stars=4;
        BuyShopItem();
        BuyShopItem();
        if (pet.BagHeartFruit!=2 || pet.Stars!=0) throw new Exception("Heart Fruit was not sold into the bag");
        var parent=new GardenEgg
        {
            Data=new GardenEggState { Color="Pink",Hatched=true,Tamagochi=new PetState { Fullness=100 } },
            Position=new(13.1f,0,2),Courtship=courtship
        };
        world.AddChild(parent);
        friend.Position=new(12,0,2);
        pet.Fullness=100;
        foreach (var target in new[]{friend.Position,parent.Position})
        {
            player.Position=target+Vector3.Back;
            Face(target);
            _UnhandledKeyInput(new InputEventKey { PhysicalKeycode=Key.V,Pressed=true });
            if (heldFruit?.IsHeartFruit!=true) throw new Exception("Heart Fruit could not be taken from the bag");
            RunOfferCheck();
        }
        if (pet.BagHeartFruit!=0 || pet.CourtshipReadiness!=100 || parent.Tamagochi!.CourtshipReadiness!=100)
            throw new Exception("Each Heart Fruit should prepare one Tamagochi even if it is full");
        if (!courtship.Sit(friend,friendArt,pet,"White",world,.5f))
            throw new Exception("The first ready Tamagochi did not sit among flowers");
        var nest=friend.Position;
        parent.Hold(parent.Position,false,.02f);
        parent.Release(Vector3.Zero,false);
        for (int i=0;i<30 && !courtship.IsBlooming(parent);i++) parent.Advance(1f/60);
        int eggCount=pet.GardenEggs.Count;
        courtship.Advance(1f,true,LayGardenEgg);
        if (!courtship.IsPaired(parent) || pet.GardenEggs.Count!=eggCount)
            throw new Exception("The placed parent did not start courtship before the egg appeared");
        courtship.Advance(1.8f,true,LayGardenEgg);
        var egg=pet.GardenEggs.Last();
        if (pet.GardenEggs.Count!=eggCount+1 || egg.Hatched || egg.Color is not ("Pink" or "White") ||
            new Vector3(egg.X,egg.Y,egg.Z).DistanceTo(nest)>.03f || pet.CourtshipReadiness!=0)
            throw new Exception("Courtship did not lay an egg with a parent's shell color at the nest");
        courtship.Advance(4f,true,LayGardenEgg);
        if (!courtship.IsPaired(parent)) throw new Exception("Courtship celebration ended too soon");
        courtship.Advance(1f,true,LayGardenEgg);
        if (courtship.IsBlooming(friend) || courtship.IsBlooming(parent) ||
            SaveStore.Load(savePath,out _).GardenEggs.Count!=eggCount+1)
            throw new Exception("Flowers did not clear or the new egg was not saved");
        pet.CourtshipReadiness=100;
        // G.2A: the window is the readiness itself, decaying from the flowers on (TamagochiPhysiology).
        if (!courtship.Sit(friend,friendArt,pet,"White",world,.5f) || !pet.CourtshipBlooming)
            throw new Exception("A ready Tamagochi did not bloom");
        var window=new TamagochiSimulationContext("check: bloom window",TamagochiRestContext.Garden);
        window.BeginStep();pet.Physiology.Step(window,TamagochiPhysiology.BloomSeconds+.01f);
        if (courtship.Sit(friend,friendArt,pet,"White",world,.51f) ||
            courtship.IsBlooming(friend) || pet.CourtshipBlooming || pet.CourtshipReadiness!=0)
            throw new Exception("A Tamagochi that waited alone did not leave courtship when the window expired");
        parent.QueueFree();
    }

    private void RunOfferCheck()
    {
        UpdatePickupPose(PickupDuration);
        for(int i=0;i<2100;i++) UpdateOffering(1f/60);
    }

    private void DriveShoreCheck(int steps,params Key[] keys)
    {
        foreach (Key key in keys)
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=key,Keycode=key,Pressed=true });
        Input.FlushBufferedEvents();
        for (int i=0;i<steps;i++) MovePlayer(1f/60);
        foreach (Key key in keys)
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode=key,Keycode=key,Pressed=false });
        Input.FlushBufferedEvents();
    }

    private void SetPreviewPosition()
    {
        player.Position = new(0,0,5); player.Rotation = new(0,Mathf.Pi,0);
        if (zone == GardenZone.Garden) { friend.Position = new(1.8f,0,3); following = false; wanderTime = 100; wanderTarget = friend.Position; }
        cameraRig.Yaw = 0; cameraRig.Pitch = .22f; cameraRig.Follow(player.Position,0,true);
    }

    // Command-line check/review modes own the frame when present; true means the regular garden frame is skipped.
    private bool RunCheckModeFrame(double delta)
    {
        if(OS.GetCmdlineUserArgs().Contains("--music-pause-check")){RunMusicPauseCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--garden-display-check")){RunGardenDisplayChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--windfall-meadow-check")){RunWindfallChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--crawl-held-check")){RunCrawlHeldChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--staircase-check")){RunStaircaseChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--water-footsteps-check")){RunWaterFootstepChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--toy-autonomy-check")){RunToyAutonomyChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--shell-equipment-check")){RunShellEquipmentChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--genetics-check")){RunGeneticsChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--individuality-check")){RunIndividualityChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--evolution-check")){RunEvolutionCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--life-cycle-check")){RunLifeCycleChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--perception-check")){RunPerceptionChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--presentation-authority-check")){RunPresentationAuthorityChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--garden-observation-check")){RunObservationChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--social-reactions-check")){RunSocialReactionChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--shared-rest-shells-check")){RunSharedRestShellChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--courtship-lifecycle-check")){RunCourtshipLifecycleChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--academy-check")){RunAcademyChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--health-center-check")){RunHealthCenterChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--singing-check")){RunSingingChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--drawing-check")){RunDrawingChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--dancing-check")){RunDancingChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--hero-model-check")){RunHeroModelChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--garden-navigation-check")){RunNavigationChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--south-terrace-check")){RunSouthTerraceChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--courtyard-check")){RunCourtyardChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--flight-pose-check")){RunFlightPoseChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--mountain-check")){RunMountainChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--carry-check")){RunCarryChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--shore-check")){RunShoreCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--physiology-check")){RunPhysiologyChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--social-memory-check")){RunSocialMemoryChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--player-actions-check")){RunPlayerActionsChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--tamagochi-pair-matrix")){RunPairMatrix();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--water-jump-check")){RunWaterJumpChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--player-stars-check")){RunPlayerStarsChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--water-check")){RunWaterChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--gardens-check")){RunGardenChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--portal-visual-review")){RunPortalVisualReview();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--pond-check")){RunPondChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--blocks-check")){RunBlocksChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--race-audit")){RunRaceAudit();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--race-stamina-audit")){RunRaceStaminaAudit();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--karate-audit")){RunKarateAudit();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--editor-fixes-check")){RunEditorFixChecks();return true;}
        if(OS.GetCmdlineUserArgs().Any(a=>a is "--care-check" or "--care-autonomy-check")){RunCareCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--plant-growth-check")){RunPlantCheck();return true;}
        if(OS.GetCmdlineUserArgs().Any(a=>a.StartsWith("--first-meeting-")) && RunFirstMeetingMode())return true;
        if(OS.GetCmdlineUserArgs().Any(a=>a is "--station-check" or "--arrival-check" or "--arrival-views" or "--arrival-walk")){RunArrivalCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--village-check")){RunVillageCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--village-views")){RunVillageViews();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--village-papers-check")){RunVillagePapersCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--village-works-check")){RunVillageWorksCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--village-life-check")){RunVillageLifeCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--pet-preferences-check")){RunPetPreferenceChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--tag-game-check")){RunTagCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--social-conflict-check")){RunConflictCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--reconciliation-check")){RunReconciliationCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--find-reactions-check")){RunFindReactionCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--requests-check")){RunRequestsCheck();return false;}
        if(OS.GetCmdlineUserArgs().Contains("--sites-check")){RunSitesCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--jewel-review")){try{ReviewJewels((float)delta);}catch(Exception ex){GD.PushError("JEWEL_REVIEW_FAILED: "+ex);GetTree().Quit(1);}return true;}
        if(OS.GetCmdlineUserArgs().Contains("--characters-check")){RunCharacterCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--championship-check")){RunChampionshipCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--karate-style-check")){RunKarateStyleCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--jewel-check")){RunJewelCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--together-check")){RunTogetherCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--hall-review")){RunHallReview();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--plaza-review")){RunPlazaReview();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--firefly-check")){RunFireflyCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--following-check")){RunFollowingCheck();return true;}
        if(OS.GetCmdlineUserArgs().Any(a=>a is "--camp-check" or "--camp-review")){RunCampCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--forecast-check")){RunForecastCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--solid-check")){RunSolidChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--academy-review")){RunAcademyReview();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--garden-dump")){RunGardenDump();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--balcony-review")){RunBalconyReview();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--sprout-check")){RunSproutCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--pastime-check")){RunPastimeCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--cinema-check")){RunCinemaCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--meeting-check")){RunMeetingCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--opening-check"))RunOpeningCheck();
        if(OS.GetCmdlineUserArgs().Contains("--menu-check"))RunMenuCheck(); // the garden goes on as in play
        if(OS.GetCmdlineUserArgs().Contains("--shrine-check")){RunShrineCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--isle-check")){RunIsleCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--sand-check")){RunSandCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--beach-check")){RunBeachCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--wear-check")){RunWearCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--garden-weather-check")){RunGardenWeatherCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--bath-check")){RunBathCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--meadow-crossing-check")){RunCrossingCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--meadow-finds-check")){RunMeadowFindsCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--night-check")){RunNightCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--chase-check")){RunChaseCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--rain-check")){RunRainCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--puddle-check")){RunPuddleCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--photo-check")){RunPhotoCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--hide-check")){RunHideCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--wind-check")){RunWindCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--grass-check")){RunGrassCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--gift-check")){RunGiftCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--bird-check")){RunBirdCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--star-check")){RunStarCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--fish-check")){RunFishCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--long-walk-check")){RunLongWalkCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--journey-check")){RunJourneyCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--campfire-check")){RunCampfireCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--forage-check")){RunForageCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--journal-check")){RunJournalCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--companion-walk-check")){RunCompanionWalkChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--shared-actions-check")){RunSharedActionChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--casual-social-check")){RunCasualSocialChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--memory-diagnostics-check")){RunMemoryDiagnosticChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--learned-editor-check")){RunLearnedEditorChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--personality-editor-check")){RunPersonalityEditorChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--tamagochi-vocal-check")){RunVocalChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--idle-gesture-check")){RunIdleGestureChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--expression-integration-check")){RunExpressionIntegrationCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--sleep-support-check")){CheckSleepSupport();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--daily-rhythm-check")){RunDailyRhythmChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--activity-habits-check") || OS.GetCmdlineUserArgs().Contains("--partner-preferences-check")){RunPartnerChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--place-preferences-check")){RunPlaceChecks();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--learned-check")){RunLearnedCheckMode();return true;}
        // U.8.0 measurement probe (separate class, reads GardenGame through reflection; no new members here).
        if(OS.GetCmdlineUserArgs().Contains("--face-audit"))return TamagochiFaceAudit.Run(this);
        if(OS.GetCmdlineUserArgs().Contains("--autonomy-twin-probe"))return AutonomyTwinProbe.Run(this);
        if(OS.GetCmdlineUserArgs().Contains("--personality-decisions-check")){RunPersonalityDecisionCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--activity-check")){RunActivityCheckMode();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--needs-check")){RunNeedsSceneCheck();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--recovery-check") && CheckRecoveryScene())return true;
        if(OS.GetCmdlineUserArgs().Contains("--stats-inspect"))InspectStatistics();
        if(OS.GetCmdlineUserArgs().Contains("--stadium-inspect"))InspectStadium();
        if(OS.GetCmdlineUserArgs().Contains("--stadium-review")){try{ReviewStadium((float)delta);}catch(Exception ex){GD.PushError("STADIUM_REVIEW_FAILED: "+ex);GetTree().Quit(1);}return true;}
        if(OS.GetCmdlineUserArgs().Contains("--stadium-check")){RunStadiumCheckMode();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--personality-inspect"))InspectPersonality();
        if(OS.GetCmdlineUserArgs().Contains("--personality-review"))
        {try{ReviewPersonality((float)delta);}catch(Exception ex){GD.PushError("PERSONALITY_REVIEW_FAILED: "+ex);GetTree().Quit(1);}return true;}
        if(OS.GetCmdlineUserArgs().Contains("--personality-check")){RunPersonalityCheckMode();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--wildlife-inspect"))InspectWildlife();
        if(OS.GetCmdlineUserArgs().Contains("--wildlife-review"))
        {
            try{ReviewWildlife((float)delta);}catch(Exception ex){GD.PushError("WILDLIFE_REVIEW_FAILED: "+ex);GetTree().Quit(1);}return true;
        }
        if(OS.GetCmdlineUserArgs().Contains("--wildlife-check")){RunWildlifeCheckMode();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--greenhouse-check")){RunGreenhouseCheckMode();return true;}
        if(OS.GetCmdlineUserArgs().Contains("--greenhouse-inspect"))InspectGreenhouse();
        if(OS.GetCmdlineUserArgs().Contains("--greenhouse-review")) { ReviewGreenhouse((float)delta);return true; }
        if(OS.GetCmdlineUserArgs().Contains("--discovery-review")) { ReviewDiscoveries((float)delta);return true; }
        if(OS.GetCmdlineUserArgs().Contains("--team-review")) { ReviewExpeditionTeam((float)delta);return true; }
        if(GardenVisualReviewActive) { ReviewGardenVisuals(); return true; }
        // The garden keeps running normally; the diagnostics only read and report.
        if(RosterDiagnosticsActive) RunRosterDiagnostics();
        if(meadowReview)
        {
            if(OS.GetCmdlineUserArgs().Contains("--water-review")) { ReviewWaters(); return true; }
            if(reviewFrame==0) { carrying=false; SwitchZone(GardenZone.Expedition); }
            ReviewMeadow(); return true;
        }
        return false;
    }

    // Scripted --smoke-test frames (screenshots, zone hops). Returns false when the frame must stop.
    private bool AdvanceSmokeFrame()
    {
        if(menuCheckStarted || openingCheckStarted || requestsCheckStarted)return true;
        if (testMode && ++frame == 12)
        {
            try { RunSmokeChecks(); }
            catch (Exception ex) { GD.PushError("SMOKE_FAILED: " + ex); GetTree().Quit(1); return false; }
        }
        if (testMode && frame == 90)
        {
            GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://artifacts/garden.png"));
        }
        if (testMode && frame is 104 or 114)
            GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath(
                $"res://artifacts/{(frame==104 ? "synthesizer" : "electric-guitar")}.png"));
        if (testMode && frame==120)
        {
            carrying=true; SwitchZone(GardenZone.CoastalCove); carrying=false;
            player.Position=new(1,0,-3); cameraRig.Yaw=Mathf.Pi-.35f; cameraRig.Distance=10; cameraRig.Follow(player.Position,0,true);
        }
        if (testMode && frame==130)
        {
            GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://artifacts/coastal-cove.png"));
        }
        if (testMode && frame==131) { carrying=true; SwitchZone(GardenZone.Garden); carrying=false; }
        if (testMode && frame is 145 or 155 or 165)
            GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath(
                $"res://artifacts/{(frame==145 ? "flute-grip" : frame==155 ? "mountain-room" : "waterfall-passage")}.png"));
        if (testMode && frame is 177 or 189 or 201 or 209)
            GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath(
                $"res://artifacts/{(frame==177 ? "rattle-grip" : frame==189 ? "parrot" : frame==201 ? "wading-steps" : "happy-eyes")}.png"));
        if (testMode && frame is 220 or 239)
            GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath(
                $"res://artifacts/cave-exterior-{(frame==220 ? "left" : "right")}.png"));
        if (testMode && frame is 254 or 269 or 289)
            GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath(
                $"res://artifacts/{(frame==254 ? "gorilla" : frame==269 ? "drums" : "crawling-tamagochi")}.png"));
        if (testMode) PreviewExpedition();
        if (testMode && frame==311)
        {
            GD.Print("SMOKE_OK: scene, interactions, evolution, music, swimming, save, grips, petting, mountain room; screenshots captured");
            GetTree().Quit();
        }
        if (testMode && frame is 24 or 34 or 44)
            GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath(
                $"res://artifacts/{(frame==24 ? "sleep-left" : frame==34 ? "sleep-right" : "sky-rest")}.png"));
        if (testMode && frame == 45) { SwitchZone(GardenZone.Lobby); SetPreviewPosition(); }
        if (testMode && frame == 55)
        {
            GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://artifacts/lobby.png"));
            SwitchZone(GardenZone.Stadium); SetPreviewPosition();
        }
        if (testMode && frame == 65)
        {
            GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://artifacts/stadium.png"));
            SwitchZone(GardenZone.Garden); SetPreviewPosition();
        }
        return true;
    }

    // Scripted --smoke-test poses that override the camera and Tamagochi placement for screenshots.
    private void PoseSmokeFrame()
    {
        if (testMode && frame is >=15 and <=44)
        {
            friend.Position=new(13,0,12); friend.Rotation=Vector3.Zero;
            if (frame<35) ImportedTamagochi.SleepPose(friendArt,frame<25 ? 8 : 20,90);
            else ImportedTamagochi.CloudPose(friendArt,frame/10f);
            camera.GlobalPosition=friend.Position+new Vector3(.62f,.65f,.67f);
            camera.LookAt(friend.Position+Vector3.Up*.17f);
        }
        if (testMode && frame is >=95 and <=114)
        {
            friend.Position=new(13,0,12); friend.Rotation=Vector3.Zero;
            string name=frame<105 ? "Synthesizer" : "ElectricGuitar";
            var prop=world.GetNode<ToyCar>(name);
            if (frame is 95 or 105)
            {
                foreach(var item in world.GetChildren().OfType<ToyCar>()) item.CancelPlay(friend);
                prop.BeginPlay(friend,new PetState { Fun=30 });
            }
            prop.PlayPose(friend,friendArt);
            friendArt.GetNode<EmotionOrb>(NodeNames.MoodOrb).SetIdea(this,"",true);
            camera.GlobalPosition=friend.Position+new Vector3(.55f,.72f,.67f);
            camera.LookAt(friend.Position+new Vector3(0,.18f,.05f));
        }
        if (testMode && frame is >=132 and <=145)
        {
            friend.Position=new(13,0,12); friend.Rotation=Vector3.Zero;
            var prop=world.GetNode<ToyCar>("Flute");
            if (frame==132) prop.BeginPlay(friend,new PetState { Fun=20 });
            prop.PlayPose(friend,friendArt);
            camera.GlobalPosition=friend.Position+new Vector3(.5f,.46f,.55f);
            camera.LookAt(friend.Position+new Vector3(0,.20f,.05f));
        }
        if (testMode && frame is >=146 and <=165)
        {
            player.Position=new(-10.8f,0,-22.8f);
            camera.GlobalPosition=frame<=155 ? new(-10.1f,1.45f,-21.6f) : new(-8,2,-13.6f);
            camera.LookAt(frame<=155 ? new(-12.6f,.5f,-23) : new(-11,1.2f,-18));
        }
        if (testMode && frame is >=166 and <=177)
        {
            friend.Position=new(13,0,12); friend.Rotation=Vector3.Zero;
            var prop=world.GetNode<ToyCar>("Rattle");
            if (frame==166)
            {
                foreach(var item in world.GetChildren().OfType<ToyCar>()) item.CancelPlay(friend);
                prop.BeginPlay(friend,new PetState { Fun=20 });
            }
            prop.PlayPose(friend,friendArt);
            camera.GlobalPosition=friend.Position+new Vector3(.5f,.44f,.6f);
            camera.LookAt(friend.Position+Vector3.Up*.20f);
        }
        if (testMode && frame is >=178 and <=189)
        {
            var parrot=world.GetNode<TrainingAnimal>("Parrot");
            if (frame==178) parrot.UpdateAnimal(40,time,false);
            camera.GlobalPosition=parrot.Position+parrot.Basis*new Vector3(.39f,.33f,.48f);
            camera.LookAt(parrot.Position+Vector3.Up*.17f);
        }
        if (testMode && frame is >=190 and <=201)
        {
            player.Position=GardenArt.Pond+new Vector3(4,-.30f,4); player.Rotation=Vector3.Zero;
            playerArt.Position=playerArt.Rotation=Vector3.Zero;
            avatarWalk?.Step(.10f,2.33f,true,false,0,true); avatarWalk?.Arms(false,0,0);
            camera.GlobalPosition=player.Position+new Vector3(1.7f,1.0f,2.2f);
            camera.LookAt(player.Position+Vector3.Up*.65f);
        }
        if (testMode && frame is >=202 and <=209)
        {
            if (frame==202) foreach(var item in world.GetChildren().OfType<ToyCar>()) item.CancelPlay(friend);
            friend.Position=new(13,0,12); friend.Rotation=Vector3.Zero;
            var orb=friendArt.GetNode<EmotionOrb>(NodeNames.MoodOrb);
            orb.SetDistressed(false); orb.WaitForPetting(); orb.SetIdea(this,"",true);
            ImportedTamagochi.MovePose(friendArt,0,false,false,false,false,false,false);
            camera.GlobalPosition=friend.Position+new Vector3(.22f,.34f,.58f);
            camera.LookAt(friend.Position+Vector3.Up*.26f);
        }
        if (testMode && frame is >=210 and <=239)
        {
            player.Position=new(0,0,5);
            camera.GlobalPosition=frame<=220 ? new(-21,3,-16) : new(-3,4,-14);
            camera.LookAt(new(-11,2.4f,-22));
        }
        if (testMode && frame is >=240 and <=254)
        {
            var animal=world.GetNode<TrainingAnimal>("Gorilla");
            if (frame==240) animal.UpdateAnimal(40,time,false);
            camera.GlobalPosition=animal.Position+animal.Basis*new Vector3(.5f,.38f,.62f);
            camera.LookAt(animal.Position+Vector3.Up*.18f);
        }
        if (testMode && frame is >=255 and <=269)
        {
            friend.Position=new(13,0,12); friend.Rotation=Vector3.Zero;
            var drums=world.GetNode<ToyCar>("Drums");
            if (frame==255)
            {
                foreach(var item in world.GetChildren().OfType<ToyCar>()) item.CancelPlay(friend);
                pet.Run=80; drums.BeginPlay(friend,new PetState { Fun=20 });
                friendArt.GetNode<EmotionOrb>(NodeNames.MoodOrb).WaitForPetting();
            }
            drums.PlayPose(friend,friendArt);
            camera.GlobalPosition=friend.Position+new Vector3(.55f,.58f,.67f);
            camera.LookAt(friend.Position+Vector3.Up*.17f);
        }
        if (testMode && frame is >=270 and <=289)
        {
            if (frame==270) foreach(var item in world.GetChildren().OfType<ToyCar>()) item.CancelPlay(friend);
            pet.Run=0; ImportedTamagochi.ApplyDevelopment(friendArt,pet);
            friend.Position=new(13,0,12+(frame-270)*.006f); friend.Rotation=Vector3.Zero;
            ImportedTamagochi.MovePose(friendArt,(frame-270)*.20f,true,false,false,false,false,false);
            camera.GlobalPosition=friend.Position+new Vector3(.50f,.40f,.67f);
            camera.LookAt(friend.Position+new Vector3(0,.18f,.15f));
        }
    }
}
