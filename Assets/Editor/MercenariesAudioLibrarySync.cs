#if UNITY_EDITOR
using System.IO;
using System.Text.RegularExpressions;
using SimpsonsMercenaries.Audio;
using SimpsonsMercenaries.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SimpsonsMercenaries.Editor
{
    /* Sincroniza los audios de los personajes con sus acciones. */
    [InitializeOnLoad]
    public static class MercenariesAudioLibrarySync
    {
        private const string SessionKey = "SimpsonsMercenaries.AudioLibrarySynced_v1";
        private const string ResourcesFolder = "Assets/Resources";
        private const string LibraryAssetPath = ResourcesFolder + "/MercenariesAudioLibrary.asset";
        private const string MenuScenePath = "Assets/Scenes/Menu.unity";

        static MercenariesAudioLibrarySync()
        {
            EditorApplication.update -= EnsureAudioLibraryIfNeeded;
            EditorApplication.update += EnsureAudioLibraryIfNeeded;

            EditorSceneManager.sceneSaved -= HandleSceneSaved;
            EditorSceneManager.sceneSaved += HandleSceneSaved;
        }

        private static void EnsureAudioLibraryIfNeeded()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= EnsureAudioLibraryIfNeeded;

            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying) return;
            if (SessionState.GetBool(SessionKey, false)) return;

            MercenariesAudioLibrary existing = AssetDatabase.LoadAssetAtPath<MercenariesAudioLibrary>(LibraryAssetPath);
            SessionState.SetBool(SessionKey, true);
            if (existing != null && existing.handgunClip != null && existing.explosionClip != null && existing.bossWarningClip != null)
            {
                return;
            }

            SyncFromMenuSceneFile(logResult: false);
        }

        private static void HandleSceneSaved(Scene scene)
        {
            if (!scene.IsValid()) return;
            ProceduralAudioManager mgr = UnityEngine.Object.FindFirstObjectByType<ProceduralAudioManager>();
            if (mgr == null) return;

            if (mgr.handgunClip != null || mgr.shotgunClip != null || mgr.explosionClip != null || mgr.bossWarningClip != null)
            {
                SyncFromManager(mgr, logResult: false);
            }
        }

        [MenuItem("Simpsons Mercenaries/Sync Custom SFX Library (Menu -> Resources)", priority = 17)]
        public static void MenuSyncAudioLibrary()
        {
            ProceduralAudioManager activeMgr = UnityEngine.Object.FindFirstObjectByType<ProceduralAudioManager>();
            if (activeMgr != null && (activeMgr.handgunClip != null || activeMgr.explosionClip != null || activeMgr.bossWarningClip != null))
            {
                SyncFromManager(activeMgr, logResult: true);
                return;
            }

            SyncFromMenuSceneFile(logResult: true);
        }

        private static MercenariesAudioLibrary GetOrCreateLibrary()
        {
            if (!AssetDatabase.IsValidFolder(ResourcesFolder))
            {
                AssetDatabase.CreateFolder("Assets", "Resources");
            }

            MercenariesAudioLibrary lib = AssetDatabase.LoadAssetAtPath<MercenariesAudioLibrary>(LibraryAssetPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<MercenariesAudioLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryAssetPath);
            }
            return lib;
        }

        private static void SyncFromManager(ProceduralAudioManager mgr, bool logResult)
        {
            if (mgr == null) return;
            MercenariesAudioLibrary lib = GetOrCreateLibrary();

            if (mgr.menuMusicClip != null) lib.menuMusicClip = mgr.menuMusicClip;
            if (mgr.handgunClip != null) lib.handgunClip = mgr.handgunClip;
            if (mgr.shotgunClip != null) lib.shotgunClip = mgr.shotgunClip;
            if (mgr.smgClip != null) lib.smgClip = mgr.smgClip;
            if (mgr.rifleClip != null) lib.rifleClip = mgr.rifleClip;
            if (mgr.magnumClip != null) lib.magnumClip = mgr.magnumClip;
            if (mgr.bowClip != null) lib.bowClip = mgr.bowClip;
            if (mgr.knifeClip != null) lib.knifeClip = mgr.knifeClip;
            if (mgr.grenadeThrowClip != null) lib.grenadeThrowClip = mgr.grenadeThrowClip;
            if (mgr.emptyClickClip != null) lib.emptyClickClip = mgr.emptyClickClip;
            if (mgr.reloadClip != null) lib.reloadClip = mgr.reloadClip;
            if (mgr.meleeHitClip != null) lib.meleeHitClip = mgr.meleeHitClip;
            if (mgr.heavyMeleeClip != null) lib.heavyMeleeClip = mgr.heavyMeleeClip;
            if (mgr.headshotClip != null) lib.headshotClip = mgr.headshotClip;
            if (mgr.enemyHitClip != null) lib.enemyHitClip = mgr.enemyHitClip;
            if (mgr.playerHurtClip != null) lib.playerHurtClip = mgr.playerHurtClip;
            if (mgr.explosionClip != null) lib.explosionClip = mgr.explosionClip;
            if (mgr.flashbangClip != null) lib.flashbangClip = mgr.flashbangClip;
            if (mgr.pickupClip != null) lib.pickupClip = mgr.pickupClip;
            if (mgr.timeBonusClip != null) lib.timeBonusClip = mgr.timeBonusClip;
            if (mgr.bonusTimeStartClip != null) lib.bonusTimeStartClip = mgr.bonusTimeStartClip;
            if (mgr.healClip != null) lib.healClip = mgr.healClip;
            if (mgr.bossWarningClip != null) lib.bossWarningClip = mgr.bossWarningClip;
            if (mgr.tickClip != null) lib.tickClip = mgr.tickClip;
            if (mgr.victoryClip != null) lib.victoryClip = mgr.victoryClip;
            if (mgr.gameOverClip != null) lib.gameOverClip = mgr.gameOverClip;
            if (mgr.menuClickClip != null) lib.menuClickClip = mgr.menuClickClip;
            if (mgr.menuLockedClip != null) lib.menuLockedClip = mgr.menuLockedClip;

            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();

            if (logResult)
            {
                Debug.Log($"[MercenariesAudioLibrarySync] Synced custom SFX clips from active ProceduralAudioManager into '{LibraryAssetPath}'.", lib);
            }
        }

        private static void SyncFromMenuSceneFile(bool logResult)
        {
            if (!File.Exists(MenuScenePath)) return;
            string yaml = File.ReadAllText(MenuScenePath);
            int idx = yaml.IndexOf("ProceduralAudioManager", System.StringComparison.Ordinal);
            if (idx < 0) return;

            int endIdx = yaml.IndexOf("--- !u!", idx, System.StringComparison.Ordinal);
            string block = endIdx > idx ? yaml.Substring(idx, endIdx - idx) : yaml.Substring(idx);

            MercenariesAudioLibrary lib = GetOrCreateLibrary();
            lib.menuMusicClip = LoadClipFromYaml(block, "menuMusicClip") ?? lib.menuMusicClip;
            lib.handgunClip = LoadClipFromYaml(block, "handgunClip") ?? lib.handgunClip;
            lib.shotgunClip = LoadClipFromYaml(block, "shotgunClip") ?? lib.shotgunClip;
            lib.smgClip = LoadClipFromYaml(block, "smgClip") ?? lib.smgClip;
            lib.rifleClip = LoadClipFromYaml(block, "rifleClip") ?? lib.rifleClip;
            lib.magnumClip = LoadClipFromYaml(block, "magnumClip") ?? lib.magnumClip;
            lib.bowClip = LoadClipFromYaml(block, "bowClip") ?? lib.bowClip;
            lib.knifeClip = LoadClipFromYaml(block, "knifeClip") ?? lib.knifeClip;
            lib.grenadeThrowClip = LoadClipFromYaml(block, "grenadeThrowClip") ?? lib.grenadeThrowClip;
            lib.emptyClickClip = LoadClipFromYaml(block, "emptyClickClip") ?? lib.emptyClickClip;
            lib.reloadClip = LoadClipFromYaml(block, "reloadClip") ?? lib.reloadClip;
            lib.meleeHitClip = LoadClipFromYaml(block, "meleeHitClip") ?? lib.meleeHitClip;
            lib.heavyMeleeClip = LoadClipFromYaml(block, "heavyMeleeClip") ?? lib.heavyMeleeClip;
            lib.headshotClip = LoadClipFromYaml(block, "headshotClip") ?? lib.headshotClip;
            lib.enemyHitClip = LoadClipFromYaml(block, "enemyHitClip") ?? lib.enemyHitClip;
            lib.playerHurtClip = LoadClipFromYaml(block, "playerHurtClip") ?? lib.playerHurtClip;
            lib.explosionClip = LoadClipFromYaml(block, "explosionClip") ?? lib.explosionClip;
            lib.flashbangClip = LoadClipFromYaml(block, "flashbangClip") ?? lib.flashbangClip;
            lib.pickupClip = LoadClipFromYaml(block, "pickupClip") ?? lib.pickupClip;
            lib.timeBonusClip = LoadClipFromYaml(block, "timeBonusClip") ?? lib.timeBonusClip;
            lib.bonusTimeStartClip = LoadClipFromYaml(block, "bonusTimeStartClip") ?? lib.bonusTimeStartClip;
            lib.healClip = LoadClipFromYaml(block, "healClip") ?? lib.healClip;
            lib.bossWarningClip = LoadClipFromYaml(block, "bossWarningClip") ?? lib.bossWarningClip;
            lib.tickClip = LoadClipFromYaml(block, "tickClip") ?? lib.tickClip;
            lib.victoryClip = LoadClipFromYaml(block, "victoryClip") ?? lib.victoryClip;
            lib.gameOverClip = LoadClipFromYaml(block, "gameOverClip") ?? lib.gameOverClip;
            lib.menuClickClip = LoadClipFromYaml(block, "menuClickClip") ?? lib.menuClickClip;
            lib.menuLockedClip = LoadClipFromYaml(block, "menuLockedClip") ?? lib.menuLockedClip;

            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();

            if (logResult)
            {
                Debug.Log($"[MercenariesAudioLibrarySync] Synced all custom SFX clips from '{MenuScenePath}' into '{LibraryAssetPath}'.", lib);
            }
        }

        private static AudioClip LoadClipFromYaml(string block, string fieldName)
        {
            Match m = Regex.Match(block, $@"\b{fieldName}:\s*\{{fileID:\s*\d+,\s*guid:\s*([0-9a-fA-F]+),");
            if (!m.Success) return null;
            string assetPath = AssetDatabase.GUIDToAssetPath(m.Groups[1].Value);
            return string.IsNullOrEmpty(assetPath) ? null : AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
        }
    }
}
#endif
