using System.Collections.Generic;
using UnityEngine;

namespace SimpsonsMercenaries.Player
{
    /*Puente de animación entre el Player y el animador del personaje */
    public class MercenaryAnimatorBridge : MonoBehaviour
    {
        public Animator animator;

        public const string ThrowStateName = "Throw Grenade";
        public const string StabStateName = "Stabbing";
        public const string StunnedStateName = "Stunned";
        public const string GettingUpStateName = "Getting Up";
        public const string GrabSlamStateName = "Grab And Slam";
        public const string HitPistolStateName = "Hit Reaction Pistol";
        public const string HitRifleStateName = "Hit Reaction Rifle";
        public const string DyingStateName = "Dying";
        public const string VictoryStateName = "Victory";

        private static readonly int MoveSpeedHash = Animator.StringToHash("MoveSpeed");
        private static readonly int IsRunningHash = Animator.StringToHash("IsRunning");
        private static readonly int IsAimingHash = Animator.StringToHash("IsAiming");
        private static readonly int WeaponStyleHash = Animator.StringToHash("WeaponStyle");
        private static readonly int StunnedHash = Animator.StringToHash("Stunned");
        private static readonly int FireHash = Animator.StringToHash("Fire");
        private static readonly int KickHash = Animator.StringToHash("Kick");
        private static readonly int GrabSlamHash = Animator.StringToHash("GrabSlam");
        private static readonly int StabHash = Animator.StringToHash("Stab");
        private static readonly int ThrowHash = Animator.StringToHash("Throw");
        private static readonly int HitHash = Animator.StringToHash("Hit");
        private static readonly int DieHash = Animator.StringToHash("Die");
        private static readonly int GetUpHash = Animator.StringToHash("GetUp");
        private static readonly int VictoryHash = Animator.StringToHash("Victory");

        private readonly HashSet<int> _validParamHashes = new HashSet<int>();
        private Animator _cachedAnimator;
        private RuntimeAnimatorController _cachedController;

        private void Awake()
        {
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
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

        public void SetLocomotion(float normalizedSpeed, bool isRunning, bool isAiming, int weaponStyle)
        {
            if (!EnsureReady()) return;
            if (_validParamHashes.Contains(MoveSpeedHash))
                animator.SetFloat(MoveSpeedHash, normalizedSpeed, 0.08f, Time.deltaTime);
            if (_validParamHashes.Contains(IsRunningHash))
                animator.SetBool(IsRunningHash, isRunning);
            if (_validParamHashes.Contains(IsAimingHash))
                animator.SetBool(IsAimingHash, isAiming);
            if (_validParamHashes.Contains(WeaponStyleHash))
                animator.SetInteger(WeaponStyleHash, weaponStyle);
        }

        public void SetLocomotionImmediate(float normalizedSpeed, bool isRunning, bool isAiming, int weaponStyle)
        {
            if (!EnsureReady()) return;
            if (_validParamHashes.Contains(MoveSpeedHash))
                animator.SetFloat(MoveSpeedHash, normalizedSpeed);
            if (_validParamHashes.Contains(IsRunningHash))
                animator.SetBool(IsRunningHash, isRunning);
            if (_validParamHashes.Contains(IsAimingHash))
                animator.SetBool(IsAimingHash, isAiming);
            if (_validParamHashes.Contains(WeaponStyleHash))
                animator.SetInteger(WeaponStyleHash, weaponStyle);
        }

        public void SetStunned(bool stunned)
        {
            if (!EnsureReady()) return;
            if (_validParamHashes.Contains(StunnedHash))
            {
                animator.SetBool(StunnedHash, stunned);
            }
        }

        public bool HasThrowTrigger => EnsureReady() && _validParamHashes.Contains(ThrowHash);
        public bool HasStabTrigger => EnsureReady() && _validParamHashes.Contains(StabHash);
        public bool HasStunnedParam => EnsureReady() && _validParamHashes.Contains(StunnedHash);
        public bool HasGetUpTrigger => EnsureReady() && _validParamHashes.Contains(GetUpHash);
        public bool HasHitTrigger => EnsureReady() && _validParamHashes.Contains(HitHash);
        public bool HasGrabSlamTrigger => EnsureReady() && _validParamHashes.Contains(GrabSlamHash);
        public bool HasDieTrigger => EnsureReady() && _validParamHashes.Contains(DieHash);
        public bool HasVictoryTrigger => EnsureReady() && _validParamHashes.Contains(VictoryHash);

        public void TriggerFire() => SetTriggerSafe(FireHash);
        public void TriggerKick() => SetTriggerSafe(KickHash);
        public void TriggerGrabSlam() => SetTriggerSafe(GrabSlamHash);
        public void TriggerStab() => SetTriggerSafe(StabHash);
        public void TriggerThrow() => SetTriggerSafe(ThrowHash);
        public void TriggerHit() => SetTriggerSafe(HitHash);
        public void TriggerDie() => SetTriggerSafe(DieHash);
        public void TriggerGetUp() => SetTriggerSafe(GetUpHash);
        public void TriggerVictory()
        {
            if (!EnsureReady()) return;
            if (_validParamHashes.Contains(VictoryHash))
            {
                animator.SetTrigger(VictoryHash);
                return;
            }
            int victoryStateHash = Animator.StringToHash(VictoryStateName);
            if (animator.HasState(0, victoryStateHash))
            {
                animator.CrossFadeInFixedTime(victoryStateHash, 0.12f, 0);
            }
        }

        public void ResetVictoryTrigger()
        {
            if (!EnsureReady()) return;
            if (_validParamHashes.Contains(VictoryHash))
            {
                animator.ResetTrigger(VictoryHash);
            }
        }

        public void ResetDieTrigger()
        {
            if (!EnsureReady()) return;
            if (_validParamHashes.Contains(DieHash))
            {
                animator.ResetTrigger(DieHash);
            }
        }

        public void ResetThrowTrigger()
        {
            if (!EnsureReady()) return;
            if (_validParamHashes.Contains(ThrowHash))
            {
                animator.ResetTrigger(ThrowHash);
            }
        }

        public void ResetStabTrigger()
        {
            if (!EnsureReady()) return;
            if (_validParamHashes.Contains(StabHash))
            {
                animator.ResetTrigger(StabHash);
            }
        }

        public void ResetGetUpTrigger()
        {
            if (!EnsureReady()) return;
            if (_validParamHashes.Contains(GetUpHash))
            {
                animator.ResetTrigger(GetUpHash);
            }
        }

        public void ResetHitTrigger()
        {
            if (!EnsureReady()) return;
            if (_validParamHashes.Contains(HitHash))
            {
                animator.ResetTrigger(HitHash);
            }
        }

        public void ResetGrabSlamTrigger()
        {
            if (!EnsureReady()) return;
            if (_validParamHashes.Contains(GrabSlamHash))
            {
                animator.ResetTrigger(GrabSlamHash);
            }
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

        public bool TryGetThrowNormalizedTime(out float normalizedTime)
        {
            return TryGetStateNormalizedTime(ThrowStateName, out normalizedTime)
                || TryGetStateNormalizedTime("Throw", out normalizedTime);
        }

        public bool TryGetStabNormalizedTime(out float normalizedTime)
        {
            return TryGetStateNormalizedTime(StabStateName, out normalizedTime)
                || TryGetStateNormalizedTime("Stab", out normalizedTime);
        }

        public bool TryGetStunnedNormalizedTime(out float normalizedTime)
        {
            return TryGetStateNormalizedTime(StunnedStateName, out normalizedTime);
        }

        public bool TryGetGettingUpNormalizedTime(out float normalizedTime)
        {
            return TryGetStateNormalizedTime(GettingUpStateName, out normalizedTime)
                || TryGetStateNormalizedTime("GetUp", out normalizedTime);
        }

        public bool TryGetHitReactionNormalizedTime(out float normalizedTime)
        {
            return TryGetStateNormalizedTime(HitPistolStateName, out normalizedTime)
                || TryGetStateNormalizedTime(HitRifleStateName, out normalizedTime)
                || TryGetStateNormalizedTime("Hit_Pistol", out normalizedTime)
                || TryGetStateNormalizedTime("Hit_Rifle", out normalizedTime)
                || TryGetStateNormalizedTime("Hit Reaction", out normalizedTime)
                || TryGetStateNormalizedTime("Hit", out normalizedTime);
        }

        public bool TryGetGrabSlamNormalizedTime(out float normalizedTime)
        {
            return TryGetStateNormalizedTime(GrabSlamStateName, out normalizedTime)
                || TryGetStateNormalizedTime("GrabAndSlam", out normalizedTime);
        }

        public bool TryGetDyingNormalizedTime(out float normalizedTime)
        {
            return TryGetStateNormalizedTime(DyingStateName, out normalizedTime)
                || TryGetStateNormalizedTime("Die", out normalizedTime);
        }

        public bool TryGetVictoryNormalizedTime(out float normalizedTime)
        {
            return TryGetStateNormalizedTime(VictoryStateName, out normalizedTime)
                || TryGetStateNormalizedTime("Homer Victory", out normalizedTime);
        }

        public void TriggerByName(string triggerName)
        {
            if (string.IsNullOrEmpty(triggerName)) return;
            SetTriggerSafe(Animator.StringToHash(triggerName));
        }

        private void SetTriggerSafe(int hash)
        {
            if (!EnsureReady()) return;
            if (_validParamHashes.Contains(hash))
            {
                animator.SetTrigger(hash);
            }
        }

        private bool EnsureReady()
        {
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
