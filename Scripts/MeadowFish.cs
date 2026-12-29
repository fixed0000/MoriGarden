using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// Now and then a fish leaps out of the lake or the river near the player. A Pet on the bank looks where the rings are: one
// leaps like the fish, one waves to it, one wonders where it has gone.
internal sealed class MeadowFish : MeadowPlay
{
    internal static readonly string[] Kinds={"fish-silver","fish-gold"};
    internal const float Lasts=1.0f,High=1.0f;
    private readonly Dictionary<string,float> readyAt=new(StringComparer.Ordinal);
    private readonly HashSet<string> told=new(StringComparer.Ordinal);
    private Node3D? art;
    private float clock,next=9,time;
    private int again;
    private bool seen;
    internal bool Leaping=>time>0;
    internal Vector3 From { get; private set; }
    internal Vector3 To { get; private set; }
    internal Vector3 At { get; private set; }
    internal int Leaps { get; private set; }
    internal int Answers { get; private set; }
    internal MeadowFish(Node3D world,ExpeditionNavigation nav,IReadOnlyList<ExpeditionCompanion> team,DiscoverySystem finds,int seed):base(world,nav,team,finds,seed){room=9;}

    internal void Step(float dt,Vector3 middle,bool calm)
    {
        if(nav.Area!=WorldCatalog.Meadow)return;
        centre=middle;clock+=dt;
        if(Leaping)Fly(dt);
        else if(Enabled && (next-=dt)<=0)
        {
            // Sometimes the same one jumps once more, a little further on.
            var eye=world.GetViewport()?.GetCamera3D();
            if(Leap(middle,eye!=null ? -eye.GlobalBasis.Z : null)){again=again>0 ? 0 : random.NextDouble()<.35 ? 1 : 0;next=again>0 ? 1.1f : 14+22*(float)random.NextDouble();}else next=3;
        }
        if(Enabled && calm && seen && !Leaping)
        {
            seen=false;foreach(var pet in team)
            {
                string id=pet.Pet.Id;if(clock<readyAt.GetValueOrDefault(id) || ExpeditionCompanion.Flat(pet.Body.Position,To)>11 || !Free(pet,22))continue;
                readyAt[id]=clock+70+50*(float)random.NextDouble();var runner=Begin(pet,"looking at a fish","LookAt","fish","A fish has leapt","Something splashed");
                runner.Stage=Stage.LookUp;runner.Time=-.3f*(float)random.NextDouble();runner.Spot=To;runner.Turn=Answer(id,pet.Pet.State);
            }
        }
        foreach(var runner in runners.ToArray())Play(runner,dt);
        runners.RemoveAll(r=>r.Dropped);
    }
    // 0 leaps, 1 waves, 2 wonders.
    internal static int Answer(string id,PetState pet)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);float own=TamagochiCreativeSkills.Individual(id,"taste/fish")*2-1;
        return .4f*own+.7f*t.Energetic>.12f ? 0 : -.3f*own+.6f*t.Kindness>.05f ? 1 : 2;
    }
    // ---- The fish. ----
    private static bool Deep(Vector2 p)=>WindfallMeadow.Water.Depth(p)>.32f;
    private static float Level(Vector3 p)=>WindfallMeadow.Water.LevelAt(new(p.X,p.Z));
    internal bool Leap(Vector3 middle,Vector3? looking=null)
    {
        if(Leaping || nav.Area!=WorldCatalog.Meadow)return false;
        for(int i=0;i<26;i++)
        {
            // First where the player looks, then anywhere around.
            float turn=(float)random.NextDouble()*Mathf.Tau,reach=2.5f+6.5f*(float)random.NextDouble();
            var way=looking is {} look && i<16 && new Vector2(look.X,look.Z).LengthSquared()>.01f ? new Vector2(look.X,look.Z).Normalized().Rotated((turn-Mathf.Pi)*.25f) : Vector2.Right.Rotated(turn);
            var a=new Vector2(middle.X,middle.Z)+way*reach;var along=way.Rotated((random.Next(2)==0 ? 1 : -1)*(Mathf.Pi/2+.6f*((float)random.NextDouble()-.5f)))*(1.3f+.5f*(float)random.NextDouble()); // across the view
            if(!Deep(a) || !Deep(a+along) || !Deep(a+along*.5f) || Mathf.Abs(WindfallMeadow.Water.LevelAt(a)-WindfallMeadow.Water.LevelAt(a+along))>.08f)continue;
            Vector3 At3(Vector2 p)=>new(p.X,WindfallMeadow.Water.LevelAt(p),p.Y);
            From=At3(a);To=At3(a+along);At=From;time=1e-4f;Leaps++;seen=true;MeadowPuddles.Throw(From,From.Y,.35f);
            if(DisplayServer.GetName()!="headless")
            {
                art=new Node3D{Name="LeapingFish"};world.AddChild(art);MeadowFindArt.Attach(art,Kinds[random.Next(Kinds.Length)],Transform3D.Identity);art.Scale=Vector3.One*(1.6f+.5f*(float)random.NextDouble());Fly(0);
            }
            return true;
        }
        return false;
    }
    private static Vector3 Arc(Vector3 from,Vector3 to,float k)=>from.Lerp(to,k)+Vector3.Up*(High*4*k*(1-k)-.2f);
    private void Fly(float dt)
    {
        time+=dt;float k=time/Lasts;
        if(k>=1){MeadowPuddles.Throw(To,To.Y,.85f);time=0;At=To;if(GodotObject.IsInstanceValid(art))art!.QueueFree();art=null;return;}
        At=Arc(From,To,k);if(art==null)return;
        var way=(Arc(From,To,Mathf.Min(1,k+.02f))-Arc(From,To,k-.02f)).Normalized();var side=Vector3.Up.Cross(way).Normalized();float size=art.Scale.X;
        // The nose leads, and the whole body wriggles.
        var basis=new Basis(side,way.Cross(side).Normalized(),way).Orthonormalized();
        basis=basis*new Basis(Vector3.Up,.30f*Mathf.Sin(time*24))*new Basis(Vector3.Back,.5f*Mathf.Sin(k*Mathf.Pi));
        art.GlobalTransform=new(basis.Scaled(Vector3.One*size),At);
    }
    // ---- The Pets. ----
    private void Play(Runner runner,float dt)
    {
        var pet=runner.Pet;
        if(runner.Dropped || Broken(runner,room+4,"The player has gone on"))return;
        runner.Time+=dt;pet.HoldSocial(6);float t=runner.Time;if(t<0)return;pet.Face(runner.Spot,dt*3.6f);
        switch(runner.Stage)
        {
            case Stage.LookUp:
                Show(runner,TamagochiFindGesture.Watch,t,1.7f,dt);if(t is >.15f and <.25f)Idea(runner,"!",true);
                if(t<1.7f)break;
                Idea(runner,null);Enter(runner,runner.Turn switch{0=>Stage.Leap,1=>Stage.Tell,_=>Stage.Miss});break;
            case Stage.Leap:
                Show(runner,TamagochiFindGesture.Leap,t,1.0f,dt);if(t<1.0f)break;
                Remember(pet,"fish-leap","Leapt like a fish.",.6f,7,"Leaps like a fish",TamagochiFindFeeling.Loves);Finish(runner,"Leapt like a fish",1);break;
            case Stage.Tell:
                Show(runner,TamagochiFindGesture.Wave,t,2.0f,dt);if(t<2.0f)break;
                Remember(pet,"fish-wave","Waved to a fish.",.55f,5,"Hello, fish!",TamagochiFindFeeling.Likes);Finish(runner,"Waved to it",1);break;
            case Stage.Miss:
                Show(runner,TamagochiFindGesture.Puzzle,t,2.0f,dt);if(t<2.0f)break;
                Remember(pet,"fish-watch","Wondered where the fish had gone.",.35f,3,"Where has it gone?",TamagochiFindFeeling.Puzzled);Finish(runner,"Has not found it",1);break;
        }
    }
    private void Remember(ExpeditionCompanion pet,string source,string text,float valence,float fun,string says,TamagochiFindFeeling feeling)
    {
        Answers++;var state=pet.Pet.State;state.EnjoyPlay(fun,"fish",EventId(source,pet));state.History.Record(TamagochiMemoryKind.Pleasant,source,nav.Area,text,valence,.35f);
        if(told.Add(pet.Pet.Id+"/"+source))finds.Tell(state.Name+" · "+says,feeling);
    }
    internal override void End(){base.End();if(GodotObject.IsInstanceValid(art))art!.QueueFree();art=null;time=0;seen=false;}
}
