using System;

namespace Mori;

// MoriGarden world-unit tuning, shared by races and garden traversal. The original
// games establish the Power/Fly dependencies, not these numerical coefficients.
internal static class TamagochiTraversalProfile
{
    // Exact developmental threshold in Points. Each route still decides whether its water is traversable.
    internal static bool CanSwim(PetState pet) => pet.Swim >= 100;
    // Shared world-unit pace across the garden and expeditions. Paddling
    // blends continuously into swimming, including across acquisition at 100.
    internal static float FreeSwimPace(PetState pet)
    {
        int ability=pet.SwimAbility;
        float blend=Math.Clamp((pet.Swim-50)/200f,0,1);
        blend=blend*blend*(3-2*blend);
        float paddle=.30f+ability*.001f;
        float swim=.65f+ability*.0019f;
        return paddle+(swim-paddle)*blend;
    }

    // The track's pace is calibrated separately. All entrants can paddle;
    // race-specific stamina and boost multipliers are applied by TamagochiRace.
    internal static float RaceSwimPace(PetState pet) => .36f+pet.SwimAbility*.0042f;

    internal static bool InWater(float depth,float feetY,float surfaceY) =>
        depth>.004f && feetY<surfaceY+.08f;

    internal static bool InDeepWater(float depth,float feetY,float surfaceY) =>
        depth>.12f && InWater(depth,feetY,surfaceY);

    internal static float WaterTravelSeconds(float metres,float pace) => metres/pace;

    internal static float CrossingTimeLimit(float nominalSeconds,float energy) =>
        5+nominalSeconds*(.75f+energy*.009f);

    internal static bool CanStartSwimCrossing(PetState pet,bool clearWater,bool safeBank,float nominalSeconds) =>
        CanSwim(pet) && clearWater && safeBank && pet.Energy>=8 &&
        nominalSeconds<=CrossingTimeLimit(nominalSeconds,pet.Energy);

    internal const float JumpGravity=18;

    internal static float JumpVelocity(float vertical,float dt) => vertical-JumpGravity*dt;

    internal static TamagochiJump WaterJump(PetState pet) => new(
        JumpImpulse(pet,allowPower:true),
        Math.Clamp(TamagochiWalkingPace.Evaluate(pet.Run,pet.RunAbility,true),2,3.2f));

    internal static float JumpImpulse(PetState pet,bool allowPower) =>
        allowPower && pet.PowerAbility>=100 ? 10.6f : 6.9f;

    internal static TamagochiJump BedJump => new(4.3f,3.4f);
    internal static TamagochiJump EdgeHop(float speed) => new(2.35f,speed);
    internal static TamagochiJump ContactHop(float impulse,float speed) => new(impulse,Math.Clamp(speed,2,3.2f));
    internal static TamagochiJump Drop(float speed) => new(0,Math.Clamp(speed,1.2f,4.2f));

    internal static TamagochiJump LedgeJump(float impulse,float rise,bool firstRock,bool fromWater)
    {
        float vertical=fromWater ? impulse : Math.Min(impulse,MathF.Sqrt(2*JumpGravity*(rise+(firstRock ? .45f : .22f))));
        // The first rock is across water; the authored crossing uses the
        // existing launch cap. Later ledges keep the gentler rail-hop pace.
        return new(vertical,firstRock ? 7.5f : 4.6f);
    }

    internal const float ClimbPhasePerMetre=14;
    internal const float HopLedgeHeight=.6f;
    internal const float ClimbHangBelowTop=.27f;
    internal const float ClimbFaceMaxVerticalNormal=.7f;
    internal const float ClimbTopMinUpNormal=.8f;

    internal static float DescentSpeed(PetState pet) => ClimbSpeed(pet)*1.3f;

    // The grip budget filters candidate faces. Supported climbs do not time out on this clock.
    internal static float GripSeconds(PetState pet) => 10+pet.PowerAbility*.04f+pet.StaminaAbility*.01f;
    internal static float ClimbReach(PetState pet) => ClimbSpeed(pet)*GripSeconds(pet);
    internal static bool CanReachClimbTop(PetState pet,float baseY,float topY) =>
        topY>baseY && topY-baseY<=ClimbReach(pet);

    internal static float ClimbSeconds(PetState pet,float rise) =>
        Math.Max(0,rise-ClimbHangBelowTop)/ClimbSpeed(pet)+MountSeconds(pet);
    internal static float ClimbSpeed(PetState pet) => .19f+pet.PowerAbility*.0023f;
    internal static float MountSeconds(PetState pet) => Math.Clamp(1.05f-.45f*Math.Clamp(pet.PowerAbility/600f,0,1),.6f,1.05f);
    // Separate action and course gates on the project's legacy Ability scale.
    internal static bool CanConsiderCrossingFlight(PetState pet) => pet.FlyAbility>=100;
    internal static bool CanGlideFromGardenEdge(PetState pet) => pet.FlyAbility>=120;
    internal static bool CompletesRaceFlight(PetState pet) => pet.FlyAbility>=450;
    internal static float FlightSkill(PetState pet) => Math.Clamp(pet.FlyAbility/450f,0,1);

    internal static TamagochiFlight Flight(PetState pet)
    {
        float skill=FlightSkill(pet);
        return new(float.Lerp(2.1f,3f,skill),float.Lerp(1.75f,3.6f,skill),
            float.Lerp(1.9f,4.6f,skill),float.Lerp(2.7f,1.1f,skill),float.Lerp(8f,4f,skill));
    }

    internal static TamagochiJump EdgeFlight(float pace) => new(3.4f,pace);
    internal static float RaceFlightPace(PetState pet) => .65f+pet.FlyAbility*.0045f;
    internal static float RaceFlightLanding(PetState pet) => .25f+FlightSkill(pet)*.53f;
    internal static float RaceFlightHeight(float start,float finish,float progress) =>
        float.Lerp(start,finish,progress)+MathF.Sin(progress*MathF.PI)*.25f;

    internal static bool RaceFlightIsFailing(PetState pet,float progress,float takeoff,float landing) =>
        !CompletesRaceFlight(pet) && progress>takeoff+(landing-takeoff)*.65f;

    internal static float RaceShortFlightHeight(float top,float water,float progress,float takeoff,float clear,float landing)
    {
        const float lift=.18f;
        return progress<clear
            ? top+lift*MathF.Sin((progress-takeoff)/MathF.Max(.001f,clear-takeoff)*MathF.PI*.5f)
            : float.Lerp(top+lift,water,MathF.Pow((progress-clear)/MathF.Max(.001f,landing-clear),1.5f));
    }
}

// The executor uses semi-implicit Euler: gravity, vertical collision, then horizontal collision.
internal readonly record struct TamagochiJump(float Impulse,float Pace)
{
    private float EffectiveImpulse(float dt) => Impulse-TamagochiTraversalProfile.JumpGravity*dt*.5f;

    internal float Apex(float dt)
    {
        float step=TamagochiTraversalProfile.JumpGravity*dt;
        float frames=Math.Max(0,MathF.Floor(Impulse/step));
        float seconds=frames*dt;
        return seconds*(EffectiveImpulse(dt)-.5f*TamagochiTraversalProfile.JumpGravity*seconds);
    }

    internal float DescendingTime(float rise,float dt)
    {
        float velocity=EffectiveImpulse(dt);
        float discriminant=velocity*velocity-2*TamagochiTraversalProfile.JumpGravity*rise;
        return rise>Apex(dt) || discriminant<0 ? 0 :
            Math.Max(0,(velocity+MathF.Sqrt(discriminant))/TamagochiTraversalProfile.JumpGravity);
    }

    internal float LandingRange(float rise,float dt)
    {
        // Count completed horizontal moves before the landing frame.
        float frames=Math.Max(0,MathF.Ceiling(DescendingTime(rise,dt)/dt-.00001f)-1);
        return Pace*dt*frames;
    }
}

internal readonly record struct TamagochiFlight(float Impulse,float LaunchPace,float GlidePace,float SinkPace,float DescentGravity)
{
    internal TamagochiJump Launch => new(Impulse,LaunchPace);

    internal void Advance(ref float vertical,ref float pace,float dt)
    {
        float toApex=Math.Clamp(vertical/TamagochiTraversalProfile.JumpGravity,0,dt);
        // Split the gravity step at the apex so crossing zero a frame later
        // cannot give a stronger flier a faster initial descent.
        vertical=Math.Max(-SinkPace,
            vertical-TamagochiTraversalProfile.JumpGravity*toApex-DescentGravity*(dt-toApex));
        float difference=GlidePace-pace;
        pace+=Math.Clamp(difference,-3.3f*dt,3.3f*dt);
    }

    internal (float Seconds,float Range) Landing(float rise,float dt)
    {
        float height=0,vertical=Impulse,pace=LaunchPace,range=0;
        for(float time=0;time<60;time+=dt)
        {
            Advance(ref vertical,ref pace,dt);
            float next=height+vertical*dt;
            if(vertical<0 && height>=rise && next<=rise) return (time+dt,range);
            if(vertical<0 && next<rise) break;
            height=next;
            range+=pace*dt;
        }
        return default;
    }
}
