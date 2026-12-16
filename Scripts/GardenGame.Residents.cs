using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public partial class GardenGame
{
    // U.8.5г: the petting session belongs to the petted Chao (its layer); the hands only point at it.
    private void UpdatePetSession(float dt)
    {
        if (pettedChao is not {} chao) return;
        if (!chao.Autonomy.Touch.Active) { EndPetSession(); return; }
        chao.PetHoldElapsed+=dt;
        chao.Autonomy.Touch.Held=Held(Key.F) && MovementAxes().IsZeroApprox() && player.Position.DistanceTo(chao.Body.Position)<1.8f;
        pettingTime=.95f-Mathf.PosMod(chao.PetHoldElapsed,.90f);
    }

    private void EndPetSession()
    {
        if (pettedChao!=null) pettedChao.PetSession=false;
        pettedChao=null; pettingTime=0;
    }

    // The Chao the free hands can pet: the nearest one that can be petted (one rule for every Chao).
    private ChaoInteractionLayer? PettableChao() => HandsFreeToPet() ? GardenChao()
        .Where(chao=>chao.CanPet && !GardenSocialUses(chao.Body) && player.Position.DistanceTo(chao.Body.Position)<1.65f)
        .OrderBy(chao=>chao.Body.Position.DistanceSquaredTo(player.Position)).FirstOrDefault() : null;
    private bool HandsFreeToPet() => !racing && heldChao==null && heldShell==null && heldFruit==null && heldAnimal==null && heldToy==null;

    private void PetFriend()
    {
        if (pettedChao!=null) return;
        // Petting the Chao that is eating the gift stops the meal (no petting bonus).
        var meal=eatTime>0 && heldFruit!=null ? offeredChao : null;
        if (meal!=null)
        {
            if (player.Position.DistanceTo(meal.Body.Position)>1.65f || GardenArt.IsPondWater(meal.Body.Position)) return;
            heldFruit!.Place(meal.Body.Position+meal.Body.Basis.Z*.55f+Vector3.Up*.18f);
            heldFruit=null; eatTime=offerTime=thinkTime=0; FinishOffer();
        }
        var chao=meal ?? PettableChao();
        if (chao==null) return;
        Face(chao.Body.Position); chao.Pet(meal!=null);
        pettedChao=chao; chao.PetSession=true; chao.PetHoldElapsed=0; pettingTime=.95f;
        Notify(meal!=null ? $"{NameOf(chao)} did not want the meal interrupted." : $"{NameOf(chao)} enjoyed being petted."); Save();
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
        if (zone!=GardenZone.Garden) return;
        foreach (var egg in pet.GardenEggs)
            AddResidentNode(egg,GardenArt.RelocateFromRear(new(egg.X,egg.Y,egg.Z)));
    }

    // FIX.U7B: the one way a resident's node enters the world, for every source (garden entry, the
    // Chao Editor, a laid egg). Only the garden builds resident nodes; in any other zone the record
    // waits in PetState.GardenEggs (the expedition roster reads the same list) and gets its node at
    // the next garden entry. A new node is placed through the shared set-down contract once the
    // physics space has seen it: a saved spot inside the world's geometry (found in a real save: a
    // rock pocket of the pond floor, the Chao invisible under the water) moves to the nearest valid
    // point, else to its slot's home spot. A valid spot is kept exactly as saved.
    private readonly List<(GardenEgg Node,int Frames)> residentsToPlace=new();
    internal readonly List<string> ResidentPlacements=new();
    private GardenEgg? AddResidentNode(GardenEggState record,Vector3 position)
    {
        if (zone!=GardenZone.Garden) return null;
        var node=new GardenEgg { Data=record,Position=position,BedSpaces=bedSpaces,IslandSpaces=islandSpaces,Courtship=courtship };
        world.AddChild(node);
        residentsToPlace.Add((node,2));
        return node;
    }
    private static Vector3 ResidentHome(PetState owner,GardenEggState record)
    {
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
            var space=GetWorld3D().DirectSpaceState;var size=ChaoBodySize.Of(node);var area=new GardenSetDownArea(this);
            if (ChaoSetDown.Check(space,size,node.Position,area,exclude,System.Array.Empty<ChaoSetDown.Other>(),out _)==null) continue;
            var placed=ChaoSetDown.Choose(space,size,node.Position,area,exclude,System.Array.Empty<ChaoSetDown.Other>(),ResidentHome(pet,node.Data));
            ResidentPlacements.Add($"{node.Data.Id} {node.Data.Color}: {node.Position} -> {placed.Point} ({placed.Reason.Replace("set down at the player's spot","the slot's home spot").Replace("player's spot","slot's home spot")})");
            GD.Print("Resident placement: "+ResidentPlacements[^1]);
            node.Position=placed.Point; node.ResetPhysicsInterpolation(); node.Motion.Reset();
            node.Data.X=placed.Point.X; node.Data.Y=placed.Point.Y; node.Data.Z=placed.Point.Z;
        }
    }

    // U.8.5в: the Chao the hands can take: one that acts or an egg (not a cocoon), not in flight, paired
    // or in the machine, within reach (an egg a little farther). The same rule for every Chao.
    private ChaoInteractionLayer? NearbyChao() => GardenChao().Where(chao=>!chao.InMachine)
        .Where(chao=>(chao.State?.CanAct==true || !chao.Hatched) && !chao.InFlight && !courtship.IsPaired(chao.Body) &&
            player.Position.DistanceTo(chao.Body.Position)<(chao.Hatched ? 2.2f : 2.6f))
        .OrderBy(chao=>player.Position.DistanceSquaredTo(chao.Body.Position)).FirstOrDefault();

    private static Vector3 MachineRest => ZoneArt.ChaoMachine+Vector3.Up*.22f;

    private void UpdateMachineLoad(float dt)
    {
        if (zone!=GardenZone.Garden) return;
        var hatch=world.GetNodeOrNull<Node3D>("MachineHatch");
        if (hatch==null) return;
        if (machineLoad<=0 && !machineOpen && !machineOpening && !pickingItem &&
            heldChao is {Hatched:true,State.CanAct:true} &&
            player.Position.Y>=.09f && player.Position.Y<.27f &&
            FlatDistance(player.Position,ZoneArt.MachineStep)<.53f)
        {
            machineLoad=.90f;
            machineThrowStarted=false;
            Face(ZoneArt.ChaoMachine);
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
        Face(ZoneArt.ChaoMachine);
        machineLoad=Math.Max(0,machineLoad-dt);
        hatch.Rotation=new(Mathf.MoveToward(hatch.Rotation.X,1.68f,dt*5),0,0);
        if (machineLoad>.52f) return;
        if (!machineThrowStarted)
        {
            machineThrowStarted=true;
            machineTossStart=heldChao?.Body.Position ?? friend.Position;
        }
        float t=1-machineLoad/.52f;
        Vector3 at=machineTossStart.Lerp(MachineRest,t)+Vector3.Up*(Mathf.Sin(t*Mathf.Pi)*.34f);
        if (heldChao!=null) heldChao.Body.Position=at;
        if (machineLoad>0) return;
        // U.8.5в: the machine takes the held Chao out of the hands (the main one too).
        if (heldChao is {State:not null} chao)
        {
            heldChao=null;
            chao.LeaveHands("machine");
            chao.ParkAt(MachineRest); OpenMachine(chao);
        }
    }

    private bool CanOpenEmptyMachine() => zone==GardenZone.Garden && heldChao==null &&
        heldShell==null && heldFruit==null && heldAnimal==null && heldToy==null &&
        FlatDistance(player.Position,ZoneArt.MachineStep)<1.45f;

    // U.8.5г: the machine freezes the Chao it holds (the layer's state, the same for every Chao).
    private void OpenMachine(ChaoInteractionLayer? chao)
    {
        machineChao=chao; if (chao!=null) chao.InMachine=true; machineOpening=true;
        machineTitle.Text=$"CHAO MACHINE · {machinePet?.Name ?? "No Chao"}";
        renameInput.Text=machinePet?.Name ?? "";
        renameButton.Disabled=renameApply.Disabled=machinePet==null;
        renameInput.Hide(); renameApply.Hide();
    }

    private void RenameChao(string requested)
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
        if (machineChao is {} chao) { chao.InMachine=false; chao.ParkAt(ZoneArt.ChaoMachine+Vector3.Back*2.50f); }
        machineChao=null;
        machinePanel.Hide();
        Save();
    }

    private void UpdateEggs(float dt)
    {
        recentCardTime=Math.Max(0,recentCardTime-dt);
        if (zone!=GardenZone.Garden) return;
        PlaceNewResidents();
        GardenPhysiology.BeginStep();
        try
        {
        foreach (var egg in GardenResidents)
        {
            egg.GardenPhysiology=GardenPhysiology;
            if (egg.Layer.InMachine) { egg.Layer.StepFrozen(dt); continue; } // U.8.5г: as the main Chao in the machine
            if ((GardenSocialUses(egg)))
            { if(egg.Wander.CurrentGoal.HasValue)egg.Wander.ClearRoute("social action"); egg.Chao?.Physiology.Step(GardenPhysiology,dt); egg.PrepareActivityFrame(dt); continue; }
            if (egg.Layer==heldChao) { HoldInHands(egg.Layer,dt); continue; }
            bool wasHatched=egg.Data.Hatched;
            bool changed=egg.Advance(dt,FruitSlots(),fruitCarrier:FruitCarrier,wateringCan:CanInGarden,extraToys:GardenToys);
            if (egg.LastStep.Upset) TellBump(egg.Layer); // U.8.5в: told for every Chao
            if (!changed) continue;
            if (!wasHatched && egg.Data.Hatched)
            {
                recentHatch=egg;
                recentCardTime=8;
                Notify("The shell cracked. A new Chao hatched!");
            }
            Save();
        }
        }
        // The garden context is lent for this loop only: a resident driven directly afterwards (a
        // check) takes a standalone step instead of being refused as a duplicate.
        finally { foreach (var egg in GardenResidents) egg.GardenPhysiology=null; }
    }

    private IReadOnlyList<ChaoIntroductions.Candidate> BallParticipants()
    {
        var result=new List<ChaoIntroductions.Candidate>();
        if (friend.Visible && !carrying && !moriInFlight && !sleeping) result.Add(new("main",friend,friendArt,pet));
        foreach (var egg in GardenResidents)
            if (egg!=heldEgg && egg.Data.Hatched && egg.Chao is {} state)
                result.Add(new(egg.Data.Id,egg,egg.Art,state));
        return result;
    }

    private IReadOnlyList<ChaoIntroductions.Candidate> SocialCandidates() => SocialCandidates(false);
    private void PauseForSocial(ChaoIntroductions.Candidate candidate)
    {
        if (IndividualActionFor(candidate.Actor)?.Lifecycle.Current is { SharedSessionId: not null, Outcome: null })
            return;
        AdapterFor(candidate.Actor).ReserveSocial();
        if(candidate.Actor is GardenEgg egg) egg.PauseForSocial();
        else { moriInterests.Cancel(friend,friendArt); moriLeisure.Cancel(friendArt); ImportedChao.ClearActionPause(friendArt); }
    }
    private IReadOnlyList<ChaoIntroductions.Candidate> SocialCandidates(bool forPlay,bool respectCoordinator=true,bool includeCasual=false)
    {
        var candidates=new List<ChaoIntroductions.Candidate>();
        if (racing || machineOpen || machineOpening || machineLoad>0) return candidates;
        bool mainFree=(includeCasual || !casualSocial.Uses(friend) && !companionWalk.Uses(friend) && !sharedRest.Uses(friend)) && !moriRising.Active && !moriTouch.Active && !ImportedChao.Pausing(friendArt) && !ballGame.Uses(friend) && !musicGroup.Uses(friend) && !introductions.Uses(friend) && friend.Visible && pet.CanAct && !carrying && !sleeping && !moriInFlight &&
            !moriDistress.Busy && !moriRest.Requested && !moriIslandNap.IsVisiting && !moriPillar.Active &&
            (!moriInterests.Busy || forPlay && moriInterests.CanPauseForSocial) &&
            (!moriLeisure.Active || forPlay && moriLeisure.CanPauseForSocial) && !moriFruitReaction.Busy && !swimmingTrip && !chaoMotion.Airborne &&
            !chaoMotion.Recovering && !chaoMotion.LeavingPond && !chaoMotion.OnCliffRoute && callTime<=0 &&
            pettingTime<=0 && releasePose<=0 && !GardenArt.IsPondWater(friend.Position) &&
            offeredChao!=MainLayer;
        if (mainFree && CanSocializeHere(friend))
            candidates.Add(new("main",friend,friendArt,pet));
        foreach (var egg in GardenResidents)
            if ((includeCasual || !casualSocial.Uses(egg) && !companionWalk.Uses(egg) && !sharedRest.Uses(egg)) && !ballGame.Uses(egg) && !musicGroup.Uses(egg) && !introductions.Uses(egg) && egg!=heldEgg && !egg.Layer.InMachine && egg.Layer!=offeredChao && (forPlay ? egg.CanJoinPlay : egg.CanSocialize) && !ImportedChao.Pausing(egg.Art) && CanSocializeHere(egg))
                candidates.Add(new(egg.Data.Id,egg,egg.Art,egg.Chao!));
        return respectCoordinator ? candidates.Where(SocialLeaseable).ToArray() : candidates;
    }

    private bool CanSocializeHere(CharacterBody3D actor) =>
        !courtship.IsBlooming(actor) && !courtship.IsPaired(actor) && CanInGarden?.IsUsing(actor)!=true &&
        !GardenToys.Any(toy=>toy.PlayedBy(actor)) &&
        actor.MoveAndCollide(Vector3.Down*.14f,testOnly:true) is { } floor && floor.GetNormal().Y>.65f;

    private void PairChao(CharacterBody3D a,CharacterBody3D b)
    {
        string Id(CharacterBody3D actor) => actor is GardenEgg egg ? egg.Data.Id : "main";
        // Courtship stays a player-arranged animation (no lifecycle slot), but the relationship it
        // leaves is the shared semantic event with the same values.
        PetState? State(CharacterBody3D actor) => actor is GardenEgg egg ? egg.Chao : pet;
        ChaoSocial.BecamePartners(pet,Id(a),Id(b),"courtship-"+Id(a)+"-"+Id(b)+"-"+pet.History.Seconds.ToString("R",System.Globalization.CultureInfo.InvariantCulture),State(a),State(b));
    }
}
