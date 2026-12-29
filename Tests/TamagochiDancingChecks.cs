using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mori;

// G.6 deterministic checks of dancing (no engine): the lesson in the shared catalog and the four-lesson
// schedule, learning 0 → 5 one level per finished lesson with the cap and single grants, saves without
// dancing, the shared creative policy, and the dance book: both families at every level measured over the
// whole dance (length, number and difficulty of moves, evenness of the rhythm, accuracy of the marks,
// pauses, gestures, a clear ending), steps that stay within the limits of the feet and always come home,
// the sitting variant, the lesson phrases and stable individual taste.
internal static class TamagochiDancingChecks
{
    private static PetState Owner(int residents=4)
    {
        var owner=new PetState{Name="Mori"};owner.GardenEggs.Clear();
        for(int i=0;i<residents;i++)owner.GardenEggs.Add(new GardenEggState{Id="r"+i,Hatched=true,Color="White",Tamagochi=new PetState{Name="Pupil "+i}});
        return owner;
    }
    private static IEnumerable<(float At,DanceSample S)> Samples(DancePerformance d,float step=.02f){for(float t=0;t<d.Seconds;t+=step)yield return (t,d.At(t));}
    private static float Range(IEnumerable<float> v){var a=v.ToArray();return a.Max()-a.Min();}
    private static readonly string[] Pets={"r0","r1","r2","r3","main","white","blue-7","pip"};

    internal static void Run(Action<bool,string> check)
    {
        var config=AcademyConfig.Default;const string Id=TamagochiLessonCatalog.Dancing;
        var dancing=TamagochiLessonCatalog.Find(Id)!;
        // ---- Catalog and schedule ----
        check(Id=="dancing" && dancing is {Implemented:true,MaxLevel:5,Title:"Dancing",Category:LessonCategory.Dancing,Stage:"G.6",Autonomy:"dance"} &&
              TamagochiCreativeSkills.Find(Id)==TamagochiCreativeSkills.Dancing && TamagochiCreativeSkills.All.Count(s=>s.LessonId==Id)==1,"dancing: implemented lesson 0–5 in the shared catalog and the creative skill list");
        check(config.Schedule.SequenceEqual(new[]{TamagochiLessonCatalog.Flute,TamagochiLessonCatalog.Singing,TamagochiLessonCatalog.Drawing,Id}) && config is {LessonSeconds:600,ScheduleSeconds:1800,Seats:4},
            "schedule: Dancing after Drawing; 600 s lessons, 1800 s period, 4 seats unchanged");
        check(TamagochiAcademy.ScheduledAt(5399).Id==TamagochiLessonCatalog.Drawing && TamagochiAcademy.ScheduledAt(5400).Id==Id && TamagochiAcademy.ScheduledAt(7199).Id==Id && TamagochiAcademy.ScheduledAt(7200).Id==TamagochiLessonCatalog.Flute,
            "schedule: the fourth period teaches dancing, then the cycle starts over");
        // ---- Learning 0 → 5 ----
        var owner=Owner(1);var pupil=owner.GardenEggs[0].Tamagochi!;
        void ToDancing(PetState o){double p=Math.Floor(o.Academy.ActiveSeconds/1800)+1;while(p%4!=3)p++;o.Academy.ActiveSeconds=p*1800;}
        int granted=0;
        for(int lesson=1;lesson<=5;lesson++)
        {
            ToDancing(owner);
            check(TamagochiAcademy.EnrollProblem(owner,"r0")==null,$"dancing lesson {lesson}: the Pet may enrol");
            var booked=TamagochiAcademy.Enroll(owner,"r0","garden");
            check(booked.Level==lesson && booked.LessonId==Id && TamagochiAcademy.CollectProblem(owner,"r0") is {} early && early.Contains("still learning"),$"dancing lesson {lesson}: the target level is fixed at enrolment ({lesson}); no early collection");
            for(int step=0;step<599;step++)granted+=TamagochiAcademy.Advance(owner,1).Count;
            check(TamagochiAcademy.Level(pupil,Id)==lesson-1,$"dancing lesson {lesson}: nothing is learned by watching or before the end");
            granted+=TamagochiAcademy.Advance(owner,1).Count;
            check(TamagochiAcademy.Level(pupil,Id)==lesson && granted==lesson,$"dancing lesson {lesson}: one finished lesson = exactly one level");
            granted+=TamagochiAcademy.Advance(owner,900).Count;TamagochiAcademy.Collect(owner,"r0");
            check(TamagochiAcademy.Level(pupil,Id)==lesson && granted==lesson && TamagochiAcademy.Enrollment(owner,"r0")==null,$"dancing lesson {lesson}: more time and the collection grant nothing");
        }
        ToDancing(owner);
        check(TamagochiAcademy.EnrollProblem(owner,"r0") is {} top && top.Contains("top level (5)"),"dancing at level 5: enrolment refused with a notice");
        owner.Academy.ActiveSeconds+=1800;
        check(TamagochiAcademy.EnrollProblem(owner,"r0")==null,"a master dancer may still take the other lessons");
        // ---- Saves ----
        var dir=Path.Combine(Path.GetTempPath(),"MoriDanceTests-"+Guid.NewGuid());
        try
        {
            Directory.CreateDirectory(dir);var file=Path.Combine(dir,"pet.json");
            var school=Owner(2);ToDancing(school);school.GardenEggs[0].Tamagochi!.Skills[Id]=2;
            var a=TamagochiAcademy.Enroll(school,"r0","garden");TamagochiAcademy.Advance(school,1500>600 ? 250 : 0);
            SaveStore.Save(file,school);
            string text=File.ReadAllText(file);
            var loaded=SaveStore.Load(file,out _);var la=TamagochiAcademy.Enrollment(loaded,"r0")!;
            check(la.LessonId==Id && la.Level==3 && Math.Abs(la.ProgressSeconds-250)<.01 && TamagochiAcademy.Level(loaded.GardenEggs[0].Tamagochi!,Id)==2,"save/load restores the unfinished dancing lesson and the level");
            check(TamagochiAcademy.Advance(loaded,350).Count==1 && TamagochiAcademy.Level(loaded.GardenEggs[0].Tamagochi!,Id)==3 && TamagochiAcademy.Advance(loaded,900).Count==0,"after loading the lesson is granted once");
            SaveStore.Save(file,loaded);var again=SaveStore.Load(file,out _);
            check(TamagochiAcademy.Advance(again,900).Count==0 && TamagochiAcademy.Level(again.GardenEggs[0].Tamagochi!,Id)==3,"loading a finished lesson grants nothing");
            // An old save knows nothing of dancing.
            var old=System.Text.Json.Nodes.JsonNode.Parse(text)!.AsObject();
            void Strip(System.Text.Json.Nodes.JsonNode? n)
            {
                if(n is System.Text.Json.Nodes.JsonObject o){o.Remove(Id);foreach(var (_,v) in o.ToArray())Strip(v);}
                else if(n is System.Text.Json.Nodes.JsonArray l)foreach(var v in l)Strip(v);
            }
            Strip(old);old.Remove("Academy");File.WriteAllText(file,old.ToJsonString());
            var before=SaveStore.Load(file,out _);
            check(TamagochiAcademy.Level(before,Id)==0 && before.GardenEggs.All(e=>TamagochiAcademy.Level(e.Tamagochi!,Id)==0),"an old save without Dancing reads level 0 for everyone");
        }
        finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
        pupil.Skills[Id]=9;TamagochiAcademy.ValidateSkills(pupil);check(TamagochiAcademy.Level(pupil,Id)==5,"validation clamps dancing to 5");
        bool Throws(int level){try{TamagochiAcademy.ValidateEditor(Id,level);return false;}catch(ArgumentException){return true;}}
        check(Throws(6) && Throws(-1) && !Throws(0) && !Throws(5),"editor validation: Dancing 0–5 accepted, −1 and 6 refused");
        check(TamagochiCreativeSkills.ClassAttemptLevel(2,3,.2f)==2 && TamagochiCreativeSkills.ClassAttemptLevel(2,3,.8f)==3,"in class a pupil dances at its own level, later at the booked one");

        // ---- Free-time policy ----
        CreativeDesire Desire(PetState s,string id="r-policy",int near=0,double now=1000,double ready=0,bool recent=false)=>
            TamagochiCreativePolicy.Evaluate(s,id,TamagochiCreativeSkills.Dancing,new CreativeContext(now,ready,near,true,recent));
        PetState Dancer(int level,int energetic=0,int carefree=0,int solitude=0)
        {
            var s=new PetState{Name="Dancer",Energy=90,Fullness=90,Personality=new TamagochiPersonality()};s.Skills[Id]=level;
            s.Personality.Energetic=energetic;s.Personality.Carefree=carefree;s.Personality.Solitude=solitude;return s;
        }
        check(!Desire(Dancer(0)).Wants && Enumerable.Range(1,5).All(l=>Desire(Dancer(l)).Wants),"policy: level 0 never dances, levels 1–5 may");
        check(!Desire(Dancer(3),now:100,ready:200).Wants,"policy: no dance during the re-use period");
        var tired=Dancer(3);tired.Energy=34;var hungry=Dancer(3);hungry.Fullness=24;
        check(!Desire(tired).Wants && !Desire(hungry).Wants,"policy: too tired (under 35) or too hungry (under 25) to dance");
        float p1=Desire(Dancer(1)).Probability,p5=Desire(Dancer(5)).Probability;
        check(p5>p1 && p5/p1<1.35f,$"policy: the level changes the wish only a little ({p1:0.000} → {p5:0.000})");
        check(Desire(Dancer(3,energetic:80,carefree:60)).Probability>Desire(Dancer(3,energetic:-60,carefree:-60)).Probability*1.4f,"policy: a lively, carefree Pet dances more often");
        check(Desire(Dancer(3),recent:true).Probability<Desire(Dancer(3)).Probability*.6f,"policy: having just done it lowers the wish");
        var low=Dancer(3);low.Joy=5;low.Fun=5;var glad=Dancer(3);glad.Joy=90;glad.Fun=40;
        check(Desire(glad).Probability!=Desire(low).Probability && Desire(Dancer(5,100,100),near:3).Probability<=TamagochiCreativePolicy.MaximumProbability,"policy: mood counts and the wish is capped");
        foreach(var kind in TamagochiIllnessCatalog.All)
        {
            var sick=Dancer(3);TamagochiHealth.Infect(sick,kind.Id,600);var d=Desire(sick);
            check(!d.Wants || d.Probability<Desire(Dancer(3)).Probability*.3f,$"policy: with {kind.Id} a Pet hardly dances");
            TamagochiHealth.Ensure(sick).ShowingSymptom="x";check(!Desire(sick).Wants,$"policy: never while a symptom of {kind.Id} shows");
        }
        var waits=Pets.Select(p=>TamagochiCreativeSkills.Cooldown(TamagochiCreativeSkills.Dancing,p)).ToArray();
        check(waits.All(w=>w is >=180 and <=240) && waits.Distinct().Count()==waits.Length && waits.SequenceEqual(Pets.Select(p=>TamagochiCreativeSkills.Cooldown(TamagochiCreativeSkills.Dancing,p))),
            $"re-use period: 180–240 garden seconds, each Pet its own ({string.Join(" ",waits.Select(w=>w.ToString("0")))})");

        // ---- The dance book: all six qualities, both families, eight Pets ----
        check(TamagochiDanceBook.Families.Count==2 && TamagochiDanceBook.AllMoves.Select(m=>m.Id).Distinct().Count()==TamagochiDanceBook.AllMoves.Count && TamagochiDanceBook.AllMoves.Count>=14,"two original dance families from sixteen moves and endings");
        foreach(string family in TamagochiDanceBook.Families)
        {
            var table=Enumerable.Range(1,5).Select(l=>Pets.Select(p=>TamagochiDanceBook.Perform(family,l,p)).ToArray()).ToArray();
            string All(Func<DancePerformance,float> f,string format)=>string.Join(" → ",table.Select(row=>row.Average(f).ToString(format)));
            bool Rises(Func<DancePerformance,float> f,bool falls=false)=>Enumerable.Range(1,4).All(i=>falls ? table[i].Average(f)<table[i-1].Average(f)-1e-5f : table[i].Average(f)>table[i-1].Average(f)+1e-5f);
            float Beats(DancePerformance d)=>d.Parts.Sum(p=>p.Move.Beats);
            check(Rises(Beats) && Rises(d=>d.Seconds),$"{family} length: {All(Beats,"0.0")} beats, {All(d=>d.Seconds,"0.0")} s");
            float Hardest(DancePerformance d)=>d.Parts.Max(p=>p.Move.Complexity);
            float Mean(DancePerformance d)=>d.Parts.Sum(p=>p.Move.Complexity*p.Move.Beats)/Beats(d);float Kinds(DancePerformance d)=>d.Parts.Select(p=>p.Move.Id).Distinct().Count();
            check(Rises(Hardest) && Rises(Mean) && Enumerable.Range(1,4).All(i=>table[i].Average(Kinds)>=table[i-1].Average(Kinds)) && table[4].Average(Kinds)>=table[0].Average(Kinds)*2,$"{family} complexity: hardest move {All(Hardest,"0.00")}, on average {All(Mean,"0.00")}, different moves {All(d=>d.Parts.Select(p=>p.Move.Id).Distinct().Count(),"0.0")}");
            // Rhythm: how unevenly the beats of the whole dance fall (spread of the length of one beat).
            float Uneven(DancePerformance d)
            {
                var beats=new List<float>();
                foreach(var p in d.Parts)
                {
                    float last=0;int next=1;
                    for(float t=0;t<=p.Seconds && next<=p.Move.Beats;t+=.004f)if(d.At(p.Start+t).Beat>=next-1e-3f){beats.Add(t-last);last=t;next++;}
                }
                float mean=beats.Average();return MathF.Sqrt(beats.Average(b=>(b-mean)*(b-mean)))/mean;
            }
            check(Rises(Uneven,falls:true) && table[4].All(d=>Uneven(d)<.03f),$"{family} rhythm: spread of a beat {All(d=>Uneven(d)*100,"0.0")} %");
            // Accuracy: how far the feet land beside the marks of the move, and how unlike the two paws are.
            float Beside(DancePerformance d)
            {
                float size=.70f+.30f*d.Mastery.Confidence;var off=new List<float>();
                foreach(var s in d.LeftSwings.Concat(d.RightSwings))
                {
                    var marks=d.Parts.SelectMany(p=>p.Move.Steps.Select(q=>(X:q.X*size*(p.Mirrored ? -1 : 1),Z:q.Z*size)));
                    off.Add(marks.Min(m=>MathF.Sqrt((m.X-s.To.X)*(m.X-s.To.X)+(m.Z-s.To.Z)*(m.Z-s.To.Z))));
                }
                return off.Count==0 ? 0 : off.Average()*1000;
            }
            check(table[4].All(d=>Beside(d)<.001f) && Enumerable.Range(1,4).All(i=>table[i].Average(d=>d.Parts.Average(p=>MathF.Abs(p.PawError)))<table[i-1].Average(d=>d.Parts.Average(p=>MathF.Abs(p.PawError)))) && table[0].Average(Beside)>table[2].Average(Beside),
                $"{family} accuracy: feet beside the marks {All(Beside,"0.0")} mm, paws uneven {All(d=>d.Parts.Average(p=>MathF.Abs(p.PawError))*100,"0")} %");
            // Confidence: pauses between the moves, size of the steps.
            check(table[0].All(d=>d.Parts.Take(d.Parts.Count-1).All(p=>p.Pause>.4f)) && table[1].All(d=>d.Parts.Any(p=>p.Pause>.2f)) && table.Skip(2).All(r=>r.All(d=>d.Parts.All(p=>p.Pause==0))) && Rises(d=>-d.Wobble),
                $"{family} confidence: pauses {All(d=>d.Parts.Sum(p=>p.Pause),"0.0")} s, unsteadiness {All(d=>d.Wobble*100,"0")} %");
            // Expressiveness: how far body and paws open over the whole dance.
            float Open(DancePerformance d){var s=Samples(d,.05f).Select(x=>x.S.Body).ToArray();return Range(s.Select(b=>b.Left.Raise))+Range(s.Select(b=>b.Right.Raise))+Range(s.Select(b=>b.Left.Open))+Range(s.Select(b=>b.Right.Open))+Range(s.Select(b=>b.Roll))+Range(s.Select(b=>b.HeadYaw));}
            check(Rises(Open),$"{family} expressiveness: gestures open {All(Open,"0.00")}");
            string EndOf(int l)=>table[l-1][0].Parts[^1].Move.Id;
            check(EndOf(1)=="end-nod" && EndOf(3)=="end-open" && EndOf(5)=="end-bow" && table.All(r=>r.All(d=>d.Parts[^1].Move.Id.StartsWith("end-") && d.Parts.Count(p=>p.Move.Id.StartsWith("end-"))==1)),$"{family}: every dance has one clear ending (nod, open paws, bow)");
            check(table[0].All(d=>d.Parts.Count is >=3 and <=6) && table[2].All(d=>d.Parts.Any(p=>p.Move.Id is "side" or "travel")) && table[4].All(d=>d.Phrases>=3 && d.Parts.Any(p=>p.Mirrored) && d.Parts.Any(p=>!p.Mirrored)),
                $"{family}: level 1 a few single moves; level 3 with side steps; level 5 several phrases with a variation to the other side ({table[4][0].Phrases} phrases)");
            // More than turning round or stepping on the spot.
            check(table[2].All(d=>d.Travel>.05f) && table[4].All(d=>d.Parts.Count(p=>p.Move.Id=="round")<=1 && Range(Samples(d).Select(x=>x.S.X))>.06f),$"{family}: travels out and home ({table[4][0].Travel*100:0} cm of the model), not a spin or running on the spot");
        }
        // ---- Every step of every dance: within reach of the feet, home at the end, nothing jumps ----
        foreach(int level in new[]{1,2,3,4,5})
        {
            float side=0,reach=0,lift=0,jump=0,both=0,home=0;int count=0;
            foreach(string family in TamagochiDanceBook.Families)foreach(string pet in Pets)foreach(int number in new[]{0,1,2})
            {
                var d=TamagochiDanceBook.Perform(family,level,pet,number);DanceSample? was=null;count++;
                foreach(var (at,s) in Samples(d,1/60f))
                {
                    foreach(var foot in new[]{s.Left,s.Right})
                    {
                        float dx=foot.X-s.X,dz=foot.Z-s.Z,c=MathF.Cos(-s.Yaw),n=MathF.Sin(-s.Yaw);
                        side=MathF.Max(side,MathF.Abs(dx*c+dz*n));reach=MathF.Max(reach,MathF.Abs(-dx*n+dz*c));lift=MathF.Max(lift,foot.Lift);
                    }
                    if(!s.Left.Planted && !s.Right.Planted)both++;
                    if(was is {} w)jump=MathF.Max(jump,MathF.Max(MathF.Abs(s.X-w.X)+MathF.Abs(s.Z-w.Z),MathF.Abs(s.Body.Left.Raise-w.Body.Left.Raise)*.1f+MathF.Abs(s.Body.Roll-w.Body.Roll)*.1f));
                    was=s;
                }
                var end=d.At(d.Seconds);home=MathF.Max(home,MathF.Abs(end.X)+MathF.Abs(end.Z)+MathF.Abs(MathF.IEEERemainder(end.Yaw,MathF.Tau)));
                if(d.Seconds>45)throw new Exception("a dance longer than 45 s");
            }
            check(side<=.0195f && reach<=.09f && lift<=.03f,$"level {level}: {count} dances keep every foot under the body (side {side*1000:0.0} mm of 20, ahead {reach*1000:0} mm of 90, lift {lift*1000:0} mm)");
            check(both==0 && home<1e-4f && jump<.02f,$"level {level}: always one foot on the ground (no jumps), every dance comes home, nothing jumps between frames");
        }
        // ---- Sitting ----
        foreach(string family in TamagochiDanceBook.Families)
        {
            var sit=Enumerable.Range(1,5).Select(l=>TamagochiDanceBook.Perform(family,l,"r1",0,true)).ToArray();
            check(sit.All(d=>d.Sitting && d.LeftSwings.Count==0 && d.RightSwings.Count==0 && d.Travel==0) && Enumerable.Range(1,4).All(i=>sit[i].Seconds>sit[i-1].Seconds && sit[i].Parts.Max(p=>p.Move.Complexity)>=sit[i-1].Parts.Max(p=>p.Move.Complexity)),
                $"{family} sitting: gestures of the same scale without one step ({string.Join(" → ",sit.Select(d=>d.Seconds.ToString("0.0")))} s)");
        }
        // ---- Individual, stable, not random ----
        var once=TamagochiDanceBook.Perform(TamagochiDanceBook.Meadow,2,"r2",4);var twice=TamagochiDanceBook.Perform(TamagochiDanceBook.Meadow,2,"r2",4);
        check(Samples(once,.1f).Zip(Samples(twice,.1f)).All(z=>z.First.S.Equals(z.Second.S)) && once.Seconds==twice.Seconds,"the same Pet, level and number: the same dance, frame for frame");
        check(TamagochiDanceBook.Perform(TamagochiDanceBook.Meadow,2,"r3",4).Seconds!=once.Seconds && Pets.Select(p=>TamagochiDanceBook.Perform(TamagochiDanceBook.Meadow,3,p).BeatSeconds).Distinct().Count()==Pets.Length,"every Pet has its own tempo and its own slips");
        var tastes=Enumerable.Range(0,200).Select(i=>TamagochiDanceBook.Favourite("pet-"+i)).ToArray();
        check(tastes.Count(t=>t==TamagochiDanceBook.Meadow) is >60 and <140 && Pets.All(p=>TamagochiDanceBook.Favourite(p)==TamagochiDanceBook.Favourite(p)) &&
              Pets.All(p=>Enumerable.Range(0,9).Count(n=>TamagochiDanceBook.FamilyFor(p,n)==TamagochiDanceBook.Favourite(p))==6),"each Pet keeps one favourite dance (two of three), both dances are liked");
        // ---- Lesson phrases ----
        for(int round=0;round<TamagochiDanceBook.LessonCount;round++)
        {
            var teacher=TamagochiDanceBook.PerformLesson(round,5,"teacher");
            var pupils=Enumerable.Range(1,5).Select(l=>TamagochiDanceBook.PerformLesson(round,l,"r0")).ToArray();
            check(pupils.All(p=>MathF.Abs(p.Seconds-teacher.Seconds)<.01f && p.Parts.Count==teacher.Parts.Count) && TamagochiDanceBook.PerformLesson(round,3,"r0",true).LeftSwings.Count==0 && MathF.Abs(TamagochiDanceBook.PerformLesson(round,3,"r0",true).Seconds-teacher.Seconds)<.01f,
                $"lesson phrase {round+1}: teacher and pupils of every level, sitting ones too, share one length ({teacher.Seconds:0.0} s)");
            check(pupils[4].Parts.Select(p=>p.Move.Id).SequenceEqual(teacher.Parts.Select(p=>p.Move.Id)) && pupils[0].Parts.Count(p=>p.Move.Id=="sway")>=pupils[4].Parts.Count(p=>p.Move.Id=="sway") && pupils.Max(p=>p.Travel)<.30f,
                $"lesson phrase {round+1}: the pupils repeat the teacher's moves as well as they can, within their place");
        }
        check(Enumerable.Range(0,TamagochiDanceBook.LessonCount).Select(r=>string.Join(",",TamagochiDanceBook.PerformLesson(r,5,"t").Parts.Select(p=>p.Move.Id))).Distinct().Count()==TamagochiDanceBook.LessonCount,"the lesson phrases differ");
        check(Enumerable.Range(0,6).Select(TamagochiDanceBook.LevelText).Distinct().Count()==6,"every level has its own description for the editor");
    }
}
