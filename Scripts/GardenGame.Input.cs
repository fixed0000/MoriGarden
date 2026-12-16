using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public partial class GardenGame
{
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo) return;
        Key code = key.PhysicalKeycode;
        if(code==Key.M){music.ToggleMute();GetViewport().SetInputAsHandled();return;}
        if(StadiumBlocking){stadium!.Key(code);return;}
        if(sportsCard.Visible){if(code==Key.Escape)sportsCard.Hide();return;}
        if(memoriesOpen){if(code==Key.Escape){memoriesOpen=false;memoriesPanel.Hide();}return;}
        if(teamUi.Choosing)
        {
            if(code==Key.Escape)teamUi.Cancel();
            return;
        }
        if (relationshipSubject!=null)
        {
            if (code==Key.Escape) CloseRelationships();
            return;
        }
        if (machineOpen || machineOpening)
        {
            if (code==Key.Escape) CloseMachine();
            return;
        }
        if (shopOpen)
        {
            if (code==Key.Escape || code==Key.E) shopOpen=false;
            else if (code==Key.Left || code==Key.A) shopColor=(shopColor+ShopChoices-1)%ShopChoices;
            else if (code==Key.Right || code==Key.D) shopColor=(shopColor+1)%ShopChoices;
            else if (code==Key.Enter) BuyShopItem();
            UpdateUi();
            return;
        }
        if (code == Key.Escape)
        {
            if (slotMode!=SlotMode.Closed) { ShowSlotMenu(SlotMode.Closed); return; }
            paused=!paused;
            Save();
            UpdateUi();
            return;
        }
        if (paused || transition >= 0 || thinkTime>0) return;
        if(zone==GardenZone.Expedition && code is Key.Q or Key.T or Key.Y)
        {
            expeditionTeam?.Command(code==Key.Q ? "Call" : code==Key.T ? "Wait" : "Follow",player.Position);
            GetViewport().SetInputAsHandled();return;
        }
        if(code==Key.T && zone!=GardenZone.Expedition){RemoveShell(true);return;}
        if(code==Key.Y && zone!=GardenZone.Expedition){RemoveShell(false);return;}
        if(heldShell!=null && code is Key.F or Key.Q or Key.R)return;
        if (code == Key.B) { showBag=!showBag; bagCatalogKey=""; UpdateUi(); }
        if (code == Key.G && CanStoreFruit())
        {
            pet.AddFruit(heldFruit!.Kind,1);
            heldFruit.Regrow(); heldFruit=null;
            Notify("Fruit stored in the bag."); Save();
        }
        if ((code==Key.H || code==Key.V) && CanOfferBagFruit(code==Key.V))
        {
            bool heart=code==Key.V;
            var fruit = new FruitTree { IsFeeder=true, SingleUse=true, IsHeartFruit=heart, Position=player.Position };
            world.AddChild(fruit);
            heldFruit=fruit;
            fruit.Hold(HandPosition());
            if (heart) pet.BagHeartFruit--;
            else pet.BagFruit--;
            Notify(heart ? "Face a Chao to offer the Heart Fruit." : "Face a Chao to offer the bag fruit.");
            Save();
        }
        if (code == Key.Tab) showStats = !showStats;
        if (code == Key.C) cameraRig.Yaw = player.Rotation.Y - Mathf.Pi;
        if (code == Key.Space && verticalSpeed <= 0)
        {
            var floor = player.MoveAndCollide(Vector3.Down*.08f, testOnly:true);
            if (floor != null && floor.GetNormal().Y > .6f) verticalSpeed = 7;
        }
        if (code == Key.Ctrl && dashCooldown <= 0 && !WaterArt.PlayerWet(zone,player.Position)) { dashTime = .3f; dashCooldown = 2; }
        if (code == Key.E) Interact();
        if (code == Key.F)
        {
            if(Wildlife is {} wildlife && expeditionTeam!=null && wildlife.Ask(player,expeditionTeam)) { }
            else if(SiteMission is {} mission && expeditionTeam!=null)mission.Ask(player,expeditionTeam);
            else PetFriend();
        }
        if (code == Key.Q)
        {
            if (racing) { Cheer(); return; }
            CallChao();
        }
        if (code == Key.R && heldEgg==null && pet.CanAct && offerTime<=0 && eatTime<=0)
        {
            if (zone != GardenZone.Garden || FlatDistance(player.Position, bed) > 2.5f) Notify("Find the resting spot in the garden.");
            else if (racing) Notify("Finish the race first.");
            else
            {
                if (!carrying && !moriRest.Requested && !sleeping)
                {
                    MainActivity.CancelAction("Player requested rest");
                    moriRest.Request(friend.Position);
                }
                following=false; callTime=0; swimmingTrip=false;
                Notify(moriRest.Requested || sleeping ? "Mori is heading to the resting spot." : "Mori could not start resting.");
            }
        }
        GetViewport().SetInputAsHandled();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (paused || teamUi.Choosing || transition >= 0 || StadiumBlocking) return;
        if (@event is InputEventMouseMotion motion && Input.IsMouseButtonPressed(MouseButton.Right))
            cameraRig.Orbit(motion.Relative);
        if (@event is InputEventMouseButton button && button.Pressed)
        {
            if (button.ButtonIndex == MouseButton.WheelUp) cameraRig.Distance = Math.Max(3, cameraRig.Distance - .5f);
            if (button.ButtonIndex == MouseButton.WheelDown) cameraRig.Distance = Math.Min(9, cameraRig.Distance + .5f);
        }
    }

    // Q in the garden or the coastal cove: the residents and Mori answer the player's call (the
    // expedition calls its team through ExpeditionTeam.Command("Call")).
    private void CallChao()
    {
        if (zone==GardenZone.Garden)
        {
            CancelSharedSessions("Player called the Chao",performers:false);
            foreach(var resident in world.GetChildren().OfType<GardenEgg>()) resident.Call(player.Position);
        }
        if (!friend.Visible || carrying || !pet.CanAct || offerTime>0 || eatTime>0) return;
        if (!pet.RespondsToCall)
        {
            Notify("Mori is not ready to come when called. Try feeding or hugging him.");
            return;
        }
        if (!ChaoAutonomyExecutor.InCallRange(friend.Position,player.Position)) return; // U.8.4д: 16 m for every Chao
        mainActivity?.CancelAction("Called by player");
        CanInGarden?.Cancel(friend);
        if (sleeping || moriLeisure.WatchingSky || moriIslandNap.IsNapping) moriRising.Begin(friendArt);
        leapAfterRising=sleeping && !moriRest.GroundRest;
        pet.RestCycle.Interrupt(ChaoWakeCause.Command);
        moriInterests.Cancel(friend,friendArt); moriLeisure.Cancel(friendArt);
        moriPillar.Cancel();
        chaoMotion.StopCliffRoute();
        moriRest.Cancel(); moriLeisure.Cancel(friendArt); moriIslandNap.Cancel(friendArt); ImportedChao.CloseEyes(friendArt,false);
        sleeping = false; moriAutonomy.BeginCall(friend.Position); // U.8.4д: the shared call
        swimmingTrip = false;
        Notify("Mori heard your call.");
    }
}
