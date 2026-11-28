using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;
public partial class GardenGame
{
    private string SlotPath(int index) => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(savePath)!,
        "slots",$"slot-{index+1:00}.json");

    private static bool SlotExists(string path) => System.IO.File.Exists(path) || System.IO.File.Exists(path+".bak");

    private int SelectedSlot => saveSlots.GetSelectedItems().FirstOrDefault();

    private void ShowSlotMenu(SlotMode mode)
    {
        slotMode=mode;
        if (mode!=SlotMode.Closed)
        {
            slotTitle.Text=mode==SlotMode.Save ? "SAVE GAME" : "LOAD GAME";
            slotAction.Text=mode==SlotMode.Save ? "Save to Slot" : "Load Slot";
            RefreshSaveSlots();
        }
        UpdateUi();
        if (mode!=SlotMode.Closed) saveSlots.GrabFocus();
    }

    private void RefreshSaveSlots()
    {
        int selected=SelectedSlot;
        saveSlots.Clear();
        for (int i=0;i<SaveSlotCount;i++)
        {
            string path=SlotPath(i);
            string summary=SlotExists(path) ? System.IO.File.GetLastWriteTime(
                System.IO.File.Exists(path) ? path : path+".bak").ToString("yyyy-MM-dd HH:mm") : "Empty";
            saveSlots.AddItem($"Slot {i+1:00}   ·   {summary}");
        }
        saveSlots.Select(selected);
        RefreshSlotButton();
    }

    private void RefreshSlotButton()
    {
        slotAction.Disabled=slotMode==SlotMode.Load && !SlotExists(SlotPath(SelectedSlot));
        slotMessage.Text="";
    }

    private void SaveToSlot()
    {
        int selected=SelectedSlot;
        CaptureGardenState();
        var snapshot=SaveStore.Snapshot(pet);
        var mori=friend.Visible ? friend.Position : petZonePosition;
        var at=player.Position;
        var trees=new Dictionary<Vector3,(float Growth,Vector3? GroundPosition,int Bites)[]>(fruitGrowth);
        if (zone==GardenZone.Garden)
            foreach (var tree in world.GetChildren().OfType<FruitTree>().Where(tree=>!tree.IsFeeder))
                trees[tree.Position]=tree.Slots.Select(slot=>slot.CaptureGrowth()).ToArray();
        var treeSaves=trees.Select(entry=>new GardenFruitSave(entry.Key.X,entry.Key.Z,entry.Value.Select(slot=>
            new GardenFruitSlotSave(slot.Growth,slot.Bites,slot.GroundPosition?.X,slot.GroundPosition?.Y,slot.GroundPosition?.Z))
            .ToArray())).ToArray();
        snapshot.ManualLocation=new((int)zone,(int)petZone,at.X,at.Y,at.Z,mori.X,mori.Y,mori.Z,treeSaves,
            zone==GardenZone.Expedition ? travel.ExpeditionArea : null);
        foreach (var actor in world.GetChildren().OfType<GardenEgg>())
        {
            var entry=snapshot.GardenEggs.FirstOrDefault(egg=>egg.Id==actor.Data.Id);
            if (entry==null || actor==heldEgg || actor.InFlight) continue;
            entry.X=actor.Position.X; entry.Y=actor.Position.Y; entry.Z=actor.Position.Z;
        }
        if (heldFruit is { SingleUse:true,Bites:0 } && eatTime<=0)
        {
            snapshot.AddFruit(heldFruit.Kind,1);
        }
        try
        {
            SaveStore.Save(SlotPath(selected),snapshot);
            RefreshSaveSlots();
            slotMessage.Text=$"Saved to slot {selected+1:00}.";
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            slotMessage.Text="Could not write this save slot.";
        }
    }

    private void LoadFromSlot()
    {
        int selected=SelectedSlot;
        var loaded=SaveStore.LoadSlot(SlotPath(selected));
        if (loaded?.ManualLocation is not { } location || !Enum.IsDefined((GardenZone)location.Zone) ||
            !Enum.IsDefined((GardenZone)location.MoriZone))
        {
            slotMessage.Text="This save slot could not be loaded.";
            return;
        }
        if (racing) FinishRace(0,cancelled:true);
        if (machineOpen || machineOpening) CloseMachine();
        carrying=false;
        FinishOffer();
        fruitGrowth.Clear();
        foreach (var tree in location.Trees ?? Array.Empty<GardenFruitSave>())
        {
            if (tree?.Slots==null || !float.IsFinite(tree.X) || !float.IsFinite(tree.Z)) continue;
            fruitGrowth[new(tree.X,0,tree.Z)]=tree.Slots.Where(slot=>slot!=null).Select(slot=>
                (Mathf.Clamp(slot.Growth,0,800),
                    slot.X is float x && slot.Y is float y && slot.Z is float z ? new Vector3(x,y,z) : (Vector3?)null,
                    Mathf.Clamp(slot.Bites,0,FruitTree.BiteCount))).ToArray();
        }
        moriDistress.Reset();
        upsetTime=pettingTime=petCooldown=0;
        pet=loaded;
        pet.Stadium.Cancel();
        travel.ExpeditionArea=travel.RestoreArea(location.AreaId,pet.Expedition);
        petZone=(GardenZone)location.MoriZone;
        petZonePosition=petZone==GardenZone.Garden ? GardenArt.RelocateFromRear(new(location.MoriX,location.MoriY,location.MoriZ)) : new(location.MoriX,location.MoriY,location.MoriZ);
        bool noExpeditionTeam=(GardenZone)location.Zone==GardenZone.Expedition && ExpeditionRoster.Available(pet).Count==0;
        SwitchZone(noExpeditionTeam ? GardenZone.Lobby : (GardenZone)location.Zone,restoring:true);
        casualSocial.Cancel(friend, "Visual model replaced");
        friendArt.QueueFree();
        friendArt=BuildLifeArt();
        var at=noExpeditionTeam ? new Vector3(-8,0,9) : new Vector3(location.PlayerX,location.PlayerY,location.PlayerZ);
        if (at.IsFinite()) player.Position=zone==GardenZone.Garden ? GardenArt.RelocateFromRear(at) :
            zone==GardenZone.Expedition ? ExpeditionArt.RestorePosition(at,player,travel.ExpeditionArea) : zone==GardenZone.CoastalCove ? CoastalCove.Restore(at) : at;
        expeditionTeam?.Reposition(player.Position);
        if (friend.Visible && petZonePosition.IsFinite()) friend.Position=zone==GardenZone.CoastalCove ? CoastalCove.LandPoint(petZonePosition) : petZonePosition;
        player.ResetPhysicsInterpolation();
        cameraRig.Follow(player.Position,0,true);
        wanderTarget=friend.Position+Vector3.Left*2;
        wanderTime=4;
        slotMode=SlotMode.Closed;
        pausedByFocus=paused=false;
        Save();
        Notify($"Loaded slot {selected+1:00}.");
        UpdateUi();
    }
}
