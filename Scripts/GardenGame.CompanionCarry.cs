using System.Linq;
using Godot;

namespace Mori;

// Carrying an expedition companion: the same pickup, hold and set-down as a garden resident
// (BeginPickup, CarryPoint, ReleaseObject, the player's carry pose and ImportedTamagochi.HeldPose with its
// mood/character/relationship reaction). Only the companion side differs: its autonomy pauses
// (ExpeditionCompanion.BeginHeld) and it is set down on safe, walkable ground of the area.
public partial class GardenGame
{
    private ExpeditionCompanion? heldCompanion;
    private string? carriedCompanionId;

    private ExpeditionCompanion? CompanionOf(GodotObject? body) =>
        expeditionTeam?.Members.FirstOrDefault(m=>m.Body==body);

    private ExpeditionCompanion? NearbyCompanion()
    {
        if (!OnWalk || expeditionTeam==null || heldCompanion!=null) return null;
        return expeditionTeam.Members.Where(m=>!m.Held && m.Pet.State.CanAct && FlatDistance(m.Body.Position,player.Position)<2.2f)
            .OrderBy(m=>FlatDistance(m.Body.Position,player.Position)).FirstOrDefault();
    }

    private void PickUpCompanion(ExpeditionCompanion member)
    {
        expeditionTeam!.Hold(member);
        heldCompanion=member;
        BeginPickup(member.Body.Position);
        Notify($"You picked up {member.Pet.State.Name}. E: set down.");
    }


    private bool Overlaps(Vector3 center,float radius)
    {
        using var probe=new SphereShape3D { Radius=radius };
        using var query=new PhysicsShapeQueryParameters3D { Shape=probe,CollisionMask=Barrier.Walkers,Transform=new(Basis.Identity,center),
            Exclude=new() { player.GetRid() } };
        return GetWorld3D().DirectSpaceState.IntersectShape(query,1).Count>0;
    }

    // FIX.U7B: E with a companion in the arms sets it down, or throws it while moving or jumping,
    // exactly as with a garden resident (TamagochiPlayerThrow).
    private void ReleaseCompanion(bool toss)
    {
        if (heldCompanion is not {} member) return;
        if (!toss) { SetCompanionDown(); return; }
        heldCompanion=null;
        ReleaseObject(member.Body.Position,true,impulse=>member.Thrown(impulse));
        Notify($"{member.Pet.State.Name} was thrown.");
    }

    private void SetCompanionDown()
    {
        if (heldCompanion is not {} member) return;
        ReleaseObject(member.Body.Position,false,_=>
        {
            member.EndHeld(setDownTo=SafeTamagochiSetDown(member.Body,member.Pet.State,setDownTo));
            if (heldCompanion==member) heldCompanion=null;
        });
        setDownTo=SafeTamagochiSetDown(member.Body,member.Pet.State,setDownTo);
        Notify($"You set {member.Pet.State.Name} down.");
    }

    // Every frame after the team step: the held companion follows the player's hands.
    private void UpdateHeldCompanion()
    {
        if (heldCompanion is not {} member) return;
        if (!IsInstanceValid(member.Body) || expeditionTeam==null || !expeditionTeam.Members.Contains(member)) { member.Pet.State.Carry.Release(ImportedTamagochi.PlayerCarry,"companion left the area"); heldCompanion=null; return; }
        member.Body.Position=CarryPoint(HandPosition()-Vector3.Up*TamagochiBody.CarryOffset(member.Body,hatched:true));
        member.Body.Rotation=player.Rotation;
    }

    // The player is drawn smoothly between two physics steps; what it carries must be drawn the same way, or it trembles in the arms.
    private CharacterBody3D? smoothlyHeld;
    private void SmoothHeld()
    {
        CharacterBody3D? now=heldCompanion?.Body ?? (MainLayer.Held ? friend : heldEgg);
        if(now==smoothlyHeld)return;
        if(smoothlyHeld!=null && IsInstanceValid(smoothlyHeld)){smoothlyHeld.PhysicsInterpolationMode=PhysicsInterpolationModeEnum.Inherit;smoothlyHeld.ResetPhysicsInterpolation();}
        smoothlyHeld=now;if(now!=null){now.PhysicsInterpolationMode=PhysicsInterpolationModeEnum.On;now.ResetPhysicsInterpolation();}
    }

    // A companion in the arms comes along through every gate, home as well. Not in the middle of a pickup or a
    // set-down, and not where a carried Pet may not go at all.
    private bool CarryBlocksRoute(string to) =>
        heldCompanion is {} member && (pickingItem || releasePose>0 || to is WorldCatalog.Cove or WorldCatalog.Shrine || to==WorldCatalog.Isle && !MarbleIsle.Welcomes(member.Pet.State));

    // A move between expedition areas keeps the same companion in the player's arms (the team is rebuilt
    // from the same roster, so the Tamagochi is found again by its id: no copy, no lost state).
    private void RememberCarriedCompanion() => carriedCompanionId=heldCompanion?.Pet.Id;

    private void RestoreCarriedCompanion()
    {
        heldCompanion=null;
        // Home from the expedition: the same Pet, no longer of a team, stays in the arms as what it is there.
        if (carriedCompanionId is {} home && expeditionTeam==null && zone is GardenZone.Lobby or GardenZone.Garden or GardenZone.Academy or GardenZone.MarbleIsle)
        {
            carriedCompanionId=null;
            if(home!="main"){carriedResidentId=home;return;}
            petZone=zone;friend.Visible=true;MainLayer.Motion.Reset();heldTamagochi=MainLayer;MainLayer.PickUp();pickupTime=PickupDuration;pickingItem=false;
            friend.Position=HandPosition()-Vector3.Up*TamagochiBody.CarryOffset(friend,true);friend.ResetPhysicsInterpolation();
            return;
        }
        if (carriedCompanionId is not {} id || expeditionTeam?.Members.FirstOrDefault(m=>m.Pet.Id==id) is not {} member) { carriedCompanionId=null; return; }
        carriedCompanionId=null;
        expeditionTeam.Hold(member);
        heldCompanion=member;
        pickupStart=member.Body.Position; pickupTime=PickupDuration; pickingItem=false;
        member.Body.Position=HandPosition()-Vector3.Up*TamagochiBody.CarryOffset(member.Body,hatched:true);
    }
}
