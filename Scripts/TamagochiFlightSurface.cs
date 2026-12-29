using System;
using Godot;

namespace Mori;

// Optional recovery policy of an area. The garden supplies only its pond flag.
internal readonly record struct TamagochiFlightSurface(
    bool HasPond, Func<Vector3,bool>? Safe=null, Func<Vector3,Vector3>? Nearest=null,
    Func<float,float,float>? Height=null, float RescueAfter=0, float RescueBelow=0,
    float RescueLift=0)
{
    internal bool NeedsRescue(Vector3 at,float seconds)=>Height!=null &&
        (seconds>RescueAfter || at.Y<Height(at.X,at.Z)-RescueBelow);
}
