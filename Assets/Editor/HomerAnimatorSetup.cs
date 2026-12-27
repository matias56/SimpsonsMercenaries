#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using SimpsonsMercenaries.Data;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SimpsonsMercenaries.Editor
{
    /*  Herramienta de Editor para Configurar las skins y animaciones de Homero (contraparte de Leon Kennedy de RE4 2005) */
    [InitializeOnLoad]
    public static class HomerAnimatorSetup
    {
        private const string VictoryAutoWireKey = "SimpsonsMercenaries.HomerVictoryAutoWired_v1";
        private const string HomerFolder = "Assets/Characters/Homer";
        private const string HomerBaseFbxPath = HomerFolder + "/homer.fbx";
        private const string HomerVictoryFbxPath = HomerFolder + "/Homer Victory.fbx";
        private const string HomerPrefabPath = HomerFolder + "/homer.prefab";
        private const string HomerProfilePath = HomerFolder + "/Homer.asset";
        private const string HomerControllerPath = HomerFolder + "/Homer.controller";

        static HomerAnimatorSetup()
        {
            EditorApplication.update -= TryAutoWireVictoryClip;
            EditorApplication.update += TryAutoWireVictoryClip;
        }

        private static void TryAutoWireVictoryClip()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= TryAutoWireVictoryClip;

            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying) return;
            if (SessionState.GetBool(VictoryAutoWireKey, false)) return;

            if (AssetDatabase.LoadAssetAtPath<GameObject>(HomerVictoryFbxPath) == null) return;
            AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(HomerControllerPath);
            if (ctrl == null || ctrl.layers == null || ctrl.layers.Length == 0 || ctrl.layers[0].stateMachine == null) return;

            bool hasVictoryState = false;
            AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
            foreach (ChildAnimatorState st in sm.states)
            {
                if (st.state != null && st.state.name == "Victory" && st.state.motion != null)
                {
                    hasVictoryState = true;
                    break;
                }
            }

            bool hasVictoryParam = false;
            foreach (AnimatorControllerParameter p in ctrl.parameters)
            {
                if (p.name == "Victory")
                {
                    hasVictoryParam = true;
                    break;
                }
            }

            if (hasVictoryState && hasVictoryParam)
            {
                SessionState.SetBool(VictoryAutoWireKey, true);
                return;
            }

            SessionState.SetBool(VictoryAutoWireKey, true);
            Avatar homerAvatar = ConfigureBaseHomerAvatar();
            if (homerAvatar == null) return;

            AnimationClip victoryClip = ConfigureClip(HomerVictoryFbxPath, "Victory", false, homerAvatar, lockRoot: true);
            if (victoryClip == null) return;

            if (!hasVictoryParam)
            {
                ctrl.AddParameter("Victory", AnimatorControllerParameterType.Trigger);
            }

            AnimatorState victoryState = null;
            foreach (ChildAnimatorState st in sm.states)
            {
                if (st.state != null && st.state.name == "Victory")
                {
                    victoryState = st.state;
                    break;
                }
            }
            if (victoryState == null)
            {
                victoryState = AddState(sm, "Victory", victoryClip, new Vector3(30, 580, 0));
            }
            else
            {
                victoryState.motion = victoryClip;
            }

            bool hasAnyToVictory = false;
            foreach (AnimatorStateTransition tr in sm.anyStateTransitions)
            {
                if (tr.destinationState == victoryState)
                {
                    hasAnyToVictory = true;
                    break;
                }
            }
            if (!hasAnyToVictory)
            {
                AddAnyTransition(sm, victoryState, 0.10f, false, (AnimatorConditionMode.If, 0f, "Victory"));
            }

            EditorUtility.SetDirty(sm);
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            Debug.Log("[HomerAnimatorSetup] Auto-wired 'Homer Victory.fbx' into 'Assets/Characters/Homer/Homer.controller' (Victory state & trigger).");
        }

        private readonly struct ClipSpec
        {
            public readonly string fileName;
            public readonly string clipName;
            public readonly bool loop;

            public ClipSpec(string fileName, string clipName, bool loop)
            {
                this.fileName = fileName;
                this.clipName = clipName;
                this.loop = loop;
            }
        }

        private static readonly ClipSpec[] AllHomerClips =
        {
            new ClipSpec("Homer Pistol Idle.fbx",         "Pistol Idle",         true),
            new ClipSpec("Homer Pistol Walk.fbx",         "Pistol Walk",         true),
            new ClipSpec("Homer Pistol Run.fbx",          "Pistol Run",          true),
            new ClipSpec("Homer Aim Pistol.fbx",          "Pistol Aim",          true),
            new ClipSpec("Homer Rifle Idle.fbx",          "Rifle Idle",          true),
            new ClipSpec("Homer Rifle Walk.fbx",          "Rifle Walk",          true),
            new ClipSpec("Homer Rifle Run.fbx",           "Rifle Run",           true),
            new ClipSpec("Homer Aim Rifle.fbx",           "Rifle Aim",           true),
            new ClipSpec("Homer Knife Idle.fbx",          "Knife Idle",          true),
            new ClipSpec("Homer Stunned.fbx",             "Stunned",             false),
            new ClipSpec("Homer Shooting Pistol.fbx",     "Shooting Pistol",     false),
            new ClipSpec("Homer Shooting Rifle.fbx",      "Shooting Rifle",      false),
            new ClipSpec("Homer Stabbing.fbx",            "Stabbing",            false),
            new ClipSpec("Homer Kick.fbx",                "Kick",                false),
            new ClipSpec("Homer Grab And Slam.fbx",       "Grab And Slam",       false),
            new ClipSpec("Homer Throw Grenade.fbx",       "Throw",               false),
            new ClipSpec("Homer Hit Reaction Pistol.fbx", "Hit Reaction Pistol", false),
            new ClipSpec("Homer Hit Reaction Rifle.fbx",  "Hit Reaction Rifle",  false),
            new ClipSpec("Homer Dying.fbx",               "Dying",               false),
            new ClipSpec("Homer Getting Up.fbx",          "Getting Up",          false),
            new ClipSpec("Homer Victory.fbx",             "Victory",             false),
        };

        [MenuItem("Simpsons Mercenaries/Setup All Homer Animations (21 Clips)", priority = 10)]
        public static void SetupAllHomerAnimations()
        {
            try
            {
                EditorUtility.DisplayProgressBar("Homer Animations Setup", "Configuring homer.fbx Avatar...", 0.1f);
                Avatar homerAvatar = ConfigureBaseHomerAvatar();
                if (homerAvatar == null)
                {
                    Debug.LogError($"[HomerAnimatorSetup] Failed to generate/load Avatar from '{HomerBaseFbxPath}'.");
                    return;
                }

                var clips = new Dictionary<string, AnimationClip>();
                for (int i = 0; i < AllHomerClips.Length; i++)
                {
                    ClipSpec spec = AllHomerClips[i];
                    float progress = 0.15f + 0.55f * ((float)i / AllHomerClips.Length);
                    EditorUtility.DisplayProgressBar("Homer Animations Setup", $"Configuring {spec.fileName}...", progress);

                    string fbxPath = $"{HomerFolder}/{spec.fileName}";
                    AnimationClip clip = ConfigureClip(fbxPath, spec.clipName, spec.loop, homerAvatar, lockRoot: spec.clipName == "Victory");
                    if (clip != null)
                    {
                        clips[spec.clipName] = clip;
                    }
                    else
                    {
                        Debug.LogWarning($"[HomerAnimatorSetup] Missing AnimationClip in '{fbxPath}'.");
                    }
                }

                EditorUtility.DisplayProgressBar("Homer Animations Setup", "Building Homer.controller (20 states)...", 0.75f);
                AnimatorController controller = BuildHomerController(clips);

                EditorUtility.DisplayProgressBar("Homer Animations Setup", "Wiring Homer.asset and homer.prefab...", 0.90f);
                WireCharacterProfile(controller);
                WireHomerPrefab(homerAvatar, controller);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                Selection.activeObject = controller;
                EditorGUIUtility.PingObject(controller);

                Debug.Log(
                    $"[HomerAnimatorSetup] Configured {clips.Count}/{AllHomerClips.Length} Homer clips, " +
                    $"built '{HomerControllerPath}', and wired '{HomerProfilePath}' and '{HomerPrefabPath}'.");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private static Avatar ConfigureBaseHomerAvatar()
        {
            var baseImporter = AssetImporter.GetAtPath(HomerBaseFbxPath) as ModelImporter;
            if (baseImporter == null)
            {
                Debug.LogError($"[HomerAnimatorSetup] ModelImporter not found at '{HomerBaseFbxPath}'.");
                return null;
            }

            bool dirty = false;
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

            return LoadFirstAssetOfType<Avatar>(HomerBaseFbxPath);
        }

        private static AnimationClip ConfigureClip(string fbxPath, string clipName, bool shouldLoop, Avatar sourceAvatar, bool lockRoot = false)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[HomerAnimatorSetup] ModelImporter not found at '{fbxPath}'.");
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

        private static AnimatorController BuildHomerController(Dictionary<string, AnimationClip> clips)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(HomerControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(HomerControllerPath);
            }
            else
            {
                while (controller.layers.Length > 1)
                {
                    controller.RemoveLayer(controller.layers.Length - 1);
                }

                AnimatorStateMachine existingSm = controller.layers[0].stateMachine;
                foreach (AnimatorStateTransition tr in existingSm.anyStateTransitions) existingSm.RemoveAnyStateTransition(tr);
                foreach (ChildAnimatorState st in existingSm.states) existingSm.RemoveState(st.state);
                foreach (ChildAnimatorStateMachine sub in existingSm.stateMachines) existingSm.RemoveStateMachine(sub.stateMachine);

                while (controller.parameters.Length > 0)
                {
                    controller.RemoveParameter(controller.parameters.Length - 1);
                }
            }

            // Full MercenaryAnimatorBridge parameter contract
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

            AnimatorState knifeIdle = AddState(sm, "Knife Idle", GetClip(clips, "Knife Idle"), new Vector3(300, 350, 0));
            AnimatorState stabbing = AddState(sm, "Stabbing", GetClip(clips, "Stabbing"), new Vector3(560, 350, 0));
            stabbing.speed = 2.4f;

            AnimatorState shootPistol = AddState(sm, "Shooting Pistol", GetClip(clips, "Shooting Pistol"), new Vector3(300, -210, 0));
            AnimatorState shootRifle = AddState(sm, "Shooting Rifle", GetClip(clips, "Shooting Rifle"), new Vector3(560, -210, 0));
            AnimatorState kick = AddState(sm, "Kick", GetClip(clips, "Kick"), new Vector3(820, -210, 0));
            AnimatorState grabSlam = AddState(sm, "Grab And Slam", GetClip(clips, "Grab And Slam"), new Vector3(1080, -210, 0));
            AnimatorState throwGrenade = AddState(sm, "Throw Grenade", GetClip(clips, "Throw"), new Vector3(1340, -210, 0));

            AnimatorState hitPistol = AddState(sm, "Hit Reaction Pistol", GetClip(clips, "Hit Reaction Pistol"), new Vector3(30, 260, 0));
            AnimatorState hitRifle = AddState(sm, "Hit Reaction Rifle", GetClip(clips, "Hit Reaction Rifle"), new Vector3(30, 340, 0));
            AnimatorState stunned = AddState(sm, "Stunned", GetClip(clips, "Stunned"), new Vector3(30, 420, 0));
            stunned.speed = 1.15f;
            AnimatorState dying = AddState(sm, "Dying", GetClip(clips, "Dying"), new Vector3(30, 500, 0));
            AnimatorState victory = AddState(sm, "Victory", GetClip(clips, "Victory"), new Vector3(30, 580, 0));
            AnimatorState gettingUp = AddState(sm, "Getting Up", GetClip(clips, "Getting Up"), new Vector3(300, 500, 0));
            gettingUp.speed = 1.25f;

            sm.defaultState = pistolIdle;

            // Pistol locomotion (WeaponStyle == 0)
            AddLocomotionTransition(pistolIdle, pistolAim, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(pistolIdle, pistolRun, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.If, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(pistolIdle, pistolWalk, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.IfNot, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(pistolIdle, rifleIdle, 0.12f, (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(pistolIdle, knifeIdle, 0.08f, (AnimatorConditionMode.Equals, 2f, "WeaponStyle"));

            AddLocomotionTransition(pistolWalk, pistolAim, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(pistolWalk, pistolIdle, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.Less, 0.08f, "MoveSpeed"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(pistolWalk, pistolRun, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.If, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(pistolWalk, rifleWalk, 0.12f, (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(pistolWalk, knifeIdle, 0.08f, (AnimatorConditionMode.Equals, 2f, "WeaponStyle"));

            AddLocomotionTransition(pistolRun, pistolAim, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(pistolRun, pistolIdle, 0.15f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.Less, 0.08f, "MoveSpeed"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(pistolRun, pistolWalk, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.IfNot, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.08f, "MoveSpeed"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(pistolRun, rifleRun, 0.12f, (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(pistolRun, knifeIdle, 0.08f, (AnimatorConditionMode.Equals, 2f, "WeaponStyle"));

            AddLocomotionTransition(pistolAim, rifleAim, 0.10f, (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(pistolAim, knifeIdle, 0.08f, (AnimatorConditionMode.Equals, 2f, "WeaponStyle"));
            AddLocomotionTransition(pistolAim, pistolRun, 0.10f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.If, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(pistolAim, pistolWalk, 0.10f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.IfNot, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(pistolAim, pistolIdle, 0.10f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"));

            // Rifle locomotion (WeaponStyle == 1)
            AddLocomotionTransition(rifleIdle, rifleAim, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(rifleIdle, rifleRun, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.If, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(rifleIdle, rifleWalk, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.IfNot, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(rifleIdle, pistolIdle, 0.12f, (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(rifleIdle, knifeIdle, 0.08f, (AnimatorConditionMode.Equals, 2f, "WeaponStyle"));

            AddLocomotionTransition(rifleWalk, rifleAim, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(rifleWalk, rifleIdle, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.Less, 0.08f, "MoveSpeed"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(rifleWalk, rifleRun, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.If, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(rifleWalk, pistolWalk, 0.12f, (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(rifleWalk, knifeIdle, 0.08f, (AnimatorConditionMode.Equals, 2f, "WeaponStyle"));

            AddLocomotionTransition(rifleRun, rifleAim, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(rifleRun, rifleIdle, 0.15f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.Less, 0.08f, "MoveSpeed"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(rifleRun, rifleWalk, 0.12f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.IfNot, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.08f, "MoveSpeed"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(rifleRun, pistolRun, 0.12f, (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(rifleRun, knifeIdle, 0.08f, (AnimatorConditionMode.Equals, 2f, "WeaponStyle"));

            AddLocomotionTransition(rifleAim, pistolAim, 0.10f, (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(rifleAim, knifeIdle, 0.08f, (AnimatorConditionMode.Equals, 2f, "WeaponStyle"));
            AddLocomotionTransition(rifleAim, rifleRun, 0.10f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.If, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(rifleAim, rifleWalk, 0.10f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"), (AnimatorConditionMode.IfNot, 0f, "IsRunning"), (AnimatorConditionMode.Greater, 0.12f, "MoveSpeed"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddLocomotionTransition(rifleAim, rifleIdle, 0.10f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"));

            // Knife stance (WeaponStyle == 2)
            AddLocomotionTransition(knifeIdle, pistolAim, 0.08f, (AnimatorConditionMode.Equals, 0f, "WeaponStyle"), (AnimatorConditionMode.If, 0f, "IsAiming"));
            AddLocomotionTransition(knifeIdle, pistolIdle, 0.10f, (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddLocomotionTransition(knifeIdle, rifleAim, 0.08f, (AnimatorConditionMode.Equals, 1f, "WeaponStyle"), (AnimatorConditionMode.If, 0f, "IsAiming"));
            AddLocomotionTransition(knifeIdle, rifleIdle, 0.10f, (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));

            // AnyState transitions (highest priority first)
            AddAnyTransition(sm, dying, 0.08f, false, (AnimatorConditionMode.If, 0f, "Die"));
            AddAnyTransition(sm, victory, 0.10f, false, (AnimatorConditionMode.If, 0f, "Victory"));
            AddAnyTransition(sm, gettingUp, 0.08f, false, (AnimatorConditionMode.If, 0f, "GetUp"));
            AddAnyTransition(sm, stunned, 0.08f, false, (AnimatorConditionMode.If, 0f, "Stunned"));
            AddAnyTransition(sm, hitPistol, 0.05f, false, (AnimatorConditionMode.If, 0f, "Hit"), (AnimatorConditionMode.NotEqual, 1f, "WeaponStyle"));
            AddAnyTransition(sm, hitRifle, 0.05f, false, (AnimatorConditionMode.If, 0f, "Hit"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddAnyTransition(sm, kick, 0.06f, false, (AnimatorConditionMode.If, 0f, "Kick"));
            AddAnyTransition(sm, grabSlam, 0.06f, false, (AnimatorConditionMode.If, 0f, "GrabSlam"));
            AddAnyTransition(sm, throwGrenade, 0.06f, false, (AnimatorConditionMode.If, 0f, "Throw"));
            AddAnyTransition(sm, stabbing, 0.04f, true, (AnimatorConditionMode.If, 0f, "Stab"));
            AddAnyTransition(sm, shootPistol, 0.04f, true, (AnimatorConditionMode.If, 0f, "Fire"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddAnyTransition(sm, shootRifle, 0.04f, true, (AnimatorConditionMode.If, 0f, "Fire"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));

            // Exit transitions from action / reaction / stun / death / recovery
            AddExitTransition(shootPistol, pistolAim, 0.72f, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"));
            AddExitTransition(shootPistol, pistolIdle, 0.85f, 0.10f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"));

            AddExitTransition(shootRifle, rifleAim, 0.72f, 0.08f, (AnimatorConditionMode.If, 0f, "IsAiming"));
            AddExitTransition(shootRifle, rifleIdle, 0.85f, 0.10f, (AnimatorConditionMode.IfNot, 0f, "IsAiming"));

            AddExitTransition(stabbing, knifeIdle, 0.76f, 0.08f, (AnimatorConditionMode.Equals, 2f, "WeaponStyle"));
            AddExitTransition(stabbing, rifleIdle, 0.76f, 0.10f, (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddExitTransition(stabbing, pistolIdle, 0.76f, 0.10f);

            AddExitTransition(kick, rifleIdle, 0.88f, 0.12f, (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddExitTransition(kick, pistolIdle, 0.88f, 0.12f);

            AddExitTransition(grabSlam, rifleIdle, 0.88f, 0.12f, (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddExitTransition(grabSlam, pistolIdle, 0.88f, 0.12f);

            AddExitTransition(throwGrenade, rifleAim, 0.80f, 0.10f, (AnimatorConditionMode.If, 0f, "IsAiming"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddExitTransition(throwGrenade, pistolAim, 0.80f, 0.10f, (AnimatorConditionMode.If, 0f, "IsAiming"), (AnimatorConditionMode.Equals, 0f, "WeaponStyle"));
            AddExitTransition(throwGrenade, knifeIdle, 0.80f, 0.10f, (AnimatorConditionMode.Equals, 2f, "WeaponStyle"));
            AddExitTransition(throwGrenade, rifleIdle, 0.80f, 0.10f, (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddExitTransition(throwGrenade, pistolIdle, 0.80f, 0.10f);

            AddDirectTransition(hitPistol, stunned, 0.08f, (AnimatorConditionMode.If, 0f, "Stunned"));
            AddExitTransition(hitPistol, knifeIdle, 0.85f, 0.10f, (AnimatorConditionMode.Equals, 2f, "WeaponStyle"));
            AddExitTransition(hitPistol, pistolIdle, 0.85f, 0.10f);

            AddDirectTransition(hitRifle, stunned, 0.08f, (AnimatorConditionMode.If, 0f, "Stunned"));
            AddExitTransition(hitRifle, rifleIdle, 0.85f, 0.10f);

            AddDirectTransition(stunned, gettingUp, 0.14f, (AnimatorConditionMode.If, 0f, "GetUp"));
            AddDirectTransition(stunned, rifleIdle, 0.12f, (AnimatorConditionMode.IfNot, 0f, "Stunned"), (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddDirectTransition(stunned, knifeIdle, 0.12f, (AnimatorConditionMode.IfNot, 0f, "Stunned"), (AnimatorConditionMode.Equals, 2f, "WeaponStyle"));
            AddDirectTransition(stunned, pistolIdle, 0.12f, (AnimatorConditionMode.IfNot, 0f, "Stunned"));

            AddDirectTransition(dying, gettingUp, 0.10f, (AnimatorConditionMode.If, 0f, "GetUp"));

            AddExitTransition(gettingUp, rifleIdle, 0.90f, 0.12f, (AnimatorConditionMode.Equals, 1f, "WeaponStyle"));
            AddExitTransition(gettingUp, pistolIdle, 0.90f, 0.12f);

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void WireCharacterProfile(AnimatorController controller)
        {
            var profile = AssetDatabase.LoadAssetAtPath<CharacterProfile>(HomerProfilePath);
            if (profile == null)
            {
                Debug.LogWarning($"[HomerAnimatorSetup] CharacterProfile not found at '{HomerProfilePath}'.");
                return;
            }

            profile.animatorController = controller;
            EditorUtility.SetDirty(profile);
        }

        private static void WireHomerPrefab(Avatar homerAvatar, AnimatorController controller)
        {
            if (!File.Exists(HomerPrefabPath))
            {
                Debug.LogWarning($"[HomerAnimatorSetup] Prefab not found at '{HomerPrefabPath}'.");
                return;
            }

            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(HomerPrefabPath);
            try
            {
                Animator anim = prefabRoot.GetComponent<Animator>();
                if (anim == null) anim = prefabRoot.AddComponent<Animator>();

                anim.avatar = homerAvatar;
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, HomerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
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

        private static T LoadFirstAssetOfType<T>(string path) where T : Object
        {
            Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] is T typed) return typed;
            }
            return null;
        }

        private static AnimationClip LoadFirstAnimationClip(string path)
        {
            Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] is AnimationClip clip && !clip.name.StartsWith("__preview__")) return clip;
            }
            return null;
        }
    }
}
#endif
