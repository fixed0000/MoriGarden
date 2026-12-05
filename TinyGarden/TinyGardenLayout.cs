using System;
using System.Collections.Generic;
using System.Numerics;

namespace Mori.Tiny;

// Pure geometry of the 2D garden, in garden pixels (the scene is authored for 1280 × 800).
// Positions are the Chao's feet. Nothing here is saved into PetState.
public sealed class TinyGardenLayout
{
    public const float ChaoRadius=20;
    public Vector2 Size {get;}=new(1280,800);
    // Grass the Chao may walk on: an ellipse inside the hedge.
    public Vector2 LawnCentre {get;}=new(640,455);
    public Vector2 LawnRadii {get;}=new(530,275);
    public Vector2 PondCentre {get;}=new(330,560);
    public Vector2 PondRadii {get;}=new(150,74);
    public IReadOnlyList<(Vector2 At,float Radius)> Trees {get;}=new[]{(new Vector2(935,300),28f),(new Vector2(1060,515),26f)};
    // Soft cushion where the Chao rests and sleeps.
    public Vector2 RestSpot {get;}=new(800,620);
    public IReadOnlyList<Vector2> Flowers {get;}=new[]{new Vector2(205,355),new Vector2(250,410),new Vector2(520,290),new Vector2(560,690),new Vector2(700,250),new Vector2(1140,380),new Vector2(980,660),new Vector2(470,640),new Vector2(380,300),new Vector2(1110,610)};

    private static float Inside(Vector2 p,Vector2 centre,Vector2 radii){var d=(p-centre)/radii;return d.LengthSquared();}
    // True when the Chao's feet circle fits on the lawn, out of the pond and clear of trunks.
    public bool Walkable(Vector2 p)
    {
        if(!float.IsFinite(p.X) || !float.IsFinite(p.Y))return false;
        if(Inside(p,LawnCentre,LawnRadii-new Vector2(ChaoRadius))>1)return false;
        if(Inside(p,PondCentre,PondRadii+new Vector2(ChaoRadius))<1)return false;
        foreach(var (at,radius) in Trees)if(Vector2.Distance(p,at)<radius+ChaoRadius)return false;
        return true;
    }
    public bool SegmentClear(Vector2 from,Vector2 to)
    {
        float length=Vector2.Distance(from,to);int steps=Math.Max(1,(int)MathF.Ceiling(length/6));
        for(int i=1;i<=steps;i++)if(!Walkable(Vector2.Lerp(from,to,i/(float)steps)))return false;
        return true;
    }
    public Vector2 RandomWalkable(Random random)
    {
        for(int i=0;i<200;i++)
        {
            double angle=random.NextDouble()*Math.PI*2,radius=Math.Sqrt(random.NextDouble())*.92;
            var p=LawnCentre+new Vector2((float)(Math.Cos(angle)*radius)*LawnRadii.X,(float)(Math.Sin(angle)*radius)*LawnRadii.Y);
            if(Walkable(p))return p;
        }
        return RestSpot;
    }
    // Nearest walkable point to a wish (used to place an offered fruit beside the Chao).
    public Vector2 NearestWalkable(Vector2 wish,Vector2 fallback)
    {
        if(Walkable(wish))return wish;
        for(int ring=1;ring<=30;ring++)for(int k=0;k<16;k++)
        {
            float a=k*MathF.PI/8;var p=wish+new Vector2(MathF.Cos(a),MathF.Sin(a))*ring*8;
            if(Walkable(p))return p;
        }
        return fallback;
    }
}
