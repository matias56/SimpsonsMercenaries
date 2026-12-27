using System;
using System.Collections.Generic;
using SimpsonsMercenaries.Core;
using SimpsonsMercenaries.Data;
using SimpsonsMercenaries.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SimpsonsMercenaries.Audio
{
    [Serializable]
    public class CharacterAudioSet
    {
        public CharacterId characterId;
        [Header("Musica Fondo")]
        public AudioClip backgroundMusicClip;
        [Range(0f, 1f)] public float musicVolume = 0.48f;

        [Header("Voces y SFX")]
        public AudioClip stageStartSfx;
        public AudioClip meleeSfx;
        public AudioClip hurtSfx;
        public AudioClip healSfx;
        public AudioClip victorySfx;
        public AudioClip deathSfx;
        public AudioClip gunOverrideSfx;
        public AudioClip specialAbilitySfx;
    }

    /*Manager de Audio: Diferente música por personaje y clips de voces. */
    public class ProceduralAudioManager : MonoBehaviour
    {
        public static ProceduralAudioManager Instance { get; private set; }

        [Header("Música de Menu")]
        public AudioClip menuMusicClip;
        [Range(0f, 1f)] public float musicVolume = 0.45f;

        [Header("Música por personaje")]
        public List<CharacterAudioSet> characterAudioSets = new List<CharacterAudioSet>
        {
            new CharacterAudioSet { characterId = CharacterId.Homer, musicVolume = 0.48f },
            new CharacterAudioSet { characterId = CharacterId.Marge, musicVolume = 0.48f },
            new CharacterAudioSet { characterId = CharacterId.Bart,  musicVolume = 0.48f },
            new CharacterAudioSet { characterId = CharacterId.Apu,   musicVolume = 0.48f },
            new CharacterAudioSet { characterId = CharacterId.Lisa,  musicVolume = 0.48f }
        };

        [Header("SFX Opcional de armas")]
        public AudioClip handgunClip;
        public AudioClip shotgunClip;
        public AudioClip smgClip;
        public AudioClip rifleClip;
        public AudioClip magnumClip;
        public AudioClip bowClip;
        public AudioClip knifeClip;
        public AudioClip grenadeThrowClip;
        public AudioClip emptyClickClip;
        public AudioClip reloadClip;
        public AudioClip meleeHitClip;
        public AudioClip heavyMeleeClip;
        public AudioClip headshotClip;
        public AudioClip enemyHitClip;
        public AudioClip playerHurtClip;
        public AudioClip explosionClip;
        public AudioClip flashbangClip;
        public AudioClip pickupClip;
        public AudioClip timeBonusClip;
        public AudioClip bonusTimeStartClip;
        public AudioClip healClip;
        public AudioClip bossWarningClip;
        public AudioClip tickClip;
        public AudioClip victoryClip;
        public AudioClip gameOverClip;
        public AudioClip menuClickClip;
        public AudioClip menuLockedClip;

        [Range(0f, 1f)] public float masterVolume = 0.72f;

        [Header("Opciones de anti super posición")]
        [Min(0f)] public float voiceCooldownSeconds = 0.2f;
        [Min(0.25f)] public float gunQuipCooldownSeconds = 3.0f;
        [Range(0.25f, 1f)] public float musicDuckWhileSpeaking = 0.68f;
        [Min(0.1f)] public float gunVoiceQuipLengthThreshold = 0.35f;

        private enum VoicePriority
        {
            GunQuip = 0,
            Combat = 1,
            Special = 2,
            Critical = 3
        }

        private AudioSource _sfxSource;
        private AudioSource _weaponSfxSource;
        private AudioSource _voiceSource;
        private AudioSource _musicSource;

        private CharacterProfile _activeProfile;
        private CharacterId _activeCharacterId = CharacterId.Homer;

        private VoicePriority _currentVoicePriority = VoicePriority.GunQuip;
        private float _voiceLockUntilTime;
        private float _nextGunQuipAllowedTime;
        private float _targetMusicBaseVolume = 0.32f;
        private readonly Dictionary<AudioClip, float> _lastSfxClipPlayTimes = new Dictionary<AudioClip, float>();

        private AudioClip _genHandgun, _genShotgun, _genSmg, _genRifle, _genMagnum, _genBow;
        private AudioClip _genKnife, _genGrenadeThrow, _genEmpty, _genReload, _genMelee, _genHeavyMelee;
        private AudioClip _genHeadshot, _genHit, _genHurt, _genExplosion, _genFlash;
        private AudioClip _genPickup, _genTimeBonus, _genBonusTime, _genHeal, _genBoss, _genTick;
        private AudioClip _genVictory, _genGameOver, _genMenuClick, _genMenuLocked;
        private AudioClip _genMenuMusic;
        private readonly Dictionary<CharacterId, AudioClip> _genCharacterThemes = new Dictionary<CharacterId, AudioClip>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterSceneLoadedBootstrap()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            bool isGameplay = FindFirstObjectByType<RE4PlayerController>() != null;
            bool isMenu = string.Equals(scene.name, MercenariesGameSession.MenuSceneName, StringComparison.OrdinalIgnoreCase);

            if (isMenu && FindFirstObjectByType<SimpsonsMercenaries.Menu.MainMenuController>() == null)
            {
                var menuObj = new GameObject("MainMenuSystem");
                menuObj.AddComponent<SimpsonsMercenaries.Menu.MainMenuController>();
            }

            if (Instance != null || FindFirstObjectByType<ProceduralAudioManager>() != null) return;
            if (!isGameplay && !isMenu) return;

            var audioObj = new GameObject("ProceduralAudioManager");
            audioObj.AddComponent<ProceduralAudioManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Instance.AdoptAssignedClipsFrom(this);
                Destroy(gameObject);
                return;
            }
            Instance = this;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);

            AudioListener.volume = MercenariesGameSession.MasterVolume;

            _sfxSource = GetComponent<AudioSource>();
            if (_sfxSource == null) _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            _weaponSfxSource = gameObject.AddComponent<AudioSource>();
            _weaponSfxSource.playOnAwake = false;
            _weaponSfxSource.spatialBlend = 0f;

            _voiceSource = gameObject.AddComponent<AudioSource>();
            _voiceSource.playOnAwake = false;
            _voiceSource.loop = false;
            _voiceSource.spatialBlend = 0f;

            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.playOnAwake = false;
            _musicSource.loop = true;
            _musicSource.spatialBlend = 0f;
            _musicSource.ignoreListenerPause = false;

            LoadMissingClipsFromLibrary();
            GenerateFallbackClips();
        }

        private void LoadMissingClipsFromLibrary()
        {
            MercenariesAudioLibrary lib = Resources.Load<MercenariesAudioLibrary>("MercenariesAudioLibrary");
            if (lib == null) return;

            if (menuMusicClip == null) menuMusicClip = lib.menuMusicClip;
            if (handgunClip == null) handgunClip = lib.handgunClip;
            if (shotgunClip == null) shotgunClip = lib.shotgunClip;
            if (smgClip == null) smgClip = lib.smgClip;
            if (rifleClip == null) rifleClip = lib.rifleClip;
            if (magnumClip == null) magnumClip = lib.magnumClip;
            if (bowClip == null) bowClip = lib.bowClip;
            if (knifeClip == null) knifeClip = lib.knifeClip;
            if (grenadeThrowClip == null) grenadeThrowClip = lib.grenadeThrowClip;
            if (emptyClickClip == null) emptyClickClip = lib.emptyClickClip;
            if (reloadClip == null) reloadClip = lib.reloadClip;
            if (meleeHitClip == null) meleeHitClip = lib.meleeHitClip;
            if (heavyMeleeClip == null) heavyMeleeClip = lib.heavyMeleeClip;
            if (headshotClip == null) headshotClip = lib.headshotClip;
            if (enemyHitClip == null) enemyHitClip = lib.enemyHitClip;
            if (playerHurtClip == null) playerHurtClip = lib.playerHurtClip;
            if (explosionClip == null) explosionClip = lib.explosionClip;
            if (flashbangClip == null) flashbangClip = lib.flashbangClip;
            if (pickupClip == null) pickupClip = lib.pickupClip;
            if (timeBonusClip == null) timeBonusClip = lib.timeBonusClip;
            if (bonusTimeStartClip == null) bonusTimeStartClip = lib.bonusTimeStartClip;
            if (healClip == null) healClip = lib.healClip;
            if (bossWarningClip == null) bossWarningClip = lib.bossWarningClip;
            if (tickClip == null) tickClip = lib.tickClip;
            if (victoryClip == null) victoryClip = lib.victoryClip;
            if (gameOverClip == null) gameOverClip = lib.gameOverClip;
            if (menuClickClip == null) menuClickClip = lib.menuClickClip;
            if (menuLockedClip == null) menuLockedClip = lib.menuLockedClip;
        }

        private void AdoptAssignedClipsFrom(ProceduralAudioManager source)
        {
            if (source == null || source == this) return;

            if (source.menuMusicClip != null) menuMusicClip = source.menuMusicClip;
            if (source.handgunClip != null) handgunClip = source.handgunClip;
            if (source.shotgunClip != null) shotgunClip = source.shotgunClip;
            if (source.smgClip != null) smgClip = source.smgClip;
            if (source.rifleClip != null) rifleClip = source.rifleClip;
            if (source.magnumClip != null) magnumClip = source.magnumClip;
            if (source.bowClip != null) bowClip = source.bowClip;
            if (source.knifeClip != null) knifeClip = source.knifeClip;
            if (source.grenadeThrowClip != null) grenadeThrowClip = source.grenadeThrowClip;
            if (source.emptyClickClip != null) emptyClickClip = source.emptyClickClip;
            if (source.reloadClip != null) reloadClip = source.reloadClip;
            if (source.meleeHitClip != null) meleeHitClip = source.meleeHitClip;
            if (source.heavyMeleeClip != null) heavyMeleeClip = source.heavyMeleeClip;
            if (source.headshotClip != null) headshotClip = source.headshotClip;
            if (source.enemyHitClip != null) enemyHitClip = source.enemyHitClip;
            if (source.playerHurtClip != null) playerHurtClip = source.playerHurtClip;
            if (source.explosionClip != null) explosionClip = source.explosionClip;
            if (source.flashbangClip != null) flashbangClip = source.flashbangClip;
            if (source.pickupClip != null) pickupClip = source.pickupClip;
            if (source.timeBonusClip != null) timeBonusClip = source.timeBonusClip;
            if (source.bonusTimeStartClip != null) bonusTimeStartClip = source.bonusTimeStartClip;
            if (source.healClip != null) healClip = source.healClip;
            if (source.bossWarningClip != null) bossWarningClip = source.bossWarningClip;
            if (source.tickClip != null) tickClip = source.tickClip;
            if (source.victoryClip != null) victoryClip = source.victoryClip;
            if (source.gameOverClip != null) gameOverClip = source.gameOverClip;
            if (source.menuClickClip != null) menuClickClip = source.menuClickClip;
            if (source.menuLockedClip != null) menuLockedClip = source.menuLockedClip;
            masterVolume = source.masterVolume;

            if (source.characterAudioSets != null && characterAudioSets != null)
            {
                for (int i = 0; i < source.characterAudioSets.Count; i++)
                {
                    CharacterAudioSet srcSet = source.characterAudioSets[i];
                    if (srcSet == null) continue;
                    CharacterAudioSet dstSet = FindCharacterAudioSet(srcSet.characterId);
                    if (dstSet == null)
                    {
                        characterAudioSets.Add(srcSet);
                        continue;
                    }
                    if (srcSet.backgroundMusicClip != null) dstSet.backgroundMusicClip = srcSet.backgroundMusicClip;
                    if (srcSet.stageStartSfx != null) dstSet.stageStartSfx = srcSet.stageStartSfx;
                    if (srcSet.meleeSfx != null) dstSet.meleeSfx = srcSet.meleeSfx;
                    if (srcSet.hurtSfx != null) dstSet.hurtSfx = srcSet.hurtSfx;
                    if (srcSet.healSfx != null) dstSet.healSfx = srcSet.healSfx;
                    if (srcSet.victorySfx != null) dstSet.victorySfx = srcSet.victorySfx;
                    if (srcSet.deathSfx != null) dstSet.deathSfx = srcSet.deathSfx;
                    if (srcSet.gunOverrideSfx != null) dstSet.gunOverrideSfx = srcSet.gunOverrideSfx;
                    if (srcSet.specialAbilitySfx != null) dstSet.specialAbilitySfx = srcSet.specialAbilitySfx;
                }
            }
        }

        private void Update()
        {
            if (_musicSource == null || !_musicSource.isPlaying) return;

            bool voiceSpeaking = _voiceSource != null && _voiceSource.isPlaying;
            float duckMult = voiceSpeaking ? Mathf.Clamp(musicDuckWhileSpeaking, 0.25f, 1f) : 1f;
            float desiredVol = Mathf.Clamp01(_targetMusicBaseVolume * duckMult);
            float blendSpeed = voiceSpeaking ? 16f : 5f;
            _musicSource.volume = Mathf.MoveTowards(_musicSource.volume, desiredVol, blendSpeed * Time.unscaledDeltaTime);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }


        public void ApplyCharacterAudio(CharacterProfile profile, CharacterId characterId, bool playStartLine = true)
        {
            _activeProfile = profile;
            _activeCharacterId = profile != null ? profile.characterId : characterId;

            CharacterAudioSet overrideSet = FindCharacterAudioSet(_activeCharacterId);

            AudioClip bgm = null;
            float vol = musicVolume;

            if (profile != null && profile.backgroundMusicClip != null)
            {
                bgm = profile.backgroundMusicClip;
                vol = profile.musicVolume;
            }
            else if (overrideSet != null && overrideSet.backgroundMusicClip != null)
            {
                bgm = overrideSet.backgroundMusicClip;
                vol = overrideSet.musicVolume;
            }
            else
            {
                bgm = GetOrCreateCharacterTheme(_activeCharacterId);
                vol = musicVolume * 0.55f;
            }

            PlayMusicClip(bgm, vol);
            StopCharacterVoice();

            if (playStartLine)
            {
                AudioClip startClip = ResolveCharacterClip(
                    profile != null ? profile.stageStartSfx : null,
                    overrideSet != null ? overrideSet.stageStartSfx : null);
                if (startClip != null)
                {
                    TryPlayCharacterVoice(startClip, 0.85f, VoicePriority.Combat, interruptSamePriority: true);
                }
            }
        }

        public void PlayMenuMusic(AudioClip customClip = null)
        {
            StopCharacterVoice();
            AudioClip clip = customClip != null ? customClip : ResolveDefaultMenuMusicClip();
            bool isCustomTheme = clip != null && clip != _genMenuMusic;
            if (clip == null) clip = _genMenuMusic;
            float vol = isCustomTheme ? musicVolume : musicVolume * 0.50f;
            PlayMusicClip(clip, vol);
        }

        private AudioClip ResolveDefaultMenuMusicClip()
        {
            if (menuMusicClip != null) return menuMusicClip;

            MercenariesHudTheme hudTheme = Resources.Load<MercenariesHudTheme>("MercenariesHudTheme");
            if (hudTheme != null && hudTheme.menuMusicClip != null)
            {
                menuMusicClip = hudTheme.menuMusicClip;
                return menuMusicClip;
            }

#if UNITY_EDITOR
            AudioClip editorTheme = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/The Simpsons Main Title Theme.mp3");
            if (editorTheme != null)
            {
                menuMusicClip = editorTheme;
                return menuMusicClip;
            }
#endif
            return _genMenuMusic;
        }

        public void StopMusic()
        {
            if (_musicSource != null && _musicSource.isPlaying)
            {
                _musicSource.Stop();
            }
        }

        private void PlayMusicClip(AudioClip clip, float volume)
        {
            if (_musicSource == null || clip == null) return;
            _targetMusicBaseVolume = Mathf.Clamp01(volume * masterVolume);
            bool voiceSpeaking = _voiceSource != null && _voiceSource.isPlaying;
            float effectiveVol = voiceSpeaking ? _targetMusicBaseVolume * Mathf.Clamp(musicDuckWhileSpeaking, 0.25f, 1f) : _targetMusicBaseVolume;

            if (_musicSource.clip == clip && _musicSource.isPlaying)
            {
                _musicSource.volume = effectiveVol;
                return;
            }
            _musicSource.clip = clip;
            _musicSource.volume = effectiveVol;
            _musicSource.loop = true;
            _musicSource.Play();
        }

        private CharacterAudioSet FindCharacterAudioSet(CharacterId id)
        {
            if (characterAudioSets == null) return null;
            for (int i = 0; i < characterAudioSets.Count; i++)
            {
                if (characterAudioSets[i] != null && characterAudioSets[i].characterId == id)
                {
                    return characterAudioSets[i];
                }
            }
            return null;
        }

        private static AudioClip ResolveCharacterClip(AudioClip fromProfile, AudioClip fromOverride)
        {
            return fromProfile != null ? fromProfile : fromOverride;
        }

        private float GetCharacterPitchAccent()
        {
            switch (_activeCharacterId)
            {
                case CharacterId.Homer: return 0.94f;
                case CharacterId.Marge: return 1.08f;
                case CharacterId.Bart: return 1.15f;
                case CharacterId.Apu: return 1.00f;
                case CharacterId.Lisa: return 1.22f;
                default: return 1.0f;
            }
        }

        public void StopCharacterVoice()
        {
            if (_voiceSource != null && _voiceSource.isPlaying)
            {
                _voiceSource.Stop();
            }
            _currentVoicePriority = VoicePriority.GunQuip;
            _voiceLockUntilTime = 0f;
        }

        private bool TryPlayCharacterVoice(AudioClip clip, float volume, VoicePriority priority, bool interruptSamePriority = false)
        {
            if (clip == null || _voiceSource == null) return false;

            float now = Time.unscaledTime;
            bool isSpeaking = _voiceSource.isPlaying;

            if (isSpeaking)
            {
                bool canInterrupt = priority > _currentVoicePriority ||
                                    (priority == _currentVoicePriority && interruptSamePriority);
                if (!canInterrupt)
                {
                    return false;
                }
                _voiceSource.Stop();
            }
            else if (priority < VoicePriority.Special && now < _voiceLockUntilTime)
            {
                return false;
            }

            _currentVoicePriority = priority;
            _voiceLockUntilTime = now + Mathf.Max(0.05f, clip.length) + Mathf.Max(0f, voiceCooldownSeconds);

            _voiceSource.clip = clip;
            _voiceSource.pitch = 1f;
            _voiceSource.volume = Mathf.Clamp01(volume * masterVolume);
            _voiceSource.Play();
            return true;
        }

        private void Play(AudioClip custom, AudioClip fallback, float volume = 1f, float pitchJitter = 0.06f, float pitchBase = 1f, float minRepeatInterval = 0.045f)
        {
            AudioClip clip = custom != null ? custom : fallback;
            if (clip == null || _sfxSource == null) return;

            float now = Time.unscaledTime;
            if (minRepeatInterval > 0f && _lastSfxClipPlayTimes.TryGetValue(clip, out float lastPlayed) && (now - lastPlayed) < minRepeatInterval)
            {
                return;
            }
            _lastSfxClipPlayTimes[clip] = now;

            _sfxSource.pitch = pitchBase + UnityEngine.Random.Range(-pitchJitter, pitchJitter);
            _sfxSource.PlayOneShot(clip, Mathf.Clamp01(volume * masterVolume * 0.85f));
        }

        private void PlayWeaponShotClip(AudioClip custom, AudioClip fallback, float volume, float pitchJitter)
        {
            AudioClip clip = custom != null ? custom : fallback;
            if (clip == null || _weaponSfxSource == null) return;

            _weaponSfxSource.Stop();
            _weaponSfxSource.clip = clip;
            _weaponSfxSource.pitch = 1f + UnityEngine.Random.Range(-pitchJitter, pitchJitter);
            _weaponSfxSource.volume = Mathf.Clamp01(volume * masterVolume * 0.85f);
            _weaponSfxSource.Play();
        }


        public void PlayGunshot(WeaponCategory category)
        {
            CharacterAudioSet ov = FindCharacterAudioSet(_activeCharacterId);
            AudioClip charGun = ResolveCharacterClip(
                _activeProfile != null ? _activeProfile.gunOverrideSfx : null,
                ov != null ? ov.gunOverrideSfx : null);
            if (charGun != null)
            {

                if (charGun.length <= Mathf.Max(0.1f, gunVoiceQuipLengthThreshold))
                {
                    PlayWeaponShotClip(charGun, null, 0.85f, 0.04f);
                    return;
                }

                float now = Time.unscaledTime;
                if (now >= _nextGunQuipAllowedTime &&
                    TryPlayCharacterVoice(charGun, 0.80f, VoicePriority.GunQuip, interruptSamePriority: false))
                {
                    _nextGunQuipAllowedTime = now + Mathf.Max(charGun.length + 0.5f, gunQuipCooldownSeconds);
                }
            }

            switch (category)
            {
                case WeaponCategory.Shotgun: PlayWeaponShotClip(shotgunClip, _genShotgun, 0.92f, 0.04f); break;
                case WeaponCategory.SMG: PlayWeaponShotClip(smgClip, _genSmg, 0.62f, 0.08f); break;
                case WeaponCategory.Rifle: PlayWeaponShotClip(rifleClip, _genRifle, 0.88f, 0.04f); break;
                case WeaponCategory.Magnum: PlayWeaponShotClip(magnumClip, _genMagnum, 0.95f, 0.03f); break;
                case WeaponCategory.Bow: PlayWeaponShotClip(bowClip, _genBow, 0.78f, 0.06f); break;
                default: PlayWeaponShotClip(handgunClip, _genHandgun, 0.78f, 0.06f); break;
            }
        }

        public void PlayKnifeSlash() => Play(knifeClip, _genKnife, 0.7f, 0.08f);
        public void PlayGrenadeThrow() => Play(grenadeThrowClip, _genGrenadeThrow, 0.75f, 0.08f);
        public void PlayEmptyClick() => Play(emptyClickClip, _genEmpty, 0.6f, 0.03f);
        public void PlayReload() => Play(reloadClip, _genReload, 0.65f, 0.02f);

        public void PlayMeleeHit(bool heavy)
        {
            CharacterAudioSet ov = FindCharacterAudioSet(_activeCharacterId);
            AudioClip charMelee = ResolveCharacterClip(
                _activeProfile != null ? _activeProfile.meleeSfx : null,
                ov != null ? ov.meleeSfx : null);
            bool voicePlayed = charMelee != null && TryPlayCharacterVoice(charMelee, 0.88f, VoicePriority.Combat, interruptSamePriority: false);
            Play(heavy ? heavyMeleeClip : meleeHitClip, heavy ? _genHeavyMelee : _genMelee, voicePlayed ? 0.55f : 0.92f, 0.05f);
        }

        public void PlaySpecialAbility()
        {
            CharacterAudioSet ov = FindCharacterAudioSet(_activeCharacterId);
            AudioClip charSpec = ResolveCharacterClip(
                _activeProfile != null ? _activeProfile.specialAbilitySfx : null,
                ov != null ? ov.specialAbilitySfx : null);
            bool voicePlayed = charSpec != null && TryPlayCharacterVoice(charSpec, 0.92f, VoicePriority.Special, interruptSamePriority: true);
            Play(heavyMeleeClip, _genHeavyMelee, voicePlayed ? 0.55f : 0.95f, 0.03f, GetCharacterPitchAccent());
        }

        public void PlayHeadshot() => Play(headshotClip, _genHeadshot, 0.80f, 0.05f);
        public void PlayEnemyHit() => Play(enemyHitClip, _genHit, 0.50f, 0.08f);

        public void PlayPlayerHurt()
        {
            CharacterAudioSet ov = FindCharacterAudioSet(_activeCharacterId);
            AudioClip charHurt = ResolveCharacterClip(
                _activeProfile != null ? _activeProfile.hurtSfx : null,
                ov != null ? ov.hurtSfx : null);
            if (charHurt != null)
            {
                bool voicePlayed = TryPlayCharacterVoice(charHurt, 0.90f, VoicePriority.Combat, interruptSamePriority: false);
                Play(playerHurtClip, _genHurt, voicePlayed ? 0.28f : 0.55f, 0.05f, GetCharacterPitchAccent());
            }
            else
            {
                Play(playerHurtClip, _genHurt, 0.82f, 0.05f, GetCharacterPitchAccent());
            }
        }

        public void PlayExplosion(bool isFlash) => Play(isFlash ? flashbangClip : explosionClip, isFlash ? _genFlash : _genExplosion, 0.92f, 0.04f, 1f, 0.08f);
        public void PlayPickup(bool isSpecial) => Play(pickupClip, _genPickup, isSpecial ? 0.80f : 0.62f, 0.03f);
        public void PlayTimeBonus() => Play(timeBonusClip, _genTimeBonus, 0.85f, 0.0f);
        public void PlayBonusTimeStart() => Play(bonusTimeStartClip, _genBonusTime, 0.88f, 0.0f);

        public void PlayHeal()
        {
            CharacterAudioSet ov = FindCharacterAudioSet(_activeCharacterId);
            AudioClip charHeal = ResolveCharacterClip(
                _activeProfile != null ? _activeProfile.healSfx : null,
                ov != null ? ov.healSfx : null);
            bool voicePlayed = charHeal != null && TryPlayCharacterVoice(charHeal, 0.88f, VoicePriority.Combat, interruptSamePriority: false);
            Play(healClip, _genHeal, voicePlayed ? 0.45f : 0.78f, 0.0f);
        }

        public void PlayBossWarning() => Play(bossWarningClip, _genBoss, 0.90f, 0.0f, 1f, 0.25f);
        public void PlayTick(bool urgent) => Play(tickClip, _genTick, urgent ? 0.72f : 0.38f, 0.0f);

        public void PlayVictoryFanfare()
        {
            StopMusic();
            CharacterAudioSet ov = FindCharacterAudioSet(_activeCharacterId);
            AudioClip charVictory = ResolveCharacterClip(
                _activeProfile != null ? _activeProfile.victorySfx : null,
                ov != null ? ov.victorySfx : null);
            bool voicePlayed = charVictory != null && TryPlayCharacterVoice(charVictory, 0.92f, VoicePriority.Critical, interruptSamePriority: true);
            Play(victoryClip, _genVictory, voicePlayed ? 0.52f : 0.90f, 0.0f);
        }

        public void PlayGameOverSting()
        {
            StopMusic();
            CharacterAudioSet ov = FindCharacterAudioSet(_activeCharacterId);
            AudioClip charDeath = ResolveCharacterClip(
                _activeProfile != null ? _activeProfile.deathSfx : null,
                ov != null ? ov.deathSfx : null);
            bool voicePlayed = charDeath != null && TryPlayCharacterVoice(charDeath, 0.92f, VoicePriority.Critical, interruptSamePriority: true);
            Play(gameOverClip, _genGameOver, voicePlayed ? 0.52f : 0.90f, 0.0f);
        }

        public void PlayMenuSelect() => Play(menuClickClip, _genMenuClick, 0.72f, 0.02f);
        public void PlayMenuLocked() => Play(menuLockedClip, _genMenuLocked, 0.70f, 0.02f);

        private void GenerateFallbackClips()
        {
            _genHandgun = CreateNoiseBurst("SFX_Handgun", 0.14f, 180f, 55f, 18f);
            _genShotgun = CreateNoiseBurst("SFX_Shotgun", 0.34f, 120f, 32f, 9f);
            _genSmg = CreateNoiseBurst("SFX_SMG", 0.09f, 260f, 100f, 26f);
            _genRifle = CreateNoiseBurst("SFX_Rifle", 0.28f, 210f, 45f, 11f);
            _genMagnum = CreateNoiseBurst("SFX_Magnum", 0.38f, 150f, 28f, 7.5f);
            _genBow = CreateToneSweep("SFX_Bow", 0.16f, 420f, 130f, 14f);
            _genKnife = CreateNoiseBurst("SFX_Knife", 0.11f, 900f, 300f, 20f);
            _genGrenadeThrow = CreateNoiseBurst("SFX_GrenadeThrow", 0.18f, 520f, 160f, 14f);
            _genEmpty = CreateToneSweep("SFX_Empty", 0.05f, 1200f, 800f, 45f);
            _genReload = CreateChime("SFX_Reload", new[] { 520f, 780f }, 0.18f);
            _genMelee = CreateNoiseBurst("SFX_Melee", 0.18f, 160f, 42f, 13f);
            _genHeavyMelee = CreateNoiseBurst("SFX_HeavyMelee", 0.32f, 110f, 26f, 8f);
            _genHeadshot = CreateToneSweep("SFX_Headshot", 0.12f, 880f, 320f, 18f);
            _genHit = CreateToneSweep("SFX_Hit", 0.07f, 260f, 110f, 30f);
            _genHurt = CreateToneSweep("SFX_Hurt", 0.24f, 220f, 85f, 9f);
            _genExplosion = CreateNoiseBurst("SFX_Explosion", 0.72f, 85f, 22f, 4.2f);
            _genFlash = CreateToneSweep("SFX_Flash", 0.55f, 2600f, 1800f, 5f);
            _genPickup = CreateChime("SFX_Pickup", new[] { 660f, 880f }, 0.16f);
            _genTimeBonus = CreateChime("SFX_TimeBonus", new[] { 587f, 880f, 1175f }, 0.34f);
            _genBonusTime = CreateChime("SFX_BonusTime", new[] { 523f, 659f, 784f, 1046f }, 0.48f);
            _genHeal = CreateChime("SFX_Heal", new[] { 440f, 554f, 659f }, 0.32f);
            _genBoss = CreateToneSweep("SFX_Boss", 0.75f, 145f, 92f, 2.2f);
            _genTick = CreateToneSweep("SFX_Tick", 0.05f, 980f, 920f, 40f);
            _genVictory = CreateChime("SFX_Victory", new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.95f);
            _genGameOver = CreateChime("SFX_GameOver", new[] { 349.23f, 311.13f, 261.63f, 196.0f }, 1.15f);
            _genMenuClick = CreateChime("SFX_MenuClick", new[] { 640f, 960f }, 0.11f);
            _genMenuLocked = CreateToneSweep("SFX_MenuLocked", 0.14f, 190f, 130f, 16f);

            _genMenuMusic = CreateThemeLoop("BGM_Menu", 104f, new[] { 110f, 110f, 130.81f, 110f, 146.83f, 130.81f, 116.54f, 98f }, new[] { 220f, 0f, 261.63f, 246.94f, 293.66f, 0f, 233.08f, 196f }, 0.25f);
        }

        private AudioClip GetOrCreateCharacterTheme(CharacterId id)
        {
            if (_genCharacterThemes.TryGetValue(id, out AudioClip cached) && cached != null)
            {
                return cached;
            }

            AudioClip created;
            switch (id)
            {
                case CharacterId.Marge: // Ada Wong - sleek driving synth espionage beat
                    created = CreateThemeLoop("BGM_Marge", 132f, new[] { 146.83f, 146.83f, 174.61f, 164.81f, 130.81f, 130.81f, 164.81f, 146.83f }, new[] { 587.33f, 523.25f, 440f, 523.25f, 587.33f, 659.25f, 523.25f, 440f }, 0.30f);
                    break;
                case CharacterId.Bart:  // Krauser - aggressive heavy industrial pulse
                    created = CreateThemeLoop("BGM_Bart", 142f, new[] { 82.41f, 82.41f, 98f, 82.41f, 110f, 98f, 87.31f, 82.41f }, new[] { 329.63f, 0f, 349.23f, 329.63f, 293.66f, 0f, 329.63f, 246.94f }, 0.32f);
                    break;
                case CharacterId.Apu:   // Wesker - sharp fast high-tech bassline
                    created = CreateThemeLoop("BGM_Apu", 138f, new[] { 123.47f, 123.47f, 146.83f, 138.59f, 110f, 123.47f, 164.81f, 146.83f }, new[] { 493.88f, 587.33f, 554.37f, 493.88f, 659.25f, 587.33f, 554.37f, 440f }, 0.30f);
                    break;
                case CharacterId.Lisa:  // HUNK - relentless frantic Mercenaries techno
                    created = CreateThemeLoop("BGM_Lisa", 148f, new[] { 98f, 98f, 116.54f, 98f, 130.81f, 116.54f, 110f, 98f }, new[] { 392f, 466.16f, 523.25f, 466.16f, 587.33f, 523.25f, 466.16f, 392f }, 0.32f);
                    break;
                default:                // Homer (Leon) - classic tense RE4 Mercenaries action groove
                    created = CreateThemeLoop("BGM_Homer", 128f, new[] { 110f, 110f, 130.81f, 123.47f, 98f, 98f, 123.47f, 110f }, new[] { 440f, 0f, 523.25f, 493.88f, 440f, 392f, 440f, 329.63f }, 0.28f);
                    break;
            }

            _genCharacterThemes[id] = created;
            return created;
        }

        private static AudioClip CreateThemeLoop(string name, float bpm, float[] bassNotes, float[] leadNotes, float gain)
        {
            const int sr = 22050;
            float beatDur = 60f / Mathf.Max(60f, bpm);
            float stepDur = beatDur * 0.5f;
            int steps = Mathf.Max(4, bassNotes.Length);
            float totalDur = steps * stepDur;
            int count = Mathf.RoundToInt(sr * totalDur);
            float[] data = new float[count];

            float bassPhase = 0f;
            float leadPhase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sr;
                int stepIdx = Mathf.Min(steps - 1, Mathf.FloorToInt(t / stepDur));
                float localT = t - stepIdx * stepDur;
                float stepNorm = localT / stepDur;

                float bassFreq = bassNotes[stepIdx % bassNotes.Length];
                float leadFreq = leadNotes[stepIdx % leadNotes.Length];

                bassPhase += 2f * Mathf.PI * bassFreq / sr;
                float bassEnv = Mathf.Exp(-localT * 6.5f);
                float bassWave = (Mathf.Sin(bassPhase) * 0.65f + Mathf.Sign(Mathf.Sin(bassPhase)) * 0.22f) * bassEnv;

                float leadWave = 0f;
                if (leadFreq > 10f)
                {
                    leadPhase += 2f * Mathf.PI * leadFreq / sr;
                    float leadEnv = Mathf.Exp(-localT * 5.2f) * Mathf.Clamp01(stepNorm * 14f);
                    leadWave = (Mathf.Sin(leadPhase) * 0.55f + Mathf.Sin(leadPhase * 2f) * 0.18f) * leadEnv * 0.42f;
                }

                float kick = 0f;
                if (stepIdx % 2 == 0 && localT < 0.09f)
                {
                    float kickFreq = Mathf.Lerp(115f, 38f, localT / 0.09f);
                    kick = Mathf.Sin(2f * Mathf.PI * kickFreq * localT) * Mathf.Exp(-localT * 28f) * 0.55f;
                }

                data[i] = Mathf.Clamp((bassWave * 0.65f + leadWave + kick) * gain, -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create(name, count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateNoiseBurst(string name, float duration, float fStart, float fEnd, float decay)
        {
            const int sr = 22050;
            int count = Mathf.Max(256, Mathf.RoundToInt(sr * duration));
            float[] data = new float[count];
            float phase = 0f;
            var rng = new System.Random(name.GetHashCode());

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * decay);
                float freq = Mathf.Lerp(fStart, fEnd, t / duration);
                phase += 2f * Mathf.PI * freq / sr;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                float thump = Mathf.Sin(phase);
                data[i] = Mathf.Clamp((noise * 0.65f + thump * 0.55f) * env, -1f, 1f);
            }

            var clip = AudioClip.Create(name, count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateToneSweep(string name, float duration, float fStart, float fEnd, float decay)
        {
            const int sr = 22050;
            int count = Mathf.Max(256, Mathf.RoundToInt(sr * duration));
            float[] data = new float[count];
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * decay);
                float freq = Mathf.Lerp(fStart, fEnd, t / duration);
                phase += 2f * Mathf.PI * freq / sr;
                data[i] = Mathf.Sin(phase) * env * 0.75f;
            }

            var clip = AudioClip.Create(name, count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateChime(string name, float[] notes, float duration)
        {
            const int sr = 22050;
            int count = Mathf.Max(256, Mathf.RoundToInt(sr * duration));
            float[] data = new float[count];
            float step = duration / Mathf.Max(1, notes.Length);

            for (int i = 0; i < count; i++)
            {
                float t = i / (float)sr;
                int idx = Mathf.Min(notes.Length - 1, Mathf.FloorToInt(t / step));
                float localT = t - idx * step;
                float env = Mathf.Exp(-localT * 10f);
                data[i] = Mathf.Sin(2f * Mathf.PI * notes[idx] * t) * env * 0.55f;
            }

            var clip = AudioClip.Create(name, count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
