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
            Garden=DemoGarden();Demo=true;Status="No MoriGarden save found: demo Chao. Saving is off.";
        }
        Writable=ownsLock && !Demo;
        if(!ownsLock)Status=lockMessage;
        Layout=TinyLayoutState.Read(Path.Combine(Directory,LayoutName));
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

    // Stable identities of the Chao that can live in the 2D garden (hatched, not cocooned).
    public IReadOnlyList<(string Id,PetState Chao)> Residents
    {
        get
        {
            var list=new List<(string,PetState)>();if(Garden==null)return list;
            if(Garden.CanAct)list.Add(("main",Garden));
            foreach(var egg in Garden.GardenEggs)if(egg.Hatched && egg.Chao is {CanAct:true} chao)list.Add((egg.Id,chao));
            return list;
        }
    }
    public PetState? Find(string id)=>Residents.FirstOrDefault(r=>r.Id==id).Chao;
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
        Layout.Write(Path.Combine(Directory,LayoutName));
        Unsaved=false;Status="Saved the Tiny Garden copy.";
        return again;
    }
    public void Dispose()
    {
        if(!ownsLock)return;ownsLock=false;
        try{if(File.Exists(lockPath) && File.ReadAllText(lockPath).StartsWith(lockToken))File.Delete(lockPath);}catch(IOException){}
    }
}

// 2D-only data: which Chao is shown and where each one last stood. Separate from PetState,
// so the 3D garden's own positions are never replaced.
public sealed class TinyLayoutState
{
    public int Version {get;set;}=1;
    public string? SelectedId {get;set;}
    public Dictionary<string,float[]> Positions {get;set;}=new();
    public static TinyLayoutState Read(string path)
    {
        try
        {
            if(!File.Exists(path))return new();
            var state=JsonSerializer.Deserialize<TinyLayoutState>(File.ReadAllText(path));
            if(state==null || state.Version!=1)return new();
            state.Positions ??=new();
            foreach(var key in state.Positions.Keys.ToArray())if(state.Positions[key] is not {Length:2} p || !float.IsFinite(p[0]) || !float.IsFinite(p[1]))state.Positions.Remove(key);
            return state;
        }
        catch(Exception error) when(error is IOException or JsonException or UnauthorizedAccessException){return new();}
    }
    public void Write(string path)=>File.WriteAllText(path,JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true}));
}
