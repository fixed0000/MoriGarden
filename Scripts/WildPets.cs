using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// Those who live at the Hidden Shrine. They belong to nobody and stay here; what grows is trust. Each of them wants to be
// understood in its own way: one by running, one by sitting still, one by not being looked at.
internal sealed partial class WildPets : PlaceMission
{
    internal enum Kind { Racer,Sleeper,Gourmand,Splasher,Shadow,Dancer }
    internal enum Doing { Idle,Walk,Flee,Hide,Asleep,Wake,Race,Laugh,Come,Eat,Splash,Trail,Poke,Dance,Glad,Greet,Stroked }
    internal const int Trusts=3;
    private const float Pause=40;
    internal sealed class Wild
    {
        internal Kind Kind;
        internal ExpeditionCompanion Pet=null!;
        internal Doing Now;
        internal float Time,Wait,Rest,Near,Count,Away;
        internal int Lap,Step;
        internal Vector3 Spot;
        internal bool Greeted;
        internal TamagochiFindGesture Gesture;
        internal Vector3 At=>Pet.Body.Position;
    }
    private readonly List<Wild> wild=new();
    private readonly Random random=new((int)(GD.Randi()&0x7fffffff));
    private Vector3 lastPlayer=new(0,-999,0);
    private float speed,time,still,told,glow;
    private bool persimmon;
    private Node3D? inHand;
    private AudioStreamPlayer? bell,ambient;
    private CpuParticles3D? drops;
    internal override string Area=>WorldCatalog.Shrine;
    internal IReadOnlyList<Wild> All=>wild;
    internal bool Persimmon=>persimmon;
    internal int Trust(Kind kind)=>Math.Clamp(Progress.Element("trust-"+(int)kind).Value,0,Trusts);
    internal bool Friend(Kind kind)=>Trust(kind)>=Trusts;
    internal int Friends=>Enum.GetValues<Kind>().Count(Friend);

    internal static (string Title,string Colour,bool Two,bool Shiny,string Stage,string Type,string Mood,TamagochiPersonality Who,Vector2 Home,Vector2[] Haunts) Of(Kind kind)=>kind switch
    {
        Kind.Racer=>("The quick one","Lime Green",true,false,"Adult","Run","Neutral",new(){Energetic=90,Carefree=60,Curious=40},new(5,-15.6f),new Vector2[]{new(5,-15.6f),new(-3,-16),new(1.6f,-11.6f),new(8.4f,-18.4f)}),
        Kind.Sleeper=>("The sleepy one","Brown",false,false,"Child","Normal","Neutral",new(){Energetic=-85,Solitude=30,Kindness=40},new(9.6f,-22.8f),new Vector2[]{new(9.6f,-22.8f),new(9.8f,-21.6f)}),
        Kind.Gourmand=>("The hungry one","Orange",true,false,"Child","Normal","Neutral",new(){BigEater=95,Naive=50,Kindness=30},new(-6.4f,-14.6f),new Vector2[]{new(-6.4f,-14.6f),new(-9.6f,-15.0f),new(-6.6f,-11.2f)}),
        Kind.Splasher=>("The one at the water","Cyan",true,true,"Adult","Swim","Light",new(){Carefree=85,Curious=50,Kindness=40},new(5.4f,-11.6f),new Vector2[]{new(5.4f,-11.6f),new(6.0f,-15.2f),new(9.2f,-15.4f)}),
        Kind.Shadow=>("The one behind you","Black",true,false,"Adult","Fly","Dark",new(){Solitude=80,Curious=70,Kindness=-10},new(-9.8f,-18.4f),new Vector2[]{new(-9.8f,-18.4f),new(-8.8f,-20.4f),new(-4.8f,-10.6f)}),
        _=>("The one that dances","White",true,true,"Adult","Power","Light",new(){Carefree=70,Chatty=60,Kindness=70},new(-2.4f,-20.6f),new Vector2[]{new(-2.4f,-20.6f),new(2.2f,-19.2f),new(-6.6f,-18.6f)})
    };
    // Where somebody frightened runs to.
    private static readonly Vector2[] Covers={new(-12.6f,-14.6f),new(12.6f,-14.8f),new(-13.2f,-20.4f),new(13.0f,-20.6f),new(-3.6f,-7.4f),new(3.4f,-7.0f),new(-8.2f,-24.6f)};
    private static readonly Vector2[] Laps={new(6.4f,-16.4f),new(4.4f,-19.0f),new(0,-20.0f),new(-4.8f,-19.2f),new(-8.4f,-16.8f),new(-5.2f,-13.6f),new(-.6f,-12.2f),new(3.8f,-13.0f)};

    private void Populate(ExpeditionNavigation nav)
    {
        foreach(var kind in Enum.GetValues<Kind>())
        {
            var o=Of(kind);var state=new TamagochiEditorLook(o.Colour,o.Two,o.Shiny,o.Stage,o.Type,o.Mood).Sitter();
            state.Name=o.Title;state.Personality=o.Who;state.Run=kind==Kind.Racer ? 1500 : 500;state.Energy=95;state.Fullness=95;state.Joy=70;
            var at=nav.Nearest(BambooShrine.On(o.Home));var pet=new ExpeditionCompanion(GetParent<Node3D>(),new("wild-"+kind,"Default",state),at,(int)kind,null,nav){ActionArea="expedition/"+Area};
            pet.Body.Rotation=new(0,random.NextSingle()*Mathf.Tau,0);var w=new Wild{Kind=kind,Pet=pet,Wait=2+3*random.NextSingle(),Spot=at};wild.Add(w);
            if(kind==Kind.Sleeper)Sleep(w);
        }
        if(DisplayServer.GetName()=="headless")return;
        bell=new AudioStreamPlayer{Name="ShrineBell",Stream=FoxfireMission.BellTone(262,6),VolumeDb=-8};AddChild(bell);ambient=new AudioStreamPlayer{Name="BambooWind",Stream=Rustle(),VolumeDb=-23};AddChild(ambient);ambient.Play();
        drops=new CpuParticles3D{Name="Drops",Emitting=false,OneShot=true,Explosiveness=.9f,Amount=46,Lifetime=.9f,LocalCoords=false,Direction=Vector3.Up,Spread=48,InitialVelocityMin=1.6f,InitialVelocityMax=3.2f,Gravity=new(0,-8,0),ScaleAmountMin=.5f,ScaleAmountMax=1.2f,Mesh=new SphereMesh{Radius=.028f,Height=.06f,RadialSegments=6,Rings=3},MaterialOverride=new StandardMaterial3D{AlbedoColor=new("cfe9ea"),Roughness=.08f},CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};AddChild(drops);
    }
    // Leaves against leaves, and now and then two canes knock together.
    private static AudioStreamWav Rustle()
    {
        const int rate=22050;int n=rate*9;var noise=new Random(11);var data=new float[n];float a=0,b=0;
        for(int pass=0;pass<2;pass++)for(int i=0;i<n;i++){float t=(float)i/n,swell=.45f+.35f*Mathf.Sin(Mathf.Tau*t*2)+.20f*Mathf.Sin(Mathf.Tau*t*5+1),v=(float)noise.NextDouble()*2-1;a+=(v-a)*.42f;b+=(a-b)*.10f;data[i]=(a-b)*swell*.34f;}
        foreach(float knock in new[]{2.1f,2.35f,6.4f})for(int i=0;i<2600;i++){float t=i/22050f;data[(int)(knock*rate)+i]+=.16f*Mathf.Exp(-t*52)*Mathf.Sin(Mathf.Tau*(410+60*knock)*t);}
        var stream=FoxfireMission.Tone(data);stream.LoopMode=AudioStreamWav.LoopModeEnum.Forward;stream.LoopEnd=n;return stream;
    }

    // ---- The keys ----
    private static bool By(Vector3 p,Vector2 at,float far)=>Flat(p,BambooShrine.On(at))<far;
    private Wild Get(Kind kind)=>wild[(int)kind];
    private Wild? Close(Vector3 p,float far=1.75f)=>wild.Where(w=>Friend(w.Kind) && w.Now is not (Doing.Race or Doing.Dance or Doing.Asleep or Doing.Stroked) && Flat(w.At,p)<far).OrderBy(w=>Flat(w.At,p)).FirstOrDefault();
    internal override bool Interact(CharacterBody3D player)
    {
        var p=player.Position;if(wild.Count==0)return false;
        if(Close(p) is {} friend){friend.Gesture=friend.Kind switch{Kind.Shadow=>TamagochiFindGesture.Smile,Kind.Racer=>TamagochiFindGesture.Cheer,Kind.Dancer=>TamagochiFindGesture.Hug,_=>TamagochiFindGesture.Nuzzle};Enter(friend,Doing.Stroked);friend.Pet.UpdateGoal(friend.At);return true;}
        if(By(p,BambooShrine.Persimmon,2.6f) && !persimmon){Hold(true);Message("A ripe persimmon. Whoever stands still with it may be asked for a piece.",6);return true;}
        if(By(p,BambooShrine.Bell,2.2f)){Ring(p);return true;}
        if(By(p,BambooShrine.Basin,2.3f)){Pour(p);return true;}
        if(By(p,BambooShrine.Wishes,1.9f)){Message(Wish(),11);return true;}
        return false;
    }
    internal override bool Ask(CharacterBody3D player,ExpeditionTeam team)=>false;
    internal override string Hint(CharacterBody3D player,ExpeditionTeam? team)
    {
        var p=player.Position;if(wild.Count==0)return "";
        if(Get(Kind.Racer) is {Now:Doing.Race} quick)return Flat(p,quick.At)<6 ? "Keep up with it!" : "Run!";
        if(Close(p) is {} friend)return "E: Stroke · "+Of(friend.Kind).Title;
        if(By(p,BambooShrine.Persimmon,2.6f) && !persimmon)return "E: Pick a persimmon";
        if(By(p,BambooShrine.Bell,2.2f))return "E: Ring the bell";
        if(By(p,BambooShrine.Basin,2.3f))return "E: Splash some water";
        if(By(p,BambooShrine.Wishes,1.9f))return "E: Read the wooden tablets";
        if(Get(Kind.Sleeper) is {Now:Doing.Asleep} asleep && Flat(p,asleep.At)<4)return Flat(p,asleep.At)<2.7f ? "Fast asleep. Stand still with it for a while" : "Fast asleep. Walk softly";
        if(Get(Kind.Shadow) is {Now:Doing.Trail,Count:>3})return "Small steps behind you...";
        return persimmon ? "In your hand: a persimmon" : "";
    }
    // The tablets speak of whoever does not trust the player yet: somebody has been watching them for a long time.
    private string Wish()
    {
        var open=Enum.GetValues<Kind>().Where(k=>!Friend(k)).ToArray();if(open.Length==0)return "On the newest tablet are six paw prints. There is room for a hand beside them.";
        return "Somebody has written with a paw: “"+(open[(wishes++)%open.Length] switch
        {
            Kind.Racer=>"I want one who does not give up after the first round.",Kind.Sleeper=>"I want somebody to sit by me and not say a word.",Kind.Gourmand=>"I wish the sweet ones did not hang so high.",
            Kind.Splasher=>"More rain. Or somebody with a ladle.",Kind.Shadow=>"I like you. Do not turn round.",_=>"I wish somebody would ring the bell again, and stay to the end."
        })+"”";
    }
    private int wishes;
    private static readonly TamagochiAttentionOwner Eyes=TamagochiAttentionOwner.Runtime("WildPets");
    private void Hold(bool take)
    {
        persimmon=take;inHand?.QueueFree();inHand=null;if(!take)return;
        inHand=new Node3D{Name="PersimmonInHand"};AddChild(inHand);inHand.AddChild(new MeshInstance3D{Mesh=new SphereMesh{Radius=.085f,Height=.145f,RadialSegments=14,Rings=8},MaterialOverride=new StandardMaterial3D{AlbedoColor=new("ec7a26"),Roughness=.38f}});
        inHand.AddChild(new MeshInstance3D{Mesh=new CylinderMesh{TopRadius=.045f,BottomRadius=.05f,Height=.014f,RadialSegments=4},Position=Vector3.Up*.070f,MaterialOverride=new StandardMaterial3D{AlbedoColor=new("6f7a3a"),Roughness=.9f}});
    }
    private void Ring(Vector3 p)
    {
        bell?.Play();var w=Get(Kind.Dancer);
        foreach(var other in wild)if(other!=w && other.Now is Doing.Idle or Doing.Walk)Look(other,BambooShrine.On(BambooShrine.Bell,3),3);
        if(w.Now is Doing.Dance or Doing.Flee or Doing.Hide)return;
        w.Spot=w.Pet.Pet.State.CanAct && p.X>0 ? Ground(new(-2.0f,-18.8f)) : Ground(new(2.0f,-18.8f));w.Count=0;w.Near=0;Enter(w,Doing.Dance);Go(w,w.Spot,true);
    }
    private void Pour(Vector3 p)
    {
        if(drops!=null){drops.GlobalPosition=BambooShrine.On(BambooShrine.Basin,1.0f)+(BambooShrine.On(BambooShrine.Basin)-p with{Y=BambooShrine.On(BambooShrine.Basin).Y}).Normalized()*-.4f;drops.Restart();drops.Emitting=true;}
        var w=Get(Kind.Splasher);TamagochiSounds.Play(w.Pet.Art,"rattle");
        if(Flat(w.At,p)>9 || w.Now is Doing.Flee or Doing.Hide or Doing.Glad)return;
        if(w.Now!=Doing.Splash){w.Count=0;w.Spot=Ground(BambooShrine.Basin+(new Vector2(p.X,p.Z)-BambooShrine.Basin).Rotated(1.15f).Normalized()*1.75f);Enter(w,Doing.Splash);Go(w,w.Spot,true);}
        if(w.Near>.9f || w.Count==0){w.Count++;w.Near=0;}
    }

    // ---- Moving and showing ----
    private Vector3 Ground(Vector2 p)=>nav==null ? BambooShrine.On(p) : nav.Nearest(BambooShrine.On(p));
    private ExpeditionNavigation? nav;
    private static void Enter(Wild w,Doing now){w.Now=now;w.Time=0;ImportedTamagochi.EndFindPose(w.Pet.Art,w);}
    private void Go(Wild w,Vector3 to,bool run)
    {w.Spot=to;w.Pet.Tiptoe=!run;w.Pet.Play="wild";w.Pet.SetIntent(ExpeditionIntent.Explore,to,60);}
    private void Sleep(Wild w){w.Pet.Play=null;w.Pet.Pet.State.Energy=30;w.Pet.SetIntent(ExpeditionIntent.Sleep,w.At,9999);w.Now=Doing.Asleep;w.Time=0;w.Near=0;}
    private bool There(Wild w,float near=.6f)=>w.Pet.AtGoal || Flat(w.At,w.Spot)<near;
    private static void Show(Wild w,TamagochiFindGesture gesture,float t,float seconds,float dt)
    {
        ImportedTamagochi.FindPose(w.Pet.Art,w,gesture,t,seconds,w.Pet.Action);if(ImportedTamagochi.FindSound(gesture,t-dt,t) is {} cue)TamagochiSounds.Play(w.Pet.Art,cue);
    }
    private static void Look(Wild w,Vector3 at,float seconds=.25f)=>ImportedTamagochi.Attend(w.Pet.Art,Eyes,at,60,seconds);
    private static void Idea(Wild w,string? sign,bool happy=false)=>w.Pet.Art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.SetIdea(Eyes,sign,happy);
    private void Flee(Wild w,Vector3 player,string why)
    {
        TamagochiSounds.Play(w.Pet.Art,"yelp");var to=Covers.Select(Ground).OrderByDescending(c=>Flat(c,player)-.55f*Flat(c,w.At)).First();Enter(w,Doing.Flee);Go(w,to,true);w.Count=0;w.Near=0;Idea(w,"!");
        if(told<=0 && why!=""){told=14;Message(why,5);}
    }
    // One more step towards each other.
    private void Win(Wild w,string first,string then,string friends)
    {
        int now=Math.Min(Trusts,Trust(w.Kind)+1);bool was=Friend(w.Kind);Progress.Element("trust-"+(int)w.Kind).Value=now;Progress.Revision++;w.Rest=Pause;w.Gesture=now>=Trusts ? TamagochiFindGesture.Hug : TamagochiFindGesture.Cheer;Enter(w,Doing.Glad);Go(w,w.At,false);Idea(w,"♥",true);
        if(was)return;
        string text=now==1 ? first : now==2 ? then : friends;
        if(now>=Trusts)
        {
            string gift=FruitKinds.Growable[((int)w.Kind+1)%FruitKinds.Growable.Length];if(SaveData.SeedCount(gift)<12)SaveData.SeedBag[gift]=SaveData.SeedCount(gift)+1;
            text+=$" It leaves something in your hand: a seed ({gift}). One more lantern is burning.";
            if(Friends==Enum.GetValues<Kind>().Length && SaveData.Expedition.AreaFlags.TryGetValue(Area,out var flags))flags.Add("wild-friends");
        }
        Message(text,9);SaveRequested();
    }

    internal override void Advance(float dt,CharacterBody3D player,ExpeditionTeam? team)
    {
        if(SaveData==null || team==null || dt<=0)return;
        nav=team.Navigation;if(wild.Count==0)Populate(nav);
        var p=player.Position;speed=lastPlayer.Y<-900 ? 0 : Mathf.Lerp(speed,Flat(p,lastPlayer)/dt,1-Mathf.Exp(-8*dt));lastPlayer=p;still=speed<.35f ? still+dt : 0;time+=dt;told-=dt;
        if(inHand!=null)inHand.GlobalPosition=p+player.GlobalBasis.Z*.32f+Vector3.Up*.95f;
        glow=Mathf.MoveToward(glow,CairnMission.Gloom,dt*.4f);
        for(int i=0;i<BambooShrine.Fires.Count;i++)
        {bool paper=i>=6;float want=paper ? .25f+1.1f*glow : i<Friends ? .8f+1.3f*glow+.18f*Mathf.Sin(time*3+i*2) : 0;BambooShrine.Fires[i].EmissionEnergyMultiplier=Mathf.MoveToward(BambooShrine.Fires[i].EmissionEnergyMultiplier,want,dt);}
        foreach(var w in wild)
        {
            var state=w.Pet.Pet.State;if(w.Now!=Doing.Asleep)state.Energy=95;state.Fullness=90;w.Time+=dt;w.Rest-=dt;w.Pet.HoldSocial(9);
            w.Pet.Advance(dt,nav,p,null);Live(w,dt,player);
        }
    }
    private void Live(Wild w,float dt,CharacterBody3D player)
    {
        var p=player.Position;float far=Flat(p,w.At);bool friend=Friend(w.Kind);int trust=Trust(w.Kind);
        // Haste frightens everybody who does not know the player well; the quick one loves it.
        if(!friend && w.Kind!=Kind.Racer && w.Now is Doing.Idle or Doing.Walk or Doing.Come or Doing.Trail or Doing.Splash && speed>4.4f && far<4.6f-trust){Flee(w,p,"Too quick. They are wild here.");return;}
        switch(w.Now)
        {
            case Doing.Idle:Idle(w,dt,player,far,friend);break;
            case Doing.Walk:
                if(w.Kind==Kind.Gourmand && persimmon && w.Rest<=0 && far<13 && still>1){Enter(w,Doing.Come);w.Wait=0;Idea(w,"?");break;}
                if(There(w) || w.Time>16){Enter(w,Doing.Idle);w.Wait=3.5f+5*random.NextSingle();w.Gesture=Habit(w.Kind);}break;
            case Doing.Flee:
                if(There(w,1) || w.Time>12){Enter(w,Doing.Hide);Idea(w,null);}break;
            case Doing.Hide:
                w.Pet.Face(p,dt*3);if(far<11)Look(w,p+Vector3.Up);Show(w,TamagochiFindGesture.Peek,Mathf.PosMod(w.Time,4),4,dt);
                if(far<2.6f && speed>1.5f && w.Time>1){Flee(w,p,"");break;}
                if(w.Time>9){Enter(w,Doing.Walk);Go(w,Ground(Of(w.Kind).Home),false);}break;
            case Doing.Asleep:
                if(far<5 && speed>3 || far<2 && speed>1.9f){Wake(w);Flee(w,p,"It started out of its sleep.");break;}
                if(far<2.7f && still>.5f && w.Rest<=0)w.Near+=dt;else w.Near=Mathf.Max(0,w.Near-dt*.3f);
                if(w.Near>8){w.Near=0;Wake(w);Enter(w,Doing.Wake);}break;
            case Doing.Wake:
                w.Pet.Face(p,dt*3);Show(w,TamagochiFindGesture.Yawn,w.Time,2.6f,dt);
                if(w.Time>2.7f)Win(w,"It opens one eye. You are still there. Nobody has ever just stayed.","It moves over a little, as if the place beside it were yours.","It puts its head on your foot and goes on sleeping there. That is what a friend is.");break;
            case Doing.Race:Race(w,dt,p,far);break;
            case Doing.Laugh:
                w.Pet.Face(p,dt*4);Show(w,TamagochiFindGesture.Wave,w.Time,2.4f,dt);if(w.Time>2.5f){w.Rest=8;Enter(w,Doing.Idle);w.Wait=3;}break;
            case Doing.Come:
                if(!persimmon || far>16){Enter(w,Doing.Walk);Go(w,Ground(Of(w.Kind).Home),false);break;}
                Look(w,p+Vector3.Up*.9f);if(speed>1.6f){Flee(w,p,"It wanted to come. Hold still.");break;}
                if(far<1.25f){Hold(false);Enter(w,Doing.Eat);Go(w,w.At,false);}else if((w.Wait-=dt)<=0){w.Wait=.5f;var way=(w.At-p) with{Y=0};w.Pet.Tiptoe=far<4.5f;w.Pet.Play="wild";w.Spot=nav!.Nearest(p+way.Normalized()*.95f);w.Pet.UpdateGoal(w.Spot);if(w.Time>14 && w.Pet.AtGoal && far<2.2f){Hold(false);Enter(w,Doing.Eat);}}
                break;
            case Doing.Eat:
                w.Pet.Face(p,dt*4);Show(w,TamagochiFindGesture.Munch,Mathf.PosMod(w.Time,1.5f),1.5f,dt);
                if(w.Time>4.4f)Win(w,"Half a persimmon is gone at once. The other half it carries round the corner.","This time it eats beside you. It leaves you the stones.","It holds its half up to you. For somebody who is always hungry, that is the greatest gift there is.");break;
            case Doing.Splash:
                w.Near+=dt;if(!There(w,.9f) && w.Time<9)break;w.Pet.Face(BambooShrine.On(BambooShrine.Basin),dt*5);
                Show(w,w.Near<1.6f ? TamagochiFindGesture.Splash : TamagochiFindGesture.Watch,Mathf.PosMod(w.Near,2.2f),2.2f,dt);
                if(w.Count>=3 && w.Near>1.5f){if(w.Rest>0){Enter(w,Doing.Idle);break;}Win(w,"It shakes itself from the ears to the feet, all over you. Now you are even.","It has filled its paws already before you touched the ladle.","It stands with you in the rain you have made, and is happy like a whole pond.");}
                else if(w.Near>9){Enter(w,Doing.Idle);w.Wait=2;}break;
            case Doing.Trail:Trail(w,dt,player,far);break;
            case Doing.Poke:
                w.Pet.Face(p,dt*6);Show(w,TamagochiFindGesture.Poke,w.Time,2.2f,dt);
                if(w.Time>2.2f)Win(w,"Something touches your back, very lightly. When you look, there is only a shadow that waves.","It touches your back and does not run away at once.","It steps out from behind you and stands beside you, where everybody can see it.");break;
            case Doing.Dance:Dance(w,dt,p,far);break;
            case Doing.Glad:
                w.Pet.Face(p,dt*4);Show(w,w.Gesture,Mathf.PosMod(w.Time,2.4f),2.4f,dt);if(w.Time>4.7f){Idea(w,null);if(w.Kind==Kind.Sleeper){Sleep(w);break;}Enter(w,Doing.Idle);w.Wait=2;}break;
            case Doing.Greet:
                w.Pet.Face(p,dt*5);Look(w,p+Vector3.Up);Show(w,TamagochiFindGesture.Wave,w.Time,2.6f,dt);if(w.Time>2.7f){Enter(w,Doing.Idle);w.Wait=4;}break;
            case Doing.Stroked:
                w.Pet.Face(p,dt*6);Show(w,w.Gesture,w.Time,3.2f,dt);if(w.Time>.3f && w.Time-dt<=.3f)Idea(w,"♥",true);if(w.Time>3.3f){Idea(w,null);Enter(w,Doing.Idle);w.Wait=3;}break;
        }
    }
    private static TamagochiFindGesture Habit(Kind kind)=>kind switch{Kind.Racer=>TamagochiFindGesture.Cheer,Kind.Gourmand=>TamagochiFindGesture.Sniff,Kind.Splasher=>TamagochiFindGesture.DipPaw,Kind.Shadow=>TamagochiFindGesture.Peek,Kind.Dancer=>TamagochiFindGesture.Twirl,_=>TamagochiFindGesture.Yawn};
    private void Wake(Wild w){w.Pet.Pet.State.Energy=95;w.Pet.Play="wild";w.Pet.SetIntent(ExpeditionIntent.Observe,w.At,60);}
    private static bool Seen(CharacterBody3D player,Wild w,float how){var to=(w.At-player.Position) with{Y=0};return to.LengthSquared()>.01f && player.GlobalBasis.Z.Dot(to.Normalized())>how;}
    private void Idle(Wild w,float dt,CharacterBody3D player,float far,bool friend)
    {
        var p=player.Position;w.Wait-=dt;
        if(friend && !w.Greeted && far<8 && speed<4){w.Greeted=true;Enter(w,Doing.Greet);return;}
        if(far<7 && still>.3f){Look(w,p+Vector3.Up*1.1f);w.Pet.Face(p,dt*1.2f);}
        if(w.Rest<=0)
            switch(w.Kind)
            {
                case Kind.Racer when far<6.5f && w.Time>1:
                    w.Count=w.Away=0;w.Step=0;w.Lap=Enumerable.Range(0,Laps.Length).OrderBy(i=>Flat(Ground(Laps[i]),w.At)-.4f*Flat(Ground(Laps[i]),p)).First();Enter(w,Doing.Race);Go(w,Ground(Laps[w.Lap]),true);Idea(w,"!",true);TamagochiSounds.Play(w.Pet.Art,"cheer");if(told<=0){told=12;Message("It hops, looks at you and runs. That was an invitation.",5);}return;
                case Kind.Gourmand when persimmon && far<13 && still>1:w.Wait=0;Enter(w,Doing.Come);Go(w,w.At,false);Idea(w,"?");return;
                case Kind.Shadow when far is <10 and >2.2f && speed>.6f && !Seen(player,w,.2f):w.Count=w.Away=0;Enter(w,Doing.Trail);Go(w,w.At,false);return;
            }
        Show(w,w.Gesture,Mathf.PosMod(w.Time,4.2f),2.8f,dt);
        if(w.Wait>0)return;
        if(w.Kind==Kind.Sleeper){if(Flat(w.At,Ground(Of(w.Kind).Home))<2)Sleep(w);else{Enter(w,Doing.Walk);Go(w,Ground(Of(w.Kind).Home),false);}return;}
        var haunts=Of(w.Kind).Haunts;var to=Ground(haunts[random.Next(haunts.Length)]);
        // Friends like to be where the player is.
        if(friend && far is >4 and <16 && random.NextSingle()<.45f)to=nav!.Nearest(p+(w.At-p with{Y=w.At.Y}).Normalized()*2.2f);
        Enter(w,Doing.Walk);Go(w,to,w.Kind==Kind.Racer);
    }
    // Round the court: whoever stays close for long enough has won, though nobody would say who.
    private void Race(Wild w,float dt,Vector3 p,float far)
    {
        if(far<5.2f && speed>1.8f)w.Count+=dt;w.Away=far>9 ? w.Away+dt : 0;
        if(There(w,1.1f)){w.Lap=(w.Lap+1)%Laps.Length;w.Step++;w.Spot=Ground(Laps[w.Lap]);w.Pet.Play="wild";w.Pet.Tiptoe=false;w.Pet.UpdateGoal(w.Spot);}
        if(w.Count>=7){Win(w,"It stops so suddenly that you nearly fall over it. It is out of breath, and so are you.","Side by side for a whole round! It shows you its favourite corner.","It slows down and runs beside you instead of in front of you.");return;}
        if(w.Time>32 || w.Away>5){Idea(w,null);Enter(w,Doing.Laugh);Go(w,w.At,false);}
    }
    private void Trail(Wild w,float dt,CharacterBody3D player,float far)
    {
        var p=player.Position;var facing=player.GlobalBasis.Z;
        if(far<9 && Seen(player,w,.55f)){w.Near+=dt;w.Pet.UpdateGoal(w.At);Show(w,TamagochiFindGesture.Peek,Mathf.Min(w.Near,.9f),2,dt);if(w.Near>1.3f){w.Near=0;Flee(w,p,"Something dark was behind you. It does not like to be looked at.");}return;}
        w.Near=Mathf.Max(0,w.Near-dt);if(far>16 || w.Time>70){Enter(w,Doing.Idle);w.Wait=1;w.Rest=5;return;}
        if(speed>.6f && far<6.5f)w.Count+=dt;w.Wait-=dt;
        float gap=w.Count>10 ? .95f : 2.5f;if(w.Wait<=0){w.Wait=.35f;w.Spot=nav!.Nearest(p-facing*gap);w.Pet.Tiptoe=far<4;w.Pet.Play="wild";w.Pet.UpdateGoal(w.Spot);}
        if(w.Count>10 && still>.4f && far<1.7f){Enter(w,Doing.Poke);Go(w,w.At,false);}
    }
    private void Dance(Wild w,float dt,Vector3 p,float far)
    {
        if(!There(w,.8f) && w.Time<10 && w.Count==0)return;
        if(w.Count==0)w.Time=0;w.Count+=dt;float t=w.Count;if(t<14)w.Pet.Face(w.At+new Vector3(Mathf.Sin(t*.9f),0,Mathf.Cos(t*.9f)),dt*2);
        var step=((int)(t/2.2f)%4) switch{0=>TamagochiFindGesture.Twirl,1=>TamagochiFindGesture.Cheer,2=>TamagochiFindGesture.Twirl,_=>TamagochiFindGesture.Wave};Show(w,step,Mathf.PosMod(t,2.2f),2.2f,dt);
        foreach(var other in wild)if(other!=w && other.Now==Doing.Idle && Flat(other.At,w.At)<10)Look(other,w.At+Vector3.Up*.4f);
        if(far>10 || speed>3.4f)w.Near+=dt;
        if(t<14)return;
        if(w.Near>2.5f || w.Rest>0){if(w.Near>2.5f)Message("It has danced to the end. Nobody was watching any more.",5);Enter(w,Doing.Idle);w.Wait=3;return;}
        Win(w,"The dance is over. It bows to the bell, and then, a little, to you.","It looks for you first, and only then begins to dance.","At the end it takes your hand and turns you round once. Now you have danced here too.");
    }
    // ---- For checks ----
    // The player was put somewhere, not running.
    internal void PlacedForCheck(){lastPlayer=new(0,-999,0);speed=0;}
    internal void TrustForCheck(Kind kind,int value)=>Progress.Element("trust-"+(int)kind).Value=value;
    internal string State()=>string.Join(" | ",wild.Select(w=>$"{w.Kind} {w.Now} {w.Time:0.0} count {w.Count:0.0} trust {Trust(w.Kind)} at {w.At}"));
}
