using System.Collections.Generic;
using UnityEngine;

namespace SimpsonsMercenaries.Enemies
{
    /* Controlador de estados de enemigos */
    public class ZombieAnimatorBridge : MonoBehaviour
    {
        public Animator animator;

        public const string IdleStateName = "Idle";
        public const string WalkStateName = "Walk";
        public const string AttackStateName = "Punching";
        public const string AttackFallbackStateName = "Attack";
        public const string ReactionHitStateName = "Reaction Hit";
        public const string StaggerStateName = "Stagger";
        public const string DizzyStateName = "Dizzy";
        public const string KneelingStateName = "Kneeling";
        public const string StunnedStateName = "Stunned";
        public const string FallStateName = "Fall";
        public const string StandUpStateName = "Stand Up";
        public const string StandUpBackStateName = "Stand Up Back";
        public const string DyingStateName = "Dying";
        public const string Dying2StateName = "Dying 2";

        private static readonly int MoveSpeedHash = Animator.StringToHash("MoveSpeed");
        private static readonly int MoveAnimSpeedHash = Animator.StringToHash("MoveAnimSpeed");
        private static readonly int AttackSpeedHash = Animator.StringToHash("AttackSpeed");
        private static readonly int IsDizzyHash = Animator.StringToHash("IsDizzy");
        private static readonly int IsKneelingHash = Animator.StringToHash("IsKneeling");
        private static readonly int IsKnockedDownHash = Animator.StringToHash("IsKnockedDown");
        private static readonly int IsFallingHash = Animator.StringToHash("IsFalling");
        private static readonly int DeathVariantHash = Animator.StringToHash("DeathVariant");
        private static readonly int AttackHash = Animator.StringToHash("Attack");
        private static readonly int HitHash = Animator.StringToHash("Hit");
        private static readonly int StandUpHash = Animator.StringToHash("StandUp");
        private static readonly int StandUpBackHash = Animator.StringToHash("StandUpBack");
        private static readonly int DieHash = Animator.StringToHash("Die");

        private readonly HashSet<int> _validParamHashes = new HashSet<int>();
        private Animator _cachedAnimator;
        private RuntimeAnimatorController _cachedController;

        public bool IsReady => EnsureReady();
        public bool HasAttackTrigger => EnsureReady() && _validParamHashes.Contains(AttackHash);
        public bool HasHitTrigger => EnsureReady() && _validParamHashes.Contains(HitHash);
        public bool HasStandUpTrigger => EnsureReady() && _validParamHashes.Contains(StandUpHash);
        public bool HasStandUpBackTrigger => EnsureReady() && _validParamHashes.Contains(StandUpBackHash);
        public bool HasDieTrigger => EnsureReady() && _validParamHashes.Contains(DieHash);
        public bool HasKnockedDownParam => EnsureReady() && _validParamHashes.Contains(IsKnockedDownHash);
        public bool HasFallingParam => EnsureReady() && _validParamHashes.Contains(IsFallingHash);
        public bool HasMoveAnimSpeedParam => EnsureReady() && _validParamHashes.Contains(MoveAnimSpeedHash);
        public bool HasAttackSpeedParam => EnsureReady() && _validParamHashes.Contains(AttackSpeedHash);

        private void Awake()
        {
            if (animator == null)
            {
                animator = GetComponent<Animator>();
                if (animator == null) animator = GetComponentInChildren<Animator>(true);
            }
            if (animator != null)
            {
                animator.applyRootMotion = false;
            }
            InvalidateParameterCache();
        }

        public void SetAnimator(Animator newAnimator, RuntimeAnimatorController fallbackController = null)
        {
            animator = newAnimator;
            InvalidateParameterCache();
            if (animator == null) return;
            animator.applyRootMotion = false;
            if (animator.runtimeAnimatorController == null && fallbackController != null)
            {
                animator.runtimeAnimatorController = fallbackController;
            }
        }

        public void SetMoveSpeed(float normalizedSpeed)
        {
            if (!EnsureReady()) return;
            if (_validParamHashes.Contains(MoveSpeedHash))
            {
                animator.SetFloat(MoveSpeedHash, Mathf.Max(0f, normalizedSpeed), 0.1f, Time.deltaTime);
            }
        }

        public void SetMoveSpeedImmediate(float normalizedSpeed)
        {
            if (!EnsureReady()) return;
            if (_validParamHashes.Contains(MoveSpeedHash))
            {
                animator.SetFloat(MoveSpeedHash, Mathf.Max(0f, normalizedSpeed));
            }
        }

        public void SetMoveAnimSpeed(float speedMultiplier)
        {
            if (!EnsureReady()) return;
            if (_validParamHashes.Contains(MoveAnimSpeedHash))
            {
                animator.SetFloat(MoveAnimSpeedHash, Mathf.Clamp(speedMultiplier, 0.25f, 3.0f));
            }
        }

        public void SetAttackSpeed(float speedMultiplier)
        {
            if (!EnsureReady()) return;
            if (_validParamHashes.Contains(AttackSpeedHash))
            {
                animator.SetFloat(AttackSpeedHash, Mathf.Clamp(speedMultiplier, 0.25f, 3.0f));
            }
        }

        public void SetStatusFlags(bool dizzy, bool kneeling, bool knockedDown, bool falling)
        {
            if (!EnsureReady()) return;
            if (_validParamHashes.Contains(IsDizzyHash)) animator.SetBool(IsDizzyHash, dizzy);
            if (_validParamHashes.Contains(IsKneelingHash)) animator.SetBool(IsKneelingHash, kneeling);
            if (_validParamHashes.Contains(IsKnockedDownHash)) animator.SetBool(IsKnockedDownHash, knockedDown);
            if (_validParamHashes.Contains(IsFallingHash)) animator.SetBool(IsFallingHash, falling);
        }

        public void ClearAllStatusFlags() => SetStatusFlags(false, false, false, false);

        public void CrossFadeToIdle(float transitionDuration = 0.15f)
        {
            if (!EnsureReady()) return;
            ClearAllStatusFlags();
            ResetAttackTrigger();
            ResetHitTrigger();
            ResetStandUpTrigger();
            SetMoveSpeedImmediate(0f);

            int idleHash = Animator.StringToHash(IdleStateName);
            if (animator.HasState(0, idleHash))
            {
                animator.CrossFadeInFixedTime(idleHash, transitionDuration, 0);
            }
        }

        public void SetDeathVariant(int variant)
        {
            if (!EnsureReady()) return;
            if (_validParamHashes.Contains(DeathVariantHash))
            {
                animator.SetInteger(DeathVariantHash, variant);
            }
        }

        public void TriggerAttack() => SetTriggerSafe(AttackHash);
        public void TriggerHit() => SetTriggerSafe(HitHash);
        public void TriggerStandUp() => SetTriggerSafe(StandUpHash);
        public void TriggerStandUpBack() => SetTriggerSafe(StandUpBackHash);
        public void TriggerDie() => SetTriggerSafe(DieHash);

        public void ResetAttackTrigger() => ResetTriggerSafe(AttackHash);
        public void ResetHitTrigger() => ResetTriggerSafe(HitHash);
        public void ResetStandUpTrigger()
        {
            ResetTriggerSafe(StandUpHash);
            ResetTriggerSafe(StandUpBackHash);
        }

        public bool TryGetStateNormalizedTime(string stateName, out float normalizedTime, int layer = 0)
        {
            normalizedTime = 0f;
            if (string.IsNullOrEmpty(stateName) || !EnsureReady() || layer < 0 || layer >= animator.layerCount)
            {
                return false;
            }

            if (animator.IsInTransition(layer))
            {
                AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(layer);
                if (next.IsName(stateName))
                {
                    normalizedTime = next.normalizedTime;
                    return true;
                }
            }

            AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(layer);
            if (current.IsName(stateName))
            {
                normalizedTime = current.normalizedTime;
                return true;
            }

            return false;
        }

        public bool TryGetAttackNormalizedTime(out float normalizedTime) =>
            TryGetStateNormalizedTime(AttackStateName, out normalizedTime) ||
            TryGetStateNormalizedTime(AttackFallbackStateName, out normalizedTime);

        public bool TryGetReactionHitNormalizedTime(out float normalizedTime) =>
            TryGetStateNormalizedTime(ReactionHitStateName, out normalizedTime) ||
            TryGetStateNormalizedTime(StaggerStateName, out normalizedTime);

        public bool TryGetKnockdownNormalizedTime(out float normalizedTime) =>
            TryGetStateNormalizedTime(StunnedStateName, out normalizedTime) ||
            TryGetStateNormalizedTime(FallStateName, out normalizedTime);

        public bool TryGetStandUpNormalizedTime(out float normalizedTime) =>
            TryGetStateNormalizedTime(StandUpStateName, out normalizedTime) ||
            TryGetStateNormalizedTime(StandUpBackStateName, out normalizedTime);

        public bool TryGetDyingNormalizedTime(out float normalizedTime) =>
            TryGetStateNormalizedTime(DyingStateName, out normalizedTime) ||
            TryGetStateNormalizedTime(Dying2StateName, out normalizedTime);

        private void SetTriggerSafe(int hash)
        {
            if (!EnsureReady()) return;
            if (_validParamHashes.Contains(hash))
            {
                animator.SetTrigger(hash);
            }
        }

        private void ResetTriggerSafe(int hash)
        {
            if (!EnsureReady()) return;
            if (_validParamHashes.Contains(hash))
            {
                animator.ResetTrigger(hash);
            }
        }

        private bool EnsureReady()
        {
            if (animator == null)
            {
                animator = GetComponent<Animator>();
                if (animator == null) animator = GetComponentInChildren<Animator>(true);
            }

            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
            {
                return false;
            }

            if (!animator.isInitialized)
            {
                return false;
            }

            if (_cachedAnimator != animator || _cachedController != animator.runtimeAnimatorController)
            {
                RebuildParameterCache();
            }

            return true;
        }

        private void RebuildParameterCache()
        {
            _validParamHashes.Clear();
            _cachedAnimator = animator;
            _cachedController = animator != null ? animator.runtimeAnimatorController : null;

            if (animator == null || _cachedController == null) return;

            AnimatorControllerParameter[] parameters = animator.parameters;
            if (parameters == null) return;

            for (int i = 0; i < parameters.Length; i++)
            {
                _validParamHashes.Add(parameters[i].nameHash);
            }
        }

        private void InvalidateParameterCache()
        {
            _validParamHashes.Clear();
            _cachedAnimator = null;
            _cachedController = null;
        }
    }
}
