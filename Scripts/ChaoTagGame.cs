using System;
using System.Collections.Generic;
using Godot;
using Pet=Mori.ChaoIntroductions.Candidate;
using static Mori.ChaoTagPolicy;

namespace Mori;

internal sealed class ChaoTagGame
{
    private sealed class Player(Pet pet,ChaoMotion motion)
    {
        internal Pet Pet=pet;
        internal readonly ChaoMotion Motion=motion;
        internal readonly ChaoWander Route=new();
        internal Vector3 Goal;
        internal float Replan,Gait,Rest;
        internal void Reset(){Route.ClearRoute();Replan=Rest=0;}
    }
    private sealed class Pair(Player first,Player second,Action<Pet,Pet> complete)
    {
        internal readonly Player[] Players={first,second};
        internal readonly Action<Pet,Pet> Complete=complete;
        internal ChaoSharedAction? Session;
        internal float Age,Since=Grace;
        internal int Touches;
        internal bool Separated=true;
        internal Player Chaser=>Players[Touches%2];
        internal Player Runner=>Players[1-Touches%2];
        internal string Phase=>Age>Duration-.65f ? "Finishing" : Age<Greeting ? "Invitation" : Since<Contact ? "Touch" : Since<Grace ? "Head start" : "Chase";
        internal string Describe(Player p,string reason)=>$"{(p==Chaser ? "Chaser" : "Runner")} with {(p==Chaser ? Runner : Chaser).Pet.Id}, {Age:F1}s, touches {Touches}, {reason}";
    }
    private readonly List<Pair> games=new();
    private readonly Dictionary<string,(double Until,string Report)> last=new();
    private double now;
    internal bool Active=>games.Count>0;
    internal int Starts {get;private set;}
    internal int Completed {get;private set;}
    internal int Touches {get;private set;}
    internal bool Uses(CharacterBody3D actor)=>games.Exists(g=>g.Chaser.Pet.Actor==actor || g.Runner.Pet.Actor==actor);
    internal string Describe(string id)
    {
        foreach(var g in games)foreach(var p in g.Players)if(p.Pet.Id==id)return g.Describe(p,g.Phase);
        return last.TryGetValue(id,out var result) ? result.Report : "Inactive";
    }
    internal void Rebind(CharacterBody3D body,PetState state,Node3D art)
    {
        foreach(var g in games)foreach(var p in g.Players)
            if(p.Pet.Actor==body)p.Pet=p.Pet with{Pet=state,Art=art};
    }
    private static bool Valid(Pet c)=>GodotObject.IsInstanceValid(c.Actor) && c.Actor.IsInsideTree() && !c.Actor.IsQueuedForDeletion()
        && GodotObject.IsInstanceValid(c.Art) && c.Art.IsInsideTree() && !c.Art.IsQueuedForDeletion();
    internal bool Available(PetState root,Pet a,Pet b)
    {
        bool Free(Pet c)=>Valid(c) && !Uses(c.Actor) && Ready(c.Pet) && last.GetValueOrDefault(c.Id).Until<=root.GardenSeconds;
        return a.Id!=b.Id && Free(a) && Free(b) && a.Actor.Position.DistanceTo(b.Actor.Position) is >Touch and <=InviteRange
            && root.SocialLink(a.Id,b.Id,false) is {Met:true,Introduced:true} link && link.ScoreFrom(a.Id)>=0 && link.ScoreFrom(b.Id)>=0
            && ChaoCasualSocial.Visible(a.Actor,b.Actor) && ChaoCasualSocial.SafeSegment(a.Actor,b.Actor.Position,b.Actor);
    }
    internal bool Start(PetState root,Pet a,Pet b,ChaoMotion x,ChaoMotion y,Action<Pet,Pet> complete)
    {
        if(!Available(root,a,b))return false;
        now=root.GardenSeconds;
        var game=new Pair(new(a,x),new(b,y),complete);
        game.Session=ChaoSharedGarden.StartPair(a,b,"Tag",nameof(ChaoTagGame),
            (member,outcome,reason)=>End(game,reason,outcome,member.ChaoId));
        if(game.Session==null || !game.Session.Confirm(ChaoActionPhase.Executing,game.Phase))return false;
        games.Add(game);Starts++;return true;
    }
    internal void Cancel(){foreach(var g in games.ToArray())End(g,"Scene change",ChaoActionOutcome.Cancelled);}
    private void End(Pair g,string reason,ChaoActionOutcome outcome=ChaoActionOutcome.Interrupted,string? requester=null)
    {
        if(!games.Remove(g))return;
        foreach(var p in g.Players)
        {
            p.Reset();
            last[p.Pet.Id]=(now+Cooldown,g.Describe(p,reason));
            if(Valid(p.Pet))ImportedChao.MovePose(p.Pet.Art,p.Gait,false,false,false,false,false,false);
        }
        g.Session!.FinishFor(requester,outcome,reason);
    }
    internal void Advance(float dt,PetState root,Func<Pet,bool> ready)
    {
        if(dt<=0 || !Active)return;
        now=root.GardenSeconds;
        foreach(var g in games.ToArray())Step(g,dt,root,ready);
    }
    private void Step(Pair g,float dt,PetState root,Func<Pet,bool> ready)
    {
        foreach(var p in g.Players)
        {
            if(!Valid(p.Pet) || !ready(p.Pet)){End(g,"Unavailable "+p.Pet.Id);return;}
            if(p.Pet.Pet.Energy<30 || ChaoCompanionWalkPolicy.Critical(p.Pet.Pet)){End(g,"Needs rest or food");return;}
        }
        var chaser=g.Chaser;var runner=g.Runner;
        var a=chaser.Pet;var b=runner.Pet;
        float gap=a.Actor.Position.DistanceTo(b.Actor.Position);
        if(gap>MaxGap){End(g,"Out of reach",ChaoActionOutcome.ExecutionFailed);return;}
        g.Age+=dt;g.Since+=dt;
        bool done=g.Age>=Duration || a.Pet.Fun>=100 || b.Pet.Fun>=100;
        if(done)
        {
            var x=g.Players[0].Pet;var y=g.Players[1].Pet;
            if(ChaoSocial.SpentTimeTogether(root,ChaoSocialActivity.Tag,new[]{(x.Id,x.Pet),(y.Id,y.Pet)},"tag","garden","tag-"+g.Session!.Id))
            {
                Completed++;
                foreach(var p in g.Players)p.Pet.Pet.Mood.React(ChaoEmotion.Happy,.28f,2,"tag-finish",25);
                g.Complete(x,y);
            }
            End(g,g.Age>=Duration ? "Time up" : "Satisfied",ChaoActionOutcome.Success);return;
        }
        if(g.Age>Duration-.65f)g.Session!.Progress(ChaoActionPhase.Executing,g.Phase);
        if(g.Age<Greeting || g.Age>Duration-.65f)
        {
            ImportedChao.AttendPeer(a,b,g.Session,.25f,55);ImportedChao.AttendPeer(b,a,g.Session,.25f,55);
            float t=g.Age<Greeting ? g.Age/Greeting : (g.Age-Duration+.65f)/.65f;
            Stand(chaser,dt);Stand(runner,dt);
            ImportedChao.IdeaPose(a.Art,Mathf.Sin(Mathf.Pi*Mathf.Clamp(t*1.5f,0,1)));
            ImportedChao.ReceivePose(b.Art,Mathf.Sin(Mathf.Pi*Mathf.Clamp((t-.32f)*1.47f,0,1)));
            return;
        }
        if(gap>Touch+.12f)g.Separated=true;
        if(CanTouch(gap,g.Since,g.Separated) && ChaoCasualSocial.Visible(a.Actor,b.Actor))
        {
            g.Touches++;Touches++;g.Separated=false;g.Since=0;
            chaser.Reset();runner.Reset();
            if(a.Pet.Joy>35 && a.Pet.SocialSelection.RandomFor(a.Id).NextDouble()<Willingness(a.Pet))
            {
                a.Pet.Mood.React(ChaoEmotion.Happy,.32f,1.6f,"tag-touch",26);
                ChaoSounds.Play(a.Art,"voice");
            }
            chaser=g.Chaser;runner=g.Runner;
        }
        g.Session!.Progress(ChaoActionPhase.Executing,g.Phase);
        if(g.Since<Contact)
        {
            Stand(chaser,dt);Stand(runner,dt);
            ImportedChao.ReceivePose(runner.Pet.Art,Mathf.Sin(Mathf.Pi*g.Since/Contact));
            ImportedChao.AttendPeer(runner.Pet,chaser.Pet,g.Session,.2f,60);return;
        }
        foreach(var p in g.Players)p.Pet.Pet.Physiology.PlayTag(dt);
        if(g.Since<Grace)Stand(chaser,dt);
        else if(!Move(chaser,runner,true,dt)){End(g,"Pursuit blocked");return;}
        if(!Move(runner,chaser,false,dt))End(g,"No escape route");
    }
    private static void Stand(Player p,float dt)
    {
        p.Motion.Step(p.Pet.Actor,Vector3.Zero,p.Pet.Pet,false,false,dt,false,out _);
        ImportedChao.MovePose(p.Pet.Art,p.Gait,false,false,false,false,false,false);
    }
    private static bool Escape(Player p,Vector3 away,CharacterBody3D partner)
    {
        var body=p.Pet.Actor;
        away.Y=0;away=away.Normalized();
        float sign=p.Pet.Pet.SocialSelection.RandomFor(p.Pet.Id).Next(2)==0 ? 1 : -1;
        foreach(float length in new[]{EscapeDistance,EscapeDistance*.5f})
        foreach(float angle in new[]{.55f,-.55f,0,1.25f,-1.25f,1.95f,-1.95f})
        {
            var point=body.Position+away.Rotated(Vector3.Up,sign*angle)*length;
            var floor=ChaoGroundNavigation.CheckPoint(body,point,NavigationContext.Garden,body.Position.Y);
            if(!floor.Ok || !ChaoCasualSocial.SafeSegment(body,floor.Floor,partner))continue;
            p.Goal=floor.Floor;return true;
        }
        return false;
    }
    private static bool Move(Player p,Player other,bool chase,float dt)
    {
        var c=p.Pet;var body=c.Actor;var delta=other.Pet.Actor.Position-body.Position;
        p.Replan-=dt;p.Rest-=dt;
        if(!chase && (delta.Length()>PauseGap || p.Rest>0 && delta.Length()>1)){Stand(p,dt);return true;}
        if(p.Replan<=0 || body.Position.DistanceTo(p.Goal)<.3f)
        {
            if(chase)p.Goal=other.Pet.Actor.Position;
            else if(!Escape(p,-delta,other.Pet.Actor))return false;
            p.Replan=chase ? PursuitInterval : EscapeInterval;
            if(!chase && delta.Length()>PauseGap*.75f){p.Rest=Pause;Stand(p,dt);return true;}
        }
        var aim=p.Route.Next(body,p.Goal,.15f,.22f);
        var direction=aim-body.Position;direction.Y=0;
        direction=p.Route.Steer(body,direction,dt);
        if(!chase || delta.Length()>1.4f)direction=ChaoMotion.AvoidNeighbors(body,direction);
        bool moved=p.Motion.Step(body,direction,c.Pet,true,false,dt,false,out _);
        p.Gait+=dt*p.Motion.GroundSpeed*9;
        ImportedChao.MovePose(c.Art,p.Gait,moved,false,false,ChaoWalkingPace.Sprints(c.Pet.Run,c.Pet.RunAbility,p.Motion.GroundSpeed),false,false);
        return !GardenArt.IsPondWater(body.Position) && p.Route.Track(body,aim,true,dt,ChaoWalkingPace.Evaluate(c.Pet.Run,c.Pet.RunAbility,true),.22f)!=WanderStatus.Failed;
    }
}
