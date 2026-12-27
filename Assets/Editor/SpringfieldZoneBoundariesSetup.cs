#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using SimpsonsMercenaries.Audio;
using SimpsonsMercenaries.Core;
using SimpsonsMercenaries.Data;
using SimpsonsMercenaries.Enemies;
using SimpsonsMercenaries.Menu;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace SimpsonsMercenaries.Editor
{
    /*Crea límites de las 5 zonas:
    - Avenida Siempreviva
    - Garage de la Planta Nuclear
    - Escuela
    - Krusty Burger
    - Kwik E Mart*/
    public static class SpringfieldZoneBoundariesSetup
    {
        private const string RootObjectName = "SpringfieldZoneColliders";

        private readonly struct ZoneSpec
        {
            public readonly int number;
            public readonly string objectName;
            public readonly string displayName;
            public readonly float minX;
            public readonly float maxX;
            public readonly float minZ;
            public readonly float maxZ;
            public readonly float centerY;
            public readonly float wallHeight;
            public readonly Color gizmoColor;

            public ZoneSpec(
                int number,
                string objectName,
                string displayName,
                float minX,
                float maxX,
                float minZ,
                float maxZ,
                float centerY,
                float wallHeight,
                Color gizmoColor)
            {
                this.number = number;
                this.objectName = objectName;
                this.displayName = displayName;
                this.minX = minX;
                this.maxX = maxX;
                this.minZ = minZ;
                this.maxZ = maxZ;
                this.centerY = centerY;
                this.wallHeight = wallHeight;
                this.gizmoColor = gizmoColor;
            }
        }

        private static readonly ZoneSpec[] SpringfieldZones =
        {
            new ZoneSpec(
                1,
                "Zone1_EvergreenTerrace",
                "Evergreen Terrace (Simpsons & Flanders)",
                minX: -288f, maxX: -202f,
                minZ: 149f,  maxZ: 214f,
                centerY: 11f, wallHeight: 24f,
                gizmoColor: new Color(1f, 0.85f, 0.15f, 0.9f)),

            new ZoneSpec(
                2,
                "Zone2_PowerPlantParking",
                "Power Plant Parking",
                minX: -65f,  maxX: 15f,
                minZ: -348f, maxZ: -246f,
                centerY: 10f, wallHeight: 24f,
                gizmoColor: new Color(1f, 0.30f, 0.75f, 0.9f)),

            new ZoneSpec(
                3,
                "Zone3_SpringfieldSchool",
                "Springfield Elementary School",
                minX: -6f,   maxX: 161f,
                minZ: 552f,  maxZ: 643f,
                centerY: 12f, wallHeight: 26f,
                gizmoColor: new Color(1f, 0.55f, 0.15f, 0.9f)),

            new ZoneSpec(
                4,
                "Zone4_KrustyBurgerAndGasGraveyard",
                "Krusty Burger & Gas Station (Graveyard)",
                minX: -388f, maxX: -293f,
                minZ: -152f, maxZ: -94f,
                centerY: 12f, wallHeight: 26f,
                gizmoColor: new Color(1f, 0.25f, 0.25f, 0.9f)),

            new ZoneSpec(
                5,
                "Zone5_KwikEMartAndGas",
                "Kwik-E-Mart & Gas Station",
                minX: -276f, maxX: -176f,
                minZ: 262f,  maxZ: 337f,
                centerY: 12f, wallHeight: 26f,
                gizmoColor: new Color(0.20f, 0.95f, 0.45f, 0.9f)),
        };

        [MenuItem("Simpsons Mercenaries/Setup 5 Springfield Zone Colliders", priority = 15)]
        public static void SetupFiveZoneColliders()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
            {
                Debug.LogError("[SpringfieldZoneBoundariesSetup] No active scene loaded.");
                return;
            }

            GameObject existingRoot = GameObject.Find(RootObjectName);
            if (existingRoot != null)
            {
                Undo.DestroyObjectImmediate(existingRoot);
            }

            GameObject root = new GameObject(RootObjectName);
            Undo.RegisterCreatedObjectUndo(root, "Create 5 Springfield Zone Colliders");
            root.transform.position = Vector3.zero;
            root.transform.rotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            for (int i = 0; i < SpringfieldZones.Length; i++)
            {
                ZoneSpec spec = SpringfieldZones[i];
                GameObject zoneObj = new GameObject(spec.objectName);
                zoneObj.transform.SetParent(root.transform, false);

                ZoneBoundaryVolume volume = zoneObj.AddComponent<ZoneBoundaryVolume>();
                volume.zoneNumber = spec.number;
                volume.zoneName = spec.displayName;
                volume.minX = spec.minX;
                volume.maxX = spec.maxX;
                volume.minZ = spec.minZ;
                volume.maxZ = spec.maxZ;
                volume.centerY = spec.centerY;
                volume.wallHeight = spec.wallHeight;
                volume.wallThickness = 2f;
                volume.gizmoColor = spec.gizmoColor;
                volume.drawGizmosAlways = true;
                volume.RebuildWalls();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = root;
            EditorGUIUtility.PingObject(root);

            Debug.Log($"[SpringfieldZoneBoundariesSetup] Created {SpringfieldZones.Length} invisible collider zones under '{RootObjectName}'.");
        }
    }

    /*Creador de spawns de jugador y enemigos completamente editables */
    [InitializeOnLoad]
    public static class SpringfieldSpawnZonesSetup
    {
        private const string SessionKey = "SimpsonsMercenaries.SpringfieldSpawnZonesAutoSetup_v1";
        private const string SpringfieldScenePath = "Assets/Scenes/Springfield.unity";
        private const string PlayerSpawnChildName = "PlayerSpawnPoint";
        private const string ZombieZonesContainerName = "ZombieSpawnZones";
        private const string GameManagerObjectName = "MercenariesGameManager";

        private static readonly Vector2[] SpawnZoneNormalizedCoords =
        {
            new Vector2(0.16f, 0.84f),
            new Vector2(0.84f, 0.84f),
            new Vector2(0.16f, 0.16f),
            new Vector2(0.84f, 0.16f),
            new Vector2(0.14f, 0.50f),
            new Vector2(0.86f, 0.50f)
        };

        private static readonly string[] SpawnZoneNames =
        {
            "ZombieSpawnZone_NW",
            "ZombieSpawnZone_NE",
            "ZombieSpawnZone_SW",
            "ZombieSpawnZone_SE",
            "ZombieSpawnZone_West",
            "ZombieSpawnZone_East"
        };

        static SpringfieldSpawnZonesSetup()
        {
            EditorApplication.update -= AutoEnsureSpringfieldSpawnZones;
            EditorApplication.update += AutoEnsureSpringfieldSpawnZones;
        }

        private static void AutoEnsureSpringfieldSpawnZones()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }

            EditorApplication.update -= AutoEnsureSpringfieldSpawnZones;

            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
            {
                return;
            }

            if (SessionState.GetBool(SessionKey, false)) return;
            SessionState.SetBool(SessionKey, true);

            if (!File.Exists(SpringfieldScenePath)) return;

            string yaml = File.ReadAllText(SpringfieldScenePath);
            bool alreadyConfigured = yaml.Contains("ZombieSpawnZone") && yaml.Contains(PlayerSpawnChildName);
            if (!alreadyConfigured)
            {
                SetupSpringfieldSpawnZonesNonDestructively();
            }
        }

        [MenuItem("Simpsons Mercenaries/Setup Springfield Player & Zombie Spawn Zones (All 5 Zones)", priority = 17)]
        public static void MenuSetupSpringfieldSpawnZones()
        {
            if (!File.Exists(SpringfieldScenePath))
            {
                Debug.LogError($"[SpringfieldSpawnZonesSetup] Could not find '{SpringfieldScenePath}'.");
                return;
            }

            Scene active = SceneManager.GetActiveScene();
            if (!string.Equals(active.path, SpringfieldScenePath, System.StringComparison.OrdinalIgnoreCase))
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    return;
                }
                active = EditorSceneManager.OpenScene(SpringfieldScenePath, OpenSceneMode.Single);
            }

            PopulateSpringfieldZonesAndManager(active, rebuildExistingSpawnZones: true);
            EditorSceneManager.SaveScene(active);
            Debug.Log("[SpringfieldSpawnZonesSetup] Rebuilt PlayerSpawnPoint & 6 ZombieSpawnZones for all 5 Springfield zones and wired MercenariesGameManager.");
        }

        private static void SetupSpringfieldSpawnZonesNonDestructively()
        {
            Scene previousActive = SceneManager.GetActiveScene();
            bool springfieldAlreadyOpen = string.Equals(previousActive.path, SpringfieldScenePath, System.StringComparison.OrdinalIgnoreCase);

            if (springfieldAlreadyOpen)
            {
                PopulateSpringfieldZonesAndManager(previousActive, rebuildExistingSpawnZones: false);
                EditorSceneManager.SaveScene(previousActive);
                Debug.Log("[SpringfieldSpawnZonesSetup] Auto-populated PlayerSpawnPoint & ZombieSpawnZones across all 5 zones in active Springfield.unity.");
                return;
            }

            Scene spScene = EditorSceneManager.OpenScene(SpringfieldScenePath, OpenSceneMode.Additive);
            if (!spScene.IsValid()) return;

            try
            {
                SceneManager.SetActiveScene(spScene);
                PopulateSpringfieldZonesAndManager(spScene, rebuildExistingSpawnZones: false);
                EditorSceneManager.SaveScene(spScene);
                Debug.Log("[SpringfieldSpawnZonesSetup] Auto-populated PlayerSpawnPoint & ZombieSpawnZones in Springfield.unity additively (without disturbing your open scene).");
            }
            finally
            {
                if (previousActive.IsValid())
                {
                    SceneManager.SetActiveScene(previousActive);
                }
                EditorSceneManager.CloseScene(spScene, true);
            }
        }

        private static void PopulateSpringfieldZonesAndManager(Scene spScene, bool rebuildExistingSpawnZones)
        {
            Physics.SyncTransforms();

            ZoneBoundaryVolume[] zones = FindComponentsInScene<ZoneBoundaryVolume>(spScene);
            if (zones.Length == 0)
            {
                Debug.LogWarning("[SpringfieldSpawnZonesSetup] No ZoneBoundaryVolume objects found in Springfield.unity. Run 'Setup 5 Springfield Zone Colliders' first.");
                return;
            }

            int totalZombieZonesCreated = 0;

            for (int i = 0; i < zones.Length; i++)
            {
                ZoneBoundaryVolume zone = zones[i];
                if (zone == null) continue;

                Transform existingPlayerSpawn = zone.transform.Find(PlayerSpawnChildName);
                if (existingPlayerSpawn == null || rebuildExistingSpawnZones)
                {
                    if (existingPlayerSpawn != null)
                    {
                        UnityEngine.Object.DestroyImmediate(existingPlayerSpawn.gameObject);
                    }

                    var ptGo = new GameObject(PlayerSpawnChildName);
                    ptGo.transform.SetParent(zone.transform, false);

                    Vector3 spawnPos;
                    Quaternion spawnRot = Quaternion.identity;

                    if (zone.zoneNumber == 1)
                    {
                        spawnPos = new Vector3(-229.02f, 3.42f, 179.66f);
                        spawnRot = Quaternion.Euler(0f, 180f, 0f);
                    }
                    else
                    {
                        spawnPos = FindGroundedZonePoint(zone, zone.Center.x, zone.Center.z, checkStandingClearance: true);
                    }

                    ptGo.transform.position = spawnPos;
                    ptGo.transform.rotation = spawnRot;
                    zone.playerSpawnPoint = ptGo.transform;
                }
                else if (zone.playerSpawnPoint == null)
                {
                    zone.playerSpawnPoint = existingPlayerSpawn;
                }

                Transform existingContainer = zone.transform.Find(ZombieZonesContainerName);
                if (existingContainer == null || rebuildExistingSpawnZones)
                {
                    if (existingContainer != null)
                    {
                        UnityEngine.Object.DestroyImmediate(existingContainer.gameObject);
                    }

                    var containerGo = new GameObject(ZombieZonesContainerName);
                    containerGo.transform.SetParent(zone.transform, false);
                    containerGo.transform.localPosition = Vector3.zero;
                    containerGo.transform.localRotation = Quaternion.identity;

                    zone.zombieSpawnZones = new List<ZombieSpawnZone>();

                    float marginX = Mathf.Min(9f, zone.Width * 0.14f);
                    float marginZ = Mathf.Min(9f, zone.Depth * 0.14f);
                    float minX = zone.minX + marginX;
                    float maxX = zone.maxX - marginX;
                    float minZ = zone.minZ + marginZ;
                    float maxZ = zone.maxZ - marginZ;

                    for (int s = 0; s < SpawnZoneNormalizedCoords.Length; s++)
                    {
                        float x = Mathf.Lerp(minX, maxX, SpawnZoneNormalizedCoords[s].x);
                        float z = Mathf.Lerp(minZ, maxZ, SpawnZoneNormalizedCoords[s].y);
                        Vector3 groundPos = FindGroundedZonePoint(zone, x, z, checkStandingClearance: false);

                        var zszGo = new GameObject(SpawnZoneNames[s]);
                        zszGo.transform.SetParent(containerGo.transform, true);
                        zszGo.transform.position = groundPos;
                        zszGo.transform.rotation = Quaternion.identity;

                        ZombieSpawnZone zsz = zszGo.AddComponent<ZombieSpawnZone>();
                        zsz.zoneId = zone.ZoneId;
                        zsz.areaSize = new Vector3(10f, 3f, 10f);
                        zsz.gizmoColor = new Color(1f, 0.22f, 0.18f, 0.9f);
                        zsz.drawGizmosAlways = true;

                        zone.zombieSpawnZones.Add(zsz);
                        totalZombieZonesCreated++;
                    }
                }
                else
                {
                    zone.zombieSpawnZones = new List<ZombieSpawnZone>(existingContainer.GetComponentsInChildren<ZombieSpawnZone>(true));
                    totalZombieZonesCreated += zone.zombieSpawnZones.Count;
                }

                EditorUtility.SetDirty(zone);
            }

            EnsureGameManagerInSpringfield(spScene);
            EditorSceneManager.MarkSceneDirty(spScene);

            Debug.Log($"[SpringfieldSpawnZonesSetup] Configured {zones.Length} Springfield zones with {totalZombieZonesCreated} ZombieSpawnZones and PlayerSpawnPoints.");
        }

        private static void EnsureGameManagerInSpringfield(Scene spScene)
        {
            MercenariesGameManager[] existingGms = FindComponentsInScene<MercenariesGameManager>(spScene);
            MercenariesGameManager gm;
            if (existingGms.Length > 0 && existingGms[0] != null)
            {
                gm = existingGms[0];
            }
            else
            {
                var gmGo = new GameObject(GameManagerObjectName);
                SceneManager.MoveGameObjectToScene(gmGo, spScene);
                gm = gmGo.AddComponent<MercenariesGameManager>();
            }

            if (gm.player == null)
            {
                SimpsonsMercenaries.Player.RE4PlayerController[] players = FindComponentsInScene<SimpsonsMercenaries.Player.RE4PlayerController>(spScene);
                if (players.Length > 0) gm.player = players[0];
            }

            if (gm.spawner == null)
            {
                EnemyWaveSpawner[] spawners = FindComponentsInScene<EnemyWaveSpawner>(spScene);
                if (spawners.Length > 0) gm.spawner = spawners[0];
            }

            if (gm.rosterProfiles == null) gm.rosterProfiles = new List<CharacterProfile>();
            string[] guids = AssetDatabase.FindAssets("t:CharacterProfile", new[] { "Assets" });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                CharacterProfile profile = AssetDatabase.LoadAssetAtPath<CharacterProfile>(path);
                if (profile != null && !gm.rosterProfiles.Contains(profile))
                {
                    gm.rosterProfiles.Add(profile);
                }
            }

            EditorUtility.SetDirty(gm);
        }

        private static Vector3 FindGroundedZonePoint(ZoneBoundaryVolume zone, float targetX, float targetZ, bool checkStandingClearance)
        {
            float[] radii = { 0f, 5f, 10f, 16f };
            for (int r = 0; r < radii.Length; r++)
            {
                int steps = r == 0 ? 1 : 8;
                for (int s = 0; s < steps; s++)
                {
                    float angle = (s / (float)steps) * Mathf.PI * 2f;
                    float x = Mathf.Clamp(targetX + Mathf.Cos(angle) * radii[r], zone.minX + 5f, zone.maxX - 5f);
                    float z = Mathf.Clamp(targetZ + Mathf.Sin(angle) * radii[r], zone.minZ + 5f, zone.maxZ - 5f);

                    Vector3 navProbe = new Vector3(x, 3.5f, z);
                    if (NavMesh.SamplePosition(navProbe, out NavMeshHit navHit, 12f, NavMesh.AllAreas) &&
                        zone.ContainsPoint(navHit.position))
                    {
                        if (!checkStandingClearance ||
                            !Physics.CheckCapsule(navHit.position + Vector3.up * 0.5f, navHit.position + Vector3.up * 1.65f, 0.35f, ~0, QueryTriggerInteraction.Ignore))
                        {
                            return navHit.position + Vector3.up * 0.08f;
                        }
                    }

                    Vector3 rayOrigin = new Vector3(x, zone.centerY + zone.wallHeight, z);
                    RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, zone.wallHeight * 2.5f + 40f, ~0, QueryTriggerInteraction.Ignore);
                    if (hits != null && hits.Length > 0)
                    {
                        System.Array.Sort(hits, (a, b) => a.point.y.CompareTo(b.point.y));
                        for (int h = 0; h < hits.Length; h++)
                        {
                            if (hits[h].collider == null) continue;
                            if (hits[h].collider.GetComponentInParent<ZoneBoundaryVolume>() != null) continue;
                            if (hits[h].point.y > -5f && hits[h].point.y < zone.centerY + 6f)
                            {
                                Vector3 candidate = hits[h].point + Vector3.up * 0.1f;
                                if (!checkStandingClearance ||
                                    !Physics.CheckCapsule(candidate + Vector3.up * 0.5f, candidate + Vector3.up * 1.65f, 0.35f, ~0, QueryTriggerInteraction.Ignore))
                                {
                                    return candidate;
                                }
                            }
                        }
                    }
                }
            }

            return new Vector3(targetX, 3.5f, targetZ);
        }

        private static T[] FindComponentsInScene<T>(Scene scene) where T : Component
        {
            var list = new List<T>();
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] == null) continue;
                list.AddRange(roots[i].GetComponentsInChildren<T>(true));
            }
            return list.ToArray();
        }
    }

    /*Mantiene el Diorama del menú hecho con animaciones puestas de Homero y los Zombies */
    [InitializeOnLoad]
    public static class MenuSceneSetup
    {
        private const string SessionKey = "SimpsonsMercenaries.MenuSceneAutoSetup_v1";
        private const string MenuScenePath = "Assets/Scenes/Menu.unity";
        private const string SpringfieldScenePath = "Assets/Scenes/Springfield.unity";

        private const string HomerPrefabPath = "Assets/Characters/Homer/homer.prefab";
        private const string PistolPrefabPath = "Assets/Characters/Homer/Blacktail/Pistol.prefab";
        private const string ZombiePrefabPath = "Assets/NPCs/Zombies/Zombie.prefab";
        private const string SimpsonsFontPath = "Assets/FinkHeavy Regular/Simpsonfont DEMO.otf";
        private const string UiFontPath = "Assets/FinkHeavy Regular/FinkHeavy Regular.ttf";
        private const string HudThemePath = "Assets/Resources/MercenariesHudTheme.asset";
        private const string AsphaltMatPath = "Assets/Scenes/MenuBackdrop_Asphalt.mat";

        private const string DioramaRootName = "MenuDiorama";
        private const string MenuUiRootName = "MainMenuSystem";
        private const string MenuAudioRootName = "MenuAudioManager";

        private static readonly Vector3[] ZombieRingPositions =
        {
            new Vector3(0.62f, 0f, -1.55f),
            new Vector3(-0.62f, 0f, -1.18f),
            new Vector3(1.88f, 0f, -1.08f),
            new Vector3(-1.22f, 0f, 0.12f),
            new Vector3(2.22f, 0f, 0.28f),
            new Vector3(-1.55f, 0f, -2.38f),
            new Vector3(2.62f, 0f, -2.18f),
            new Vector3(2.02f, 0f, 1.52f)
        };

        static MenuSceneSetup()
        {
            EditorApplication.update -= AutoEnsureMenuSetup;
            EditorApplication.update += AutoEnsureMenuSetup;
        }

        private static void AutoEnsureMenuSetup()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }

            EditorApplication.update -= AutoEnsureMenuSetup;

            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
            {
                return;
            }

            if (SessionState.GetBool(SessionKey, false)) return;
            SessionState.SetBool(SessionKey, true);

            EnsureBuildSettingsConfigured(logChanges: true);

            if (!File.Exists(MenuScenePath)) return;

            string sceneYaml = File.ReadAllText(MenuScenePath);
            bool alreadyBuilt = sceneYaml.Contains(DioramaRootName) && sceneYaml.Contains(MenuUiRootName);
            if (!alreadyBuilt)
            {
                BuildMenuSceneNonDestructively();
            }
        }

        [MenuItem("Simpsons Mercenaries/Setup Menu Scene (3D Diorama, UI & Build Settings)", priority = 16)]
        public static void MenuSetupMenuSceneAndOpen()
        {
            EnsureBuildSettingsConfigured(logChanges: true);

            if (!File.Exists(MenuScenePath))
            {
                Debug.LogError($"[MenuSceneSetup] Could not find '{MenuScenePath}'. Create Menu.unity first.");
                return;
            }

            Scene active = SceneManager.GetActiveScene();
            if (!string.Equals(active.path, MenuScenePath, System.StringComparison.OrdinalIgnoreCase))
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    return;
                }
                active = EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
            }

            PopulateMenuScene(active);
            EditorSceneManager.SaveScene(active);
            Debug.Log("[MenuSceneSetup] Rebuilt and saved Menu.unity with 3D Homer + Zombies diorama, Simpsons font UI, and Build Settings.");
        }

        [MenuItem("Simpsons Mercenaries/Menu Testing/Unlock All 5 Characters", priority = 50)]
        public static void MenuUnlockAllCharacters()
        {
            MercenariesGameSession.UnlockAllCharactersForTesting();
            Debug.Log("[MenuSceneSetup] Unlocked all 5 characters (Homer, Marge, Bart, Apu, Lisa) for testing.");
        }

        [MenuItem("Simpsons Mercenaries/Menu Testing/Reset Character Unlocks (Homer Only)", priority = 51)]
        public static void MenuResetCharacterUnlocks()
        {
            MercenariesGameSession.ResetAllProgression();
            Debug.Log("[MenuSceneSetup] Reset character progression: only Homer is unlocked now (get 5★ with each character to unlock the next).");
        }

        private static void BuildMenuSceneNonDestructively()
        {
            Scene previousActive = SceneManager.GetActiveScene();
            bool menuAlreadyOpen = string.Equals(previousActive.path, MenuScenePath, System.StringComparison.OrdinalIgnoreCase);

            if (menuAlreadyOpen)
            {
                PopulateMenuScene(previousActive);
                EditorSceneManager.SaveScene(previousActive);
                Debug.Log("[MenuSceneSetup] Auto-populated active Menu.unity with 3D Homer + Zombies diorama and UI.");
                return;
            }

            Scene menuScene = EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Additive);
            if (!menuScene.IsValid()) return;

            try
            {
                SceneManager.SetActiveScene(menuScene);
                PopulateMenuScene(menuScene);
                EditorSceneManager.SaveScene(menuScene);
                Debug.Log("[MenuSceneSetup] Auto-populated Menu.unity additively (without disturbing your open scene).");
            }
            finally
            {
                if (previousActive.IsValid())
                {
                    SceneManager.SetActiveScene(previousActive);
                }
                EditorSceneManager.CloseScene(menuScene, true);
            }
        }

        public static void EnsureBuildSettingsConfigured(bool logChanges)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool changed = false;

            bool hasMenu = File.Exists(MenuScenePath);
            bool hasSpringfield = File.Exists(SpringfieldScenePath);

            if (hasMenu)
            {
                int menuIdx = scenes.FindIndex(s => string.Equals(s.path, MenuScenePath, System.StringComparison.OrdinalIgnoreCase));
                if (menuIdx < 0)
                {
                    scenes.Insert(0, new EditorBuildSettingsScene(MenuScenePath, true));
                    changed = true;
                }
                else
                {
                    if (!scenes[menuIdx].enabled)
                    {
                        scenes[menuIdx].enabled = true;
                        changed = true;
                    }
                    if (menuIdx != 0)
                    {
                        var item = scenes[menuIdx];
                        scenes.RemoveAt(menuIdx);
                        scenes.Insert(0, item);
                        changed = true;
                    }
                }
            }

            if (hasSpringfield)
            {
                int spIdx = scenes.FindIndex(s => string.Equals(s.path, SpringfieldScenePath, System.StringComparison.OrdinalIgnoreCase));
                int desiredIdx = hasMenu ? 1 : 0;
                if (spIdx < 0)
                {
                    scenes.Insert(Mathf.Min(desiredIdx, scenes.Count), new EditorBuildSettingsScene(SpringfieldScenePath, true));
                    changed = true;
                }
                else if (!scenes[spIdx].enabled)
                {
                    scenes[spIdx].enabled = true;
                    changed = true;
                }
            }

            if (changed)
            {
                EditorBuildSettings.scenes = scenes.ToArray();
                if (logChanges)
                {
                    Debug.Log("[MenuSceneSetup] Updated Build Settings: Menu.unity (0) -> Springfield.unity (1).");
                }
            }
        }

        private static void PopulateMenuScene(Scene menuScene)
        {
            MercenariesHudTheme theme = MercenariesHudThemeSetup.RebuildHudThemeAsset(logResult: false);

            DestroySceneRootByName(menuScene, DioramaRootName);
            DestroySceneRootByName(menuScene, MenuUiRootName);
            DestroySceneRootByName(menuScene, MenuAudioRootName);

            Camera menuCam = FindSceneCamera(menuScene);
            if (menuCam == null)
            {
                var camGo = new GameObject("Main Camera");
                SceneManager.MoveGameObjectToScene(camGo, menuScene);
                camGo.tag = "MainCamera";
                menuCam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }

            Vector3 camPos = new Vector3(-0.42f, 1.44f, 3.05f);
            Vector3 lookTarget = new Vector3(0.12f, 1.24f, 0.20f);
            menuCam.transform.position = camPos;
            menuCam.transform.rotation = Quaternion.LookRotation((lookTarget - camPos).normalized, Vector3.up);
            menuCam.fieldOfView = 42f;
            menuCam.nearClipPlane = 0.1f;
            menuCam.farClipPlane = 80f;
            menuCam.clearFlags = CameraClearFlags.SolidColor;
            menuCam.backgroundColor = new Color(0.03f, 0.04f, 0.07f, 1f);

            var urpCamData = menuCam.GetComponent<UniversalAdditionalCameraData>();
            if (urpCamData == null) urpCamData = menuCam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            urpCamData.renderPostProcessing = true;

            Light dirLight = FindSceneDirectionalLight(menuScene);
            if (dirLight != null)
            {
                dirLight.color = new Color(0.62f, 0.74f, 0.96f);
                dirLight.intensity = 0.55f;
                dirLight.transform.rotation = Quaternion.Euler(32f, -145f, 0f);
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.11f, 0.14f, 0.22f);
            RenderSettings.ambientEquatorColor = new Color(0.08f, 0.09f, 0.12f);
            RenderSettings.ambientGroundColor = new Color(0.04f, 0.04f, 0.05f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.04f, 0.05f, 0.08f);
            RenderSettings.fogDensity = 0.075f;

            var dioramaRoot = new GameObject(DioramaRootName);
            SceneManager.MoveGameObjectToScene(dioramaRoot, menuScene);
            var dioramaCtrl = dioramaRoot.AddComponent<MenuDioramaController>();
            dioramaCtrl.menuCamera = menuCam;

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "MenuAsphaltFloor";
            ground.transform.SetParent(dioramaRoot.transform, false);
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
            Material asphaltMat = EnsureAsphaltMaterialAsset();
            if (asphaltMat != null)
            {
                ground.GetComponent<Renderer>().sharedMaterial = asphaltMat;
            }

            var keyLightGo = new GameObject("HomerKeySpot");
            keyLightGo.transform.SetParent(dioramaRoot.transform, false);
            keyLightGo.transform.position = new Vector3(-0.15f, 2.75f, 3.15f);
            keyLightGo.transform.LookAt(new Vector3(0.58f, 1.25f, 0.25f));
            Light keySpot = keyLightGo.AddComponent<Light>();
            keySpot.type = LightType.Spot;
            keySpot.color = new Color(1.0f, 0.93f, 0.78f);
            keySpot.intensity = 9.5f;
            keySpot.range = 14f;
            keySpot.spotAngle = 54f;
            keySpot.shadows = LightShadows.Soft;

            var rimBackGo = new GameObject("ZombieHorrorBacklight");
            rimBackGo.transform.SetParent(dioramaRoot.transform, false);
            rimBackGo.transform.position = new Vector3(0.85f, 2.35f, -2.65f);
            Light rimBack = rimBackGo.AddComponent<Light>();
            rimBack.type = LightType.Point;
            rimBack.color = new Color(1.0f, 0.26f, 0.12f);
            rimBack.intensity = 4.2f;
            rimBack.range = 14f;
            dioramaCtrl.dramaticAccentLight = rimBack;
            dioramaCtrl.accentLightBaseIntensity = 4.2f;

            var sideRimGo = new GameObject("SpringfieldNuclearRim");
            sideRimGo.transform.SetParent(dioramaRoot.transform, false);
            sideRimGo.transform.position = new Vector3(3.6f, 2.0f, -0.4f);
            Light sideRim = sideRimGo.AddComponent<Light>();
            sideRim.type = LightType.Point;
            sideRim.color = new Color(0.36f, 0.94f, 0.44f);
            sideRim.intensity = 2.6f;
            sideRim.range = 12f;

            GameObject homerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HomerPrefabPath);
            GameObject pistolPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PistolPrefabPath);
            dioramaCtrl.pistolPrefab = pistolPrefab;
            dioramaCtrl.rightHandBoneName = "Wrist_R";
            dioramaCtrl.pistolGripLocalOffset = Vector3.zero;
            dioramaCtrl.pistolGripLocalEuler = new Vector3(0f, 180f, -90f);

            Vector3 homerPos = new Vector3(0.58f, 0f, 0.25f);
            if (homerPrefab != null)
            {
                GameObject homerObj = (GameObject)PrefabUtility.InstantiatePrefab(homerPrefab, menuScene);
                homerObj.name = "MenuHomer3D";
                homerObj.transform.SetParent(dioramaRoot.transform, true);
                homerObj.transform.position = homerPos;

                Vector3 toCam = camPos - homerPos;
                toCam.y = 0f;
                homerObj.transform.rotation = Quaternion.LookRotation(toCam.normalized, Vector3.up);

                global::Character charComp = homerObj.GetComponentInChildren<global::Character>(true);
                if (charComp != null) charComp.enabled = false;

                if (pistolPrefab != null)
                {
                    Transform wristR = FindChildRecursive(homerObj.transform, "Wrist_R");
                    if (wristR != null)
                    {
                        var mount = new GameObject("MenuPistolMount").transform;
                        mount.SetParent(wristR, false);
                        Vector3 lossy = wristR.lossyScale;
                        Vector3 invScale = new Vector3(
                            Mathf.Abs(lossy.x) > 0.0001f ? 1f / lossy.x : 1f,
                            Mathf.Abs(lossy.y) > 0.0001f ? 1f / lossy.y : 1f,
                            Mathf.Abs(lossy.z) > 0.0001f ? 1f / lossy.z : 1f);
                        mount.localScale = invScale;
                        mount.localPosition = Vector3.zero;
                        mount.localEulerAngles = new Vector3(0f, 180f, -90f);

                        GameObject pistolInst = (GameObject)PrefabUtility.InstantiatePrefab(pistolPrefab, menuScene);
                        pistolInst.name = "MenuBlacktailPistol";
                        pistolInst.transform.SetParent(mount, false);
                        pistolInst.transform.localPosition = Vector3.zero;
                        pistolInst.transform.localRotation = Quaternion.identity;
                        pistolInst.transform.localScale = Vector3.one;
                    }
                }

                dioramaCtrl.homerInstance = homerObj;
            }
            else
            {
                Debug.LogWarning($"[MenuSceneSetup] Homer prefab not found at '{HomerPrefabPath}'.");
            }

            GameObject zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ZombiePrefabPath);
            dioramaCtrl.zombieInstances = new List<GameObject>();

            if (zombiePrefab != null)
            {
                for (int i = 0; i < ZombieRingPositions.Length; i++)
                {
                    GameObject zObj = (GameObject)PrefabUtility.InstantiatePrefab(zombiePrefab, menuScene);
                    zObj.name = $"MenuZombie3D_{i + 1}";
                    zObj.transform.SetParent(dioramaRoot.transform, true);
                    zObj.transform.position = ZombieRingPositions[i];

                    Vector3 toHomer = homerPos - ZombieRingPositions[i];
                    toHomer.y = 0f;
                    zObj.transform.rotation = Quaternion.LookRotation(toHomer.normalized, Vector3.up);

                    MercenaryEnemy enemy = zObj.GetComponent<MercenaryEnemy>();
                    if (enemy != null) enemy.enabled = false;

                    ZombieAnimatorBridge bridge = zObj.GetComponent<ZombieAnimatorBridge>();
                    if (bridge != null) bridge.enabled = false;

                    NavMeshAgent agent = zObj.GetComponent<NavMeshAgent>();
                    if (agent != null) agent.enabled = false;

                    ZombieSkinController skin = zObj.GetComponentInChildren<ZombieSkinController>(true);
                    if (skin != null && skin.SkinCount > 0)
                    {
                        skin.randomizeOnSpawn = false;
                        skin.defaultSkinIndex = i % skin.SkinCount;
                        skin.ApplySkin(skin.defaultSkinIndex, notify: false);
                    }

                    dioramaCtrl.zombieInstances.Add(zObj);
                }
            }
            else
            {
                Debug.LogWarning($"[MenuSceneSetup] Zombie prefab not found at '{ZombiePrefabPath}'.");
            }

            var menuUiGo = new GameObject(MenuUiRootName);
            SceneManager.MoveGameObjectToScene(menuUiGo, menuScene);
            var menuCtrl = menuUiGo.AddComponent<MainMenuController>();
            menuCtrl.theme = theme != null ? theme : AssetDatabase.LoadAssetAtPath<MercenariesHudTheme>(HudThemePath);
            menuCtrl.simpsonsTitleFont = AssetDatabase.LoadAssetAtPath<Font>(SimpsonsFontPath);
            menuCtrl.uiFont = AssetDatabase.LoadAssetAtPath<Font>(UiFontPath);
            menuCtrl.diorama = dioramaCtrl;

            var audioGo = new GameObject(MenuAudioRootName);
            SceneManager.MoveGameObjectToScene(audioGo, menuScene);
            audioGo.AddComponent<ProceduralAudioManager>();

            EditorSceneManager.MarkSceneDirty(menuScene);
        }

        private static Material EnsureAsphaltMaterialAsset()
        {
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(AsphaltMatPath);
            if (existing != null) return existing;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) return null;

            Material mat = new Material(shader);
            Color darkAsphalt = new Color(0.08f, 0.085f, 0.10f, 1f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", darkAsphalt);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", darkAsphalt);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.35f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.05f);

            AssetDatabase.CreateAsset(mat, AsphaltMatPath);
            AssetDatabase.SaveAssets();
            return mat;
        }

        private static void DestroySceneRootByName(Scene scene, string rootName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null && roots[i].name == rootName)
                {
                    Object.DestroyImmediate(roots[i]);
                }
            }
        }

        private static Camera FindSceneCamera(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Camera cam = roots[i].GetComponentInChildren<Camera>(true);
                if (cam != null) return cam;
            }
            return null;
        }

        private static Light FindSceneDirectionalLight(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Light[] lights = roots[i].GetComponentsInChildren<Light>(true);
                for (int j = 0; j < lights.Length; j++)
                {
                    if (lights[j].type == LightType.Directional) return lights[j];
                }
            }
            return null;
        }

        private static Transform FindChildRecursive(Transform root, string exactName)
        {
            if (root == null) return null;
            if (root.name == exactName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindChildRecursive(root.GetChild(i), exactName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
#endif
