using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Godot;

namespace Mori;

// G.2A: the courtship lifecycle on real garden bodies (residents of a copied profile): the bloom period
// decays on the one CourtshipReadiness scale, the pickup suspends and the set-down resumes it from the
// remainder, the pair is cancelled for both, and the shared cancel releases items before the flowers.
public partial class GardenGame
{
    private bool courtshipLifecycleStarted;
    private async void RunCourtshipLifecycleChecks()
    {
        if(courtshipLifecycleStarted)return;courtshipLifecycleStarted=true;
        try
        {
            SetPhysicsProcess(false);string input=OS.GetEnvironment("MORI_COURTSHIP_INPUT");
            if(!File.Exists(input))throw new Exception("Explicit copied profile required (MORI_COURTSHIP_INPUT)");
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);int checks=0;
            var log=new System.Collections.Generic.List<string>();
            void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;log.Add(message);GD.Print("COURTSHIP_LIFECYCLE: "+message);}
            pet=SaveStore.Load(input,out _);mainActivity=null;carrying=sleeping=false;petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
            friend.Visible=true;friend.Position=new(45,0,32);friendArt.QueueFree();friendArt=BuildLifeArt();player.Position=new(46,0,34);
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            var residents=world.GetChildren().OfType<GardenEgg>().Where(e=>e.Data.Hatched && e.Chao is {CanAct:true}).OrderBy(e=>e.Data.Id,StringComparer.Ordinal).ToArray();
            if(residents.Length<2)throw new Exception("The copied profile needs two hatched residents");
            var a=residents[0];var b=residents[1];
            foreach(var e in world.GetChildren().OfType<GardenEgg>().Where(e=>e!=a && e!=b))e.Position=new(40,0,25);
            var spotA=new Vector3(20,0,14);var spotB=new Vector3(20,0,15.3f);
            void Calm(GardenEgg e)
            {
                var s=e.Chao!;s.Energy=95;s.Fullness=95;s.Fun=100;s.SocialNeed=0;s.Joy=70;
                s.CourtshipReadiness=0;s.CourtshipBlooming=false;s.BloomRemaining=0;
            }
            void Reset(GardenEgg e,Vector3 at)
            {
                courtship.Suspend(e);if(e.IsCarried)e.Layer.SetDownHere();
                e.Layer.YieldBody("check reset");e.Layer.Motion.Reset();AdapterFor(e).Coordinator.Suspend("");ImportedChao.ClearActionPause(e.Art);
                Calm(e);e.Position=at;e.Velocity=Vector3.Zero;e.Rotation=Vector3.Zero;e.SetWanderGoal(at,30);
            }
            var items=FruitSlots().ToArray();
            var loose=new System.Collections.Generic.List<FruitTree>();
            void Frame(float dt,params GardenEgg[] who)
            {
                pet.GardenSeconds+=dt;
                foreach(var f in loose)if(IsInstanceValid(f))f.UpdateFruit(dt); // the garden loop's fruit step
                foreach(var t in LiveGardenToys())t.Advance(dt); // and its toy step
                foreach(var e in who)
                    if(e.IsCarried)e.Hold(player.Position+Vector3.Up*1.1f,false,dt);
                    else e.Advance(dt,items,extraToys:LiveGardenToys().ToArray());
                courtship.Advance(dt,pet.GardenEggs.Count<12,LayGardenEgg,PairChao,LayInheritedEgg);
            }
            void Run(float seconds,params GardenEgg[] who){for(float t=0;t<seconds;t+=.1f)Frame(.1f,who);}
            bool Until(Func<bool> done,float seconds,params GardenEgg[] who){for(float t=0;t<seconds && !done();t+=.1f)Frame(.1f,who);return done();}
            void PickUp(GardenEgg e){e.Hold(player.Position+Vector3.Up*1.1f,false,.1f);}
            void SetDown(GardenEgg e,Vector3 at){e.Position=at;e.Layer.SetDownHere();}
            string Why(GardenEgg e)
            {
                var l=e.Layer;var x=l.Autonomy;var m=l.Motion;
                return $"{e.Data.Id}: free={l.FreeForCourtship} yielded={l.BodyYielded} ready={e.Chao!.CourtshipReadiness:0.0}/{e.Chao.CourtshipBlooming} held={l.Held} rec={e.Chao.Carry.Recovering} res={l.Reserved} "+
                    $"touch={x.Touch.Active} called={x.Called} items={x.Interests.Busy}/{x.Interests.Interruptibility} rising={x.Rising.Active} distress={l.Distress.Busy} asleep={l.Asleep} air={m.Airborne} mrec={m.Recovering} "+
                    $"climb={m.WallClimbing} pond={m.LeavingPond} cliff={m.OnCliffRoute} swim={m.IsSwimmingAt(e)} social={GardenSocialUses(e)} pause={ImportedChao.Pausing(e.Art)} grip={ChaoGrip.Owned(e.Art)} "+
                    $"nap={x.IslandNap.IsVisiting} perch={x.Perch.Active} pos={e.Position}";
            }
            bool Clean(GardenEgg e)=>!ChaoGrip.Owned(e.Art) && !courtship.IsBlooming(e) && !courtship.IsPaired(e);
            async System.Threading.Tasks.Task Shot(string name,Vector3 at)
            {
                if(DisplayServer.GetName()=="headless")return;
                camera.GlobalPosition=at+new Vector3(1.6f,1.4f,2.2f);camera.LookAt(at+Vector3.Up*.25f);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                GetViewport().GetTexture().GetImage().SavePng(Path.Combine(directory,name+".png"));
            }

            // 0. One scale: the published constants (the existing 300 s bloom).
            Check(Mathf.IsEqualApprox(ChaoPhysiology.BloomSeconds,300) && Mathf.IsEqualApprox(ChaoPhysiology.BloomDecayPerSecond*ChaoPhysiology.BloomSeconds,100),
                "one shared bloom rate: 100 readiness over 300 s of game time");

            // 1. Accumulation -> flowers -> full expiry without a partner.
            Reset(a,spotA);Reset(b,new(30,0,20));
            a.Chao!.CourtshipReadiness=99.99f;
            Check(Until(()=>courtship.IsBlooming(a),20,a) && a.Chao.CourtshipBlooming && a.Chao.CourtshipPhase=="Blooming",
                "accumulation reaches 100 and the free Chao sits among flowers (bloom state begins)");
            Run(3.5f,a);await Shot("courtship-waiting",a.Position);
            float r0=a.Chao.CourtshipReadiness;Run(60,a);float r60=a.Chao.CourtshipReadiness;
            Check(courtship.IsBlooming(a) && Mathf.Abs(r0-r60-20)<1.2f,$"readiness decays without a partner ({r0:0.0} -> {r60:0.0} in 60 s)");
            Check(courtship.Phase(a,a.Chao)=="Waiting for partner","waiting among flowers is the partner search phase");
            int expired=courtship.BloomsExpired;var shown=a.Chao.CourtshipReadiness;
            Check(Until(()=>!a.Chao.CourtshipBlooming,shown/ChaoPhysiology.BloomDecayPerSecond+5,a),"the period ends at 0 without an egg");
            Frame(.1f,a);
            Check(courtship.BloomsExpired==expired+1 && Clean(a) && a.Chao.CourtshipReadiness<.2f,"at 0 the flowers, pose and pair end; accumulation restarts from 0");
            Check(Until(()=>!ImportedChao.Pausing(a.Art),4,a) && a.Art is ImportedChao model && model.PoseKind!=ChaoPoseKind.Interaction,
                "a smooth return to the ordinary pose, then autonomy takes the body again");
            Run(3,a);Check(AdapterFor(a).Coordinator.LastCancellation!="Courtship" || AdapterFor(a).Coordinator.SelectedActivity!=null || !courtship.IsBlooming(a),"the coordinator is no longer suspended by courtship");
            Check(Reservations.ActiveFor(a.Data.Id)<=1,"no orphan reservation after expiry");

            // 2. Pickup and set-down with a non-zero readiness; several pickups never reset it.
            Reset(a,spotA);a.Chao.CourtshipReadiness=100;
            Check(Until(()=>courtship.IsBlooming(a),5,a),"a ready Chao blooms");
            Run(15,a);float before=a.Chao.CourtshipReadiness;float last=before;
            for(int n=0;n<3;n++)
            {
                PickUp(a);
                Check(!courtship.IsBlooming(a) && a.Chao.CourtshipBlooming && !ChaoGrip.Owned(a.Art),$"pickup {n+1}: flowers hidden, pose stopped, remainder kept");
                Run(10,a);
                float held=a.Chao.CourtshipReadiness;
                Check(held<last-3f && held>0,$"pickup {n+1}: the countdown keeps running in the hands ({last:0.0} -> {held:0.0})");
                SetDown(a,spotA);
                int resumed=courtship.BloomsResumed;
                Check(Until(()=>courtship.IsBlooming(a),8,a) && courtship.BloomsResumed==resumed+1 && a.Chao.CourtshipReadiness<=held+.01f,
                    $"set-down {n+1}: after recovery the bloom resumes from the remainder, not from 100");
                last=a.Chao.CourtshipReadiness;
            }
            Check(last<before-10 && last<=before,"several pickups never restore the readiness");

            // 3. Expiry while held: no resume after the set-down.
            Reset(a,spotA);a.Chao.CourtshipReadiness=100;Until(()=>courtship.IsBlooming(a),5,a);
            a.Chao.CourtshipReadiness=1.5f;PickUp(a);Run(8,a);
            Check(!a.Chao.CourtshipBlooming && a.Chao.CourtshipReadiness<1,"the period ends in the hands");
            SetDown(a,spotA);Run(6,a);
            Check(!courtship.IsBlooming(a) && !a.Chao.CourtshipBlooming,"a Chao whose period ended while held does not bloom again");

            // 4. Success before expiry: one egg, both readiness spent, flowers cleared.
            Reset(a,spotA);Reset(b,spotB);a.Chao.CourtshipReadiness=b.Chao!.CourtshipReadiness=100;
            bool both=Until(()=>courtship.IsBlooming(a) && courtship.IsBlooming(b),10,a,b);
            Check(both,"two ready Chao bloom side by side"+(both ? "" : $" [{Why(a)}] [{Why(b)}]"));
            int eggs=pet.GardenEggs.Count,laid=courtship.EggsLaid;
            PickUp(b);Run(.3f,a,b);SetDown(b,spotB);
            Check(Until(()=>courtship.HasPair,6,a,b),"a blooming Chao set down next to another starts joint courtship");
            await Shot("courtship-pair",a.Position);
            Check(Until(()=>pet.GardenEggs.Count==eggs+1,6,a,b) && courtship.EggsLaid==laid+1,"the pair lays exactly one egg before expiry");
            Check(a.Chao.CourtshipReadiness==0 && b.Chao.CourtshipReadiness==0 && !a.Chao.CourtshipBlooming && !b.Chao.CourtshipBlooming,"both readiness values are spent by the egg");
            // G.2B: the new egg appears in the Chao Editor snapshot at once, with both parents.
            var laidEgg=pet.GardenEggs.Last();string bridgeDir=Path.Combine(directory,"editor-bridge");
            var editorRoster=new System.Collections.Generic.Dictionary<string,PetState>{["main"]=pet};foreach(var e in pet.GardenEggs)if(e.Chao!=null)editorRoster.TryAdd(e.Id,e.Chao);
            new ChaoEditorBridge(bridgeDir).Poll(editorRoster,true,EditorRhythmContext,ExpressionDiagnostics,CasualSocialDiagnostics,NavigationDiagnostics,CompanionWalkDiagnostics);
            var published=JsonNode.Parse(File.ReadAllText(Path.Combine(bridgeDir,"chao-editor-state.json")))!;
            bool inSlots=published["slots"]!.AsArray().Any(slot=>slot!["Id"]?.GetValue<string>()==laidEgg.Id);
            bool parentKnows=published["chao"]!.AsArray().Any(c=>c!["id"]!.GetValue<string>()==a.Data.Id &&
                c["summary"]!["children"]!.AsArray().Any(child=>child!.GetValue<string>()==laidEgg.Id));
            Check(inSlots && parentKnows && laidEgg.ParentIds!.Contains(a.Data.Id) && laidEgg.ParentIds!.Contains(b.Data.Id),
                "the Chao Editor snapshot lists the new egg and its parents right after breeding");
            Check(Until(()=>!courtship.HasPair,8,a,b),"the celebration ends");
            Run(2,a,b);
            Check(Clean(a) && Clean(b) && pet.GardenEggs.Count==eggs+1,"flowers cleared and no second egg");
            await Shot("courtship-after-egg",a.Position);
            foreach(var e in world.GetChildren().OfType<GardenEgg>().Where(e=>e!=a && e!=b))e.Position=new(40,0,25); // the new egg leaves the stage

            // 5. Interrupted joint courtship: cancelled for both, each keeps its own remainder; no egg.
            Reset(a,spotA);Reset(b,spotB);a.Chao.CourtshipReadiness=b.Chao.CourtshipReadiness=100;
            Until(()=>courtship.IsBlooming(a) && courtship.IsBlooming(b),6,a,b);
            eggs=pet.GardenEggs.Count;int cancelled=courtship.PairsCancelled;
            PickUp(b);Run(.3f,a,b);SetDown(b,spotB);Until(()=>courtship.HasPair,6,a,b);Run(1,a,b);
            float ra=a.Chao.CourtshipReadiness,rb=b.Chao.CourtshipReadiness;
            PickUp(b);Frame(.1f,a,b);
            Check(!courtship.HasPair && courtship.PairsCancelled==cancelled+1 && pet.GardenEggs.Count==eggs,"pickup of one partner cancels the session for both, no egg");
            Run(2,a,b);
            Check(courtship.IsBlooming(a) && a.Chao.CourtshipBlooming && b.Chao.CourtshipBlooming && a.Chao.CourtshipReadiness<ra && b.Chao.CourtshipReadiness<rb &&
                a.Chao.CourtshipReadiness>50 && b.Chao.CourtshipReadiness>50,"each partner keeps its own remainder and countdown");
            SetDown(b,new(23,0,15));Run(2,a,b);
            Check(courtship.IsBlooming(b) && !courtship.HasPair && pet.GardenEggs.Count==eggs,"the set-down partner resumes alone far away; no egg appears");

            // 6. Expiry of only one participant during courtship.
            Reset(a,spotA);Reset(b,spotB);a.Chao.CourtshipReadiness=b.Chao.CourtshipReadiness=100;
            Until(()=>courtship.IsBlooming(a) && courtship.IsBlooming(b),6,a,b);
            a.Chao.CourtshipReadiness=.5f;eggs=pet.GardenEggs.Count;cancelled=courtship.PairsCancelled;
            PickUp(b);Run(.3f,a,b);SetDown(b,spotB);Until(()=>courtship.HasPair,4,a,b);
            Run(3,a,b);
            Check(!courtship.HasPair && courtship.PairsCancelled==cancelled+1 && pet.GardenEggs.Count==eggs && !a.Chao.CourtshipBlooming,"the period of one partner ends: the session is cancelled before the egg");
            Check(b.Chao.CourtshipBlooming && courtship.IsBlooming(b) && !courtship.IsBlooming(a),"the other partner keeps blooming; the expired one stands up");

            // 7. A fruit in the paws when the readiness reaches 100 (the reported white Chao): the meal is in
            // its atomic part, so it finishes through its own executor first; the flowers appear only with
            // free paws (before G.2A the flowers took the body and the fruit stayed in the paws).
            Reset(a,spotA);Reset(b,new(30,0,20));
            var interests=a.Layer.Autonomy.Interests;
            FruitTree StartMeal()
            {
                var f=new FruitTree{IsFeeder=true,SingleUse=true,FruitKind=FruitKinds.Garden};world.AddChild(f);f.Place(a.Position+Vector3.Right*.45f);loose.Add(f);
                a.Chao!.Fullness=20;a.Chao.CourtshipReadiness=0;a.Chao.CourtshipBlooming=false;
                bool eating=false;
                for(int attempt=0;attempt<4 && !eating;attempt++)
                {
                    if(!interests.Busy){a.Layer.YieldBody("check start");a.Position=spotA;f.Place(spotA+Vector3.Right*.45f);interests.BeginSelected(ChaoActivity.Eat,a,a.Chao,new[]{f},Array.Empty<ToyCar>(),_=>true);}
                    eating=Until(()=>interests.HasMeal && f.HeldInPaws && f.Bites>0,8,a);
                }
                Check(eating,$"the Chao eats a fruit on its own (paws hold it)"+(eating ? "" : $" [{interests.LastFailureReason}] [{Why(a)}] food {f.FruitPosition} ground {f.HasFruitOnGround}"));
                return f;
            }
            var food=StartMeal();
            a.Chao.CourtshipReadiness=100;Run(.5f,a);
            Check(interests.HasMeal && !courtship.IsBlooming(a) && !a.Chao.CourtshipBlooming,"readiness 100 mid-meal: no flowers while the paws hold the fruit");
            bool finished=Until(()=>!interests.HasMeal,20,a);
            Check(finished && (!food.HeldInPaws || food.Bites==FruitTree.BiteCount) && !ChaoGrip.Owned(a.Art),
                $"the meal finishes through its own executor and the paws let go (finished {finished}, bites {food.Bites}, held {food.HeldInPaws}, visible {food.Visible}, grip {ChaoGrip.Owned(a.Art)})");
            Check(Until(()=>courtship.IsBlooming(a),6,a) && !ChaoGrip.Owned(a.Art),"the flowers appear only with free paws");
            await Shot("courtship-after-meal",a.Position);
            if(IsInstanceValid(food))food.QueueFree();

            // 8. The player picks the Chao up mid-meal at readiness 100: the shared cancel releases the
            // fruit physically into the world; after the set-down the Chao blooms with free paws.
            Reset(a,spotA);
            food=StartMeal();a.Chao.CourtshipReadiness=100;
            PickUp(a);
            Check(!interests.HasMeal && !food.HeldInPaws && IsInstanceValid(food) && food.Bites<FruitTree.BiteCount && !ChaoGrip.Owned(a.Art),
                "pickup mid-meal: the shared cancel releases the fruit (not deleted, not attached)");
            Run(3,a);
            Check(food.HasFruitOnGround && food.Visible && food.FruitPosition.Y<player.Position.Y+.6f,
                $"the released fruit lies physically in the world (at {food.FruitPosition}, on ground {food.HasFruitOnGround})");
            SetDown(a,spotA);
            Check(Until(()=>courtship.IsBlooming(a),8,a) && !ChaoGrip.Owned(a.Art),"after the set-down the ready Chao blooms with free paws");
            if(IsInstanceValid(food))food.QueueFree();

            // 9. A toy or instrument played on its own: finished and put down by its own executor first.
            Reset(a,spotA);
            a.Chao.Fun=20;
            var toys=LiveGardenToys().Where(t=>t is not BuildingBlocks).ToArray();
            ToyCar? toy=null;
            foreach(var t in toys.OrderBy(t=>t.ItemName=="Rattle" ? 0 : 1))
            {
                var keep=t.Position;t.Position=a.Position+Vector3.Right*.6f;
                if(t.Available(a,a.Chao)){toy=t;break;}
                t.Position=keep;
            }
            GD.Print("COURTSHIP_LIFECYCLE toys: "+string.Join(",",toys.Select(t=>t.ItemName))+" -> "+(toy?.ItemName ?? "none"));
            if(toy!=null)
            {
                bool playing=false;
                for(int attempt=0;attempt<4 && !playing;attempt++)
                {
                    if(!interests.Busy){a.Layer.YieldBody("check start");a.Position=spotA;toy.Position=spotA+Vector3.Right*.6f;interests.BeginSelected(ChaoActivity.Play,a,a.Chao,Array.Empty<FruitTree>(),new[]{toy},_=>true);}
                    playing=Until(()=>toy.PlayedBy(a),10,a);
                }
                Check(playing,$"the Chao plays with {toy.ItemName} on its own"+(playing ? "" : $" [{interests.LastFailureReason}] [{Why(a)}]"));
                a.Chao.CourtshipReadiness=100;Run(.5f,a);
                Check(toy.PlayedBy(a) && !courtship.IsBlooming(a),$"readiness 100 during play: no flowers while {toy.ItemName} owns the paws");
                bool put=Until(()=>!toy.PlayedBy(a) && !toy.PhysicallyHeldBy(a),60,a);
                Check(put && IsInstanceValid(toy) && toy.Visible,$"{toy.ItemName} is put back into the world by its own executor"+(put ? "" : $" [{Why(a)}]"));
                Check(Until(()=>courtship.IsBlooming(a),6,a) && !ChaoGrip.Owned(a.Art),"the flowers appear after the toy is put down, paws free");
                // An instrument (or the same toy) in the paws when the player picks the ready Chao up.
                Reset(a,spotA);a.Chao.Fun=20;
                var instrument=toys.Where(t=>t.IsInstrument).Append(toy).FirstOrDefault(t=>{t.Position=a.Position+Vector3.Right*.6f;return t.Available(a,a.Chao);});
                if(instrument==null)throw new Exception("No instrument or toy available for the pickup scenario");
                bool music=false;
                for(int attempt=0;attempt<4 && !music;attempt++)
                {
                    if(!interests.Busy){a.Layer.YieldBody("check start");a.Position=spotA;instrument.Position=spotA+Vector3.Right*.6f;interests.BeginSelected(ChaoActivity.Play,a,a.Chao,Array.Empty<FruitTree>(),new[]{instrument},_=>true);}
                    music=Until(()=>instrument.PlayedBy(a),10,a);
                }
                Check(music,$"the Chao plays {instrument.ItemName} on its own");
                a.Chao.CourtshipReadiness=100;PickUp(a);Run(1,a);
                Check(!instrument.PlayedBy(a) && !instrument.PhysicallyHeldBy(a) && instrument.Visible && !ChaoGrip.Owned(a.Art),$"pickup during play: {instrument.ItemName} is placed in the world by the shared cancel");
                SetDown(a,spotA);
                Check(Until(()=>courtship.IsBlooming(a),8,a),"after the set-down the ready Chao blooms");
            }
            else throw new Exception("No toy or instrument could be played in this profile: "+string.Join(",",toys.Select(t=>t.ItemName)));

            // 9b. Sleep: a sleeping Chao never blooms; it blooms after it wakes up on its own terms.
            Reset(a,spotA);a.Chao!.Energy=10;a.Layer.Asleep=true;a.Chao.CourtshipReadiness=100;Run(3,a);
            Check(a.Layer.Asleep && !courtship.IsBlooming(a) && !a.Chao.CourtshipBlooming,"a sleeping Chao does not bloom and is not woken by courtship");
            a.Layer.Asleep=false;a.Chao.Energy=95;
            Check(Until(()=>courtship.IsBlooming(a),10,a),"after waking up the ready Chao blooms"+(courtship.IsBlooming(a) ? "" : $" [{Why(a)}]"));

            // 10. Age: an egg or a cocoon never blooms; readiness does not accumulate.
            var egg=new PetState{IsEgg=true,CourtshipReadiness=100};
            Check(!egg.BeginCourtshipBloom() && egg.CourtshipPhase=="Not eligible","an egg cannot bloom");
            Reset(a,spotA);
            Check(courtship.Step(a,a.Art,egg,a.Data.Color,world,.1f)==CourtshipStep.Inactive && !courtship.IsBlooming(a),"the courtship executor refuses an ineligible Chao");
            var before0=egg.CourtshipReadiness;egg.CourtshipReadiness=0;var eggContext=new ChaoSimulationContext("check: egg",ChaoRestContext.Garden);eggContext.BeginStep();egg.Physiology.Step(eggContext,60);
            Check(egg.CourtshipReadiness==0 && before0==100,"an egg does not accumulate readiness");

            // 11. Save and reload during the readiness period; legacy bloom migration.
            Reset(a,spotA);a.Chao!.CourtshipReadiness=100;Until(()=>courtship.IsBlooming(a),5,a);Run(30,a);
            float saved=a.Chao.CourtshipReadiness;Save();
            var loaded=SaveStore.Load(savePath,out _).GardenEggs.Single(e=>e.Id==a.Data.Id).Chao!;
            Check(loaded.CourtshipBlooming && Mathf.Abs(loaded.CourtshipReadiness-saved)<.01f,"save/load keeps the bloom state and its remainder");
            var json=JsonNode.Parse(File.ReadAllText(savePath))!.AsObject();
            json["CourtshipReadiness"]=100;json["BloomRemaining"]=150;json.Remove("CourtshipBlooming");
            string legacy=Path.Combine(directory,"legacy-bloom.json");File.WriteAllText(legacy,json.ToJsonString());
            var migrated=SaveStore.Load(legacy,out _);
            Check(migrated.CourtshipBlooming && Mathf.Abs(migrated.CourtshipReadiness-50)<.01f && migrated.BloomRemaining==0,"a legacy 150 s bloom migrates to blooming at 50 on the one scale");

            // 12. Location change while held: the flowers leave with the area, the countdown continues.
            float away=a.Chao.CourtshipReadiness;PickUp(a);courtship.Clear();
            var elsewhere=new ChaoSimulationContext("check: other location",ChaoRestContext.Garden);
            for(int i=0;i<30;i++){elsewhere.BeginStep();a.Chao.Physiology.Step(elsewhere,1);}
            Check(a.Chao.CourtshipBlooming && Mathf.Abs(away-a.Chao.CourtshipReadiness-10)<.2f,"elsewhere the countdown follows that location's time");
            SetDown(a,spotA);
            Check(Until(()=>courtship.IsBlooming(a),8,a) && a.Chao.CourtshipReadiness<away-9,"back in the garden the bloom resumes from the remainder");

            // 13. Invariants.
            Reset(a,spotA);Reset(b,spotB);Run(2,a,b);
            Check(courtship.ActiveBlooms==0 && !courtship.HasPair && Clean(a) && Clean(b),"no orphan flowers, pairs or grips after the scenarios");
            Check(Reservations.ActiveFor(a.Data.Id)<=1 && Reservations.ActiveFor(b.Data.Id)<=1,"no orphan reservations");
            File.WriteAllText(Path.Combine(directory,"courtship-lifecycle.json"),JsonSerializer.Serialize(new{passed=true,checks,log,
                courtship.BloomsStarted,courtship.BloomsResumed,courtship.BloomsExpired,courtship.PairsStarted,courtship.PairsCancelled,courtship.EggsLaid,courtship.Yields},new JsonSerializerOptions{WriteIndented=true}));
            GD.Print($"COURTSHIP_LIFECYCLE_OK checks={checks}");GetTree().Quit();
        }
        catch(Exception e){GD.PushError("COURTSHIP_LIFECYCLE_FAILED: "+e);GetTree().Quit(1);}
    }
}
