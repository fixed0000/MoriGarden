using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace Mori;

// U.4.4 live scenarios: shared sessions over the real executors, Mori and residents,
// on a generated in-memory profile (never a player save).
public partial class GardenGame
{
    private bool sharedActionCheckStarted;
    private int sharedActionCheckFrames;
    private void RunSharedActionChecks()
    {if(sharedActionCheckStarted || ++sharedActionCheckFrames<3)return;sharedActionCheckStarted=true;CheckSharedActionScene();}
    private async void CheckSharedActionScene()
    {
        try
        {
            SetPhysicsProcess(false);GD.Seed(4404);Directory.CreateDirectory(Path.GetDirectoryName(savePath)!);
            GetWindow().Title="MoriGarden — GENERATED SHARED ACTION TEST";
            TamagochiIntroductions.Candidate[] actors=Array.Empty<TamagochiIntroductions.Candidate>();
            int checks=0;var report=new List<object>();
            void Check(bool ok,string text){if(!ok)throw new Exception(text);checks++;GD.Print("SHARED_ACTIONS: "+text);}
            PetState State(string name)=>new(){Name=name,Fullness=80,Energy=80,Fun=20,Joy=70,SocialNeed=90,Run=180,Sociability=90,Dexterous=true,ActivityPreference=5,Personality=new(),PersonalitySchemaVersion=1};
            async Task Fixture()
            {
                CancelSharedSessions("Fixture reset");
                foreach(var toy in world.GetChildren().OfType<ToyCar>().Where(t=>t.Name.ToString().StartsWith("SharedCheck")).ToArray())toy.Free();
                pet=State("Mori");pet.GardenEggs.Clear();
                pet.GardenEggs.Add(new(){Id="shared-b",Hatched=true,Color="White",X=21.3f,Z=14,Tamagochi=State("Bea")});
                pet.GardenEggs.Add(new(){Id="shared-c",Hatched=true,Color="Black",X=26,Z=18,Tamagochi=State("Cid")});
                petZone=GardenZone.Garden;carrying=false;heldEgg=null;callTime=0;mainActivity=null;SwitchZone(GardenZone.Garden,restoring:true);
                friend.Position=new(20,0,14);friend.Rotation=new(0,Mathf.Pi/2,0);friend.Visible=true;player.Position=new(40,0,30);tamagochiMotion.Reset();
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                actors=BallParticipants().OrderBy(c=>c.Id=="main" ? 0 : c.Id=="shared-b" ? 1 : 2).ToArray();
                if(actors.Length!=3)throw new Exception("Fixture did not bind three actual Tamagochi");
                foreach(var c in actors){AdapterFor(c.Actor).Begin(0,c.Pet,ActivityContext,false,false,false,false);AdapterFor(c.Actor).Coordinator.Suspend("");ImportedTamagochi.ClearActionPause(c.Art);}
                for(int i=0;i<3;i++)for(int j=i+1;j<3;j++)
                {var l=pet.SocialLink(actors[i].Id,actors[j].Id,true)!;l.Met=l.Introduced=true;l.SetScoreFrom(actors[i].Id,0);l.SetScoreFrom(actors[j].Id,0);}
            }
            TamagochiAction? Current(TamagochiIntroductions.Candidate c)=>IndividualActionFor(c.Actor)?.Lifecycle.Current;
            TamagochiAction? Last(TamagochiIntroductions.Candidate c)=>IndividualActionFor(c.Actor)?.Lifecycle.Last;
            TamagochiMotion Motion(TamagochiIntroductions.Candidate c)=>c.Actor is GardenEgg egg ? egg.Motion : tamagochiMotion;
            bool NoSharedLeases()=>!Reservations.Entries.Any(r=>r.Owner.SharedSessionId!=null);
            void Step(float dt)
            {
                pet.GardenSeconds+=dt;StepMoriPhysiology(dt);
                foreach(var t in world.GetChildren().OfType<ToyCar>())t.Advance(dt);
                musicGroup.Advance(dt,pet,BallParticipants(),SocialCandidates(true),world.GetChildren().OfType<ToyCar>(),PauseForSocial,allowStart:false);
                ballGame.Advance(dt,pet,BallParticipants(),BallInviteCandidates(),world.GetChildren().OfType<ToyCar>(),PauseForSocial);
                casualSocial.Advance(dt,pet,c=>CasualReady(c,continuing:true));
                companionWalk.Advance(dt,pet,c=>CasualReady(c,continuing:true));
                sharedRest.Advance(dt,pet,c=>CasualReady(c,continuing:true));
                SharedSessions.Tick();
                UpdateEggs(dt);MoveFriend(dt);
            }

            // 1. Greeting between Mori and a resident: start, the social flag does not cancel it, player pickup.
            await Fixture();
            Check(casualSocial.TryStart(pet,actors[0],actors[1],CasualReady(actors[0],initiator:true),CasualReady(actors[1])),"real greeting starts through the shared session contract");
            var session=SharedSessions.For("main");var moriAction=Current(actors[0]);var beaAction=Current(actors[1]);
            Check(session!=null && session.MemberFor("shared-b")!=null && moriAction?.SharedSessionId==session.Id && beaAction?.SharedSessionId==session.Id &&
                moriAction.Id!=beaAction.Id && moriAction.SharedRole=="Initiator" && beaAction.SharedRole=="Invited" && moriAction.Confirmed && beaAction.Confirmed,
                "Mori and the resident own separate confirmed actions in one session");
            for(int f=0;f<20;f++)Step(.02f);
            Check(ReferenceEquals(Current(actors[0]),moriAction) && moriAction!.Outcome==null && ReferenceEquals(Current(actors[1]),beaAction) &&
                MainActivity.LegacySharedFrames==0,"live frames with the social flag keep both shared actions (no per-frame cancel)");
            int moriConfirmed=IndividualActionFor(friend)!.Lifecycle.ConfirmedStarts;
            player.Position=friend.Position+Vector3.Back*.6f;Interact();
            Check(carrying && moriAction.Outcome==TamagochiActionOutcome.Cancelled && moriAction.EndReason=="Picked up by player" &&
                beaAction!.Outcome==TamagochiActionOutcome.Interrupted && !casualSocial.Active && SharedSessions.For("main")==null && SharedSessions.Active.Count==0,
                "player pickup reaches the greeting through Mori's action owner; the partner is interrupted, not rewarded");
            Check(!MainActivity.Coordinator.History.Any(h=>h.Activity==TamagochiActivity.Socialize) && MainActivity.Coordinator.SelectedActivity==null,
                "the cancelled greeting registers no completed Socialize category");
            report.Add(new{scenario="greeting-pickup",session=session!.Snapshot()});

            // 2. Refusal before any change: the partner is protected.
            await Fixture();
            var bea=IndividualActionFor(actors[1].Actor)!;
            var busy=bea.Plan("Fixture","Hold","shell",TamagochiActivity.Play,ActivityInterruptibility.Atomic,"Protected fixture action",(o,r)=>{})!;
            int refused=SharedSessions.Refused;
            Check(!companionWalk.TryStart(pet,actors[0],actors[1],Motion(actors[0]),Motion(actors[1]),true,true,new Vector3(24,0,14)) &&
                SharedSessions.Refused==refused+1 && ReferenceEquals(Current(actors[1]),busy) && busy.Outcome==null && Current(actors[0])==null &&
                !companionWalk.Active && SharedSessions.Active.Count==0,"a protected partner refuses the walk before either Tamagochi changes");
            bea.End(busy,TamagochiActionOutcome.Cancelled,"Fixture");bea.ObserveResult();

            // 3. Zone change during shared rest: every participant gets the concrete reason, nothing is left.
            await Fixture();actors[1].Actor.Position=new(21.4f,0,14);
            Check(sharedRest.TryStart(pet,actors[1],actors[0],Motion(actors[1]),Motion(actors[0]),true,true),"resident-initiated shared rest starts");
            var restA=Current(actors[1]);var restB=Current(actors[0]);
            SwitchZone(GardenZone.CoastalCove,restoring:true);
            Check(restA!.Outcome==TamagochiActionOutcome.Cancelled && restA.EndReason=="Zone changed" && restB!.Outcome==TamagochiActionOutcome.Cancelled &&
                !sharedRest.Active && SharedSessions.Active.Count==0 && LegacySocialCancels==0 && NoSharedLeases(),
                "zone change ends the session through each action owner with no legacy cancel and no shared lease");

            // 4. Ball: solo → shared → partner leaves → solo, one session and one initiator action throughout.
            await Fixture();
            var beach=new ToyCar{IsBeachBall=true,Name="SharedCheckBall"};world.AddChild(beach);
            beach.Position=friend.Position+friend.Basis.Z*.38f;beach.StopRolling();
            Check(beach.BeginPlay(friend,pet),"real ball starter reserves the beach ball");
            ballGame=new TamagochiBallGame(_=>true,BallVariant.Ground);
            ballGame.Advance(TamagochiThought.Minimum,pet,BallParticipants(),BallInviteCandidates(),new[]{beach},PauseForSocial);
            var ballSession=ballGame.SessionId;var ballAction=Current(actors[0]);
            Check(ballSession!=null && ballAction?.SharedSessionId==ballSession && ballAction.SharedRole=="Initiator" &&
                Reservations.Entries.Any(r=>r.Owner.ActionId==ballAction.Id && r.Owner.SharedSessionId==ballSession),
                "solo ball play already runs as a shared session whose initiator action owns the ball lease");
            string? partner=null;TamagochiAction? partnerAction=null;bool declined=false;int passesAtLeave=0;
            for(int f=0;f<3000 && ballGame.Active;f++)
            {
                Step(.02f);
                if(partner==null && ballGame.PartnerId is {} id){partner=id;partnerAction=Current(actors.Single(c=>c.Id==id));}
                if(partnerAction is {Outcome:TamagochiActionOutcome.Declined}){declined=true;break;}
                if(partnerAction is {Confirmed:true,Phase:TamagochiActionPhase.Executing} && ballGame.CompletedPasses>=2)break;
            }
            Check(partner!=null && partnerAction?.SharedSessionId==ballSession && ballGame.SessionId==ballSession,"the invited partner joins the same session with its own action");
            Check(ReferenceEquals(Current(actors[0]),ballAction) && ballAction!.Outcome==null,"joining never restarts or replaces the initiator's action");
            if(!declined)
            {
                var partnerActor=actors.Single(c=>c.Id==partner);passesAtLeave=ballGame.CompletedPasses;var variant=ballGame.Variant;
                player.Position=partnerActor.Actor.Position+Vector3.Back*.6f;Interact();
                Check(partnerAction!.Outcome==TamagochiActionOutcome.Cancelled && ballGame.Active && ballGame.PartnerId==null && ballGame.SessionId==ballSession &&
                    ReferenceEquals(Current(actors[0]),ballAction) && ballGame.CompletedPasses==passesAtLeave && ballGame.Variant==variant,
                    "player pickup of the partner ends only its participation; the session, passes and variant continue");
                heldEgg=null;carrying=false;if(partnerActor.Actor is GardenEgg held){held.Position=new(30,0,20);}
            }
            else Check(ReferenceEquals(Current(actors[0]),ballAction) && ballGame.Active,"a declined invitation leaves the solo play running");
            int solo=ballGame.SoloCompleted,shared=ballGame.SharedCompleted;
            for(int f=0;f<6000 && ballGame.Active;f++)Step(.02f);
            Check(!ballGame.Active && ballGame.RepeatedThinking==0 && ballGame.SoloCompleted+ballGame.SharedCompleted<=solo+shared+1 &&
                ballAction!.Outcome!=null && SharedSessions.Active.Count==0 && NoSharedLeases() && beach.PlayReservation==null,
                $"the session ends once ({ballAction.Outcome}: {ballAction.EndReason}), no repeated thinking, ball lease released");
            report.Add(new{scenario="ball",declined,passesAtLeave,ball=new{ballGame.SoloCompleted,ballGame.SharedCompleted,ballGame.CompletedPasses,ballGame.RepeatedThinking},
                initiator=new{Outcome=ballAction.Outcome?.ToString(),ballAction.EndReason},partner=new{Outcome=partnerAction?.Outcome?.ToString(),partnerAction?.EndReason}});

            // 5. Music: Mori's own flute performance becomes the ensemble; a resident joins with its own instrument.
            await Fixture();
            var flute=new ToyCar{IsFlute=true,Name="SharedCheckFlute"};world.AddChild(flute);flute.Position=friend.Position+friend.Basis.Z*.25f;
            var drums=new ToyCar{IsDrums=true,Name="SharedCheckDrums"};world.AddChild(drums);drums.Position=actors[1].Actor.Position+Vector3.Back*.5f;
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            Check(flute.BeginReservedPlay(friend,pet,null,IndividualActionFor(friend)) && flute.PlayPose(friend,friendArt),"Mori starts an individual managed flute performance");
            var leadAction=Current(actors[0]);var starts=IndividualActionFor(friend)!.Lifecycle.ConfirmedStarts;
            var fluteKey=flute.PlayReservation!.Request.Key;
            Check(leadAction is {SharedSessionId:null,Type:"Individual toy"},"the performance starts as an individual action");
            var visitor=actors[1];TamagochiToyAutonomy.For(visitor.Pet).Bind(visitor.Id);
            Check(musicGroup.TryJoin(pet,BallParticipants(),new[]{visitor},world.GetChildren().OfType<ToyCar>()),"the resident joins the musician through the real join executor");
            var ensemble=SharedSessions.For("main");var visitorAction=Current(visitor);var fluteLease=Reservations.Find(fluteKey);
            Check(ensemble!=null && ensemble.Type=="MusicEnsemble" && ReferenceEquals(Current(actors[0]),leadAction) && leadAction!.SharedSessionId==ensemble.Id &&
                fluteLease?.Owner.ActionId==leadAction.Id && fluteLease.Owner.SharedSessionId==ensemble.Id && ReferenceEquals(flute.PlayReservation,fluteLease) &&
                visitorAction?.SharedSessionId==ensemble.Id && visitorAction.SharedRole=="Joined" &&
                Reservations.Entries.Any(r=>r.Owner.ActionId==visitorAction.Id && r.Request.Key.Kind=="Toy"),
                "handover keeps the performer's action and moves its lease under the session; the visitor holds its own instrument lease");
            for(int f=0;f<3000 && musicGroup.Active;f++)Step(.02f);
            Check(drums.PlayActor==visitor.Actor && ReferenceEquals(Current(visitor),visitorAction) && visitorAction!.Phase==TamagochiActionPhase.Executing &&
                ReferenceEquals(Current(actors[0]),leadAction) && leadAction.Outcome==null,"the visitor plays with the same action it joined with; the performer is not restarted");
            flute.FastForward(.5f);drums.FastForward(.5f);
            for(int f=0;f<200 && (flute.PlayActor!=null || drums.PlayActor!=null);f++)Step(.02f);
            for(int f=0;f<10;f++)Step(.02f);
            bool musicDone=leadAction.Outcome==TamagochiActionOutcome.Success && visitorAction.Outcome==TamagochiActionOutcome.Success && SharedSessions.Active.Count==0 &&
                IndividualActionFor(friend)!.Lifecycle.ConfirmedStarts==starts && NoSharedLeases() && Reservations.Find(fluteKey)==null;
            Check(musicDone,"both musicians finish their own actions once; no restart, the session closes and every lease is released"+(musicDone ? "" :
                $" :: lead={leadAction.Outcome}/{leadAction.EndReason} visitor={visitorAction.Outcome}/{visitorAction.EndReason} active={SharedSessions.Active.Count} "+
                $"starts={IndividualActionFor(friend)!.Lifecycle.ConfirmedStarts}/{starts} flute={flute.PlayActor?.Name} drums={drums.PlayActor?.Name} music={musicGroup.Active} "+
                $"leases={string.Join(",",Reservations.Entries.Where(r=>r.Owner.SharedSessionId!=null || r.Request.Key.Equals(fluteKey)).Select(r=>r.Request.Key+"@"+r.Owner.ActionId))}"));
            report.Add(new{scenario="music",ensemble=ensemble!.Snapshot()});

            // 6. Editor rebind keeps the session, roles and consent (no re-consent, no reward on stale state).
            await Fixture();
            Check(casualSocial.TryStart(pet,actors[0],actors[1],CasualReady(actors[0],initiator:true),CasualReady(actors[1])),"greeting for the rebind scenario starts");
            var rebound=SharedSessions.For("main");var before=Current(actors[0]);var oldState=pet;var copy=SaveStore.Snapshot(pet);
            copy.KeepCurrentRuntimeFrom(pet);pet=copy;RebindGardenExecutors("main",pet);
            Check(SharedSessions.For("main")==rebound && ReferenceEquals(Current(actors[0]),before) && rebound!.MemberFor("main")!.Consented && casualSocial.Active,
                "editor rebind keeps the live session, action and consent");
            float oldNeed=oldState.SocialNeed;
            for(int f=0;f<900 && casualSocial.Active;f++)Step(.02f);
            // Frames keep autonomy running, so a resident may already have opened a fresh session; only the rebound one must be closed.
            var later=SharedSessions.Active.Select(x=>$"{x.Type}[{string.Join("+",x.Present.Select(m=>m.TamagochiId+":"+m.Role))}]").ToArray();
            GD.Print("SHARED_ACTIONS: sessions open after the rebound greeting: "+(later.Length==0 ? "none" : string.Join(", ",later)));
            bool credited=oldState.SocialNeed==oldNeed && before!.Outcome==TamagochiActionOutcome.Success && rebound.Phase==TamagochiSharedPhase.Ended &&
                !SharedSessions.Active.Contains(rebound) && SharedSessions.Active.All(x=>x.Id!=rebound.Id && x.Present.All(m=>!ReferenceEquals(m.Action,before)));
            Check(credited,"completion credits only the rebound state and closes the rebound session"+(credited ? "" :
                $" :: oldNeed={oldNeed}->{oldState.SocialNeed} newNeed={pet.SocialNeed} outcome={before?.Outcome}/{before?.EndReason} phase={rebound.Phase} open={string.Join(", ",later)}"));

            Save();
            var metrics=new{Registry=SharedSessions.Metrics(),Reservations=Reservations.Metrics(),LegacySocialCancels,MoriLegacySharedFrames=MainActivity.LegacySharedFrames};
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(savePath)!,"shared-actions-check.json"),JsonSerializer.Serialize(new{checks,metrics,report}));
            GD.Print("SHARED_ACTIONS_OK: "+checks+" checks; "+JsonSerializer.Serialize(metrics));
            GetTree().Quit();
        }
        catch(Exception error){GD.PushError("SHARED_ACTIONS_FAILED: "+error);GetTree().Quit(1);}
    }
}
