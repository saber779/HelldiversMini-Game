using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class PlayerStanceValidation
    {
        private const string Session = "MiniHelldivers.PlayerStanceValidation";
        private static double started;
        public static void Run()
        {
            PlayerActionAssetSetup.Prepare();
            PlayerActionValidation.ValidateClipQuality();
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            SessionState.SetBool(Session, true); Resume(); EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod] private static void Resume()
        {
            if (!SessionState.GetBool(Session, false)) return;
            started = EditorApplication.timeSinceStartup;
            EditorApplication.update -= Begin; EditorApplication.update += Begin;
        }
        private static void Begin()
        {
            if (EditorApplication.timeSinceStartup - started > 200d) { Finish(false, "Stance validation timed out"); return; }
            if (!EditorApplication.isPlaying) return;
            GameManager game = Object.FindObjectOfType<GameManager>(); if (game == null) return;
            EditorApplication.update -= Begin;
            try
            {
                game.StartMission(1, WeaponType.PrimaryLiberator, game.SelectedSecondary, game.SelectedTactical, MissionFaction.Terminids);
                EnemySpawner spawner = Object.FindObjectOfType<EnemySpawner>(); spawner.StopAllCoroutines(); spawner.enabled = false;
                foreach (EnemyController enemy in Object.FindObjectsOfType<EnemyController>()) Object.DestroyImmediate(enemy.gameObject);
                game.Player.gameObject.AddComponent<PlayerStanceValidationDriver>().Initialize(game, spawner);
            }
            catch (Exception e) { Finish(false, e.ToString()); }
        }
        internal static void Finish(bool ok, string result)
        { SessionState.SetBool(Session, false); if (ok) Debug.Log(result); else Debug.LogError("PLAYER_STANCE_FAIL " + result); EditorApplication.Exit(ok ? 0 : 1); }
    }

    [DefaultExecutionOrder(10000)]
    internal sealed class PlayerStanceValidationDriver : MonoBehaviour
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private PlayerController player;
        private CharacterController capsule;
        private EnemyController enemy;
        private Camera reviewCamera;
        private FieldInfo velocity;
        private MethodInfo visuals, dive;
        private Transform head, pose;
        private Vector3 start;
        private int frame, renderCount, footSamples;
        private float standingHead, crouchHead, proneHead, crouchTravel, crawlTravel, maxGrip, maxJointStep;
        private Quaternion[] previous;
        private Transform[] joints;
        private bool crouchHold, proneHold, finished, sawDiveLanding, reloadedProne, capturedReload;

        internal void Initialize(GameManager game, EnemySpawner spawner)
        {
            player = game.Player; capsule = player.GetComponent<CharacterController>();
            player.enabled = false; player.Weapon.enabled = false; player.Stratagem.enabled = false; game.Hud.enabled = false;
            velocity = typeof(PlayerController).GetField("horizontalVelocity", Private);
            visuals = typeof(PlayerController).GetMethod("UpdateVisualAnimation", Private);
            dive = typeof(PlayerController).GetMethod("UpdateDive", Private);
            head = (Transform)typeof(PlayerAvatar).GetField("head", Private).GetValue(player.Avatar);
            pose = (Transform)typeof(PlayerAvatar).GetField("poseRoot", Private).GetValue(player.Avatar);
            start = new Vector3(1120f, 30.03f, 1130f);
            GameObject floor = Cube("Stance validation floor", new Vector3(1120f, 29.5f, 1130f), new Vector3(100f, 1f, 100f));
            Teleport(start);
            crouchHold = PlayerStanceSettings.CrouchHold; proneHold = PlayerStanceSettings.ProneHold;
            ValidateInputAndSpace();
            enemy = EnemyController.Spawn(spawner.transform, start + Vector3.right * 12f, EnemyKind.Hunter, 1f, .01f, spawner);
            enemy.enabled = false;
            ValidateEnemyBody();
            Teleport(start); player.TrySetStance(PlayerStance.Standing);
            var feet = player.Avatar.FootPlacement;
            joints = new[] { feet.Left.Thigh, feet.Right.Thigh, feet.Left.Knee, feet.Right.Knee, head };
            previous = Array.ConvertAll(joints, joint => joint.localRotation);
            reviewCamera = new GameObject("Stance review camera").AddComponent<Camera>();
            reviewCamera.CopyFrom(player.Camera);
            reviewCamera.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            Time.captureDeltaTime = 1f / 60f;
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += OnRendered;
        }

        private static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
        private static GameObject Cube(string name, Vector3 center, Vector3 scale)
        { GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube); cube.name = name; cube.transform.position = center; cube.transform.localScale = scale; return cube; }
        private void Teleport(Vector3 position)
        { capsule.enabled = false; player.transform.SetPositionAndRotation(position, Quaternion.identity); Physics.SyncTransforms(); capsule.enabled = true; player.MovePlayer(Vector3.down * .04f); }

        private void ValidateInputAndSpace()
        {
            PlayerStanceSettings.CrouchHold = PlayerStanceSettings.ProneHold = false;
            player.UpdateStanceInput(true, true, false, false, false, false);
            Require(player.IsCrouching && Mathf.Abs(capsule.height - PlayerController.CrouchingHeight) < .001f, "C did not crouch");
            player.UpdateStanceInput(false, false, false, false, false, false); Require(player.IsCrouching, "Toggle crouch released unexpectedly");
            player.UpdateStanceInput(true, true, false, false, false, false); Require(player.Stance == PlayerStance.Standing, "Second C did not rise");
            player.UpdateStanceInput(false, false, true, true, false, false); Require(player.IsProne, "X did not go prone");
            player.UpdateStanceInput(false, false, false, false, false, true); Require(player.IsProne, "W alone stood up");
            player.UpdateStanceInput(false, false, false, false, true, false); Require(player.IsProne, "Shift alone stood up");
            player.UpdateStanceInput(false, false, false, false, true, true); Require(player.Stance == PlayerStance.Standing, "Shift W did not rise");
            PlayerStanceSettings.CrouchHold = PlayerStanceSettings.ProneHold = true;
            player.UpdateStanceInput(true, true, false, false, false, false); Require(player.IsCrouching, "Hold C did not crouch");
            player.UpdateStanceInput(false, false, false, false, false, false); Require(player.Stance == PlayerStance.Standing, "Released hold C did not rise");
            player.UpdateStanceInput(false, false, true, true, false, false); Require(player.IsProne, "Hold X did not go prone");
            player.UpdateStanceInput(false, false, false, false, false, false); Require(player.Stance == PlayerStance.Standing, "Released hold X did not rise");
            player.TrySetStance(PlayerStance.Crouching);
            GameObject ceiling = Cube("Stand blocked by low cover", start + Vector3.up * 1.55f, new Vector3(4f, .24f, 4f));
            Physics.SyncTransforms();
            Require(!player.CanSetStance(PlayerStance.Standing) && !player.TrySetStance(PlayerStance.Standing) && player.IsCrouching,
                "Standing capsule pierced low cover");
            player.TrySetStance(PlayerStance.Prone); ceiling.transform.position = start + Vector3.up * .95f; Physics.SyncTransforms();
            Require(!player.TrySetStance(PlayerStance.Crouching), "Prone rose through crawl cover");
            player.UpdateStanceInput(false, false, false, false, true, true); Require(player.IsProne, "Shift W pierced crawl cover");
            Object.DestroyImmediate(ceiling); Physics.SyncTransforms();
            player.UpdateStanceInput(false, false, false, false, true, true); Require(player.Stance == PlayerStance.Standing, "Did not rise after leaving cover");
            PlayerStanceSettings.CrouchHold = PlayerStanceSettings.ProneHold = false;
        }

        private void ValidateEnemyBody()
        {
            CharacterController body = enemy.GetComponent<CharacterController>();
            Vector3 center = enemy.transform.position;
            Teleport(center - Vector3.forward * 6f);
            player.MovePlayer(Vector3.forward * 12f + Vector3.down * .04f);
            float radius = body.radius + capsule.radius;
            Require(player.transform.position.z < center.z && (player.transform.position - center).magnitude >= radius - .05f,
                "High speed move tunneled through living enemy");
            Teleport(center + Vector3.up * (body.height + 1.5f));
            for (int i = 0; i < 120; i++) player.MovePlayer(Vector3.down * .08f);
            Require(capsule.isGrounded && player.transform.position.y < start.y + .08f,
                "Player stayed supported by creature back/head");
            Vector3 offset = player.transform.position - center; offset.y = 0f;
            Require(offset.magnitude >= radius - .05f, "Player overlaps living enemy after landing");
            Require(Physics.GetIgnoreCollision(capsule, body), "Enemy capsule still supplies ground contact");
        }

        private void Update()
        {
            if (finished) return;
            try
            {
                if (frame == 60) player.TrySetStance(PlayerStance.Crouching);
                if (frame == 240) player.TrySetStance(PlayerStance.Prone);
                if (frame == 420)
                {
                    player.TrySetStance(PlayerStance.Standing);
                    typeof(PlayerController).GetMethod("BeginDive", Private).Invoke(player, new object[] { player.transform.forward, true });
                    Require(player.IsDiving, "Live dive did not begin");
                }
                if (frame == 585)
                { Require(!player.IsDiving && player.IsProne && sawDiveLanding, "Completed dive did not remain prone"); }
                if (frame == 620)
                { player.UpdateStanceInput(false, false, false, false, true, true); Require(player.Stance == PlayerStance.Standing, "Dive prone did not rise with Shift W"); }
                if (frame == 680) player.TrySetStance(PlayerStance.Prone);
                if (frame == 720)
                {
                    int[] magazines = (int[])typeof(WeaponSystem).GetField("magazines", Private).GetValue(player.Weapon);
                    magazines[(int)WeaponType.PrimaryLiberator] = 1;
                    typeof(WeaponSystem).GetMethod("TryReload", Private).Invoke(player.Weapon, null);
                    Require(player.Weapon.IsReloading, "Real prone reload did not begin");
                }
                if (frame >= 720) typeof(WeaponSystem).GetMethod("UpdateWeaponAnimation", Private).Invoke(player.Weapon, null);
                Vector3 travel = frame >= 120 && frame < 240 ? (frame < 180 ? Vector3.forward : Vector3.left) * 2.3f
                    : frame >= 300 && frame < 420 ? (frame < 360 ? Vector3.forward : Vector3.right) * 1.25f
                    : frame >= 585 && frame < 620 ? Vector3.forward * 1.25f : Vector3.zero;
                if (player.IsDiving)
                { dive.Invoke(player, null); sawDiveLanding |= player.IsDiveLanding; }
                else player.MovePlayer((travel + Vector3.down * 2f) * Time.deltaTime);
                if (!player.IsDiving) velocity.SetValue(player, travel);
                typeof(PlayerController).GetProperty("IsAiming").SetValue(player, frame >= 360 && frame < 420);
                if (frame >= 120 && frame < 240) crouchTravel += new Vector2(capsule.velocity.x, capsule.velocity.z).magnitude * Time.deltaTime;
                if (frame >= 300 && frame < 420) crawlTravel += new Vector2(capsule.velocity.x, capsule.velocity.z).magnitude * Time.deltaTime;
                float cameraHeight = player.IsProne ? .58f : player.IsCrouching ? 1.1f : 1.55f;
                player.Camera.transform.SetPositionAndRotation(player.transform.position + Vector3.up * cameraHeight - Vector3.forward * 2.6f,
                    Quaternion.identity);
                reviewCamera.transform.position = player.transform.position + new Vector3(-2.6f, 1.1f, -2.5f);
                reviewCamera.transform.LookAt(player.transform.position + Vector3.up * .7f);
            }
            catch (Exception e) { Fail(e); }
        }

        private void LateUpdate()
        {
            if (finished) return;
            try
            {
                visuals.Invoke(player, null);
                for (int i = 0; i < joints.Length; i++)
                {
                    Require(!float.IsNaN(joints[i].localRotation.x), "Non-finite stance bone");
                    if (frame > 60) maxJointStep = Mathf.Max(maxJointStep, Quaternion.Angle(previous[i], joints[i].localRotation));
                    previous[i] = joints[i].localRotation;
                }
                if (frame == 59) standingHead = head.position.y - player.transform.position.y;
                if (frame == 119) { crouchHead = head.position.y - player.transform.position.y; Capture("CrouchIdle"); }
                if (frame == 179) Capture("CrouchWalk");
                if (frame == 299)
                {
                    proneHead = head.position.y - player.transform.position.y; Capture("ProneIdle");
                    foreach (string boneName in new[] { "chest", "neck", "head", "armLeft", "armRight", "elbowLeft", "elbowRight", "wristLeft", "wristRight" })
                    {
                        Transform joint = (Transform)typeof(PlayerAvatar).GetField(boneName, Private).GetValue(player.Avatar);
                        Debug.Log("PRONE_JOINT " + boneName + " local=" + player.transform.InverseTransformPoint(joint.position));
                    }
                    Debug.Log("PRONE_WEAPON mount=" + player.transform.InverseTransformPoint(player.WeaponMount.position));
                }
                if (frame == 359) Capture("ProneCrawl");
                if (frame == 410) Capture("ProneAim");
                if (frame == 600) Capture("DiveRemainsProne");
                if (frame >= 120 && frame < 240 && (player.Avatar.FootPlacement.Left.Planted || player.Avatar.FootPlacement.Right.Planted)) footSamples++;
                if (frame > 290 && frame < 420 || frame >= 620 && frame < 680) maxGrip = Mathf.Max(maxGrip,
                    Vector3.Distance(player.Avatar.LeftHandAnchor.position, player.Weapon.SupportGrip.position));
                if (frame >= 720)
                {
                    Require(player.IsProne && head.position.y - player.transform.position.y > .35f,
                        "Prone reload upper-body overlay folded the head into the floor");
                    if (!capturedReload && player.Weapon.ReloadProgress > .5f)
                    { Capture("ProneReload"); capturedReload = true; }
                    if (frame > 820 && !player.Weapon.IsReloading)
                        reloadedProne |= player.Weapon.MagazineAmmo > 1;
                }
                if (Application.isBatchMode) player.Camera.Render();
                frame++;
                if (frame < 1030) return;
                Require(crouchHead < standingHead - .20f && proneHead < .85f, "Stance changed capsule but actual head remained upright: " + standingHead + "/" + crouchHead + "/" + proneHead);
                Require(crouchTravel > 3f && crawlTravel > 1.5f && crawlTravel < crouchTravel, "Live stance locomotion speed did not change");
                Require(footSamples > 30 && maxGrip < .16f, "Stance foot/weapon contacts failed footSamples=" + footSamples + " grip=" + maxGrip);
                Require(renderCount > 500 && maxJointStep < 35f, "Stance animation snap/renderer failure step=" + maxJointStep + " renders=" + renderCount);
                Require(reloadedProne && capturedReload, "Real prone reload did not complete/render");
                Restore(); finished = true;
                PlayerStanceValidation.Finish(true, "PLAYER_STANCE_PASS originalTokaiTeio=KEPT authoredStanceActions=11 holdToggle=PERSISTED"
                    + " crouchProneHead=" + crouchHead.ToString("F3") + "/" + proneHead.ToString("F3")
                    + " actualMovement=" + crouchTravel.ToString("F2") + "/" + crawlTravel.ToString("F2")
                    + " diveRemainsProne=PASS shiftW=PASS upperClearance=PASS enemyNoSupport=PASS planarBlocking=PASS proneReload=PASS"
                    + " maxGrip=" + maxGrip.ToString("F3") + " maxJointStep=" + maxJointStep.ToString("F2") + " renderedFrames=" + renderCount);
            }
            catch (Exception e) { Fail(e); }
        }

        private void Capture(string name)
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Art/Player/Previews/Stances")); Directory.CreateDirectory(folder);
            var texture = new RenderTexture(800, 600, 24); RenderTexture old = reviewCamera.targetTexture, active = RenderTexture.active;
            var bitmap = new Texture2D(800, 600, TextureFormat.RGB24, false);
            try
            { reviewCamera.targetTexture = texture; reviewCamera.Render(); RenderTexture.active = texture; bitmap.ReadPixels(new Rect(0, 0, 800, 600), 0, 0); bitmap.Apply(); File.WriteAllBytes(Path.Combine(folder, name + ".png"), bitmap.EncodeToPNG()); }
            finally { reviewCamera.targetTexture = old; RenderTexture.active = active; Object.Destroy(texture); Object.Destroy(bitmap); }
        }
        private void OnRendered(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera) { if (camera == player.Camera) renderCount++; }
        private void Restore() { PlayerStanceSettings.CrouchHold = crouchHold; PlayerStanceSettings.ProneHold = proneHold; }
        private void Fail(Exception e) { if (finished) return; finished = true; Restore(); PlayerStanceValidation.Finish(false, e.ToString()); }
        private void OnDestroy() { UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= OnRendered; if (player != null) Restore(); if (reviewCamera != null) Object.Destroy(reviewCamera.gameObject); }
    }
}
