using System;
using Godot;

namespace Mori.Tiny;

// Draws the brain's state: no game rules here. The node origin is the Tamagochi's feet.
public partial class TinyTamagochiView : Node2D
{
    private AnimatedSprite2D sprite=null!;
    private Node2D emotes=null!;
    private Texture2D heart=null!;
    private float blinkWait=3,blinkLeft,zTimer,heartTimer;
    private readonly Random random=new();
    public string Animation=>sprite.Animation;
    public AnimatedSprite2D Sprite=>sprite;
    public int ReplacedAnimations {get;private set;}
    public float FrameScale {get;private set;}=1;

    public string ActorId="";
    // Shown with a ring under the feet, a small arrow and the name while it is the selected Tamagochi.
    public bool Selected {get;set;}
    private Label? nameTag;
    private float bodySize=1;
    private float selectTime;
    public void Build(TinySprites art)=>Build(art.BuildFrames(out int replaced),art.Picture("fx/heart.png",TinyPlaceholders.Heart),1,replaced);
    // Shared frames (one SpriteFrames per colour, built once) and a size for the life stage.
    public void Build(SpriteFrames frames,Texture2D heartPicture,float size,int replaced=0,string? name=null)
    {
        foreach(Node child in GetChildren()){RemoveChild(child);child.QueueFree();}
        ReplacedAnimations=replaced;bodySize=size;
        sprite=new AnimatedSprite2D{SpriteFrames=frames,Centered=true,Name="TamagochiSprite"};AddChild(sprite);
        var first=frames.GetFrameTexture("idle_front",0);float height=first.GetHeight();
        FrameScale=TinySprites.TamagochiHeight*size/Math.Max(1,height*.82f);
        sprite.Scale=Vector2.One*FrameScale;sprite.Offset=new Vector2(0,-height/2f);
        emotes=new Node2D{Name="Emotes"};AddChild(emotes);
        heart=heartPicture;
        if(name!=null){nameTag=TinyAreaRenderer.Caption(name,new Vector2(0,-TinySprites.TamagochiHeight*size-34),16);nameTag.Visible=false;AddChild(nameTag);}
        sprite.Play("idle_front");QueueRedraw();
    }
    // Soft ground shadow under the feet (drawn before the sprite).
    public override void _Draw()
    {
        DrawSetTransform(Vector2.Zero,0,new Vector2(1,.34f));DrawCircle(Vector2.Zero,38,new Color(0,0,0,.18f));
        if(Selected)DrawArc(Vector2.Zero,46,0,Mathf.Tau,48,new Color(1,.86f,.42f,.75f+.2f*Mathf.Sin(selectTime*4)),5);
        DrawSetTransform(Vector2.Zero,0,Vector2.One);
        if(Selected)
        {
            float y=-TinySprites.TamagochiHeight*bodySize*1.05f-22+Mathf.Sin(selectTime*4)*3;
            DrawColoredPolygon(new[]{new Vector2(-9,y-12),new Vector2(9,y-12),new Vector2(0,y)},new Color(1,.86f,.42f));
        }
    }

    // Top of the head in local coordinates (for taps and emotes).
    public Vector2 HeadAt=>new(0,-TinySprites.TamagochiHeight*.92f);
    public bool Hit(Vector2 local)=>new Rect2(-TinySprites.TamagochiHeight*.45f,-TinySprites.TamagochiHeight,TinySprites.TamagochiHeight*.9f,TinySprites.TamagochiHeight*1.05f).HasPoint(local);

    public void Sync(TinyTamagochiBrain brain,float dt)
    {
        selectTime+=dt;if(nameTag!=null)nameTag.Visible=Selected;if(Selected || dt>0)QueueRedraw();
        Position=new(brain.Position.X,brain.Position.Y);ZIndex=0;
        string pose=brain.Pose;string dir=pose is "idle" or "walk" ? brain.Facing.ToString().ToLowerInvariant() : "front";
        // Starts and ends are visible: sitting down and standing up squash the body; waking stretches.
        float squash=0,lift=0;
        if(brain.Stage!=TinyStage.Doing && brain.Action is TinyAction.Rest or TinyAction.Sleep or TinyAction.Eat)
        {
            float t=brain.StageProgress;squash=Mathf.Sin(t*Mathf.Pi)*.12f;
            if(brain.Action==TinyAction.Sleep && brain.Stage==TinyStage.Ending){pose="happy";lift=Mathf.Sin(t*Mathf.Pi)*10;}
        }
        if(brain.Action==TinyAction.Happy)lift=Mathf.Abs(Mathf.Sin(brain.StageTime*9))*12;
        string anim=pose+"_"+dir;
        // Blink now and then while standing.
        if(pose=="idle"){blinkWait-=dt;if(blinkWait<=0 && blinkLeft<=0){blinkLeft=.13f;blinkWait=2.4f+(float)random.NextDouble()*3.8f;}}
        if(blinkLeft>0){blinkLeft-=dt;if(pose=="idle")anim="blink_"+(dir=="back" ? "front" : dir);}
        if(dir=="back" && anim.StartsWith("blink"))anim="idle_back";
        if(sprite.Animation!=anim)sprite.Play(anim);
        sprite.FlipH=dir=="side" && brain.FacingLeft;
        sprite.Scale=new Vector2(FrameScale*(1+squash*.6f),FrameScale*(1-squash));
        sprite.Position=new(0,-lift);
        // Emotes: hearts when happy, Zz while asleep, "!" on waking.
        heartTimer-=dt;zTimer-=dt;
        if(brain.Action==TinyAction.Happy && heartTimer<=0){heartTimer=.35f;Float(new Sprite2D{Texture=heart,Scale=Vector2.One*.8f},HeadAt+new Vector2((float)random.NextDouble()*40-20,0),1.1f);}
        if(brain.Sleeping && zTimer<=0){zTimer=1.4f;Float(Text("z",24,new Color("ffffff")),HeadAt+new Vector2(26,14),2.0f,new Vector2(34,-50));}
        if(brain.Action==TinyAction.Sleep && brain.Stage==TinyStage.Ending && brain.StageTime<dt*1.5f)Float(Text("!",38,new Color("fff0a0")),HeadAt,1.0f);
        if(brain.Action==TinyAction.Sad && zTimer<=0){zTimer=1.6f;Float(Text("...",30,new Color("d8e4ff")),HeadAt,1.4f);}
    }
    private static Label Text(string text,int size,Color colour)
    {
        var label=new Label{Text=text,HorizontalAlignment=HorizontalAlignment.Center};label.AddThemeFontSizeOverride("font_size",size);label.AddThemeColorOverride("font_color",colour);
        label.AddThemeColorOverride("font_outline_color",new Color(.2f,.25f,.35f));label.AddThemeConstantOverride("outline_size",6);return label;
    }
    private void Float(CanvasItem item,Vector2 at,float seconds,Vector2? drift=null)
    {
        emotes.AddChild(item);
        if(item is Control control){control.Position=at-new Vector2(20,24);control.Size=new(40,40);}
        else if(item is Node2D node)node.Position=at;
        var tween=item.CreateTween();tween.SetParallel();
        tween.TweenProperty(item,"position",(item is Control c ? c.Position : ((Node2D)item).Position)+(drift ?? new Vector2(0,-46)),seconds);
        tween.TweenProperty(item,"modulate:a",0f,seconds).SetEase(Tween.EaseType.In);
        tween.Chain().TweenCallback(Callable.From(item.QueueFree));
    }
}
