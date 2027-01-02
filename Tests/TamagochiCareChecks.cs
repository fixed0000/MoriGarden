using System;
using Mori;

internal static class TamagochiCareChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var kind=new PetState { Stage=PetState.Adult,Joy=65,Personality=new(){Kindness=88,Solitude=-70} };
        var irritable=new PetState { Stage=PetState.Adult,Joy=32,Aggressiveness=85,Personality=new(){Kindness=-65,Solitude=87} };
        var child=new PetState { Stage=PetState.Child,Energy=75,Fullness=45 };
        var root=new PetState();
        root.GardenEggs.Add(new() { Id="child",ParentIds=new[]{"main","other"},Tamagochi=child,Hatched=true });
        check(TamagochiCarePolicy.Parent(root,"main","child") && !TamagochiCarePolicy.Parent(root,"friend","child"),"Care reads the child's stable parent IDs");
        check(TamagochiCarePolicy.Initiative(kind,true,0)>TamagochiCarePolicy.Initiative(kind,false,0) &&
            TamagochiCarePolicy.Initiative(kind,false,0)>TamagochiCarePolicy.Initiative(irritable,false,0) &&
            TamagochiCarePolicy.Initiative(irritable,false,0)>0,"Care is favored by kinship and kindness without a hard temperament ban");
        float neutral=TamagochiCarePolicy.Initiative(kind,false,0);
        kind.AlignmentValue=-90;
        check(TamagochiCarePolicy.Initiative(kind,false,0)==neutral,"Dark alignment does not change care admission");
        check(TamagochiCarePolicy.Consent(child,true,true,10,TamagochiCareKind.Walk)>
            TamagochiCarePolicy.Consent(child,false,true,10,TamagochiCareKind.Walk) &&
            TamagochiCarePolicy.Consent(child,false,true,45,TamagochiCareKind.Walk)>
            TamagochiCarePolicy.Consent(child,false,true,0,TamagochiCareKind.Walk),"The child responds independently to trust and kinship");
        check(TamagochiCarePolicy.Consent(child,false,true,-70,TamagochiCareKind.Walk)==0,"A strongly distrusted non-parent can be refused");
        check(TamagochiCarePolicy.Ready(child),"A normally hungry child can be helped");
        child.Fullness=3;
        check(!TamagochiCarePolicy.Ready(child),"Critical hunger does not admit an optional session");
        child.Fullness=75;child.Energy=4;
        check(!TamagochiCarePolicy.Ready(child),"Critical fatigue does not admit an optional session");
        child.Energy=75;
        child.Mood.React(TamagochiEmotion.Afraid,.8f,12,"alarm",95);
        child.Mood.Soothe(.18f);
        check(Math.Abs(child.Mood.Snapshot.EmotionIntensity-.62f)<.001f,"Comfort reduces an existing reaction gradually");
        check(TamagochiSocial.SpentTimeTogether(root,TamagochiSocialActivity.Care,
            new[]{("main",kind),("child",child)},"care-comfort","garden","a9") &&
            !TamagochiSocial.SpentTimeTogether(root,TamagochiSocialActivity.Care,
            new[]{("main",kind),("child",child)},"care-comfort","garden","a9") &&
            root.SocialLink("main","child")!.ScoreFrom("child")==2,"Care changes trust once through the shared social ledger");
    }
}
