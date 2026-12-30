using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Food=Mori.BirchGrove.Food;
using Clearing=Mori.BirchGrove.Clearing;

namespace Mori;

// "The quiet guest". Somebody shy lives among the birches. Three traces tell, without saying it, what it eats, where it
// feels safe and how it wants to be met; in every game the answer is another one. Then only patience helps: lay the
// food down, step back, stand still, and let the calmest Pet do what the player cannot.
internal sealed partial class FawnMission : PlaceMission
{
    internal enum Doing { Away,Peek,Come,Listen,Eat,Look,Meet,Touch,Flee,Home }
    internal override string Area=>WorldCatalog.Birches;
    internal Food Likes=>(Food)Progress.Element("likes").Value;
    internal Clearing Sleeps=>(Clearing)Progress.Element("sleeps").Value;
    internal Food InHand { get; private set; }
    internal (Clearing Where,Food What) Laid { get; private set; }
    internal Doing Now { get; private set; }=Doing.Away;
    internal float Alarm { get; private set; }
    internal int Frights { get; private set; }
    internal Node3D Fawn { get; private set; }=null!;
    internal FawnWatch? Watch { get; private set; }
    internal Vector3 At { get; private set; }
    internal bool Seen=>Now!=Doing.Away;
    private readonly Dictionary<string,Node3D> pieces=new(StringComparer.Ordinal);
    private Node3D head=null!;
    private readonly Node3D[] legs=new Node3D[4];
    private readonly Node3D[] plates=new Node3D[4];
    private Node3D? handful;
    private readonly Random random=new();
    private ExpeditionTeam? team;
    private float time,wait,stride,speed,turn,headDown,hop,playerSpeed,told,visits;
    private Vector3 lastPlayer=new(0,-999,0);
    private Vector3[] path=Array.Empty<Vector3>();
    private int next;
    private string blame="";

    internal override void Bind(PetState owner)
    {
        base.Bind(owner);
        if(Progress.Element("likes").Value is <1 or >3)Progress.Element("likes").Value=random.Next(1,4);
        if(Progress.Element("sleeps").Value is <1 or >3)Progress.Element("sleeps").Value=random.Next(1,4);
        BuildTraces();
        if(Progress.Completed)Settle();
    }
    internal void ChooseForCheck(Food likes,Clearing sleeps){Progress.Element("likes").Value=(int)likes;Progress.Element("sleeps").Value=(int)sleeps;BuildTraces();}

    // ---- The traces ----
    internal static string Title(string trace)=>trace switch{"supper"=>"What is left of a supper","wool"=>"White wool",_=>"Small prints"};
    internal string Tells(string trace)=>trace switch
    {
        "supper"=>Likes switch
        {
            Food.Rowan=>"Somebody has eaten here. The mushrooms are bitten once and spat out, the caps of the acorns are still closed. Only small round stones lie in a neat heap, and the moss is stained red.",
            Food.Acorn=>"Somebody has eaten here. An apple was rolled aside by a nose, the red berries are trodden into the moss. But every little cap on the ground is empty.",
            _=>"Somebody has eaten here. Red berries and acorns lie untouched where the wind left them. Between them a thin brown stalk with two pips, and nothing else."
        },
        "wool"=>Sleeps switch
        {
            Clearing.Ferns=>"A tuft of white wool, low on a branch. Fine brown dust falls out of it, the kind that sits under green feathers in the shade. It is damp, as if from low ground.",
            Clearing.Stones=>"A tuft of white wool, low on a branch. It is rubbed flat, with grey grit and a crumb of dry moss in it. Somebody likes to have its back against something that holds the sun.",
            _=>"A tuft of white wool, low on a branch. Curls of thin white bark have caught in it, on the upper side: as if there were a roof where it sleeps."
        },
        _=>"Two rows of prints. One leaps away from the path, four steps in one: somebody came running. The other comes back slowly, and ends beside the marks of a Pet that sat there for a long, long time."
    };
    private bool Read(string trace)=>Progress.Element("read-"+trace).Value>0;
    internal int ReadCount=>BirchGrove.Traces.Count(t=>Read(t.Id));
    private readonly List<Node3D> traceArt=new();
    internal void BuildParts()
    {
        // Here already, not with the traces: the team looks round for things once, before the story knows its owner.
        foreach(var (id,kind,at,height) in BirchGrove.Traces.Select(t=>(t.Id,DiscoveryKind.Unknown,t.At,1.1f)).Concat(BirchGrove.Finds.Select(f=>(f.Id,f.Kind,f.At,1.25f))))
        {
            var place=new Node3D { Name="Find-"+id,Position=BirchGrove.On(at) };AddChild(place);
            place.AddChild(new DiscoveryInterest { Definition=new(WorldCatalog.Birches+"/"+id,kind,new(at.X,place.Position.Y,at.Y),9,.9f,DiscoveryReaction.Inspect|DiscoveryReaction.Share,LookHeight:.12f,AreaId:WorldCatalog.Birches),VisibilityRoot=place,LabelHeight=height });
        }
        Fawn=new Node3D { Name="Fawn",Visible=false };AddChild(Fawn);
        if(DisplayServer.GetName()!="headless")
        {
            MeadowFindArt.Attach(Fawn,"fawn",Transform3D.Identity);head=new Node3D { Position=new(0,.70f,.245f) };Fawn.AddChild(head);MeadowFindArt.Attach(head,"fawn-head",Transform3D.Identity);
            for(int i=0;i<4;i++){legs[i]=new Node3D { Position=new((i%2==0 ? -1 : 1)*.066f,.47f,i<2 ? .155f : -.175f) };Fawn.AddChild(legs[i]);MeadowFindArt.Attach(legs[i],i<2 ? "fawn-fore" : "fawn-hind",Transform3D.Identity);}
        }
        foreach(var (kind,at,_) in BirchGrove.Clearings)
        {
            var plate=new Node3D { Name="Plate"+kind,Position=BirchGrove.On(at) };AddChild(plate);plates[(int)kind]=plate;
            GardenArt.Surface(plate,NatureModels.Rock(77),new(0,.03f,0),new(.44f,.10f,.38f),NatureModels.StoneMaterial());
        }
    }
    private void BuildTraces()
    {
        foreach(var old in traceArt)old.QueueFree();traceArt.Clear();
        foreach(var (id,at) in BirchGrove.Traces)
        {
            var place=new Node3D { Name="Trace-"+id,Position=BirchGrove.On(at),Scale=Vector3.One*(id=="supper" ? 1.75f : id=="wool" ? 1.35f : 1) };AddChild(place);traceArt.Add(place);
            if(id=="wool")Barrier.Round(this,place.Position,.13f,1.6f);
            MeshInstance3D Ball(Vector3 p,Vector3 size,string color){var ball=GardenArt.Ball(place,p,size,new(color));ball.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;return ball;}
            if(id=="prints")
            {
                for(int i=0;i<9;i++)foreach(int side in new[]{-1,1})
                {
                    var p=at+new Vector2(-1.1f+i*.27f,side*.075f+.25f*Mathf.Sin(i*.5f));var print=Ball(BirchGrove.On(p,.012f)-place.Position,new(.035f,.008f,.055f),"4d3a28");print.Rotation=new(0,Mathf.Pi/2+side*.15f,0);
                }
                for(int i=0;i<3;i++)foreach(int side in new[]{-1,1})Ball(BirchGrove.On(at+new Vector2(-.8f+i*1.0f,-.62f+side*.09f),.012f)-place.Position,new(.055f,.009f,.075f),"3f2f22");
                Ball(BirchGrove.On(at+new Vector2(1.25f,.25f),.014f)-place.Position,new(.17f,.010f,.15f),"5a4631");foreach(int side in new[]{-1,1})Ball(BirchGrove.On(at+new Vector2(1.45f,.25f+side*.09f),.014f)-place.Position,new(.05f,.010f,.035f),"4d3a28");
            }
            else if(id=="wool")
            {
                GardenArt.Surface(place,new CylinderMesh { TopRadius=.045f,BottomRadius=.07f,Height=.95f,RadialSegments=8 },new(0,.46f,0),Vector3.One,GardenArt.Material(new("6d5a48")));
                var arm=GardenArt.Surface(place,new CylinderMesh { TopRadius=.014f,BottomRadius=.03f,Height=.6f,RadialSegments=6 },new(.24f,.62f,.05f),Vector3.One,GardenArt.Material(new("6d5a48")));arm.Rotation=new(0,0,-1.15f);
                for(int i=0;i<9;i++)Ball(new(.20f+.035f*(i%4),.56f-.03f*(i%3)+.02f*Mathf.Sin(i),.03f+.03f*(i%2)),Vector3.One*(.035f+.012f*(i%3)),"f6f1e6");
                string bit=Sleeps switch{Clearing.Ferns=>"7b5a34",Clearing.Stones=>"8f938c",_=>"e9e2d2"};for(int i=0;i<6;i++)Ball(new(.19f+.03f*i,.53f+.015f*(i%2),.075f),new(.010f,Sleeps==Clearing.OldBirch ? .022f : .010f,.010f),bit);
            }
            else
            {
                for(int i=0;i<3;i++)
                {
                    var p=new Vector3(-.35f+i*.24f,0,.12f*(i%2));GardenArt.Cylinder(place,p+Vector3.Up*.05f,.022f,.10f,new("efe6d2"));Ball(p+Vector3.Up*.115f,new(.075f,.045f,i==1 ? .040f : .075f),"b5764a");
                }
                void Rest(Food kind,Vector3 p,bool eaten)
                {
                    if(kind==Food.Rowan)for(int i=0;i<(eaten ? 12 : 5);i++)Ball(p+new Vector3(.028f*(i%4),.012f+(eaten ? .014f*(i/4) : 0),.028f*(i/4)),Vector3.One*(eaten ? .012f : .034f),eaten ? "c9a57a" : "d8402f");
                    else if(kind==Food.Acorn)for(int i=0;i<4;i++){var cap=Ball(p+new Vector3(.07f*(i%2)+.02f*i,.02f,.08f*(i/2)),new(.032f,.020f,.032f),"6f4f2c");if(!eaten)Ball(cap.Position+Vector3.Right*.035f,new(.045f,.028f,.028f),"a8743a");}
                    else if(eaten){GardenArt.Cylinder(place,p+Vector3.Up*.03f,.008f,.09f,new("6f4f2c")).Rotation=new(1.3f,.4f,0);foreach(int s in new[]{-1,1})Ball(p+new Vector3(s*.03f,.012f,.03f),new(.010f,.007f,.016f),"3a261a");}
                    else Ball(p+Vector3.Up*.07f,Vector3.One*.085f,"f0b93c");
                }
                int place3=0;foreach(var kind in new[]{Food.Rowan,Food.Acorn,Food.Apple})Rest(kind,new(-.30f+.32f*place3++,0,-.30f+.1f*(place3%2)),kind==Likes);
                if(Likes==Food.Rowan)Ball(new(-.24f,.004f,-.20f),new(.14f,.006f,.11f),"a8483a");
            }
        }
    }

    // ---- The keys ----
    internal const string InYourHand="In your hand: ";
    private static Vector3 Spot(Vector2 at)=>BirchGrove.On(at);
    private string? TraceAt(Vector3 p)=>BirchGrove.Traces.Where(t=>Flat(p,Spot(t.At))<1.75f).Select(t=>t.Id).FirstOrDefault();
    private Food FoodAt(Vector3 p)=>BirchGrove.Foods.Where(f=>Flat(p,Spot(f.At))<2.5f).Select(f=>f.Kind).FirstOrDefault();
    private Clearing ClearingAt(Vector3 p)=>BirchGrove.Clearings.Where(c=>Flat(p,Spot(c.At))<1.9f).Select(c=>c.Kind).FirstOrDefault();
    private static string Name(Food kind)=>BirchGrove.Foods.First(f=>f.Kind==kind).Name;
    private static string Name(Clearing kind)=>BirchGrove.Clearings.First(c=>c.Kind==kind).Name;
    internal override bool Interact(CharacterBody3D player)
    {
        var p=player.Position;
        if(TraceAt(p) is {} trace)
        {
            bool first=!Read(trace);Progress.Element("read-"+trace).Value=1;Message(Title(trace)+" · "+Tells(trace),14);if(first)SaveRequested();return true;
        }
        // Its food can always be picked, for the Pets too, also when the story is over.
        if(FoodAt(p) is var food && food!=Food.None)
        {
            if(InHand==food)return false;
            Take(food);Message("You take a handful of "+Name(food)+".",4);return true;
        }
        if(Progress.Completed)return false;
        if(ClearingAt(p) is var where && where!=Clearing.None)
        {
            if(Laid.Where==where)
            {
                var back=Laid.What;Clear();if(InHand==Food.None){Take(back);Message("You take the "+Name(back)+" back.",4);return true;}
            }
            if(InHand==Food.None)return false;
            Clear();Laid=(where,InHand);Show(plates[(int)where],InHand,"Meal");Take(Food.None);Now=Doing.Away;wait=0;told=0;Alarm=0;Fawn.Visible=false;
            Message($"The {Name(Laid.What)} lie on the flat stone. It will not come while somebody stands beside them.",7);return true;
        }
        return false;
    }
    private void Clear()
    {
        if(Laid.Where!=Clearing.None && pieces.Remove("Meal",out var meal))meal.QueueFree();
        Laid=default;Watch?.Finish("Nothing lies there any more");
    }
    private void Show(Node3D at,Food kind,string name)
    {
        var heap=new Node3D { Name=name };at.AddChild(heap);if(name=="Meal")pieces["Meal"]=heap;
        string color=BirchGrove.Foods.First(f=>f.Kind==kind).Color;
        for(int i=0;i<(kind==Food.Apple ? 3 : 9);i++)
        {
            float a=i*2.39996f,r=(kind==Food.Apple ? .085f : .035f)*Mathf.Sqrt(i+.2f);
            GardenArt.Ball(heap,new(Mathf.Cos(a)*r*1.3f,(name=="Meal" ? .095f : 0)+(kind==Food.Apple ? .05f : .02f),Mathf.Sin(a)*r*1.3f),kind==Food.Apple ? new(.075f,.07f,.075f) : kind==Food.Acorn ? new(.028f,.04f,.028f) : Vector3.One*.033f,new(color));
        }
    }
    // In the game the handful is a real thing in the hands (GardenGame.SiteMission): it can be offered, thrown and set down.
    internal bool RealHands;
    internal void EmptyHand()=>Take(Food.None);
    private void Take(Food kind)
    {
        InHand=kind;handful?.QueueFree();handful=null;
        if(kind!=Food.None && !RealHands){Show(this,kind,"Handful");handful=GetNode<Node3D>("Handful");handful.Name="HandfulOf"+kind;}
    }
    internal override bool Ask(CharacterBody3D player,ExpeditionTeam team)
    {
        if(TraceAt(player.Position) is not {} trace)return false;
        Ready(team);
        var goal=trace=="supper" ? BirchGrove.Foods.First(f=>f.Kind==Likes).At : trace=="wool" ? BirchGrove.Clearings.First(c=>c.Kind==Sleeps).At : (Vector2?)null;
        if(!Watch!.Nose(player.Position,Spot(BirchGrove.Traces.First(t=>t.Id==trace).At),goal is {} g ? Spot(g) : null))Message("Nobody is free to have a sniff right now.",4);
        return true;
    }
    internal override string Hint(CharacterBody3D player,ExpeditionTeam? team)
    {
        var p=player.Position;
        if(TraceAt(p) is {} trace)return $"E: Look closely · {Title(trace)}   |   F: Ask a Pet to sniff";
        if(FoodAt(p) is var food && food!=Food.None && food!=InHand)return "E: Take "+Name(food);
        if(Progress.Completed)return Now==Doing.Home && Flat(p,At)<5 ? "It knows you. Walk slowly." : InHand!=Food.None ? InYourHand+Name(InHand) : "";
        if(ClearingAt(p) is var where && where!=Clearing.None)
        {
            if(Laid.Where==where && InHand==Food.None)return $"{Name(where)}   |   E: Take the {Name(Laid.What)} back";
            return InHand!=Food.None ? $"{Name(where)}   |   E: Lay the {Name(InHand)} down here" : Name(where);
        }
        if(Laid.Where!=Clearing.None && Flat(p,Meal)<26)
        {
            if(Now is Doing.Away && Flat(p,Meal)<8)return "Step back";
            if(Now is Doing.Away or Doing.Peek or Doing.Come or Doing.Listen or Doing.Eat or Doing.Look or Doing.Meet or Doing.Touch)return Alarm>.35f ? "It is frightened..." : Seen ? "Quiet now" : "Stand still and listen";
        }
        return InHand!=Food.None ? InYourHand+Name(InHand) : "";
    }
    internal string State(ExpeditionTeam t)=>$"{Now} wait {wait:0.0} alarm {Alarm:0.00} frights {Frights} at {At} meal {Laid} watch "+string.Join(",",Watch?.Runners.Select(r=>r.Pet.Pet.State.Name+" "+r.Stage+" "+r.Time.ToString("0")) ?? Array.Empty<string>())+" | "+string.Join(", ",t.Members.Select(m=>m.Pet.State.Name+" "+m.BusyWith+" "+m.Body.Position));
    private Vector3 Meal=>Laid.Where==Clearing.None ? Vector3.Zero : plates[(int)Laid.Where].GlobalPosition;

    // ---- The guest ----
    private void Ready(ExpeditionTeam now)
    {
        if(team==now && Watch!=null)return;
        Watch?.End();team=now;Watch=new FawnWatch(GetParent<Node3D>(),now.Navigation,now.Members,now.Discoveries,random.Next());
    }
    internal override void Advance(float dt,CharacterBody3D player,ExpeditionTeam? now)
    {
        if(SaveData==null)return;
        if(now!=null && !now.Ended)Ready(now);else{Watch?.End();Watch=null;team=null;}
        var p=player.Position;playerSpeed=lastPlayer.Y<-900 || dt<=0 ? 0 : Mathf.Lerp(playerSpeed,Flat(p,lastPlayer)/dt,1-Mathf.Exp(-8*dt));lastPlayer=p;
        if(handful!=null)handful.GlobalPosition=p+player.GlobalBasis.Z*.30f+Vector3.Up*.92f;
        time+=dt;Watch?.Step(dt,p,this);
        if(Now==Doing.Home){Live(dt,p);Draw(dt);return;}
        if(Laid.Where==Clearing.None || Progress.Completed){if(Now is not (Doing.Away or Doing.Flee))Flee("");if(Now==Doing.Flee)Run(dt);Draw(dt);return;}
        Fear(dt,p);
        switch(Now)
        {
            case Doing.Away:
            {
                bool quiet=playerSpeed<.35f && Flat(p,Meal)>=8 && Flat(p,Meal)<26;
                Watch?.Settle(Meal,p);wait=quiet ? wait+dt : Mathf.Max(0,wait-dt*2);told-=dt;
                bool right=Laid.Where==Sleeps,taste=Laid.What==Likes;
                if(wait<(right ? 8 : 16) || right && taste && Watch?.OnTheWay==true && wait<45)break;
                wait=0;
                if(!right){if(told<=0){told=40;Message("Nothing stirs. The "+Name(Laid.What)+" lie there untouched. Perhaps nobody feels safe in this place.",7);}break;}
                if(!Appear(p))break;
                blame="";Enter(taste ? Doing.Come : Doing.Peek);Message(taste ? "There, between the trunks..." : "White ears between the trunks!",4);break;
            }
            case Doing.Peek: // the place is right, the supper is not
                Turn(Meal,dt);speed=0;headDown=Mathf.MoveToward(headDown,time>1.5f && time<3.4f ? .45f : 0,dt*1.6f);
                if(time<5)break;Message("It sniffs, shakes its head and goes. That is not its supper.",6);Flee("");break;
            case Doing.Come:
                headDown=Mathf.MoveToward(headDown,0,dt*2);
                if(Follow(dt,1.15f)){Enter(Doing.Eat);break;}
                if(time>1.5f+1.4f*Mathf.PosMod(next*.37f,1)){Enter(Doing.Listen);TamagochiSounds.Play(Fawn,"sniff");}
                break;
            case Doing.Listen: // one paw up, ears turning
                speed=0;if(time>1.3f+Alarm*2)Enter(Doing.Come);break;
            case Doing.Eat:
                Turn(Meal,dt);speed=0;headDown=Mathf.MoveToward(headDown,.82f+.10f*Mathf.Sin(time*6),dt*2.2f);
                if(pieces.TryGetValue("Meal",out var meal))for(int i=0;i<meal.GetChildCount();i++)if(time>1.5f+i*6f/meal.GetChildCount())((Node3D)meal.GetChild(i)).Visible=false;
                if(time>8.5f)Enter(Doing.Look);break;
            case Doing.Look:
            {
                headDown=Mathf.MoveToward(headDown,0,dt*2);var friend=Friend(p);if(friend is {} f)Turn(f.At,dt);
                if(time<2.2f)break;
                if(friend is not {} to){if(time>9){Message("It has eaten and looks round. Nobody is there who would sit still with it. It will come again.",7);Flee("");Eaten();}break;}
                path=new[]{to.At+(At-to.At with{Y=At.Y}).Normalized()*(to.Pet==null ? .95f : .74f)};next=0;Enter(Doing.Meet);break;
            }
            case Doing.Meet:
                if(Friend(p) is not {} still){Enter(Doing.Look);break;}
                if(Follow(dt,.65f))Enter(Doing.Touch);break;
            case Doing.Touch:
                speed=0;if(Friend(p) is {} dear)Turn(dear.At,dt);headDown=Mathf.MoveToward(headDown,Friend(p)?.Pet==null ? .05f : .56f,dt);
                if(time-dt<.6f && time>=.6f)Watch?.Greet();
                if(time>5)Finish();break;
            case Doing.Flee:Run(dt);break;
        }
        Draw(dt);
    }
    private (Vector3 At,ExpeditionCompanion? Pet)? Friend(Vector3 player)=>Watch?.Sitting is {} pet ? (pet.Body.Position,pet) : team==null || team.Members.Count==0 ? (player,null) : null;
    private void Enter(Doing now){Now=now;time=0;if(now is Doing.Come && path.Length==0)next=0;}
    // From the far side of the trunks, never past somebody.
    private bool Appear(Vector3 player)
    {
        if(team==null)return false;var nav=team.Navigation;var side=(Meal-player) with{Y=0};float from=Mathf.Atan2(side.X,side.Z);
        foreach(float turned in new[]{0f,.45f,-.45f,.9f,-.9f,1.3f,-1.3f})foreach(float far in new[]{12f,10f,8f})
        {
            var start=Meal+new Vector3(Mathf.Sin(from+turned),0,Mathf.Cos(from+turned))*far;start.Y=nav.Height(start.X,start.Z);
            if(!nav.Safe(start) || Flat(start,player)<9 || team.Members.Any(m=>Flat(m.Body.Position,start)<4))continue;
            var way=nav.Path(start,Meal);if(way.Length<3)continue;
            var end=Meal+(start-Meal with{Y=start.Y}).Normalized()*.52f;path=way.Take(way.Length-1).Where(q=>Flat(q,Meal)>1.1f).Append(end).ToArray();next=0;At=start;turn=Mathf.Atan2((Meal-start).X,(Meal-start).Z);Fawn.Visible=true;stride=0;hop=0;Alarm=0;return true;
        }
        return false;
    }
    private bool Follow(float dt,float pace)
    {
        speed=Mathf.MoveToward(speed,pace,dt*2.5f);
        while(next<path.Length)
        {
            var way=(path[next]-At) with{Y=0};if(way.Length()<.10f){next++;continue;}
            var step=way.Normalized();turn=Mathf.LerpAngle(turn,Mathf.Atan2(step.X,step.Z),1-Mathf.Exp(-6*dt));At+=step*Mathf.Min(way.Length(),speed*dt);At=At with{Y=team?.Navigation.Height(At.X,At.Z) ?? BirchGrove.On(new(At.X,At.Z)).Y};stride+=speed*dt;return false;
        }
        speed=0;return true;
    }
    private void Turn(Vector3 to,float dt){var way=to-At;turn=Mathf.LerpAngle(turn,Mathf.Atan2(way.X,way.Z),1-Mathf.Exp(-4*dt));}
    // What frightens it: haste, somebody too near, and a Pet that cannot sit still.
    private void Fear(float dt,Vector3 player)
    {
        if(Now is Doing.Away or Doing.Flee){Alarm=0;return;}
        float before=Alarm,far=Flat(player,At),more=0;string why="";
        if(playerSpeed>2.6f && far<22){more+=1.1f;why="You were too quick.";}
        else if(playerSpeed>.3f && far<9){more+=.42f;why="You moved too close to it.";}
        if(far<4.2f && Friend(player)?.Pet!=null){more+=.55f;why="You stood too near.";}
        if(team!=null && team.Order!=ExpeditionOrder.Wait)
            foreach(var pet in team.Members)
            {
                if(Watch?.Has(pet)==true || pet.Held || pet.Sleeping || Flat(pet.Body.Position,At)>9)continue;
                float wild=HideAndSeek.Restless(pet.Pet.Id,pet.Pet.State)-.42f;if(wild<=0)continue;
                more+=.05f+.22f*wild;if(why=="")why=pet.Pet.State.Name+" could not keep still. Ask the Pets to wait (T).";
            }
        if(team!=null && team.Members.Any(m=>m.InFlight || m.Distressed)){more+=1;why="That was too loud.";}
        Alarm=more>0 ? Alarm+more*dt : Mathf.Max(0,Alarm-.16f*dt);if(why!="")blame=why;
        if(before<.5f && Alarm>=.5f && Now is Doing.Come or Doing.Eat){if(Now==Doing.Come)Enter(Doing.Listen);TamagochiSounds.Play(Fawn,"sniff");}
        if(Alarm>=1){Frights++;Message("It leaps away! "+blame,7);Flee(blame);}
    }
    private void Eaten(){if(pieces.Remove("Meal",out var meal))meal.QueueFree();Laid=default;}
    private void Flee(string why)
    {
        Watch?.Finish("It has gone");var from=At-lastPlayer;from.Y=0;var way=from.LengthSquared()<.01f ? Vector3.Forward : from.Normalized();float best=-1;path=Array.Empty<Vector3>();
        if(team!=null)for(int i=0;i<12;i++)
        {
            var dir=way.Rotated(Vector3.Up,(i%2==0 ? 1 : -1)*(i+1)/2*.35f);var goal=At+dir*24;goal=team.Navigation.Nearest(goal);float worth=Flat(goal,lastPlayer)-Flat(goal,At)*.1f-i*.4f;if(worth<=best)continue;
            var route=team.Navigation.Path(At,goal);if(route.Length>1){best=worth;path=route.Skip(1).ToArray();}
        }
        next=0;Enter(Doing.Flee);headDown=0;Alarm=0;wait=-6;
    }
    private void Run(float dt)
    {
        bool there=Follow(dt,6.2f);hop=Mathf.Abs(Mathf.Sin(stride*1.35f))*.34f;
        if(there || time>5){hop=0;Fawn.Visible=false;Enter(Doing.Away);wait=-6;if(Laid.Where!=Clearing.None && pieces.TryGetValue("Meal",out var meal) && meal.GetChildren().OfType<Node3D>().Any(b=>!b.Visible))foreach(var bit in meal.GetChildren().OfType<Node3D>())bit.Visible=true;}
    }
    private void Finish()
    {
        var friend=Watch?.Sitting?.Pet;Progress.Completed=true;Progress.Restoration=1;Progress.Revision++;
        if(!SaveData.Expedition.AreaFlags.TryGetValue(WorldCatalog.Birches,out var flags))SaveData.Expedition.AreaFlags[WorldCatalog.Birches]=flags=new();flags.Add("fawn-friend");
        RememberAll(team,"white-fawn","A white fawn came out of the birches, because everybody was quiet.",12);
        if(friend!=null)
        {
            friend.State.History.Record(TamagochiMemoryKind.AnimalSeen,"white-fawn",Area,"The white fawn touched my nose.",1,.95f);friend.State.GrowBond(4);
            Message($"It touches {friend.State.Name} with its nose. Nobody says a word. From now on it lives here without hiding.",10);
        }
        else Message("It touches your hand with its nose. From now on it lives here without hiding.",10);
        Eaten();Watch?.Finish("They are friends now",TamagochiActionOutcome.Success);SaveRequested();Settle();
    }
    // ---- Later: it does not hide any more ----
    private void Settle()
    {
        if(!Fawn.Visible){At=BirchGrove.On(BirchGrove.Clearings.First(c=>c.Kind==Sleeps).At+new Vector2(.9f,.4f));turn=1;}
        Fawn.Visible=true;Now=Doing.Home;time=0;wait=5;visits=14;path=Array.Empty<Vector3>();Alarm=0;
    }
    private void Live(float dt,Vector3 player)
    {
        if(team==null)return;wait-=dt;visits-=dt;
        if(playerSpeed>3 && Flat(player,At)<3.2f && speed<2){path=team.Navigation.Path(At,team.Navigation.Nearest(At+(At-player with{Y=At.Y}).Normalized()*6)).Skip(1).ToArray();next=0;wait=6;time=0;fast=3.4f;}
        if(Watch!.Sitting is {} friend)
        {
            var spot=friend.Body.Position+(At-friend.Body.Position with{Y=At.Y}).Normalized()*.72f;if(Flat(spot,At)>.18f && time<14){path=team.Navigation.Path(At,spot).Skip(1).SkipLast(1).Append(spot).ToArray();next=0;Follow(dt,1.0f);headDown=Mathf.MoveToward(headDown,0,dt*2);return;}
            Turn(friend.Body.Position,dt);speed=0;headDown=Mathf.MoveToward(headDown,.56f,dt);if((touching+=dt)-dt<.5f && touching>=.5f)Watch.Greet();if(touching>5){Watch.Finish("Met its friend again",TamagochiActionOutcome.Success);visits=70;wait=2;}
            return;
        }
        touching=0;
        if(next<path.Length){headDown=Mathf.MoveToward(headDown,0,dt*2);if(Follow(dt,fast)){wait=3+6*random.NextSingle();fast=.8f;}if(fast>2)hop=Mathf.Abs(Mathf.Sin(stride*1.35f))*.2f;else hop=0;return;}
        speed=0;hop=0;headDown=Mathf.MoveToward(headDown,wait>1.5f && Mathf.PosMod(time,9)>3 ? .85f : 0,dt*1.2f);
        if(visits<=0 && Flat(player,At)<11 && Watch.Settle(At,player,near:true)){time=0;visits=70;return;}
        if(wait>0)return;
        var to=BirchGrove.Clearings[random.Next(3)].At.Lerp(BirchGrove.Traces[random.Next(3)].At,random.NextSingle()*.7f);var goal=team.Navigation.Nearest(BirchGrove.On(to));
        path=team.Navigation.Path(At,goal).Skip(1).ToArray();next=0;wait=4;time=0;fast=.8f;
    }
    private float touching,fast=.8f;
    private void Draw(float dt)
    {
        if(!Fawn.Visible)return;
        Fawn.Position=At+Vector3.Up*hop;Fawn.Rotation=new(hop>0 ? -.25f*Mathf.Cos(stride*2.7f) : 0,turn,0);if(head==null)return;
        float listen=Now is Doing.Listen or Doing.Peek ? 1 : 0;head.Rotation=new(headDown*1.75f-.08f*listen,(1-headDown)*(.5f*listen*Mathf.Sin(time*2.1f)+.12f*Mathf.Sin(time*.8f)),0);head.Position=new(0,.70f-headDown*.08f,.245f+headDown*.04f);
        float swing=Mathf.Clamp(speed*.55f,0,.75f);
        for(int i=0;i<4;i++)legs[i].Rotation=new(hop>.02f ? (i<2 ? -.8f : .8f)*Mathf.Cos(stride*1.35f) : swing*Mathf.Sin(stride*8.5f+(i is 0 or 3 ? 0 : Mathf.Pi)),0,0);
        if(listen>0 && Now==Doing.Listen)legs[1].Rotation=new(-.55f,0,0); // one leg stays up
    }
    public override void _ExitTree(){Watch?.End();Watch=null;}
}

// The Pets' part of it: the calmest one sits down near the stone and waits; and a nose finds out more than eyes.
internal sealed class FawnWatch : MeadowPlay
{
    private FawnMission? mission;
    private float askIn;
    private Vector3 look,sniffed;
    private Vector3? points;
    internal int Noses { get; private set; }
    internal FawnWatch(Node3D world,ExpeditionNavigation nav,IReadOnlyList<ExpeditionCompanion> team,DiscoverySystem finds,int seed):base(world,nav,team,finds,seed){room=26;}
    internal bool Has(ExpeditionCompanion pet)=>runners.Any(r=>r.Pet==pet);
    internal bool OnTheWay=>runners.Any(r=>!r.Dropped && r.Stage==Stage.Creep);
    internal ExpeditionCompanion? Sitting=>runners.FirstOrDefault(r=>!r.Dropped && r.Stage is Stage.Watch or Stage.Proud)?.Pet;
    // Who can sit still the longest.
    internal static float Quiet(string id,PetState pet)=>1-HideAndSeek.Restless(id,pet)+.15f*TamagochiConflictPolicy.Temper(pet).Calm+.12f*TamagochiPersonalityActivityWeights.Normalize(pet.Personality).Kindness;
    internal bool Settle(Vector3 meal,Vector3 player,bool near=false)
    {
        if(runners.Any(r=>r.Stage is Stage.Creep or Stage.Watch or Stage.Proud) || askIn>0)return false;
        // The calmest one first; the others only if it stays busy for a while.
        askIn=1.5f;centre=player;look=meal;tries++;
        foreach(var pet in team.OrderByDescending(p=>Quiet(p.Pet.Id,p.Pet.State)).Take(1+tries/4))
        {
            if(!Free(pet,18) && !(pet.FollowingOrder && !pet.Busy))continue;
            var side=(player-meal) with{Y=0};var way=side.LengthSquared()<.01f ? Vector3.Back : side.Normalized();
            foreach(float turned in new[]{0f,.5f,-.5f,1,-1,1.6f,-1.6f})
            {
                var p=meal+way.Rotated(Vector3.Up,turned)*(near ? 2.2f : 2.5f);p.Y=nav.Height(p.X,p.Z)+.02f;if(!nav.Safe(p) || nav.Plan(pet.Body,p,null,out _).Length==0)continue;
                var runner=Begin(pet,"waiting for somebody shy","Wait quietly","white-fawn","Something lives here","Can sit still for a long time");runner.Stage=Stage.Creep;runner.Spot=p;pet.Tiptoe=true;pet.UpdateGoal(p);tries=0;return true;
            }
        }
        return false;
    }
    private int tries;
    internal bool Nose(Vector3 player,Vector3 trace,Vector3? towards)
    {
        centre=player;if(runners.Any(r=>r.Stage is Stage.Run or Stage.Smell or Stage.Tell))return true;
        foreach(var pet in team.OrderBy(p=>ExpeditionCompanion.Flat(p.Body.Position,trace)))
        {
            if(ExpeditionCompanion.Flat(pet.Body.Position,trace)>12 || pet.Busy || !pet.ReadyForDiscovery || !pet.Pet.State.CanAct || Has(pet))continue;
            var way=(pet.Body.Position-trace) with{Y=0};var spot=trace+(way.LengthSquared()<.01f ? Vector3.Back : way.Normalized())*.55f;spot=spot with{Y=nav.Height(spot.X,spot.Z)+.02f};if(!nav.Safe(spot))spot=nav.Nearest(spot);
            var runner=Begin(pet,"sniffing at a trace","Sniff","trace","The player asks","Has a good nose");runner.Stage=Stage.Run;runner.Spot=spot;pet.UpdateGoal(spot);sniffed=trace;points=towards;return true;
        }
        return false;
    }
    internal void Greet()
    {
        foreach(var runner in runners)if(runner.Stage==Stage.Watch){Enter(runner,Stage.Proud);Idea(runner,"♥",true);}
    }
    internal void Finish(string why,TamagochiActionOutcome outcome=TamagochiActionOutcome.Cancelled)
    {
        foreach(var runner in runners.Where(r=>r.Stage is Stage.Creep or Stage.Watch or Stage.Proud).ToArray())if(outcome==TamagochiActionOutcome.Success)Finish(runner,why,1);else Abandon(runner,why);
        runners.RemoveAll(r=>r.Dropped);
    }
    protected override void Dropped(Runner runner){runner.Pet.Tiptoe=false;}
    internal void Step(float dt,Vector3 player,FawnMission mission)
    {
        this.mission=mission;centre=player;askIn-=dt;
        foreach(var runner in runners.ToArray())
        {
            var pet=runner.Pet;if(runner.Dropped || Broken(runner,room+4,"The player has gone on"))continue;
            runner.Time+=dt;pet.HoldSocial(6);float t=runner.Time;var body=pet.Body.Position;
            switch(runner.Stage)
            {
                case Stage.Run:
                    if(ExpeditionCompanion.Flat(body,runner.Spot)<.5f || (t>14 || t>1 && pet.AtGoal) && ExpeditionCompanion.Flat(body,runner.Spot)<1.2f){Enter(runner,Stage.Smell);break;}
                    if(t>22 || pet.NavigationFailure>4)Abandon(runner,"Could not get there");break;
                case Stage.Smell:
                    pet.Face(sniffed,dt*5);Show(runner,TamagochiFindGesture.Sniff,t,2.6f,dt);if(t>2.6f){Enter(runner,Stage.Tell);Noses++;}break;
                case Stage.Tell: // it looks where the smell comes from
                {
                    var to=points ?? player;pet.Face(to,dt*3);if(t is >.3f and <.45f)Idea(runner,points==null ? "…" : "!",points!=null);
                    if(t<1)break;Show(runner,points==null ? TamagochiFindGesture.Listen : TamagochiFindGesture.Gaze,t-1,3.4f,dt);ImportedTamagochi.Attend(pet.Art,Owner(runner),(to-body).LimitLength(6)+body+Vector3.Up*.4f,70,action:runner.Action);
                    if(t<4.4f)break;finds.Tell(pet.Pet.State.Name+" · "+(points==null ? "Somebody sat here and waited" : "It smells of something over there"),TamagochiFindFeeling.Amazed);Idea(runner,null);Finish(runner,"Showed where the smell leads",1);break;
                }
                case Stage.Creep:
                    ImportedTamagochi.Attend(pet.Art,Owner(runner),look+Vector3.Up*.2f,80,action:runner.Action);
                    if(ExpeditionCompanion.Flat(body,runner.Spot)<.5f || t>1 && pet.AtGoal && ExpeditionCompanion.Flat(body,runner.Spot)<1.5f){pet.Tiptoe=false;Enter(runner,Stage.Watch);break;}
                    if(t>40 || pet.NavigationFailure>4)Abandon(runner,"Could not get near");break;
                case Stage.Watch:
                {
                    var to=mission.Seen ? mission.At : look;pet.Face(to,dt*3);Show(runner,TamagochiFindGesture.Watch,Mathf.PosMod(t,14),14,dt);
                    if(mission.Seen)ImportedTamagochi.Express(pet.Art,runner,TamagochiExpression.Curious,.3f,action:runner.Action);
                    if(t>150)Finish(runner,"Waited for a long time",2);break;
                }
                default:
                    pet.Face(mission.At,dt*4);Show(runner,TamagochiFindGesture.Smile,Mathf.Min(t,4.4f),4.5f,dt);if(t>9)Finish(runner,"Nose to nose",1);break;
            }
        }
        runners.RemoveAll(r=>r.Dropped);
    }
}
