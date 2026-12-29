using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// One evening on the camp's stage. The script (CampScript) says who does what and where; here the Pets walk there on
// their own feet, at their own pace, and show it. Needs, sleep, food and petting are the shared core's as everywhere;
// only choosing and thinking are left out.
internal sealed class CampShow
{
    internal CampSite Site { get; }
    internal CampStage Stage { get; }
    internal Campfire Fire=>Stage.Fire;
    internal Vector3 Seat=>Stage.Seat;
    internal Vector3 Front=>Stage.Front;
    internal float Seconds { get; private set; }
    // Deeds of this evening. The evening itself follows them: from the hour of arrival into the night.
    internal int Used { get; private set; }
    internal int Left=>CampScript.Deeds-Used;
    internal float Evening=>CampScript.Evening(Used);
    internal CampStock Stock { get; private set; }
    internal double Clock { get; private set; }
    internal double Arrived { get; }
    internal bool Asleep { get; private set; }
    internal CampDeed? Deed { get; private set; }
    internal float DeedTime { get; private set; }
    internal float DeedLength { get; private set; }
    internal Action<ExpeditionCompanion>? Came;
    internal int Written { get; private set; }
    internal int Repeats { get; private set; }
    internal IReadOnlyList<IReadOnlyDictionary<string,CampBeat>> Script=>script;
    internal int Round { get; private set; }

    internal sealed class Actor
    {
        internal ExpeditionCompanion Pet=null!;internal CampBeat? Beat;internal bool There,Counted,Playing;internal float Time,Length,Phase,Speed,Blink;internal Vector3 Spot,Face,Before,WayTo;internal List<Vector2> Way=new();internal float Look;internal Node3D? Load;internal string Brings="";internal int Found;internal bool Goes,Bowl;internal Frame Env=null!;
        internal SongAudio? Song;internal DancePerformance? Dance;internal PastimeKind Pastime;internal bool Slips,Guest,GuestThere;internal readonly HashSet<CampActivity> Done=new();internal Vector3 Home;internal float HomeYaw;
    }
    private readonly ExpeditionTeam team;
    private readonly Dictionary<string,Actor> cast=new(StringComparer.Ordinal);
    private readonly HashSet<string> remembered=new(StringComparer.Ordinal);
    private readonly Dictionary<string,int> takes=new(StringComparer.Ordinal);
    private readonly Random random;
    private List<Dictionary<string,CampBeat>> script=new();
    private float roundTime;
    internal Actor Of(ExpeditionCompanion m)=>cast[m.Pet.Id];
    internal IEnumerable<Actor> Cast=>cast.Values;
    internal float Sleepy(ExpeditionCompanion m)=>CampScript.Sleepy(m.Pet.State,Evening);

    internal CampShow(CampSite site,CampStage stage,ExpeditionTeam team,double clock,int used,float seconds,CampStock? stock=null)
    {
        Stock=stock ?? CampStock.Fresh;
        Site=site;Stage=stage;this.team=team;Used=Math.Clamp(used,0,CampScript.Deeds);Arrived=clock;Seconds=seconds;random=new(HashCode.Combine((int)clock,used,site.Id.Length)&0x7fffffff);Clock=Hour(Evening);
        int i=0;foreach(var m in team.Members)
        {
            var at=CampScript.Mats[i++%CampScript.Mats.Length];cast[m.Pet.Id]=new Actor { Pet=m,Home=m.Body.Position,HomeYaw=m.Body.Rotation.Y,Spot=stage.At(at),Env=new Frame(this,m),Phase=i*.7f };
            m.Body.Position=stage.At(at);m.Body.Rotation=new(0,-.6f*i,0);m.Body.ResetPhysicsInterpolation();
        }
        Fire.Light();stage.Show(Stock);Write();
    }
    internal (Vector3 At,float Yaw) HomeOf(ExpeditionCompanion m)=>cast.TryGetValue(m.Pet.Id,out var a) ? (a.Home,a.HomeYaw) : (m.Body.Position,m.Body.Rotation.Y);

    // ---- The hour ----
    // By day the deeds bring on the evening; who comes at night has the rest of the night before the dawn.
    private double Hour(float evening)
    {
        double at=GardenDayCycle.GetCyclePosition(Arrived),night=at<470 ? 490 : Math.Min(560,at+40);return Arrived+Math.Max(0,night-at)*evening;
    }
    internal double Morning{get{double at=GardenDayCycle.GetCyclePosition(Clock);return Clock+(at<60 ? 60-at : GardenDayCycle.Period-at+45);}}

    // ---- Writing the evening ----
    internal void Write()
    {
        Written++;Round=0;roundTime=0;foreach(var a in cast.Values)Clear(a);
        var actors=team.Members.Select((m,i)=>new CampCast(m.Pet.Id,m.Pet.State,Nearest(m))).ToList();
        script=CampScript.Write(actors,(a,b)=>team.OwnerState.SocialLink(a,b,create:false)?.ScoreFrom(a) ?? 0,Evening,1-GardenDayCycle.Evaluate(Clock).DaylightIntensity,MeadowWeather.Rain>.4f,GameContext.ActiveCharacter,random);
        Cue();
    }
    private CampPlace Nearest(ExpeditionCompanion m){var p=m.Body.Position-CampStage.Away;return new(CampSpot.Floor,0,p.X,p.Z);}
    private void Cue()
    {
        roundTime=0;
        foreach(var a in cast.Values)
        {
            var next=script[Round][a.Pet.Pet.Id];
            if(a.Guest || a.Beat is {What:CampActivity.Sleep} && next.What==CampActivity.Sleep)continue;
            Begin(a,next);
        }
    }
    private void Begin(Actor a,CampBeat beat)
    {
        Clear(a);a.Beat=beat;a.Done.Add(beat.What);var state=a.Pet.Pet.State;string id=a.Pet.Pet.Id;a.Spot=Stage.At(beat.Place);a.Length=CampScript.RoundSeconds;
        var fire=Stage.At(0,0,.35f);
        a.Face=beat.What switch
        {
            CampActivity.BesideHero=>Seat+Vector3.Up*.8f,CampActivity.Watch=>Stage.At(beat.Place.X*1.8f,-9,3.2f),CampActivity.Talk or CampActivity.Game=>a.Spot+new Vector3(beat.First ? 1 : -1,.25f,.35f),
            CampActivity.Sing or CampActivity.Dance or CampActivity.Play=>Stage.At(beat.Place.X*.6f,5,.6f),CampActivity.Sleep or CampActivity.Rest=>Stage.At(-1,2.4f,.2f),_=>fire
        };
        int take=takes.GetValueOrDefault(id+beat.What)+1;
        if(beat.What==CampActivity.Sing)
        {
            takes[id+beat.What]=take;var voice=SongVoice.For(id,state.Personality);
            a.Song=TamagochiSongbook.Render(TamagochiSongbook.Perform(TamagochiSongbook.ThemeFor(id,take),TamagochiCreativeSkills.Level(state,TamagochiCreativeSkills.Singing),voice,id,take),voice);a.Length=a.Song.Seconds+1;
        }
        else if(beat.What==CampActivity.Dance)
        {
            takes[id+beat.What]=take;a.Dance=TamagochiDanceBook.Perform(TamagochiDanceBook.FamilyFor(id,take),TamagochiCreativeSkills.Level(state,TamagochiCreativeSkills.Dancing),id,take,ImportedTamagochi.CrawlsByNature(a.Pet.Art));a.Length=a.Dance.Seconds+1;
        }
        else if(beat.What==CampActivity.Play)
        {
            a.Pastime=TamagochiPastimePlan.Choose(state,MeadowWeather.Wet>.4f,null,beat.Take/100.0);a.Slips=(beat.Take*37%100)/100.0<TamagochiPastimePlan.SlipChance(state);a.Length=TamagochiPastimePlan.Seconds(a.Pastime);
        }
    }

    // ---- The player's deeds ----
    // Null: it comes. Otherwise why not.
    internal string? Call(ExpeditionCompanion m,bool food)
    {
        string name=m.Pet.State.Name;
        if(CampPlan.Refuses(m.Pet.State,m.Layer.Asleep,food) is {} why)return name+" "+why;
        if(m.Layer.PlayerCareActive || Of(m).Guest)return name+" is with you already.";
        var a=Of(m);
        // A friend who is left alone looks around for the rest of the round.
        if(a.Beat?.Peer is {} peer && cast.TryGetValue(peer,out var other) && !other.Guest)Begin(other,other.Beat! with { What=CampActivity.Watch,Peer=null });
        foreach(var near in cast.Values)if(near!=a && !near.Guest && ExpeditionCompanion.Flat(near.Pet.Body.Position,Before)<.5f && !near.Pet.Layer.Asleep)Begin(near,near.Beat! with { What=CampActivity.Watch,Peer=null,Place=CampScript.Places(CampSpot.View)[1] });
        Clear(a);a.Guest=true;a.GuestThere=false;a.Spot=Before;a.Time=0;TamagochiSounds.Play(m.Art,"voice");return null;
    }
    internal Vector3 Before=>Stage.At(-.46f,.62f);
    internal float TurnTo(Vector3 at){var d=at-Seat;return Mathf.AngleDifference(Mathf.Atan2(Front.X,Front.Z),Mathf.Atan2(d.X,d.Z));}
    internal void Dismiss(ExpeditionCompanion m){var a=Of(m);if(!a.Guest)return;a.Guest=a.GuestThere=false;Clear(a);if(!Asleep && Deed==null)Begin(a,script[Round][m.Pet.Id]);}
    internal void Spend(){Used=Math.Min(CampScript.Deeds,Used+1);Stock=Stock.After(Used);Stage.Show(Stock);}
    // Something done together: everybody comes to the fire. It is staged behind a dark picture.
    internal void Start(CampDeed deed)
    {
        foreach(var a in cast.Values){a.Guest=false;Clear(a);if(a.Pet.Layer.Asleep){a.Pet.Layer.Asleep=false;ImportedTamagochi.CloseEyes(a.Pet.Art,false);}}
        Deed=deed;DeedTime=0;DeedLength=deed switch { CampDeed.Story=>21,CampDeed.Song=>19,CampDeed.Game=>18,CampDeed.Fetch or CampDeed.Forage=>26,CampDeed.Cook=>24,_=>17 };Cut=false;
        // Friends of the hero sit nearest; who is wary keeps its distance and still listens.
        (float X,float Z)[] seats=deed switch { CampDeed.Game=>new[]{(-.20f,1.10f),(.52f,1.16f),(1.20f,.86f)},CampDeed.Sky=>new[]{(-1.62f,.42f),(-.42f,.88f),(.72f,.80f)},_=>new[]{(-.40f,.78f),(.42f,.98f),(1.02f,.40f)} };int i=0;
        foreach(var a in cast.Values.OrderByDescending(a=>a.Pet.Pet.State.BondWith())){var (x,z)=seats[Math.Min(i++,seats.Length-1)];if(a.Pet.Pet.State.WaryOf())(x,z)=(1.55f,.62f);a.Spot=Stage.At(x,z);a.Pet.Body.Position=a.Spot;var to=(Seat-a.Spot) with { Y=0 };a.Pet.Body.Rotation=new(0,Outward(to),0);a.Pet.Body.ResetPhysicsInterpolation();}
        Stage.Skyward=deed==CampDeed.Sky;
        if(deed is CampDeed.Fetch or CampDeed.Forage)
        {
            bool bucket=deed==CampDeed.Fetch;foreach(var a in cast.Values)
            {
                a.Goes=CampSupplies.Goes(a.Pet.Pet.State,Evening);if(!a.Goes)continue;
                a.Found=deed==CampDeed.Forage ? CampSupplies.Found(a.Pet.Pet.State,random) : 0;a.Brings=deed==CampDeed.Forage ? a.Found>1 ? "fruits" : "fruit" : bucket ? "water" : "wood";bucket=false;
            }
        }
        if(deed==CampDeed.Cook){Stock=Stock.Add(0,-1);Stage.Show(Stock);Stage.Cooking=true;}
        if(deed==CampDeed.Song)
            foreach(var a in cast.Values.Where(a=>TamagochiCreativeSkills.Level(a.Pet.Pet.State,TamagochiCreativeSkills.Singing)>0).OrderByDescending(a=>TamagochiCreativeSkills.Level(a.Pet.Pet.State,TamagochiCreativeSkills.Singing)).Take(1))
            {
                string id=a.Pet.Pet.Id;var voice=SongVoice.For(id,a.Pet.Pet.State.Personality);a.Song=TamagochiSongbook.Render(TamagochiSongbook.Perform(TamagochiSongbook.ThemeFor(id,Written),TamagochiCreativeSkills.Level(a.Pet.Pet.State,TamagochiCreativeSkills.Singing),voice,id,Written),voice);DeedLength=Math.Clamp(a.Song.Seconds+2.5f,14,30);
            }
    }
    // They are out of sight: a dark moment, and they are on the way back with what they found.
    internal bool Cut { get; private set; }
    internal bool WantsCut=>Deed is CampDeed.Fetch or CampDeed.Forage && !Cut && DeedTime>7;
    private Vector3 Away(Actor a,float far){float side=a.Spot.X-CampStage.Away.X>.2f ? 1 : -1;return new(CampStage.Away.X+side*far,CampStage.Away.Y,a.Spot.Z+.15f);}
    internal void ComeBack()
    {
        Cut=true;DeedTime=11;foreach(var a in cast.Values)
        {
            if(!a.Goes)continue;
            var home=Away(a,3.3f)-a.Spot;float far=Mathf.Min(home.Length(),CampScript.Pace(a.Pet.Pet.State,true,Sleepy(a.Pet))*7);a.Pet.Body.Position=a.Spot+home.Normalized()*far;a.Pet.Body.Rotation=new(0,Mathf.Atan2(-home.X,-home.Z),0);a.Pet.Body.ResetPhysicsInterpolation();
            Carry(a,a.Brings);
        }
    }
    private static void Carry(Actor a,string? what)
    {
        if(a.Load!=null && GodotObject.IsInstanceValid(a.Load))a.Load.QueueFree();a.Load=null;if(what==null)return;
        a.Load=CampStage.Load(what);a.Load.Position=new(0,.20f,.23f);a.Pet.Body.AddChild(a.Load);
    }
    internal string Result { get; private set; }="";
    internal Action<int>? Food;
    internal bool Over=>Deed!=null && DeedTime>=DeedLength;
    // What they take along from it. Then the next hours are written.
    internal void Finish()
    {
        if(Deed is not {} deed)return;
        string who=GameCharacters.Named(GameContext.ActiveCharacter);Result="";Stage.Cooking=Stage.Skyward=false;
        if(deed==CampDeed.Fetch){var (wood,water)=CampSupplies.Fetched(cast.Values.Where(a=>a.Goes).Select(a=>a.Pet.Pet.State).ToArray());var was=Stock;Stock=Stock.Add(wood,water);Result=$"Wood +{Stock.Wood-was.Wood}, water +{Stock.Water-was.Water}.";}
        if(deed==CampDeed.Forage){int found=Math.Max(1,cast.Values.Sum(a=>a.Goes ? a.Found : 0));Food?.Invoke(found);Result=$"{found} fruit for the bag.";}
        if(deed==CampDeed.Cook)Result="Everybody has eaten well.";
        Stage.Show(Stock);
        foreach(var a in cast.Values)
        {
            var pet=a.Pet.Pet.State;pet.ChangeRelationship(pet.WaryOf() ? .6f : 1);Clear(a);
            pet.History.Record(TamagochiMemoryKind.Pleasant,"camp-"+deed.ToString().ToLowerInvariant(),Site.Area,deed switch { CampDeed.Story=>who+" told a story by the fire.",CampDeed.Song=>"Sang by the fire with "+who+".",CampDeed.Game=>"Played in the camp with "+who+".",CampDeed.Fetch=>"Brought wood and water for the camp.",CampDeed.Forage=>"Looked for food round the camp.",CampDeed.Cook=>"Ate from the pot by the fire with "+who+".",_=>"Looked at the sky from the camp with "+who+"." },.8f,.8f);
        }
        Deed=null;Clock=Hour(Evening);Write();
    }
    // The night: everybody on its mat, the hero in the tent.
    internal bool Warm { get; private set; }
    internal void GoToBed()
    {
        // A log for the night, or a cold one.
        Warm=Stock.Wood>0;if(Warm)Stock=Stock.Add(-1,0);Stage.Show(Stock);Fire.Keep(Warm);
        Deed=null;Asleep=true;Stage.Night=true;Clock=Math.Max(Clock,Hour(1));int i=0;
        foreach(var a in cast.Values)
        {
            a.Guest=false;Clear(a);var bed=CampScript.Mats[i%CampScript.Mats.Length];a.Beat=new(CampActivity.Sleep,bed);a.There=true;a.Spot=Stage.At(bed);a.Pet.Body.Position=a.Spot;a.Pet.Body.Rotation=new(0,-.35f+.5f*i++,0);a.Pet.Body.ResetPhysicsInterpolation();a.Pet.Layer.Autonomy.SleepOn(a.Pet.Pet.State);
        }
    }
    // The hours until the morning pass over the bodies as sleep, in the core's own steps.
    internal void PassTheNight()
    {
        double until=Morning;for(double t=Clock;t<until;t+=1)
        {
            team.Physiology.BeginStep();
            foreach(var a in cast.Values){a.Pet.Layer.Autonomy.SleepOn(a.Pet.Pet.State);a.Pet.Layer.StepPhysiology(1);a.Pet.Layer.EndPhysiologyFrame(1,stepIfMissing:false);}
        }
        Clock=until;foreach(var a in cast.Values){var pet=a.Pet.Pet.State;if(Warm)pet.Delight(6,"camp-warm-night");else pet.Joy=Math.Max(0,pet.Joy-8);}
    }

    // ---- Every step ----
    internal void Step(float dt)
    {
        Seconds+=dt;
        double hour=Hour(Evening);if(!Asleep)Clock=Clock<hour ? Math.Min(hour,Clock+dt*9) : Clock;
        team.Physiology.BeginStep();
        if(Deed!=null)DeedTime+=dt;
        else if(!Asleep)
        {
            roundTime+=dt;
            bool ready=cast.Values.All(a=>a.Guest || a.Beat==null || a.Beat.What==CampActivity.Sleep || a.There && a.Time>=Math.Min(a.Length,CampScript.RoundSeconds));
            if(roundTime>=CampScript.RoundSeconds && ready || roundTime>CampScript.RoundSeconds+22){Round++;if(Round>=script.Count){Round=0;Repeats++;}Cue();}
        }
        foreach(var a in cast.Values){a.Before=a.Pet.Body.Position;a.Pet.AdvanceInCamp(dt,a.Env);}
        if(Deed!=null || Asleep)return;
        // Who is on the way gives way to who sits there; two on the way both step aside.
        foreach(var a in cast.Values)
        {
            var past=(a.Pet.Body.Position-Seat) with { Y=0 };float near=past.Length();if(!Still(a) && near is <.55f and >.01f)a.Pet.Body.Position+=(past/near+Vector3.Back*.8f)*Mathf.Min(.55f-near,dt*1.2f);
        }
        foreach(var a in cast.Values)foreach(var b in cast.Values)
        {
            if(a==b || Still(a))continue;
            var off=(a.Pet.Body.Position-b.Pet.Body.Position) with { Y=0 };float d=off.Length();if(d>=.36f)continue;
            var side=d>.01f ? off/d : Vector3.Right;a.Pet.Body.Position+=(side+new Vector3(side.Z,0,-side.X)*.5f)*Mathf.Min((.36f-d)*(Still(b) ? 1 : .5f),dt*2.2f);
        }
        // Not into the fire, and never faster than the legs are.
        foreach(var a in cast.Values)
        {
            if(Still(a))continue;
            var body=a.Pet.Body;var fire=(body.Position-CampStage.Away) with { Y=0 };float hot=fire.Length();if(hot is <.64f and >.01f)body.Position+=fire/hot*(.64f-hot);
            body.Position=a.Before+(body.Position-a.Before).LimitLength(CampScript.Pace(a.Pet.Pet.State,true,Sleepy(a.Pet))*dt);
        }
    }
    private static bool Still(Actor a)=>a.There || a.Guest && a.GuestThere;
    private void Act(Actor a,float dt)
    {
        if(Deed is {} deed){Together(a,deed,dt);return;}
        if(a.Guest)
        {
            if(!a.GuestThere)
            {
                if(Walk(a,dt,true))return;
                a.GuestThere=true;a.Time=0;Came?.Invoke(a.Pet);
            }
            a.Time+=dt;Stand(a);Turn(a,Seat,dt*3);Look(a,Seat+Vector3.Up*.85f);Face(a,TamagochiExpression.Curious);return;
        }
        if(a.Beat is not {} beat){Stand(a);return;}
        if(!a.There)
        {
            bool eager=beat.What is CampActivity.Play or CampActivity.Game or CampActivity.Dance;
            if(Walk(a,dt,eager))return;
            // Together means both are there.
            if(beat.Peer is {} peer && cast.TryGetValue(peer,out var other) && !other.There && ExpeditionCompanion.Flat(other.Pet.Body.Position,other.Spot)>.04f && !other.Guest){Stand(a);Turn(a,a.Face,dt*2);return;}
            a.There=true;a.Time=0;
        }
        a.Time+=dt;Show(a,beat,dt);
    }
    // On its own feet and at its own pace; round the fire, not through it, and not through each other. True: still on the way.
    private bool Walk(Actor a,float dt,bool eager)
    {
        var body=a.Pet.Body;var state=a.Pet.Pet.State;var goal=a.Spot;var here=body.Position-CampStage.Away;var to=(goal-body.Position) with { Y=0 };
        if(to.Length()<.03f){a.Speed=0;return false;}
        // The way round the fire, the hero and whoever sits there, looked for again twice a second.
        a.Look-=dt;if(a.Look<=0 || a.Way.Count==0 || a.WayTo!=goal)
        {
            a.Look=.5f;a.WayTo=goal;var round=new List<Vector3> { new(0,0,.62f),new(Seat.X-CampStage.Away.X,Seat.Z-CampStage.Away.Z,.44f) };int fixedOnes=round.Count;
            foreach(var other in cast.Values)if(other!=a && Still(other)){var p=other.Pet.Body.Position-CampStage.Away;round.Add(new(p.X,p.Z,.40f));}
            var local=goal-CampStage.Away;a.Way=CampPaths.Find(new(here.X,here.Z),new(local.X,local.Z),round) ?? CampPaths.Find(new(here.X,here.Z),new(local.X,local.Z),round.Take(fixedOnes).ToList()) ?? new() { new(local.X,local.Z) };
        }
        while(a.Way.Count>1 && a.Way[0].DistanceTo(new(here.X,here.Z))<.10f)a.Way.RemoveAt(0);
        if(a.Way.Count>1)to=new(a.Way[0].X-here.X,0,a.Way[0].Y-here.Z);
        foreach(var other in cast.Values)
            if(other!=a){var off=(body.Position-other.Pet.Body.Position) with { Y=0 };float d=off.Length();if(d is <.42f and >.001f && (goal-other.Pet.Body.Position).Length()>.3f)to=to.Normalized()+(off/d+new Vector3(off.Z,0,-off.X)/d*.6f)*(1-d/.42f)*1.6f;}
        float pace=CampScript.Pace(state,eager,Sleepy(a.Pet)),yaw=Mathf.Atan2(to.X,to.Z),turn=Mathf.Abs(Mathf.AngleDifference(body.Rotation.Y,yaw));
        body.Rotation=new(0,Mathf.RotateToward(body.Rotation.Y,yaw,dt*3.4f),0);
        a.Speed=Mathf.MoveToward(a.Speed,turn>1.1f ? 0 : pace*Mathf.Min(1,.35f+(goal-body.Position).Length()*2.2f),dt*4);
        body.Position+=(to with { Y=0 }).Normalized()*Mathf.Min(a.Speed*dt,Mathf.Max(.0005f,(goal-body.Position).Length()));body.Position=body.Position with { Y=CampStage.Away.Y };
        a.Phase+=a.Speed*dt*5.4f;ImportedTamagochi.MovePose(a.Pet.Art,a.Phase,a.Speed>.05f,false,false,false,false,false);return true;
    }
    private void Stand(Actor a){a.Speed=0;ImportedTamagochi.MovePose(a.Pet.Art,a.Phase,false,false,false,false,false,false);}
    private static void Turn(Actor a,Vector3 at,float step){var d=at-a.Pet.Body.Position;if(new Vector2(d.X,d.Z).LengthSquared()>.01f)a.Pet.Body.Rotation=new(0,Mathf.RotateToward(a.Pet.Body.Rotation.Y,Outward(d),step),0);}
    // As on every stage: nobody turns the back to the one who watches. The head does the rest.
    private static float Outward(Vector3 d)=>Mathf.Clamp(Mathf.Atan2(d.X,d.Z),-1.55f,1.55f);
    private void Look(Actor a,Vector3 at)=>ImportedTamagochi.Attend(a.Pet.Art,this,at,70);
    private void Face(Actor a,TamagochiExpression face)=>ImportedTamagochi.Express(a.Pet.Art,this,Sleepy(a.Pet)>.72f && face is TamagochiExpression.Neutral or TamagochiExpression.Curious ? TamagochiExpression.Sleepy : face,.3f);
    private void Sit(Actor a,CampPose pose,float t,float w=1)=>ImportedTamagochi.CampfirePose(a.Pet.Art,this,pose,t,w);
    // The tired yawn now and then, whatever they are at. True: this moment is a yawn.
    private bool Yawns(Actor a,float t)
    {
        float sleepy=Sleepy(a.Pet);if(sleepy<.42f)return false;
        float every=sleepy>.7f ? 6.5f : 10,at=Mathf.PosMod(t+a.Pet.Pet.Id.Length*1.7f,every);if(at>=2.6f || t<at)return false;
        ImportedTamagochi.FindPose(a.Pet.Art,this,TamagochiFindGesture.Yawn,at,2.6f);Face(a,TamagochiExpression.Sleepy);return true;
    }

    private void Show(Actor a,CampBeat beat,float dt)
    {
        float t=a.Time,w=Mathf.SmoothStep(0,.6f,t);var m=a.Pet;var art=m.Art;var state=m.Pet.State;string id=m.Pet.Id;
        switch(beat.What)
        {
            case CampActivity.Sleep:
                Turn(a,a.Face,dt*2);if(t<2.6f){ImportedTamagochi.FindPose(art,this,TamagochiFindGesture.Yawn,t,2.6f);break;}
                ImportedTamagochi.EndFindPose(art,this);m.Layer.Autonomy.SleepOn(state);break;
            case CampActivity.Rest:
                if(t<1.4f)Turn(a,a.Face,dt*2.6f);if(Yawns(a,t))break;
                if(beat.Take%2==0)Sit(a,CampPose.Hum,t,w);else if(t<2)ImportedTamagochi.LieDown(art,t/2,state.Manners);else ImportedTamagochi.CloudPose(art,t-2);
                break;
            case CampActivity.Doze:
                Turn(a,a.Face,dt*2);if(Yawns(a,t))break;
                Sit(a,CampPose.Doze,t+beat.Take*.1f,w);Face(a,TamagochiExpression.Sleepy);break;
            case CampActivity.Fireside:
            {
                Turn(a,a.Face,dt*2);if(Yawns(a,t))break;
                float k=Mathf.PosMod(t+beat.Take*.1f,13);Sit(a,k<6 ? CampPose.Warm : k<8.5f ? CampPose.Rub : CampPose.Hum,t,w);Look(a,Stage.At(0,0,.4f));Face(a,k<8.5f ? TamagochiExpression.Neutral : TamagochiExpression.Happy);state.EnjoyPlay(.10f*dt,"camp-fire");break;
            }
            case CampActivity.BesideHero:
            {
                bool up=Mathf.PosMod(t,8)<4.2f;Turn(a,up ? a.Face : Stage.At(0,0),dt*1.6f);if(Yawns(a,t))break;
                // The nearer the friendship, the nearer it leans.
                float bond=state.BondWith();if(bond>55 && t is >5 and <7.4f)ImportedTamagochi.FindPose(art,this,TamagochiFindGesture.Nuzzle,t-5,2.4f);else{if(t>=7.4f && t-dt<7.4f)ImportedTamagochi.EndFindPose(art,this);Sit(a,CampPose.Hum,t,w);}
                Look(a,up ? a.Face : Stage.At(0,0,.4f));Face(a,state.Fullness<30 ? TamagochiExpression.Sad : up ? TamagochiExpression.Happy : TamagochiExpression.Neutral);
                state.EnjoyPlay(.12f*dt,"camp-beside");if(!a.Counted && t>9){a.Counted=true;if(state.Fullness>=30)state.ChangeRelationship(.15f);Remember(id,state,"camp-hero","Sat by the fire beside "+GameCharacters.Named(GameContext.ActiveCharacter)+".");}
                break;
            }
            case CampActivity.Watch:
            {
                Turn(a,a.Face,dt*1.8f);if(Yawns(a,t))break;
                float k=Mathf.PosMod(t,9);ImportedTamagochi.FindPose(art,this,k<6 ? TamagochiFindGesture.Gaze : TamagochiFindGesture.Smile,k<6 ? k : k-6,k<6 ? 6 : 3);Look(a,a.Face);state.EnjoyPlay(.10f*dt,"camp-view");
                if(!a.Counted && t>8){a.Counted=true;Remember(id,state,"camp-view",MeadowNight.IsNight ? "Watched the stars from the camp." : "Watched the country round the camp.");}
                break;
            }
            case CampActivity.Sing:
                Turn(a,a.Face,dt*2);
                if(t>a.Song!.Seconds){Stand(a);ImportedTamagochi.ReleaseMouth(art,this);Face(a,TamagochiExpression.Happy);break;}
                if(!a.Playing){a.Playing=true;if(DisplayServer.GetName()!="headless")ImportedTamagochi.PlaySong(art,this,a.Song);ExpeditionMoments.Mark(team.OwnerState.Expedition,id,"song");TamagochiCreativeSkills.MarkPerforming(id,TamagochiCreativeSkills.Singing,true);}
                Sit(a,CampPose.Sing,t,w);ImportedTamagochi.SetMouth(art,this,a.Song.MouthAt(t));Look(a,a.Face);Face(a,TamagochiExpression.Happy);state.EnjoyPlay(.22f*dt,"camp-song");break;
            case CampActivity.Dance:
            {
                if(!a.Playing){a.Playing=true;a.Spot=m.Body.Position;TamagochiCreativeSkills.MarkPerforming(id,TamagochiCreativeSkills.Dancing,true);}
                if(t>a.Dance!.Seconds+.6f){ImportedTamagochi.EndDancePose(art,this);Stand(a);Face(a,TamagochiExpression.Happy);break;}
                var sample=a.Dance.At(Mathf.Clamp(t-.4f,0,a.Dance.Seconds));
                if(!a.Dance.Sitting){var (place,yaw)=ImportedTamagochi.DancePlace(art,sample,a.Spot,0);m.Body.Position+=((place-m.Body.Position) with { Y=0 }).LimitLength(.05f);m.Body.Rotation=new(0,Mathf.RotateToward(m.Body.Rotation.Y,yaw,dt*5),0);}
                ImportedTamagochi.DancePose(art,this,new(sample,a.Spot,0,a.Dance.Sitting,w));Face(a,TamagochiExpression.Happy);state.EnjoyPlay(.24f*dt,"camp-dance");break;
            }
            case CampActivity.Play:
            {
                float length=TamagochiPastimePlan.Seconds(a.Pastime)+1.2f,k=Mathf.PosMod(t,length);if(k<length-1.2f){ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);TamagochiPastimePose.Apply(art,this,a.Pastime,a.Slips && t<length,k);}else{Stand(a);Face(a,TamagochiExpression.Happy);}
                state.EnjoyPlay(.35f*dt,"camp-play");break;
            }
            case CampActivity.Talk:
            {
                Turn(a,a.Face,dt*2.4f);bool mine=(int)(t/4.2f)%2==(beat.First ? 0 : 1),laugh=t>CampScript.RoundSeconds-3.4f;Sit(a,laugh ? CampPose.Laugh : mine ? CampPose.Tell : CampPose.Listen,t,w);Look(a,a.Face);
                Face(a,laugh ? TamagochiExpression.Delighted : mine ? TamagochiExpression.Happy : TamagochiExpression.Curious);if(mine && Mathf.PosMod(t,4.2f) is var beat0 && (beat0<dt || beat0>2 && beat0-dt<=2))TamagochiSounds.Play(art,laugh ? "cheer" : "voice");
                state.EnjoyPlay(.18f*dt,"camp-talk");if(!a.Counted && t>8){a.Counted=true;if(beat.First && beat.Peer!=null)Closer(id,beat.Peer);}break;
            }
            case CampActivity.Game:
            {
                Turn(a,a.Face,dt*2.4f);var g=((int)(t/2.6f)%3) switch { 0=>TamagochiFindGesture.Cheer,1=>TamagochiFindGesture.Pat,_=>TamagochiFindGesture.Twirl };ImportedTamagochi.FindPose(art,this,g,Mathf.PosMod(t,2.6f),2.6f);Look(a,a.Face);
                if(Mathf.PosMod(t,5.2f)<dt)TamagochiSounds.Play(art,"cheer");state.EnjoyPlay(.32f*dt,"camp-game");if(!a.Counted && t>8){a.Counted=true;if(beat.First && beat.Peer!=null)Closer(id,beat.Peer);}break;
            }
        }
    }
    private void Together(Actor a,CampDeed deed,float dt)
    {
        float t=DeedTime,left=DeedLength-t,w=Mathf.SmoothStep(0,.6f,t);var art=a.Pet.Art;var state=a.Pet.Pet.State;float shy=state.WaryOf() ? 1 : 0;int number=cast.Values.TakeWhile(x=>x!=a).Count();
        var hero=Seat+Vector3.Up*.85f;
        switch(deed)
        {
            case CampDeed.Story:
            {
                // A quiet beginning, something exciting, a fright in the dark, and all is well.
                Turn(a,Seat,dt*2);Look(a,hero);float k=t/DeedLength;bool timid=TamagochiFindReactions.Temper(state).Timid>.45f;
                Sit(a,k<.42f ? CampPose.Listen : k<.62f ? CampPose.Long : k<.74f ? (timid ? CampPose.Ew : CampPose.Long) : CampPose.Laugh,t+number*.4f,w);
                Face(a,k<.42f ? TamagochiExpression.Curious : k<.62f ? TamagochiExpression.Surprised : k<.74f ? timid ? TamagochiExpression.Afraid : TamagochiExpression.Surprised : TamagochiExpression.Delighted);
                if(k>=.76f && k-dt/DeedLength<.76f)TamagochiSounds.Play(art,"cheer");state.EnjoyPlay(.8f*dt,"camp-story");break;
            }
            case CampDeed.Fetch:
            case CampDeed.Forage:
            {
                if(!a.Goes){Turn(a,Stage.At(0,0),dt*2);Sit(a,CampPose.Doze,t,w);Face(a,TamagochiExpression.Sleepy);break;}
                var home=a.Spot;
                if(!Cut){if(t<.5f+.4f*number){Stand(a);Face(a,TamagochiExpression.Happy);break;}a.Spot=Away(a,3.3f);Walk(a,dt,true);a.Spot=home;break;}
                if(a.Load!=null)
                {
                    bool way=Walk(a,dt,true);ImportedTamagochi.ReceivePose(art,1);Face(a,TamagochiExpression.Happy);if(way && left>3)break;
                    Carry(a,null);a.Time=0;TamagochiSounds.Play(art,"cheer");break;
                }
                a.Time+=dt;Turn(a,Seat,dt*3);if(a.Time<2.4f)ImportedTamagochi.FindPose(art,this,TamagochiFindGesture.Cheer,a.Time,2.4f);else{ImportedTamagochi.EndFindPose(art,this);Sit(a,CampPose.Warm,t,1);}
                Look(a,hero);Face(a,TamagochiExpression.Delighted);state.EnjoyPlay(.5f*dt,"camp-work");break;
            }
            case CampDeed.Cook:
            {
                // First the smell, then a bowl for everybody. Eating is the shared core's: bite by bite.
                float serve=DeedLength*.5f,bite=1.9f;Turn(a,t<serve ? Stage.At(0,.1f) : Stage.At(.15f,3),dt*2.2f);
                if(t<serve){Sit(a,number%2==0 ? CampPose.Long : CampPose.Listen,t+number,w);Look(a,Stage.At(0,0,.7f));Face(a,state.Fullness<45 ? TamagochiExpression.Happy : TamagochiExpression.Curious);break;}
                if(!a.Bowl){a.Bowl=true;ImportedTamagochi.EndFindPose(art,this);Carry(a,"bowl");a.Time=0;a.Found=0;}
                a.Time+=dt;ImportedTamagochi.FindPose(art,this,TamagochiFindGesture.Munch,a.Time,DeedLength-serve+.2f);Face(a,TamagochiExpression.Delighted);
                if(a.Time>(a.Found+1)*bite && a.Found<5){a.Found++;if(state.Fullness<99.9f)state.FeedBite(a.Found==5,FruitKinds.Garden,GameContext.ActiveCharacter);if(a.Found==5)state.Delight(5,"camp-meal");}
                break;
            }
            case CampDeed.Song:
                Turn(a,Stage.At(.2f,3),dt*2);
                if(a.Song!=null)
                {
                    if(!a.Playing){a.Playing=true;if(DisplayServer.GetName()!="headless")ImportedTamagochi.PlaySong(art,this,a.Song);TamagochiCreativeSkills.MarkPerforming(a.Pet.Pet.Id,TamagochiCreativeSkills.Singing,true);}
                    Sit(a,CampPose.Sing,t,w);ImportedTamagochi.SetMouth(art,this,t<a.Song.Seconds ? a.Song.MouthAt(t) : 0);
                }
                else Sit(a,number%2==0 && state.Energy>40 && shy==0 ? CampPose.Sing : CampPose.Hum,t+.2f*number,w);
                Face(a,TamagochiExpression.Happy);state.EnjoyPlay(.8f*dt,"camp-sing");break;
            case CampDeed.Game:
            {
                // Hands up, a turn, clap, and a leap, one after another like a wave.
                Turn(a,Seat+Vector3.Back*.6f,dt*2);float k=Mathf.PosMod(t-number*.35f,9.6f);var g=k<2.4f ? TamagochiFindGesture.Cheer : k<4.8f ? TamagochiFindGesture.Twirl : k<7.2f ? TamagochiFindGesture.Pat : TamagochiFindGesture.Leap;ImportedTamagochi.FindPose(art,this,left<2.4f ? TamagochiFindGesture.Cheer : g,left<2.4f ? 2.4f-left : Mathf.PosMod(k,2.4f),2.4f);
                Look(a,hero);if(Mathf.PosMod(t+number*1.1f,4.8f)<dt)TamagochiSounds.Play(art,"cheer");state.EnjoyPlay(1.3f*dt,"camp-party");break;
            }
            default:
            {
                var up=Stage.At(-2.4f+2.4f*number,1.2f,4.5f);Turn(a,up,dt*2);float k=Mathf.PosMod(t+number*2,8);
                if(k<5.4f)ImportedTamagochi.FindPose(art,this,TamagochiFindGesture.Gaze,k,5.4f);else ImportedTamagochi.FindPose(art,this,number%2==0 ? TamagochiFindGesture.Wonder : TamagochiFindGesture.Smile,k-5.4f,2.6f);Look(a,up);state.EnjoyPlay(.6f*dt,"camp-sky");break;
            }
        }
    }
    private void Closer(string one,string two){if(team.OwnerState.SocialLink(one,two) is {} link){link.SetScoreFrom(one,link.ScoreFrom(one)+1);link.SetScoreFrom(two,link.ScoreFrom(two)+1);}}
    private void Remember(string id,PetState state,string source,string text){if(remembered.Add(id+"/"+source))state.History.Record(TamagochiMemoryKind.Pleasant,source,Site.Area,text,.7f,.7f);}
    // Whatever it showed ends: no open mouth, no lifted paw is left.
    private void Clear(Actor a)
    {
        var art=a.Pet.Art;string id=a.Pet.Pet.Id;
        if(a.Song!=null){ImportedTamagochi.StopSong(art,this);ImportedTamagochi.ReleaseMouth(art,this);TamagochiCreativeSkills.MarkPerforming(id,TamagochiCreativeSkills.Singing,false);a.Song=null;}
        if(a.Dance!=null){ImportedTamagochi.EndDancePose(art,this);TamagochiCreativeSkills.MarkPerforming(id,TamagochiCreativeSkills.Dancing,false);a.Dance=null;}
        ImportedTamagochi.EndFindPose(art,this);ImportedTamagochi.ReleaseAttention(art,(object)this);ImportedTamagochi.ClearExpression(art,this);if(!a.Pet.Layer.Asleep)ImportedTamagochi.CloseEyes(art,false);
        Carry(a,null);a.Goes=a.Bowl=false;a.Found=0;
        a.Beat=null;a.There=a.Counted=a.Playing=false;a.Time=a.Speed=0;
    }
    internal void End()
    {
        foreach(var a in cast.Values)
        {
            Clear(a);var m=a.Pet;if(m.Layer.Asleep)m.Layer.Asleep=false;ImportedTamagochi.CloseEyes(m.Art,false);m.Layer.Autonomy.ClearCallAndNap();m.Layer.Autonomy.Rising.Cancel();m.Layer.Autonomy.Touch.Cancel();
            m.Body.Position=a.Home;m.Body.Rotation=new(0,a.HomeYaw,0);m.Layer.Motion.Reset();m.Body.ResetPhysicsInterpolation();Stand(a);
        }
    }
    internal string Saying(ExpeditionCompanion m)
    {
        var a=Of(m);return m.Layer.Asleep ? "asleep" : a.Guest || Deed!=null ? "with you" : a.Beat is {} beat ? CampPlan.Saying(beat.What) : "resting";
    }

    // The frame of the shared core on the stage.
    internal sealed class Frame(CampShow show,ExpeditionCompanion member) : ITamagochiFrameEnvironment
    {
        public void ValidateRestSupport(){}
        public void AdvanceActivityTime(float dt){}
        public bool PoseSupported=>true;
        public bool InWater=>false;
        public void RouteInterrupted(string reason){}
        public void CallEnded(){}
        public bool TraverseWater(float dt)=>false;
        public bool StepPlayerCare(float dt,out bool changed)
        {
            if(!member.Layer.StepPlayerCare(dt,out changed))return false;
            if(changed && member.Body.GetTree().CurrentScene is GardenGame game)game.SaveExpeditionCare();
            return true;
        }
        public bool StepCurrentAction(float dt,bool mayChoose)=>false;
        public ITamagochiDecisionSource? Decisions=>null;
        public object? ThoughtOwner=>null;
        public void FaceThought(float dt){}
        public void ThoughtInterrupted(){}
        public Vector3 PlayerPosition=>show.Seat;
        public bool Rehearsed=>true;
        public bool Execute(float dt,bool inWater,bool called,ref bool usingGroundRoute){show.Act(show.Of(member),dt);return false;}
    }
}

// The shortest way over the small stage round a few circles (X, Z, radius). Null: there is none.
internal static class CampPaths
{
    private const float Cell=.12f,Left=-3.6f,Back=-1.2f;private const int Wide=61,Deep=27;
    internal static List<Vector2>? Find(Vector2 from,Vector2 to,IReadOnlyList<Vector3> round)
    {
        // Who already stands at one of them, or wants to sit there, may come as near as that.
        var circles=round.Select(c=>{var at=new Vector2(c.X,c.Y);return (At:at,Radius:Mathf.Min(c.Z,Mathf.Min(at.DistanceTo(from),at.DistanceTo(to))-.02f));}).ToArray();
        bool Free(Vector2 a,Vector2 b)=>circles.All(c=>c.At.DistanceTo(Geometry2D.GetClosestPointToSegment(c.At,a,b))>=c.Radius);
        if(Free(from,to))return new(){to};
        Vector2 At(int i)=>new(Left+i%Wide*Cell,Back+i/Wide*Cell);int Of(Vector2 p)=>Mathf.Clamp(Mathf.RoundToInt((p.X-Left)/Cell),0,Wide-1)+Wide*Mathf.Clamp(Mathf.RoundToInt((p.Y-Back)/Cell),0,Deep-1);
        int start=Of(from),end=Of(to);var cost=new Dictionary<int,float>{[start]=0};var came=new Dictionary<int,int>();var queue=new PriorityQueue<int,float>();queue.Enqueue(start,0);var done=new HashSet<int>();
        while(queue.TryDequeue(out int at,out _) && at!=end)
        {
            if(!done.Add(at))continue;
            for(int dx=-1;dx<=1;dx++)for(int dz=-1;dz<=1;dz++)
            {
                int x=at%Wide+dx,z=at/Wide+dz;if(dx==0 && dz==0 || x<0 || z<0 || x>=Wide || z>=Deep)continue;
                int next=x+z*Wide;var p=At(next);if(next!=end && circles.Any(c=>c.At.DistanceTo(p)<c.Radius))continue;
                float c0=cost[at]+(dx!=0 && dz!=0 ? 1.414f : 1);if(cost.TryGetValue(next,out float old) && old<=c0)continue;
                cost[next]=c0;came[next]=at;queue.Enqueue(next,c0+At(next).DistanceTo(to)/Cell);
            }
        }
        if(!came.ContainsKey(end))return null;
        var way=new List<Vector2>{to};for(int i=came[end];i!=start;i=came[i])way.Add(At(i));way.Reverse();
        // Straight where it is free.
        var smooth=new List<Vector2>();var here=from;int k=0;while(k<way.Count){int far=k;for(int n=way.Count-1;n>k;n--)if(Free(here,way[n])){far=n;break;}smooth.Add(here=way[far]);k=far+1;}
        return smooth;
    }
}
