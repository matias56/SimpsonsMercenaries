using System.Collections.Generic;
using SimpsonsMercenaries.Audio;
using SimpsonsMercenaries.Core;
using SimpsonsMercenaries.Data;
using SimpsonsMercenaries.Player;
using UnityEngine;
using UnityEngine.AI;

namespace SimpsonsMercenaries.Enemies
{
    /*Controlador de Flanders con motosierra, ataques, enojo y muerte*/
    [DisallowMultipleComponent]
    public class ChainsawBossController : MonoBehaviour
    {
        public enum BossCombatMode
        {
            Stalking,
            Revving,
            Charging,
            Attacking,
            Recovering,
            Staggered,
            Dead
        }

        [Header("Locomotion & Stalking")]
        public float stalkSpeed = 3.35f;
        [Tooltip("Animación de caminar.")]
        public float stalkAnimSpeed = 1.0f;
        [Tooltip("Sútil avance de velocidad a largas distancias.")]
        public float stalkWeaveAmplitude = 0.65f;
        public float stalkWeaveFrequency = 1.45f;

        [Header("Chainsaw Rev & Charge (Dr. Salvador)")]
        [Tooltip("Distancia mínima de rush.")]
        public float chargeMinDistance = 3.6f;
        [Tooltip("Maxima distancia de carga.")]
        public float chargeMaxDistance = 12.5f;
        [Tooltip("Duración de telegrafo cuando Flanders inicia su carga antes de atacar.")]
        public float revTelegraphDuration = 0.44f;
        [Tooltip("Corrida de motosierra a alta velocidad.")]
        public float chargeSpeed = 5.45f;
        [Tooltip("Animación más rápida al cargar.")]
        public float chargeAnimSpeed = 1.65f;
        [Tooltip("Máximo tiempo de duración del ataque antes de caminar normalmente.")]
        public float maxChargeDuration = 2.85f;
        [Tooltip("Cooldown entre cargas.")]
        public float chargeCooldown = 4.2f;
        [Tooltip("Distancia la cual desencadena el ataque.")]
        public float chargeAttackTriggerRange = 2.55f;

        [Header("Ataque Motosierra")]
        [Tooltip("Maximo alcance de ataque.")]
        public float chainsawReach = 2.65f;
        [Tooltip("Cono Angulo Horizontal.")]
        [Range(45f, 180f)] public float chainsawArcAngle = 125f;
        [Tooltip("Ataque Frontal.")]
        public float attackLungeSpeed = 2.75f;
        [Tooltip("Tiempo de inicio de Ataque.")]
        [Range(0.05f, 0.55f)] public float lungeStartNormalizedTime = 0.14f;
        [Tooltip("Tiempo de fin de Ataque.")]
        [Range(0.25f, 0.90f)] public float lungeEndNormalizedTime = 0.52f;
        [Tooltip("Espacio minimo entre jugador y Flanders para evitar superposición.")]
        public float minLungeStopDistance = 1.2f;
        [Tooltip("Recuperación post ataque antes de seguir persiguiendo.")]
        public float attackRecoveryDuration = 0.52f;
        [Tooltip("Opcional, el ataque mata de un golpe.")]
        public bool chainsawInstantKill = false;
        [Tooltip("Fuerza de aturdimiento para todos los zombies que estan frente al ataque.")]
        public float friendlyZombieScatterForce = 8.5f;

        [Header("Fase Enojo (< 50% HP)")]
        [Range(0.1f, 0.85f)] public float enrageHealthThreshold = 0.50f;
        public float enragedSpeedMultiplier = 1.18f;
        public float enragedAttackSpeed = 1.16f;
        public float enragedChargeCooldown = 2.5f;

        [Header("Resistencia")]
        [Tooltip("Puntos requeridos para entopercer a Flanders.")]
        public float maxPoise = 240f;
        [Tooltip("Extra posición al enojarse.")]
        public float enragedBonusPoise = 50f;
        public float poiseRegenPerSecond = 38f;
        public float poiseRegenDelay = 1.6f;
        [Tooltip("Tiempo mínimo antes de que Flanders vuelva a recuperar conciencia.")]
        public float staggerCooldown = 1.15f;
        [Tooltip("Duración de debilidad.")]
        public float kickOpeningDuration = 2.0f;

        [Header("Inclusión de Motosierra en la mano (Wrist_R)")]
        public string handBoneName = "Wrist_R";
        [Tooltip("Opcional, prefa por defecto.")]
        public GameObject customChainsawPrefab;
        public bool buildProceduralChainsawIfMissing = true;
        public Vector3 chainsawLocalOffset = new Vector3(0.02f, -0.04f, 0.16f);
        public Vector3 chainsawLocalEuler = new Vector3(0f, 180f, -90f);
        public Vector3 chainsawLocalScale = Vector3.one;

        [Header("Audio de la Motosierra")]
        public AudioClip customIdleLoopClip;
        public AudioClip customRevSurgeClip;
        public AudioClip customSwingClip;
        public AudioClip customEnrageClip;
        [Range(0f, 1f)] public float chainsawVolume = 0.58f;

        public BossCombatMode Mode => _mode;
        public bool IsEnraged => _isEnraged;
        public bool IsCharging => _mode == BossCombatMode.Charging;
        public bool IsRevving => _mode == BossCombatMode.Revving;
        public float PoiseNormalized => EffectiveMaxPoise > 0f ? Mathf.Clamp01(_currentPoise / EffectiveMaxPoise) : 0f;

        private float EffectiveMaxPoise => maxPoise + (_isEnraged ? enragedBonusPoise : 0f);

        private MercenaryEnemy _enemy;
        private ZombieAnimatorBridge _animBridge;
        private NavMeshAgent _agent;

        private BossCombatMode _mode = BossCombatMode.Stalking;
        private bool _isEnraged;
        private float _currentPoise;
        private float _lastDamageTime;
        private float _nextStaggerAllowedTime;
        private float _nextChargeAllowedTime;
        private float _modeTimer;
        private float _weaveSeed;
        private bool _wasChargingIntoAttack;
        private float _baseTurnRate = 360f;

        private Transform _chainsawMount;
        private Transform _chainsawVisualRoot;
        private Vector3 _chainsawRestLocalPos;
        private Quaternion _chainsawRestLocalRot;
        private readonly List<Transform> _chainTeeth = new List<Transform>();
        private ParticleSystem _sparkParticles;
        private float _chainCyclePhase;

        private AudioSource _loopSource;
        private AudioSource _oneShotSource;
        private float _currentRpm = 0.25f;
        private float _targetRpm = 0.25f;

        private static AudioClip s_proceduralIdleLoop;
        private static AudioClip s_proceduralRevSurge;
        private static AudioClip s_proceduralSwingRoar;

        private static readonly string[] FallbackHandBones =
        {
            "Wrist_R",
            "RightHand",
            "mixamorig:RightHand",
            "Hand_R",
            "Bip01 R Hand"
        };

        private void Awake()
        {
            _enemy = GetComponent<MercenaryEnemy>();
            _animBridge = GetComponent<ZombieAnimatorBridge>();
            _agent = GetComponent<NavMeshAgent>();
            _weaveSeed = Random.Range(0f, 100f);
            _currentPoise = maxPoise;

            EnsureAudioSources();
        }

        public void InitializeBoss(MercenaryEnemy owner)
        {
            _enemy = owner != null ? owner : GetComponent<MercenaryEnemy>();
            _animBridge = _enemy != null && _enemy.animatorBridge != null
                ? _enemy.animatorBridge
                : GetComponent<ZombieAnimatorBridge>();
            _agent = _enemy != null && _enemy.Agent != null
                ? _enemy.Agent
                : GetComponent<NavMeshAgent>();

            _isEnraged = false;
            _mode = BossCombatMode.Stalking;
            _currentPoise = maxPoise;
            _lastDamageTime = -10f;
            _nextStaggerAllowedTime = 0f;
            _nextChargeAllowedTime = Time.time + 1.6f;
            _modeTimer = 0f;
            _wasChargingIntoAttack = false;

            if (_enemy != null && _enemy.archetype != null && _enemy.archetype.moveSpeed > 0.5f)
            {
                stalkSpeed = Mathf.Clamp(_enemy.archetype.moveSpeed, 2.4f, 4.5f);
                chargeSpeed = Mathf.Max(chargeSpeed, stalkSpeed * 1.55f);
            }

            if (_agent != null)
            {
                _baseTurnRate = Mathf.Max(360f, _agent.angularSpeed);
                _agent.angularSpeed = _baseTurnRate;
                _agent.speed = stalkSpeed;
            }

            AttachChainsawProp();
            EnsureAudioSources();
            StartChainsawLoopAudio();
        }

        private void Update()
        {
            if (_enemy == null) return;

            bool gameplayActive = MercenariesGameManager.Instance == null || MercenariesGameManager.Instance.IsGameplayActive;
            if (!gameplayActive || Time.timeScale <= 0.001f)
            {
                PauseAudio(true);
                return;
            }

            if (_enemy.IsDead || _mode == BossCombatMode.Dead)
            {
                UpdateDeadShutdown(Time.deltaTime);
                return;
            }

            PauseAudio(false);

            if (_currentPoise < EffectiveMaxPoise && Time.time - _lastDamageTime >= poiseRegenDelay)
            {
                _currentPoise = Mathf.Min(EffectiveMaxPoise, _currentPoise + poiseRegenPerSecond * Time.deltaTime);
            }

            if (!_isEnraged && _enemy.HealthNormalized > 0f && _enemy.HealthNormalized <= enrageHealthThreshold)
            {
                TriggerEnrage();
            }

            UpdateTargetRpmFromState();
            UpdateChainsawVisualEffects(Time.deltaTime);
            UpdateChainsawAudio(Time.deltaTime);
        }

        public void OnGameplayPaused()
        {
            PauseAudio(true);
        }


        public bool UpdateBossChase(Transform playerTarget, float dt)
        {
            if (playerTarget == null)
            {
                _animBridge?.SetMoveSpeed(0f);
                return false;
            }

            if (_mode != BossCombatMode.Stalking && _mode != BossCombatMode.Revving && _mode != BossCombatMode.Charging)
            {
                _mode = BossCombatMode.Stalking;
            }

            Vector3 toPlayer = playerTarget.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            Vector3 dirToPlayer = dist > 0.001f ? toPlayer / dist : transform.forward;

            float speedMult = _isEnraged ? enragedSpeedMultiplier : 1f;
            float baseAttackRange = _enemy.archetype != null ? _enemy.archetype.attackRange : 2.2f;
            float stalkAttackRange = Mathf.Max(baseAttackRange, chainsawReach * 0.84f);

            if (_mode == BossCombatMode.Revving)
            {
                _modeTimer -= dt;
                FaceDirection(dirToPlayer, 14f * dt);

                if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
                {
                    _agent.isStopped = false;
                    _agent.speed = 1.15f * speedMult;
                    _agent.acceleration = 14f;
                    _agent.SetDestination(playerTarget.position);
                }

                _animBridge?.SetMoveSpeed(0.35f);
                _animBridge?.SetMoveAnimSpeed(0.85f);

                if (dist <= stalkAttackRange)
                {
                    _wasChargingIntoAttack = true;
                    return true;
                }

                if (_modeTimer <= 0f)
                {
                    EnterChargeMode();
                }
                return false;
            }

            if (_mode == BossCombatMode.Charging)
            {
                _modeTimer -= dt;
                float activeChargeSpeed = chargeSpeed * speedMult;
                MoveTowardTarget(playerTarget.position, dirToPlayer, activeChargeSpeed, 22f, _baseTurnRate * 1.35f, dt);
                FaceDirection(dirToPlayer, 11f * dt);

                _animBridge?.SetMoveSpeed(1.0f);
                _animBridge?.SetMoveAnimSpeed(chargeAnimSpeed * (_isEnraged ? 1.12f : 1f));

                if (dist <= Mathf.Max(chargeAttackTriggerRange, stalkAttackRange))
                {
                    _wasChargingIntoAttack = true;
                    _nextChargeAllowedTime = Time.time + (_isEnraged ? enragedChargeCooldown : chargeCooldown);
                    return true;
                }

                if (_modeTimer <= 0f || dist > chargeMaxDistance + 4.5f)
                {
                    _mode = BossCombatMode.Stalking;
                    _nextChargeAllowedTime = Time.time + (_isEnraged ? enragedChargeCooldown : chargeCooldown);
                }
                return false;
            }

            float activeStalkSpeed = stalkSpeed * speedMult;
            Vector3 navDest = playerTarget.position;
            if (dist > 4.2f && stalkWeaveAmplitude > 0.01f)
            {
                Vector3 right = Vector3.Cross(Vector3.up, dirToPlayer);
                float weave = Mathf.Sin((Time.time * stalkWeaveFrequency) + _weaveSeed) * stalkWeaveAmplitude;
                Vector3 weaveCandidate = playerTarget.position + right * weave;
                if (NavMesh.SamplePosition(weaveCandidate, out NavMeshHit navHit, 1.8f, NavMesh.AllAreas))
                {
                    navDest = navHit.position;
                }
            }

            MoveTowardTarget(navDest, dirToPlayer, activeStalkSpeed, 12f, _baseTurnRate, dt);

            float moveNorm = _agent != null && _agent.enabled && _agent.isOnNavMesh && activeStalkSpeed > 0.1f
                ? Mathf.Clamp01(_agent.velocity.magnitude / activeStalkSpeed)
                : 0.7f;
            if (dist > stalkAttackRange && moveNorm < 0.35f) moveNorm = 0.65f;

            _animBridge?.SetMoveSpeed(moveNorm);
            _animBridge?.SetMoveAnimSpeed(stalkAnimSpeed * (_isEnraged ? 1.15f : 1f));

            if (dist <= stalkAttackRange)
            {
                _wasChargingIntoAttack = false;
                return true;
            }

            if (Time.time >= _nextChargeAllowedTime &&
                dist >= chargeMinDistance &&
                dist <= chargeMaxDistance &&
                HasClearSightline(playerTarget))
            {
                EnterRevMode();
            }

            return false;
        }

        private void EnterRevMode()
        {
            _mode = BossCombatMode.Revving;
            _modeTimer = _isEnraged ? revTelegraphDuration * 0.68f : revTelegraphDuration;
            PlayOneShotClip(customRevSurgeClip != null ? customRevSurgeClip : s_proceduralRevSurge, 0.92f, _isEnraged ? 1.15f : 1.0f);
            EmitSparks(14);
        }

        private void EnterChargeMode()
        {
            _mode = BossCombatMode.Charging;
            _modeTimer = _isEnraged ? maxChargeDuration * 1.18f : maxChargeDuration;
            EmitSparks(10);
        }

        public void OnBossBeginAttack()
        {
            _mode = BossCombatMode.Attacking;
            _animBridge?.SetAttackSpeed(_isEnraged ? enragedAttackSpeed : 1.0f);
            PlayOneShotClip(customSwingClip != null ? customSwingClip : s_proceduralSwingRoar, 0.95f, _isEnraged ? 1.12f : 1.0f);
            EmitSparks(18);
        }


        public void UpdateBossAttackWindup(
            Transform playerTarget,
            bool inAttackAnim,
            bool enteredAnimState,
            float normTime,
            float stateElapsed,
            float dt,
            ref bool attackHitDelivered)
        {
            if (playerTarget == null) return;

            Vector3 toPlayer = playerTarget.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            Vector3 dirToPlayer = dist > 0.001f ? toPlayer / dist : transform.forward;

            if (!attackHitDelivered && (!enteredAnimState || normTime < _enemy.attackImpactNormalizedTime))
            {
                FaceDirection(dirToPlayer, 13f * dt);
            }

            bool inLungeWindow = enteredAnimState
                ? (inAttackAnim && normTime >= lungeStartNormalizedTime && normTime <= lungeEndNormalizedTime)
                : (stateElapsed >= 0.10f && stateElapsed <= 0.42f);

            if (inLungeWindow && dist > minLungeStopDistance)
            {
                float chargeBonus = _wasChargingIntoAttack ? 1.25f : 1.0f;
                float enrageBonus = _isEnraged ? 1.12f : 1.0f;
                float lungeStep = attackLungeSpeed * chargeBonus * enrageBonus * dt;
                float clampedStep = Mathf.Min(lungeStep, Mathf.Max(0f, dist - minLungeStopDistance));
                if (clampedStep > 0.001f)
                {
                    _enemy.StepGroundClamped(transform.forward * clampedStep);
                }
            }
        }

        public void ExecuteChainsawCleave(Transform playerTarget)
        {
            EmitSparks(22);

            float halfArc = chainsawArcAngle * 0.5f;

            if (playerTarget != null)
            {
                Vector3 toPlayer = playerTarget.position - transform.position;
                toPlayer.y = 0f;
                float dist = toPlayer.magnitude;
                float angle = dist > 0.01f ? Vector3.Angle(transform.forward, toPlayer.normalized) : 0f;

                if (dist <= chainsawReach && (angle <= halfArc || dist <= 1.25f))
                {
                    IDamageable playerDmg = playerTarget.GetComponent<IDamageable>();
                    if (playerDmg != null && !playerDmg.IsDead)
                    {
                        float baseDmg = _enemy.archetype != null ? _enemy.archetype.attackDamage : 420f;
                        float dmgAmount = chainsawInstantKill ? 99999f : Mathf.Max(220f, baseDmg);

                        playerDmg.TakeDamage(new DamageInfo
                        {
                            amount = dmgAmount,
                            hitZone = HitZoneType.Torso,
                            hitPoint = playerTarget.position + Vector3.up * 1.15f,
                            hitDirection = dist > 0.01f ? toPlayer.normalized : transform.forward,
                            knockbackForce = 8.5f,
                            instigator = gameObject
                        });

                        RE4PlayerController playerCtrl = playerTarget.GetComponent<RE4PlayerController>();
                        playerCtrl?.cameraController?.AddShake(0.42f);
                        ProceduralAudioManager.Instance?.PlayMeleeHit(true);
                    }
                }
            }

            if (friendlyZombieScatterForce > 0.5f)
            {
                Collider[] nearby = Physics.OverlapSphere(transform.position + Vector3.up * 1.0f, chainsawReach, ~0, QueryTriggerInteraction.Collide);
                var scattered = new HashSet<MercenaryEnemy>();
                for (int i = 0; i < nearby.Length; i++)
                {
                    MercenaryEnemy other = nearby[i].GetComponentInParent<MercenaryEnemy>();
                    if (other == null || other == _enemy || other.IsDead || other.IsMiniBoss) continue;
                    if (!scattered.Add(other)) continue;

                    Vector3 toOther = other.transform.position - transform.position;
                    toOther.y = 0f;
                    if (toOther.sqrMagnitude < 0.01f) continue;
                    if (Vector3.Angle(transform.forward, toOther.normalized) > halfArc + 12f) continue;

                    other.ApplyKnockback(toOther.normalized * friendlyZombieScatterForce, 0f, gameObject);
                }
            }
        }

        public void OnBossAttackFinished()
        {
            _wasChargingIntoAttack = false;
            _mode = BossCombatMode.Recovering;
            _nextChargeAllowedTime = Mathf.Max(_nextChargeAllowedTime, Time.time + (_isEnraged ? 1.6f : 2.4f));
        }

        public float GetAttackRecoveryDuration()
        {
            return _isEnraged ? attackRecoveryDuration * 0.72f : attackRecoveryDuration;
        }


        public bool HandleBossDamageReaction(
            DamageInfo info,
            out bool enterKickStun,
            out float kickStunDuration,
            out Vector3 shoveVelocity)
        {
            enterKickStun = false;
            kickStunDuration = kickOpeningDuration;
            shoveVelocity = Vector3.zero;
            _lastDamageTime = Time.time;

            if (Time.time < _nextStaggerAllowedTime)
            {
                return false;
            }

            Vector3 pushDir = info.hitDirection;
            pushDir.y = 0f;
            if (pushDir.sqrMagnitude < 0.001f && info.instigator != null)
            {
                pushDir = transform.position - info.instigator.transform.position;
                pushDir.y = 0f;
            }
            if (pushDir.sqrMagnitude < 0.001f) pushDir = -transform.forward;
            pushDir.Normalize();

            if (info.isExplosion && info.knockbackForce > 2f)
            {
                ResetPoiseAfterBreak();
                enterKickStun = true;
                kickStunDuration = kickOpeningDuration;
                shoveVelocity = pushDir * Mathf.Clamp(info.knockbackForce * 0.42f, 3.2f, 5.6f);
                return true;
            }

            if (info.isMelee)
            {
                ResetPoiseAfterBreak();
                enterKickStun = false;
                shoveVelocity = pushDir * Mathf.Clamp(info.knockbackForce * 0.45f, 3.0f, 5.5f);
                return true;
            }

            float poiseDmg = Mathf.Max(10f, info.amount);
            if (info.hitZone == HitZoneType.Head)
            {
                poiseDmg *= 2.15f;
            }
            else if (info.hitZone == HitZoneType.Legs)
            {
                poiseDmg *= 1.10f;
            }
            else
            {
                poiseDmg *= 0.65f;
            }

            switch (info.weaponCategory)
            {
                case WeaponCategory.Shotgun:
                    poiseDmg *= 1.55f;
                    break;
                case WeaponCategory.Magnum:
                case WeaponCategory.Rifle:
                    poiseDmg *= 1.45f;
                    break;
                case WeaponCategory.Bow:
                    poiseDmg *= 1.30f;
                    break;
            }

            _currentPoise -= poiseDmg;

            bool closeShotgunInterrupt = info.weaponCategory == WeaponCategory.Shotgun && info.amount >= 210f;
            if (_currentPoise > 0f && !closeShotgunInterrupt)
            {
                return false;
            }

            ResetPoiseAfterBreak();

            bool isHeavyKnockWeapon = info.weaponCategory == WeaponCategory.Shotgun ||
                                      info.weaponCategory == WeaponCategory.Magnum ||
                                      info.weaponCategory == WeaponCategory.Rifle;
            if (isHeavyKnockWeapon)
            {
                shoveVelocity = pushDir * Mathf.Clamp(info.knockbackForce * 0.42f, 2.4f, 4.8f);
            }
            else
            {
                shoveVelocity = pushDir * 1.4f;
            }

            // Headshot / heavy close-shotgun poise breaks open Flanders up for an RE4 [E] KICK!
            if (info.hitZone == HitZoneType.Head || closeShotgunInterrupt)
            {
                enterKickStun = true;
                kickStunDuration = kickOpeningDuration;
            }

            return true;
        }

        private void ResetPoiseAfterBreak()
        {
            _currentPoise = EffectiveMaxPoise;
            _nextStaggerAllowedTime = Time.time + staggerCooldown;
        }

        public void OnBossStaggered()
        {
            _mode = BossCombatMode.Staggered;
            _wasChargingIntoAttack = false;
            _nextChargeAllowedTime = Mathf.Max(_nextChargeAllowedTime, Time.time + (_isEnraged ? 1.5f : 2.3f));
        }

        public void OnBossDied()
        {
            _mode = BossCombatMode.Dead;
            _targetRpm = 0f;
            if (_sparkParticles != null)
            {
                _sparkParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private void TriggerEnrage()
        {
            _isEnraged = true;
            _currentPoise = Mathf.Min(EffectiveMaxPoise, _currentPoise + enragedBonusPoise);
            _nextChargeAllowedTime = Mathf.Min(_nextChargeAllowedTime, Time.time + 0.65f);

            PlayOneShotClip(
                customEnrageClip != null ? customEnrageClip : (customRevSurgeClip != null ? customRevSurgeClip : s_proceduralRevSurge),
                1.0f,
                1.22f);
            EmitSparks(28);

            string bossName = _enemy != null ? _enemy.DisplayName.ToUpper() : "CHAINSAW FLANDERS";
            if (MercenariesGameManager.Instance != null)
            {
                MercenariesGameManager.Instance.NotifyBanner($"{bossName} IS ENRAGED!", new Color(1f, 0.22f, 0.10f), 2.4f);
            }
            else
            {
                SimpsonsMercenaries.UI.MercenariesHUD.ShowRuntimeBanner($"{bossName} IS ENRAGED!", new Color(1f, 0.22f, 0.10f), 2.4f);
            }
        }

        private void MoveTowardTarget(Vector3 destination, Vector3 flatDir, float speed, float accel, float turnSpeed, float dt)
        {
            if (_agent != null && _agent.enabled && _agent.isOnNavMesh)
            {
                _agent.isStopped = false;
                _agent.speed = speed;
                _agent.acceleration = accel;
                _agent.angularSpeed = turnSpeed;
                _agent.SetDestination(destination);
            }
            else
            {
                _enemy.StepGroundClamped(flatDir * (speed * dt));
                FaceDirection(flatDir, 9f * dt);
            }
        }

        private void FaceDirection(Vector3 flatDir, float slerpFactor)
        {
            flatDir.y = 0f;
            if (flatDir.sqrMagnitude < 0.0001f) return;
            Quaternion targetRot = Quaternion.LookRotation(flatDir.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(slerpFactor));
        }

        private bool HasClearSightline(Transform target)
        {
            Vector3 origin = transform.position + Vector3.up * 1.35f;
            Vector3 dest = target.position + Vector3.up * 1.15f;
            Vector3 delta = dest - origin;
            float dist = delta.magnitude;
            if (dist < 0.5f) return true;

            RaycastHit[] hits = Physics.RaycastAll(origin, delta / dist, dist, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null || hit.transform.IsChildOf(transform)) continue;
                if (hit.transform == target || hit.transform.IsChildOf(target)) return true;
                if (hit.collider.GetComponentInParent<MercenaryEnemy>() != null) continue;
                return false;
            }
            return true;
        }


        private void AttachChainsawProp()
        {
            if (_chainsawVisualRoot != null) return;

            Transform handBone = FindHandBone(transform, handBoneName);
            Transform parent = handBone != null ? handBone : transform;

            Transform preMountedChainsaw = FindExistingChainsawChild(parent);
            if (preMountedChainsaw != null)
            {
                _chainsawVisualRoot = preMountedChainsaw;
                _chainsawRestLocalPos = _chainsawVisualRoot.localPosition;
                _chainsawRestLocalRot = _chainsawVisualRoot.localRotation;
                StripPhysicsFromDecor(_chainsawVisualRoot.gameObject);

                _sparkParticles = _chainsawVisualRoot.GetComponentInChildren<ParticleSystem>(true);
                if (_sparkParticles == null)
                {
                    AttachSparksToExistingChainsaw(_chainsawVisualRoot);
                }
                return;
            }

            Transform existingMount = parent.Find("ChainsawMountPoint");
            if (existingMount == null)
            {
                GameObject mountGo = new GameObject("ChainsawMountPoint");
                existingMount = mountGo.transform;
                existingMount.SetParent(parent, false);
            }
            _chainsawMount = existingMount;

            if (handBone != null)
            {
                Vector3 lossy = handBone.lossyScale;
                Vector3 invScale = new Vector3(
                    Mathf.Abs(lossy.x) > 0.0001f ? 1f / lossy.x : 1f,
                    Mathf.Abs(lossy.y) > 0.0001f ? 1f / lossy.y : 1f,
                    Mathf.Abs(lossy.z) > 0.0001f ? 1f / lossy.z : 1f);
                _chainsawMount.localScale = invScale;
                _chainsawMount.localPosition = Vector3.Scale(chainsawLocalOffset, invScale);
                _chainsawMount.localEulerAngles = chainsawLocalEuler;
            }
            else
            {
                _chainsawMount.localScale = Vector3.one;
                _chainsawMount.localPosition = new Vector3(0.36f, 1.05f, 0.42f);
                _chainsawMount.localRotation = Quaternion.identity;
            }

            Transform existingVisual = _chainsawMount.Find("FlandersChainsaw");
            if (existingVisual != null)
            {
                _chainsawVisualRoot = existingVisual;
                _chainsawRestLocalPos = _chainsawVisualRoot.localPosition;
                _chainsawRestLocalRot = _chainsawVisualRoot.localRotation;
                _sparkParticles = _chainsawVisualRoot.GetComponentInChildren<ParticleSystem>(true);
                return;
            }

            if (customChainsawPrefab != null)
            {
                GameObject inst = Instantiate(customChainsawPrefab, _chainsawMount);
                inst.name = "FlandersChainsaw";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.Scale(customChainsawPrefab.transform.localScale, chainsawLocalScale);
                StripPhysicsFromDecor(inst);
                _chainsawVisualRoot = inst.transform;
                _chainsawRestLocalPos = _chainsawVisualRoot.localPosition;
                _chainsawRestLocalRot = _chainsawVisualRoot.localRotation;
                AttachSparksToExistingChainsaw(_chainsawVisualRoot);
                return;
            }

            if (buildProceduralChainsawIfMissing)
            {
                BuildProceduralChainsaw(_chainsawMount);
            }
        }

        private static Transform FindExistingChainsawChild(Transform parent)
        {
            if (parent == null) return null;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child == null) continue;
                string lower = child.name.ToLowerInvariant();
                if (lower.Contains("chainsaw") && lower != "chainsawmountpoint")
                {
                    return child;
                }
            }
            return null;
        }

        private void AttachSparksToExistingChainsaw(Transform sawRoot)
        {
            Vector3 worldTip = sawRoot.position + sawRoot.forward * 0.55f;
            Renderer[] renderers = sawRoot.GetComponentsInChildren<Renderer>(true);
            if (renderers != null && renderers.Length > 0)
            {
                Bounds combined = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    if (renderers[i] != null) combined.Encapsulate(renderers[i].bounds);
                }

                Vector3 dir = combined.center - sawRoot.position;
                if (dir.sqrMagnitude > 0.0001f)
                {
                    dir.Normalize();
                    float halfLen = Vector3.Dot(combined.extents, new Vector3(Mathf.Abs(dir.x), Mathf.Abs(dir.y), Mathf.Abs(dir.z)));
                    worldTip = combined.center + dir * (halfLen * 0.85f);
                }
                else
                {
                    worldTip = combined.center;
                }
            }

            Vector3 localTip = sawRoot.InverseTransformPoint(worldTip);
            CreateSparkEmitter(sawRoot, localTip);
        }

        private void BuildProceduralChainsaw(Transform mount)
        {
            GameObject root = new GameObject("FlandersChainsaw");
            root.transform.SetParent(mount, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = chainsawLocalScale;

            _chainsawVisualRoot = root.transform;
            _chainsawRestLocalPos = Vector3.zero;
            _chainsawRestLocalRot = Quaternion.identity;

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material bodyMat = CreateSimpleMat(lit, new Color(0.86f, 0.16f, 0.09f), 0.35f, 0.1f);      // Classic red-orange chainsaw body
            Material darkMat = CreateSimpleMat(lit, new Color(0.14f, 0.15f, 0.17f), 0.25f, 0.25f);     // Charcoal handles & muffler
            Material chromeMat = CreateSimpleMat(lit, new Color(0.76f, 0.79f, 0.83f), 0.65f, 0.75f);   // Brushed steel blade bar
            Material toothMat = CreateSimpleMat(lit, new Color(0.28f, 0.30f, 0.33f), 0.50f, 0.80f);    // Darkened steel chain teeth
            Material accentMat = CreateSimpleMat(lit, new Color(0.98f, 0.78f, 0.12f), 0.30f, 0.05f);   // Yellow safety stripe/cap

            CreateDecorPrimitive(root.transform, "EngineHousing", PrimitiveType.Cube, new Vector3(0f, 0.04f, 0.05f), Vector3.zero, new Vector3(0.20f, 0.21f, 0.34f), bodyMat);
            CreateDecorPrimitive(root.transform, "StarterCover", PrimitiveType.Cylinder, new Vector3(-0.105f, 0.04f, 0.06f), new Vector3(0f, 0f, 90f), new Vector3(0.13f, 0.02f, 0.13f), darkMat);
            CreateDecorPrimitive(root.transform, "PullHandle", PrimitiveType.Cube, new Vector3(-0.135f, 0.08f, 0.01f), Vector3.zero, new Vector3(0.03f, 0.07f, 0.03f), accentMat);
            CreateDecorPrimitive(root.transform, "Exhaust", PrimitiveType.Cube, new Vector3(0.11f, 0.05f, 0.13f), Vector3.zero, new Vector3(0.05f, 0.10f, 0.11f), darkMat);
            CreateDecorPrimitive(root.transform, "RearHandleTop", PrimitiveType.Cube, new Vector3(0f, 0.09f, -0.17f), Vector3.zero, new Vector3(0.055f, 0.045f, 0.16f), darkMat);
            CreateDecorPrimitive(root.transform, "RearHandleBack", PrimitiveType.Cube, new Vector3(0f, 0.01f, -0.23f), Vector3.zero, new Vector3(0.055f, 0.16f, 0.045f), darkMat);
            CreateDecorPrimitive(root.transform, "RearHandleBottom", PrimitiveType.Cube, new Vector3(0f, -0.05f, -0.15f), Vector3.zero, new Vector3(0.055f, 0.04f, 0.18f), darkMat);
            CreateDecorPrimitive(root.transform, "TopBar", PrimitiveType.Cube, new Vector3(0f, 0.21f, 0.06f), Vector3.zero, new Vector3(0.25f, 0.032f, 0.035f), darkMat);
            CreateDecorPrimitive(root.transform, "TopBarLeft", PrimitiveType.Cube, new Vector3(-0.115f, 0.13f, 0.06f), Vector3.zero, new Vector3(0.03f, 0.16f, 0.035f), darkMat);
            CreateDecorPrimitive(root.transform, "TopBarRight", PrimitiveType.Cube, new Vector3(0.115f, 0.13f, 0.06f), Vector3.zero, new Vector3(0.03f, 0.16f, 0.035f), darkMat);
            CreateDecorPrimitive(root.transform, "HandGuard", PrimitiveType.Cube, new Vector3(0f, 0.18f, 0.18f), new Vector3(-22f, 0f, 0f), new Vector3(0.19f, 0.09f, 0.025f), accentMat);

            CreateDecorPrimitive(root.transform, "GuideBar", PrimitiveType.Cube, new Vector3(0f, 0.03f, 0.50f), Vector3.zero, new Vector3(0.024f, 0.12f, 0.62f), chromeMat);
            CreateDecorPrimitive(root.transform, "GuideBarTip", PrimitiveType.Cylinder, new Vector3(0f, 0.03f, 0.81f), new Vector3(0f, 0f, 90f), new Vector3(0.12f, 0.013f, 0.12f), chromeMat);
            CreateDecorPrimitive(root.transform, "ChainTrack", PrimitiveType.Cube, new Vector3(0f, 0.03f, 0.50f), Vector3.zero, new Vector3(0.032f, 0.135f, 0.61f), darkMat);

            _chainTeeth.Clear();
            const int teethCount = 10;
            for (int i = 0; i < teethCount; i++)
            {
                GameObject tooth = CreateDecorPrimitive(root.transform, $"ChainTooth_{i}", PrimitiveType.Cube, Vector3.zero, Vector3.zero, new Vector3(0.038f, 0.026f, 0.042f), toothMat);
                _chainTeeth.Add(tooth.transform);
            }
            UpdateChainTeethPositions(0f);

            CreateSparkEmitter(root.transform, new Vector3(0f, 0.04f, 0.82f));
        }

        private void CreateSparkEmitter(Transform parent, Vector3 localPos)
        {
            GameObject sparkGo = new GameObject("ChainsawSparks");
            sparkGo.transform.SetParent(parent, false);
            sparkGo.transform.localPosition = localPos;

            Vector3 pLossy = parent.lossyScale;
            sparkGo.transform.localScale = new Vector3(
                Mathf.Abs(pLossy.x) > 0.0001f ? 1f / Mathf.Abs(pLossy.x) : 1f,
                Mathf.Abs(pLossy.y) > 0.0001f ? 1f / Mathf.Abs(pLossy.y) : 1f,
                Mathf.Abs(pLossy.z) > 0.0001f ? 1f / Mathf.Abs(pLossy.z) : 1f);

            _sparkParticles = sparkGo.AddComponent<ParticleSystem>();
            var main = _sparkParticles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.45f;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.34f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.075f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.35f), new Color(1f, 0.42f, 0.08f));
            main.gravityModifier = 1.1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 64;

            var emission = _sparkParticles.emission;
            emission.rateOverTime = 0f;

            var shape = _sparkParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 32f;
            shape.radius = 0.04f;

            var renderer = sparkGo.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                Shader unlit = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Sprites/Default");
                Material sparkMat = new Material(unlit);
                if (sparkMat.HasProperty("_BaseColor")) sparkMat.SetColor("_BaseColor", new Color(1f, 0.78f, 0.22f));
                if (sparkMat.HasProperty("_Color")) sparkMat.SetColor("_Color", new Color(1f, 0.78f, 0.22f));
                renderer.sharedMaterial = sparkMat;
            }
        }

        private void EmitSparks(int count)
        {
            if (_sparkParticles != null && count > 0)
            {
                _sparkParticles.Emit(count);
            }
        }

        private void UpdateTargetRpmFromState()
        {
            if (_enemy == null) return;

            float enrageAdd = _isEnraged ? 0.14f : 0f;
            switch (_enemy.CurrentState)
            {
                case MercenaryEnemy.EnemyAIState.Idle:
                    _targetRpm = 0.20f;
                    break;
                case MercenaryEnemy.EnemyAIState.WindupAttack:
                    _targetRpm = 1.0f;
                    break;
                case MercenaryEnemy.EnemyAIState.HitReaction:
                case MercenaryEnemy.EnemyAIState.HeadStunned:
                case MercenaryEnemy.EnemyAIState.KneeStunned:
                    _targetRpm = 0.18f;
                    break;
                case MercenaryEnemy.EnemyAIState.RecoverAttack:
                    _targetRpm = 0.42f + enrageAdd;
                    break;
                case MercenaryEnemy.EnemyAIState.Chasing:
                    if (_mode == BossCombatMode.Charging)
                        _targetRpm = Mathf.Min(1.0f, 0.88f + enrageAdd);
                    else if (_mode == BossCombatMode.Revving)
                        _targetRpm = Mathf.Min(1.0f, 0.82f + enrageAdd);
                    else
                        _targetRpm = 0.40f + enrageAdd;
                    break;
                default:
                    _targetRpm = 0.25f;
                    break;
            }
        }

        private void UpdateChainsawVisualEffects(float dt)
        {
            _currentRpm = Mathf.MoveTowards(_currentRpm, _targetRpm, 2.8f * dt);

            if (_chainsawVisualRoot != null)
            {
                Vector3 parentLossy = _chainsawVisualRoot.parent != null ? _chainsawVisualRoot.parent.lossyScale : Vector3.one;
                float invParentScale = Mathf.Abs(parentLossy.x) > 0.0001f ? 1f / Mathf.Abs(parentLossy.x) : 1f;
                float vibAmp = Mathf.Lerp(0.002f, 0.011f, _currentRpm) * invParentScale;
                float t = Time.time * Mathf.Lerp(26f, 65f, _currentRpm);
                Vector3 jitter = new Vector3(
                    Mathf.Sin(t * 1.13f) * vibAmp,
                    Mathf.Cos(t * 1.37f) * vibAmp,
                    Mathf.Sin(t * 0.89f) * vibAmp * 0.6f);
                _chainsawVisualRoot.localPosition = _chainsawRestLocalPos + jitter;

                float rollVib = Mathf.Sin(t * 1.25f) * Mathf.Lerp(0.6f, 3.2f, _currentRpm);
                _chainsawVisualRoot.localRotation = _chainsawRestLocalRot * Quaternion.Euler(0f, 0f, rollVib);
            }

            if (_chainTeeth.Count > 0)
            {
                float chainSpeed = Mathf.Lerp(0.4f, 4.2f, _currentRpm);
                _chainCyclePhase = (_chainCyclePhase + chainSpeed * dt) % 1f;
                UpdateChainTeethPositions(_chainCyclePhase);
            }

            if ((_mode == BossCombatMode.Charging || _mode == BossCombatMode.Revving) && Random.value < dt * 10f)
            {
                EmitSparks(2);
            }
        }

        private void UpdateChainTeethPositions(float phaseOffset)
        {
            const float zMin = 0.22f;
            const float zMax = 0.82f;
            const float yTop = 0.105f;
            const float yBottom = -0.045f;

            int count = _chainTeeth.Count;
            for (int i = 0; i < count; i++)
            {
                Transform tooth = _chainTeeth[i];
                if (tooth == null) continue;

                float u = ((i / (float)count) + phaseOffset) % 1f;
                if (u < 0.5f)
                {
                    float seg = u * 2f;
                    tooth.localPosition = new Vector3(0f, yTop, Mathf.Lerp(zMin, zMax, seg));
                }
                else
                {
                    float seg = (u - 0.5f) * 2f;
                    tooth.localPosition = new Vector3(0f, yBottom, Mathf.Lerp(zMax, zMin, seg));
                }
            }
        }


        private void EnsureAudioSources()
        {
            if (s_proceduralIdleLoop == null) s_proceduralIdleLoop = CreateChainsawLoopClip();
            if (s_proceduralRevSurge == null) s_proceduralRevSurge = CreateChainsawRevClip();
            if (s_proceduralSwingRoar == null) s_proceduralSwingRoar = CreateChainsawSwingClip();

            if (_loopSource == null)
            {
                _loopSource = gameObject.AddComponent<AudioSource>();
                _loopSource.playOnAwake = false;
                _loopSource.loop = true;
                _loopSource.spatialBlend = 0.86f;
                _loopSource.rolloffMode = AudioRolloffMode.Logarithmic;
                _loopSource.minDistance = 4.5f;
                _loopSource.maxDistance = 42f;
                _loopSource.dopplerLevel = 0.2f;
            }

            if (_oneShotSource == null)
            {
                _oneShotSource = gameObject.AddComponent<AudioSource>();
                _oneShotSource.playOnAwake = false;
                _oneShotSource.loop = false;
                _oneShotSource.spatialBlend = 0.82f;
                _oneShotSource.rolloffMode = AudioRolloffMode.Logarithmic;
                _oneShotSource.minDistance = 5.5f;
                _oneShotSource.maxDistance = 46f;
            }
        }

        private void StartChainsawLoopAudio()
        {
            if (_loopSource == null) return;
            AudioClip clip = customIdleLoopClip != null ? customIdleLoopClip : s_proceduralIdleLoop;
            if (clip == null) return;

            _loopSource.clip = clip;
            _loopSource.pitch = 0.88f;
            _loopSource.volume = chainsawVolume * 0.55f;
            if (!_loopSource.isPlaying)
            {
                _loopSource.Play();
            }
        }

        private void UpdateChainsawAudio(float dt)
        {
            if (_loopSource == null) return;
            if (!_loopSource.isPlaying && _loopSource.clip != null)
            {
                _loopSource.Play();
            }

            float targetPitch = Mathf.Lerp(0.76f, 1.82f, _currentRpm);
            float targetVol = chainsawVolume * Mathf.Lerp(0.45f, 1.0f, _currentRpm);
            _loopSource.pitch = Mathf.Lerp(_loopSource.pitch, targetPitch, 6f * dt);
            _loopSource.volume = Mathf.Lerp(_loopSource.volume, targetVol, 6f * dt);
        }

        private void UpdateDeadShutdown(float dt)
        {
            _currentRpm = Mathf.MoveTowards(_currentRpm, 0f, 1.4f * dt);
            if (_loopSource != null && _loopSource.isPlaying)
            {
                _loopSource.pitch = Mathf.MoveTowards(_loopSource.pitch, 0.35f, 1.2f * dt);
                _loopSource.volume = Mathf.MoveTowards(_loopSource.volume, 0f, 0.85f * dt);
                if (_loopSource.volume <= 0.01f)
                {
                    _loopSource.Stop();
                }
            }
        }

        private void PauseAudio(bool paused)
        {
            if (_loopSource == null) return;
            if (paused && _loopSource.isPlaying) _loopSource.Pause();
            else if (!paused && !_loopSource.isPlaying && _loopSource.clip != null && _mode != BossCombatMode.Dead) _loopSource.UnPause();
        }

        private void PlayOneShotClip(AudioClip clip, float volScale, float pitch)
        {
            if (clip == null || _oneShotSource == null) return;
            _oneShotSource.pitch = pitch + Random.Range(-0.04f, 0.04f);
            _oneShotSource.PlayOneShot(clip, Mathf.Clamp01(chainsawVolume * volScale));
        }

        private static AudioClip CreateChainsawLoopClip()
        {
            const int sr = 22050;
            const float duration = 1.0f;
            int count = Mathf.RoundToInt(sr * duration);
            float[] data = new float[count];
            var rng = new System.Random(1989);

            // Seamless 2-stroke chainsaw sputter (integer cycles across 1.0s)
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sr;
                float piston = Mathf.Sin(2f * Mathf.PI * 36f * t);
                float buzz1 = Mathf.Sin(2f * Mathf.PI * 108f * t);
                float buzz2 = Mathf.Sin(2f * Mathf.PI * 180f * t);
                float sputter = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 9f * t);
                float saw = (2f * ((t * 72f) % 1f) - 1f);
                float grit = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.22f;

                float sample = (piston * 0.40f + saw * 0.32f + buzz1 * 0.18f + buzz2 * 0.10f + grit) * sputter;
                data[i] = Mathf.Clamp(sample * 0.55f, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("SFX_ChainsawLoop", count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateChainsawRevClip()
        {
            const int sr = 22050;
            const float duration = 0.58f;
            int count = Mathf.RoundToInt(sr * duration);
            float[] data = new float[count];
            float phase = 0f;
            var rng = new System.Random(2005);

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sr;
                float u = t / duration;
                float freq = Mathf.Lerp(78f, 235f, Mathf.Pow(u, 0.72f));
                phase += 2f * Mathf.PI * freq / sr;
                float env = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI);
                float harmonic = Mathf.Sin(phase) * 0.52f + Mathf.Sin(phase * 2.02f) * 0.30f + Mathf.Sin(phase * 3.0f) * 0.18f;
                float grit = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.28f;
                data[i] = Mathf.Clamp((harmonic + grit) * env * 0.8f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_ChainsawRev", count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateChainsawSwingClip()
        {
            const int sr = 22050;
            const float duration = 0.62f;
            int count = Mathf.RoundToInt(sr * duration);
            float[] data = new float[count];
            float phase = 0f;
            var rng = new System.Random(4242);

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sr;
                float u = t / duration;
                float freq = u < 0.45f
                    ? Mathf.Lerp(130f, 275f, u / 0.45f)
                    : Mathf.Lerp(275f, 115f, (u - 0.45f) / 0.55f);
                phase += 2f * Mathf.PI * freq / sr;
                float env = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI);
                float rasp = Mathf.Sign(Mathf.Sin(phase)) * 0.38f + Mathf.Sin(phase * 2.5f) * 0.25f;
                float airWhoosh = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.36f;
                data[i] = Mathf.Clamp((rasp + airWhoosh) * env * 0.85f, -1f, 1f);
            }

            AudioClip clip = AudioClip.Create("SFX_ChainsawSwing", count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        // =====================================================================
        // HELPERS
        // =====================================================================
        private static Transform FindHandBone(Transform root, string preferredName)
        {
            if (root == null) return null;

            if (!string.IsNullOrEmpty(preferredName))
            {
                Transform exact = FindChildRecursive(root, preferredName);
                if (exact != null) return exact;
            }

            for (int i = 0; i < FallbackHandBones.Length; i++)
            {
                Transform candidate = FindChildRecursive(root, FallbackHandBones[i]);
                if (candidate != null) return candidate;
            }
            return null;
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root == null || string.IsNullOrEmpty(targetName)) return null;
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindChildRecursive(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        private static Material CreateSimpleMat(Shader shader, Color color, float smoothness, float metallic)
        {
            Material mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            return mat;
        }

        private static GameObject CreateDecorPrimitive(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }

        private static void StripPhysicsFromDecor(GameObject go)
        {
            foreach (Rigidbody rb in go.GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);
            foreach (Collider col in go.GetComponentsInChildren<Collider>(true)) Destroy(col);
        }
    }
}
