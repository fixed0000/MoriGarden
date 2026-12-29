# Tamagochi deliberation and decision continuity · U.3.2

## Ownership and timing

The U.3.1 decision engine supplies a deterministic deliberation profile. Existing executors still own action selection, reservations, route execution, interruption and completion. A calculation is made once at the decision boundary. The active Tamagochi holds its immutable profile and a runtime snapshot of the countdown. Reading editor diagnostics makes no further assessment and draws no random values. Editor snapshots preserve the active profile when a PetState is replaced. The save schema is unchanged.

Timing uses novelty, familiarity, signed experience, perceived risk, difficulty, and the count of competing options. A change in circumstances can also add time. Initiative reduces hesitation by up to 0.9 s. Energetic and Skillful reduce hesitation. Curious increases time spent considering new options. Carefree makes perceived risk less time-consuming, and the positive (cautious) end of Naive increases its effect. Low current Energy adds up to 0.65 s. Eligible familiar, low-risk, uncomplicated actions with no conflicting option bypass deliberation. Other profiles are bounded to 0.35–7 s. Familiarity can shorten a decision even if negative experience separately makes it more demanding.

Intelligence has no input to timing. It remains part of assessment quality in U.3.1 and in the existing specialized decision rules. A different subjective estimate can produce a different decision or timing input. Duration is compared at the same subjective inputs.

## Connected executors

- Garden food and toys use the same profile as other decisions. Familiar fruits, learned toy types, routine wandering and sleep can begin directly. The food reward, instrument performance and handling poses continue to use their existing executors.
- The opening ball decision occurs once. Its countdown can overlap the existing opening observation of the moving ball. A recipient can deliberate during an invitation while the invitation's existing presentation still runs. The answer is sampled by the existing reception code before the reservation. Holding, chasing, tossing, kicking and catching keep their existing movement and grip code.
- Companion plans, discovery and crossings retain the action selected by their respective planners throughout the thought. On reaching a crossing, the existing scoring pass supplies its risk and actual option count once. Discovery notice, travel, examination and reactions remain separate. Impending critical needs or a lost target can end deliberation through the owning executor.
- Puzzle elements and wild animals supply situation-specific context to the same discovery profile. The old Intelligence-dependent second delay is replaced by an examination phase of four seconds for ordinary mechanisms and animals. The pressure plate keeps its twenty-second physical phase. Intelligence still contributes to the existing mechanism action chance.
- The watering can considers its outing once, between pickup and the route to the pond. Dipping, carrying and pouring keep their own timing. There is no second decision after dipping.
- Gift handoff, animal petting, shell dressing and the physical phases of an introduction remain separate from deliberation. Unfamiliar Tamagochi assess each other during the recognition phase. The shell's physical dressing phase still takes 1.25 seconds. Joining an ensemble uses the shared profile before approaching an instrument.

The question mark denotes active deliberation. Held props and the ball retain their protected presentation and can use the orb alone. Completing deliberation clears the question mark. Discovery and social realization can still use the exclamation mark at their existing event boundaries. There is no mandatory idea animation after an ordinary thought.

Tamagochi Editor displays the live state under **Experience → Decisions**. The snapshot exposes the action, reason, planned and remaining time, Initiative and personality adjustments, novelty, familiarity, perceived risk and any cancellation or direct-action reason.

## Verification

U.3.1 was confirmed present on the published main before changes. Its 318 focused checks passed before and after. The 12,000-decision garden fixture retained the published digest `93A0FB8863B7859F20CCC3F711F477770BA3883C0718138895B03986E190072A`. The 61 targeted assertions cover timing, influence, direct transition, cancellation, diagnostics, saves, 20/60/144 Hz integration, discovery and the greenhouse. The greenhouse regression compares equal timing at fixed context and separately measures the positive effect of Intelligence on reasoning. The discovery test continues to require different timing for cautious and proactive profiles.

The activity rebind fixture now observes the whole performance window, including interactions that finish earlier under the new timing model. The smoke fixture follows the actual deliberation duration and requires the selected toy to begin once the question mark clears.

The Godot smoke checks reached the stadium, reciprocal introductions, item interactions, coastal water, expedition teams, discovery and the round-trip expedition checks without a reported failure. Separate activity, wildlife, greenhouse, shell equipment, shared walk, social reaction and editor integration scenes passed. The water checks reported zero garden failures. The expedition water scenarios passed the swim, refusal, retreat, accidental entry and flight checks. A garden simulation ran for 600 simulated seconds with IntelligenceAbility/Initiative combinations 0/950, 950/0 and 495/495 across three distinct personalities. The participants made 16, 24 and 17 autonomous selections and retained their innate personality data. The ensemble fixture completed 180 simulated seconds. The Python editor suite passed all 107 tests.

The FIX.4 shared-ball clipping assertion still fails on both versions. The matched scene had 23 airborne overlap samples in each run, the same 0.0147 m peak sync gap, 18 tosses shared equally and zero repeated initiator thoughts. The existing garden navigation editor-rebind and strict autonomy assertions and the 300-second casual greeting assertion also remain open. Their failures reproduced on the earlier baseline. No assertion was removed for these issues.

Live Tamagochi Editor connection and the display of direct and resolved thoughts were verified on a separate copy of the user garden. The original primary save and backup retained their SHA-256 hashes.
