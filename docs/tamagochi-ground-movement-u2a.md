# U.2A — Ground movement and companion walks

Expedition social approaches and the following walk budget use each companion's own route length and walking pace. The longer travel estimate determines the shared allowance. Existing navigation supplies waypoints, with direct distance as fallback when it returns no path. The travel estimate is capped at 55 seconds, matching the existing approach grace window. The walk receives at least eight additional seconds. Movement itself still runs through ExpeditionCompanion and TamagochiMotion.

TamagochiWalkingPace retains the Run 50 Points boundary, the 50–400 Points walking blend, running pace and sprint conditions. Expedition following requests running only for a sufficiently distant follow goal. Social movement requests walking. The existing presentation uses motion.Sprinting and the shared crawling predicate. Garden movement and sports already consume shared pace, with separate acceleration, gait and sport modifiers. The concurrently edited TamagochiMotion and sport controllers were left for U.1A integration. Water traversal and fixed action timeouts remain separate from base pace.

The existing Points, Level and Grade model and world-scale coefficients are retained. No new claim is made about numerical thresholds in the original games.

Build succeeded. 34 targeted ground movement checks and 49 U.3A.1 checks passed. The pair tests cover the four requested Run pairings at the planning level.
