using System;
using Mori;

internal static class TagChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var p=new PetState{Fullness=80,Energy=80,Joy=60,Fun=30,SocialNeed=60};
        float chance=ChaoTagPolicy.Willingness(p);
        check(ChaoTagPolicy.Ready(p),"Tag permits rested Pets");
        p.SocialNeed=0;
        check(!ChaoTagPolicy.Ready(p),"Satisfied social need excludes Tag");
        p.SocialNeed=60;
        p.Energy=20;
        check(!ChaoTagPolicy.Ready(p) && ChaoTagPolicy.Willingness(p)<chance,"Tag fatigue gate");
        p.Energy=80;p.Fun=98;
        check(!ChaoTagPolicy.Ready(p) && ChaoTagPolicy.Willingness(p)<chance,"Tag interest gate");
        check(!ChaoTagPolicy.CanTouch(.4f,.1f,true) && !ChaoTagPolicy.CanTouch(.4f,2,false)
            && !ChaoTagPolicy.CanTouch(1,2,true) && ChaoTagPolicy.CanTouch(.4f,2,true),"Tag requires separation, grace and actual contact");
        p.Physiology.PlayTag(8);
        check(p.Energy<80 && p.SocialNeed<60 && p.Fun==100 && p.Physiology.Steps==0,"Tag effects do not advance physiology clock");
    }
}
