using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace MiniHelldivers.Editor
{
    public static class EnemyIntegrityValidation
    {
        private const string Key="MiniHelldivers.EnemyIntegrityValidation";
        public static void Run()
        {
            RosterAssetImporter.Prepare();
            EnemySkeletalAssetSetup.Prepare();
            EnemySkeletalValidation.ValidateAssets();
            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            SessionState.SetBool(Key,true); Resume(); EditorApplication.isPlaying=true;
        }
        [InitializeOnLoadMethod] private static void Resume()
        {
            if(!SessionState.GetBool(Key,false)) return;
            EditorApplication.update-=Begin; EditorApplication.update+=Begin;
        }
        private static void Begin()
        {
            if(!EditorApplication.isPlaying) return;
            GameManager game=Object.FindObjectOfType<GameManager>(); if(game==null) return;
            EditorApplication.update-=Begin;
            game.gameObject.AddComponent<EnemyIntegrityDriver>().Initialize(game);
        }
        internal static void Finish(bool ok,string message)
        {
            SessionState.SetBool(Key,false);
            if(ok) Debug.Log(message); else Debug.LogError(message);
            EditorApplication.Exit(ok?0:1);
        }
    }

    internal sealed class EnemyIntegrityDriver : MonoBehaviour
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private GameManager game;
        private EnemySpawner owner;
        private Vector3 origin;
        private Vector3 aimedDirection;
        private readonly List<EnemyController> fixtures=new List<EnemyController>();
        internal void Initialize(GameManager manager) { game=manager; StartCoroutine(Guard(Check())); }
        private IEnumerator Guard(IEnumerator check)
        {
            while(true)
            {
                object current;
                try { if(!check.MoveNext()) yield break; current=check.Current; }
                catch(Exception e) { EnemyIntegrityValidation.Finish(false,"ENEMY_INTEGRITY_FAIL "+e); yield break; }
                if(current is IEnumerator nested) yield return Guard(nested); else yield return current;
            }
        }
        private static void Require(bool value,string message) { if(!value) throw new InvalidOperationException(message); }
        private static void Set(object value,string name,object setting) { value.GetType().GetField(name,Private).SetValue(value,setting); }
        private static object Field(object value,string name) { return value.GetType().GetField(name,Private).GetValue(value); }
        private EnemyController Spawn(EnemyKind kind,Vector3 offset,float multiplier=1f)
        {
            EnemyController enemy=EnemyController.Spawn(owner.transform,origin+offset,kind,multiplier,.001f,owner);
            enemy.enabled=false; fixtures.Add(enemy); return enemy;
        }
        private void Clear()
        {
            foreach(EnemyController enemy in EnemyController.Active.ToArray()) if(enemy!=null) Object.DestroyImmediate(enemy.gameObject);
            foreach(EnemyController enemy in fixtures) if(enemy!=null) Object.DestroyImmediate(enemy.gameObject);
            fixtures.Clear();
        }

        private IEnumerator Check()
        {
            Time.captureDeltaTime=1f/60f; QualitySettings.vSyncCount=0;
            game.StartMissionAsync(2,game.SelectedPrimary,game.SelectedSecondary,WeaponType.TacticalRailgun,MissionFaction.Terminids);
            while(game.State==GameState.Deploying) yield return null;
            Require(game.State==GameState.Playing,"Deployment failed");
            owner=Object.FindObjectOfType<EnemySpawner>(); owner.StopAllCoroutines(); owner.enabled=false;
            Set(owner,"initialPopulation",false); Clear();
            game.Player.enabled=false; game.Player.Weapon.enabled=false; game.Player.Stratagem.enabled=false;
            game.Hud.enabled=false;
            origin=new Vector3(1100f,80f,1100f);
            CharacterController player=game.Player.GetComponent<CharacterController>(); player.enabled=false;
            game.Player.transform.position=origin;
            TerrainData data=new TerrainData{heightmapResolution=33,size=new Vector3(300f,10f,300f)};
            GameObject arena=Terrain.CreateTerrainGameObject(data); arena.transform.position=origin+new Vector3(-150f,0f,-150f);
            MissionContext context=(MissionContext)Field(owner,"context"); Terrain oldTerrain=context.Terrain;
            context.Terrain=arena.GetComponent<Terrain>();
            yield return ValidateAllModels();
            ValidateFiniteFlank();
            Clear();
            yield return ValidateContinuousApproach();
            yield return ValidatePartHits();
            ValidateCapsuleContinuation();
            ValidateGeometrySharingAndDebrisBound();
            ValidateAssaultAdmission();
            Clear();
            context.Terrain=oldTerrain; Object.DestroyImmediate(arena); Object.DestroyImmediate(data);
            game.ReturnToMenu(); yield return null;
            Require(EnemyController.Active.Count==0 && EnemySkeletalAnimation.LiveGraphCount==0,"Enemy / animation cleanup leaked");
            Time.captureDeltaTime=0f;
            EnemyIntegrityValidation.Finish(true,"ENEMY_INTEGRITY_PASS models=20 actions=80 skinFinite=PASS limbLengths=PASS finiteFlank=PASS directNearApproach=PASS actualPartRays=PASS disabledWeapon=PASS reducedLocomotion=PASS exposedArmor=PASS headKill=PASS sharedDamageMeshes=PASS debrisBound=24 cleanup=PASS assaultAdmission=PASS");
        }

        private IEnumerator ValidateAllModels()
        {
            Mesh baked=new Mesh(); int models=0;
            try
            {
                foreach(EnemyKind kind in Enum.GetValues(typeof(EnemyKind)))
                {
                    EnemyController enemy=Spawn(kind,new Vector3((models%5)*14f,0f,(models/5)*14f));
                    Require(enemy.AnimationRig.UsesImportedSkin && enemy.AnimationRig.UsesAuthoredAnimations,kind+" has missing imported rig / clips");
                    SkinnedMeshRenderer skin=Array.Find(enemy.GetComponentsInChildren<SkinnedMeshRenderer>(),r=>r.name.EndsWith("LOD0"));
                    Require(skin!=null && skin.bones.Length==skin.sharedMesh.bindposes.Length,kind+" bone/bindpose mismatch");
                    foreach(BoneWeight weight in skin.sharedMesh.boneWeights)
                    {
                        Require(weight.boneIndex0<skin.bones.Length && Mathf.Abs(weight.weight0+weight.weight1+weight.weight2+weight.weight3-1f)<.002f,
                            kind+" unnormalized or unbound weights");
                    }
                    Transform[] bones=enemy.GetComponentsInChildren<Transform>();
                    Dictionary<Transform,float> lengths=new Dictionary<Transform,float>();
                    foreach(Transform bone in bones) if(bone.name.StartsWith("Leg.") && (bone.name.EndsWith(".Lower")||bone.name.EndsWith(".Foot"))) lengths[bone]=Vector3.Distance(bone.position,bone.parent.position);
                    skin.BakeMesh(baked,false); Vector3 baseline=baked.bounds.size;
                    for(int action=0;action<4;action++)
                    {
                        for(int frame=0;frame<45;frame++)
                        {
                            float progress=(frame+1)/46f;
                            enemy.AnimationRig.SetCallProgress(action==3?progress:-1f);
                            enemy.AnimationRig.Tick(action==1?Vector3.forward*2.8f:Vector3.zero,1f/60f,action>1,action==2,
                                action==2?progress:-1f,0,false,contextTerrain(),true);
                            foreach(var limb in lengths) Require(Mathf.Abs(Vector3.Distance(limb.Key.position,limb.Key.parent.position)-limb.Value)<.002f,
                                kind+" leg segment changed length during "+action);
                        }
                        skin.BakeMesh(baked,false);
                        foreach(Vector3 point in baked.vertices) Require(IsFinite(point),kind+" skin has non-finite vertices");
                        Vector3 size=baked.bounds.size;
                        Require(size.x<Mathf.Max(1f,baseline.x)*2.5f && size.y<Mathf.Max(1f,baseline.y)*2.5f && size.z<Mathf.Max(1f,baseline.z)*2.5f,
                            kind+" mesh exploded in action "+action);
                    }
                    Require(enemy.PartDamage!=null && enemy.PartDamage.PartCount>=2,kind+" missing anatomical damage");
                    enemy.AnimationRig.SetCallProgress(-1f);
                    if(kind==EnemyKind.PheromoneCaller || kind==EnemyKind.BileSpewer || kind==EnemyKind.Titan || kind==EnemyKind.Devastator || kind==EnemyKind.Hulk)
                        Capture(enemy,"Anatomy");
                    models++; Debug.Log("ENEMY_INTEGRITY_MODEL kind="+kind+" parts="+enemy.PartDamage.PartCount+" joints="+enemy.AnimationRig.JointCount);
                    yield return null;
                }
                Require(models==20,"Roster no longer has 20 expected species");
            }
            finally { Object.DestroyImmediate(baked); }
        }
        private Terrain contextTerrain() { return owner.Terrain; }
        private static bool IsFinite(Vector3 point)
        { return !float.IsNaN(point.x)&&!float.IsNaN(point.y)&&!float.IsNaN(point.z)&&!float.IsInfinity(point.x)&&!float.IsInfinity(point.y)&&!float.IsInfinity(point.z); }

        private void ValidateFiniteFlank()
        {
            EnemyController enemy=Spawn(EnemyKind.Warrior,new Vector3(-30f,0f,0f));
            Set(enemy,"flankRole",1);
            Vector3 target=enemy.Position+Vector3.forward*22f;
            Vector3 heading=enemy.PlanInsectApproach(target,Vector3.forward,22f);
            Vector3 waypoint=(Vector3)Field(enemy,"flankWaypoint");
            Require(heading.x>.1f && heading.z>.7f,"Flank does not advance laterally toward a waypoint");
            enemy.transform.position+=Vector3.right*2f;
            Vector3 radial=(target-enemy.Position).normalized;
            enemy.PlanInsectApproach(target,radial,Vector3.Distance(target,enemy.Position));
            Require((Vector3)Field(enemy,"flankWaypoint")==waypoint,"Waypoint rotates around current player radial every frame");
            Set(enemy,"flankDeadline",Time.time-.01f);
            Require(Vector3.Distance(enemy.PlanInsectApproach(target,radial,20f),radial)<.001f,"Expired flank did not commit to direct pursuit");
            Set(enemy,"flankCompleted",false);
            Require(Vector3.Distance(enemy.PlanInsectApproach(target,Vector3.forward,3.5f),Vector3.forward)<.001f,"Nearby insects still orbit");
            Debug.Log("ENEMY_FINITE_FLANK_PASS fixedWorldPoint=PASS timeoutDirect=PASS nearDirect=PASS");
        }

        private EnemyPartHitbox FindPart(EnemyController enemy,EnemyPartKind kind,string key=null)
        {
            foreach(EnemyPartHitbox hitbox in enemy.GetComponentsInChildren<EnemyPartHitbox>())
                if(hitbox.Kind==kind && (key==null || hitbox.Owner.GetPartKey(hitbox.PartIndex)==key)) return hitbox;
            throw new InvalidOperationException("Missing "+kind+" part for "+enemy.Kind);
        }
        private RaycastHit Aim(EnemyController enemy,EnemyPartHitbox part)
        {
            Physics.SyncTransforms();
            Vector3 center=part.GetComponent<Collider>().bounds.center;
            var diagnostics=new List<string>();
            foreach(Vector3 side in new[]{Vector3.forward,Vector3.right,Vector3.left,Vector3.up,Vector3.back})
            {
                Ray ray=new Ray(center+side*6f,-side);
                if(!Physics.Raycast(ray,out RaycastHit hit,12f,~0,QueryTriggerInteraction.Collide))
                { diagnostics.Add("side="+side+" no hit"); continue; }
                if(hit.collider.GetComponentInParent<EnemyController>()!=enemy)
                { diagnostics.Add("side="+side+" blocked="+hit.collider.name+" point="+hit.point); continue; }
                EnemyPartHitbox resolved=enemy.PartDamage.ResolveHit(hit,-side);
                if(resolved!=null && resolved.PartIndex==part.PartIndex)
                {
                    aimedDirection=-side;
                    if(part.Kind==EnemyPartKind.Armor) Debug.Log("ENEMY_ARMOR_ACTUAL_RAY kind="+enemy.Kind+" side="+side+" point="+hit.point
                        +" panel="+part.GetComponent<Collider>().bounds+" attached="+part.transform.parent.name+" capsule="+enemy.GetComponent<CharacterController>().bounds);
                    return hit;
                }
                diagnostics.Add("side="+side+" first="+hit.collider.name+" point="+hit.point+" resolved="+(resolved!=null?resolved.Owner.GetPartKey(resolved.PartIndex):"none"));
            }
            throw new InvalidOperationException("Real physics ray cannot hit "+enemy.Kind+"/"+part.Owner.GetPartKey(part.PartIndex)
                +" target="+part.GetComponent<Collider>().bounds+" capsule="+enemy.GetComponent<CharacterController>().bounds+" probes="+string.Join("; ",diagnostics));
        }
        private void DestroyPart(EnemyController enemy,EnemyPartHitbox part)
        {
            RaycastHit hit=Aim(enemy,part);
            float raw=part.Owner.GetPartHealth(part.PartIndex)+1f;
            enemy.TakeHit(raw,hit,aimedDirection,ArmorClass.Heavy);
            Require(enemy.PartDamage.IsPartDestroyed(part.PartIndex),"Actual ray did not destroy aimed anatomical part");
            Require(part.GetComponent<Collider>().enabled==(part.Kind==EnemyPartKind.Armor),"Destroyed anatomy has incorrect wound/collider state");
        }

        private IEnumerator ValidatePartHits()
        {
            EnemyController bug=Spawn(EnemyKind.Warrior,Vector3.forward*8f);
            SkinnedMeshRenderer near=Array.Find(bug.GetComponentsInChildren<SkinnedMeshRenderer>(),r=>r.name.EndsWith("LOD0"));
            int originalTriangles=near.sharedMesh.triangles.Length;
            EnemyPartHitbox leg=FindPart(bug,EnemyPartKind.Leg);
            DestroyPart(bug,leg);
            Require(!bug.IsDead && bug.PartDamage.MovementMultiplier<.99f && near.sharedMesh.triangles.Length<originalTriangles,
                "Leg does not disappear / impair locomotion");
            Require(bug.GetComponentsInChildren<SkinnedMeshRenderer>().Length==2,"Dismemberment multiplies skin draw calls");
            EnemyController robot=Spawn(EnemyKind.Devastator,Vector3.right*16f);
            DestroyPart(robot,FindPart(robot,EnemyPartKind.Weapon,"Weapon.R"));
            Require(!robot.IsDead && !robot.CanUseRangedWeapon,"Destroyed cannon still fires");
            EnemyController armored=Spawn(EnemyKind.Charger,Vector3.right*32f);
            ArmorClass before=armored.ArmorTier;
            AuditImportedShell(armored);
            Require(armored.PartDamage.ArmorAttachmentTriangleCount>0,"Shell has no dependent trim classification");
            EnemyPartHitbox left=FindPart(armored,EnemyPartKind.Armor,"Armor.L");
            EnemyPartHitbox right=FindPart(armored,EnemyPartKind.Armor,"Armor.R");
            float rightHealth=right.Owner.GetPartHealth(right.PartIndex);
            RaycastHit protectedHit=Aim(armored,left);float protectedStart=armored.HealthNormalized;
            armored.TakeHit(10f,protectedHit,aimedDirection,ArmorClass.Light);
            float protectedLoss=protectedStart-armored.HealthNormalized;
            var skins=armored.GetComponentsInChildren<SkinnedMeshRenderer>();
            var sources=new Mesh[skins.Length];var counts=new int[skins.Length];
            for(int i=0;i<skins.Length;i++){sources[i]=skins[i].sharedMesh;counts[i]=sources[i].triangles.Length;}
            DestroyPart(armored,left);
            Require(!armored.IsDead && armored.ArmorTier==before && !right.Owner.IsPartDestroyed(right.PartIndex)
                && Mathf.Approximately(rightHealth,right.Owner.GetPartHealth(right.PartIndex)),"One plate removed protection/health of another plate");
            RaycastHit woundHit=Aim(armored,left);float woundStart=armored.HealthNormalized;
            armored.TakeHit(10f,woundHit,aimedDirection,ArmorClass.Light);
            Require(woundStart-armored.HealthNormalized>protectedLoss*2f,"Exposed local wound does not take more damage");
            for(int i=0;i<skins.Length;i++)Require(skins[i].sharedMesh.triangles.Length<counts[i]
                && sources[i].triangles.Length==counts[i],"Armor variant lost LOD consistency or changed source");
            Debug.Log("INDEPENDENT_ARMOR_PASS sectors=3 actualRay=PASS neighbourHealth=UNCHANGED protectedTier=UNCHANGED exposedDamage=INCREASED lods=2");
            EnemyController trooper=Spawn(EnemyKind.Trooper,Vector3.right*48f);
            DestroyPart(trooper,FindPart(trooper,EnemyPartKind.Head));
            Require(trooper.IsDead,"Destroyed robot head did not end combat / cleanup graph");
            EnemyController gunship=Spawn(EnemyKind.Gunship,new Vector3(62f,5f,0f));
            DestroyPart(gunship,FindPart(gunship,EnemyPartKind.Leg,"Leg.LEngine"));
            Require(!gunship.IsDead && gunship.PartDamage.HasFlightSupport,"Single surviving engine cannot support gunship");
            DestroyPart(gunship,FindPart(gunship,EnemyPartKind.Leg,"Leg.REngine"));
            Require(gunship.IsDead && !gunship.PartDamage.HasFlightSupport,"Gunship keeps hovering after both engines are destroyed");
            EnemyController shrieker=Spawn(EnemyKind.Shrieker,new Vector3(78f,3f,0f));
            DestroyPart(shrieker,FindPart(shrieker,EnemyPartKind.Leg,"Leg.LEngine"));
            Require(!shrieker.IsDead,"Single wing loss immediately kills instead of impairing shrieker");
            DestroyPart(shrieker,FindPart(shrieker,EnemyPartKind.Leg,"Leg.REngine"));
            Require(shrieker.IsDead,"Shrieker stays airborne without either wing");
            yield return new WaitForSeconds(.13f);
            Capture(bug,"SeveredLeg"); Capture(robot,"DestroyedCannon"); Capture(armored,"BrokenShell");
            foreach(EnemyKind kind in new[]{EnemyKind.Devastator,EnemyKind.Hulk,EnemyKind.AnnihilatorTank})
            {
                EnemyController mechanical=Spawn(kind,new Vector3(95f,0f,kind==EnemyKind.Devastator?0f:kind==EnemyKind.Hulk?16f:32f));
                EnemyPartHitbox l=FindPart(mechanical,EnemyPartKind.Armor,"Armor.L");
                EnemyPartHitbox r=FindPart(mechanical,EnemyPartKind.Armor,"Armor.R");
                ArmorClass protectedTier=mechanical.ArmorTier;float untouched=r.Owner.GetPartHealth(r.PartIndex);
                DestroyPart(mechanical,l);
                Require(mechanical.ArmorTier==protectedTier && !r.Owner.IsPartDestroyed(r.PartIndex)
                    && Mathf.Approximately(untouched,r.Owner.GetPartHealth(r.PartIndex)),kind+" side damage stripped neighbouring plate");
                RaycastHit exposed=Aim(mechanical,l);float health=mechanical.HealthNormalized;
                mechanical.TakeHit(10f,exposed,aimedDirection,ArmorClass.Light);
                Require(health-mechanical.HealthNormalized>5f/mechanical.MaximumHealth,kind+" exposed robot plate remains armored");
                yield return new WaitForSeconds(.13f);
                Capture(mechanical,"BrokenSideArmor");
                Debug.Log("MECHANICAL_LOCAL_ARMOR_PASS kind="+kind+" actualSideRay=PASS intactNeighbour=PASS exposedDamage=PASS");
            }
            Debug.Log("ENEMY_PART_DAMAGE_PASS legMeshAndSpeed=PASS weaponAttack=DISABLED localShellArmor=EXPOSED otherPlates=PROTECTED head=LETHAL");
        }

        private void AuditImportedShell(EnemyController enemy)
        {
            SkinnedMeshRenderer skin=Array.Find(enemy.GetComponentsInChildren<SkinnedMeshRenderer>(),r=>r.name.EndsWith("LOD0"));
            EnemyPartGeometry.Geometry geometry=EnemyPartGeometry.GetGeometry(skin,enemy.Kind,enemy.transform.Find("Body"));
            int armor=geometry.Definitions.FindIndex(d=>d.Kind==EnemyPartKind.Armor),dark=0,rim=0;
            for(int triangle=0;triangle<geometry.TriangleParts.Length;triangle++)
            {
                int part=geometry.TriangleParts[triangle];
                if(part<0 || geometry.Definitions[part].Kind!=EnemyPartKind.Armor) continue;
                int offset=triangle*3;
                float v=(geometry.Uv[geometry.Triangles[offset]].y+geometry.Uv[geometry.Triangles[offset+1]].y+geometry.Uv[geometry.Triangles[offset+2]].y)/3f;
                if(v>.025f&&v<.31f) dark++;
                if(v>.575f&&v<.72f) rim++;
            }
            Require(dark>0 && rim>0,"Imported Charger shell excludes either primary dark plates or dependent ochre rims");
            foreach(EnemyPartHitbox region in enemy.GetComponentsInChildren<EnemyPartHitbox>())
                if(region.Kind==EnemyPartKind.Armor) Debug.Log("ENEMY_ARMOR_PANEL kind="+enemy.Kind+" bone="+region.transform.parent.name+" fit="+region.GetComponent<Collider>().bounds);
            Debug.Log("ENEMY_IMPORTED_ARMOR_BANDS kind="+enemy.Kind+" primaryDark="+dark+" ochreRims="+rim+" panels="+geometry.ArmorRegions.Count+" mesh="+skin.sharedMesh.name);
        }

        private void ValidateCapsuleContinuation()
        {
            EnemyController robot=Spawn(EnemyKind.Trooper,new Vector3(0f,0f,18f));
            robot.GetComponent<CharacterController>().Move(Vector3.down*.05f);
            Physics.SyncTransforms();
            CharacterController capsule=robot.GetComponent<CharacterController>();
            bool found=false;
            foreach(EnemyPartHitbox part in robot.GetComponentsInChildren<EnemyPartHitbox>())
            {
                if(part.Kind==EnemyPartKind.Armor) continue;
                Vector3 center=part.GetComponent<Collider>().bounds.center;
                foreach(Vector3 side in new[]{Vector3.forward,Vector3.back,Vector3.right,Vector3.left,Vector3.up})
                {
                    Ray ray=new Ray(center+side*3f,-side);
                    if(!Physics.Raycast(ray,out RaycastHit broad,6f,~0,QueryTriggerInteraction.Ignore) || broad.collider!=capsule) continue;
                    EnemyPartHitbox resolved=robot.PartDamage.ResolveHit(broad,-side);
                    if(resolved!=null && resolved.PartIndex==part.PartIndex)
                    {
                        found=true;
                        Debug.Log("ENEMY_CAPSULE_CONTINUATION_PASS part="+part.Owner.GetPartKey(part.PartIndex)
                            +" capsule="+capsule.bounds+" anatomy="+part.GetComponent<Collider>().bounds);
                        break;
                    }
                }
                if(found) break;
            }
            Require(found,"No real movement-capsule ray continues to an obscured anatomical part; capsule="+capsule.bounds);
        }

        private IEnumerator ValidateContinuousApproach()
        {
            // Terrain fixture stays inside real mission boundaries and outside existing
            // water regions; exercise the actual CC and full melee approach state.
            bool dry=false;
            for(int x=-220;x<=220 && !dry;x+=40)
                for(int z=-220;z<=220 && !dry;z+=40)
                {
                    dry=true;
                    for(int side=-1;side<=1;side++) for(int forward=-1;forward<=1;forward++)
                        if(MissionBuilder.GetWaterDepth(new Vector3(x+side*30f,0f,z+forward*30f))>.05f) dry=false;
                    if(dry) origin=new Vector3(x,80f,z);
                }
            Require(dry,"No dry terrain fixture for real pursuit");
            owner.Terrain.transform.position=origin+new Vector3(-150f,0f,-150f);
            game.Player.transform.position=origin;
            Physics.SyncTransforms();
            MethodInfo update=typeof(EnemyController).GetMethod("UpdateMelee",Private);
            float totalAngle=0f,maxStep=0f;
            foreach(int role in new[]{-1,1})
            {
                EnemyController enemy=Spawn(EnemyKind.Warrior,new Vector3(role*6f,.025f,-22f));
                Set(enemy,"flankRole",role); Set(enemy,"hasTarget",true);
                Set(enemy,"attackCooldown",0f);
                float previousAngle=Mathf.Atan2(enemy.Position.x-origin.x,enemy.Position.z-origin.z)*Mathf.Rad2Deg;
                float angularTravel=0f,closest=100f;
                for(int frame=0;frame<1000;frame++)
                {
                    Vector3 before=enemy.Position;
                    Vector3 offset=origin-before; offset.y=0f;
                    float distance=offset.magnitude;
                    closest=Mathf.Min(closest,distance);
                    if(distance<5f)
                    {
                        Vector3 planned=enemy.PlanInsectApproach(origin,offset.normalized,distance);
                        Require(Vector3.Dot(planned,offset.normalized)>.999f,"Close pursuit retains tangential spiral movement");
                    }
                    update.Invoke(enemy,new object[]{game.Player,offset.normalized,distance});
                    yield return null;
                    float step=Vector3.Distance(before,enemy.Position); maxStep=Mathf.Max(maxStep,step);
                    Require(step<.16f,"Pursuit teleported rather than moving continuously");
                    float angle=Mathf.Atan2(enemy.Position.x-origin.x,enemy.Position.z-origin.z)*Mathf.Rad2Deg;
                    if(distance>2.4f) angularTravel+=Mathf.Abs(Mathf.DeltaAngle(previousAngle,angle));
                    previousAngle=angle;
                    if((float)Field(enemy,"attackTimer")>0f) break;
                }
                Require(closest<2.3f && (float)Field(enemy,"attackTimer")>0f,"Insect never reaches and attacks player after finite flank");
                Require(angularTravel<130f,"Insect circles the player while approaching: "+angularTravel);
                totalAngle=Mathf.Max(totalAngle,angularTravel);
                Object.DestroyImmediate(enemy.gameObject);
            }
            Debug.Log("ENEMY_ACTUAL_PURSUIT_PASS roles=2 reachedAttackRange=PASS closeRadial=PASS angularTravelMax="+totalAngle.ToString("F2")+" continuousStepMax="+maxStep.ToString("F3"));
        }

        private void ValidateGeometrySharingAndDebrisBound()
        {
            EnemyController a=Spawn(EnemyKind.Warrior,new Vector3(0f,0f,32f));
            EnemyController b=Spawn(EnemyKind.Warrior,new Vector3(14f,0f,32f));
            int geometry=EnemyPartDamage.CachedGeometryCount;
            DestroyPart(a,FindPart(a,EnemyPartKind.Leg)); DestroyPart(b,FindPart(b,EnemyPartKind.Leg));
            SkinnedMeshRenderer skinA=Array.Find(a.GetComponentsInChildren<SkinnedMeshRenderer>(),r=>r.name.EndsWith("LOD0"));
            SkinnedMeshRenderer skinB=Array.Find(b.GetComponentsInChildren<SkinnedMeshRenderer>(),r=>r.name.EndsWith("LOD0"));
            Require(ReferenceEquals(skinA.sharedMesh,skinB.sharedMesh) && EnemyPartDamage.CachedGeometryCount==geometry,
                "Identical damage makes duplicated geometry per spawn");
            Mesh shared=skinB.sharedMesh; Object.DestroyImmediate(a.gameObject);
            Require(shared!=null && skinB.sharedMesh==shared,"Removing one damaged enemy destroys another's geometry");
            EnemyPartDebris debris=EnemyPartDebris.Get(owner.transform);
            for(int i=0;i<40;i++)
            {
                EnemyController target=Spawn(EnemyKind.Warrior,new Vector3((i%5)*14f,0f,60f+(i/5)*12f));
                DestroyPart(target,FindPart(target,EnemyPartKind.Leg));
            }
            Require(debris.SlotCount==EnemyPartDebris.Capacity && debris.ActiveCount<=EnemyPartDebris.Capacity,"Fragments grow without an upper bound");
            Require(EnemyPartDamage.CachedDamageMeshCount<=EnemyPartDamage.DamageMeshCacheLimit,"Shared damaged mesh cache exceeds its bound");
        }

        private void ValidateAssaultAdmission()
        {
            Set(owner,"recoveryUntil",Time.time+20f);
            Require(!owner.RequestObjectiveAssault(game.Player.transform.position),"Defense objective bypasses recovery suppression");
            Set(owner,"recoveryUntil",0f); Set(owner,"waveInProgress",true);
            Require(!owner.RequestObjectiveAssault(game.Player.transform.position),"Defense objective bypasses shared wave admission");
            Set(owner,"waveInProgress",false);
        }

        private void Capture(EnemyController enemy,string state)
        {
            Camera camera=new GameObject("Enemy anatomy review").AddComponent<Camera>();
            camera.enabled=false; camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camera.fieldOfView=42f; camera.farClipPlane=55f;
            camera.clearFlags=CameraClearFlags.SolidColor; camera.backgroundColor=new Color(.13f,.17f,.18f);
            Bounds bounds=new Bounds(enemy.Position+Vector3.up,Vector3.one*2f);
            foreach(SkinnedMeshRenderer skin in enemy.GetComponentsInChildren<SkinnedMeshRenderer>())
                if(skin.name.EndsWith("LOD0")) { bounds=skin.bounds; break; }
            float size=Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);
            camera.farClipPlane=Mathf.Max(10f,size*2.6f);
            camera.transform.position=bounds.center+new Vector3(.9f,.45f,1.4f).normalized*size*1.65f;
            camera.transform.LookAt(bounds.center);
            enemy.transform.Find("Body").GetComponent<LODGroup>().ForceLOD(0);
            string directory=Path.GetFullPath(Path.Combine(Application.dataPath,"..","Art","Enemies","Previews","Integrity"));
            Directory.CreateDirectory(directory);
            RenderTexture target=new RenderTexture(900,720,24); RenderTexture old=RenderTexture.active;
            Texture2D picture=new Texture2D(900,720,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=target; camera.Render(); RenderTexture.active=target;
                picture.ReadPixels(new Rect(0,0,900,720),0,0); picture.Apply();
                File.WriteAllBytes(Path.Combine(directory,enemy.Kind+"_"+state+".png"),picture.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active=old; camera.targetTexture=null;
                Object.DestroyImmediate(target); Object.DestroyImmediate(picture); Object.DestroyImmediate(camera.gameObject);
            }
        }
    }
}
