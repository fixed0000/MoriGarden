using System;
using System.Diagnostics;
using System.Linq;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool windfallCheckStarted;

    private async void RunWindfallChecks()
    {
        if(windfallCheckStarted)return;
        windfallCheckStarted=true;
        try
        {
            GD.Seed(71217);
            bool auditTwin=OS.GetCmdlineUserArgs().Contains("--expedition-sim") &&
                OS.GetCmdlineUserArgs().Contains("--expedition-audit-probe") &&
                OS.GetCmdlineUserArgs().Contains("--expedition-audit-twin");
            pet=auditTwin ? AutonomyTwinProbe.Twin("Twin") :
                new PetState { Name="Mori",Run=35,Energy=100,Fullness=100,Bond=90,FavoriteFruit=FruitKinds.NewFavorite(new Random(71217)) };
            if(auditTwin)pet.FavoriteFruit=FruitKinds.Blue;
            for(int i=1;i<=2;i++)pet.GardenEggs.Add(new() { Id=$"meadow-test-{i}",Hatched=true,Color=i==1 ? "Black" : "Yellow",
                Tamagochi=new() { Run=35,Energy=100,Fullness=100,Bond=90,FavoriteFruit=FruitKinds.NewFavorite(new Random(71217+i)) } });
            pet.Expedition.LastTeamIds=ExpeditionRoster.Available(pet).Select(p=>p.Id).ToList();

            void Enter(Vector3 entrance)
            {
                portalCooldown=0;
                travel.Detect(zone,new(999,0,999),pet.Expedition); // away from every gate
                player.Position=entrance;
                CheckPortals();
                if(teamUi.Choosing) teamUi.Confirm();
                // The way on waits for everybody; here the player was put down at the gate, so the team is too.
                if(GatheringTeam){expeditionTeam!.Reposition(player.Position);for(int i=0;i<60*20 && transition<0;i++){expeditionTeam.Step(1f/60,player.Position,camera);AdvanceGathering();}}
                if(transition<0)throw new Exception($"Portal did not activate at {entrance}");
                AdvanceTransition(.36f); AdvanceTransition(.36f);
            }

            SwitchZone(GardenZone.Lobby,restoring:true);
            Enter(ZoneArt.PlazaMeadowGate);
            var team=expeditionTeam!;
            if(travel.ExpeditionArea!=WorldCatalog.Meadow || team.Members.Count!=3)throw new Exception("Meadow entry lost the team");
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            if(OS.GetCmdlineUserArgs().Contains("--player-discovery-invitation-check"))
            {
                CheckPlayerDiscoveryInvitation(team);
                GetTree().Quit();
                return;
            }
            if(OS.GetCmdlineUserArgs().Contains("--expedition-core-input-probe"))
            {
                await MeasureExpeditionInputs(team);
                GetTree().Quit();
                return;
            }
            if(OS.GetCmdlineUserArgs().Contains("--expedition-core-flight-probe"))
            {
                await MeasureExpeditionFlightSurfaces(team);
                GetTree().Quit();
                return;
            }
            if(OS.GetCmdlineUserArgs().Contains("--expedition-audit-live"))
            {
                await MeasureLiveExpedition(team);
                GetTree().Quit();
                return;
            }
            if(OS.GetCmdlineUserArgs().Contains("--expedition-sim"))
            {
                await SimulateExpedition(team);
                GetTree().Quit();
                return;
            }
            await CheckMeadowObstaclesAndIndicators(team);
            team.Discoveries.Enabled=false;
            var nav=team.Navigation;
            if(OS.GetCmdlineUserArgs().Contains("--expedition-routes"))
            {
                await CheckExpeditionRouteRuntime(team);
                GetTree().Quit();
                return;
            }
            if(OS.GetCmdlineUserArgs().Contains("--expedition-water"))
            {
                await CheckExpeditionWater(team);
                GetTree().Quit();
                return;
            }
            var sites=new (string Name,Vector2 Point)[] {
                ("valley",new(0,18)),("forest",new(-62,13)),("plateau",new(-52,-54)),
                ("river-bank",new(28,-47)),("lake-shore",new(72,-42)),("ruins",new(72,49)),
                ("clearing",new(-49,48)),("south-pass",new(17,64))
            };
            if(WindfallMeadow.Bounds.Size!=new Vector2(200,160) || nav.Height(-52,-54)<14 || WindfallMeadow.Water.Depth(new(49,-47))<1.9f)
                throw new Exception("Expected basin, highland or extent is missing");
            var water=WindfallMeadow.Water;
            if(water.LevelAt(new(49,-47))-water.LevelAt(new(42,46))<.9f)
                throw new Exception("The lake and downstream river must have different surface elevations");
            var waterMesh=world.GetNode<MeshInstance3D>(water.Id).Mesh.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            if(waterMesh.Any(p=>water.Bed(p.X,p.Z)>p.Y+.002f || Mathf.Abs(p.Y-water.LevelAt(new(p.X,p.Z)))>.001f))
                throw new Exception("The river mesh does not match the terrain and local water level");
            if(world.GetChildren().OfType<DiscoveryInterest>().Count(d=>d.Definition.Id.StartsWith("windfall/",StringComparison.Ordinal))!=7)
                throw new Exception("A legacy discovery was lost");
            var batches=world.GetChildren().OfType<MultiMeshInstance3D>().ToArray();
            foreach(string feature in new[]{"MeadowHollow","MeadowStump","MeadowShelterWood","MeadowBranchFruit",
                "MeadowScenicStone","MeadowDetailRushes","MeadowDetailFungi","MeadowDetailLeaves","MeadowDetailFlowers"})
                if(!batches.Any(b=>b.Name.ToString().StartsWith(feature,StringComparison.Ordinal)))
                    throw new Exception($"Missing natural scenery: {feature}");
            foreach(var batch in batches.Where(b=>b.Name.ToString().StartsWith("MeadowDetail",StringComparison.Ordinal)))
                if(batch.CastShadow!=GeometryInstance3D.ShadowCastingSetting.Off || batch.VisibilityRangeEnd!=278 ||
                    batch.GetChildCount()!=0)
                    throw new Exception("Small decorative vegetation exceeded its rendering or physics budget");
            const float dt=1f/60;
            foreach(var (name,point) in sites)
            {
                var target=nav.Nearest(new(point.X,0,point.Y));
                var path=nav.Path(player.Position,target);
                if(FlatDistance(target,new(point.X,0,point.Y))>3 || path.Length<2 || path.Any(p=>!nav.Safe(p)))
                    throw new Exception($"Missing safe route to {name}: {target}, {path.Length} waypoints, unsafe {string.Join(" ",path.Where(p=>!nav.Safe(p)))}");
                foreach(var waypoint in path)
                {
                    for(int n=0;n<140 && FlatDistance(player.Position,waypoint)>.38f;n++)
                    {
                        var direction=waypoint-player.Position; direction.Y=0;
                        MovePlayer(dt,direction.Normalized());
                        if(n%3==0) team.Step(3*dt,player.Position,camera);
                    }
                    if(FlatDistance(player.Position,waypoint)>1 || WindfallMeadow.Water.Contains(player.Position))
                        throw new Exception($"Player traversal blocked on route to {name}: {player.Position} → {waypoint}");
                    for(int n=0;n<360 && team.Members.Any(m=>FlatDistance(m.Body.Position,player.Position)>7);n++) team.Step(dt,player.Position,camera);
                }
                team.Command("Follow",player.Position);
                // At Run 35, a lake detour can add more than 30 seconds of physical travel.
                for(int n=0;n<5400 && team.Members.Any(m=>FlatDistance(m.Body.Position,player.Position)>7);n++) team.Step(dt,player.Position,camera);
                if(team.Members.Any(m=>FlatDistance(m.Body.Position,player.Position)>9 || WindfallMeadow.Water.Contains(m.Body.Position) ||
                    m.Recoveries!=0 || Mathf.Abs(m.Body.Position.Y-nav.Height(m.Body.Position.X,m.Body.Position.Z))>.65f))
                    throw new Exception($"Party failed to reach {name}: {string.Join(" / ",team.Members.Select(m=>$"{m.Body.Position} {m.RouteDebug} {m.WaterDebug}"))}");
                GD.Print($"MEADOW_ROUTE_OK {name} {path.Length} waypoints, height {target.Y:F2}");
                if(DisplayServer.GetName()!="headless")
                {
                    cameraRig.Distance=8;cameraRig.Pitch=.26f;
                    cameraRig.Yaw=name switch { "plateau"=>Mathf.Pi*.72f,"ruins"=>-Mathf.Pi*.44f,"river-bank"=>-Mathf.Pi*.52f,
                        "lake-shore"=>Mathf.Pi*.42f,_=>player.Rotation.Y+Mathf.Pi };
                    cameraRig.Follow(player.Position,0,true);
                    for(int i=0;i<100;i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    var timer=Stopwatch.StartNew();
                    for(int i=0;i<120;i++) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    GD.Print($"MEADOW_RENDER {name} {120/timer.Elapsed.TotalSeconds:F1} FPS");
                    var output=System.IO.Path.GetDirectoryName(savePath)!;
                    GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(output,$"{name}.png"));
                }
            }

            player.Position=ExpeditionArt.RestorePosition(new(49,-2,-47),player,WorldCatalog.Meadow);
            if(WindfallMeadow.Water.Contains(player.Position) || Mathf.Abs(player.Position.Y-nav.Height(player.Position.X,player.Position.Z))>.04f)
                throw new Exception("An underwater position was restored unsafely");
            paused=true;slotMode=SlotMode.Save;RefreshSaveSlots();saveSlots.Select(18);SaveToSlot();
            paused=false;slotMode=SlotMode.Closed;
            Enter(new(3,0,-21));
            if(travel.ExpeditionArea!=WorldCatalog.Greenhouse || expeditionTeam!.Members.Count!=3)throw new Exception("Greenhouse entry lost the team");
            Enter(new(0,0,21));
            if(travel.ExpeditionArea!=WorldCatalog.Meadow || expeditionTeam!.Members.Count!=3)throw new Exception("Greenhouse return lost the team");
            Enter(new(0,0,27));
            if(zone!=GardenZone.Lobby)throw new Exception("Meadow return did not reach the Plaza");
            paused=true;slotMode=SlotMode.Load;RefreshSaveSlots();saveSlots.Select(18);LoadFromSlot();
            if(travel.ExpeditionArea!=WorldCatalog.Meadow || expeditionTeam!.Members.Count!=3 || WindfallMeadow.Water.Contains(player.Position))
                throw new Exception("Meadow save did not restore safe ground and party");
            GD.Print("WINDFALL_MEADOW_OK: route network, weak party, discovery IDs, portals and save/load");
            GetTree().Quit();
        }
        catch(Exception error)
        {
            GD.PushError("WINDFALL_MEADOW_FAILED: "+error);
            GetTree().Quit(1);
        }
    }
}
