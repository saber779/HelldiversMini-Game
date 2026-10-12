using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class SixUpgradesPlayerValidation
    {
        private const string Session = "MiniHelldivers.SixUpgradesPlayer";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static double started;

        public static void Run()
        {
            ValidatePaths();
            PlayerActionAssetSetup.Prepare();
            PlayerActionValidation.ValidateClipQuality();
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            SessionState.SetBool(Session, true);
            Resume(); EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod] private static void Resume()
        {
            if (!SessionState.GetBool(Session, false)) return;
            started = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Begin; EditorApplication.update += Begin;
        }

        private static void Begin()
        {
            if (EditorApplication.timeSinceStartup - started > 180d) { Finish(false, "Player upgrade validation timed out"); return; }
            if (!EditorApplication.isPlaying) return;
            GameManager game = Object.FindObjectOfType<GameManager>();
            if (game == null) return;
            EditorApplication.update -= Begin;
            try
            {
                game.StartMission(1, WeaponType.PrimaryLiberator, game.SelectedSecondary, game.SelectedTactical, MissionFaction.Terminids);
                EnemySpawner spawner = Object.FindObjectOfType<EnemySpawner>();
                spawner.StopAllCoroutines(); spawner.enabled = false;
                foreach (EnemyController enemy in Object.FindObjectsOfType<EnemyController>()) Object.DestroyImmediate(enemy.gameObject);
                ValidatePlayer(game.Player);
                game.Player.gameObject.AddComponent<SixUpgradesPlayerLoopDriver>().Initialize(game.Player);
            }
            catch (Exception e) { Finish(false, e.ToString()); }
        }

        private static void Require(bool value, string message)
        { if (!value) throw new InvalidOperationException(message); }
        internal static void Finish(bool success, string message)
        {
            SessionState.SetBool(Session, false);
            if (success) Debug.Log(message); else Debug.LogError("SIX_UPGRADES_PLAYER_FAIL " + message);
            EditorApplication.Exit(success ? 0 : 1);
        }

        internal static void ValidatePaths()
        {
            Vector3 support = new Vector3(-.2f, 1.2f, .4f), magazine = new Vector3(.1f, 1.15f, .18f);
            Vector3 belt = new Vector3(-.18f, .85f, .18f), bolt = new Vector3(.12f, 1.25f, .08f);
            Vector3 previous = PlayerMotionTransitions.ReloadHand(0f, support, magazine, belt, bolt, Vector3.up, Vector3.left);
            float maxStep = 0f;
            for (int frame = 1; frame <= 1200; frame++)
            {
                float t = frame / 1200f;
                Vector3 target = PlayerMotionTransitions.ReloadHand(t, support, magazine, belt, bolt, Vector3.up, Vector3.left);
                maxStep = Mathf.Max(maxStep, Vector3.Distance(previous, target));
                Require(!float.IsNaN(target.y) && !float.IsInfinity(target.x), "Reload path produces an invalid target");
                previous = target;
            }
            Require(maxStep < .008f, "Reload path jumps between a magazine, belt or bolt phase: " + maxStep);
            Require(Vector3.Distance(PlayerMotionTransitions.ReloadHand(.42f, support, magazine, belt, bolt, Vector3.up, Vector3.left), belt) < .001f,
                "Reload hand never reaches the replacement magazine at the belt");
            Require(Vector3.Distance(previous, support) < .001f, "Completed reload does not return to the support grip");
            float previousGrip = PlayerMotionTransitions.MagazineGrip(0f);
            for (int frame = 1; frame <= 600; frame++)
            {
                float grip = PlayerMotionTransitions.MagazineGrip(frame / 600f);
                Require(Mathf.Abs(grip - previousGrip) < .04f, "Finger curl snaps at a reload phase boundary");
                previousGrip = grip;
            }
            GameObject root = new GameObject("Motion transition validation fixture");
            try
            {
                PlayerMotionTransitions inertia = new PlayerMotionTransitions();
                inertia.Tick(root.transform, Vector3.zero, true, false, 1f / 60f);
                for (int frame = 0; frame < 8; frame++) inertia.Tick(root.transform, Vector3.forward * frame * .5f, true, false, 1f / 60f);
                Require(inertia.Lean.x > .5f, "Starting movement has no acceleration lean");
                for (int frame = 0; frame < 12; frame++) inertia.Tick(root.transform, Vector3.forward * Mathf.Max(0f, 3.5f - frame * .5f), true, false, 1f / 60f);
                Require(inertia.Lean.x < -.3f && inertia.Compression > .002f, "Braking has no body counterbalance");
                for (int frame = 0; frame < 12; frame++) inertia.Tick(root.transform, Vector3.right * frame * .5f, true, false, 1f / 60f);
                Require(inertia.Lean.z < -.4f, "Lateral movement has no weight shift");
                inertia.Hit(25f); float hit = 0f;
                for (int frame = 0; frame < 25; frame++)
                { inertia.Tick(root.transform, Vector3.zero, true, false, 1f / 60f); hit = Mathf.Max(hit, inertia.DamageResponse); }
                Require(hit > .35f && inertia.DamageResponse == 0f, "Damage brace does not recover");
                for (int frame = 0; frame < 120; frame++) inertia.Tick(root.transform, Vector3.zero, true, false, 1f / 60f);
                Require(inertia.Lean.sqrMagnitude < .0001f && inertia.Compression < .0001f, "Standing player keeps rocking after braking");
                Debug.Log("PLAYER_TRANSITION_PATHS_PASS maxReloadStep=" + maxStep.ToString("F5")
                    + " inertialStartStopStrafe=PASS fingerCurve=CONTINUOUS hitBraceRecovery=PASS idle=STILL");
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static void ValidatePlayer(PlayerController player)
        {
            PlayerAvatar avatar = player.Avatar;
            Require(avatar != null && avatar.ActionAnimation != null && avatar.ActionAnimation.IsValid, "Original avatar graph is not valid");
            CharacterController capsule = player.GetComponent<CharacterController>();
            capsule.enabled = false; player.enabled = false; player.Weapon.enabled = false; player.Stratagem.enabled = false;
            player.Weapon.SetWeapon(WeaponType.PrimaryLiberator, true);
            typeof(WeaponSystem).GetField("lastShotTime", Private).SetValue(player.Weapon, -100f);
            FieldInfo velocity = typeof(PlayerController).GetField("horizontalVelocity", Private);
            FieldInfo travel = typeof(PlayerAvatar).GetField("smoothedMovementDirection", Private);
            PropertyInfo reload = typeof(WeaponSystem).GetProperty("IsReloading"), progress = typeof(WeaponSystem).GetProperty("ReloadProgress");
            Vector3 root = player.transform.position, scale = avatar.transform.localScale;
            Quaternion camera = player.Camera.transform.rotation;
            Vector3 target = root + player.transform.forward * 60f + Vector3.up * 1.4f;
            for (int frame = 0; frame < 90; frame++) avatar.SetPose(0f, false, false, false, false, target, true, 0f, 1f / 60f);
            float maxReverseLateral = 0f;
            for (int frame = 0; frame < 160; frame++)
            {
                float speed = frame < 40 ? frame * .11f : frame < 80 ? 4.35f
                    : frame < 120 ? 4.35f - (frame - 80) * .22f : -4.35f;
                velocity.SetValue(player, player.transform.forward * speed);
                avatar.SetPose(Mathf.Abs(speed) / 7.2f, false, false, false, false, target, true, 0f, 1f / 60f);
                maxReverseLateral = Mathf.Max(maxReverseLateral, Mathf.Abs(((Vector3)travel.GetValue(avatar)).x));
            }
            Require(maxReverseLateral < .001f && ((Vector3)travel.GetValue(avatar)).z < -.95f,
                "A forward/back reversal curves through a sideways animation");
            velocity.SetValue(player, Vector3.zero);
            for (int frame = 0; frame < 90; frame++) avatar.SetPose(0f, false, false, false, false, target, true, 0f, 1f / 60f);
            float maxRear = 0f, maxSupport = 0f, maxReloadStep = 0f;
            Vector3 previousHand = avatar.LeftHandAnchor.position;
            reload.SetValue(player.Weapon, true);
            for (int frame = 0; frame <= 240; frame++)
            {
                progress.SetValue(player.Weapon, frame / 240f);
                avatar.SetPose(0f, false, false, false, false, target, true, 0f, 1f / 60f);
                maxReloadStep = Mathf.Max(maxReloadStep, Vector3.Distance(previousHand, avatar.LeftHandAnchor.position));
                previousHand = avatar.LeftHandAnchor.position;
                maxRear = Mathf.Max(maxRear, Vector3.Distance(avatar.RightHandAnchor.position, player.Weapon.RearGrip.position));
                if (frame > 168 && frame < 186)
                    Require(Vector3.Distance(avatar.LeftHandAnchor.position, player.Weapon.MagazineInteraction.position) < .20f,
                        "Reload hand does not reach the insertion point");
            }
            Require(maxReloadStep < .075f && maxRear < .015f,
                "Reload hand snaps or the right hand loses its grip: " + maxReloadStep + "/" + maxRear);
            reload.SetValue(player.Weapon, false); progress.SetValue(player.Weapon, 0f);
            for (int frame = 0; frame < 90; frame++)
            {
                avatar.SetPose(0f, false, false, false, false, target, true, 0f, 1f / 60f);
                if (frame > 45) maxSupport = Mathf.Max(maxSupport, Vector3.Distance(avatar.LeftHandAnchor.position, player.Weapon.SupportGrip.position));
            }
            Require(maxSupport < .045f, "Supporting hand does not recover after reload: " + maxSupport);
            avatar.PlayDamageGesture(25f);
            for (int frame = 0; frame < 90; frame++) avatar.SetPose(0f, false, false, false, false, target, true, 0f, 1f / 60f);
            Require(avatar.MotionTransitions.DamageResponse == 0f && Quaternion.Angle(camera, player.Camera.transform.rotation) < .001f,
                "Damage brace leaves a visual offset or shakes the aim camera");
            Require(Vector3.Distance(root, player.transform.position) < .0001f && Vector3.Distance(scale, avatar.transform.localScale) < .0001f,
                "Visual transitions change player root position or original model scale");
            // Existing authored-action regression also exercises cancellation,
            // holding, aiming, throw release and full-body air transitions.
            velocity.SetValue(player, player.transform.forward * 7.2f);
            for (int frame = 0; frame < 90; frame++) avatar.SetPose(1f, true, false, false, false, target, true, 0f, 1f / 60f);
            PlayerActionValidation.Validate(player);
            Debug.Log("PLAYER_UPGRADE_CONTACTS_PASS maxReloadHandPerFrame=" + maxReloadStep.ToString("F4")
                + " maxRearGrip=" + maxRear.ToString("F4") + " maxRecoveredSupport=" + maxSupport.ToString("F4")
                + " reverseLateral=" + maxReverseLateral.ToString("F4"));
        }
    }

    // This complements the isolated action-graph checks above with actual
    // CharacterController movement and rendered Play Mode frames.
    [DefaultExecutionOrder(10000)]
    internal sealed class SixUpgradesPlayerLoopDriver : MonoBehaviour
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private PlayerController player;
        private CharacterController capsule;
        private FieldInfo velocity, vertical;
        private MethodInfo visuals;
        private Vector3 start;
        private int frame, renderedFrames, plantedSamples;
        private float distance, maxGrip, maxJointStep, maxOverwrite;
        private bool hasPose;
        private Transform[] joints;
        private Quaternion[] previousJoints, renderedPose;

        internal void Initialize(PlayerController owner)
        {
            player = owner; capsule = player.GetComponent<CharacterController>();
            velocity = typeof(PlayerController).GetField("horizontalVelocity", Private);
            vertical = typeof(PlayerController).GetField("verticalVelocity", Private);
            visuals = typeof(PlayerController).GetMethod("UpdateVisualAnimation", Private);
            start = new Vector3(1100f, 30.03f, 1100f);
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Player upgrade live movement floor";
            floor.transform.position = start - Vector3.up * .53f;
            floor.transform.localScale = new Vector3(80f, 1f, 80f);
            capsule.enabled = false; player.transform.SetPositionAndRotation(start, Quaternion.identity);
            Physics.SyncTransforms(); capsule.enabled = true;
            velocity.SetValue(player, Vector3.zero); vertical.SetValue(player, -2f);
            typeof(WeaponSystem).GetField("lastShotTime", Private).SetValue(player.Weapon, -100f);
            Time.captureDeltaTime = 1f / 60f;
            joints = new[] { player.Avatar.FootPlacement.Left.Thigh, player.Avatar.FootPlacement.Right.Thigh,
                player.Avatar.FootPlacement.Left.Knee, player.Avatar.FootPlacement.Right.Knee };
            previousJoints = Array.ConvertAll(joints, joint => joint.localRotation);
            renderedPose = new Quaternion[joints.Length];
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += OnRendered;
        }

        private void Update()
        {
            if (player == null) return;
            int state = Mathf.Max(0, (frame - 60) / 72);
            float t = Mathf.Clamp01((frame - 60) % 72 / 71f);
            Vector3 travel = frame < 60 ? Vector3.zero : state == 0 ? Vector3.forward * 7.2f * Mathf.SmoothStep(0f, 1f, t)
                : state == 1 ? Vector3.forward * 7.2f * (1f - Mathf.SmoothStep(0f, 1f, t))
                : state == 2 ? Vector3.left * 4.35f : state == 3 ? Vector3.right * 4.35f
                : state == 4 ? Vector3.back * 4.35f : Vector3.zero;
            // Give direction reversals their real controller acceleration instead
            // of teleporting roots or imposing a fake pose on the rendered feet.
            Vector3 previous = (Vector3)velocity.GetValue(player);
            travel = Vector3.MoveTowards(previous, travel, 34f * Time.deltaTime);
            capsule.Move((travel + Vector3.down * 2f) * Time.deltaTime);
            velocity.SetValue(player, travel); vertical.SetValue(player, -2f);
            typeof(PlayerController).GetProperty("IsRunning").SetValue(player, frame >= 60 && state < 2 && travel.magnitude > 4.35f);
            typeof(PlayerController).GetProperty("IsAiming").SetValue(player, false);
        }

        private void LateUpdate()
        {
            if (player == null) return;
            try
            {
                visuals.Invoke(player, null);
                Vector3 actual = capsule.velocity; actual.y = 0f;
                distance += actual.magnitude * Time.deltaTime;
                for (int i = 0; i < joints.Length; i++)
                {
                    if (frame > 90) maxJointStep = Mathf.Max(maxJointStep, Quaternion.Angle(previousJoints[i], joints[i].localRotation));
                    previousJoints[i] = renderedPose[i] = joints[i].localRotation;
                    if (float.IsNaN(joints[i].localRotation.x)) throw new InvalidOperationException("Non-finite live player joint");
                }
                hasPose = true;
                var feet = player.Avatar.FootPlacement;
                if (frame > 90)
                {
                    maxGrip = Mathf.Max(maxGrip, Vector3.Distance(player.Avatar.LeftHandAnchor.position, player.Weapon.SupportGrip.position));
                    if (feet.Left.Planted || feet.Right.Planted) plantedSamples++;
                }
                if (Application.isBatchMode) player.Camera.Render();
                frame++;
                if (frame < 60 + 6 * 72) return;
                if (distance < 8f || plantedSamples < 100 || maxGrip > .05f || maxJointStep >= 22f || renderedFrames < 200 || maxOverwrite > .01f)
                    throw new InvalidOperationException("Live movement regression distance=" + distance + " contacts=" + plantedSamples
                        + " supportGrip=" + maxGrip + " jointStep=" + maxJointStep + " renders=" + renderedFrames + " overwrite=" + maxOverwrite);
                Debug.Log("PLAYER_UPGRADE_LIVE_PASS physicalDistance=" + distance.ToString("F2") + " supportGrip=" + maxGrip.ToString("F4")
                    + " maxJointStep=" + maxJointStep.ToString("F2") + " plantedFrames=" + plantedSamples + " renderedFrames=" + renderedFrames);
                SixUpgradesPlayerValidation.Finish(true, "SIX_UPGRADES_PLAYER_PASS reloadPath=CONTINUOUS reloadHand=TRACKS_INTERACTIONS"
                    + " reverse=NO_SIDEWAYS_DETOUR inertia=START_BRAKE_STRAFE hitBrace=RECOVERS aimCamera=UNCHANGED"
                    + " roots=UNCHANGED handContacts=PASS cancellation=PASS physicalMovementAndRendering=PASS");
                enabled = false;
            }
            catch (Exception e) { enabled = false; SixUpgradesPlayerValidation.Finish(false, e.ToString()); }
        }

        private void OnRendered(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera)
        {
            if (!hasPose || player == null || camera != player.Camera) return;
            renderedFrames++;
            for (int i = 0; i < joints.Length; i++) maxOverwrite = Mathf.Max(maxOverwrite, Quaternion.Angle(renderedPose[i], joints[i].localRotation));
        }
        private void OnDestroy() { UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= OnRendered; }
    }
}
