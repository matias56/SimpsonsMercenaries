using System;
using System.Collections.Generic;
using SimpsonsMercenaries.Data;
using UnityEngine;

namespace SimpsonsMercenaries.Player
{
    [Serializable]
    public class WeaponSlotState
    {
        public WeaponData weapon;
        public int ammoInMagazine;
        public int reserveAmmo;

        public bool IsGrenade => weapon != null && weapon.category == WeaponCategory.Grenade;
        public bool HasAnyAmmo => weapon != null && (weapon.category == WeaponCategory.Knife || ammoInMagazine > 0 || reserveAmmo > 0);
    }

    public class PlayerInventory : MonoBehaviour
    {
        public List<WeaponSlotState> weaponSlots = new List<WeaponSlotState>();
        public WeaponData knifeWeapon;
        public int equippedIndex;
        [Tooltip("Latas de Duff (Restaura la vida entera con X).")]
        public int firstAidSprays = 1;
        [Tooltip("Donuts (Salud parcial con Z).")]
        public int greenHerbs = 0;
        [Tooltip("Cantidad de salud restaurada con Donuts.")]
        public float lightHealAmount = 350f;

        public int DonutCount => Mathf.Max(0, greenHerbs);
        public int DuffCanCount => Mathf.Max(0, firstAidSprays);

        [Header("Granadas (Cambiar [3] / Lanzar [F])")]
        public GrenadeType selectedGrenadeType = GrenadeType.Hand;
        [Min(0)] public int fragGrenades = 2;
        [Min(0)] public int incendiaryGrenades = 2;
        [Min(0)] public int flashGrenades = 2;

        private static readonly GrenadeType[] GrenadeCycleOrder =
        {
            GrenadeType.Hand,
            GrenadeType.Incendiary,
            GrenadeType.Flash
        };

        public GrenadeType SelectedGrenadeType =>
            selectedGrenadeType == GrenadeType.None ? GrenadeType.Hand : selectedGrenadeType;

        public WeaponSlotState CurrentSlot =>
            (weaponSlots.Count > 0 && equippedIndex >= 0 && equippedIndex < weaponSlots.Count)
                ? weaponSlots[equippedIndex]
                : null;

        public event Action OnInventoryChanged;
        public event Action<WeaponSlotState> OnWeaponEquipped;
        public event Action<GrenadeType> OnSelectedGrenadeChanged;

        public void InitializeFromProfile(CharacterProfile profile)
        {
            weaponSlots.Clear();
            if (profile == null) return;

            knifeWeapon = profile.knifeWeapon;
            firstAidSprays = profile.startingFirstAidSprays;
            greenHerbs = profile.startingGreenHerbs;
            fragGrenades = Mathf.Max(0, profile.startingFragGrenades);
            incendiaryGrenades = Mathf.Max(0, profile.startingIncendiaryGrenades);
            flashGrenades = Mathf.Max(0, profile.startingFlashGrenades);
            if (incendiaryGrenades > fragGrenades && incendiaryGrenades >= flashGrenades)
            {
                selectedGrenadeType = GrenadeType.Incendiary;
            }
            else if (flashGrenades > fragGrenades && flashGrenades > incendiaryGrenades)
            {
                selectedGrenadeType = GrenadeType.Flash;
            }
            else if (fragGrenades > 0)
            {
                selectedGrenadeType = GrenadeType.Hand;
            }
            else if (incendiaryGrenades > 0)
            {
                selectedGrenadeType = GrenadeType.Incendiary;
            }
            else if (flashGrenades > 0)
            {
                selectedGrenadeType = GrenadeType.Flash;
            }
            else if (selectedGrenadeType == GrenadeType.None)
            {
                selectedGrenadeType = GrenadeType.Hand;
            }

            foreach (var entry in profile.startingWeapons)
            {
                if (entry.weapon == null) continue;
                weaponSlots.Add(new WeaponSlotState
                {
                    weapon = entry.weapon,
                    ammoInMagazine = entry.startingMagazine,
                    reserveAmmo = entry.startingReserve
                });
            }

            equippedIndex = 0;
            OnSelectedGrenadeChanged?.Invoke(SelectedGrenadeType);
            OnInventoryChanged?.Invoke();
            if (CurrentSlot != null)
            {
                OnWeaponEquipped?.Invoke(CurrentSlot);
            }
        }

        public bool EquipSlot(int index)
        {
            if (index < 0 || index >= weaponSlots.Count) return false;
            if (index == equippedIndex && CurrentSlot != null) return false;

            equippedIndex = index;
            OnWeaponEquipped?.Invoke(CurrentSlot);
            OnInventoryChanged?.Invoke();
            return true;
        }

        public void CycleWeapon(int delta)
        {
            if (weaponSlots.Count <= 1) return;
            int next = (equippedIndex + delta) % weaponSlots.Count;
            if (next < 0) next += weaponSlots.Count;
            EquipSlot(next);
        }

        public bool EquipFirstGrenade()
        {
            for (int i = 0; i < weaponSlots.Count; i++)
            {
                if (weaponSlots[i].IsGrenade && weaponSlots[i].HasAnyAmmo)
                {
                    return EquipSlot(i);
                }
            }
            return false;
        }


        public GrenadeType CycleGrenadeType()
        {
            GrenadeType current = SelectedGrenadeType;
            int currentIdx = 0;
            for (int i = 0; i < GrenadeCycleOrder.Length; i++)
            {
                if (GrenadeCycleOrder[i] == current)
                {
                    currentIdx = i;
                    break;
                }
            }

            GrenadeType next = GrenadeCycleOrder[(currentIdx + 1) % GrenadeCycleOrder.Length];
            SetSelectedGrenadeType(next);
            return next;
        }

        public void SetSelectedGrenadeType(GrenadeType type)
        {
            if (type == GrenadeType.None) type = GrenadeType.Hand;
            selectedGrenadeType = type;
            OnSelectedGrenadeChanged?.Invoke(selectedGrenadeType);
            OnInventoryChanged?.Invoke();
        }

        public int GetGrenadeCount(GrenadeType type)
        {
            if (type == GrenadeType.None) return 0;

            int total = GetPouchGrenadeCount(type);
            for (int i = 0; i < weaponSlots.Count; i++)
            {
                WeaponSlotState slot = weaponSlots[i];
                if (slot != null && slot.IsGrenade && slot.weapon.grenadeType == type)
                {
                    total += Mathf.Max(0, slot.ammoInMagazine) + Mathf.Max(0, slot.reserveAmmo);
                }
            }
            return total;
        }

        public bool HasGrenade(GrenadeType type) => GetGrenadeCount(type) > 0;

        public bool ConsumeGrenade(GrenadeType type)
        {
            if (type == GrenadeType.None) return false;

            if (GetPouchGrenadeCount(type) > 0)
            {
                AddPouchGrenadeCount(type, -1);
                OnInventoryChanged?.Invoke();
                return true;
            }

            for (int i = 0; i < weaponSlots.Count; i++)
            {
                WeaponSlotState slot = weaponSlots[i];
                if (slot == null || !slot.IsGrenade || slot.weapon.grenadeType != type) continue;

                if (slot.ammoInMagazine > 0)
                {
                    slot.ammoInMagazine--;
                }
                else if (slot.reserveAmmo > 0)
                {
                    slot.reserveAmmo--;
                }
                else
                {
                    continue;
                }

                if (slot.ammoInMagazine == 0 && slot.reserveAmmo > 0)
                {
                    slot.ammoInMagazine = 1;
                    slot.reserveAmmo--;
                }

                OnInventoryChanged?.Invoke();
                return true;
            }

            return false;
        }

        public void AddGrenades(GrenadeType type, int amount)
        {
            if (type == GrenadeType.None || amount <= 0) return;
            AddPouchGrenadeCount(type, amount);
            OnInventoryChanged?.Invoke();
        }

        public static string GetGrenadeDisplayName(GrenadeType type)
        {
            switch (type)
            {
                case GrenadeType.Incendiary: return "Incendiary Grenade";
                case GrenadeType.Flash: return "Flash Grenade";
                default: return "Frag Grenade";
            }
        }

        public static string GetGrenadeShortName(GrenadeType type)
        {
            switch (type)
            {
                case GrenadeType.Incendiary: return "INCENDIARY";
                case GrenadeType.Flash: return "FLASH";
                default: return "FRAG";
            }
        }

        private int GetPouchGrenadeCount(GrenadeType type)
        {
            switch (type)
            {
                case GrenadeType.Hand: return fragGrenades;
                case GrenadeType.Incendiary: return incendiaryGrenades;
                case GrenadeType.Flash: return flashGrenades;
                default: return 0;
            }
        }

        private void AddPouchGrenadeCount(GrenadeType type, int delta)
        {
            switch (type)
            {
                case GrenadeType.Hand:
                    fragGrenades = Mathf.Max(0, fragGrenades + delta);
                    break;
                case GrenadeType.Incendiary:
                    incendiaryGrenades = Mathf.Max(0, incendiaryGrenades + delta);
                    break;
                case GrenadeType.Flash:
                    flashGrenades = Mathf.Max(0, flashGrenades + delta);
                    break;
            }
        }

        public bool CanReloadCurrent()
        {
            var slot = CurrentSlot;
            if (slot == null || slot.weapon == null || !slot.weapon.IsGun) return false;
            return slot.ammoInMagazine < slot.weapon.magazineCapacity && slot.reserveAmmo > 0;
        }

        public int CompleteReloadCurrent()
        {
            var slot = CurrentSlot;
            if (slot == null || slot.weapon == null || !slot.weapon.IsGun) return 0;

            int needed = slot.weapon.magazineCapacity - slot.ammoInMagazine;
            int loaded = Mathf.Min(needed, slot.reserveAmmo);
            slot.ammoInMagazine += loaded;
            slot.reserveAmmo -= loaded;
            OnInventoryChanged?.Invoke();
            return loaded;
        }

        public bool ConsumeRoundFromCurrent()
        {
            var slot = CurrentSlot;
            if (slot == null || slot.weapon == null) return false;
            if (slot.weapon.category == WeaponCategory.Knife) return true;

            if (slot.IsGrenade)
            {
                if (slot.ammoInMagazine > 0)
                {
                    slot.ammoInMagazine--;
                }
                else if (slot.reserveAmmo > 0)
                {
                    slot.reserveAmmo--;
                }
                else
                {
                    return false;
                }

                if (slot.ammoInMagazine == 0 && slot.reserveAmmo > 0)
                {
                    slot.ammoInMagazine = 1;
                    slot.reserveAmmo--;
                }
                OnInventoryChanged?.Invoke();
                return true;
            }

            if (slot.ammoInMagazine <= 0) return false;
            slot.ammoInMagazine--;
            OnInventoryChanged?.Invoke();
            return true;
        }

        public WeaponSlotState FindWeaponSlotByAmmoType(LootType ammoType)
        {
            for (int i = 0; i < weaponSlots.Count; i++)
            {
                WeaponSlotState slot = weaponSlots[i];
                if (slot != null && slot.weapon != null && slot.weapon.ammoLootType == ammoType)
                {
                    return slot;
                }
            }
            return null;
        }

        public int GetTotalAmmoCount(LootType ammoType)
        {
            int total = 0;
            for (int i = 0; i < weaponSlots.Count; i++)
            {
                WeaponSlotState slot = weaponSlots[i];
                if (slot != null && slot.weapon != null && slot.weapon.ammoLootType == ammoType)
                {
                    total += Mathf.Max(0, slot.ammoInMagazine) + Mathf.Max(0, slot.reserveAmmo);
                }
            }
            return total;
        }

        public bool TryUseLightHeal(PlayerHealth health, out string usedItemName)
        {
            usedItemName = "Donut";
            if (health == null || health.IsDead || health.HealthNormalized >= 0.999f || greenHerbs <= 0)
            {
                return false;
            }

            if (health.Heal(Mathf.Max(50f, lightHealAmount)))
            {
                greenHerbs--;
                OnInventoryChanged?.Invoke();
                return true;
            }
            return false;
        }

        public bool TryUseHeavyHeal(PlayerHealth health, out string usedItemName)
        {
            usedItemName = "Duff Can";
            if (health == null || health.IsDead || health.HealthNormalized >= 0.999f || firstAidSprays <= 0)
            {
                return false;
            }

            if (health.FullHeal())
            {
                firstAidSprays--;
                OnInventoryChanged?.Invoke();
                return true;
            }
            return false;
        }

        public bool TryUseHealingItem(PlayerHealth health, out string usedItemName)
        {
            usedItemName = string.Empty;
            if (health == null || health.IsDead || health.HealthNormalized >= 0.999f) return false;

            if (greenHerbs > 0 && (health.HealthNormalized > 0.45f || firstAidSprays <= 0))
            {
                if (TryUseLightHeal(health, out usedItemName)) return true;
            }

            if (firstAidSprays > 0)
            {
                if (TryUseHeavyHeal(health, out usedItemName)) return true;
            }

            if (greenHerbs > 0)
            {
                if (TryUseLightHeal(health, out usedItemName)) return true;
            }

            return false;
        }

        public string AddLoot(LootType lootType, int amount, WeaponData optionalGrenadeData = null)
        {
            switch (lootType)
            {
                case LootType.FirstAidSpray:
                    firstAidSprays += Mathf.Max(1, amount);
                    OnInventoryChanged?.Invoke();
                    return $"+{Mathf.Max(1, amount)} DUFF CAN";

                case LootType.GreenHerb:
                    greenHerbs += Mathf.Max(1, amount);
                    OnInventoryChanged?.Invoke();
                    return $"+{Mathf.Max(1, amount)} DONUT";
            }

            for (int i = 0; i < weaponSlots.Count; i++)
            {
                var slot = weaponSlots[i];
                if (slot.weapon != null && slot.weapon.ammoLootType == lootType)
                {
                    if (slot.IsGrenade)
                    {
                        if (slot.ammoInMagazine == 0)
                        {
                            slot.ammoInMagazine = 1;
                            slot.reserveAmmo += Mathf.Max(0, amount - 1);
                        }
                        else
                        {
                            slot.reserveAmmo += Mathf.Max(1, amount);
                        }
                        OnInventoryChanged?.Invoke();
                        return $"+{Mathf.Max(1, amount)} {slot.weapon.displayName.ToUpper()}";
                    }
                    else
                    {
                        int add = amount > 0 ? amount : slot.weapon.pickupAmmoAmount;
                        slot.reserveAmmo += add;
                        OnInventoryChanged?.Invoke();
                        return $"+{add} {slot.weapon.displayName.ToUpper()} AMMO";
                    }
                }
            }

            if (lootType == LootType.HandGrenade || lootType == LootType.IncendiaryGrenade || lootType == LootType.FlashGrenade)
            {
                GrenadeType pickedType = lootType == LootType.IncendiaryGrenade
                    ? GrenadeType.Incendiary
                    : (lootType == LootType.FlashGrenade ? GrenadeType.Flash : GrenadeType.Hand);
                int qty = Mathf.Max(1, amount);
                AddGrenades(pickedType, qty);
                return $"+{qty} {GetGrenadeDisplayName(pickedType).ToUpper()}";
            }

            if (optionalGrenadeData != null && optionalGrenadeData.category == WeaponCategory.Grenade)
            {
                weaponSlots.Add(new WeaponSlotState
                {
                    weapon = optionalGrenadeData,
                    ammoInMagazine = 1,
                    reserveAmmo = Mathf.Max(0, amount - 1)
                });
                OnInventoryChanged?.Invoke();
                return $"+{Mathf.Max(1, amount)} {optionalGrenadeData.displayName.ToUpper()}";
            }

            WeaponSlotState preferredSlot = CurrentSlot != null && CurrentSlot.weapon != null && CurrentSlot.weapon.IsGun
                ? CurrentSlot
                : null;
            if (preferredSlot != null)
            {
                int add = Mathf.Max(5, preferredSlot.weapon.pickupAmmoAmount / 2);
                preferredSlot.reserveAmmo += add;
                OnInventoryChanged?.Invoke();
                return $"+{add} {preferredSlot.weapon.displayName.ToUpper()} AMMO";
            }

            for (int i = 0; i < weaponSlots.Count; i++)
            {
                var slot = weaponSlots[i];
                if (slot.weapon != null && slot.weapon.IsGun)
                {
                    int add = Mathf.Max(5, slot.weapon.pickupAmmoAmount / 2);
                    slot.reserveAmmo += add;
                    OnInventoryChanged?.Invoke();
                    return $"+{add} {slot.weapon.displayName.ToUpper()} AMMO";
                }
            }

            return "AMMO";
        }
    }
}
