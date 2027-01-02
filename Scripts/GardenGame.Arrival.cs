using System;
using System.Linq;
using Godot;

namespace Mori;

// The test mode for both places. Flooded Station is the chosen place of arrival; Forgotten Hillside waits for another
// location. Nothing in the story leads here yet.
public partial class GardenGame
{
    private Vector3 arrivalSafePosition;private CanvasLayer? arrivalHint;private Label arrivalLabel=null!;
    internal Vector3 ArrivalPerson=>player.Position;
    internal void SetArrivalLight(Color light,float exposure)=>gardenSky.SetArrivalLight(light,exposure);
    private static string ArrivalTitle(GardenZone area)=>Words.In(WorldCatalog.Default.Areas[ArrivalSites.Area(area)].Title);
    private static bool ArrivalWanted=>OS.GetCmdlineUserArgs().Any(a=>a=="--station-preview" || a.StartsWith("--arrival-preview"));

    private void EnterArrivalPreview()
    {
        bool empty=OS.GetCmdlineUserArgs().Any(a=>a is "--arrival-check" or "--arrival-views" or "--arrival-walk" or "--station-check");if(!empty)pet.Expedition.FirstMeeting=MeetingProfile.Read();
        EnterArrival(OS.GetCmdlineUserArgs().Any(a=>a.Contains("hillside")) ? GardenZone.ForgottenHillside : GardenZone.FloodedStation);
        arrivalHint=new CanvasLayer{Name="ArrivalHint",Layer=5};AddChild(arrivalHint);arrivalLabel=new Label{Position=new(24,18)};
        arrivalLabel.AddThemeFontSizeOverride("font_size",18);arrivalLabel.AddThemeColorOverride("font_color",new("fdf6e4"));arrivalLabel.AddThemeColorOverride("font_shadow_color",new(0,0,0,.75f));arrivalHint.AddChild(arrivalLabel);gardenHudRoot.Hide();ShowArrivalHint();arrivalHint.Visible=!OS.GetCmdlineUserArgs().Contains("--arrival-quiet");
        if(!empty && zone==GardenZone.FloodedStation)BeginFirstMeeting();
    }
    private void ShowArrivalHint()=>arrivalLabel.Text=Words.In(zone==GardenZone.FloodedStation ? "Arrival test, variant A" : "Arrival test, variant B")+": "+ArrivalTitle(zone)+"\n"+Words.In("F6 other variant   F7 back to the train   F8 hide this text");
    private void EnterArrival(GardenZone area)
    {
        if(zone!=area)SwitchZone(area,restoring:true);
        var site=ArrivalSites.Of(area)!;player.Position=arrivalSafePosition=site.Arrival;player.Rotation=new(0,Mathf.Pi*.5f,0);verticalSpeed=0;player.ResetPhysicsInterpolation();
        cameraRig.SetWaterPresentation(zone);cameraRig.View.Far=1600;cameraRig.Yaw=area==GardenZone.FloodedStation ? .42f : -1.1f;cameraRig.Pitch=.12f;cameraRig.Follow(player.Position,0,true);
    }
    private bool ArrivalKey(Key key)
    {
        if(arrivalHint==null || !ArrivalSites.Is(zone) || cinema.Active)return false;
        if(key==Key.F6){EndFirstMeeting();EnterArrival(zone==GardenZone.FloodedStation ? GardenZone.ForgottenHillside : GardenZone.FloodedStation);if(zone==GardenZone.FloodedStation)BeginFirstMeeting();}
        // Back to the train also begins the episode anew.
        else if(key==Key.F7){EndFirstMeeting();EnterArrival(zone);if(zone==GardenZone.FloodedStation){pet.Expedition.FirstMeeting=new();MeetingProfile.Write(pet.Expedition.FirstMeeting);BeginFirstMeeting();}}
        else if(key==Key.F8){arrivalHint.Visible=!arrivalHint.Visible;return true;}
        else return false;
        ShowArrivalHint();return true;
    }
    public override void _ShortcutInput(InputEvent input){if(input is InputEventKey{Pressed:true,Echo:false} key && ArrivalKey(key.Keycode))GetViewport().SetInputAsHandled();}

    // Too far out into the ocean, or off an edge: back to the last firm ground.
    private bool RecoverAtArrival(bool grounded)
    {
        var place=ArrivalSites.Of(zone)!.Place;float level=place.Level(new(player.Position.X,player.Position.Z));
        if(grounded && player.Position.Y>level-.25f && player.MoveAndCollide(Vector3.Up*.22f,testOnly:true)==null)arrivalSafePosition=player.Position;
        if(player.Position.Y>level-1.45f && player.Position.Y>place.Lowest)return false;
        player.Position=arrivalSafePosition;verticalSpeed=0;groundHold=0;avatarWalk?.ClearSupport();player.ResetPhysicsInterpolation();cameraRig.Follow(player.Position,0,true);return true;
    }
}
