using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public partial class GardenGame
{
    private ChaoSwimOuting moriSwim=>moriAutonomy.SwimOuting;
    // U.7: where one of Mori's physical events happened (a perch visit names its perch).
    private ChaoExperienceSite? MoriSite()=>pet.IsEgg ? null : ChaoExperience.SiteAt(pet,friend.Position.X,friend.Position.Y,friend.Position.Z,moriPillar.ExperienceSource);
    // U.8.2: Mori's frame for the shared executor. U.8.4: no rules of its own; only the owner's hooks.
    private Func<GardenActivityAdapter>? moriActorView;
    private Action? moriTouchEnded, moriMealFinished;
    private Action<bool,bool>? moriWake;
    private Action<bool>? moriSplash;
    private Action<float>? moriFramePhysiology; // U.8.3д: Mori's physiology step of the frame (GardenGame.StepMoriFramePhysiology)
    private ChaoAutonomyContext MoriFrame()=>new(friend,friendArt,moriActorView ??=()=>MainActivity,pet,"main",this,world,
        new ChaoDeferredItems<FruitTree>(FruitSlots),new ChaoDeferredItems<ToyCar>(()=>GardenToys),FruitCarrier,CanInGarden,courtship,MainChaoColor,
        chaoMotion,moriDistress,moriImpact,mainSwimSound,moriFramePhysiology ??=StepMoriFramePhysiology,false,GD.Randf,
        TouchEnded:moriTouchEnded ??=EndMoriPetting,MealFinished:moriMealFinished ??=Save,
        Leader:player.Position,Wake:moriWake ??=ShowWake,Splash:moriSplash ??=PetSplash,
        Environment:ChaoAutonomyEnvironment.For(zone,navigationWanderOnly));
    private void ShowWake(bool visible,bool pulse)
    {
        wake.Visible=visible;
        if (pulse) wake.Scale=new Vector3(1,1,1)*(1 + .14f*Mathf.Sin(time*4));
    }
    private void PetSplash(bool on)=>SetSplashes(petSplashes,on,friend.Position.Y);
    private void EndMoriPetting(){ if (pettedResident==null) { petSession=false; pettingTime=0; } }
    private void MoveFriend(float dt)
    {
        bool usingGroundRoute=false;
        MoveFriend(dt,ref usingGroundRoute);
        EndMoriPhysiologyFrame(dt); // U.8.3д: the layer's early returns step here; no-op if the executor stepped
        if(!usingGroundRoute && moriWander.CurrentGoal.HasValue)
            moriWander.ClearRoute(carrying ? "picked up" : sleeping ? "sleep" : "another action owns movement");
    }

    private void MoveFriend(float dt,ref bool usingGroundRoute)
    {
        ImportedChao.ApplyDevelopment(friendArt,pet);
        if (!friend.Visible) return;
        var chao=MainLayer;
        bool held=heldChao==chao;
        // U.8.5в: in the hands the coordinator frame is the hold's (HoldInHands), as a resident's.
        if (!held)
        {
            moriVoice.Step(friendArt,pet,sleeping || moriIslandNap.IsNapping,dt,GardenSocialUses(friend));
            if(GardenActivitiesEnabled && pet.CanAct)
                MainActivity.Begin(dt,pet,ActivityContext,sleeping,moriInFlight || callTime>0 || moriTouch.Active || ((offerTime>0 || thinkTime>0 || eatTime>0) && offeredResident==null),
                    GardenSocialUses(friend),moriIslandNap.IsVisiting || moriPillar.Active || moriPillar.RouteRequested || chaoMotion.OnCliffRoute || swimmingTrip || CanInGarden?.IsUsing(friend)==true);
            if(GardenActivitiesEnabled && (moriRising.Active || moriDistress.Busy || chaoMotion.Recovering || chaoMotion.Airborne || chaoMotion.WallClimbing || ImportedChao.Pausing(friendArt)))
                MainActivity.Coordinator.ProtectTransition("protected physical transition");
        }
        if (testMode && (frame is >=15 and <=44 || frame is >=95 and <=114 || frame is >=132 and <=145 || frame is >=166 and <=209 || frame is >=240 and <=289)) return;
        if (racing || courtship.IsPaired(friend) || (GardenSocialUses(friend))) return;
        // U.8.5в: the hands hold the main Chao as any Chao (pose, egg rocking, physiology, distress).
        if (held) { HoldInHands(chao,dt); return; }
        chao.AdvanceClocks(dt);
        wake.Hide();
        petSplashes.Emitting=false;
        if (machineOpen && machinePet==pet) return;
        // U.8.5в: thrown, dropped or set down: the same flight and landing as any Chao.
        if (moriInFlight) { ApplyLayerStep(chao,chao.StepFlight(dt)); return; }
        if ((offerTime>0 || eatTime>0 || thinkTime>0) && offeredResident==null) return;
        // U.8.2: from rising and touch on, Mori's loop is the shared executor (ChaoAutonomyExecutor).
        moriAutonomy.Step(MoriFrame(),dt,ref usingGroundRoute);
    }

}
