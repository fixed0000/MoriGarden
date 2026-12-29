using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Collections.Generic;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool expressionCheckStarted;
    private int expressionCheckFrames;
    private void RunExpressionIntegrationCheck()
    {if(expressionCheckStarted || ++expressionCheckFrames<3)return;expressionCheckStarted=true;CheckExpressionIntegration();}
    private async void CheckExpressionIntegration()
    {
        try
        {
            SetPhysicsProcess(false);GD.Seed(1601);GetWindow().Title="MoriGarden — GENERATED EXPRESSION INTEGRATION TEST";
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            void Check(bool ok,string why){if(!ok)throw new Exception(why);GD.Print("EXPRESSION_CHECK: "+why);}
            PetState State(string name,int energetic=0)=>new(){Name=name,Fullness=90,Energy=90,Fun=90,Joy=90,SocialNeed=20,Run=180,
                PersonalitySchemaVersion=1,Personality=new(){Energetic=energetic}};
            pet=State("Expression A",100);pet.GardenEggs.Clear();
            pet.GardenEggs.Add(new(){Id="expression-b",Hatched=true,Color="White",X=23,Z=14,Tamagochi=State("Expression B",-100)});
            pet.GardenEggs.Add(new(){Id="expression-c",Hatched=true,Color="Yellow",X=26,Z=14,Tamagochi=State("Expression C")});
            petZone=GardenZone.Garden;carrying=false;mainActivity=null;SwitchZone(GardenZone.Garden,restoring:true);
            friend.Position=new(20,0,14);player.Position=new(40,0,30);friend.Visible=true;tamagochiMotion.Reset();
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var residents=world.GetChildren().OfType<GardenEgg>().Where(e=>e.Tamagochi!=null).ToArray();
            var actors=new CharacterBody3D[]{friend}.Concat(residents).ToArray();var models=actors.Select(a=>a==friend ? (ImportedTamagochi)friendArt : (ImportedTamagochi)((GardenEgg)a).Art).ToArray();
            var states=new[]{pet}.Concat(residents.Select(e=>e.Tamagochi!)).ToArray();var ids=new[]{"main"}.Concat(residents.Select(e=>e.Data.Id)).ToArray();
            for(int i=0;i<3;i++){models[i].SetPhysicsProcess(false);ImportedTamagochi.ApplyDevelopment(models[i],states[i]);ImportedTamagochi.BindPresentation(models[i],states[i],false,ids[i]);models[i].GetNode<EmotionOrb>(NodeNames.MoodOrb).WaitForPetting();}
            void Visual(int frames,bool walking=false)
            {
                for(int frame=0;frame<frames;frame++)for(int i=0;i<3;i++)
                {ImportedTamagochi.MovePose(models[i],frame*.12f,walking,false,false,false,false,false);models[i]._PhysicsProcess(1f/60);}
            }
            async System.Threading.Tasks.Task Shot(string name)
            {
                UpdateUi();cameraRig.Distance=1.3f;cameraRig.Pitch=name=="Protected-Sleep" ? 1.1f : .02f;cameraRig.Yaw=friend.Rotation.Y;
                cameraRig.Follow(friend.Position-Vector3.Up*(name=="Protected-Sleep" ? .95f : .65f),0,true);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,name+".png"));
            }
            // No artificial presentation events: use the canonical mood reactions.
            states[0].Mood.React(TamagochiEmotion.Happy,.7f,120,"same-happy",60);states[1].Mood.React(TamagochiEmotion.Happy,.7f,120,"same-happy",60);states[2].Joy=20;
            string[] before=states.Select(s=>{s.EnsureStatisticsTree();s.EnsurePersonalityTree();SaveIntegrity.Validate(s);return JsonSerializer.Serialize(s);}).ToArray();
            var sameMood=states[0].Mood.Snapshot;Visual(120);
            Check(models[0].Expression==TamagochiExpression.Happy && models[1].Expression==TamagochiExpression.Happy && models[2].Expression==TamagochiExpression.Sad,"three independent emotions visible in Idle");
            Check(sameMood==states[1].Mood.Snapshot && models[0].HappyWeight>models[1].HappyWeight+.1f,"same internal .7 Happy, different actual rendered smile weights from Energetic");
            for(int i=0;i<3;i++)if(before[i]!=JsonSerializer.Serialize(states[i])){var b=JsonNode.Parse(before[i])!.AsObject();var a=JsonSerializer.SerializeToNode(states[i])!.AsObject();GD.Print("EXPRESSION_STATE_DIFF "+i+": "+string.Join(',',a.Where(k=>!JsonNode.DeepEquals(k.Value,b[k.Key])).Select(k=>k.Key)));}
            Check(before.SequenceEqual(states.Select(s=>JsonSerializer.Serialize(s))),"visual frames preserve needs, traits, memories and all save data");
            float previous=models[0].HappyWeight;ImportedTamagochi.MovePose(models[0],0,false,false,false,false,false,false);ImportedTamagochi.Express(models[0],this,TamagochiExpression.Neutral,.1f);models[0]._PhysicsProcess(1f/60);
            Check(models[0].HappyWeight>0 && models[0].HappyWeight<previous,"Neutral transition eases rather than snapping");
            Visual(90);Check(models[0].Expression==TamagochiExpression.Happy && models[0].HappyWeight>previous-.01f,"expired explicit expression returns to current mood");
            var blinkFrames=new List<int>[] {new(),new(),new()};var blinking=new bool[3];
            for(int frame=0;frame<1200;frame++)
            {
                Visual(1);for(int i=0;i<3;i++){bool current=models[i].BlinkAmount>.1f;if(current && !blinking[i])blinkFrames[i].Add(frame);blinking[i]=current;}
            }
            // Strong happy lines intentionally suppress blinking; force neutral leases
            // for this independent-clock probe, not new personality blink formulas.
            for(int frame=0;frame<1200;frame++)for(int i=0;i<3;i++)
            {
                ImportedTamagochi.MovePose(models[i],0,false,false,false,false,false,false);ImportedTamagochi.Express(models[i],this,TamagochiExpression.Neutral);models[i]._PhysicsProcess(1f/60);
                bool current=models[i].BlinkAmount>.1f;if(current && !blinking[i])blinkFrames[i].Add(1200+frame);blinking[i]=current;
            }
            Check(blinkFrames.All(f=>f.Count>=2) && blinkFrames.Select(f=>string.Join(',',f)).Distinct().Count()==3,"three stable-ID models retain independent blink clocks");
            var pictures=new Dictionary<string,TamagochiExpressionDiagnostic>();
            foreach(var (emotion,name) in new[]{(TamagochiEmotion.Neutral,"Neutral"),(TamagochiEmotion.Happy,"Happy"),(TamagochiEmotion.Sad,"Sad"),(TamagochiEmotion.Curious,"Curious"),(TamagochiEmotion.Sleepy,"Sleepy"),(TamagochiEmotion.Frustrated,"Annoyed"),(TamagochiEmotion.Afraid,"Afraid")})
            {
                var state=State(name);state.Joy=50;if(emotion!=TamagochiEmotion.Neutral)state.Mood.React(emotion,.7f,120,"photo",60);
                ImportedTamagochi.BindPresentation(models[0],state,false,"main");for(int f=0;f<120;f++){ImportedTamagochi.MovePose(models[0],0,false,false,false,false,false,false);models[0]._PhysicsProcess(1f/60);}
                Check(models[0].Expression==TamagochiExpressiveness.FromMood(state.Mood.Snapshot),"actual face mapping "+name);
                Check(models[0].VisibleEyeLayers()==1,"one eye picture only: "+name+" shows "+models[0].EyeShapeName);
                Lid(name);
                pictures[name]=models[0].ExpressionDiagnostics;await Shot(name);
            }
            // G.5A: only a displeased face lowers the lids towards the nose; sad and tired ones fall outwards;
            // an ordinary, curious or concentrated Tamagochi keeps the whole open eye.
            void Lid(string name)
            {
                for(int f=0;f<30 && models[0].BlinkAmount>0;f++){ImportedTamagochi.MovePose(models[0],0,false,false,false,false,false,false);models[0]._PhysicsProcess(1f/60);}
                var (opening,slant)=models[0].DrawnLid();string seen=$"(opening {opening:0.00}, slant to the nose {slant:0.00})";
                if(name is "Neutral" or "Curious" or "Focused" or "Thinking" or "Afraid")Check(opening>.99f,name+" keeps fully open eyes "+seen);
                if(name is "Annoyed" or "Angry")Check(opening<.85f && slant>.1f,name+" is a frown "+seen);
                if(name is "Sad" or "Sleepy")Check(slant<-.1f,name+" falls outwards and is not a frown "+seen);
            }
            {
                var state=State("Angry");state.Joy=50;state.Mood.React(TamagochiEmotion.Frustrated,.7f,120,"first",60);state.Mood.React(TamagochiEmotion.Frustrated,.7f,120,"second",60);
                ImportedTamagochi.BindPresentation(models[0],state,false,"main");Visual(120);
                Check(models[0].Expression==TamagochiExpression.Angry && models[0].ExpressionDiagnostics.Reason.Contains("offences"),"two offences at once: an angry face with its reason ("+models[0].ExpressionDiagnostics.Reason+")");Lid("Angry");
                pictures["Angry"]=models[0].ExpressionDiagnostics;await Shot("Angry");
                state=State("Focused");state.Joy=50;ImportedTamagochi.BindPresentation(models[0],state,false,"main");
                for(int f=0;f<120;f++){ImportedTamagochi.MovePose(models[0],0,false,false,false,false,false,false);ImportedTamagochi.Express(models[0],this,TamagochiExpression.Focused,.3f);models[0]._PhysicsProcess(1f/60);}
                Check(models[0].Expression==TamagochiExpression.Focused && models[0].ExpressionDiagnostics.RemainingSeconds>0,"concentration shows its owner and the time left");Lid("Focused");await Shot("Focused");
                for(int f=0;f<120;f++){ImportedTamagochi.ThinkPose(models[0],f/60f);models[0]._PhysicsProcess(1f/60);}
                Check(models[0].PoseKind==TamagochiPoseKind.Thought && models[0].Expression==TamagochiExpression.Focused,"thinking is concentration");var (open,_)=models[0].DrawnLid();
                Check(open>.99f || models[0].BlinkAmount>0,"thinking keeps open eyes");await Shot("Thinking");
                ImportedTamagochi.EndThink(models[0]);Visual(90);
                Check(models[0].Expression==TamagochiExpression.Neutral,"after thinking the ordinary face returns");
            }
            // The mouth a Tamagochi is born with (none, "v" or "^"): by chance, the same for life and in every emotion;
            // the model's raised muzzle never shows in any of them.
            {
                var born=Enumerable.Range(0,3000).Select(i=>ImportedTamagochi.MouthOf("mouth-"+i*7919,null)).GroupBy(m=>m).ToDictionary(g=>g.Key,g=>g.Count());
                Check(born.Count==3 && born.Values.All(n=>n is >850 and <1150),"each of the three mouths falls to about a third: "+string.Join(", ",born.OrderBy(b=>b.Key).Select(b=>b.Key+" "+b.Value)));
                var marks=Enumerable.Range(0,60).Select(i=>ImportedTamagochi.MouthOf("main",new PetState{BirthMark="mark-"+i})).Distinct().Count();
                Check(marks==3 && ImportedTamagochi.MouthOf("main",new PetState{BirthMark="mark-5"})==ImportedTamagochi.MouthOf("main",SaveStore.Snapshot(new PetState{BirthMark="mark-5"})),"the first Tamagochi gets its own mouth too, and keeps it through a save");
                Check(models.All(m=>new[]{"Center_Mouth","Left_Mouth","Right_Mouth"}.All(n=>m.FindChild(n,true,false) is null or MeshInstance3D{Visible:false})),"nothing sticks out under the eyes");
                foreach(var kind in Enum.GetValues<TamagochiMouth>())
                {
                    string id=Enumerable.Range(0,99).Select(i=>"look-"+i).First(i=>ImportedTamagochi.MouthOf(i,null)==kind);
                    foreach(var (emotion,name) in new[]{(TamagochiEmotion.Neutral,"Neutral"),(TamagochiEmotion.Happy,"Happy"),(TamagochiEmotion.Sad,"Sad"),(TamagochiEmotion.Frustrated,"Annoyed")})
                    {
                        var state=State(name);state.Joy=50;if(emotion!=TamagochiEmotion.Neutral)state.Mood.React(emotion,.7f,120,"photo",60);
                        ImportedTamagochi.BindPresentation(models[0],state,false,id);Visual(120);
                        Check(models[0].Mouth==kind && models[0].MouthShown==(kind!=TamagochiMouth.None),$"mouth {kind} stays through {name}");
                        await Shot($"Mouth-{kind}-{name}");
                    }
                }
                ImportedTamagochi.SetMouth(models[0],this,.8f);Check(!models[0].MouthShown,"singing covers the mouth");ImportedTamagochi.ReleaseMouth(models[0],this);Check(models[0].MouthShown,"and it is back afterwards");
            }
            // A background mood from the meters alone (Joy near zero, lonely): the ordinary face with a light tint.
            {
                var state=State("Background");state.Joy=1;state.SocialNeed=100;
                ImportedTamagochi.BindPresentation(models[0],state,false,"main");for(int f=0;f<120;f++){ImportedTamagochi.MovePose(models[0],0,false,false,false,false,false,false);models[0]._PhysicsProcess(1f/60);}
                var d=models[0].ExpressionDiagnostics;
                Check(d.SuppressionReason=="Background mood (meters)" && d.FinalVisualIntensity<=TamagochiExpressiveness.BackgroundCap(TamagochiExpression.Sad)+.001f && models[0].LidWeight<.1f,
                    $"background loneliness keeps the ordinary face (intensity {d.FinalVisualIntensity:0.00}, lids {models[0].LidWeight:0.00})");
                pictures["Background-Lonely"]=d;await Shot("Background-Lonely");
                int shown=0,total=3600;for(int f=0;f<total;f++){ImportedTamagochi.MovePose(models[0],0,false,false,false,false,false,false);models[0]._PhysicsProcess(1f/60);if(models[0].Expression!=TamagochiExpression.Neutral)shown++;}
                Check(shown>0 && shown<total*.3f,$"a lonely, joyless Tamagochi shows it now and then, not all the time ({100f*shown/total:0} % of a minute)");
                Check(state.Joy==1 && state.SocialNeed==100,"the face rhythm never touches the needs");
            }
            // Reactions one after another: each shows exactly one eye picture on every frame, and when it expires
            // the face returns to the current base expression (Joy 50 = Neutral).
            {
                var state=State("Sequence");state.Joy=50;ImportedTamagochi.BindPresentation(models[0],state,false,"main");int overlapFrames=0,step=0;
                void Frames(int count){for(int f=0;f<count;f++){state.Tick(1f/60,false);ImportedTamagochi.MovePose(models[0],0,false,false,false,false,false,false);models[0]._PhysicsProcess(1f/60);if(models[0].VisibleEyeLayers()>1)overlapFrames++;}}
                foreach(var (emotion,face,shape) in new[]{(TamagochiEmotion.Happy,TamagochiExpression.Happy,"Smile"),(TamagochiEmotion.Frustrated,TamagochiExpression.Annoyed,"Open"),
                    (TamagochiEmotion.Sad,TamagochiExpression.Sad,"Open"),(TamagochiEmotion.Excited,TamagochiExpression.Delighted,"Smile"),(TamagochiEmotion.Afraid,TamagochiExpression.Afraid,"Open")})
                {
                    state.Mood.React(emotion,.7f,2,"sequence-"+step++,60);Frames(45);
                    Check(models[0].Expression==face && models[0].EyeShapeName==shape,$"sequence: {emotion} shows {face} with the {shape} eye picture");
                    Frames(150);
                    Check(models[0].Expression==TamagochiExpression.Neutral && models[0].EyeShapeName=="Open" && models[0].LidWeight<.02f,$"sequence: after {emotion} the face returns to its base expression");
                }
                Check(overlapFrames==0,"sequence: no frame shows two eye pictures at once, including blinks");
            }
            // Being picked up: no automatic cross face. The reaction follows the relationship and the mood, stays
            // steady in the arms and ends when the Tamagochi is set down.
            {
                void Hold(int frames,List<string> faces){for(int f=0;f<frames;f++){ImportedTamagochi.HeldPose(models[0],f/60f);models[0]._PhysicsProcess(1f/60);faces.Add(models[0].Expression.ToString());}}
                void Ground(int frames){for(int f=0;f<frames;f++){ImportedTamagochi.MovePose(models[0],0,false,false,false,false,false,false);models[0]._PhysicsProcess(1f/60);}}
                var stranger=State("Held stranger");stranger.Joy=50;
                var liked=State("Held friend");liked.Joy=60;liked.Bond=25;liked.CharacterRelationships[GameContext.ActiveCharacter]=70;
                var woken=State("Held woken");woken.Joy=50;woken.ObserveEvent(TamagochiStateEvent.WakeDisturbed,"held-check");
                foreach(var (state,face) in new[]{(stranger,TamagochiExpression.Neutral),(liked,TamagochiExpression.Happy),(woken,TamagochiExpression.Annoyed)})
                {
                    ImportedTamagochi.BindPresentation(models[0],state,false,"main");Ground(30);
                    var faces=new List<string>();Hold(240,faces);var steady=faces.Skip(30).Distinct().ToArray();
                    Check(models[0].Expression==face && steady.Length==1 && models[0].VisibleEyeLayers()==1,
                        $"held {state.Name}: {face} ({models[0].HeldReason}), one steady face over 4 s (blinks allowed): {string.Join(",",steady)}");
                    if(face==TamagochiExpression.Neutral)Check(models[0].LidWeight<.02f,"held without a reason keeps open, ordinary eyes (no lowered lids)");
                    Ground(90);var after=models[0].ExpressionDiagnostics;
                    Check(models[0].PoseKind==TamagochiPoseKind.Idle && models[0].Expression==TamagochiExpressiveness.FromMood(state.Mood.Snapshot) && after.Source!="Action",
                        $"set down: the held reaction ends, face follows the current mood ({after.CurrentExpression}, {after.Source})");
                }
            }
            // Crawling legs and the transitions around a crawl.
            {
                var crawler=State("Crawler");crawler.Run=0;ImportedTamagochi.ApplyDevelopment(models[0],crawler);ImportedTamagochi.BindPresentation(models[0],crawler,false,"main");
                var footL=(Node3D)models[0].FindChild("FootL",true,false);
                var crawlStart=friend.Position;
                var crawlHeading=friend.Basis.Z;
                float lowest=float.MaxValue;
                bool leftContact=false,rightContact=false;
                int diagonalFrames=0;
                void Crawl(int frames,bool moving)
                {
                    for(int f=0;f<frames;f++)
                    {
                        if(moving)friend.Position+=crawlHeading*.4f/60;
                        ImportedTamagochi.MovePose(models[0],0,moving,false,false,false,false,false);models[0]._PhysicsProcess(1f/60);
                        lowest=Mathf.Min(lowest,models[0].LowestPoint()-friend.GlobalPosition.Y);
                        if(moving && f>=30)
                        {
                            var feet=models[0].CrawlContactDiagnostics().Where(l=>l.Name.StartsWith("Foot",StringComparison.Ordinal)).ToArray();
                            if(feet.Length==2 && feet[0].Planted!=feet[1].Planted)
                            {
                                diagonalFrames++;
                                leftContact|=feet.Any(l=>l.Name=="FootL" && l.Planted);
                                rightContact|=feet.Any(l=>l.Name=="FootR" && l.Planted);
                            }
                        }
                    }
                }
                Crawl(150,true);
                // The final rendered frame can land anywhere in the stride. Verify contact
                // on both sides through the cycle instead of sampling a single foot angle.
                Check(models[0].PoseKind==TamagochiPoseKind.Crawl && leftContact && rightContact && diagonalFrames>=100,
                    $"crawl: both feet alternate planted contact across the stride ({diagonalFrames} frames)");
                Check(lowest>-.01f,$"crawl: nothing sinks below the ground (lowest point {lowest*100:0.0} cm)");
                for(int f=0;f<3;f++){ImportedTamagochi.HeldPose(models[0],f/60f);models[0]._PhysicsProcess(1f/60);}
                Check(models[0].PoseKind==TamagochiPoseKind.Held && !ImportedTamagochi.IsCrawling(models[0]) && Mathf.Abs(footL.Rotation.X-.32f)<.15f,
                    $"picked up mid-crawl: legs take the held pose at once (L {footL.Rotation.X:0.00}), nothing of the crawl remains");
                Crawl(60,false);
                Check(models[0].PoseKind==TamagochiPoseKind.Idle && Mathf.Abs(footL.Rotation.X)<.05f,"set down: stands with ordinary legs until it moves again");
                Crawl(90,true);Crawl(30,false);
                Check(models[0].PoseKind==TamagochiPoseKind.Crawl && footL.GlobalBasis.Y.Normalized().Dot(Vector3.Up)>.05f,"stopping a crawl stays on all fours with the legs behind");
                friend.Position=crawlStart;ImportedTamagochi.ApplyDevelopment(models[0],pet);ImportedTamagochi.BindPresentation(models[0],pet,false,"main");Ground0();
                void Ground0(){for(int f=0;f<10;f++){ImportedTamagochi.MovePose(models[0],0,false,false,false,false,false,false);models[0]._PhysicsProcess(1f/60);}}
            }
            ImportedTamagochi.BindPresentation(models[0],pet,false,"main");MainActivity.Reset();MainActivity.Begin(0,pet,ActivityContext,false,false,false,false);
            MainActivity.Coordinator.Adopt(TamagochiActivity.Wander,"existing TamagochiWander check",ActivityInterruptibility.LongOptional);wanderTime=100;wanderTarget=friend.Position+Vector3.Right*6;
            Vector3 start=friend.Position;int walking=0;
            for(int frame=0;frame<120;frame++)
            {
                MoveFriend(1f/60);models[0]._PhysicsProcess(1f/60);
                if(models[0].PoseKind==TamagochiPoseKind.Walk){walking++;CheckWalk(models[0].Expression==TamagochiExpression.Happy);}
            }
            void CheckWalk(bool ok){if(!ok)throw new Exception("Walk flickered away from current Happy");}
            Check(walking>60 && friend.Position.DistanceTo(start)>.5f,"actual existing Wander moves with Happy on every walking frame");await Shot("Walking-Happy");
            pet.ObserveEvent(TamagochiStateEvent.UnpleasantContact,"expression-walk");float smile=models[0].HappyWeight;MoveFriend(1f/60);models[0]._PhysicsProcess(1f/60);
            Check(models[0].Expression==TamagochiExpression.Annoyed && models[0].HappyWeight>0 && models[0].HappyWeight<smile && models[0].PoseKind==TamagochiPoseKind.Walk,"ObserveEvent changes walking face smoothly without interrupting movement");
            var sad=State("Walking Sad");sad.Joy=20;ImportedTamagochi.BindPresentation(models[0],sad,false,"main");
            for(int f=0;f<120;f++){ImportedTamagochi.MovePose(models[0],f*.12f,true,false,false,false,false,false);models[0]._PhysicsProcess(1f/60);}
            Check(models[0].Expression==TamagochiExpression.Sad,"walking sadness remains visible");await Shot("Walking-Sad");
            ImportedTamagochi.BindPresentation(models[0],pet,false,"main");ImportedTamagochi.BallReaction(models[0],1.3f,true,false,false);models[0]._PhysicsProcess(1f/60);
            Check(models[0].ExpressionDiagnostics.ProtectedAnimation && models[0].Expression!=TamagochiExpression.Happy,"real scolding distress protects squint from high Joy");ImportedTamagochi.ClearBallReaction(models[0]);
            // Real toy and handshake, including their pose/hand owners.
            pet.Fun=10;var toy=world.GetChildren().OfType<ToyCar>().First(t=>t.IsRattle);Check(toy.BeginPlay(friend,pet),"real rattle starts");
            for(int f=0;f<400;f++){toy.Advance(1f/60);toy.PlayPose(friend,friendArt);models[0]._PhysicsProcess(1f/60);}
            Check(!toy.PlayedBy(friend),"real rattle completes without face conflict");toy.CancelPlay(friend);ImportedTamagochi.ClearActionPause(friendArt);
            friend.Position=new(20,0,14);residents[0].Position=new(21.2f,0,14);pet.SocialLinks.Clear();
            var pair=new[]{new TamagochiIntroductions.Candidate("main",friend,friendArt,pet),new("expression-b",residents[0],residents[0].Art,states[1])};
            var greeting=new TamagochiIntroductions();Check(greeting.TryStart(pet,pair[0],pair[1]),"actual introduction starts");bool protectedHands=false;
            for(int f=0;f<2000 && greeting.Active;f++){greeting.Advance(1f/60,pet,()=>pair,()=>{},false);foreach(var model in models)model._PhysicsProcess(1f/60);protectedHands|=models[0].PoseKind==TamagochiPoseKind.Grip;}
            Check(protectedHands && pet.SocialLink("main","expression-b")?.Introduced==true,"actual handshake completes with protected grips");
            // Natural sleep through the old adapter/rest/wake path.
            pet.Energy=5;pet.Fullness=90;pet.Fun=100;pet.SocialNeed=0;friend.Position=TamagochiRest.Bed+Vector3.Back*2.2f;MainActivity.Reset();moriRest.Cancel();tamagochiMotion.Reset();wanderTime=0;
            bool slept=false,rising=false,woke=false;int noBlink=0;
            for(int f=0;f<11000;f++)
            {
                const float dt=1f/60;StepMoriPhysiology(dt);MoveFriend(dt);models[0]._PhysicsProcess(dt);
                if(sleeping){if(!slept){slept=true;await Shot("Protected-Sleep");}if(models[0].BlinkAmount==0 && models[0].Expression==TamagochiExpression.Sleepy)noBlink++;}
                rising|=moriRising.Active;
                if(f%120==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                if(slept && !sleeping && !moriRising.Active && !tamagochiMotion.Airborne && f>2200){woke=true;break;}
            }
            Check(slept && rising && woke && noBlink>1800,"real rest approach, protected closed eyes/no blink, minimum sleep and Rising preserved");
            var bridge=new TamagochiEditorBridge(Path.Combine(directory,"expression-editor"));var roster=new Dictionary<string,PetState>{{"main",pet},{"expression-b",states[1]},{"expression-c",states[2]}};
            ImportedTamagochi.MovePose(models[0],0,false,false,false,false,false,false);models[0]._PhysicsProcess(1f/60);float clock=models[0].PresentationClock,deadline=models[0].BlinkDeadline;
            bridge.Poll(roster,true,EditorRhythmContext,ExpressionDiagnostics);var snap=JsonNode.Parse(File.ReadAllText(Path.Combine(directory,"expression-editor/tamagochi-editor-state.json")))!;
            File.WriteAllText(Path.Combine(directory,"expression-editor/tamagochi-editor-request.json"),JsonSerializer.Serialize(new{session=snap["session"]!.GetValue<string>(),id="expression-rebind",target="main",patch=new{Fullness=89}}));
            var prior=pet;pet=bridge.Poll(roster,true,EditorRhythmContext,ExpressionDiagnostics)!;RebindGardenExecutors("main",pet);AdvanceTamagochiMemories(0);
            Check(!ReferenceEquals(prior,pet) && ReferenceEquals(models[0].PresentationState,pet) && models[0].PresentationClock==clock && models[0].BlinkDeadline==deadline,"actual editor rebind preserves presentation/blink clocks and binds current PetState");
            Check(pet.Mood.Snapshot==prior.Mood.Snapshot,"editor rebind retains current runtime mood");
            states[0]=pet;
            var innate=states.Select(s=>s.Personality!.Copy()).ToArray();for(int f=0;f<180*30;f++)
            {
                const float dt=1f/30;StepMoriPhysiology(dt);foreach(var t in world.GetChildren().OfType<ToyCar>())t.Advance(dt);UpdateEggs(dt);MoveFriend(dt);AdvanceTamagochiMemories(dt);foreach(var model in models)model._PhysicsProcess(dt);
                if(f%300==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                if(models.Any(m=>!float.IsFinite(m.ExpressionDiagnostics.FinalVisualIntensity) || m.BlinkAmount is <0 or >1))throw new Exception("Nonfinite/unbounded face during three-Tamagochi stability");
            }
            Check(states.Select((s,i)=>s.Personality!.Equals(innate[i])).All(v=>v) && states.All(s=>s.GardenActivity?.Selections>0),"three actual Tamagochi remain active and preserve innate traits for 180 seconds");
            // Long autonomous face audit: ordinary, unprovoked garden life with everyday needs.
            var audit=await FaceAudit(models,states,600,new[]{(60f,62f,64f,55f,40f),(52f,48f,50f,60f,55f),(72f,70f,78f,45f,30f)});
            GD.Print("EXPRESSION_AUDIT: "+audit.ToJsonString());
            File.WriteAllText(Path.Combine(directory,"expression-audit.json"),audit.ToJsonString(new JsonSerializerOptions{WriteIndented=true}));
            // The same, with meters like a long-unpetted garden: Joy near zero, high loneliness.
            var neglected=await FaceAudit(models,states,600,new[]{(2f,84f,93f,81f,73f),(0f,47f,93f,16f,100f),(0f,66f,61f,37f,100f)});
            GD.Print("EXPRESSION_AUDIT_LOW_JOY: "+neglected.ToJsonString());
            File.WriteAllText(Path.Combine(directory,"expression-audit-low-joy.json"),neglected.ToJsonString(new JsonSerializerOptions{WriteIndented=true}));
            foreach(var (run,label) in new[]{(audit,"everyday"),(neglected,"low-Joy")})
                foreach(var entry in run["tamagochi"]!.AsArray())
                {
                    Check(entry!["overlapFrames"]!.GetValue<int>()==0,$"{label} audit {entry["name"]}: never two eye pictures at once over 600 s");
                    Check(entry["displeasedShare"]!.GetValue<double>()<.03,$"{label} audit {entry["name"]}: cross face only with a cause ({entry["displeasedShare"]} of the time)");
                }
            Save();var restored=SaveStore.Load(savePath,out _);Check(restored.GardenEggs.Count==2 && restored.Personality!.Equals(pet.Personality),"save/load needs no expression schema and retains pet identities");
            File.WriteAllText(Path.Combine(directory,"expression-integration.json"),JsonSerializer.Serialize(new{passed=true,pictures,blinkFrames,actualWalkFrames=walking,actualSleep=true,realToy=true,realHandshake=true,editorRebind=true,threeTamagochiSeconds=180,diagnostics=ExpressionDiagnostics}));
            GD.Print("EXPRESSION_INTEGRATION_OK");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("EXPRESSION_INTEGRATION_FAILED: "+error);GetTree().Quit(1);}
    }

    // Runs the real garden loop for the given seconds and records, per Tamagochi, how long each face was shown and
    // why (expression, decision source/reason, dominant mood and its top reaction, orb glyph, pose), how often
    // the face changed, and every frame where one eye showed more than one eye layer at once.
    private async System.Threading.Tasks.Task<JsonObject> FaceAudit(ImportedTamagochi[] models,PetState[] states,float seconds,
        (float Joy,float Fullness,float Energy,float Fun,float Social)[] needs)
    {
        for(int i=0;i<states.Length && i<needs.Length;i++)
        {
            var n=needs[i];states[i].Joy=n.Joy;states[i].Fullness=n.Fullness;states[i].Energy=n.Energy;states[i].Fun=n.Fun;states[i].SocialNeed=n.Social;
        }
        const float dt=1f/30;int frames=(int)(seconds/dt);
        var time=states.Select(_=>new Dictionary<string,float>()).ToArray();
        var displeased=new float[states.Length];var halfLid=new float[states.Length];var overlap=new int[states.Length];
        var switches=new int[states.Length];var last=new string[states.Length];var expressionTime=states.Select(_=>new Dictionary<string,float>()).ToArray();
        for(int f=0;f<frames;f++)
        {
            StepMoriPhysiology(dt);foreach(var t in world.GetChildren().OfType<ToyCar>())t.Advance(dt);UpdateEggs(dt);MoveFriend(dt);AdvanceTamagochiMemories(dt);
            foreach(var model in models)model._PhysicsProcess(dt);
            for(int i=0;i<models.Length;i++)
            {
                var d=models[i].ExpressionDiagnostics;string glyph=models[i].GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.CurrentGlyph ?? "";
                var top=states[i].Mood.ActiveReactions.OrderByDescending(r=>r.Priority).FirstOrDefault();
                string key=$"{d.CurrentExpression} | {d.Source}: {d.SuppressionReason} | mood {d.DominantEmotion} ({top?.Source ?? "meters"}) | orb '{glyph}' | {d.CurrentPose}";
                time[i][key]=time[i].GetValueOrDefault(key)+dt;
                expressionTime[i][d.CurrentExpression]=expressionTime[i].GetValueOrDefault(d.CurrentExpression)+dt;
                if(d.CurrentExpression=="Annoyed" || glyph=="spring")displeased[i]+=dt;
                if(models[i].LidWeight>=.3f)halfLid[i]+=dt;
                if(models[i].VisibleEyeLayers()>1)overlap[i]++;
                if(last[i]!=null && last[i]!=d.CurrentExpression)switches[i]++;
                last[i]=d.CurrentExpression;
            }
            if(f%300==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        }
        var result=new JsonObject{["seconds"]=seconds};var tamagochi=new JsonArray();
        for(int i=0;i<states.Length;i++)
        {
            var faces=new JsonObject();foreach(var e in expressionTime[i].OrderByDescending(e=>e.Value))faces[e.Key]=Math.Round(e.Value/seconds,3);
            var reasons=new JsonArray();
            foreach(var e in time[i].OrderByDescending(e=>e.Value).Take(14))reasons.Add($"{e.Value/seconds:P1}  {e.Key}");
            tamagochi.Add(new JsonObject{["name"]=states[i].Name,["faceShare"]=faces,["displeasedShare"]=Math.Round(displeased[i]/seconds,3),
                ["halfLidShare"]=Math.Round(halfLid[i]/seconds,3),["overlapFrames"]=overlap[i],["faceChangesPerMinute"]=Math.Round(switches[i]/(seconds/60),1),
                ["endNeeds"]=$"Joy {states[i].Joy:0} Full {states[i].Fullness:0} Energy {states[i].Energy:0} Fun {states[i].Fun:0} Social {states[i].SocialNeed:0}",
                ["topReasons"]=reasons});
        }
        result["tamagochi"]=tamagochi;
        return result;
    }
}
