using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// Jumping in puddles. A Pet that likes the wet runs to one and jumps with both feet, a friend comes along; whoever stands
// too close gets splashed, by a Pet or by the running player, and is delighted or not at all.
internal sealed class MeadowPuddlePlay : MeadowPlay
{
    private const float HopSeconds=.86f,Landing=.80f*HopSeconds,Arrive=.48f;
    private readonly Dictionary<string,float> readyAt=new(StringComparer.Ordinal),splashedAt=new(StringComparer.Ordinal);
    private readonly HashSet<string> told=new(StringComparer.Ordinal);
    private float clock,tick;
    private int shower=-1;
    internal int Jumps { get; private set; }
    internal int Visits { get; private set; }
    internal int Soaked { get; private set; }
    internal MeadowPuddlePlay(Node3D world,ExpeditionNavigation nav,IReadOnlyList<ExpeditionCompanion> team,DiscoverySystem finds,int seed):base(world,nav,team,finds,seed){}

    // 0 = never by itself.
    internal static float Wish(string id,PetState pet)=>MeadowRain.Liking(id,pet)<-.25f ? 0 : Math.Clamp(.35f+.55f*MeadowRain.Liking(id,pet)+.45f*(MeadowChase.Playful(pet)-.34f),0,1);
    internal void Step(float dt,Vector3 middle,bool waiting,bool calm)
    {
        centre=middle;room=waiting ? 5 : 7.5f;clock+=dt;
        if(!Enabled || nav.Area!=WorldCatalog.Meadow)return;
        if(shower!=MeadowWeather.Showers)
        {
            shower=MeadowWeather.Showers;told.Clear();
            foreach(var pet in team)readyAt[pet.Pet.Id]=clock+16+14*(float)random.NextDouble();
        }
        if((tick-=dt)<=0)
        {
            tick=.5f;
            if(calm && MeadowWeather.Wet>.45f && runners.Count(r=>r.Stage is not Stage.Dry)<3)
                foreach(var pet in team)
                {
                    string id=pet.Pet.Id;if(runners.Any(r=>r.Pet==pet) || clock<readyAt.GetValueOrDefault(id) || !Free(pet))continue;
                    var friend=runners.FirstOrDefault(r=>r.Stage==Stage.Leap);float wish=Wish(id,pet.Pet.State);
                    if(random.NextDouble()<wish*(friend!=null ? .40f : .16f) && Hollow(pet,friend) is {} spot){Join(pet,spot);break;}
                }
        }
        foreach(var runner in runners.ToArray())Play(runner,dt);
        runners.RemoveAll(r=>r.Dropped);
    }
    internal bool Send(ExpeditionCompanion pet){if(!Free(pet) || Hollow(pet,null) is not {} spot)return false;Join(pet,spot);return true;}
    private void Join(ExpeditionCompanion pet,Vector3 spot)
    {
        var runner=Begin(pet,"jumping in a puddle","Jump","puddle","A puddle lies on the trail","Wants to jump into it");
        runner.Stage=Stage.Notice;runner.Spot=spot;runner.Turn=3+random.Next(4);Visits++;
    }
    // A place in a big enough puddle nearby: the friend's one first, not on the same spot.
    private Vector3? Hollow(ExpeditionCompanion pet,Runner? friend)
    {
        var from=new Vector2(pet.Body.Position.X,pet.Body.Position.Z);var middle=new Vector2(centre.X,centre.Z);
        var near=MeadowPuddles.Places.Where(p=>MeadowPuddles.Size(p)>.30f && p.At.DistanceTo(middle)<room && p.At.DistanceTo(from)<7).OrderBy(p=>(friend!=null ? p.At.DistanceTo(new(friend.Spot.X,friend.Spot.Z))*3 : 0)+p.At.DistanceTo(from)).Take(3);
        foreach(var puddle in near)
            for(int i=0;i<6;i++)
            {
                // It stops Arrive before its goal, so the goal lies that much behind the place it is to stand on.
                var way=(puddle.At-from).Normalized().Rotated((i+1)/2*(i%2==0 ? 1 : -1)*.6f);var stand=puddle.At-way*MeadowPuddles.Size(puddle)*.35f;var at=stand+way*(Arrive-.04f);var p=new Vector3(at.X,nav.Height(at.X,at.Y),at.Y);
                if(!nav.Safe(p) || team.Any(m=>m!=pet && stand.DistanceTo(new(m.Body.Position.X,m.Body.Position.Z))<.5f) || runners.Any(r=>r.Pet!=pet && r.Stage!=Stage.Dry && ExpeditionCompanion.Flat(r.Spot,p)<.25f))continue;
                if(ExpeditionCompanion.Flat(pet.Body.Position,p)<Arrive || nav.Plan(pet.Body,p,null,out _).Length>0)return p;
            }
        return null;
    }
    // Everybody near a big splash gets wet.
    internal void Splashed(Vector3 at,ExpeditionCompanion? by,float reach=1.05f)
    {
        if(!Enabled)return;
        foreach(var pet in team)
        {
            string id=pet.Pet.Id;if(pet==by || ExpeditionCompanion.Flat(pet.Body.Position,at)>reach || runners.Any(r=>r.Pet==pet) || clock<splashedAt.GetValueOrDefault(id) || !Free(pet,5))continue;
            splashedAt[id]=clock+12;Soaked++;bool glad=MeadowRain.Liking(id,pet.Pet.State)>=0;
            var runner=Begin(pet,glad ? "laughing" : "shaking off water",glad ? "Laugh" : "Shake off","puddle","It was splashed",glad ? "Likes to be splashed" : "Does not like to get wet");
            runner.Stage=Stage.Dry;runner.Turn=glad ? 1 : -1;runner.Spot=at;
        }
    }
    private void Play(Runner runner,float dt)
    {
        var pet=runner.Pet;var state=pet.Pet.State;string id=pet.Pet.Id;
        if(runner.Dropped || Broken(runner,room+3.5f,"The player has gone on")){readyAt[id]=clock+8;return;}
        runner.Time+=dt;pet.HoldSocial(6);float t=runner.Time;
        switch(runner.Stage)
        {
            case Stage.Notice:
                pet.Face(runner.Spot,dt*2);Show(runner,TamagochiFindGesture.Spot,t,.9f,dt);
                if(t>=.9f){Enter(runner,Stage.Run,false);pet.UpdateGoal(runner.Spot);}
                break;
            case Stage.Run:
                if(ExpeditionCompanion.Flat(pet.Body.Position,runner.Spot)<Arrive)Enter(runner,Stage.Leap);
                else if(t>9 || pet.NavigationFailure>4){readyAt[id]=clock+12;Abandon(runner,"No way to the puddle");}
                break;
            case Stage.Leap:
            {
                Show(runner,TamagochiFindGesture.Leap,Mathf.Min(t,HopSeconds),HopSeconds,dt);
                if(t-dt<Landing && t>=Landing)
                {
                    Jumps++;MeadowPuddles.Splash(pet.Body.Position,.75f+.25f*(float)random.NextDouble());Splashed(pet.Body.Position,pet);
                    if(runner.Look++==0){Idea(runner,"♥",true);finds.Mark(pet,"puddle");}
                }
                if(t<HopSeconds)break;
                if(--runner.Turn>0){Enter(runner,Stage.Leap);break;}
                Idea(runner,null);string e=EventId("puddle",pet);state.EnjoyPlay(9,"puddle",e);
                if(told.Add(id)){state.History.Record(TamagochiMemoryKind.Pleasant,"puddle-jump",nav.Area,"Jumped in the puddles after the rain.",.65f,.45f);finds.Tell(state.Name+" · Jumped in a puddle!",TamagochiFindFeeling.Loves);}
                runner.Turn=0;Enter(runner,Stage.Dry);break;
            }
            case Stage.Dry:
            {
                // Its own shake at the end; laughter or annoyance when somebody else did it.
                pet.Face(runner.Turn==0 ? centre : runner.Spot,dt);
                if(runner.Turn<0){float k=t-.45f;if(k<0)Show(runner,TamagochiFindGesture.Recoil,t,.45f,dt);else Show(runner,TamagochiFindGesture.ShakeOff,k,1.3f,dt);if(t>.45f)ImportedTamagochi.Express(pet.Art,runner,TamagochiExpression.Annoyed,.3f,action:runner.Action);}
                else if(runner.Turn>0)Show(runner,TamagochiFindGesture.Cheer,t,1.6f,dt);
                else Show(runner,TamagochiFindGesture.ShakeOff,t,1.3f,dt);
                if(t<(runner.Turn<0 ? 1.75f : runner.Turn>0 ? 1.6f : 1.3f))break;
                if(runner.Turn>0)state.EnjoyPlay(3,"puddle",EventId("splashed",pet));
                if(runner.Turn==0)readyAt[id]=clock+24+26*(float)random.NextDouble();
                Finish(runner,runner.Turn==0 ? "Jumped in a puddle" : "It was splashed",1);break;
            }
        }
    }
}
