#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using SimpsonsMercenaries.Core;
using SimpsonsMercenaries.Data;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SimpsonsMercenaries.Editor
{
    /*
     Editor automático para Apu Nahasapeemapetilon (Contraparte para Albert Wesker de RE4 2005):
     - Configura la Apu T-Pose.fbx y todas las 17 animaciones
     - Construye el Animator Controller de Apu
       (Pistola & Rifle locomotion/aim/shoot/hit, Lanzar Grenadas, Golpe, Chikyo Chagi, Muerte y Victoria)
     - Configura las 3 skins (Apu American, Apu Army, Apu Barbershop)
     - Extrae mallas desde Blockbench mostrando OBJs para Silenced Handgun y Semi-Auto Rifle,
       localiza todos los 29 materiales creando materiales URP, y crea Prefabs y Datas calibradas para las armas
     - Configura a Apu con las stats de Albert Wesker, 3 armas & ataques a melé
     - combina el prefab de Apu con Apu.controller, Avatar, CapsuleCollider, Apu.asset y 3 skins
     - Añade Apu.asset a MercenariesGameManager.rosterProfiles en Springfield al abrirse
    */
    [InitializeOnLoad]
    public static class ApuCharacterSetup
    {
        private const string AutoSetupSessionKey = "SimpsonsMercenaries.ApuAutoSetup_v1";

        private const string ApuFolder = "Assets/Characters/Apu";
        private const string ApuBaseFbxPath = ApuFolder + "/Apu T-Pose.fbx";
        private const string ApuPrefabPath = ApuFolder + "/Apu.prefab";
        private const string ApuProfilePath = ApuFolder + "/Character_Apu.asset";
        private const string ApuControllerPath = ApuFolder + "/Apu.controller";

        // Skins riggeadas
        private const string AmericanSkinFbxPath = ApuFolder + "/Skins/Apu (American)/a_american.fbx";
        private const string ArmySkinFbxPath = ApuFolder + "/Skins/Apu (Army)/a_army.fbx";
        private const string BarbershopSkinFbxPath = ApuFolder + "/Skins/Apu (Barbershop)/a_besharp.fbx";

        // Arma 1: Pistola Silenciada
        private const string SilentPistolFolder = ApuFolder + "/Silent Pistol";
        private const string SilentPistolObjPath = SilentPistolFolder + "/Silent Pistol.obj";
        private const string SilentPistolMaterialsFolder = SilentPistolFolder + "/Materials";
        private const string SilentPistolMeshPath = SilentPistolFolder + "/SilentPistol_Clean.asset";
        private const string SilentPistolPrefabPath = SilentPistolFolder + "/SilentPistol.prefab";
        private const string SilentPistolAssetPath = SilentPistolFolder + "/Weapon_SilencedHandgun.asset";

        // Arma 2: Magnum Killer7
        private const string MagnumFolder = ApuFolder + "/Magnum";
        private const string MagnumObjPath = MagnumFolder + "/Magnum_Revolver.obj";
        private const string MagnumMtlPath = MagnumFolder + "/Magnum_Revolver.mtl";
        private const string MagnumMaterialsFolder = MagnumFolder + "/Materials";
        private const string MagnumPrefabPath = MagnumFolder + "/Killer7.prefab";
        private const string MagnumAssetPath = MagnumFolder + "/Weapon_Killer7.asset";

        // Arma 3: Rifle Semi-Automático
        private const string RifleFolder = ApuFolder + "/Semi-Auto Rifle";
        private const string RifleObjPath = RifleFolder + "/7.62mm Battle Rifle.obj";
        private const string RifleMaterialsFolder = RifleFolder + "/Materials";
        private const string RifleMeshPath = RifleFolder + "/BattleRifle_Clean.asset";
        private const string RiflePrefabPath = RifleFolder + "/ApuSemiAutoRifle.prefab";
        private const string RifleAssetPath = RifleFolder + "/Weapon_ApuSemiAutoRifle.asset";

        private readonly struct ClipSpec
        {
            public readonly string fileName;
            public readonly string clipName;
            public readonly bool loop;
            public readonly bool lockRoot;

            public ClipSpec(string fileName, string clipName, bool loop, bool lockRoot = false)
            {
                this.fileName = fileName;
                this.clipName = clipName;
                this.loop = loop;
                this.lockRoot = lockRoot;
            }
        }

        private static readonly ClipSpec[] AllApuClips =
        {
            new ClipSpec("Apu Pistol Idle.fbx",     "Pistol Idle",         true),
            new ClipSpec("Apu Pistol Walk.fbx",     "Pistol Walk",         true),
            new ClipSpec("Apu Pistol Run.fbx",      "Pistol Run",          true),
            new ClipSpec("Apu Pistol Aim.fbx",      "Pistol Aim",          true),
            new ClipSpec("Apu Pistol Shoot.fbx",    "Shooting Pistol",     false),
            new ClipSpec("Apu Pistol Reaction.fbx", "Hit Reaction Pistol", false),
            new ClipSpec("Apu Rifle Idle.fbx",      "Rifle Idle",          true),
            new ClipSpec("Apu Rifle Walk.fbx",      "Rifle Walk",          true),
            new ClipSpec("Apu Rifle Run.fbx",       "Rifle Run",           true),
            new ClipSpec("Apu Rifle Aim.fbx",       "Rifle Aim",           true),
            new ClipSpec("Apu Rifle Shoot.fbx",     "Shooting Rifle",      false),
            new ClipSpec("Apu Rifle Reaction.fbx",  "Hit Reaction Rifle",  false),
            new ClipSpec("Apu Throw.fbx",           "Throw Grenade",       false),
            new ClipSpec("Apu Thrust.fbx",          "Thrust Punch",        false),
            new ClipSpec("Apu Kick.fbx",            "Chikyo Chagi",        false),
            new ClipSpec("Apu Dying.fbx",           "Dying",               false),
            new ClipSpec("Apu Victory.fbx",         "Victory",             false, lockRoot: true),
        };

        static ApuCharacterSetup()
        {
            EditorApplication.update -= TryAutoSetupApuIfNeeded;
            EditorApplication.update += TryAutoSetupApuIfNeeded;
        }

        private static void TryAutoSetupApuIfNeeded()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= TryAutoSetupApuIfNeeded;

            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying) return;
            if (SessionState.GetBool(AutoSetupSessionKey, false)) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ApuBaseFbxPath) == null) return;

            bool needsSetup = false;

            AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ApuControllerPath);
            if (ctrl == null || ctrl.layers == null || ctrl.layers.Length == 0 ||
                ctrl.layers[0].stateMachine == null || ctrl.layers[0].stateMachine.states.Length < 15)
            {
                needsSetup = true;
            }

            CharacterProfile profile = AssetDatabase.LoadAssetAtPath<CharacterProfile>(ApuProfilePath);
            if (profile == null || profile.characterId != CharacterId.Apu ||
                profile.startingWeapons == null || profile.startingWeapons.Count < 3 ||
                profile.characterModelPrefab == null || profile.animatorController == null)
            {
                needsSetup = true;
            }

            if (AssetDatabase.LoadAssetAtPath<WeaponData>(SilentPistolAssetPath) == null ||
                AssetDatabase.LoadAssetAtPath<WeaponData>(MagnumAssetPath) == null ||
                AssetDatabase.LoadAssetAtPath<WeaponData>(RifleAssetPath) == null)
            {
                needsSetup = true;
            }

            SessionState.SetBool(AutoSetupSessionKey, true);
            if (!needsSetup) return;

            Debug.Log("[ApuCharacterSetup] Detected unconfigured Apu controller, weapons, or profile. Running automatic Apu (Albert Wesker) setup...");
            SetupApuCompleteInternal(showProgressBar: false, forceRebuildWeaponPrefabs: false);
        }

        [MenuItem("Simpsons Mercenaries/Setup Apu Prefab, Skins, Weapons & Animations", priority = 15)]
        public static void SetupApuComplete()
        {
            SetupApuCompleteInternal(showProgressBar: true, forceRebuildWeaponPrefabs: true);
        }

        private static void SetupApuCompleteInternal(bool showProgressBar, bool forceRebuildWeaponPrefabs)
        {
            try
            {
                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Apu (Albert Wesker) Setup", "Configuring Apu T-Pose.fbx Avatar...", 0.08f);

                Avatar apuAvatar = ConfigureBaseApuAvatar();
                if (apuAvatar == null)
                {
                    Debug.LogError($"[ApuCharacterSetup] Failed to generate/load Avatar from '{ApuBaseFbxPath}'.");
                    return;
                }

                // 1. Configura las 17 animaciones de Apu
                var clips = new Dictionary<string, AnimationClip>();
                for (int i = 0; i < AllApuClips.Length; i++)
                {
                    ClipSpec spec = AllApuClips[i];
                    if (showProgressBar)
                        EditorUtility.DisplayProgressBar("Apu (Albert Wesker) Setup", $"Configuring {spec.fileName}...", 0.12f + 0.34f * ((float)i / AllApuClips.Length));

                    string fbxPath = $"{ApuFolder}/{spec.fileName}";
                    AnimationClip clip = ConfigureClip(fbxPath, spec.clipName, spec.loop, apuAvatar, spec.lockRoot);
                    if (clip != null)
                    {
                        clips[spec.clipName] = clip;
                    }
                    else
                    {
                        Debug.LogWarning($"[ApuCharacterSetup] Missing AnimationClip in '{fbxPath}'.");
                    }
                }

                // 2. Construye el Animator Controller de Apu
                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Apu (Albert Wesker) Setup", "Building Apu.controller (17 states)...", 0.50f);
                AnimatorController controller = BuildApuController(clips);

                // 3. Configura las 3 skins
                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Apu (Albert Wesker) Setup", "Configuring American, Army & Barbershop skins...", 0.58f);
                EnsureRiggedSkinImporter(AmericanSkinFbxPath);
                EnsureRiggedSkinImporter(ArmySkinFbxPath);
                EnsureRiggedSkinImporter(BarbershopSkinFbxPath);

                // 4. Crea los prefabs y assets de las 3 armas de Wesker
                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Apu (Albert Wesker) Setup", "Building Silenced Handgun, Killer7 Magnum & Semi-Auto Rifle...", 0.72f);
                WeaponData silentPistolData = SetupSilencedHandgunWeapon(forceRebuildWeaponPrefabs);
                WeaponData killer7Data = SetupKiller7MagnumWeapon(forceRebuildWeaponPrefabs);
                WeaponData rifleData = SetupSemiAutoRifleWeapon(forceRebuildWeaponPrefabs);

                // 5. Configura a Apu con los stats y armas de Wesker
                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Apu (Albert Wesker) Setup", "Configuring Apu.asset (Albert Wesker stats)...", 0.84f);
                GameObject apuPrefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ApuPrefabPath);
                CharacterProfile apuProfile = ConfigureApuProfile(
                    apuPrefabAsset,
                    controller,
                    silentPistolData,
                    killer7Data,
                    rifleData);

                // 6. Conecta Apu.prefab con Animator Controller, Avatar, CapsuleCollider, CharacterProfile, 3 Skins
                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Apu (Albert Wesker) Setup", "Wiring Apu.prefab with animations and all 3 skins...", 0.92f);
                WireApuPrefab(apuAvatar, controller, apuProfile);

                // Reune la referencia del prefab en el perfil en caso de que Apu.prefab haya sido guardado
                apuPrefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ApuPrefabPath);
                if (apuProfile != null && apuPrefabAsset != null && apuProfile.characterModelPrefab != apuPrefabAsset)
                {
                    apuProfile.characterModelPrefab = apuPrefabAsset;
                    EditorUtility.SetDirty(apuProfile);
                }

                // 7. Conecta Apu.asset al activo escenario Springfield
                WireActiveSceneRosterIfPresent(apuProfile);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                if (showProgressBar && apuPrefabAsset != null)
                {
                    Selection.activeObject = apuPrefabAsset;
                    EditorGUIUtility.PingObject(apuPrefabAsset);
                }

                Debug.Log(
                    $"[ApuCharacterSetup] Complete! Configured {clips.Count}/{AllApuClips.Length} Apu animations, " +
                    $"built '{ApuControllerPath}', wired 3 skins (American, Army, Barbershop), " +
                    $"created Wesker weapons (Silenced Handgun, Killer7 Magnum, Semi-Auto Rifle), and updated '{ApuProfilePath}' & '{ApuPrefabPath}'.");
            }
            finally
            {
                if (showProgressBar)
                {
                    EditorUtility.ClearProgressBar();
                }
            }
        }

        // =====================================================================
        // 1. Avatar Base e importador de Animaciones
        // =====================================================================
        private static Avatar ConfigureBaseApuAvatar()
        {
            var baseImporter = AssetImporter.GetAtPath(ApuBaseFbxPath) as ModelImporter;
            if (baseImporter == null)
            {
                Debug.LogError($"[ApuCharacterSetup] ModelImporter not found at '{ApuBaseFbxPath}'.");
                return null;
            }

            bool dirty = false;
            if (!baseImporter.useFileScale)
            {
                baseImporter.useFileScale = true;
                dirty = true;
            }
            if (!Mathf.Approximately(baseImporter.globalScale, 1f))
            {
                baseImporter.globalScale = 1f;
                dirty = true;
            }
            if (!baseImporter.isReadable)
            {
                baseImporter.isReadable = true;
                dirty = true;
            }
            if (baseImporter.animationType != ModelImporterAnimationType.Generic)
            {
                baseImporter.animationType = ModelImporterAnimationType.Generic;
                dirty = true;
            }
            if (baseImporter.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            {
                baseImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                dirty = true;
            }

            if (dirty)
            {
                baseImporter.SaveAndReimport();
            }

            return LoadFirstAssetOfType<Avatar>(ApuBaseFbxPath);
        }

        private static AnimationClip ConfigureClip(string fbxPath, string clipName, bool shouldLoop, Avatar sourceAvatar, bool lockRoot)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[ApuCharacterSetup] ModelImporter not found at '{fbxPath}'.");
                return null;
            }

            bool dirty = false;
            if (!importer.importAnimation)
            {
                importer.importAnimation = true;
                dirty = true;
            }
            if (importer.animationType != ModelImporterAnimationType.Generic)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                dirty = true;
            }
            if (importer.avatarSetup != ModelImporterAvatarSetup.CopyFromOther || importer.sourceAvatar != sourceAvatar)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = sourceAvatar;
                dirty = true;
            }

            ModelImporterClipAnimation[] clipAnims = importer.clipAnimations;
            if (clipAnims == null || clipAnims.Length == 0)
            {
                clipAnims = importer.defaultClipAnimations;
                dirty = true;
            }

            if (clipAnims != null && clipAnims.Length > 0)
            {
                for (int i = 0; i < clipAnims.Length; i++)
                {
                    if (i == 0 && clipAnims[i].name != clipName)
                    {
                        clipAnims[i].name = clipName;
                        dirty = true;
                    }
                    if (clipAnims[i].loopTime != shouldLoop)
                    {
                        clipAnims[i].loopTime = shouldLoop;
                        dirty = true;
                    }
                    if (lockRoot && (!clipAnims[i].lockRootRotation || !clipAnims[i].lockRootPositionXZ || !clipAnims[i].lockRootHeightY))
                    {
                        clipAnims[i].lockRootRotation = true;
                        clipAnims[i].lockRootPositionXZ = true;
                        clipAnims[i].lockRootHeightY = true;
                        dirty = true;
                    }
                }

                if (dirty)
                {
                    importer.clipAnimations = clipAnims;
                }
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }

            return LoadFirstAnimationClip(fbxPath);
        }

        private static void EnsureRiggedSkinImporter(string fbxPath)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return;

            bool dirty = false;
            if (importer.animationType != ModelImporterAnimationType.Generic)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                dirty = true;
            }
            if (!importer.useFileScale)
            {
                importer.useFileScale = true;
                dirty = true;
            }
            if (dirty)
            {
                importer.SaveAndReimport();
            }
        }

        // =====================================================================
        // 2. ANIMATOR CONTROLLER (APU.CONTROLLER)
        // =====================================================================
        private static AnimatorController BuildApuController(Dictionary<string, AnimationClip> clips)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ApuControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ApuControllerPath);
            }
            else
            {
                while (controller.layers.Length > 1)
                {
                    controller.RemoveLayer(controller.layers.Length - 1);
                }

                if (controller.layers.Length == 0)
                {
                    controller.AddLayer("Base Layer");
                }

                AnimatorStateMachine existingSm = controller.layers[0].stateMachine;
                if (existingSm != null)
                {
                    foreach (AnimatorStateTransition tr in existingSm.anyStateTransitions) existingSm.RemoveAnyStateTransition(tr);
                    foreach (ChildAnimatorState st in existingSm.states) existingSm.RemoveState(st.state);
                    foreach (ChildAnimatorStateMachine sub in existingSm.stateMachines) existingSm.RemoveStateMachine(sub.stateMachine);
                }

                while (controller.parameters.Length > 0)
                {
                    controller.RemoveParameter(controller.parameters.Length - 1);
                }
            }

            // Parámetro para MercenaryAnimatorBridge
            // Note: Stunned & GetUp son omitidos ya que Apu carece de esos clips.
            controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsRunning", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsAiming", AnimatorControllerParameterType.Bool);
            controller.AddParameter("WeaponStyle", AnimatorControllerParameterType.Int);
            controller.AddParameter("Fire", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Throw", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("ThrustPunch", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Punch", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("ChikyoChagi", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Kick", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Victory", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            sm.anyStatePosition = new Vector3(30, -120, 0);
            sm.entryPosition = new Vector3(30, 0, 0);
            sm.exitPosition = new Vector3(1100, 350, 0);

            AnimatorState pistolIdle = AddState(sm, "Pistol Idle", GetClip(clips, "Pistol Idle"), new Vector3(300, 0, 0));
            AnimatorState pistolWalk = AddState(sm, "Pistol Walk", GetClip(clips, "Pistol Walk"), new Vector3(560, -60, 0));
            AnimatorState pistolRun = AddState(sm, "Pistol Run", GetClip(clips, "Pistol Run"), new Vector3(820, -60, 0));
            AnimatorState pistolAim = AddState(sm, "Pistol Aim", GetClip(clips, "Pistol Aim"), new Vector3(560, 40, 0));

            AnimatorState rifleIdle = AddState(sm, "Rifle Idle", GetClip(clips, "Rifle Idle"), new Vector3(300, 200, 0));
            AnimatorState rifleWalk = AddState(sm, "Rifle Walk", GetClip(clips, "Rifle Walk"), new Vector3(560, 140, 0));
            AnimatorState rifleRun = AddState(sm, "Rifle Run", GetClip(clips, "Rifle Run"), new Vector3(820, 140, 0));
            AnimatorState rifleAim = AddState(sm, "Rifle Aim", GetClip(clips, "Rifle Aim"), new Vector3(560, 240, 0));

            AnimatorState shootPistol = AddState(sm, "Shooting Pistol", GetClip(clips, "Shooting Pistol"), new Vector3(300, -220, 0));
            AnimatorState shootRifle = AddState(sm, "Shooting Rifle", GetClip(clips, "Shooting Rifle"), new Vector3(560, -220, 0));
            AnimatorState throwGrenade = AddState(sm, "Throw Grenade", GetClip(clips, "Throw Grenade"), new Vector3(820, -220, 0));
            AnimatorState thrustPunch = AddState(sm, "Thrust Punch", GetClip(clips, "Thrust Punch") ?? GetClip(clips, "Chikyo Chagi"), new Vector3(1080, -220, 0));
            AnimatorState chikyoChagi = AddState(sm, "Chikyo Chagi", GetClip(clips, "Chikyo Chagi") ?? GetClip(clips, "Thrust Punch"), new Vector3(1080, -120, 0));

            AnimatorState hitPistol = AddState(sm, "Hit Reaction Pistol", GetClip(clips, "Hit Reaction Pistol"), new Vector3(30, 260, 0));
            AnimatorState hitRifle = AddState(sm, "Hit Reaction Rifle", GetClip(clips, "Hit Reaction Rifle"), new Vector3(30, 340, 0));
            AnimatorState dying = AddState(sm, "Dying", GetClip(clips, "Dying"), new Vector3(30, 420, 0));
            AnimatorState victory = AddState(sm, "Victory", GetClip(clips, "Victory"), new Vector3(30, 500, 0));

            sm.defaultState = pistolIdle;

            // Locomotion de Pistola & Magnum
            AddLocomotionTransition(pistolIdle, pistolAim, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(pistolIdle, pistolRun, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.If, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(pistolIdle, pistolWalk, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.IfNot, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(pistolIdle, rifleIdle, 0.12f, (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));

            AddLocomotionTransition(pistolWalk, pistolAim, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(pistolWalk, pistolIdle, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.Less, 0.08f, "MoveSpeed"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(pistolWalk, pistolRun, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.If, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(pistolWalk, rifleWalk, 0.12f, (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));

            AddLocomotionTransition(pistolRun, pistolAim, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(pistolRun, pistolIdle, 0.15f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.Less, 0.08f, "MoveSpeed"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(pistolRun, pistolWalk, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.IfNot, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.08f, "MoveSpeed"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(pistolRun, rifleRun, 0.12f, (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));

            AddLocomotionTransition(pistolAim, rifleAim, 0.10f, (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(pistolAim, pistolRun, 0.10f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.If, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(pistolAim, pistolWalk, 0.10f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.IfNot, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(pistolAim, pistolIdle, 0.10f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"));

            // Locomotion del Rifle
            AddLocomotionTransition(rifleIdle, rifleAim, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(rifleIdle, rifleRun, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.If, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(rifleIdle, rifleWalk, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.IfNot, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(rifleIdle, pistolIdle, 0.12f, (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));

            AddLocomotionTransition(rifleWalk, rifleAim, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(rifleWalk, rifleIdle, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.Less, 0.08f, "MoveSpeed"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(rifleWalk, rifleRun, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.If, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(rifleWalk, pistolWalk, 0.12f, (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));

            AddLocomotionTransition(rifleRun, rifleAim, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(rifleRun, rifleIdle, 0.15f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.Less, 0.08f, "MoveSpeed"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(rifleRun, rifleWalk, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.IfNot, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.08f, "MoveSpeed"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(rifleRun, pistolRun, 0.12f, (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));

            AddLocomotionTransition(rifleAim, pistolAim, 0.10f, (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(rifleAim, rifleRun, 0.10f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.If, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(rifleAim, rifleWalk, 0.10f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.IfNot, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(rifleAim, rifleIdle, 0.10f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"));

            // Transición de Estados
            AddAnyTransition(sm, dying, 0.08f, false, (AnimatorConditionMode.If, 0f, "Die"));
            AddAnyTransition(sm, victory, 0.10f, false, (AnimatorConditionMode.If, 0f, "Victory"));
            AddAnyTransition(sm, hitPistol, 0.05f, false, (AnimatorConditionMode.If, 0f, "Hit"), (AnimatorConditionMode.NotEqual, 1f, "WeaponStyle"));
            AddAnyTransition(sm, hitRifle, 0.05f, false, (AnimatorConditionMode.If, 0f, "Hit"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddAnyTransition(sm, thrustPunch, 0.06f, false, (AnimatorConditionMode.If, 0f, "ThrustPunch"));
            AddAnyTransition(sm, thrustPunch, 0.06f, false, (AnimatorConditionMode.If, 0f, "Punch"));
            AddAnyTransition(sm, chikyoChagi, 0.06f, false, (AnimatorConditionMode.If, 0f, "ChikyoChagi"));
            AddAnyTransition(sm, chikyoChagi, 0.06f, false, (AnimatorConditionMode.If, 0f, "Kick"));
            AddAnyTransition(sm, throwGrenade, 0.06f, false, (AnimatorConditionMode.If, 0f, "Throw"));
            AddAnyTransition(sm, shootPistol, 0.04f, true, (AnimatorConditionMode.If, 0f, "Fire"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddAnyTransition(sm, shootRifle, 0.04f, true, (AnimatorConditionMode.If, 0f, "Fire"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));

            // Transiciones de salida a Aim / Idle
            AddExitTransition(shootPistol, pistolAim, 0.72f, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"));
            AddExitTransition(shootPistol, pistolIdle, 0.85f, 0.10f);

            AddExitTransition(shootRifle, rifleAim, 0.72f, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"));
            AddExitTransition(shootRifle, rifleIdle, 0.85f, 0.10f);

            AddExitTransition(throwGrenade, rifleAim, 0.82f, 0.10f, (AnimatorConditionMode.If, 0f, "IsAiming"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddExitTransition(throwGrenade, pistolAim, 0.82f, 0.10f, (AnimatorConditionMode.If, 0f, "IsAiming"));
            AddExitTransition(throwGrenade, rifleIdle, 0.88f, 0.10f, (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddExitTransition(throwGrenade, pistolIdle, 0.88f, 0.10f);

            AddExitTransition(thrustPunch, rifleIdle, 0.88f, 0.12f, (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddExitTransition(thrustPunch, pistolIdle, 0.88f, 0.12f);

            AddExitTransition(chikyoChagi, rifleIdle, 0.88f, 0.12f, (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddExitTransition(chikyoChagi, pistolIdle, 0.88f, 0.12f);

            AddExitTransition(hitPistol, pistolIdle, 0.85f, 0.10f);
            AddExitTransition(hitRifle, rifleIdle, 0.85f, 0.10f);

            EditorUtility.SetDirty(controller);
            return controller;
        }

        // =====================================================================
        // 3. Prefabs de Armas y Data de ALBERT WESKER
        // =====================================================================
        private static WeaponData SetupSilencedHandgunWeapon(bool forceRebuildPrefab)
        {
            EnsureFolder(SilentPistolMaterialsFolder);
            Material pistolMat = CreateOrUpdateUrpMaterial(
                $"{SilentPistolMaterialsFolder}/Mat_ApuSilentPistol.mat",
                $"{SilentPistolFolder}/Silent Pistol.png",
                smoothness: 0.35f,
                metallic: 0.25f);


            GameObject prefab = EnsureExtractedBlockbenchWeaponPrefab(
                srcObjPath: SilentPistolObjPath,
                bakedMeshAssetPath: SilentPistolMeshPath,
                bakedMeshName: "SilentPistol_Clean",
                prefabPath: SilentPistolPrefabPath,
                rootName: "SilentPistol",
                pickHighestYCluster: true,
                axRight: new Vector3(-1f, 0f, 0f),
                axUp: new Vector3(0f, 0.8660254f, -0.5f),
                axFwd: new Vector3(0f, -0.5f, -0.8660254f),
                gripCanon: new Vector3(0.0094f, 0.85f, -1.45f),
                uniformScale: 0.19376f,
                muzzleBakedPos: new Vector3(0f, 0.0638f, 0.183f),
                weaponMat: pistolMat,
                forceRebuild: forceRebuildPrefab);

            return CreateOrUpdateWeaponAsset(SilentPistolAssetPath, w =>
            {
                w.weaponId = "wesker_silenced_handgun";
                w.displayName = "Silenced Handgun";
                w.category = WeaponCategory.Handgun;
                w.grenadeType = GrenadeType.None;
                w.ammoLootType = LootType.HandgunAmmo;
                w.animatorWeaponStyle = 0;
                w.placeholderShape = WeaponVisualShape.Pistol;
                w.placeholderColor = new Color(0.14f, 0.15f, 0.18f);
                w.laserColor = new Color(1f, 0.08f, 0.08f, 0.92f);
                w.muzzleFlashColor = new Color(1f, 0.82f, 0.45f);
                if (prefab != null) w.customModelPrefab = prefab;
                w.modelLocalOffset = Vector3.zero;
                w.modelLocalEuler = new Vector3(90f, 0f, 0f);
                w.modelLocalScale = Vector3.one;

                w.damage = 88f;
                w.headshotMultiplier = 2.5f;
                w.legMultiplier = 0.90f;
                w.headStunChance = 0.85f;
                w.legStunChance = 0.85f;
                w.knockbackForce = 3.5f;
                w.knockdownOnHit = false;
                w.floorStunDuration = 0f;
                w.range = 68f;
                w.pelletsPerShot = 1;
                w.spreadAngle = 0.25f;
                w.maxPenetrations = 1;

                w.automatic = false;
                w.fireInterval = 0.22f;
                w.magazineCapacity = 15;
                w.reloadDuration = 0.85f;
                w.pickupAmmoAmount = 15;
                w.cameraRecoilKick = 0.95f;
                w.aimSwayMultiplier = 0.78f;
            });
        }

        private static WeaponData SetupKiller7MagnumWeapon(bool forceRebuildPrefab)
        {
            EnsureFolder(MagnumMaterialsFolder);
            Material mat00 = CreateOrUpdateUrpMaterial(
                $"{MagnumMaterialsFolder}/Mat_ApuMagnum_00.mat",
                $"{MagnumFolder}/we16_00_BM.png",
                smoothness: 0.56f,
                metallic: 0.62f);
            Material mat01 = CreateOrUpdateUrpMaterial(
                $"{MagnumMaterialsFolder}/Mat_ApuMagnum_01.mat",
                $"{MagnumFolder}/we16_01_BM.png",
                smoothness: 0.50f,
                metallic: 0.48f,
                normalMapPath: $"{MagnumFolder}/we16_01_NM.png");

            Dictionary<string, bool> mtlUses00 = ParseMagnumMtlUses00(MagnumMtlPath);


            GameObject prefab = EnsureMagnumPrefab(
                objPath: MagnumObjPath,
                prefabPath: MagnumPrefabPath,
                rootName: "Killer7",
                childLocalPos: new Vector3(0.0263f, -0.0770f, -0.0570f),
                childLocalEuler: Vector3.zero,
                childUniformScale: 0.35f,
                muzzleChildLocalPos: new Vector3(-0.075f, 0.435f, 1.005f),
                mat00: mat00,
                mat01: mat01,
                mtlUses00: mtlUses00,
                forceRebuild: forceRebuildPrefab);

            return CreateOrUpdateWeaponAsset(MagnumAssetPath, w =>
            {
                w.weaponId = "wesker_killer7";
                w.displayName = "Killer7";
                w.category = WeaponCategory.Magnum;
                w.grenadeType = GrenadeType.None;
                w.ammoLootType = LootType.MagnumAmmo;
                w.animatorWeaponStyle = 0;
                w.placeholderShape = WeaponVisualShape.Magnum;
                w.placeholderColor = new Color(0.55f, 0.57f, 0.62f);
                w.laserColor = new Color(1f, 0.06f, 0.06f, 0.95f);
                w.muzzleFlashColor = new Color(1f, 0.90f, 0.40f);
                if (prefab != null) w.customModelPrefab = prefab;
                w.modelLocalOffset = Vector3.zero;
                w.modelLocalEuler = new Vector3(90f, 0f, 0f);
                w.modelLocalScale = Vector3.one;

                w.damage = 780f;
                w.headshotMultiplier = 2.4f;
                w.legMultiplier = 1.0f;
                w.headStunChance = 1.0f;
                w.legStunChance = 1.0f;
                w.knockbackForce = 11.5f;
                w.knockdownOnHit = false;
                w.floorStunDuration = 0f;
                w.range = 85f;
                w.pelletsPerShot = 1;
                w.spreadAngle = 0.20f;
                w.maxPenetrations = 3;

                w.automatic = false;
                w.fireInterval = 0.65f;
                w.magazineCapacity = 7;
                w.reloadDuration = 1.25f;
                w.pickupAmmoAmount = 4;
                w.cameraRecoilKick = 2.9f;
                w.aimSwayMultiplier = 0.85f;
            });
        }

        private static WeaponData SetupSemiAutoRifleWeapon(bool forceRebuildPrefab)
        {
            EnsureFolder(RifleMaterialsFolder);
            Material rifleMat = CreateOrUpdateUrpMaterial(
                $"{RifleMaterialsFolder}/Mat_ApuBattleRifle.mat",
                $"{RifleFolder}/7.62mm Battle Rifle.png",
                smoothness: 0.30f,
                metallic: 0.22f);


            GameObject prefab = EnsureExtractedBlockbenchWeaponPrefab(
                srcObjPath: RifleObjPath,
                bakedMeshAssetPath: RifleMeshPath,
                bakedMeshName: "BattleRifle_Clean",
                prefabPath: RiflePrefabPath,
                rootName: "ApuSemiAutoRifle",
                pickHighestYCluster: false,
                axRight: new Vector3(-0.318095f, 0.399269f, 0.859884f).normalized,
                axUp: new Vector3(0.749723f, 0.661089f, -0.029619f).normalized,
                axFwd: new Vector3(-0.580285f, 0.635253f, -0.509630f).normalized,
                gripCanon: new Vector3(-0.1555f, 0.48f, 0.61f),
                uniformScale: 0.32981f,
                muzzleBakedPos: new Vector3(0f, 0.0696f, 0.688f),
                weaponMat: rifleMat,
                forceRebuild: forceRebuildPrefab);

            return CreateOrUpdateWeaponAsset(RifleAssetPath, w =>
            {
                w.weaponId = "wesker_semi_auto_rifle";
                w.displayName = "Semi-Auto Rifle";
                w.category = WeaponCategory.Rifle;
                w.grenadeType = GrenadeType.None;
                w.ammoLootType = LootType.RifleAmmo;
                w.animatorWeaponStyle = 1;
                w.placeholderShape = WeaponVisualShape.Rifle;
                w.placeholderColor = new Color(0.22f, 0.22f, 0.24f);
                w.laserColor = new Color(1f, 0.08f, 0.08f, 0.92f);
                w.muzzleFlashColor = new Color(1f, 0.88f, 0.42f);
                if (prefab != null) w.customModelPrefab = prefab;
                w.modelLocalOffset = Vector3.zero;
                w.modelLocalEuler = new Vector3(90f, 0f, 0f);
                w.modelLocalScale = Vector3.one;

                w.damage = 380f;
                w.headshotMultiplier = 2.8f;
                w.legMultiplier = 0.90f;
                w.headStunChance = 0.95f;
                w.legStunChance = 0.90f;
                w.knockbackForce = 7.2f;
                w.knockdownOnHit = false;
                w.floorStunDuration = 0f;
                w.range = 115f;
                w.pelletsPerShot = 1;
                w.spreadAngle = 0.12f;
                w.maxPenetrations = 3;

                w.automatic = false;
                w.fireInterval = 0.54f;
                w.magazineCapacity = 10;
                w.reloadDuration = 1.55f;
                w.pickupAmmoAmount = 5;
                w.cameraRecoilKick = 2.3f;
                w.aimSwayMultiplier = 0.68f;
            });
        }

        private static GameObject EnsureExtractedBlockbenchWeaponPrefab(
            string srcObjPath,
            string bakedMeshAssetPath,
            string bakedMeshName,
            string prefabPath,
            string rootName,
            bool pickHighestYCluster,
            Vector3 axRight,
            Vector3 axUp,
            Vector3 axFwd,
            Vector3 gripCanon,
            float uniformScale,
            Vector3 muzzleBakedPos,
            Material weaponMat,
            bool forceRebuild)
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            Mesh existingMesh = AssetDatabase.LoadAssetAtPath<Mesh>(bakedMeshAssetPath);
            if (existing != null && existingMesh != null && !forceRebuild)
            {
                return existing;
            }

            var importer = AssetImporter.GetAtPath(srcObjPath) as ModelImporter;
            if (importer != null && (!importer.isReadable || !Mathf.Approximately(importer.globalScale, 1f)))
            {
                importer.isReadable = true;
                importer.globalScale = 1f;
                importer.SaveAndReimport();
            }

            GameObject objAsset = AssetDatabase.LoadAssetAtPath<GameObject>(srcObjPath);
            MeshFilter srcFilter = objAsset != null ? objAsset.GetComponentInChildren<MeshFilter>(true) : null;
            if (srcFilter == null || srcFilter.sharedMesh == null)
            {
                Debug.LogWarning($"[ApuCharacterSetup] Missing MeshFilter in '{srcObjPath}'.");
                return existing;
            }

            Mesh bakedMesh = ExtractAndAlignClusterMesh(
                srcFilter.sharedMesh,
                ComputeAssetHierarchyMatrix(srcFilter.transform),
                pickHighestYCluster,
                axRight,
                axUp,
                axFwd,
                gripCanon,
                uniformScale,
                bakedMeshAssetPath,
                bakedMeshName);

            if (bakedMesh == null)
            {
                Debug.LogWarning($"[ApuCharacterSetup] Failed to extract clean weapon cluster from '{srcObjPath}'.");
                return existing;
            }

            GameObject root = new GameObject(rootName);
            try
            {
                GameObject modelGo = new GameObject(bakedMeshName);
                modelGo.transform.SetParent(root.transform, false);
                modelGo.transform.localPosition = Vector3.zero;
                modelGo.transform.localRotation = Quaternion.identity;
                modelGo.transform.localScale = Vector3.one;

                MeshFilter mf = modelGo.AddComponent<MeshFilter>();
                mf.sharedMesh = bakedMesh;

                MeshRenderer mr = modelGo.AddComponent<MeshRenderer>();
                if (weaponMat != null) mr.sharedMaterial = weaponMat;

                GameObject muzzleGo = new GameObject("Muzzle");
                muzzleGo.transform.SetParent(modelGo.transform, false);
                muzzleGo.transform.localPosition = muzzleBakedPos;
                muzzleGo.transform.localRotation = Quaternion.identity;
                muzzleGo.transform.localScale = Vector3.one;

                Debug.Log($"[ApuCharacterSetup] Built extracted clean '{prefabPath}' (verts={bakedMesh.vertexCount}, muzzle={muzzleBakedPos}).");
                return PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Mesh ExtractAndAlignClusterMesh(
            Mesh srcMesh,
            Matrix4x4 srcToRoot,
            bool pickHighestYCluster,
            Vector3 axRight,
            Vector3 axUp,
            Vector3 axFwd,
            Vector3 gripCanon,
            float uniformScale,
            string saveAssetPath,
            string meshName)
        {
            Vector3[] rawVerts = srcMesh.vertices;
            if (rawVerts == null || rawVerts.Length == 0) return null;

            int vCount = rawVerts.Length;
            Vector3[] verts = new Vector3[vCount];
            for (int i = 0; i < vCount; i++)
            {
                verts[i] = srcToRoot.MultiplyPoint3x4(rawVerts[i]);
            }

            var allTris = new List<int>(srcMesh.triangles.Length);
            for (int s = 0; s < srcMesh.subMeshCount; s++)
            {
                allTris.AddRange(srcMesh.GetTriangles(s));
            }
            if (allTris.Count < 3) return null;

            int[] parent = new int[vCount];
            for (int i = 0; i < vCount; i++) parent[i] = i;

            int Find(int x)
            {
                while (parent[x] != x)
                {
                    parent[x] = parent[parent[x]];
                    x = parent[x];
                }
                return x;
            }

            void Union(int a, int b)
            {
                int ra = Find(a);
                int rb = Find(b);
                if (ra != rb) parent[ra] = rb;
            }

            var posBucket = new Dictionary<Vector3Int, int>(vCount);
            for (int i = 0; i < vCount; i++)
            {
                Vector3 p = verts[i];
                var key = new Vector3Int(Mathf.RoundToInt(p.x * 1000f), Mathf.RoundToInt(p.y * 1000f), Mathf.RoundToInt(p.z * 1000f));
                if (posBucket.TryGetValue(key, out int prev))
                {
                    Union(i, prev);
                }
                else
                {
                    posBucket[key] = i;
                }
            }

            for (int t = 0; t + 2 < allTris.Count; t += 3)
            {
                Union(allTris[t], allTris[t + 1]);
                Union(allTris[t], allTris[t + 2]);
            }

            var compVerts = new Dictionary<int, List<int>>();
            for (int i = 0; i < vCount; i++)
            {
                int r = Find(i);
                if (!compVerts.TryGetValue(r, out List<int> list))
                {
                    list = new List<int>();
                    compVerts[r] = list;
                }
                list.Add(i);
            }

            var compIds = new List<int>(compVerts.Keys);
            int cCount = compIds.Count;
            Bounds[] compBounds = new Bounds[cCount];
            for (int c = 0; c < cCount; c++)
            {
                List<int> list = compVerts[compIds[c]];
                Bounds b = new Bounds(verts[list[0]], Vector3.zero);
                for (int k = 1; k < list.Count; k++) b.Encapsulate(verts[list[k]]);
                compBounds[c] = b;
            }

            const float mergeEps = 0.08f;
            const float mergeEpsSq = mergeEps * mergeEps;
            int[] cPar = new int[cCount];
            for (int i = 0; i < cCount; i++) cPar[i] = i;

            int CFind(int x)
            {
                while (cPar[x] != x)
                {
                    cPar[x] = cPar[cPar[x]];
                    x = cPar[x];
                }
                return x;
            }

            for (int i = 0; i < cCount; i++)
            {
                Bounds bi = compBounds[i];
                bi.Expand(mergeEps * 2f);
                List<int> listI = compVerts[compIds[i]];

                for (int j = i + 1; j < cCount; j++)
                {
                    if (CFind(i) == CFind(j)) continue;
                    if (!bi.Intersects(compBounds[j])) continue;

                    List<int> listJ = compVerts[compIds[j]];
                    bool near = false;
                    for (int a = 0; a < listI.Count && !near; a++)
                    {
                        Vector3 pa = verts[listI[a]];
                        for (int b = 0; b < listJ.Count; b++)
                        {
                            if ((pa - verts[listJ[b]]).sqrMagnitude <= mergeEpsSq)
                            {
                                near = true;
                                break;
                            }
                        }
                    }

                    if (near)
                    {
                        cPar[CFind(i)] = CFind(j);
                    }
                }
            }

            var clusters = new Dictionary<int, HashSet<int>>();
            for (int c = 0; c < cCount; c++)
            {
                int r = CFind(c);
                if (!clusters.TryGetValue(r, out HashSet<int> set))
                {
                    set = new HashSet<int>();
                    clusters[r] = set;
                }
                foreach (int vi in compVerts[compIds[c]]) set.Add(vi);
            }

            HashSet<int> chosenVerts = null;
            float bestMetric = float.NegativeInfinity;
            foreach (HashSet<int> set in clusters.Values)
            {
                if (set.Count < 100) continue;

                float metric;
                if (pickHighestYCluster)
                {
                    double sumY = 0.0;
                    foreach (int vi in set) sumY += verts[vi].y;
                    metric = (float)(sumY / set.Count);
                }
                else
                {
                    metric = set.Count;
                }

                if (metric > bestMetric)
                {
                    bestMetric = metric;
                    chosenVerts = set;
                }
            }

            if (chosenVerts == null) return null;

            Vector3[] srcNormals = srcMesh.normals;
            Vector2[] srcUvs = srcMesh.uv;
            bool hasNormals = srcNormals != null && srcNormals.Length == vCount;
            bool hasUvs = srcUvs != null && srcUvs.Length == vCount;
            Matrix4x4 normalSrcMat = srcToRoot.inverse.transpose;

            var oldToNew = new Dictionary<int, int>(chosenVerts.Count);
            var outVerts = new List<Vector3>(chosenVerts.Count);
            var outNormals = hasNormals ? new List<Vector3>(chosenVerts.Count) : null;
            var outUvs = hasUvs ? new List<Vector2>(chosenVerts.Count) : null;
            var outTris = new List<int>(allTris.Count / 2);

            Vector3 gripTarget = new Vector3(0f, 0f, 0.02f);

            int GetOrAddVert(int oldIdx)
            {
                if (oldToNew.TryGetValue(oldIdx, out int mapped)) return mapped;

                Vector3 v = verts[oldIdx];
                Vector3 canon = new Vector3(
                    Vector3.Dot(v, axRight),
                    Vector3.Dot(v, axUp),
                    Vector3.Dot(v, axFwd));
                Vector3 baked = (canon - gripCanon) * uniformScale + gripTarget;

                mapped = outVerts.Count;
                oldToNew[oldIdx] = mapped;
                outVerts.Add(baked);

                if (hasNormals)
                {
                    Vector3 n = normalSrcMat.MultiplyVector(srcNormals[oldIdx]).normalized;
                    Vector3 nCanon = new Vector3(
                        Vector3.Dot(n, axRight),
                        Vector3.Dot(n, axUp),
                        Vector3.Dot(n, axFwd)).normalized;
                    outNormals.Add(nCanon);
                }
                if (hasUvs)
                {
                    outUvs.Add(srcUvs[oldIdx]);
                }

                return mapped;
            }

            bool flipWinding = Vector3.Dot(Vector3.Cross(axRight, axUp), axFwd) < 0f;
            for (int t = 0; t + 2 < allTris.Count; t += 3)
            {
                int i0 = allTris[t];
                int i1 = allTris[t + 1];
                int i2 = allTris[t + 2];
                if (!chosenVerts.Contains(i0) || !chosenVerts.Contains(i1) || !chosenVerts.Contains(i2)) continue;

                int n0 = GetOrAddVert(i0);
                int n1 = GetOrAddVert(i1);
                int n2 = GetOrAddVert(i2);
                if (flipWinding)
                {
                    outTris.Add(n0);
                    outTris.Add(n2);
                    outTris.Add(n1);
                }
                else
                {
                    outTris.Add(n0);
                    outTris.Add(n1);
                    outTris.Add(n2);
                }
            }

            Mesh newMesh = new Mesh { name = meshName };
            newMesh.SetVertices(outVerts);
            if (hasNormals) newMesh.SetNormals(outNormals);
            if (hasUvs) newMesh.SetUVs(0, outUvs);
            newMesh.SetTriangles(outTris, 0);
            if (!hasNormals) newMesh.RecalculateNormals();
            newMesh.RecalculateTangents();
            newMesh.RecalculateBounds();

            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(saveAssetPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(newMesh, existing);
                existing.name = meshName;
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(newMesh);
                return existing;
            }

            AssetDatabase.CreateAsset(newMesh, saveAssetPath);
            return newMesh;
        }

        private static Dictionary<string, bool> ParseMagnumMtlUses00(string mtlAssetPath)
        {
            var result = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(mtlAssetPath)) return result;

            string currentMtl = null;
            foreach (string rawLine in File.ReadAllLines(mtlAssetPath))
            {
                string line = rawLine.Trim();
                if (line.StartsWith("newmtl ", StringComparison.OrdinalIgnoreCase))
                {
                    currentMtl = line.Substring(7).Trim();
                }
                else if (currentMtl != null && line.StartsWith("map_Kd ", StringComparison.OrdinalIgnoreCase))
                {
                    result[currentMtl] = line.IndexOf("we16_00", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            return result;
        }

        private static GameObject EnsureMagnumPrefab(
            string objPath,
            string prefabPath,
            string rootName,
            Vector3 childLocalPos,
            Vector3 childLocalEuler,
            float childUniformScale,
            Vector3 muzzleChildLocalPos,
            Material mat00,
            Material mat01,
            Dictionary<string, bool> mtlUses00,
            bool forceRebuild)
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(objPath);
            if (modelAsset == null)
            {
                Debug.LogWarning($"[ApuCharacterSetup] Magnum model not found at '{objPath}'.");
                return existing;
            }

            if (existing != null && !forceRebuild)
            {
                return existing;
            }

            GameObject root = new GameObject(rootName);
            try
            {
                GameObject modelInst = PrefabUtility.InstantiatePrefab(modelAsset) as GameObject;
                if (modelInst == null) modelInst = UnityEngine.Object.Instantiate(modelAsset);
                modelInst.transform.SetParent(root.transform, false);
                modelInst.transform.localPosition = childLocalPos;
                modelInst.transform.localEulerAngles = childLocalEuler;
                modelInst.transform.localScale = Vector3.one * childUniformScale;

                foreach (Collider col in root.GetComponentsInChildren<Collider>(true))
                {
                    UnityEngine.Object.DestroyImmediate(col);
                }

                foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Material[] srcMats = mr.sharedMaterials;
                    int count = Mathf.Max(1, srcMats != null ? srcMats.Length : 1);
                    Material[] mapped = new Material[count];
                    for (int i = 0; i < count; i++)
                    {
                        string mName = (srcMats != null && i < srcMats.Length && srcMats[i] != null) ? srcMats[i].name : string.Empty;
                        bool use00 = mtlUses00 != null && mtlUses00.TryGetValue(mName, out bool is00)
                            ? is00
                            : mName.IndexOf("Material__", StringComparison.OrdinalIgnoreCase) >= 0;
                        mapped[i] = use00 ? mat00 : mat01;
                    }
                    mr.sharedMaterials = mapped;
                }

                GameObject muzzleGo = new GameObject("Muzzle");
                muzzleGo.transform.SetParent(modelInst.transform, false);
                muzzleGo.transform.localPosition = muzzleChildLocalPos;
                muzzleGo.transform.localRotation = Quaternion.identity;
                muzzleGo.transform.localScale = Vector3.one;

                Debug.Log($"[ApuCharacterSetup] Built calibrated '{prefabPath}' (pos={childLocalPos}, scale={childUniformScale:F3}).");
                return PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static WeaponData CreateOrUpdateWeaponAsset(string assetPath, Action<WeaponData> configure)
        {
            WeaponData asset = AssetDatabase.LoadAssetAtPath<WeaponData>(assetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<WeaponData>();
                AssetDatabase.CreateAsset(asset, assetPath);
            }
            configure(asset);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        // =====================================================================
        // 4. APU.ASSET
        // =====================================================================
        private static CharacterProfile ConfigureApuProfile(
            GameObject apuPrefab,
            AnimatorController controller,
            WeaponData silentPistol,
            WeaponData killer7,
            WeaponData semiAutoRifle)
        {
            CharacterProfile profile = AssetDatabase.LoadAssetAtPath<CharacterProfile>(ApuProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<CharacterProfile>();
                AssetDatabase.CreateAsset(profile, ApuProfilePath);
            }

            profile.characterId = CharacterId.Apu;
            profile.displayName = "Apu";
            profile.re4Counterpart = "Albert Wesker";
            profile.description = "Lethal Mercenaries loadout modeled on RE4 (2005) Albert Wesker: Silenced Handgun, Killer7 Magnum, Semi-Auto Rifle, full grenade arsenal, Thrust Punch & Chikyo Chagi.";
            profile.accentColor = new Color(0.92f, 0.24f, 0.28f, 1f);

            // Autenticas stats de Wesker: durabilidad superhumana y velocidad superior
            profile.maxHealth = 1200f;
            profile.walkSpeed = 3.15f;
            profile.backwardSpeed = 2.10f;
            profile.runSpeed = 5.95f;
            profile.turnSpeedDegrees = 178f;
            profile.quickTurnDuration = 0.22f;

            // Armas de Wesker: Pistola con Silenciador, Killer7 Magnum, Semi-Auto Rifle,
            // SIN Cuchillo, 3 Granadas de Mano, 2 Incendiarias, 2 Flash y 1 Spray de Primeros Auxilios
            profile.startingWeapons = new List<WeaponLoadoutEntry>();
            if (silentPistol != null)
            {
                profile.startingWeapons.Add(new WeaponLoadoutEntry
                {
                    weapon = silentPistol,
                    startingMagazine = 15,
                    startingReserve = 30
                });
            }
            if (killer7 != null)
            {
                profile.startingWeapons.Add(new WeaponLoadoutEntry
                {
                    weapon = killer7,
                    startingMagazine = 7,
                    startingReserve = 7
                });
            }
            if (semiAutoRifle != null)
            {
                profile.startingWeapons.Add(new WeaponLoadoutEntry
                {
                    weapon = semiAutoRifle,
                    startingMagazine = 10,
                    startingReserve = 10
                });
            }

            profile.knifeWeapon = null;
            profile.startingFragGrenades = 3;
            profile.startingIncendiaryGrenades = 2;
            profile.startingFlashGrenades = 2;
            profile.startingFirstAidSprays = 1;
            profile.startingGreenHerbs = 0;

            // Melé: Golpe (Stun de Cabeza -> Apu Thrust.fbx) & Chikyo Chagi (Stun de Rodilla -> Apu Kick.fbx)
            profile.headStunMelee = new MeleeMoveData
            {
                displayName = "THRUST PUNCH",
                moveType = MeleeMoveType.ThrustPunch,
                animatorTrigger = "ThrustPunch",
                duration = 0.85f,
                impactTime = 0.30f,
                damage = 340f,
                aoeRadius = 3.8f,
                knockbackForce = 18f,
                instantKillNonBoss = false,
                bonusPoints = 250
            };

            profile.kneeStunMelee = new MeleeMoveData
            {
                displayName = "CHIKYO CHAGI",
                moveType = MeleeMoveType.ChikyoChagi,
                animatorTrigger = "ChikyoChagi",
                duration = 0.96f,
                impactTime = 0.38f,
                damage = 520f,
                aoeRadius = 3.6f,
                knockbackForce = 16f,
                instantKillNonBoss = false,
                bonusPoints = 350
            };

            profile.specialAbility = SpecialAbilityType.None;
            profile.specialEffectPrefab = null;

            if (apuPrefab != null) profile.characterModelPrefab = apuPrefab;
            profile.animatorController = controller;
            profile.rightHandBoneName = "Wrist_R";
            profile.weaponGripLocalOffset = Vector3.zero;
            profile.weaponGripLocalEuler = new Vector3(10f, 180f, -90f);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        // =====================================================================
        // 5. Conecta APU.PREFAB (ANIMATOR, AVATAR, COLLIDER, PERFIL Y LAS 3 SKINS)
        // =====================================================================
        private static void WireApuPrefab(
            Avatar apuAvatar,
            AnimatorController controller,
            CharacterProfile profile)
        {
            if (!File.Exists(ApuPrefabPath))
            {
                Debug.LogWarning($"[ApuCharacterSetup] Prefab not found at '{ApuPrefabPath}'.");
                return;
            }

            GameObject americanSkin = AssetDatabase.LoadAssetAtPath<GameObject>(AmericanSkinFbxPath);
            GameObject armySkin = AssetDatabase.LoadAssetAtPath<GameObject>(ArmySkinFbxPath);
            GameObject barbershopSkin = AssetDatabase.LoadAssetAtPath<GameObject>(BarbershopSkinFbxPath);

            var skinObjects = new List<GameObject>();
            var skinNames = new List<string>();
            if (americanSkin != null) { skinObjects.Add(americanSkin); skinNames.Add("Apu (American)"); }
            if (armySkin != null) { skinObjects.Add(armySkin); skinNames.Add("Apu (Army)"); }
            if (barbershopSkin != null) { skinObjects.Add(barbershopSkin); skinNames.Add("Apu (Barbershop)"); }

            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(ApuPrefabPath);
            try
            {
                Animator anim = prefabRoot.GetComponent<Animator>();
                if (anim == null) anim = prefabRoot.AddComponent<Animator>();
                anim.avatar = apuAvatar;
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                CapsuleCollider capsule = prefabRoot.GetComponent<CapsuleCollider>();
                if (capsule == null) capsule = prefabRoot.AddComponent<CapsuleCollider>();
                capsule.radius = 0.34f;
                capsule.height = 1.90f;
                capsule.center = new Vector3(0f, 0.95f, 0f);

                global::Character charComp = prefabRoot.GetComponent<global::Character>();
                if (charComp == null) charComp = prefabRoot.AddComponent<global::Character>();

                SerializedObject so = new SerializedObject(charComp);
                SerializedProperty profProp = so.FindProperty("characterProfile");
                if (profProp != null) profProp.objectReferenceValue = profile;
                so.ApplyModifiedPropertiesWithoutUndo();

                charComp.defaultSkinName = "Apu";
                charComp.startingSkinIndex = 0;
                charComp.skinVariants = skinObjects.ToArray();
                charComp.skinDisplayNames = skinNames.ToArray();

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, ApuPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        private static void WireActiveSceneRosterIfPresent(CharacterProfile apuProfile)
        {
            if (apuProfile == null) return;
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid()) return;

            MercenariesGameManager gm = UnityEngine.Object.FindFirstObjectByType<MercenariesGameManager>();
            if (gm == null) return;

            if (gm.rosterProfiles == null) gm.rosterProfiles = new List<CharacterProfile>();
            if (!gm.rosterProfiles.Contains(apuProfile))
            {
                gm.rosterProfiles.Add(apuProfile);
                EditorUtility.SetDirty(gm);
                EditorSceneManager.MarkSceneDirty(activeScene);
            }
        }

        // =====================================================================
        // Ayudantes
        // =====================================================================
        private static Material CreateOrUpdateUrpMaterial(
            string matPath,
            string texturePath,
            float smoothness,
            float metallic = 0f,
            string normalMapPath = null)
        {
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);

            if (!string.IsNullOrEmpty(normalMapPath))
            {
                var texImp = AssetImporter.GetAtPath(normalMapPath) as TextureImporter;
                if (texImp != null && texImp.textureType != TextureImporterType.NormalMap)
                {
                    texImp.textureType = TextureImporterType.NormalMap;
                    texImp.SaveAndReimport();
                }

                Texture2D normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalMapPath);
                if (normalTex != null && mat.HasProperty("_BumpMap"))
                {
                    mat.SetTexture("_BumpMap", normalTex);
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1f);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            if (AssetDatabase.IsValidFolder(assetFolderPath)) return;
            string parent = Path.GetDirectoryName(assetFolderPath)?.Replace("\\", "/");
            string name = Path.GetFileName(assetFolderPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }
            if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(name))
            {
                AssetDatabase.CreateFolder(parent, name);
            }
        }

        private static Matrix4x4 ComputeAssetHierarchyMatrix(Transform target)
        {
            Matrix4x4 m = Matrix4x4.identity;
            Transform cur = target;
            while (cur != null)
            {
                m = Matrix4x4.TRS(cur.localPosition, cur.localRotation, cur.localScale) * m;
                cur = cur.parent;
            }
            return m;
        }

        private static AnimationClip GetClip(Dictionary<string, AnimationClip> clips, string key)
        {
            return clips.TryGetValue(key, out AnimationClip clip) ? clip : null;
        }

        private static AnimatorState AddState(AnimatorStateMachine sm, string name, AnimationClip clip, Vector3 pos)
        {
            AnimatorState state = sm.AddState(name, pos);
            state.motion = clip;
            state.writeDefaultValues = true;
            return state;
        }

        private static void AddLocomotionTransition(
            AnimatorState from,
            AnimatorState to,
            float duration,
            params (AnimatorConditionMode mode, float threshold, string param)[] conditions)
        {
            AnimatorStateTransition tr = from.AddTransition(to);
            tr.hasExitTime = false;
            tr.duration = duration;
            tr.hasFixedDuration = true;
            tr.interruptionSource = TransitionInterruptionSource.Source;
            for (int i = 0; i < conditions.Length; i++)
            {
                tr.AddCondition(conditions[i].mode, conditions[i].threshold, conditions[i].param);
            }
        }

        private static void AddExitTransition(
            AnimatorState from,
            AnimatorState to,
            float exitTime,
            float duration,
            params (AnimatorConditionMode mode, float threshold, string param)[] conditions)
        {
            AnimatorStateTransition tr = from.AddTransition(to);
            tr.hasExitTime = true;
            tr.exitTime = exitTime;
            tr.duration = duration;
            tr.hasFixedDuration = true;
            for (int i = 0; i < conditions.Length; i++)
            {
                tr.AddCondition(conditions[i].mode, conditions[i].threshold, conditions[i].param);
            }
        }

        private static void AddAnyTransition(
            AnimatorStateMachine sm,
            AnimatorState to,
            float duration,
            bool canTransitionToSelf,
            params (AnimatorConditionMode mode, float threshold, string param)[] conditions)
        {
            AnimatorStateTransition tr = sm.AddAnyStateTransition(to);
            tr.hasExitTime = false;
            tr.duration = duration;
            tr.hasFixedDuration = true;
            tr.canTransitionToSelf = canTransitionToSelf;
            for (int i = 0; i < conditions.Length; i++)
            {
                tr.AddCondition(conditions[i].mode, conditions[i].threshold, conditions[i].param);
            }
        }

        private static T LoadFirstAssetOfType<T>(string path) where T : UnityEngine.Object
        {
            UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] is T typed) return typed;
            }
            return null;
        }

        private static AnimationClip LoadFirstAnimationClip(string path)
        {
            UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] is AnimationClip clip && !clip.name.StartsWith("__preview__")) return clip;
            }
            return null;
        }
    }
}
#endif
