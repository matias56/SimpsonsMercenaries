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
    /* Set completo de Marge Simpson, contraparte de Ada Wong 2005
    Solo la animación de arrojar granada es la faltante*/
    [InitializeOnLoad]
    public static class MargeCharacterSetup
    {
        private const string AutoSetupSessionKey = "SimpsonsMercenaries.MargeAutoSetup_v1";

        private const string MargeFolder = "Assets/Characters/Marge";
        private const string MargeBaseFbxPath = MargeFolder + "/Marge T-Pose.fbx";
        private const string MargePrefabPath = MargeFolder + "/Marge.prefab";
        private const string MargeProfilePath = MargeFolder + "/Character_Marge.asset";
        private const string MargeControllerPath = MargeFolder + "/Marge.controller";

        private const string ClassySkinFbxPath = MargeFolder + "/Skins/Marge (Classy)/m_pink.fbx";
        private const string PoliceSkinFbxPath = MargeFolder + "/Skins/Marge (Police)/m_police.fbx";
        private const string PrisonerFolder = MargeFolder + "/Skins/Marge (Prisoner)";
        private const string PrisonerObjPath = PrisonerFolder + "/m_prison_h_merged.obj";
        private const string PrisonerMaterialsFolder = PrisonerFolder + "/Materials";
        private const string PrisonerMeshPath = PrisonerFolder + "/MargeSkin_Prisoner.asset";
        private const string PrisonerPrefabPath = PrisonerFolder + "/Marge_Prisoner.prefab";

        private const string PunisherFbxPath = MargeFolder + "/Punisher/Glock17.fbx";
        private const string PunisherPrefabPath = MargeFolder + "/Punisher/Punisher.prefab";
        private const string PunisherAssetPath = MargeFolder + "/Punisher/Weapon_Punisher.asset";

        private const string TmpFbxPath = MargeFolder + "/TMP/MiniUZI.fbx";
        private const string TmpPrefabPath = MargeFolder + "/TMP/TMP.prefab";
        private const string TmpAssetPath = MargeFolder + "/TMP/Weapon_TMP.asset";

        private const string SniperFbxPath = MargeFolder + "/Sniper/MS_Sniper.fbx";
        private const string SniperPrefabPath = MargeFolder + "/Sniper/SemiAutoRifle.prefab";
        private const string SniperAssetPath = MargeFolder + "/Sniper/Weapon_SemiAutoRifle.asset";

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

        private static readonly ClipSpec[] AllMargeClips =
        {
            new ClipSpec("Marge Gun Idle.fbx",           "Pistol Idle",         true),
            new ClipSpec("Marge Gun Walk.fbx",           "Pistol Walk",         true),
            new ClipSpec("Marge Gun Run.fbx",            "Pistol Run",          true),
            new ClipSpec("Marge Gun Aim.fbx",            "Pistol Aim",          true),
            new ClipSpec("Marge Gun Shoot.fbx",          "Shooting Pistol",     false),
            new ClipSpec("Marge Gun Reaction.fbx",       "Hit Reaction Pistol", false),
            new ClipSpec("Marge Rifle Idle.fbx",         "Rifle Idle",          true),
            new ClipSpec("Marge Rifle Walk.fbx",         "Rifle Walk",          true),
            new ClipSpec("Marge Rifle Run.fbx",          "Rifle Run",           true),
            new ClipSpec("Marge Rifle Aiming.fbx",       "Rifle Aim",           true),
            new ClipSpec("Marge Rifle Shoot.fbx",        "Shooting Rifle",      false),
            new ClipSpec("Marge Rifle Hit Reaction.fbx", "Hit Reaction Rifle",  false),
            new ClipSpec("Marge Fan Kick.fbx",           "Fan Kick",            false),
            new ClipSpec("Marge Kick.fbx",               "Kick",                false),
            new ClipSpec("Marge Stunned.fbx",            "Stunned",             false),
            new ClipSpec("Marge Getting Up.fbx",         "Getting Up",          false),
            new ClipSpec("Marge Dying.fbx",              "Dying",               false),
            new ClipSpec("Marge Victory.fbx",            "Victory",             false, lockRoot: true),
        };

        static MargeCharacterSetup()
        {
            EditorApplication.update -= TryAutoSetupMargeIfNeeded;
            EditorApplication.update += TryAutoSetupMargeIfNeeded;
        }

        private static void TryAutoSetupMargeIfNeeded()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= TryAutoSetupMargeIfNeeded;

            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying) return;
            if (SessionState.GetBool(AutoSetupSessionKey, false)) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(MargeBaseFbxPath) == null) return;

            bool needsSetup = false;

            AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(MargeControllerPath);
            if (ctrl == null || ctrl.layers == null || ctrl.layers.Length == 0 ||
                ctrl.layers[0].stateMachine == null || ctrl.layers[0].stateMachine.states.Length < 15)
            {
                needsSetup = true;
            }

            CharacterProfile profile = AssetDatabase.LoadAssetAtPath<CharacterProfile>(MargeProfilePath);
            if (profile == null || profile.characterId != CharacterId.Marge ||
                profile.startingWeapons == null || profile.startingWeapons.Count < 3 ||
                profile.characterModelPrefab == null || profile.animatorController == null)
            {
                needsSetup = true;
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrisonerPrefabPath) == null ||
                AssetDatabase.LoadAssetAtPath<WeaponData>(PunisherAssetPath) == null ||
                AssetDatabase.LoadAssetAtPath<WeaponData>(TmpAssetPath) == null ||
                AssetDatabase.LoadAssetAtPath<WeaponData>(SniperAssetPath) == null)
            {
                needsSetup = true;
            }

            SessionState.SetBool(AutoSetupSessionKey, true);
            if (!needsSetup) return;

            Debug.Log("[MargeCharacterSetup] Detected unconfigured Marge controller, skins, weapons, or profile. Running automatic Marge (Ada Wong) setup...");
            SetupMargeCompleteInternal(showProgressBar: false, forceRebuildWeaponPrefabs: false);
        }

        [MenuItem("Simpsons Mercenaries/Setup Marge Prefab, Skins, Weapons & Animations", priority = 12)]
        public static void SetupMargeComplete()
        {
            SetupMargeCompleteInternal(showProgressBar: true, forceRebuildWeaponPrefabs: true);
        }

        private static void SetupMargeCompleteInternal(bool showProgressBar, bool forceRebuildWeaponPrefabs)
        {
            try
            {
                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Marge (Ada Wong) Setup", "Configuring Marge T-Pose.fbx Avatar...", 0.08f);

                Avatar margeAvatar = ConfigureBaseMargeAvatar();
                if (margeAvatar == null)
                {
                    Debug.LogError($"[MargeCharacterSetup] Failed to generate/load Avatar from '{MargeBaseFbxPath}'.");
                    return;
                }

                var clips = new Dictionary<string, AnimationClip>();
                for (int i = 0; i < AllMargeClips.Length; i++)
                {
                    ClipSpec spec = AllMargeClips[i];
                    if (showProgressBar)
                        EditorUtility.DisplayProgressBar("Marge (Ada Wong) Setup", $"Configuring {spec.fileName}...", 0.12f + 0.34f * ((float)i / AllMargeClips.Length));

                    string fbxPath = $"{MargeFolder}/{spec.fileName}";
                    AnimationClip clip = ConfigureClip(fbxPath, spec.clipName, spec.loop, margeAvatar, spec.lockRoot);
                    if (clip != null)
                    {
                        clips[spec.clipName] = clip;
                    }
                    else
                    {
                        Debug.LogWarning($"[MargeCharacterSetup] Missing AnimationClip in '{fbxPath}'.");
                    }
                }

                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Marge (Ada Wong) Setup", "Building Marge.controller (18 states)...", 0.50f);
                AnimatorController controller = BuildMargeController(clips);

                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Marge (Ada Wong) Setup", "Configuring Classy, Police & baking rigged Prisoner skin...", 0.60f);
                EnsureRiggedSkinImporter(ClassySkinFbxPath);
                EnsureRiggedSkinImporter(PoliceSkinFbxPath);
                GameObject prisonerSkinPrefab = BakePrisonerSkinPrefab(margeAvatar, controller);

                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Marge (Ada Wong) Setup", "Creating Punisher, TMP & Semi-Auto Rifle assets...", 0.74f);
                WeaponData punisherData = SetupPunisherWeapon(forceRebuildWeaponPrefabs);
                WeaponData tmpData = SetupTmpWeapon(forceRebuildWeaponPrefabs);
                WeaponData sniperData = SetupSemiAutoRifleWeapon(forceRebuildWeaponPrefabs);

                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Marge (Ada Wong) Setup", "Configuring Character_Marge.asset (Ada Wong stats)...", 0.84f);
                GameObject margePrefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(MargePrefabPath);
                CharacterProfile margeProfile = ConfigureMargeProfile(
                    margePrefabAsset,
                    controller,
                    punisherData,
                    tmpData,
                    sniperData);

                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Marge (Ada Wong) Setup", "Wiring Marge.prefab with animations and all skins...", 0.92f);
                WireMargePrefab(margeAvatar, controller, margeProfile, prisonerSkinPrefab);

                margePrefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(MargePrefabPath);
                if (margeProfile != null && margePrefabAsset != null && margeProfile.characterModelPrefab != margePrefabAsset)
                {
                    margeProfile.characterModelPrefab = margePrefabAsset;
                    EditorUtility.SetDirty(margeProfile);
                }

                WireActiveSceneRosterIfPresent(margeProfile);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                if (showProgressBar && margePrefabAsset != null)
                {
                    Selection.activeObject = margePrefabAsset;
                    EditorGUIUtility.PingObject(margePrefabAsset);
                }

                Debug.Log(
                    $"[MargeCharacterSetup] Complete! Configured {clips.Count}/{AllMargeClips.Length} Marge animations, " +
                    $"built '{MargeControllerPath}', wired 3 skins (Classy, Police, rigged Prisoner), " +
                    $"created Ada Wong weapons (Punisher, TMP, Semi-Auto Rifle), and updated '{MargeProfilePath}' & '{MargePrefabPath}'.");
            }
            finally
            {
                if (showProgressBar)
                {
                    EditorUtility.ClearProgressBar();
                }
            }
        }

        private static Avatar ConfigureBaseMargeAvatar()
        {
            var baseImporter = AssetImporter.GetAtPath(MargeBaseFbxPath) as ModelImporter;
            if (baseImporter == null)
            {
                Debug.LogError($"[MargeCharacterSetup] ModelImporter not found at '{MargeBaseFbxPath}'.");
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

            return LoadFirstAssetOfType<Avatar>(MargeBaseFbxPath);
        }

        private static AnimationClip ConfigureClip(string fbxPath, string clipName, bool shouldLoop, Avatar sourceAvatar, bool lockRoot)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[MargeCharacterSetup] ModelImporter not found at '{fbxPath}'.");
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


        private static AnimatorController BuildMargeController(Dictionary<string, AnimationClip> clips)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(MargeControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(MargeControllerPath);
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

            controller.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsRunning", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsAiming", AnimatorControllerParameterType.Bool);
            controller.AddParameter("WeaponStyle", AnimatorControllerParameterType.Int);
            controller.AddParameter("Stunned", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Fire", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("FanKick", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Kick", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("GetUp", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Victory", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            sm.anyStatePosition = new Vector3(30, -120, 0);
            sm.entryPosition = new Vector3(30, 0, 0);
            sm.exitPosition = new Vector3(1080, 350, 0);

            AnimatorState pistolIdle = AddState(sm, "Pistol Idle", GetClip(clips, "Pistol Idle"), new Vector3(300, 0, 0));
            AnimatorState pistolWalk = AddState(sm, "Pistol Walk", GetClip(clips, "Pistol Walk"), new Vector3(560, -60, 0));
            AnimatorState pistolRun = AddState(sm, "Pistol Run", GetClip(clips, "Pistol Run"), new Vector3(820, -60, 0));
            AnimatorState pistolAim = AddState(sm, "Pistol Aim", GetClip(clips, "Pistol Aim"), new Vector3(560, 40, 0));

            AnimatorState rifleIdle = AddState(sm, "Rifle Idle", GetClip(clips, "Rifle Idle"), new Vector3(300, 200, 0));
            AnimatorState rifleWalk = AddState(sm, "Rifle Walk", GetClip(clips, "Rifle Walk"), new Vector3(560, 140, 0));
            AnimatorState rifleRun = AddState(sm, "Rifle Run", GetClip(clips, "Rifle Run"), new Vector3(820, 140, 0));
            AnimatorState rifleAim = AddState(sm, "Rifle Aim", GetClip(clips, "Rifle Aim"), new Vector3(560, 240, 0));

            AnimatorState shootPistol = AddState(sm, "Shooting Pistol", GetClip(clips, "Shooting Pistol"), new Vector3(300, -210, 0));
            AnimatorState shootRifle = AddState(sm, "Shooting Rifle", GetClip(clips, "Shooting Rifle"), new Vector3(560, -210, 0));
            AnimatorState fanKick = AddState(sm, "Fan Kick", GetClip(clips, "Fan Kick") ?? GetClip(clips, "Kick"), new Vector3(820, -210, 0));
            AnimatorState kick = AddState(sm, "Kick", GetClip(clips, "Kick") ?? GetClip(clips, "Fan Kick"), new Vector3(1080, -210, 0));

            AnimatorState hitPistol = AddState(sm, "Hit Reaction Pistol", GetClip(clips, "Hit Reaction Pistol"), new Vector3(30, 260, 0));
            AnimatorState hitRifle = AddState(sm, "Hit Reaction Rifle", GetClip(clips, "Hit Reaction Rifle"), new Vector3(30, 340, 0));
            AnimatorState stunned = AddState(sm, "Stunned", GetClip(clips, "Stunned"), new Vector3(30, 420, 0));
            stunned.speed = 1.15f;
            AnimatorState dying = AddState(sm, "Dying", GetClip(clips, "Dying"), new Vector3(30, 500, 0));
            AnimatorState victory = AddState(sm, "Victory", GetClip(clips, "Victory"), new Vector3(30, 580, 0));
            AnimatorState gettingUp = AddState(sm, "Getting Up", GetClip(clips, "Getting Up"), new Vector3(300, 500, 0));
            gettingUp.speed = 1.25f;

            sm.defaultState = pistolIdle;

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

            AddAnyTransition(sm, dying, 0.08f, false, (AnimatorConditionMode.If, 0f, "Die"));
            AddAnyTransition(sm, victory, 0.10f, false, (AnimatorConditionMode.If, 0f, "Victory"));
            AddAnyTransition(sm, gettingUp, 0.08f, false, (AnimatorConditionMode.If, 0f, "GetUp"));
            AddAnyTransition(sm, stunned, 0.08f, false, (AnimatorConditionMode.If, 0f, "Stunned"));
            AddAnyTransition(sm, hitPistol, 0.05f, false, (AnimatorConditionMode.If, 0f, "Hit"), (AnimatorConditionMode.NotEqual, 1f, "WeaponStyle"));
            AddAnyTransition(sm, hitRifle, 0.05f, false, (AnimatorConditionMode.If, 0f, "Hit"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddAnyTransition(sm, fanKick, 0.06f, false, (AnimatorConditionMode.If, 0f, "FanKick"));
            AddAnyTransition(sm, kick, 0.06f, false, (AnimatorConditionMode.If, 0f, "Kick"));
            AddAnyTransition(sm, shootPistol, 0.04f, true, (AnimatorConditionMode.If, 0f, "Fire"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddAnyTransition(sm, shootRifle, 0.04f, true, (AnimatorConditionMode.If, 0f, "Fire"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));

            AddExitTransition(shootPistol, pistolAim, 0.72f, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"));
            AddExitTransition(shootPistol, pistolIdle, 0.85f, 0.10f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"));

            AddExitTransition(shootRifle, rifleAim, 0.72f, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"));
            AddExitTransition(shootRifle, rifleIdle, 0.85f, 0.10f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"));

            AddExitTransition(fanKick, rifleIdle, 0.88f, 0.12f, (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddExitTransition(fanKick, pistolIdle, 0.88f, 0.12f);

            AddExitTransition(kick, rifleIdle, 0.88f, 0.12f, (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddExitTransition(kick, pistolIdle, 0.88f, 0.12f);

            AddDirectTransition(hitPistol, stunned, 0.08f, (AnimatorConditionMode.If, 0f, "Stunned"));
            AddExitTransition(hitPistol, pistolIdle, 0.85f, 0.10f);

            AddDirectTransition(hitRifle, stunned, 0.08f, (AnimatorConditionMode.If, 0f, "Stunned"));
            AddExitTransition(hitRifle, rifleIdle, 0.85f, 0.10f);

            AddDirectTransition(stunned, gettingUp, 0.14f, (AnimatorConditionMode.If, 0f, "GetUp"));
            AddDirectTransition(stunned, rifleIdle, 0.12f, (AnimatorConditionMode.IfNot, 0f, "Stunned"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddDirectTransition(stunned, pistolIdle, 0.12f, (AnimatorConditionMode.IfNot, 0f, "Stunned"));

            AddDirectTransition(dying, gettingUp, 0.10f, (AnimatorConditionMode.If, 0f, "GetUp"));

            AddExitTransition(gettingUp, rifleIdle, 0.90f, 0.12f, (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddExitTransition(gettingUp, pistolIdle, 0.90f, 0.12f);

            EditorUtility.SetDirty(controller);
            return controller;
        }


        private static GameObject BakePrisonerSkinPrefab(Avatar margeAvatar, AnimatorController controller)
        {
            GameObject baseFbx = AssetDatabase.LoadAssetAtPath<GameObject>(MargeBaseFbxPath);
            GameObject objAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PrisonerObjPath);
            if (baseFbx == null || objAsset == null)
            {
                Debug.LogWarning($"[MargeCharacterSetup] Cannot bake Prisoner skin: missing '{MargeBaseFbxPath}' or '{PrisonerObjPath}'.");
                return null;
            }

            var objImporter = AssetImporter.GetAtPath(PrisonerObjPath) as ModelImporter;
            if (objImporter != null && !objImporter.isReadable)
            {
                objImporter.isReadable = true;
                objImporter.SaveAndReimport();
                objAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PrisonerObjPath);
            }

            SkinnedMeshRenderer refSmr = baseFbx.GetComponentInChildren<SkinnedMeshRenderer>(true);
            MeshFilter srcFilter = objAsset != null ? objAsset.GetComponentInChildren<MeshFilter>(true) : null;
            MeshRenderer srcRenderer = srcFilter != null ? srcFilter.GetComponent<MeshRenderer>() : null;

            if (refSmr == null || refSmr.sharedMesh == null || srcFilter == null || srcFilter.sharedMesh == null)
            {
                Debug.LogWarning("[MargeCharacterSetup] Missing reference SkinnedMeshRenderer or Prisoner OBJ MeshFilter.");
                return null;
            }

            Mesh refMesh = refSmr.sharedMesh;
            Vector3[] refVerts = refMesh.vertices;
            BoneWeight[] refWeights = refMesh.boneWeights;
            Matrix4x4[] refBindposes = refMesh.bindposes;

            if (refVerts == null || refVerts.Length == 0 || refWeights == null || refWeights.Length != refVerts.Length || refBindposes == null || refBindposes.Length == 0)
            {
                Debug.LogWarning("[MargeCharacterSetup] Marge T-Pose.fbx mesh lacks valid boneWeights or bindposes.");
                return null;
            }

            Matrix4x4 refMeshToRoot = (refSmr.bones != null && refSmr.bones.Length > 0 && refSmr.bones[0] != null)
                ? ComputeAssetHierarchyMatrix(refSmr.bones[0]) * refBindposes[0]
                : ComputeAssetHierarchyMatrix(refSmr.transform);
            if (Mathf.Abs(refMeshToRoot.determinant) < 1e-8f)
            {
                refMeshToRoot = ComputeAssetHierarchyMatrix(refSmr.transform);
            }
            Matrix4x4 rootToRefMesh = refMeshToRoot.inverse;

            Matrix4x4[] uprightBindposes = new Matrix4x4[refBindposes.Length];
            for (int b = 0; b < refBindposes.Length; b++)
            {
                uprightBindposes[b] = refBindposes[b] * rootToRefMesh;
            }

            Vector3[] refRootVerts = new Vector3[refVerts.Length];
            for (int i = 0; i < refVerts.Length; i++)
            {
                refRootVerts[i] = refMeshToRoot.MultiplyPoint3x4(refVerts[i]);
            }
            Bounds refRootBounds = ComputeBounds(refRootVerts);

            Mesh srcMesh = srcFilter.sharedMesh;
            Matrix4x4 srcToRoot = ComputeAssetHierarchyMatrix(srcFilter.transform);

            Vector3[] testSrcVerts = TransformPoints(srcMesh.vertices, srcToRoot);
            Bounds testSrcBounds = ComputeBounds(testSrcVerts);
            if (TryGetEyeballSubmeshOffsetZ(refMesh, refSmr.sharedMaterials, refRootVerts, refRootBounds.center.z, out float refEyeRelZ) &&
                TryGetEyeballSubmeshOffsetZ(srcMesh, srcRenderer != null ? srcRenderer.sharedMaterials : null, testSrcVerts, testSrcBounds.center.z, out float srcEyeRelZ))
            {
                if (refEyeRelZ * srcEyeRelZ < -0.0001f)
                {
                    srcToRoot = Matrix4x4.Rotate(Quaternion.Euler(0f, 180f, 0f)) * srcToRoot;
                }
            }

            Mesh bakedMesh = CreateTransferredSkinnedMesh(
                srcMesh,
                srcToRoot,
                refRootVerts,
                refWeights,
                uprightBindposes,
                refRootBounds,
                PrisonerMeshPath,
                "MargeSkin_Prisoner");

            EnsureFolder(PrisonerMaterialsFolder);
            Material matSwatches = CreateOrUpdateUrpMaterial($"{PrisonerMaterialsFolder}/Mat_MargePrisoner_Swatches.mat", $"{PrisonerFolder}/char_swatches.bmp.png", 0.14f);
            Material matEyeball = CreateOrUpdateUrpMaterial($"{PrisonerMaterialsFolder}/Mat_MargePrisoner_Eyeball.mat", $"{PrisonerFolder}/eyeball.bmp.0.png", 0.45f);
            Material matName = CreateOrUpdateUrpMaterial($"{PrisonerMaterialsFolder}/Mat_MargePrisoner_Name.mat", $"{PrisonerFolder}/name.bmp.png", 0.14f);
            Material matNumber = CreateOrUpdateUrpMaterial($"{PrisonerMaterialsFolder}/Mat_MargePrisoner_Number.mat", $"{PrisonerFolder}/prisonN.bmp.png", 0.14f);

            Material[] mappedMats = MapPrisonerMaterials(srcRenderer, bakedMesh.subMeshCount, matSwatches, matEyeball, matName, matNumber);

            GameObject tempInstance = PrefabUtility.InstantiatePrefab(baseFbx) as GameObject;
            if (tempInstance == null)
            {
                Debug.LogWarning("[MargeCharacterSetup] Could not instantiate Marge T-Pose.fbx to create Marge_Prisoner.prefab.");
                return null;
            }

            try
            {
                tempInstance.name = "Marge_Prisoner";

                SkinnedMeshRenderer smr = tempInstance.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (smr != null)
                {
                    smr.sharedMesh = bakedMesh;
                    smr.sharedMaterials = mappedMats;
                    smr.localBounds = new Bounds(new Vector3(0f, 1.05f, 0f), new Vector3(1.6f, 2.3f, 1.6f));
                }

                Animator anim = tempInstance.GetComponent<Animator>();
                if (anim == null) anim = tempInstance.AddComponent<Animator>();
                anim.avatar = margeAvatar;
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(tempInstance, PrisonerPrefabPath);
                return saved;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempInstance);
            }
        }

        private static bool TryGetEyeballSubmeshOffsetZ(Mesh mesh, Material[] mats, Vector3[] rootVerts, float boundsCenterZ, out float relativeZ)
        {
            relativeZ = 0f;
            if (mesh == null || mats == null || rootVerts == null) return false;

            int eyeSubmesh = -1;
            for (int s = 0; s < Mathf.Min(mesh.subMeshCount, mats.Length); s++)
            {
                if (mats[s] != null && mats[s].name.IndexOf("eyeball", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    eyeSubmesh = s;
                    break;
                }
            }
            if (eyeSubmesh < 0) return false;

            int[] tris = mesh.GetTriangles(eyeSubmesh);
            if (tris == null || tris.Length == 0) return false;

            double sumZ = 0.0;
            for (int i = 0; i < tris.Length; i++)
            {
                sumZ += rootVerts[tris[i]].z;
            }
            relativeZ = (float)(sumZ / tris.Length) - boundsCenterZ;
            return true;
        }

        private static Material[] MapPrisonerMaterials(
            Renderer srcRenderer,
            int subMeshCount,
            Material matSwatches,
            Material matEyeball,
            Material matName,
            Material matNumber)
        {
            int count = Mathf.Max(1, subMeshCount);
            Material[] result = new Material[count];
            Material[] srcMats = srcRenderer != null ? srcRenderer.sharedMaterials : null;

            for (int i = 0; i < count; i++)
            {
                string matNameStr = (srcMats != null && i < srcMats.Length && srcMats[i] != null)
                    ? srcMats[i].name
                    : string.Empty;

                if (matNameStr.IndexOf("eyeball", StringComparison.OrdinalIgnoreCase) >= 0)
                    result[i] = matEyeball;
                else if (matNameStr.IndexOf("name", StringComparison.OrdinalIgnoreCase) >= 0)
                    result[i] = matName;
                else if (matNameStr.IndexOf("prison", StringComparison.OrdinalIgnoreCase) >= 0)
                    result[i] = matNumber;
                else
                    result[i] = matSwatches;
            }

            return result;
        }

        private static Material CreateOrUpdateUrpMaterial(string matPath, string texturePath, float smoothness)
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
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Mesh CreateTransferredSkinnedMesh(
            Mesh srcMesh,
            Matrix4x4 srcToRoot,
            Vector3[] refRootVerts,
            BoneWeight[] refWeights,
            Matrix4x4[] uprightBindposes,
            Bounds refRootBounds,
            string saveAssetPath,
            string meshName)
        {
            Vector3[] srcVerts = srcMesh.vertices;
            Vector3[] srcRootVerts = TransformPoints(srcVerts, srcToRoot);
            Bounds srcRootBounds = ComputeBounds(srcRootVerts);

            float alignOffsetX = refRootBounds.center.x - srcRootBounds.center.x;
            float alignOffsetY = refRootBounds.min.y - srcRootBounds.min.y;
            float alignOffsetZ = refRootBounds.center.z - srcRootBounds.center.z;
            float scaleRatioX = srcRootBounds.extents.x > 0.01f ? (refRootBounds.extents.x / srcRootBounds.extents.x) : 1f;
            float scaleRatioY = srcRootBounds.size.y > 0.01f ? (refRootBounds.size.y / srcRootBounds.size.y) : 1f;

            Vector3[] bakedVerts = new Vector3[srcVerts.Length];
            BoneWeight[] transferredWeights = new BoneWeight[srcVerts.Length];

            const int kNearest = 6;
            int[] bestIdx = new int[kNearest];
            float[] bestDistSq = new float[kNearest];
            var boneAccum = new Dictionary<int, float>(12);

            for (int v = 0; v < srcRootVerts.Length; v++)
            {
                Vector3 raw = srcRootVerts[v];
                Vector3 aligned = new Vector3(raw.x + alignOffsetX, raw.y + alignOffsetY, raw.z + alignOffsetZ);
                bakedVerts[v] = aligned;

                Vector3 query = new Vector3(
                    refRootBounds.center.x + (aligned.x - refRootBounds.center.x) * scaleRatioX,
                    refRootBounds.min.y + (aligned.y - refRootBounds.min.y) * scaleRatioY,
                    aligned.z);

                for (int k = 0; k < kNearest; k++)
                {
                    bestIdx[k] = -1;
                    bestDistSq[k] = float.MaxValue;
                }

                for (int r = 0; r < refRootVerts.Length; r++)
                {
                    Vector3 d = refRootVerts[r] - query;
                    float distSq = d.x * d.x + d.y * d.y + d.z * d.z;
                    if (distSq < bestDistSq[kNearest - 1])
                    {
                        int insert = kNearest - 1;
                        while (insert > 0 && distSq < bestDistSq[insert - 1])
                        {
                            bestDistSq[insert] = bestDistSq[insert - 1];
                            bestIdx[insert] = bestIdx[insert - 1];
                            insert--;
                        }
                        bestDistSq[insert] = distSq;
                        bestIdx[insert] = r;
                    }
                }

                if (bestIdx[0] >= 0 && bestDistSq[0] <= 0.000004f)
                {
                    transferredWeights[v] = refWeights[bestIdx[0]];
                    continue;
                }

                boneAccum.Clear();
                for (int k = 0; k < kNearest; k++)
                {
                    int idx = bestIdx[k];
                    if (idx < 0) continue;
                    float invW = 1f / (bestDistSq[k] + 0.0001f);
                    AccumulateBoneWeight(boneAccum, refWeights[idx], invW);
                }
                transferredWeights[v] = BuildNormalizedBoneWeight(boneAccum);
            }

            Vector3[] srcNormals = srcMesh.normals;
            Vector3[] bakedNormals = null;
            if (srcNormals != null && srcNormals.Length == srcVerts.Length)
            {
                bakedNormals = new Vector3[srcNormals.Length];
                Matrix4x4 normalMat = srcToRoot.inverse.transpose;
                for (int i = 0; i < srcNormals.Length; i++)
                {
                    bakedNormals[i] = normalMat.MultiplyVector(srcNormals[i]).normalized;
                }
            }

            Mesh newMesh = new Mesh
            {
                name = meshName,
                indexFormat = srcMesh.indexFormat,
                vertices = bakedVerts
            };

            if (bakedNormals != null) newMesh.normals = bakedNormals;
            if (srcMesh.uv != null && srcMesh.uv.Length == srcVerts.Length) newMesh.uv = srcMesh.uv;
            if (srcMesh.uv2 != null && srcMesh.uv2.Length == srcVerts.Length) newMesh.uv2 = srcMesh.uv2;
            if (srcMesh.colors != null && srcMesh.colors.Length == srcVerts.Length) newMesh.colors = srcMesh.colors;

            newMesh.subMeshCount = srcMesh.subMeshCount;
            bool flippedWinding = srcToRoot.determinant < 0f;
            for (int s = 0; s < srcMesh.subMeshCount; s++)
            {
                int[] tris = srcMesh.GetTriangles(s);
                if (flippedWinding)
                {
                    for (int t = 0; t + 2 < tris.Length; t += 3)
                    {
                        int tmp = tris[t + 1];
                        tris[t + 1] = tris[t + 2];
                        tris[t + 2] = tmp;
                    }
                }
                newMesh.SetTriangles(tris, s);
            }

            newMesh.boneWeights = transferredWeights;
            newMesh.bindposes = uprightBindposes;
            if (bakedNormals == null) newMesh.RecalculateNormals();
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

        private static void AccumulateBoneWeight(Dictionary<int, float> accum, BoneWeight bw, float scale)
        {
            AddBone(accum, bw.boneIndex0, bw.weight0 * scale);
            AddBone(accum, bw.boneIndex1, bw.weight1 * scale);
            AddBone(accum, bw.boneIndex2, bw.weight2 * scale);
            AddBone(accum, bw.boneIndex3, bw.weight3 * scale);
        }

        private static void AddBone(Dictionary<int, float> accum, int boneIdx, float weight)
        {
            if (weight <= 0.00001f) return;
            accum[boneIdx] = accum.TryGetValue(boneIdx, out float prev) ? prev + weight : weight;
        }

        private static BoneWeight BuildNormalizedBoneWeight(Dictionary<int, float> accum)
        {
            var list = new List<KeyValuePair<int, float>>(accum);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));

            int count = Mathf.Min(4, list.Count);
            float sum = 0f;
            for (int i = 0; i < count; i++) sum += list[i].Value;

            BoneWeight bw = default;
            if (sum <= 0.00001f)
            {
                bw.boneIndex0 = 0;
                bw.weight0 = 1f;
                return bw;
            }

            if (count > 0) { bw.boneIndex0 = list[0].Key; bw.weight0 = list[0].Value / sum; }
            if (count > 1) { bw.boneIndex1 = list[1].Key; bw.weight1 = list[1].Value / sum; }
            if (count > 2) { bw.boneIndex2 = list[2].Key; bw.weight2 = list[2].Value / sum; }
            if (count > 3) { bw.boneIndex3 = list[3].Key; bw.weight3 = list[3].Value / sum; }
            return bw;
        }


        private static WeaponData SetupPunisherWeapon(bool forceRebuildPrefab)
        {
            GameObject prefab = EnsureCalibratedWeaponPrefab(
                PunisherFbxPath,
                PunisherPrefabPath,
                "Punisher",
                childLocalPos: new Vector3(0f, 0.01f, 0.0726f),
                childLocalEuler: new Vector3(0f, 90f, 0f),
                childUniformScale: 0.05014f,
                muzzleChildLocalPos: new Vector3(-2.482f, 1.32f, 0f),
                forceRebuild: forceRebuildPrefab);

            return CreateOrUpdateWeaponAsset(PunisherAssetPath, w =>
            {
                w.weaponId = "punisher";
                w.displayName = "Punisher";
                w.category = WeaponCategory.Handgun;
                w.grenadeType = GrenadeType.None;
                w.ammoLootType = LootType.HandgunAmmo;
                w.animatorWeaponStyle = 0;
                w.placeholderShape = WeaponVisualShape.Pistol;
                w.placeholderColor = new Color(0.20f, 0.22f, 0.28f);
                w.laserColor = new Color(1f, 0.08f, 0.08f, 0.9f);
                w.muzzleFlashColor = new Color(1f, 0.82f, 0.38f);
                if (prefab != null) w.customModelPrefab = prefab;
                w.modelLocalOffset = Vector3.zero;
                w.modelLocalEuler = new Vector3(90f, 0f, 0f);
                w.modelLocalScale = Vector3.one;

                w.damage = 72f;
                w.headshotMultiplier = 2.1f;
                w.legMultiplier = 0.85f;
                w.headStunChance = 0.80f;
                w.legStunChance = 0.80f;
                w.knockbackForce = 3.2f;
                w.knockdownOnHit = false;
                w.floorStunDuration = 0f;
                w.range = 65f;
                w.pelletsPerShot = 1;
                w.spreadAngle = 0.45f;
                w.maxPenetrations = 2;

                w.automatic = false;
                w.fireInterval = 0.24f;
                w.magazineCapacity = 20;
                w.reloadDuration = 0.88f;
                w.pickupAmmoAmount = 15;
                w.cameraRecoilKick = 1.05f;
                w.aimSwayMultiplier = 0.88f;
            });
        }

        private static WeaponData SetupTmpWeapon(bool forceRebuildPrefab)
        {
            GameObject prefab = EnsureCalibratedWeaponPrefab(
                TmpFbxPath,
                TmpPrefabPath,
                "TMP",
                childLocalPos: new Vector3(0f, 0.0174f, 0.0721f),
                childLocalEuler: new Vector3(0f, 90f, 0f),
                childUniformScale: 0.049645f,
                muzzleChildLocalPos: new Vector3(-3.135f, 0.89f, 0f),
                forceRebuild: forceRebuildPrefab);

            return CreateOrUpdateWeaponAsset(TmpAssetPath, w =>
            {
                w.weaponId = "tmp";
                w.displayName = "TMP";
                w.category = WeaponCategory.SMG;
                w.grenadeType = GrenadeType.None;
                w.ammoLootType = LootType.SMGAmmo;
                w.animatorWeaponStyle = 1;
                w.placeholderShape = WeaponVisualShape.SMG;
                w.placeholderColor = new Color(0.18f, 0.20f, 0.22f);
                w.laserColor = new Color(1f, 0.08f, 0.08f, 0.9f);
                w.muzzleFlashColor = new Color(1f, 0.80f, 0.35f);
                if (prefab != null) w.customModelPrefab = prefab;
                w.modelLocalOffset = Vector3.zero;
                w.modelLocalEuler = new Vector3(90f, 0f, 0f);
                w.modelLocalScale = Vector3.one;

                w.damage = 48f;
                w.headshotMultiplier = 1.85f;
                w.legMultiplier = 0.85f;
                w.headStunChance = 0.48f;
                w.legStunChance = 0.52f;
                w.knockbackForce = 2.2f;
                w.knockdownOnHit = false;
                w.floorStunDuration = 0f;
                w.range = 52f;
                w.pelletsPerShot = 1;
                w.spreadAngle = 1.5f;
                w.maxPenetrations = 1;

                w.automatic = true;
                w.fireInterval = 0.085f;
                w.magazineCapacity = 50;
                w.reloadDuration = 1.35f;
                w.pickupAmmoAmount = 50;
                w.cameraRecoilKick = 0.55f;
                w.aimSwayMultiplier = 1.05f;
            });
        }

        private static WeaponData SetupSemiAutoRifleWeapon(bool forceRebuildPrefab)
        {
            GameObject prefab = EnsureCalibratedWeaponPrefab(
                SniperFbxPath,
                SniperPrefabPath,
                "SemiAutoRifle",
                childLocalPos: new Vector3(-0.02f, -0.069f, 0.48f),
                childLocalEuler: Vector3.zero,
                childUniformScale: 1f,
                muzzleChildLocalPos: new Vector3(0.02f, 0.179f, 0.421f),
                forceRebuild: forceRebuildPrefab);

            return CreateOrUpdateWeaponAsset(SniperAssetPath, w =>
            {
                w.weaponId = "semi_auto_rifle";
                w.displayName = "Semi-Auto Rifle";
                w.category = WeaponCategory.Rifle;
                w.grenadeType = GrenadeType.None;
                w.ammoLootType = LootType.RifleAmmo;
                w.animatorWeaponStyle = 1;
                w.placeholderShape = WeaponVisualShape.Rifle;
                w.placeholderColor = new Color(0.24f, 0.20f, 0.16f);
                w.laserColor = new Color(1f, 0.08f, 0.08f, 0.9f);
                w.muzzleFlashColor = new Color(1f, 0.88f, 0.42f);
                if (prefab != null) w.customModelPrefab = prefab;
                w.modelLocalOffset = Vector3.zero;
                w.modelLocalEuler = new Vector3(90f, 0f, 0f);
                w.modelLocalScale = Vector3.one;

                w.damage = 360f;
                w.headshotMultiplier = 2.8f;
                w.legMultiplier = 0.9f;
                w.headStunChance = 0.95f;
                w.legStunChance = 0.90f;
                w.knockbackForce = 7.0f;
                w.knockdownOnHit = false;
                w.floorStunDuration = 0f;
                w.range = 110f;
                w.pelletsPerShot = 1;
                w.spreadAngle = 0.15f;
                w.maxPenetrations = 3;

                w.automatic = false;
                w.fireInterval = 0.55f;
                w.magazineCapacity = 10;
                w.reloadDuration = 1.65f;
                w.pickupAmmoAmount = 5;
                w.cameraRecoilKick = 2.4f;
                w.aimSwayMultiplier = 0.70f;
            });
        }

        private static GameObject EnsureCalibratedWeaponPrefab(
            string fbxPath,
            string prefabPath,
            string rootName,
            Vector3 childLocalPos,
            Vector3 childLocalEuler,
            float childUniformScale,
            Vector3 muzzleChildLocalPos,
            bool forceRebuild)
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxAsset == null)
            {
                Debug.LogWarning($"[MargeCharacterSetup] Weapon FBX not found at '{fbxPath}'.");
                return existing;
            }

            if (existing != null && !forceRebuild)
            {
                return existing;
            }

            GameObject root = new GameObject(rootName);
            try
            {
                GameObject modelInst = PrefabUtility.InstantiatePrefab(fbxAsset) as GameObject;
                if (modelInst == null) modelInst = UnityEngine.Object.Instantiate(fbxAsset);
                modelInst.transform.SetParent(root.transform, false);
                modelInst.transform.localPosition = childLocalPos;
                modelInst.transform.localEulerAngles = childLocalEuler;
                modelInst.transform.localScale = Vector3.one * childUniformScale;

                GameObject muzzleGo = new GameObject("Muzzle");
                muzzleGo.transform.SetParent(modelInst.transform, false);
                muzzleGo.transform.localPosition = muzzleChildLocalPos;
                muzzleGo.transform.localRotation = Quaternion.identity;
                muzzleGo.transform.localScale = Vector3.one;

                Debug.Log($"[MargeCharacterSetup] Built calibrated '{prefabPath}' (pos={childLocalPos}, euler={childLocalEuler}, scale={childUniformScale:F5}, muzzleLocal={muzzleChildLocalPos}).");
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

        private static CharacterProfile ConfigureMargeProfile(
            GameObject margePrefab,
            AnimatorController controller,
            WeaponData punisher,
            WeaponData tmp,
            WeaponData sniper)
        {
            CharacterProfile profile = AssetDatabase.LoadAssetAtPath<CharacterProfile>(MargeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<CharacterProfile>();
                AssetDatabase.CreateAsset(profile, MargeProfilePath);
            }

            profile.characterId = CharacterId.Marge;
            profile.displayName = "Marge Simpson";
            profile.re4Counterpart = "Ada Wong";
            profile.description = "Agile Mercenaries loadout modeled on RE4 (2005) Ada Wong: piercing Punisher handgun, rapid-fire TMP, high-powered Semi-Auto Rifle, Incendiary Grenades, and sweeping Fan Kick.";
            profile.accentColor = new Color(0.28f, 0.68f, 1f, 1f);

            profile.maxHealth = 750f;
            profile.walkSpeed = 3.25f;
            profile.backwardSpeed = 2.20f;
            profile.runSpeed = 6.10f;
            profile.turnSpeedDegrees = 180f;
            profile.quickTurnDuration = 0.22f;

            profile.startingWeapons = new List<WeaponLoadoutEntry>();
            if (punisher != null)
            {
                profile.startingWeapons.Add(new WeaponLoadoutEntry
                {
                    weapon = punisher,
                    startingMagazine = 20,
                    startingReserve = 30
                });
            }
            if (tmp != null)
            {
                profile.startingWeapons.Add(new WeaponLoadoutEntry
                {
                    weapon = tmp,
                    startingMagazine = 50,
                    startingReserve = 100
                });
            }
            if (sniper != null)
            {
                profile.startingWeapons.Add(new WeaponLoadoutEntry
                {
                    weapon = sniper,
                    startingMagazine = 10,
                    startingReserve = 10
                });
            }

            profile.knifeWeapon = null;
            profile.startingFragGrenades = 0;
            profile.startingIncendiaryGrenades = 3;
            profile.startingFlashGrenades = 0;
            profile.startingFirstAidSprays = 1;
            profile.startingGreenHerbs = 0;

            profile.headStunMelee = new MeleeMoveData
            {
                displayName = "KICK",
                moveType = MeleeMoveType.FanKick,
                animatorTrigger = "Kick",
                duration = 0.82f,
                impactTime = 0.32f,
                damage = 210f,
                aoeRadius = 3.4f,
                knockbackForce = 12f,
                instantKillNonBoss = false,
                bonusPoints = 200
            };

            profile.kneeStunMelee = new MeleeMoveData
            {
                displayName = "FAN KICK",
                moveType = MeleeMoveType.FanKick,
                animatorTrigger = "FanKick",
                duration = 0.95f,
                impactTime = 0.42f,
                damage = 360f,
                aoeRadius = 3.8f,
                knockbackForce = 13f,
                instantKillNonBoss = false,
                bonusPoints = 350
            };

            profile.specialAbility = SpecialAbilityType.None;
            if (margePrefab != null) profile.characterModelPrefab = margePrefab;
            profile.animatorController = controller;
            profile.rightHandBoneName = "Wrist_R";
            profile.weaponGripLocalOffset = Vector3.zero;
            profile.weaponGripLocalEuler = new Vector3(-15f, 180f, -90f);

            EditorUtility.SetDirty(profile);
            return profile;
        }


        private static void WireMargePrefab(
            Avatar margeAvatar,
            AnimatorController controller,
            CharacterProfile profile,
            GameObject prisonerSkinPrefab)
        {
            if (!File.Exists(MargePrefabPath))
            {
                Debug.LogWarning($"[MargeCharacterSetup] Prefab not found at '{MargePrefabPath}'.");
                return;
            }

            GameObject classySkin = AssetDatabase.LoadAssetAtPath<GameObject>(ClassySkinFbxPath);
            GameObject policeSkin = AssetDatabase.LoadAssetAtPath<GameObject>(PoliceSkinFbxPath);

            var skinObjects = new List<GameObject>();
            var skinNames = new List<string>();
            if (classySkin != null) { skinObjects.Add(classySkin); skinNames.Add("Classy Marge"); }
            if (policeSkin != null) { skinObjects.Add(policeSkin); skinNames.Add("Police Marge"); }
            if (prisonerSkinPrefab != null) { skinObjects.Add(prisonerSkinPrefab); skinNames.Add("Prisoner Marge"); }

            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(MargePrefabPath);
            try
            {
                Animator anim = prefabRoot.GetComponent<Animator>();
                if (anim == null) anim = prefabRoot.AddComponent<Animator>();
                anim.avatar = margeAvatar;
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                CapsuleCollider capsule = prefabRoot.GetComponent<CapsuleCollider>();
                if (capsule == null) capsule = prefabRoot.AddComponent<CapsuleCollider>();
                capsule.radius = 0.42f;
                capsule.height = 2.05f;
                capsule.center = new Vector3(0f, 1.025f, 0f);

                global::Character charComp = prefabRoot.GetComponent<global::Character>();
                if (charComp == null) charComp = prefabRoot.AddComponent<global::Character>();

                SerializedObject so = new SerializedObject(charComp);
                SerializedProperty profProp = so.FindProperty("characterProfile");
                if (profProp != null) profProp.objectReferenceValue = profile;
                so.ApplyModifiedPropertiesWithoutUndo();

                charComp.defaultSkinName = "Marge";
                charComp.startingSkinIndex = 0;
                charComp.skinVariants = skinObjects.ToArray();
                charComp.skinDisplayNames = skinNames.ToArray();

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, MargePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        private static void WireActiveSceneRosterIfPresent(CharacterProfile margeProfile)
        {
            if (margeProfile == null) return;
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid()) return;

            MercenariesGameManager gm = UnityEngine.Object.FindFirstObjectByType<MercenariesGameManager>();
            if (gm == null) return;

            if (gm.rosterProfiles == null) gm.rosterProfiles = new List<CharacterProfile>();
            if (!gm.rosterProfiles.Contains(margeProfile))
            {
                gm.rosterProfiles.Add(margeProfile);
                EditorUtility.SetDirty(gm);
                EditorSceneManager.MarkSceneDirty(activeScene);
            }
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

        private static Vector3[] TransformPoints(Vector3[] points, Matrix4x4 mat)
        {
            Vector3[] result = new Vector3[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                result[i] = mat.MultiplyPoint3x4(points[i]);
            }
            return result;
        }

        private static Bounds ComputeBounds(Vector3[] points)
        {
            if (points == null || points.Length == 0) return new Bounds(Vector3.zero, Vector3.zero);
            Bounds b = new Bounds(points[0], Vector3.zero);
            for (int i = 1; i < points.Length; i++)
            {
                b.Encapsulate(points[i]);
            }
            return b;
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

        private static void AddDirectTransition(
            AnimatorState from,
            AnimatorState to,
            float duration,
            params (AnimatorConditionMode mode, float threshold, string param)[] conditions)
        {
            AnimatorStateTransition tr = from.AddTransition(to);
            tr.hasExitTime = false;
            tr.duration = duration;
            tr.hasFixedDuration = true;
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
