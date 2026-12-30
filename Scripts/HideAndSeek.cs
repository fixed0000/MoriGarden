using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The player counts, the Pets hide behind trunks and rocks. A timid one runs far and sits still, a lively one cannot
// help looking out, a sly one creeps round the trunk. They giggle; and whoever is found gives the others away in the end.
internal sealed class HideAndSeek : MeadowPlay
{
    internal enum Phase { None,Count,Seek }
    internal const float CountSeconds=9,SeekSeconds=170,Near=2.3f;
    internal sealed class Hider
    {
        internal ExpeditionCompanion Pet { get; init; }=null!;
        internal Vector2 Cover;
        internal float Ring,Peek,Giggle,Note;
        internal bool Found,Out,Ready;
        internal int Creeps;
    }
    private readonly List<Hider> hiders=new();
    private float lastFind,told;
    internal Phase Now { get; private set; }
    internal bool Active=>Now!=Phase.None;
    internal float Time { get; private set; }
    internal int Digit=>Now==Phase.Count ? Math.Max(1,Mathf.CeilToInt(CountSeconds-Time)) : 0;
    internal float Left=>Math.Max(0,SeekSeconds-Time);
    internal IReadOnlyList<Hider> Hiders=>hiders;
    internal int Found=>hiders.Count(h=>h.Found);
    internal int Peeks { get; private set; }
    internal int Tips { get; private set; }
    internal string? Result { get; private set; }
    // What the player is told, in order.
    internal Queue<string> News { get; }=new();
    internal HideAndSeek(Node3D world,ExpeditionNavigation nav,IReadOnlyList<ExpeditionCompanion> team,DiscoverySystem finds,int seed):base(world,nav,team,finds,seed){room=12;}

    // 0 (sits like a mouse) .. 1 (cannot keep still for a moment)
    internal static float Restless(string id,PetState pet)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);
        return Math.Clamp(.42f+.34f*t.Energetic+.16f*t.Carefree+.20f*(TamagochiCreativeSkills.Individual(id,"hide/still")*2-1)-.45f*TamagochiFindReactions.Temper(pet).Timid,0,1);
    }
    internal static bool Sly(string id,PetState pet)=>TamagochiCreativeSkills.Individual(id,"hide/sly")+.3f*TamagochiPersonalityActivityWeights.Normalize(pet.Personality).Curious>.55f;

    internal static bool Possible(ExpeditionNavigation nav)=>nav.Area is WorldCatalog.Meadow or WorldCatalog.Cove;
    internal string? Begin(Vector3 player)
    {
        if(Active)return null;
        if(!Possible(nav))return "There is nowhere to hide here.";
        centre=player;Survey(player);hiders.Clear();News.Clear();Result=null;
        foreach(var pet in team)
        {
            if(pet.Held || pet.InFlight || pet.Crossing || pet.Sleeping || pet.Play!=null || !pet.ReadyForDiscovery || !pet.Pet.State.CanAct || pet.Pet.State.Energy<28 || TamagochiDecisionEngine.CriticalNeed(pet.Pet.State) || finds.HasSession(pet) || ExpeditionCompanion.Flat(pet.Body.Position,player)>12)continue;
            if(Place(pet,player) is not {} place)continue;
            var hider=new Hider { Pet=pet,Cover=place.Cover,Ring=place.Ring,Giggle=4+5*(float)random.NextDouble(),Peek=6+4*(float)random.NextDouble() };hiders.Add(hider);
            var runner=Begin(pet,"playing hide and seek","Hide","hide-and-seek","The player counts","Wants to be found last");runner.Stage=Stage.Hide;runner.Spot=place.Spot;pet.UpdateGoal(place.Spot);
        }
        if(hiders.Count==0)return "Nobody wants to hide right now.";
        Now=Phase.Count;Time=0;lastFind=told=0;Peeks=Tips=0;return null;
    }
    private static Vector2 Flat(Vector3 p)=>new(p.X,p.Z);
    private Godot.Collections.Array<Rid> Thin=>new(world.GetTree().GetNodesInGroup(CampRoof.Thin).OfType<CollisionObject3D>().Select(b=>b.GetRid()));
    private bool Hides(Vector3 eye,Vector3 at)
    {
        using var ray=PhysicsRayQueryParameters3D.Create(eye+Vector3.Up*1.15f,at+Vector3.Up*.30f,1);ray.Exclude=Thin;return world.GetWorld3D().DirectSpaceState.IntersectRay(ray).Count>0;
    }
    // Everything that stands on the meadow can hide a Pet: trunks and rocks are known, logs, walls and gates are felt for.
    private readonly List<(Vector2 At,float Radius,float Deep)> covers=new();
    private void Survey(Vector3 player)
    {
        covers.Clear();var from=Flat(player);var thin=Thin;var space=world.GetWorld3D().DirectSpaceState;
        if(nav.Area==WorldCatalog.Meadow)foreach(var (at,radius) in WindfallMeadow.Covers)if(at.DistanceTo(from) is >4.5f and <Farthest)covers.Add((at,radius,1.3f));
        for(int i=0;i<72;i++)
            for(int far=9;far<=25;far+=8)
            {
                var way=Vector2.Right.Rotated(i*Mathf.Tau/72);var p=from+way*far;
                using var ray=PhysicsRayQueryParameters3D.Create(player+Vector3.Up*1.15f,new(p.X,nav.Height(p.X,p.Y)+.35f,p.Y),1);ray.Exclude=thin;using var hit=space.IntersectRay(ray);
                if(hit.Count==0 || ((Vector3)hit["normal"]).Y>.6f)continue;
                var at=Flat((Vector3)hit["position"])+way*.3f;
                if(at.DistanceTo(from)>4.5f && covers.All(c=>c.At.DistanceTo(at)>1.2f+c.Radius))covers.Add((at,.05f,3.2f));
                break;
            }
    }
    private const float Farthest=25;
    internal int Covers=>covers.Count;
    // Behind a trunk or a rock, seen from the one who counts.
    private (Vector2 Cover,float Ring,Vector3 Spot)? Place(ExpeditionCompanion pet,Vector3 player)
    {
        string id=pet.Pet.Id;var state=pet.Pet.State;float restless=Restless(id,state),wish=Mathf.Lerp(14.5f,7.5f,restless);var from=Flat(player);int tried=0;
        foreach(var (at,radius,deep) in covers.Where(c=>hiders.All(h=>h.Cover.DistanceTo(c.At)>1.6f))
            .OrderBy(c=>Math.Abs(c.At.DistanceTo(from)-wish)+.35f*c.At.DistanceTo(Flat(pet.Body.Position))-(c.Radius>.3f ? 1.5f+1.5f*(1-restless) : 0)+4*(float)random.NextDouble()).ToArray())
        {
            if(tried>=12)break;
            var way=(at-from).Normalized();
            for(float ring=radius+.42f;ring<radius+deep;ring+=.22f)
            {
                var p=at+way*ring;var spot=new Vector3(p.X,nav.Height(p.X,p.Y),p.Y);
                if(!nav.Safe(spot))continue;
                if(!Hides(player,spot)){if(deep>2)continue;break;}
                tried++;var path=nav.Plan(pet.Body,spot,null,out _);if(path.Length==0 || nav.CrossingOn(path)!=null)break;
                float length=0;var last=pet.Body.Position;foreach(var point in path){length+=ExpeditionCompanion.Flat(last,point);last=point;}
                if(length>34)break;
                return (at,ring,spot);
            }
        }
        return null;
    }
    private Vector3? Around(Hider hider,Vector3 eye,float turn)
    {
        var p=hider.Cover+(hider.Cover-Flat(eye)).Normalized().Rotated(turn)*hider.Ring;var spot=new Vector3(p.X,nav.Height(p.X,p.Y),p.Y);return nav.Safe(spot) ? spot : null;
    }
    internal override void End(){base.End();Now=Phase.None;hiders.Clear();}
    internal void Cancel(string why="The game is over")
    {foreach(var runner in runners.ToArray())Abandon(runner,why);runners.Clear();Now=Phase.None;hiders.Clear();}
    internal void Step(float dt,Vector3 player)
    {
        if(!Active)return;
        Time+=dt;centre=player;
        if(Now==Phase.Count){if(Time>=CountSeconds){Now=Phase.Seek;Time=0;lastFind=0;}}
        else foreach(var hider in hiders)
        {
            if(hider.Found || hider.Out)continue;
            var at=hider.Pet.Body.Position;float far=ExpeditionCompanion.Flat(at,player);
            if(far<1.15f || far<Near && !Hides(player,at))Find(hider);
        }
        foreach(var runner in runners.ToArray())Play(runner,dt,player);
        runners.RemoveAll(r=>r.Dropped);
        // Somebody was taken out of the game (picked up, tired, frightened): that counts as found.
        foreach(var hider in hiders)if(!hider.Found && !hider.Out && runners.All(r=>r.Pet!=hider.Pet))hider.Found=true;
        if(Now!=Phase.Seek)return;
        if(hiders.All(h=>h.Found) && runners.Count==0)
        {
            string who=hiders.Count==1 ? hiders[0].Pet.Pet.State.Name+" is" : hiders.Count==2 ? "Both are" : "All three are";
            Result=$"{who} found in {(int)lastFind} seconds!";News.Enqueue(Result);Now=Phase.None;
        }
        else if(Time>=SeekSeconds)
        {
            foreach(var hider in hiders.Where(h=>!h.Found && !h.Out))
            {hider.Out=true;var runner=runners.First(r=>r.Pet==hider.Pet);Idea(runner,"♪",true);Enter(runner,Stage.Proud,false);}
            if(runners.Count==0){Result=string.Join(" and ",hiders.Where(h=>h.Out).Select(h=>h.Pet.Pet.State.Name))+" hid too well!";News.Enqueue(Result);Now=Phase.None;}
        }
        else if(Time-Math.Max(lastFind,told)>32 && hiders.Any(h=>h.Found) && hiders.FirstOrDefault(h=>!h.Found) is {} secret &&
            team.Where(p=>hiders.Any(h=>h.Pet==p && h.Found) && Free(p,15)).OrderBy(p=>ExpeditionCompanion.Flat(p.Body.Position,player)).FirstOrDefault() is {} friend)
        {
            told=Time;Tips++;var runner=Begin(friend,"giving a friend away","Tell","hide-and-seek","The player cannot find a friend","Knows where the friend is");runner.Stage=Stage.Tell;runner.Spot=secret.Pet.Body.Position;Idea(runner,"!",true);
        }
    }
    private void Find(Hider hider)
    {
        hider.Found=true;lastFind=Time;var runner=runners.First(r=>r.Pet==hider.Pet);Enter(runner,Stage.Found);Idea(runner,"!",true);if(hiders.Any(h=>!h.Found))News.Enqueue($"You found {hider.Pet.Pet.State.Name}!");
    }
    private void Play(Runner runner,float dt,Vector3 player)
    {
        var pet=runner.Pet;if(runner.Dropped || Broken(runner,70,"Out of the game"))return;
        runner.Time+=dt;pet.HoldSocial(6);float t=runner.Time;var state=pet.Pet.State;string id=pet.Pet.Id;
        switch(runner.Stage)
        {
            case Stage.Hide:
                if(ExpeditionCompanion.Flat(pet.Body.Position,runner.Spot)<.48f || t>20 || pet.NavigationFailure>5){hiders.First(h=>h.Pet==pet).Ready=true;Enter(runner,Stage.Hidden);}
                break;
            case Stage.Hidden:
            {
                var hider=hiders.First(h=>h.Pet==pet);float far=ExpeditionCompanion.Flat(pet.Body.Position,player),restless=Restless(id,state);
                pet.Face(player,dt*1.6f);
                // Covers its eyes: whom it does not see cannot see it either. Only the timid believe that.
                if(TamagochiFindReactions.Temper(state).Timid>.4f)Show(runner,TamagochiFindGesture.Cower,1.1f,2.4f,0);
                else ImportedTamagochi.Express(pet.Art,runner,far<6 ? TamagochiExpression.Happy : TamagochiExpression.Curious,.3f,action:runner.Action);
                hider.Giggle-=dt*(Now==Phase.Seek ? far<6 ? 2.2f : 1 : 0);
                if(hider.Giggle<=0){hider.Giggle=Mathf.Lerp(13,6,restless)*(.8f+.5f*(float)random.NextDouble());TamagochiSounds.Play(pet.Art,far<6 ? "coo" : "voice");if(far<11){hider.Note=1.3f;Idea(runner,"♪",true);}}
                // A giggle can be seen too: a note over the hiding place.
                if(hider.Note>0 && (hider.Note-=dt)<=0)Idea(runner,null);
                if(Now!=Phase.Seek)break;
                hider.Peek-=dt;
                if(far<8 && far>2.6f && hider.Creeps<3 && Sly(id,state) && !Hides(player,pet.Body.Position) && Around(hider,player,0) is {} back && ExpeditionCompanion.Flat(back,pet.Body.Position)>.6f)
                {hider.Creeps++;runner.Spot=back;Enter(runner,Stage.Creep,false);pet.UpdateGoal(back);}
                else if(hider.Peek<=0 && far>4.5f)
                {
                    hider.Peek=Mathf.Lerp(24,6.5f,restless)*(.8f+.4f*(float)random.NextDouble());float side=random.Next(2)==0 ? 1 : -1;
                    if(Around(hider,player,side*Mathf.Clamp(1.0f/hider.Ring,.5f,1.25f)) is {} out1 && ExpeditionCompanion.Flat(out1,pet.Body.Position)>.6f){Peeks++;runner.Spot=out1;Enter(runner,Stage.PeekOut,false);pet.UpdateGoal(out1);}
                }
                break;
            }
            case Stage.PeekOut: // one step to the side, a look, and quickly back
                if(runner.Turn==0){if(ExpeditionCompanion.Flat(pet.Body.Position,runner.Spot)<.48f || t>2.2f){runner.Turn=1;runner.Time=0;pet.UpdateGoal(pet.Body.Position);}break;}
                pet.Face(player,dt*2.4f);Show(runner,TamagochiFindGesture.Spot,t,1.7f,dt);
                if(t<1.7f)break;
                runner.Turn=0;runner.Spot=Around(hiders.First(h=>h.Pet==pet),player,0) ?? runner.Spot;Enter(runner,Stage.Creep,false);pet.UpdateGoal(runner.Spot);break;
            case Stage.Creep:
                if(ExpeditionCompanion.Flat(pet.Body.Position,runner.Spot)<.48f || t>4)Enter(runner,Stage.Hidden);
                break;
            case Stage.Found:
                pet.Face(player,dt*2.6f);
                if(t<1.0f)Show(runner,TamagochiFindGesture.Leap,t,1.0f,dt);else Show(runner,TeamPhoto.PoseOf(id,state) is TamagochiFindGesture.Leap ? TamagochiFindGesture.Cheer : TeamPhoto.PoseOf(id,state),t-1.0f,1.7f,dt);
                if(t<2.7f)break;
                Idea(runner,null);Remember(pet,"hide-and-seek","Played hide and seek with the player.",.6f);Finish(runner,"Was found",1);break;
            case Stage.Proud: // nobody found it: it comes out by itself and enjoys that
                if(runner.Turn==0){pet.UpdateGoal(player);if(ExpeditionCompanion.Flat(pet.Body.Position,player)<1.7f || t>14){runner.Turn=1;Enter(runner,Stage.Proud);}break;}
                pet.Face(player,dt*2);Show(runner,t<1.6f ? TamagochiFindGesture.Cheer : TamagochiFindGesture.Twirl,t<1.6f ? t : t-1.6f,1.6f,dt);if(t<3.2f)break;
                Idea(runner,null);Remember(pet,"hid-too-well","Hid so well that nobody found it.",.85f);Finish(runner,"Nobody found it",1);break;
            case Stage.Tell:
                pet.Face(runner.Spot,dt*2.4f);if(t<.7f)break;
                Show(runner,TamagochiFindGesture.CallInside,t-.7f,2.6f,dt);if(t<3.3f)break;Idea(runner,null);Finish(runner,"Gave a friend away",1);break;
        }
    }
    private void Remember(ExpeditionCompanion pet,string what,string text,float joy)
    {
        finds.Mark(pet,what=="hide-and-seek" ? "seek" : "well-hidden");var state=pet.Pet.State;state.EnjoyPlay(8,what,EventId(what,pet));state.History.Record(TamagochiMemoryKind.Pleasant,what,nav.Area,text,joy,.5f);
    }
}
