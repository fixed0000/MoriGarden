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
        var kinds=Enum.GetValues<TamagochiSocialActivityKind>();float W(PetState p,TamagochiSocialActivityKind k)=>TamagochiSocialActivityChoice.Evaluate(p,kinds).Single(s=>s.Kind==k).Weight;
        check(W(active,TamagochiSocialActivityKind.Walk)>W(calm,TamagochiSocialActivityKind.Walk) && W(calm,TamagochiSocialActivityKind.Rest)>W(active,TamagochiSocialActivityKind.Rest),"Energetic changes actual social subtype weights toward walking versus quiet rest");
        check(W(social,TamagochiSocialActivityKind.Greeting)>W(alone,TamagochiSocialActivityKind.Greeting),"Chatty and Solitude influence greeting preference without forbidding it");
        check(TamagochiWanderPause.Duration(calm,.5)>TamagochiWanderPause.Duration(active,.5),"calm Wander stops last longer without modifying movement speed");
        check(TamagochiWanderPause.Interval(calm,.5)<TamagochiWanderPause.Interval(active,.5),"calm Tamagochi can stop somewhat more often at reached goals");
        check(TamagochiObservationPolicy.Probability(calm)>TamagochiObservationPolicy.Probability(active),"calm Tamagochi are somewhat more likely to inspect their surroundings");
        int activeWalk=0,calmWalk=0,activeRest=0,calmRest=0;
        for(int i=0;i<600;i++)
        {
            var a=TamagochiSocialActivityChoice.Order(active,kinds,new Random(i+402))[0];var b=TamagochiSocialActivityChoice.Order(calm,kinds,new Random(i+402))[0];
            if(a==TamagochiSocialActivityKind.Walk)activeWalk++;if(b==TamagochiSocialActivityKind.Walk)calmWalk++;
            if(a==TamagochiSocialActivityKind.Rest)activeRest++;if(b==TamagochiSocialActivityKind.Rest)calmRest++;
        }
        check(activeWalk>calmWalk && calmRest>activeRest && activeRest>0 && calmWalk>0,$"600 independent choices: active walk/rest {activeWalk}/{activeRest}, calm {calmWalk}/{calmRest}; alternatives survive");
        check(TamagochiSocialActivityChoice.Order(calm,new[]{TamagochiSocialActivityKind.Greeting},new Random(1)).SequenceEqual(new[]{TamagochiSocialActivityKind.Greeting}),"unavailable social subtypes cannot be selected");
        active.Personality!.Fickle=100;active.SocialSelection.Select(active,"main",active,new[]{new SocialPartnerCandidate("peer",1)},"CompanionWalk");
        check(W(active,TamagochiSocialActivityKind.Walk)<TamagochiSocialActivityChoice.Evaluate(Profile(100,0,0),kinds).Single(s=>s.Kind==TamagochiSocialActivityKind.Walk).Weight,"Fickle mildly discounts the most recently attempted subtype");
        var pause=new TamagochiWanderPause();pause.Step(calm,"main",false,1);check(pause.Step(calm,"main",true,2),"arrival can begin a bounded individual Wander stop");
        check(!pause.Step(calm,"main",true,4) && pause.Stops==1,"stop expires and cannot restart indefinitely at the same point");
        var available=Enum.GetValues<TamagochiActivity>().Select(k=>new ActivityAvailability(k,true,"Available",0,ActivityInterruptibility.LongOptional,1)).ToArray();
        int sociable=0,solitary=0;for(int i=0;i<400;i++)
        {if(new TamagochiActivityCoordinator(new Random(i)).Choose(social,available)==TamagochiActivity.Socialize)sociable++;if(new TamagochiActivityCoordinator(new Random(i)).Choose(alone,available)==TamagochiActivity.Socialize)solitary++;}
        check(sociable>solitary && solitary>0,$"existing coordinator retains social contrast without absolute isolation: {sociable} vs {solitary}/400");
        alone.Fullness=5;check(new TamagochiActivityCoordinator(new Random(1)).Choose(alone,available)==TamagochiActivity.Eat,"critical hunger still wins over individuality");
        alone.Fullness=95;alone.Energy=5;check(new TamagochiActivityCoordinator(new Random(1)).Choose(alone,available)==TamagochiActivity.Sleep,"critical fatigue still wins over individuality");
        var protectedChoice=new TamagochiActivityCoordinator(new Random(1));protectedChoice.Adopt(TamagochiActivity.Play,"protected play",ActivityInterruptibility.Atomic);
        check(protectedChoice.Choose(alone,available)==TamagochiActivity.Play,"individuality cannot interrupt a protected existing executor");
        active.EnsureStatisticsTree();string before=JsonSerializer.Serialize(active);TamagochiSocialActivityChoice.Order(active,kinds,new Random(55));TamagochiWanderPause.Duration(active,.5);
        check(JsonSerializer.Serialize(active)==before,"new individual choice reads never mutate saved preferences, traits or statistics");
    }
}
