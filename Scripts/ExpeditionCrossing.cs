using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// A structure over the water that a Pet can really use: the broken bridge and the stepping stones. For the route
// graph it is one link between two banks; the companion walks and jumps its legs with its own body.
internal readonly record struct CrossingLeg(Vector3 From,Vector3 To,bool Jump);
internal sealed record ExpeditionCrossing(string Id,string Name,IReadOnlyList<CrossingLeg> Legs,float HalfWidth,float HopImpulse)
{
    internal Vector3 West=>Legs[0].From;
    internal Vector3 East=>Legs[^1].To;
    internal float Length=>Legs.Sum(l=>ExpeditionCompanion.Flat(l.From,l.To));
    internal IReadOnlyList<CrossingLeg> Way(bool eastward)=>eastward ? Legs : Legs.Reverse().Select(l=>new CrossingLeg(l.To,l.From,l.Jump)).ToArray();
    // The leg under a position, or -1.
    internal int LegUnder(Vector3 at)
    {
        int best=-1;float nearest=HalfWidth;
        for(int i=0;i<Legs.Count;i++)
        {
            var a=new Vector2(Legs[i].From.X,Legs[i].From.Z);var b=new Vector2(Legs[i].To.X,Legs[i].To.Z);var p=new Vector2(at.X,at.Z);
            float away=Geometry2D.GetClosestPointToSegment(p,a,b).DistanceTo(p);
            if(away<nearest){nearest=away;best=i;}
        }
        return best;
    }

    internal static IEnumerable<ExpeditionCrossing> In(Node3D world)
    {
        foreach(var site in world.GetChildren().OfType<MeadowObstacleSite>().Select(s=>s.Data))
        {
            if(site.Kind==MeadowObstacleKind.BrokenBridge)
            {
                Vector3 west=site.Approaches[0],east=site.Approaches[1],lipA=site.Takeoffs[0],lipB=site.Takeoffs[1];
                // Up the ramp, along the deck, over the gap a little before and behind the broken edges.
                var topA=new Vector3(west.X+1.05f,lipA.Y,lipA.Z);var topB=new Vector3(east.X-1.05f,lipB.Y,lipB.Z);
                var off=lipA+Vector3.Left*.14f;var on=lipB+Vector3.Right*.34f;
                yield return new(site.Id,"broken bridge",new CrossingLeg[]{new(west,topA,false),new(topA,off,false),new(off,on,true),new(on,topB,false),new(topB,east,false)},site.Size.Z*.5f+.1f,5.6f);
            }
            else if(site.Kind==MeadowObstacleKind.SteppingStones)
            {
                var pads=site.Stages;var legs=new List<CrossingLeg>();
                for(int i=0;i<pads.Length-1;i++)
                {
                    // From the bank they first step to the water's edge.
                    var from=i==0 ? site.Takeoffs[0] : pads[i];var to=i==pads.Length-2 ? site.Landings[^1] : pads[i+1];
                    if(i==0)legs.Add(new(pads[0],from,false));
                    legs.Add(new(from,to,true));
                    if(i==pads.Length-2)legs.Add(new(to,pads[^1],false));
                }
                yield return new(site.Id,"stepping stones",legs.ToArray(),.85f,4.9f);
            }
        }
    }
}
