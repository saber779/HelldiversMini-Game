using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MiniHelldivers
{
    // Keep shared assets alive across deployments; instances still own their graphs.
    internal static class DeploymentAssets
    {
        private static readonly Dictionary<string, Object> Shared = new Dictionary<string, Object>();
        internal static T Load<T>(string path) where T : Object
        {
            if (Shared.TryGetValue(path, out Object asset) && asset != null) return asset as T;
            T loaded = Resources.Load<T>(path);
            if (loaded != null) Shared[path] = loaded;
            return loaded;
        }
        internal static IEnumerable<object> Preload(MissionFaction faction, WeaponLoadout loadout, Action<float, string> progress)
        {
            var paths = new List<string>
            {
                "Player/TokaiTeio/refined/TokaiTeio_Refined",
                "Weapons/" + loadout.Primary, "Weapons/" + loadout.Secondary, "Weapons/" + loadout.Tactical,
                "Weapons/Surfaces/Roster_PBR", "Enemies/Roster/Surfaces/Roster_PBR"
            };
            paths.Add("Environment/Battlefield/Surfaces/Battlefield");
            paths.Add("Environment/Landmarks/Surfaces/Landmark");
            string landmark=faction==MissionFaction.Automatons ? "IndustrialFactory" : "TerminidNest";
            for(int lod=0;lod<3;lod++)paths.Add("Environment/Landmarks/Meshes/"+landmark+"_LOD"+lod);
            paths.AddRange(CombatAudio.AssetPaths());
            foreach(string model in BattlefieldArt.Models)
                for(int lod=0;lod<3;lod++) paths.Add("Environment/Battlefield/Meshes/"+model+"_LOD"+lod);
            foreach (EnemyKind kind in Enum.GetValues(typeof(EnemyKind)))
            {
                if (GameContent.GetEnemyFaction(kind) != faction) continue;
                paths.Add(kind == EnemyKind.Scavenger ? "Enemies/Scavenger/Scavenger" : "Enemies/Roster/" + kind + "/" + kind);
                foreach (string action in new[] { "Idle", "Walk", "Attack", "Call" })
                    paths.Add("Enemies/Animations/" + kind + "/" + action);
            }
            if (faction == MissionFaction.Terminids) paths.Add("Enemies/Scavenger/Scavenger_Chitin");
            string player = "Player/TokaiTeio/Animations/";
            paths.Add(player+"ProneUpperBody");
            foreach (string action in new[] { "PlayerLocomotion", "UpperBody", "AimPose", "Reload", "ThrowableHold", "ThrowReady", "Throw" })
                paths.Add(player + action);
            foreach (string action in PlayerActionAnimation.MotionNames) paths.Add(player + action);
            foreach (string action in PlayerActionAnimation.StanceNames) paths.Add(player + action);
            foreach (string texture in new[] { "tex_bdy1003_00_diff", "tex_chr1003_00_eye0", "tex_chr1003_00_face_diff", "tex_chr1003_00_hair_diff", "tex_tail0001_00_1003_diff" })
                paths.Add("Player/TokaiTeio/textures/" + texture);
            foreach (string surface in new[] { "body", "eye", "face", "hair", "tail" })
            {
                paths.Add("Player/TokaiTeio/refined/" + surface + "_Normal");
                paths.Add("Player/TokaiTeio/refined/" + surface + "_MetallicSmoothness");
            }
            var deduplicated = new HashSet<string>();
            for (int i = 0; i < paths.Count; i++)
            {
                progress?.Invoke(.02f + .13f * i / paths.Count, "准备装备与敌人");
                string path = paths[i];
                if (!deduplicated.Add(path)) continue;
                if (Shared.TryGetValue(path, out Object existing) && existing != null) continue;
                ResourceRequest request = Resources.LoadAsync<Object>(path);
                if (!request.isDone) yield return request;
                if (request.asset != null) Shared[path] = request.asset;
                yield return null;
            }
        }
    }
}
