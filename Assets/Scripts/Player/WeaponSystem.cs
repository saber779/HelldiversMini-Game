using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    [DisallowMultipleComponent]
    public sealed partial class WeaponSystem : MonoBehaviour
    {
        private static readonly int WeaponCount = System.Enum.GetValues(typeof(WeaponType)).Length;
        public const float RecoilScale = 0.7f;
        private float shotShakeStrength;
        private float lastShotTime = -100f;
        private int burstShots;
        private float mechanicalCycleTime=-1f;
        private WeaponType mechanicalCycleWeapon;
        private WeaponType lastPresentedShot;
        internal bool IsFiringRecently => lastPresentedShot == currentType && !GrenadeEquipped && !IsReloading
            && Time.time - lastShotTime < .28f;

        private void RecordShotPresentation(WeaponType type)
        {
            lastPresentedShot = type;
            lastShotTime = Time.time;
        }

        internal WeaponShotMotion SampleShotMotion()
        {
            if (lastPresentedShot != currentType || GrenadeEquipped || IsReloading || player == null
                || !player.IsAlive || player.IsDiving || player.IsHandThrowing) return default;
            return WeaponShotMotion.Sample(currentType, Time.time - lastShotTime, CurrentSpec.FireInterval,
                player.IsAiming, player.Stance);
        }

        public WeaponSpec CurrentSpec
        {
            get
            {
                var spec = GameContent.GetWeapon(currentType);
                var expedition = game != null && game.Mission != null ? game.Mission.Expedition : null;
                if (expedition != null) { spec.Recoil *= expedition.RecoilMultiplier; spec.ReloadTime *= expedition.ReloadMultiplier; }
                return spec;
            }
        }
        internal WeaponType CurrentType { get { return currentType; } }

        public int MagazineAmmo
        {
            get { return magazines[(int)currentType]; }
        }

        public int ReserveAmmo
        {
            get { return reserves[(int)currentType]; }
        }

        public bool IsReloading { get; private set; }
        public float ReloadProgress { get; private set; }
        public float ChargeProgress { get; private set; }
        public bool GuidedAimVisible {get {return currentType==WeaponType.TacticalSpear && !GrenadeEquipped && !StratagemMode;}}
        public bool HasGuidedLock {get;private set;}
        private float nextGuidedCheck;
        public float CurrentSpread
        {
            get
            {
                if (player == null) return CurrentSpec.Spread;
                float accuracy = player.IsAiming ? 0.5f : 1f;
                float movement = 1f + Mathf.Clamp01(player.MovementSpeed / 7.2f)
                    * (player.IsRunning ? 1.5f : 0.65f);
                if (player.IsAirborne) movement *= 1.65f;
                if (player.IsDiveLanding) movement *= 0.65f;
                return Mathf.Max(0.0018f, CurrentSpec.Spread * accuracy * movement + shotBloom);
            }
        }
        public Vector3 LastShotDirection { get; private set; }
        public Vector3 LastShotOrigin { get; private set; }
        public Vector3 LastShotTarget { get; private set; }
        public Vector2 AimViewportPosition
        {
            get { return new Vector2(0.5f, 0.5f); }
        }
        public Vector2 AimCameraOffset
        {
            get { return player == null || !player.IsAiming || GrenadeEquipped || StratagemMode ? Vector2.zero
                : new Vector2(-Mathf.Atan(aimSway.y), Mathf.Atan(aimSway.x)) * Mathf.Rad2Deg; }
        }
        public float CurrentThrowSpeed
        {
            get { return StratagemMode ? 16f : SelectedThrowable == ThrowableType.HighExplosive
                || SelectedThrowable == ThrowableType.Incendiary ? 19f : 16f; }
        }
        public Transform ReloadHandTarget
        {
            get { return ReloadProgress < 0.74f ? magazineParts[(int)currentType] : boltParts[(int)currentType]; }
        }
        public Transform SupportGrip { get { return supportGrips[(int)currentType]; } }
        public Transform RearGrip { get { return rearGrips[(int)currentType]; } }
        public Transform MagazineInteraction { get { return magazineParts[(int)currentType]; } }
        public Transform BoltInteraction { get { return boltParts[(int)currentType]; } }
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
        private ShootingEffects shotEffects;
        internal PlayerProjectile LastProjectile { get; private set; }
        private Transform weaponParent;
        private readonly GameObject[] weaponModels = new GameObject[WeaponCount];
        private readonly Transform[] muzzlePoints = new Transform[WeaponCount];
        private readonly Transform[] magazineParts = new Transform[WeaponCount];
        private readonly Transform[] boltParts = new Transform[WeaponCount];
        private readonly Transform[] shotCycleParts = new Transform[WeaponCount];
        private readonly Transform[] supportGrips = new Transform[WeaponCount];
        private readonly Transform[] rearGrips = new Transform[WeaponCount];
        private readonly Vector3[] baseLocalPositions = new Vector3[WeaponCount];
        private readonly Vector3[] baseLocalRotations = new Vector3[WeaponCount];
        private readonly Vector3[] magazineBasePositions = new Vector3[WeaponCount];
        private readonly Vector3[] boltBasePositions = new Vector3[WeaponCount];
        private readonly Vector3[] shotCycleBasePositions = new Vector3[WeaponCount];
        private GameObject reloadHandMagazine;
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
        private float shotBloom;
        private Vector2 aimSway;
        private Vector2 aimKick;
        private float aimSwayTime;
        private readonly RaycastHit[] bulletHits = new RaycastHit[64];
        private float weaponBobTime;
        private Coroutine reloadRoutine;
        private WeaponType lastWeaponBeforeGrenade;
        private int weaponSlotIndex;
        private bool grenadeAimActive;

        public void Initialize(PlayerController owner)
        {
            foreach(object step in InitializeSteps(owner)) { }
        }
        internal IEnumerable<object> InitializeSteps(PlayerController owner)
        {
            player = owner;
            game = GameManager.Instance;
            shotEffects = ShootingEffects.Get(player.transform.parent);

            equippedTypes[0] = owner.Loadout.Primary;
            equippedTypes[1] = owner.Loadout.Secondary;
            equippedTypes[2] = owner.Loadout.Tactical;

            weaponParent = new GameObject("Weapon Rig").transform;
            weaponParent.SetParent(player.WeaponMount, false);
            weaponParent.localPosition = Vector3.zero;

            for (int i = 0; i < WeaponCount; i++)
            {
                WeaponSpec spec = GameContent.GetWeapon((WeaponType)i);
                magazines[i] = spec.MagazineSize;
                reserves[i] = spec.ReserveAmmo;
            }
            for (int slot = 0; slot < equippedTypes.Length; slot++)
            {
                EnsureWeaponModel(equippedTypes[slot]);
                yield return null;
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

        private void EnsureWeaponModel(WeaponType type)
        {
            int i = (int)type;
            if (weaponModels[i] != null) return;
            GameObject model = BuildWeaponModel(type,GameContent.GetWeapon(type));
            weaponModels[i] = model;
            baseLocalPositions[i] = model.transform.localPosition;
            baseLocalRotations[i] = model.transform.localEulerAngles;
            if (magazineParts[i] != null) magazineBasePositions[i] = magazineParts[i].localPosition;
            if (boltParts[i] != null) boltBasePositions[i] = boltParts[i].localPosition;
            if (shotCycleParts[i] != null) shotCycleBasePositions[i] = shotCycleParts[i].localPosition;
            model.SetActive(false);
        }

        private void Update()
        {
            if (player == null || player.LanReplica) return;
            using (player.OwnerInput()) TickWeapon();
        }
        private void TickWeapon()
        {
            if (player == null || game == null || game.State != GameState.Playing || !player.IsAlive)
            {
                return;
            }
            if (player.BlocksInput) { ChargeProgress=0f; SetGrenadeAim(false); UpdateWeaponAnimation(); return; }
            if(GuidedAimVisible && Time.time>=nextGuidedCheck)
            {
                nextGuidedCheck=Time.time+.15f;Ray ray=player.GetAimRay();
                HasGuidedLock=ArsenalExpansion.LockTarget(ray.origin,ray.direction)!=null;
            }
            if(mechanicalCycleTime>=0f && Time.time>=mechanicalCycleTime)
            {
                mechanicalCycleTime=-1f;
                if(currentType==mechanicalCycleWeapon && !IsReloading && !GrenadeEquipped && !StratagemMode)
                    CombatAudio.Play(player.transform.parent,WeaponHandling.Get(currentType).CycleCue,player.transform.position,.34f,1);
            }

            if (StratagemMode)
            {
                ChargeProgress=0f;
                SetGrenadeAim(GameSettings.Held(GameAction.Aim) && !player.IsDiving && player.StratagemEquipped);
                weaponBobTime += Time.deltaTime * 4f;
                return;
            }

            if(player.IsHandThrowing) {UpdateWeaponAnimation();return;}
            if(grenadeModel!=null && GrenadeEquipped) grenadeModel.SetActive(true);
            if (GameSettings.Down(GameAction.Primary))
            {
                SetWeapon(equippedTypes[0], false);
            }
            if (GameSettings.Down(GameAction.Secondary))
            {
                SetWeapon(equippedTypes[1], false);
            }
            if (GameSettings.Down(GameAction.Tactical))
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
            if (GameSettings.Down(GameAction.Grenade))
            {
                ToggleGrenade();
            }
            if (GameSettings.Down(GameAction.Melee))
            {
                MeleeAttack();
            }

            float scroll = GameSettings.RemoteInput?.scroll ?? Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.05f && !GrenadeEquipped)
            {
                weaponSlotIndex = (weaponSlotIndex + (scroll > 0f ? 1 : 2)) % 3;
                if (!TacticalUnlocked && weaponSlotIndex == 2)
                {
                    weaponSlotIndex = 0;
                }
                SetWeapon(equippedTypes[weaponSlotIndex], false);
            }
            if (GameSettings.Down(GameAction.Reload))
            {
                TryReload();
            }

            if (GrenadeEquipped)
            {
                ChargeProgress=0f;
                SetGrenadeAim(
                    GameSettings.Held(GameAction.Aim)
                    && !player.IsDiving
                    && !player.StratagemEquipped);
                if (GameSettings.Down(GameAction.Fire)
                    && !player.IsDiving
                    && !player.StratagemEquipped
                    && Time.time >= nextFireTime
                    && Time.time >= switchReadyTime)
                {
                    ThrowGrenade();
                }
                UpdateWeaponAnimation();
                return;
            }

            bool wantsFire = CurrentSpec.Automatic
                ? GameSettings.Held(GameAction.Fire) || (player.LanRemote && GameSettings.Down(GameAction.Fire))
                : GameSettings.Down(GameAction.Fire);
            if(currentType==WeaponType.TacticalQuasar)
                wantsFire=AdvanceCharge(GameSettings.Held(GameAction.Fire),Time.deltaTime);

            if (wantsFire
                && Time.time >= nextFireTime
                && Time.time >= switchReadyTime)
            {
                Fire();
            }

            recoilKick = Mathf.MoveTowards(recoilKick, 0f, Time.deltaTime * 4.8f);
            shotBloom = Mathf.MoveTowards(shotBloom, 0f, Time.deltaTime * 0.036f);
            weaponBobTime += Time.deltaTime * (GameSettings.Held(GameAction.Sprint) ? 11f : 7f);
            UpdateWeaponAnimation();
        }

        private void LateUpdate()
        {
            if (player == null || weaponParent == null || game == null || game.State != GameState.Playing)
            {
                return;
            }

            if (player.Avatar != null)
            {
                // The avatar owns the carry/aim constraint. Rotating this independently
                // would undo the chest carry pose and separate the supporting hand.
                weaponParent.localRotation = Quaternion.identity;
                return;
            }
            ApplyShotAction();
            Vector3 target = player.GetAimTarget(CurrentSpec.Range + 30f);
            Vector3 direction = target - weaponParent.position;
            if (direction.sqrMagnitude > 0.05f)
            {
                weaponParent.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            }
        }

        internal void ApplyShotAction()
        {
            int index = (int)currentType;
            Vector3 stroke = Vector3.back * SampleShotMotion().Action;
            if (!IsReloading && boltParts[index] != null)
                boltParts[index].localPosition = boltBasePositions[index] + stroke;
            if (shotCycleParts[index] != null)
                shotCycleParts[index].localPosition = shotCycleBasePositions[index] + stroke;
        }

        internal bool AdvanceCharge(bool held,float dt)
        {
            if(held && MagazineAmmo<=0 && !IsReloading)TryReload();
            if(!held || IsReloading || MagazineAmmo<=0 || Time.time<nextFireTime || Time.time<switchReadyTime)
            {ChargeProgress=0;return false;}
            ChargeProgress=Mathf.Min(1f,ChargeProgress+Mathf.Max(0f,dt)/1.4f);
            return ChargeProgress>=1f;
        }

        internal void UpdateAimSway(float deltaTime)
        {
            // Camera rotation carries the sway; the reticle and firing ray stay at screen center.
            if (player == null || !player.IsAiming || GrenadeEquipped || StratagemMode)
            {
                aimSway = Vector2.zero;
                aimKick = Vector2.zero;
                shotShakeStrength = 0f;
                return;
            }
            // No breathing/random motion before a real shot, including while aiming.
            shotShakeStrength = Mathf.MoveTowards(shotShakeStrength, 0f, deltaTime * 8f);
            aimKick = Vector2.MoveTowards(aimKick, Vector2.zero, deltaTime * 0.09f);
            if (shotShakeStrength <= 0f && aimKick == Vector2.zero)
            {
                aimSway = Vector2.MoveTowards(aimSway, Vector2.zero, deltaTime * 0.18f);
                return;
            }
            aimSwayTime += deltaTime * WeaponHandling.Get(currentType).ShakeRate;
            Vector2 noise = new Vector2(Mathf.PerlinNoise(aimSwayTime, 17.7f) * 2f - 1f,
                Mathf.PerlinNoise(61.3f, aimSwayTime) * 2f - 1f);
            float amount = Mathf.Min(CurrentSpec.Recoil * RecoilScale * WeaponBallistics.RecoilMultiplier(player) * 0.23f, 0.014f);
            Vector2 desired = Vector2.ClampMagnitude(noise * amount * 2.1f * shotShakeStrength + aimKick, 0.045f);
            aimSway = Vector2.Lerp(aimSway, desired, 1f - Mathf.Exp(-deltaTime * 15f));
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
            EnsureWeaponModel(type);
            burstShots=0;mechanicalCycleTime=-1f;
            ChargeProgress=0f;
            HasGuidedLock=false;nextGuidedCheck=0;
            weaponSlotIndex = GetSlotIndex(type);
            GrenadeEquipped = false;
            switchReadyTime = Time.time + (immediate ? 0f : 0.42f);

            for (int i = 0; i < WeaponCount; i++)
            {
                if (weaponModels[i] != null) weaponModels[i].SetActive(i == (int)type);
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
            SetGrenadeAim(false);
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
                    if (weaponModels[i] != null) weaponModels[i].SetActive(false);
                }
                if (grenadeModel != null)
                {
                    grenadeModel.SetActive(false);
                }
                return;
            }

            for (int i = 0; i < WeaponCount; i++)
            {
                if (weaponModels[i] != null) weaponModels[i].SetActive(i == (int)currentType);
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
            int index=(int)equippedTypes[2];WeaponSpec spec=GameContent.GetWeapon(equippedTypes[2]);
            if(IsReloading && currentType==equippedTypes[2])StopReload();
            magazines[index]=spec.MagazineSize;reserves[index]=spec.ReserveAmmo;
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
                CombatAudio.Play(player.transform.parent,"weapon_dry",player.transform.position,.32f,2);
                nextFireTime = Time.time + 0.25f;
                TryReload();
                return;
            }

            EnemyController guidedTarget=null;
            if(currentType==WeaponType.TacticalSpear)
            {
                Ray lockRay=player.GetAimRay();
                guidedTarget=ArsenalExpansion.LockTarget(lockRay.origin,lockRay.direction);
                if(guidedTarget==null){nextFireTime=Time.time+.35f;game.Hud?.ShowBanner("需要瞄准 8–180 米内无遮挡的中甲或重甲目标",1.3f);return;}
            }
            ChargeProgress=0f;
            WeaponHandlingProfile handling=WeaponHandling.Get(currentType);
            burstShots=Time.time-lastShotTime>Mathf.Max(.32f,CurrentSpec.FireInterval*2.4f)?1:burstShots+1;
            if(handling.CycleCue!=null)
            {mechanicalCycleWeapon=currentType;mechanicalCycleTime=Time.time+Mathf.Min(.28f,CurrentSpec.FireInterval*.42f);}
            magazines[(int)currentType]--;
            CombatAudio.Play(player.transform.parent,"weapon_"+currentType,muzzlePoints[(int)currentType].position,
                currentType==WeaponType.TacticalHeavyMachineGun || currentType==WeaponType.TacticalAntiMaterielRifle ? .8f : .66f,3,Random.Range(.97f,1.03f));
            LastProjectile = null;
            shotShakeStrength = 1f;
            RecordShotPresentation(currentType);
            EnemySpawner director = player.GetComponentInParent<EnemySpawner>();
            if (director != null) director.ReportGunfire(player.transform.position, CurrentSpec.Damage);
            nextFireTime = Time.time + CurrentSpec.FireInterval;
            float shotRecoil = CurrentSpec.Recoil * RecoilScale * WeaponBallistics.RecoilMultiplier(player)
                * WeaponHandling.BurstImpulse(currentType,burstShots);
            recoilKick = Mathf.Min(0.065f * RecoilScale, recoilKick + shotRecoil * .65f * handling.VisualKick);
            shotBloom = Mathf.Min(0.016f * RecoilScale, shotBloom + shotRecoil * 0.08f);
            aimKick = Vector2.ClampMagnitude(aimKick + new Vector2(
                Random.Range(-0.12f, 0.12f), 0.38f) * shotRecoil, 0.024f * RecoilScale);

            Ray aimRay = player.GetAimRay();
            Transform muzzle = muzzlePoints[(int)currentType];
            shotEffects.Muzzle(muzzle, aimRay.direction, currentType, boltParts[(int)currentType]);
            game.Lan.BroadcastEffect(1,player.LanId,muzzle.position,aimRay.direction * Mathf.Min(48f,CurrentSpec.Range),(int)currentType);

            if (currentType == WeaponType.TacticalGrenadeLauncher)
            {
                RaycastHit grenadeHit;
                Vector3 grenadeTarget = FindBulletHit(aimRay.origin, aimRay.direction, CurrentSpec.Range, out grenadeHit)
                    ? grenadeHit.point : aimRay.origin + aimRay.direction * CurrentSpec.Range;
                Vector3 grenadeDirection = (grenadeTarget - muzzle.position).normalized;
                LastShotDirection = grenadeDirection;
                LastShotOrigin = muzzle.position;
                LastShotTarget = grenadeTarget;
                GrenadeProjectile.LaunchRound(player.transform.parent, player, muzzle.position,
                    grenadeDirection * 34f, CurrentSpec.Damage);
                player.AddRecoil(shotRecoil,handling.ReturnSpeed,handling.Lateral);
                return;
            }

            for (int i = 0; i < CurrentSpec.PelletCount; i++)
            {
                Vector3 direction = GetPelletDirection(aimRay.direction, i, CurrentSpec.PelletCount,
                    CurrentSpec.Spread);
                RaycastHit hit;
                bool cameraHit = FindBulletHit(aimRay.origin, direction, CurrentSpec.Range, out hit);
                Vector3 target = cameraHit ? hit.point : aimRay.origin + direction * CurrentSpec.Range;
                direction = (target - muzzle.position).normalized;
                if (i == 0)
                {
                    LastShotDirection = direction;
                    LastShotOrigin = muzzle.position;
                    LastShotTarget = target;
                }
                if (currentType == WeaponType.TacticalLaserCannon || currentType == WeaponType.TacticalArcThrower
                    || currentType == WeaponType.TacticalFlamethrower)
                {
                    bool hitSomething = FindBulletHit(muzzle.position, direction,
                        Mathf.Min(CurrentSpec.Range, Vector3.Distance(muzzle.position, target) + .04f), out hit);
                    shotEffects.BeamShot(muzzle.position, hitSomething ? hit.point : target, currentType);
                    if (hitSomething) PlayerProjectile.ResolveHit(player.transform.parent, player, CurrentSpec, currentType, direction, hit, hit.distance);
                    continue;
                }
                PlayerProjectile projectile = shotEffects.Fire(player,CurrentSpec,currentType,muzzle.position,direction,CurrentSpec.Range);
                if(guidedTarget!=null)projectile.Guide(guidedTarget);
                if (i == 0) LastProjectile = projectile;
            }

            player.AddRecoil(shotRecoil,handling.ReturnSpeed,handling.Lateral);
        }

        private bool FindBulletHit(Vector3 origin, Vector3 direction, float range, out RaycastHit nearest)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, bulletHits, range, ~0,
                QueryTriggerInteraction.Collide);
            nearest = default(RaycastHit);
            float distance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (bulletHits[i].collider.transform.IsChildOf(player.transform)
                    || bulletHits[i].collider.isTrigger && bulletHits[i].collider.GetComponentInParent<EnemyController>() == null
                    || bulletHits[i].distance >= distance) continue;
                nearest = bulletHits[i];
                distance = nearest.distance;
            }
            return distance < float.MaxValue;
        }

        private void MeleeAttack()
        {
            if (Time.time < nextMeleeTime || player.IsDiving || StratagemMode
                || !player.TrySpendStamina(PlayerController.MeleeStaminaCost))
            {
                return;
            }

            nextMeleeTime = Time.time + 0.72f;
            player.PlayMeleeGesture();
            Vector3 origin = player.CombatTargetPosition;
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
            ReloadProgress = 0f;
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
            CreateReloadHandMagazine(magazine);

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                ReloadProgress = t;
                float dip = PoseMath.Envelope(t, 0.16f, 0.82f);
                if (player.Avatar == null)
                {
                    model.transform.localPosition = modelPosition + Vector3.down * dip * .16f + Vector3.back * dip * .08f;
                    model.transform.localRotation = modelRotation * Quaternion.Euler(10f * dip, -8f * dip, -18f * dip);
                }

                if (magazine != null)
                {
                    float drop = t < 0.28f ? Mathf.SmoothStep(0f, 1f, (t - 0.1f) / 0.18f)
                        : t < 0.48f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.48f) / 0.2f);
                    magazine.localPosition = magazineBase + Vector3.down * drop * 0.25f;
                    magazine.gameObject.SetActive(t < 0.28f || t > 0.62f);
                }
                if (reloadHandMagazine != null) reloadHandMagazine.SetActive(t >= 0.28f && t <= 0.62f);
                if (bolt != null)
                {
                    float boltCycle = t > 0.76f && t < 0.9f
                        ? Mathf.Sin((t - 0.76f) / 0.14f * Mathf.PI)
                        : 0f;
                    bolt.localPosition = boltBase + Vector3.back * boltCycle * 0.12f;
                }
                yield return null;
            }

            model.transform.localPosition = modelPosition;
            ClearReloadHandMagazine();
            model.transform.localRotation = modelRotation;
            if (magazine != null)
            {
                magazine.localPosition = magazineBase;
                magazine.gameObject.SetActive(true);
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
            ReloadProgress = 0f;
            reloadRoutine = null;
        }

        private void StopReload()
        {
            ClearReloadHandMagazine();
            if (reloadRoutine != null)
            {
                StopCoroutine(reloadRoutine);
            }
            reloadRoutine = null;
            IsReloading = false;
            ReloadProgress = 0f;
            RestoreCurrentWeaponPose();
        }

        private void CreateReloadHandMagazine(Transform source)
        {
            ClearReloadHandMagazine();
            PlayerAvatar avatar = player != null ? player.GetComponentInChildren<PlayerAvatar>() : null;
            if (source == null || avatar == null || avatar.LeftHandAnchor == null) return;
            reloadHandMagazine = Instantiate(source.gameObject);
            reloadHandMagazine.name = "Reload Magazine In Left Hand";
            Vector3 scale = source.lossyScale;
            Transform hand = avatar.LeftHandAnchor;
            reloadHandMagazine.transform.SetParent(hand, false);
            reloadHandMagazine.transform.localPosition = Vector3.zero;
            Vector3 handScale = hand.lossyScale;
            reloadHandMagazine.transform.localScale = new Vector3(scale.x / Mathf.Max(0.001f, handScale.x),
                scale.y / Mathf.Max(0.001f, handScale.y), scale.z / Mathf.Max(0.001f, handScale.z));
            reloadHandMagazine.transform.rotation = source.rotation;
            foreach (Collider collider in reloadHandMagazine.GetComponentsInChildren<Collider>())
            { collider.enabled = false; Destroy(collider); }
            reloadHandMagazine.SetActive(false);
        }

        private void ClearReloadHandMagazine()
        {
            if (reloadHandMagazine == null) return;
            reloadHandMagazine.SetActive(false);
            Destroy(reloadHandMagazine);
            reloadHandMagazine = null;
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
                magazineParts[index].gameObject.SetActive(true);
            }
            if (boltParts[index] != null)
            {
                boltParts[index].localPosition = boltBasePositions[index];
            }
            if (shotCycleParts[index] != null) shotCycleParts[index].localPosition = shotCycleBasePositions[index];
        }

        private void UpdateWeaponAnimation()
        {
            if (GrenadeEquipped)
            {
                if (grenadeModel != null)
                {
                    float walk = GameSettings.Held(GameAction.Forward) || GameSettings.Held(GameAction.Left)
                        || GameSettings.Held(GameAction.Backward) || GameSettings.Held(GameAction.Right)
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

            // The rig supplies both hand targets and the weapon motion together.
            if (player.Avatar != null) return;
            int index = (int)currentType;
            float move = GameSettings.Held(GameAction.Forward) || GameSettings.Held(GameAction.Left)
                || GameSettings.Held(GameAction.Backward) || GameSettings.Held(GameAction.Right)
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
                if (weaponModels[i] != null) weaponModels[i].SetActive(false);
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

            ThrowableType payload=SelectedThrowable;
            if(player.IsHandThrowing) return;
            grenadeModel.SetActive(true);
            if(!player.BeginHandThrow(grenadeModel.transform,origin=>ReleaseGrenade(origin,payload))) return;
            nextFireTime=Time.time+.8f;
        }

        private void ReleaseGrenade(Vector3 origin,ThrowableType payload)
        {
            int index = (int)payload;
            throwableCounts[index]--;
            Vector3 launchVelocity = GetThrowLaunchVelocity();
            GrenadeProjectile.Throw(
                player.transform.parent,
                player,
                origin,
                launchVelocity,
                payload);
            grenadeModel.SetActive(false);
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

        public Vector3 GetThrowLaunchVelocity()
        {
            return ThrowTrajectory.CalculateVelocityFromAim(player.GetAimRay().direction, CurrentThrowSpeed);
        }

        private void UpdateThrowArc()
        {
            if (throwArcObject == null)
            {
                CreateThrowArc();
            }
            throwArcObject.SetActive(true);

            Vector3 origin = ThrowTrajectory.GetOrigin(player);
            Vector3 velocity = GetThrowLaunchVelocity();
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
                    if (FindBulletHit(point, segment / distance, distance, out hit))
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
            ClearReloadHandMagazine();
            if (throwArcMaterial != null)
            {
                Destroy(throwArcMaterial);
                throwArcMaterial = null;
            }
        }

        public static Color GetThrowableColor(ThrowableType type)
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

        public static string GetThrowableDisplayName(ThrowableType type)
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

        private static Vector3 GetPelletDirection(Vector3 forward, int pellet, int count, float spread)
        {
            if (pellet == 0 || count <= 1) return forward;
            Vector3 right = Vector3.Cross(forward, Mathf.Abs(forward.y) > 0.98f ? Vector3.forward : Vector3.up).normalized;
            Vector3 up = Vector3.Cross(right, forward).normalized;
            float angle = (pellet - 1f) * Mathf.PI * 2f / (count - 1f);
            return (forward + (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * spread).normalized;
        }

        private GameObject BuildWeaponModel(WeaponType type, WeaponSpec spec)
        {
            if (WeaponModelAsset.TryBuild(weaponParent, type, out GameObject imported,
                out Transform importedMagazine, out Transform importedBolt, out Transform importedMuzzle))
            {
                int index = (int)type;
                magazineParts[index] = importedMagazine;
                boltParts[index] = importedBolt;
                muzzlePoints[index] = importedMuzzle;
                foreach (Transform part in imported.GetComponentsInChildren<Transform>())
                {
                    if (part.name == "SupportGrip") supportGrips[index] = part;
                    if (part.name == "RearGrip") rearGrips[index] = part;
                    if (part.name == "ShotCycle") shotCycleParts[index] = part;
                }
                return imported;
            }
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

            foreach (MeshFilter part in root.GetComponentsInChildren<MeshFilter>())
            {
                if (part.name == "Receiver" || part.name == "Stock" || part.name == "Magazine" || part.name == "Optic")
                    part.sharedMesh = EnemyModelBuilder.ArmorPlate;
            }
            Material steel = RuntimeAssets.GetMaterial("weapon_machined_steel", new Color(0.33f, 0.35f, 0.35f), 0.78f, 0.38f);
            if (!secondary)
            {
                for (int vent = 0; vent < 5; vent++)
                    RuntimeAssets.Primitive("Cooling Vent", PrimitiveType.Cube, root.transform,
                        new Vector3(receiverScale.x * 0.52f, 0.025f, 0.09f + vent * 0.085f),
                        new Vector3(0.014f, 0.07f, 0.04f), steel);
                RuntimeAssets.Primitive("Top Rail", PrimitiveType.Cube, root.transform,
                    new Vector3(0f, receiverScale.y * 0.57f, 0.16f), new Vector3(0.075f, 0.025f, 0.35f), steel);
            }
            if (type == WeaponType.TacticalAntiMaterielRifle)
                RuntimeAssets.Primitive("Long Range Scope", PrimitiveType.Cylinder, root.transform,
                    new Vector3(0f, 0.23f, 0.06f), new Vector3(0.1f, 0.24f, 0.1f), body)
                    .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            if (type == WeaponType.TacticalAutocannon || type == WeaponType.TacticalGrenadeLauncher)
                RuntimeAssets.Primitive("Drum Magazine", PrimitiveType.Cylinder, magazine.transform,
                    Vector3.zero, new Vector3(2.2f, 0.9f, 2.2f), body)
                    .transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            if (type == WeaponType.TacticalRailgun || type == WeaponType.TacticalLaserCannon)
                for (int rail = -1; rail <= 1; rail += 2)
                    RuntimeAssets.Primitive("Accelerator Rail", PrimitiveType.Cube, root.transform,
                        new Vector3(rail * 0.1f, 0.03f, 0.78f), new Vector3(0.045f, 0.075f, 0.6f), steel);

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
