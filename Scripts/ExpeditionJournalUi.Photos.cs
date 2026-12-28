using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Mori;

// The pictures taken on the walks: the chosen one on the left, all of them on the right, the newest first.
internal sealed partial class ExpeditionJournalUi
{
    private const int PhotosPerPage=9;
    internal string? PhotoFolder { get; set; }
    private Control photosPage=null!;
    private Button photosTab=null!,photoRemove=null!,photoBack=null!,photoNext=null!;
    private Panel photoFrame=null!;
    private TextureRect photoLarge=null!;
    private Label photoCaption=null!,photoPlace=null!,photoEmpty=null!,photoPages=null!;
    private readonly List<(Button Button,TextureRect Picture)> photoCells=new();
    private readonly Dictionary<string,ImageTexture?> photoSmall=new(StringComparer.Ordinal);
    private IReadOnlyList<string> photos=Array.Empty<string>();
    private int photoPage;
    private bool photoSure;
    internal string? SelectedPhoto { get; private set; }
    internal bool PhotosOpen=>Open && photosPage.Visible;
    internal int PhotoCount=>photos.Count;
    internal string PhotoText=>photoCaption.Text+" | "+photoPlace.Text;
    private void BuildPhotos()
    {
        photoFrame=Box(photosPage,new(52,106,462,440),new("fffdf6"),3,Line,1);photoFrame.PivotOffset=new(231,220);photoFrame.RotationDegrees=-1.4f;
        photoLarge=Add(photoFrame,new TextureRect { ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=Control.MouseFilterEnum.Ignore },new(16,16,430,323));
        photoCaption=Say(photoFrame,"",22,new(16,352,430,32),Ink);photoPlace=Say(photoFrame,"",15,new(16,390,430,24),Faint);foreach(var label in new[]{photoCaption,photoPlace}){label.HorizontalAlignment=HorizontalAlignment.Center;label.ClipText=true;}
        photoRemove=Add(photosPage,new Button { Text="Remove" },new(208,580,150,34));Dress(photoRemove,new("ece0c2"),new("fbf6e8"),Red);photoRemove.Pressed+=RemovePhoto;
        photoEmpty=Wrapped(photosPage,"No pictures yet.\n\nPress P on a walk: the whole team comes and looks into the camera.",18,new(76,230,400,130),Faint);photoEmpty.HorizontalAlignment=HorizontalAlignment.Center;
        for(int i=0;i<PhotosPerPage;i++)
        {
            int slot=i;var cell=Add(photosPage,new Button { ToggleMode=true,ClipContents=true },new(572+i%3*158,98+i/3*158,150,148));Dress(cell,new("fffdf6"),new("ffffff"),Red);
            var picture=Add(cell,new TextureRect { ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=Control.MouseFilterEnum.Ignore },new(8,8,134,100));
            void Pick(){int n=photoPage*PhotosPerPage+slot;if(n<photos.Count)SelectPhoto(photos[n]);}
            cell.Pressed+=Pick;cell.FocusEntered+=Pick;Say(cell,"",11,new(8,116,134,22),Faint).HorizontalAlignment=HorizontalAlignment.Center;photoCells.Add((cell,picture));
        }
        photoBack=Add(photosPage,new Button { Text="<" },new(700,584,44,32));photoNext=Add(photosPage,new Button { Text=">" },new(870,584,44,32));photoPages=Say(photosPage,"",15,new(750,588,114,24),Faint);photoPages.HorizontalAlignment=HorizontalAlignment.Center;
        foreach(var (button,step) in new[]{(photoBack,-1),(photoNext,1)}){Dress(button,new("ece0c2"),new("fbf6e8"),Red);button.Pressed+=()=>TurnPhotos(photoPage+step);}
    }
    private void HidePhotos()
    {
        photosPage.Hide();photoLarge.Texture=null;foreach(var (_,picture) in photoCells)picture.Texture=null;photoSmall.Clear();photos=Array.Empty<string>();SelectedPhoto=null;
        Dress(photosTab,new("ece0c2"),new("fbf6e8"),Red);
    }
    internal void TurnToPhotos()
    {
        if(owner==null)return;
        HideGifts();findsPage.Hide();mapPage.Hide();petsPage.Hide();momentsPage.Hide();ClearPortrait();photosPage.Show();stage.RenderTargetUpdateMode=SubViewport.UpdateMode.Disabled;
        foreach(var tab in new[]{findsTab,petsTab,momentsTab,mapTab})Dress(tab,new("ece0c2"),new("fbf6e8"),Red);Dress(photosTab,new Color("ffffff"),new("fbf6e8"),Red);
        photos=PhotoFolder==null ? Array.Empty<string>() : ExpeditionPhotos.List(PhotoFolder);progressText.Text=photos.Count==1 ? "One picture" : $"{photos.Count} pictures";
        SelectedPhoto=null;TurnPhotos(0);
    }
    private void TurnPhotos(int page)
    {
        int pages=Math.Max(1,(photos.Count+PhotosPerPage-1)/PhotosPerPage);photoPage=Math.Clamp(page,0,pages-1);
        var visible=photos.Skip(photoPage*PhotosPerPage).Take(PhotosPerPage).ToArray();foreach(var old in photoSmall.Keys.Except(visible).ToArray())photoSmall.Remove(old);
        for(int i=0;i<PhotosPerPage;i++)
        {
            var (cell,picture)=photoCells[i];cell.Visible=i<visible.Length;picture.Texture=null;if(!cell.Visible)continue;
            string path=visible[i];
            if(!photoSmall.TryGetValue(path,out var small))
            {var image=ExpeditionPhotos.Read(path);image?.Resize(268,201,Image.Interpolation.Bilinear);photoSmall[path]=small=image==null ? null : ImageTexture.CreateFromImage(image);}
            picture.Texture=small;cell.GetChildren().OfType<Label>().Single().Text=ExpeditionPhotos.Note(path)?.Taken ?? "";
        }
        photoPages.Text=pages>1 ? $"{photoPage+1} / {pages}" : "";photoBack.Visible=photoNext.Visible=pages>1;
        bool any=photos.Count>0;photoFrame.Visible=photoRemove.Visible=any;photoEmpty.Visible=!any;
        if(any && (SelectedPhoto==null || !visible.Contains(SelectedPhoto)))SelectPhoto(visible[0]);
    }
    internal void SelectPhoto(string path)
    {
        photoSure=false;photoRemove.Text="Remove";if(SelectedPhoto==path && photoLarge.Texture!=null)return;
        SelectedPhoto=path;var image=ExpeditionPhotos.Read(path);photoLarge.Texture=image==null ? null : ImageTexture.CreateFromImage(image);
        var note=ExpeditionPhotos.Note(path);photoCaption.Text=ExpeditionPhotos.Caption(note);photoPlace.Text=ExpeditionPhotos.Below(note);
        for(int i=0;i<photoCells.Count;i++){int n=photoPage*PhotosPerPage+i;photoCells[i].Button.SetPressedNoSignal(n<photos.Count && photos[n]==path);}
    }
    // The first press only asks.
    internal void RemovePhoto()
    {
        if(SelectedPhoto is not {} path)return;
        if(!photoSure){photoSure=true;photoRemove.Text="Remove for good?";return;}
        int page=photoPage;ExpeditionPhotos.Remove(path);TurnToPhotos();TurnPhotos(page);
    }
}
