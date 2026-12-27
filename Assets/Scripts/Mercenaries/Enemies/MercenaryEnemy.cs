using System;
using System.Collections;
using SimpsonsMercenaries.Audio;
using SimpsonsMercenaries.Core;
using SimpsonsMercenaries.Data;
using SimpsonsMercenaries.Pickups;
using UnityEngine;
using UnityEngine.AI;

namespace SimpsonsMercenaries.Enemies
{
    /*Controlador de enemigos y animaciones */
    [RequireComponent(typeof(NavMeshAgent))]
    public class MercenaryEnemy : MonoBehaviour, IDamageable
    {
        public enum EnemyAIState
        {
            Idle,
            Chasing,
            WindupAttack,
            RecoverAttack,
            HitReaction,
            HeadStunned,
            KneeStunned,
            Grabbed,
            KnockedBack,
            Falling,
            GettingUp,
            Dead
        }

        [Header("Configuración")]
        public EnemyArchetypeData archetype;
        public LootPickup lootPickupPrefab;
        public WeaponData flashGrenadeData;
        public WeaponData handGrenadeData;

        [Header("Detección y Animación")]
        [Tooltip("0 = Persigue al jugador.")]
        public float detectionRange = 0f;
        [Range(0.1f, 0.85f)] public float attackImpactNormalizedTime = 0.35f;
        [Range(0.4f, 0.98f)] public float attackRecoverNormalizedTime = 0.78f;
        public float hitReactionCooldown = 0.85f;
        public float knockdownGroundPause = 0.35f;
        public float shotgunFloorStunPause = 1.35f;
        public float knockdownMinLaunchSpeed = 7.0f;
        public bool bindHitboxesToBonesAtRuntime = true;

        [Header("NPCs Riggeados")]
        public ZombieAnimatorBridge animatorBridge;
        public ZombieSkinController skinController;
        public ChainsawBossController chainsawBoss;

        [Header("Partes visuales de los rigs")]
        public Transform visualRoot;
        public Transform headVisual;
        public Transform torsoVisual;
        public Renderer statusHaloRenderer;
        public Renderer[] flashRenderers;

        public bool IsDead => _state == EnemyAIState.Dead;
        public bool IsMiniBoss => archetype != null && archetype.isMiniBoss;
        public EnemyAIState CurrentState => _state;
        public EnemyStunState StunState
        {
            get
            {
                if (_state == EnemyAIState.HeadStunned) return EnemyStunState.HeadStunned;
                if (_state == EnemyAIState.KneeStunned) return EnemyStunState.KneeStunned;
                return EnemyStunState.None;
            }
        }

        public Vector3 CenterPosition => headVisual != null
            ? Vector3.Lerp(transform.position, headVisual.position, 0.65f)
            : transform.position + Vector3.up * (IsMiniBoss ? 1.3f : 1.05f);
        public float HealthNormalized => _maxHealth > 0f ? Mathf.Clamp01(_currentHealth / _maxHealth) : 0f;
        public float CurrentHealth => _currentHealth;
        public float MaxHealth => _maxHealth;
        public NavMeshAgent Agent => _agent;
        public Transform PlayerTarget => _playerTarget;
        public string DisplayName => archetype != null && !string.IsNullOrWhiteSpace(archetype.displayName)
            ? archetype.displayName
            : gameObject.name;

        public static readonly System.Collections.Generic.List<MercenaryEnemy> ActiveMiniBosses = new System.Collections.Generic.List<MercenaryEnemy>();
        public static event Action<MercenaryEnemy> OnAnyEnemyDied;

        public event Action<MercenaryEnemy> OnEnemyDied;

        private bool UseRiggedAnimations => animatorBridge != null && animatorBridge.IsReady;

        private NavMeshAgent _agent;
        private Transform _playerTarget;
        private EnemyAIState _state = EnemyAIState.Chasing;
        private float _maxHealth = 280f;
        private float _currentHealth = 280f;
        private float _stateTimer;
        private float _stateElapsed;
        private float _groundHoldElapsed;
        private float _activeGroundPause;
        private float _nextHitReactionTime;
        private bool _attackHitDelivered;
        private bool _enteredAnimState;
        private bool _initialized;
        private bool _hasDedicatedHitboxes;
        private bool _hitboxesBoundToBones;

        public bool HasDedicatedHitboxes => _hasDedicatedHitboxes;
        private Vector3 _knockbackVelocity;
        private Vector3 _visualBaseLocalPos;
        private Quaternion _visualBaseLocalRot;
        private float _bobSeed;
        private float _damageFlashTimer;
        private Material _haloMat;
        private MaterialPropertyBlock _flashBlock;

        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorPropId = Shader.PropertyToID("_Color");

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _bobSeed = UnityEngine.Random.Range(0f, 100f);
            _flashBlock = new MaterialPropertyBlock();

            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.useGravity = false;
                rb.constraints = RigidbodyConstraints.FreezeRotation;
            }

            if (animatorBridge == null) animatorBridge = GetComponent<ZombieAnimatorBridge>();
            if (skinController == null) skinController = GetComponent<ZombieSkinController>();
            if (chainsawBoss == null) chainsawBoss = GetComponent<ChainsawBossController>();

            if (visualRoot == null)
            {
                Animator childAnim = GetComponentInChildren<Animator>(true);
                if (childAnim != null && childAnim.transform != transform)
                {
                    visualRoot = childAnim.transform;
                }
                else if (childAnim != null)
                {
                    visualRoot = transform;
                }
                else
                {
                    SkinnedMeshRenderer smr = GetComponentInChildren<SkinnedMeshRenderer>(true);
                    if (smr != null && smr.transform != transform)
                    {
                        visualRoot = smr.transform.parent != null && smr.transform.parent != transform
                            ? smr.transform.parent
                            : smr.transform;
                    }
                }
            }
        }

        private void OnEnable()
        {
            if (skinController != null)
            {
                skinController.OnSkinApplied -= HandleSkinApplied;
                skinController.OnSkinApplied += HandleSkinApplied;
            }
        }

        private void OnDisable()
        {
            ActiveMiniBosses.Remove(this);
            if (skinController != null)
            {
                skinController.OnSkinApplied -= HandleSkinApplied;
            }
        }

        private void HandleSkinApplied(int index, string skinName)
        {
            CacheFlashRenderers();
        }

        public void Initialize(EnemyArchetypeData data, Transform target)
        {
            _initialized = true;
            archetype = data;
            _playerTarget = target;

            _maxHealth = data != null ? data.maxHealth : 280f;
            _currentHealth = _maxHealth;

            if (_agent != null && data != null)
            {
                _agent.speed = data.moveSpeed;
                _agent.acceleration = data.chaseAcceleration;
                _agent.stoppingDistance = data.stoppingDistance;
                _agent.angularSpeed = 360f;
            }

            if (skinController != null)
            {
                skinController.InitializeForSpawn();
            }

            bool hasRiggedChild = GetComponentInChildren<SkinnedMeshRenderer>(true) != null
                || GetComponentInChildren<Animator>(true) != null;

            if (visualRoot == null && !hasRiggedChild)
            {
                BuildPlaceholderVisual(data);
            }
            else if (visualRoot == null && hasRiggedChild)
            {
                Animator anim = GetComponentInChildren<Animator>(true);
                visualRoot = anim != null && anim.transform != transform ? anim.transform : transform;
            }

            BindChildHitboxes();

            if (visualRoot != null && visualRoot != transform)
            {
                _visualBaseLocalPos = visualRoot.localPosition;
                _visualBaseLocalRot = visualRoot.localRotation;
            }

            CacheFlashRenderers();
            UpdateStatusHalo(false, Color.clear);

            animatorBridge?.ClearAllStatusFlags();
            animatorBridge?.ResetAttackTrigger();
            animatorBridge?.ResetHitTrigger();
            animatorBridge?.ResetStandUpTrigger();
            animatorBridge?.SetMoveSpeedImmediate(0f);
            animatorBridge?.SetMoveAnimSpeed(1f);
            animatorBridge?.SetAttackSpeed(1f);

            _state = detectionRange > 0f ? EnemyAIState.Idle : EnemyAIState.Chasing;
            _stateElapsed = 0f;

            chainsawBoss?.InitializeBoss(this);

            if (IsMiniBoss && !IsDead && !ActiveMiniBosses.Contains(this))
            {
                ActiveMiniBosses.Add(this);
            }
        }

        private void Start()
        {
            if (_playerTarget == null)
            {
                var p = FindFirstObjectByType<SimpsonsMercenaries.Player.RE4PlayerController>();
                if (p != null) _playerTarget = p.transform;
            }

            if (!_initialized)
            {
                Initialize(archetype, _playerTarget);
            }
        }

        private void BindChildHitboxes()
        {
            _hasDedicatedHitboxes = false;
            EnemyHitbox[] hitboxes = GetComponentsInChildren<EnemyHitbox>(true);

            Transform headBone = bindHitboxesToBonesAtRuntime
                ? (FindBoneRecursive(transform, "mixamorig:Head") ?? FindBoneRecursive(transform, "Head"))
                : null;
            Transform spineBone = bindHitboxesToBonesAtRuntime
                ? (FindBoneRecursive(transform, "mixamorig:Spine1")
                   ?? FindBoneRecursive(transform, "mixamorig:Spine")
                   ?? FindBoneRecursive(transform, "Spine_2")
                   ?? FindBoneRecursive(transform, "Spine_1"))
                : null;

            for (int i = 0; i < hitboxes.Length; i++)
            {
                EnemyHitbox hb = hitboxes[i];
                if (hb == null) continue;
                _hasDedicatedHitboxes = true;
                hb.enemy = this;

                if (hb.zoneType == HitZoneType.Head)
                {
                    if (headVisual == null) headVisual = hb.transform;
                    if (!_hitboxesBoundToBones && headBone != null && hb.transform.parent == transform)
                    {
                        hb.transform.SetParent(headBone, true);
                    }
                }
                else if (hb.zoneType == HitZoneType.Torso)
                {
                    if (torsoVisual == null) torsoVisual = hb.transform;
                    if (!_hitboxesBoundToBones && spineBone != null && hb.transform.parent == transform)
                    {
                        hb.transform.SetParent(spineBone, true);
                    }
                }
            }

            if (headBone != null || spineBone != null)
            {
                _hitboxesBoundToBones = true;
            }
        }

        private static Transform FindBoneRecursive(Transform root, string targetName)
        {
            if (root == null || string.IsNullOrEmpty(targetName)) return null;
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindBoneRecursive(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        private void Update()
        {
            if (IsDead) return;
            if (MercenariesGameManager.Instance != null && !MercenariesGameManager.Instance.IsGameplayActive)
            {
                if (MercenariesGameManager.Instance.IsMatchEndingOrEnded)
                {
                    ForceIdleForMatchEnd();
                }
                else
                {
                    if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
                    {
                        _agent.isStopped = true;
                    }
                    animatorBridge?.SetMoveSpeed(0f);
                    chainsawBoss?.OnGameplayPaused();
                }
                return;
            }

            UpdateDamageFlash();

            switch (_state)
            {
                case EnemyAIState.Idle:
                    UpdateIdle();
                    break;
                case EnemyAIState.Chasing:
                    UpdateChasing();
                    break;
                case EnemyAIState.WindupAttack:
                    UpdateWindup();
                    break;
                case EnemyAIState.RecoverAttack:
                    UpdateRecover();
                    break;
                case EnemyAIState.HitReaction:
                    UpdateHitReaction();
                    break;
                case EnemyAIState.HeadStunned:
                case EnemyAIState.KneeStunned:
                    UpdateStunned();
                    break;
                case EnemyAIState.Grabbed:
                    animatorBridge?.SetMoveSpeed(0f);
                    break;
                case EnemyAIState.KnockedBack:
                case EnemyAIState.Falling:
                    UpdateKnockedBack();
                    break;
                case EnemyAIState.GettingUp:
                    UpdateGettingUp();
                    break;
            }
        }

        public void ForceIdleForMatchEnd()
        {
            if (IsDead) return;

            _knockbackVelocity = Vector3.zero;
            UpdateStatusHalo(false, Color.clear);

            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.isStopped = true;
                if (_agent.hasPath)
                {
                    _agent.ResetPath();
                }
            }

            chainsawBoss?.OnGameplayPaused();

            if (_state != EnemyAIState.Idle)
            {
                _state = EnemyAIState.Idle;
                animatorBridge?.CrossFadeToIdle(0.15f);
            }
            else
            {
                animatorBridge?.SetMoveSpeed(0f);
            }
        }

        private void UpdateIdle()
        {
            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.isStopped = true;
            }
            animatorBridge?.SetMoveSpeed(0f);

            if (_playerTarget == null) return;

            if (detectionRange <= 0f)
            {
                _state = EnemyAIState.Chasing;
                return;
            }

            float dist = Vector3.Distance(transform.position, _playerTarget.position);
            if (dist <= detectionRange)
            {
                _state = EnemyAIState.Chasing;
            }
        }

        private void UpdateChasing()
        {
            if (_playerTarget == null)
            {
                animatorBridge?.SetMoveSpeed(0f);
                return;
            }

            if (chainsawBoss != null && chainsawBoss.enabled)
            {
                if (chainsawBoss.UpdateBossChase(_playerTarget, Time.deltaTime))
                {
                    BeginAttack();
                }
                return;
            }

            float attackRange = archetype != null ? archetype.attackRange : 2.0f;
            float maxSpeed = archetype != null ? archetype.moveSpeed : 3.2f;
            Vector3 toPlayer = _playerTarget.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;

            float currentMoveNorm = 0f;
            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.isStopped = false;
                _agent.SetDestination(_playerTarget.position);
                currentMoveNorm = maxSpeed > 0.05f ? Mathf.Clamp01(_agent.velocity.magnitude / maxSpeed) : 0f;
                if (dist > attackRange && currentMoveNorm < 0.25f)
                {
                    currentMoveNorm = 0.65f;
                }
            }
            else if (dist > 0.1f)
            {
                Vector3 nextPos = transform.position + toPlayer.normalized * (maxSpeed * Time.deltaTime);
                nextPos = SnapToGroundIfHit(nextPos);
                transform.position = nextPos;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toPlayer.normalized), 8f * Time.deltaTime);
                currentMoveNorm = 1f;
            }

            if (UseRiggedAnimations)
            {
                animatorBridge.SetMoveSpeed(currentMoveNorm);
            }
            else if (visualRoot != null)
            {
                // Walking wobble for readable locomotion on placeholder rigs
                float bob = Mathf.Sin((Time.time * 9f) + _bobSeed) * 0.055f;
                float tilt = Mathf.Cos((Time.time * 4.5f) + _bobSeed) * 4.5f;
                visualRoot.localPosition = _visualBaseLocalPos + new Vector3(0f, Mathf.Abs(bob), 0f);
                visualRoot.localRotation = _visualBaseLocalRot * Quaternion.Euler(4f, 0f, tilt);
            }

            if (dist <= attackRange)
            {
                BeginAttack();
            }
        }

        private void BeginAttack()
        {
            _state = EnemyAIState.WindupAttack;
            _stateTimer = archetype != null ? archetype.attackWindup : 0.52f;
            _stateElapsed = 0f;
            _attackHitDelivered = false;
            _enteredAnimState = false;

            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.isStopped = true;
            }

            if (UseRiggedAnimations && animatorBridge.HasAttackTrigger)
            {
                animatorBridge.SetMoveSpeedImmediate(0f);
                chainsawBoss?.OnBossBeginAttack();
                animatorBridge.TriggerAttack();
            }
            else
            {
                chainsawBoss?.OnBossBeginAttack();
                UpdateStatusHalo(true, new Color(1f, 0.15f, 0.1f, 0.9f));
            }
        }

        private void UpdateWindup()
        {
            _stateElapsed += Time.deltaTime;

            if (_playerTarget != null && !_attackHitDelivered)
            {
                Vector3 toPlayer = _playerTarget.position - transform.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toPlayer.normalized), 12f * Time.deltaTime);
                }
            }

            if (UseRiggedAnimations && animatorBridge.HasAttackTrigger)
            {
                animatorBridge.SetMoveSpeed(0f);

                float normTime = 0f;
                bool inAttack = animatorBridge.TryGetAttackNormalizedTime(out normTime);
                if (inAttack && !_enteredAnimState && (normTime < 0.35f || _stateElapsed >= 0.15f))
                {
                    _enteredAnimState = true;
                }

                if (chainsawBoss != null && chainsawBoss.enabled)
                {
                    chainsawBoss.UpdateBossAttackWindup(_playerTarget, inAttack, _enteredAnimState, normTime, _stateElapsed, Time.deltaTime, ref _attackHitDelivered);
                }

                if (_enteredAnimState)
                {
                    if (!_attackHitDelivered && (!inAttack || normTime >= attackImpactNormalizedTime))
                    {
                        _attackHitDelivered = true;
                        ExecuteAttackStrike();
                    }

                    if (!inAttack || normTime >= attackRecoverNormalizedTime)
                    {
                        _state = EnemyAIState.RecoverAttack;
                        _stateTimer = chainsawBoss != null && chainsawBoss.enabled
                            ? chainsawBoss.GetAttackRecoveryDuration()
                            : Mathf.Min(0.45f, archetype != null ? archetype.attackCooldown * 0.35f : 0.4f);
                        chainsawBoss?.OnBossAttackFinished();
                    }
                }
                else
                {
                    if (!_attackHitDelivered && _stateElapsed >= _stateTimer)
                    {
                        _attackHitDelivered = true;
                        ExecuteAttackStrike();
                    }
                    if (_stateElapsed >= Mathf.Max(_stateTimer + 0.55f, 1.35f))
                    {
                        _state = EnemyAIState.RecoverAttack;
                        _stateTimer = chainsawBoss != null && chainsawBoss.enabled
                            ? chainsawBoss.GetAttackRecoveryDuration()
                            : 0.45f;
                        chainsawBoss?.OnBossAttackFinished();
                    }
                }
                return;
            }

            // Placeholder windup telegraph
            if (visualRoot != null)
            {
                visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, _visualBaseLocalRot * Quaternion.Euler(-18f, 0f, 0f), 10f * Time.deltaTime);
            }

            _stateTimer -= Time.deltaTime;
            if (_stateTimer <= 0f)
            {
                ExecuteAttackStrike();
                _state = EnemyAIState.RecoverAttack;
                _stateTimer = archetype != null ? archetype.attackCooldown : 1.3f;
                UpdateStatusHalo(false, Color.clear);
            }
        }

        private void ExecuteAttackStrike()
        {
            if (chainsawBoss != null && chainsawBoss.enabled)
            {
                chainsawBoss.ExecuteChainsawCleave(_playerTarget);
                return;
            }

            if (!UseRiggedAnimations && visualRoot != null)
            {
                visualRoot.localRotation = _visualBaseLocalRot * Quaternion.Euler(22f, 0f, 0f);
            }

            if (_playerTarget == null) return;
            float range = (archetype != null ? archetype.attackRange : 2.0f) + 0.55f;
            float dist = Vector3.Distance(transform.position, _playerTarget.position);
            if (dist <= range)
            {
                var playerDmg = _playerTarget.GetComponent<IDamageable>();
                if (playerDmg != null && !playerDmg.IsDead)
                {
                    playerDmg.TakeDamage(new DamageInfo
                    {
                        amount = archetype != null ? archetype.attackDamage : 150f,
                        hitZone = HitZoneType.Torso,
                        hitPoint = _playerTarget.position + Vector3.up * 1.1f,
                        hitDirection = (_playerTarget.position - transform.position).normalized,
                        instigator = gameObject
                    });
                }
            }
        }

        private void UpdateRecover()
        {
            if (UseRiggedAnimations)
            {
                animatorBridge.SetMoveSpeed(0f);
            }
            else if (visualRoot != null)
            {
                visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, _visualBaseLocalRot, 8f * Time.deltaTime);
            }

            _stateTimer -= Time.deltaTime;
            if (_stateTimer <= 0f)
            {
                _state = EnemyAIState.Chasing;
            }
        }

        private void UpdateHitReaction()
        {
            float dt = Time.deltaTime;
            _stateElapsed += dt;

            if (_knockbackVelocity.sqrMagnitude > 0.01f)
            {
                if (_agent != null && _agent.enabled)
                {
                    _agent.enabled = false;
                }
                Vector3 step = _knockbackVelocity * dt;
                if (!IsKnockbackBlocked(step))
                {
                    transform.position = SnapToGroundIfHit(transform.position + step);
                }
                else
                {
                    _knockbackVelocity = Vector3.zero;
                }
                _knockbackVelocity = Vector3.Lerp(_knockbackVelocity, Vector3.zero, 7.5f * dt);
                _knockbackVelocity.y = 0f;
            }
            else if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.isStopped = true;
            }

            animatorBridge?.SetMoveSpeed(0f);

            bool isBossReaction = chainsawBoss != null && chainsawBoss.enabled;
            float exitNorm = isBossReaction ? 0.86f : 0.58f;
            float maxTimeout = isBossReaction ? 1.45f : 0.55f;

            if (UseRiggedAnimations && animatorBridge.HasHitTrigger)
            {
                float normTime = 0f;
                bool inHit = animatorBridge.TryGetReactionHitNormalizedTime(out normTime);
                if (inHit) _enteredAnimState = true;

                if ((_enteredAnimState && (!inHit || normTime >= exitNorm)) || _stateElapsed >= maxTimeout)
                {
                    FinishRecoveryToChase();
                }
                return;
            }

            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                FinishRecoveryToChase();
            }
        }

        private void UpdateStunned()
        {
            float dt = Time.deltaTime;
            if (_knockbackVelocity.sqrMagnitude > 0.01f)
            {
                if (_agent != null && _agent.enabled)
                {
                    _agent.enabled = false;
                }
                Vector3 step = _knockbackVelocity * dt;
                if (!IsKnockbackBlocked(step))
                {
                    transform.position = SnapToGroundIfHit(transform.position + step);
                }
                else
                {
                    _knockbackVelocity = Vector3.zero;
                }
                _knockbackVelocity = Vector3.Lerp(_knockbackVelocity, Vector3.zero, 7.5f * dt);
                _knockbackVelocity.y = 0f;
            }
            else if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.isStopped = true;
            }

            if (UseRiggedAnimations)
            {
                animatorBridge.SetMoveSpeed(0f);
            }
            else if (visualRoot != null)
            {
                // Placeholder stun posture so the player spots melee openings
                if (_state == EnemyAIState.HeadStunned)
                {
                    float sway = Mathf.Sin(Time.time * 12f) * 8f;
                    visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, _visualBaseLocalPos, 10f * dt);
                    visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, _visualBaseLocalRot * Quaternion.Euler(-22f, sway, sway * 0.5f), 10f * dt);
                }
                else // KneeStunned
                {
                    visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, _visualBaseLocalPos + new Vector3(0f, -0.38f, 0f), 10f * dt);
                    visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, _visualBaseLocalRot * Quaternion.Euler(28f, 0f, 0f), 10f * dt);
                }
            }

            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                UpdateStatusHalo(false, Color.clear);
                FinishRecoveryToChase();
            }
        }

        private void UpdateKnockedBack()
        {
            float dt = Time.deltaTime;
            _stateElapsed += dt;

            if (_knockbackVelocity.sqrMagnitude > 0.01f)
            {
                Vector3 step = _knockbackVelocity * dt;
                if (!IsKnockbackBlocked(step))
                {
                    Vector3 nextPos = transform.position + step;
                    transform.position = SnapToGroundIfHit(nextPos);
                }
                else
                {
                    _knockbackVelocity = Vector3.zero;
                }
                _knockbackVelocity = Vector3.Lerp(_knockbackVelocity, Vector3.zero, 6.5f * dt);
                _knockbackVelocity.y = 0f;
            }

            if (UseRiggedAnimations && (animatorBridge.HasKnockedDownParam || animatorBridge.HasFallingParam))
            {
                animatorBridge.SetMoveSpeed(0f);

                float normTime = 0f;
                bool inKnockdown = animatorBridge.TryGetKnockdownNormalizedTime(out normTime);
                if (inKnockdown)
                {
                    _enteredAnimState = true;
                    if (normTime >= 0.94f)
                    {
                        _groundHoldElapsed += dt;
                        if (_groundHoldElapsed >= Mathf.Max(0f, _activeGroundPause))
                        {
                            BeginGettingUp();
                        }
                    }
                }
                else if (_enteredAnimState || _stateElapsed >= 1.75f)
                {
                    BeginGettingUp();
                }
                return;
            }

            if (visualRoot != null)
            {
                visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, _visualBaseLocalRot * Quaternion.Euler(-65f, 0f, 0f), 12f * dt);
            }

            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                FinishRecoveryToChase();
            }
        }

        private void BeginGettingUp()
        {
            bool wasOnBack = _state == EnemyAIState.KnockedBack;
            _state = EnemyAIState.GettingUp;
            _stateElapsed = 0f;
            _enteredAnimState = false;
            _knockbackVelocity = Vector3.zero;

            if (UseRiggedAnimations && (animatorBridge.HasStandUpTrigger || animatorBridge.HasStandUpBackTrigger))
            {
                animatorBridge.ClearAllStatusFlags();
                if (wasOnBack && animatorBridge.HasStandUpBackTrigger)
                {
                    animatorBridge.TriggerStandUpBack();
                }
                else
                {
                    animatorBridge.TriggerStandUp();
                }
            }
            else
            {
                FinishRecoveryToChase();
            }
        }

        private void UpdateGettingUp()
        {
            _stateElapsed += Time.deltaTime;
            animatorBridge?.SetMoveSpeed(0f);

            if (UseRiggedAnimations && (animatorBridge.HasStandUpTrigger || animatorBridge.HasStandUpBackTrigger))
            {
                float normTime = 0f;
                bool inStandUp = animatorBridge.TryGetStandUpNormalizedTime(out normTime);
                if (inStandUp)
                {
                    _enteredAnimState = true;
                    if (normTime >= 0.86f)
                    {
                        FinishRecoveryToChase();
                    }
                }
                else if (_enteredAnimState && _stateElapsed >= 0.25f)
                {
                    FinishRecoveryToChase();
                }
                else if (_stateElapsed >= 3.6f)
                {
                    FinishRecoveryToChase();
                }
                return;
            }

            FinishRecoveryToChase();
        }

        private void FinishRecoveryToChase()
        {
            animatorBridge?.ClearAllStatusFlags();
            animatorBridge?.ResetStandUpTrigger();

            if (_agent != null)
            {
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                {
                    transform.position = hit.position;
                }
                _agent.enabled = true;
            }

            if (!UseRiggedAnimations && visualRoot != null)
            {
                visualRoot.localPosition = _visualBaseLocalPos;
                visualRoot.localRotation = _visualBaseLocalRot;
            }

            _state = EnemyAIState.Chasing;
        }

        public void TakeDamage(DamageInfo info)
        {
            if (IsDead) return;

            if (info.isBurn)
            {
                _damageFlashTimer = 0.12f;
                SetFlashTint(new Color(1f, 0.48f, 0.12f));
                if (_state == EnemyAIState.Idle)
                {
                    _state = EnemyAIState.Chasing;
                }

                _currentHealth -= Mathf.Max(0f, info.amount);
                if (_currentHealth <= 0f)
                {
                    Die(info);
                }
                return;
            }

            _damageFlashTimer = 0.14f;
            SetFlashTint(new Color(1f, 0.35f, 0.25f));

            // Taking any hit wakes up an idling zombie immediately
            if (_state == EnemyAIState.Idle)
            {
                _state = EnemyAIState.Chasing;
            }

            bool isBoss = IsMiniBoss;
            bool immuneInstant = archetype != null && archetype.immuneToInstantKillMelee;

            // Flashbang instant head-stun (Zombie Dizzy)!
            if (info.isFlash)
            {
                if (_state != EnemyAIState.Grabbed && _state != EnemyAIState.KnockedBack && _state != EnemyAIState.Falling && _state != EnemyAIState.GettingUp)
                {
                    float flashStunDur = isBoss ? 2.0f : (archetype != null ? archetype.stunDuration : 3.6f) * 1.25f;
                    EnterStun(EnemyStunState.HeadStunned, flashStunDur);
                }
                return;
            }

            if (info.instantKillNonBoss && !isBoss && !immuneInstant)
            {
                _currentHealth = 0f;
            }
            else
            {
                _currentHealth -= Mathf.Max(0f, info.amount);
            }

            if (_currentHealth <= 0f)
            {
                Die(info);
                return;
            }

            // While held in a player melee grab (e.g. Suplex), stay in Grabbed until ApplyMeleeFinisher releases/throws
            if (_state == EnemyAIState.Grabbed)
            {
                return;
            }

            // Chainsaw Boss poise / super-armor & heavy stagger handling
            if (chainsawBoss != null && chainsawBoss.enabled)
            {
                if (chainsawBoss.HandleBossDamageReaction(info, out bool enterKickStun, out float kickStunDuration, out Vector3 shoveVel))
                {
                    if (enterKickStun)
                    {
                        _knockbackVelocity = shoveVel;
                        EnterStun(EnemyStunState.HeadStunned, kickStunDuration);
                    }
                    else
                    {
                        TriggerBossStaggerReaction(shoveVel);
                    }
                }
                return;
            }

            bool isShotgunKnockdown = info.knocksDown || info.weaponCategory == WeaponCategory.Shotgun;
            bool isExplosionKnockdown = info.isExplosion && info.knockbackForce > 2f;
            float resist = archetype != null ? Mathf.Clamp01(archetype.knockbackResistance) : 0f;
            bool canFloorKnockdown = (isShotgunKnockdown || isExplosionKnockdown) && resist < 0.85f;
            float floorPause = info.floorStunDuration > 0f
                ? info.floorStunDuration
                : (isShotgunKnockdown ? shotgunFloorStunPause : knockdownGroundPause);

            // If getting back up and blasted again by a shotgun/explosion, knock right back down onto the floor
            if (_state == EnemyAIState.GettingUp)
            {
                if (canFloorKnockdown)
                {
                    Vector3 knockDir = GetFlatKnockbackDirection(info);
                    float launchSpeed = isShotgunKnockdown
                        ? Mathf.Max(info.knockbackForce, knockdownMinLaunchSpeed)
                        : info.knockbackForce;
                    ApplyKnockback(knockDir * launchSpeed, 0f, info.instigator, 0, useFallAnimation: false, groundPauseOverride: floorPause);
                }
                return;
            }

            // Do not override an active knockdown/fall with standing stuns or flinches;
            // another shotgun blast keeps the zombie stunned on the floor longer
            if (_state == EnemyAIState.KnockedBack || _state == EnemyAIState.Falling)
            {
                if (canFloorKnockdown)
                {
                    _groundHoldElapsed = 0f;
                    _activeGroundPause = Mathf.Max(_activeGroundPause, floorPause);
                    Vector3 shoveDir = GetFlatKnockbackDirection(info);
                    _knockbackVelocity = shoveDir * (Mathf.Clamp(info.knockbackForce, 2.5f, 4.5f) * (1f - resist));
                }
                return;
            }

            // Shotgun / heavy blast knockdown sends the zombie flying onto the floor (Stunned -> Stand Up Back)
            if (canFloorKnockdown)
            {
                Vector3 knockDir = GetFlatKnockbackDirection(info);
                float launchSpeed = isShotgunKnockdown
                    ? Mathf.Max(info.knockbackForce, knockdownMinLaunchSpeed)
                    : info.knockbackForce;
                ApplyKnockback(knockDir * launchSpeed, 0f, info.instigator, 0, useFallAnimation: false, groundPauseOverride: floorPause);
                return;
            }

            // Trigger Head Stun (Dizzy) or Knee Stun (Kneeling) for RE4 contextual melee!
            float stunDur = archetype != null ? archetype.stunDuration : 3.6f;
            if (isBoss) stunDur *= 0.6f;

            if (info.hitZone == HitZoneType.Head && UnityEngine.Random.value <= info.headStunChance * (isBoss ? 0.45f : 1f))
            {
                EnterStun(EnemyStunState.HeadStunned, stunDur);
            }
            else if (info.hitZone == HitZoneType.Legs && UnityEngine.Random.value <= info.legStunChance * (isBoss ? 0.35f : 1f))
            {
                EnterStun(EnemyStunState.KneeStunned, stunDur);
            }
            else if (UseRiggedAnimations && animatorBridge.HasHitTrigger &&
                     _state != EnemyAIState.HeadStunned && _state != EnemyAIState.KneeStunned &&
                     Time.time >= _nextHitReactionTime)
            {
                _nextHitReactionTime = Time.time + hitReactionCooldown;
                _state = EnemyAIState.HitReaction;
                _stateTimer = 0.42f;
                _stateElapsed = 0f;
                _enteredAnimState = false;
                if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
                {
                    _agent.isStopped = true;
                }
                animatorBridge.ResetAttackTrigger();
                animatorBridge.TriggerHit();
            }
        }

        public void BeginMeleeGrab()
        {
            if (IsDead) return;

            _state = EnemyAIState.Grabbed;
            _stateElapsed = 0f;
            _knockbackVelocity = Vector3.zero;
            UpdateStatusHalo(false, Color.clear);

            if (_agent != null && _agent.enabled)
            {
                _agent.enabled = false;
            }

            if (UseRiggedAnimations)
            {
                animatorBridge.ResetAttackTrigger();
                animatorBridge.ResetHitTrigger();
                animatorBridge.ResetStandUpTrigger();
                animatorBridge.SetMoveSpeedImmediate(0f);
            }
        }

        public void SetMeleeGrabPose(Vector3 worldPos, Quaternion worldRot, bool startFallAnimation = false)
        {
            if (IsDead) return;

            transform.position = worldPos;
            transform.rotation = worldRot;

            if (startFallAnimation && UseRiggedAnimations)
            {
                animatorBridge.ResetAttackTrigger();
                animatorBridge.ResetHitTrigger();
                animatorBridge.ResetStandUpTrigger();
                animatorBridge.SetMoveSpeedImmediate(0f);
                animatorBridge.SetStatusFlags(dizzy: false, kneeling: false, knockedDown: false, falling: true);
            }
        }

        public void CancelMeleeGrab()
        {
            if (IsDead || _state != EnemyAIState.Grabbed) return;
            FinishRecoveryToChase();
        }

        public void ApplyMeleeFinisher(DamageInfo info, Vector3 launchVelocity, bool useFallAnimation = false)
        {
            if (IsDead) return;
            TakeDamage(info);
            if (!IsDead)
            {
                ApplyKnockback(launchVelocity, 0f, info.instigator, 0, useFallAnimation);
            }
        }

        public void ApplyKnockback(Vector3 velocity, float extraDamage, GameObject instigator, int bonusPoints = 0, bool useFallAnimation = false, float groundPauseOverride = -1f)
        {
            if (IsDead) return;

            if (extraDamage > 0f)
            {
                TakeDamage(new DamageInfo
                {
                    amount = extraDamage,
                    hitZone = HitZoneType.Torso,
                    hitPoint = CenterPosition,
                    hitDirection = velocity.normalized,
                    isMelee = true,
                    bonusStylePoints = bonusPoints,
                    instigator = instigator
                });
                if (IsDead) return;
            }

            // Chainsaw Boss without floor-knockdown animations reels back into Reaction Hit with a controlled shove
            if (chainsawBoss != null && chainsawBoss.enabled)
            {
                velocity.y = 0f;
                float speed = Mathf.Clamp(velocity.magnitude * 0.45f, 2.2f, 5.8f);
                Vector3 shove = velocity.sqrMagnitude > 0.01f ? velocity.normalized * speed : -transform.forward * speed;
                TriggerBossStaggerReaction(shove);
                return;
            }

            float resist = archetype != null ? Mathf.Clamp01(archetype.knockbackResistance) : 0f;
            velocity.y = 0f;
            _knockbackVelocity = velocity * (1f - resist);
            if (_knockbackVelocity.sqrMagnitude < 0.5f) return;

            if (_agent != null && _agent.enabled)
            {
                _agent.enabled = false;
            }

            // Face toward the incoming force so backward knockdown (Zombie Stunned) sends the zombie back cleanly
            Vector3 flatVel = _knockbackVelocity;
            flatVel.y = 0f;
            if (flatVel.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(-flatVel.normalized, Vector3.up);
            }

            UpdateStatusHalo(false, Color.clear);
            _activeGroundPause = groundPauseOverride >= 0f ? groundPauseOverride : Mathf.Max(0f, knockdownGroundPause);
            _state = useFallAnimation ? EnemyAIState.Falling : EnemyAIState.KnockedBack;
            _stateTimer = 0.72f + _activeGroundPause;
            _stateElapsed = 0f;
            _groundHoldElapsed = 0f;
            _enteredAnimState = false;

            if (UseRiggedAnimations)
            {
                animatorBridge.ResetAttackTrigger();
                animatorBridge.ResetHitTrigger();
                animatorBridge.ResetStandUpTrigger();
                animatorBridge.SetMoveSpeedImmediate(0f);
                animatorBridge.SetStatusFlags(
                    dizzy: false,
                    kneeling: false,
                    knockedDown: !useFallAnimation,
                    falling: useFallAnimation);
            }
        }

        private Vector3 GetFlatKnockbackDirection(DamageInfo info)
        {
            Vector3 dir = info.hitDirection;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f && info.instigator != null)
            {
                dir = transform.position - info.instigator.transform.position;
                dir.y = 0f;
            }
            if (dir.sqrMagnitude < 0.0001f)
            {
                dir = -transform.forward;
                dir.y = 0f;
            }
            return dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.back;
        }

        private bool IsKnockbackBlocked(Vector3 step)
        {
            float dist = step.magnitude;
            if (dist <= 0.0001f) return false;

            Vector3 origin = transform.position + Vector3.up * 0.9f;
            RaycastHit[] hits = Physics.SphereCastAll(origin, 0.34f, step / dist, dist + 0.12f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null || hit.transform.IsChildOf(transform)) continue;
                if (hit.collider.GetComponentInParent<MercenaryEnemy>() != null) continue;
                if (hit.collider.GetComponentInParent<SimpsonsMercenaries.Player.RE4PlayerController>() != null) continue;
                if (hit.normal.y > 0.65f) continue;
                return true;
            }
            return false;
        }

        private void TriggerBossStaggerReaction(Vector3 shoveVelocity)
        {
            if (IsDead) return;

            shoveVelocity.y = 0f;
            _knockbackVelocity = shoveVelocity;
            _state = EnemyAIState.HitReaction;
            _stateTimer = 0.85f;
            _stateElapsed = 0f;
            _enteredAnimState = false;
            UpdateStatusHalo(false, Color.clear);

            chainsawBoss?.OnBossStaggered();

            if (_knockbackVelocity.sqrMagnitude > 0.1f)
            {
                if (_agent != null && _agent.enabled)
                {
                    _agent.enabled = false;
                }
            }
            else if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.isStopped = true;
            }

            if (UseRiggedAnimations)
            {
                animatorBridge.ClearAllStatusFlags();
                animatorBridge.ResetAttackTrigger();
                animatorBridge.ResetHitTrigger();
                animatorBridge.SetMoveSpeedImmediate(0f);
                if (animatorBridge.HasHitTrigger)
                {
                    animatorBridge.TriggerHit();
                }
            }
        }

        private void EnterStun(EnemyStunState stunType, float duration)
        {
            bool isKnee = stunType == EnemyStunState.KneeStunned;
            _state = isKnee ? EnemyAIState.KneeStunned : EnemyAIState.HeadStunned;
            _stateTimer = duration;
            _stateElapsed = 0f;

            chainsawBoss?.OnBossStaggered();

            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.isStopped = true;
            }

            if (UseRiggedAnimations)
            {
                animatorBridge.ResetAttackTrigger();
                animatorBridge.ResetHitTrigger();
                animatorBridge.SetMoveSpeedImmediate(0f);
                animatorBridge.SetStatusFlags(
                    dizzy: !isKnee,
                    kneeling: isKnee,
                    knockedDown: false,
                    falling: false);
            }

            Color haloColor = isKnee
                ? new Color(0.2f, 0.92f, 1f, 0.95f)   // Cyan -> SUPLEX!
                : new Color(1f, 0.75f, 0.1f, 0.95f);  // Gold/Orange -> KICK!
            UpdateStatusHalo(true, haloColor);
        }

        private void Die(DamageInfo killingBlow)
        {
            _state = EnemyAIState.Dead;
            ActiveMiniBosses.Remove(this);
            UpdateStatusHalo(false, Color.clear);
            RestoreOriginalColors();
            chainsawBoss?.OnBossDied();

            if (_agent != null && _agent.enabled)
            {
                _agent.enabled = false;
            }

            // Disable hitboxes immediately so dead bodies don't soak bullets
            foreach (var col in GetComponentsInChildren<Collider>(true))
            {
                col.enabled = false;
            }

            int baseScore = archetype != null ? archetype.baseScore : 300;
            bool wasHeadshot = killingBlow.hitZone == HitZoneType.Head && !killingBlow.isMelee && !killingBlow.isKnife && !killingBlow.isExplosion && !killingBlow.isBurn;
            MercenariesGameManager.Instance?.RegisterEnemyKilled(this, baseScore, killingBlow.bonusStylePoints, killingBlow.isMelee, wasHeadshot);

            TrySpawnLootDrop();
            OnEnemyDied?.Invoke(this);
            OnAnyEnemyDied?.Invoke(this);

            if (UseRiggedAnimations && animatorBridge.HasDieTrigger)
            {
                animatorBridge.ClearAllStatusFlags();
                animatorBridge.ResetAttackTrigger();
                animatorBridge.ResetHitTrigger();
                animatorBridge.ResetStandUpTrigger();
                animatorBridge.SetMoveSpeedImmediate(0f);
                animatorBridge.SetDeathVariant(UnityEngine.Random.Range(0, 2));
                animatorBridge.TriggerDie();
                StartCoroutine(RiggedDeathCleanupRoutine(killingBlow.hitDirection, killingBlow.knockbackForce));
            }
            else
            {
                StartCoroutine(DeathCollapseRoutine(killingBlow.hitDirection));
            }
        }

        private IEnumerator RiggedDeathCleanupRoutine(Vector3 dir, float knockbackForce = 0f)
        {
            Vector3 push = dir;
            push.y = 0f;
            if (push.sqrMagnitude > 0.01f)
            {
                push.Normalize();
                float slideSpeed = knockbackForce > 3.5f ? Mathf.Clamp(knockbackForce * 0.55f, 1.8f, 6.0f) : 1.8f;
                float slideTime = knockbackForce > 5f ? 0.36f : 0.25f;
                float s = 0f;
                while (s < slideTime)
                {
                    s += Time.deltaTime;
                    float u = 1f - Mathf.Clamp01(s / slideTime);
                    Vector3 step = push * (slideSpeed * u * Time.deltaTime);
                    if (IsKnockbackBlocked(step)) break;
                    transform.position = SnapToGroundIfHit(transform.position + step);
                    yield return null;
                }
            }

            // Wait for Zombie Dying clip to finish cleanly
            float elapsed = 0f;
            bool enteredDying = false;
            while (elapsed < 3.5f)
            {
                yield return null;
                elapsed += Time.deltaTime;
                if (animatorBridge != null && animatorBridge.TryGetDyingNormalizedTime(out float normTime))
                {
                    enteredDying = true;
                    if (normTime >= 0.96f) break;
                }
                else if (enteredDying)
                {
                    break;
                }
            }

            yield return new WaitForSeconds(2.2f);

            // Smooth sink into ground before cleanup
            float sinkDuration = 0.85f;
            float sinkElapsed = 0f;
            Vector3 startPos = transform.position;
            while (sinkElapsed < sinkDuration)
            {
                sinkElapsed += Time.deltaTime;
                transform.position = startPos + Vector3.down * (0.9f * Mathf.Clamp01(sinkElapsed / sinkDuration));
                yield return null;
            }

            Destroy(gameObject);
        }

        private IEnumerator DeathCollapseRoutine(Vector3 dir)
        {
            Vector3 push = dir;
            push.y = 0f;
            if (push.sqrMagnitude < 0.01f) push = -transform.forward;
            push.Normalize();

            float t = 0f;
            Quaternion startRot = visualRoot != null ? visualRoot.localRotation : transform.rotation;
            Quaternion endRot = startRot * Quaternion.Euler(-85f, 0f, 0f);

            while (t < 0.35f)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / 0.35f);
                transform.position += push * (3.2f * (1f - u) * Time.deltaTime);
                if (visualRoot != null)
                {
                    visualRoot.localRotation = Quaternion.Slerp(startRot, endRot, u);
                    visualRoot.localPosition = Vector3.Lerp(_visualBaseLocalPos, _visualBaseLocalPos + new Vector3(0f, -0.55f, 0f), u);
                }
                yield return null;
            }

            yield return new WaitForSeconds(2.2f);
            Destroy(gameObject);
        }

        public void StepGroundClamped(Vector3 worldDelta)
        {
            worldDelta.y = 0f;
            if (worldDelta.sqrMagnitude < 0.000001f) return;
            if (IsKnockbackBlocked(worldDelta)) return;

            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.Move(worldDelta);
            }
            else
            {
                transform.position = SnapToGroundIfHit(transform.position + worldDelta);
            }
        }

        private Vector3 SnapToGroundIfHit(Vector3 candidatePos)
        {
            Vector3 probe = candidatePos + Vector3.up * 1.2f;
            RaycastHit[] hits = Physics.RaycastAll(probe, Vector3.down, 3.2f, ~0, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            float bestY = candidatePos.y;
            bool found = false;

            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].transform.IsChildOf(transform)) continue;
                if (hits[i].collider.GetComponentInParent<MercenaryEnemy>() != null) continue;
                if (hits[i].collider.GetComponentInParent<SimpsonsMercenaries.Player.RE4PlayerController>() != null) continue;
                if (hits[i].normal.y < 0.55f) continue;

                if (hits[i].distance < bestDist)
                {
                    bestDist = hits[i].distance;
                    bestY = hits[i].point.y;
                    found = true;
                }
            }

            if (found)
            {
                candidatePos.y = bestY;
            }
            return candidatePos;
        }

        private void TrySpawnLootDrop()
        {
            float dropChance = archetype != null ? archetype.lootDropChance : 0.38f;
            if (!IsMiniBoss && UnityEngine.Random.value > dropChance) return;

            Vector3 dropPos = transform.position + Vector3.up * 0.1f;

            // Bosses always drop a glowing +30s Time Bonus crystal alongside a bonus supply drop!
            if (IsMiniBoss)
            {
                LootPickup.Spawn(lootPickupPrefab, dropPos + transform.right * 0.55f, LootType.TimeBonus, 30, null);
                LootType bossSupply = PickRandomLoot(true);
                int bossAmt = GetDefaultLootAmount(bossSupply);
                WeaponData bossGrenade = bossSupply == LootType.FlashGrenade ? flashGrenadeData : (bossSupply == LootType.HandGrenade ? handGrenadeData : null);
                LootPickup.Spawn(lootPickupPrefab, dropPos - transform.right * 0.55f, bossSupply, bossAmt, bossGrenade);
                return;
            }

            LootType chosen = PickRandomLoot(false);
            int amount = GetDefaultLootAmount(chosen);
            WeaponData grenadeRef = chosen == LootType.FlashGrenade ? flashGrenadeData : (chosen == LootType.HandGrenade ? handGrenadeData : null);

            LootPickup.Spawn(lootPickupPrefab, dropPos, chosen, amount, grenadeRef);
        }

        private LootType PickRandomLoot(bool boss)
        {
            SimpsonsMercenaries.Player.PlayerInventory playerInv = _playerTarget != null
                ? _playerTarget.GetComponent<SimpsonsMercenaries.Player.PlayerInventory>()
                : null;

            if (boss)
            {
                float b = UnityEngine.Random.value;
                if (b < 0.45f) return LootType.FirstAidSpray;
                if (b < 0.72f) return UnityEngine.Random.value < 0.45f ? LootType.IncendiaryGrenade : LootType.HandGrenade;
                return PickAmmoLootForInventory(playerInv, preferSecondary: true);
            }

            float r = UnityEngine.Random.value;
            if (r < 0.22f) return LootType.TimeBonus;     // Glowing +15s Time Adding loot!
            if (r < 0.70f) return PickAmmoLootForInventory(playerInv, preferSecondary: false);
            if (r < 0.80f) return LootType.GreenHerb;
            if (r < 0.86f) return LootType.HandGrenade;
            if (r < 0.91f) return LootType.IncendiaryGrenade;
            if (r < 0.96f) return LootType.FlashGrenade;
            return LootType.FirstAidSpray;
        }

        private static LootType PickAmmoLootForInventory(SimpsonsMercenaries.Player.PlayerInventory inv, bool preferSecondary)
        {
            if (inv != null && inv.weaponSlots != null && inv.weaponSlots.Count > 0)
            {
                var gunAmmoTypes = new System.Collections.Generic.List<LootType>();
                for (int i = 0; i < inv.weaponSlots.Count; i++)
                {
                    var slot = inv.weaponSlots[i];
                    if (slot != null && slot.weapon != null && slot.weapon.IsGun)
                    {
                        if (!gunAmmoTypes.Contains(slot.weapon.ammoLootType))
                        {
                            gunAmmoTypes.Add(slot.weapon.ammoLootType);
                        }
                    }
                }

                if (gunAmmoTypes.Count > 0)
                {
                    if (preferSecondary && gunAmmoTypes.Count > 1)
                    {
                        return gunAmmoTypes[UnityEngine.Random.Range(1, gunAmmoTypes.Count)];
                    }
                    return gunAmmoTypes[UnityEngine.Random.Range(0, gunAmmoTypes.Count)];
                }
            }

            return preferSecondary || UnityEngine.Random.value < 0.46f
                ? LootType.ShotgunShells
                : LootType.HandgunAmmo;
        }

        private static int GetDefaultLootAmount(LootType type)
        {
            switch (type)
            {
                case LootType.HandgunAmmo: return 15;
                case LootType.ShotgunShells: return 5;
                case LootType.SMGAmmo: return 40;
                case LootType.RifleAmmo: return 5;
                case LootType.MagnumAmmo: return 4;
                case LootType.Arrows: return 6;
                case LootType.TimeBonus: return 15;
                default: return 1;
            }
        }

        private void UpdateDamageFlash()
        {
            if (_damageFlashTimer > 0f)
            {
                _damageFlashTimer -= Time.deltaTime;
                if (_damageFlashTimer <= 0f)
                {
                    RestoreOriginalColors();
                }
            }
        }

        private void CacheFlashRenderers()
        {
            flashRenderers = GetComponentsInChildren<Renderer>(true);
        }

        private void SetFlashTint(Color tint)
        {
            if (flashRenderers == null || flashRenderers.Length == 0)
            {
                CacheFlashRenderers();
            }
            if (flashRenderers == null) return;
            if (_flashBlock == null) _flashBlock = new MaterialPropertyBlock();

            _flashBlock.SetColor(BaseColorPropId, tint);
            _flashBlock.SetColor(ColorPropId, tint);

            for (int i = 0; i < flashRenderers.Length; i++)
            {
                Renderer r = flashRenderers[i];
                if (r == null || r == statusHaloRenderer) continue;
                r.SetPropertyBlock(_flashBlock);
            }
        }

        private void RestoreOriginalColors()
        {
            if (flashRenderers == null) return;
            for (int i = 0; i < flashRenderers.Length; i++)
            {
                Renderer r = flashRenderers[i];
                if (r == null || r == statusHaloRenderer) continue;
                r.SetPropertyBlock(null);
            }
        }

        private void UpdateStatusHalo(bool visible, Color color)
        {
            if (statusHaloRenderer == null) return;
            statusHaloRenderer.enabled = visible;
            if (visible && _haloMat != null)
            {
                if (_haloMat.HasProperty("_BaseColor")) _haloMat.SetColor("_BaseColor", color);
                if (_haloMat.HasProperty("_Color")) _haloMat.SetColor("_Color", color);
            }
        }

        /// <summary>
        /// Builds a clean stylized humanoid placeholder rig with exact Head/Torso/Leg hitboxes.
        /// Used automatically if no rigged model/Animator is present on the enemy prefab.
        /// </summary>
        public void BuildPlaceholderVisual(EnemyArchetypeData data)
        {
            if (visualRoot != null) return;

            var rootObj = new GameObject("VisualRoot");
            rootObj.transform.SetParent(transform, false);
            visualRoot = rootObj.transform;

            Vector3 scale = data != null ? data.modelScale : Vector3.one;
            visualRoot.localScale = scale;

            Color headCol = data != null ? data.headColor : new Color(0.95f, 0.8f, 0.2f);
            Color torsoCol = data != null ? data.torsoColor : new Color(0.32f, 0.36f, 0.28f);
            Color legCol = data != null ? data.legsColor : new Color(0.18f, 0.22f, 0.34f);
            Color wepCol = data != null ? data.weaponColor : new Color(0.65f, 0.2f, 0.15f);
            bool boss = data != null && data.isMiniBoss;

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");

            // Legs hitbox
            CreateBodyPart("LegsHitbox", PrimitiveType.Capsule, new Vector3(0f, 0.48f, 0f), new Vector3(0.46f, 0.48f, 0.46f), legCol, lit, HitZoneType.Legs);
            // Torso hitbox
            var torso = CreateBodyPart("TorsoHitbox", PrimitiveType.Cube, new Vector3(0f, 1.15f, 0f), new Vector3(0.58f, 0.62f, 0.34f), torsoCol, lit, HitZoneType.Torso);
            torsoVisual = torso.transform;
            // Head hitbox
            var head = CreateBodyPart("HeadHitbox", PrimitiveType.Sphere, new Vector3(0f, 1.72f, 0f), boss ? new Vector3(0.48f, 0.52f, 0.48f) : new Vector3(0.44f, 0.46f, 0.44f), headCol, lit, HitZoneType.Head);
            headVisual = head.transform;

            CreateDecorPart("LeftArm", PrimitiveType.Cube, new Vector3(-0.4f, 1.18f, 0.14f), new Vector3(0.16f, 0.48f, 0.18f), torsoCol, lit);
            CreateDecorPart("RightArm", PrimitiveType.Cube, new Vector3(0.4f, 1.18f, 0.2f), new Vector3(0.16f, 0.48f, 0.18f), torsoCol, lit);

            if (boss)
            {
                CreateDecorPart("ChainsawBody", PrimitiveType.Cube, new Vector3(0.42f, 1.05f, 0.58f), new Vector3(0.24f, 0.26f, 0.42f), new Color(0.85f, 0.15f, 0.1f), lit);
                CreateDecorPart("ChainsawBlade", PrimitiveType.Cube, new Vector3(0.42f, 1.05f, 1.12f), new Vector3(0.08f, 0.16f, 0.78f), new Color(0.75f, 0.78f, 0.82f), lit);
            }
            else
            {
                CreateDecorPart("MeleeWeapon", PrimitiveType.Cube, new Vector3(0.44f, 1.25f, 0.48f), new Vector3(0.08f, 0.08f, 0.72f), wepCol, lit);
            }

            var halo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            halo.name = "StatusHalo";
            halo.transform.SetParent(visualRoot, false);
            halo.transform.localPosition = new Vector3(0f, 2.18f, 0f);
            halo.transform.localScale = new Vector3(0.55f, 0.04f, 0.55f);
            var hcol = halo.GetComponent<Collider>();
            if (hcol != null) Destroy(hcol);
            statusHaloRenderer = halo.GetComponent<Renderer>();
            _haloMat = new Material(unlit);
            statusHaloRenderer.sharedMaterial = _haloMat;
            statusHaloRenderer.enabled = false;
        }

        private GameObject CreateBodyPart(string name, PrimitiveType type, Vector3 pos, Vector3 scale, Color color, Shader shader, HitZoneType zone)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(visualRoot, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;

            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            go.GetComponent<Renderer>().sharedMaterial = mat;

            var hb = go.AddComponent<EnemyHitbox>();
            hb.zoneType = zone;
            hb.enemy = this;
            return go;
        }

        private void CreateDecorPart(string name, PrimitiveType type, Vector3 pos, Vector3 scale, Color color, Shader shader)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(visualRoot, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);

            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }
}
