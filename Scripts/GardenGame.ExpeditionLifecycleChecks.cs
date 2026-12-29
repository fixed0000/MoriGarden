using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// U.4.5 expedition lifecycle contracts on the real meadow: own action slots, Follow replanning
// without new ActionIds, discovery as an action with its slot lease, unified cancel from every
// source, shared pair/study sessions, editor rebind in each state, single study reward.
public partial class GardenGame
{
    internal static readonly List<string> ExpeditionLifecycleReport=new();
    private void CheckExpeditionLifecycle()
    {
        var original=expeditionTeam;
        original?.End("Lifecycle fixture replaced");
        if(original!=null)foreach(var member in original.Members){world.RemoveChild(member.Body);member.Body.QueueFree();}
        expeditionTeam=null;
        var interests=world.GetChildren().OfType<DiscoveryInterest>().ToArray();
        var flower=interests.First(i=>i.Definition.Kind==DiscoveryKind.Plant);
        var available=interests.Select(i=>i.Available).ToArray();
        foreach(var item in interests)item.Available=item==flower;
        ExpeditionTeam? team=null;
        void Require(bool ok,string text){if(!ok)throw new Exception("Expedition lifecycle: "+text);ExpeditionLifecycleReport.Add(text);}
        try
        {
            var owner=new PetState { Curiosity=100,Initiative=900,Run=200,Bond=100,Sociability=100,Energy=90 };
            for(int i=1;i<=2;i++)owner.GardenEggs.Add(new() { Id="lifecycle-peer-"+i,Hatched=true,Color=i==1 ? "Black" : "Yellow",
                Tamagochi=new() { Run=180,Curiosity=90,Initiative=850,Sociability=100,Energy=90,Bond=90 } });
            owner.Expedition.LastTeamIds=ExpeditionRoster.Available(owner).Select(p=>p.Id).ToList();
            foreach(var a in owner.Expedition.LastTeamIds)foreach(var b in owner.Expedition.LastTeamIds.Where(b=>string.CompareOrdinal(a,b)<0))
            {var link=owner.SocialLink(a,b,true)!;link.Met=true;link.Score=60;}
            var observer=flower.Position+new Vector3(3,0,4);
            team=new(world,owner,observer);team.Discoveries.AutoScan=false;team.Plays=false;
            var nav=team.Navigation;
            void Advance(int ticks,Vector3? at=null){for(int i=0;i<ticks;i++)team!.Step(1f/60,at ?? observer,camera);}
            var first=team.Members[0];var second=team.Members[1];var third=team.Members[2];
            Require(team.Members.Select(m=>m.Lifecycle).Distinct().Count()==3 && team.Members.All(m=>m.Lifecycle.SessionId==team.Reservations.SessionId),
                "each companion owns its own slot in the trip's action session");

            // Follow: the formation goal moves with the player; the action keeps its id.
            team.Command("Follow",observer);
            var follow=first.Action;
            Require(follow is {Type:"Follow",Phase:TamagochiActionPhase.Executing,Owner:ExpeditionCompanion.Executor},"Follow command starts a confirmed Follow action");
            int updates=first.GoalUpdates;
            for(int i=0;i<300;i++){var at=observer+new Vector3(-i*.02f,0,-i*.01f);team.Step(1f/60,at,camera);}
            Require(first.Intent==ExpeditionIntent.Follow && ReferenceEquals(first.Action,follow) && first.GoalUpdates>updates &&
                follow!.NavigationReplans>0,$"Follow replanning moved the goal {first.GoalUpdates-updates} times under one ActionId");

            // Pickup during an individual action: interrupted once, slot free while held, new action on release.
            team.Hold(first);
            Require(follow!.Outcome==TamagochiActionOutcome.Interrupted && follow.EndReason=="picked up" && first.Lifecycle.Current==null && first.Action==null,
                "pickup interrupts the Follow action through the unified cancel");
            first.EndHeld(first.Body.Position);
            Require(first.Action is {Type:"Observe"} && first.Action.Id!=follow.Id,"release starts a fresh action");

            // Discovery: the study is the companion's action and its slot lease belongs to that action.
            void Place(ExpeditionCompanion m,float angle)
            {
                m.Body.Position=nav.Nearest(flower.Position+new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*2.6f);
                m.Body.Rotation=new(0,Mathf.Atan2(flower.Position.X-m.Body.Position.X,flower.Position.Z-m.Body.Position.Z),0);
                m.Body.ResetPhysicsInterpolation();m.Partner=null;
                m.SetIntent(ExpeditionIntent.Observe,m.Body.Position,100);
                owner.Expedition.Memory(m.Pet.Id).Objects.Clear();
            }
            DiscoverySession Begin(ExpeditionCompanion m)
            {
                if(m.Pet.State.Carry.Recovering)
                {
                    Require(!team!.Discoveries.Start(m,flower,new(DiscoveryChoice.Approach,4,false,false),true),
                        "discovery cannot acquire the action or reservation during set-down recovery");
                    for(int frame=0;frame<73 && m.Pet.State.Carry.Recovering;frame++)Advance(1);
                }
                Require(team!.Discoveries.Start(m,flower,new(DiscoveryChoice.Approach,4,false,false),true),"a discovery starts for "+m.Pet.Id);
                return team.Discoveries.Sessions.Single(s=>s.Pet==m);
            }
            team.Command("Wait",observer);
            Place(first,0);Place(second,2.1f);Place(third,4.2f);
            var study=Begin(first);
            var studyAction=study.Action!;
            Require(studyAction.Owner==nameof(DiscoverySession) && ReferenceEquals(first.Action,studyAction) && study.Reservation is {} held0 &&
                held0.Owner.ActionId==studyAction.Id,"discovery slot lease is owned by the study action");
            var oldId=studyAction.Id;

            // Command during a study: one cancel, lease released, no reward, a new Observe action.
            int studies=team.Discoveries.StudiesGranted;
            team.Command("Wait",observer);
            Require(studyAction.Outcome==TamagochiActionOutcome.Interrupted && team.Discoveries.Reservations.Count==0 &&
                !team.Discoveries.HasSession(first) && first.Action is {Type:"Observe"} && first.Action.Id!=oldId,
                "a command cancels the study once and releases its slot");
            Require(!team.Discoveries.Complete(study) && team.Discoveries.StudiesGranted==studies && team.Discoveries.StaleCompletions>0 &&
                owner.Expedition.Memory(first.Pet.Id).Find(flower.Definition.Id)?.Visits is null or 0,"a cancelled study cannot be completed or rewarded");

            // Resource loss: the item disappears mid-study → ExecutionFailed, lease released.
            Place(first,0);
            study=Begin(first);studyAction=study.Action!;
            Advance(30);
            flower.Available=false;
            Advance(2);
            Require(studyAction.Outcome==TamagochiActionOutcome.ExecutionFailed && team.Discoveries.Reservations.Count==0,"losing the object fails the study and releases the slot");
            flower.Available=true;

            // Pickup during thinking: the thought belongs to the session and ends with it.
            Place(first,0);
            study=Begin(first);studyAction=study.Action!;
            for(int i=0;i<600 && study.Phase!=DiscoveryPhase.Think && team.Discoveries.HasSession(first);i++)Advance(1);
            if(study.Phase==DiscoveryPhase.Think)
            {
                Require(TamagochiDecisionEngine.OwnsThought(first.Pet.State,study),"the study session owns the thought");
                // Rebind while thinking: the same action, lease and thought owner on the new state.
                var oldState=first.Pet.State;var copy=SaveStore.Snapshot(oldState);copy.KeepCurrentRuntimeFrom(oldState);
                var lease=study.Reservation;
                ReplaceRoot(team,ref owner,copy);
                Require(ReferenceEquals(first.Action,studyAction) && first.Lifecycle.Owns(studyAction) && ReferenceEquals(study.Reservation,lease) &&
                    team.Discoveries.Reservations.HeldBy(lease!,studyAction) && TamagochiDecisionEngine.OwnsThought(first.Pet.State,study) &&
                    ReferenceEquals(first.Pet.State,owner),"rebind while thinking keeps the action, lease and thought owner");
                team.Hold(first);
                Require(studyAction.Outcome==TamagochiActionOutcome.Interrupted && !TamagochiDecisionEngine.OwnsThought(first.Pet.State,study) &&
                    team.Discoveries.Reservations.Count==0,"pickup while thinking cancels thought, action and lease together");
                first.EndHeld(first.Body.Position);
            }
            else Require(false,"discovery reached its thinking phase");

            // A full study: single success, a single reward on the current (rebound) state.
            Place(first,0);Place(second,2.1f);
            study=Begin(first);studyAction=study.Action!;
            studies=team.Discoveries.StudiesGranted;
            bool reboundTravel=false;
            PetState? replaced=null;int replacedEvents=0;
            for(int i=0;i<4000 && team.Discoveries.HasSession(first);i++)
            {
                Advance(1);
                if(!reboundTravel && study.Phase==DiscoveryPhase.Travel)
                {
                    reboundTravel=true;
                    var oldState=first.Pet.State;var copy=SaveStore.Snapshot(oldState);copy.KeepCurrentRuntimeFrom(oldState);
                    var target=studyAction.Target;var phase=studyAction.Phase;var random=first.Random;
                    ReplaceRoot(team,ref owner,copy);
                    Require(ReferenceEquals(first.Action,studyAction) && studyAction.Target==target && studyAction.Phase==phase &&
                        ReferenceEquals(first.Random,random),"rebind during exploration keeps action, target, phase and generators");
                    replaced=oldState;replacedEvents=oldState.History.Events.Count;
                }
            }
            Require(reboundTravel,"the study travelled to its spot");
            Require(studyAction.Outcome==TamagochiActionOutcome.Success && team.Discoveries.StudiesGranted==studies+1 &&
                study.Completed,$"a finished study succeeds exactly once (outcome {studyAction.Outcome})");
            Require(replaced!=null && replaced.History.Events.Count==replacedEvents && !ReferenceEquals(replaced,first.Pet.State),"no reward reaches the replaced state");
            Require(team.Discoveries.Reservations.Count==0,"no slot lease survives the study");

            // Shared pair: both existing actions are handed over (same ids); one leaving keeps the other.
            Place(first,0);Place(second,1);
            first.Pet.State.Energy=second.Pet.State.Energy=85;
            first.SetIntent(ExpeditionIntent.Social,first.Body.Position,40,true);
            second.SetIntent(ExpeditionIntent.Social,second.Body.Position+Vector3.Right,40,true);
            first.Partner=second;second.Partner=first;
            var a1=first.Action!;var a2=second.Action!;
            team.StartPairForCheck(first,second);
            var pair=team.Shared.For(first.Pet.Id);
            Require(pair!=null && pair.Phase==TamagochiSharedPhase.Active && a1.SharedSessionId==pair.Id && a2.SharedSessionId==pair.Id &&
                ReferenceEquals(first.Action,a1) && ReferenceEquals(second.Action,a2),
                $"a social pair hands both actions into one shared session (pair {pair?.Phase}, refusal '{team.Shared.LastRefusal}', ids {a1.SharedSessionId}/{a2.SharedSessionId}, "+
                $"actions {first.Action?.Type}/{second.Action?.Type}, intents {first.Intent}/{second.Intent})");
            // Rebind during the shared session.
            {
                var entry=owner.GardenEggs.First(e=>e.Id==second.Pet.Id);
                var oldState=entry.Tamagochi!;var copy=SaveStore.Snapshot(oldState);copy.KeepCurrentRuntimeFrom(oldState);entry.Tamagochi=copy;
                team.RefreshStates(owner);
                Require(ReferenceEquals(second.Pet.State,copy) && ReferenceEquals(second.Action,a2) && a2.SharedSessionId==pair!.Id &&
                    pair.Phase==TamagochiSharedPhase.Active,"rebind during a shared session keeps the participant");
            }
            team.Hold(second);
            team.Step(1f/60,observer,camera);
            Require(a2.Outcome==TamagochiActionOutcome.Interrupted && pair!.MemberFor(first.Pet.Id)!=null && first.Lifecycle.Owns(a1),
                "removing one participant leaves the partner's own action running");
            second.EndHeld(second.Body.Position);

            // Rest: rebind with a model change keeps the resting action and its phase.
            Place(third,4.2f);
            third.SetIntent(ExpeditionIntent.Rest,third.Body.Position,40);
            var rest=third.Action!;
            Advance(200);
            {
                var entry=owner.GardenEggs.First(e=>e.Id==third.Pet.Id);
                var oldState=entry.Tamagochi!;var copy=SaveStore.Snapshot(oldState);copy.KeepCurrentRuntimeFrom(oldState);
                entry.Tamagochi=copy;entry.Color=entry.Color=="Yellow" ? "Black" : "Yellow";
                var art=third.Art;var phase=rest.Phase;
                team.RefreshStates(owner);
                Require(!ReferenceEquals(third.Art,art) && ReferenceEquals(third.Action,rest) && rest.Phase==phase && third.Intent==ExpeditionIntent.Rest,
                    "model replacement during rest keeps the rest action");
            }

            // Relocation, then the end of the trip: every action ends once, nothing stays reserved.
            var beforeMove=team.Members.Where(m=>!m.Held).Select(m=>m.Action).ToArray();
            team.Reposition(observer);
            Require(beforeMove.All(a=>a==null || a.Outcome==TamagochiActionOutcome.Cancelled && a.EndReason=="relocated"),"relocation cancels every action with the location reason");
            var last=team.Members.Select(m=>m.Action).ToArray();
            team.End("Lifecycle fixture ended");
            Require(last.All(a=>a==null || a.Outcome==TamagochiActionOutcome.Cancelled) && team.Members.All(m=>m.Lifecycle.Current==null) &&
                team.Shared.Active.Count==0 && team.Discoveries.Reservations.Count==0,"ending the trip ends all actions and sessions without orphan leases");
            Require(team.Members.All(m=>m.CancelConflicts==0),"no executor kept an action after a mandatory cancel");
            GD.Print("EXPEDITION_LIFECYCLE_OK: "+ExpeditionLifecycleReport.Count+" contracts");
        }
        finally
        {
            if(team!=null){team.End("Lifecycle fixture removed");foreach(var m in team.Members){world.RemoveChild(m.Body);m.Body.QueueFree();}}
            for(int i=0;i<interests.Length;i++)interests[i].Available=available[i];
            RestoreExpeditionTeam();
        }
    }
    private static void ReplaceRoot(ExpeditionTeam team,ref PetState owner,PetState copy)
    {
        copy.GardenEggs=owner.GardenEggs;owner=copy;team.RefreshStates(copy);
    }
}
