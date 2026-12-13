using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

internal sealed class DiscoveryReservations
{
    private readonly ChaoReservations registry;
    private readonly string area;
    internal DiscoveryReservations(ChaoReservations registry,string area){this.registry=registry;this.area=area;}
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
        for(int attempt=0;attempt<16;attempt++)
        {
            float a=angle+attempt*.85f,radius=(item.Interaction==null ? .85f : .62f)+attempt/8*.75f;
            var raw=item.GlobalPosition+new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*radius;raw.Y=nav.Height(raw.X,raw.Z)+.02f;
            var point=item.Interaction!=null && nav.Safe(raw) ? raw : nav.Nearest(raw);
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
    internal bool Owns(ResourceReservation lease)=>registry.Owns(lease);
    internal void Release(ResourceReservation? lease){if(lease!=null)registry.Release(lease);}
}
