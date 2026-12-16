using Godot;

namespace Mori;

// U.8.5: compatibility of checks — test fixtures only, not rules of any Chao. The checks written
// against the main Chao's old fields and calls keep their observable claims through these thin
// views of the shared mechanisms; game code does not use them.
public partial class GardenGame
{
    // The main Chao is set down or thrown from the player's hands (the shared hands, ReleaseHeldChao).
    private void ReleaseMori(bool toss)
    {
        if (heldChao!=MainLayer) { if (!carrying) return; heldChao=MainLayer; }
        pickingItem=false;
        ReleaseHeldChao(toss);
        if (!toss) FinishSetDownForCheck(); // the old call let go of Mori at once
    }
    // U.8.5г: views of the shared gift, petting and machine state as the checks knew them.
    private GardenEgg? offeredResident=>offeredChao?.Owner as GardenEgg;
    private bool petSession { get=>pettedChao!=null; set { if (!value) EndPetSession(); } }
    private float petCooldown { get=>MainLayer.PetCooldown; set=>MainLayer.PetCooldown=value; }
    private bool CanPetMori()=>HandsFreeToPet() && MainLayer.CanPet && !GardenSocialUses(friend) &&
        friend.Visible && player.Position.DistanceTo(friend.Position)<1.65f;
    // U.8.5д: the main Chao's wake ring (the shared water component of its executor).
    private MeshInstance3D wake=>moriAutonomy.Water.RingOn(friend);
    // U.8.5ж: the checks' "one frame of Mori" is the main Chao's shared frame (StepMainChao).
    private void MoveFriend(float dt)=>StepMainChao(dt);
    private ChaoSwimOuting moriSwim=>moriAutonomy.SwimOuting;
    // A check that runs no player update finishes the set-down animation at its real target.
    private void FinishSetDownForCheck()
    {
        if (releaseObject!=null) { var putDown=releaseObject; releaseObject=null; putDown(); }
        releasePose=0;
    }
    // U.8.5з: the main Chao's old field names, moved here from game code: thin views of its layer and
    // executor for the checks and the twin probe (which read them by name). Game code uses the layer.
    private float chaoGait { get=>moriAutonomy.Gait; set=>moriAutonomy.Gait=value; }
    private ChaoMotion chaoMotion=>MainLayer.Motion;
    private bool tossedMori { get=>MainLayer.Tossed; set=>MainLayer.Tossed=value; }
    private ChaoTouch moriTouch=>moriAutonomy.Touch;
    private ChaoRising moriRising=>moriAutonomy.Rising;
    private bool leapAfterRising { get=>moriAutonomy.LeapAfterRising; set=>moriAutonomy.LeapAfterRising=value; }
    private float callTime { get=>moriAutonomy.CallRemaining; set=>moriAutonomy.CallRemaining=value; }
    private float swimTime { get=>moriAutonomy.SwimTime; set=>moriAutonomy.SwimTime=value; }
    private int activity { get=>moriAutonomy.Decisions; set=>moriAutonomy.Decisions=value; }
    private bool swimmingTrip { get=>moriSwim.Active || moriAutonomy.SwimRequested;
        set{ if(value) moriAutonomy.RequestSwim(); else { moriAutonomy.SwimRequested=false; moriSwim.End("interrupted"); } } }
    private bool leavingWater { get=>moriSwim.Leaving; set{ if(value) moriSwim.Leave(pet); } }
    private bool carrying
    {
        get=>MainLayer.Held;
        set{if(value){MainLayer.TakeIntoHands();heldChao=MainLayer;}else{MainLayer.LeaveHands("set down");if(heldChao==MainLayer)heldChao=null;}}
    }
    private float mainEggShake { get=>MainLayer.ShakeTime; set=>MainLayer.ShakeTime=value; }
    private ChaoImpact moriImpact=>MainLayer.Impact;
    private float upsetTime { get=>moriImpact.ShowSeconds; set=>moriImpact.SetShown(value); }
    private bool mainEggCracked { get=>MainLayer.Cracked; set=>MainLayer.Cracked=value; }
    private ChaoRest moriRest=>moriAutonomy.Rest;
    private ChaoLeisure moriLeisure=>moriAutonomy.Leisure;
    private IslandNap moriIslandNap=>moriAutonomy.IslandNap;
    private ChaoDistress moriDistress=>MainLayer.Distress;
    private ChaoVocal moriVoice=>MainLayer.Voice;
    private FruitReaction moriFruitReaction=>moriAutonomy.FruitReaction;
    private ChaoInterests moriInterests=>moriAutonomy.Interests;
    private ChaoPillarVisit moriPillar=>moriAutonomy.Perch;
    private ChaoWander moriWander=>moriAutonomy.Wander;
    private Vector3 throwVelocity { get=>MainLayer.Velocity; set=>MainLayer.Velocity=value; }
    private bool moriInFlight { get=>MainLayer.InFlight; set=>MainLayer.InFlight=value; }
    private float wanderTime { get=>moriAutonomy.Roam; set=>moriAutonomy.Roam=value; }
    private bool following { get=>moriAutonomy.Following; set=>moriAutonomy.Following=value; }
    private bool sleeping
    {
        get=>pet.RestCycle.IsSleeping(moriRest);
        set{if(value)pet.RestCycle.Enter(moriRest,ChaoRestKind.Sleep,ChaoRestPhase.Sleeping,moriRest.GroundRest ? "ground" : "bed");else if(pet.RestCycle.IsSleeping(moriRest))pet.RestCycle.Release(moriRest);}
    }
    private float napRemaining { get=>moriAutonomy.NapRemaining; set=>moriAutonomy.NapRemaining=value; }
    private Vector3 wanderTarget { get=>moriAutonomy.WanderTarget; set=>moriAutonomy.WanderTarget=value; }
    private ChaoWanderPause moriWanderPause=>moriAutonomy.WanderPause;
}
