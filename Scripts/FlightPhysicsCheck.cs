using System;
using System.Threading.Tasks;
using Godot;

namespace Mori;

public sealed partial class FlightPhysicsCheck : Node3D
{
    public override async void _Ready()
    {
        try
        {
            var pet = new PetState();
            float previousRange = 0, previousRacePace = 0;
            TamagochiFlight capped = default;
            for (int points = 0; points <= 3266; points++)
            {
                pet.Fly = points;
                var flight = TamagochiTraversalProfile.Flight(pet);
                float range = flight.Landing(-2, 1f / 60).Range;
                float racePace = TamagochiTraversalProfile.RaceFlightPace(pet);
                Require(range >= previousRange - .0001f && racePace >= previousRacePace, $"Fly progression at {points}");
                Require(TamagochiTraversalProfile.CanConsiderCrossingFlight(pet) == (points >= 329), $"Crossing gate at {points}");
                Require(TamagochiTraversalProfile.CanGlideFromGardenEdge(pet) == (points >= 395), $"Garden gate at {points}");
                Require(TamagochiTraversalProfile.CompletesRaceFlight(pet) == (points >= 1483), $"Race gate at {points}");
                if (points == 1483) capped = flight;
                if (points > 1483) Require(capped == flight, "Free-flight coefficients plateau at Ability 450");
                previousRange = range;
                previousRacePace = racePace;
            }

            foreach (float dt in new[] { 1f / 30, 1f / 60, 1f / 120 })
                foreach (float height in new[] { -1.5f, -.35f, 0, .08f })
                    foreach (int points in new[] { 0, 99, 100, 101, 600, 1483, 3266 })
                        await Measure(dt, height, points);
            await Measure(1f / 60, 0, 600, wall: true);
            await Measure(1f / 60, -2, 600, water: true);
            GD.Print("FLIGHT_PHYSICS_OK: all Points, 84 clear trajectories, wall and water");
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
    }

    private async Task Measure(float dt, float height, int points, bool wall = false, bool water = false)
    {
        var fixture = new Node3D();
        AddChild(fixture);
        AddBox(fixture, new(-1.92f, 2.5f, 0), new(4, 1, 3));
        AddBox(fixture, new(9.11f, 2.5f + height, 0), new(17.78f, 1, 3));
        if (wall) AddBox(fixture, new(.45f, 4, 0), new(.16f, 3, 3));
        var body = new CharacterBody3D { Position = new(0, 3.01f, 0), CollisionLayer = 0, CollisionMask = 1 };
        body.AddChild(new CollisionShape3D { Position = Vector3.Up * .18f, Shape = new SphereShape3D { Radius = .17f } });
        fixture.AddChild(body);
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var pet = new PetState { Fly = points };
        var flight = TamagochiTraversalProfile.Flight(pet);
        bool InWater(Vector3 at) => water && at.X > .22f && at.Y <= 2.08f;
        bool predicted = TamagochiMotion.TryFlightLanding(body, flight, Vector3.Right, dt, out var landing, InWater);
        string scenario = $"{points} Points, rise {height}, dt {dt}";
        Require(predicted == (!wall && !water), "Sweep prediction: " + scenario);
        var start = body.Position;
        var motion = new TamagochiMotion { GardenPond = false };
        Require(motion.LaunchWaterJump(body, Vector3.Right, pet, true) && motion.Flying, "Supported launch");
        float elapsed = 0;
        while (motion.Airborne && elapsed < 5)
        {
            motion.Step(body, Vector3.Right * 12, pet, false, InWater(body.Position), dt, false, out _,
                expeditionSurface: water ? 2 : null);
            elapsed += dt;
        }
        Require(!motion.Airborne && !motion.Flying, "Landing clears both movement states: " + scenario);
        if (predicted)
        {
            Require(body.Position.DistanceTo(landing) < .014f, $"Landing agrees with body sweep: {scenario} actual {body.Position}, expected {landing}");
            var estimate = flight.Landing(landing.Y - start.Y, dt);
            Require(Math.Abs(estimate.Range - landing.X) <= flight.GlidePace * dt + .015f &&
                Math.Abs(estimate.Seconds - elapsed) <= dt + .001f, "Discrete duration and range: " + scenario);
            for (int i = 0; i < 45; i++) motion.Step(body, Vector3.Right * 2, pet, false, false, dt, false, out _);
            Require(body.Position.X > landing.X + .04f, "Ordinary ground movement resumes");
        }
        else if (wall) Require(body.Position.X < .38f, "Blocked flight stays behind the wall");
        else
        {
            Require(InWater(body.Position), "Failed flight reaches water");
            float at = body.Position.X;
            for (int i = 0; i < 30; i++) motion.Step(body, Vector3.Right * 2,pet, false, true, dt, false, out _, expeditionSurface: 2);
            Require(body.Position.X > at, "Water recovery uses swimming or paddling");
        }
        fixture.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
    }

    private static void AddBox(Node3D parent, Vector3 at, Vector3 size)
    {
        var body = new StaticBody3D { Position = at };
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        parent.AddChild(body);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
