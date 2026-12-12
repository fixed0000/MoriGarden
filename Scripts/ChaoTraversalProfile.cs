using System;

namespace Mori;

// MoriGarden world-unit tuning, shared by races and garden traversal. The original
// games establish the Power/Fly dependencies, not these numerical coefficients.
internal static class ChaoTraversalProfile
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
    // race-specific stamina and boost multipliers are applied by ChaoRace.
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

    internal static ChaoJump WaterJump(PetState pet) => new(
        JumpImpulse(pet,allowPower:true),
        Math.Clamp(ChaoWalkingPace.Evaluate(pet.Run,pet.RunAbility,true),2,3.2f));

    internal static float JumpImpulse(PetState pet,bool allowPower) =>
        allowPower && pet.PowerAbility>=100 ? 10.6f : 6.9f;

    internal static ChaoJump BedJump => new(4.3f,3.4f);
    internal static ChaoJump EdgeHop(float speed) => new(2.35f,speed);
    internal static ChaoJump ContactHop(float impulse,float speed) => new(impulse,Math.Clamp(speed,2,3.2f));
    internal static ChaoJump Drop(float speed) => new(0,Math.Clamp(speed,1.2f,4.2f));

    internal static ChaoJump LedgeJump(float impulse,float rise,bool firstRock,bool fromWater)
    {
        float vertical=fromWater ? impulse : Math.Min(impulse,MathF.Sqrt(2*JumpGravity*(rise+(firstRock ? .45f : .22f))));
        // The first rock is across water; the authored crossing uses the
        // existing launch cap. Later ledges keep the gentler rail-hop pace.
        return new(vertical,firstRock ? 7.5f : 4.6f);
    }

    internal const float ClimbPhasePerMetre=14;
    internal static float ClimbSpeed(PetState pet) => .19f+pet.PowerAbility*.0023f;
    internal static float MountSeconds(PetState pet) => Math.Clamp(1.05f-.45f*Math.Clamp(pet.PowerAbility/600f,0,1),.6f,1.05f);
    internal static float FlightSkill(PetState pet) => Math.Clamp(pet.FlyAbility/450f,0,1);
}

// The executor uses semi-implicit Euler: gravity, vertical collision, then horizontal collision.
internal readonly record struct ChaoJump(float Impulse,float Pace)
{
    private float EffectiveImpulse(float dt) => Impulse-ChaoTraversalProfile.JumpGravity*dt*.5f;

    internal float Apex(float dt)
    {
        float step=ChaoTraversalProfile.JumpGravity*dt;
        float frames=Math.Max(0,MathF.Floor(Impulse/step));
        float seconds=frames*dt;
        return seconds*(EffectiveImpulse(dt)-.5f*ChaoTraversalProfile.JumpGravity*seconds);
    }

    internal float DescendingTime(float rise,float dt)
    {
        float velocity=EffectiveImpulse(dt);
        float discriminant=velocity*velocity-2*ChaoTraversalProfile.JumpGravity*rise;
        return rise>Apex(dt) || discriminant<0 ? 0 :
            Math.Max(0,(velocity+MathF.Sqrt(discriminant))/ChaoTraversalProfile.JumpGravity);
    }

    internal float LandingRange(float rise,float dt)
    {
        // Count completed horizontal moves before the landing frame.
        float frames=Math.Max(0,MathF.Ceiling(DescendingTime(rise,dt)/dt-.00001f)-1);
        return Pace*dt*frames;
    }
}
