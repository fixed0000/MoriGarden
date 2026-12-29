using System;
using System.IO;
using System.Linq;
using Godot;

namespace Mori;

// P on an expedition: the camera comes round to the front, the team gathers, three, two, one.
public partial class GardenGame
{
    private CanvasLayer photoUi=null!;
    private Label photoCount=null!,photoHint=null!,photoTitle=null!,photoBelow=null!;
    private ColorRect photoFlash=null!;
    private Panel photoCard=null!;
    private TextureRect photoPicture=null!;
    private float photoView,photoCardTime;
    private bool photoTaking;
    private AudioStreamPlayer photoClick=null!;
    private static AudioStreamWav? photoTick,photoShutter;
    private int photoDigit;
    internal bool PhotoActive=>expeditionTeam?.Photo.Active==true;
    internal string? LastPhoto { get; private set; }
    private void BuildPhotoUi()
    {
        photoUi=new CanvasLayer { Layer=10,Name="PhotoUi" };AddChild(photoUi);
        photoFlash=new ColorRect { Color=new(1,1,1,0),MouseFilter=Control.MouseFilterEnum.Ignore };photoUi.AddChild(photoFlash);photoFlash.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        Label Say(string text,int size,Color color,Control.LayoutPreset at)
        {
            var label=new Label { Text=text,HorizontalAlignment=HorizontalAlignment.Center,MouseFilter=Control.MouseFilterEnum.Ignore };label.AddThemeFontSizeOverride("font_size",size);label.AddThemeColorOverride("font_color",color);
            label.AddThemeColorOverride("font_outline_color",new(.15f,.12f,.10f,.8f));label.AddThemeConstantOverride("outline_size",size/7);photoUi.AddChild(label);label.SetAnchorsAndOffsetsPreset(at);label.GrowHorizontal=Control.GrowDirection.Both;return label;
        }
        photoCount=Say("",96,new("fff8e6"),Control.LayoutPreset.CenterTop);photoCount.OffsetTop=70;photoHint=Say("Everybody together!   ·   Esc Never mind",18,new("fff8e6"),Control.LayoutPreset.CenterBottom);photoHint.OffsetTop=-60;photoHint.OffsetBottom=-30;
        photoCard=new Panel { MouseFilter=Control.MouseFilterEnum.Ignore,Size=new(316,300),Visible=false };photoUi.AddChild(photoCard);
        var paper=new StyleBoxFlat { BgColor=new("fffdf6"),ShadowColor=new(0,0,0,.35f),ShadowSize=9,ShadowOffset=new(2,4) };paper.SetCornerRadiusAll(3);photoCard.AddThemeStyleboxOverride("panel",paper);
        photoPicture=new TextureRect { Position=new(14,14),Size=new(288,216),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered,MouseFilter=Control.MouseFilterEnum.Ignore };photoCard.AddChild(photoPicture);
        Label Line(int size,float y,Color color){var label=new Label { Position=new(14,y),Size=new(288,24),HorizontalAlignment=HorizontalAlignment.Center,ClipText=true,MouseFilter=Control.MouseFilterEnum.Ignore };label.AddThemeFontSizeOverride("font_size",size);label.AddThemeColorOverride("font_color",color);photoCard.AddChild(label);return label;}
        photoTitle=Line(18,236,new("4a4034"));photoBelow=Line(13,266,new("8c7d68"));
        photoClick=new AudioStreamPlayer { VolumeDb=-12 };photoUi.AddChild(photoClick);photoCount.Hide();photoHint.Hide();
    }
    private bool PhotoAllowed=>zone==GardenZone.Expedition && expeditionTeam!=null && !paused && transition<0 && !teamUi.Choosing && !memoriesOpen && !albumOpen && !JournalOpen && relationshipSubject==null && thinkTime<=0 &&
        !HandsHoldTamagochi && !pickingItem && verticalSpeed==0 && !WaterArt.PlayerWet(zone,player.Position);
    internal bool TakeTeamPhoto()
    {
        if(!PhotoAllowed || PhotoActive || photoTaking)return false;
        if(!expeditionTeam!.TakePhoto(player.Position,camera.GlobalPosition)){Notify("There is no room for a picture here.");return false;}
        photoView=0;photoDigit=0;photoCard.Hide();return true;
    }
    private void CancelPhoto(){expeditionTeam?.Photo.Cancel();}
    // Every drawn frame, after the ordinary camera.
    private void AdvancePhoto(float dt)
    {
        photoFlash.Color=new(1,1,1,Mathf.MoveToward(photoFlash.Color.A,0,dt*2.4f));
        if(photoCard.Visible)
        {
            photoCardTime+=dt;float come=1-Mathf.Pow(1-Mathf.Clamp(photoCardTime/.5f,0,1),3),go=Mathf.SmoothStep(6.5f,7.2f,photoCardTime);var size=GetViewport().GetVisibleRect().Size;
            photoCard.PivotOffset=photoCard.Size/2;photoCard.Position=new(28,size.Y-photoCard.Size.Y-86+(1-come)*420+go*460);photoCard.Rotation=Mathf.Lerp(.16f,-.045f,come);if(go>=1 || JournalOpen)photoCard.Hide();
        }
        var photo=expeditionTeam?.Photo;bool active=photo is {Active:true};
        if(active && !photoTaking && !PhotoAllowed){CancelPhoto();active=false;}
        photoView=Mathf.MoveToward(photoView,active ? 1 : 0,dt*(active ? 1.3f : 2.2f));photoHint.Visible=active && !photoTaking && photo!.Now!=TeamPhoto.Phase.Hold;photoCount.Visible=active && !photoTaking && photo!.Digit>0;
        if(active && photo!.Digit!=photoDigit)
        {
            photoDigit=photo.Digit;photoCount.Text=photoDigit.ToString();
            if(photoDigit>0){photoClick.Stream=photoTick??=PhotoSound(false);photoClick.Play();}
        }
        if(photoView<=0 || photo==null)return;
        // The hero turns to the camera; the view glides from where it was.
        if(active){var to=photo.Eye-player.Position;player.Rotation=new(0,Mathf.LerpAngle(player.Rotation.Y,Mathf.Atan2(to.X,to.Z),1-Mathf.Exp(-9*dt)),0);}
        float k=Mathf.SmoothStep(0,1,photoView);var view=cameraRig.View;var from=view.GlobalTransform;
        var goal=new Transform3D(Basis.Identity,photo.Eye).LookingAt(photo.Look,Vector3.Up);
        view.GlobalTransform=new(new Basis(from.Basis.GetRotationQuaternion().Slerp(goal.Basis.GetRotationQuaternion(),k)),from.Origin.Lerp(goal.Origin,k));view.Fov=Mathf.Lerp(view.Fov,TeamPhoto.Lens,k);
        if(photoPending){photoPending=false;Expose(photo);}
    }
    private bool photoPending;
    private async void Expose(TeamPhoto photo)
    {
        if(photoTaking)return;photoTaking=true;
        var note=new PhotoNote(WorldCatalog.Default.Areas[travel.ExpeditionArea].Title is var t ? System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(t.ToLowerInvariant()) : "",photo.InPicture.ToArray(),ExpeditionPhotos.Light(pet.GardenSeconds),DateTime.Now.ToString("yyyy-MM-dd HH:mm",System.Globalization.CultureInfo.InvariantCulture));
        photoClick.Stream=photoShutter??=PhotoSound(true);photoClick.Play();
        if(DisplayServer.GetName()=="headless"){LastPhoto=null;photoTaking=false;return;}
        // One frame without any panel or sign over a head.
        var layers=GetTree().Root.FindChildren("*","CanvasLayer",true,false).OfType<CanvasLayer>().Where(l=>l.Visible).ToArray();foreach(var layer in layers)layer.Visible=false;
        var signs=GetTree().Root.FindChildren("*","Label3D",true,false).OfType<Label3D>().Where(l=>l.Visible).ToArray();foreach(var sign in signs)sign.Visible=false;
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        if(!IsInsideTree())return;
        var screen=GetViewport().GetTexture().GetImage();foreach(var layer in layers)if(IsInstanceValid(layer))layer.Visible=true;
        foreach(var sign in signs)if(IsInstanceValid(sign))sign.Visible=true;
        var picture=ExpeditionPhotos.Crop(screen);LastPhoto=ExpeditionPhotos.Save(ExpeditionPhotos.Folder(savePath),picture,note);
        photoFlash.Color=new(1,1,1,.92f);photoPicture.Texture=ImageTexture.CreateFromImage(picture);photoTitle.Text=ExpeditionPhotos.Caption(note);photoBelow.Text=LastPhoto==null ? "It could not be saved" : ExpeditionPhotos.Below(note);photoCard.Show();photoCardTime=-.35f;photoCard.Position=new(28,4000);
        photoTaking=false;
    }
    private static AudioStreamWav PhotoSound(bool shutter)
    {
        const int rate=22050;var data=new byte[(shutter ? rate/5 : rate/12)*2];var random=new Random(8);float low=0;
        for(int i=0;i<data.Length/2;i++)
        {
            float t=(float)i/rate,noise=(float)random.NextDouble()*2-1,sound;low+=(noise-low)*.5f;
            if(shutter){float second=t-.085f;sound=low*Mathf.Exp(-t*90)+(second>0 ? low*.8f*Mathf.Exp(-second*70) : 0);}
            else sound=.5f*Mathf.Sin(Mathf.Tau*1150*t)*Mathf.Exp(-t*55);
            short v=(short)(Mathf.Clamp(sound,-1,1)*21000);data[2*i]=(byte)v;data[2*i+1]=(byte)(v>>8);
        }
        return new AudioStreamWav { MixRate=rate,Format=AudioStreamWav.FormatEnum.Format16Bits,Data=data };
    }
}
