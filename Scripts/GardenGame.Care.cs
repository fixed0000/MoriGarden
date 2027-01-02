using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Pet=Mori.TamagochiIntroductions.Candidate;

namespace Mori;

public partial class GardenGame
{
    private static (Pet Adult,Pet Child) CareRoles(Pet a,Pet b)=>a.Pet.Grown ? (a,b) : (b,a);
    private bool CarePair(Pet initiator,Pet peer)
    {
        if(!LivingGarden || initiator.Actor==peer.Actor || initiator.Pet.Grown==peer.Pet.Grown ||
            !TamagochiCarePolicy.Ready(initiator.Pet) || !TamagochiCarePolicy.Ready(peer.Pet) ||
            !care.Ready(initiator.Id) || !care.Ready(peer.Id) ||
            SharedSessions.For(peer.Id)!=null || SharedSessions.For(initiator.Id)!=null ||
            initiator.Actor.Position.DistanceTo(peer.Actor.Position) is <.55f or >TamagochiCarePolicy.Range)return false;
        var (adult,child)=CareRoles(initiator,peer);
        var link=pet.SocialLink(adult.Id,child.Id,false);
        return initiator.Pet.Grown || link?.Met==true || TamagochiCarePolicy.Parent(pet,adult.Id,child.Id);
    }

    private int careProbes,careFree,careOptions,careOffers;
    private string careAdmission="";

    private bool TryCare(Pet initiator,IEnumerable<Pet> candidates)
    {
        careProbes++;
        care.Clock(pet.GardenSeconds);
        if(!CasualReady(initiator,initiator:true))return false;
        careFree++;
        var area=travel.AreaId(zone);
        bool raining=MeadowWeather.Raining;
        var options=new List<CareOption>();
        foreach(var peer in candidates)
        {
            if(!CarePair(initiator,peer) || !CasualReady(peer) || !TamagochiCasualSocial.Visible(initiator.Actor,peer.Actor))continue;
            var (adult,child)=CareRoles(initiator,peer);
            var relation=pet.SocialLink(adult.Id,child.Id,false);
            float regard=relation?.ScoreFrom(adult.Id) ?? 0;
            bool parent=TamagochiCarePolicy.Parent(pet,adult.Id,child.Id);
            float adultRain=raining ? WeatherTaste.For(adult.Id,adult.Pet).Feeling(area,SkyKind.Rain) : 0;
            float childRain=raining ? WeatherTaste.For(child.Id,child.Pet).Feeling(area,SkyKind.Rain) : 0;
            foreach(var kind in Enum.GetValues<TamagochiCareKind>())
            {
                float need=TamagochiCarePolicy.Need(kind,adult.Pet,child.Pet,adultRain,childRain);
                if(need<=0)continue;
                FruitTree? fruit=null;
                switch(kind)
                {
                    case TamagochiCareKind.Walk when !companionWalk.CanStart(pet,adult,child,true,true,care:true):
                    case TamagochiCareKind.Walk when !parent && (relation?.ScoreFrom(child.Id) ?? 0)<12:
                    case TamagochiCareKind.Rest when !sharedRest.CanStart(pet,adult,child,true,true,care:true):
                    case TamagochiCareKind.Play when !tag.Available(pet,adult,child):
                    case TamagochiCareKind.Shelter when RainCover.Over(child.Actor.Position+Vector3.Up*.34f):
                        continue;
                    case TamagochiCareKind.Food:
                        fruit=FruitSlots().Where(f=>f.HasFruitOnGround && !f.IsHeartFruit && f.Bites<FruitTree.BiteCount &&
                            (!f.IsSpecial || f.Kind==child.Pet.FavoriteFruit) && f.FruitPosition.DistanceTo(adult.Actor.Position)<6 &&
                            activityClaims.Free(f,adult.Actor) && TamagochiPerception.Check(adult.Actor,f.FruitPosition,f).Visible)
                            .OrderBy(f=>f.FruitPosition.DistanceSquaredTo(adult.Actor.Position)).FirstOrDefault();
                        if(fruit==null)continue;
                        break;
                }
                float weight=need*TamagochiCarePolicy.Initiative(adult.Pet,parent,regard)/(1+.22f*adult.Actor.Position.DistanceTo(child.Actor.Position));
                options.Add(new(adult,child,kind,fruit,weight));
            }
        }
        careOptions+=options.Count;
        if(options.Count==0)return false;
        var rng=initiator.Pet.SocialSelection.RandomFor(initiator.Id);
        // Other social subtypes continue to compete after the social coordinator's single decision.
        float total=options.Sum(c=>c.Weight);
        double sample=rng.NextDouble()*(total+.45f);
        if(sample>=total)return false;
        var pick=TamagochiDecisionEngine.PickRelative(options,o=>o.Weight,()=>sample/total,total);
        if(pick!=null)careOffers++;
        if(pick==null || !BeginCare(pick.Adult,pick.Child,pick.Kind,pick.Fruit,
            initiator.Id==pick.Adult.Id ? 0 : pick.Adult.Pet.SocialSelection.RandomFor(pick.Adult.Id).NextDouble(),
            pick.Child.Pet.SocialSelection.RandomFor(pick.Child.Id).NextDouble()))return false;
        if(initiator.Id==pick.Child.Id)care.ChildRequests++;
        return true;
    }

    private sealed record CareOption(Pet Adult,Pet Child,TamagochiCareKind Kind,FruitTree? Fruit,float Weight);

    private bool BeginCare(Pet adult,Pet child,TamagochiCareKind kind,FruitTree? fruit,double offerRoll,double replyRoll)
    {
        careAdmission="pair unavailable";
        if(!CarePair(adult,child))return false;
        careAdmission="adult declined";
        var relation=pet.SocialLink(adult.Id,child.Id,false);
        bool parent=TamagochiCarePolicy.Parent(pet,adult.Id,child.Id);
        if(offerRoll>=TamagochiCarePolicy.Initiative(adult.Pet,parent,relation?.ScoreFrom(adult.Id) ?? 0))
        {care.Delay(adult,child,false);return false;}
        careAdmission="child declined";
        if(replyRoll>=TamagochiCarePolicy.Consent(child.Pet,parent,relation?.Met==true,relation?.ScoreFrom(child.Id) ?? 0,kind))
        {
            care.Decline(adult,child);
            if(replyRoll>.82) socialReactions.ShowDecline(pet,adult,child);
            return false;
        }
        if(LayerOf(adult.Actor) is not {} a || LayerOf(child.Actor) is not {} b)return false;
        careAdmission="executor unavailable: "+kind;
        string area=travel.AreaId(zone);
        // The dedicated pair executor owns food/comfort/shelter. Walk, rest and tag retain their own
        // established shared action and their normal cancellation, recovery and movement phases.
        if(kind is TamagochiCareKind.Walk or TamagochiCareKind.Rest or TamagochiCareKind.Play)
        {
            string id="care-"+Guid.NewGuid().ToString("N");
            var owner=pet;
            void Complete(Pet x,Pet y)=>care.Credit(owner,kind,x,y,area,id);
            bool started=kind switch
            {
                TamagochiCareKind.Walk=>companionWalk.TryStart(pet,adult,child,a.Motion,b.Motion,true,true,onCompleted:Complete,care:true),
                TamagochiCareKind.Rest=>sharedRest.TryStart(pet,adult,child,a.Motion,b.Motion,true,true,onCompleted:Complete,care:true),
                _=>tag.Start(pet,adult,child,a.Motion,b.Motion,Complete)
            };
            if(started)care.Delegated(kind,adult,child);
            return started;
        }
        return care.Start(adult,child,a.Motion,b.Motion,kind,area,world,activityClaims,fruit);
    }
}
