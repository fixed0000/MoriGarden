# Autonomous Tamagochi care

Adult and young Tamagochi can choose to spend time together when the garden autonomy selects a social action. The nursery behavior is available to the same free-roaming participants in Mori Garden, Marble Isle and Tamagochi Village. The location supplies the floor, navigation, fruit and rain cover.

## Decision and ownership

The garden social selector offers care to available pairs. The existing `ParentIds` raises an adult's inclination to help and the child's trust in the invitation. A child can initiate with a known adult. Kindness, sociability-related needs, solitude, irritability, mood and directional relationship scores contribute to the decision. Alignment is absent from admission. The adult's initiative contributes to the choice weight when the adult proposes. A child-initiated request gets an independent answer from the adult. The child's consent is checked in both cases before any shared slot is taken.

A successful offer opens one `TamagochiSharedGarden` pair. Existing action slots and reservations arbitrate competing adults and cancel the pair on pickup, incompatible actions, model replacement or zone exit. Cooldowns are tracked per participant in garden simulation time. Each completed pair writes one event through `TamagochiSocial`, which persists ordinary relationship scores. Care has no separate stat rewards or special marks.

Care opens a social opportunity if the regular list is empty. It does not add weight to an already-available Socialize decision. Care-specific accompaniment is for family and adults whom the child already trusts. Any pair may still qualify for an ordinary walk under the regular rules. This was checked against the same 90-second roster and movement traces on the starting revision `506c689`.

## Interactions

| Interaction | Runtime path |
| --- | --- |
| Comfort | Shared ground approach, low lean and token-authorized reach to the child's head. The shared voice system supplies a soft coo. The child's active fear or sadness attenuates gradually. Voice remains available if the paw cannot reach safely. |
| Accompaniment | The existing companion walk provides formation, lag detection and route recovery. In a care invitation the adult's pace is capped at the child's walking pace. |
| Shared rest | The existing shared rest executor owns admission, safe resting positions, the rest cycle and rising. |
| Rain shelter | Both partners get reachable dry slots through the existing rain-cover geometry and garden navigation. Selection uses each partner's weather preference. |
| Food | The adult reserves an available fruit from the ground, reaches and carries the same item, then puts it on the ground within the child's reach. The child's ordinary meal consumes it. No fruit is spawned when the request begins. |
| Play | Eligible pairs use the existing Tag executor, its pace, age-dependent locomotion and its field and resource rules. |

`TamagochiItemHandoff` is a two-paw transfer helper for items implementing `ITamagochiTransferable`. It requires physical contacts, uses a grip lease and can put the same item down or release it through item physics. The care executor holds the fruit reservation until the meal or interruption ends. This feature leaves the existing person-to-staff carry handoff and the gift system outside the transfer.

## Acceptance

The graphical `--care-check` uses live garden and village bodies. It exercises acceptance and refusal, two concurrent independent pairs, a contested child, a finite cooldown, physical paw reach, fear reduction, persistence of trust, delivery and consumption of an existing fruit, pickup, shared rest and scene exit, tag, shelter and village lineage. The autonomous check uses the same production decision path for 600 game seconds per seed.

| Check | Result |
| --- | --- |
| 3D C# build | No errors |
| C# suite | 3,463 assertions passed |
| `--care-check` | 24 scene assertions passed. The closest recorded paw-to-target gap was 0.023 m, with no extension past the natural arm length. |
| `--companion-walk-check` | 25 assertions passed. The normal autonomy slice completed one walk in both builds, and the checked open and obstacle detour traces matched. |
| `--shared-rest-shells-check` | Passed |
| `--tag-game-check` | 12 assertions passed, including an autonomous invitation and successful session. |

| Seed | Started | Completed | Juvenile initiatives |
| --- | ---: | ---: | ---: |
| 1450 | 2 | 2 | 2 |
| 172 | 0 | 0 | 0 |
| 31 | 1 | 1 | 0 |

On seed 31 one child starts with modest fear. In all three runs the decision about whether and when to offer care remained with the ordinary social selector. Seed 172 offered other activities throughout the window. All runs checked that session shutdown released the occupied slots. Original player save and backup retained SHA-256 `BA64ABA91296B723DAF8423D6CC57625AABE0D20E9C0538BEEE07A3C12B6795A`; checks used isolated profiles.

### In-game captures

| Moment | Capture |
| --- | --- |
| Comfort | [Gentle touch](images/tamagochi-care/comfort.jpg) |
| Bringing a fruit | [The child's meal](images/tamagochi-care/shared-fruit.jpg) |
| Accompaniment | [Walking together](images/tamagochi-care/accompaniment.jpg) |
| Shared rest | [Resting together](images/tamagochi-care/shared-rest.jpg) |
| Play | [Tag](images/tamagochi-care/tag.jpg) |
| Rain | [Arriving under cover](images/tamagochi-care/under-cover.jpg) |

