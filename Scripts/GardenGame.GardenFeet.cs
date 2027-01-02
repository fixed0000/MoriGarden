using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

public partial class GardenGame
{
    // Who stands in the grass near the eye, and how wide.
    internal IEnumerable<Vector4> GardenFeet(Vector3 eye,int most)
    {
        if(player==null || zone!=GardenZone.Garden)yield break;var at=player.Position;yield return new(at.X,at.Y,at.Z,.55f);int left=most-1;
        if(friend.Visible){at=friend.Position;yield return new(at.X,at.Y,at.Z,.34f);left--;}
        foreach(var one in GardenResidents.Where(e=>e.Position.DistanceSquaredTo(eye)<260).OrderBy(e=>e.Position.DistanceSquaredTo(eye)).Take(left)){at=one.Position;yield return new(at.X,at.Y,at.Z,.30f);}
    }
}
