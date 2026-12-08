using System;

namespace Mori;

// MoriGarden rules, not reconstructed SA2B hat prerequisites.
public static class ChaoShellPolicy
{
    public const int DefaultMinimumIntelligence=30;
    public const double DefaultRemovalWindow=3*60*60;
    public static double WearChance(PetState pet,int minimumIntelligence=DefaultMinimumIntelligence)
    {
        if(!pet.CanAct || pet.Intelligence<minimumIntelligence)return 0;
        var p=pet.Personality ?? new ChaoPersonality();
        return Math.Clamp(.50+.16*p.Curious/100.0+.10*p.Carefree/100.0+.06*p.Fickle/100.0+(pet.Joy-50)*.0015,.15,.85);
    }
    public static bool CanRemove(EggShellHalfState half,double now,double window=DefaultRemovalWindow) =>
        half.OwnerId!=null && half.WornAtSeconds is {} at && double.IsFinite(now) && double.IsFinite(window) && window>0 && now>=at && now-at<window;
}
