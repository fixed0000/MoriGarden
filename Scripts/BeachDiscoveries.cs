using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// What Pets find on the beach of Coastal Cove. The same kind of thing as the finds of Windfall Meadow, on a list of its
// own: the pages of the meadow stay complete without it.
internal static class BeachDiscoveries
{
    private const DiscoveryReaction Touch=DiscoveryReaction.Inspect|DiscoveryReaction.Touch|DiscoveryReaction.Share,
        Hear=DiscoveryReaction.Listen|DiscoveryReaction.Watch|DiscoveryReaction.Share,Look=DiscoveryReaction.Watch|DiscoveryReaction.Share,
        Search=DiscoveryReaction.Inspect|DiscoveryReaction.Watch|DiscoveryReaction.Share;
    private static (Shape3D,Vector3)[] Post(float radius,float height)=>new (Shape3D,Vector3)[]{(new CylinderShape3D{Radius=radius,Height=height},new(0,height/2,0))};

    internal static IReadOnlyList<string> Ids=>ids??=All.Select(f=>f.Id).ToArray();
    private static string[]? ids;
    internal static readonly IReadOnlyList<MeadowFind> All=new MeadowFind[]
    {
        new("cove/tide-pool","Tide pool","North rocks","The sea left a little of itself behind, with everybody in it.",DiscoveryKind.Water,new(-6.6f,-14.6f),1.4f,Look,.1f,"a6e4e0",Near:.80f,Lies:true,Solid:()=>Post(.56f,.09f)),
        new("cove/old-anchor","Old anchor","North shore","It has not held a ship for a very long time.",DiscoveryKind.Unknown,new(-6.2f,-6.6f),1.3f,Search,.5f,"b98a5e",Yaw:.5f,Near:.62f,Lies:true,Solid:()=>Post(.24f,.7f)),
        new("cove/crab-house","Crab house","Middle of the beach","Somebody is at home, and is looking back at you.",DiscoveryKind.Hidden,new(3.4f,-3.4f),1.35f,Search,.14f,"f08a5e",Yaw:-.5f,Near:.66f,Lies:true,Solid:()=>Post(.30f,.14f)),
        new("cove/sand-castle","Sand castle","Middle of the beach","The king has gone home for supper. The door is open.",DiscoveryKind.Shelter,new(-.4f,7.4f),1.35f,Search,.3f,"f3dfae",Yaw:-.7f,Near:.72f,Lies:true,Solid:()=>Post(.36f,.45f)),
        new("cove/singing-shell","Singing shell","South shore","Put an ear to it. It sings the same song as the sea.",DiscoveryKind.Sound,new(-5.6f,14.2f),1.4f,Hear,.25f,"f6b7ac",Yaw:-.6f,Near:.56f,Lies:true,Solid:()=>Post(.20f,.3f)),
        new("cove/sea-glass","Sea glass","South shore","Broken bottles once. The waves have polished them for years.",DiscoveryKind.Stone,new(6.6f,16.8f),1.3f,Touch,.08f,"a9f0e4",Near:.50f,Life:FindLife.Kind.Sparkles,Lies:true),
        new("cove/coconut-sprout","Sprouting coconut","Under the palms","It came over the sea and decided to stay.",DiscoveryKind.Plant,new(14.6f,5.6f),1.3f,Touch,.42f,"a5cc5c",Near:.42f,Lies:true,Solid:()=>Post(.12f,.2f))
    };
    private static readonly Dictionary<string,MeadowFind> byId=All.ToDictionary(f=>f.Id,StringComparer.Ordinal);
    internal static MeadowFind? Find(string id)=>byId.GetValueOrDefault(id);
    // Shells and grass are not scattered over them.
    internal static bool Reserved(Vector2 at,float extra)=>All.Any(f=>f.At.DistanceTo(at)<.62f+extra);
    internal static void Build(Node3D world)
    {
        foreach(var find in All)MeadowDiscoveries.Put(world,find,find.At,CoastalCove.Height,WorldCatalog.Cove,10,Vector3.Zero);
    }
}
