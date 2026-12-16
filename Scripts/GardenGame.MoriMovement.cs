using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public partial class GardenGame
{
    private ChaoSwimOuting moriSwim=>moriAutonomy.SwimOuting;
    private Vector3 KeepInGarden(Vector3 point, bool allowWater = false,bool allowFeeder=false)
    {
        point.Y = 0;
        if (zone==GardenZone.Expedition) return point; // Physical cliffs bound expedition terrain.
        if (zone==GardenZone.CoastalCove)
        {
            point=new(Mathf.Clamp(point.X,-29,29),0,Mathf.Clamp(point.Z,-22,22));
            return allowWater ? point : CoastalCove.LandPoint(point);
        }
        if (zone != GardenZone.Garden)
            return point.Length() > 11.7f ? point.Normalized()*11.7f : point;
        point.X = Mathf.Clamp(point.X,GardenArt.GardenMinX,GardenArt.GardenHalfWidth);
        point.Z = Mathf.Clamp(point.Z,GardenArt.RearBoundary+.20f,GardenArt.GardenHalfDepth);
        Vector3 pond = GardenArt.Pond;
        Vector3 fromPond = point - pond;
        if (!allowWater && fromPond.Length() < GardenArt.PondRadius+.3f)
            point = pond + (fromPond.LengthSquared() < .001f ? Vector3.Right : fromPond.Normalized()) * (GardenArt.PondRadius+.3f);
        foreach (var tree in GardenTrees.Where(tree=>!tree.IsFeeder))
            point=AvoidCircle(point,tree.Position,.90f*tree.Scale.X);
        if (!allowFeeder) point = AvoidCircle(point, kitchen, 1.35f);
        return point;
    }

    private static Vector3 AvoidCircle(Vector3 point, Vector3 center, float radius)
    {
        Vector3 offset = point-center; offset.Y=0;
        return offset.Length() >= radius ? point : center + (offset.LengthSquared() < .001f ? Vector3.Right : offset.Normalized()) * radius;
    }

    // U.7: where one of Mori's physical events happened (a perch visit names its perch).
    private ChaoExperienceSite? MoriSite()=>pet.IsEgg ? null : ChaoExperience.SiteAt(pet,friend.Position.X,friend.Position.Y,friend.Position.Z,moriPillar.ExperienceSource);
    // U.8.2: Mori's frame for the shared executor. Mori's own values of the remaining differences are set
    // here and only here (MoriRules); everything else is what Mori's loop read before.
    private Func<GardenActivityAdapter>? moriActorView;
    private Func<float,bool>? moriCarryStep;
    private Action? moriTouchEnded, moriMealFinished;
    private Action<bool,bool>? moriWake;
    private Func<Vector3,bool,Vector3>? moriKeep;
    private Action<bool>? moriSplash;
    private static readonly Action<float> MoriPhysiologyInProcess=_=>{}; // U.8.3 (row 1, decision 7): Mori steps physiology in _Process
    private ChaoAutonomyContext MoriFrame()=>new(friend,friendArt,moriActorView ??=()=>MainActivity,pet,"main",this,world,
        new ChaoDeferredItems<FruitTree>(FruitSlots),new ChaoDeferredItems<ToyCar>(()=>GardenToys),FruitCarrier,CanInGarden,courtship,"White",
        chaoMotion,moriDistress,moriImpact,mainSwimSound,MoriPhysiologyInProcess,false,GD.Randf,
        MoriRules(),carrying,moriCarryStep ??=CarryStep,moriTouchEnded ??=EndMoriPetting,moriMealFinished ??=Save,
        player.Position,moriWake ??=ShowWake,moriKeep ??=(point,water)=>KeepInGarden(point,water),moriSplash ??=PetSplash);
    private ChaoAutonomyVariant MoriRules()=>new()
    {
        HoldFirst=false,          // U.8.3 (rows 14, 27; decision 8)
        LiveWater=true,           // U.8.3 (new; decision 8)
        SleepRestartsWander=true, // U.8.3 (row 10; decision 8)
        HomeGarden=zone==GardenZone.Garden,      // U.8.3 (rows 7, 11, 12, 13, 25; decision 8)
        Coordinated=GardenActivitiesEnabled,     // U.8.3 (row 22; decision 8)
        CliffDropsLeisure=true,                  // U.8.3 (new; decision 8)
        TripSwim=true,                           // U.8.3 (row 6; decisions 3, 6)
        CallAfterLeisure=true,                   // U.8.3 (row 16; decision 2)
        LiveCall=true,                           // U.8.3 (row 15; decision 2)
        RestHeedsCall=false,                     // U.8.3 (new; decision 2)
        RestGait=6,                              // U.8.3 (row 9; decision 5)
        RestGaitWithPose=true,                   // U.8.3 (row 9; decision 5)
        LeisurePlaces=zone is GardenZone.Garden or GardenZone.CoastalCove, // U.8.3 (row 8; decision 8)
        LeisureNeedsDryLand=false,               // U.8.3 (row 8; decision 8)
        CliffRoam=3,                             // U.8.3 (row 7; decision 8)
        WaterCounts=zone==GardenZone.Garden,     // U.8.3 (new; decision 8)
        WanderClockAlways=false,                 // U.8.3 (rows 2, 6; decision 8)
        PondExit=GardenArt.SwimExit,             // U.8.3 (row 5; decision 1)
        WanderRadius=5.4f,                       // U.8.3 (row 2; decision 1)
        WanderHold=4.5f,                         // U.8.3 (row 2; decision 1)
        ClearBlockedOnPick=false,                // U.8.3 (row 2; decision 1)
        CoveLand=zone==GardenZone.CoastalCove,   // U.8.3 (new; decision 8)
        GardenLandmarks=zone==GardenZone.Garden, // U.8.3 (new; decision 8)
        ArriveRadius=.17f,                       // U.8.3 (new; decision 8)
        LandingFirst=true,                       // U.8.3 (new; decision 8)
    };
    private void ShowWake(bool visible,bool pulse)
    {
        wake.Visible=visible;
        if (pulse) wake.Scale=new Vector3(1,1,1)*(1 + .14f*Mathf.Sin(time*4));
    }
    private void PetSplash(bool on)=>SetSplashes(petSplashes,on,friend.Position.Y);
    private void EndMoriPetting(){ if (pettedResident==null) { petSession=false; pettingTime=0; } }
    // The player's carry of Mori (layer before the executor; the executor asks after rising and touch).
    private bool CarryStep(float dt)
    {
        if (!carrying) return false;
        if (pickupTime>=PickupDuration) pet.Carry.Lifted(ImportedChao.PlayerCarry);
        Vector3 hands=HandPosition()-Vector3.Up*(pet.IsEgg ? .20f : .15f);
        friend.Position = PickupPoint(hands);
        friend.Rotation = player.Rotation;
        if (!pet.IsEgg) ImportedChao.HeldPose(friendArt,time);
        friendArt.Position = Vector3.Zero;
        if (pet.IsEgg && Held(Key.X))
        {
            mainEggShake+=dt;
            friendArt.Rotation=new(0,0,Mathf.Sin(mainEggShake*38)*.29f);
        }
        else friendArt.Rotation=Vector3.Zero;
        return true;
    }

    private void MoveFriend(float dt)
    {
        bool usingGroundRoute=false;
        MoveFriend(dt,ref usingGroundRoute);
        if(!usingGroundRoute && moriWander.CurrentGoal.HasValue)
            moriWander.ClearRoute(carrying ? "picked up" : sleeping ? "sleep" : "another action owns movement");
    }

    private void MoveFriend(float dt,ref bool usingGroundRoute)
    {
        if(friend.Visible)moriVoice.Step(friendArt,pet,sleeping || moriIslandNap.IsNapping,dt,GardenSocialUses(friend));
        ImportedChao.ApplyDevelopment(friendArt,pet);
        if(GardenActivitiesEnabled && friend.Visible && pet.CanAct)
            MainActivity.Begin(dt,pet,ActivityContext,sleeping,carrying || moriInFlight || callTime>0 || moriTouch.Active || ((offerTime>0 || thinkTime>0 || eatTime>0) && offeredResident==null),
                GardenSocialUses(friend),moriIslandNap.IsVisiting || moriPillar.Active || moriPillar.RouteRequested || chaoMotion.OnCliffRoute || swimmingTrip || CanInGarden?.IsUsing(friend)==true);
        if(GardenActivitiesEnabled && friend.Visible && (moriRising.Active || moriDistress.Busy || chaoMotion.Recovering || chaoMotion.Airborne || chaoMotion.WallClimbing || ImportedChao.Pausing(friendArt)))
            MainActivity.Coordinator.ProtectTransition("protected physical transition");
        if (testMode && (frame is >=15 and <=44 || frame is >=95 and <=114 || frame is >=132 and <=145 || frame is >=166 and <=209 || frame is >=240 and <=289)) return;
        if (!friend.Visible || racing || courtship.IsPaired(friend) || (GardenSocialUses(friend))) return;
        moriPillar.Tick(friend,chaoMotion,dt);
        moriImpact.Advance(dt);
        moriDistress.Tick(dt);
        if (friendArt.FindChild("MoodOrb",true,false) is EmotionOrb moodOrb)
        {
            moodOrb.SetUpset(upsetTime>0);
            moodOrb.SetDistressed(moriDistress.Upset);
        }
        wake.Hide();
        petSplashes.Emitting=false;
        if (machineOpen && machinePet==pet) return;
        if (moriInFlight)
        {
            if (tossedMori && pet.CanAct)
            {
                if (moriDistress.ThrowStep(friend,friendArt,ref throwVelocity,dt,zone==GardenZone.Garden,pet))
                {
                    moriInFlight=tossedMori=false;
                    wanderTarget=friend.Position;
                    wanderTime=3;
                    Save();
                }
                return;
            }
            bool hatchImpact=false;Vector3 hatchNormal=Vector3.Up;
            moriInFlight = !ThrowMotion.Step(friend,ref throwVelocity,dt,hit=>
            {
                var surface=hit.GetCollider() is GodotObject body && body.HasMeta("stone") ? ChaoImpactSurface.Stone : ChaoImpactSurface.Ground;
                switch(moriImpact.Contact(pet,!pet.IsEgg,tossedMori,-throwVelocity.Dot(hit.GetNormal()),surface,MoriSite()))
                {
                    case ChaoImpactOutcome.Hatch:mainEggCracked=hatchImpact=true;hatchNormal=hit.GetNormal();break;
                    case ChaoImpactOutcome.Crack:mainEggCracked=true;break;
                    case ChaoImpactOutcome.Upset:Notify("Mori bumped into a rock and is upset.");Save();break;
                }
            });
            if(hatchImpact && HatchMori())
            {
                tossedMori=false;moriInFlight=true;moriImpact.BeginFlight();throwVelocity=ThrowMotion.HatchImpulse(hatchNormal);Save();return;
            }
            friendArt.Rotation = moriInFlight ? new(.22f,0,Mathf.Sin(time*13)*.30f) : Vector3.Zero;
            if (!moriInFlight)
            {
                tossedMori=false;moriImpact.FlightEnded();
                wanderTarget=friend.Position; wanderTime=3;
                if (mainEggCracked) HatchMori();
            }
            return;
        }
        if (releasePose > 0 && loweringMori) return;
        if ((offerTime>0 || eatTime>0 || thinkTime>0) && offeredResident==null) return;
        // U.8.2: from rising and touch on, Mori's loop is the shared executor (ChaoAutonomyExecutor).
        var moriFrame=MoriFrame();
        if (moriAutonomy.StepFrame(moriFrame,dt,out bool frameWater)) return;
        if (moriAutonomy.StepSleep(moriFrame,dt)) return;

        if (moriAutonomy.StepChoice(moriFrame,dt,frameWater,out bool coordinatedLeisure,out bool perchTime,out Vector3? cliff)) return;
        if (moriAutonomy.StepSwimOuting(moriFrame,dt,cliff==null,coordinatedLeisure,ref frameWater,out _)) return;
        if (moriAutonomy.StepCareAndInterests(moriFrame,dt,cliff==null,coordinatedLeisure,out _)) return;
        bool canChoose=coordinatedLeisure && !chaoMotion.Airborne &&
            !chaoMotion.LeavingPond && !chaoMotion.IsSwimmingAt(friend.Position) && callTime<=0 &&
            !moriRest.Requested && !moriIslandNap.IsVisiting && !moriLeisure.Active && !swimmingTrip;
        bool called=moriAutonomy.CallBeforePlaces(moriFrame,dt);
        if (moriAutonomy.StepIslandNap(moriFrame,dt,cliff==null,coordinatedLeisure,called)) return;
        if (moriAutonomy.StepPerchChoice(moriFrame,cliff==null,called,perchTime,frameWater)) return;
        if (moriAutonomy.StepRest(moriFrame,dt,cliff==null,frameWater,called)) return;
        if (moriAutonomy.StepLeisure(moriFrame,dt,cliff==null,frameWater,coordinatedLeisure,called)) return;
        bool inWater=frameWater;
        called=moriAutonomy.PrepareWalk(moriFrame,dt,cliff,ref inWater,called);
        if (moriAutonomy.TryStartSwim(moriFrame,cliff==null,called,coordinatedLeisure,inWater)) return;
        moriAutonomy.StepWalk(moriFrame,dt,cliff,called,inWater,coordinatedLeisure,ref usingGroundRoute);
    }
}
