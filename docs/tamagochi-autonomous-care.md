# Autonomous Tamagochi care

Adult and young Tamagochi can choose to spend time together when the garden autonomy selects a social action. The nursery behavior is available to the same free-roaming participants in Mori Garden, Marble Isle and Tamagochi Village. The location supplies the floor, navigation, fruit and rain cover.

## Decision and ownership

The garden social selector offers care to available pairs. The existing `ParentIds` raises an adult's inclination to help and the child's trust in the invitation. A child can initiate with a known adult. Kindness, sociability-related needs, solitude, irritability, mood and directional relationship scores contribute to the decision. Alignment is absent from admission. The adult and child each have an opportunity to decline before any shared slot is taken.

A successful offer opens one `TamagochiSharedGarden` pair. Existing action slots and reservations arbitrate competing adults and cancel the pair on pickup, incompatible actions, model replacement or zone exit. Cooldowns are tracked per participant in garden simulation time. Each completed pair writes one event through `TamagochiSocial`, which persists ordinary relationship scores. Care has no separate stat rewards or special marks.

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

