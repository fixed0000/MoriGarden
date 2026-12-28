using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The page of gifts: a box with twelve places for the little things the Pets have brought.
internal sealed partial class ExpeditionJournalUi
{
    private readonly Dictionary<string,(Panel Card,TextureRect Picture,Label Title,Label Text,Label When)> gifts=new(StringComparer.Ordinal);
    private static readonly Dictionary<string,ImageTexture> giftPictures=new(StringComparer.Ordinal);
    private Control giftsPage=null!;
    private Button giftsTab=null!;
    private bool takingGifts;
    internal bool GiftsOpen=>Open && giftsPage.Visible;
    private event Action? GiftReady;
    internal int GiftPictures=>giftPictures.Count;
    internal string GiftText(string id)=>gifts[id] is var g ? g.Title.Text+" | "+g.Text.Text+" | "+g.When.Text : "";
    private void BuildGifts(Control book)
    {
        giftsPage=new Control { MouseFilter=Control.MouseFilterEnum.Ignore,Visible=false };Add(book,giftsPage,new(0,0,1080,660));
        for(int i=0;i<ExpeditionKeepsakes.All.Count;i++)
        {
            var gift=ExpeditionKeepsakes.All[i];int side=i%6/3,row=i/6;
            var card=Box(giftsPage,new((side==0 ? 46 : 572)+i%3*159,96+row*270,150,258),new("fbf6e8"),10,Line,1);
            Box(card,new(9,9,132,118),new("e3d3ab"),8,Line,1);
            var picture=Add(card,new TextureRect { ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=Control.MouseFilterEnum.Ignore },new(13,11,124,114));
            var title=Wrapped(card,"",16,new(8,131,134,24),Ink);var text=Wrapped(card,"",13,new(10,157,130,62),Faint);var when=Wrapped(card,"",12,new(8,222,134,30),Ink);
            foreach(var label in new[]{title,text,when})label.HorizontalAlignment=HorizontalAlignment.Center;foreach(var label in new[]{text,when})label.AddThemeConstantOverride("line_spacing",-2);
            gifts[gift.Id]=(card,picture,title,text,when);
        }
    }
    private void HideGifts(){giftsPage.Hide();Dress(giftsTab,new("ece0c2"),new("fbf6e8"),Red);}
    internal void TurnToGifts()
    {
        if(owner==null)return;
        HidePhotos();findsPage.Hide();mapPage.Hide();petsPage.Hide();momentsPage.Hide();ClearPortrait();giftsPage.Show();stage.RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled;
        foreach(var tab in new[]{findsTab,petsTab,momentsTab,mapTab})Dress(tab,new("ece0c2"),new("fbf6e8"),Red);Dress(giftsTab,new Color("ffffff"),new("fbf6e8"),Red);
        var names=Household(owner).ToDictionary(p=>p.Id,p=>p.State.Name,StringComparer.Ordinal);
        foreach(var gift in ExpeditionKeepsakes.All)
        {
            var (card,picture,title,text,when)=gifts[gift.Id];bool have=owner.Expedition.Keepsakes.TryGetValue(gift.Id,out var record);
            card.AddThemeStyleboxOverride("panel",Style(have ? new("fffdf4") : new("efe5cb"),10,Line,have ? 2 : 1));
            if(giftPictures.TryGetValue(gift.Id,out var image))picture.Texture=image;picture.Modulate=have ? Colors.White : new(.10f,.09f,.07f,.16f);
            title.Text=have ? gift.Title : "?";title.AddThemeColorOverride("font_color",have ? Ink : Faint);
            text.Text=have ? gift.Note : ExpeditionKeepsakes.Where(gift.Place);
            when.Text=have ? "From "+(names.GetValueOrDefault(record!.Pet) is { Length:>0 } name ? name : "a Pet")+(record.Times>1 ? $"  ·  {record.Times} times" : "") : "";
        }
        int seen=ExpeditionKeepsakes.Seen(owner.Expedition);
        progressText.Text=seen==0 ? "Sometimes a Pet brings you something" : $"Windfall Meadow  ·  {seen} of {ExpeditionKeepsakes.All.Count} gifts";
        TakeGiftPictures();
    }
    private async void TakeGiftPictures()
    {
        if(takingGifts || giftPictures.Count==ExpeditionKeepsakes.All.Count || DisplayServer.GetName()=="headless")return;takingGifts=true;
        var port=new SubViewport { Size=new(248,228),OwnWorld3D=true,TransparentBg=true,Msaa3D=Viewport.Msaa.Msaa4X,RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled };AddChild(port);Light(port);
        foreach(var gift in ExpeditionKeepsakes.All)
        {
            if(giftPictures.ContainsKey(gift.Id))continue;
            var model=Show(port,gift.Model);model.Rotation=new(.55f,.35f,0);port.RenderTargetUpdateMode=SubViewport.UpdateMode.Once;
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            if(!IsInsideTree())return;
            var image=port.GetTexture().GetImage();model.QueueFree();port.RemoveChild(model);
            giftPictures[gift.Id]=ImageTexture.CreateFromImage(image);gifts[gift.Id].Picture.Texture=giftPictures[gift.Id];GiftReady?.Invoke();
        }
        port.QueueFree();takingGifts=false;
    }
}
