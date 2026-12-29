using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NVector2=System.Numerics.Vector2;

namespace Mori.Tiny;

// Builds the visible map of one area from its TinyAreaDefinition (nothing is hand-placed in a scene):
//   AreaRoot ── Ground (composed tiles) ── Water (sparkles) ── GroundDecor (flat props, gate rings)
//            ── World (Y-sorted: standing props, creatures, Tamagochi and the player, by their feet)
//            ── Foreground ── Labels ── Tint (CanvasModulate)
// The previous area's nodes are freed by the caller; ground pictures are cached per area and reused.
public static class TinyAreaRenderer
{
    private static readonly Dictionary<string,ImageTexture> groundCache=new();
    public static int GroundBuilds {get;private set;}
    public static Vector2 V(NVector2 v)=>new(v.X,v.Y);

    public static Node2D Build(TinyAreaDefinition area,TinySprites art,TinyWorldRegistry world,PetState? save,out Node2D actors)
    {
        var root=new Node2D{Name="AreaRoot"};
        if(!groundCache.TryGetValue(area.Id,out var ground))
        {
            groundCache[area.Id]=ground=ImageTexture.CreateFromImage(TinyGroundPainter.Paint(area,art.Tile));GroundBuilds++;
        }
        root.AddChild(new Sprite2D{Name="Ground",Texture=ground,Centered=false,ZIndex=-20});
        var water=new TinyWaterSparkles{Name="Water",ZIndex=-15};water.Setup(area);root.AddChild(water);
        var decor=new Node2D{Name="GroundDecor",ZIndex=-10};root.AddChild(decor);
        var worldNode=new Node2D{Name="World",YSortEnabled=true};root.AddChild(worldNode);
        var foreground=new Node2D{Name="Foreground",ZIndex=20};root.AddChild(foreground);
        var labels=new Node2D{Name="Labels",ZIndex=40};root.AddChild(labels);
        if(area.Tint!="ffffff")root.AddChild(new CanvasModulate{Name="Tint",Color=new Color(area.Tint)});
        int index=0;
        foreach(var prop in area.Props)
        {
            var texture=art.Art(prop.Art);if(texture==null)continue;
            var sprite=new Sprite2D{Name=$"Prop{index++}_{prop.Art[(prop.Art.LastIndexOf('/')+1)..]}",Texture=texture,FlipH=prop.Flip,Scale=Vector2.One*prop.Scale,Position=V(prop.At)};
            if(prop.Ground){sprite.Centered=true;decor.AddChild(sprite);}
            else
            {
                // The base of the picture stands on At, so depth sorting uses the feet, not the centre.
                sprite.Centered=false;sprite.Offset=new Vector2(-texture.GetWidth()/2f,-texture.GetHeight()+TinyArt.BaseMargin);
                (prop.Foreground ? foreground : worldNode).AddChild(sprite);
            }
            if(prop.Label!=null)labels.AddChild(Caption(prop.Label,V(prop.At)-new Vector2(0,texture.GetHeight()*prop.Scale+6),20));
        }
        foreach(var gate in area.Gates)
        {
            var route=world.Route(gate.RouteId)!;bool open=save==null || world.IsOpen(route.To,save.Expedition);
            var marker=new TinyGateMarker{Name="Gate_"+gate.RouteId,Position=V(gate.At),Radius=gate.Radius,Open=open};decor.AddChild(marker);
            labels.AddChild(Caption((open ? "→ " : "✕ ")+world.Title(route.To)+(open ? "" : " (closed)"),V(gate.At)+new Vector2(0,gate.Outward.Y>0 ? 34 : -190),18));
        }
        // Existing creatures of this area (never PetState); collected or locked habitats stay empty.
        foreach(var spawn in area.Creatures)
        {
            if(save!=null && !CreaturePresent(spawn,area,save))continue;
            var creature=new TinyCreatureView{Name="Creature_"+spawn.SourceId};creature.Setup(spawn,world.Navigation(area.Id),art.CreatureFrames(spawn.Kind));
            (spawn.Motion==TinyCreatureMotion.Swim ? decor : worldNode).AddChild(creature);
        }
        actors=worldNode;return root;
    }
    public static bool CreaturePresent(TinyCreatureSpawn spawn,TinyAreaDefinition area,PetState save)
    {
        if(spawn.Collectable && save.Wildlife.Slot(spawn.SourceId).Collected)return false;
        if(spawn.RequiredFlag==null)return true;
        string region=WorldCatalog.Default.Areas.TryGetValue(area.Id,out var a) ? a.Region ?? a.Id : area.Id;
        return save.Expedition.AreaFlags.TryGetValue(region,out var flags) && flags.Contains(spawn.RequiredFlag);
    }
    public static Label Caption(string text,Vector2 at,int size)
    {
        var label=new Label{Text=text,HorizontalAlignment=HorizontalAlignment.Center,Size=new(360,60),Position=at-new Vector2(180,30)};
        label.AddThemeFontSizeOverride("font_size",size);label.AddThemeColorOverride("font_color",new Color("fffaf0"));
        label.AddThemeColorOverride("font_outline_color",new Color("2c3a33"));label.AddThemeConstantOverride("outline_size",6);
        label.VerticalAlignment=VerticalAlignment.Center;return label;
    }
}

// Moving light glints on every water body of the map (positions chosen once).
public partial class TinyWaterSparkles : Node2D
{
    private readonly List<(Vector2 At,float Phase,float Size)> glints=new();
    private float time;
    public void Setup(TinyAreaDefinition area)
    {
        var random=new Random(area.Id.GetHashCode());
        foreach(var water in area.Water)
        {
            var min=water.Shape.Min;var max=water.Shape.Max;int wanted=(int)Math.Clamp((max-min).Length()/18,8,140);
            for(int i=0,tries=0;i<wanted && tries<wanted*20;tries++)
            {
                var p=new NVector2(min.X+(float)random.NextDouble()*(max.X-min.X),min.Y+(float)random.NextDouble()*(max.Y-min.Y));
                if(water.Shape.Distance(p)< -12){glints.Add((new Vector2(p.X,p.Y),(float)random.NextDouble()*Mathf.Tau,4+(float)random.NextDouble()*9));i++;}
            }
        }
    }
    public override void _Process(double delta){time+=(float)delta;QueueRedraw();}
    public override void _Draw()
    {
        foreach(var (at,phase,size) in glints)
        {
            float a=Mathf.Max(0,Mathf.Sin(time*1.3f+phase))*.55f;if(a<.02f)continue;
            DrawLine(at-new Vector2(size,0),at+new Vector2(size,0),new Color(1,1,1,a),1.6f);
        }
    }
    public int Glints=>glints.Count;
}
// The ring on the ground where a route starts (gold when open, grey when closed).
public partial class TinyGateMarker : Node2D
{
    public float Radius;public bool Open=true;private float time;
    public override void _Process(double delta){time+=(float)delta;QueueRedraw();}
    public override void _Draw()
    {
        DrawSetTransform(Vector2.Zero,0,new Vector2(1,.5f));
        var colour=Open ? new Color(1,.86f,.42f,.55f+.2f*Mathf.Sin(time*3)) : new Color(.6f,.6f,.6f,.5f);
        DrawArc(Vector2.Zero,Radius,0,Mathf.Tau,40,colour,4);DrawCircle(Vector2.Zero,Radius*.7f,new Color(colour,.12f));
        DrawSetTransform(Vector2.Zero,0,Vector2.One);
    }
}
// An existing 3D creature shown in 2D with the movement its 3D logic has: training animals circle their
// home (TrainingAnimal), wild animals wander within their habitat (WildAnimal idle/wander only), fish swim
// in their water and dragonflies/birds hover. Befriending, training and fleeing are not part of this stage.
public partial class TinyCreatureView : Node2D
{
    public TinyCreatureSpawn Spawn=null!;
    private TinyNavigationMap nav=null!;private AnimatedSprite2D sprite=null!;
    private Vector2 home,target;private float age,wait,phase;private readonly Random random=new();
    public void Setup(TinyCreatureSpawn spawn,TinyNavigationMap map,SpriteFrames frames)
    {
        Spawn=spawn;nav=map;home=new(spawn.Home.X,spawn.Home.Y);Position=home;target=home;phase=(float)random.NextDouble()*Mathf.Tau;
        sprite=new AnimatedSprite2D{SpriteFrames=frames,Centered=false,Animation="move"};var t=frames.GetFrameTexture("move",0);
        sprite.Offset=new Vector2(-t.GetWidth()/2f,-t.GetHeight()+TinyArt.BaseMargin);AddChild(sprite);sprite.Play("move");
        if(spawn.Kind=="fish")Modulate=new Color(1,1,1,.8f);
    }
    public override void _Process(double delta)
    {
        float dt=(float)delta;age+=dt;
        switch(Spawn.Motion)
        {
            case TinyCreatureMotion.Orbit:
            {
                float a=age*.65f+phase;float r=Mathf.Min(Spawn.Radius,age*12);var next=home+new Vector2(Mathf.Sin(a),Mathf.Cos(a)*.6f)*r;
                sprite.FlipH=next.X<Position.X;Position=next;break;
            }
            case TinyCreatureMotion.Hover:
            {
                float a=age*.5f+phase;Position=home+new Vector2(Mathf.Sin(a)*Spawn.Radius,Mathf.Sin(a*1.7f)*Spawn.Radius*.35f);
                sprite.Position=new Vector2(0,-30+Mathf.Sin(age*3)*6);sprite.FlipH=Mathf.Cos(a)<0;break;
            }
            default:
            {
                // Wander (land) or Swim (water): walk to a random point near home, pause, repeat.
                if(wait>0){wait-=dt;sprite.Pause();break;}
                var to=target-Position;float speed=Spawn.Motion==TinyCreatureMotion.Swim ? 30 : 55;
                if(to.Length()<4){wait=1+(float)random.NextDouble()*3;target=Pick();break;}
                var step=to.Normalized()*Mathf.Min(to.Length(),speed*dt);sprite.FlipH=step.X<0;Position+=step;if(!sprite.IsPlaying())sprite.Play("move");break;
            }
        }
    }
    private Vector2 Pick()
    {
        for(int i=0;i<20;i++)
        {
            var p=home+new Vector2((float)(random.NextDouble()*2-1),(float)(random.NextDouble()*2-1))*Spawn.Radius;var n=new NVector2(p.X,p.Y);
            bool ok=Spawn.Motion==TinyCreatureMotion.Swim ? nav.Area.Water.Any(w=>w.Shape.Distance(n)< -14) : nav.Clear(n,10) && nav.SegmentClear(new(Position.X,Position.Y),n,10);
            if(ok)return p;
        }
        return Position;
    }
}
// The player avatar's picture (feet at the node origin).
public partial class TinyPlayerView : Node2D
{
    private AnimatedSprite2D sprite=null!;
    public string Animation=>sprite.Animation;
    public bool FlipH=>sprite.FlipH;
    public void Build(SpriteFrames frames)
    {
        sprite=new AnimatedSprite2D{SpriteFrames=frames,Centered=false,Name="PlayerSprite"};var t=frames.GetFrameTexture("idle_front",0);
        float scale=150f/Math.Max(1,t.GetHeight()-TinyArt.BaseMargin);sprite.Scale=Vector2.One*scale;
        sprite.Offset=new Vector2(-t.GetWidth()/2f,-t.GetHeight()+TinyArt.BaseMargin);AddChild(sprite);sprite.Play("idle_front");
    }
    public void Sync(TinyPlayer player)
    {
        Position=new(player.Position.X,player.Position.Y);
        string anim=(player.Moving ? "walk_" : "idle_")+player.Facing.ToString().ToLowerInvariant();
        if(sprite.Animation!=anim)sprite.Play(anim);
        sprite.FlipH=player.Facing==TinyFacing.Side && player.FacingLeft;
    }
}
// An egg or cocoon: a still picture with its status, so it never disappears from the garden.
public partial class TinyRestingView : Node2D
{
    public string Id="";
    public void Build(Texture2D picture,string caption,Color tint)
    {
        AddChild(new Sprite2D{Texture=picture,Centered=false,Offset=new Vector2(-picture.GetWidth()/2f,-picture.GetHeight()+TinyArt.BaseMargin),Modulate=tint});
        AddChild(TinyAreaRenderer.Caption(caption,new Vector2(0,-picture.GetHeight()-6),15));
    }
}
