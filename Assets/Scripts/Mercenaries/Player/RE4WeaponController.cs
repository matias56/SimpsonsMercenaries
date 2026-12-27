using System.Collections;
using System.Collections.Generic;
using SimpsonsMercenaries.Audio;
using SimpsonsMercenaries.Combat;
using SimpsonsMercenaries.Core;
using SimpsonsMercenaries.Data;
using SimpsonsMercenaries.Enemies;
using UnityEngine;

namespace SimpsonsMercenaries.Player
{
    [System.Serializable]
    public struct GrenadeTypeStats
    {
        public float damage;
        public float blastRadius;
        public float fuseTime;
        public float knockbackForce;
        public float throwForce;
    }

    /*Controlador de armas estilo RE4 */
    public class RE4WeaponController : MonoBehaviour
    {
        [Header("Referencias")]
        public PlayerInventory inventory;
        public RE4LaserSight laserSight;
        public RE4CameraController cameraController;
        public MercenaryAnimatorBridge animatorBridge;
        public GrenadeProjectile grenadePrefab;
        public LayerMask shootHitMask = ~0;

        [Header("Prefabs de Granadas y Lanzamiento")]
        public GameObject fragGrenadePrefab;
        public GameObject incendiaryGrenadePrefab;
        public GameObject flashGrenadePrefab;
        public Vector3 grenadeHandLocalOffset = Vector3.zero;
        public Vector3 grenadeHandLocalEuler = Vector3.zero;
        public Vector3 grenadeHandLocalScale = Vector3.one;
        [Range(0f, 0.95f)] public float grenadeReleaseNormalizedTime = 0.40f;
        public float grenadeReleaseDelay = 0.85f;
        [Range(0.1f, 1f)] public float grenadeRecoverNormalizedTime = 0.78f;
        public float grenadeThrowDuration = 1.65f;
        public GrenadeTypeStats fragGrenadeStats = new GrenadeTypeStats
        {
            damage = 1150f,
            blastRadius = 8.5f,
            fuseTime = 1.85f,
            knockbackForce = 16f,
            throwForce = 16f
        };
        public GrenadeTypeStats incendiaryGrenadeStats = new GrenadeTypeStats
        {
            damage = 165f,
            blastRadius = 7.5f,
            fuseTime = 1.50f,
            knockbackForce = 10f,
            throwForce = 15.5f
        };
        public GrenadeTypeStats flashGrenadeStats = new GrenadeTypeStats
        {
            damage = 25f,
            blastRadius = 11f,
            fuseTime = 1.45f,
            knockbackForce = 0f,
            throwForce = 16f
        };

        [Header("Configuración Ataque Cuchillo")]
        [Range(0f, 0.9f)] public float knifeAudioNormalizedTime = 0.22f;
        [Range(0f, 0.95f)] public float knifeHitStartNormalizedTime = 0.28f;
        [Range(0.05f, 1f)] public float knifeHitEndNormalizedTime = 0.44f;
        [Range(0.1f, 1f)] public float knifeRecoverNormalizedTime = 0.74f;
        public float knifeHitDelay = 0.26f;
        public float knifeSwingDuration = 0.72f;

        [Header("Vínculos")]
        public Transform weaponMountPoint;
        public Vector3 fallbackMuzzleLocalPos = new Vector3(0.28f, 1.35f, 0.72f);

        private GameObject _currentWeaponVisual;
        private GameObject _heldGrenadeVisual;
        private Transform _muzzleTransform;
        private Light _muzzleLight;
        private float _nextFireTime;
        private bool _isReloading;
        private float _reloadRemaining;
        private bool _isThrowingGrenade;
        private bool _isQuickThrowActive;
        private bool _grenadeReleasedInCurrentThrow;
        private GrenadeType _activeQuickThrowType = GrenadeType.None;
        private Coroutine _grenadeThrowRoutine;
        private bool _isKnifeVisualActive;
        private bool _isSlashingKnife;
        private Coroutine _knifeSlashRoutine;
        private WeaponData _displayedWeapon;
        private Material _tracerMat;

        public bool IsReloading => _isReloading;
        public bool IsThrowingGrenade => _isThrowingGrenade;
        public bool IsSlashingKnife => _isSlashingKnife;
        public GrenadeType SelectedGrenadeType => inventory != null ? inventory.SelectedGrenadeType : GrenadeType.Hand;
        public float ReloadProgress => _isReloading && CurrentWeapon != null && CurrentWeapon.reloadDuration > 0f
            ? 1f - Mathf.Clamp01(_reloadRemaining / CurrentWeapon.reloadDuration)
            : 0f;
        public WeaponData CurrentWeapon => inventory != null && inventory.CurrentSlot != null ? inventory.CurrentSlot.weapon : null;

        private void Reset()
        {
            AutoAssignDefaultGrenadePrefabs();
        }

        private void OnValidate()
        {
            AutoAssignDefaultGrenadePrefabs();
        }

        private void Awake()
        {
            if (inventory == null) inventory = GetComponent<PlayerInventory>();
            if (laserSight == null) laserSight = GetComponent<RE4LaserSight>();
            if (animatorBridge == null) animatorBridge = GetComponent<MercenaryAnimatorBridge>();
            AutoAssignDefaultGrenadePrefabs();

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Sprites/Default");
            _tracerMat = new Material(unlit);
            if (_tracerMat.HasProperty("_BaseColor")) _tracerMat.SetColor("_BaseColor", new Color(1f, 0.9f, 0.55f, 0.9f));
            if (_tracerMat.HasProperty("_Color")) _tracerMat.SetColor("_Color", new Color(1f, 0.9f, 0.55f, 0.9f));
        }

        private void OnEnable()
        {
            if (inventory != null)
            {
                inventory.OnWeaponEquipped -= HandleWeaponEquipped;
                inventory.OnWeaponEquipped += HandleWeaponEquipped;
                inventory.OnInventoryChanged -= HandleInventoryChanged;
                inventory.OnInventoryChanged += HandleInventoryChanged;
            }
        }

        private void OnDisable()
        {
            CancelGrenadeThrow();
            CancelKnifeSlash();
            if (inventory != null)
            {
                inventory.OnWeaponEquipped -= HandleWeaponEquipped;
                inventory.OnInventoryChanged -= HandleInventoryChanged;
            }
        }

        public void BindInventory(PlayerInventory inv)
        {
            if (inventory != null)
            {
                inventory.OnWeaponEquipped -= HandleWeaponEquipped;
                inventory.OnInventoryChanged -= HandleInventoryChanged;
            }
            inventory = inv;
            if (inventory != null && isActiveAndEnabled)
            {
                inventory.OnWeaponEquipped += HandleWeaponEquipped;
                inventory.OnInventoryChanged += HandleInventoryChanged;
            }
        }

        private static readonly string[] FallbackRightHandBoneNames =
        {
            "Wrist_R",
            "RightHand",
            "mixamorig:RightHand",
            "Hand_R",
            "Bip01 R Hand"
        };

        public void BindMountPointFromProfile(CharacterProfile profile, Transform searchRoot = null)
        {
            if (profile == null) return;
            Transform rootToSearch = searchRoot != null ? searchRoot : transform;
            Transform found = FindHandBone(rootToSearch, profile.rightHandBoneName);
            if (found != null)
            {
                var mount = found.Find("WeaponMountPoint");
                if (mount == null)
                {
                    var go = new GameObject("WeaponMountPoint");
                    mount = go.transform;
                    mount.SetParent(found, false);
                }

                Vector3 parentLossy = found.lossyScale;
                Vector3 invScale = new Vector3(
                    Mathf.Abs(parentLossy.x) > 0.0001f ? 1f / parentLossy.x : 1f,
                    Mathf.Abs(parentLossy.y) > 0.0001f ? 1f / parentLossy.y : 1f,
                    Mathf.Abs(parentLossy.z) > 0.0001f ? 1f / parentLossy.z : 1f
                );

                mount.localScale = invScale;
                mount.localPosition = Vector3.Scale(profile.weaponGripLocalOffset, invScale);
                mount.localEulerAngles = profile.weaponGripLocalEuler;
                weaponMountPoint = mount;
            }
            else if (weaponMountPoint == null || !weaponMountPoint.IsChildOf(rootToSearch))
            {
                var mount = rootToSearch.Find("WeaponMountPoint");
                if (mount == null)
                {
                    var go = new GameObject("WeaponMountPoint");
                    mount = go.transform;
                    mount.SetParent(rootToSearch, false);
                }
                mount.localPosition = fallbackMuzzleLocalPos;
                mount.localRotation = Quaternion.identity;
                weaponMountPoint = mount;
            }

            if (_isKnifeVisualActive && inventory != null && inventory.knifeWeapon != null)
            {
                RebuildWeaponVisual(inventory.knifeWeapon);
            }
            else if (CurrentWeapon != null)
            {
                RebuildWeaponVisual(CurrentWeapon);
            }

            if (_isQuickThrowActive && !_grenadeReleasedInCurrentThrow && _activeQuickThrowType != GrenadeType.None)
            {
                SpawnHeldGrenadeVisual(_activeQuickThrowType);
            }
        }

        private static Transform FindHandBone(Transform root, string preferredBoneName)
        {
            if (root == null) return null;

            Transform found = FindChildRecursive(root, preferredBoneName, activeOnly: true);
            if (found != null) return found;

            Animator anim = root.GetComponentInChildren<Animator>(false);
            if (anim != null && anim.isHuman)
            {
                Transform humanHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
                if (humanHand != null && humanHand.IsChildOf(root)) return humanHand;
            }

            for (int i = 0; i < FallbackRightHandBoneNames.Length; i++)
            {
                string candidate = FallbackRightHandBoneNames[i];
                if (candidate == preferredBoneName) continue;
                found = FindChildRecursive(root, candidate, activeOnly: true);
                if (found != null) return found;
            }

            return null;
        }

        private void HandleWeaponEquipped(WeaponSlotState slot)
        {
            CancelReload();
            CancelGrenadeThrow();
            if (slot != null && slot.weapon != null)
            {
                if (!_isKnifeVisualActive && !_isSlashingKnife)
                {
                    RebuildWeaponVisual(slot.weapon);
                }
                if (laserSight != null)
                {
                    laserSight.SetColor(slot.weapon.laserColor);
                }
            }
        }

        private void HandleInventoryChanged()
        {
            RefreshCurrentWeaponVisualVisibility();
        }

        public void ShowKnifeVisual(bool showKnife)
        {
            _isKnifeVisualActive = showKnife;

            if (showKnife && inventory != null && inventory.knifeWeapon != null)
            {
                if (_displayedWeapon != inventory.knifeWeapon)
                {
                    RebuildWeaponVisual(inventory.knifeWeapon);
                }
            }
            else if (!showKnife && CurrentWeapon != null && _displayedWeapon != CurrentWeapon)
            {
                RebuildWeaponVisual(CurrentWeapon);
            }

            RefreshCurrentWeaponVisualVisibility();
        }

        public Vector3 GetGrenadeReleaseWorldPosition()
        {
            if (weaponMountPoint != null)
            {
                Vector3 handPos = weaponMountPoint.position;
                if (handPos.y - transform.position.y > 0.55f)
                {
                    return handPos + transform.forward * 0.14f;
                }
            }
            return transform.position + Vector3.up * 1.45f + transform.forward * 0.45f;
        }

        private void SetWeaponVisualVisible(bool visible)
        {
            if (_currentWeaponVisual != null && _currentWeaponVisual.activeSelf != visible)
            {
                _currentWeaponVisual.SetActive(visible);
            }
        }

        public void HideWeaponVisualForCutscene()
        {
            CancelReload();
            CancelGrenadeThrow();
            CancelKnifeSlash();
            DestroyHeldGrenadeVisual();
            SetWeaponVisualVisible(false);
        }

        private void RefreshCurrentWeaponVisualVisibility()
        {
            if (_currentWeaponVisual == null) return;

            if (_isQuickThrowActive || (_isThrowingGrenade && _grenadeReleasedInCurrentThrow))
            {
                SetWeaponVisualVisible(false);
                return;
            }

            WeaponSlotState slot = inventory != null ? inventory.CurrentSlot : null;
            bool showingEmptyGrenade = slot != null &&
                                       slot.IsGrenade &&
                                       _displayedWeapon == slot.weapon &&
                                       !slot.HasAnyAmmo;
            SetWeaponVisualVisible(!showingEmptyGrenade);
        }

        public GameObject GetGrenadePrefab(GrenadeType type)
        {
            switch (type)
            {
                case GrenadeType.Incendiary:
                    return incendiaryGrenadePrefab != null ? incendiaryGrenadePrefab : fragGrenadePrefab;
                case GrenadeType.Flash:
                    return flashGrenadePrefab != null ? flashGrenadePrefab : fragGrenadePrefab;
                default:
                    return fragGrenadePrefab;
            }
        }

        public GrenadeTypeStats GetGrenadeStats(GrenadeType type)
        {
            switch (type)
            {
                case GrenadeType.Incendiary: return incendiaryGrenadeStats;
                case GrenadeType.Flash: return flashGrenadeStats;
                default: return fragGrenadeStats;
            }
        }

        public GrenadeType ChangeGrenadeType()
        {
            return inventory != null ? inventory.CycleGrenadeType() : GrenadeType.Hand;
        }

        public bool TryThrowSelectedGrenade(Vector3 aimDirection)
        {
            if (_isThrowingGrenade || Time.time < _nextFireTime || inventory == null) return false;

            GrenadeType grenadeType = inventory.SelectedGrenadeType;
            if (!inventory.HasGrenade(grenadeType))
            {
                ProceduralAudioManager.Instance?.PlayEmptyClick();
                return false;
            }

            CancelReload();
            _grenadeThrowRoutine = StartCoroutine(QuickThrowGrenadeRoutine(grenadeType, aimDirection));
            return true;
        }

        private void SpawnHeldGrenadeVisual(GrenadeType type)
        {
            DestroyHeldGrenadeVisual();
            if (weaponMountPoint == null) return;

            GameObject prefab = GetGrenadePrefab(type);
            if (prefab != null)
            {
                _heldGrenadeVisual = Instantiate(prefab, weaponMountPoint);
                _heldGrenadeVisual.name = $"HeldGrenade_{type}";
                _heldGrenadeVisual.transform.localPosition = grenadeHandLocalOffset;
                _heldGrenadeVisual.transform.localEulerAngles = grenadeHandLocalEuler;
                Vector3 scaleMult = grenadeHandLocalScale.sqrMagnitude > 0.00001f ? grenadeHandLocalScale : Vector3.one;
                _heldGrenadeVisual.transform.localScale = Vector3.Scale(prefab.transform.localScale, scaleMult);

                foreach (var rb in _heldGrenadeVisual.GetComponentsInChildren<Rigidbody>(true))
                {
                    Destroy(rb);
                }
                foreach (var col in _heldGrenadeVisual.GetComponentsInChildren<Collider>(true))
                {
                    Destroy(col);
                }
                foreach (var proj in _heldGrenadeVisual.GetComponentsInChildren<GrenadeProjectile>(true))
                {
                    Destroy(proj);
                }
            }
            else
            {
                var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name = $"HeldGrenade_{type}";
                sphere.transform.SetParent(weaponMountPoint, false);
                sphere.transform.localPosition = grenadeHandLocalOffset;
                sphere.transform.localScale = Vector3.one * 0.13f;
                var col = sphere.GetComponent<Collider>();
                if (col != null) Destroy(col);
                _heldGrenadeVisual = sphere;
            }
        }

        private void DestroyHeldGrenadeVisual()
        {
            if (_heldGrenadeVisual != null)
            {
                Destroy(_heldGrenadeVisual);
                _heldGrenadeVisual = null;
            }
        }

        private void AutoAssignDefaultGrenadePrefabs()
        {
#if UNITY_EDITOR
            if (fragGrenadePrefab == null)
            {
                fragGrenadePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Grenades/Frag Grenade.prefab");
            }
            if (incendiaryGrenadePrefab == null)
            {
                incendiaryGrenadePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Grenades/Incendiary Grenade.prefab");
            }
            if (flashGrenadePrefab == null)
            {
                flashGrenadePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Grenades/Flash Grenade.prefab");
            }
#endif
        }

        public Vector3 GetMuzzleWorldPosition()
        {
            if (_muzzleTransform != null)
            {
                // Keep aim origin comfortably around shoulder/hand height so animations don't fire into the ground
                Vector3 p = _muzzleTransform.position;
                if (Mathf.Abs(p.y - transform.position.y) < 0.35f)
                {
                    return transform.TransformPoint(fallbackMuzzleLocalPos);
                }
                return p;
            }
            return transform.TransformPoint(fallbackMuzzleLocalPos);
        }

        private void Update()
        {
            if (_isReloading)
            {
                _reloadRemaining -= Time.deltaTime;
                if (_reloadRemaining <= 0f)
                {
                    _isReloading = false;
                    inventory.CompleteReloadCurrent();
                }
            }
        }

        public bool StartReload()
        {
            if (_isReloading || _isThrowingGrenade || _isSlashingKnife || _isKnifeVisualActive || inventory == null || !inventory.CanReloadCurrent()) return false;
            var w = CurrentWeapon;
            if (w == null) return false;

            _isReloading = true;
            _reloadRemaining = w.reloadDuration;
            ProceduralAudioManager.Instance?.PlayReload();
            return true;
        }

        public void CancelReload()
        {
            _isReloading = false;
            _reloadRemaining = 0f;
        }

        public void CancelKnifeSlash()
        {
            if (_knifeSlashRoutine != null)
            {
                StopCoroutine(_knifeSlashRoutine);
                _knifeSlashRoutine = null;
            }

            _isSlashingKnife = false;
            animatorBridge?.ResetStabTrigger();
        }

        public void CancelGrenadeThrow()
        {
            if (_grenadeThrowRoutine != null)
            {
                StopCoroutine(_grenadeThrowRoutine);
                _grenadeThrowRoutine = null;
            }

            _isThrowingGrenade = false;
            _isQuickThrowActive = false;
            _grenadeReleasedInCurrentThrow = false;
            _activeQuickThrowType = GrenadeType.None;
            DestroyHeldGrenadeVisual();
            animatorBridge?.ResetThrowTrigger();
            RefreshCurrentWeaponVisualVisibility();
        }

        public bool TryFireGunOrGrenade(Vector3 aimOrigin, Vector3 aimDirection)
        {
            if (_isReloading || _isThrowingGrenade || Time.time < _nextFireTime) return false;
            var slot = inventory != null ? inventory.CurrentSlot : null;
            if (slot == null || slot.weapon == null) return false;

            var w = slot.weapon;

            if (w.category == WeaponCategory.Grenade)
            {
                if (!slot.HasAnyAmmo)
                {
                    ProceduralAudioManager.Instance?.PlayEmptyClick();
                    return false;
                }

                _grenadeThrowRoutine = StartCoroutine(ThrowGrenadeRoutine(slot, w, aimDirection));
                return true;
            }

            if (!inventory.ConsumeRoundFromCurrent())
            {
                ProceduralAudioManager.Instance?.PlayEmptyClick();
                if (inventory.CanReloadCurrent())
                {
                    StartReload();
                }
                return false;
            }

            _nextFireTime = Time.time + w.fireInterval;
            animatorBridge?.TriggerFire();
            cameraController?.AddRecoilKick(w.cameraRecoilKick);
            ProceduralAudioManager.Instance?.PlayGunshot(w.category);
            StartCoroutine(FlashMuzzleRoutine(w.muzzleFlashColor));

            MercenariesGameManager.Instance?.RegisterShotFired();

            bool registeredHit = false;
            int pellets = Mathf.Max(1, w.pelletsPerShot);
            bool isShotgun = w.category == WeaponCategory.Shotgun;
            bool aggregatePelletHits = pellets > 1 || isShotgun;
            HashSet<IDamageable> damagedThisShot = new HashSet<IDamageable>();
            Dictionary<IDamageable, AccumulatedPelletHit> accumulatedHits = aggregatePelletHits
                ? new Dictionary<IDamageable, AccumulatedPelletHit>()
                : null;
            List<IDamageable> accumulatedOrder = aggregatePelletHits
                ? new List<IDamageable>()
                : null;
            HashSet<IDamageable> hitThisPellet = new HashSet<IDamageable>();

            Vector3 aimForward = aimDirection.sqrMagnitude > 0.0001f ? aimDirection.normalized : transform.forward;
            Vector3 ballisticOrigin = GetSafeBallisticOrigin(aimOrigin, aimForward, out float originPullback);
            float rayRange = w.range + originPullback;
            float shotgunRingPhase = Random.Range(0f, Mathf.PI * 2f);

            for (int p = 0; p < pellets; p++)
            {
                hitThisPellet.Clear();
                Vector3 dir = ComputePelletDirection(aimForward, w.spreadAngle, p, pellets, isShotgun, shotgunRingPhase);
                RaycastHit[] hits = Physics.RaycastAll(ballisticOrigin, dir, rayRange, shootHitMask, QueryTriggerInteraction.Collide);
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                int penetrationsLeft = Mathf.Max(1, w.maxPenetrations);
                int penetrationDepth = 0;
                Vector3 tracerEnd = aimOrigin + dir * Mathf.Min(w.range, 45f);

                for (int i = 0; i < hits.Length; i++)
                {
                    RaycastHit hit = hits[i];
                    if (hit.transform.IsChildOf(transform)) continue;

                    if (hit.collider.isTrigger && hit.collider.GetComponent<EnemyHitbox>() == null && hit.collider.GetComponent<IDamageable>() == null)
                    {
                        continue;
                    }

                    tracerEnd = hit.point;

                    var hitbox = hit.collider.GetComponent<EnemyHitbox>();
                    if (hitbox != null && hitbox.enemy != null && !hitbox.enemy.IsDead)
                    {
                        if (!hitThisPellet.Add(hitbox.enemy)) continue;

                        float mult = hitbox.zoneType == HitZoneType.Head
                            ? w.headshotMultiplier
                            : (hitbox.zoneType == HitZoneType.Legs ? w.legMultiplier : 1f);
                        float distFromMuzzle = Mathf.Max(0f, hit.distance - originPullback);
                        float rangeMult = ComputeShotgunRangeMultiplier(w, distFromMuzzle);
                        float penMult = isShotgun ? Mathf.Pow(0.8f, penetrationDepth) : 1f;
                        float pelletDmg = w.damage * mult * rangeMult * penMult;

                        if (aggregatePelletHits)
                        {
                            AccumulatePelletHit(accumulatedHits, accumulatedOrder, hitbox.enemy, pelletDmg, hitbox.zoneType, hit.point, dir, isEnemyHitbox: true);
                        }
                        else
                        {
                            var dmgInfo = new DamageInfo
                            {
                                amount = pelletDmg,
                                hitZone = hitbox.zoneType,
                                hitPoint = hit.point,
                                hitDirection = dir,
                                knockbackForce = w.knockbackForce,
                                headStunChance = w.headStunChance,
                                legStunChance = w.legStunChance,
                                knocksDown = w.KnocksEnemiesDown,
                                floorStunDuration = w.floorStunDuration,
                                weaponCategory = w.category,
                                instigator = gameObject
                            };

                            hitbox.enemy.TakeDamage(dmgInfo);
                            if (hitbox.zoneType == HitZoneType.Head)
                                ProceduralAudioManager.Instance?.PlayHeadshot();
                            else
                                ProceduralAudioManager.Instance?.PlayEnemyHit();
                        }

                        SpawnImpactSpark(hit.point, hit.normal, hitbox.zoneType == HitZoneType.Head ? new Color(1f, 0.25f, 0.1f) : new Color(1f, 0.8f, 0.2f));
                        if (!registeredHit)
                        {
                            registeredHit = true;
                            MercenariesGameManager.Instance?.RegisterShotHit();
                        }

                        penetrationDepth++;
                        penetrationsLeft--;
                        if (penetrationsLeft <= 0) break;
                        continue;
                    }

                    var damageable = hit.collider.GetComponentInParent<IDamageable>();
                    if (damageable != null && !damageable.IsDead)
                    {

                        if (damageable is MercenaryEnemy enemyWithHitboxes && enemyWithHitboxes.HasDedicatedHitboxes)
                        {
                            continue;
                        }

                        if (!hitThisPellet.Add(damageable)) continue;

                        float distFromMuzzle = Mathf.Max(0f, hit.distance - originPullback);
                        float rangeMult = ComputeShotgunRangeMultiplier(w, distFromMuzzle);
                        float penMult = isShotgun ? Mathf.Pow(0.8f, penetrationDepth) : 1f;
                        float pelletDmg = w.damage * rangeMult * penMult;

                        if (aggregatePelletHits)
                        {
                            AccumulatePelletHit(accumulatedHits, accumulatedOrder, damageable, pelletDmg, HitZoneType.Torso, hit.point, dir, isEnemyHitbox: damageable is MercenaryEnemy);
                            SpawnImpactSpark(hit.point, hit.normal, new Color(1f, 0.6f, 0.15f));
                            if (!registeredHit)
                            {
                                registeredHit = true;
                                MercenariesGameManager.Instance?.RegisterShotHit();
                            }
                        }
                        else if (!damagedThisShot.Contains(damageable))
                        {
                            damagedThisShot.Add(damageable);
                            damageable.TakeDamage(new DamageInfo
                            {
                                amount = pelletDmg,
                                hitZone = HitZoneType.Torso,
                                hitPoint = hit.point,
                                hitDirection = dir,
                                knockbackForce = w.knockbackForce,
                                headStunChance = w.headStunChance,
                                legStunChance = w.legStunChance,
                                knocksDown = w.KnocksEnemiesDown,
                                floorStunDuration = w.floorStunDuration,
                                weaponCategory = w.category,
                                instigator = gameObject
                            });
                            SpawnImpactSpark(hit.point, hit.normal, new Color(1f, 0.6f, 0.15f));
                            if (!registeredHit)
                            {
                                registeredHit = true;
                                MercenariesGameManager.Instance?.RegisterShotHit();
                            }
                        }

                        penetrationDepth++;
                        penetrationsLeft--;
                        if (penetrationsLeft <= 0) break;
                        continue;
                    }

                    if (!hit.collider.isTrigger)
                    {
                        SpawnImpactSpark(hit.point, hit.normal, new Color(0.95f, 0.9f, 0.7f));
                        break;
                    }
                }

                Vector3 tracerStart = Vector3.Dot(tracerEnd - aimOrigin, aimForward) > 0.05f ? aimOrigin : ballisticOrigin;
                StartCoroutine(SpawnTracerRoutine(tracerStart, tracerEnd));
            }

            if (isShotgun && aggregatePelletHits)
            {
                ApplyShotgunCloseBlast(w, ballisticOrigin, aimForward, accumulatedHits, accumulatedOrder, ref registeredHit);
            }

            if (aggregatePelletHits && accumulatedOrder.Count > 0)
            {
                bool playedHeadshotSfx = false;
                bool playedEnemyHitSfx = false;

                for (int i = 0; i < accumulatedOrder.Count; i++)
                {
                    IDamageable target = accumulatedOrder[i];
                    if (target == null || target.IsDead) continue;

                    AccumulatedPelletHit acc = accumulatedHits[target];
                    Vector3 avgPoint = acc.hitCount > 0 ? acc.hitPointSum / acc.hitCount : aimOrigin;
                    Vector3 avgDir = acc.hitDirSum.sqrMagnitude > 0.0001f ? acc.hitDirSum.normalized : aimForward;

                    target.TakeDamage(new DamageInfo
                    {
                        amount = acc.totalDamage,
                        hitZone = acc.bestZone,
                        hitPoint = avgPoint,
                        hitDirection = avgDir,
                        knockbackForce = w.knockbackForce,
                        headStunChance = w.headStunChance,
                        legStunChance = w.legStunChance,
                        knocksDown = w.KnocksEnemiesDown,
                        floorStunDuration = w.floorStunDuration,
                        weaponCategory = w.category,
                        instigator = gameObject
                    });

                    if (acc.isEnemyHitbox)
                    {
                        if (acc.bestZone == HitZoneType.Head)
                        {
                            if (!playedHeadshotSfx)
                            {
                                playedHeadshotSfx = true;
                                ProceduralAudioManager.Instance?.PlayHeadshot();
                            }
                        }
                        else if (!playedEnemyHitSfx)
                        {
                            playedEnemyHitSfx = true;
                            ProceduralAudioManager.Instance?.PlayEnemyHit();
                        }
                    }
                }
            }

            return true;
        }

        private struct AccumulatedPelletHit
        {
            public float totalDamage;
            public HitZoneType bestZone;
            public Vector3 hitPointSum;
            public Vector3 hitDirSum;
            public int hitCount;
            public bool isEnemyHitbox;
        }

        private static void AccumulatePelletHit(
            Dictionary<IDamageable, AccumulatedPelletHit> map,
            List<IDamageable> order,
            IDamageable target,
            float damage,
            HitZoneType zone,
            Vector3 hitPoint,
            Vector3 hitDir,
            bool isEnemyHitbox)
        {
            if (!map.TryGetValue(target, out AccumulatedPelletHit acc))
            {
                order.Add(target);
                acc = new AccumulatedPelletHit
                {
                    bestZone = zone,
                    isEnemyHitbox = isEnemyHitbox
                };
            }

            acc.totalDamage += damage;
            acc.hitPointSum += hitPoint;
            acc.hitDirSum += hitDir;
            acc.hitCount++;
            acc.isEnemyHitbox |= isEnemyHitbox;

            if (GetHitZonePriority(zone) > GetHitZonePriority(acc.bestZone))
            {
                acc.bestZone = zone;
            }

            map[target] = acc;
        }

        private static int GetHitZonePriority(HitZoneType zone)
        {
            switch (zone)
            {
                case HitZoneType.Head: return 3;
                case HitZoneType.Legs: return 2;
                default: return 1;
            }
        }

        public bool TryKnifeSlash(float aimPitch = 0f)
        {
            if (_isThrowingGrenade || _isSlashingKnife || Time.time < _nextFireTime) return false;

            CancelReload();
            ShowKnifeVisual(true);
            _knifeSlashRoutine = StartCoroutine(KnifeSlashRoutine(aimPitch));
            return true;
        }

        private IEnumerator KnifeSlashRoutine(float aimPitch)
        {
            _isSlashingKnife = true;

            var knife = inventory != null ? inventory.knifeWeapon : null;
            float interval = knife != null ? knife.fireInterval : 0.55f;
            float reach = knife != null ? knife.meleeReach : 2.45f;
            float arc = knife != null ? knife.meleeArcAngle : 100f;
            float dmg = knife != null ? knife.damage : 95f;

            animatorBridge?.TriggerStab();

            bool hasStabAnim = animatorBridge != null && animatorBridge.HasStabTrigger;
            bool enteredStabState = false;
            bool audioPlayed = false;
            bool hitApplied = false;
            float elapsed = 0f;

            float audioNorm = Mathf.Clamp(knifeAudioNormalizedTime, 0f, 0.85f);
            float hitStartNorm = Mathf.Clamp(knifeHitStartNormalizedTime, 0.05f, 0.9f);
            float hitEndNorm = Mathf.Clamp(knifeHitEndNormalizedTime, hitStartNorm + 0.04f, 0.95f);
            float recoverNorm = Mathf.Clamp(knifeRecoverNormalizedTime, hitEndNorm + 0.05f, 0.98f);

            float fallbackHit = Mathf.Max(0.05f, knifeHitDelay);
            float fallbackDuration = Mathf.Max(knifeSwingDuration, interval, fallbackHit + 0.2f);
            float safetyMax = Mathf.Max(fallbackDuration * 2.5f, 2.2f);

            var hitTargets = new HashSet<IDamageable>();
            var smashedInteractables = new HashSet<IInteractable>();

            while (true)
            {
                yield return null;
                elapsed += Time.deltaTime;

                float normTime = 0f;
                bool inStabState = hasStabAnim && animatorBridge.TryGetStabNormalizedTime(out normTime);

                if (inStabState && !enteredStabState && (normTime < 0.25f || elapsed >= 0.14f))
                {
                    enteredStabState = true;
                }

                if (enteredStabState)
                {
                    if (!inStabState)
                    {
                        if (!audioPlayed)
                        {
                            audioPlayed = true;
                            ProceduralAudioManager.Instance?.PlayKnifeSlash();
                        }
                        if (!hitApplied)
                        {
                            hitApplied = true;
                            ApplyKnifeSlashHits(aimPitch, reach, arc, dmg, hitTargets, smashedInteractables);
                        }
                        break;
                    }

                    if (!audioPlayed && normTime >= audioNorm)
                    {
                        audioPlayed = true;
                        ProceduralAudioManager.Instance?.PlayKnifeSlash();
                    }

                    if (normTime >= hitStartNorm && normTime <= hitEndNorm)
                    {
                        hitApplied = true;
                        ApplyKnifeSlashHits(aimPitch, reach, arc, dmg, hitTargets, smashedInteractables);
                    }

                    if (normTime >= recoverNorm)
                    {
                        if (!hitApplied)
                        {
                            hitApplied = true;
                            ApplyKnifeSlashHits(aimPitch, reach, arc, dmg, hitTargets, smashedInteractables);
                        }
                        break;
                    }
                }
                else
                {
                    if (!audioPlayed && elapsed >= fallbackHit * 0.7f)
                    {
                        audioPlayed = true;
                        ProceduralAudioManager.Instance?.PlayKnifeSlash();
                    }

                    if (!hitApplied && elapsed >= fallbackHit)
                    {
                        hitApplied = true;
                        ApplyKnifeSlashHits(aimPitch, reach, arc, dmg, hitTargets, smashedInteractables);
                    }

                    if (elapsed >= fallbackDuration)
                    {
                        break;
                    }
                }

                if (elapsed >= safetyMax)
                {
                    break;
                }
            }

            _isSlashingKnife = false;
            _knifeSlashRoutine = null;
            _nextFireTime = Time.time + 0.06f;
        }

        private void ApplyKnifeSlashHits(
            float aimPitch,
            float reach,
            float arc,
            float dmg,
            HashSet<IDamageable> hitTargets,
            HashSet<IInteractable> smashedInteractables)
        {
            Vector3 origin = transform.position + Vector3.up * 1.1f;
            Collider[] cols = Physics.OverlapSphere(origin, reach, shootHitMask, QueryTriggerInteraction.Collide);
            HitZoneType slashZone = aimPitch > 12f ? HitZoneType.Legs : HitZoneType.Head;

            foreach (var col in cols)
            {
                if (col == null || col.transform.IsChildOf(transform)) continue;

                Vector3 closest = GetSafeClosestPoint(col, origin);
                Vector3 toTarget = closest - origin;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude < 0.0004f)
                {
                    toTarget = col.bounds.center - origin;
                    toTarget.y = 0f;
                }
                if (toTarget.sqrMagnitude > 0.0004f)
                {
                    float angle = Vector3.Angle(transform.forward, toTarget.normalized);
                    if (angle > arc * 0.55f) continue;
                }

                var interactable = col.GetComponentInParent<IInteractable>();
                if (interactable != null && !smashedInteractables.Contains(interactable) && interactable.CanInteract(gameObject))
                {
                    if (col.GetComponentInParent<MercenaryEnemy>() == null)
                    {
                        smashedInteractables.Add(interactable);
                        interactable.Interact(gameObject);
                        continue;
                    }
                }

                var dmgTarget = col.GetComponentInParent<IDamageable>();
                if (dmgTarget != null && !dmgTarget.IsDead && !hitTargets.Contains(dmgTarget))
                {
                    hitTargets.Add(dmgTarget);
                    dmgTarget.TakeDamage(new DamageInfo
                    {
                        amount = dmg,
                        hitZone = slashZone,
                        hitPoint = closest,
                        hitDirection = transform.forward,
                        knockbackForce = 3.0f,
                        headStunChance = 0.65f,
                        legStunChance = 0.55f,
                        isKnife = true,
                        instigator = gameObject
                    });
                    ProceduralAudioManager.Instance?.PlayEnemyHit();
                    SpawnImpactSpark(closest, -transform.forward, new Color(1f, 0.9f, 0.4f));
                }
            }
        }

        private static Vector3 GetSafeClosestPoint(Collider col, Vector3 point)
        {
            if (col is BoxCollider || col is SphereCollider || col is CapsuleCollider || (col is MeshCollider mc && mc.convex))
            {
                return col.ClosestPoint(point);
            }
            return col.bounds.ClosestPoint(point);
        }

        private IEnumerator QuickThrowGrenadeRoutine(GrenadeType grenadeType, Vector3 aimDirection)
        {
            _isThrowingGrenade = true;
            _isQuickThrowActive = true;
            _grenadeReleasedInCurrentThrow = false;
            _activeQuickThrowType = grenadeType;

            SetWeaponVisualVisible(false);
            SpawnHeldGrenadeVisual(grenadeType);
            animatorBridge?.TriggerThrow();

            bool hasThrowAnim = animatorBridge != null && animatorBridge.HasThrowTrigger;
            bool enteredThrowState = false;
            float elapsed = 0f;

            float releaseNorm = Mathf.Clamp(grenadeReleaseNormalizedTime, 0.05f, 0.9f);
            float fallbackRelease = hasThrowAnim ? Mathf.Max(0.05f, grenadeReleaseDelay) : 0.18f;
            float releaseSafetyMax = Mathf.Max(fallbackRelease * 2.5f, 2.0f);

            while (true)
            {
                yield return null;
                elapsed += Time.deltaTime;

                if (hasThrowAnim && animatorBridge.TryGetThrowNormalizedTime(out float normTime))
                {
                    enteredThrowState = true;
                    if (normTime >= releaseNorm)
                    {
                        break;
                    }
                }
                else if (enteredThrowState)
                {
                    break;
                }
                else if (elapsed >= fallbackRelease)
                {
                    break;
                }

                if (elapsed >= releaseSafetyMax)
                {
                    break;
                }
            }

            if (inventory != null && inventory.ConsumeGrenade(grenadeType))
            {
                _grenadeReleasedInCurrentThrow = true;
                DestroyHeldGrenadeVisual();

                GrenadeTypeStats stats = GetGrenadeStats(grenadeType);
                GameObject visualPrefab = GetGrenadePrefab(grenadeType);
                if (visualPrefab == null && grenadePrefab != null)
                {
                    visualPrefab = grenadePrefab.gameObject;
                }

                Vector3 throwOrigin = GetGrenadeReleaseWorldPosition();
                Vector3 baseDir = aimDirection.sqrMagnitude > 0.0001f ? aimDirection.normalized : transform.forward;
                Vector3 throwDir = (baseDir + Vector3.up * 0.32f).normalized;
                float throwForce = stats.throwForce > 0.1f ? stats.throwForce : 16f;

                GrenadeProjectile.SpawnAndThrow(
                    visualPrefab,
                    grenadeType,
                    stats.damage,
                    stats.blastRadius,
                    stats.fuseTime,
                    stats.knockbackForce,
                    throwOrigin,
                    throwDir * throwForce,
                    gameObject);

                ProceduralAudioManager.Instance?.PlayGrenadeThrow();
            }
            else
            {
                DestroyHeldGrenadeVisual();
            }

            float recoverNorm = Mathf.Clamp(grenadeRecoverNormalizedTime, releaseNorm + 0.05f, 0.98f);
            float fallbackDuration = hasThrowAnim
                ? Mathf.Max(grenadeThrowDuration, fallbackRelease + 0.25f)
                : Mathf.Max(0.42f, fallbackRelease + 0.22f);
            float totalSafetyMax = Mathf.Max(fallbackDuration + 1.5f, 3.2f);

            while (true)
            {
                yield return null;
                elapsed += Time.deltaTime;

                if (hasThrowAnim && animatorBridge.TryGetThrowNormalizedTime(out float normTime))
                {
                    enteredThrowState = true;
                    if (normTime >= recoverNorm)
                    {
                        break;
                    }
                }
                else if (enteredThrowState)
                {
                    break;
                }
                else if (elapsed >= fallbackDuration)
                {
                    break;
                }

                if (elapsed >= totalSafetyMax)
                {
                    break;
                }
            }

            _isThrowingGrenade = false;
            _isQuickThrowActive = false;
            _grenadeReleasedInCurrentThrow = false;
            _activeQuickThrowType = GrenadeType.None;
            _grenadeThrowRoutine = null;
            DestroyHeldGrenadeVisual();
            _nextFireTime = Time.time + 0.25f;
            RefreshCurrentWeaponVisualVisibility();
        }

        private IEnumerator ThrowGrenadeRoutine(WeaponSlotState slot, WeaponData w, Vector3 aimDirection)
        {
            _isThrowingGrenade = true;
            _isQuickThrowActive = false;
            _grenadeReleasedInCurrentThrow = false;
            CancelReload();
            animatorBridge?.TriggerThrow();

            bool hasThrowAnim = animatorBridge != null && animatorBridge.HasThrowTrigger;
            bool enteredThrowState = false;
            float elapsed = 0f;

            float releaseNorm = Mathf.Clamp(w.grenadeReleaseNormalizedTime, 0.05f, 0.9f);
            float fallbackRelease = Mathf.Max(0.05f, w.grenadeReleaseDelay);
            float releaseSafetyMax = Mathf.Max(fallbackRelease * 2.5f, 2.0f);

            while (true)
            {
                yield return null;
                elapsed += Time.deltaTime;

                if (hasThrowAnim && animatorBridge.TryGetThrowNormalizedTime(out float normTime))
                {
                    enteredThrowState = true;
                    if (normTime >= releaseNorm)
                    {
                        break;
                    }
                }
                else if (enteredThrowState)
                {
                    break;
                }
                else if (elapsed >= fallbackRelease)
                {
                    break;
                }

                if (elapsed >= releaseSafetyMax)
                {
                    break;
                }
            }

            if (inventory != null && inventory.CurrentSlot == slot && inventory.ConsumeRoundFromCurrent())
            {
                _grenadeReleasedInCurrentThrow = true;
                SetWeaponVisualVisible(false);

                Vector3 throwOrigin = GetGrenadeReleaseWorldPosition();
                Vector3 baseDir = aimDirection.sqrMagnitude > 0.0001f ? aimDirection.normalized : transform.forward;
                Vector3 throwDir = (baseDir + Vector3.up * 0.32f).normalized;
                GameObject visualPrefab = w.customModelPrefab != null
                    ? w.customModelPrefab
                    : (GetGrenadePrefab(w.grenadeType) ?? (grenadePrefab != null ? grenadePrefab.gameObject : null));
                GrenadeProjectile.SpawnAndThrow(
                    visualPrefab,
                    w.grenadeType,
                    w.damage,
                    w.grenadeBlastRadius,
                    w.grenadeFuseTime,
                    w.knockbackForce,
                    throwOrigin,
                    throwDir * w.grenadeThrowForce,
                    gameObject);
                ProceduralAudioManager.Instance?.PlayGrenadeThrow();
            }

            float recoverNorm = Mathf.Clamp(w.grenadeRecoverNormalizedTime, releaseNorm + 0.05f, 0.98f);
            float fallbackDuration = Mathf.Max(w.grenadeThrowDuration, fallbackRelease + 0.25f);
            float totalSafetyMax = Mathf.Max(fallbackDuration + 1.5f, 3.2f);

            while (true)
            {
                yield return null;
                elapsed += Time.deltaTime;

                if (hasThrowAnim && animatorBridge.TryGetThrowNormalizedTime(out float normTime))
                {
                    enteredThrowState = true;
                    if (normTime >= recoverNorm)
                    {
                        break;
                    }
                }
                else if (enteredThrowState)
                {
                    break;
                }
                else if (elapsed >= fallbackDuration)
                {
                    break;
                }

                if (elapsed >= totalSafetyMax)
                {
                    break;
                }
            }

            _isThrowingGrenade = false;
            _grenadeReleasedInCurrentThrow = false;
            _grenadeThrowRoutine = null;
            _nextFireTime = Time.time + Mathf.Max(0.2f, Mathf.Min(w.fireInterval, 0.3f));
            RefreshCurrentWeaponVisualVisibility();
        }

        private Vector3 GetSafeBallisticOrigin(Vector3 muzzleOrigin, Vector3 aimForward, out float pullbackDistance)
        {
            pullbackDistance = 0f;

            float chestHeight = Mathf.Clamp(muzzleOrigin.y - transform.position.y, 0.9f, 1.55f);
            Vector3 shoulderAnchor = transform.position + Vector3.up * chestHeight;
            float forwardOffset = Vector3.Dot(muzzleOrigin - shoulderAnchor, aimForward);
            if (forwardOffset <= 0.12f)
            {
                return muzzleOrigin;
            }

            float desiredPullback = Mathf.Min(forwardOffset, 0.95f);
            Vector3 candidate = muzzleOrigin - aimForward * desiredPullback;

            RaycastHit[] hits = Physics.RaycastAll(candidate, aimForward, desiredPullback, shootHitMask, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null || hit.transform.IsChildOf(transform)) continue;
                if (hit.collider.GetComponentInParent<MercenaryEnemy>() != null) continue;
                if (hit.collider.GetComponentInParent<IDamageable>() != null) continue;
                return muzzleOrigin;
            }

            pullbackDistance = desiredPullback;
            return candidate;
        }

        private static void BuildAimBasis(Vector3 forward, out Vector3 right, out Vector3 up)
        {
            Vector3 refUp = Mathf.Abs(Vector3.Dot(forward, Vector3.up)) > 0.98f ? Vector3.right : Vector3.up;
            right = Vector3.Cross(refUp, forward).normalized;
            up = Vector3.Cross(forward, right).normalized;
        }

        private static Vector3 ComputePelletDirection(
            Vector3 forward,
            float spreadAngleDeg,
            int pelletIndex,
            int totalPellets,
            bool isShotgun,
            float ringPhase)
        {
            if (spreadAngleDeg <= 0.01f) return forward;

            BuildAimBasis(forward, out Vector3 right, out Vector3 up);

            if (!isShotgun || totalPellets <= 1)
            {
                float yaw = Random.Range(-spreadAngleDeg, spreadAngleDeg);
                float pitch = Random.Range(-spreadAngleDeg, spreadAngleDeg);
                return (Quaternion.AngleAxis(yaw, up) * Quaternion.AngleAxis(pitch, right) * forward).normalized;
            }

            float horizScale = 1.35f;
            float vertScale = 0.78f;

            if (pelletIndex == 0)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float radius = Random.Range(0f, 0.14f);
                float yaw = Mathf.Cos(angle) * radius * spreadAngleDeg * horizScale;
                float pitch = Mathf.Sin(angle) * radius * spreadAngleDeg * vertScale;
                return (Quaternion.AngleAxis(yaw, up) * Quaternion.AngleAxis(pitch, right) * forward).normalized;
            }

            int innerCount = Mathf.Max(1, (totalPellets - 1) / 3);
            int outerCount = Mathf.Max(1, totalPellets - 1 - innerCount);

            float theta;
            float radiusFrac;
            if (pelletIndex <= innerCount)
            {
                int idx = pelletIndex - 1;
                float step = (Mathf.PI * 2f) / innerCount;
                theta = ringPhase + idx * step + Random.Range(-step * 0.22f, step * 0.22f);
                radiusFrac = Random.Range(0.35f, 0.55f);
            }
            else
            {
                int idx = pelletIndex - 1 - innerCount;
                float step = (Mathf.PI * 2f) / outerCount;
                theta = ringPhase + (step * 0.5f) + idx * step + Random.Range(-step * 0.20f, step * 0.20f);
                radiusFrac = Random.Range(0.75f, 1.05f);
            }

            float pelletYaw = Mathf.Cos(theta) * radiusFrac * spreadAngleDeg * horizScale;
            float pelletPitch = Mathf.Sin(theta) * radiusFrac * spreadAngleDeg * vertScale;
            return (Quaternion.AngleAxis(pelletYaw, up) * Quaternion.AngleAxis(pelletPitch, right) * forward).normalized;
        }

        private static float ComputeShotgunRangeMultiplier(WeaponData w, float distanceFromMuzzle)
        {
            if (w == null || w.category != WeaponCategory.Shotgun) return 1f;
            float fullRange = Mathf.Max(1f, w.shotgunFullDamageRange);
            if (distanceFromMuzzle <= fullRange) return 1f;

            float maxRange = Mathf.Max(fullRange + 1f, w.range);
            float t = Mathf.Clamp01((distanceFromMuzzle - fullRange) / (maxRange - fullRange));
            float minMult = Mathf.Clamp(w.shotgunMinRangeDamageMultiplier, 0.1f, 1f);
            return Mathf.Lerp(1f, minMult, t);
        }

        private void ApplyShotgunCloseBlast(
            WeaponData w,
            Vector3 blastOrigin,
            Vector3 aimForward,
            Dictionary<IDamageable, AccumulatedPelletHit> accumulatedHits,
            List<IDamageable> accumulatedOrder,
            ref bool registeredHit)
        {
            if (w == null || w.category != WeaponCategory.Shotgun) return;
            if (w.shotgunCloseBlastRange <= 0.1f || w.shotgunCloseBlastDamageScale <= 0.001f) return;

            float blastRange = w.shotgunCloseBlastRange;
            float maxHorizAngle = Mathf.Clamp(w.shotgunCloseBlastHalfAngle, 5f, 75f);
            float maxVertAngle = Mathf.Clamp(w.shotgunCloseBlastVerticalAngle, 5f, 65f);
            float totalShotDamage = w.damage * Mathf.Max(1, w.pelletsPerShot);

            BuildAimBasis(aimForward, out Vector3 right, out Vector3 up);

            Collider[] nearby = Physics.OverlapSphere(blastOrigin, blastRange + 0.6f, shootHitMask, QueryTriggerInteraction.Collide);
            var evaluatedEnemies = new HashSet<MercenaryEnemy>();

            for (int i = 0; i < nearby.Length; i++)
            {
                Collider col = nearby[i];
                if (col == null || col.transform.IsChildOf(transform)) continue;

                MercenaryEnemy enemy = col.GetComponentInParent<MercenaryEnemy>();
                if (enemy == null || enemy.IsDead || !evaluatedEnemies.Add(enemy)) continue;

                Vector3 targetPoint = enemy.CenterPosition;
                Vector3 toTarget = targetPoint - blastOrigin;
                float dist = toTarget.magnitude;
                if (dist > blastRange + 0.35f) continue;

                float forwardDist = Vector3.Dot(toTarget, aimForward);
                if (forwardDist < -0.15f) continue;
                float clampedForward = Mathf.Max(0.25f, forwardDist);

                float rightDist = Mathf.Abs(Vector3.Dot(toTarget, right));
                float upDist = Mathf.Abs(Vector3.Dot(toTarget, up));

                float effectiveRight = Mathf.Max(0f, rightDist - 0.32f);
                float effectiveUp = Mathf.Max(0f, upDist - 0.48f);

                float horizAngle = Mathf.Atan2(effectiveRight, clampedForward) * Mathf.Rad2Deg;
                float vertAngle = Mathf.Atan2(effectiveUp, clampedForward) * Mathf.Rad2Deg;
                if (horizAngle > maxHorizAngle || vertAngle > maxVertAngle) continue;

                if (IsBlastOccludedByWorld(blastOrigin, targetPoint)) continue;

                float effectiveDist = Mathf.Max(0f, dist - 0.35f);
                float distFactor = effectiveDist <= 2.2f
                    ? 1f
                    : Mathf.Lerp(1f, 0.45f, Mathf.Clamp01((effectiveDist - 2.2f) / Mathf.Max(0.5f, blastRange - 2.2f)));

                float horizNorm = Mathf.Clamp01(horizAngle / maxHorizAngle);
                float vertNorm = Mathf.Clamp01(vertAngle / maxVertAngle);
                float angleNorm = Mathf.Max(horizNorm, vertNorm * 0.75f);
                float angleFactor = Mathf.Lerp(1f, 0.55f, angleNorm);

                float blastDamage = totalShotDamage * w.shotgunCloseBlastDamageScale * distFactor * angleFactor;
                if (blastDamage <= 0.1f) continue;

                Vector3 blastDir = dist > 0.01f ? toTarget / dist : aimForward;

                if (accumulatedHits.TryGetValue(enemy, out AccumulatedPelletHit existing))
                {
                    if (blastDamage > existing.totalDamage)
                    {
                        existing.totalDamage = blastDamage;
                        accumulatedHits[enemy] = existing;
                    }
                }
                else
                {
                    AccumulatePelletHit(
                        accumulatedHits,
                        accumulatedOrder,
                        enemy,
                        blastDamage,
                        HitZoneType.Torso,
                        targetPoint,
                        blastDir,
                        isEnemyHitbox: true);
                    SpawnImpactSpark(targetPoint, -blastDir, new Color(1f, 0.72f, 0.2f));
                }

                if (!registeredHit)
                {
                    registeredHit = true;
                    MercenariesGameManager.Instance?.RegisterShotHit();
                }
            }
        }

        private bool IsBlastOccludedByWorld(Vector3 origin, Vector3 targetPoint)
        {
            Vector3 delta = targetPoint - origin;
            float dist = delta.magnitude;
            if (dist <= 0.05f) return false;

            RaycastHit[] hits = Physics.RaycastAll(origin, delta / dist, dist, shootHitMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null || hit.transform.IsChildOf(transform)) continue;
                if (hit.collider.GetComponentInParent<MercenaryEnemy>() != null) continue;
                if (hit.collider.GetComponentInParent<IDamageable>() != null) continue;
                return true;
            }
            return false;
        }

        private IEnumerator SpawnTracerRoutine(Vector3 start, Vector3 end)
        {
            var go = new GameObject("BulletTracer");
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.startWidth = 0.018f;
            lr.endWidth = 0.006f;
            lr.useWorldSpace = true;
            lr.sharedMaterial = _tracerMat;
            lr.SetPosition(0, start);
            lr.SetPosition(1, end);

            yield return new WaitForSeconds(0.045f);
            if (go != null) Destroy(go);
        }

        private IEnumerator FlashMuzzleRoutine(Color flashColor)
        {
            if (_muzzleLight != null)
            {
                _muzzleLight.color = flashColor;
                _muzzleLight.enabled = true;
                yield return new WaitForSeconds(0.045f);
                if (_muzzleLight != null) _muzzleLight.enabled = false;
            }
        }

        private void SpawnImpactSpark(Vector3 pos, Vector3 normal, Color color)
        {
            var spark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            spark.name = "ImpactSpark";
            spark.transform.position = pos + normal * 0.02f;
            spark.transform.localScale = Vector3.one * 0.14f;
            var col = spark.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var mr = spark.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                var mat = new Material(_tracerMat);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
                mr.sharedMaterial = mat;
            }
            Destroy(spark, 0.12f);
        }

        private void RebuildWeaponVisual(WeaponData data)
        {
            _displayedWeapon = data;
            if (_currentWeaponVisual != null)
            {
                Destroy(_currentWeaponVisual);
                _currentWeaponVisual = null;
                _muzzleTransform = null;
                _muzzleLight = null;
            }

            if (data == null || weaponMountPoint == null) return;

            Vector3 scaleMult = data.modelLocalScale.sqrMagnitude > 0.00001f ? data.modelLocalScale : Vector3.one;
            GameObject prefabToUse = data.customModelPrefab;
            if (prefabToUse == null && data.category == WeaponCategory.Grenade)
            {
                prefabToUse = GetGrenadePrefab(data.grenadeType);
            }

            if (prefabToUse != null)
            {
                _currentWeaponVisual = Instantiate(prefabToUse, weaponMountPoint);
                _currentWeaponVisual.transform.localPosition = data.modelLocalOffset;
                _currentWeaponVisual.transform.localEulerAngles = data.modelLocalEuler;
                _currentWeaponVisual.transform.localScale = Vector3.Scale(prefabToUse.transform.localScale, scaleMult);

                foreach (var col in _currentWeaponVisual.GetComponentsInChildren<Collider>(true))
                {
                    Destroy(col);
                }

                _muzzleTransform = FindChildRecursive(_currentWeaponVisual.transform, "Muzzle");
            }
            else
            {
                _currentWeaponVisual = BuildPlaceholderWeaponMesh(data);
                _currentWeaponVisual.transform.SetParent(weaponMountPoint, false);
                _currentWeaponVisual.transform.localPosition = data.modelLocalOffset;
                _currentWeaponVisual.transform.localEulerAngles = data.modelLocalEuler;
                _currentWeaponVisual.transform.localScale = scaleMult;
                _muzzleTransform = _currentWeaponVisual.transform.Find("Muzzle");
            }

            if (_muzzleTransform == null)
            {
                var m = new GameObject("Muzzle");
                m.transform.SetParent(_currentWeaponVisual.transform, false);
                m.transform.localPosition = new Vector3(0f, 0.04f, 0.35f);
                _muzzleTransform = m.transform;
            }

            var lightObj = new GameObject("MuzzleLight");
            lightObj.transform.SetParent(_muzzleTransform, false);
            _muzzleLight = lightObj.AddComponent<Light>();
            _muzzleLight.type = LightType.Point;
            _muzzleLight.range = 6.5f;
            _muzzleLight.intensity = 4.5f;
            _muzzleLight.enabled = false;

            RefreshCurrentWeaponVisualVisibility();
        }

        private static GameObject BuildPlaceholderWeaponMesh(WeaponData data)
        {
            var root = new GameObject($"Weapon_{data.displayName}");
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material bodyMat = new Material(lit);
            if (bodyMat.HasProperty("_BaseColor")) bodyMat.SetColor("_BaseColor", data.placeholderColor);
            if (bodyMat.HasProperty("_Color")) bodyMat.SetColor("_Color", data.placeholderColor);

            Material accentMat = new Material(lit);
            Color accent = Color.Lerp(data.placeholderColor, Color.black, 0.45f);
            if (accentMat.HasProperty("_BaseColor")) accentMat.SetColor("_BaseColor", accent);
            if (accentMat.HasProperty("_Color")) accentMat.SetColor("_Color", accent);

            Transform muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root.transform, false);

            switch (data.placeholderShape)
            {
                case WeaponVisualShape.Pistol:
                case WeaponVisualShape.Magnum:
                    float len = data.placeholderShape == WeaponVisualShape.Magnum ? 0.34f : 0.24f;
                    AddPart(root.transform, "Slide", PrimitiveType.Cube, new Vector3(0f, 0.05f, len * 0.45f), new Vector3(0.045f, 0.055f, len), bodyMat);
                    AddPart(root.transform, "Grip", PrimitiveType.Cube, new Vector3(0f, -0.02f, 0f), new Vector3(0.04f, 0.11f, 0.055f), accentMat);
                    muzzle.localPosition = new Vector3(0f, 0.05f, len + 0.02f);
                    break;

                case WeaponVisualShape.Shotgun:
                case WeaponVisualShape.Rifle:
                    float barrelLen = data.placeholderShape == WeaponVisualShape.Rifle ? 0.72f : 0.62f;
                    AddPart(root.transform, "Body", PrimitiveType.Cube, new Vector3(0f, 0.04f, 0.2f), new Vector3(0.06f, 0.075f, barrelLen), bodyMat);
                    AddPart(root.transform, "Stock", PrimitiveType.Cube, new Vector3(0f, 0.02f, -0.22f), new Vector3(0.055f, 0.09f, 0.26f), accentMat);
                    muzzle.localPosition = new Vector3(0f, 0.04f, 0.2f + barrelLen * 0.52f);
                    break;

                case WeaponVisualShape.SMG:
                    AddPart(root.transform, "Receiver", PrimitiveType.Cube, new Vector3(0f, 0.05f, 0.14f), new Vector3(0.06f, 0.08f, 0.34f), bodyMat);
                    AddPart(root.transform, "Mag", PrimitiveType.Cube, new Vector3(0f, -0.06f, 0.14f), new Vector3(0.035f, 0.16f, 0.045f), accentMat);
                    muzzle.localPosition = new Vector3(0f, 0.05f, 0.33f);
                    break;

                case WeaponVisualShape.Bow:
                    AddPart(root.transform, "Limb", PrimitiveType.Cube, new Vector3(0f, 0f, 0.18f), new Vector3(0.04f, 0.85f, 0.06f), bodyMat);
                    muzzle.localPosition = new Vector3(0f, 0.02f, 0.35f);
                    break;

                case WeaponVisualShape.Knife:
                    AddPart(root.transform, "Handle", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.035f, 0.07f, 0.035f), accentMat);
                    AddPart(root.transform, "Blade", PrimitiveType.Cube, new Vector3(0f, 0f, 0.17f), new Vector3(0.015f, 0.04f, 0.24f), bodyMat);
                    muzzle.localPosition = new Vector3(0f, 0f, 0.29f);
                    break;

                case WeaponVisualShape.Grenade:
                    AddPart(root.transform, "Shell", PrimitiveType.Sphere, new Vector3(0f, 0.03f, 0.04f), Vector3.one * 0.13f, bodyMat);
                    muzzle.localPosition = new Vector3(0f, 0.03f, 0.12f);
                    break;
            }

            return root;
        }

        private static void AddPart(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = mat;
        }

        private static Transform FindChildRecursive(Transform root, string targetName, bool activeOnly = false)
        {
            if (root == null || string.IsNullOrEmpty(targetName)) return null;
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (activeOnly && !child.gameObject.activeSelf) continue;
                var found = FindChildRecursive(child, targetName, activeOnly);
                if (found != null) return found;
            }
            return null;
        }
    }
}
