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
            paths.Add("Support/SupportAircraft");paths.Add("Support/SupportBomb");
            paths.Add("Environment/Battlefield/Surfaces/Battlefield");
            paths.Add("Environment/Landmarks/Surfaces/Landmark");
            string landmark=faction==MissionFaction.Automatons ? "IndustrialFactory" : "TerminidNest";
            for(int lod=0;lod<3;lod++)paths.Add("Environment/Landmarks/Meshes/"+landmark+"_LOD"+lod);
            foreach(string model in ObjectiveCompound.Models)
                for(int lod=0;lod<3;lod++)paths.Add("Environment/Landmarks/Meshes/"+model+"_LOD"+lod);
            foreach(string model in ForestFloorDetails.Models)
                for(int lod=0;lod<3;lod++)paths.Add("Environment/Meshes/"+model+"_Wood_LOD"+lod);
            paths.Add("Environment/Surfaces/Litter");paths.Add("Environment/Surfaces/Moss");
            paths.Add("Enemies/Roster/Surfaces/" + (faction == MissionFaction.Automatons ? "Machine" : "Chitin"));
            foreach (string kind in new[] { "Fabric", "Machined", "Chitin" })
            { paths.Add("SurfaceDetails/" + kind + "_Normal"); paths.Add("SurfaceDetails/" + kind + "_Albedo"); }
            paths.Add("SurfaceDetails/PlayerFabric_Mask");
            foreach(string surface in new[]{"Bark","Rock","Foliage","Canopy",faction==MissionFaction.Automatons ? "TerrainAutomaton" : "TerrainTerminid"})
                paths.Add("Environment/Surfaces/"+surface);
            foreach(string tree in new[]{"Broadleaf","Pine","Birch","GiantBroadleaf","GiantConifer","UnderstoryTree"})
                for(int lod=0;lod<3;lod++)
                    foreach(string part in new[]{"Wood","Foliage"})paths.Add("Environment/Meshes/"+tree+"_"+part+"_LOD"+lod);
            for(int lod=0;lod<3;lod++)
            {
                paths.Add("Environment/Meshes/DeadTree_Wood_LOD"+lod);
                foreach(string plant in new[]{"Fern","Grass","Shrub"})paths.Add("Environment/Meshes/"+plant+"_Foliage_LOD"+lod);
                foreach(string debris in new[]{"FallenLog","Stump"})paths.Add("Environment/Meshes/"+debris+"_Wood_LOD"+lod);
                for(int rock=0;rock<4;rock++)paths.Add("Environment/Meshes/Boulder"+rock+"_Stone_LOD"+lod);
            }
            paths.AddRange(CombatAudio.AssetPaths());
            foreach(string cue in OperationMusic.Cues)paths.Add("Audio/Combat/"+cue);
            foreach(string model in BattlefieldArt.Models)
                for(int lod=0;lod<3;lod++) paths.Add("Environment/Battlefield/Meshes/"+model+"_LOD"+lod);
            foreach (EnemyKind kind in Enum.GetValues(typeof(EnemyKind)))
            {
                if (GameContent.GetEnemyFaction(kind) != faction) continue;
                paths.Add(kind == EnemyKind.Scavenger ? "Enemies/Scavenger/Scavenger" : "Enemies/Roster/" + kind + "/" + kind);
                if(kind==EnemyKind.Warrior || kind==EnemyKind.Trooper || EliteEnemyAssets.Dedicated(kind))paths.Add("Enemies/Roster/"+kind+"/Surfaces/Surface");
                if(EliteEnemyAssets.Special(kind))paths.Add("Enemies/Animations/"+kind+"/Special");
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
            foreach(string action in new[]{"AimPistol","ReloadPistol","AimHeavy","ReloadHeavy","CarryPistol","CarryHeavy"})paths.Add(player+action);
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
