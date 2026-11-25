using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace MiniHelldivers
{
    public enum EnemyPartKind { Head, Leg, Weapon, Armor }

    [DisallowMultipleComponent]
    public sealed class EnemyPartDamage : MonoBehaviour
    {
        private sealed class Part
        {
            internal string Key;
            internal EnemyPartKind Kind;
            internal float Health;
            internal bool Destroyed;
            internal readonly List<EnemyPartHitbox> Hitboxes = new List<EnemyPartHitbox>(2);
        }
        private sealed class Skin
        {
            internal SkinnedMeshRenderer Renderer;
            internal EnemyPartGeometry.Geometry Geometry;
            internal EnemyPartGeometry.Variant Variant;
            internal Material[] Materials;
        }
        private readonly List<Part> parts = new List<Part>(12);
        private readonly List<Skin> skins = new List<Skin>(2);
        private EnemyController enemy;
        private ArmorClass intactArmor;
        private ulong destroyedMask;
        private int legCount, destroyedLegs, weaponCount, destroyedWeapons;
        public float MovementMultiplier { get { return legCount > 0 ? Mathf.Clamp(1f-(float)destroyedLegs/legCount*.9f, .28f, 1f) : 1f; } }
        public float AttackMultiplier { get { return weaponCount > 0 ? Mathf.Clamp(1f-(float)destroyedWeapons/weaponCount*.75f, .25f, 1f) : 1f; } }
        public bool HasRangedWeapon { get { return weaponCount == 0 || destroyedWeapons < weaponCount; } }
        public bool HasFlightSupport
        {
            get
            {
                bool flight=false;
                foreach(Part part in parts)
                    if(part.Key=="Leg.LEngine" || part.Key=="Leg.REngine")
                    { flight=true; if(!part.Destroyed) return true; }
                return !flight;
            }
        }
        public int DestroyedPartCount { get; private set; }
        public int PartCount { get { return parts.Count; } }
        public int RemainingArmorCount
        { get { int count=0; foreach(Part part in parts) if(part.Kind==EnemyPartKind.Armor && !part.Destroyed && part.Hitboxes.Count>0)count++; return count; } }
        internal ulong DestroyedMask { get { return destroyedMask; } }
        internal static int CachedGeometryCount { get { return EnemyPartGeometry.GeometryCount; } }
        internal static int CachedDamageMeshCount { get { return EnemyPartGeometry.CachedVariantCount; } }
        internal static int DamageMeshCacheLimit { get { return EnemyPartGeometry.VariantLimit; } }
        internal int ArmorAttachmentTriangleCount { get { return skins.Count>0 ? skins[0].Geometry.ArmorAttachmentTriangles : 0; } }

        internal void Initialize(EnemyController owner, Transform body, Transform oldHead)
        {
            enemy = owner;
            intactArmor = owner.ArmorTier;
            SkinnedMeshRenderer[] found = body.GetComponentsInChildren<SkinnedMeshRenderer>();
            Array.Sort(found, (a,b) => string.CompareOrdinal(a.name,b.name));
            foreach (SkinnedMeshRenderer renderer in found)
            {
                if (renderer.sharedMesh == null || !renderer.sharedMesh.isReadable) continue;
                EnemyPartGeometry.Geometry geometry = EnemyPartGeometry.GetGeometry(renderer, owner.Kind, body);
                skins.Add(new Skin { Renderer=renderer, Geometry=geometry, Materials=renderer.sharedMaterials });
            }
            if (skins.Count == 0) return;
            EnemyPartGeometry.Geometry near = skins[0].Geometry;
            foreach (EnemyPartGeometry.Definition definition in near.Definitions)
            {
                float share = definition.Kind == EnemyPartKind.Head ? .30f : definition.Kind == EnemyPartKind.Armor ? .12f
                    : definition.Kind == EnemyPartKind.Weapon ? .18f : .16f;
                parts.Add(new Part { Key=definition.Key, Kind=definition.Kind, Health=Mathf.Max(18f,owner.MaximumHealth*share) });
                if (definition.Kind == EnemyPartKind.Leg) legCount++;
                if (definition.Kind == EnemyPartKind.Weapon) weaponCount++;
            }
            // Old head box dimensions ignored FBX axes. Replace it with geometry-fitted
            // world-oriented anatomy boxes, then parent those boxes to the correct bone.
            if (oldHead != null)
            {
                Collider old = oldHead.GetComponent<Collider>();
                if (old != null) old.enabled = false;
            }
            Dictionary<string,Transform> bones = new Dictionary<string,Transform>();
            foreach (Transform bone in body.GetComponentsInChildren<Transform>()) bones[bone.name]=bone;
            for (int index=0;index<parts.Count;index++)
            {
                EnemyPartGeometry.Definition definition = near.Definitions[index];
                if (!definition.HasBounds) continue;
                if (definition.Kind == EnemyPartKind.Armor && near.ArmorRegions.Count > 0)
                {
                    foreach (EnemyPartGeometry.ArmorRegion panel in near.ArmorRegions)
                    {
                        if(panel.PartIndex!=index)continue;
                        Transform panelBone = bones.TryGetValue(panel.BoneName,out Transform attached) ? attached : body;
                        AddBoxHitbox(index,body,panelBone,panel.Bounds);
                    }
                    continue;
                }
                Transform bone = body;
                if (bones.TryGetValue(definition.BoneName, out Transform actual)) bone=actual;
                bool segmentedLeg = definition.Kind == EnemyPartKind.Leg && definition.BoneName.EndsWith(".Upper",StringComparison.Ordinal);
                if (segmentedLeg)
                {
                    string prefix=definition.BoneName.Substring(0,definition.BoneName.Length-6);
                    if (bones.TryGetValue(prefix+".Lower",out Transform knee) && bones.TryGetValue(prefix+".Foot",out Transform foot))
                    {
                        AddLegHitbox(index,bone,knee,owner.Faction==MissionFaction.Automatons?.15f:.12f);
                        AddLegHitbox(index,knee,foot,owner.Faction==MissionFaction.Automatons?.13f:.10f);
                        continue;
                    }
                }
                AddBoxHitbox(index,body,bone,definition.HitBounds);
            }
        }

        private void AddBoxHitbox(int index,Transform body,Transform bone,Bounds fit)
        {
            Vector3 size=fit.size;
            size.x=Mathf.Max(.10f,size.x); size.y=Mathf.Max(.10f,size.y); size.z=Mathf.Max(.10f,size.z);
            GameObject region=new GameObject(parts[index].Kind==EnemyPartKind.Head ? "Anatomical Head Hitbox" : parts[index].Key+" Hitbox");
            region.transform.SetPositionAndRotation(body.TransformPoint(fit.center),body.rotation);
            region.transform.SetParent(bone,true);
            BoxCollider box=region.AddComponent<BoxCollider>(); box.isTrigger=true; box.size=size;
            RegisterHitbox(region,index);
        }

        private void AddLegHitbox(int index, Transform start, Transform end, float radius)
        {
            Vector3 axis=end.position-start.position;
            GameObject region=new GameObject(parts[index].Key+" Segment Hitbox");
            region.transform.SetPositionAndRotation((start.position+end.position)*.5f,Quaternion.FromToRotation(Vector3.up,axis));
            region.transform.SetParent(start,true);
            CapsuleCollider capsule=region.AddComponent<CapsuleCollider>(); capsule.isTrigger=true;
            capsule.radius=radius*Mathf.Max(1f,enemy.Kind==EnemyKind.Titan?2.1f:enemy.Kind==EnemyKind.Charger?1.5f:1f);
            capsule.height=axis.magnitude+capsule.radius*1.3f;
            RegisterHitbox(region,index);
        }

        private void RegisterHitbox(GameObject region,int index)
        {
            EnemyPartHitbox hitbox=region.AddComponent<EnemyPartHitbox>(); hitbox.Owner=this; hitbox.PartIndex=index;
            parts[index].Hitboxes.Add(hitbox);
        }

        public EnemyPartKind GetPartKind(int index) { return parts[index].Kind; }
        public bool IsPartDestroyed(int index) { return index>=0 && index<parts.Count && parts[index].Destroyed; }
        internal string GetPartKey(int index) { return parts[index].Key; }
        internal float GetPartHealth(int index) { return parts[index].Health; }

        internal EnemyPartHitbox ResolveHit(RaycastHit hit, Vector3 direction)
        {
            EnemyPartHitbox direct=hit.collider!=null ? hit.collider.GetComponent<EnemyPartHitbox>() : null;
            if (direct!=null && direct.Owner==this && (!IsPartDestroyed(direct.PartIndex) || direct.Kind==EnemyPartKind.Armor)) return direct;
            // A movement capsule often lies in front of thin legs/arms. Continue the
            // same shot through that capsule to this enemy's anatomy (no auto-aim).
            Ray continuation=new Ray(hit.point-direction.normalized*.06f,direction.normalized);
            float nearest=float.MaxValue;
            EnemyPartHitbox best=null;
            float span=enemy.GetComponent<CharacterController>().radius*2f+2.2f;
            for(int p=0;p<parts.Count;p++)
            {
                if(parts[p].Destroyed && parts[p].Kind!=EnemyPartKind.Armor) continue;
                foreach(EnemyPartHitbox hitbox in parts[p].Hitboxes)
                {
                    Collider collider=hitbox.GetComponent<Collider>();
                    if(!collider.enabled) continue;
                    if((collider.ClosestPoint(continuation.origin)-continuation.origin).sqrMagnitude<.000001f)
                    { if(nearest>0f) { nearest=0f; best=hitbox; } }
                    else if(collider.Raycast(continuation,out RaycastHit anatomy,span) && anatomy.distance<nearest)
                    { nearest=anatomy.distance; best=hitbox; }
                }
            }
            return best;
        }

        internal void ApplyHit(int index,float raw,ArmorClass penetration,Vector3 point,Vector3 direction,
            out ArmorClass hitArmor,out float bodyMultiplier)
        {
            Part part=parts[index];
            bool mechanical=enemy.Faction==MissionFaction.Automatons;
            if(part.Kind==EnemyPartKind.Armor && part.Destroyed)
            { hitArmor=ArmorClass.Light; bodyMultiplier=1.30f; return; }
            hitArmor=part.Kind==EnemyPartKind.Armor ? intactArmor
                : part.Kind==EnemyPartKind.Head && (enemy.Kind==EnemyKind.Titan || enemy.Kind==EnemyKind.Charger || enemy.Kind==EnemyKind.HiveGuard) ? ArmorClass.Heavy
                : part.Kind==EnemyPartKind.Leg && intactArmor==ArmorClass.Heavy ? ArmorClass.Medium
                : part.Kind==EnemyPartKind.Weapon && intactArmor!=ArmorClass.Light ? ArmorClass.Medium : ArmorClass.Light;
            bodyMultiplier=part.Kind==EnemyPartKind.Head ? 1.65f : part.Kind==EnemyPartKind.Armor ? .50f
                : part.Kind==EnemyPartKind.Leg ? .52f : .58f;
            float dealt=Mathf.Max(.4f,raw*GameContent.GetArmorDamageMultiplier(penetration,hitArmor));
            part.Health-=dealt;
            if(part.Health>0f || part.Destroyed) return;
            part.Destroyed=true; DestroyedPartCount++; destroyedMask|=1UL<<index;
            if(part.Kind==EnemyPartKind.Leg) { destroyedLegs++; enemy.AnimationRig.DisableLimb(part.Key); }
            if(part.Kind==EnemyPartKind.Weapon) destroyedWeapons++;
            // The plate's thin trigger remains as its exposed wound. Limbs and weapons
            // disappear completely; other plates keep their own protection and health.
            if(part.Kind!=EnemyPartKind.Armor)
                foreach(EnemyPartHitbox hitbox in part.Hitboxes) hitbox.GetComponent<Collider>().enabled=false;
            enemy.NotifyPartDestroyed(part.Kind);
            // Bake only the severed subset, once; ordinary animation never BakeMeshes.
            Skin near=skins[0];
            EnemyPartDebris.Get(enemy.transform.parent).Emit(near.Renderer,near.Geometry,index,near.Materials,point,direction,mechanical);
            foreach(Skin skin in skins)
            {
                EnemyPartGeometry.Release(skin.Variant);
                skin.Variant=EnemyPartGeometry.Acquire(skin.Geometry,destroyedMask);
                skin.Renderer.sharedMesh=skin.Variant.Mesh;
            }
            ShootingEffects effects=enemy.GetComponentInParent<ShootingEffects>();
            if(effects!=null) effects.PartBreak(point,-direction,mechanical);
        }

        internal bool IsSocketFunctional(int socketIndex)
        {
            if(weaponCount==0) return true;
            string key=socketIndex%2==0 && weaponCount>1 ? "Weapon.L" : "Weapon.R";
            foreach(Part part in parts) if(part.Key==key) return !part.Destroyed;
            return HasRangedWeapon;
        }

        private void OnDestroy()
        {
            foreach(Skin skin in skins) EnemyPartGeometry.Release(skin.Variant);
        }
    }

    internal static class EnemyPartGeometry
    {
        internal const int VariantLimit=64;
        internal sealed class Definition
        {
            internal string Key,BoneName;
            internal EnemyPartKind Kind;
            internal Bounds Bounds,HitBounds;
            internal bool HasBounds,HasHitBounds;
        }
        internal sealed class Geometry
        {
            internal Mesh Source;
            internal Vector3[] Vertices,Normals;
            internal Vector4[] Tangents;
            internal Vector2[] Uv;
            internal BoneWeight[] Weights;
            internal int[] TriangleParts;
            internal int[] TriangleSlots;
            internal int SlotCount;
            internal int[] Triangles;
            internal Matrix4x4[] Bindposes;
            internal int ArmorAttachmentTriangles;
            internal readonly List<Definition> Definitions=new List<Definition>(12);
            internal readonly List<ArmorRegion> ArmorRegions=new List<ArmorRegion>(3);
        }
        internal sealed class ArmorRegion
        {
            internal string BoneName;
            internal Bounds Bounds;
            internal int PartIndex;
        }
        internal sealed class Variant
        {
            internal Mesh Mesh;
            internal Geometry Geometry;
            internal ulong Mask;
            internal int References;
            internal bool Cached;
        }
        private static readonly Dictionary<Mesh,Geometry> geometries=new Dictionary<Mesh,Geometry>();
        private static readonly List<Variant> variants=new List<Variant>(VariantLimit);
        internal static int GeometryCount { get { return geometries.Count; } }
        internal static int CachedVariantCount { get { return variants.Count; } }

        internal static Geometry GetGeometry(SkinnedMeshRenderer skin,EnemyKind kind,Transform body)
        {
            Mesh source=skin.sharedMesh;
            if(geometries.TryGetValue(source,out Geometry cached)) return cached;
            Geometry geometry=new Geometry { Source=source,Vertices=source.vertices,Normals=source.normals,Tangents=source.tangents,
                Uv=source.uv,Weights=source.boneWeights,Triangles=source.triangles,Bindposes=source.bindposes, SlotCount=source.subMeshCount };
            geometry.TriangleSlots=new int[geometry.Triangles.Length/3];
            for(int slot=0, start=0;slot<geometry.SlotCount;slot++)
            {
                int end=start+(int)source.GetIndexCount(slot)/3;
                for(int t=start;t<end;t++) geometry.TriangleSlots[t]=slot;
                start=end;
            }
            Transform[] bones=skin.bones;
            // Stable part indices across LODs, including tiny components simplified away.
            var keys=new SortedDictionary<string,Definition>(StringComparer.Ordinal);
            keys["Head"]=new Definition{Key="Head",BoneName=kind==EnemyKind.AnnihilatorTank||kind==EnemyKind.Gunship?"Turret Joint":"Head Joint",Kind=EnemyPartKind.Head};
            keys["Armor"]=new Definition{Key="Armor",BoneName=GameContent.GetEnemyFaction(kind)==MissionFaction.Terminids?"Thorax":"Chest",Kind=EnemyPartKind.Armor};
            foreach(string side in new[]{"L","R"})
                keys["Armor."+side]=new Definition{Key="Armor."+side,BoneName=keys["Armor"].BoneName,Kind=EnemyPartKind.Armor};
            foreach(Transform bone in body.GetComponentsInChildren<Transform>())
            {
                string key=BoneKey(bone,kind);
                if(key==null || keys.ContainsKey(key) || key=="Head") continue;
                keys[key]=new Definition{Key=key,BoneName=bone.name.StartsWith("Leg.",StringComparison.Ordinal)?key+".Upper":bone.name,
                    Kind=key.StartsWith("Weapon",StringComparison.Ordinal)?EnemyPartKind.Weapon:EnemyPartKind.Leg};
            }
            bool rocket=kind==EnemyKind.RocketTrooper||kind==EnemyKind.RocketDevastator;
            bool strider=kind==EnemyKind.ScoutStrider;
            if(rocket||strider)
                foreach(string side in new[]{"L","R"}) keys["Weapon."+side]=new Definition{Key="Weapon."+side,BoneName="Chest",Kind=EnemyPartKind.Weapon};
            if(kind==EnemyKind.AnnihilatorTank)
                foreach(string side in new[]{"L","R"}) keys["Leg."+side+"Track"]=new Definition{Key="Leg."+side+"Track",BoneName="Root",Kind=EnemyPartKind.Leg};
            if(kind==EnemyKind.Gunship)
                foreach(string side in new[]{"L","R"}) keys["Weapon."+side]=new Definition{Key="Weapon."+side,BoneName="Barrel Recoil",Kind=EnemyPartKind.Weapon};
            var indices=new Dictionary<string,int>();
            foreach(var item in keys) { indices[item.Key]=geometry.Definitions.Count; geometry.Definitions.Add(item.Value); }
            Matrix4x4 toBody=body.worldToLocalMatrix*skin.transform.localToWorldMatrix;
            string[] boneKeys=new string[bones.Length];
            for(int index=0;index<bones.Length;index++) boneKeys[index]=BoneKey(bones[index],kind);
            geometry.TriangleParts=new int[geometry.Triangles.Length/3];
            var armorRegions=new Dictionary<string,ArmorRegion>();
            for(int t=0;t<geometry.TriangleParts.Length;t++)
            {
                int a=geometry.Triangles[t*3],b=geometry.Triangles[t*3+1],c=geometry.Triangles[t*3+2];
                int boneIndex=geometry.Weights[a].boneIndex0;
                Transform bone=boneIndex<bones.Length?bones[boneIndex]:null;
                Vector3 center=toBody.MultiplyPoint3x4((geometry.Vertices[a]+geometry.Vertices[b]+geometry.Vertices[c])/3f);
                float uv=geometry.Uv.Length==geometry.Vertices.Length?(geometry.Uv[a].y+geometry.Uv[b].y+geometry.Uv[c].y)/3f:0f;
                string key=bone!=null?boneKeys[boneIndex]:null;
                if(kind==EnemyKind.AnnihilatorTank && key==null && Mathf.Abs(center.x)>1.18f && center.y<.83f) key=center.x<0f?"Leg.LTrack":"Leg.RTrack";
                if(rocket && key==null && Mathf.Abs(center.x)>.25f && center.y>(kind==EnemyKind.RocketTrooper?1.48f:1.6f)) key=center.x<0f?"Weapon.L":"Weapon.R";
                if(strider && key==null && center.z>.66f && Mathf.Abs(center.x)<.36f) key=center.x<0f?"Weapon.L":"Weapon.R";
                if(kind==EnemyKind.Gunship && key=="Weapon.R") key=center.x<0f?"Weapon.L":"Weapon.R";
                // Remove actual outer plates while retaining rubber torso / soft abdomen.
                bool organic=GameContent.GetEnemyFaction(kind)==MissionFaction.Terminids;
                if(key==null && (geometry.TriangleSlots[t]==0 ? IsArmorSurface(kind,uv) : uv>.04f && uv<.30f))
                {
                    key="Armor";
                    if(organic && kind==EnemyKind.Charger && uv>.575f && uv<.72f) geometry.ArmorAttachmentTriangles++;
                }
                int partIndex=key!=null && indices.TryGetValue(key,out int found)?found:-1;
                geometry.TriangleParts[t]=partIndex;
                // The close detail shares its owning part and material, but the
                // original body mesh alone defines gameplay hit volumes.
                if(partIndex<0 || geometry.TriangleSlots[t]!=0) continue;
                Definition definition=geometry.Definitions[partIndex];
                for(int corner=0;corner<3;corner++)
                {
                    int vertex=corner==0?a:corner==1?b:c;
                    Vector3 value=toBody.MultiplyPoint3x4(geometry.Vertices[vertex]);
                    if(!definition.HasBounds) { definition.Bounds=new Bounds(value,Vector3.zero); definition.HasBounds=true; }
                    else definition.Bounds.Encapsulate(value);
                    // Exclude horns, jaws and antennae from the small head aim region.
                    if(definition.Kind!=EnemyPartKind.Head || bone!=null && bone.name==definition.BoneName)
                    {
                        if(!definition.HasHitBounds) { definition.HitBounds=new Bounds(value,Vector3.zero); definition.HasHitBounds=true; }
                        else definition.HitBounds.Encapsulate(value);
                    }
                    if(definition.Kind==EnemyPartKind.Armor)
                    {
                        string ownerBone=bone!=null?bone.name:definition.BoneName;
                        if(!armorRegions.TryGetValue(ownerBone,out ArmorRegion panel))
                        { panel=new ArmorRegion{BoneName=ownerBone,Bounds=new Bounds(value,Vector3.zero)}; armorRegions[ownerBone]=panel; }
                        else panel.Bounds.Encapsulate(value);
                    }
                }
            }
            AssignArmorTrim(geometry,toBody,indices["Armor"]);
            SplitArmorPanels(geometry,toBody,bones,indices,armorRegions);
            FitArmorRegions(geometry,armorRegions,GameContent.GetEnemyFaction(kind)==MissionFaction.Terminids
                || kind==EnemyKind.AnnihilatorTank);
            foreach(Definition definition in geometry.Definitions)
            {
                if(!definition.HasHitBounds) definition.HitBounds=definition.Bounds;
                if(definition.Kind==EnemyPartKind.Armor)
                {
                    // Keep a shell target on the visible front; a bounding box around all
                    // plating would shield legs, head and weapons from every incoming ray.
                    Bounds fit=definition.HitBounds;
                    fit.center=new Vector3(fit.center.x,fit.center.y,fit.max.z-.045f);
                    fit.size=new Vector3(Mathf.Max(.2f,fit.size.x*.62f),Mathf.Max(.15f,fit.size.y*.60f),.14f);
                    definition.HitBounds=fit;
                }
            }
            geometries[source]=geometry;
            return geometry;
        }

        private static void SplitArmorPanels(Geometry geometry,Matrix4x4 toBody,Transform[] bones,
            Dictionary<string,int> indices,Dictionary<string,ArmorRegion> panels)
        {
            int centerIndex=indices["Armor"];
            Definition envelope=geometry.Definitions[centerIndex];
            if(!envelope.HasBounds)return;
            float centerX=envelope.Bounds.center.x;
            float split=Mathf.Max(.06f,envelope.Bounds.extents.x*.30f);
            foreach(Definition definition in geometry.Definitions)
                if(definition.Kind==EnemyPartKind.Armor){definition.HasBounds=false;definition.HasHitBounds=false;}
            panels.Clear();
            for(int t=0;t<geometry.TriangleParts.Length;t++)
            {
                if(geometry.TriangleParts[t]!=centerIndex)continue;
                int a=geometry.Triangles[t*3],b=geometry.Triangles[t*3+1],c=geometry.Triangles[t*3+2];
                float x=toBody.MultiplyPoint3x4((geometry.Vertices[a]+geometry.Vertices[b]+geometry.Vertices[c])/3f).x-centerX;
                int part=x < -split ? indices["Armor.L"] : x > split ? indices["Armor.R"] : centerIndex;
                geometry.TriangleParts[t]=part;
                Definition definition=geometry.Definitions[part];
                int boneIndex=geometry.Weights[a].boneIndex0;
                string boneName=boneIndex<bones.Length?bones[boneIndex].name:definition.BoneName;
                string regionKey=definition.Key+"/"+boneName;
                for(int corner=0;corner<3;corner++)
                {
                    Vector3 value=toBody.MultiplyPoint3x4(geometry.Vertices[geometry.Triangles[t*3+corner]]);
                    if(!definition.HasBounds){definition.Bounds=new Bounds(value,Vector3.zero);definition.HasBounds=true;}
                    else definition.Bounds.Encapsulate(value);
                    if(!panels.TryGetValue(regionKey,out ArmorRegion panel))
                    {panel=new ArmorRegion{BoneName=boneName,PartIndex=part,Bounds=new Bounds(value,Vector3.zero)};panels[regionKey]=panel;}
                    else panel.Bounds.Encapsulate(value);
                }
            }
            // Large low-poly hull faces can span two sectors even when their triangle
            // centroid belongs to only one. Keep the shot proxies inside their own
            // sector so opposite sides cannot overlap or steal each other's hits.
            foreach(ArmorRegion panel in panels.Values)
                panel.Bounds=ClipArmorBounds(panel.Bounds,geometry.Definitions[panel.PartIndex].Key,centerX,split);
            foreach(Definition definition in geometry.Definitions)
                if(definition.Kind==EnemyPartKind.Armor && definition.HasBounds)
                    definition.Bounds=ClipArmorBounds(definition.Bounds,definition.Key,centerX,split);
        }

        private static Bounds ClipArmorBounds(Bounds bounds,string key,float center,float split)
        {
            Vector3 min=bounds.min,max=bounds.max;
            if(key=="Armor.L")max.x=Mathf.Min(max.x,center-split);
            else if(key=="Armor.R")min.x=Mathf.Max(min.x,center+split);
            else{min.x=Mathf.Max(min.x,center-split);max.x=Mathf.Min(max.x,center+split);}
            Bounds fit=new Bounds();fit.SetMinMax(min,max);return fit;
        }

        private static void FitArmorRegions(Geometry geometry,Dictionary<string,ArmorRegion> panels,bool organic)
        {
            var largest=new List<ArmorRegion>(panels.Values);
            largest.Sort((a,b)=>PanelArea(b.Bounds,organic).CompareTo(PanelArea(a.Bounds,organic)));
            var counts=new Dictionary<int,int>();
            for(int index=0;index<largest.Count;index++)
            {
                ArmorRegion panel=largest[index]; Bounds fit=panel.Bounds;
                counts.TryGetValue(panel.PartIndex,out int count);
                if(count>=2)continue;
                counts[panel.PartIndex]=count+1;
                if(organic)
                {
                    // Back plates and tank deck plates are exposed from above.
                    // Side targets on a low tank hull would be buried inside its tracks.
                    fit.center=new Vector3(fit.center.x,fit.max.y-.065f,fit.center.z);
                    fit.size=new Vector3(Mathf.Max(.14f,fit.size.x*.66f),.16f,Mathf.Max(.16f,fit.size.z*.72f));
                }
                else
                {
                    string key=geometry.Definitions[panel.PartIndex].Key;
                    if(key=="Armor")
                    {
                        fit.center=new Vector3(fit.center.x,fit.center.y,fit.max.z-.045f);
                        fit.size=new Vector3(Mathf.Max(.14f,fit.size.x*.65f),Mathf.Max(.14f,fit.size.y*.72f),.14f);
                    }
                    else
                    {
                        fit.center=new Vector3(key=="Armor.L"?fit.min.x+.04f:fit.max.x-.04f,fit.center.y,fit.center.z);
                        fit.size=new Vector3(.14f,Mathf.Max(.14f,fit.size.y*.68f),Mathf.Max(.14f,fit.size.z*.68f));
                    }
                }
                geometry.ArmorRegions.Add(new ArmorRegion{BoneName=panel.BoneName,Bounds=fit,PartIndex=panel.PartIndex});
            }
        }
        private static float PanelArea(Bounds bounds,bool organic)
        { return bounds.size.x*(organic?bounds.size.z:bounds.size.y); }

        private static void AssignArmorTrim(Geometry geometry,Matrix4x4 toBody,int armorIndex)
        {
            Definition armor=geometry.Definitions[armorIndex];
            if(!armor.HasBounds) return;
            // Joined FBXs preserve separate authored pieces but may split vertices
            // at UV / hard-normal seams. Weld positions only for this anatomy audit,
            // so a torso box cannot be mistaken for six thin decorative sheets.
            int count=geometry.Vertices.Length;
            int[] parent=new int[count];
            var welded=new Dictionary<Vector3Int,int>(count);
            for(int vertex=0;vertex<count;vertex++)
            {
                parent[vertex]=vertex;
                Vector3 point=geometry.Vertices[vertex];
                Vector3Int key=new Vector3Int(Mathf.RoundToInt(point.x*100000f),Mathf.RoundToInt(point.y*100000f),Mathf.RoundToInt(point.z*100000f));
                if(welded.TryGetValue(key,out int other)) Join(parent,vertex,other); else welded[key]=vertex;
            }
            for(int triangle=0;triangle<geometry.TriangleParts.Length;triangle++)
            {
                int index=triangle*3;
                Join(parent,geometry.Triangles[index],geometry.Triangles[index+1]);
                Join(parent,geometry.Triangles[index],geometry.Triangles[index+2]);
            }
            var bounds=new Dictionary<int,Bounds>();
            for(int vertex=0;vertex<count;vertex++)
            {
                int component=Find(parent,vertex);
                Vector3 point=toBody.MultiplyPoint3x4(geometry.Vertices[vertex]);
                if(bounds.TryGetValue(component,out Bounds fit)) { fit.Encapsulate(point); bounds[component]=fit; }
                else bounds[component]=new Bounds(point,Vector3.zero);
            }
            Bounds envelope=armor.Bounds; envelope.Expand(.24f);
            for(int triangle=0;triangle<geometry.TriangleParts.Length;triangle++)
            {
                if(geometry.TriangleParts[triangle]>=0) continue;
                int a=geometry.Triangles[triangle*3],b=geometry.Triangles[triangle*3+1],c=geometry.Triangles[triangle*3+2];
                if(geometry.Uv.Length<=Mathf.Max(a,Mathf.Max(b,c))) continue;
                float uv=(geometry.Uv[a].y+geometry.Uv[b].y+geometry.Uv[c].y)/3f;
                if(uv<.32f || uv>.565f) continue; // Thin steel / dark seam attachments.
                Bounds component=bounds[Find(parent,a)];
                float thickness=Mathf.Min(component.size.x,Mathf.Min(component.size.y,component.size.z));
                if(thickness>.085f || !envelope.Contains(component.center)) continue;
                geometry.TriangleParts[triangle]=armorIndex;
                geometry.ArmorAttachmentTriangles++;
            }
        }

        private static bool IsArmorSurface(EnemyKind kind,float uv)
        {
            if(GameContent.GetEnemyFaction(kind)==MissionFaction.Automatons) return uv>.025f && uv<.31f;
            // The roster uses distinct atlas bands for heavy dark plates, green
            // chitin and ochre growth rims. A bile reservoir / caller's glands are
            // soft anatomy, not removable armor that would strand their vents.
            if(kind==EnemyKind.Scavenger || kind==EnemyKind.BileSpewer || kind==EnemyKind.PheromoneCaller) return false;
            bool ochre=uv>.575f && uv<.72f;
            if(kind==EnemyKind.Charger) return ochre || uv>.025f && uv<.31f;
            if(kind==EnemyKind.Warrior || kind==EnemyKind.HiveGuard || kind==EnemyKind.BroodCommander || kind==EnemyKind.Titan)
                return ochre || uv>.735f && uv<.83f;
            return ochre;
        }

        private static int Find(int[] parent,int index)
        {
            int root=index;
            while(parent[root]!=root) root=parent[root];
            while(parent[index]!=index) { int next=parent[index]; parent[index]=root; index=next; }
            return root;
        }
        private static void Join(int[] parent,int a,int b)
        {
            int left=Find(parent,a),right=Find(parent,b);
            if(left!=right) parent[left]=right;
        }

        private static string BoneKey(Transform bone,EnemyKind kind)
        {
            string name=bone.name;
            if(name.StartsWith("Leg.",StringComparison.Ordinal)) return name.Substring(0,name.LastIndexOf('.'));
            if(name.StartsWith("Wheel.",StringComparison.Ordinal)) return name.Contains(".L.")?"Leg.LTrack":"Leg.RTrack";
            if(name.StartsWith("Wing.",StringComparison.Ordinal) && (kind==EnemyKind.Gunship||kind==EnemyKind.Shrieker)) return name.EndsWith("L",StringComparison.Ordinal)?"Leg.LEngine":"Leg.REngine";
            if(name=="Barrel Recoil") return "Weapon.R";
            bool mechanical=GameContent.GetEnemyFaction(kind)==MissionFaction.Automatons;
            if(mechanical && name.StartsWith("Forearm.",StringComparison.Ordinal))
            {
                bool both=kind==EnemyKind.Hulk||kind==EnemyKind.Berserker;
                if(both||name=="Forearm.R") return name.EndsWith("L",StringComparison.Ordinal)?"Weapon.L":"Weapon.R";
            }
            for(Transform parent=bone;parent!=null;parent=parent.parent)
                if(parent.name=="Head Joint" || parent.name=="Turret Joint") return "Head";
            return null;
        }

        internal static Variant Acquire(Geometry geometry,ulong mask)
        {
            foreach(Variant existing in variants) if(existing.Geometry==geometry && existing.Mask==mask)
            { existing.References++; return existing; }
            if(variants.Count>=VariantLimit)
            {
                int unused=variants.FindIndex(v=>v.References==0);
                if(unused>=0) { DestroyMesh(variants[unused].Mesh); variants.RemoveAt(unused); }
            }
            bool cached=variants.Count<VariantLimit;
            Variant created=new Variant{Geometry=geometry,Mask=mask,References=1,Cached=cached,
                Mesh=BuildMesh(geometry,t=>geometry.TriangleParts[t]<0 || (mask&(1UL<<geometry.TriangleParts[t]))==0,"Damaged "+geometry.Source.name)};
            if(cached) variants.Add(created);
            return created;
        }
        internal static void Release(Variant variant)
        {
            if(variant==null) return;
            variant.References=Mathf.Max(0,variant.References-1);
            if(!variant.Cached && variant.References==0) DestroyMesh(variant.Mesh);
        }
        private static void DestroyMesh(Mesh mesh) { if(Application.isPlaying) Object.Destroy(mesh); else Object.DestroyImmediate(mesh); }

        internal static Mesh BuildMesh(Geometry geometry,Func<int,bool> keep,string name)
        {
            var remap=new Dictionary<int,int>(); var vertices=new List<Vector3>(); var normals=new List<Vector3>();
            var tangents=new List<Vector4>(); var uv=new List<Vector2>(); var weights=new List<BoneWeight>();
            var triangles=new List<int>[geometry.SlotCount];
            for(int slot=0;slot<triangles.Length;slot++) triangles[slot]=new List<int>();
            for(int triangle=0;triangle<geometry.TriangleParts.Length;triangle++)
            {
                if(!keep(triangle)) continue;
                for(int corner=0;corner<3;corner++)
                {
                    int original=geometry.Triangles[triangle*3+corner];
                    if(!remap.TryGetValue(original,out int index))
                    {
                        index=vertices.Count; remap[original]=index; vertices.Add(geometry.Vertices[original]);
                        normals.Add(geometry.Normals.Length>original?geometry.Normals[original]:Vector3.up);
                        tangents.Add(geometry.Tangents.Length>original?geometry.Tangents[original]:new Vector4(1,0,0,1));
                        uv.Add(geometry.Uv.Length>original?geometry.Uv[original]:Vector2.zero); weights.Add(geometry.Weights[original]);
                    }
                    triangles[geometry.TriangleSlots[triangle]].Add(index);
                }
            }
            Mesh mesh=new Mesh{name=name,indexFormat=vertices.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetTangents(tangents); mesh.SetUVs(0,uv);
            mesh.boneWeights=weights.ToArray(); mesh.bindposes=geometry.Bindposes; mesh.subMeshCount=triangles.Length;
            for(int slot=0;slot<triangles.Length;slot++) mesh.SetTriangles(triangles[slot],slot,false);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
