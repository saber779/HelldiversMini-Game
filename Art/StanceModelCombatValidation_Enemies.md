# Enemy integrity, finite approaches and part destruction

Implementation for the 2026-10-11 stance / combat refinement request.

## Diagnosed faults

- Screenshot species is `PheromoneCaller` (six dorsal vents), sharing the old enlarged abdomen template with `BileSpewer`. Editable anatomy had a 0.578 m gap from abdomen front to cranial rear, with no neck/chest geometry. `Titan` had a smaller 0.252 m gap. The complete 20-species source audit subsequently found smaller connector gaps in Hunter, Stalker, Shrieker and Berserker. The asset refinement fixes 13 FBXs with neck / chest connectors while preserving bone names, rest transforms and four authored actions. The final source probe has no remaining connector warnings. This was not simply a shader or camera problem.
- The old `SurroundDirection` rotated the enemy-to-player radial direction every frame. A fixed left/right role therefore sustained an orbit. Combat now commits one world-space flank waypoint, then directly approaches after arrival, a 2–6 s deadline, a moved target, or entry into the close attack band. Local crowd separation is reduced in the close band. Patrol roads and robot cover logic remain active.
- Corpse placement used deliberately expanded skinned culling bounds as if they described physical foot contact. Nearby death poses now sample actual deformed geometry at most five times during collapse; distant corpses keep a ground-level pivot. Skin bounds no longer lift corpses.
- Legacy head box dimensions used unconverted imported bone axes. Additional anatomy boxes fit rest geometry in world/model axes and follow their owner bone; the old box is disabled while its named transform remains for existing callers.

## Damage behavior

`EnemyController.TakeHit(rawDamage, RaycastHit, direction, penetration)` routes direct projectile hits to anatomy. `TakeDamage` remains a whole-body damage path for explosions and status effects.

- Head / vehicle control turret: amplified direct damage; destruction ends combat. The vehicle's weapon cannot remain firing after its parent turret is gone.
- Legs / tracks / wings: geometry detaches, anatomical colliders are disabled, leg IK stops, and every move path (including patrol / charge / jump) receives the locomotion penalty. Gunships and Shriekers cannot remain airborne when both flight supports are destroyed.
- Robot armed forearms / launchers / cannons: destruction disables the relevant firing socket and lowers attack output; destroying all ranged weapons prevents firing. Dual launchers can retain the surviving side.
- Armor: actual exterior shell / plate triangles detach, reducing armor value and armor tier. Soft tissue / internal frame remains visible. The anatomy classifier follows the species-specific atlas: Charger dark plates and ochre growth rims detach together; green chitin species include green plates and ochre rims. Spewer reservoirs and Caller glands are soft anatomy rather than detachable armor. A welded connected-piece audit also assigns nearby thin metal / rubber trim to the owning shell, avoiding unsupported trim after plate removal. At most three bone-owned shell target regions follow actual dorsal panels / robot chest panels. Insect backs are not represented by a vertical target plane in front of the skull.

One skin renderer per original LOD is retained. Shared per-source triangle anatomy is computed once. Damaged index/vertex meshes reuse a globally bounded 64-entry cache; when all entries are in use, instances own and release their fallback variants. Cosmetic fragments have no physical collider, recycle through 24 mission-owned slots, and contain at most 4096 transformed vertices. The full live skin is never baked per shot.

## Defensive mission spawning

`EnemySpawner.RequestObjectiveAssault(point)` requests 3–6 units from the nearest live source that has completed its cooldown. It uses the existing wave admission, living population cap, nearby target, recovery period, spawn validity and source destruction rules. The spawn loop releases its reservation in `finally`; task requests cannot bypass shared limits. A longer bounded investigate order gets the squad toward the task point.

## Verification

Run `MiniHelldivers.Editor.EnemyIntegrityValidation.Run` in Unity batch mode without `-quit`. The validator exits itself and reports `ENEMY_INTEGRITY_PASS` on success. It checks all 20 imported species / 80 actions, finite skinned vertices, normalized weights, constant leg lengths, finite flanking, real physics ray hits, limb/weapon/armor/head consequences, capsule continuation to weak points, shared damaged meshes, fragment bounds and cleanup. Preview artifacts are written under `Art/Enemies/Previews/Integrity`.

Validation status: `UnityEnemyIntegrityRelease.log` reports `ENEMY_INTEGRITY_PASS` after the final anatomy and shell-target fixes. The actual movement test follows both flank roles through the real melee update and CharacterController: maximum angular travel 24.38 degrees, maximum continuous-frame move 0.041 m, and both reached melee range. Imported Charger audit identifies 7,600 primary dark shell triangles plus 1,640 ochre rim triangles and three independently attached shell target regions. The real ray hits and destroys that shell; normal movement capsule dimensions are unchanged. All 20 species / 80 actions pass the finite-skin and limb-length audit.

`Charger_BrokenShell.png` captures only 0.13 s after the hit: the plate visible above the exposed abdomen is the independently ejected `EnemyPartDebris` fragment, not a persistent plate on the enemy skin. Both LOD meshes have already removed the shell triangles. Cosmetic fragments rise with their initial throw impulse, fall onto terrain, sink during the last second of a six-second lifetime and deactivate; the 24 reusable slots and mesh cache limit pass validation. Mission destruction disposes every fragment mesh. The screenshot is an early dismemberment-effect frame, rather than a settled post-damage model review.
