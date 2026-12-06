using System;
using System.Collections.Generic;
using System.Numerics;

namespace Mori.Tiny;

// The one player avatar of the 2D world (one logical instance across all maps). Pure movement rules:
// direction input (keys, a stick or a future touch pad) with normalised diagonals and sliding along
// obstacles, or a walk to a tapped point along a navigation path (mouse now, touch later).
public sealed class TinyPlayer
{
    public const float Radius=18,Speed=210;
    public string AreaId {get;internal set;}="garden";
    public Vector2 Position {get;internal set;}
    public TinyFacing Facing {get;private set;}=TinyFacing.Front;
    public bool FacingLeft {get;private set;}
    public bool Moving {get;private set;}
    public float Travelled {get;private set;}
    private readonly List<Vector2> path=new();
    private int pathIndex;
    public bool HasPath=>pathIndex<path.Count;

    internal void Place(string areaId,Vector2 at,Vector2 facing)
    {
        AreaId=areaId;Position=at;path.Clear();pathIndex=0;Moving=false;Face(facing);
    }
    private void Face(Vector2 dir)
    {
        if(dir.LengthSquared()<1e-6f)return;
        if(MathF.Abs(dir.X)>MathF.Abs(dir.Y)*.8f){Facing=TinyFacing.Side;FacingLeft=dir.X<0;}
        else Facing=dir.Y<0 ? TinyFacing.Back : TinyFacing.Front;
    }
    // A walk to a tapped/clicked point; false when it cannot be reached.
    public bool WalkTo(TinyNavigationMap nav,Vector2 target)
    {
        var found=nav.Find(Position,nav.Clear(target,Radius) ? target : nav.NearestClear(target,Position,120));
        if(!found.Ok)return false;
        path.Clear();path.AddRange(found.Points);pathIndex=1;return true;
    }
    public void StopPath(){path.Clear();pathIndex=0;}
    // One fixed step. Input of any length is clamped to 1, so diagonals are as fast as straight moves.
    public void Step(TinyNavigationMap nav,Vector2 input,float dt)
    {
        Moving=false;
        if(!(dt>0) || !float.IsFinite(input.X) || !float.IsFinite(input.Y))return;
        if(input.LengthSquared()>1e-4f)
        {
            StopPath();
            if(input.LengthSquared()>1)input=Vector2.Normalize(input);
            var move=input*Speed*dt;var before=Position;
            // Slide: try the whole move, then each axis, so walls and trunks guide instead of stopping.
            if(nav.Clear(Position+move,Radius))Position+=move;
            else if(MathF.Abs(move.X)>1e-4f && nav.Clear(Position+new Vector2(move.X,0),Radius))Position+=new Vector2(move.X,0);
            else if(MathF.Abs(move.Y)>1e-4f && nav.Clear(Position+new Vector2(0,move.Y),Radius))Position+=new Vector2(0,move.Y);
            Face(input);Moving=Vector2.Distance(before,Position)>1e-4f;Travelled+=Vector2.Distance(before,Position);
            return;
        }
        if(!HasPath)return;
        float budget=Speed*dt;var start=Position;
        while(budget>0 && pathIndex<path.Count)
        {
            var to=path[pathIndex]-Position;float d=to.Length();
            if(d<.01f){pathIndex++;continue;}
            float step=Math.Min(d,budget);var next=Position+to/d*step;
            if(!nav.Clear(next,Radius)){StopPath();break;}
            Position=next;budget-=step;Face(to);if(step>=d-.001f)pathIndex++;
        }
        Moving=Vector2.Distance(start,Position)>1e-4f;Travelled+=Vector2.Distance(start,Position);
    }
}
