using System.Collections;
using UnityEngine;

namespace MiniHelldivers
{
    [DisallowMultipleComponent]
    public sealed class WeaponSystem : MonoBehaviour
    {
        private const int WeaponCount = 12;

        public WeaponSpec CurrentSpec
        {
            get { return GameContent.GetWeapon(currentType); }
        }

        public int MagazineAmmo
        {
            get { return magazines[(int)currentType]; }
        }

        public int ReserveAmmo
        {
            get { return reserves[(int)currentType]; }
        }

        public bool IsReloading { get; private set; }
        public bool StratagemMode { get; private set; }
        public bool TacticalUnlocked { get; private set; }
        public bool GrenadeEquipped { get; private set; }
        public bool GrenadeAimVisible { get; private set; }
        public int GrenadeCount
        {
            get { return throwableCounts[(int)SelectedThrowable]; }
        }
        public int GetThrowableCount(ThrowableType type)
        {
            return throwableCounts[(int)type];
        }
        public ThrowableType SelectedThrowable { get; private set; }
        public WeaponSlot CurrentSlot
        {
            get { return GameContent.GetWeaponSlot(currentType); }
        }

        public WeaponType GetEquippedWeapon(WeaponSlot slot)
        {
            return equippedTypes[(int)slot];
        }

        private PlayerController player;
        private GameManager game;
        private Transform weaponParent;
        private readonly GameObject[] weaponModels = new GameObject[WeaponCount];
        private readonly Transform[] muzzlePoints = new Transform[WeaponCount];
        private readonly Transform[] magazineParts = new Transform[WeaponCount];
        private readonly Transform[] boltParts = new Transform[WeaponCount];
        private readonly Vector3[] baseLocalPositions = new Vector3[WeaponCount];
        private readonly Vector3[] baseLocalRotations = new Vector3[WeaponCount];
        private readonly Vector3[] magazineBasePositions = new Vector3[WeaponCount];
        private readonly Vector3[] boltBasePositions = new Vector3[WeaponCount];
        private readonly int[] magazines = new int[WeaponCount];
        private readonly int[] reserves = new int[WeaponCount];
        private readonly int[] throwableCounts = new int[4];
        private readonly WeaponType[] equippedTypes = new WeaponType[3];
        private GameObject grenadeModel;
        private GameObject throwArcObject;
        private LineRenderer throwArc;
        private Material throwArcMaterial;
        private Renderer heldGrenadeBandRenderer;
        private WeaponType currentType;
        private float nextFireTime;
        private float nextMeleeTime;
        private float switchReadyTime;
        private float recoilKick;
        private float weaponBobTime;
        private Coroutine reloadRoutine;
        private WeaponType lastWeaponBeforeGrenade;
        private int weaponSlotIndex;
        private bool grenadeAimActive;

        public void Initialize(PlayerController owner)
        {
            player = owner;
            game = GameManager.Instance;

            equippedTypes[0] = owner.Loadout.Primary;
            equippedTypes[1] = owner.Loadout.Secondary;
            equippedTypes[2] = owner.Loadout.Tactical;

            weaponParent = new GameObject("Weapon Rig").transform;
            weaponParent.SetParent(player.WeaponMount, false);
            weaponParent.localPosition = Vector3.zero;

            for (int i = 0; i < WeaponCount; i++)
            {
                WeaponType type = (WeaponType)i;
                WeaponSpec spec = GameContent.GetWeapon(type);
                weaponModels[i] = BuildWeaponModel(type, spec);
                magazines[i] = spec.MagazineSize;
                reserves[i] = spec.ReserveAmmo;
                baseLocalPositions[i] = weaponModels[i].transform.localPosition;
                baseLocalRotations[i] = weaponModels[i].transform.localEulerAngles;
                if (magazineParts[i] != null)
                {
                    magazineBasePositions[i] = magazineParts[i].localPosition;
                }
                if (boltParts[i] != null)
                {
                    boltBasePositions[i] = boltParts[i].localPosition;
                }
            }

            grenadeModel = BuildHeldGrenade();
            throwableCounts[(int)ThrowableType.Stun] = 3;
            throwableCounts[(int)ThrowableType.HighExplosive] = 2;
            throwableCounts[(int)ThrowableType.Gas] = 2;
            throwableCounts[(int)ThrowableType.Incendiary] = 2;
            SelectedThrowable = ThrowableType.Stun;
            UpdateHeldThrowableVisual();
            SetWeapon(equippedTypes[0], true);
        }

        private void Update()
        {
            if (player == null || game == null || game.State != GameState.Playing || !player.IsAlive)
            {
                return;
            }

            if (StratagemMode)
            {
                weaponBobTime += Time.deltaTime * 4f;
                return;
            }

            if (Input.GetKeyDown(KeyCode.Alpha1))
            {
                SetWeapon(equippedTypes[0], false);
            }
            if (Input.GetKeyDown(KeyCode.Alpha2))
            {
                SetWeapon(equippedTypes[1], false);
            }
            if (Input.GetKeyDown(KeyCode.Alpha3))
            {
                if (TacticalUnlocked)
                {
                    SetWeapon(equippedTypes[2], false);
                }
                else if (game.Hud != null)
                {
                    game.Hud.ShowBanner("战术武器未取得  |  使用战备信标呼叫武器仓", 1.8f);
                }
            }
            if (Input.GetKeyDown(KeyCode.Alpha4))
            {
                ToggleGrenade();
            }
            if (Input.GetKeyDown(KeyCode.G))
            {
                MeleeAttack();
            }

            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.05f && !GrenadeEquipped)
            {
                weaponSlotIndex = (weaponSlotIndex + (scroll > 0f ? 1 : 2)) % 3;
                if (!TacticalUnlocked && weaponSlotIndex == 2)
                {
                    weaponSlotIndex = 0;
                }
                SetWeapon(equippedTypes[weaponSlotIndex], false);
            }
            if (Input.GetKeyDown(KeyCode.R))
            {
                TryReload();
            }

            if (GrenadeEquipped)
            {
                SetGrenadeAim(
                    Input.GetMouseButton(1)
                    && !player.IsDiving
                    && !player.StratagemEquipped);
                if (Input.GetMouseButtonDown(0)
                    && !player.IsDiving
                    && !player.StratagemEquipped
                    && Time.time >= switchReadyTime)
                {
                    ThrowGrenade();
                }
                UpdateWeaponAnimation();
                return;
            }

            bool wantsFire = CurrentSpec.Automatic
                ? Input.GetMouseButton(0)
                : Input.GetMouseButtonDown(0);

            if (wantsFire
                && !player.IsDiving
                && Time.time >= nextFireTime
                && Time.time >= switchReadyTime)
            {
                Fire();
            }

            recoilKick = Mathf.MoveTowards(recoilKick, 0f, Time.deltaTime * 4.8f);
            weaponBobTime += Time.deltaTime * (Input.GetKey(KeyCode.LeftShift) ? 11f : 7f);
            UpdateWeaponAnimation();
        }

        private void LateUpdate()
        {
            if (player == null || weaponParent == null || game == null || game.State != GameState.Playing)
            {
                return;
            }

            Vector3 target = player.GetAimTarget(CurrentSpec.Range + 30f);
            Vector3 direction = target - weaponParent.position;
            if (direction.sqrMagnitude > 0.05f)
            {
                weaponParent.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            }
        }

        public void SetWeapon(WeaponType type, bool immediate)
        {
            if (!immediate
                && GameContent.GetWeaponSlot(type) == WeaponSlot.Tactical
                && !TacticalUnlocked)
            {
                return;
            }

            if (!immediate && currentType == type && !GrenadeEquipped)
            {
                return;
            }

            if (IsReloading)
            {
                StopReload();
            }

            RestoreCurrentWeaponPose();
            SetGrenadeAim(false);
            currentType = type;
            weaponSlotIndex = GetSlotIndex(type);
            GrenadeEquipped = false;
            switchReadyTime = Time.time + (immediate ? 0f : 0.42f);

            for (int i = 0; i < WeaponCount; i++)
            {
                weaponModels[i].SetActive(i == (int)type);
            }
            if (grenadeModel != null)
            {
                grenadeModel.SetActive(false);
            }
        }

        private static int GetSlotIndex(WeaponType type)
        {
            return (int)GameContent.GetWeaponSlot(type);
        }

        public void SetStratagemMode(bool active)
        {
            StratagemMode = active;
            if (active)
            {
                if (IsReloading)
                {
                    StopReload();
                }
                GrenadeEquipped = false;
                SetGrenadeAim(false);
                for (int i = 0; i < WeaponCount; i++)
                {
                    weaponModels[i].SetActive(false);
                }
                if (grenadeModel != null)
                {
                    grenadeModel.SetActive(false);
                }
                return;
            }

            for (int i = 0; i < WeaponCount; i++)
            {
                weaponModels[i].SetActive(i == (int)currentType);
            }
            if (grenadeModel != null)
            {
                grenadeModel.SetActive(false);
            }
        }

        public void ResupplyAll()
        {
            for (int i = 0; i < WeaponCount; i++)
            {
                WeaponSpec spec = GameContent.GetWeapon((WeaponType)i);
                magazines[i] = spec.MagazineSize;
                reserves[i] = spec.ReserveAmmo;
            }
            throwableCounts[(int)ThrowableType.Stun] = 3;
            throwableCounts[(int)ThrowableType.HighExplosive] = 2;
            throwableCounts[(int)ThrowableType.Gas] = 2;
            throwableCounts[(int)ThrowableType.Incendiary] = 2;
        }

        public void UnlockTacticalWeapon()
        {
            TacticalUnlocked = true;
            SetWeapon(equippedTypes[2], false);
        }

        private void Fire()
        {
            if (IsReloading)
            {
                return;
            }

            if (MagazineAmmo <= 0)
            {
                nextFireTime = Time.time + 0.25f;
                TryReload();
                return;
            }

            magazines[(int)currentType]--;
            nextFireTime = Time.time + CurrentSpec.FireInterval;
            recoilKick = Mathf.Min(0.16f, recoilKick + CurrentSpec.Recoil * 1.6f);

            Ray aimRay = player.GetAimRay();
            Transform muzzle = muzzlePoints[(int)currentType];
            RuntimeEffects.Muzzle(muzzle.position, CurrentSpec.Accent);

            for (int i = 0; i < CurrentSpec.PelletCount; i++)
            {
                float aimMultiplier = Input.GetMouseButton(1) ? 0.42f : 1f;
                Vector3 direction = GetSpreadDirection(
                    aimRay.direction,
                    CurrentSpec.Spread * aimMultiplier);
                RaycastHit hit;
                if (!Physics.Raycast(
                    aimRay.origin,
                    direction,
                    out hit,
                    CurrentSpec.Range,
                    ~0,
                    QueryTriggerInteraction.Collide))
                {
                    continue;
                }

                if (hit.collider.transform.IsChildOf(player.transform))
                {
                    continue;
                }

                EnemyController enemy = hit.collider.GetComponentInParent<EnemyController>();
                if (enemy != null)
                {
                    bool wasAlive = !enemy.IsDead;
                    enemy.TakeDamage(
                        CurrentSpec.Damage,
                        hit.point,
                        direction,
                        CurrentSpec.Penetration);
                    RuntimeEffects.Impact(hit.point, hit.normal, new Color(0.72f, 0.9f, 0.18f));
                    if (wasAlive && game.Hud != null)
                    {
                        game.Hud.ShowHitMarker();
                    }
                    continue;
                }

                NestObjective objective = hit.collider.GetComponentInParent<NestObjective>();
                if (objective != null)
                {
                    RuntimeEffects.Impact(hit.point, hit.normal, objective.AccentColor);
                    continue;
                }

                RuntimeEffects.Impact(hit.point, hit.normal, new Color(0.92f, 0.82f, 0.55f));
            }

            player.AddRecoil(CurrentSpec.Recoil);
        }

        private void MeleeAttack()
        {
            if (Time.time < nextMeleeTime || player.IsDiving || StratagemMode)
            {
                return;
            }

            nextMeleeTime = Time.time + 0.72f;
            player.PlayMeleeGesture();
            Vector3 origin = player.transform.position + Vector3.up * 1.05f;
            Vector3 forward = player.transform.forward;
            RuntimeEffects.AttackSlash(
                origin + forward * 0.75f,
                forward,
                new Color(1f, 0.88f, 0.28f),
                1.25f);

            for (int i = EnemyController.Active.Count - 1; i >= 0; i--)
            {
                EnemyController enemy = EnemyController.Active[i];
                if (enemy == null || enemy.IsDead)
                {
                    continue;
                }

                Vector3 offset = enemy.Position + Vector3.up * 0.65f - origin;
                float distance = offset.magnitude;
                if (distance > 2.7f)
                {
                    continue;
                }

                Vector3 direction = offset.normalized;
                if (Vector3.Dot(forward, direction) < 0.2f)
                {
                    continue;
                }

                enemy.TakeDamage(
                    78f,
                    enemy.Position + Vector3.up * 0.65f,
                    direction,
                    ArmorClass.Medium);
            }
        }

        private void TryReload()
        {
            if (GrenadeEquipped
                || IsReloading
                || MagazineAmmo >= CurrentSpec.MagazineSize
                || ReserveAmmo <= 0)
            {
                return;
            }

            reloadRoutine = StartCoroutine(ReloadRoutine());
        }

        private IEnumerator ReloadRoutine()
        {
            IsReloading = true;
            int index = (int)currentType;
            GameObject model = weaponModels[index];
            Vector3 modelPosition = baseLocalPositions[index];
            Quaternion modelRotation = Quaternion.Euler(baseLocalRotations[index]);
            Transform magazine = magazineParts[index];
            Transform bolt = boltParts[index];
            Vector3 magazineBase = magazineBasePositions[index];
            Vector3 boltBase = boltBasePositions[index];
            float duration = CurrentSpec.ReloadTime;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float dip = Mathf.Sin(Mathf.PI * t);
                model.transform.localPosition = modelPosition
                    + Vector3.down * dip * 0.16f
                    + Vector3.back * dip * 0.08f;
                model.transform.localRotation = modelRotation
                    * Quaternion.Euler(10f * dip, -8f * dip, -18f * dip);

                if (magazine != null)
                {
                    float drop = t < 0.42f
                        ? Mathf.SmoothStep(0f, 1f, t / 0.42f)
                        : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.42f) / 0.46f);
                    magazine.localPosition = magazineBase + Vector3.down * drop * 0.31f;
                }
                if (bolt != null)
                {
                    float boltCycle = t > 0.55f && t < 0.78f
                        ? Mathf.Sin((t - 0.55f) / 0.23f * Mathf.PI)
                        : 0f;
                    bolt.localPosition = boltBase + Vector3.back * boltCycle * 0.12f;
                }
                yield return null;
            }

            model.transform.localPosition = modelPosition;
            model.transform.localRotation = modelRotation;
            if (magazine != null)
            {
                magazine.localPosition = magazineBase;
            }
            if (bolt != null)
            {
                bolt.localPosition = boltBase;
            }

            int needed = CurrentSpec.MagazineSize - magazines[index];
            int moved = Mathf.Min(needed, reserves[index]);
            magazines[index] += moved;
            reserves[index] -= moved;
            IsReloading = false;
            reloadRoutine = null;
        }

        private void StopReload()
        {
            if (reloadRoutine != null)
            {
                StopCoroutine(reloadRoutine);
            }
            reloadRoutine = null;
            IsReloading = false;
            RestoreCurrentWeaponPose();
        }

        private void RestoreCurrentWeaponPose()
        {
            int index = (int)currentType;
            if (weaponModels[index] == null)
            {
                return;
            }
            weaponModels[index].transform.localPosition = baseLocalPositions[index];
            weaponModels[index].transform.localRotation = Quaternion.Euler(baseLocalRotations[index]);
            if (magazineParts[index] != null)
            {
                magazineParts[index].localPosition = magazineBasePositions[index];
            }
            if (boltParts[index] != null)
            {
                boltParts[index].localPosition = boltBasePositions[index];
            }
        }

        private void UpdateWeaponAnimation()
        {
            if (GrenadeEquipped)
            {
                if (grenadeModel != null)
                {
                    float walk = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.A)
                        || Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.D)
                        ? 1f
                        : 0f;
                    grenadeModel.transform.localPosition = new Vector3(
                        0.02f + Mathf.Sin(weaponBobTime) * 0.012f * walk,
                        -0.06f + Mathf.Abs(Mathf.Cos(weaponBobTime)) * 0.016f * walk,
                        0.06f);
                    grenadeModel.transform.localRotation = Quaternion.Euler(
                        18f + Mathf.Sin(weaponBobTime) * 3f * walk,
                        0f,
                        -12f);
                }
                return;
            }

            if (IsReloading || weaponModels[(int)currentType] == null)
            {
                return;
            }

            int index = (int)currentType;
            float move = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.A)
                || Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.D)
                ? 1f
                : 0f;
            Vector3 bob = new Vector3(
                Mathf.Sin(weaponBobTime) * 0.012f * move,
                Mathf.Abs(Mathf.Cos(weaponBobTime)) * 0.018f * move,
                0f);
            weaponModels[index].transform.localPosition =
                baseLocalPositions[index] + bob + Vector3.back * recoilKick;
            weaponModels[index].transform.localRotation = Quaternion.Euler(
                baseLocalRotations[index] + new Vector3(-recoilKick * 110f, 0f, 0f));
        }

        private void ToggleGrenade()
        {
            if (StratagemMode)
            {
                return;
            }

            if (GrenadeEquipped)
            {
                SelectedThrowable = GetNextThrowable(SelectedThrowable, true);
                UpdateHeldThrowableVisual();
                if (game.Hud != null)
                {
                    game.Hud.ShowBanner(
                        GetThrowableDisplayName(SelectedThrowable) + "  x" + GrenadeCount,
                        1.2f);
                }
                return;
            }

            if (GetTotalThrowables() <= 0)
            {
                if (game.Hud != null)
                {
                    game.Hud.ShowBanner("所有投掷物已用尽", 1.4f);
                }
                return;
            }

            if (GrenadeCount <= 0)
            {
                SelectedThrowable = GetNextThrowable(SelectedThrowable, false);
                UpdateHeldThrowableVisual();
            }

            if (IsReloading)
            {
                StopReload();
            }
            lastWeaponBeforeGrenade = currentType;
            SetGrenadeAim(false);
            GrenadeEquipped = true;
            switchReadyTime = Time.time + 0.28f;
            for (int i = 0; i < WeaponCount; i++)
            {
                weaponModels[i].SetActive(false);
            }
            if (grenadeModel != null)
            {
                grenadeModel.SetActive(true);
            }
        }

        private void ThrowGrenade()
        {
            if (GrenadeCount <= 0)
            {
                ToggleGrenade();
                return;
            }

            int index = (int)SelectedThrowable;
            throwableCounts[index]--;
            Vector3 origin = player.transform.position
                + Vector3.up * 1.35f
                + player.transform.forward * 0.55f;
            Ray aimRay = player.GetAimRay();
            float throwSpeed = SelectedThrowable == ThrowableType.HighExplosive
                || SelectedThrowable == ThrowableType.Incendiary
                ? 19f
                : 16f;
            Vector3 launchVelocity = ThrowTrajectory.CalculateVelocityFromAim(
                aimRay.direction,
                throwSpeed);
            GrenadeProjectile.Throw(
                player.transform.parent,
                player,
                origin,
                launchVelocity,
                SelectedThrowable);
            player.PlayBeaconThrowGesture();
            nextFireTime = Time.time + 0.65f;

            if (GrenadeCount <= 0)
            {
                bool otherAvailable = GetTotalThrowables() > 0;
                if (otherAvailable)
                {
                    SelectedThrowable = GetNextThrowable(SelectedThrowable, false);
                    UpdateHeldThrowableVisual();
                }
                else
                {
                    SetWeapon(lastWeaponBeforeGrenade, false);
                }
            }
        }

        private void SetGrenadeAim(bool active)
        {
            if (grenadeAimActive == active)
            {
                if (active)
                {
                    UpdateThrowArc();
                }
                return;
            }

            grenadeAimActive = active;
            GrenadeAimVisible = active;
            if (player != null)
            {
                player.SetThrowAimMode(active);
            }

            if (active)
            {
                UpdateThrowArc();
            }
            else if (throwArc != null)
            {
                throwArc.positionCount = 0;
                throwArcObject.SetActive(false);
            }
        }

        private void UpdateThrowArc()
        {
            if (throwArcObject == null)
            {
                CreateThrowArc();
            }
            throwArcObject.SetActive(true);

            Vector3 origin = player.transform.position
                + Vector3.up * 1.35f
                + player.transform.forward * 0.55f;
            Ray aimRay = player.GetAimRay();
            float throwSpeed = SelectedThrowable == ThrowableType.HighExplosive
                || SelectedThrowable == ThrowableType.Incendiary
                ? 19f
                : 16f;
            Vector3 velocity = ThrowTrajectory.CalculateVelocityFromAim(
                aimRay.direction,
                throwSpeed);
            const int maxPoints = 48;
            const float step = 0.045f;
            throwArc.positionCount = maxPoints;
            Vector3 point = origin;
            int usedPoints = 0;
            for (int i = 0; i < maxPoints; i++)
            {
                throwArc.SetPosition(i, point);
                usedPoints = i + 1;

                Vector3 nextVelocity = velocity + Physics.gravity * step;
                Vector3 nextPoint = point + nextVelocity * step;
                Vector3 segment = nextPoint - point;
                float distance = segment.magnitude;
                if (distance > 0.001f)
                {
                    RaycastHit hit;
                    if (Physics.Raycast(
                        point,
                        segment / distance,
                        out hit,
                        distance,
                        ~0,
                        QueryTriggerInteraction.Collide)
                        && !hit.collider.transform.IsChildOf(player.transform))
                    {
                        throwArc.SetPosition(i, hit.point);
                        usedPoints = i + 1;
                        break;
                    }
                }

                point = nextPoint;
                velocity = nextVelocity;
            }

            throwArc.positionCount = usedPoints;
        }

        private void CreateThrowArc()
        {
            throwArcObject = new GameObject("Throw Trajectory");
            throwArcObject.transform.SetParent(transform, false);
            throwArc = throwArcObject.AddComponent<LineRenderer>();
            throwArc.useWorldSpace = true;
            throwArc.widthMultiplier = 1f;
            throwArc.startWidth = 0.065f;
            throwArc.endWidth = 0.015f;
            throwArc.numCapVertices = 4;
            throwArc.textureMode = LineTextureMode.Stretch;
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                shader = Shader.Find("Unlit/Color");
            }
            if (shader == null)
            {
                shader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            }
            if (shader == null)
            {
                shader = Shader.Find("Sprites/Default");
            }
            if (shader == null)
            {
                shader = Shader.Find("UI/Default");
            }
            throwArcMaterial = new Material(shader);
            throwArcMaterial.color = Color.white;
            if (throwArcMaterial.HasProperty("_BaseColor"))
            {
                throwArcMaterial.SetColor("_BaseColor", Color.white);
            }
            throwArc.sharedMaterial = throwArcMaterial;
            Color color = GetThrowableColor(SelectedThrowable);
            throwArc.startColor = new Color(color.r, color.g, color.b, 0.95f);
            throwArc.endColor = new Color(color.r, color.g, color.b, 0.12f);
            throwArc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            throwArc.receiveShadows = false;
        }

        private void OnDestroy()
        {
            if (throwArcMaterial != null)
            {
                Destroy(throwArcMaterial);
                throwArcMaterial = null;
            }
        }

        private static Color GetThrowableColor(ThrowableType type)
        {
            switch (type)
            {
                case ThrowableType.HighExplosive:
                    return new Color(1f, 0.24f, 0.04f);
                case ThrowableType.Gas:
                    return new Color(0.42f, 0.95f, 0.12f);
                case ThrowableType.Incendiary:
                    return new Color(1f, 0.46f, 0.03f);
                default:
                    return new Color(0.2f, 0.8f, 1f);
            }
        }

        private static string GetThrowableDisplayName(ThrowableType type)
        {
            switch (type)
            {
                case ThrowableType.HighExplosive:
                    return "G-16 瞬爆雷";
                case ThrowableType.Gas:
                    return "G-4 毒气雷";
                case ThrowableType.Incendiary:
                    return "G-10 燃烧雷";
                default:
                    return "G-23 晕眩雷";
            }
        }

        private int GetTotalThrowables()
        {
            int total = 0;
            for (int i = 0; i < throwableCounts.Length; i++)
            {
                total += throwableCounts[i];
            }
            return total;
        }

        private ThrowableType GetNextThrowable(
            ThrowableType current,
            bool allowEmpty)
        {
            for (int step = 1; step <= throwableCounts.Length; step++)
            {
                int index = ((int)current + step) % throwableCounts.Length;
                if (allowEmpty || throwableCounts[index] > 0)
                {
                    return (ThrowableType)index;
                }
            }
            return current;
        }

        private void UpdateHeldThrowableVisual()
        {
            if (heldGrenadeBandRenderer == null)
            {
                return;
            }

            Color color;
            switch (SelectedThrowable)
            {
                case ThrowableType.HighExplosive:
                    color = new Color(1f, 0.22f, 0.04f);
                    break;
                case ThrowableType.Gas:
                    color = new Color(0.42f, 0.9f, 0.12f);
                    break;
                case ThrowableType.Incendiary:
                    color = new Color(1f, 0.48f, 0.03f);
                    break;
                default:
                    color = new Color(0.16f, 0.68f, 1f);
                    break;
            }
            Material band = RuntimeAssets.GetMaterial(
                "held_throwable_" + SelectedThrowable.ToString().ToLowerInvariant(),
                color,
                0.18f,
                0.48f,
                3f);
            heldGrenadeBandRenderer.sharedMaterial = band;
        }

        private static Vector3 GetSpreadDirection(Vector3 forward, float spread)
        {
            Vector3 right = Vector3.Cross(forward, Vector3.up).normalized;
            Vector3 up = Vector3.Cross(right, forward).normalized;
            Vector2 random = Random.insideUnitCircle * spread;
            return (forward + right * random.x + up * random.y).normalized;
        }

        private GameObject BuildWeaponModel(WeaponType type, WeaponSpec spec)
        {
            WeaponSlot slot = GameContent.GetWeaponSlot(type);
            bool secondary = slot == WeaponSlot.Secondary;
            bool tactical = slot == WeaponSlot.Tactical;
            string key = type.ToString().ToLowerInvariant();
            Material body = RuntimeAssets.GetMaterial(
                key + "_body",
                tactical
                    ? new Color(0.10f, 0.115f, 0.11f)
                    : secondary
                        ? new Color(0.15f, 0.16f, 0.16f)
                        : new Color(0.13f, 0.145f, 0.135f),
                0.7f,
                0.44f);
            Material accent = RuntimeAssets.GetMaterial(
                key + "_accent",
                spec.Accent,
                0.18f,
                0.42f,
                tactical ? 1.8f : 1.1f);

            GameObject root = NewWeaponRoot(type);
            Vector3 receiverScale = secondary
                ? new Vector3(0.14f, 0.17f, 0.34f)
                : tactical
                    ? new Vector3(0.29f, 0.24f, 0.84f)
                    : new Vector3(0.21f, 0.17f, 0.64f);
            float muzzleZ = secondary ? 0.45f : tactical ? 1.12f : 0.86f;
            float barrelLength = secondary ? 0.12f : tactical ? 0.48f : 0.30f;
            float barrelRadius = tactical ? 0.075f : secondary ? 0.045f : 0.06f;

            RuntimeAssets.Primitive(
                "Receiver",
                PrimitiveType.Cube,
                root.transform,
                Vector3.zero,
                receiverScale,
                body);
            RuntimeAssets.Primitive(
                "Barrel",
                PrimitiveType.Cylinder,
                root.transform,
                new Vector3(0f, 0.025f, receiverScale.z * 0.52f + barrelLength * 0.55f),
                new Vector3(barrelRadius, barrelLength, barrelRadius),
                body).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            GameObject magazine = RuntimeAssets.Primitive(
                "Magazine",
                PrimitiveType.Cube,
                root.transform,
                new Vector3(0f, -receiverScale.y * 0.9f, secondary ? 0.02f : 0.02f),
                secondary
                    ? new Vector3(0.085f, 0.2f, 0.1f)
                    : new Vector3(0.13f, 0.28f, 0.18f),
                body);
            magazine.transform.localRotation = Quaternion.Euler(-7f, 0f, 0f);
            RuntimeAssets.Primitive(
                "Stock",
                PrimitiveType.Cube,
                root.transform,
                new Vector3(0f, -0.01f, -receiverScale.z * 0.78f),
                secondary
                    ? new Vector3(0.12f, 0.12f, 0.18f)
                    : new Vector3(0.19f, 0.14f, 0.34f),
                body);
            RuntimeAssets.Primitive(
                "Optic",
                PrimitiveType.Cube,
                root.transform,
                new Vector3(0f, receiverScale.y * 0.72f, 0.08f),
                secondary
                    ? new Vector3(0.06f, 0.055f, 0.09f)
                    : new Vector3(0.09f, 0.07f, 0.17f),
                accent);
            GameObject bolt = RuntimeAssets.Primitive(
                "Bolt",
                PrimitiveType.Cube,
                root.transform,
                new Vector3(receiverScale.x * 0.58f, receiverScale.y * 0.34f, -0.04f),
                new Vector3(0.08f, 0.035f, 0.14f),
                accent);

            if (type == WeaponType.TacticalArcThrower)
            {
                RuntimeAssets.Primitive(
                    "Arc Prong L",
                    PrimitiveType.Cube,
                    root.transform,
                    new Vector3(-0.12f, 0f, muzzleZ),
                    new Vector3(0.05f, 0.05f, 0.25f),
                    accent);
                RuntimeAssets.Primitive(
                    "Arc Prong R",
                    PrimitiveType.Cube,
                    root.transform,
                    new Vector3(0.12f, 0f, muzzleZ),
                    new Vector3(0.05f, 0.05f, 0.25f),
                    accent);
            }
            else if (type == WeaponType.TacticalFlamethrower)
            {
                RuntimeAssets.Primitive(
                    "Fuel Tank",
                    PrimitiveType.Cylinder,
                    root.transform,
                    new Vector3(-0.22f, -0.03f, -0.18f),
                    new Vector3(0.16f, 0.34f, 0.16f),
                    accent);
            }
            else if (type == WeaponType.PrimaryScorcher)
            {
                RuntimeAssets.Primitive(
                    "Plasma Cell",
                    PrimitiveType.Cylinder,
                    root.transform,
                    new Vector3(0f, receiverScale.y * 0.62f, -0.08f),
                    new Vector3(0.09f, 0.2f, 0.09f),
                    accent);
            }

            FinishWeapon(
                root,
                type,
                new Vector3(0f, 0.025f, muzzleZ),
                magazine.transform,
                bolt.transform);
            return root;
        }

        private GameObject BuildHeldGrenade()
        {
            Material shell = RuntimeAssets.GetMaterial(
                "grenade_held_shell",
                new Color(0.13f, 0.15f, 0.14f),
                0.68f,
                0.42f);
            Material band = RuntimeAssets.GetMaterial(
                "grenade_held_band",
                new Color(0.92f, 0.28f, 0.06f),
                0.25f,
                0.4f,
                1.5f);
            GameObject root = new GameObject("Held Throwable");
            root.transform.SetParent(weaponParent, false);
            root.transform.localPosition = new Vector3(0.02f, -0.06f, 0.06f);
            root.transform.localRotation = Quaternion.Euler(18f, 0f, -12f);
            RuntimeAssets.Primitive(
                "Throwable Body",
                PrimitiveType.Sphere,
                root.transform,
                Vector3.zero,
                new Vector3(0.2f, 0.25f, 0.2f),
                shell);
            GameObject bandObject = RuntimeAssets.Primitive(
                "Throwable Band",
                PrimitiveType.Cylinder,
                root.transform,
                Vector3.zero,
                new Vector3(0.215f, 0.05f, 0.215f),
                band);
            heldGrenadeBandRenderer = bandObject.GetComponent<Renderer>();
            root.SetActive(false);
            return root;
        }

        private GameObject NewWeaponRoot(WeaponType type)
        {
            GameObject root = new GameObject(GameContent.GetWeapon(type).Name);
            root.transform.SetParent(weaponParent, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            return root;
        }

        private void FinishWeapon(
            GameObject root,
            WeaponType type,
            Vector3 muzzlePosition,
            Transform magazine,
            Transform bolt)
        {
            int index = (int)type;
            GameObject muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = muzzlePosition;
            muzzlePoints[index] = muzzle.transform;
            magazineParts[index] = magazine;
            boltParts[index] = bolt;
        }
    }
}
