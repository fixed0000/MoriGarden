# Garden activity decisions · U.3.4

## Decision hierarchy

The coordinator still owns activity categories and their permissions. Leisure subtype, destination, item target, ball method, and summit exit are separate decisions at their existing executor boundaries. Mori and residents retain their own update loops. Perch and swim probes still run at their original points. Approach, presentation, physical actions, and rewards still belong to their original executors.

| Choice | Rule |
| --- | --- |
| Calm leisure versus walking | An absolute 32% calm share when both subtypes are viable. A sole viable subtype takes the full selection. |
| Leisure destination and observation target | Relative weights among viable destinations. Garden and Coastal Cove memories remain spatial and area-specific. Watching local wildlife retains its existing Curious preference. |
| Perch start, voluntary swim, summit flight | Separate absolute chances with their individual caps and needs gates. |
| Perch destination | Relative weights among free, reachable approaches. Height affects climb time and approach cost. |
| Toy | Keep the 45% window relative to the best score. Square the scores and divide instrument weights by the number of eligible instruments. |
| Fruit | Highest attraction wins. For uncategorized interactions, an eligible fruit can beat the already drawn toy on the common attraction scale. |
| Ball method | Absolute toss probability on the existing dedicated variant stream when both fit. An exclusive available variant needs no draw. |
| Social subtype | Weighted order without replacement, followed by the existing bounded attempts to find a consenting partner. The prior introduction, ball and music attempts retain their order. |

Relative weights use a common positive scale within each decision. Toys and fruit share 1/512, social uses 1/4, and leisure places use 1/2. The squared toy transform and instrument divisor operate after normalization. Hunger and boredom remain inputs when food and play compete in an uncategorized interaction. Once a category is already selected, its common need multiplier is omitted from target ranking. Availability and portion or item ownership continue to govern execution.

## Intentional changes

- Perch starts use time saved on a reference climb for the physical advantage term. Target selection uses actual estimated climb time and approach cost. Fly no longer boosts perch attraction. It informs expected success on the separate summit-exit decision, which uses the common subjective assessment. The original launch and safety checks remain authoritative. A summit uses the exit decision committed at the start of the visit and checks needs again before execution.
- Voluntary swimming uses estimated time saved over eight metres at the shared free-swim pace. Leisure habits and attitude contribute separately. The dedicated swimming preference is neutral because the save has no such field. Existing Swim points still govern the execution route. The forced route and emergency return bypass the voluntary chance.
- Ground ball play requires a usable rolling space. A toss requires space and the existing grip geometry. If both fail, the existing owner releases the ball and grip before creating a session. A running session retains its one choice. A scripted test can still request its explicit variant.

The shell and block continuation checks share probability semantics. Wander pauses and observation duration remain presentation or pacing. Object bias remains a memory calculation. The change adds neither a new thought phase nor a new executor. Familiarity, learned preferences, novelty, negative place experience and recent-use penalties stay with the decisions where they were already meaningful.

The editor's **Experience → Decisions** selector shows the category or the last committed snapshot for each stage. Absolute chances and relative weights are displayed separately, including the actual squared toy draw weights. The snapshots are bounded by the fixed stage list and carried across editor rebind. They are runtime data.

## Fixed sample comparison

The 12,000 garden coordinator choices matched digest `93A0FB8863B7859F20CCC3F711F477770BA3883C0718138895B03986E190072A`.

The following counts were identical before and after across 20,000 draws per profile. Social columns represent greeting, walk and rest as the first candidate.

| Profile | Calm leisure | Social first | Toss when both fit | Voluntary observation roll |
| --- | ---: | --- | ---: | ---: |
| Curious and active | 6,341 | 5,424 / 10,856 / 3,720 | 9,150 | 5,253 |
| Calm and chatty | 6,341 | 8,077 / 3,199 / 8,724 | 11,665 | 2,911 |
| Calm and solitary | 6,341 | 5,432 / 3,908 / 10,660 | 11,681 | 2,911 |

## Verification

The Godot build passed. The dedicated garden suite passed 63 assertions. U.3.1 passed 318, U.3.2 passed 61, U.3.3 passed 55, the full C# suite passed 1,215 and the Python editor suite passed 107. Tests covered empty and zero-weight lists, absolute chance boundaries, both ball variants and both blocked, reproducible variant draws, social fallback order, and runtime-only snapshot rebind.

Garden activity, mountain pillars, pond and water behavior, observation, shell equipment, building blocks, social reactions, shared walks, editor and expedition scenes passed. The ball scene verified that both blocked variants release the item before session start, without reward. Its later shared-airborne clipping assertion still reproduces 23 overlap samples and the same 0.0147 m synchronization gap. `RepeatedThinking` stayed at zero. The navigation editor-rebind and strict autonomy assertions and the 300-second autonomous greeting assertion remain open as previously recorded.

### Long garden runs

The same fixture ran the ordinary game physics loop for 1,800 in-game seconds per seed on the published baseline and on the migrated version. Each run included Mori and two resident personalities. Both versions saved and reloaded the same innate traits. The earlier fixture omitted updates for some of the social executors, so those partial-loop results are excluded.

| Seed and version | Selections | Completions | Completions / selections | Failed attempts | Interruptions | Ball sessions |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| 1450 baseline | 153 | 136 | 88.9% | 1 | 8 | 3 solo |
| 1450 migrated | 164 | 144 | 87.8% | 0 | 14 | 3 solo |
| 6511 baseline | 156 | 144 | 92.3% | 0 | 6 | 3 solo |
| 6511 migrated | 286 | 258 | 90.2% | 6 | 12 | 1 solo, 1 shared |

Completion counts are executor events. The ratio is a comparison metric for the run, because a selection and its completion can straddle the run boundary. All six categories appeared, and each ball session in these runs completed. Ball refusals, failed ball approaches and repeated ball thoughts were zero. Separate scripted social scenarios verified refusal behavior. Casual greetings did not complete in either version in these seeds.

Summed actor-seconds for seed 1450 went from 3,866 to 3,930 in Leisure, 557 to 475 in Play and 126 to 141 in Socialize. Seed 6511 changed from 3,769 to 3,121 in Leisure, 570 to 427 in Play and 115 to 250 in Socialize. Wander changed from 145 to 821 actor-seconds on seed 6511. These are trajectory-level counts from the coupled live simulation. The fixed choice comparisons above isolate individual selectors.

The current game and editor were launched through the existing separate recovery shortcuts. A live editor heartbeat and six garden decision snapshots were read on an isolated garden. The game and editor windows were closed after verification. The original save and backup were verified by SHA-256 after shutdown.
