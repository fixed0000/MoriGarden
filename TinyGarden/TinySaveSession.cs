using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Mori.Tiny;

// The 2D garden's own save: a separate folder with a normal MoriGarden pet.json written by
// SaveStore (same format, same validation, .bak and .tmp handling). The 3D save is only read,
// once, to create this copy. 2D positions live in tiny-layout.json, never in PetState.
public sealed class TinySaveSession : IDisposable
{
    public const string FileName="pet.json",LockName="tiny-garden.lock",LayoutName="tiny-layout.json";
    public static readonly TimeSpan LockStale=TimeSpan.FromMinutes(2);
    public string Directory {get;}
    public string WorkingPath {get;}
    public string? SourcePath {get;}
    public PetState? Garden {get;private set;}
    public bool Writable {get;private set;}
    public string Status {get;private set;}="";
    public string? Problem {get;private set;}
    public bool Demo {get;private set;}
    public bool Unsaved {get;set;}
    public TinyLayoutState Layout {get;private set;}=new();
    // Set when tiny-layout.json exists but cannot be read; it is kept as tiny-layout.damaged.json on save.
    public string? LayoutProblem {get;private set;}
    private readonly string lockPath;
    private readonly string lockToken=Guid.NewGuid().ToString("N");
    private bool ownsLock;

    private TinySaveSession(string directory,string? sourcePath)
    {
        Directory=Path.GetFullPath(directory);WorkingPath=Path.Combine(Directory,FileName);lockPath=Path.Combine(Directory,LockName);
        SourcePath=string.IsNullOrWhiteSpace(sourcePath) ? null : Path.GetFullPath(sourcePath);
    }

    // Opens the 2D garden. Never throws for unreadable data: the session then refuses to write.
    public static TinySaveSession Open(string directory,string? sourcePath,DateTime utcNow)
    {
        var session=new TinySaveSession(directory,sourcePath);session.Load(utcNow);return session;
    }
    private void Load(DateTime utcNow)
    {
        if(SourcePath!=null && (string.Equals(SourcePath,WorkingPath,StringComparison.OrdinalIgnoreCase) || string.Equals(Path.GetDirectoryName(SourcePath),Directory,StringComparison.OrdinalIgnoreCase)))
        {Problem="The 2D garden must use its own folder, not the folder of the 3D save.";Status=Problem;return;}
        System.IO.Directory.CreateDirectory(Directory);
        ownsLock=TryLock(utcNow,out string lockMessage);
        if(File.Exists(WorkingPath) || File.Exists(WorkingPath+".bak"))
        {
            try
            {
                Garden=SaveStore.Load(WorkingPath,out string message);
                Status=message.Length>0 ? message : "Tiny Garden save loaded.";
            }
            catch(Exception error){Problem="This Tiny Garden save cannot be read and will not be overwritten: "+error.Message;Status=Problem;return;}
        }
        else if(SourcePath!=null && (File.Exists(SourcePath) || File.Exists(SourcePath+".bak")))
        {
            // Read-only use of the 3D save: an unreadable or unsupported one is reported, never replaced.
            Garden=SaveStore.LoadSlot(SourcePath);
            if(Garden==null){Problem="The 3D save could not be read or uses an unsupported format. Nothing was copied or written.";Status=Problem;return;}
            Unsaved=true;Status="Copied from the 3D garden. Use Save to create the Tiny Garden copy.";
        }
        else
        {
            Garden=DemoGarden();Demo=true;Status="No MoriGarden save found: demo Tamagochi. Saving is off.";
        }
        Writable=ownsLock && !Demo;
        if(!ownsLock)Status=lockMessage;
        Layout=TinyLayoutState.Read(Path.Combine(Directory,LayoutName),out string? layoutProblem);LayoutProblem=layoutProblem;
    }
    private static PetState DemoGarden()
    {
        var pet=PetState.NewEgg();pet.Hatch();pet.Name="Mori";pet.GardenEggs.Clear();pet.Validate();return pet;
    }

    // Simple cross-platform lock: a file with a token and a heartbeat time.
    private bool TryLock(DateTime utcNow,out string message)
    {
        message="";
        try
        {
            if(File.Exists(lockPath))
            {
                var parts=File.ReadAllText(lockPath).Split('|');
                if(parts.Length==2 && long.TryParse(parts[1],out long ticks) && utcNow-new DateTime(ticks,DateTimeKind.Utc)<LockStale)
                {message="Another Tiny Garden window is using this save. This window is read-only.";return false;}
            }
            File.WriteAllText(lockPath,lockToken+"|"+utcNow.Ticks);return true;
        }
        catch(IOException){message="The Tiny Garden save is locked. This window is read-only.";return false;}
        catch(UnauthorizedAccessException){message="The Tiny Garden folder is not writable. This window is read-only.";return false;}
    }
    public void Heartbeat(DateTime utcNow)
    {
        if(!ownsLock)return;
        try{if(File.Exists(lockPath) && !File.ReadAllText(lockPath).StartsWith(lockToken)){ownsLock=false;Writable=false;Status="Another window took over this save. This window is read-only now.";return;}File.WriteAllText(lockPath,lockToken+"|"+utcNow.Ticks);}
        catch(IOException){}
    }

    // Stable identities of the Tamagochi that can live in the 2D garden (hatched, not cocooned).
    public IReadOnlyList<(string Id,PetState Tamagochi)> Residents
    {
        get
        {
            var list=new List<(string,PetState)>();if(Garden==null)return list;
            if(Garden.CanAct)list.Add(("main",Garden));
            // One entry per stable ID: "main" is the root Tamagochi only, and a repeated egg ID is never listed twice.
            var seen=new HashSet<string>{"main"};
            foreach(var egg in Garden.GardenEggs)if(egg.Hatched && egg.Tamagochi is {CanAct:true} tamagochi && !string.IsNullOrWhiteSpace(egg.Id) && seen.Add(egg.Id))list.Add((egg.Id,tamagochi));
            return list;
        }
    }
    public PetState? Find(string id)=>Residents.FirstOrDefault(r=>r.Id==id).Tamagochi;
    // Garden members that cannot act yet: eggs (no PetState until hatched, or the root Tamagochi as an egg)
    // and cocoons. They stay in the data and are shown as still pictures with their status.
    public IReadOnlyList<(string Id,string Status,string Color,PetState? State)> Resting
    {
        get
        {
            var list=new List<(string,string,string,PetState?)>();if(Garden==null)return list;
            if(!Garden.CanAct)list.Add(("main",Garden.LifeStage,"Blue",Garden));
            // One entry per ID across both lists: an ID already living in Residents is never shown twice.
            var seen=new HashSet<string>(Residents.Select(r=>r.Id)){"main"};
            foreach(var egg in Garden.GardenEggs)
            {
                if(string.IsNullOrWhiteSpace(egg.Id) || !seen.Add(egg.Id))continue;
                if(!egg.Hatched)list.Add((egg.Id,"Egg",egg.Color,null));
                else if(egg.Tamagochi is {CanAct:false} tamagochi)list.Add((egg.Id,tamagochi.LifeStage,egg.Color,tamagochi));
            }
            return list;
        }
    }
    public string ColorOf(string id)=>id=="main" ? "Blue" : Garden?.GardenEggs.FirstOrDefault(e=>e.Id==id)?.Color ?? "White";
    public string ChooseId(string? wanted)
    {
        var all=Residents;if(all.Count==0)return "";
        foreach(var id in new[]{wanted,Layout.SelectedId,"main"})if(id!=null && all.Any(r=>r.Id==id))return id;
        return all[0].Id;
    }

    // Writes through SaveStore (validation, .tmp, .bak, refuses to replace unreadable data) and reads it back.
    public PetState Save()
    {
        if(!Writable || Garden==null)throw new InvalidOperationException(Problem ?? Status);
        SaveStore.Save(WorkingPath,Garden);
        var again=SaveStore.LoadSlot(WorkingPath) ?? throw new IOException("The saved Tiny Garden file could not be read back.");
        if(again.Name!=Garden.Name || !again.GardenEggs.Select(e=>e.Id).SequenceEqual(Garden.GardenEggs.Select(e=>e.Id)))throw new IOException("The saved Tiny Garden file does not match the garden.");
        string layoutPath=Path.Combine(Directory,LayoutName);
        if(LayoutProblem!=null && File.Exists(layoutPath))
        {
            // Never silently replace an unreadable layout: keep the original bytes beside the new file.
            string damaged=Path.Combine(Directory,"tiny-layout.damaged.json");
            if(!File.Exists(damaged))File.Copy(layoutPath,damaged);
            LayoutProblem=null;
        }
        Layout.Write(layoutPath);
        Unsaved=false;Status="Saved the Tiny Garden copy.";
        return again;
    }
    public void Dispose()
    {
        if(!ownsLock)return;ownsLock=false;
        try{if(File.Exists(lockPath) && File.ReadAllText(lockPath).StartsWith(lockToken))File.Delete(lockPath);}catch(IOException){}
    }
}

// 2D-only data: the current map, the selected Tamagochi, where the player is and in which map and where
// each Tamagochi stands. Separate from PetState, so 3D positions and PetState.ManualLocation are never touched.
// Version 2. Version 1 (only {SelectedId, Positions: id → [x, y]} in the old one-screen garden) is still
// read: its positions become garden places marked Legacy, which the game maps into the new garden.
public sealed class TinyPlace
{
    public string AreaId {get;set;}="garden";
    public float X {get;set;}
    public float Y {get;set;}
    // True for a position migrated from version 1 (old garden screen coordinates).
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Legacy {get;set;}
    public bool Valid=>!string.IsNullOrWhiteSpace(AreaId) && float.IsFinite(X) && float.IsFinite(Y);
}
public sealed class TinyLayoutState
{
    public const int CurrentVersion=2;
    public int Version {get;set;}=CurrentVersion;
    public string? CurrentAreaId {get;set;}
    public string? SelectedId {get;set;}
    public TinyPlace? Player {get;set;}
    public Dictionary<string,TinyPlace> Tamagochi {get;set;}=new(StringComparer.Ordinal);
    // Version 1 only (read, never written).
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string,float[]>? Positions {get;set;}

    public static TinyLayoutState Read(string path)=>Read(path,out _);
    public static TinyLayoutState Read(string path,out string? problem)
    {
        problem=null;
        try
        {
            if(!File.Exists(path))return new();
            var state=JsonSerializer.Deserialize<TinyLayoutState>(File.ReadAllText(path));
            if(state==null){problem="tiny-layout.json is empty.";return new();}
            if(state.Version is not (1 or CurrentVersion)){problem=$"tiny-layout.json version {state.Version} is not supported.";return new();}
            var tamagochi=new Dictionary<string,TinyPlace>(StringComparer.Ordinal);
            if(state.Version==1)
            {
                foreach(var (id,p) in state.Positions ?? new())
                    if(!string.IsNullOrWhiteSpace(id) && p is {Length:2} && float.IsFinite(p[0]) && float.IsFinite(p[1]))tamagochi[id]=new TinyPlace{AreaId="garden",X=p[0],Y=p[1],Legacy=true};
            }
            else foreach(var (id,place) in state.Tamagochi ?? new())if(!string.IsNullOrWhiteSpace(id) && place is {Valid:true})tamagochi[id]=place;
            state.Tamagochi=tamagochi;state.Positions=null;state.Version=CurrentVersion;
            if(state.Player is {Valid:false})state.Player=null;
            return state;
        }
        catch(Exception error) when(error is IOException or JsonException or UnauthorizedAccessException or NotSupportedException or InvalidOperationException)
        {problem="tiny-layout.json cannot be read: "+error.Message;return new();}
    }
    // Written through a temporary file, so a failed write never leaves half a layout.
    public void Write(string path)
    {
        Version=CurrentVersion;Positions=null;
        string temp=path+".tmp";File.WriteAllText(temp,JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true}));
        File.Move(temp,path,true);
    }
}
