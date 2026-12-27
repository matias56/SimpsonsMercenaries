using SimpsonsMercenaries.Combat;
using SimpsonsMercenaries.Core;
using SimpsonsMercenaries.Data;
using SimpsonsMercenaries.Enemies;
using SimpsonsMercenaries.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SimpsonsMercenaries.UI
{
    /*HUD del juego */
    public class MercenariesHUD : MonoBehaviour
    {
        public static MercenariesHUD Instance { get; private set; }

        [Header("Fuente y Assets")]
        public MercenariesHudTheme theme;
        public Font hudFont;
        public Sprite handgunBulletsIcon;
        public Sprite shotgunShellsIcon;
        public Sprite pebblesIcon;
        public Sprite donutIcon;
        public Sprite duffCanIcon;
        public Sprite fragGrenadeIcon;
        public Sprite incendiaryGrenadeIcon;
        public Sprite flashGrenadeIcon;

        private struct ItemSlotCard
        {
            public GameObject root;
            public RectTransform rect;
            public Image background;
            public Outline border;
            public Image icon;
            public Text keyBadge;
            public Text subLabel;
            public Text countText;
        }

        private RE4PlayerController _player;
        private PlayerHealth _health;
        private PlayerInventory _inventory;
        private RE4WeaponController _weapons;
        private MercenariesGameManager _boundGameManager;
        private Font _font;

        private GameObject _timerPanel;
        private Text _timerText;
        private GameObject _bonusTimePanel;
        private Image _bonusTimeFill;
        private Text _bonusTimeLabel;

        private GameObject _bossBarPanel;
        private Image _bossBarFill;
        private Text _bossBarLabel;

        private GameObject _scorePanel;
        private Text _scoreText;
        private Text _killsText;
        private GameObject _comboPanel;
        private Text _comboCountText;
        private Image _comboBarFill;

        private Text _bannerText;
        private float _bannerTimer;
        private GameObject _promptPanel;
        private Text _promptText;

        private Text _characterTagText;
        private Image _healthBarFill;
        private Text _healthValueText;
        private Text _weaponNameText;
        private Text _ammoText;
        private GameObject _reloadPanel;
        private Image _reloadFill;
        private GameObject _specialPanel;
        private Image _specialFill;
        private Text _specialLabel;

        private RectTransform _itemsDockRect;
        private ItemSlotCard _handgunCard;
        private ItemSlotCard _shotgunCard;
        private ItemSlotCard _thirdWeaponCard;
        private ItemSlotCard _donutCard;
        private ItemSlotCard _duffCanCard;
        private ItemSlotCard _fragCard;
        private ItemSlotCard _incendiaryCard;
        private ItemSlotCard _flashCard;
        private int _lastDockWeaponSlots = -1;

        private struct PauseRosterButtonRef
        {
            public CharacterProfile profile;
            public Button button;
            public Image background;
            public Text label;
        }

        private GameObject _pauseOverlay;
        private readonly System.Collections.Generic.List<PauseRosterButtonRef> _pauseRosterButtons = new System.Collections.Generic.List<PauseRosterButtonRef>();
        private GameObject _victoryOverlay;
        private Text _victoryScoreText;
        private Text _victoryStarsText;
        private Text _victoryStatsText;
        private Text _victoryUnlockText;
        private GameObject _gameOverOverlay;

        private static readonly Color CardBgNormal = new Color(0.06f, 0.06f, 0.08f, 0.86f);
        private static readonly Color CardBgSelected = new Color(0.18f, 0.14f, 0.04f, 0.94f);
        private static readonly Color BorderNormal = new Color(0.32f, 0.34f, 0.40f, 0.85f);
        private static readonly Color BorderEquipped = new Color(1f, 0.86f, 0.16f, 1f);
        private static readonly Color BorderFrag = new Color(0.42f, 0.95f, 0.42f, 1f);
        private static readonly Color BorderIncendiary = new Color(1f, 0.45f, 0.16f, 1f);
        private static readonly Color BorderFlash = new Color(0.42f, 0.85f, 1f, 1f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterSceneLoadedBootstrap()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureHudPresent();
        }

        private static void EnsureHudPresent()
        {
            if (FindFirstObjectByType<MercenariesHUD>() != null) return;
            if (FindFirstObjectByType<RE4PlayerController>() == null) return;

            var hudObj = new GameObject("MercenariesHUD");
            hudObj.AddComponent<MercenariesHUD>();
        }

        public static void ShowRuntimeBanner(string text, Color color, float duration = 1.6f)
        {
            if (Instance != null)
            {
                Instance.ShowBanner(text, color, duration);
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            ResolveThemeAssets();
            EnsureEventSystem();
            BuildHUDCanvas();
        }

        private void Start()
        {
            ResolvePlayerReferences();
            EnsureGameManagerBinding();
            BuildPauseRosterButtons();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_boundGameManager != null)
            {
                _boundGameManager.OnBannerNotification -= ShowBanner;
                _boundGameManager.OnStateChanged -= HandleMatchStateChanged;
                _boundGameManager = null;
            }
        }

        private void EnsureGameManagerBinding()
        {
            MercenariesGameManager gm = MercenariesGameManager.Instance;
            if (gm == null || gm == _boundGameManager) return;

            if (_boundGameManager != null)
            {
                _boundGameManager.OnBannerNotification -= ShowBanner;
                _boundGameManager.OnStateChanged -= HandleMatchStateChanged;
            }

            _boundGameManager = gm;
            _boundGameManager.OnBannerNotification += ShowBanner;
            _boundGameManager.OnStateChanged += HandleMatchStateChanged;
            HandleMatchStateChanged(_boundGameManager.State);
        }

        private void ResolveThemeAssets()
        {
            if (theme == null)
            {
                theme = Resources.Load<MercenariesHudTheme>("MercenariesHudTheme");
            }

            if (theme != null)
            {
                if (hudFont == null) hudFont = theme.hudFont;
                if (handgunBulletsIcon == null) handgunBulletsIcon = theme.handgunBulletsIcon;
                if (shotgunShellsIcon == null) shotgunShellsIcon = theme.shotgunShellsIcon;
                if (pebblesIcon == null) pebblesIcon = theme.pebblesIcon;
                if (donutIcon == null) donutIcon = theme.donutIcon;
                if (duffCanIcon == null) duffCanIcon = theme.duffCanIcon;
                if (fragGrenadeIcon == null) fragGrenadeIcon = theme.fragGrenadeIcon;
                if (incendiaryGrenadeIcon == null) incendiaryGrenadeIcon = theme.incendiaryGrenadeIcon;
                if (flashGrenadeIcon == null) flashGrenadeIcon = theme.flashGrenadeIcon;
            }

#if UNITY_EDITOR
            const string folder = "Assets/FinkHeavy Regular";
            if (hudFont == null) hudFont = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>($"{folder}/FinkHeavy Regular.ttf");
            if (handgunBulletsIcon == null) handgunBulletsIcon = LoadEditorSprite($"{folder}/Handgun Bullets.png");
            if (shotgunShellsIcon == null) shotgunShellsIcon = LoadEditorSprite($"{folder}/Shotgun Shells.png");
            if (pebblesIcon == null) pebblesIcon = LoadEditorSprite($"{folder}/Pebbles.png");
            if (donutIcon == null) donutIcon = LoadEditorSprite($"{folder}/Donut.png");
            if (duffCanIcon == null) duffCanIcon = LoadEditorSprite($"{folder}/Duff Can.png");
            if (fragGrenadeIcon == null) fragGrenadeIcon = LoadEditorSprite($"{folder}/Frag Grenade.png");
            if (incendiaryGrenadeIcon == null) incendiaryGrenadeIcon = LoadEditorSprite($"{folder}/Incendiary Grenade.png");
            if (flashGrenadeIcon == null) flashGrenadeIcon = LoadEditorSprite($"{folder}/Flash Grenade.png");
#endif

            _font = hudFont;
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

#if UNITY_EDITOR
        private static Sprite LoadEditorSprite(string assetPath)
        {
            Object[] all = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] is Sprite s) return s;
            }

            Sprite direct = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (direct != null) return direct;

            Texture2D tex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (tex != null)
            {
                return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            }
            return null;
        }
#endif

        private void ResolvePlayerReferences()
        {
            if (_player == null)
            {
                _player = FindFirstObjectByType<RE4PlayerController>();
            }
            if (_player != null)
            {
                if (_health == null) _health = _player.health != null ? _player.health : _player.GetComponent<PlayerHealth>();
                if (_inventory == null) _inventory = _player.inventory != null ? _player.inventory : _player.GetComponent<PlayerInventory>();
                if (_weapons == null) _weapons = _player.weaponController != null ? _player.weaponController : _player.GetComponent<RE4WeaponController>();
            }
        }

        private void Update()
        {
            if (_player == null || _health == null || _inventory == null || _weapons == null)
            {
                ResolvePlayerReferences();
            }

            EnsureGameManagerBinding();

            var gm = MercenariesGameManager.Instance;
            bool hasMatchManager = gm != null;
            bool gameplayActive = !hasMatchManager || gm.IsGameplayActive;
            bool isEndScreenOpen = hasMatchManager && (gm.State == MercenariesMatchState.FinishedSurvived || gm.State == MercenariesMatchState.FinishedDied);

            // Match-mode panels (Timer, Bonus Time, Score, Combo)
            if (_timerPanel != null) _timerPanel.SetActive(hasMatchManager && !isEndScreenOpen);
            if (_scorePanel != null) _scorePanel.SetActive(hasMatchManager && !isEndScreenOpen);

            if (hasMatchManager)
            {
                float t = Mathf.Max(0f, gm.TimeRemaining);
                int mins = Mathf.FloorToInt(t / 60f);
                int secs = Mathf.FloorToInt(t % 60f);
                int centis = Mathf.FloorToInt((t - Mathf.Floor(t)) * 100f);
                _timerText.text = $"{mins:00}:{secs:00}.{centis:00}";
                if (gm.State == MercenariesMatchState.DeathSequence)
                {
                    _timerText.color = new Color(0.85f, 0.28f, 0.25f);
                }
                else if (gm.State == MercenariesMatchState.VictorySequence)
                {
                    _timerText.color = new Color(1f, 0.88f, 0.20f);
                }
                else if (t <= 15f)
                {
                    float pulse = 0.65f + 0.35f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 8f));
                    _timerText.color = new Color(1f, 0.18f * pulse, 0.15f * pulse);
                }
                else if (t <= 30f)
                {
                    _timerText.color = new Color(1f, 0.55f, 0.2f);
                }
                else
                {
                    _timerText.color = new Color(0.98f, 0.96f, 0.88f);
                }

                _bonusTimePanel.SetActive(gm.IsBonusTimeActive && !isEndScreenOpen);
                if (gm.IsBonusTimeActive)
                {
                    _bonusTimeFill.fillAmount = Mathf.Clamp01(gm.BonusTimeRemaining / Mathf.Max(1f, gm.BonusTimeDuration));
                    _bonusTimeLabel.text = $"BONUS TIME +1000/KILL  {gm.BonusTimeRemaining:0.0}s";
                }

                _scoreText.text = $"SCORE  {gm.Score:N0}";
                _killsText.text = $"KILLS  {gm.TotalKills}";

                bool hasCombo = gm.CurrentCombo >= 2 && !isEndScreenOpen;
                _comboPanel.SetActive(hasCombo);
                if (hasCombo)
                {
                    _comboCountText.text = $"{gm.CurrentCombo}  COMBO!";
                    _comboBarFill.fillAmount = gm.ComboTimerNormalized;
                    _comboBarFill.color = gm.ComboTimerNormalized < 0.3f
                        ? new Color(1f, 0.2f, 0.15f)
                        : new Color(1f, 0.78f, 0.12f);
                }
            }
            else
            {
                if (_bonusTimePanel != null) _bonusTimePanel.SetActive(false);
                if (_comboPanel != null) _comboPanel.SetActive(false);
            }

            if (_bannerTimer > 0f)
            {
                _bannerTimer -= Time.unscaledDeltaTime;
                if (_bannerTimer <= 0f) _bannerText.text = string.Empty;
            }

            UpdateBossHealthBar();

            string prompt = _player != null ? _player.ActivePromptLabel : string.Empty;
            bool showPrompt = gameplayActive && !string.IsNullOrEmpty(prompt);
            _promptPanel.SetActive(showPrompt);
            if (showPrompt)
            {
                _promptText.text = prompt;
            }

            if (_player != null && _player.characterProfile != null)
            {
                var p = _player.characterProfile;
                _characterTagText.text = $"{p.displayName.ToUpper()}";
                _characterTagText.color = p.accentColor;

                bool hasSpecial = p.specialAbility != SpecialAbilityType.None;
                _specialPanel.SetActive(hasSpecial);
                if (hasSpecial)
                {
                    float pct = _player.SpecialChargeNormalized;
                    _specialFill.fillAmount = pct;
                    _specialLabel.text = pct >= 0.999f ? $"[Q] {p.specialDisplayName} READY!" : $"{p.specialDisplayName} {Mathf.RoundToInt(pct * 100f)}%";
                    _specialFill.color = pct >= 0.999f ? new Color(1f, 0.35f, 0.1f) : new Color(0.75f, 0.5f, 0.15f);
                }
            }

            if (_health != null)
            {
                float hpNorm = _health.HealthNormalized;
                _healthBarFill.fillAmount = hpNorm;
                FireBurnEffect playerBurn = _player != null ? _player.GetComponent<FireBurnEffect>() : _health.GetComponent<FireBurnEffect>();
                bool isOnFire = playerBurn != null && playerBurn.IsBurning;

                if (isOnFire)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 14f);
                    _healthBarFill.color = Color.Lerp(new Color(1f, 0.35f, 0.08f), new Color(1f, 0.72f, 0.12f), pulse);
                    _healthValueText.text = $"HP {Mathf.CeilToInt(_health.currentHealth)} / {Mathf.CeilToInt(_health.maxHealth)}  [ON FIRE]";
                }
                else
                {
                    _healthBarFill.color = hpNorm > 0.55f
                        ? new Color(0.22f, 0.88f, 0.34f)
                        : (hpNorm > 0.25f ? new Color(0.98f, 0.78f, 0.15f) : new Color(0.95f, 0.18f, 0.15f));
                    _healthValueText.text = $"HP {Mathf.CeilToInt(_health.currentHealth)} / {Mathf.CeilToInt(_health.maxHealth)}";
                }
            }

            if (_inventory != null)
            {
                var currentSlot = _inventory.CurrentSlot;
                if (_player != null && _player.IsAimingKnife)
                {
                    _weaponNameText.text = _inventory.knifeWeapon != null && !string.IsNullOrWhiteSpace(_inventory.knifeWeapon.displayName)
                        ? _inventory.knifeWeapon.displayName.ToUpper()
                        : "COMBAT KNIFE";
                    _ammoText.text = "INF";
                }
                else if (currentSlot != null && currentSlot.weapon != null)
                {
                    _weaponNameText.text = currentSlot.weapon.displayName.ToUpper();
                    if (currentSlot.IsGrenade)
                    {
                        _ammoText.text = $"x{currentSlot.ammoInMagazine + currentSlot.reserveAmmo}";
                    }
                    else
                    {
                        _ammoText.text = $"{currentSlot.ammoInMagazine} / {currentSlot.reserveAmmo}";
                    }
                }

                int gunSlotCount = _inventory.weaponSlots != null ? _inventory.weaponSlots.Count : 0;
                int visibleWeaponCards = Mathf.Clamp(gunSlotCount, 1, 3);
                RefreshItemsDockLayout(visibleWeaponCards);

                UpdateWeaponSlotCard(_handgunCard, gunSlotCount > 0 ? _inventory.weaponSlots[0] : null, currentSlot, "1");
                if (visibleWeaponCards >= 2)
                {
                    UpdateWeaponSlotCard(_shotgunCard, gunSlotCount > 1 ? _inventory.weaponSlots[1] : null, currentSlot, "2");
                }
                if (visibleWeaponCards >= 3)
                {
                    UpdateWeaponSlotCard(_thirdWeaponCard, _inventory.weaponSlots[2], currentSlot, "3");
                }

                int donuts = _inventory.DonutCount;
                UpdateItemCard(_donutCard, donuts.ToString(), donuts > 0, false, BorderEquipped, "Z");

                int duffCans = _inventory.DuffCanCount;
                UpdateItemCard(_duffCanCard, duffCans.ToString(), duffCans > 0, false, BorderEquipped, "X");

                GrenadeType selectedGrenade = _inventory.SelectedGrenadeType;
                string grenadeCycleHint = gunSlotCount >= 3 ? "4" : "3";

                int fragCount = _inventory.GetGrenadeCount(GrenadeType.Hand);
                bool fragSelected = selectedGrenade == GrenadeType.Hand;
                UpdateItemCard(_fragCard, fragCount.ToString(), fragCount > 0, fragSelected, BorderFrag, fragSelected ? "F" : grenadeCycleHint);

                int incCount = _inventory.GetGrenadeCount(GrenadeType.Incendiary);
                bool incSelected = selectedGrenade == GrenadeType.Incendiary;
                UpdateItemCard(_incendiaryCard, incCount.ToString(), incCount > 0, incSelected, BorderIncendiary, incSelected ? "F" : grenadeCycleHint);

                int flashCount = _inventory.GetGrenadeCount(GrenadeType.Flash);
                bool flashSelected = selectedGrenade == GrenadeType.Flash;
                UpdateItemCard(_flashCard, flashCount.ToString(), flashCount > 0, flashSelected, BorderFlash, flashSelected ? "F" : grenadeCycleHint);
            }

            if (_weapons != null)
            {
                _reloadPanel.SetActive(_weapons.IsReloading);
                if (_weapons.IsReloading)
                {
                    _reloadFill.fillAmount = _weapons.ReloadProgress;
                }
            }
        }

        private void UpdateWeaponSlotCard(ItemSlotCard card, WeaponSlotState slot, WeaponSlotState currentSlot, string keyLabel)
        {
            int total = slot != null ? (slot.ammoInMagazine + slot.reserveAmmo) : 0;
            string countLabel = slot != null ? $"{slot.ammoInMagazine}/{slot.reserveAmmo}" : "0";
            bool active = slot != null && currentSlot == slot && (_player == null || !_player.IsAimingKnife);

            if (slot != null && slot.weapon != null)
            {
                if (card.subLabel != null)
                {
                    card.subLabel.text = GetWeaponShortCaliberLabel(slot.weapon);
                }
                if (card.icon != null)
                {
                    Sprite desiredIcon = GetWeaponAmmoSprite(slot.weapon.category);
                    if (desiredIcon != null)
                    {
                        card.icon.sprite = desiredIcon;
                        card.icon.enabled = true;
                    }
                }
            }

            UpdateItemCard(card, countLabel, total > 0, active, BorderEquipped, keyLabel);
        }

        private Sprite GetWeaponAmmoSprite(WeaponCategory category)
        {
            switch (category)
            {
                case WeaponCategory.Bow:
                    return pebblesIcon != null ? pebblesIcon : (shotgunShellsIcon != null ? shotgunShellsIcon : handgunBulletsIcon);
                case WeaponCategory.Shotgun:
                case WeaponCategory.Rifle:
                    return shotgunShellsIcon != null ? shotgunShellsIcon : handgunBulletsIcon;
                default:
                    return handgunBulletsIcon != null ? handgunBulletsIcon : shotgunShellsIcon;
            }
        }

        private static string GetWeaponShortCaliberLabel(WeaponData weapon)
        {
            if (weapon == null) return "9MM";
            switch (weapon.category)
            {
                case WeaponCategory.Shotgun: return "SHELL";
                case WeaponCategory.SMG: return "SMG";
                case WeaponCategory.Rifle: return "RIFLE";
                case WeaponCategory.Magnum: return "MAG";
                case WeaponCategory.Bow:
                    return !string.IsNullOrEmpty(weapon.displayName) &&
                           weapon.displayName.IndexOf("sling", System.StringComparison.OrdinalIgnoreCase) >= 0
                        ? "PEBBLE"
                        : "ARROW";
                default: return "9MM";
            }
        }

        private void RefreshItemsDockLayout(int visibleWeaponCards)
        {
            if (_lastDockWeaponSlots == visibleWeaponCards || _itemsDockRect == null) return;
            _lastDockWeaponSlots = visibleWeaponCards;

            const float cardW = 88f;
            const float spacing = 8f;
            bool showSecond = visibleWeaponCards >= 2;
            bool showThird = visibleWeaponCards >= 3;
            int shownWeaponCards = showThird ? 3 : (showSecond ? 2 : 1);
            int totalCards = 5 + shownWeaponCards;

            if (_shotgunCard.root != null)
            {
                _shotgunCard.root.SetActive(showSecond);
            }
            if (_thirdWeaponCard.root != null)
            {
                _thirdWeaponCard.root.SetActive(showThird);
            }

            float dockW = totalCards * cardW + (totalCards - 1) * spacing + 26f;
            _itemsDockRect.sizeDelta = new Vector2(dockW, 124f);
            _itemsDockRect.anchoredPosition = new Vector2(-dockW * 0.5f - 25f, 76f);

            float totalRowW = totalCards * cardW + (totalCards - 1) * spacing;
            float startX = -totalRowW * 0.5f + cardW * 0.5f;

            int idx = 0;
            PositionCard(_handgunCard, startX + (cardW + spacing) * idx++);
            if (showSecond)
            {
                PositionCard(_shotgunCard, startX + (cardW + spacing) * idx++);
            }
            if (showThird)
            {
                PositionCard(_thirdWeaponCard, startX + (cardW + spacing) * idx++);
            }
            PositionCard(_donutCard, startX + (cardW + spacing) * idx++);
            PositionCard(_duffCanCard, startX + (cardW + spacing) * idx++);
            PositionCard(_fragCard, startX + (cardW + spacing) * idx++);
            PositionCard(_incendiaryCard, startX + (cardW + spacing) * idx++);
            PositionCard(_flashCard, startX + (cardW + spacing) * idx++);
        }

        private static void PositionCard(ItemSlotCard card, float x)
        {
            if (card.rect != null)
            {
                card.rect.anchoredPosition = new Vector2(x, 0f);
            }
        }

        private static void UpdateItemCard(ItemSlotCard card, string countLabel, bool hasItems, bool highlighted, Color highlightColor, string keyLabel)
        {
            if (card.countText != null)
            {
                card.countText.text = countLabel;
                card.countText.color = hasItems
                    ? (highlighted ? new Color(1f, 0.94f, 0.35f) : Color.white)
                    : new Color(0.55f, 0.55f, 0.58f, 0.9f);
            }

            if (card.icon != null)
            {
                card.icon.color = hasItems ? Color.white : new Color(0.5f, 0.5f, 0.5f, 0.42f);
            }

            if (card.background != null)
            {
                card.background.color = highlighted ? CardBgSelected : CardBgNormal;
            }

            if (card.border != null)
            {
                card.border.effectColor = highlighted ? highlightColor : BorderNormal;
            }

            if (card.keyBadge != null)
            {
                card.keyBadge.text = keyLabel;
                card.keyBadge.color = highlighted ? highlightColor : new Color(0.88f, 0.88f, 0.92f, 0.85f);
            }
        }

        private void UpdateBossHealthBar()
        {
            if (_bossBarPanel == null) return;

            if (MercenariesGameManager.Instance != null && MercenariesGameManager.Instance.IsMatchEndingOrEnded)
            {
                if (_bossBarPanel.activeSelf) _bossBarPanel.SetActive(false);
                return;
            }

            MercenaryEnemy activeBoss = null;
            float bestDistSq = float.MaxValue;
            Vector3 playerPos = _player != null ? _player.transform.position : Vector3.zero;

            var bosses = MercenaryEnemy.ActiveMiniBosses;
            for (int i = bosses.Count - 1; i >= 0; i--)
            {
                MercenaryEnemy b = bosses[i];
                if (b == null || b.IsDead)
                {
                    bosses.RemoveAt(i);
                    continue;
                }

                float dSq = _player != null ? (b.transform.position - playerPos).sqrMagnitude : 0f;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    activeBoss = b;
                }
            }

            if (activeBoss == null)
            {
                if (_bossBarPanel.activeSelf) _bossBarPanel.SetActive(false);
                return;
            }

            if (!_bossBarPanel.activeSelf) _bossBarPanel.SetActive(true);

            _bossBarFill.fillAmount = activeBoss.HealthNormalized;
            bool enraged = activeBoss.chainsawBoss != null && activeBoss.chainsawBoss.IsEnraged;
            bool stunned = activeBoss.StunState != EnemyStunState.None;

            string nameUpper = activeBoss.DisplayName.ToUpper();
            if (stunned)
            {
                float pulse = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 10f));
                _bossBarFill.color = Color.Lerp(new Color(0.95f, 0.65f, 0.12f), new Color(1f, 0.92f, 0.25f), pulse);
                _bossBarLabel.text = $"{nameUpper}  —  STAGGERED! [E] KICK";
            }
            else if (enraged)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 12f);
                _bossBarFill.color = Color.Lerp(new Color(0.95f, 0.12f, 0.08f), new Color(1f, 0.44f, 0.10f), pulse);
                _bossBarLabel.text = $"{nameUpper}  [ENRAGED!]  {Mathf.CeilToInt(activeBoss.CurrentHealth)} / {Mathf.CeilToInt(activeBoss.MaxHealth)}";
            }
            else
            {
                _bossBarFill.color = new Color(0.86f, 0.16f, 0.12f);
                _bossBarLabel.text = $"{nameUpper}  {Mathf.CeilToInt(activeBoss.CurrentHealth)} / {Mathf.CeilToInt(activeBoss.MaxHealth)}";
            }
        }

        private void ShowBanner(string text, Color color, float duration)
        {
            if (_bannerText == null) return;
            _bannerText.text = text;
            _bannerText.color = color;
            _bannerTimer = duration;
        }

        private void HandleMatchStateChanged(MercenariesMatchState newState)
        {
            if (_pauseOverlay != null)
            {
                bool paused = newState == MercenariesMatchState.Paused;
                if (paused) RefreshPauseRosterButtons();
                _pauseOverlay.SetActive(paused);
            }
            if (_victoryOverlay != null) _victoryOverlay.SetActive(newState == MercenariesMatchState.FinishedSurvived);
            if (_gameOverOverlay != null) _gameOverOverlay.SetActive(newState == MercenariesMatchState.FinishedDied);

            if ((newState == MercenariesMatchState.FinishedSurvived || newState == MercenariesMatchState.FinishedDied) && _bannerText != null)
            {
                _bannerText.text = string.Empty;
                _bannerTimer = 0f;
            }

            if (newState == MercenariesMatchState.FinishedSurvived && MercenariesGameManager.Instance != null)
            {
                var gm = MercenariesGameManager.Instance;
                int stars = gm.GetStarRank();

                if (_victoryScoreText != null)
                {
                    _victoryScoreText.text = $"SCORE  {gm.Score:N0}";
                }
                if (_victoryStarsText != null)
                {
                    _victoryStarsText.text = new string('★', stars) + new string('☆', 5 - stars) + $"   ({stars}-STAR RANK)";
                }
                if (_victoryStatsText != null)
                {
                    _victoryStatsText.text =
                        $"STAGE:             {MercenariesGameSession.GetZoneDisplayName(gm.ActiveZone).ToUpper()}\n" +
                        $"ENEMIES KILLED:    {gm.TotalKills}\n" +
                        $"MAX COMBO:         {gm.MaxCombo}x\n" +
                        $"MELEE / HEADSHOTS: {gm.MeleeKills} / {gm.HeadshotKills}\n" +
                        $"BOSSES / TIME +:   {gm.BossKills} / {gm.TimeBonusesCollected}\n" +
                        $"ACCURACY:          {gm.AccuracyPercent:0.0}%";
                }
                if (_victoryUnlockText != null)
                {
                    if (gm.UnlockedNewCharacterOnVictory)
                    {
                        string unlockedName = MercenariesGameSession.GetCharacterShortName(gm.NewlyUnlockedCharacter).ToUpper();
                        _victoryUnlockText.text = $"★ NEW CHARACTER UNLOCKED: {unlockedName}! ★";
                        _victoryUnlockText.color = new Color(1f, 0.92f, 0.22f);
                    }
                    else if (MercenariesGameSession.TryGetNextCharacter(gm.ActiveCharacterId, out CharacterId nextChar) &&
                             !MercenariesGameSession.IsCharacterUnlocked(nextChar))
                    {
                        string curName = MercenariesGameSession.GetCharacterShortName(gm.ActiveCharacterId).ToUpper();
                        string nextName = MercenariesGameSession.GetCharacterShortName(nextChar).ToUpper();
                        _victoryUnlockText.text = $"REACH 5★ (60,000+ PTS) WITH {curName} TO UNLOCK {nextName}!";
                        _victoryUnlockText.color = new Color(0.86f, 0.88f, 0.94f);
                    }
                    else
                    {
                        _victoryUnlockText.text = string.Empty;
                    }
                }
            }
        }

        private void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        private void BuildHUDCanvas()
        {
            var canvas = GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = GetComponent<CanvasScaler>();
            if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();

            _timerPanel = CreatePanel(transform, "TimerPanel", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(310f, 70f), new Color(0.05f, 0.05f, 0.06f, 0.78f));
            _timerText = CreateText(_timerPanel.transform, "TimerText", "02:00.00", 44, TextAnchor.MiddleCenter, Color.white, Vector2.zero, new Vector2(300f, 64f), FontStyle.Normal);

            _bonusTimePanel = CreatePanel(transform, "BonusTimePanel", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(360f, 34f), new Color(0.18f, 0.12f, 0.02f, 0.88f));
            _bonusTimeFill = CreateFillBar(_bonusTimePanel.transform, new Color(1f, 0.82f, 0.12f));
            _bonusTimeLabel = CreateText(_bonusTimePanel.transform, "BonusLabel", "BONUS TIME +1000/KILL", 18, TextAnchor.MiddleCenter, Color.black, Vector2.zero, new Vector2(350f, 30f), FontStyle.Normal);
            _bonusTimePanel.SetActive(false);

            _bossBarPanel = CreatePanel(transform, "BossBarPanel", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(460f, 40f), new Color(0.10f, 0.03f, 0.03f, 0.90f));
            AddOutline(_bossBarPanel, new Color(0.95f, 0.24f, 0.14f, 0.95f), 2f);
            _bossBarFill = CreateFillBar(_bossBarPanel.transform, new Color(0.88f, 0.16f, 0.12f));
            _bossBarLabel = CreateText(_bossBarPanel.transform, "BossBarLabel", "CHAINSAW FLANDERS", 20, TextAnchor.MiddleCenter, Color.white, Vector2.zero, new Vector2(448f, 34f), FontStyle.Normal);
            AddOutline(_bossBarLabel.gameObject, Color.black, 1.5f);
            _bossBarPanel.SetActive(false);

            _scorePanel = CreatePanel(transform, "ScorePanel", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-190f, -52f), new Vector2(330f, 84f), new Color(0.05f, 0.05f, 0.06f, 0.78f));
            _scoreText = CreateText(_scorePanel.transform, "ScoreText", "SCORE  0", 30, TextAnchor.MiddleRight, new Color(1f, 0.9f, 0.25f), new Vector2(-12f, 16f), new Vector2(300f, 40f), FontStyle.Normal);
            _killsText = CreateText(_scorePanel.transform, "KillsText", "KILLS  0", 22, TextAnchor.MiddleRight, new Color(0.92f, 0.92f, 0.92f), new Vector2(-12f, -20f), new Vector2(300f, 32f), FontStyle.Normal);

            _comboPanel = CreatePanel(transform, "ComboPanel", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-190f, -138f), new Vector2(330f, 66f), new Color(0.28f, 0.08f, 0.04f, 0.85f));
            _comboCountText = CreateText(_comboPanel.transform, "ComboText", "2 COMBO!", 30, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.18f), new Vector2(0f, 10f), new Vector2(310f, 38f), FontStyle.Normal);
            var comboBarBg = CreatePanel(_comboPanel.transform, "ComboBarBg", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(296f, 12f), new Color(0.1f, 0.1f, 0.1f, 0.9f));
            _comboBarFill = CreateFillBar(comboBarBg.transform, new Color(1f, 0.78f, 0.12f));
            _comboPanel.SetActive(false);

            var hintBg = CreatePanel(transform, "ControlsHint", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(295f, -66f), new Vector2(550f, 106f), new Color(0.05f, 0.05f, 0.06f, 0.64f));
            CreateText(hintBg.transform, "HintText",
                "CONTROLS:\nWASD Move | Shift Run | S+Shift 180 Turn | RMB Aim + LMB Fire\nLCtrl+LMB Knife | R Reload | 1-2 Weapons | E Melee/Interact\nZ Donut (Light Heal) | X Duff Can (Heavy Heal) | 3 Cycle Grenade | F Throw",
                15, TextAnchor.MiddleLeft, new Color(0.95f, 0.96f, 0.98f), new Vector2(10f, 0f), new Vector2(530f, 98f), FontStyle.Normal);

            _bannerText = CreateText(transform, "BannerText", "", 36, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.18f), new Vector2(0f, 260f), new Vector2(1100f, 64f), FontStyle.Normal);
            AddOutline(_bannerText.gameObject, Color.black, 2f);

            _promptPanel = CreatePanel(transform, "PromptPanel", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 185f), new Vector2(440f, 62f), new Color(0.08f, 0.08f, 0.1f, 0.88f));
            AddOutline(_promptPanel, new Color(1f, 0.86f, 0.16f, 0.95f), 2f);
            _promptText = CreateText(_promptPanel.transform, "PromptText", "[E] KICK", 32, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.2f), Vector2.zero, new Vector2(420f, 54f), FontStyle.Normal);
            _promptPanel.SetActive(false);

            _reloadPanel = CreatePanel(transform, "ReloadPanel", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 255f), new Vector2(260f, 30f), new Color(0.08f, 0.08f, 0.1f, 0.88f));
            _reloadFill = CreateFillBar(_reloadPanel.transform, new Color(0.35f, 0.85f, 1f));
            CreateText(_reloadPanel.transform, "ReloadLbl", "RELOADING...", 18, TextAnchor.MiddleCenter, Color.white, Vector2.zero, new Vector2(248f, 26f), FontStyle.Normal);
            _reloadPanel.SetActive(false);

            const float dockWidth = 690f;
            const float dockCenterX = -370f;

            var statusBg = CreatePanel(transform, "StatusPanel", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(dockCenterX, 192f), new Vector2(dockWidth, 84f), new Color(0.05f, 0.05f, 0.07f, 0.86f));
            AddOutline(statusBg, new Color(0.32f, 0.34f, 0.40f, 0.85f), 2f);

            _characterTagText = CreateText(statusBg.transform, "CharTag", "HOMER SIMPSON", 22, TextAnchor.MiddleLeft, new Color(1f, 0.86f, 0.15f), new Vector2(-150f, 22f), new Vector2(360f, 28f), FontStyle.Normal);

            var hpBg = CreatePanel(statusBg.transform, "HPBg", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-150f, -14f), new Vector2(360f, 28f), new Color(0.16f, 0.16f, 0.18f, 0.96f));
            _healthBarFill = CreateFillBar(hpBg.transform, new Color(0.22f, 0.88f, 0.34f));
            _healthValueText = CreateText(hpBg.transform, "HPText", "HP 1000 / 1000", 18, TextAnchor.MiddleCenter, Color.white, Vector2.zero, new Vector2(350f, 26f), FontStyle.Normal);

            _weaponNameText = CreateText(statusBg.transform, "WeaponName", "BLACKTAIL", 24, TextAnchor.MiddleRight, Color.white, new Vector2(180f, 18f), new Vector2(290f, 32f), FontStyle.Normal);
            _ammoText = CreateText(statusBg.transform, "AmmoText", "21 / 30", 30, TextAnchor.MiddleRight, new Color(1f, 0.92f, 0.28f), new Vector2(180f, -16f), new Vector2(290f, 36f), FontStyle.Normal);

            var itemsDock = CreatePanel(transform, "ItemsDock", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(dockCenterX, 76f), new Vector2(dockWidth, 124f), new Color(0.04f, 0.04f, 0.06f, 0.82f));
            _itemsDockRect = itemsDock.GetComponent<RectTransform>();
            AddOutline(itemsDock, new Color(0.28f, 0.30f, 0.36f, 0.85f), 2f);

            const float cardW = 88f;
            const float cardH = 104f;
            const float spacing = 8f;
            float totalRowW = 7f * cardW + 6f * spacing;
            float startX = -totalRowW * 0.5f + cardW * 0.5f;

            _handgunCard = CreateItemSlotCard(itemsDock.transform, "Slot_Weapon1", new Vector2(startX + (cardW + spacing) * 0, 0f), new Vector2(cardW, cardH), handgunBulletsIcon, "1", "21/30", "9MM");
            _shotgunCard = CreateItemSlotCard(itemsDock.transform, "Slot_Weapon2", new Vector2(startX + (cardW + spacing) * 1, 0f), new Vector2(cardW, cardH), shotgunShellsIcon, "2", "12/17", "SHELL");
            _thirdWeaponCard = CreateItemSlotCard(itemsDock.transform, "Slot_Weapon3", new Vector2(startX + (cardW + spacing) * 2, 0f), new Vector2(cardW, cardH), shotgunShellsIcon, "3", "10/10", "RIFLE");
            if (_thirdWeaponCard.root != null) _thirdWeaponCard.root.SetActive(false);
            _donutCard = CreateItemSlotCard(itemsDock.transform, "Slot_Donut", new Vector2(startX + (cardW + spacing) * 2, 0f), new Vector2(cardW, cardH), donutIcon, "Z", "3", "LIGHT");
            _duffCanCard = CreateItemSlotCard(itemsDock.transform, "Slot_DuffCan", new Vector2(startX + (cardW + spacing) * 3, 0f), new Vector2(cardW, cardH), duffCanIcon, "X", "1", "HEAVY");
            _fragCard = CreateItemSlotCard(itemsDock.transform, "Slot_Frag", new Vector2(startX + (cardW + spacing) * 4, 0f), new Vector2(cardW, cardH), fragGrenadeIcon, "F", "2", "FRAG");
            _incendiaryCard = CreateItemSlotCard(itemsDock.transform, "Slot_Incendiary", new Vector2(startX + (cardW + spacing) * 5, 0f), new Vector2(cardW, cardH), incendiaryGrenadeIcon, "3", "2", "FIRE");
            _flashCard = CreateItemSlotCard(itemsDock.transform, "Slot_Flash", new Vector2(startX + (cardW + spacing) * 6, 0f), new Vector2(cardW, cardH), flashGrenadeIcon, "3", "2", "FLASH");
            _lastDockWeaponSlots = 2;

            _specialPanel = CreatePanel(transform, "SpecialPanel", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(dockCenterX, 254f), new Vector2(dockWidth, 28f), new Color(0.15f, 0.05f, 0.04f, 0.88f));
            _specialFill = CreateFillBar(_specialPanel.transform, new Color(1f, 0.35f, 0.1f));
            _specialLabel = CreateText(_specialPanel.transform, "SpecialLabel", "PLAGA ARM", 16, TextAnchor.MiddleCenter, Color.white, Vector2.zero, new Vector2(dockWidth - 16f, 26f), FontStyle.Normal);
            _specialPanel.SetActive(false);

            _pauseOverlay = CreatePanel(transform, "PauseOverlay", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 580f), new Color(0.05f, 0.05f, 0.07f, 0.94f));
            CreateText(_pauseOverlay.transform, "PauseTitle", "SIMPSONS MERCENARIES — PAUSED", 38, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.18f), new Vector2(0f, 232f), new Vector2(760f, 54f), FontStyle.Normal);
            CreateText(_pauseOverlay.transform, "PauseSub", "Switch between your unlocked characters below:", 20, TextAnchor.MiddleCenter, new Color(0.86f, 0.88f, 0.92f), new Vector2(0f, 178f), new Vector2(760f, 34f), FontStyle.Normal);

            CreateButton(_pauseOverlay.transform, "ResumeBtn", "RESUME (TAB / ESC)", new Vector2(-245f, -230f), new Vector2(230f, 54f), new Color(0.16f, 0.55f, 0.24f), () => MercenariesGameManager.Instance?.ResumeGame());
            CreateButton(_pauseOverlay.transform, "RestartBtn", "RESTART STAGE", new Vector2(0f, -230f), new Vector2(230f, 54f), new Color(0.65f, 0.2f, 0.16f), () => MercenariesGameManager.Instance?.RestartMatch());
            CreateButton(_pauseOverlay.transform, "PauseMenuBtn", "MAIN MENU", new Vector2(245f, -230f), new Vector2(230f, 54f), new Color(0.22f, 0.28f, 0.44f), () => MercenariesGameManager.Instance?.ReturnToMainMenu());
            _pauseOverlay.SetActive(false);

            _victoryOverlay = CreatePanel(transform, "VictoryOverlay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.05f, 0.78f));
            var victoryCard = CreatePanel(_victoryOverlay.transform, "VictoryCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(840f, 650f), new Color(0.06f, 0.05f, 0.03f, 0.96f));
            AddOutline(victoryCard, new Color(1f, 0.86f, 0.18f, 1f), 4f);

            var victorySign = CreateText(victoryCard.transform, "VictoryTitle", "VICTORY!", 76, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.16f), new Vector2(0f, 246f), new Vector2(760f, 92f), FontStyle.Normal);
            AddOutline(victorySign.gameObject, Color.black, 3f);

            var scoreBanner = CreatePanel(victoryCard.transform, "VictoryScoreBanner", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 152f), new Vector2(640f, 68f), new Color(0.16f, 0.12f, 0.02f, 0.95f));
            AddOutline(scoreBanner, new Color(1f, 0.82f, 0.16f, 0.9f), 2f);
            _victoryScoreText = CreateText(scoreBanner.transform, "VictoryScoreText", "SCORE  0", 42, TextAnchor.MiddleCenter, new Color(1f, 0.95f, 0.40f), Vector2.zero, new Vector2(620f, 60f), FontStyle.Normal);
            AddOutline(_victoryScoreText.gameObject, Color.black, 2f);

            _victoryStarsText = CreateText(victoryCard.transform, "VictoryStars", "★★★★★", 34, TextAnchor.MiddleCenter, new Color(1f, 0.82f, 0.12f), new Vector2(0f, 88f), new Vector2(700f, 46f), FontStyle.Normal);
            _victoryStatsText = CreateText(victoryCard.transform, "VictoryStats", "", 24, TextAnchor.MiddleCenter, Color.white, new Vector2(0f, -46f), new Vector2(700f, 210f), FontStyle.Normal);
            _victoryUnlockText = CreateText(victoryCard.transform, "VictoryUnlock", "", 22, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.22f), new Vector2(0f, -182f), new Vector2(760f, 38f), FontStyle.Normal);
            AddOutline(_victoryUnlockText.gameObject, Color.black, 2f);

            CreateButton(victoryCard.transform, "VictoryPlayAgainBtn", "PLAY AGAIN", new Vector2(-175f, -252f), new Vector2(300f, 60f), new Color(0.18f, 0.58f, 0.24f), () => MercenariesGameManager.Instance?.RestartMatch());
            CreateButton(victoryCard.transform, "VictoryMainMenuBtn", "MAIN MENU", new Vector2(175f, -252f), new Vector2(300f, 60f), new Color(0.22f, 0.28f, 0.44f), () => MercenariesGameManager.Instance?.ReturnToMainMenu());
            _victoryOverlay.SetActive(false);

            _gameOverOverlay = CreatePanel(transform, "GameOverOverlay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.05f, 0.01f, 0.01f, 0.84f));
            var gameOverCard = CreatePanel(_gameOverOverlay.transform, "GameOverCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 420f), new Color(0.07f, 0.02f, 0.02f, 0.96f));
            AddOutline(gameOverCard, new Color(0.92f, 0.14f, 0.12f, 1f), 4f);

            var gameOverTitle = CreateText(gameOverCard.transform, "GameOverTitle", "GAME OVER", 84, TextAnchor.MiddleCenter, new Color(0.96f, 0.16f, 0.14f), new Vector2(0f, 88f), new Vector2(720f, 108f), FontStyle.Normal);
            AddOutline(gameOverTitle.gameObject, Color.black, 3f);

            var gameOverSub = CreateText(gameOverCard.transform, "GameOverSubtitle", "YOU ARE DEAD", 34, TextAnchor.MiddleCenter, new Color(0.92f, 0.82f, 0.82f), new Vector2(0f, -6f), new Vector2(640f, 52f), FontStyle.Normal);
            AddOutline(gameOverSub.gameObject, Color.black, 2f);

            CreateButton(gameOverCard.transform, "GameOverRetryBtn", "TRY AGAIN", new Vector2(-168f, -124f), new Vector2(290f, 62f), new Color(0.72f, 0.16f, 0.14f), () => MercenariesGameManager.Instance?.RestartMatch());
            CreateButton(gameOverCard.transform, "GameOverMainMenuBtn", "MAIN MENU", new Vector2(168f, -124f), new Vector2(290f, 62f), new Color(0.22f, 0.28f, 0.44f), () => MercenariesGameManager.Instance?.ReturnToMainMenu());
            _gameOverOverlay.SetActive(false);
        }

        private ItemSlotCard CreateItemSlotCard(Transform parent, string name, Vector2 anchoredPos, Vector2 size, Sprite sprite, string keyHint, string initialCount, string subLabel)
        {
            GameObject cardObj = CreatePanel(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), anchoredPos, size, CardBgNormal);
            Image bg = cardObj.GetComponent<Image>();
            Outline border = AddOutline(cardObj, BorderNormal, 2f);

            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(cardObj.transform, false);
            var iconRt = iconGo.AddComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0.5f, 0.5f);
            iconRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconRt.anchoredPosition = new Vector2(0f, 10f);
            iconRt.sizeDelta = new Vector2(size.x - 16f, size.y - 44f);
            Image iconImg = iconGo.AddComponent<Image>();
            iconImg.sprite = sprite;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            iconImg.enabled = sprite != null;

            Text keyBadge = CreateText(
                cardObj.transform,
                "KeyBadge",
                keyHint,
                16,
                TextAnchor.UpperLeft,
                new Color(1f, 0.9f, 0.28f),
                new Vector2(-size.x * 0.5f + 20f, size.y * 0.5f - 14f),
                new Vector2(30f, 24f),
                FontStyle.Normal);
            AddOutline(keyBadge.gameObject, Color.black, 1.5f);

            Text subTxt = CreateText(
                cardObj.transform,
                "SubLabel",
                subLabel,
                11,
                TextAnchor.UpperRight,
                new Color(0.76f, 0.78f, 0.84f, 0.88f),
                new Vector2(size.x * 0.5f - 28f, size.y * 0.5f - 13f),
                new Vector2(50f, 18f),
                FontStyle.Normal);
            subTxt.raycastTarget = false;

            Text countTxt = CreateText(
                cardObj.transform,
                "Count",
                initialCount,
                25,
                TextAnchor.LowerCenter,
                Color.white,
                new Vector2(0f, -size.y * 0.5f + 18f),
                new Vector2(size.x - 6f, 32f),
                FontStyle.Normal);
            AddOutline(countTxt.gameObject, Color.black, 2f);

            return new ItemSlotCard
            {
                root = cardObj,
                rect = cardObj.GetComponent<RectTransform>(),
                background = bg,
                border = border,
                icon = iconImg,
                keyBadge = keyBadge,
                subLabel = subTxt,
                countText = countTxt
            };
        }

        private void BuildPauseRosterButtons()
        {
            var gm = MercenariesGameManager.Instance;
            if (gm == null || gm.rosterProfiles == null || _pauseOverlay == null) return;

            _pauseRosterButtons.Clear();
            for (int i = 0; i < gm.rosterProfiles.Count; i++)
            {
                var profile = gm.rosterProfiles[i];
                if (profile == null) continue;
                float y = 115f - i * 62f;
                string label = $"{profile.displayName.ToUpper()}  =  {profile.re4Counterpart.ToUpper()}";
                CharacterProfile captured = profile;
                Button btn = CreateButton(_pauseOverlay.transform, $"CharBtn_{profile.characterId}", label, new Vector2(0f, y), new Vector2(640f, 48f), new Color(0.16f, 0.18f, 0.24f), () =>
                {
                    if (!MercenariesGameSession.IsCharacterUnlocked(captured.characterId))
                    {
                        SimpsonsMercenaries.Audio.ProceduralAudioManager.Instance?.PlayMenuLocked();
                        return;
                    }
                    MercenariesGameManager.Instance?.SwitchActiveCharacterProfile(captured);
                    MercenariesGameManager.Instance?.ResumeGame();
                });

                _pauseRosterButtons.Add(new PauseRosterButtonRef
                {
                    profile = captured,
                    button = btn,
                    background = btn.GetComponent<Image>(),
                    label = btn.GetComponentInChildren<Text>()
                });
            }

            RefreshPauseRosterButtons();
        }

        private void RefreshPauseRosterButtons()
        {
            for (int i = 0; i < _pauseRosterButtons.Count; i++)
            {
                PauseRosterButtonRef entry = _pauseRosterButtons[i];
                if (entry.profile == null || entry.button == null) continue;

                bool unlocked = MercenariesGameSession.IsCharacterUnlocked(entry.profile.characterId);
                entry.button.interactable = unlocked;

                if (entry.background != null)
                {
                    entry.background.color = unlocked
                        ? new Color(0.16f, 0.18f, 0.24f)
                        : new Color(0.08f, 0.08f, 0.10f, 0.90f);
                }

                if (entry.label != null)
                {
                    entry.label.text = unlocked
                        ? $"{entry.profile.displayName.ToUpper()}  =  {entry.profile.re4Counterpart.ToUpper()}"
                        : $"{entry.profile.displayName.ToUpper()}  —  LOCKED ({MercenariesGameSession.GetUnlockRequirementLabel(entry.profile.characterId)})";
                    entry.label.color = unlocked
                        ? Color.white
                        : new Color(0.52f, 0.54f, 0.60f, 0.90f);
                }
            }
        }

        private static Outline AddOutline(GameObject go, Color color, float distance)
        {
            Outline outline = go.GetComponent<Outline>();
            if (outline == null) outline = go.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(distance, -distance);
            return outline;
        }

        private GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return go;
        }

        private Image CreateFillBar(Transform parent, Color color)
        {
            var go = new GameObject("Fill");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = color;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = 0;
            img.fillAmount = 1f;
            img.raycastTarget = false;
            return img;
        }

        private Text CreateText(Transform parent, string name, string content, int fontSize, TextAnchor anchor, Color color, Vector2 pos, Vector2 size, FontStyle style)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var txt = go.AddComponent<Text>();
            txt.font = _font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.alignment = anchor;
            txt.color = color;
            txt.fontStyle = style;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return txt;
        }

        private Button CreateButton(Transform parent, string name, string label, Vector2 pos, Vector2 size, Color bgColor, UnityEngine.Events.UnityAction onClick)
        {
            var go = CreatePanel(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size, bgColor);
            go.GetComponent<Image>().raycastTarget = true;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            CreateText(go.transform, "Label", label, 22, TextAnchor.MiddleCenter, Color.white, Vector2.zero, size, FontStyle.Normal);
            return btn;
        }
    }
}
