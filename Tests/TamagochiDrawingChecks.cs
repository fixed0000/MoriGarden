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
internal static class TamagochiDrawingChecks
{
    private static PetState Owner(int residents=4)
    {
        var owner=new PetState{Name="Mori"};owner.GardenEggs.Clear();
        for(int i=0;i<residents;i++)owner.GardenEggs.Add(new GardenEggState{Id="r"+i,Hatched=true,Color="White",Tamagochi=new PetState{Name="Pupil "+i}});
        return owner;
    }
    private static TamagochiDrawingRecord Rec(string theme,int level,int seed,string subject="",string tint="")=>
        new(){Id=$"t-{theme}-{level}-{seed}",AuthorId="r0",AuthorName="Pupil",Theme=theme,Subject=subject,SubjectName=subject,Tint=tint,Level=level,Seed=seed};
    private static float Diff(DrawingCanvas a,DrawingCanvas b)
    {
        double sum=0;for(int i=0;i<a.Pixels.Length;i+=4)sum+=Math.Abs(a.Pixels[i]-b.Pixels[i])+Math.Abs(a.Pixels[i+1]-b.Pixels[i+1])+Math.Abs(a.Pixels[i+2]-b.Pixels[i+2]);
        return (float)(sum/(a.Pixels.Length/4*3*255.0));
    }
    // One long straight line: its thickness along the way (tenth and ninetieth percentile) and the bare specks inside it.
    private static (float Thin,float Thick,float Holes) ChalkLine(int size)
    {
        var widths=new List<int>();int inside=0,bare=0;
        for(int seed=1;seed<=6;seed++)
        {
            var line=new DrawStroke(new[]{new DrawPoint(.08f,.5f),new DrawPoint(.92f,.5f)},DrawColor.Hex("2c292d"),.024f,false,"line"){Seconds=1};
            var canvas=DrawingCanvas.Render(new DrawingComposition(new TamagochiDrawingRecord{Seed=seed},new(){line},new(),1),size,size*3/4);
            int smooth=size/48;
            for(int x=size/8;x<size*7/8;x+=smooth)
            {
                // A short piece of the line: outermost chalk on both sides, and what is left bare between.
                int top=int.MaxValue,bottom=-1;
                bool Ink(int px,int py)=>canvas.Pixels[(py*size+px)*4]<170;
                for(int y=0;y<canvas.Height;y++){int n=0;for(int k=0;k<smooth;k++)if(Ink(x+k,y))n++;if(n*2>=smooth){top=Math.Min(top,y);bottom=y;}}
                if(bottom<0)continue;
                widths.Add(bottom-top+1);
                for(int y=top;y<=bottom;y++)for(int k=0;k<smooth;k++){inside++;if(!Ink(x+k,y))bare++;}
            }
        }
        widths.Sort();return (widths[widths.Count/10],widths[widths.Count*9/10],bare/(float)inside);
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
        var drawing=TamagochiLessonCatalog.Find(TamagochiLessonCatalog.Drawing)!;
        // ---- Catalog and schedule ----
        check(drawing is {Implemented:true,MaxLevel:5,Category:LessonCategory.Drawing,Stage:"G.5",Autonomy:"draw"} &&
              TamagochiCreativeSkills.Find(TamagochiLessonCatalog.Drawing)==TamagochiCreativeSkills.Drawing,"drawing: implemented lesson 0–5 in the shared catalog and the creative skill list");
        check(config.Schedule.SequenceEqual(new[]{TamagochiLessonCatalog.Flute,TamagochiLessonCatalog.Singing,TamagochiLessonCatalog.Drawing,TamagochiLessonCatalog.Dancing}) && config.LessonSeconds==600 && config.ScheduleSeconds==1800 && config.Seats==4,
            "schedule: Flute, Singing, Drawing, Dancing in turn; 600 s lessons, 1800 s period, 4 seats unchanged");
        check(Enumerable.Range(0,7).Select(p=>TamagochiAcademy.ScheduledAt(p*1800+1).Id).SequenceEqual(new[]{TamagochiLessonCatalog.Flute,TamagochiLessonCatalog.Singing,TamagochiLessonCatalog.Drawing,
            TamagochiLessonCatalog.Dancing,TamagochiLessonCatalog.Flute,TamagochiLessonCatalog.Singing,TamagochiLessonCatalog.Drawing}),"schedule: the four lessons rotate every 1800 active seconds");

        // ---- Learning 0 → 5 ----
        var owner=Owner(1);var pupil=owner.GardenEggs[0].Tamagochi!;
        void ToDrawing(){double p=Math.Floor(owner.Academy.ActiveSeconds/1800)+1;while(p%4!=2)p++;owner.Academy.ActiveSeconds=p*1800;}
        int grantCount=0;
        for(int lesson=1;lesson<=5;lesson++)
        {
            ToDrawing();
            check(TamagochiAcademy.Scheduled(owner).Id==TamagochiLessonCatalog.Drawing && TamagochiAcademy.EnrollProblem(owner,"r0")==null,$"drawing lesson {lesson}: the Tamagochi may enrol");
            var booked=TamagochiAcademy.Enroll(owner,"r0","garden");
            check(booked.Level==lesson && booked.LessonId==TamagochiLessonCatalog.Drawing,$"drawing lesson {lesson}: the booked level is fixed at enrolment ({lesson})");
            for(int step=0;step<599;step++)grantCount+=TamagochiAcademy.Advance(owner,1).Count;
            check(TamagochiAcademy.Level(pupil,TamagochiLessonCatalog.Drawing)==lesson-1,$"drawing lesson {lesson}: no level before the lesson is over");
            grantCount+=TamagochiAcademy.Advance(owner,1).Count;
            check(TamagochiAcademy.Level(pupil,TamagochiLessonCatalog.Drawing)==lesson && grantCount==lesson,$"drawing lesson {lesson}: one finished lesson = exactly one level");
            TamagochiAcademy.Collect(owner,"r0");
        }
        ToDrawing();
        check(TamagochiAcademy.EnrollProblem(owner,"r0") is {} top && top.Contains("top level (5)") && TamagochiAcademy.Level(pupil,TamagochiLessonCatalog.Drawing)==5,
            "drawing at level 5: enrolment refused with a notice, the level never exceeds 5");
        pupil.Skills[TamagochiLessonCatalog.Drawing]=8;TamagochiAcademy.ValidateSkills(pupil);
        check(TamagochiAcademy.Level(pupil,TamagochiLessonCatalog.Drawing)==5,"validation clamps drawing to 5");
        // An unfinished lesson survives a schedule change and a save.
        var school=Owner(2);school.Academy.ActiveSeconds=3600;
        var sa=TamagochiAcademy.Enroll(school,"r0","garden");
        school.Academy.ActiveSeconds+=1700;TamagochiAcademy.Advance(school,250);
        check(TamagochiAcademy.Scheduled(school).Id!=TamagochiLessonCatalog.Drawing && sa.LessonId==TamagochiLessonCatalog.Drawing && sa.Status==AcademyStudentStatus.Learning,"a schedule change keeps the started drawing lesson");
        var dir=Path.Combine(Path.GetTempPath(),"MoriDrawTests-"+Guid.NewGuid());
        try
        {
            Directory.CreateDirectory(dir);var file=Path.Combine(dir,"pet.json");
            SaveStore.Save(file,school);var loaded=SaveStore.Load(file,out _);
            var la=TamagochiAcademy.Enrollment(loaded,"r0")!;
            check(la.LessonId==TamagochiLessonCatalog.Drawing && la.Level==1 && Math.Abs(la.ProgressSeconds-250)<.01 && la.Status==AcademyStudentStatus.Learning,
                "save/load restores an unfinished drawing lesson (booked level and progress)");
            check(TamagochiAcademy.Advance(loaded,350).Count==1 && TamagochiAcademy.Level(loaded.GardenEggs[0].Tamagochi!,TamagochiLessonCatalog.Drawing)==1 && TamagochiAcademy.Advance(loaded,600).Count==0,
                "the loaded lesson completes once and grants exactly one level");
        }
        finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
        bool tooHigh;try{TamagochiAcademy.ValidateEditor(TamagochiLessonCatalog.Drawing,6);tooHigh=false;}catch(ArgumentException){tooHigh=true;}
        bool inRange;try{TamagochiAcademy.ValidateEditor(TamagochiLessonCatalog.Drawing,0);TamagochiAcademy.ValidateEditor(TamagochiLessonCatalog.Drawing,5);inRange=true;}catch(ArgumentException){inRange=false;}
        check(tooHigh && inRange,"editor validation: Drawing 0–5 accepted, 6 refused");

        // ---- Free-time policy (the shared creative policy) ----
        CreativeDesire Desire(PetState s,int near=0,bool recent=false)=>TamagochiCreativePolicy.Evaluate(s,"r-policy",TamagochiCreativeSkills.Drawing,new CreativeContext(1000,0,near,true,recent));
        PetState Drawer(int level,int curious=0,int skillful=0,int energetic=0,int solitude=0)
        {
            var s=new PetState{Name="Drawer",Energy=90,Fullness=90,Personality=new TamagochiPersonality()};s.Skills[TamagochiLessonCatalog.Drawing]=level;
            s.Personality.Curious=curious;s.Personality.Skillful=skillful;s.Personality.Energetic=energetic;s.Personality.Solitude=solitude;return s;
        }
        check(!Desire(Drawer(0)).Wants && Desire(Drawer(1)).Wants,"policy: only a Tamagochi that learned drawing wants to draw");
        check(Desire(Drawer(5)).Probability/Desire(Drawer(1)).Probability<1.35f,"policy: the level changes the wish to draw only a little");
        check(Desire(Drawer(3,curious:80,skillful:70,energetic:-50)).Probability>Desire(Drawer(3,curious:-60,skillful:-60,energetic:80)).Probability*1.5f,
            "policy: curious, skilful, calm Tamagochi draw more often than restless ones");
        check(Desire(Drawer(3,solitude:80),near:3).Probability<Desire(Drawer(3,solitude:80)).Probability*.7f,"policy: a crowd around makes a solitary Tamagochi less likely to draw");
        check(Desire(Drawer(3),recent:true).Probability<Desire(Drawer(3)).Probability*.6f,"policy: having just drawn lowers the wish");
        var coughing=Drawer(3);TamagochiHealth.Infect(coughing,TamagochiIllnessCatalog.All.First(k=>k.Gesture==TamagochiSymptomGesture.Cough).Id,600);
        check(Desire(coughing).Wants && Desire(coughing).Probability<Desire(Drawer(3)).Probability*.5f,"policy: a cough lowers the wish to draw (the voice is not needed)");
        var showing=Drawer(3);TamagochiHealth.Infect(showing,TamagochiIllnessCatalog.All.First(k=>k.Gesture==TamagochiSymptomGesture.Scratch).Id,600);TamagochiHealth.Ensure(showing).ShowingSymptom="rash";
        check(!Desire(showing).Wants,"policy: never draw while a symptom is shown");
        double cooldown=TamagochiCreativeSkills.Cooldown(TamagochiCreativeSkills.Drawing,"r0");
        check(cooldown>=240*.7 && cooldown<=240*1.3 && TamagochiCreativeSkills.Drawing.CooldownSeconds>TamagochiCreativeSkills.Singing.CooldownSeconds,"re-use period: configurable 240 s ± 30 % per Tamagochi");

        // ---- Composer: levels ----
        int[] seeds={11,23,47,91,133,177};
        var byLevel=new Dictionary<int,(float Strokes,float Colors,float Wobble,float Ink,float Parts)>();
        foreach(int level in Enumerable.Range(1,5))
        {
            var comps=TamagochiDrawingThemes.All.SelectMany(t=>seeds.Select(s=>TamagochiDrawingComposer.Compose(Rec(t,level,s,t switch{"fruit"=>FruitKinds.Heart,"toy"=>"beach-ball","animal"=>"rabbit","imagination"=>"rainbow","outing"=>"coastal-cove",_=>""})))).ToArray();
            byLevel[level]=((float)comps.Average(c=>c.Strokes.Count),(float)comps.Average(c=>c.Colors),comps.Average(Wobble),
                comps.Take(12).Average(c=>DrawingCanvas.Render(c,96,72).Inked),(float)comps.Average(c=>c.Parts.Select(p=>p.Name).Distinct().Count()));
        }
        bool more=true,steadier=true,colours=true,fuller=true,richer=true;
        for(int l=2;l<=5;l++)
        {
            more&=byLevel[l].Strokes>byLevel[l-1].Strokes;colours&=byLevel[l].Colors>=byLevel[l-1].Colors;richer&=byLevel[l].Parts>byLevel[l-1].Parts;
            steadier&=seeds.Average(s=>TamagochiDrawingComposer.LineError(l,s))<seeds.Average(s=>TamagochiDrawingComposer.LineError(l-1,s))*.9f;
        }
        string table=string.Join("; ",byLevel.Select(k=>$"L{k.Key}: {k.Value.Strokes:0.0} strokes, {k.Value.Colors:0.0} colours, line error {seeds.Average(s=>TamagochiDrawingComposer.LineError(k.Key,s))*1000:0.00}‰, ink {k.Value.Ink:0.00}, {k.Value.Parts:0.0} kinds of parts"));
        Console.WriteLine("DRAWING_LEVELS "+table);
        check(more,"levels: more strokes (details) at every level");
        check(steadier,"levels: steadier, more accurate lines at every level");
        check(colours && byLevel[1].Colors<=2.01f && byLevel[5].Colors>=4,"levels: more colours (level 1 at most 2, level 5 at least 4)");
        check(richer,"levels: more kinds of parts (details and composition) at every level");
        fuller=Math.Min(byLevel[4].Ink,byLevel[5].Ink)>Math.Max(byLevel[1].Ink,Math.Max(byLevel[2].Ink,byLevel[3].Ink))*1.8f && byLevel[5].Ink>byLevel[4].Ink;
        check(fuller,"levels: the scenes of levels 4–5 fill far more of the page than the simple pictures of levels 1–3");
        var flowers=Enumerable.Range(1,5).Select(l=>DrawingCanvas.Render(TamagochiDrawingComposer.Compose(Rec("flower",l,7)))).ToArray();
        bool distinct=true;for(int i=0;i<5;i++)for(int j=i+1;j<5;j++)distinct&=Diff(flowers[i],flowers[j])>.02f;
        check(distinct,"levels: every pair of levels of one theme is visibly different");
        // Recognisable: the expected parts are there from level 2 (level 1 = circles, lines, blobs).
        (string Theme,string Subject,string[] Parts)[] expect={("flower","",new[]{"petal","stem","flower centre"}),("tree","",new[]{"trunk","crown"}),("fruit",FruitKinds.Heart,new[]{"fruit","fruit stem"}),
            ("pond","",new[]{"water"}),("toy","toy-car",new[]{"car body","wheel"}),("tamagochi","",new[]{"tamagochi","tamagochi eye"}),("player","",new[]{"gardener head","gardener body"}),("animal","rabbit",new[]{"animal body","animal head","ear"})};
        foreach(var e in expect)
        {
            var c=TamagochiDrawingComposer.Compose(Rec(e.Theme,2,5,e.Subject));
            check(e.Parts.All(p=>c.Parts.Any(x=>x.Name==p)),$"recognisable at level 2: {e.Theme} has {string.Join(", ",e.Parts)}");
        }
        var tamagochi5=TamagochiDrawingComposer.Compose(Rec("tamagochi",5,5,"",tint:"668ce2"));
        check(new[]{"tamagochi ball","tamagochi foot","tamagochi smile","tamagochi cheek","tamagochi wing","sky","ground","sun"}.All(p=>tamagochi5.Parts.Any(x=>x.Name==p)),"level 5: a whole scene (sky, ground, sun) around a detailed Tamagochi");
        var simple=TamagochiDrawingComposer.Compose(Rec("tamagochi",1,5));
        check(simple.Strokes.Count<=6 && !simple.Parts.Any(p=>p.Name is "sky" or "sun"),"level 1: a few circles, lines and blobs");
        check(TamagochiDrawingComposer.Compose(Rec("friends",2,3)).Parts.All(p=>!p.Name.StartsWith("friend")),"a scene needs a sure hand: at level 2 a memory of friends becomes a simple Tamagochi");
        // Child-like at the top: thick crayon lines, a few colours, still some wobble.
        check(tamagochi5.Strokes.All(s=>s.Width>=.011f) && tamagochi5.Colors<=7 && TamagochiDrawingComposer.LineError(5,5)>.0005f,"level 5 stays a child's crayon picture (thick lines, at most 7 crayons, a little wobble)");
        // Different drawings of one theme.
        var a1=DrawingCanvas.Render(TamagochiDrawingComposer.Compose(Rec("tree",4,1)));var a2=DrawingCanvas.Render(TamagochiDrawingComposer.Compose(Rec("tree",4,2)));
        var a3=DrawingCanvas.Render(TamagochiDrawingComposer.Compose(Rec("garden",5,3)));var a4=DrawingCanvas.Render(TamagochiDrawingComposer.Compose(Rec("garden",5,4)));
        check(Diff(a1,a2)>.02f && Diff(a3,a4)>.02f,"one theme, different drawings (placement, sizes, colours vary by seed)");
        check(TamagochiDrawingThemes.Neutral.Count>=6 && TamagochiDrawingThemes.All.Count>=10,"theme catalog: flowers, trees, fruit, pond, garden, toys, Tamagochi, the gardener, animals, imagination (+ memory scenes)");

        // ---- Determinism, gradual appearance, the crayon ----
        var record=Rec("animal",4,77,"songbird");
        var c1=TamagochiDrawingComposer.Compose(record);var c2=TamagochiDrawingComposer.Compose(record);
        var full=DrawingCanvas.Render(c1);
        check(DrawingCanvas.Render(c2).Pixels.SequenceEqual(full.Pixels),"a record always gives the same picture");
        var gradual=new DrawingCanvas();gradual.Begin(c1);var inks=new List<float>();
        for(float t=0;t<=c1.Seconds+.5f;t+=1/30f){gradual.AdvanceTo(t);if(Math.Abs(t-c1.Seconds*.5f)<1/60f)inks.Add(gradual.Inked);}
        check(gradual.Pixels.SequenceEqual(full.Pixels),"drawn frame by frame = drawn at once (no doubled spots)");
        // ---- Chalk: no line keeps one thickness, and the paper shows through it ----
        foreach(int size in new[]{192,384})
        {
            var (thin,thick,holes)=ChalkLine(size);
            check(thick>thin*1.6f && thick<thin*5f,$"chalk: one line is thin and thick in turn, {size} px ({thin:0.0}–{thick:0.0} px)");
            check(holes>.03f && holes<.40f,$"chalk: the grain of the paper shows inside the line, {size} px ({holes:P0})");
        }
        var half=new DrawingCanvas();half.Begin(c1);half.AdvanceTo(c1.Seconds*.5f);
        check(half.Inked>full.Inked*.1f && half.Inked<full.Inked*.9f && c1.InkAt(0)==0 && Math.Abs(c1.InkAt(c1.Seconds+1)-1)<1e-4,"the picture grows gradually (half the time: part of the picture)");
        bool onLine=true;int down=0,up=0;
        for(float t=0;t<c1.Seconds;t+=.05f)
        {
            var pen=c1.PenAt(t);
            if(pen.Down){down++;var s=c1.Strokes[pen.Stroke];float k=(t-s.Start)/s.Seconds;onLine&=(s.At(k)-pen.At).Length<1e-4f;}else up++;
        }
        check(onLine && down>up && up>0,"the crayon is always where the line grows; it lifts between strokes");
        var (min,max)=TamagochiDrawingComposer.Duration(5);
        check(Enumerable.Range(1,5).All(l=>{var d=TamagochiDrawingComposer.Duration(l);var c=TamagochiDrawingComposer.Compose(Rec("garden",l,3));return c.Seconds>=d.Min-.01f && c.Seconds<=d.Max+.01f;}) && min>TamagochiDrawingComposer.Duration(1).Max,
            "drawing time grows with the level (8–12 s at level 1 … 24–34 s at level 5)");
        bool hesitant=c1.Strokes.Count>2;
        var l1=TamagochiDrawingComposer.Compose(Rec("animal",1,77,"songbird"));var l5=TamagochiDrawingComposer.Compose(Rec("animal",5,77,"songbird"));
        float Gaps(DrawingComposition c){var g=new List<float>();for(int i=1;i<c.Strokes.Count;i++)g.Add(c.Strokes[i].Start-c.Strokes[i-1].Start-c.Strokes[i-1].Seconds);return g.Count==0 ? 0 : g.Average();}
        check(hesitant && Gaps(l1)>Gaps(l5)*1.5f,"a beginner hesitates longer between strokes than a master");

        // ---- Ideas: preferences and memories ----
        PetState Author()
        {
            var s=new PetState{Name="Artist",Bond=10,FavoriteToy="",LikesToyCars=false,Personality=new TamagochiPersonality()};s.Skills[TamagochiLessonCatalog.Drawing]=4;s.History.Seconds=5000;return s;
        }
        Dictionary<string,int> Counts(DrawingIdeaContext ctx,int level=4,int n=400)
        {
            var counts=new Dictionary<string,int>();var rnd=new Random(5);
            for(int i=0;i<n;i++){var idea=TamagochiDrawingIdeas.Choose(ctx,level,rnd.NextDouble());counts[idea.Choice.Theme]=counts.GetValueOrDefault(idea.Choice.Theme)+1;}
            return counts;
        }
        var plain=Author();var plainCounts=Counts(new(plain,"r1","garden",Array.Empty<DrawingPeer>()));
        check(plainCounts.Keys.All(k=>TamagochiDrawingThemes.Neutral.Contains(k) || k is "fruit" or "toy" or "player") && plainCounts.Count>=5,
            "no memories: neutral themes (and its favourite fruit or toy), several of them");
        var ballFan=Author();for(int i=0;i<6;i++)ballFan.LearnedPreferences.Credit(LearnedItemGroup.Toy,"beach-ball",ballFan.History.Seconds+i*60,"ball-"+i);
        ballFan.History.Seconds+=400;
        var fanIdeas=TamagochiDrawingIdeas.Options(new(ballFan,"r1","garden",Array.Empty<DrawingPeer>()),4);
        var fanCounts=Counts(new(ballFan,"r1","garden",Array.Empty<DrawingPeer>()));
        check(fanIdeas.Any(o=>o.Theme=="toy" && o.Subject=="beach-ball") && fanCounts.GetValueOrDefault("toy")>plainCounts.GetValueOrDefault("toy")*2 && fanCounts.Count>=4,
            $"a Tamagochi that often plays with the ball draws the ball more often, but not always (toy {fanCounts.GetValueOrDefault("toy")} vs {plainCounts.GetValueOrDefault("toy")} of 400)");
        var fond=Author();
        fond.History.Record(TamagochiMemoryKind.SharedRest,"shared-rest","garden","Rested with Bean.",.8f,.9f,new[]{"r2"});
        var peers=new[]{new DrawingPeer("r2","Bean","dd605b",85,false),new DrawingPeer("r3","Pip","668ce2",-10,false)};
        var fondCounts=Counts(new(fond,"r1","garden",peers));
        var fondOptions=TamagochiDrawingIdeas.Options(new(fond,"r1","garden",peers),4);
        check(fondCounts.GetValueOrDefault("tamagochi")+fondCounts.GetValueOrDefault("friends")>60 && fondOptions.All(o=>o.Subject!="r3"),
            $"a Tamagochi fond of another draws it (or the two of them) often; a Tamagochi it dislikes never ({fondCounts.GetValueOrDefault("tamagochi")}+{fondCounts.GetValueOrDefault("friends")} of 400)");
        check(fondOptions.First(o=>o.Theme=="friends").Memory!=null,"a drawing of friends keeps the memory it came from");
        var traveller=Author();traveller.Bond=90;
        traveller.History.Record(TamagochiMemoryKind.FirstVisit,"visit","coastal-cove","Visited Coastal Cove for the first time.",.6f,.9f);
        traveller.History.Record(TamagochiMemoryKind.AnimalSeen,"animal-penguin","coastal-cove","Met a penguin.",.5f,.8f);
        var tripCounts=Counts(new(traveller,"r1","garden",Array.Empty<DrawingPeer>()));
        check(tripCounts.GetValueOrDefault("outing")+tripCounts.GetValueOrDefault("walk")>30 && tripCounts.GetValueOrDefault("animal")>20 && tripCounts.GetValueOrDefault("player")>plainCounts.GetValueOrDefault("player"),
            "after an outing: the place, the walk with the gardener and the animal it met are drawn more often");
        var low=Counts(new(fond,"r1","garden",peers),level:1);
        check(low.GetValueOrDefault("friends")<fondCounts.GetValueOrDefault("friends"),"scenes from memories are rarer for beginners");
        var repeat=Author();repeat.Drawings.AddRange(Enumerable.Range(0,3).Select(i=>new TamagochiDrawingRecord{Id="d"+i,AuthorId="r1",Theme="flower",AuthorSeconds=i}));
        check(Counts(new(repeat,"r1","garden",Array.Empty<DrawingPeer>())).GetValueOrDefault("flower")<plainCounts.GetValueOrDefault("flower")*.5f,"what it drew lately is drawn less (variety)");
        var clever=Author();clever.Intelligence=3000;
        check(Counts(new(clever,"r1","garden",Array.Empty<DrawingPeer>())).GetValueOrDefault("imagination")>plainCounts.GetValueOrDefault("imagination"),"intelligence leans toward imagination within the level");

        // ---- Album ----
        var artist=Author();
        var idea=TamagochiDrawingIdeas.Choose(new(fond,"r1","garden",peers),3,.5);
        var made=TamagochiDrawingIdeas.Record(new(artist,"r1","garden",peers),idea,3,1234,99);
        check(TamagochiAlbum.Add(artist,made) && !TamagochiAlbum.Add(artist,made) && artist.Drawings.Count==1,"album: a drawing is added once (no duplicates)");
        var before=DrawingCanvas.Render(TamagochiDrawingComposer.Compose(made)).Pixels;
        artist.Skills[TamagochiLessonCatalog.Drawing]=5;
        check(DrawingCanvas.Render(TamagochiDrawingComposer.Compose(artist.Drawings[0])).Pixels.SequenceEqual(before) && artist.Drawings[0].Level==3,"an old drawing never changes when its author gets better");
        var save=Owner(1);var resident=save.GardenEggs[0].Tamagochi!;TamagochiAlbum.Add(resident,made);TamagochiAlbum.Add(save,TamagochiDrawingIdeas.Record(new(save,"main","garden",peers),idea,5,99,7,"main-1"));
        var dir2=Path.Combine(Path.GetTempPath(),"MoriAlbumTests-"+Guid.NewGuid());
        try
        {
            Directory.CreateDirectory(dir2);var file=Path.Combine(dir2,"pet.json");
            SaveStore.Save(file,save);var back=SaveStore.Load(file,out _);
            var r=back.GardenEggs[0].Tamagochi!.Drawings.Single();
            check(r.Id==made.Id && r.Theme==made.Theme && r.Level==3 && r.Seed==99 && r.Version==TamagochiDrawingComposer.Version && r.Memory==made.Memory && back.Drawings.Single().Id=="main-1",
                "album: save/load keeps every drawing of every Tamagochi (id, author, theme, level, time, seed, version, memory)");
            check(DrawingCanvas.Render(TamagochiDrawingComposer.Compose(r)).Pixels.SequenceEqual(before),"album: a loaded drawing looks exactly the same");
            var json=File.ReadAllText(file);
            check(json.Length<200000 && !json.Contains("Pixels"),"album: compact records in the save, no images");
            var old=System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();old.Remove("Drawings");foreach(var egg in old["GardenEggs"]!.AsArray())egg!["Tamagochi"]!.AsObject().Remove("Drawings");
            foreach(var skill in new[]{old["Skills"],old["GardenEggs"]![0]!["Tamagochi"]!["Skills"]})skill?.AsObject().Remove(TamagochiLessonCatalog.Drawing);
            File.WriteAllText(file,old.ToJsonString());var legacy=SaveStore.Load(file,out _);
            check(legacy.Drawings.Count==0 && legacy.GardenEggs[0].Tamagochi!.Drawings.Count==0 && TamagochiCreativeSkills.Level(legacy,TamagochiCreativeSkills.Drawing)==0 && legacy.Name==save.Name,
                "an old save: Drawing reads 0, the album starts empty, everything else is kept");
        }
        finally{if(Directory.Exists(dir2))Directory.Delete(dir2,true);}
        var broken=new PetState();broken.Drawings.Add(new TamagochiDrawingRecord{Id="x",Theme="nonsense",Level=9});broken.Drawings.Add(new TamagochiDrawingRecord{Id="x"});broken.Drawings.Add(new TamagochiDrawingRecord{Id=""});
        TamagochiAlbum.Validate(broken);
        check(broken.Drawings.Count==1 && broken.Drawings[0].Level==5 && broken.Drawings[0].Theme=="flower","album validation repairs broken entries and drops duplicates");
        var full2=new PetState();for(int i=0;i<TamagochiAlbum.Capacity;i++)full2.Drawings.Add(new TamagochiDrawingRecord{Id="f"+i});
        check(TamagochiAlbum.Full(full2) && !TamagochiAlbum.Add(full2,new TamagochiDrawingRecord{Id="new"}) && full2.Drawings.Count==TamagochiAlbum.Capacity && full2.Drawings[0].Id=="f0",
            "a full album keeps every old drawing (nothing is deleted automatically; the new one is not kept)");
        var png=full.Png();
        check(png.Length>200 && png[0]==137 && png[1]==(byte)'P',"a drawing can be written as a PNG (editor previews)");

        StoryChecks(check);
        if(Environment.GetEnvironmentVariable("MORI_DRAW_DEMO") is {Length:>0} demo)Demo(demo);
        PortraitChecks(check,3);PortraitChecks(check,4);
        if(Environment.GetEnvironmentVariable("MORI_DRAW_DEMO") is {Length:>0} models)ModelDemo(models);
        ModelChecks(check);
    }

    // ---- Version 4 (G.5B): the pages of version 3 with the pets and the hero as they look now. ----
    private static readonly PetLook Rosy=new(){Mouth=1,Child=true,Size=.91f};
    private static PetLook Egg(string body,string iris,int mouth=0,bool child=true)=>new(){Body=body,Paws=body,Iris=iris,Mouth=mouth,Child=child,Size=child ? .91f : 1.06f};
    private static TamagochiDrawingRecord Now(string theme,int level,int seed,string subject="",string memory="",PetLook? friend=null,PetLook? me=null,string person=PersonLooks.Boy)=>
        new(){Id=$"m-{theme}-{level}-{seed}",AuthorId="r0",AuthorName="Pupil",Theme=theme,Subject=subject,SubjectName=subject,Tint="4d7df0",AuthorTint="e8adba",Level=level,Seed=seed,Version=4,Memory=memory,
            AuthorLook=me ?? Rosy,SubjectLook=friend ?? Egg("4d7df0","e0902a",2),Person=person,PersonEdition=PersonLooks.Edition(person)};
    private static void ModelChecks(Action<bool,string> check)
    {
        static HashSet<string> Colours(DrawingComposition c)=>c.Strokes.Select(s=>$"{s.Color.R:x2}{s.Color.G:x2}{s.Color.B:x2}").ToHashSet();
        static DrawingCanvas R(TamagochiDrawingRecord r)=>DrawingCanvas.Render(TamagochiDrawingComposer.Compose(r));
        static TamagochiDrawingRecord Copy(TamagochiDrawingRecord r)=>System.Text.Json.JsonSerializer.Deserialize<TamagochiDrawingRecord>(System.Text.Json.JsonSerializer.Serialize(r))!;
        static string Crayon(string hex){var c=TamagochiDrawingComposer.CrayonFor(hex);return $"{c.R:x2}{c.G:x2}{c.B:x2}";}
        check(Crayon("4d7df0")=="4d7df0" && Crayon("f4f1ea")=="f4f1ea" && Crayon("e8adba")!="e8adba","strong colours and white are drawn as they are, a pale pink a little stronger");
        // The subject has its own colours, eyes and mouth.
        var blue=Egg("4d7df0","e0902a",2,false);
        foreach(var look in new[]{Rosy,blue,Egg("2aa577","c9502f",1),Egg("7de0ea","b8385f")})
        {
            var c=TamagochiDrawingComposer.Compose(Now("tamagochi",5,21,"","",look));var used=Colours(c);
            check(used.Contains(Crayon(look.Body)) && used.Contains(Crayon(look.Paws)) && used.Contains(look.Iris),$"version 4: a pet {look.Body} is drawn in its own body, paw and eye colours");
            check(c.Strokes.Any(s=>s.Part=="friend mouth")==(look.Mouth>0),"version 4: only a pet born with a mouth has one in the drawing");
        }
        float Mouth(int kind){var m=TamagochiDrawingComposer.Compose(Now("friends",4,21,"","",Egg("4d7df0","e0902a",kind))).Strokes.First(s=>s.Part=="friend mouth").Points;return m[m.Length/2].Y-(m[0].Y+m[^1].Y)/2;}
        check(Mouth(1)>0 && Mouth(2)<0,"version 4: the two born mouths, \"v\" and \"^\", keep their shape");
        foreach(string part in new[]{"friend","friend body","friend paw","friend foot","friend light","friend eye","friend eye white","friend eye light","friend cheek"})
            check(TamagochiDrawingComposer.Compose(Now("tamagochi",5,21,"","",blue)).Strokes.Any(s=>s.Part==part),"version 4: the drawn pet has its "+part);
        // The eyes: one drawing twice. Every line, and on the finished page every crumb of chalk, is the same in both; they
        // stand upright at one height, are never gone over a second time and never half hidden.
        foreach(var (theme,who) in new[]{("tamagochi","friend"),("friends","friend"),("friends","me"),("player","gardener")})foreach(int level in new[]{1,2,3,4,5})foreach(string iris in new[]{"33363f","e0902a"})for(int seed=1;seed<=8;seed++)
        {
            var c=TamagochiDrawingComposer.Compose(Now(theme,level,seed*131,"","",Egg("4d7df0",iris,1,seed%2==0),Egg("e8adba",iris,1)));
            var marks=c.Strokes.Where(s=>s.IsEye && s.Part.StartsWith(who+" ")).GroupBy(s=>s.Eye).OrderBy(g=>g.Key).Select(g=>g.ToArray()).ToArray();
            if(level>=3)check(marks.All(m=>m.Length==marks[0].Length && !m[0].Part.EndsWith(" again")),"version 4: every eye is whole and drawn once");
            if(marks.Length!=2)continue;
            var by=marks[1][0].EyeAt-marks[0][0].EyeAt;
            check(by.Y==0 && marks[0].Zip(marks[1]).All(p=>p.First.Color==p.Second.Color && p.First.Width==p.Second.Width && p.First.Points.Zip(p.Second.Points).All(q=>(q.First+by-q.Second).Length<1e-5f)),"version 4: both eyes are the same lines at one height");
            if(level<3)continue;
            // Only the eyes on an empty page: nothing beside them can cover one of them.
            var page=DrawingCanvas.Render(new(c.Record,marks.SelectMany(m=>m).ToList(),c.Parts.ToList(),c.Seconds),480,360);
            (int X,int Y) At(DrawPoint p)=>((int)MathF.Round(p.X*480),(int)MathF.Round(p.Y*360));
            var one=At(marks[0][0].EyeAt);var two=At(marks[1][0].EyeAt);int reach=Math.Min(14,(two.X-one.X)/2-2),other=0;
            for(int y=-20;y<=20;y++)for(int x=-reach;x<=reach;x++)for(int k=0;k<3;k++)
                if(Math.Abs(page.Pixels[((one.Y+y)*480+one.X+x)*4+k]-page.Pixels[((two.Y+y)*480+two.X+x)*4+k])>6)other++; // (the paper itself has a faint grain)
            check(other==0,"version 4: both eyes are alike down to the crumbs of chalk ("+other+")");
        }
        // Young and grown: other proportions; a real difference in size between two friends.
        float Share(PetLook look){var c=TamagochiDrawingComposer.Compose(Now("tamagochi",5,21,"","",look));var h=c.Parts.First(p=>p.Name=="friend");var all=c.Parts.First(p=>p.Name=="friend figure");return h.H/all.H;}
        check(Share(Egg("4d7df0","e0902a"))>Share(blue)*1.05f,"version 4: a young pet has a bigger head for its body than a grown one");
        float Height(PetLook friend){var c=TamagochiDrawingComposer.Compose(Now("friends",5,21,"","",friend));return c.Parts.First(p=>p.Name=="friend figure").H/c.Parts.First(p=>p.Name=="me figure").H;}
        check(Height(blue)>Height(Egg("4d7df0","e0902a"))*1.08f,"version 4: a grown friend is taller than a young one beside the same artist");
        // The look of the moment: stored in the record, read back the same, never touched by a later look.
        var kept=Now("friends",5,33,"","",blue);var before=R(kept);var loaded=Copy(kept);
        check(Diff(before,R(loaded))==0 && loaded.SubjectLook!.Iris==blue.Iris && loaded.Person==PersonLooks.Boy && loaded.PersonEdition==1,"version 4: a drawing saved and loaded is the same picture, with the looks of its moment");
        check(Diff(before,R(Now("friends",5,33,"","",Rosy)))>.02f,"version 4: another subject gives another picture");
        var old=Story("tamagochi",5,3,"","dd605b");string json=System.Text.Json.JsonSerializer.Serialize(old);
        check(!json.Contains("Look") && !json.Contains("Person") && Diff(R(old),R(Copy(old)))==0,"older drawings are written without the new fields and stay the same");
        var bare=Now("tamagochi",5,3);bare.SubjectLook=bare.AuthorLook=null;bare.Person=null;check(TamagochiDrawingComposer.Compose(bare).Strokes.Count>20,"version 4: a record without looks is still drawn");
        var broken=Now("friends",5,3,"","",new(){Size=float.NaN,Wide=900,Tall=-4,Mouth=77});check(TamagochiDrawingComposer.Compose(broken).Strokes.All(s=>s.Points.All(p=>float.IsFinite(p.X) && float.IsFinite(p.Y))),"version 4: a damaged look cannot break a drawing");
        // The hero: hair, visor, jacket, scarf, gloves, shoes in the colours of the look, from level 2 on.
        var hero=PersonLooks.Of(PersonLooks.Boy,0);
        foreach(int level in new[]{2,3,4,5})
        {
            var used=Colours(TamagochiDrawingComposer.Compose(Now("player",level,30)));
            check(new[]{hero.Hair,hero.Jacket,hero.Shorts,hero.Shoes,hero.Scarf!,hero.Visor!,hero.Gloves!,hero.Skin}.All(h=>used.Contains(Crayon(h))),$"version 4, level {level}: the gardener has the hero's hair, visor, scarf, jacket, gloves, shorts and shoes");
        }
        // Different compositions; each theme's page is well used, at least as well as in version 3.
        var stories=Enumerable.Range(0,30).Select(i=>TamagochiDrawingComposer.GardenerStory(Now("player",5,i))).Distinct().ToArray();
        check(stories.Length>=3,"version 4: at least three compositions with the gardener ("+string.Join(", ",stories)+")");
        check(TamagochiDrawingComposer.GardenerStory(Now("player",5,30,"","Pleasant|food-red|garden|"))=="gift","version 4: the memory of a meal becomes the picture of a gift");
        for(int i=30;i<33;i++){var c=TamagochiDrawingComposer.Compose(Now("player",5,i));check(c.Parts.Any(p=>p.Name=="gardener figure") && c.Parts.Any(p=>p.Name=="me figure")==(TamagochiDrawingComposer.GardenerStory(c.Record)!="wave"),"version 4: the gardener, and the artist beside them when the picture is about both");}
        for(int level=2;level<=5;level++)
        {
            float Used(int v,string? theme=null)=>Stories.Where(t=>theme==null || t.Theme==theme).SelectMany((t,k)=>new[]{40,41,42}.Select(d=>{var x=Now(t.Theme,level,d+k,t.Subject,t.Memory);x.Version=v;return Page(TamagochiDrawingComposer.Compose(x)).Used;})).Average();
            foreach(string? theme in new[]{null,"player","walk","tamagochi","friends"}){float a=Used(3,theme),b=Used(4,theme);check(b>=a-.05f,$"version 4, level {level}: no more empty space than before in {theme ?? "all themes"} ({a:0.00} -> {b:0.00})");}
        }
        // The heroine: her own hair with two horns, shirt with a star, straps and ringed stockings, and nothing of the hero's.
        var girl=PersonLooks.Of(PersonLooks.Girl,0);
        foreach(int level in new[]{2,3,4,5})
        {
            var c=TamagochiDrawingComposer.Compose(Now("player",level,30,person:PersonLooks.Girl));var used=Colours(c);
            check(new[]{girl.Hair,girl.Jacket,girl.Shorts,girl.Shoes,girl.Gloves!,girl.Skin,girl.Stockings!}.All(h=>used.Contains(Crayon(h))) && !used.Contains(Crayon(hero.Hair)) && !used.Contains(Crayon(hero.Scarf!)),$"level {level}: the heroine is drawn in her own colours");
            check(new[]{"horn","tie","star","stocking ring"}.All(p=>c.Strokes.Any(s=>s.Part.EndsWith(" "+p))) && !c.Strokes.Any(s=>s.Part.Contains("visor") || s.Part.Contains("scarf")),$"level {level}: the heroine has her horns of hair, the star and the ringed stockings, no visor and no scarf");
            check(!TamagochiDrawingComposer.Compose(Now("player",level,30)).Strokes.Any(s=>s.Part.EndsWith(" horn") || s.Part.EndsWith(" star") || s.Part.EndsWith(" stocking ring")),$"level {level}: the hero is drawn as before");
        }
        // The hero and the heroine are different people: a pet draws the one it is fond of; one that is fond of nobody yet draws the one who is here.
        var fond=new PetState();
        DrawingIdeaContext Seen(string gardener)=>new(fond,"r0","garden",Array.Empty<DrawingPeer>(),"e8adba",Gardener:gardener);
        var portrait=new DrawingIdea(new("player","","","",1,"Asked"),Array.Empty<DrawingIdeaOption>());
        check(TamagochiDrawingIdeas.Record(Seen(PersonLooks.Boy),portrait,5,1,7).Person==PersonLooks.Boy && TamagochiDrawingIdeas.Record(Seen(PersonLooks.Girl),portrait,5,1,7) is {Person:PersonLooks.Girl,PersonEdition:1} && TamagochiDrawingIdeas.Record(Seen("somebody-later"),portrait,5,1,7).Person==PersonLooks.Boy,"a drawing of the gardener shows the one who is here at that moment");
        fond.CharacterRelationships[PersonLooks.Girl]=40;fond.CharacterRelationships[PersonLooks.Boy]=-10;
        check(TamagochiDrawingIdeas.Record(Seen(PersonLooks.Boy),portrait,5,1,7).Person==PersonLooks.Girl,"a pet that is fond of the heroine draws her, whoever is here");
        check(PersonLooks.Of("player",0).Hair==PersonLooks.Of(PersonLooks.Boy,0).Hair && PersonLooks.Edition("player")==1,"older drawings of the hero stay as they are");
        // Anybody else: one more entry in the catalogue, the same compositions, no other code.
        const string test="test-person";
        try
        {
            PersonLooks.Add(test,hero with{Hair="a83a5e",Jacket="3c9a78",Visor=null,Scarf=null,HairFall=.9f});
            for(int i=30;i<33;i++)
            {
                var a=TamagochiDrawingComposer.Compose(Now("player",5,i));var b=TamagochiDrawingComposer.Compose(Now("player",5,i,person:test));var used=Colours(b);
                check(TamagochiDrawingComposer.GardenerStory(a.Record)==TamagochiDrawingComposer.GardenerStory(b.Record) && used.Contains(Crayon("a83a5e")) && used.Contains(Crayon("3c9a78")) && !used.Contains(Crayon(hero.Hair)) && !b.Strokes.Any(s=>s.Part.Contains("visor") || s.Part.Contains("scarf")),"another person from the catalogue is drawn on the same page with their own look");
            }
            var tamagochi=new PetState();tamagochi.CharacterRelationships.Clear();tamagochi.CharacterRelationships[PersonLooks.Boy]=20;tamagochi.CharacterRelationships[test]=60;
            check(TamagochiDrawingIdeas.PersonFor(tamagochi,null)==test,"without a memory the closest known person is drawn");
            tamagochi.History.Record(TamagochiMemoryKind.Pleasant,"player-care","garden","The gardener was kind.",.8f,.8f,new[]{PersonLooks.Boy,"r2"});
            check(TamagochiDrawingIdeas.PersonFor(tamagochi,tamagochi.History.Events[^1].Key)==PersonLooks.Boy,"a drawing about a memory shows the person of that memory");
            var edition=TamagochiDrawingComposer.Compose(Now("player",5,30));PersonLooks.Add(test,hero with{Hair="222266"});
            check(PersonLooks.Of(test,1).Hair=="a83a5e" && PersonLooks.Of(test,0).Hair=="222266" && edition.Record.PersonEdition==1,"a new edition of a look leaves the drawings of the old one as they are");
        }
        finally{PersonLooks.Remove(test);}
        check(!PersonLooks.Known(test) && PersonLooks.Of("somebody-later",3).Hair==hero.Hair && PersonLooks.Ids.Order().SequenceEqual(new[]{PersonLooks.Boy,PersonLooks.Girl}),"an unknown person is drawn as the hero; the catalogue holds the hero and the heroine");
        var alone=new PetState();alone.CharacterRelationships.Clear();check(TamagochiDrawingIdeas.PersonFor(alone,"gone|memory|garden|")==GameContext.ActiveCharacter,"a pet that knows nobody draws the current hero");
        // The looks are taken when the drawing is made.
        var looks=new Dictionary<string,PetLook>{["r0"]=Rosy,["r2"]=blue};
        var context=new DrawingIdeaContext(alone,"r0","garden",Array.Empty<DrawingPeer>(),"e8adba",id=>looks.GetValueOrDefault(id));
        var made=TamagochiDrawingIdeas.Record(context,new DrawingIdea(new DrawingIdeaOption(TamagochiDrawingThemes.Friends,"r2","Blue","4d7df0",1,""),Array.Empty<DrawingIdeaOption>()),5,10,7);
        looks["r2"]=Rosy;check(made.Version==4 && made.SubjectLook==blue && made.AuthorLook==Rosy && made.Person==null,"the look of the subject is the one it had when the drawing was made");
        // Words: the old species name is nowhere in what the player reads about a drawing.
        var words=Stories.SelectMany(t=>Enumerable.Range(1,5).SelectMany(l=>{var x=Now(t.Theme,l,l,t.Subject,t.Memory);x.SubjectName="";return new[]{TamagochiDrawingThemes.Title(x),TamagochiDrawingComposer.Story(x),TamagochiDrawingThemes.ThemeLabel(t.Theme)};})).Distinct().ToArray();
        check(words.All(w=>!w.Contains("Tamagochi")),"titles, themes and stories use the names of today: "+string.Join(" / ",words.Take(6)));
    }
    internal static void ModelDemo(string dir)
    {
        DrawingCanvas R(TamagochiDrawingRecord r,int w=288,int h=216)=>DrawingCanvas.Render(TamagochiDrawingComposer.Compose(r),w,h);
        void Sheet(string name,IEnumerable<DrawingCanvas> all,int columns)=>File.WriteAllBytes(Path.Combine(dir,name+".png"),DrawingCanvas.Sheet(all.ToArray(),columns));
        // The eyes in large: levels 3 to 5, two pets, dark and bright eyes.
        Sheet("eyes",new[]{Now("tamagochi",5,21,"","",Rosy),Now("tamagochi",4,22,"","",Egg("4d7df0","e0902a",2,false)),Now("tamagochi",3,23,"","",Egg("f4f1ea","3d62c9")),Now("friends",5,24,"","",Egg("6d4d68","33363f",1)),Now("friends",4,25,"","",Egg("7de0ea","b8385f",2)),Now("player",5,30,person:PersonLooks.Girl)}.Select(r=>R(r,600,450)),3);
        Sheet("g5b-pet-levels",new[]{Rosy,Egg("4d7df0","e0902a",2,false)}.SelectMany(k=>Enumerable.Range(1,5).Select(l=>R(Now("tamagochi",l,k==Rosy ? 21 : 34,"","",k)))),5);
        Sheet("g5b-pets",new[]{Rosy,Egg("f4f1ea","3d62c9"),Egg("d8404c","2f7f6f",1),Egg("f0b92c","7a3f9a",0,false),Egg("2aa577","c9502f",1),Egg("7de0ea","b8385f",2),Egg("8a5bd0","3fae8a",1,false),Egg("1d1e26","d9a12c",2)}.Select((k,i)=>R(Now("tamagochi",5,60+i,"","",k))),4);
        Sheet("g5b-hero-levels",Enumerable.Range(1,5).Select(l=>R(Now("player",l,l>2 ? 30 : 3+l))),5);
        Sheet("g5b-hero-scenes",new[]{R(Now("player",5,30),384,288),R(Now("player",5,31),384,288),R(Now("player",5,32),384,288),R(Now("walk",5,33),384,288),R(Now("player",4,31),384,288),R(Now("walk",3,33),384,288)},3);
        Sheet("g5b-themes",Stories.Select((t,i)=>R(Now(t.Theme,5,40+i,t.Subject,t.Memory),256,192)),7);
        Sheet("g5b-themes-3",Stories.Select((t,i)=>R(Now(t.Theme,3,40+i,t.Subject,t.Memory),256,192)),7);
        Sheet("g5b-themes-2",Stories.Select((t,i)=>R(Now(t.Theme,2,40+i,t.Subject,t.Memory),256,192)),7);
    }

    // ---- What a published version draws must stay reproducible for ever: one fingerprint per version of every line,
    // colour, width and time of 130 pictures, taken from commit f6b1c80 (version 4: taken again when its eyes were mended). How the chalk lies on the paper (the canvas)
    // is the same for all versions and not part of it. ----
    private const string GoldenV1="ED3932CFAD1B8A8A9FDAAF78ACE044B5";
    private const string GoldenV2="1CADAD1F9D8AC486E916B54816C4CC17";
    private const string GoldenV3="DA06662351BA5E06ED56AD10392AD5B1";
    private const string GoldenV4="0D8AA1E337455D0C2B45888D08D0FE4D";
    private static string Golden(int version=1)
    {
        using var h=System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        foreach(var theme in TamagochiDrawingThemes.All)for(int level=1;level<=5;level++)foreach(int seed in new[]{3,1450})
        {
            var c=TamagochiDrawingComposer.Compose(new TamagochiDrawingRecord{Id="golden",Theme=theme,Subject=theme switch{"fruit"=>FruitKinds.Blue,"toy"=>"toy-car","animal"=>"songbird","imagination"=>"moon","outing"=>"coastal-cove",_=>""},Tint="668ce2",AuthorTint=version>1 ? "74c4ea" : "",Level=level,Seed=seed,Version=version});
            h.AppendData(BitConverter.GetBytes(c.Seconds));h.AppendData(BitConverter.GetBytes(c.Strokes.Count));
            foreach(var s in c.Strokes)
            {
                h.AppendData(new[]{s.Color.R,s.Color.G,s.Color.B,(byte)(s.Fill ? 1 : 0)});h.AppendData(System.Text.Encoding.UTF8.GetBytes(s.Part.Replace("tamagochi","ch\u0061o"))); // the references were taken under the former name
                foreach(float v in new[]{s.Width,s.Start,s.Seconds})h.AppendData(BitConverter.GetBytes(v));
                foreach(var q in s.Points){h.AppendData(BitConverter.GetBytes(q.X));h.AppendData(BitConverter.GetBytes(q.Y));}
            }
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
        check(Golden(4) is var four && four==GoldenV4,"version 4: every line of all 130 reference drawings is exactly what is published ("+four+")");
        check(Golden(3)==GoldenV3,"version 3: every line of all 130 reference drawings is exactly what the game drew before the new models");
        check(Golden(2)==GoldenV2,"version 2: every line of all 130 reference drawings is exactly what G.5A drew");
        check(Golden()==GoldenV1,"version 1: every line of all 130 reference drawings is exactly what G.5 drew (old albums keep their drawings)");
        check(new TamagochiDrawingRecord().Version==1 && TamagochiDrawingComposer.Version==4,"a record that names no version is an old one; new garden drawings are version 4");
        var untouched=new PetState();untouched.Drawings.Add(new TamagochiDrawingRecord{Id="old",Theme="tree",Level=4,Seed=8,Version=1,AuthorId="a"});TamagochiAlbum.Validate(untouched);
        check(untouched.Drawings[0].Version==1 && Diff(DrawingCanvas.Render(TamagochiDrawingComposer.Compose(untouched.Drawings[0])),DrawingCanvas.Render(TamagochiDrawingComposer.Compose(Story("tree",4,8))))>.05f,
            "loading an album does not move old drawings to the new algorithm");
        int[] seeds={11,47,133};
        var all=Enumerable.Range(1,5).ToDictionary(l=>l,l=>Stories.SelectMany(t=>seeds.Select(s=>(t.Theme,t.Subject,C:TamagochiDrawingComposer.Compose(Story(t.Theme,l,s,t.Subject,"dd605b",t.Memory))))).ToArray());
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
        check(all[3].All(x=>x.C.Parts.Any(p=>p.Name=="me figure")),"level 3: the Tamagochi itself is in the picture, with what it is about");
        check(all[4].All(x=>x.C.Parts.Any(p=>p.Name=="me figure") && Kinds(x.C)>=14) && all[4].Average(x=>Figures(x.C))>all[3].Average(x=>Figures(x.C))+.3f,"level 4: a detailed scene with surroundings and company");
        check(all[5].All(x=>Figures(x.C)>=2 && Kinds(x.C)>=22),"level 5: a whole story: at least two characters in a place with many things");
        check(page[1].Min(p=>p.Used)>=.45f && page[2].Min(p=>p.Used)>=.40f && page[3].Min(p=>p.Used)>=.55f && page[4].Min(p=>p.Used)>=.65f && page[5].Min(p=>p.Used)>=.75f,"the page is used at every level (not a small thing on an empty sheet)");
        check(page.All(k=>k.Value.All(p=>p.Hole<=3)),"no large empty area in any picture (at most 3 of 8 x 3 of 6 cells)");
        check(all.Values.All(v=>v.All(x=>x.C.Parts.All(p=>p.Name is not "sky"))) && all.Values.SelectMany(v=>v).All(x=>{var c=new DrawingCanvas(96,72,transparent:true);c.Begin(x.C);c.AdvanceTo(x.C.Seconds+1);int n=0;for(int i=3;i<c.Pixels.Length;i+=4)if(c.Pixels[i]>0)n++;return n<96*72*.80f;}),
            "the page is filled by the story, never by a flat background colour");
        check(all[5].All(x=>x.C.Strokes.All(s=>s.Width>=.006f)) && all[5].Max(x=>x.C.Colors)<=12,"level 5 is still a child's crayon picture (thick lines, a box of 12)");
        var toys=Enumerable.Range(1,5).Select(l=>DrawingCanvas.Render(TamagochiDrawingComposer.Compose(Story("toy",l,7,"beach-ball")))).ToArray();
        bool distinct=true;for(int i=0;i<5;i++)for(int j=i+1;j<5;j++)distinct&=Diff(toys[i],toys[j])>.05f;
        check(distinct,"stories: every pair of levels of one story is clearly different");
        var pictures=Stories.Select(t=>DrawingCanvas.Render(TamagochiDrawingComposer.Compose(Story(t.Theme,5,7,t.Subject,"dd605b",t.Memory)))).ToArray();
        bool own=true;for(int i=0;i<pictures.Length;i++)for(int j=i+1;j<pictures.Length;j++)if(!(Stories[i].Theme is "tamagochi" or "toy" or "friends" && Stories[j].Theme is "friends"))own&=Diff(pictures[i],pictures[j])>.02f;
        check(own,"stories: different stories are different pictures");
        check(Diff(DrawingCanvas.Render(TamagochiDrawingComposer.Compose(Story("garden",5,3))),DrawingCanvas.Render(TamagochiDrawingComposer.Compose(Story("garden",5,4))))>.02f,"stories: the same story is never drawn the same way twice");
        // The examples of the task, by what is in the picture.
        bool Has(string theme,string subject,string memory,params string[] parts){var c=TamagochiDrawingComposer.Compose(Story(theme,5,9,subject,"dd605b",memory));return parts.All(p=>c.Parts.Any(x=>x.Name==p));}
        check(Has("toy","beach-ball","","me figure","ball") && Has("tamagochi","","","me figure","friend figure","path") && Has("tree","","","me figure","trunk","me small fruit".Replace("me ","")) && Has("pond","","","me figure","water","fish") &&
            Has("player","player","","me figure","gardener head") && Has("flower","","","me figure","petal","butterfly") && Has("garden","","","me figure","friend figure","another figure","ball") && Has("outing","coastal-cove","","me figure","sea","boat","sand castle"),
            "stories: ball game, walk of two, fruit under a tree, swimming with fish, time with the gardener, looking at flowers, a game of several, a remembered trip");
        check(Has("friends","","SharedRest|shared-rest|garden|r2","me closed eye","friend closed eye") && Has("friends","","Pleasant|ball-game|garden|r2","ball") && Has("friends","","Pleasant|music|garden|r2","note"),"stories: what the two did together (rest, play, music) comes from the memory");
        // The author and its friend keep their own colours.
        var mine=Story("tamagochi",5,9,"","dd605b");mine.AuthorTint="668ce2";var other=Story("tamagochi",5,9,"","dd605b");other.AuthorTint="e6ce4a";
        check(Diff(DrawingCanvas.Render(TamagochiDrawingComposer.Compose(mine)),DrawingCanvas.Render(TamagochiDrawingComposer.Compose(other)))>.01f,"stories: the author draws itself in its own colour");
        check(Enumerable.Range(1,5).All(l=>{var d=TamagochiDrawingComposer.Duration(l,2);return all[l].All(x=>x.C.Seconds>=d.Min-.01f && x.C.Seconds<=d.Max+.01f);}),"stories: the drawing time stays within the level's limits");
        check(Stories.All(t=>Enumerable.Range(1,5).All(l=>TamagochiDrawingComposer.Story(Story(t.Theme,l,1,t.Subject,"",t.Memory)).Length>5)) && TamagochiDrawingComposer.Story(new TamagochiDrawingRecord{Theme="tree",Level=5})=="","stories: every new drawing can say what it shows");
        // Transparent canvas (the ground): the same strokes, nothing where nothing is drawn, gradual like paper.
        var comp=TamagochiDrawingComposer.Compose(Story("toy",4,3,"beach-ball"));
        var paper=DrawingCanvas.Render(comp);var ground=new DrawingCanvas(transparent:true);ground.Begin(comp);
        bool blank=true;for(int i=3;i<ground.Pixels.Length;i+=4)blank&=ground.Pixels[i]==0;
        for(float t=0;t<=comp.Seconds+.5f;t+=1/30f)ground.AdvanceTo(t);
        var once=new DrawingCanvas(transparent:true);once.Begin(comp);once.AdvanceTo(comp.Seconds+1);
        int clear=0,mixed=0;for(int i=0;i<ground.Pixels.Length;i+=4){if(ground.Pixels[i+3]==0){clear++;if(Math.Abs(paper.Pixels[i]-DrawingCanvas.Paper.R)>14)mixed++;}}
        check(blank && clear>ground.Pixels.Length/4*.25f && mixed==0 && ground.Pixels.SequenceEqual(once.Pixels),"on the ground: a transparent picture with exactly the strokes of the paper one, growing gradually");
    }
    private static TamagochiDrawingRecord Story(string theme,int level,int seed,string subject="",string tint="",string memory="")=>
        new(){Id=$"s-{theme}-{level}-{seed}",AuthorId="r0",AuthorName="Pupil",Theme=theme,Subject=subject,SubjectName=subject,Tint=tint,AuthorTint="74c4ea",Level=level,Seed=seed,Version=2,Memory=memory};
    private static readonly (string Theme,string Subject,string Memory)[] Stories={("flower","",""),("tree","",""),("fruit",FruitKinds.Heart,""),("pond","",""),("garden","",""),("toy","beach-ball",""),("toy","toy-car",""),("toy","drums",""),
        ("toy","building-blocks",""),("tamagochi","",""),("player","player",""),("animal","rabbit",""),("animal","songbird",""),("imagination","rainbow",""),("imagination","moon",""),("imagination","star",""),("imagination","cloud",""),("imagination","sun",""),
        ("friends","",""),("friends","","SharedRest|shared-rest|garden|r2"),("friends","","Pleasant|ball-game|garden|r2"),("friends","","Pleasant|music|garden|r2"),("friends","","Pleasant|food-red|garden|r2"),
        ("walk","player",""),("outing","coastal-cove",""),("outing","mushroom-forest",""),("outing","block-canyon",""),("outing","stump-valley","")};

    // ---- Version 3: one subject without a place, as in SA2 and SADX; it comes out in steps. ----
    private static TamagochiDrawingRecord Portrait(string theme,int level,int seed,string subject="",string tint="",string memory=""){var x=Story(theme,level,seed,subject,tint,memory);x.Version=3;return x;}
    // Version 4 keeps every one of these rules.
    private static void PortraitChecks(Action<bool,string> report,int version)
    {
        void check(bool ok,string text)=>report(ok,text.Replace("version 3","version "+version));
        TamagochiDrawingRecord Portrait(string theme,int level,int seed,string subject="",string tint="",string memory=""){var x=Story(theme,level,seed,subject,tint,memory);x.Version=version;return x;}
        int[] seeds={11,47,133};
        var all=Enumerable.Range(1,5).ToDictionary(l=>l,l=>Stories.SelectMany(t=>seeds.Select(s=>(Name:t.Theme+"/"+t.Subject+"/"+t.Memory+"/"+s,t.Theme,C:TamagochiDrawingComposer.Compose(Portrait(t.Theme,l,s,t.Subject,"dd605b",t.Memory))))).ToArray());
        var every=all.Values.SelectMany(v=>v).ToArray();
        check(every.All(x=>x.C.Parts.All(p=>!TamagochiDrawingComposer.SceneParts.Contains(p.Name)) && x.C.Strokes.All(s=>!TamagochiDrawingComposer.SceneParts.Contains(s.Part.Replace(" colour","")))),"version 3: no ground line, hill, path, sky or grass in any picture");
        // Whatever it is called: no level line runs across the picture.
        check(every.All(x=>x.C.Strokes.All(s=>s.Fill || s.Part.StartsWith("scribble") || s.Points.Max(p=>p.X)-s.Points.Min(p=>p.X)<.75f || s.Points.Max(p=>p.Y)-s.Points.Min(p=>p.Y)>.09f)),"version 3: no long level line across the page");
        var boxes=every.Select(x=>{var p=x.C.Strokes.SelectMany(s=>s.Points).ToArray();return (W:p.Max(q=>q.X)-p.Min(q=>q.X),H:p.Max(q=>q.Y)-p.Min(q=>q.Y),X:(p.Max(q=>q.X)+p.Min(q=>q.X))/2,Y:(p.Max(q=>q.Y)+p.Min(q=>q.Y))/2);}).ToArray();
        check(boxes.All(b=>Math.Max(b.W,b.H)>=.72f && Math.Abs(b.X-.5f)<.06f && Math.Abs(b.Y-.5f)<.06f),$"version 3: the subject fills the page and sits in its middle (smallest {boxes.Min(b=>Math.Max(b.W,b.H)):0.00})");
        Console.WriteLine("DRAWING_PORTRAITS "+string.Join("; ",all.Select(k=>$"L{k.Key}: {k.Value.Average(x=>x.C.Strokes.Count):0} strokes, {k.Value.Average(x=>x.C.Colors):0.0} colours, {k.Value.Average(x=>x.C.Seconds):0.0} s")));
        // (Version 4 has no small scratches that would count as lines: there the things drawn are counted.)
        double Much(int l)=>all[l].Average(x=>version>=4 ? x.C.Parts.Count : x.C.Strokes.Count);
        check(Enumerable.Range(2,4).All(l=>Much(l)>Much(l-1)*(version>=4 ? 1.10 : 1.15)),"version 3: every level has more in it than the one before ("+string.Join(", ",Enumerable.Range(1,5).Select(l=>Much(l).ToString("0.0")))+")");
        if(version>=4)
        {
            // One piece of chalk: every line and all colouring of every picture have one width; only eyes are finer.
            check(every.All(x=>x.C.Strokes.All(s=>s.IsEye || s.Part.EndsWith(" cheek") || s.Width==TamagochiDrawingComposer.OneChalk)),"version 4: everything is drawn with one piece of chalk");
            check(every.All(x=>!x.C.Strokes.Any(s=>s.Part.EndsWith(" flick"))),"version 4: no lines finer or shorter than the chalk");
            // A hand, not a machine: a ball is never a true circle, its line never quite meets its beginning, and no two are alike.
            var balls=Enumerable.Range(1,12).Select(seed=>{var c=TamagochiDrawingComposer.Compose(Portrait("toy",5,seed*17,"beach-ball"));var line=c.Strokes.First(s=>s.Part=="ball" && !s.Fill).Points;var o=(X:line.Average(p=>p.X),Y:line.Average(p=>p.Y));
                var radii=line.Select(p=>MathF.Sqrt((p.X-o.X)*(p.X-o.X)*TamagochiDrawingComposer.Aspect*TamagochiDrawingComposer.Aspect+(p.Y-o.Y)*(p.Y-o.Y))).ToArray();return (Off:(radii.Max()-radii.Min())/radii.Average(),First:radii[0]);}).ToArray();
            check(balls.All(b=>b.Off is >.05f and <.45f) && balls.Select(b=>MathF.Round(b.Off,4)).Distinct().Count()>=10,$"version 4: no ball is a true circle and no two are alike (off by {balls.Min(b=>b.Off)*100:0}–{balls.Max(b=>b.Off)*100:0} %)");
        }
        var levels=Enumerable.Range(1,5).Select(l=>DrawingCanvas.Render(TamagochiDrawingComposer.Compose(Portrait("tamagochi",l,7,"","dd605b")))).ToArray();
        bool distinct=true;for(int i=0;i<5;i++)for(int j=i+1;j<5;j++)distinct&=Diff(levels[i],levels[j])>.04f;
        Console.WriteLine("DRAWING_PORTRAIT_LEVEL_DIFF "+string.Join(" ",Enumerable.Range(0,4).Select(i=>Diff(levels[i],levels[i+1]).ToString("0.000"))));
        check(distinct,"version 3: the five levels of one subject are clearly different");
        check(Diff(DrawingCanvas.Render(TamagochiDrawingComposer.Compose(Portrait("tamagochi",5,3))),DrawingCanvas.Render(TamagochiDrawingComposer.Compose(Portrait("tamagochi",5,3))))==0 && Diff(DrawingCanvas.Render(TamagochiDrawingComposer.Compose(Portrait("tamagochi",5,3))),DrawingCanvas.Render(TamagochiDrawingComposer.Compose(Portrait("tamagochi",5,4))))>.02f,"version 3: the same record is always the same picture, another seed is another one");
        // The hand acts a part of the lines at a calm pace; it is busy to the end and never leaves the page.
        check(every.All(x=>x.C.Hand is {} h && h.Strokes.Count>0 && h.Strokes.Any(s=>!s.Fill) && h.Strokes.Zip(h.Strokes.Skip(1)).All(p=>p.Second.Start>=p.First.Start+p.First.Seconds) && h.Strokes[^1].Start+h.Strokes[^1].Seconds<=x.C.Seconds+.01f && h.Strokes[^1].Start+h.Strokes[^1].Seconds>=x.C.Seconds*.8f),"version 3: the hand draws some of the lines, then colours until the picture is done");
        check(every.All(x=>x.C.Hand!.Strokes.All(s=>s.Seconds>0 && s.Length/s.Seconds<.75f)),$"version 3: the hand is never hurried (fastest {every.Max(x=>x.C.Hand!.Strokes.Max(s=>s.Length/s.Seconds)):0.00} pages/s)");
        check(every.All(x=>{var d=TamagochiDrawingComposer.Duration(x.C.Record.Level,3);return x.C.Seconds>=d.Min-.01f && x.C.Seconds<=d.Max+.01f;}),"version 3: the drawing time stays within the level's limits");
        // The picture comes out in steps: faint, then stronger every few seconds, never weaker, whole at the end.
        foreach(float seconds in new[]{8f,15f,24f,34f})
        {
            int steps=TamagochiDrawingComposer.RevealSteps(seconds);float every2=seconds/steps,last=0;bool rising=true;var held=new HashSet<float>();
            for(float t=0;t<=seconds+.01f;t+=.05f){float v=TamagochiDrawingComposer.RevealAt(t,seconds);rising&=v>=last-1e-5f;if(v==last)held.Add(v);last=v;}
            check(rising && steps>=3 && every2 is >=2 and <=4 && held.Count>=steps-1 && TamagochiDrawingComposer.RevealAt(every2*1.8f,seconds)==TamagochiDrawingComposer.RevealFirst && TamagochiDrawingComposer.RevealAt(seconds+1,seconds)==1,$"version 3: over {seconds:0} s the picture grows brighter in {steps} steps, one every {every2:0.0} s");
        }
        check(Stories.All(t=>Enumerable.Range(1,5).All(l=>TamagochiDrawingComposer.Story(Portrait(t.Theme,l,1,t.Subject,"",t.Memory)).Length>5)),"version 3: every drawing can say what it shows");
    }

    // Comparison sheets for the report: one theme at levels 1–5, and different themes at level 5.
    private static void Demo(string dir)
    {
        Directory.CreateDirectory(dir);
        foreach(var (theme,subject) in new[]{("tamagochi",""),("flower",""),("tree",""),("fruit",FruitKinds.Heart)})
            File.WriteAllBytes(Path.Combine(dir,$"levels-{theme}.png"),DrawingCanvas.Sheet(Enumerable.Range(1,5).Select(l=>DrawingCanvas.Render(TamagochiDrawingComposer.Compose(Rec(theme,l,21,subject,"668ce2")),288,216)).ToArray(),5));
        var themes=new (string,string)[]{("flower",""),("tree",""),("fruit",FruitKinds.Blue),("pond",""),("garden",""),("toy","toy-car"),("tamagochi",""),("player",""),
            ("animal","songbird"),("imagination","rainbow"),("friends",""),("walk",""),("outing","coastal-cove"),("toy","beach-ball"),("animal","rabbit"),("imagination","moon")};
        File.WriteAllBytes(Path.Combine(dir,"themes-level-5.png"),DrawingCanvas.Sheet(themes.Select((t,i)=>DrawingCanvas.Render(TamagochiDrawingComposer.Compose(Rec(t.Item1,5,30+i,t.Item2,"dd605b")),288,216)).ToArray(),4));
        for(int l=1;l<=5;l++)
            File.WriteAllBytes(Path.Combine(dir,$"portraits-level-{l}.png"),DrawingCanvas.Sheet(Stories.Select((t,i)=>DrawingCanvas.Render(TamagochiDrawingComposer.Compose(Portrait(t.Theme,l,40+i,t.Subject,"dd605b",t.Memory)),256,192)).ToArray(),7));
        File.WriteAllBytes(Path.Combine(dir,"portraits-levels.png"),DrawingCanvas.Sheet(new[]{("tamagochi",""),("flower",""),("pond",""),("toy","toy-car")}.SelectMany(t=>Enumerable.Range(1,5).Select(l=>DrawingCanvas.Render(TamagochiDrawingComposer.Compose(Portrait(t.Item1,l,21,t.Item2,"dd605b")),256,192))).ToArray(),5));
        for(int l=1;l<=5;l++)
            File.WriteAllBytes(Path.Combine(dir,$"stories-level-{l}.png"),DrawingCanvas.Sheet(Stories.Select((t,i)=>DrawingCanvas.Render(TamagochiDrawingComposer.Compose(Story(t.Theme,l,40+i,t.Subject,"dd605b",t.Memory)),288,216)).ToArray(),7));
        foreach(var (theme,subject) in new[]{("toy","beach-ball"),("pond",""),("tamagochi",""),("tree","")})
            File.WriteAllBytes(Path.Combine(dir,$"stories-levels-{theme}.png"),DrawingCanvas.Sheet(Enumerable.Range(1,5).Select(l=>DrawingCanvas.Render(TamagochiDrawingComposer.Compose(Story(theme,l,21,subject,"dd605b")),384,288)).ToArray(),5));
        File.WriteAllBytes(Path.Combine(dir,"same-theme-level-4.png"),DrawingCanvas.Sheet(Enumerable.Range(0,4).Select(i=>DrawingCanvas.Render(TamagochiDrawingComposer.Compose(Rec("garden",4,100+i)),288,216)).ToArray(),4));
    }
}
