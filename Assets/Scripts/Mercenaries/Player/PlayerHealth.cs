using System;
using SimpsonsMercenaries.Core;
using UnityEngine;

namespace SimpsonsMercenaries.Player
{
    public class PlayerHealth : MonoBehaviour, IDamageable
    {
        [Header("Salud (RE4 2005)")]
        public float maxHealth = 1000f;
        public float currentHealth = 1000f;
        public float hitInvulnerabilityDuration = 0.75f;

        public bool IsDead => currentHealth <= 0f;
        public bool IsInvulnerable { get; private set; }
        public float HealthNormalized => maxHealth > 0f ? Mathf.Clamp01(currentHealth / maxHealth) : 0f;

        public event Action<float, float> OnHealthChanged;
        public event Action<DamageInfo> OnDamaged;
        public event Action OnDied;
        public event Action<float> OnHealed;

        private float _invulnTimer;
        private bool _externalInvuln;

        public void Initialize(float maxHp)
        {
            maxHealth = Mathf.Max(100f, maxHp);
            currentHealth = maxHealth;
            _invulnTimer = 0f;
            _externalInvuln = false;
            IsInvulnerable = false;
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }

        public void SetExternalInvulnerable(bool value)
        {
            _externalInvuln = value;
            IsInvulnerable = _externalInvuln || _invulnTimer > 0f;
        }

        private void Update()
        {
            if (_invulnTimer > 0f)
            {
                _invulnTimer -= Time.deltaTime;
                if (_invulnTimer <= 0f)
                {
                    _invulnTimer = 0f;
                }
            }
            IsInvulnerable = _externalInvuln || _invulnTimer > 0f;
        }

        public void TakeDamage(DamageInfo info)
        {
            if (IsDead) return;
            if (MercenariesGameManager.Instance != null && MercenariesGameManager.Instance.IsMatchEndingOrEnded) return;

            float dmg = Mathf.Max(0f, info.amount);
            if (dmg <= 0f) return;

            if (info.isBurn)
            {
                currentHealth = Mathf.Max(0f, currentHealth - dmg);
                OnHealthChanged?.Invoke(currentHealth, maxHealth);
                if (currentHealth <= 0f)
                {
                    OnDied?.Invoke();
                }
                return;
            }

            if (IsInvulnerable) return;

            currentHealth = Mathf.Max(0f, currentHealth - dmg);
            _invulnTimer = hitInvulnerabilityDuration;
            IsInvulnerable = true;

            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            OnDamaged?.Invoke(info);

            if (currentHealth <= 0f)
            {
                OnDied?.Invoke();
            }
        }

        public bool Heal(float amount)
        {
            if (IsDead || currentHealth >= maxHealth - 0.1f) return false;

            float before = currentHealth;
            currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
            float actual = currentHealth - before;
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            OnHealed?.Invoke(actual);
            return actual > 0f;
        }

        public bool FullHeal()
        {
            return Heal(maxHealth);
        }
    }
}
