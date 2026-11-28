using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;
public partial class GardenGame
{
    private void CheckInstrumentContactAndMountainRoom()
    {
        friend.Position=new(13,0,12); friend.Rotation=Vector3.Zero;
        foreach(string name in new[]{"Flute","Synthesizer","Rattle"})
        {
            var instrument=world.GetNode<ToyCar>(name);
            instrument.BeginPlay(friend,new PetState { Fun=20 }); instrument.PlayPose(friend,friendArt);
            Vector3[] grips=name=="Flute" ? new[]{instrument.ToGlobal(new(-.065f,.039f,0)),instrument.ToGlobal(new(.085f,.039f,0))}
                : name=="Rattle" ? new[]{instrument.ToGlobal(new(-.028f,.038f,-.115f)),instrument.ToGlobal(new(.028f,.038f,-.075f))}
                : new[]{instrument.GlobalPosition-friend.Basis.X*.09f+Vector3.Up*.103f,instrument.GlobalPosition+friend.Basis.X*.09f+Vector3.Up*.103f};
            for(int i=0;i<2;i++)
            {
                var paw=(Node3D)friendArt.FindChild(i==0 ? "PaddleL" : "PaddleR",true,false);
                float gap=paw.ToGlobal(Vector3.Down*.0541f).DistanceTo(grips[i]);
                if (gap>.025f) throw new Exception($"{name} paw missed its grip by {gap}");
            }
            instrument.CancelPlay(friend);
            ImportedChao.ThinkPose(friendArt,4); instrument.HoldByChao(friend,friendArt);
            if (name=="Synthesizer" && instrument.Position.Z-friend.Position.Z-.09f<.10f)
                throw new Exception("Held keyboard intersects the Chao torso");
            instrument.Toss(Vector3.Up*.1f);
        }
        ImportedChao.ClearActionPause(friendArt);
        // Exercise the actual input path while fruit is in the Chao's hands.
        player.Position=friend.Position+Vector3.Back;
        var interruptedFruit=new FruitTree { IsFeeder=true,Position=friend.Position };
        world.AddChild(interruptedFruit); interruptedFruit.Hold(friend.Position+Vector3.Up*.2f);
        heldFruit=interruptedFruit; eatTime=10; offeredResident=null; petCooldown=0;
        float mealJoy=pet.Joy,mealRelation=pet.RelationshipWith(); int mealCare=pet.Care;
        PetFriend();
        if (heldFruit!=null || eatTime!=0 || !moriTouch.Active || pet.Joy>=mealJoy ||
            pet.RelationshipWith()>=mealRelation || pet.Care!=mealCare || interruptedFruit.Bites!=0)
            throw new Exception("Pet input did not stop the meal without granting a petting bonus");
        moriTouch.Cancel(); petSession=false; pettingTime=0;
        world.RemoveChild(interruptedFruit); interruptedFruit.QueueFree();
        var touched=new PetState { Joy=60,Fullness=50 };
        var touch=new ChaoTouch { Held=true };
        touch.Begin(touched,friendArt,false);
        int care=touched.Care;
        touch.Step(friendArt,1.99f);
        if (friendArt.GetNode<EmotionOrb>("MoodOrb").CurrentGlyph!="") throw new Exception("Petting happiness appeared before two seconds");
        touch.Step(friendArt,.02f);
        if (friendArt.GetNode<EmotionOrb>("MoodOrb").CurrentGlyph!="♥") throw new Exception("Petting happiness did not appear after two seconds");
        for(int i=0;i<178;i++) touch.Step(friendArt,1f/60);
        if (!touch.Active || touched.Care!=care) throw new Exception("Held petting ended early or repeated its bonus");
        for(int i=0;i<3;i++) touch.Step(friendArt,1f/60);
        if (touch.Active || !ImportedChao.Pausing(friendArt)) throw new Exception("Held petting did not end after five seconds");
        float joy=touched.Joy,relation=touched.RelationshipWith();
        touch.Begin(touched,friendArt,true);
        if (touched.Joy>=joy || touched.RelationshipWith()>=relation || friendArt.GetNode<EmotionOrb>("MoodOrb").CurrentGlyph!="spring")
            throw new Exception("Interrupting a meal did not upset the Chao");
        touch.Cancel(); ImportedChao.ClearActionPause(friendArt);
        ImportedChao.SleepPose(friendArt,12,60);
        var rising=new ChaoRising(); rising.Begin(friendArt);
        rising.Step(friendArt,.3f);
        var hand=(Node3D)friendArt.FindChild("PaddleL",true,false);
        if (Mathf.Abs(friendArt.Basis.Y.Normalized().Y)>.1f || hand.GlobalPosition.Y>friend.Position.Y+.13f)
            throw new Exception("Getting up did not begin by bracing a paw on the ground");
        rising.Step(friendArt,1.3f);
        if (rising.Active || friendArt.Basis.Y.Normalized().Y<.99f) throw new Exception("Getting up did not finish upright");
        float Look(float t) { ImportedChao.CloudPose(friendArt,t,1); return ((Node3D)friendArt.FindChild("HeadPivot",true,false)).Rotation.Y; }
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
        ImportedChao.ClearActionPause(friendArt);
    }

    private void CheckCrawlingTurnsAndNewItems()
    {
        friend.Position=new(20,0,18); friend.Rotation=Vector3.Zero;
        ImportedChao.ApplyDevelopment(friendArt,new PetState { Run=49 });
        ImportedChao.MovePose(friendArt,.5f,true,false,false,false,false,false);
        var paw=(Node3D)friendArt.FindChild("PaddleL",true,false);
        float firstPaw=paw.Rotation.X;
        if (friendArt.Basis.Y.Normalized().Y>.2f) throw new Exception("A Chao below Run Lv. 5 does not crawl on its belly");
        ImportedChao.MovePose(friendArt,2.4f,true,false,false,false,false,false);
        if (Mathf.Abs(paw.Rotation.X-firstPaw)<.1f) throw new Exception("Crawling does not alternate the paws");
        var greeting=new ChaoGreeting(); greeting.Begin(friendArt);
        for(int i=0;i<120;i++) greeting.Step(friend,friendArt,friend.Position+Vector3.Right,1f/60);
        if (friendArt.Basis.Y.Normalized().Y<.99f || Mathf.Abs(Mathf.AngleDifference(friend.Rotation.Y,Mathf.Pi/2))>.07f)
            throw new Exception("A crawling Chao did not rise and turn before receiving an item");
        ImportedChao.ApplyDevelopment(friendArt,new PetState { Run=50 });
        ImportedChao.MovePose(friendArt,.5f,true,false,false,false,false,false);
        float sway=paw.Rotation.Y;
        ImportedChao.MovePose(friendArt,3.8f,true,false,false,false,false,false);
        if (friendArt.Basis.Y.Normalized().Y<.99f || Mathf.Abs(paw.Rotation.Y-sway)<.08f)
            throw new Exception("Walking Chao do not stand or sway their paws sideways");
        var turn=new ChaoMotion(); friend.Rotation=Vector3.Zero;
        float oldYaw=0;
        for(int i=0;i<120;i++)
        {
            turn.Step(friend,Vector3.Forward*5,new PetState { Run=80 },false,false,1f/60,false,out _);
            if (Mathf.Abs(Mathf.AngleDifference(oldYaw,friend.Rotation.Y))>.03f) throw new Exception("A walking Chao turned abruptly");
            oldYaw=friend.Rotation.Y;
        }
        var stroll=new ChaoMotion(); friend.Position=new(19,0,18); friend.Rotation=Vector3.Zero;
        int stalled=0;
        for(int i=0;i<720;i++)
        {
            var before=friend.Position;
            stroll.Step(friend,Vector3.Back*3,new PetState { Run=80 },false,false,1f/60,false,out _);
            if (i>20 && FlatDistance(before,friend.Position)<.002f) stalled++;
            if (Mathf.Abs(friend.Position.Y)>.04f) throw new Exception("The South Terrace lawn is not level");
        }
        if (stalled>3 || friend.Position.Z<30) throw new Exception($"Chao repeatedly stalls near South Terrace: {stalled} frames, {friend.Position}");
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
        var orb=friendArt.GetNode<EmotionOrb>("MoodOrb");
        foreach(string glyph in new[]{"♥","?","!","spring"})
        {
            orb.WaitForPetting(); orb.SetDistressed(false); orb.SetIdea(glyph=="spring" ? null : glyph,false);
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
        if (drums.GetNodeOrNull<AudioStreamPlayer3D>("ChaoCue")?.Stream is not AudioStreamWav || drums.PlayDuration!=60)
            throw new Exception("Drums do not play sound for the normal music duration");
        drums.CancelPlay(friend); ImportedChao.ClearActionPause(friendArt);
    }

    private void CheckCaveFurnishingAndWaterContacts()
    {
        if (!MountainInterior.Room.HasPoint(GardenArt.RelocateFromRear(new(-20,0,-23))))
            throw new Exception("A save inside the old cave room would restore inside solid rock");
        var table=world.GetNode<Node3D>("ChaoWoodenFurniture");
        var space=GetWorld3D().DirectSpaceState;
        var top=space.IntersectRay(PhysicsRayQueryParameters3D.Create(table.Position+Vector3.Up*.6f,table.Position,1));
        var seat=space.IntersectRay(PhysicsRayQueryParameters3D.Create(table.Position+new Vector3(0,.25f,.68f),table.Position+new Vector3(0,.05f,.68f),1));
        if (top.Count==0 || Mathf.Abs(((Vector3)top["position"]).Y-.3375f)>.01f ||
            seat.Count==0 || Mathf.Abs(((Vector3)seat["position"]).Y-.19f)>.01f)
            throw new Exception("Chao-sized table or chair has no solid surface");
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
                throw new Exception($"A swimming Chao cannot be pushed aside: {start}/{swimmer.Position}");
        }
        Bump(friend); friend.Position=new(30,0,15);
        var guest=new GardenEgg { Data=new GardenEggState { Hatched=true,Chao=new PetState { Swim=200 } } };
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
        moriRising.Cancel(); chaoMotion.Reset();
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
        if (heldFruit!=null || eatTime>0 || !moriInterests.HasMeal) throw new Exception("The player did not get free hands while the Chao kept eating");
        var flute=world.GetNode<ToyCar>("Flute");
        player.Position=friend.Position+Vector3.Back; Face(friend.Position);
        heldToy=flute; flute.Hold(HandPosition()); UpdateOffering(.016f);
        if (offerTime<=0 || moriInterests.HasMeal) throw new Exception("A new instrument did not interrupt the existing meal");
        offerTime=thinkTime=0; heldToy=null; flute.Toss(Vector3.Zero); FinishOffer();
        world.RemoveChild(food); food.QueueFree();
        var guest=new GardenEgg { Data=new GardenEggState { Hatched=true,Chao=new PetState { Fullness=20,Fun=20 } },Position=new(40,0,15) };
        world.AddChild(guest);
        var rattle=world.GetNode<ToyCar>("Rattle"); rattle.BeginPlay(guest,guest.Chao!); rattle.PlayPose(guest,guest.Art);
        player.Position=guest.Position+Vector3.Back; Face(guest.Position);
        heldToy=flute; flute.Hold(HandPosition()); UpdateOffering(.016f);
        if (offeredResident!=guest || offerTime<=0 || rattle.PlayActor!=null)
            throw new Exception("A resident Chao did not switch from the rattle to a new gift");
        offerTime=thinkTime=0; heldToy=null; flute.Toss(Vector3.Zero); FinishOffer();
        world.RemoveChild(guest); guest.QueueFree();
        var parrot=world.GetNode<TrainingAnimal>("Parrot");
        if (parrot.AnimalName!="Parrot" || parrot.Skill!=AnimalSkill.Fly) throw new Exception("The parrot is missing or trains the wrong skill");
        player.Position=friend.Position+Vector3.Back; Face(friend.Position);
        heldAnimal=parrot; int flight=pet.Stat("Fly").Level*100+pet.Stat("Fly").Progress; RunOfferCheck();
        if (heldAnimal!=null || pet.Stat("Fly").Level*100+pet.Stat("Fly").Progress!=flight+48 || parrot.Available) throw new Exception("The parrot gift did not train flight");
        ImportedChao.ClearActionPause(friendArt);
    }

    private void CheckGardenExpansionAndRest()
    {
        foreach(var route in ChaoLeisure.Routes)
        {
            float distance=0;
            for(int i=1;i<route.Length;i++) distance+=route[i].DistanceTo(route[i-1]);
            if (distance<30 || route[0].DistanceTo(route[^1])/distance<.98f)
                throw new Exception("A walking route is short or doubles back");
        }
        var neighbors=new List<GardenEgg>();
        friend.Position=new(21,0,15);
        var contacts=new List<ChaoContacts.Member> { new(friend,true) };
        for(int i=0;i<4;i++)
        {
            var actor=new GardenEgg { Data=new GardenEggState { Hatched=true,Chao=new PetState() },Position=friend.Position };
            world.AddChild(actor); neighbors.Add(actor); contacts.Add(new(actor));
        }
        for(int i=0;i<6;i++) ChaoContacts.Resolve(contacts);
        for(int i=0;i<contacts.Count;i++) for(int j=i+1;j<contacts.Count;j++)
            if (FlatDistance(contacts[i].Body.Position,contacts[j].Body.Position)<.338f)
                throw new Exception("Chao bodies still overlap after pushing each other");
        foreach(var actor in neighbors) { world.RemoveChild(actor); actor.QueueFree(); }
        var guest=new GardenEgg { Data=new GardenEggState { Hatched=true,Chao=new PetState() },Position=GardenLandscape.IslandLanding+Vector3.Right*.45f };
        world.AddChild(guest);
        var places=new Dictionary<int,IslandNap>();
        var firstNap=new IslandNap { Spaces=places }; var secondNap=new IslandNap { Spaces=places };
        var firstMotion=new ChaoMotion(); var secondMotion=new ChaoMotion();
        var sleepyA=new PetState { Energy=45 }; var sleepyB=new PetState { Energy=45 };
        friend.Position=GardenLandscape.IslandLanding;
        bool settledA=false,settledB=false;
        for(int i=0;i<7200 && (!firstNap.IsNapping || !secondNap.IsNapping);i++)
        {
            if (!firstNap.IsNapping) firstNap.Step(friend,friendArt,sleepyA,firstMotion,1f/60);
            if (!secondNap.IsNapping) secondNap.Step(guest,guest.Art,sleepyB,secondMotion,1f/60);
            settledA|=firstNap.IsSettling; settledB|=secondNap.IsSettling;
            ChaoContacts.Resolve(new ChaoContacts.Member[]{new(friend),new(guest)});
        }
        if (!firstNap.IsNapping || !secondNap.IsNapping || !settledA || !settledB ||
            firstNap.NapSpot==secondNap.NapSpot || FlatDistance(friend.Position,guest.Position)<.60f)
            throw new Exception($"Island naps did not reserve separate places: {friend.Position}/{guest.Position}, settling={settledA}/{settledB}");
        firstNap.Cancel(friendArt); secondNap.Cancel(guest.Art);
        var fullNap=new IslandNap(); var fullMotion=new ChaoMotion(); var rested=new PetState { Energy=100 };
        for(int i=0;i<600;i++)
        {
            fullNap.Step(friend,friendArt,rested,fullMotion,1f/60);
            if (fullNap.IsNapping || fullNap.IsSettling) throw new Exception("Fully rested Chao began a nap");
        }
        fullNap.Cancel(friendArt);
        var sky=new ChaoLeisure(); var hungryTired=new PetState { Energy=5,Fullness=5 };
        friend.Position=new(11,0,10); sky.BeginSky(friend.Position);
        if (!sky.Step(friend,friendArt,hungryTired,new ChaoMotion(),.02f,true) || !sky.WatchingSky)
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
        var chaoFrom=friend.Position;
        DriveShoreCheck(22,Key.W);
        if (FlatDistance(chaoFrom,friend.Position)<.35f || FlatDistance(player.Position,friend.Position)<.45f)
            throw new Exception("Player passed through the Chao instead of pushing it");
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
                throw new Exception("A Chao without entertainment need started playing");
        var nearlyFull=new PetState { Fun=98 };
        if (!instrument.BeginPlay(friend,nearlyFull)) throw new Exception("A Chao with entertainment need could not play");
        instrument.Advance(3);
        if (nearlyFull.Fun!=100 || !instrument.PlayedBy(friend))
            throw new Exception("Instrument play should finish its minute even after entertainment filled");
        instrument.Advance(57.5f);
        if (instrument.PlayedBy(friend)) throw new Exception("Instrument play exceeded its minute");

        var walk=new ChaoMotion(); var leisure=new ChaoLeisure(); var visitor=new PetState { Energy=90,Fullness=80 };
        friend.Position=new(0,0,12);
        leisure.BeginSky(friend.Position);
        if (!leisure.Step(friend,friendArt,visitor,walk,.02f,true) || !leisure.WatchingSky)
            throw new Exception("The unmarked sky-watching destination was not used");
        for(int i=0;i<100;i++){leisure.Step(friend,friendArt,visitor,walk,1f/60,true);friendArt._PhysicsProcess(1f/60);}
        if (Mathf.Abs(friendArt.GlobalBasis.Y.Normalized().Dot(Vector3.Up))>.55f)
            throw new Exception("Sky watcher did not recline supported by its paws");
        var eye=(MeshInstance3D)friendArt.FindChild("Left_Eye",true,false);
        if (!eye.Visible) throw new Exception("Sky watcher fell asleep instead of looking at the sky");
        leisure.Cancel(friendArt);
        friend.Position=ChaoRest.Bed+new Vector3(-2.1f,0,0);
        var detour=new ChaoWander(); var goal=ChaoRest.Bed+new Vector3(2.4f,0,0);
        for(int i=0;i<1400 && FlatDistance(friend.Position,goal)>.3f;i++)
        {
            var heading=detour.Steer(friend,goal-friend.Position,1f/60);
            walk.Step(friend,heading,visitor,false,false,1f/60,false,out _);
        }
        if (FlatDistance(friend.Position,goal)>.35f)
            throw new Exception($"Chao did not get around the bed: {friend.Position}");
        foreach (int route in new[]{0,1,2})
        {
            friend.Position=ChaoLeisure.Routes[route][0];
            leisure.BeginRoute(route);
            for(int i=0;i<420;i++) leisure.Step(friend,friendArt,visitor,walk,1f/60,true);
            if (FlatDistance(friend.Position,ChaoLeisure.Routes[route][0])<.5f)
                throw new Exception("A walking route left the Chao standing still: "+route);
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
        var lead=new GardenEgg { Data=new GardenEggState { Hatched=true,Chao=new PetState { Fun=20 } },Position=new(23,0,14) };
        world.AddChild(lead);
        friend.Position=new(22,0,14); player.Position=new(25,0,17);
        var first=new PetState { Fun=30,Energy=90,Fullness=80 };
        var second=lead.Chao!;
        var root=new PetState();
        var guitar=world.GetNode<ToyCar>("ElectricGuitar");
        var piano=world.GetNode<ToyCar>("Synthesizer");
        guitar.FinishBall(); piano.FinishBall();
        piano.Position=new(22.3f,0,14);
        if (!guitar.BeginPlay(lead,second)) throw new Exception("Musician did not start playing");
        guitar.PlayPose(lead,lead.Art);
        var members=new ChaoIntroductions.Candidate[]{new("main",friend,friendArt,first),new("lead",lead,lead.Art,second)};
        var link=root.SocialLink("main","lead",true)!; link.SetScoreFrom("main",-20);
        var group=new ChaoMusicGroup();
        if (group.TryJoin(root,members,new[]{members[0]},new[]{guitar,piano}))
            throw new Exception("A Chao joined a musician it dislikes");
        link.SetScoreFrom("main",0);
        if (!group.TryJoin(root,members,new[]{members[0]},new[]{guitar,piano}))
            throw new Exception("Neutral Chao did not spontaneously join music");
        for(int i=0;i<1800 && group.Active;i++)
        {
            guitar.Advance(1f/60);
            group.Advance(1f/60,root,members,System.Array.Empty<ChaoIntroductions.Candidate>(),new[]{guitar,piano});
        }
        if (group.Active || !piano.PlayedBy(friend) || !guitar.PlayedBy(lead))
            throw new Exception("The musical duet did not begin with separate instruments");
        piano.PlayPose(friend,friendArt);
        if (piano.GetNodeOrNull<Node3D>("ShoulderStrap")?.Visible!=true || piano.Basis.Z.Dot(friend.Basis.Z)>-.9f)
            throw new Exception("Synthesizer strap or keyboard orientation is wrong");
        piano.Advance(59.9f);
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

        chaoMotion.Reset(); friend.Position=GardenArt.Pond+Vector3.Right*4;
        player.Position=friend.Position+Vector3.Back*.9f; Face(friend.Position);
        sleeping=false; carrying=false; petCooldown=0; pet.Fullness=30;
        FinishOffer();
        var food=new FruitTree { IsFeeder=true,SingleUse=true }; world.AddChild(food);
        heldFruit=food; food.Hold(HandPosition());
        UpdateOffering(.1f);
        if (offerTime>0 || thinkTime>0 || eatTime>0 || heldFruit!=food)
            throw new Exception("A swimming Chao accepted a gift");
        heldFruit=null; world.RemoveChild(food); food.QueueFree();
        int care=pet.Care; float joy=pet.Joy;
        PetFriend();
        if (pet.Care!=care || pet.Joy!=joy || pettingTime>0 || CanPetMori())
            throw new Exception("Petting a swimming Chao produced a reaction");
        var swimmer=new GardenEgg { Data=new GardenEggState { Hatched=true,Chao=new PetState() },Position=friend.Position+Vector3.Left };
        world.AddChild(swimmer);
        if (swimmer.CanPet || swimmer.CanReceive) throw new Exception("Resident swimmer allowed petting or gifts");
        swimmer.Pet(); if (swimmer.Chao!.Care!=0) throw new Exception("Resident swimmer reacted to petting");
        world.RemoveChild(swimmer); swimmer.QueueFree();
        pet.Bond=PetState.CallBondThreshold;
        _UnhandledKeyInput(new InputEventKey { PhysicalKeycode=Key.Q,Pressed=true });
        if (callTime<=0) throw new Exception("A swimming Chao stopped responding to calls");
        callTime=0; following=false; friend.Position=new(27,0,12);
        var groundWalk=new ChaoMotion(); var walkingPet=new PetState { Run=80 };
        ImportedChao.ApplyDevelopment(friendArt,walkingPet);
        for(int i=0;i<180;i++)
        {
            groundWalk.Step(friend,Vector3.Back*2,walkingPet,false,false,1f/60,false,out _);
            ImportedChao.MovePose(friendArt,i*.10f,true,false,false,false,false,false);
            ((ImportedChao)friendArt)._PhysicsProcess(1f/60);
            if (i>2 && (Mathf.Abs(friend.Position.Y)>.04f || Mathf.Abs(((ImportedChao)friendArt).LowestSole()-.003f)>.014f))
                throw new Exception($"Walking Chao lost contact with flat grass: origin={friend.Position.Y}, sole={((ImportedChao)friendArt).LowestSole()}");
        }
        if (stats.Text.Contains("readiness",StringComparison.OrdinalIgnoreCase))
            throw new Exception("Hidden courtship readiness leaked into the card");
    }

    private void CheckBallAndInstruments()
    {
        var other=new GardenEgg { Data=new GardenEggState { Hatched=true,Chao=new PetState() },Position=new(14,0,12) };
        world.AddChild(other);
        var prop=world.GetNode<ToyCar>("BeachBall");
        var root=new PetState();
        var first=new PetState { Sociability=80,Fun=0 };
        var second=other.Chao!;
        var a=new ChaoIntroductions.Candidate("a",friend,friendArt,first);
        var b=new ChaoIntroductions.Candidate("b",other,other.Art,second);
        var both=new[]{a,b};
        var link=root.SocialLink("a","b",true)!; link.Met=link.Introduced=true;
        void Setup()
        {
            friend.Position=new(13,0,12); other.Position=new(13.6f,0,12);
            first.Fun=second.Fun=0; first.Joy=second.Joy=80; second.Energy=80;
            second.Manners=10; first.Energy=80; link.SetScoreFrom("a",20); link.SetScoreFrom("b",20);
            prop.FinishBall();
            if (!prop.BeginPlay(friend,first)) throw new Exception("Beach ball could not be picked up for play");
        }
        GD.Seed(914);
        Setup(); second.Clumsy=true; second.ActivityPreference=1;
        var test=new ChaoBallGame();
        bool thought=false,toss=false,fetch=false,returned=false;
        for (int i=0;i<2400;i++)
        {
            test.Advance(1f/30,root,both,both,new[]{prop});
            thought|=test.Stage=="Consider" && test.Active;
            toss|=test.Stage=="Toss" && test.Active;
            fetch|=test.Stage=="Fetch" && test.Active;
            returned|=test.Stage=="Return" && test.Active;
            if (i>2 && !test.Active) break;
        }
        if (!thought || !toss || !fetch || !returned || test.Active || second.Fun<=0)
            throw new Exception($"Ball session incomplete: thought={thought}, toss={toss}, fetch={fetch}, return={returned}, stage={test.Stage}, active={test.Active}");
        foreach (int response in new[]{0,1,2})
        {
            Setup(); test=new ChaoBallGame();
            if (response==0) link.SetScoreFrom("b",-30);
            else { second.Energy=20; second.Joy=20; second.Manners=response==1 ? 90 : 10; }
            bool refused=false,sad=false;
            float joy=first.Joy;
            for (int i=0;i<1000;i++)
            {
                test.Advance(1f/30,root,both,both,new[]{prop});
                refused|=test.Stage=="Refuse" && test.Active;
                sad|=test.Stage=="Sad" && test.Active;
                if (i>2 && !test.Active) break;
            }
            if (!refused || !sad || test.Active || first.Joy>=joy)
                throw new Exception("A ball invitation did not handle refusal "+response);
        }
        Setup(); test=new ChaoBallGame(); test.Advance(.1f,root,both,both,new[]{prop});
        prop.TakeFromPlay(); test.Advance(.1f,root,both,both,new[]{prop});
        if (test.Active) throw new Exception("Taking the ball did not free both Chao");
        foreach (string name in new[]{"ElectricGuitar","Synthesizer"})
        {
            var instrument=world.GetNode<ToyCar>(name); first.Fun=0;
            if (!instrument.BeginPlay(friend,first) || !instrument.PlayPose(friend,friendArt) ||
                instrument.GetNodeOrNull<AudioStreamPlayer3D>("ChaoCue")?.Stream==null)
                throw new Exception("Instrument animation or sound missing: "+name);
            instrument.Advance(instrument.PlayDuration+.5f);
            if (instrument.PlayedBy(friend)) throw new Exception("Instrument was not placed after playing");
        }
        other.QueueFree();
        ImportedChao.ClearBallReaction(friendArt);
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
                taste.Begin(food,taster,friend.Position,givenBy:PetState.CurrentHero);
                taste.Advance(.90f,food,taster,friendArt,friend.Position+Vector3.Up*.22f);
                if (food.Bites!=0) throw new Exception("A special fruit shrank before the tasting animation");
                taste.Advance(.11f,food,taster,friendArt,friend.Position+Vector3.Up*.22f);
                if (kind==favorite)
                {
                    if (food.Bites!=1 || taster.Bond!=bond+1 || taster.RelationshipWith()!=affection+1 ||
                        taster.Fullness<=fullness || taste.Rejected)
                        throw new Exception("A favorite fruit did not award the giver one extra affection point");
                    taste.Begin(food,taster,friend.Position,givenBy:PetState.CurrentHero);
                    taste.Advance(1.01f,food,taster,friendArt,friend.Position+Vector3.Up*.22f);
                    if (taster.RelationshipWith()!=affection+1) throw new Exception("A partially eaten fruit awarded the favorite bonus twice");
                }
                else
                {
                    if (!taste.Rejected || !taste.RejectedForTaste || food.Bites!=0 ||
                        taster.Fullness!=fullness || taster.Bond!=bond || taster.RelationshipWith()!=affection)
                        throw new Exception("A Chao ate an unfavorite special fruit");
                    taste.ThrowBehind(food,friend,friendArt);
                    var orb=friendArt.GetNode<EmotionOrb>("MoodOrb");
                    if (orb.CurrentGlyph!="spring") throw new Exception("Taste refusal did not show a spring");
                    orb._PhysicsProcess(1.01f);
                    if (orb.CurrentGlyph=="spring") throw new Exception("Taste refusal spring lasted longer than one second");
                }
                food.QueueFree();
            }
        }
        foreach (var entry in new[]{pet}.Concat(pet.GardenEggs.Where(egg=>egg.Chao!=null).Select(egg=>egg.Chao!)))
            if (!FruitKinds.IsSpecial(entry.FavoriteFruit)) throw new Exception("A Chao has no innate special fruit preference");

        showBag=true;
        pet.Stars=100;
        for (int i=0;i<FruitKinds.Special.Length;i++)
        {
            shopColor=GardenEgg.Colors.Length+1+i;
            int before=pet.FruitCount(FruitKinds.Special[i]);
            BuyShopItem();
            if (pet.FruitCount(FruitKinds.Special[i])!=before+1) throw new Exception("New shop fruit was not added to the bag");
        }
        for (int i=0;i<FruitKinds.ShopSeeds.Length;i++)
        {
            shopColor=GardenEgg.Colors.Length+1+FruitKinds.Special.Length+i;
            BuyShopItem();
            if (pet.SeedCount(FruitKinds.ShopSeeds[i])<=0) throw new Exception("Tree seed could not be bought");
        }
        RefreshBagCatalog();
        player.Position=new(35,0,16);
        bagSeeds.Select(1);
        int seeds=pet.SeedCount(FruitKinds.Blue);
        PlantSelectedSeed();
        if (pet.GardenTrees!.Count!=7 || pet.SeedCount(FruitKinds.Blue)!=seeds)
            throw new Exception("Planting an eighth tree consumed a seed or exceeded the limit");
        pet.SeedBag[FruitKinds.Moonblossom]=1; // Mission reward fixture also exercises the existing planting path.
        for (int i=0;i<FruitKinds.Growable.Length;i++)
        {
            var original=world.GetChildren().OfType<FruitTree>().First(tree=>!tree.IsFeeder);
            var position=original.Position;
            player.Position=position+Vector3.Back*1.9f;
            bagSeeds.Select(i);
            string kind=FruitKinds.Growable[i];
            seeds=pet.SeedCount(kind);
            PlantSelectedSeed();
            var planted=world.GetChildren().OfType<FruitTree>().First(tree=>!tree.IsFeeder && tree.Position==position);
            if (pet.GardenTrees.Count!=7 || planted.Kind!=kind || planted.Mature || planted.CanShake ||
                pet.SeedCount(kind)!=seeds-1 ||
                world.GetChildren().OfType<FruitTree>().Count(tree=>!tree.IsFeeder)!=7)
                throw new Exception($"Replanting failed: kind={kind}, actual={planted.Kind}, grown={planted.Mature}, seed={pet.SeedCount(kind)}/{seeds}, roots={pet.GardenTrees.Count}, message={toast.Text}, free={HandsAvailable}, activeFruit={original.HasActiveFruit}");
            foreach (var slot in planted.Slots) slot.UpdateFruit(180);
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
        var eggState=new GardenEggState { Hatched=true,Color="Pink",Chao=otherState,X=14,Z=12 };
        var other=new GardenEgg { Data=eggState,Position=new(14,0,12) };
        world.AddChild(other);
        pet.GardenEggs.Add(eggState);
        pet.Sociability=25;
        friend.Position=new(13,0,12);
        var test=new ChaoIntroductions();
        IReadOnlyList<ChaoIntroductions.Candidate> Eligible() =>
            new ChaoIntroductions.Candidate[]{new("main",friend,friendArt,pet),new(eggState.Id,other,other.Art,otherState)};
        int saves=0;
        bool thought=false, idea=false, smiled=false, touched=false;
        var mainOrb=friendArt.GetNode<EmotionOrb>("MoodOrb");
        var eye=(MeshInstance3D)other.Art.FindChild("Left_Eye",true,false);
        var firstPaw=(Node3D)friendArt.FindChild("PaddleR",true,false);
        var secondPaw=(Node3D)other.Art.FindChild("PaddleR",true,false);
        for (int i=0;i<1050;i++)
        {
            test.Advance(1f/60,pet,Eligible,()=>saves++);
            friendArt._PhysicsProcess(1f/60);other.Art._PhysicsProcess(1f/60);
            thought|=mainOrb.CurrentGlyph=="?";
            idea|=mainOrb.CurrentGlyph=="!";
            smiled|=saves==1 && other.Art is ImportedChao { Expression:ChaoExpression.Happy };
            touched|=test.Active && saves==0 &&
                firstPaw.ToGlobal(Vector3.Down*.054f).DistanceTo(secondPaw.ToGlobal(Vector3.Down*.054f))<.045f;
        }
        var link=pet.SocialLink(eggState.Id,"main");
        if (!thought || !idea || !smiled || !touched || saves!=1 || test.Active || link is not { Met:true,Introduced:true } ||
            link.Status!="Acquaintance" || FlatDistance(friend.Position,other.Position)>.375f)
            throw new Exception("Chao did not complete a single reciprocal introduction");
        OpenRelationships();
        int index=relationshipIds.IndexOf(eggState.Id);
        if (index<0) throw new Exception("The other Chao was missing from Relationships");
        relationshipPeers.Select(index);
        relationshipDetailsOpen=true;
        RefreshRelationshipDetail();
        if (!relationshipDetail.Text.StartsWith("✓") || relationshipMeter.Value!=link.Score)
            throw new Exception("Relationship details did not show the saved introduction");
        CloseRelationships();
        memoriesOpen=false;if(memoriesPanel!=null)memoriesPanel.Hide();

        string folder=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(savePath)!,"social-editor");
        var bridge=new ChaoEditorBridge(folder);
        var roster=new Dictionary<string,PetState> { ["main"]=pet,[eggState.Id]=otherState };
        bridge.Poll(roster,true);
        var document=System.Text.Json.Nodes.JsonNode.Parse(System.IO.File.ReadAllText(
            System.IO.Path.Combine(folder,"chao-editor-state.json")))!;
        string request=System.Text.Json.JsonSerializer.Serialize(new
        {
            session=document["session"]!.GetValue<string>(),id=Guid.NewGuid().ToString(),target=eggState.Id,
            patch=new Dictionary<string,int>(),relationship=new { other="main",met=false,score=-30 }
        });
        System.IO.File.WriteAllText(System.IO.Path.Combine(folder,"chao-editor-request.json"),request);
        if (bridge.Poll(roster,true)==null || link.Met || !link.Introduced || link.StatusFrom(eggState.Id)!="Rival")
            throw new Exception("Editor could not change the reciprocal introduction checkbox and affinity");
        for (int i=0;i<240;i++) test.Advance(1f/60,pet,Eligible,()=>saves++);
        Save();
        var loaded=SaveStore.Load(savePath,out _).SocialLink(eggState.Id,"main");
        if (saves!=1 || test.Active || (loaded is not { Met:false,Introduced:true } || loaded.ScoreFrom(eggState.Id)!=-30))
            throw new Exception("A pair repeated its introduction or failed to save the editor change");
    }

    private void CheckSleepAndWandering()
    {
        friend.Rotation=new(0,1.1f,0);
        ImportedChao.SleepPose(friendArt,0);
        Vector3 length=friendArt.GlobalBasis.Y.Normalized();
        foreach (float at in new[]{6.6f,12f,18.8f,23f,31.5f})
        {
            ImportedChao.SleepPose(friendArt,at,15);
            var axis=friendArt.GlobalBasis.Y.Normalized();
            if (axis.Dot(length)<.999f || Mathf.Abs(axis.Y)>.01f)
                throw new Exception("A sleeping Chao changed direction or sat up while rolling");
        }
        var paw=(Node3D)friendArt.FindChild("PaddleR",true,false);
        ImportedChao.SleepPose(friendArt,23,15);
        float scratching=paw.Rotation.X;
        ImportedChao.SleepPose(friendArt,23,90);
        if (scratching<.45f || paw.Rotation.X>0)
            throw new Exception("Manners did not control scratching in sleep");
        ImportedChao.CloseEyes(friendArt,false);
        var recover=new ChaoMotion();
        recover.Tumble();
        if (!recover.Recover(friendArt,2.99f) || friendArt.RotationDegrees.X<85)
            throw new Exception("Fallen Chao did not stay prone for three seconds");
        recover.Recover(friendArt,.43f);
        if (!recover.Recover(friendArt,1.90f) || Mathf.Abs(friendArt.RotationDegrees.X)>.1f ||
            !recover.Recover(friendArt,.11f) || recover.Recover(friendArt,.02f))
            throw new Exception("Fallen Chao did not wait upright before walking");

        var walker=new ChaoMotion();
        var stroll=new ChaoWander();
        var strollPet=new PetState { Run=180 };
        friend.Position=kitchen+Vector3.Back*2.2f;
        var goal=kitchen+Vector3.Forward*2.2f;
        for (int i=0;i<380;i++)
        {
            var toward=goal-friend.Position; toward.Y=0;
            walker.Step(friend,stroll.Steer(friend,toward,1f/60),strollPet,false,false,1f/60,true,out _);
            if (FlatDistance(friend.Position,kitchen)<1.18f)
                throw new Exception("Wandering Chao tried to walk through the feeder");
        }
        if (FlatDistance(friend.Position,goal)>.65f) throw new Exception($"Chao did not detour around the feeder: {friend.Position}");

        friend.Position=GardenArt.Pond+new Vector3(4,0,4);
        var from=friend.Position;
        walker.Step(friend,Vector3.Right*4,new PetState(),false,true,1f/60,true,out _);
        if (FlatDistance(from,friend.Position)>.0053f)
            throw new Exception("A Chao carried its walking speed into struggling in water");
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
        var walker=new ChaoMotion();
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
        if (Mathf.Abs(friendArt.GlobalBasis.Y.Normalized().Y)>.02f)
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
            swam|=walker.IsSwimmingAt(friend.Position);
        }
        if (!swam || visit.IsVisiting || FlatDistance(friend.Position,GardenArt.SwimExit)>.4f)
            throw new Exception($"Island return did not walk into the water and swim to the bank: {friend.Position}");
        var pillar=new ChaoPillarVisit();
        walker.Reset();
        var top=GardenLandscape.SouthPillars[0];
        friend.Position=new(top.X-2,0,top.Z);
        bool climbed=false, flew=false, started=false;
        for (int i=0;i<2400;i++)
        {
            pillar.Step(friend,friendArt,athlete,walker,1f/30,true);
            started|=pillar.Active;
            climbed|=friend.Position.Y>=top.Y-.04f;
            flew|=walker.Flying;
            if (started && !pillar.Active) break;
        }
        if (!climbed || !flew) throw new Exception($"A strong Chao did not climb a southern pillar and glide: {friend.Position}");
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

    private void CheckChaoInterests()
    {
        var choices=new ChaoInterests();
        var walker=new ChaoMotion();
        var curious=new PetState { FavoriteToy="Rattle",FavoriteFruit="Heart Fruit",FavoriteInstrument="Flute",Fun=42 };
        var car=new ToyCar();
        var rattle=new ToyCar { IsRattle=true };
        world.AddChild(car);
        world.AddChild(rattle);
        friend.Position=new(13,0,8);
        car.Position=friend.Position+Vector3.Back*.28f;
        rattle.Position=friend.Position+Vector3.Back*.39f;
        var orb=friendArt.GetNode<EmotionOrb>("MoodOrb");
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
        Advance(5);
        if (!HasGlyph("?") || rattle.PlayedBy(friend)) throw new Exception("A favorite should prompt thought before play");
        Advance(3.99f);
        if (!HasGlyph("?")) throw new Exception("The Chao did not think for four seconds");
        Advance(.02f);
        if (HasGlyph("?") || HasGlyph("!") || !eye.Visible)
            throw new Exception("The orb did not return to normal between thought and discovery");
        Advance(.50f);
        if (!HasGlyph("!") || friendArt is not ImportedChao { Expression:ChaoExpression.Happy } || rattle.PlayedBy(friend))
            throw new Exception("The idea did not produce a happy exclamation before play");
        Advance(1.98f);
        if (rattle.PlayedBy(friend)) throw new Exception("Chao started playing before the two-second reaction");
        Advance(.02f);
        if (HasGlyph("!") || eye.Visible || rattle.PlayedBy(friend))
            throw new Exception("Chao did not lower the thinking paw before playing");
        Advance(.20f);
        if (!rattle.PlayedBy(friend) || car.PlayedBy(friend) || eye.Visible || HasGlyph("!"))
            throw new Exception("Chao did not choose the favorite rattle and keep happy eyes while playing");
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
        var bedJump=new ChaoMotion();
        friend.Position=ChaoRest.Bed+new Vector3(.39f,.43f,.33f);
        var novice=new PetState();
        bedJump.LeapFromBed(friend,novice);
        for (int i=0;i<90 && bedJump.Airborne;i++)
            bedJump.Step(friend,Vector3.Zero,novice,false,false,1f/60,true,out _);
        if (bedJump.Airborne || friend.Position.Y>.12f || FlatDistance(friend.Position,ChaoRest.Bed)<1.55f)
            throw new Exception($"Chao did not jump clear of the bed: {friend.Position}");
        var can=CanInGarden ?? throw new Exception("Watering can is missing");
        friend.Position=can.Position+Vector3.Back;
        var route=new ChaoMotion();
        can.Advance(200);
        if (can.Step(friend,friendArt,new PetState { Intelligence=240 },route,.016f,true))
            throw new Exception("Chao without enough kindness took the watering can");
        var gardener=new PetState { Intelligence=240,Kindness=65 };
        var inside=can.GetNode<Node3D>("WaterInside");
        var drops=can.GetNode<CpuParticles3D>("WateringDrops");
        bool filled=false, poured=false, done=false;
        for (int i=0;i<4800;i++)
        {
            can.Advance(1f/30);
            if (!can.Step(friend,friendArt,gardener,route,1f/30,true)) { done=true; break; }
            filled|=inside.Visible;
            poured|=drops.Emitting;
        }
        if (!filled || !poured || !done || inside.Visible || can.Position.DistanceTo(friend.Position)<.43f)
            throw new Exception($"Watering trip did not finish: filled={filled}, poured={poured}, done={done}, can={can.Position}, Chao={friend.Position}");
    }

    private void CheckHeartFruitAndCourtship()
    {
        shopColor=GardenEgg.Colors.Length;
        pet.Stars=4;
        BuyShopItem();
        BuyShopItem();
        if (pet.BagHeartFruit!=2 || pet.Stars!=0) throw new Exception("Heart Fruit was not sold into the bag");
        var parent=new GardenEgg
        {
            Data=new GardenEggState { Color="Pink",Hatched=true,Chao=new PetState { Fullness=100 } },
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
        if (pet.BagHeartFruit!=0 || pet.CourtshipReadiness!=100 || parent.Chao!.CourtshipReadiness!=100)
            throw new Exception("Each Heart Fruit should prepare one Chao even if it is full");
        if (!courtship.Sit(friend,friendArt,pet,"White",world,.5f))
            throw new Exception("The first ready Chao did not sit among flowers");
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
        pet.BloomRemaining=1;
        if (!courtship.Sit(friend,friendArt,pet,"White",world,.5f) ||
            courtship.Sit(friend,friendArt,pet,"White",world,.51f) ||
            courtship.IsBlooming(friend) || pet.CourtshipReadiness!=0)
            throw new Exception("A Chao that waited alone did not leave courtship when the window expired");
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
}
