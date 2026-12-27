using System;
using System.Collections.Generic;
using SimpsonsMercenaries.Data;
using UnityEngine;

namespace SimpsonsMercenaries.Core
{
    /*Sistema de prograso mediante estrellas y personajes desbloqueables */
    public static class MercenariesGameSession
    {
        public const string MenuSceneName = "Menu";
        public const string GameplaySceneName = "Springfield";

        private const string PrefVolumeKey = "SM_Settings_MasterVolume";
        private const string PrefResWidthKey = "SM_Settings_ResWidth";
        private const string PrefResHeightKey = "SM_Settings_ResHeight";
        private const string PrefFullscreenKey = "SM_Settings_Fullscreen";
        private const string PrefBestStarsPrefix = "SM_Prog_BestStars_";
        private const string PrefBestScorePrefix = "SM_Prog_BestScore_";
        private const string PrefForceUnlockPrefix = "SM_Prog_ForceUnlock_";


        public static readonly CharacterId[] CharacterOrder =
        {
            CharacterId.Homer,
            CharacterId.Marge,
            CharacterId.Bart,
            CharacterId.Apu,
            CharacterId.Lisa
        };


        public static readonly SpringfieldZoneId[] StageOrder =
        {
            SpringfieldZoneId.EvergreenHouses,
            SpringfieldZoneId.School,
            SpringfieldZoneId.PowerPlant,
            SpringfieldZoneId.KrustyBurger,
            SpringfieldZoneId.KwikEMart
        };

        public static CharacterId SelectedCharacter { get; private set; } = CharacterId.Homer;
        public static SpringfieldZoneId SelectedZone { get; private set; } = SpringfieldZoneId.EvergreenHouses;
        public static bool LaunchedFromMenu { get; private set; }

        public static float MasterVolume
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(PrefVolumeKey, 0.85f));
            set
            {
                float clamped = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(PrefVolumeKey, clamped);
                PlayerPrefs.Save();
                AudioListener.volume = clamped;
            }
        }

        public static bool IsFullscreen
        {
            get => PlayerPrefs.GetInt(PrefFullscreenKey, Screen.fullScreen ? 1 : 0) != 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplySavedSettingsOnStartup()
        {
            AudioListener.volume = MasterVolume;

            if (PlayerPrefs.HasKey(PrefResWidthKey) && PlayerPrefs.HasKey(PrefResHeightKey))
            {
                int w = PlayerPrefs.GetInt(PrefResWidthKey, Screen.width);
                int h = PlayerPrefs.GetInt(PrefResHeightKey, Screen.height);
                bool full = IsFullscreen;
                if (w >= 640 && h >= 480)
                {
                    Screen.SetResolution(w, h, full ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
                }
            }
        }

        public static void SetSelectionForLaunch(CharacterId character, SpringfieldZoneId zone)
        {
            SelectedCharacter = character;
            SelectedZone = zone;
            LaunchedFromMenu = true;
        }

        public static void ClearMenuLaunchFlag()
        {
            LaunchedFromMenu = false;
        }


        public static bool IsCharacterUnlocked(CharacterId id)
        {
            if (id == CharacterId.Homer) return true;
            if (PlayerPrefs.GetInt(PrefForceUnlockPrefix + id, 0) != 0) return true;

            if (TryGetPrerequisiteCharacter(id, out CharacterId prereq))
            {
                return GetBestStars(prereq) >= 5;
            }

            return true;
        }

        public static bool TryGetPrerequisiteCharacter(CharacterId id, out CharacterId prerequisite)
        {
            for (int i = 1; i < CharacterOrder.Length; i++)
            {
                if (CharacterOrder[i] == id)
                {
                    prerequisite = CharacterOrder[i - 1];
                    return true;
                }
            }
            prerequisite = CharacterId.Homer;
            return false;
        }

        public static bool TryGetNextCharacter(CharacterId id, out CharacterId nextCharacter)
        {
            for (int i = 0; i < CharacterOrder.Length - 1; i++)
            {
                if (CharacterOrder[i] == id)
                {
                    nextCharacter = CharacterOrder[i + 1];
                    return true;
                }
            }
            nextCharacter = CharacterId.Lisa;
            return false;
        }

        public static int GetBestStars(CharacterId id)
        {
            return Mathf.Clamp(PlayerPrefs.GetInt(PrefBestStarsPrefix + id, 0), 0, 5);
        }

        public static int GetBestScore(CharacterId id)
        {
            return Mathf.Max(0, PlayerPrefs.GetInt(PrefBestScorePrefix + id, 0));
        }

        public static bool RecordMatchVictory(CharacterId id, int score, int stars, out CharacterId newlyUnlocked)
        {
            newlyUnlocked = CharacterId.Homer;
            bool unlockedNext = false;

            CharacterId nextChar = CharacterId.Homer;
            bool hasNext = TryGetNextCharacter(id, out nextChar);
            bool nextWasUnlocked = hasNext && IsCharacterUnlocked(nextChar);

            int prevStars = GetBestStars(id);
            int prevScore = GetBestScore(id);
            int clampedStars = Mathf.Clamp(stars, 1, 5);

            if (clampedStars > prevStars)
            {
                PlayerPrefs.SetInt(PrefBestStarsPrefix + id, clampedStars);
            }
            if (score > prevScore)
            {
                PlayerPrefs.SetInt(PrefBestScorePrefix + id, score);
            }
            PlayerPrefs.Save();

            if (hasNext && !nextWasUnlocked && IsCharacterUnlocked(nextChar))
            {
                newlyUnlocked = nextChar;
                unlockedNext = true;
            }

            return unlockedNext;
        }

        public static string GetUnlockRequirementLabel(CharacterId id)
        {
            if (IsCharacterUnlocked(id)) return "UNLOCKED";
            if (TryGetPrerequisiteCharacter(id, out CharacterId prereq))
            {
                return $"GET 5★ WITH {GetCharacterShortName(prereq).ToUpper()}";
            }
            return "LOCKED";
        }

        public static void ResetAllProgression()
        {
            for (int i = 0; i < CharacterOrder.Length; i++)
            {
                CharacterId id = CharacterOrder[i];
                PlayerPrefs.DeleteKey(PrefBestStarsPrefix + id);
                PlayerPrefs.DeleteKey(PrefBestScorePrefix + id);
                PlayerPrefs.DeleteKey(PrefForceUnlockPrefix + id);
            }
            PlayerPrefs.Save();
        }

        public static void UnlockAllCharactersForTesting()
        {
            for (int i = 0; i < CharacterOrder.Length; i++)
            {
                PlayerPrefs.SetInt(PrefForceUnlockPrefix + CharacterOrder[i], 1);
            }
            PlayerPrefs.Save();
        }


        public static List<Vector2Int> GetSupportedResolutions()
        {
            var list = new List<Vector2Int>();
            var seen = new HashSet<long>();

            Resolution[] native = Screen.resolutions;
            if (native != null)
            {
                for (int i = 0; i < native.Length; i++)
                {
                    int w = native[i].width;
                    int h = native[i].height;
                    if (w < 800 || h < 600) continue;
                    long key = ((long)w << 32) | (uint)h;
                    if (seen.Add(key))
                    {
                        list.Add(new Vector2Int(w, h));
                    }
                }
            }

            if (list.Count == 0)
            {
                list.Add(new Vector2Int(1280, 720));
                list.Add(new Vector2Int(1600, 900));
                list.Add(new Vector2Int(1920, 1080));
            }

            long curKey = ((long)Screen.width << 32) | (uint)Screen.height;
            if (Screen.width >= 640 && Screen.height >= 480 && seen.Add(curKey))
            {
                list.Add(new Vector2Int(Screen.width, Screen.height));
            }

            list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return list;
        }

        public static void ApplyResolution(int width, int height, bool fullscreen)
        {
            width = Mathf.Max(640, width);
            height = Mathf.Max(480, height);
            PlayerPrefs.SetInt(PrefResWidthKey, width);
            PlayerPrefs.SetInt(PrefResHeightKey, height);
            PlayerPrefs.SetInt(PrefFullscreenKey, fullscreen ? 1 : 0);
            PlayerPrefs.Save();

            Screen.SetResolution(width, height, fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }


        public static string GetCharacterShortName(CharacterId id)
        {
            switch (id)
            {
                case CharacterId.Homer: return "Homer";
                case CharacterId.Marge: return "Marge";
                case CharacterId.Bart: return "Bart";
                case CharacterId.Apu: return "Apu";
                case CharacterId.Lisa: return "Lisa";
                default: return id.ToString();
            }
        }

        public static string GetCharacterSubtitle(CharacterId id)
        {
            switch (id)
            {
                case CharacterId.Homer: return "Blacktail  •  Riot Gun  •  Roundhouse Kick & Suplex";
                case CharacterId.Marge: return "Punisher  •  TMP  •  Semi-Auto Rifle  •  Fan Kick";
                case CharacterId.Bart: return "Slingshot  •  Combat Knife  •  Mutated Krusty Balloon";
                case CharacterId.Apu: return "Silenced Handgun  •  Killer7 Magnum  •  Semi-Auto Rifle  •  Thrust Punch";
                case CharacterId.Lisa: return "100-Round Custom TMP  •  Instant-Kill Neck Breaker";
                default: return string.Empty;
            }
        }

        public static Color GetCharacterAccentColor(CharacterId id)
        {
            switch (id)
            {
                case CharacterId.Homer: return new Color(1f, 0.85f, 0.14f);
                case CharacterId.Marge: return new Color(0.28f, 0.68f, 1f);
                case CharacterId.Bart: return new Color(1f, 0.45f, 0.14f);
                case CharacterId.Apu: return new Color(0.92f, 0.24f, 0.28f);
                case CharacterId.Lisa: return new Color(1f, 0.42f, 0.62f);
                default: return Color.white;
            }
        }

        public static int GetZoneNumber(SpringfieldZoneId zone) => (int)zone;

        public static string GetZoneDisplayName(SpringfieldZoneId zone)
        {
            switch (zone)
            {
                case SpringfieldZoneId.EvergreenHouses: return "Evergreen Houses";
                case SpringfieldZoneId.School: return "School";
                case SpringfieldZoneId.PowerPlant: return "Power Plant";
                case SpringfieldZoneId.KrustyBurger: return "Krusty Burger";
                case SpringfieldZoneId.KwikEMart: return "Kwik E Mart";
                default: return zone.ToString();
            }
        }

        public static string GetZoneSubtitle(SpringfieldZoneId zone)
        {
            switch (zone)
            {
                case SpringfieldZoneId.EvergreenHouses: return "Evergreen Terrace  •  Simpsons & Flanders Houses";
                case SpringfieldZoneId.School: return "Springfield Elementary School Grounds";
                case SpringfieldZoneId.PowerPlant: return "Springfield Nuclear Power Plant Parking";
                case SpringfieldZoneId.KrustyBurger: return "Krusty Burger & Graveyard Gas Station";
                case SpringfieldZoneId.KwikEMart: return "Kwik-E-Mart & Neighborhood Gas Station";
                default: return string.Empty;
            }
        }


        public static Vector3 GetFallbackZoneSpawnCenter(SpringfieldZoneId zone)
        {
            switch (zone)
            {
                case SpringfieldZoneId.EvergreenHouses: return new Vector3(-229.02f, 5f, 179.66f);
                case SpringfieldZoneId.PowerPlant: return new Vector3(-25f, 5f, -297f);
                case SpringfieldZoneId.School: return new Vector3(77.5f, 5f, 597.5f);
                case SpringfieldZoneId.KrustyBurger: return new Vector3(-340.5f, 5f, -123f);
                case SpringfieldZoneId.KwikEMart: return new Vector3(-226f, 5f, 299.5f);
                default: return new Vector3(-229.02f, 5f, 179.66f);
            }
        }
    }
}
