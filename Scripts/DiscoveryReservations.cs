using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

internal sealed class DiscoveryReservations
{
    private readonly TamagochiReservations registry;
    private readonly string area;
    internal DiscoveryReservations(TamagochiReservations registry,string area){this.registry=registry;this.area=area;}
    internal int Count=>registry.Entries.Count(row=>row.Request.Key.Area==area && row.Request.Key.Kind=="Discovery slot");
    internal Vector3? Reserve(DiscoveryInterest item,ExpeditionCompanion pet,ExpeditionNavigation nav,IEnumerable<ExpeditionCompanion> team,bool commit=true)
        =>Reserve(item,pet,nav,team,out _,commit);
    internal Vector3? Reserve(DiscoveryInterest item,ExpeditionCompanion pet,ExpeditionNavigation nav,IEnumerable<ExpeditionCompanion> team,
        out ResourceReservation? lease,bool commit=true)
    {
        lease=null;
        var owner=commit ? registry.Begin(pet.Pet.Id,nameof(DiscoverySession)) : (ReservationOwner?)null;
        var delta=pet.Body.Position-item.GlobalPosition;delta.Y=0;
        float angle=Mathf.Atan2(delta.X,delta.Z);
        // Three rings of free ground close to the object, then the nearest points of the route graph.
        for(int attempt=0;attempt<40;attempt++)
        {
            bool close=attempt<24;
            float a=angle+attempt*.85f,radius=close ? item.Reach+attempt/8*.18f : item.Reach+(attempt-24)/8*.75f;
            var raw=item.GlobalPosition+new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*radius;raw.Y=nav.Height(raw.X,raw.Z)+.02f;
            if(close && attempt>0 && !nav.Safe(raw))continue;
            var point=nav.Safe(raw) ? raw : nav.Nearest(raw);
            if(close && point!=raw && item.Interaction?.ApproachPoint==null)continue;
            if(attempt==0 && item.Interaction?.ApproachPoint is {} preferred && nav.Safe(preferred))point=preferred;
            var request=new ResourceRequest(registry.Key(area,"Discovery slot",$"{item.GetInstanceId()}/{pet.Pet.Id}"),
                point,()=>GodotObject.IsInstanceValid(item) && item.IsInsideTree() && !item.IsQueuedForDeletion() &&
                    GodotObject.IsInstanceValid(pet.Body) && pet.Body.IsInsideTree() && !pet.Body.IsQueuedForDeletion(),
                other=>other.Request.Key.Kind=="Discovery slot" && other.Request.Data is Vector3 occupied &&
                    ExpeditionCompanion.Flat(occupied,point)<.9f);
            if(point.DistanceTo(item.GlobalPosition)>3 || !registry.IsAvailable(request,owner) ||
                team.Any(m=>m!=pet && ExpeditionCompanion.Flat(m.Body.Position,point)<.65f) || nav.Plan(pet.Body,point,null,out _).Length==0)continue;
            if(owner is {} token && (lease=registry.Acquire(request,token))==null)continue;
            return point;
        }
        return null;
    }
    internal string WhyNot(DiscoveryInterest item,ExpeditionCompanion pet,ExpeditionNavigation nav)
    {
        var reasons=new List<string>();
        for(int i=0;i<8;i++)
        {
            var raw=item.GlobalPosition+new Vector3(Mathf.Sin(i*.785f),0,Mathf.Cos(i*.785f))*item.Reach;raw.Y=nav.Height(raw.X,raw.Z)+.02f;
            bool safe=nav.Safe(raw);nav.Plan(pet.Body,safe ? raw : nav.Nearest(raw),null,out string why);reasons.Add((safe ? "" : "blocked ")+why);
        }
        return pet.Body.Position+" "+string.Join(" | ",reasons.Distinct());
    }
    internal bool Owns(ResourceReservation lease)=>registry.Owns(lease);
    // A shared handover rebinds the lease (new reservation id, same key and action).
    internal ResourceReservation? Current(ResourceReservation? lease)=>lease==null ? null : registry.Find(lease.Request.Key);
    internal bool HeldBy(ResourceReservation lease,TamagochiAction? action)=>
        action!=null && registry.Find(lease.Request.Key) is {} current && current.Owner.ActionId==action.Id;
    // The slot reserved during the choice becomes the study action's lease, released by its cleanup.
    internal ResourceReservation? Adopt(ResourceReservation lease,ExpeditionCompanion pet,TamagochiAction action)=>
        registry.AdoptForAction(lease,pet.Lifecycle,action,nameof(DiscoverySession));
    internal void Release(ResourceReservation? lease)
    {
        if(Current(lease) is {} current && current.Owner.TamagochiId==lease!.Owner.TamagochiId)registry.Release(current);
    }
}
