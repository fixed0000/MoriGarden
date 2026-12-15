using Godot;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

public partial class GardenGame
{
    // Applies pending Chao Editor edits to the live garden roster at sub-second intervals when nothing protected is running.
    private bool duplicateWarned;
    // A second game on the same profile would overwrite the first one's saves.
    private bool DuplicateGame=>editor?.Duplicate==true;
    private void PollChaoEditor(float dt)
    {
        editorClock+=dt;
        if (editor!=null && editorClock>=.85f)
        {
            editorClock=0;
            try
            {
                var roster=new Dictionary<string,PetState> { ["main"]=pet };
                foreach (var egg in pet.GardenEggs)
                    if (egg.Chao!=null) roster.TryAdd(egg.Id,egg.Chao);
                var edited=editor.Poll(roster,!introductions.Active && !racing && transition<0 && offerTime<=0 && thinkTime<=0 && eatTime<=0 && !moriInFlight,EditorRhythmContext,ExpressionDiagnostics,CasualSocialDiagnostics,NavigationDiagnostics,CompanionWalkDiagnostics,zone==GardenZone.Garden);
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
                            bool changedArt=entry.Chao?.Form!=edited.Form || entry.Chao?.LifeStage!=edited.LifeStage;
                            bool preserve=entry.Chao?.CanAct==true && edited.CanAct;
                            entry.Chao=edited;
                            if (changedArt && GardenResidents.FirstOrDefault(egg=>egg.Data==entry) is {} resident)
                                resident.RefreshArt(preserve);
                            if (machineResident?.Data==entry) machinePet=edited;
                        }
                    }
                    else
                    {
                        bool changedArt=pet.Form!=edited.Form || pet.LifeStage!=edited.LifeStage;
                        bool preserve=pet.CanAct && edited.CanAct;
                        pet=edited;
                        if (machinePet!=null && machineResident==null) machinePet=pet;
                        if (changedArt) ReplaceMoriModel(preserve);
                    }
                    RebindGardenExecutors(editor.EditedTarget,edited);
                    if(editor.CreatedId is {} createdId)AddEditorCreatedResident(createdId);
                    expeditionTeam?.RefreshStates(pet);
                    SiteMission?.RefreshOwner(pet);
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
    // A Chao created in the editor: one node, and only in the garden; elsewhere the record waits for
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
        ImportedChao.RebindPresentation(previousArt,friendArt,preserveInteraction:preserve);
        ImportedChao.BindPresentation(friendArt,pet,carrying,id:"main");
        previousArt.QueueFree();
    }
}
