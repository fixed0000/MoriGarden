using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The garden and expedition areas of the shared set-down contract (TamagochiSetDown). They only state
// their bounds/water/walkability rule; the body check is common.
public partial class GardenGame
{
    private sealed class GardenSetDownArea : ITamagochiSetDownArea
    {
        private readonly GardenGame game;
        public GardenSetDownArea(GardenGame game)=>this.game=game;
        public string Name=>"garden area "+game.zone;
        // Garden Tamagochi may be set down at the pond edge or in it (they swim): only the area bounds.
        public bool Allowed(Vector3 floor,out string reason)
        {
            var inside=game.KeepInGarden(floor,allowWater:true);
            bool ok=new Vector2(inside.X-floor.X,inside.Z-floor.Z).Length()<.05f;
            reason=ok ? "" : "outside the area";return ok;
        }
        public Vector3 Nearest(Vector3 point){var p=game.KeepInGarden(point,allowWater:true);p.Y=point.Y;return p;}
    }
    private sealed class ExpeditionSetDownArea : ITamagochiSetDownArea
    {
        private readonly ExpeditionNavigation nav;
        public ExpeditionSetDownArea(ExpeditionNavigation nav)=>this.nav=nav;
        public string Name=>"expedition area "+nav.Area;
        // Walkable ground, a bridge or a stone in the river, or the water itself: there it swims, as in the garden.
        public bool Allowed(Vector3 floor,out string reason)
        {
            bool ok=nav.Safe(floor) || nav.CrossingUnder(floor,floor.Y)!=null || nav.InWater(floor);
            reason=ok ? "" : "not safe ground of the area";return ok;
        }
        public Vector3 Nearest(Vector3 point)=>nav.Nearest(point);
    }

    private ITamagochiSetDownArea SetDownArea()=>OnWalk && expeditionTeam?.Navigation is {} nav
        ? new ExpeditionSetDownArea(nav) : new GardenSetDownArea(this);

    private IReadOnlyList<TamagochiSetDown.Other> OtherTamagochi(Node3D except)
    {
        var others=new List<TamagochiSetDown.Other>();
        foreach(var tamagochi in GardenTamagochi().Where(c=>c.Body!=except && !c.Held && c.Hatched)) // U.8.5з: every Tamagochi of the area
            others.Add(new(tamagochi.Body.Position,TamagochiBodySize.Of(tamagochi.Body).Radius));
        if(expeditionTeam!=null)
            foreach(var m in expeditionTeam.Members.Where(m=>m.Body!=except && !m.Held && IsInstanceValid(m.Body)))others.Add(new(m.Body.Position,TamagochiBodySize.Of(m.Body).Radius));
        return others;
    }

    // The set-down point for a carried Tamagochi. Called when the set-down starts and again right before
    // the release (the place may have been taken during the lowering animation).
    private Vector3 SafeTamagochiSetDown(Node3D body,PetState? state,Vector3 wanted)
    {
        var exclude=new Godot.Collections.Array<Rid>{player.GetRid()};
        if(body is CollisionObject3D collider)exclude.Add(collider.GetRid());
        var result=TamagochiSetDown.Choose(GetWorld3D().DirectSpaceState,TamagochiBodySize.Of(body),wanted,SetDownArea(),exclude,OtherTamagochi(body),player.Position);
        // Into deep water it is laid on the surface, not on the bed.
        if(OnWalk && expeditionTeam?.Navigation is {} nav && nav.InWater(result.Point) && nav.Water.LevelAt(new(result.Point.X,result.Point.Z))-.25f is var float_ && result.Point.Y<float_)
            result=result with { Point=result.Point with { Y=float_ } };
        LastSetDown=result;
        if(!result.AsWanted)state?.Carry.Refused(result.Reason);
        return result.Point;
    }
    internal TamagochiSetDownResult? LastSetDown { get; private set; }
}
