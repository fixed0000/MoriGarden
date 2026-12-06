using System;
using System.Collections.Generic;
using System.Numerics;
using Godot;
using Vector2=System.Numerics.Vector2;

namespace Mori.Tiny;

// Composes the ground of one map from the repeatable surface tiles, once when the map loads:
// the base surface, then each patch with a soft, slightly uneven edge, then water (shallow, deep,
// foam line and wet rim). Shapes come from the map data; the picture never decides collisions.
public static class TinyGroundPainter
{
    private sealed class TileData
    {
        public readonly byte[] Bytes;public readonly int W,H;
        public TileData(Image image){var i=(Image)image.Duplicate();if(i.IsCompressed())i.Decompress();i.Convert(Image.Format.Rgba8);W=i.GetWidth();H=i.GetHeight();Bytes=i.GetData();}
    }
    // A wrapped, smooth noise field for uneven edges (-0.5..0.5): broad 48 px waves plus finer 16 px ones.
    private const int NoiseSize=192;
    private static readonly float[] edgeNoise=BuildNoise();
    private static float[] BuildNoise()
    {
        var random=new Random(77);var field=new float[NoiseSize*NoiseSize];
        foreach(var (cell,weight) in new[]{(48,.65f),(16,.35f)})
        {
            int n=NoiseSize/cell;var lattice=new float[n*n];for(int i=0;i<lattice.Length;i++)lattice[i]=(float)random.NextDouble();
            for(int y=0;y<NoiseSize;y++)for(int x=0;x<NoiseSize;x++)
            {
                float fx=x/(float)cell,fy=y/(float)cell;int x0=(int)fx,y0=(int)fy;float tx=fx-x0,ty=fy-y0;tx=tx*tx*(3-2*tx);ty=ty*ty*(3-2*ty);
                float L(int a,int b)=>lattice[(b%n)*n+(a%n)];
                field[y*NoiseSize+x]+=weight*Mathf.Lerp(Mathf.Lerp(L(x0,y0),L(x0+1,y0),tx),Mathf.Lerp(L(x0,y0+1),L(x0+1,y0+1),tx),ty);
            }
        }
        return field;
    }
    private static float Jitter(int x,int y)=>edgeNoise[(y%NoiseSize)*NoiseSize+(x%NoiseSize)]-.5f;

    public static Image Paint(TinyAreaDefinition area,Func<TinySurface,Image> tile)
    {
        int w=(int)area.Size.X,h=(int)area.Size.Y;var pixels=new byte[w*h*4];
        var tiles=new Dictionary<TinySurface,TileData>();
        TileData T(TinySurface s){if(!tiles.TryGetValue(s,out var t))tiles[s]=t=new TileData(tile(s));return t;}
        // Base surface everywhere.
        var b=T(area.Base);
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){int o=(y*w+x)*4,t=((y%b.H)*b.W+x%b.W)*4;pixels[o]=b.Bytes[t];pixels[o+1]=b.Bytes[t+1];pixels[o+2]=b.Bytes[t+2];pixels[o+3]=255;}
        foreach(var patch in area.Patches)Blend(pixels,w,h,patch.Shape,T(patch.Surface),patch.Edge,1);
        foreach(var water in area.Water)
        {
            // Wet rim just outside the water, then shallow water, then deep water inside the deep outline.
            Blend(pixels,w,h,water.Shape,T(TinySurface.WetSand),10,.55f,grow:8);
            Blend(pixels,w,h,water.Shape,T(TinySurface.Shallow),5,1);
            if(water.Deep!=null)Blend(pixels,w,h,water.Deep,T(TinySurface.Deep),water.Sea ? 70 : 36,1);
            Foam(pixels,w,h,water.Shape);
        }
        return Image.CreateFromData(w,h,false,Image.Format.Rgba8,pixels);
    }
    // Signed distance sampled on a 4 px grid over the shape's bounds, interpolated per pixel.
    private static void Blend(byte[] pixels,int w,int h,TinyShape shape,TileData tile,float edge,float strength,float grow=0)
    {
        const int step=4;float pad=edge+grow+8;
        int x0=Math.Max(0,(int)(shape.Min.X-pad)),y0=Math.Max(0,(int)(shape.Min.Y-pad)),x1=Math.Min(w-1,(int)(shape.Max.X+pad)),y1=Math.Min(h-1,(int)(shape.Max.Y+pad));
        if(x1<x0 || y1<y0)return;
        int gw=(x1-x0)/step+2,gh=(y1-y0)/step+2;var grid=new float[gw*gh];
        for(int gy=0;gy<gh;gy++)for(int gx=0;gx<gw;gx++)grid[gy*gw+gx]=shape.Distance(new Vector2(x0+gx*step,y0+gy*step))-grow;
        float half=Math.Max(1,edge/2);
        for(int y=y0;y<=y1;y++)
        {
            int gy=(y-y0)/step;float ty=(y-y0-gy*step)/(float)step;
            for(int x=x0;x<=x1;x++)
            {
                int gx=(x-x0)/step;float tx=(x-x0-gx*step)/(float)step;int i=gy*gw+gx;
                float d=Mathf.Lerp(Mathf.Lerp(grid[i],grid[i+1],tx),Mathf.Lerp(grid[i+gw],grid[i+gw+1],tx),ty)+Jitter(x,y)*edge*.7f;
                if(d>half)continue;
                float a=d< -half ? strength : Mathf.SmoothStep(half,-half,d)*strength;
                int o=(y*w+x)*4,t=((y%tile.H)*tile.W+x%tile.W)*4;
                pixels[o]=(byte)(pixels[o]+(tile.Bytes[t]-pixels[o])*a);
                pixels[o+1]=(byte)(pixels[o+1]+(tile.Bytes[t+1]-pixels[o+1])*a);
                pixels[o+2]=(byte)(pixels[o+2]+(tile.Bytes[t+2]-pixels[o+2])*a);
            }
        }
    }
    // A bright, broken foam line along the inside of the shore.
    private static void Foam(byte[] pixels,int w,int h,TinyShape shape)
    {
        int x0=Math.Max(0,(int)shape.Min.X-4),y0=Math.Max(0,(int)shape.Min.Y-4),x1=Math.Min(w-1,(int)shape.Max.X+4),y1=Math.Min(h-1,(int)shape.Max.Y+4);
        for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++)
        {
            float d=shape.Distance(new Vector2(x,y));if(d>0 || d< -9)continue;
            float a=(1-Math.Abs(d+3.5f)/5.5f)*.55f*(Jitter(x*2,y*2)>-.15f ? 1 : .25f);if(a<=0)continue;
            int o=(y*w+x)*4;pixels[o]=(byte)(pixels[o]+(255-pixels[o])*a);pixels[o+1]=(byte)(pixels[o+1]+(255-pixels[o+1])*a);pixels[o+2]=(byte)(pixels[o+2]+(255-pixels[o+2])*a);
        }
    }
}
