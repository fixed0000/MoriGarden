using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public partial class GardenGame
{
    private void CheckPortals()
    {
        if(teamUi.Choosing || StadiumBlocking || CampBusy)return;
        if (portalCooldown > 0 || transition >= 0 || GatheringTeam ||
            (pickingItem && heldTamagochi==null) || releasePose>0 || // U.8.5в: a Tamagochi being lifted may be carried through at once
            offerTime>0 || eatTime>0 || thinkTime>0 || machineOpening || machineOpen) return;
        if (travel.Detect(zone,player.Position,pet.Expedition) is not { } route) return;
        // A carried companion may go on to another expedition area in the player's arms, but stays with the
        // expedition: leaving it means setting it down first.
        if (CarryBlocksRoute(route.To))
        { travel.Arrived(); if(releasePose<=0 && !pickingItem)Notify($"Set {heldCompanion.Pet.State.Name} down before going there."); return; }
        if (RefuseResidentRoute(route.To)) { travel.Arrived(); return; }
        if (WorldCatalog.Default.IsExpedition(route.To) && (HandsHoldTamagochi && heldCompanion==null || heldShell!=null || heldEgg!=null || heldToy!=null || heldAnimal!=null || heldFruit!=null))
        { travel.Arrived(); Notify("Leave Tamagochi and carried items in the garden before exploring."); return; }
        if(zone==GardenZone.Lobby && WorldCatalog.Default.IsExpedition(route.To))
        { ChooseExpeditionTeam();return; }
        if(route.To==WorldCatalog.Cove)
        {
            pet.Expedition.BeachTeamIds.Clear();
            // With something in the hands the player goes on at once, as before.
            if(!carrying && !HandsHoldTamagochi && heldShell==null && heldEgg==null && heldToy==null && heldAnimal==null && heldFruit==null && ExpeditionRoster.Free(pet).Count>0){ChooseBeachTeam();return;}
        }
        if(OnWalk){GatherTeam("To "+PlaceName(route.To),()=>BeginTransition(WorldTravel.Zone(route.To)),()=>{travel.Arrived();portalCooldown=1;});return;}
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
        if (transition >= .35f && !zoneSwapped) { SwitchZone(destination); zoneSwapped = true; ArriveHome(); }
        fade.Color = new Color(.04f,.08f,.12f, transition < .35f ? transition/.35f : 1-(transition-.35f)/.35f);
        if (transition >= .7f) { transition = -1; fade.Color = Colors.Transparent; }
    }

    private void SwitchZone(GardenZone next,bool restoring=false)
    {
        ResetPlantsForTravel();
        CloseCamp();campSwap=null;gathering=null;avatarWalk?.ClearSupport();
        playerWaterSteps?.SetArea(next);
        string? carriedShellId=heldShell?.Pair.Data.Id;bool carriedShellTop=heldShell?.Top==true;
        LeaveAcademyViews(); RememberCarriedResident(next); // G.4: a patient or pupil with staff comes back to the arms first
        if (!restoring) CaptureGardenState();
        var reactionState=new Dictionary<PetState,TamagochiInteractionLayer.SceneState>();
        foreach(var layer in ZoneInteractionLayers())
            if(layer.State is {} state)
            {
                reactionState[state]=layer.CaptureSceneState();
                state.RestCycle.Interrupt(TamagochiWakeCause.Replaced);
            }
        RememberCarriedCompanion();
        CancelSharedSessions("Zone changed");
        mainActivity?.Reset();
        foreach(var resident in world.GetChildren().OfType<GardenEgg>())resident.EndGardenActions();
        expeditionTeam?.End("Location changed");
        GardenZone previous = zone;
        if (!restoring && friend.Visible) petZonePosition = friend.Position;
        if (!restoring && previous is GardenZone.Garden or GardenZone.MarbleIsle)
            foreach (var tree in GardenTrees.Where(tree=>!tree.IsFeeder && tree.TreeState==null))
                fruitGrowth[tree.Position]=tree.Slots.Select(slot=>slot.CaptureGrowth()).ToArray();
        socialReactions.ClearPresentation();conflicts.Cancel();ResetConflictSenses();
        CanInGarden?.CancelCurrent();
        CloseRelationships();
        courtship.Clear();
        moriAutonomy.Perch.Cancel();
        moriAutonomy.Interests.Cancel(friend,friendArt); moriAutonomy.Leisure.Cancel(friendArt);
        FinishOffer();
        stadium?.Dispose();stadium=null;
        RemoveChild(world); world.QueueFree();
        expeditionTeam=null;
        heldAnimal = null;
        if (!restoring && heldFruit is { SingleUse:true,Bites:0,Berry:null } && eatTime<=0) pet.AddFruit(heldFruit.Kind,1);
        heldFruit = null;
        heldEgg = null; recentHatch=null; recentCardTime=0; shopOpen=false; machineLoad=0; moriAutonomy.Rest.Cancel(); moriAutonomy.Leisure.Cancel(friendArt);
        EndPetSession(); moriAutonomy.Touch.Cancel(); moriAutonomy.Rising.Cancel(); moriAutonomy.LeapAfterRising=false;
        MainLayer.Asleep=false; moriAutonomy.FruitReaction.Interrupt(friendArt);
        moriAutonomy.IslandNap.Cancel(friendArt);
        offerTime = eatTime = thinkTime = 0;
        pickingItem=false; releaseObject=null;
        offerLean=0;
        heldToy=null;heldShell=null;shellContacts.Clear();
        treeReachTime=0; shakingTree=null;
        MainLayer.InFlight = false;
        MainLayer.Motion.Reset(); MainLayer.Tossed=false;
        releasePose = 0;
        moriAutonomy.SwimPlanned = false; moriAutonomy.CallRemaining = 0; moriAutonomy.Following = false; moriAutonomy.Roam = 0;
        var arrival=travel.Pending;
        if (next==GardenZone.Expedition && arrival!=null) travel.ExpeditionArea=arrival.To;
        zone = next; EnsureGardenTrees(); world = new Node3D(); AddChild(world); travel.Build(world,zone,pet);
        PopulateCultivatedPlants();
        MainLayer.Motion.GardenPond=zone==GardenZone.Garden; moriAutonomy.Wander.GardenLandmarks=zone==GardenZone.Garden;
        moriAutonomy.Wander.ClearRoute("zone changed"); moriAutonomy.Wander.ForgetProblems(); TamagochiLeisure.ForgetReachability();
        // Pond fish shy away from Tamagochi swimming nearby (Mori and the residents).
        if (world.FindChild("GardenPondLife",true,false) is GardenPondLife pondLife)
            pondLife.Swimmers=()=>GardenResidents.Select(e=>e.Position).Append(friend.Position).Where(GardenArt.IsPondWater);
        MeadowWeather.Enter(zone==GardenZone.Expedition && travel.ExpeditionArea==WorldCatalog.Meadow,GardenWeatherRuns && OutdoorGarden);if(OutdoorGarden)GardenWeather.Build(world,zone);if(zone==GardenZone.Expedition && previous!=GardenZone.Expedition)MeadowWeather.Begin((int)(pet.Expedition.ExplorationSeconds*10%1e6)+11);PlanWeather();if(zone==GardenZone.Lobby)PlazaNews.Build(world,WeatherSeed,()=>pet.GardenSeconds);
        MeadowWind.Enter(zone==GardenZone.Expedition && travel.ExpeditionArea==WorldCatalog.Meadow,(int)(pet.Expedition.ExplorationSeconds*10%1e6)+23);
        gardenSky.SetNatureAtmosphere(zone is GardenZone.Expedition or GardenZone.CoastalCove or GardenZone.Village);gardenSky.SetArrival(ArrivalSites.Of(zone));gardenSky.SetLiving(zone==GardenZone.Garden);
        gardenSky.Advance(pet.GardenSeconds,zone is GardenZone.Garden or GardenZone.CoastalCove or GardenZone.MarbleIsle or GardenZone.Village);
        if (zone is GardenZone.Expedition or GardenZone.Village) pet.Expedition.VisitedAreas.Add(travel.AreaId(zone));
        if (LivingGarden)
            foreach (var tree in GardenTrees.Where(tree=>!tree.IsFeeder))
                if (tree.TreeState==null && fruitGrowth.TryGetValue(tree.Position,out var growth))
                    foreach (var (slot,state) in tree.Slots.Zip(growth))
                        slot.RestoreGrowth(state.Growth,state.GroundPosition,state.Bites);
        ConfigureStadium();DressPlaza();WakeFireflies();
        PopulateEggs();
        if(carriedShellId!=null && pet.GardenEggShells.FirstOrDefault(s=>s.Id==carriedShellId) is {} carriedPair)
        {var half=carriedPair.Half(carriedShellTop);half.Area=travel.AreaId(zone);carriedPair.SetHalf(carriedShellTop,half);}
        RestoreEggShells();
        player.Position = ArrivalSites.Of(zone) is {} arrivalSite ? arrivalSite.Arrival : zone == GardenZone.Garden
            ? ZoneArt.GardenLobbyGate + new Vector3(0,0,3)
            : zone==GardenZone.Village ? VillagePlan.Arrival : zone==GardenZone.CoastalCove ? new(0,0,-14) : previous==GardenZone.CoastalCove && zone==GardenZone.Lobby ? ZoneArt.PlazaCoastalGate+Vector3.Left*3.5f : new(0,0,-7);
        player.Rotation = zone==GardenZone.Village ? new(0,Mathf.Pi,0) : Vector3.Zero; verticalSpeed = 0;
        if (arrival!=null && WorldTravel.Zone(arrival.To)==next)
        { player.Position=WorldTravel.Point(arrival.Arrival); player.Rotation=new(0,arrival.ArrivalYaw,0); }
        if(zone==GardenZone.CoastalCove)player.Position=CoastalCove.Restore(player.Position);
        player.ResetPhysicsInterpolation();
        cameraRig.Yaw = player.Rotation.Y+Mathf.Pi; cameraRig.Follow(player.Position, 0, true);
        if (MainLayer.Held) { petZone = zone; MainLayer.Asleep = false; }
        friend.Visible = petZone == zone && !MoriAtSchool;
        if (friend.Visible) friend.Position = MainLayer.Held ? player.Position + Vector3.Right : KeepInGarden(GardenArt.RelocateFromRear(petZonePosition));
        if(friend.Visible && zone==GardenZone.CoastalCove && !MainLayer.Held)friend.Position=CoastalCove.LandPoint(petZonePosition);
        if (MainLayer.Held) pickupTime = PickupDuration;
        RestoreExpeditionTeam();WatchWalk(previous,restoring);
        foreach(var layer in ZoneInteractionLayers())
            if(layer.State is {} state && reactionState.TryGetValue(state,out var reaction))
                layer.RestoreSceneState(reaction);
        RestoreCarriedCompanion();
        RestoreCarriedResident();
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
        cinema.Close();if(!restoring)ShowArrival(travel.AreaId(zone));
        if(ArrivalSites.Is(zone))Notify(ArrivalTitle(zone),5);
        else Notify(travel.Title(zone) + (zone==GardenZone.Expedition && travel.ExpeditionArea==WorldCatalog.Shrine ? " · Your Pets wait at the gate" : OnWalk ? " · Explore freely" : friend.Visible ? " · Mori is here" : " · Mori is in another area"), 5);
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

    // Quit tears the scene down while the engine is still alive: release every unreachable
    // managed wrapper now. Otherwise the .NET finalizer thread disposes RefCounted resources
    // after the engine freed them (FATAL !rc_owner / 0xC000001D on exit).
    public override void _ExitTree()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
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
