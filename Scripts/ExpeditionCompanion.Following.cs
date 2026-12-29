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
