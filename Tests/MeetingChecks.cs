using System;
using System.Linq;
using Mori;

// Which of the twelve ways two Pets meet: by fondness, character and mood; never the same twice running.
internal static class MeetingChecks
{
    internal static void Run(Action<bool,string> check)
    {
        PetState Pet(float mood=0,Action<PetState>? change=null){var p=new PetState{Energy=80,Fullness=80};change?.Invoke(p);return p;}
        var a=Pet();var b=Pet();MeetingKind[] Many(PetState x,PetState y,float fond){MeetingKind? last=null;return Enumerable.Range(0,400).Select(i=>{var k=TamagochiMeetings.Choose("main",x,"r1",y,fond,i,last);last=k;return k;}).ToArray();}
        var friends=Many(a,b,70);
        check(friends.Zip(friends.Skip(1)).All(p=>p.First!=p.Second),"Two friends never meet the same way twice running");
        check(friends.Distinct().Count()>=6 && friends.Contains(MeetingKind.NoseTouch) && friends.Contains(MeetingKind.PatACake),"Friends know at least six ways, touching among them");
        check(Many(a,b,5).All(k=>k is MeetingKind.Wave or MeetingKind.Bow or MeetingKind.ShowOff),"Those who hardly know each other keep their distance");
        check(Many(a,b,-10).All(k=>k is MeetingKind.Bow or MeetingKind.Wave) && Many(a,b,-10).Count(k=>k==MeetingKind.Bow)>=200,"After a quarrel they bow, or wave at most");
        check(TamagochiMeetings.Choose("main",a,"r1",b,60,7)==TamagochiMeetings.Choose("r1",b,"main",a,60,7),"The choice does not depend on who came first");
        check(Enum.GetValues<MeetingKind>().All(k=>TamagochiMeetings.Seconds(k) is >=2 and <=3.4f),"Every meeting is over in time");
    }
}
