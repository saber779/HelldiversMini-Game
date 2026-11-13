using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    // Advance real player-loop frames: immediate SetPose tests cannot detect a later
    // Animator pass replacing the pose before the camera renders it.
    public static class PlayerLiveAnimationValidation
    {
        private const string Key = "MiniHelldivers.PlayerLiveAnimationValidation";
        private static double started;
        public static void Run()
        {
            PlayerActionAssetSetup.Prepare();
            PlayerActionValidation.ValidateClipQuality();
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            SessionState.SetBool(Key, true);
            Resume();
            EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod]
        private static void Resume()
        {
            if (!SessionState.GetBool(Key, false)) return;
            started = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Begin;
            EditorApplication.update += Begin;
        }
        private static void Begin()
        {
            if (EditorApplication.timeSinceStartup - started > 180d) { Finish(false, "Play mode timed out"); return; }
            if (!EditorApplication.isPlaying) return;
            GameManager game = Object.FindObjectOfType<GameManager>();
            if (game == null) return;
            EditorApplication.update -= Begin;
            try
            {
                game.StartMission(3, game.SelectedPrimary, game.SelectedSecondary, game.SelectedTactical, MissionFaction.Terminids);
                EnemySpawner spawner = Object.FindObjectOfType<EnemySpawner>();
                spawner.StopAllCoroutines(); spawner.enabled = false;
                foreach (EnemyController enemy in Object.FindObjectsOfType<EnemyController>()) Object.Destroy(enemy.gameObject);
                if (game.Hud != null) game.Hud.enabled = false;
                game.Player.Stratagem.enabled = false;
                game.Player.Weapon.enabled = false;
                game.Player.gameObject.AddComponent<PlayerLiveAnimationDriver>().Initialize(game.Player);
            }
            catch (Exception e) { Finish(false, e.ToString()); }
        }
        internal static void Finish(bool success, string message)
        {
            SessionState.SetBool(Key, false);
            if (success) Debug.Log(message); else Debug.LogError("PLAYER_LIVE_ANIMATION_FAIL " + message);
            EditorApplication.Exit(success ? 0 : 1);
        }
    }

    [DefaultExecutionOrder(10000)]
    internal sealed class PlayerLiveAnimationDriver : MonoBehaviour
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private PlayerController player;
        private CharacterController capsule;
        private Transform thigh, ankle, chest;
        private Transform[] bones;
        private Quaternion[] updatePose;
        private readonly List<Quaternion> renderedThigh = new List<Quaternion>();
        private readonly List<Vector3> renderedAnkle = new List<Vector3>();
        private int frame;
        private readonly System.Collections.Generic.HashSet<string> observedMotions = new System.Collections.Generic.HashSet<string>();
        private float maximumPolishJointStep;
        private float minimumAirKneeBend = 1f, maximumAirBootAngle;
        private int airAnatomySamples;
        private int overheadSamples;
        private float minimumOverheadHeight = float.MaxValue, maximumDiveGrip;
        private Quaternion[] previousPolishPose;
        private float overwritten, supportError, rearError, maxAimError, minGunFront = float.MaxValue;
        private MethodInfo updateVisuals;
        private bool latePose;
        private Vector3 start;
        private Quaternion[] finalPose;
        private int renderedFrames;
        private float renderOverwrite, skinDeformation, jumpHeight;
        private readonly List<Vector3[]> skinRest = new List<Vector3[]>();
        private SkinnedMeshRenderer[] skins;
        private float skinExtent;
        private Mesh baked;
        private string scenario = "Run", previousScenario;
        private int scenarioFrames;
        private float scenarioGrip, scenarioRear, scenarioAim;
        private string gripDiagnostics;
        private bool reloaded, movingReload, threw, jumped, dived, recovered;
        internal void Initialize(PlayerController owner)
        {
            player = owner; capsule = player.GetComponent<CharacterController>();
            start = new Vector3(1100f, 20f, 1100f);
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Live animation test floor"; floor.transform.position = start - Vector3.up * 0.5f;
            floor.transform.localScale = new Vector3(180f, 1f, 180f);
            capsule.enabled = false; player.transform.SetPositionAndRotation(start + Vector3.up * 0.02f, Quaternion.identity); capsule.enabled = true;
            bones = player.Avatar.GetComponentsInChildren<Transform>(); updatePose = new Quaternion[bones.Length];
            finalPose = new Quaternion[bones.Length];
            foreach (Transform bone in bones)
            {
                if (bone.name == "Thigh_L") thigh = bone;
                if (bone.name == "Ankle_L") ankle = bone;
                if (bone.name == "Chest") chest = bone;
            }
            updateVisuals = typeof(PlayerController).GetMethod("UpdateVisualAnimation", Private);
            latePose = typeof(PlayerController).GetMethod("LateUpdate", Private) != null;
            Time.captureDeltaTime = 1f / 60f;
            player.Weapon.SetWeapon(WeaponType.PrimaryLiberator, true);
            skins = player.Avatar.GetComponentsInChildren<SkinnedMeshRenderer>();
            baked = new Mesh();
            RenderPipelineManager.endCameraRendering += OnRendered;
            Debug.Log("PLAYER_LIVE_BEGIN playerActive=" + player.gameObject.activeInHierarchy);
        }
        private int ExtraWeaponFrames { get { return (Enum.GetValues(typeof(WeaponType)).Length - 16) * 60; } }
        private int PolishStart { get { return 2330 + ExtraWeaponFrames; } }
        private void Update()
        {
            if (player == null) return;
            try
            {
                bool running = frame < 180;
                bool aiming = frame >= 180 && frame < 330 || frame >= 600 && frame < (1650 + ExtraWeaponFrames);
                Vector3 velocity = running ? Vector3.forward * 7.2f : frame < 330 ? Vector3.zero
                    : frame < 420 ? Vector3.forward * 4.35f : frame < 510 ? Vector3.right * 4.35f
                    : frame < 600 ? Vector3.back * 4.35f
                    : frame >= (1650 + ExtraWeaponFrames) && frame < (1850 + ExtraWeaponFrames) ? Vector3.forward * (4.35f * .82f) : Vector3.zero;
                scenario = frame < 180 ? "Run" : frame < 330 ? "Aim" : frame < 420 ? "Walk"
                    : frame < 510 ? "Strafe" : frame < 600 ? "Backwards"
                    : frame < (1560 + ExtraWeaponFrames) ? "Weapon " + ((WeaponType)((frame - 600) / 60))
                    : frame < (1650 + ExtraWeaponFrames) ? "Fire" : frame < (1850 + ExtraWeaponFrames) ? "Reload" : frame < (1910 + ExtraWeaponFrames) ? "Beacon hold"
                    : frame < (1970 + ExtraWeaponFrames) ? "Beacon ready" : frame < (2030 + ExtraWeaponFrames) ? "Beacon throw" : frame < (2120 + ExtraWeaponFrames) ? "Jump"
                    : frame < (2240 + ExtraWeaponFrames) ? "Dive" : "Recovery";
                if (frame >= PolishStart)
                {
                    int polish = frame - PolishStart;
                    if (polish < 320)
                    {
                        bool move = polish % 80 < 40;
                        velocity = player.transform.forward * (move ? 7.2f : 0f); running = move;
                        scenario = move ? "Repeated start" : "Repeated stop";
                    }
                    else if (polish < 560)
                    {
                        velocity = Vector3.zero;
                        float turn = polish < 440 ? -1f : 1f;
                        player.transform.Rotate(0f, turn * 90f * Time.deltaTime, 0f);
                        scenario = turn < 0f ? "TurnLeft" : "TurnRight";
                    }
                    else
                    {
                        int direction = (polish - 560) / 90;
                        Vector3 local = direction == 0 ? Vector3.left : direction == 1 ? Vector3.right : Vector3.back;
                        velocity = player.transform.TransformDirection(local) * 4.35f;
                        scenario = direction == 0 ? "WalkLeft" : direction == 1 ? "WalkRight" : "WalkBackward";
                    }
                }
                if (scenario != previousScenario)
                {
                    if (previousScenario != null) ValidateScenario();
                    previousScenario = scenario; scenarioFrames = 0; scenarioGrip = scenarioRear = scenarioAim = 0f;
                }
                if (frame >= 600 && frame < (1560 + ExtraWeaponFrames) && (frame - 600) % 60 == 0)
                    player.Weapon.SetWeapon((WeaponType)((frame - 600) / 60), true);
                if (frame == (1560 + ExtraWeaponFrames)) player.Weapon.SetWeapon(WeaponType.PrimaryLiberator, true);
                if (frame >= (1560 + ExtraWeaponFrames) && frame < (1650 + ExtraWeaponFrames) && frame % 8 == 0) Invoke(player.Weapon, "Fire");
                if (frame == (1650 + ExtraWeaponFrames)) Invoke(player.Weapon, "TryReload");
                if (frame == (1850 + ExtraWeaponFrames))
                {
                    // Equip a real supply beacon through its gesture sequence.
                    KeyCode[] sequence = (KeyCode[])typeof(StratagemSystem).GetField("supplySequence", Private).GetValue(player.Stratagem);
                    foreach (KeyCode key in sequence) Invoke(player.Stratagem, "EnterDirection", key);
                    Require(player.Stratagem.BeaconEquipped, "Supply gesture did not equip the beacon");
                }
                if (frame == (1910 + ExtraWeaponFrames)) Invoke(player.Weapon, "SetGrenadeAim", true);
                if (frame == (1970 + ExtraWeaponFrames)) { Invoke(player.Stratagem, "ThrowBeacon"); threw = !player.Stratagem.BeaconEquipped; }
                if (frame == (2030 + ExtraWeaponFrames))
                {
                    Set(player, "verticalVelocity", 5.5f); player.Avatar.PlayJumpGesture();
                    capsule.Move(Vector3.up * 5.5f * Time.deltaTime);
                }
                if (frame == (2120 + ExtraWeaponFrames)) { Invoke(player, "BeginDive", player.transform.forward, true); dived = player.IsDiving; }
                if (frame == (2320 + ExtraWeaponFrames))
                {
                    Require(player.IsProne && !player.IsDiving, "Dive did not end in persistent prone before sprint recovery");
                    player.UpdateStanceInput(false, false, false, false, true, true);
                    Require(player.Stance == PlayerStance.Standing, "Shift W did not recover for subsequent locomotion scenarios");
                }
                if (frame < (2030 + ExtraWeaponFrames) || frame >= (2240 + ExtraWeaponFrames))
                {
                    capsule.Move((velocity + Vector3.down * 2f) * Time.deltaTime);
                    Set(player, "verticalVelocity", -2f);
                }
                Set(player, "horizontalVelocity", velocity);
                typeof(PlayerController).GetProperty("IsRunning").SetValue(player, running);
                typeof(PlayerController).GetProperty("IsAiming").SetValue(player, aiming);
                Invoke(player.Weapon, "UpdateWeaponAnimation");
                // On the original implementation, emulate the same Update call after
                // supplying deterministic movement instead of relying on keyboard input.
                if (!latePose) updateVisuals.Invoke(player, null);
                for (int i = 0; i < bones.Length; i++) updatePose[i] = bones[i].localRotation;
            }
            catch (Exception e) { Fail(e); }
        }
        private void LateUpdate()
        {
            if (player == null) return;
            try
            {
                frame++;
                scenarioFrames++;
                var animation = player.Avatar.ActionAnimation;
                if (animation != null && animation.MotionWeight > .08f) observedMotions.Add(animation.CurrentMotion);
                if (frame > PolishStart && previousPolishPose != null)
                    for (int i = 0; i < bones.Length; i++)
                    {
                        float step = Quaternion.Angle(previousPolishPose[i], bones[i].localRotation);
                        if (step > maximumPolishJointStep)
                        {
                            maximumPolishJointStep = step;
                            if (step > 22f) Debug.Log("PLAYER_MOTION_STEP_DETAIL frame=" + frame + " scenario=" + scenario
                                + " bone=" + bones[i].name + " step=" + step + " phase=" + player.Avatar.FootPlacement.Left.PreviousPhase);
                        }
                    }
                if (previousPolishPose == null) previousPolishPose = new Quaternion[bones.Length];
                for (int i = 0; i < bones.Length; i++) previousPolishPose[i] = bones[i].localRotation;
                for (int i = 0; i < bones.Length; i++) finalPose[i] = bones[i].localRotation;
                if (frame > 60 && frame <= 330)
                {
                    float reset = 0f;
                    for (int i = 0; i < bones.Length; i++) reset = Mathf.Max(reset, Quaternion.Angle(updatePose[i], bones[i].localRotation));
                    overwritten = Mathf.Max(overwritten, reset);
                    if (frame < 180) { renderedThigh.Add(thigh.localRotation); renderedAnkle.Add(player.transform.InverseTransformPoint(ankle.position)); }
                    if (frame < 180 || frame > 240)
                    {
                        supportError = Mathf.Max(supportError, Vector3.Distance(player.Avatar.LeftHandAnchor.position, player.Weapon.SupportGrip.position));
                        rearError = Mathf.Max(rearError, Vector3.Distance(player.Avatar.RightHandAnchor.position, player.Weapon.RearGrip.position));
                        minGunFront = Mathf.Min(minGunFront, Vector3.Dot(player.Weapon.RearGrip.position - chest.position, player.transform.forward));
                    }
                    if (frame > 240) maxAimError = Mathf.Max(maxAimError, Vector3.Angle(player.WeaponMount.forward,
                        player.GetAimTarget(120f) - player.WeaponMount.position));
                }
                if (frame == 100 || frame == 280)
                    Debug.Log("PLAYER_LIVE_SAMPLE frame=" + frame + " updateToLateMax=" + overwritten + " leftGripError=" + supportError
                        + " rightGripError=" + rearError + " gunFront=" + minGunFront + " aimError=" + maxAimError
                        + " graph=" + player.Avatar.ActionAnimation.IsValid + " controller=" + player.Avatar.GetComponent<Animator>().runtimeAnimatorController);
                if (scenarioFrames > 40 && (frame < (1650 + ExtraWeaponFrames) || frame > (2270 + ExtraWeaponFrames)))
                {
                    float gripError = Vector3.Distance(player.Avatar.LeftHandAnchor.position, player.Weapon.SupportGrip.position);
                    if (gripError > scenarioGrip)
                        gripDiagnostics = " frame=" + frame + " stance=" + player.Stance + " left="
                            + player.transform.InverseTransformPoint(player.Avatar.LeftHandAnchor.position) + " target="
                            + player.transform.InverseTransformPoint(player.Weapon.SupportGrip.position) + " chest="
                            + player.transform.InverseTransformPoint(chest.position);
                    scenarioGrip = Mathf.Max(scenarioGrip, gripError);
                    scenarioRear = Mathf.Max(scenarioRear, Vector3.Distance(player.Avatar.RightHandAnchor.position, player.Weapon.RearGrip.position));
                    if (player.IsAiming) scenarioAim = Mathf.Max(scenarioAim, Vector3.Angle(player.WeaponMount.forward,
                        player.GetAimTarget(120f) - player.WeaponMount.position));
                }
                if (scenario == "Beacon throw" && !player.Stratagem.BeaconEquipped) threw = true;
                if (scenario == "Reload" && player.Avatar.ActionAnimation.CurrentAction == "Reload")
                { reloaded = true; movingReload |= new Vector2(capsule.velocity.x, capsule.velocity.z).magnitude > .5f; }
                if (scenario == "Jump") { jumpHeight = Mathf.Max(jumpHeight, player.transform.position.y - start.y); jumped |= player.IsAirborne; }
                if ((scenario == "Jump" || scenario == "Dive") && scenarioFrames > 15 && player.IsAirborne
                    && animation.MotionWeight > .9f)
                {
                    ValidateAirLeg(player.Avatar.FootPlacement.Left);
                    ValidateAirLeg(player.Avatar.FootPlacement.Right);
                }
                if (scenario == "Dive" && scenarioFrames >= 20 && player.IsAirborne && player.IsDiving)
                {
                    Transform skull = Array.Find(bones, b => b.name == "Head");
                    Vector3 headward = player.Avatar.transform.up;
                    minimumOverheadHeight = Mathf.Min(minimumOverheadHeight,
                        Vector3.Dot(player.Avatar.RightHandAnchor.position-skull.position, headward),
                        Vector3.Dot(player.Avatar.LeftHandAnchor.position-skull.position, headward));
                    maximumDiveGrip = Mathf.Max(maximumDiveGrip,
                        Vector3.Distance(player.Avatar.LeftHandAnchor.position,player.Weapon.SupportGrip.position));
                    overheadSamples++;
                }
                if (scenario == "Recovery") recovered |= capsule.isGrounded && !player.IsDiving && player.IsProne && player.Avatar.ActionAnimation.Active;
                if (frame == 85)
                    foreach (SkinnedMeshRenderer skin in skins)
                    {
                        skin.BakeMesh(baked, false); skinRest.Add(baked.vertices);
                        skinExtent = Mathf.Max(skinExtent, baked.bounds.size.magnitude);
                    }
                if (frame == 108)
                {
                    // The largest part can be the rigid face. Check all original
                    // parts, including the clothing and leg skin that actually step.
                    for (int part = 0; part < skins.Length; part++)
                    {
                        skins[part].BakeMesh(baked, false); Vector3[] moved = baked.vertices;
                        for (int i = 0; i < moved.Length; i++) skinDeformation = Mathf.Max(skinDeformation, Vector3.Distance(skinRest[part][i], moved[i]));
                    }
                    Require(skinDeformation > skinExtent * 0.01f, "Running does not deform the original skin across real frames: " + skinDeformation + "/" + skinExtent);
                }
                if (frame == 85 || frame == 94 || frame == 103 || frame == 112) Capture("Run_" + frame, new Vector3(-2.3f, 1.35f, 2.7f));
                if (frame == 280) { Capture("Aim_front", new Vector3(-2.3f, 1.35f, 2.7f)); Capture("Aim_rear", new Vector3(1.7f, 1.45f, -2.5f)); Capture("Aim_overhead", new Vector3(0f, 4.1f, 0.8f)); }
                if (frame == (1715 + ExtraWeaponFrames)) Capture("Reload", new Vector3(-2.3f, 1.35f, 2.7f));
                if (frame == (1950 + ExtraWeaponFrames)) Capture("Beacon_ready", new Vector3(-2.3f, 1.35f, 2.7f));
                if (frame == (1992 + ExtraWeaponFrames)) Capture("Beacon_throw", new Vector3(-2.3f, 1.35f, 2.7f));
                if (scenario == "Jump" && scenarioFrames == 18)
                { Capture("Jump_rise", new Vector3(-2.3f, 1.35f, 2.7f)); Capture("Jump_rise_side", new Vector3(-3.2f, 1.1f, .15f)); }
                if (scenario == "Jump" && scenarioFrames == 50) Capture("Jump_fall", new Vector3(-2.3f, 1.35f, 2.7f));
                if (scenario == "Dive" && (scenarioFrames == 20 || scenarioFrames == 30 || scenarioFrames == 40))
                {
                    Capture("Dive_flight_"+scenarioFrames, new Vector3(-2.3f, 1.35f, 2.7f));
                    Capture("Dive_side_"+scenarioFrames, new Vector3(-3.2f, 1.1f, .15f));
                    if (scenarioFrames == 30) Capture("Dive_flight", new Vector3(-2.3f, 1.35f, 2.7f));
                }
                if (player.IsDiveLanding && player.DiveLandingProgress > .48f && player.DiveLandingProgress < .52f)
                    Capture("Dive_recover", new Vector3(-2.3f, 1.35f, 2.7f));
                if (frame == PolishStart + 340 || frame == PolishStart + 460 || frame == PolishStart + 590 || frame == PolishStart + 680 || frame == PolishStart + 770)
                    Capture(scenario, player.transform.TransformDirection(new Vector3(-2.3f, 1.35f, 2.7f)));
                // Batch mode does not automatically draw the Game view. Explicitly
                // render the actual player camera to exercise the final skinning pass.
                if (Application.isBatchMode) player.Camera.Render();
                Set(player, "horizontalVelocity", Vector3.zero);
                if (frame < PolishStart + 830) return;
                ValidateScenario();
                float legRange = 0f, footTravel = 0f;
                foreach (Quaternion pose in renderedThigh) legRange = Mathf.Max(legRange, Quaternion.Angle(renderedThigh[0], pose));
                foreach (Vector3 position in renderedAnkle) footTravel = Mathf.Max(footTravel, Vector3.Distance(renderedAnkle[0], position));
                Debug.Log("PLAYER_LIVE_MEASURE legRange=" + legRange + " footTravel=" + footTravel + " leftGripError=" + supportError
                    + " rightGripError=" + rearError + " gunFront=" + minGunFront + " aimError=" + maxAimError);
                Require(legRange > 20f && footTravel > 0.12f, "Running feet do not step in rendered frames");
                Require(supportError < 0.16f && rearError < 0.03f, "Rendered hands leave weapon grips");
                Require(minGunFront > -0.1f, "Gun is held behind the chest");
                Require(maxAimError < 5f, "Rendered muzzle does not follow aim");
                Require(renderedFrames > 300 && renderOverwrite < 0.05f, "Rendered frames=" + renderedFrames + "; final skeleton overwrite=" + renderOverwrite);
                Require(reloaded && movingReload && threw && jumped && jumpHeight > 0.5f && dived && recovered,
                    "Action lifecycle failed: reload=" + reloaded + " throw=" + threw + " jump=" + jumped + " height=" + jumpHeight + " dive=" + dived + " recovery=" + recovered);
                foreach (string motion in PlayerActionAnimation.MotionNames)
                    Require(observedMotions.Contains(motion), "Authored motion was not played in real frames: " + motion);
                Require(airAnatomySamples > 20 && minimumAirKneeBend > -.02f && maximumAirBootAngle < 35f,
                    "Air anatomy invalid: samples=" + airAnatomySamples + " kneeForward=" + minimumAirKneeBend + " bootAngle=" + maximumAirBootAngle);
                Require(maximumPolishJointStep < 22f, "Start/stop/turn transitions snap joints: " + maximumPolishJointStep);
                Require(overheadSamples > 8 && minimumOverheadHeight > .035f && maximumDiveGrip < .13f,
                    "Overhead dive grip failed: samples="+overheadSamples+" headClearance="+minimumOverheadHeight+" grip="+maximumDiveGrip);
                Debug.Log("OVERHEAD_DIVE_PASS samples="+overheadSamples+" headClearance="+minimumOverheadHeight+" supportGripError="+maximumDiveGrip);
                Debug.Log("PLAYER_MOTION_POLISH_PASS motions=" + observedMotions.Count + " repeatedStartStop=PASS stationaryTurns=PASS"
                    + " jumpRiseFallLand=PASS diveFlightRecovery=PASS directionalCarry=PASS maxJointStep=" + maximumPolishJointStep
                    + " airKneeForward=" + minimumAirKneeBend + " airBootMaxAngle=" + maximumAirBootAngle);
                PlayerLiveAnimationValidation.Finish(true, "PLAYER_LIVE_ANIMATION_PASS realFrames=" + frame + " legRange=" + legRange
                    + " footTravel=" + footTravel + " leftGripError=" + supportError + " rightGripError=" + rearError
                    + " renderedFrames=" + renderedFrames + " renderOverwrite=" + renderOverwrite + " skinDeformation=" + skinDeformation
                    + " weapons=" + Enum.GetValues(typeof(WeaponType)).Length + " reloadThrowJumpDiveRecovery=PASS movingReload=PASS");
                enabled = false;
            }
            catch (Exception e) { Fail(e); }
        }
        private static void Set(object target, string field, object value) { target.GetType().GetField(field, Private).SetValue(target, value); }
        private void ValidateAirLeg(PlayerFootPlacement.Foot foot)
        {
            Vector3 axis = (foot.Ankle.position - foot.Thigh.position).normalized;
            Vector3 bend = Vector3.ProjectOnPlane(foot.Knee.position - foot.Thigh.position, axis).normalized;
            minimumAirKneeBend = Mathf.Min(minimumAirKneeBend, Vector3.Dot(bend, player.Avatar.transform.forward));
            Vector3 toe = foot.Ankle.TransformVector(foot.Toe - foot.Heel).normalized;
            maximumAirBootAngle = Mathf.Max(maximumAirBootAngle, Vector3.Angle(toe, player.Avatar.transform.forward));
            airAnatomySamples++;
        }
        private static void Invoke(object target, string method, params object[] args) { target.GetType().GetMethod(method, Private).Invoke(target, args); }
        private void ValidateScenario()
        {
            Require(scenarioGrip < 0.16f && scenarioRear < 0.03f && scenarioAim < 5f,
                previousScenario + " failed grip/muzzle: " + scenarioGrip + "/" + scenarioRear + "/" + scenarioAim + gripDiagnostics);
            if(previousScenario=="Aim" || previousScenario.StartsWith("Weapon ") && player.Weapon.CurrentSlot!=WeaponSlot.Secondary)
                Require(scenarioGrip<.02f,"Aiming support hand missed handguard "+previousScenario+" "+scenarioGrip+gripDiagnostics);
            if (previousScenario == "WalkLeft" || previousScenario == "WalkRight" || previousScenario == "WalkBackward")
                Require(player.Avatar.ActionAnimation.CurrentAction == previousScenario, "Directional clip mismatch: "
                    + previousScenario + " / " + player.Avatar.ActionAnimation.CurrentAction);
            Debug.Log("PLAYER_LIVE_SCENARIO_PASS " + previousScenario + " frames=" + scenarioFrames + " grip=" + scenarioGrip + " aim=" + scenarioAim);
        }
        private void OnRendered(ScriptableRenderContext context, Camera camera)
        {
            if (player == null || camera != player.Camera || frame < 2) return;
            renderedFrames++;
            for (int i = 0; i < bones.Length; i++) renderOverwrite = Mathf.Max(renderOverwrite, Quaternion.Angle(finalPose[i], bones[i].localRotation));
        }
        private void Capture(string label, Vector3 offset)
        {
            string directory = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Art", "Player", "Previews", "Live"));
            Directory.CreateDirectory(directory);
            Camera camera = new GameObject("Live pose camera").AddComponent<Camera>();
            camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camera.enabled = false; camera.fieldOfView = 43f; camera.farClipPlane = 40f;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(0.11f, 0.15f, 0.19f);
            camera.transform.position = player.transform.position + offset;
            camera.transform.LookAt(player.transform.position + Vector3.up * 0.94f);
            RenderTexture rt = new RenderTexture(900, 720, 24);
            RenderTexture previous = RenderTexture.active;
            Texture2D picture = new Texture2D(900, 720, TextureFormat.RGB24, false);
            try
            {
                // Render the live SkinnedMeshRenderers after the real animation pass.
                // No baked preview objects and no extra SetPose/graph evaluations.
                camera.targetTexture = rt; camera.Render(); RenderTexture.active = rt;
                picture.ReadPixels(new Rect(0, 0, 900, 720), 0, 0); picture.Apply();
                File.WriteAllBytes(Path.Combine(directory, label + ".png"), picture.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; camera.targetTexture = null; DestroyImmediate(picture); DestroyImmediate(rt); DestroyImmediate(camera.gameObject); }
        }
        private void OnDestroy()
        {
            RenderPipelineManager.endCameraRendering -= OnRendered;
            if (baked != null) DestroyImmediate(baked);
        }
        private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        private void Fail(Exception error) { enabled = false; PlayerLiveAnimationValidation.Finish(false, error.ToString()); }
    }
}
