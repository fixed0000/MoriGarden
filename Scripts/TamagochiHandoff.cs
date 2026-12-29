using Godot;
using System;

namespace Mori;

// G.4: one mechanism to hand a Tamagochi from the player's arms to a member of staff or to a special place
// of an institution (the doctor's exam table, the class desk; later rooms and locations use the same):
//  · availability: Problem() names why a Tamagochi cannot be handed over now;
//  · transfer: the shared carry contract changes carrier, from the player to this handoff (the staff
//    member): the Tamagochi stays Held (no autonomy, no actions, no reservations) and keeps one physiology
//    step per frame (its layer's frozen frame), exactly like the Tamagochi machine;
//  · the body moves on a short arc from the hands to the spot and is placed there every frame;
//  · return: back to the player's hands through the ordinary pick-up; cancel: the same return;
//  · the persistent id and the live PetState are never copied; ending always releases the carry and
//    the layer's link, whatever path ends it.
internal enum HandoffPhase { ToStaff, WithStaff, Ended }

internal sealed class TamagochiHandoff
{
    internal const float TransferSeconds=.75f;
    internal string Institution { get; }
    internal string Staff { get; }
    internal string TamagochiId { get; }
    internal PetState State { get; }
    internal TamagochiInteractionLayer Layer { get; }
    internal Vector3 Spot { get; private set; }
    internal float Yaw { get; private set; }
    internal HandoffPhase Phase { get; private set; }
    internal float Time { get; private set; }
    internal string EndReason { get; private set; }="";
    private Vector3 from;
    // Whether the Tamagochi sits on the surface (it cannot stand yet) or stands.
    internal bool Sitting { get; }

    private TamagochiHandoff(string institution,string staff,string id,PetState state,TamagochiInteractionLayer layer,Vector3 spot,float yaw)
    {Institution=institution;Staff=staff;TamagochiId=id;State=state;Layer=layer;Spot=spot;Yaw=yaw;Sitting=ImportedTamagochi.CrawlsByNature(layer.Art);}

    // Why this carried Tamagochi cannot be handed over (null: it can).
    internal static string? Problem(TamagochiInteractionLayer? layer,string? id)
    {
        if(layer?.State is not {} state || id==null)return "Carry a Tamagochi in your arms first.";
        if(!layer.Hatched)return "An egg cannot be handed over.";
        if(!state.CanAct)return $"{state.Name} cannot be handed over right now.";
        if(layer.Handoff!=null)return $"{state.Name} is already with someone.";
        if(!layer.Held)return $"{state.Name} is not in your arms.";
        return null;
    }

    // The hands give the Tamagochi to the staff member: the carry contract changes carrier at once (no
    // moment without a carrier), every action the Tamagochi still had ends through its adapter.
    internal static TamagochiHandoff Begin(TamagochiInteractionLayer layer,string id,string institution,string staff,Vector3 spot,float yaw)
    {
        if(Problem(layer,id) is {} problem)throw new InvalidOperationException(problem);
        var state=layer.State!;
        var handoff=new TamagochiHandoff(institution,staff,id,state,layer,spot,yaw){from=layer.Body.Position,Phase=HandoffPhase.ToStaff};
        layer.LeaveHands("handed to "+staff);
        state.Carry.PickUp(handoff,staff,()=>layer.Owner.AdapterIfCreated?.CancelAction("Handed to "+staff),()=>handoff.Phase!=HandoffPhase.Ended);
        state.Carry.Lifted(handoff);
        layer.Handoff=handoff;
        return handoff;
    }

    internal bool HeldByStaff=>Phase!=HandoffPhase.Ended && State.Carry.HeldBy(this);

    // Move the Tamagochi to another spot of the same institution (from the desk to a seat).
    internal void MoveTo(Vector3 spot,float yaw){from=Layer.Body.Position;Spot=spot;Yaw=yaw;Time=0;Phase=HandoffPhase.ToStaff;}

    // One frame while the staff member has the Tamagochi: its clocks and physiology (once), its place and pose.
    internal void Step(float dt)
    {
        if(Phase==HandoffPhase.Ended)return;
        Layer.StepFrozen(dt);
        Time+=dt;
        float k=Mathf.Clamp(Time/TransferSeconds,0,1);
        if(Phase==HandoffPhase.ToStaff && k>=1)Phase=HandoffPhase.WithStaff;
        float e=Mathf.SmoothStep(0,1,k);
        var at=from.Lerp(Spot,e)+Vector3.Up*(Phase==HandoffPhase.ToStaff ? Mathf.Sin(e*Mathf.Pi)*.18f : 0);
        Layer.Body.Position=at;
        Layer.Body.Rotation=new(0,Mathf.LerpAngle(Layer.Body.Rotation.Y,Yaw,1-Mathf.Exp(-8*dt)),0);
        Layer.Art.Position=Vector3.Zero;Layer.Art.Rotation=Vector3.Zero;
        if(Phase==HandoffPhase.ToStaff)ImportedTamagochi.HeldPose(Layer.Art,Time);
        else if(Sitting)ImportedTamagochi.SitStill(Layer.Art,Time);
        else ImportedTamagochi.MovePose(Layer.Art,0,false,false,false,false,false,false);
    }

    // Ends the handoff: the staff member lets go of the carry; the caller decides where the Tamagochi goes
    // (the player's arms, or away with its lesson). Safe to call more than once.
    internal void End(string reason)
    {
        if(Phase==HandoffPhase.Ended)return;
        Phase=HandoffPhase.Ended;EndReason=reason;
        State.Carry.Release(this,reason);
        if(ReferenceEquals(Layer.Handoff,this))Layer.Handoff=null;
    }

    internal object Snapshot()=>new{institution=Institution,staff=Staff,tamagochi=TamagochiId,phase=Phase.ToString(),time=MathF.Round(Time,2),held=HeldByStaff,
        carrier=State.Carry.CarrierName,spot=$"{Spot.X:0.00},{Spot.Y:0.00},{Spot.Z:0.00}",endReason=EndReason};
}
