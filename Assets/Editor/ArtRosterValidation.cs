using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class ArtRosterValidation
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        public static void Run()
        {
            RosterAssetImporter.Prepare();
            WorldPolishValidation.Run();
        }
        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException("Art roster: " + message);
        }
        internal static void Validate(GameManager game)
        {
            Require(Resources.Load<GameObject>("Player/TokaiTeio/refined/TokaiTeio_Refined") != null, "Refined player FBX missing");
            PlayerAvatar avatar = game.Player.GetComponentInChildren<PlayerAvatar>();
            var fingers = (System.Collections.ICollection)typeof(PlayerAvatar).GetField("fingers", Private).GetValue(avatar);
            Require(fingers.Count == 30, "Player fingers are not mapped");
            foreach (SkinnedMeshRenderer skin in avatar.GetComponentsInChildren<SkinnedMeshRenderer>())
                foreach (Material mat in skin.sharedMaterials)
                    Require(mat.GetTexture("_BumpMap") != null && mat.GetTexture("_MetallicGlossMap") != null,
                        "Player material lacks new PBR maps: " + mat.name);
            WeaponSystem weapon = game.Player.Weapon;
            GameObject[] models = (GameObject[])typeof(WeaponSystem).GetField("weaponModels", Private).GetValue(weapon);
            Transform[] magazines = (Transform[])typeof(WeaponSystem).GetField("magazineParts", Private).GetValue(weapon);
            Transform[] bolts = (Transform[])typeof(WeaponSystem).GetField("boltParts", Private).GetValue(weapon);
            Transform[] muzzles = (Transform[])typeof(WeaponSystem).GetField("muzzlePoints", Private).GetValue(weapon);
            Transform[] grips = (Transform[])typeof(WeaponSystem).GetField("supportGrips", Private).GetValue(weapon);
            foreach (WeaponType type in Enum.GetValues(typeof(WeaponType)))
            {
                int i = (int)type;
                Require(models[i] != null && models[i].name.StartsWith("Blender "), "Generated weapon remains: " + type);
                Require(magazines[i] != null && bolts[i] != null && muzzles[i] != null && grips[i] != null,
                    "Weapon lost reload or grip/muzzle attachment: " + type);
                Require(magazines[i].GetComponent<MeshFilter>().sharedMesh.vertexCount > 12, "Empty magazine: " + type);
                Vector3 muzzle = models[i].transform.InverseTransformPoint(muzzles[i].position);
                Require(muzzle.z > 0.25f && muzzle.z < 1.5f && Mathf.Abs(muzzle.x) < 0.03f,
                    "Wrong weapon forward axis or muzzle scale: " + type + " " + muzzle);
                foreach (Renderer renderer in models[i].GetComponentsInChildren<Renderer>(true))
                    Require(renderer.sharedMaterial != null && renderer.sharedMaterial.GetTexture("_BaseMap") != null,
                        "Untextured imported weapon: " + type);
            }
            Debug.Log("PLAYER_WEAPON_ART_PASS original8Skins=KEPT fingerJoints=30 playerPBR=PASS importedWeapons="+Enum.GetValues(typeof(WeaponType)).Length
                + " independentMagazinesBolts=PASS muzzleScaleForward=PASS supportGrips=PASS");
            EnemySpawner spawner = Object.FindObjectOfType<EnemySpawner>();
            int count = 0, triangles = 0;
            foreach (EnemyKind kind in Enum.GetValues(typeof(EnemyKind)))
            {
                EnemyController enemy = EnemyController.Spawn(null, game.Player.transform.position + Vector3.right * 40f,
                    kind, 1f, 1f, spawner);
                enemy.enabled = false;
                Mesh baked = new Mesh();
                try
                {
                    Require(enemy.AnimationRig.UsesImportedSkin, "Generated enemy remains: " + kind);
                    SkinnedMeshRenderer[] skins = enemy.GetComponentsInChildren<SkinnedMeshRenderer>();
                    Require(skins.Length == 2, "Missing skin LODs: " + kind);
                    SkinnedMeshRenderer near = Array.Find(skins, s => s.name.EndsWith("LOD0"));
                    SkinnedMeshRenderer far = Array.Find(skins, s => s.name.EndsWith("LOD1"));
                    Require(near != null && far != null && near.sharedMesh.subMeshCount == 1,
                        "Excess materials or missing mesh: " + kind);
                    Require(far.sharedMesh.triangles.Length < near.sharedMesh.triangles.Length / 2, "LOD not reduced: " + kind);
                    Require(near.bones.Length >= 2 && near.sharedMaterial.GetTexture("_BumpMap") != null,
                        "Skin bones or PBR missing: " + kind);
                    EnemyAnimationRig rig = enemy.AnimationRig;
                    for (int frame = 0; frame < 60; frame++) rig.Tick(Vector3.zero, 1f / 60f, true, false, -1f, 0, false, null, false);
                    near.BakeMesh(baked); Vector3[] rest = baked.vertices;
                    for (int frame = 0; frame < 30; frame++)
                    {
                        bool vehicle = kind == EnemyKind.AnnihilatorTank || kind == EnemyKind.Gunship;
                        if (vehicle) rig.NotifyShot();
                        rig.Tick(Vector3.forward * 3f, 1f / 60f, true, vehicle, 0.43f, 0, false, null, false);
                    }
                    near.BakeMesh(baked); Vector3[] moving = baked.vertices;
                    float travel = 0f;
                    for (int v = 0; v < rest.Length; v++) travel = Mathf.Max(travel, Vector3.Distance(rest[v], moving[v]));
                    Require(travel > 0.015f, "Bones do not deform visible mesh: " + kind);
                    Transform hitbox = Array.Find(enemy.GetComponentsInChildren<Transform>(), t => t.name == "Head Hitbox");
                    Require(hitbox.parent == rig.HeadTransform, "Animated head hitbox detached: " + kind);
                    Require(enemy.HeadHitboxWorldPosition.y > enemy.Position.y,
                        "Enemy upside down: " + kind);
                    triangles += near.sharedMesh.triangles.Length / 3;
                    count++;
                    EnemySkeletalValidation.ValidateRuntime(enemy);
                }
                finally { Object.DestroyImmediate(baked); Object.DestroyImmediate(enemy.gameObject); }
            }
            Debug.Log("ENEMY_ART_ROSTER_PASS importedKinds=" + count + " totalNearTriangles=" + triangles
                + " skinnedMovementAttack=PASS headHitboxes=PASS reducedLods=PASS singleMaterial=PASS");
        }
    }
}
