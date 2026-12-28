using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mori;

// G.5: what the garden tells the drawing Chao (the Chao each one knows, through the owner's single
// relationship record; each Chao's own colour; the garden's clock) and the notice when an album is full.
public partial class GardenGame
{
    private bool drawingWorldBound;
    private void BindDrawingWorld()
    {
        if(drawingWorldBound)return;
        drawingWorldBound=true;
        ChaoDrawing.PeersOf=DrawingPeers;
        ChaoDrawing.TintOf=id=>DrawingTint(id);
        ChaoDrawing.LookOf=DrawingLook;
        ChaoDrawing.GardenClock=()=>pet.GardenSeconds;
        ChaoDrawing.Finished=(chao,record,kept)=>
        {
            if(!kept && ChaoAlbum.Full(chao))Notify($"{chao.Name}'s album is full ({ChaoAlbum.Capacity} drawings). The new drawing was not kept.",6);
        };
        ChaoAlbum.InProgress=id=>ChaoDrawingStage.OfId(id) is {} d ? new(d.Title,d.Theme,d.Phase,d.Progress,d.Level) : null;
        ChaoDanceBook.InProgress=id=>ChaoDanceStage.OfId(id) is {} n ? new(n.Performance.Title,n.Phase,n.Progress,n.Performance.Level,n.Performance.Sitting,n.Watchers) : null;
        ChaoDanceWatcher.Affection=(watcher,dancer)=>pet.SocialLinks.FirstOrDefault(l=>l.Matches(watcher,dancer))?.ScoreFrom(watcher) ?? 0;
        ChaoDrawingWatcher.Affection=(watcher,drawer)=>pet.SocialLinks.FirstOrDefault(l=>l.Matches(watcher,drawer))?.ScoreFrom(watcher) ?? 0;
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
        var state=id=="main" ? pet : pet.GardenEggs.FirstOrDefault(e=>e.Id==id)?.Chao;
        if(state==null)return null;
        var art=id=="main" ? friendArt : GardenResidents.FirstOrDefault(e=>e.Data.Id==id)?.Art;
        var look=PetLook.Plain(DrawingTint(id));look.Child=state.Form=="seed";look.Size=look.Child ? .91f : 1.06f;
        if(id!="main")look.Iris=ImportedChao.IrisFor(pet.GardenEggs.First(e=>e.Id==id).Color).ToHtml(false);
        if(id=="main" && MainChaoColor=="White" && !ImportedChao.FirstModel){look.Body=ImportedChao.DefaultSkin.ToHtml(false);look.Paws=ImportedChao.DefaultPaws.ToHtml(false);}
        ImportedChao.ReadLook(art is {} shown && GodotObject.IsInstanceValid(shown) ? shown : null,look);
        look.Mouth=(int)ImportedChao.MouthOf(id,state);
        return look;
    }
    // A Chao's own colour for a drawing of it: its body material if it has a plain colour, otherwise the
    // colour of the egg it hatched from.
    private string DrawingTint(string id)
    {
        Node3D? art=id=="main" ? friendArt : GardenResidents.FirstOrDefault(e=>e.Data.Id==id)?.Art;
        if(art!=null && GodotObject.IsInstanceValid(art))
            foreach(var mesh in art.FindChildren("*","MeshInstance3D",true,false).OfType<MeshInstance3D>().Where(m=>m.Name.ToString().Contains("Body") || m.Name.ToString().StartsWith("Head_")))
                if(mesh.GetActiveMaterial(0) is BaseMaterial3D {AlbedoTexture:null} material && material.AlbedoColor.V<.97f && material.AlbedoColor.S>.12f)
                    return material.AlbedoColor.ToHtml(false);
        if(id=="main" && !ImportedChao.FirstModel)return ImportedChao.DefaultSkin.ToHtml(false);
        string color=id=="main" ? MainChaoColor : pet.GardenEggs.FirstOrDefault(e=>e.Id==id)?.Color ?? "White";
        return GardenEgg.Pigment(color).ToHtml(false);
    }
}
