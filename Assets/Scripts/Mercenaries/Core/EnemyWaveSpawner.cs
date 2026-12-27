using System.Collections.Generic;
using SimpsonsMercenaries.Audio;
using SimpsonsMercenaries.Data;
using SimpsonsMercenaries.Enemies;
using SimpsonsMercenaries.Pickups;
using SimpsonsMercenaries.UI;
using UnityEngine;
using UnityEngine.AI;

namespace SimpsonsMercenaries.Core
{
    /*Manager de oledas y tipos de enemigos */
    [DefaultExecutionOrder(20)]
    public class EnemyWaveSpawner : MonoBehaviour
    {
        [Header("Arquetipos y Prefabs")]
        public EnemyArchetypeData standardGanado;
        public EnemyArchetypeData fastGanado;
        public EnemyArchetypeData chainsawBoss;
        public MercenaryEnemy enemyPrefab;
        public MercenaryEnemy chainsawBossPrefab;
        public LootPickup lootPickupPrefab;
        public WeaponData handGrenadeData;
        public WeaponData flashGrenadeData;

        [Header("Puntos de Spawn")]
        public List<Transform> spawnPoints = new List<Transform>();
        public int initialMaxAlive = 9;
        public int peakMaxAlive = 17;
        public float spawnInterval = 2.1f;
        public float minDistanceFromPlayer = 13f;
        public float maxDistanceFromPlayer = 68f;
        public int[] bossKillMilestones = new[] { 12, 28, 48, 70 };

        private readonly List<MercenaryEnemy> _aliveEnemies = new List<MercenaryEnemy>();
        private readonly HashSet<int> _triggeredMilestones = new HashSet<int>();
        private readonly HashSet<int> _countedDeadInstanceIds = new HashSet<int>();
        private readonly List<Transform> _generatedZonePoints = new List<Transform>();
        private readonly List<ZombieSpawnZone> _activeZombieSpawnZones = new List<ZombieSpawnZone>();
        private Transform _generatedPointsRoot;
        private ZoneBoundaryVolume _activeZone;
        private bool _configuredForZone;
        private bool _openingWaveSpawned;
        private Transform _playerTransform;
        private float _spawnTimer = 1.0f;
        private int _localTotalKills;

        public int AliveCount => _aliveEnemies.Count;
        public int TotalKillsTracked => MercenariesGameManager.Instance != null
            ? Mathf.Max(_localTotalKills, MercenariesGameManager.Instance.TotalKills)
            : _localTotalKills;

        private void OnEnable()
        {
            MercenaryEnemy.OnAnyEnemyDied -= HandleAnyEnemyDied;
            MercenaryEnemy.OnAnyEnemyDied += HandleAnyEnemyDied;
        }

        private void OnDisable()
        {
            MercenaryEnemy.OnAnyEnemyDied -= HandleAnyEnemyDied;
        }

        private void Start()
        {
            var player = FindFirstObjectByType<SimpsonsMercenaries.Player.RE4PlayerController>();
            if (player != null) _playerTransform = player.transform;

            if (!_configuredForZone)
            {
                TryAutoConfigureForSelectedZone();
            }

            if (!_openingWaveSpawned)
            {
                SpawnOpeningWave();
            }
        }

        private void SpawnOpeningWave()
        {
            _openingWaveSpawned = true;
            int openingCount = Mathf.Min(5, initialMaxAlive);
            for (int i = 0; i < openingCount; i++)
            {
                SpawnEnemy(standardGanado);
            }
        }

        private void TryAutoConfigureForSelectedZone()
        {
            SpringfieldZoneId zoneId = MercenariesGameSession.LaunchedFromMenu
                ? MercenariesGameSession.SelectedZone
                : SpringfieldZoneId.EvergreenHouses;

            int targetZoneNum = MercenariesGameSession.GetZoneNumber(zoneId);
            ZoneBoundaryVolume[] allZones = FindObjectsByType<ZoneBoundaryVolume>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            ZoneBoundaryVolume matched = null;
            for (int i = 0; i < allZones.Length; i++)
            {
                if (allZones[i] != null && allZones[i].zoneNumber == targetZoneNum)
                {
                    matched = allZones[i];
                    break;
                }
            }

            if (matched != null)
            {
                Vector3 refPos = _playerTransform != null ? _playerTransform.position : matched.Center;
                ConfigureForZone(matched, refPos);
            }
        }


        public void ConfigureForZone(ZoneBoundaryVolume zone, Vector3 playerSpawnPos)
        {
            _activeZone = zone;
            _configuredForZone = true;
            _activeZombieSpawnZones.Clear();

            if (_playerTransform == null)
            {
                var player = FindFirstObjectByType<SimpsonsMercenaries.Player.RE4PlayerController>();
                if (player != null) _playerTransform = player.transform;
            }

            if (zone != null)
            {
                var seen = new HashSet<ZombieSpawnZone>();
                List<ZombieSpawnZone> zoneChildren = zone.GetZombieSpawnZones();
                for (int i = 0; i < zoneChildren.Count; i++)
                {
                    ZombieSpawnZone zsz = zoneChildren[i];
                    if (zsz != null && zsz.gameObject.activeInHierarchy && seen.Add(zsz))
                    {
                        _activeZombieSpawnZones.Add(zsz);
                    }
                }

                ZombieSpawnZone[] allSceneZones = FindObjectsByType<ZombieSpawnZone>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                for (int i = 0; i < allSceneZones.Length; i++)
                {
                    ZombieSpawnZone zsz = allSceneZones[i];
                    if (zsz != null && zsz.zoneId == zone.ZoneId && seen.Add(zsz))
                    {
                        _activeZombieSpawnZones.Add(zsz);
                    }
                }

                if (_activeZombieSpawnZones.Count == 0)
                {
                    List<Transform> existingInside = new List<Transform>();
                    for (int i = 0; i < spawnPoints.Count; i++)
                    {
                        if (spawnPoints[i] != null && zone.ContainsPoint(spawnPoints[i].position))
                        {
                            existingInside.Add(spawnPoints[i]);
                        }
                    }

                    if (existingInside.Count >= 4)
                    {
                        spawnPoints = existingInside;
                    }
                    else
                    {
                        BuildGeneratedSpawnPointsInZone(zone, existingInside);
                    }
                }

                CleanupDeadEntries();
                for (int i = 0; i < _aliveEnemies.Count; i++)
                {
                    MercenaryEnemy enemy = _aliveEnemies[i];
                    if (enemy == null || enemy.IsDead) continue;

                    bool outsideZone = !zone.ContainsPoint(enemy.transform.position);
                    bool tooClose = Vector3.Distance(enemy.transform.position, playerSpawnPos) < Mathf.Max(9f, minDistanceFromPlayer * 0.7f);
                    if (outsideZone || tooClose)
                    {
                        Vector3 newPos = PickSpawnPositionForPlayer(playerSpawnPos);
                        NavMeshAgent agent = enemy.GetComponent<NavMeshAgent>();
                        if (agent != null && agent.isOnNavMesh)
                        {
                            agent.Warp(newPos);
                        }
                        else
                        {
                            enemy.transform.position = newPos;
                        }
                    }
                }
            }
        }

        private void BuildGeneratedSpawnPointsInZone(ZoneBoundaryVolume zone, List<Transform> seedInside)
        {
            if (_generatedPointsRoot != null)
            {
                Destroy(_generatedPointsRoot.gameObject);
            }
            _generatedZonePoints.Clear();

            var rootGo = new GameObject($"GeneratedSpawnPoints_Zone{zone.zoneNumber}");
            rootGo.transform.SetParent(transform, false);
            _generatedPointsRoot = rootGo.transform;

            var newPoints = new List<Transform>(seedInside);
            float marginX = Mathf.Min(7f, zone.Width * 0.14f);
            float marginZ = Mathf.Min(7f, zone.Depth * 0.14f);
            float minX = zone.minX + marginX;
            float maxX = zone.maxX - marginX;
            float minZ = zone.minZ + marginZ;
            float maxZ = zone.maxZ - marginZ;

            const int cols = 4;
            const int rows = 4;
            for (int r = 0; r < rows; r++)
            {
                float tz = rows > 1 ? r / (float)(rows - 1) : 0.5f;
                for (int c = 0; c < cols; c++)
                {
                    float tx = cols > 1 ? c / (float)(cols - 1) : 0.5f;
                    float x = Mathf.Lerp(minX, maxX, tx);
                    float z = Mathf.Lerp(minZ, maxZ, tz);

                    if (TrySampleWalkablePointInZone(zone, x, z, out Vector3 navPos))
                    {
                        bool duplicate = false;
                        for (int k = 0; k < newPoints.Count; k++)
                        {
                            if ((newPoints[k].position - navPos).sqrMagnitude < 25f)
                            {
                                duplicate = true;
                                break;
                            }
                        }

                        if (!duplicate)
                        {
                            var pt = new GameObject($"Zone{zone.zoneNumber}_Spawn_{newPoints.Count + 1}").transform;
                            pt.SetParent(_generatedPointsRoot, false);
                            pt.position = navPos;
                            newPoints.Add(pt);
                            _generatedZonePoints.Add(pt);
                        }
                    }
                }
            }

            if (newPoints.Count > 0)
            {
                spawnPoints = newPoints;
            }
        }

        private static bool TrySampleWalkablePointInZone(ZoneBoundaryVolume zone, float x, float z, out Vector3 result)
        {
            float probeY = zone.centerY;
            if (Physics.Raycast(new Vector3(x, zone.centerY + zone.wallHeight, z), Vector3.down, out RaycastHit groundHit, zone.wallHeight * 2.5f + 40f, ~0, QueryTriggerInteraction.Ignore))
            {
                probeY = groundHit.point.y + 0.25f;
            }

            Vector3 probe = new Vector3(x, probeY, z);
            if (NavMesh.SamplePosition(probe, out NavMeshHit hit, 14f, NavMesh.AllAreas) && zone.ContainsPoint(hit.position))
            {
                result = hit.position;
                return true;
            }

            probe.y = 4f;
            if (NavMesh.SamplePosition(probe, out hit, 18f, NavMesh.AllAreas) && zone.ContainsPoint(hit.position))
            {
                result = hit.position;
                return true;
            }

            result = Vector3.zero;
            return false;
        }

        private void Update()
        {
            if (MercenariesGameManager.Instance != null && !MercenariesGameManager.Instance.IsGameplayActive) return;

            CleanupDeadEntries();

            int totalKills = TotalKillsTracked;
            int targetCap = Mathf.Clamp(initialMaxAlive + (totalKills / 6), initialMaxAlive, peakMaxAlive);

            if (_aliveEnemies.Count < targetCap)
            {
                _spawnTimer -= Time.deltaTime;
                if (_spawnTimer <= 0f)
                {
                    float dynamicInterval = Mathf.Lerp(spawnInterval, 1.05f, Mathf.Clamp01(totalKills / 45f));
                    _spawnTimer = dynamicInterval;

                    bool spawnFast = fastGanado != null && totalKills >= 5 && Random.value < Mathf.Lerp(0.2f, 0.48f, totalKills / 40f);
                    SpawnEnemy(spawnFast ? fastGanado : standardGanado);
                }
            }
        }

        public void NotifyKillMilestone(int totalKills)
        {
            if (chainsawBoss == null || bossKillMilestones == null) return;
            foreach (int milestone in bossKillMilestones)
            {
                if (totalKills >= milestone && !_triggeredMilestones.Contains(milestone))
                {
                    _triggeredMilestones.Add(milestone);
                    MercenaryEnemy spawnedBoss = SpawnEnemy(chainsawBoss);
                    ProceduralAudioManager.Instance?.PlayBossWarning();
                    string bossName = !string.IsNullOrWhiteSpace(chainsawBoss.displayName)
                        ? chainsawBoss.displayName.ToUpper()
                        : "CHAINSAW FLANDERS";
                    string msg = $"WARNING! {bossName} APPROACHING!";
                    Color col = new Color(1f, 0.18f, 0.12f);
                    if (MercenariesGameManager.Instance != null)
                    {
                        MercenariesGameManager.Instance.NotifyBanner(msg, col, 3.2f);
                    }
                    else
                    {
                        MercenariesHUD.ShowRuntimeBanner(msg, col, 3.2f);
                    }
                    Debug.Log($"[EnemyWaveSpawner] Kill milestone {milestone} reached ({totalKills} kills) -> Spawned boss '{(spawnedBoss != null ? spawnedBoss.name : "NULL")}'.");
                }
            }
        }

        public MercenaryEnemy SpawnEnemy(EnemyArchetypeData archetype)
        {
            if (archetype == null) return null;
            Vector3 spawnPos = PickSpawnPosition();

            MercenaryEnemy prefabToSpawn = null;
            if (archetype.customModelPrefab != null)
            {
                prefabToSpawn = archetype.customModelPrefab.GetComponent<MercenaryEnemy>();
            }
            if (prefabToSpawn == null && archetype.isMiniBoss && chainsawBossPrefab != null)
            {
                prefabToSpawn = chainsawBossPrefab;
            }
            if (prefabToSpawn == null)
            {
                prefabToSpawn = enemyPrefab;
            }

            MercenaryEnemy enemy;
            if (prefabToSpawn != null)
            {
                enemy = Instantiate(prefabToSpawn, spawnPos, Quaternion.identity);
            }
            else
            {
                var go = new GameObject($"Enemy_{archetype.displayName}");
                go.transform.position = spawnPos;
                var agent = go.AddComponent<NavMeshAgent>();
                agent.radius = archetype.isMiniBoss ? 0.55f : 0.42f;
                agent.height = archetype.isMiniBoss ? 2.2f : 1.9f;
                enemy = go.AddComponent<MercenaryEnemy>();
            }

            enemy.lootPickupPrefab = lootPickupPrefab;
            enemy.handGrenadeData = handGrenadeData;
            enemy.flashGrenadeData = flashGrenadeData;
            enemy.Initialize(archetype, _playerTransform);
            enemy.OnEnemyDied += HandleEnemyDied;

            _aliveEnemies.Add(enemy);
            return enemy;
        }

        private void HandleEnemyDied(MercenaryEnemy enemy)
        {
            _aliveEnemies.Remove(enemy);
            CountEnemyKillAndCheckMilestones(enemy);
        }

        private void HandleAnyEnemyDied(MercenaryEnemy enemy)
        {
            _aliveEnemies.Remove(enemy);
            CountEnemyKillAndCheckMilestones(enemy);
        }

        private void CountEnemyKillAndCheckMilestones(MercenaryEnemy enemy)
        {
            if (enemy != null && !_countedDeadInstanceIds.Add(enemy.GetInstanceID()))
            {
                return;
            }

            _localTotalKills++;
            NotifyKillMilestone(TotalKillsTracked);
        }

        private void CleanupDeadEntries()
        {
            for (int i = _aliveEnemies.Count - 1; i >= 0; i--)
            {
                if (_aliveEnemies[i] == null || _aliveEnemies[i].IsDead)
                {
                    _aliveEnemies.RemoveAt(i);
                }
            }
        }

        private Vector3 PickSpawnPosition()
        {
            Vector3 playerPos = _playerTransform != null ? _playerTransform.position : transform.position;
            return PickSpawnPositionForPlayer(playerPos);
        }

        private Vector3 PickSpawnPositionForPlayer(Vector3 playerPos)
        {
            if (_activeZombieSpawnZones.Count > 0)
            {
                var inRange = new List<ZombieSpawnZone>();
                var outsideMin = new List<ZombieSpawnZone>();

                for (int i = 0; i < _activeZombieSpawnZones.Count; i++)
                {
                    ZombieSpawnZone zsz = _activeZombieSpawnZones[i];
                    if (zsz == null || !zsz.gameObject.activeInHierarchy) continue;

                    float dist = Vector3.Distance(zsz.WorldCenter, playerPos);
                    if (dist >= minDistanceFromPlayer && dist <= maxDistanceFromPlayer)
                    {
                        inRange.Add(zsz);
                    }
                    else if (dist >= minDistanceFromPlayer * 0.65f)
                    {
                        outsideMin.Add(zsz);
                    }
                }

                List<ZombieSpawnZone> pool = inRange.Count > 0
                    ? inRange
                    : (outsideMin.Count > 0 ? outsideMin : _activeZombieSpawnZones);

                int tries = Mathf.Min(4, pool.Count);
                for (int t = 0; t < tries; t++)
                {
                    ZombieSpawnZone chosenZone = pool[Random.Range(0, pool.Count)];
                    if (chosenZone != null && chosenZone.TryGetRandomSpawnPosition(_activeZone, out Vector3 zonePos))
                    {
                        return zonePos;
                    }
                }
            }

            List<Transform> valid = new List<Transform>();
            List<Transform> inZoneFallback = new List<Transform>();

            for (int i = 0; i < spawnPoints.Count; i++)
            {
                if (spawnPoints[i] == null) continue;
                Vector3 pos = spawnPoints[i].position;
                if (_activeZone != null && !_activeZone.ContainsPoint(pos)) continue;

                inZoneFallback.Add(spawnPoints[i]);
                float d = Vector3.Distance(pos, playerPos);
                if (d >= minDistanceFromPlayer && d <= maxDistanceFromPlayer)
                {
                    valid.Add(spawnPoints[i]);
                }
            }

            Vector3 chosen;
            if (valid.Count > 0)
            {
                chosen = valid[Random.Range(0, valid.Count)].position;
            }
            else if (inZoneFallback.Count > 0)
            {
                Transform farthest = inZoneFallback[0];
                float bestDist = -1f;
                for (int i = 0; i < inZoneFallback.Count; i++)
                {
                    float d = Vector3.Distance(inZoneFallback[i].position, playerPos);
                    if (d > bestDist)
                    {
                        bestDist = d;
                        farthest = inZoneFallback[i];
                    }
                }
                chosen = farthest.position;
            }
            else if (spawnPoints.Count > 0 && _activeZone == null)
            {
                chosen = spawnPoints[Random.Range(0, spawnPoints.Count)].position;
            }
            else
            {
                Vector2 ring = Random.insideUnitCircle.normalized * 18f;
                chosen = playerPos + new Vector3(ring.x, 0f, ring.y);
                if (_activeZone != null)
                {
                    chosen.x = Mathf.Clamp(chosen.x, _activeZone.minX + 4f, _activeZone.maxX - 4f);
                    chosen.z = Mathf.Clamp(chosen.z, _activeZone.minZ + 4f, _activeZone.maxZ - 4f);
                }
            }

            if (NavMesh.SamplePosition(chosen, out NavMeshHit hit, 10f, NavMesh.AllAreas))
            {
                if (_activeZone == null || _activeZone.ContainsPoint(hit.position))
                {
                    return hit.position;
                }
            }

            return chosen;
        }
    }
}
