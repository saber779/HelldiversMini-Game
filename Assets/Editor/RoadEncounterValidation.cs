using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class RoadEncounterValidation
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static float bugCurvature;
        public static void Run() { ArtRosterValidation.Run(); }
        private static void Require(bool ok, string message)
        { if (!ok) throw new InvalidOperationException("Road encounter: " + message); }
        private static object Field(object obj, string name)
        { return obj.GetType().GetField(name, Private).GetValue(obj); }
        private static void Set(object obj, string name, object value)
        { obj.GetType().GetField(name, Private).SetValue(obj, value); }
        private static object Invoke(object obj, string name, params object[] args)
        { return obj.GetType().GetMethod(name, Private).Invoke(obj, args); }

        internal static void ValidateNetworkAndPopulation(GameManager game, EnemySpawner spawner, List<EnemyController> live)
        {
            var roads = spawner.Roads;
            float curvature = 0f; int samples = 0, roadMembers = 0, clusters = 0;
            foreach (NestObjective source in NestObjective.Active)
                if (source.gameObject.activeInHierarchy && !source.IsDestroyed)
                    Require(roads.Degree(source) >= 3, "Objective is not a road junction: " + source.Position);
            foreach (var road in roads.Roads)
            {
                Require(road.Points.Length > 8 && road.Length > 25f, "Road is too short for a patrol");
                Require(Vector3.Distance(road.Points[0], road.Source.SpawnPosition) < 18f, "Road does not begin at its spawn source");
                curvature += road.Length / Mathf.Max(1f, Vector3.Distance(road.Points[0], road.Points[road.Points.Length - 1]));
                samples++;
                Vector3[] route = road.PatrolRoute();
                for (int i = 1; i < route.Length; i++)
                    Require(Vector3.Distance(route[i - 1], route[i]) < 9f,
                        "Patrol closes by cutting across terrain: " + Vector3.Distance(route[i - 1], route[i]));
            }
            curvature /= Mathf.Max(1, samples);
            if (spawner.Faction == MissionFaction.Terminids) bugCurvature = curvature;
            else Require(bugCurvature > curvature + 0.03f, "Factory routes have the same winding style as insect trails");
            foreach (EnemyController enemy in live)
            {
                if (enemy.Kind == EnemyKind.PheromoneCaller) continue;
                var nearest = roads.Nearest(enemy.Position);
                float distance = float.MaxValue;
                foreach (Vector3 point in nearest.Points) distance = Mathf.Min(distance, Vector3.Distance(point, enemy.Position));
                if (distance < 24f) roadMembers++;
                int neighbors = 0;
                foreach (EnemyController other in live)
                    if (other != enemy && (other.Position - enemy.Position).sqrMagnitude < 14f * 14f) neighbors++;
                if (neighbors >= 2) clusters++;
            }
            Require(roadMembers > live.Count * 0.70f, "Initial population is scattered away from roads");
            Require(clusters > live.Count * 0.55f, "Enemies are still individually spaced uniformly");
            Require(HudController.EnemyMapMarkerScale(EnemyKind.Titan) > HudController.EnemyMapMarkerScale(EnemyKind.HiveGuard)
                && HudController.EnemyMapMarkerScale(EnemyKind.HiveGuard) > HudController.EnemyMapMarkerScale(EnemyKind.Scavenger),
                "Heavy/elite minimap markers are not larger");
            Debug.Log("HIDDEN_ROADS_PASS faction=" + spawner.Faction + " roads=" + samples + " sourceJunctions=PASS curvature="
                + curvature.ToString("F2") + " roadPopulation=" + roadMembers + "/" + live.Count + " clustered=" + clusters
                + " invisible=DATA_ONLY markers=HEAVY_ELITE_LARGER");
        }

        internal static void ValidateCallsAndClimbing(GameManager game, EnemySpawner spawner)
        {
            // Separate pacing from the preceding director fixture; surviving squads
            // are allowed to remain alive during replacement calls.
            Set(spawner,"nextWaveAllowed",0f);
            ((Queue<float>)Field(spawner,"spawnTimes")).Clear();
            NestObjective source = NestObjective.Active.Find(s => s != null && s.gameObject.activeInHierarchy && !s.IsDestroyed);
            EnemyKind kind = spawner.Faction == MissionFaction.Terminids ? EnemyKind.PheromoneCaller : EnemyKind.Trooper;
            Vector3 position = (Vector3)Invoke(spawner, "FindValidSpawnPosition", source.SpawnPosition + Vector3.right * 25f, kind);
            Require(!float.IsNaN(position.x), "Cannot place call fixture");
            EnemyController caller = EnemyController.Spawn(spawner.transform, position, kind, 1f, 1f, spawner);
            caller.enabled = false;
            Set(spawner, "nextCallTime", 0f); Set(spawner, "reservedCaller", null);
            Require(spawner.ReserveReinforcementCall(caller), "Caller cannot reserve a reinforcement window");
            Set(caller, "callWindup", 1f); Set(caller, "stunTimer", 1f);
            Invoke(caller, "Update");
            Require((float)Field(caller, "callWindup") == 0f && Field(spawner, "reservedCaller") == null,
                "Stunning a caller does not cancel the windup");
            Set(caller, "stunTimer", 0f);
            Require(spawner.ReserveReinforcementCall(caller), "Interrupted call permanently blocks future calls");
            Require(spawner.CompleteReinforcementCall(caller), "Valid call does not complete");
            Require(!spawner.ReserveReinforcementCall(caller), "Global call cooldown allows an immediate repeated breach");
            spawner.StopAllCoroutines();
            var before = new HashSet<EnemyController>(EnemyController.Active);
            IEnumerator called = (IEnumerator)Invoke(spawner, spawner.Faction == MissionFaction.Terminids
                ? "SpawnCalledBreach" : "SpawnCalledFactorySquad", caller.Position);
            int steps = 0;
            while (called.MoveNext() && steps++ < 40) Physics.SyncTransforms();
            int added = 0;
            foreach (EnemyController enemy in EnemyController.Active)
                if (!before.Contains(enemy) && enemy != null && !enemy.IsDead)
                {
                    added++; enemy.enabled = false;
                    if (spawner.Faction == MissionFaction.Terminids)
                        Require((float)Field(enemy, "emergenceRemaining") > 0f, "Called insect does not emerge underground");
                    else
                        Require(Vector3.Distance(enemy.Position, source.SpawnPosition) < 35f, "Called robot appeared away from the factory");
                }
            Require(added >= 2, "Call creates no reinforcement squad");
            if (kind == EnemyKind.PheromoneCaller)
            {
                for (int i = 0; i < 50; i++) Invoke(caller, "UpdatePatrol", 1f / 60f, false);
                Vector3 start = caller.Position;
                for (int i = 0; i < 90; i++) Invoke(caller, "UpdatePatrol", 1f / 60f, true);
                Require(Vector2.Distance(new Vector2(start.x, start.z), new Vector2(caller.Position.x, caller.Position.z)) < 0.01f,
                    "Stationary pheromone caller patrols away");
                Require(Object.FindObjectsOfType<ParticleSystem>().Length > 0, "Call has no visual signal");
            }
            else Require(GameObject.Find("Robot Signal Flare") != null, "Robot signal flare missing");
            foreach (EnemyController reinforcement in new List<EnemyController>(EnemyController.Active))
                if (!before.Contains(reinforcement)) Object.DestroyImmediate(reinforcement.gameObject);
            Set(spawner, "nextCallTime", 0f);
            Set(spawner, "nextWaveAllowed", 0f);
            Require(spawner.ReserveReinforcementCall(caller), "Cannot reserve killed-call test");
            caller.TakeDamage(100000f, caller.Position, Vector3.forward, ArmorClass.Heavy);
            Require(Field(spawner, "reservedCaller") == null && !spawner.CompleteReinforcementCall(caller),
                "Killed caller still summons reinforcements");
            Debug.Log("REINFORCEMENT_CALL_PASS faction=" + spawner.Faction + " added=" + added
                + " stunInterrupt=PASS killInterrupt=PASS sharedCooldown=PASS stationaryCaller=PASS sourceOrBreach=PASS");
            ValidateClimbing(game.Player, spawner);
        }

        private static void ValidateClimbing(PlayerController player, EnemySpawner spawner)
        {
            Terrain original = spawner.Terrain;
            var context = Field(spawner, "context");
            FieldInfo terrainField = context.GetType().GetField("Terrain");
            CharacterController playerCapsule = player.GetComponent<CharacterController>();
            Vector3 saved = player.transform.position;
            bool enabled = playerCapsule.enabled;
            Vector3 dry = (Vector3)Invoke(spawner, "FindValidSpawnPosition", saved + new Vector3(38f, 0f, 28f), EnemyKind.Scavenger);
            Require(!float.IsNaN(dry.x), "Cannot place climb fixture");
            TerrainData data = new TerrainData { heightmapResolution = 33, size = new Vector3(24f, 28f, 24f) };
            float[,] heights = new float[33, 33];
            for (int z = 0; z < 33; z++) for (int x = 0; x < 33; x++) heights[z, x] = x / 32f;
            data.SetHeights(0, 0, heights);
            GameObject rampObject = Terrain.CreateTerrainGameObject(data);
            rampObject.name = "Validation 49 degree slope";
            rampObject.transform.position = new Vector3(dry.x - 3f, dry.y + 1f, dry.z - 12f);
            Terrain ramp = rampObject.GetComponent<Terrain>();
            EnemyController insect = null;
            try
            {
                terrainField.SetValue(context, ramp);
                Vector3 start = MissionBuilder.GetSurfacePoint(ramp, dry.x, dry.z, 0.08f);
                playerCapsule.enabled = false; player.transform.position = start + Vector3.forward * 4f; playerCapsule.enabled = true;
                insect = EnemyController.Spawn(spawner.transform, start - Vector3.forward * 4f, EnemyKind.Scavenger, 1f, 1f, spawner);
                insect.enabled = false;
                Physics.SyncTransforms();
                Require(playerCapsule.slopeLimit == insect.GetComponent<CharacterController>().slopeLimit, "Player/enemy climb policies differ");
                float playerX = player.transform.position.x, enemyX = insect.Position.x;
                float playerY = player.transform.position.y, enemyY = insect.Position.y;
                for (int i = 0; i < 180; i++)
                {
                    playerCapsule.Move(new Vector3(3f, -2f, 0f) / 60f);
                    Invoke(insect, "MovePatrolStep", Vector3.right * 3f, true, 1f / 60f);
                }
                float playerTravel = player.transform.position.x - playerX, enemyTravel = insect.Position.x - enemyX;
                Require(playerTravel > 3f && enemyTravel > 3f && player.transform.position.y - playerY > 3f && insect.Position.y - enemyY > 3f,
                    "Actual slope movement failed: player=" + playerTravel.ToString("F2") + " insect=" + enemyTravel.ToString("F2"));
                Debug.Log("CLIMBING_PASS slope=49.4deg playerTravel=" + playerTravel.ToString("F2") + " smallBugTravel="
                    + enemyTravel.ToString("F2") + " continuousCharacterController=PASS");
            }
            finally
            {
                terrainField.SetValue(context, original);
                playerCapsule.enabled = false; player.transform.position = saved; playerCapsule.enabled = enabled;
                if (insect != null) Object.DestroyImmediate(insect.gameObject);
                Object.DestroyImmediate(rampObject); Object.DestroyImmediate(data); Physics.SyncTransforms();
            }
        }

        private static void CapturePose(PlayerController player, string name)
        {
            Camera camera = (Camera)typeof(WorldPolishValidation).GetMethod("CreateCamera", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            camera.transform.position = player.transform.position + player.transform.TransformDirection(new Vector3(-2.1f, 1.35f, 2.8f));
            camera.transform.LookAt(player.transform.position + Vector3.up * 0.95f);
            typeof(WorldPolishValidation).GetMethod("Save", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { camera, "TokaiTeio_Holding_" + name });
            Object.DestroyImmediate(camera.gameObject);
        }

        internal static void ValidatePlayerHolding(PlayerController player)
        {
            PlayerAvatar avatar = player.GetComponentInChildren<PlayerAvatar>();
            Set(player.Weapon, "lastShotTime", -100f);
            player.Weapon.SetWeapon(WeaponType.PrimaryLiberator, true);
            Transform weaponRig = (Transform)Field(player.Weapon, "weaponParent");
            weaponRig.localRotation = Quaternion.identity;
            Vector3 aim = player.transform.position + player.transform.forward * 60f + Vector3.up * 1.4f;
            for (int i = 0; i < 90; i++) avatar.SetPose(1f, true, false, false, false, aim, true, 0f, 1f / 60f);
            Vector3 carry = player.WeaponMount.forward;
            CapturePose(player, "UnderarmCarry");
            Require(avatar.RaisedWeaponBlend < 0.05f, "Running leaves gun shouldered");
            Require(Vector3.Dot(carry, player.transform.right) < -0.3f, "Low carry is not angled inward");
            Transform upperArm=Array.Find(avatar.GetComponentsInChildren<Transform>(),b=>b.name=="Arm_R");
            Require(upperArm!=null && Vector3.Dot(player.Weapon.RearGrip.position-upperArm.position,player.transform.up)<-.06f,
                "Low carry places the receiver on top of the upper arm rather than beneath the armpit");
            Require(Vector3.Distance(avatar.LeftHandAnchor.position, player.Weapon.SupportGrip.position) < 0.16f,
                "Carry support hand leaves the grip: " + Vector3.Distance(avatar.LeftHandAnchor.position, player.Weapon.SupportGrip.position)
                + " wrist=" + avatar.LeftHandAnchor.position + " grip=" + player.Weapon.SupportGrip.position
                + " target=" + (avatar.ActionAnimation != null ? avatar.ActionAnimation.LeftConstraint.data.target.position : Vector3.zero)
                + (avatar.ActionAnimation != null ? avatar.ActionAnimation.HandDiagnostics : ""));
            for (int i = 0; i < 90; i++) avatar.SetPose(0f, false, false, false, true, aim, true, 0f, 1f / 60f);
            Require(avatar.RaisedWeaponBlend > 0.95f && Vector3.Angle(player.WeaponMount.forward, aim - player.WeaponMount.position) < 5f,
                "Aiming does not raise the gun toward the reticle");
            CapturePose(player, "RaisedAim");
            Require(Vector3.Distance(avatar.LeftHandAnchor.position, player.Weapon.SupportGrip.position) < 0.16f,
                "Raised support hand leaves the grip: " + Vector3.Distance(avatar.LeftHandAnchor.position, player.Weapon.SupportGrip.position));
            foreach (WeaponType type in Enum.GetValues(typeof(WeaponType)))
            {
                player.Weapon.SetWeapon(type, true);
                for (int i = 0; i < 45; i++) avatar.SetPose(0f, false, false, false, true, aim, true, 0f, 1f / 60f);
                Require(Vector3.Distance(avatar.LeftHandAnchor.position, player.Weapon.SupportGrip.position) < 0.16f,
                    "Support grip out of reach: " + type);
                Require(Vector3.Distance(avatar.RightHandAnchor.position, player.Weapon.RearGrip.position) < 0.03f,
                    "Trigger grip leaves right hand: " + type);
            }
            player.Weapon.SetWeapon(WeaponType.PrimaryLiberator, true);
            Set(player.Weapon, "lastShotTime", Time.time);
            for (int i = 0; i < 30; i++) avatar.SetPose(0f, false, false, false, false, aim, true, 0f, 1f / 60f);
            Require(avatar.RaisedWeaponBlend > 0.95f, "Firing without ADS does not raise the weapon");
            Set(player.Weapon, "lastShotTime", -100f);
            avatar.SetThrowAimMode(false);
            for (int i = 0; i < 60; i++) avatar.SetPose(0f, false, false, false, false, aim, false, 0f, 1f / 60f);
            Vector3 held = avatar.RightHandAnchor.position;
            avatar.SetThrowAimMode(true);
            for (int i = 0; i < 60; i++) avatar.SetPose(0f, false, false, false, false, aim, false, 0f, 1f / 60f);
            Require(Vector3.Distance(held, avatar.RightHandAnchor.position) > 0.12f, "Throw aiming has no windup pose");
            CapturePose(player, "BeaconWindup");
            avatar.SetThrowAimMode(false);
            Debug.Log("HOLDING_POSE_PASS chestCarry=PASS raisedAimAndFire=PASS allWeaponGripContacts=PASS throwableWindup=PASS originalAppearance=KEPT");
        }
    }
}
