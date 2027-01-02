using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The ways of Mori Garden. Every one of them goes from a place to a place: the gate, the pond, the feeder and the bed,
// the courtyard, the south terrace and the two lookouts. Tools/garden_place.py reads the same lines for their stones.
internal static class GardenWays
{
    // Half the width, how worn it is (1: bare earth, .6: a track that grass comes through), then the points.
    private static readonly (float Half,float Worn,float[] Line)[] lines =
    {
        // gate - round the pond - the meeting place between the feeder and the bed
        (.95f,1f,new[]{-20.9f,-13.6f,-23.6f,-11.6f,-25.7f,-8f,-25.8f,-2.8f,-22.9f,1.9f,-17f,4f,-11.6f,5.7f,-7f,7.1f,-3f,7f,.3f,5.4f}),
        // meeting place - pond, by the signpost
        (.90f,1f,new[]{.3f,5.4f,-.3f,2.2f,.4f,-1.4f,1f,-4.6f,1.5f,-7.9f}),
        // pond - courtyard
        (.90f,1f,new[]{.35f,-1.2f,3.4f,-1.9f,8.6f,-.7f,13.4f,-2.1f,18.2f,-2.3f,23.4f,-1f}),
        // meeting place - south terrace
        (.85f,1f,new[]{.3f,5.4f,-.9f,9.2f,-.6f,13f,.5f,17.2f}),
        (.80f,.9f,new[]{9.6f,25f,7.6f,26.6f,5.4f,27.4f}),
        // terrace - between the palms - courtyard
        (.75f,.95f,new[]{6.4f,27.2f,10.6f,26.3f,14.5f,25.4f,18.6f,23.3f,22f,19.7f,25f,15.2f,28.9f,12.1f,32.1f,8.6f}),
        // courtyard - east lookout
        (.80f,.95f,new[]{50.8f,-1f,55.4f,-.1f,60.4f,1.7f,65.2f,1f}),
        // gate way - west lookout
        (.75f,.95f,new[]{-25.5f,-1.6f,-30f,-1.3f,-35.4f,1f,-40f,3.4f,-43.6f,3.8f}),
        // narrow tracks: the far round of the garden
        (.42f,.72f,new[]{5.4f,27.4f,1f,28.9f,-2.9f,28.9f,-9.6f,31f,-18f,26.6f,-24.6f,20f,-31f,16.4f,-37.4f,10.4f,-43.6f,4.6f}),
        (.42f,.72f,new[]{66f,1.8f,65.4f,8f,60.4f,15.6f,52f,21.4f,43.6f,25.4f,34f,24.6f,26.6f,21.4f,22f,19.7f}),
        // to the feeder, the bed and the machine
        (.55f,.85f,new[]{-5.2f,7.1f,-5f,5.2f}),(.55f,.85f,new[]{.1f,3.9f,1.8f,3.6f,3.2f,3.8f}),(.70f,1f,new[]{-23.6f,-11.4f,-23.3f,-13.6f}),
    };
    // Trodden round places: centre, radius.
    private static readonly (Vector2 At,float Radius)[] rounds={(new(.2f,5.3f),1.5f),(new(6,27.2f),2.3f),(new(67,1),2.1f),(new(-45.2f,4),2.1f),(new(-22.4f,-12.6f),1.5f)};

    private sealed record Way(float Half,float Worn,Vector2[] Points,Vector2 Low,Vector2 High);
    private static readonly Way[] ways=lines.Select(l=>{var p=Curve(l.Line);var wide=Vector2.One*2.4f;return new Way(l.Half,l.Worn,p,p.Aggregate((a,b)=>a.Min(b))-wide,p.Aggregate((a,b)=>a.Max(b))+wide);}).ToArray();
    internal static IEnumerable<(Vector2[] Points,float Half)> Lines=>ways.Select(w=>(w.Points,w.Half));

    private static Vector2[] Curve(float[] flat)
    {
        int n=flat.Length/2;Vector2 P(int i){i=Math.Clamp(i,0,n-1);return new(flat[i*2],flat[i*2+1]);}
        var made=new List<Vector2>();
        for(int i=0;i+1<n;i++)for(int k=0;k<7;k++)made.Add(P(i).CubicInterpolate(P(i+1),P(i-1),P(i+2),k/7f));
        made.Add(P(n-1));return made.ToArray();
    }
    private static float Smooth(float a,float b,float x){float t=Math.Clamp((x-a)/(b-a),0,1);return t*t*(3-2*t);}

    // How worn the ground is there, 0..1. The edge is wide and soft; the width swells and narrows along the way.
    internal static float At(float x,float z)
    {
        var p=new Vector2(x,z);float worn=0,swell=1+.20f*MathF.Sin(x*.61f+z*.37f)+.13f*MathF.Sin(z*1.07f-x*.43f+2);
        foreach(var way in ways)
        {
            if(x<way.Low.X || z<way.Low.Y || x>way.High.X || z>way.High.Y)continue;
            float near=9;for(int i=0;i+1<way.Points.Length;i++)near=MathF.Min(near,(p-Geometry2D.GetClosestPointToSegment(p,way.Points[i],way.Points[i+1])).LengthSquared());
            float half=way.Half*swell;worn=MathF.Max(worn,way.Worn*(1-Smooth(half*.45f,half+.65f,MathF.Sqrt(near))));
        }
        foreach(var (at,radius) in rounds)worn=MathF.Max(worn,1-Smooth(radius*.55f,radius+.9f,p.DistanceTo(at)*(1+.1f*MathF.Sin((p-at).Angle()*3+at.X))));
        return worn;
    }
}
