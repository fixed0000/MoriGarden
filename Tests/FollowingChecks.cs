using System;
using Mori;

// The rules of keeping together (ExpeditionFollowing), without any scene.
internal static class FollowingChecks
{
    public static void Run(Action<bool,string> check)
    {
        const float dt=1f/60;
        PetState Pet(int run,string stage="Adult",float energy=90,int curiosity=0)=>new(){Stage=stage,Run=run,Energy=energy,Curiosity=curiosity};
        var quick=ExpeditionFollowing.Reach(Pet(2500));var slow=ExpeditionFollowing.Reach(Pet(0));var child=ExpeditionFollowing.Reach(Pet(0,"Child"));var tired=ExpeditionFollowing.Reach(Pet(0,"Child",8));
        check(quick.CatchUp>slow.CatchUp && slow.CatchUp>child.CatchUp && child.CatchUp>tired.CatchUp,$"The slow, the small and the tired set off earlier: {quick.CatchUp:0.0} {slow.CatchUp:0.0} {child.CatchUp:0.0} {tired.CatchUp:0.0} m");
        check(quick.Call>slow.Call && slow.Call>child.Call && child.Call>=tired.Call && tired.Call>tired.CatchUp+2,"They call earlier too, but always later than they set off");
        var reach=new FollowReach(9,18);var f=new ExpeditionFollowing();
        void For(float seconds,float distance,bool blocked=false,bool waiting=false,float moved=0){for(float t=0;t<seconds;t+=dt)f.Step(dt,distance,reach,waiting,blocked,moved*dt);}
        For(1,3);check(f.Stage==FollowStage.Together && f.Calls==0,"Beside the player it is free");
        For(1,10);check(f.Stage==FollowStage.CatchingUp && f.Calls==0,"A little behind: it comes after without a word");
        For(1,7.5f);check(f.Stage==FollowStage.CatchingUp,"No wavering at the border");For(.1f,6);check(f.Stage==FollowStage.Together,"Near again");
        For(20,20);check(f.Stage==FollowStage.Calling && f.Calls is >=2 and <=4,$"Far behind it calls now and then: {f.Calls} times in 20 s");
        For(.1f,14);check(f.Stage==FollowStage.CatchingUp,"Closer it stops calling");
        // No way: it gives up quickly and tries again rarely.
        f.Reset();For(ExpeditionFollowing.FailSeconds+.2f,12,true);check(f.Stage==FollowStage.Cut && f.Failures==1,"Without a way it stays where it is after a few seconds");
        int tries=0;var was=f.Stage;for(float t=0;t<180;t+=dt){f.Step(dt,12,reach,false,true,0);if(was==FollowStage.Cut && f.Stage!=FollowStage.Cut)tries++;was=f.Stage;}
        check(tries is >=3 and <=9,$"It looks for a way {tries} times in three minutes, not all the time");
        f.Reset();For(4,12,true);For(3.2f,12,true,moved:3);check(f.Retries>0 && f.Stage!=FollowStage.Together,"The player stands somewhere else: another try at once");
        f.Reset();For(4,12,true);f.TryAgain();check(f.Stage==FollowStage.CatchingUp,"A call makes it try again");
        For(4,12,true);For(.1f,2);check(f.Stage==FollowStage.Together && f.Failures==0,"The player came back: everything is forgotten");
        int calls=f.Calls;For(30,30,waiting:true);check(f.Stage==FollowStage.Waiting && f.Calls==calls,"Told to wait it neither runs nor calls");
        f.Reset();f.Parted=true;For(5,40);check(f.Stage==FollowStage.Apart,"A story may part them: then nothing pulls it back");f.Parted=false;For(1,40);check(f.Stage==FollowStage.Calling,"And brings them together again");
        var a=new PetState{Bond=80};string other=GameContext.ActiveCharacter==PersonLooks.Boy ? PersonLooks.Girl : PersonLooks.Boy;check(a.BondWith()==80 && a.BondWith(other)!=80,"The two players have bonds of their own");
    }
}
