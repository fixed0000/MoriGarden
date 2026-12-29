using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// --social-memory-check (U.7): the shared social and memory contract through the real adapters of
// Mori, a garden resident and expedition companions. Scenarios: introduction; pair walk in the garden
// and on an expedition; rest side by side (garden and expedition); a refused invitation; the partner
// picked up mid-action (garden and expedition); leaving the zone; the end of the trip; a fall from a
// ledge (all three roles); a flight from the balcony (Mori and a resident); a repeated callback of the
// same event. For every scenario the memory records and relationship changes are compared by role.
// A generated in-memory profile in MORI_TEST_DIRECTORY only.
public partial class GardenGame
{
    private bool socialMemoryStarted;
    private int socialMemoryFrames;
    private void RunSocialMemoryChecks(){if(socialMemoryStarted || ++socialMemoryFrames<3)return;socialMemoryStarted=true;CheckSocialMemory();}

    private static string MemorySignature(TamagochiMemoryEvent e,bool withArea=true)=>
        $"{e.Kind}|{e.Source}|{(withArea ? e.Area : "*")}|{e.Valence:0.###}|{e.Importance:0.###}|{e.Occurrences}";
    private static string[] NewRecords(PetState s,int before,bool withArea=true)=>
        s.History.Events.Skip(before).Select(e=>MemorySignature(e,withArea)).ToArray();

    private async void CheckSocialMemory()
    {
        try
        {
            SetPhysicsProcess(false);GD.Seed(7707);
            GetWindow().Title="MoriGarden — GENERATED SOCIAL MEMORY TEST";
            string directory=Path.GetDirectoryName(savePath)!;Directory.CreateDirectory(directory);
            var failures=new List<string>();var report=new List<object>();
            void Check(bool ok,string text){GD.Print($"SOCIAL_MEMORY: {(ok ? "PASS" : "FAIL")} {text}");if(!ok)failures.Add(text);}
            const float dt=1f/60;
            PetState State(string name)=>new(){Name=name,Fullness=80,Energy=80,Fun=20,Joy=70,SocialNeed=90,Run=180,Sociability=90,Dexterous=true,
                ActivityPreference=5,Personality=new(),PersonalitySchemaVersion=1};
            TamagochiIntroductions.Candidate[] actors=Array.Empty<TamagochiIntroductions.Candidate>();
            async Task Fixture(bool known=true)
            {
                CancelSharedSessions("Fixture reset");casualSocial.Cancel();introductions.Cancel();ballGame.Cancel();musicGroup.Cancel();moriPillar.Cancel();
                pet=State("Mori");pet.GardenEggs.Clear();
                pet.GardenEggs.Add(new(){Id="sm-bea",Hatched=true,Color="White",X=21.3f,Z=14,Tamagochi=State("Bea")});
                pet.GardenEggs.Add(new(){Id="sm-cid",Hatched=true,Color="Black",X=26,Z=18,Tamagochi=State("Cid")});
                petZone=GardenZone.Garden;carrying=false;heldEgg=null;callTime=0;mainActivity=null;sleeping=false;moriInFlight=false;
                SwitchZone(GardenZone.Garden,restoring:true);
                friend.Position=new(20,0,14);friend.Rotation=new(0,Mathf.Pi/2,0);friend.Visible=true;player.Position=new(40,0,30);tamagochiMotion.Reset();tamagochiMotion.StopCliffRoute();
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                actors=BallParticipants().OrderBy(c=>c.Id=="main" ? 0 : c.Id=="sm-bea" ? 1 : 2).ToArray();
                if(actors.Length!=3)throw new Exception("Fixture did not bind three actual Tamagochi");
                foreach(var c in actors){AdapterFor(c.Actor).Begin(0,c.Pet,ActivityContext,false,false,false,false);AdapterFor(c.Actor).Coordinator.Suspend("");ImportedTamagochi.ClearActionPause(c.Art);}
                if(known)
                    for(int i=0;i<3;i++)for(int j=i+1;j<3;j++)
                    {var l=pet.SocialLink(actors[i].Id,actors[j].Id,true)!;l.Met=l.Introduced=true;l.SetScoreFrom(actors[i].Id,0);l.SetScoreFrom(actors[j].Id,0);}
            }
            TamagochiMotion Motion(TamagochiIntroductions.Candidate c)=>c.Actor is GardenEgg egg ? egg.Motion : tamagochiMotion;
            TamagochiAction? Last(TamagochiIntroductions.Candidate c)=>IndividualActionFor(c.Actor)?.Lifecycle.Last;
            void Step(float d)
            {
                pet.GardenSeconds+=d;StepMoriPhysiology(d);
                introductions.Advance(d,pet,SocialCandidates,()=>{},allowStart:false);
                casualSocial.Advance(d,pet,c=>CasualReady(c,continuing:true));
                companionWalk.Advance(d,pet,c=>CasualReady(c,continuing:true));
                sharedRest.Advance(d,pet,c=>CasualReady(c,continuing:true));
                SharedSessions.Tick();
                UpdateEggs(d);MoveFriend(d);
            }
            (int Mori,int Bea) Counts()=>(actors[0].Pet.History.Events.Count,actors[1].Pet.History.Events.Count);
            TamagochiSocialEntry? Journal(TamagochiIntroductions.Candidate c)=>c.Pet.SocialSelection.Journal.LastOrDefault();
            int Direction(string from,string to)=>pet.SocialLink(from,to)?.ScoreFrom(from) ?? 0;

            // ---- 1. Introduction: one acquaintance, the same record on both sides; a repeated callback is ignored.
            {
                await Fixture(known:false);var bea=actors[1];var counts=Counts();
                Check(introductions.TryStart(pet,actors[0],bea),"introduction starts between Mori and a resident (strangers)");
                var session=SharedSessions.For("main");
                for(int f=0;f<6000 && introductions.Active;f++)Step(.02f);
                var link=pet.SocialLink("main","sm-bea");
                string[] mori=NewRecords(pet,counts.Mori),resident=NewRecords(bea.Pet,counts.Bea);
                Check(link is {Met:true,Introduced:true} && mori.Length==1 && mori.SequenceEqual(resident) && mori[0].StartsWith("Introduction|introduction|"),
                    $"introduction: one Introduction record on each side, identical ({string.Join(",",mori)} | {string.Join(",",resident)})");
                int expected=4+(pet.Sociability+bea.Pet.Sociability)/38;
                Check(Direction("main","sm-bea")==expected && Direction("sm-bea","main")==expected,$"introduction: the U.2 relationship value (+{expected}) in both directions");
                bool repeated=session!=null && TamagochiSocial.Introduce(pet,"main",pet,"sm-bea",bea.Pet,"introduction-"+session.Id);
                Check(!repeated && pet.History.Events.Count==counts.Mori+1 && Direction("main","sm-bea")==expected,"a repeated introduction callback changes nothing");
                Check(Journal(actors[0])?.Kind=="Met" && Journal(bea)?.Kind=="Met","both journals show the acquaintance");
                report.Add(new{scenario="introduction",mori,resident,relationship=new{forward=Direction("main","sm-bea"),reverse=Direction("sm-bea","main")}});
            }

            // ---- 2. Garden pair walk: completed, partner recency only (no memory/relationship value).
            {
                await Fixture();var bea=actors[1];bea.Actor.Position=new(20,0,15.3f);bea.Actor.Rotation=friend.Rotation;
                var counts=Counts();int forward=Direction("main","sm-bea"),reverse=Direction("sm-bea","main");
                // The walk's own executor drives both walkers (as in --companion-walk-check), to a checked open target.
                Check(companionWalk.TryStart(pet,actors[0],bea,Motion(actors[0]),Motion(bea),CasualReady(actors[0],initiator:true),CasualReady(bea),new Vector3(24,0,14)),"garden pair walk starts");
                PauseForSocial(actors[0]);PauseForSocial(bea);
                for(int f=0;f<1200 && companionWalk.Active;f++){pet.GardenSeconds+=.05f;companionWalk.Advance(.05f,pet,c=>CasualReady(c,continuing:true));ResolveTamagochiContacts();SharedSessions.Tick();}
                bool success=Last(actors[0])?.Outcome==TamagochiActionOutcome.Success && Last(bea)?.Outcome==TamagochiActionOutcome.Success;
                Check(success,$"garden walk completed ({Last(actors[0])?.Outcome}/{Last(bea)?.Outcome}: {Last(actors[0])?.EndReason})");
                Check(Counts()==counts && Direction("main","sm-bea")==forward && Direction("sm-bea","main")==reverse &&
                    pet.SocialSelection.LastCompletedPartner=="sm-bea" && bea.Pet.SocialSelection.LastCompletedPartner=="main" &&
                    Journal(actors[0]) is {Kind:"Together",Activity:"CompanionWalk"} && Journal(bea) is {Kind:"Together",Activity:"CompanionWalk"},
                    "garden walk: no memory or relationship value, the same partner recency and journal entry on both sides");
                report.Add(new{scenario="garden-walk",success,mori=NewRecords(pet,counts.Mori),resident=NewRecords(bea.Pet,counts.Bea)});
            }

            // ---- 3. Garden rest side by side: one SharedRest record on each side; repeated callback ignored.
            string gardenRest="";
            {
                await Fixture();var bea=actors[1];bea.Actor.Position=new(21.4f,0,14);var counts=Counts();
                Check(sharedRest.TryStart(pet,bea,actors[0],Motion(bea),Motion(actors[0]),true,true),"garden shared rest starts (resident invites Mori)");
                var session=SharedSessions.For("main");
                for(int f=0;f<9000 && sharedRest.Active;f++)Step(.02f);
                string[] mori=NewRecords(pet,counts.Mori),resident=NewRecords(bea.Pet,counts.Bea);
                // U.4 rule kept: the garden rest break changes no memory or relationship, only partner recency.
                Check(mori.Length==0 && resident.Length==0 && pet.SocialSelection.LastCompletedPartner=="sm-bea" && bea.Pet.SocialSelection.LastCompletedPartner=="main" &&
                    Journal(actors[0]) is {Kind:"Together",Activity:"RestBreak"} && Journal(bea) is {Kind:"Together",Activity:"RestBreak"},
                    $"garden rest break: no memory on either side (U.4), the same recency and journal entry ({string.Join(",",mori)} | {string.Join(",",resident)})");
                gardenRest="RestBreak";
                int dup=pet.SocialDuplicates;
                bool repeated=session!=null && TamagochiSocial.SpentTimeTogether(pet,TamagochiSocialActivity.RestBreak,new[]{("sm-bea",bea.Pet),("main",pet)},"rest-garden","garden","rest-"+session.Id);
                if(session!=null)SharedSessions.Ended(session);
                Check(!repeated && pet.SocialDuplicates==dup+1 && NewRecords(pet,counts.Mori).SequenceEqual(mori),"a repeated completion callback of the rest changes nothing (counted as a duplicate)");
                report.Add(new{scenario="garden-rest",mori,resident});
            }

            // ---- 4. Refused invitation: the same journal entry for both, no memory, no relationship change.
            {
                await Fixture();var bea=actors[1];bea.Pet.Energy=40;var counts=Counts();int forward=Direction("main","sm-bea");
                var permission=RequestSocial(actors[0],bea);
                Check(permission==null && Journal(actors[0]) is {Kind:"Refused"} a && Journal(bea) is {Kind:"Refused"} b && a.Detail==b.Detail &&
                    pet.SocialSelection.LastRefusal.Contains("sm-bea") && Counts()==counts && Direction("main","sm-bea")==forward,
                    $"a refused invitation is the same journal entry on both sides ({Journal(actors[0])?.Detail}), with no memory or value change");
                report.Add(new{scenario="refusal",reason=Journal(actors[0])?.Detail});
            }

            // ---- 5. Partner picked up mid-walk: both see the same interruption, nobody remembers a walk.
            {
                await Fixture();var bea=actors[1];var counts=Counts();
                Check(companionWalk.TryStart(pet,actors[0],bea,Motion(actors[0]),Motion(bea),CasualReady(actors[0],initiator:true),CasualReady(bea)),"walk for the pickup scenario starts");
                for(int f=0;f<30;f++)Step(.02f);
                player.Position=friend.Position+Vector3.Back*.6f;Interact();
                Check(carrying && Journal(actors[0]) is {Kind:"Interrupted"} a && Journal(bea) is {Kind:"Interrupted"} b && a.Detail==b.Detail && a.Detail.Contains("Picked up") &&
                    Counts()==counts && pet.SocialSelection.LastCompletedPartner!="sm-bea",
                    $"pickup mid-walk: one interruption for both ({Journal(actors[0])?.Detail}), no memory, no completion");
                carrying=false;
            }

            // ---- 6. Leaving the zone during a rest.
            {
                await Fixture();var bea=actors[1];bea.Actor.Position=new(21.4f,0,14);var counts=Counts();
                Check(sharedRest.TryStart(pet,bea,actors[0],Motion(bea),Motion(actors[0]),true,true),"rest for the zone scenario starts");
                for(int f=0;f<30;f++)Step(.02f);
                SwitchZone(GardenZone.CoastalCove,restoring:true);
                Check(Journal(actors[0]) is {Kind:"Interrupted"} a && Journal(bea) is {Kind:"Interrupted"} b && a.Detail==b.Detail && a.Detail.Contains("Zone") && Counts()==counts,
                    $"leaving the zone: one interruption for both ({Journal(actors[0])?.Detail}), no SharedRest memory");
            }

            // ---- 7. A fall from a ledge: Mori and a resident (the companion follows on the expedition).
            var falls=new Dictionary<string,string[]>();
            {
                await Fixture();var bea=(GardenEgg)actors[1].Actor;var beaState=bea.Tamagochi!;
                foreach(var e in GardenResidents.Where(e=>e!=bea))e.Position=new(60,0,40);
                int moriBefore=pet.History.Events.Count;moriInFlight=false;sleeping=false;tamagochiMotion.Reset();
                friend.Position=new(8,2.5f,0);friend.ResetPhysicsInterpolation();int upsets=moriImpact.Upsets;
                for(int i=0;i<240 && moriImpact.Upsets==upsets;i++)MoveFriend(dt);
                int beaBefore=beaState.History.Events.Count;bea.ClearUpset();
                bea.Position=new(8,2.5f,0);bea.ResetPhysicsInterpolation();upsets=bea.Impact.Upsets;
                for(int i=0;i<240 && bea.Impact.Upsets==upsets;i++)bea.Advance(dt);
                falls["Mori"]=NewRecords(pet,moriBefore);falls["Resident"]=NewRecords(beaState,beaBefore);
                Check(falls["Mori"].Length==1 && falls["Mori"].SequenceEqual(falls["Resident"]) && falls["Mori"][0].StartsWith("Unpleasant|hard-landing|") &&
                    pet.History.Events.Last().Place!=null && beaState.History.Events.Last().Place!=null,
                    $"fall from a ledge: Mori and the resident get the same placed record ({string.Join(",",falls["Mori"])} | {string.Join(",",falls["Resident"])})");
            }

            // ---- 8. Flight from the balcony: Mori and a resident remember the perch they flew from.
            var flights=new Dictionary<string,string[]>();
            {
                var summit=new PerchPlan(PerchKind.Balcony,-1,"social-memory");var start=new Vector3(4,0,-7.5f);
                async Task<string[]> Fly(string name,CharacterBody3D body,TamagochiMotion motion,TamagochiPillarVisit perch,PetState state,Action step)
                {
                    SetAbility(state,"Power",330);SetAbility(state,"Fly",450);
                    body.Position=start;body.Rotation=Vector3.Zero;body.ResetPhysicsInterpolation();motion.Reset();
                    int before=state.History.Events.Count;
                    perch.Begin(body,state,motion,summit,()=>0f);bool started=false;
                    for(int f=0;f<60*200;f++)
                    {
                        step();
                        if(motion.OnCliffRoute || perch.Active)started=true;
                        if(started && !motion.OnCliffRoute && !perch.Active && !perch.RouteRequested && !motion.Airborne)break;
                        if(f%600==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    }
                    var records=NewRecords(state,before);
                    report.Add(new{scenario="balcony-flight",role=name,flew=perch.Flew,end=perch.LastEnd,records});
                    return records;
                }
                await Fixture();foreach(var e in GardenResidents)e.Position=new(60,0,40);
                MainActivity.Reset();MainActivity.Begin(0,pet,ActivityContext,false,false,false,false);
                void Leisure(){if(!MainActivity.Allows(TamagochiActivity.Leisure))MainActivity.Coordinator.Adopt(TamagochiActivity.Leisure,"social memory check",ActivityInterruptibility.LongOptional);}
                Leisure();
                flights["Mori"]=await Fly("Mori",friend,tamagochiMotion,moriPillar,pet,()=>{if(!tamagochiMotion.OnCliffRoute && !moriPillar.Active)Leisure();MoveFriend(dt);});
                await Fixture();friend.Position=new(30,0,25);
                var egg=(GardenEgg)actors[1].Actor;var st=egg.Tamagochi!;foreach(var e in GardenResidents.Where(e=>e!=egg))e.Position=new(60,0,40);
                egg.Perch.Cancel();egg.ActivityAdapter.Reset();egg.ActivityAdapter.Begin(0,st,ActivityContext,false,false,false,false);
                egg.ActivityAdapter.Coordinator.Adopt(TamagochiActivity.Leisure,"social memory check",ActivityInterruptibility.LongOptional);
                flights["Resident"]=await Fly("Resident",egg,egg.Motion,egg.Perch,st,()=>{egg.PrepareActivityFrame(dt);egg.Advance(dt,FruitSlots(),null,null,null,null,null,Enumerable.Empty<ToyCar>());});
                bool excursion(string[] r)=>r.Any(x=>x.StartsWith("Pleasant|perch-rocks|"));
                Check(excursion(flights["Mori"]) && flights["Mori"].SequenceEqual(flights["Resident"]),
                    $"flight from the balcony: the same perch experience for Mori and the resident ({string.Join(",",flights["Mori"])} | {string.Join(",",flights["Resident"])})");
                Check(st.History.ObjectBias("perch-rocks",TamagochiPerchChoice.ExperienceArea(st))>0,"the remembered excursion raises that perch's experience factor");
            }

            // ---- 9. Expedition: two companions; walk, rest, pickup mid-rest, a fall and the end of the trip.
            {
                await Fixture();
                pet.GardenEggs.Add(new(){Id="sm-dot",Hatched=true,Color="Yellow",X=-12,Z=16,Tamagochi=State("Dot")});
                pet.GardenEggs.Add(new(){Id="sm-eli",Hatched=true,Color="Green",X=-14,Z=16,Tamagochi=State("Eli")});
                {var l=pet.SocialLink("sm-dot","sm-eli",true)!;l.Met=l.Introduced=true;l.SetScoreFrom("sm-dot",0);l.SetScoreFrom("sm-eli",0);}
                pet.Expedition.LastTeamIds=new(){"sm-dot","sm-eli"};
                travel.ExpeditionArea=WorldCatalog.Meadow;carrying=false;
                SwitchZone(GardenZone.Expedition,restoring:true);
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                var team=expeditionTeam!;var nav=team.Navigation;
                var a=team.Members.Single(m=>m.Pet.Id=="sm-dot");var b=team.Members.Single(m=>m.Pet.Id=="sm-eli");
                Vector3? spot=null;
                for(float x=-20;x<40 && spot==null;x+=1)for(float z=-20;z<40 && spot==null;z+=1)
                {var p=new Vector3(x,nav.Height(x,z),z);var q=nav.Nearest(p+Vector3.Right*1.2f);if(nav.Safe(p) && nav.Safe(q) && !WindfallMeadow.Water.Contains(p) && !WindfallMeadow.Water.Contains(q))spot=p;}
                if(spot is not {} ground)throw new Exception("no safe dry ground for the expedition scenarios");
                var beside=nav.Nearest(ground+Vector3.Right*1.2f);var observer=ground+new Vector3(2,0,2);
                team.Command("Wait",observer);
                void Place(){foreach(var (m,p) in new[]{(a,ground),(b,beside)}){m.Body.Position=p;m.Body.ResetPhysicsInterpolation();m.Partner=null;m.Pet.State.Energy=80;m.Pet.State.Fullness=80;}}
                TamagochiSharedAction? Pair(string type,ExpeditionIntent intent,float seconds)
                {
                    Place();a.SetIntent(intent,ground,seconds,true);b.SetIntent(intent,beside,seconds,true);a.Partner=b;b.Partner=a;
                    team.StartPairForCheck(a,b,type);return team.Shared.For(a.Pet.Id);
                }
                async Task Run(TamagochiSharedAction? session,int frames)
                {for(int f=0;f<frames && session!=null && team.Shared.Active.Contains(session);f++){team.Step(dt,observer,camera);if(f%300==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}}
                (int A,int B) TripCounts()=>(a.Pet.State.History.Events.Count,b.Pet.State.History.Events.Count);
                TamagochiSocialEntry? J(ExpeditionCompanion m)=>m.Pet.State.SocialSelection.Journal.LastOrDefault();

                // A companion's fall: the same record as Mori's and the resident's.
                {
                    var s=a.Pet.State;int before=s.History.Events.Count;
                    a.SetIntent(ExpeditionIntent.Observe,ground,8);a.Body.Position=ground+Vector3.Up*2.6f;a.Body.ResetPhysicsInterpolation();
                    int upsets=a.Impact.Upsets;
                    for(int i=0;i<240 && a.Impact.Upsets==upsets;i++){team.Physiology.BeginStep();a.Step(dt,nav,camera,player.Position);}
                    falls["Companion"]=NewRecords(s,before);
                    string Shape(string[] r)=>string.Join(",",r.Select(x=>x.Split('|') is var p ? $"{p[0]}|{p[1]}|{p[3]}|{p[4]}" : x));
                    Check(falls["Companion"].Length==1 && Shape(falls["Companion"])==Shape(falls["Mori"]) && s.History.Events.Last().Place!=null,
                        $"a companion's fall leaves the same record as Mori's and the resident's ({string.Join(",",falls["Companion"])}; upsets {a.Impact.Upsets-upsets}, {a.Impact.LastSource}, y {a.Body.Position.Y:0.00}, held {a.Held}, area '{s.History.LastArea}')");
                }
                // Rest side by side until its period elapses: SharedRest for both, the same record as in the garden.
                {
                    var counts=TripCounts();var session=Pair("ExpeditionSharedRest",ExpeditionIntent.Rest,14);
                    Check(session!=null,$"expedition rest pair starts ({team.Shared.LastRefusal})");
                    await Run(session,60*40);
                    string[] ra=NewRecords(a.Pet.State,counts.A,false),rb=NewRecords(b.Pet.State,counts.B,false);
                    var restA=ra.Where(r=>r.StartsWith("SharedRest|")).ToArray();var restB=rb.Where(r=>r.StartsWith("SharedRest|")).ToArray();
                    Check(session?.CompletedTogether==true && restA.Length==1 && restA.SequenceEqual(restB) && restA[0].StartsWith("SharedRest|rest-") && restA[0].EndsWith("|0.6|0.65|1"),
                        $"expedition rest side by side: one identical SharedRest record per companion, written once at the natural end ({string.Join(",",restA)} | {string.Join(",",restB)}; garden: {gardenRest})");
                    report.Add(new{scenario="expedition-rest",a=ra,b=rb,outcome=session?.Outcome?.ToString()});
                }
                // Walk together: completed walk is partner recency only, as in the garden.
                {
                    var counts=TripCounts();a.Pet.State.SocialSelection.LastCompletedPartner=b.Pet.State.SocialSelection.LastCompletedPartner=null;
                    var session=Pair("ExpeditionSocial",ExpeditionIntent.Social,6);
                    await Run(session,60*90);
                    Check(session?.CompletedTogether==true && a.Pet.State.SocialSelection.LastCompletedPartner=="sm-eli" && b.Pet.State.SocialSelection.LastCompletedPartner=="sm-dot" &&
                        !NewRecords(a.Pet.State,counts.A).Any(r=>r.StartsWith("SharedRest") || r.StartsWith("Pleasant|walk")) && J(a)?.Activity=="CompanionWalk" && J(b)?.Activity=="CompanionWalk" && J(a)?.Kind==J(b)?.Kind,
                        $"expedition walk: the garden walk contract (recency, no memory value; journal {J(a)?.Kind}/{J(b)?.Kind}: {J(a)?.Detail})");
                }
                // Partner picked up mid-rest: the same interruption for both, no SharedRest.
                {
                    var counts=TripCounts();var session=Pair("ExpeditionSharedRest",ExpeditionIntent.Rest,14);
                    for(int f=0;f<60*8;f++)team.Step(dt,observer,camera);
                    team.Hold(b);await Run(session,60*30);
                    Check(J(a) is {Kind:"Interrupted"} x && J(b) is {Kind:"Interrupted"} y && x.Detail==y.Detail &&
                        !NewRecords(a.Pet.State,counts.A).Any(r=>r.StartsWith("SharedRest")) && !NewRecords(b.Pet.State,counts.B).Any(r=>r.StartsWith("SharedRest")),
                        $"pickup mid-rest on the expedition: one interruption for both ({J(a)?.Detail}), no shared memory");
                    b.EndHeld(b.Body.Position);
                }
                // End of the trip during a walk.
                {
                    var counts=TripCounts();var session=Pair("ExpeditionSocial",ExpeditionIntent.Social,30);
                    for(int f=0;f<60;f++)team.Step(dt,observer,camera);
                    team.End("Trip ended");
                    Check(J(a) is {Kind:"Interrupted"} x && J(b) is {Kind:"Interrupted"} y && x.Detail==y.Detail && TripCounts()==counts,
                        $"the end of the trip ends the walk the same way for both ({J(a)?.Detail}), no memory");
                }
                petZone=GardenZone.Garden;SwitchZone(GardenZone.Garden,restoring:true);
            }

            File.WriteAllText(Path.Combine(directory,"social-memory-check.json"),JsonSerializer.Serialize(new{passed=failures.Count==0,failures,falls,flights,report},
                new JsonSerializerOptions{WriteIndented=true}));
            if(failures.Count>0){GD.PushError("SOCIAL_MEMORY_FAILED: "+string.Join(" | ",failures));GetTree().Quit(1);return;}
            GD.Print("SOCIAL_MEMORY_OK: introduction, garden and expedition walk and rest, refusal, pickup, zone, end of trip, falls of three roles, balcony flight, repeated callbacks");
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError("SOCIAL_MEMORY_FAILED: "+error);GetTree().Quit(1);}
    }
}
