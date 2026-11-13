using UnityEngine;

namespace MiniHelldivers
{
    // These corrections move the rendered body only. The capsule, aim ray and
    // projectile direction continue to belong to gameplay.
    internal sealed class PlayerMotionTransitions
    {
        private Vector3 previousVelocity, filteredAcceleration;
        private bool initialized;
        private float previousYaw, filteredYawRate, torsoTwist, torsoVelocity;
        private Vector3 carryOffset, carryVelocity;
        private float damageTime, damageStrength;
        internal Vector3 Lean { get; private set; }
        internal float Compression { get; private set; }
        internal float DamageResponse { get; private set; }
        internal float TorsoTwist { get { return torsoTwist; } }
        internal Vector3 CarryOffset { get { return carryOffset; } }

        internal static float StanceWeight(float current, bool active, ref float velocity, float dt)
        {
            if (dt <= 0f) return current;
            float target = active ? 1f : 0f;
            float next = Mathf.SmoothDamp(current, target, ref velocity, .16f, Mathf.Infinity, Mathf.Min(dt, .1f));
            if (Mathf.Abs(next - target) < .0005f) { velocity = 0f; return target; }
            return Mathf.Clamp01(next);
        }

        internal void Hit(float damage)
        {
            damageStrength = Mathf.Max(damageStrength, Mathf.Clamp01(damage / 35f));
            damageTime = .32f;
        }

        internal void Tick(Transform root, Vector3 worldVelocity, bool grounded, bool diving, float dt)
        {
            dt = Mathf.Clamp(dt, .001f, .1f);
            worldVelocity.y = 0f;
            if (!initialized) { previousVelocity = worldVelocity; previousYaw = root.eulerAngles.y; initialized = true; }
            Vector3 acceleration = Vector3.ClampMagnitude((worldVelocity - previousVelocity) / dt, 38f);
            previousVelocity = worldVelocity;
            filteredAcceleration = Vector3.Lerp(filteredAcceleration, acceleration, 1f - Mathf.Exp(-dt * 9f));
            Vector3 local = root.InverseTransformDirection(filteredAcceleration);
            float weight = grounded && !diving ? 1f : 0f;
            float yawRate = Mathf.Clamp(Mathf.DeltaAngle(previousYaw,root.eulerAngles.y)/dt,-300f,300f);
            previousYaw = root.eulerAngles.y;
            filteredYawRate = Mathf.Lerp(filteredYawRate,yawRate,1f-Mathf.Exp(-dt*10f));
            // Shoulders settle after the hips turn; both hands still solve to
            // their actual grips. No free-running camera/idle oscillation.
            torsoTwist = Mathf.SmoothDamp(torsoTwist,Mathf.Clamp(-filteredYawRate*.025f,-6f,6f)*weight,
                ref torsoVelocity,.12f,90f,dt);
            Vector3 desiredCarry = Vector3.ClampMagnitude(-local*.00085f, .026f)*weight;
            carryOffset = Vector3.SmoothDamp(carryOffset,desiredCarry,ref carryVelocity,.10f,.35f,dt);
            Vector3 desired = new Vector3(Mathf.Clamp(local.z * .09f, -2.8f, 2.8f), 0f,
                Mathf.Clamp(-local.x * .075f, -2.4f, 2.4f)) * weight;
            Lean = Vector3.Lerp(Lean, desired, 1f - Mathf.Exp(-dt * 12f));
            Compression = Mathf.Lerp(Compression, Mathf.Clamp01(-local.z / 32f) * .022f * weight,
                1f - Mathf.Exp(-dt * 12f));
            damageTime = Mathf.Max(0f, damageTime - dt);
            // A quick brace followed by a slower release avoids an oscillating hit animation.
            float hitProgress = 1f - damageTime / .32f;
            DamageResponse = damageTime > 0f ? damageStrength * Mathf.Sin(hitProgress * Mathf.PI)
                * (1f - hitProgress * .4f) : 0f;
            if (damageTime <= 0f) damageStrength = 0f;
        }

        internal static Vector3 ReloadHand(float progress, Vector3 support, Vector3 magazine,
            Vector3 belt, Vector3 bolt, Vector3 up, Vector3 outward)
        {
            float t = Mathf.Clamp01(progress);
            Vector3 extracted = magazine - up * .025f;
            if (t < .16f) return Arc(support, magazine, t / .16f, outward * .035f);
            if (t < .28f) return Arc(magazine, extracted, (t - .16f) / .12f, Vector3.zero);
            if (t < .42f) return Arc(extracted, belt, (t - .28f) / .14f, outward * .055f);
            if (t < .62f) return Arc(belt, magazine, (t - .42f) / .20f, outward * .055f);
            if (t < .70f) return magazine;
            if (t < .78f) return Arc(magazine, bolt, (t - .70f) / .08f, outward * .04f);
            if (t < .90f) return bolt;
            return Arc(bolt, support, (t - .90f) / .10f, outward * .03f);
        }

        internal static float MagazineGrip(float progress)
        {
            // Keep fingers around the held magazine until it has been inserted.
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.12f, .22f, progress))
                * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.62f, .72f, progress)));
        }

        private static Vector3 Arc(Vector3 from, Vector3 to, float t, Vector3 clearance)
        {
            float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            return Vector3.Lerp(from, to, eased) + clearance * (4f * eased * (1f - eased));
        }
    }
}
