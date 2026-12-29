using System.Linq;
using Godot;

namespace Mori;

internal sealed partial class ExpeditionTeam
{
    internal PetState OwnerState=>owner;
    internal bool Waiting=>Order==ExpeditionOrder.Wait;
    // The camp takes over what they choose to do; bodies, needs and routes stay with the team.
    internal void EnterCamp(CampLife camp)
    {
        if(Camp!=null)return;
        EndGathering(true);Order=ExpeditionOrder.Follow;Plays=false;Discoveries.CancelAll("camp");Discoveries.AutoScan=false;Camp=camp;Message="Resting in the camp";
        float wait=.4f;
        foreach(var m in Members){m.Cancel(TamagochiActionOutcome.Interrupted,"camp");m.Partner=null;m.CancelWaterPlanning();m.Follow.Reset();m.SetIntent(ExpeditionIntent.Observe,m.Body.Position,wait+=.9f);}
        Shared.Tick();
    }
    internal void LeaveCamp(Vector3 player)
    {
        if(Camp is not {} camp)return;
        camp.End();Discoveries.CancelAll("camp ended");
        foreach(var m in Members)
        {
            m.Partner=null;m.Cancel(TamagochiActionOutcome.Interrupted,"The camp is over");
            m.SetIntent(ExpeditionIntent.Observe,m.Body.Position,1.2f);m.Follow.Reset();
        }
        camp.Fire.BreakUp(Members.Select(m=>m.Pet.Id));
        Camp=null;Discoveries.AutoScan=true;Plays=true;Order=ExpeditionOrder.Follow;lastPlayer=player;Message="Follow · Travelling together";Shared.Tick();
    }
    internal bool OnGoodTerms(ExpeditionCompanion a,ExpeditionCompanion b)=>owner.SocialLink(a.Pet.Id,b.Pet.Id,create:false) is not {} link || link.ScoreFrom(a.Pet.Id)>=0 && link.ScoreFrom(b.Pet.Id)>=0;
    // They really sat side by side: the shared rest counts when it ends.
    internal void RestedSideBySide(ExpeditionCompanion m){if(Shared.For(m.Pet.Id) is {Type:"ExpeditionSharedRest"} rest)restContact.Add(rest.Id);}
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
