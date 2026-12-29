using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

internal sealed class TamagochiMusicGroup
{
    private TamagochiIntroductions.Candidate? visitor,leader;
    private ToyCar? instrument,leadInstrument;
    private ResourceReservation? instrumentReservation;
    private int stage;
    private float time,scan=3,lease;
    private readonly TamagochiMotion motion=new();
    private readonly TamagochiWander steer=new();
    private Vector3 stand;
    // The ensemble is one shared session: the performer's existing play action is handed
    // over, every visitor joins with its own action and instrument lease.
    private TamagochiSharedAction? session;
    private TamagochiSharedAction.Member? visitorSeat;
    private readonly Dictionary<TamagochiSharedAction.Member,(ToyCar Toy,CharacterBody3D Actor)> players=new();
    internal Guid? SessionId=>session?.Id;
    internal bool Inviting(TamagochiSharedAction.Member member)=>ReferenceEquals(member,visitorSeat);
    internal int Handovers {get;private set;}
    internal int Joins {get;private set;}
    public bool Uses(CharacterBody3D actor) => visitor?.Actor==actor;
    internal bool Active => visitor!=null;
    internal string? LeaderId => leader?.Id;
    internal string? VisitorId => visitor?.Id;
    internal void RebindPlayer(CharacterBody3D actor,PetState state,Node3D art)
    {if(visitor?.Actor==actor)visitor=visitor with{Pet=state,Art=art};if(leader?.Actor==actor)leader=leader with{Pet=state,Art=art};}
    private static bool Compatible(PetState root,TamagochiIntroductions.Candidate musician,TamagochiIntroductions.Candidate candidate)=>
        GodotObject.IsInstanceValid(candidate.Actor) && GodotObject.IsInstanceValid(musician.Actor) &&
        candidate.Actor.IsInsideTree() && musician.Actor.IsInsideTree() && !candidate.Actor.IsQueuedForDeletion() && !musician.Actor.IsQueuedForDeletion() &&
        candidate.Pet.CanAct && musician.Pet.CanAct && candidate.Actor!=musician.Actor && candidate.Pet.Fun<100 && candidate.Pet.Energy>=35 && candidate.Pet.Fullness>=28 &&
        candidate.Actor.Position.DistanceTo(musician.Actor.Position)<=5 && Mathf.Abs(candidate.Actor.Position.Y-musician.Actor.Position.Y)<=.15f &&
        (root.SocialLink(candidate.Id,musician.Id)?.ScoreFrom(candidate.Id) ?? 0)>=0 && Clear(candidate.Actor,musician.Actor);
    internal int JoinTargetCount(PetState root,TamagochiIntroductions.Candidate candidate,IReadOnlyList<TamagochiIntroductions.Candidate> all,IEnumerable<ToyCar> toys)
    {
        if(Active)return 0;var props=toys.ToArray();
        return Options(root,candidate,all,props).Count;
    }
    private sealed record JoinOption(TamagochiIntroductions.Candidate Musician,ToyCar Lead,ToyCar Prop);
    private static bool FreeInstrument(ToyCar prop,TamagochiIntroductions.Candidate candidate)=>
        TamagochiToyAutonomy.For(candidate.Pet).CanChooseMusic(candidate.Pet) && GodotObject.IsInstanceValid(prop) && prop.IsInstrument && prop.CanPickUp && prop.UsableBy(candidate.Pet) && prop.PlayActor==null &&
        prop.ReservationFree() && prop.Position.DistanceTo(candidate.Actor.Position)<8 &&
        !GardenArt.IsPondWater(prop.Position) && Clear(candidate.Actor,prop.Position);
    private static List<JoinOption> Options(PetState root,TamagochiIntroductions.Candidate candidate,IReadOnlyList<TamagochiIntroductions.Candidate> all,ToyCar[] props)
    {
        var options=new List<JoinOption>();
        foreach(var lead in props.Where(t=>t.CanJoin))
        {
            var musician=all.FirstOrDefault(c=>c.Actor==lead.PlayActor && c.Pet.CanAct);
            if(musician==null || !Compatible(root,musician,candidate))continue;
            var prop=props.Where(p=>FreeInstrument(p,candidate)).OrderBy(p=>p.Position.DistanceSquaredTo(candidate.Actor.Position)).FirstOrDefault();
            if(prop!=null)options.Add(new(musician,lead,prop));
        }
        return options;
    }

    public void Cancel(CharacterBody3D? actor=null)=>Cancel(actor,TamagochiActionOutcome.Cancelled,"Music invitation ended");
    // Unified cancel from a participant's action owner. A playing member is stopped by its own instrument.
    private void CancelMember(TamagochiSharedAction.Member member,TamagochiActionOutcome outcome,string reason)
    {
        if(ReferenceEquals(member,visitorSeat)){Cancel(null,outcome,reason);return;}
        if(players.TryGetValue(member,out var play) && GodotObject.IsInstanceValid(play.Toy))
            play.Toy.CancelManagedPlay(play.Actor,outcome,reason);
        players.Remove(member);
    }
    private void Cancel(CharacterBody3D? actor,TamagochiActionOutcome outcome,string reason)
    {
        if (actor!=null && !Uses(actor)) return;
        if (visitor!=null && GodotObject.IsInstanceValid(visitor.Art))
        {
            TamagochiDecisionEngine.CancelThought(visitor.Pet,this,"Music invitation ended");
            TamagochiThought.Clear(visitor.Art,visitor.Pet,this);
            ImportedTamagochi.MovePose(visitor.Art,0,false,false,false,false,false,false);
        }
        if(instrument!=null && GodotObject.IsInstanceValid(instrument) && instrumentReservation is {} reserved &&
            instrument.OwnsReservation(reserved))
        {instrument.Toss(Vector3.Zero);instrument.ReleaseReservation(reserved);}
        instrumentReservation=null;
        visitor=leader=null; instrument=leadInstrument=null; scan=4;
        var leaving=visitorSeat;visitorSeat=null;
        if(leaving!=null)session?.Leave(leaving,outcome,reason);
    }
    private bool OpenSession(TamagochiIntroductions.Candidate candidate,JoinOption option)
    {
        foreach(var ended in players.Keys.Where(m=>!m.Present).ToArray())players.Remove(ended);
        if(session is {Phase:>=TamagochiSharedPhase.Ending})session=null;
        if(GardenGame.SessionsOf(candidate.Actor) is not {} registry || GardenGame.ActionSlotOf(candidate.Actor) is not {} slot)return true;
        var seat=new TamagochiSharedSeat(candidate.Id,slot,TamagochiSharedRole.Joined,option.Musician.Id,TamagochiActivity.Socialize);
        var lead=option.Lead.ManagedPlayAction;
        if(lead is {SharedSessionId:{} id} && registry.Active.FirstOrDefault(s=>s.Id==id) is {} existing)
        {
            visitorSeat=existing.TryJoin(seat,"Joined the ensemble");
            if(visitorSeat==null)return false;
            if(!existing.Accept(visitorSeat,TamagochiActionPhase.Approaching,"Consider joining")){visitorSeat=null;return false;}
            session=existing;Joins++;
        }
        else
        {
            var seats=new List<TamagochiSharedSeat>();
            if(lead!=null && option.Lead.ManagedPlayBinding is {} leaderSlot && leaderSlot.Lifecycle.Owns(lead))
                seats.Add(new(option.Musician.Id,leaderSlot,TamagochiSharedRole.Initiator,option.Lead.ItemName,lead.Category ?? TamagochiActivity.Play,lead));
            seats.Add(seat);
            session=TamagochiSharedAction.TryStart(registry,"MusicEnsemble",nameof(TamagochiMusicGroup),seats,CancelMember);
            if(session==null)return false;
            if(seats.Count>1){Handovers++;option.Lead.FollowReservation();}
            visitorSeat=session.MemberFor(candidate.Id);
            // A refused confirmation rolls back: the performer keeps playing its own individual action.
            if(!session.Confirm(TamagochiActionPhase.Approaching,"Consider joining"))
            {session=null;visitorSeat=null;if(seats.Count>1)option.Lead.FollowReservation();return false;}
            Joins++;
        }
        if(visitorSeat==null || instrumentReservation==null)return false;
        // The instrument lease taken for the invitation now belongs to the visitor's action.
        var adopted=registry.Reservations?.AdoptForAction(instrumentReservation,slot.Lifecycle,visitorSeat.Action,nameof(TamagochiMusicGroup));
        if(adopted==null){var failed=visitorSeat;visitorSeat=null;session.Leave(failed,TamagochiActionOutcome.StartFailed,"Instrument lease could not be handed over");return false;}
        instrumentReservation=adopted;
        return true;
    }

    internal bool TryJoin(PetState root,IReadOnlyList<TamagochiIntroductions.Candidate> all,
        IReadOnlyList<TamagochiIntroductions.Candidate> free,IEnumerable<ToyCar> toys)
    {
        if (Active) return false;
        var props=toys.ToArray();
        foreach (var candidate in free)
        {
            if(!all.Any(c=>c.Id==candidate.Id && c.Actor==candidate.Actor))continue;
            var options=Options(root,candidate,all,props);
            while(options.Count>0)
            {
                var id=candidate.Pet.SocialSelection.Select(root,candidate.Id,candidate.Pet,
                    options.Select(o=>new SocialPartnerCandidate(o.Musician.Id,o.Musician.Actor.Position.DistanceTo(candidate.Actor.Position))),"Music");
                var option=options.FirstOrDefault(o=>o.Musician.Id==id);if(option==null)break;
                options.RemoveAll(o=>o.Musician.Id==id);
                if(!option.Lead.CanJoin || !Compatible(root,option.Musician,candidate) || !FreeInstrument(option.Prop,candidate))continue;
                instrumentReservation=option.Prop.ReserveForEnsemble(candidate.Actor);
                if(instrumentReservation==null)continue;
                if(!OpenSession(candidate,option))
                {
                    if(option.Prop.OwnsReservation(instrumentReservation))option.Prop.ReleaseReservation(instrumentReservation);
                    instrumentReservation=null;continue;
                }
                visitor=candidate; leader=option.Musician; instrument=option.Prop; leadInstrument=option.Lead;
                TamagochiDecisionEngine.BeginThought(candidate.Pet,this,TamagochiDecisionEngine.Deliberate(candidate.Pet,
                    new("ensemble","Consider joining musician",.35f,.65f,0,.21f,.12f,options.Count+1)));
                instrument.Hold(instrument.Position); stage=0; time=0; lease=90; motion.Reset();
                stand=leader.Actor.Position+leader.Actor.Basis.X*(candidate.Actor.Position.X<leader.Actor.Position.X ? -.78f : .78f);
                return true;
            }
        }
        return false;
    }

    public void Advance(float dt,PetState root,IReadOnlyList<TamagochiIntroductions.Candidate> all,
        IReadOnlyList<TamagochiIntroductions.Candidate> free,IEnumerable<ToyCar> toys,System.Action<TamagochiIntroductions.Candidate>? reserve=null,bool allowStart=true)
    {
        if (!Active)
        {
            if(!allowStart)return;
            scan-=dt;
            if (scan>0) return;
            scan=3;
            if (GD.Randf()>.38f || !TryJoin(root,all,free,toys)) return;
            reserve?.Invoke(visitor!);
        }
        if (visitor==null || leader==null || instrument==null || leadInstrument==null) return;
        if (!GodotObject.IsInstanceValid(instrument) || instrumentReservation is not {} reserved ||
            !instrument.OwnsReservation(reserved) || !GodotObject.IsInstanceValid(visitor.Art) || !GodotObject.IsInstanceValid(leader.Art) ||
            !all.Any(c=>c.Id==leader.Id && c.Actor==leader.Actor) || !all.Any(c=>c.Id==visitor.Id && c.Actor==visitor.Actor) ||
            !leadInstrument.Performing || !visitor.Pet.CanAct || !leader.Pet.CanAct || GardenArt.IsPondWater(visitor.Actor.Position) || (lease-=dt)<=0)
        { Cancel(null,TamagochiActionOutcome.ExecutionFailed,"Ensemble no longer available to join"); return; }
        time+=dt;
        var orb=visitor.Art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb);
        if (stage==0)
        {
            if(TamagochiThought.Continue(visitor.Art,visitor.Pet,this,dt))return;
            stage=1; time=0;
        }
        var target=stage==1 ? instrument.Position : stand;
        var delta=target-visitor.Actor.Position; delta.Y=0;
        bool arrived=delta.Length()<(stage==1 ? .30f : .19f);
        if (!arrived)
        {
            var heading=steer.Steer(visitor.Actor,delta,dt);
            bool moved=motion.Step(visitor.Actor,heading,visitor.Pet,false,false,dt,false,out _);
            ImportedTamagochi.MovePose(visitor.Art,time*10,moved,false,false,false,motion.Airborne,false);
        }
        if (stage>=2)
        {
            instrument.Hold(visitor.Actor.Position+visitor.Actor.Basis.Z*.16f+Vector3.Up*.11f);
            ImportedTamagochi.ReceivePose(visitor.Art,.8f);
        }
        if (!arrived) return;
        if (stage==1) { stage=2; time=0; return; }
        visitor.Actor.Rotation=new(0,leader.Actor.Rotation.Y,0);
        var propToPlay=instrument;
        var conductor=leadInstrument;
        var actor=visitor;
        var musicianId=leader.Id;
        var member=visitorSeat;
        instrument=null; instrumentReservation=null; visitor=leader=null; leadInstrument=null; scan=4; visitorSeat=null;
        actor.Art.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.SetIdea(this,"",true);
        // The visitor's own action continues into its performance (no restart); the instrument ends it.
        if (!propToPlay.BeginReservedPlay(actor.Actor,actor.Pet,reserved,member?.Slot,member?.Action))
        {
            if(propToPlay.OwnsReservation(reserved))
            {propToPlay.Toss(Vector3.Zero);propToPlay.ReleaseReservation(reserved);}
            if(member!=null)session?.Leave(member,TamagochiActionOutcome.ExecutionFailed,"Instrument could not be played");
        }
        else
        {
            if(member!=null){players[member]=(propToPlay,actor.Actor);session?.Progress(member,TamagochiActionPhase.Executing,"Playing in ensemble");}
            propToPlay.StartWith(conductor,actor.Id,musicianId); propToPlay.PlayPose(actor.Actor,actor.Art);
        }
    }

    private static bool Clear(CharacterBody3D actor,CharacterBody3D musician) => TamagochiPerception.SeesPeer(actor,musician);
    private static bool Clear(CharacterBody3D actor,Vector3 item) => TamagochiPerception.Check(actor,item+Vector3.Up*.2f).Visible;
}
