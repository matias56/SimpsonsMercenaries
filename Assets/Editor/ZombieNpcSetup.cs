#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using SimpsonsMercenaries.Core;
using SimpsonsMercenaries.Data;
using SimpsonsMercenaries.Enemies;
using SimpsonsMercenaries.Player;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace SimpsonsMercenaries.Editor
{
    /* Configura automáticamente los NPCs enemigos tales como los zombies y Flanders con sus skins y stats */
    [InitializeOnLoad]
    public static class ZombieNpcSetup
    {
        private const string AutoBakeSessionKey = "SimpsonsMercenaries.ZombieSkinsAutoBaked_v2";
        private const string ZombiesFolder = "Assets/NPCs/Zombies";
        private const string MaterialsFolder = ZombiesFolder + "/Materials";
        private const string MeshesFolder = ZombiesFolder + "/Meshes";

        static ZombieNpcSetup()
        {
            EditorApplication.delayCall += AutoBakeZombieSkinsIfNeeded;
        }

        private static void AutoBakeZombieSkinsIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }

            if (SessionState.GetBool(AutoBakeSessionKey, false)) return;

            GameObject zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (zombiePrefab == null) return;

            ZombieSkinController skinCtrl = zombiePrefab.GetComponent<ZombieSkinController>();
            bool needsBake = skinCtrl == null ||
                             skinCtrl.skinVariants == null ||
                             skinCtrl.skinVariants.Count < AllZombieSkins.Length;

            if (!needsBake)
            {
                for (int i = 0; i < skinCtrl.skinVariants.Count; i++)
                {
                    ZombieSkinVariant v = skinCtrl.skinVariants[i];
                    if (v == null || v.skinnedMesh == null || v.skinnedMesh.bindposeCount == 0)
                    {
                        needsBake = true;
                        break;
                    }

                    Vector3 size = v.skinnedMesh.bounds.size;
                    if (size.y < 0.8f || size.y > 4.0f || size.y < size.z)
                    {
                        needsBake = true;
                        break;
                    }
                }
            }

            if (!needsBake)
            {
                SessionState.SetBool(AutoBakeSessionKey, true);
                return;
            }

            SessionState.SetBool(AutoBakeSessionKey, true);
            Debug.Log("[ZombieNpcSetup] Detected unrigged or misaligned zombie skin variants on Zombie.prefab. Auto-baking Zombie 1-5 onto Mixamo rig...");
            BakeZombieSkinsInternal(showProgressBar: false);
        }

        private const string BaseTPoseFbxPath = ZombiesFolder + "/Zombie T-Pose.fbx";
        private const string BaseIdleFbxPath = ZombiesFolder + "/Zombie Idle.fbx";
        private const string ControllerPath = ZombiesFolder + "/Zombie.controller";
        private const string ArchetypePath = ZombiesFolder + "/Zombie_Standard.asset";
        private const string PrefabPath = ZombiesFolder + "/Zombie.prefab";

        private static string ResolveBaseRigFbxPath()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(BaseTPoseFbxPath) != null)
            {
                return BaseTPoseFbxPath;
            }
            return BaseIdleFbxPath;
        }

        private static string ResolveAvatarSourceFbxPath()
        {
            var idleImp = AssetImporter.GetAtPath(BaseIdleFbxPath) as ModelImporter;
            if (idleImp != null && idleImp.avatarSetup == ModelImporterAvatarSetup.CreateFromThisModel)
            {
                return BaseIdleFbxPath;
            }
            if (AssetDatabase.LoadAssetAtPath<GameObject>(BaseTPoseFbxPath) != null)
            {
                return BaseTPoseFbxPath;
            }
            return BaseIdleFbxPath;
        }

        private const string SwatchesTexPath = ZombiesFolder + "/char_swatches.bmp.png";
        private const string EyeballTexPath = ZombiesFolder + "/eyeball.bmp.0.png";
        private const string DressTexPath = ZombiesFolder + "/zombie5_dress.bmp.png";

        private readonly struct ClipSpec
        {
            public readonly string fileName;
            public readonly string clipName;
            public readonly bool loop;
            public readonly bool lockVerticalY;

            public ClipSpec(string fileName, string clipName, bool loop, bool lockVerticalY)
            {
                this.fileName = fileName;
                this.clipName = clipName;
                this.loop = loop;
                this.lockVerticalY = lockVerticalY;
            }
        }

        private readonly struct SkinSpec
        {
            public readonly string fbxFileName;
            public readonly string assetId;
            public readonly string displayName;

            public SkinSpec(string fbxFileName, string assetId, string displayName)
            {
                this.fbxFileName = fbxFileName;
                this.assetId = assetId;
                this.displayName = displayName;
            }
        }

        private static readonly ClipSpec[] AllZombieClips =
        {
            new ClipSpec("Zombie Idle.fbx",          "Idle",          true,  true),
            new ClipSpec("Zombie Walk.fbx",          "Walk",          true,  true),
            new ClipSpec("Zombie Punching.fbx",      "Punching",      false, true),
            new ClipSpec("Zombie Reaction Hit.fbx",  "Reaction Hit",  false, true),
            new ClipSpec("Zombie Dizzy.fbx",         "Dizzy",         true,  true),
            new ClipSpec("Zombie Kneeling.fbx",      "Kneeling",      true,  false),
            new ClipSpec("Zombie Stunned.fbx",       "Stunned",       false, false),
            new ClipSpec("Zombie Fall.fbx",          "Fall",          false, false),
            new ClipSpec("Zombie Stand Up.fbx",      "Stand Up",      false, false),
            new ClipSpec("Zombie Stand Up Back.fbx", "Stand Up Back", false, false),
            new ClipSpec("Zombie Dying.fbx",         "Dying",         false, false),
            new ClipSpec("Zombie Dying 2.fbx",       "Dying 2",       false, false),
        };

        private static readonly SkinSpec[] AllZombieSkins =
        {
            new SkinSpec("Zombie.fbx",   "zfem1",  "Zombie Female 1"),
            new SkinSpec("Zombie 2.fbx", "zfem5",  "Zombie Female 5 (Dress)"),
            new SkinSpec("Zombie 3.fbx", "zmale1", "Zombie Male 1"),
            new SkinSpec("Zombie 4.fbx", "zmale3", "Zombie Male 3"),
            new SkinSpec("Zombie 5.fbx", "zmale4", "Zombie Male 4 (Heavy)"),
        };

        [MenuItem("Simpsons Mercenaries/Setup Zombie NPC Prefab, Skins & Animations", priority = 11)]
        public static void SetupZombieNpc()
        {
            try
            {
                EnsureFolder(MaterialsFolder);
                EnsureFolder(MeshesFolder);

                string baseRigPath = ResolveBaseRigFbxPath();
                string avatarSourcePath = ResolveAvatarSourceFbxPath();
                EditorUtility.DisplayProgressBar("Zombie NPC Setup", $"Configuring {System.IO.Path.GetFileName(avatarSourcePath)} Avatar...", 0.08f);
                Avatar zombieAvatar = ConfigureBaseRigImporter(avatarSourcePath);
                if (zombieAvatar == null)
                {
                    Debug.LogError($"[ZombieNpcSetup] Failed to generate/load Avatar from '{avatarSourcePath}'.");
                    return;
                }
                if (!string.Equals(baseRigPath, avatarSourcePath, StringComparison.OrdinalIgnoreCase))
                {
                    EnsureSkinFbxReadable(baseRigPath);
                }

                var clips = new Dictionary<string, AnimationClip>();
                for (int i = 0; i < AllZombieClips.Length; i++)
                {
                    ClipSpec spec = AllZombieClips[i];
                    string clipFbxPath = $"{ZombiesFolder}/{spec.fileName}";
                    EditorUtility.DisplayProgressBar("Zombie NPC Setup", $"Configuring {spec.fileName}...", 0.12f + 0.30f * ((float)i / AllZombieClips.Length));
                    bool isAvatarSource = string.Equals(clipFbxPath, avatarSourcePath, StringComparison.OrdinalIgnoreCase);
                    AnimationClip clip = ConfigureClipImporter(clipFbxPath, spec, zombieAvatar, isAvatarSource);
                    if (clip != null)
                    {
                        clips[spec.clipName] = clip;
                    }
                    else
                    {
                        Debug.LogWarning($"[ZombieNpcSetup] Missing AnimationClip in '{spec.fileName}'.");
                    }
                }

                EditorUtility.DisplayProgressBar("Zombie NPC Setup", "Creating Zombie URP materials...", 0.48f);
                Material matSwatches = CreateOrUpdateMaterial($"{MaterialsFolder}/Mat_Zombie_Swatches.mat", SwatchesTexPath, alphaClip: false, smoothness: 0.14f);
                Material matEyeball = CreateOrUpdateMaterial($"{MaterialsFolder}/Mat_Zombie_Eyeball.mat", EyeballTexPath, alphaClip: false, smoothness: 0.45f);
                Material matDress = CreateOrUpdateMaterial($"{MaterialsFolder}/Mat_Zombie_Dress.mat", DressTexPath, alphaClip: true, smoothness: 0.12f);

                EditorUtility.DisplayProgressBar("Zombie NPC Setup", "Transferring Mixamo rig weights to all 5 zombie FBX skins...", 0.56f);
                List<ZombieSkinVariant> skinVariants = BakeAllZombieSkins(baseRigPath, matSwatches, matEyeball, matDress);

                EditorUtility.DisplayProgressBar("Zombie NPC Setup", "Building Zombie.controller (12 states)...", 0.78f);
                AnimatorController controller = BuildZombieController(clips);

                EditorUtility.DisplayProgressBar("Zombie NPC Setup", "Updating Zombie_Standard.asset and Zombie.prefab...", 0.88f);
                EnemyArchetypeData archetype = CreateOrUpdateArchetype();
                GameObject zombiePrefab = UpdateOrCreateZombiePrefab(baseRigPath, zombieAvatar, controller, archetype, skinVariants);

                if (archetype != null && zombiePrefab != null)
                {
                    archetype.customModelPrefab = zombiePrefab;
                    EditorUtility.SetDirty(archetype);
                }

                WireActiveSceneSpawnerIfPresent(zombiePrefab, archetype);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                if (zombiePrefab != null)
                {
                    Selection.activeObject = zombiePrefab;
                    EditorGUIUtility.PingObject(zombiePrefab);
                }

                Debug.Log(
                    $"[ZombieNpcSetup] Done! Configured {clips.Count}/{AllZombieClips.Length} animations, " +
                    $"baked {skinVariants.Count}/{AllZombieSkins.Length} skinned zombie variants, " +
                    $"and updated '{ControllerPath}', '{ArchetypePath}', and '{PrefabPath}'.");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        [MenuItem("Simpsons Mercenaries/Bake Zombie Skins (Zombie 1-5) onto Zombie Prefab", priority = 12)]
        public static void BakeZombieSkinsOnly()
        {
            BakeZombieSkinsInternal(showProgressBar: true);
        }

        private static void BakeZombieSkinsInternal(bool showProgressBar)
        {
            try
            {
                EnsureFolder(MaterialsFolder);
                EnsureFolder(MeshesFolder);

                string baseRigPath = ResolveBaseRigFbxPath();
                if (showProgressBar)
                {
                    EditorUtility.DisplayProgressBar("Bake Zombie Skins", $"Ensuring {System.IO.Path.GetFileName(baseRigPath)} is readable...", 0.12f);
                }
                EnsureSkinFbxReadable(baseRigPath);

                if (showProgressBar)
                {
                    EditorUtility.DisplayProgressBar("Bake Zombie Skins", "Creating Zombie URP materials...", 0.25f);
                }
                Material matSwatches = CreateOrUpdateMaterial($"{MaterialsFolder}/Mat_Zombie_Swatches.mat", SwatchesTexPath, alphaClip: false, smoothness: 0.14f);
                Material matEyeball = CreateOrUpdateMaterial($"{MaterialsFolder}/Mat_Zombie_Eyeball.mat", EyeballTexPath, alphaClip: false, smoothness: 0.45f);
                Material matDress = CreateOrUpdateMaterial($"{MaterialsFolder}/Mat_Zombie_Dress.mat", DressTexPath, alphaClip: true, smoothness: 0.12f);

                if (showProgressBar)
                {
                    EditorUtility.DisplayProgressBar("Bake Zombie Skins", "Transferring Mixamo rig weights to Zombie 1-5...", 0.45f);
                }
                List<ZombieSkinVariant> skinVariants = BakeAllZombieSkins(baseRigPath, matSwatches, matEyeball, matDress);

                if (showProgressBar)
                {
                    EditorUtility.DisplayProgressBar("Bake Zombie Skins", "Assigning skins to Zombie.prefab...", 0.85f);
                }
                if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
                {
                    GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
                    try
                    {
                        SkinnedMeshRenderer smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
                        if (smr != null)
                        {
                            smr.localBounds = new Bounds(new Vector3(0f, 0.95f, 0f), new Vector3(2.8f, 2.5f, 2.8f));
                        }

                        ZombieSkinController skinCtrl = root.GetComponent<ZombieSkinController>() ?? root.AddComponent<ZombieSkinController>();
                        skinCtrl.targetRenderer = smr;
                        skinCtrl.visualScaleTarget = root.transform;
                        skinCtrl.randomizeOnSpawn = true;
                        skinCtrl.defaultSkinIndex = 0;
                        skinCtrl.skinVariants = skinVariants;
                        if (skinVariants.Count > 0)
                        {
                            skinCtrl.ApplySkin(0, notify: false);
                        }

                        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                    }
                    finally
                    {
                        PrefabUtility.UnloadPrefabContents(root);
                    }
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log($"[ZombieNpcSetup] Baked {skinVariants.Count}/{AllZombieSkins.Length} skinned zombie variants onto '{PrefabPath}'.");
            }
            finally
            {
                if (showProgressBar)
                {
                    EditorUtility.ClearProgressBar();
                }
            }
        }

        [MenuItem("Simpsons Mercenaries/Spawn Test Zombie In Scene", priority = 13)]
        public static void SpawnTestZombieInScene()
        {
            GameObject zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (zombiePrefab == null)
            {
                SetupZombieNpc();
                zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                if (zombiePrefab == null) return;
            }

            Vector3 spawnPos = Vector3.zero;
            Quaternion spawnRot = Quaternion.identity;

            RE4PlayerController player = UnityEngine.Object.FindFirstObjectByType<RE4PlayerController>();
            if (player != null)
            {
                spawnPos = player.transform.position + player.transform.forward * 6f;
                spawnRot = Quaternion.LookRotation(-player.transform.forward, Vector3.up);
            }
            else if (SceneView.lastActiveSceneView != null)
            {
                spawnPos = SceneView.lastActiveSceneView.pivot;
            }

            spawnPos = RaycastGround(spawnPos);
            GameObject instance = PrefabUtility.InstantiatePrefab(zombiePrefab) as GameObject;
            if (instance == null) return;

            Undo.RegisterCreatedObjectUndo(instance, "Spawn Test Zombie");
            instance.name = "Zombie_Test";
            instance.transform.position = spawnPos;
            instance.transform.rotation = spawnRot;

            Scene scene = SceneManager.GetActiveScene();
            if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);

            Selection.activeGameObject = instance;
            EditorGUIUtility.PingObject(instance);
            Debug.Log($"[ZombieNpcSetup] Spawned test Zombie at {spawnPos}. Press Play to test all animations and skins!");
        }


        private static Avatar ConfigureBaseRigImporter(string baseRigFbxPath)
        {
            var importer = AssetImporter.GetAtPath(baseRigFbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[ZombieNpcSetup] ModelImporter not found at '{baseRigFbxPath}'.");
                return null;
            }

            bool dirty = false;
            if (!importer.useFileScale)
            {
                importer.useFileScale = true;
                dirty = true;
            }
            if (!Mathf.Approximately(importer.globalScale, 1f))
            {
                importer.globalScale = 1f;
                dirty = true;
            }
            if (!importer.isReadable)
            {
                importer.isReadable = true;
                dirty = true;
            }
            if (importer.animationType != ModelImporterAnimationType.Generic)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                dirty = true;
            }
            if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }

            return LoadFirstAssetOfType<Avatar>(baseRigFbxPath);
        }

        private static AnimationClip ConfigureClipImporter(string fbxPath, ClipSpec spec, Avatar sourceAvatar, bool isBaseRig)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[ZombieNpcSetup] ModelImporter not found at '{fbxPath}'.");
                return null;
            }

            bool dirty = false;
            if (!importer.useFileScale)
            {
                importer.useFileScale = true;
                dirty = true;
            }
            if (!Mathf.Approximately(importer.globalScale, 1f))
            {
                importer.globalScale = 1f;
                dirty = true;
            }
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
            if (isBaseRig)
            {
                if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
                {
                    importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    dirty = true;
                }
            }
            else if (importer.avatarSetup != ModelImporterAvatarSetup.CopyFromOther || importer.sourceAvatar != sourceAvatar)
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
                    if (i == 0 && clipAnims[i].name != spec.clipName)
                    {
                        clipAnims[i].name = spec.clipName;
                        dirty = true;
                    }
                    if (clipAnims[i].loopTime != spec.loop)
                    {
                        clipAnims[i].loopTime = spec.loop;
                        dirty = true;
                    }
                    if (!clipAnims[i].lockRootRotation || !clipAnims[i].lockRootPositionXZ || clipAnims[i].lockRootHeightY != spec.lockVerticalY)
                    {
                        clipAnims[i].lockRootRotation = true;
                        clipAnims[i].lockRootPositionXZ = true;
                        clipAnims[i].lockRootHeightY = spec.lockVerticalY;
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

        private static void EnsureSkinFbxReadable(string fbxPath)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return;

            bool dirty = false;
            if (!importer.useFileScale)
            {
                importer.useFileScale = true;
                dirty = true;
            }
            if (!importer.isReadable)
            {
                importer.isReadable = true;
                dirty = true;
            }
            if (!Mathf.Approximately(importer.globalScale, 1f))
            {
                importer.globalScale = 1f;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }
        }


        private static Material CreateOrUpdateMaterial(string matPath, string texturePath, bool alphaClip, float smoothness)
        {
            if (alphaClip)
            {
                var texImporter = AssetImporter.GetAtPath(texturePath) as TextureImporter;
                if (texImporter != null && !texImporter.alphaIsTransparency)
                {
                    texImporter.alphaIsTransparency = true;
                    texImporter.SaveAndReimport();
                }
            }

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

            if (alphaClip)
            {
                if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
                if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.45f);
                if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // Double-sided dress
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetOverrideTag("RenderType", "TransparentCutout");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
            else
            {
                if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
                if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 2f);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.SetOverrideTag("RenderType", "Opaque");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }


        private static List<ZombieSkinVariant> BakeAllZombieSkins(string baseRigFbxPath, Material matSwatches, Material matEyeball, Material matDress)
        {
            var variants = new List<ZombieSkinVariant>();

            GameObject baseFbx = AssetDatabase.LoadAssetAtPath<GameObject>(baseRigFbxPath);
            if (baseFbx == null)
            {
                Debug.LogError($"[ZombieNpcSetup] Could not load '{baseRigFbxPath}'.");
                return variants;
            }

            SkinnedMeshRenderer refSmr = baseFbx.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (refSmr == null || refSmr.sharedMesh == null)
            {
                Debug.LogError($"[ZombieNpcSetup] No SkinnedMeshRenderer found inside '{baseRigFbxPath}'.");
                return variants;
            }

            Mesh refMesh = refSmr.sharedMesh;
            Vector3[] refVerts = refMesh.vertices;
            BoneWeight[] refWeights = refMesh.boneWeights;
            Matrix4x4[] refBindposes = refMesh.bindposes;

            if (refVerts == null || refVerts.Length == 0 || refWeights == null || refWeights.Length != refVerts.Length || refBindposes == null || refBindposes.Length == 0)
            {
                Debug.LogError("[ZombieNpcSetup] Reference Mixamo rig mesh lacks valid vertices/boneWeights/bindposes.");
                return variants;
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

            for (int i = 0; i < AllZombieSkins.Length; i++)
            {
                SkinSpec spec = AllZombieSkins[i];
                string fbxPath = $"{ZombiesFolder}/{spec.fbxFileName}";
                EnsureSkinFbxReadable(fbxPath);

                GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (fbxAsset == null)
                {
                    Debug.LogWarning($"[ZombieNpcSetup] Skipping missing zombie FBX skin '{fbxPath}'.");
                    continue;
                }

                Mesh srcMesh = null;
                Transform srcTransform = null;
                Renderer srcRenderer = null;

                MeshFilter srcFilter = fbxAsset.GetComponentInChildren<MeshFilter>(true);
                if (srcFilter != null && srcFilter.sharedMesh != null)
                {
                    srcMesh = srcFilter.sharedMesh;
                    srcTransform = srcFilter.transform;
                    srcRenderer = srcFilter.GetComponent<MeshRenderer>();
                }
                else
                {
                    SkinnedMeshRenderer srcSmr = fbxAsset.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    if (srcSmr != null && srcSmr.sharedMesh != null)
                    {
                        srcMesh = srcSmr.sharedMesh;
                        srcTransform = srcSmr.transform;
                        srcRenderer = srcSmr;
                    }
                }

                if (srcMesh == null || srcTransform == null)
                {
                    Debug.LogWarning($"[ZombieNpcSetup] No mesh found inside '{fbxPath}'.");
                    continue;
                }

                Matrix4x4 srcToRoot = ComputeAssetHierarchyMatrix(srcTransform);

                Mesh bakedMesh = CreateTransferredSkinnedMesh(
                    srcMesh,
                    srcToRoot,
                    refRootVerts,
                    refWeights,
                    uprightBindposes,
                    refRootBounds,
                    $"{MeshesFolder}/ZombieSkin_{spec.assetId}.asset",
                    $"ZombieSkin_{spec.assetId}");

                Material[] mappedMats = MapZombieMaterials(srcRenderer, bakedMesh.subMeshCount, matSwatches, matEyeball, matDress);

                variants.Add(new ZombieSkinVariant
                {
                    skinName = spec.displayName,
                    skinnedMesh = bakedMesh,
                    materials = mappedMats,
                    scaleMultiplier = Vector3.one
                });
            }

            return variants;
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
            Vector3[] srcRootVerts = new Vector3[srcVerts.Length];
            for (int i = 0; i < srcVerts.Length; i++)
            {
                srcRootVerts[i] = srcToRoot.MultiplyPoint3x4(srcVerts[i]);
            }

            Bounds srcRootBounds = ComputeBounds(srcRootVerts);

            float alignOffsetX = refRootBounds.center.x - srcRootBounds.center.x;
            float alignOffsetY = refRootBounds.min.y - srcRootBounds.min.y;
            float scaleRatioX = srcRootBounds.extents.x > 0.01f ? (refRootBounds.extents.x / srcRootBounds.extents.x) : 1f;
            float scaleRatioY = srcRootBounds.size.y > 0.01f ? (refRootBounds.size.y / srcRootBounds.size.y) : 1f;

            Vector3[] bakedUprightVerts = new Vector3[srcVerts.Length];
            BoneWeight[] transferredWeights = new BoneWeight[srcVerts.Length];

            const int kNearest = 6;
            int[] bestIdx = new int[kNearest];
            float[] bestDistSq = new float[kNearest];
            var boneAccum = new Dictionary<int, float>(12);

            for (int v = 0; v < srcRootVerts.Length; v++)
            {
                Vector3 rawRoot = srcRootVerts[v];
                Vector3 alignedRoot = new Vector3(rawRoot.x + alignOffsetX, rawRoot.y + alignOffsetY, rawRoot.z);

                bakedUprightVerts[v] = alignedRoot;

                Vector3 query = new Vector3(
                    refRootBounds.center.x + (alignedRoot.x - refRootBounds.center.x) * scaleRatioX,
                    refRootBounds.min.y + (alignedRoot.y - refRootBounds.min.y) * scaleRatioY,
                    alignedRoot.z);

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
                    int ri = bestIdx[k];
                    if (ri < 0) continue;
                    float wFactor = 1f / (bestDistSq[k] + 0.0004f);
                    AccumulateBoneWeight(boneAccum, refWeights[ri], wFactor);
                }

                transferredWeights[v] = BuildNormalizedBoneWeight(boneAccum);
            }

            Matrix4x4 normalMat = Mathf.Abs(srcToRoot.determinant) > 1e-8f ? srcToRoot.inverse.transpose : srcToRoot;

            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(saveAssetPath);
            Mesh target = existing != null ? existing : new Mesh();
            target.Clear();
            target.name = meshName;
            target.vertices = bakedUprightVerts;

            if (srcMesh.normals != null && srcMesh.normals.Length == bakedUprightVerts.Length)
            {
                Vector3[] srcNormals = srcMesh.normals;
                Vector3[] bakedNormals = new Vector3[srcNormals.Length];
                for (int i = 0; i < srcNormals.Length; i++)
                {
                    bakedNormals[i] = normalMat.MultiplyVector(srcNormals[i]).normalized;
                }
                target.normals = bakedNormals;
            }
            if (srcMesh.tangents != null && srcMesh.tangents.Length == bakedUprightVerts.Length)
            {
                Vector4[] srcTangents = srcMesh.tangents;
                Vector4[] bakedTangents = new Vector4[srcTangents.Length];
                for (int i = 0; i < srcTangents.Length; i++)
                {
                    Vector3 t = srcToRoot.MultiplyVector(new Vector3(srcTangents[i].x, srcTangents[i].y, srcTangents[i].z)).normalized;
                    bakedTangents[i] = new Vector4(t.x, t.y, t.z, srcTangents[i].w);
                }
                target.tangents = bakedTangents;
            }
            if (srcMesh.uv != null && srcMesh.uv.Length == bakedUprightVerts.Length)
            {
                target.uv = srcMesh.uv;
            }

            target.subMeshCount = srcMesh.subMeshCount;
            for (int s = 0; s < srcMesh.subMeshCount; s++)
            {
                target.SetTriangles(srcMesh.GetTriangles(s), s);
            }

            target.boneWeights = transferredWeights;
            target.bindposes = uprightBindposes;
            if (target.normals == null || target.normals.Length == 0)
            {
                target.RecalculateNormals();
            }
            target.RecalculateBounds();

            if (existing == null)
            {
                AssetDatabase.CreateAsset(target, saveAssetPath);
            }
            else
            {
                EditorUtility.SetDirty(target);
            }

            return target;
        }

        private static void AccumulateBoneWeight(Dictionary<int, float> accum, BoneWeight bw, float factor)
        {
            AddBone(accum, bw.boneIndex0, bw.weight0 * factor);
            AddBone(accum, bw.boneIndex1, bw.weight1 * factor);
            AddBone(accum, bw.boneIndex2, bw.weight2 * factor);
            AddBone(accum, bw.boneIndex3, bw.weight3 * factor);
        }

        private static void AddBone(Dictionary<int, float> accum, int boneIndex, float weight)
        {
            if (weight <= 0.00001f) return;
            if (accum.TryGetValue(boneIndex, out float cur))
                accum[boneIndex] = cur + weight;
            else
                accum[boneIndex] = weight;
        }

        private static BoneWeight BuildNormalizedBoneWeight(Dictionary<int, float> accum)
        {
            var list = new List<KeyValuePair<int, float>>(accum);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));

            int count = Mathf.Min(4, list.Count);
            float total = 0f;
            for (int i = 0; i < count; i++) total += list[i].Value;

            var bw = new BoneWeight();
            if (total <= 0.00001f)
            {
                bw.boneIndex0 = 0;
                bw.weight0 = 1f;
                return bw;
            }

            if (count > 0) { bw.boneIndex0 = list[0].Key; bw.weight0 = list[0].Value / total; }
            if (count > 1) { bw.boneIndex1 = list[1].Key; bw.weight1 = list[1].Value / total; }
            if (count > 2) { bw.boneIndex2 = list[2].Key; bw.weight2 = list[2].Value / total; }
            if (count > 3) { bw.boneIndex3 = list[3].Key; bw.weight3 = list[3].Value / total; }
            return bw;
        }

        private static Material[] MapZombieMaterials(
            Renderer srcRenderer,
            int subMeshCount,
            Material matSwatches,
            Material matEyeball,
            Material matDress)
        {
            Material[] srcMats = srcRenderer != null ? srcRenderer.sharedMaterials : null;
            int count = Mathf.Max(1, subMeshCount);
            Material[] mapped = new Material[count];

            for (int i = 0; i < count; i++)
            {
                string matName = (srcMats != null && i < srcMats.Length && srcMats[i] != null)
                    ? srcMats[i].name.ToLowerInvariant()
                    : string.Empty;

                if (matName.Contains("eyeball") || matName.Contains("eye"))
                {
                    mapped[i] = matEyeball;
                }
                else if (matName.Contains("dress"))
                {
                    mapped[i] = matDress;
                }
                else
                {
                    mapped[i] = matSwatches;
                }
            }

            return mapped;
        }

        private static Bounds ComputeBounds(Vector3[] verts)
        {
            if (verts == null || verts.Length == 0) return new Bounds(Vector3.zero, Vector3.one);
            Bounds b = new Bounds(verts[0], Vector3.zero);
            for (int i = 1; i < verts.Length; i++) b.Encapsulate(verts[i]);
            return b;
        }

        private static void CloseOpenAnimatorWindows()
        {
            EditorWindow[] windows = Resources.FindObjectsOfTypeAll<EditorWindow>();
            for (int i = 0; i < windows.Length; i++)
            {
                if (windows[i] != null && windows[i].GetType().FullName == "UnityEditor.Graphs.AnimatorControllerTool")
                {
                    windows[i].Close();
                }
            }
        }

        private static AnimatorController BuildZombieController(Dictionary<string, AnimationClip> clips)
        {
            CloseOpenAnimatorWindows();

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            }
            else
            {
                while (controller.layers.Length > 1)
                {
                    controller.RemoveLayer(controller.layers.Length - 1);
                }

                if (controller.layers.Length == 0 || controller.layers[0].stateMachine == null)
                {
                    // Recreate cleanly via Unity's native AnimatorController API so the Graph has zero broken edges
                    AssetDatabase.DeleteAsset(ControllerPath);
                    controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
                }
                else
                {
                    AnimatorStateMachine existingSm = controller.layers[0].stateMachine;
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
            controller.AddParameter("IsDizzy", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsKneeling", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsKnockedDown", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsFalling", AnimatorControllerParameterType.Bool);
            controller.AddParameter("DeathVariant", AnimatorControllerParameterType.Int);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("StandUp", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("StandUpBack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            sm.anyStatePosition = new Vector3(40, -120, 0);
            sm.entryPosition = new Vector3(40, 20, 0);
            sm.exitPosition = new Vector3(920, 280, 0);

            AnimatorState idle = AddState(sm, ZombieAnimatorBridge.IdleStateName, GetClip(clips, "Idle"), new Vector3(300, 20, 0), 1.0f);
            AnimatorState walk = AddState(sm, ZombieAnimatorBridge.WalkStateName, GetClip(clips, "Walk"), new Vector3(580, 20, 0), 1.55f);
            AnimatorState punching = AddState(sm, ZombieAnimatorBridge.AttackStateName, GetClip(clips, "Punching"), new Vector3(300, -180, 0), 1.85f);
            AnimatorState hit = AddState(sm, ZombieAnimatorBridge.ReactionHitStateName, GetClip(clips, "Reaction Hit"), new Vector3(580, -180, 0), 1.6f);

            AnimatorState dizzy = AddState(sm, ZombieAnimatorBridge.DizzyStateName, GetClip(clips, "Dizzy"), new Vector3(300, 150, 0), 1.0f);
            AnimatorState kneeling = AddState(sm, ZombieAnimatorBridge.KneelingStateName, GetClip(clips, "Kneeling"), new Vector3(580, 150, 0), 1.0f);
            AnimatorState stunned = AddState(sm, ZombieAnimatorBridge.StunnedStateName, GetClip(clips, "Stunned"), new Vector3(300, 270, 0), 1.2f);
            AnimatorState fall = AddState(sm, ZombieAnimatorBridge.FallStateName, GetClip(clips, "Fall"), new Vector3(300, 360, 0), 1.15f);
            AnimatorState standUp = AddState(sm, ZombieAnimatorBridge.StandUpStateName, GetClip(clips, "Stand Up"), new Vector3(580, 360, 0), 1.85f);
            AnimatorState standUpBack = AddState(sm, ZombieAnimatorBridge.StandUpBackStateName, GetClip(clips, "Stand Up Back"), new Vector3(580, 270, 0), 1.35f);
            AnimatorState dying = AddState(sm, ZombieAnimatorBridge.DyingStateName, GetClip(clips, "Dying"), new Vector3(40, 260, 0), 1.15f);
            AnimatorState dying2 = AddState(sm, ZombieAnimatorBridge.Dying2StateName, GetClip(clips, "Dying 2"), new Vector3(40, 350, 0), 1.15f);

            sm.defaultState = idle;

            AddDirectTransition(idle, walk, 0.14f, (AnimatorConditionMode.Greater, 0.10f, "MoveSpeed"));
            AddDirectTransition(walk, idle, 0.16f, (AnimatorConditionMode.Less, 0.08f, "MoveSpeed"));

            AddAnyTransition(sm, dying, 0.08f, false, (AnimatorConditionMode.If, 0f, "Die"), (AnimatorConditionMode.Equals, 0f, "DeathVariant"));
            AddAnyTransition(sm, dying2, 0.08f, false, (AnimatorConditionMode.If, 0f, "Die"), (AnimatorConditionMode.NotEqual, 0f, "DeathVariant"));
            AddAnyTransition(sm, standUpBack, 0.14f, false, (AnimatorConditionMode.If, 0f, "StandUpBack"));
            AddAnyTransition(sm, standUp, 0.14f, false, (AnimatorConditionMode.If, 0f, "StandUp"));
            AddAnyTransition(sm, fall, 0.08f, false, (AnimatorConditionMode.If, 0f, "IsFalling"));
            AddAnyTransition(sm, stunned, 0.08f, false, (AnimatorConditionMode.If, 0f, "IsKnockedDown"));
            AddAnyTransition(sm, kneeling, 0.10f, false, (AnimatorConditionMode.If, 0f, "IsKneeling"));
            AddAnyTransition(sm, dizzy, 0.10f, false, (AnimatorConditionMode.If, 0f, "IsDizzy"));
            AddAnyTransition(sm, punching, 0.08f, false, (AnimatorConditionMode.If, 0f, "Attack"));
            AddAnyTransition(sm, hit, 0.05f, true, (AnimatorConditionMode.If, 0f, "Hit"));

            AddExitTransition(punching, walk, 0.86f, 0.12f, (AnimatorConditionMode.Greater, 0.10f, "MoveSpeed"));
            AddExitTransition(punching, idle, 0.86f, 0.12f);

            AddExitTransition(hit, walk, 0.72f, 0.10f, (AnimatorConditionMode.Greater, 0.10f, "MoveSpeed"));
            AddExitTransition(hit, idle, 0.72f, 0.10f);

            AddDirectTransition(dizzy, walk, 0.14f, (AnimatorConditionMode.IfNot, 0f, "IsDizzy"), (AnimatorConditionMode.Greater, 0.10f, "MoveSpeed"));
            AddDirectTransition(dizzy, idle, 0.14f, (AnimatorConditionMode.IfNot, 0f, "IsDizzy"));

            AddDirectTransition(kneeling, walk, 0.14f, (AnimatorConditionMode.IfNot, 0f, "IsKneeling"), (AnimatorConditionMode.Greater, 0.10f, "MoveSpeed"));
            AddDirectTransition(kneeling, idle, 0.14f, (AnimatorConditionMode.IfNot, 0f, "IsKneeling"));

            AddDirectTransition(stunned, standUpBack, 0.14f, (AnimatorConditionMode.If, 0f, "StandUpBack"));
            AddDirectTransition(stunned, standUp, 0.14f, (AnimatorConditionMode.If, 0f, "StandUp"));
            AddDirectTransition(fall, standUp, 0.14f, (AnimatorConditionMode.If, 0f, "StandUp"));
            AddDirectTransition(fall, standUpBack, 0.14f, (AnimatorConditionMode.If, 0f, "StandUpBack"));

            AddExitTransition(standUp, walk, 0.88f, 0.14f, (AnimatorConditionMode.Greater, 0.10f, "MoveSpeed"));
            AddExitTransition(standUp, idle, 0.88f, 0.14f);

            AddExitTransition(standUpBack, walk, 0.88f, 0.14f, (AnimatorConditionMode.Greater, 0.10f, "MoveSpeed"));
            AddExitTransition(standUpBack, idle, 0.88f, 0.14f);

            EditorUtility.SetDirty(controller);
            return controller;
        }


        private static EnemyArchetypeData CreateOrUpdateArchetype()
        {
            EnemyArchetypeData data = AssetDatabase.LoadAssetAtPath<EnemyArchetypeData>(ArchetypePath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<EnemyArchetypeData>();
                AssetDatabase.CreateAsset(data, ArchetypePath);
            }

            data.archetypeId = "springfield_zombie";
            data.displayName = "Springfield Zombie";
            data.isMiniBoss = false;
            data.maxHealth = 280f;
            data.baseScore = 300;
            data.moveSpeed = 2.65f;
            data.chaseAcceleration = 8f;
            data.stoppingDistance = 1.55f;
            data.attackDamage = 145f;
            data.attackRange = 1.95f;
            data.attackWindup = 0.65f;
            data.attackCooldown = 1.15f;
            data.stunDuration = 3.8f;
            data.immuneToInstantKillMelee = false;
            data.knockbackResistance = 0f;
            data.modelScale = Vector3.one;
            data.lootDropChance = 0.40f;

            EditorUtility.SetDirty(data);
            return data;
        }

        private static GameObject UpdateOrCreateZombiePrefab(
            string baseRigFbxPath,
            Avatar zombieAvatar,
            AnimatorController controller,
            EnemyArchetypeData archetype,
            List<ZombieSkinVariant> skinVariants)
        {
            GameObject existingPrefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            bool hasUsableExistingPrefab = existingPrefabAsset != null && !PrefabUtility.IsPrefabAssetMissing(existingPrefabAsset);
            GameObject root = null;

            try
            {
                if (hasUsableExistingPrefab)
                {
                    root = PrefabUtility.LoadPrefabContents(PrefabPath);
                }
                else
                {
                    GameObject baseFbx = AssetDatabase.LoadAssetAtPath<GameObject>(baseRigFbxPath);
                    if (baseFbx == null) return null;
                    root = PrefabUtility.InstantiatePrefab(baseFbx) as GameObject ?? UnityEngine.Object.Instantiate(baseFbx);
                    root.name = "Zombie";
                }

                Animator anim = root.GetComponent<Animator>() ?? root.GetComponentInChildren<Animator>(true) ?? root.AddComponent<Animator>();
                anim.avatar = zombieAvatar;
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                NavMeshAgent agent = root.GetComponent<NavMeshAgent>() ?? root.AddComponent<NavMeshAgent>();
                agent.radius = 0.42f;
                agent.height = 1.85f;
                agent.speed = archetype != null ? archetype.moveSpeed : 2.65f;
                agent.acceleration = archetype != null ? archetype.chaseAcceleration : 8f;
                agent.stoppingDistance = archetype != null ? archetype.stoppingDistance : 1.55f;
                agent.angularSpeed = 360f;
                agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;

                Rigidbody rb = root.GetComponent<Rigidbody>() ?? root.AddComponent<Rigidbody>();
                rb.mass = 70f;
                rb.isKinematic = true;
                rb.useGravity = false;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.constraints = RigidbodyConstraints.FreezeRotation;

                CapsuleCollider bodyCap = root.GetComponent<CapsuleCollider>() ?? root.AddComponent<CapsuleCollider>();
                bodyCap.isTrigger = false;
                bodyCap.radius = 0.28f;
                bodyCap.height = 1.65f;
                bodyCap.direction = 1;
                bodyCap.center = new Vector3(0f, 0.825f, 0f);

                SkinnedMeshRenderer smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (smr != null)
                {
                    smr.localBounds = new Bounds(new Vector3(0f, 0.95f, 0f), new Vector3(2.8f, 2.5f, 2.8f));
                }

                ZombieAnimatorBridge animBridge = root.GetComponent<ZombieAnimatorBridge>() ?? root.AddComponent<ZombieAnimatorBridge>();
                animBridge.animator = anim;

                ZombieSkinController skinCtrl = root.GetComponent<ZombieSkinController>() ?? root.AddComponent<ZombieSkinController>();
                skinCtrl.targetRenderer = smr;
                skinCtrl.visualScaleTarget = anim.transform;
                skinCtrl.randomizeOnSpawn = true;
                skinCtrl.defaultSkinIndex = 0;
                if (skinVariants != null && skinVariants.Count > 0)
                {
                    skinCtrl.skinVariants = skinVariants;
                    skinCtrl.ApplySkin(0, notify: false);
                }

                MercenaryEnemy enemy = root.GetComponent<MercenaryEnemy>() ?? root.AddComponent<MercenaryEnemy>();
                enemy.archetype = archetype;
                enemy.animatorBridge = animBridge;
                enemy.skinController = skinCtrl;
                enemy.visualRoot = anim.transform;
                enemy.attackImpactNormalizedTime = 0.35f;
                enemy.attackRecoverNormalizedTime = 0.78f;
                enemy.hitReactionCooldown = 0.85f;
                enemy.knockdownGroundPause = 0.35f;
                enemy.bindHitboxesToBonesAtRuntime = true;

                EnsureZombieHitboxes(root.transform, enemy);

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                return savedPrefab;
            }
            finally
            {
                if (root != null)
                {
                    if (hasUsableExistingPrefab)
                        PrefabUtility.UnloadPrefabContents(root);
                    else
                        UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        private static void EnsureZombieHitboxes(Transform root, MercenaryEnemy enemy)
        {
            EnemyHitbox[] existing = root.GetComponentsInChildren<EnemyHitbox>(true);
            bool hasHead = false;
            bool hasTorso = false;
            bool hasLegs = false;

            for (int i = 0; i < existing.Length; i++)
            {
                existing[i].enemy = enemy;
                if (existing[i].zoneType == HitZoneType.Head)
                {
                    hasHead = true;
                    enemy.headVisual = existing[i].transform;
                }
                else if (existing[i].zoneType == HitZoneType.Torso)
                {
                    hasTorso = true;
                    enemy.torsoVisual = existing[i].transform;
                }
                else if (existing[i].zoneType == HitZoneType.Legs)
                {
                    hasLegs = true;
                }
            }

            if (!hasHead)
            {
                var headGo = new GameObject("HeadHitbox");
                headGo.transform.SetParent(root, false);
                headGo.transform.localPosition = new Vector3(0f, 1.52f, 0.08f);
                var sc = headGo.AddComponent<SphereCollider>();
                sc.isTrigger = false;
                sc.radius = 0.25f;
                var hb = headGo.AddComponent<EnemyHitbox>();
                hb.zoneType = HitZoneType.Head;
                hb.enemy = enemy;
                enemy.headVisual = headGo.transform;
            }

            if (!hasTorso)
            {
                var torsoGo = new GameObject("TorsoHitbox");
                torsoGo.transform.SetParent(root, false);
                torsoGo.transform.localPosition = new Vector3(0f, 1.06f, 0.04f);
                var bc = torsoGo.AddComponent<BoxCollider>();
                bc.isTrigger = false;
                bc.size = new Vector3(0.50f, 0.56f, 0.36f);
                var hb = torsoGo.AddComponent<EnemyHitbox>();
                hb.zoneType = HitZoneType.Torso;
                hb.enemy = enemy;
                enemy.torsoVisual = torsoGo.transform;
            }

            if (!hasLegs)
            {
                var legsGo = new GameObject("LegsHitbox");
                legsGo.transform.SetParent(root, false);
                legsGo.transform.localPosition = new Vector3(0f, 0.42f, 0.02f);
                var cap = legsGo.AddComponent<CapsuleCollider>();
                cap.isTrigger = false;
                cap.radius = 0.28f;
                cap.height = 0.84f;
                cap.direction = 1;
                var hb = legsGo.AddComponent<EnemyHitbox>();
                hb.zoneType = HitZoneType.Legs;
                hb.enemy = enemy;
            }
        }

        private static void WireActiveSceneSpawnerIfPresent(GameObject zombiePrefab, EnemyArchetypeData archetype)
        {
            if (zombiePrefab == null) return;
            EnemyWaveSpawner spawner = UnityEngine.Object.FindFirstObjectByType<EnemyWaveSpawner>();
            if (spawner == null) return;

            MercenaryEnemy prefabComp = zombiePrefab.GetComponent<MercenaryEnemy>();
            if (prefabComp != null && spawner.enemyPrefab == null)
            {
                spawner.enemyPrefab = prefabComp;
                EditorUtility.SetDirty(spawner);
            }
            if (archetype != null && spawner.standardGanado == null)
            {
                spawner.standardGanado = archetype;
                EditorUtility.SetDirty(spawner);
            }
        }


        private static Vector3 RaycastGround(Vector3 probePos)
        {
            Vector3 start = new Vector3(probePos.x, probePos.y + 15f, probePos.z);
            RaycastHit[] hits = Physics.RaycastAll(start, Vector3.down, 45f, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].normal.y > 0.55f) return hits[i].point;
            }
            return probePos;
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

        private static AnimationClip GetClip(Dictionary<string, AnimationClip> clips, string key)
        {
            return clips.TryGetValue(key, out AnimationClip clip) ? clip : null;
        }

        private static AnimatorState AddState(AnimatorStateMachine sm, string name, AnimationClip clip, Vector3 pos, float speed)
        {
            AnimatorState state = sm.AddState(name, pos);
            state.motion = clip;
            state.speed = speed;
            state.writeDefaultValues = true;
            return state;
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
    }


    [InitializeOnLoad]
    public static class FlandersBossSetup
    {
        private const string AutoSetupSessionKey = "SimpsonsMercenaries.FlandersBossAutoSetup_v4";
        private const string NedFolder = "Assets/NPCs/Ned";
        private const string MaterialsFolder = NedFolder + "/Materials";

        private const string BaseTPoseFbxPath = NedFolder + "/Flanders T-Pose.fbx";
        private const string ControllerPath = NedFolder + "/Flanders.controller";
        private const string ArchetypePath = NedFolder + "/Enemy_Flanders.asset";
        private const string PrefabPath = NedFolder + "/Flanders.prefab";

        private const string SwatchesTexPath = NedFolder + "/char_swatches_lit.bmp.png";
        private const string EyeballTexPath = NedFolder + "/eyeball.bmp.0.png";
        private const string ChainsawFbxPath = NedFolder + "/Chainsaw/Chainsaw.fbx";
        private const string ChainsawMatPath = NedFolder + "/Chainsaw/chainsaw.mat";
        private const string ChainsawTexPath = NedFolder + "/Chainsaw/chainsaw.jpg";

        private readonly struct ClipSpec
        {
            public readonly string fileName;
            public readonly string clipName;
            public readonly bool loop;
            public readonly bool lockVerticalY;

            public ClipSpec(string fileName, string clipName, bool loop, bool lockVerticalY)
            {
                this.fileName = fileName;
                this.clipName = clipName;
                this.loop = loop;
                this.lockVerticalY = lockVerticalY;
            }
        }

        private static readonly ClipSpec[] AllFlandersClips =
        {
            new ClipSpec("Flanders Idle.fbx",     "Idle",         true,  true),
            new ClipSpec("Flanders Walk.fbx",     "Walk",         true,  true),
            new ClipSpec("Flanders Attack.fbx",   "Attack",       false, true),
            new ClipSpec("Flanders Reaction.fbx", "Reaction Hit", false, true),
            new ClipSpec("Flanders Death.fbx",    "Dying",        false, false),
        };

        static FlandersBossSetup()
        {
            EditorApplication.update -= TryAutoSetupFlandersOnUpdate;
            EditorApplication.update += TryAutoSetupFlandersOnUpdate;
        }

        private static void TryAutoSetupFlandersOnUpdate()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }

            EditorApplication.update -= TryAutoSetupFlandersOnUpdate;

            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
            {
                return;
            }

            if (SessionState.GetBool(AutoSetupSessionKey, false)) return;

            GameObject baseFbx = AssetDatabase.LoadAssetAtPath<GameObject>(BaseTPoseFbxPath);
            if (baseFbx == null) return;

            AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            EnemyArchetypeData archetype = AssetDatabase.LoadAssetAtPath<EnemyArchetypeData>(ArchetypePath);

            bool needsSetup = ctrl == null || ctrl.layers == null || ctrl.layers.Length == 0 ||
                              ctrl.layers[0].stateMachine == null ||
                              ctrl.layers[0].stateMachine.states == null ||
                              ctrl.layers[0].stateMachine.states.Length == 0 ||
                              prefab == null ||
                              prefab.GetComponent<ChainsawBossController>() == null ||
                              PrefabUtility.GetCorrespondingObjectFromSource(prefab) != baseFbx ||
                              archetype == null || archetype.customModelPrefab != prefab;

            if (!needsSetup)
            {
                Avatar av = LoadFirstAssetOfType<Avatar>(BaseTPoseFbxPath);
                if (av == null) needsSetup = true;
            }

            if (!needsSetup)
            {
                SessionState.SetBool(AutoSetupSessionKey, true);
                return;
            }

            SessionState.SetBool(AutoSetupSessionKey, true);
            Debug.Log("[FlandersBossSetup] Detected unconfigured Flanders FBXs / Controller / Prefab. Running automatic Flanders Chainsaw Boss setup...");
            SetupFlandersBossInternal(showProgressBar: false, forceUpdateArchetypeStats: false);
        }

        [MenuItem("Simpsons Mercenaries/Setup Flanders Chainsaw Boss (FBX, Animations & Prefab)", priority = 14)]
        public static void SetupFlandersBoss()
        {
            SetupFlandersBossInternal(showProgressBar: true, forceUpdateArchetypeStats: true);
        }

        private static void SetupFlandersBossInternal(bool showProgressBar, bool forceUpdateArchetypeStats)
        {
            try
            {
                EnsureFolder(MaterialsFolder);

                if (showProgressBar)
                {
                    EditorUtility.DisplayProgressBar("Flanders Boss Setup", "Configuring Flanders T-Pose.fbx Avatar...", 0.10f);
                }

                Avatar flandersAvatar = ConfigureBaseRigImporter(BaseTPoseFbxPath);
                if (flandersAvatar == null)
                {
                    Debug.LogError($"[FlandersBossSetup] Failed to generate/load Avatar from '{BaseTPoseFbxPath}'.");
                    return;
                }

                var clips = new Dictionary<string, AnimationClip>();
                for (int i = 0; i < AllFlandersClips.Length; i++)
                {
                    ClipSpec spec = AllFlandersClips[i];
                    string clipFbxPath = $"{NedFolder}/{spec.fileName}";
                    if (showProgressBar)
                    {
                        EditorUtility.DisplayProgressBar("Flanders Boss Setup", $"Configuring {spec.fileName}...", 0.18f + 0.34f * ((float)i / AllFlandersClips.Length));
                    }

                    AnimationClip clip = ConfigureClipImporter(clipFbxPath, spec, flandersAvatar);
                    if (clip != null)
                    {
                        clips[spec.clipName] = clip;
                    }
                    else
                    {
                        Debug.LogWarning($"[FlandersBossSetup] Missing AnimationClip in '{clipFbxPath}'.");
                    }
                }

                if (showProgressBar)
                {
                    EditorUtility.DisplayProgressBar("Flanders Boss Setup", "Creating Flanders URP materials...", 0.58f);
                }

                Material matSwatches = CreateOrUpdateMaterial($"{MaterialsFolder}/Mat_Flanders_Swatches.mat", SwatchesTexPath, smoothness: 0.15f);
                Material matEyeball = CreateOrUpdateMaterial($"{MaterialsFolder}/Mat_Flanders_Eyeball.mat", EyeballTexPath, smoothness: 0.45f);
                EnsureChainsawMaterialTexture();

                if (showProgressBar)
                {
                    EditorUtility.DisplayProgressBar("Flanders Boss Setup", "Building Flanders.controller...", 0.72f);
                }

                AnimatorController controller = BuildFlandersController(clips);

                if (showProgressBar)
                {
                    EditorUtility.DisplayProgressBar("Flanders Boss Setup", "Updating Enemy_Flanders.asset & Flanders.prefab...", 0.85f);
                }

                EnemyArchetypeData archetype = CreateOrUpdateArchetype(forceUpdateArchetypeStats);
                GameObject flandersPrefab = UpdateOrCreateFlandersPrefab(flandersAvatar, controller, archetype, matSwatches, matEyeball);

                if (archetype != null && flandersPrefab != null)
                {
                    archetype.customModelPrefab = flandersPrefab;
                    EditorUtility.SetDirty(archetype);
                }

                bool wiredScene = WireActiveSceneSpawnerIfPresent(archetype, flandersPrefab);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                if (showProgressBar && flandersPrefab != null)
                {
                    Selection.activeObject = flandersPrefab;
                    EditorGUIUtility.PingObject(flandersPrefab);
                }

                Debug.Log(
                    $"[FlandersBossSetup] Done! Configured {clips.Count}/{AllFlandersClips.Length} Flanders clips, " +
                    $"built '{ControllerPath}' (6 states), rebuilt '{PrefabPath}' on Flanders T-Pose.fbx, and updated '{ArchetypePath}'." +
                    (wiredScene ? " Wired EnemyWaveSpawner in the active scene (press Ctrl+S to save scene)." : ""));
            }
            finally
            {
                if (showProgressBar)
                {
                    EditorUtility.ClearProgressBar();
                }
            }
        }

        [MenuItem("Simpsons Mercenaries/Spawn Test Flanders Boss In Scene", priority = 15)]
        public static void SpawnTestFlandersBossInScene()
        {
            GameObject flandersPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (flandersPrefab == null || flandersPrefab.GetComponent<ChainsawBossController>() == null)
            {
                SetupFlandersBossInternal(showProgressBar: true, forceUpdateArchetypeStats: true);
                flandersPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                if (flandersPrefab == null) return;
            }

            Vector3 spawnPos = Vector3.zero;
            Quaternion spawnRot = Quaternion.identity;

            RE4PlayerController player = UnityEngine.Object.FindFirstObjectByType<RE4PlayerController>();
            if (player != null)
            {
                spawnPos = player.transform.position + player.transform.forward * 9.5f;
                spawnRot = Quaternion.LookRotation(-player.transform.forward, Vector3.up);
            }
            else if (SceneView.lastActiveSceneView != null)
            {
                spawnPos = SceneView.lastActiveSceneView.pivot;
            }

            spawnPos = RaycastGround(spawnPos);
            if (NavMesh.SamplePosition(spawnPos, out NavMeshHit navHit, 6f, NavMesh.AllAreas))
            {
                spawnPos = navHit.position;
            }

            GameObject instance = PrefabUtility.InstantiatePrefab(flandersPrefab) as GameObject;
            if (instance == null) return;

            Undo.RegisterCreatedObjectUndo(instance, "Spawn Test Flanders Boss");
            instance.name = "Flanders_Boss_Test";
            instance.transform.position = spawnPos;
            instance.transform.rotation = spawnRot;

            Scene scene = SceneManager.GetActiveScene();
            if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);

            Selection.activeGameObject = instance;
            EditorGUIUtility.PingObject(instance);
            Debug.Log($"[FlandersBossSetup] Spawned test Chainsaw Flanders Boss at {spawnPos}. Press Play to fight him!");
        }

        private static Avatar ConfigureBaseRigImporter(string baseRigFbxPath)
        {
            var importer = AssetImporter.GetAtPath(baseRigFbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[FlandersBossSetup] ModelImporter not found at '{baseRigFbxPath}'.");
                return null;
            }

            bool dirty = false;
            if (!importer.useFileScale) { importer.useFileScale = true; dirty = true; }
            if (!Mathf.Approximately(importer.globalScale, 1f)) { importer.globalScale = 1f; dirty = true; }
            if (importer.animationType != ModelImporterAnimationType.Generic) { importer.animationType = ModelImporterAnimationType.Generic; dirty = true; }
            if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel) { importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; dirty = true; }

            if (dirty) importer.SaveAndReimport();
            return LoadFirstAssetOfType<Avatar>(baseRigFbxPath);
        }

        private static AnimationClip ConfigureClipImporter(string fbxPath, ClipSpec spec, Avatar sourceAvatar)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[FlandersBossSetup] ModelImporter not found at '{fbxPath}'.");
                return null;
            }

            bool dirty = false;
            if (!importer.useFileScale) { importer.useFileScale = true; dirty = true; }
            if (!Mathf.Approximately(importer.globalScale, 1f)) { importer.globalScale = 1f; dirty = true; }
            if (!importer.importAnimation) { importer.importAnimation = true; dirty = true; }
            if (importer.animationType != ModelImporterAnimationType.Generic) { importer.animationType = ModelImporterAnimationType.Generic; dirty = true; }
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
                    if (i == 0 && clipAnims[i].name != spec.clipName) { clipAnims[i].name = spec.clipName; dirty = true; }
                    if (clipAnims[i].loopTime != spec.loop) { clipAnims[i].loopTime = spec.loop; dirty = true; }
                    if (!clipAnims[i].lockRootRotation || !clipAnims[i].lockRootPositionXZ || clipAnims[i].lockRootHeightY != spec.lockVerticalY)
                    {
                        clipAnims[i].lockRootRotation = true;
                        clipAnims[i].lockRootPositionXZ = true;
                        clipAnims[i].lockRootHeightY = spec.lockVerticalY;
                        dirty = true;
                    }
                }
                if (dirty) importer.clipAnimations = clipAnims;
            }

            if (dirty) importer.SaveAndReimport();
            return LoadFirstAnimationClip(fbxPath);
        }

        private static Material CreateOrUpdateMaterial(string matPath, string texturePath, float smoothness)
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
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 2f);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.SetOverrideTag("RenderType", "Opaque");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureChainsawMaterialTexture()
        {
            Material chainsawMat = AssetDatabase.LoadAssetAtPath<Material>(ChainsawMatPath);
            Texture2D chainsawTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ChainsawTexPath);
            if (chainsawMat == null || chainsawTex == null) return;

            bool dirty = false;
            if (chainsawMat.HasProperty("_BaseMap") && chainsawMat.GetTexture("_BaseMap") == null)
            {
                chainsawMat.SetTexture("_BaseMap", chainsawTex);
                dirty = true;
            }
            if (chainsawMat.HasProperty("_MainTex") && chainsawMat.GetTexture("_MainTex") == null)
            {
                chainsawMat.SetTexture("_MainTex", chainsawTex);
                dirty = true;
            }
            if (dirty) EditorUtility.SetDirty(chainsawMat);
        }

        private static void CloseOpenAnimatorWindows()
        {
            EditorWindow[] windows = Resources.FindObjectsOfTypeAll<EditorWindow>();
            for (int i = 0; i < windows.Length; i++)
            {
                if (windows[i] != null && windows[i].GetType().FullName == "UnityEditor.Graphs.AnimatorControllerTool")
                {
                    windows[i].Close();
                }
            }
        }

        private static AnimatorController BuildFlandersController(Dictionary<string, AnimationClip> clips)
        {
            CloseOpenAnimatorWindows();

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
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
                if (existingSm == null)
                {
                    var layers = controller.layers;
                    layers[0].stateMachine = new AnimatorStateMachine { name = "Base Layer", hideFlags = HideFlags.HideInHierarchy };
                    AssetDatabase.AddObjectToAsset(layers[0].stateMachine, controller);
                    controller.layers = layers;
                }
                else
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
            controller.AddParameter(new AnimatorControllerParameter { name = "MoveAnimSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            controller.AddParameter(new AnimatorControllerParameter { name = "AttackSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            controller.AddParameter("IsDizzy", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsKneeling", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            sm.anyStatePosition = new Vector3(40, -120, 0);
            sm.entryPosition = new Vector3(40, 20, 0);
            sm.exitPosition = new Vector3(880, 220, 0);

            AnimatorState idle = AddState(sm, ZombieAnimatorBridge.IdleStateName, GetClip(clips, "Idle"), new Vector3(300, 20, 0), 1.0f);
            AnimatorState walk = AddState(sm, ZombieAnimatorBridge.WalkStateName, GetClip(clips, "Walk"), new Vector3(580, 20, 0), 1.0f);
            walk.speedParameterActive = true;
            walk.speedParameter = "MoveAnimSpeed";

            AnimatorState attack = AddState(sm, ZombieAnimatorBridge.AttackFallbackStateName, GetClip(clips, "Attack"), new Vector3(300, -160, 0), 1.15f);
            attack.speedParameterActive = true;
            attack.speedParameter = "AttackSpeed";

            AnimatorState reactionHit = AddState(sm, ZombieAnimatorBridge.ReactionHitStateName, GetClip(clips, "Reaction Hit"), new Vector3(580, -160, 0), 1.15f);
            AnimatorState stagger = AddState(sm, ZombieAnimatorBridge.StaggerStateName, GetClip(clips, "Reaction Hit"), new Vector3(300, 170, 0), 0.62f);
            AnimatorState dying = AddState(sm, ZombieAnimatorBridge.DyingStateName, GetClip(clips, "Dying"), new Vector3(40, 220, 0), 1.05f);

            sm.defaultState = idle;

            AddDirectTransition(idle, walk, 0.12f, (AnimatorConditionMode.Greater, 0.10f, "MoveSpeed"));
            AddDirectTransition(walk, idle, 0.14f, (AnimatorConditionMode.Less, 0.08f, "MoveSpeed"));

            AddAnyTransition(sm, dying, 0.08f, false, (AnimatorConditionMode.If, 0f, "Die"));
            AddAnyTransition(sm, stagger, 0.10f, false, (AnimatorConditionMode.If, 0f, "IsDizzy"));
            AddAnyTransition(sm, stagger, 0.10f, false, (AnimatorConditionMode.If, 0f, "IsKneeling"));
            AddAnyTransition(sm, reactionHit, 0.06f, true, (AnimatorConditionMode.If, 0f, "Hit"));
            AddAnyTransition(sm, attack, 0.08f, false, (AnimatorConditionMode.If, 0f, "Attack"));

            AddExitTransition(attack, walk, 0.86f, 0.12f, (AnimatorConditionMode.Greater, 0.10f, "MoveSpeed"));
            AddExitTransition(attack, idle, 0.86f, 0.12f);

            AddExitTransition(reactionHit, walk, 0.85f, 0.12f, (AnimatorConditionMode.Greater, 0.10f, "MoveSpeed"));
            AddExitTransition(reactionHit, idle, 0.85f, 0.12f);

            AddDirectTransition(stagger, walk, 0.14f,
                (AnimatorConditionMode.IfNot, 0f, "IsDizzy"),
                (AnimatorConditionMode.IfNot, 0f, "IsKneeling"),
                (AnimatorConditionMode.Greater, 0.10f, "MoveSpeed"));
            AddDirectTransition(stagger, idle, 0.14f,
                (AnimatorConditionMode.IfNot, 0f, "IsDizzy"),
                (AnimatorConditionMode.IfNot, 0f, "IsKneeling"));

            EditorUtility.SetDirty(sm);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static EnemyArchetypeData CreateOrUpdateArchetype(bool forceUpdateStats)
        {
            EnemyArchetypeData data = AssetDatabase.LoadAssetAtPath<EnemyArchetypeData>(ArchetypePath);
            bool createdNew = false;
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<EnemyArchetypeData>();
                AssetDatabase.CreateAsset(data, ArchetypePath);
                createdNew = true;
            }

            data.archetypeId = "flanders";
            if (createdNew || forceUpdateStats || string.IsNullOrWhiteSpace(data.displayName) || data.displayName == "Flanders")
            {
                data.displayName = "Chainsaw Flanders";
            }

            data.isMiniBoss = true;
            data.immuneToInstantKillMelee = true;
            if (createdNew || data.maxHealth <= 0f) data.maxHealth = 2000f;
            if (createdNew || data.baseScore <= 0) data.baseScore = 1000;
            if (createdNew || forceUpdateStats || data.attackDamage <= 160f) data.attackDamage = 420f;
            if (createdNew || forceUpdateStats || data.moveSpeed <= 0f || Mathf.Approximately(data.moveSpeed, 4f)) data.moveSpeed = 3.35f;
            if (createdNew || forceUpdateStats)
            {
                data.chaseAcceleration = 14f;
                data.stoppingDistance = 1.65f;
                data.attackRange = 2.35f;
                data.attackWindup = 0.42f;
                data.attackCooldown = 0.95f;
                data.stunDuration = 2.0f;
                data.lootDropChance = 1.0f;
            }
            if (createdNew || forceUpdateStats || data.knockbackResistance > 0.95f) data.knockbackResistance = 0.65f;

            data.modelScale = Vector3.one;
            EditorUtility.SetDirty(data);
            return data;
        }

        private static GameObject UpdateOrCreateFlandersPrefab(
            Avatar flandersAvatar,
            AnimatorController controller,
            EnemyArchetypeData archetype,
            Material matSwatches,
            Material matEyeball)
        {
            GameObject baseFbx = AssetDatabase.LoadAssetAtPath<GameObject>(BaseTPoseFbxPath);
            if (baseFbx == null)
            {
                Debug.LogError($"[FlandersBossSetup] Missing '{BaseTPoseFbxPath}'.");
                return null;
            }

            GameObject existingPrefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            bool alreadyVariantOfFlandersFbx = existingPrefabAsset != null &&
                                               !PrefabUtility.IsPrefabAssetMissing(existingPrefabAsset) &&
                                               PrefabUtility.GetCorrespondingObjectFromSource(existingPrefabAsset) == baseFbx;

            Vector3 preservedSawPos = new Vector3(0f, 0f, 0.0024f);
            Quaternion preservedSawRot = Quaternion.identity;
            Vector3 preservedSawScale = Vector3.one;
            if (existingPrefabAsset != null && !alreadyVariantOfFlandersFbx)
            {
                Transform existingWrist = FindChildRecursive(existingPrefabAsset.transform, "Wrist_R");
                Transform existingSaw = FindChainsawChild(existingWrist);
                if (existingSaw != null)
                {
                    preservedSawPos = existingSaw.localPosition;
                    preservedSawRot = existingSaw.localRotation;
                    preservedSawScale = existingSaw.localScale;
                }
            }

            GameObject root = null;
            try
            {
                if (alreadyVariantOfFlandersFbx)
                {
                    root = PrefabUtility.LoadPrefabContents(PrefabPath);
                }
                else
                {
                    root = PrefabUtility.InstantiatePrefab(baseFbx) as GameObject ?? UnityEngine.Object.Instantiate(baseFbx);
                    root.name = "Flanders";
                }

                EnsureChainsawMountedOnWrist(root.transform, preservedSawPos, preservedSawRot, preservedSawScale);

                Animator anim = root.GetComponent<Animator>() ?? root.GetComponentInChildren<Animator>(true) ?? root.AddComponent<Animator>();
                anim.avatar = flandersAvatar;
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                SkinnedMeshRenderer[] renderers = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                for (int r = 0; r < renderers.Length; r++)
                {
                    SkinnedMeshRenderer smr = renderers[r];
                    if (smr == null || IsInsideChainsawHierarchy(smr.transform)) continue;
                    smr.updateWhenOffscreen = true;
                    MapFlandersMaterials(smr, matSwatches, matEyeball);
                }

                NavMeshAgent agent = root.GetComponent<NavMeshAgent>() ?? root.AddComponent<NavMeshAgent>();
                agent.radius = 0.48f;
                agent.height = 1.95f;
                agent.speed = archetype != null ? archetype.moveSpeed : 3.35f;
                agent.acceleration = archetype != null ? archetype.chaseAcceleration : 14f;
                agent.stoppingDistance = archetype != null ? archetype.stoppingDistance : 1.65f;
                agent.angularSpeed = 360f;
                agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;

                Rigidbody rb = root.GetComponent<Rigidbody>() ?? root.AddComponent<Rigidbody>();
                rb.mass = 110f;
                rb.isKinematic = true;
                rb.useGravity = false;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.constraints = RigidbodyConstraints.FreezeRotation;

                CapsuleCollider bodyCap = root.GetComponent<CapsuleCollider>() ?? root.AddComponent<CapsuleCollider>();
                bodyCap.isTrigger = false;
                bodyCap.radius = 0.32f;
                bodyCap.height = 1.82f;
                bodyCap.direction = 1;
                bodyCap.center = new Vector3(0f, 0.91f, 0f);

                ZombieAnimatorBridge animBridge = root.GetComponent<ZombieAnimatorBridge>() ?? root.AddComponent<ZombieAnimatorBridge>();
                animBridge.animator = anim;

                ChainsawBossController bossCtrl = root.GetComponent<ChainsawBossController>() ?? root.AddComponent<ChainsawBossController>();
                bossCtrl.handBoneName = "Wrist_R";
                bossCtrl.buildProceduralChainsawIfMissing = true;
                GameObject chainsawFbx = AssetDatabase.LoadAssetAtPath<GameObject>(ChainsawFbxPath);
                if (chainsawFbx != null && bossCtrl.customChainsawPrefab == null)
                {
                    bossCtrl.customChainsawPrefab = chainsawFbx;
                }

                MercenaryEnemy enemy = root.GetComponent<MercenaryEnemy>() ?? root.AddComponent<MercenaryEnemy>();
                enemy.archetype = archetype;
                enemy.animatorBridge = animBridge;
                enemy.chainsawBoss = bossCtrl;
                enemy.visualRoot = anim.transform;
                enemy.detectionRange = 0f;
                enemy.attackImpactNormalizedTime = 0.36f;
                enemy.attackRecoverNormalizedTime = 0.80f;
                enemy.hitReactionCooldown = 0.65f;
                enemy.bindHitboxesToBonesAtRuntime = true;

                EnsureFlandersHitboxes(root.transform, enemy);

                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                if (root != null)
                {
                    if (alreadyVariantOfFlandersFbx)
                        PrefabUtility.UnloadPrefabContents(root);
                    else
                        UnityEngine.Object.DestroyImmediate(root);
                }
            }
        }

        private static void EnsureChainsawMountedOnWrist(Transform root, Vector3 localPos, Quaternion localRot, Vector3 localScale)
        {
            GameObject chainsawFbx = AssetDatabase.LoadAssetAtPath<GameObject>(ChainsawFbxPath);
            if (chainsawFbx == null) return;

            Transform wristR = FindChildRecursive(root, "Wrist_R");
            if (wristR == null) return;

            if (FindChainsawChild(wristR) != null) return;

            GameObject sawInst = PrefabUtility.InstantiatePrefab(chainsawFbx, wristR) as GameObject ?? UnityEngine.Object.Instantiate(chainsawFbx, wristR);
            sawInst.name = "Chainsaw";
            sawInst.transform.localPosition = localPos;
            sawInst.transform.localRotation = localRot;
            sawInst.transform.localScale = localScale;
        }

        private static Transform FindChainsawChild(Transform parent)
        {
            if (parent == null) return null;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform c = parent.GetChild(i);
                if (c != null && c.name.ToLowerInvariant().Contains("chainsaw")) return c;
            }
            return null;
        }

        private static bool IsInsideChainsawHierarchy(Transform t)
        {
            while (t != null)
            {
                if (t.name.ToLowerInvariant().Contains("chainsaw")) return true;
                t = t.parent;
            }
            return false;
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root == null || string.IsNullOrEmpty(targetName)) return null;
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindChildRecursive(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        private static void MapFlandersMaterials(SkinnedMeshRenderer smr, Material matSwatches, Material matEyeball)
        {
            Material[] srcMats = smr.sharedMaterials;
            int subMeshCount = smr.sharedMesh != null ? smr.sharedMesh.subMeshCount : (srcMats != null ? srcMats.Length : 1);
            int count = Mathf.Max(1, subMeshCount);
            Material[] mapped = new Material[count];

            for (int i = 0; i < count; i++)
            {
                string matName = (srcMats != null && i < srcMats.Length && srcMats[i] != null)
                    ? srcMats[i].name.ToLowerInvariant()
                    : string.Empty;
                mapped[i] = matName.Contains("eye") ? matEyeball : matSwatches;
            }

            smr.sharedMaterials = mapped;
        }

        private static void EnsureFlandersHitboxes(Transform root, MercenaryEnemy enemy)
        {
            EnemyHitbox[] existing = root.GetComponentsInChildren<EnemyHitbox>(true);
            bool hasHead = false, hasTorso = false, hasLegs = false;

            for (int i = 0; i < existing.Length; i++)
            {
                existing[i].enemy = enemy;
                if (existing[i].zoneType == HitZoneType.Head) { hasHead = true; enemy.headVisual = existing[i].transform; }
                else if (existing[i].zoneType == HitZoneType.Torso) { hasTorso = true; enemy.torsoVisual = existing[i].transform; }
                else if (existing[i].zoneType == HitZoneType.Legs) { hasLegs = true; }
            }

            if (!hasHead)
            {
                var headGo = new GameObject("HeadHitbox");
                headGo.transform.SetParent(root, false);
                headGo.transform.localPosition = new Vector3(0f, 1.56f, 0.06f);
                var sc = headGo.AddComponent<SphereCollider>();
                sc.isTrigger = false;
                sc.radius = 0.26f;
                var hb = headGo.AddComponent<EnemyHitbox>();
                hb.zoneType = HitZoneType.Head;
                hb.enemy = enemy;
                enemy.headVisual = headGo.transform;
            }

            if (!hasTorso)
            {
                var torsoGo = new GameObject("TorsoHitbox");
                torsoGo.transform.SetParent(root, false);
                torsoGo.transform.localPosition = new Vector3(0f, 1.00f, 0.02f);
                var bc = torsoGo.AddComponent<BoxCollider>();
                bc.isTrigger = false;
                bc.size = new Vector3(0.54f, 0.60f, 0.40f);
                var hb = torsoGo.AddComponent<EnemyHitbox>();
                hb.zoneType = HitZoneType.Torso;
                hb.enemy = enemy;
                enemy.torsoVisual = torsoGo.transform;
            }

            if (!hasLegs)
            {
                var legsGo = new GameObject("LegsHitbox");
                legsGo.transform.SetParent(root, false);
                legsGo.transform.localPosition = new Vector3(0f, 0.38f, 0f);
                var cap = legsGo.AddComponent<CapsuleCollider>();
                cap.isTrigger = false;
                cap.radius = 0.30f;
                cap.height = 0.86f;
                cap.direction = 1;
                var hb = legsGo.AddComponent<EnemyHitbox>();
                hb.zoneType = HitZoneType.Legs;
                hb.enemy = enemy;
            }
        }

        private static bool WireActiveSceneSpawnerIfPresent(EnemyArchetypeData archetype, GameObject flandersPrefab)
        {
            if (archetype == null) return false;
            EnemyWaveSpawner spawner = UnityEngine.Object.FindFirstObjectByType<EnemyWaveSpawner>();
            if (spawner == null) return false;

            bool changed = false;
            if (spawner.chainsawBoss != archetype)
            {
                spawner.chainsawBoss = archetype;
                changed = true;
            }

            MercenaryEnemy bossComp = flandersPrefab != null ? flandersPrefab.GetComponent<MercenaryEnemy>() : null;
            if (bossComp != null && spawner.chainsawBossPrefab != bossComp)
            {
                spawner.chainsawBossPrefab = bossComp;
                changed = true;
            }

            if (changed)
            {
                EditorUtility.SetDirty(spawner);
                Scene scene = spawner.gameObject.scene;
                if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);
            }
            return changed;
        }

        private static Vector3 RaycastGround(Vector3 probePos)
        {
            Vector3 start = new Vector3(probePos.x, probePos.y + 15f, probePos.z);
            RaycastHit[] hits = Physics.RaycastAll(start, Vector3.down, 45f, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].normal.y > 0.55f) return hits[i].point;
            }
            return probePos;
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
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

        private static AnimationClip GetClip(Dictionary<string, AnimationClip> clips, string key)
        {
            return clips.TryGetValue(key, out AnimationClip clip) ? clip : null;
        }

        private static AnimatorState AddState(AnimatorStateMachine sm, string name, AnimationClip clip, Vector3 pos, float speed)
        {
            AnimatorState state = sm.AddState(name, pos);
            state.motion = clip;
            state.speed = speed;
            state.writeDefaultValues = true;
            return state;
        }

        private static void AddDirectTransition(AnimatorState from, AnimatorState to, float duration, params (AnimatorConditionMode mode, float threshold, string param)[] conditions)
        {
            AnimatorStateTransition tr = from.AddTransition(to);
            tr.hasExitTime = false;
            tr.duration = duration;
            tr.hasFixedDuration = true;
            for (int i = 0; i < conditions.Length; i++) tr.AddCondition(conditions[i].mode, conditions[i].threshold, conditions[i].param);
        }

        private static void AddExitTransition(AnimatorState from, AnimatorState to, float exitTime, float duration, params (AnimatorConditionMode mode, float threshold, string param)[] conditions)
        {
            AnimatorStateTransition tr = from.AddTransition(to);
            tr.hasExitTime = true;
            tr.exitTime = exitTime;
            tr.duration = duration;
            tr.hasFixedDuration = true;
            for (int i = 0; i < conditions.Length; i++) tr.AddCondition(conditions[i].mode, conditions[i].threshold, conditions[i].param);
        }

        private static void AddAnyTransition(AnimatorStateMachine sm, AnimatorState to, float duration, bool canTransitionToSelf, params (AnimatorConditionMode mode, float threshold, string param)[] conditions)
        {
            AnimatorStateTransition tr = sm.AddAnyStateTransition(to);
            tr.hasExitTime = false;
            tr.duration = duration;
            tr.hasFixedDuration = true;
            tr.canTransitionToSelf = canTransitionToSelf;
            for (int i = 0; i < conditions.Length; i++) tr.AddCondition(conditions[i].mode, conditions[i].threshold, conditions[i].param);
        }
    }
}
#endif
