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

        if(Environment.GetEnvironmentVariable("MORI_DRAW_DEMO") is {Length:>0} demo)Demo(demo);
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
        File.WriteAllBytes(Path.Combine(dir,"same-theme-level-4.png"),DrawingCanvas.Sheet(Enumerable.Range(0,4).Select(i=>DrawingCanvas.Render(ChaoDrawingComposer.Compose(Rec("garden",4,100+i)),288,216)).ToArray(),4));
    }
}
