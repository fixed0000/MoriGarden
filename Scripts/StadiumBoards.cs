using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The common table of a championship: one line for each of the eight, a column for every race.
internal partial class ChampionshipTable : Control
{
    private ChampionshipRow[] rows=Array.Empty<ChampionshipRow>();private int races;private string own="";
    // Only the first so many lines (and the Pet's own, wherever it stands).
    internal int Lines=8;
    internal ChampionshipRow[] Rows=>rows;
    internal void Show(ChampionshipRun run){rows=run.Table();races=run.Info.Races.Length;own=run.PetId;Show();QueueRedraw();}
    public override void _Draw()
    {
        if(rows.Length==0)return;var font=ThemeDB.FallbackFont;float line=Size.Y/(Lines+1),column=30,name=34,first=Size.X-58-races*column;
        void Say(string text,float x,float y,float width,Color color,HorizontalAlignment side=HorizontalAlignment.Center,int size=15)=>DrawString(font,new(x,y+line*.68f),Words.In(text),side,width,size,color);
        Say("Racer",name,0,first-name,GameMenu.Faint,HorizontalAlignment.Left,13);for(int r=0;r<races;r++)Say("R"+(r+1),first+r*column,0,column,GameMenu.Faint,size:13);Say("Points",Size.X-58,0,56,GameMenu.Faint,size:13);
        var shown=rows.Take(Lines).ToList();var me=rows.First(r=>r.Id==own);if(!shown.Contains(me))shown[^1]=me;
        for(int i=0;i<shown.Count;i++)
        {
            var row=shown[i];int place=Array.IndexOf(rows,row)+1;float y=(i+1)*line;bool mine=row.Id==own;
            DrawStyleBox(GameMenu.Style(mine ? new("dcecc6") : i%2==0 ? new("fbf4de") : new("f2e8cd"),7,mine ? GameMenu.Leaf : null,mine ? 1 : 0),new(0,y+1,Size.X,line-2));
            if(place<=3)DrawCircle(new(17,y+line*.5f),line*.36f,CupArt.Tint(place));Say(place.ToString(),2,y,30,place<=3 ? Colors.White : GameMenu.Ink);
            Say(row.Name,name,y,first-name-4,mine ? GameMenu.Leaf : GameMenu.Ink,HorizontalAlignment.Left);
            for(int r=0;r<races;r++)Say(r<row.Places.Count ? row.Places[r]==0 ? "–" : row.Places[r].ToString() : "·",first+r*column,y,column,r<row.Places.Count && row.Places[r]==1 ? new("b9852a") : GameMenu.Faint,size:14);
            Say(row.Points.ToString(),Size.X-58,y,56,GameMenu.Ink,size:17);
        }
    }
}

// The tree of the Karate Championship: eight, four, two, the challenger, and the champion who waits at the end.
internal partial class KarateTree : Control
{
    private KarateChampionshipRun? run;private string title="";
    internal KarateChampionshipRun? Run=>run;
    internal void Show(KarateChampionshipRun value,string titleWinner=""){run=value;title=titleWinner;Show();QueueRedraw();}
    public override void _Draw()
    {
        if(run==null)return;var font=ThemeDB.FallbackFont;float column=Size.X/5,width=column-22,top=24,room=Size.Y-top,height=Math.Min(30,room/8-3);
        var heads=new[]{"Quarter-final","Semi-final","Final","Title Bout","Champion"};for(int c=0;c<5;c++)DrawString(font,new(c*column,14),Words.In(heads[c]),HorizontalAlignment.Center,width,13,run.Round==c && title.Length==0 ? GameMenu.Leaf : GameMenu.Faint);
        float Middle(int round,int i)=>top+room*(i+.5f)/(8>>round);
        void Name(float x,float y,string id,bool won,bool lost)
        {
            bool mine=id==run.PetId;var box=new Rect2(x,y-height/2,width,height);DrawStyleBox(GameMenu.Style(mine ? new("dcecc6") : new("fbf4de"),7,won ? GameMenu.Sun : mine ? GameMenu.Leaf : GameMenu.Line,won ? 2 : 1),box);
            string style=mine ? "" : KarateChampionship.Find(id)?.Style.ToString() ?? "";var ink=lost ? new Color(GameMenu.Faint,.65f) : mine ? GameMenu.Leaf : GameMenu.Ink;
            DrawString(font,new(x+8,y+5),id.Length==0 ? "…" : Words.In(KarateChampionship.NameOf(run,id)),HorizontalAlignment.Left,width-12,14,ink);
            if(style.Length>0)DrawString(font,new(x+6,y+4),Words.In(style),HorizontalAlignment.Right,width-13,10,new Color(ink,.7f));
        }
        var link=new Color(GameMenu.Faint,.5f);
        for(int round=0;round<3;round++)
        {
            int count=8>>round;var here=round<=run.Round || run.Winners.Count>=(round==1 ? 4 : round==2 ? 6 : 0) ? run.Pairing(round) : Array.Empty<string>();int from=round==0 ? 0 : round==1 ? 4 : 6;
            for(int i=0;i<count;i++)
            {
                string id=i<here.Length ? here[i] : "";int match=from+i/2;bool known=match<run.Winners.Count;float y=Middle(round,i),next=round<2 ? Middle(round+1,i/2) : Size.Y/2+top/2;
                DrawPolyline(new Vector2[]{new(round*column+width,y),new(round*column+width+11,y),new(round*column+width+11,next),new((round+1)*column,next)},known && run.Winners[match]==id ? GameMenu.Sun : link,known && run.Winners[match]==id ? 2.5f : 1);
                Name(round*column,y,id,known && run.Winners[match]==id,known && run.Winners[match]!=id);
            }
        }
        // The challenger meets the champion.
        float centre=Size.Y/2+top/2;string challenger=run.Winners.Count>6 ? run.Winners[6] : "";
        Name(3*column,centre,challenger,title.Length>0 && title==challenger,title.Length>0 && title!=challenger);
        Name(4*column,centre,KarateChampionship.Champion.Id,title==KarateChampionship.Champion.Id,title.Length>0 && title!=KarateChampionship.Champion.Id);DrawString(font,new(3*column+width,centre+5),"vs",HorizontalAlignment.Center,22,12,GameMenu.Faint);
    }
}

// A cup, drawn flat for the menus and built of simple shapes for the podium.
internal static class CupArt
{
    internal static Color Tint(int place)=>place switch{1=>new("e0a92e"),2=>new("9aa7b0"),3=>new("b9784a"),_=>GameMenu.Line};
    internal static int Place(string cup)=>cup switch{"Gold"=>1,"Silver"=>2,"Bronze"=>3,_=>0};
    internal static void Draw(CanvasItem canvas,Vector2 c,int place,float size=1)
    {
        var tint=place>0 ? Tint(place) : new Color(GameMenu.Faint,.35f);var dark=tint.Darkened(.18f);Vector2 At(float x,float y)=>c+new Vector2(x,y)*size;
        foreach(int side in new[]{-1,1})canvas.DrawArc(At(side*10,-6),5*size,side<0 ? Mathf.Pi*.5f : -Mathf.Pi*.5f,side<0 ? Mathf.Pi*1.5f : Mathf.Pi*.5f,14,dark,2.2f*size,true);
        canvas.DrawColoredPolygon(new[]{At(-11,-13),At(11,-13),At(9,-3),At(4,4),At(-4,4),At(-9,-3)},tint);canvas.DrawRect(new(At(-2,4),new Vector2(4,6)*size),dark);canvas.DrawRect(new(At(-8,10),new Vector2(16,4)*size),dark);
        canvas.DrawColoredPolygon(new[]{At(-8,-11),At(-4,-11),At(-4,-3),At(-6,-4)},tint.Lightened(.45f));
    }
    internal static Node3D Build(int place)
    {
        var root=new Node3D{Name="WonCup"};var metal=new StandardMaterial3D{AlbedoColor=Tint(place),Metallic=.55f,Roughness=.28f};
        void Put(Mesh mesh,Vector3 at,Vector3? turn=null)=>root.AddChild(new MeshInstance3D{Mesh=mesh,Position=at,Rotation=turn ?? Vector3.Zero,MaterialOverride=metal});
        Put(new CylinderMesh{TopRadius=.115f,BottomRadius=.045f,Height=.17f,RadialSegments=28},new(0,.20f,0));Put(new TorusMesh{InnerRadius=.105f,OuterRadius=.125f,Rings=28,RingSegments=10},new(0,.285f,0));
        Put(new CylinderMesh{TopRadius=.018f,BottomRadius=.022f,Height=.10f,RadialSegments=14},new(0,.07f,0));Put(new CylinderMesh{TopRadius=.055f,BottomRadius=.075f,Height=.035f,RadialSegments=24},new(0,.015f,0));
        foreach(int side in new[]{-1,1})Put(new TorusMesh{InnerRadius=.035f,OuterRadius=.050f,Rings=20,RingSegments=8},new(side*.115f,.215f,0),new(Mathf.Pi/2,0,0));
        return root;
    }
}
