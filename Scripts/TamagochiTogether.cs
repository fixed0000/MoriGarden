using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pet=Mori.TamagochiIntroductions.Candidate;
using Plan=Mori.TamagochiTogetherPlan;

namespace Mori;

// Plays what TamagochiTogetherPlan describes: gathers those who come, keeps every body on its place of the circle and gives
// all of them the pose of the moment. One shared session holds everybody; whoever is picked up or falls asleep ends it.
internal sealed class TamagochiTogether
{
    private sealed class Guest(Pet pet,TamagochiMotion motion)
    {
        internal Pet Pet=pet;internal readonly TamagochiMotion Motion=motion;internal readonly TamagochiWander Route=new();internal readonly TamagochiRising Rising=new();internal float Gait,At,Turned;internal bool There,Up;
    }
    private readonly List<Guest> guests=new();
    private TamagochiSharedAction? session;private Vector3 middle;private float start,wait,t;private bool closing;private double next=-1,seen;private int voices;
    internal static bool Trace;
    internal bool Active=>guests.Count>0;
    internal TogetherKind Kind {get;private set;}
    internal TogetherKind? Asked {get;set;}
    private TogetherKind? last;
    // The ring and the train have a small tune, as long as the game itself; it sounds from the middle of the circle.
    private AudioStreamPlayer3D? tune;
    internal const float TuneRange=16;
    internal bool Tuneful=>GodotObject.IsInstanceValid(tune) && tune!.Playing;
    private void PlayTune()
    {
        string? name=Kind switch{TogetherKind.RingDance=>"ring-dance",TogetherKind.Train=>"train",_=>null};if(name==null || guests[0].Pet.Actor.GetParent() is not Node3D world)return;
        string path=ProjectSettings.GlobalizePath($"res://Audio/{name}.ogg");AudioStream? stream=System.IO.File.Exists(path) ? AudioStreamOggVorbis.LoadFromFile(path) : ResourceLoader.Exists($"res://Audio/{name}.ogg") ? ResourceLoader.Load<AudioStream>($"res://Audio/{name}.ogg") : null;if(stream==null)return;
        tune=new(){Name="CircleTune",Stream=stream,Bus=WorldMusicController.MusicBus,UnitSize=6,MaxDistance=TuneRange,VolumeDb=4};world.AddChild(tune);tune.GlobalPosition=middle+Vector3.Up*.3f;tune.Play();
    }
    private void StopTune()
    {
        if(GodotObject.IsInstanceValid(tune) && tune!.IsInsideTree()){var fading=tune;var tween=fading.CreateTween();tween.TweenProperty(fading,"volume_db",-50,.6);tween.TweenCallback(Callable.From(fading.QueueFree));}tune=null;
    }
    internal string Phase {get;private set;}="Inactive";
    internal int Gatherings {get;private set;}
    internal int Completed {get;private set;}
    internal string LastEnd {get;private set;}="None";
    internal float Seconds=>t;
    internal IReadOnlyList<Pet> Guests=>guests.Select(g=>g.Pet).ToArray();
    internal Vector3 Middle=>middle;
    internal bool Close=>Active && closing;
    internal bool Uses(CharacterBody3D actor)=>guests.Exists(g=>g.Pet.Actor==actor);
    private static bool Valid(Pet c)=>GodotObject.IsInstanceValid(c.Actor) && c.Actor.IsInsideTree() && !c.Actor.IsQueuedForDeletion() && GodotObject.IsInstanceValid(c.Art) && c.Art.IsInsideTree() && !c.Art.IsQueuedForDeletion();
    private static Vector3 On(float angle,float radius)=>new(Mathf.Sin(angle)*radius,0,Mathf.Cos(angle)*radius);

    // A garden that has just been entered keeps quiet for a moment; the clock may also jump back with another save.
    // Called every frame: time that has passed elsewhere (another save, a long absence) does not count as company.
    internal void Present(double now){if(next<0 || now<seen-1 || now>seen+5)next=Math.Max(now+Plan.FirstPause,now<seen-1 ? 0 : next);seen=now;}
    internal bool Due(double now)=>!Active && next>=0 && Math.Abs(now-seen)<=5 && now>=next;
    // Company is mostly for two: a circle is one of the things that may come of it, not the first thing every time.
    private readonly Random mood=new();
    internal bool Feels()=>Asked!=null || mood.NextDouble()<Plan.Wish;
    internal bool TryStart(PetState root,Pet self,IReadOnlyList<Pet> others,Func<Pet,TamagochiMotion?> motion,bool dark,bool wet)
    {
        if(Active || !Valid(self) || !Plan.Ready(self.Pet))return false;int gathering=Gatherings+1;
        var coming=others.Where(c=>Valid(c) && c.Id!=self.Id && Plan.Comes(c.Id,c.Pet,gathering) && c.Actor.Position.DistanceTo(self.Actor.Position)<Plan.InviteRange && Mathf.Abs(c.Actor.Position.Y-self.Actor.Position.Y)<.2f &&
            root.SocialLink(self.Id,c.Id,false) is {Met:true} link && link.ScoreFrom(self.Id)>=0 && link.ScoreFrom(c.Id)>=0 && TamagochiCasualSocial.Visible(self.Actor,c.Actor)).OrderBy(c=>c.Actor.Position.DistanceSquaredTo(self.Actor.Position)).ToList();
        // Two who are cross with each other do not stand in one circle.
        for(int i=coming.Count-1;i>0;i--)if(coming.Take(i).Any(c=>root.SocialLink(c.Id,coming[i].Id,false) is {} between && Math.Min(between.ScoreFrom(c.Id),between.ScoreFrom(coming[i].Id))<0))coming.RemoveAt(i);
        var pets=new List<Pet>{self};pets.AddRange(coming.Take(Plan.Most-1));if(pets.Count<Plan.Fewest)return false;
        var kind=Asked ?? Plan.Choose(pets.Select(p=>p.Pet).ToArray(),dark,wet,gathering,last);var centre=pets.Aggregate(Vector3.Zero,(sum,p)=>sum+p.Actor.Position)/pets.Count;
        foreach(var shift in new[]{Vector3.Zero,new(.8f,0,0),new(-.8f,0,0),new(0,0,.8f),new(0,0,-.8f),new(1.6f,0,1.6f),new(-1.6f,0,-1.6f),new(1.6f,0,-1.6f),new(-1.6f,0,1.6f)})
        {
            if(!Flat(self.Actor,centre+shift,Plan.Clear(kind,pets.Count),pets,out float floor))continue;
            // Round the circle in the order in which they come; who called everybody goes first.
            middle=(centre+shift) with{Y=floor};float Around(Pet p){var way=p.Actor.Position-middle;return Mathf.PosMod(Mathf.Atan2(way.X,way.Z)-Mathf.Atan2(self.Actor.Position.X-middle.X,self.Actor.Position.Z-middle.Z),Mathf.Tau);}
            var order=pets.Skip(1).OrderBy(p=>kind==TogetherKind.Train ? -Around(p) : Around(p)).Prepend(self).ToArray();var toSelf=self.Actor.Position-middle;start=Mathf.Atan2(toSelf.X,toSelf.Z);
            if(GardenGame.SessionsOf(self.Actor) is not {} registry)return false;
            var seats=order.Select((p,i)=>TamagochiSharedGarden.Seat(p,i==0 ? TamagochiSharedRole.Initiator : TamagochiSharedRole.Invited,order[i==0 ? 1 : 0].Id)).ToArray();if(seats.Any(s=>s==null))return false;
            var steps=order.Select(motion).ToArray();if(steps.Any(m=>m==null))return false;
            session=TamagochiSharedAction.TryStart(registry,"Together",nameof(TamagochiTogether),seats!,(member,outcome,reason)=>End(reason,outcome,member.TamagochiId));if(session==null)return false;
            Kind=kind;last=kind;Gatherings=gathering;guests.AddRange(order.Select((p,i)=>new Guest(p,steps[i]!)));wait=t=0;voices=0;closing=false;Phase="Gathering";
            foreach(var g in guests){var from=g.Pet.Actor.Position-middle;g.At=Mathf.Atan2(from.X,from.Z);float round=Around(g.Pet);g.Turned=g==guests[0] ? 0 : kind==TogetherKind.Train ? round-Mathf.Tau : round;}
            if(!session.Confirm(TamagochiActionPhase.Approaching,Phase)){session=null;Clear();return false;}
            TamagochiSounds.Play(self.Art,"voice");return true;
        }
        return false;
    }
    // Level, dry and empty ground for the whole circle.
    private static bool Flat(CharacterBody3D body,Vector3 at,float clear,List<Pet> pets,out float floor)
    {
        floor=body.Position.Y;var space=body.GetWorld3D().DirectSpaceState;var hide=new Godot.Collections.Array<Rid>(pets.Select(p=>p.Actor.GetRid()));
        for(int ring=0;ring<3;ring++)for(int i=0;i<(ring==0 ? 1 : 10);i++)
        {
            var spot=at+On(i*Mathf.Tau/10,clear*ring/2);var probe=TamagochiGroundNavigation.CheckPoint(body,spot,NavigationContext.Garden,body.Position.Y,checkBody:false);if(!probe.Ok || GardenArt.IsPondWater(spot))return false;
            if(ring==0)floor=probe.Floor.Y;else if(Mathf.Abs(probe.Floor.Y-floor)>.05f)return false;
        }
        for(int i=0;i<8;i++)
        {
            var from=at with{Y=floor+.20f};var ray=PhysicsRayQueryParameters3D.Create(from,from+On(i*Mathf.Tau/8,clear),body.CollisionMask);ray.Exclude=hide;if(space.IntersectRay(ray).Count>0)return false;
        }
        return true;
    }
    private Vector3 Spot(int i,float at,out float angle){(angle,float radius)=Plan.Place(Kind,guests.Count,i,at);angle+=start;return middle+On(angle,radius);}
    // The way a body looks: into the circle, along it for the train, out of it for those who lie down (their heads meet inside).
    private float Facing(float angle)=>Kind switch{TogetherKind.Train=>angle+Mathf.Pi/2,TogetherKind.SkyGazing=>angle,_=>angle+Mathf.Pi};
    internal void Advance(float dt,PetState root,Func<Pet,bool> ready)
    {
        if(!Active || dt<=0)return;seen=root.GardenSeconds;
        foreach(var g in guests)if(!Valid(g.Pet) || !ready(g.Pet) || TamagochiCompanionWalkPolicy.Critical(g.Pet.Pet) || g.Pet.Pet.Energy<25){next=root.GardenSeconds+60;End("Unavailable "+g.Pet.Id,TamagochiActionOutcome.Interrupted);return;}
        if(Phase=="Gathering"){Gather(dt,root);return;}
        if(Phase=="Rising")
        {
            foreach(var g in guests)g.Rising.Step(g.Pet.Art,dt);if(guests.All(g=>!g.Rising.Active))Finish(root);return;
        }
        t+=dt;float whole=Plan.Seconds(Kind,guests.Count);
        for(int i=0;i<guests.Count;i++)
        {
            var g=guests[i];var goal=Spot(i,t,out float angle);var body=g.Pet.Actor;var step=(goal-body.Position) with{Y=0};float far=step.Length();
            if(far>.40f){next=root.GardenSeconds+60;End("Pushed out of the circle",TamagochiActionOutcome.ExecutionFailed);return;}
            step=step.LimitLength(.9f*dt);if(far>.0005f && !Slide(body,step)){next=root.GardenSeconds+60;End("Something is in the way",TamagochiActionOutcome.ExecutionFailed);return;}
            body.Rotation=new(0,Mathf.LerpAngle(body.Rotation.Y,Facing(angle),1-Mathf.Exp(-9*dt)),0);g.Gait+=step.Length()*(Kind==TogetherKind.Train ? 15 : 19);
            g.Pet.Pet.Physiology.PlayTag(dt*(Kind is TogetherKind.SkyGazing or TogetherKind.Whispers ? .3f : .8f));
            TamagochiTogetherPose.Apply(g.Pet.Art,this,Kind,i,guests.Select(x=>x.Pet).ToArray(),middle,t,whole,g.Gait,step.Length()>.0004f);
        }
        if(TamagochiTogetherPose.Claps(Kind,guests.Count,t-dt,t))TamagochiSounds.Clap(guests[voices%guests.Count].Pet.Art);
        if(TamagochiTogetherPose.Voice(Kind,guests.Count,t-dt,t) is {} who){voices++;TamagochiSounds.Play(guests[who%guests.Count].Pet.Art,"voice");}
        if(t<whole)return;
        if(Kind==TogetherKind.SkyGazing){Phase="Rising";session?.Progress(TamagochiActionPhase.Executing,Phase);foreach(var g in guests)g.Rising.Begin(g.Pet.Art);}else Finish(root);
    }
    // The ground of the circle was found level and empty before; only the bodies of the others are nearer here than they
    // usually come, and TamagochiContacts keeps those apart.
    private static bool Slide(CharacterBody3D body,Vector3 step)
    {
        if(body.MoveAndCollide(step,testOnly:true) is {} hit && hit.GetCollider() is not CharacterBody3D && hit.GetNormal().Y<.65f){if(Trace)GD.Print("SLIDE "+hit.GetCollider()+" "+hit.GetNormal()+" "+(hit.GetCollider() as Node)?.GetPath());return false;}body.Position+=step;return true;
    }
    // First everybody takes a place on a wider ring, in the order in which they already stand round the middle, so nobody
    // has to pass anybody; then all step into the circle together.
    private const float Wider=.46f;
    private void Gather(float dt,PetState root)
    {
        wait+=dt;if(wait>Plan.Gathering){next=root.GardenSeconds+60;End("Not everybody came: "+string.Join(", ",guests.Select((g,i)=>$"{g.Pet.Id} {((Spot(i,0,out _)-g.Pet.Actor.Position) with{Y=0}).Length():0.00} m r{((g.Pet.Actor.Position-middle) with{Y=0}).Length():0.00} left {Plan.Place(Kind,guests.Count,i,0).Angle-g.Turned:0.00} {closing} {g.Rising.Active}")),TamagochiActionOutcome.ExecutionFailed);return;}
        bool all=true,ranged=true;float outer=Plan.Radius(Kind,guests.Count)+Wider;
        for(int i=0;i<guests.Count;i++)
        {
            var g=guests[i];var body=g.Pet.Actor;
            // One who came on all fours gets up before it takes the others by the paw.
            if(g.Rising.Active){g.Rising.Step(g.Pet.Art,dt);if(!g.Rising.Active)ImportedTamagochi.ClearActionPause(g.Pet.Art);all=ranged=false;continue;}
            var from=(body.Position-middle) with{Y=0};float radius=from.Length(),now=radius>.03f ? Mathf.Atan2(from.X,from.Z) : g.At;
            g.Turned+=Mathf.AngleDifference(g.At,now);g.At=now;float left=Plan.Place(Kind,guests.Count,i,0).Angle-g.Turned;bool moved=false;
            if(radius>outer+.45f)
            {
                // Still far away: the ordinary way over the garden.
                ranged=false;g.There=g.Up=false;var aim=g.Route.Next(body,middle+On(now,outer));var toward=(aim-body.Position) with{Y=0};toward=g.Route.Steer(body,toward,dt);toward=TamagochiMotion.AvoidNeighbors(body,toward);
                moved=g.Motion.Step(body,toward,g.Pet.Pet,false,false,dt,false,out _);g.Gait+=dt*Mathf.Clamp(g.Motion.GroundSpeed*9,4,19);
                if(g.Route.Track(body,aim,true,dt,TamagochiWalkingPace.Evaluate(g.Pet.Pet.Run,g.Pet.Pet.RunAbility,false),.18f)==WanderStatus.Failed){next=root.GardenSeconds+60;End("No way to the circle",TamagochiActionOutcome.ExecutionFailed);return;}
            }
            else
            {
                bool own=Mathf.Abs(left)<.10f;if(!closing && (!own || Mathf.Abs(radius-outer)>.12f))ranged=false;else if(!closing && ImportedTamagochi.IsCrawling(g.Pet.Art)){g.Rising.Begin(g.Pet.Art);all=ranged=false;continue;}else if(!closing)g.Up=true;
                var goal=closing ? Spot(i,0,out _) : middle+On(now+Mathf.Clamp(left,-.35f,.35f),outer);var way=(goal-body.Position) with{Y=0};float far=way.Length();g.There=closing && far<.02f;
                if(far>.02f){Slide(body,way.LimitLength(Mathf.Min(.62f*dt,far)));g.Gait+=dt*8;moved=true;}
                Spot(i,0,out float angle);float turn=closing && far<.12f ? Facing(angle) : !closing && far<=.02f ? now+Mathf.Pi : Mathf.Atan2(way.X,way.Z);body.Rotation=new(0,Mathf.LerpAngle(body.Rotation.Y,turn,1-Mathf.Exp(-8*dt)),0);if(g.There && Mathf.Abs(Mathf.AngleDifference(body.Rotation.Y,turn))>.12f)g.There=false;
            }
            all&=g.There;if(closing || g.Up)ImportedTamagochi.StepPose(g.Pet.Art,g.Gait,moved);else ImportedTamagochi.MovePose(g.Pet.Art,g.Gait,moved,false,false,false,false,false);
            // Who is ready waves to those who are still coming.
            if(!moved)TamagochiTogetherPose.Call(g.Pet.Art,this,wait+i*.4f);
        }
        if(ranged)closing=true;if(!all)return;Phase=Kind.ToString();PlayTune();session?.Progress(TamagochiActionPhase.Executing,Phase);
    }
    private void Finish(PetState root)
    {
        TamagochiSocial.SpentTimeTogether(root,TamagochiSocialActivity.Together,guests.Select(g=>(g.Pet.Id,g.Pet.Pet)).ToArray(),"together-"+Kind.ToString().ToLowerInvariant(),"garden","together-"+session?.Id);
        foreach(var g in guests)g.Pet.Pet.Mood.React(TamagochiEmotion.Happy,.30f,2.5f,"together",25);Completed++;next=root.GardenSeconds+Plan.Pause;End("Finished",TamagochiActionOutcome.Success);
    }
    internal void Cancel(CharacterBody3D? actor=null,string reason="Scene change"){if(Active && (actor==null || Uses(actor)))End(reason,TamagochiActionOutcome.Cancelled);}
    private void End(string reason,TamagochiActionOutcome outcome,string? requester=null)
    {
        if(!Active)return;LastEnd=reason;if(outcome==TamagochiActionOutcome.Cancelled)next=seen+60;Clear();var ending=session;session=null;ending?.FinishFor(requester,outcome,reason);
    }
    private void Clear()
    {
        foreach(var g in guests){g.Route.ClearRoute();g.Rising.Cancel();if(Valid(g.Pet))ImportedTamagochi.MovePose(g.Pet.Art,g.Gait,false,false,false,false,false,false);}guests.Clear();StopTune();Phase="Inactive";
    }
    internal void Rebind(CharacterBody3D body,PetState state,Node3D art){foreach(var g in guests)if(g.Pet.Actor==body)g.Pet=g.Pet with{Pet=state,Art=art};}
}
