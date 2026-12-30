using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Godot;

namespace Mori;

// G.4: singing in the running game, on a copied profile (MORI_SINGING_INPUT, an old save without
// singing): the old save reads level 0 and nobody sings; a song in the garden as one whole action
// (prepare, sing, finish) with the voice, the mouth in time with it and a seated pose for a crawler;
// the listeners' reactions (once per song, never forced); a pick-up, critical fatigue, a zone change
// and the editor's level 0 end it with no voice left behind; an illness and its symptoms never mix
// with a song; free garden time (singing happens, never dominates, at most two singers); the singing
// lesson at the academy (the desk handover, the teacher's demonstrations, one pupil at a time, the
// skill unchanged in class, +1 level exactly once, the cap at 5); screenshots.
public partial class GardenGame
{
    private bool singingCheckStarted;
    private async void RunSingingChecks()
    {
        if(singingCheckStarted)return;singingCheckStarted=true;
        try
        {
            SetPhysicsProcess(false);string input=OS.GetEnvironment("MORI_SINGING_INPUT");
            if(!File.Exists(input))throw new Exception("Explicit copied profile required (MORI_SINGING_INPUT)");
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);int checks=0;
            var log=new List<string>();var report=new Dictionary<string,object>();
            void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;log.Add(message);GD.Print("SINGING_CHECK: "+message);}
            var raw=JsonNode.Parse(File.ReadAllText(input))!.AsObject();
            pet=SaveStore.Load(input,out _);mainActivity=null;carrying=sleeping=false;petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
            friend.Visible=true;friend.Position=new(2,0,3);friendArt.QueueFree();friendArt=BuildLifeArt();
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var residents=pet.GardenEggs.Where(e=>e.Hatched && e.Tamagochi is {CanAct:true}).OrderBy(e=>e.Id,StringComparer.Ordinal).ToArray();
            if(residents.Length<2 || !pet.CanAct)throw new Exception("The copied profile needs Mori and two hatched residents");
            var a=residents[0];var b=residents[1];
            void Fresh(){foreach(var s in residents.Select(r=>r.Tamagochi!).Append(pet)){s.Energy=90;s.Fullness=90;s.Joy=70;s.Fun=60;}}
            Fresh();
            async System.Threading.Tasks.Task Shot(string name)
            {
                if(DisplayServer.GetName()=="headless")return;
                for(int i=0;i<3;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,name+".png"));
            }
            void View(Vector3 eye,Vector3 target){cameraRig.Follow(player.Position,0,true);camera.GlobalPosition=eye;camera.LookAt(target);}
            GardenEgg Node(GardenEggState record)=>GardenResidents.Single(e=>e.Data.Id==record.Id);
            // One frame of the garden as _PhysicsProcess runs it (as the health check does).
            void GardenFrame(float dt)
            {
                foreach(var toy in GardenToys)toy.Advance(dt);
                if(zone==GardenZone.Garden && musicGroup.Active)
                    musicGroup.Advance(dt,pet,BallParticipants(),Array.Empty<TamagochiIntroductions.Candidate>(),GardenToys,PauseForSocial,allowStart:false);
                if(zone==GardenZone.Garden && (ballGame.Active || GardenToys.Any(t=>t.IsBeachBall && t.PlayActor!=null)))
                    ballGame.Advance(dt,pet,BallParticipants(),BallInviteCandidates(),GardenToys,PauseForSocial,socialReactions.Policy);
                UpdateEggs(dt);StepMainTamagochi(dt);AdvanceAcademyFrame(dt);
            }
            void Frames(float seconds,float dt=.05f){for(float t=0;t<seconds-1e-4f;t+=dt)GardenFrame(dt);}
            void AcademyFrames(float seconds,float dt=.05f){for(float t=0;t<seconds-1e-4f;t+=dt){UpdateEggs(dt);StepMainTamagochi(dt);AdvanceAcademyFrame(dt);}}
            TamagochiSinging SingOf(GardenEggState r)=>Node(r).Layer.Autonomy.Leisure.Singing;
            TamagochiSongListener EarOf(TamagochiInteractionLayer layer)=>layer==MainLayer ? moriAutonomy.SongListener : layer.Autonomy.SongListener;
            bool NoVoiceLeft()=>GardenTamagochi().All(l=>!ImportedTamagochi.VoiceBusyWithSong(l.Art)) && TamagochiSongStage.Active.Count==0;
            void SetLevel(PetState s,int level)=>s.Skills[TamagochiLessonCatalog.Singing]=level;
            // A song is started in a free moment, as the leisure branch would (an eating or playing Tamagochi
            // finishes first: the action slot refuses until then).
            bool Begin(TamagochiSinging sing,Func<CharacterBody3D> body,Func<Node3D> art,PetState state)
            {
                for(float t=0;t<45;t+=.1f)
                {
                    // A greeting or a shared game in progress finishes first (it owns the body).
                    var walker=body()==friend ? MainLayer : GardenResidents.First(e=>e==body()).Layer;
                    // ... and a Tamagochi still thinking over its next action finishes the thought first.
                    // A long ball game is ended by the player (as the class desk does on enrolment).
                    if(GardenSocialUses(body()) && t>=8){AdapterFor(body()).CancelAction("Singing check");CancelSharedFor(body(),"Singing check");}
                    // A long rock route: the player lifts the Tamagochi down to the meadow.
                    if(walker.Motion.OnCliffRoute && t>=8)
                    {walker.Autonomy.Perch.Cancel();walker.Motion.StopCliffRoute();body().Position=body()==friend ? new(1,0,4) : new(-2,0,4);body().ResetPhysicsInterpolation();}
                    if(GardenSocialUses(body()) || walker.Motion.OnCliffRoute || state.Deliberation is {State:"Thinking"} || walker.Held || ImportedTamagochi.Pausing(art())){GardenFrame(.1f);continue;}
                    if(sing.TryBegin(body(),art(),state,null,walker.Motion,"garden"))return true;
                    // The player calls the Tamagochi away from what it does (as the class desk does on enrolment).
                    if(sing.LastAdmission=="Action slot unavailable" && t>=2)
                    {
                        var who=body();var autonomy=who==friend ? moriAutonomy : GardenResidents.First(e=>e==who).Layer.Autonomy;
                        autonomy.Interests.Cancel(who,art());AdapterFor(who).CancelAction("Singing check: a free moment");
                    }
                    GardenFrame(.1f);
                }
                var current=IndividualActionFor(body())?.Lifecycle.Current;
                GD.Print($"SINGING_CHECK_INFO refused: {sing.LastAdmission}; current {current?.Type} by {current?.Owner} ({current?.Phase}, {current?.ExecutionPhase})");
                return false;
            }

            // ---- 1. Old save: singing reads as 0 and nobody sings ----
            Check(raw["Skills"]?.AsObject().ContainsKey(TamagochiLessonCatalog.Singing)!=true && residents.All(r=>raw["GardenEggs"]!.AsArray().First(e=>e!["Id"]!.GetValue<string>()==r.Id)!["Tamagochi"]?["Skills"]?.AsObject().ContainsKey(TamagochiLessonCatalog.Singing)!=true),
                "the copied profile is an old save without a singing skill");
            Check(residents.Select(r=>r.Tamagochi!).Append(pet).All(s=>TamagochiAcademy.Level(s,TamagochiLessonCatalog.Singing)==0),"an old save reads singing level 0 for every Tamagochi");
            Frames(60,.1f);
            Check(residents.All(r=>SingOf(r).Started==0) && moriAutonomy.Leisure.Singing.Started==0 && NoVoiceLeft(),"without the skill nobody sings in 60 s of garden time");
            Fresh();

            // ---- 2. One song in the garden: one whole action, voice, mouth in time, pose, listeners ----
            var nodeA=Node(a);var A=a.Tamagochi!;var singA=SingOf(a);
            SetLevel(A,3);
            nodeA.Position=new(-2,0,4);nodeA.ResetPhysicsInterpolation();
            // Two listeners within hearing (7.5 m), a little apart from the singer.
            var nodeB=Node(b);
            var earM=EarOf(MainLayer);var earB=EarOf(nodeB.Layer);
            int heardM=0,heardB=0;
            var phases=new List<string>();float singTime=0,mouthMax=0;var mouth=new List<(float Game,float Expected)>();
            bool performing=false,played=false,twoActions=false;int songAttempts=0;
            SongAudio expected=null!;
            bool shotDone=false;
            // A greeting or another higher-priority shared action may take the Tamagochi over before it sings
            // (a correct interruption); then it is tried again a little later.
            while(songAttempts<4 && singA.Completed==0)
            {
                songAttempts++;
                nodeA.Position=new(-2,0,4);nodeA.ResetPhysicsInterpolation();
                friend.Position=nodeA.Position+new Vector3(3.0f,0,1.2f);friend.ResetPhysicsInterpolation();
                nodeB.Position=nodeA.Position+new Vector3(-3.2f,0,1.6f);nodeB.ResetPhysicsInterpolation();
                Frames(songAttempts==1 ? 1 : 8,.05f);
                heardM=earM.Listened+earM.Glanced+earM.Ignored;heardB=earB.Listened+earB.Glanced+earB.Ignored;
                Check(Begin(singA,()=>Node(a),()=>Node(a).Layer.Art,A),"a Tamagochi that knows how to sing starts a song");
                phases.Clear();phases.Add(singA.Phase);singTime=mouthMax=0;mouth.Clear();performing=played=twoActions=false;
                expected=TamagochiSongbook.Render(singA.Current!,SongVoice.For(a.Id,A.Personality));
                for(float t=0;singA.Active && t<60;t+=.05f)
                {
                    GardenFrame(.05f);
                    if(phases[^1]!=singA.Phase)phases.Add(singA.Phase);
                    if(singA.Phase=="Sing")
                    {
                        singTime+=.05f;
                        played|=ImportedTamagochi.SongPlaying(nodeA.Layer.Art,singA);
                        performing|=TamagochiCreativeSkills.Performing(a.Id,TamagochiCreativeSkills.Singing);
                        float open=ImportedTamagochi.MouthOpening(nodeA.Layer.Art);mouthMax=Math.Max(mouthMax,open);
                        mouth.Add((open,expected.MouthAt(singA.Elapsed)));
                        if(!shotDone && singA.Elapsed>1.2f){shotDone=true;Notify("",0);// The singer turns to the camera for the picture (its body's +Z is its face, as for a listener).
                            var eye=nodeA.Position+new Vector3(1.0f,.55f,1.2f);var d=eye-nodeA.Position;
                            GardenFrame(.05f);nodeA.Rotation=new(0,Mathf.Atan2(d.X,d.Z),0);
                            GD.Print($"SINGING_CHECK_INFO garden shot: art rotation {nodeA.Layer.Art.Rotation}, mouth {ImportedTamagochi.MouthOpening(nodeA.Layer.Art):0.00}");
                            View(eye,nodeA.Position+Vector3.Up*.3f);await Shot("singing-01-garden");
                            if(nodeA.Layer.Art.FindChild("SingingMouth",true,false) is MeshInstance3D mouthMesh)
                            {
                                var box=mouthMesh.GlobalTransform*mouthMesh.GetAabb();
                                GD.Print($"SINGING_CHECK_INFO mouth: size {box.Size}, centre {box.GetCenter()}, visible {mouthMesh.IsVisibleInTree()}, body {nodeA.Position}");
                                var close=box.GetCenter()+(eye-nodeA.Position).Normalized()*.55f;
                                View(close,box.GetCenter());await Shot("singing-01b-face");
                            }}
                    }
                    if(Node(a).Layer.Autonomy.Leisure.Observation.Active)twoActions=true;
                }
                if(phases[^1]!=singA.Phase)phases.Add(singA.Phase);
                GD.Print($"SINGING_CHECK_INFO attempt {songAttempts}: {string.Join(">",phases)} ({singA.LastReason})");
                if(singA.Completed==0)Check(singA.LastReason=="Shared activity took over","a song stops only for a higher-priority action here");
            }
            float Correlation(IReadOnlyList<(float X,float Y)> v)
            {
                if(v.Count<2)return 0;
                float mx=v.Average(p=>p.X),my=v.Average(p=>p.Y);
                float sxy=v.Sum(p=>(p.X-mx)*(p.Y-my)),sx=MathF.Sqrt(v.Sum(p=>(p.X-mx)*(p.X-mx))),sy=MathF.Sqrt(v.Sum(p=>(p.Y-my)*(p.Y-my)));
                return sx*sy<1e-6f ? 0 : sxy/(sx*sy);
            }
            GD.Print($"SINGING_CHECK_INFO garden song phases {string.Join(">",phases)} reason {singA.LastReason} sung {singTime:0.0}s");
            float sync=Correlation(mouth);
            report["gardenSong"]=new{attempts=songAttempts,phases,singSeconds=Math.Round(singTime,2),performanceSeconds=Math.Round(expected.Seconds,2),mouthMax,sync,singA.Completed,singA.Sitting};
            Check(string.Join(">",phases)=="Prepare>Sing>Inactive" || string.Join(">",phases)=="Prepare>Sing>Finish>Inactive","the song runs as one action: prepare, sing, finish (no re-thinking per note)");
            Check(singA.Completed==1 && singA.Cancelled==songAttempts-1 && Math.Abs(singTime-expected.Seconds)<.6f,$"the whole performance is sung once ({singTime:0.0} s of {expected.Seconds:0.0} s)");
            Check(played && performing,"the voice plays through the Tamagochi's own spatial voice and the editor sees it performing");
            Check(mouthMax>.3f && sync>.75f,$"the mouth moves in time with the voice (correlation {sync:0.00})");
            Check(!twoActions && NoVoiceLeft() && ImportedTamagochi.MouthOpening(nodeA.Layer.Art)<.05f && !TamagochiCreativeSkills.Performing(a.Id,TamagochiCreativeSkills.Singing),
                "after the song: no voice, no singer on the stage, the mouth closed, nothing else ran alongside");
            int decidedM=earM.Listened+earM.Glanced+earM.Ignored-heardM,decidedB=earB.Listened+earB.Glanced+earB.Ignored-heardB;
            report["listeners"]=new{mori=earM.LastChoice,decidedM,b=earB.LastChoice,decidedB};
            // A Tamagochi busy in a greeting or a shared game does not run its own frame and may not react at all.
            Check(decidedM<=1 && decidedB<=1 && decidedM+decidedB>=1,$"Tamagochi nearby react at most once per song, each by itself (Mori: {earM.LastChoice}, {b.Tamagochi!.Name}: {earB.LastChoice})");
            Check(singA.Sitting==ImportedTamagochi.CrawlsByNature(nodeA.Layer.Art),"a Tamagochi that cannot stand yet sings sitting (and a walker stands)");

            // Different Tamagochi take a song differently (the same decision rule, their own character and mood).
            var choices=new Dictionary<string,int>();
            var stageSinger=new TamagochiSongStage.Singer(nodeA,nodeA.Layer.Art,a.Id,1,3);
            for(int i=0;i<60;i++)
            {
                var listener=new PetState{Name="L"+i,Personality=new TamagochiPersonality{Curious=(i*37)%200-100,Kindness=(i*53)%200-100,Solitude=(i*71)%200-100}};
                string c=TamagochiSongListener.Choose(listener,"listener-"+i,stageSinger with{Song=i},true,true);
                choices[c]=choices.GetValueOrDefault(c)+1;
            }
            report["listenerChoices"]=choices;
            Check(choices.Count==3 && choices.Values.All(n=>n>=5),$"listeners differ: listen {choices.GetValueOrDefault("listen")}, glance {choices.GetValueOrDefault("glance")}, ignore {choices.GetValueOrDefault("ignore")}");
            var busy=Enumerable.Range(0,40).Select(i=>TamagochiSongListener.Choose(new PetState{Name="B",Personality=new TamagochiPersonality{Curious=100}},"busy-"+i,stageSinger with{Song=i},false,true)).ToArray();
            Check(busy.All(c=>c!="listen"),"a busy Tamagochi never stops its action to listen (it may glance)");

            // ---- 3. Interruptions: pick-up, critical fatigue, zone change, the editor's level 0 ----
            void SingUntil(TamagochiSinging sing,string phase){for(float t=0;sing.Active && sing.Phase!=phase && t<5;t+=.05f)GardenFrame(.05f);Frames(.6f);}
            // Started and audibly singing (a greeting may take a Tamagochi over before the first note: retried).
            bool Singing(TamagochiSinging sing,Func<CharacterBody3D> body,Func<Node3D> art,Func<PetState> state)
            {
                for(int i=0;i<5;i++)
                {
                    // A Tamagochi off swimming in the pond is brought back to dry ground for the test.
                    var who=body();var moving=who==friend ? MainLayer.Motion : GardenResidents.First(e=>e==who).Layer.Motion;
                    if(moving.IsSwimmingAt(who) || who.Position.Y>.15f){who.Position=who==friend ? new(1,0,4) : new(-2,0,4);who.ResetPhysicsInterpolation();Frames(.5f);}
                    if(!Begin(sing,body,art,state()))return false;
                    SingUntil(sing,"Sing");
                    if(sing.Active && sing.Phase=="Sing")return true;
                    var egg=GardenResidents.FirstOrDefault(e=>e==who);
                    var auto=who==friend ? moriAutonomy : egg?.Layer.Autonomy;
                    GD.Print($"SINGING_CHECK_INFO retry after: {sing.LastReason}; phase {sing.Phase}; same branch {ReferenceEquals(auto?.Leisure.Singing,sing)}; leisure active {auto?.Leisure.Active}; "+
                        $"social {GardenSocialUses(who)}; asleep {state().RestCycle.IsSleeping()}; held {state().Carry.Held}; machine {(egg?.Layer.InMachine)}; activity {state().GardenActivity?.SelectedActivity}; "+
                        $"interests {auto?.Interests.Busy}; perch {auto?.Perch.Active}; rest {auto?.Rest.Requested}; nap {auto?.IslandNap.IsVisiting}; swim {auto?.SwimOuting.Active}; called {auto?.Called}; "+
                        $"symptom {auto?.Symptom.Active}; listening {auto?.SongListener.Listening}; pause {ImportedTamagochi.StepActionPause(art(),0)}; recovering {state().Carry.Recovering}; airborne {(egg?.Layer.Motion.Airborne)}");
                    Frames(6,.1f);Fresh();
                }
                return false;
            }
            Fresh();
            Check(Singing(singA,()=>Node(a),()=>Node(a).Layer.Art,()=>A),"a second song starts");
            int cancelledBefore=singA.Cancelled;
            heldEgg=nodeA;nodeA.Layer.PickUp();pickingItem=false;pickupTime=PickupDuration;
            GardenFrame(.05f);
            Check(!singA.Active && singA.Cancelled==cancelledBefore+1 && singA.Completed==1 && TamagochiSongStage.Active.Count==0,$"a pick-up ends the song at once ({singA.LastReason})");
            Frames(.4f);
            Check(NoVoiceLeft() && ImportedTamagochi.MouthOpening(nodeA.Layer.Art)<.05f,"the voice fades out (no hard cut, nothing left playing)");
            heldEgg=null;nodeA.Layer.LeaveHands("check");nodeA.Layer.SetDownHere();Frames(1.5f);

            // Critical fatigue.
            Fresh();var mori=moriAutonomy.Leisure.Singing;SetLevel(pet,2);
            Check(Singing(mori,()=>friend,()=>friendArt,()=>pet),"Mori starts a song");
            pet.Energy=12;GardenFrame(.05f);
            Check(!mori.Active && mori.LastReason=="Urgent physical state",$"critical fatigue ends the song ({mori.LastReason})");
            Frames(.4f);Check(NoVoiceLeft(),"no voice left after the fatigue stop");

            // The editor sets level 0 during a song (through the real editor bridge).
            Fresh();
            editor=new TamagochiEditorBridge(directory);
            void Poll(){editorClock=1;PollTamagochiEditor(0);}
            JsonNode Snapshot()=>JsonNode.Parse(File.ReadAllText(Path.Combine(directory,"tamagochi-editor-state.json")))!;
            JsonNode Row(string id)=>Snapshot()["tamagochi"]!.AsArray().First(x=>x!["id"]!.GetValue<string>()==id)!;
            JsonNode SingingRow(string id)=>Row(id)["lessons"]!["skills"]!.AsArray().First(x=>x!["id"]!.GetValue<string>()==TamagochiLessonCatalog.Singing)!;
            int sent=0;
            void Send(string target,JsonObject skills)
            {var request=new JsonObject{["session"]=Snapshot()["session"]!.DeepClone(),["id"]="singing-check-"+(++sent),["target"]=target,["skills"]=skills};
             File.WriteAllText(Path.Combine(directory,"tamagochi-editor-request.json"),request.ToJsonString());Poll();
             A=TamagochiAcademy.Resolve(pet,a.Id)!;} // an applied edit may give the Tamagochi its updated record
            Poll();
            Check(SingingRow(a.Id)["implemented"]!.GetValue<bool>() && SingingRow(a.Id)["level"]!.GetValue<int>()==3 && SingingRow(a.Id)["maxLevel"]!.GetValue<int>()==5,
                "the editor publishes Singing as an editable skill with the current level and the maximum 5");
            Check(Singing(singA,()=>Node(a),()=>Node(a).Layer.Art,()=>A),"another song starts");Poll();
            Check(SingingRow(a.Id)["creative"]!["performing"]!.GetValue<bool>(),"the editor sees the song in progress");
            Send(a.Id,new JsonObject{[TamagochiLessonCatalog.Singing]=0});
            Check(Snapshot()["status"]!.GetValue<string>()=="Applied" && TamagochiAcademy.Level(A,TamagochiLessonCatalog.Singing)==0,"the editor sets singing to 0");
            GardenFrame(.05f);
            Check(!singA.Active && singA.LastReason=="Singing level set to 0","level 0 from the editor ends the song in progress");
            Send(a.Id,new JsonObject{[TamagochiLessonCatalog.Singing]=6});
            Check(TamagochiAcademy.Level(A,TamagochiLessonCatalog.Singing)==0 && Snapshot()["status"]!.GetValue<string>().Contains("between 0 and 5"),"the editor refuses a level above 5");
            Send(a.Id,new JsonObject{[TamagochiLessonCatalog.Singing]=5});
            Frames(.4f);Fresh();
            Check(Singing(singA,()=>Node(a),()=>Node(a).Layer.Art,()=>A) && singA.Level==5,"the next performance uses the level set in the editor (5)");

            // A zone change ends the song; nothing keeps playing on the plaza.
            SwitchZone(GardenZone.Lobby);
            Check(!singA.Active && TamagochiSongStage.Active.Count==0,"leaving the garden ends the song");
            SwitchZone(GardenZone.Garden);Frames(1);
            Check(NoVoiceLeft(),"back in the garden no old song is playing");
            // The garden rebuilt its residents' bodies: the song branch is the new body's own.
            singA=SingOf(a);nodeA=Node(a);
            Check(!singA.Active && singA.Started==0,"a rebuilt body starts with no song in progress");

            // ---- 4. Illness: never a symptom during a song; a sore throat takes the voice away ----
            Fresh();nodeA=Node(a);
            TamagochiHealth.Infect(A,TamagochiIllnessCatalog.All.First(k=>k.Gesture==TamagochiSymptomGesture.Scratch).Id,3000);
            A.Health!.NextSymptomAt=A.Health.ActiveSeconds;
            Check(Begin(singA,()=>Node(a),()=>Node(a).Layer.Art,A),"a Tamagochi with an itchy rash may still sing");
            int overlap=0;bool symptomLater=false;
            for(float t=0;t<150;t+=.05f)
            {
                GardenFrame(.05f);
                if(singA.Active && (A.Health.ShowingSymptom!=null || nodeA.Layer.Autonomy.Symptom.Active))
                {if(overlap++==0)GD.Print($"SINGING_CHECK_INFO overlap at {t:0.00}s: phase {singA.Phase}, showing {A.Health.ShowingSymptom}, player {nodeA.Layer.Autonomy.Symptom.Active}, same node {ReferenceEquals(nodeA,Node(a))}");}
                if(!singA.Active && nodeA.Layer.Autonomy.Symptom.Active){symptomLater=true;break;}
            }
            Check(overlap==0,"a symptom never plays during a song (one action system)");
            Check(symptomLater,"the due symptom comes after the song (when the body is free again)");
            TamagochiHealth.Cure(A);Frames(1); // the cure ends a gesture in progress on the next frame
            var cough=TamagochiIllnessCatalog.All.First(k=>k.Gesture==TamagochiSymptomGesture.Cough);TamagochiHealth.Infect(A,cough.Id,3000);
            // The same policy the leisure moment asks (outside its re-use period).
            var desire=TamagochiCreativePolicy.Evaluate(A,a.Id,TamagochiCreativeSkills.Singing,new CreativeContext(1000,0,0,true,false));
            Check(!desire.Wants && desire.Reason.Contains("Unwell"),$"a cough takes the wish to sing away ({desire.Reason})");
            TamagochiHealth.Cure(A);

            // ---- 5. Free garden time: singing happens, never dominates, at most two at once ----
            Fresh();SetLevel(pet,4);SetLevel(A,5);SetLevel(b.Tamagochi!,1);
            foreach(var r in residents.Skip(2))SetLevel(r.Tamagochi!,3);
            var singers=new List<(string Id,TamagochiSinging Sing)>{("main",moriAutonomy.Leisure.Singing)};
            singers.AddRange(residents.Select(r=>(r.Id,SingOf(r))));
            var startedBefore=singers.ToDictionary(s=>s.Id,s=>s.Sing.Started);
            var singingSeconds=singers.ToDictionary(s=>s.Id,_=>0f);int maxTogether=0;
            const float freeSeconds=900;
            for(float t=0;t<freeSeconds;t+=.1f)
            {
                GardenFrame(.1f);
                foreach(var (id,sing) in singers)if(sing.Active)singingSeconds[id]+=.1f;
                maxTogether=Math.Max(maxTogether,TamagochiSongStage.Active.Count);
                if((int)(t*10)%600==0)foreach(var s in residents.Select(r=>r.Tamagochi!).Append(pet)){s.Fullness=Math.Max(s.Fullness,70);s.Energy=Math.Max(s.Energy,70);}
            }
            var songs=singers.ToDictionary(s=>s.Id,s=>s.Sing.Started-startedBefore[s.Id]);
            report["freeTime"]=new{seconds=freeSeconds,songs,singingSeconds=singingSeconds.ToDictionary(p=>p.Key,p=>Math.Round(p.Value,1)),maxTogether,
                admissions=singers.ToDictionary(s=>s.Id,s=>s.Sing.LastAdmission),considered=singers.ToDictionary(s=>s.Id,s=>s.Sing.Considered),
                wished=singers.ToDictionary(s=>s.Id,s=>s.Sing.Wished),probability=singers.ToDictionary(s=>s.Id,s=>Math.Round(s.Sing.LastDesire?.Probability ?? 0,3))};
            GD.Print("SINGING_CHECK_INFO free time "+JsonSerializer.Serialize(report["freeTime"]));
            Check(songs.Values.Sum()>=1,$"in {freeSeconds/60:0} minutes of free garden time Tamagochi sing on their own ({songs.Values.Sum()} songs)");
            Check(singingSeconds.Values.All(s=>s<freeSeconds*.2f),"singing never dominates a Tamagochi's time (under 20 %)");
            Check(maxTogether<=TamagochiSongStage.MaximumSingers,"never more than two Tamagochi sing at once");
            foreach(var (_,sing) in singers)sing.Cancel("check");Frames(.4f);
            Check(NoVoiceLeft(),"no song is left over after free time");

            // ---- 6. The class desk without a Tamagochi and the singing lesson ----
            EmptyHandsOfTamagochi();
            pet.Academy.ActiveSeconds=AcademyConfig.Default.ScheduleSeconds+1; // the schedule teaches singing now
            Check(TamagochiAcademy.Scheduled(pet).Id==TamagochiLessonCatalog.Singing,"singing is on the academy schedule after the flute");
            SetLevel(b.Tamagochi!,1);
            heldEgg=Node(b);heldEgg.Layer.PickUp();pickingItem=false;pickupTime=PickupDuration;
            SwitchZone(GardenZone.Lobby);SwitchZone(GardenZone.Academy);
            var B=TamagochiAcademy.Resolve(pet,b.Id)!;
            player.Position=AcademyArt.ClassDesk+new Vector3(.9f,0,-.6f);
            EmptyHandsOfTamagochi();var keep=heldEgg;
            OpenAcademyDesk();
            TalkToDesk();bool talked=academyMessage.Text.StartsWith(DeskStaffName);
            academyMessage.Text=ScheduleText();bool schedule=academyMessage.Text.Contains("Singing");
            academyMessage.Text=SeatsText();bool seats=academyMessage.Text.Contains("seats");
            Check(talked && schedule && seats && academyLeave.Disabled,"with empty hands the desk talks, tells the schedule and the seats (no enrolment)");
            CloseAcademyDesk();
            heldEgg=CarriedResidentNode(b.Id)!;heldEgg.Layer.PickUp();pickingItem=false;
            AcademyFrames(.3f); // in the player's arms
            OpenAcademyDesk();
            CheckLessonForHeld();Check(academyMessage.Text.Contains("level 2"),"Check Lesson tells which singing level the Tamagochi would learn (2)");
            LeaveTamagochiAtSchool();
            Check(pendingEnrolment!=null && heldEgg?.Data.Id==b.Id,"the first press asks for a confirmation");
            LeaveTamagochiAtSchool();
            Check(deskHandoff!=null && heldTamagochi==null,"Confirm Enrolment hands the Tamagochi to the desk staff");
            academyPanel.Hide();
            AcademyFrames(.6f);
            GD.Print($"SINGING_CHECK_INFO desk handover: phase {deskHandoff?.Phase}, time {deskHandoff?.Time:0.00}, in residents {GardenResidents.Any(e=>e.Layer==deskHandoff?.Layer)}, at {deskHandoff?.Layer.Body.GlobalPosition}, visible {deskHandoff?.Layer.Body.Visible}, drop {AcademyArt.DeskDrop}");
            View(AcademyArt.ClassDesk+new Vector3(-1.35f,1.25f,-1.5f),AcademyArt.ClassDesk+new Vector3(.25f,.8f,-.1f));await Shot("singing-03-desk-handover");
            AcademyFrames(1.2f);
            var enrol=TamagochiAcademy.Enrollment(pet,b.Id);
            Check(enrol is {LessonId:TamagochiLessonCatalog.Singing,Level:2,Status:AcademyStudentStatus.Learning} && deskHandoff==null && GardenResidents.All(e=>e.Data.Id!=b.Id),
                "the Tamagochi is enrolled in singing (booked level 2) and leaves the player's world for its seat");
            CloseAcademyDesk();Notify("",0);
            // Its walk to the seat, then the class.
            for(int i=0;i<480 && pupilArrivals.ContainsKey(b.Id);i++)AcademyFrames(.05f);
            Check(!pupilArrivals.ContainsKey(b.Id),"the pupil reached its seat");
            int levelBefore=TamagochiAcademy.Level(B,TamagochiLessonCatalog.Singing);
            var classPhases=new List<string>();int maxVoices=0;bool attemptVoice=false;
            bool lessonShot=false;int attemptFrames=0;
            for(float t=0;t<70;t+=.05f)
            {
                AcademyFrames(.05f);
                if(classPhases.Count==0 || classPhases[^1]!=SingingClassPhase)classPhases.Add(SingingClassPhase);
                var pupils=world.GetNodeOrNull<Node3D>("AcademyClass/Pupils");
                var arts=new List<Node3D>();
                if(world.GetNodeOrNull<Node3D>("AcademyClass/Teacher/TeacherArt") is {} teacher)arts.Add(teacher);
                if(pupils!=null)arts.AddRange(pupils.GetChildren().OfType<Node3D>().Select(p=>p.GetNodeOrNull<Node3D>("Art")).Where(x=>x!=null)!);
                maxVoices=Math.Max(maxVoices,arts.Count(ImportedTamagochi.VoiceBusyWithSong));
                if(SingingClassPhase=="Attempt" && pupils?.GetNodeOrNull<Node3D>($"Pupil_{b.Id}/Art") is {} pupilArt && ImportedTamagochi.VoiceBusyWithSong(pupilArt))attemptVoice=true;
                attemptFrames=SingingClassPhase=="Attempt" ? attemptFrames+1 : 0;
                if(!lessonShot && attemptFrames==24)
                {
                    lessonShot=true;
                    var seat=pupils!.GetNode<Node3D>($"Pupil_{b.Id}").GlobalPosition;
                    View(seat+new Vector3(-.9f,.75f,1.5f),seat+new Vector3(0,.3f,0));await Shot("singing-02-lesson");
                }
            }
            var (demos,attempts)=SingingClassCounts;
            report["lesson"]=new{classPhases=classPhases.Take(12),demos,attempts,maxVoices,attemptLevel=SingingClassLevel};
            Check(demos>=1 && attempts>=1 && classPhases.Contains("Listen") && classPhases.Contains("React"),$"the teacher demonstrates, the pupils listen, then try (demos {demos}, attempts {attempts})");
            Check(attemptVoice && maxVoices==1,"one voice at a time in class: the teacher or one pupil, never all together");
            Check(TamagochiAcademy.Level(B,TamagochiLessonCatalog.Singing)==levelBefore,"singing in class never changes the skill");
            // The schedule changes during the lesson: the booking stays; the lesson completes exactly once.
            pet.Academy.ActiveSeconds+=AcademyConfig.Default.ScheduleSeconds;
            Check(TamagochiAcademy.Enrollment(pet,b.Id)!.LessonId==TamagochiLessonCatalog.Singing,"a schedule change does not alter the started lesson");
            for(int i=0;i<1300;i++)AdvanceAcademyFrame(.5f);
            Check(TamagochiAcademy.Level(B,TamagochiLessonCatalog.Singing)==2 && TamagochiAcademy.Enrollment(pet,b.Id)?.Status==AcademyStudentStatus.Completed,"the finished lesson gives exactly +1 level (1 → 2)");
            Save();var reload=SaveStore.Load(savePath,out _);
            Check(TamagochiAcademy.Level(reload.GardenEggs.Single(e=>e.Id==b.Id).Tamagochi!,TamagochiLessonCatalog.Singing)==2,"the level is saved");
            for(int i=0;i<200;i++)AdvanceAcademyFrame(.5f);
            Check(TamagochiAcademy.Level(B,TamagochiLessonCatalog.Singing)==2,"no second grant after more school time");
            StopSingingClass();
            // The cap: level 5 cannot book another singing lesson; the flute stays open.
            var fluteNow=new AcademyConfig(600,1800,4,new[]{TamagochiLessonCatalog.Flute});var singingNow=new AcademyConfig(600,1800,4,new[]{TamagochiLessonCatalog.Singing});
            Check(TamagochiAcademy.EnrollProblem(pet,a.Id,singingNow) is {} capped && capped.Contains("5") && TamagochiAcademy.EnrollProblem(pet,a.Id,fluteNow)==null,
                "a Tamagochi at singing level 5 is refused with a notice; the flute lesson is still open");

            report["checks"]=checks;
            File.WriteAllText(Path.Combine(directory,"singing-check.json"),JsonSerializer.Serialize(new{passed=true,checks,log,report},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"SINGING_CHECK_OK checks={checks}");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("SINGING_CHECK_FAILED: "+e);GetTree().Quit(1);}
    }
}
