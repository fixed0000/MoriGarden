using System;

namespace Mori;

internal static class TamagochiWalkingPace
{
    internal static bool Crawls(int run)=>run<50;
    internal static bool Sprints(int run,int ability,float speed)=>!Crawls(run) && ability>=650 && speed>=3.15f;
    internal static float CrawlPace(int ability)=>.38f+ability*.003f;

    // Same crawl and mature pace; blend the newly upright walker in over 350 Run points.
    internal static float Evaluate(int run,int ability,bool running)
    {
        float crawl=CrawlPace(ability);
        if(Crawls(run))return crawl;
        float t=Math.Clamp((run-50)/350f,0,1);t=t*t*(3-2*t);
        // A beginner cannot suddenly run like a grown walker either: running is learned over the same 350 points.
        return crawl+((running ? 2.2f : .95f)+ability*.0042f-crawl)*t;
    }
}

internal static class EggImpact
{
    internal static bool Breaks(bool thrown,float normalSpeed)=>thrown && float.IsFinite(normalSpeed) && normalSpeed>=1.5f;
}
