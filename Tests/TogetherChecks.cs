using System;
using System.Linq;
using Mori;

// Games of three to six in a circle: who comes, what is chosen, and that every place keeps its distance all the time.
internal static class TogetherChecks
{
    internal static void Run(Action<bool,string> check)
    {
        PetState Pet(Action<PetState>? change=null){var p=new PetState{Energy=80,Fullness=80,Fun=50,SocialNeed=60};change?.Invoke(p);return p;}
        foreach(var kind in Enum.GetValues<TogetherKind>())for(int count=TamagochiTogetherPlan.Fewest;count<=TamagochiTogetherPlan.Most;count++)
        {
            float near=9,step=0,whole=TamagochiTogetherPlan.Seconds(kind,count);(float X,float Z)[]? last=null;
            for(float t=0;t<=whole;t+=1/60f)
            {
                var at=Enumerable.Range(0,count).Select(i=>{var (angle,radius)=TamagochiTogetherPlan.Place(kind,count,i,t);return (X:MathF.Sin(angle)*radius,Z:MathF.Cos(angle)*radius);}).ToArray();
                for(int i=0;i<count;i++){for(int j=0;j<i;j++)near=MathF.Min(near,MathF.Sqrt(MathF.Pow(at[i].X-at[j].X,2)+MathF.Pow(at[i].Z-at[j].Z,2)));if(last!=null)step=MathF.Max(step,MathF.Sqrt(MathF.Pow(at[i].X-last[i].X,2)+MathF.Pow(at[i].Z-last[i].Z,2)));}
                last=at;
            }
            check(near>.30f && step<.0125f && whole is >6 and <24,$"{kind} with {count}: {near:0.00} m apart, {step*60:0.00} m/s at most, {whole:0.0} s");
        }
        var calm=new[]{Pet(),Pet(),Pet()};var all=Enumerable.Range(0,600).Select(i=>TamagochiTogetherPlan.Choose(calm,false,false,i)).GroupBy(k=>k).ToDictionary(g=>g.Key,g=>g.Count());
        check(all.Count==5 && all.Values.All(n=>n>=20),"By day every game is chosen now and then");
        int Sky(bool dark,bool wet)=>Enumerable.Range(0,600).Count(i=>TamagochiTogetherPlan.Choose(calm,dark,wet,i)==TogetherKind.SkyGazing);
        check(Sky(true,false)>Sky(false,false)*2 && Sky(true,true)==0,"At night they rather look at the stars, and never in the rain");
        TogetherKind? before=null;check(Enumerable.Range(0,200).All(i=>{var k=TamagochiTogetherPlan.Choose(calm,false,false,i,before);bool other=k!=before;before=k;return other;}),"Never the same game twice running");
        check(!TamagochiTogetherPlan.Ready(Pet(p=>p.Energy=30)) && !TamagochiTogetherPlan.Ready(Pet(p=>p.Fun=99)) && !TamagochiTogetherPlan.Ready(Pet(p=>p.SocialNeed=5)) && TamagochiTogetherPlan.Ready(Pet()),"Who is tired, or has had enough, is left in peace");
        var shy=Pet(p=>p.Personality=new(){Solitude=100});int came=Enumerable.Range(0,400).Count(i=>TamagochiTogetherPlan.Comes("shy",shy,i));check(came is >20 and <120 && Enumerable.Range(0,400).All(i=>TamagochiTogetherPlan.Comes("glad",Pet(),i)),$"One who loves to be alone comes seldom ({came} of 400)");
    }
}
