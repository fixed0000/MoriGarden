using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// --wear-check: shoes and hats are bought, put on, seen on the body, kept in the save. --wear-review also takes pictures.
public partial class GardenGame
{
    private bool wearCheckStarted;
    private void RunWearCheck(){if(wearCheckStarted)return;wearCheckStarted=true;CheckWearing();}
    private async void CheckWearing()
    {
        try
        {
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);bool review=OS.GetCmdlineUserArgs().Contains("--wear-review") && DisplayServer.GetName()!="headless";
            int checks=0;void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("WEAR: "+text);}
            async System.Threading.Tasks.Task Frames(int n){for(int i=0;i<n;i++){await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);if(friendArt!=null && world!=null)SyncEggShells();UpdateUi();RefreshWardrobe(1/60f);}}
            pet.GardenEggs.Clear();pet.WearBag.Clear();pet.Hat=pet.Shoes=null;pet.Stars=0;pet.Energy=pet.Fullness=90;
            string[] colours={"Yellow","Pink","Blue"};for(int i=0;i<3;i++)pet.GardenEggs.Add(new(){Id="wear-"+i,Hatched=true,Color=colours[i],Tamagochi=new(){Name=new[]{"Fern","Pip","Reed"}[i],Energy=90,Fullness=90}});
            SwitchZone(GardenZone.Lobby);SwitchZone(GardenZone.Garden);await Frames(3);SetPhysicsProcess(false);
            foreach(var item in TamagochiWear.All)if(!MeadowFindArt.Has(item.Id))throw new Exception("No model for "+item.Id);
            Check(TamagochiWear.All.Count(i=>!i.Hat)==5 && TamagochiWear.All.Count(i=>i.Hat)==6,"Five kinds of shoes and six hats, each with its own model");
            shopColor=ShopShelves[3];Check(ShopWear?.Id=="Sneakers" && ShopShelf(shopColor)=="SHOES" && ShopItemLabel.Contains("4 stars"),"The shop has a shelf with shoes: "+ShopItemLabel);
            BuyShopItem();Check(pet.WearBag.Count==0,"Without stars there are no shoes");
            pet.Stars=200;for(int i=0;i<TamagochiWear.All.Count;i++){shopColor=ShopShelves[3]+i;BuyShopItem();}
            Check(TamagochiWear.All.All(i=>pet.WearCount(i.Id)==1) && pet.Stars==200-TamagochiWear.All.Sum(i=>i.Price),$"All eleven were bought for {TamagochiWear.All.Sum(i=>i.Price)} stars");
            TurnShelf(1);Check(ShopShelf(shopColor)=="EGGS","Up and Down turn to the next shelf");
            var egg=GardenResidents.Single(e=>e.Data.Id=="wear-0");var fern=egg.Tamagochi!;player.Position=egg.Position+Vector3.Back*1.2f;foreach(var other in GardenResidents)if(other!=egg)other.Position+=Vector3.Right*20;friend.Position=new(30,0,10);
            showBag=true;await Frames(2);Check(DressedPet()?.Id=="wear-0" && wardrobe.Visible && wardrobeItems.ItemCount==11,"Beside Fern the bag opens the wardrobe");
            void Choose(string id){for(int i=0;i<wardrobeItems.ItemCount;i++)if(wardrobeItems.GetItemMetadata(i).AsString()==id)wardrobeItems.Select(i);PutOnSelected();}
            Choose("StrawHat");await Frames(3);Node3D? Hat()=>egg.Art.FindChild("WearHat",true,false) as Node3D;
            Check(fern.Hat=="StrawHat" && Hat()!=null && pet.WearCount("StrawHat")==0 && egg.Art.FindChildren("WearShoe*","Node3D",true,false).Count==0,"Fern wears the straw hat, it is no longer in the bag");
            Choose("RainBoots");await Frames(3);Check(fern.Shoes=="RainBoots" && egg.Art.FindChildren("WearShoe*","Node3D",true,false).Count==2,"Boots on both feet, the hat stays on");
            Choose("Beanie");await Frames(3);Check(fern.Hat=="Beanie" && pet.WearCount("StrawHat")==1 && egg.Art.FindChildren("WearHat*","Node3D",true,false).Count==1,"Another hat replaces the first one, which goes back into the bag");
            Check(fern.History.Events.Any(e=>e.Source=="wear/Beanie"),"Fern remembers the present: "+fern.History.Events.Last(e=>e.Source.StartsWith("wear/")).Description);
            Save();var saved=SaveStore.Load(savePath,out _);var again=saved.GardenEggs.Single(e=>e.Id=="wear-0").Tamagochi!;
            Check(again.Hat=="Beanie" && again.Shoes=="RainBoots" && saved.WearCount("StrawHat")==1,"The save keeps what is worn and what is in the bag");
            again.Hat="NoSuchHat";saved.WearBag["NoSuchHat"]=3;saved.Validate();Check(again.Hat==null && !saved.WearBag.ContainsKey("NoSuchHat"),"Things nobody knows are dropped from a save");
            TakeOffWorn(true);await Frames(3);Check(fern.Hat==null && Hat()==null && pet.WearCount("Beanie")==1,"The hat comes off");
            var likings=Enumerable.Range(0,60).SelectMany(i=>TamagochiWear.All.Select(w=>TamagochiWear.Liking("w"+i,new PetState(),w))).ToArray();
            Check(likings.Count(l=>l>.4f)>60 && likings.Count(l=>l<-.25f)>30,$"Tastes differ: of 660 {likings.Count(l=>l>.4f)} are loved, {likings.Count(l=>l<-.25f)} not wanted");
            if(review)
            {
                showBag=false;UpdateUi();foreach(var layer in FindChildren("*","CanvasLayer",true,false).OfType<CanvasLayer>())layer.Visible=false;HideNameTags();
                async System.Threading.Tasks.Task Shot(string file){gardenSky.Advance(60,true);if(FindChildren("*","DirectionalLight3D",true,false).OfType<DirectionalLight3D>().FirstOrDefault() is {} sun)sun.RotationDegrees=new(-32,24,0);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);GetViewport().GetTexture().GetImage().SaveJpg(Path.Combine(directory,file+".jpg"),.93f);}
                SetProcess(false);var spot=new Vector3(0,0,5);egg.Position=spot;egg.Rotation=Vector3.Zero;egg.ResetPhysicsInterpolation();player.Position=spot+new Vector3(9,0,9);camera.Fov=30;
                foreach(var item in TamagochiWear.All)
                {
                    fern.Hat=fern.Shoes=null;if(item.Hat)fern.Hat=item.Id;else fern.Shoes=item.Id;TamagochiWear.Sync(egg.Art,fern);ImportedTamagochi.MovePose(egg.Art,0,false,false,false,false,false,false);
                    foreach(var (side,name) in new[]{(new Vector3(.45f,.34f,1.25f),"a"),(new Vector3(-1.2f,.42f,-.35f),"b")})
                    {camera.GlobalPosition=spot+side*(item.Hat ? 1 : .78f);camera.LookAt(spot+Vector3.Up*(item.Hat ? .32f : .14f));await Shot($"{(item.Hat ? "hat" : "shoe")}-{item.Id}-{name}");}
                }
                fern.Hat="LeafHat";fern.Shoes="Sneakers";TamagochiWear.Sync(egg.Art,fern);
                foreach(var (g,at) in new[]{(TamagochiFindGesture.Twirl,.75f),(TamagochiFindGesture.Sniff,.8f),(TamagochiFindGesture.Cower,1f)})
                {for(float t=0;t<at;t+=1/60f)ImportedTamagochi.FindPose(egg.Art,this,g,t,2.6f);camera.GlobalPosition=spot+new Vector3(.8f,.4f,1.0f);camera.LookAt(spot+Vector3.Up*.24f);await Shot("pose-"+g);}
                ImportedTamagochi.EndFindPose(egg.Art,this);
                foreach(var layer in FindChildren("*","CanvasLayer",true,false).OfType<CanvasLayer>())layer.Visible=true;SetProcess(true);messageTime=0;
                showBag=true;player.Position=spot+Vector3.Back*1.2f;UpdateUi();await Frames(6);await Shot("ui-wardrobe");showBag=false;shopOpen=true;shopColor=ShopShelves[4]+3;UpdateUi();await Frames(8);await Shot("ui-shop-hat");shopColor=ShopShelves[3]+3;UpdateUi();await Frames(8);await Shot("ui-shop-shoes");
            }
            GD.Print($"WEAR_CHECK_OK: {checks} checks");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("WEAR_CHECK_FAILED: "+error);GD.Print("WEAR_CHECK_FAILED: "+error.Message);GetTree().Quit(1);}
    }
}
