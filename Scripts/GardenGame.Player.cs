using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public partial class GardenGame
{
    private static bool Held(Key key) => Input.IsPhysicalKeyPressed(key);
    private static Vector2 MovementAxes() => new(
        (Held(Key.D) || Held(Key.Right) ? 1 : 0) - (Held(Key.A) || Held(Key.Left) ? 1 : 0),
        (Held(Key.S) || Held(Key.Down) ? 1 : 0) - (Held(Key.W) || Held(Key.Up) ? 1 : 0));

    private Vector3 HandPosition()
    {
        Vector3 forward=Vector3.Back.Rotated(Vector3.Up,player.Rotation.Y);
        return avatarWalk?.Grip() is Vector3 grip ? grip+forward*.075f+Vector3.Up*.025f :
            player.Position+new Vector3(0,.86f,.69f).Rotated(Vector3.Up,player.Rotation.Y);
    }

    private Vector3 ThrowImpulse()
    {
        Vector3 direction = cameraRig.RelativeDirection(MovementAxes());
        if (direction.IsZeroApprox()) direction=player.Basis.Z;
        return direction*6.2f+Vector3.Up*4.6f;
    }

    // How far the hero sinks to reach the ground: these poses were made for longer legs.
    private float petLean;
    private float BodyDrop(float full)=>full*(avatarWalk?.LegScale ?? 1);
    private bool LoadAvatar()
    {
        string path = HeroModels.Of(gardener);
        var document = new GltfDocument();
        var state = new GltfState();
        if (document.AppendFromFile(ProjectSettings.GlobalizePath(path),state) != Error.Ok)
        {
            GD.PushError("The new player model could not be loaded.");
            return false;
        }
        var scene = document.GenerateScene(state) as Node3D;
        if (scene == null) return false;
        foreach (var child in playerArt.GetChildren().OfType<Node3D>()) child.Hide();
        importedAvatar = new Node3D { Name = "ImportedAvatar" };
        playerArt.AddChild(importedAvatar);
        importedAvatar.AddChild(scene);
        avatarWalk = AvatarWalk.FromScene(scene);
        // One simple closed figure casts the shadow; the drawn meshes only receive it.
        foreach(var mesh in scene.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>())
        {
            avatarWalk?.BindFace(mesh);
            mesh.CastShadow=mesh.Name.ToString().Contains("Shadow") ? GeometryInstance3D.ShadowCastingSetting.ShadowsOnly : GeometryInstance3D.ShadowCastingSetting.Off;
        }
        return true;
    }

    // The closest camera looks at this hero's own face and shoulders.
    private void BindPortrait()
    {
        cameraRig.PortraitOf=player;
        if(avatarWalk?.Skeleton is {} bones && bones.FindBone("eye.L") is >=0 and var eye)
            cameraRig.PortraitHeight=bones.GetBoneGlobalRest(eye).Origin.Y-.055f;
    }

    private void MovePlayer(float dt,Vector3? checkDirection=null)
    {
        Vector3 before = player.Position;
        Vector3 direction = checkDirection ?? meetingWay ?? cameraRig.RelativeDirection(MovementAxes());
        // Скорость — первое удобное место для твоих экспериментов с кодом.
        bool inWater=WaterArt.PlayerWet(zone,player.Position);
        if (inWater) dashTime=0;
        float speed = inWater ? 3.7f*.63f : dashTime > 0 ? 10 : Held(Key.Shift) ? 5.5f : 3.7f;
        if (HandsHoldTamagochi) speed *= OnWalk ? .92f : .7f; // On a walk a slow or tired one may be carried along without holding everybody up.
        playerWaterSteps.SetArea(zone);
        pushResistance=Mathf.MoveToward(pushResistance,0,dt);
        if (pushResistance>0) speed*=.965f;
        if (machineLoad>0 || pickingItem || (HandsHoldTamagochi && pickupTime<PickupDuration) || (releasePose>0 && !throwingPose) || pettingTime>0 || treeReachTime>0) speed = 0;
        Vector3 target = KeepInGarden(player.Position + direction*speed*dt,allowWater:true,allowFeeder:verticalSpeed!=0 || player.Position.Y>.16f);
        if(zone==GardenZone.CoastalCove)
        {
            var safe=CoastalCove.WadingTarget(player.Position,target);
            if(FlatDistance(safe,target)>.003f && messageTime<=0)Notify("Deep water beyond the reef. Stay in the lagoon.");
            target=safe;
        }
        Vector3 horizontal = new(target.X-player.Position.X,0,target.Z-player.Position.Z);
        if(SiteMission?.Counterweight.Push(player,horizontal)==true){horizontal*=.8f;pushResistance=.15f;}
        var wall = horizontal.LengthSquared()>.000001f ? player.MoveAndCollide(horizontal) : null;
        if (wall!=null)
        {
            var normal=wall.GetNormal();
            bool noStep=wall.GetCollider() is GodotObject body && body.HasMeta("no_step");
            bool jumpable=wall.GetCollider() is GodotObject obstacle && obstacle.HasMeta("jumpable");
            if (jumpable && (verticalSpeed>0 || player.Position.Y>.16f) && TryStepUp(wall.GetRemainder())) wall=null;
            // A wall that must not be climbed pushes back level; a ramp of the same body (the ends of the old bridge) is walked up.
            if (wall!=null && noStep && normal.Y<.6f) normal=new Vector3(normal.X,0,normal.Z).Normalized();
            if (wall!=null && (noStep || normal.Y>=.6f || !TryStepUp(wall.GetRemainder())))
                player.MoveAndCollide(wall.GetRemainder().Slide(normal));
        }

        float fallingSpeed=verticalSpeed;

        const float floorSnap=.085f;
        var support = verticalSpeed<=0 ? player.MoveAndCollide(Vector3.Down*floorSnap,testOnly:true) : null;
        bool grounded = support!=null && support.GetNormal().Y>.58f;
        if (grounded && verticalSpeed==0)
        {
            if (support!.GetTravel().LengthSquared()>.000016f) player.MoveAndCollide(Vector3.Down*floorSnap);
        }
        else
        {
            verticalSpeed -= 18*dt;
            var impact=player.MoveAndCollide(Vector3.Up*verticalSpeed*dt);
            if (impact!=null)
            {
                grounded=verticalSpeed<=0 && impact.GetNormal().Y>.58f;
                verticalSpeed=0;
            }
        }
        if(ArrivalSites.Is(zone) && RecoverAtArrival(grounded))return;
        if (direction.LengthSquared() > 0 && speed>0)
            player.Rotation = new(0, Mathf.LerpAngle(player.Rotation.Y, Mathf.Atan2(direction.X, direction.Z), 1-Mathf.Exp(-15*dt)), 0);
        if (zone is GardenZone.Garden or GardenZone.CoastalCove or GardenZone.MarbleIsle or GardenZone.Village) PushGardenObjects(before);
        float speedNow = FlatDistance(before,player.Position)/Math.Max(dt,.001f);
        if (grounded) groundHold=.065f;
        else groundHold=verticalSpeed>0 ? 0 : Math.Max(0,groundHold-dt);
        bool lowStep=false;
        if (!grounded && verticalSpeed<=0)
        {
            bool nearStones=zone==GardenZone.Garden && GardenLandscape.IslandSteps.Any(stone=>FlatDistance(player.Position,stone)<1.4f);
            var below=player.MoveAndCollide(Vector3.Down*(nearStones ? .72f : .34f),testOnly:true);
            lowStep=below!=null && below.GetNormal().Y>.58f;
        }
        avatarWalk?.Step(dt,speedNow,grounded || groundHold>0 || lowStep,HandsHoldTamagochi,verticalSpeed,inWater,player,
            pickingItem || releasePose>0 || pettingTime>0 || treeReachTime>0 || offerTime>0 ||
            heldFruit!=null || heldToy!=null || heldShell!=null || heldAnimal!=null || machineLoad>0);
        playerArt.Position=new(0,Mathf.Lerp(playerArt.Position.Y,-BodyDrop(.54f)*offerLean,1-Mathf.Exp(-12*dt)),0);
        bool wetNow=WaterArt.PlayerWet(zone,player.Position);
        bool wading=wetNow && grounded && speedNow>.2f;
        if(wading && avatarWalk!=null)
            for(int foot=0;foot<2;foot++)
            {
                if((avatarWalk.FootContacts & (1<<foot))==0)continue;
                var contact=avatarWalk.FootPosition(foot==1);
                if(!WaterArt.PlayerWet(zone,new(contact.X,player.Position.Y,contact.Z)))continue;
                float surface=WaterArt.Level(zone,contact);
                if(playerWaterSteps.Contact(contact,surface,speedNow*(Held(Key.Shift) ? 1.15f : 1)))
                {
                    playerSplashes.GlobalPosition=new(contact.X,surface+.021f,contact.Z);
                    playerSplashes.Restart();playerSplashes.Emitting=true;
                }
            }
        if(zone==GardenZone.Expedition && !wetNow && grounded && speedNow>.2f && avatarWalk!=null && MeadowWeather.Wet>.05f)
            for(int foot=0;foot<2;foot++)
            {
                if((avatarWalk.FootContacts & (1<<foot))==0)continue;
                var contact=avatarWalk.FootPosition(foot==1);if(MeadowPuddles.Under(new(contact.X,player.Position.Y,contact.Z))==null)continue;
                float strength=Mathf.Clamp((speedNow-1)/4.5f,.15f,.9f);MeadowPuddles.Splash(contact,strength);
                if(strength>.75f)expeditionTeam?.Puddles.Splashed(contact,null);
            }
        if(zone==GardenZone.CoastalCove && !wetNow && grounded && speedNow>.2f && avatarWalk!=null)
            for(int foot=0;foot<2;foot++)
                if((avatarWalk.FootContacts & (1<<foot))!=0)
                {
                    var contact=avatarWalk.FootPosition(foot==1);
                    // The whole shoe: 41 cm long, 18 wide, its middle before the ankle, the toes a little outward.
                    float turn=player.Rotation.Y+(foot==1 ? -.14f : .14f);SandPrints.Press(contact+new Vector3(Mathf.Sin(turn),0,Mathf.Cos(turn))*.075f,turn,.27f,.46f);
                }
        SwimAudio.Wade(wadeSound,wading ? FlatDistance(before,player.Position) : 0,wetNow && grounded,ref wadeStride);
        float waterImpactY=WaterArt.Level(zone,player.Position)+.021f;
        if (wetNow && before.Y>waterImpactY && player.Position.Y<=waterImpactY && fallingSpeed<-5.8f)
        {
            var drift=player.Position-before; drift.Y=0;
            impactSpray.Position=new(0,waterImpactY-player.Position.Y,0);
            impactSpray.Direction=player.GlobalBasis.Inverse()*(Vector3.Up+drift.Normalized()*.48f).Normalized();
            impactSpray.Restart();
            impactSpray.Emitting=true;
            impactSound.Play();
        }

    }

    private void PushGardenObjects(Vector3 previous)
    {
        void Push(CharacterBody3D actor,float radius,float height,Vector3 offset=default)
        {
            GardenContact.Resolve(player,previous,actor.Position+offset,radius,height,travel=>
            {
                if (actor is ToyCar) pushResistance=.08f;
                if (actor is ToyCar toy) toy.PushAside(travel);
                else GardenContact.Move(actor,travel);
            });
            GardenContact.SeparatePlayer(player,actor.Position+offset,radius,height);
        }
        // U.8.5в: the player pushes every Tamagochi body the same way (not one in the hands, in flight or in the machine).
        foreach (var tamagochi in GardenTamagochi())
            if (tamagochi!=heldTamagochi && !tamagochi.InMachine && tamagochi.Handoff==null && !tamagochi.InFlight && !tamagochi.Held)
            {
                bool swimming=zone==GardenZone.Garden && tamagochi.Hatched && GardenArt.IsPondWater(tamagochi.Body.Position);
                float radius=swimming ? .25f : .17f;
                if (tamagochi.AtPlayersFeet)
                {
                    // Just set down at the feet: no shove until the player has stepped clear of it.
                    if (FlatDistance(player.Position,tamagochi.Body.Position)<.30f+radius+.05f) continue;
                    tamagochi.AtPlayersFeet=false;
                }
                Push(tamagochi.Body,radius,.40f,swimming ? tamagochi.Body.Basis.Z*.17f : Vector3.Zero);
            }
        foreach (var fruit in FruitSlots())
        {
            if (!fruit.Pushable || fruit==heldFruit || fruit.IsFeeder && !fruit.SingleUse) continue;
            GardenContact.Resolve(player,previous,fruit.FruitPosition,.15f,.27f,travel=>{ pushResistance=.08f; fruit.PushAside(travel); });
            GardenContact.SeparatePlayer(player,fruit.FruitPosition,.15f,.27f);
        }
        foreach (var toy in GardenToys)
            if (toy!=heldToy && toy.PlayerCanTake && (toy.PlayActor==null || toy.IsGroundToy)) Push(toy,toy.IsBeachBall ? .115f : .15f,.23f);
        foreach (var animal in GardenAnimals)
            if (animal!=heldAnimal && animal.Available) PushAnimal(animal);
        void PushAnimal(TrainingAnimal animal)
        {
            GardenContact.Resolve(player,previous,animal.Position,.13f,.35f,travel=>{ pushResistance=.08f; animal.PushAside(travel); });
            GardenContact.SeparatePlayer(player,animal.Position,.13f,.35f);
        }
        if (CanInGarden is {} can && !can.InUse)
        {
            GardenContact.Resolve(player,previous,can.Position,.13f,.30f,travel=>{ pushResistance=.08f; can.PushAside(travel); });
            GardenContact.SeparatePlayer(player,can.Position,.13f,.30f);
        }
    }

    internal static CpuParticles3D CreateSplashes(Node3D actor)
    {
        var drops=new CpuParticles3D
        {
            Emitting=false, LocalCoords=false, Amount=36, Lifetime=.38f,
            EmissionShape=CpuParticles3D.EmissionShapeEnum.Box,
            EmissionBoxExtents=new(.13f,.01f,.16f),
            Direction=Vector3.Up, Spread=59, Gravity=new(0,-6,0),
            InitialVelocityMin=.42f, InitialVelocityMax=1.42f,
            Mesh=new SphereMesh { Radius=.023f, Height=.046f, RadialSegments=6,Rings=3,
                Material=GardenArt.Material(new Color("a8ccd2")) }
        };
        actor.AddChild(drops);
        return drops;
    }

    internal static void SetSplashes(CpuParticles3D drops,bool active,float feetY,float waterY=.025f)
    {
        drops.Position=new(0,waterY-feetY,0);
        drops.Emitting=active;
    }

    private void PoseTamagochi(float dt,bool moving,bool swimming)
    {
        if (moving) moriAutonomy.Gait+=dt*(swimming ? 8.5f : 12);
        ImportedTamagochi.Gait(friendArt,moriAutonomy.Gait,moving,swimming);
    }

    private bool TryStepUp(Vector3 motion)
    {
        const float height = .43f;
        if (verticalSpeed != 0 || motion.LengthSquared()<.00001f) return false;
        Vector3 rise = Vector3.Up*height;
        // Probe far enough for the capsule to find support beyond the vertical edge.
        motion += motion.Normalized()*.28f;
        var elevated = player.GlobalTransform;
        elevated.Origin += rise;
        if (player.TestMove(player.GlobalTransform,rise) || player.TestMove(elevated,motion)) return false;
        elevated.Origin += motion;
        var support = new KinematicCollision3D();
        if (!player.TestMove(elevated,Vector3.Down*(height+.09f),support) || support.GetNormal().Y<.55f)
            return false;
        // A ledge whose rim sits right at the capsule's equator after the rise is not swept as a hit;
        // the probe then starts inside the rock and reports its top. A step is never higher than the rise.
        if (support.GetPosition().Y>elevated.Origin.Y+.02f) return false;
        player.MoveAndCollide(rise);
        player.MoveAndCollide(motion);
        player.MoveAndCollide(Vector3.Down*(height+.09f));
        return true;
    }

    // How near the hero comes to a pet it bends down to (its arms are short).
    private const float CloseReach=.56f;
    private void UpdatePickupPose(float dt)
    {
        bool picking=HandsHoldTamagochi || pickingItem;
        if (picking) pickupTime = Math.Min(PickupDuration,pickupTime+dt);
        float t = picking ? pickupTime/PickupDuration : 0;
        if (picking && t<.46f)
        {
            Vector3 approach=pickupStart-player.Position;
            approach.Y=0;
            float distance=Mathf.Clamp(approach.Length()-CloseReach,0,Mathf.Min(dt,.05f)*4.6f);
            if (distance>0) player.MoveAndCollide(approach.Normalized()*distance);
        }
        float crouch = picking ? Mathf.SmoothStep(0,.38f,t)*(1-Mathf.SmoothStep(.42f,1,t)) : 0;
        float bend = crouch*.22f;
        if (pickingItem && pickupTime>=PickupDuration) pickingItem=false;
        bool handsFull = heldShell!=null || heldTamagochi!=null || heldCompanion!=null || heldAnimal != null || heldFruit != null || heldToy!=null;
        if (releasePose>0)
        {
            releasePose = Math.Max(0,releasePose-dt);
            float progress = 1-releasePose/SetDownDuration;
            crouch=throwingPose ? 0 : Mathf.Sin(progress*Mathf.Pi);
            bend = Mathf.Sin(progress*Mathf.Pi) * (throwingPose ? -.55f : .22f);
            if (releaseObject!=null && progress>=.5f)
            {
                var putDown=releaseObject;
                releaseObject=null;
                putDown();
            }
        }
        if (pettedTamagochi==null) pettingTime = Math.Max(0,pettingTime-dt);
        float treeGrip=0, treeSway=0;
        if (treeReachTime>0 && shakingTree!=null)
        {
            float previous=TreeActionDuration-treeReachTime;
            treeReachTime=Math.Max(0,treeReachTime-dt);
            float elapsed=TreeActionDuration-treeReachTime;
            if (elapsed<.28f)
            {
                var offset=shakingTree.Position-player.Position; offset.Y=0;
                player.MoveAndCollide(offset.Normalized()*Mathf.Clamp(offset.Length()-1.05f,0,2.6f*dt));
            }
            if (previous<.48f && elapsed>=.48f) shakingTree.Shake();
            treeGrip=Mathf.SmoothStep(0,1,Mathf.Clamp((elapsed-.28f)/.20f,0,1))*
                Mathf.SmoothStep(0,1,Mathf.Clamp(treeReachTime/.46f,0,1));
            treeSway=shakingTree.Sway;
            if (treeReachTime<=0) shakingTree=null;
        }
        float reach = pettingTime>0 ? .85f+.15f*Mathf.Sin(time*4) : 0;
        float stroke = Mathf.Sin(time*9);
        petLean=Mathf.MoveToward(petLean,pettingTime>0 && pettedTamagochi!=null ? 1 : 0,dt*5);
        if(pettingTime>0 && pettedTamagochi is {} near)
        {
            var toPet=near.Body.Position-player.Position;toPet.Y=0;
            float step=Mathf.Clamp(toPet.Length()-CloseReach,0,Mathf.Min(dt,.05f)*2.4f);
            if(step>0)player.MoveAndCollide(toPet.Normalized()*step);
        }
        if (offerTime<=0) offerLean=Mathf.MoveToward(offerLean,0,dt*2.8f);
        playerArt.Rotation = new(throwingPose && releasePose>0 ? .30f*bend : 0,0,0);
        avatarWalk?.UpperBody(.52f*reach+.43f*treeGrip+(HandsHoldTamagochi ? .88f : .74f)*crouch+.80f*offerLean,treeGrip*treeSway*.10f);
        if (picking || releasePose>0) playerArt.Position=new(0,-BodyDrop(HandsHoldTamagochi ? .54f : .51f)*Mathf.Max(offerLean,crouch),0);
        else if(petLean>0 && offerLean<=0)playerArt.Position=new(0,-BodyDrop(.46f)*petLean,0);
        if (offerLean>0 || crouch>0 || petLean>0) avatarWalk?.Crouch(-playerArt.Position.Y);
        bool shaking=Held(Key.X) && heldTamagochi is { Hatched:false };
        float shake=shaking ? Mathf.Sin(time*38)*.73f : 0;
        avatarWalk?.Arms(handsFull && offerTime<=0 && eatTime<=0 && thinkTime<=0,
            Math.Max(reach,offerTime>0 ? .92f : machineLoad>.36f ? 1 : 0),stroke,shake,throwingPose ? Mathf.Sin(Mathf.Pi*releasePose/SetDownDuration) : 0,
            picking ? Mathf.SmoothStep(0,.38f,t) : 1);
        var acrossHands=Vector3.Right.Rotated(Vector3.Up,player.Rotation.Y);
        if((deskHandoff ?? doctorPatient) is {Phase:HandoffPhase.ToStaff} transfer)
        {
            float progress=transfer.Time/TamagochiHandoff.TransferSeconds;
            avatarWalk?.ReachWithHands(transfer.Layer.Body.Position+Vector3.Up*.17f,acrossHands,
                1-Mathf.SmoothStep(.12f,.63f,progress),.14f);
        }
        // The palm strokes the top of the head, from side to side.
        if(petLean>0 && pettedTamagochi is {} stroked)
            avatarWalk?.ReachWithHands(stroked.Body.Position+Vector3.Up*.43f*stroked.Art.Scale.Y+acrossHands*(.03f+.04f*stroke),acrossHands,petLean,0,1);
        if (picking && t<1 && crouch>0)
            avatarWalk?.ReachWithHands(pickupStart+Vector3.Up*(HandsHoldTamagochi ? .26f : .09f),acrossHands,crouch*(1-Mathf.SmoothStep(.42f,.75f,t)),HandsHoldTamagochi ? .16f : .08f);
        if (!throwingPose && releasePose>0 && crouch>0)
        {
            float progress=1-releasePose/SetDownDuration;
            float reachDown=crouch*(1-Mathf.SmoothStep(.5f,.83f,progress));
            avatarWalk?.ReachWithHands(setDownTo+Vector3.Up*.18f,acrossHands,reachDown,.08f);
        }
        if (treeGrip>0 && shakingTree!=null)
        {
            Vector3 front=Vector3.Back.Rotated(Vector3.Up,player.Rotation.Y);
            Vector3 across=Vector3.Right.Rotated(Vector3.Up,player.Rotation.Y);
            avatarWalk?.ReachWithHands(shakingTree.Position-front*.58f+new Vector3(-treeSway*.052f,1.17f,0),
                across,treeGrip,.19f);
        }

        Vector3? attention=null;
        if(pettedTamagochi is {} petTarget && pettingTime>0)
            attention=petTarget.Body.GlobalPosition+Vector3.Up*.43f*petTarget.Art.Scale.Y;
        else if(offeredTamagochi is {} recipient && offerTime>0)
            attention=recipient.Body.GlobalPosition+Vector3.Up*.32f;
        else if(picking && t<.4f)attention=pickupStart+Vector3.Up*.20f;
        else if(handsFull)attention=HandPosition()+Vector3.Up*.12f;
        else if(treeGrip>0 && shakingTree!=null)attention=shakingTree.GlobalPosition+Vector3.Up*1.18f;
        avatarWalk?.UpdateEyes(dt,attention);
        if(offerTime<=0)SwayScarf(dt);
    }
    private void SwayScarf(float dt)=>avatarWalk?.Scarf(dt,new Vector3(.12f,0,-.10f)+MeadowWind.Along*(MeadowWind.At(player.Position)*3.2f));
}
