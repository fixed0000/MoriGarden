using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// A picture of the whole team. The Pets come running, look into the camera, and when it counts to zero everybody does
// what it is like: one leaps, one hides its cheeks behind its paws, one does not see what all this is about.
internal sealed class TeamPhoto : MeadowPlay
{
    internal enum Phase { None,Gather,Count,Hold }
    internal const float CountSeconds=3,PoseSeconds=1.7f,ShutterAt=.80f;
    internal const float Lens=42;
    internal Phase Now { get; private set; }
    internal bool Active=>Now!=Phase.None;
    internal float Time { get; private set; }
    internal Vector3 Eye { get; private set; }
    internal Vector3 Look { get; private set; }
    // True in the one step in which the picture is to be taken.
    internal bool Shutter { get; private set; }
    internal int Digit=>Now==Phase.Count ? Math.Max(1,Mathf.CeilToInt(CountSeconds-Time)) : 0;
    internal IReadOnlyList<string> InPicture { get; private set; }=Array.Empty<string>();
    private readonly List<Vector3> places=new();
    private readonly HashSet<ExpeditionCompanion> asked=new();
    private Vector3 hero;
    internal TeamPhoto(Node3D world,ExpeditionNavigation nav,IReadOnlyList<ExpeditionCompanion> team,DiscoverySystem finds,int seed):base(world,nav,team,finds,seed){room=10;}

    internal static TamagochiFindGesture PoseOf(string id,PetState pet)
    {
        var t=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);var temper=TamagochiFindReactions.Temper(pet);
        if(pet.Joy<18 || temper.Irritable>.55f)return TamagochiFindGesture.Shrug;
        if(temper.Timid>.45f)return TamagochiFindGesture.Wonder;
        if(t.Energetic>.25f)return TamagochiFindGesture.Leap;
        if(t.Kindness>.35f)return TamagochiFindGesture.Hug;
        return TamagochiCreativeSkills.Individual(id,"photo") switch{<.25f=>TamagochiFindGesture.Cheer,<.5f=>TamagochiFindGesture.Wave,<.75f=>TamagochiFindGesture.Twirl,_=>TamagochiFindGesture.Smile};
    }
    // towards = where the player's view is now: the camera only comes down in front of the hero.
    internal bool Begin(Vector3 player,Vector3 towards)
    {
        if(Active)return false;
        var way=new Vector3(towards.X-player.X,0,towards.Z-player.Z);way=way.LengthSquared()<.01f ? Vector3.Back : way.Normalized();
        for(int i=0;i<12;i++)
        {
            var front=way.Rotated(Vector3.Up,(i+1)/2*(i%2==0 ? 1 : -1)*Mathf.Pi/6);var side=new Vector3(front.Z,0,-front.X);
            var eye=player+front*3.5f;eye.Y=Mathf.Max(player.Y+1.02f,nav.Height(eye.X,eye.Z)+.40f);
            if(eye.Y>player.Y+1.7f || Blocked(player+Vector3.Up*.9f,eye))continue;
            var spots=new[]{player+front*.62f-side*.42f,player+side*.82f+front*.22f,player-side*1.02f+front*.05f}.Select(p=>new Vector3(p.X,nav.Height(p.X,p.Z),p.Z)).Where(p=>nav.Safe(p)).ToArray();
            if(spots.Length<Math.Min(3,team.Count) && i<11)continue;
            hero=player;Eye=eye;Look=player+Vector3.Up*.64f+front*.1f;places.Clear();places.AddRange(spots);asked.Clear();InPicture=Array.Empty<string>();Now=Phase.Gather;Time=0;return true;
        }
        return false;
    }
    private bool Blocked(Vector3 from,Vector3 to)
    {
        var ray=PhysicsRayQueryParameters3D.Create(from,to,1);return world.GetWorld3D().DirectSpaceState.IntersectRay(ray).Count>0;
    }
    internal override void End(){base.End();Now=Phase.None;Time=0;Shutter=false;}
    internal void Cancel(){foreach(var runner in runners.ToArray())Abandon(runner,"No picture after all");runners.Clear();Now=Phase.None;Shutter=false;}
    internal void Step(float dt,Vector3 player)
    {
        Shutter=false;if(!Active)return;
        centre=hero;Time+=dt;
        if(ExpeditionCompanion.Flat(player,hero)>1){Cancel();return;}
        if(Now==Phase.Gather)
        {
            foreach(var pet in team)
                if(places.Count>0 && !asked.Contains(pet) && !pet.Held && !pet.InFlight && !pet.Crossing && pet.ReadyForDiscovery && pet.Pet.State.CanAct && !pet.Sleeping && !finds.HasSession(pet) && ExpeditionCompanion.Flat(pet.Body.Position,hero)<12)
                {
                    var spot=places.OrderBy(p=>ExpeditionCompanion.Flat(p,pet.Body.Position)).First();places.Remove(spot);asked.Add(pet);
                    var runner=Begin(pet,"posing for a photo","Pose","photo","The player takes a picture","Wants to be in the picture");runner.Spot=spot;runner.Stage=Stage.Run;pet.UpdateGoal(spot);
                }
            bool ready=runners.Count>0 && runners.All(r=>r.Stage!=Stage.Run) && (runners.Count==team.Count || Time>2.5f);
            if(ready || Time>7){Now=Phase.Count;Time=0;}
        }
        foreach(var runner in runners.ToArray())Play(runner,dt);
        runners.RemoveAll(r=>r.Dropped);
        if(Now==Phase.Count && Time>=CountSeconds)
        {
            Now=Phase.Hold;Time=0;Shutter=true;
            InPicture=team.Where(p=>ExpeditionCompanion.Flat(p.Body.Position,hero)<2.2f).Select(p=>p.Pet.State.Name).ToArray();
        }
        else if(Now==Phase.Hold && Time>1.1f && runners.Count==0)Now=Phase.None;
    }
    private void Play(Runner runner,float dt)
    {
        var pet=runner.Pet;if(runner.Dropped || Broken(runner,14,"No picture after all"))return;
        runner.Time+=dt;pet.HoldSocial(6);
        switch(runner.Stage)
        {
            case Stage.Run:
                if(ExpeditionCompanion.Flat(pet.Body.Position,runner.Spot)<.48f || runner.Time>6)Enter(runner,Stage.Watch);
                break;
            case Stage.Watch:
                pet.Face(Eye,dt*2);Show(runner,TamagochiFindGesture.Spot,runner.Time%2.4f,2.4f,dt);
                if(Now==Phase.Count && Time>=CountSeconds-ShutterAt)Enter(runner,Stage.Dance);
                break;
            case Stage.Dance:
            {
                pet.Face(Eye,dt*2);Show(runner,PoseOf(pet.Pet.Id,pet.Pet.State),runner.Time,PoseSeconds,dt);
                if(runner.Time<PoseSeconds)break;
                var state=pet.Pet.State;finds.Mark(pet,"photo");state.EnjoyPlay(4,"photo",EventId("photo",pet));state.History.Record(TamagochiMemoryKind.Pleasant,"team-photo",nav.Area,"Was in a picture with the whole team.",.5f,.4f);
                Finish(runner,"Was in the picture",1);break;
            }
        }
    }
}
