using System;
using Godot;

namespace Mori;

internal partial class VillageCaretaker : Node3D
{
    private Node3D upperBody = null!;
    private float elapsed;
    private int conversation;
    private GardenEgg[] residents=Array.Empty<GardenEgg>();
    private float lookIn, visitAttention, aim;

    // While something is being built the person does the heavy part of it beside the site.
    internal VillageProject? Site { get;private set; }
    private float stroke;
    internal void WorkAt(VillageProject? site)
    {
        Site=site;if(site==null){Position=VillagePlan.Keeper;return;}
        var at=VillageWorks.At(site);Position=VillagePlan.On(at.X-.9f,at.Z+.5f);aim=Mathf.Atan2(site.X-Position.X,site.Z-Position.Z);
    }
    internal void Watch(GardenEgg[] locals) => residents=locals;

    public override void _Ready()
    {
        var coat=new Color("6d7870"); var apron=new Color("a58359"); var trousers=new Color("443e3c");
        var skin=new Color("bc8f70"); var hat=new Color("cab184"); var hair=new Color("6c6c63");
        var boots=new Color("51473a");
        aim=Rotation.Y;
        upperBody=new Node3D { Position=Vector3.Up*.83f };
        AddChild(upperBody);
        AvatarArt.Profile(upperBody,Vector3.Zero,coat,(0,.19f,.13f),(.38f,.22f,.14f),(.60f,.23f,.13f),(.72f,.13f,.10f));
        AvatarArt.Profile(upperBody,new(0,0,.11f),apron,(.02f,.17f,.046f),(.37f,.17f,.061f),(.63f,.10f,.058f));
        AvatarArt.Profile(upperBody,new(0,0,.022f),skin,(.69f,.079f,.079f),(.83f,.135f,.123f),(1.04f,.145f,.139f),(1.11f,.11f,.105f));
        AvatarArt.Profile(upperBody,new(0,0,-.041f),hair,(.83f,.112f,.098f),(.97f,.148f,.133f),(1.10f,.138f,.123f));
        GardenArt.Cylinder(upperBody,new(0,1.082f,.012f),.234f,.035f,hat.Darkened(.13f));
        GardenArt.Cylinder(upperBody,new(0,1.124f,.01f),.149f,.093f,hat);
        for(int side=-1;side<=1;side+=2)
        {
            var arm = new Node3D { Position=new(.22f*side,.59f,0), Rotation=new(-.1f,0,side*.13f) };
            upperBody.AddChild(arm);
            AvatarArt.Profile(arm,Vector3.Zero,coat,(-.44f,.053f,.062f),(-.19f,.065f,.075f),(.037f,.074f,.082f));
            AvatarArt.Profile(arm,new(0,0,.025f),skin,(-.52f,.041f,.047f),(-.432f,.055f,.058f));
            float x=side*.10f;
            AvatarArt.Profile(this,new(x,0,0),trousers,(.09f,.072f,.075f),(.47f,.091f,.088f),(.87f,.102f,.105f));
            AvatarArt.Profile(this,new(x,0,.061f),boots,(.012f,.085f,.135f),(.114f,.087f,.133f),(.211f,.068f,.08f));
            GardenArt.Shape(upperBody,new SphereMesh(),new(side*.056f,.989f,.146f),new(.021f,.026f,.012f),new("443d36"));
        }
        AvatarArt.Patch(upperBody,new("786151"),new(-.028f,.875f,.144f),new(.028f,.875f,.144f),new(0,.865f,.146f));
        ZoneArt.Solid(this,new(0,.85f,0),new(.57f,1.7f,.43f));
    }

    public override void _Process(double delta)
    {
        float step=Mathf.Min(.1f,(float)delta);
        elapsed+=step;
        visitAttention-=step;
        lookIn-=step;
        if(visitAttention<=0 && lookIn<=0)
        {
            lookIn=1.6f;
            Vector3? nearby=null;
            float best=100;
            foreach(var resident in residents)
            {
                if(!IsInstanceValid(resident) || !resident.IsInsideTree())continue;
                var offset=resident.GlobalPosition-GlobalPosition;
                float distance=offset.LengthSquared();
                if(distance>=best || distance<=.04f)continue;
                best=distance;nearby=offset;
            }
            if(nearby is Vector3 offsetToPet)aim=Mathf.Atan2(offsetToPet.X,offsetToPet.Z);
        }
        Rotation=new(0,Mathf.LerpAngle(Rotation.Y,aim,1-Mathf.Exp(-4*step)),0);
        if(Site is {} site && visitAttention<=0 && VillageWorks.Here is {} works)
        {
            var record=works.Book().Project(site.Id);if(!record.Done && VillageProjects.Supplied(site,record)>record.Progress+.001f)
            {
                aim=Mathf.Atan2(site.X-Position.X,site.Z-Position.Z);upperBody.Rotation=new(.16f+.20f*Mathf.Max(0,Mathf.Sin(elapsed*3.2f)),0,0);
                if((stroke+=step)>6){stroke=0;VillageProjects.Work(site,record,"person/caretaker",.5f);}return;
            }
        }
        upperBody.Rotation=new(.011f*Mathf.Sin(elapsed*1.6f),0,.014f*Mathf.Sin(elapsed*.81f));
    }

    internal string Speak(Vector3 visitor)
    {
        var direction=visitor-GlobalPosition;
        if(new Vector2(direction.X,direction.Z).LengthSquared()>.01f)
            aim=Mathf.Atan2(direction.X,direction.Z);
        visitAttention=7;
        string line=conversation switch
        {
            0 => "Nobody built this for them. They found the old walls themselves: fruit, clean water and a dry corner.",
            1 => "They carried in grass and leaves, and everything they liked. Look into the low niches, they still sleep there.",
            2 => "We came much later. We mend a roof, clear a path, lay a ramp where the steps are too high.",
            _ => "Every house is for everybody. They sleep wherever they like, and the village belongs to them."
        };
        conversation=(conversation+1)%4;
        return "Caretaker: "+line;
    }
}

public partial class GardenGame
{
    private VillageCaretaker? NearbyCaretaker()
    {
        if(zone!=GardenZone.Village || !HandsAvailable) return null;
        var keeper=world.GetNodeOrNull<VillageCaretaker>("TamagochiVillage/VillageCaretaker");
        return keeper!=null && keeper.GlobalPosition.DistanceSquaredTo(player.GlobalPosition)<2.6f*2.6f ? keeper : null;
    }

    private bool SpeakToCaretaker()
    {
        if(NearbyCaretaker() is not {} keeper) return false;
        Face(keeper.Position);
        Notify(keeper.Speak(player.GlobalPosition),7);
        return true;
    }
}
