using Godot;

namespace Mori;

public partial class ImportedTamagochi
{
    internal static void MeditationPose(ImportedTamagochi art,float time,bool eyesClosed=true)
    {
        MovePose(art,0,false,false,false,false,false,false);art.alignSoles=false;StandForAction(art);Pose(art,TamagochiPoseKind.Rest);CloseEyes(art,eyesClosed);
        art.Position=new(0,-.025f+Mathf.Sin(time*2)*.002f,0);art.Rotation=new(-.06f,0,0);
        var actor=(Node3D)art.GetParent();var at=actor.GlobalPosition;
        foreach(string side in new[]{"L","R"})if(art.FindChild("Foot"+side,true,false) is Node3D foot){foot.Rotation=new(-.9f,0,side=="L" ? -.12f : .12f);foot.Position+=new Vector3(0,.025f,.07f);}
        InstrumentHands(art,at+actor.GlobalBasis.Z*.12f-actor.GlobalBasis.X*.085f+Vector3.Up*.12f,at+actor.GlobalBasis.Z*.12f+actor.GlobalBasis.X*.085f+Vector3.Up*.12f);
    }

    private static SportMotion Clip(string id)=>SportMotions.Find(id)!;
    // A statue stands for ever in one moment of a clip.
    internal static void CastPose(ImportedTamagochi art,string clip)
    {var motion=Clip(clip);ApplySportPose(art,motion.At(motion.Seconds*(clip is "karate_punch" or "karate_kick" ? KarateContact.ImpactAt(clip=="karate_kick" ? 2 : 0) : .4f)),false,SportFace.Focused);
        // It stands on its plinth, not on the floor under it.
        if(art.GetParent() is Node3D place && art.LowestPoint() is var bottom && bottom<float.MaxValue)art.GlobalPosition+=Vector3.Up*(place.GlobalPosition.Y-bottom);}
    private static readonly string[] StrikeClips={"karate_jab","karate_strike_variant","karate_kick","karate_strong","karate_spin_kick"};
    private float karateLanded=-1;
    // A landed blow holds its contact pose for HitStop seconds, then catches up with the rules
    // by the end of the attack, so the limb is seen on the target and nothing pops.
    internal const float HitStop=.12f;
    private static float VisualSwing(KarateFighter f)
    {
        if(!f.Struck || f.StrikeMissed)return f.Swing;
        float contact=KarateContact.ImpactAt(f.AttackKind),hold=Mathf.Min(f.StrikeAge,HitStop)/Mathf.Max(.01f,f.Duration);
        return f.Swing-hold*Mathf.Clamp((1-f.Swing)/(1-contact),0,1);
    }
    // Where a karate clip leaves a fighter this frame, before it is applied to the rig.
    private static SportPose FightPose(KarateFighter f,Node3D actor,out SportFace face)
    {
        face=SportFace.Neutral;float t=f.ActionTime;
        switch(f.Action)
        {
            case KarateAction.Attack:
            {
                var clip=Clip(StrikeClips[f.AttackKind]);var pose=clip.At(VisualSwing(f)*clip.Seconds);
                face=f.Struck && f.StrikeMissed ? SportFace.Surprised : SportFace.Focused;
                return pose;
            }
            case KarateAction.Guard:
            {
                face=SportFace.Focused;var guard=Clip("karate_guard").At(t);
                if(f.BlockAge<.30f)guard=SportPose.Blend(guard,Clip("karate_guard_shock").At(f.BlockAge),Mathf.Clamp(f.BlockForce/4,.5f,1));
                float lower=Mathf.SmoothStep(0,1,Mathf.Clamp((t-(f.Duration-.10f))/.10f,0,1));
                return lower>0 ? SportPose.Blend(guard,Clip("karate_idle").At(0),lower) : guard;
            }
            case KarateAction.Dodge:
            {
                // The clip leans to the actor's right (+X); mirror it when the rules step left.
                var direction=new Vector3(f.DodgeDirection.X,0,f.DodgeDirection.Y);
                var stage=actor.GetParent() as Node3D;if(stage!=null)direction=stage.GlobalBasis*direction;
                var pose=Clip("karate_dodge").At(t);return direction.Dot(actor.GlobalBasis.X)<0 ? pose.Mirrored() : pose;
            }
            case KarateAction.Hit:
            case KarateAction.Recover when f.Previous==KarateAction.Hit:
            {
                face=SportFace.Hurt;float at=f.Action==KarateAction.Hit ? t : .28f+t;
                return SportPose.Blend(Clip("karate_idle").At(0),Clip("karate_hit").At(at),Mathf.Clamp(f.HitForce/9,.55f,1));
            }
            case KarateAction.Knockdown:face=t<.35f ? SportFace.Hurt : SportFace.Closed;return Clip("karate_knockdown").At(t);
            case KarateAction.Rise:face=t<.4f ? SportFace.Tired : SportFace.Focused;return Clip("karate_rise").At(t);
            case KarateAction.Meditate:face=SportFace.Closed;return Clip("karate_meditate").At(t);
            case KarateAction.Wait when f.Previous==KarateAction.Meditate && t<Clip("karate_meditate_exit").Seconds:return Clip("karate_meditate_exit").At(t);
            case KarateAction.Approach:return Clip("karate_approach").At(f.Travelled);
            default:return Clip("karate_idle").At(t);
        }
    }
    // Poses one fighter. Returns how far the striking tip is from the rules' contact point on
    // a frame where the blow is resolved (NaN otherwise).
    internal static float KaratePose(Node3D art,KarateFighter f,KarateFighter other,bool finished,string? winner,string method,float endAge=0)
    {
        if(art is not ImportedTamagochi tamagochi)return float.NaN;
        var actor=(Node3D)tamagochi.GetParent();
        tamagochi.GetNodeOrNull<EmotionOrb>(NodeNames.MoodOrb)?.SetIdea(f,!finished && f.CheerReaction>0 || finished && winner==f.Id ? "!" : null,!finished && f.CheerReaction>0 || finished && winner==f.Id);
        var fight=FightPose(f,actor,out var face);
        if(finished){FinishPose(tamagochi,f,fight,face,winner,method,endAge);return float.NaN;}
        if(f.Action is KarateAction.Approach or KarateAction.Retreat)
        {
            EndSportMotion(tamagochi);
            MovePose(tamagochi,0,true,false,false,false,false,false,backwards:f.Action==KarateAction.Retreat);
            if(!IsCrawling(tamagochi))SupportStadiumFloor(tamagochi);
            return float.NaN;
        }
        ApplySportPose(tamagochi,fight,false,face);
        if(f.Action!=KarateAction.Attack)return float.NaN;
        // Bring the striking paw or foot onto the target by turning it in its joint. Only blows the
        // rules will land (or have landed) are aimed; a miss stays in the authored, finite reach.
        int kind=f.AttackKind;float contact=KarateContact.ImpactAt(kind),phase=VisualSwing(f);
        float weight=Mathf.SmoothStep(contact-.14f,contact,phase)*(1-Mathf.SmoothStep(contact+.08f,contact+.24f,phase));
        if(weight<=0)return float.NaN;
        System.Numerics.Vector2 point;
        if(f.Struck){if(f.StrikeMissed)return float.NaN;point=f.ImpactPoint;}
        else{if(!KarateContact.Touches(f,other) || other.Action is KarateAction.Knockdown or KarateAction.Rise || other.Evading)return float.NaN;point=KarateContact.SurfacePoint(f.Position,f.Facing,kind,other.Position);}
        var stage=(Node3D)actor.GetParent();
        var target=stage.ToGlobal(StadiumArt.Ring+new Vector3(point.X,.03f+f.OutsideHeight+KarateContact.Height(kind),point.Y));
        float gap=AimSportLimb(tamagochi,KarateContact.Limb(kind),target,weight);
        if(kind==3)AimSportLimb(tamagochi,"PaddleL",target-actor.GlobalBasis.X*.07f+Vector3.Down*.015f,weight);
        return f.Struck && f.StrikeAge<HitStop ? gap : float.NaN;
    }
    private static void FinishPose(ImportedTamagochi tamagochi,KarateFighter f,SportPose fight,SportFace fightFace,string? winner,string method,float endAge)
    {
        bool won=winner==f.Id,draw=winner==null;
        // Hold the last exchange a moment, then turn it into the result.
        float settle=Mathf.SmoothStep(.15f,.50f,endAge);
        SportPose reaction;SportFace face;float hop=0;
        if(f.RingFalling && f.OutsideHeight>-.35f)
        {
            // Still sliding over the platform: rest on the mat. Past the edge: fall freely.
            bool overMat=f.OutsideHeight>=-.001f;var flail=Clip("karate_ring_out").At(endAge) with{Grounded=overMat};
            ApplySportPose(tamagochi,SportPose.Blend(fight with{Grounded=overMat},flail,Mathf.SmoothStep(0,.2f,endAge)) with{Grounded=overMat},false,SportFace.Surprised);return;
        }
        if(f.RingFalling && tamagochi.karateLanded<0)tamagochi.karateLanded=endAge;
        float since=f.RingFalling ? endAge-tamagochi.karateLanded : endAge;
        if(won){reaction=Clip("karate_win").At(endAge);face=SportFace.Happy;hop=Mathf.Abs(Mathf.Sin(endAge*5))*.05f*settle;}
        else if(draw){reaction=Clip("karate_tired").At(endAge);face=SportFace.Tired;}
        else if(method=="Knockout" && !f.RingFalling)
        {
            // Stay down from the knockout, then sit up dejected.
            float down=(f.Action==KarateAction.Knockdown ? f.ActionTime : 0)+endAge;var rise=Clip("karate_rise");
            if(down<2.0f){reaction=Clip("karate_knockdown").At(down);face=down<.35f ? SportFace.Hurt : SportFace.Closed;}
            else if(down<2.6f){reaction=rise.At(down-2.0f);face=SportFace.Tired;}
            else{reaction=SportPose.Blend(rise.At(.6f),Clip("karate_lose").At(1),Mathf.SmoothStep(2.6f,3.1f,down));face=SportFace.Sad;}
            settle=f.Action==KarateAction.Knockdown ? 1 : Mathf.SmoothStep(0,.12f,endAge);
        }
        else if(f.RingFalling)
        {
            // Landed beside the platform: stays there and sits down where it fell.
            reaction=SportPose.Blend(Clip("karate_ring_out").At(endAge) with{Grounded=true},Clip("karate_lose").At(.35f+since),Mathf.SmoothStep(0,.30f,since));face=SportFace.Sad;settle=1;
        }
        else{reaction=Clip("karate_lose").At(since);face=SportFace.Sad;}
        ApplySportPose(tamagochi,SportPose.Blend(fight,reaction,settle),false,settle<.5f ? fightFace : face);
        if(hop>0)tamagochi.Position+=Vector3.Up*hop;
    }
}
