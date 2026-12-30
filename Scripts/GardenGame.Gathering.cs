using System;
using System.Linq;
using Godot;

namespace Mori;

// Nobody is left behind: before the way to another place, a scene of the story or a camp everybody comes to the player.
public partial class GardenGame
{
    private sealed record PendingGathering(string What,Action Then,Action? Dropped,Vector3 At);
    private PendingGathering? gathering;
    private CompanionCompass compass=null!;
    private AudioStreamPlayer3D? farVoice;
    internal bool GatheringTeam=>gathering!=null;

    // At once when everybody is here; otherwise as soon as they have come. Going away from the place takes it back.
    private void GatherTeam(string what,Action then,Action? dropped=null)
    {
        if(gathering!=null)return;
        if(expeditionTeam is not {} team || team.Members.All(m=>team.Assembled(m,player.Position))){then();return;}
        gathering=new(what,then,dropped,player.Position);team.BeginGathering(what);Notify(what+" · Waiting for everybody",3);
    }
    private void AdvanceGathering()
    {
        if(gathering is not {} plan)return;
        if(expeditionTeam is not {} team || team.Ended){gathering=null;return;}
        // First of all: who has walked away from the gate does not go through it any more.
        if(FlatDistance(player.Position,plan.At)>5){gathering=null;team.EndGathering(false);plan.Dropped?.Invoke();Notify("You stay here for now.",3);return;}
        var missing=team.Missing(player.Position).ToArray();
        if(missing.Length==0)
        {
            // While something is still in the hands or on its way the place stays as it is.
            if(pickingItem || releasePose>0)return;
            gathering=null;team.EndGathering(true);plan.Then();return;
        }
        var stuck=missing.Where(m=>m.Follow.Stage==FollowStage.Cut).ToArray();
        string text=stuck.Length>0 ? $"{stuck[0].Pet.State.Name} finds no way to you. Go back for it: call from nearer, or carry it." :
            "Waiting for "+string.Join(", ",missing.Select(m=>$"{m.Pet.State.Name} · {FlatDistance(m.Body.Position,player.Position):0} m"));
        Notify(plan.What+" · "+text,1);
    }
    // Any scene that is shown on the way: first everybody, then the scene.
    private void PlaySceneTogether(System.Collections.Generic.IEnumerable<CinemaShot> shots,string title,string line,Action? after=null)=>GatherTeam(title,()=>PlayScene(shots,title,line,after));

    private void BuildCompass(){var layer=new CanvasLayer { Name="Compass",Layer=3 };AddChild(layer);layer.AddChild(compass=new CompanionCompass { Name="CompanionCompass" });}
    private void UpdateCompass(float dt)
    {
        bool on=OnWalk && !paused && transition<0 && !ShowingScene && !PhotoActive && !HidePlaying && !teamUi.Choosing && !JournalOpen && !memoriesOpen && !albumOpen && !StadiumBlocking && expeditionTeam?.Camp==null;
        compass.Refresh(expeditionTeam,camera,on,dt);
        if(!on || DisplayServer.GetName()=="headless")return;
        // Its own voice does not reach that far: the call is heard from its direction, softly.
        foreach(var m in expeditionTeam!.Members)if(m.Follow.CallsNow && m.Follow.Distance>12)
        {
            if(farVoice==null || !IsInstanceValid(farVoice)){farVoice=new AudioStreamPlayer3D { Name="FarVoice",Stream=TamagochiSounds.Voice,VolumeDb=-19,MaxDistance=30 };AddChild(farVoice);}
            farVoice.GlobalPosition=camera.GlobalPosition+(m.Body.GlobalPosition-camera.GlobalPosition).Normalized()*6;farVoice.PitchScale=m.Pet.State.Stage==PetState.Child ? 1.2f : 1.02f;farVoice.Play();break;
        }
    }
}
