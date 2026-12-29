using System;
using System.Collections.Generic;
using System.Linq;
using Mori;

// The rules of an evening in the camp (CampPlan, CampScript, CampStock), without any scene.
internal static class CampChecks
{
    public static void Run(Action<bool,string> check)
    {
        PetState Pet(float energy,int energetic=0,string stage="Adult",int run=300)=>new(){Stage=stage,Run=run,Energy=energy,Fullness=70,Fun=50,Personality=new(){Energetic=energetic}};
        var random=new Random(7);bool places=true,pairs=true,all=true;var seen=new HashSet<CampActivity>();int calm=0,late=0;
        for(int n=0;n<400;n++)
        {
            int count=1+n%3,used=n%(CampScript.Deeds+1);
            var cast=Enumerable.Range(0,count).Select(i=>new CampCast("p"+i,Pet(25+random.Next(75),random.Next(-90,90),i==2 ? "Child" : "Adult",random.Next(0,2000)),CampScript.Mats[i])).ToArray();
            foreach(var c in cast)if(random.Next(2)==0)c.Pet.Skills[TamagochiCreativeSkills.Singing.LessonId]=2;
            var script=CampScript.Write(cast,(_,_)=>random.Next(-30,80),CampScript.Evening(used),used/8f,false,PersonLooks.Boy,random);
            all&=script.Count==CampScript.Rounds && script.All(r=>r.Count==count);
            foreach(var round in script)
            {
                foreach(var a in round)foreach(var b in round)if(a.Key!=b.Key)places&=a.Value.Place.To(b.Value.Place)>=.45f;
                foreach(var (id,beat) in round){seen.Add(beat.What);if(beat.Peer!=null)pairs&=round[beat.Peer].Peer==id && round[beat.Peer].What==beat.What && round[beat.Peer].First!=beat.First;}
                if(used==CampScript.Deeds){late+=round.Count;calm+=round.Values.Count(b=>b.What is CampActivity.Sleep or CampActivity.Doze or CampActivity.Rest);}
            }
        }
        check(all,"In every round everybody has something to do");check(places,"No place is given away twice");check(pairs,"Who talks or plays with a friend has that friend there");
        check(seen.Count>=9,"All kinds of things happen: "+string.Join(", ",seen));check(calm>late*.7f,$"At the end of the evening most of them doze or sleep: {calm} of {late}");
        float before=-1;bool growing=true;for(int i=0;i<=CampScript.Deeds;i++){float s=CampScript.Sleepy(Pet(80),CampScript.Evening(i));growing&=s>before;before=s;}
        check(growing && before>.7f,$"Every deed makes them sleepier, {before:0.00} at the end");
        check(CampScript.Sleepy(Pet(80,90),.5f)<CampScript.Sleepy(Pet(80,-90),.5f) && CampScript.Sleepy(Pet(20),.5f)>CampScript.Sleepy(Pet(90),.5f),"The lively last longer, the tired nod off sooner");
        check(CampScript.Pace(Pet(80,run:100),true,0)<CampScript.Pace(Pet(80,run:2500),true,0) && CampScript.Pace(Pet(80),true,.8f)<CampScript.Pace(Pet(80),true,.1f),"Slow legs stay slow, sleepy ones get slower");
        // Supplies.
        var stock=CampStock.Fresh;check(stock.Missing(2)==null && stock.Missing(1)!=null && new CampStock(0,1).Missing(9)!=null && new CampStock(1,0).Missing(9)!=null,"The pot needs wood, water and fruit");
        check(stock.After(1)==stock && stock.After(2).Wood==stock.Wood-1 && new CampStock(0,0).After(2)==new CampStock(0,0),"The fire eats a log every second deed and never owes one");
        check(new CampStock(6,6).Add(3,3)==new CampStock(6,6),"There is an end to what can be stored");
        check(CampSupplies.Fetched(Array.Empty<PetState>())==(1,1) && CampSupplies.Fetched(new[]{Pet(80),Pet(80),Pet(80)}).Wood==3,"More paws bring more");
        double Finds(PetState p){int sum=0;for(int i=0;i<4000;i++)sum+=CampSupplies.Found(p,random);return sum/4000.0;}
        double poor=Finds(Pet(80,run:0)),good=Finds(Pet(80,run:3000));check(poor>=1 && good>poor+.15 && good<=2,$"Able ones find more: {poor:0.00} and {good:0.00}");
        check(!CampSupplies.Goes(Pet(10),0) && CampSupplies.Goes(Pet(80),.5f),"The exhausted stay by the fire");
        // The save.
        var party=new PartyRecord{Camp="camp/gate",CampDeeds=99,CampWood=-4,CampWater=50,CampSince=double.NaN};check(party.Sound() && party.CampDeeds==CampScript.Deeds && party.CampWood==0 && party.CampWater==CampStock.Most && party.CampSince==0,"A damaged camp in the save is put right");
        check(new PartyRecord{Camp="camp/old"}.Sound() && CampSites.Find("camp/old")==null && CampSites.All.Select(s=>s.Id).Distinct().Count()==8,"An unknown camp is simply no camp");
    }
}
