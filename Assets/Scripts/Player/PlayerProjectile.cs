using UnityEngine;

namespace MiniHelldivers
{
    // A swept segment tests the whole flight travelled this frame, even at rifle speeds.
    internal sealed class PlayerProjectile : MonoBehaviour
    {
        private readonly RaycastHit[] hits = new RaycastHit[64];
        private PlayerController owner;
        private WeaponSpec spec;
        private WeaponType type;
        private Vector3 direction;
        private float remaining, speed, travelled;
        private float impactGlow;
        private LineRenderer streak;
        private Renderer shell;
        internal bool Flying { get; private set; }
        internal float Travelled { get { return travelled; } }
        internal float Speed { get { return speed; } }
        internal void Build(Material glow, Material brass)
        {
            streak = gameObject.AddComponent<LineRenderer>(); streak.positionCount = 2;
            streak.sharedMaterial = glow; streak.numCapVertices = 2;
            streak.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; streak.receiveShadows = false;
            GameObject body = RuntimeAssets.Primitive("Bullet jacket", PrimitiveType.Capsule, transform,
                Vector3.zero, new Vector3(.012f, .025f, .012f), brass);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); shell = body.GetComponent<Renderer>();
        }
        internal void Launch(PlayerController player, WeaponSpec shot, WeaponType weapon, Vector3 origin, Vector3 heading, float range)
        {
            owner = player; spec = shot; type = weapon; direction = heading.normalized;
            remaining = range; travelled = 0f; speed = GetSpeed(type); Flying = true; impactGlow = 0f;
            transform.SetPositionAndRotation(origin, Quaternion.LookRotation(direction)); gameObject.SetActive(true);
            bool plasma = type == WeaponType.PrimaryScorcher;
            bool rocket = type == WeaponType.TacticalRecoillessRifle || type == WeaponType.TacticalCommando;
            float width = rocket ? .07f : type == WeaponType.TacticalAutocannon ? .05f : plasma ? .075f
                : type == WeaponType.TacticalAntiMaterielRifle || type == WeaponType.TacticalRailgun ? .026f : .021f;
            streak.startWidth = width; streak.endWidth = width * .25f;
            Color color = plasma ? new Color(1f,.38f,.12f) : type == WeaponType.TacticalRailgun ? new Color(.4f,.85f,1f) : new Color(1f,.72f,.32f);
            streak.startColor = new Color(color.r,color.g,color.b, .24f); streak.endColor = color;
            streak.SetPosition(0, origin); streak.SetPosition(1, origin + direction * .025f);
            shell.enabled = !plasma;
            shell.transform.localScale=rocket ? new Vector3(.08f,.18f,.08f) : new Vector3(.012f,.025f,.012f);
        }
        internal static float GetSpeed(WeaponType type)
        {
            switch (type)
            {
                case WeaponType.PrimaryScorcher: return 145f;
                case WeaponType.TacticalAutocannon: return 540f;
                case WeaponType.TacticalRailgun: return 1100f;
                case WeaponType.TacticalAntiMaterielRifle: return 880f;
                case WeaponType.PrimaryDiligence: return 850f;
                case WeaponType.TacticalMachineGun: return 780f;
                case WeaponType.PrimaryLiberator: return 820f;
                case WeaponType.TacticalHeavyMachineGun: return 760f;
                case WeaponType.TacticalRecoillessRifle: return 165f;
                case WeaponType.TacticalCommando: return 125f;
                case WeaponType.PrimaryPunisher: return 380f;
                default: return 340f;
            }
        }
        private void Update()
        {
            // A nearby rifle hit can finish its entire flight in one frame. Keep
            // its last physical segment visible briefly so close shots also render.
            if (!Flying && impactGlow > 0f)
            {
                impactGlow -= Time.deltaTime;
                if (impactGlow <= 0f) gameObject.SetActive(false);
                return;
            }
            if (GameManager.Instance == null || GameManager.Instance.State == GameState.Deploying) return;
            if (GameManager.Instance.State != GameState.Playing) return;
            Advance(Time.deltaTime);
        }
        internal void Advance(float deltaTime)
        {
            if (!Flying || deltaTime <= 0f) return;
            Vector3 previous = transform.position;
            float distance = Mathf.Min(speed * deltaTime, remaining);
            int count = Physics.RaycastNonAlloc(previous, direction, hits, distance, ~0, QueryTriggerInteraction.Collide);
            int closest = -1; float nearest = float.MaxValue;
            for (int i=0; i<count; i++)
            {
                Collider collider = hits[i].collider;
                if (owner != null && collider.transform.IsChildOf(owner.transform)) continue;
                if (collider.isTrigger && collider.GetComponentInParent<EnemyController>() == null) continue;
                if (hits[i].distance < nearest) { nearest = hits[i].distance; closest = i; }
            }
            if (closest >= 0)
            {
                travelled += nearest; transform.position = hits[closest].point;
                SetStreak();
                ResolveHit(transform.parent, owner, spec, type, direction, hits[closest]);
                Flying = false; impactGlow = .035f; shell.enabled = false; return;
            }
            travelled += distance; remaining -= distance; transform.position = previous + direction * distance;
            SetStreak();
            if (remaining <= .0001f) Stop();
        }
        private void SetStreak()
        {
            float length = Mathf.Min(travelled, type == WeaponType.PrimaryScorcher ? .6f : type == WeaponType.TacticalRailgun ? 3.5f : 2.15f);
            streak.SetPosition(0, transform.position - direction * length); streak.SetPosition(1, transform.position);
        }
        internal void Stop() { Flying = false; impactGlow = 0f; gameObject.SetActive(false); }
        internal static void ResolveHit(Transform root, PlayerController owner, WeaponSpec spec, WeaponType type, Vector3 direction, RaycastHit hit)
        {
            EnemyController enemy = hit.collider.GetComponentInParent<EnemyController>();
            bool rocket=type==WeaponType.TacticalRecoillessRifle || type==WeaponType.TacticalCommando;
            if (type == WeaponType.TacticalAutocannon || type == WeaponType.PrimaryScorcher || rocket)
            {
                float radius = rocket ? 6f : type == WeaponType.TacticalAutocannon ? 3.2f : 1.6f;
                RuntimeEffects.Explosion(hit.point, spec.Accent, radius);
                DestructibleCover.DamageBlast(root,hit.point,radius,spec.Damage);
                for(int i=EnemyController.Active.Count-1;i>=0;i--)
                {
                    EnemyController other=EnemyController.Active[i];
                    if (other == null || other.IsDead) continue;
                    float distance = Vector3.Distance(other.Position + Vector3.up * .7f, hit.point);
                    if (distance < radius) other.TakeDamage(spec.Damage * .45f * (1f-distance/radius), hit.point,
                        (other.Position-hit.point).normalized, spec.Penetration);
                }
                for(int i=NestObjective.Active.Count-1;i>=0;i--)
                {
                    NestObjective objective=NestObjective.Active[i];
                    if(objective!=null && root!=null && objective.transform.IsChildOf(root)) objective.TryDestroyByExplosion(hit.point,radius,spec.Damage);
                }
            }
            if (enemy != null)
            {
                bool alive = !enemy.IsDead;
                enemy.TakeHit(spec.Damage,hit,direction,spec.Penetration);
                if (alive && owner != null && GameManager.Instance != null) GameManager.Instance.Hud.ShowHitMarker();
            }
            ShootingEffects effects = root != null ? root.GetComponent<ShootingEffects>() : null;
            if (enemy == null)
            {
                DestructibleCover cover=hit.collider.GetComponentInParent<DestructibleCover>();
                if(cover!=null)cover.TakeDamage(spec.Damage,hit.point);
                if (effects != null) effects.Impact(hit, null); else RuntimeEffects.Impact(hit.point,hit.normal,spec.Accent);
            }
        }
    }
}
