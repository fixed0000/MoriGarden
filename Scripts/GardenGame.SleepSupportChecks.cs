using System;
using Godot;

namespace Mori;

public partial class GardenGame
{
    private bool checkingSleepSupport;

    private async void CheckSleepSupport()
    {
        if (checkingSleepSupport) return;
        checkingSleepSupport = true;
        try
        {
            SetPhysicsProcess(false);
            const float dt = 1f / 60;
            var bed = TamagochiRest.Bed + new Vector3(-.39f, .43f, .33f);
            pet.IsEgg = false;
            pet.Energy = 55;
            pet.Fullness = 95;
            friendArt.QueueFree(); friendArt = BuildLifeArt();
            player.Position = new(20, 0, 20);
            friend.Visible = true;
            var resident = new GardenEgg {
                Position = new(22, 0, 19), BedSpaces = bedSpaces,
                Data = new GardenEggState { Id = "sleep-guest", Hatched = true, Tamagochi = new PetState { Energy = 55, Fullness = 95 } }
            };
            world.AddChild(resident);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);

            void Exercise(CharacterBody3D body, TamagochiRest rest, Func<bool> asleep, Func<bool> airborne,
                Action start, Action step, Action pickup)
            {
                body.Position = bed;
                start();
                step();
                Require(asleep() && rest.HasBedReservation, "sleep and reservation persist on the mattress");
                body.MoveAndCollide(Vector3.Right * .12f);
                step();
                Require(asleep(), "small movement on the mattress preserves sleep");
                body.MoveAndCollide(Vector3.Back * 1.5f);
                float leavingHeight = body.Position.Y;
                step();
                Require(!asleep() && airborne() && !rest.HasBedReservation, "loss of support wakes, releases and falls");
                for (int frame = 0; frame < 90 && airborne(); frame++)
                {
                    step();
                    if (body.Position.Y > leavingHeight + .005f) throw new InvalidOperationException("jumped after leaving bed");
                }
                Require(!airborne() && Mathf.Abs(body.Position.Y) < .045f, "lands on the floor");
                var landing = body.Position;
                for (int frame = 0; frame < 180 && body.Position.DistanceTo(landing) < .08f; frame++) step();
                Require(body.Position.DistanceTo(landing) >= .08f, "returns to normal movement");
                body.Position = new(12, 0, 9);
                start();
                rest.Cancel();
                Require(rest.RequestGround(body), "dry ground supports a nap");
                // U.6: sleep belongs to the rest executor, so the ground rest settles (Preparing)
                // through the shared contract before it is Sleeping; then sleep must persist.
                for (int frame = 0; frame < 360 && !asleep(); frame++) step();
                step();
                Require(asleep() && !airborne(), "ground sleep persists");
                pickup();
                Require(!asleep() && !rest.HasBedReservation, "pickup wakes and clears the reservation");
            }

            Exercise(friend, moriRest, () => sleeping, () => tamagochiMotion.Airborne,
                () => { MainActivity.CancelAction("Sleep fixture setup");tamagochiMotion.Reset();moriRest.Request(friend.Position);sleeping=true;napRemaining=35; },
                () => MoveFriend(dt), () => { StandBesideForPickup(friend, friend.Position); Interact(); });
            resident.CheckSleepSupportFixture((rest, start, airborne) =>
                Exercise(resident, rest, () => resident.Asleep, airborne, start,
                    () => resident.Advance(dt), () => resident.Hold(resident.Position + Vector3.Up, false, dt)));
            GD.Print("SLEEP_SUPPORT_OK: Mori and resident");
            GetTree().Quit();
        }
        catch (Exception error) { GD.PushError(error.ToString()); GetTree().Quit(1); }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        GD.Print("SLEEP_SUPPORT: " + message);
    }
}

public partial class GardenEgg
{
    internal void CheckSleepSupportFixture(Action<TamagochiRest, Action, Func<bool>> check)
    {
        check(rest, () => {
            ActivityAdapter.CancelAction("Sleep fixture setup");
            motion.Reset();
            rest.Request(Position);
            autonomy.FallAsleep(Data.Tamagochi);
        }, () => motion.Airborne);
    }
}
