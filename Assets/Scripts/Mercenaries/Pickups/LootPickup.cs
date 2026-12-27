using SimpsonsMercenaries.Audio;
using SimpsonsMercenaries.Core;
using SimpsonsMercenaries.Data;
using SimpsonsMercenaries.Player;
using SimpsonsMercenaries.UI;
using UnityEngine;

namespace SimpsonsMercenaries.Pickups
{
    /*Loots en el suelo tras matar enemigos. */
    public class LootPickup : MonoBehaviour, IInteractable
    {
        public LootType lootType = LootType.HandgunAmmo;
        public int amount = 15;
        public WeaponData optionalGrenadeData;
        public float lifetime = 35f;

        private bool _collected;
        private Transform _visual;

        public string PromptLabel => lootType == LootType.TimeBonus
            ? $"+{Mathf.Max(5, amount)}s TIME BONUS"
            : $"TAKE {GetReadableName()}";
        public int PromptPriority => lootType == LootType.TimeBonus ? 85 : 60;
        public Vector3 WorldPosition => transform.position;

        public static LootPickup Spawn(LootPickup prefab, Vector3 position, LootType type, int amount, WeaponData grenadeData = null)
        {
            LootPickup pickup;
            if (prefab != null)
            {
                pickup = Instantiate(prefab, position, Quaternion.identity);
            }
            else
            {
                var go = new GameObject($"Loot_{type}");
                go.transform.position = position;
                var col = go.AddComponent<SphereCollider>();
                col.isTrigger = true;
                col.radius = 0.85f;
                pickup = go.AddComponent<LootPickup>();
            }

            pickup.lootType = type;
            pickup.amount = amount;
            pickup.optionalGrenadeData = grenadeData;
            pickup.BuildVisualIfNeeded();
            return pickup;
        }

        private void Start()
        {
            BuildVisualIfNeeded();
            Destroy(gameObject, lifetime);
        }

        private void Update()
        {
            if (_visual != null)
            {
                _visual.Rotate(0f, (lootType == LootType.TimeBonus ? 95f : 80f) * Time.deltaTime, 0f, Space.World);
                if (lootType == LootType.TimeBonus)
                {
                    Vector3 p = _visual.localPosition;
                    p.y = 0.58f + Mathf.Sin(Time.time * 3.5f) * 0.10f;
                    _visual.localPosition = p;
                }
            }
        }

        public bool CanInteract(GameObject interactor) => !_collected;

        public void Interact(GameObject interactor)
        {
            if (_collected) return;

            if (lootType == LootType.TimeBonus)
            {
                _collected = true;
                int bonusSecs = Mathf.Max(5, amount);
                ProceduralAudioManager.Instance?.PlayTimeBonus();
                if (MercenariesGameManager.Instance != null)
                {
                    MercenariesGameManager.Instance.AddTimeBonus(bonusSecs);
                }
                else
                {
                    MercenariesHUD.ShowRuntimeBanner($"+{bonusSecs} SECONDS!", GetBeamColor(), 1.8f);
                }
                Destroy(gameObject);
                return;
            }

            var inv = interactor != null ? interactor.GetComponent<PlayerInventory>() : null;
            if (inv == null) return;

            _collected = true;
            string msg = inv.AddLoot(lootType, amount, optionalGrenadeData);
            bool special = lootType == LootType.FirstAidSpray || lootType == LootType.GreenHerb;
            ProceduralAudioManager.Instance?.PlayPickup(special);
            if (MercenariesGameManager.Instance != null)
            {
                MercenariesGameManager.Instance.NotifyBanner(msg, GetBeamColor(), 1.35f);
            }
            else
            {
                MercenariesHUD.ShowRuntimeBanner(msg, GetBeamColor(), 1.35f);
            }
            Destroy(gameObject);
        }

        private string GetReadableName()
        {
            switch (lootType)
            {
                case LootType.HandgunAmmo: return $"HANDGUN AMMO ({amount})";
                case LootType.ShotgunShells: return $"SHOTGUN SHELLS ({amount})";
                case LootType.SMGAmmo: return $"TMP AMMO ({amount})";
                case LootType.RifleAmmo: return $"RIFLE AMMO ({amount})";
                case LootType.MagnumAmmo: return $"MAGNUM AMMO ({amount})";
                case LootType.Arrows: return $"PEBBLES ({amount})";
                case LootType.HandGrenade: return "HAND GRENADE";
                case LootType.IncendiaryGrenade: return "INCENDIARY GRENADE";
                case LootType.FlashGrenade: return "FLASH GRENADE";
                case LootType.GreenHerb: return "DONUT";
                case LootType.FirstAidSpray: return "DUFF CAN";
                case LootType.TimeBonus: return $"+{Mathf.Max(5, amount)}s TIME BONUS";
                default: return "ITEM";
            }
        }

        private Color GetBeamColor()
        {
            switch (lootType)
            {
                case LootType.TimeBonus:
                    return new Color(0.20f, 0.94f, 1f);
                case LootType.GreenHerb:
                case LootType.FirstAidSpray:
                    return new Color(0.25f, 1f, 0.4f);
                case LootType.ShotgunShells:
                    return new Color(1f, 0.25f, 0.22f);
                case LootType.HandGrenade:
                case LootType.IncendiaryGrenade:
                case LootType.FlashGrenade:
                    return new Color(1f, 0.65f, 0.15f);
                case LootType.SMGAmmo:
                case LootType.RifleAmmo:
                case LootType.MagnumAmmo:
                    return new Color(0.35f, 0.72f, 1f);
                default:
                    return new Color(1f, 0.92f, 0.28f);
            }
        }

        private void BuildVisualIfNeeded()
        {
            if (_visual != null) return;
            var existing = transform.Find("LootVisual");
            if (existing != null)
            {
                _visual = existing;
                return;
            }

            Color c = GetBeamColor();
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "LootVisual";
            box.transform.SetParent(transform, false);
            if (lootType == LootType.TimeBonus)
            {
                box.transform.localPosition = new Vector3(0f, 0.58f, 0f);
                box.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
                box.transform.localScale = new Vector3(0.36f, 0.36f, 0.36f);
            }
            else
            {
                box.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                box.transform.localScale = new Vector3(0.36f, 0.24f, 0.28f);
            }
            var bc = box.GetComponent<Collider>();
            if (bc != null) Destroy(bc);
            var bmat = new Material(lootType == LootType.TimeBonus ? unlit : lit);
            if (bmat.HasProperty("_BaseColor")) bmat.SetColor("_BaseColor", c);
            if (bmat.HasProperty("_Color")) bmat.SetColor("_Color", c);
            box.GetComponent<Renderer>().sharedMaterial = bmat;
            _visual = box.transform;

            // Classic RE4 vertical glow beam!
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "GlowBeam";
            beam.transform.SetParent(transform, false);
            beam.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            beam.transform.localScale = new Vector3(0.12f, 1.0f, 0.12f);
            var col = beam.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var mat = new Material(unlit);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);
            beam.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }
}
