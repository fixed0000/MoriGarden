namespace Mori;

public enum TamagochiActionContext { Garden, Expedition }

// FIX.U7B: the player's call (Q) for Mori, garden residents and expedition companions. The pace and
// the running condition come from here only; the pace itself is the published TamagochiWalkingPace.
public static class TamagochiPlayerCall
{
    // Travelling together on an expedition (the Follow order or a chosen Follow, not the call) may
    // break into a run to a far follow goal, to keep up with the player across an area.
    public const float FollowRunDistance=7;

    // Answering the call is a walk in every context, as it always was in the garden. Before FIX.U7B an
    // expedition companion answered at the running pace beyond 7 m (up to 5x its walking pace).
    public static bool Runs(TamagochiActionContext context,bool answeringCall,bool followingTeam,float distance)=>
        context==TamagochiActionContext.Expedition && !answeringCall && followingTeam && distance>FollowRunDistance;

    public static float Pace(int run,int runAbility,bool running)=>TamagochiWalkingPace.Evaluate(run,runAbility,running);
}
