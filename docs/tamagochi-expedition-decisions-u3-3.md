# Expedition, discovery and crossing decisions · U.3.3

## Shared model

Companion intent, discovery response and crossing method now produce `TamagochiOption` rows evaluated by the U.3.1 core. Existing executors still own reservations, commands, movement and consequences. `TamagochiDecisionSnapshot` retains the evaluated options, selection, reason and U.3.2 deliberation profile. The editor reads the snapshot by stable Tamagochi ID in **Experience → Decisions**. The snapshot survives editor rebind in memory and is absent from saves.

Expedition intent and discovery response use weighted selection. A single scale factor per group preserves the relative weights and keeps scores below saturation. Expedition factors use 1/10 and discovery factors use 1/6. Crossings rank eligible options by score. The crossing adapter adds the same offset of 1 to every eligible baseline and divides all score terms by 4 to preserve score differences. The garden coordinator retains its selection policy.

Companion intent separates personality, Initiative, need and bond terms. It knows about observation, exploration, rest, sleep, social activity and following. A concrete investigation enters via discovery, with its own target and reachable approach. Partner and place memories continue to select targets inside the existing activity. Critical fatigue prioritizes actual supported rest or sleep. Critical physiological needs exclude optional exploration and social choices. There is no expedition food action. Wait constrains the anchor, while Follow and Call remain contextual commands. After a companion accepts Follow or Call, autonomous discovery and peer invitations defer for the existing instruction window. A player-requested study still goes through its own eligibility checks.

Discovery detection retains the existing radius, visibility, cooldown and distance ranking. Novelty and object-specific memory help rank the object. Once it is selected, Ignore, Observe and Approach compete independently. Approach must have a reachable reservation candidate, and final admission still reserves a valid position. The pre-execution check can cancel a blocked route without another draw. When the object has already been ranked with its memory bias, that bias is omitted from the response score. For an already specified target, its bias can contribute directly to the response. A category affinity supplies a preference term when no object-specific bias is available. Familiarity is based on visits, revision or species recognition. The existing mechanism and animal implementations provide estimates for this choice and retain their separate post-inspection actions.

## Water evaluation

Wade, Swim, Jump, Fly, Detour, Call, Wait, FollowPeer and Refuse are retained. Objective rows describe the grounds for availability, expected effort and duration, objective success estimate and physical danger. Swimmability, bank safety, existing pace and energy gates, and the existing jump and flight landing probes determine eligibility. The physical profile is shared with execution. Launch or passage rechecks the selected method, including the dry bypass or water corridor when applicable. Failure at this boundary cancels the committed selection. Existing retreat and water recovery handle failed attempts after entry.

The water adapter uses `Assess` once per eligible uncertain option with the pet's assessment stream. Intelligence changes estimate accuracy. Naive and Carefree enter through perceived risk, and Skillful enters through confidence. The danger rating multiplies perceived risk in the score. Effort, needs and Initiative have separate contributions. Physical Swim, Run and Fly are absent from the preference term. Success and effort can still differ with physical ability. Fickle uses a separate stream for crossing variation. The prior independent `guess` and general additive noise are gone. The selected estimate supplies deliberation difficulty and risk without changing the U.3.2 timing formula.

## Distribution comparison

The deterministic fixture made 12,000 draws per profile for each decision family before and after migration. Expedition order is Observe, Explore, Rest, Sleep, Social, Follow. Discovery order is Ignore, Observe, Approach.

| Profile | Expedition before | Expedition after | Discovery before | Discovery after |
| --- | --- | --- | --- | --- |
| Curious and active | 1152 / 4059 / 863 / 0 / 3280 / 2646 | 1151 / 4051 / 855 / 0 / 3302 / 2641 | 1574 / 2353 / 8073 | 1645 / 2456 / 7899 |
| Cautious and less social | 3715 / 1378 / 1824 / 0 / 1061 / 4022 | 3706 / 1372 / 1817 / 0 / 1097 / 4008 | 4069 / 7438 / 493 | 4074 / 7457 / 469 |
| Tired | 1709 / 2226 / 2644 / 1477 / 2004 / 1940 | 1707 / 2221 / 2638 / 1474 / 2022 / 1938 | 5671 / 5233 / 1096 | 5703 / 5248 / 1049 |

These profiles show the small intentional adjustment from current social need and the subjective correction on discovery approach. The Tired fixture uses Energy 30, outside the critical threshold on a fresh state. Critical need, commands, blocked approaches and crossing choices are exercised separately.

The garden fixture matched the reference digest across all 12,000 choices, `93A0FB8863B7859F20CCC3F711F477770BA3883C0718138895B03986E190072A`.

## Scene verification

The Godot 4.5.1 C# build passed. The U.3.1 focused run passed 318 assertions, U.3.2 passed 61, the expedition target passed 55, the full C# suite passed 1,215 and the editor suite passed 107 Python tests. The expedition checks include zero and boundary random draws, unreachable discovery positions, critical needs with and without support, and committed assessment reuse.

Godot verified swimming capability boundaries, a real pond crossing, refusal while called into unsafe water, retreat after exhaustion, accidental water entry and return, following a live swimmer to the other bank, and a predicted flight landing. The crossing editor fixture published the real nine-option snapshot during deliberation. The Python renderer displayed unavailable options and actual perceived values. The Greenhouse, wildlife and shared-walk checks passed.

Smoke checks covered expeditions, reciprocal interactions, discovery and world travel. The carry scenario passed with zero failures, including pickup while following and transfer to the Greenhouse. Three profiles ran for 600 simulated seconds across Wait and Follow. Their saved decision counts included 12, 8 and 10 exploration selections, and the profiles retained their original innate traits.

The pre-existing ball assertion reproduces its 23 airborne overlap samples, 0.0147 m synchronization gap and zero repeated thoughts. The pre-existing garden navigation editor rebind and strict autonomy assertions and the 300-second autonomous greeting assertion still reproduce. No assertions for those issues were disabled. Wade and Detour retain their route gates and still lack individual end-to-end completion fixtures. The bridge check verifies a physical jump independently of the crossing policy.

Separate shortcuts launch the game and editor against the same isolated copy. Connection and the original save and backup SHA-256 hashes were verified.
