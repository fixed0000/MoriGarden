using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Mori.Tiny;

public enum TinyPathStatus { Found, StartBlocked, GoalBlocked, Unreachable }
public sealed record TinyPath(TinyPathStatus Status,IReadOnlyList<Vector2> Points)
{
    public bool Ok=>Status==TinyPathStatus.Found;
    public float Length{get{float l=0;for(int i=1;i<Points.Count;i++)l+=Vector2.Distance(Points[i-1],Points[i]);return l;}}
}

// One grid A* per map (16 px cells), built once from the map data for one actor radius.
// A cell is open when a circle of Radius + Margin around its centre is clear, so every straight move
// between neighbouring open cells keeps the actor's own radius clear; diagonal moves need both side
// cells open (no corner cutting). Paths are then shortened only along segments that stay clear.
// Temporary obstacles (SetBlocker) change cells in place and bump Version; nothing is rebuilt per frame.
public sealed class TinyNavigationMap
{
    public const float CellSize=16,Margin=12,SampleStep=4;
    public TinyAreaDefinition Area {get;}
    public float Radius {get;}
    public int Width {get;}
    public int Height {get;}
    public int Version {get;private set;}
    public int Searches {get;private set;}
    private readonly bool[] baseOpen;
    private readonly int[] blockedBy;          // count of temporary blockers covering each cell
    private readonly Dictionary<string,TinyShape> blockers=new();
    private int[] component=Array.Empty<int>();
    private int componentVersion=-1;
    private readonly TinyShape[] obstacles;
    private readonly (Vector2 Min,Vector2 Max)[] bounds;

    public TinyNavigationMap(TinyAreaDefinition area,float radius)
    {
        Area=area;Radius=radius;Width=(int)MathF.Ceiling(area.Size.X/CellSize);Height=(int)MathF.Ceiling(area.Size.Y/CellSize);
        obstacles=area.Obstacles.ToArray();bounds=obstacles.Select(o=>(o.Min,o.Max)).ToArray();
        baseOpen=new bool[Width*Height];blockedBy=new int[Width*Height];
        for(int y=0;y<Height;y++)for(int x=0;x<Width;x++)baseOpen[y*Width+x]=StaticClear(Centre(x,y),Radius+Margin);
    }
    public Vector2 Centre(int x,int y)=>new((x+.5f)*CellSize,(y+.5f)*CellSize);
    public (int X,int Y) CellOf(Vector2 p)=>(Math.Clamp((int)(p.X/CellSize),0,Width-1),Math.Clamp((int)(p.Y/CellSize),0,Height-1));
    public bool Open(int x,int y)=>x>=0 && y>=0 && x<Width && y<Height && baseOpen[y*Width+x] && blockedBy[y*Width+x]==0;
    public int OpenCells=>Enumerable.Range(0,Width*Height).Count(i=>baseOpen[i] && blockedBy[i]==0);

    // Map geometry only (outline, water, blockers, footprints), with a quick bounds test first.
    private bool StaticClear(Vector2 p,float radius)
    {
        if(!float.IsFinite(p.X) || !float.IsFinite(p.Y) || Area.Walkable.Distance(p)>-radius)return false;
        for(int i=0;i<obstacles.Length;i++)
        {
            var (min,max)=bounds[i];
            if(p.X<min.X-radius || p.Y<min.Y-radius || p.X>max.X+radius || p.Y>max.Y+radius)continue;
            if(obstacles[i].Distance(p)<radius)return false;
        }
        return true;
    }
    // The actor's feet circle fits here (map geometry and temporary blockers).
    public bool Clear(Vector2 p,float? radius=null)
    {
        float r=radius ?? Radius;
        if(!StaticClear(p,r))return false;
        foreach(var shape in blockers.Values)if(shape.Distance(p)<r)return false;
        return true;
    }
    public bool SegmentClear(Vector2 a,Vector2 b,float? radius=null,IReadOnlyList<TinyCircle>? avoid=null)
    {
        float length=Vector2.Distance(a,b);int steps=Math.Max(1,(int)MathF.Ceiling(length/SampleStep));
        for(int i=0;i<=steps;i++)
        {
            var p=Vector2.Lerp(a,b,i/(float)steps);
            if(!Clear(p,radius))return false;
            if(avoid!=null)foreach(var c in avoid)if(c.Distance(p)<(radius ?? Radius))return false;
        }
        return true;
    }

    // ---- Temporary obstacles (e.g. a dropped object). Only the covered cells change. ----
    public void SetBlocker(string id,TinyShape? shape)
    {
        if(blockers.TryGetValue(id,out var old)){Mark(old,-1);blockers.Remove(id);}
        if(shape!=null){blockers[id]=shape;Mark(shape,1);}
        Version++;
    }
    private void Mark(TinyShape shape,int delta)
    {
        var (x0,y0)=CellOf(shape.Min-new Vector2(Radius+Margin));var (x1,y1)=CellOf(shape.Max+new Vector2(Radius+Margin));
        for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++)if(shape.Distance(Centre(x,y))<Radius+Margin)blockedBy[y*Width+x]+=delta;
    }

    // ---- Connectivity (recomputed only after the grid changed) ----
    private void Components()
    {
        if(componentVersion==Version && component.Length>0)return;
        component=new int[Width*Height];Array.Fill(component,-1);int next=0;var stack=new Stack<int>();
        for(int i=0;i<component.Length;i++)
        {
            if(component[i]>=0 || !Open(i%Width,i/Width))continue;
            component[i]=next;stack.Push(i);
            while(stack.Count>0)
            {
                int c=stack.Pop();int cx=c%Width,cy=c/Width;
                foreach(var (dx,dy) in Steps)
                {
                    int nx=cx+dx,ny=cy+dy;if(!Passable(cx,cy,dx,dy,null))continue;int n=ny*Width+nx;
                    if(component[n]<0){component[n]=next;stack.Push(n);}
                }
            }
            next++;
        }
        componentVersion=Version;
    }
    public int ComponentOf(Vector2 p){Components();var cell=AnchorCell(p,null);return cell is {} c ? component[c.Y*Width+c.X] : -1;}
    public bool Reachable(Vector2 a,Vector2 b)=>Find(a,b).Ok;

    private static readonly (int,int)[] Steps={(1,0),(-1,0),(0,1),(0,-1),(1,1),(1,-1),(-1,1),(-1,-1)};
    private bool Passable(int x,int y,int dx,int dy,Func<int,int,bool>? closed)
    {
        bool open(int cx,int cy)=>Open(cx,cy) && (closed==null || !closed(cx,cy));
        if(!open(x+dx,y+dy))return false;
        return dx==0 || dy==0 || open(x+dx,y) && open(x,y+dy);
    }
    // The open cell an actor standing at p can step onto in a straight clear line (nearest first).
    private (int X,int Y)? AnchorCell(Vector2 p,Func<int,int,bool>? closed,IReadOnlyList<TinyCircle>? avoid=null)
    {
        var (cx,cy)=CellOf(p);(int,int)? best=null;float bestDistance=float.MaxValue;
        for(int ring=0;ring<=4 && best==null;ring++)
            for(int y=cy-ring;y<=cy+ring;y++)for(int x=cx-ring;x<=cx+ring;x++)
            {
                if(Math.Max(Math.Abs(x-cx),Math.Abs(y-cy))!=ring || !Open(x,y) || closed?.Invoke(x,y)==true)continue;
                var c=Centre(x,y);float d=Vector2.Distance(c,p);
                if(d<bestDistance && SegmentClear(p,c,null,avoid)){best=(x,y);bestDistance=d;}
            }
        return best;
    }

    // A path for the actor's feet from `from` to `to`. The result says why when there is none.
    // `avoid` marks extra circles (other actors in the way) closed for this search only.
    public TinyPath Find(Vector2 from,Vector2 to,IReadOnlyList<TinyCircle>? avoid=null)
    {
        Searches++;
        if(!Clear(from))return new(TinyPathStatus.StartBlocked,Array.Empty<Vector2>());
        if(!Clear(to) || avoid?.Any(c=>c.Distance(to)<Radius)==true)return new(TinyPathStatus.GoalBlocked,Array.Empty<Vector2>());
        if(SegmentClear(from,to,null,avoid))return new(TinyPathStatus.Found,new[]{from,to});
        Func<int,int,bool>? closed=avoid==null || avoid.Count==0 ? null : (x,y)=>{var c=Centre(x,y);foreach(var a in avoid)if(a.Distance(c)<Radius+Margin)return true;return false;};
        var start=AnchorCell(from,closed,avoid);var goal=AnchorCell(to,closed,avoid);
        if(start==null)return new(TinyPathStatus.StartBlocked,Array.Empty<Vector2>());
        if(goal==null)return new(TinyPathStatus.GoalBlocked,Array.Empty<Vector2>());
        if(closed==null){Components();if(component[start.Value.Y*Width+start.Value.X]!=component[goal.Value.Y*Width+goal.Value.X])return new(TinyPathStatus.Unreachable,Array.Empty<Vector2>());}
        var cells=AStar(start.Value,goal.Value,closed);
        if(cells==null)return new(TinyPathStatus.Unreachable,Array.Empty<Vector2>());
        var raw=new List<Vector2>{from};raw.AddRange(cells.Select(c=>Centre(c.X,c.Y)));raw.Add(to);
        return new(TinyPathStatus.Found,Shorten(raw,avoid));
    }
    private List<(int X,int Y)>? AStar((int X,int Y) start,(int X,int Y) goal,Func<int,int,bool>? closed)
    {
        int n=Width*Height;var g=new float[n];Array.Fill(g,float.MaxValue);var parent=new int[n];Array.Fill(parent,-1);var done=new bool[n];
        int s=start.Y*Width+start.X,t=goal.Y*Width+goal.X;g[s]=0;var open=new PriorityQueue<int,float>();open.Enqueue(s,0);
        float H(int i){float dx=Math.Abs(i%Width-goal.X),dy=Math.Abs(i/Width-goal.Y);return (dx+dy)+(1.41421356f-2)*Math.Min(dx,dy);}
        while(open.Count>0)
        {
            int c=open.Dequeue();if(done[c])continue;done[c]=true;if(c==t)break;
            int cx=c%Width,cy=c/Width;
            foreach(var (dx,dy) in Steps)
            {
                if(!Passable(cx,cy,dx,dy,closed))continue;
                int nb=(cy+dy)*Width+cx+dx;if(done[nb])continue;float cost=g[c]+(dx!=0 && dy!=0 ? 1.41421356f : 1);
                if(cost<g[nb]){g[nb]=cost;parent[nb]=c;open.Enqueue(nb,cost+H(nb));}
            }
        }
        if(!done[t])return null;
        var cells=new List<(int,int)>();for(int c=t;c!=-1;c=parent[c])cells.Add((c%Width,c/Width));cells.Reverse();return cells;
    }
    // Keeps the farthest point visible along a clear segment (string pulling); never through obstacles.
    private List<Vector2> Shorten(List<Vector2> raw,IReadOnlyList<TinyCircle>? avoid)
    {
        var result=new List<Vector2>{raw[0]};int i=0;
        while(i<raw.Count-1)
        {
            int next=i+1;
            for(int j=i+2;j<raw.Count;j++){if(SegmentClear(raw[i],raw[j],null,avoid))next=j;else if(j>next+3)break;}
            result.Add(raw[next]);i=next;
        }
        return result;
    }

    // ---- Places ----
    public Vector2 NearestClear(Vector2 wish,Vector2? reachableFrom=null,float maxDistance=400)
    {
        int part=reachableFrom is {} f ? ComponentOf(f) : -1;
        bool ok(Vector2 p)=>Clear(p) && (reachableFrom==null || ComponentOf(p)==part);
        if(ok(wish))return wish;
        for(float r=8;r<=maxDistance;r+=8)for(int k=0;k<24;k++)
        {
            float a=k*MathF.Tau/24;var p=wish+new Vector2(MathF.Cos(a),MathF.Sin(a))*r;
            if(ok(p))return p;
        }
        return reachableFrom ?? Area.DefaultSpawn;
    }
    // A random open place, optionally within `radius` of `near` and in the same connected part as `from`.
    public Vector2? RandomClear(Random random,Vector2? from=null,Vector2? near=null,float radius=0)
    {
        int wanted=from is {} f ? ComponentOf(f) : -2;
        for(int attempt=0;attempt<80;attempt++)
        {
            Vector2 p=near is {} c ? c+new Vector2((float)(random.NextDouble()*2-1)*radius,(float)(random.NextDouble()*2-1)*radius)
                : new Vector2((float)random.NextDouble()*Area.Size.X,(float)random.NextDouble()*Area.Size.Y);
            var (x,y)=CellOf(p);if(!Open(x,y))continue;var centre=Centre(x,y);
            if(wanted!=-2){Components();if(component[y*Width+x]!=wanted)continue;}
            return centre;
        }
        return null;
    }
}
