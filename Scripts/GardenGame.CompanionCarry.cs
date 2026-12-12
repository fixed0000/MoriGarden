using System.Linq;
using Godot;

namespace Mori;

// Carrying an expedition companion: the same pickup, hold and set-down as a garden resident
// (BeginPickup, CarryPoint, ReleaseObject, the player's carry pose and ImportedChao.HeldPose with its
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
        if (zone!=GardenZone.Expedition || expeditionTeam==null || heldCompanion!=null) return null;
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

    // Safe ground near where the player would put it: walkable for the area's navigation, not in deep
    // water (the area's own safety rule) and not overlapping rocks or logs; otherwise the player's own spot.
    private Vector3 SafeCompanionPoint(Vector3 wanted)
    {
        if (expeditionTeam?.Navigation is not {} nav) return wanted;
        var at=nav.Safe(wanted) ? wanted : nav.Nearest(wanted);
        if (Overlaps(at+Vector3.Up*.2f,.16f) || !nav.Safe(at)) at=nav.Nearest(player.Position);
        return at;
    }

    private bool Overlaps(Vector3 center,float radius)
    {
        using var probe=new SphereShape3D { Radius=radius };
        using var query=new PhysicsShapeQueryParameters3D { Shape=probe,CollisionMask=1,Transform=new(Basis.Identity,center),
            Exclude=new() { player.GetRid() } };
        return GetWorld3D().DirectSpaceState.IntersectShape(query,1).Count>0;
    }

    private void SetCompanionDown()
    {
        if (heldCompanion is not {} member) return;
        ReleaseObject(member.Body.Position,false,_=>
        {
            member.EndHeld(setDownTo);
            if (heldCompanion==member) heldCompanion=null;
        });
        setDownTo=SafeCompanionPoint(setDownTo);
        Notify($"You set {member.Pet.State.Name} down.");
    }

    // Every frame after the team step: the held companion follows the player's hands.
    private void UpdateHeldCompanion()
    {
        if (heldCompanion is not {} member) return;
        if (!IsInstanceValid(member.Body) || expeditionTeam==null || !expeditionTeam.Members.Contains(member)) { heldCompanion=null; return; }
        member.Body.Position=CarryPoint(HandPosition()-Vector3.Up*.14f);
        member.Body.Rotation=player.Rotation;
        ImportedChao.HeldPose(member.Art,time);
        member.Art.Position=Vector3.Zero;
    }

    // Leaving the expedition (or moving mid pickup/set-down) with a companion in the arms is not allowed.
    private bool CarryBlocksRoute(string to) =>
        heldCompanion!=null && (pickingItem || releasePose>0 || !WorldCatalog.Default.IsExpedition(to));

    // A move between expedition areas keeps the same companion in the player's arms (the team is rebuilt
    // from the same roster, so the Chao is found again by its id: no copy, no lost state).
    private void RememberCarriedCompanion() => carriedCompanionId=heldCompanion?.Pet.Id;

    private void RestoreCarriedCompanion()
    {
        heldCompanion=null;
        if (carriedCompanionId is not {} id || expeditionTeam?.Members.FirstOrDefault(m=>m.Pet.Id==id) is not {} member) { carriedCompanionId=null; return; }
        carriedCompanionId=null;
        expeditionTeam.Hold(member);
        heldCompanion=member;
        pickupStart=member.Body.Position; pickupTime=PickupDuration; pickingItem=false;
        member.Body.Position=HandPosition()-Vector3.Up*.14f;
    }
}
