using System;
using System.Numerics;

namespace Mori;

public enum KarateAction { Wait,Approach,Attack,Guard,Dodge,Retreat,Meditate,Hit,Knockdown,Rise,Recover }
public sealed class KarateFighter
{
    public string Id {get;}
    public string Color {get;}
    public PetState Pet {get;}
    public Vector2 Position {get;internal set;}
    public Vector2 Facing {get;internal set;}
    public float MaxHealth=>55+Pet.StaminaAbility*.10f;
    public float Health {get;internal set;}
    public const float MaxZeal=100;
    public float Zeal {get;internal set;}
    public KarateAction Action {get;internal set;}
    public float ActionTime {get;internal set;}
    public float Duration {get;internal set;}=.7f;
    public float Swing=>Action==KarateAction.Attack ? ActionTime/Math.Max(.01f,Duration) : 0;
    public int AttackKind {get;internal set;}
    public int Hits {get;internal set;}
    public int Misses {get;internal set;}
    public int Blocks {get;internal set;}
    public int Dodges {get;internal set;}
    public int Knockdowns {get;internal set;}
    public int Meditations {get;internal set;}
    public float Travelled {get;internal set;}
    public float CheerReaction {get;internal set;}
    public int Impact {get;internal set;}
    public Vector2 ImpactPoint {get;internal set;}
    public Vector2 StrikeOrigin {get;internal set;}
    public Vector2 StrikeFacing {get;internal set;}
    public int StrikeKind {get;internal set;}
    public bool StrikeMissed {get;internal set;}
    public float StrikeAge {get;internal set;}=100;
    public float OutsideHeight {get;internal set;}
    public float FallVelocity {get;internal set;}
    public bool RingFalling {get;internal set;}
    // Presentation of the defensive results: the action before this one, the sidestep the rules
    // actually moved, and the force of the last guarded or landed blow.
    public KarateAction Previous {get;internal set;}
    public Vector2 DodgeDirection {get;internal set;}
    public float BlockAge {get;internal set;}=100;
    public float BlockForce {get;internal set;}
    public float HitForce {get;internal set;}
    public bool GuardUp=>Action==KarateAction.Guard && ActionTime>=TamagochiKarate.GuardRaise && ActionTime<=Duration-TamagochiKarate.GuardLower;
    public bool Evading=>Action==KarateAction.Dodge && ActionTime>=TamagochiKarate.DodgeStart && ActionTime<.55f;
    public Vector2 Knockback=>Push;
    internal bool Struck,NeedsMeditation;
    internal int AttackSerial,ObservedAttack,PreviousMove=-1,MoveRepeats,DodgeTurns;
    internal Vector2 Push;
    internal Random Random;
    // How it fights (KarateStyles.cs): a habit, from its own character and abilities or given to a rival.
    public KarateStyle Style {get;}
    public KarateManner Manner {get;}
    internal TamagochiTemper Temper {get;}
    public KarateFighter(string id,string color,PetState pet,Vector2 at,int seed,KarateStyle? style=null)
    {Style=style ?? KarateStyles.StyleOf(pet);Manner=style is {} given ? KarateStyles.Of(given) : KarateStyles.Of(pet);Temper=TamagochiConflictPolicy.Temper(pet);Id=id;Color=color;Pet=pet;Position=at;Facing=at.LengthSquared()>.0001f ? Vector2.Normalize(-at) : Vector2.UnitX;Health=MaxHealth;Zeal=60+Math.Clamp(pet.Energy,0,100)*.4f;Random=new(seed);Duration=.5f+(float)Random.NextDouble()*.3f;}
}
public sealed class TamagochiKarate
{
    public const float HalfExtent=1.2f,ContactRange=.355f;
    // Paws need GuardRaise to come up and GuardLower to go down; a sidestep is under way after
    // DodgeStart and covers DodgeShift within DodgeTravel seconds.
    public const float GuardRaise=.12f,GuardLower=.06f,DodgeStart=.06f,DodgeShift=.12f,DodgeTravel=.30f,DodgeEnd=.46f;
    // Nobody steps back or waits outside when the edge of the mat is this near.
    public const float EdgeRoom=.62f;
    public KarateFighter A {get;}
    public KarateFighter B {get;}
    public float Time {get;private set;}
    public float Countdown=>Math.Max(0,3-Time);
    public float Remaining=>Math.Max(0,90-Math.Max(0,Time-3));
    public bool Finished {get;private set;}
    public string? Winner {get;private set;}
    public string Method {get;private set;}="";
    public float CheerCooldown {get;private set;}
    public TamagochiKarate(KarateFighter a,KarateFighter b){A=a;B=b;}
    public static float AttackDuration(PetState pet)=>1.55f-pet.RunAbility/990f*.85f;
    public static float ZealDrain(PetState pet)=>1.6f*(1-pet.IntelligenceAbility/990f*.70f);
    public static float MissCost(PetState pet)=>9*(1-pet.StaminaAbility/990f*.70f);
    public static float Defence(PetState pet)=>1+pet.SwimAbility/990f*1.8f;
    public static float CheerRecovery(PetState pet)=>4+pet.LuckAbility/990f*4;
    private KarateFighter? Fighter(string id)=>A.Id==id ? A : B.Id==id ? B : null;
    private bool CanCheer(KarateFighter? fighter)=>fighter!=null && !Finished && Countdown<=0
        && CheerCooldown<=0 && fighter.Zeal<KarateFighter.MaxZeal;
    public bool CanCheer(string id)=>CanCheer(Fighter(id));
    public bool Cheer(string id)
    {
        var fighter=Fighter(id);
        if(fighter==null || !CanCheer(fighter))return false;
        fighter.CheerReaction=.65f;fighter.Zeal=Math.Min(KarateFighter.MaxZeal,fighter.Zeal+CheerRecovery(fighter.Pet));CheerCooldown=.12f;return true;
    }
    // Seconds until the blow of an attacker lands. A sidestep or a guard only covers a part of a second, so it has to begin
    // when the blow is near, not when a slow opponent lifts the paw: begun then it was always over before the blow.
    public const float SeeAhead=.36f;
    internal static float BlowIn(KarateFighter attacker)=>(KarateContact.ImpactAt(attacker.AttackKind)-attacker.Swing)*attacker.Duration;
    private static float Edge(KarateFighter f)=>Math.Max(Math.Abs(f.Position.X),Math.Abs(f.Position.Y));
    public static double Weight(KarateAction action,KarateFighter self,KarateFighter other)
    {
        float smallPersonality=(self.Pet.Aggressiveness/100f+self.Pet.Initiative/990f-.5f)*.08f;
        bool danger=other.Action==KarateAction.Attack && !other.Struck && BlowIn(other) is >.05f and <=.45f;
        var manner=KarateStyles.Now(self);
        return action switch{
            KarateAction.Attack=>(4.5+smallPersonality)*manner.Attack*(manner.Counter>0 && Opening(self,other) ? 1+4*manner.Counter : 1),
            KarateAction.Guard=>(.45+self.Pet.SwimAbility/990f*.6+(danger ? 1.4 : 0))*manner.Guard,
            KarateAction.Dodge=>(.15+self.Pet.FlyAbility/990f*(danger ? 1.6 : .2)+(danger ? .9 : 0))*manner.Dodge,
            KarateAction.Retreat=>.08*(Edge(self)>EdgeRoom ? 1 : manner.Retreat),
            _=>.18*manner.Wait};
    }
    // The other one has just struck into the air or against raised paws and is open for an answer.
    internal static bool Opening(KarateFighter self,KarateFighter other)=>other.Action==KarateAction.Recover || other.StrikeAge<.6f && (other.StrikeMissed || self.BlockAge<.6f);
    private static void Begin(KarateFighter f,KarateAction action,float duration)
    {
        f.Previous=f.Action;f.Action=action;f.ActionTime=0;f.Duration=duration;f.Struck=false;
        if(action==KarateAction.Dodge)
        {
            // Sidestep across the attack line, towards the middle of the mat near an edge.
            var side=new Vector2(-f.Facing.Y,f.Facing.X);float inward=-Vector2.Dot(side,f.Position);
            f.DodgeDirection=Math.Abs(inward)>.15f ? side*Math.Sign(inward) : side*(f.DodgeTurns++%2==0 ? 1 : -1);
        }
        if(action==KarateAction.Attack){f.AttackSerial++;int moves=f.Pet.PowerAbility>=650 ? 5 : f.Pet.PowerAbility>=300 ? 4 : 3;f.AttackKind=f.Random.Next(moves);if(Math.Abs(f.Manner.Heavy)>.02f && f.Random.NextDouble()<Math.Abs(f.Manner.Heavy))f.AttackKind=f.Manner.Heavy>0 ? moves-1-f.Random.Next(2) : f.Random.Next(2);if(f.AttackKind==f.PreviousMove && f.MoveRepeats>=2)f.AttackKind=(f.AttackKind+1)%moves;f.MoveRepeats=f.AttackKind==f.PreviousMove ? f.MoveRepeats+1 : 1;f.PreviousMove=f.AttackKind;}
        if(action==KarateAction.Meditate)f.Meditations++;
    }
    public void Step(float dt)
    {
        if(!float.IsFinite(dt) || dt<=0)return;
        if(Finished){Settle(A,dt);Settle(B,dt);return;}
        while(dt>0){float step=Math.Min(dt,1f/120);Advance(step);dt-=step;if(Finished)break;}
    }
    private void Advance(float dt)
    {
        Time+=dt;CheerCooldown=Math.Max(0,CheerCooldown-dt);if(Countdown>0)return;
        var oldA=A.Position;var oldB=B.Position;Act(A,B,dt);Act(B,A,dt);A.Travelled+=Vector2.Distance(oldA,A.Position);B.Travelled+=Vector2.Distance(oldB,B.Position);
        var delta=B.Position-A.Position;float distance=delta.Length();
        if(distance<.245f){var normal=distance<.001f ? Vector2.UnitX : delta/distance;A.Position-=normal*(.245f-distance)*.5f;B.Position+=normal*(.245f-distance)*.5f;}
        if((int)(Time*120)%2==0){Strike(A,B);Strike(B,A);}else{Strike(B,A);Strike(A,B);}
        if(A.Health<=0 || B.Health<=0){End(A.Health>B.Health ? A.Id : B.Health>A.Health ? B.Id : null,"Knockout");return;}
        bool Out(KarateFighter f)=>Math.Abs(f.Position.X)>HalfExtent || Math.Abs(f.Position.Y)>HalfExtent;
        bool outA=Out(A),outB=Out(B);if(outA || outB){End(outA && outB ? null : outA ? B.Id : A.Id,"Ring Out");return;}
        if(Remaining<=0)End(Math.Abs(A.Health-B.Health)<.0001f ? null : A.Health>B.Health ? A.Id : B.Id,"Time Up");
    }
    // Leaves the mat: the other one wins.
    internal void Concede(string id){if(!Finished)End(A.Id==id ? B.Id : A.Id,"Retired");}
    private void End(string? winner,string method)
    {
        Finished=true;Winner=winner;Method=winner==null ? "Draw" : method;
        if(method=="Ring Out")foreach(var fighter in new[]{A,B})fighter.RingFalling=Math.Abs(fighter.Position.X)>HalfExtent || Math.Abs(fighter.Position.Y)>HalfExtent;
    }
    private static void Settle(KarateFighter fighter,float dt)
    {
        fighter.StrikeAge+=dt;
        if(!fighter.RingFalling)return;
        // Continue the actual impact velocity through the edge, then gravity.
        while(dt>0){float step=Math.Min(dt,1f/120);dt-=step;fighter.Position+=fighter.Push*step;fighter.Push*=MathF.Exp(-3*step);
            if(Math.Abs(fighter.Position.X)>HalfExtent+.07f || Math.Abs(fighter.Position.Y)>HalfExtent+.07f){fighter.FallVelocity-=3.8f*step;fighter.OutsideHeight=Math.Max(-.35f,fighter.OutsideHeight+fighter.FallVelocity*step);}}
    }
    private static void Act(KarateFighter f,KarateFighter other,float dt)
    {
        f.StrikeAge+=dt;f.BlockAge+=dt;f.CheerReaction=Math.Max(0,f.CheerReaction-dt);f.ActionTime+=dt;f.Position+=f.Push*dt;f.Push*=MathF.Exp(-5*dt);
        SpendZeal(f,ZealDrain(f.Pet)*dt);
        Vector2 toward=other.Position-f.Position;float distance=toward.Length();toward=distance>.001f ? toward/distance : f.Facing;
        if(f.Action is not (KarateAction.Knockdown or KarateAction.Rise or KarateAction.Hit) && (f.Action!=KarateAction.Attack || f.Swing<.25f))f.Facing=Vector2.Normalize(Vector2.Lerp(f.Facing,toward,Math.Clamp(dt*8,0,1)));
        bool recovering=f.Action is KarateAction.Knockdown or KarateAction.Rise or KarateAction.Hit;
        if(f.NeedsMeditation && (!recovering || f.Action==KarateAction.Rise && f.ActionTime>=f.Duration))
        {
            if(f.Action!=KarateAction.Meditate)Begin(f,KarateAction.Meditate,100);
            f.Zeal=Math.Min(KarateFighter.MaxZeal,f.Zeal+dt*(6+f.Pet.LuckAbility/990f*10));
            if(f.Zeal<28)return;f.NeedsMeditation=false;Begin(f,KarateAction.Wait,.45f);
        }
        if(other.Action==KarateAction.Attack && other.AttackSerial!=f.ObservedAttack && !other.Struck && BlowIn(other)<=SeeAhead)
        {
            f.ObservedAttack=other.AttackSerial;
            // A style of its own shifts the reflexes a little, never beyond what the abilities allow to see coming.
            // Whoever is not busy with a blow of its own can see one coming, also on the way in and right after a strike.
            if((f.Action is KarateAction.Wait or KarateAction.Guard or KarateAction.Approach || f.Action==KarateAction.Recover && f.ActionTime>.08f) && f.Random.NextDouble()<(.05+f.Pet.FlyAbility/990f*.50)*Math.Clamp(.7f+.3f*KarateStyles.Now(f).Dodge,.6f,1.4f))Begin(f,KarateAction.Dodge,.7f);
            else if(f.Action==KarateAction.Wait && KarateStyles.Now(f).Guard is >1.2f and var ready && f.Random.NextDouble()<Math.Min(.4f,.15f*(ready-1)))Begin(f,KarateAction.Guard,.65f);
        }
        if(f.ActionTime>=f.Duration)
        {
            if(f.Action==KarateAction.Knockdown){Begin(f,KarateAction.Rise,1.2f);return;}
            if(f.Action==KarateAction.Attack){Begin(f,KarateAction.Recover,.18f+.12f*(1-f.Pet.RunAbility/990f));return;}
            if(f.Action==KarateAction.Hit){Begin(f,KarateAction.Recover,.16f);return;}
            if(other.Action is KarateAction.Knockdown or KarateAction.Rise)Begin(f,KarateAction.Wait,.35f);
            else if(distance>.29f)
            {
                // The careful ones wait outside until the other one has struck, or comes closer.
                var manner=KarateStyles.Now(f);if(manner.Distance>.02f && f.Previous!=KarateAction.Wait && distance<.75f && Edge(f)<EdgeRoom && !Opening(f,other) && f.Random.NextDouble()<manner.Distance)Begin(f,KarateAction.Wait,.4f*manner.Pause);
                else Begin(f,KarateAction.Approach,.4f);
            }
            else
            {
                var choices=new[]{KarateAction.Attack,KarateAction.Guard,KarateAction.Dodge,KarateAction.Retreat,KarateAction.Wait};
                double total=0;foreach(var c in choices)total+=Weight(c,f,other);double draw=f.Random.NextDouble()*total;var selected=KarateAction.Wait;
                foreach(var c in choices){draw-=Weight(c,f,other);if(draw<=0){selected=c;break;}}
                Begin(f,selected,selected==KarateAction.Attack ? AttackDuration(f.Pet) : selected==KarateAction.Wait ? .30f*KarateStyles.Now(f).Pause : .65f);
            }
        }
        float speed=TamagochiWalkingPace.Evaluate(f.Pet.Run,f.Pet.RunAbility,false);
        if(f.Action==KarateAction.Approach && distance>.265f)f.Position+=toward*Math.Min(distance-.265f,speed*dt);
        else if(f.Action==KarateAction.Retreat)
        {
            // The nearer the edge, the more it circles towards the middle instead of walking off the mat by itself.
            var retreat=-toward*.28f-f.Position*(.3f+1.5f*Math.Clamp((Edge(f)-.45f)/.4f,0,1));
            if(retreat.LengthSquared()>.00001f)f.Position+=Vector2.Normalize(retreat)*speed*dt;
        }
        else if(f.Action==KarateAction.Dodge && f.ActionTime-dt<DodgeTravel)
        {
            static float Ease(float t){t=Math.Clamp(t/DodgeTravel,0,1);return t*t*(3-2*t);}
            f.Position+=f.DodgeDirection*DodgeShift*(Ease(f.ActionTime)-Ease(f.ActionTime-dt));
        }
        else if(f.Action==KarateAction.Attack && f.Swing<.25f && distance>.255f)f.Position+=toward*Math.Min(distance-.255f,dt*.22f);
    }
    private static void SpendZeal(KarateFighter f,float cost)
    {
        f.Zeal=Math.Max(0,f.Zeal-cost);
        if(f.Zeal==0)f.NeedsMeditation=true;
    }
    private static void Miss(KarateFighter f){f.StrikeMissed=true;f.Misses++;SpendZeal(f,MissCost(f.Pet));}
    private static void Strike(KarateFighter attacker,KarateFighter defender)
    {
        if(attacker.Action!=KarateAction.Attack || attacker.Struck || attacker.Swing<KarateContact.ImpactAt(attacker.AttackKind))return;
        attacker.Struck=true;attacker.StrikeMissed=false;attacker.StrikeOrigin=attacker.Position;attacker.StrikeFacing=attacker.Facing;attacker.StrikeKind=attacker.AttackKind;attacker.StrikeAge=0;var delta=defender.Position-attacker.Position;float distance=delta.Length();
        // A sidestep under way is what made the blow miss, even when it already left the strike line.
        // It is on its feet again a little sooner than after a sidestep for nothing: that is what it gains.
        if(defender.Evading){defender.Dodges++;defender.Duration=Math.Min(defender.Duration,Math.Max(DodgeEnd,defender.ActionTime+.05f));Miss(attacker);return;}
        if(!KarateContact.Touches(attacker,defender) || defender.Action is KarateAction.Knockdown or KarateAction.Rise){Miss(attacker);return;}
        float move=attacker.AttackKind>=3 ? 1.14f : 1;
        float damage=(4+attacker.Pet.PowerAbility*.022f)*move*(.92f+.08f*attacker.Pet.Energy/100)/Defence(defender.Pet);
        damage*=.98f+(float)attacker.Random.NextDouble()*.04f;
        if(defender.Action==KarateAction.Meditate)damage*=1.12f;
        bool guard=defender.GuardUp;
        if(guard)
        {
            damage*=.4f;defender.Blocks++;defender.BlockAge=0;defender.BlockForce=damage;
            // A counter fighter lowers its paws at once to answer.
            if(defender.Manner.Counter>.3f)defender.Duration=Math.Min(defender.Duration,defender.ActionTime+GuardLower+.04f);
        }
        else defender.HitForce=damage;
        defender.Health=Math.Max(0,defender.Health-damage);attacker.Hits++;attacker.Impact++;attacker.ImpactPoint=KarateContact.SurfacePoint(attacker.Position,attacker.Facing,attacker.AttackKind,defender.Position);
        attacker.Zeal=Math.Min(KarateFighter.MaxZeal,attacker.Zeal+4+attacker.Pet.LuckAbility/990f*2);SpendZeal(defender,guard ? 2 : 7);
        defender.Push=delta/distance*(guard ? .35f : (1.15f+attacker.Pet.PowerAbility*.0022f)*move);
        bool fall=!guard && (damage>12 && attacker.AttackKind>=2 || defender.Zeal<=0 && damage>8);
        if(fall){defender.Knockdowns++;Begin(defender,KarateAction.Knockdown,1.3f);}
        else if(!guard)Begin(defender,KarateAction.Hit,.28f);
    }
}
