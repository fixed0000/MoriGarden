using System;
using System.IO;
using System.Text.Json;
using Mori;

internal static class SocialReactionChecks
{
    private sealed class Draw(double value):Random {public override double NextDouble()=>value;}
    internal static void Run(Action<bool,string> check)
    {
        var root=new PetState{GardenEggs=new()};var a=new PetState{GardenEggs=new(),Energy=85,Fullness=85,SocialNeed=70,Joy=70};
        var b=new PetState{GardenEggs=new(),Energy=85,Fullness=85,SocialNeed=70,Joy=70};
        a.EnsurePersonality();b.EnsurePersonality();a.Personality!.Solitude=b.Personality!.Solitude=0;
        var link=root.SocialLink("main","peer",true)!;link.Met=link.Introduced=true;link.SetScoreFrom("main",60);link.SetScoreFrom("peer",0);
        var policy=new TamagochiSocialReactions();
        check(TamagochiSocialReactions.Evaluate(root,"peer","main",a,true).Response==SocialResponse.Friendly && TamagochiSocialReactions.Evaluate(root,"main","peer",b,true).Response==SocialResponse.Accept,"welcome follows each participant's own directional relationship");
        var neutral=TamagochiSocialReactions.Evaluate(root,"main","peer",b,true);
        b.History.Record(TamagochiMemoryKind.Pleasant,"real-contact","garden","A positive encounter",.8f,.8f,new[]{"main"});
        check(TamagochiSocialReactions.Evaluate(root,"main","peer",b,true).Probability>neutral.Probability,"real positive partner memory increases receiver willingness");
        string before=JsonSerializer.Serialize(new{root.SocialLinks,pa=a.Personality,pb=b.Personality,ha=a.History,hb=b.History});
        var ticket=policy.Invite(root,"main",a,"peer",b,true,true,new Draw(0),new Draw(0));
        check(ticket!=null && policy.RecipientResponded,"friendly consent occurs before an executor starts");
        check(policy.Invite(root,"main",a,"peer",b,true,true,new Draw(0),new Draw(0))==null,"same pair cannot spam invitations across different activity modes");
        check(!policy.Complete(ticket!,root,"main","peer") && before==JsonSerializer.Serialize(new{root.SocialLinks,pa=a.Personality,pb=b.Personality,ha=a.History,hb=b.History}),"ordinary friendly completion does not add a second friendship reward");
        root.GardenSeconds=301;b.Energy=45;
        check(policy.Invite(root,"main",a,"peer",b,true,true,new Draw(0),new Draw(0))==null && policy.RecipientResponded && policy.LastReception!.Reason=="Needs food or rest","tired recipient makes a genuine pre-start refusal");
        b.Energy=85;b.Personality!.Solitude=100;b.SocialNeed=35;
        check(TamagochiSocialReactions.Evaluate(root,"main","peer",b,true).Response==SocialResponse.Refusal,"solitude and low social need can cause refusal");
        b.Personality.Solitude=0;b.SocialNeed=70;
        b.Mood.React(TamagochiEmotion.Afraid,.8f,4,"test-fright",80);
        check(TamagochiSocialReactions.Evaluate(root,"main","peer",b,true).Response==SocialResponse.Refusal,"strong current fear suppresses invitations");b.AdvanceCurrentState(5,false);
        check(TamagochiSocialReactions.Evaluate(root,"main","peer",b,false).Response==SocialResponse.Refusal,"protected recipient is never interrupted");
        link.SetScoreFrom("main",-10);link.SetScoreFrom("peer",-6);root.GardenSeconds=602;
        check(TamagochiSocialReactions.AvoidanceProbability(root,"main",a,"peer")>0,"negative directional relationship permits occasional avoidance");
        link.SetScoreFrom("peer",20);
        check(TamagochiSocialReactions.AvoidanceProbability(root,"peer",b,"main")==0,"neutral/positive reverse relationship does not copy the other Tamagochi's avoidance");
        link.SetScoreFrom("peer",-6);
        ticket=policy.Invite(root,"main",a,"peer",b,true,true,new Draw(0),new Draw(0));
        check(ticket is {Reconciliation:true} && link.ScoreFrom("main")==-10 && link.ScoreFrom("peer")==-6,"mutual reconciliation permission alone does not improve friendship");
        check(policy.Complete(ticket!,root,"main","peer") && link.ScoreFrom("main")==-9 && link.ScoreFrom("peer")==-5,"successful reconciliation adds only one point in each negative direction");
        check(!policy.Complete(ticket!,root,"main","peer") && link.ScoreFrom("main")==-9,"duplicate completion cannot reward twice");
        root.GardenSeconds=903;ticket=policy.Invite(root,"main",a,"peer",b,true,true,new Draw(0),new Draw(0));
        check(ticket!=null && link.ScoreFrom("main")==-9,"cancelled or unfinished accepted invitation gives no relationship reward");
        root.GardenSeconds=1204;link.SetScoreFrom("peer",-60);
        check(policy.Invite(root,"main",a,"peer",b,true,true,new Draw(0),new Draw(0))==null,"strongly negative receiver never automatically reconciles");
        link.SetScoreFrom("peer",-5);root.GardenSeconds=1505;
        check(policy.Invite(root,"main",a,"peer",b,true,true,new Draw(.99),new Draw(0))==null && !policy.RecipientResponded,"cautious attempts are rare; deciding not to ask is not a recipient refusal");
        string dir=Path.Combine(Path.GetTempPath(),"MoriSocialReaction-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        try
        {
            root.GardenEggs.Add(new GardenEggState{Id="peer",Hatched=true,Tamagochi=b});string path=Path.Combine(dir,"pet.json");SaveStore.Save(path,root);
            var saved=SaveStore.Load(path,out _);var relation=saved.SocialLink("main","peer",false)!;
            check(relation.ScoreFrom("main")==-9 && relation.ScoreFrom("peer")==-5,"canonical save/load preserves exact directional reconciliation scores");
            string json=File.ReadAllText(path);check(!json.Contains("SocialContactPermission") && !json.Contains("LastReception") && !json.Contains("RecipientResponded"),"consent and reaction cooldowns remain runtime-only; no save schema change");
        }
        finally{Directory.Delete(dir,true);}
        root.GardenSeconds=1806;link.SetScoreFrom("main",40);link.SetScoreFrom("peer",-5);
        ticket=policy.Invite(root,"main",a,"peer",b,true,true,new Draw(0),new Draw(0));
        check(ticket!=null && policy.Complete(ticket,root,"main","peer") && link.ScoreFrom("main")==40 && link.ScoreFrom("peer")==-4,"asymmetric reconciliation improves only the negative direction");
        root.GardenSeconds=2107;link.SetScoreFrom("peer",0);
        check(policy.Invite(root,"main",a,"peer",b,true,true,new Draw(0),new Draw(.99))==null && policy.RecipientResponded,"same ready profile can decline on a different controlled receiver draw");
        root.GardenSeconds=2408;ticket=policy.Invite(root,"main",a,"peer",b,true,true,new Draw(0),new Draw(0));
        check(ticket!=null,"same profile can accept a later invitation without changing personality");
        check(!policy.Complete(ticket!,root,"main","unrelated"),"completion permission cannot be applied to another pair");
    }
}
