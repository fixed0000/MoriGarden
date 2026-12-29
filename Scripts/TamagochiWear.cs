using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// Shoes and hats from the Garden Shop: what there is, who likes what, and how it is worn. The bag of the player keeps
// what nobody wears; a Pet wears at most one pair of shoes and one hat, and an egg shell on the head hides the hat.
public sealed record WearItem(string Id,string Title,bool Hat,int Price,SeasonKind Season,string Note);
public static class TamagochiWear
{
    public static readonly IReadOnlyList<WearItem> All=new WearItem[]
    {
        new("Sneakers","Teal Sneakers",false,4,SeasonKind.Spring,"Light shoes for somebody who never stands still."),
        new("RainBoots","Rain Boots",false,4,SeasonKind.Autumn,"Puddles are no longer a reason to go round."),
        new("Sandals","Daisy Sandals",false,3,SeasonKind.Summer,"Air for the toes, a flower for the eyes."),
        new("BunnySlippers","Bunny Slippers",false,5,SeasonKind.Winter,"They look where they are going themselves."),
        new("SnowBoots","Snow Boots",false,5,SeasonKind.Winter,"Fur at the top, warm at the bottom."),
        new("StrawHat","Straw Hat",true,4,SeasonKind.Summer,"A piece of shade to take along."),
        new("Beanie","Bobble Hat",true,4,SeasonKind.Winter,"The bobble does the nodding."),
        new("LeafHat","Lily Leaf",true,3,SeasonKind.Autumn,"Borrowed from the pond. One drop is still on it."),
        new("FlowerCrown","Flower Crown",true,5,SeasonKind.Spring,"Smells of the whole meadow."),
        new("ExplorerHat","Explorer Hat",true,6,SeasonKind.Autumn,"The feather points to where nobody has been yet."),
        new("PartyHat","Party Hat",true,3,SeasonKind.Summer,"Today is certainly somebody's birthday.")
    };
    public const int Limit=WearIds.Limit;
    public static WearItem? Find(string? id)=>id==null ? null : All.FirstOrDefault(i=>i.Id==id);
    public static WearItem? Worn(PetState state,bool hat)=>Find(hat ? state.Hat : state.Shoes);
    public static float Liking(string id,PetState state,WearItem item)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(state.Personality);
        float own=TamagochiCreativeSkills.Individual(id,"wear/"+item.Id)*2-1,season=item.Season==WeatherTaste.For(id,state).LovedSeason ? .30f : 0;
        float fits=item.Id switch{"Sneakers"=>.30f*t.Energetic,"BunnySlippers"=>.25f*t.Naive,"ExplorerHat"=>.35f*t.Curious,"FlowerCrown"=>.30f*t.Kindness,"PartyHat"=>.25f*t.Chatty+.15f*t.Carefree,"Beanie"=>.20f*t.Solitude,_=>0};
        return Math.Clamp(.12f+.55f*own+season+fits,-1,1);
    }
    // Moves the item from the bag of the garden's owner to the Pet; what it wore before goes back into the bag.
    public static bool PutOn(PetState owner,PetState who,WearItem item)
    {
        if(owner.WearCount(item.Id)<=0 || Worn(who,item.Hat)==item || !who.CanAct)return false;
        TakeOff(owner,who,item.Hat);owner.AddWear(item.Id,-1);
        if(item.Hat)who.Hat=item.Id;else who.Shoes=item.Id;return true;
    }
    public static bool TakeOff(PetState owner,PetState who,bool hat)
    {
        if(Worn(who,hat) is not {} item)return false;
        owner.AddWear(item.Id,1);if(hat)who.Hat=null;else who.Shoes=null;return true;
    }

    // ---- On the body. ----
    private const string HatNode="WearHat",ShoeNode="WearShoe";
    internal static void Sync(Node3D art,PetState state,bool shellOnHead=false)
    {
        if(ImportedTamagochi.FirstModel)return;
        JewelMedalArt.Sync(art,state);
        if(art.FindChild("HeadPivot",true,false) is Node3D head)
            Hold(head,HatNode,shellOnHead || !state.CanAct ? null : Worn(state,true)?.Id,head.GetNodeOrNull<Node3D>("Head_1")?.Transform ?? new(Basis.Identity,Vector3.Down*.235f));
        string? shoes=state.CanAct ? Worn(state,false)?.Id : null;
        foreach(float side in new[]{-1f,1f})
            if(art.FindChild(side<0 ? "FootL" : "FootR",true,false) is Node3D foot)Hold(foot,ShoeNode,shoes,new(Basis.FromScale(new(.95f,1,1)),new Vector3(side*.0055f,.004f,0)+(foot.GetNodeOrNull<Node3D>((side<0 ? "FootL" : "FootR")+"Mesh")?.Position ?? Vector3.Zero)),side<0);
    }
    private static void Hold(Node3D joint,string name,string? item,Transform3D pose,bool mirrored=false)
    {
        var worn=joint.GetNodeOrNull<Node3D>(name);
        if(worn!=null && (item==null || worn.GetMeta("wear").AsString()!=item)){joint.RemoveChild(worn);worn.QueueFree();worn=null;}
        if(item==null || worn!=null)return;
        worn=new Node3D{Name=name};worn.SetMeta("wear",item);joint.AddChild(worn);MeadowFindArt.Attach(worn,item,pose,mirrored);
    }
}
