using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Mori.Tiny;

// Small helpers for writing the six map configurations (TinyAreas.<Area>.cs).
// Art keys are picture paths under TinyGarden/Art without ".png" (see the Art README).
public static partial class TinyAreas
{
    public const float ActorRadius=20;
    private static Vector2 V(float x,float y)=>new(x,y);
    private static Vector2[] P(params float[] xy){var list=new Vector2[xy.Length/2];for(int i=0;i<list.Length;i++)list[i]=new(xy[i*2],xy[i*2+1]);return list;}
    // Trunk-based plants: the footprint is the trunk at the base, never the crown.
    private static TinyProp Tree(string art,float x,float y,float scale=1,float trunk=24,bool flip=false)=>new(art,V(x,y),scale,new TinyCircle(V(x,y-4),trunk*scale),flip);
    private static TinyProp Rock(string art,float x,float y,float w,float h,float scale=1)=>new(art,V(x,y),scale,new TinyEllipse(V(x,y-h*.4f*scale),V(w*scale,h*scale)));
    private static TinyProp Bush(float x,float y,float scale=1,bool flowers=false)=>new(flowers ? "shared/plants/bush_flower" : "shared/plants/bush",V(x,y),scale,new TinyEllipse(V(x,y-10*scale),V(42*scale,20*scale)));
    private static TinyProp Flower(float x,float y,int kind)=>new($"shared/plants/flower_{kind&3}",V(x,y));
    private static TinyProp Tuft(float x,float y,bool flip=false)=>new("shared/plants/grass_tuft",V(x,y),1,null,flip);
    private static TinyProp Decor(string art,float x,float y,float scale=1,bool flip=false)=>new(art,V(x,y),scale,null,flip);
    private static TinyProp Flat(string art,float x,float y,float scale=1)=>new(art,V(x,y),scale,null,false,Ground:true);
    // A gate arch: the posts block, the opening is the gate itself.
    private static IEnumerable<TinyProp> Arch(string art,float x,float y,float halfWidth=58,string? label=null)
    {
        yield return new(art,V(x,y),1,null,Label:label);
        yield return new("shared/props/post_hidden",V(x-halfWidth,y),1,new TinyCircle(V(x-halfWidth,y-4),14));
        yield return new("shared/props/post_hidden",V(x+halfWidth,y),1,new TinyCircle(V(x+halfWidth,y-4),14));
    }
    // Plants scattered along an outline (outside it: decoration where nobody walks).
    // closed: the last point joins the first; centre/outward: push each plant away from the centre.
    private static IEnumerable<TinyProp> Border(Vector2[] outline,float spacing,Func<int,Vector2,TinyProp?> make,int seed,bool closed=true,Vector2? centre=null,float outward=0)
    {
        var random=new Random(seed);int index=0;
        for(int i=0;i<(closed ? outline.Length : outline.Length-1);i++)
        {
            var a=outline[i];var b=outline[(i+1)%outline.Length];float length=Vector2.Distance(a,b);
            for(float d=0;d<length;d+=spacing*(.75f+(float)random.NextDouble()*.5f))
            {
                var at=Vector2.Lerp(a,b,d/length)+new Vector2((float)random.NextDouble()*30-15,(float)random.NextDouble()*20-10);
                if(centre is {} c && at!=c)at+=Vector2.Normalize(at-c)*outward;
                if(make(index++,at) is {} prop)yield return prop;
            }
        }
    }
    private static IEnumerable<TinyProp> Scatter(int count,Vector2 min,Vector2 max,int seed,Func<int,Vector2,TinyProp?> make)
    {
        var random=new Random(seed);
        for(int i=0;i<count;i++){var at=new Vector2(min.X+(float)random.NextDouble()*(max.X-min.X),min.Y+(float)random.NextDouble()*(max.Y-min.Y));if(make(i,at) is {} p)yield return p;}
    }
    private static Vector2[] Ring(Vector2 c,Vector2 r,int count,float start=0)
    {
        var list=new Vector2[count];for(int i=0;i<count;i++){float a=start+i*MathF.Tau/count;list[i]=c+new Vector2(MathF.Cos(a)*r.X,MathF.Sin(a)*r.Y);}return list;
    }

    // All seven maps, by WorldCatalog area ID. Trees and bushes are kept out of a clearing around every
    // entrance and arrival, so the way in and out is always visible.
    public static IReadOnlyList<TinyAreaDefinition> All=>new[]{Garden(),Plaza(),Stadium(),CoastalCove(),WindfallMeadow(),ForgottenGreenhouse(),Academy()}.Select(Clearings).ToArray();
    private static TinyAreaDefinition Clearings(TinyAreaDefinition area)
    {
        bool plant(TinyProp p)=>p.Art.StartsWith("shared/plants/tree") || p.Art.StartsWith("shared/plants/bush");
        var kept=area.Props.Where(p=>!plant(p) || area.Gates.All(g=>Vector2.Distance(g.At,p.At)>280) && area.Arrivals.All(a=>Vector2.Distance(a.Spawn,p.At)>190)).ToArray();
        return new TinyAreaDefinition
        {
            Id=area.Id,Title=area.Title,Size=area.Size,DefaultSpawn=area.DefaultSpawn,Base=area.Base,Walkable=area.Walkable,Patches=area.Patches,Water=area.Water,Blockers=area.Blockers,
            Props=kept,Gates=area.Gates,Arrivals=area.Arrivals,RestSpots=area.RestSpots,TamagochiSlots=area.TamagochiSlots,Creatures=area.Creatures,CameraZoom=area.CameraZoom,Tint=area.Tint,
            EdgeColour=area.EdgeColour,LegacyOrigin=area.LegacyOrigin,LegacyScale=area.LegacyScale
        };
    }
}
