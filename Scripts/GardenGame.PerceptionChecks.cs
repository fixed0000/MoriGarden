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
            Check(ChaoPerception.Check(observer, point, target, minimumDot: .5f).Visible,
                "Forward ray excludes the observer body and accepts the target collider");
            Check(ChaoPerception.Check(observer, point, target, range: 2).Status == ChaoVisibility.OutOfRange,
                "Range rejection is distinct from obstruction");
            Check(ChaoPerception.Check(observer, point, target, facing: Vector3.Forward, minimumDot: .5f).Status == ChaoVisibility.OutsideFieldOfView &&
                ChaoPerception.Check(observer, point, target, facing: Vector3.Right, minimumDot: .5f).Status == ChaoVisibility.OutsideFieldOfView,
                "Targets behind and beside the observer fail the specified field of view");
            var obstacle = new StaticBody3D { Position = observer.Position + Vector3.Back * 1.5f, CollisionLayer = 1 };
            obstacle.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = Vector3.One } });
            world.AddChild(obstacle);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            Check(ChaoPerception.Check(observer, point, target).Status == ChaoVisibility.Occluded,
                "A new unrelated collider blocks sight immediately");
            var before = observer.GlobalPosition;
            Check(ChaoPerception.Check(observer, point, target, observerPosition:before + Vector3.Up * 2).Visible &&
                observer.GlobalPosition == before, "A future eye position can see over the obstacle without moving the observer");
            target.QueueFree();
            Check(ChaoPerception.Check(observer, point, target).Status == ChaoVisibility.TargetUnavailable,
                "A deleted target is rejected");
            var seed = ImportedChao.Build(observer,"seed");
            float seedHeight = ChaoPerception.Eyes(observer).Y;
            seed.QueueFree();
            var grown = ImportedChao.Build(observer,"stone");
            Check(ChaoPerception.Eyes(observer).Y > seedHeight, "Model forms use different geometry-based eye heights");
            float height = ChaoPerception.Eyes(observer).Y;
            if (grown.FindChild("HeadPivot",true,false) is Node3D head) head.Rotation = new(.2f,.4f,0);
            Check(ChaoPerception.Eyes(observer).Y == height, "Decorative head motion leaves simulation eyes stable");
            var gaze = new ChaoAttention();
            var a = ChaoAttentionOwner.Runtime("a");
            var b = ChaoAttentionOwner.Runtime("b");
            gaze.Set(b,Vector3.Right,null,2,50,null);
            gaze.Set(a,Vector3.Left,null,2,50,null);
            Check(gaze.Resolve(1)==Vector3.Left,"Equal priority uses a stable order");
            gaze.Release(a);gaze.Release(b);
            gaze.Set(a,Vector3.Left,null,2,50,null);
            gaze.Set(b,Vector3.Right,null,2,50,null);
            Check(gaze.Resolve(1)==Vector3.Left,"Reversing submissions preserves the selected target");
            var next = ChaoAttentionOwner.Runtime("a");
            gaze.Release(a);
            gaze.Set(next,Vector3.Zero,obstacle,2,70,null);
            Check(!gaze.Release(a) && gaze.Resolve(1)==obstacle.GlobalPosition,
                "A prior token cannot clear the new attention owner");
            obstacle.Position+=Vector3.Up;
            Check(gaze.Resolve(1)==obstacle.GlobalPosition,"A live node target follows its movement");
            obstacle.QueueFree();
            Check(gaze.Resolve(1)==Vector3.Right && gaze.Resolve(2)==null,
                "Removal and expiry leave only current targets");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError("PERCEPTION_CHECK_FAILED: " + error);
            GetTree().Quit(1);
        }
    }
}
