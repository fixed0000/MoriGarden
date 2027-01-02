using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public enum WorldAreaKind { Garden, Plaza, Stadium, ExpeditionRegion, ExpeditionSite, Academy, Story }
public readonly record struct WorldPoint(float X,float Y,float Z);
public sealed record WorldArea(string Id,string Title,WorldAreaKind Kind,string? Region=null,bool InitiallyOpen=false);
public sealed record WorldRoute(string Id,string From,string To,WorldPoint Entrance,WorldPoint Arrival,float ArrivalYaw=0,float Radius=1.3f);

// Stable IDs are save keys. Regions and sites share a travel graph, never a garden population.
public sealed class WorldCatalog
{
    public const string Station="flooded-station";
    public const string Hillside="forgotten-hillside";
    public const string Meadow="windfall-meadow";
    public const string Greenhouse="forgotten-greenhouse";
    public const string Academy="tamagochi-academy";
    public const string Village="tamagochi-village";
    public const string Isle="marble-isle";
    public const string Cove="coastal-cove";
    public const string Birches="whisper-birches";
    public const string SnowPass="first-snow-pass";
    public const string Shrine="hidden-shrine";
    public IReadOnlyDictionary<string,WorldArea> Areas { get; }
    public IReadOnlyList<WorldRoute> Routes { get; }
    public WorldCatalog(IEnumerable<WorldArea> areas,IEnumerable<WorldRoute> routes)
    {
        Areas=areas.ToDictionary(a=>a.Id,StringComparer.Ordinal);
        Routes=routes.ToArray();
        if (Routes.Select(r=>r.Id).Distinct().Count()!=Routes.Count || Routes.Any(r=>!Areas.ContainsKey(r.From) || !Areas.ContainsKey(r.To)))
            throw new ArgumentException("Travel routes require unique IDs and existing endpoints.");
        if (Areas.Values.Any(a=>a.Kind==WorldAreaKind.ExpeditionSite && (a.Region==null || !Areas.TryGetValue(a.Region,out var region) || region.Kind!=WorldAreaKind.ExpeditionRegion)))
            throw new ArgumentException("An expedition site must belong to an expedition region.");
    }
    public bool IsExpedition(string id) => Areas.TryGetValue(id,out var area) && area.Kind is WorldAreaKind.ExpeditionRegion or WorldAreaKind.ExpeditionSite;
    public bool IsOpen(string id,ExpeditionProgress progress) => Areas.TryGetValue(id,out var area) && (area.InitiallyOpen || progress.UnlockedAreas.Contains(id));
    public IEnumerable<WorldRoute> Exits(string id,ExpeditionProgress progress) => Routes.Where(r=>r.From==id && IsOpen(r.To,progress));
    // The seven areas of the first world; the small 2D garden has a map for each of them.
    public static WorldCatalog Flat { get; }=new(new[]{
        new WorldArea("garden","MORI GARDEN",WorldAreaKind.Garden,InitiallyOpen:true),
        new WorldArea("plaza","GARDEN PLAZA",WorldAreaKind.Plaza,InitiallyOpen:true),
        new WorldArea("stadium","STAR STADIUM",WorldAreaKind.Stadium,InitiallyOpen:true),
        new WorldArea("coastal-cove","COASTAL COVE",WorldAreaKind.Garden,InitiallyOpen:true),
        new WorldArea(Academy,"TAMAGOCHI ACADEMY",WorldAreaKind.Academy,InitiallyOpen:true),
        new WorldArea(Meadow,"WINDFALL MEADOW",WorldAreaKind.ExpeditionRegion,InitiallyOpen:true),
        new WorldArea(Greenhouse,"FORGOTTEN GREENHOUSE",WorldAreaKind.ExpeditionSite,Meadow,InitiallyOpen:true)
    },new[]{
        new WorldRoute("garden-plaza","garden","plaza",new(-18.45f,.43f,-16.85f),new(0,0,-7.5f)),
        new WorldRoute("plaza-garden","plaza","garden",new(0,0,-11),new(-18.45f,.43f,-13.85f)),
        new WorldRoute("plaza-coast","plaza","coastal-cove",new(11.7f,0,6),new(0,0,-14)),
        new WorldRoute("coast-plaza","coastal-cove","plaza",new(0,0,-18),new(8.2f,0,6),-MathF.PI/2),
        new WorldRoute("plaza-stadium","plaza","stadium",new(11.7f,0,-6),new(0,0,-7),Radius:1.35f),
        new WorldRoute("stadium-plaza","stadium","plaza",new(0,0,-10),new(8.2f,0,-6),-MathF.PI/2),
        new WorldRoute("plaza-academy","plaza",Academy,new(-11.7f,0,-6),new(0,0,-6.2f),Radius:1.35f),
        new WorldRoute("academy-plaza",Academy,"plaza",new(0,0,-9.3f),new(-8.2f,0,-6),MathF.PI/2),
        new WorldRoute("plaza-meadow","plaza",Meadow,new(-11.7f,0,6),new(0,0,23),MathF.PI),
        new WorldRoute("meadow-plaza",Meadow,"plaza",new(0,0,27),new(-8.2f,0,6),MathF.PI/2),
        new WorldRoute("meadow-greenhouse",Meadow,Greenhouse,new(3,0,-21),new(0,0,17),MathF.PI),
        new WorldRoute("greenhouse-meadow",Greenhouse,Meadow,new(0,0,21),new(3,0,-17))
    });
    // The whole world of the game.
    public static WorldCatalog Default { get; }=new(Flat.Areas.Values.Concat(new[]{
        new WorldArea(Station,"Flooded Station",WorldAreaKind.Story,InitiallyOpen:true),
        new WorldArea(Hillside,"Forgotten Hillside",WorldAreaKind.Story,InitiallyOpen:true),
        new WorldArea(Village,"Tamagochi Village",WorldAreaKind.Garden,InitiallyOpen:true),
        new WorldArea(Isle,"MARBLE ISLE",WorldAreaKind.Garden,InitiallyOpen:true),
        new WorldArea(Birches,"WHISPER BIRCHES",WorldAreaKind.ExpeditionSite,Meadow,InitiallyOpen:true),
        new WorldArea(SnowPass,"FIRST SNOW PASS",WorldAreaKind.ExpeditionSite,Meadow,InitiallyOpen:true),
        // Shut until the three fox lights are back in their lanterns (FoxfireMission).
        new WorldArea(Shrine,"HIDDEN SHRINE",WorldAreaKind.ExpeditionSite,Meadow)
    }),Flat.Routes.Concat(new[]{
        new WorldRoute("plaza-village","plaza",Village,new(11.7f,0,0),new(0,0,28.5f),MathF.PI,1.30f),
        new WorldRoute("village-plaza",Village,"plaza",new(0,0,34),new(8,0,0),-MathF.PI/2,1.30f),
        new WorldRoute("plaza-isle","plaza",Isle,new(0,0,11),new(0,0,-13.6f),Radius:1.35f),
        new WorldRoute("isle-plaza",Isle,"plaza",new(0,0,-17.2f),new(0,0,7.5f),MathF.PI),
        new WorldRoute("meadow-birches",Meadow,Birches,new(-44,1.69f,30),new(0,.03f,18),MathF.PI),
        new WorldRoute("birches-meadow",Birches,Meadow,new(0,0,22.4f),new(-40.5f,1.42f,25.5f),1.2f),
        new WorldRoute("meadow-pass",Meadow,SnowPass,new(-61,16.45f,-51),new(0,.03f,18),MathF.PI),
        new WorldRoute("pass-meadow",SnowPass,Meadow,new(0,0,22.4f),new(-57.5f,16.4f,-47.5f),.8f),
        new WorldRoute("meadow-shrine",Meadow,Shrine,new(-55.04f,1.02f,55.85f),new(0,.03f,18),MathF.PI),
        new WorldRoute("shrine-meadow",Shrine,Meadow,new(0,0,22.4f),new(-51.2f,.95f,50.9f),2.486f)
    }));
}

// Where one member of the party stood when the game was saved.
public sealed class PartyMember
{
    public string Id { get; set; }="";
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
}
// The journey as it stands: who walks where with which player. Null at home. Moods and needs are saved with the Pets.
public sealed class PartyRecord
{
    public string Area { get; set; }=WorldCatalog.Meadow;
    public bool Waiting { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public float Yaw { get; set; }
    public List<PartyMember> Members { get; set; }=new();
    // The camp they rest in; the place above is where the player goes on from.
    public string? Camp { get; set; }
    public float CampSeconds { get; set; }
    // What was done there this evening, and the garden's hour when they came.
    public int CampDeeds { get; set; }
    public double CampSince { get; set; }
    public int CampWood { get; set; }
    public int CampWater { get; set; }
    // False: beyond repair, the journey is forgotten and the player stands at home.
    public bool Sound()
    {
        if(!(WorldCatalog.Default.IsExpedition(Area ?? "") || Area==WorldCatalog.Cove) || !float.IsFinite(X+Y+Z+Yaw) || MathF.Abs(X)>5000 || MathF.Abs(Y)>5000 || MathF.Abs(Z)>5000)return false;
        Members=(Members ?? new()).Where(m=>m!=null && !string.IsNullOrWhiteSpace(m.Id) && float.IsFinite(m.X+m.Y+m.Z)).GroupBy(m=>m.Id,StringComparer.Ordinal).Select(g=>g.First()).Take(3).ToList();
        CampSeconds=float.IsFinite(CampSeconds) ? Math.Clamp(CampSeconds,0,1e7f) : 0;
        CampWood=Math.Clamp(CampWood,0,CampStock.Most);CampWater=Math.Clamp(CampWater,0,CampStock.Most);CampDeeds=Math.Clamp(CampDeeds,0,CampScript.Deeds);if(!double.IsFinite(CampSince) || CampSince<0)CampSince=0;
        if(string.IsNullOrWhiteSpace(Camp))Camp=null;
        return true;
    }
}

public sealed class ExpeditionProgress
{
    public PartyRecord? Party { get; set; }
    // Supplies, camps and building; null until the first of it, so older saves stay as they are.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ResourceBook? Resources { get; set; }
    // The first meeting at the Flooded Station; null until the player has been there, so older saves stay as they are.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public FirstMeetingState? FirstMeeting { get; set; }
    public Dictionary<string,CompactMissionState> Missions { get; set; }=new(StringComparer.Ordinal);
    public CompactMissionState Mission(string id)
    { if(!Missions.TryGetValue(id,out var mission))Missions[id]=mission=new();return mission; }
    public double ExplorationSeconds { get; set; }
    // The first time of each special thing (ExpeditionMoments).
    public Dictionary<string,MomentRecord> Moments { get; set; }=new(StringComparer.Ordinal);
    // What the Pets have brought to the player (ExpeditionKeepsakes).
    public Dictionary<string,MomentRecord> Keepsakes { get; set; }=new(StringComparer.Ordinal);
    public Dictionary<string,DiscoveryMemory> Discoveries { get; set; }=new(StringComparer.Ordinal);
    public DiscoveryMemory Memory(string petId)
    {
        if(!Discoveries.TryGetValue(petId,out var memory))Discoveries[petId]=memory=new();
        return memory;
    }
    public List<string> LastTeamIds { get; set; }=new();
    // Who walks along the beach with the player right now; empty when the player went alone.
    public List<string> BeachTeamIds { get; set; }=new();
    public HashSet<string> UnlockedAreas { get; set; }=new(StringComparer.Ordinal);
    public HashSet<string> VisitedAreas { get; set; }=new(StringComparer.Ordinal);
    // Where the short scene of the first arrival has been shown (GardenGame.Cinema).
    public HashSet<string> SeenPlaces { get; set; }=new(StringComparer.Ordinal);
    // Future missions can record unlock facts here without introducing a mission runner now.
    public Dictionary<string,HashSet<string>> AreaFlags { get; set; }=new(StringComparer.Ordinal);
    public void Validate()
    {
        Missions=(Missions ?? new()).Where(p=>DiscoveryMemory.ValidId(p.Key) && p.Value!=null).Take(32).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);
        foreach(var mission in Missions.Values)mission.Validate();
        ExplorationSeconds=double.IsFinite(ExplorationSeconds) ? Math.Clamp(ExplorationSeconds,0,1e12) : 0;
        Discoveries=(Discoveries ?? new()).Where(p=>DiscoveryMemory.ValidId(p.Key) && p.Value!=null).Take(13).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);
        foreach(var memory in Discoveries.Values)memory.Validate();
        ExpeditionMoments.Validate(this);ExpeditionKeepsakes.Validate(this);
        LastTeamIds=(LastTeamIds ?? new()).Where(id=>!string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).Take(3).ToList();
        BeachTeamIds=(BeachTeamIds ?? new()).Where(id=>!string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).Take(3).ToList();
        if(Party?.Sound()==false)Party=null;
        FirstMeeting?.Validate();Resources?.Validate();
        UnlockedAreas??=new(); VisitedAreas??=new(); SeenPlaces??=new(); AreaFlags??=new();
        UnlockedAreas.RemoveWhere(string.IsNullOrWhiteSpace); VisitedAreas.RemoveWhere(string.IsNullOrWhiteSpace);
        foreach(var id in AreaFlags.Keys.ToArray())
            if (string.IsNullOrWhiteSpace(id)) AreaFlags.Remove(id);
            else { AreaFlags[id]??=new(); AreaFlags[id].RemoveWhere(string.IsNullOrWhiteSpace); }
    }
}
