using System;

namespace Mori;

// How far the first meeting at the Flooded Station has come. The scene itself is never saved half way: who leaves the
// game during it finds the creature in the court again.
public enum FirstMeetingPhase { Explore, Following, Done }

public sealed class FirstMeetingState
{
    // The one wild Pet of the story. Whatever comes later finds it by this name.
    public const string StoryPet="story-first-pet";
    public const int LastPerch=8;
    public FirstMeetingPhase Phase { get; set; }
    // The hero of a new game is still on the way to the garden.
    public bool OnWay { get; set; }
    public string PetId { get; set; }=StoryPet;
    // The last place where it has waited for the hero.
    public int Perch { get; set; }
    public void Validate()
    {
        if(!Enum.IsDefined(Phase))Phase=FirstMeetingPhase.Explore;
        PetId=StoryPet;Perch=Phase switch{FirstMeetingPhase.Explore=>0,FirstMeetingPhase.Done=>LastPerch,_=>Math.Clamp(Perch,0,LastPerch)};
    }
}
