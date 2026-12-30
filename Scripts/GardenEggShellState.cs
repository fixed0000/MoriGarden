using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Mori;

// One independent garden object owns exactly two pieces. No link to the current life stage.
public sealed class GardenEggShellState
{
    public string Id {get;set;}="";
    public string Area {get;set;}="garden";
    public string Color {get;set;}="White";
    public bool Large {get;set;}
    public WorldPoint Bottom {get;set;}
    public WorldPoint Top {get;set;}
    public float Yaw {get;set;}
    // Null in legacy saves: Bottom/Top above remain the original ground anchors.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public EggShellHalfState? Lower {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public EggShellHalfState? Upper {get;set;}
    public EggShellHalfState Half(bool top) => (top ? Upper : Lower) ?? new EggShellHalfState {
        Area=Area,Position=new WorldPoint((top ? Top : Bottom).X,(top ? Top : Bottom).Y+(top ? (Large ? .42f : .31f) : (Large ? .55f : .43f))*.5f,(top ? Top : Bottom).Z),
        Rotation=new WorldPoint(top ? MathF.PI/2 : 0,Yaw,0)};
    public void SetHalf(bool top,EggShellHalfState half){if(top)Upper=half;else Lower=half;}
    internal static void Validate(IEnumerable<GardenEggShellState>? records)
    {
        if(records==null)throw new ArgumentException("Invalid saved eggshell objects");
        var ids=new HashSet<string>(StringComparer.Ordinal);
        var worn=new HashSet<string>(StringComparer.Ordinal);
        foreach(var r in records)
        {
            if(r==null || !Guid.TryParseExact(r.Id,"N",out _) || !ids.Add(r.Id) || !WorldCatalog.Default.Areas.ContainsKey(r.Area) ||
                string.IsNullOrWhiteSpace(r.Color) || r.Color.Length>32 || !Point(r.Bottom) || !Point(r.Top) || !float.IsFinite(r.Yaw))
                throw new ArgumentException("Invalid saved eggshell object; original data kept");
            foreach(bool top in new[]{false,true})
            {
                var half=top ? r.Upper : r.Lower;if(half==null)continue;
                if(!WorldCatalog.Default.Areas.ContainsKey(half.Area) || !Point(half.Position) || !Point(half.Rotation) ||
                    half.WornAtSeconds is {} time && (!double.IsFinite(time) || time<0) ||
                    (half.OwnerId==null)!=(half.WornAtSeconds==null) ||
                    half.OwnerId is {} owner && (!DiscoveryMemory.ValidId(owner) || !worn.Add(owner+(top ? "/upper" : "/lower"))))
                    throw new ArgumentException("Invalid or duplicate saved eggshell half; original data kept");
            }
        }
    }
    private static bool Point(WorldPoint p)=>float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z);
}

public sealed class EggShellHalfState
{
    public string Area {get;set;}="garden";
    public WorldPoint Position {get;set;}
    public WorldPoint Rotation {get;set;}
    public string? OwnerId {get;set;}
    public double? WornAtSeconds {get;set;}
    // How grown its owner was when putting it on; once grown further in it, it belongs to them.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] public string? WornAs {get;set;}
}
