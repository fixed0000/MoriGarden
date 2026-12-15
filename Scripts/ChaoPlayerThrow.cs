namespace Mori;

// FIX.U7B: the player's throw, one path for Mori, garden residents and expedition companions. The
// carry contract has already released the Chao as "thrown"; here the shared Distress takes the body
// for the flight (ChaoDistress.ThrowStep: the bounce, the face-down landing, getting up and the
// reaction, all through pose authority), and the impact contract raises the one Thrown upset (it is
// remembered once through PetState.Upset -> "player-care", as before; no new memory rule).
internal static class ChaoPlayerThrow
{
    // reacts: a Chao that can act flies through Distress; an egg or a cocoon only through ThrowMotion.
    internal static void Begin(PetState? chao,bool reacts,bool hatched,ChaoDistress distress,ChaoImpact impact)
    {
        if(reacts)distress.BeginThrow();
        impact.Thrown(chao,hatched);
    }
}
