using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Mori;

// The story episode at the Flooded Station. For now it is reached with --arrival-preview=station only; the later way of the
// story has to call BeginFirstMeeting when the hero steps out of the train there.
public partial class GardenGame : IFirstMeetingHost
{
    private FirstMeeting? firstMeeting;private Label? meetingWords;private float meetingWordsLeft;private CanvasLayer? meetingLayer;
    CharacterBody3D IFirstMeetingHost.Hero=>player;
    AvatarWalk? IFirstMeetingHost.Walk=>avatarWalk;
    ThirdPersonCamera IFirstMeetingHost.Eye=>cameraRig;
    void IFirstMeetingHost.MoveHero(float dt,Vector3 direction)=>MovePlayer(dt,direction);
    void IFirstMeetingHost.PlaceHero(Vector3 at,float yaw)
    {
        player.Position=arrivalSafePosition=at+Vector3.Up*.02f;player.Rotation=new(0,yaw,0);verticalSpeed=0;avatarWalk?.ClearSupport();player.ResetPhysicsInterpolation();
        if(!cinema.Active){cameraRig.Yaw=yaw+Mathf.Pi;cameraRig.Pitch=.17f;cameraRig.Follow(player.Position,0,true);}
    }
    void IFirstMeetingHost.Direct(ICinemaStage stage){cinema.Direct(camera,stage);UpdateUi();}
    void IFirstMeetingHost.Keep(){if(arrivalHint!=null)MeetingProfile.Write(pet.Expedition.FirstMeeting);else Save();}
    void IFirstMeetingHost.Say(string words,float seconds)
    {
        if(meetingWords==null)
        {
            meetingLayer=new CanvasLayer{Name="MeetingWords",Layer=6};AddChild(meetingLayer);meetingWords=new Label{HorizontalAlignment=HorizontalAlignment.Center,MouseFilter=Control.MouseFilterEnum.Ignore};meetingLayer.AddChild(meetingWords);
            meetingWords.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);meetingWords.OffsetTop=-112;meetingWords.OffsetBottom=-64;
            meetingWords.AddThemeFontSizeOverride("font_size",25);meetingWords.AddThemeColorOverride("font_color",new("f6f1e2"));meetingWords.AddThemeColorOverride("font_shadow_color",new(.03f,.09f,.08f,.8f));meetingWords.AddThemeConstantOverride("shadow_offset_y",2);meetingWords.AddThemeConstantOverride("shadow_outline_size",6);
        }
        meetingWords.Text=words;meetingWordsLeft=seconds;
    }

    private void BeginFirstMeeting()
    {
        EndFirstMeeting();pet.Expedition.FirstMeeting??=new();firstMeeting=new FirstMeeting(world,this,pet.Expedition.FirstMeeting);
    }
    private void EndFirstMeeting(){if(firstMeeting==null)return;if(firstMeeting.Playing)cinema.Close();firstMeeting.Close();firstMeeting=null;if(meetingWords!=null)meetingWords.Text="";}
    private void AdvanceFirstMeeting(float dt)
    {
        if(meetingWords!=null && meetingWordsLeft>0){meetingWordsLeft-=dt;meetingWords.Modulate=new(1,1,1,Mathf.Clamp(meetingWordsLeft/.5f,0,1));}
        if(firstMeeting==null)return;if(zone!=GardenZone.FloodedStation){EndFirstMeeting();return;}
        firstMeeting.Step(dt);AdvanceStory(dt);
    }

    // The test mode keeps the episode in a small file of its own and never touches a garden.
    private static class MeetingProfile
    {
        private static string Place=>ProjectSettings.GlobalizePath("user://arrival-preview/first-meeting.json");
        internal static FirstMeetingState? Read()
        {
            try{var state=File.Exists(Place) ? JsonSerializer.Deserialize<FirstMeetingState>(File.ReadAllText(Place)) : null;state?.Validate();return state;}
            catch(Exception error) when(error is IOException or JsonException or UnauthorizedAccessException){GD.Print("FIRST_MEETING: the kept episode could not be read, it begins anew: "+error.Message);return null;}
        }
        internal static void Write(FirstMeetingState? state)
        {
            try{Directory.CreateDirectory(Path.GetDirectoryName(Place)!);string next=Place+".new";File.WriteAllText(next,JsonSerializer.Serialize(state));File.Move(next,Place,true);}
            catch(Exception error) when(error is IOException or UnauthorizedAccessException){GD.PushWarning("FIRST_MEETING: not kept: "+error.Message);}
        }
    }
}
