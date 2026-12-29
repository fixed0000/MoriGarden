using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Mori;

// Championships of races, the fighting styles and the Karate Championship, without the engine.
internal static class ChampionshipChecks
{
    internal static PetState Athlete(int points,string name="Fern")=>new(){Name=name,Run=points,Swim=points,Fly=points,Power=points,Stamina=points,Intelligence=points,Luck=points/2,Energy=100,Joy=70,Initiative=500};
    internal static PetState Garden(PetState athlete)
    {
        var owner=new PetState{Name="Mori",Energy=100,GardenSeconds=GardenDayCycle.Period*3+5};owner.GardenEggs.Clear();owner.GardenEggs.Add(new(){Id="fern",Color="Green",Hatched=true,Tamagochi=athlete});
        foreach(var e in SportsCatalog.Events.Where(e=>e.Mode==SportMode.Race))owner.Stadium.Won.Add(e.Id);return owner;
    }
    internal static PetState Reload(PetState owner){var json=JsonNode.Parse(JsonSerializer.Serialize(owner))!.AsObject();SaveIntegrity.Prepare(json);var read=json.Deserialize<PetState>()!;read.Validate();return read;}
    private static TamagochiRace Race(PetState owner)
    {
        var run=owner.Stadium.Championship!;return new(run.Next,SportsChampionships.Entrants(run,SportsChampionships.Athlete(owner)!));
    }
    private static void Finish(TamagochiRace race){while(!race.Finished)race.Step(.5f);}

    internal static void Run(Action<bool,string> check)
    {
        Championships(check);Styles(check);Tournament(check);
    }
    private static void Championships(Action<bool,string> check)
    {
        check(SportsChampionships.All.Length==6 && SportsChampionships.All.All(c=>c.Races.Length is >=3 and <=5 && c.Races.All(r=>SportsCatalog.Events.Any(e=>e.Id==r && e.Category==c.Category && e.Mode==SportMode.Race)) && c.Races.Distinct().Count()==c.Races.Length),"Every championship has three to five races of the existing Beginner or Jewel courses");
        check(Enumerable.Range(1,8).Select(SportsChampionships.Points).SequenceEqual(new[]{10,8,6,5,4,3,2,1}) && SportsChampionships.Points(0)==0,"Points by place: 10 8 6 5 4 3 2 1, nothing for an unfinished race");
        var fresh=new PetState{Energy=100};check(SportsChampionships.Refusal(fresh,"main","championship-sprout")==null && SportsChampionships.All.Skip(1).All(c=>SportsChampionships.Refusal(fresh,"main",c.Id)!=null),"A new garden begins with the first championship only");
        fresh.Energy=10;check(SportsChampionships.Begin(fresh,"main","championship-sprout",1)==null,"A tired Pet cannot begin");

        foreach(var info in SportsChampionships.All)
        {
            var fern=Athlete(info.Rating);var owner=Garden(fern);int stars=owner.Stars;var run=SportsChampionships.Begin(owner,"fern",info.Id,info.Level*97)!;
            var ids=run.Rows.Select(r=>r.Id).ToArray();bool same=true,table=true,shares=true;var energy=new List<float>{fern.Energy};
            for(int race=0;race<info.Races.Length;race++)
            {
                check(SportsChampionships.Begin(owner,"main",info.Id,5)==null,"Nobody else can begin or take over while it runs");
                owner=Reload(owner);run=owner.Stadium.Championship!;fern=owner.GardenEggs[0].Tamagochi!; // the game is closed and opened between all races
                var now=Race(owner);same&=now.Entrants.Select(e=>e.Id).SequenceEqual(ids) && ReferenceEquals(now.Entrants[0].Pet,fern) && run.Race==race;
                shares&=now.Entrants.All(e=>race==0 ? e.StaminaFraction==1 : e.StaminaFraction>=run.Row(e.Id).Stamina-1e-4f && e.StaminaFraction<=1 && e.StaminaFraction>.05f);
                Finish(now);check(SportsChampionships.Settle(owner,run,now),"The race is written into the table");
                table&=run.Rows.All(r=>r.Places.Count==race+1 && r.Points==r.Places.Sum(SportsChampionships.Points)) && now.Standings.Select((e,i)=>(e,i)).All(p=>run.Row(p.e.Id).Places[^1]==(p.e.FinishedAt>=0 ? p.i+1 : 0));
                table&=run.Table().Zip(run.Table().Skip(1)).All(p=>p.First.Points>=p.Second.Points);energy.Add(fern.Energy);
            }
            check(same,$"{info.Title}: the same eight at every start, also after a restart between the races");check(table,$"{info.Title}: places and points of all {info.Races.Length} races are in the table");check(shares,$"{info.Title}: Stamina is carried on and partly recovered");
            check(energy.Zip(energy.Skip(1)).All(p=>p.Second<p.First),$"{info.Title}: Energy falls with every race ({string.Join(" ",energy.Select(e=>e.ToString("0")))})");
            int place=run.Place("fern");var prize=SportsChampionships.Award(owner)!;var record=fern.Athletics.Championships[info.Id];
            check(prize.Place==place && owner.Stars==stars+prize.Stars && record.Entries==1 && record.BestPlace==place && (prize.Cup.Length>0)==(place<=3) && owner.Stadium.Championship==null && owner.Stadium.ChampionshipHistory.Single() is {Day:4,Podium.Count:3} entry && entry.Place==place,$"{info.Title}: place {place}, {prize.Message}");
            check(SportsChampionships.Award(owner)==null && !fern.Athletics.Results.Any(),"The prize is given once, and the races do not count as single ones");
            check(Reload(owner) is var again && again.Stadium.ChampionshipHistory.Count==1 && again.GardenEggs[0].Tamagochi!.Athletics.Championships[info.Id].Entries==1,"Cups and history stay in the save");
        }

        // The table: equal points are decided by the better places, then by the time.
        var tie=new ChampionshipRun{Id="championship-sprout",Rows={new(){Id="a",Points=14,Places={3,2},Seconds=50},new(){Id="b",Points=14,Places={1,5},Seconds=90},new(){Id="c",Points=8,Places={2,0},Seconds=10},new(){Id="d",Points=8,Places={0,2},Seconds=9}}};
        check(string.Concat(tie.Table().Select(r=>r.Id))=="badc","Equal points: the better places, then the shorter time");

        // Giving up a race costs the race, not the championship.
        {
            var fern=Athlete(200);var owner=Garden(fern);var run=SportsChampionships.Begin(owner,"fern","championship-meadow",3)!;var race=Race(owner);race.Step(12);float left=race.Entrants[0].StaminaFraction;Finish(race);
            SportsChampionships.Settle(owner,run,race,retired:true);
            check(run.Row("fern").Places.Single()==0 && run.Row("fern").Points==0 && run.Rows.Where(r=>r.Id!="fern").Select(r=>r.Points).OrderDescending().SequenceEqual(new[]{10,8,6,5,4,3,2}) && owner.Stadium.Championship==run,"A race that is left gives nothing; the rivals keep their places and the championship goes on");
        }
        // Rest matters: Energy regained at home gives more Stamina back, a trained Pet recovers more than a weak one.
        var strong=Athlete(900);var weak=Athlete(100);float full=SportsChampionships.Recovery(strong);strong.Energy=30;check(full>SportsChampionships.Recovery(strong)*1.4f && full>SportsChampionships.Recovery(weak)*1.5f,$"Recovery between two races: strong {full:0.00}, the same one tired {SportsChampionships.Recovery(strong):0.00}, weak {SportsChampionships.Recovery(weak):0.00}");
        {
            int ahead=0;for(int seed=0;seed<6;seed++)
            {
                float Time(float share){var fern=Athlete(150);var owner=Garden(fern);var run=SportsChampionships.Begin(owner,"fern","championship-meadow",seed)!;var race=Race(owner);race.Entrants[0].Fatigue=race.Entrants[0].Capacity*share;Finish(race);return race.Entrants[0].FinishedAt<0 ? 999 : race.Entrants[0].FinishedAt;}
                if(Time(.35f)>Time(1)+1)ahead++;
            }
            check(ahead>=5,$"Starting with a third of the bar is slower than starting rested ({ahead} of 6)");
        }
        // Damaged records never come back into the game.
        {
            var owner=Garden(Athlete(200));SportsChampionships.Begin(owner,"fern","championship-meadow",3);
            foreach(var break_ in new Action<ChampionshipRun>[]{r=>r.Id="championship-none",r=>r.Race=9,r=>r.Rows.RemoveAt(3),r=>r.Rows[2].Points=50,r=>r.Rows[2].Id=r.Rows[3].Id,r=>r.Rows[1].Stamina=float.NaN,r=>r.PetId="nobody",r=>r.Rows[4].Id="npc-unknown"})
            {
                var json=JsonSerializer.Serialize(owner);var copy=JsonSerializer.Deserialize<PetState>(json)!;break_(copy.Stadium.Championship!);copy.Validate();check(copy.Stadium.Championship==null,"A damaged championship is dropped, the rest of the save stays");
            }
            owner.Stadium.Begin("fern","race-crab-pool-1");owner.Stadium.Cancel();check(owner.Stadium.Championship!=null,"Opening the save closes an unfinished race but keeps the championship");
            SportsChampionships.GiveUp(owner);check(owner.Stadium.Championship==null && owner.Stadium.ChampionshipHistory.Count==0,"A championship that is given up is not in the history");
            for(int i=0;i<70;i++)owner.Stadium.ChampionshipHistory.Add(new(){Id="championship-meadow",PetId="fern",Pet="Fern",Place=1,Points=30,Day=i});owner.Validate();check(owner.Stadium.ChampionshipHistory.Count==StadiumProgress.HistoryLimit && owner.Stadium.ChampionshipHistory[^1].Day==69,"The history keeps the newest championships");
        }
    }

    // ---- The styles. The same body, another habit: what it does in many bouts is counted. ----
    internal sealed record Habit(float Attacks,float Guards,float Dodges,float Retreats,float Waits,float Heavy,float Near,float Answers,float Wins,float Length);
    internal static Habit Watch(Func<PetState> body,KarateStyle? style,int bouts=60,Func<PetState>? opponent=null)
    {
        var all=new float[bouts][];
        System.Threading.Tasks.Parallel.For(0,bouts,new(){MaxDegreeOfParallelism=6},seed=>
        {
            float attacks=0,guards=0,dodges=0,retreats=0,waits=0,heavy=0,near=0,answers=0,steps=0;
            var fight=new TamagochiKarate(new("a","White",body(),new(-.65f,0),seed*31+1,style),new("b","White",(opponent ?? body)(),new(.65f,0),seed*31+8,KarateStyle.Balanced));var last=KarateAction.Wait;int serial=0;float since=9;int seen=0;
            while(!fight.Finished)
            {
                fight.Step(1f/60);if(fight.Countdown>0)continue;steps++;near+=Vector2.Distance(fight.A.Position,fight.B.Position);
                since+=1f/60;if(fight.A.Blocks+fight.A.Dodges>seen){seen=fight.A.Blocks+fight.A.Dodges;since=0;}
                if(fight.A.AttackSerial!=serial){serial=fight.A.AttackSerial;attacks++;if(fight.A.AttackKind>=2)heavy++;if(since<.8f)answers++;}
                if(fight.A.Action!=last){last=fight.A.Action;if(last==KarateAction.Guard)guards++;else if(last==KarateAction.Dodge)dodges++;else if(last==KarateAction.Retreat)retreats++;else if(last==KarateAction.Wait)waits++;}
            }
            all[seed]=new[]{attacks,guards,dodges,retreats,waits,heavy,near,answers,fight.Winner=="a" ? 1 : 0,fight.Time-3,steps};
        });
        float Sum(int i)=>all.Sum(a=>a[i]);float attacks=Sum(0),guards=Sum(1),dodges=Sum(2),retreats=Sum(3),waits=Sum(4),heavy=Sum(5),near=Sum(6),answers=Sum(7),wins=Sum(8),seconds=Sum(9),steps=Sum(10);
        return new(attacks/seconds,guards/seconds,dodges/seconds,retreats/seconds,waits/seconds,heavy/Math.Max(1,attacks),near/steps,answers/Math.Max(1,attacks),wins/bouts,seconds/bouts);
    }
    private static void Styles(Action<bool,string> check)
    {
        PetState Even()=>Athlete(500);
        var plain=Watch(Even,KarateStyle.Balanced);var by=KarateStyles.All.ToDictionary(s=>s,s=>Watch(Even,s));
        foreach(var (style,h) in by.Prepend(new(KarateStyle.Balanced,plain)))Console.WriteLine($"KARATE_STYLE {style,-10} attack {h.Attacks:0.00}/s guard {h.Guards:0.00} dodge {h.Dodges:0.00} retreat {h.Retreats:0.00} wait {h.Waits:0.00} heavy {h.Heavy:0.00} near {h.Near:0.00} answers {h.Answers:0.00} wins {h.Wins:0.00} length {h.Length:0}s");
        Habit A=by[KarateStyle.Aggressive],D=by[KarateStyle.Defensive],C=by[KarateStyle.Cautious],S=by[KarateStyle.Swift],P=by[KarateStyle.Power],K=by[KarateStyle.Counter];
        check(A.Attacks>=by.Values.Max(h=>h.Attacks)-.02f && A.Guards<plain.Guards,"Aggressive: attacks most and hardly guards");
        check(D.Guards>=by.Values.Max(h=>h.Guards)-.02f && D.Guards>plain.Guards*1.5f,"Defensive: guards most");
        check(C.Near>by.Where(p=>p.Key!=KarateStyle.Cautious).Max(p=>p.Value.Near) && C.Retreats>=by.Values.Max(h=>h.Retreats),"Cautious: stays furthest away and steps back most");
        check(S.Dodges>plain.Dodges*1.2f && S.Heavy<plain.Heavy*.6f && S.Attacks>plain.Attacks*.95f,"Swift: light quick blows and more sidesteps");
        check(P.Heavy>plain.Heavy*1.5f && P.Dodges<plain.Dodges,"Power: chooses the heavy blows");
        check(K.Answers>=by.Values.Max(h=>h.Answers) && K.Answers>plain.Answers*1.4f && K.Attacks<plain.Attacks,"Counter: attacks less often, and mostly after the other one's blow");
        check(by.Values.All(h=>h.Wins is >.25f and <.8f),"No style wins or loses by itself with equal abilities: "+string.Join(" ",by.Select(p=>$"{p.Key} {p.Value.Wins:0.00}")));

        // Character, abilities and condition of a Pet.
        PetState With(Action<PetState> change){var p=Athlete(400);change(p);return p;}
        var expected=new (KarateStyle Style,PetState Pet)[]{
            (KarateStyle.Aggressive,With(p=>{p.Aggressiveness=80;p.Personality=new(){Energetic=50};})),
            (KarateStyle.Defensive,With(p=>{p.Swim=900;p.Stamina=700;p.Aggressiveness=-30;})),
            (KarateStyle.Cautious,With(p=>{p.Aggressiveness=-60;p.Personality=new(){Energetic=-70,Solitude=50};})),
            (KarateStyle.Swift,With(p=>{p.Run=950;p.Fly=700;p.Personality=new(){Energetic=40};})),
            (KarateStyle.Power,With(p=>{p.Power=950;p.Personality=new(){Vitality=40};})),
            (KarateStyle.Counter,With(p=>{p.Intelligence=950;p.Fly=650;p.Personality=new(){Skillful=60};}))};
        foreach(var (style,pet) in expected)check(KarateStyles.StyleOf(pet)==style,$"A Pet of its own kind fights {style} ({KarateStyles.StyleOf(pet)})");
        check(KarateStyles.StyleOf(new PetState())==KarateStyle.Balanced && KarateStyles.Of(new PetState())==KarateManner.Plain,"A Pet without a bent has no style and fights as before");
        KarateFighter Fighter(Action<PetState>? change=null){var p=With(x=>{x.Intelligence=800;change?.Invoke(x);});return new("x","White",p,Vector2.Zero,1);}
        var foe=Fighter();double Share(KarateFighter f,KarateAction a){double all=0;foreach(var one in new[]{KarateAction.Attack,KarateAction.Guard,KarateAction.Dodge,KarateAction.Retreat,KarateAction.Wait})all+=TamagochiKarate.Weight(one,f,foe);return TamagochiKarate.Weight(a,f,foe)/all;}
        var timid=Fighter(p=>p.Personality=new(){Energetic=-80});double calm=Share(timid,KarateAction.Guard);timid.Health=timid.MaxHealth*.15f;check(Share(timid,KarateAction.Guard)>calm*1.2,"A timid Pet covers itself when it is hurt");
        var wild=Fighter(p=>{p.Personality=new(){Kindness=-80};p.Aggressiveness=60;});double before=TamagochiKarate.Weight(KarateAction.Attack,wild,foe);wild.Health=wild.MaxHealth*.15f;check(TamagochiKarate.Weight(KarateAction.Attack,wild,foe)>before*1.1,"An irritable one strikes harder back");
        var clever=Fighter();double waiting=Share(clever,KarateAction.Wait);clever.Zeal=8;check(Share(clever,KarateAction.Wait)>waiting*1.5,"A clever one saves its last Zeal");
        var rested=Fighter();var weary=Fighter(p=>p.Energy=10);check(KarateStyles.Now(weary).Pause>KarateStyles.Now(rested).Pause*1.3f && Share(weary,KarateAction.Dodge)<Share(rested,KarateAction.Dodge),"A tired one is slower to decide and dodges less");
        var glum=Fighter(p=>p.Joy=5);check(Share(glum,KarateAction.Attack)<Share(rested,KarateAction.Attack),"A sad one attacks less");
        // Blows, health and Zeal are still the business of the abilities alone.
        foreach(var style in KarateStyles.All){var f=new KarateFighter("s","White",Even(),Vector2.Zero,1,style);check(f.MaxHealth==new KarateFighter("s","White",Even(),Vector2.Zero,1,KarateStyle.Balanced).MaxHealth && f.Zeal==100,"A style changes neither health nor Zeal");}

        // Every ability still helps in a whole bout.
        foreach(string stat in new[]{"Run","Swim","Fly","Power","Stamina","Intelligence","Luck"})
        {
            PetState Body(int value){var p=Athlete(350);p.Luck=350;typeof(PetState).GetProperty(stat)!.SetValue(p,value);return p;}
            float low=Watch(()=>Body(60),KarateStyle.Balanced,40,()=>Athlete(350)).Wins,high=Watch(()=>Body(900),KarateStyle.Balanced,40,()=>Athlete(350)).Wins;
            Console.WriteLine($"KARATE_STAT {stat,-12} wins with 60: {low:0.00}, with 900: {high:0.00}");check(high>=low,$"{stat} helps in a whole bout: {low:0.00} to {high:0.00}");
        }
    }

    private static void Tournament(Action<bool,string> check)
    {
        check(KarateChampionship.Field.Length==8 && KarateStyles.All.All(s=>KarateChampionship.Field.Any(f=>f.Style==s)) && KarateChampionship.Field.All(f=>f.Rating<KarateChampionship.Champion.Rating),"Eight fighters of all six styles, and a champion above them");
        var fern=Athlete(900);var owner=Garden(fern);check(KarateChampionship.Begin(owner,"fern",1)==null,"The Karate Championship invites after Expert Karate");
        fern.Athletics.Results["karate-expert"]=new(){Entries=1,Wins=1};int titles=0,over=0,draws=0,early=0;var places=new int[9];
        for(int seed=0;seed<24;seed++)
        {
            bool weak=seed>=16;var p=Athlete(weak ? 420 : 900);p.Athletics=fern.Athletics;owner.GardenEggs[0].Tamagochi=fern=p;
            var run=KarateChampionship.Begin(owner,"fern",seed*7+1)!;var start=run.Slots.ToArray();KarateChampionship.Verdict? verdict=null;ChampionshipPrize? prize=null;int bouts=0;
            while(verdict!=KarateChampionship.Verdict.Over && bouts++<20)
            {
                if(seed<4){owner=Reload(owner);run=owner.Stadium.KarateChampionship!;fern=p=owner.GardenEggs[0].Tamagochi!;} // closed and opened between all bouts
                if(!run.Slots.SequenceEqual(start) || run.Pairing(run.Round).Length!=(run.Round==0 ? 8 : run.Round==1 ? 4 : 2) || run.Round==3 && run.Opponent!=KarateChampionship.Champion.Id)throw new Exception("The tree of the Karate Championship is wrong");
                p.Energy=Math.Max(p.Energy,20);var fight=KarateChampionship.Bout(run,KarateChampionship.Athlete(owner)!);while(!fight.Finished)fight.Step(.5f);
                verdict=KarateChampionship.Settle(owner,run,fight,false,out prize);if(verdict==KarateChampionship.Verdict.Again)draws++;
            }
            if(prize!=null){over++;places[prize.Place]++;if(prize.Place==1)titles++;if(weak && prize.Place>=4)early++;}
        }
        Console.WriteLine($"KARATE_CHAMPIONSHIP 16 strong and 8 weak entries, titles {titles}, places {string.Join(" ",places.Skip(1))}, draws {draws}");
        check(over==24 && owner.Stadium.KarateChampionship==null && owner.Stadium.ChampionshipHistory.Count==24 && owner.Stadium.ChampionshipHistory.All(h=>h.Podium.Count==3 && h.Podium.Distinct().Count()==3 && (h.Place>3 || h.Podium[h.Place-1]=="Fern")),"Every tournament ends once with a complete podium, also over restarts");
        var record=owner.GardenEggs[0].Tamagochi!.Athletics.Championships[KarateChampionship.Id];check(record.Entries==24 && record.Gold==titles && titles>=6 && titles<=15,"A strong Pet can become champion, but not without effort");check(early>=5,"A weak one goes out early");
        // Leaving the mat loses the bout; the others fight on.
        var pet=Athlete(800);owner=Garden(pet);pet.Athletics.Results["karate-expert"]=new(){Entries=1,Wins=1};var away=KarateChampionship.Begin(owner,"fern",5)!;var left=KarateChampionship.Bout(away,KarateChampionship.Athlete(owner)!);left.Step(5);
        check(KarateChampionship.Settle(owner,away,left,true,out var last)==KarateChampionship.Verdict.Over && last is {Place:5,Cup:""} && KarateChampionship.Settle(owner,away,left,true,out _)==null,"Who leaves the mat is out, once");
        KarateChampionship.Begin(owner,"fern",5);foreach(var break_ in new Action<KarateChampionshipRun>[]{r=>r.Slots[0]=r.Slots[1],r=>r.Winners.Add("npc-kite"),r=>r.PetId="nobody",r=>r.Slots.Clear()}){var copy=JsonSerializer.Deserialize<PetState>(JsonSerializer.Serialize(owner))!;break_(copy.Stadium.KarateChampionship!);copy.Validate();check(copy.Stadium.KarateChampionship==null,"A damaged tree is dropped");}
    }
}

// `--karate-measure`: how bouts end, by ability and by style (many seeds, nothing is judged here).
internal static class KarateMeasure
{
    internal static void Run(bool stylesOnly)
    {
        string Line(string name,Func<PetState> body,Func<PetState> foe,KarateStyle? style=KarateStyle.Balanced,KarateStyle? other=KarateStyle.Balanced,bool cheer=false,int bouts=300)
        {
            object gate=new();int wins=0,draws=0;var ends=new System.Collections.Generic.SortedDictionary<string,int>();float zero=0,length=0,dodges=0,downs=0;
            System.Threading.Tasks.Parallel.For(0,bouts,new(){MaxDegreeOfParallelism=6},seed=>
            {
                bool swap=seed%2==1;var me=new KarateFighter("a","White",body(),new(swap ? .65f : -.65f,0),seed*31+1,style);var it=new KarateFighter("b","White",foe(),new(swap ? -.65f : .65f,0),seed*31+8,other);
                var fight=swap ? new TamagochiKarate(it,me) : new TamagochiKarate(me,it);while(!fight.Finished){fight.Step(1f/30);if(cheer)fight.Cheer("a");}
                lock(gate){if(fight.Winner=="a")wins++;if(fight.Winner==null)draws++;string end=(fight.Winner=="a" ? "+" : "-")+fight.Method;ends[end]=ends.GetValueOrDefault(end)+1;zero+=me.Meditations;length+=fight.Time-3;dodges+=me.Dodges;downs+=me.Knockdowns;}
            });
            return $"KARATE_MEASURE {name,-24} wins {wins/(float)bouts:0.00} meditations {zero/bouts:0.0} dodges {dodges/bouts:0.0} knocked down {downs/bouts:0.0} length {length/bouts:0}s  {string.Join("  ",ends.Select(e=>e.Key+" "+e.Value))}";
        }
        PetState Mid()=>ChampionshipChecks.Athlete(400);
        if(!stylesOnly)foreach(string stat in new[]{"Run","Swim","Fly","Power","Stamina","Intelligence","Luck"})foreach(int value in new[]{60,400,900})
            Console.WriteLine(Line(stat+" "+value,()=>{var p=Mid();p.Luck=400;typeof(PetState).GetProperty(stat)!.SetValue(p,value);return p;},()=>{var p=Mid();p.Luck=400;return p;}));
        foreach(int energy in new[]{15,50,100})Console.WriteLine(Line("Energy "+energy,()=>{var p=Mid();p.Energy=energy;return p;},Mid));
        foreach(var style in KarateStyles.All)foreach(int level in new[]{100,400,800})Console.WriteLine(Line(style+" "+level,()=>ChampionshipChecks.Athlete(level),()=>ChampionshipChecks.Athlete(level),style));
        foreach(int level in new[]{100,400,800})Console.WriteLine(Line("Cheering all the time "+level,()=>ChampionshipChecks.Athlete(level),()=>ChampionshipChecks.Athlete(level),cheer:true));
    }
}
