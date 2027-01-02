using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// After the scene: the Pet runs and flies ahead from one resting place to the next, waits there, looks back and goes on
// when the hero comes close. Left behind, it turns back until it is seen again. No timer, nothing to lose.
internal sealed partial class FirstMeeting
{
    internal enum Mode { Go, Wait, Back }
    // One stretch: the places it passes, and between which of them (numbers of the places) it is in the air.
    internal sealed record Leg(StageWay Way,(float Up,float Down)[] Flights)
    {
        internal bool Flies(float s){float k=Way.Share(s);return Flights.Any(f=>k>f.Up && k<f.Down);}
        // How far it still is to the next take-off or landing.
        internal float ToEdge(float s,bool up)=>Flights.Select(f=>Way.Of(up ? f.Up : f.Down)-s).Where(d=>d>=0).DefaultIfEmpty(99).Min();
    }
    private static Leg On((float Up,float Down)[] flights,params (float X,float Y,float Z)[] places)=>new(new(places.Select(p=>new Vector3(p.X,p.Y,p.Z)).ToArray()),flights);
    internal static readonly Leg[] Legs=
    {
        // Round the hero, out through the door of the court and into the passage.
        On(new[]{(4f,9f)},(-32.08f,0,-51.98f),(-31.80f,0,-51.42f),(-30.95f,0,-51.05f),(-29.7f,0,-51.3f),(-28.5f,0,-51.75f),(-27.4f,.75f,-51.95f),(-25.8f,1.30f,-52),(-22.8f,1.55f,-52),(-20.2f,1.1f,-52),(-18.3f,0,-51.9f)),
        // Out of the passage and once round the great wheel, over the pool, down on the middle of the bridge.
        On(new[]{(2f,10.6f)},(-18.3f,0,-51.9f),(-15.6f,0,-52),(-12.9f,0,-52.1f),(-10.4f,1.7f,-53.4f),(-7.2f,3.1f,-57.4f),(-1.6f,4.1f,-60.3f),(4.4f,4.3f,-58.4f),(7.9f,3.9f,-53.2f),(8.4f,2.9f,-48.2f),(7.3f,1.5f,-44.9f),(6.0f,.55f,-43.6f),(5.0f,.27f,-43.4f)),
        // Over the old bridge on its own feet, once the hero steps on it.
        On(Array.Empty<(float,float)>(),(5.0f,.27f,-43.4f),(6.6f,.25f,-43.3f),(9.6f,.02f,-43.3f),(11.4f,0,-43.7f)),
        // A short cut over the corner of the pool, then down the hall to the gate.
        On(new[]{(0.3f,4f)},(11.4f,0,-43.7f),(10.2f,1.1f,-45.6f),(9.4f,1.7f,-48.3f),(10.8f,1.2f,-50.8f),(13.2f,0,-51.8f),(16,0,-52.2f),(18.6f,0,-52)),
        // Out into the light, over the broken steps.
        On(new[]{(1.5f,5f)},(18.6f,0,-52),(20.8f,0,-51.9f),(23.2f,.5f,-52),(26.5f,.75f,-52),(30,.35f,-52),(33.2f,-.75f,-52.1f),(34.6f,-.85f,-52.2f)),
        // A hop off the last step, then down to the shore.
        On(new[]{(.9f,2.95f)},(34.6f,-.85f,-52.2f),(35.35f,-.70f,-52.12f),(36.05f,-.30f,-52.03f),(36.85f,-1.1f,-52.1f),(39,-1.4f,-53.5f),(41.5f,-1.75f,-55.5f),(42.6f,-1.8f,-56.7f)),
        // Over the bay and back to the sand.
        On(new[]{(1f,6f)},(42.6f,-1.8f,-56.7f),(43.9f,-1.9f,-57.9f),(46.2f,-.5f,-59.6f),(49,.1f,-61.8f),(51.2f,-.1f,-64.4f),(51.8f,-.9f,-66.6f),(51.4f,-2,-68),(52.2f,-1.9f,-69)),
        On(new[]{(3f,5f)},(52.2f,-1.9f,-69),(53.6f,-1.75f,-70.2f),(55.2f,-1.55f,-71.6f),(56.6f,-1.4f,-72.8f),(58,-.45f,-73.8f),(59.6f,-1.05f,-74.7f),(61.4f,-.85f,-75.8f)),
        // The last stretch: it runs, takes off once more and sits down where the land opens.
        On(new[]{(2f,6f)},(61.4f,-.85f,-75.8f),(62.8f,-.7f,-76.7f),(64,-.55f,-77.5f),(65.4f,.5f,-78.4f),(67.2f,1.1f,-79.7f),(69,.7f,-81.2f),(70.3f,-.12f,-82.4f),(70.9f,-.1f,-82.9f))
    };
    // Where the hero stands when the game is loaded with the Pet waiting at that place, and where it looks.
    private static readonly (Vector3 At,Vector3 To)[] Stands=
    {
        (new(-24.6f,0,-52),new(-18,0,-52)),(new(-3.4f,0,-42.7f),new(5,.27f,-43.4f)),(new(5.5f,.28f,-43.4f),new(11.4f,0,-43.7f)),(new(12.5f,0,-51.1f),new(18.6f,0,-52)),(new(26,-.7f,-52),new(34,-.8f,-52.2f)),
        (new(36,-1,-52.3f),new(42.6f,-1.8f,-56.7f)),(new(47,-2.1f,-61),new(52,-2,-69)),(new(55.2f,-1.5f,-71.3f),new(61.4f,-.85f,-75.8f)),(new(64.6f,-.5f,-77.9f),new(70.9f,-.1f,-82.9f))
    };
    private const float Startled=4.8f,Lost=10.5f,Unseen=2.6f;
    private int leg;private float along,speed,waited,unseen,bank,sightTime;private bool seen=true;private Mode mode;private float heroPace=3.7f;private Vector3 aside;private Vector3? came;private Vector3 heroWas;
    internal Mode Doing=>mode;
    internal int At=>leg;
    internal float Along=>along;
    internal bool Flying { get; private set; }
    internal bool InSight=>seen;

    private void Follow(float dt)
    {
        var part=Legs[leg];float far=Body.Position.DistanceTo(host.Hero.Position);Sight(dt);
        heroPace=Mathf.Lerp(heroPace,Mathf.Clamp(host.Hero.Position.DistanceTo(heroWas)/Mathf.Max(dt,.001f),3.7f,6),1-Mathf.Exp(-3*dt));heroWas=host.Hero.Position;
        if(State.Phase==FirstMeetingPhase.Done){Idle(dt,far);return;}
        switch(mode)
        {
            case Mode.Go:
                // On the ground it does not run out of the hero's sight.
                if(!part.Flies(along) && far>Lost && along>.5f && part.ToEdge(along,false)>1.2f){mode=Mode.Wait;waited=0;break;}
                float want=part.Flies(along) ? Mathf.Clamp(8.6f-.22f*far,5.2f,7.8f) : Mathf.Clamp(7.0f-.30f*far,3.9f,6.2f);if(far<2.3f+(heroPace-3.7f))want+=2.2f;
                // It is the one who leads: it hurries when the hero would be at the next place before it.
                float left=part.Way.Length-along,heroLeft=host.Hero.Position.DistanceTo(part.Way.Point(part.Way.Length));want=Mathf.Max(want,Mathf.Min(part.Flies(along) ? 9.1f+(heroPace-3.7f)*.9f : 6.6f+(heroPace-3.7f)*.6f,left/Mathf.Max(.4f,heroLeft/heroPace-1.5f)));
                want=Mathf.Min(want,Mathf.Sqrt(Mathf.Max(.02f,2*7.5f*(part.Way.Length-along)))+.25f);
                speed=Mathf.MoveToward(speed,want,dt*(speed<want ? 15 : 16));Drive(dt,1);
                if(along>=part.Way.Length-.01f)
                {
                    mode=Mode.Wait;waited=0;speed=0;if(State.Perch!=leg){State.Perch=leg;host.Keep();}
                }
                break;
            case Mode.Back:
                speed=Mathf.MoveToward(speed,part.Flies(along) ? 6 : 4.4f,dt*9);Drive(dt,-1);
                if(along<=Least(leg)+.02f)
                {
                    if(leg>0 && !(seen && far<Lost)){leg--;along=Legs[leg].Way.Length;break;}
                    mode=Mode.Wait;waited=0;unseen=0;came=host.Hero.Position;
                }
                else if(seen && far<8.5f && !Legs[leg].Flies(along)){mode=Mode.Wait;waited=0;unseen=0;speed=0;came=host.Hero.Position;Call("voice");}
                break;
            default:
                waited+=dt;unseen=seen && far<20 ? 0 : unseen+dt;Idle(dt,far);
                bool end=along>=part.Way.Length-.02f;
                if(end && leg==Legs.Length-1){if(far<4.2f && waited>.8f)Arrive();break;}
                // It has come back for the hero: it stays until the hero moves.
                if(came is {} there){if(there.DistanceTo(host.Hero.Position)<.8f && far>.45f)break;came=null;}
                if(waited>.55f && far<(end ? Startled : 5.6f) || waited>.12f && far<2.1f+(heroPace-3.7f)*2.6f && !(heroPace<4.2f && far>2.1f) || end && Passed()){if(end){leg++;along=0;}mode=Mode.Go;speed=0;squash=-.16f;Call(leg%3==0 ? "yelp" : "voice");Flap();}
                else if(unseen>Unseen && far>6){mode=Mode.Back;speed=0;}
                break;
        }
    }
    // It never goes back into the court.
    private static float Least(int leg)=>leg==0 ? Legs[0].Way.Of(7.6f) : 0;
    // The hero has run past it, or has taken another way round.
    private bool Passed(){if(leg+1>=Legs.Length)return false;var ahead=Legs[leg+1].Way;var end=ahead.Point(ahead.Length);var hero=host.Hero.Position;return hero.DistanceTo(end)<Body.Position.DistanceTo(end)-1.5f && hero.DistanceTo(Body.Position)<12;}
    private void Arrive(){State.Phase=FirstMeetingPhase.Done;State.Perch=Legs.Length-1;waited=0;host.Keep();Call("cheer");host.Say("It waited for you.",4);}
    private void Sight(float dt)
    {
        if((sightTime-=dt)>0)return;sightTime=.15f;using var ray=PhysicsRayQueryParameters3D.Create(host.Hero.Position+Vector3.Up*1.2f,Body.Position+Vector3.Up*.35f,1);seen=Body.GetWorld3D().DirectSpaceState.IntersectRay(ray).Count==0;
    }

    // One step along the way: feet on the ground, wings in the air, and the push between both.
    private void Drive(float dt,int way)
    {
        var part=Legs[leg];along=Mathf.Clamp(along+way*speed*dt,way<0 ? Least(leg) : 0,part.Way.Length);bool flew=Flying;Flying=part.Flies(along);
        var at=part.Way.Point(along);var on=part.Way.Direction(along)*way;
        if(Flying && !flew){rise=Body.Position.Y-at.Y;squash=.20f;Call(leg==0 ? "yelp" : "voice");Flap();}
        else if(!Flying && flew){squash=-.20f;Tread(Body.Position,.9f);ground=Body.Position.Y;}
        else if(!Flying && way>0 && part.ToEdge(along,true) is >0 and <.55f and var near)squash=Mathf.Min(squash,-.17f*(1-near/.55f));
        if(!Flying){ground=Mathf.Lerp(ground,Floor(at),1-Mathf.Exp(-22*dt));at.Y=ground;}
        else{rise=Mathf.Lerp(rise,0,1-Mathf.Exp(-5*dt));at.Y+=rise+.05f*Mathf.Sin(age*3.1f)*Mathf.Min(1,part.ToEdge(along,false));}
        // Nobody runs through anybody: it swerves when the hero is beside it, as far as there is floor.
        var across=new Vector3(on.Z,0,-on.X).Normalized();var apart=at-host.Hero.Position;apart.Y=0;float clear=.95f-Mathf.Abs(apart.Dot(new Vector3(on.X,0,on.Z).Normalized())),swerve=0;
        if(stage==null && clear>0 && Mathf.Abs(at.Y-host.Hero.Position.Y)<1.5f){float beside=apart.Dot(across),to=beside>=0 ? 1 : -1;swerve=to*Mathf.Max(0,.85f-Mathf.Abs(beside));if(!Flying && Mathf.Abs(Floor(at+across*(swerve+to*.15f))-at.Y)>.16f)swerve=0;}
        aside=aside.MoveToward(across*swerve,dt*(swerve==0 ? 1.2f : 3.4f));at+=aside;
        float yaw=Mathf.Atan2(on.X,on.Z),turn=Mathf.AngleDifference(Body.Rotation.Y,yaw);float step=Mathf.Clamp(turn*(1-Mathf.Exp(-11*dt)),-9*dt,9*dt);
        bank=Mathf.Lerp(bank,Flying ? Mathf.Clamp(-step/dt*.20f,-.48f,.48f) : 0,1-Mathf.Exp(-5*dt));
        float climb=Flying ? Mathf.Clamp(-on.Y*.75f,-.55f,.45f) : 0;tilt=Mathf.Lerp(tilt,climb,1-Mathf.Exp(-6*dt));
        Body.Position=at;Body.Rotation=new(tilt,Body.Rotation.Y+step,bank);Run(speed>3.4f);
        ImportedTamagochi.Express(Art,this,stage!=null ? TamagochiExpression.Surprised : leg%2==0 ? TamagochiExpression.Delighted : TamagochiExpression.Happy,.3f,.8f);
    }
    private float tilt,nod;
    private void Run(bool fast)
    {
        ImportedTamagochi.MovePose(Art,phase*9,!Flying,false,false,!Flying && fast,Flying,Flying);ImportedTamagochi.ActSquash(Art,squash);
        // It sees where it runs: the head stays level over the leaning body.
        nod=Mathf.Lerp(nod,!Flying && fast ? -.56f : 0,.28f);if(!Flying && Art.FindChild("HeadPivot",true,false) is Node3D face)face.Rotation=new(nod,0,0);
    }

    // ---- Waiting: it turns to the hero, and each place has something of its own to do ----
    private void Idle(float dt,float far)
    {
        Flying=false;speed=0;tilt=bank=0;var at=Body.Position;ground=Mathf.Lerp(ground,Floor(at),1-Mathf.Exp(-18*dt));Body.Position=at with{Y=ground};
        float t=waited;bool gaze=State.Phase==FirstMeetingPhase.Done && Mathf.PosMod(t,11)>5.5f || leg==Legs.Length-1 && far>9;var goal=gaze ? new Vector3(at.X+9,at.Y+1,at.Z-3) : HeroFace;
        float was=Body.Rotation.Y;TurnTo(goal,dt*(t<.5f ? 7.5f : 3.2f));bool turning=Mathf.Abs(Mathf.AngleDifference(was,Body.Rotation.Y))>.012f;
        if(turning || t<.12f){ImportedTamagochi.MovePose(Art,phase*9,false,false,false,false,false,false);ImportedTamagochi.ActSquash(Art,squash);return;}
        var aim=Toward(goal,dt);float w=Mathf.SmoothStep(.1f,.5f,t),breath=Mathf.Sin(age*3.4f);PetPose pose;var face=TamagochiExpression.Curious;
        float Window(float from,float to,float edge=.18f)=>Mathf.SmoothStep(from,from+edge,t)*(1-Mathf.SmoothStep(to-edge,to,t));
        float k=Mathf.PosMod(t-1.2f,4.2f),hop=t>1.2f && k<1.05f ? Mathf.Abs(Mathf.Sin(k/1.05f*Mathf.Pi*3)) : 0;
        switch(leg)
        {
            case 1 or 5 or 7: // hops on the spot and calls
                pose=new(){Shift=new(0,.075f*hop,0),Turn=new(-3*hop,0,4*Mathf.Sin(age*1.9f)),Head=aim*.9f+new Vector3(0,0,8*Mathf.Sin(age*1.3f)),PawL=new(-20-95*hop,0,-22-14*hop),PawR=new(-20-95*hop,0,22+14*hop),Wings=6+16*hop,Squash=.018f*breath-.07f*Mathf.Max(0,.25f-hop)*(hop>0 ? 4 : 0)};
                face=TamagochiExpression.Happy;if(t>1.2f && k<dt)Call("voice");break;
            case 3 or 4: // one paw up, like a wave
                float wave=Window(1,3.2f)+(t>6 ? Mathf.Max(0,Mathf.Sin((t-6)*.9f)) : 0);pose=new(){Turn=new(-4*wave,0,-7*wave+2*Mathf.Sin(age*1.4f)),Head=aim*.9f+new Vector3(0,0,-10*wave),PawL=new(-8,0,-16),PawR=new(-20*wave-8,0,16+(118+17*Mathf.Sin(t*11))*Mathf.Min(1,wave)),Wings=5+5*breath,Squash=.018f*breath};
                face=TamagochiExpression.Delighted;if(t>1 && t-dt<=1)Call("cheer");break;
            case 2 or 6: // washes the head, one eye on the hero
                float wash=Window(1.1f,3.4f,.3f);pose=new(){Turn=new(9*wash,0,3*Mathf.Sin(age)),Head=aim*(1-.5f*wash)+new Vector3(14*wash,0,13*wash),PawL=new(-10,0,-16),PawR=new(-112*wash-8,-14*wash,16-30*wash+7*wash*Mathf.Sin(t*12)),Wings=3+3*breath,Squash=.018f*breath};break;
            case 8: // the end of the way: it sits quite still and looks out
                float sway=Mathf.Sin(age*1.1f);pose=new(){Turn=new(-5,0,3*sway),Head=aim*.9f+new Vector3(-5,0,7*sway),PawL=new(-14,0,-20),PawR=new(-14,0,20),Wings=9+7*Mathf.Sin(age*1.5f),Squash=.022f*breath};face=gaze ? TamagochiExpression.Happy : TamagochiExpression.Delighted;break;
            default: // tilts the head one way and the other: is somebody coming?
                float side=Mathf.Sin(t*1.25f);pose=new(){Turn=new(-2,0,5*side),Head=aim*.9f+new Vector3(0,0,15*side),PawL=new(-16,0,-18),PawR=new(-16,0,18),Wings=5+4*breath,Squash=.018f*breath};break;
        }
        if(w<1)pose=new(){Shift=pose.Shift*w,Turn=pose.Turn*w,Head=pose.Head*w,PawL=pose.PawL*w,PawR=pose.PawR*w,Wings=pose.Wings*w,Squash=pose.Squash*w};
        ImportedTamagochi.ActPose(Art,pose with{Squash=pose.Squash+squash});ImportedTamagochi.Express(Art,this,face,.3f,.9f);
        if(t>5 && Mathf.PosMod(t,5.2f)<dt)Call(far>7 ? "voice" : "coo");
    }
}
