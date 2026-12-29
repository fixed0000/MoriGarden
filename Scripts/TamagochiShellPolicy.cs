using System;

namespace Mori;

// MoriGarden rules, not reconstructed SA2B hat prerequisites.
public static class TamagochiShellPolicy
{
    public const int DefaultMinimumIntelligence=30;
    public const double DefaultRemovalWindow=3*60*60;
    public static double WearChance(PetState pet,int minimumIntelligence=DefaultMinimumIntelligence)
    {
        if(!pet.CanAct || pet.Intelligence<minimumIntelligence)return 0;
        var p=TamagochiPersonalityActivityWeights.Normalize(pet.Personality);
        var option=new TamagochiOption("Wear shell",null,TamagochiFeasibility.Routine,"Intelligence threshold met",0);
        return TamagochiDecisionEngine.Probability(option,.50+.16*p.Curious+.10*p.Carefree+.06*p.Fickle+(pet.Joy-50)*.0015,.15,.85);
    }
    public static bool CanRemove(EggShellHalfState half,double now,double window=DefaultRemovalWindow) =>
        half.OwnerId!=null && half.WornAtSeconds is {} at && double.IsFinite(now) && double.IsFinite(window) && window>0 && now>=at && now-at<window;
}
