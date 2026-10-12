# Enemy tactics and director refinement

Original faction behavior has been extended while retaining source-based spawning,
living population slots, corpse cleanup, terrain traversal and existing damage balance.

- Automatons locate a reachable position behind a real nearby solid object and a
  clear position beside it. They advance to cover, expose themselves to aim, plant
  their feet for a burst and walk back behind cover. Units without usable cover
  relocate in short, deliberate lateral steps. Suppression favors cover.
- A shared firing reservation admits 1 / 2 / 2 / 3 / 3 concurrent aimed bursts
  across difficulty 1–5. It is released at burst completion, loss of target,
  redeployment, death or destruction, and has an expiry failsafe.
- Mobile small/medium Terminids retain stable advancing left/right/direct roles.
  The flanking angle smoothly closes inside 4.2 meters. Heavy charges, hunter
  leaps and stationary pheromone callers keep their specialized attacks.
- Clear contact alerts nearby allies with a last-known position. It does not grant
  a combat lock or visibility through walls. Hearing from automatic gunfire is
  batched to a 0.22-second interval; heavy gunfire can report immediately.
- Sustained nearby combat provides a 15–29-second pause for new waves and calls
  after roughly 44–66 seconds of pressure, scaled by difficulty. Surviving enemies
  keep fighting. Recovery neither clears occupied population slots nor creates
  enemies outside surviving sources. Existing waves finish their bounded squad.
- Shared per-frame maxima are 16 acquisition sight rays, 8 tactical-cover queries
  and 32 obstacle lookahead casts. Final shot safety rays belong only to admitted
  shooters. Cheap terrain/water checks and CharacterController collision remain
  active when an obstacle lookahead budget is exhausted.
- Sight requests use a fair queue, so later enemies in Unity's update order still
  receive perception scans when frame rate falls below the crowd's demand.
- Combat navigation caches for 0.14–0.22 seconds, the spatial hash refreshes every
  0.12 seconds (invalidated on spawn/death/destruction), and immutable forward and
  reverse road patrol arrays are reused between squad members.

## Validation

Entry point: `MiniHelldivers.Editor.SixUpgradesEnemyValidation.Run`.
Run in Unity batch mode without `-quit`; the validator exits the Editor itself.
Expected success marker: `SIX_UPGRADES_ENEMY_PASS`.

The validator deploys both factions and exercises a 64-enemy perception crowd,
hard global query budgets and next-frame recovery, simultaneous firing limits and
stable-order perception fairness,
slot cleanup, actual full-height cover with a reachable side peek, continuous
robot movement (no teleport) and stationary aiming, bounded insect flank roles,
local alerts without target locks, respite/resume while retaining all survivors,
cached road direction arrays and complete enemy/animation-graph cleanup.

HUD refinement adds cached variants for all former per-draw GUIStyle copies,
preserving font sizes, wrapping, hover/selection colors and map/health-bar filters.
The pause menu exposes a 0–100% combat volume slider (default 72%) and scrolls on
short displays; restore defaults resets both sensitivity values and audio volume.
The mission pacing line has its own objective-panel row, with stratagem panels
moved below it and scrollable matching lists for small displays. The validation
also checks stable cache identity, dynamic colors, 640/960/1920 pause bounds,
settings defaults and objective/stratagem spacing.

## Verified integration results

`UnitySixEnemyFinal.log` finished with `SIX_UPGRADES_ENEMY_PASS`, with no
exceptions. Both faction deployments passed the 64-enemy sight-budget fixture,
including stable-order fair queuing: all 64 enemies received perception scans.
The shared maxima remained 16 sight queries, 8 cover queries and at most 32
obstacle lookahead queries in one frame. Shared firing-slot release, local
last-known alerts, respite/resume, cached routes and mission cleanup passed.

The actual robot cover fixture passed reachable full-height cover, blocked firing
line from shelter, and stationary burst aiming. Its largest movement step was
**0.057 meters**, confirming continuous CharacterController movement. The test
also exposed and fixed a range-boundary issue: moving backward into shelter could
cancel a cover maneuver halfway through. Chosen-cover hysteresis and candidate
range validation now retain the maneuver without allowing unusable firing positions.

HUD checks passed stable identity for cached style variants and dynamic color
updates without mutating shared base styles. All 35 former per-draw GUIStyle copies
now use the cache. The pause panel stayed inside 640×360, 960×540 and 1920×1080
viewports; restoring defaults returned combat volume to 72%, and pacing/stratagem
spacing passed. Unity-native RectOffset initialization occurs inside EnsureStyles,
and the final integration log contains no constructor-time Unity exception.

`UnitySixBalance.log` finished with `COMBAT_BALANCE_PASS`. The live crowd fixture
ran 120 actual frames per faction with the following measured operation counts:

| Faction | Living population | Patrols that moved | Spatial candidates tested | Previous full-scan candidates | Animation samples |
| --- | ---: | ---: | ---: | ---: | ---: |
| Terminids | 168 | 167 | 57,240 | 3,386,880 | 1,105 |
| Automatons | 120 | 119 | 39,865 | 1,728,000 | 769 |

These counts demonstrate bounded live crowd processing and fewer neighbour
candidates, not a rendered frame-rate measurement. The fixture retained distant
enemies, and shared population slots, actual hand-release frames, support types,
tactical weapon slot 3 and resource cleanup also passed.
