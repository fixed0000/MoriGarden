using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Mori;

// G.3A deterministic checks of the unified learning system (no engine): catalog, shared configuration,
// cyclic schedule on active time, enrolment rules, one/four/five pupils, progress, completion granted
// exactly once, collection only after the lesson, schedule change during a lesson, save/load, home
// area, mastered one-time lessons and the editor's shared validation.
internal static class TamagochiAcademyChecks
{
    private static PetState Owner(int residents=4)
    {
        var owner=new PetState{Name="Mori"};owner.GardenEggs.Clear();
        for(int i=0;i<residents;i++)owner.GardenEggs.Add(new GardenEggState{Id="r"+i,Hatched=true,Color="White",Tamagochi=new PetState{Name="Pupil "+i}});
        return owner;
    }

    internal static void Run(Action<bool,string> check)
    {
        var config=AcademyConfig.Default;
        // ---- Catalog and configuration ----
        check(config.LessonSeconds==600 && config.ScheduleSeconds==1800 && config.Seats==4,"academy configuration: lesson 600 s, schedule period 1800 s, 4 seats (one shared record)");
        check(TamagochiLessonCatalog.All.Select(l=>l.Id).Distinct().Count()==TamagochiLessonCatalog.All.Count,"lesson ids are unique stable keys");
        var categories=TamagochiLessonCatalog.All.GroupBy(l=>l.Category).ToDictionary(g=>g.Key,g=>g.ToList());
        check(categories[LessonCategory.Singing].Single().MaxLevel==5 && categories[LessonCategory.Drawing].Single().MaxLevel==5 &&
              categories[LessonCategory.Dancing].Single() is {MaxLevel:5,Implemented:true} &&
              categories[LessonCategory.Instrument].Count>=2 && categories[LessonCategory.Instrument].All(l=>l.OneTime) &&
              categories[LessonCategory.Exercise].Count>=1,
            "catalog: Singing, Drawing and Dancing up to 5 levels, separate one-time instruments, exercise");
        check(TamagochiLessonCatalog.Implemented.Select(l=>l.Id).OrderBy(id=>id).SequenceEqual(new[]{TamagochiLessonCatalog.Flute,TamagochiLessonCatalog.Singing,TamagochiLessonCatalog.Drawing,TamagochiLessonCatalog.Dancing}.OrderBy(id=>id)) &&
              config.Schedule.SequenceEqual(new[]{TamagochiLessonCatalog.Flute,TamagochiLessonCatalog.Singing,TamagochiLessonCatalog.Drawing,TamagochiLessonCatalog.Dancing}),
            "flute, singing, drawing and dancing (G.6) have a complete behaviour, so the schedule offers only real lessons");
        check(TamagochiLessonCatalog.All.All(l=>l.Completion==LessonCompletion.GrantBookedLevel && l.Autonomy.Length>0),"one completion rule and an autonomy link for every lesson");
        bool refused;try{new AcademyConfig(600,1800,4,new[]{"instrument-drums"}).Checked();refused=false;}catch(ArgumentException){refused=true;}
        check(refused,"a schedule with a not implemented lesson is refused");

        // ---- Schedule on active time ----
        // A two-subject cycle (unchecked: the second subject is planned, not implemented) shows the rotation.
        var two=new AcademyConfig(600,1800,4,new[]{TamagochiLessonCatalog.Flute,"instrument-drums"});
        check(TamagochiAcademy.ScheduledAt(1799,two).Id==TamagochiLessonCatalog.Flute && TamagochiAcademy.ScheduledAt(1800,two).Id=="instrument-drums" && TamagochiAcademy.ScheduledAt(3600,two).Id==TamagochiLessonCatalog.Flute,
            "the schedule rotates every 1800 active seconds and starts over");
        check(TamagochiAcademy.ScheduledAt(0).Id==TamagochiLessonCatalog.Flute && TamagochiAcademy.ScheduledAt(1799.9).Id==TamagochiLessonCatalog.Flute,"the current lesson is chosen by active school time");
        var s=Owner();s.Academy.ActiveSeconds=1700;
        check(Math.Abs(TamagochiAcademy.NextChangeIn(s)-100)<1e-6,"the next schedule change is counted in active seconds");

        // ---- One Tamagochi: enrol, learn, finish, collect ----
        var owner=Owner();
        check(TamagochiAcademy.EnrollProblem(owner,"r0")==null,"a free hatched Tamagochi may join the current lesson");
        var booking=TamagochiAcademy.Enroll(owner,"r0","garden");
        check(booking.Level==1 && booking.Status==AcademyStudentStatus.Learning && booking.Seat==0 && TamagochiAcademy.Learning(owner,"r0") && booking.HomeArea=="garden",
            "enrolment books the next level, a seat and the home area");
        check(TamagochiAcademy.EnrollProblem(owner,"r0")!.Contains("already in a lesson"),"the same Tamagochi cannot be enrolled twice");
        check(TamagochiAcademy.CollectProblem(owner,"r0")!.Contains("still learning"),"a pupil cannot be taken before the lesson ends");
        var grants=TamagochiAcademy.Advance(owner,599.9f);
        check(grants.Count==0 && TamagochiAcademy.Learning(owner,"r0") && Math.Abs(TamagochiAcademy.Remaining(booking)-.1)<1e-3,"599.9 s of active time: still learning");
        grants=TamagochiAcademy.Advance(owner,.2f);
        var r0=TamagochiAcademy.Resolve(owner,"r0")!;
        check(grants.Count==1 && grants[0].Before==0 && grants[0].After==1 && TamagochiAcademy.Level(r0,TamagochiLessonCatalog.Flute)==1 && booking.Status==AcademyStudentStatus.Completed && booking.Granted,
            "after 600 s the lesson completes and grants Flute level 1");
        for(int i=0;i<10;i++)grants.AddRange(TamagochiAcademy.Advance(owner,60));
        check(grants.Count==1 && TamagochiAcademy.Level(r0,TamagochiLessonCatalog.Flute)==1 && TamagochiAcademy.AtSchool(owner,"r0"),"a finished pupil waits at school; time never grants a second time");
        check(TamagochiAcademy.EnrollProblem(owner,"r0")!.Contains("waiting"),"a finished pupil is not enrolled again until collected");
        var collected=TamagochiAcademy.Collect(owner,"r0");
        check(collected.Status==AcademyStudentStatus.Collected && !TamagochiAcademy.AtSchool(owner,"r0") && collected.HomeArea=="garden" && owner.Academy.Receipts.Contains(collected.Id),
            "collection releases the pupil to its home area and keeps a receipt");
        check(TamagochiAcademy.EnrollProblem(owner,"r0")!.Contains("already learned"),"a mastered one-time lesson cannot be booked again");

        // ---- Four pupils, the fifth is refused ----
        var full=Owner(5);
        foreach(var id in new[]{"main","r0","r1","r2"})TamagochiAcademy.Enroll(full,id,id=="main" ? "garden" : "garden");
        check(full.Academy.Students.Select(p=>p.Seat).OrderBy(x=>x).SequenceEqual(new[]{0,1,2,3}),"four pupils take four different seats");
        check(TamagochiAcademy.EnrollProblem(full,"r3")!.Contains("full"),"the fifth Tamagochi is refused: the class is full");
        TamagochiAcademy.Advance(full,600);
        check(full.Academy.Students.All(p=>p.Granted) && new[]{"main","r0","r1","r2"}.All(id=>TamagochiAcademy.Level(TamagochiAcademy.Resolve(full,id)!,TamagochiLessonCatalog.Flute)==1),
            "four pupils finish together, each granted once");

        // ---- Eligibility ----
        var mixed=Owner(1);mixed.GardenEggs.Add(new GardenEggState{Id="egg",Hatched=false,Tamagochi=PetState.NewEgg(new Random(3))});
        mixed.GardenEggs.Add(new GardenEggState{Id="cocoon",Hatched=true,Tamagochi=new PetState{Name="Cocoon",CocoonSeconds=5}});
        check(TamagochiAcademy.EnrollProblem(mixed,"missing")!.Contains("not in your garden") && TamagochiAcademy.EnrollProblem(mixed,"egg")!.Contains("not in your garden") &&
              TamagochiAcademy.EnrollProblem(mixed,"cocoon")!.Contains("cannot attend"),"unknown ids, unhatched eggs and cocoons are refused");

        // ---- Schedule change during a lesson keeps the booked subject ----
        var change=Owner(2);change.Academy.ActiveSeconds=1500;
        var early=TamagochiAcademy.Enroll(change,"r0","garden",two);
        TamagochiAcademy.Advance(change,400,two);
        check(TamagochiAcademy.Scheduled(change,two).Id=="instrument-drums" && early.LessonId==TamagochiLessonCatalog.Flute && early.Status==AcademyStudentStatus.Learning,
            "the schedule turns to the next subject during the lesson; the booked lesson stays");
        check(TamagochiAcademy.EnrollProblem(change,"r1",two)!.Contains("not available"),"a planned subject on the schedule takes no pupils");
        TamagochiAcademy.Advance(change,200,two);
        check(early.Status==AcademyStudentStatus.Completed && TamagochiAcademy.Level(TamagochiAcademy.Resolve(change,"r0")!,TamagochiLessonCatalog.Flute)==1,"the lesson begun before the change still completes with its own subject");

        // ---- Editor changes during a lesson never add a second level ----
        var edited=Owner(1);var lesson=TamagochiAcademy.Enroll(edited,"r0","garden");
        TamagochiAcademy.Resolve(edited,"r0")!.Skills[TamagochiLessonCatalog.Flute]=1;
        var editGrants=TamagochiAcademy.Advance(edited,600);
        check(editGrants.Single().Before==1 && editGrants.Single().After==1 && TamagochiAcademy.Level(TamagochiAcademy.Resolve(edited,"r0")!,TamagochiLessonCatalog.Flute)==1,
            "a level set by the editor during the lesson is not added to again");
        lesson.Granted=false;lesson.Status=AcademyStudentStatus.Learning;
        check(TamagochiAcademy.Advance(edited,600).Count==0 && lesson.Granted,"a reset enrollment cannot pay twice: the receipt is kept");
        check(Throws(()=>TamagochiAcademy.ValidateEditor("instrument-drums",1)) && Throws(()=>TamagochiAcademy.ValidateEditor(TamagochiLessonCatalog.Flute,2)) &&
              Throws(()=>TamagochiAcademy.ValidateEditor("unknown",1)) && !Throws(()=>TamagochiAcademy.ValidateEditor(TamagochiLessonCatalog.Flute,0)),
            "editor validation: implemented skills only, within 0..MaxLevel");

        // ---- Time: invalid intervals, no change at 0 ----
        var clock=Owner(1);TamagochiAcademy.Enroll(clock,"r0","garden");
        check(Throws(()=>TamagochiAcademy.Advance(clock,float.NaN)) && Throws(()=>TamagochiAcademy.Advance(clock,-1)) && TamagochiAcademy.Advance(clock,0).Count==0 && clock.Academy.ActiveSeconds==0,
            "invalid intervals are refused; a zero step (pause) advances nothing");

        // ---- Save and load keep progress, receipts and skills ----
        var saved=Owner(2);TamagochiAcademy.Enroll(saved,"r0","garden");TamagochiAcademy.Enroll(saved,"main","coastal-cove");TamagochiAcademy.Advance(saved,250);
        var dir=Path.Combine(Path.GetTempPath(),"MoriAcademy-"+Guid.NewGuid().ToString("N"));
        try
        {
            var file=Path.Combine(dir,"pet.json");SaveStore.Save(file,saved);var read=SaveStore.Load(file,out var note);
            var a=TamagochiAcademy.Enrollment(read,"r0");var m=TamagochiAcademy.Enrollment(read,"main");
            check(note=="" && a!=null && m!=null && Math.Abs(a.ProgressSeconds-250)<1e-6 && a.Status==AcademyStudentStatus.Learning && m.HomeArea=="coastal-cove" && Math.Abs(read.Academy.ActiveSeconds-250)<1e-6,
                "save and load keep each lesson's progress, its status and home area");
            TamagochiAcademy.Advance(read,350);
            SaveStore.Save(file,read);var again=SaveStore.Load(file,out _);
            check(TamagochiAcademy.Level(TamagochiAcademy.Resolve(again,"r0")!,TamagochiLessonCatalog.Flute)==1 && again.Academy.Students.All(p=>p.Granted) && again.Academy.Receipts.Count==2,
                "a lesson resumed after loading completes from the saved progress; skills and receipts are saved");
            TamagochiAcademy.Advance(again,600);
            check(TamagochiAcademy.Level(TamagochiAcademy.Resolve(again,"r0")!,TamagochiLessonCatalog.Flute)==1,"loading never grants again");
        }
        finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}

        // ---- Validation of corrupt or stale data ----
        var corrupt=Owner(2);
        corrupt.Academy.Students.Add(new AcademyEnrollment{TamagochiId="ghost",LessonId=TamagochiLessonCatalog.Flute,Level=1});
        corrupt.Academy.Students.Add(new AcademyEnrollment{TamagochiId="r0",LessonId="unknown",Level=1});
        corrupt.Academy.Students.Add(new AcademyEnrollment{TamagochiId="r1",LessonId=TamagochiLessonCatalog.Flute,Level=1,Seat=9,ProgressSeconds=double.NaN});
        corrupt.Academy.Students.Add(new AcademyEnrollment{TamagochiId="r1",LessonId=TamagochiLessonCatalog.Flute,Level=1,Seat=1});
        TamagochiAcademy.Resolve(corrupt,"r0")!.Skills["unknown-skill"]=3;TamagochiAcademy.Resolve(corrupt,"r0")!.Skills[TamagochiLessonCatalog.Flute]=7;
        corrupt.Validate();
        var kept=corrupt.Academy.Students.Single();
        check(kept.TamagochiId=="r1" && kept.Seat==0 && kept.ProgressSeconds==0,"stale pupils, unknown lessons and duplicates are dropped; seats and progress are repaired");
        var skills=TamagochiAcademy.Resolve(corrupt,"r0")!.Skills;
        check(!skills.ContainsKey("unknown-skill") && skills[TamagochiLessonCatalog.Flute]==1,"unknown skills are dropped and levels clamped to the lesson's maximum");
        var old=new PetState();old.Academy=null!;old.Skills=null!;old.Validate();
        check(old.Academy!=null && old.Skills!=null && old.Academy.Students.Count==0,"old saves without academy data load with an empty school");

        // ---- Tamagochi Editor bridge: lessons are published; skill levels are edited with shared validation ----
        string bridgeDir=Path.Combine(Path.GetTempPath(),"MoriAcademyBridge-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(bridgeDir);
        try
        {
            var host=Owner(2);host.Validate();
            TamagochiAcademy.Enroll(host,"r0","garden");TamagochiAcademy.Advance(host,150);
            System.Collections.Generic.Dictionary<string,PetState> Roster(){var r=new System.Collections.Generic.Dictionary<string,PetState>{{"main",host}};foreach(var e in host.GardenEggs)r[e.Id]=e.Tamagochi!;return r;}
            var roster=Roster();var bridge=new TamagochiEditorBridge(bridgeDir);bridge.Poll(roster,true);
            string statePath=Path.Combine(bridgeDir,"tamagochi-editor-state.json"),requestPath=Path.Combine(bridgeDir,"tamagochi-editor-request.json");
            JsonNode State()=>JsonNode.Parse(File.ReadAllText(statePath))!;
            JsonNode Row(string id)=>State()["tamagochi"]!.AsArray().First(c=>c!["id"]!.GetValue<string>()==id)!;
            var pupil=Row("r0")["lessons"]!["enrollment"]!;
            check(pupil["lessonId"]!.GetValue<string>()==TamagochiLessonCatalog.Flute && Math.Abs(pupil["progressSeconds"]!.GetValue<double>()-150)<.01 &&
                Math.Abs(pupil["secondsLeft"]!.GetValue<double>()-450)<.01 && pupil["status"]!.GetValue<string>()=="Learning" && pupil["homeArea"]!.GetValue<string>()=="garden",
                "editor: the pupil's lesson, progress, time left, status and home are published");
            var published=Row("main")["lessons"]!["skills"]!.AsArray();
            check(published.Count==TamagochiLessonCatalog.All.Count && published.Single(x=>x!["id"]!.GetValue<string>()==TamagochiLessonCatalog.Flute)!["implemented"]!.GetValue<bool>() &&
                State()["academy"]!["currentLesson"]!.GetValue<string>()==TamagochiLessonCatalog.Flute && Row("r1")["lessons"]!["enrollment"]==null,
                "editor: every skill with its level and maximum, the academy schedule; no lesson for a Tamagochi not at school");
            int n=0;
            PetState? Send(string target,JsonObject extra)
            {
                var request=new JsonObject{["session"]=State()["session"]!.GetValue<string>(),["id"]="academy-"+(++n),["target"]=target};
                foreach(var (k,v) in extra)request[k]=v?.DeepClone();
                File.WriteAllText(requestPath,request.ToJsonString());
                var updated=bridge.Poll(roster,true);
                if(updated!=null){if(target=="main")host=updated;else host.GardenEggs.Single(e=>e.Id==target).Tamagochi=updated;roster=Roster();}
                return updated;
            }
            var applied=Send("r0",new JsonObject{["skills"]=new JsonObject{[TamagochiLessonCatalog.Flute]=1}});
            check(applied!=null && TamagochiAcademy.Level(applied,TamagochiLessonCatalog.Flute)==1 && State()["status"]!.GetValue<string>()=="Applied","editor: a pupil's flute level is set during its lesson");
            check(Send("r1",new JsonObject{["skills"]=new JsonObject{["instrument-drums"]=1}})==null && State()["status"]!.GetValue<string>().Contains("not implemented"),"editor: a planned lesson's level is refused");
            check(Send("r1",new JsonObject{["skills"]=new JsonObject{[TamagochiLessonCatalog.Flute]=2}})==null && State()["status"]!.GetValue<string>().Contains("between 0 and 1"),"editor: a level above the maximum is refused");
            check(Send("r1",new JsonObject{["skills"]=new JsonObject{[TamagochiLessonCatalog.Flute]=.5}})==null && State()["status"]!.GetValue<string>().Contains("whole number"),"editor: a fractional level is refused");
            check(Send("main",new JsonObject{["academy"]=new JsonObject{["ActiveSeconds"]=0}})==null && State()["status"]!.GetValue<string>().Contains("Unknown editor request section"),"editor: the academy session cannot be edited");
            var editorGrants=TamagochiAcademy.Advance(host,450);
            check(editorGrants.Count==1 && editorGrants[0].Before==1 && editorGrants[0].After==1 && TamagochiAcademy.Level(TamagochiAcademy.Resolve(host,"r0")!,TamagochiLessonCatalog.Flute)==1 && TamagochiAcademy.Advance(host,600).Count==0,
                "editor: finishing the lesson after the edit grants once and never adds to the edited level");
        }
        finally{if(Directory.Exists(bridgeDir))Directory.Delete(bridgeDir,true);}
    }

    private static bool Throws(Action action){try{action();return false;}catch(Exception e) when (e is ArgumentException or InvalidOperationException){return true;}}
}
