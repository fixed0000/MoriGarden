using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// The painted map of Windfall Meadow: land, water, trails and trees on paper, with everything the journal knows on top.
internal partial class MeadowMap : Control
{
    internal readonly record struct Mark(string Id,Vector2 At,Color Color,bool Known);
    internal readonly record struct Walker(string Name,Vector2 At,float Yaw,bool Player);
    private const int Sharpness=3;
    private static readonly Color Ink=new("4a4034"),Paper=new("efe4c8");
    private static readonly (string Name,Vector2 At)[] Places={("West forest",new(-62,3)),("Sunny clearing",new(-62,24)),("High ridge",new(-55,-58)),("North woods",new(-8,-60)),("Old hill",new(-24,-18)),
        ("Lake shore",new(20,-51)),("East hills",new(82,-30)),("River bank",new(57,-6)),("Quiet ruins",new(80,40)),("South fields",new(38,70)),("South path",new(-22,42))};
    private static Task<Image>? painting;
    private static ImageTexture? picture;
    internal IReadOnlyList<Mark> Marks=Array.Empty<Mark>();
    internal IReadOnlyList<Walker> Walkers=Array.Empty<Walker>();
    internal IReadOnlyList<(Vector2 At,Color Color)> Food=Array.Empty<(Vector2,Color)>();
    internal IReadOnlyList<ExpeditionCrossing> Crossings=Array.Empty<ExpeditionCrossing>();
    internal string? Selected;
    internal Action<string>? Chosen;
    internal static bool Painted=>painting?.IsCompletedSuccessfully==true;
    // The land never changes, so it is painted once, beside the game.
    internal static void Prepare()=>painting??=Task.Run(Paint);
    private static Image Paint()
    {
        var area=WindfallMeadow.Bounds;int w=(int)area.Size.X*Sharpness,h=(int)area.Size.Y*Sharpness;var pixels=new byte[w*h*3];
        Color grass=new("b9c98a"),high=new("d9cf9f"),wood=new("8fab6c"),trail=new("e6d3a3"),shore=new("e9dcb0"),shallow=new("a9d3d6"),deep=new("6fa9bd");
        Parallel.For(0,h,y=>
        {
            for(int x=0;x<w;x++)
            {
                var p=area.Position+new Vector2(x+.5f,y+.5f)/Sharpness;float height=WindfallMeadow.Height(p.X,p.Y),depth=WindfallMeadow.Water.Depth(p);
                Color c;
                if(depth>.015f)c=shallow.Lerp(deep,Mathf.SmoothStep(.1f,1.3f,depth));
                else
                {
                    c=grass.Lerp(high,Mathf.SmoothStep(2.5f,13,height)).Lerp(wood,Mathf.Clamp(WindfallMeadow.ForestCover(p),0,1)*.75f);
                    // Light from the upper left and thin contour lines show the hills.
                    float slope=height-WindfallMeadow.Height(p.X+.7f,p.Y+.7f);c=c.Lightened(Mathf.Clamp(-slope*.16f,0,.22f)).Darkened(Mathf.Clamp(slope*.2f,0,.26f));
                    float line=height/2,near=Mathf.Abs(line-Mathf.Round(line))*2/Mathf.Max(.12f,Mathf.Abs(slope)/.7f+.02f);
                    if(height>2.6f && near<.32f)c=c.Darkened(.13f);
                    float bank=WindfallMeadow.Water.Depth(p+new Vector2(.5f,0))+WindfallMeadow.Water.Depth(p-new Vector2(.5f,0))+WindfallMeadow.Water.Depth(p+new Vector2(0,.5f))+WindfallMeadow.Water.Depth(p-new Vector2(0,.5f));
                    if(bank>.02f)c=shore.Darkened(.25f);
                    float road=WindfallMeadow.RouteDistance(p);
                    c=c.Lerp(trail,1-Mathf.SmoothStep(.8f,1.35f,road));if(road is >1.15f and <1.55f)c=c.Darkened(.12f);
                }
                // The drawing fades out before the edge of the paper.
                float edge=Mathf.Min(Mathf.Min(x,w-1-x),Mathf.Min(y,h-1-y))/(float)Sharpness+1.6f*Mathf.Sin(x*.045f)*Mathf.Cos(y*.06f);
                c=Paper.Lerp(c,Mathf.SmoothStep(1,6,edge));
                int at=(y*w+x)*3;pixels[at]=(byte)c.R8;pixels[at+1]=(byte)c.G8;pixels[at+2]=(byte)c.B8;
            }
        });
        return Image.CreateFromData(w,h,false,Image.Format.Rgb8,pixels);
    }
    private Vector2 Place(Vector2 at)=>(at-WindfallMeadow.Bounds.Position)/WindfallMeadow.Bounds.Size*Size;
    internal static Vector2 Where(Vector3 at)=>new(at.X,at.Z);
    public override void _Ready(){ClipContents=true;Prepare();}
    public override void _Process(double delta){if(IsVisibleInTree())QueueRedraw();}
    public override void _GuiInput(InputEvent e)
    {
        if(e is not InputEventMouse mouse)return;
        var near=Marks.Where(m=>m.Known).Select(m=>(m.Id,Distance:Place(m.At).DistanceTo(mouse.Position))).OrderBy(m=>m.Distance).FirstOrDefault();
        bool over=near.Id!=null && near.Distance<16;MouseDefaultCursorShape=over ? CursorShape.PointingHand : CursorShape.Arrow;
        TooltipText=over ? MeadowDiscoveries.Find(near.Id!)?.Title ?? "" : "";
        if(over && e is InputEventMouseButton {Pressed:true,ButtonIndex:MouseButton.Left}){Chosen?.Invoke(near.Id!);AcceptEvent();}
    }
    public override void _Draw()
    {
        if(picture==null && Painted)picture=ImageTexture.CreateFromImage(painting!.Result);
        if(picture==null){DrawRect(new(Vector2.Zero,Size),Paper);return;}
        DrawTextureRect(picture,new(Vector2.Zero,Size),false);
        float unit=Size.X/WindfallMeadow.Bounds.Size.X;
        foreach(var (at,size) in WindfallMeadow.Trees.Where(t=>Mathf.Abs(t.At.X)<94 && Mathf.Abs(t.At.Y)<74).OrderBy(t=>t.At.Y))
        {
            var p=Place(at);float r=unit*1.15f*size;
            DrawCircle(p+new Vector2(r*.35f,r*.4f),r,new(.18f,.24f,.12f,.28f));DrawCircle(p,r,new("6f9152"));DrawCircle(p-new Vector2(r*.25f,r*.3f),r*.55f,new("8bab66"));
        }
        foreach(var way in Crossings)
            foreach(var leg in way.Legs)
            {
                var a=Place(Where(leg.From));var b=Place(Where(leg.To));
                if(way.Legs.Count(l=>l.Jump)<2){if(!leg.Jump){DrawLine(a,b,Ink,7);DrawLine(a,b,new("c79a62"),4.5f);}}
                else{DrawCircle(b,3.2f,Ink);DrawCircle(b,2.2f,new("b4b1a7"));}
            }
        var font=GetThemeDefaultFont();
        void Say(string text,Vector2 at,int size,Color color)
        {
            text=Words.In(text);float wide=font.GetStringSize(text,HorizontalAlignment.Left,-1,size).X;var p=new Vector2(Mathf.Clamp(at.X-wide/2,6,Size.X-wide-6),at.Y);
            DrawStringOutline(font,p,text,HorizontalAlignment.Left,-1,size,5,new(Paper,.8f));DrawString(font,p,text,HorizontalAlignment.Left,-1,size,color);
        }
        foreach(var (name,at) in Places)Say(name,Place(at),13,new(Ink,.8f));
        // Two doors: home and the greenhouse.
        foreach(var (name,at) in new[]{("Plaza",new Vector2(0,27)),("Greenhouse",new Vector2(3,-22))}.Concat(ExpeditionSite.MeadowGates).Concat(FoxfireMission.OnMap.Where(m=>m.Gate).Select(m=>(m.Title,m.At))))
        {
            var p=Place(at);DrawRect(new(p-new Vector2(6,7),new(12,14)),Ink);DrawRect(new(p-new Vector2(4,5),new(8,12)),new("8fd0c8"));Say(name,p+new Vector2(0,20),12,Ink);
        }
        foreach(var light in FoxfireMission.OnMap.Where(m=>!m.Gate))
        {
            var p=Place(light.At)+new Vector2(0,1.5f*Mathf.Sin(Time.GetTicksMsec()*.004f+light.At.X));DrawColoredPolygon(new[]{p+new Vector2(-5,1),p+new Vector2(-2.5f,-5),p+new Vector2(0,-11),p+new Vector2(3,-5),p+new Vector2(5,1),p+new Vector2(0,5)},Ink);DrawColoredPolygon(new[]{p+new Vector2(-3.4f,.8f),p+new Vector2(-1.6f,-4),p+new Vector2(0,-8),p+new Vector2(1.9f,-4),p+new Vector2(3.4f,.8f),p+new Vector2(0,3.4f)},new("6fc3f2"));
        }
        foreach(var camp in CampSites.In(WorldCatalog.Meadow))
        {
            var p=Place(new(camp.X,camp.Z));DrawLine(p+new Vector2(-6,6),p+new Vector2(6,3),Ink,3.4f);DrawLine(p+new Vector2(6,6),p+new Vector2(-6,3),Ink,3.4f);
            DrawColoredPolygon(new[]{p+new Vector2(-5,2),p+new Vector2(-3,-4),p+new Vector2(-1,-2),p+new Vector2(1,-9),p+new Vector2(4,-3),p+new Vector2(5,2)},new("e8662c"));DrawColoredPolygon(new[]{p+new Vector2(-2.4f,2),p+new Vector2(.8f,-4),p+new Vector2(2.6f,2)},new("ffd35c"));
        }
        foreach(var (at,color) in Food)
        {
            var p=Place(at);DrawCircle(p,6.5f,new("43662f"));DrawCircle(p,5.2f,new("6f9d47"));
            foreach(var berry in new Vector2[]{new(-2.2f,1.2f),new(2.2f,1.4f),new(0,-2.2f)}){DrawCircle(p+berry,2.6f,Ink);DrawCircle(p+berry,1.9f,color);}
        }
        foreach(var mark in Marks)
        {
            if(!mark.Known)continue;
            var p=Place(mark.At);bool chosen=mark.Id==Selected;float r=chosen ? 8.5f : 6.5f;
            if(chosen)DrawArc(p,13+Mathf.Sin(Time.GetTicksMsec()*.005f)*1.5f,0,Mathf.Tau,28,new("c8553d"),2.5f,true);
            DrawCircle(p,r+2,Ink);DrawCircle(p,r+.8f,new("fffaf0"));DrawCircle(p,r-1,mark.Color);
        }
        foreach(var walker in Walkers.OrderBy(w=>w.Player))
        {
            var p=Place(walker.At);
            if(!walker.Player){DrawCircle(p,6.5f,Ink);DrawCircle(p,5,new("f2a9bd"));DrawCircle(p+new Vector2(0,-7.5f),2.4f,new("f5cf4a"));continue;}
            // The hero looks along +Z when the angle is zero.
            var way=new Vector2(Mathf.Sin(walker.Yaw),Mathf.Cos(walker.Yaw));var side=way.Orthogonal();
            DrawColoredPolygon(new[]{p+way*14,p-way*9+side*9,p-way*5,p-way*9-side*9},Ink);DrawColoredPolygon(new[]{p+way*10.5f,p-way*6.5f+side*6,p-way*3.6f,p-way*6.5f-side*6},new("e2583e"));
        }
        // The rose shows where up is.
        var rose=new Vector2(Size.X-34,42);DrawArc(rose,17,0,Mathf.Tau,32,new(Ink,.7f),1.6f,true);
        DrawColoredPolygon(new[]{rose+new Vector2(0,-22),rose+new Vector2(5,0),rose+new Vector2(-5,0)},new("c8553d"));DrawColoredPolygon(new[]{rose+new Vector2(0,22),rose+new Vector2(5,0),rose+new Vector2(-5,0)},Ink);
    }
}
