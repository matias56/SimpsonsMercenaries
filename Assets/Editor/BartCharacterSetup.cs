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
     Editor completo para Bart Simpson (contraparte de Jack Krauser RE4 2005):
     - Configura el Avatar de Bart T Pose y los 12 clips de Bart
     - Construye el Bart.controller con el MercenaryAnimatorBridge
       (Idle/Walk/Run/Aim/Shooting/Stabbing/Throw Grenade/Knee/Double Kick/Hit Reaction/Dying/Victory)
     - Configurs las 5 skins (Bartman, Football, Hugo, Navy, Ninja, Tall)
     - Crea assets y data para las armas:
       Slingshot (Contraparte del arco de Krauser), Cuchillo de Combate y prefab de Krusty mutado
     - Configura Character_Bart.asset con stats autenticos de Jack Krauser
     - Conecta Bart.prefab con Bart.controller, Avatar, Character_Bart.asset, y todas sus skins
     - Añade Character_Bart.asset a MercenariesGameManager.rosterProfiles en Springfield al abrirse
  */
    [InitializeOnLoad]
    public static class BartCharacterSetup
    {
        private const string AutoSetupSessionKey = "SimpsonsMercenaries.BartAutoSetup_v1";

        private const string BartFolder = "Assets/Characters/Bart";
        private const string BartBaseFbxPath = BartFolder + "/Bart T Pose.fbx";
        private const string BartPrefabPath = BartFolder + "/Bart.prefab";
        private const string BartProfilePath = BartFolder + "/Character_Bart.asset";
        private const string BartControllerPath = BartFolder + "/Bart.controller";

        private const string FootballSkinFbxPath = BartFolder + "/Skins/Bart (Football)/b_football.fbx";
        private const string HugoSkinFbxPath = BartFolder + "/Skins/Hugo/b_hugo.fbx";
        private const string NavySkinFbxPath = BartFolder + "/Skins/Bart (Navy)/b_military.fbx";
        private const string NinjaSkinFbxPath = BartFolder + "/Skins/Bart (Ninja)/b_ninja.fbx";
        private const string TallSkinFbxPath = BartFolder + "/Skins/Bart (Tall)/b_tall.fbx";

        private const string BartmanFolder = BartFolder + "/Skins/Bartman";
        private const string BartmanObjPath = BartmanFolder + "/bartman.obj";
        private const string BartmanMaterialsFolder = BartmanFolder + "/Materials";
        private const string BartmanMeshPath = BartmanFolder + "/BartSkin_Bartman.asset";
        private const string BartmanPrefabPath = BartmanFolder + "/Bart_Bartman.prefab";

        private const string SlingshotFolder = BartFolder + "/Slingshot";
        private const string SlingshotObjPath = SlingshotFolder + "/sling.obj";
        private const string SlingshotMaterialsFolder = SlingshotFolder + "/Materials";
        private const string SlingshotPrefabPath = SlingshotFolder + "/Slingshot.prefab";
        private const string SlingshotAssetPath = SlingshotFolder + "/Weapon_Slingshot.asset";

        private const string KnifeFolder = BartFolder + "/Knife";
        private const string KnifeFbxPath = KnifeFolder + "/Knife.FBX";
        private const string KnifeMaterialsFolder = KnifeFolder + "/Materials";
        private const string KnifePrefabPath = KnifeFolder + "/BartKnife.prefab";
        private const string KnifeAssetPath = KnifeFolder + "/Weapon_BartKnife.asset";

        private const string KrustyBalloonFolder = BartFolder + "/Krusty Balloon";
        private const string KrustyBalloonObjPath = KrustyBalloonFolder + "/krusty_float_meshShape.obj";
        private const string KrustyBalloonMaterialsFolder = KrustyBalloonFolder + "/Materials";
        private const string KrustyBalloonPrefabPath = KrustyBalloonFolder + "/KrustyBalloon.prefab";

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

        private static readonly ClipSpec[] AllBartClips =
        {
            new ClipSpec("Bart Idle.fbx",        "Idle",          true),
            new ClipSpec("Bart Walk.fbx",        "Walk",          true),
            new ClipSpec("Bart Run.fbx",         "Run",           true),
            new ClipSpec("Bart Aim.fbx",         "Aim",           true),
            new ClipSpec("Bart Shoot.fbx",       "Shooting",      false),
            new ClipSpec("Bart Swiping.fbx",     "Stabbing",      false),
            new ClipSpec("Bart Throw.fbx",       "Throw Grenade", false),
            new ClipSpec("Bart Knee.fbx",        "Knee",          false),
            new ClipSpec("Bart Double Kick.fbx", "Double Kick",   false),
            new ClipSpec("Bart React.fbx",       "Hit Reaction",  false),
            new ClipSpec("Bart Death.fbx",       "Dying",         false),
            new ClipSpec("Bart Victory.fbx",     "Victory",       false, lockRoot: true),
        };

        static BartCharacterSetup()
        {
            EditorApplication.update -= TryAutoSetupBartIfNeeded;
            EditorApplication.update += TryAutoSetupBartIfNeeded;
        }

        private static void TryAutoSetupBartIfNeeded()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= TryAutoSetupBartIfNeeded;

            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying) return;
            if (SessionState.GetBool(AutoSetupSessionKey, false)) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(BartBaseFbxPath) == null) return;

            bool needsSetup = false;

            AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(BartControllerPath);
            if (ctrl == null || ctrl.layers == null || ctrl.layers.Length == 0 ||
                ctrl.layers[0].stateMachine == null || ctrl.layers[0].stateMachine.states.Length < 10)
            {
                needsSetup = true;
            }

            CharacterProfile profile = AssetDatabase.LoadAssetAtPath<CharacterProfile>(BartProfilePath);
            if (profile == null || profile.characterId != CharacterId.Bart ||
                profile.startingWeapons == null || profile.startingWeapons.Count < 1 ||
                profile.knifeWeapon == null || profile.specialEffectPrefab == null ||
                profile.characterModelPrefab == null || profile.animatorController == null)
            {
                needsSetup = true;
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>(BartmanPrefabPath) == null ||
                AssetDatabase.LoadAssetAtPath<WeaponData>(SlingshotAssetPath) == null ||
                AssetDatabase.LoadAssetAtPath<WeaponData>(KnifeAssetPath) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(KrustyBalloonPrefabPath) == null)
            {
                needsSetup = true;
            }

            SessionState.SetBool(AutoSetupSessionKey, true);
            if (!needsSetup) return;

            Debug.Log("[BartCharacterSetup] Detected unconfigured Bart controller, skins, weapons, or profile. Running automatic Bart (Jack Krauser) setup...");
            SetupBartCompleteInternal(showProgressBar: false, forceRebuildWeaponPrefabs: false);
        }

        [MenuItem("Simpsons Mercenaries/Setup Bart Prefab, Skins, Weapons & Animations", priority = 13)]
        public static void SetupBartComplete()
        {
            SetupBartCompleteInternal(showProgressBar: true, forceRebuildWeaponPrefabs: true);
        }

        private static void SetupBartCompleteInternal(bool showProgressBar, bool forceRebuildWeaponPrefabs)
        {
            try
            {
                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Bart (Jack Krauser) Setup", "Configuring Bart T Pose.fbx Avatar...", 0.08f);

                Avatar bartAvatar = ConfigureBaseBartAvatar();
                if (bartAvatar == null)
                {
                    Debug.LogError($"[BartCharacterSetup] Failed to generate/load Avatar from '{BartBaseFbxPath}'.");
                    return;
                }

                var clips = new Dictionary<string, AnimationClip>();
                for (int i = 0; i < AllBartClips.Length; i++)
                {
                    ClipSpec spec = AllBartClips[i];
                    if (showProgressBar)
                        EditorUtility.DisplayProgressBar("Bart (Jack Krauser) Setup", $"Configuring {spec.fileName}...", 0.12f + 0.32f * ((float)i / AllBartClips.Length));

                    string fbxPath = $"{BartFolder}/{spec.fileName}";
                    AnimationClip clip = ConfigureClip(fbxPath, spec.clipName, spec.loop, bartAvatar, spec.lockRoot);
                    if (clip != null)
                    {
                        clips[spec.clipName] = clip;
                    }
                    else
                    {
                        Debug.LogWarning($"[BartCharacterSetup] Missing AnimationClip in '{fbxPath}'.");
                    }
                }

                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Bart (Jack Krauser) Setup", "Building Bart.controller (12 states)...", 0.48f);
                AnimatorController controller = BuildBartController(clips);

                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Bart (Jack Krauser) Setup", "Configuring 5 FBX skins & baking rigged Bartman skin...", 0.58f);
                EnsureRiggedSkinImporter(FootballSkinFbxPath);
                EnsureRiggedSkinImporter(HugoSkinFbxPath);
                EnsureRiggedSkinImporter(NavySkinFbxPath);
                EnsureRiggedSkinImporter(NinjaSkinFbxPath);
                EnsureRiggedSkinImporter(TallSkinFbxPath);
                GameObject bartmanSkinPrefab = BakeBartmanSkinPrefab(bartAvatar, controller);

                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Bart (Jack Krauser) Setup", "Creating Slingshot, Combat Knife & Krusty Balloon assets...", 0.72f);
                WeaponData slingshotData = SetupSlingshotWeapon(forceRebuildWeaponPrefabs);
                WeaponData knifeData = SetupBartKnifeWeapon(forceRebuildWeaponPrefabs);
                GameObject krustyBalloonPrefab = SetupKrustyBalloonPrefab(forceRebuildWeaponPrefabs);

                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Bart (Jack Krauser) Setup", "Configuring Character_Bart.asset (Jack Krauser stats)...", 0.84f);
                GameObject bartPrefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BartPrefabPath);
                CharacterProfile bartProfile = ConfigureBartProfile(
                    bartPrefabAsset,
                    controller,
                    slingshotData,
                    knifeData,
                    krustyBalloonPrefab);

                if (showProgressBar)
                    EditorUtility.DisplayProgressBar("Bart (Jack Krauser) Setup", "Wiring Bart.prefab with animations and all 6 skins...", 0.92f);
                WireBartPrefab(bartAvatar, controller, bartProfile, bartmanSkinPrefab);

                bartPrefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BartPrefabPath);
                if (bartProfile != null && bartPrefabAsset != null && bartProfile.characterModelPrefab != bartPrefabAsset)
                {
                    bartProfile.characterModelPrefab = bartPrefabAsset;
                    EditorUtility.SetDirty(bartProfile);
                }

                WireActiveSceneRosterIfPresent(bartProfile);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                if (showProgressBar && bartPrefabAsset != null)
                {
                    Selection.activeObject = bartPrefabAsset;
                    EditorGUIUtility.PingObject(bartPrefabAsset);
                }

                Debug.Log(
                    $"[BartCharacterSetup] Complete! Configured {clips.Count}/{AllBartClips.Length} Bart animations, " +
                    $"built '{BartControllerPath}', wired 6 skins (rigged Bartman, Football, Hugo, Navy, Ninja, Tall), " +
                    $"created Slingshot, Krauser Combat Knife & Mutated Krusty Balloon special prefab, and updated '{BartProfilePath}' & '{BartPrefabPath}'.");
            }
            finally
            {
                if (showProgressBar)
                {
                    EditorUtility.ClearProgressBar();
                }
            }
        }


        private static Avatar ConfigureBaseBartAvatar()
        {
            var baseImporter = AssetImporter.GetAtPath(BartBaseFbxPath) as ModelImporter;
            if (baseImporter == null)
            {
                Debug.LogError($"[BartCharacterSetup] ModelImporter not found at '{BartBaseFbxPath}'.");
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

            return LoadFirstAssetOfType<Avatar>(BartBaseFbxPath);
        }

        private static AnimationClip ConfigureClip(string fbxPath, string clipName, bool shouldLoop, Avatar sourceAvatar, bool lockRoot)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[BartCharacterSetup] ModelImporter not found at '{fbxPath}'.");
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


        private static AnimatorController BuildBartController(Dictionary<string, AnimationClip> clips)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(BartControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(BartControllerPath);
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
            controller.AddParameter("Stab", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Throw", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Knee", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("DoubleKick", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Kick", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("GrabSlam", AnimatorControllerParameterType.Trigger);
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
            AnimatorState stab = AddState(sm, "Stabbing", GetClip(clips, "Stabbing"), new Vector3(560, -220, 0));
            stab.speed = 1.65f;
            AnimatorState throwGrenade = AddState(sm, "Throw Grenade", GetClip(clips, "Throw Grenade"), new Vector3(820, -220, 0));

            AnimatorState knee = AddState(sm, "Knee", GetClip(clips, "Knee") ?? GetClip(clips, "Double Kick"), new Vector3(300, 220, 0));
            AnimatorState doubleKick = AddState(sm, "Double Kick", GetClip(clips, "Double Kick") ?? GetClip(clips, "Knee"), new Vector3(560, 220, 0));

            AnimatorState hitReaction = AddState(sm, "Hit Reaction", GetClip(clips, "Hit Reaction"), new Vector3(30, 260, 0));
            AnimatorState dying = AddState(sm, "Dying", GetClip(clips, "Dying"), new Vector3(30, 340, 0));
            AnimatorState victory = AddState(sm, "Victory", GetClip(clips, "Victory"), new Vector3(30, 420, 0));

            sm.defaultState = idle;

            AddLocomotionTransition(idle, aim, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"), (AnimatorConditionMode.NotEqual, 2f, "WeaponStyle"));
            AddLocomotionTransition(idle, run, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.If, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"));
            AddLocomotionTransition(idle, walk, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.IfNot, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"));

            AddLocomotionTransition(walk, aim, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"), (AnimatorConditionMode.NotEqual, 2f, "WeaponStyle"));
            AddLocomotionTransition(walk, idle, 0.10f, (AnimatorConditionMode.If, 0f, "IsAiming"), (AnimatorConditionMode.Equals, 2f, "WeaponStyle"));
            AddLocomotionTransition(walk, idle, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.Less, 0.08f, "MoveSpeed"));
            AddLocomotionTransition(walk, run, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.If, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"));

            AddLocomotionTransition(run, aim, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"), (AnimatorConditionMode.NotEqual, 2f, "WeaponStyle"));
            AddLocomotionTransition(run, idle, 0.10f, (AnimatorConditionMode.If, 0f, "IsAiming"), (AnimatorConditionMode.Equals, 2f, "WeaponStyle"));
            AddLocomotionTransition(run, idle, 0.15f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.Less, 0.08f, "MoveSpeed"));
            AddLocomotionTransition(run, walk, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.IfNot, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.08f, "MoveSpeed"));

            AddLocomotionTransition(aim, idle, 0.08f, (AnimatorConditionMode.Equals, 2f, "WeaponStyle"));
            AddLocomotionTransition(aim, run, 0.10f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.If, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"));
            AddLocomotionTransition(aim, walk, 0.10f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.IfNot, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"));
            AddLocomotionTransition(aim, idle, 0.10f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"));

            AddAnyTransition(sm, dying, 0.08f, false, (AnimatorConditionMode.If, 0f, "Die"));
            AddAnyTransition(sm, victory, 0.10f, false, (AnimatorConditionMode.If, 0f, "Victory"));
            AddAnyTransition(sm, hitReaction, 0.05f, false, (AnimatorConditionMode.If, 0f, "Hit"));
            AddAnyTransition(sm, knee, 0.06f, false, (AnimatorConditionMode.If, 0f, "Knee"));
            AddAnyTransition(sm, doubleKick, 0.06f, false, (AnimatorConditionMode.If, 0f, "DoubleKick"));
            AddAnyTransition(sm, doubleKick, 0.06f, false, (AnimatorConditionMode.If, 0f, "Kick"));
            AddAnyTransition(sm, doubleKick, 0.06f, false, (AnimatorConditionMode.If, 0f, "GrabSlam"));
            AddAnyTransition(sm, throwGrenade, 0.06f, false, (AnimatorConditionMode.If, 0f, "Throw"));
            AddAnyTransition(sm, stab, 0.04f, true, (AnimatorConditionMode.If, 0f, "Stab"));
            AddAnyTransition(sm, shoot, 0.04f, true, (AnimatorConditionMode.If, 0f, "Fire"));

            AddExitTransition(shoot, aim, 0.72f, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"), (AnimatorConditionMode.NotEqual, 2f, "WeaponStyle"));
            AddExitTransition(shoot, idle, 0.85f, 0.10f);

            AddExitTransition(stab, idle, 0.85f, 0.08f);

            AddExitTransition(throwGrenade, aim, 0.82f, 0.10f, (AnimatorConditionMode.If, 0f, "IsAiming"), (AnimatorConditionMode.NotEqual, 2f, "WeaponStyle"));
            AddExitTransition(throwGrenade, idle, 0.88f, 0.10f);

            AddExitTransition(knee, idle, 0.88f, 0.12f);
            AddExitTransition(doubleKick, idle, 0.88f, 0.12f);
            AddExitTransition(hitReaction, idle, 0.85f, 0.10f);

            EditorUtility.SetDirty(controller);
            return controller;
        }


        private static GameObject BakeBartmanSkinPrefab(Avatar bartAvatar, AnimatorController controller)
        {
            GameObject baseFbx = AssetDatabase.LoadAssetAtPath<GameObject>(BartBaseFbxPath);
            GameObject objAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BartmanObjPath);
            if (baseFbx == null || objAsset == null)
            {
                Debug.LogWarning($"[BartCharacterSetup] Cannot bake Bartman skin: missing '{BartBaseFbxPath}' or '{BartmanObjPath}'.");
                return null;
            }

            var objImporter = AssetImporter.GetAtPath(BartmanObjPath) as ModelImporter;
            if (objImporter != null && !objImporter.isReadable)
            {
                objImporter.isReadable = true;
                objImporter.SaveAndReimport();
                objAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BartmanObjPath);
            }

            SkinnedMeshRenderer refSmr = baseFbx.GetComponentInChildren<SkinnedMeshRenderer>(true);
            MeshFilter srcFilter = objAsset != null ? objAsset.GetComponentInChildren<MeshFilter>(true) : null;
            MeshRenderer srcRenderer = srcFilter != null ? srcFilter.GetComponent<MeshRenderer>() : null;

            if (refSmr == null || refSmr.sharedMesh == null || srcFilter == null || srcFilter.sharedMesh == null)
            {
                Debug.LogWarning("[BartCharacterSetup] Missing reference SkinnedMeshRenderer or Bartman OBJ MeshFilter.");
                return null;
            }

            Mesh refMesh = refSmr.sharedMesh;
            Vector3[] refVerts = refMesh.vertices;
            BoneWeight[] refWeights = refMesh.boneWeights;
            Matrix4x4[] refBindposes = refMesh.bindposes;

            if (refVerts == null || refVerts.Length == 0 || refWeights == null || refWeights.Length != refVerts.Length || refBindposes == null || refBindposes.Length == 0)
            {
                Debug.LogWarning("[BartCharacterSetup] Bart T Pose.fbx mesh lacks valid boneWeights or bindposes.");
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

            // Auto-check facing direction using eyeball submesh Z relative to body center so Bartman never faces backwards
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
                BartmanMeshPath,
                "BartSkin_Bartman");

            EnsureFolder(BartmanMaterialsFolder);
            Material matSwatches = CreateOrUpdateUrpMaterial($"{BartmanMaterialsFolder}/Mat_Bartman_Swatches.mat", $"{BartmanFolder}/char_swatches_lit.bmp.png", 0.14f);
            Material matEyeball = CreateOrUpdateUrpMaterial($"{BartmanMaterialsFolder}/Mat_Bartman_Eyeball.mat", $"{BartmanFolder}/eyeball.bmp.0.png", 0.45f);

            Material[] mappedMats = MapTwoMaterialSet(srcRenderer, bakedMesh.subMeshCount, matSwatches, matEyeball);

            GameObject tempInstance = PrefabUtility.InstantiatePrefab(baseFbx) as GameObject;
            if (tempInstance == null)
            {
                Debug.LogWarning("[BartCharacterSetup] Could not instantiate Bart T Pose.fbx to create Bart_Bartman.prefab.");
                return null;
            }

            try
            {
                tempInstance.name = "Bart_Bartman";

                SkinnedMeshRenderer smr = tempInstance.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (smr != null)
                {
                    smr.sharedMesh = bakedMesh;
                    smr.sharedMaterials = mappedMats;
                    smr.localBounds = new Bounds(new Vector3(0f, 0.65f, 0f), new Vector3(1.4f, 1.6f, 1.4f));
                }

                Animator anim = tempInstance.GetComponent<Animator>();
                if (anim == null) anim = tempInstance.AddComponent<Animator>();
                anim.avatar = bartAvatar;
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(tempInstance, BartmanPrefabPath);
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

        private static Material[] MapTwoMaterialSet(
            Renderer srcRenderer,
            int subMeshCount,
            Material matBody,
            Material matEyeball)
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
                else
                    result[i] = matBody;
            }

            return result;
        }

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


        private static WeaponData SetupSlingshotWeapon(bool forceRebuildPrefab)
        {
            EnsureFolder(SlingshotMaterialsFolder);
            Material slingMat = CreateOrUpdateUrpMaterial(
                $"{SlingshotMaterialsFolder}/Mat_BartSlingshot.mat",
                $"{SlingshotFolder}/sling0.png",
                smoothness: 0.25f);


            GameObject prefab = EnsureCalibratedWeaponPrefab(
                SlingshotObjPath,
                SlingshotPrefabPath,
                "Slingshot",
                childLocalPos: new Vector3(0f, 0f, 0.0242f),
                childLocalEuler: new Vector3(-90f, 90f, 0f),
                childUniformScale: 0.01926f,
                createMuzzle: true,
                muzzleChildLocalPos: new Vector3(-0.2f, 0f, 8.5f),
                overrideSingleMaterial: slingMat,
                forceRebuild: forceRebuildPrefab);

            return CreateOrUpdateWeaponAsset(SlingshotAssetPath, w =>
            {
                w.weaponId = "bart_slingshot";
                w.displayName = "Slingshot";
                w.category = WeaponCategory.Bow;
                w.grenadeType = GrenadeType.None;
                w.ammoLootType = LootType.Arrows;
                w.animatorWeaponStyle = 1;
                w.placeholderShape = WeaponVisualShape.Bow;
                w.placeholderColor = new Color(0.52f, 0.28f, 0.12f);
                w.laserColor = new Color(1f, 0.14f, 0.06f, 0.92f);
                w.muzzleFlashColor = new Color(1f, 0.72f, 0.24f);
                if (prefab != null) w.customModelPrefab = prefab;
                w.modelLocalOffset = Vector3.zero;
                w.modelLocalEuler = new Vector3(90f, 0f, 0f);
                w.modelLocalScale = Vector3.one;


                w.damage = 620f;
                w.headshotMultiplier = 2.2f;
                w.legMultiplier = 0.90f;
                w.headStunChance = 0.95f;
                w.legStunChance = 0.95f;
                w.knockbackForce = 8.5f;
                w.knockdownOnHit = false;
                w.floorStunDuration = 0f;
                w.range = 75f;
                w.pelletsPerShot = 1;
                w.spreadAngle = 0.20f;
                w.maxPenetrations = 2;

                w.automatic = false;
                w.fireInterval = 0.72f;
                w.magazineCapacity = 10;
                w.reloadDuration = 1.25f;
                w.pickupAmmoAmount = 10;
                w.cameraRecoilKick = 1.6f;
                w.aimSwayMultiplier = 0.80f;
            });
        }

        private static WeaponData SetupBartKnifeWeapon(bool forceRebuildPrefab)
        {
            EnsureFolder(KnifeMaterialsFolder);
            Material knifeMat = CreateOrUpdateUrpMaterial(
                $"{KnifeMaterialsFolder}/Mat_BartKnife.mat",
                $"{KnifeFolder}/wp01knife_bmout.png",
                smoothness: 0.58f,
                metallic: 0.55f,
                normalMapPath: $"{KnifeFolder}/wp01knife_nmout.png");

            GameObject prefab = EnsureCalibratedWeaponPrefab(
                KnifeFbxPath,
                KnifePrefabPath,
                "BartKnife",
                childLocalPos: new Vector3(-0.0134f, -0.0576f, 0.0556f),
                childLocalEuler: new Vector3(0f, -90f, 90f),
                childUniformScale: 0.64f,
                createMuzzle: false,
                muzzleChildLocalPos: Vector3.zero,
                overrideSingleMaterial: knifeMat,
                forceRebuild: forceRebuildPrefab);

            return CreateOrUpdateWeaponAsset(KnifeAssetPath, w =>
            {
                w.weaponId = "krauser_knife";
                w.displayName = "Combat Knife";
                w.category = WeaponCategory.Knife;
                w.grenadeType = GrenadeType.None;
                w.ammoLootType = LootType.HandgunAmmo;
                w.animatorWeaponStyle = 2;
                w.placeholderShape = WeaponVisualShape.Knife;
                w.placeholderColor = new Color(0.68f, 0.72f, 0.76f);
                w.laserColor = new Color(1f, 0.08f, 0.08f, 0f);
                w.muzzleFlashColor = new Color(1f, 0.9f, 0.6f);
                if (prefab != null) w.customModelPrefab = prefab;
                w.modelLocalOffset = Vector3.zero;
                w.modelLocalEuler = new Vector3(90f, 0f, 0f);
                w.modelLocalScale = Vector3.one;

                w.damage = 185f;
                w.headshotMultiplier = 1.8f;
                w.legMultiplier = 1.0f;
                w.headStunChance = 0.75f;
                w.legStunChance = 0.75f;
                w.knockbackForce = 4.2f;
                w.range = 2.85f;
                w.pelletsPerShot = 1;
                w.spreadAngle = 0f;
                w.maxPenetrations = 1;

                w.automatic = false;
                w.fireInterval = 0.44f;
                w.magazineCapacity = 1;
                w.reloadDuration = 0f;
                w.pickupAmmoAmount = 0;
                w.cameraRecoilKick = 0.4f;
                w.aimSwayMultiplier = 0.5f;

                w.meleeReach = 2.85f;
                w.meleeArcAngle = 115f;
            });
        }

        private static GameObject SetupKrustyBalloonPrefab(bool forceRebuildPrefab)
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(KrustyBalloonPrefabPath);
            GameObject objAsset = AssetDatabase.LoadAssetAtPath<GameObject>(KrustyBalloonObjPath);
            if (objAsset == null)
            {
                Debug.LogWarning($"[BartCharacterSetup] Krusty Balloon OBJ not found at '{KrustyBalloonObjPath}'.");
                return existing;
            }

            if (existing != null && !forceRebuildPrefab)
            {
                return existing;
            }

            EnsureFolder(KrustyBalloonMaterialsFolder);
            Material matSwatches = CreateOrUpdateUrpMaterial(
                $"{KrustyBalloonMaterialsFolder}/Mat_KrustyBalloon_Swatches.mat",
                $"{KrustyBalloonFolder}/char_swatches.bmp.png",
                smoothness: 0.38f);
            Material matEyeball = CreateOrUpdateUrpMaterial(
                $"{KrustyBalloonMaterialsFolder}/Mat_KrustyBalloon_Eyeball.mat",
                $"{KrustyBalloonFolder}/eyeball.bmp.0.png",
                smoothness: 0.55f);

            GameObject root = new GameObject("KrustyBalloon");
            try
            {
                GameObject modelInst = PrefabUtility.InstantiatePrefab(objAsset) as GameObject;
                if (modelInst == null) modelInst = UnityEngine.Object.Instantiate(objAsset);
                modelInst.transform.SetParent(root.transform, false);


                modelInst.transform.localPosition = new Vector3(-0.224f, -0.175f, 0.031f);
                modelInst.transform.localEulerAngles = new Vector3(0f, 90f, 0f);
                modelInst.transform.localScale = Vector3.one * 0.068f;

                foreach (Collider col in root.GetComponentsInChildren<Collider>(true))
                {
                    UnityEngine.Object.DestroyImmediate(col);
                }
                foreach (Rigidbody rb in root.GetComponentsInChildren<Rigidbody>(true))
                {
                    UnityEngine.Object.DestroyImmediate(rb);
                }

                foreach (MeshRenderer mr in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    MeshFilter mf = mr.GetComponent<MeshFilter>();
                    int subCount = mf != null && mf.sharedMesh != null ? mf.sharedMesh.subMeshCount : mr.sharedMaterials.Length;
                    mr.sharedMaterials = MapTwoMaterialSet(mr, subCount, matSwatches, matEyeball);
                }

                Debug.Log($"[BartCharacterSetup] Built Mutated Krusty Balloon prefab at '{KrustyBalloonPrefabPath}'.");
                return PrefabUtility.SaveAsPrefabAsset(root, KrustyBalloonPrefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static GameObject EnsureCalibratedWeaponPrefab(
            string modelPath,
            string prefabPath,
            string rootName,
            Vector3 childLocalPos,
            Vector3 childLocalEuler,
            float childUniformScale,
            bool createMuzzle,
            Vector3 muzzleChildLocalPos,
            Material overrideSingleMaterial,
            bool forceRebuild)
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (modelAsset == null)
            {
                Debug.LogWarning($"[BartCharacterSetup] Weapon model not found at '{modelPath}'.");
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

                if (createMuzzle)
                {
                    GameObject muzzleGo = new GameObject("Muzzle");
                    muzzleGo.transform.SetParent(modelInst.transform, false);
                    muzzleGo.transform.localPosition = muzzleChildLocalPos;
                    muzzleGo.transform.localRotation = Quaternion.identity;
                    muzzleGo.transform.localScale = Vector3.one;
                }

                Debug.Log($"[BartCharacterSetup] Built calibrated '{prefabPath}' (pos={childLocalPos}, euler={childLocalEuler}, scale={childUniformScale:F5}).");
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


        private static CharacterProfile ConfigureBartProfile(
            GameObject bartPrefab,
            AnimatorController controller,
            WeaponData slingshot,
            WeaponData knife,
            GameObject krustyBalloonPrefab)
        {
            CharacterProfile profile = AssetDatabase.LoadAssetAtPath<CharacterProfile>(BartProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<CharacterProfile>();
                AssetDatabase.CreateAsset(profile, BartProfilePath);
            }

            profile.characterId = CharacterId.Bart;
            profile.displayName = "Bart Simpson";
            profile.re4Counterpart = "Jack Krauser";
            profile.description = "Balanced Mercenaries loadout modeled on RE4 (2005) Krauser: Slingshot, Knife and Mutated Krusty Balloon.";
            profile.accentColor = new Color(1f, 0.45f, 0.14f, 1f);

            profile.maxHealth = 1050f;
            profile.walkSpeed = 3.00f;
            profile.backwardSpeed = 2.05f;
            profile.runSpeed = 5.75f;
            profile.turnSpeedDegrees = 175f;
            profile.quickTurnDuration = 0.24f;


            profile.startingWeapons = new List<WeaponLoadoutEntry>();
            if (slingshot != null)
            {
                profile.startingWeapons.Add(new WeaponLoadoutEntry
                {
                    weapon = slingshot,
                    startingMagazine = 10,
                    startingReserve = 25
                });
            }

            profile.knifeWeapon = knife;
            profile.startingFragGrenades = 0;
            profile.startingIncendiaryGrenades = 0;
            profile.startingFlashGrenades = 3;
            profile.startingFirstAidSprays = 1;
            profile.startingGreenHerbs = 0;

            profile.headStunMelee = new MeleeMoveData
            {
                displayName = "KNEE",
                moveType = MeleeMoveType.DoubleKick,
                animatorTrigger = "Knee",
                duration = 0.78f,
                impactTime = 0.30f,
                damage = 280f,
                aoeRadius = 3.4f,
                knockbackForce = 13f,
                instantKillNonBoss = false,
                bonusPoints = 250
            };

            profile.kneeStunMelee = new MeleeMoveData
            {
                displayName = "DOUBLE KICK",
                moveType = MeleeMoveType.DoubleKick,
                animatorTrigger = "DoubleKick",
                duration = 0.95f,
                impactTime = 0.38f,
                damage = 420f,
                aoeRadius = 4.1f,
                knockbackForce = 15f,
                instantKillNonBoss = false,
                bonusPoints = 350
            };

            profile.specialAbility = SpecialAbilityType.PlagaArmCharge;
            profile.specialDisplayName = "MUTATED KRUSTY BALLOON";
            profile.specialCooldown = 22f;
            profile.specialDamage = 2800f;
            profile.specialRadius = 4.8f;
            profile.specialDashDistance = 6.2f;
            if (krustyBalloonPrefab != null) profile.specialEffectPrefab = krustyBalloonPrefab;

            if (bartPrefab != null) profile.characterModelPrefab = bartPrefab;
            profile.animatorController = controller;
            profile.rightHandBoneName = "Wrist_R";
            profile.weaponGripLocalOffset = Vector3.zero;
            profile.weaponGripLocalEuler = new Vector3(26f, 180f, -90f);

            EditorUtility.SetDirty(profile);
            return profile;
        }


        private static void WireBartPrefab(
            Avatar bartAvatar,
            AnimatorController controller,
            CharacterProfile profile,
            GameObject bartmanSkinPrefab)
        {
            if (!File.Exists(BartPrefabPath))
            {
                Debug.LogWarning($"[BartCharacterSetup] Prefab not found at '{BartPrefabPath}'.");
                return;
            }

            GameObject footballSkin = AssetDatabase.LoadAssetAtPath<GameObject>(FootballSkinFbxPath);
            GameObject hugoSkin = AssetDatabase.LoadAssetAtPath<GameObject>(HugoSkinFbxPath);
            GameObject navySkin = AssetDatabase.LoadAssetAtPath<GameObject>(NavySkinFbxPath);
            GameObject ninjaSkin = AssetDatabase.LoadAssetAtPath<GameObject>(NinjaSkinFbxPath);
            GameObject tallSkin = AssetDatabase.LoadAssetAtPath<GameObject>(TallSkinFbxPath);

            var skinObjects = new List<GameObject>();
            var skinNames = new List<string>();
            if (bartmanSkinPrefab != null) { skinObjects.Add(bartmanSkinPrefab); skinNames.Add("Bartman"); }
            if (footballSkin != null) { skinObjects.Add(footballSkin); skinNames.Add("Bart (Football)"); }
            if (hugoSkin != null) { skinObjects.Add(hugoSkin); skinNames.Add("Hugo"); }
            if (navySkin != null) { skinObjects.Add(navySkin); skinNames.Add("Bart (Navy)"); }
            if (ninjaSkin != null) { skinObjects.Add(ninjaSkin); skinNames.Add("Bart (Ninja)"); }
            if (tallSkin != null) { skinObjects.Add(tallSkin); skinNames.Add("Bart (Tall)"); }

            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(BartPrefabPath);
            try
            {
                Animator anim = prefabRoot.GetComponent<Animator>();
                if (anim == null) anim = prefabRoot.AddComponent<Animator>();
                anim.avatar = bartAvatar;
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                CapsuleCollider capsule = prefabRoot.GetComponent<CapsuleCollider>();
                if (capsule == null)
                {
                    capsule = prefabRoot.AddComponent<CapsuleCollider>();
                    capsule.radius = 0.24f;
                    capsule.height = 1.24f;
                    capsule.center = new Vector3(0f, 0.62f, 0f);
                }

                global::Character charComp = prefabRoot.GetComponent<global::Character>();
                if (charComp == null) charComp = prefabRoot.AddComponent<global::Character>();

                SerializedObject so = new SerializedObject(charComp);
                SerializedProperty profProp = so.FindProperty("characterProfile");
                if (profProp != null) profProp.objectReferenceValue = profile;
                so.ApplyModifiedPropertiesWithoutUndo();

                charComp.defaultSkinName = "Bart";
                charComp.startingSkinIndex = 0;
                charComp.skinVariants = skinObjects.ToArray();
                charComp.skinDisplayNames = skinNames.ToArray();

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, BartPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        private static void WireActiveSceneRosterIfPresent(CharacterProfile bartProfile)
        {
            if (bartProfile == null) return;
            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid()) return;

            MercenariesGameManager gm = UnityEngine.Object.FindFirstObjectByType<MercenariesGameManager>();
            if (gm == null) return;

            if (gm.rosterProfiles == null) gm.rosterProfiles = new List<CharacterProfile>();
            if (!gm.rosterProfiles.Contains(bartProfile))
            {
                gm.rosterProfiles.Add(bartProfile);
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
