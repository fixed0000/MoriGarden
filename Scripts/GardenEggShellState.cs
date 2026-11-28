using System;
using System.Collections.Generic;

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
    internal static void Validate(IEnumerable<GardenEggShellState>? records)
    {
        if(records==null)throw new ArgumentException("Invalid saved eggshell objects");
        var ids=new HashSet<string>(StringComparer.Ordinal);
        foreach(var r in records)
            if(r==null || !Guid.TryParseExact(r.Id,"N",out _) || !ids.Add(r.Id) || !WorldCatalog.Default.Areas.ContainsKey(r.Area) ||
                string.IsNullOrWhiteSpace(r.Color) || r.Color.Length>32 || !Point(r.Bottom) || !Point(r.Top) || !float.IsFinite(r.Yaw))
                throw new ArgumentException("Invalid saved eggshell object; original data kept");
    }
    private static bool Point(WorldPoint p)=>float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z);
}
