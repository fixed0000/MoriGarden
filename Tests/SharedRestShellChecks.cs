using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Mori;

internal static class SharedRestShellChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var root=new PetState{GardenEggs=new()};root.EnsureStatisticsTree();root.EnsurePersonalityTree();
        check(root.GardenEggShells.Count==0,"legacy/new gardens start with no invented past eggshells");
        var a=new PetState{GardenEggs=new(),SocialNeed=90,Energy=80};var b=new PetState{GardenEggs=new(),SocialNeed=90,Energy=80};
        var policy=new TamagochiCompanionWalkPolicy();policy.Clock(100);
        check(!policy.Available(root,"main",a,"peer",b,1.4f),"shared social policy refuses strangers");
        var link=root.SocialLink("main","peer",true)!;link.Met=link.Introduced=true;
        check(policy.Available(root,"main",a,"peer",b,1.4f),"familiar free healthy pair passes shared social policy");
        string persistent=JsonSerializer.Serialize(new{root.SocialLinks,a.History,a.Personality});
        policy.End("main","peer",true,a,b);
        check(a.SocialNeed==86 && b.SocialNeed==86,"shared rest success grants only small need relief to each");
        check(persistent==JsonSerializer.Serialize(new{root.SocialLinks,a.History,a.Personality}),"completion changes no persistent friendship, memories or personality");
        check(!policy.Available(root,"main",a,"peer",b,1.4f),"pair cooldown prevents immediate repetition");policy.Clock(341);
        check(policy.Available(root,"main",a,"peer",b,1.4f),"pair is available after cooldown");
        policy.End("main","peer",false);check(a.SocialNeed==86 && b.SocialNeed==86,"cancelled interaction grants no relief");
        var shell=new GardenEggShellState{Id=Guid.NewGuid().ToString("N"),Area="garden",Color="Blue",Bottom=new(1,0,2),Top=new(1.45f,0,2),Yaw=.35f};
        root.GardenEggShells.Add(shell);GardenEggShellState.Validate(root.GardenEggShells);
        string dir=Path.Combine(Path.GetTempPath(),"MoriSharedRest-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        try
        {
            string path=Path.Combine(dir,"pet.json");SaveStore.Save(path,root);string json=File.ReadAllText(path);
            var loaded=SaveStore.Load(path,out _);check(JsonSerializer.Serialize(root.GardenEggShells)==JsonSerializer.Serialize(loaded.GardenEggShells),"pair identity, pigment, size and both transforms survive canonical save/load");
            shell.Bottom=new(float.NaN,0,0);bool rejected=false;try{SaveStore.Save(path,root);}catch(ArgumentException){rejected=true;}
            check(rejected && File.ReadAllText(path)==json,"invalid shell data cannot overwrite a valid save");shell.Bottom=new(1,0,2);
            root.GardenEggShells.Add(shell);rejected=false;try{GardenEggShellState.Validate(root.GardenEggShells);}catch(ArgumentException){rejected=true;}
            check(rejected,"duplicate pair IDs are rejected instead of generating extra pieces");root.GardenEggShells.RemoveAt(1);
            var legacy=JsonNode.Parse(json)!.AsObject();legacy.Remove("GardenEggShells");string legacyPath=Path.Combine(dir,"legacy.json");File.WriteAllText(legacyPath,legacy.ToJsonString());
            check(SaveStore.Load(legacyPath,out _).GardenEggShells.Count==0,"old save without the optional shell collection loads safely");
            var roster=new System.Collections.Generic.Dictionary<string,PetState>{{"main",loaded}};
            var bridge=new TamagochiEditorBridge(dir);bridge.Poll(roster,true);var snapshot=JsonNode.Parse(File.ReadAllText(Path.Combine(dir,"tamagochi-editor-state.json")))!;
            File.WriteAllText(Path.Combine(dir,"tamagochi-editor-request.json"),new JsonObject{["session"]=snapshot["session"]!.DeepClone(),["id"]="shell-preservation",["target"]="main",["patch"]=new JsonObject{["Fullness"]=77}}.ToJsonString());
            var update=bridge.Poll(roster,true);
            check(update!=null && update.Fullness==77 && JsonSerializer.Serialize(update.GardenEggShells)==JsonSerializer.Serialize(loaded.GardenEggShells),"ordinary editor edits preserve independent garden shell objects");
        }
        finally{Directory.Delete(dir,true);}
    }
}
