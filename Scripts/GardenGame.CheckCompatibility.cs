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
}
