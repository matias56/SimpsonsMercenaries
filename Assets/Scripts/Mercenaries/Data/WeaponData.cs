using UnityEngine;

namespace SimpsonsMercenaries.Data
{
    [CreateAssetMenu(fileName = "Weapon_", menuName = "Simpsons Mercenaries/Weapon Data")]
    public class WeaponData : ScriptableObject
    {
        [Header("Identity")]
        public string weaponId = "blacktail";
        public string displayName = "Blacktail";
        public WeaponCategory category = WeaponCategory.Handgun;
        public GrenadeType grenadeType = GrenadeType.None;
        public LootType ammoLootType = LootType.HandgunAmmo;

        [Header("Animation & Visuals")]
        [Tooltip("0 = Pistol, 1 = Rifle/Shotgun/SMG/Magnum, 2 = Knife/Bow")]
        public int animatorWeaponStyle = 0;
        public WeaponVisualShape placeholderShape = WeaponVisualShape.Pistol;
        public Color placeholderColor = new Color(0.18f, 0.18f, 0.2f);
        public Color laserColor = new Color(1f, 0.08f, 0.08f, 0.9f);
        public Color muzzleFlashColor = new Color(1f, 0.8f, 0.35f);
        public GameObject customModelPrefab;
        public Vector3 modelLocalOffset = Vector3.zero;
        public Vector3 modelLocalEuler = Vector3.zero;
        public Vector3 modelLocalScale = Vector3.one;

        [Header("Ballistics & Damage")]
        public float damage = 95f;
        public float headshotMultiplier = 2.0f;
        public float legMultiplier = 0.85f;
        [Range(0f, 1f)] public float headStunChance = 0.75f;
        [Range(0f, 1f)] public float legStunChance = 0.70f;
        public float knockbackForce = 3.5f;
        [Tooltip("If true, non-lethal hits knock zombies onto the floor (Stunned knockdown) before they stand back up. Automatically active for Shotguns.")]
        public bool knockdownOnHit = false;
        [Tooltip("Extra time in seconds a zombie stays stunned on the floor after knockdown from this weapon (<= 0 uses the enemy's default).")]
        public float floorStunDuration = 0f;
        public float range = 65f;
        public int pelletsPerShot = 1;
        public float spreadAngle = 0.6f;
        public int maxPenetrations = 1;

        [Header("Shotgun Close Blast & Falloff")]
        [Tooltip("Close-range crowd-clearing blast reach for shotguns (<= 0 disables close blast cone).")]
        public float shotgunCloseBlastRange = 6.5f;
        [Tooltip("Horizontal half-angle (degrees) of the close-range shotgun blast cone.")]
        [Range(5f, 65f)] public float shotgunCloseBlastHalfAngle = 30f;
        [Tooltip("Vertical half-angle (degrees) of the close-range shotgun blast cone.")]
        [Range(5f, 55f)] public float shotgunCloseBlastVerticalAngle = 26f;
        [Tooltip("Peak fraction of total shot damage (damage * pelletsPerShot) guaranteed at point-blank center inside the close blast cone.")]
        [Range(0f, 1.5f)] public float shotgunCloseBlastDamageScale = 0.90f;
        [Tooltip("Distance up to which shotgun pellets deal 100% damage before tapering off toward max range.")]
        public float shotgunFullDamageRange = 10f;
        [Tooltip("Minimum damage multiplier for shotgun pellets at max range.")]
        [Range(0.1f, 1f)] public float shotgunMinRangeDamageMultiplier = 0.45f;

        [Header("Fire Rate & Magazine")]
        public bool automatic = false;
        public float fireInterval = 0.24f;
        public int magazineCapacity = 15;
        public float reloadDuration = 1.45f;
        public int pickupAmmoAmount = 15;
        public float cameraRecoilKick = 1.2f;
        public float aimSwayMultiplier = 1.0f;

        [Header("Knife / Grenade Specifics")]
        public float meleeArcAngle = 95f;
        public float meleeReach = 2.4f;
        public float grenadeThrowForce = 16f;
        public float grenadeBlastRadius = 7f;
        public float grenadeFuseTime = 2.1f;
        [Tooltip("Normalized time (0-1) in the Throw animation when the grenade leaves the hand (Homer Throw = ~0.40).")]
        [Range(0f, 0.95f)] public float grenadeReleaseNormalizedTime = 0.40f;
        [Tooltip("Fallback release delay in seconds if the character's Animator does not have a Throw state.")]
        public float grenadeReleaseDelay = 0.85f;
        [Tooltip("Normalized time (0-1) in the Throw animation when control returns after follow-through (Homer Throw = ~0.78).")]
        [Range(0.1f, 1f)] public float grenadeRecoverNormalizedTime = 0.78f;
        [Tooltip("Fallback total throw lock duration in seconds if the character's Animator does not have a Throw state.")]
        public float grenadeThrowDuration = 1.65f;

        public bool IsGun => category != WeaponCategory.Knife && category != WeaponCategory.Grenade;
        public bool UsesLaserSight => IsGun;
        public bool KnocksEnemiesDown => knockdownOnHit || category == WeaponCategory.Shotgun;
    }
}
