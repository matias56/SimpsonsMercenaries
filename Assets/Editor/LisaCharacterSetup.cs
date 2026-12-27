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
    /* Set completo de Lisa Simpson con los stats de HUNK 2005
    AVISO: las animaciones de aturdimiento y ponerse de pie faltan*/
    [InitializeOnLoad]
    public static class LisaCharacterSetup
    {
        private const string AutoSetupSessionKey = "SimpsonsMercenaries.LisaAutoSetup_v1";

        private const string LisaFolder = "Assets/Characters/Lisa";
        private const string LisaBaseFbxPath = LisaFolder + "/Lisa T-Pose.fbx";
        private const string LisaPrefabPath = LisaFolder + "/Lisa.prefab";
        private const string LisaProfilePath = LisaFolder + "/Character_Lisa.asset";
        private const string LisaControllerPath = LisaFolder + "/Lisa.controller";

        private const string CoolSkinFbxPath = LisaFolder + "/Lisa (Cool)/l_cool.fbx";
        private const string FloridaSkinFbxPath = LisaFolder + "/Lisa (Florida)/l_florida.fbx";
        private const string HockeySkinFbxPath = LisaFolder + "/Lisa (Hockey)/l_jersey.fbx";

        private const string SmgFolder = LisaFolder + "/SMG";
        private const string SmgObjPath = SmgFolder + "/Polish SMG.obj";
        private const string SmgExistingMatPath = SmgFolder + "/SMG.mat";
        private const string SmgTexturePath = SmgFolder + "/Polish SMG.png";
        private const string SmgPrefabPath = SmgFolder + "/CustomTMP.prefab";
        private const string SmgAssetPath = SmgFolder + "/Weapon_CustomTMP.asset";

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

        private static readonly ClipSpec[] AllLisaClips =
        {
            new ClipSpec("Lisa Idle.fbx",     "Idle",          true),
            new ClipSpec("Lisa Walk.fbx",     "Walk",          true),
            new ClipSpec("Lisa Run.fbx",      "Run",           true),
            new ClipSpec("Lisa Aim.fbx",      "Aim",           true),
            new ClipSpec("Lisa Shoot.fbx",    "Shooting",      false),
            new ClipSpec("Lisa Throw.fbx",    "Throw Grenade", false),
            new ClipSpec("Lisa Melee.fbx",    "Neck Breaker",  false),
            new ClipSpec("Lisa Kick.fbx",     "Kick",          false),
            new ClipSpec("Lisa Reaction.fbx", "Hit Reaction",  false),
            new ClipSpec("Lisa Death.fbx",    "Dying",         false),
            new ClipSpec("Lisa Victory.fbx",  "Victory",       false, lockRoot: true),
        };

        static LisaCharacterSetup()
        {
            EditorApplication.update -= TryAutoSetupLisaIfNeeded;
            EditorApplication.update += TryAutoSetupLisaIfNeeded;
        }

        private static void TryAutoSetupLisaIfNeeded()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= TryAutoSetupLisaIfNeeded;

            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying) return;
            if (SessionState.GetBool(AutoSetupSessionKey, false)) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(LisaBaseFbxPath) == null) return;

            bool needsSetup = false;

            AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(LisaControllerPath);
            if (ctrl == null || ctrl.layers == null || ctrl.layers.Length == 0 ||
                ctrl.layers[0].stateMachine == null || ctrl.layers[0].stateMachine.states.Length < 10)
            {
                needsSetup = true;
            }

            CharacterProfile profile = AssetDatabase.LoadAssetAtPath<CharacterProfile>(LisaProfilePath);
            if (profile == null || profile.characterId != CharacterId.Lisa ||
                profile.startingWeapons == null || profile.startingWeapons.Count < 1 ||
                profile.characterModelPrefab == null || profile.animatorController == null)
            {
                needsSetup = true;
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>(LisaPrefabPath) == null ||
                AssetDatabase.LoadAssetAtPath<WeaponData>(SmgAssetPath) == null)
            {
                needsSetup = true;
            }

            SessionState.SetBool(AutoSetupSessionKey, true);
            if (!needsSetup) return;

            Debug.Log("[LisaCharacterSetup] Detected unconfigured Lisa prefab, controller, weapon, or profile. Running automatic Lisa (HUNK) setup...");
            SetupLisaCompleteInternal(showProgressBar: false, forceRebuildWeaponPrefabs: false);
        }

        [MenuItem("Simpsons Mercenaries/Setup Lisa Prefab, Skins, Weapons & Animations", priority = 16)]
        public static void SetupLisaComplete()
        {
            SetupLisaCompleteInternal(showProgressBar: true, forceRebuildWeaponPrefabs: true);
        }

        private static void SetupLisaCompleteInternal(bool showProgressBar, bool forceRebuildWeaponPrefabs)
        {
            try
            {
                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Lisa (HUNK) Setup", "Configuring Lisa T-Pose.fbx Avatar...", 0.08f);

                Avatar lisaAvatar = ConfigureBaseLisaAvatar();
                if (lisaAvatar == null)
                {
                    Debug.LogError($"[LisaCharacterSetup] Failed to generate/load Avatar from '{LisaBaseFbxPath}'.");
                    return;
                }

                var clips = new Dictionary<string, AnimationClip>();
                for (int i = 0; i < AllLisaClips.Length; i++)
                {
                    ClipSpec spec = AllLisaClips[i];
                    if (showProgressBar)
                        EditorUtility.DisplayProgressBar("Lisa (HUNK) Setup", $"Configuring {spec.fileName}...", 0.12f + 0.34f * ((float)i / AllLisaClips.Length));

                    string fbxPath = $"{LisaFolder}/{spec.fileName}";
                    AnimationClip clip = ConfigureClip(fbxPath, spec.clipName, spec.loop, lisaAvatar, spec.lockRoot);
                    if (clip != null)
                    {
                        clips[spec.clipName] = clip;
                    }
                    else
                    {
                        Debug.LogWarning($"[LisaCharacterSetup] Missing AnimationClip in '{fbxPath}'.");
                    }
                }

                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Lisa (HUNK) Setup", "Building Lisa.controller (11 states)...", 0.50f);
                AnimatorController controller = BuildLisaController(clips);

                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Lisa (HUNK) Setup", "Configuring Cool, Florida & Hockey skins...", 0.60f);
                EnsureRiggedSkinImporter(CoolSkinFbxPath);
                EnsureRiggedSkinImporter(FloridaSkinFbxPath);
                EnsureRiggedSkinImporter(HockeySkinFbxPath);

                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Lisa (HUNK) Setup", "Creating Custom TMP prefab & WeaponData...", 0.72f);
                WeaponData customTmpData = SetupCustomTmpWeapon(forceRebuildWeaponPrefabs);

                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Lisa (HUNK) Setup", "Configuring Character_Lisa.asset (HUNK stats)...", 0.82f);
                CharacterProfile lisaProfile = ConfigureLisaProfile(null, controller, customTmpData);

                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Lisa (HUNK) Setup", "Creating/wiring Lisa.prefab with animations and all 3 skins...", 0.90f);
                GameObject lisaPrefabAsset = CreateOrWireLisaPrefab(lisaAvatar, controller, lisaProfile);

                if (lisaProfile != null && lisaPrefabAsset != null && lisaProfile.characterModelPrefab != lisaPrefabAsset)
                {
                    lisaProfile.characterModelPrefab = lisaPrefabAsset;
                    EditorUtility.SetDirty(lisaProfile);
                }

                WireActiveSceneRosterIfPresent(lisaProfile);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                if (showProgressBar && lisaPrefabAsset != null)
                {
                    Selection.activeObject = lisaPrefabAsset;
                    EditorGUIUtility.PingObject(lisaPrefabAsset);
                }

                Debug.Log(
                    $"[LisaCharacterSetup] Complete! Configured {clips.Count}/{AllLisaClips.Length} Lisa animations, " +
                    $"built '{LisaControllerPath}', wired 3 skins (Cool, Florida, Hockey), " +
                    $"created HUNK's 100-round Custom TMP, and updated '{LisaProfilePath}' & '{LisaPrefabPath}'.");
            }
            finally
            {
                if (showProgressBar)
                {
                    EditorUtility.ClearProgressBar();
                }
            }
        }


        private static Avatar ConfigureBaseLisaAvatar()
        {
            var baseImporter = AssetImporter.GetAtPath(LisaBaseFbxPath) as ModelImporter;
            if (baseImporter == null)
            {
                Debug.LogError($"[LisaCharacterSetup] ModelImporter not found at '{LisaBaseFbxPath}'.");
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

            return LoadFirstAssetOfType<Avatar>(LisaBaseFbxPath);
        }

        private static AnimationClip ConfigureClip(string fbxPath, string clipName, bool shouldLoop, Avatar sourceAvatar, bool lockRoot)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[LisaCharacterSetup] ModelImporter not found at '{fbxPath}'.");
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


        private static AnimatorController BuildLisaController(Dictionary<string, AnimationClip> clips)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(LisaControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(LisaControllerPath);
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
            controller.AddParameter("Fire", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Throw", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("NeckBreaker", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Punch", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Kick", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Victory", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            sm.anyStatePosition = new Vector3(30, -120, 0);
            sm.entryPosition = new Vector3(30, 0, 0);
            sm.exitPosition = new Vector3(1060, 320, 0);

            AnimatorState idle = AddState(sm, "Idle", GetClip(clips, "Idle"), new Vector3(300, 0, 0));
            AnimatorState walk = AddState(sm, "Walk", GetClip(clips, "Walk"), new Vector3(560, -60, 0));
            AnimatorState run = AddState(sm, "Run", GetClip(clips, "Run"), new Vector3(820, -60, 0));
            AnimatorState aim = AddState(sm, "Aim", GetClip(clips, "Aim"), new Vector3(560, 60, 0));

            AnimatorState shoot = AddState(sm, "Shooting", GetClip(clips, "Shooting"), new Vector3(300, -220, 0));
            AnimatorState throwGrenade = AddState(sm, "Throw Grenade", GetClip(clips, "Throw Grenade"), new Vector3(560, -220, 0));
            AnimatorState neckBreaker = AddState(sm, "Neck Breaker", GetClip(clips, "Neck Breaker") ?? GetClip(clips, "Kick"), new Vector3(820, -220, 0));
            AnimatorState kick = AddState(sm, "Kick", GetClip(clips, "Kick") ?? GetClip(clips, "Neck Breaker"), new Vector3(1080, -220, 0));

            AnimatorState hitReaction = AddState(sm, "Hit Reaction", GetClip(clips, "Hit Reaction"), new Vector3(30, 260, 0));
            AnimatorState dying = AddState(sm, "Dying", GetClip(clips, "Dying"), new Vector3(30, 340, 0));
            AnimatorState victory = AddState(sm, "Victory", GetClip(clips, "Victory"), new Vector3(30, 420, 0));

            sm.defaultState = idle;

            AddLocomotionTransition(idle, aim, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"));
            AddLocomotionTransition(idle, run, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.If, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"));
            AddLocomotionTransition(idle, walk, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.IfNot, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"));

            AddLocomotionTransition(walk, aim, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"));
            AddLocomotionTransition(walk, idle, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.Less, 0.08f, "MoveSpeed"));
            AddLocomotionTransition(walk, run, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.If, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"));

            AddLocomotionTransition(run, aim, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"));
            AddLocomotionTransition(run, idle, 0.15f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.Less, 0.08f, "MoveSpeed"));
            AddLocomotionTransition(run, walk, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.IfNot, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.08f, "MoveSpeed"));

            AddLocomotionTransition(aim, run, 0.10f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.If, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"));
            AddLocomotionTransition(aim, walk, 0.10f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.IfNot, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"));
            AddLocomotionTransition(aim, idle, 0.10f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"));

            AddAnyTransition(sm, dying, 0.08f, false, (AnimatorConditionMode.If, 0f, "Die"));
            AddAnyTransition(sm, victory, 0.10f, false, (AnimatorConditionMode.If, 0f, "Victory"));
            AddAnyTransition(sm, hitReaction, 0.05f, false, (AnimatorConditionMode.If, 0f, "Hit"));
            AddAnyTransition(sm, neckBreaker, 0.06f, false, (AnimatorConditionMode.If, 0f, "NeckBreaker"));
            AddAnyTransition(sm, neckBreaker, 0.06f, false, (AnimatorConditionMode.If, 0f, "Punch"));
            AddAnyTransition(sm, kick, 0.06f, false, (AnimatorConditionMode.If, 0f, "Kick"));
            AddAnyTransition(sm, throwGrenade, 0.06f, false, (AnimatorConditionMode.If, 0f, "Throw"));
            AddAnyTransition(sm, shoot, 0.04f, true, (AnimatorConditionMode.If, 0f, "Fire"));

            AddExitTransition(shoot, aim, 0.72f, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"));
            AddExitTransition(shoot, idle, 0.85f, 0.10f);

            AddExitTransition(throwGrenade, aim, 0.82f, 0.10f, (AnimatorConditionMode.If, 0f, "IsAiming"));
            AddExitTransition(throwGrenade, idle, 0.88f, 0.10f);

            AddExitTransition(neckBreaker, idle, 0.88f, 0.12f);
            AddExitTransition(kick, idle, 0.88f, 0.12f);
            AddExitTransition(hitReaction, idle, 0.85f, 0.10f);

            EditorUtility.SetDirty(controller);
            return controller;
        }


        private static WeaponData SetupCustomTmpWeapon(bool forceRebuildPrefab)
        {
            Material smgMat = AssetDatabase.LoadAssetAtPath<Material>(SmgExistingMatPath);
            if (smgMat == null)
            {
                smgMat = CreateOrUpdateUrpMaterial(SmgExistingMatPath, SmgTexturePath, smoothness: 0.42f, metallic: 0.25f);
            }


            GameObject prefab = EnsureCalibratedWeaponPrefab(
                modelPath: SmgObjPath,
                prefabPath: SmgPrefabPath,
                rootName: "CustomTMP",
                childLocalPos: new Vector3(0.0016f, 0.0499f, 0.0891f),
                childLocalEuler: Vector3.zero,
                childUniformScale: 0.3839f,
                muzzleChildLocalPos: new Vector3(-0.0042f, 0.090f, 0.538f),
                overrideSingleMaterial: smgMat,
                forceRebuild: forceRebuildPrefab);

            return CreateOrUpdateWeaponAsset(SmgAssetPath, w =>
            {
                w.weaponId = "hunk_custom_tmp";
                w.displayName = "Custom TMP";
                w.category = WeaponCategory.SMG;
                w.grenadeType = GrenadeType.None;
                w.ammoLootType = LootType.SMGAmmo;
                w.animatorWeaponStyle = 1;
                w.placeholderShape = WeaponVisualShape.SMG;
                w.placeholderColor = new Color(0.16f, 0.18f, 0.21f);
                w.laserColor = new Color(1f, 0.08f, 0.08f, 0.92f);
                w.muzzleFlashColor = new Color(1f, 0.84f, 0.36f);
                if (prefab != null) w.customModelPrefab = prefab;
                w.modelLocalOffset = Vector3.zero;
                w.modelLocalEuler = new Vector3(90f, 0f, 0f);
                w.modelLocalScale = Vector3.one;


                w.damage = 64f;
                w.headshotMultiplier = 2.0f;
                w.legMultiplier = 0.90f;
                w.headStunChance = 0.68f;
                w.legStunChance = 0.65f;
                w.knockbackForce = 2.6f;
                w.knockdownOnHit = false;
                w.floorStunDuration = 0f;
                w.range = 60f;
                w.pelletsPerShot = 1;
                w.spreadAngle = 1.05f;
                w.maxPenetrations = 1;

                w.automatic = true;
                w.fireInterval = 0.080f;
                w.magazineCapacity = 100;
                w.reloadDuration = 1.15f;
                w.pickupAmmoAmount = 50;
                w.cameraRecoilKick = 0.42f;
                w.aimSwayMultiplier = 0.82f;
            });
        }

        private static GameObject EnsureCalibratedWeaponPrefab(
            string modelPath,
            string prefabPath,
            string rootName,
            Vector3 childLocalPos,
            Vector3 childLocalEuler,
            float childUniformScale,
            Vector3 muzzleChildLocalPos,
            Material overrideSingleMaterial,
            bool forceRebuild)
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (modelAsset == null)
            {
                Debug.LogWarning($"[LisaCharacterSetup] Weapon model not found at '{modelPath}'.");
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

                if (overrideSingleMaterial != null)
                {
                    foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        int count = Mathf.Max(1, mr.sharedMaterials != null ? mr.sharedMaterials.Length : 1);
                        Material[] mats = new Material[count];
                        for (int i = 0; i < count; i++) mats[i] = overrideSingleMaterial;
                        mr.sharedMaterials = mats;
                    }
                }

                GameObject muzzleGo = new GameObject("Muzzle");
                muzzleGo.transform.SetParent(modelInst.transform, false);
                muzzleGo.transform.localPosition = muzzleChildLocalPos;
                muzzleGo.transform.localRotation = Quaternion.identity;
                muzzleGo.transform.localScale = Vector3.one;

                Debug.Log($"[LisaCharacterSetup] Built calibrated '{prefabPath}' (pos={childLocalPos}, scale={childUniformScale:F4}).");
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

        private static CharacterProfile ConfigureLisaProfile(
            GameObject lisaPrefab,
            AnimatorController controller,
            WeaponData customTmp)
        {
            CharacterProfile profile = AssetDatabase.LoadAssetAtPath<CharacterProfile>(LisaProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<CharacterProfile>();
                AssetDatabase.CreateAsset(profile, LisaProfilePath);
            }

            profile.characterId = CharacterId.Lisa;
            profile.displayName = "Lisa Simpson";
            profile.re4Counterpart = "HUNK";
            profile.description = "Elite Mercenaries loadout modeled on RE4 (2005) HUNK: 100-round Custom TMP, 3 Frag Grenades, First Aid Spray, Instant-Kill Neck Breaker & Riot Kick.";
            profile.accentColor = new Color(1f, 0.42f, 0.62f, 1f);

            profile.maxHealth = 700f;
            profile.walkSpeed = 3.20f;
            profile.backwardSpeed = 2.15f;
            profile.runSpeed = 6.00f;
            profile.turnSpeedDegrees = 180f;
            profile.quickTurnDuration = 0.22f;

            profile.startingWeapons = new List<WeaponLoadoutEntry>();
            if (customTmp != null)
            {
                profile.startingWeapons.Add(new WeaponLoadoutEntry
                {
                    weapon = customTmp,
                    startingMagazine = 100,
                    startingReserve = 100
                });
            }

            profile.knifeWeapon = null;
            profile.startingFragGrenades = 3;
            profile.startingIncendiaryGrenades = 0;
            profile.startingFlashGrenades = 0;
            profile.startingFirstAidSprays = 1;
            profile.startingGreenHerbs = 0;

            profile.headStunMelee = new MeleeMoveData
            {
                displayName = "NECK BREAKER",
                moveType = MeleeMoveType.NeckBreaker,
                animatorTrigger = "NeckBreaker",
                duration = 0.92f,
                impactTime = 0.42f,
                damage = 650f,
                aoeRadius = 2.6f,
                knockbackForce = 10f,
                instantKillNonBoss = true,
                bonusPoints = 400
            };

            profile.kneeStunMelee = new MeleeMoveData
            {
                displayName = "RIOT KICK",
                moveType = MeleeMoveType.RoundhouseKick,
                animatorTrigger = "Kick",
                duration = 0.84f,
                impactTime = 0.32f,
                damage = 310f,
                aoeRadius = 3.7f,
                knockbackForce = 14f,
                instantKillNonBoss = false,
                bonusPoints = 250
            };

            profile.specialAbility = SpecialAbilityType.None;
            profile.specialEffectPrefab = null;

            if (lisaPrefab != null) profile.characterModelPrefab = lisaPrefab;
            profile.animatorController = controller;
            profile.rightHandBoneName = "Wrist_R";
            profile.weaponGripLocalOffset = Vector3.zero;
            profile.weaponGripLocalEuler = new Vector3(-6f, 180f, -90f);

            EditorUtility.SetDirty(profile);
            return profile;
        }


        private static GameObject CreateOrWireLisaPrefab(
            Avatar lisaAvatar,
            AnimatorController controller,
            CharacterProfile profile)
        {
            GameObject coolSkin = AssetDatabase.LoadAssetAtPath<GameObject>(CoolSkinFbxPath);
            GameObject floridaSkin = AssetDatabase.LoadAssetAtPath<GameObject>(FloridaSkinFbxPath);
            GameObject hockeySkin = AssetDatabase.LoadAssetAtPath<GameObject>(HockeySkinFbxPath);

            var skinObjects = new List<GameObject>();
            var skinNames = new List<string>();
            if (coolSkin != null) { skinObjects.Add(coolSkin); skinNames.Add("Lisa (Cool)"); }
            if (floridaSkin != null) { skinObjects.Add(floridaSkin); skinNames.Add("Lisa (Florida)"); }
            if (hockeySkin != null) { skinObjects.Add(hockeySkin); skinNames.Add("Lisa (Hockey)"); }

            if (File.Exists(LisaPrefabPath))
            {
                GameObject prefabRoot = PrefabUtility.LoadPrefabContents(LisaPrefabPath);
                try
                {
                    ApplyLisaPrefabComponents(prefabRoot, lisaAvatar, controller, profile, skinObjects.ToArray(), skinNames.ToArray());
                    return PrefabUtility.SaveAsPrefabAsset(prefabRoot, LisaPrefabPath);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(prefabRoot);
                }
            }

            GameObject baseFbx = AssetDatabase.LoadAssetAtPath<GameObject>(LisaBaseFbxPath);
            if (baseFbx == null)
            {
                Debug.LogError($"[LisaCharacterSetup] Cannot create '{LisaPrefabPath}': missing '{LisaBaseFbxPath}'.");
                return null;
            }

            GameObject tempInstance = PrefabUtility.InstantiatePrefab(baseFbx) as GameObject;
            if (tempInstance == null)
            {
                tempInstance = UnityEngine.Object.Instantiate(baseFbx);
            }

            try
            {
                tempInstance.name = "Lisa";
                ApplyLisaPrefabComponents(tempInstance, lisaAvatar, controller, profile, skinObjects.ToArray(), skinNames.ToArray());
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(tempInstance, LisaPrefabPath);
                Debug.Log($"[LisaCharacterSetup] Created Lisa Prefab Variant at '{LisaPrefabPath}'.");
                return saved;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempInstance);
            }
        }

        private static void ApplyLisaPrefabComponents(
            GameObject root,
            Avatar lisaAvatar,
            AnimatorController controller,
            CharacterProfile profile,
            GameObject[] skinVariants,
            string[] skinNames)
        {
            Animator anim = root.GetComponent<Animator>();
            if (anim == null) anim = root.AddComponent<Animator>();
            anim.avatar = lisaAvatar;
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            CapsuleCollider capsule = root.GetComponent<CapsuleCollider>();
            if (capsule == null) capsule = root.AddComponent<CapsuleCollider>();
            capsule.radius = 0.24f;
            capsule.height = 1.29f;
            capsule.center = new Vector3(0f, 0.645f, 0f);

            global::Character charComp = root.GetComponent<global::Character>();
            if (charComp == null) charComp = root.AddComponent<global::Character>();

            SerializedObject so = new SerializedObject(charComp);
            SerializedProperty profProp = so.FindProperty("characterProfile");
            if (profProp != null) profProp.objectReferenceValue = profile;
            so.ApplyModifiedPropertiesWithoutUndo();

            charComp.defaultSkinName = "Lisa";
            charComp.startingSkinIndex = 0;
            charComp.skinVariants = skinVariants;
            charComp.skinDisplayNames = skinNames;
        }

        private static void WireActiveSceneRosterIfPresent(CharacterProfile lisaProfile)
        {
            if (lisaProfile == null) return;
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid()) return;

            MercenariesGameManager gm = UnityEngine.Object.FindFirstObjectByType<MercenariesGameManager>();
            if (gm == null) return;

            if (gm.rosterProfiles == null) gm.rosterProfiles = new List<CharacterProfile>();
            if (!gm.rosterProfiles.Contains(lisaProfile))
            {
                gm.rosterProfiles.Add(lisaProfile);
                EditorUtility.SetDirty(gm);
                EditorSceneManager.MarkSceneDirty(activeScene);
            }
        }

        private static Material CreateOrUpdateUrpMaterial(string matPath, string texturePath, float smoothness, float metallic = 0f)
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

            EditorUtility.SetDirty(mat);
            return mat;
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
