using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The shop's shoes and hats, and the wardrobe beside the bag: whoever stands near (or is carried) tries things on.
public partial class GardenGame
{
    private Control wardrobe=null!;private Label wardrobeFor=null!;private OptionButton wardrobeItems=null!;private Button wearButton=null!,hatOffButton=null!,shoesOffButton=null!;private string wardrobeKey="";
    private TextureRect shopPicture=null!;private SubViewport shopStage=null!;private Label shopNote=null!;private string shopShown="";private Node3D? shopModel;
    private int ShopWearIndex=>ShopSeedIndex-GardenPlants.Shop.Length;
    private WearItem? ShopWear=>ShopWearIndex>=0 && ShopWearIndex<TamagochiWear.All.Count ? TamagochiWear.All[ShopWearIndex] : null;
    // Up and Down in the shop go from one shelf to the next.
    private static int[] ShopShelves
    {
        get
        {
            int fruit=ShopEggs.Length,seeds=fruit+1+FruitKinds.Special.Length,flowers=seeds+FruitKinds.ShopSeeds.Length,wear=seeds+GardenPlants.Shop.Length;
            return new[]{0,GardenEgg.Colors.Length,fruit,seeds,flowers,wear,wear+TamagochiWear.All.TakeWhile(i=>!i.Hat).Count()};
        }
    }
    private static string ShopShelf(int at)=>new[]{"EGGS","SHINY EGGS","FRUIT","SEEDS","FLOWER SEEDS","SHOES","HATS"}[Array.FindLastIndex(ShopShelves,s=>s<=at)];
    private void TurnShelf(int way){var shelves=ShopShelves;int now=Array.FindLastIndex(shelves,s=>s<=shopColor);shopColor=shelves[(now+way+shelves.Length)%shelves.Length];}

    private void BuildWardrobeUi(Control ui)
    {
        shopStage=new SubViewport { Size=new(380,320),OwnWorld3D=true,TransparentBg=true,Msaa3D=Viewport.Msaa.Msaa4X,RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled };shopPanel.AddChild(shopStage);
        shopStage.AddChild(new Camera3D{Name="Eye",Fov=26,Current=true});
        shopStage.AddChild(new DirectionalLight3D{RotationDegrees=new(-48,32,0),LightEnergy=1.05f});
        shopStage.AddChild(new WorldEnvironment{Environment=new(){BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new(0,0,0,0),AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=new("fff6ea"),AmbientLightEnergy=.62f}});
        shopPicture=new TextureRect{ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,Texture=shopStage.GetTexture(),Position=new(690,264),Size=new(178,150),StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=Control.MouseFilterEnum.Ignore};shopPanel.AddChild(shopPicture);
        shopNote=Text(shopPanel,"",13,new(425,425,430,20),new("50685c"));
        wardrobe=new Control{Visible=false,MouseFilter=Control.MouseFilterEnum.Ignore};ui.AddChild(wardrobe);
        Panel(wardrobe,new(500,112,370,232),new("f9f3e5"));Text(wardrobe,"WARDROBE",20,new(519,128,330,30),GardenArt.Ink);
        wardrobeFor=Text(wardrobe,"",14,new(519,160,335,42),GardenArt.Ink);
        wardrobeItems=new OptionButton{Position=new(519,208),Size=new(330,36)};wardrobe.AddChild(wardrobeItems);
        wearButton=new Button{Text="Put on",Position=new(519,250),Size=new(330,36)};wearButton.Pressed+=PutOnSelected;wardrobe.AddChild(wearButton);
        hatOffButton=new Button{Text="Hat off",Position=new(519,292),Size=new(161,36)};hatOffButton.Pressed+=()=>TakeOffWorn(true);wardrobe.AddChild(hatOffButton);
        shoesOffButton=new Button{Text="Shoes off",Position=new(688,292),Size=new(161,36)};shoesOffButton.Pressed+=()=>TakeOffWorn(false);wardrobe.AddChild(shoesOffButton);
    }
    private IEnumerable<(string Id,PetState State,Node3D Body,Node3D Art)> DressablePets()
    {
        if(expeditionTeam!=null){foreach(var m in expeditionTeam.Members)yield return (m.Pet.Id,m.Pet.State,m.Body,m.Art);}
        if(friend.Visible)yield return ("main",pet,friend,friendArt);
        foreach(var egg in GardenResidents)if(egg.Visible && egg.Tamagochi is {} state)yield return (egg.Data.Id,state,egg,egg.Art);
    }
    private (string Id,PetState State,Node3D Body,Node3D Art)? DressedPet()
    {
        (string,PetState,Node3D,Node3D)? best=null;float near=3.2f;
        foreach(var p in DressablePets().Where(p=>p.State.CanAct))
        {float d=heldTamagochi?.Body==p.Body ? 0 : p.Body.GlobalPosition.DistanceTo(player.GlobalPosition);if(d<near){near=d;best=p;}}
        return best;
    }
    private void RefreshShopPicture()
    {
        shopNote.Text=ShopWear?.Note ?? "";shopPicture.Visible=ShopWear!=null;
        string shown=shopOpen ? ShopWear?.Id ?? "" : "";if(shown==shopShown)return;
        shopShown=shown;shopModel?.QueueFree();shopModel=null;shopStage.RenderTargetUpdateMode=shown.Length>0 ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        if(shown.Length==0)return;
        var box=MeadowFindArt.Bounds(shown);var middle=box.GetCenter();shopModel=new Node3D{Name="Shown"};shopStage.AddChild(shopModel);
        bool pair=!ShopWear!.Hat;
        foreach(int side in pair ? new[]{-1,1} : new[]{0})MeadowFindArt.Attach(shopModel,shown,new(Basis.Identity,new Vector3(side*box.Size.X*.56f,0,0)-(side<0 ? middle with{X=-middle.X} : middle)),side<0);
        float size=new Vector3(box.Size.X*(pair ? 2.1f : 1),box.Size.Y,box.Size.Z).Length();
        shopStage.GetNode<Camera3D>("Eye").LookAtFromPosition(new Vector3(.45f,.62f,1).Normalized()*size*1.95f,Vector3.Zero);
    }
    private void RefreshWardrobe(float dt)
    {
        if(shopModel!=null && GodotObject.IsInstanceValid(shopModel))shopModel.RotateY(dt*.7f);
        var who=showBag ? DressedPet() : null;wardrobe.Visible=who!=null && (pet.WearBag.Count>0 || who.Value.State.Hat!=null || who.Value.State.Shoes!=null);
        if(!wardrobe.Visible || who is not {} p)return;
        string key=p.Id+"|"+p.State.Hat+"|"+p.State.Shoes+"|"+string.Join(",",pet.WearBag.Select(w=>w.Key+w.Value));if(key==wardrobeKey)return;
        wardrobeKey=key;string name=p.State.Name;
        wardrobeFor.Text=$"{name}\nHat   {TamagochiWear.Worn(p.State,true)?.Title ?? "none"}      Shoes   {TamagochiWear.Worn(p.State,false)?.Title ?? "none"}";
        int at=Math.Max(0,wardrobeItems.Selected);wardrobeItems.Clear();
        foreach(var item in TamagochiWear.All.Where(i=>pet.WearCount(i.Id)>0)){wardrobeItems.AddItem($"{item.Title}   ×{pet.WearCount(item.Id)}");wardrobeItems.SetItemMetadata(wardrobeItems.ItemCount-1,item.Id);}
        if(wardrobeItems.ItemCount>0)wardrobeItems.Select(Math.Min(at,wardrobeItems.ItemCount-1));
        wearButton.Disabled=wardrobeItems.ItemCount==0;hatOffButton.Disabled=p.State.Hat==null;shoesOffButton.Disabled=p.State.Shoes==null;
    }
    private void PutOnSelected()
    {
        if(DressedPet() is not {} p || wardrobeItems.Selected<0 || TamagochiWear.Find(wardrobeItems.GetSelectedMetadata().AsString()) is not {} item || !TamagochiWear.PutOn(pet,p.State,item))return;
        float liking=TamagochiWear.Liking(p.Id,p.State,item);
        p.State.Mood.React(liking>.15f ? TamagochiEmotion.Happy : liking<-.25f ? TamagochiEmotion.Frustrated : TamagochiEmotion.Curious,Math.Clamp(.25f+.35f*MathF.Abs(liking),0,.7f),10,"wear",30);
        if(liking>.15f)p.State.EnjoyPlay(4+6*liking,"wear");
        ImportedTamagochi.Express(p.Art,this,liking>.4f ? TamagochiExpression.Delighted : liking>.15f ? TamagochiExpression.Happy : liking<-.25f ? TamagochiExpression.Annoyed : TamagochiExpression.Curious,2.4f);
        TamagochiSounds.Play(p.Art,liking>.15f ? "cheer" : liking<-.25f ? "grumble" : "voice");
        p.State.History.Record(liking<-.25f ? TamagochiMemoryKind.Unpleasant : TamagochiMemoryKind.Pleasant,"wear/"+item.Id,travel.AreaId(zone),liking>.15f ? $"Got the {item.Title} and loves it." : liking<-.25f ? $"Had to put on the {item.Title}." : $"Got the {item.Title}.",liking,.45f);
        Notify($"{p.State.Name}: {item.Title} — "+(liking>.4f ? "loves it!" : liking>.15f ? "likes it." : liking<-.25f ? "would rather not." : "looks it over."));
        TamagochiWear.Sync(p.Art,p.State,WornShell(p.Id,true)!=null);Save();
    }
    private void TakeOffWorn(bool hat)
    {if(DressedPet() is not {} p || !TamagochiWear.TakeOff(pet,p.State,hat))return;TamagochiWear.Sync(p.Art,p.State,WornShell(p.Id,true)!=null);Save();}
    private void BuyWear(WearItem item)
    {
        if(pet.WearCount(item.Id)>=TamagochiWear.Limit){Notify("Your bag is full of these.");return;}
        if(pet.Stars<item.Price){Notify($"You need {item.Price} stars for this.");return;}
        pet.Stars-=item.Price;pet.AddWear(item.Id,1);Save();Notify($"{item.Title} added to your bag. B beside a Pet opens the wardrobe.");
    }
}
