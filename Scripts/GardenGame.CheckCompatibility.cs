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
    // A check that runs no player update finishes the set-down animation at its real target.
    private void FinishSetDownForCheck()
    {
        if (releaseObject!=null) { var putDown=releaseObject; releaseObject=null; putDown(); }
        releasePose=0;
    }
}
