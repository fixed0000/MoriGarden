using System;
using System.Linq;
using System.Numerics;

namespace Mori.Tiny;

// 2D shapes in map pixels (the feet plane of the three-quarter view). Signed distance: negative inside.
// Used by map data for collision, water and painting, never derived from pictures.
public abstract record TinyShape
{
    public abstract float Distance(Vector2 p);
    public abstract Vector2 Min {get;}
    public abstract Vector2 Max {get;}
    // True when a circle of `radius` around p touches the shape.
    public bool Touches(Vector2 p,float radius=0)=>Distance(p)<radius;
    public bool Contains(Vector2 p)=>Distance(p)<0;
    protected static float Segment(Vector2 p,Vector2 a,Vector2 b)
    {
        var ab=b-a;float t=ab.LengthSquared()<1e-6f ? 0 : Math.Clamp(Vector2.Dot(p-a,ab)/ab.LengthSquared(),0,1);
        return Vector2.Distance(p,a+ab*t);
    }
}
public sealed record TinyCircle(Vector2 Center,float Radius) : TinyShape
{
    public override float Distance(Vector2 p)=>Vector2.Distance(p,Center)-Radius;
    public override Vector2 Min=>Center-new Vector2(Radius);
    public override Vector2 Max=>Center+new Vector2(Radius);
}
// Axis-aligned ellipse; the distance is a close approximation (exact on the axes), good to a few pixels.
public sealed record TinyEllipse(Vector2 Center,Vector2 Radii) : TinyShape
{
    public override float Distance(Vector2 p)
    {
        var d=p-Center;float k0=(d/Radii).Length();float k1=(d/(Radii*Radii)).Length();
        return k1<1e-6f ? -Math.Min(Radii.X,Radii.Y) : k0*(k0-1)/k1;
    }
    public override Vector2 Min=>Center-Radii;
    public override Vector2 Max=>Center+Radii;
}
public sealed record TinyRect(Vector2 From,Vector2 To) : TinyShape
{
    public static TinyRect At(float x,float y,float w,float h)=>new(new(x,y),new(x+w,y+h));
    public override float Distance(Vector2 p)
    {
        var c=(From+To)/2;var half=(To-From)/2;var q=Vector2.Abs(p-c)-half;
        return Vector2.Max(q,Vector2.Zero).Length()+Math.Min(Math.Max(q.X,q.Y),0);
    }
    public override Vector2 Min=>Vector2.Min(From,To);
    public override Vector2 Max=>Vector2.Max(From,To);
}
public sealed record TinyPolygon(Vector2[] Points) : TinyShape
{
    public override float Distance(Vector2 p)
    {
        float best=float.MaxValue;bool inside=false;
        for(int i=0,j=Points.Length-1;i<Points.Length;j=i++)
        {
            var a=Points[i];var b=Points[j];best=Math.Min(best,Segment(p,a,b));
            if((a.Y>p.Y)!=(b.Y>p.Y) && p.X<(b.X-a.X)*(p.Y-a.Y)/(b.Y-a.Y)+a.X)inside=!inside;
        }
        return inside ? -best : best;
    }
    public override Vector2 Min=>new(Points.Min(p=>p.X),Points.Min(p=>p.Y));
    public override Vector2 Max=>new(Points.Max(p=>p.X),Points.Max(p=>p.Y));
    // A closed outline through rounded corners of an ellipse-like blob (handy for organic edges).
    public static TinyPolygon Blob(Vector2 centre,Vector2 radii,int points,float wobble,int seed)
    {
        var random=new Random(seed);var list=new Vector2[points];
        for(int i=0;i<points;i++){float a=i*MathF.Tau/points;float k=1+((float)random.NextDouble()*2-1)*wobble;list[i]=centre+new Vector2(MathF.Cos(a)*radii.X*k,MathF.Sin(a)*radii.Y*k);}
        return new(list);
    }
}
// A path or wall: a polyline with a width.
public sealed record TinyStroke(Vector2[] Points,float Width) : TinyShape
{
    public override float Distance(Vector2 p)
    {
        float best=float.MaxValue;
        for(int i=1;i<Points.Length;i++)best=Math.Min(best,Segment(p,Points[i-1],Points[i]));
        if(Points.Length==1)best=Vector2.Distance(p,Points[0]);
        return best-Width/2;
    }
    public override Vector2 Min=>new Vector2(Points.Min(p=>p.X),Points.Min(p=>p.Y))-new Vector2(Width/2);
    public override Vector2 Max=>new Vector2(Points.Max(p=>p.X),Points.Max(p=>p.Y))+new Vector2(Width/2);
}
// Shape A without the parts covered by any of the holes (e.g. a canal under its bridges).
public sealed record TinyCut(TinyShape Shape,TinyShape[] Holes) : TinyShape
{
    public override float Distance(Vector2 p)
    {
        float d=Shape.Distance(p);
        foreach(var hole in Holes)d=Math.Max(d,-hole.Distance(p));
        return d;
    }
    public override Vector2 Min=>Shape.Min;
    public override Vector2 Max=>Shape.Max;
}
