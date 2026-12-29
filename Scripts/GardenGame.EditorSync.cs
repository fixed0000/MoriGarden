using Godot;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public partial class GardenGame
{
    // Applies pending Tamagochi Editor edits to the live garden roster at sub-second intervals when nothing protected is running.
    private bool duplicateWarned;
    // A second game on the same profile would overwrite the first one's saves.
    private bool DuplicateGame=>editor?.Duplicate==true;
    private void PollTamagochiEditor(float dt)
    {
        editorClock+=dt;
        if (editor!=null && editorClock>=.85f)
        {
            editorClock=0;
            try
            {
                var roster=new Dictionary<string,PetState> { ["main"]=pet };
                foreach (var egg in pet.GardenEggs)
                    if (egg.Tamagochi!=null) roster.TryAdd(egg.Id,egg.Tamagochi);
                var edited=editor.Poll(roster,!introductions.Active && !racing && transition<0 && offerTime<=0 && thinkTime<=0 && eatTime<=0 && !MainLayer.InFlight,EditorRhythmContext,ExpressionDiagnostics,CasualSocialDiagnostics,NavigationDiagnostics,CompanionWalkDiagnostics,zone==GardenZone.Garden);
                if (editor.PlayerChanged)
                {
                    // Star balance set from the editor on the live profile: save it and show it (shop, bag).
                    editor.PlayerChanged=false;Save();UpdateUi();
                }
                if (edited!=null)
                {
                    if (editor.EditedTarget!="main")
                    {
                        var entry=pet.GardenEggs.Find(egg=>egg.Id==editor.EditedTarget);
                        if (entry!=null)
                        {
                            bool changedArt=entry.Tamagochi?.Form!=edited.Form || entry.Tamagochi?.LifeStage!=edited.LifeStage || entry.Tamagochi?.Stage!=edited.Stage;
                            bool preserve=entry.Tamagochi?.CanAct==true && edited.CanAct;
                            entry.Tamagochi=edited;
                            if (GardenResidents.FirstOrDefault(egg=>egg.Data==entry) is {} resident)
                            {
                                if (changedArt) resident.RefreshArt(preserve);
                                else ImportedTamagochi.ApplyDevelopment(resident.Art,edited); // the look of its Alignment
                            }
                        }
                    }
                    else
                    {
                        bool changedArt=pet.Form!=edited.Form || pet.LifeStage!=edited.LifeStage || pet.Stage!=edited.Stage;
                        bool preserve=pet.CanAct && edited.CanAct;
                        pet=edited;
                        if (changedArt) ReplaceMoriModel(preserve);
                        else ImportedTamagochi.ApplyDevelopment(friendArt,pet);
                    }
                    RebindGardenExecutors(editor.EditedTarget,edited);
                    if(editor.CreatedId is {} createdId)AddEditorCreatedResident(createdId);
                    expeditionTeam?.RefreshStates(pet);
                    SiteMission?.RefreshOwner(pet);Place?.RefreshOwner(pet);
                    CaptureEggShells();SyncEggShells();
                    Save();
                    UpdateUi();
                }
            }
            catch (System.Exception ex) when (ex is System.IO.IOException or System.UnauthorizedAccessException) { GD.PushWarning(ex.Message); }
            if (editor.Duplicate && !duplicateWarned)
            {
                duplicateWarned=true;
                Notify("Another Mori window is already running this garden. This window will not save. Close it.",30);
            }
        }
    }
    // A Tamagochi created in the editor: one node, and only in the garden; elsewhere the record waits for
    // the next garden entry (the bridge itself refuses creation outside a free garden).
    internal GardenEgg? AddEditorCreatedResident(string createdId)=>
        pet.GardenEggs.Find(e=>e.Id==createdId) is {} created && !GardenResidents.Any(e=>e.Data.Id==createdId)
            ? AddResidentNode(created,new(created.X,created.Y,created.Z)) : null;

    // Mori's model is rebuilt for an edited form or stage. An acting Mori keeps its executors,
    // actions, pose authority and paw contacts (moved to the new model with the presentation);
    // only a change of what the body is cancels the shared activities.
    internal void ReplaceMoriModel(bool preserve)
    {
        if(!preserve)CancelSharedFor(friend, "Visual model replaced");
        var previousArt=friendArt;
        friendArt=BuildLifeArt();
        ImportedTamagochi.RebindPresentation(previousArt,friendArt,preserveInteraction:preserve);
        ImportedTamagochi.BindPresentation(friendArt,pet,MainLayer.Held,id:"main");
        previousArt.QueueFree();
    }
}
