using Godot;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public partial class GardenGame
{
    // Applies pending Chao Editor edits to the live garden roster every .45 s when nothing protected is running.
    private void PollChaoEditor(float dt)
    {
        editorClock+=dt;
        if (editor!=null && editorClock>=.45f)
        {
            editorClock=0;
            try
            {
                var roster=new Dictionary<string,PetState> { ["main"]=pet };
                foreach (var egg in pet.GardenEggs)
                    if (egg.Hatched && egg.Chao!=null) roster.TryAdd(egg.Id,egg.Chao);
                var edited=editor.Poll(roster,!introductions.Active && !racing && transition<0 && offerTime<=0 && thinkTime<=0 && eatTime<=0 && !moriInFlight,EditorRhythmContext,ExpressionDiagnostics,CasualSocialDiagnostics,NavigationDiagnostics,CompanionWalkDiagnostics);
                if (edited!=null)
                {
                    if (editor.EditedTarget!="main")
                    {
                        var entry=pet.GardenEggs.Find(egg=>egg.Id==editor.EditedTarget);
                        if (entry!=null)
                        {
                            bool changedArt=entry.Chao?.Form!=edited.Form || entry.Chao?.LifeStage!=edited.LifeStage;
                            entry.Chao=edited;
                            if (changedArt)
                                world.GetChildren().OfType<GardenEgg>().FirstOrDefault(egg=>egg.Data==entry)?.RefreshArt();
                            if (machineResident?.Data==entry) machinePet=edited;
                        }
                    }
                    else
                    {
                        bool changedArt=pet.Form!=edited.Form || pet.LifeStage!=edited.LifeStage;
                        pet=edited;
                        if (machinePet!=null && machineResident==null) machinePet=pet;
                        if (changedArt)
                        {
                            casualSocial.Cancel(friend, "Visual model replaced"); companionWalk.Cancel(friend, "Visual model replaced");
                            friendArt.QueueFree();
                            friendArt=BuildLifeArt();
                        }
                    }
                    RebindGardenExecutors(editor.EditedTarget,edited);
                    expeditionTeam?.RefreshStates(pet);
                    SiteMission?.RefreshOwner(pet);
                    Save();
                    UpdateUi();
                }
            }
            catch (System.IO.IOException ex) { GD.PushWarning(ex.Message); }
        }
    }
}
