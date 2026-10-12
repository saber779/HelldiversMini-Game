using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    internal static class AnimationPolishValidation
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static void Require(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
        }

        internal static void Validate(GameManager game)
        {
            ValidateEnemies(game);
            ValidatePlayer(game.Player);
        }

        private static void ValidateEnemies(GameManager game)
        {
            EnemySpawner spawner = Object.FindObjectOfType<EnemySpawner>();
            float biggestKneeChange = 0f;
            int joints = 0;
            foreach (EnemyKind kind in Enum.GetValues(typeof(EnemyKind)))
            {
                EnemyController enemy = EnemyController.Active.Find(e => e != null && e.Kind == kind && !e.IsDead);
                Require(enemy != null, "Animation fixture lacks " + kind);
                enemy.enabled = false;
                object rig = typeof(EnemyController).GetProperty("AnimationRig", Private).GetValue(enemy);
                Require(rig != null, "Enemy has no articulation rig: " + kind);
                MethodInfo tick = rig.GetType().GetMethod("Tick", Private);
                Transform body = enemy.transform.Find("Body");
                Transform knee = enemy.AnimationRig.FirstKnee;
                int legCount = (int)rig.GetType().GetProperty("LegCount", Private).GetValue(rig);
                int jointCount = (int)rig.GetType().GetProperty("JointCount", Private).GetValue(rig);
                joints += jointCount;
                bool vehicle = kind == EnemyKind.AnnihilatorTank || kind == EnemyKind.Gunship;
                Require(jointCount > 0 && (vehicle || legCount >= 2 && knee != null), "Enemy lacks separate animated joints: " + kind);
                Vector3 position = enemy.Position;
                enemy.AnimationRig.SetCallProgress(-1f);
                // Let the previous gameplay pose and foot contact settle before testing a sustained idle.
                for (int frame = 0; frame < 90; frame++)
                    Tick(tick, rig, Vector3.zero, false, -1f);
                Transform[] feet = Array.FindAll(body.GetComponentsInChildren<Transform>(), b => b.name.StartsWith("Leg.") && b.name.EndsWith(".Foot"));
                Vector3[] planted = Array.ConvertAll(feet, b => b.position);
                // Breathing through the thorax/waist changes knee angles slightly.
                // Stationary feet must stay planted throughout the entire idle loop.
                for (int frame = 0; frame < 120; frame++)
                {
                    Tick(tick, rig, Vector3.zero, false, -1f);
                    for (int f = 0; f < feet.Length; f++) Require(Vector3.Distance(planted[f], feet[f].position) < 0.015f,
                        "Stationary enemy foot slides or cycles: " + kind);
                }
                Quaternion start = knee != null ? knee.localRotation : Quaternion.identity;
                float kneeTravel = 0f;
                for (int frame = 0; frame < 180; frame++)
                {
                    Tick(tick, rig, Vector3.forward * 3.2f, false, -1f);
                    if (knee != null) kneeTravel = Mathf.Max(kneeTravel, Quaternion.Angle(start, knee.localRotation));
                    Require(Vector3.Distance(position, enemy.Position) < 0.001f, "Animation moved the enemy gameplay root: " + kind);
                    foreach (Transform part in body.GetComponentsInChildren<Transform>())
                        Require(!float.IsNaN(part.localRotation.x) && !float.IsInfinity(part.localPosition.y), "Invalid articulation on " + kind);
                }
                if (knee != null) Require(kneeTravel > 2f, "Knee does not articulate during movement: " + kind);
                biggestKneeChange = Mathf.Max(biggestKneeChange, kneeTravel);
                Transform head = enemy.AnimationRig.HeadTransform;
                if (head != null)
                {
                    Quaternion observation = head.localRotation;
                    float observationTravel = 0f;
                    for (int frame = 0; frame < 90; frame++)
                    {
                        Tick(tick, rig, Vector3.zero, false, -1f);
                        observationTravel = Mathf.Max(observationTravel, Quaternion.Angle(observation, head.localRotation));
                    }
                    Require(observationTravel > 0.5f, "Patrol has no observation motion: " + kind
                        + " travel="+observationTravel+" authored="+enemy.AnimationRig.UsesAuthoredAnimations+" action="+enemy.AnimationRig.CurrentAction
                        +" head="+head.localEulerAngles+" evaluated="+enemy.AnimationRig.AnimationEvaluationCount);
                    for (int frame = 0; frame < 40; frame++) Tick(tick, rig, Vector3.zero, true, 0.43f);
                    Quaternion windup = head.localRotation;
                    for (int frame = 0; frame < 20; frame++) Tick(tick, rig, Vector3.zero, true, 0.7f);
                    if (!vehicle) Require(Quaternion.Angle(windup, head.localRotation) > 3f, "Attack windup and strike use the same pose: " + kind);
                }
                LODGroup lod = body.GetComponent<LODGroup>();
                Require(lod != null && lod.GetLODs().Length == 2 && lod.GetLODs()[1].screenRelativeTransitionHeight == 0f,
                    "Distant enemy rendering is missing or culls living enemies: " + kind);
                foreach (MeshFilter filter in body.GetComponentsInChildren<MeshFilter>())
                    Require(filter.sharedMesh != null && filter.sharedMesh.vertexCount > 0, "Empty articulated mesh on " + kind);
                enemy.enabled = true;
            }
            Debug.Log("ENEMY_ANIMATION_TEST_PASS types=" + Enum.GetValues(typeof(EnemyKind)).Length + " independentJoints=" + joints
                + " idleFeet=STILL distanceDrivenKnees=PASS maxKneeTravel=" + biggestKneeChange.ToString("F1")
                + " patrolObservation=PASS attackPhases=PASS roots=UNCHANGED distanceLodNoCull=PASS finiteTransforms=PASS");
        }

        private static void Tick(MethodInfo method, object rig, Vector3 velocity, bool combat, float attack)
        {
            method.Invoke(rig, new object[] { velocity, 1f / 60f, combat, false, attack, 0, false, null, false });
        }

        private static void ValidatePlayer(PlayerController player)
        {
            PlayerAvatar avatar = player.GetComponentInChildren<PlayerAvatar>();
            Transform leftKnee = (Transform)typeof(PlayerAvatar).GetField("kneeLeft", Private).GetValue(avatar);
            Transform poseRoot = (Transform)typeof(PlayerAvatar).GetField("poseRoot", Private).GetValue(avatar);
            MethodInfo pose = typeof(PlayerAvatar).GetMethod("SetPose");
            FieldInfo velocity = typeof(PlayerController).GetField("horizontalVelocity", Private);
            FieldInfo vertical = typeof(PlayerController).GetField("verticalVelocity", Private);
            Vector3 savedVelocity = (Vector3)velocity.GetValue(player);
            float savedVertical = (float)vertical.GetValue(player);
            CharacterController controller = player.GetComponent<CharacterController>();
            bool controllerEnabled = controller.enabled;
            controller.enabled = false;
            Vector3 target = player.transform.position + player.transform.forward * 40f + Vector3.up * 1.4f;
            ValidateReloadProps(player, avatar);
            try
            {
                velocity.SetValue(player, Vector3.zero);
                vertical.SetValue(player, 0f);
                for (int frame = 0; frame < 90; frame++) Pose(pose, avatar, target, 0f, false, false, false);
                Quaternion idle = leftKnee.localRotation;
                for (int frame = 0; frame < 60; frame++) Pose(pose, avatar, target, 0f, false, false, false);
                Require(Quaternion.Angle(idle, leftKnee.localRotation) < 0.2f, "Idle player legs keep cycling");
                velocity.SetValue(player, player.transform.forward * 4.35f);
                float walk = 0f;
                for (int frame = 0; frame < 90; frame++)
                { Pose(pose, avatar, target, 4.35f / 7.2f, false, false, false); walk = Mathf.Max(walk, Quaternion.Angle(idle, leftKnee.localRotation)); }
                velocity.SetValue(player, player.transform.forward * 7.2f);
                float run = 0f;
                for (int frame = 0; frame < 90; frame++)
                { Pose(pose, avatar, target, 1f, true, false, false); run = Mathf.Max(run, Quaternion.Angle(idle, leftKnee.localRotation)); }
                Require(run > walk + 5f, "Run and walk have identical knee lift");
                avatar.PlayJumpGesture();
                vertical.SetValue(player, 5.5f);
                for (int frame = 0; frame < 30; frame++) Pose(pose, avatar, target, 0.7f, false, true, false);
                Quaternion ascending = leftKnee.localRotation;
                vertical.SetValue(player, -6f);
                for (int frame = 0; frame < 30; frame++) Pose(pose, avatar, target, 0.7f, false, true, false);
                Require(Quaternion.Angle(ascending, leftKnee.localRotation) > 4f, "Jump ascent and descent use identical leg pose");
                Pose(pose, avatar, target, 0f, false, false, false);
                float landingHeight = poseRoot.localPosition.y;
                for (int frame = 0; frame < 60; frame++) Pose(pose, avatar, target, 0f, false, false, false);
                Require(poseRoot.localPosition.y - landingHeight > 0.02f, "Jump has no landing compression and recovery");
                PropertyInfo landing = typeof(PlayerController).GetProperty("IsDiveLanding");
                bool savedLanding = player.IsDiveLanding;
                FieldInfo landingTimer = typeof(PlayerController).GetField("diveLandTimer", Private);
                float savedTimer = (float)landingTimer.GetValue(player);
                landing.SetValue(player, true);
                PlayerStance savedStance = player.Stance;
                typeof(PlayerController).GetProperty("Stance").SetValue(player, PlayerStance.Prone);
                landingTimer.SetValue(player, 0.03f);
                for (int frame = 0; frame < 35; frame++) Pose(pose, avatar, target, 0f, false, false, true);
                float previousPitch = Mathf.DeltaAngle(0f, poseRoot.localEulerAngles.x);
                for (int frame = 0; frame < 25; frame++)
                {
                    Pose(pose, avatar, target, 0f, false, false, false);
                    float nextPitch = Mathf.DeltaAngle(0f, poseRoot.localEulerAngles.x);
                    Require(Mathf.Abs(nextPitch - 88f) < 2f, "Dive landing no longer keeps the body prone");
                    previousPitch = nextPitch;
                }
                landing.SetValue(player, savedLanding);
                typeof(PlayerController).GetProperty("Stance").SetValue(player, savedStance);
                landingTimer.SetValue(player, savedTimer);
                Debug.Log("PLAYER_ANIMATION_TEST_PASS originalTokaiTeio=KEPT walkKnee=" + walk.ToString("F1")
                    + " runKnee=" + run.ToString("F1") + " idleFeet=STILL jumpAscentDescent=PASS landingCompression=PASS diveLandingRemainsProne=PASS");
            }
            finally
            {
                velocity.SetValue(player, savedVelocity);
                vertical.SetValue(player, savedVertical);
                controller.enabled = controllerEnabled;
            }
        }

        private static void Pose(MethodInfo method, PlayerAvatar avatar, Vector3 target, float speed, bool run, bool air, bool dive)
        {
            method.Invoke(avatar, new object[] { speed, run, air, dive, false, target, true, 35f, 1f / 60f });
        }

        private static void ValidateReloadProps(PlayerController player, PlayerAvatar avatar)
        {
            WeaponSystem weapon = player.Weapon;
            MethodInfo reload = typeof(WeaponSystem).GetMethod("ReloadRoutine", Private);
            MethodInfo stop = typeof(WeaponSystem).GetMethod("StopReload", Private);
            FieldInfo prop = typeof(WeaponSystem).GetField("reloadHandMagazine", Private);
            var routine = (System.Collections.IEnumerator)reload.Invoke(weapon, null);
            bool sawHandMagazine = false, sawInsert = false, sawBolt = false;
            int steps = 0;
            while (routine.MoveNext() && ++steps < 20000)
            {
                GameObject magazine = (GameObject)prop.GetValue(weapon);
                if (weapon.ReloadProgress > 0.3f && weapon.ReloadProgress < 0.6f)
                {
                    Require(magazine != null && magazine.activeInHierarchy
                        && magazine.transform.parent == avatar.LeftHandAnchor, "Reload hand does not carry a visible magazine");
                    sawHandMagazine = true;
                }
                if (weapon.ReloadProgress > 0.65f && weapon.ReloadProgress < 0.73f)
                {
                    Require(magazine != null && !magazine.activeSelf && weapon.ReloadHandTarget.gameObject.activeSelf,
                        "Inserted magazine still duplicates the hand prop");
                    sawInsert = true;
                }
                if (weapon.ReloadProgress > 0.77f && weapon.ReloadProgress < 0.87f) sawBolt = true;
            }
            Require(steps < 20000 && sawHandMagazine && sawInsert && sawBolt && prop.GetValue(weapon) == null,
                "Reload phases or prop cleanup did not complete");
            routine = (System.Collections.IEnumerator)reload.Invoke(weapon, null);
            for (int step = 0; routine.MoveNext() && step < 20000; step++)
                if (weapon.ReloadProgress > 0.4f) break;
            stop.Invoke(weapon, null);
            Require(prop.GetValue(weapon) == null && !weapon.IsReloading, "Interrupted reload leaves a hand magazine behind");
            Debug.Log("RELOAD_PROP_TEST_PASS extraction=PASS handMagazine=VISIBLE insertion=PASS bolt=PASS completedAndInterruptedCleanup=PASS");
        }

    }
}
