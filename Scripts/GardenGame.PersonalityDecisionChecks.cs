using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool personalityDecisionCheckStarted;
    private sealed class DecisionMetrics
    {
        public Dictionary<TamagochiActivity,int> Choices { get; }=new();
        public Dictionary<TamagochiActivity,double> Seconds { get; }=new();
        public double HungerSum, FatigueSum, BoredomSum, SocialSum;
        public int Samples, LastSelections, Completions;
        private ActivityCompletion? lastCompletion;
        public void Sample(PetState p,float dt)
        {
            var c=p.GardenActivity;
            if(c?.SelectedActivity is {} a)
            {Seconds[a]=Seconds.GetValueOrDefault(a)+dt;if(c.Selections!=LastSelections)Choices[a]=Choices.GetValueOrDefault(a)+c.Selections-LastSelections;}
            if(c!=null)
            {
                LastSelections=c.Selections;
                var completion=c.History.LastOrDefault();
                if(completion!=null && !ReferenceEquals(completion,lastCompletion))Completions++;
                lastCompletion=completion;
            }
            HungerSum+=p.Needs.Hunger;FatigueSum+=p.Needs.Fatigue;BoredomSum+=p.Needs.Boredom;SocialSum+=p.SocialNeed;Samples++;
        }
        public object Result(PetState p)=>new{p.Name,p.IntelligenceAbility,p.Initiative,Choices,Seconds,p.GardenActivity!.Selections,Completions,p.GardenActivity.FailedAttempts,
            p.GardenActivity.Interruptions,p.GardenActivity.CompletedRepeats,p.GardenActivity.LastFailureReason,
            RuntimeStarts=p.GardenActivity.Lifecycle?.ConfirmedStarts,RuntimeResults=p.GardenActivity.Lifecycle?.Results,
            RuntimePendingCleanup=p.GardenActivity.Lifecycle?.Current is {Outcome:not null},
            AverageNeeds=new{Hunger=HungerSum/Samples,Fatigue=FatigueSum/Samples,Boredom=BoredomSum/Samples,SocialNeed=SocialSum/Samples}};
    }
    private async void RunPersonalityDecisionCheck()
    {
        if(personalityDecisionCheckStarted)return;personalityDecisionCheckStarted=true;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(savePath)!);
            SetPhysicsProcess(false);var seed=ulong.TryParse(OS.GetEnvironment("MORI_GARDEN_DECISION_SEED"),out var value) ? value : 1450;GD.Seed(seed);GetWindow().Title="MoriGarden — GENERATED PERSONALITY DECISION TEST";
            PetState Actor(string name,TamagochiPersonality traits)=>new(){Name=name,Run=180,Fullness=80,Energy=80,Fun=65,SocialNeed=35,PersonalitySchemaVersion=1,Personality=traits,FavoriteToy="Rattle"};
            pet=Actor("Explorer",new(){Curious=90,Energetic=65,Carefree=30,Chatty=-30,Solitude=40});
            pet.GardenEggs.Clear();
            pet.GardenEggs.Add(new(){Id="decision-social",Hatched=true,Color="White",X=21.5f,Z=14,Tamagochi=Actor("Social",new(){Chatty=90,Solitude=-70,Curious=20,Energetic=40})});
            pet.GardenEggs.Add(new(){Id="decision-playful",Hatched=true,Color="Yellow",X=23,Z=14,Tamagochi=Actor("Playful",new(){Energetic=90,Carefree=85,Curious=20})});
            if(OS.GetCmdlineUserArgs().Contains("--deliberation-fixture"))
            {
                pet.Intelligence=0;pet.Initiative=950;
                pet.GardenEggs[0].Tamagochi!.Intelligence=950;pet.GardenEggs[0].Tamagochi!.Initiative=0;
                pet.GardenEggs[1].Tamagochi!.Intelligence=495;pet.GardenEggs[1].Tamagochi!.Initiative=495;
            }
            petZone=GardenZone.Garden;carrying=false;callTime=0;mainActivity=null;
            SwitchZone(GardenZone.Garden,restoring:true);friend.Position=new(20,0,14);friend.Visible=true;
            player.Position=new(35,0,25);wanderTarget=friend.Position;wanderTime=0;
            ImportedTamagochi.ClearActionPause(friendArt);ImportedTamagochi.CloseEyes(friendArt,false);
            for(int i=0;i<3;i++)
            {
                var food=new FruitTree{IsFeeder=true,SingleUse=true};world.AddChild(food);food.Place(new(20+i*1.5f,.18f,14.8f));
                var toy=new ToyCar{IsRattle=true};world.AddChild(toy);toy.Position=new(20+i*1.5f,.02f,13.3f);
            }
            var pets=new[]{pet}.Concat(pet.GardenEggs.Select(e=>e.Tamagochi!)).ToArray();var traits=pets.Select(p=>p.Personality!.Copy()).ToArray();
            var metrics=pets.Select(_=>new DecisionMetrics()).ToArray();
            bool ensembleFixture=OS.GetCmdlineUserArgs().Contains("--ensemble-fixture");
            int seconds=int.TryParse(OS.GetEnvironment("MORI_GARDEN_DECISION_SECONDS"),out var length) ? length : ensembleFixture ? 180 : 600;
            bool auditGreetings=OS.GetCmdlineUserArgs().Contains("--greeting-acceptance");
            var greetingCancellations=new Dictionary<string,int>();
            if(auditGreetings)
            {
                greetingAudit=new GreetingAudit();
                pets[0].SocialNeed=94;pets[1].SocialNeed=86;pets[2].SocialNeed=72;
                pets[0].Energy=92;pets[1].Energy=79;pets[2].Energy=64;
                var pair=pet.SocialLink("main","decision-social",true)!;
                pair.Met=pair.Introduced=true;pair.Score=30;
                var other=pet.SocialLink("main","decision-playful",true)!;
                other.Met=other.Introduced=true;other.Score=5;
                if(OS.GetCmdlineUserArgs().Contains("--greeting-familiar"))
                {
                    var familiar=pet.SocialLink("decision-social","decision-playful",true)!;
                    familiar.Met=familiar.Introduced=true;familiar.Score=22;
                    pets[2].SocialNeed=92;pets[2].Energy=88;
                }
            }
            if(ensembleFixture)
            {
                foreach(var state in pets)state.SocialNeed=70;
                foreach(var pair in new[]{("main","decision-social"),("main","decision-playful"),("decision-social","decision-playful")})
                {var link=pet.SocialLink(pair.Item1,pair.Item2,true)!;link.Met=link.Introduced=true;}
                for(int i=0;i<3;i++){var flute=new ToyCar{IsFlute=true};world.AddChild(flute);flute.Position=new(20+i*1.5f,.02f,14.3f);}
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                // Supplemental availability scenario: an existing performer is
                // setup, while the other two still make their own decisions.
                var lead=world.GetChildren().OfType<ToyCar>().First(t=>t.IsFlute && t.Position.X==20);
                if(!lead.BeginPlay(friend,pet))throw new Exception("Ensemble fixture could not start its existing performer");
            }
            var socialProbe=new SocialSimProbe();
            bool traceWander=OS.GetCmdlineUserArgs().Contains("--trace-wander");
            var wanderWindow=new Queue<object>();
            int lastSelection=-1;
            int consecutiveWanders=0;
            object[]? firstWanderRun=null;
            for(int frame=0;frame<seconds*30;frame++)
            {
                const float dt=1f/30;
                pet.GardenSeconds+=dt;
                StepMoriPhysiology(dt);
                int priorCancels=casualSocial.Runtime.Cancelled;
                _PhysicsProcess(dt);
                if(traceWander && pet.GardenActivity is {} coordinator && coordinator.Selections!=lastSelection)
                {
                    lastSelection=coordinator.Selections;
                    if(wanderWindow.Count==48)wanderWindow.Dequeue();
                    wanderWindow.Enqueue(new
                    {
                        Seconds=frame/30f,coordinator.Selections,Choice=coordinator.SelectedActivity?.ToString(),
                        coordinator.LastDecision,coordinator.DecisionScores,coordinator.MinimumRemaining,
                        pet.Fullness,pet.Energy,pet.Fun,
                        Lifecycle=coordinator.Lifecycle?.Snapshot(),
                        Navigation=moriWander.Diagnostic("Wander",tamagochiMotion.BlockedTime),
                        Visual=ImportedTamagochi.VisualSnapshot(friendArt,friend,tamagochiMotion.AirPhase)
                    });
                    consecutiveWanders=coordinator.SelectedActivity==TamagochiActivity.Wander ? consecutiveWanders+1 : 0;
                    if(consecutiveWanders==8 && firstWanderRun==null)firstWanderRun=wanderWindow.ToArray();
                }
                if(auditGreetings && casualSocial.Runtime.Cancelled!=priorCancels)
                {
                    string reason=casualSocial.Runtime.LastCancellationReason;
                    greetingCancellations[reason]=greetingCancellations.GetValueOrDefault(reason)+1;
                }
                for(int i=0;i<3;i++)metrics[i].Sample(pets[i],dt);
                SampleGardenPhysiology(dt);
                socialProbe.Sample(this);
                if(frame%1800==0)GD.Print($"PERSONALITY_GARDEN_PROGRESS: {frame/30}s");
                if(frame%30==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            GD.Print("SOCIAL_SIM: "+JsonSerializer.Serialize(new{Seed=seed,Seconds=seconds,Probe=socialProbe.Result(this,1f/30)}));
            if(pets.Where((p,i)=>!p.Personality!.Equals(traits[i])).Any())throw new Exception("Innate personality changed during real actions");
            if(pets.Any(p=>p.GardenActivity==null || p.GardenActivity.Selections<2 || p.GardenActivity.Selections>Math.Max(180,seconds*3/10)))throw new Exception("Live decision cycles stalled or thrashed");
            string directory=Path.GetDirectoryName(savePath)!;
            if(traceWander)File.WriteAllText(Path.Combine(directory,"wander-window.json"),JsonSerializer.Serialize(
                new { FirstWanderRun=firstWanderRun, LastSelections=wanderWindow.ToArray() }));
            var results=pets.Select((p,i)=>metrics[i].Result(p)).ToArray();
            if(auditGreetings)
                File.WriteAllText(Path.Combine(directory,"greeting-acceptance.json"),JsonSerializer.Serialize(
                    new{Seed=seed,Seconds=seconds,SocialChoices=socialStartAttempts,Started=casualStarts,Completed=casualSocial.Runtime.Successful,
                        Cancelled=casualSocial.Runtime.Cancelled,CancellationReasons=greetingCancellations,Audit=greetingAudit!.Capture()}));
            File.WriteAllText(Path.Combine(directory,"personality-decisions.json"),JsonSerializer.Serialize(new{Seed=seed,Seconds=seconds,EnsembleFixture=ensembleFixture,Actors=results,PersonalityUnchanged=true,ballGame.SessionsStarted,ballGame.SoloCompleted,ballGame.SharedCompleted,ballGame.Refused,ballGame.RepeatedThinking,ballGame.RouteFailures,
                Greetings=casualSocial.Runtime.Successful,GreetingCancels=casualSocial.Runtime.Cancelled},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print("PHYSIOLOGY_SIM: "+JsonSerializer.Serialize(new{Seed=seed,Seconds=seconds,Actors=physiologyProbe?.Result(),Interruptions=pets.Select(p=>p.GardenActivity?.Interruptions).ToArray(),Failed=pets.Select(p=>p.GardenActivity?.FailedAttempts).ToArray(),Reservations=Reservations.Metrics()}));
            GD.Print("PERSONALITY_GARDEN_STATS: "+JsonSerializer.Serialize(results));
            Save();var loaded=SaveStore.Load(savePath,out _);if(!loaded.Personality!.Equals(traits[0]) || loaded.GardenEggs.Count!=2 || loaded.GardenEggs.Where((e,i)=>!e.Tamagochi!.Personality!.Equals(traits[i+1])).Any())throw new Exception("Save changed roster/personality");
            if(DisplayServer.GetName()!="headless")
            {
                RefreshNeedsDebug();await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,"personality-decisions.png"));
            }
            if(OS.GetCmdlineUserArgs().Contains("--reservation-audit"))
            {
                var beforeExit=Reservations.Metrics();
                SwitchZone(GardenZone.Lobby);
                var audit=new{Seed=seed,Seconds=seconds,beforeExit,afterExit=Reservations.Metrics()};
                File.WriteAllText(Path.Combine(directory,"reservations.json"),JsonSerializer.Serialize(audit));
                GD.Print("GARDEN_RESERVATIONS: "+JsonSerializer.Serialize(audit));
                if(Reservations.Entries.Any())throw new Exception("Garden exit retained reservations after the owners cancelled");
                if(sharedSessions?.Active.Count>0)throw new Exception("Garden exit retained shared sessions after the owners cancelled");
            }
            GD.Print($"PERSONALITY_GARDEN_OK: three live personalities, {seconds}s existing executors, metrics, unchanged innate data and save; ensemble fixture={ensembleFixture}");GetTree().Quit();
        }
        catch(Exception error){GD.PushError("PERSONALITY_GARDEN_FAILED: "+error);GetTree().Quit(1);}
    }
}
