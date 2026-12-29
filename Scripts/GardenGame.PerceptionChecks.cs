using System;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool perceptionCheckStarted;

    private async void RunPerceptionChecks()
    {
        if (perceptionCheckStarted) return;
        perceptionCheckStarted = true;
        SetPhysicsProcess(false);
        try
        {
            static void Check(bool ok, string message)
            {
                if (!ok) throw new InvalidOperationException(message);
                GD.Print("PERCEPTION_OK: " + message);
            }

            var observer = new CharacterBody3D { Position = Vector3.Up * 60, CollisionLayer = 1 };
            observer.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = .5f } });
            world.AddChild(observer);
            var target = new StaticBody3D { Position = observer.Position + Vector3.Back * 3, CollisionLayer = 1 };
            target.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = Vector3.One } });
            world.AddChild(target);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            var point = target.GlobalPosition + Vector3.Up * .30f;
            Check(TamagochiPerception.Check(observer, point, target, minimumDot: .5f).Visible,
                "Forward ray excludes the observer body and accepts the target collider");
            Check(TamagochiPerception.Check(observer, point, target, range: 2).Status == TamagochiVisibility.OutOfRange,
                "Range rejection is distinct from obstruction");
            Check(TamagochiPerception.Check(observer, point, target, facing: Vector3.Forward, minimumDot: .5f).Status == TamagochiVisibility.OutsideFieldOfView &&
                TamagochiPerception.Check(observer, point, target, facing: Vector3.Right, minimumDot: .5f).Status == TamagochiVisibility.OutsideFieldOfView,
                "Targets behind and beside the observer fail the specified field of view");
            var obstacle = new StaticBody3D { Position = observer.Position + Vector3.Back * 1.5f, CollisionLayer = 1 };
            obstacle.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = Vector3.One } });
            world.AddChild(obstacle);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            Check(TamagochiPerception.Check(observer, point, target).Status == TamagochiVisibility.Occluded,
                "A new unrelated collider blocks sight immediately");
            var before = observer.GlobalPosition;
            Check(TamagochiPerception.Check(observer, point, target, observerPosition:before + Vector3.Up * 2).Visible &&
                observer.GlobalPosition == before, "A future eye position can see over the obstacle without moving the observer");
            target.QueueFree();
            Check(TamagochiPerception.Check(observer, point, target).Status == TamagochiVisibility.TargetUnavailable,
                "A deleted target is rejected");
            var seed = ImportedTamagochi.Build(observer,"seed");
            float seedHeight = TamagochiPerception.Eyes(observer).Y;
            seed.QueueFree();
            var grown = ImportedTamagochi.Build(observer,"stone");
            Check(TamagochiPerception.Eyes(observer).Y > seedHeight, "Model forms use different geometry-based eye heights");
            float height = TamagochiPerception.Eyes(observer).Y;
            if (grown.FindChild("HeadPivot",true,false) is Node3D head) head.Rotation = new(.2f,.4f,0);
            Check(TamagochiPerception.Eyes(observer).Y == height, "Decorative head motion leaves simulation eyes stable");
            var gaze = new TamagochiAttention();
            var a = TamagochiAttentionOwner.Runtime("a");
            var b = TamagochiAttentionOwner.Runtime("b");
            gaze.Set(b,Vector3.Right,null,2,50,null);
            gaze.Set(a,Vector3.Left,null,2,50,null);
            Check(gaze.Resolve(1)==Vector3.Left,"Equal priority uses a stable order");
            gaze.Release(a);gaze.Release(b);
            gaze.Set(a,Vector3.Left,null,2,50,null);
            gaze.Set(b,Vector3.Right,null,2,50,null);
            Check(gaze.Resolve(1)==Vector3.Left,"Reversing submissions preserves the selected target");
            var next = TamagochiAttentionOwner.Runtime("a");
            gaze.Release(a);
            gaze.Set(next,Vector3.Zero,obstacle,2,70,null);
            Check(!gaze.Release(a) && gaze.Resolve(1)==obstacle.GlobalPosition,
                "A prior token cannot clear the new attention owner");
            obstacle.Position+=Vector3.Up;
            Check(gaze.Resolve(1)==obstacle.GlobalPosition,"A live node target follows its movement");
            obstacle.QueueFree();
            Check(gaze.Resolve(1)==Vector3.Right && gaze.Resolve(2)==null,
                "Removal and expiry leave only current targets");
            ImportedTamagochi.SleepPose(grown);
            var sleeping = grown.Transform;
            var foot = (Node3D)grown.FindChild("FootL",true,false);
            var restingFoot = foot.Transform;
            ImportedTamagochi.MovePose(grown,1,true,false,false,false,false,false,authoredPhase:true);
            Check(grown.PoseKind==TamagochiPoseKind.Sleep && grown.Transform==sleeping && foot.Transform==restingFoot,
                "A late ground request leaves the authored sleep transforms intact");
            ImportedTamagochi.Gait(grown,1,true,false);
            Check(foot.Transform==restingFoot,"A raw gait request cannot overwrite a protected foot");
            Check(TamagochiPerception.Check(observer,point,range:-1).Status==TamagochiVisibility.InvalidQuery &&
                TamagochiPerception.Check(observer,point,facing:Vector3.Zero,minimumDot:0).Status==TamagochiVisibility.InvalidQuery,
                "Invalid query parameters are rejected before raycasting");
            var orbital=grown.GetNode<EmotionOrb>(NodeNames.MoodOrb);
            orbital.SetIdea(next,"!",false);
            orbital.SetIdea(a,null,false);
            orbital.SetIdea(this,null,false);
            Check(orbital.CurrentGlyph=="!", "A previous or unscoped clear cannot erase the current scoped symbol");
            var slot=new TamagochiActionLifecycle("test",Guid.NewGuid());
            var action=slot.TryPlan("test","test","target","test",null,ActivityInterruptibility.Atomic,0,"fixture")!;
            var owner=new TamagochiAttentionOwner("test",action.Id);
            gaze.Set(owner,point,null,3,70,action);
            Check(gaze.Resolve(2)==point,"A live lifecycle slot authorizes its gaze");
            slot.End(action,TamagochiActionOutcome.Cancelled,"fixture");
            gaze.Set(owner,point,null,3,70,action);
            Check(gaze.Resolve(2)==null,"A finished action cannot refresh its gaze");
            grown._PhysicsProcess(1f/60);
            var grip=TamagochiGrip.For(grown);
            var handler=new object();
            Check(grip.Claim(handler)!=null,"Grip obtains a token for its current run");
            var expiredGrip=grip.Token;
            grip.Release(grip.Token,grown);
            Check(grip.Claim(handler)!=null,"The same executor can start another grip");
            var currentGrip=grip.Token;
            grip.Enter(currentGrip,TamagochiGrip.Phase.Hold);
            grip.Enter(expiredGrip,TamagochiGrip.Phase.Lower);
            grip.Tick(expiredGrip,1);
            grip.Release(expiredGrip,grown);
            Check(grip.Owns(currentGrip) && grip.Stage==TamagochiGrip.Phase.Hold && grip.StageTime==0,
                "Old enter, tick and release cannot affect a new grip of the same executor");
            var paw=(Node3D)grown.FindChild("PaddleL",true,false);
            var pawBefore=paw.Transform;
            Check(float.IsPositiveInfinity(TamagochiGrip.TwoPaws(grown,paw.GlobalPosition,paw.GlobalPosition,1,expiredGrip)) &&
                paw.Transform==pawBefore,"A stale grip token cannot change a paw transform");
            ImportedTamagochi.MovePose(grown,4,true,false,false,false,false,false,authoredPhase:true);
            Check(paw.Transform.IsEqualApprox(pawBefore),"Ground gait preserves the claimed arm transform");
            ImportedTamagochi.SleepPose(grown);
            sleeping=grown.Transform;
            grip.Release(grip.Token,grown);
            Check(grown.Transform==sleeping,"Grip release does not reset a newly authored sleep pose");
            grown._PhysicsProcess(1f/60);
            var one=grip.Claim(handler,TamagochiGrip.Hands.Right);
            var rightPaw=(Node3D)grown.FindChild("PaddleR",true,false);
            var rightBefore=rightPaw.Transform;
            Check(one!=null && float.IsPositiveInfinity(TamagochiGrip.OnePaw(grown,paw.GlobalPosition,false,1,one)),
                "A right hand lease cannot authorize a left hand contact");
            ImportedTamagochi.MovePose(grown,1,true,false,false,false,false,false,authoredPhase:true);
            var freeAtOne=paw.Transform;
            ImportedTamagochi.MovePose(grown,2,true,false,false,false,false,false,authoredPhase:true);
            Check(rightPaw.Transform.IsEqualApprox(rightBefore) && !paw.Transform.IsEqualApprox(freeAtOne),
                "Ground gait animates the free hand and preserves the held hand");
            grip.Release(one,grown);
            var channels=grown.VisualOwnership;
            var left=channels.Create("left");
            var right=channels.Create("right");
            var leftArm=TamagochiVisualChannels.LeftArm;
            var rightArm=TamagochiVisualChannels.RightArm;
            Check(channels.TryAcquire(left,leftArm) && channels.TryAcquire(left,leftArm),"Acquisition is idempotent");
            Check(!channels.TryAcquire(right,leftArm|rightArm) && !channels.Occupied(rightArm),
                "A conflicting two-channel request leaves the free channel untouched");
            grown._PhysicsProcess(1f/60);
            Check(channels.Owns(left,leftArm),"Channel ownership survives a presentation step");
            Check(channels.TryTransfer(left,right,leftArm) && channels.Owns(right,leftArm),"Transfer replaces the active owner");
            channels.Release(left,leftArm);
            Check(channels.Owns(right,leftArm),"Releasing the old owner leaves the new owner intact");
            var replacement=ImportedTamagochi.Build(observer,"stone");
            var orbOwner=TamagochiAttentionOwner.Runtime("replacement fixture");
            grown.GetNode<EmotionOrb>(NodeNames.MoodOrb).SetIdea(orbOwner,"!",false);
            ImportedTamagochi.Attend(grown,orbOwner,observer.GlobalPosition+Vector3.Back*3,65,seconds:2);
            var blinkDeadline=grown.BlinkDeadline;
            var clock=grown.PresentationClock;
            ImportedTamagochi.RebindPresentation(grown,replacement);
            Check(replacement.PresentationClock==clock && replacement.BlinkDeadline==blinkDeadline &&
                replacement.GetNode<EmotionOrb>(NodeNames.MoodOrb).CurrentGlyph=="!",
                "A replacement model retains the running visual clock, blink deadline and scoped symbol");
            Check(!replacement.VisualOwnership.Owns(right,leftArm),"A replacement cannot accept the old model's channel lease");
            var carriedPet=new PetState();
            ImportedTamagochi.BindPresentation(replacement,carriedPet,held:true,id:"carry-fixture");
            ImportedTamagochi.HeldPose(replacement,0);
            replacement._PhysicsProcess(1f/60);
            var heldTransform=replacement.Transform;
            var heldFoot=(Node3D)replacement.FindChild("FootL",true,false);
            var heldFootTransform=heldFoot.Transform;
            ImportedTamagochi.MovePose(replacement,1,true,false,false,false,false,false,authoredPhase:true);
            Check(replacement.Transform==heldTransform && heldFoot.Transform==heldFootTransform &&
                replacement.VisualOwnership.Occupied(TamagochiVisualChannels.Body),
                "Carrying retains visual ownership across presentation frames");
            ImportedTamagochi.BindPresentation(replacement,carriedPet,held:false,id:"carry-fixture");
            Check(!replacement.VisualOwnership.Occupied(TamagochiVisualChannels.Body),"Putting down releases the carrying channels");
            grown.QueueFree();
            Check(!channels.Owns(right,leftArm),"Queued model removal invalidates its leases");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError("PERCEPTION_CHECK_FAILED: " + error);
            GetTree().Quit(1);
        }
    }
}
