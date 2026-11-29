using System;
using System.Linq;
using Mori;

internal static class SportMotionChecks
{
    internal static void Run(Action<bool,string> check)
    {
        check(SportMotions.All.Select(c=>c.Id).Distinct().Count()==SportMotions.All.Length,"Sport motion identifiers are distinct");
        check(SportMotions.All.All(c=>c.Source.Contains("mNN-Mwmah0k") && c.SourceEnd>c.SourceStart && c.Seconds>0),"Authored motions retain the actual GameCube source and bounded timing");
        check(SportMotions.All.All(c=>c.Status=="Approximate"),"An authored clip is not automatically labelled Verified");
        check(SportMotions.All.All(c=>c.Keys[0].Phase==0 && c.Keys[^1].Phase==1 && c.Keys.Zip(c.Keys.Skip(1)).All(p=>p.First.Phase<p.Second.Phase)),"Every key sequence has ordered initial and final poses");
        bool finite=true;foreach(var clip in SportMotions.All)foreach(float time in Enumerable.Range(0,1000).Select(i=>i*.0031f).Concat(new[]{-1,float.NaN,float.PositiveInfinity}))finite&=clip.At(time).Finite;
        check(finite,"Sampling, seeking and invalid time input never produce non-finite joint transforms");
        check(SportMotions.All.Where(c=>c.Loop).All(c=>c.Keys[0].Pose==c.Keys[^1].Pose && c.At(0)==c.At(c.Seconds)),"Looping sports cycles join without a pose discontinuity");
        check(SportMotions.All.Where(c=>!c.Loop).All(c=>c.At(c.Seconds)==c.At(c.Seconds+100)),"One-shot motions finish and hold their final pose");
        var punch=SportMotions.Find("karate_punch")!;check(punch.Keys.Any(k=>Math.Abs(k.Phase-KarateContact.ImpactSwing)<.0001f),"The authored strike includes the gameplay contact phase");
        var run=SportMotions.Find("race_run_normal")!;var a=run.At(0);var b=run.At(run.Seconds*.5f);
        check(a.LeftFoot.Offset.Z>0 && a.RightFoot.Offset.Z<0 && b.LeftFoot.Offset.Z<0 && b.RightFoot.Offset.Z>0,"The full running cycle exchanges the leading and trailing foot");
        check(SportMotions.Find("race_stop")==null,"Unconfirmed motions have no fabricated reconstruction fallback");
        check(SportMotions.Karate.All(c=>c.Status=="Authored" && c.Source.Length==0 && c.SourceStart==0 && c.SourceEnd==0) && !SportMotions.Karate.Any(c=>SportMotions.All.Contains(c)),"Authored karate moves are labelled as authored and never claim reference footage");
        check(SportMotions.Karate.All(c=>c.Keys[0].Phase==0 && c.Keys[^1].Phase==1 && c.Keys.Zip(c.Keys.Skip(1)).All(p=>p.First.Phase<p.Second.Phase)),"Every authored karate key sequence is ordered");
        bool karateFinite=true;foreach(var clip in SportMotions.Karate)foreach(float time in Enumerable.Range(0,400).Select(i=>i*.0071f).Concat(new[]{-1,float.NaN,float.PositiveInfinity}))karateFinite&=clip.At(time).Finite && clip.At(time).Mirrored().Finite;
        check(karateFinite,"Authored karate poses and their mirrors stay finite for any time");
        string[] strikes={"karate_jab","karate_strike_variant","karate_kick","karate_strong","karate_spin_kick"};
        check(strikes.Distinct().Count()==KarateContact.Moves && Enumerable.Range(0,KarateContact.Moves).All(k=>SportMotions.Find(strikes[k])!.Keys.Any(key=>Math.Abs(key.Phase-KarateContact.ImpactAt(k))<.0001f)),"Each of the five attacks has its own clip with a key at its own contact phase");
        check(Enumerable.Range(0,KarateContact.Moves).All(k=>KarateContact.ImpactAt(k)>=KarateContact.ImpactSwing && KarateContact.Reach(k)<.24f),"No move lands before the jab's contact phase and no reach exceeds the earlier stretched paw");
        var kick=SportMotions.Find("karate_kick")!.At(KarateContact.ImpactAt(2));var punchPose=SportMotions.Find("karate_strike_variant")!.At(KarateContact.ImpactAt(1));
        check(kick.RightFoot.Offset.Y>=.15f && kick.RightFoot.Offset.Z>.4f && punchPose.RightFoot.Offset.Y==0 && punchPose.RightArm.Angles.X<-80,"Kicks extend the foot while paw strikes keep both feet planted");
        var spin=SportMotions.Find("karate_spin_kick")!;check(Math.Abs(spin.At(1).Torso.Y+360)<.01f && spin.Keys.Any(k=>k.Pose.Torso.Y<-170 && k.Pose.Torso.Y>-300),"The spinning kick turns through a full revolution");
        var sit=SportMotions.Find("karate_lose")!.At(1);var meditate=SportMotions.Find("karate_meditate")!.At(0);var idle=SportMotions.Find("karate_idle")!.At(0);
        check(sit.Head.X>20 && sit.Root.Y<-.2f && meditate.LeftArm.Angles.Z>30 && meditate.RightArm.Angles.Z<-30 && Math.Abs(idle.Root.Y)<.05f,"Defeat sits with the head down; meditation sits with the paws pressed together");
    }
}
