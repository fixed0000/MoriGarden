using Godot;

namespace Mori;

// Node paths looked up every frame are created once. A string literal passed to GetNode creates a
// temporary NodePath that is released only by the .NET finalizer thread; during long scene checks
// thousands of those finalizers raced the engine (0xC0000005 in godotsharp_node_path_destroy).
internal static class NodeNames
{
    internal static readonly NodePath MoodOrb=new("MoodOrb");
    internal static readonly NodePath TamagochiCollider=new("TamagochiCollider");
    internal static readonly NodePath TamagochiCue=new("TamagochiCue");
    internal static readonly NodePath Tears=new("Tears");
    internal static readonly NodePath WateringCan=new("WateringCan");
    internal static readonly NodePath ShellContact=new("ShellContact");
    internal static readonly NodePath Wildlife=new("Wildlife");
}
