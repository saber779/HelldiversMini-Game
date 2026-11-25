using UnityEngine;

namespace MiniHelldivers
{
    public enum AreaHazardType
    {
        Gas,
        Fire
    }

    [DisallowMultipleComponent]
    public sealed class GrenadeProjectile : MonoBehaviour
    {
        private Rigidbody body;
        private Light blinkLight;
        private Material blinkMaterial;
        private ThrowableType throwableType;
        private Color effectColor;
        private float fuse;
        private float armTime;
        private float explosionRadius;
        private float explosionDamage;
        private float stunDuration;
        private bool exploded;

        public static GrenadeProjectile Throw(
            Transform parent,
            PlayerController owner,
            Vector3 origin,
            Vector3 launchVelocity,
            ThrowableType type)
        {
            bool highExplosive = type == ThrowableType.HighExplosive;
            GameObject root = new GameObject(GetDisplayName(type));
            root.transform.SetParent(parent, false);
            root.transform.position = origin;

            SphereCollider collider = root.AddComponent<SphereCollider>();
            collider.radius = highExplosive ? 0.13f : 0.15f;
            collider.material = new PhysicMaterial
            {
                bounciness = highExplosive ? 0.16f : 0.24f,
                dynamicFriction = 0.72f,
                staticFriction = 0.78f
            };

            Rigidbody rigidbody = root.AddComponent<Rigidbody>();
            rigidbody.mass = highExplosive ? 0.55f : 0.45f;
            rigidbody.drag = 0.08f;
            rigidbody.angularDrag = 0.35f;
            rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rigidbody.velocity = launchVelocity;
            rigidbody.angularVelocity = Random.onUnitSphere * 12f;

            Color shellColor;
            Color glowColor;
            GetColors(type, out shellColor, out glowColor);
            Material shell = RuntimeAssets.GetMaterial(
                "grenade_shell_" + type.ToString().ToLowerInvariant(),
                shellColor,
                0.68f,
                0.4f);
            Material lightMaterial = RuntimeAssets.GetMaterial(
                "grenade_light_" + type.ToString().ToLowerInvariant(),
                glowColor,
                0f,
                0.52f,
                5f);
            GameObject visual = RuntimeAssets.Primitive(
                "Grenade Body",
                PrimitiveType.Sphere,
                root.transform,
                Vector3.zero,
                highExplosive
                    ? new Vector3(0.24f, 0.3f, 0.24f)
                    : new Vector3(0.28f, 0.34f, 0.28f),
                shell);
            Collider visualCollider = visual.GetComponent<Collider>();
            if (visualCollider != null)
            {
                Object.Destroy(visualCollider);
            }

            GameObject indicator = RuntimeAssets.Primitive(
                "Throwable Indicator",
                PrimitiveType.Cube,
                root.transform,
                new Vector3(0f, 0.14f, 0f),
                new Vector3(0.09f, 0.03f, 0.09f),
                lightMaterial);
            Collider indicatorCollider = indicator.GetComponent<Collider>();
            if (indicatorCollider != null)
            {
                Object.Destroy(indicatorCollider);
            }

            Light light = indicator.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = glowColor;
            light.range = 5.5f;
            light.intensity = 1.8f;

            Collider ownerCollider = owner.GetComponent<Collider>();
            if (ownerCollider != null)
            {
                Physics.IgnoreCollision(collider, ownerCollider, true);
            }

            GrenadeProjectile grenade = root.AddComponent<GrenadeProjectile>();
            grenade.body = rigidbody;
            grenade.blinkLight = light;
            grenade.blinkMaterial = lightMaterial;
            grenade.throwableType = type;
            grenade.effectColor = glowColor;
            grenade.fuse = highExplosive ? 3.2f : 1.55f;
            grenade.armTime = highExplosive ? 0.1f : 0.24f;
            grenade.explosionRadius = highExplosive ? 5.8f : type == ThrowableType.Gas ? 8.5f : 8f;
            grenade.explosionDamage = highExplosive ? 320f : type == ThrowableType.Incendiary ? 36f : 14f;
            grenade.stunDuration = type == ThrowableType.Stun ? 4.4f : 0f;
            return grenade;
        }

        public static void LaunchRound(Transform parent, PlayerController owner,
            Vector3 origin, Vector3 velocity, float damage)
        {
            GrenadeProjectile round = Throw(parent, owner, origin, velocity, ThrowableType.HighExplosive);
            round.gameObject.name = "GL-21 Explosive Round";
            round.fuse = 4f;
            round.armTime = 0.12f;
            round.explosionDamage = damage;
            round.explosionRadius = 4.2f;
            round.body.useGravity = true;
            round.body.drag = 0.02f;
            round.transform.localScale = Vector3.one * 0.55f;
            TrailRenderer trail = round.gameObject.AddComponent<TrailRenderer>();
            trail.time = 0.45f;
            trail.startWidth = 0.055f;
            trail.endWidth = 0.01f;
            trail.minVertexDistance = 0.04f;
            trail.sharedMaterial = RuntimeAssets.GetMaterial("grenade_round_trail",
                new Color(0.84f, 0.65f, 0.2f), 0f, 0.2f, 1.3f);
            trail.startColor = new Color(0.95f, 0.72f, 0.2f, 0.85f);
            trail.endColor = new Color(0.95f, 0.72f, 0.2f, 0f);
        }

        private void Update()
        {
            if (exploded)
            {
                return;
            }

            armTime -= Time.deltaTime;
            fuse -= Time.deltaTime;
            float blink = Mathf.Sin(Time.time * (fuse < 0.9f ? 28f : 12f)) > 0f
                ? 2.8f
                : 0.4f;
            if (blinkLight != null)
            {
                blinkLight.intensity = blink;
            }
            if (blinkMaterial != null)
            {
                blinkMaterial.SetColor("_EmissionColor", effectColor * blink);
            }

            if (fuse <= 0f)
            {
                Explode();
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (exploded)
            {
                return;
            }

            if (collision.collider.GetComponentInParent<EnemyController>() != null)
            {
                Explode();
                return;
            }

            if (armTime <= 0f && throwableType == ThrowableType.HighExplosive)
            {
                Explode();
            }
        }

        private void Explode()
        {
            exploded = true;
            Vector3 point = transform.position;
            if(throwableType==ThrowableType.HighExplosive)
                DestructibleCover.DamageBlast(transform.parent,point,explosionRadius,explosionDamage);
            Color burstColor = GetBurstColor(throwableType);
            RuntimeEffects.Explosion(
                point,
                burstColor,
                throwableType == ThrowableType.Stun ? 5.6f : 4.6f);

            if (throwableType == ThrowableType.HighExplosive)
            {
                RuntimeEffects.Explosion(
                    point + Vector3.up * 0.5f,
                    new Color(0.2f, 0.24f, 0.2f),
                    3.2f);
            }

            if (GameManager.Instance != null && GameManager.Instance.Mission != null)
            {
                if (throwableType == ThrowableType.Gas)
                {
                    AreaHazard.Spawn(
                        GameManager.Instance.Mission.transform,
                        point,
                        AreaHazardType.Gas,
                        9f,
                        7.5f);
                }
                else if (throwableType == ThrowableType.Incendiary)
                {
                    AreaHazard.Spawn(
                        GameManager.Instance.Mission.transform,
                        point,
                        AreaHazardType.Fire,
                        8f,
                        7.2f);
                }
            }

            EnemyController[] enemies = EnemyController.Active.ToArray();
            for (int i = 0; i < enemies.Length; i++)
            {
                EnemyController enemy = enemies[i];
                if (enemy == null || enemy.IsDead)
                {
                    continue;
                }

                Vector3 offset = enemy.Position + Vector3.up * 0.6f - point;
                float distance = offset.magnitude;
                if (distance > explosionRadius)
                {
                    continue;
                }

                float falloff = Mathf.Lerp(1f, 0.24f, distance / explosionRadius);
                if (stunDuration > 0f)
                {
                    enemy.ApplyStun(stunDuration * Mathf.Lerp(1f, 0.45f, distance / explosionRadius));
                }
                if (throwableType == ThrowableType.Gas)
                {
                    enemy.ApplyGas(4f);
                }
                else if (throwableType == ThrowableType.Incendiary)
                {
                    enemy.ApplyFire(3.5f);
                }
                enemy.TakeDamage(
                    explosionDamage * falloff,
                    enemy.Position + Vector3.up * 0.6f,
                    offset.normalized,
                    throwableType == ThrowableType.HighExplosive
                        ? ArmorClass.Heavy
                        : throwableType == ThrowableType.Incendiary
                            ? ArmorClass.Medium
                            : ArmorClass.Light);
            }

            if (throwableType == ThrowableType.HighExplosive)
            {
                for (int i = NestObjective.Active.Count - 1; i >= 0; i--)
                {
                    NestObjective nest = NestObjective.Active[i];
                    if (nest != null)
                    {
                        nest.TryDestroyByExplosion(
                            point,
                            3.4f,
                            explosionDamage);
                    }
                }
            }

            var game = GameManager.Instance;
            if (game != null)
            {
                game.Lan.BroadcastEffect(4,0,point,new Vector3(Mathf.Clamp(explosionRadius*.4f,.3f,4f),0f,0f));
                if (game.Lan.Hosting)
                    foreach (var player in game.Lan.Soldiers) DamagePlayer(player,point);
                else DamagePlayer(game.Player,point);
            }

            Destroy(gameObject);
        }

        private void DamagePlayer(PlayerController player,Vector3 point)
        {
            if (player == null || !player.IsAlive || player.IsDiving) return;
            float distance = Vector3.Distance(player.transform.position + Vector3.up,point);
            float radius = explosionRadius * .58f;
            if (distance >= radius) return;
            player.TakeDamage(throwableType == ThrowableType.HighExplosive
                ? Mathf.Lerp(48f,8f,distance/radius) : Mathf.Lerp(12f,2f,distance/radius));
        }

        private static string GetDisplayName(ThrowableType type)
        {
            switch (type)
            {
                case ThrowableType.HighExplosive:
                    return "G-16 Impact Grenade";
                case ThrowableType.Gas:
                    return "G-4 Gas Grenade";
                case ThrowableType.Incendiary:
                    return "G-10 Incendiary Grenade";
                default:
                    return "G-23 Stun Grenade";
            }
        }

        private static void GetColors(
            ThrowableType type,
            out Color shell,
            out Color glow)
        {
            switch (type)
            {
                case ThrowableType.HighExplosive:
                    shell = new Color(0.12f, 0.14f, 0.13f);
                    glow = new Color(0.95f, 0.16f, 0.04f);
                    break;
                case ThrowableType.Gas:
                    shell = new Color(0.12f, 0.19f, 0.11f);
                    glow = new Color(0.42f, 0.95f, 0.12f);
                    break;
                case ThrowableType.Incendiary:
                    shell = new Color(0.2f, 0.12f, 0.08f);
                    glow = new Color(1f, 0.42f, 0.03f);
                    break;
                default:
                    shell = new Color(0.12f, 0.18f, 0.2f);
                    glow = new Color(0.2f, 0.75f, 1f);
                    break;
            }
        }

        private static Color GetBurstColor(ThrowableType type)
        {
            switch (type)
            {
                case ThrowableType.HighExplosive:
                    return new Color(1f, 0.34f, 0.04f);
                case ThrowableType.Gas:
                    return new Color(0.4f, 0.95f, 0.08f);
                case ThrowableType.Incendiary:
                    return new Color(1f, 0.45f, 0.03f);
                default:
                    return new Color(0.2f, 0.8f, 1f);
            }
        }
    }

    [DisallowMultipleComponent]
    public sealed class AreaHazard : MonoBehaviour
    {
        private AreaHazardType hazardType;
        private float radius;
        private float lifetime;
        private float tickTimer;
        private static Material cloudMaterial;

        public static void Spawn(
            Transform parent,
            Vector3 position,
            AreaHazardType type,
            float radius,
            float lifetime)
        {
            GameObject root = new GameObject(
                type == AreaHazardType.Gas ? "Gas Cloud" : "Fire Field");
            root.transform.SetParent(parent, false);
            root.transform.position = position + Vector3.up * 0.08f;

            Color color = type == AreaHazardType.Gas
                ? new Color(0.42f, 0.95f, 0.12f)
                : new Color(1f, 0.38f, 0.03f);
            if(cloudMaterial==null)cloudMaterial=new Material(Shader.Find("MiniHelldivers/IndustrialSmoke"));
            var particles=root.AddComponent<ParticleSystem>();particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=particles.main;main.startLifetime=type==AreaHazardType.Gas ? 3f : 1.1f;
            main.startSpeed=type==AreaHazardType.Gas ? .45f : 1.1f;
            main.startSize=type==AreaHazardType.Gas ? 2.8f : 1.1f;main.maxParticles=160;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.startColor=new Color(color.r*.55f,color.g*.55f,color.b*.55f,type==AreaHazardType.Gas ? .22f : .65f);
            var shape=particles.shape;shape.shapeType=ParticleSystemShapeType.Circle;shape.radius=radius*.85f;shape.rotation=new Vector3(90,0,0);
            var emission=particles.emission;emission.rateOverTime=type==AreaHazardType.Gas ? 28f : 48f;
            var velocity=particles.velocityOverLifetime;velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;velocity.y=type==AreaHazardType.Gas ? .3f : .7f;
            var fade=particles.colorOverLifetime;fade.enabled=true;
            var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.2f),new GradientAlphaKey(0,1)});fade.color=gradient;
            var renderer=particles.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=cloudMaterial;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;renderer.receiveShadows=false;
            particles.Play();

            AreaHazard hazard = root.AddComponent<AreaHazard>();
            hazard.hazardType = type;
            hazard.radius = radius;
            hazard.lifetime = lifetime;
        }

        private void Update()
        {
            lifetime -= Time.deltaTime;
            if (lifetime <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            tickTimer -= Time.deltaTime;
            if (tickTimer > 0f)
            {
                return;
            }

            tickTimer = 0.5f;
            EnemyController[] enemies = EnemyController.Active.ToArray();
            for (int i = 0; i < enemies.Length; i++)
            {
                EnemyController enemy = enemies[i];
                if (enemy == null || enemy.IsDead)
                {
                    continue;
                }

                if (Vector3.Distance(enemy.Position, transform.position) > radius)
                {
                    continue;
                }

                if (hazardType == AreaHazardType.Gas)
                {
                    enemy.ApplyGas(1.4f);
                    enemy.TakeDamage(4f, enemy.Position + Vector3.up * 0.5f, Vector3.up, ArmorClass.Light);
                }
                else
                {
                    enemy.ApplyFire(1.4f);
                    enemy.TakeDamage(10f, enemy.Position + Vector3.up * 0.5f, Vector3.up, ArmorClass.Medium);
                }
            }
        }
    }
}
