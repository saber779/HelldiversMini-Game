# Objective and enemy art refinement — 2026-10-11

This document records the art portion of the stance, model integrity and combat
upgrade. Unity checks are run by the main task after all agents finish editing.

## Confirmed source defects and corrections

The supplied screenshot is **PheromoneCaller**, identifiable by its six dorsal
pheromone vents. Its source mesh had no thorax/neck between the body's front
boundary (about Z 0.30 m) and the cranium's rear boundary (Z 0.878 m). BileSpewer
uses the same disconnected anatomy. This was visible in the old Blender review
images before any runtime animation.

- PheromoneCaller / BileSpewer: continuous neck with weights blended from Thorax
  to Head Joint; overlapping throat plates; reservoir seams follow the actual
  rounded surface instead of floating straight rods. Pheromone vent rings are
  seated on their existing duct mouths.
- Titan: closes the smaller 0.252 m gap with the same continuous weighting.
- Hunter / Stalker / Shrieker: closes the original 0.106 m gap with a smaller neck
  and shell colour matching their existing ochre carapace.
- Warrior / HiveGuard: reinforces a very thin rest-pose overlap with a deforming
  neck so head motion cannot reveal an empty joint.
- Berserker: adds the missing short neck piston and articulated mechanical collars.

The automated source audit reads all **20** editable models and reports separate
head/body bounds plus neck geometry. Its final output has no missing-connector
warnings. Vehicle and custom Scavenger anatomy are recorded separately because
they do not use the generic head/body mesh names. This audit is a source check,
not a substitute for the main task's 20-model live animation validation.

No skeleton name, rest position, rest orientation, hierarchy, leg length or
existing animation file was changed by this art pipeline.

## Focused elite refinement

Seven larger enemies received additional silhouette and attachment work:
PheromoneCaller, BileSpewer, Charger, BroodCommander, Hulk, Devastator and Titan.
Charger has overlapping flank scutes, impact brow facets and frontal ridges.
BroodCommander has a flared neck shield and growth keels.
Hulk / Devastator gain connected shoulder hoses, rotation hubs, recessed panel
seams, flush fasteners and a readable rear heat exchanger. Box-derived metal
parts use coherent planar UVs instead of diagonal projection that stretched
the shared texture into large wavy stripes.

The original shared 2048 enemy PBR atlas now uses layered isotropic wear and fine
grain. The atlas regions and one-material runtime skin arrangement remain the
same. Reduced enemy LOD1 remains approximately **30%** of LOD0. All 13 corrected
models export both consolidated skin LODs; no per-detail runtime objects are added.

## Objective landmarks

Two original editable Blender models replace the old primitive-only appearance:

| Landmark | LOD0 triangles | LOD1 triangles | LOD2 triangles |
| --- | ---: | ---: | ---: |
| IndustrialFactory | 30,904 | 13,596 | 4,940 |
| TerminidNest | 15,508 | 6,821 | 2,479 |

The factory has layered roofing and clerestory windows, a marked loading bay,
furnace grates, bolted structural ribs, louvered ventilation, flanged pressure
vessels, connected pipes, service galleries and tall open-rim chimney stacks.
The existing blast-target Main Hall collider and forward spawn position are
retained. Additional roof, gallery, steps, tank and chimney hulls are static.
The two existing bounded exhaust emitters remain on the objective root.

The nest uses an irregular excavated berm, continuous entrance lip, inward
chitin petals, veined incubation sacs with grounded attachments, debris and
root tendons. Egg height was corrected after inspecting the first render, where
too much of each egg was buried in the berm. It introduces no blocking collider
or new fall/death hole. The glowing entrance and existing destruction behavior
remain on NestObjective.

Both landmarks use one shared original 2048 PBR atlas and one renderer per LOD.
The detailed art uses shared static meshes. If the import is unavailable, the
existing primitive visuals still provide a fallback.

## Reproduction and checks

Blender generation:

```powershell
& D:/Blender/blender.exe --background --python Tools/Blender/refine_landmark_elite_art.py -- C:/Users/33045/Desktop/C/HelldiversMini landmarks enemies
& D:/Blender/blender.exe --background --python Tools/Blender/probe_enemy_anatomy_continuity.py -- C:/Users/33045/Desktop/C/HelldiversMini
```

When regenerating original skeletal assets with upgrade_enemy_skeletons.py,
run refine_landmark_elite_art.py afterwards so these source corrections are
applied to the newly generated skeletons as well.

Completed Blender checks assert unchanged bone rest data, valid bone groups,
UV presence and reduced consolidated LODs. Final logs:

- BlenderLandmarkEliteArt.log — original seven corrected elite exports and renders.
- BlenderLandmarkFinal.log — final factory/nest exports and renders.
- BlenderEnemyContinuityFinal.log — additional anatomy corrections and renders.
- BlenderEnemyContinuityProbe.log — final all-model source continuity audit.
- Art/EnemyAnatomyContinuityProbe.json — individual source results.
- Art/LandmarkEliteRefinement.asset.json — final geometry metrics.

Unity entry points, to be run one Unity instance at a time:

- MiniHelldivers.Editor.LandmarkEliteArtValidation.Run: imports the models/PBR,
  checks axes, size, UV, skin bindings, normalized weights and all reduced LODs.
  This is an edit-mode asset check; use `-quit` for this entry.
- MiniHelldivers.Editor.LandmarkLiveArtValidation.Run: deploys both real maps,
  checks factory blast hull and physical roof/tank/chimney collision, verifies
  the open spawn corridor and unblocked nest emergence, and captures four views
  under the real faction sky and terrain. This entry exits itself; omit `-quit`.
- MiniHelldivers.Editor.EnemyIntegrityValidation.Run: the other task's live
  all-model check validates actual skins, animation, limbs and damage parts.

The main task subsequently ran **UnityLandmarkLiveNew.log**, which reports
LANDMARK_IMPORT_PASS, LANDMARK_ELITE_ART_PASS and LANDMARK_LIVE_ART_PASS. Both
maps deployed successfully, the factory blast/roof/tank/chimney collision and
spawn-clearance assertions passed, and the nest retained unobstructed emergence.
All four actual map screenshots were opened for visual review. The previous
UnityLandmarkNew.log failure was a validation false positive: disabled decorative
colliders returned the queried input from ClosestPoint in edit mode. Runtime
checks now execute in play mode and filter disabled/trigger colliders.

## Rendered review

Blender rest/walk/attack/call frames were actually rendered, then visually
inspected. Seven-elite contact sheet:

![Elite action review](Enemies/Previews/Refined/EliteActionReview.jpg)

Factory and nest studio previews:

![Factory](Environment/Landmarks/Previews/IndustrialFactory.png)
![Nest](Environment/Landmarks/Previews/TerminidNest.png)

Actual map views verified after import:

![Factory on automaton map](Environment/Landmarks/Previews/Live/Automatons_Landmark.png)
![Nest on terminid map](Environment/Landmarks/Previews/Live/Terminids_Landmark.png)

Individual enemy views: Art/Enemies/Previews/Refined/{kind}/Rest.png, Walk.png,
Attack.png and Call.png. Live Unity views are written to
Art/Environment/Landmarks/Previews/Live by LandmarkLiveArtValidation.

These are original procedural game assets with clearer silhouettes and working
attachment geometry. They do not claim the sculpting, texture painting or
animation fidelity of a commercial production.
