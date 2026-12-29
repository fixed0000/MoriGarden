using System;
using System.Linq;
using System.Numerics;

namespace Mori;

public readonly record struct SportJoint(Vector3 Angles,Vector3 Offset)
{
    public static SportJoint Blend(SportJoint a,SportJoint b,float t)=>new(Vector3.Lerp(a.Angles,b.Angles,t),Vector3.Lerp(a.Offset,b.Offset,t));
}
public readonly record struct SportPose(Vector3 Torso,Vector3 Root,Vector3 Head,SportJoint LeftArm,SportJoint RightArm,SportJoint LeftFoot,SportJoint RightFoot,bool Grounded=true)
{
    public static SportPose Blend(SportPose a,SportPose b,float t)=>new(Vector3.Lerp(a.Torso,b.Torso,t),Vector3.Lerp(a.Root,b.Root,t),Vector3.Lerp(a.Head,b.Head,t),SportJoint.Blend(a.LeftArm,b.LeftArm,t),SportJoint.Blend(a.RightArm,b.RightArm,t),SportJoint.Blend(a.LeftFoot,b.LeftFoot,t),SportJoint.Blend(a.RightFoot,b.RightFoot,t),t<.5f ? a.Grounded : b.Grounded);
    // The same pose performed with the other side of the body.
    public SportPose Mirrored()
    {
        static SportJoint M(SportJoint j)=>new(new(j.Angles.X,-j.Angles.Y,-j.Angles.Z),new(-j.Offset.X,j.Offset.Y,j.Offset.Z));
        return new(new(Torso.X,-Torso.Y,-Torso.Z),new(-Root.X,Root.Y,Root.Z),new(Head.X,-Head.Y,-Head.Z),M(RightArm),M(LeftArm),M(RightFoot),M(LeftFoot),Grounded);
    }
    public bool Finite=>new[]{Torso,Root,Head,LeftArm.Angles,LeftArm.Offset,RightArm.Angles,RightArm.Offset,LeftFoot.Angles,LeftFoot.Offset,RightFoot.Angles,RightFoot.Offset}.All(v=>float.IsFinite(v.X)&&float.IsFinite(v.Y)&&float.IsFinite(v.Z));
}
public readonly record struct SportKey(float Phase,SportPose Pose);
public sealed record SportMotion(string Id,float Seconds,bool Loop,double SourceStart,double SourceEnd,string Source,SportKey[] Keys,string Status="Approximate",string Notes="Depth and joint angles estimated from monocular footage")
{
    public SportPose At(float seconds)
    {
        if(!float.IsFinite(seconds))seconds=0;
        float t=Loop ? (Math.Max(0,seconds)%Seconds)/Seconds : Math.Clamp(seconds/Seconds,0,1);
        int i=0;while(i+1<Keys.Length && Keys[i+1].Phase<t)i++;
        if(i+1==Keys.Length)return Keys[^1].Pose;
        var a=Keys[i];var b=Keys[i+1];float blend=Math.Clamp((t-a.Phase)/Math.Max(.00001f,b.Phase-a.Phase),0,1);
        return SportPose.Blend(a.Pose,b.Pose,blend);
    }
}

public static class SportMotions
{
    private const string Primary="https://www.youtube.com/watch?v=mNN-Mwmah0k";
    private static SportJoint Joint(float pitch,float y=0,float z=0,float roll=0)=>new(new(pitch,0,roll),new(0,y,z));
    // Authored silhouettes from the privately retained frame sheets. Coordinates
    // are torso widths, angles degrees. No source animation data is imported.
    private static SportPose Run(float left,float right,float liftLeft,float liftRight,float footLeft,float footRight,float bob,float pitch,bool fast)=>
        new(new(pitch,0,0),new(0,bob,0),new(-pitch*.45f,0,0),Joint(-left,roll:-9),Joint(-right,roll:9),Joint(footLeft,liftLeft,left*(fast ? .011f : .013f)),Joint(footRight,liftRight,right*(fast ? .011f : .013f)),bob<.035f);
    private static SportKey[] RunKeys(bool fast)
    {
        float amplitude=fast ? 43 : 30;
        // Contact -> compression -> passing/flight -> opposite contact. The
        // passing feet stay above the floor rather than sweeping through it.
        return new[]{
            new SportKey(0,Run(amplitude,-amplitude,0,.17f,-18,26,0,fast ? 9 : 5,fast)),
            new SportKey(.125f,Run(amplitude*.4f,-amplitude*.4f,.05f,.24f,-5,35,.055f,fast ? 11 : 7,fast)),
            new SportKey(.25f,Run(0,0,.20f,.20f,27,-5,.11f,fast ? 9 : 5,fast)),
            new SportKey(.375f,Run(-amplitude*.65f,amplitude*.65f,.23f,.055f,35,-12,.06f,fast ? 7 : 4,fast)),
            new SportKey(.5f,Run(-amplitude,amplitude,.17f,0,26,-18,0,fast ? 9 : 5,fast)),
            new SportKey(.625f,Run(-amplitude*.4f,amplitude*.4f,.24f,.05f,35,-5,.055f,fast ? 11 : 7,fast)),
            new SportKey(.75f,Run(0,0,.20f,.20f,-5,27,.11f,fast ? 9 : 5,fast)),
            new SportKey(.875f,Run(amplitude*.65f,-amplitude*.65f,.055f,.23f,-12,35,.06f,fast ? 7 : 4,fast)),
            new SportKey(1,Run(amplitude,-amplitude,0,.17f,-18,26,0,fast ? 9 : 5,fast))};
    }
    private static SportPose Stance(float turn,float bob)=>new(new(3,turn,0),new(0,bob,0),new(-2,-turn*.25f,0),Joint(-25,roll:-12),Joint(-20,roll:12),Joint(-4,z:.08f),Joint(4,z:-.08f));
    private static SportPose Strike(float turn,float arm,float step,float dip)=>new(new(arm< -80 ? 18 : 5,turn,0),new(0,dip,0),new(-3,-turn*.3f,0),Joint(-25,roll:-12),Joint(arm,roll:12),Joint(-4,z:step),Joint(7,z:-.10f));
    public static readonly SportMotion[] All={
        new("race_run_normal",.70f,true,778.50,779.20,Primary,RunKeys(false),Notes:"Blue NPC cycle; hands alternate below the head. Back-side depth partly occluded; timing estimate ±0.08 s."),
        new("race_run_fast",.48f,true,779.80,780.28,Primary,RunKeys(true),Notes:"Selected Dark Tamagochi, alternate feet and arms; animal parts excluded from retarget. Timing estimate ±0.05 s."),
        new("karate_idle",1.0f,true,968.50,969.50,Primary,new[]{new SportKey(0,Stance(-4,0)),new SportKey(.25f,Stance(0,-.018f)),new SportKey(.5f,Stance(4,0)),new SportKey(.75f,Stance(0,-.018f)),new SportKey(1,Stance(-4,0))},Notes:"Low paws, staggered feet; body/head depth estimated. Native facial design and animal parts are not copied."),
        new("karate_approach",.80f,true,971.0,971.80,Primary,new[]{new SportKey(0,Stance(-4,0)),new SportKey(.2f,Stance(-4,.04f) with{LeftFoot=Joint(-22,.16f,.22f),RightFoot=Joint(12,0,-.12f)}),new SportKey(.45f,Stance(2,.015f) with{LeftFoot=Joint(0,0,.14f),RightFoot=Joint(-16,.09f,-.02f)}),new SportKey(.7f,Stance(4,.03f) with{LeftFoot=Joint(8,0,-.06f),RightFoot=Joint(-18,.13f,.16f)}),new SportKey(1,Stance(-4,0))},Notes:"Short two-foot advance; displacement remains owned by combat simulation."),
        new("karate_punch",1.20f,false,972.55,973.75,Primary,new[]{new SportKey(0,Stance(0,0)),new SportKey(.18f,Strike(-14,-5,-.02f,-.02f)),new SportKey(.33f,Strike(-25,15,-.04f,-.045f)),new SportKey(KarateContact.ImpactSwing,Strike(18,-94,.16f,-.015f)),new SportKey(.57f,Strike(14,-82,.14f,0)),new SportKey(.72f,Strike(6,-42,.10f,0)),new SportKey(.9f,Stance(0,0)),new SportKey(1,Stance(0,0))},Notes:"Observed forward paw strike; contact is phase-aligned to the existing rule. Hidden elbow/depth unresolved; not claimed as exact 3D capture.")
    };
    // Karate moves authored for MoriGarden without reference footage. Each attack runs
    // preparation -> wind-up -> contact (KarateContact.ImpactAt) -> limb return -> stance.
    // Clips are sampled by phase (Seconds 1) or by action seconds (Seconds = action length).
    private static SportJoint J(float pitch,float x=0,float y=0,float z=0,float roll=0)=>new(new(pitch,0,roll),new(x,y,z));
    private static SportPose K(float pitch=3,float turn=0,float roll=0,float dip=0,float lunge=0,float sway=0,float head=-2,float headTurn=0,SportJoint? la=null,SportJoint? ra=null,SportJoint? lf=null,SportJoint? rf=null)=>
        new(new(pitch,turn,roll),new(sway,dip,lunge),new(head,headTurn,0),la ?? J(-25,roll:-12),ra ?? J(-20,roll:12),lf ?? J(-4,z:.08f),rf ?? J(4,z:-.08f));
    private static SportMotion Move(string id,float seconds,bool loop,string notes,params SportKey[] keys)=>new(id,seconds,loop,0,0,"",keys,"Authored",notes);
    private static SportKey At(float phase,SportPose pose)=>new(phase,pose);
    // Sitting: upright body resting on the mat, feet forward (the floor support lowers the body).
    private static SportPose Sit(float pitch=0,float head=4,SportJoint? la=null,SportJoint? ra=null,SportJoint? lf=null,SportJoint? rf=null)=>
        K(pitch,dip:-.30f,head:head,la:la ?? J(-12,roll:-22),ra:ra ?? J(-12,roll:22),lf:lf ?? J(-112,y:.62f,z:.44f,roll:6),rf:rf ?? J(-112,y:.62f,z:.44f,roll:-6));
    private static readonly SportPose Lying=K(-90,dip:-.2f,head:6,la:J(-35,roll:-62),ra:J(-35,roll:62),lf:J(-40,y:.08f,z:.18f),rf:J(-30,y:.05f,z:.10f));
    private static readonly SportPose GuardHigh=K(8,dip:-.05f,head:8,la:J(-132,z:.05f,roll:30),ra:J(-132,z:.05f,roll:-30),lf:J(-4,z:.13f),rf:J(4,z:-.13f));
    private static readonly SportPose Meditating=Sit(2,12,J(-74,z:.04f,roll:40),J(-74,z:.04f,roll:-40),J(-100,y:.60f,z:.38f,roll:22),J(-100,y:.60f,z:.38f,roll:-22));
    private static SportPose Tired(float bend)=>K(bend*.35f,dip:-.05f-(bend-20)*.006f,lunge:-.28f,head:bend*1.1f,la:J(-24,z:.05f,roll:6),ra:J(-24,z:.05f,roll:-6),lf:J(-4,z:.10f),rf:J(4,z:-.10f));
    private static SportPose Flail(bool left)=>K(-24,head:-16,la:J(left ? -160 : -118,roll:-40),ra:J(left ? -118 : -160,roll:40),lf:left ? J(-30,y:.14f,z:.20f) : J(10,y:.04f,z:-.10f),rf:left ? J(10,y:.04f,z:-.10f) : J(-30,y:.14f,z:.20f)) with{Grounded=false};
    public static readonly SportMotion[] Karate={
        // Kind 0: quick left jab, the right paw stays up by the chin.
        Move("karate_jab",1,false,"Left jab: left shoulder turns forward, short step, paw to the face at contact .46.",
            At(0,K()),At(.16f,K(4,-10,la:J(-40,roll:-10),ra:J(-55,roll:22))),At(.32f,K(5,-16,dip:-.02f,la:J(-18,y:.03f,roll:-14),ra:J(-62,roll:24),lf:J(-6,z:.11f))),
            At(.46f,K(12,20,lunge:.12f,head:-6,la:J(-118,roll:8),ra:J(-60,roll:26),lf:J(-8,z:.16f),rf:J(8,z:-.11f))),At(.58f,K(11,16,lunge:.10f,la:J(-108,roll:6),ra:J(-60,roll:24),lf:J(-8,z:.14f),rf:J(6,z:-.10f))),
            At(.74f,K(6,5,lunge:.04f,la:J(-50,roll:-6),ra:J(-45,roll:18))),At(.90f,K()),At(1,K())),
        // Kind 1: right straight driven by a hip turn.
        Move("karate_strike_variant",1,false,"Right straight: shoulder loads back, hip turns through, step-in at contact .50.",
            At(0,K()),At(.16f,K(5,18,dip:-.03f,la:J(-42,roll:-16),ra:J(4,roll:20))),At(.34f,K(6,30,dip:-.05f,la:J(-58,roll:-10),ra:J(26,y:.04f,roll:26),lf:J(-6,z:.12f))),
            At(.50f,K(16,-22,dip:-.02f,lunge:.14f,head:-6,la:J(-16,roll:-22),ra:J(-118,roll:-6),lf:J(-8,z:.17f),rf:J(10,z:-.12f))),At(.62f,K(14,-18,lunge:.12f,la:J(-20,roll:-20),ra:J(-106,roll:-4),lf:J(-8,z:.15f),rf:J(8,z:-.11f))),
            At(.78f,K(7,-6,lunge:.05f,ra:J(-46,roll:8))),At(.92f,K()),At(1,K())),
        // Kind 2: front push kick with the right foot.
        Move("karate_kick",1,false,"Front kick: weight onto the left foot, knee chamber, sole out at contact .50, retract, plant.",
            At(0,K()),At(.16f,K(-2,dip:-.03f,la:J(-55,roll:-20),ra:J(-50,roll:20),lf:J(-4,z:.04f),rf:J(0,z:-.06f))),
            At(.34f,K(-6,4,lunge:.10f,la:J(-62,roll:-30),ra:J(-40,roll:34),lf:J(-4,z:0),rf:J(-35,y:.38f,z:.18f))),
            At(.50f,K(-12,6,lunge:.32f,head:-6,la:J(-72,roll:-40),ra:J(-22,roll:46),lf:J(-2,z:-.04f),rf:J(-28,x:-.20f,y:.20f,z:.62f))),At(.62f,K(-10,5,lunge:.28f,la:J(-68,roll:-36),ra:J(-24,roll:42),lf:J(-2,z:-.04f),rf:J(-24,x:-.18f,y:.18f,z:.52f))),
            At(.76f,K(-5,2,lunge:.08f,la:J(-50,roll:-24),ra:J(-30,roll:28),lf:J(-4,z:.02f),rf:J(-22,y:.22f,z:.12f))),At(.90f,K(rf:J(4,z:-.04f))),At(1,K())),
        // Kind 3: heavy double-palm thrust from a deep crouch and coil.
        Move("karate_strong",1,false,"Strong strike: crouch, coil the torso, step in and drive both palms; contact .58 (longest wind-up).",
            At(0,K()),At(.14f,K(8,14,dip:-.05f,la:J(-36,roll:-10),ra:J(-10,roll:20),lf:J(-6,z:.10f),rf:J(6,z:-.12f))),
            At(.38f,K(10,34,dip:-.10f,lunge:-.04f,headTurn:-14,la:J(-70,roll:-6),ra:J(32,y:.04f,roll:30),lf:J(-6,z:.12f),rf:J(6,z:-.14f))),
            At(.50f,K(14,8,dip:-.06f,lunge:.10f,la:J(-60,roll:6),ra:J(-58,roll:-6),lf:J(-12,y:.12f,z:.22f),rf:J(8,z:-.15f))),
            At(.58f,K(22,-4,dip:-.03f,lunge:.20f,head:-8,la:J(-112,roll:16),ra:J(-114,roll:-16),lf:J(-8,z:.26f),rf:J(12,z:-.17f))),At(.72f,K(18,-3,lunge:.18f,la:J(-104,roll:14),ra:J(-106,roll:-14),lf:J(-8,z:.24f),rf:J(10,z:-.16f))),
            At(.86f,K(8,-1,lunge:.06f,la:J(-45,roll:-4),ra:J(-42,roll:4),lf:J(-5,z:.12f))),At(1,K())),
        // Kind 4: full turn with the arms flung out, the right foot lands at contact .62.
        Move("karate_spin_kick",1,false,"Spinning kick: pivot on the left foot through a full turn, right sole meets the target at .62.",
            At(0,K()),At(.14f,K(4,-25,dip:-.04f,la:J(-50,roll:-30),ra:J(-50,roll:30))),
            At(.30f,K(0,-120,dip:-.02f,la:J(-60,roll:-58),ra:J(-60,roll:58),lf:J(-4,z:0),rf:J(-22,y:.24f,z:.08f))),
            At(.46f,K(-6,-250,lunge:.12f,la:J(-62,roll:-60),ra:J(-58,roll:60),lf:J(-4,z:0),rf:J(-35,y:.36f,z:.24f))),
            At(.62f,K(-12,-360,lunge:.32f,head:-6,la:J(-72,roll:-46),ra:J(-28,roll:50),lf:J(-2,z:-.04f),rf:J(-28,x:-.20f,y:.20f,z:.62f))),At(.72f,K(-10,-362,lunge:.28f,la:J(-66,roll:-40),ra:J(-30,roll:44),lf:J(-2,z:-.04f),rf:J(-24,x:-.18f,y:.18f,z:.52f))),
            At(.84f,K(-4,-360,lunge:.08f,la:J(-45,roll:-24),ra:J(-34,roll:26),rf:J(-20,y:.22f,z:.10f))),At(.94f,K(3,-360,rf:J(4,z:-.06f))),At(1,K(3,-360))),
        // Guard over GuardRaise seconds; the hold and the block shove are added in KaratePose.
        Move("karate_guard",TamagochiKarate.GuardRaise,false,"Guard: crouch, both paws up in front of the face.",At(0,K()),At(1,GuardHigh)),
        Move("karate_guard_shock",.30f,false,"Blocked blow: paws and torso pushed back, then the guard settles.",At(0,GuardHigh),
            At(.25f,K(-6,dip:-.06f,lunge:-.06f,head:-4,la:J(-112,z:.02f,roll:32),ra:J(-112,z:.02f,roll:-32),lf:J(-4,z:.13f),rf:J(8,y:.05f,z:-.18f))),At(1,GuardHigh)),
        // Authored towards the actor's +X side; mirrored for a sidestep to the left.
        Move("karate_dodge",.70f,false,"Sidestep: lean and step across the attack line, then return to the stance.",
            At(0,K()),At(.12f,K(4,-6,-10,dip:-.02f,sway:.05f,head:4,la:J(-45,roll:-40),ra:J(-30,roll:10),rf:J(0,x:.12f,y:.08f,z:-.04f))),
            At(.32f,K(6,-12,-24,dip:-.05f,sway:.14f,head:8,la:J(-60,roll:-55),ra:J(-35,roll:6),lf:J(-4,x:-.02f,z:.06f),rf:J(4,x:.20f,z:-.06f))),
            At(.55f,K(5,-8,-18,dip:-.04f,sway:.12f,head:6,la:J(-52,roll:-45),ra:J(-32,roll:8),lf:J(-4,z:.06f),rf:J(4,x:.16f,z:-.06f))),
            At(.85f,K(4,-2,-5,sway:.03f)),At(1,K())),
        // Hit (0.28 s) and the following Recover (0.16 s) as one reaction.
        Move("karate_hit",.44f,false,"Hit: head and body snap back, arms fly out, one foot lifts; wobble, then stance.",
            At(0,K()),At(.14f,K(-22,4,6,lunge:-.10f,head:-18,la:J(-72,roll:-46),ra:J(-66,roll:46),lf:J(-12,y:.12f,z:.12f),rf:J(8,z:-.18f))),
            At(.38f,K(-12,-3,-6,lunge:-.06f,head:-8,la:J(-48,roll:-34),ra:J(-44,roll:34),lf:J(-6,y:.04f,z:.10f),rf:J(6,z:-.14f))),
            At(.64f,K(-3,2,3,head:-3,la:J(-34,roll:-18),ra:J(-28,roll:18))),At(1,K())),
        Move("karate_knockdown",1.30f,false,"Knockdown: stagger back, fall onto the back, bounce once, lie still.",
            At(0,K(-16,head:-14,la:J(-70,roll:-46),ra:J(-66,roll:46))),At(.10f,K(-36,lunge:-.08f,head:-18,la:J(-110,roll:-50),ra:J(-104,roll:50),lf:J(-24,y:.14f,z:.18f),rf:J(8,z:-.12f))),
            At(.24f,K(-74,dip:-.10f,head:-12,la:J(-120,roll:-56),ra:J(-116,roll:56),lf:J(-44,y:.18f,z:.30f),rf:J(-30,y:.12f,z:.20f))),
            At(.31f,K(-93,dip:-.2f,head:8,la:J(-45,roll:-66),ra:J(-45,roll:66),lf:J(-46,y:.12f,z:.24f),rf:J(-36,y:.08f,z:.14f))),
            At(.38f,K(-82,dip:-.2f,head:2,la:J(-50,roll:-62),ra:J(-50,roll:62),lf:J(-50,y:.16f,z:.26f),rf:J(-40,y:.12f,z:.18f))),At(.48f,Lying),At(1,Lying)),
        Move("karate_rise",1.20f,false,"Rise: roll up to sitting with the paws pushing on the mat, gather the feet, stand.",
            At(0,Lying),At(.24f,K(-52,dip:-.24f,head:10,la:J(28,roll:-30),ra:J(28,roll:30),lf:J(-60,y:.34f,z:.34f),rf:J(-60,y:.34f,z:.34f))),
            At(.50f,Sit(-4,8,J(18,roll:-34),J(18,roll:34))),At(.74f,K(24,dip:-.12f,head:-6,la:J(-10,roll:-30),ra:J(-10,roll:30),lf:J(-8,z:.10f),rf:J(-2,z:-.04f))),At(1,K())),
        Move("karate_meditate",4,true,"Meditation: sitting, feet together in front, paws pressed together, slow breathing.",
            At(0,Meditating),At(.5f,Meditating with{Torso=new(5,0,0),Head=new(15,0,0)}),At(1,Meditating)),
        Move("karate_meditate_exit",.45f,false,"Leaving meditation: paws apart, feet under the body, stand into the stance.",
            At(0,Meditating),At(.45f,K(22,dip:-.12f,head:-4,la:J(-30,roll:-24),ra:J(-30,roll:24),lf:J(-8,z:.10f),rf:J(-2,z:-.04f))),At(1,K())),
        Move("karate_win",.80f,true,"Victory: both arms high, pumping alternately (the hop is added in KaratePose).",
            At(0,K(-6,head:-12,la:J(-160,roll:-42),ra:J(-140,roll:46))),At(.5f,K(-6,head:-12,la:J(-140,roll:-46),ra:J(-160,roll:42))),At(1,K(-6,head:-12,la:J(-160,roll:-42),ra:J(-140,roll:46)))),
        Move("karate_lose",1.0f,false,"Defeat: sit down, slump, paws in the lap, head hanging.",
            At(0,K()),At(.45f,K(18,dip:-.16f,head:10,la:J(-14,roll:-20),ra:J(-14,roll:20),lf:J(-20,z:.18f),rf:J(-20,z:.10f))),
            At(.75f,Sit(5,30)),At(1,Sit(6,34,J(-24,z:.02f,roll:8),J(-24,z:.02f,roll:-8)))),
        Move("karate_tired",.70f,true,"Exhausted: bent over, paws towards the knees, quick heavy breathing.",At(0,Tired(20)),At(.5f,Tired(25)),At(1,Tired(20))),
        Move("karate_ring_out",.50f,true,"Ring Out: flailing while falling off the platform edge (not grounded).",At(0,Flail(true)),At(.5f,Flail(false)),At(1,Flail(true)))
    };
    public static SportMotion? Find(string id)=>All.FirstOrDefault(c=>c.Id==id) ?? Karate.FirstOrDefault(c=>c.Id==id);
    // Every clip the rig check samples: the referenced ones and the authored karate moves.
    public static System.Collections.Generic.IEnumerable<SportMotion> Every=>All.Concat(Karate);
}
