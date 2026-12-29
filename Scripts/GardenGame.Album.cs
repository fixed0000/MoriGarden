using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// G.5: every Tamagochi's own drawing album, opened from the Tamagochi info panel beside Memories. Thumbnails are
// rendered lazily from each record (seed + algorithm version), cached by id while the album is open and
// released when it closes; the records themselves are never touched here.
public partial class GardenGame
{
    private const int AlbumColumns=3,AlbumRows=3,AlbumPage=AlbumColumns*AlbumRows;
    private const int ThumbWidth=96,ThumbHeight=72,PreviewWidth=256,PreviewHeight=192;
    private Panel albumPanel=null!;
    private OptionButton albumPetPicker=null!;
    private Label albumCount=null!,albumPageLabel=null!;
    private TextureRect albumPreview=null!;
    private RichTextLabel albumInfo=null!;
    private readonly List<TextureButton> albumThumbs=new();
    private readonly List<ExpeditionPet> albumRoster=new();
    private readonly Dictionary<string,ImageTexture> albumThumbCache=new(StringComparer.Ordinal);
    private ImageTexture? albumPreviewTexture;
    private List<TamagochiDrawingRecord> albumShown=new();
    private int albumPageIndex;
    private string? albumSelected;
    private bool albumOpen;
    internal bool AlbumOpen=>albumOpen;
    internal int AlbumCachedThumbnails=>albumThumbCache.Count;
    internal string? AlbumSelectedId=>albumSelected;

    private void BuildAlbumUi(Control ui)
    {
        var open=new Button { Text="Album",Position=new(153,492),Size=new(105,32) };details.AddChild(open);open.Pressed+=()=>OpenAlbum();
        albumPanel=Panel(ui,new(330,135,620,465),new Color(.97f,.95f,.89f,.95f));albumPanel.MouseFilter=Control.MouseFilterEnum.Stop;albumPanel.Hide();
        Text(albumPanel,"DRAWING ALBUM",23,new(22,16,470,35),GardenArt.Ink);
        var close=new Button {Text="Close",Position=new(500,18),Size=new(96,32)};albumPanel.AddChild(close);close.Pressed+=CloseAlbum;
        albumPetPicker=new OptionButton {Position=new(22,63),Size=new(400,38)};albumPanel.AddChild(albumPetPicker);albumPetPicker.ItemSelected+=_=>{albumPageIndex=0;albumSelected=null;RefreshAlbum();};
        albumCount=Text(albumPanel,"",15,new(434,69,170,28),GardenArt.Ink);
        for(int i=0;i<AlbumPage;i++)
        {
            int slot=i;
            var thumb=new TextureButton {Position=new(22+(i%AlbumColumns)*(ThumbWidth+8),112+(i/AlbumColumns)*(ThumbHeight+8)),
                Size=new(ThumbWidth,ThumbHeight),IgnoreTextureSize=true,StretchMode=TextureButton.StretchModeEnum.KeepAspectCentered};
            thumb.Pressed+=()=>SelectAlbumSlot(slot);albumPanel.AddChild(thumb);albumThumbs.Add(thumb);
        }
        var previous=new Button {Text="<",Position=new(22,358),Size=new(44,32)};albumPanel.AddChild(previous);previous.Pressed+=()=>TurnAlbumPage(-1);
        var next=new Button {Text=">",Position=new(266,358),Size=new(44,32)};albumPanel.AddChild(next);next.Pressed+=()=>TurnAlbumPage(1);
        albumPageLabel=Text(albumPanel,"",15,new(72,362,188,26),GardenArt.Ink);albumPageLabel.HorizontalAlignment=HorizontalAlignment.Center;
        var frame=Panel(albumPanel,new(334,108,PreviewWidth+12,PreviewHeight+12),new Color(.78f,.7f,.56f,1));
        albumPreview=new TextureRect {Position=new(6,6),Size=new(PreviewWidth,PreviewHeight),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered};frame.AddChild(albumPreview);
        albumInfo=new RichTextLabel {Position=new(334,316),Size=new(270,138),BbcodeEnabled=false,ScrollActive=true};
        albumInfo.AddThemeColorOverride("default_color",GardenArt.Ink);albumInfo.AddThemeFontSizeOverride("normal_font_size",15);albumPanel.AddChild(albumInfo);
        var hint=Text(albumPanel,"Drawings made in the garden are kept here.",13,new(22,400,300,48),GardenArt.Ink);hint.AutowrapMode=TextServer.AutowrapMode.WordSmart;
    }
    internal void OpenAlbum(string? tamagochiId=null)
    {
        if(memoriesOpen){memoriesOpen=false;memoriesPanel.Hide();}
        albumRoster.Clear();albumRoster.AddRange(ExpeditionRoster.Available(pet));albumPetPicker.Clear();
        foreach(var member in albumRoster)albumPetPicker.AddItem(member.State.Name);
        int selected=tamagochiId!=null ? albumRoster.FindIndex(m=>m.Id==tamagochiId)
            : heldEgg?.Tamagochi is {} held ? albumRoster.FindIndex(m=>ReferenceEquals(m.State,held)) : 0;
        if(albumRoster.Count>0)albumPetPicker.Select(Math.Max(0,selected));
        albumPageIndex=0;albumSelected=null;albumOpen=true;albumPanel.Show();RefreshAlbum();albumPetPicker.GrabFocus();
    }
    internal void CloseAlbum()
    {
        albumOpen=false;albumPanel.Hide();
        // Free the rendered pictures: they are cheap to make again from the records.
        foreach(var thumb in albumThumbs)thumb.TextureNormal=null;
        albumPreview.Texture=null;albumThumbCache.Clear();albumPreviewTexture=null;albumShown=new();albumSelected=null;
    }
    private ExpeditionPet? AlbumMember=>albumPetPicker.Selected>=0 && albumPetPicker.Selected<albumRoster.Count ? albumRoster[albumPetPicker.Selected] : null;
    private void TurnAlbumPage(int step)
    {
        int pages=Math.Max(1,(albumShown.Count+AlbumPage-1)/AlbumPage);
        albumPageIndex=Math.Clamp(albumPageIndex+step,0,pages-1);RefreshAlbum();
    }
    private void SelectAlbumSlot(int slot)
    {
        int index=albumPageIndex*AlbumPage+slot;
        if(index<albumShown.Count){albumSelected=albumShown[index].Id;RefreshAlbumPreview();}
    }
    internal void SelectAlbumDrawing(string id){albumSelected=id;int index=albumShown.FindIndex(r=>r.Id==id);if(index>=0)albumPageIndex=index/AlbumPage;RefreshAlbum();}
    private void RefreshAlbum()
    {
        var member=AlbumMember;
        albumShown=member?.State.Drawings.OrderByDescending(r=>r.CreatedAt).ThenByDescending(r=>r.Id,StringComparer.Ordinal).ToList() ?? new();
        int pages=Math.Max(1,(albumShown.Count+AlbumPage-1)/AlbumPage);albumPageIndex=Math.Clamp(albumPageIndex,0,pages-1);
        albumCount.Text=member==null ? "" : $"{albumShown.Count} / {TamagochiAlbum.Capacity} drawings";
        albumPageLabel.Text=$"Page {albumPageIndex+1} / {pages}";
        // Only this page's pictures are made; pictures of other pages are dropped from the cache.
        var visible=albumShown.Skip(albumPageIndex*AlbumPage).Take(AlbumPage).ToList();
        foreach(var id in albumThumbCache.Keys.Where(id=>visible.All(r=>r.Id!=id) && id!=albumSelected).ToArray())albumThumbCache.Remove(id);
        for(int i=0;i<AlbumPage;i++)
        {
            var thumb=albumThumbs[i];
            if(i<visible.Count){thumb.Show();thumb.TextureNormal=AlbumThumbnail(visible[i]);thumb.TooltipText=visible[i].Title;}
            else{thumb.TextureNormal=null;thumb.Hide();}
        }
        if(albumSelected==null || albumShown.All(r=>r.Id!=albumSelected))albumSelected=visible.FirstOrDefault()?.Id;
        RefreshAlbumPreview();
    }
    private ImageTexture AlbumThumbnail(TamagochiDrawingRecord record)
    {
        if(!albumThumbCache.TryGetValue(record.Id,out var texture))
            albumThumbCache[record.Id]=texture=DrawingTexture(record,ThumbWidth*2,ThumbHeight*2);
        return texture;
    }
    internal static ImageTexture DrawingTexture(TamagochiDrawingRecord record,int width,int height)
    {
        var canvas=DrawingCanvas.Render(TamagochiDrawingComposer.Compose(record),width,height);
        return ImageTexture.CreateFromImage(Image.CreateFromData(canvas.Width,canvas.Height,false,Image.Format.Rgba8,canvas.Pixels));
    }
    private void RefreshAlbumPreview()
    {
        var member=AlbumMember;var record=albumShown.FirstOrDefault(r=>r.Id==albumSelected);
        for(int i=0;i<albumThumbs.Count;i++)
        {
            int index=albumPageIndex*AlbumPage+i;
            albumThumbs[i].Modulate=index<albumShown.Count && albumShown[index].Id==albumSelected ? Colors.White : new Color(.9f,.9f,.9f,.85f);
        }
        if(record==null)
        {
            albumPreview.Texture=null;albumPreviewTexture=null;
            albumInfo.Text=member==null ? "" : AlbumEmptyText(member);
            return;
        }
        albumPreviewTexture=DrawingTexture(record,PreviewWidth*2,PreviewHeight*2);albumPreview.Texture=albumPreviewTexture;
        var time=TimeSpan.FromSeconds(Math.Max(0,record.CreatedAt));
        var lines=new List<string>{record.Title,$"By {record.AuthorName}",
            $"Theme: {TamagochiDrawingThemes.ThemeLabel(record.Theme)}",$"Drawing level {record.Level}",
            $"Drawn at garden time {(int)time.TotalHours:00}:{time:mm\\:ss}"};
        if(TamagochiDrawingComposer.Story(record) is {Length:>0} story)lines.Insert(1,story);
        if(!string.IsNullOrEmpty(record.MemoryText))lines.Add("Remembering: "+record.MemoryText);
        albumInfo.Text=string.Join("\n",lines);
    }
    private static string AlbumEmptyText(ExpeditionPet member)=>
        TamagochiCreativeSkills.Level(member.State,TamagochiCreativeSkills.Drawing)<=0
            ? $"{member.State.Name} has not learned to draw yet. Drawing lessons are held at the Academy."
            : $"{member.State.Name} has not finished a drawing yet.";
}
