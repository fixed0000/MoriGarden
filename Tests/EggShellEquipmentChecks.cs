using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Collections.Generic;
using Mori;

internal static class EggShellEquipmentChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var p=new PetState{Intelligence=30,Joy=50};p.EnsurePersonalityTree();
        var pair=new GardenEggShellState{Id=Guid.NewGuid().ToString("N"),Bottom=new(1,0,2),Top=new(2,0,2)};
        p.GardenEggShells.Add(pair);
        check(pair.Lower==null && pair.Upper==null && pair.Half(true).OwnerId==null,"legacy pair remains free without a viewing mutation");
        check(Math.Abs(pair.Half(false).Position.Y-.215f)<.0001,"legacy lower ground anchor converts to rigid-body origin");
        check(TamagochiShellPolicy.WearChance(p)>0 && TamagochiShellPolicy.WearChance(p)<1,"eligible Tamagochi may accept or refuse");
        p.Intelligence=29;check(TamagochiShellPolicy.WearChance(p)==0,"Intelligence threshold prevents ineligible dressing");p.Intelligence=30;
        p.Personality!.Curious=100;p.Personality.Carefree=100;double eager=TamagochiShellPolicy.WearChance(p);
        p.Personality.Curious=-100;p.Personality.Carefree=-100;
        check(eager>TamagochiShellPolicy.WearChance(p),"existing personality affects willingness without a new stat");
        p.GardenSeconds=15000;
        pair.Upper=new(){OwnerId="main",WornAtSeconds=1000,Position=new(2,.4f,2)};
        pair.Lower=new(){OwnerId="main",WornAtSeconds=14000,Position=new(1,.3f,2)};
        check(!TamagochiShellPolicy.CanRemove(pair.Upper,p.GardenSeconds) && TamagochiShellPolicy.CanRemove(pair.Lower,p.GardenSeconds),"each half has an independent removal window");
        check(TamagochiShellPolicy.CanRemove(pair.Upper,11799.99) && !TamagochiShellPolicy.CanRemove(pair.Upper,11800),"three active-hour boundary is exact");
        check(!TamagochiShellPolicy.CanRemove(pair.Upper,double.NaN) && !TamagochiShellPolicy.CanRemove(pair.Upper,999),"invalid or reversed time never unlocks removal");
        check(TamagochiShellPolicy.CanRemove(pair.Upper,1200,300) && !TamagochiShellPolicy.CanRemove(pair.Upper,1300,300),"removal period is configurable");
        p.Validate();string before=JsonSerializer.Serialize(p);TamagochiShellPolicy.WearChance(p);TamagochiShellPolicy.CanRemove(pair.Lower,15000);
        check(JsonSerializer.Serialize(p)==before,"policy never mutates personality, statistics or memories");
        var dir=Path.Combine(Path.GetTempPath(),"MoriShells-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);string path=Path.Combine(dir,"pet.json");
        try
        {
            SaveStore.Save(path,p);var loaded=SaveStore.Load(path,out _);var h=loaded.GardenEggShells.Single();
            check(h.Upper!.OwnerId=="main" && h.Lower!.OwnerId=="main" && h.Upper.WornAtSeconds==1000 && h.Lower.WornAtSeconds==14000,"canonical save round-trips both worn halves and separate times");
            check(h.Upper.Position==pair.Upper.Position && h.Lower!.Position==pair.Lower.Position,"world poses survive save/load");
            var roster=new Dictionary<string,PetState>{{"main",loaded}};var bridge=new TamagochiEditorBridge(dir);bridge.Poll(roster,true);
            var snapshot=JsonNode.Parse(File.ReadAllText(Path.Combine(dir,"tamagochi-editor-state.json")))!;
            File.WriteAllText(Path.Combine(dir,"tamagochi-editor-request.json"),new JsonObject{["session"]=snapshot["session"]!.DeepClone(),["id"]="worn-shell-preservation",["target"]="main",["patch"]=new JsonObject{["Fullness"]=77}}.ToJsonString());
            var edited=bridge.Poll(roster,true);
            check(edited?.Fullness==77 && JsonSerializer.Serialize(edited.GardenEggShells)==JsonSerializer.Serialize(loaded.GardenEggShells),"real Tamagochi Editor patch preserves both equipped halves, owners and times");
            string disk=File.ReadAllText(path);p.GardenEggShells.Add(new(){Id=Guid.NewGuid().ToString("N"),Upper=new(){OwnerId="main",WornAtSeconds=1000}});
            bool refused=false;try{SaveStore.Save(path,p);}catch{refused=true;}
            check(refused && File.ReadAllText(path)==disk,"duplicate equipped slot refuses overwriting the saved garden");p.GardenEggShells.RemoveAt(1);
            pair.Upper.OwnerId="missing";refused=false;try{SaveStore.Save(path,p);}catch{refused=true;}
            check(refused && File.ReadAllText(path)==disk,"unknown owner cannot erase or orphan a shell on save");pair.Upper.OwnerId="main";
            pair.Upper.WornAtSeconds=double.NaN;refused=false;try{SaveStore.Save(path,p);}catch{refused=true;}
            check(refused && File.ReadAllText(path)==disk,"invalid timestamp preserves original file");
        }
        finally{foreach(var f in Directory.GetFiles(dir))File.Delete(f);Directory.Delete(dir);}
    }
}
