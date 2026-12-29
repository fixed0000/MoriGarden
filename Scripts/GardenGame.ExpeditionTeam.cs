using System.Linq;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private ExpeditionTeam? expeditionTeam;
    private ExpeditionTeamUi teamUi=null!;
    private void BuildTeamUi()
    {
        BuildCompass();BuildCampUi();teamUi=new ExpeditionTeamUi();AddChild(teamUi);
        teamUi.Order=command=>{if(OnWalk && !paused && transition<0)expeditionTeam?.Command(command,player.Position);};
    }
    // Walking with a team: every expedition, and the beach when somebody came along.
    internal bool OnWalk=>zone==GardenZone.Expedition || zone==GardenZone.CoastalCove && expeditionTeam!=null;
    // A walk along the beach works as in the forest, only that the player may also go alone.
    private void ChooseBeachTeam()
    {
        teamUi.Show(pet,ids=>
        {
            pet.Expedition.BeachTeamIds=ExpeditionRoster.Resolve(pet,ids);
            BeginTransition(GardenZone.CoastalCove);
        },()=>{travel.Arrived();portalCooldown=1;Notify("Another time.");},"COASTAL COVE",alone:true);
    }
    private void ChooseExpeditionTeam()
    {
        teamUi.Show(pet,ids=>
        {
            pet.Expedition.LastTeamIds=ExpeditionRoster.Resolve(pet,ids);
            if(pet.Expedition.LastTeamIds.Count==0) { travel.Arrived();return; }
            BeginTransition(GardenZone.Expedition);
        },()=>{travel.Arrived();portalCooldown=1;Notify("Expedition cancelled.");});
    }
    private void RestoreExpeditionTeam()
    {
        expeditionTeam?.End("Team replaced");
        expeditionTeam=null;
        if(zone!=GardenZone.CoastalCove)pet.Expedition.BeachTeamIds.Clear();
        else if((pet.Expedition.BeachTeamIds=ExpeditionRoster.Resolve(pet,pet.Expedition.BeachTeamIds)).Count>0)
        {
            if(pet.Expedition.BeachTeamIds.Contains("main"))friend.Visible=false;
            expeditionTeam=new(world,pet,player.Position,members:pet.Expedition.BeachTeamIds);
        }
        if(zone!=GardenZone.Expedition)return;
        pet.Expedition.LastTeamIds=ExpeditionRoster.Resolve(pet,pet.Expedition.LastTeamIds);
        // Stage-one saves did not have a party. Choose one existing eligible pet safely.
        if(pet.Expedition.LastTeamIds.Count==0 && ExpeditionRoster.Free(pet).FirstOrDefault() is {} first)
            pet.Expedition.LastTeamIds.Add(first.Id);
        friend.Visible=false;
        // Only wild Pets live at the Hidden Shrine: the own ones wait at the gate and come along again on the way back.
        expeditionTeam=new(world,pet,player.Position,members:travel.ExpeditionArea==WorldCatalog.Shrine ? System.Array.Empty<string>() : null);
    }
}
