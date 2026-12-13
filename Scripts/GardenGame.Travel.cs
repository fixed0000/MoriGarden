using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public partial class GardenGame
{
    private void CheckPortals()
    {
        if(teamUi.Choosing || StadiumBlocking)return;
        if (portalCooldown > 0 || transition >= 0 ||
            pickingItem || releasePose>0 || offerTime>0 || eatTime>0 || thinkTime>0 || machineOpening || machineOpen) return;
        if (travel.Detect(zone,player.Position,pet.Expedition) is not { } route) return;
        // A carried companion may go on to another expedition area in the player's arms, but stays with the
        // expedition: leaving it means setting it down first.
        if (CarryBlocksRoute(route.To))
        { travel.Arrived(); if(releasePose<=0 && !pickingItem)Notify($"Set {heldCompanion.Pet.State.Name} down before leaving the expedition."); return; }
        if (WorldCatalog.Default.IsExpedition(route.To) && (carrying || heldShell!=null || heldEgg!=null || heldToy!=null || heldAnimal!=null || heldFruit!=null))
        { travel.Arrived(); Notify("Leave Chao and carried items in the garden before exploring."); return; }
        if(zone==GardenZone.Lobby && WorldCatalog.Default.IsExpedition(route.To))
        { ChooseExpeditionTeam();return; }
        BeginTransition(WorldTravel.Zone(route.To));
    }

    private void BeginTransition(GardenZone next)
    {
        if (transition >= 0 || (next == zone && (travel.Pending==null || travel.Pending.To==travel.AreaId(zone)))) return;
        if (racing) FinishRace(0, cancelled:true);
        destination = next; transition = 0; zoneSwapped = false; Save();
    }

    private void AdvanceTransition(float dt)
    {
        transition += dt;
        if (transition >= .35f && !zoneSwapped) { SwitchZone(destination); zoneSwapped = true; }
        fade.Color = new Color(.04f,.08f,.12f, transition < .35f ? transition/.35f : 1-(transition-.35f)/.35f);
        if (transition >= .7f) { transition = -1; fade.Color = Colors.Transparent; }
    }

    private void SwitchZone(GardenZone next,bool restoring=false)
    {
        playerWaterSteps?.SetArea(next);
        string? carriedShellId=heldShell?.Pair.Data.Id;bool carriedShellTop=heldShell?.Top==true;
        if (!restoring) CaptureGardenState();
        RememberCarriedCompanion();
        mainActivity?.Reset();
        foreach(var resident in world.GetChildren().OfType<GardenEgg>())resident.EndGardenActions();
        expeditionTeam?.Discoveries.CancelAll("Location changed");
        GardenZone previous = zone;
        if (!restoring && friend.Visible) petZonePosition = friend.Position;
        if (!restoring && previous==GardenZone.Garden)
            foreach (var tree in GardenTrees.Where(tree=>!tree.IsFeeder))
                fruitGrowth[tree.Position]=tree.Slots.Select(slot=>slot.CaptureGrowth()).ToArray();
        introductions.Cancel(); ballGame.Cancel(); musicGroup.Cancel(); casualSocial.Cancel(); companionWalk.Cancel(); sharedRest.Cancel(); socialReactions.ClearPresentation();
        CanInGarden?.CancelCurrent();
        CloseRelationships();
        courtship.Clear();
        moriPillar.Cancel();
        moriInterests.Cancel(friend,friendArt); moriLeisure.Cancel(friendArt);
        FinishOffer();
        stadium?.Dispose();stadium=null;
        RemoveChild(world); world.QueueFree();
        expeditionTeam=null;
        heldAnimal = null;
        if (!restoring && heldFruit is { SingleUse:true,Bites:0 } && eatTime<=0) pet.AddFruit(heldFruit.Kind,1);
        heldFruit = null;
        heldEgg = null; recentHatch=null; recentCardTime=0; shopOpen=false; machineLoad=0; moriRest.Cancel(); moriLeisure.Cancel(friendArt);
        petSession=false; pettedResident=null; pettingTime=0; moriTouch.Cancel(); moriRising.Cancel(); leapAfterRising=false;
        sleeping=false; moriFruitReaction.Interrupt(friendArt);
        moriIslandNap.Cancel(friendArt);
        offerTime = eatTime = thinkTime = 0;
        pickingItem=false; releaseObject=null;
        offerLean=0;
        heldToy=null;heldShell=null;shellContacts.Clear();
        treeReachTime=0; shakingTree=null;
        moriInFlight = false;
        chaoMotion.Reset(); tossedMori=false;
        releasePose = 0;
        swimmingTrip = false; callTime = 0; following = false; wanderTime = 0;
        var arrival=travel.Pending;
        if (next==GardenZone.Expedition && arrival!=null) travel.ExpeditionArea=arrival.To;
        zone = next; EnsureGardenTrees(); world = new Node3D(); AddChild(world); travel.Build(world,zone,pet);
        chaoMotion.GardenPond=zone==GardenZone.Garden; moriWander.GardenLandmarks=zone==GardenZone.Garden;
        moriWander.ClearRoute("zone changed"); moriWander.ForgetProblems(); ChaoLeisure.ForgetReachability();
        // Pond fish shy away from Chao swimming nearby (Mori and the residents).
        if (world.FindChild("GardenPondLife",true,false) is GardenPondLife pondLife)
            pondLife.Swimmers=()=>GardenResidents.Select(e=>e.Position).Append(friend.Position).Where(GardenArt.IsPondWater);
        gardenSky.SetNatureAtmosphere(zone is GardenZone.Expedition or GardenZone.CoastalCove);
        gardenSky.Advance(pet.GardenSeconds,zone is GardenZone.Garden or GardenZone.CoastalCove);
        if (zone==GardenZone.Expedition) pet.Expedition.VisitedAreas.Add(travel.ExpeditionArea);
        if (zone==GardenZone.Garden)
            foreach (var tree in GardenTrees.Where(tree=>!tree.IsFeeder))
                if (fruitGrowth.TryGetValue(tree.Position,out var growth))
                    foreach (var (slot,state) in tree.Slots.Zip(growth))
                        slot.RestoreGrowth(state.Growth,state.GroundPosition,state.Bites);
        ConfigureStadium();
        PopulateEggs();
        if(carriedShellId!=null && pet.GardenEggShells.FirstOrDefault(s=>s.Id==carriedShellId) is {} carriedPair)
        {var half=carriedPair.Half(carriedShellTop);half.Area=travel.AreaId(zone);carriedPair.SetHalf(carriedShellTop,half);}
        RestoreEggShells();
        player.Position = zone == GardenZone.Garden
            ? ZoneArt.GardenLobbyGate + new Vector3(0,0,3)
            : zone==GardenZone.CoastalCove ? new(0,0,-14) : previous==GardenZone.CoastalCove && zone==GardenZone.Lobby ? ZoneArt.PlazaCoastalGate+Vector3.Back*3 : new(0,0,-7);
        player.Rotation = Vector3.Zero; verticalSpeed = 0;
        if (arrival!=null && WorldTravel.Zone(arrival.To)==next)
        { player.Position=WorldTravel.Point(arrival.Arrival); player.Rotation=new(0,arrival.ArrivalYaw,0); }
        if(zone==GardenZone.CoastalCove)player.Position=CoastalCove.Restore(player.Position);
        player.ResetPhysicsInterpolation();
        cameraRig.Yaw = player.Rotation.Y+Mathf.Pi; cameraRig.Follow(player.Position, 0, true);
        if (carrying) { petZone = zone; sleeping = false; }
        friend.Visible = petZone == zone;
        if (friend.Visible) friend.Position = carrying ? player.Position + Vector3.Right : KeepInGarden(GardenArt.RelocateFromRear(petZonePosition));
        if(friend.Visible && zone==GardenZone.CoastalCove && !carrying)friend.Position=CoastalCove.LandPoint(petZonePosition);
        if (carrying) pickupTime = PickupDuration;
        RestoreExpeditionTeam();
        RestoreCarriedCompanion();
        if(carriedShellId!=null)
        {
            heldShell=ShellBodies.Single(s=>s.Pair.Data.Id==carriedShellId && s.Top==carriedShellTop);
            heldShell.Hold(HandPosition());heldShell.Capture(travel.AreaId(zone));pickupTime=PickupDuration;
        }
        ConfigureSiteMission();
        ApplyRenderDistance();
        portalCooldown = 1.3f;
        travel.Arrived();
        travel.Detect(zone,player.Position,pet.Expedition);
        Notify(travel.Title(zone) + (zone==GardenZone.Expedition ? " · Explore freely" : friend.Visible ? " · Mori is here" : " · Mori is in another area"), 5);
        UpdateUi();
    }

    private System.Threading.Tasks.Task? pendingAutosave;

    private void CheckAutosaveResult(bool wait=false)
    {
        if (pendingAutosave==null || !wait && !pendingAutosave.IsCompleted) return;
        try { pendingAutosave.GetAwaiter().GetResult(); }
        catch (Exception ex) { ReportSaveFailure(ex); }
        finally { pendingAutosave=null; }
    }

    private void Autosave()
    {
        if (!saveLoaded || DuplicateGame || pendingAutosave!=null) return;
        saveTimer=0;
        try
        {
            CaptureGardenState();
            string snapshot=SaveStore.CaptureSnapshot(pet);
            string path=savePath;
            pendingAutosave=System.Threading.Tasks.Task.Run(()=>SaveStore.WriteSnapshot(path,snapshot));
        }
        catch (Exception ex) { ReportSaveFailure(ex); }
    }

    private void ReportSaveFailure(Exception ex)
    {
        GD.PushWarning(ex.Message);
        Notify("Could not save the game. Check access to the save folder.",10);
    }

    private void Save()
    {
        if(!saveLoaded || DuplicateGame)return;
        CheckAutosaveResult(wait:true);
        try { CaptureGardenState(); SaveStore.Save(savePath, pet); saveTimer = 0; }
        catch (Exception ex) { ReportSaveFailure(ex); }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest) { Save(); GetTree().Quit(); }
        if (what==NotificationApplicationFocusOut && !testMode && frameAudit==null && !paused)
        {
            pausedByFocus=paused=true;
            Save();
            UpdateUi();
        }
        if (what==NotificationApplicationFocusIn && pausedByFocus)
        {
            pausedByFocus=paused=false;
            UpdateUi();
        }
    }

    private static float FlatDistance(Vector3 a, Vector3 b) { a.Y = 0; b.Y = 0; return a.DistanceTo(b); }
    private void Notify(string text, float seconds = 4) { if (toast != null) toast.Text = text; messageTime = seconds; }
}
