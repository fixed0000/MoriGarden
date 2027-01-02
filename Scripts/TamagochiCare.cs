using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pet=Mori.TamagochiIntroductions.Candidate;

namespace Mori;

internal sealed class TamagochiCare
{
    private sealed class Participant(Pet pet,TamagochiMotion motion,NavigationContext context)
    {
        internal readonly Pet Pet=pet;
        internal readonly TamagochiMotion Motion=motion;
        internal readonly TamagochiWander Route=new(){ContextOverride=context};
        internal Queue<Vector3>? Way;
        internal Vector3 Goal;
        internal float Gait;
    }

    private sealed class Visit(TamagochiCareKind kind,Participant adult,Participant child,string area)
    {
        internal readonly TamagochiCareKind Kind=kind;
        internal readonly Participant Adult=adult,Child=child;
        internal readonly string Area=area;
        internal TamagochiSharedAction Session=null!;
        internal TamagochiAction Action=>Session.MemberFor(Adult.Pet.Id)!.Action;
        internal TamagochiGrip.Lease? ComfortGrip;
        internal TamagochiItemHandoff? Delivery;
        internal FruitTree? Fruit;
        internal ResourceReservation? FruitLease;
        internal Vector3 MealPoint,CarryPoint,LiftPoint;
        internal FruitMeal? Meal;
        internal int StartBites,Phase;
        internal float Total,Time;
        internal bool Touch,Spoke;
        internal void Next(){Phase++;Time=0;}
    }

    private readonly List<Visit> visits=new();
    private readonly Dictionary<string,double> until=new(StringComparer.Ordinal);
    private double clock;
    internal int Starts {get;private set;}
    internal int ChildRequests {get;set;}
    internal int Completed {get;private set;}
    internal int Declined {get;private set;}
    internal int Cancelled {get;private set;}
    internal int Transfers {get;private set;}
    internal int Touches {get;private set;}
    internal float ClosestTouch {get;private set;}=float.PositiveInfinity;
    internal string ContactDiagnostic {get;private set;}="";
    internal string NearbyHint(Vector3 player)
    {
        foreach(var v in visits)
            if(Valid(v.Adult.Pet) && v.Adult.Pet.Actor.Position.DistanceTo(player)<4.7f)
                return v.Kind switch
                {
                    TamagochiCareKind.Comfort=>"Comforting a young Tamagochi",
                    TamagochiCareKind.Food=>"Bringing food to a young Tamagochi",
                    _=>"Guiding a young Tamagochi to shelter"
                };
        return "";
    }
    internal TamagochiCareKind? LastKind {get;private set;}
    internal string LastReason {get;private set;}="";
    internal bool Uses(CharacterBody3D actor)=>visits.Any(v=>v.Adult.Pet.Actor==actor || v.Child.Pet.Actor==actor);

    internal void Clock(double seconds)
    {
        if(seconds<clock)until.Clear();
        clock=seconds;
    }
    internal bool Ready(string id)=>until.GetValueOrDefault(id)<=clock;
    internal void Decline(Pet adult,Pet child)
    {
        Delay(adult,child,false);Declined++;LastReason="Invitation declined";
    }
    internal void Delay(Pet adult,Pet child,bool started)
    {
        foreach(var key in until.Where(e=>e.Value<=clock).Select(e=>e.Key).ToArray())until.Remove(key);
        until[adult.Id]=clock+(started ? TamagochiCarePolicy.AdultInterval : TamagochiCarePolicy.AttemptInterval);
        until[child.Id]=clock+(started ? TamagochiCarePolicy.ChildInterval : 9);
    }
    internal void Delegated(TamagochiCareKind kind,Pet adult,Pet child)
    {Delay(adult,child,true);Starts++;LastKind=kind;}
    internal void Credit(PetState root,TamagochiCareKind kind,Pet adult,Pet child,string area,string id)
    {
        if(TamagochiSocial.SpentTimeTogether(root,TamagochiSocialActivity.Care,
            new[]{(adult.Id,adult.Pet),(child.Id,child.Pet)},"care-"+kind.ToString().ToLowerInvariant(),area,id))Completed++;
    }

    private static float Flat(Vector3 p)=>new Vector2(p.X,p.Z).Length();
    private static bool Valid(Pet p)=>GodotObject.IsInstanceValid(p.Actor) && p.Actor.IsInsideTree() &&
        !p.Actor.IsQueuedForDeletion() && GodotObject.IsInstanceValid(p.Art) && p.Art.IsInsideTree() && !p.Art.IsQueuedForDeletion();

    private static bool SetGoal(Participant p,Vector3 at,string area,NavigationContext context)
    {
        var probe=TamagochiGroundNavigation.CheckPoint(p.Pet.Actor,at,context,p.Pet.Actor.Position.Y);
        if(!probe.Ok)return false;
        var map=GroundMap.For(area);
        bool straight=TamagochiGroundNavigation.CheckSegment(p.Pet.Actor,p.Pet.Actor.Position,probe.Floor,context)==GroundRejection.None;
        var way=straight ? null : map?.Way(p.Pet.Actor,probe.Floor,context);
        if(!straight && way==null && TamagochiGroundNavigation.FindDetour(p.Pet.Actor,p.Pet.Actor.Position,probe.Floor,context)==null)return false;
        p.Route.ClearRoute();p.Goal=probe.Floor;p.Way=way==null ? null : new(way);
        return true;
    }

    private static Vector3 Offset(Vector3 from,Vector3 to,float distance)
    {
        var side=(from-to) with{Y=0};
        return to+(side.LengthSquared()<.001f ? Vector3.Back : side.Normalized())*distance;
    }

    internal bool Start(Pet adult,Pet child,TamagochiMotion adultMotion,TamagochiMotion childMotion,
        TamagochiCareKind kind,string area,Node3D world,GardenActivityClaims claims,FruitTree? item=null)
    {
        if(!Ready(adult.Id) || !Ready(child.Id) || Uses(adult.Actor) || Uses(child.Actor))return false;
        var ground=LeisureAreas.Context(area);
        var a=new Participant(adult,adultMotion,ground);var b=new Participant(child,childMotion,ground);
        var visit=new Visit(kind,a,b,area);
        switch(kind)
        {
            case TamagochiCareKind.Comfort:
                if(!SetGoal(a,Offset(adult.Actor.Position,child.Actor.Position,.41f),area,ground))return false;
                break;
            case TamagochiCareKind.Food:
                if(item==null || !item.HasFruitOnGround || !claims.Free(item,adult.Actor) ||
                    !SetGoal(a,Offset(adult.Actor.Position,item.FruitPosition,.25f),area,ground))return false;
                visit.Delivery=new(item);
                visit.Fruit=item;
                visit.StartBites=item.Bites;
                break;
            case TamagochiCareKind.Shelter:
                if(!FindShelter(a,b,area,world,ground))return false;
                break;
            default:return false;
        }
        if(TamagochiSharedGarden.StartPair(adult,child,"Care",nameof(TamagochiCare),
            (member,result,reason)=>End(visit,claims,result,reason,member.TamagochiId)) is not {} session)return false;
        visit.Session=session;
        if(item!=null)
        {
            var member=session.MemberFor(adult.Id)!;
            visit.FruitLease=claims.Acquire(item,adult.Actor,member.Slot.Lifecycle,member.Action);
            if(visit.FruitLease==null){session.Finish(TamagochiActionOutcome.StartFailed,"Fruit reservation unavailable");return false;}
        }
        if(!session.Confirm(TamagochiActionPhase.Executing,"Care: "+kind)){claims.Release(visit.FruitLease);return false;}
        visits.Add(visit);Delegated(kind,adult,child);
        return true;
    }

    private static bool FindShelter(Participant adult,Participant child,string area,Node3D world,NavigationContext context)
    {
        RainCover.Gather(world);
        foreach(var roof in RainCover.All.Where(r=>Flat(r.At-child.Pet.Actor.Position)<10)
            .OrderBy(r=>Flat(r.At-child.Pet.Actor.Position)))
        {
            var floor=roof.At with {Y=child.Pet.Actor.Position.Y};
            for(int i=0;i<8;i++)
            {
                var direction=Vector3.Forward.Rotated(Vector3.Up,i*Mathf.Tau/8);
                if(!SetGoal(adult,floor+direction*.9f,area,context) ||
                   !SetGoal(child,floor+direction.Rotated(Vector3.Up,1.8f)*.9f,area,context))continue;
                if(RainCover.Over(adult.Goal+Vector3.Up*.5f) && RainCover.Over(child.Goal+Vector3.Up*.4f))return true;
            }
        }
        return false;
    }

    internal void Advance(float dt,PetState root,Func<Pet,bool> ready,GardenActivityClaims claims)
    {
        Clock(root.GardenSeconds);
        foreach(var v in visits.ToArray())
        {
            var adult=v.Adult.Pet;var child=v.Child.Pet;
            bool available=Valid(adult) && Valid(child) && ready(adult) && ready(child) &&
                TamagochiCarePolicy.Ready(adult.Pet) &&
                (v.Meal!=null || TamagochiCarePolicy.Ready(child.Pet)) &&
                v.Total<48 && adult.Actor.Position.DistanceTo(child.Actor.Position)<11;
            if(!available){End(v,claims,TamagochiActionOutcome.Interrupted,"Participant unavailable");continue;}
            v.Total+=dt;v.Time+=dt;
            int result=v.Kind switch
            {
                TamagochiCareKind.Comfort=>Comfort(v,dt),
                TamagochiCareKind.Food=>Food(v,dt,claims),
                _=>Shelter(v,dt)
            };
            if(result>0)
            {
                Credit(root,v.Kind,adult,child,v.Area,v.Session.Id.ToString());
                End(v,claims,TamagochiActionOutcome.Success,"Care completed");
            }
            if(result<0)End(v,claims,TamagochiActionOutcome.ExecutionFailed,"Route or contact unavailable: "+v.Kind+" phase "+v.Phase+(v.Delivery!=null ? $"; paw gap {v.Delivery.LastGap:F3}" : ""));
        }
    }

    private static int Walk(Participant p,float dt,bool wait=false,float precision=.185f)
    {
        var actor=p.Pet.Actor;
        while(p.Way is {Count:>0} && Flat(p.Way.Peek()-actor.Position)<.28f)
        {p.Way.Dequeue();p.Route.ClearRoute();}
        var point=p.Way is {Count:>0} ? p.Way.Peek() : p.Goal;
        var gap=(point-actor.Position) with{Y=0};
        if(wait || (p.Way==null || p.Way.Count==0) && gap.Length()<precision)
        {
            Stand(p,dt);return wait ? 0 : 1;
        }
        var aim=p.Route.Next(actor,point);
        var toward=p.Route.Steer(actor,(aim-actor.Position) with{Y=0},dt);
        var step=gap.Length()<.43f ? toward : TamagochiMotion.AvoidNeighbors(actor,toward);
        if(precision<.1f && step.LengthSquared()>0 && step.Length()<.23f)step=step.Normalized()*.23f;
        bool moved=p.Motion.Step(actor,step,p.Pet.Pet,false,false,dt,false,out _);
        p.Gait+=dt*Mathf.Clamp(p.Motion.GroundSpeed*9,4,19);
        ImportedTamagochi.MovePose(p.Pet.Art,p.Gait,moved,false,false,false,false,false);
        return p.Route.Track(actor,aim,true,dt,TamagochiWalkingPace.Evaluate(p.Pet.Pet.Run,p.Pet.Pet.RunAbility,false))==WanderStatus.Failed ? -1 : 0;
    }

    private static void Stand(Participant p,float dt)
    {
        p.Motion.Step(p.Pet.Actor,Vector3.Zero,p.Pet.Pet,false,false,dt,false,out _);
        ImportedTamagochi.MovePose(p.Pet.Art,p.Gait,false,false,false,false,false,false);
    }
    private static void Face(Pet p,Vector3 target,float dt)
    {
        var dir=(target-p.Actor.Position) with{Y=0};
        if(dir.LengthSquared()>.001f)
            p.Actor.Rotation=new(0,Mathf.LerpAngle(p.Actor.Rotation.Y,Mathf.Atan2(dir.X,dir.Z),1-Mathf.Exp(-12*dt)),0);
    }

    private int Comfort(Visit v,float dt)
    {
        var adult=v.Adult.Pet;var child=v.Child.Pet;
        Stand(v.Child,dt);
        if(v.Phase==0)
        {
            v.Session.Progress(TamagochiActionPhase.Executing,"Approaching child");
            int moving=Walk(v.Adult,dt,precision:.055f);
            if(moving<=0)return moving;
            v.Next();v.Session.Progress(TamagochiActionPhase.Executing,"Comforting");
        }
        Stand(v.Adult,dt);
        var turn=child.Actor.Position-adult.Actor.Position;
        Face(adult,adult.Actor.Position+turn.Rotated(Vector3.Up,.70f),dt);
        Face(child,adult.Actor.Position,dt);
        if(!v.Spoke){v.Spoke=true;TamagochiSounds.Play(adult.Art,"coo");}
        ImportedTamagochi.AttendPeer(adult,child,v.Session,.3f,64);
        ImportedTamagochi.AttendPeer(child,adult,v.Session,.3f,55);
        var focus=child.Art.FindChild("HeadPivot",true,false) is Node3D head ? head.GlobalPosition : child.Actor.Position+Vector3.Up*.28f;
        v.ComfortGrip??=TamagochiGrip.For(adult.Art).Claim(v,action:v.Action);
        using var pose=ImportedTamagochi.Authorize(adult.Art,v,TamagochiPoseKind.Grip,
            ()=>visits.Contains(v),"Care",v.Action,TamagochiVisualChannels.Body|TamagochiVisualChannels.Legs);
        float ease=Mathf.SmoothStep(0,1,v.Time/.8f)*(1-Mathf.SmoothStep(4,5,v.Time));
        if(pose.Granted && v.ComfortGrip!=null)
        {
            TamagochiGrip.Bend(adult.Art,.72f*ease,focus,v.ComfortGrip);
            if(TamagochiGrip.Shoulder(adult.Art,true,out var right,out _) && TamagochiGrip.Shoulder(adult.Art,false,out var left,out _))
            {
                bool useRight=right.DistanceSquaredTo(focus)<=left.DistanceSquaredTo(focus);
                var joint=useRight ? right : left;
                var outward=(joint-focus).Normalized();
                var contact=focus+outward*.146f+Vector3.Up*(.013f*Mathf.Sin(v.Time*6));
                float gap=TamagochiGrip.OnePaw(adult.Art,contact,useRight,ease,v.ComfortGrip,0);
                if(gap<ClosestTouch){ClosestTouch=gap;ContactDiagnostic=$"Gap {gap:F3}; shoulders {joint}; head {focus}; bodies {adult.Actor.Position}/{child.Actor.Position}";}
                if(gap<.038f && !v.Touch){Touches++;v.Touch=true;}
            }
        }
        if(v.Time>=.8f && v.Time<=4.8f)child.Pet.Mood.Soothe(dt*(v.Touch ? .32f : .13f));
        if(v.Time<5.1f)return 0;
        child.Pet.Mood.React(TamagochiEmotion.Happy,.24f,3,"care-comfort",32);
        return 1;
    }

    private int Food(Visit v,float dt,GardenActivityClaims claims)
    {
        var a=v.Adult;var b=v.Child;var adult=a.Pet;var child=b.Pet;
        var delivery=v.Delivery!;var item=v.Fruit!;
        if(!delivery.Live || v.FruitLease==null || !claims.IsTarget(v.FruitLease,item))return -1;
        Stand(b,dt);
        switch(v.Phase)
        {
            case 0:
                v.Session.Progress(TamagochiActionPhase.Executing,"Fetching fruit");
                int going=Walk(a,dt,precision:.045f);
                if(going<=0)return going;
                v.Next();return 0;
            case 1:
                Stand(a,dt);Face(adult,item.FruitPosition,dt);
                if(!delivery.Lift(adult.Art,v.Action,Mathf.SmoothStep(0,1,v.Time/.85f)))return v.Time>2 ? -1 : 0;
                var ground=LeisureAreas.Context(v.Area);
                if(!SetGoal(a,Offset(adult.Actor.Position,child.Actor.Position,.56f),v.Area,ground))return -1;
                v.LiftPoint=item.FruitPosition;
                v.Next();return 0;
            case 2:
                bool lift=v.Time<.46f;
                int walking=Walk(a,dt,wait:lift,precision:.052f);
                if(!TamagochiGrip.Shoulder(adult.Art,true,out var right,out _) || !TamagochiGrip.Shoulder(adult.Art,false,out var left,out _))return -1;
                var size=ToyCar.BodySize(adult.Art);
                var forward=adult.Actor.Basis.Z.Normalized();
                var hold=(left+right)*.5f+forward*(.135f*size.Z)-Vector3.Up*(.075f*size.Y);
                if(lift)
                {
                    float raised=Mathf.SmoothStep(0,1,v.Time/.46f);
                    if(!delivery.Carry(adult.Art,v.LiftPoint.Lerp(hold,raised),.56f*(1-raised)))return -1;
                }
                else if(!delivery.Carry(adult.Art,hold) && !delivery.Carry(adult.Art,hold-forward*.055f))return -1;
                if(walking<=0)return walking;
                v.CarryPoint=item.FruitPosition;
                v.MealPoint=Offset(adult.Actor.Position,child.Actor.Position,.34f)+Vector3.Up*.17f;
                v.Next();v.Session.Progress(TamagochiActionPhase.Executing,"Offering fruit");return 0;
            case 3:
                Stand(a,dt);Face(adult,child.Actor.Position,dt);Face(child,adult.Actor.Position,dt);
                float give=Mathf.SmoothStep(0,1,v.Time/.85f);
                if(give<1){delivery.Carry(adult.Art,v.CarryPoint.Lerp(v.MealPoint,give),.58f*give);return 0;}
                if(!delivery.PutDown(adult.Art,v.MealPoint))return -1;
                Transfers++;
                v.Meal=new();v.Meal.Begin(item,child.Pet,v.MealPoint);v.Next();
                TamagochiSounds.Play(adult.Art,"coo");
                return 0;
            default:
                Stand(a,dt);Face(child,v.MealPoint,dt);
                v.Session.Progress(TamagochiActionPhase.Executing,"Eating together");
                v.Meal!.Advance(dt,item,child.Pet,child.Art,v.MealPoint);
                if(item.Bites>=FruitTree.BiteCount){item.Regrow();return 1;}
                if(!v.Meal.Rejected)return 0;
                item.Release(Vector3.Zero);return item.Bites>v.StartBites ? 1 : -1;
        }
    }

    private static int Shelter(Visit v,float dt)
    {
        if(v.Phase==0)
        {
            Stand(v.Adult,dt);Stand(v.Child,dt);
            Face(v.Adult.Pet,v.Child.Pet.Actor.Position,dt);
            ImportedTamagochi.AttendPeer(v.Child.Pet,v.Adult.Pet,v.Session,.28f,59);
            if(!v.Spoke){TamagochiSounds.Play(v.Adult.Pet.Art,"coo");v.Spoke=true;}
            if(v.Time>=.85f){v.Next();v.Session.Progress(TamagochiActionPhase.Executing,"Heading for shelter");}
            return 0;
        }
        bool lag=Flat(v.Adult.Pet.Actor.Position-v.Child.Pet.Actor.Position)>2.6f;
        int a=Walk(v.Adult,dt,lag && v.Time>1.4f),b=Walk(v.Child,dt);
        if(a<0 || b<0)return -1;
        return a>0 && b>0 && RainCover.Over(v.Adult.Pet.Actor.Position+Vector3.Up*.45f) &&
            RainCover.Over(v.Child.Pet.Actor.Position+Vector3.Up*.32f) ? 1 : 0;
    }

    internal void InterruptFruit(FruitTree item,GardenActivityClaims claims)
    {
        if(visits.FirstOrDefault(v=>v.Fruit==item) is {} v)
            End(v,claims,TamagochiActionOutcome.Interrupted,"Player took the fruit");
    }

    private void End(Visit v,GardenActivityClaims claims,TamagochiActionOutcome result,string reason,string? requester=null)
    {
        if(!visits.Remove(v))return;
        LastReason=reason;
        if(result!=TamagochiActionOutcome.Success)Cancelled++;
        v.Delivery?.End();
        if(v.Meal!=null)
        {
            v.Meal.ReleaseGrip();
            if(v.Delivery is {Live:true} && v.Fruit is {HeldInPaws:true} fruit)fruit.Release(Vector3.Zero);
        }
        claims.Release(v.FruitLease);
        if(v.ComfortGrip is {} grip)grip.Grip.Release(grip,null,resetPose:false);
        foreach(var p in new[]{v.Adult,v.Child})
        {
            p.Route.ClearRoute();
            if(Valid(p.Pet))ImportedTamagochi.ReleasePose(p.Pet.Art,v);
            if(Valid(p.Pet))ImportedTamagochi.MovePose(p.Pet.Art,p.Gait,false,false,false,false,false,false);
        }
        v.Session.FinishFor(requester,result,reason);
    }
}
