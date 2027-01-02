using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public partial class GardenGame
{
    private void ActivateDiscoveryInvitation()
    {
        if(OnWalk && !paused && transition<0 && !teamUi.Choosing &&
            !memoriesOpen && !albumOpen && !JournalOpen && relationshipSubject==null && thinkTime<=0 &&
            expeditionTeam?.Discoveries.TogglePlayerInvitation(player.Position) is {} invitation)
            Notify(invitation);
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo) return;
        Key code = key.PhysicalKeycode;
        if(code==Key.M){music.ToggleMute();GetViewport().SetInputAsHandled();return;}
        if(TitleKey(code))return;
        if(cinema.Active){if(!cinema.EscapeOnly || code==Key.Escape)cinema.Skip();GetViewport().SetInputAsHandled();return;}
        if(StadiumBlocking){stadium!.Key(code);return;}
        if(AcademyKey(code))return;
        if(PlantKey(code)){GetViewport().SetInputAsHandled();return;}
        if(sportsCard.Visible){if(code==Key.Escape)sportsCard.Hide();return;}
        if(specialMarksPanel.Visible){if(code==Key.Escape)specialMarksPanel.Hide();return;}
        if(memoriesOpen){if(code==Key.Escape){memoriesOpen=false;memoriesPanel.Hide();}return;}
        if(albumOpen){if(code==Key.Escape)CloseAlbum();return;}
        if(JournalOpen){if(code is Key.Escape or Key.N){journal.Close();GetViewport().SetInputAsHandled();}return;}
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
            else if (code is Key.Up or Key.W) TurnShelf(-1);
            else if (code is Key.Down or Key.S) TurnShelf(1);
            else if (code==Key.Enter) BuyShopItem();
            UpdateUi();
            return;
        }
        if(PhotoActive && code==Key.Escape){CancelPhoto();GetViewport().SetInputAsHandled();return;}
        if(HideCounting && !paused){if(code is Key.Escape or Key.O)CancelHide();GetViewport().SetInputAsHandled();return;}
        if (code == Key.Escape)
        {
            if (slotMode!=SlotMode.Closed) { ShowSlotMenu(SlotMode.Closed); return; }
            if (paused && !pausedByFocus && menuPage!=MenuPage.None) { TurnMenu(MenuPage.None); return; }
            paused=!paused;
            Save();
            UpdateUi();
            return;
        }
        if (paused || transition >= 0 || thinkTime>0) return;
        if(PlansKey(code)){GetViewport().SetInputAsHandled();return;}
        if(CampKey(code)){GetViewport().SetInputAsHandled();return;}
        if(code==Key.R && NearbyCamp() is {} campSite){MakeCamp(campSite);GetViewport().SetInputAsHandled();return;}
        if(PhotoActive){if(code is Key.Escape or Key.P)CancelPhoto();GetViewport().SetInputAsHandled();return;}
        if(code==Key.P && OnWalk){TakeTeamPhoto();GetViewport().SetInputAsHandled();return;}
        if(code==Key.O && OnWalk){ToggleHideAndSeek();GetViewport().SetInputAsHandled();return;}
        if(code==Key.N && !racing){OpenJournal();GetViewport().SetInputAsHandled();return;}
        if(OnWalk && code==Key.U)
        {
            ActivateDiscoveryInvitation();
            GetViewport().SetInputAsHandled();
            return;
        }
        if(OnWalk && code is Key.Q or Key.T or Key.Y)
        {
            expeditionTeam?.Command(code==Key.Q ? "Call" : code==Key.T ? "Wait" : "Follow",player.Position);
            if(code==Key.Q && friend.Visible)MainLayer.Call(player.Position); // Mori may live here without being in the team
            GetViewport().SetInputAsHandled();return;
        }
        if(code==Key.T && !OnWalk){RemoveShell(true);return;}
        if(code==Key.Y && !OnWalk){RemoveShell(false);return;}
        if(heldShell!=null && code is Key.F or Key.Q)return;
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
            Notify(heart ? "Face a Tamagochi to offer the Heart Fruit." : "Face a Tamagochi to offer the bag fruit.");
            Save();
        }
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
            else if(expeditionTeam!=null && Place?.Ask(player,expeditionTeam)==true) { }
            else PetFriend();
        }
        if (code == Key.Q)
        {
            if (racing) { Cheer(); return; }
            CallTamagochi();
        }
        GetViewport().SetInputAsHandled();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (paused || ShowingScene || teamUi.Choosing || JournalOpen || transition >= 0 || StadiumBlocking) return;
        if (@event is InputEventMouseMotion motion && Input.IsMouseButtonPressed(MouseButton.Right))
            cameraRig.Orbit(motion.Relative);
        if (@event is InputEventMouseButton button && button.Pressed)
        {
            if (button.ButtonIndex == MouseButton.WheelUp) cameraRig.Zoom(-1);
            if (button.ButtonIndex == MouseButton.WheelDown) cameraRig.Zoom(1);
        }
    }

    // Q in the garden or the coastal cove: the residents and Mori answer the player's call (the
    // expedition calls its team through ExpeditionTeam.Command("Call")).
    // U.8.5г: every Tamagochi of the area answers through its own layer (one rule); the notice names who came
    // or who is not ready yet.
    private void CallTamagochi()
    {
        if (zone==GardenZone.Garden) CancelSharedSessions("Player called the Tamagochi",performers:false);
        TamagochiInteractionLayer? heard=null, unwilling=null; int answered=0;
        foreach (var tamagochi in GardenTamagochi())
        {
            if (tamagochi.Call(player.Position)) { heard??=tamagochi; answered++; }
            else if (tamagochi.State is { CanAct:true, RespondsToCall:false } && !tamagochi.Held &&
                TamagochiAutonomyExecutor.InCallRange(tamagochi.Body.Position,player.Position)) unwilling??=tamagochi;
        }
        if (heard!=null) Notify(answered==1 ? $"{NameOf(heard)} heard your call." : "The Tamagochi heard your call.");
        else if (unwilling!=null) Notify($"{NameOf(unwilling)} {(unwilling.State!.WaryOf() ? "is wary of you and keeps away. Be kind to it for a while." : "is not ready to come when called. Try feeding or hugging it.")}");
    }
}
