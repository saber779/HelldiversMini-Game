using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class PlayerLocomotionValidation
    {
        private const string Key = "MiniHelldivers.PlayerLocomotion";
        public static void Run() { Start(false); }
        public static void RunTransitions() { Start(true); }
        private static void Start(bool transitionsOnly)
        {
            PlayerActionAssetSetup.Prepare();
            PlayerActionValidation.ValidateClipQuality();
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            SessionState.SetBool(Key + ".TransitionsOnly", transitionsOnly);
            SessionState.SetBool(Key, true); Resume(); EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod] private static void Resume()
        { if (SessionState.GetBool(Key, false)) { EditorApplication.update -= Begin; EditorApplication.update += Begin; } }
        private static void Begin()
        {
            if (!EditorApplication.isPlaying) return;
            GameManager game = Object.FindObjectOfType<GameManager>(); if (game == null) return;
            EditorApplication.update -= Begin;
            try
            {
                game.StartMission(1, WeaponType.PrimaryLiberator, game.SelectedSecondary, game.SelectedTactical, MissionFaction.Terminids);
                EnemySpawner spawner = Object.FindObjectOfType<EnemySpawner>(); spawner.StopAllCoroutines(); spawner.enabled = false;
                foreach (EnemyController enemy in Object.FindObjectsOfType<EnemyController>()) Object.DestroyImmediate(enemy.gameObject);
                game.Hud.enabled = false; game.Player.Weapon.enabled = false; game.Player.Stratagem.enabled = false;
                game.gameObject.AddComponent<PlayerLocomotionDriver>().Initialize(game.Player, SessionState.GetBool(Key + ".TransitionsOnly", false));
            }
            catch (Exception e) { Finish(false, e.ToString()); }
        }
        internal static void Finish(bool ok, string result)
        { SessionState.SetBool(Key, false); if (ok) Debug.Log(result); else Debug.LogError("LOCOMOTION_FAIL " + result); EditorApplication.Exit(ok ? 0 : 1); }
    }

    [DefaultExecutionOrder(10000)]
    internal sealed class PlayerLocomotionDriver : MonoBehaviour
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private sealed class Scenario
        {
            internal string Name;
            internal Vector3 Start, Velocity;
            internal float Heading, Water;
            internal bool Running;
            internal int Frames;
            internal int Pattern;
        }
        private sealed class Shoe
        {
            internal SkinnedMeshRenderer Skin;
            internal Vector3[] Vertices;
            internal BoneWeight[] Weights;
            internal Matrix4x4[] Bind, Matrices;
            internal readonly List<int> Left = new List<int>(), Right = new List<int>();
        }
        private PlayerController player;
        private CharacterController capsule;
        private readonly List<Scenario> scenarios = new List<Scenario>();
        private readonly List<Shoe> shoes = new List<Shoe>();
        private readonly List<float> contactErrors = new List<float>();
        private readonly RaycastHit[] groundHits = new RaycastHit[16];
        private int scenarioIndex, frame, totalFrames, contactSamples;
        private float maximumBend, armRange, maximumGrip, maximumSlip, actualDistance;
        private Transform[] joints;
        private Quaternion[] previousJoints;
        private float maximumJointStep;
        private float maximumDirectionError;
        private Vector3 testVelocity;
        private Vector3 previousRoot;
        private float traveledDistance;
        private float minimumStrafeGap;
        private string maximumJoint;
        private Vector3 start, firstHand, previousLeft, previousRight, leftAnchor, rightAnchor;
        private bool leftContact, rightContact;
        private string folder;

        internal void Initialize(PlayerController owner, bool transitionsOnly)
        {
            player = owner; capsule = player.GetComponent<CharacterController>();
            Time.captureDeltaTime = 1f / 60f; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Art", "Player", "Previews", "Locomotion"));
            Directory.CreateDirectory(folder);
            Cube("Flat locomotion floor", new Vector3(1130f, 29.5f, 1160f), new Vector3(260f, 1f, 260f), Quaternion.identity);
            Cube("Uphill locomotion ramp", new Vector3(1190f, 36f, 1140f), new Vector3(18f, .4f, 70f), Quaternion.Euler(-10f, 0f, 0f));
            for (int i = 1; i < 15; i++)
                Cube("Low uneven step " + i, new Vector3(1230f, 30f + i * .055f, 1104f + i * 1.5f),
                    new Vector3(12f, i * .11f, 1.5f), Quaternion.identity);
            scenarios.Add(new Scenario { Name = "FlatRun", Start = new Vector3(1100f, 30f, 1100f), Velocity = Vector3.forward * 7.2f, Running = true, Frames = 240 });
            scenarios.Add(new Scenario { Name = "FlatWalk", Start = new Vector3(1140f, 30f, 1100f), Velocity = Vector3.forward * 4.35f, Frames = 240 });
            scenarios.Add(new Scenario { Name = "Uphill", Start = new Vector3(1190f, 40f, 1110f), Velocity = Vector3.forward * 4.35f, Frames = 240 });
            scenarios.Add(new Scenario { Name = "Downhill", Start = new Vector3(1190f, 44f, 1165f), Velocity = Vector3.back * 4.35f, Heading = 180f, Frames = 240 });
            scenarios.Add(new Scenario { Name = "UnevenSteps", Start = new Vector3(1230f, 34f, 1104f), Velocity = Vector3.forward * 4.35f, Frames = 300 });
            scenarios.Add(new Scenario { Name = "Strafe", Start = new Vector3(1100f, 30f, 1200f), Velocity = Vector3.right * 4.35f, Frames = 240 });
            scenarios.Add(new Scenario { Name = "StrafeLeft", Start = new Vector3(1140f, 30f, 1200f), Velocity = Vector3.left * 4.35f, Frames = 240 });
            scenarios.Add(new Scenario { Name = "StrafeRunRight", Start = new Vector3(1100f, 30f, 1200f), Velocity = Vector3.right * 7.2f, Running = true, Frames = 240 });
            scenarios.Add(new Scenario { Name = "StrafeRunLeft", Start = new Vector3(1140f, 30f, 1200f), Velocity = Vector3.left * 7.2f, Running = true, Frames = 240 });
            scenarios.Add(new Scenario { Name = "Backward", Start = new Vector3(1140f, 30f, 1200f), Velocity = Vector3.back * 4.35f, Frames = 240 });
            float resistance = PlayerController.WaterMovementMultiplier(1f);
            Require(resistance < .75f && PlayerController.WaterMovementMultiplier(0f) == 1f
                && PlayerController.WaterMovementMultiplier(PlayerController.SafeWadingDepth) <= .53f, "Wading speed does not depend on actual depth");
            scenarios.Add(new Scenario { Name = "Wading", Start = new Vector3(1100f, 30f, 1240f), Velocity = Vector3.forward * 4.35f * resistance, Water = 1f, Frames = 240 });
            scenarios.Add(new Scenario { Name = "IdleSlope", Start = new Vector3(1190f, 40f, 1140f), Frames = 180 });
            if (transitionsOnly) scenarios.Clear();
            scenarios.Add(new Scenario { Name = "StrafeReversal", Start = new Vector3(1100f, 30f, 1200f), Running = true, Frames = 420, Pattern = 1 });
            scenarios.Add(new Scenario { Name = "TurningWalk", Start = new Vector3(1140f, 30f, 1200f), Velocity = Vector3.forward * 4.35f, Frames = 420, Pattern = 2 });
            scenarios.Add(new Scenario { Name = "CrouchStand", Start = new Vector3(1100f, 30f, 1200f), Frames = 420, Pattern = 3 });
            scenarios.Add(new Scenario { Name = "ProneStand", Start = new Vector3(1140f, 30f, 1200f), Frames = 420, Pattern = 4 });
            scenarios.Add(new Scenario { Name = "UphillRun", Start = new Vector3(1190f, 40f, 1110f), Velocity = Vector3.forward * 7.2f, Running = true, Frames = 240 });
            scenarios.Add(new Scenario { Name = "DownhillRun", Start = new Vector3(1190f, 44f, 1165f), Velocity = Vector3.back * 7.2f, Heading = 180f, Running = true, Frames = 240 });
            CaptureShoeIndices(); BeginScenario();
            var placement = player.Avatar.FootPlacement;
            joints = new[] { placement.Left.Thigh, placement.Right.Thigh, placement.Left.Knee, placement.Right.Knee };
            previousJoints = Array.ConvertAll(joints, joint => joint.localRotation);
            Debug.Log("FOOT_CALIBRATION leftHeelMeters=" + Vector3.Scale(placement.Left.Heel, placement.Left.Ankle.lossyScale)
                + " leftToeMeters=" + Vector3.Scale(placement.Left.Toe, placement.Left.Ankle.lossyScale)
                + " legLength=" + (Vector3.Distance(placement.Left.Thigh.position, placement.Left.Knee.position)
                    + Vector3.Distance(placement.Left.Knee.position, placement.Left.Ankle.position)));
        }
        private static void Cube(string name, Vector3 center, Vector3 size, Quaternion rotation)
        { var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = name; floor.transform.SetPositionAndRotation(center, rotation); floor.transform.localScale = size; }
        private static void Require(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
        private void CaptureShoeIndices()
        {
            var feet = player.Avatar.FootPlacement;
            foreach (var skin in player.Avatar.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var shoe = new Shoe { Skin = skin, Vertices = skin.sharedMesh.vertices, Weights = skin.sharedMesh.boneWeights,
                    Bind = skin.sharedMesh.bindposes, Matrices = new Matrix4x4[skin.bones.Length] };
                var weights = shoe.Weights; var bones = skin.bones;
                for (int i = 0; i < weights.Length; i++)
                {
                    if (Influence(weights[i], bones, feet.Left.Ankle) > .6f) shoe.Left.Add(i);
                    if (Influence(weights[i], bones, feet.Right.Ankle) > .6f) shoe.Right.Add(i);
                }
                if (shoe.Left.Count + shoe.Right.Count > 0) shoes.Add(shoe);
            }
            Require(shoes.Count > 0, "No original shoe skin found for independent ground verification");
        }
        private static float Influence(BoneWeight w, Transform[] bones, Transform foot)
        {
            return Weight(w.boneIndex0, w.weight0, bones, foot) + Weight(w.boneIndex1, w.weight1, bones, foot)
                + Weight(w.boneIndex2, w.weight2, bones, foot) + Weight(w.boneIndex3, w.weight3, bones, foot);
        }
        private static float Weight(int index, float weight, Transform[] bones, Transform foot)
        { return index < bones.Length && (bones[index] == foot || bones[index].IsChildOf(foot)) ? weight : 0f; }

        private void BeginScenario()
        {
            var test = scenarios[scenarioIndex];
            capsule.enabled = false;
            player.transform.SetPositionAndRotation(test.Start, Quaternion.Euler(0f, test.Heading, 0f));
            Physics.SyncTransforms();
            var point = test.Start; point.y = GroundHeight(test.Start) + .035f;
            player.transform.position = point; capsule.enabled = true;
            frame = contactSamples = 0; maximumBend = armRange = maximumGrip = maximumSlip = actualDistance = 0f;
            contactErrors.Clear(); leftContact = rightContact = false; start = point;
            maximumJointStep = 0f; maximumJoint = "";
            minimumStrafeGap = float.MaxValue;
            maximumDirectionError = 0f; testVelocity = test.Velocity;
            previousRoot = point; traveledDistance = 0f;
            player.TrySetStance(PlayerStance.Standing);
            player.Avatar.FootPlacement.Reset(1f);
        }
        private float GroundHeight(Vector3 point)
        {
            point.y += 12f; int count = Physics.RaycastNonAlloc(point, Vector3.down, groundHits, 30f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            for (int i = 0; i < count; i++)
                if (!groundHits[i].collider.transform.IsChildOf(player.transform)) best = Mathf.Max(best, groundHits[i].point.y);
            Require(best > float.MinValue, "Test floor not found"); return best;
        }
        private void Update()
        {
            if (player == null || scenarioIndex >= scenarios.Count) return;
            try
            {
                var test = scenarios[scenarioIndex];
                if (test.Pattern == 1)
                    testVelocity = Vector3.MoveTowards(testVelocity, (frame / 100 % 2 == 0 ? Vector3.right : Vector3.left) * 7.2f, 34f * Time.deltaTime);
                if (test.Pattern == 2 && frame >= 90 && frame < 330)
                    player.transform.Rotate(0f, 100f * Time.deltaTime, 0f);
                if (test.Pattern == 3 || test.Pattern == 4)
                {
                    PlayerStance low = test.Pattern == 3 ? PlayerStance.Crouching : PlayerStance.Prone;
                    if (frame == 100 || frame == 280) Require(player.TrySetStance(low), "Could not lower stance");
                    if (frame == 190 || frame == 370) Require(player.TrySetStance(PlayerStance.Standing), "Could not rise from stance");
                    float speed = player.IsProne ? 1.25f : player.IsCrouching ? 2.3f : 4.35f;
                    testVelocity = Vector3.MoveTowards(testVelocity, Vector3.forward * speed, 34f * Time.deltaTime);
                }
                capsule.Move((testVelocity + Vector3.down * 3f) * Time.deltaTime);
                typeof(PlayerController).GetField("horizontalVelocity", Private).SetValue(player, testVelocity);
                typeof(PlayerController).GetField("verticalVelocity", Private).SetValue(player, -2f);
                typeof(PlayerController).GetProperty("IsRunning").SetValue(player, test.Running);
                typeof(PlayerController).GetProperty("WaterImmersionDepth").SetValue(player, test.Water);
                typeof(PlayerController).GetProperty("IsAiming").SetValue(player, false);
                typeof(WeaponSystem).GetMethod("UpdateWeaponAnimation", Private).Invoke(player.Weapon, null);
            }
            catch (Exception e) { PlayerLocomotionValidation.Finish(false, e.ToString()); enabled = false; }
        }
        private void LateUpdate()
        {
            if (player == null || scenarioIndex >= scenarios.Count) return;
            try
            {
                frame++; totalFrames++;
                traveledDistance += Vector3.Distance(previousRoot, player.transform.position); previousRoot = player.transform.position;
                var feet = player.Avatar.FootPlacement;
                if (scenarios[scenarioIndex].Pattern == 2 && frame > 110 && frame < 320)
                {
                    Vector3 renderedDirection = (Vector3)typeof(PlayerAvatar).GetField("smoothedMovementDirection", Private).GetValue(player.Avatar);
                    maximumDirectionError = Mathf.Max(maximumDirectionError,
                        Vector3.Angle(renderedDirection, player.transform.InverseTransformDirection(testVelocity)));
                }
                for (int i = 0; i < joints.Length; i++)
                {
                    float step = Quaternion.Angle(previousJoints[i], joints[i].localRotation);
                    if (frame > 60 && step > maximumJointStep)
                    {
                        maximumJointStep = step; maximumJoint = joints[i].name;
                        if (step > 22f) Debug.Log("LOCOMOTION_STEP_DETAIL scenario=" + scenarios[scenarioIndex].Name
                            + " frame=" + frame + " joint=" + maximumJoint + " step=" + step
                            + " leftPhase=" + feet.Left.PreviousPhase + " rightPhase=" + feet.Right.PreviousPhase
                            + " pelvis=" + feet.PelvisOffset + " stride=" + feet.StrideMultiplier
                            + " thigh=" + player.transform.InverseTransformPoint((i % 2 == 0 ? feet.Left : feet.Right).Thigh.position)
                            + " target=" + player.transform.InverseTransformPoint((i % 2 == 0 ? feet.Left : feet.Right).Target));
                    }
                    previousJoints[i] = joints[i].localRotation;
                }
                Vector3 hand = player.transform.InverseTransformPoint(player.Avatar.RightHandAnchor.position);
                if (frame == 60) firstHand = hand;
                if (frame > 60)
                {
                    armRange = Mathf.Max(armRange, Vector3.Distance(firstHand, hand));
                    maximumBend = Mathf.Max(maximumBend, Bend(feet.Left), Bend(feet.Right));
                    maximumGrip = Mathf.Max(maximumGrip, Vector3.Distance(player.Avatar.LeftHandAnchor.position, player.Weapon.SupportGrip.position));
                    if (scenarios[scenarioIndex].Name.StartsWith("Strafe", StringComparison.Ordinal))
                        minimumStrafeGap = Mathf.Min(minimumStrafeGap,
                            Vector3.Dot(feet.Right.Ankle.position - feet.Left.Ankle.position, player.transform.right));
                    CheckSlip(feet.Left, ref leftContact, ref previousLeft, ref leftAnchor);
                    CheckSlip(feet.Right, ref rightContact, ref previousRight, ref rightAnchor);
                    // Sample densely enough to see short running contacts;
                    // six-frame sampling aliases with a fast sideways gait.
                    if (frame % 2 == 0) MeasureSkin(feet);
                }
                if (frame == 95 || frame == 103 || frame == 111) Capture(scenarios[scenarioIndex].Name + "_" + frame);
                if (scenarios[scenarioIndex].Pattern != 0 && (frame == 135 || frame == 215 || frame == 335))
                    Capture(scenarios[scenarioIndex].Name + "_" + frame);
                if (Application.isBatchMode) player.Camera.Render();
                // The real controller runs before this driver. Clear synthetic intent
                // after sampling so its next Update does not move the test twice.
                typeof(PlayerController).GetField("horizontalVelocity", Private).SetValue(player, Vector3.zero);
                if (frame < scenarios[scenarioIndex].Frames) return;
                FinishScenario();
                scenarioIndex++;
                if (scenarioIndex < scenarios.Count) { BeginScenario(); return; }
                PlayerLocomotionValidation.Finish(true, "PLAYER_LOCOMOTION_PASS scenarios=" + scenarios.Count + " actualFrames=" + totalFrames
                    + " originalShoeSkinGround=PASS stanceLock=PASS kneeFlex=PASS carryArmSwing=PASS slopesSteps=PASS wading=DEPTH_BASED");
                enabled = false;
            }
            catch (Exception e) { PlayerLocomotionValidation.Finish(false, e.ToString()); enabled = false; }
        }
        private static float Bend(PlayerFootPlacement.Foot foot)
        { return 180f - Vector3.Angle(foot.Thigh.position - foot.Knee.position, foot.Ankle.position - foot.Knee.position); }
        private void CheckSlip(PlayerFootPlacement.Foot foot, ref bool previousContact, ref Vector3 previous, ref Vector3 anchor)
        {
            bool contact = foot.Grounded && foot.Planted && foot.Weight > .98f;
            if (contact && previousContact && (anchor - foot.Anchor).sqrMagnitude < .000001f)
            {
                Vector3 delta = foot.Sole - previous; delta.y = 0f;
                if (delta.magnitude > maximumSlip && delta.magnitude > .035f)
                    Debug.Log("FOOT_SLIP_DETAIL scenario=" + scenarios[scenarioIndex].Name + " frame=" + frame
                        + " phase=" + foot.PreviousPhase + " weight=" + foot.Weight + " slip=" + delta.magnitude
                        + " solveError=" + Vector3.Distance(foot.Ankle.position, foot.Target)
                        + " localTarget=" + player.transform.InverseTransformPoint(foot.Target)
                        + " pelvis=" + player.Avatar.FootPlacement.PelvisOffset);
                maximumSlip = Mathf.Max(maximumSlip, delta.magnitude);
            }
            previousContact = contact; previous = foot.Sole; anchor = foot.Anchor;
        }
        private void MeasureSkin(PlayerFootPlacement feet)
        {
            float left = float.MaxValue, right = float.MaxValue;
            foreach (Shoe shoe in shoes)
            {
                Transform[] bones = shoe.Skin.bones;
                for (int i = 0; i < bones.Length; i++) shoe.Matrices[i] = bones[i].localToWorldMatrix * shoe.Bind[i];
                foreach (int index in shoe.Left)
                    left = Mathf.Min(left, Vector3.Dot(SkinPoint(shoe, index) - feet.Left.GroundPoint, feet.Left.Normal));
                foreach (int index in shoe.Right)
                    right = Mathf.Min(right, Vector3.Dot(SkinPoint(shoe, index) - feet.Right.GroundPoint, feet.Right.Normal));
            }
            if (feet.Left.Grounded && feet.Left.Planted && feet.Left.Weight > .98f) { contactErrors.Add(left); contactSamples++; }
            if (feet.Right.Grounded && feet.Right.Planted && feet.Right.Weight > .98f) { contactErrors.Add(right); contactSamples++; }
        }
        private static Vector3 SkinPoint(Shoe shoe, int index)
        {
            BoneWeight w = shoe.Weights[index]; Vector3 v = shoe.Vertices[index];
            return shoe.Matrices[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0 + shoe.Matrices[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1
                + shoe.Matrices[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2 + shoe.Matrices[w.boneIndex3].MultiplyPoint3x4(v) * w.weight3;
        }
        private void FinishScenario()
        {
            var test = scenarios[scenarioIndex];
            Require(contactSamples > 10, test.Name + " has too few physical ground contacts: " + contactSamples);
            contactErrors.Sort(); float low = contactErrors[0], high = contactErrors[contactErrors.Count - 1];
            actualDistance = Vector3.Distance(start, player.transform.position);
            Debug.Log("LOCOMOTION_MEASURE scenario=" + test.Name + " contacts=" + contactSamples + " shoeMin=" + low.ToString("F4")
                + " shoeMax=" + high.ToString("F4") + " plantedSlipPerFrame=" + maximumSlip.ToString("F4")
                + " kneeFlex=" + maximumBend.ToString("F1") + " carryHandRange=" + armRange.ToString("F4") + " grip=" + maximumGrip.ToString("F4")
                + " actualDistance=" + actualDistance.ToString("F2") + " pelvis=" + player.Avatar.FootPlacement.PelvisOffset.ToString("F3"));
            Debug.Log("LOCOMOTION_DIRECTION scenario=" + test.Name + " error=" + maximumDirectionError);
            Debug.Log("LOCOMOTION_JOINT_STEP scenario=" + test.Name + " joint=" + maximumJoint + " step=" + maximumJointStep);
            var foot = player.Avatar.FootPlacement.Left;
            Debug.Log("FOOT_CONTACT_DETAIL root=" + player.transform.position + " ankle=" + foot.Ankle.position
                + " target=" + foot.Target + " sole=" + foot.Sole + " ground=" + foot.GroundPoint + " phase=" + foot.PreviousPhase);
            Require(low > -.035f && high < .065f, test.Name + " actual shoe skin intersects/floats above ground: " + low + "/" + high);
            Require(maximumSlip < .035f, test.Name + " planted shoe slides: " + maximumSlip);
            Require(maximumGrip < (test.Pattern == 3 || test.Pattern == 4 ? .16f : .04f), test.Name + " supporting hand leaves gun: " + maximumGrip);
            Require(maximumJointStep < 22f, test.Name + " rendered leg snaps at " + maximumJoint + ": " + maximumJointStep);
            if (test.Name.StartsWith("Strafe", StringComparison.Ordinal))
            {
                Require(minimumStrafeGap > .08f, test.Name + " feet cross during lateral movement: " + minimumStrafeGap);
                Debug.Log("STRAFE_CONTACT_PASS scenario="+test.Name+" minFootSeparation="+minimumStrafeGap);
            }
            if (test.Name == "FlatRun") Require(maximumBend > 65f && armRange > .05f, "Run has no clear knee flex/arm motion");
            if (test.Pattern == 2) Require(maximumDirectionError < 4f, "Turning body corrupts world movement direction: " + maximumDirectionError);
            if (test.Name == "Wading") Require(actualDistance < 4.35f * test.Frames / 60f * .8f, "Wading has dry-land movement speed");
            if (test.Name != "IdleSlope") Require(traveledDistance > 3f, test.Name + " movement is stuck");
        }
        private void Capture(string name)
        {
            Camera camera = new GameObject("Locomotion detail camera").AddComponent<Camera>();
            camera.gameObject.AddComponent<UniversalAdditionalCameraData>(); camera.enabled = false; camera.fieldOfView = 42f;
            camera.transform.position = player.transform.position + player.transform.TransformDirection(new Vector3(-2.3f, 1.1f, 2.8f));
            camera.transform.LookAt(player.transform.position + Vector3.up * .85f);
            var target = new RenderTexture(900, 720, 24); var texture = new Texture2D(900, 720, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            try { camera.targetTexture = target; camera.Render(); RenderTexture.active = target; texture.ReadPixels(new Rect(0, 0, 900, 720), 0, 0); texture.Apply(); File.WriteAllBytes(Path.Combine(folder, name + ".png"), texture.EncodeToPNG()); }
            finally { RenderTexture.active = previous; Object.DestroyImmediate(texture); Object.DestroyImmediate(target); Object.DestroyImmediate(camera.gameObject); }
        }
    }
}
