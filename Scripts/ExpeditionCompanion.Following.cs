using Godot;

namespace Mori;

internal sealed partial class ExpeditionCompanion
{
    internal ExpeditionFollowing Follow { get; }=new();
    internal const float CrySeconds=1.7f;
    private readonly object cryOwner=new();
    private float cry;
    internal bool Crying=>cry>0;
    // No way leads to the player: it stays on dry, firm ground, or goes to the nearest.
    internal void StayInSafety(ExpeditionNavigation nav)
    {
        Partner=null;
        if(nav.Safe(Body.Position)){SetIntent(ExpeditionIntent.Observe,Body.Position,6);return;}
        SetIntent(ExpeditionIntent.Explore,nav.Nearest(Body.Position),8);
    }
    internal void CryOut()
    {
        TamagochiSounds.Play(Art,"voice");cry=CrySeconds;Orb?.SetIdea(cryOwner,"!",false);
    }
    // Who can really fly does not run after the player: it takes off, glides towards them and comes down on dry, safe ground.
    internal const int WingsFrom=200;private const float WingsWorth=2.5f;
    private float wingRest;private bool winging;
    internal string LastWing="";
    internal int Flights { get; private set; }
    private bool FollowOnWings(float dt,ExpeditionNavigation nav,Vector3 player,PetState state,Vector3 aim)
    {
        if(winging)
        {
            Move(player-Body.Position,state,false,false,dt);phase+=motion.GroundSpeed*dt*9;
            ImportedTamagochi.MovePose(Art,phase,true,false,false,false,motion.Airborne,motion.GuidedFlight);
            if(!motion.Airborne){winging=false;wingRest=.35f;steering.ClearRoute("landed");}
            return true;
        }
        float far=Flat(Body.Position,player);
        if((wingRest-=dt)>0 || Intent!=ExpeditionIntent.Follow || AnsweringCall && far<5 || far<TamagochiPlayerCall.FollowRunDistance || motion.Airborne || Held || state.FlyAbility<WingsFrom || ExpeditionFollowing.Tired(state))return false;
        wingRest=.5f;LastWing="no landing";var flight=TamagochiMotion.TakeOff(state);
        foreach(var goal in new[]{player,aim})
        {
            var way=goal-Body.Position;way.Y=0;if(way.LengthSquared()<1)continue;way=way.Normalized();
            if(!TamagochiMotion.TryFlightLanding(Body,flight,way,1f/30,out var landing,at=>nav.Water.Depth(new(at.X,at.Z))>.015f && at.Y<nav.Water.LevelAt(new(at.X,at.Z))+.10f))continue;
            LastWing=$"{state.FlyAbility} land {landing} safe {nav.Safe(landing)} gain {far-Flat(landing,player):0.0} drop {Body.Position.Y-landing.Y:0.0}";if(!nav.Safe(landing) || Flat(landing,player)<1 || far-Flat(landing,player)<WingsWorth || Body.Position.Y-landing.Y>3)continue;
            if(!motion.LaunchFlight(Body,way,state))return false;
            winging=true;Flights++;return true;
        }
        return false;
    }
    // Standing, it waves to the player; on the way it only calls.
    private void StepCry(float dt,Vector3 player,bool standing)
    {
        if(cry<=0)return;
        cry-=dt;
        if(cry<=0){Orb?.SetIdea(cryOwner,null,false);ImportedTamagochi.EndFindPose(Art,cryOwner);return;}
        if(!standing || Intent!=ExpeditionIntent.Observe)return;
        Face(player,dt*3);ImportedTamagochi.FindPose(Art,cryOwner,TamagochiFindGesture.Wave,CrySeconds-cry,CrySeconds,Action);
    }
}
