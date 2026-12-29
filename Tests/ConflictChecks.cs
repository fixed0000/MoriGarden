using System;
using System.Linq;
using Mori;

// G.8: the pure rules of conflicts. Nothing here needs a scene.
internal static class ConflictChecks
{
    private static PetState Pet(int kindness=0,int carefree=0,int energetic=0,int bold=0)=>new()
    {Fullness=80,Energy=80,Joy=60,Fun=40,SocialNeed=50,Aggressiveness=bold,Personality=new(){Kindness=kindness,Carefree=carefree,Energetic=energetic}};
    private static PetState Root(PetState self,PetState other,int score,bool met=true)
    {
        self.GardenEggs.Add(new(){Id="other",Tamagochi=other});
        var link=self.SocialLink("main","other",true)!;link.Met=link.Introduced=met;
        link.SetScoreFrom("main",score);link.SetScoreFrom("other",score);
        return self;
    }
    internal static void Run(Action<bool,string> check)
    {
        PetState hot=Pet(-80,-70,20,70),calm=Pet(70,80),timid=Pet(20,0,-90,-60),plain=Pet();
        check(TamagochiConflictPolicy.Temper(hot).Irritable>.8f && TamagochiConflictPolicy.Temper(calm).Irritable<.1f && TamagochiConflictPolicy.Temper(timid).Timid>.6f,"Character decides the temper");

        // Probability: character, mood and this very relationship; never certain, never without an acquaintance.
        float Chance(PetState self,TamagochiConflictCause cause,int score=0,bool met=true)=>TamagochiConflictPolicy.Chance(Root(self,Pet(),score,met),cause,"main",self,"other");
        foreach(var cause in Enum.GetValues<TamagochiConflictCause>().Where(c=>c is not (TamagochiConflictCause.BadMood or TamagochiConflictCause.OldGrudge)))
        {
            float hotChance=Chance(Pet(-80,-70,20,70),cause),calmChance=Chance(Pet(70,80),cause),plainChance=Chance(Pet(),cause);
            check(hotChance>plainChance && plainChance>calmChance && hotChance<=.75f && plainChance<.6f,$"{cause}: irritable > ordinary > calm, never certain");
        }
        check(Chance(Pet(),TamagochiConflictCause.Bump)<.15f,"An ordinary bump nearly always passes without a word");
        check(Chance(Pet(),TamagochiConflictCause.TakingItem,80)<Chance(Pet(),TamagochiConflictCause.TakingItem) && Chance(Pet(),TamagochiConflictCause.TakingItem,-30)>Chance(Pet(),TamagochiConflictCause.TakingItem),"Friends forgive, rivals do not");
        check(Chance(Pet(),TamagochiConflictCause.TakingItem,0,false)==0,"Strangers have no quarrels");
        check(Chance(Pet(),TamagochiConflictCause.BadMood)==0 && Chance(Pet(),TamagochiConflictCause.OldGrudge,20)==0 && Chance(Pet(),TamagochiConflictCause.OldGrudge,-30)>0,"A bad day or a grudge has to exist first");
        var grumpy=Pet();grumpy.Mood.React(TamagochiEmotion.Frustrated,.7f,30,"check",60);
        check(TamagochiConflictPolicy.InBadMood(grumpy) && Chance(grumpy,TamagochiConflictCause.TakingItem)>Chance(Pet(),TamagochiConflictCause.TakingItem),"A bad mood makes it more likely");
        var hungry=Pet();hungry.Fullness=1;var tired=Pet();tired.Energy=10;
        check(Chance(hungry,TamagochiConflictCause.TakingItem)==0 && Chance(tired,TamagochiConflictCause.TakingItem)==0,"Needs come before quarrels");
        check(TamagochiConflictPolicy.WantsItem(new PetState{Fun=90})==0 && TamagochiConflictPolicy.WantsItem(Pet(80))<TamagochiConflictPolicy.WantsItem(Pet(-80,0,0,60)),"A contented or kind Pet leaves other Pets' toys alone");

        check(!TamagochiConflictPolicy.WantsPeace(Pet()) && TamagochiConflictPolicy.WantsPeace(new PetState{Fullness=80,Energy=80,Joy=60,Fun=40,SocialNeed=10}),"Company is too much only for a Pet that has had enough of it");

        // Replies follow the character and the whole course is one plan.
        TamagochiConflictReply[] Replies(PetState self)
        {
            var root=Root(Pet(),self,0);var random=new Random(11);
            return Enumerable.Range(0,400).Select(_=>TamagochiConflictPolicy.Plan(root,TamagochiConflictCause.TakingItem,"main",root,"other",self,random).Reply).ToArray();
        }
        int Count(TamagochiConflictReply[] all,TamagochiConflictReply r)=>all.Count(x=>x==r);
        var a=Replies(hot);var b=Replies(calm);var c=Replies(timid);
        check(Count(a,TamagochiConflictReply.Retort)>200 && Count(b,TamagochiConflictReply.TurnAway)>200 && Count(c,TamagochiConflictReply.Retreat)>200,"Irritable Pets retort, calm ones leave, timid ones retreat");
        check(new[]{a,b,c}.All(r=>r.Distinct().Count()>=3),"No character is a machine with one answer");
        bool plansOk=true,fluster=false;
        foreach(var reply in Enum.GetValues<TamagochiConflictReply>())for(int seed=0;seed<60;seed++)
        {
            var one=TamagochiConflictPolicy.Plan(TamagochiConflictCause.SameToy,reply,hot,timid,new Random(seed));
            var two=TamagochiConflictPolicy.Plan(TamagochiConflictCause.SameToy,reply,hot,timid,new Random(seed));
            plansOk&=one.Offended.SequenceEqual(two.Offended) && one.Offender.SequenceEqual(two.Offender) && one.Seconds is >2 and <16 &&
                one.ExchangeSeconds>0 && one.ExchangeSeconds<=one.Seconds+.001f && (one.Offender.Count==0)==(reply==TamagochiConflictReply.Ignore) &&
                one.Mutual==(reply==TamagochiConflictReply.Retort) && (reply is not (TamagochiConflictReply.TurnAway or TamagochiConflictReply.Retreat) || one.Offender[^1].Gesture==TamagochiConflictGesture.Leave);
            fluster|=one.Offender.Any(x=>x.Gesture==TamagochiConflictGesture.Flustered);
        }
        check(plansOk,"Every plan is short, complete and repeatable from its draw");
        check(fluster,"A timid Pet can lose its head");

        // Consequences.
        var effect=TamagochiConflictPolicy.Effect(TamagochiConflictCause.TakingItem,TamagochiConflictReply.Retort,plain,true);
        check(effect.Relationship<0 && effect.Relationship<TamagochiConflictPolicy.Effect(TamagochiConflictCause.Bump,TamagochiConflictReply.TurnAway,plain,true).Relationship,"Cause and reply decide how much it hurts");
        check(TamagochiConflictPolicy.Effect(TamagochiConflictCause.TakingItem,TamagochiConflictReply.Retort,hot,true).Relationship<TamagochiConflictPolicy.Effect(TamagochiConflictCause.TakingItem,TamagochiConflictReply.Retort,calm,true).Relationship,"Character decides how much it hurts");
        check(TamagochiConflictPolicy.Effect(TamagochiConflictCause.TakingItem,TamagochiConflictReply.Ignore,plain,false)==TamagochiConflictEffect.None,"Whoever ignored it takes nothing along");
        check(TamagochiConflictPolicy.Effect(TamagochiConflictCause.Bump,TamagochiConflictReply.Retreat,timid,false) is {Fear:>0,Frustration:0},"A retreating Pet is afraid, not angry");
        var first=Pet();var second=Pet();var root2=Root(first,second,-33);
        for(int i=0;i<30;i++){first.History.Advance(700);second.History.Advance(700);TamagochiSocial.Quarrelled(root2,"main",first,"other",second,TamagochiConflictCause.TakingItem,TamagochiConflictReply.Retort,"garden","q"+i);}
        check(root2.SocialLink("main","other",false)!.ScoreFrom("main")==TamagochiConflictPolicy.RelationshipFloor,"Quarrels alone never make enemies");
        check(first.Joy>=0 && first.Mood.Snapshot.DominantEmotion==TamagochiEmotion.Frustrated,"The mood suffers");
        for(int i=0;i<200;i++)first.Mood.Advance(.1f,false);
        check(first.Mood.Snapshot.DominantEmotion!=TamagochiEmotion.Frustrated,"The frown fades by itself");
        int score=root2.SocialLink("main","other",false)!.ScoreFrom("main");
        check(TamagochiSocial.Quarrelled(root2,"main",first,"other",second,TamagochiConflictCause.TakingItem,TamagochiConflictReply.Retort,"garden","q29")==null && root2.SocialLink("main","other",false)!.ScoreFrom("main")==score,"One conflict is counted once");

        // Memory changes later choices and fades.
        var x=Pet();var y=Pet();var root3=Root(x,y,20);
        float welcome=TamagochiSocialPartnerScorer.Evaluate(root3,"main",x,"other").PartnerWeight;
        check(TamagochiSocialReactions.AvoidanceProbability(root3,"main",x,"other")==0,"Friends do not avoid each other");
        TamagochiSocial.Quarrelled(root3,"main",x,"other",y,TamagochiConflictCause.TakingItem,TamagochiConflictReply.Retort,"garden","only");
        float bias=x.History.QuarrelBias("other");
        check(bias<-.05f && TamagochiSocialPartnerScorer.Evaluate(root3,"main",x,"other").PartnerWeight<welcome,"The partner is less welcome after a quarrel");
        check(TamagochiSocialReactions.AvoidanceProbability(root3,"main",x,"other")>0 && x.History.QuarrelBias("somebody")==0,"Only this pair keeps apart for a while");
        x.History.Advance(5400);
        check(x.History.QuarrelBias("other")>bias*.1f && TamagochiSocialReactions.AvoidanceProbability(root3,"main",x,"other")==0,"Later they meet as before");

        // Recovery.
        var memory=new TamagochiConflictMemory();memory.Clock(100);
        check(memory.FirstTime("toy",20) && !memory.FirstTime("toy",20),"One occasion is judged once");
        memory.Clock(130);check(memory.FirstTime("toy",20),"Much later it is a new occasion");
        var p=Pet();var q=Pet();
        check(memory.Recovery("p",p,"q",q)==0,"No recovery without a quarrel");
        memory.Rest("p","q",TamagochiConflictPolicy.MutualRecovery,TamagochiConflictPolicy.ActorRecovery);
        check(memory.Recovery("p",p,"q",q)>500 && memory.Recovery("q",q,"r",Pet()) is >0 and <=TamagochiConflictPolicy.ActorRecovery,"The pair rests long, each Pet a little");
        memory.Clock(130+TamagochiConflictPolicy.MutualRecovery+1);check(memory.Recovery("p",p,"q",q)==0,"The recovery ends");
        memory.Refused("p","q");memory.Refused("p","q");check(memory.Refusals("p","q")==2 && memory.Refusals("q","p")==0,"Refusals are counted in their direction");
        memory.Clock(130+TamagochiConflictPolicy.MutualRecovery+2+TamagochiConflictPolicy.PesterWindow);check(memory.Refusals("p","q")==0,"Old refusals are forgotten");
        check(new TamagochiConflictMemory().Recovery("main",Root(Remembering("other"),Pet(),0),"other",Pet())>0,"The saved memory keeps the recovery after loading");
        static PetState Remembering(string peer)
        {var s=Pet();s.History.Record(TamagochiMemoryKind.Unpleasant,TamagochiConflictPolicy.QuarrelSource,"garden","Quarrelled.",-.4f,.55f,new[]{peer});return s;}
    }
}
