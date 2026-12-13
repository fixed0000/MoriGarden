using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

internal sealed class DiscoveryReservations
{
    private readonly Dictionary<string,(string Object,Vector3 Point)> slots=new();
    internal int Count=>slots.Count;
    internal Vector3? Reserve(DiscoveryInterest item,ExpeditionCompanion pet,ExpeditionNavigation nav,IEnumerable<ExpeditionCompanion> team,bool commit=true)
    {
        var delta=pet.Body.Position-item.GlobalPosition;delta.Y=0;
        float angle=Mathf.Atan2(delta.X,delta.Z);
        for(int attempt=0;attempt<16;attempt++)
        {
            float a=angle+attempt*.85f,radius=(item.Interaction==null ? .85f : .62f)+attempt/8*.75f;
            var raw=item.GlobalPosition+new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*radius;raw.Y=nav.Height(raw.X,raw.Z)+.02f;
            var point=item.Interaction!=null && nav.Safe(raw) ? raw : nav.Nearest(raw);
            if(attempt==0 && item.Interaction?.ApproachPoint is {} preferred && nav.Safe(preferred))point=preferred;
            if(point.DistanceTo(item.GlobalPosition)>3 || slots.Values.Any(s=>ExpeditionCompanion.Flat(s.Point,point)<.9f) ||
                team.Any(m=>m!=pet && ExpeditionCompanion.Flat(m.Body.Position,point)<.65f) || nav.Plan(pet.Body,point,null,out _).Length==0)continue;
            if(commit)slots[pet.Pet.Id]=(item.Definition.Id,point);
            return point;
        }
        return null;
    }
    internal void Release(string petId)=>slots.Remove(petId);
}
