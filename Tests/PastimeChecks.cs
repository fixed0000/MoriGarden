using System;
using System.Linq;
using Mori;

// What a Pet does by itself, and how it answers the player's call: everything stays possible, character says how often.
internal static class PastimeChecks
{
    internal static void Run(Action<bool,string> check)
    {
        PetState Pet(Action<PetState>? change=null){var p=new PetState{Energy=80,Fullness=80,Bond=60,Personality=new()};change?.Invoke(p);return p;}
        int Times(PetState pet,PastimeKind kind,bool wet=false)=>Enumerable.Range(0,1000).Count(i=>TamagochiPastimePlan.Choose(pet,wet,null,i/1000.0)==kind);
        var plain=Pet();foreach(var kind in TamagochiPastimePlan.All){check(Times(plain,kind)>80,$"{kind}: an ordinary Pet does it too");check(TamagochiPastimePlan.Seconds(kind) is >4 and <9,$"{kind}: short");}
        check(Times(plain,PastimeKind.Dandelion,true)==0,"no dandelions in the rain");
        check(Times(Pet(p=>p.Personality!.Energetic=90),PastimeKind.Somersault)>Times(Pet(p=>p.Personality!.Energetic=-90),PastimeKind.Somersault)+60,"the lively turn more somersaults");
        check(Times(Pet(p=>p.Personality!.Skillful=90),PastimeKind.Balance)>Times(plain,PastimeKind.Balance)+40,"the skilful like to balance");
        check(TamagochiPastimePlan.All.All(k=>Enumerable.Range(0,300).All(i=>TamagochiPastimePlan.Choose(plain,false,k,i/300.0)!=k)),"never the same twice in a row");
        float clumsy=TamagochiPastimePlan.SlipChance(Pet(p=>p.Personality!.Skillful=-100)),nimble=TamagochiPastimePlan.SlipChance(Pet(p=>{p.Personality!.Skillful=100;p.Run=2000;}));check(clumsy is >.5f and <=.6f && nimble is >0 and <.1f,"a somersault may fail for everybody, seldom for the nimble");
        CallAnswer[] Answers(PetState pet)=>Enumerable.Range(0,1000).Select(i=>TamagochiPastimePlan.Answer(pet,i/1000.0)).ToArray();
        var stranger=Answers(Pet(p=>p.Bond=10));check(stranger.All(a=>a is CallAnswer.Shrug or CallAnswer.LookUp) && stranger.Distinct().Count()==2,"a stranger comes, looks and shrugs");
        var friend=Answers(Pet(p=>p.Bond=95));check(friend.Distinct().Count()==5 && !friend.Contains(CallAnswer.Shrug),"a friend never shrugs and has five answers");
        check(friend.Count(a=>a==CallAnswer.Nuzzle)>100 && !Answers(Pet(p=>p.Bond=45)).Contains(CallAnswer.Nuzzle),"only good friends come to be hugged");
        check(Answers(Pet(p=>{p.Bond=80;p.Personality!.Energetic=90;})).Count(a=>a==CallAnswer.Jump)>Answers(Pet(p=>{p.Bond=80;p.Personality!.Energetic=-90;})).Count(a=>a==CallAnswer.Jump)+150,"the lively jump for joy");
        check(Answers(Pet(p=>{p.Bond=80;p.Personality=null!;})).Distinct().Count()>=4,"a Pet without a known character answers as well");
    }
}
