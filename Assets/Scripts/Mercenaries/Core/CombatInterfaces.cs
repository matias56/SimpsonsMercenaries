using SimpsonsMercenaries.Data;
using UnityEngine;

namespace SimpsonsMercenaries.Core
{
    public struct DamageInfo
    {
        public float amount;
        public HitZoneType hitZone;
        public Vector3 hitPoint;
        public Vector3 hitDirection;
        public float knockbackForce;
        public float headStunChance;
        public float legStunChance;
        public bool knocksDown;
        public float floorStunDuration;
        public WeaponCategory weaponCategory;
        public bool isExplosion;
        public bool isBurn;
        public bool isMelee;
        public bool isKnife;
        public bool isFlash;
        public bool instantKillNonBoss;
        public int bonusStylePoints;
        public GameObject instigator;
    }

    public interface IDamageable
    {
        bool IsDead { get; }
        void TakeDamage(DamageInfo info);
    }

    public interface IInteractable
    {
        string PromptLabel { get; }
        int PromptPriority { get; }
        Vector3 WorldPosition { get; }
        bool CanInteract(GameObject interactor);
        void Interact(GameObject interactor);
    }
}
