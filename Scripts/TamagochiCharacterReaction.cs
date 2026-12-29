using Godot;

namespace Mori;

// The person the player is comes close: somebody dear is greeted with a smile, a new face gets a curious look, and a Pet
// that is wary of them keeps its distance. Only a look and a step aside: it takes no action of its own away from the Pet.
internal sealed class TamagochiCharacterReaction
{
    internal const float Near=1.7f,Far=3.2f,Again=40,StepBack=1.7f,ShowSeconds=1.8f;
    private float wait,show;private bool close;private string who="";private TamagochiExpression face;private float strength;
    internal int Greeted {get;private set;}
    internal int Curious {get;private set;}
    internal int Avoided {get;private set;}
    internal CharacterAttitude? Last {get;private set;}
    internal static (TamagochiExpression Face,float Strength)? FaceFor(PetState state,string character)=>
        state.AttitudeTo(character) switch
        {
            CharacterAttitude.Devoted=>(TamagochiExpression.Happy,.75f),
            CharacterAttitude.Wary=>(TamagochiConflictPolicy.Temper(state).Timid>.3f ? TamagochiExpression.Afraid : TamagochiExpression.Annoyed,.5f),
            _=>state.NewFace(character) ? (TamagochiExpression.Curious,.7f) : null
        };
    internal void Step(in TamagochiAutonomyContext c,TamagochiAutonomyExecutor executor,Vector3 person,float dt,bool free)
    {
        string now=GameContext.ActiveCharacter;if(now!=who){who=now;close=false;wait=show=0;} // somebody else stands there now
        wait=Mathf.Max(0,wait-dt);
        var away=(c.Owner.Position-person) with{Y=0};float distance=away.Length();
        if(show>0)
        {
            show-=dt;if(!free){show=0;ImportedTamagochi.ClearExpression(c.Visual,this);return;}
            ImportedTamagochi.Express(c.Visual,this,face,.3f,strength);
        }
        if(distance>Far)close=false;
        if(distance>Near || close || !free)return;
        close=true;if(wait>0 || FaceFor(c.State,now) is not {} shown)return;
        wait=Again;show=ShowSeconds;(face,strength)=shown;Last=c.State.AttitudeTo(now);c.State.Acquaint(now,.5f);
        if(Last==CharacterAttitude.Wary)
        {
            Avoided++;var side=distance>.05f ? away/distance : Vector3.Back.Rotated(Vector3.Up,c.Owner.Rotation.Y);
            executor.StepAside(c,c.Owner.Position+side*StepBack);
        }
        else if(Last==CharacterAttitude.Devoted)Greeted++;
        else Curious++;
    }
}
