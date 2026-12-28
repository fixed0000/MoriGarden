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
        self.GardenEggs.Add(new(){Id="other",Chao=other});
        var link=self.SocialLink("main","other",true)!;link.Met=link.Introduced=met;
        link.SetScoreFrom("main",score);link.SetScoreFrom("other",score);
        return self;
    }
    internal static void Run(Action<bool,string> check)
    {
        PetState hot=Pet(-80,-70,20,70),calm=Pet(70,80),timid=Pet(20,0,-90,-60),plain=Pet();
        check(ChaoConflictPolicy.Temper(hot).Irritable>.8f && ChaoConflictPolicy.Temper(calm).Irritable<.1f && ChaoConflictPolicy.Temper(timid).Timid>.6f,"Character decides the temper");

        // Probability: character, mood and this very relationship; never certain, never without an acquaintance.
        float Chance(PetState self,ChaoConflictCause cause,int score=0,bool met=true)=>ChaoConflictPolicy.Chance(Root(self,Pet(),score,met),cause,"main",self,"other");
        foreach(var cause in Enum.GetValues<ChaoConflictCause>().Where(c=>c is not (ChaoConflictCause.BadMood or ChaoConflictCause.OldGrudge)))
        {
            float hotChance=Chance(Pet(-80,-70,20,70),cause),calmChance=Chance(Pet(70,80),cause),plainChance=Chance(Pet(),cause);
            check(hotChance>plainChance && plainChance>calmChance && hotChance<=.75f && plainChance<.6f,$"{cause}: irritable > ordinary > calm, never certain");
        }
        check(Chance(Pet(),ChaoConflictCause.Bump)<.15f,"An ordinary bump nearly always passes without a word");
        check(Chance(Pet(),ChaoConflictCause.TakingItem,80)<Chance(Pet(),ChaoConflictCause.TakingItem) && Chance(Pet(),ChaoConflictCause.TakingItem,-30)>Chance(Pet(),ChaoConflictCause.TakingItem),"Friends forgive, rivals do not");
        check(Chance(Pet(),ChaoConflictCause.TakingItem,0,false)==0,"Strangers have no quarrels");
        check(Chance(Pet(),ChaoConflictCause.BadMood)==0 && Chance(Pet(),ChaoConflictCause.OldGrudge,20)==0 && Chance(Pet(),ChaoConflictCause.OldGrudge,-30)>0,"A bad day or a grudge has to exist first");
        var grumpy=Pet();grumpy.Mood.React(ChaoEmotion.Frustrated,.7f,30,"check",60);
        check(ChaoConflictPolicy.InBadMood(grumpy) && Chance(grumpy,ChaoConflictCause.TakingItem)>Chance(Pet(),ChaoConflictCause.TakingItem),"A bad mood makes it more likely");
        var hungry=Pet();hungry.Fullness=1;var tired=Pet();tired.Energy=10;
        check(Chance(hungry,ChaoConflictCause.TakingItem)==0 && Chance(tired,ChaoConflictCause.TakingItem)==0,"Needs come before quarrels");
        check(ChaoConflictPolicy.WantsItem(new PetState{Fun=90})==0 && ChaoConflictPolicy.WantsItem(Pet(80))<ChaoConflictPolicy.WantsItem(Pet(-80,0,0,60)),"A contented or kind Pet leaves other Pets' toys alone");

        check(!ChaoConflictPolicy.WantsPeace(Pet()) && ChaoConflictPolicy.WantsPeace(new PetState{Fullness=80,Energy=80,Joy=60,Fun=40,SocialNeed=10}),"Company is too much only for a Pet that has had enough of it");

        // Replies follow the character and the whole course is one plan.
        ChaoConflictReply[] Replies(PetState self)
        {
            var root=Root(Pet(),self,0);var random=new Random(11);
            return Enumerable.Range(0,400).Select(_=>ChaoConflictPolicy.Plan(root,ChaoConflictCause.TakingItem,"main",root,"other",self,random).Reply).ToArray();
        }
        int Count(ChaoConflictReply[] all,ChaoConflictReply r)=>all.Count(x=>x==r);
        var a=Replies(hot);var b=Replies(calm);var c=Replies(timid);
        check(Count(a,ChaoConflictReply.Retort)>200 && Count(b,ChaoConflictReply.TurnAway)>200 && Count(c,ChaoConflictReply.Retreat)>200,"Irritable Pets retort, calm ones leave, timid ones retreat");
        check(new[]{a,b,c}.All(r=>r.Distinct().Count()>=3),"No character is a machine with one answer");
        bool plansOk=true,fluster=false;
        foreach(var reply in Enum.GetValues<ChaoConflictReply>())for(int seed=0;seed<60;seed++)
        {
            var one=ChaoConflictPolicy.Plan(ChaoConflictCause.SameToy,reply,hot,timid,new Random(seed));
            var two=ChaoConflictPolicy.Plan(ChaoConflictCause.SameToy,reply,hot,timid,new Random(seed));
            plansOk&=one.Offended.SequenceEqual(two.Offended) && one.Offender.SequenceEqual(two.Offender) && one.Seconds is >2 and <16 &&
                one.ExchangeSeconds>0 && one.ExchangeSeconds<=one.Seconds+.001f && (one.Offender.Count==0)==(reply==ChaoConflictReply.Ignore) &&
                one.Mutual==(reply==ChaoConflictReply.Retort) && (reply is not (ChaoConflictReply.TurnAway or ChaoConflictReply.Retreat) || one.Offender[^1].Gesture==ChaoConflictGesture.Leave);
            fluster|=one.Offender.Any(x=>x.Gesture==ChaoConflictGesture.Flustered);
        }
        check(plansOk,"Every plan is short, complete and repeatable from its draw");
        check(fluster,"A timid Pet can lose its head");

        // Consequences.
        var effect=ChaoConflictPolicy.Effect(ChaoConflictCause.TakingItem,ChaoConflictReply.Retort,plain,true);
        check(effect.Relationship<0 && effect.Relationship<ChaoConflictPolicy.Effect(ChaoConflictCause.Bump,ChaoConflictReply.TurnAway,plain,true).Relationship,"Cause and reply decide how much it hurts");
        check(ChaoConflictPolicy.Effect(ChaoConflictCause.TakingItem,ChaoConflictReply.Retort,hot,true).Relationship<ChaoConflictPolicy.Effect(ChaoConflictCause.TakingItem,ChaoConflictReply.Retort,calm,true).Relationship,"Character decides how much it hurts");
        check(ChaoConflictPolicy.Effect(ChaoConflictCause.TakingItem,ChaoConflictReply.Ignore,plain,false)==ChaoConflictEffect.None,"Whoever ignored it takes nothing along");
        check(ChaoConflictPolicy.Effect(ChaoConflictCause.Bump,ChaoConflictReply.Retreat,timid,false) is {Fear:>0,Frustration:0},"A retreating Pet is afraid, not angry");
        var first=Pet();var second=Pet();var root2=Root(first,second,-33);
        for(int i=0;i<30;i++){first.History.Advance(700);second.History.Advance(700);ChaoSocial.Quarrelled(root2,"main",first,"other",second,ChaoConflictCause.TakingItem,ChaoConflictReply.Retort,"garden","q"+i);}
        check(root2.SocialLink("main","other",false)!.ScoreFrom("main")==ChaoConflictPolicy.RelationshipFloor,"Quarrels alone never make enemies");
        check(first.Joy>=0 && first.Mood.Snapshot.DominantEmotion==ChaoEmotion.Frustrated,"The mood suffers");
        for(int i=0;i<200;i++)first.Mood.Advance(.1f,false);
        check(first.Mood.Snapshot.DominantEmotion!=ChaoEmotion.Frustrated,"The frown fades by itself");
        int score=root2.SocialLink("main","other",false)!.ScoreFrom("main");
        check(ChaoSocial.Quarrelled(root2,"main",first,"other",second,ChaoConflictCause.TakingItem,ChaoConflictReply.Retort,"garden","q29")==null && root2.SocialLink("main","other",false)!.ScoreFrom("main")==score,"One conflict is counted once");

        // Memory changes later choices and fades.
        var x=Pet();var y=Pet();var root3=Root(x,y,20);
        float welcome=ChaoSocialPartnerScorer.Evaluate(root3,"main",x,"other").PartnerWeight;
        check(ChaoSocialReactions.AvoidanceProbability(root3,"main",x,"other")==0,"Friends do not avoid each other");
        ChaoSocial.Quarrelled(root3,"main",x,"other",y,ChaoConflictCause.TakingItem,ChaoConflictReply.Retort,"garden","only");
        float bias=x.History.QuarrelBias("other");
        check(bias<-.05f && ChaoSocialPartnerScorer.Evaluate(root3,"main",x,"other").PartnerWeight<welcome,"The partner is less welcome after a quarrel");
        check(ChaoSocialReactions.AvoidanceProbability(root3,"main",x,"other")>0 && x.History.QuarrelBias("somebody")==0,"Only this pair keeps apart for a while");
        x.History.Advance(5400);
        check(x.History.QuarrelBias("other")>bias*.1f && ChaoSocialReactions.AvoidanceProbability(root3,"main",x,"other")==0,"Later they meet as before");

        // Recovery.
        var memory=new ChaoConflictMemory();memory.Clock(100);
        check(memory.FirstTime("toy",20) && !memory.FirstTime("toy",20),"One occasion is judged once");
        memory.Clock(130);check(memory.FirstTime("toy",20),"Much later it is a new occasion");
        var p=Pet();var q=Pet();
        check(memory.Recovery("p",p,"q",q)==0,"No recovery without a quarrel");
        memory.Rest("p","q",ChaoConflictPolicy.MutualRecovery,ChaoConflictPolicy.ActorRecovery);
        check(memory.Recovery("p",p,"q",q)>500 && memory.Recovery("q",q,"r",Pet()) is >0 and <=ChaoConflictPolicy.ActorRecovery,"The pair rests long, each Pet a little");
        memory.Clock(130+ChaoConflictPolicy.MutualRecovery+1);check(memory.Recovery("p",p,"q",q)==0,"The recovery ends");
        memory.Refused("p","q");memory.Refused("p","q");check(memory.Refusals("p","q")==2 && memory.Refusals("q","p")==0,"Refusals are counted in their direction");
        memory.Clock(130+ChaoConflictPolicy.MutualRecovery+2+ChaoConflictPolicy.PesterWindow);check(memory.Refusals("p","q")==0,"Old refusals are forgotten");
        check(new ChaoConflictMemory().Recovery("main",Root(Remembering("other"),Pet(),0),"other",Pet())>0,"The saved memory keeps the recovery after loading");
        static PetState Remembering(string peer)
        {var s=Pet();s.History.Record(ChaoMemoryKind.Unpleasant,ChaoConflictPolicy.QuarrelSource,"garden","Quarrelled.",-.4f,.55f,new[]{peer});return s;}
    }
}
