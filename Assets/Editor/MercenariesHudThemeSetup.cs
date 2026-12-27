#if UNITY_EDITOR
using SimpsonsMercenaries.Data;
using UnityEditor;
using UnityEngine;

namespace SimpsonsMercenaries.Editor
{
    /* Añade los iconos y fuente automáticamente. */
    [InitializeOnLoad]
    public static class MercenariesHudThemeSetup
    {
        private const string SessionKey = "SimpsonsMercenaries.HudThemeSynced_v5";
        private const string ResourcesFolder = "Assets/Resources";
        private const string ThemeAssetPath = ResourcesFolder + "/MercenariesHudTheme.asset";
        private const string SourceFolder = "Assets/FinkHeavy Regular";
        private const string MenuMusicPath = "Assets/The Simpsons Main Title Theme.mp3";

        private const string FontPath = SourceFolder + "/FinkHeavy Regular.ttf";
        private const string SimpsonsTitleFontPath = SourceFolder + "/Simpsonfont DEMO.otf";
        private const string CharactersSpritesPath = SourceFolder + "/Characters Sprites.png";
        private const string HandgunBulletsPath = SourceFolder + "/Handgun Bullets.png";
        private const string ShotgunShellsPath = SourceFolder + "/Shotgun Shells.png";
        private const string PebblesPath = SourceFolder + "/Pebbles.png";
        private const string DonutPath = SourceFolder + "/Donut.png";
        private const string DuffCanPath = SourceFolder + "/Duff Can.png";
        private const string FragGrenadePath = SourceFolder + "/Frag Grenade.png";
        private const string IncendiaryGrenadePath = SourceFolder + "/Incendiary Grenade.png";
        private const string FlashGrenadePath = SourceFolder + "/Flash Grenade.png";

        static MercenariesHudThemeSetup()
        {
            EditorApplication.update -= EnsureHudThemeAssetIfNeeded;
            EditorApplication.update += EnsureHudThemeAssetIfNeeded;
        }

        private static void EnsureHudThemeAssetIfNeeded()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }

            EditorApplication.update -= EnsureHudThemeAssetIfNeeded;

            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
            {
                return;
            }

            if (SessionState.GetBool(SessionKey, false)) return;

            MercenariesHudTheme existing = AssetDatabase.LoadAssetAtPath<MercenariesHudTheme>(ThemeAssetPath);
            if (existing != null && existing.IsComplete)
            {
                SessionState.SetBool(SessionKey, true);
                return;
            }

            SessionState.SetBool(SessionKey, true);
            RebuildHudThemeAsset(logResult: false);
        }

        [MenuItem("Simpsons Mercenaries/Rebuild HUD Theme (FinkHeavy & Item Icons)", priority = 14)]
        public static void MenuRebuildHudThemeAsset()
        {
            RebuildHudThemeAsset(logResult: true);
        }

        public static MercenariesHudTheme RebuildHudThemeAsset(bool logResult)
        {
            if (!AssetDatabase.IsValidFolder(ResourcesFolder))
            {
                AssetDatabase.CreateFolder("Assets", "Resources");
            }

            MercenariesHudTheme theme = AssetDatabase.LoadAssetAtPath<MercenariesHudTheme>(ThemeAssetPath);
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<MercenariesHudTheme>();
                AssetDatabase.CreateAsset(theme, ThemeAssetPath);
            }

            theme.hudFont = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            theme.simpsonsTitleFont = AssetDatabase.LoadAssetAtPath<Font>(SimpsonsTitleFontPath);
            theme.handgunBulletsIcon = LoadSpriteAsset(HandgunBulletsPath);
            theme.shotgunShellsIcon = LoadSpriteAsset(ShotgunShellsPath);
            theme.pebblesIcon = LoadSpriteAsset(PebblesPath);
            theme.donutIcon = LoadSpriteAsset(DonutPath);
            theme.duffCanIcon = LoadSpriteAsset(DuffCanPath);
            theme.fragGrenadeIcon = LoadSpriteAsset(FragGrenadePath);
            theme.incendiaryGrenadeIcon = LoadSpriteAsset(IncendiaryGrenadePath);
            theme.flashGrenadeIcon = LoadSpriteAsset(FlashGrenadePath);

            theme.homerPortrait = LoadNamedSubSprite(CharactersSpritesPath, "Homer");
            theme.margePortrait = LoadNamedSubSprite(CharactersSpritesPath, "Marge");
            theme.bartPortrait = LoadNamedSubSprite(CharactersSpritesPath, "Bart");
            theme.apuPortrait = LoadNamedSubSprite(CharactersSpritesPath, "Apu");
            theme.lisaPortrait = LoadNamedSubSprite(CharactersSpritesPath, "Lisa");
            theme.menuMusicClip = AssetDatabase.LoadAssetAtPath<AudioClip>(MenuMusicPath);

            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();

            if (logResult)
            {
                Debug.Log($"[MercenariesHudThemeSetup] Built '{ThemeAssetPath}' (Complete={theme.IsComplete}).", theme);
            }

            return theme;
        }

        public static Sprite LoadSpriteAsset(string assetPath)
        {
            Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < allAssets.Length; i++)
            {
                if (allAssets[i] is Sprite sprite)
                {
                    return sprite;
                }
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }
        public static Sprite LoadNamedSubSprite(string assetPath, string spriteName)
        {
            Object[] allAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < allAssets.Length; i++)
            {
                if (allAssets[i] is Sprite sprite &&
                    string.Equals(sprite.name, spriteName, System.StringComparison.OrdinalIgnoreCase))
                {
                    return sprite;
                }
            }
            return null;
        }
    }
}
#endif
