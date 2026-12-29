using System;
using System.Linq;

namespace Mori;

public enum PastimeKind { Dandelion,Somersault,Balance,Exercise }
public enum CallAnswer { Jump,Twirl,Wave,Nuzzle,LookUp,Shrug }

// What a Pet does with itself for a few seconds, and how it greets the player who has called it. Pure rules, no scene.
public static class TamagochiPastimePlan
{
    public static readonly PastimeKind[] All=Enum.GetValues<PastimeKind>();
    public const double First=70,Pause=95,Spread=110;public const float MinimumEnergy=30;
    private static float T(int? value)=>Math.Clamp((value ?? 0)/100f,-1,1);
    public static float Seconds(PastimeKind kind)=>kind switch { PastimeKind.Dandelion=>6.4f,PastimeKind.Somersault=>4.6f,PastimeKind.Balance=>6.2f,_=>7.2f };
    // Everybody may do everything; character only says how often.
    public static float Weight(PastimeKind kind,PetState pet,bool wet)
    {
        var p=pet.Personality;float energetic=T(p?.Energetic),calm=T(p?.Carefree),curious=T(p?.Curious),skill=T(p?.Skillful),alone=T(p?.Solitude);float fresh=Math.Clamp((pet.Energy-30)/50f,.15f,1);
        return kind switch
        {
            PastimeKind.Dandelion=>wet ? 0 : 1+.6f*calm+.4f*curious+.3f*alone,
            PastimeKind.Somersault=>(wet ? .3f : 1)*fresh*(1+.8f*energetic+.2f*T(p?.Naive)),
            PastimeKind.Balance=>.9f*fresh*(1+.6f*skill+.2f*alone),
            _=>.8f*fresh*(1+.6f*energetic+.3f*T(p?.Vitality))
        };
    }
    public static PastimeKind Choose(PetState pet,bool wet,PastimeKind? last,double roll)
    {
        var weights=All.Select(k=>k==last ? 0 : Math.Max(0,Weight(k,pet,wet))).ToArray();float sum=weights.Sum(),at=(float)(roll*sum);
        for(int i=0;i<All.Length;i++){at-=weights[i];if(at<0 && weights[i]>0)return All[i];}
        return All[Array.FindLastIndex(weights,w=>w>0)];
    }
    // The nimble seldom fail: a somersault ends on the feet or on the back.
    public static float SlipChance(PetState pet)=>Math.Clamp(.38f-.28f*T(pet.Personality?.Skillful)-pet.Run/6000f,.06f,.6f);
    public static CallAnswer Answer(PetState pet,double roll,string? caller=null)
    {
        var p=pet.Personality;float energetic=T(p?.Energetic),calm=T(p?.Carefree),alone=T(p?.Solitude),kind=T(p?.Kindness);float bond=pet.BondWith(caller);
        if(bond<25 || pet.WaryOf(caller) || pet.Energy<20)return roll<.5 ? CallAnswer.Shrug : CallAnswer.LookUp;
        (CallAnswer Kind,float Weight)[] list={(CallAnswer.Jump,Math.Max(.05f,(bond-35)/60f*(1+energetic))),(CallAnswer.Twirl,Math.Max(.05f,(bond-40)/80f*(1+calm))),(CallAnswer.Wave,.7f),(CallAnswer.Nuzzle,Math.Max(0,(bond-55)/60f*(1+.6f*kind))),(CallAnswer.LookUp,.35f*(1+Math.Max(0,alone)))};
        float sum=list.Sum(x=>x.Weight),at=(float)(roll*sum);foreach(var (answer,weight) in list){at-=weight;if(at<0)return answer;}return CallAnswer.Wave;
    }
}
