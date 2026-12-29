using Godot;

namespace Mori;

// U.8.5: compatibility of checks — test fixtures only, not rules of any Tamagochi. The checks written
// against the main Tamagochi's old fields and calls keep their observable claims through these thin
// views of the shared mechanisms; game code does not use them.
public partial class GardenGame
{
    // The main Tamagochi is set down or thrown from the player's hands (the shared hands, ReleaseHeldTamagochi).
    private void ReleaseMori(bool toss)
    {
        if (heldTamagochi!=MainLayer) { if (!carrying) return; heldTamagochi=MainLayer; }
        pickingItem=false;
        ReleaseHeldTamagochi(toss);
        if (!toss) FinishSetDownForCheck(); // the old call let go of Mori at once
    }
    // U.8.5г: views of the shared gift, petting and machine state as the checks knew them.
    private GardenEgg? offeredResident=>offeredTamagochi?.Owner as GardenEgg;
    private bool petSession { get=>pettedTamagochi!=null; set { if (!value) EndPetSession(); } }
    private float petCooldown { get=>MainLayer.PetCooldown; set=>MainLayer.PetCooldown=value; }
    private bool CanPetMori()=>HandsFreeToPet() && MainLayer.CanPet && !GardenSocialUses(friend) &&
        friend.Visible && player.Position.DistanceTo(friend.Position)<1.65f;
    // U.8.5д: the main Tamagochi's wake ring (the shared water component of its executor).
    private MeshInstance3D wake=>moriAutonomy.Water.RingOn(friend);
    // U.8.5ж: the checks' "one frame of Mori" is the main Tamagochi's shared frame (StepMainTamagochi).
    private void MoveFriend(float dt)=>StepMainTamagochi(dt);
    private TamagochiSwimOuting moriSwim=>moriAutonomy.SwimOuting;
    // A check that runs no player update finishes the set-down animation at its real target.
    private void FinishSetDownForCheck()
    {
        if (releaseObject!=null) { var putDown=releaseObject; releaseObject=null; putDown(); }
        releasePose=0;
    }
    // U.8.5з: the main Tamagochi's old field names, moved here from game code: thin views of its layer and
    // executor for the checks and the twin probe (which read them by name). Game code uses the layer.
    private float tamagochiGait { get=>moriAutonomy.Gait; set=>moriAutonomy.Gait=value; }
    private TamagochiMotion tamagochiMotion=>MainLayer.Motion;
    private bool tossedMori { get=>MainLayer.Tossed; set=>MainLayer.Tossed=value; }
    private TamagochiTouch moriTouch=>moriAutonomy.Touch;
    private TamagochiRising moriRising=>moriAutonomy.Rising;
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
        set{if(value){MainLayer.TakeIntoHands();heldTamagochi=MainLayer;}else{MainLayer.LeaveHands("set down");if(heldTamagochi==MainLayer)heldTamagochi=null;}}
    }
    private float mainEggShake { get=>MainLayer.ShakeTime; set=>MainLayer.ShakeTime=value; }
    private TamagochiImpact moriImpact=>MainLayer.Impact;
    private float upsetTime { get=>moriImpact.ShowSeconds; set=>moriImpact.SetShown(value); }
    private bool mainEggCracked { get=>MainLayer.Cracked; set=>MainLayer.Cracked=value; }
    private TamagochiRest moriRest=>moriAutonomy.Rest;
    private TamagochiLeisure moriLeisure=>moriAutonomy.Leisure;
    private IslandNap moriIslandNap=>moriAutonomy.IslandNap;
    private TamagochiDistress moriDistress=>MainLayer.Distress;
    private TamagochiVocal moriVoice=>MainLayer.Voice;
    private FruitReaction moriFruitReaction=>moriAutonomy.FruitReaction;
    private TamagochiInterests moriInterests=>moriAutonomy.Interests;
    private TamagochiPillarVisit moriPillar=>moriAutonomy.Perch;
    private TamagochiWander moriWander=>moriAutonomy.Wander;
    private Vector3 throwVelocity { get=>MainLayer.Velocity; set=>MainLayer.Velocity=value; }
    private bool moriInFlight { get=>MainLayer.InFlight; set=>MainLayer.InFlight=value; }
    private float wanderTime { get=>moriAutonomy.Roam; set=>moriAutonomy.Roam=value; }
    private bool following { get=>moriAutonomy.Following; set=>moriAutonomy.Following=value; }
    private bool sleeping
    {
        get=>pet.RestCycle.IsSleeping(moriRest);
        set{if(value)pet.RestCycle.Enter(moriRest,TamagochiRestKind.Sleep,TamagochiRestPhase.Sleeping,moriRest.GroundRest ? "ground" : "bed");else if(pet.RestCycle.IsSleeping(moriRest))pet.RestCycle.Release(moriRest);}
    }
    private float napRemaining { get=>moriAutonomy.NapRemaining; set=>moriAutonomy.NapRemaining=value; }
    private Vector3 wanderTarget { get=>moriAutonomy.WanderTarget; set=>moriAutonomy.WanderTarget=value; }
    private TamagochiWanderPause moriWanderPause=>moriAutonomy.WanderPause;
}
