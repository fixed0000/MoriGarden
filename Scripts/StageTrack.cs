using System;
using System.Collections.Generic;
using Godot;

namespace Mori;

// A row of numbers on one clock: what an actor or a camera does between written moments. The way through the moments is
// monotone (no overshoot at a place where somebody stands still) and has no corners.
internal sealed class StageTrack
{
    private readonly List<(float T,float[] V)> keys=new();
    private float[][]? slopes;
    internal int Count=>keys.Count;
    internal float End=>keys.Count==0 ? 0 : keys[^1].T;
    internal StageTrack Key(float t,params float[] v)
    {
        if(keys.Count>0 && (v.Length!=keys[0].V.Length || t<=keys[^1].T))throw new ArgumentException($"Stage track: moment {t} after {keys[^1].T}, {v.Length} numbers");
        keys.Add((t,v));slopes=null;return this;
    }
    internal StageTrack Key(float t,Vector3 v)=>Key(t,v.X,v.Y,v.Z);
    internal Vector3 Point(float t){var v=At(t);return new(v[0],v[1],v[2]);}
    internal float One(float t)=>At(t)[0];
    internal float[] At(float t)
    {
        int n=keys.Count;if(n==0)return Array.Empty<float>();if(n==1 || t<=keys[0].T)return keys[0].V;if(t>=keys[^1].T)return keys[^1].V;
        slopes??=Slopes();int lo=0,hi=n-1;while(hi-lo>1){int mid=(lo+hi)/2;if(keys[mid].T<=t)lo=mid;else hi=mid;}
        float h=keys[hi].T-keys[lo].T,u=(t-keys[lo].T)/h,a=(1+2*u)*(1-u)*(1-u),b=u*(1-u)*(1-u)*h,c=u*u*(3-2*u),d=u*u*(u-1)*h;var from=keys[lo].V;var to=keys[hi].V;var result=new float[from.Length];
        for(int i=0;i<result.Length;i++)result[i]=a*from[i]+b*slopes[lo][i]+c*to[i]+d*slopes[hi][i];
        return result;
    }
    private float[][] Slopes()
    {
        int n=keys.Count,wide=keys[0].V.Length;var m=new float[n][];for(int k=0;k<n;k++)m[k]=new float[wide];
        for(int k=1;k<n-1;k++)
        {
            float h0=keys[k].T-keys[k-1].T,h1=keys[k+1].T-keys[k].T;
            for(int i=0;i<wide;i++)
            {
                float d0=(keys[k].V[i]-keys[k-1].V[i])/h0,d1=(keys[k+1].V[i]-keys[k].V[i])/h1;if(d0*d1<=0)continue;
                float w1=2*h1+h0,w2=h1+2*h0;m[k][i]=(w1+w2)/(w1/d0+w2/d1);
            }
        }
        return m;
    }
}

// A curve through places, measured in metres along itself.
internal sealed class StageWay
{
    private readonly Vector3[] at;
    private readonly float[] along;
    private readonly float[] share;       // which of the given places lies there, 0 … count-1
    internal float Length=>along[^1];
    internal StageWay(IReadOnlyList<Vector3> places,int fine=24)
    {
        int n=places.Count;var points=new List<Vector3>();var parts=new List<float>();
        for(int i=0;i<n-1;i++)
        {
            Vector3 a=i>0 ? places[i-1] : 2*places[0]-places[1],b=places[i],c=places[i+1],d=i+2<n ? places[i+2] : 2*places[n-1]-places[n-2];
            // Centripetal: no loops where one step is short and the next one long.
            float T(Vector3 p,Vector3 q)=>MathF.Max(.05f,MathF.Sqrt(p.DistanceTo(q)));float t1=T(a,b),t2=t1+T(b,c),t3=t2+T(c,d);
            for(int k=0;k<(i==n-2 ? fine+1 : fine);k++)
            {
                float t=Mathf.Lerp(t1,t2,(float)k/fine);Vector3 a1=a.Lerp(b,t/t1),a2=b.Lerp(c,(t-t1)/(t2-t1)),a3=c.Lerp(d,(t-t2)/(t3-t2)),b1=a1.Lerp(a2,t/t2),b2=a2.Lerp(a3,(t-t1)/(t3-t1));
                points.Add(b1.Lerp(b2,(t-t1)/(t2-t1)));parts.Add(i+(float)k/fine);
            }
        }
        at=points.ToArray();share=parts.ToArray();along=new float[at.Length];for(int i=1;i<at.Length;i++)along[i]=along[i-1]+at[i].DistanceTo(at[i-1]);
    }
    private (int I,float U) Find(float s)
    {
        s=Mathf.Clamp(s,0,Length);int lo=0,hi=along.Length-1;while(hi-lo>1){int mid=(lo+hi)/2;if(along[mid]<=s)lo=mid;else hi=mid;}
        return (lo,along[hi]>along[lo] ? (s-along[lo])/(along[hi]-along[lo]) : 0);
    }
    internal Vector3 Point(float s){var (i,u)=Find(s);return at[i].Lerp(at[i+1],u);}
    internal float Share(float s){var (i,u)=Find(s);return Mathf.Lerp(share[i],share[i+1],u);}
    internal Vector3 Direction(float s)=>(Point(s+.25f)-Point(s-.25f)).Normalized();
    // Where the given place lies.
    internal float Of(float place){int i=Array.BinarySearch(share,place);if(i<0)i=Math.Min(~i,share.Length-1);return along[i];}
    // The nearest place of the way, not further from "about" than "reach".
    internal float Nearest(Vector3 p,float about=-1,float reach=1e9f)
    {
        float best=float.MaxValue,found=about<0 ? 0 : about;
        for(int i=0;i+1<at.Length;i++)
        {
            if(about>=0 && (along[i+1]<about-reach || along[i]>about+reach))continue;
            Vector3 a=at[i],d=at[i+1]-a,to=p-a;d.Y=to.Y=0;float u=d.LengthSquared()<1e-8f ? 0 : Mathf.Clamp(to.Dot(d)/d.LengthSquared(),0,1),q=(to-d*u).LengthSquared();if(q<best){best=q;found=Mathf.Lerp(along[i],along[i+1],u);}
        }
        return found;
    }
}
