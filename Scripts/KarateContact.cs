using System;
using System.Numerics;

namespace Mori;

// Shared by the rules and the limb targets. Every move has its own contact phase, reach,
// height and limb. A miss keeps its finite reach; it never stretches a limb to a distant opponent.
// Reach and height are the measured tip of the authored contact pose (artifacts/karate-*/karate-audit.txt).
public static class KarateContact
{
    public const int Moves=5;
    // Kept for the original jab: phase at which the left paw is fully out.
    public const float ImpactSwing=.46f;
    public static bool Kick(int kind)=>kind is 2 or 4;
    // Attack phase of the visible contact key: no hit can be resolved earlier.
    public static float ImpactAt(int kind)=>kind switch{0=>.46f,1=>.50f,2=>.50f,3=>.58f,_=>.62f};
    // Horizontal distance from the attacker's centre to the limb tip in the contact pose.
    public static float Reach(int kind)=>kind switch{0=>.174f,1=>.190f,2=>.201f,3=>.200f,_=>.203f};
    // Sideways offset of that tip (right is positive): the paw or foot that actually strikes.
    public static float Lateral(int kind)=>kind switch{0=>-.019f,1=>.012f,2=>.033f,3=>.044f,_=>.017f};
    // Height of the tip above the attacker's feet: paws meet the head, feet meet the body.
    public static float Height(int kind)=>kind switch{0=>.160f,1=>.154f,3=>.142f,_=>.116f};
    // Radius of a standing Tamagochi at that height (measured silhouette: head ~.12, chin ~.10, upper body ~.08).
    public static float TargetRadius(int kind)=>kind switch{0=>.120f,1=>.118f,3=>.105f,_=>.080f};
    public static string Limb(int kind)=>kind switch{0=>"PaddleL",2 or 4=>"FootR",_=>"PaddleR"};
    public static Vector2 Tip(Vector2 origin,Vector2 facing,int kind)
    {
        var side=new Vector2(facing.Y,-facing.X);
        return origin+facing*Reach(kind)+side*Lateral(kind);
    }
    public static Vector2 SurfacePoint(Vector2 origin,Vector2 facing,int kind,Vector2 target)
    {
        var side=new Vector2(facing.Y,-facing.X);var start=origin+side*Lateral(kind);float radius=TargetRadius(kind);
        var delta=target-start;float along=Vector2.Dot(delta,facing);float lateral=Math.Max(0,delta.LengthSquared()-along*along);
        float reach=lateral<=radius*radius ? Math.Clamp(along-MathF.Sqrt(radius*radius-lateral),0,Reach(kind)) : Reach(kind);
        return start+facing*reach;
    }
    public static bool Touches(KarateFighter attacker,KarateFighter defender)
    {
        var delta=defender.Position-attacker.Position;
        return delta.LengthSquared()>.000001f && Vector2.Dot(attacker.Facing,Vector2.Normalize(delta))>.75f
            && Vector2.Distance(Tip(attacker.Position,attacker.Facing,attacker.AttackKind),defender.Position)<=TargetRadius(attacker.AttackKind);
    }
}
