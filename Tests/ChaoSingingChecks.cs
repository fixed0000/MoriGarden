using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mori;

// G.4 deterministic checks of singing (no engine): the lesson in the shared catalog and schedule,
// learning 0 → 5 one level per finished lesson, the cap, booked levels and single grants across
// editor edits and saves, the shared creative mastery table and free-time policy, and the songbook:
// five levels of the same themes that differ in length, accuracy, rhythm, ornaments and voice, checked
// on the rendered audio itself (pitch of every note, high-frequency content, clipping, soft ends).
internal static class ChaoSingingChecks
{
    private static PetState Owner(int residents=4)
    {
        var owner=new PetState{Name="Mori"};owner.GardenEggs.Clear();
        for(int i=0;i<residents;i++)owner.GardenEggs.Add(new GardenEggState{Id="r"+i,Hatched=true,Color="White",Chao=new PetState{Name="Pupil "+i}});
        return owner;
    }

    internal static void Run(Action<bool,string> check)
    {
        var config=AcademyConfig.Default;
        var singing=ChaoLessonCatalog.Find(ChaoLessonCatalog.Singing)!;
        // ---- Catalog and schedule ----
        check(singing is {Implemented:true,MaxLevel:5,Category:LessonCategory.Singing,Stage:"G.4",Autonomy:"sing"} &&
              ChaoCreativeSkills.Find(ChaoLessonCatalog.Singing)==ChaoCreativeSkills.Singing,"singing: implemented lesson 0–5 in the shared catalog and the creative skill list");
        check(config.Schedule.SequenceEqual(new[]{ChaoLessonCatalog.Flute,ChaoLessonCatalog.Singing,ChaoLessonCatalog.Drawing,ChaoLessonCatalog.Dancing}) && config.LessonSeconds==600 && config.ScheduleSeconds==1800 && config.Seats==4,
            "schedule: Flute, Singing, Drawing and Dancing take turns; 600 s lessons, 1800 s period, 4 seats unchanged");
        check(ChaoAcademy.ScheduledAt(0).Id==ChaoLessonCatalog.Flute && ChaoAcademy.ScheduledAt(1800).Id==ChaoLessonCatalog.Singing &&
              ChaoAcademy.ScheduledAt(3599.9).Id==ChaoLessonCatalog.Singing && ChaoAcademy.ScheduledAt(3600).Id==ChaoLessonCatalog.Drawing && ChaoAcademy.ScheduledAt(5400).Id==ChaoLessonCatalog.Dancing &&
              ChaoAcademy.ScheduledAt(7200).Id==ChaoLessonCatalog.Flute && ChaoAcademy.ScheduledAt(9000).Id==ChaoLessonCatalog.Singing,"schedule: Singing in the second period of every four");
        check(ChaoLessonCatalog.All.Where(l=>l.Id is not (ChaoLessonCatalog.Flute or ChaoLessonCatalog.Singing or ChaoLessonCatalog.Drawing or ChaoLessonCatalog.Dancing)).All(l=>!l.Implemented),
            "the other instruments and the exercise stay planned");

        // ---- Learning 0 → 5 ----
        var owner=Owner(1);var pupil=owner.GardenEggs[0].Chao!;
        void ToSinging(){double p=Math.Floor(owner.Academy.ActiveSeconds/1800)+1;while(p%4!=1)p++;owner.Academy.ActiveSeconds=p*1800;}
        var grants=new List<AcademyGrant>();
        for(int lesson=1;lesson<=5;lesson++)
        {
            ToSinging();
            check(ChaoAcademy.Scheduled(owner).Id==ChaoLessonCatalog.Singing && ChaoAcademy.EnrollProblem(owner,"r0")==null,$"singing lesson {lesson}: the Chao may enrol");
            var booked=ChaoAcademy.Enroll(owner,"r0","garden");
            check(booked.Level==lesson && booked.LessonId==ChaoLessonCatalog.Singing,$"singing lesson {lesson}: the booked level is fixed at enrolment ({lesson})");
            for(int step=0;step<600;step++)grants.AddRange(ChaoAcademy.Advance(owner,1));
            check(ChaoAcademy.Level(pupil,ChaoLessonCatalog.Singing)==lesson && grants.Count==lesson,$"singing lesson {lesson}: one finished lesson = exactly one level");
            ChaoAcademy.Collect(owner,"r0");
        }
        ToSinging();
        check(ChaoAcademy.EnrollProblem(owner,"r0") is {} top && top.Contains("top level (5)") && ChaoAcademy.Level(pupil,ChaoLessonCatalog.Singing)==5,
            "singing at level 5: enrolment refused with a notice, the level never exceeds 5");
        owner.Academy.ActiveSeconds=Math.Floor(owner.Academy.ActiveSeconds/7200)*7200+7200;
        check(ChaoAcademy.Scheduled(owner).Id==ChaoLessonCatalog.Flute && ChaoAcademy.EnrollProblem(owner,"r0")==null,"a singing master may still take the flute lesson");
        pupil.Skills[ChaoLessonCatalog.Singing]=9;ChaoAcademy.ValidateSkills(pupil);
        check(ChaoAcademy.Level(pupil,ChaoLessonCatalog.Singing)==5,"validation clamps singing to 5");

        // ---- Booked level, schedule change, editor edits, one grant ----
        var school=Owner(2);ToSchool(school);var a=school.GardenEggs[0].Chao!;var b=school.GardenEggs[1].Chao!;
        a.Skills[ChaoLessonCatalog.Singing]=2;
        var sa=ChaoAcademy.Enroll(school,"r0","garden");var sb=ChaoAcademy.Enroll(school,"r1","garden");
        check(sa.Level==3 && sb.Level==1,"booked levels: level 2 books 3, a beginner books 1");
        school.Academy.ActiveSeconds+=1700;ChaoAcademy.Advance(school,200); // the schedule turns to the flute during the lesson
        check(ChaoAcademy.Scheduled(school).Id!=ChaoLessonCatalog.Singing && sa.LessonId==ChaoLessonCatalog.Singing && sa.Status==AcademyStudentStatus.Learning,
            "a schedule change keeps the started singing lesson");
        a.Skills[ChaoLessonCatalog.Singing]=0;a.Skills.Remove(ChaoLessonCatalog.Singing); // editor sets 0 during the lesson
        b.Skills[ChaoLessonCatalog.Singing]=4;                                             // editor raises a beginner during the lesson
        // Save and load mid-lesson.
        var dir=Path.Combine(Path.GetTempPath(),"MoriSingTests-"+Guid.NewGuid());
        try
        {
            Directory.CreateDirectory(dir);var file=Path.Combine(dir,"pet.json");
            SaveStore.Save(file,school);var loaded=SaveStore.Load(file,out _);
            var la=ChaoAcademy.Enrollment(loaded,"r0")!;
            check(la.LessonId==ChaoLessonCatalog.Singing && la.Level==3 && Math.Abs(la.ProgressSeconds-200)<.01 && la.Status==AcademyStudentStatus.Learning,
                "save/load restores an unfinished singing lesson (booked level and progress)");
            var g=ChaoAcademy.Advance(loaded,400);
            var ra=loaded.GardenEggs[0].Chao!;var rb=loaded.GardenEggs[1].Chao!;
            check(g.Count==2 && ChaoAcademy.Level(ra,ChaoLessonCatalog.Singing)==3 && ChaoAcademy.Level(rb,ChaoLessonCatalog.Singing)==4,
                "completion grants the booked level once: an editor 0 gets the booked 3, an editor 4 is never lowered or raised again");
            check(ChaoAcademy.Advance(loaded,600).Count==0,"a finished lesson never grants twice");
            SaveStore.Save(file,loaded);var again=SaveStore.Load(file,out _);
            again.GardenEggs[0].Chao!.Skills[ChaoLessonCatalog.Singing]=1; // editor lowers after the grant
            check(ChaoAcademy.Advance(again,600).Count==0 && ChaoAcademy.Level(again.GardenEggs[0].Chao!,ChaoLessonCatalog.Singing)==1,
                "a replayed or edited save after the grant pays nothing again");
        }
        finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
        var old=new PetState();old.Skills.Clear();
        check(ChaoAcademy.Level(old,ChaoLessonCatalog.Singing)==0 && ChaoCreativeSkills.Level(old,ChaoCreativeSkills.Singing)==0,"an old save without Singing reads level 0");
        bool refusedTooHigh;try{ChaoAcademy.ValidateEditor(ChaoLessonCatalog.Singing,6);refusedTooHigh=false;}catch(ArgumentException){refusedTooHigh=true;}
        bool okFive;try{ChaoAcademy.ValidateEditor(ChaoLessonCatalog.Singing,5);ChaoAcademy.ValidateEditor(ChaoLessonCatalog.Singing,0);okFive=true;}catch(ArgumentException){okFive=false;}
        check(refusedTooHigh && okFive,"editor validation: Singing 0–5 accepted, 6 refused");

        // ---- Shared creative mastery ----
        var levels=Enumerable.Range(0,6).Select(ChaoCreativeSkills.Mastery).ToArray();
        bool rising=true;
        for(int l=1;l<=5;l++)
            rising&=levels[l].Accuracy>levels[l-1].Accuracy && levels[l].RhythmStability>levels[l-1].RhythmStability && levels[l].Length>levels[l-1].Length &&
                levels[l].Complexity>levels[l-1].Complexity && levels[l].Confidence>levels[l-1].Confidence && levels[l].Expressiveness>levels[l-1].Expressiveness;
        check(rising && !levels[0].Learned && levels[5].Accuracy==1,"mastery table: every quality rises with every level");

        // ---- Free-time policy ----
        CreativeDesire Desire(PetState s,int near=0,double now=1000,double ready=0,bool recent=false)=>
            ChaoCreativePolicy.Evaluate(s,"r-policy",ChaoCreativeSkills.Singing,new CreativeContext(now,ready,near,true,recent));
        PetState Singer(int level,int chatty=0,int solitude=0,int energetic=0)
        {
            var s=new PetState{Name="Singer",Energy=90,Fullness=90,Personality=new ChaoPersonality()};s.Skills[ChaoLessonCatalog.Singing]=level;
            s.Personality.Chatty=chatty;s.Personality.Solitude=solitude;s.Personality.Energetic=energetic;return s;
        }
        check(!Desire(Singer(0)).Wants && Desire(Singer(1)).Wants,"policy: only a Chao that learned singing wants to sing");
        check(!Desire(Singer(3),now:100,ready:200).Wants,"policy: no singing during the re-use period");
        var tired=Singer(3);tired.Energy=25;var hungry=Singer(3);hungry.Fullness=15;
        check(!Desire(tired).Wants && !Desire(hungry).Wants,"policy: a tired or hungry Chao does not sing");
        float p1=Desire(Singer(1)).Probability,p5=Desire(Singer(5)).Probability;
        check(p5>p1 && p5/p1<1.35f,"policy: the level changes the wish only a little (p5/p1 < 1.35)");
        check(Desire(Singer(3,chatty:80,energetic:60)).Probability>Desire(Singer(3,chatty:-60,energetic:-60)).Probability*1.5f,"policy: a chatty, energetic Chao sings more often");
        var calm=Singer(3,solitude:80);var social=Singer(3,solitude:-80,chatty:50);
        check(Desire(calm,near:3).Probability<Desire(calm,near:0).Probability*.6f && Desire(social,near:3).Probability>Desire(social,near:0).Probability,
            "policy: a solitary Chao prefers to sing alone, a sociable one likes an audience");
        check(Desire(Singer(3),recent:true).Probability<Desire(Singer(3)).Probability*.6f,"policy: having just sung lowers the wish");
        check(new[]{Singer(5,chatty:100,energetic:100)}.All(s=>Desire(s,near:3).Probability<=ChaoCreativePolicy.MaximumProbability),"policy: the wish is capped (singing never dominates)");
        foreach(var kind in ChaoIllnessCatalog.All)
        {
            var sick=Singer(3);ChaoHealth.Infect(sick,kind.Id,600);
            bool hoarse=kind.Gesture is ChaoSymptomGesture.Cough or ChaoSymptomGesture.Sneeze or ChaoSymptomGesture.WipeNose or ChaoSymptomGesture.Hiccup;
            var d=Desire(sick);
            check(hoarse ? !d.Wants : d.Wants && d.Probability<Desire(Singer(3)).Probability*.5f,
                $"policy: illness {kind.Id} "+(hoarse ? "takes the voice away" : "lowers the wish to sing"));
        }
        var showing=Singer(3);ChaoHealth.Infect(showing,ChaoIllnessCatalog.All.First(k=>k.Gesture==ChaoSymptomGesture.Scratch).Id,600);
        ChaoHealth.Ensure(showing).ShowingSymptom="rash";
        check(!Desire(showing).Wants,"policy: never sing while a symptom is shown");
        double cooldown=ChaoCreativeSkills.Cooldown(ChaoCreativeSkills.Singing,"r0");
        check(cooldown>=150*.75 && cooldown<=150*1.25,"re-use period: configurable 150 s ± 25 % per Chao");

        // ---- Songbook ----
        var voice=new SongVoice(1,1);
        var theme=ChaoSongbook.Theme("meadow");
        var perf=Enumerable.Range(1,5).Select(l=>ChaoSongbook.Perform(theme,l,voice,"r0")).ToArray();
        check(ChaoSongbook.Themes.Count>=4 && ChaoSongbook.Themes.Select(t=>string.Join(",",t.Phrase.Select(n=>n.Semitones))).Distinct().Count()==ChaoSongbook.Themes.Count,
            "four different original themes");
        check(Enumerable.Range(0,4).Select(i=>ChaoSongbook.ThemeFor("r0",i).Id).Distinct().Count()==4 && ChaoSongbook.ThemeFor("r0",0).Id==ChaoSongbook.ThemeFor("r0",4).Id,
            "a Chao moves through every theme in turn");
        check(perf[2].Notes.Select(n=>n.Semitones).SequenceEqual(theme.Phrase.Select(n=>n.Semitones)) &&
              perf[0].Notes.Select(n=>n.Semitones).SequenceEqual(theme.Phrase.Take(4).Select(n=>n.Semitones)),"levels are variants of one theme (level 1 = its opening motif, level 3 = the whole tune)");
        bool longer=true,steadier=true,cleaner=true;
        for(int l=1;l<5;l++)
        {
            longer&=perf[l].Seconds>perf[l-1].Seconds && perf[l].Notes.Count>=perf[l-1].Notes.Count;
            cleaner&=perf[l].Notes.Max(n=>Math.Abs(n.CentsError))<perf[l-1].Notes.Max(n=>Math.Abs(n.CentsError)) || perf[l].Notes.All(n=>n.CentsError==0);
            steadier&=perf[l].Legato>perf[l-1].Legato && perf[l].Breathiness<perf[l-1].Breathiness;
        }
        check(longer,"levels: every level sings longer (L1 "+perf[0].Seconds.ToString("0.0")+" s … L5 "+perf[4].Seconds.ToString("0.0")+" s)");
        check(cleaner && perf[4].Notes.All(n=>n.CentsError==0) && perf[0].Notes.Max(n=>Math.Abs(n.CentsError))<=55,"levels: intonation slips shrink to none at 5 and stay bounded at 1");
        check(steadier,"levels: smoother legato and less breathy voice level by level");
        check(perf[3].Notes.Count(n=>n.Ornament)>=1 && perf[4].Notes.Count(n=>n.Ornament)>=2 && perf[2].Notes.All(n=>!n.Ornament) &&
              perf[3].Notes.Max(n=>n.VibratoCents)>perf[2].Notes.Max(n=>n.VibratoCents) && perf[4].Notes.Max(n=>n.VibratoCents)>perf[3].Notes.Max(n=>n.VibratoCents),
            "levels 4–5: ornaments and vibrato; level 5 sings the answering phrase");
        float Timing(SongPerformance p,SongTheme t)
        {
            float beat=p.Notes.Zip(ChaoSongbook.Score(t,p.Level)).Select(z=>z.First.Seconds/z.Second.Beats).OrderBy(x=>x).ElementAt(p.Notes.Count/2);
            return p.Notes.Zip(ChaoSongbook.Score(t,p.Level)).Where(z=>!z.First.Ornament).Average(z=>Math.Abs(z.First.Seconds/(z.Second.Beats*beat)-1));
        }
        check(Timing(perf[0],theme)>Timing(perf[2],theme) && Timing(perf[2],theme)>=Timing(perf[3],theme),"levels: the rhythm gets steadier");
        var again1=ChaoSongbook.Render(ChaoSongbook.Perform(theme,1,voice,"r0"),voice);var first1=ChaoSongbook.Render(perf[0],voice);
        check(again1.Samples.SequenceEqual(first1.Samples),"rendering is deterministic (same Chao, theme, level → the same performance)");
        var other=ChaoSongbook.Perform(theme,1,voice,"r1");
        check(!other.Notes.Select(n=>n.CentsError).SequenceEqual(perf[0].Notes.Select(n=>n.CentsError)),"another Chao slips differently (controlled, not identical)");

        // ---- Measured on the rendered audio ----
        foreach(var t in ChaoSongbook.Themes)
            for(int l=1;l<=5;l++)
            {
                var p=ChaoSongbook.Perform(t,l,voice,"r0");var audio=ChaoSongbook.Render(p,voice);
                var errors=MeasuredErrors(audio).ToArray();
                float peak=audio.Samples.Max(Math.Abs);
                float hf=HighFrequencyShare(audio.Samples);
                float edgeIn=Rms(audio.Samples,0,(int)(.004f*SongAudio.Rate)),edgeOut=Rms(audio.Samples,audio.Samples.Length-(int)(.01f*SongAudio.Rate),audio.Samples.Length);
                check(errors.Length>=Math.Min(3,p.Notes.Count(n=>!n.Ornament)) && errors.All(e=>Math.Abs(e.Measured-e.Intended)<9),
                    $"{t.Id} L{l}: every measured note pitch matches the intended one within 9 cents ({errors.Length} notes)");
                check(peak<=.56f && hf<.02f,$"{t.Id} L{l}: no clipping (peak {peak:0.00}) and soft timbre (energy above 6 kHz {hf*100:0.00} %)");
                check(edgeIn<.02f && edgeOut<.01f,$"{t.Id} L{l}: soft start and natural end, no cut");
                if(l==5)check(errors.All(e=>Math.Abs(e.Measured)<8),$"{t.Id} L5: exact intonation (max {errors.Max(e=>Math.Abs(e.Measured)):0.0} cents)");
                if(l==1)check(errors.Count(e=>Math.Abs(e.Measured)>20)>=1,$"{t.Id} L1: audible, controlled slips ({errors.Count(e=>Math.Abs(e.Measured)>20)} notes off by > 20 cents)");
                // Mouth sync: open on sung notes, lower in the beginner's hesitation.
                var mid=p.Notes.Where(n=>!n.Ornament).Select(n=>audio.MouthAt(n.Start+n.Seconds*.5f)).ToArray();
                check(mid.Average()>.6f && audio.MouthAt(p.Seconds+.2f)<.05f,$"{t.Id} L{l}: the mouth opens with the voice (mean {mid.Average():0.00}) and closes after the song");
                if(l==1){var gap=p.Notes[2];check(audio.MouthAt(gap.Start-gap.Gap*.5f)<.35f,$"{t.Id} L1: the mouth closes in the hesitation");}
            }
        if(Environment.GetEnvironmentVariable("MORI_SING_DEMO") is {Length:>0} demo)Demo(demo);
    }

    private static void ToSchool(PetState owner){owner.Academy.ActiveSeconds=1800;}

    // Intended vs measured pitch (cents from the written note) of every note long enough to measure.
    private static IEnumerable<(float Intended,float Measured)> MeasuredErrors(SongAudio audio)
    {
        var p=audio.Performance;
        foreach(var n in p.Notes)
        {
            if(n.Ornament || n.Seconds<.2f)continue;
            float from=n.Start+Math.Max(.1f,n.Seconds*.12f),to=n.Start+Math.Max(.16f,n.Seconds*.34f);
            if(n.VibratoCents>0)to=Math.Min(to,n.Start+n.Seconds*.35f);
            if(to-from<.05f)continue;
            float f=Pitch(audio.Samples,(int)(from*SongAudio.Rate),(int)(to*SongAudio.Rate));
            if(f<=0)continue;
            yield return (n.CentsError,1200*MathF.Log2(f/p.Hz(n,written:true)));
        }
    }
    // YIN pitch estimate of a window.
    private static float Pitch(float[] x,int from,int to)
    {
        int n=to-from,minLag=SongAudio.Rate/1500,maxLag=SongAudio.Rate/320;
        if(n<maxLag*2)return 0;
        int w=n-maxLag;var d=new double[maxLag+1];
        for(int lag=1;lag<=maxLag;lag++){double sum=0;for(int i=0;i<w;i++){double e=x[from+i]-x[from+i+lag];sum+=e*e;}d[lag]=sum;}
        double run=0;var cm=new double[maxLag+1];cm[0]=1;
        for(int lag=1;lag<=maxLag;lag++){run+=d[lag];cm[lag]=run>0 ? d[lag]*lag/run : 1;}
        int best=-1;
        for(int lag=minLag;lag<maxLag;lag++)if(cm[lag]<.15 && cm[lag]<=cm[lag-1] && cm[lag]<=cm[lag+1]){best=lag;break;}
        if(best<0){best=minLag;for(int lag=minLag;lag<=maxLag;lag++)if(cm[lag]<cm[best])best=lag;}
        double a=cm[best-1],b=cm[best],c=cm[Math.Min(maxLag,best+1)];
        double shift=(a-2*b+c)!=0 ? .5*(a-c)/(a-2*b+c) : 0;
        return (float)(SongAudio.Rate/(best+shift));
    }
    private static float HighFrequencyShare(float[] x)
    {
        // Two cascaded one-pole high-passes at 6 kHz.
        float k=MathF.Exp(-MathF.Tau*6000f/SongAudio.Rate);
        float lp1=0,lp2=0;double hi=0,all=0;
        foreach(var s in x){lp1=lp1*k+s*(1-k);float h1=s-lp1;lp2=lp2*k+h1*(1-k);float h2=h1-lp2;hi+=h2*h2;all+=s*s;}
        return all>0 ? (float)(hi/all) : 0;
    }
    private static float Rms(float[] x,int from,int to){double s=0;for(int i=Math.Max(0,from);i<Math.Min(x.Length,to);i++)s+=x[i]*x[i];return (float)Math.Sqrt(s/Math.Max(1,to-from));}

    // Demonstration files for listening: every level of one theme by one voice, then all five in a row.
    private static void Demo(string dir)
    {
        Directory.CreateDirectory(dir);
        var voice=SongVoice.For("demo-mori",null);
        var theme=ChaoSongbook.Theme("meadow");
        var all=new List<float>();
        for(int l=1;l<=5;l++)
        {
            var audio=ChaoSongbook.Render(ChaoSongbook.Perform(theme,l,voice,"demo-mori"),voice);
            File.WriteAllBytes(Path.Combine(dir,$"singing-level-{l}.wav"),audio.Wav());
            all.AddRange(audio.Samples);all.AddRange(new float[SongAudio.Rate]);
            Console.WriteLine("DEMO "+audio.Performance.Describe());
        }
        var joined=new SongAudio{Samples=all.ToArray(),Mouth=Array.Empty<float>(),Performance=ChaoSongbook.Perform(theme,5,voice,"demo-mori")};
        File.WriteAllBytes(Path.Combine(dir,"singing-levels-1-to-5.wav"),joined.Wav());
        foreach(var t in ChaoSongbook.Themes)
            File.WriteAllBytes(Path.Combine(dir,$"singing-theme-{t.Id}-level-5.wav"),ChaoSongbook.Render(ChaoSongbook.Perform(t,5,voice,"demo-mori"),voice).Wav());
    }
}
