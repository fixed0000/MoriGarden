# Tamagochi ball play and object interactions (FIX.4)

## Two ball-play variants

`TamagochiBallGame` remains the single owner of a beach-ball session. A session
plays one of two variants. The variant is chosen once, when the session
starts, and does not change until it ends.

- **Ground** (`BallVariant.Ground`): the existing kicking play. The Tamagochi
  walks to the ball, hits it along the ground and watches it roll. Shared
  ground play keeps its passes, invitations, consent and turn order.
- **Toss** (`BallVariant.Toss`): the restored vertical play. The Tamagochi walks
  to the ball and bends its head toward it. It takes the ball in both paws,
  lifts it to the carry hold and tosses it up. Then it watches, readies its
  paws and catches. A missed catch falls and bounces under ball physics,
  and the Tamagochi picks the ball up again. In shared toss play, the holder
  turns to face the partner and lobs the ball to the partner's raised paws.
  The turn passes to the catcher. A wide lob lands beside the catcher, who
  picks it up. Passes through the air are never required. A partner that
  cannot hold the ball, such as a crawler, is not invited to toss play.

### Choosing the variant

`TamagochiToyAutonomy.ChooseBallVariant(pet, groundRoom, tossRoom)` draws from a
separate random stream so the existing decision draws stay unchanged. The
probability of the toss variant is `TossLeaning(pet)`:

`clamp(0.5 + 0.0022*Skillful + 0.001*Curious - 0.0015*Energetic + 0.12 (Dexterous) - 0.15 (Clumsy), 0.2, 0.8)`

`TossRoom` rules out a ball in or next to the pond, a ceiling within 1.1 m,
uneven floor, and a body that cannot hold the ball at all (`GroundStand`
is NaN). If only one variant has room, that variant is used.

A young Tamagochi that crawls (Run below 50) crawls only while it moves. It
stands up to handle the ball and never moves with the ball in its paws.
Solo toss play has no carrying walk, so crawlers can play it. Shared toss
play can include a carrying walk toward the partner. It is therefore
offered only when both Tamagochi walk upright. A crawling leader keeps shared
ground play.

## Ball physics (`ToyCar.BallMotion`)

The ball has four states: `Free`, `Held`, `Rolling` and `Tossed`. Exactly one
integrator moves it at a time, and `MotionOwner` reports which:

| Owner | Who moves the ball |
| --- | --- |
| `player` | the player's hands (`Hold`) |
| `paws` | a Tamagochi's paws (`GrabBall`, `CarryBall`) |
| `ball` | the ball's own integration (`AdvanceBall`) |

The generic `ThrowMotion` is never used for the beach ball. A player toss
also goes through ball physics. Motion starts at the actual contact: the
kick (`PushBall`) or the paws releasing the ball (`ReleaseBall`).

- Gravity is 12 units/s², integrated in 0.02 s substeps with
  `MoveAndCollide`.
- A tossed ball that lands with an impact above 0.7 bounces. It keeps 0.52
  of its normal speed and 0.82 of its tangential speed. Below that impact,
  it slides and becomes a rolling ball.
- Walls return 0.35 of the speed.
- Ground drag is 1.35/s; there is no air drag.
- Tamagochi bodies have collision layer 0, so the physics engine does not stop
  the ball at a Tamagochi. During a toss session, each player of the session is
  a body cylinder for the ball: 0.10 × body depth plus the ball radius,
  up to 0.95 × body height. A free ball that moves into the cylinder is
  pushed out and turned back. A resting ball by the feet is not moved.
- A catch is tested along the path of every substep, so a fast lob cannot
  skip past the waiting paws.

### Grabbing only within reach

`CanGrabBall` and the catch window both require `PawsReach`. The two paw
contacts on the rear half of the ball's sides must lie within the arm's
natural range from each shoulder. That range runs from full fold
(`ArmFold` 0.22) to full give (`ArmGive` 0.22), with a 6 mm tolerance. The
paws are never stretched or scaled. A ball out of reach is approached
again; it is never pulled into the paws.

### Hold geometry

The geometry was found with `TamagochiArmReview --prop-search`
(`MORI_SEARCH=ball` and `MORI_SEARCH=ballpick`) against the real body, head
and foot surfaces of all five test forms. Values are in body units, in the
Tamagochi's frame:

| Point | Value |
| --- | --- |
| Carry hold | (0, 0.13, 0.22) |
| Raised (toss and catch) | (0, 0.17, 0.24) |
| Paw contacts | 0.25 below centre, back factor 2 |
| Ground pickup distance (`GroundStand`) | measured per Tamagochi, see below |

`GroundStand` is the closest distance at which a ball resting in front of
the feet clears the body with 12% margin and is still within reach of
both paws. It is measured once on the Tamagochi's own meshes and cached until
the body grows. The search showed that leaning the body forward puts the
chin into the ball. A pickup therefore keeps the body upright, and only the
head looks down. `TamagochiGrip.Look` keeps the gaze at or above chest height.

Lifting follows an L-shaped path, up first and then in. Lowering follows the
reverse path, out first and then down. A ball near the body therefore never
passes through it.

## Decision without repeated thinking

The session phases are grouped into separate activities: decision
(`Consider`), invitation (`Offer`, `Answer`, `Refuse`), preparation (`Fetch`,
`Pickup`, `Lift`), execution (`Hit`, `Hold`, `Throw`, `Catch`, `Lower`),
watching (`Toss`, `Airborne`) and ending.

- `Consider` runs once per session. The old loop that went from `Solo` back
  to `Consider`, along with its recurring "?", is gone.
- A partner scan (`PauseScan`) runs only at a natural pause: entering
  `Solo`, or entering `Hold` in toss play. It runs at most every 4 s and
  at most once per session. Invitation rate limits and consent are
  unchanged.
- `ConsiderEntries` and `RepeatedThinking` are counted. Checks require
  `RepeatedThinking == 0`.

Rewards are credited once per contact: one kick or one release.
Bounces, grabs and catches do not add Fun.

## Shared grip (`TamagochiGrip`)

`TamagochiGrip` keeps one owner for each Tamagochi's arms (`Claim`, `Release`,
`Owned`, `OwnedBy`). It also names the shared pickup phases: approach
(caller), `Prepare`, `Reach`, contact and grab, `Lift`, `Hold`, `Lower` and
release, and `Return`. Releasing returns the body upright and blends the
ordinary pose back in (`PauseAfterAction`). Shared helpers:

| Helper | Use |
| --- | --- |
| `TwoPaws`, `OnePaw` | reach with the model's own arms |
| `Reachable`, `Shortfall` | natural reach test |
| `Bend`, `Look` | body lean and gaze |

### Other items (audit)

| Item | Before | Change |
| --- | --- | --- |
| Instruments (guitar, flute, synthesizer, drums), shell carry, karate and racing grips | `InstrumentHands`: Grip pose plus `ReachPaw` on both paws | Now calls `TamagochiGrip.TwoPaws`, the same reach code as the ball. It skips the arms while a grip session owns them. The poses themselves are unchanged. |
| Rattle | `OnePawGrip`: one-paw `ReachPaw` | Now calls `TamagochiGrip.OnePaw`, with the same ownership guard. The shake animation is unchanged. |
| Fruit eating | `EatPose`: dedicated chewing paddle rotation | Unchanged: it is a specialised animation that works correctly. |
| Watering can, receiving items | `ReceivePose`: a generic offering pose | Unchanged: there is no contact with an object to unify. |

These animations were not rewritten. They already used the same
non-stretching reach, so the merge removes the duplicated reach code
without changing how they look.

The following issues are larger and left for U.5:

- Instruments and the rattle go from the ground into the paws over a short
  interpolated lift (`PlaceHeld`). There are no separate approach,
  bend-prepare or reach phases.
- The watering can and offered fruit use `ReceivePose` without real paw
  contacts on the object.
- `EatPose` uses fixed paddle angles instead of contacts on the fruit.

## Interruptions

Each interruption gives the arms back (`TamagochiGrip.Release`) and clears the
catch wait. No ball is left floating; it falls under its own physics.

| Interruption | Handled by |
| --- | --- |
| Player takes the ball | `Hold` clears the paws and toss state |
| Player picks up the Tamagochi | `Cancel(actor)` |
| Critical need | `Finish(false)` |
| Ball deleted | `Cancel` |
| Zone change | `Cancel`; the props are rebuilt |
| Peer leaves | `ReleasePeer` drops the ball from the peer's paws, then play resumes |

## Checks

`GardenGame.BallTossChecks` (part of `--toy-autonomy-check`) covers the
following:

- Solo toss play by a dexterous Tamagochi and by a clumsy Tamagochi. The clumsy run
  covers misses, bounces and pickups again.
- Ball drift before the first grab.
- That `ThrowMotion` is never the motion owner.
- Paw-to-ball surface sync while held.
- Body and head penetration while reaching and holding, checked every
  6 frames against the real meshes.
- Each interruption above.
- Shared toss play with consent and alternating turns.
- Variant choice.

The existing ground checks are pinned to `BallVariant.Ground`. The long
simulation reports variant, toss and catch counts and requires
`RepeatedThinking == 0`. `TamagochiArmReview --arm-check` has a new act, "ball
held, raised for a toss and lowered", for all five forms.

### Results (FIX.4)

Short toy-autonomy run:

| Run | Tosses | Catches | Misses | Pickups | Paw sync | Body points inside |
| --- | --- | --- | --- | --- | --- | --- |
| Solo, dexterous | 11 | 10 | 1 | — | 0.000 | 0 |
| Solo, clumsy crawler | 3 | 0 | 3 | 3 | 0.000 | 0 |
| Shared | 17 (9 / 8 alternating) | 12 | 5 | 5 | 0.000 | 0 |

Every run had 0 repeated thinking and 0 alternation errors. The clumsy
crawler's misses produced 6 bounces.

Long garden runs (1800 s, real copied garden, all residents crawl):

| Seed | Sessions | Ground | Toss | Kicks | Tosses | Catches | Invitations / accepted | Repeated thinking |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 172 | 7 | 6 | 1 | 27 | 5 | 0 | 2 / 1 | 0 |
| 11 | 10 | 8 | 2 | 29 | 7 | 2 | 1 / 1 | 0 |
| 23 | 4 | 4 | 0 | 21 | 0 | 0 | 1 / 1 | 0 |
| 47 | 7 | 7 | 0 | 28 | 0 | 0 | 1 / 1 | 0 |

Seeds 23 and 47 ran before crawlers could play solo toss. Before that
change, crawlers could not toss at all.
