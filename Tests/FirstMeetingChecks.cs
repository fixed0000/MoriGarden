using System;
using System.Linq;
using System.Text.Json;
using Mori;

// The first meeting without any scene: what is kept of it.
internal static class FirstMeetingChecks
{
    public static void Run(Action<bool,string> check)
    {
        var old=JsonSerializer.Deserialize<ExpeditionProgress>("{\"SeenPlaces\":[\"beach\"]}")!;old.Validate();
        check(old.FirstMeeting==null && old.SeenPlaces.Contains("beach"),"A save from before the first meeting loads as it was");
        check(!JsonSerializer.Serialize(old).Contains("FirstMeeting"),"and nothing about the meeting is written into it");
        old.FirstMeeting=new(){Phase=FirstMeetingPhase.Following,Perch=5};var back=JsonSerializer.Deserialize<ExpeditionProgress>(JsonSerializer.Serialize(old))!;back.Validate();
        check(back.FirstMeeting is {Phase:FirstMeetingPhase.Following,Perch:5,PetId:FirstMeetingState.StoryPet},"The way behind the Pet is kept with its last place");
        var broken=new FirstMeetingState{Phase=(FirstMeetingPhase)77,Perch=-4,PetId="somebody"};broken.Validate();
        check(broken is {Phase:FirstMeetingPhase.Explore,Perch:0,PetId:FirstMeetingState.StoryPet},"A broken record begins at the court again, with the same Pet");
        var far=new FirstMeetingState{Phase=FirstMeetingPhase.Following,Perch=99};far.Validate();check(far.Perch==FirstMeetingState.LastPerch,"A place that does not exist becomes the last one");
    }
}
