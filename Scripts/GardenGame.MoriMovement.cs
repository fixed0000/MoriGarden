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
        if (moriRising.Active && !carrying)
        {
            if (leapAfterRising && !moriRest.KeepSupport(friend, chaoMotion, pet, friendArt, dt, sleeping:false))
            {
                leapAfterRising=false;
                moriRising.Cancel();
                moriRest.Cancel(ChaoActionOutcome.Interrupted,"Rising interrupted by loss of support");
                return;
            }
            moriRising.Step(friendArt,dt);
            if(!moriRising.Active)moriRest.FinishWake();
            if (!moriRising.Active && leapAfterRising) { leapAfterRising=false; chaoMotion.LeapFromBed(friend,pet); }
            return;
        }
        if (moriTouch.Step(friendArt,dt)) { if (!moriTouch.Active && pettedResident==null) { petSession=false; pettingTime=0; } return; }
        if (carrying)
        {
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
            return;
        }
        if (!pet.CanAct || moriDistress.HoldPose(friendArt,pet,dt)) return;
        if (GardenToys.Any(toy=>toy.PlayPose(friend,friendArt))) return;
        if (!chaoMotion.IsSwimmingAt(friend.Position) && chaoMotion.Recover(friendArt,dt)) return;
        if (moriRest.StepDisplaced(friend, chaoMotion, pet, friendArt, dt)) return;
        if (sleeping)
        {
            if (!moriRest.KeepSupport(friend, chaoMotion, pet, friendArt, dt, sleeping:true))
            {
                leapAfterRising=false;
                napRemaining=0;
                wanderTime=0;
                return;
            }
            using(var pose=ImportedChao.AuthorizeSleep(friendArt,moriRest,()=>sleeping))
                if(pose.Granted)ImportedChao.SleepPose(friendArt,ChaoRest.MinimumSleep-napRemaining,pet.Manners);
            napRemaining-=dt;
            if (ChaoRestPolicy.WakesNaturally(napRemaining,pet.Energy))
            {
                bool ground=moriRest.GroundRest; moriRest.Wake(pet); moriRising.Begin(friendArt); leapAfterRising=!ground; wanderTime=0;
            }
            return;
        }

        if (ImportedChao.StepActionPause(friendArt,dt)) return;
        if (zone==GardenZone.Garden && !chaoMotion.Airborne && !moriIslandNap.IsVisiting && !moriPillar.Active && courtship.Sit(friend,friendArt,pet,"White",world,dt))
        {
            moriRest.Cancel(); moriLeisure.Cancel(friendArt);
            return;
        }
        if(GardenActivitiesEnabled)MainActivity.Select(callTime<=0 && !chaoMotion.Airborne && !chaoMotion.LeavingPond && !chaoMotion.IsSwimmingAt(friend.Position));
        if(GardenActivitiesEnabled && GardenSocialUses(friend))return;
        bool coordinatedLeisure=GardenActivitiesEnabled && MainActivity.Allows(ChaoActivity.Leisure);
        // A rock route chosen at the last stroll decision (ChaoPillarVisit.TryChoose) starts here.
        bool perchTime=coordinatedLeisure || GardenActivitiesEnabled && MainActivity.Allows(ChaoActivity.Wander);
        bool startCliff=perchTime && moriPillar.RouteRequested && !chaoMotion.OnCliffRoute && callTime<=0 && !swimmingTrip && !chaoMotion.Airborne &&
            !chaoMotion.IsSwimmingAt(friend.Position) && !chaoMotion.LeavingPond && !moriRest.Requested &&
            !moriIslandNap.IsVisiting && !moriLeisure.Active && !moriPillar.Active && pet.Energy>=ChaoRestPolicy.CliffRouteMinimum;
        Vector3? cliff=zone==GardenZone.Garden && callTime<=0 && !swimmingTrip
            ? chaoMotion.CliffTarget(friend.Position,dt,startCliff) : null;
        if (startCliff && cliff!=null)
        {
            moriPillar.RouteStarted();
            moriInterests.Cancel(friend,friendArt); moriLeisure.Cancel(friendArt);
            CanInGarden?.Cancel(friend);
        }
        if (cliff==null && CanInGarden?.Step(friend,friendArt,pet,chaoMotion,dt,
            coordinatedLeisure && callTime<=0 && !moriRest.Requested && !moriIslandNap.IsVisiting && !moriLeisure.Active && !swimmingTrip)==true) return;
        if (moriPillar.Active && moriPillar.Step(friend,friendArt,pet,chaoMotion,dt)) return;
        bool canChoose=coordinatedLeisure && !chaoMotion.Airborne &&
            !chaoMotion.LeavingPond && !chaoMotion.IsSwimmingAt(friend.Position) && callTime<=0 &&
            !moriRest.Requested && !moriIslandNap.IsVisiting && !moriLeisure.Active && !swimmingTrip;
        if (zone==GardenZone.Garden && cliff==null && moriInterests.Step(friend,friendArt,pet,chaoMotion,dt,false,
            FruitSlots(),GardenToys,out bool fed))
        {
            if (fed) Save();
            return;
        }
        if (zone==GardenZone.Garden && cliff==null && !chaoMotion.LeavingPond && moriFruitReaction.Step(friend,friendArt,pet,chaoMotion,FruitCarrier,dt)) return;
        if (zone==GardenZone.Garden && cliff==null && (moriIslandNap.IsVisiting || (coordinatedLeisure && !chaoMotion.LeavingPond && callTime<=0 && !moriRest.Requested && !moriLeisure.Active)) &&
            moriIslandNap.Step(friend,friendArt,pet,chaoMotion,dt)) return;
        // A raised place to climb (and maybe fly from) competes with the other free-time choices:
        // character, needs and skills decide (ChaoPerchChoice), one decision every few seconds.
        bool perchFree=perchTime && !chaoMotion.Airborne && !chaoMotion.LeavingPond && !chaoMotion.IsSwimmingAt(friend.Position) && callTime<=0 &&
            !moriRest.Requested && !moriIslandNap.IsVisiting && !moriLeisure.Active && !moriInterests.Busy && !swimmingTrip;
        // A chosen rock route starts next frame (startCliff); nothing else begins in between.
        if (zone==GardenZone.Garden && cliff==null && perchFree && moriPillar.TryChoose(friend,pet,chaoMotion,GD.Randf)!=null) return;
        Vector3 beforeRest=friend.Position;
        if (cliff==null && !chaoMotion.Airborne && !chaoMotion.LeavingPond && !chaoMotion.IsSwimmingAt(friend.Position) && moriRest.Step(friend,pet,dt,out bool arrived,friendArt))
        {
            if (!moriRest.HandlesPose && !arrived)
            {
                bool walking=FlatDistance(beforeRest,friend.Position)>dt*.075f;
                if (walking) chaoGait+=dt*6;
                ImportedChao.MovePose(friendArt,chaoGait,walking,false,false,false,false,false);
            }
            if (arrived)
            {
                sleeping=true; napRemaining=ChaoRest.MinimumSleep;
                using var pose=ImportedChao.AuthorizeSleep(friendArt,moriRest,()=>sleeping);
                if(pose.Granted)ImportedChao.SleepPose(friendArt,manners:pet.Manners);
            }
            return;
        }
        // Leisure runs in every area that has places of its own (Mori Garden, Coastal Cove).
        if ((zone is GardenZone.Garden or GardenZone.CoastalCove) && cliff==null && !chaoMotion.Airborne && !chaoMotion.LeavingPond &&
            moriLeisure.Step(friend,friendArt,pet,chaoMotion,dt,coordinatedLeisure && callTime<=0 && !moriRest.Requested &&
                !moriIslandNap.IsVisiting && !moriPillar.Active && !moriInterests.Busy && !swimmingTrip)) return;
        if (cliff!=null) wanderTime=3;
        bool inWater = zone == GardenZone.Garden && chaoMotion.IsSwimmingAt(friend.Position);
        wake.Visible = inWater;
        wake.Scale = new Vector3(1,1,1)*(1 + .14f*Mathf.Sin(time*4));
        callTime = Math.Max(0,callTime-dt);
        following = callTime > 0 && FlatDistance(friend.Position,player.Position)>1.25f;
        if (!following) callTime = 0;

        // A swim interrupted from outside (pickup, call, zone change) releases the outing.
        if (!swimmingTrip && moriSwim.Active) moriSwim.End("interrupted");
        Vector3 target;
        if (following) target = player.Position;
        else if (chaoMotion.LeavingPond && !swimmingTrip) target=GardenArt.SwimExit;
        else if (cliff is Vector3 rockTarget) target=rockTarget;
        else if (swimmingTrip)
        {
            // A Leisure swim (ChaoSwimOuting): waypoints in open water, then the safe outlet.
            // A swim requested from elsewhere gets its plan here; a non-swimmer just heads for the outlet.
            if (!moriSwim.Active && !moriSwim.TryStart(pet,GD.Randf,force:true)) leavingWater=true;
            if (leavingWater) moriSwim.Leave(pet);
            target = moriSwim.Active ? moriSwim.Target(friend.Position,inWater,pet,dt) : GardenArt.SwimExit;
            leavingWater = !moriSwim.Active || moriSwim.Leaving;
            if (moriSwim.Active ? moriSwim.Finished(friend.Position,inWater) : !inWater && FlatDistance(friend.Position,GardenArt.SwimExit)<.6f)
            {
                moriSwim.ArrivedOnShore();
                swimmingTrip = false;
                wanderTarget = friend.Position;
                wanderTime = 4;
            }
        }
        else
        {
            wanderTime-=dt;
            if (wanderTime<=0)
            {
                activity++;
                // Some Chao like to swim: skill, character, mood, needs and habit decide how often.
                if (zone==GardenZone.Garden && coordinatedLeisure && moriSwim.TryStart(pet,GD.Randf,binding:MainActivity.Individual))
                {
                    swimmingTrip=true;
                    leavingWater=false;
                    swimTime=0;
                }

                var pick=moriWander.Pick(friend,friend.Position,5.4f,p=>KeepInGarden(p));
                wanderTarget=pick.Goal;
                // No safe goal: stand briefly, then look again; never fake movement.
                wanderTime=pick.Found ? 4.5f+GD.Randf()*2 : 1.5f+GD.Randf();
            }
            target=wanderTarget;
        }

        bool ordinaryWalk=!following && !swimmingTrip && cliff==null && !chaoMotion.LeavingPond && !chaoMotion.Airborne && !inWater;
        if(GardenActivitiesEnabled && ordinaryWalk && MainActivity.Allows(ChaoActivity.Wander) && moriWanderPause.Step(pet,"main",FlatDistance(target,friend.Position)<.35f,pet.GardenSeconds))
        {MainActivity.PauseWander();usingGroundRoute=true;chaoMotion.Step(friend,Vector3.Zero,pet,false,false,dt,false,out _);ImportedChao.MovePose(friendArt,chaoGait,false,false,false,false,false,false);return;}
        // Authored exits and water own motion until they release it.
        if(ordinaryWalk)target=KeepInGarden(SocialWanderGoal(friend,friendArt,pet,"main",target,moriWander));
        if(zone==GardenZone.CoastalCove)target=CoastalCove.LandPoint(target);
        var exit=zone==GardenZone.Garden ? chaoMotion.RouteOffUpperPlatform(friend.Position,target) : target;
        bool authoredExit=exit!=target;
        usingGroundRoute=(ordinaryWalk || following && !inWater && !chaoMotion.Airborne && cliff==null &&
            !chaoMotion.LeavingPond) && exit==target;
        moriWander.GardenLandmarks=zone==GardenZone.Garden;
        if(usingGroundRoute)target=moriWander.Next(friend,target,following ? .55f : .05f,retryAfterCooldown:following);
        else target=exit;
        var difference=FlatDistance(target,friend.Position)<.17f ? Vector3.Zero :
            KeepInGarden(target,allowWater:swimmingTrip || inWater || cliff!=null || following)-friend.Position;
        difference.Y=0;
        bool wantsGround=usingGroundRoute && !difference.IsZeroApprox();
        if (cliff==null && !inWater)
        {
            if (usingGroundRoute || authoredExit) difference=moriWander.Steer(friend,difference,dt);
            difference=ChaoMotion.AvoidNeighbors(friend,difference);
        }
        // The lawn walk to the foot of the rocks uses the same local obstacle and neighbour avoidance.
        else if (chaoMotion.CliffApproach && !inWater){difference=moriWander.Steer(friend,difference,dt);difference=ChaoMotion.AvoidNeighbors(friend,difference);}
        bool moving=chaoMotion.Step(friend,difference,pet,ChaoPlayerCall.Runs(ChaoActionContext.Garden,following,false,difference.Length()),inWater,dt,zone==GardenZone.Garden,out bool hardLanding,allowIslandDrift:!following);
        if(usingGroundRoute)
        {
            var routeStatus=moriWander.Track(friend,target,wantsGround,dt,ChaoWalkingPace.Evaluate(pet.Run,pet.RunAbility,false));
            if(!following)
            {
                MainActivity.ObserveWander(moriWander.CurrentGoal,routeStatus,moriWander.Replans);
                if(routeStatus==WanderStatus.Failed)wanderTime=0;
            }
        }
        if (chaoMotion.Airborne || chaoMotion.WallClimbing || chaoMotion.IsSwimmingAt(friend.Position))usingGroundRoute=false;
        if (!inWater && chaoMotion.BlockedTime>.7f && swimmingTrip && !leavingWater) leavingWater=true;
        inWater=zone==GardenZone.Garden && chaoMotion.IsSwimmingAt(friend.Position);
        wake.Visible=inWater;
        moriImpact.Landing(pet,hardLanding,hardLanding ? MoriSite() : null);
        bool canSwim=ChaoTraversalProfile.CanSwim(pet);
        if (moving || inWater) chaoGait+=dt*(inWater && !canSwim ? 5.2f : Mathf.Clamp(chaoMotion.GroundSpeed*9,4,19));
        ImportedChao.MovePose(friendArt,chaoGait,moving,inWater,canSwim,chaoMotion.Sprinting,chaoMotion.Airborne,chaoMotion.GuidedFlight);
        chaoMotion.PoseClimb(friendArt);
        SetSplashes(petSplashes,inWater && (moving || !canSwim),friend.Position.Y);
        SwimAudio.Paddle(mainSwimSound,dt,inWater && (moving || !canSwim),ref mainSwimBeat);
    }
}
