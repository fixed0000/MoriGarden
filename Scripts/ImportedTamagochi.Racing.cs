using Godot;

namespace Mori;

public partial class ImportedTamagochi
{
    private bool racingWet;
    // (U.4.5) A flight segment is posed as guided flight only for a racer that passes the existing
    // flight predicate and is not failing the segment; race physics and outcomes are unchanged.
    internal static bool RaceGuidedFlight(PetState pet,RaceObstaclePhase stage)=>
        stage!=RaceObstaclePhase.FailedFlight && TamagochiTraversalProfile.CanConsiderCrossingFlight(pet);
    private float racingWaterTransition;
    private TamagochiPoseKind? racingAuthority;
    // The race owns a racer's protected poses (swimming, flying, climbing, a trip) while they last.
    private static TamagochiPoseKind? RacingProtected(RaceEntrant racer,RaceSurface surface)=>
        racer.Action is RaceAction.Fall or RaceAction.Prone ? TamagochiPoseKind.Distress : racer.Action==RaceAction.Rise ? TamagochiPoseKind.Rise :
        racer.Action==RaceAction.Finish ? null : surface==RaceSurface.Swim ? TamagochiPoseKind.Water :
        surface==RaceSurface.Fly || racer.Traversal.Phase is RaceObstaclePhase.Climb or RaceObstaclePhase.Mount or RaceObstaclePhase.Takeoff or RaceObstaclePhase.FailedFlight ? TamagochiPoseKind.Air : null;
    internal static void RacingPose(ImportedTamagochi art,RaceEntrant racer,RaceSurface surface,float time,float dt)
    {
        art.racingAuthority=RacingProtected(racer,surface);
        if(art.racingAuthority==null)ReleasePose(art,racer);
        using var authority=art.racingAuthority is {} kind ?
            Authorize(art,racer,kind,()=>art.racingAuthority!=null,"Race: "+kind) : default;
        art.sportMotionDriven=false;
        var previousRotation=art.Quaternion;var previousPosition=art.Position;
        var traversal=racer.Traversal;var stage=traversal.Phase;
        bool moving=racer.Action==RaceAction.Move && !traversal.OwnsMovement;
        bool water=surface==RaceSurface.Swim,air=surface==RaceSurface.Fly;
        if(water!=art.racingWet){art.racingWet=water;art.racingWaterTransition=.22f;}
        art.GetNode<EmotionOrb>(NodeNames.MoodOrb).SetIdea(racer,racer.Reaction=="cheer" ? "!" : null,racer.Reaction=="cheer");
        float gait=traversal.Travelled*13;
        MovePose(art,gait,moving,water,TamagochiTraversalProfile.CanSwim(racer.Pet),!racer.Winded && TamagochiWalkingPace.Sprints(racer.Pet.Run,racer.Pet.RunAbility,racer.Speed),air,air && RaceGuidedFlight(racer.Pet,stage),authoredPhase:water || air,forceCrawl:racer.Winded);
        if(stage==RaceObstaclePhase.Climb)RaceClimb(art,traversal.Travelled*TamagochiTraversalProfile.ClimbPhasePerMetre);
        if(stage==RaceObstaclePhase.FailedFlight){art.alignSoles=false;art.Rotation=new(.45f,0,Mathf.Sin(time*7)*.06f);Express(art,racer,TamagochiExpression.Surprised);}
        if(stage==RaceObstaclePhase.Prepare || racer.Action==RaceAction.Ready)
        {
            StandForAction(art);art.Rotation=new(.18f,0,0);art.Position=Vector3.Down*.018f;Express(art,racer,TamagochiExpression.Focused);
            foreach(string side in new[]{"L","R"})if(art.FindChild("Paddle"+side,true,false) is Node3D paw)paw.Rotation=new(.4f,0,side=="L" ? -.18f : .18f);
        }
        if(stage==RaceObstaclePhase.Takeoff){art.alignSoles=false;art.Rotation=new(-.18f+.5f*traversal.Progress,0,0);foreach(string side in new[]{"L","R"})if(art.FindChild("Foot"+side,true,false) is Node3D foot)foot.Rotation=new(-.8f*Mathf.Sin(traversal.Progress*Mathf.Pi),0,0);}
        if(stage==RaceObstaclePhase.Mount)
        {
            WallClimbPose(art,traversal.Travelled*TamagochiTraversalProfile.ClimbPhasePerMetre,traversal.Progress,false);
        }
        if(stage==RaceObstaclePhase.Land && !water){StandForAction(art);float settle=Mathf.Sin(traversal.Progress*Mathf.Pi);art.Rotation=new(settle*.3f,0,0);art.Position=Vector3.Down*settle*.025f;}
        if(racer.Action is RaceAction.Fall or RaceAction.Prone or RaceAction.Rise)TripPose(art,racer.Action,racer.TripAge,racer);
        else if(racer.Winded && moving && !water && !air && stage==RaceObstaclePhase.Run){Express(art,racer,TamagochiExpression.Sleepy);}
        else if(racer.Reaction=="cheer")Express(art,racer,TamagochiExpression.Delighted);
        if(racer.Action==RaceAction.Finish){Pose(art,TamagochiPoseKind.Idle);Express(art,racer,racer.Place==1 ? TamagochiExpression.Delighted : TamagochiExpression.Sad);}
        if(art.racingWaterTransition>0){art.racingWaterTransition=Mathf.Max(0,art.racingWaterTransition-dt);float blend=1-Mathf.Exp(-18*dt);art.Quaternion=previousRotation.Slerp(art.Quaternion,blend);art.Position=previousPosition.Lerp(art.Position,blend);}
        KeepLimbsAttached(art);
    }
    // A tripped racer: falls flat on its front (resting on the floor with its real shape), then
    // gets up with the shared StandUpPose. Shared with the arm/body check.
    internal static void TripPose(ImportedTamagochi art,RaceAction action,float tripAge,object? owner=null)
    {
        if(action is RaceAction.Fall or RaceAction.Prone)
        {
            art.alignSoles=false;float blend=Mathf.SmoothStep(0,.35f,tripAge);art.Rotation=new(Mathf.Pi/2*blend,0,0);art.Position=Vector3.Up*Mathf.Lerp(.008f,.12f,blend);Pose(art,TamagochiPoseKind.Distress);Express(art,owner ?? art,TamagochiExpression.Surprised);RestOnFloor(art,blend,.15f);
        }
        else if(action==RaceAction.Rise)StandUpPose(art,Quaternion.FromEuler(new(Mathf.Pi/2,0,0)),Vector3.Up*.12f,(tripAge-1.2f)/.6f);
    }
    // Garden climbing (pillar sides, rock steps): the race wall grip while climbing, the race
    // pull-up while getting over the edge (or back over it when climbing down).
    internal static void WallClimbPose(ImportedTamagochi art,float phase,float mount,bool descending)
    {
        RaceClimb(art,descending ? -phase : phase);
        if (mount<0) return;
        float pull=Mathf.Sin(mount*Mathf.Pi);
        art.Rotation=new(pull*.65f,0,0); art.Position+=Vector3.Up*pull*.025f;
        KeepLimbsAttached(art);
    }
    // Crouch before leaping off a perch (k 0..1), as racers prepare for a flight section.
    internal static void PerchTakeoffPose(Node3D art,float k)
    {
        MovePose(art,0,false,false,false,false,false,false);
        if (art is not ImportedTamagochi model) return;
        StandForAction(model); model.alignSoles=false;
        model.Rotation=new(.2f*k,0,0); model.Position=Vector3.Down*.022f*k;
        foreach(string side in new[]{"L","R"})if(model.FindChild("Paddle"+side,true,false) is Node3D paw)paw.Rotation=new(.45f*k,0,(side=="L" ? -.18f : .18f)-(side=="L" ? .4f : -.4f)*k);
        KeepLimbsAttached(model);
    }
    internal static void RaceClimb(ImportedTamagochi art,float phase)
    {
        ClimbPose(art,phase/11);art.alignSoles=false;art.Rotation=Vector3.Zero;
        var actor=(Node3D)art.GetParent();var at=actor.GlobalPosition;var forward=actor.GlobalBasis.Z;var right=actor.GlobalBasis.X;
        float stroke=Mathf.Sin(phase);
        Vector3 Grip(float side,float height)
        {
            var from=at+right*side+Vector3.Up*height;
            using var query=PhysicsRayQueryParameters3D.Create(from-forward*.05f,from+forward*.45f,1);
            var hit=actor.GetWorld3D().DirectSpaceState.IntersectRay(query);
            return hit.Count>0 && Mathf.Abs(((Vector3)hit["normal"]).Y)<.7f ? (Vector3)hit["position"]-forward*.012f : from+forward*.17f;
        }
        // Holds within the arms' natural reach (shoulders are about .15 up): alternating pulls.
        var contact=TamagochiGrip.For(art);
        if(contact.Claim(art) is {} lease)
        {
            try{TamagochiGrip.ClimbingPaws(art,Grip(-.09f,.21f+stroke*.05f),Grip(.09f,.21f-stroke*.05f),lease);}
            finally{contact.Release(lease,art,resetPose:false);}
        }
        foreach(var (side,sign) in new[]{("L",-1),("R",1)})if(art.FindChild("Foot"+side,true,false) is Node3D foot)
        {
            // The feet push against the climb by turning about their joints, alternating with the
            // paws; they stay on the body instead of being moved onto the wall away from the Tamagochi.
            foot.Rotation=new(-.55f-.25f*sign*stroke,0,0);
        }
        KeepLimbsAttached(art);
    }
}
