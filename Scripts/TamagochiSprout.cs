using System;
using System.Linq;

namespace Mori;

// What a child is growing towards, seen on its head long before the cocoon: every whole or part level by which an
// ability is ahead of the others pushes that ability's own bumps out a little further, and every point of Alignment
// lifts the crown (Light) or draws out the back of the head (Dark). Size and build stay a child's until the cocoon.
public readonly record struct TamagochiSprout(float Swim,float Fly,float Run,float Power,float Mood)
{
    public const float FullMood=40;
    public static TamagochiSprout Of(PetState state)
    {
        if(state.IsEgg || state.Grown)return default;
        var names=PetState.Specializations.Skip(1).ToArray();var made=names.Select(n=>(float)state.Development(n)).ToArray();float all=made.Sum();
        // Ahead of the mean of the three others; full at the practice that is enough for a type.
        float Lead(int i)=>Math.Clamp((made[i]-(all-made[i])/3)/PetState.SpecializationFloor,0,1);
        return new(Lead(0),Lead(1),Lead(2),Lead(3),Math.Clamp(state.AlignmentValue/FullMood,-1,1));
    }
}
