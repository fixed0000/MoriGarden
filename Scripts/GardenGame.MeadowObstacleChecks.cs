using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private async Task CheckMeadowObstaclesAndIndicators(ExpeditionTeam team)
    {
        var sites=world.GetChildren().OfType<MeadowObstacleSite>().Select(x=>x.Data).ToArray();
        if(sites.Length!=7 || sites.Select(x=>x.Id).Distinct().Count()!=sites.Length ||
           team.Discoveries.Perception.Interests.Any(x=>x.Definition.Id.Contains("/obstacle/",StringComparison.Ordinal)))
            throw new Exception("Prepared obstacles must have unique IDs and stay out of playable discoveries");
        var nav=team.Navigation;
        var space=world.GetWorld3D().DirectSpaceState;
        float Surface(Vector3 at)
        {
            using var ray=PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.5f,at-Vector3.Up*12,1);
            var hit=space.IntersectRay(ray);
            return hit.Count==0 ? float.NegativeInfinity : hit["position"].AsVector3().Y;
        }
        foreach(var site in sites)
        {
            if(site.Approaches.Length!=2 || site.Recovery.Length!=2 || site.LargestGap>MeadowObstacles.Gap+.001f ||
               site.Recovery.Any(p=>WindfallMeadow.Water.Depth(new(p.X,p.Z))>.02f) ||
               site.Takeoffs.Any(p=>!p.IsFinite()) || site.Landings.Any(p=>!p.IsFinite()))
                throw new Exception($"Unsafe geometry or incomplete recovery data: {site.Id} ({site.LargestGap:F2} m)");
            if(nav.Path(site.Bypass[0],site.Bypass[^1]).Length<2 || site.Bypass.Any(p=>WindfallMeadow.Water.Depth(new(p.X,p.Z))>.014f))
                throw new Exception("No dry bypass for "+site.Id);
            if(site.Kind!=MeadowObstacleKind.FallenTree)
                foreach(var point in site.Stages.Where(p=>p.Y-nav.Height(p.X,p.Z)>.1f))
                    if(Mathf.Abs(Surface(point)-point.Y)>.025f)
                        throw new Exception($"Missing landing surface at {point} in {site.Id}, got {Surface(point)}");
        }
        var bridge=sites.Single(s=>s.Kind==MeadowObstacleKind.BrokenBridge);
        var gap=bridge.Takeoffs[0].Lerp(bridge.Takeoffs[1],.5f);
        if(Surface(gap)>gap.Y-.35f || WindfallMeadow.Water.Depth(new(gap.X,gap.Z))<.25f)
            throw new Exception("Bridge gap is not open above the river");

        // Check actual geometry with the same body shape used by expedition
        // companions. This does not activate the prepared bridge as an AI trial.
        var jumper=new CharacterBody3D {Position=bridge.Takeoffs[0]+Vector3.Up*.012f,
            CollisionLayer=0,CollisionMask=1};
        jumper.AddChild(new CollisionShape3D {Position=new(0,.18f,0),Shape=new SphereShape3D {Radius=.17f}});
        world.AddChild(jumper);
        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        try
        {
            const float dt=1f/60;
            var novice=new PetState();
            novice.EnsureStatistics();
            var profile=TamagochiTraversalProfile.WaterJump(novice);
            if(!TamagochiMotion.TryJumpLanding(jumper,profile,Vector3.Right,dt,out var landing) ||
                landing.X<bridge.Landings[0].X-.05f || Mathf.Abs(landing.Y-gap.Y)>.04f)
                throw new Exception($"Bridge gap does not have a reachable predicted landing: {landing}");
            var motion=new TamagochiMotion {GardenPond=false};
            if(!motion.LaunchWaterJump(jumper,Vector3.Right,novice,false))
                throw new Exception("Bridge lip does not support the launch");
            for(int step=0;step<180 && motion.Airborne;step++)
                motion.Step(jumper,Vector3.Right*2,novice,false,false,dt,false,out _);
            if(motion.Airborne || jumper.Position.X<landing.X-.05f || Mathf.Abs(jumper.Position.Y-landing.Y)>.04f)
                throw new Exception($"Bridge jump did not land on the predicted deck: {jumper.Position}");
            GD.Print("MEADOW_BRIDGE_JUMP_OK");
        }
        finally { jumper.Free(); }

        var savedPosition=player.Position;
        var savedYaw=cameraRig.Yaw;
        team.Discoveries.AutoScan=false;team.Plays=false;
        var directory=Path.GetDirectoryName(savePath)!;
        async Task Capture(string name)
        {
            if(DisplayServer.GetName()=="headless")return;
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,name+".png"));
        }
        void Look(Vector3 at,Vector3 heading)
        {
            player.Position=at+Vector3.Up*.025f;
            player.ResetPhysicsInterpolation();
            cameraRig.Yaw=Mathf.Atan2(-heading.X,-heading.Z);
            cameraRig.Follow(player.Position,0,true);
        }
        var discovery=team.Discoveries.Perception.Interests.Single(i=>i.Definition.Id=="windfall/bellflowers");
        var look=discovery.GlobalPosition+new Vector3(1.3f,0,2.7f);
        look.Y=nav.Height(look.X,look.Z);
        Look(look,Vector3.Forward);
        var marker=world.GetNode<Label3D>("DiscoveryIndicator");
        team.Discoveries.UpdateIndicator(.2f,player.Position,camera,true);
        if(!marker.Visible || marker.GlobalPosition.DistanceTo(discovery.LookPoint)>.8f)
            throw new Exception("An available original discovery has no visible nearby indicator");
        await Capture("discovery-indicator");
        var toggle=settingsPage.GetChildren().OfType<CheckButton>().Single(x=>x.Text=="Exploration indicators");
        toggle.ButtonPressed=false;
        using(var preferences=new ConfigFile())
        {
            if(discoveryIndicatorsEnabled || preferences.Load(Path.Combine(directory,"display-settings.cfg"))!=Error.Ok ||
               preferences.GetValue("exploration","discovery_indicators",true).AsBool())
                throw new Exception("The settings toggle did not persist the indicator preference");
        }
        toggle.ButtonPressed=true;
        discovery.Available=false;
        team.Discoveries.UpdateIndicator(.2f,player.Position,camera,true);
        if(marker.Visible)throw new Exception("An unavailable discovery stayed marked");
        discovery.Available=true;
        team.Discoveries.UpdateIndicator(.2f,player.Position,camera,false);
        if(marker.Visible)throw new Exception("Disabling indicators did not hide the marker");

        foreach(var crossing in sites.Where(s=>s.Kind is MeadowObstacleKind.BrokenBridge or MeadowObstacleKind.SteppingStones))
        {
            Look(crossing.Approaches[0],Vector3.Right);
            team.Discoveries.UpdateIndicator(.2f,player.Position,camera,true);
            if(marker.Visible)throw new Exception("Prepared crossing was shown as available");
            await Capture(crossing.Kind.ToString());
            foreach(var exit in crossing.Recovery)
            {
                float x=(crossing.Recovery[0].X+crossing.Recovery[1].X)*.5f;
                var start=new Vector3(x,nav.Height(x,exit.Z)+.03f,exit.Z);
                player.Position=start;
                verticalSpeed=0;
                for(int i=0;i<720 && FlatDistance(player.Position,exit)>.45f;i++)
                {
                    var dir=exit-player.Position; dir.Y=0;
                    MovePlayer(1f/60,dir.Normalized());
                }
                if(WindfallMeadow.Water.Contains(player.Position) || FlatDistance(player.Position,exit)>.75f)
                    throw new Exception($"Water recovery blocked: {crossing.Id} {start} → {exit}, reached {player.Position}");
            }
        }
        foreach(var kind in new[]{MeadowObstacleKind.FallenTree,MeadowObstacleKind.ClimbableRock})
        {
            var site=sites.First(s=>s.Kind==kind);
            Look(site.Approaches[0],site.Approaches[1]-site.Approaches[0]);
            await Capture(kind.ToString());
        }
        player.Position=savedPosition;
        verticalSpeed=0;
        player.ResetPhysicsInterpolation();
        cameraRig.Yaw=savedYaw;
        cameraRig.Follow(savedPosition,0,true);
        team.Reposition(savedPosition);
        GD.Print("MEADOW_OBSTACLES_OK: seven stable sites, dry bypasses, landings, exits from water and indicator gates");
    }
}
