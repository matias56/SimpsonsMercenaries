using UnityEngine;

namespace SimpsonsMercenaries.Data
{
    [CreateAssetMenu(fileName = "Enemy_", menuName = "Simpsons Mercenaries/Enemy Archetype")]
    public class EnemyArchetypeData : ScriptableObject
    {
        [Header("Identidad")]
        public string archetypeId = "ganado";
        public string displayName = "Ganado";
        public bool isMiniBoss = false;

        [Header("Vida y Velocidad")]
        public float maxHealth = 280f;
        public int baseScore = 300;
        public float moveSpeed = 3.2f;
        public float chaseAcceleration = 8f;
        public float stoppingDistance = 1.65f;

        [Header("Ataques")]
        public float attackDamage = 150f;
        public float attackRange = 2.0f;
        public float attackWindup = 0.52f;
        public float attackCooldown = 1.35f;

        [Header("Aturdimiento")]
        public float stunDuration = 3.6f;
        public bool immuneToInstantKillMelee = false;
        public float knockbackResistance = 0f;

        [Header("Placeholders (Opcionales)")]
        public Vector3 modelScale = Vector3.one;
        public Color torsoColor = new Color(0.32f, 0.36f, 0.28f);
        public Color headColor = new Color(0.95f, 0.80f, 0.20f); // Simpsons yellow!
        public Color legsColor = new Color(0.18f, 0.22f, 0.34f);
        public Color weaponColor = new Color(0.65f, 0.2f, 0.15f);
        public GameObject customModelPrefab;

        [Header("Premios")]
        [Range(0f, 1f)] public float lootDropChance = 0.38f;
    }
}
