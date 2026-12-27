using System.Collections.Generic;
using UnityEngine;

namespace SimpsonsMercenaries.Data
{
    [CreateAssetMenu(fileName = "Character_", menuName = "Simpsons Mercenaries/Character Profile")]
    public class CharacterProfile : ScriptableObject
    {
        [Header("Identidad")]
        public CharacterId characterId = CharacterId.Homer;
        public string displayName = "Homer Simpson";
        public string re4Counterpart = "Leon S. Kennedy";
        [TextArea(2, 4)]
        public string description = "Balanced Mercenaries loadout modeled on RE4 (2005) Leon: Blacktail handgun, Riot Gun shotgun, Combat Knife, Roundhouse Kick & Suplex.";
        public Color accentColor = new Color(1f, 0.85f, 0.12f);

        [Header("Stats (RE4 2005)")]
        public float maxHealth = 1000f;
        public float walkSpeed = 2.8f;
        public float backwardSpeed = 1.9f;
        public float runSpeed = 5.4f;
        public float turnSpeedDegrees = 165f;
        public float quickTurnDuration = 0.26f;

        [Header("Cargas")]
        public List<WeaponLoadoutEntry> startingWeapons = new List<WeaponLoadoutEntry>();
        public WeaponData knifeWeapon;
        [Min(0)] public int startingFragGrenades = 2;
        [Min(0)] public int startingIncendiaryGrenades = 2;
        [Min(0)] public int startingFlashGrenades = 2;
        public int startingFirstAidSprays = 1;
        public int startingGreenHerbs = 0;

        [Header("Melé para enemigos aturdidos")]
        public MeleeMoveData headStunMelee = new MeleeMoveData
        {
            displayName = "KICK",
            moveType = MeleeMoveType.RoundhouseKick,
            animatorTrigger = "Kick",
            duration = 0.85f,
            impactTime = 0.32f,
            damage = 190f,
            aoeRadius = 3.2f,
            knockbackForce = 11f,
            instantKillNonBoss = false,
            bonusPoints = 200
        };

        public MeleeMoveData kneeStunMelee = new MeleeMoveData
        {
            displayName = "SUPLEX",
            moveType = MeleeMoveType.Suplex,
            animatorTrigger = "GrabSlam",
            duration = 1.15f,
            impactTime = 0.55f,
            damage = 360f,
            aoeRadius = 2.6f,
            knockbackForce = 9f,
            instantKillNonBoss = false,
            bonusPoints = 350
        };

        [Header("Especial (Krauser / Bart)")]
        public SpecialAbilityType specialAbility = SpecialAbilityType.None;
        public string specialDisplayName = "PLAGA ARM";
        public float specialCooldown = 25f;
        public float specialDamage = 2500f;
        public float specialRadius = 4.5f;
        public float specialDashDistance = 5.5f;
        public GameObject specialEffectPrefab;

        [Header("Modelos & Rigs")]
        public GameObject characterModelPrefab;
        public RuntimeAnimatorController animatorController;
        public string rightHandBoneName = "Wrist_R";
        public Vector3 weaponGripLocalOffset = new Vector3(0.04f, 0.02f, 0.08f);
        public Vector3 weaponGripLocalEuler = new Vector3(0f, 90f, 0f);

        [Header("Musica & SFX por Personaje")]
        public AudioClip backgroundMusicClip;
        [Range(0f, 1f)] public float musicVolume = 0.48f;
        public AudioClip stageStartSfx;
        public AudioClip meleeSfx;
        public AudioClip hurtSfx;
        public AudioClip healSfx;
        public AudioClip victorySfx;
        public AudioClip deathSfx;
        public AudioClip gunOverrideSfx;
        public AudioClip specialAbilitySfx;
    }
}
