using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;
namespace MiniHelldivers.Editor
{
    public static class FieldRefinementValidation
    {
        private const string Key="MiniHelldivers.FieldRefinement";
        public static void Run(){EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");SessionState.SetBool(Key,true);Resume();EditorApplication.isPlaying=true;}
        [InitializeOnLoadMethod]private static void Resume(){if(SessionState.GetBool(Key,false))EditorApplication.update+=Begin;}
        private static void Begin(){if(!EditorApplication.isPlaying)return;var game=Object.FindObjectOfType<GameManager>();if(game==null)return;EditorApplication.update-=Begin;game.gameObject.AddComponent<FieldRefinementDriver>().Initialize(game);}
        internal static void Finish(bool success,string message){SessionState.SetBool(Key,false);if(success)Debug.Log(message);else Debug.LogError("FIELD_REFINEMENT_FAIL "+message);EditorApplication.Exit(success?0:1);}
    }
    internal sealed class FieldRefinementDriver:MonoBehaviour
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private GameManager game;private EnemySpawner owner;
        private static void Require(bool value,string message){if(!value)throw new InvalidOperationException(message);}
        private static void Set(object target,string name,object value){target.GetType().GetField(name,Private).SetValue(target,value);}
        private static T Field<T>(object target,string name){return (T)target.GetType().GetField(name,Private).GetValue(target);}
        internal void Initialize(GameManager value){game=value;StartCoroutine(Guard(Check()));}
        private IEnumerator Guard(IEnumerator routine)
        {
            while(true)
            {
                object step;
                try{if(!routine.MoveNext())yield break;step=routine.Current;}
                catch(Exception e){FieldRefinementValidation.Finish(false,e.ToString());yield break;}
                if(step is IEnumerator child)yield return Guard(child);else yield return step;
            }
        }
        private IEnumerator Check()
        {
            Time.captureDeltaTime=1f/60f;QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;
            foreach(MissionFaction faction in Enum.GetValues(typeof(MissionFaction)))
            {
                game.StartMissionAsync(5,game.SelectedPrimary,game.SelectedSecondary,game.SelectedTactical,faction);
                while(game.State==GameState.Deploying)yield return null;
                Require(game.State==GameState.Playing,"Deployment failed");
                owner=Object.FindObjectOfType<EnemySpawner>();owner.StopAllCoroutines();owner.enabled=false;
                foreach(var enemy in EnemyController.Active.ToArray())if(enemy!=null)Object.DestroyImmediate(enemy.gameObject);
                game.Player.enabled=false;game.Player.Weapon.enabled=false;game.Player.Stratagem.enabled=false;game.Hud.enabled=false;
                CheckFloor(faction);CheckCompounds(faction);yield return CheckAwareness(faction);
                game.ReturnToMenu();yield return null;yield return null;
                Require(Object.FindObjectsOfType<ForestDetailCell>().Length==0&&Object.FindObjectsOfType<ObjectiveCompound>().Length==0
                    &&EnemySkeletalAnimation.LiveGraphCount==0,"Mission refinement resources survive return to menu");
            }
            Time.captureDeltaTime=0;
            FieldRefinementValidation.Finish(true,"FIELD_REFINEMENT_PASS factions=2 forestGrounding=PASS compoundEntrancesAndRuins=PASS directionalAwareness=PASS stealthExposure=PASS lastKnownSearch=PASS cleanup=PASS");
        }
        private void CheckFloor(MissionFaction faction)
        {
            var cells=Object.FindObjectsOfType<ForestDetailCell>();int count=0;var kinds=new System.Collections.Generic.HashSet<string>();
            Vector3 preview=Vector3.zero;
            foreach(var cell in cells)
            {
                var levels=cell.GetComponent<LODGroup>().GetLODs();Require(levels.Length==3,"Forest detail has no reduced LODs");
                foreach(var item in cell.Placements)
                {
                    count++;kinds.Add(item.Model);
                    float ground=MissionBuilder.GetSurfaceHeight(owner.Terrain,item.Position.x,item.Position.z);
                    Require(Mathf.Abs(item.Position.y-ground)<.035f,"Floating forest-floor anchor "+item.Model);
                    Require(MissionBuilder.GetWaterDepth(item.Position)<.01f,"Forest-floor detail appears in water");
                    if(item.Model=="Bracken")preview=item.Position;
                }
            }
            Require(cells.Length==24&&count>300&&kinds.Count==5,"Forest-floor kit too sparse / incomplete: "+count+" kinds="+kinds.Count);
            Camera camera=ReviewCamera();camera.transform.position=preview+new Vector3(2.8f,1.2f,-3f);camera.transform.LookAt(preview+Vector3.up*.3f);
            Color32[] visible=Capture(camera,faction+"_ForestFloor");
            foreach(var cell in cells)cell.gameObject.SetActive(false);
            Color32[] hidden=Capture(camera,null);int changed=0;
            for(int i=0;i<visible.Length;i++)if(Mathf.Abs(visible[i].r-hidden[i].r)+Mathf.Abs(visible[i].g-hidden[i].g)+Mathf.Abs(visible[i].b-hidden[i].b)>12)changed++;
            foreach(var cell in cells)cell.gameObject.SetActive(true);
            Object.DestroyImmediate(camera.gameObject);Require(changed>100,"Added forest detail is invisible in actual rendering");
            Debug.Log("FOREST_FLOOR_DETAIL_PASS faction="+faction+" cells="+cells.Length+" instances="+count+" species="+kinds.Count+" grounding=PASS renderedPixels="+changed);
        }
        private void CheckCompounds(MissionFaction faction)
        {
            var compounds=Object.FindObjectsOfType<ObjectiveCompound>();int modules=0;
            Require(compounds.Length==Object.FindObjectsOfType<NestObjective>().Length,"Objective missing its compound");
            var hits=new Collider[48];
            foreach(var compound in compounds)
            {
                modules+=compound.Modules.Count;Require(compound.Modules.Count>=3,"Objective compound is incomplete: "+compound.Source.Ordinal);
                if(faction==MissionFaction.Automatons)
                    Require(compound.Modules.Exists(module=>module.name=="FactoryServiceWing"),"Factory missing service buildings: "+compound.Source.Ordinal);
                foreach(var renderer in compound.GetComponentsInChildren<MeshRenderer>(true))
                    Require(renderer.sharedMaterial!=null,"Compound has an unassigned material: "+renderer.name);
                Vector3 entrance=compound.Source.SpawnPosition;
                int n=Physics.OverlapCapsuleNonAlloc(entrance+Vector3.up*.5f,entrance+Vector3.up*1.7f,.48f,hits,~0,QueryTriggerInteraction.Ignore);
                for(int i=0;i<n;i++)Require(hits[i].GetComponentInParent<ObjectiveCompound>()!=compound,"New compound blocks its spawn exit");
            }
            Camera camera=ReviewCamera();Vector3 target=compounds[0].Source.Position;
            camera.transform.position=target+new Vector3(-32f,23f,-31f);camera.transform.LookAt(target+Vector3.up*3f);
            Color32[] visible=Capture(camera,faction+"_Compound");
            var sourceRenderers=compounds[0].Source.GetComponentsInChildren<Renderer>();
            var states=Array.ConvertAll(sourceRenderers,renderer=>renderer.enabled);
            foreach(var renderer in sourceRenderers)renderer.enabled=false;
            Color32[] hidden=Capture(camera,null);int changed=0;
            for(int i=0;i<visible.Length;i++)if(Mathf.Abs(visible[i].r-hidden[i].r)+Mathf.Abs(visible[i].g-hidden[i].g)+Mathf.Abs(visible[i].b-hidden[i].b)>12)changed++;
            for(int i=0;i<sourceRenderers.Length;i++)sourceRenderers[i].enabled=states[i];
            Object.DestroyImmediate(camera.gameObject);Require(changed>100,"Core objective is obscured / invisible in compound preview: "+changed);
            Debug.Log("OBJECTIVE_COMPOUND_PASS faction="+faction+" objectives="+compounds.Length+" modules="+modules+" spawnExit=PASS staticLods=PASS coreRenderedPixels="+changed);
        }
        private void PlacePlayer(Vector3 point)
        {var capsule=game.Player.GetComponent<CharacterController>();capsule.enabled=false;game.Player.transform.position=point;capsule.enabled=true;Physics.SyncTransforms();}
        private EnemyController Fixture(Vector3 point,MissionFaction faction)
        {
            var enemy=EnemyController.Spawn(owner.transform,point,faction==MissionFaction.Automatons?EnemyKind.Trooper:EnemyKind.Warrior,1f,.001f,owner);
            enemy.enabled=false;Set(enemy,"nextCallAttempt",Time.time+10000f);Set(enemy,"patrolPauseTimer",10000f);enemy.transform.rotation=Quaternion.identity;return enemy;
        }
        private void Tick(EnemyController enemy){typeof(EnemyController).GetMethod("Update",Private).Invoke(enemy,null);}
        private IEnumerator CheckAwareness(MissionFaction faction)
        {
            Vector3 origin=new Vector3(1200,80,1200);
            var data=new TerrainData{heightmapResolution=33,size=new Vector3(120,5,120)};
            var arena=Terrain.CreateTerrainGameObject(data);arena.transform.position=origin-new Vector3(60,0,60);
            var context=Field<MissionContext>(owner,"context");Terrain original=context.Terrain;context.Terrain=arena.GetComponent<Terrain>();
            PlacePlayer(origin+Vector3.forward*25f);game.Player.Camera.cullingMask=0;
            var enemy=Fixture(origin,faction);enemy.transform.rotation=Quaternion.Euler(0,180,0);
            for(int i=0;i<90;i++){Tick(enemy);yield return null;}
            Require(!enemy.IsInCombat&&enemy.AlertProgress<.05f,"Idle enemy detects a silent player behind it");
            owner.ReportGunfire(game.Player.transform.position,180f);
            Require(!enemy.IsInCombat&&enemy.AwarenessState==EnemyAwarenessState.Investigating,"An alert grants combat sight");
            var ally=Fixture(origin+Vector3.right*3f,faction);
            owner.Combat.ReportContact(enemy,game.Player.transform.position);
            Require(!ally.IsInCombat&&ally.AwarenessState==EnemyAwarenessState.Investigating,"An ally report grants combat sight / fails to arrive");
            Object.DestroyImmediate(ally.gameObject);
            Object.DestroyImmediate(enemy.gameObject);
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.transform.position=origin+new Vector3(0,3,12);wall.transform.localScale=new Vector3(40,8,1);
            enemy=Fixture(origin,faction);Physics.SyncTransforms();
            for(int i=0;i<90;i++){Tick(enemy);yield return null;}
            Require(!enemy.IsInCombat&&enemy.AlertProgress<.05f,"Awareness sees through an opaque wall");
            Object.DestroyImmediate(wall);Object.DestroyImmediate(enemy.gameObject);
            int standing=0,prone=0;
            foreach(bool low in new[]{false,true})
            {
                typeof(PlayerController).GetProperty("Stance").SetValue(game.Player,low?PlayerStance.Prone:PlayerStance.Standing);
                enemy=Fixture(origin,faction);int frames=0;
                while(!enemy.IsInCombat&&frames<360){Tick(enemy);frames++;yield return null;}
                Require(enemy.IsInCombat,"Visible enemy never confirms a target");
                if(low)prone=frames;else standing=frames;
                Object.DestroyImmediate(enemy.gameObject);
            }
            Require(prone>standing*1.7f,"Prone exposure does not delay recognition: "+standing+"/"+prone);
            typeof(PlayerController).GetProperty("Stance").SetValue(game.Player,PlayerStance.Standing);
            enemy=Fixture(origin,faction);
            for(int i=0;i<360&&!enemy.IsInCombat;i++){Tick(enemy);yield return null;}
            Require(enemy.IsInCombat,"Standing target acquisition timed out");
            Vector3 lastSeen=game.Player.transform.position;PlacePlayer(lastSeen+Vector3.right*16f);
            wall=GameObject.CreatePrimitive(PrimitiveType.Cube);wall.transform.position=origin+new Vector3(8,3,12);wall.transform.localScale=new Vector3(50,8,1);Physics.SyncTransforms();
            for(int i=0;i<150;i++){Tick(enemy);yield return null;}
            Require(!enemy.IsInCombat&&(Field<Vector3>(enemy,"searchCenter")-lastSeen).sqrMagnitude<1f,
                "Occluded enemy tracks the live player instead of last-known contact");
            enemy.Investigate(enemy.Position);Set(enemy,"patrolPauseTimer",0f);Set(enemy,"nextPatrolDecision",0f);
            Tick(enemy);Require(enemy.AwarenessState==EnemyAwarenessState.Searching,"Arriving at last-known contact does not search");
            for(int i=0;i<780;i++){Tick(enemy);yield return null;}
            Require(!enemy.IsInCombat&&enemy.AwarenessState==EnemyAwarenessState.Patrol,"Search never expires back to patrol");
            Object.DestroyImmediate(wall);Object.DestroyImmediate(enemy.gameObject);
            context.Terrain=original;Object.DestroyImmediate(arena);Object.DestroyImmediate(data);
            var compound=Object.FindObjectOfType<ObjectiveCompound>();NestObjective source=compound.Source;
            Require(source.TryDestroyByExplosion(source.Position,30f,10000f),"Actual explosive destruction failed");
            yield return new WaitForSeconds(1.35f);
            Require(source==null&&compound!=null&&compound.Ruined&&compound.Modules.Count>=3,"Cleared source loses its persistent compound / ruin state");
            int surviving=0;foreach(var module in compound.Modules)if(module!=null&&module.gameObject.activeInHierarchy)surviving++;
            Require(surviving>=3,"Destroyed objective loses all its perimeter scenery");
            Camera camera=ReviewCamera();camera.transform.position=compound.transform.position+new Vector3(18,13,-18);camera.transform.LookAt(compound.transform.position+Vector3.up);
            Capture(camera,faction+"_Ruins");Object.DestroyImmediate(camera.gameObject);
            Debug.Log("ENCOUNTER_AWARENESS_PASS faction="+faction+" rearBlindSpot=PASS wallOcclusion=PASS standingConfirmFrames="+standing
                +" proneConfirmFrames="+prone+" soundAndAllyAlerts=INVESTIGATION_ONLY lastKnownSearch=PASS persistentRuins=PASS");
        }
        private static Camera ReviewCamera()
        {
            var camera=new GameObject("Field refinement review camera").AddComponent<Camera>();camera.enabled=false;camera.fieldOfView=65;
            camera.farClipPlane=1100;camera.nearClipPlane=.06f;camera.clearFlags=CameraClearFlags.Skybox;camera.allowHDR=true;
            camera.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing=true;return camera;
        }
        private static Color32[] Capture(Camera camera,string name)
        {
            const string folder="Art/FieldRefinement/Previews";Directory.CreateDirectory(folder);
            var target=RenderTexture.GetTemporary(1280,720,24,RenderTextureFormat.ARGBHalf);var previous=RenderTexture.active;
            var pixels=new Texture2D(1280,720,TextureFormat.RGB24,false);
            try{camera.targetTexture=target;camera.Render();camera.Render();RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,1280,720),0,0);pixels.Apply();
                if(name!=null)File.WriteAllBytes(folder+"/"+name+".png",pixels.EncodeToPNG());return pixels.GetPixels32();}
            finally{camera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);Object.DestroyImmediate(pixels);}
        }
    }
}
