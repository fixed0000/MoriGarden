using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// "Look what I have found!" A Pet notices something small in the grass, picks it up, carries it to the player in both paws
// and holds it out. Nobody has to take it: after a while the Pet keeps it. A sly one pulls it back once, just for fun.
internal sealed partial class MeadowGifts : MeadowPlay
{
    internal sealed partial class Item : Node3D
    { internal Keepsake Thing { get; init; }=null!;internal Runner Giver { get; init; }=null!; }
    internal const float Reach=1.75f;
    private const float Patience=45;
    private float wait;
    // The player does not care for presents just now: they come less often.
    private int ignored;
    private Item? item;
    private Keepsake? thing;
    private bool teased;
    internal bool? JokeForCheck { get; set; }
    private readonly TamagochiGripHolder grip;
    internal float Short { get; private set; }
    private float carried;
    private Vector3 player;
    internal int Found { get; private set; }
    internal int Given { get; private set; }
    internal int Kept { get; private set; }
    internal int Teases { get; private set; }
    // The thing that can be taken now.
    internal Item? Offered=>item!=null && runners.Count>0 && runners[0] is {Dropped:false,Stage:Stage.Offer} ? item : null;
    internal Runner? Giver=>runners.FirstOrDefault(r=>!r.Dropped);
    internal MeadowGifts(Node3D world,ExpeditionNavigation nav,IReadOnlyList<ExpeditionCompanion> team,DiscoverySystem finds,int seed):base(world,nav,team,finds,seed){room=9;wait=45+45*(float)random.NextDouble();grip=new(this);}

    internal static KeepsakePlace PlaceAt(Vector2 at)
    {
        if(WindfallMeadow.PondDistance(at)<4.5f || WindfallMeadow.WaterDistance(at)<5)return KeepsakePlace.Water;
        if(WindfallMeadow.ForestCover(at)>.45f)return KeepsakePlace.Forest;
        return WindfallMeadow.RouteDistance(at)<2.6f ? KeepsakePlace.Trail : KeepsakePlace.Meadow;
    }
    // Pets that like to make a joke of it: cheerful and not very kind just now, never a timid one.
    internal static float Sly(string id,PetState pet)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);
        return Math.Clamp(.18f+.5f*(TamagochiCreativeSkills.Individual(id,"taste/teasing")-.5f)+.22f*t.Carefree-.25f*t.Kindness-.5f*TamagochiFindReactions.Temper(pet).Timid,0,1);
    }
    internal void Step(float dt,Vector3 at,bool quiet)
    {
        if(nav.Area!=WorldCatalog.Meadow)return;
        player=at;centre=at;
        if(Enabled && quiet && runners.Count==0 && (wait-=dt)<=0 && !Begin())wait=6;
        foreach(var runner in runners.ToArray())Play(runner,dt);
        runners.RemoveAll(r=>r.Dropped);
    }
    internal bool Begin(ExpeditionCompanion? who=null,string? what=null)
    {
        if(runners.Count>0)return false;
        foreach(var pet in team.Where(p=>(who==null || p==who) && Free(p)).OrderBy(_=>random.Next()))
        {
            if(Place(pet) is not {} spot)continue;
            thing=what!=null ? ExpeditionKeepsakes.Find(what)! : ExpeditionKeepsakes.Choose(finds.Progress,PlaceAt(new(spot.X,spot.Z)),random);
            var runner=Begin(pet,"bringing you something","Gift","gift/"+thing.Id,"Something lies in the grass","Wants to bring you something");
            runner.Spot=spot;teased=false;carried=0;Idea(runner,"?");return true;
        }
        return false;
    }
    private Vector3? Place(ExpeditionCompanion pet)
    {
        var from=pet.Body.Position;float turn=(float)random.NextDouble()*Mathf.Tau;
        for(int i=0;i<14;i++)
        {
            var p=from+Vector3.Back.Rotated(Vector3.Up,turn+i*2.4f)*(2.2f+2.6f*(float)random.NextDouble());p.Y=nav.Height(p.X,p.Z);
            if(!nav.Safe(p) || ExpeditionCompanion.Flat(p,centre)>room || ExpeditionCompanion.Flat(p,player)<1.6f || MeadowDiscoveries.Reserved(new(p.X,p.Z),0))continue;
            var path=nav.Plan(pet.Body,p,null,out _);if(path.Length>0 && nav.CrossingOn(path)==null)return p;
        }
        return null;
    }
    private void Play(Runner runner,float dt)
    {
        var pet=runner.Pet;if(runner.Dropped || Broken(runner,room+8,"The player has gone on")){wait=90+60*Math.Min(ignored++,3);return;}
        runner.Time+=dt;pet.HoldSocial(6);float t=runner.Time;var body=pet.Body.Position;
        if(runner.Stage is Stage.Carry or Stage.Offer && (carried+=dt)>Patience){Kept++;Hide();Enter(runner,Stage.Watch);return;}
        switch(runner.Stage)
        {
            case Stage.Notice: // what glitters there?
                pet.Face(runner.Spot,dt*5);Show(runner,TamagochiFindGesture.Spot,t,1.1f,dt);if(t<1.1f)break;
                Idea(runner,null);Enter(runner,Stage.Run,false);pet.UpdateGoal(runner.Spot);break;
            case Stage.Run:
                if(ExpeditionCompanion.Flat(body,runner.Spot)<.5f){Enter(runner,Stage.Search);break;}
                if(t>12 || pet.NavigationFailure>4){wait=20;Abandon(runner,"Could not get there");}
                break;
            case Stage.Search: // both paws in the grass
                Show(runner,TamagochiFindGesture.Rummage,t,2.4f,dt);if(t<2.4f)break;
                Found++;Hold(runner);Idea(runner,"!",true);Enter(runner,Stage.Found);break;
            case Stage.Found: // up with it!
                Show(runner,TamagochiFindGesture.Present,t,1.5f,dt);if(item!=null)Lift(1);if(t<1.5f)break;
                Idea(runner,null);Enter(runner,Stage.Carry,false);pet.UpdateGoal(Before());break;
            case Stage.Carry:
                if(item!=null)Lift(0);
                if(ExpeditionCompanion.Flat(body,player)<1.35f){Enter(runner,Stage.Offer);runner.Look=0;break;}
                if((runner.Look-=dt)<=0){runner.Look=.5f;pet.UpdateGoal(Before());}
                break;
            case Stage.Offer: // holds it out and waits
                pet.Face(player,dt*6);Show(runner,TamagochiFindGesture.Present,Mathf.Min(t,.6f)+.0001f*t,99,dt);if(item!=null)Lift(1);
                if(t is >.4f and <.5f)Idea(runner,"!",true);
                if(ExpeditionCompanion.Flat(body,player)>2.3f){Idea(runner,null);Enter(runner,Stage.Carry,false);runner.Look=0;}
                break;
            case Stage.Tease: // not so fast!
                pet.Face(player,dt*6);Show(runner,TamagochiFindGesture.Leap,t,1.0f,dt);if(item!=null)Lift(-1);if(t<1.0f)break;
                Enter(runner,Stage.Offer);runner.Time=.6f;break;
            case Stage.Proud: // it was liked
            {
                var gesture=TamagochiFindReactions.Temper(pet.Pet.State).Timid>.5f ? TamagochiFindGesture.Smile : pet.Pet.State.Personality?.Kindness>60 ? TamagochiFindGesture.Nuzzle : TamagochiFindGesture.Cheer;
                pet.Face(player,dt*6);Show(runner,gesture,t,1.9f,dt);if(t<1.9f)break;
                ignored=0;wait=150+100*(float)random.NextDouble();Finish(runner,"Gave it to the player",1);break;
            }
            default: // nobody wanted it
                Show(runner,TamagochiFindGesture.Shrug,t,1.6f,dt);if(t<1.6f)break;
                wait=150+90*Math.Min(ignored++,3);Finish(runner,"Keeps it",1);break;
        }
    }
    private Vector3 Before()
    {
        var pet=runners[0].Pet.Body.Position;var way=pet-player;way.Y=0;var p=player+(way.LengthSquared()<.01f ? Vector3.Back : way.Normalized())*.85f;p.Y=nav.Height(p.X,p.Z);
        return nav.Safe(p) ? p : nav.Nearest(p);
    }
    private void Hold(Runner runner)
    {
        Hide();item=new Item { Name="GiftInPaws",Thing=thing!,Giver=runner };runner.Pet.Body.AddChild(item);
        if(DisplayServer.GetName()!="headless")MeadowFindArt.Attach(item,thing!.Model,thing.Id switch
        {
            // Flat things show their face.
            "feather"=>new(new Basis(Vector3.Back,.55f)*new Basis(Vector3.Right,.95f)*Basis.FromScale(Vector3.One*.9f),new(0,.012f,0)),
            "clover" or "leaf" or "heart" or "button" or "pebble"=>new(new Basis(Vector3.Right,.85f),new(0,.010f,0)),_=>Transform3D.Identity
        });
        Lift(1);
    }
    // 1 held out to be seen, 0 carried before the belly, -1 behind the back.
    private void Lift(float way)
    {
        var to=way>0 ? new Vector3(0,.182f,.182f) : way<0 ? new Vector3(0,.15f,-.17f) : new Vector3(0,.158f,.150f);
        item!.Position=item.Position==Vector3.Zero ? to : item.Position.Lerp(to,.25f);
        item.Rotation=new(way>0 ? .35f : .15f,0,0);
        // Really in both paws, except behind the back.
        var art=item.Giver.Pet.Art;if(way<0){grip.Release();return;}
        if(grip.Hold(art,item.Giver.Action) is not {} lease)return;
        var side=item.GlobalTransform.Basis.X.Normalized()*.034f;var left=item.GlobalPosition+side;var right=item.GlobalPosition-side;
        Short=TamagochiGrip.Shortfall(art,left,right);TamagochiGrip.TwoPaws(art,left,right,1,lease);
    }
    private void Hide(){grip.Release();if(item!=null && GodotObject.IsInstanceValid(item))item.QueueFree();item=null;}
    // E: null when it was pulled back, otherwise what the player holds now and whether it is the first of its kind.
    internal (Keepsake Thing,bool Fresh)? Take()
    {
        if(Offered is not {} given)return null;
        var runner=given.Giver;var pet=runner.Pet;var state=pet.Pet.State;
        if(!teased && (JokeForCheck ?? random.NextDouble()<Sly(pet.Pet.Id,state))){teased=true;Teases++;Idea(runner,"♪",true);Enter(runner,Stage.Tease);return null;}
        return Give(runner,given);
    }
    private (Keepsake Thing,bool Fresh) Give(Runner runner,Item given)
    {
        var pet=runner.Pet;var state=pet.Pet.State;var what=given.Thing;Given++;Hide();
        bool fresh=ExpeditionKeepsakes.Give(finds.Progress,pet.Pet.Id,what.Id);string e=EventId("gift",pet);
        state.Delight(5,"gift",e);state.History.Record(TamagochiMemoryKind.Pleasant,"gift",nav.Area,"Gave you "+what.Called+".",.6f,.45f);
        Idea(runner,"!",true);Enter(runner,Stage.Proud);return (what,fresh);
    }
    protected override void Dropped(Runner runner)=>Hide();
}
