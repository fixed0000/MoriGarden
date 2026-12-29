using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// By day a small flock comes down on open ground near the team, hops about and pecks. Whoever comes too near or too fast
// sends it up. One Pet cannot resist and runs right into the middle, another steals up on tiptoe and watches; when it is
// quiet enough, a bird hops up to it.
internal sealed class MeadowBirds : MeadowPlay
{
    internal enum Mood { Coming, Ground, Up }
    internal sealed class Bird
    {
        internal Vector3 At,From,To,Speed;
        internal float Turn,Time,Wait,Peck,Hop;
        internal Mood Mood;
        internal Node3D? Art,Left,Right;
        internal int Kind;
    }
    internal static readonly string[] Kinds={"robin","bluetit","sparrow"};
    // On the beach the birds are gulls: fewer, larger, with slower wings.
    private bool Beach=>nav.Area==WorldCatalog.Cove;
    private float Size=>Beach ? 1.75f : 1;
    private float Room=>Beach ? 1.55f : 1.05f;
    private float Apart=>Beach ? .42f : .22f;
    private readonly List<Bird> flock=new();
    private readonly HashSet<string> asked=new(StringComparer.Ordinal);
    private Vector3 spot,player;
    private float wait,stay,askIn,playerSpeed;
    private AudioStreamPlayer3D? wings;
    internal IReadOnlyList<Bird> Flock=>flock;
    internal Vector3 Spot=>spot;
    internal bool Sitting=>flock.Count>0 && flock.Any(b=>b.Mood==Mood.Ground);
    internal int Landings { get; private set; }
    internal int Startled { get; private set; }
    internal int Rushes { get; private set; }
    internal int Watches { get; private set; }
    internal int Friends { get; private set; }
    internal MeadowBirds(Node3D world,ExpeditionNavigation nav,IReadOnlyList<ExpeditionCompanion> team,DiscoverySystem finds,int seed):base(world,nav,team,finds,seed){room=13;wait=30+30*(float)random.NextDouble();}

    // Above 0 it runs at them, below it rather looks on.
    internal static float Wild(string id,PetState pet)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);var temper=TamagochiFindReactions.Temper(pet);
        return Math.Clamp(.55f*(TamagochiCreativeSkills.Individual(id,"taste/birds")-.5f)+.34f*t.Energetic+.12f*t.Carefree-.16f*t.Kindness-.30f*temper.Calm-.30f*temper.Timid+.06f,-1,1);
    }
    internal void Step(float dt,Vector3 at,bool calm,float speed)
    {
        if(nav.Area!=WorldCatalog.Meadow && !Beach)return;
        player=at;centre=at;playerSpeed=speed;bool fair=MeadowNight.Dark<.3f && MeadowWeather.Rain<.1f;
        if(flock.Count==0)
        {
            if(Enabled && calm && fair && (wait-=dt)<=0 && !Land())wait=5;
        }
        else
        {
            foreach(var bird in flock.ToArray())Move(bird,dt);
            if(Sitting)
            {
                stay-=dt;if(stay<=0 || !fair || Alarmed() is not null)Startle(Alarmed() ?? spot-Vector3.Back);
                else if(Enabled && (askIn-=dt)<=0){askIn=1.2f;Ask();}
            }
            if(flock.Count==0)wait=70+60*(float)random.NextDouble();
        }
        foreach(var runner in runners.ToArray())Play(runner,dt);
        runners.RemoveAll(r=>r.Dropped);
    }
    // ---- The flock. ----
    internal bool Land(Vector3? where=null)
    {
        if(flock.Count>0 || (where ?? Place()) is not {} place)return false;
        spot=place;stay=45+25*(float)random.NextDouble();askIn=2.5f;asked.Clear();Landings++;
        float side=(float)random.NextDouble()*Mathf.Tau;int count=(Beach ? 3 : 5)+random.Next(3),kind=random.Next(Kinds.Length);
        for(int i=0;i<count;i++)
        {
            var to=Around(Room);var from=spot+new Vector3(Mathf.Sin(side)*14+i*.7f,6.5f+i*.4f,Mathf.Cos(side)*14-i*.5f);
            var bird=new Bird { At=from,From=from,To=to,Time=-.18f*i,Kind=random.NextDouble()<.75 ? kind : random.Next(Kinds.Length),Mood=Mood.Coming,Wait=(float)random.NextDouble()*1.5f };
            if(DisplayServer.GetName()!="headless")
            {
                world.AddChild(bird.Art=new Node3D { Name="Bird",Position=from });string name=Beach ? "gull" : Kinds[bird.Kind];
                MeadowFindArt.Attach(bird.Art,name,Transform3D.Identity);
                foreach(int s in new[]{1,-1}){var wing=new Node3D { Position=new(s*.026f,.080f,.012f) };bird.Art.AddChild(wing);MeadowFindArt.Attach(wing,name+(s>0 ? "-wing-l" : "-wing-r"),Transform3D.Identity);if(s>0)bird.Left=wing;else bird.Right=wing;}
            }
            flock.Add(bird);
        }
        return true;
    }
    private Vector3 Around(float far)
    {
        for(int i=0;i<8;i++)
        {
            float a=(float)random.NextDouble()*Mathf.Tau,r=far*Mathf.Sqrt((float)random.NextDouble());var p=new Vector3(spot.X+Mathf.Sin(a)*r,0,spot.Z+Mathf.Cos(a)*r);p.Y=nav.Height(p.X,p.Z);
            if(nav.Safe(p) && flock.All(b=>ExpeditionCompanion.Flat(b.At,p)>Apart && ExpeditionCompanion.Flat(b.To,p)>Apart))return p;
        }
        return spot;
    }
    private Vector3? Place()
    {
        for(int i=0;i<24;i++)
        {
            float a=(float)random.NextDouble()*Mathf.Tau,r=6.5f+4.5f*(float)random.NextDouble();var p=player+new Vector3(Mathf.Sin(a)*r,0,Mathf.Cos(a)*r);p.Y=nav.Height(p.X,p.Z);var flat=new Vector2(p.X,p.Z);
            if(Beach)
            {
                // Rather on the open sand by the sea, out of reach of the waves.
                float inland=p.X-CoastalCove.Shore(p.Z);if(inland<3.2f || i<16 && inland>8 || BeachDiscoveries.Reserved(flat,1.4f))continue;
            }
            else if(i<14 && WindfallMeadow.RouteDistance(flat)>1.6f)continue; // rather on a trail, where they can be seen
            if(!nav.Safe(p) || !Beach && WindfallMeadow.ForestCover(flat)>.55f || team.Any(m=>ExpeditionCompanion.Flat(m.Body.Position,p)<4) || !Beach && (Campfire.Reserved(flat,1) || MeadowDiscoveries.Reserved(flat,.4f)))continue;
            bool open=true;for(int k=0;k<6 && open;k++){var q=p+Vector3.Back.Rotated(Vector3.Up,k*Mathf.Tau/6)*(Room+.05f);q.Y=nav.Height(q.X,q.Z);open=nav.Safe(q) && Mathf.Abs(q.Y-p.Y)<.4f;}
            if(open && team.Any(m=>{var path=nav.Plan(m.Body,p,null,out _);return path.Length>0 && nav.CrossingOn(path)==null;}))return p;
        }
        return null;
    }
    // Who is too near or too quick for them: where from.
    private Vector3? Alarmed()
    {
        if(ExpeditionCompanion.Flat(player,spot)<2.4f+Mathf.Min(playerSpeed,6)*.55f)return player;
        foreach(var pet in team)
        {
            if(pet.Held)continue;float gap=ExpeditionCompanion.Flat(pet.Body.Position,spot);
            if(gap<(runners.Any(r=>r.Pet==pet && r.Stage is Stage.Creep or Stage.Watch or Stage.Proud) ? .85f : 1.75f))return pet.Body.Position;
        }
        return MeadowWind.GustAt(spot)>.6f ? spot-MeadowWind.Along : null;
    }
    internal void Startle(Vector3 from)
    {
        Startled++;var away=spot-from;away.Y=0;away=away.LengthSquared()<.01f ? Vector3.Back : away.Normalized();
        foreach(var bird in flock)
        {
            if(bird.Mood==Mood.Up)continue;
            bird.Mood=Mood.Up;bird.Time=-.28f*(float)random.NextDouble();bird.Speed=away.Rotated(Vector3.Up,-.75f+1.5f*(float)random.NextDouble())*(2.6f+1.4f*(float)random.NextDouble())+Vector3.Up*(2.2f+.9f*(float)random.NextDouble());
        }
        if(DisplayServer.GetName()=="headless")return;
        if(wings==null || !GodotObject.IsInstanceValid(wings))world.AddChild(wings=new(){ Name="Wings",Stream=MeadowSounds.Flutter,VolumeDb=-7,UnitSize=5,MaxDistance=26 });
        wings.GlobalPosition=spot+Vector3.Up*.5f;wings.PitchScale=(Beach ? .62f : .94f)+.14f*(float)random.NextDouble();wings.Play();
    }
    private void Move(Bird bird,float dt)
    {
        bird.Time+=dt;float beat=0,lean=0,scale=1;
        switch(bird.Mood)
        {
            case Mood.Coming:
            {
                float k=Mathf.Clamp(bird.Time/2.6f,0,1),glide=1-Mathf.Pow(1-k,2);var before=bird.At;
                bird.At=new(Mathf.Lerp(bird.From.X,bird.To.X,glide),Mathf.Lerp(bird.From.Y,bird.To.Y,Mathf.Pow(k,1.25f))+.25f*Mathf.Sin(k*9)*(1-k),Mathf.Lerp(bird.From.Z,bird.To.Z,glide));
                var way=bird.At-before;if(way.X*way.X+way.Z*way.Z>1e-7f)bird.Turn=Mathf.Atan2(way.X,way.Z);
                beat=1;lean=-.15f-.45f*k;if(k>=1){bird.Mood=Mood.Ground;bird.At=bird.To;bird.Time=0;}
                break;
            }
            case Mood.Up:
                if(bird.Time<0)break;
                bird.Speed+=Vector3.Up*(.5f*dt)+bird.Speed with{Y=0}*(.35f*dt);bird.At+=bird.Speed*dt+Vector3.Up*(.35f*Mathf.Sin(bird.Time*8)*dt);bird.Turn=Mathf.Atan2(bird.Speed.X,bird.Speed.Z);beat=1;lean=-.35f;
                scale=1-Mathf.SmoothStep(3.6f,4.6f,bird.Time);if(bird.Time>4.6f){bird.Art?.QueueFree();flock.Remove(bird);return;}
                break;
            default: // hop, look, peck
                if(bird.Hop>0)
                {
                    bird.Hop=Mathf.Max(0,bird.Hop-dt/.24f);float k=1-bird.Hop;bird.At=bird.From.Lerp(bird.To,k)+Vector3.Up*(.045f*Mathf.Sin(k*Mathf.Pi));beat=.12f;break;
                }
                if(bird.Peck>0){bird.Peck-=dt;lean=.95f*Mathf.Pow(Mathf.Abs(Mathf.Sin(bird.Peck*7.5f)),2);break;}
                if((bird.Wait-=dt)>0)break;
                bird.Wait=.25f+1.3f*(float)random.NextDouble();double what=random.NextDouble();
                if(what<.42){bird.Peck=.42f*(1+random.Next(3));break;}
                if(what<.55){bird.Turn+=-.9f+1.8f*(float)random.NextDouble();break;}
                var goal=Guest is {} guest && guest.Friend==bird ? guest.At : Around(Room);var step=(goal-bird.At) with{Y=0};if(step.Length()<.05f)break;
                bird.From=bird.At;bird.To=bird.At+step.LimitLength(.17f*(Beach ? 1.3f : 1));bird.To=bird.To with{Y=nav.Height(bird.To.X,bird.To.Z)};bird.Turn=Mathf.Atan2(step.X,step.Z);bird.Hop=1;if(step.Length()>.17f)bird.Wait=.05f+.25f*(float)random.NextDouble();
                break;
        }
        if(bird.Art==null)return;
        bird.Art.Position=bird.At;bird.Art.Rotation=new(lean,bird.Turn,0);bird.Art.Scale=Vector3.One*Mathf.Max(.02f,scale)*Size;
        bool open=beat>0;bird.Left!.Visible=bird.Right!.Visible=open;if(!open)return;
        float flap=Mathf.Sin(bird.Time*(Beach ? 19 : 46)+bird.Kind)*(beat>.5f ? .95f : .5f)+.25f;bird.Left.Rotation=new(0,0,flap);bird.Right.Rotation=new(0,0,-flap);
    }
    // The bird that dares to come nearer to a Pet that keeps quite still.
    private (Bird Friend,Vector3 At)? Guest;

    // ---- What the Pets make of it. ----
    private void Ask()
    {
        foreach(var pet in team.OrderBy(p=>ExpeditionCompanion.Flat(p.Body.Position,spot)))
        {
            if(asked.Contains(pet.Pet.Id) || ExpeditionCompanion.Flat(pet.Body.Position,spot)>9.5f || !Free(pet))continue;
            asked.Add(pet.Pet.Id);bool alone=runners.Count==0;float wild=Wild(pet.Pet.Id,pet.Pet.State);
            if(random.NextDouble()>.55+.35*Math.Abs(wild))continue;
            if(wild<=0 || alone){Join(pet,wild>0);return;}
        }
    }
    internal bool Join(ExpeditionCompanion pet,bool rush)
    {
        var way=(pet.Body.Position-spot) with{Y=0};var side=way.LengthSquared()<.01f ? Vector3.Back : way.Normalized();Vector3? goal=null;
        foreach(float turn in rush ? new[]{0f} : new[]{0f,.5f,-.5f,1,-1})
        {
            var p=spot+side.Rotated(Vector3.Up,turn)*(rush ? .2f : 1.75f);p.Y=nav.Height(p.X,p.Z);
            if(nav.Safe(p) && runners.All(r=>ExpeditionCompanion.Flat(r.Spot,p)>.7f)){var path=nav.Plan(pet.Body,p,null,out _);if(path.Length>0 && nav.CrossingOn(path)==null){goal=p;break;}}
        }
        if(goal is not {} to)return false;
        var runner=rush ? Begin(pet,"running at the birds","Rush","birds","Birds on the ground","Cannot resist") : Begin(pet,"watching the birds","Watch","birds","Birds on the ground","Wants to see them close");
        runner.Spot=to;runner.Lucky=rush;if(rush)Rushes++;else Watches++;return true;
    }
    private void Play(Runner runner,float dt)
    {
        var pet=runner.Pet;if(runner.Dropped || Broken(runner,room+5,"The player has gone on")){Guest=null;return;}
        runner.Time+=dt;pet.HoldSocial(6);float t=runner.Time;var body=pet.Body.Position;bool gone=!Sitting;var above=flock.FirstOrDefault(b=>b.Mood==Mood.Up)?.At ?? spot+Vector3.Up*3;
        switch(runner.Stage)
        {
            case Stage.Notice:
                pet.Face(spot,dt*5);if(t is >.2f and <.3f)Idea(runner,"!",runner.Lucky);Show(runner,TamagochiFindGesture.Spot,t,1,dt);if(t<1)break;
                Idea(runner,null);if(gone){Finish(runner,"The birds have gone",1);break;}
                pet.Tiptoe=!runner.Lucky;Enter(runner,runner.Lucky ? Stage.Run : Stage.Creep,false);pet.UpdateGoal(runner.Spot);break;
            case Stage.Run: // right into the middle!
                ImportedTamagochi.Express(pet.Art,runner,TamagochiExpression.Delighted,.3f,action:runner.Action);
                if(gone){if((runner.Look+=dt)<.5f && ExpeditionCompanion.Flat(body,spot)>.6f)break;runner.Look=0;Enter(runner,Stage.Leap);break;}
                if(ExpeditionCompanion.Flat(body,runner.Spot)<.5f || t>20 || pet.NavigationFailure>4)Enter(runner,Stage.Leap);
                break;
            case Stage.Leap:
                Show(runner,TamagochiFindGesture.Leap,t,1.1f,dt);if(t<1.1f)break;Enter(runner,Stage.LookUp);break;
            case Stage.LookUp: // there they go
            {
                bool glad=runner.Lucky;pet.Face(above,dt*4);Show(runner,glad ? TamagochiFindGesture.Gaze : TamagochiFindGesture.Wonder,t,2.4f,dt);if(t<2.4f)break;
                if(glad)Remember(pet,"birds-rush","Ran into the middle of the birds.",.45f,8,"They all flew up!",TamagochiFindFeeling.Loves);
                else Remember(pet,"birds-watch","Watched the birds until they flew away.",.3f,3,"They have flown away",TamagochiFindFeeling.Amazed);
                Finish(runner,"The birds flew up",1);break;
            }
            case Stage.Creep: // on tiptoe
                ImportedTamagochi.Attend(pet.Art,Owner(runner),spot+Vector3.Up*.1f,80,action:runner.Action);
                if(gone){pet.Tiptoe=false;Enter(runner,Stage.LookUp);break;}
                if(ExpeditionCompanion.Flat(body,runner.Spot)<.5f){pet.Tiptoe=false;Enter(runner,Stage.Watch);break;}
                if(t>16 || pet.NavigationFailure>4)Abandon(runner,"Could not get near");
                break;
            case Stage.Watch: // quite still
            {
                pet.Face(spot,dt*4);if(gone){if(Guest!=null)Guest=null;Enter(runner,Stage.LookUp);break;}
                Show(runner,TamagochiFindGesture.Watch,t,14,dt);
                if(Guest==null && t>2 && runner.Turn==0){runner.Turn=1;if(random.NextDouble()<(BoldForCheck ? 1 : .55)){var way=(body-spot) with{Y=0};var near=body-way.Normalized()*.42f;near.Y=nav.Height(near.X,near.Z);if(nav.Safe(near) && flock.Where(b=>b.Mood==Mood.Ground).OrderBy(b=>ExpeditionCompanion.Flat(b.At,near)).FirstOrDefault() is {} bold){Guest=(bold,near);runner.Turn=2;}}}
                if(runner.Turn==2 && Guest is {} guest && ExpeditionCompanion.Flat(guest.Friend.At,guest.At)<.14f){Friends++;runner.Turn=3;Idea(runner,"♪",true);Enter(runner,Stage.Proud);break;}
                if(t<14)break;
                if(runner.Turn==2)Guest=null;
                Remember(pet,"birds-watch",Beach ? "Watched the gulls for a long time." : "Watched the little birds for a long time.",.4f,4,Beach ? "Such big birds!" : "Such little birds!",TamagochiFindFeeling.Likes);Finish(runner,"Watched the birds",1);break;
            }
            default: // one has come up to it
                if(Guest is {} friend)pet.Face(friend.Friend.At,dt*4);if(gone){Guest=null;Idea(runner,null);Enter(runner,Stage.LookUp);break;}
                Show(runner,TamagochiFindGesture.Smile,t,4.5f,dt);if(t<4.5f)break;
                Guest=null;Remember(pet,"birds-friend",Beach ? "A gull came quite near." : "A little bird came quite near.",.6f,7,"A bird came to me!",TamagochiFindFeeling.Loves);Finish(runner,"A bird came near",1);break;
        }
    }
    internal bool BoldForCheck { get; set; }
    protected override void Dropped(Runner runner){runner.Pet.Tiptoe=false;}
    internal override void End()
    {
        base.End();foreach(var bird in flock)if(bird.Art!=null && GodotObject.IsInstanceValid(bird.Art))bird.Art.QueueFree();
        flock.Clear();Guest=null;if(wings!=null && GodotObject.IsInstanceValid(wings))wings.QueueFree();wings=null;wait=40;
    }
    private readonly HashSet<string> told=new(StringComparer.Ordinal);
    private void Remember(ExpeditionCompanion pet,string source,string text,float valence,float fun,string says,TamagochiFindFeeling feeling)
    {
        var state=pet.Pet.State;state.EnjoyPlay(fun,"birds",EventId(source,pet));state.History.Record(TamagochiMemoryKind.Pleasant,source,nav.Area,text,valence,.35f);
        if(told.Add(pet.Pet.Id+"/"+source))finds.Tell(state.Name+" · "+says,feeling);
    }
}
