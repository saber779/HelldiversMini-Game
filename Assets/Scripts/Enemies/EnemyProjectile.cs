using UnityEngine;
using UnityEngine.Rendering;

namespace MiniHelldivers
{
    [DisallowMultipleComponent]
    public sealed class EnemyProjectile : MonoBehaviour
    {
        private Vector3 velocity, origin;
        private float damage, radius, lifetime, travelled, spacing, fadeTime;
        private Color color;
        private Transform sourceRoot;
        private EnemyAttackEffects effects;
        private EnemyShotStyle style;
        private LineRenderer core, halo;
        private MeshFilter bodyFilter;
        private MeshRenderer body;
        private Transform bodyTransform;
        private readonly RaycastHit[] collisionHits=new RaycastHit[32];
        private bool visualOnly;
        internal bool Flying { get; private set; }
        internal EnemyShotStyle Style { get { return style; } }
        internal Vector3 LaunchOrigin { get { return origin; } }
        internal float Travelled { get { return travelled; } }

        // Compatibility for independent collision validation.
        public static EnemyProjectile Spawn(Transform parent,Vector3 origin,Vector3 direction,float damage,float speed,
            float size,Color color,Transform sourceRoot)
        {
            return Spawn(parent,origin,direction,damage,speed,size,color,sourceRoot,EnemyKind.Trooper);
        }
        public static EnemyProjectile Spawn(Transform parent,Vector3 origin,Vector3 direction,float damage,float speed,
            float size,Color color,Transform sourceRoot,EnemyKind kind)
        {
            EnemyAttackEffects effects=EnemyAttackEffects.Get(parent);
            EnemyProjectile projectile=effects.Acquire();
            if (projectile == null) return null;
            projectile.Launch(origin,direction,damage,speed,size,color,sourceRoot,EnemyAttackEffects.StyleFor(kind));
            GameManager.Instance?.Lan.BroadcastEffect(2,(int)kind,origin,direction.normalized * speed);
            return projectile;
        }
        internal void Build(EnemyAttackEffects owner)
        {
            effects=owner; core=MakeLine("Hot projectile core",owner.BoltMaterial); halo=MakeLine("Soft projectile glow",owner.BoltMaterial);
            var obj=new GameObject("Physical enemy projectile"); obj.transform.SetParent(transform,false);
            bodyTransform=obj.transform; bodyFilter=obj.AddComponent<MeshFilter>(); body=obj.AddComponent<MeshRenderer>();
            body.shadowCastingMode=ShadowCastingMode.Off; body.receiveShadows=false;
        }
        private LineRenderer MakeLine(string name,Material material)
        {
            var line=new GameObject(name).AddComponent<LineRenderer>(); line.transform.SetParent(transform,false);
            line.sharedMaterial=material; line.useWorldSpace=true; line.positionCount=2;
            line.alignment=LineAlignment.View; line.textureMode=LineTextureMode.Stretch;
            line.shadowCastingMode=ShadowCastingMode.Off; line.receiveShadows=false; line.numCapVertices=2;
            return line;
        }
        private void Launch(Vector3 point,Vector3 direction,float hitDamage,float speed,float size,Color tint,
            Transform source,EnemyShotStyle shotStyle)
        {
            visualOnly = GameManager.Instance != null && GameManager.Instance.Lan.Client;
            style=shotStyle; origin=point; velocity=direction.normalized*speed; damage=hitDamage;
            radius=Mathf.Max(.05f,size*.42f); lifetime=6f; travelled=spacing=fadeTime=0f;
            sourceRoot=source; color=tint; Flying=true;
            transform.SetPositionAndRotation(point,Quaternion.LookRotation(direction));
            body.enabled=style==EnemyShotStyle.Rocket || style==EnemyShotStyle.Acid || style==EnemyShotStyle.Cannon;
            bodyFilter.sharedMesh=style==EnemyShotStyle.Rocket ? effects.RocketMesh : effects.RoundMesh;
            body.sharedMaterial=style==EnemyShotStyle.Acid ? effects.AcidMaterial : effects.RocketMaterial;
            bodyTransform.localScale=style==EnemyShotStyle.Rocket ? Vector3.one : style==EnemyShotStyle.Acid
                ? new Vector3(.14f,.12f,.23f) : new Vector3(.13f,.13f,.27f);
            core.enabled=halo.enabled=true;
            float width=style==EnemyShotStyle.Rocket ? .045f : style==EnemyShotStyle.Cannon ? .055f
                : style==EnemyShotStyle.HeavyPlasma ? .027f : style==EnemyShotStyle.Acid ? .028f : .018f;
            core.startWidth=width; core.endWidth=width*.6f; halo.startWidth=width*3.6f; halo.endWidth=width*2.4f;
            SetBeamColors(1f); core.SetPosition(0,point); core.SetPosition(1,point);
            halo.SetPosition(0,point); halo.SetPosition(1,point); gameObject.SetActive(true);
        }
        private void Update()
        {
            if(GameManager.Instance!=null && GameManager.Instance.State==GameState.Paused) return;
            if(GameManager.Instance==null || GameManager.Instance.State!=GameState.Playing) {Retire(); return;}
            if(Flying) Advance(Time.deltaTime);
            else {fadeTime-=Time.deltaTime; SetBeamColors(Mathf.Clamp01(fadeTime/.065f)); if(fadeTime<=0f) Retire();}
        }
        internal void Advance(float delta)
        {
            if(!Flying) return;
            float step=Mathf.Min(Mathf.Max(0f,delta),lifetime); lifetime-=step;
            Vector3 previous=transform.position, next=previous+velocity*step, segment=next-previous;
            float distance=segment.magnitude;
            if(distance>.001f)
            {
                int count=Physics.SphereCastNonAlloc(previous,radius,segment/distance,collisionHits,distance,~0,QueryTriggerInteraction.Ignore);
                int nearest=-1; float closest=float.MaxValue;
                for(int i=0;i<count;i++)
                {
                    if(sourceRoot!=null && collisionHits[i].collider.transform.IsChildOf(sourceRoot)) continue;
                    if(collisionHits[i].distance<closest) {nearest=i; closest=collisionHits[i].distance;}
                }
                if(nearest>=0)
                {
                    RaycastHit hit=collisionHits[nearest]; travelled+=hit.distance;
                    Vector3 end=previous+segment.normalized*hit.distance;
                    transform.position=end; UpdateVisual(end); effects.Flight(style,previous,end,velocity.normalized,ref spacing);
                    PlayerController victim = hit.collider.GetComponentInParent<PlayerController>();
                    if (!visualOnly && victim != null && victim.IsAlive && !victim.LanReplica) victim.TakeDamage(damage);
                    DestructibleCover cover=hit.collider.GetComponentInParent<DestructibleCover>();
                    if(!visualOnly && cover!=null)cover.TakeDamage(damage,hit.point);
                    if(style==EnemyShotStyle.Rocket || style==EnemyShotStyle.Cannon)
                        DestructibleCover.DamageBlast(transform.parent,hit.point,style==EnemyShotStyle.Rocket ? 3.5f : 4.5f,damage*3f);
                    effects.Impact(hit.point,hit.normal,style,color);
                    CombatPresentation presentation=CombatPresentation.Get(transform.parent);
                    if(presentation!=null) presentation.SurfaceImpact(hit);
                    Flying=false; body.enabled=false; fadeTime=.065f;
                    if(style==EnemyShotStyle.Rocket) Retire(); return;
                }
            }
            travelled+=distance; transform.position=next; UpdateVisual(next); effects.Flight(style,previous,next,velocity.normalized,ref spacing);
            if(lifetime<=0f) Retire();
        }
        private void UpdateVisual(Vector3 point)
        {
            float length=style==EnemyShotStyle.Cannon ? 1.35f : style==EnemyShotStyle.HeavyPlasma ? 1.1f : style==EnemyShotStyle.Acid ? .32f : .82f;
            Vector3 tail=point-velocity.normalized*Mathf.Min(length,travelled);
            if(style==EnemyShotStyle.Rocket)
            {
                // The flame remains attached to the engine, in addition to drifting smoke.
                tail=point-velocity.normalized*.62f;
                point-=velocity.normalized*.2f;
            }
            core.SetPosition(0,tail); core.SetPosition(1,point); halo.SetPosition(0,tail); halo.SetPosition(1,point);
            if(style==EnemyShotStyle.Acid) bodyTransform.localScale=new Vector3(.14f,.12f,.23f)*(1f+Mathf.Sin(travelled*12f)*.06f);
        }
        private void SetBeamColors(float alpha)
        {
            bool acid=style==EnemyShotStyle.Acid, rocket=style==EnemyShotStyle.Rocket;
            Color bright=acid ? new Color(.56f,.72f,.12f,.5f*alpha) : rocket ? new Color(2.2f,1.3f,.35f,alpha) : new Color(2.2f,.6f,.32f,alpha);
            Color soft=acid ? new Color(.3f,.42f,.03f,.17f*alpha) : rocket ? new Color(1.5f,.36f,.02f,.5f*alpha) : new Color(1.4f,.055f,.014f,.5f*alpha);
            core.startColor=core.endColor=bright; halo.startColor=halo.endColor=soft;
        }
        internal void Retire() {Flying=false; sourceRoot=null; gameObject.SetActive(false);}
    }
}
