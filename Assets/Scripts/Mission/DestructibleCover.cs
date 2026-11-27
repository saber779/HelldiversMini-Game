using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    [DisallowMultipleComponent]
    public sealed class DestructibleCover : MonoBehaviour
    {
        public static readonly List<DestructibleCover> Active=new List<DestructibleCover>();
        public float Health { get; private set; }
        public bool IsDestroyed { get; private set; }
        private BattlefieldSite site;
        private BattlefieldPlacement prop;
        private Collider body;
        internal static bool Supports(string model)
        {return model=="SandbagWall" || model=="ConcreteBarrier" || model=="SupplyCrate" || model=="FuelBarrels" || model=="CargoContainer";}
        internal void Initialize(BattlefieldSite parent,BattlefieldPlacement placement,Collider collider)
        {
            site=parent;prop=placement;body=collider;
            Health=placement.Model=="CargoContainer" ? 850f : placement.Model=="ConcreteBarrier" ? 500f
                : placement.Model=="SandbagWall" ? 260f : 130f;
        }
        private void OnEnable(){if(!Active.Contains(this))Active.Add(this);}
        private void OnDisable(){Active.Remove(this);}
        internal void ApplyLanBroken(bool effects)
            => TakeDamage(Health + 1f,transform.position,effects);

        public void TakeDamage(float damage,Vector3 point) => TakeDamage(damage,point,true);

        private void TakeDamage(float damage,Vector3 point,bool effects)
        {
            if(IsDestroyed || damage<=0f)return;
            Health=Mathf.Max(0f,Health-damage);
            if(Health>0f)return;
            IsDestroyed=true;Bounds bounds=body.bounds;body.enabled=false;
            EnemySpawner spawner=GetComponentInParent<EnemySpawner>();
            spawner?.Combat?.ReportCoverDestroyed(body,bounds);
            BattlefieldArt.RemoveCover(site,prop);
            if(effects)
            {
                CoverDebris.Emit(site.transform,bounds,prop.Model=="SandbagWall");
                RuntimeEffects.Impact(point,Vector3.up,new Color(.46f,.4f,.3f));
                CombatAudio.Play(site.transform,"impact_metal",bounds.center,.35f,1);
            }
            Active.Remove(this);
        }
        public static void DamageBlast(Transform missionRoot,Vector3 point,float radius,float damage)
        {
            if(radius<=0f || damage<=0f)return;
            MissionManager mission=missionRoot!=null ? missionRoot.GetComponentInParent<MissionManager>() : null;
            if(mission!=null)missionRoot=mission.transform;
            for(int i=Active.Count-1;i>=0;i--)
            {
                DestructibleCover cover=Active[i];
                if(cover==null || cover.IsDestroyed || !cover.gameObject.activeInHierarchy
                    || missionRoot!=null && !cover.transform.IsChildOf(missionRoot))continue;
                // Fitted scenery uses non-convex mesh colliders; Collider.ClosestPoint
                // rejects those in PhysX. Use the cover's world bounds for blast falloff.
                float distance=Vector3.Distance(point,cover.body.bounds.ClosestPoint(point));
                if(distance<=radius)cover.TakeDamage(damage*Mathf.Lerp(1f,.35f,distance/radius),point);
            }
        }
    }

    // Small, bounded visual fragments. They never become invisible blockers or
    // add dozens of rigidbodies to a large battle.
    internal sealed class CoverDebris : MonoBehaviour
    {
        private const int Capacity=48;
        private readonly Transform[] pieces=new Transform[Capacity];
        private readonly Vector3[] velocities=new Vector3[Capacity];
        private readonly float[] lifetimes=new float[Capacity];
        private int cursor;
        internal static void Emit(Transform root,Bounds bounds,bool sand)
        {
            Transform mission=GameManager.Instance!=null && GameManager.Instance.Mission!=null
                ? GameManager.Instance.Mission.transform : root;
            CoverDebris pool=mission.GetComponent<CoverDebris>() ?? mission.gameObject.AddComponent<CoverDebris>();
            Material material=RuntimeAssets.GetMaterial(sand ? "cover_sand_rubble" : "cover_concrete_rubble",
                sand ? new Color(.31f,.28f,.2f) : new Color(.26f,.27f,.25f),0f,.15f);
            for(int n=0;n<8;n++)
            {
                int i=pool.cursor++%Capacity;
                if(pool.pieces[i]==null)pool.pieces[i]=RuntimeAssets.Primitive("Cover Fragment",PrimitiveType.Cube,
                    pool.transform,Vector3.zero,Vector3.one,material).transform;
                Transform piece=pool.pieces[i];piece.gameObject.SetActive(true);
                piece.GetComponent<Renderer>().sharedMaterial=material;
                piece.position=bounds.center+Vector3.Scale(Random.insideUnitSphere,bounds.extents*.55f);
                piece.rotation=Random.rotation;piece.localScale=Vector3.one*Random.Range(.15f,.34f);
                pool.velocities[i]=Random.insideUnitSphere*3f+Vector3.up*3f;pool.lifetimes[i]=10f;
            }
        }
        private void Update()
        {
            if(GameManager.Instance==null || GameManager.Instance.State!=GameState.Playing)return;
            Terrain terrain=GetComponent<EnemySpawner>()?.Terrain;
            if(terrain==null)return;
            for(int i=0;i<Capacity;i++)
            {
                if(lifetimes[i]<=0f || pieces[i]==null)continue;
                float dt=Time.deltaTime;lifetimes[i]-=dt;
                Vector3 p=pieces[i].position;velocities[i]+=Vector3.down*13f*dt;p+=velocities[i]*dt;
                float ground=MissionBuilder.GetSurfaceHeight(terrain,p.x,p.z)+.09f;
                if(p.y<=ground){p.y=ground;velocities[i]=Vector3.zero;}else pieces[i].Rotate(90f*dt,140f*dt,55f*dt);
                pieces[i].position=p;if(lifetimes[i]<1f)pieces[i].localScale*=Mathf.Max(0f,1f-dt*4f);
                if(lifetimes[i]<=0f)pieces[i].gameObject.SetActive(false);
            }
        }
    }
}
