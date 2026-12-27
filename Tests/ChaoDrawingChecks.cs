using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mori;

// G.5 deterministic checks of drawing (no engine): the lesson in the shared catalog and the three-lesson
// schedule, learning 0 → 5 one level per finished lesson with the cap and single grants, the shared
// creative policy for drawing, the composer (five visibly different levels of one theme, different
// drawings of one theme, recognisable parts, gradual appearance, the crayon's path), the idea chooser
// (preferences and memories raise a theme's chance, never decide it) and the album (save/load, old
// saves, pictures that never change when the author improves).
internal static class ChaoDrawingChecks
{
    private static PetState Owner(int residents=4)
    {
        var owner=new PetState{Name="Mori"};owner.GardenEggs.Clear();
        for(int i=0;i<residents;i++)owner.GardenEggs.Add(new GardenEggState{Id="r"+i,Hatched=true,Color="White",Chao=new PetState{Name="Pupil "+i}});
        return owner;
    }
    private static ChaoDrawingRecord Rec(string theme,int level,int seed,string subject="",string tint="")=>
        new(){Id=$"t-{theme}-{level}-{seed}",AuthorId="r0",AuthorName="Pupil",Theme=theme,Subject=subject,SubjectName=subject,Tint=tint,Level=level,Seed=seed};
    private static float Diff(DrawingCanvas a,DrawingCanvas b)
    {
        double sum=0;for(int i=0;i<a.Pixels.Length;i+=4)sum+=Math.Abs(a.Pixels[i]-b.Pixels[i])+Math.Abs(a.Pixels[i+1]-b.Pixels[i+1])+Math.Abs(a.Pixels[i+2]-b.Pixels[i+2]);
        return (float)(sum/(a.Pixels.Length/4*3*255.0));
    }
    // How shaky the outlines are: mean distance of each point from the average of its neighbours.
    private static float Wobble(DrawingComposition c)
    {
        double sum=0;int n=0;
        foreach(var s in c.Strokes.Where(s=>!s.Fill && s.Points.Length>12))
            for(int i=3;i<s.Points.Length-3;i++)
            {
                var mean=new DrawPoint(0,0);for(int k=-3;k<=3;k++)mean+=s.Points[i+k];mean*=1/7f;
                sum+=(s.Points[i]-mean).Length;n++;
            }
        return n==0 ? 0 : (float)(sum/n);
    }

    internal static void Run(Action<bool,string> check)
    {
        var config=AcademyConfig.Default;
        var drawing=ChaoLessonCatalog.Find(ChaoLessonCatalog.Drawing)!;
        // ---- Catalog and schedule ----
        check(drawing is {Implemented:true,MaxLevel:5,Category:LessonCategory.Drawing,Stage:"G.5",Autonomy:"draw"} &&
              ChaoCreativeSkills.Find(ChaoLessonCatalog.Drawing)==ChaoCreativeSkills.Drawing,"drawing: implemented lesson 0–5 in the shared catalog and the creative skill list");
        check(config.Schedule.SequenceEqual(new[]{ChaoLessonCatalog.Flute,ChaoLessonCatalog.Singing,ChaoLessonCatalog.Drawing}) && config.LessonSeconds==600 && config.ScheduleSeconds==1800 && config.Seats==4,
            "schedule: Flute, Singing, Drawing in turn; 600 s lessons, 1800 s period, 4 seats unchanged");
        check(Enumerable.Range(0,7).Select(p=>ChaoAcademy.ScheduledAt(p*1800+1).Id).SequenceEqual(new[]{ChaoLessonCatalog.Flute,ChaoLessonCatalog.Singing,ChaoLessonCatalog.Drawing,
            ChaoLessonCatalog.Flute,ChaoLessonCatalog.Singing,ChaoLessonCatalog.Drawing,ChaoLessonCatalog.Flute}),"schedule: the three lessons rotate every 1800 active seconds");

        // ---- Learning 0 → 5 ----
        var owner=Owner(1);var pupil=owner.GardenEggs[0].Chao!;
        void ToDrawing(){double p=Math.Floor(owner.Academy.ActiveSeconds/1800)+1;while(p%3!=2)p++;owner.Academy.ActiveSeconds=p*1800;}
        int grantCount=0;
        for(int lesson=1;lesson<=5;lesson++)
        {
            ToDrawing();
            check(ChaoAcademy.Scheduled(owner).Id==ChaoLessonCatalog.Drawing && ChaoAcademy.EnrollProblem(owner,"r0")==null,$"drawing lesson {lesson}: the Chao may enrol");
            var booked=ChaoAcademy.Enroll(owner,"r0","garden");
            check(booked.Level==lesson && booked.LessonId==ChaoLessonCatalog.Drawing,$"drawing lesson {lesson}: the booked level is fixed at enrolment ({lesson})");
            for(int step=0;step<599;step++)grantCount+=ChaoAcademy.Advance(owner,1).Count;
            check(ChaoAcademy.Level(pupil,ChaoLessonCatalog.Drawing)==lesson-1,$"drawing lesson {lesson}: no level before the lesson is over");
            grantCount+=ChaoAcademy.Advance(owner,1).Count;
            check(ChaoAcademy.Level(pupil,ChaoLessonCatalog.Drawing)==lesson && grantCount==lesson,$"drawing lesson {lesson}: one finished lesson = exactly one level");
            ChaoAcademy.Collect(owner,"r0");
        }
        ToDrawing();
        check(ChaoAcademy.EnrollProblem(owner,"r0") is {} top && top.Contains("top level (5)") && ChaoAcademy.Level(pupil,ChaoLessonCatalog.Drawing)==5,
            "drawing at level 5: enrolment refused with a notice, the level never exceeds 5");
        pupil.Skills[ChaoLessonCatalog.Drawing]=8;ChaoAcademy.ValidateSkills(pupil);
        check(ChaoAcademy.Level(pupil,ChaoLessonCatalog.Drawing)==5,"validation clamps drawing to 5");
        // An unfinished lesson survives a schedule change and a save.
        var school=Owner(2);school.Academy.ActiveSeconds=3600;
        var sa=ChaoAcademy.Enroll(school,"r0","garden");
        school.Academy.ActiveSeconds+=1700;ChaoAcademy.Advance(school,250);
        check(ChaoAcademy.Scheduled(school).Id!=ChaoLessonCatalog.Drawing && sa.LessonId==ChaoLessonCatalog.Drawing && sa.Status==AcademyStudentStatus.Learning,"a schedule change keeps the started drawing lesson");
        var dir=Path.Combine(Path.GetTempPath(),"MoriDrawTests-"+Guid.NewGuid());
        try
        {
            Directory.CreateDirectory(dir);var file=Path.Combine(dir,"pet.json");
            SaveStore.Save(file,school);var loaded=SaveStore.Load(file,out _);
            var la=ChaoAcademy.Enrollment(loaded,"r0")!;
            check(la.LessonId==ChaoLessonCatalog.Drawing && la.Level==1 && Math.Abs(la.ProgressSeconds-250)<.01 && la.Status==AcademyStudentStatus.Learning,
                "save/load restores an unfinished drawing lesson (booked level and progress)");
            check(ChaoAcademy.Advance(loaded,350).Count==1 && ChaoAcademy.Level(loaded.GardenEggs[0].Chao!,ChaoLessonCatalog.Drawing)==1 && ChaoAcademy.Advance(loaded,600).Count==0,
                "the loaded lesson completes once and grants exactly one level");
        }
        finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
        bool tooHigh;try{ChaoAcademy.ValidateEditor(ChaoLessonCatalog.Drawing,6);tooHigh=false;}catch(ArgumentException){tooHigh=true;}
        bool inRange;try{ChaoAcademy.ValidateEditor(ChaoLessonCatalog.Drawing,0);ChaoAcademy.ValidateEditor(ChaoLessonCatalog.Drawing,5);inRange=true;}catch(ArgumentException){inRange=false;}
        check(tooHigh && inRange,"editor validation: Drawing 0–5 accepted, 6 refused");

        // ---- Free-time policy (the shared creative policy) ----
        CreativeDesire Desire(PetState s,int near=0,bool recent=false)=>ChaoCreativePolicy.Evaluate(s,"r-policy",ChaoCreativeSkills.Drawing,new CreativeContext(1000,0,near,true,recent));
        PetState Drawer(int level,int curious=0,int skillful=0,int energetic=0,int solitude=0)
        {
            var s=new PetState{Name="Drawer",Energy=90,Fullness=90,Personality=new ChaoPersonality()};s.Skills[ChaoLessonCatalog.Drawing]=level;
            s.Personality.Curious=curious;s.Personality.Skillful=skillful;s.Personality.Energetic=energetic;s.Personality.Solitude=solitude;return s;
        }
        check(!Desire(Drawer(0)).Wants && Desire(Drawer(1)).Wants,"policy: only a Chao that learned drawing wants to draw");
        check(Desire(Drawer(5)).Probability/Desire(Drawer(1)).Probability<1.35f,"policy: the level changes the wish to draw only a little");
        check(Desire(Drawer(3,curious:80,skillful:70,energetic:-50)).Probability>Desire(Drawer(3,curious:-60,skillful:-60,energetic:80)).Probability*1.5f,
            "policy: curious, skilful, calm Chao draw more often than restless ones");
        check(Desire(Drawer(3,solitude:80),near:3).Probability<Desire(Drawer(3,solitude:80)).Probability*.7f,"policy: a crowd around makes a solitary Chao less likely to draw");
        check(Desire(Drawer(3),recent:true).Probability<Desire(Drawer(3)).Probability*.6f,"policy: having just drawn lowers the wish");
        var coughing=Drawer(3);ChaoHealth.Infect(coughing,ChaoIllnessCatalog.All.First(k=>k.Gesture==ChaoSymptomGesture.Cough).Id,600);
        check(Desire(coughing).Wants && Desire(coughing).Probability<Desire(Drawer(3)).Probability*.5f,"policy: a cough lowers the wish to draw (the voice is not needed)");
        var showing=Drawer(3);ChaoHealth.Infect(showing,ChaoIllnessCatalog.All.First(k=>k.Gesture==ChaoSymptomGesture.Scratch).Id,600);ChaoHealth.Ensure(showing).ShowingSymptom="rash";
        check(!Desire(showing).Wants,"policy: never draw while a symptom is shown");
        double cooldown=ChaoCreativeSkills.Cooldown(ChaoCreativeSkills.Drawing,"r0");
        check(cooldown>=240*.7 && cooldown<=240*1.3 && ChaoCreativeSkills.Drawing.CooldownSeconds>ChaoCreativeSkills.Singing.CooldownSeconds,"re-use period: configurable 240 s ± 30 % per Chao");

        // ---- Composer: levels ----
        int[] seeds={11,23,47,91,133,177};
        var byLevel=new Dictionary<int,(float Strokes,float Colors,float Wobble,float Ink,float Parts)>();
        foreach(int level in Enumerable.Range(1,5))
        {
            var comps=ChaoDrawingThemes.All.SelectMany(t=>seeds.Select(s=>ChaoDrawingComposer.Compose(Rec(t,level,s,t switch{"fruit"=>FruitKinds.Heart,"toy"=>"beach-ball","animal"=>"rabbit","imagination"=>"rainbow","outing"=>"coastal-cove",_=>""})))).ToArray();
            byLevel[level]=((float)comps.Average(c=>c.Strokes.Count),(float)comps.Average(c=>c.Colors),comps.Average(Wobble),
                comps.Take(12).Average(c=>DrawingCanvas.Render(c,96,72).Inked),(float)comps.Average(c=>c.Parts.Select(p=>p.Name).Distinct().Count()));
        }
        bool more=true,steadier=true,colours=true,fuller=true,richer=true;
        for(int l=2;l<=5;l++)
        {
            more&=byLevel[l].Strokes>byLevel[l-1].Strokes;colours&=byLevel[l].Colors>=byLevel[l-1].Colors;richer&=byLevel[l].Parts>byLevel[l-1].Parts;
            steadier&=seeds.Average(s=>ChaoDrawingComposer.LineError(l,s))<seeds.Average(s=>ChaoDrawingComposer.LineError(l-1,s))*.9f;
        }
        string table=string.Join("; ",byLevel.Select(k=>$"L{k.Key}: {k.Value.Strokes:0.0} strokes, {k.Value.Colors:0.0} colours, line error {seeds.Average(s=>ChaoDrawingComposer.LineError(k.Key,s))*1000:0.00}‰, ink {k.Value.Ink:0.00}, {k.Value.Parts:0.0} kinds of parts"));
        Console.WriteLine("DRAWING_LEVELS "+table);
        check(more,"levels: more strokes (details) at every level");
        check(steadier,"levels: steadier, more accurate lines at every level");
        check(colours && byLevel[1].Colors<=2.01f && byLevel[5].Colors>=4,"levels: more colours (level 1 at most 2, level 5 at least 4)");
        check(richer,"levels: more kinds of parts (details and composition) at every level");
        fuller=Math.Min(byLevel[4].Ink,byLevel[5].Ink)>Math.Max(byLevel[1].Ink,Math.Max(byLevel[2].Ink,byLevel[3].Ink))*1.8f && byLevel[5].Ink>byLevel[4].Ink;
        check(fuller,"levels: the scenes of levels 4–5 fill far more of the page than the simple pictures of levels 1–3");
        var flowers=Enumerable.Range(1,5).Select(l=>DrawingCanvas.Render(ChaoDrawingComposer.Compose(Rec("flower",l,7)))).ToArray();
        bool distinct=true;for(int i=0;i<5;i++)for(int j=i+1;j<5;j++)distinct&=Diff(flowers[i],flowers[j])>.02f;
        check(distinct,"levels: every pair of levels of one theme is visibly different");
        // Recognisable: the expected parts are there from level 2 (level 1 = circles, lines, blobs).
        (string Theme,string Subject,string[] Parts)[] expect={("flower","",new[]{"petal","stem","flower centre"}),("tree","",new[]{"trunk","crown"}),("fruit",FruitKinds.Heart,new[]{"fruit","fruit stem"}),
            ("pond","",new[]{"water"}),("toy","toy-car",new[]{"car body","wheel"}),("chao","",new[]{"chao","chao eye"}),("player","",new[]{"gardener head","gardener body"}),("animal","rabbit",new[]{"animal body","animal head","ear"})};
        foreach(var e in expect)
        {
            var c=ChaoDrawingComposer.Compose(Rec(e.Theme,2,5,e.Subject));
            check(e.Parts.All(p=>c.Parts.Any(x=>x.Name==p)),$"recognisable at level 2: {e.Theme} has {string.Join(", ",e.Parts)}");
        }
        var chao5=ChaoDrawingComposer.Compose(Rec("chao",5,5,"",tint:"668ce2"));
        check(new[]{"chao ball","chao foot","chao smile","chao cheek","chao wing","sky","ground","sun"}.All(p=>chao5.Parts.Any(x=>x.Name==p)),"level 5: a whole scene (sky, ground, sun) around a detailed Chao");
        var simple=ChaoDrawingComposer.Compose(Rec("chao",1,5));
        check(simple.Strokes.Count<=6 && !simple.Parts.Any(p=>p.Name is "sky" or "sun"),"level 1: a few circles, lines and blobs");
        check(ChaoDrawingComposer.Compose(Rec("friends",2,3)).Parts.All(p=>!p.Name.StartsWith("friend")),"a scene needs a sure hand: at level 2 a memory of friends becomes a simple Chao");
        // Child-like at the top: thick crayon lines, a few colours, still some wobble.
        check(chao5.Strokes.All(s=>s.Width>=.011f) && chao5.Colors<=7 && ChaoDrawingComposer.LineError(5,5)>.0005f,"level 5 stays a child's crayon picture (thick lines, at most 7 crayons, a little wobble)");
        // Different drawings of one theme.
        var a1=DrawingCanvas.Render(ChaoDrawingComposer.Compose(Rec("tree",4,1)));var a2=DrawingCanvas.Render(ChaoDrawingComposer.Compose(Rec("tree",4,2)));
        var a3=DrawingCanvas.Render(ChaoDrawingComposer.Compose(Rec("garden",5,3)));var a4=DrawingCanvas.Render(ChaoDrawingComposer.Compose(Rec("garden",5,4)));
        check(Diff(a1,a2)>.02f && Diff(a3,a4)>.02f,"one theme, different drawings (placement, sizes, colours vary by seed)");
        check(ChaoDrawingThemes.Neutral.Count>=6 && ChaoDrawingThemes.All.Count>=10,"theme catalog: flowers, trees, fruit, pond, garden, toys, Chao, the gardener, animals, imagination (+ memory scenes)");

        // ---- Determinism, gradual appearance, the crayon ----
        var record=Rec("animal",4,77,"songbird");
        var c1=ChaoDrawingComposer.Compose(record);var c2=ChaoDrawingComposer.Compose(record);
        var full=DrawingCanvas.Render(c1);
        check(DrawingCanvas.Render(c2).Pixels.SequenceEqual(full.Pixels),"a record always gives the same picture");
        var gradual=new DrawingCanvas();gradual.Begin(c1);var inks=new List<float>();
        for(float t=0;t<=c1.Seconds+.5f;t+=1/30f){gradual.AdvanceTo(t);if(Math.Abs(t-c1.Seconds*.5f)<1/60f)inks.Add(gradual.Inked);}
        check(gradual.Pixels.SequenceEqual(full.Pixels),"drawn frame by frame = drawn at once (no doubled spots)");
        var half=new DrawingCanvas();half.Begin(c1);half.AdvanceTo(c1.Seconds*.5f);
        check(half.Inked>full.Inked*.1f && half.Inked<full.Inked*.9f && c1.InkAt(0)==0 && Math.Abs(c1.InkAt(c1.Seconds+1)-1)<1e-4,"the picture grows gradually (half the time: part of the picture)");
        bool onLine=true;int down=0,up=0;
        for(float t=0;t<c1.Seconds;t+=.05f)
        {
            var pen=c1.PenAt(t);
            if(pen.Down){down++;var s=c1.Strokes[pen.Stroke];float k=(t-s.Start)/s.Seconds;onLine&=(s.At(k)-pen.At).Length<1e-4f;}else up++;
        }
        check(onLine && down>up && up>0,"the crayon is always where the line grows; it lifts between strokes");
        var (min,max)=ChaoDrawingComposer.Duration(5);
        check(Enumerable.Range(1,5).All(l=>{var d=ChaoDrawingComposer.Duration(l);var c=ChaoDrawingComposer.Compose(Rec("garden",l,3));return c.Seconds>=d.Min-.01f && c.Seconds<=d.Max+.01f;}) && min>ChaoDrawingComposer.Duration(1).Max,
            "drawing time grows with the level (8–12 s at level 1 … 24–34 s at level 5)");
        bool hesitant=c1.Strokes.Count>2;
        var l1=ChaoDrawingComposer.Compose(Rec("animal",1,77,"songbird"));var l5=ChaoDrawingComposer.Compose(Rec("animal",5,77,"songbird"));
        float Gaps(DrawingComposition c){var g=new List<float>();for(int i=1;i<c.Strokes.Count;i++)g.Add(c.Strokes[i].Start-c.Strokes[i-1].Start-c.Strokes[i-1].Seconds);return g.Count==0 ? 0 : g.Average();}
        check(hesitant && Gaps(l1)>Gaps(l5)*1.5f,"a beginner hesitates longer between strokes than a master");

        // ---- Ideas: preferences and memories ----
        PetState Author()
        {
            var s=new PetState{Name="Artist",Bond=10,FavoriteToy="",LikesToyCars=false,Personality=new ChaoPersonality()};s.Skills[ChaoLessonCatalog.Drawing]=4;s.History.Seconds=5000;return s;
        }
        Dictionary<string,int> Counts(DrawingIdeaContext ctx,int level=4,int n=400)
        {
            var counts=new Dictionary<string,int>();var rnd=new Random(5);
            for(int i=0;i<n;i++){var idea=ChaoDrawingIdeas.Choose(ctx,level,rnd.NextDouble());counts[idea.Choice.Theme]=counts.GetValueOrDefault(idea.Choice.Theme)+1;}
            return counts;
        }
        var plain=Author();var plainCounts=Counts(new(plain,"r1","garden",Array.Empty<DrawingPeer>()));
        check(plainCounts.Keys.All(k=>ChaoDrawingThemes.Neutral.Contains(k) || k is "fruit" or "toy" or "player") && plainCounts.Count>=5,
            "no memories: neutral themes (and its favourite fruit or toy), several of them");
        var ballFan=Author();for(int i=0;i<6;i++)ballFan.LearnedPreferences.Credit(LearnedItemGroup.Toy,"beach-ball",ballFan.History.Seconds+i*60,"ball-"+i);
        ballFan.History.Seconds+=400;
        var fanIdeas=ChaoDrawingIdeas.Options(new(ballFan,"r1","garden",Array.Empty<DrawingPeer>()),4);
        var fanCounts=Counts(new(ballFan,"r1","garden",Array.Empty<DrawingPeer>()));
        check(fanIdeas.Any(o=>o.Theme=="toy" && o.Subject=="beach-ball") && fanCounts.GetValueOrDefault("toy")>plainCounts.GetValueOrDefault("toy")*2 && fanCounts.Count>=4,
            $"a Chao that often plays with the ball draws the ball more often, but not always (toy {fanCounts.GetValueOrDefault("toy")} vs {plainCounts.GetValueOrDefault("toy")} of 400)");
        var fond=Author();
        fond.History.Record(ChaoMemoryKind.SharedRest,"shared-rest","garden","Rested with Bean.",.8f,.9f,new[]{"r2"});
        var peers=new[]{new DrawingPeer("r2","Bean","dd605b",85,false),new DrawingPeer("r3","Pip","668ce2",-10,false)};
        var fondCounts=Counts(new(fond,"r1","garden",peers));
        var fondOptions=ChaoDrawingIdeas.Options(new(fond,"r1","garden",peers),4);
        check(fondCounts.GetValueOrDefault("chao")+fondCounts.GetValueOrDefault("friends")>60 && fondOptions.All(o=>o.Subject!="r3"),
            $"a Chao fond of another draws it (or the two of them) often; a Chao it dislikes never ({fondCounts.GetValueOrDefault("chao")}+{fondCounts.GetValueOrDefault("friends")} of 400)");
        check(fondOptions.First(o=>o.Theme=="friends").Memory!=null,"a drawing of friends keeps the memory it came from");
        var traveller=Author();traveller.Bond=90;
        traveller.History.Record(ChaoMemoryKind.FirstVisit,"visit","coastal-cove","Visited Coastal Cove for the first time.",.6f,.9f);
        traveller.History.Record(ChaoMemoryKind.AnimalSeen,"animal-penguin","coastal-cove","Met a penguin.",.5f,.8f);
        var tripCounts=Counts(new(traveller,"r1","garden",Array.Empty<DrawingPeer>()));
        check(tripCounts.GetValueOrDefault("outing")+tripCounts.GetValueOrDefault("walk")>30 && tripCounts.GetValueOrDefault("animal")>20 && tripCounts.GetValueOrDefault("player")>plainCounts.GetValueOrDefault("player"),
            "after an outing: the place, the walk with the gardener and the animal it met are drawn more often");
        var low=Counts(new(fond,"r1","garden",peers),level:1);
        check(low.GetValueOrDefault("friends")<fondCounts.GetValueOrDefault("friends"),"scenes from memories are rarer for beginners");
        var repeat=Author();repeat.Drawings.AddRange(Enumerable.Range(0,3).Select(i=>new ChaoDrawingRecord{Id="d"+i,AuthorId="r1",Theme="flower",AuthorSeconds=i}));
        check(Counts(new(repeat,"r1","garden",Array.Empty<DrawingPeer>())).GetValueOrDefault("flower")<plainCounts.GetValueOrDefault("flower")*.5f,"what it drew lately is drawn less (variety)");
        var clever=Author();clever.Intelligence=3000;
        check(Counts(new(clever,"r1","garden",Array.Empty<DrawingPeer>())).GetValueOrDefault("imagination")>plainCounts.GetValueOrDefault("imagination"),"intelligence leans toward imagination within the level");

        // ---- Album ----
        var artist=Author();
        var idea=ChaoDrawingIdeas.Choose(new(fond,"r1","garden",peers),3,.5);
        var made=ChaoDrawingIdeas.Record(new(artist,"r1","garden",peers),idea,3,1234,99);
        check(ChaoAlbum.Add(artist,made) && !ChaoAlbum.Add(artist,made) && artist.Drawings.Count==1,"album: a drawing is added once (no duplicates)");
        var before=DrawingCanvas.Render(ChaoDrawingComposer.Compose(made)).Pixels;
        artist.Skills[ChaoLessonCatalog.Drawing]=5;
        check(DrawingCanvas.Render(ChaoDrawingComposer.Compose(artist.Drawings[0])).Pixels.SequenceEqual(before) && artist.Drawings[0].Level==3,"an old drawing never changes when its author gets better");
        var save=Owner(1);var resident=save.GardenEggs[0].Chao!;ChaoAlbum.Add(resident,made);ChaoAlbum.Add(save,ChaoDrawingIdeas.Record(new(save,"main","garden",peers),idea,5,99,7,"main-1"));
        var dir2=Path.Combine(Path.GetTempPath(),"MoriAlbumTests-"+Guid.NewGuid());
        try
        {
            Directory.CreateDirectory(dir2);var file=Path.Combine(dir2,"pet.json");
            SaveStore.Save(file,save);var back=SaveStore.Load(file,out _);
            var r=back.GardenEggs[0].Chao!.Drawings.Single();
            check(r.Id==made.Id && r.Theme==made.Theme && r.Level==3 && r.Seed==99 && r.Version==ChaoDrawingComposer.Version && r.Memory==made.Memory && back.Drawings.Single().Id=="main-1",
                "album: save/load keeps every drawing of every Chao (id, author, theme, level, time, seed, version, memory)");
            check(DrawingCanvas.Render(ChaoDrawingComposer.Compose(r)).Pixels.SequenceEqual(before),"album: a loaded drawing looks exactly the same");
            var json=File.ReadAllText(file);
            check(json.Length<200000 && !json.Contains("Pixels"),"album: compact records in the save, no images");
            var old=System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();old.Remove("Drawings");foreach(var egg in old["GardenEggs"]!.AsArray())egg!["Chao"]!.AsObject().Remove("Drawings");
            foreach(var skill in new[]{old["Skills"],old["GardenEggs"]![0]!["Chao"]!["Skills"]})skill?.AsObject().Remove(ChaoLessonCatalog.Drawing);
            File.WriteAllText(file,old.ToJsonString());var legacy=SaveStore.Load(file,out _);
            check(legacy.Drawings.Count==0 && legacy.GardenEggs[0].Chao!.Drawings.Count==0 && ChaoCreativeSkills.Level(legacy,ChaoCreativeSkills.Drawing)==0 && legacy.Name==save.Name,
                "an old save: Drawing reads 0, the album starts empty, everything else is kept");
        }
        finally{if(Directory.Exists(dir2))Directory.Delete(dir2,true);}
        var broken=new PetState();broken.Drawings.Add(new ChaoDrawingRecord{Id="x",Theme="nonsense",Level=9});broken.Drawings.Add(new ChaoDrawingRecord{Id="x"});broken.Drawings.Add(new ChaoDrawingRecord{Id=""});
        ChaoAlbum.Validate(broken);
        check(broken.Drawings.Count==1 && broken.Drawings[0].Level==5 && broken.Drawings[0].Theme=="flower","album validation repairs broken entries and drops duplicates");
        var full2=new PetState();for(int i=0;i<ChaoAlbum.Capacity;i++)full2.Drawings.Add(new ChaoDrawingRecord{Id="f"+i});
        check(ChaoAlbum.Full(full2) && !ChaoAlbum.Add(full2,new ChaoDrawingRecord{Id="new"}) && full2.Drawings.Count==ChaoAlbum.Capacity && full2.Drawings[0].Id=="f0",
            "a full album keeps every old drawing (nothing is deleted automatically; the new one is not kept)");
        var png=full.Png();
        check(png.Length>200 && png[0]==137 && png[1]==(byte)'P',"a drawing can be written as a PNG (editor previews)");

        StoryChecks(check);
        if(Environment.GetEnvironmentVariable("MORI_DRAW_DEMO") is {Length:>0} demo)Demo(demo);
        PortraitChecks(check);
    }

    // ---- Version 1 (G.5) must stay reproducible for ever: one fingerprint of 130 pictures, taken from the
    // code before version 2 existed (commit 59c7906). ----
    private const string GoldenV1="3ACBF7CE4C126ADB023229ABFAD40520";
    // The same for version 2, taken from commit aad15e8 before version 3 existed.
    private const string GoldenV2="6A9200C6B233FDBB823DDD98162D64CE";
    private static string Golden(int version=1)
    {
        using var h=System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        foreach(var theme in ChaoDrawingThemes.All)for(int level=1;level<=5;level++)foreach(int seed in new[]{3,1450})
        {
            var c=ChaoDrawingComposer.Compose(new ChaoDrawingRecord{Id="golden",Theme=theme,Subject=theme switch{"fruit"=>FruitKinds.Blue,"toy"=>"toy-car","animal"=>"songbird","imagination"=>"moon","outing"=>"coastal-cove",_=>""},Tint="668ce2",AuthorTint=version>1 ? "74c4ea" : "",Level=level,Seed=seed,Version=version});
            h.AppendData(DrawingCanvas.Render(c,96,72).Pixels);h.AppendData(BitConverter.GetBytes(c.Seconds));h.AppendData(BitConverter.GetBytes(c.Strokes.Count));
        }
        return Convert.ToHexString(h.GetHashAndReset())[..32];
    }
    // How much of the page is used: the share of 8x6 cells with something in them, and the largest empty square of cells.
    private static (float Used,int Hole) Page(DrawingComposition c)
    {
        var canvas=new DrawingCanvas(96,72,transparent:true);canvas.Begin(c);canvas.AdvanceTo(c.Seconds+1);
        var cell=new bool[8,6];
        for(int y=0;y<72;y++)for(int x=0;x<96;x++)if(canvas.Pixels[(y*96+x)*4+3]>0)cell[x/12,y/12]=true;
        int used=cell.Cast<bool>().Count(v=>v),hole=0;
        for(int n=1;n<=6;n++)for(int x=0;x+n<=8;x++)for(int y=0;y+n<=6;y++)
        {
            bool empty=true;for(int i=0;i<n && empty;i++)for(int j=0;j<n && empty;j++)empty=!cell[x+i,y+j];
            if(empty)hole=n;
        }
        return (used/48f,hole);
    }
    private static void StoryChecks(Action<bool,string> check)
    {
        check(Golden(2)==GoldenV2,"version 2: all 130 reference pictures are exactly what G.5A drew");
        check(Golden()==GoldenV1,"version 1: all 130 reference pictures are exactly what G.5 drew (old albums never change)");
        check(new ChaoDrawingRecord().Version==1 && ChaoDrawingComposer.Version==3,"a record that names no version is an old one; new garden drawings are version 3");
        var untouched=new PetState();untouched.Drawings.Add(new ChaoDrawingRecord{Id="old",Theme="tree",Level=4,Seed=8,Version=1,AuthorId="a"});ChaoAlbum.Validate(untouched);
        check(untouched.Drawings[0].Version==1 && Diff(DrawingCanvas.Render(ChaoDrawingComposer.Compose(untouched.Drawings[0])),DrawingCanvas.Render(ChaoDrawingComposer.Compose(Story("tree",4,8))))>.05f,
            "loading an album does not move old drawings to the new algorithm");
        int[] seeds={11,47,133};
        var all=Enumerable.Range(1,5).ToDictionary(l=>l,l=>Stories.SelectMany(t=>seeds.Select(s=>(t.Theme,t.Subject,C:ChaoDrawingComposer.Compose(Story(t.Theme,l,s,t.Subject,"dd605b",t.Memory))))).ToArray());
        int Figures(DrawingComposition c)=>c.Parts.Count(p=>p.Name.EndsWith(" figure") || p.Name=="gardener head" || p.Name=="animal body");
        int Kinds(DrawingComposition c)=>c.Parts.Select(p=>p.Name).Where(n=>!n.StartsWith("scribble")).Distinct().Count(); // things, not kinds of scribble
        var page=all.ToDictionary(k=>k.Key,k=>k.Value.Select(x=>Page(x.C)).ToArray());
        Console.WriteLine("DRAWING_STORIES "+string.Join("; ",all.Select(k=>$"L{k.Key}: {k.Value.Average(x=>x.C.Strokes.Count):0} strokes, {k.Value.Average(x=>Kinds(x.C)):0.0} kinds of parts, {k.Value.Average(x=>Figures(x.C)):0.0} characters, {k.Value.Average(x=>x.C.Colors):0.0} colours, page used {page[k.Key].Average(p=>p.Used)*100:0} % (least {page[k.Key].Min(p=>p.Used)*100:0} %)")));
        bool more=true,richer=true;
        for(int l=2;l<=5;l++)richer&=all[l].Average(x=>Kinds(x.C))>all[l-1].Average(x=>Kinds(x.C))*1.15f;
        for(int l=3;l<=5;l++)more&=all[l].Average(x=>x.C.Strokes.Count)>all[l-1].Average(x=>x.C.Strokes.Count)*1.2f;
        check(more && richer,"stories: every level has more in it than the one before (kinds of things, not only strokes)");
        check(all[1].All(x=>x.C.Parts.All(p=>p.Name.StartsWith("scribble")) && x.C.Parts.Count(p=>p.Name.StartsWith("scribble"))>=7 && x.C.Colors<=2),"level 1: only scribbles, lines and blobs, two crayons");
        check(all[2].All(x=>Figures(x.C)<=1 && x.C.Parts.Single(p=>p.Name=="main thing") is var main && main.W*main.H>.12f && x.C.Parts.All(p=>p.Name is "main thing" or "toy" or "ground" or "ground line" || p.W*p.H<=main.W*main.H*1.6f) && Kinds(x.C)<=16),"level 2: one big main thing and a few simple marks");
        check(all[3].All(x=>x.C.Parts.Any(p=>p.Name=="me figure")),"level 3: the Chao itself is in the picture, with what it is about");
        check(all[4].All(x=>x.C.Parts.Any(p=>p.Name=="me figure") && Kinds(x.C)>=14) && all[4].Average(x=>Figures(x.C))>all[3].Average(x=>Figures(x.C))+.3f,"level 4: a detailed scene with surroundings and company");
        check(all[5].All(x=>Figures(x.C)>=2 && Kinds(x.C)>=22),"level 5: a whole story: at least two characters in a place with many things");
        check(page[1].Min(p=>p.Used)>=.45f && page[2].Min(p=>p.Used)>=.40f && page[3].Min(p=>p.Used)>=.55f && page[4].Min(p=>p.Used)>=.65f && page[5].Min(p=>p.Used)>=.75f,"the page is used at every level (not a small thing on an empty sheet)");
        check(page.All(k=>k.Value.All(p=>p.Hole<=3)),"no large empty area in any picture (at most 3 of 8 x 3 of 6 cells)");
        check(all.Values.All(v=>v.All(x=>x.C.Parts.All(p=>p.Name is not "sky"))) && all.Values.SelectMany(v=>v).All(x=>{var c=new DrawingCanvas(96,72,transparent:true);c.Begin(x.C);c.AdvanceTo(x.C.Seconds+1);int n=0;for(int i=3;i<c.Pixels.Length;i+=4)if(c.Pixels[i]>0)n++;return n<96*72*.80f;}),
            "the page is filled by the story, never by a flat background colour");
        check(all[5].All(x=>x.C.Strokes.All(s=>s.Width>=.006f)) && all[5].Max(x=>x.C.Colors)<=12,"level 5 is still a child's crayon picture (thick lines, a box of 12)");
        var toys=Enumerable.Range(1,5).Select(l=>DrawingCanvas.Render(ChaoDrawingComposer.Compose(Story("toy",l,7,"beach-ball")))).ToArray();
        bool distinct=true;for(int i=0;i<5;i++)for(int j=i+1;j<5;j++)distinct&=Diff(toys[i],toys[j])>.05f;
        check(distinct,"stories: every pair of levels of one story is clearly different");
        var pictures=Stories.Select(t=>DrawingCanvas.Render(ChaoDrawingComposer.Compose(Story(t.Theme,5,7,t.Subject,"dd605b",t.Memory)))).ToArray();
        bool own=true;for(int i=0;i<pictures.Length;i++)for(int j=i+1;j<pictures.Length;j++)if(!(Stories[i].Theme is "chao" or "toy" or "friends" && Stories[j].Theme is "friends"))own&=Diff(pictures[i],pictures[j])>.02f;
        check(own,"stories: different stories are different pictures");
        check(Diff(DrawingCanvas.Render(ChaoDrawingComposer.Compose(Story("garden",5,3))),DrawingCanvas.Render(ChaoDrawingComposer.Compose(Story("garden",5,4))))>.02f,"stories: the same story is never drawn the same way twice");
        // The examples of the task, by what is in the picture.
        bool Has(string theme,string subject,string memory,params string[] parts){var c=ChaoDrawingComposer.Compose(Story(theme,5,9,subject,"dd605b",memory));return parts.All(p=>c.Parts.Any(x=>x.Name==p));}
        check(Has("toy","beach-ball","","me figure","ball") && Has("chao","","","me figure","friend figure","path") && Has("tree","","","me figure","trunk","me small fruit".Replace("me ","")) && Has("pond","","","me figure","water","fish") &&
            Has("player","player","","me figure","gardener head") && Has("flower","","","me figure","petal","butterfly") && Has("garden","","","me figure","friend figure","another figure","ball") && Has("outing","coastal-cove","","me figure","sea","boat","sand castle"),
            "stories: ball game, walk of two, fruit under a tree, swimming with fish, time with the gardener, looking at flowers, a game of several, a remembered trip");
        check(Has("friends","","SharedRest|shared-rest|garden|r2","me closed eye","friend closed eye") && Has("friends","","Pleasant|ball-game|garden|r2","ball") && Has("friends","","Pleasant|music|garden|r2","note"),"stories: what the two did together (rest, play, music) comes from the memory");
        // The author and its friend keep their own colours.
        var mine=Story("chao",5,9,"","dd605b");mine.AuthorTint="668ce2";var other=Story("chao",5,9,"","dd605b");other.AuthorTint="e6ce4a";
        check(Diff(DrawingCanvas.Render(ChaoDrawingComposer.Compose(mine)),DrawingCanvas.Render(ChaoDrawingComposer.Compose(other)))>.01f,"stories: the author draws itself in its own colour");
        check(Enumerable.Range(1,5).All(l=>{var d=ChaoDrawingComposer.Duration(l,2);return all[l].All(x=>x.C.Seconds>=d.Min-.01f && x.C.Seconds<=d.Max+.01f);}),"stories: the drawing time stays within the level's limits");
        check(Stories.All(t=>Enumerable.Range(1,5).All(l=>ChaoDrawingComposer.Story(Story(t.Theme,l,1,t.Subject,"",t.Memory)).Length>5)) && ChaoDrawingComposer.Story(new ChaoDrawingRecord{Theme="tree",Level=5})=="","stories: every new drawing can say what it shows");
        // Transparent canvas (the ground): the same strokes, nothing where nothing is drawn, gradual like paper.
        var comp=ChaoDrawingComposer.Compose(Story("toy",4,3,"beach-ball"));
        var paper=DrawingCanvas.Render(comp);var ground=new DrawingCanvas(transparent:true);ground.Begin(comp);
        bool blank=true;for(int i=3;i<ground.Pixels.Length;i+=4)blank&=ground.Pixels[i]==0;
        for(float t=0;t<=comp.Seconds+.5f;t+=1/30f)ground.AdvanceTo(t);
        var once=new DrawingCanvas(transparent:true);once.Begin(comp);once.AdvanceTo(comp.Seconds+1);
        int clear=0,mixed=0;for(int i=0;i<ground.Pixels.Length;i+=4){if(ground.Pixels[i+3]==0){clear++;if(Math.Abs(paper.Pixels[i]-DrawingCanvas.Paper.R)>14)mixed++;}}
        check(blank && clear>ground.Pixels.Length/4*.25f && mixed==0 && ground.Pixels.SequenceEqual(once.Pixels),"on the ground: a transparent picture with exactly the strokes of the paper one, growing gradually");
    }
    private static ChaoDrawingRecord Story(string theme,int level,int seed,string subject="",string tint="",string memory="")=>
        new(){Id=$"s-{theme}-{level}-{seed}",AuthorId="r0",AuthorName="Pupil",Theme=theme,Subject=subject,SubjectName=subject,Tint=tint,AuthorTint="74c4ea",Level=level,Seed=seed,Version=2,Memory=memory};
    private static readonly (string Theme,string Subject,string Memory)[] Stories={("flower","",""),("tree","",""),("fruit",FruitKinds.Heart,""),("pond","",""),("garden","",""),("toy","beach-ball",""),("toy","toy-car",""),("toy","drums",""),
        ("toy","building-blocks",""),("chao","",""),("player","player",""),("animal","rabbit",""),("animal","songbird",""),("imagination","rainbow",""),("imagination","moon",""),("imagination","star",""),("imagination","cloud",""),("imagination","sun",""),
        ("friends","",""),("friends","","SharedRest|shared-rest|garden|r2"),("friends","","Pleasant|ball-game|garden|r2"),("friends","","Pleasant|music|garden|r2"),("friends","","Pleasant|food-red|garden|r2"),
        ("walk","player",""),("outing","coastal-cove",""),("outing","mushroom-forest",""),("outing","block-canyon",""),("outing","stump-valley","")};

    // ---- Version 3: one subject without a place, as in SA2 and SADX; it comes out in steps. ----
    private static ChaoDrawingRecord Portrait(string theme,int level,int seed,string subject="",string tint="",string memory=""){var x=Story(theme,level,seed,subject,tint,memory);x.Version=3;return x;}
    private static void PortraitChecks(Action<bool,string> check)
    {
        int[] seeds={11,47,133};
        var all=Enumerable.Range(1,5).ToDictionary(l=>l,l=>Stories.SelectMany(t=>seeds.Select(s=>(Name:t.Theme+"/"+t.Subject+"/"+t.Memory+"/"+s,t.Theme,C:ChaoDrawingComposer.Compose(Portrait(t.Theme,l,s,t.Subject,"dd605b",t.Memory))))).ToArray());
        var every=all.Values.SelectMany(v=>v).ToArray();
        check(every.All(x=>x.C.Parts.All(p=>!ChaoDrawingComposer.SceneParts.Contains(p.Name)) && x.C.Strokes.All(s=>!ChaoDrawingComposer.SceneParts.Contains(s.Part.Replace(" colour","")))),"version 3: no ground line, hill, path, sky or grass in any picture");
        // Whatever it is called: no level line runs across the picture.
        check(every.All(x=>x.C.Strokes.All(s=>s.Fill || s.Part.StartsWith("scribble") || s.Points.Max(p=>p.X)-s.Points.Min(p=>p.X)<.75f || s.Points.Max(p=>p.Y)-s.Points.Min(p=>p.Y)>.09f)),"version 3: no long level line across the page");
        var boxes=every.Select(x=>{var p=x.C.Strokes.SelectMany(s=>s.Points).ToArray();return (W:p.Max(q=>q.X)-p.Min(q=>q.X),H:p.Max(q=>q.Y)-p.Min(q=>q.Y),X:(p.Max(q=>q.X)+p.Min(q=>q.X))/2,Y:(p.Max(q=>q.Y)+p.Min(q=>q.Y))/2);}).ToArray();
        check(boxes.All(b=>Math.Max(b.W,b.H)>=.72f && Math.Abs(b.X-.5f)<.06f && Math.Abs(b.Y-.5f)<.06f),$"version 3: the subject fills the page and sits in its middle (smallest {boxes.Min(b=>Math.Max(b.W,b.H)):0.00})");
        Console.WriteLine("DRAWING_PORTRAITS "+string.Join("; ",all.Select(k=>$"L{k.Key}: {k.Value.Average(x=>x.C.Strokes.Count):0} strokes, {k.Value.Average(x=>x.C.Colors):0.0} colours, {k.Value.Average(x=>x.C.Seconds):0.0} s")));
        check(Enumerable.Range(2,4).All(l=>all[l].Average(x=>x.C.Strokes.Count)>all[l-1].Average(x=>x.C.Strokes.Count)*1.15f),"version 3: every level has more in it than the one before");
        var levels=Enumerable.Range(1,5).Select(l=>DrawingCanvas.Render(ChaoDrawingComposer.Compose(Portrait("chao",l,7,"","dd605b")))).ToArray();
        bool distinct=true;for(int i=0;i<5;i++)for(int j=i+1;j<5;j++)distinct&=Diff(levels[i],levels[j])>.04f;
        Console.WriteLine("DRAWING_PORTRAIT_LEVEL_DIFF "+string.Join(" ",Enumerable.Range(0,4).Select(i=>Diff(levels[i],levels[i+1]).ToString("0.000"))));
        check(distinct,"version 3: the five levels of one subject are clearly different");
        check(Diff(DrawingCanvas.Render(ChaoDrawingComposer.Compose(Portrait("chao",5,3))),DrawingCanvas.Render(ChaoDrawingComposer.Compose(Portrait("chao",5,3))))==0 && Diff(DrawingCanvas.Render(ChaoDrawingComposer.Compose(Portrait("chao",5,3))),DrawingCanvas.Render(ChaoDrawingComposer.Compose(Portrait("chao",5,4))))>.02f,"version 3: the same record is always the same picture, another seed is another one");
        // The hand acts a part of the lines at a calm pace; it is busy to the end and never leaves the page.
        check(every.All(x=>x.C.Hand is {} h && h.Strokes.Count>0 && h.Strokes.Any(s=>!s.Fill) && h.Strokes.Zip(h.Strokes.Skip(1)).All(p=>p.Second.Start>=p.First.Start+p.First.Seconds) && h.Strokes[^1].Start+h.Strokes[^1].Seconds<=x.C.Seconds+.01f && h.Strokes[^1].Start+h.Strokes[^1].Seconds>=x.C.Seconds*.8f),"version 3: the hand draws some of the lines, then colours until the picture is done");
        check(every.All(x=>x.C.Hand!.Strokes.All(s=>s.Seconds>0 && s.Length/s.Seconds<.75f)),$"version 3: the hand is never hurried (fastest {every.Max(x=>x.C.Hand!.Strokes.Max(s=>s.Length/s.Seconds)):0.00} pages/s)");
        check(every.All(x=>{var d=ChaoDrawingComposer.Duration(x.C.Record.Level,3);return x.C.Seconds>=d.Min-.01f && x.C.Seconds<=d.Max+.01f;}),"version 3: the drawing time stays within the level's limits");
        // The picture comes out in steps: faint, then stronger every few seconds, never weaker, whole at the end.
        foreach(float seconds in new[]{8f,15f,24f,34f})
        {
            int steps=ChaoDrawingComposer.RevealSteps(seconds);float every2=seconds/steps,last=0;bool rising=true;var held=new HashSet<float>();
            for(float t=0;t<=seconds+.01f;t+=.05f){float v=ChaoDrawingComposer.RevealAt(t,seconds);rising&=v>=last-1e-5f;if(v==last)held.Add(v);last=v;}
            check(rising && steps>=3 && every2 is >=2 and <=4 && held.Count>=steps-1 && ChaoDrawingComposer.RevealAt(every2*1.8f,seconds)==ChaoDrawingComposer.RevealFirst && ChaoDrawingComposer.RevealAt(seconds+1,seconds)==1,$"version 3: over {seconds:0} s the picture grows brighter in {steps} steps, one every {every2:0.0} s");
        }
        check(Stories.All(t=>Enumerable.Range(1,5).All(l=>ChaoDrawingComposer.Story(Portrait(t.Theme,l,1,t.Subject,"",t.Memory)).Length>5)),"version 3: every drawing can say what it shows");
    }

    // Comparison sheets for the report: one theme at levels 1–5, and different themes at level 5.
    private static void Demo(string dir)
    {
        Directory.CreateDirectory(dir);
        foreach(var (theme,subject) in new[]{("chao",""),("flower",""),("tree",""),("fruit",FruitKinds.Heart)})
            File.WriteAllBytes(Path.Combine(dir,$"levels-{theme}.png"),DrawingCanvas.Sheet(Enumerable.Range(1,5).Select(l=>DrawingCanvas.Render(ChaoDrawingComposer.Compose(Rec(theme,l,21,subject,"668ce2")),288,216)).ToArray(),5));
        var themes=new (string,string)[]{("flower",""),("tree",""),("fruit",FruitKinds.Blue),("pond",""),("garden",""),("toy","toy-car"),("chao",""),("player",""),
            ("animal","songbird"),("imagination","rainbow"),("friends",""),("walk",""),("outing","coastal-cove"),("toy","beach-ball"),("animal","rabbit"),("imagination","moon")};
        File.WriteAllBytes(Path.Combine(dir,"themes-level-5.png"),DrawingCanvas.Sheet(themes.Select((t,i)=>DrawingCanvas.Render(ChaoDrawingComposer.Compose(Rec(t.Item1,5,30+i,t.Item2,"dd605b")),288,216)).ToArray(),4));
        for(int l=1;l<=5;l++)
            File.WriteAllBytes(Path.Combine(dir,$"portraits-level-{l}.png"),DrawingCanvas.Sheet(Stories.Select((t,i)=>DrawingCanvas.Render(ChaoDrawingComposer.Compose(Portrait(t.Theme,l,40+i,t.Subject,"dd605b",t.Memory)),256,192)).ToArray(),7));
        File.WriteAllBytes(Path.Combine(dir,"portraits-levels.png"),DrawingCanvas.Sheet(new[]{("chao",""),("flower",""),("pond",""),("toy","toy-car")}.SelectMany(t=>Enumerable.Range(1,5).Select(l=>DrawingCanvas.Render(ChaoDrawingComposer.Compose(Portrait(t.Item1,l,21,t.Item2,"dd605b")),256,192))).ToArray(),5));
        for(int l=1;l<=5;l++)
            File.WriteAllBytes(Path.Combine(dir,$"stories-level-{l}.png"),DrawingCanvas.Sheet(Stories.Select((t,i)=>DrawingCanvas.Render(ChaoDrawingComposer.Compose(Story(t.Theme,l,40+i,t.Subject,"dd605b",t.Memory)),288,216)).ToArray(),7));
        foreach(var (theme,subject) in new[]{("toy","beach-ball"),("pond",""),("chao",""),("tree","")})
            File.WriteAllBytes(Path.Combine(dir,$"stories-levels-{theme}.png"),DrawingCanvas.Sheet(Enumerable.Range(1,5).Select(l=>DrawingCanvas.Render(ChaoDrawingComposer.Compose(Story(theme,l,21,subject,"dd605b")),384,288)).ToArray(),5));
        File.WriteAllBytes(Path.Combine(dir,"same-theme-level-4.png"),DrawingCanvas.Sheet(Enumerable.Range(0,4).Select(i=>DrawingCanvas.Render(ChaoDrawingComposer.Compose(Rec("garden",4,100+i)),288,216)).ToArray(),4));
    }
}
