using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// G.5: what the garden tells the drawing Tamagochi (the Tamagochi each one knows, through the owner's single
// relationship record; each Tamagochi's own colour; the garden's clock) and the notice when an album is full.
public partial class GardenGame
{
    private bool drawingWorldBound;
    private void BindDrawingWorld()
    {
        if(drawingWorldBound)return;
        drawingWorldBound=true;
        TamagochiDrawing.PeersOf=DrawingPeers;
        TamagochiDrawing.TintOf=id=>DrawingTint(id);
        TamagochiDrawing.LookOf=DrawingLook;
        TamagochiDrawing.GardenClock=()=>pet.GardenSeconds;
        TamagochiDrawing.Finished=(tamagochi,record,kept)=>
        {
            if(!kept && TamagochiAlbum.Full(tamagochi))Notify($"{tamagochi.Name}'s album is full ({TamagochiAlbum.Capacity} drawings). The new drawing was not kept.",6);
        };
        TamagochiAlbum.InProgress=id=>TamagochiDrawingStage.OfId(id) is {} d ? new(d.Title,d.Theme,d.Phase,d.Progress,d.Level) : null;
        TamagochiDanceBook.InProgress=id=>TamagochiDanceStage.OfId(id) is {} n ? new(n.Performance.Title,n.Phase,n.Progress,n.Performance.Level,n.Performance.Sitting,n.Watchers) : null;
        TamagochiDanceWatcher.Affection=(watcher,dancer)=>pet.SocialLinks.FirstOrDefault(l=>l.Matches(watcher,dancer))?.ScoreFrom(watcher) ?? 0;
        TamagochiDrawingWatcher.Affection=(watcher,drawer)=>pet.SocialLinks.FirstOrDefault(l=>l.Matches(watcher,drawer))?.ScoreFrom(watcher) ?? 0;
    }
    private IReadOnlyList<DrawingPeer> DrawingPeers(string id)
    {
        var list=new List<DrawingPeer>();
        foreach(var member in ExpeditionRoster.Available(pet))
        {
            if(member.Id==id)continue;
            var link=pet.SocialLinks.FirstOrDefault(l=>l.Matches(id,member.Id));
            if(link is not {Met:true})continue;
            list.Add(new(member.Id,member.State.Name,DrawingTint(member.Id),link.ScoreFrom(id),link.Partner));
        }
        return list;
    }
    // How one of the garden's pets looks right now, read from its model: colours, eyes, mouth, age and growth.
    internal PetLook? DrawingLook(string id)
    {
        var state=id=="main" ? pet : pet.GardenEggs.FirstOrDefault(e=>e.Id==id)?.Tamagochi;
        if(state==null)return null;
        var art=id=="main" ? friendArt : GardenResidents.FirstOrDefault(e=>e.Data.Id==id)?.Art;
        var look=PetLook.Plain(DrawingTint(id));look.Child=!state.Grown;look.Size=TamagochiFigure.Of(state).Size;
        if(id!="main")look.Iris=ImportedTamagochi.IrisFor(pet.GardenEggs.First(e=>e.Id==id).Color).ToHtml(false);
        else if(!MainUnpainted)look.Iris=ImportedTamagochi.IrisFor(MainTamagochiColor).ToHtml(false);
        if(id=="main" && MainUnpainted && !ImportedTamagochi.FirstModel){look.Body=ImportedTamagochi.DefaultSkin.ToHtml(false);look.Paws=ImportedTamagochi.DefaultPaws.ToHtml(false);}
        ImportedTamagochi.ReadLook(art is {} shown && GodotObject.IsInstanceValid(shown) ? shown : null,look);
        look.Mouth=(int)ImportedTamagochi.MouthOf(id,state);
        return look;
    }
    // A Tamagochi's own colour for a drawing of it: its body material if it has a plain colour, otherwise the
    // colour of the egg it hatched from.
    private string DrawingTint(string id)
    {
        Node3D? art=id=="main" ? friendArt : GardenResidents.FirstOrDefault(e=>e.Data.Id==id)?.Art;
        if(art!=null && GodotObject.IsInstanceValid(art))
            foreach(var mesh in art.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>().Where(m=>m.Name.ToString().Contains("Body") || m.Name.ToString().StartsWith("Head_")))
                if(mesh.GetActiveMaterial(0) is BaseMaterial3D {AlbedoTexture:null} material && material.AlbedoColor.V<.97f && material.AlbedoColor.S>.12f)
                    return material.AlbedoColor.ToHtml(false);
        if(id=="main" && MainUnpainted && !ImportedTamagochi.FirstModel)return ImportedTamagochi.DefaultSkin.ToHtml(false);
        string color=id=="main" ? MainTamagochiColor : pet.GardenEggs.FirstOrDefault(e=>e.Id==id)?.Color ?? "White";
        return GardenEgg.Pigment(color).ToHtml(false);
    }
}
