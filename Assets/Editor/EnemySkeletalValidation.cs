using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class EnemySkeletalValidation
    {
        public static void Run()
        {
            EnemySkeletalAssetSetup.Prepare();
            ValidateAssets();
            ArtRosterValidation.Run();
        }
        private static void Require(bool value, string message)
        { if (!value) throw new InvalidOperationException("Enemy skeleton: " + message); }
        public static void Probe()
        {
            foreach (EnemyKind kind in new[]{EnemyKind.Warrior,EnemyKind.Trooper,EnemyKind.AnnihilatorTank})
            {
                GameObject model=new GameObject("Skeleton probe");
                EnemyAnimationRig rig=new EnemyAnimationRig(); rig.Initialize(model.transform,kind);
                EnemyModelAsset.TryBuild(model.transform,kind,rig);
                try
                {
                    for(int frame=0;frame<120;frame++)
                    {
                        rig.Tick(Vector3.zero,1f/60f,false,false,-1f,0,false,null,false);
                        if(frame%20==0) Debug.Log("SKELETAL_PROBE kind="+kind+" frame="+frame+" head="+rig.HeadTransform.localEulerAngles
                            +" action="+rig.CurrentAction+" authored="+rig.UsesAuthoredAnimations);
                    }
                    foreach(Animator animator in model.GetComponentsInChildren<Animator>()) Debug.Log("SKELETAL_PROBE animator="+animator.name+" avatar="+animator.avatar+" human="+animator.isHuman);
                }
                finally { rig.Dispose(); Object.DestroyImmediate(model); }
            }
        }
        internal static void ValidateAssets()
        {
            int blended = 0, clipCount = 0;
            float maxLoop = 0f, maxStep = 0f;
            foreach (EnemyKind kind in Enum.GetValues(typeof(EnemyKind)))
            {
                string path = kind == EnemyKind.Scavenger ? "Enemies/Scavenger/Scavenger" : "Enemies/Roster/"+kind+"/"+kind;
                GameObject model = Object.Instantiate(Resources.Load<GameObject>(path));
                try
                {
                    foreach (Animator animator in model.GetComponentsInChildren<Animator>()) animator.enabled = false;
                    Transform[] bones = model.GetComponentsInChildren<Transform>();
                    bool organic = GameContent.GetEnemyFaction(kind) == MissionFaction.Terminids;
                    bool vehicle = kind == EnemyKind.AnnihilatorTank || kind == EnemyKind.Gunship;
                    foreach (string required in organic ? new[] { "Thorax" } : vehicle ? new[] { "Barrel Recoil" } : new[] { "Pelvis", "Spine", "Chest" })
                        Require(Array.Exists(bones,b => b.name == required), kind+" missing articulated body bone "+required);
                    SkinnedMeshRenderer skin = Array.Find(model.GetComponentsInChildren<SkinnedMeshRenderer>(), s => s.name.EndsWith("LOD0"));
                    Require(skin != null, "Missing named near skin: "+kind);
                    int mixed = 0;
                    foreach (BoneWeight weight in skin.sharedMesh.boneWeights) if (weight.weight1 > 0.01f) mixed++;
                    if (!vehicle && kind != EnemyKind.Scavenger) Require(mixed > 10, kind+" has no blended joint skin weights");
                    blended += mixed;
                    foreach (string action in EnemySkeletalAssetSetup.Actions)
                    {
                        AnimationClip clip = Resources.Load<AnimationClip>("Enemies/Animations/"+kind+"/"+action);
                        Require(clip != null && clip.length > 0.5f, kind+" missing "+action);
                        foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
                            Require(!binding.propertyName.Contains("Position") && !binding.propertyName.Contains("Scale")
                                && !binding.path.EndsWith("/Root") && !binding.path.Contains("/Leg."), "Clip overwrites root or foot IK");
                        Quaternion[] first = new Quaternion[bones.Length], previous = new Quaternion[bones.Length];
                        clip.SampleAnimation(model,0f);
                        for (int b=0;b<bones.Length;b++) previous[b]=first[b]=bones[b].localRotation;
                        int frames = Mathf.CeilToInt(clip.length*60f);
                        for (int frame=1;frame<=frames;frame++)
                        {
                            clip.SampleAnimation(model,Mathf.Min(frame/60f,clip.length-0.00001f));
                            for (int b=0;b<bones.Length;b++)
                            {
                                float step=Quaternion.Angle(previous[b],bones[b].localRotation); maxStep=Mathf.Max(maxStep,step);
                                Require(step<16f, kind+"/"+action+" snaps at "+bones[b].name+" step="+step);
                                previous[b]=bones[b].localRotation;
                            }
                        }
                        if (clip.isLooping) for (int b=0;b<bones.Length;b++)
                        {
                            float gap=Quaternion.Angle(first[b],previous[b]); maxLoop=Mathf.Max(maxLoop,gap);
                            Require(gap<0.3f,kind+"/"+action+" has an open loop: "+gap);
                        }
                        clipCount++;
                    }
                }
                finally { Object.DestroyImmediate(model); }
            }
            Debug.Log("ENEMY_SKELETAL_SOURCE_PASS types=20 clips="+clipCount+" blendedVertices="+blended
                +" loopGap="+maxLoop+" maxStep60Hz="+maxStep+" rootAndFootIK=KEPT");
        }
        internal static void ValidateRuntime(EnemyController enemy)
        {
            EnemyAnimationRig rig = enemy.AnimationRig;
            Require(rig.UsesAuthoredAnimations, "No authored graph: "+enemy.Kind);
            Vector3 position = enemy.Position;
            int baseline = EnemySkeletalAnimation.LiveGraphCount;
            Transform head = rig.HeadTransform;
            for (int f=0;f<60;f++) rig.Tick(Vector3.zero,1f/60f,true,false,-1f,0,false,null,false);
            Require(rig.CurrentAction=="Idle", "Idle not selected: "+enemy.Kind);
            for (int f=0;f<60;f++) rig.Tick(Vector3.forward*3f,1f/60f,false,false,-1f,0,false,null,false);
            Require(rig.CurrentAction=="Walk", "Walk not selected: "+enemy.Kind);
            for (int f=0;f<30;f++) rig.Tick(Vector3.zero,1f/60f,true,false,0.43f,0,false,null,false);
            Require(rig.CurrentAction=="Attack", "Attack not selected: "+enemy.Kind);
            rig.SetCallProgress(0.4f);
            for (int f=0;f<30;f++) rig.Tick(Vector3.zero,1f/60f,true,false,-1f,0,false,null,false);
            Require(rig.CurrentAction=="Call", "Call not selected: "+enemy.Kind);
            rig.SetCallProgress(-1f);
            for (int f=0;f<60;f++) rig.Tick(Vector3.zero,1f/60f,true,false,-1f,0,false,null,false);
            Quaternion before = head.rotation;
            rig.NotifyHit(Vector3.forward,40f);
            rig.Tick(Vector3.zero,1f/60f,true,false,-1f,0,false,null,false);
            if (enemy.Kind != EnemyKind.AnnihilatorTank && enemy.Kind != EnemyKind.Gunship)
                Require(Quaternion.Angle(before,head.rotation)>0.01f, "No skeletal hit reaction");
            rig.PoseDeath(0f); Quaternion alive = head.localRotation;
            rig.PoseDeath(1f);
            Require(Quaternion.Angle(alive,head.localRotation)>2f,"No bone collapse on death: "+enemy.Kind);
            Require(Vector3.Distance(position,enemy.Position)<0.001f,"Skeletal pose moved the gameplay root");
            rig.Dispose(); Require(EnemySkeletalAnimation.LiveGraphCount==baseline-1,"Animation graph leaked");
        }
    }
}
