using System.Linq;
using Godot;

namespace Mori;

internal sealed partial class ExpeditionTeam
{
    internal PetState OwnerState=>owner;
    internal bool Waiting=>Order==ExpeditionOrder.Wait;
    // On the stage of a camp the evening's script moves them; the walk stands still until they come back.
    internal void EnterCamp(){EndGathering(true);Order=ExpeditionOrder.Follow;Plays=false;Discoveries.CancelAll("camp");foreach(var m in Members){m.Cancel(TamagochiActionOutcome.Interrupted,"camp");m.Partner=null;m.CancelWaterPlanning();m.Follow.Reset();m.StandUp();}Shared.Tick();}
    internal void BeginCamp(CampShow camp){Camp=camp;Message="Resting in the camp";}
    internal void LeaveCamp(Vector3 player)
    {
        if(Camp is not {} camp)return;
        camp.End();Camp=null;
        foreach(var m in Members){m.Cancel(TamagochiActionOutcome.Interrupted,"The camp is over");m.SetIntent(ExpeditionIntent.Observe,m.Body.Position,1.2f);m.Follow.Reset();}
        foreach(var fire in Discoveries.Fires)if(fire.Interest.Definition.Id==camp.Site.Id)fire.BreakUp(Members.Select(m=>m.Pet.Id));
        Plays=true;lastPlayer=player;Message="Follow · Travelling together";Shared.Tick();
    }
    internal void PlaceMembers(System.Collections.Generic.IEnumerable<PartyMember> places)
    {
        foreach(var place in places)
            if(Members.FirstOrDefault(m=>m.Pet.Id==place.Id && !m.Held) is {} member)
            {
                var at=new Vector3(place.X,place.Y,place.Z);
                if(!nav.Safe(at) || Mathf.Abs(nav.Height(at.X,at.Z)-at.Y)>.4f || Members.Any(n=>n!=member && ExpeditionCompanion.Flat(n.Body.Position,at)<.35f))continue; // it keeps the place beside the player
                member.Body.Position=at;member.Body.ResetPhysicsInterpolation();member.SetIntent(ExpeditionIntent.Observe,at,2);
            }
    }
    internal void Restore(ExpeditionOrder order,Vector3 player){Order=order;if(order==ExpeditionOrder.Wait){anchor=nav.Nearest(Members.Count>0 ? Members[0].Body.Position : player);Message="Wait here · Exploring nearby";}}
}
