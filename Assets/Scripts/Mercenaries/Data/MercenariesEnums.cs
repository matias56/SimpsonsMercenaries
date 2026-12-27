using System;
using System.Collections.Generic;
using UnityEngine;

namespace SimpsonsMercenaries.Data
{
    public enum CharacterId
    {
        Homer, // Leon S. Kennedy
        Marge, // Ada Wong
        Bart,  // Jack Krauser
        Apu,   // Albert Wesker
        Lisa   // HUNK
    }

    public enum SpringfieldZoneId
    {
        EvergreenHouses = 1, // Zone1_EvergreenTerrace
        PowerPlant = 2,      // Zone2_PowerPlantParking
        School = 3,          // Zone3_SpringfieldSchool
        KrustyBurger = 4,    // Zone4_KrustyBurgerAndGasGraveyard
        KwikEMart = 5        // Zone5_KwikEMartAndGas
    }

    public enum WeaponCategory
    {
        Handgun,
        Shotgun,
        SMG,
        Rifle,
        Magnum,
        Bow,
        Knife,
        Grenade
    }

    public enum GrenadeType
    {
        None,
        Hand,
        Incendiary,
        Flash
    }

    public enum WeaponVisualShape
    {
        Pistol,
        Shotgun,
        SMG,
        Rifle,
        Magnum,
        Bow,
        Knife,
        Grenade
    }

    public enum MeleeMoveType
    {
        RoundhouseKick, // Homer (Leon)
        Suplex,         // Homer (Leon)
        FanKick,        // Marge (Ada)
        DoubleKick,     // Bart (Krauser)
        ThrustPunch,    // Apu (Wesker)
        ChikyoChagi,    // Apu (Wesker)
        NeckBreaker     // Lisa (HUNK)
    }

    public enum SpecialAbilityType
    {
        None,
        PlagaArmCharge  // Bart (Krauser)
    }

    public enum EnemyStunState
    {
        None,
        HeadStunned,
        KneeStunned
    }

    public enum HitZoneType
    {
        Head,
        Torso,
        Legs
    }

    public enum LootType
    {
        HandgunAmmo,
        ShotgunShells,
        SMGAmmo,
        RifleAmmo,
        MagnumAmmo,
        Arrows,
        HandGrenade,
        IncendiaryGrenade,
        FlashGrenade,
        GreenHerb,
        FirstAidSpray,
        TimeBonus
    }

    [Serializable]
    public struct MeleeMoveData
    {
        public string displayName;
        public MeleeMoveType moveType;
        public string animatorTrigger;
        public float duration;
        public float impactTime;
        public float damage;
        public float aoeRadius;
        public float knockbackForce;
        public bool instantKillNonBoss;
        public int bonusPoints;
    }

    [Serializable]
    public struct WeaponLoadoutEntry
    {
        public WeaponData weapon;
        public int startingMagazine;
        public int startingReserve;
    }
}
