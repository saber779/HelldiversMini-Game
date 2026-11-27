using UnityEngine;

namespace MiniHelldivers
{
    public sealed partial class PlayerController
    {
        internal int LanId;
        internal int LanLife;
        internal bool LanReplica { get; private set; }
        internal bool LanRemote => LanId > 0 && game != null && game.Lan.LocalId != LanId;
        internal bool BlocksInput => !LanRemote && game.FieldInterfaceOpen;
        internal GameSettings.InputScope OwnerInput() => new GameSettings.InputScope(LanRemote ? game.Lan.InputFor(this) : (LanInput?)null);
        private bool hasReplicaPose, replicaLocal;
        private Vector3 replicaPosition;
        private float replicaYaw, replicaPitch, lastLook;
        private int replicaFlags;
        internal void ConfigureLanReplica(bool local)
        {
            LanReplica = true; replicaLocal = local; controller.enabled = false;
        }
        internal void CaptureLanState(ref LanSoldier state)
        {
            state.id = LanId; state.life = LanLife; state.position = transform.position;
            state.primary = (int)Loadout.Primary; state.secondary = (int)Loadout.Secondary; state.tactical = (int)Loadout.Tactical;
            state.yaw = transform.eulerAngles.y; state.pitch = pitch; state.stance = (int)Stance;
            state.velocity = controller.enabled ? controller.velocity : Vector3.zero;
            state.health = Health; state.armor = Armor; state.stamina = Stamina; state.stims = stimCharges;
            state.dive = DiveVisualPitch; state.oxygen = drowningProgress;
            state.flags = (IsRunning ? 1 : 0) | (IsDiving ? 2 : 0) | (IsAiming ? 4 : 0)
                | (IsHandThrowing ? 8 : 0) | (!controller.isGrounded ? 16 : 0);
            Weapon.CaptureLanState(ref state); Stratagem.CaptureLanState(ref state);
        }
        internal void ApplyLanState(LanSoldier state)
        {
            if (!hasReplicaPose || LanLife != state.life || (transform.position - state.position).sqrMagnitude > 400f)
            { transform.SetPositionAndRotation(state.position, Quaternion.Euler(0f,state.yaw,0f)); pitch = state.pitch; }
            hasReplicaPose = true; LanLife = state.life; replicaFlags = state.flags;
            replicaPosition = state.position; replicaYaw = state.yaw; replicaPitch = state.pitch; horizontalVelocity = state.velocity;
            if (replicaLocal && state.health < Health) game.Hud.FlashDamage();
            Health = state.health; Armor = state.armor; Stamina = state.stamina; stimCharges = state.stims;
            Stance = (PlayerStance)state.stance; DiveVisualPitch = state.dive;
            IsRunning = (state.flags & 1) != 0; IsDiving = (state.flags & 2) != 0; IsAiming = (state.flags & 4) != 0;
            if ((state.flags & 8) != 0 && !IsHandThrowing) PlayBeaconThrowGesture();
            IsHandThrowing = (state.flags & 8) != 0;
            if (!replicaLocal) pitch = state.pitch;
            Weapon.ApplyLanState(state); Stratagem.ApplyLanState(state);
            if (replicaLocal) { drowningProgress=state.oxygen; ApplyDrowningVisual(); game.Hud.SetDrowningProgress(state.oxygen > 0f,state.oxygen); }
        }
        private void UpdateReplica()
        {
            if (!hasReplicaPose || game.State != GameState.Playing) return;
            float weight = 1f - Mathf.Exp(-Time.deltaTime * 22f);
            transform.position = Vector3.Lerp(transform.position, replicaPosition, weight);
            if (replicaLocal)
            {
                if (IsAlive && !BlocksInput && Application.isFocused)
                {
                    if (Mathf.Abs(Input.GetAxisRaw("Mouse X"))+Mathf.Abs(Input.GetAxisRaw("Mouse Y")) > .001f)
                        lastLook = Time.realtimeSinceStartup;
                    HandleLook();
                }
                if (Time.realtimeSinceStartup-lastLook > .28f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation,Quaternion.Euler(0f,replicaYaw,0f),weight);
                    pitch = Mathf.Lerp(pitch,replicaPitch,weight);
                }
                UpdateCamera();
            }
            else
            {
                transform.rotation = Quaternion.Slerp(transform.rotation,Quaternion.Euler(0f,replicaYaw,0f),weight);
                // Other players only need an aim direction for hand IK; their cameras never render.
                cameraPivot.localRotation = Quaternion.Euler(pitch,0f,0f);
            }
            movementTime += Time.deltaTime * Mathf.Clamp(horizontalVelocity.magnitude * 2f,0f,12f);
        }
        internal void LanRespawn(Vector3 point)
        {
            LanLife++;
            transform.position = point; horizontalVelocity = Vector3.zero; verticalVelocity = 0f;
            Health = MaxHealth; Armor = MaxArmor; Stamina = MaxStamina; stimCharges = 3;
            IsRunning = IsDiving = IsAiming = IsHandThrowing = false;
            Stance = PlayerStance.Standing; SetCapsuleHeight(StandingHeight);
            controller.enabled = true; Weapon.ResupplyAll(); drowningProgress=0f; ApplyDrowningVisual();
            if (!LanRemote) game.Hud.ShowBanner("增援已部署，任务进度保留",2.5f);
        }
    }

    public sealed partial class WeaponSystem
    {
        internal void PlayLanShot(Transform root,Vector3 origin,Vector3 heading,WeaponType shotType)
        {
            var index = (int)shotType;
            if (index < 0 || index >= WeaponCount) return;
            var effects = ShootingEffects.Get(root);
            if (muzzlePoints[index] != null) effects.Muzzle(muzzlePoints[index],heading.normalized,shotType,boltParts[index]);
            if (Physics.Raycast(origin,heading.normalized,out RaycastHit hit,heading.magnitude,~0,QueryTriggerInteraction.Ignore))
                heading = hit.point-origin;
            effects.BeamShot(origin,origin+heading,shotType);
            CombatAudio.Play(root,"weapon_"+shotType,origin,.62f,3);
            RecordShotPresentation(shotType);
            var handling = WeaponHandling.Get(shotType);
            if (!player.LanRemote) player.AddRecoil(GameContent.GetWeapon(shotType).Recoil * RecoilScale,handling.ReturnSpeed,handling.Lateral);
        }
        internal void CaptureLanState(ref LanSoldier state)
        {
            state.weapon = (int)currentType; state.ammo = magazines[state.weapon]; state.reserve = reserves[state.weapon];
            state.grenade = (int)SelectedThrowable; state.grenades = GrenadeCount; state.reload = ReloadProgress;
            state.flags |= (GrenadeEquipped ? 32 : 0) | (IsReloading ? 64 : 0) | (TacticalUnlocked ? 128 : 0)
                | (GrenadeAimVisible ? 256 : 0);
        }
        internal void ApplyLanState(LanSoldier state)
        {
            if (state.weapon < 0 || state.weapon >= WeaponCount) return;
            TacticalUnlocked = (state.flags & 128) != 0;
            if ((WeaponType)state.weapon != currentType) SetWeapon((WeaponType)state.weapon,true);
            magazines[state.weapon] = state.ammo; reserves[state.weapon] = state.reserve;
            IsReloading = (state.flags & 64) != 0; ReloadProgress = state.reload;
            GrenadeEquipped = (state.flags & 32) != 0; GrenadeAimVisible = (state.flags & 256) != 0;
            if (state.grenade >= 0 && state.grenade < throwableCounts.Length)
            { SelectedThrowable = (ThrowableType)state.grenade; throwableCounts[state.grenade] = state.grenades; }
            UpdateHeldThrowableVisual();
            if (grenadeModel != null) grenadeModel.SetActive(GrenadeEquipped && !StratagemMode);
            if (!player.LanRemote && throwArcObject != null) { throwArcObject.SetActive(GrenadeAimVisible); if (GrenadeAimVisible) UpdateThrowArc(); }
            if (weaponModels[state.weapon] != null) weaponModels[state.weapon].SetActive(!GrenadeEquipped && !StratagemMode);
        }
    }

    public sealed partial class StratagemSystem
    {
        internal void CaptureLanState(ref LanSoldier state)
        {
            state.stratagem = (int)CurrentStratagem; state.sequenceIndex = SequenceIndex;
            state.sequence = BuildSequenceDisplay(enteredDirections.ToArray());
            state.extractionSequence = ExtractionBeaconAvailable ? ExtractionSequenceDisplay : string.Empty;
            state.cooldown = CooldownRemaining;
            state.flags |= (IsEnteringSequence ? 512 : 0) | (BeaconEquipped ? 1024 : 0);
        }
        internal void ApplyLanState(LanSoldier state)
        {
            bool hadBeacon = BeaconEquipped;
            CurrentStratagem = (StratagemType)state.stratagem; SequenceIndex = state.sequenceIndex;
            IsEnteringSequence = (state.flags & 512) != 0; BeaconEquipped = (state.flags & 1024) != 0;
            CooldownRemaining = state.cooldown; ExtractionBeaconAvailable = !string.IsNullOrEmpty(state.extractionSequence);
            if (ExtractionBeaconAvailable)
            {
                var keys = ParseLanDirections(state.extractionSequence);
                if (keys.Count == extractionSequence.Length) keys.CopyTo(extractionSequence);
            }
            if (!player.LanRemote && IsEnteringSequence)
            { enteredDirections.Clear(); enteredDirections.AddRange(ParseLanDirections(state.sequence)); RefreshMatchingStratagems(); }
            if (BeaconEquipped && !hadBeacon) CreateHeldBeacon();
            if (heldBeacon != null) heldBeacon.SetActive(BeaconEquipped);
            if (weapon.StratagemMode != (BeaconEquipped || IsEnteringSequence)) weapon.SetStratagemMode(BeaconEquipped || IsEnteringSequence);
            player.SetStratagemEquipped(BeaconEquipped);
        }
        private static System.Collections.Generic.List<KeyCode> ParseLanDirections(string text)
        {
            var result = new System.Collections.Generic.List<KeyCode>(8);
            if (text != null) foreach (char c in text)
                switch(c) { case '↑': result.Add(KeyCode.UpArrow); break; case '↓': result.Add(KeyCode.DownArrow); break;
                    case '←': result.Add(KeyCode.LeftArrow); break; case '→': result.Add(KeyCode.RightArrow); break; }
            return result;
        }
    }
}
