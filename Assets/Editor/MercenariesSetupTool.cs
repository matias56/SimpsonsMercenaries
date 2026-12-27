#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using SimpsonsMercenaries.Audio;
using SimpsonsMercenaries.Combat;
using SimpsonsMercenaries.Core;
using SimpsonsMercenaries.Data;
using SimpsonsMercenaries.Enemies;
using SimpsonsMercenaries.Pickups;
using SimpsonsMercenaries.Player;
using SimpsonsMercenaries.UI;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace SimpsonsMercenaries.Editor
{
    /* SCRIPT DEPRECADO: este era usado cuando era Homero el único personaje jugable antes de programar el resto. */
    public static class MercenariesSetupTool
    {
        private const string HomerFolder = "Assets/Characters/Homer";
        private const string HomerBaseFbx = "Assets/Characters/Homer/homer.fbx";
        private const string HomerControllerPath = "Assets/Characters/Homer/HomerMercenaries.controller";
        private const string DataRoot = "Assets/Data/Mercenaries";
        private const string WeaponsFolder = DataRoot + "/Weapons";
        private const string CharactersFolder = DataRoot + "/Characters";
        private const string EnemiesFolder = DataRoot + "/Enemies";
        private const string PrefabsFolder = "Assets/Prefabs/Mercenaries";
        private const string MaterialsFolder = "Assets/Materials/Mercenaries";
        private const string SpringfieldScenePath = "Assets/Scenes/Springfield.unity";

        // Bounded Arena covering Evergreen Terrace (Simpsons, Flanders, Wiggum houses) -> Kwik-E-Mart & Gas Station
        private static readonly Vector3 ArenaCenter = new Vector3(-235f, 8f, 234f);
        private static readonly Vector3 ArenaSize = new Vector3(106f, 28f, 192f);

        [MenuItem("Simpsons Mercenaries/1. Setup Complete Springfield Vertical Slice", priority = 1)]
        public static void SetupCompleteVerticalSlice()
        {
            EditorUtility.DisplayProgressBar("Simpsons Mercenaries Setup", "Configuring Homer FBX rigs & AnimatorController...", 0.15f);
            try
            {
                AnimatorController homerController = ConfigureHomerAnimationsAndController();

                EditorUtility.DisplayProgressBar("Simpsons Mercenaries Setup", "Generating RE4 Weapons, All 5 Characters & Enemies...", 0.40f);
                var assets = CreateAllDataAssets(homerController);

                EditorUtility.DisplayProgressBar("Simpsons Mercenaries Setup", "Creating Mercenaries Prefabs...", 0.60f);
                var prefabs = CreateAllPrefabs(assets);

                EditorUtility.DisplayProgressBar("Simpsons Mercenaries Setup", "Configuring Springfield Arena & Baking NavMesh...", 0.80f);
                SetupSpringfieldScene(assets, prefabs, homerController);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Debug.Log("[Simpsons Mercenaries] Complete Springfield vertical slice setup finished! Press PLAY to start playing as Homer (Leon).");
                EditorUtility.DisplayDialog(
                    "Simpsons Mercenaries Ready!",
                    "Springfield 1 Vertical Slice is configured and NavMesh is baked!\n\n" +
                    "Press PLAY to play as Homer (Leon).\n" +
                    "Controls (Strict RE4 2005):\n" +
                    "• W/S: Forward / Back   |   A/D: Tank Rotate\n" +
                    "• Shift: Run   |   S + Shift: 180° Quick-Turn\n" +
                    "• Hold RMB: Stop-to-Aim + Red Laser   |   LMB: Fire\n" +
                    "• Hold Left Ctrl + LMB: Knife Slash\n" +
                    "• E / Space: Kick / Suplex / Pickups / Time Bonus\n" +
                    "• 3: Cycle Grenade (Frag / Incendiary / Flash)   |   F: Throw Grenade\n" +
                    "• R: Reload   |   1-2 / Scroll: Weapons   |   H: Heal   |   C: Cycle Skin\n" +
                    "• TAB / ESC: Pause & Test All 5 Character Loadouts!",
                    "Awesome!");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        [MenuItem("Simpsons Mercenaries/2. Configure Homer Animations & Animator Only", priority = 20)]
        public static void MenuConfigureHomerOnly()
        {
            ConfigureHomerAnimationsAndController();
            AssetDatabase.SaveAssets();
            Debug.Log("[Simpsons Mercenaries] Homer animations and HomerMercenaries.controller configured.");
        }

        [MenuItem("Simpsons Mercenaries/3. Create All 5 Character & Weapon Assets Only", priority = 21)]
        public static void MenuCreateDataAssetsOnly()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(HomerControllerPath);
            CreateAllDataAssets(controller);
            AssetDatabase.SaveAssets();
            Debug.Log("[Simpsons Mercenaries] All 5 character profiles, weapons, and enemy archetypes created under Assets/Data/Mercenaries.");
        }

        [MenuItem("Simpsons Mercenaries/4. Rebuild Springfield Arena & Bake NavMesh", priority = 22)]
        public static void MenuRebuildArenaOnly()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(HomerControllerPath);
            var assets = CreateAllDataAssets(controller);
            var prefabs = CreateAllPrefabs(assets);
            SetupSpringfieldScene(assets, prefabs, controller);
            AssetDatabase.SaveAssets();
            Debug.Log("[Simpsons Mercenaries] Springfield arena rebuilt and NavMesh baked.");
        }

        // =====================================================================
        // 1. HOMER RIG & ANIMATOR CONTROLLER BUILDER
        // =====================================================================
        private static AnimatorController ConfigureHomerAnimationsAndController()
        {
            // Configure base homer.fbx to generate a clean Generic Avatar matching Homer's Hit & Run skeleton
            var baseImporter = AssetImporter.GetAtPath(HomerBaseFbx) as ModelImporter;
            if (baseImporter != null)
            {
                bool changed = false;
                if (baseImporter.animationType != ModelImporterAnimationType.Generic)
                {
                    baseImporter.animationType = ModelImporterAnimationType.Generic;
                    changed = true;
                }
                if (baseImporter.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
                {
                    baseImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    changed = true;
                }
                if (changed)
                {
                    baseImporter.SaveAndReimport();
                }
            }

            Avatar homerAvatar = LoadFirstAssetOfType<Avatar>(HomerBaseFbx);

            var loopClipFiles = new HashSet<string>
            {
                "Homer Pistol Idle.fbx",
                "Homer Pistol Walk.fbx",
                "Homer Pistol Run.fbx",
                "Homer Aim Pistol.fbx",
                "Homer Rifle Idle.fbx",
                "Homer Rifle Walk.fbx",
                "Homer Rifle Run.fbx",
                "Homer Aim Rifle.fbx",
                "Homer Knife Idle.fbx",
                "Homer Stunned.fbx"
            };

            var clips = new Dictionary<string, AnimationClip>();
            string[] fbxPaths = Directory.GetFiles(HomerFolder, "Homer *.fbx", SearchOption.TopDirectoryOnly);

            foreach (string rawPath in fbxPaths)
            {
                string assetPath = rawPath.Replace("\\", "/");
                string fileName = Path.GetFileName(assetPath);
                bool shouldLoop = loopClipFiles.Contains(fileName);

                var importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
                if (importer != null)
                {
                    bool dirty = false;
                    if (importer.animationType != ModelImporterAnimationType.Generic)
                    {
                        importer.animationType = ModelImporterAnimationType.Generic;
                        dirty = true;
                    }
                    if (homerAvatar != null && (importer.avatarSetup != ModelImporterAvatarSetup.CopyFromOther || importer.sourceAvatar != homerAvatar))
                    {
                        importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                        importer.sourceAvatar = homerAvatar;
                        dirty = true;
                    }

                    ModelImporterClipAnimation[] clipAnims = importer.clipAnimations;
                    if (clipAnims == null || clipAnims.Length == 0)
                    {
                        clipAnims = importer.defaultClipAnimations;
                    }
                    if (clipAnims != null && clipAnims.Length > 0)
                    {
                        for (int i = 0; i < clipAnims.Length; i++)
                        {
                            if (clipAnims[i].loopTime != shouldLoop)
                            {
                                clipAnims[i].loopTime = shouldLoop;
                                dirty = true;
                            }
                            if (!clipAnims[i].lockRootRotation || !clipAnims[i].lockRootHeightY || !clipAnims[i].lockRootPositionXZ)
                            {
                                clipAnims[i].lockRootRotation = true;
                                clipAnims[i].lockRootHeightY = true;
                                clipAnims[i].lockRootPositionXZ = true;
                                dirty = true;
                            }
                        }
                        importer.clipAnimations = clipAnims;
                    }

                    if (dirty)
                    {
                        importer.SaveAndReimport();
                    }
                }

                AnimationClip loadedClip = LoadFirstAnimationClip(assetPath);
                if (loadedClip != null)
                {
                    clips[fileName] = loadedClip;
                }
            }

            // Build fresh AnimatorController for Homer
            if (File.Exists(HomerControllerPath))
            {
                AssetDatabase.DeleteAsset(HomerControllerPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(HomerControllerPath);
            controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsRunning", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsAiming", AnimatorControllerParameterType.Bool);
            controller.AddParameter("WeaponStyle", AnimatorControllerParameterType.Int);
            controller.AddParameter("Stunned", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Fire", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Kick", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("GrabSlam", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Stab", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Throw", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("GetUp", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Victory", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            AnimatorState pistolIdle = AddState(sm, "Pistol_Idle", GetClip(clips, "Homer Pistol Idle.fbx"), new Vector3(260, 0, 0));
            AnimatorState pistolWalk = AddState(sm, "Pistol_Walk", GetClip(clips, "Homer Pistol Walk.fbx"), new Vector3(520, -60, 0));
            AnimatorState pistolRun = AddState(sm, "Pistol_Run", GetClip(clips, "Homer Pistol Run.fbx"), new Vector3(760, -60, 0));
            AnimatorState pistolAim = AddState(sm, "Pistol_Aim", GetClip(clips, "Homer Aim Pistol.fbx"), new Vector3(520, 40, 0));

            AnimatorState rifleIdle = AddState(sm, "Rifle_Idle", GetClip(clips, "Homer Rifle Idle.fbx"), new Vector3(260, 170, 0));
            AnimatorState rifleWalk = AddState(sm, "Rifle_Walk", GetClip(clips, "Homer Rifle Walk.fbx"), new Vector3(520, 130, 0));
            AnimatorState rifleRun = AddState(sm, "Rifle_Run", GetClip(clips, "Homer Rifle Run.fbx"), new Vector3(760, 130, 0));
            AnimatorState rifleAim = AddState(sm, "Rifle_Aim", GetClip(clips, "Homer Aim Rifle.fbx") ?? GetClip(clips, "Homer Rifle Idle.fbx"), new Vector3(520, 220, 0));

            AnimatorState knifeIdle = AddState(sm, "Knife_Idle", GetClip(clips, "Homer Knife Idle.fbx"), new Vector3(260, 320, 0));

            AnimatorState shootPistol = AddState(sm, "Shoot_Pistol", GetClip(clips, "Homer Shooting Pistol.fbx"), new Vector3(520, -190, 0));
            AnimatorState shootRifle = AddState(sm, "Shoot_Rifle", GetClip(clips, "Homer Shooting Rifle.fbx"), new Vector3(760, -190, 0));
            AnimatorState stabState = AddState(sm, "Stabbing", GetClip(clips, "Homer Stabbing.fbx"), new Vector3(520, 320, 0));
            AnimatorState kickState = AddState(sm, "Kick", GetClip(clips, "Homer Kick.fbx"), new Vector3(20, -190, 0));
            AnimatorState slamState = AddState(sm, "GrabAndSlam", GetClip(clips, "Homer Grab And Slam.fbx"), new Vector3(260, -190, 0));
            AnimatorState throwState = AddState(sm, "Throw Grenade", GetClip(clips, "Homer Throw Grenade.fbx"), new Vector3(1000, -190, 0));
            AnimatorState hitPistol = AddState(sm, "Hit_Pistol", GetClip(clips, "Homer Hit Reaction Pistol.fbx"), new Vector3(20, 170, 0));
            AnimatorState hitRifle = AddState(sm, "Hit_Rifle", GetClip(clips, "Homer Hit Reaction Rifle.fbx"), new Vector3(20, 250, 0));
            AnimatorState dyingState = AddState(sm, "Dying", GetClip(clips, "Homer Dying.fbx"), new Vector3(20, 340, 0));
            AnimatorState victoryState = AddState(sm, "Victory", GetClip(clips, "Homer Victory.fbx"), new Vector3(20, 420, 0));

            sm.defaultState = pistolIdle;

            // Pistol locomotion transitions
            AddCondTransition(pistolIdle, pistolWalk, 0.1f, false, (AnimatorConditionMode.Greater, 0.1f, "MoveSpeed"), (AnimatorConditionMode.IfNot, 0, "IsAiming"));
            AddCondTransition(pistolWalk, pistolIdle, 0.1f, false, (AnimatorConditionMode.Less, 0.1f, "MoveSpeed"));
            AddCondTransition(pistolWalk, pistolRun, 0.1f, false, (AnimatorConditionMode.If, 0, "IsRunning"));
            AddCondTransition(pistolRun, pistolWalk, 0.1f, false, (AnimatorConditionMode.IfNot, 0, "IsRunning"), (AnimatorConditionMode.Greater, 0.1f, "MoveSpeed"));
            AddCondTransition(pistolRun, pistolIdle, 0.12f, false, (AnimatorConditionMode.Less, 0.1f, "MoveSpeed"));

            AddCondTransition(pistolIdle, pistolAim, 0.08f, false, (AnimatorConditionMode.If, 0, "IsAiming"), (AnimatorConditionMode.Equals, 0, "WeaponStyle"));
            AddCondTransition(pistolWalk, pistolAim, 0.08f, false, (AnimatorConditionMode.If, 0, "IsAiming"), (AnimatorConditionMode.Equals, 0, "WeaponStyle"));
            AddCondTransition(pistolRun, pistolAim, 0.08f, false, (AnimatorConditionMode.If, 0, "IsAiming"), (AnimatorConditionMode.Equals, 0, "WeaponStyle"));
            AddCondTransition(pistolAim, pistolIdle, 0.1f, false, (AnimatorConditionMode.IfNot, 0, "IsAiming"));

            // Rifle locomotion transitions
            AddCondTransition(rifleIdle, rifleWalk, 0.1f, false, (AnimatorConditionMode.Greater, 0.1f, "MoveSpeed"), (AnimatorConditionMode.IfNot, 0, "IsAiming"));
            AddCondTransition(rifleWalk, rifleIdle, 0.1f, false, (AnimatorConditionMode.Less, 0.1f, "MoveSpeed"));
            AddCondTransition(rifleWalk, rifleRun, 0.1f, false, (AnimatorConditionMode.If, 0, "IsRunning"));
            AddCondTransition(rifleRun, rifleWalk, 0.1f, false, (AnimatorConditionMode.IfNot, 0, "IsRunning"), (AnimatorConditionMode.Greater, 0.1f, "MoveSpeed"));
            AddCondTransition(rifleRun, rifleIdle, 0.12f, false, (AnimatorConditionMode.Less, 0.1f, "MoveSpeed"));

            AddCondTransition(rifleIdle, rifleAim, 0.08f, false, (AnimatorConditionMode.If, 0, "IsAiming"), (AnimatorConditionMode.Equals, 1, "WeaponStyle"));
            AddCondTransition(rifleWalk, rifleAim, 0.08f, false, (AnimatorConditionMode.If, 0, "IsAiming"), (AnimatorConditionMode.Equals, 1, "WeaponStyle"));
            AddCondTransition(rifleRun, rifleAim, 0.08f, false, (AnimatorConditionMode.If, 0, "IsAiming"), (AnimatorConditionMode.Equals, 1, "WeaponStyle"));
            AddCondTransition(rifleAim, rifleIdle, 0.1f, false, (AnimatorConditionMode.IfNot, 0, "IsAiming"));

            // Style switching between Pistol / Rifle / Knife
            AddCondTransition(pistolIdle, rifleIdle, 0.12f, false, (AnimatorConditionMode.Equals, 1, "WeaponStyle"));
            AddCondTransition(pistolWalk, rifleWalk, 0.12f, false, (AnimatorConditionMode.Equals, 1, "WeaponStyle"));
            AddCondTransition(pistolRun, rifleRun, 0.12f, false, (AnimatorConditionMode.Equals, 1, "WeaponStyle"));
            AddCondTransition(pistolAim, rifleAim, 0.1f, false, (AnimatorConditionMode.Equals, 1, "WeaponStyle"));

            AddCondTransition(rifleIdle, pistolIdle, 0.12f, false, (AnimatorConditionMode.Equals, 0, "WeaponStyle"));
            AddCondTransition(rifleWalk, pistolWalk, 0.12f, false, (AnimatorConditionMode.Equals, 0, "WeaponStyle"));
            AddCondTransition(rifleRun, pistolRun, 0.12f, false, (AnimatorConditionMode.Equals, 0, "WeaponStyle"));
            AddCondTransition(rifleAim, pistolAim, 0.1f, false, (AnimatorConditionMode.Equals, 0, "WeaponStyle"));

            // Knife stance
            AddCondTransition(pistolIdle, knifeIdle, 0.08f, false, (AnimatorConditionMode.Equals, 2, "WeaponStyle"));
            AddCondTransition(rifleIdle, knifeIdle, 0.08f, false, (AnimatorConditionMode.Equals, 2, "WeaponStyle"));
            AddCondTransition(pistolWalk, knifeIdle, 0.08f, false, (AnimatorConditionMode.Equals, 2, "WeaponStyle"));
            AddCondTransition(rifleWalk, knifeIdle, 0.08f, false, (AnimatorConditionMode.Equals, 2, "WeaponStyle"));
            AddCondTransition(pistolRun, knifeIdle, 0.08f, false, (AnimatorConditionMode.Equals, 2, "WeaponStyle"));
            AddCondTransition(rifleRun, knifeIdle, 0.08f, false, (AnimatorConditionMode.Equals, 2, "WeaponStyle"));
            AddCondTransition(knifeIdle, pistolIdle, 0.1f, false, (AnimatorConditionMode.Equals, 0, "WeaponStyle"));
            AddCondTransition(knifeIdle, rifleIdle, 0.1f, false, (AnimatorConditionMode.Equals, 1, "WeaponStyle"));

            // Action triggers from AnyState
            AddAnyTransition(sm, shootPistol, 0.04f, true, (AnimatorConditionMode.If, 0, "Fire"), (AnimatorConditionMode.Equals, 0, "WeaponStyle"));
            AddAnyTransition(sm, shootRifle, 0.04f, true, (AnimatorConditionMode.If, 0, "Fire"), (AnimatorConditionMode.Equals, 1, "WeaponStyle"));
            AddAnyTransition(sm, stabState, 0.04f, true, (AnimatorConditionMode.If, 0, "Stab"));
            AddAnyTransition(sm, kickState, 0.06f, false, (AnimatorConditionMode.If, 0, "Kick"));
            AddAnyTransition(sm, slamState, 0.06f, false, (AnimatorConditionMode.If, 0, "GrabSlam"));
            AddAnyTransition(sm, throwState, 0.06f, false, (AnimatorConditionMode.If, 0, "Throw"));
            AddAnyTransition(sm, hitPistol, 0.05f, false, (AnimatorConditionMode.If, 0, "Hit"), (AnimatorConditionMode.Equals, 0, "WeaponStyle"));
            AddAnyTransition(sm, hitRifle, 0.05f, false, (AnimatorConditionMode.If, 0, "Hit"), (AnimatorConditionMode.Equals, 1, "WeaponStyle"));
            AddAnyTransition(sm, dyingState, 0.08f, false, (AnimatorConditionMode.If, 0, "Die"));
            AddAnyTransition(sm, victoryState, 0.10f, false, (AnimatorConditionMode.If, 0, "Victory"));

            // Exit-time returns to Aim / Idle
            AddExitTransition(shootPistol, pistolAim, 0.72f, 0.08f, (AnimatorConditionMode.If, 0, "IsAiming"));
            AddExitTransition(shootPistol, pistolIdle, 0.85f, 0.1f, (AnimatorConditionMode.IfNot, 0, "IsAiming"));
            AddExitTransition(shootRifle, rifleAim, 0.72f, 0.08f, (AnimatorConditionMode.If, 0, "IsAiming"));
            AddExitTransition(shootRifle, rifleIdle, 0.85f, 0.1f, (AnimatorConditionMode.IfNot, 0, "IsAiming"));
            AddExitTransition(stabState, knifeIdle, 0.82f, 0.08f);
            AddExitTransition(kickState, pistolIdle, 0.88f, 0.12f, (AnimatorConditionMode.Equals, 0, "WeaponStyle"));
            AddExitTransition(kickState, rifleIdle, 0.88f, 0.12f, (AnimatorConditionMode.Equals, 1, "WeaponStyle"));
            AddExitTransition(slamState, pistolIdle, 0.88f, 0.12f, (AnimatorConditionMode.Equals, 0, "WeaponStyle"));
            AddExitTransition(slamState, rifleIdle, 0.88f, 0.12f, (AnimatorConditionMode.Equals, 1, "WeaponStyle"));
            AddExitTransition(throwState, rifleAim, 0.80f, 0.10f, (AnimatorConditionMode.If, 0, "IsAiming"), (AnimatorConditionMode.Equals, 1, "WeaponStyle"));
            AddExitTransition(throwState, pistolAim, 0.80f, 0.10f, (AnimatorConditionMode.If, 0, "IsAiming"), (AnimatorConditionMode.Equals, 0, "WeaponStyle"));
            AddExitTransition(throwState, knifeIdle, 0.80f, 0.10f, (AnimatorConditionMode.Equals, 2, "WeaponStyle"));
            AddExitTransition(throwState, rifleIdle, 0.80f, 0.10f, (AnimatorConditionMode.Equals, 1, "WeaponStyle"));
            AddExitTransition(throwState, pistolIdle, 0.80f, 0.10f);
            AddExitTransition(hitPistol, pistolIdle, 0.85f, 0.1f);
            AddExitTransition(hitRifle, rifleIdle, 0.85f, 0.1f);

            EditorUtility.SetDirty(controller);
            return controller;
        }

        // =====================================================================
        // 2. DATA ASSETS (ALL 5 CHARACTERS + ALL RE4 2005 WEAPONS + ENEMIES)
        // =====================================================================
        private class GeneratedAssets
        {
            public WeaponData blacktail, riotGun, punisher, tmp, customTmp, semiAutoRifle, silencedHandgun, killer7, krauserBow, combatKnife;
            public WeaponData handGrenade, incendiaryGrenade, flashGrenade;
            public CharacterProfile homer, marge, bart, apu, lisa;
            public EnemyArchetypeData ganadoStandard, ganadoFast, drSalvador;
        }

        private static GeneratedAssets CreateAllDataAssets(AnimatorController homerController)
        {
            EnsureFolder(WeaponsFolder);
            EnsureFolder(CharactersFolder);
            EnsureFolder(EnemiesFolder);

            var a = new GeneratedAssets();

            // Weapons (RE4 2005 faithful loadouts)
            a.blacktail = CreateOrUpdateAsset<WeaponData>($"{WeaponsFolder}/Weapon_Blacktail.asset", w =>
            {
                w.weaponId = "blacktail"; w.displayName = "Blacktail"; w.category = WeaponCategory.Handgun; w.ammoLootType = LootType.HandgunAmmo;
                w.animatorWeaponStyle = 0; w.placeholderShape = WeaponVisualShape.Pistol; w.placeholderColor = new Color(0.16f, 0.17f, 0.2f);
                w.damage = 105f; w.headshotMultiplier = 2.2f; w.headStunChance = 0.78f; w.legStunChance = 0.75f;
                w.knockbackForce = 3.5f; w.range = 65f; w.pelletsPerShot = 1; w.spreadAngle = 0.5f; w.maxPenetrations = 1;
                w.automatic = false; w.fireInterval = 0.23f; w.magazineCapacity = 15; w.reloadDuration = 1.35f; w.pickupAmmoAmount = 15;
                w.cameraRecoilKick = 1.15f; w.aimSwayMultiplier = 0.9f;
            });

            a.riotGun = CreateOrUpdateAsset<WeaponData>($"{WeaponsFolder}/Weapon_RiotGun.asset", w =>
            {
                w.weaponId = "riot_gun"; w.displayName = "Riot Gun"; w.category = WeaponCategory.Shotgun; w.ammoLootType = LootType.ShotgunShells;
                w.animatorWeaponStyle = 1; w.placeholderShape = WeaponVisualShape.Shotgun; w.placeholderColor = new Color(0.22f, 0.2f, 0.18f);
                w.damage = 35f; w.headshotMultiplier = 2.0f; w.headStunChance = 0.85f; w.legStunChance = 0.85f;
                w.knockbackForce = 10f; w.knockdownOnHit = true; w.floorStunDuration = 1.35f; w.range = 45f; w.pelletsPerShot = 12; w.spreadAngle = 6.0f; w.maxPenetrations = 3;
                w.shotgunCloseBlastRange = 6.5f; w.shotgunCloseBlastHalfAngle = 30f; w.shotgunCloseBlastVerticalAngle = 26f; w.shotgunCloseBlastDamageScale = 0.90f;
                w.shotgunFullDamageRange = 10f; w.shotgunMinRangeDamageMultiplier = 0.45f;
                w.automatic = false; w.fireInterval = 0.82f; w.magazineCapacity = 7; w.reloadDuration = 1.85f; w.pickupAmmoAmount = 5;
                w.cameraRecoilKick = 2.8f; w.aimSwayMultiplier = 1.15f;
            });

            a.punisher = CreateOrUpdateAsset<WeaponData>($"{WeaponsFolder}/Weapon_Punisher.asset", w =>
            {
                w.weaponId = "punisher"; w.displayName = "Punisher"; w.category = WeaponCategory.Handgun; w.ammoLootType = LootType.HandgunAmmo;
                w.animatorWeaponStyle = 0; w.placeholderShape = WeaponVisualShape.Pistol; w.placeholderColor = new Color(0.22f, 0.24f, 0.3f);
                w.damage = 90f; w.headshotMultiplier = 2.1f; w.headStunChance = 0.78f; w.legStunChance = 0.78f;
                w.knockbackForce = 3.2f; w.range = 65f; w.pelletsPerShot = 1; w.spreadAngle = 0.45f; w.maxPenetrations = 2; // Pierces 2 enemies!
                w.automatic = false; w.fireInterval = 0.25f; w.magazineCapacity = 16; w.reloadDuration = 1.35f; w.pickupAmmoAmount = 15;
                w.cameraRecoilKick = 1.1f; w.aimSwayMultiplier = 0.85f;
            });

            a.tmp = CreateOrUpdateAsset<WeaponData>($"{WeaponsFolder}/Weapon_TMP.asset", w =>
            {
                w.weaponId = "tmp"; w.displayName = "TMP"; w.category = WeaponCategory.SMG; w.ammoLootType = LootType.SMGAmmo;
                w.animatorWeaponStyle = 1; w.placeholderShape = WeaponVisualShape.SMG; w.placeholderColor = new Color(0.2f, 0.22f, 0.24f);
                w.damage = 55f; w.headshotMultiplier = 1.8f; w.headStunChance = 0.45f; w.legStunChance = 0.5f;
                w.knockbackForce = 2.2f; w.range = 52f; w.pelletsPerShot = 1; w.spreadAngle = 1.6f; w.maxPenetrations = 1;
                w.automatic = true; w.fireInterval = 0.085f; w.magazineCapacity = 50; w.reloadDuration = 1.55f; w.pickupAmmoAmount = 50;
                w.cameraRecoilKick = 0.55f; w.aimSwayMultiplier = 1.1f;
            });

            a.customTmp = CreateOrUpdateAsset<WeaponData>($"{WeaponsFolder}/Weapon_CustomTMP.asset", w =>
            {
                w.weaponId = "custom_tmp"; w.displayName = "Custom TMP"; w.category = WeaponCategory.SMG; w.ammoLootType = LootType.SMGAmmo;
                w.animatorWeaponStyle = 1; w.placeholderShape = WeaponVisualShape.SMG; w.placeholderColor = new Color(0.14f, 0.14f, 0.16f);
                w.damage = 64f; w.headshotMultiplier = 2.0f; w.headStunChance = 0.62f; w.legStunChance = 0.58f;
                w.knockbackForce = 2.6f; w.range = 58f; w.pelletsPerShot = 1; w.spreadAngle = 1.1f; w.maxPenetrations = 1;
                w.automatic = true; w.fireInterval = 0.075f; w.magazineCapacity = 100; w.reloadDuration = 1.45f; w.pickupAmmoAmount = 50;
                w.cameraRecoilKick = 0.48f; w.aimSwayMultiplier = 0.85f;
            });

            a.semiAutoRifle = CreateOrUpdateAsset<WeaponData>($"{WeaponsFolder}/Weapon_SemiAutoRifle.asset", w =>
            {
                w.weaponId = "semi_auto_rifle"; w.displayName = "Semi-Auto Rifle"; w.category = WeaponCategory.Rifle; w.ammoLootType = LootType.RifleAmmo;
                w.animatorWeaponStyle = 1; w.placeholderShape = WeaponVisualShape.Rifle; w.placeholderColor = new Color(0.28f, 0.22f, 0.16f);
                w.damage = 380f; w.headshotMultiplier = 2.8f; w.headStunChance = 0.9f; w.legStunChance = 0.85f;
                w.knockbackForce = 6.5f; w.range = 110f; w.pelletsPerShot = 1; w.spreadAngle = 0.15f; w.maxPenetrations = 3;
                w.automatic = false; w.fireInterval = 0.52f; w.magazineCapacity = 10; w.reloadDuration = 1.75f; w.pickupAmmoAmount = 5;
                w.cameraRecoilKick = 2.4f; w.aimSwayMultiplier = 0.7f;
            });

            a.silencedHandgun = CreateOrUpdateAsset<WeaponData>($"{WeaponsFolder}/Weapon_SilencedHandgun.asset", w =>
            {
                w.weaponId = "wesker_handgun"; w.displayName = "Wesker Handgun"; w.category = WeaponCategory.Handgun; w.ammoLootType = LootType.HandgunAmmo;
                w.animatorWeaponStyle = 0; w.placeholderShape = WeaponVisualShape.Pistol; w.placeholderColor = new Color(0.12f, 0.12f, 0.14f);
                w.damage = 125f; w.headshotMultiplier = 2.8f; w.headStunChance = 0.88f; w.legStunChance = 0.82f;
                w.knockbackForce = 4.0f; w.range = 70f; w.pelletsPerShot = 1; w.spreadAngle = 0.3f; w.maxPenetrations = 1;
                w.automatic = false; w.fireInterval = 0.22f; w.magazineCapacity = 15; w.reloadDuration = 1.25f; w.pickupAmmoAmount = 15;
                w.cameraRecoilKick = 1.0f; w.aimSwayMultiplier = 0.75f;
            });

            a.killer7 = CreateOrUpdateAsset<WeaponData>($"{WeaponsFolder}/Weapon_Killer7.asset", w =>
            {
                w.weaponId = "killer7"; w.displayName = "Killer7"; w.category = WeaponCategory.Magnum; w.ammoLootType = LootType.MagnumAmmo;
                w.animatorWeaponStyle = 0; w.placeholderShape = WeaponVisualShape.Magnum; w.placeholderColor = new Color(0.75f, 0.77f, 0.8f);
                w.damage = 980f; w.headshotMultiplier = 2.4f; w.headStunChance = 1.0f; w.legStunChance = 1.0f;
                w.knockbackForce = 12.0f; w.range = 80f; w.pelletsPerShot = 1; w.spreadAngle = 0.25f; w.maxPenetrations = 3;
                w.automatic = false; w.fireInterval = 0.45f; w.magazineCapacity = 7; w.reloadDuration = 1.5f; w.pickupAmmoAmount = 5;
                w.cameraRecoilKick = 4.0f; w.aimSwayMultiplier = 0.9f;
            });

            a.krauserBow = CreateOrUpdateAsset<WeaponData>($"{WeaponsFolder}/Weapon_KrauserBow.asset", w =>
            {
                w.weaponId = "krauser_bow"; w.displayName = "Krauser's Bow"; w.category = WeaponCategory.Bow; w.ammoLootType = LootType.Arrows;
                w.animatorWeaponStyle = 1; w.placeholderShape = WeaponVisualShape.Bow; w.placeholderColor = new Color(0.28f, 0.26f, 0.2f);
                w.damage = 620f; w.headshotMultiplier = 2.2f; w.headStunChance = 0.95f; w.legStunChance = 0.95f;
                w.knockbackForce = 8.0f; w.range = 75f; w.pelletsPerShot = 1; w.spreadAngle = 0.2f; w.maxPenetrations = 2;
                w.automatic = false; w.fireInterval = 0.65f; w.magazineCapacity = 10; w.reloadDuration = 1.2f; w.pickupAmmoAmount = 10;
                w.cameraRecoilKick = 1.5f; w.aimSwayMultiplier = 0.8f;
            });

            a.combatKnife = CreateOrUpdateAsset<WeaponData>($"{WeaponsFolder}/Weapon_CombatKnife.asset", w =>
            {
                w.weaponId = "combat_knife"; w.displayName = "Combat Knife"; w.category = WeaponCategory.Knife;
                w.animatorWeaponStyle = 2; w.placeholderShape = WeaponVisualShape.Knife; w.placeholderColor = new Color(0.75f, 0.78f, 0.82f);
                w.damage = 90f; w.fireInterval = 0.44f; w.meleeReach = 2.45f; w.meleeArcAngle = 100f;
            });

            a.handGrenade = CreateOrUpdateAsset<WeaponData>($"{WeaponsFolder}/Weapon_HandGrenade.asset", w =>
            {
                w.weaponId = "hand_grenade"; w.displayName = "Hand Grenade"; w.category = WeaponCategory.Grenade;
                w.grenadeType = GrenadeType.Hand; w.ammoLootType = LootType.HandGrenade;
                w.animatorWeaponStyle = 0; w.placeholderShape = WeaponVisualShape.Grenade; w.placeholderColor = new Color(0.24f, 0.48f, 0.22f);
                w.damage = 1150f; w.knockbackForce = 16f; w.grenadeBlastRadius = 8.5f; w.grenadeFuseTime = 1.85f; w.grenadeThrowForce = 16f;
                w.fireInterval = 0.7f; w.magazineCapacity = 1; w.pickupAmmoAmount = 1;
            });

            a.incendiaryGrenade = CreateOrUpdateAsset<WeaponData>($"{WeaponsFolder}/Weapon_IncendiaryGrenade.asset", w =>
            {
                w.weaponId = "incendiary_grenade"; w.displayName = "Incendiary Grenade"; w.category = WeaponCategory.Grenade;
                w.grenadeType = GrenadeType.Incendiary; w.ammoLootType = LootType.IncendiaryGrenade;
                w.animatorWeaponStyle = 0; w.placeholderShape = WeaponVisualShape.Grenade; w.placeholderColor = new Color(0.92f, 0.25f, 0.12f);
                w.damage = 165f; w.knockbackForce = 10f; w.grenadeBlastRadius = 7.5f; w.grenadeFuseTime = 1.5f; w.grenadeThrowForce = 15.5f;
                w.fireInterval = 0.7f; w.magazineCapacity = 1; w.pickupAmmoAmount = 1;
            });

            a.flashGrenade = CreateOrUpdateAsset<WeaponData>($"{WeaponsFolder}/Weapon_FlashGrenade.asset", w =>
            {
                w.weaponId = "flash_grenade"; w.displayName = "Flash Grenade"; w.category = WeaponCategory.Grenade;
                w.grenadeType = GrenadeType.Flash; w.ammoLootType = LootType.FlashGrenade;
                w.animatorWeaponStyle = 0; w.placeholderShape = WeaponVisualShape.Grenade; w.placeholderColor = new Color(0.25f, 0.55f, 1f);
                w.damage = 25f; w.knockbackForce = 0f; w.grenadeBlastRadius = 11f; w.grenadeFuseTime = 1.45f; w.grenadeThrowForce = 16f;
                w.fireInterval = 0.7f; w.magazineCapacity = 1; w.pickupAmmoAmount = 1;
            });

            // 5 Playable Characters (Homer=Leon, Marge=Ada, Bart=Krauser, Apu=Wesker, Lisa=HUNK)
            GameObject homerPrefab = FindCharacterPrefab("Homer");
            GameObject margePrefab = FindCharacterPrefab("Marge");
            GameObject bartPrefab = FindCharacterPrefab("Bart");
            GameObject apuPrefab = FindCharacterPrefab("Apu");
            GameObject lisaPrefab = FindCharacterPrefab("Lisa");

            a.homer = CreateOrUpdateAsset<CharacterProfile>($"{CharactersFolder}/Character_Homer_Leon.asset", c =>
            {
                c.characterId = CharacterId.Homer;
                c.displayName = "Homer Simpson";
                c.re4Counterpart = "Leon S. Kennedy";
                c.description = "Balanced RE4 Leon loadout: Blacktail handgun, Riot Gun shotgun, Hand Grenade, Combat Knife, Roundhouse Kick & Suplex.";
                c.accentColor = new Color(1f, 0.85f, 0.12f);
                c.maxHealth = 1000f; c.walkSpeed = 2.85f; c.backwardSpeed = 1.95f; c.runSpeed = 5.45f;
                c.startingWeapons = new List<WeaponLoadoutEntry>
                {
                    new WeaponLoadoutEntry { weapon = a.blacktail, startingMagazine = 15, startingReserve = 60 },
                    new WeaponLoadoutEntry { weapon = a.riotGun, startingMagazine = 7, startingReserve = 14 },
                    new WeaponLoadoutEntry { weapon = a.handGrenade, startingMagazine = 1, startingReserve = 1 }
                };
                c.knifeWeapon = a.combatKnife;
                c.startingFirstAidSprays = 1; c.startingGreenHerbs = 1;
                c.headStunMelee = new MeleeMoveData
                {
                    displayName = "ROUNDHOUSE KICK",
                    moveType = MeleeMoveType.RoundhouseKick,
                    animatorTrigger = "Kick",
                    duration = 0.82f,
                    impactTime = 0.32f,
                    damage = 210f,
                    aoeRadius = 3.6f,
                    knockbackForce = 12f,
                    instantKillNonBoss = false,
                    bonusPoints = 200
                };
                c.kneeStunMelee = new MeleeMoveData
                {
                    displayName = "SUPLEX",
                    moveType = MeleeMoveType.Suplex,
                    animatorTrigger = "GrabSlam",
                    duration = 1.15f,
                    impactTime = 0.55f,
                    damage = 420f,
                    aoeRadius = 2.8f,
                    knockbackForce = 9.5f,
                    instantKillNonBoss = false,
                    bonusPoints = 350
                };
                c.specialAbility = SpecialAbilityType.None;
                c.characterModelPrefab = homerPrefab;
                c.animatorController = homerController;
                c.rightHandBoneName = "Wrist_R";
                c.weaponGripLocalOffset = new Vector3(0.05f, 0.02f, 0.06f);
                c.weaponGripLocalEuler = new Vector3(0f, 90f, 0f);
            });

            a.marge = CreateOrUpdateAsset<CharacterProfile>($"{CharactersFolder}/Character_Marge_Ada.asset", c =>
            {
                c.characterId = CharacterId.Marge;
                c.displayName = "Marge Simpson";
                c.re4Counterpart = "Ada Wong";
                c.description = "Agile RE4 Ada loadout: Piercing Punisher, TMP, Semi-Auto Rifle, Incendiary Grenades, and sweeping Fan Kick.";
                c.accentColor = new Color(0.28f, 0.62f, 1f);
                c.maxHealth = 820f; c.walkSpeed = 3.05f; c.backwardSpeed = 2.1f; c.runSpeed = 5.85f;
                c.startingWeapons = new List<WeaponLoadoutEntry>
                {
                    new WeaponLoadoutEntry { weapon = a.punisher, startingMagazine = 16, startingReserve = 48 },
                    new WeaponLoadoutEntry { weapon = a.tmp, startingMagazine = 50, startingReserve = 100 },
                    new WeaponLoadoutEntry { weapon = a.semiAutoRifle, startingMagazine = 10, startingReserve = 10 },
                    new WeaponLoadoutEntry { weapon = a.incendiaryGrenade, startingMagazine = 1, startingReserve = 2 }
                };
                c.knifeWeapon = a.combatKnife;
                c.startingFirstAidSprays = 1; c.startingGreenHerbs = 0;
                c.headStunMelee = new MeleeMoveData
                {
                    displayName = "FAN KICK",
                    moveType = MeleeMoveType.FanKick,
                    animatorTrigger = "Kick",
                    duration = 0.78f,
                    impactTime = 0.28f,
                    damage = 230f,
                    aoeRadius = 3.8f,
                    knockbackForce = 12.5f,
                    instantKillNonBoss = false,
                    bonusPoints = 250
                };
                c.kneeStunMelee = c.headStunMelee;
                c.specialAbility = SpecialAbilityType.None;
                if (c.characterModelPrefab == null && margePrefab != null) c.characterModelPrefab = margePrefab;
                c.animatorController = homerController;
                c.rightHandBoneName = "Wrist_R";
            });

            a.bart = CreateOrUpdateAsset<CharacterProfile>($"{CharactersFolder}/Character_Bart_Krauser.asset", c =>
            {
                c.characterId = CharacterId.Bart;
                c.displayName = "Bart Simpson";
                c.re4Counterpart = "Jack Krauser";
                c.description = "Powerhouse RE4 Krauser loadout: High-impact Bow, Flash Grenades, Double Kick, and Mutated Arm Rush Special [X]!";
                c.accentColor = new Color(1f, 0.42f, 0.14f);
                c.maxHealth = 1050f; c.walkSpeed = 2.95f; c.backwardSpeed = 2.0f; c.runSpeed = 5.7f;
                c.startingWeapons = new List<WeaponLoadoutEntry>
                {
                    new WeaponLoadoutEntry { weapon = a.krauserBow, startingMagazine = 10, startingReserve = 30 },
                    new WeaponLoadoutEntry { weapon = a.flashGrenade, startingMagazine = 1, startingReserve = 2 }
                };
                c.knifeWeapon = a.combatKnife;
                c.startingFirstAidSprays = 1; c.startingGreenHerbs = 0;
                c.headStunMelee = new MeleeMoveData
                {
                    displayName = "DOUBLE KICK",
                    moveType = MeleeMoveType.DoubleKick,
                    animatorTrigger = "Kick",
                    duration = 0.9f,
                    impactTime = 0.34f,
                    damage = 320f,
                    aoeRadius = 3.9f,
                    knockbackForce = 13.5f,
                    instantKillNonBoss = false,
                    bonusPoints = 300
                };
                c.kneeStunMelee = c.headStunMelee;
                c.specialAbility = SpecialAbilityType.PlagaArmCharge;
                c.specialDisplayName = "PLAGA ARM RUSH";
                c.specialCooldown = 24f; c.specialDamage = 2800f; c.specialRadius = 4.6f; c.specialDashDistance = 6.0f;
                if (c.characterModelPrefab == null && bartPrefab != null) c.characterModelPrefab = bartPrefab;
                c.animatorController = homerController;
                c.rightHandBoneName = "Wrist_R";
            });

            a.apu = CreateOrUpdateAsset<CharacterProfile>($"{CharactersFolder}/Character_Apu_Wesker.asset", c =>
            {
                c.characterId = CharacterId.Apu;
                c.displayName = "Apu Nahasapeemapetilon";
                c.re4Counterpart = "Albert Wesker";
                c.description = "Lethal RE4 Wesker loadout: Silenced Handgun, Killer7 Magnum, Semi-Auto Rifle, full grenade suite, Thrust Punch & Chikyo Chagi!";
                c.accentColor = new Color(0.88f, 0.2f, 0.25f);
                c.maxHealth = 1000f; c.walkSpeed = 3.0f; c.backwardSpeed = 2.05f; c.runSpeed = 5.8f;
                c.startingWeapons = new List<WeaponLoadoutEntry>
                {
                    new WeaponLoadoutEntry { weapon = a.silencedHandgun, startingMagazine = 15, startingReserve = 45 },
                    new WeaponLoadoutEntry { weapon = a.killer7, startingMagazine = 7, startingReserve = 7 },
                    new WeaponLoadoutEntry { weapon = a.semiAutoRifle, startingMagazine = 10, startingReserve = 10 },
                    new WeaponLoadoutEntry { weapon = a.handGrenade, startingMagazine = 1, startingReserve = 2 },
                    new WeaponLoadoutEntry { weapon = a.flashGrenade, startingMagazine = 1, startingReserve = 1 }
                };
                c.knifeWeapon = a.combatKnife;
                c.startingFirstAidSprays = 1; c.startingGreenHerbs = 0;
                c.headStunMelee = new MeleeMoveData
                {
                    displayName = "THRUST PUNCH",
                    moveType = MeleeMoveType.ThrustPunch,
                    animatorTrigger = "GrabSlam",
                    duration = 0.85f,
                    impactTime = 0.34f,
                    damage = 480f,
                    aoeRadius = 4.0f,
                    knockbackForce = 18f,
                    instantKillNonBoss = false,
                    bonusPoints = 350
                };
                c.kneeStunMelee = new MeleeMoveData
                {
                    displayName = "CHIKYO CHAGI",
                    moveType = MeleeMoveType.ChikyoChagi,
                    animatorTrigger = "Kick",
                    duration = 0.85f,
                    impactTime = 0.36f,
                    damage = 520f,
                    aoeRadius = 3.2f,
                    knockbackForce = 14f,
                    instantKillNonBoss = false,
                    bonusPoints = 400
                };
                c.specialAbility = SpecialAbilityType.None;
                if (c.characterModelPrefab == null && apuPrefab != null) c.characterModelPrefab = apuPrefab;
                c.animatorController = homerController;
                c.rightHandBoneName = "Wrist_R";
            });

            a.lisa = CreateOrUpdateAsset<CharacterProfile>($"{CharactersFolder}/Character_Lisa_HUNK.asset", c =>
            {
                c.characterId = CharacterId.Lisa;
                c.displayName = "Lisa Simpson";
                c.re4Counterpart = "HUNK";
                c.description = "Ruthless RE4 HUNK loadout: 100-round Custom TMP, Hand Grenades, and instant-kill Neck Breaker melee finisher!";
                c.accentColor = new Color(1f, 0.38f, 0.55f);
                c.maxHealth = 1000f; c.walkSpeed = 3.0f; c.backwardSpeed = 2.05f; c.runSpeed = 5.75f;
                c.startingWeapons = new List<WeaponLoadoutEntry>
                {
                    new WeaponLoadoutEntry { weapon = a.customTmp, startingMagazine = 100, startingReserve = 150 },
                    new WeaponLoadoutEntry { weapon = a.handGrenade, startingMagazine = 1, startingReserve = 2 }
                };
                c.knifeWeapon = a.combatKnife;
                c.startingFirstAidSprays = 1; c.startingGreenHerbs = 0;
                c.headStunMelee = new MeleeMoveData
                {
                    displayName = "NECK BREAKER",
                    moveType = MeleeMoveType.NeckBreaker,
                    animatorTrigger = "GrabSlam",
                    duration = 0.98f,
                    impactTime = 0.44f,
                    damage = 900f,
                    aoeRadius = 2.4f,
                    knockbackForce = 8f,
                    instantKillNonBoss = true,
                    bonusPoints = 450
                };
                c.kneeStunMelee = c.headStunMelee;
                c.specialAbility = SpecialAbilityType.None;
                if (c.characterModelPrefab == null && lisaPrefab != null) c.characterModelPrefab = lisaPrefab;
                c.animatorController = homerController;
                c.rightHandBoneName = "Wrist_R";
            });

            // Enemy Archetypes
            a.ganadoStandard = CreateOrUpdateAsset<EnemyArchetypeData>($"{EnemiesFolder}/Enemy_Ganado_Standard.asset", e =>
            {
                e.archetypeId = "ganado_standard"; e.displayName = "Springfield Ganado"; e.isMiniBoss = false;
                e.maxHealth = 280f; e.baseScore = 300; e.moveSpeed = 3.15f; e.chaseAcceleration = 8f; e.stoppingDistance = 1.65f;
                e.attackDamage = 145f; e.attackRange = 2.0f; e.attackWindup = 0.55f; e.attackCooldown = 1.35f;
                e.stunDuration = 3.8f; e.immuneToInstantKillMelee = false; e.knockbackResistance = 0f;
                e.modelScale = Vector3.one;
                e.headColor = new Color(0.98f, 0.82f, 0.2f);
                e.torsoColor = new Color(0.32f, 0.36f, 0.28f);
                e.legsColor = new Color(0.18f, 0.22f, 0.34f);
                e.lootDropChance = 0.42f;
            });

            a.ganadoFast = CreateOrUpdateAsset<EnemyArchetypeData>($"{EnemiesFolder}/Enemy_Ganado_Sprinter.asset", e =>
            {
                e.archetypeId = "ganado_sprinter"; e.displayName = "Crazed Mobster"; e.isMiniBoss = false;
                e.maxHealth = 230f; e.baseScore = 400; e.moveSpeed = 4.35f; e.chaseAcceleration = 11f; e.stoppingDistance = 1.6f;
                e.attackDamage = 160f; e.attackRange = 2.0f; e.attackWindup = 0.42f; e.attackCooldown = 1.15f;
                e.stunDuration = 3.4f; e.immuneToInstantKillMelee = false; e.knockbackResistance = 0f;
                e.modelScale = new Vector3(0.95f, 1.02f, 0.95f);
                e.headColor = new Color(0.98f, 0.82f, 0.2f);
                e.torsoColor = new Color(0.45f, 0.18f, 0.18f);
                e.legsColor = new Color(0.16f, 0.16f, 0.2f);
                e.lootDropChance = 0.48f;
            });

            a.drSalvador = CreateOrUpdateAsset<EnemyArchetypeData>($"{EnemiesFolder}/Enemy_DrSalvador_Boss.asset", e =>
            {
                e.archetypeId = "dr_salvador"; e.displayName = "Dr. Salvador (Chainsaw)"; e.isMiniBoss = true;
                e.maxHealth = 2200f; e.baseScore = 5000; e.moveSpeed = 3.65f; e.chaseAcceleration = 9f; e.stoppingDistance = 1.95f;
                e.attackDamage = 580f; e.attackRange = 2.35f; e.attackWindup = 0.62f; e.attackCooldown = 1.55f;
                e.stunDuration = 2.6f; e.immuneToInstantKillMelee = true; e.knockbackResistance = 0.5f;
                e.modelScale = new Vector3(1.25f, 1.25f, 1.25f);
                e.headColor = new Color(0.62f, 0.50f, 0.32f); // Burlap sack hood!
                e.torsoColor = new Color(0.18f, 0.22f, 0.38f);
                e.legsColor = new Color(0.14f, 0.14f, 0.16f);
                e.lootDropChance = 1.0f;
            });

            return a;
        }

        // =====================================================================
        // 3. PREFABS
        // =====================================================================
        private class GeneratedPrefabs
        {
            public TimeBonusPickup timeBonus;
            public BonusTimeChest bonusChest;
            public ExplosiveBarrel barrel;
            public LootPickup loot;
            public GrenadeProjectile grenade;
        }

        private static GeneratedPrefabs CreateAllPrefabs(GeneratedAssets assets)
        {
            EnsureFolder(PrefabsFolder);
            var p = new GeneratedPrefabs();

            // Time Bonus Hourglass Pillar
            p.timeBonus = CreatePrefab<TimeBonusPickup>($"{PrefabsFolder}/TimeBonusPillar.prefab", root =>
            {
                var col = root.AddComponent<SphereCollider>();
                col.isTrigger = true;
                col.radius = 1.15f;
                col.center = new Vector3(0f, 1.0f, 0f);

                var comp = root.AddComponent<TimeBonusPickup>();
                comp.bonusSeconds = 30f;

                var visualRoot = new GameObject("Visual");
                visualRoot.transform.SetParent(root.transform, false);
                visualRoot.transform.localPosition = new Vector3(0f, 1.2f, 0f);
                comp.rotatingVisual = visualRoot.transform;

                var crystal = GameObject.CreatePrimitive(PrimitiveType.Cube);
                crystal.name = "HourglassCrystal";
                crystal.transform.SetParent(visualRoot.transform, false);
                crystal.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
                crystal.transform.localScale = new Vector3(0.55f, 0.55f, 0.55f);
                Object.DestroyImmediate(crystal.GetComponent<Collider>());
                ApplyColor(crystal, "Mat_TimeBonusCrystal", new Color(0.2f, 0.92f, 1f), true);

                var basePedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                basePedestal.name = "Base";
                basePedestal.transform.SetParent(root.transform, false);
                basePedestal.transform.localPosition = new Vector3(0f, 0.22f, 0f);
                basePedestal.transform.localScale = new Vector3(0.65f, 0.22f, 0.65f);
                Object.DestroyImmediate(basePedestal.GetComponent<Collider>());
                ApplyColor(basePedestal, "Mat_TimeBonusBase", new Color(0.12f, 0.35f, 0.5f), false);

                var lightObj = new GameObject("Light");
                lightObj.transform.SetParent(visualRoot.transform, false);
                var l = lightObj.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.2f, 0.9f, 1f);
                l.range = 6f;
                l.intensity = 3.2f;
            });

            // Bonus Time Yellow Chest
            p.bonusChest = CreatePrefab<BonusTimeChest>($"{PrefabsFolder}/BonusTimeChest.prefab", root =>
            {
                var col = root.AddComponent<BoxCollider>();
                col.isTrigger = true;
                col.size = new Vector3(1.5f, 1.4f, 1.5f);
                col.center = new Vector3(0f, 0.7f, 0f);

                var comp = root.AddComponent<BonusTimeChest>();
                comp.bonusTimeDuration = 30f;

                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = "ChestBody";
                box.transform.SetParent(root.transform, false);
                box.transform.localPosition = new Vector3(0f, 0.42f, 0f);
                box.transform.localScale = new Vector3(0.95f, 0.72f, 0.65f);
                Object.DestroyImmediate(box.GetComponent<Collider>());
                ApplyColor(box, "Mat_BonusChestBody", new Color(1f, 0.8f, 0.1f), false);

                var star = GameObject.CreatePrimitive(PrimitiveType.Cube);
                star.name = "BonusGem";
                star.transform.SetParent(root.transform, false);
                star.transform.localPosition = new Vector3(0f, 1.25f, 0f);
                star.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
                star.transform.localScale = new Vector3(0.35f, 0.35f, 0.35f);
                Object.DestroyImmediate(star.GetComponent<Collider>());
                ApplyColor(star, "Mat_BonusChestGem", new Color(1f, 0.92f, 0.2f), true);
                comp.rotatingVisual = star.transform;

                var lObj = new GameObject("Light");
                lObj.transform.SetParent(star.transform, false);
                var l = lObj.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.82f, 0.12f);
                l.range = 6.5f;
                l.intensity = 3.5f;
            });

            // Red Explosive Barrel
            p.barrel = CreatePrefab<ExplosiveBarrel>($"{PrefabsFolder}/ExplosiveBarrel.prefab", root =>
            {
                var cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cyl.name = "BarrelMesh";
                cyl.transform.SetParent(root.transform, false);
                cyl.transform.localPosition = new Vector3(0f, 0.65f, 0f);
                cyl.transform.localScale = new Vector3(0.75f, 0.65f, 0.75f);
                ApplyColor(cyl, "Mat_ExplosiveBarrelRed", new Color(0.86f, 0.12f, 0.1f), false);

                var stripe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stripe.name = "HazardBand";
                stripe.transform.SetParent(root.transform, false);
                stripe.transform.localPosition = new Vector3(0f, 0.65f, 0f);
                stripe.transform.localScale = new Vector3(0.77f, 0.16f, 0.77f);
                Object.DestroyImmediate(stripe.GetComponent<Collider>());
                ApplyColor(stripe, "Mat_ExplosiveBarrelStripe", new Color(1f, 0.84f, 0.12f), false);

                root.AddComponent<ExplosiveBarrel>();
            });

            // Loot Pickup Base Prefab
            p.loot = CreatePrefab<LootPickup>($"{PrefabsFolder}/LootPickup.prefab", root =>
            {
                var col = root.AddComponent<SphereCollider>();
                col.isTrigger = true;
                col.radius = 0.95f;
                col.center = new Vector3(0f, 0.45f, 0f);
                root.AddComponent<LootPickup>();
            });

            // Grenade Projectile Prefab
            p.grenade = CreatePrefab<GrenadeProjectile>($"{PrefabsFolder}/GrenadeProjectile.prefab", root =>
            {
                var sph = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sph.name = "Shell";
                sph.transform.SetParent(root.transform, false);
                sph.transform.localScale = Vector3.one * 0.22f;
                Object.DestroyImmediate(sph.GetComponent<Collider>());
                ApplyColor(sph, "Mat_GrenadeShell", new Color(0.24f, 0.48f, 0.22f), false);

                var col = root.AddComponent<SphereCollider>();
                col.radius = 0.13f;
                var rb = root.AddComponent<Rigidbody>();
                rb.mass = 0.6f;
                rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
                root.AddComponent<GrenadeProjectile>();
            });

            return p;
        }

        // =====================================================================
        // 4. SPRINGFIELD SCENE, PLAYER HOMER, BOUNDED ARENA & NAVMESH
        // =====================================================================
        private static void SetupSpringfieldScene(GeneratedAssets assets, GeneratedPrefabs prefabs, AnimatorController homerController)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != SpringfieldScenePath)
            {
                if (File.Exists(SpringfieldScenePath))
                {
                    scene = EditorSceneManager.OpenScene(SpringfieldScenePath, OpenSceneMode.Single);
                }
            }

            // 1. Ensure Level1Full MeshColliders are non-convex (critical so Springfield streets/buildings collide accurately!)
            GameObject levelObj = GameObject.Find("Level1Full");
            if (levelObj != null)
            {
                foreach (var mc in levelObj.GetComponentsInChildren<MeshCollider>(true))
                {
                    if (mc.convex)
                    {
                        mc.convex = false;
                        EditorUtility.SetDirty(mc);
                    }
                }
            }

            // 2. Setup Player root (CC + RE4PlayerController) with the Character Prefab (holding CharacterProfile) as child
            Vector3 spawnPos = new Vector3(-229.02f, 3.6f, 179.66f);
            Quaternion spawnRot = Quaternion.Euler(0f, 180f, 0f);

            GameObject playerRoot = GameObject.Find("Player");
            if (playerRoot == null) playerRoot = GameObject.Find("Player_Homer");
            if (playerRoot != null)
            {
                playerRoot.name = "Player";
                spawnPos = playerRoot.transform.position;
                spawnRot = playerRoot.transform.rotation;
            }
            else
            {
                GameObject rawHomer = GameObject.Find("homer");
                if (rawHomer != null && rawHomer.transform.parent == null)
                {
                    spawnPos = rawHomer.transform.position;
                    spawnRot = rawHomer.transform.rotation;
                }

                playerRoot = new GameObject("Player");
                playerRoot.transform.position = RaycastGround(spawnPos, spawnPos.y) + Vector3.up * 0.08f;
                playerRoot.transform.rotation = spawnRot;

                if (rawHomer != null && rawHomer.transform.parent == null)
                {
                    rawHomer.transform.SetParent(playerRoot.transform, false);
                    rawHomer.transform.localPosition = Vector3.zero;
                    rawHomer.transform.localRotation = Quaternion.identity;
                }
            }

            playerRoot.tag = "Player";

            var cc = GetOrAdd<CharacterController>(playerRoot);
            cc.height = 1.8f;
            cc.radius = 0.4f;
            cc.center = new Vector3(0f, 0.92f, 0f);
            cc.stepOffset = 0.45f;
            cc.slopeLimit = 50f;

            // Ensure a child character prefab exists under Player (keep user's existing child character prefab if present!)
            global::Character childCharacter = playerRoot.GetComponentInChildren<global::Character>(true);
            GameObject characterChildObj = childCharacter != null ? childCharacter.gameObject : null;
            if (characterChildObj == null)
            {
                GameObject homerPrefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>($"{HomerFolder}/homer.prefab");
                if (homerPrefabAsset != null)
                {
                    characterChildObj = PrefabUtility.InstantiatePrefab(homerPrefabAsset, playerRoot.transform) as GameObject;
                    if (characterChildObj != null)
                    {
                        characterChildObj.transform.localPosition = Vector3.zero;
                        characterChildObj.transform.localRotation = Quaternion.identity;
                        childCharacter = characterChildObj.GetComponent<global::Character>();
                    }
                }
            }

            if (characterChildObj != null)
            {
                var anim = characterChildObj.GetComponentInChildren<Animator>();
                if (anim == null) anim = characterChildObj.AddComponent<Animator>();
                if (anim.runtimeAnimatorController == null && homerController != null)
                {
                    anim.runtimeAnimatorController = homerController;
                }
                anim.applyRootMotion = false;

                if (childCharacter == null)
                {
                    childCharacter = characterChildObj.GetComponent<global::Character>();
                }
                if (childCharacter != null && childCharacter.Profile == null)
                {
                    childCharacter.SetProfile(assets.homer);
                    EditorUtility.SetDirty(childCharacter);
                }
            }

            // Remove stray Character component on parent Player root if an older setup added it
            var parentChar = playerRoot.GetComponent<global::Character>();
            if (parentChar != null) Object.DestroyImmediate(parentChar);

            var input = GetOrAdd<RE4PlayerInput>(playerRoot);
            var health = GetOrAdd<PlayerHealth>(playerRoot);
            var inventory = GetOrAdd<PlayerInventory>(playerRoot);
            var laser = GetOrAdd<RE4LaserSight>(playerRoot);
            var animBridge = GetOrAdd<MercenaryAnimatorBridge>(playerRoot);
            if (characterChildObj != null) animBridge.animator = characterChildObj.GetComponentInChildren<Animator>();

            var weaponCtrl = GetOrAdd<RE4WeaponController>(playerRoot);
            weaponCtrl.inventory = inventory;
            weaponCtrl.laserSight = laser;
            weaponCtrl.animatorBridge = animBridge;
            weaponCtrl.grenadePrefab = prefabs.grenade;
            weaponCtrl.fragGrenadePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Grenades/Frag Grenade.prefab");
            weaponCtrl.incendiaryGrenadePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Grenades/Incendiary Grenade.prefab");
            weaponCtrl.flashGrenadePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Grenades/Flash Grenade.prefab");

            var playerCtrl = GetOrAdd<RE4PlayerController>(playerRoot);
            playerCtrl.characterProfile = childCharacter != null && childCharacter.Profile != null ? childCharacter.Profile : assets.homer;
            playerCtrl.input = input;
            playerCtrl.weaponController = weaponCtrl;
            playerCtrl.laserSight = laser;
            playerCtrl.health = health;
            playerCtrl.inventory = inventory;
            playerCtrl.animatorBridge = animBridge;

            // 3. Configure Main Camera as RE4 Over-The-Shoulder Camera
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                var re4Cam = mainCam.GetComponent<RE4CameraController>();
                if (re4Cam == null) re4Cam = mainCam.gameObject.AddComponent<RE4CameraController>();
                re4Cam.target = playerRoot.transform;
                re4Cam.playerController = playerCtrl;
                playerCtrl.cameraController = re4Cam;
                weaponCtrl.cameraController = re4Cam;
                mainCam.transform.position = playerRoot.transform.position + playerRoot.transform.TransformDirection(new Vector3(0.55f, 1.6f, -2.65f));
                mainCam.transform.LookAt(playerRoot.transform.position + Vector3.up * 1.35f);
            }

            // 4. Build Bounded Springfield Mercenaries Arena (idempotent rebuild)
            GameObject oldArena = GameObject.Find("MercenariesArena_Springfield1");
            if (oldArena != null) Object.DestroyImmediate(oldArena);

            GameObject arenaRoot = new GameObject("MercenariesArena_Springfield1");

            // Boundary Hazard Walls
            BuildArenaBoundaries(arenaRoot.transform);

            // Spawn Points snapped to Springfield ground across Evergreen Terrace, side yards & Kwik-E-Mart / Gas Station
            Vector3[] rawSpawns =
            {
                new Vector3(-208f, 10f, 168f),
                new Vector3(-254f, 10f, 166f),
                new Vector3(-275f, 10f, 178f),
                new Vector3(-194f, 10f, 196f),
                new Vector3(-232f, 10f, 218f),
                new Vector3(-262f, 10f, 224f),
                new Vector3(-204f, 10f, 248f),
                new Vector3(-242f, 10f, 260f),
                new Vector3(-266f, 10f, 276f),
                new Vector3(-212f, 10f, 286f),
                new Vector3(-246f, 10f, 302f),
                new Vector3(-226f, 10f, 316f),
                new Vector3(-272f, 10f, 152f),
                new Vector3(-196f, 10f, 154f)
            };

            var spawnList = new List<Transform>();
            var spawnsContainer = new GameObject("EnemySpawnPoints").transform;
            spawnsContainer.SetParent(arenaRoot.transform, false);

            for (int i = 0; i < rawSpawns.Length; i++)
            {
                Vector3 groundPos = RaycastGround(rawSpawns[i], 3.5f);
                var sp = new GameObject($"SpawnPoint_{i + 1:00}");
                sp.transform.SetParent(spawnsContainer, false);
                sp.transform.position = groundPos;
                spawnList.Add(sp.transform);
            }

            // 5 Time Bonus Pillars (+30s, +30s, +60s, +60s, +90s)
            (Vector3 pos, float secs)[] timeBonuses =
            {
                (new Vector3(-256f, 10f, 174f), 30f),  // Near Flanders House
                (new Vector3(-198f, 10f, 184f), 30f),  // East Evergreen Terrace
                (new Vector3(-240f, 10f, 245f), 60f),  // Mid-street intersection
                (new Vector3(-252f, 10f, 296f), 60f),  // Gas Station pumps
                (new Vector3(-212f, 10f, 306f), 90f)   // Kwik-E-Mart front!
            };

            var pickupsContainer = new GameObject("MercenariesPickups").transform;
            pickupsContainer.SetParent(arenaRoot.transform, false);

            foreach (var tb in timeBonuses)
            {
                var inst = PrefabUtility.InstantiatePrefab(prefabs.timeBonus, pickupsContainer) as TimeBonusPickup;
                if (inst != null)
                {
                    inst.transform.position = RaycastGround(tb.pos, 3.5f);
                    inst.bonusSeconds = tb.secs;
                    inst.name = $"TimeBonus_+{Mathf.RoundToInt(tb.secs)}s";
                }
            }

            // 3 Bonus Time Yellow Chests (+1000/kill for 30s)
            Vector3[] chestSpots =
            {
                new Vector3(-224f, 10f, 166f), // Street across Simpsons House
                new Vector3(-262f, 10f, 258f), // Approach to Gas Station
                new Vector3(-206f, 10f, 292f)  // Outside Kwik-E-Mart
            };

            for (int i = 0; i < chestSpots.Length; i++)
            {
                var inst = PrefabUtility.InstantiatePrefab(prefabs.bonusChest, pickupsContainer) as BonusTimeChest;
                if (inst != null)
                {
                    inst.transform.position = RaycastGround(chestSpots[i], 3.5f);
                    inst.name = $"BonusTimeChest_{i + 1}";
                }
            }

            // 8 Red Explosive Barrels placed at choke points!
            Vector3[] barrelSpots =
            {
                new Vector3(-218f, 10f, 174f),
                new Vector3(-244f, 10f, 172f),
                new Vector3(-228f, 10f, 210f),
                new Vector3(-250f, 10f, 232f),
                new Vector3(-216f, 10f, 255f),
                new Vector3(-248f, 10f, 282f),
                new Vector3(-254f, 10f, 305f),
                new Vector3(-218f, 10f, 302f)
            };

            var barrelsContainer = new GameObject("ExplosiveBarrels").transform;
            barrelsContainer.SetParent(arenaRoot.transform, false);

            for (int i = 0; i < barrelSpots.Length; i++)
            {
                var inst = PrefabUtility.InstantiatePrefab(prefabs.barrel, barrelsContainer) as ExplosiveBarrel;
                if (inst != null)
                {
                    inst.transform.position = RaycastGround(barrelSpots[i], 3.5f);
                    inst.name = $"ExplosiveBarrel_{i + 1}";
                }
            }

            // 5. Managers, Spawner, Audio & HUD
            var gmObj = new GameObject("MercenariesGameManager");
            gmObj.transform.SetParent(arenaRoot.transform, false);
            var gm = gmObj.AddComponent<MercenariesGameManager>();
            gm.player = playerCtrl;
            gm.rosterProfiles = new List<CharacterProfile> { assets.homer, assets.marge, assets.bart, assets.apu, assets.lisa };

            var spawnerObj = new GameObject("EnemyWaveSpawner");
            spawnerObj.transform.SetParent(arenaRoot.transform, false);
            var spawner = spawnerObj.AddComponent<EnemyWaveSpawner>();
            spawner.standardGanado = assets.ganadoStandard;
            spawner.fastGanado = assets.ganadoFast;
            EnemyArchetypeData flandersBoss = AssetDatabase.LoadAssetAtPath<EnemyArchetypeData>("Assets/NPCs/Ned/Enemy_Flanders.asset");
            spawner.chainsawBoss = flandersBoss != null ? flandersBoss : assets.drSalvador;
            spawner.lootPickupPrefab = prefabs.loot;
            spawner.handGrenadeData = assets.handGrenade;
            spawner.flashGrenadeData = assets.flashGrenade;
            spawner.spawnPoints = spawnList;
            gm.spawner = spawner;

            var audioObj = new GameObject("ProceduralAudioManager");
            audioObj.transform.SetParent(arenaRoot.transform, false);
            audioObj.AddComponent<ProceduralAudioManager>();

            var hudObj = new GameObject("MercenariesHUD");
            hudObj.transform.SetParent(arenaRoot.transform, false);
            hudObj.AddComponent<MercenariesHUD>();

            // 6. Scoped NavMeshSurface covering the bounded Springfield arena + Auto-Bake!
            var navObj = new GameObject("ArenaNavMeshSurface");
            navObj.transform.SetParent(arenaRoot.transform, false);
            var navSurface = navObj.AddComponent<NavMeshSurface>();
            navSurface.collectObjects = CollectObjects.Volume;
            navSurface.center = ArenaCenter;
            navSurface.size = ArenaSize;
            navSurface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            navSurface.BuildNavMesh();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void BuildArenaBoundaries(Transform parent)
        {
            var container = new GameObject("ArenaBoundaries");
            container.transform.SetParent(parent, false);

            float minX = ArenaCenter.x - ArenaSize.x * 0.5f;
            float maxX = ArenaCenter.x + ArenaSize.x * 0.5f;
            float minZ = ArenaCenter.z - ArenaSize.z * 0.5f;
            float maxZ = ArenaCenter.z + ArenaSize.z * 0.5f;
            float wallY = 5.5f;
            float wallHeight = 8f;

            CreateBoundaryWall(container.transform, "Wall_North", new Vector3(ArenaCenter.x, wallY, maxZ), new Vector3(ArenaSize.x, wallHeight, 1.2f));
            CreateBoundaryWall(container.transform, "Wall_South", new Vector3(ArenaCenter.x, wallY, minZ), new Vector3(ArenaSize.x, wallHeight, 1.2f));
            CreateBoundaryWall(container.transform, "Wall_West", new Vector3(minX, wallY, ArenaCenter.z), new Vector3(1.2f, wallHeight, ArenaSize.z));
            CreateBoundaryWall(container.transform, "Wall_East", new Vector3(maxX, wallY, ArenaCenter.z), new Vector3(1.2f, wallHeight, ArenaSize.z));
        }

        private static void CreateBoundaryWall(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            var wall = new GameObject(name);
            wall.transform.SetParent(parent, false);
            wall.transform.position = pos;
            var bc = wall.AddComponent<BoxCollider>();
            bc.size = size;

            // Low visual yellow/black hazard rail along the road boundary so arena limits are readable
            var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rail.name = "HazardRail";
            rail.transform.SetParent(wall.transform, false);
            rail.transform.localPosition = new Vector3(0f, -1.6f, 0f);
            rail.transform.localScale = new Vector3(size.x, 0.35f, size.z);
            Object.DestroyImmediate(rail.GetComponent<Collider>());
            ApplyColor(rail, "Mat_ArenaBoundaryHazard", new Color(1f, 0.78f, 0.08f), true);
        }

        private static Vector3 RaycastGround(Vector3 probePos, float fallbackY)
        {
            Vector3 start = new Vector3(probePos.x, 65f, probePos.z);
            RaycastHit[] hits = Physics.RaycastAll(start, Vector3.down, 110f, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            for (int i = 0; i < hits.Length; i++)
            {
                // Pick reasonable ground elevation (Springfield roads & lawns are around Y = 2.5 to 9)
                if (hits[i].point.y >= 0.5f && hits[i].point.y <= 14f && hits[i].normal.y > 0.55f)
                {
                    return hits[i].point;
                }
            }
            return new Vector3(probePos.x, fallbackY, probePos.z);
        }

        // =====================================================================
        // HELPERS
        // =====================================================================
        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T comp = go.GetComponent<T>();
            if (comp == null) comp = go.AddComponent<T>();
            return comp;
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        private static T CreateOrUpdateAsset<T>(string path, System.Action<T> configure) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            configure?.Invoke(asset);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static T CreatePrefab<T>(string path, System.Action<GameObject> build) where T : Component
        {
            var temp = new GameObject(Path.GetFileNameWithoutExtension(path));
            build(temp);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, path);
            Object.DestroyImmediate(temp);
            return prefab != null ? prefab.GetComponent<T>() : null;
        }

        private static void ApplyColor(GameObject go, string matName, Color color, bool unlit)
        {
            var r = go.GetComponent<Renderer>();
            if (r == null) return;

            EnsureFolder(MaterialsFolder);
            string matPath = $"{MaterialsFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                Shader shader = unlit
                    ? (Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"))
                    : (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            EditorUtility.SetDirty(mat);
            r.sharedMaterial = mat;
        }

        private static T LoadFirstAssetOfType<T>(string path) where T : Object
        {
            Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
            foreach (var obj in all)
            {
                if (obj is T typed) return typed;
            }
            return null;
        }

        private static AnimationClip LoadFirstAnimationClip(string path)
        {
            Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
            foreach (var obj in all)
            {
                if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    return clip;
                }
            }
            return null;
        }

        private static GameObject FindCharacterPrefab(string characterName)
        {
            string lower = characterName.ToLowerInvariant();
            string[] candidatePaths =
            {
                $"Assets/Characters/{characterName}/{lower}.prefab",
                $"Assets/Characters/{characterName}/{characterName}.prefab",
                $"Assets/Characters/{lower}.prefab",
                $"Assets/Characters/{characterName}.prefab"
            };

            for (int i = 0; i < candidatePaths.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(candidatePaths[i]);
                if (prefab != null) return prefab;
            }

            return null;
        }

        private static AnimationClip GetClip(Dictionary<string, AnimationClip> dict, string key)
        {
            return dict.TryGetValue(key, out var clip) ? clip : null;
        }

        private static AnimatorState AddState(AnimatorStateMachine sm, string name, AnimationClip clip, Vector3 pos)
        {
            AnimatorState state = sm.AddState(name, pos);
            state.motion = clip;
            return state;
        }

        private static void AddCondTransition(AnimatorState from, AnimatorState to, float duration, bool hasExitTime,
            params (AnimatorConditionMode mode, float threshold, string param)[] conds)
        {
            var tr = from.AddTransition(to);
            tr.hasExitTime = hasExitTime;
            tr.duration = duration;
            tr.hasFixedDuration = true;
            foreach (var c in conds)
            {
                tr.AddCondition(c.mode, c.threshold, c.param);
            }
        }

        private static void AddAnyTransition(AnimatorStateMachine sm, AnimatorState to, float duration, bool canTransitionToSelf,
            params (AnimatorConditionMode mode, float threshold, string param)[] conds)
        {
            var tr = sm.AddAnyStateTransition(to);
            tr.hasExitTime = false;
            tr.duration = duration;
            tr.hasFixedDuration = true;
            tr.canTransitionToSelf = canTransitionToSelf;
            foreach (var c in conds)
            {
                tr.AddCondition(c.mode, c.threshold, c.param);
            }
        }

        private static void AddExitTransition(AnimatorState from, AnimatorState to, float exitTime, float duration,
            params (AnimatorConditionMode mode, float threshold, string param)[] conds)
        {
            var tr = from.AddTransition(to);
            tr.hasExitTime = true;
            tr.exitTime = exitTime;
            tr.duration = duration;
            tr.hasFixedDuration = true;
            foreach (var c in conds)
            {
                tr.AddCondition(c.mode, c.threshold, c.param);
            }
        }
    }
}
#endif
