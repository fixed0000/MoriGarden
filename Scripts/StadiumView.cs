using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

internal sealed partial class StadiumView
{
    internal Node3D Root {get;}
    private readonly List<(CharacterBody3D Body,ImportedTamagochi Art)> actors=new();
    private readonly int[] impacts=new int[2];
    private Vector3 cameraAt;
    private bool cameraReady,released;
    private readonly SphereShape3D cameraShell=new(){Radius=.13f};
    private float endAge;
    internal float MaxHitGap {get;private set;}
    internal int ContactSamples {get;private set;}
    internal float LastHitGap {get;private set;}=float.NaN;
    internal StadiumView(Node3D world){Root=new Node3D{Name="CompetitionView"};world.AddChild(Root);Root.TreeExiting+=ReleaseResources;}
    internal IReadOnlyList<CharacterBody3D> Bodies=>actors.Select(a=>a.Body).ToArray();
    private void Actor(string id,string color,PetState state)
    {
        var body=new CharacterBody3D{Name="Athlete"+actors.Count,CollisionLayer=0,CollisionMask=1};Root.AddChild(body);
        body.AddChild(new CollisionShape3D{Position=Vector3.Up*.18f,Shape=new SphereShape3D{Radius=.16f}});
        var art=(ImportedTamagochi)GardenEgg.BuildTamagochiArt(body,state,color);ImportedTamagochi.BindPresentation(art,state,false,id);ImportedTamagochi.ApplyDevelopment(art,state);ImportedTamagochi.PrepareSportRig(art);
        var name=new Label3D{Text=state.Name,Position=Vector3.Up*.58f,FontSize=22,PixelSize=.002f,Billboard=BaseMaterial3D.BillboardModeEnum.Enabled,Modulate=new("fff1c7")};body.AddChild(name);actors.Add((body,art));
    }
    internal void BuildRace(TamagochiRace race){Root.Position=new(100,0,0);if(race.Course.Shape!=null)jewel=JewelArt.Build(Root,race.Course);else StadiumArt.Race(Root,race.Course);foreach(var racer in race.Entrants)Actor(racer.Id,racer.Color,racer.Pet);}
    internal void BuildKarate(TamagochiKarate fight){Root.Position=new(-100,0,0);StadiumArt.Karate(Root);Actor(fight.A.Id,fight.A.Color,fight.A.Pet);Actor(fight.B.Id,fight.B.Color,fight.B.Pet);}
    // `free` is a place that is certainly in the open: from there the camera looks for its room.
    private void Camera(Camera3D camera,Vector3 desired,Vector3 focus,float dt,Vector3? free=null)
    {
        var space=Root.GetWorld3D().DirectSpaceState;
        Vector3 Clear(Vector3 at)
        {
            var from=free ?? focus;var motion=at-from;using var query=new PhysicsShapeQueryParameters3D{Shape=cameraShell,CollisionMask=1,Transform=new(Basis.Identity,from),Motion=motion};var safe=space.CastMotion(query);
            return from+motion*Mathf.Max(0,safe[0]-.012f);
        }
        desired=Clear(desired);cameraAt=cameraReady ? cameraAt.Lerp(desired,1-Mathf.Exp(-4*dt)) : desired;cameraAt=Clear(cameraAt);cameraReady=true;camera.GlobalPosition=cameraAt;
        if(cameraAt.DistanceSquaredTo(focus)>.0001f)camera.LookAt(focus);
    }

    internal void Race(TamagochiRace race,string playerId,Camera3D camera,float dt)
    {
        endAge=race.Finished ? endAge+dt : 0;camera.Fov=50;jewel?.Update(race,dt);
        bool ceremony=race.Finished && endAge>.45f;var podium=StadiumRaceArt.V(race.Course.Anchors[^1])+new Vector3(0,0,5);
        for(int i=0;i<actors.Count;i++)
        {
            var racer=race.Entrants[i];var point=racer.Traversal.Position;
            var next=race.Course.Position(Mathf.Min(race.Course.Length,racer.Distance+.15f),(i-(actors.Count-1)*.5f)*RaceCourse.LaneSpacing,racer.Pet);
            var (body,art)=actors[i];body.Position=StadiumRaceArt.V(point);var direction=StadiumRaceArt.V(next-point);
            if(racer.Traversal.Phase is RaceObstaclePhase.Climb or RaceObstaclePhase.Mount){var section=race.Course.Sample(racer.Distance).Section;direction=StadiumRaceArt.V(race.Course.Anchors[section+1]-race.Course.Anchors[section]);}
            if(racer.Traversal.Facing is var turned && turned!=System.Numerics.Vector3.Zero)direction=StadiumRaceArt.V(turned);
            if(new Vector2(direction.X,direction.Z).LengthSquared()>.00001f)body.Rotation=new(0,Mathf.LerpAngle(body.Rotation.Y,Mathf.Atan2(direction.X,direction.Z),1-Mathf.Exp(-8*dt)),0);
            ImportedTamagochi.RacingPose(art,racer,race.Course.TravelSurface(racer.Distance,racer.Pet,racer.Lane),race.Time,dt);
            if(racer.Traversal.Phase==RaceObstaclePhase.Run && racer.Action==RaceAction.Move){var tangent=race.Course.Shape!=null ? direction : StadiumRaceArt.V(race.Course.Tangent(racer.Distance));art.Rotation+=new Vector3(-Mathf.Atan2(tangent.Y,new Vector2(tangent.X,tangent.Z).Length()),0,0);}
            if(racer.Action is RaceAction.Fall or RaceAction.Prone or RaceAction.Rise)ImportedTamagochi.SupportStadiumFloor(art);
            if(ceremony)
            {
                Honour(body,art,racer,podium,dt);
            }
        }
        int selected=race.Entrants.FindIndex(e=>e.Id==playerId);var racerAt=race.Entrants[Math.Max(0,selected)];var at=actors[Math.Max(0,selected)].Body.Position;
        if(ceremony)
        {
            // From the winner's face out to the whole podium, a little from the side.
            float t=Mathf.SmoothStep(.45f,3.6f,endAge),sway=Mathf.Sin(endAge*.22f)*.35f;Festivity(podium,endAge);
            var focus=Root.ToGlobal(podium+new Vector3(-1.0f*t,Mathf.Lerp(1.02f,.66f,t),0));if(endAge<.6f)cameraReady=false;
            Camera(camera,Root.ToGlobal(podium+new Vector3(Mathf.Lerp(.5f,-.95f,t)+sway,Mathf.Lerp(1.25f,1.85f,t),Mathf.Lerp(-1.5f,-4.2f,t))),focus,dt);return;
        }
        if(race.Countdown>0){var start=StadiumRaceArt.V(race.Course.Anchors[0]);Camera(camera,Root.ToGlobal(start+new Vector3(1.8f,1.2f,4.3f)),Root.ToGlobal(start+Vector3.Up*.25f),dt);return;}
        if(race.Course.Shape!=null){Follow(race,racerAt,at,camera,dt);return;}
        var surface=race.Course.Sample(racerAt.Distance).Surface;
        var cameraOffset=surface==RaceSurface.Fly ? new Vector3(4.3f,3.5f,-4.8f) : surface==RaceSurface.Power ? new Vector3(3.5f,2.1f,-3.8f) : new Vector3(2.6f,1.9f,-3.4f);
        if(surface==RaceSurface.Fly)
        {
            // A Tamagochi that dropped short of the far stump is watched from the side and above, so the stump it
            // just left is never between the camera and the athlete; the climb up the far stump keeps the usual view.
            var route=race.Course.Sample(racerAt.Distance);var section=route.Section;float top=Mathf.Max(race.Course.Anchors[section].Y,race.Course.Anchors[section+1].Y);
            if(!TamagochiTraversalProfile.CompletesRaceFlight(racerAt.Pet) && route.Fraction<.78f && at.Y<top-.3f)cameraOffset=new(5.0f,Mathf.Max(2.5f,top+1.6f-at.Y),-1.2f);
        }
        if(race.Time<5){float orbit=Mathf.Clamp((race.Time-3)/2,0,1)*Mathf.Pi;cameraOffset=new(4*Mathf.Sin(orbit),1.9f,4*Mathf.Cos(orbit));}
        var ahead=StadiumRaceArt.V(race.Course.Position(Mathf.Min(race.Course.Length,racerAt.Distance+1.2f),0,racerAt.Pet));
        var look=at.Lerp(ahead,.28f)+Vector3.Up*.3f;
        Camera(camera,Root.ToGlobal(at+cameraOffset),Root.ToGlobal(look),dt);
    }
    internal void Karate(TamagochiKarate fight,string playerId,Camera3D camera,float dt)
    {
        endAge=fight.Finished ? endAge+dt : 0;
        var fighters=new[]{fight.A,fight.B};
        for(int i=0;i<2;i++)
        {
            var f=fighters[i];var other=fighters[1-i];var (body,art)=actors[i];body.Position=StadiumArt.Ring+new Vector3(f.Position.X,.03f,f.Position.Y);body.Rotation=new(0,Mathf.Atan2(f.Facing.X,f.Facing.Y),0);
            var target=Root.ToGlobal(StadiumArt.Ring+new Vector3(other.Position.X,.03f,other.Position.Y));
            if(fight.Finished && endAge>.3f && fight.Winner==f.Id)body.Rotation=new(0,Mathf.LerpAngle(Mathf.Atan2(f.Facing.X,f.Facing.Y),0,Mathf.SmoothStep(.3f,1,endAge)),0);
            body.Position+=Vector3.Up*f.OutsideHeight;
            float gap=ImportedTamagochi.KaratePose(art,f,other,fight.Finished,fight.Winner,fight.Method,endAge);
            if(fight.Finished && fight.Winner==f.Id && endAge>.3f)ImportedTamagochi.Attend(art,this,body.GlobalPosition+Vector3.Back*3+Vector3.Up*.3f,100);
            if(f.Impact!=impacts[i])
            {
                // Distance between the rendered striking tip (paw end or leading point of the foot)
                // and the contact point the rules resolved, on the frame the blow lands.
                if(float.IsFinite(gap)){MaxHitGap=Mathf.Max(MaxHitGap,gap);ContactSamples++;LastHitGap=gap;if(gap>.03f)GD.Print($"SPORTS_CONTACT_GAP: {gap} kind={f.StrikeKind} action={f.Action} age={f.ActionTime} ended={fight.Finished}");}
                impacts[i]=f.Impact;TamagochiSounds.Play(art,"ball");
                var flash=new Node3D{Position=StadiumArt.Ring+new Vector3(f.ImpactPoint.X,.2f,f.ImpactPoint.Y)};Root.AddChild(flash);GardenEgg.ShellBurst(flash,new("fff1bb"),true);
                var fade=flash.CreateTween();fade.TweenInterval(.9);fade.TweenCallback(Callable.From(flash.QueueFree));
            }
        }
        var middle=(actors[0].Body.Position+actors[1].Body.Position)*.5f;float separation=actors[0].Body.Position.DistanceTo(actors[1].Body.Position);
        camera.Fov=48;float distance=2.35f+Mathf.Max(0,separation-.7f)*.80f+(fight.Countdown>0 ? .5f : 0);
        var center=middle.Lerp(StadiumArt.Ring,.18f);
        Camera(camera,Root.ToGlobal(center+new Vector3(.32f,.85f,distance)),Root.ToGlobal(center+Vector3.Up*.30f),dt);
        if(Root.FindChild("RefereeFlagL",true,false) is Node3D left)left.Rotation=new(0,0,fight.Finished && fight.Winner==fight.A.Id ? -.1f : -.65f);
        if(Root.FindChild("RefereeFlagR",true,false) is Node3D right)right.Rotation=new(0,0,fight.Finished && fight.Winner==fight.B.Id ? .1f : .65f);
    }

    internal void Celebrate(){if(actors.Count>0)actors[0].Art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.SetIdea(this,"!",true);}
    private void ReleaseResources(){if(released)return;released=true;cameraShell.Dispose();}
    internal void Dispose(){ReleaseResources();if(GodotObject.IsInstanceValid(Root)){Root.GetParent().RemoveChild(Root);Root.QueueFree();}}
}
