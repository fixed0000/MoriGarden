# Tamagochi decision engine · U.3.1

## Architecture

The garden coordinator builds one `TamagochiOption` per activity category for Mori and other residents. The option describes the action, optional target, availability and its reason, expected duration, and optional difficulty, effort, risk, novelty, need satisfaction, social value, outcome and success estimate. Garden executors still choose their concrete targets. The core has no location, scene, navigation, reservation or presentation dependencies.

The caller owns objective availability. An unavailable action has zero score even with a favorable assessment. A routine action needs no probability estimate. An attemptable action satisfies the mandatory execution conditions but can fail. Future adapters can supply estimates from U.2 physics, route and geometry checks, state and resources. An assessment cannot change feasibility or grant permission to execute.

`TamagochiOptionScore` records the factors, optional subjective assessment, score before the repeat penalty and final score. `TamagochiDecision` records the selection and its reason. The existing coordinator owns interruption, reservations and decision lifetime. It retains urgent need priority, the daily rhythm, habit adjustments, repetition controls, and weighted selection within the existing close-score window. Its interrupt checks continue to use the pre-habit physiological score.

## Factors and randomness

The core accepts separate baseline, need, personality, habit, preference, experience, rhythm and initiative terms. The garden adapter supplies its established routine terms. Existing preferences and memory continue to act in specialized target scorers. Future adapters can supply their incremental contributions once, with physical skill expressed through feasibility, difficulty or effort. Swim and Fly do not supply an attraction bonus. A preference, a habit, and positive or negative recollection can represent different evidence. Any contribution already included by an existing scorer must be omitted from the corresponding additional term.

For an uncertain attempt, IntelligenceAbility divided by 990 sets an error bound from 0.35 at minimum to 0.02 at maximum. A seeded assessment stream perturbs each supplied estimate independently and clamps it to the normalized range. Better Intelligence improves expected accuracy while allowing mistakes. Naive and Carefree adjust perceived risk and Skillful adjusts confidence. These adjustments leave execution physics and decision time unchanged. Assess once for a decision. Fickle's bounded variation and the ordinary weighted draw remain separate steps on the existing coordinator stream. Routine decisions consume the same random draws as before.

All personality inputs use the existing signed scale from −100 to +100 and are normalized by 100.

| Trait | Meaning of the positive end and current use |
| --- | --- |
| Curious | More exploratory. Raises Leisure and Wander. |
| Kindness | Kinder. Retains its existing social use outside category scoring. |
| Energetic | More active. Raises Play, Leisure and Wander. |
| Naive | Less naive and more cautious in the existing crossing convention. Raises perceived risk for uncertain attempts. |
| Solitude | Stronger preference for being alone. Reduces Socialize. |
| Vitality | More vigorous. Adds a small preference for Play and Leisure. |
| BigEater | Stronger appetite. Raises Eat within the existing urgency rules. |
| Regain | Stronger recovery tendency on the named scale. No category or assessment weight here. |
| Skillful | Greater subjective confidence. Has no effect on physical capability. |
| Charm | More charming on the named scale. No category or assessment weight here. |
| Chatty | More inclined to communicate. Raises Socialize and keeps its existing vocal use. |
| Carefree | More relaxed about risk. Raises Play and Leisure and lowers perceived risk for uncertain attempts. |
| Fickle | More variable choices. Positive values widen the existing bounded score variation. |

ExpeditionDecisions retains its needs and personality preferences. DiscoveryDecisions retains novelty, affinity, memory ObjectBias and confidence. Expedition water code retains its feasibility gates and risk estimates. TamagochiPerchChoice and TamagochiSwimOuting retain their specialized probability, trait and traversal rules. This stage provides the shared assessment interface for these consumers while their current algorithms stay in place.

## Diagnostics

Tamagochi Editor shows the last evaluated decision under **Experience → Decisions**. The snapshot contains availability and its reason, the original and final scores, individual factor terms, repeat penalty, actual Fickle adjustment and the choice reason. Assessed risk and success appear only when an option has an assessment. Routine garden options currently have none. The snapshot is frozen at selection and can outlast subsequent interruption scans. Reading it uses no randomness and adds no fields to saves.

## Verification

The deterministic garden fixture compared 12,000 decisions before production edits and after the refactor. Every selection, availability flag, score and variation matched. Both runs produced SHA-256 `93A0FB8863B7859F20CCC3F711F477770BA3883C0718138895B03986E190072A`. Counts were 2,903 Eat, 3,169 Sleep, 3,323 Play, 1,804 Socialize, 583 Leisure, 183 Wander and 35 with no selection.

The build and 318 focused assertions passed. Across 2,048 fixed seeds the combined mean absolute estimation error was 0.5271, 0.2786 and 0.0301 at IntelligenceAbility 0, 495 and 990. Checks also covered critical needs, unavailable options, stable snapshots and random sequences, editing personality, factor separation, and the effect of positive and negative experience.

Godot 4.5.1 scenes passed the garden activity, personality, social reaction, companion walk, editor and personality editor checks on isolated data. The unchanged FIX.4 baseline reproduced the combined ball-clipping assertion, the navigation editor rebind and strict autonomy assertions, and the 300-second casual greeting assertion. The casual greeting test also reproduced an input-size error with five actors. Using an isolated four-actor fixture eliminated the input-size error in both versions. These failures remain open.

All 107 Python editor tests passed. The editor connected to the running game on an isolated copy with five Tamagochi and rendered actual six-option decision snapshots. The original primary save and its backup retained their SHA-256 hashes.
