using System;
using System.Linq;
using System.Text.Json;
using Mori;

internal static class TamagochiCompanionWalkChecks
{
    internal static void Run(Action<bool,string> check)
    {
        PetState Pet()=>new(){Energy=80,Fullness=80,SocialNeed=70,Joy=60,Personality=new(),PersonalitySchemaVersion=1};
        var root=Pet();var peer=Pet();var policy=new TamagochiCompanionWalkPolicy();policy.Clock(100);
        check(!policy.Available(root,"main",root,"peer",peer,1.3f) && root.SocialLinks.Count==0,"Walk requires real prior introduction without creating a relationship");
        var link=root.SocialLink("main","peer",true)!;link.Met=link.Introduced=true;
        check(policy.Available(root,"main",root,"peer",peer,1.3f),"Walk familiar available pair consents");
        link.SetScoreFrom("peer",-1);check(!policy.Available(root,"main",root,"peer",peer,1.3f),"Walk respects reverse directional dislike");link.SetScoreFrom("peer",0);
        peer.Energy=39;check(!policy.Available(root,"main",root,"peer",peer,1.3f),"Walk tired recipient declines");peer.Energy=80;
        root.Fullness=3;check(!policy.Available(root,"main",root,"peer",peer,1.3f),"Walk critical hunger blocks consent");root.Fullness=80;
        check(!policy.Available(root,"main",root,"peer",peer,5),"Walk distant partner unavailable");
        string original=JsonSerializer.Serialize(new{root.History,root.SocialLinks,root.Personality,root.Joy,root.ActivityHabits,root.LearnedPreferences});
        float before=root.SocialNeed;policy.End("main","peer",false);
        check(root.SocialNeed==before && !policy.Available(root,"peer",peer,"main",root,1.3f),"Walk cancellation gives no relief and unordered pair cooldown");
        policy.Clock(121);check(policy.Available(root,"main",root,"peer",peer,1.3f),"Walk retry allowed after short runtime cancellation cooldown");
        policy.End("main","peer",true,root,peer);
        check(root.SocialNeed==before-4 && peer.SocialNeed==66 && root.SocialSelection.LastCompletedPartner=="peer","Walk successful completion gives only intended contact and recent-partner marker");
        check(original==JsonSerializer.Serialize(new{root.History,root.SocialLinks,root.Personality,root.Joy,root.ActivityHabits,root.LearnedPreferences}),"Walk completion preserves memory, relationship, innate traits, Joy and learning");
        policy.Clock(200);check(!policy.Available(root,"main",root,"peer",peer,1.3f),"Walk pair cooldown outlasts actor cooldown");policy.Clock(362);
        check(policy.Available(root,"main",root,"peer",peer,1.3f),"Walk repeat eventually becomes eligible");
        var random=new Random(18);int walks=Enumerable.Range(0,1000).Count(_=>TamagochiCompanionWalkPolicy.PreferWalk(random,true));
        check(walks is >330 and <470 && TamagochiCompanionWalkPolicy.PreferWalk(random,false),"Walk and greeting both remain possible with 40/60 choice");
        check(!JsonSerializer.Serialize(root).Contains("CompanionWalk"),"Walk runtime data is absent from saved PetState");
    }
}
