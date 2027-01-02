using System;
using Godot;

namespace Mori;

// The way of a new game: the film of the night train, the Flooded Station, the first meeting and the run to the shore.
// What comes after that is not made yet, so the garden opens there. Later parts go between Done and GoHome.
public partial class GardenGame
{
    private const float StoryRest=6.5f; // how long the two look out over the land before the garden opens
    private float storyRested;private bool storyGoesHome;
    // Only a new game sets OnWay: older gardens and the arrival test never come onto this way by themselves.
    internal bool StoryOpen=>arrivalHint==null && pet.Expedition.FirstMeeting is {OnWay:true};

    private void BeginStory()
    {
        pet.Expedition.FirstMeeting=new(){OnWay=true};Save();EnterStory();PlayOpeningFilm();
    }
    // To the station, or back to it after the game has been closed on the way: the Pet waits where it waited.
    private void EnterStory()
    {
        if(zone!=GardenZone.FloodedStation)Save(); // the garden as it stands; the swap itself does not ask
        storyRested=0;storyGoesHome=false;if(titleOpen)EndTitle();
        EnterArrival(GardenZone.FloodedStation);BeginFirstMeeting();UpdateUi();
    }
    private void AdvanceStory(float dt)
    {
        if(!StoryOpen || storyGoesHome || firstMeeting is not {Playing:false} || zone!=GardenZone.FloodedStation || pet.Expedition.FirstMeeting!.Phase!=FirstMeetingPhase.Done){if(!storyGoesHome)storyRested=0;return;}
        if((storyRested+=dt)<StoryRest || transition>=0)return;
        storyGoesHome=true;BeginTransition(GardenZone.Garden);
    }
    // Called when the garden has been built behind the closed picture.
    private void ArriveHome()
    {
        if(!storyGoesHome)return;storyGoesHome=false;EndFirstMeeting();
        if(pet.Expedition.FirstMeeting is {} met)met.OnWay=false;
        player.Position=new(0,0,5);player.Rotation=new(0,Mathf.Pi,0);player.ResetPhysicsInterpolation();cameraRig.Yaw=0;cameraRig.Follow(player.Position,0,true);
        Notify(pet.IsEgg ? "Pick up the egg with E. Hold X to rock it, then set it down." : "Welcome back to the garden.",7);Save();
    }
}
