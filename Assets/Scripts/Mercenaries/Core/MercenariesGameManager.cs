using System;
using System.Collections;
using System.Collections.Generic;
using SimpsonsMercenaries.Audio;
using SimpsonsMercenaries.Data;
using SimpsonsMercenaries.Enemies;
using SimpsonsMercenaries.Player;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace SimpsonsMercenaries.Core
{
    public enum MercenariesMatchState
    {
        Playing,
        Paused,
        VictorySequence,
        DeathSequence,
        FinishedSurvived,
        FinishedDied
    }

    /*Reglas y timer del Resident Evil 4 2005. Contador de puntaje*/
    [DefaultExecutionOrder(-50)]
    public class MercenariesGameManager : MonoBehaviour
    {
        public static MercenariesGameManager Instance { get; private set; }

        [Header("RE4 (2005) Merecenarios")]
        public float startingTimeSeconds = 120f;
        public float comboWindowSeconds = 15f;
        public int bonusTimeKillExtraPoints = 1000;

        [Header("Sequencias Fin Partida")]
        public float victoryMinDuration = 2.4f;
        public float victoryMaxDuration = 4.5f;
        public float deathPostAnimDelay = 0.55f;
        public float deathFallbackDuration = 2.4f;

        [Header("Roster de Personajes")]
        public List<CharacterProfile> rosterProfiles = new List<CharacterProfile>();

        [Header("Referencias")]
        public RE4PlayerController player;
        public EnemyWaveSpawner spawner;

        public MercenariesMatchState State { get; private set; } = MercenariesMatchState.Playing;
        public bool IsGameplayActive => State == MercenariesMatchState.Playing;
        public bool IsTimerRunning => State == MercenariesMatchState.Playing;
        public bool IsMatchEndingOrEnded =>
            State == MercenariesMatchState.VictorySequence ||
            State == MercenariesMatchState.DeathSequence ||
            State == MercenariesMatchState.FinishedSurvived ||
            State == MercenariesMatchState.FinishedDied;

        public float TimeRemaining { get; private set; }
        public int Score { get; private set; }
        public int TotalKills { get; private set; }
        public int MeleeKills { get; private set; }
        public int HeadshotKills { get; private set; }
        public int BossKills { get; private set; }
        public int TimeBonusesCollected { get; private set; }
        public int ShotsFired { get; private set; }
        public int ShotsHit { get; private set; }

        public int CurrentCombo { get; private set; }
        public int MaxCombo { get; private set; }
        public float ComboTimerRemaining { get; private set; }
        public float ComboTimerNormalized => comboWindowSeconds > 0f ? Mathf.Clamp01(ComboTimerRemaining / comboWindowSeconds) : 0f;

        public bool IsBonusTimeActive => BonusTimeRemaining > 0f;
        public float BonusTimeRemaining { get; private set; }
        public float BonusTimeDuration { get; private set; } = 30f;

        public float AccuracyPercent => ShotsFired > 0 ? (ShotsHit * 100f / ShotsFired) : 0f;

        public SpringfieldZoneId ActiveZone { get; private set; } = SpringfieldZoneId.EvergreenHouses;
        public CharacterId ActiveCharacterId { get; private set; } = CharacterId.Homer;
        public bool UnlockedNewCharacterOnVictory { get; private set; }
        public CharacterId NewlyUnlockedCharacter { get; private set; } = CharacterId.Homer;

        public event Action<string, Color, float> OnBannerNotification;
        public event Action<MercenariesMatchState> OnStateChanged;

        private int _lastCountdownWholeSecond = -1;
        private Coroutine _endSequenceRoutine;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterSceneLoadedBootstrap()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureGameManagerPresent();
        }

        private static void EnsureGameManagerPresent()
        {
            if (FindFirstObjectByType<MercenariesGameManager>() != null) return;
            if (FindFirstObjectByType<RE4PlayerController>() == null) return;

            var gmObj = new GameObject("MercenariesGameManager");
            gmObj.AddComponent<MercenariesGameManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Start()
        {
            if (player == null) player = FindFirstObjectByType<RE4PlayerController>();
            if (spawner == null) spawner = FindFirstObjectByType<EnemyWaveSpawner>();

            if (ProceduralAudioManager.Instance == null && FindFirstObjectByType<ProceduralAudioManager>() == null)
            {
                var audioObj = new GameObject("ProceduralAudioManager");
                audioObj.AddComponent<ProceduralAudioManager>();
            }

            AudioListener.volume = MercenariesGameSession.MasterVolume;

            Time.timeScale = 1f;
            TimeRemaining = startingTimeSeconds;
            Score = 0;
            TotalKills = 0;
            MeleeKills = 0;
            HeadshotKills = 0;
            BossKills = 0;
            TimeBonusesCollected = 0;
            ShotsFired = 0;
            ShotsHit = 0;
            CurrentCombo = 0;
            MaxCombo = 0;
            ComboTimerRemaining = 0f;
            BonusTimeRemaining = 0f;
            _lastCountdownWholeSecond = -1;
            UnlockedNewCharacterOnVictory = false;
            NewlyUnlockedCharacter = CharacterId.Homer;
            State = MercenariesMatchState.Playing;

            ActiveZone = MercenariesGameSession.LaunchedFromMenu
                ? MercenariesGameSession.SelectedZone
                : SpringfieldZoneId.EvergreenHouses;

            ActiveCharacterId = MercenariesGameSession.LaunchedFromMenu
                ? MercenariesGameSession.SelectedCharacter
                : (player != null && player.characterProfile != null ? player.characterProfile.characterId : CharacterId.Homer);

            ZoneBoundaryVolume activeZoneVol = SetupActiveSpringfieldZone(ActiveZone);

            SpawnSelectedCharacterAndAudio(ActiveCharacterId);

            if (player != null)
            {
                player.cameraController?.SnapImmediateToTarget();
            }

            if (spawner != null)
            {
                Vector3 playerPos = player != null ? player.transform.position : Vector3.zero;
                spawner.ConfigureForZone(activeZoneVol, playerPos);
            }

            RE4PlayerController.LockCursor(true);
            OnStateChanged?.Invoke(State);

            string zoneLabel = MercenariesGameSession.GetZoneDisplayName(ActiveZone).ToUpper();
            string charLabel = MercenariesGameSession.GetCharacterShortName(ActiveCharacterId).ToUpper();
            NotifyBanner($"{zoneLabel}  •  {charLabel}  —  SURVIVE 2:00!", new Color(1f, 0.88f, 0.2f), 3.0f);
        }

        private void SpawnSelectedCharacterAndAudio(CharacterId targetChar)
        {
            if (player != null)
            {
                CharacterProfile fallbackTemplate = ResolveFallbackTemplateProfile();
                GameObject fallbackModelPrefab = fallbackTemplate != null ? fallbackTemplate.characterModelPrefab : null;

                CharacterProfile targetProfile = FindProfileForCharacter(targetChar);
                if (targetProfile == null && fallbackTemplate != null)
                {
                    targetProfile = fallbackTemplate.characterId == targetChar
                        ? fallbackTemplate
                        : CreateRuntimeProfileVariant(targetChar, fallbackTemplate);
                }

                if (targetProfile != null)
                {
                    player.SpawnSelectedCharacterAsChild(targetProfile, fallbackModelPrefab);
                    return;
                }
            }

            ProceduralAudioManager.Instance?.ApplyCharacterAudio(
                player != null ? player.characterProfile : null,
                targetChar,
                playStartLine: true);
        }

        private CharacterProfile ResolveFallbackTemplateProfile()
        {
            if (player != null && player.characterProfile != null) return player.characterProfile;

            CharacterProfile homer = FindProfileForCharacter(CharacterId.Homer);
            if (homer != null) return homer;

            if (rosterProfiles != null)
            {
                for (int i = 0; i < rosterProfiles.Count; i++)
                {
                    if (rosterProfiles[i] != null) return rosterProfiles[i];
                }
            }

#if UNITY_EDITOR
            CharacterProfile editorHomer = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterProfile>("Assets/Characters/Homer/Homer.asset");
            if (editorHomer != null) return editorHomer;
#endif
            return null;
        }

        private CharacterProfile FindProfileForCharacter(CharacterId id)
        {
            if (rosterProfiles != null)
            {
                for (int i = 0; i < rosterProfiles.Count; i++)
                {
                    if (rosterProfiles[i] != null && rosterProfiles[i].characterId == id)
                    {
                        return rosterProfiles[i];
                    }
                }
            }

            if (player != null && player.characterProfile != null && player.characterProfile.characterId == id)
            {
                return player.characterProfile;
            }

            CharacterProfile[] resProfiles = Resources.LoadAll<CharacterProfile>("");
            for (int i = 0; i < resProfiles.Length; i++)
            {
                if (resProfiles[i] != null && resProfiles[i].characterId == id)
                {
                    return resProfiles[i];
                }
            }

#if UNITY_EDITOR
            string shortName = MercenariesGameSession.GetCharacterShortName(id);
            string[] editorPaths =
            {
                $"Assets/Characters/{shortName}/{shortName}.asset",
                $"Assets/Characters/{shortName}/Character_{shortName}.asset"
            };
            for (int i = 0; i < editorPaths.Length; i++)
            {
                CharacterProfile loaded = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterProfile>(editorPaths[i]);
                if (loaded != null && loaded.characterId == id)
                {
                    return loaded;
                }
            }
#endif

            return null;
        }

        private static CharacterProfile CreateRuntimeProfileVariant(CharacterId id, CharacterProfile template)
        {
            CharacterProfile p = Instantiate(template);
            p.name = $"RuntimeProfile_{id}";
            p.characterId = id;

            p.accentColor = MercenariesGameSession.GetCharacterAccentColor(id);

            switch (id)
            {
                case CharacterId.Marge:
                    p.displayName = "Marge Simpson";
                    p.re4Counterpart = "Ada Wong";
                    p.description = "Agile RE4 Ada Wong archetype: fast movement, sweeping Fan Kick, extra Incendiary grenades.";
                    p.maxHealth = 900f;
                    p.walkSpeed = 3.1f;
                    p.runSpeed = 5.85f;
                    p.startingIncendiaryGrenades = 4;
                    p.startingFragGrenades = 2;
                    p.startingFlashGrenades = 2;
                    p.headStunMelee.displayName = "FAN KICK";
                    p.headStunMelee.moveType = MeleeMoveType.FanKick;
                    p.headStunMelee.damage = 220f;
                    p.headStunMelee.aoeRadius = 3.6f;
                    p.specialAbility = SpecialAbilityType.None;
                    break;

                case CharacterId.Bart:
                    p.displayName = "Bart Simpson";
                    p.re4Counterpart = "Jack Krauser";
                    p.description = "Aggressive RE4 Krauser archetype: heavy Double Kick, Flash Grenades, and Plaga Arm [Q] instant-kill rush.";
                    p.maxHealth = 1050f;
                    p.walkSpeed = 3.0f;
                    p.runSpeed = 5.75f;
                    p.startingFlashGrenades = 4;
                    p.startingFragGrenades = 2;
                    p.startingIncendiaryGrenades = 2;
                    p.headStunMelee.displayName = "DOUBLE KICK";
                    p.headStunMelee.moveType = MeleeMoveType.DoubleKick;
                    p.headStunMelee.damage = 280f;
                    p.specialAbility = SpecialAbilityType.PlagaArmCharge;
                    p.specialDisplayName = "SLINGSHOT RUSH";
                    p.specialCooldown = 22f;
                    p.specialDamage = 2500f;
                    break;

                case CharacterId.Apu:
                    p.displayName = "Apu Nahasapeemapetilon";
                    p.re4Counterpart = "Albert Wesker";
                    p.description = "Lethal RE4 Wesker archetype: blistering speed, massive Thrust Punch knockback, and high-power arsenal.";
                    p.maxHealth = 1100f;
                    p.walkSpeed = 3.25f;
                    p.runSpeed = 6.1f;
                    p.startingFragGrenades = 4;
                    p.startingIncendiaryGrenades = 2;
                    p.startingFlashGrenades = 3;
                    p.headStunMelee.displayName = "THRUST PUNCH";
                    p.headStunMelee.moveType = MeleeMoveType.ThrustPunch;
                    p.headStunMelee.damage = 380f;
                    p.headStunMelee.knockbackForce = 16f;
                    p.kneeStunMelee.displayName = "CHIKYO CHAGI";
                    p.kneeStunMelee.moveType = MeleeMoveType.ChikyoChagi;
                    p.kneeStunMelee.damage = 440f;
                    p.specialAbility = SpecialAbilityType.None;
                    break;

                case CharacterId.Lisa:
                    p.displayName = "Lisa Simpson";
                    p.re4Counterpart = "HUNK";
                    p.description = "Relentless RE4 HUNK archetype: instant-kill Neck Breaker melee on stunned enemies and tactical grenades.";
                    p.maxHealth = 1000f;
                    p.walkSpeed = 3.15f;
                    p.runSpeed = 5.95f;
                    p.startingFragGrenades = 4;
                    p.startingFlashGrenades = 3;
                    p.startingIncendiaryGrenades = 2;
                    p.headStunMelee.displayName = "NECK BREAKER";
                    p.headStunMelee.moveType = MeleeMoveType.NeckBreaker;
                    p.headStunMelee.damage = 999f;
                    p.headStunMelee.instantKillNonBoss = true;
                    p.headStunMelee.bonusPoints = 400;
                    p.kneeStunMelee.displayName = "NECK BREAKER";
                    p.kneeStunMelee.moveType = MeleeMoveType.NeckBreaker;
                    p.kneeStunMelee.damage = 999f;
                    p.kneeStunMelee.instantKillNonBoss = true;
                    p.specialAbility = SpecialAbilityType.None;
                    break;
            }

            return p;
        }

        private ZoneBoundaryVolume SetupActiveSpringfieldZone(SpringfieldZoneId zoneId)
        {
            int targetZoneNumber = MercenariesGameSession.GetZoneNumber(zoneId);
            ZoneBoundaryVolume[] allZones = FindObjectsByType<ZoneBoundaryVolume>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            ZoneBoundaryVolume activeZoneVol = null;

            for (int i = 0; i < allZones.Length; i++)
            {
                ZoneBoundaryVolume z = allZones[i];
                if (z == null) continue;

                bool isSelected = z.zoneNumber == targetZoneNumber;
                z.SetWallsEnabled(isSelected);
                if (isSelected)
                {
                    activeZoneVol = z;
                }
            }

            if (player != null)
            {
                if (activeZoneVol != null && activeZoneVol.TryGetPlayerSpawnPose(out Vector3 spawnPos, out Quaternion spawnRot))
                {
                    player.TeleportToZoneSpawn(spawnPos, spawnRot);
                }
                else
                {
                    bool needsTeleport = activeZoneVol != null
                        ? !activeZoneVol.ContainsPoint(player.transform.position)
                        : (zoneId != SpringfieldZoneId.EvergreenHouses);

                    if (needsTeleport)
                    {
                        Vector3 fallbackPos = FindSafeZonePlayerSpawn(activeZoneVol, zoneId);
                        player.TeleportToZoneSpawn(fallbackPos, Quaternion.identity);
                    }
                }
            }

            return activeZoneVol;
        }

        private static Vector3 FindSafeZonePlayerSpawn(ZoneBoundaryVolume zone, SpringfieldZoneId zoneId)
        {
            Vector3 center = zone != null ? zone.Center : MercenariesGameSession.GetFallbackZoneSpawnCenter(zoneId);

            float[] radii = { 0f, 6f, 12f, 18f, 24f };
            for (int r = 0; r < radii.Length; r++)
            {
                int steps = r == 0 ? 1 : 8;
                for (int s = 0; s < steps; s++)
                {
                    float angle = (s / (float)steps) * Mathf.PI * 2f;
                    Vector3 candidate = center + new Vector3(Mathf.Cos(angle) * radii[r], 0f, Mathf.Sin(angle) * radii[r]);
                    if (zone != null)
                    {
                        candidate.x = Mathf.Clamp(candidate.x, zone.minX + 6f, zone.maxX - 6f);
                        candidate.z = Mathf.Clamp(candidate.z, zone.minZ + 6f, zone.maxZ - 6f);
                    }

                    Vector3 groundProbe = new Vector3(candidate.x, 3f, candidate.z);
                    if (NavMesh.SamplePosition(groundProbe, out NavMeshHit navHit, 12f, NavMesh.AllAreas))
                    {
                        if (zone == null || zone.ContainsPoint(navHit.position))
                        {
                            // Verify standing clearance above the point
                            if (!Physics.CheckCapsule(navHit.position + Vector3.up * 0.5f, navHit.position + Vector3.up * 1.65f, 0.35f, ~0, QueryTriggerInteraction.Ignore))
                            {
                                return navHit.position + Vector3.up * 0.1f;
                            }
                        }
                    }
                }
            }

            if (NavMesh.SamplePosition(new Vector3(center.x, 4f, center.z), out NavMeshHit fallbackNav, 25f, NavMesh.AllAreas))
            {
                return fallbackNav.position + Vector3.up * 0.1f;
            }

            if (Physics.Raycast(new Vector3(center.x, 60f, center.z), Vector3.down, out RaycastHit rayHit, 120f, ~0, QueryTriggerInteraction.Ignore))
            {
                return rayHit.point + Vector3.up * 0.15f;
            }

            return new Vector3(center.x, 2f, center.z);
        }

        private void Update()
        {
            if (State != MercenariesMatchState.Playing) return;

            TimeRemaining -= Time.deltaTime;
            int wholeSec = Mathf.CeilToInt(TimeRemaining);
            if (TimeRemaining <= 10f && TimeRemaining > 0f && wholeSec != _lastCountdownWholeSecond)
            {
                _lastCountdownWholeSecond = wholeSec;
                ProceduralAudioManager.Instance?.PlayTick(true);
            }

            if (TimeRemaining <= 0f)
            {
                TimeRemaining = 0f;
                BeginVictorySequence();
                return;
            }

            if (CurrentCombo > 0)
            {
                ComboTimerRemaining -= Time.deltaTime;
                if (ComboTimerRemaining <= 0f)
                {
                    ComboTimerRemaining = 0f;
                    CurrentCombo = 0;
                }
            }

            if (BonusTimeRemaining > 0f)
            {
                BonusTimeRemaining = Mathf.Max(0f, BonusTimeRemaining - Time.deltaTime);
            }
        }

        public void RegisterShotFired() => ShotsFired++;
        public void RegisterShotHit() => ShotsHit++;

        public void AddTimeBonus(float seconds)
        {
            if (State != MercenariesMatchState.Playing) return;
            TimeRemaining += Mathf.Max(0f, seconds);
            TimeBonusesCollected++;
            NotifyBanner($"+{Mathf.RoundToInt(seconds)} SECONDS!", new Color(0.25f, 0.94f, 1f), 2.0f);
        }

        public void ActivateBonusTime(float duration)
        {
            if (State != MercenariesMatchState.Playing) return;
            BonusTimeDuration = Mathf.Max(1f, duration);
            BonusTimeRemaining = duration;
            NotifyBanner("BONUS TIME! +1000 PTS PER KILL!", new Color(1f, 0.85f, 0.15f), 2.4f);
        }

        public void RegisterEnemyKilled(MercenaryEnemy enemy, int baseScore, int styleBonus, bool wasMelee, bool wasHeadshot)
        {
            if (State != MercenariesMatchState.Playing) return;

            TotalKills++;
            if (wasMelee) MeleeKills++;
            if (wasHeadshot) HeadshotKills++;
            if (enemy != null && enemy.IsMiniBoss) BossKills++;

            CurrentCombo++;
            if (CurrentCombo > MaxCombo) MaxCombo = CurrentCombo;
            ComboTimerRemaining = comboWindowSeconds;

            int comboBonus = GetRE4ComboBonus(CurrentCombo);
            int bonusTimePts = IsBonusTimeActive ? bonusTimeKillExtraPoints : 0;
            int gained = baseScore + comboBonus + styleBonus + bonusTimePts;
            Score += gained;

            if (enemy != null && enemy.IsMiniBoss)
            {
                NotifyBanner($"BOSS DEFEATED! +{gained:N0}", new Color(1f, 0.35f, 0.15f), 2.4f);
            }
            else if (IsBonusTimeActive)
            {
                NotifyBanner($"BONUS KILL! +{gained:N0}", new Color(1f, 0.9f, 0.2f), 1.0f);
            }
            else if (wasMelee)
            {
                NotifyBanner($"MELEE KILL! +{gained:N0}", new Color(1f, 0.72f, 0.22f), 1.0f);
            }
            else if (wasHeadshot)
            {
                NotifyBanner($"HEADSHOT! +{gained:N0}", new Color(1f, 0.4f, 0.3f), 0.95f);
            }

            spawner?.NotifyKillMilestone(TotalKills);
        }

        /// <summary>
        /// Faithful RE4 (2005) escalating per-kill combo bonus table.
        /// </summary>
        public static int GetRE4ComboBonus(int comboCount)
        {
            if (comboCount <= 1) return 0;
            if (comboCount == 2) return 20;
            if (comboCount == 3) return 50;
            if (comboCount == 4) return 100;
            if (comboCount <= 6) return 200;
            if (comboCount <= 9) return 300;
            if (comboCount <= 14) return 450;
            if (comboCount <= 19) return 600;
            if (comboCount <= 29) return 800;
            return 1000;
        }

        public int GetStarRank()
        {
            if (Score >= 60000) return 5;
            if (Score >= 40000) return 4;
            if (Score >= 30000) return 3;
            if (Score >= 20000) return 2;
            return 1;
        }

        public void SwitchActiveCharacterProfile(CharacterProfile profile)
        {
            if (profile == null || player == null) return;
            if (!MercenariesGameSession.IsCharacterUnlocked(profile.characterId))
            {
                ProceduralAudioManager.Instance?.PlayMenuLocked();
                return;
            }
            ActiveCharacterId = profile.characterId;
            player.SwitchCharacter(profile);
            NotifyBanner($"LOADOUT: {profile.displayName.ToUpper()} ({profile.re4Counterpart.ToUpper()})", profile.accentColor, 2.0f);
        }

        public void TogglePause()
        {
            if (State == MercenariesMatchState.Playing)
            {
                State = MercenariesMatchState.Paused;
                Time.timeScale = 0f;
                RE4PlayerController.LockCursor(false);
                OnStateChanged?.Invoke(State);
            }
            else if (State == MercenariesMatchState.Paused)
            {
                ResumeGame();
            }
        }

        public void ResumeGame()
        {
            if (State != MercenariesMatchState.Paused) return;
            State = MercenariesMatchState.Playing;
            Time.timeScale = 1f;
            RE4PlayerController.LockCursor(true);
            OnStateChanged?.Invoke(State);
        }


        public void OnPlayerDied()
        {
            if (State != MercenariesMatchState.Playing && State != MercenariesMatchState.Paused) return;

            Time.timeScale = 1f;
            State = MercenariesMatchState.DeathSequence;
            OnStateChanged?.Invoke(State);

            ForceAllEnemiesIdle();
            ProceduralAudioManager.Instance?.PlayGameOverSting();

            if (_endSequenceRoutine != null) StopCoroutine(_endSequenceRoutine);
            _endSequenceRoutine = StartCoroutine(DeathSequenceRoutine());
        }

        private void BeginVictorySequence()
        {
            if (State != MercenariesMatchState.Playing) return;
            if (player != null && player.health != null && player.health.IsDead) return;

            Time.timeScale = 1f;
            State = MercenariesMatchState.VictorySequence;
            OnStateChanged?.Invoke(State);

            ForceAllEnemiesIdle();
            if (player == null) player = FindFirstObjectByType<RE4PlayerController>();
            player?.EnterVictoryPose();

            ProceduralAudioManager.Instance?.PlayVictoryFanfare();
            NotifyBanner("TIME UP — VICTORY!", new Color(1f, 0.88f, 0.18f), 3.0f);

            if (_endSequenceRoutine != null) StopCoroutine(_endSequenceRoutine);
            _endSequenceRoutine = StartCoroutine(VictorySequenceRoutine());
        }

        private IEnumerator VictorySequenceRoutine()
        {
            float elapsed = 0f;
            bool enteredVictoryAnim = false;
            float minDur = Mathf.Max(1.2f, victoryMinDuration);
            float maxDur = Mathf.Max(minDur + 0.5f, victoryMaxDuration);

            while (State == MercenariesMatchState.VictorySequence)
            {
                yield return null;
                elapsed += Time.deltaTime;

                MercenaryAnimatorBridge bridge = player != null ? player.animatorBridge : null;
                float normTime = 0f;
                bool inVictory = bridge != null && bridge.TryGetVictoryNormalizedTime(out normTime);
                if (inVictory)
                {
                    enteredVictoryAnim = true;
                }

                bool animComplete = enteredVictoryAnim
                    ? (!inVictory || normTime >= 0.96f)
                    : (elapsed >= minDur + 0.6f);

                if ((elapsed >= minDur && animComplete) || elapsed >= maxDur)
                {
                    break;
                }
            }

            if (State == MercenariesMatchState.VictorySequence)
            {
                FinishMatch(MercenariesMatchState.FinishedSurvived);
            }
        }

        private IEnumerator DeathSequenceRoutine()
        {
            float elapsed = 0f;
            bool enteredDyingAnim = false;
            float fallbackDur = Mathf.Max(1.0f, deathFallbackDuration);
            float maxDur = Mathf.Max(fallbackDur + 2.0f, 4.8f);

            while (State == MercenariesMatchState.DeathSequence)
            {
                yield return null;
                elapsed += Time.deltaTime;

                MercenaryAnimatorBridge bridge = player != null ? player.animatorBridge : null;
                float normTime = 0f;
                bool inDying = bridge != null && bridge.TryGetDyingNormalizedTime(out normTime);
                if (inDying)
                {
                    enteredDyingAnim = true;
                    if (normTime >= 0.96f)
                    {
                        break;
                    }
                }
                else if (enteredDyingAnim && elapsed >= 0.6f)
                {
                    break;
                }
                else if (!enteredDyingAnim && elapsed >= fallbackDur)
                {
                    break;
                }

                if (elapsed >= maxDur)
                {
                    break;
                }
            }

            if (State == MercenariesMatchState.DeathSequence && deathPostAnimDelay > 0f)
            {
                yield return new WaitForSeconds(deathPostAnimDelay);
            }

            if (State == MercenariesMatchState.DeathSequence)
            {
                FinishMatch(MercenariesMatchState.FinishedDied);
            }
        }

        private static void ForceAllEnemiesIdle()
        {
            MercenaryEnemy[] enemies = FindObjectsByType<MercenaryEnemy>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i] != null && !enemies[i].IsDead)
                {
                    enemies[i].ForceIdleForMatchEnd();
                }
            }
        }

        private void FinishMatch(MercenariesMatchState endState)
        {
            if (endState == MercenariesMatchState.FinishedSurvived)
            {
                UnlockedNewCharacterOnVictory = MercenariesGameSession.RecordMatchVictory(
                    ActiveCharacterId,
                    Score,
                    GetStarRank(),
                    out CharacterId unlocked);
                NewlyUnlockedCharacter = unlocked;
            }

            State = endState;
            Time.timeScale = 0f;
            RE4PlayerController.LockCursor(false);
            OnStateChanged?.Invoke(State);
        }

        public void RestartMatch()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void ReturnToMainMenu()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            RE4PlayerController.LockCursor(false);
            ProceduralAudioManager.Instance?.StopMusic();

            if (Application.CanStreamedLevelBeLoaded(MercenariesGameSession.MenuSceneName))
            {
                SceneManager.LoadScene(MercenariesGameSession.MenuSceneName);
            }
            else
            {
                Debug.LogWarning($"[MercenariesGameManager] Scene '{MercenariesGameSession.MenuSceneName}' is not in Build Settings yet. Run 'Simpsons Mercenaries -> Setup Menu Scene' first.");
                NotifyBanner("ADD MENU SCENE TO BUILD SETTINGS FIRST!", new Color(1f, 0.35f, 0.2f), 2.5f);
            }
        }

        public void NotifyBanner(string text, Color color, float duration = 1.6f)
        {
            OnBannerNotification?.Invoke(text, color, duration);
        }
    }
}
