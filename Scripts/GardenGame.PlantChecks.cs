using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool plantCheckRunning;

    private async void RunPlantCheck()
    {
        if(plantCheckRunning)return;
        plantCheckRunning=true;SetPhysicsProcess(false);
        const float tick=1f/60;
        try
        {
            pet.GardenSeconds=75;
            pet.Stars=100;
            pet.GardenTrees=new();
            SwitchZone(GardenZone.Garden,restoring:true);
            var target=new Vector3(12,0,17.3f);
            player.Position=new(12,.002f,21.3f);
            verticalSpeed=0;
            await Frames(5);
            MovePlayer(tick,Vector3.Zero);
            var tree=GardenPlants.Shop.First();
            var flower=GardenPlants.Flowers[0];
            int shopStart=ShopEggs.Length+1+FruitKinds.Special.Length;
            shopColor=shopStart;BuyShopItem();
            shopColor=shopStart+FruitKinds.ShopSeeds.Length;BuyShopItem();
            Words.Speak("ja");
            Check(Words.In("Inspect Plant")=="植物を観察" && Words.In(flower.Title)=="潮鈴草","Japanese plant card and species text resolve");
            Words.Speak("en");
            Check(pet.SeedCount(tree.Id)==1 && pet.SeedCount(flower.Id)==1 && pet.Stars==95,"Both seed shelves debit the listed cost");
            Check(CheckPlantSite(tree,GardenArt.Pond,out _).Length>0 && pet.SeedCount(tree.Id)==1,"Water rejects planting without spending seed");
            var direction=Vector3.Right;
            bool plotFound=false;
            foreach(var candidate in new[]{new Vector3(12,0,17.3f),new Vector3(19,0,18),new Vector3(23,0,18),new Vector3(26,0,19),
                new Vector3(26,0,24),new Vector3(18,0,23),new Vector3(7,0,22),new Vector3(-15,0,20)})
            {
                if(CheckPlantSite(tree,candidate,out var at).Length!=0)continue;
                foreach(var side in new[]{Vector3.Right,Vector3.Left,Vector3.Back,Vector3.Forward})
                {
                    if(CheckPlantSite(flower,at+side*4.9f,out _).Length!=0)continue;
                    target=at;direction=side;plotFound=true;break;
                }
                if(plotFound)break;
            }
            Check(plotFound,"The real garden has room for the adult tree and a separate flower");
            player.Position=target+Vector3.Back*4.0f;
            MovePlayer(tick,Vector3.Zero);
            showBag=true;RefreshBagCatalog();bagSeeds.Select(0);
            camera.LookAtFromPosition(target+new Vector3(0,4,6),target);
            PlantSelectedSeed();
            Check(planting==tree && plantGhost!=null && pet.SeedCount(tree.Id)==1,"Opening a transparent planting preview does not spend seed");
            fpsLabel.Hide();messageTime=0;toastPanel.Hide();toast.Hide();
            if(DisplayServer.GetName()!="headless")GetViewport().WarpMouse(GetViewport().GetVisibleRect().Size*.5f);
            await Frames(3);
            RefreshPlantUi(.2f);
            string site=CheckPlantSite(tree,PlantAim(tree),out Vector3 realSite);
            Check(site.Length==0,$"The adult tree footprint fits on grass at {realSite}: {site}");
            await Shot("plant-preview");
            ConfirmPlacement();
            var planted=pet.GardenTrees!.Single();
            var root=(FruitTree)PlantNode(planted)!;
            Check(pet.SeedCount(tree.Id)==0 && planted.Id.Length>10 && root.Position==realSite,"Only success spends the seed and adds one plant");
            Check(BlocksPlantRoute(new(18,0,12)) && !BlocksPlantRoute(realSite),"The clearance check preserves authored walking routes");
            var near=realSite+direction*4.9f;
            Check(CheckPlantSite(flower,realSite+Vector3.Right*.45f,out _).Length>0,"The adult footprint protects the new tree before it grows");
            Check(CheckPlantSite(flower,near,out var flowerSite).Length==0,"A flower needs a smaller clear patch");
            var bloom=InstallPlant(flower,flowerSite);
            var flowerRoot=(GardenFlower)PlantNode(bloom)!;
            player.Position=realSite+Vector3.Back*2f;
            await Frames(4);
            camera.LookAtFromPosition(realSite+new Vector3(2,1.6f,3.1f),realSite+Vector3.Up*.45f);
            await Shot("seed-and-soil");
            planted.Moisture=.12f;
            OpenPlantCard(planted);WaterInspectedPlant();
            Check(planted.Moisture>.59f,"The plant card Waters the selected tree through the common soil state");
            inspectCamera=true;
            cameraRig.Follow(player.Position,0,true);
            for(int i=0;i<30;i++){cameraRig.Follow(player.Position,tick);RefreshPlantUi(tick);}
            Check(plantCameraBlend>.97f && plantPanel.Visible,"Inspection camera blends to the plant and keeps its card");
            await Shot("inspect-plant");
            ClosePlantUi();

            var before=bloom.Moisture;
            MeadowWeather.Enter(false,true);MeadowWeather.Clear();MeadowWeather.Turn(MeadowWeather.Phase.Rain,160);MeadowWeather.Advance(12);
            flowerRoot.Advance(8,MeadowWeather.Rain,12);
            Check(bloom.Moisture>before && MeadowWeather.Rain>.9f,"The live rain state hydrates flowers through the same growth law");

            void Tend(float seconds)
            {
                root.UpdateFruit(seconds,MeadowWeather.Rain);
                foreach(var slot in root.Slots.Skip(1))slot.UpdateFruit(seconds);
                flowerRoot.Advance(seconds,MeadowWeather.Rain,time);
            }
            Tend(16);
            await Shot("sprout");
            Tend(19);
            camera.LookAtFromPosition(realSite+new Vector3(-3.2f,1.85f,-4.3f),realSite+Vector3.Up*.64f);
            Check(planted.Stage==2 && bloom.Stage>=3,"Young tree and flower bud have distinct phases");
            await Shot("sapling-and-bud");
            Tend(65);
            camera.LookAtFromPosition(realSite+new Vector3(-5.2f,3,-6.2f),realSite+Vector3.Up*1.7f);
            await Shot("young-tree");
            Tend(80);
            camera.LookAtFromPosition(realSite+new Vector3(-8,4,-8),realSite+Vector3.Up*3.1f);
            Check(root.Mature && !root.CanShake && flowerRoot.InBloom,"The adult blooms before ripe fruit, and the flower opens");
            await Shot("adult-and-bloom");
            camera.LookAtFromPosition(flowerRoot.Position+new Vector3(.8f,.8f,1.2f),flowerRoot.Focus);
            await Shot("open-flower");
            friend.Position=flowerRoot.Position+Vector3.Back*1.5f;friend.Rotation=new(0,Mathf.Pi,0);
            var observer=new TamagochiGardenObservation();
            observer.Bind(world,PlantArea,"flower-probe",0);
            observer.Bind(world,PlantArea,"flower-probe",100);
            var curious=new PetState { Energy=90,Fullness=90 };
            Check(observer.TryBegin(friend,friendArt,curious,GardenObservationKind.Flower,1),
                "An open flower enters the existing observation action");
            var walk=new TamagochiMotion();
            for(int i=0;i<900 && observer.Active;i++)observer.Step(friend,friendArt,curious,walk,tick);
            Check(observer.Completed==1,"The pet approaches, sniffs and completes the shared observation");

            Tend(100);
            await Frames(3);
            Check(root.RipeCount>0 && root.CanShake,"Adult fruit ripens on the existing branch slots");
            var profile=TamagochiGroundNavigation.CheckSegment(friend,realSite+new Vector3(-2,0,2),realSite+new Vector3(2,0,2),NavigationContext.Garden);
            Check(profile==GroundRejection.None,"The regular navigation probe crosses beside a mature tree");
            OpenPlantCard(planted);
            camera.LookAtFromPosition(realSite+new Vector3(-5,2.5f,-6),realSite+Vector3.Up*3.0f);
            await Shot("ripe-fruit");
            ClosePlantUi();
            root.Shake();
            for(int i=0;i<335;i++)Tend(tick);
            Check(root.Slots.Any(f=>f.HasFruitOnGround),"Shaking, falling and floor contact use existing fruit mechanics");

            string id=planted.Id;
            Save();
            var loaded=SaveStore.Load(savePath,out var warning);
            Check(loaded.GardenTrees?.Single(t=>t.Id==id) is {Progress:1,Fruits:not null} && warning.Length==0,"The save round-trips growth, identity and harvest data");
            SwitchZone(GardenZone.MarbleIsle);
            Check(!GardenTrees.Any(t=>t.TreeState?.Id==id),"Garden plants stay in their own area");
            await Frames(3);
            player.Position=new(5,0,16);
            MovePlayer(tick,Vector3.Zero);
            pet.SeedBag[flower.Id]=1;
            var islandSite=new Vector3(4,0,16);
            string islandReason=CheckPlantSite(flower,islandSite,out islandSite);
            Check(islandReason.Length==0,"The island accepts a flower on its lawn: "+islandReason);
            var islandFlower=InstallPlant(flower,islandSite);
            SwitchZone(GardenZone.Garden);
            await Frames(3);
            Check(PlantNode(islandFlower)==null && pet.GardenTrees.Contains(islandFlower),
                "The island's plant stays enrolled in its own garden.");

            Check(GardenTrees.Count(t=>t.TreeState?.Id==id)==1 &&
                GardenTrees.First(t=>t.TreeState?.Id==id).Slots.Any(f=>f.HasFruitOnGround),"Returning restores one tree with dropped fruit");
            var returning=pet.GardenTrees.Single(p=>p.Id==id);
            player.Position=new(returning.X,returning.Y,returning.Z+2);
            OpenPlantCard(returning);
            RemoveInspectedPlant();
            Check(pet.GardenTrees.Contains(returning),"The first removal action only asks for confirmation");
            RemoveInspectedPlant();
            Check(!pet.GardenTrees.Contains(returning) && !GardenTrees.Any(t=>t.TreeState?.Id==id),"Confirmed removal clears the scene and the saved record");

            var bridge=new TamagochiEditorBridge(Path.GetDirectoryName(savePath)!);
            var roster=new System.Collections.Generic.Dictionary<string,PetState>{{"main",pet}};
            bridge.Poll(roster,true);
            using(var snapshot=System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(savePath)!,"tamagochi-editor-state.json"))))
            {
                var session=snapshot.RootElement.GetProperty("session").GetString();
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(savePath)!,"tamagochi-editor-request.json"),
                    System.Text.Json.JsonSerializer.Serialize(new { session,id="check-plants",plant=new { id=bloom.Id,growth=.51f,moisture=.25f } }));
            }
            bridge.Poll(roster,true);
            Check(bridge.PlayerChanged && Math.Abs(bloom.Progress-.51f)<.001f && bloom.Moisture==.25f,"Editor applies a validated plant patch to the live record");
            GD.Print("PLANT_GROWTH_OK");
            GetTree().Quit();

            void Check(bool ok,string text)
            {
                if(!ok)throw new InvalidOperationException(text);
                GD.Print("PLANTS: "+text);
            }
            async Task Frames(int count)
            {
                for(int i=0;i<count;i++)await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            async Task Shot(string name)
            {
                if(DisplayServer.GetName()=="headless")return;
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                string folder=Path.Combine(Path.GetDirectoryName(savePath)!,"plant-views");
                Directory.CreateDirectory(folder);
                using var image=GetViewport().GetTexture().GetImage();
                if(image.SavePng(Path.Combine(folder,name+".png"))!=Error.Ok)throw new IOException(name);
            }
        }
        catch(Exception error){GD.PushError("PLANT_GROWTH_FAILED: "+error);GetTree().Quit(1);}
    }
}
