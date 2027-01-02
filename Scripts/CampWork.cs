using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// Real work on the stage: look, walk there, take it, carry it home, lay it into the store. Only what lies there counts.
internal sealed partial class CampShow
{
    internal enum JobStep { Ask,Rest,Search,Go,Take,Home,Done }
    internal sealed class Job { internal JobStep Step;internal float Time,Wait;internal ResourceSource? Source;internal int Count,Trips,Asked,Brought,Strokes;internal Vector3 Base;internal bool Friend;internal TamagochiDecisionSnapshot? Decision; }
    internal ResourceBook Book { get; private set; }=new();
    internal CampRecord Record { get; private set; }=new();
    internal ResourceKind? Wish { get; private set; }
    internal string Built { get; private set; }="";
    private readonly Dictionary<ResourceKind,int> brought=new();
    internal IReadOnlyDictionary<ResourceKind,int> Brought=>brought;
    private static bool Working(CampDeed? deed)=>deed is CampDeed.Fetch or CampDeed.Forage or CampDeed.Gather;
    internal const float WorkMost=66;
    private static readonly ResourceKind[] food={ResourceKind.Fruit,ResourceKind.Berries,ResourceKind.Herbs};
    internal int Food=>food.Sum(Record.Store.Count);
    // The pot: what lies in the camp first, then fruit from the bag.
    internal string? Missing(int bag)=>Stock.Water<1 ? "There is no water for the pot." : Stock.Wood<1 ? "There is no wood for the fire." : Food+bag<Record.MealFruit ? $"The pot needs {Record.MealFruit} fruit from the bag." : null;
    internal int IntoThePot(){int need=Record.MealFruit;foreach(var kind in new[]{ResourceKind.Herbs,ResourceKind.Berries,ResourceKind.Fruit})need-=Record.Store.Take(kind,need);return need;}
    // For the checks: another hour of the same evening.
    internal void Rewind(int used)=>Used=used;
    private double WorkClock=>Arrived+Seconds;
    private bool FriendAtWork(Actor a)=>cast.Values.Any(b=>b!=a && b.Job is {Step:not (JobStep.Done or JobStep.Rest)} && GatherRules.Hand(a.Pet.Pet.State,a.Pet.Pet.Id,b.Pet.Pet.State,b.Pet.Pet.Id));
    private Vector3 StorePlace(int number)=>Stage.At(1.02f+.38f*number,-.92f);
    private void PutSources(){foreach(var s in CampSources.At(Site))Stage.Source(s,Book.Left(s,WorkClock));}

    private void StartWork(CampDeed deed,ResourceKind? wish)
    {
        Wish=wish;Built="";brought.Clear();int n=0;
        foreach(var a in cast.Values)a.Job=new Job { Base=a.Spot,Wait=.4f+.5f*n++ };
    }
    // Put down before it was home: it lies where it came from.
    private void StopWork(Actor a)
    {
        if(a.Job is {Count:>0,Source:{} from} job){Book.Return(from,job.Count,WorkClock);job.Count=0;Stage.Source(from,Book.Left(from,WorkClock));}
        a.Job=null;a.Haste=1;
    }
    private void Work(Actor a,CampDeed deed,float dt)
    {
        if(a.Job is not {} job)return;
        var art=a.Pet.Art;var state=a.Pet.Pet.State;int number=cast.Values.TakeWhile(x=>x!=a).Count();var kinds=Wish is {} one ? new[]{one} : CampSources.Asked(deed);
        job.Time+=dt;void Next(JobStep step,float wait=0){job.Step=step;job.Time=0;job.Wait=wait;}
        void Home(){a.Spot=job.Base;a.Haste=1;}
        bool late=DeedTime>WorkMost-18;
        switch(job.Step)
        {
            case JobStep.Ask:
            {
                Stand(a);Turn(a,Seat,dt*3);Look(a,Seat+Vector3.Up*.85f);Face(a,TamagochiExpression.Curious);if(job.Time<job.Wait)break;
                var able=CampSources.At(Site).Where(s=>kinds.Contains(s.Kind) && GatherRules.Reaches(state,s) && Book.Left(s,WorkClock)>0 && Record.Store.Room(s.Kind,Record.Most)>0).ToArray();
                if(able.Length==0 || late || job.Trips>=GatherRules.Trips(state) || !CampSupplies.Goes(state,Evening)){Next(job.Asked==0 || job.Trips>0 || job.Asked>=3 ? JobStep.Done : JobStep.Rest);job.Asked=3;Home();break;}
                var (goes,decision)=GatherRules.Wants(state,able[0].Kind,true,Math.Clamp(state.BondWith()/100,0,1),random);job.Decision=decision;job.Asked++;
                if(!goes){Home();Next(job.Trips>0 || job.Asked>=3 ? JobStep.Done : JobStep.Rest,5);break;}
                // What the camp has least of comes first, then what is near and not crowded.
                job.Source=able.OrderByDescending(s=>GatherRules.Worth(state,s,Book.Left(s,WorkClock),ExpeditionCompanion.Flat(a.Pet.Body.Position,Stage.At(s.X,s.Z)),cast.Values.Count(b=>b!=a && b.Job?.Source==s),random)+.5f*(1-Record.Store.Count(s.Kind)/(float)Record.Most)).First();
                job.Friend=FriendAtWork(a);Next(JobStep.Search,GatherRules.Search(state)*.6f);break;
            }
            case JobStep.Rest:
                if(Walk(a,dt,false))break;
                Turn(a,Stage.At(0,0),dt*2);Sit(a,CampPose.Warm,job.Time,1);Face(a,TamagochiExpression.Happy);if(job.Time>Math.Max(3,job.Wait) && job.Asked<3){ImportedTamagochi.EndFindPose(art,this);Next(JobStep.Ask,.3f);}else if(job.Asked>=3)Next(JobStep.Done);
                break;
            case JobStep.Search:
            {
                Stand(a);var at=Stage.At(job.Source!.X,job.Source.Z);Turn(a,job.Time<job.Wait*.5f ? Stage.At(-job.Source.X,job.Source.Z) : at,dt*3);Look(a,at);Face(a,TamagochiExpression.Curious);
                if(job.Time>=job.Wait){a.Haste=GatherRules.Pace(state,job.Source.Kind,0)*(job.Friend ? GatherRules.TogetherPace : 1);Next(JobStep.Go);}
                break;
            }
            case JobStep.Go:
            {
                var s=job.Source!;float side=s.X>0 ? -1 : 1;a.Spot=Stage.At(s.X+side*.34f,s.Z+.10f*(number-1));
                if(Walk(a,dt,true) && job.Time<22)break;
                if(Book.Left(s,WorkClock)<=0){Next(JobStep.Ask,.2f);break;}
                Next(JobStep.Take,1.5f);break;
            }
            case JobStep.Take:
            {
                var s=job.Source!;Turn(a,Stage.At(s.X,s.Z),dt*4);ImportedTamagochi.FindPose(art,this,s.High ? TamagochiFindGesture.Leap : TamagochiFindGesture.Pat,job.Time,job.Wait);Face(a,TamagochiExpression.Happy);if(job.Time<job.Wait)break;
                ImportedTamagochi.EndFindPose(art,this);
                // Not more than will find room, counting what the others already bring.
                int coming=cast.Values.Where(b=>b!=a && b.Job?.Source?.Kind==s.Kind).Sum(b=>b.Job!.Count);
                job.Count=Book.Pick(s,Math.Min(GatherRules.Load(state,s.Kind),Math.Max(0,Record.Store.Room(s.Kind,Record.Most)-coming)),WorkClock);Stage.Source(s,Book.Left(s,WorkClock));
                if(job.Count==0){Next(JobStep.Ask,.2f);break;}
                Carry(a,CampStage.LoadName(s.Kind,job.Count));a.Haste=GatherRules.Pace(state,s.Kind,job.Count)*(job.Friend ? GatherRules.TogetherPace : 1);a.Spot=StorePlace(number);Next(JobStep.Home);break;
            }
            case JobStep.Home:
            {
                bool way=Walk(a,dt,true);ImportedTamagochi.ReceivePose(art,1);Face(a,TamagochiExpression.Happy);if(way && job.Time<25)break;
                var s=job.Source!;int laid=Record.Store.Add(s.Kind,job.Count,Record.Most);if(laid<job.Count)Book.Return(s,job.Count-laid,WorkClock);
                job.Count=0;job.Brought+=laid;job.Trips++;brought[s.Kind]=brought.GetValueOrDefault(s.Kind)+laid;GatherRules.Delivered(state,s.Kind,laid);state.EnjoyPlay(1.5f,"camp-work");
                if(job.Friend)foreach(var b in cast.Values)if(b!=a && b.Job!=null && GatherRules.Hand(state,a.Pet.Pet.Id,b.Pet.Pet.State,b.Pet.Pet.Id))Closer(a.Pet.Pet.Id,b.Pet.Pet.Id);
                Carry(a,null);Stage.Show(Record);TamagochiSounds.Play(art,"cheer");job.Asked=0;Home();Next(JobStep.Ask,.5f);break;
            }
            default:
                if(Walk(a,dt,false))break;
                Turn(a,Seat,dt*3);Look(a,Seat+Vector3.Up*.85f);if(job.Brought>0 && job.Time<9){ImportedTamagochi.FindPose(art,this,TamagochiFindGesture.Cheer,Mathf.PosMod(job.Time,2.4f),2.4f);Face(a,TamagochiExpression.Delighted);}
                else{ImportedTamagochi.EndFindPose(art,this);Sit(a,job.Brought>0 ? CampPose.Warm : CampPose.Doze,DeedTime,1);Face(a,job.Brought>0 ? TamagochiExpression.Happy : TamagochiExpression.Sleepy);}
                break;
        }
        if(DeedLength>=WorkMost && cast.Values.All(b=>b.Job is {Step:JobStep.Done}))DeedLength=DeedTime+2.6f;
    }

    // ---- Something new for the camp ----
    private float heroStroke;
    private void Build(Actor a,float dt)
    {
        if(a.Job is not {} job)return;
        var art=a.Pet.Art;var state=a.Pet.Pet.State;int number=cast.Values.TakeWhile(x=>x!=a).Count();job.Time+=dt;
        if(Record.Under is not {} up || !CampSupplies.Goes(state,Evening)){a.Spot=job.Base;if(Walk(a,dt,false))return;Turn(a,Seat,dt*2);if(Built.Length>0 && job.Time<30){ImportedTamagochi.FindPose(art,this,TamagochiFindGesture.Cheer,Mathf.PosMod(DeedTime,2.4f),2.4f);Face(a,TamagochiExpression.Delighted);}else Sit(a,CampPose.Warm,DeedTime,1);return;}
        var place=CampStage.PlaceOf(up);var store=StorePlace(number);
        if(job.Step==JobStep.Ask){a.Spot=store;if(Walk(a,dt,true) && job.Time<8)return;Carry(a,CampStage.LoadName(up.Cost.Parts().ElementAt(number%up.Cost.Parts().Count()).Kind,1));a.Haste=.9f;job.Step=JobStep.Go;job.Time=0;}
        if(job.Step==JobStep.Go)
        {
            a.Spot=Stage.At(place.X+.42f*(number-1),place.Y+.48f);bool way=Walk(a,dt,true);ImportedTamagochi.ReceivePose(art,1);if(way && job.Time<10)return;
            Carry(a,null);job.Step=JobStep.Take;job.Time=0;job.Friend=FriendAtWork(a);a.Haste=1;
        }
        Turn(a,Stage.At(place.X,place.Y),dt*3);ImportedTamagochi.FindPose(art,this,TamagochiFindGesture.Pat,Mathf.PosMod(job.Time,1.6f),1.6f);Face(a,TamagochiExpression.Happy);
        if(job.Time<1.6f*(job.Strokes+1))return;
        job.Strokes++;float amount=CampSources.Stroke(state,job.Friend);state.Energy=Math.Max(0,state.Energy-.5f);var work=state.Work??=new();work.Building=Math.Min(1000,work.Building+.35f);Stroke(a.Pet.Pet.Id,amount);
    }
    private void Stroke(string who,float amount)
    {
        if(Record.Under is not {} up)return;
        bool done=Record.Work(who,amount);Stage.Improve(Record);if(!done)return;
        Built=up.Title;foreach(var b in cast.Values)if(b.Job is {Strokes:>0})(b.Pet.Pet.State.Work??=new()).Works++;
        Stage.Show(Record);DeedLength=Math.Min(DeedLength,DeedTime+4);
    }
    // The person by the stone helps, too; also when everybody else is tired.
    private void HeroBuilds(float dt){if(Deed!=CampDeed.Build || Record.Under==null)return;heroStroke+=dt;if(heroStroke<2)return;heroStroke=0;Stroke("hero/"+GameContext.ActiveCharacter,.45f);}
    private string WorkResult(CampDeed deed)
    {
        if(deed==CampDeed.Build)return Built.Length>0 ? "Finished: "+Built+"!" : Record.Under is {} u ? $"{u.Title}: {(int)(100*Record.Progress/Record.Needed)} %" : "";
        return brought.Count==0 && cast.Values.Any(a=>a.Job is {Step:not (JobStep.Done or JobStep.Rest)}) ? "Broken off. What was not home yet lies where it was." : brought.Count==0 ? "Nobody felt like it, or there is no room left." : string.Join("  ·  ",brought.Select(b=>$"{Words.In(ResourceKit.Title(b.Key))} +{b.Value}"));
    }
}
