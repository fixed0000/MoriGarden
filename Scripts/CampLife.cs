using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// One rest of the travelling team: what everybody does by itself around the fire. The bodies, needs, routes, sleep and
// shared actions are the expedition's own; here only the choice (CampPlan), the places and the poses are the camp's.
internal sealed class CampLife
{
    internal CampSite Site { get; }
    internal Campfire Fire { get; }
    internal Vector3 Centre { get; }
    internal Basis Turn { get; }
    internal float Seconds { get; set; }
    // Where the seated hero is, and which way the fire lies from there.
    internal Vector3 Seat { get; }
    internal Vector3 Front { get; }
    internal Action<string,float>? Tell;
    // A Pet that was called by the player stands in front of the seat.
    internal Action<ExpeditionCompanion>? Arrived;
    internal int Choices { get; private set; }
    internal int GaveUp { get; private set; }

    internal sealed class Doing
    {
        internal CampActivity What;internal TamagochiAction? Action;internal float Time,Length;internal bool There,Counted,Speaks,Slips;internal Vector3 Look;
        internal ExpeditionCompanion? Peer;internal SongAudio? Song;internal bool Playing;internal DancePerformance? Dance;internal PastimeKind Pastime;internal Vector3 Spot,Last;internal float Heading,Still;
    }
    private readonly ExpeditionTeam team;
    private readonly ExpeditionNavigation nav;
    private readonly Dictionary<string,Doing> doing=new(StringComparer.Ordinal);
    private readonly Dictionary<string,CampActivity> last=new(StringComparer.Ordinal);
    private readonly Dictionary<string,double> restless=new(StringComparer.Ordinal);
    private readonly Dictionary<string,int> songs=new(StringComparer.Ordinal),dances=new(StringComparer.Ordinal);
    private readonly HashSet<string> remembered=new(StringComparer.Ordinal);
    private readonly Dictionary<string,HashSet<CampActivity>> done=new(StringComparer.Ordinal);
    internal Doing? Of(ExpeditionCompanion m)=>doing.GetValueOrDefault(m.Pet.Id);
    internal IReadOnlyCollection<CampActivity> Done(ExpeditionCompanion m)=>done.TryGetValue(m.Pet.Id,out var set) ? set : Array.Empty<CampActivity>();
    // What stands here is seen from the camera's side: +Z is towards it.
    internal Vector3 At(float x,float z){var p=Centre+Turn*new Vector3(x,0,z);p.Y=nav.Height(p.X,p.Z);return p;}

    internal CampLife(CampSite site,Campfire fire,ExpeditionTeam team,Vector3 seat)
    {
        Site=site;Fire=fire;this.team=team;nav=team.Navigation;Centre=fire.GlobalPosition;Turn=new(Vector3.Up,site.Yaw);Seat=seat;
        Front=(At(0,.75f)-Seat) with { Y=0 };Front=Front.Normalized();
    }
    private static readonly (float X,float Z)[] Views={(3.0f,1.6f),(-3.5f,-1.2f),(3.5f,-1.0f),(-3.1f,2.2f)},Floor={(.1f,2.5f),(1.7f,2.4f),(-1.3f,2.5f),(2.7f,1.4f)},Mats={(.95f,-3.0f),(1.85f,-2.85f),(2.75f,-2.6f)};
    internal static IReadOnlyList<(float X,float Z)> Beds=>Mats;

    // ---- Choosing ----
    internal CampFacts FactsFor(ExpeditionCompanion m)
    {
        var state=m.Pet.State;
        return new(MeadowNight.Dark,nav.Area==WorldCatalog.Meadow && MeadowWeather.Rain>.4f,Fire.Lit && !Fire.Tired(m.Pet.Id),Friend(m)!=null,TamagochiCreativeSkills.Level(state,TamagochiCreativeSkills.Singing),TamagochiCreativeSkills.Level(state,TamagochiCreativeSkills.Dancing),
            team.Members.Any(n=>n!=m && n.Sleeping),last.TryGetValue(m.Pet.Id,out var was) ? was : null,GameContext.ActiveCharacter);
    }
    private ExpeditionCompanion? Friend(ExpeditionCompanion m)=>team.Members.Where(n=>n!=m && !n.Held && n.Partner==null && n.Pet.State.CanAct && !n.Busy && Of(n)?.What is null or CampActivity.Watch or CampActivity.Rest or CampActivity.BesideHero &&
        !n.Layer.PlayerCareActive && team.OnGoodTerms(m,n)).OrderBy(n=>ExpeditionCompanion.Flat(n.Body.Position,m.Body.Position)).FirstOrDefault();
    internal void Choose(ExpeditionCompanion m)
    {
        var (what,decision)=CampPlan.Choose(m.Pet.State,FactsFor(m),m.Random);m.Pet.State.ExpeditionDecision=decision;Choices++;
        if(!Begin(m,what))Begin(m,CampActivity.Watch);
    }
    // Starts one activity: a place for it, the way there and the action of the shared lifecycle.
    internal bool Begin(ExpeditionCompanion m,CampActivity what)
    {
        Clear(m);var state=m.Pet.State;string id=m.Pet.Id;
        if(what==CampActivity.Fireside)
        {
            if(!team.Discoveries.SitByFire(m,Fire))return false;
            Note(m,what);return true;
        }
        var act=new Doing { What=what };
        float turn=(float)m.Random.NextDouble();
        Vector3? goal=what switch
        {
            CampActivity.Sleep or CampActivity.Rest=>Free(m,Mats,.72f),
            CampActivity.Watch=>Free(m,Views,.7f,turn),
            CampActivity.BesideHero=>Beside(m),
            CampActivity.Called=>Before(m),
            _=>Free(m,Floor,1.05f,turn)
        };
        if(goal is not {} at)return false;
        var way=(at-Centre) with { Y=0 };act.Spot=at;act.Look=at+way.Normalized()*6+Vector3.Up*(what==CampActivity.Watch && MeadowNight.IsNight ? 3.4f : .7f);
        switch(what)
        {
            case CampActivity.Sleep:act.Length=90;break;
            case CampActivity.Rest:act.Length=20+8*turn;break;
            case CampActivity.BesideHero:act.Length=20+14*turn*Math.Clamp(state.BondWith()/60f,.4f,1.3f);act.Look=Seat+Vector3.Up*.85f;break;
            case CampActivity.Called:act.Length=9;act.Look=Seat+Vector3.Up*.85f;break;
            case CampActivity.Watch:act.Length=12+9*turn;break;
            case CampActivity.Sing:
                int number=songs.GetValueOrDefault(id);songs[id]=number+1;var voice=SongVoice.For(id,state.Personality);
                act.Song=TamagochiSongbook.Render(TamagochiSongbook.Perform(TamagochiSongbook.ThemeFor(id,number),TamagochiCreativeSkills.Level(state,TamagochiCreativeSkills.Singing),voice,id,number),voice);act.Length=act.Song.Seconds+1.6f;act.Look=Centre+Vector3.Up*.4f;break;
            case CampActivity.Dance:
                int step=dances.GetValueOrDefault(id);dances[id]=step+1;
                act.Dance=TamagochiDanceBook.Perform(TamagochiDanceBook.FamilyFor(id,step),TamagochiCreativeSkills.Level(state,TamagochiCreativeSkills.Dancing),id,step,ImportedTamagochi.CrawlsByNature(m.Art));act.Length=act.Dance.Seconds+1.2f;break;
            case CampActivity.Play:
                act.Pastime=TamagochiPastimePlan.Choose(state,MeadowWeather.Wet>.4f,null,m.Random.NextDouble());act.Slips=m.Random.NextDouble()<TamagochiPastimePlan.SlipChance(state);act.Length=TamagochiPastimePlan.Seconds(act.Pastime)+.2f;break;
            case CampActivity.Talk or CampActivity.Game:
                if(Friend(m) is not {} friend)return false;
                Clear(friend);act.Length=what==CampActivity.Talk ? 16+8*turn : 12+5*turn;act.Speaks=true;
                var side=Turn*Vector3.Right*.42f;var mine=nav.Nearest(at-side);var its=nav.Nearest(at+side);
                if(ExpeditionCompanion.Flat(mine,its)<.55f || ExpeditionCompanion.Flat(mine,its)>1.6f)return false;
                act.Spot=mine;act.Look=its+Vector3.Up*.35f;act.Peer=friend;var other=new Doing { What=what,Spot=its,Look=mine+Vector3.Up*.35f,Length=act.Length,Peer=m };
                m.SetIntent(ExpeditionIntent.Social,mine,45);friend.SetIntent(ExpeditionIntent.Social,its,45);m.Partner=friend;friend.Partner=m;m.WalkedTogether=friend.WalkedTogether=true;
                team.StartPair(m,friend,what==CampActivity.Talk ? "ExpeditionSharedRest" : "Together");
                act.Action=m.Action;other.Action=friend.Action;doing[id]=act;doing[friend.Pet.Id]=other;Note(m,what);Note(friend,what);TamagochiSounds.Play(m.Art,"voice");return m.Action!=null;
        }
        var intent=what switch { CampActivity.Sleep=>ExpeditionIntent.Sleep,CampActivity.Rest=>ExpeditionIntent.Rest,_=>ExpeditionIntent.Explore };
        m.SetIntent(intent,act.Spot,intent==ExpeditionIntent.Explore ? 40 : act.Length+20);act.Action=m.Action;act.Heading=Mathf.Atan2(-way.X,-way.Z);
        if(what is CampActivity.Dance)act.Heading=Turn.GetEuler().Y;
        doing[id]=act;Note(m,what);return act.Action!=null;
    }
    private void Note(ExpeditionCompanion m,CampActivity what){last[m.Pet.Id]=what;if(!done.TryGetValue(m.Pet.Id,out var set))done[m.Pet.Id]=set=new();set.Add(what);}

    // ---- Places ----
    private bool Taken(ExpeditionCompanion m,Vector3 at,float room)=>ExpeditionCompanion.Flat(at,Seat)<.55f || team.Members.Any(n=>n!=m && (ExpeditionCompanion.Flat(n.Body.Position,at)<room || Of(n) is {} act && ExpeditionCompanion.Flat(act.Spot,at)<room));
    private Vector3? Free(ExpeditionCompanion m,(float X,float Z)[] places,float room,float start=0)
    {
        int first=(int)(start*places.Length)%places.Length;
        for(int i=0;i<places.Length;i++)
        {
            var (x,z)=places[(first+i)%places.Length];var at=At(x,z)+Vector3.Up*.02f;
            if(!nav.Safe(at)){at=nav.Nearest(at);if(ExpeditionCompanion.Flat(at,At(x,z))>1.1f)continue;}
            if(!Taken(m,at,room) && Leads(m,at))return at;
        }
        return null;
    }
    private bool Leads(ExpeditionCompanion m,Vector3 at)=>ExpeditionCompanion.Flat(m.Body.Position,at)<.5f || nav.Plan(m.Body,at,null,out _).Length>0;
    private Vector3? Beside(ExpeditionCompanion m)
    {
        var across=Front.Cross(Vector3.Up);
        foreach(var by in new[]{across*.74f+Front*.12f,-across*.74f+Front*.12f,across*.60f-Front*.55f})
        {var at=Seat+by;at.Y=nav.Height(at.X,at.Z)+.02f;if(nav.Safe(at) && !Taken(m,at,.45f) && Leads(m,at))return at;}
        return null;
    }
    private Vector3? Before(ExpeditionCompanion m)
    {
        foreach(var by in new[]{Front*.80f,Front*.80f+Front.Cross(Vector3.Up)*.22f,Front*.80f-Front.Cross(Vector3.Up)*.22f})
        {var at=Seat+by;at.Y=nav.Height(at.X,at.Z)+.02f;if(nav.Safe(at) && Leads(m,at))return at;}
        return null;
    }

    // ---- The player's wishes ----
    // Null: it comes. Otherwise why not.
    internal string? Come(ExpeditionCompanion m,bool food)
    {
        string name=m.Pet.State.Name;
        if(CampPlan.Refuses(m.Pet.State,m.Sleeping,food) is {} why)return name+" "+why;
        if(m.Layer.PlayerCareActive)return name+" is with you already.";
        // Whoever stands in front of the seat makes room.
        foreach(var other in team.Members)if(other!=m && ExpeditionCompanion.Flat(other.Body.Position,Seat+Front*.8f)<.55f && !other.Layer.PlayerCareActive && !other.Sleeping){other.Cancel(TamagochiActionOutcome.Interrupted,"makes room");Begin(other,CampActivity.Watch);}
        if(m.Partner is {} friend){friend.Partner=null;m.Partner=null;friend.Stay(0);}
        m.Cancel(TamagochiActionOutcome.Interrupted,"called in the camp");
        if(!Begin(m,CampActivity.Called))return name+" finds no way to you.";
        TamagochiSounds.Play(m.Art,"voice");return null;
    }

    // ---- Every step ----
    internal void Step(float dt)
    {
        Seconds+=dt;
        // The hero keeps the fire going.
        if(Fire.Left<45)Fire.Light();
        foreach(var m in team.Members)
        {
            string id=m.Pet.Id;
            if(Of(m) is not {} act)continue;
            if(m.Action==null || !ReferenceEquals(act.Action,m.Action)){Clear(m);continue;}
            // No way after all: it does something else instead of running on the spot.
            if(!act.There && m.Intent!=ExpeditionIntent.Observe && !m.AtGoal && m.NavigationFailure>4){GaveUp++;Clear(m);m.Stay(0);continue;}
            // Somebody stands where it wanted to: close by is as good.
            if(!act.There && !m.AtGoal)
            {
                act.Still=ExpeditionCompanion.Flat(act.Last,m.Body.Position)>.25f*dt ? 0 : act.Still+dt;act.Last=m.Body.Position;
                if(act.Still>.7f && ExpeditionCompanion.Flat(m.Body.Position,act.Spot)<.75f){act.Spot=m.Body.Position;act.Still=0;m.UpdateGoal(act.Spot);}
            }
            if(act.What==CampActivity.Sleep && m.Sleeping){m.Stay(m.Pet.State.Energy>=(MeadowNight.IsNight ? 99.5f : 92) ? 0 : 30);continue;}
            if(act.What is CampActivity.Talk or CampActivity.Game && !act.There && m.AtGoal && act.Peer is {} peer && Of(peer) is {} its && !peer.AtGoal && its.Action==peer.Action)m.Stay(20);
        }
    }
    // The pose of one Pet at its place. False: an ordinary stand.
    internal bool Present(ExpeditionCompanion m,float dt)
    {
        if(Of(m) is not {} act || act.What is CampActivity.Sleep or CampActivity.Rest || !ReferenceEquals(act.Action,m.Action))return false;
        if(m.Intent is not (ExpeditionIntent.Explore or ExpeditionIntent.Social))return false;
        if(act.Peer is {} waited && !act.There && !(waited.AtGoal && Of(waited)?.Peer==m)){m.Face(act.Look,dt*2);return false;}
        if(!act.There){act.There=true;act.Time=0;m.Stay(act.Length);if(act.What==CampActivity.Called)Arrived?.Invoke(m);if(m.Layer.PlayerCareActive || Of(m)!=act)return true;}
        act.Time+=dt;float t=act.Time,left=act.Length-t,w=Mathf.SmoothStep(0,.7f,t)*Mathf.SmoothStep(0,.6f,left);var art=m.Art;var state=m.Pet.State;
        void Look(Vector3 at)=>ImportedTamagochi.Attend(art,this,at,70);
        void Face(TamagochiExpression face)=>ImportedTamagochi.Express(art,this,face,.3f);
        switch(act.What)
        {
            case CampActivity.BesideHero:
            {
                // It sits down, looks into the fire and up at its person in turn.
                bool up=Mathf.PosMod(t,7)<3.2f;m.Face(up ? act.Look : Centre,dt*1.4f);ImportedTamagochi.CampfirePose(art,this,Mathf.PosMod(t,14)<9 ? CampPose.Hum : CampPose.Warm,t+m.Pet.Id.Length,w);
                Look(up ? act.Look : Centre+Vector3.Up*.4f);Face(state.Fullness<30 ? TamagochiExpression.Sad : up ? TamagochiExpression.Happy : TamagochiExpression.Neutral);
                if(state.Fullness<30 && Mathf.PosMod(t,8)<dt)m.Art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.SetIdea(this,"!",false);
                state.EnjoyPlay(.12f*dt,"camp-beside");
                if(!act.Counted && t>9){act.Counted=true;if(state.Fullness>=30)state.ChangeRelationship(.15f);Remember(m,"camp-hero","Sat by the fire beside "+GameCharacters.Named(GameContext.ActiveCharacter)+".");}
                break;
            }
            case CampActivity.Called:
                m.Face(act.Look,dt*3);Look(act.Look);Face(TamagochiExpression.Curious);return false;
            case CampActivity.Watch:
                m.Face(act.Look,dt*1.6f);ImportedTamagochi.FindPose(art,this,t<act.Length*.75f ? TamagochiFindGesture.Gaze : TamagochiFindGesture.Smile,t,act.Length,act.Action);Look(act.Look);state.EnjoyPlay(.10f*dt,"camp-view");
                if(!act.Counted && t>8){act.Counted=true;Remember(m,"camp-view",MeadowNight.IsNight ? "Watched the stars from the camp." : "Watched the country round the camp.");}
                break;
            case CampActivity.Sing:
            {
                m.Face(act.Look,dt*2);if(!act.Playing){act.Playing=true;if(DisplayServer.GetName()!="headless")ImportedTamagochi.PlaySong(art,this,act.Song!);ExpeditionMoments.Mark(team.OwnerState.Expedition,m.Pet.Id,"song");TamagochiCreativeSkills.MarkPerforming(m.Pet.Id,TamagochiCreativeSkills.Singing,true);}
                ImportedTamagochi.CampfirePose(art,this,CampPose.Sing,t,w);ImportedTamagochi.SetMouth(art,this,t<act.Song!.Seconds ? act.Song.MouthAt(t) : 0);Look(act.Look);Face(TamagochiExpression.Happy);state.EnjoyPlay(.22f*dt,"camp-song");
                break;
            }
            case CampActivity.Dance:
            {
                float at=Mathf.Clamp(t-.4f,0,act.Dance!.Seconds);var sample=act.Dance.At(at);
                if(!act.Playing){act.Playing=true;act.Spot=m.Body.Position;TamagochiCreativeSkills.MarkPerforming(m.Pet.Id,TamagochiCreativeSkills.Dancing,true);}
                if(!act.Dance.Sitting)
                {
                    var (place,yaw)=ImportedTamagochi.DancePlace(art,sample,act.Spot,act.Heading);var step=(place-m.Body.Position) with { Y=0 };
                    if(step.Length()>.0005f)m.Body.MoveAndCollide(step.LimitLength(.05f));m.Body.Rotation=new(0,Mathf.RotateToward(m.Body.Rotation.Y,yaw,dt*5),0);
                }
                ImportedTamagochi.DancePose(art,this,new(sample,act.Spot,act.Heading,act.Dance.Sitting,w));Face(TamagochiExpression.Happy);state.EnjoyPlay(.24f*dt,"camp-dance");
                break;
            }
            case CampActivity.Play:
                ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);TamagochiPastimePose.Apply(art,this,act.Pastime,act.Slips,t);state.EnjoyPlay(.35f*dt,"camp-play");
                break;
            case CampActivity.Talk:
            {
                // They tell and listen in turn, and laugh at the end.
                m.Face(act.Look,dt*2.4f);bool mine=(int)(t/4.2f)%2==(act.Speaks ? 0 : 1),laugh=left<3.2f;ImportedTamagochi.CampfirePose(art,this,laugh ? CampPose.Laugh : mine ? CampPose.Tell : CampPose.Listen,t,w);
                Look(act.Look);Face(laugh ? TamagochiExpression.Delighted : mine ? TamagochiExpression.Happy : TamagochiExpression.Curious);if(mine && Mathf.PosMod(t,4.2f) is var beat && (beat<dt || beat>2 && beat-dt<=2))TamagochiSounds.Play(art,laugh ? "cheer" : "voice");
                state.EnjoyPlay(.18f*dt,"camp-talk");if(!act.Counted && t>6){act.Counted=true;if(act.Speaks)team.RestedSideBySide(m);}
                break;
            }
            case CampActivity.Game:
            {
                // Clapping hands: up, together, round.
                m.Face(act.Look,dt*2.4f);var g=((int)(t/2.6f)%3) switch { 0=>TamagochiFindGesture.Cheer,1=>TamagochiFindGesture.Pat,_=>TamagochiFindGesture.Twirl };
                ImportedTamagochi.FindPose(art,this,g,Mathf.PosMod(t,2.6f),2.6f,act.Action);Look(act.Look);if(Mathf.PosMod(t,5.2f)<dt)TamagochiSounds.Play(art,"cheer");state.EnjoyPlay(.32f*dt,"camp-game");
                break;
            }
        }
        return true;
    }
    private void Remember(ExpeditionCompanion m,string source,string text)
    {
        if(remembered.Add(m.Pet.Id+"/"+source))m.Pet.State.History.Record(TamagochiMemoryKind.Pleasant,source,nav.Area,text,.7f,.7f);
    }
    // Whatever it showed ends with the action: no open mouth, no lifted paw is left.
    internal void Clear(ExpeditionCompanion m)
    {
        if(!doing.Remove(m.Pet.Id,out var act) || !GodotObject.IsInstanceValid(m.Art))return;
        var art=m.Art;
        if(act.Song!=null){ImportedTamagochi.StopSong(art,this);ImportedTamagochi.ReleaseMouth(art,this);TamagochiCreativeSkills.MarkPerforming(m.Pet.Id,TamagochiCreativeSkills.Singing,false);}
        if(act.Dance!=null){ImportedTamagochi.EndDancePose(art,this);TamagochiCreativeSkills.MarkPerforming(m.Pet.Id,TamagochiCreativeSkills.Dancing,false);}
        ImportedTamagochi.EndFindPose(art,this);ImportedTamagochi.ReleaseAttention(art,(object)this);ImportedTamagochi.ClearExpression(art,this);art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.SetIdea(this,null,false);
    }
    internal void End(){foreach(var m in team.Members)Clear(m);doing.Clear();}
    internal string Saying(ExpeditionCompanion m)=>m.Layer.PlayerCareActive ? "with you" : m.Sleeping ? "asleep" : Of(m) is {} act ? act.There || act.What is CampActivity.Rest ? CampPlan.Saying(act.What) : "on its way" : team.Discoveries.Sessions.Any(s=>s.Pet==m) ? "by the fire" : "looking around";
}
