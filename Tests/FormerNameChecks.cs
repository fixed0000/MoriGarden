using System;
using System.IO;
using System.Linq;
using Mori;

// Gardens saved before the Pets were called Tamagochi open with every Pet, place and memory in them.
internal static class FormerNameChecks
{
    private const string Was="Ch\u0061o",was="ch\u0061o";
    private static PetState Resident(PetState garden)=>garden.GardenEggs.Single(e=>e.Id=="old-one").Tamagochi!;
    internal static void Run(Action<bool,string> check)
    {
        var garden=new PetState{Name="White Tamagochi"};garden.GardenEggs.Clear();garden.GardenEggs.Add(new(){Id="old-one",Hatched=true,Color="Black",Tamagochi=new PetState{Name="Black Tamagochi",Swim=321}});
        Resident(garden).History.Record(TamagochiMemoryKind.Pleasant,"tamagochi-academy","garden","Visited Tamagochi Academy.",.5f,.5f);
        string folder=Path.Combine(Path.GetTempPath(),"MoriFormerNames-"+Guid.NewGuid()),file=Path.Combine(folder,"pet.json");
        try
        {
            SaveStore.Save(file,garden);string old=File.ReadAllText(file).Replace("Tamagochi",Was).Replace("tamagochi",was);File.WriteAllText(file,old);
            check(old.Contains("\""+Was+"\"") && !old.Contains("Tamagochi"),"The record is one from before the new name");
            var read=SaveStore.Load(file,out string note);
            check(note=="" && read.Name=="White Tamagochi" && Resident(read) is {Name:"Black Tamagochi"} who && who.Swim==Resident(garden).Swim && who.Swim>0,
                $"A garden with the former names opens whole: note '{note}', {read.Name}, {Resident(read)?.Name}, swim {Resident(read)?.Swim}");
            check(Resident(read).History.Events.Single() is {Source:"tamagochi-academy",Description:"Visited Tamagochi Academy."},"Memories point to the renamed places");
            check(File.ReadAllText(file)==old,"Reading changes nothing in the file");SaveStore.Save(file,read);
            check(File.ReadAllText(file+".bak")==old && !File.ReadAllText(file).Contains(Was),"The first save keeps the old record as the backup");
            check(SaveStore.PresentNames("\"Name\":\""+Was+"s\"")=="\"Name\":\""+Was+"s\"","Another word stays what it is");
        }
        finally{if(Directory.Exists(folder))Directory.Delete(folder,true);}
    }
}
