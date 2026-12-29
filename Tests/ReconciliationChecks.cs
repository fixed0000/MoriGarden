using System;
using System.Linq;
using System.Text.Json;
using Mori;

// G.8A: the pure rules of making up, what it gives back, and saves. Nothing here needs a scene.
internal static class ReconciliationChecks
{
    private static PetState Pet(int kindness=0,int carefree=0,int energetic=0,int bold=0)=>new()
    {Fullness=80,Energy=80,Joy=60,Fun=40,SocialNeed=50,Aggressiveness=bold,Personality=new(){Kindness=kindness,Carefree=carefree,Energetic=energetic}};
    private static readonly Func<PetState> Hot=()=>Pet(-80,-70,20,70),Calm=()=>Pet(70,80),Timid=()=>Pet(20,0,-90,-60);
    private static PetState Root(PetState self,PetState other,int score)
    {
        self.GardenEggs.Add(new(){Id="other",Tamagochi=other});self.GardenSeconds=10000;
        var link=self.SocialLink("main","other",true)!;link.Met=link.Introduced=true;
        link.SetScoreFrom("main",score);link.SetScoreFrom("other",score);
        return self;
    }
    private static int events;
    private static TamagochiRelationship Quarrel(PetState root,PetState other,TamagochiConflictCause cause=TamagochiConflictCause.TakingItem,TamagochiConflictReply reply=TamagochiConflictReply.Retort)
    {TamagochiSocial.Quarrelled(root,"main",root,"other",other,cause,reply,"garden","test-quarrel-"+events++);return root.SocialLink("main","other",false)!;}
    private static (int Asking,int Asked)? Peace(PetState root,PetState other,TamagochiReconciliationReply answer=TamagochiReconciliationReply.Accept)=>
        TamagochiSocial.MadeUp(root,"main",root,"other",other,answer,"garden","test-peace-"+events++);
    private static void Later(PetState root,PetState other,double seconds)
    {root.GardenSeconds+=seconds;foreach(var p in new[]{root,other}){p.History.Advance((float)seconds);for(int i=0;i<150;i++)p.Mood.Advance(.2f,false);}}

    internal static void Run(Action<bool,string> check)
    {
        // An unfinished conflict belongs to the relationship.
        var other=Pet();var root=Root(Pet(),other,30);
        check(root.SocialLink("main","other",false)!.Grievance==null && Peace(root,other)==null,"Without a conflict there is nothing to make up");
        var link=Quarrel(root,other);int lost=30-link.ScoreFrom("main"),lostOther=30-link.ScoreFrom("other");
        check(link.Grievance is {Times:1,Mutual:true,Cause:TamagochiConflictCause.TakingItem} && lost>0 && link.Grievance.Lost(link,"main")==lost && link.Grievance.Lost(link,"other")==lostOther,"A conflict is kept open with what it took from each side");

        // Time, character, relationship, cause and mood decide the wish.
        double Cool(PetState p,float relation=0,TamagochiConflictCause cause=TamagochiConflictCause.TakingItem,bool mutual=true,int times=1)=>
            TamagochiReconciliationPolicy.CoolOff(p,relation,new(){Cause=cause,Mutual=mutual,Times=times});
        check(Cool(Hot())>Cool(Pet())*1.5 && Cool(Pet())>Cool(Calm()),"Touchy Pets sulk longer than easy-going ones");
        check(Cool(Pet(),.7f)<Cool(Pet()) && Cool(Pet(),-.3f)>Cool(Pet()),"Friends come round sooner, rivals later");
        check(Cool(Pet(),0,TamagochiConflictCause.Bump)<Cool(Pet()) && Cool(Pet(),0,TamagochiConflictCause.TakingItem,false)<Cool(Pet()) && Cool(Pet(),0,TamagochiConflictCause.TakingItem,true,3)>Cool(Pet()),"Cause, size and repetition count");
        check(TamagochiReconciliationPolicy.Desire(root,"main",root,"other")==0,"Nobody makes up at once");
        float Wish(Func<PetState> who,int score,double after=1500,Action<PetState,TamagochiRelationship>? change=null)
        {
            var peer=Pet();var r=Root(who(),peer,score);var l=Quarrel(r,peer);l.SetScoreFrom("main",score);Later(r,peer,after);change?.Invoke(r,l);
            return TamagochiReconciliationPolicy.Desire(r,"main",r,"other");
        }
        float plain=Wish(()=>Pet(),0);
        check(plain>0 && Wish(()=>Pet(),60)>plain && Wish(()=>Pet(),-30)<plain && Wish(()=>Pet(),60)<=.65f,"The wish follows the relationship and is never certain");
        check(Wish(Calm,0)>plain && Wish(Hot,0)<plain,"The wish follows the character");
        check(Wish(()=>Pet(),0,1500,(r,_)=>r.Mood.React(TamagochiEmotion.Frustrated,.7f,60,"check",60))<plain,"In a bad mood it hardly wants to");
        check(Wish(()=>Pet(),0,1500,(r,_)=>r.Fullness=1)==0 && Wish(()=>Pet(),0,1500,(_,l)=>l.Grievance!.Attempts=TamagochiReconciliationPolicy.MaxAttempts)==0 &&
            Wish(()=>Pet(),0,1500,(r,l)=>l.Grievance!.RetryAt=r.GardenSeconds+5)==0,"Needs come first, attempts are limited and have to wait");
        var peerPet=Pet();var peerRoot=Root(Pet(),peerPet,30);var peerLink=Quarrel(peerRoot,peerPet);Later(peerRoot,peerPet,1500);
        check(TamagochiReconciliationPolicy.Desire(peerRoot,"other",peerPet,"main")>0 && TamagochiReconciliationPolicy.Desire(peerRoot,"main",peerRoot,"other")>0,"Either of the two can be the first");

        // Answers and plans.
        TamagochiReconciliationReply[] Replies(Func<PetState> who,int score=0)
        {
            var asked=who();var r=Root(Pet(),asked,score);var l=Quarrel(r,asked);l.SetScoreFrom("other",score);Later(r,asked,400);var random=new Random(5);
            return Enumerable.Range(0,600).Select(_=>TamagochiReconciliationPolicy.Reply(r,"other",asked,"main",random)).ToArray();
        }
        int Count(TamagochiReconciliationReply[] all,TamagochiReconciliationReply x)=>all.Count(y=>y==x);
        var hot=Replies(Hot);var calm=Replies(Calm);var timid=Replies(Timid);var usual=Replies(()=>Pet());
        check(Count(hot,TamagochiReconciliationReply.Refuse)>Count(usual,TamagochiReconciliationReply.Refuse)*2 && Count(calm,TamagochiReconciliationReply.Accept)>Count(usual,TamagochiReconciliationReply.Accept) && Count(timid,TamagochiReconciliationReply.Flustered)>200,"Touchy Pets refuse, easy-going ones accept, timid ones are flustered");
        check(Count(Replies(()=>Pet(),70),TamagochiReconciliationReply.Accept)>Count(Replies(()=>Pet(),-30),TamagochiReconciliationReply.Accept),"Friends are forgiven sooner");
        check(new[]{hot,calm,timid,usual}.All(a=>a.Distinct().Count()==4),"Every character can give every answer");
        bool plans=true,shyStart=false,cheers=false,quiet=false,together=false,parted=false;
        foreach(var answer in Enum.GetValues<TamagochiReconciliationReply>())for(int seed=0;seed<80;seed++)
        {
            TamagochiReconciliationPlan Make()=>TamagochiReconciliationPolicy.Plan(TamagochiConflictCause.SameToy,answer,seed%2==0 ? Timid() : Pet(0,0,80),Pet(0,0,seed%3*40),new Random(seed));
            var one=Make();var two=Make();
            plans&=one.Offended.SequenceEqual(two.Offended) && one.Offender.SequenceEqual(two.Offender) && one.Seconds is >3 and <14 && one.SettleAt>1.5f && one.SettleAt<=one.Seconds+.001f &&
                one.Offended.Any(x=>x.Gesture==TamagochiConflictGesture.Offer) && one.Mutual==one.Accepted && one.Accepted==(answer is TamagochiReconciliationReply.Accept or TamagochiReconciliationReply.Flustered) &&
                (one.Offender.Count==0)==(answer==TamagochiReconciliationReply.Ignore) && (answer!=TamagochiReconciliationReply.Refuse || one.Offender.Any(x=>x.Gesture==TamagochiConflictGesture.TurnedAway)) &&
                (answer!=TamagochiReconciliationReply.Flustered || one.Offender.Any(x=>x.Gesture==TamagochiConflictGesture.Shy));
            shyStart|=one.Offended[0].Gesture==TamagochiConflictGesture.Hesitate;cheers|=one.Offended.Any(x=>x.Gesture==TamagochiConflictGesture.Cheer);quiet|=one.Offended.Any(x=>x.Gesture==TamagochiConflictGesture.Relief);
            together|=one.Together;parted|=one.Accepted && !one.Together && one.Offended.Concat(one.Offender).Any(x=>x.Gesture==TamagochiConflictGesture.Wave);
        }
        check(plans,"Every meeting is one short plan, repeatable from its draw");
        check(shyStart && cheers && quiet && together && parted,"Meetings differ: shy or straight, loud or quiet, together or with a wave");
        var timidWay=TamagochiReconciliationPolicy.Approach(Timid(),new Random(3));var boldWay=TamagochiReconciliationPolicy.Approach(Pet(0,0,80,40),new Random(3));
        check(timidWay.Pace<boldWay.Pace && timidWay.Stops.Count>0 && boldWay.Stops.Count==0,"A timid Pet comes slowly and stops on the way");

        // What it gives back: a part of the loss, never more.
        Later(root,other,1500);float joy=root.Joy;int before=link.ScoreFrom("main");
        float bias=root.History.QuarrelBias("other"),avoid=TamagochiSocialReactions.AvoidanceProbability(root,"main",root,"other");
        int history=root.History.Events.Count;var healed=Peace(root,other);
        check(healed is {} h && h.Asking>0 && h.Asking<=lost && h.Asked<=lostOther && link.ScoreFrom("main")==before+h.Asking && link.ScoreFrom("main")<=30,"A part of what was lost comes back");
        check(link.Grievance==null && root.Joy>joy && root.Mood.Snapshot.DominantEmotion==TamagochiEmotion.Happy,"The conflict is closed and both feel better");
        check(root.History.QuarrelBias("other")>bias && TamagochiSocialReactions.AvoidanceProbability(root,"main",root,"other")<avoid,"Less grudge, less avoiding");
        check(root.History.Events.Any(e=>TamagochiMemory.IsQuarrel(e) && e.Eased>0) && root.History.Events.Any(e=>e.Kind==TamagochiMemoryKind.Pleasant && e.Source==TamagochiReconciliationPolicy.Source && e.Participants.Contains("other")) && root.History.Events.Count==history+1,"The quarrel stays in the memory, a good memory joins it");
        check(Peace(root,other)==null,"One conflict is made up once");

        int Back(TamagochiConflictCause cause,Func<PetState> who,TamagochiReconciliationReply answer=TamagochiReconciliationReply.Accept)=>
            TamagochiReconciliationPolicy.Restored(20,TamagochiReconciliationPolicy.Healing(who(),new(){Cause=cause,Times=1},answer));
        check(Back(TamagochiConflictCause.Bump,()=>Pet())==20 && Back(TamagochiConflictCause.OldGrudge,()=>Pet())<Back(TamagochiConflictCause.SameToy,()=>Pet()),"A bump heals fully, an old grudge in part");
        check(Back(TamagochiConflictCause.TakingItem,Hot)<Back(TamagochiConflictCause.TakingItem,Calm) && Back(TamagochiConflictCause.TakingItem,()=>Pet(),TamagochiReconciliationReply.Flustered)<Back(TamagochiConflictCause.TakingItem,()=>Pet()),"Character and answer decide how much");
        check(TamagochiReconciliationPolicy.Restored(20,TamagochiReconciliationPolicy.Healing(Pet(),new(){Cause=TamagochiConflictCause.SameToy,Times=4},TamagochiReconciliationReply.Accept))<Back(TamagochiConflictCause.SameToy,()=>Pet()),"Repeated conflicts heal less");

        // Quarrelling and making up for ever never makes better friends.
        bool never=true;
        foreach(var who in new[]{Calm,Hot,Timid,()=>Pet()})
        {
            var b=who();var a=Root(who(),b,25);int best=25,last=25;
            for(int i=0;i<40;i++)
            {
                Quarrel(a,b,(TamagochiConflictCause)(i%6),(TamagochiConflictReply)(i%4));Later(a,b,1300);Peace(a,b);Later(a,b,700);
                int now=a.SocialLink("main","other",false)!.ScoreFrom("main");best=Math.Max(best,now);never&=now<=last;last=now;
            }
            never&=best==25 && a.History.Events.Count<=32;
        }
        check(never,"Forty quarrels, each made up, never raise a friendship");

        // Refusal.
        var refused=Pet();var asks=Root(Pet(),refused,10);var open=Quarrel(asks,refused);Later(asks,refused,1500);int kept=open.ScoreFrom("main");
        TamagochiSocial.PeaceDeclined(asks,"main",asks,"other",refused,TamagochiReconciliationReply.Refuse);
        check(open.Grievance is {Attempts:1} && open.Grievance.RetryAt>asks.GardenSeconds+100 && open.ScoreFrom("main")==kept && TamagochiReconciliationPolicy.Desire(asks,"main",asks,"other")==0,"A refusal costs nothing, but the next attempt has to wait");
        double firstWait=open.Grievance!.RetryAt-asks.GardenSeconds;Later(asks,refused,firstWait+1);
        check(TamagochiReconciliationPolicy.Desire(asks,"main",asks,"other")>0,"Later it may try again");
        TamagochiSocial.PeaceDeclined(asks,"main",asks,"other",refused,TamagochiReconciliationReply.Ignore);
        check(open.Grievance.RetryAt-asks.GardenSeconds>firstWait,"Every refusal makes the pause longer");
        TamagochiSocial.PeaceDeclined(asks,"main",asks,"other",refused,TamagochiReconciliationReply.Refuse);Later(asks,refused,1600);
        check(TamagochiReconciliationPolicy.Desire(asks,"main",asks,"other")==0,"After three attempts it lets it be");
        Quarrel(asks,refused);check(open.Grievance is {Times:2,Attempts:0},"A new conflict adds to the old one");
        check(TamagochiReconciliationPolicy.RetryAfter(Hot(),0)>TamagochiReconciliationPolicy.RetryAfter(Calm(),0),"A touchy Pet needs longer after refusing");

        // Consent.
        var consent=new TamagochiSocialReactions();var y=Calm();var x=Root(Pet(),y,40);Quarrel(x,y);Later(x,y,600);consent.KeepApart(x.GardenSeconds,"main","other",300);
        check(!consent.CanInvite(x,"main","other") && consent.AskForPeace(x,"main",x,"other",y,new Random(1),out _,TamagochiReconciliationReply.Refuse)==null,"A refusal gives no permission");
        var permission=consent.AskForPeace(x,"main",x,"other",y,new Random(1),out var said,TamagochiReconciliationReply.Accept);
        check(permission!=null && said==TamagochiReconciliationReply.Accept && consent.MadePeace(permission) && !consent.MadePeace(permission),"Consent is given and used once");
        x.GardenSeconds+=13;consent.Clock(x.GardenSeconds);check(consent.CanInvite(x,"main","other"),"After making up they invite each other again");

        // Saves.
        var saved=Pet();var keep=Root(Pet(),saved,30);var s=Quarrel(keep,saved);s.Grievance!.Attempts=2;s.Grievance.RetryAt=keep.GardenSeconds+300;
        var options=new JsonSerializerOptions();var copy=JsonSerializer.Deserialize<TamagochiRelationship>(JsonSerializer.Serialize(s,options),options)!;
        check(copy.Grievance is {Attempts:2,Times:1,Mutual:true} g && g.LostFirst==s.Grievance.LostFirst && g.RetryAt==s.Grievance.RetryAt && g.Cause==s.Grievance.Cause,"An open conflict survives a save");
        check(!JsonSerializer.Serialize(new TamagochiRelationship{First="a",Second="b"}).Contains("Grievance") && !JsonSerializer.Serialize(new TamagochiMemoryEvent()).Contains("Eased"),"Nothing new is written where there is nothing to say");
        check(TamagochiGrievance.Checked(new(){At=double.NaN},0)==null && TamagochiGrievance.Checked(new(){Cause=(TamagochiConflictCause)99},0)==null &&
            TamagochiGrievance.Checked(new(){At=500,Times=-3,LostFirst=9000,Attempts=50,RetryAt=1e9},100) is {At:100,Times:1,LostFirst:TamagochiReconciliationPolicy.MostLost,Attempts:TamagochiReconciliationPolicy.MaxAttempts,RetryAt:<=100+TamagochiReconciliationPolicy.LongestRetry},"Damaged values are repaired or dropped");
        var old=Pet();var oldRoot=Root(Pet(),old,10);var oldLink=Quarrel(oldRoot,old);oldLink.Grievance=null; // as written by G.8
        var adopted=TamagochiReconciliationPolicy.FromMemories(oldRoot,oldLink,oldRoot,old);
        check(adopted is {Mutual:true,LostFirst:1,LostSecond:1,Times:1},"A recent quarrel from a G.8 save can still be made up");
        Later(oldRoot,old,TamagochiReconciliationPolicy.MutualFade+1);
        check(TamagochiReconciliationPolicy.FromMemories(oldRoot,oldLink,oldRoot,old)==null && TamagochiReconciliationPolicy.FromMemories(Root(Pet(),Pet(),0),oldLink,Pet(),Pet())==null,"An old one is left in peace");
    }
}
