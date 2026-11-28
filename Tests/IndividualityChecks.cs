using System;
using System.Linq;
using System.Text.Json;
using Mori;

internal static class IndividualityChecks
{
    internal static void Run(Action<bool,string> check)
    {
        PetState Profile(int energetic,int chatty,int solitude)=>new(){GardenEggs=new(),Energy=85,Fullness=95,Fun=70,SocialNeed=60,PersonalitySchemaVersion=1,Personality=new(){Energetic=energetic,Chatty=chatty,Solitude=solitude}};
        var active=Profile(100,0,0);var calm=Profile(-100,0,0);var social=Profile(0,100,-100);var alone=Profile(0,-100,100);
        var kinds=Enum.GetValues<ChaoSocialActivityKind>();float W(PetState p,ChaoSocialActivityKind k)=>ChaoSocialActivityChoice.Evaluate(p,kinds).Single(s=>s.Kind==k).Weight;
        check(W(active,ChaoSocialActivityKind.Walk)>W(calm,ChaoSocialActivityKind.Walk) && W(calm,ChaoSocialActivityKind.Rest)>W(active,ChaoSocialActivityKind.Rest),"Energetic changes actual social subtype weights toward walking versus quiet rest");
        check(W(social,ChaoSocialActivityKind.Greeting)>W(alone,ChaoSocialActivityKind.Greeting),"Chatty and Solitude influence greeting preference without forbidding it");
        check(ChaoWanderPause.Duration(calm,.5)>ChaoWanderPause.Duration(active,.5),"calm Wander stops last longer without modifying movement speed");
        check(ChaoWanderPause.Interval(calm,.5)<ChaoWanderPause.Interval(active,.5),"calm Chao can stop somewhat more often at reached goals");
        check(ChaoObservationPolicy.Probability(calm)>ChaoObservationPolicy.Probability(active),"calm Chao are somewhat more likely to inspect their surroundings");
        int activeWalk=0,calmWalk=0,activeRest=0,calmRest=0;
        for(int i=0;i<600;i++)
        {
            var a=ChaoSocialActivityChoice.Order(active,kinds,new Random(i+402))[0];var b=ChaoSocialActivityChoice.Order(calm,kinds,new Random(i+402))[0];
            if(a==ChaoSocialActivityKind.Walk)activeWalk++;if(b==ChaoSocialActivityKind.Walk)calmWalk++;
            if(a==ChaoSocialActivityKind.Rest)activeRest++;if(b==ChaoSocialActivityKind.Rest)calmRest++;
        }
        check(activeWalk>calmWalk && calmRest>activeRest && activeRest>0 && calmWalk>0,$"600 independent choices: active walk/rest {activeWalk}/{activeRest}, calm {calmWalk}/{calmRest}; alternatives survive");
        check(ChaoSocialActivityChoice.Order(calm,new[]{ChaoSocialActivityKind.Greeting},new Random(1)).SequenceEqual(new[]{ChaoSocialActivityKind.Greeting}),"unavailable social subtypes cannot be selected");
        active.Personality!.Fickle=100;active.SocialSelection.Select(active,"main",active,new[]{new SocialPartnerCandidate("peer",1)},"CompanionWalk");
        check(W(active,ChaoSocialActivityKind.Walk)<ChaoSocialActivityChoice.Evaluate(Profile(100,0,0),kinds).Single(s=>s.Kind==ChaoSocialActivityKind.Walk).Weight,"Fickle mildly discounts the most recently attempted subtype");
        var pause=new ChaoWanderPause();pause.Step(calm,"main",false,1);check(pause.Step(calm,"main",true,2),"arrival can begin a bounded individual Wander stop");
        check(!pause.Step(calm,"main",true,4) && pause.Stops==1,"stop expires and cannot restart indefinitely at the same point");
        var available=Enum.GetValues<ChaoActivity>().Select(k=>new ActivityAvailability(k,true,"Available",0,ActivityInterruptibility.LongOptional,1)).ToArray();
        int sociable=0,solitary=0;for(int i=0;i<400;i++)
        {if(new ChaoActivityCoordinator(new Random(i)).Choose(social,available)==ChaoActivity.Socialize)sociable++;if(new ChaoActivityCoordinator(new Random(i)).Choose(alone,available)==ChaoActivity.Socialize)solitary++;}
        check(sociable>solitary && solitary>0,$"existing coordinator retains social contrast without absolute isolation: {sociable} vs {solitary}/400");
        alone.Fullness=5;check(new ChaoActivityCoordinator(new Random(1)).Choose(alone,available)==ChaoActivity.Eat,"critical hunger still wins over individuality");
        alone.Fullness=95;alone.Energy=5;check(new ChaoActivityCoordinator(new Random(1)).Choose(alone,available)==ChaoActivity.Sleep,"critical fatigue still wins over individuality");
        var protectedChoice=new ChaoActivityCoordinator(new Random(1));protectedChoice.Adopt(ChaoActivity.Play,"protected play",ActivityInterruptibility.Atomic);
        check(protectedChoice.Choose(alone,available)==ChaoActivity.Play,"individuality cannot interrupt a protected existing executor");
        active.EnsureStatisticsTree();string before=JsonSerializer.Serialize(active);ChaoSocialActivityChoice.Order(active,kinds,new Random(55));ChaoWanderPause.Duration(active,.5);
        check(JsonSerializer.Serialize(active)==before,"new individual choice reads never mutate saved preferences, traits or statistics");
    }
}
