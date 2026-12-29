using System;
using System.Text.Json;
using Mori;

internal static class ToyAutonomyChecks
{
    internal static void Run(Action<bool,string> check)
    {
        var a=new PetState();var b=new PetState();a.Validate();b.Validate();
        var x=TamagochiToyAutonomy.For(a);var y=TamagochiToyAutonomy.For(b);x.Bind("a");y.Bind("b");
        check(!ReferenceEquals(x,y),"toy pacing is individual");
        x.FinishedMusic(a,true);check(!x.CanChooseMusic(a) && y.CanChooseMusic(b),"music cooldown never spills to a neighbour");
        check(x.InstrumentUntil>=130 && x.InstrumentUntil<=230,"completed music interval is moderate and bounded");
        a.History.Seconds=x.InstrumentUntil-.01;check(!x.CanChooseMusic(a),"switching instrument cannot bypass the shared family deadline");
        a.History.Seconds+=.01;check(x.CanChooseMusic(a),"music becomes eligible after its active-time interval");
        x.FinishedMusic(a,false);check(x.InstrumentUntil==a.History.Seconds+45,"cancelled performance has a shorter retry interval");
        var old=x;var clone=JsonSerializer.Deserialize<PetState>(JsonSerializer.Serialize(a))!;clone.KeepCurrentRuntimeFrom(a);
        check(ReferenceEquals(old,TamagochiToyAutonomy.For(clone)),"live editor rebind preserves the music deadline and random stream");
        check(!JsonSerializer.Serialize(a).Contains("InstrumentUntil"),"runtime pacing does not change the save format");
        check(TamagochiToyAutonomy.TargetMultiplier(a,true,false)<TamagochiToyAutonomy.TargetMultiplier(a,false,true),"target comparison gives a ball a regular opportunity against instruments");
        var energetic=new PetState();energetic.Validate();energetic.Personality!.Energetic=100;
        var calm=new PetState();calm.Validate();calm.Personality!.Energetic=-100;
        check(TamagochiToyAutonomy.BallDuration(energetic)>TamagochiToyAutonomy.BallDuration(calm),"existing energetic trait affects ball engagement duration");
        calm.Energy=30;check(TamagochiToyAutonomy.BallDuration(calm)>=16,"short tired session remains bounded");
        x.Asked(a);check(!x.WantsInvitation(a),"an invitation cannot immediately repeat");
        string personality=JsonSerializer.Serialize(a.Personality);for(int i=0;i<1000;i++){TamagochiToyAutonomy.BallDuration(a);TamagochiToyAutonomy.TargetMultiplier(a,true,false);}
        check(JsonSerializer.Serialize(a.Personality)==personality,"pacing does not train or mutate innate personality");
        var root=new PetState();root.Validate();var receiver=new PetState{SocialNeed=0,Fun=20,Energy=85,Fullness=85};receiver.Validate();
        var link=root.SocialLink("main","peer",true)!;link.Met=link.Introduced=true;link.Score=35;
        check(TamagochiSocialReactions.Evaluate(root,"main","peer",receiver,true).Response==SocialResponse.Refusal &&
            TamagochiSocialReactions.Evaluate(root,"main","peer",receiver,true,true).Response!=SocialResponse.Refusal,"bored Tamagochi may join ball play even when ordinary social need is satisfied");
        check(TamagochiSocialReactions.Evaluate(root,"main","peer",receiver,false,true).Response==SocialResponse.Refusal,"ball invitation never overrides a protected action");
        receiver.Energy=20;check(TamagochiSocialReactions.Evaluate(root,"main","peer",receiver,true,true).Response==SocialResponse.Refusal,"tired receiver genuinely refuses ball play");receiver.Energy=85;
        link.SetScoreFrom("peer",-60);check(TamagochiSocialReactions.Evaluate(root,"main","peer",receiver,true,true).Response==SocialResponse.Refusal && link.ScoreFrom("main")==35,"receiver-side negative relationship remains directional");
    }
}
