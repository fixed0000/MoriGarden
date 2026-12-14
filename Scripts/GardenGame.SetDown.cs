using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The garden and expedition areas of the shared set-down contract (ChaoSetDown). They only state
// their bounds/water/walkability rule; the body check is common.
public partial class GardenGame
{
    private sealed class GardenSetDownArea : IChaoSetDownArea
    {
        private readonly GardenGame game;
        public GardenSetDownArea(GardenGame game)=>this.game=game;
        public string Name=>"garden area "+game.zone;
        // Garden Chao may be set down at the pond edge or in it (they swim): only the area bounds.
        public bool Allowed(Vector3 floor,out string reason)
        {
            var inside=game.KeepInGarden(floor,allowWater:true);
            bool ok=new Vector2(inside.X-floor.X,inside.Z-floor.Z).Length()<.05f;
            reason=ok ? "" : "outside the area";return ok;
        }
        public Vector3 Nearest(Vector3 point){var p=game.KeepInGarden(point,allowWater:true);p.Y=point.Y;return p;}
    }
    private sealed class ExpeditionSetDownArea : IChaoSetDownArea
    {
        private readonly ExpeditionNavigation nav;
        public ExpeditionSetDownArea(ExpeditionNavigation nav)=>this.nav=nav;
        public string Name=>"expedition area "+nav.Area;
        // The area's own safety rule: walkable for its navigation, not deep water.
        public bool Allowed(Vector3 floor,out string reason){bool ok=nav.Safe(floor);reason=ok ? "" : "not safe ground of the area (deep water or unwalkable)";return ok;}
        public Vector3 Nearest(Vector3 point)=>nav.Nearest(point);
    }

    private IChaoSetDownArea SetDownArea()=>zone==GardenZone.Expedition && expeditionTeam?.Navigation is {} nav
        ? new ExpeditionSetDownArea(nav) : new GardenSetDownArea(this);

    private IReadOnlyList<ChaoSetDown.Other> OtherChao(Node3D except)
    {
        var others=new List<ChaoSetDown.Other>();
        if(friend.Visible && friend!=except && !carrying)others.Add(new(friend.Position,ChaoBodySize.Of(friend).Radius));
        if(zone==GardenZone.Garden)
            foreach(var egg in GardenResidents.Where(e=>e!=except && !e.IsCarried && e.Data.Hatched))others.Add(new(egg.Position,ChaoBodySize.Of(egg).Radius));
        if(expeditionTeam!=null)
            foreach(var m in expeditionTeam.Members.Where(m=>m.Body!=except && !m.Held && IsInstanceValid(m.Body)))others.Add(new(m.Body.Position,ChaoBodySize.Of(m.Body).Radius));
        return others;
    }

    // The set-down point for a carried Chao. Called when the set-down starts and again right before
    // the release (the place may have been taken during the lowering animation).
    private Vector3 SafeChaoSetDown(Node3D body,PetState? state,Vector3 wanted)
    {
        var exclude=new Godot.Collections.Array<Rid>{player.GetRid()};
        if(body is CollisionObject3D collider)exclude.Add(collider.GetRid());
        var result=ChaoSetDown.Choose(GetWorld3D().DirectSpaceState,ChaoBodySize.Of(body),wanted,SetDownArea(),exclude,OtherChao(body),player.Position);
        LastSetDown=result;
        if(!result.AsWanted)state?.Carry.Refused(result.Reason);
        return result.Point;
    }
    internal ChaoSetDownResult? LastSetDown { get; private set; }
}
