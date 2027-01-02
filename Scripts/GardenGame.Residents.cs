using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public partial class GardenGame
{
    // U.8.5г: the petting session belongs to the petted Tamagochi (its layer); the hands only point at it.
    private void UpdatePetSession(float dt)
    {
        if (pettedTamagochi is not {} tamagochi) return;
        if (!tamagochi.Autonomy.Touch.Active) { EndPetSession(); return; }
        tamagochi.PetHoldElapsed+=dt;
        tamagochi.Autonomy.Touch.Held=Held(Key.F) && (Camping || MovementAxes().IsZeroApprox()) && player.Position.DistanceTo(tamagochi.Body.Position)<1.8f;
        pettingTime=.95f-Mathf.PosMod(tamagochi.PetHoldElapsed,.90f);
    }

    private void EndPetSession()
    {
        if (pettedTamagochi!=null) pettedTamagochi.PetSession=false;
        pettedTamagochi=null; pettingTime=0;
    }

    // The Tamagochi the free hands can pet: the nearest one that can be petted (one rule for every Tamagochi).
    private TamagochiInteractionLayer? PettableTamagochi() => HandsFreeToPet() ? PlayerCareTamagochi()
        .Where(tamagochi=>tamagochi.CanPet && !GardenSocialUses(tamagochi.Body) && player.Position.DistanceTo(tamagochi.Body.Position)<1.65f)
        .OrderBy(tamagochi=>tamagochi.Body.Position.DistanceSquaredTo(player.Position)).FirstOrDefault() : null;
    private bool HandsFreeToPet() => !racing && !HandsHoldTamagochi && heldShell==null && heldFruit==null && heldAnimal==null && heldToy==null;

    private void PetFriend(TamagochiInteractionLayer? chosen=null)
    {
        if (pettedTamagochi!=null) return;
        // Petting the Tamagochi that is eating the gift stops the meal (no petting bonus).
        var meal=eatTime>0 && heldFruit!=null ? offeredTamagochi : null;
        if (meal!=null)
        {
            if (player.Position.DistanceTo(meal.Body.Position)>1.65f || meal.InWaterForOffer) return;
            heldFruit!.Place(meal.Body.Position+meal.Body.Basis.Z*.55f+Vector3.Up*.18f);
            heldFruit=null; eatTime=offerTime=thinkTime=0; FinishOffer();
        }
        var tamagochi=meal ?? chosen ?? PettableTamagochi();
        if (tamagochi==null) return;
        bool wary=tamagochi.State!.WaryOf();
        Face(tamagochi.Body.Position); tamagochi.Pet(meal!=null);
        pettedTamagochi=tamagochi; tamagochi.PetSession=true; tamagochi.PetHoldElapsed=0; pettingTime=.95f;
        Notify(meal!=null ? $"{NameOf(tamagochi)} did not want the meal interrupted." : wary ? $"{NameOf(tamagochi)} is wary of you, but held still." : $"{NameOf(tamagochi)} enjoyed being petted."); Save();
    }

    private TrainingAnimal? NearbyAnimal() => zone == GardenZone.Garden
        ? GardenAnimals.Where(animal =>
            animal.Available && FlatDistance(player.Position,animal.Position)<1.65f)
            .OrderBy(animal=>player.Position.DistanceSquaredTo(animal.Position)).FirstOrDefault()
        : null;

    private void PopulateEggs()
    {
        if (testMode && zone==GardenZone.Garden)
            for (int i=0;i<3;i++)
                world.AddChild(new FruitTree { IsFeeder=true,Position=new(-5.46f+i*.46f,.37f,4) });
        if (!LivingGarden) return;
        if(zone==GardenZone.Village)
        {
            foreach(var local in TamagochiVillage.Residents(pet))
                AddResidentNode(local, VillageArt.Keep(new(local.X, 0, local.Z)));
            world.GetNode<VillageCaretaker>("TamagochiVillage/VillageCaretaker").Watch(GardenResidents);
            return;
        }
        foreach (var egg in pet.GardenEggs)
            if (LivesHere(egg) && !TamagochiAcademy.AtSchool(pet,egg.Id)) // G.3A: a pupil has no garden body until collected
                AddResidentNode(egg,zone==GardenZone.MarbleIsle ? MarbleIsle.Keep(new(egg.X,0,egg.Z),strict:true) : GardenArt.RelocateFromRear(new(egg.X,egg.Y,egg.Z)));
    }

    // FIX.U7B: the one way a resident's node enters the world, for every source (garden entry, the
    // Tamagochi Editor, a laid egg). Only the garden builds resident nodes; in any other zone the record
    // waits in PetState.GardenEggs (the expedition roster reads the same list) and gets its node at
    // the next garden entry. A new node is placed through the shared set-down contract once the
    // physics space has seen it: a saved spot inside the world's geometry (found in a real save: a
    // rock pocket of the pond floor, the Tamagochi invisible under the water) moves to the nearest valid
    // point, else to its slot's home spot. A valid spot is kept exactly as saved.
    private readonly List<(GardenEgg Node,int Frames)> residentsToPlace=new();
    internal readonly List<string> ResidentPlacements=new();
    private GardenEgg? AddResidentNode(GardenEggState record,Vector3 position)
    {
        if (!LivingGarden) return null;
        var node=new GardenEgg { Data=record,Position=position,BedSpaces=bedSpaces,IslandSpaces=islandSpaces,Courtship=courtship };
        world.AddChild(node);
        residentsToPlace.Add((node,2));
        return node;
    }
    // Each residential area supplies its own roster.
    private bool LivingGarden=>zone is GardenZone.Garden or GardenZone.MarbleIsle or GardenZone.Village;
    private bool LivesHere(GardenEggState record)=>record.Home==(zone==GardenZone.MarbleIsle ? WorldCatalog.Isle : null);
    private static Vector3 ResidentHome(PetState owner,GardenEggState record)
    {
        if(TamagochiVillage.Homes.FirstOrDefault(home=>home.Id==record.Id) is {} villageHome)
            return WorldTravel.Point(TamagochiVillage.Threshold(villageHome));
        if(MarbleIsle.Here){float turn=.35f+(record.Slot ?? Math.Max(0,owner.GardenEggs.IndexOf(record)))*.52f;return new(MathF.Sin(turn)*8.7f,0,MathF.Cos(turn)*8.7f);}
        int slot=record.Slot ?? Math.Max(0,owner.GardenEggs.IndexOf(record));
        return new(-2-(slot%4)*.85f,0,6+(slot/4)*.95f);
    }
    private void PlaceNewResidents()
    {
        for (int i=residentsToPlace.Count-1;i>=0;i--)
        {
            var (node,frames)=residentsToPlace[i];
            if (frames>0) { residentsToPlace[i]=(node,frames-1); continue; }
            residentsToPlace.RemoveAt(i);
            if (!IsInstanceValid(node) || !node.IsInsideTree() || node==heldEgg || node.IsCarried || node.InFlight) continue;
            var exclude=new Godot.Collections.Array<Rid>{player.GetRid(),node.GetRid()};
            var space=GetWorld3D().DirectSpaceState;var size=TamagochiBodySize.Of(node);var area=new GardenSetDownArea(this);
            if (TamagochiSetDown.Check(space,size,node.Position,area,exclude,System.Array.Empty<TamagochiSetDown.Other>(),out _)==null) continue;
            var placed=TamagochiSetDown.Choose(space,size,node.Position,area,exclude,System.Array.Empty<TamagochiSetDown.Other>(),ResidentHome(pet,node.Data));
            ResidentPlacements.Add($"{node.Data.Id} {node.Data.Color}: {node.Position} -> {placed.Point} ({placed.Reason.Replace("set down at the player's spot","the slot's home spot").Replace("player's spot","slot's home spot")})");
            GD.Print("Resident placement: "+ResidentPlacements[^1]);
            node.Position=placed.Point; node.ResetPhysicsInterpolation(); node.Motion.Reset();
            node.Data.X=placed.Point.X; node.Data.Y=placed.Point.Y; node.Data.Z=placed.Point.Z;
        }
    }

    // U.8.5в: the Tamagochi the hands can take: one that acts or an egg (not a cocoon), not in flight, paired
    // or in the machine, within reach (an egg a little farther). The same rule for every Tamagochi.
    private TamagochiInteractionLayer? NearbyTamagochi() => GardenTamagochi().Where(tamagochi=>!TamagochiVillage.Owns(tamagochi.Id) && !tamagochi.InMachine && tamagochi.Handoff==null)
        .Where(tamagochi=>(tamagochi.State?.CanAct==true || !tamagochi.Hatched) && !tamagochi.InFlight && !courtship.IsPaired(tamagochi.Body) &&
            player.Position.DistanceTo(tamagochi.Body.Position)<(tamagochi.Hatched ? 2.2f : 2.6f))
        .OrderBy(tamagochi=>player.Position.DistanceSquaredTo(tamagochi.Body.Position)).FirstOrDefault();

    private static Vector3 MachineRest => ZoneArt.TamagochiMachine+Vector3.Up*.22f;

    private void UpdateMachineLoad(float dt)
    {
        if (zone!=GardenZone.Garden) return;
        var hatch=world.GetNodeOrNull<Node3D>("MachineHatch");
        if (hatch==null) return;
        if (machineLoad<=0 && !machineOpen && !machineOpening && !pickingItem &&
            heldTamagochi is {Hatched:true,State.CanAct:true} &&
            player.Position.Y>=.09f && player.Position.Y<.27f &&
            FlatDistance(player.Position,ZoneArt.MachineStep)<.53f)
        {
            machineLoad=.90f;
            machineThrowStarted=false;
            Face(ZoneArt.TamagochiMachine);
        }
        if (machineLoad<=0)
        {
            hatch.Rotation=new(Mathf.MoveToward(hatch.Rotation.X,machineOpen || machineOpening ? 1.68f : 0,dt*6),0,0);
            if (machineOpening && Mathf.IsEqualApprox(hatch.Rotation.X,1.68f))
            {
                machineOpening=false;
                machineOpen=true;
                machinePanel.Show();
                machineChime.Play();
            }
            return;
        }
        Face(ZoneArt.TamagochiMachine);
        machineLoad=Math.Max(0,machineLoad-dt);
        hatch.Rotation=new(Mathf.MoveToward(hatch.Rotation.X,1.68f,dt*5),0,0);
        if (machineLoad>.52f) return;
        if (!machineThrowStarted)
        {
            machineThrowStarted=true;
            machineTossStart=heldTamagochi?.Body.Position ?? friend.Position;
        }
        float t=1-machineLoad/.52f;
        Vector3 at=machineTossStart.Lerp(MachineRest,t)+Vector3.Up*(Mathf.Sin(t*Mathf.Pi)*.34f);
        if (heldTamagochi!=null) heldTamagochi.Body.Position=at;
        if (machineLoad>0) return;
        // U.8.5в: the machine takes the held Tamagochi out of the hands (the main one too).
        if (heldTamagochi is {State:not null} tamagochi)
        {
            heldTamagochi=null;
            tamagochi.LeaveHands("machine");
            tamagochi.ParkAt(MachineRest); OpenMachine(tamagochi);
        }
    }

    private bool CanOpenEmptyMachine() => zone==GardenZone.Garden && heldTamagochi==null &&
        heldShell==null && heldFruit==null && heldAnimal==null && heldToy==null &&
        FlatDistance(player.Position,ZoneArt.MachineStep)<1.45f;

    // U.8.5г: the machine freezes the Tamagochi it holds (the layer's state, the same for every Tamagochi).
    private void OpenMachine(TamagochiInteractionLayer? tamagochi)
    {
        machineTamagochi=tamagochi; if (tamagochi!=null) tamagochi.InMachine=true; machineOpening=true;
        machineTitle.Text=$"TAMAGOCHI MACHINE · {machinePet?.Name ?? "No Tamagochi"}";
        renameInput.Text=machinePet?.Name ?? "";
        renameButton.Disabled=renameApply.Disabled=machinePet==null;
        renameInput.Hide(); renameApply.Hide();
    }

    private void RenameTamagochi(string requested)
    {
        if (machinePet==null) return;
        string name=requested.Trim();
        if (name.Length==0) return;
        machinePet.Name=name.Length>18 ? name[..18] : name;
        Save();
        Notify($"Name saved: {machinePet.Name}");
        CloseMachine();
    }

    private void CloseMachine()
    {
        machineOpen=machineOpening=false;
        if (machineTamagochi is {} tamagochi) { tamagochi.InMachine=false; tamagochi.ParkAt(ZoneArt.TamagochiMachine+Vector3.Back*2.50f); }
        machineTamagochi=null;
        machinePanel.Hide();
        Save();
    }

    private void UpdateEggs(float dt)
    {
        recentCardTime=Math.Max(0,recentCardTime-dt);
        if (!LivingGarden)
        {
            // G.3A: outside the garden a resident only rides in the player's arms (plaza, academy).
            foreach (var egg in GardenResidents) StepTamagochi(egg.Layer,dt);
            return;
        }
        PlaceNewResidents();
        GardenPhysiology.BeginStep();
        try
        {
        foreach (var egg in GardenResidents)
        {
            egg.GardenPhysiology=GardenPhysiology;
            StepTamagochi(egg.Layer,dt); // U.8.5ж: the same frame as the main Tamagochi
        }
        }
        // The garden context is lent for this loop only: a resident driven directly afterwards (a
        // check) takes a standalone step instead of being refused as a duplicate.
        finally { foreach (var egg in GardenResidents) egg.GardenPhysiology=null; }
    }

    private IReadOnlyList<TamagochiIntroductions.Candidate> BallParticipants()
    {
        var result=new List<TamagochiIntroductions.Candidate>();
        foreach (var tamagochi in GardenTamagochi()) // U.8.5з: one rule for every Tamagochi
            if (tamagochi!=heldTamagochi && !tamagochi.Held && tamagochi.Hatched && !tamagochi.InFlight && !tamagochi.Asleep && tamagochi.State is {} state)
                result.Add(new(tamagochi.Id,tamagochi.Body,tamagochi.Art,state));
        return result;
    }

    private IReadOnlyList<TamagochiIntroductions.Candidate> SocialCandidates() => SocialCandidates(false);
    private void PauseForSocial(TamagochiIntroductions.Candidate candidate)
    {
        if (IndividualActionFor(candidate.Actor)?.Lifecycle.Current is { SharedSessionId: not null, Outcome: null })
            return;
        AdapterFor(candidate.Actor).ReserveSocial();
        LayerOf(candidate.Actor)?.PauseForSocial();
    }
    private IReadOnlyList<TamagochiIntroductions.Candidate> SocialCandidates(bool forPlay,bool respectCoordinator=true,bool includeCasual=false)
    {
        var candidates=new List<TamagochiIntroductions.Candidate>();
        if (racing || machineOpen || machineOpening || machineLoad>0) return candidates;
        // U.8.5з: one rule for every Tamagochi of the area (the main Tamagochi's old conditions and the resident's
        // together): free of shared sessions and the player's hands, ready by its layer, on firm ground.
        foreach (var tamagochi in GardenTamagochi())
        {
            var body=tamagochi.Body;
            if ((includeCasual || !casualSocial.Uses(body) && !tag.Uses(body) && !together.Uses(body) && !conflicts.Uses(body) && !companionWalk.Uses(body) && !sharedRest.Uses(body) && !care.Uses(body)) &&
                !ballGame.Uses(body) && !musicGroup.Uses(body) && !introductions.Uses(body) &&
                tamagochi!=heldTamagochi && !tamagochi.InMachine && tamagochi!=offeredTamagochi && tamagochi.SocialReady(forPlay) && !ImportedTamagochi.Pausing(tamagochi.Art) &&
                !tamagochi.Asleep && !tamagochi.InFlight && !tamagochi.Distress.Busy && !tamagochi.Autonomy.SwimPlanned &&
                pettingTime<=0 && releasePose<=0 && CanSocializeHere(body))
                candidates.Add(new(tamagochi.Id,body,tamagochi.Art,tamagochi.State!));
        }
        return respectCoordinator ? candidates.Where(SocialLeaseable).ToArray() : candidates;
    }

    private bool CanSocializeHere(CharacterBody3D actor) =>
        !courtship.IsBlooming(actor) && !courtship.IsPaired(actor) && CanInGarden?.IsUsing(actor)!=true &&
        !GardenToys.Any(toy=>toy.PlayedBy(actor)) &&
        // A lateral collision during pursuit can be returned before the supporting floor.
        (tag.Uses(actor) || conflicts.Uses(actor) ? GardenActivityAdapter.SafeRestFloor(actor) :
            actor.MoveAndCollide(Vector3.Down*.14f,testOnly:true) is { } floor && floor.GetNormal().Y>.65f);

    private void PairTamagochi(CharacterBody3D a,CharacterBody3D b)
    {
        string Id(CharacterBody3D actor) => actor is GardenEgg egg ? egg.Data.Id : "main";
        // Courtship stays a player-arranged animation (no lifecycle slot), but the relationship it
        // leaves is the shared semantic event with the same values.
        PetState? State(CharacterBody3D actor) => actor is GardenEgg egg ? egg.Tamagochi : pet;
        TamagochiSocial.BecamePartners(pet,Id(a),Id(b),"courtship-"+Id(a)+"-"+Id(b)+"-"+pet.History.Seconds.ToString("R",System.Globalization.CultureInfo.InvariantCulture),State(a),State(b));
    }
}
