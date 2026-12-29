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
    // Something that also eases a need: a Pet comes to it even when that need is critical.
    bool Eases(TamagochiNeed need)=>false;
    // Whether a visit is a study of a find (experience, memory); sitting down somewhere is not.
    bool Study=>true;
    // Draws the whole inspection by itself.
    bool Draw(DiscoverySession session,float dt)=>false;
    // One physics step of the inspection itself (picking berries).
    void Work(ExpeditionCompanion pet,float time,float dt){}
    // A body gesture of the inspection, when it is one of the common ones; otherwise Pose draws it.
    (TamagochiFindGesture Gesture,float Time,float Seconds)? Gesture(ExpeditionCompanion pet,float time)=>null;
    // An opinion instead of an outcome, and the words for it.
    TamagochiFindPlan? Opinion(ExpeditionCompanion pet,System.Random random)=>null;
    string? Says(PetState pet,TamagochiFindPlan find)=>null;
    string? Doing(PetState pet)=>null;
    // The inspection is over (or interrupted): any grip held for it is released.
    void EndPose(ExpeditionCompanion pet){}
    Godot.Vector3? ApproachPoint { get; }
}
