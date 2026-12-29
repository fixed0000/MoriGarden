using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// One thing to find in Windfall Meadow: what it is, where it is, its model and a line for the journal.
internal sealed record MeadowFind(string Id,string Title,string Place,string Note,DiscoveryKind Kind,Vector2 At,float Appeal,DiscoveryReaction Reactions,
    float Look,string Spark,float Yaw=0,float? Near=null,FindLife.Kind Life=FindLife.Kind.None,Vector2? Shore=null,float Wade=0,bool Lies=false,Func<(Shape3D Shape,Vector3 At)[]>? Solid=null)
{
    internal string Model=>Id[(Id.IndexOf('/')+1)..];
}

// Finds stay out of the garden save: the save only keeps what each Pet remembers about them.
internal static class MeadowDiscoveries
{
    private const DiscoveryReaction Touch=DiscoveryReaction.Inspect|DiscoveryReaction.Touch|DiscoveryReaction.Share,
        Hear=DiscoveryReaction.Listen|DiscoveryReaction.Watch|DiscoveryReaction.Share,Inside=DiscoveryReaction.Inspect|DiscoveryReaction.Listen|DiscoveryReaction.Share,
        Look=DiscoveryReaction.Watch|DiscoveryReaction.Share,Search=DiscoveryReaction.Inspect|DiscoveryReaction.Watch|DiscoveryReaction.Share;
    private static (Shape3D,Vector3)[] Post(float radius,float height)=>new (Shape3D,Vector3)[]{(new CylinderShape3D{Radius=radius,Height=height},new(0,height/2,0))};

    internal static IReadOnlyList<string> Ids=>ids??=All.Select(f=>f.Id).ToArray();
    private static string[]? ids;
    internal static readonly IReadOnlyList<MeadowFind> All=new MeadowFind[]
    {
        new("windfall/bellflowers","Bellflowers","Meadow gate","They nod when the wind comes from the river.",DiscoveryKind.Plant,new(-3,17),1.4f,Touch,.38f,"c3a5ea",Near:.40f,Life:FindLife.Kind.Butterflies),
        new("windfall/veined-stone","Veined stone","Meadow gate","Warm in the morning, and it glows a little at dusk.",DiscoveryKind.Stone,new(4,12),1.1f,Touch,.33f,"8fdcd2",
            Solid:()=>new (Shape3D,Vector3)[]{(NatureModels.Rock(391).CreateConvexShape(),new(0,.2f,0))}),
        new("windfall/hollow-timber","Hollow log","Forest edge","Say something into one end and it comes out of the other.",DiscoveryKind.Shelter,new(-10,8),1.2f,Inside,.4f,"a88f6a",
            Solid:()=>new (Shape3D,Vector3)[]{(new CapsuleShape3D{Radius=.3f,Height=1.25f},new(0,.31f,0))}),
        new("windfall/pond-ripples","Pond ripples","Mill pond","Something small lives under the biggest leaf.",DiscoveryKind.Water,new(7,6),1.1f,Look,.15f,"cfeaf6"),
        new("windfall/woodland-overlook","Woodland view","Old hill","Somebody stacked these stones one by one.",DiscoveryKind.Vista,new(-20,-10),1.2f,Look,.6f,"b9b7a8"),
        new("windfall/rustling-grass","Rustling grass","Meadow gate","It whispers even when there is no wind.",DiscoveryKind.Sound,new(6,17),1.15f,Hear,.6f,"d9cfa0"),
        new("windfall/fern-nest","Fern nest","Forest edge","Three speckled eggs. The parents are never far away.",DiscoveryKind.Hidden,new(-15,4),1.3f,Search,.18f,"9dbb74"),

        new("meadow/mushroom-ring","Mushroom ring","West forest","Nobody planted it, and it grew in a perfect circle.",DiscoveryKind.Hidden,new(-44.5f,-8),1.35f,Search,.16f,"f0d9c0",Near:.66f,Life:FindLife.Kind.Fireflies),
        new("meadow/dandelion-clocks","Dandelion clocks","West forest","One breath and the whole meadow gets new flowers.",DiscoveryKind.Plant,new(-37,20.5f),1.3f,Touch,.34f,"fffaf0"),
        new("meadow/buzzing-hive","Buzzing hive","Sunny clearing","Careful with the nose. The bees do not mind quiet guests.",DiscoveryKind.Sound,new(-60,16.5f),1.25f,Hear,.42f,"f5c65a",Yaw:2.5f,Near:.66f,Life:FindLife.Kind.Bees,Solid:()=>Post(.27f,.64f)),
        new("meadow/acorn-hoard","Acorn hoard","South path","Somebody is getting ready for a very long winter.",DiscoveryKind.Hidden,new(-12.5f,36),1.25f,Search,.32f,"c98f4a",Near:.60f,Solid:()=>Post(.33f,.33f)),
        new("meadow/crystal-cluster","Crystal cluster","High ridge","They hum when you hold your ear close.",DiscoveryKind.Stone,new(-55.5f,-48),1.45f,Touch,.35f,"a9f3ff",Near:.68f,Life:FindLife.Kind.Sparkles,Solid:()=>Post(.34f,.4f)),
        new("meadow/highland-view","Highland view","High ridge","Two signs, and both have lost their words.",DiscoveryKind.Vista,new(-77.5f,-20),1.3f,Look,.7f,"b9b7a8",Near:.95f,
            Solid:()=>new (Shape3D,Vector3)[]{(new BoxShape3D{Size=new(1,.24f,.28f)},new(0,.12f,-.02f)),(new CylinderShape3D{Radius=.05f,Height=1.1f},new(.71f,.55f,-.1f))}),
        new("meadow/big-footprints","Big footprints","North woods","Four toes. Whoever it was, it was not in a hurry.",DiscoveryKind.Unknown,new(-29,-61.5f),1.2f,Search,.06f,"8b7350",Yaw:1.3f,Near:.55f,Lies:true),
        new("meadow/lantern-plant","Lantern plant","North woods","It lights itself when the sun goes down.",DiscoveryKind.Plant,new(18.5f,-32),1.4f,Touch,.46f,"ffb45a",Near:.42f,Life:FindLife.Kind.Fireflies),
        new("meadow/old-well","Old well","Lake shore","Every hello comes back twice.",DiscoveryKind.Shelter,new(23.5f,-46),1.35f,Inside,.42f,"9fc3cc",Yaw:.6f,Near:.80f,Solid:()=>Post(.50f,.5f)),
        new("meadow/lake-lilies","Lake lilies","Lake shore","The pink ones open first.",DiscoveryKind.Water,new(26,-41),1.2f,Look,.1f,"f3c4d6",Near:1.0f,Life:FindLife.Kind.Butterflies,Shore:new(49,-47),Wade:.55f),
        new("meadow/wind-chimes","Wind chimes","East hills","Someone hung them here so the wind would have something to say.",DiscoveryKind.Sound,new(72,-39.5f),1.3f,Hear,.8f,"f0dca8",Near:.55f,Solid:()=>new (Shape3D,Vector3)[]{(new CylinderShape3D{Radius=.09f,Height=1},new(-.44f,.5f,0))}),
        new("meadow/bottle-message","Message in a bottle","River bank","The paper only says: hello to whoever finds this.",DiscoveryKind.Hidden,new(60,4),1.4f,Search,.12f,"cdeee2",Yaw:.8f,Near:.56f,Shore:new(48.5f,4),Wade:-.75f,Lies:true),
        new("meadow/giant-snail-shell","Giant snail shell","River bank","The snail moved out. There is plenty of room.",DiscoveryKind.Shelter,new(30,15.5f),1.3f,Inside,.4f,"f0dcbb",Yaw:-.5f,Near:.72f,Solid:()=>new (Shape3D,Vector3)[]{(new SphereShape3D{Radius=.34f},new(0,.3f,0))}),
        new("meadow/sunflowers","Sunflowers","South fields","They turn their heads together, like a choir.",DiscoveryKind.Plant,new(17,60.5f),1.4f,Touch,.52f,"ffd84e",Near:.34f,Life:FindLife.Kind.Butterflies),
        new("meadow/lost-kite","Lost kite","South fields","Its string is still long enough for one more flight.",DiscoveryKind.Unknown,new(58,67),1.35f,Search,.6f,"f0803f",Near:.60f),
        new("meadow/old-statue","Old statue","Quiet ruins","It looks a little like someone you know.",DiscoveryKind.Unknown,new(81.5f,53),1.4f,Search,.62f,"b7b8ac",Yaw:-.7f,Near:.60f,Solid:()=>new (Shape3D,Vector3)[]{(new BoxShape3D{Size=new(.6f,.27f,.6f)},new(0,.135f,0)),(new CylinderShape3D{Radius=.18f,Height=.6f},new(0,.55f,0))})
    };
    private static readonly Dictionary<string,MeadowFind> byId=All.ToDictionary(f=>f.Id,StringComparer.Ordinal);
    // Any find a Pet may remember, also one of the beach.
    internal static MeadowFind? Find(string id)=>byId.GetValueOrDefault(id) ?? BeachDiscoveries.Find(id);
    // Trees and rocks leave room for what stands further out; the seven finds around the gate were placed after them.
    internal static bool Reserved(Vector2 at,float extra)=>All.Any(f=>f.Id.StartsWith("meadow/",StringComparison.Ordinal) && Spot(f).DistanceTo(at)<1.9f+extra);
    private static readonly Dictionary<string,Vector2> spots=new();
    // A find at the water stands where the ground really meets it.
    internal static Vector2 Spot(MeadowFind find)
    {
        if(find.Shore is not {} water)return find.At;
        if(spots.TryGetValue(find.Id,out var known))return known;
        var way=(water-find.At).Normalized();var at=find.At;
        for(int i=0;i<400 && WindfallMeadow.Water.Depth(at)<=.01f;i++)at+=way*.05f;
        return spots[find.Id]=at+way*find.Wade;
    }

    internal static void Build(Node3D world)
    {
        foreach(var find in All)
        {
            var p=Spot(find);var offset=Vector3.Zero;
            if(find.Kind==DiscoveryKind.Water)
            {
                // Leaves float on the water next to the bank.
                if(find.Shore==null)offset=new(2.0f,0,-1.1f);
                var q=p+new Vector2(offset.X,offset.Z);offset.Y=WindfallMeadow.Water.LevelAt(q)+.012f-WindfallMeadow.Height(p.X,p.Y);
            }
            Put(world,find,p,WindfallMeadow.Height,WorldCatalog.Meadow,find.Id.StartsWith("meadow/",StringComparison.Ordinal) ? 12 : 10,offset);
        }
    }
    // One find where it belongs: what Pets notice, its model, and what they cannot walk through.
    internal static void Put(Node3D world,MeadowFind find,Vector2 p,Func<float,float,float> height,string area,float radius,Vector3 offset)
    {
        var at=new Vector3(p.X,height(p.X,p.Y),p.Y);
        var item=new DiscoveryInterest { Name="NaturalInterest",Position=at,Near=find.Near,Spark=new(find.Spark),Shines=MeadowNight.Shines(find.Model),
            Definition=new(find.Id,find.Kind,new(at.X,at.Y,at.Z),radius,find.Appeal,find.Reactions,LookHeight:find.Look,AreaId:area) };
        world.AddChild(item);
        var pose=Basis.FromEuler(new(0,find.Yaw,0));
        if(find.Lies)
        {
            float h(float x,float z)=>height(at.X+x,at.Z+z);
            var up=new Vector3(h(-.4f,0)-h(.4f,0),.8f,h(0,-.4f)-h(0,.4f)).Normalized();
            pose=new Basis(new Quaternion(Vector3.Up,up))*pose;
        }
        MeadowFindArt.Attach(item,find.Model,new(pose,offset));
        if(find.Solid?.Invoke() is {} solids)
        {
            // The shapes come first: the route map is made in the same frame and must already see them.
            var body=new StaticBody3D { Transform=new(pose,Vector3.Zero) };
            foreach(var (shape,place) in solids)
            {
                var part=new CollisionShape3D { Shape=shape,Position=place };body.AddChild(part);
                if(find.Id=="windfall/hollow-timber")part.Rotation=new(0,0,Mathf.Pi/2);
                if(find.Id=="windfall/veined-stone")part.Scale=new(.65f,.5f,.58f);
            }
            item.AddChild(body);
        }
        if(MeadowNight.Lamp(find.Model) is {} lamp)item.AddChild(lamp);
        if(find.Life!=FindLife.Kind.None)item.AddChild(new FindLife { Name="FindLife",Show=find.Life,Height=find.Look,Position=offset });
    }
}
