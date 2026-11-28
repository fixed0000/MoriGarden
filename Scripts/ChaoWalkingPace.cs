using System;

namespace Mori;

internal static class ChaoWalkingPace
{
    // Same crawl and mature pace; blend the newly upright walker in over 350 Run points.
    internal static float Evaluate(int run,int ability,bool running)
    {
        float crawl=.38f+ability*.003f;
        if(run<50)return crawl;
        if(running)return 2.2f+ability*.0042f;
        float t=Math.Clamp((run-50)/350f,0,1);t=t*t*(3-2*t);
        return crawl+(.95f+ability*.0042f-crawl)*t;
    }
}

internal static class EggImpact
{
    internal static bool Breaks(bool thrown,float normalSpeed)=>thrown && float.IsFinite(normalSpeed) && normalSpeed>=1.5f;
}
