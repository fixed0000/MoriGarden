using System;
using System.Threading.Tasks;
using Godot;

namespace Mori;

public sealed partial class ClimbPhysicsCheck : Node3D
{
    public override async void _Ready()
    {
        try
        {
            foreach (float dt in new[] { 1f / 30, 1f / 60, 1f / 120 })
            {
                await Exercise(dt, 1.7f, 0, false);
                await Exercise(dt, 3.5f, 1600, true);
            }
            await Exercise(1f / 60, 1.7f, 0, true, drop: true);
            await Exercise(1f / 60, 1.7f, 0, false, blocked: true);
            GD.Print("CLIMB_PHYSICS_OK: box, cylinder, mount, dismount, contact loss and blocked top");
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
    }

    private async Task Exercise(float dt, float height, int power, bool rounded, bool drop = false, bool blocked = false)
    {
        var fixture = new Node3D();
        AddChild(fixture);
        const float floorY = 1.25f;
        AddSolid(fixture, new(0, floorY - .25f, 0), new BoxShape3D { Size = new(5, .5f, 5) });
        Shape3D shape = rounded
            ? new CylinderShape3D { Radius = .65f, Height = height }
            : new BoxShape3D { Size = new(1.3f, height, 1.3f) };
        var wall = AddSolid(fixture, new(0, floorY + height / 2, 0), shape);
        if (blocked) AddSolid(fixture, new(0, floorY + height + .18f, .18f),
            new BoxShape3D { Size = new(.6f, .33f, .6f) });

        var body = new CharacterBody3D { CollisionLayer = 0, CollisionMask = 1, Position = new(0, floorY, .85f) };
        body.AddChild(new CollisionShape3D { Position = Vector3.Up * .18f, Shape = new SphereShape3D { Radius = .17f } });
        fixture.AddChild(body);
        body.Position += Vector3.Up * TamagochiMotion.StandOffset(body);
        var start = body.Position;
        float top = floorY + height;
        var stand = new Vector3(0, top + TamagochiMotion.StandOffset(body), .18f);
        var pet = new PetState { Power = power, Energy = 100 };
        var motion = new TamagochiMotion { GardenPond = false };
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

        bool began = motion.BeginWallClimb(body, Vector3.Back, top, stand, pet);
        Require(began != blocked, "Only an accessible top can begin the climb");
        if (!blocked)
        {
            float time = 0;
            bool mounted = false;
            while (motion.WallClimbing && time < 12)
            {
                motion.Step(body, Vector3.Zero, pet, false, false, dt, false, out _);
                time += dt;
                mounted |= motion.MountProgress >= 0;
                if (drop && time >= 2)
                {
                    drop = false;
                    wall.QueueFree();
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                    await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
                }
            }

            if (!GodotObject.IsInstanceValid(wall))
            {
                Require(motion.Airborne && motion.WallFailure.Contains("lost contact"), "Removing the wall releases the body into ordinary gravity");
                for (int i = 0; i < 120 && motion.Airborne; i++)
                    motion.Step(body, Vector3.Zero, pet, false, false, dt, false, out _);
                Require(!motion.Airborne && Math.Abs(body.Position.Y - start.Y) < .025f, "The body lands on the original floor");
            }
            else
            {
                Require(mounted && !motion.WallClimbing && body.Position.DistanceTo(stand) < .006f,
                    $"Mount reaches supported top at dt {dt}: {body.Position}, {motion.WallFailure}");
                Require(Math.Abs(time - TamagochiTraversalProfile.ClimbSeconds(pet, height)) < .13f, "Estimated ascent and mount time agrees with the executor");
                motion.BeginWallDescent(body, Vector3.Back, top, start, floorY, pet);
                for (int i = 0; i < 12 / dt && motion.WallClimbing; i++)
                    motion.Step(body, Vector3.Zero, pet, false, false, dt, false, out _);
                Require(!motion.WallClimbing && !motion.Airborne && motion.WallFailure.Length == 0 &&
                    Math.Abs(body.Position.Y - start.Y) < .01f, "Dismount restores ground support");
            }
        }
        else Require(body.Position == start && !motion.WallClimbing, "Blocked top does not move the body");

        fixture.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private static StaticBody3D AddSolid(Node3D parent, Vector3 at, Shape3D shape)
    {
        var body = new StaticBody3D { Position = at };
        body.AddChild(new CollisionShape3D { Shape = shape });
        parent.AddChild(body);
        return body;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
