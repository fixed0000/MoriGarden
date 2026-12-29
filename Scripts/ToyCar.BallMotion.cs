using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Godot;

namespace Mori;

// Beach-ball physics. One motion owner at a time: the player's hands (Hold), a Tamagochi's paws
// (GrabBall/CarryBall) or the ball's own integration (AdvanceBall). The generic ThrowMotion
// item arc is never used for the ball: a player throw also becomes ball physics.
//   Free    - resting on the ground;
//   Held    - in the player's hands or a Tamagochi's paws, no integration;
//   Rolling - moving along the ground (kicks), floor contacts slide;
//   Tossed  - released into the air from paws or hands; floor impacts bounce until it settles.
public partial class ToyCar
{
    internal enum BallState { Free, Held, Rolling, Tossed }
    internal const float BallRadius=.115f;
    // Two paw contacts on the ball's sides: centre В± rightВ·r, turned `drop` down and `back` toward the holder.
    internal static (Vector3 Minus,Vector3 Plus) PawContacts(Vector3 centre,Vector3 right,Vector3 up,Vector3 forward,float drop,float back)
    {
        Vector3 Contact(float side)=>centre+(right*side-up*drop-forward*back).Normalized()*BallRadius;
        return (Contact(-1),Contact(1));
    }
    // Two-paw hold of the ball, found with TamagochiArmReview --prop-search (MORI_SEARCH=ball) against
    // the real body, head and feet surfaces and natural arm reach of all five test forms: centre
    // in body units in front of the Tamagochi, paws on the rear half of the ball's sides.
    internal static readonly Vector3 BallCarry=new(0,.13f,.22f), BallRaised=new(0,.17f,.24f);
    internal const float BallContactBack=2f, BallContactDrop=-.25f;
    // Picking up from / putting down on the ground (MORI_SEARCH=ballpick, 8% clearance margin):
    // the ball lies this far in front (body units). The ball reaches the middle of a Tamagochi's body,
    // so leaning the body forward would put the chin into it: only the head looks down.
    internal const float BallGroundReach=.235f, BallPickLean=0f;
    private Node3D? ballSpin;
    private Vector3 ballVelocity;
    private bool ballStarted, ballTossed;
    private CharacterBody3D? ballHolder;
    private CharacterBody3D? catcher;
    private Func<Vector3,bool>? catchWindow;
    internal bool BallManaged {get;set;}
    internal float BallSpeed=>new Vector2(ballVelocity.X,ballVelocity.Z).Length();
    internal Vector3 BallVelocity=>ballVelocity;
    internal Vector3 BallCentre=>GlobalPosition+Vector3.Up*BallRadius;
    internal CharacterBody3D? BallHolder=>ballHolder;
    internal int BallContacts {get;private set;}
    internal int BallGrabs {get;private set;}
    internal int BallCatches {get;private set;}
    internal int BallBounces {get;private set;}
    internal int BallReleases {get;private set;}
    internal bool BallOnGround {get;private set;}=true;
    internal BallState State=>held || ballHolder!=null ? BallState.Held : ballTossed ? BallState.Tossed :
        BallSpeed>.02f || !BallOnGround ? BallState.Rolling : BallState.Free;
    // Which single integrator moves the item this frame (diagnostics and checks).
    internal string MotionOwner=>held ? "player" : ballHolder!=null ? "paws" : inFlight ? "throw" : IsBeachBall ? "ball" : "none";
    internal void StopRolling(){ballVelocity=Vector3.Zero;ballTossed=false;}
    private void StartBallPlay()
    {
        if(ballStarted || playTamagochi==null)return;
        ballStarted=true;playTamagochi.EnjoyPlay(.5f,ItemName);playTamagochi.ObserveEvent(TamagochiStateEvent.PlayStarted,ItemName);
    }
    internal bool PushBall(CharacterBody3D actor,Vector3 direction,float speed)
    {
        var gap=Position-actor.Position;gap.Y=0;direction.Y=0;
        if(!IsBeachBall || held || inFlight || ballHolder!=null || ballTossed || Mathf.Abs(Position.Y-actor.Position.Y)>.18f || gap.Length()>.46f || gap.Length()<.20f || direction.LengthSquared()<.01f || gap.Normalized().Dot(direction.Normalized())<.15f)return false;
        StartBallPlay();
        ballVelocity=direction.Normalized()*Mathf.Clamp(speed,.45f,1.8f);BallContacts++;TamagochiSounds.Play(this,"ball");return true;
    }
    // Paw contacts for a holder facing along its own basis, assigned to the paw on each side.
    internal static (Vector3 Left,Vector3 Right) HoldContacts(CharacterBody3D holder,Node3D art,Vector3 centre)
    {
        var basis=holder.GlobalBasis.Orthonormalized();
        var (minus,plus)=PawContacts(centre,basis.X,Vector3.Up,basis.Z,BallContactDrop,BallContactBack);
        bool leftMinus=!TamagochiGrip.Shoulder(art,false,out var l,out _) || !TamagochiGrip.Shoulder(art,true,out var r,out _) || (l-r).Dot(basis.X)<0;
        return leftMinus ? (minus,plus) : (plus,minus);
    }
    // Hold point (ball centre) for this holder; `raised` is the top of the arm swing.
    internal static Vector3 HoldCentre(CharacterBody3D holder,Node3D art,bool raised)=>
        holder.GlobalPosition+holder.GlobalBasis.Orthonormalized()*((raised ? BallRaised : BallCarry)*BodySize(art));
    // Where the ball rests on the ground when this Tamagochi picks it up or puts it down.
    internal static Vector3 GroundCentre(CharacterBody3D holder,Node3D art,float floor,float further=0)
    {
        float stand=GroundStand(holder,art);if(float.IsNaN(stand))stand=BallGroundReach;
        var at=holder.GlobalPosition+holder.GlobalBasis.Orthonormalized().Z*((stand+further)*BodySize(art).Z);at.Y=floor+BallRadius;return at;
    }
    // The closest ground distance (body units, from the feet) at which this Tamagochi can take the
    // ball in both paws without the ball touching its real body or head surfaces (12% clearance: about 1.4 cm, covering the soft-body sway after a stop),
    // measured once on the Tamagochi's own meshes and cached until its size changes. NaN: this body
    // cannot hold the beach ball with two paws (the toss variant is then not chosen for it).
    private sealed class GroundFit {public Vector3 Size=-Vector3.One;public float Stand=float.NaN;}
    private static readonly ConditionalWeakTable<Node3D,GroundFit> groundFits=new();
    private static readonly Vector3[] SpherePoints=Enumerable.Range(0,240).Select(i=>
    {float y=1-2*(i+.5f)/240,r=Mathf.Sqrt(1-y*y),a=i*2.39996323f;return new Vector3(r*Mathf.Cos(a),y,r*Mathf.Sin(a))*BallRadius*1.12f;}).ToArray();
    internal static float GroundStand(CharacterBody3D holder,Node3D art)
    {
        // BodySize includes the soft-body squash of the moment: only growth (a few percent) re-measures.
        var size=BodySize(art);var fit=groundFits.GetValue(art,_=>new());
        if((fit.Size-size).Abs().MaxAxisIndex() is var axis && Mathf.Abs((fit.Size-size)[(int)axis])<.03f)return fit.Stand;
        fit.Size=size;fit.Stand=float.NaN;
        if(art is not ImportedTamagochi model){fit.Stand=BallGroundReach;return fit.Stand;}
        // Measured on the ordinary standing pose (its executor re-poses it within the same frame).
        ImportedTamagochi.MovePose(art,0,false,false,false,false,false,false);
        var solid=TamagochiBodyGeometry.Capture(model);var forward=holder.GlobalBasis.Orthonormalized().Z;forward.Y=0;forward=forward.Normalized();
        for(float d=.20f;d<=.34f;d+=.005f)
        {
            var centre=holder.GlobalPosition+forward*(d*size.Z);centre.Y=holder.GlobalPosition.Y+BallRadius;
            if(SpherePoints.Any(p=>solid.Inside(centre+p)))continue;
            if(PawsReach(holder,art,centre))fit.Stand=d;
            break;
        }
        return fit.Stand;
    }
    internal static bool PawsReach(CharacterBody3D holder,Node3D art,Vector3 centre)
    {var (l,r)=HoldContacts(holder,art,centre);return TamagochiGrip.Reachable(art,l,r);}
    internal bool CanGrabBall(CharacterBody3D holder,Node3D art)=>IsBeachBall && !held && !inFlight && ballHolder==null && PawsReach(holder,art,BallCentre);
    // Contact: both paws touch the ball where it is; from now on the paws own its motion.
    internal bool GrabBall(CharacterBody3D holder,Node3D art)
    {
        if(!CanGrabBall(holder,art))return false;
        ballHolder=holder;ballVelocity=Vector3.Zero;ballTossed=false;catcher=null;catchWindow=null;BallGrabs++;
        return true;
    }
    internal bool CarryBall(CharacterBody3D holder,Vector3 centre)
    {
        if(ballHolder!=holder || !centre.IsFinite())return false;
        Position=centre-Vector3.Up*BallRadius;BallOnGround=false;return true;
    }
    // The paws let go: motion starts here with the release velocity (a toss, a lob or a set-down).
    internal bool ReleaseBall(CharacterBody3D holder,Vector3 velocity,bool contact=true)
    {
        if(ballHolder!=holder || !velocity.IsFinite())return false;
        ballHolder=null;ballVelocity=velocity;ballTossed=velocity.Y>.25f;BallOnGround=false;BallReleases++;
        if(contact){StartBallPlay();BallContacts++;TamagochiSounds.Play(this,"ball");}
        return true;
    }
    // Interruption: the ball leaves the paws with no push and falls under its own physics.
    internal void DropBall(CharacterBody3D? holder=null)
    {
        if(ballHolder==null || holder!=null && ballHolder!=holder)return;
        ballHolder=null;ballVelocity=Vector3.Zero;ballTossed=false;BallOnGround=false;catcher=null;catchWindow=null;
    }
    // While the ball falls, the waiting Tamagochi's paws close on it at the first moment it is within
    // their reach (tested at every physics substep, so a fast ball is not skipped over).
    internal void AwaitCatch(CharacterBody3D? who,Func<Vector3,bool>? window){catcher=who;catchWindow=window;}
    internal bool AwaitingCatch=>catcher!=null && catchWindow!=null;
    internal bool AwaitingCatchBy(CharacterBody3D who)=>catcher==who;
    // Tamagochi bodies are not physics colliders for the ball (collision layer 0), so a ball session
    // lists its players here: a free ball moving into one of them bounces off a body cylinder
    // instead of passing through the Tamagochi.
    private readonly List<(CharacterBody3D Actor,Node3D Art)> ballBodies=new();
    internal void SetBallBodies(IEnumerable<(CharacterBody3D Actor,Node3D Art)> bodies){ballBodies.Clear();ballBodies.AddRange(bodies);}
    internal const float BodyBlockRadius=.10f,BodyBlockTop=.95f;
    private void BlockByBodies()
    {
        foreach(var (actor,art) in ballBodies)
        {
            if(!IsInstanceValid(actor) || !IsInstanceValid(art) || actor==ballHolder)continue;
            var size=BodySize(art);var centre=BallCentre;
            if(centre.Y-BallRadius>actor.GlobalPosition.Y+BodyBlockTop*size.Y)continue;
            var gap=centre-actor.GlobalPosition;gap.Y=0;
            // The head stands out further than the body: a ball that comes down past the paws keeps the distance at which
            // the paws hold it, clear of the face.
            float reach=Mathf.Max(BodyBlockRadius*size.Z+BallRadius,(BallRaised.Z-.002f)*size.Z);
            if(gap.LengthSquared()>=reach*reach)continue;
            var normal=gap.LengthSquared()>1e-6f ? gap.Normalized() : -new Vector3(ballVelocity.X,0,ballVelocity.Z).Normalized();
            // Only a ball moving into the body is turned back (a resting ball by the feet, waiting
            // to be picked up, is left where it lies).
            float into=-ballVelocity.Dot(normal);
            if(!normal.IsFinite() || into<.05f)continue;
            var pushed=actor.GlobalPosition+normal*reach;pushed.Y=centre.Y;
            MoveAndCollide(pushed-centre);
            ballVelocity+=normal*into*1.4f;ballVelocity.X*=.8f;ballVelocity.Z*=.8f;
        }
    }
    private void AdvanceBall(float dt)
    {
        if(ballHolder!=null)
        {
            if(!IsInstanceValid(ballHolder) || !ballHolder.IsInsideTree() || ballHolder.IsQueuedForDeletion())DropBall();
            else return;
        }
        for(float remaining=dt;remaining>.00001f;)
        {
            float step=Mathf.Min(.02f,remaining);remaining-=step;var before=Position;
            ballVelocity+=Vector3.Down*12*step;
            var hit=MoveAndCollide(ballVelocity*step);
            bool ground=false;
            if(hit!=null)
            {
                var normal=hit.GetNormal();ground=normal.Y>.65f;float impact=-ballVelocity.Dot(normal);
                if(ground && ballTossed && impact>.7f)
                {
                    // A dropped or tossed ball bounces: restitution on the normal, a little scrub along the ground.
                    var along=ballVelocity-normal*ballVelocity.Dot(normal);
                    ballVelocity=along*.82f+normal*impact*.52f;BallBounces++;TamagochiSounds.Play(this,"ball");
                }
                else if(ground)
                {
                    ballVelocity=ballVelocity.Slide(normal);ballTossed=false;
                    MoveAndCollide(hit.GetRemainder().Slide(normal));
                }
                else ballVelocity=ballVelocity.Bounce(normal)*.35f;
            }
            if(ballBodies.Count>0)BlockByBodies();
            BallOnGround=ground || hit==null && ballVelocity.Y<=0 && TestMove(GlobalTransform,Vector3.Down*.004f);
            float drag=BallOnGround ? 1.35f : 0;
            ballVelocity.X*=Mathf.Exp(-drag*step);ballVelocity.Z*=Mathf.Exp(-drag*step);
            var travel=Position-before;travel.Y=0;
            if(ballSpin!=null && travel.Length()>.00001f)ballSpin.Quaternion=(new Quaternion(Vector3.Up.Cross(travel.Normalized()),travel.Length()/BallRadius)*ballSpin.Quaternion).Normalized();
            if(ballTossed && ballVelocity.Y<0 && catcher!=null && catchWindow!=null && IsInstanceValid(catcher))
            {
                // Swept along this substep's own path (a fast pass moves several centimetres per
                // substep): the paws close at the first point of the path within their reach.
                var from=before+Vector3.Up*BallRadius;var to=BallCentre;
                for(int k=1;k<=8;k++)
                {
                    var at=from.Lerp(to,k/8f);
                    if(!catchWindow(at))continue;
                    Position=at-Vector3.Up*BallRadius;
                    ballHolder=catcher;ballVelocity=Vector3.Zero;ballTossed=false;BallGrabs++;BallCatches++;catcher=null;catchWindow=null;BallOnGround=false;
                    return;
                }
            }
        }
    }
}
