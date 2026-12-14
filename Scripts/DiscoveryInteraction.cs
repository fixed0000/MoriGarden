namespace Mori;

// Optional physical response attached to an ordinary discovered object, never a second movement planner.
internal interface IDiscoveryInteraction
{
    float Difficulty { get; }
    float Risk { get; }
    float? Familiarity(PetState pet) => null;
    float InspectSeconds(PetState state);
    bool Inspected(ExpeditionCompanion pet,bool requested);
    void Pose(ExpeditionCompanion pet,float time);
    // The inspection is over (or interrupted): any grip held for it is released.
    void EndPose(ExpeditionCompanion pet){}
    Godot.Vector3? ApproachPoint { get; }
}
