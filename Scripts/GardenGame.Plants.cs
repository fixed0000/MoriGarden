using System;
using System.Linq;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private GardenPlantSpecies? planting;
    private Node3D? plantGhost;
    private StandardMaterial3D? ghostPaint;
    private Vector3 plantSite;
    private string plantingReason="";
    private Control plantPanel=null!;
    private Label plantTitle=null!,plantDetails=null!;
    private ProgressBar plantProgress=null!,plantStageProgress=null!,plantMoisture=null!,fruitProgressBar=null!;
    private Button plantConfirm=null!,plantWater=null!,plantLook=null!,plantRemove=null!;
    private GardenTreeState? inspectedPlant;
    private bool inspectCamera,confirmRemoval;
    private float plantCameraBlend,plantProbeDelay;
    private Vector3 plantCameraFocus,plantCameraEye;
    private bool CanCultivate=>zone is GardenZone.Garden or GardenZone.MarbleIsle;
    private string PlantArea=>travel.AreaId(zone);

    private void AddCultivatedPlant(GardenTreeState state)
    {
        var at = new Vector3(state.X,state.Y,state.Z);
        if(state.Species.Flower)world.AddChild(new GardenFlower { State=state,Position=at });
        else world.AddChild(new FruitTree { TreeState=state,FruitKind=state.FruitKind,Position=at });
        gardenNodeIndex=null;
    }

    private void PopulateCultivatedPlants()
    {
        if(!CanCultivate || pet.GardenTrees==null)return;
        foreach(var state in pet.GardenTrees.Where(p=>p.Area==PlantArea && (zone!=GardenZone.Garden || p.Species.Flower)))
            AddCultivatedPlant(state);
    }

    private void BuildPlantUi(Control hud)
    {
        plantPanel=new Control { Visible=false,MouseFilter=Control.MouseFilterEnum.Ignore };
        hud.AddChild(plantPanel);
        Panel(plantPanel,new(34,139,390,398),new("f9f3e5"));
        plantTitle=Text(plantPanel,"",22,new(52,152,354,32),GardenArt.Ink);
        plantDetails=Text(plantPanel,"",14,new(52,194,352,158),GardenArt.Ink);
        ProgressBar Bar(float y,string color)
        {
            var bar=new ProgressBar { Position=new(52,y),Size=new(352,11),MaxValue=1,ShowPercentage=false,MouseFilter=Control.MouseFilterEnum.Ignore };
            StyleBoxFlat Track(Color tint)=>new() { BgColor=tint,CornerRadiusTopLeft=5,CornerRadiusTopRight=5,CornerRadiusBottomLeft=5,CornerRadiusBottomRight=5 };
            bar.AddThemeStyleboxOverride("background",Track(new("e1ddce")));
            bar.AddThemeStyleboxOverride("fill",Track(new(color)));
            plantPanel.AddChild(bar);return bar;
        }
        plantProgress=Bar(350,"547853");plantStageProgress=Bar(369,"8a9c5c");
        plantMoisture=Bar(388,"5d8791");fruitProgressBar=Bar(407,"b78052");
        Button Action(string name,float x,float y,float width,Action action)
        {
            var button=new Button { Text=name,Position=new(x,y),Size=new(width,31) };
            button.Pressed+=action;plantPanel.AddChild(button);return button;
        }
        plantConfirm=Action("Plant here",52,432,352,ConfirmPlacement);
        plantWater=Action("Water plant",52,432,170,WaterInspectedPlant);
        plantLook=Action("Inspect Plant",231,432,173,()=>inspectCamera=!inspectCamera);
        plantRemove=Action("Remove plant",52,468,170,RemoveInspectedPlant);
        Action("Close",231,468,173,ClosePlantUi);
    }

    private void PlantSelectedSeed()
    {
        if(!CanCultivate || !HandsAvailable || bagSeeds.Selected<0)return;
        EnsureGardenTrees();
        int index=bagSeeds.GetSelectedId();
        if(index<0 || index>=GardenPlants.Inventory.Length)return;
        var species=GardenPlants.Inventory[index];
        if(pet.SeedCount(species.Id)==0){Notify("You have none of this seed.");return;}
        ClosePlantUi();
        planting=species;showBag=false;
        plantProbeDelay=0;
        ghostPaint=new StandardMaterial3D { Transparency=BaseMaterial3D.TransparencyEnum.Alpha,ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded };
        plantGhost=new Node3D { Name="PlantPreview" };
        world.AddChild(plantGhost);
        if(species.Flower)
        {
            var preview=new PlantShoot(species);
            plantGhost.AddChild(preview.Root);
            preview.Pose(1,0,0);
            foreach(var child in preview.Root.FindChildren("*","MeshInstance3D",true,false))
            {
                var mesh=(MeshInstance3D)child;
                mesh.MaterialOverride=ghostPaint;
                mesh.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
            }
        }
        else
        {
            void Part(Mesh mesh,Vector3 at,Vector3 size)
            {
                var view=GardenArt.Surface(plantGhost,mesh,at,size,ghostPaint);
                view.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;
            }
            Part(new CylinderMesh { TopRadius=.21f,BottomRadius=.49f,Height=species.Height*.71f,RadialSegments=10 },
                Vector3.Up*(species.Height*.355f),Vector3.One);
            var leaf=new SphereMesh { RadialSegments=10,Rings=6 };
            for(int i=0;i<5;i++)
            {
                float a=i*Mathf.Tau/5;
                Part(leaf,new(Mathf.Cos(a)*species.Radius*.47f,species.Height*(.71f+.07f*(i%3)),Mathf.Sin(a)*species.Radius*.47f),
                    new(species.Radius*.94f,species.Height*.28f,species.Radius*.94f));
            }
        }
        var plantFootprint=new MeshInstance3D { Mesh=new TorusMesh { InnerRadius=species.Radius-.035f,OuterRadius=species.Radius+.035f,Rings=24,RingSegments=8 },
            MaterialOverride=ghostPaint,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off,Position=Vector3.Up*.03f };
        plantGhost.AddChild(plantFootprint);
        RefreshPlantUi(.1f);
    }

    private void ClosePlantUi()
    {
        planting=null;inspectedPlant=null;inspectCamera=false;confirmRemoval=false;
        if(plantGhost!=null && IsInstanceValid(plantGhost))plantGhost.QueueFree();
        plantGhost=null;ghostPaint=null;
        plantPanel?.Hide();
    }

    private void ResetPlantsForTravel()
    {
        ClosePlantUi();
        plantCameraBlend=0;
    }

    private string CheckPlantSite(GardenPlantSpecies species,Vector3 aim,out Vector3 site)
    {
        site=aim;
        if(!CanCultivate || !HandsAvailable || IsPlayerAirborne())return "Stand on dry ground with free hands.";
        if(pet.SeedCount(species.Id)<1)return "You have none of this seed.";
        var garden=pet.GardenTrees!.Where(p=>p.Area==PlantArea);
        if(garden.Count(p=>p.Species.Flower==species.Flower)>=(species.Flower ? GardenPlants.FlowerLimit : GardenPlants.TreeLimit))
            return "This garden has reached its planting limit.";
        bool DryGround(Vector3 at)
        {
            if(zone==GardenZone.Garden)
                return GardenArt.RelocateFromRear(at).IsEqualApprox(at) && Mathf.Abs(at.Y)<.13f &&
                    !GardenArt.IsPondWater(at) && FlatDistance(at,GardenArt.Pond)>GardenArt.PondRadius+.58f;
            float r=new Vector2(at.X,at.Z).Length();
            return r>9.3f && r<MarbleIsle.Edge-.8f && Mathf.Abs(r-MarbleIsle.RingWalk)>1.16f && Mathf.Abs(at.Y)<.13f &&
                Mathf.Abs(at.X)>1.65f && Mathf.Abs(at.Z)>1.65f &&
                Enumerable.Range(0,4).All(quarter=>FlatDistance(at,MarbleIsle.Quarter(quarter))>2.79f);
        }
        Godot.Collections.Dictionary Floor(Vector3 at)
        {
            using var ray=PhysicsRayQueryParameters3D.Create(at+Vector3.Up*.84f,at+Vector3.Down*1.15f,1,new(){player.GetRid()});
            return GetWorld3D().DirectSpaceState.IntersectRay(ray);
        }
        for(int i=-1;i<12;i++)
        {
            float angle=i*Mathf.Tau/12;
            var point=aim+(i<0 ? Vector3.Zero : new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*species.Radius);
            var hit=Floor(point);
            if(hit.Count==0 || ((Vector3)hit["normal"]).Y<.91f)return "Find a clear patch of soil.";
            var top=(Vector3)hit["position"];
            if(i<0)site=top;
            if(!DryGround(top) || Mathf.Abs(site.Y-top.Y)>.19f)return "Keep the whole plant on dry soil.";
            if(zone==GardenZone.Garden && (hit["collider"].AsGodotObject() is not Node3D floor || !floor.HasMeta("plant_soil")))
                return "Find a clear patch of soil.";
            if(WorldCatalog.Default.Exits(PlantArea,pet.Expedition).Any(route=>FlatDistance(top,WorldTravel.Point(route.Entrance))<route.Radius+1.6f))
                return "Keep paths and entrances clear.";
        }
        Vector3 center=site;
        if(garden.Any(p=>FlatDistance(center,new(p.X,p.Y,p.Z))<p.Species.Radius+species.Radius) ||
            GardenTrees.Any(tree=>tree.TreeState==null && !tree.IsFeeder && FlatDistance(center,tree.Position)<species.Radius+3.85f*tree.Dwarf))
            return "Leave room for nearby plants.";
        if(BlocksPlantRoute(center))return "Keep paths and entrances clear.";
        if(zone==GardenZone.Garden && (FlatDistance(center,kitchen)<species.Radius+1.3f || FlatDistance(center,bed)<species.Radius+1.55f ||
            FlatDistance(center,ZoneArt.GardenLobbyGate)<species.Radius+3.3f))
            return "Keep paths and entrances clear.";
        if(GardenToys.Any(toy=>FlatDistance(center,toy.Position)<species.Radius+.55f) ||
            FruitSlots().Any(f=>f.HasFruitOnGround && FlatDistance(center,f.FruitPosition)<species.Radius+.22f))
            return "Move away from garden objects.";
        using var footprint=new PhysicsShapeQueryParameters3D { Shape=new CylinderShape3D { Radius=species.Radius,Height=species.Height },
            Transform=new(Basis.Identity,center+Vector3.Up*(species.Height*.5f+.16f)),CollisionMask=1,Exclude=new(){player.GetRid()} };
        return GetWorld3D().DirectSpaceState.IntersectShape(footprint,1).Count==0 ? "" : "Move away from garden objects.";
    }

    private bool BlocksPlantRoute(Vector3 at)
    {
        var center=new Vector2(at.X,at.Z);
        foreach(var route in LeisureDestinationCatalog.All.Where(d=>d.Type==LeisureDestinationType.Route &&
            d.Id.StartsWith(PlantArea+"/",StringComparison.Ordinal)))
            for(int i=1;i<route.Points.Count;i++)
            {
                var a=new Vector2(route.Points[i-1].X,route.Points[i-1].Z);
                var b=new Vector2(route.Points[i].X,route.Points[i].Z);
                var segment=Geometry2D.GetClosestPointToSegment(center,a,b);
                if(center.DistanceTo(segment)<1.1f)return true;
            }
        return false;
    }

    private Vector3 PlantAim(GardenPlantSpecies species)
    {
        var from=camera.GlobalPosition;
        var look=camera.ProjectRayNormal(GetViewport().GetMousePosition());
        if(DisplayServer.GetName()=="headless" || !GetViewport().GetVisibleRect().HasPoint(GetViewport().GetMousePosition()))look=-camera.GlobalBasis.Z;
        using var ray=PhysicsRayQueryParameters3D.Create(from,from+look*22,1,new(){player.GetRid()});
        var hit=GetWorld3D().DirectSpaceState.IntersectRay(ray);
        if(hit.Count!=0 && hit["position"].AsVector3() is var aim && FlatDistance(aim,player.Position) is >.65f and <7.5f)
            return aim;
        return player.Position+player.Basis.Z*(species.Radius+1.12f);
    }

    private void ConfirmPlacement()
    {
        if(planting is not {} species)return;
        var reason=CheckPlantSite(species,PlantAim(species),out var site);
        if(reason.Length>0){Notify(reason);return;}
        InstallPlant(species,site);
        ClosePlantUi();
        Save();
        Notify("Seed planted.");
    }

    private GardenTreeState InstallPlant(GardenPlantSpecies species,Vector3 at)
    {
        var state=new GardenTreeState { Id=Guid.NewGuid().ToString("N"),FruitKind=species.Id,Area=PlantArea,X=at.X,Y=at.Y,Z=at.Z,GrowthSeconds=0,PlayerPlanted=true };
        AddCultivatedPlant(state);
        pet.GardenTrees!.Add(state);
        pet.SeedBag[species.Id]--;
        bagCatalogKey="";
        return state;
    }

    private Node3D? PlantNode(GardenTreeState state)=>state.Species.Flower
        ? GardenFlowers.FirstOrDefault(flower=>flower.State==state)
        : GardenTrees.FirstOrDefault(tree=>tree.TreeState==state);

    private GardenTreeState? PlantInReach()
    {
        if(!CanCultivate || !HandsAvailable || plantCameraBlend>0 || PhotoActive || CampBusy)return null;
        return pet.GardenTrees?.Where(p=>p.Area==PlantArea)
            .Where(p=>FlatDistance(player.Position,new(p.X,p.Y,p.Z))<3.1f && Mathf.Abs(player.Position.Y-p.Y)<1)
            .OrderBy(p=>FlatDistance(player.Position,new(p.X,p.Y,p.Z))).FirstOrDefault();
    }

    private void OpenPlantCard(GardenTreeState plant)
    {
        ClosePlantUi();
        inspectedPlant=plant;RefreshPlantUi(0);
    }

    private bool PlantKey(Key key)
    {
        if(planting!=null)
        {
            if(key==Key.Escape)ClosePlantUi();
            else if(key is Key.Enter or Key.E)ConfirmPlacement();
            else return false;
            return true;
        }
        if(inspectedPlant!=null)
        {
            if(key is Key.Escape or Key.Z)ClosePlantUi();
            else return key is Key.E or Key.Space;
            return true;
        }
        if(key!=Key.Z || titleOpen || showBag || StadiumBlocking || ShowingScene || PhotoActive || CampBusy || AcademyUiBlocking || PlantInReach() is not {} plant)return false;
        OpenPlantCard(plant);
        return true;
    }

    private void WaterInspectedPlant()
    {
        if(inspectedPlant is not {} target || PlantNode(target)==null || !HandsAvailable)return;
        if(FlatDistance(player.Position,new(target.X,target.Y,target.Z))>=3.4f)return;
        if(CanInGarden is {} can && !can.FreeToWater){Notify("The watering can is in use.");return;}
        GardenPlants.Water(target);
        Save();
        Notify("Plant watered.");
    }

    private void RemoveTree(FruitTree tree)=>RemovePlantView(tree);
    private void RemovePlantView(Node3D plant)
    {
        world.RemoveChild(plant);
        plant.QueueFree();
        gardenNodeIndex=null;
    }

    private void RemoveInspectedPlant()
    {
        if(inspectedPlant is not {} target || PlantNode(target) is not {} node)return;
        if(!HandsAvailable || FlatDistance(player.Position,node.Position)>=3.4f)return;
        if(node is FruitTree tree && (tree.HasActiveFruit || tree.Slots.Any(f=>heldFruit==f))){Notify("Wait until this tree's fruit is no longer being used.");return;}
        if(!confirmRemoval){confirmRemoval=true;RefreshPlantUi(0);return;}
        pet.GardenTrees!.Remove(target);
        RemovePlantView(node);
        ClosePlantUi();
        Save();
        Notify("Plant removed.");
    }

    private void RefreshPlantUi(float dt)
    {
        if(planting==null && inspectedPlant==null && plantCameraBlend<=0)return;
        if(planting is {} seed)
        {
            plantPanel.Show();plantConfirm.Show();plantLook.Hide();plantWater.Hide();plantRemove.Hide();
            plantProgress.Hide();plantStageProgress.Hide();plantMoisture.Hide();fruitProgressBar.Hide();
            plantTitle.Text=Words.In(seed.Title);
            if((plantProbeDelay-=dt)<=0)
            {
                plantProbeDelay=.10f;
                plantingReason=CheckPlantSite(seed,PlantAim(seed),out plantSite);
                plantGhost!.Position=plantSite;
                ghostPaint!.AlbedoColor=plantingReason.Length==0 ? new(.37f,.83f,.56f,.42f) : new(.94f,.35f,.25f,.45f);
            }
            plantConfirm.Disabled=plantingReason.Length>0;
            plantDetails.Text=Words.In("Point at the soil. Enter plants the seed. Esc cancels.")+"\n\n"+
                Words.In(plantingReason.Length==0 ? "Ready to plant" : plantingReason);
        }
        else if(inspectedPlant is {} state)
        {
            var node=PlantNode(state);
            if(node==null || FlatDistance(player.Position,node.Position)>4 && !inspectCamera){ClosePlantUi();return;}
            var kind=state.Species;int stage=state.Stage;
            float next=stage<4 ? kind.Start(stage+1) : 1, start=kind.Start(stage);
            float stageProgress=next>start ? (state.Progress-start)/(next-start) : 1;
            float eta=(next-state.Progress)*kind.Growth/GardenPlants.Rate(state);
            var tree=node as FruitTree;
            string phase=tree?.HasBlossoms==true ? "Blossoming" : Words.In(kind.StageName(stage));
            if(tree is {Mature:true,RipeCount:0} && !tree.HasBlossoms)phase=Words.In("Fruit ripening");
            plantPanel.Show();plantConfirm.Hide();plantWater.Show();plantLook.Show();plantRemove.Show();
            plantRemove.Text=confirmRemoval ? "Confirm removal" : "Remove plant";
            plantTitle.Text=Words.In(kind.Title)+"  ·  "+Words.In(kind.Flower ? "Flower" : "Fruit tree");
            plantDetails.Text=Words.In(phase)+"\n"+
                $"{Words.In("Growth")} {state.Progress:P0}    {Words.In("Next stage")} {stageProgress:P0}\n"+
                $"{Words.In("Soil moisture")} {state.Moisture:P0}    {Words.In(state.Moisture<.3f ? "Dry soil" : "Healthy")}\n"+
                $"{Words.In("Estimated game seconds")}  {Mathf.CeilToInt(eta)}\n"+
                (tree==null ? "" : $"{Words.In("Fruit ripening")} {tree.FruitProgress:P0}    {Words.In("Ripe fruit")} {tree.RipeCount}");
            plantProgress.Show();plantProgress.Value=state.Progress;
            plantStageProgress.Show();plantStageProgress.Value=stageProgress;
            plantMoisture.Show();plantMoisture.Value=state.Moisture;
            fruitProgressBar.Visible=tree!=null;fruitProgressBar.Value=tree?.FruitProgress ?? 0;
            if(inspectCamera)
            {
                float height=tree==null ? kind.Height*Mathf.Max(.14f,state.Progress) : kind.Height*Mathf.Max(.06f,Mathf.SmoothStep(.14f,.95f,state.Progress));
                plantCameraFocus=node.GlobalPosition+Vector3.Up*(height*.53f+.07f);
                var away=(player.GlobalPosition-node.GlobalPosition) with {Y=0};
                if(away.LengthSquared()<.01f)away=Vector3.Back;
                plantCameraEye=plantCameraFocus+away.Normalized()*Mathf.Max(1.1f,height*1.34f)+Vector3.Up*Mathf.Max(.30f,height*.42f);
            }
        }
        plantCameraBlend=Mathf.MoveToward(plantCameraBlend,inspectCamera ? 1 : 0,Math.Min(dt,.08f)*2.5f);
        if(plantCameraBlend<=0)return;
        var eye=camera.GlobalPosition.Lerp(plantCameraEye,Mathf.SmoothStep(0,1,plantCameraBlend));
        var focus=(camera.GlobalPosition-camera.GlobalBasis.Z*cameraRig.Distance).Lerp(plantCameraFocus,plantCameraBlend);
        using var sweep=new PhysicsShapeQueryParameters3D { Shape=new SphereShape3D { Radius=.13f },Transform=new(Basis.Identity,focus),
            CollisionMask=1,Exclude=new(){player.GetRid()},Motion=eye-focus };
        float clear=GetWorld3D().DirectSpaceState.CastMotion(sweep)[0];
        camera.LookAtFromPosition(focus+(eye-focus)*Mathf.Max(.06f,clear-.02f),focus);
    }
}
