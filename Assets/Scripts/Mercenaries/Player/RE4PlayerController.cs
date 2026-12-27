using System.Collections;
using SimpsonsMercenaries.Audio;
using SimpsonsMercenaries.Core;
using SimpsonsMercenaries.Data;
using SimpsonsMercenaries.Enemies;
using SimpsonsMercenaries.UI;
using UnityEngine;

namespace SimpsonsMercenaries.Player
{
    public enum PlayerState
    {
        Locomotion,
        QuickTurn,
        AimingGun,
        AimingKnife,
        ThrowingGrenade,
        MeleeAction,
        SpecialAction,
        HitStun,
        ExplosionStun,
        GettingUp,
        Victory,
        Dead
    }

    /*Controles del RE4 Clásico */
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(CharacterController))]
    public class RE4PlayerController : MonoBehaviour
    {
        [Header("Referencias Auto Detectadas")]
        public CharacterProfile characterProfile;
        public RE4PlayerInput input;
        public RE4WeaponController weaponController;
        public RE4LaserSight laserSight;
        public RE4CameraController cameraController;
        public PlayerHealth health;
        public PlayerInventory inventory;
        public MercenaryAnimatorBridge animatorBridge;

        [Header("Apuntado")]
        public float maxAimYawOffset = 38f;
        public float minAimPitch = -42f;
        public float maxAimPitch = 42f;
        public float aimBodyFollowSpeed = 140f;
        public float baseSwayAmplitude = 0.35f;
        public float baseSwayFrequency = 1.8f;

        [Header("Interacción y Melé")]
        public float meleeTriggerRange = 2.85f;
        public float interactTriggerRange = 2.65f;
        public float gravity = -24f;

        [Header("Suplex")]
        [Tooltip("Distancia entre el Jugador y el Zombie.")]
        public float suplexThrowDistance = 2.35f;
        [Tooltip("Altura en la que el Jugador agarra al Zombie durante el Suplex.")]
        public float suplexArcHeight = 1.25f;
        [Range(0.05f, 0.55f)] public float suplexLiftStartNormalizedTime = 0.22f;
        [Range(0.25f, 0.85f)] public float suplexSlamNormalizedTime = 0.56f;
        [Range(0.55f, 0.98f)] public float suplexRecoverNormalizedTime = 0.86f;

        [Header("Bloqueado de Animación de Golpe")]
        [Tooltip("Sólo si no hay Animación de Reacciión.")]
        public float hitReactionFallbackDuration = 0.65f;

        [Header("Aturdimiento por Explosión y Recuperación")]
        public float explosionGroundPause = 0.25f;
        public float explosionStunFallbackDuration = 1.95f;
        public float gettingUpFallbackDuration = 2.15f;
        public float explosionKnockbackMultiplier = 0.42f;

        public PlayerState CurrentState { get; private set; } = PlayerState.Locomotion;
        public bool IsAimingGun => CurrentState == PlayerState.AimingGun;
        public bool IsAimingKnife => CurrentState == PlayerState.AimingKnife;
        public bool IsThrowingGrenade => CurrentState == PlayerState.ThrowingGrenade;
        public bool IsThrowAiming { get; private set; }
        public bool IsPerformingMelee => CurrentState == PlayerState.MeleeAction || CurrentState == PlayerState.SpecialAction;
        public bool IsExplosionDowned => CurrentState == PlayerState.ExplosionStun || CurrentState == PlayerState.GettingUp;
        public bool IsInVictoryPose => CurrentState == PlayerState.Victory;

        public float AimYaw { get; private set; }
        public float AimPitch { get; private set; }
        public float SpecialChargeNormalized { get; private set; }
        public string ActivePromptLabel { get; private set; } = string.Empty;

        private CharacterController _cc;
        private float _verticalVelocity;
        private float _quickTurnElapsed;
        private float _quickTurnStartYaw;
        private float _quickTurnTargetYaw;
        private float _hitStunElapsed;
        private bool _hitStunEnteredAnim;
        private float _specialCooldownRemaining;
        private Coroutine _explosionStunRoutine;
        private GameObject _activeSpecialVisual;

        private global::Character _activeCharacter;
        private CharacterProfile _boundCharacterProfile;
        private PlayerHealth _subscribedHealth;
        private bool _isSwitchingCharacter;
        private bool _childrenChanged;
        private bool _hasAnyChildCharacter;
        private MercenaryEnemy _promptEnemy;
        private MeleeMoveData _promptMeleeMove;
        private IInteractable _promptInteractable;

        public global::Character ActiveCharacter => _activeCharacter;

        private void Reset()
        {
            AutoDetectReferences();
        }

        private void OnValidate()
        {
            if (Application.isPlaying) return;
            ResolveAllReferences(allowAddMissing: false);
        }

        private void OnTransformChildrenChanged()
        {
            if (_isSwitchingCharacter) return;
            _childrenChanged = true;
            _hasAnyChildCharacter = GetComponentInChildren<global::Character>(true) != null;

            if (!Application.isPlaying)
            {
                DetectCharacterProfileFromChildren();
            }
        }

        [ContextMenu("Auto-Detect References")]
        public void AutoDetectReferences()
        {
            ResolveAllReferences(allowAddMissing: Application.isPlaying);
        }

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            ResolveAllReferences(allowAddMissing: true);
        }

        private void Start()
        {
            ResolveAllReferences(allowAddMissing: true);
            if (_activeCharacter == null)
            {
                BindActiveChildCharacter();
            }
            SubscribeHealthEvents();

            AimYaw = transform.eulerAngles.y;
            AimPitch = 0f;
            LockCursor(true);
        }

        private void OnDisable()
        {
            CleanupSpecialVisual();
            health?.SetExternalInvulnerable(false);
        }

        private void OnDestroy()
        {
            UnsubscribeHealthEvents();
        }

        public void ResolveAllReferences(bool allowAddMissing)
        {
            if (_cc == null) _cc = GetComponent<CharacterController>();

            input = ResolveRigComponent(input, allowAddMissing);
            health = ResolveRigComponent(health, allowAddMissing);
            inventory = ResolveRigComponent(inventory, allowAddMissing);
            laserSight = ResolveRigComponent(laserSight, allowAddMissing);
            animatorBridge = ResolveRigComponent(animatorBridge, allowAddMissing);
            weaponController = ResolveRigComponent(weaponController, allowAddMissing);
            cameraController = ResolveCameraController(allowAddMissing);

            DetectCharacterProfileFromChildren();
            BindResolvedComponents();
        }

        private T ResolveRigComponent<T>(T current, bool allowAddMissing) where T : Component
        {
            if (current != null) return current;

            T found = GetComponent<T>();
            if (found != null) return found;

            found = GetComponentInChildren<T>(true);
            if (found != null) return found;

            found = GetComponentInParent<T>();
            if (found != null) return found;

            return allowAddMissing ? gameObject.AddComponent<T>() : null;
        }

        private RE4CameraController ResolveCameraController(bool allowAddMissing)
        {
            if (cameraController != null) return cameraController;
            if (!gameObject.scene.IsValid()) return null;

            RE4CameraController[] sceneCameras = FindObjectsByType<RE4CameraController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            RE4CameraController fallbackCamera = null;
            for (int i = 0; i < sceneCameras.Length; i++)
            {
                RE4CameraController candidate = sceneCameras[i];
                if (candidate == null) continue;
                if (candidate.playerController == this || candidate.target == transform)
                {
                    return candidate;
                }
                if (fallbackCamera == null)
                {
                    fallbackCamera = candidate;
                }
            }

            if (fallbackCamera != null) return fallbackCamera;

            Camera targetCam = Camera.main;
            if (targetCam == null)
            {
                targetCam = FindFirstObjectByType<Camera>(FindObjectsInactive.Exclude);
            }

            if (targetCam != null)
            {
                RE4CameraController camCtrl = targetCam.GetComponent<RE4CameraController>();
                if (camCtrl == null && allowAddMissing)
                {
                    camCtrl = targetCam.gameObject.AddComponent<RE4CameraController>();
                }
                return camCtrl;
            }

            return null;
        }

        private global::Character DetectActiveChildCharacter()
        {
            global::Character activeChild = GetComponentInChildren<global::Character>(false);
            if (activeChild != null) return activeChild;

            return !Application.isPlaying ? GetComponentInChildren<global::Character>(true) : null;
        }

        private void DetectCharacterProfileFromChildren()
        {
            _hasAnyChildCharacter = GetComponentInChildren<global::Character>(true) != null;
            global::Character detected = DetectActiveChildCharacter();
            if (detected == null || detected.Profile == null) return;

            bool keepRuntimeOverride = Application.isPlaying &&
                                       characterProfile != null &&
                                       detected == _activeCharacter &&
                                       detected.Profile == _boundCharacterProfile;
            if (!keepRuntimeOverride)
            {
                characterProfile = detected.Profile;
            }
        }

        private void BindResolvedComponents()
        {
            if (!Application.isPlaying) return;

            if (weaponController != null)
            {
                if (inventory != null) weaponController.BindInventory(inventory);
                if (laserSight != null) weaponController.laserSight = laserSight;
                if (animatorBridge != null) weaponController.animatorBridge = animatorBridge;
                if (cameraController != null) weaponController.cameraController = cameraController;
            }

            if (cameraController != null)
            {
                cameraController.target = transform;
                cameraController.playerController = this;
            }
        }

        private void SubscribeHealthEvents()
        {
            if (_subscribedHealth == health) return;
            UnsubscribeHealthEvents();

            if (health != null)
            {
                health.OnDamaged += HandleDamaged;
                health.OnDied += HandleDied;
                _subscribedHealth = health;
            }
        }

        private void UnsubscribeHealthEvents()
        {
            if (_subscribedHealth != null)
            {
                _subscribedHealth.OnDamaged -= HandleDamaged;
                _subscribedHealth.OnDied -= HandleDied;
                _subscribedHealth = null;
            }
        }

        private void SyncActiveCharacterIfNeeded()
        {
            if (_isSwitchingCharacter) return;

            bool needsRebind = _childrenChanged;
            if (!needsRebind)
            {
                if (_activeCharacter != null)
                {
                    needsRebind = !_activeCharacter.gameObject.activeInHierarchy ||
                                  _activeCharacter.Profile != _boundCharacterProfile;
                }
                else if (_hasAnyChildCharacter)
                {
                    needsRebind = true;
                }
            }

            if (!needsRebind) return;

            _childrenChanged = false;
            global::Character detected = GetComponentInChildren<global::Character>(false);
            if (detected != null && (detected != _activeCharacter || detected.Profile != _boundCharacterProfile))
            {
                BindActiveChildCharacter();
            }
            else if (detected == null && _activeCharacter != null && !_activeCharacter.gameObject.activeInHierarchy)
            {
                _activeCharacter = null;
                _boundCharacterProfile = null;
            }
        }

        public void BindActiveChildCharacter()
        {
            _isSwitchingCharacter = true;
            try
            {
                _activeCharacter = GetComponentInChildren<global::Character>(false);

                if (_activeCharacter == null && characterProfile != null && characterProfile.characterModelPrefab != null)
                {
                    GameObject spawned = Instantiate(characterProfile.characterModelPrefab, transform);
                    spawned.name = characterProfile.characterModelPrefab.name;
                    spawned.transform.localPosition = Vector3.zero;
                    spawned.transform.localRotation = Quaternion.identity;
                    _activeCharacter = spawned.GetComponent<global::Character>();
                    if (_activeCharacter == null)
                    {
                        _activeCharacter = spawned.AddComponent<global::Character>();
                        _activeCharacter.SetProfile(characterProfile);
                    }
                }

                if (_activeCharacter != null)
                {
                    if (_activeCharacter.Profile != null)
                    {
                        characterProfile = _activeCharacter.Profile;
                    }
                    else if (characterProfile != null)
                    {
                        _activeCharacter.SetProfile(characterProfile);
                    }

                    _activeCharacter.Initialize(this);
                }

                _hasAnyChildCharacter = GetComponentInChildren<global::Character>(true) != null;
                _boundCharacterProfile = _activeCharacter != null ? _activeCharacter.Profile : null;
                _childrenChanged = false;

                if (characterProfile != null)
                {
                    ApplyCharacterProfile(characterProfile);
                }
                else if (animatorBridge != null)
                {
                    Animator fallbackAnim = _activeCharacter != null ? _activeCharacter.ActiveAnimator : GetComponentInChildren<Animator>();
                    animatorBridge.SetAnimator(fallbackAnim, null);
                }
            }
            finally
            {
                _isSwitchingCharacter = false;
            }
        }

        public void SwitchCharacter(CharacterProfile newProfile)
        {
            if (newProfile == null) return;

            _isSwitchingCharacter = true;
            try
            {
                global::Character existingMatch = FindChildCharacter(newProfile.characterId);
                if (existingMatch != null)
                {
                    if (_activeCharacter != null && _activeCharacter != existingMatch)
                    {
                        _activeCharacter.gameObject.SetActive(false);
                    }

                    existingMatch.gameObject.SetActive(true);
                    _activeCharacter = existingMatch;
                    _activeCharacter.SetProfile(newProfile);
                    _activeCharacter.Initialize(this);
                }
                else
                {
                    bool shouldSwapPrefab = newProfile.characterModelPrefab != null &&
                        (_activeCharacter == null || _activeCharacter.Profile == null || _activeCharacter.Profile.characterId != newProfile.characterId);

                    if (shouldSwapPrefab)
                    {
                        if (_activeCharacter != null)
                        {
                            Destroy(_activeCharacter.gameObject);
                            _activeCharacter = null;
                        }

                        GameObject spawned = Instantiate(newProfile.characterModelPrefab, transform);
                        spawned.name = newProfile.characterModelPrefab.name;
                        spawned.transform.localPosition = Vector3.zero;
                        spawned.transform.localRotation = Quaternion.identity;

                        _activeCharacter = spawned.GetComponent<global::Character>();
                        if (_activeCharacter == null)
                        {
                            _activeCharacter = spawned.AddComponent<global::Character>();
                        }
                        _activeCharacter.SetProfile(newProfile);
                        _activeCharacter.Initialize(this);
                    }
                    else if (_activeCharacter != null)
                    {
                        _activeCharacter.SetProfile(newProfile);
                    }
                }

                _hasAnyChildCharacter = GetComponentInChildren<global::Character>(true) != null;
                _boundCharacterProfile = _activeCharacter != null ? _activeCharacter.Profile : null;
                _childrenChanged = false;

                ApplyCharacterProfile(newProfile);
                ProceduralAudioManager.Instance?.ApplyCharacterAudio(newProfile, newProfile.characterId, playStartLine: true);
            }
            finally
            {
                _isSwitchingCharacter = false;
            }
        }

        public global::Character SpawnSelectedCharacterAsChild(CharacterProfile newProfile, GameObject fallbackModelPrefab = null)
        {
            if (newProfile == null) return _activeCharacter;

            ResolveAllReferences(allowAddMissing: true);
            SubscribeHealthEvents();

            _isSwitchingCharacter = true;
            try
            {
                GameObject modelPrefab = newProfile.characterModelPrefab != null
                    ? newProfile.characterModelPrefab
                    : (fallbackModelPrefab != null ? fallbackModelPrefab : (characterProfile != null ? characterProfile.characterModelPrefab : null));

                global::Character existingMatch = FindChildCharacter(newProfile.characterId);
                if (existingMatch != null)
                {
                    global::Character[] allChildren = GetComponentsInChildren<global::Character>(true);
                    for (int i = 0; i < allChildren.Length; i++)
                    {
                        if (allChildren[i] != null && allChildren[i] != existingMatch)
                        {
                            allChildren[i].gameObject.SetActive(false);
                        }
                    }

                    existingMatch.transform.SetParent(transform, false);
                    existingMatch.transform.localPosition = Vector3.zero;
                    existingMatch.transform.localRotation = Quaternion.identity;
                    existingMatch.transform.localScale = Vector3.one;
                    existingMatch.gameObject.SetActive(true);
                    existingMatch.SetProfile(newProfile);
                    existingMatch.Initialize(this);
                    _activeCharacter = existingMatch;
                }
                else
                {
                    global::Character[] staleChars = GetComponentsInChildren<global::Character>(true);
                    for (int i = 0; i < staleChars.Length; i++)
                    {
                        if (staleChars[i] != null)
                        {
                            staleChars[i].gameObject.SetActive(false);
                            Destroy(staleChars[i].gameObject);
                        }
                    }
                    _activeCharacter = null;

                    if (modelPrefab != null)
                    {
                        GameObject spawned = Instantiate(modelPrefab, transform);
                        spawned.name = MercenariesGameSession.GetCharacterShortName(newProfile.characterId);
                        spawned.transform.SetParent(transform, false);
                        spawned.transform.localPosition = Vector3.zero;
                        spawned.transform.localRotation = Quaternion.identity;
                        spawned.transform.localScale = Vector3.one;

                        _activeCharacter = spawned.GetComponent<global::Character>();
                        if (_activeCharacter == null)
                        {
                            _activeCharacter = spawned.AddComponent<global::Character>();
                        }
                        _activeCharacter.SetProfile(newProfile);
                        _activeCharacter.Initialize(this);
                    }
                    else
                    {
                        Debug.LogWarning($"[RE4PlayerController] No characterModelPrefab assigned for '{newProfile.displayName}'. Assign a 3D prefab on its CharacterProfile.");
                    }
                }

                _hasAnyChildCharacter = _activeCharacter != null;
                _boundCharacterProfile = _activeCharacter != null ? _activeCharacter.Profile : null;
                _childrenChanged = false;

                ApplyCharacterProfile(newProfile);
                ProceduralAudioManager.Instance?.ApplyCharacterAudio(newProfile, newProfile.characterId, playStartLine: true);
                return _activeCharacter;
            }
            finally
            {
                _isSwitchingCharacter = false;
            }
        }


        public void TeleportToZoneSpawn(Vector3 worldPosition, Quaternion worldRotation)
        {
            if (_cc == null) _cc = GetComponent<CharacterController>();
            bool wasEnabled = _cc != null && _cc.enabled;
            if (wasEnabled) _cc.enabled = false;

            transform.SetPositionAndRotation(worldPosition, worldRotation);
            _verticalVelocity = 0f;
            AimYaw = transform.eulerAngles.y;
            AimPitch = 0f;

            if (wasEnabled) _cc.enabled = true;
            cameraController?.SnapImmediateToTarget();
        }

        private global::Character FindChildCharacter(CharacterId targetId)
        {
            global::Character[] candidates = GetComponentsInChildren<global::Character>(true);
            for (int i = 0; i < candidates.Length; i++)
            {
                global::Character c = candidates[i];
                if (c != null && c.Profile != null && c.Profile.characterId == targetId)
                {
                    return c;
                }
            }
            return null;
        }

        public void RebindVisualRig(Transform activeVisualRoot, Animator activeAnimator)
        {
            Transform visualRoot = activeVisualRoot != null ? activeVisualRoot : transform;
            Animator anim = activeAnimator != null ? activeAnimator : visualRoot.GetComponentInChildren<Animator>();

            if (animatorBridge != null)
            {
                animatorBridge.SetAnimator(anim, characterProfile != null ? characterProfile.animatorController : null);
            }

            if (weaponController != null && characterProfile != null)
            {
                weaponController.BindMountPointFromProfile(characterProfile, visualRoot);
                if (IsAimingKnife)
                {
                    weaponController.ShowKnifeVisual(true);
                }
            }
        }

        public void ApplyCharacterProfile(CharacterProfile profile)
        {
            if (profile == null) return;
            characterProfile = profile;

            if (health != null) health.Initialize(profile.maxHealth);
            if (inventory != null) inventory.InitializeFromProfile(profile);

            Transform visualRoot = _activeCharacter != null ? _activeCharacter.ActiveVisualRoot : transform;
            Animator anim = _activeCharacter != null ? _activeCharacter.ActiveAnimator : GetComponentInChildren<Animator>();

            if (animatorBridge != null)
            {
                animatorBridge.SetAnimator(anim, profile.animatorController);
                if (profile.animatorController != null && animatorBridge.animator != null)
                {
                    animatorBridge.animator.runtimeAnimatorController = profile.animatorController;
                }
            }

            if (weaponController != null)
            {
                weaponController.BindMountPointFromProfile(profile, visualRoot);
            }

            _specialCooldownRemaining = profile.specialAbility == SpecialAbilityType.None ? 0f : profile.specialCooldown * 0.4f;
        }

        public static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void Update()
        {
            if (input == null || weaponController == null || laserSight == null ||
                health == null || inventory == null || animatorBridge == null)
            {
                ResolveAllReferences(allowAddMissing: true);
                SubscribeHealthEvents();
            }
            else if (cameraController == null && Time.frameCount % 30 == 0)
            {
                cameraController = ResolveCameraController(allowAddMissing: true);
                BindResolvedComponents();
            }

            SyncActiveCharacterIfNeeded();

            if (input == null) return;

            if (input.PausePressedThisFrame)
            {
                MercenariesGameManager.Instance?.TogglePause();
                return;
            }

            if (MercenariesGameManager.Instance != null && !MercenariesGameManager.Instance.IsGameplayActive)
            {
                laserSight?.SetVisible(false);
                ActivePromptLabel = string.Empty;
                if (CurrentState == PlayerState.Victory || CurrentState == PlayerState.Dead)
                {
                    ApplyGravity();
                    _cc.Move(new Vector3(0f, _verticalVelocity, 0f) * Time.deltaTime);
                }
                return;
            }

            UpdateSpecialCharge();
            ApplyGravity();

            if (CurrentState == PlayerState.Dead || CurrentState == PlayerState.Victory)
            {
                laserSight?.SetVisible(false);
                ActivePromptLabel = string.Empty;
                return;
            }

            if (CurrentState == PlayerState.ExplosionStun || CurrentState == PlayerState.GettingUp)
            {
                laserSight?.SetVisible(false);
                ActivePromptLabel = string.Empty;
                return;
            }

            if (CurrentState == PlayerState.HitStun)
            {
                UpdateHitStun();
                return;
            }

            if (CurrentState == PlayerState.MeleeAction || CurrentState == PlayerState.SpecialAction)
            {
                laserSight?.SetVisible(false);
                ActivePromptLabel = string.Empty;
                return;
            }

            if (CurrentState == PlayerState.ThrowingGrenade)
            {
                laserSight?.SetVisible(false);
                ActivePromptLabel = string.Empty;
                _cc.Move(new Vector3(0f, _verticalVelocity, 0f) * Time.deltaTime);

                int throwStyle = weaponController != null && weaponController.CurrentWeapon != null
                    ? weaponController.CurrentWeapon.animatorWeaponStyle
                    : 0;
                animatorBridge?.SetLocomotion(0f, false, input.AimGunHeld, throwStyle);

                if (weaponController == null || !weaponController.IsThrowingGrenade)
                {
                    IsThrowAiming = false;
                    if (input.AimKnifeHeld && inventory != null && inventory.knifeWeapon != null)
                    {
                        CurrentState = PlayerState.AimingKnife;
                        weaponController?.ShowKnifeVisual(true);
                    }
                    else if (input.AimGunHeld && weaponController != null && weaponController.CurrentWeapon != null)
                    {
                        CurrentState = PlayerState.AimingGun;
                        weaponController?.ShowKnifeVisual(false);
                    }
                    else
                    {
                        CurrentState = PlayerState.Locomotion;
                        weaponController?.ShowKnifeVisual(false);
                    }
                }
                return;
            }

            if (weaponController != null && weaponController.IsSlashingKnife)
            {
                CurrentState = PlayerState.AimingKnife;
                laserSight?.SetVisible(false);
                ActivePromptLabel = string.Empty;
                weaponController.ShowKnifeVisual(true);

                AimYaw += input.AimDelta.x * 0.35f;
                AimPitch = Mathf.Clamp(AimPitch - input.AimDelta.y * 0.35f, -35f, 35f);
                transform.rotation = Quaternion.Euler(0f, AimYaw, 0f);

                _cc.Move(new Vector3(0f, _verticalVelocity, 0f) * Time.deltaTime);
                animatorBridge?.SetLocomotion(0f, false, true, 2);
                return;
            }

            HandleUtilityInputs();
            ScanContextualPrompts();

            if (CurrentState == PlayerState.QuickTurn)
            {
                UpdateQuickTurn();
                return;
            }

            bool aimingGunThisFrame = input.AimGunHeld && weaponController != null && weaponController.CurrentWeapon != null;
            if (input.ThrowGrenadePressedThisFrame && !aimingGunThisFrame)
            {
                if (TryThrowCurrentGrenade(transform.forward, keepAimCamera: false))
                {
                    return;
                }
            }

            if (input.ActionPressedThisFrame && !input.AimGunHeld && !input.AimKnifeHeld)
            {
                if (_promptEnemy != null)
                {
                    StartCoroutine(PerformMeleeFinisherRoutine(_promptEnemy, _promptMeleeMove));
                    return;
                }
                if (_promptInteractable != null && _promptInteractable.CanInteract(gameObject))
                {
                    _promptInteractable.Interact(gameObject);
                    return;
                }
            }

            if (input.SpecialPressedThisFrame && characterProfile != null &&
                characterProfile.specialAbility != SpecialAbilityType.None && _specialCooldownRemaining <= 0f)
            {
                StartCoroutine(PerformSpecialAbilityRoutine());
                return;
            }

            if (input.AimKnifeHeld && inventory != null && inventory.knifeWeapon != null)
            {
                EnterOrUpdateAimKnife();
                return;
            }

            if (input.AimGunHeld && weaponController != null && weaponController.CurrentWeapon != null)
            {
                EnterOrUpdateAimGun();
                return;
            }

            if (CurrentState == PlayerState.AimingGun || CurrentState == PlayerState.AimingKnife)
            {
                CurrentState = PlayerState.Locomotion;
                laserSight?.SetVisible(false);
                weaponController?.ShowKnifeVisual(false);
            }

            UpdateTankLocomotion();
        }

        private void HandleUtilityInputs()
        {
            int weaponCount = inventory != null ? inventory.weaponSlots.Count : 0;


            if (input.Digit3PressedThisFrame)
            {
                if (weaponCount >= 3)
                {
                    inventory.EquipSlot(2);
                }
                else
                {
                    ChangeCurrentGrenadeType();
                }
            }
            else if (input.Digit4PressedThisFrame)
            {
                if (weaponCount >= 4)
                {
                    inventory.EquipSlot(3);
                }
                else
                {
                    ChangeCurrentGrenadeType();
                }
            }
            else if (input.GrenadeShortcutPressed)
            {
                if (inventory == null || !inventory.EquipFirstGrenade())
                {
                    ChangeCurrentGrenadeType();
                }
            }

            if (input.WeaponSlotPressed >= 0)
            {
                inventory?.EquipSlot(input.WeaponSlotPressed);
            }
            else if (input.WeaponScrollDelta != 0)
            {
                inventory?.CycleWeapon(input.WeaponScrollDelta);
            }

            if (input.ReloadPressedThisFrame && !input.AimKnifeHeld && !IsAimingKnife)
            {
                weaponController?.StartReload();
            }

            if (input.LightHealPressedThisFrame && inventory != null && health != null)
            {
                if (inventory.TryUseLightHeal(health, out string usedItem))
                {
                    ProceduralAudioManager.Instance?.PlayHeal();
                    NotifyHudBanner($"ATE {usedItem.ToUpper()} (LIGHT HEAL)", new Color(1f, 0.58f, 0.82f), 1.4f);
                }
                else if (inventory.DonutCount <= 0)
                {
                    ProceduralAudioManager.Instance?.PlayEmptyClick();
                    NotifyHudBanner("NO DONUTS!", new Color(1f, 0.35f, 0.25f), 1.1f);
                }
                else if (health.HealthNormalized >= 0.999f)
                {
                    NotifyHudBanner("HEALTH ALREADY FULL", new Color(0.55f, 0.95f, 0.55f), 1.0f);
                }
            }
            else if (input.HeavyHealPressedThisFrame && inventory != null && health != null)
            {
                if (inventory.TryUseHeavyHeal(health, out string usedItem))
                {
                    ProceduralAudioManager.Instance?.PlayHeal();
                    NotifyHudBanner($"DRANK {usedItem.ToUpper()} (FULL HEAL!)", new Color(0.35f, 1f, 0.45f), 1.5f);
                }
                else if (inventory.DuffCanCount <= 0)
                {
                    ProceduralAudioManager.Instance?.PlayEmptyClick();
                    NotifyHudBanner("NO DUFF CANS!", new Color(1f, 0.35f, 0.25f), 1.1f);
                }
                else if (health.HealthNormalized >= 0.999f)
                {
                    NotifyHudBanner("HEALTH ALREADY FULL", new Color(0.55f, 0.95f, 0.55f), 1.0f);
                }
            }
            else if (input.HealPressedThisFrame && inventory != null && health != null)
            {
                if (inventory.TryUseHealingItem(health, out string usedItem))
                {
                    ProceduralAudioManager.Instance?.PlayHeal();
                    NotifyHudBanner($"USED {usedItem.ToUpper()}", new Color(0.35f, 1f, 0.45f), 1.4f);
                }
            }
        }

        private static void NotifyHudBanner(string message, Color color, float duration)
        {
            if (MercenariesGameManager.Instance != null)
            {
                MercenariesGameManager.Instance.NotifyBanner(message, color, duration);
            }
            else
            {
                MercenariesHUD.ShowRuntimeBanner(message, color, duration);
            }
        }


        public GrenadeType ChangeCurrentGrenadeType()
        {
            if (inventory == null) return GrenadeType.Hand;

            GrenadeType nextType = inventory.CycleGrenadeType();
            int count = inventory.GetGrenadeCount(nextType);
            string name = PlayerInventory.GetGrenadeDisplayName(nextType).ToUpper();
            Color bannerColor = GetGrenadeBannerColor(nextType);

            NotifyHudBanner($"GRENADE: {name} (x{count})", bannerColor, 1.35f);
            ProceduralAudioManager.Instance?.PlayTick(false);
            Debug.Log($"[Grenade] Selected: {name} (x{count})");
            return nextType;
        }


        public bool TryThrowCurrentGrenade(Vector3 aimDirection, bool keepAimCamera)
        {
            if (weaponController == null || inventory == null) return false;

            GrenadeType currentType = inventory.SelectedGrenadeType;
            if (!weaponController.TryThrowSelectedGrenade(aimDirection))
            {
                if (!inventory.HasGrenade(currentType))
                {
                    string shortName = PlayerInventory.GetGrenadeShortName(currentType);
                    NotifyHudBanner($"NO {shortName} GRENADES!", new Color(1f, 0.32f, 0.22f), 1.1f);
                }
                return false;
            }

            if (weaponController.IsThrowingGrenade)
            {
                CurrentState = PlayerState.ThrowingGrenade;
                IsThrowAiming = keepAimCamera;
                laserSight?.SetVisible(false);
                _cc.Move(new Vector3(0f, _verticalVelocity, 0f) * Time.deltaTime);

                int style = weaponController.CurrentWeapon != null ? weaponController.CurrentWeapon.animatorWeaponStyle : 0;
                animatorBridge?.SetLocomotion(0f, false, keepAimCamera, style);
            }
            return true;
        }

        private static Color GetGrenadeBannerColor(GrenadeType type)
        {
            switch (type)
            {
                case GrenadeType.Incendiary: return new Color(1f, 0.42f, 0.16f);
                case GrenadeType.Flash: return new Color(0.45f, 0.82f, 1f);
                default: return new Color(0.42f, 0.95f, 0.42f);
            }
        }

        private void UpdateTankLocomotion()
        {
            CurrentState = PlayerState.Locomotion;
            laserSight?.SetVisible(false);
            weaponController?.ShowKnifeVisual(false);

            float walkSpeed = characterProfile != null ? characterProfile.walkSpeed : 2.8f;
            float backSpeed = characterProfile != null ? characterProfile.backwardSpeed : 1.9f;
            float runSpeed = characterProfile != null ? characterProfile.runSpeed : 5.4f;
            float turnSpeed = characterProfile != null ? characterProfile.turnSpeedDegrees : 165f;

            if (input.MoveForward < -0.5f && input.RunPressedThisFrame)
            {
                CurrentState = PlayerState.QuickTurn;
                _quickTurnElapsed = 0f;
                _quickTurnStartYaw = transform.eulerAngles.y;
                _quickTurnTargetYaw = _quickTurnStartYaw + 180f;
                return;
            }

            if (Mathf.Abs(input.TurnInput) > 0.05f)
            {
                transform.Rotate(0f, input.TurnInput * turnSpeed * Time.deltaTime, 0f);
            }

            float moveAxis = input.MoveForward;
            bool isRunning = moveAxis > 0.25f && input.RunHeld;
            float speed = 0f;
            if (moveAxis > 0.05f)
            {
                speed = isRunning ? runSpeed : walkSpeed;
            }
            else if (moveAxis < -0.05f)
            {
                speed = backSpeed;
            }

            Vector3 moveVec = transform.forward * (moveAxis * speed);
            moveVec.y = _verticalVelocity;
            _cc.Move(moveVec * Time.deltaTime);

            AimYaw = transform.eulerAngles.y;
            AimPitch = Mathf.Lerp(AimPitch, 0f, 8f * Time.deltaTime);

            int style = weaponController != null && weaponController.CurrentWeapon != null
                ? weaponController.CurrentWeapon.animatorWeaponStyle
                : 0;
            float animSpeed = Mathf.Abs(moveAxis) * (isRunning ? 1f : 0.5f);
            animatorBridge?.SetLocomotion(animSpeed, isRunning, false, style);
        }

        private void UpdateQuickTurn()
        {
            float duration = characterProfile != null ? characterProfile.quickTurnDuration : 0.26f;
            _quickTurnElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_quickTurnElapsed / Mathf.Max(0.08f, duration));
            float smoothT = t * t * (3f - 2f * t);

            float yaw = Mathf.Lerp(_quickTurnStartYaw, _quickTurnTargetYaw, smoothT);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            AimYaw = yaw;

            _cc.Move(new Vector3(0f, _verticalVelocity, 0f) * Time.deltaTime);

            if (t >= 1f)
            {
                CurrentState = PlayerState.Locomotion;
            }
        }

        private void EnterOrUpdateAimGun()
        {
            if (CurrentState != PlayerState.AimingGun)
            {
                CurrentState = PlayerState.AimingGun;
                AimYaw = transform.eulerAngles.y;
                AimPitch = Mathf.Clamp(AimPitch, minAimPitch, maxAimPitch);
                weaponController?.ShowKnifeVisual(false);
            }

            AimYaw += input.AimDelta.x;
            AimPitch = Mathf.Clamp(AimPitch - input.AimDelta.y, minAimPitch, maxAimPitch);

            Quaternion targetBodyRot = Quaternion.Euler(0f, AimYaw, 0f);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetBodyRot, aimBodyFollowSpeed * 3.5f * Time.deltaTime);

            var curWeapon = weaponController.CurrentWeapon;
            float swayMult = curWeapon != null ? curWeapon.aimSwayMultiplier : 1f;
            float swayYaw = Mathf.Sin(Time.time * baseSwayFrequency) * baseSwayAmplitude * swayMult;
            float swayPitch = Mathf.Cos(Time.time * baseSwayFrequency * 1.37f) * baseSwayAmplitude * 0.85f * swayMult;

            Quaternion aimRot = Quaternion.Euler(AimPitch + swayPitch, AimYaw + swayYaw, 0f);
            Vector3 aimDir = aimRot * Vector3.forward;
            Vector3 muzzleOrigin = weaponController.GetMuzzleWorldPosition();

            bool showLaser = curWeapon != null && curWeapon.UsesLaserSight && !weaponController.IsReloading;
            laserSight?.SetVisible(showLaser);
            if (showLaser)
            {
                laserSight.SetColor(curWeapon.laserColor);
                laserSight.UpdateBeam(muzzleOrigin, aimDir, curWeapon.range, transform);
            }

            if (input.ThrowGrenadePressedThisFrame)
            {
                if (TryThrowCurrentGrenade(aimDir, keepAimCamera: true))
                {
                    return;
                }
            }

            int style = curWeapon != null ? curWeapon.animatorWeaponStyle : 0;
            bool wantsFire = curWeapon != null && curWeapon.automatic ? input.FireHeld : input.FirePressedThisFrame;
            if (wantsFire)
            {
                if (weaponController.TryFireGunOrGrenade(muzzleOrigin, aimDir) && weaponController.IsThrowingGrenade)
                {
                    CurrentState = PlayerState.ThrowingGrenade;
                    IsThrowAiming = true;
                    laserSight?.SetVisible(false);
                    _cc.Move(new Vector3(0f, _verticalVelocity, 0f) * Time.deltaTime);
                    animatorBridge?.SetLocomotion(0f, false, true, style);
                    return;
                }
            }

            _cc.Move(new Vector3(0f, _verticalVelocity, 0f) * Time.deltaTime);

            animatorBridge?.SetLocomotion(0f, false, true, style);
        }

        private void EnterOrUpdateAimKnife()
        {
            if (CurrentState != PlayerState.AimingKnife)
            {
                CurrentState = PlayerState.AimingKnife;
                AimYaw = transform.eulerAngles.y;
                weaponController?.CancelReload();
                weaponController?.CancelGrenadeThrow();
            }

            weaponController?.ShowKnifeVisual(true);
            laserSight?.SetVisible(false);
            AimYaw += input.AimDelta.x;
            AimPitch = Mathf.Clamp(AimPitch - input.AimDelta.y, -35f, 35f);
            transform.rotation = Quaternion.Euler(0f, AimYaw, 0f);

            if (input.FirePressedThisFrame)
            {
                weaponController?.TryKnifeSlash(AimPitch);
            }

            _cc.Move(new Vector3(0f, _verticalVelocity, 0f) * Time.deltaTime);
            animatorBridge?.SetLocomotion(0f, false, true, 2); // 2 = Knife style
        }

        private void ScanContextualPrompts()
        {
            _promptEnemy = null;
            _promptInteractable = null;
            ActivePromptLabel = string.Empty;

            Collider[] cols = Physics.OverlapSphere(transform.position + Vector3.up * 1.0f, Mathf.Max(meleeTriggerRange, interactTriggerRange), ~0, QueryTriggerInteraction.Collide);
            float bestEnemyDist = float.MaxValue;

            foreach (var col in cols)
            {
                var enemy = col.GetComponentInParent<MercenaryEnemy>();
                if (enemy == null || enemy.IsDead || enemy.StunState == EnemyStunState.None) continue;

                Vector3 toEnemy = enemy.transform.position - transform.position;
                toEnemy.y = 0f;
                float dist = toEnemy.magnitude;
                if (dist > meleeTriggerRange) continue;

                float angle = Vector3.Angle(transform.forward, toEnemy.normalized);
                if (angle > 78f) continue;

                if (dist < bestEnemyDist)
                {
                    bestEnemyDist = dist;
                    _promptEnemy = enemy;
                }
            }

            if (_promptEnemy != null && characterProfile != null)
            {
                _promptMeleeMove = _promptEnemy.StunState == EnemyStunState.KneeStunned
                    ? characterProfile.kneeStunMelee
                    : characterProfile.headStunMelee;
                ActivePromptLabel = $"[E] {_promptMeleeMove.displayName}";
                return;
            }

            int bestPriority = int.MinValue;
            float bestInteractDist = float.MaxValue;
            foreach (var col in cols)
            {
                var inter = col.GetComponentInParent<IInteractable>();
                if (inter == null || !inter.CanInteract(gameObject)) continue;
                float dist = Vector3.Distance(transform.position, inter.WorldPosition);
                if (dist > interactTriggerRange) continue;

                if (inter.PromptPriority > bestPriority || (inter.PromptPriority == bestPriority && dist < bestInteractDist))
                {
                    bestPriority = inter.PromptPriority;
                    bestInteractDist = dist;
                    _promptInteractable = inter;
                }
            }

            if (_promptInteractable != null)
            {
                ActivePromptLabel = $"[E] {_promptInteractable.PromptLabel}";
            }
        }

        private IEnumerator PerformMeleeFinisherRoutine(MercenaryEnemy targetEnemy, MeleeMoveData move)
        {
            CurrentState = PlayerState.MeleeAction;
            weaponController?.CancelReload();
            weaponController?.CancelGrenadeThrow();
            weaponController?.CancelKnifeSlash();
            weaponController?.ShowKnifeVisual(false);
            laserSight?.SetVisible(false);

            health?.SetExternalInvulnerable(true);

            if (targetEnemy != null && !targetEnemy.IsDead)
            {
                Vector3 toTarget = targetEnemy.transform.position - transform.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
                }

                float desiredGap = move.moveType == MeleeMoveType.Suplex || move.moveType == MeleeMoveType.NeckBreaker ? 1.05f : 1.35f;
                float currentDist = toTarget.magnitude;
                if (currentDist > desiredGap)
                {
                    Vector3 step = toTarget.normalized * (currentDist - desiredGap);
                    _cc.Move(step);
                }
            }

            if (!string.IsNullOrEmpty(move.animatorTrigger))
            {
                animatorBridge?.TriggerByName(move.animatorTrigger);
            }
            else
            {
                animatorBridge?.TriggerKick();
            }

            if (move.moveType == MeleeMoveType.Suplex)
            {
                yield return PerformSuplexThrowRoutine(targetEnemy, move);
                yield break;
            }

            float impactDelay = Mathf.Clamp(move.impactTime, 0.12f, Mathf.Max(0.2f, move.duration - 0.1f));
            yield return new WaitForSeconds(impactDelay);

            ProceduralAudioManager.Instance?.PlayMeleeHit(move.moveType == MeleeMoveType.NeckBreaker);
            cameraController?.AddShake(0.26f);

            Vector3 impactCenter = targetEnemy != null ? targetEnemy.transform.position : transform.position + transform.forward * 1.4f;
            Vector3 forwardDir = transform.forward;

            if (targetEnemy != null && !targetEnemy.IsDead)
            {
                var primaryDmg = new DamageInfo
                {
                    amount = move.damage,
                    hitZone = HitZoneType.Head,
                    hitPoint = targetEnemy.CenterPosition,
                    hitDirection = forwardDir,
                    knockbackForce = move.knockbackForce,
                    isMelee = true,
                    instantKillNonBoss = move.instantKillNonBoss,
                    bonusStylePoints = move.bonusPoints,
                    instigator = gameObject
                };
                targetEnemy.ApplyMeleeFinisher(
                    primaryDmg,
                    (forwardDir + Vector3.up * 0.25f).normalized * move.knockbackForce,
                    useFallAnimation: false);
            }

            Collider[] nearby = Physics.OverlapSphere(impactCenter, move.aoeRadius, ~0, QueryTriggerInteraction.Collide);
            foreach (var col in nearby)
            {
                var other = col.GetComponentInParent<MercenaryEnemy>();
                if (other == null || other.IsDead || other == targetEnemy) continue;
                Vector3 pushDir = (other.transform.position - transform.position);
                pushDir.y = 0f;
                if (pushDir.sqrMagnitude < 0.01f) pushDir = forwardDir;
                other.ApplyKnockback((pushDir.normalized + Vector3.up * 0.2f).normalized * (move.knockbackForce * 0.85f), move.damage * 0.45f, gameObject, 100);
            }

            yield return new WaitForSeconds(Mathf.Max(0.15f, move.duration - impactDelay));

            health?.SetExternalInvulnerable(false);
            if (CurrentState != PlayerState.Dead)
            {
                CurrentState = PlayerState.Locomotion;
            }
        }

        private IEnumerator PerformSuplexThrowRoutine(MercenaryEnemy targetEnemy, MeleeMoveData move)
        {
            Vector3 forwardDir = transform.forward;
            forwardDir.y = 0f;
            if (forwardDir.sqrMagnitude < 0.001f) forwardDir = Vector3.forward;
            forwardDir.Normalize();
            Vector3 behindDir = -forwardDir;

            int gunStyle = weaponController != null && weaponController.CurrentWeapon != null
                ? weaponController.CurrentWeapon.animatorWeaponStyle
                : 0;
            animatorBridge?.SetLocomotionImmediate(0f, false, false, gunStyle);

            Vector3 startPos = targetEnemy != null ? targetEnemy.transform.position : transform.position + forwardDir * 1.05f;
            Quaternion startRot = Quaternion.LookRotation(behindDir, Vector3.up);
            Quaternion landRot = Quaternion.LookRotation(forwardDir, Vector3.up);
            Vector3 landingPos = ComputeSuplexLandingPosition(transform.position, behindDir, Mathf.Max(1.4f, suplexThrowDistance), targetEnemy);

            if (targetEnemy != null && !targetEnemy.IsDead)
            {
                targetEnemy.BeginMeleeGrab();
                targetEnemy.SetMeleeGrabPose(startPos, startRot, startFallAnimation: false);
            }

            bool hasGrabSlamAnim = animatorBridge != null && animatorBridge.HasGrabSlamTrigger;
            bool enteredGrabSlam = false;
            bool fallAnimStarted = false;
            bool impactApplied = false;
            float elapsed = 0f;

            float liftStartNorm = Mathf.Clamp(suplexLiftStartNormalizedTime, 0.05f, 0.50f);
            float slamNorm = Mathf.Clamp(suplexSlamNormalizedTime, liftStartNorm + 0.12f, 0.85f);
            float recoverNorm = Mathf.Clamp(suplexRecoverNormalizedTime, slamNorm + 0.08f, 0.98f);

            float fallbackImpact = Mathf.Clamp(move.impactTime, 0.25f, Mathf.Max(0.35f, move.duration - 0.15f));
            float fallbackDuration = Mathf.Max(move.duration, fallbackImpact + 0.3f);
            float safetyMax = 5.2f;

            while (CurrentState == PlayerState.MeleeAction)
            {
                yield return null;
                if (CurrentState != PlayerState.MeleeAction) break;

                elapsed += Time.deltaTime;
                _cc.Move(new Vector3(0f, _verticalVelocity, 0f) * Time.deltaTime);
                animatorBridge?.SetLocomotion(0f, false, false, gunStyle);

                float normTime = 0f;
                bool inGrabSlam = hasGrabSlamAnim && animatorBridge.TryGetGrabSlamNormalizedTime(out normTime);
                if (inGrabSlam && !enteredGrabSlam && (normTime < 0.35f || elapsed >= 0.12f))
                {
                    enteredGrabSlam = true;
                }

                float progress = enteredGrabSlam
                    ? (inGrabSlam ? normTime : 1f)
                    : (fallbackImpact > 0.01f ? (elapsed / fallbackImpact) * slamNorm : slamNorm);

                if (!impactApplied && targetEnemy != null && !targetEnemy.IsDead)
                {
                    float u = Mathf.Clamp01(Mathf.InverseLerp(liftStartNorm, slamNorm, progress));
                    float smoothU = u * u * (3f - 2f * u);
                    Vector3 arcPos = Vector3.Lerp(startPos, landingPos, smoothU);

                    bool triggerFallNow = !fallAnimStarted && u >= 0.55f;
                    if (triggerFallNow)
                    {
                        fallAnimStarted = true;
                    }

                    float heightFactor = u < 0.55f
                        ? Mathf.Sin((u / 0.78f) * Mathf.PI)
                        : Mathf.Lerp(Mathf.Sin((0.55f / 0.78f) * Mathf.PI), 0f, Mathf.Clamp01((u - 0.55f) / 0.22f));
                    arcPos.y += Mathf.Max(0f, heightFactor) * Mathf.Max(0.2f, suplexArcHeight);

                    Quaternion arcRot = Quaternion.Slerp(startRot, landRot, smoothU);
                    targetEnemy.SetMeleeGrabPose(arcPos, arcRot, startFallAnimation: triggerFallNow);
                }

                bool shouldImpact = enteredGrabSlam
                    ? (!inGrabSlam || normTime >= slamNorm)
                    : (elapsed >= fallbackImpact);

                if (!impactApplied && shouldImpact)
                {
                    impactApplied = true;
                    ProceduralAudioManager.Instance?.PlayMeleeHit(true);
                    cameraController?.AddShake(0.32f);

                    if (targetEnemy != null && !targetEnemy.IsDead)
                    {
                        targetEnemy.SetMeleeGrabPose(landingPos, landRot, startFallAnimation: !fallAnimStarted);

                        var primaryDmg = new DamageInfo
                        {
                            amount = move.damage,
                            hitZone = HitZoneType.Head,
                            hitPoint = targetEnemy.CenterPosition,
                            hitDirection = behindDir,
                            knockbackForce = move.knockbackForce,
                            isMelee = true,
                            instantKillNonBoss = move.instantKillNonBoss,
                            bonusStylePoints = move.bonusPoints,
                            instigator = gameObject
                        };

                        targetEnemy.ApplyMeleeFinisher(
                            primaryDmg,
                            (behindDir + Vector3.up * 0.2f).normalized * move.knockbackForce,
                            useFallAnimation: true);
                    }

                    Collider[] nearby = Physics.OverlapSphere(landingPos, move.aoeRadius, ~0, QueryTriggerInteraction.Collide);
                    foreach (var col in nearby)
                    {
                        var other = col.GetComponentInParent<MercenaryEnemy>();
                        if (other == null || other.IsDead || other == targetEnemy) continue;
                        Vector3 pushDir = other.transform.position - landingPos;
                        pushDir.y = 0f;
                        if (pushDir.sqrMagnitude < 0.01f) pushDir = behindDir;
                        other.ApplyKnockback((pushDir.normalized + Vector3.up * 0.2f).normalized * (move.knockbackForce * 0.85f), move.damage * 0.45f, gameObject, 100);
                    }
                }

                bool shouldFinish = enteredGrabSlam
                    ? (!inGrabSlam || normTime >= recoverNorm)
                    : (elapsed >= fallbackDuration);

                if (shouldFinish || elapsed >= safetyMax)
                {
                    break;
                }
            }

            if (targetEnemy != null && !targetEnemy.IsDead && !impactApplied)
            {
                targetEnemy.CancelMeleeGrab();
            }

            animatorBridge?.ResetGrabSlamTrigger();
            health?.SetExternalInvulnerable(false);
            if (CurrentState != PlayerState.Dead)
            {
                AimYaw = transform.eulerAngles.y;
                AimPitch = 0f;
                CurrentState = PlayerState.Locomotion;
            }
        }

        private Vector3 ComputeSuplexLandingPosition(Vector3 playerPos, Vector3 behindDir, float desiredDist, MercenaryEnemy ignoredEnemy)
        {
            float safeDist = desiredDist;
            Vector3 castOrigin = playerPos + Vector3.up * 1.05f;
            RaycastHit[] wallHits = Physics.SphereCastAll(castOrigin, 0.36f, behindDir, desiredDist + 0.35f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < wallHits.Length; i++)
            {
                RaycastHit hit = wallHits[i];
                if (hit.collider == null || hit.transform.IsChildOf(transform)) continue;
                if (ignoredEnemy != null && hit.transform.IsChildOf(ignoredEnemy.transform)) continue;
                if (hit.collider.GetComponentInParent<MercenaryEnemy>() != null) continue;
                if (hit.normal.y > 0.65f) continue;

                float clamped = Mathf.Max(0.9f, hit.distance - 0.35f);
                if (clamped < safeDist)
                {
                    safeDist = clamped;
                }
            }

            Vector3 candidate = playerPos + behindDir * safeDist;
            Vector3 probe = candidate + Vector3.up * 1.8f;
            RaycastHit[] groundHits = Physics.RaycastAll(probe, Vector3.down, 4.5f, ~0, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            float bestY = playerPos.y;
            bool foundGround = false;

            for (int i = 0; i < groundHits.Length; i++)
            {
                RaycastHit hit = groundHits[i];
                if (hit.collider == null || hit.transform.IsChildOf(transform)) continue;
                if (hit.collider.GetComponentInParent<MercenaryEnemy>() != null) continue;
                if (hit.normal.y < 0.55f) continue;

                if (hit.distance < bestDist)
                {
                    bestDist = hit.distance;
                    bestY = hit.point.y;
                    foundGround = true;
                }
            }

            candidate.y = foundGround ? bestY : playerPos.y;
            return candidate;
        }

        private void UpdateHitStun()
        {
            laserSight?.SetVisible(false);
            ActivePromptLabel = string.Empty;

            _cc.Move(new Vector3(0f, _verticalVelocity, 0f) * Time.deltaTime);

            int gunStyle = weaponController != null && weaponController.CurrentWeapon != null
                ? weaponController.CurrentWeapon.animatorWeaponStyle
                : 0;
            animatorBridge?.SetLocomotion(0f, false, false, gunStyle);

            _hitStunElapsed += Time.deltaTime;

            bool hasHitAnim = animatorBridge != null && animatorBridge.HasHitTrigger;
            float normTime = 0f;
            bool inHitState = hasHitAnim && animatorBridge.TryGetHitReactionNormalizedTime(out normTime);
            if (inHitState)
            {
                _hitStunEnteredAnim = true;
            }

            bool finished = false;
            if (_hitStunEnteredAnim)
            {
                if (!inHitState || normTime >= 0.99f)
                {
                    finished = true;
                }
            }
            else if (!hasHitAnim || _hitStunElapsed >= Mathf.Max(0.25f, hitReactionFallbackDuration))
            {
                finished = true;
            }

            if (_hitStunElapsed >= 4.0f)
            {
                finished = true;
            }

            if (finished)
            {
                animatorBridge?.ResetHitTrigger();
                animatorBridge?.SetStunned(false);
                health?.SetExternalInvulnerable(false);
                AimYaw = transform.eulerAngles.y;
                AimPitch = 0f;
                CurrentState = PlayerState.Locomotion;
            }
        }

        private void CleanupSpecialVisual()
        {
            if (_activeSpecialVisual != null)
            {
                Destroy(_activeSpecialVisual);
                _activeSpecialVisual = null;
            }
        }

        private IEnumerator PerformSpecialAbilityRoutine()
        {
            CurrentState = PlayerState.SpecialAction;
            _specialCooldownRemaining = characterProfile.specialCooldown;
            health?.SetExternalInvulnerable(true);
            weaponController?.CancelReload();
            weaponController?.CancelGrenadeThrow();
            weaponController?.CancelKnifeSlash();
            weaponController?.ShowKnifeVisual(false);
            laserSight?.SetVisible(false);

            CleanupSpecialVisual();
            Vector3 specialBaseScale = Vector3.one;
            if (characterProfile.specialEffectPrefab != null)
            {
                _activeSpecialVisual = Instantiate(characterProfile.specialEffectPrefab, transform);
                _activeSpecialVisual.name = "SpecialAbilityVisual";
                _activeSpecialVisual.transform.localPosition = new Vector3(0f, 1.30f, 1.45f);
                _activeSpecialVisual.transform.localRotation = Quaternion.identity;
                specialBaseScale = _activeSpecialVisual.transform.localScale;
                _activeSpecialVisual.transform.localScale = specialBaseScale * 0.15f;

                foreach (Collider col in _activeSpecialVisual.GetComponentsInChildren<Collider>(true))
                {
                    Destroy(col);
                }
                foreach (Rigidbody rb in _activeSpecialVisual.GetComponentsInChildren<Rigidbody>(true))
                {
                    Destroy(rb);
                }
            }

            MercenariesGameManager.Instance?.NotifyBanner($"{characterProfile.specialDisplayName}!", new Color(1f, 0.35f, 0.1f), 1.5f);
            animatorBridge?.TriggerGrabSlam();
            ProceduralAudioManager.Instance?.PlaySpecialAbility();
            cameraController?.AddShake(0.35f);

            float dashTime = 0.42f;
            float elapsed = 0f;
            float dashSpeed = characterProfile.specialDashDistance / dashTime;
            var hitSet = new System.Collections.Generic.HashSet<MercenaryEnemy>();

            while (elapsed < dashTime)
            {
                elapsed += Time.deltaTime;
                Vector3 step = transform.forward * (dashSpeed * Time.deltaTime);
                step.y = _verticalVelocity * Time.deltaTime;
                _cc.Move(step);

                if (_activeSpecialVisual != null)
                {
                    float popT = Mathf.Clamp01(elapsed / 0.12f);
                    float scaleMult = Mathf.Lerp(0.15f, 1.05f, popT * (2f - popT));
                    float wobble = Mathf.Sin(elapsed * 32f) * 6f;
                    _activeSpecialVisual.transform.localScale = specialBaseScale * scaleMult;
                    _activeSpecialVisual.transform.localRotation = Quaternion.Euler(0f, 0f, wobble);
                }

                Collider[] cols = Physics.OverlapSphere(transform.position + Vector3.up * 1.1f, characterProfile.specialRadius * 0.55f);
                foreach (var col in cols)
                {
                    var enemy = col.GetComponentInParent<MercenaryEnemy>();
                    if (enemy == null || enemy.IsDead || hitSet.Contains(enemy)) continue;
                    hitSet.Add(enemy);
                    enemy.ApplyMeleeFinisher(new DamageInfo
                    {
                        amount = characterProfile.specialDamage,
                        hitZone = HitZoneType.Torso,
                        hitPoint = enemy.CenterPosition,
                        hitDirection = transform.forward,
                        knockbackForce = 15f,
                        isMelee = true,
                        instantKillNonBoss = true,
                        bonusStylePoints = 500,
                        instigator = gameObject
                    }, (transform.forward + Vector3.up * 0.35f).normalized * 15f);
                }

                yield return null;
            }

            float recoverElapsed = 0f;
            const float recoverTime = 0.25f;
            while (recoverElapsed < recoverTime)
            {
                recoverElapsed += Time.deltaTime;
                if (_activeSpecialVisual != null)
                {
                    float shrinkT = Mathf.Clamp01(recoverElapsed / recoverTime);
                    _activeSpecialVisual.transform.localScale = specialBaseScale * Mathf.Lerp(1.05f, 0.05f, shrinkT);
                }
                yield return null;
            }

            CleanupSpecialVisual();
            animatorBridge?.ResetGrabSlamTrigger();
            health?.SetExternalInvulnerable(false);
            if (CurrentState != PlayerState.Dead)
            {
                CurrentState = PlayerState.Locomotion;
            }
        }

        private void UpdateSpecialCharge()
        {
            if (characterProfile == null || characterProfile.specialAbility == SpecialAbilityType.None)
            {
                SpecialChargeNormalized = 0f;
                return;
            }
            if (_specialCooldownRemaining > 0f)
            {
                _specialCooldownRemaining = Mathf.Max(0f, _specialCooldownRemaining - Time.deltaTime);
            }
            SpecialChargeNormalized = 1f - (_specialCooldownRemaining / Mathf.Max(1f, characterProfile.specialCooldown));
        }

        private void ApplyGravity()
        {
            if (_cc.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2.5f;
            }
            else
            {
                _verticalVelocity += gravity * Time.deltaTime;
            }
        }

        public void ApplyFlashDisorientation(float intensity = 1f, float duration = -1f, bool triggerFlashSpike = true)
        {
            if (CurrentState == PlayerState.Dead) return;
            if (cameraController == null)
            {
                cameraController = ResolveCameraController(allowAddMissing: false);
            }
            cameraController?.TriggerFlashDisorientation(intensity, duration, triggerFlashSpike);
        }

        public void SustainFlashDisorientation(float intensity, float minRemainingDuration = 2.4f, bool triggerEntrySpike = false)
        {
            if (CurrentState == PlayerState.Dead) return;
            if (cameraController == null)
            {
                cameraController = ResolveCameraController(allowAddMissing: false);
            }
            cameraController?.SustainFlashDisorientation(intensity, minRemainingDuration, triggerEntrySpike);
        }

        private void StopExplosionStunRoutine()
        {
            if (_explosionStunRoutine != null)
            {
                StopCoroutine(_explosionStunRoutine);
                _explosionStunRoutine = null;
            }
        }

        private IEnumerator PerformExplosionStunRoutine(DamageInfo info)
        {
            CurrentState = PlayerState.ExplosionStun;
            health?.SetExternalInvulnerable(true);

            Vector3 pushDir = info.hitDirection;
            pushDir.y = 0f;
            if (pushDir.sqrMagnitude < 0.001f)
            {
                pushDir = -transform.forward;
            }
            else
            {
                pushDir.Normalize();
                transform.rotation = Quaternion.LookRotation(-pushDir, Vector3.up);
            }

            float pushSpeed = Mathf.Clamp(info.knockbackForce * explosionKnockbackMultiplier, 3.2f, 6.8f);
            Vector3 horizontalVel = pushDir * pushSpeed;

            int gunStyle = weaponController != null && weaponController.CurrentWeapon != null
                ? weaponController.CurrentWeapon.animatorWeaponStyle
                : 0;

            animatorBridge?.ResetGetUpTrigger();
            animatorBridge?.SetLocomotion(0f, false, false, gunStyle);
            animatorBridge?.SetStunned(true);

            bool hasStunAnim = animatorBridge != null && animatorBridge.HasStunnedParam;
            bool enteredStunState = false;
            float elapsed = 0f;
            float groundHoldElapsed = 0f;
            float fallbackStun = Mathf.Max(0.4f, explosionStunFallbackDuration);
            float stunSafetyMax = Mathf.Max(fallbackStun + 2.0f, 4.0f);

            while (CurrentState == PlayerState.ExplosionStun)
            {
                yield return null;
                if (CurrentState != PlayerState.ExplosionStun) yield break;

                float dt = Time.deltaTime;
                elapsed += dt;

                Vector3 move = horizontalVel;
                move.y = _verticalVelocity;
                _cc.Move(move * dt);
                horizontalVel = Vector3.Lerp(horizontalVel, Vector3.zero, 6.2f * dt);

                animatorBridge?.SetLocomotion(0f, false, false, gunStyle);

                float normTime = 0f;
                bool inStunState = hasStunAnim && animatorBridge.TryGetStunnedNormalizedTime(out normTime);
                if (inStunState)
                {
                    enteredStunState = true;
                    if (normTime >= 0.96f)
                    {
                        groundHoldElapsed += dt;
                        if (groundHoldElapsed >= Mathf.Max(0f, explosionGroundPause))
                        {
                            break;
                        }
                    }
                }
                else if (enteredStunState)
                {
                    break;
                }
                else if (elapsed >= fallbackStun)
                {
                    break;
                }

                if (elapsed >= stunSafetyMax)
                {
                    break;
                }
            }

            if (CurrentState != PlayerState.ExplosionStun) yield break;

            CurrentState = PlayerState.GettingUp;
            gunStyle = weaponController != null && weaponController.CurrentWeapon != null
                ? weaponController.CurrentWeapon.animatorWeaponStyle
                : 0;
            animatorBridge?.SetLocomotion(0f, false, false, gunStyle);
            animatorBridge?.SetStunned(false);
            animatorBridge?.TriggerGetUp();

            bool hasGetUpAnim = animatorBridge != null && animatorBridge.HasGetUpTrigger;
            bool enteredGetUpState = false;
            float getUpElapsed = 0f;
            float fallbackGetUp = Mathf.Max(0.5f, gettingUpFallbackDuration);
            float getUpSafetyMax = Mathf.Max(fallbackGetUp + 2.0f, 4.2f);

            while (CurrentState == PlayerState.GettingUp)
            {
                yield return null;
                if (CurrentState != PlayerState.GettingUp) yield break;

                float dt = Time.deltaTime;
                getUpElapsed += dt;

                _cc.Move(new Vector3(0f, _verticalVelocity, 0f) * dt);
                animatorBridge?.SetLocomotion(0f, false, false, gunStyle);

                float getUpNorm = 0f;
                bool inGetUpState = hasGetUpAnim && animatorBridge.TryGetGettingUpNormalizedTime(out getUpNorm);
                if (inGetUpState)
                {
                    enteredGetUpState = true;
                    if (getUpNorm >= 0.88f)
                    {
                        break;
                    }
                }
                else if (enteredGetUpState)
                {
                    break;
                }
                else if (getUpElapsed >= fallbackGetUp)
                {
                    break;
                }

                if (getUpElapsed >= getUpSafetyMax)
                {
                    break;
                }
            }

            animatorBridge?.ResetGetUpTrigger();
            health?.SetExternalInvulnerable(false);
            _explosionStunRoutine = null;

            if (CurrentState != PlayerState.Dead)
            {
                AimYaw = transform.eulerAngles.y;
                AimPitch = 0f;
                CurrentState = PlayerState.Locomotion;
            }
        }

        public void EnterVictoryPose()
        {
            if (CurrentState == PlayerState.Dead || CurrentState == PlayerState.Victory) return;

            StopAllCoroutines();
            _explosionStunRoutine = null;
            CleanupSpecialVisual();
            CurrentState = PlayerState.Victory;

            health?.SetExternalInvulnerable(true);
            weaponController?.HideWeaponVisualForCutscene();
            laserSight?.SetVisible(false);
            ActivePromptLabel = string.Empty;
            IsThrowAiming = false;
            cameraController?.ClearFlashDisorientation();

            animatorBridge?.SetStunned(false);
            animatorBridge?.ResetHitTrigger();
            animatorBridge?.ResetGetUpTrigger();
            animatorBridge?.ResetGrabSlamTrigger();
            animatorBridge?.SetLocomotionImmediate(0f, false, false, 0);
            animatorBridge?.TriggerVictory();
        }

        private void HandleDamaged(DamageInfo info)
        {
            if (CurrentState == PlayerState.Dead || CurrentState == PlayerState.Victory || (health != null && health.IsDead)) return;
            if (CurrentState == PlayerState.ExplosionStun || CurrentState == PlayerState.GettingUp || CurrentState == PlayerState.HitStun) return;

            ProceduralAudioManager.Instance?.PlayPlayerHurt();
            cameraController?.AddShake(info.isExplosion ? 0.38f : 0.25f);
            weaponController?.CancelReload();
            weaponController?.CancelGrenadeThrow();
            weaponController?.CancelKnifeSlash();
            weaponController?.ShowKnifeVisual(false);
            laserSight?.SetVisible(false);
            ActivePromptLabel = string.Empty;
            IsThrowAiming = false;

            if (info.isExplosion)
            {
                StopExplosionStunRoutine();
                _explosionStunRoutine = StartCoroutine(PerformExplosionStunRoutine(info));
                return;
            }

            CurrentState = PlayerState.HitStun;
            _hitStunElapsed = 0f;
            _hitStunEnteredAnim = false;
            health?.SetExternalInvulnerable(true);

            int gunStyle = weaponController != null && weaponController.CurrentWeapon != null
                ? weaponController.CurrentWeapon.animatorWeaponStyle
                : 0;
            animatorBridge?.SetLocomotionImmediate(0f, false, false, gunStyle);
            animatorBridge?.ResetHitTrigger();
            animatorBridge?.TriggerHit();
        }

        private void HandleDied()
        {
            StopExplosionStunRoutine();
            CleanupSpecialVisual();
            health?.SetExternalInvulnerable(false);
            CurrentState = PlayerState.Dead;
            laserSight?.SetVisible(false);
            weaponController?.CancelReload();
            weaponController?.CancelGrenadeThrow();
            weaponController?.CancelKnifeSlash();
            weaponController?.ShowKnifeVisual(false);
            IsThrowAiming = false;
            animatorBridge?.SetStunned(false);
            animatorBridge?.ResetGetUpTrigger();
            animatorBridge?.TriggerDie();
            cameraController?.ClearFlashDisorientation();
            MercenariesGameManager.Instance?.OnPlayerDied();
        }
    }
}
