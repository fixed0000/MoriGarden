using Godot;

namespace Mori;

public partial class ToyCar
{
    private Node3D? ballSpin;
    private Vector3 ballVelocity;
    private bool ballStarted;
    internal bool BallManaged {get;set;}
    internal float BallSpeed=>new Vector2(ballVelocity.X,ballVelocity.Z).Length();
    internal int BallContacts {get;private set;}
    internal void StopRolling(){ballVelocity=Vector3.Zero;}
    internal bool PushBall(CharacterBody3D actor,Vector3 direction,float speed)
    {
        var gap=Position-actor.Position;gap.Y=0;direction.Y=0;
        if(!IsBeachBall || held || inFlight || Mathf.Abs(Position.Y-actor.Position.Y)>.18f || gap.Length()>.46f || gap.Length()<.20f || direction.LengthSquared()<.01f || gap.Normalized().Dot(direction.Normalized())<.15f)return false;
        if(!ballStarted && playChao!=null){ballStarted=true;playChao.Fun=Mathf.Min(100,playChao.Fun+.5f);playChao.ObserveEvent(ChaoStateEvent.PlayStarted,ItemName);}
        ballVelocity=direction.Normalized()*Mathf.Clamp(speed,.45f,1.8f);BallContacts++;ChaoSounds.Play(this,"ball");return true;
    }
    private void AdvanceBall(float dt)
    {
        for(float remaining=dt;remaining>.00001f;)
        {
            float step=Mathf.Min(.02f,remaining);remaining-=step;var before=Position;
            ballVelocity+=Vector3.Down*12*step;
            var hit=MoveAndCollide(ballVelocity*step);
            if(hit!=null)
            {
                var normal=hit.GetNormal();ballVelocity=normal.Y>.65f ? ballVelocity.Slide(normal) : ballVelocity.Bounce(normal)*.35f;
                if(normal.Y>.65f)MoveAndCollide(hit.GetRemainder().Slide(normal));
            }
            ballVelocity.X*=Mathf.Exp(-1.35f*step);ballVelocity.Z*=Mathf.Exp(-1.35f*step);
            var travel=Position-before;travel.Y=0;
            if(ballSpin!=null && travel.Length()>.00001f)ballSpin.Quaternion=(new Quaternion(Vector3.Up.Cross(travel.Normalized()),travel.Length()/.115f)*ballSpin.Quaternion).Normalized();
        }
    }
}
