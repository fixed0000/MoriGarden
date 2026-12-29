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
                DrawEditorLooks();
                if (edited!=null)
                {
                    if (editor.EditedTarget!="main")
                    {
                        var entry=pet.GardenEggs.Find(egg=>egg.Id==editor.EditedTarget);
                        if (entry!=null)
                        {
                            bool changedArt=entry.Tamagochi?.Form!=edited.Form || entry.Tamagochi?.LifeStage!=edited.LifeStage || entry.Tamagochi?.Stage!=edited.Stage || !SameCoat(entry.Tamagochi,edited);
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
                        bool changedArt=pet.Form!=edited.Form || pet.LifeStage!=edited.LifeStage || pet.Stage!=edited.Stage || !SameCoat(pet,edited);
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
    // Two genotypes may look alike; the model is made anew only when something on it would be different.
    private static bool SameCoat(PetState? a,PetState b)=>a?.Genome is {} x && b.Genome is {} y ? x.Colour.Shown==y.Colour.Shown && x.TwoTone==y.TwoTone && x.Shiny.Shown==y.Shiny.Shown : a?.Genome==b.Genome;

    // ---- Pictures of a coat for the DNA tab: the real model in a small window of its own, one at a time. ----
    private readonly System.Collections.Generic.Queue<TamagochiEditorLook> editorLooks=new();
    private bool drawingLook;
    internal int EditorLooksDrawn {get;private set;}
    private async void DrawEditorLooks()
    {
        foreach(var look in editor!.TakeLooks())if(!editorLooks.Contains(look))editorLooks.Enqueue(look);
        if(drawingLook || editorLooks.Count==0 || DisplayServer.GetName()=="headless")return;
        drawingLook=true;
        try
        {
            while(editorLooks.TryDequeue(out var look))
            {
                var png=await DrawEditorLook(look);if(png==null || !IsInsideTree())return;
                editor?.KeepLook(look,png);EditorLooksDrawn++;
            }
        }
        finally{drawingLook=false;}
    }
    private async System.Threading.Tasks.Task<List<(string,byte[])>?> DrawEditorLook(TamagochiEditorLook look)
    {
        var port=new SubViewport{Name="EditorLook",Size=new(264,330),OwnWorld3D=true,TransparentBg=true,Msaa3D=Viewport.Msaa.Msaa4X,RenderTargetUpdateMode=SubViewport.UpdateMode.Always};AddChild(port);
        port.AddChild(new WorldEnvironment{Environment=new(){BackgroundMode=Godot.Environment.BGMode.ClearColor,AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=new("e6ecf2"),AmbientLightEnergy=.6f}});
        port.AddChild(new DirectionalLight3D{RotationDegrees=new(-46,-34,0),LightEnergy=1.05f});
        var eye=new Camera3D{Fov=26,Current=true};port.AddChild(eye);var holder=new Node3D();port.AddChild(holder);
        var state=look.Sitter();var art=GardenEgg.BuildTamagochiArt(holder,state,look.Colour);
        if(state.IsEgg){eye.Position=new(.3f,.52f,1.5f);eye.LookAtFromPosition(eye.Position,new(0,.21f,0));}
        else
        {
            ImportedTamagochi.BindPresentation(art,state,false,"editor-look");(art as ImportedTamagochi)?.HoldBlink();
            TamagochiFigure.Portrait(eye,new(.54f,.44f,1.26f),new(0,.232f,0),state);
        }
        var tree=GetTree();for(int i=0;i<5 && IsInsideTree();i++)await ToSignal(tree,SceneTree.SignalName.ProcessFrame);
        if(!GodotObject.IsInstanceValid(port) || !IsInsideTree())return null;
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        if(!GodotObject.IsInstanceValid(port))return null;
        var picture=port.GetTexture().GetImage();port.QueueFree();var sizes=new List<(string,byte[])>{("",picture.SavePngToBuffer())};
        foreach(var (name,width) in new[]{("-card",80),("-icon",25)}){var small=(Image)picture.Duplicate();small.Resize(width,width*5/4,Image.Interpolation.Lanczos);sizes.Add((name,small.SavePngToBuffer()));}
        return sizes;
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
