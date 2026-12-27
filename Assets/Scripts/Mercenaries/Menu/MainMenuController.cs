using System.Collections.Generic;
using SimpsonsMercenaries.Audio;
using SimpsonsMercenaries.Core;
using SimpsonsMercenaries.Data;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SimpsonsMercenaries.Menu
{
    /*Opciones y botones del menú */
    public class MainMenuController : MonoBehaviour
    {
        private enum MenuPanelState
        {
            Main,
            CharacterSelect,
            StageSelect,
            Settings
        }

        private struct CharacterRowRefs
        {
            public CharacterId id;
            public Button button;
            public Image bg;
            public Outline border;
            public Image accentBar;
            public Image portraitImage;
            public Text nameText;
            public Text subtitleText;
            public Text statusText;
        }

        [Header("Fuentes")]
        public MercenariesHudTheme theme;
        public Font simpsonsTitleFont;
        public Font uiFont;

        [Header("Musica del Menú")]
        public AudioClip menuMusicClip;

        [Header("Fondo 3D")]
        public MenuDioramaController diorama;

        private Font _titleFont;
        private Font _bodyFont;

        private MenuPanelState _currentState = MenuPanelState.Main;
        private CharacterId _chosenCharacter = CharacterId.Homer;

        private GameObject _mainPanel;
        private GameObject _characterPanel;
        private GameObject _stagePanel;
        private GameObject _settingsPanel;

        private readonly List<CharacterRowRefs> _characterRows = new List<CharacterRowRefs>();
        private Text _characterLockHintText;
        private Text _stageSelectedCharBadge;
        private Image _stageSelectedCharPortrait;

        private Slider _volumeSlider;
        private Text _volumeValueText;
        private Text _resolutionValueText;
        private Text _fullscreenBtnLabel;
        private Text _settingsFeedbackText;
        private List<Vector2Int> _resolutions = new List<Vector2Int>();
        private int _selectedResolutionIndex;
        private bool _pendingFullscreen;

        private static readonly Color PanelBg = new Color(0.04f, 0.05f, 0.08f, 0.84f);
        private static readonly Color CardBgNormal = new Color(0.08f, 0.09f, 0.14f, 0.92f);
        private static readonly Color CardBgLocked = new Color(0.05f, 0.05f, 0.07f, 0.82f);
        private static readonly Color SimpsonsYellow = new Color(1f, 0.85f, 0.09f, 1f);
        private static readonly Color GoldBorder = new Color(1f, 0.84f, 0.16f, 0.95f);
        private static readonly Color SubtleBorder = new Color(0.35f, 0.38f, 0.48f, 0.85f);

        private void Awake()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            ResolveFonts();
            EnsureEventSystem();
            EnsureAudioManager();
            BuildMenuCanvas();
        }

        private void Start()
        {
            AudioListener.volume = MercenariesGameSession.MasterVolume;
            ProceduralAudioManager.Instance?.PlayMenuMusic(menuMusicClip);

            RefreshCharacterSelectRows();
            InitializeSettingsState();
            ShowPanel(MenuPanelState.Main);
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (_currentState == MenuPanelState.StageSelect)
                {
                    ProceduralAudioManager.Instance?.PlayMenuSelect();
                    ShowPanel(MenuPanelState.CharacterSelect);
                }
                else if (_currentState == MenuPanelState.CharacterSelect || _currentState == MenuPanelState.Settings)
                {
                    ProceduralAudioManager.Instance?.PlayMenuSelect();
                    ShowPanel(MenuPanelState.Main);
                }
            }
        }

        private void ResolveFonts()
        {
            if (theme == null)
            {
                theme = Resources.Load<MercenariesHudTheme>("MercenariesHudTheme");
            }

            if (theme != null)
            {
                if (simpsonsTitleFont == null) simpsonsTitleFont = theme.simpsonsTitleFont;
                if (uiFont == null) uiFont = theme.hudFont;
                if (menuMusicClip == null) menuMusicClip = theme.menuMusicClip;
            }

#if UNITY_EDITOR
            const string folder = "Assets/FinkHeavy Regular";
            if (simpsonsTitleFont == null)
                simpsonsTitleFont = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>($"{folder}/Simpsonfont DEMO.otf");
            if (uiFont == null)
                uiFont = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>($"{folder}/FinkHeavy Regular.ttf");
            if (menuMusicClip == null)
                menuMusicClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/The Simpsons Main Title Theme.mp3");
#endif

            Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (fallback == null) fallback = Resources.GetBuiltinResource<Font>("Arial.ttf");

            _bodyFont = uiFont != null ? uiFont : fallback;
            _titleFont = simpsonsTitleFont != null ? simpsonsTitleFont : _bodyFont;
        }

        private static void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        private static void EnsureAudioManager()
        {
            if (ProceduralAudioManager.Instance != null || FindFirstObjectByType<ProceduralAudioManager>() != null) return;
            var audioObj = new GameObject("ProceduralAudioManager");
            audioObj.AddComponent<ProceduralAudioManager>();
        }

        private void ShowPanel(MenuPanelState state)
        {
            _currentState = state;
            if (_mainPanel != null) _mainPanel.SetActive(state == MenuPanelState.Main);
            if (_characterPanel != null) _characterPanel.SetActive(state == MenuPanelState.CharacterSelect);
            if (_stagePanel != null) _stagePanel.SetActive(state == MenuPanelState.StageSelect);
            if (_settingsPanel != null) _settingsPanel.SetActive(state == MenuPanelState.Settings);

            if (state == MenuPanelState.CharacterSelect)
            {
                RefreshCharacterSelectRows();
            }
            else if (state == MenuPanelState.StageSelect && _stageSelectedCharBadge != null)
            {
                string charName = MercenariesGameSession.GetCharacterShortName(_chosenCharacter).ToUpper();
                _stageSelectedCharBadge.text = $"SELECTED CHARACTER:  {charName}";
                _stageSelectedCharBadge.color = MercenariesGameSession.GetCharacterAccentColor(_chosenCharacter);

                if (_stageSelectedCharPortrait != null)
                {
                    Sprite portrait = ResolveCharacterPortrait(_chosenCharacter);
                    _stageSelectedCharPortrait.sprite = portrait;
                    _stageSelectedCharPortrait.enabled = portrait != null;
                }
            }
            else if (state == MenuPanelState.Settings)
            {
                InitializeSettingsState();
            }
        }

        private void BuildMenuCanvas()
        {
            var canvas = GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            var scaler = GetComponent<CanvasScaler>();
            if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            if (GetComponent<GraphicRaycaster>() == null) gameObject.AddComponent<GraphicRaycaster>();

            var leftVignette = CreatePanel(
                transform,
                "LeftVignette",
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(390f, 0f),
                new Vector2(780f, 0f),
                new Color(0.02f, 0.03f, 0.05f, 0.56f));
            leftVignette.GetComponent<Image>().raycastTarget = false;


            var titleWrap = new GameObject("GameTitleWrap");
            titleWrap.transform.SetParent(transform, false);
            var titleRt = titleWrap.AddComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(0f, 1f);
            titleRt.pivot = new Vector2(0f, 1f);
            titleRt.anchoredPosition = new Vector2(64f, -44f);
            titleRt.sizeDelta = new Vector2(900f, 190f);

            Text titleText = CreateText(
                titleWrap.transform,
                "SimpsonsMercenariesTitle",
                "Simpsons\nMercenaries",
                76,
                TextAnchor.UpperLeft,
                SimpsonsYellow,
                Vector2.zero,
                new Vector2(900f, 185f),
                _titleFont);
            titleText.lineSpacing = 0.92f;
            var titleRect = titleText.rectTransform;
            titleRect.anchorMin = Vector2.zero;
            titleRect.anchorMax = Vector2.one;
            titleRect.offsetMin = Vector2.zero;
            titleRect.offsetMax = Vector2.zero;
            AddOutline(titleText.gameObject, Color.black, 4f);
            var titleShadow = titleText.gameObject.AddComponent<Shadow>();
            titleShadow.effectColor = new Color(0f, 0f, 0f, 0.92f);
            titleShadow.effectDistance = new Vector2(6f, -6f);

            _mainPanel = CreateLeftDockedPanel(transform, "MainMenuPanel", new Vector2(64f, -290f), new Vector2(500f, 380f));
            CreateMenuHeader(_mainPanel.transform, "MAIN MENU", "SPRINGFIELD SURVIVAL MODE");

            CreatePrimaryMenuButton(_mainPanel.transform, "PlayButton", "PLAY", new Vector2(0f, 36f), new Vector2(420f, 76f),
                new Color(0.16f, 0.50f, 0.22f, 0.96f), GoldBorder, () =>
                {
                    ProceduralAudioManager.Instance?.PlayMenuSelect();
                    ShowPanel(MenuPanelState.CharacterSelect);
                });

            CreatePrimaryMenuButton(_mainPanel.transform, "SettingsButton", "SETTINGS", new Vector2(0f, -56f), new Vector2(420f, 72f),
                new Color(0.16f, 0.24f, 0.38f, 0.95f), SubtleBorder, () =>
                {
                    ProceduralAudioManager.Instance?.PlayMenuSelect();
                    ShowPanel(MenuPanelState.Settings);
                });

            CreatePrimaryMenuButton(_mainPanel.transform, "QuitButton", "QUIT", new Vector2(0f, -144f), new Vector2(420f, 68f),
                new Color(0.56f, 0.14f, 0.14f, 0.95f), SubtleBorder, OnQuitClicked);

            _characterPanel = CreateLeftDockedPanel(transform, "CharacterSelectPanel", new Vector2(64f, -252f), new Vector2(650f, 756f));
            CreateMenuHeader(_characterPanel.transform, "SELECT CHARACTER", "EARN 5★ (60,000+ PTS) TO UNLOCK THE NEXT CHARACTER");

            _characterRows.Clear();
            CharacterId[] roster = MercenariesGameSession.CharacterOrder;
            const float rowStartY = 212f;
            const float rowStepY = 104f;

            for (int i = 0; i < roster.Length; i++)
            {
                CharacterId charId = roster[i];
                float y = rowStartY - i * rowStepY;
                CharacterRowRefs row = CreateCharacterRow(_characterPanel.transform, charId, y);
                _characterRows.Add(row);
            }

            _characterLockHintText = CreateText(
                _characterPanel.transform,
                "CharacterLockHint",
                "SELECT AN UNLOCKED CHARACTER TO CHOOSE YOUR STAGE",
                17,
                TextAnchor.MiddleCenter,
                new Color(0.88f, 0.90f, 0.96f),
                new Vector2(0f, -280f),
                new Vector2(600f, 34f),
                _bodyFont);

            CreatePrimaryMenuButton(_characterPanel.transform, "CharBackButton", "BACK", new Vector2(0f, -334f), new Vector2(280f, 54f),
                new Color(0.22f, 0.24f, 0.32f, 0.96f), SubtleBorder, () =>
                {
                    ProceduralAudioManager.Instance?.PlayMenuSelect();
                    ShowPanel(MenuPanelState.Main);
                });

            _stagePanel = CreateLeftDockedPanel(transform, "StageSelectPanel", new Vector2(64f, -252f), new Vector2(650f, 756f));
            CreateMenuHeader(_stagePanel.transform, "SELECT STAGE", "CHOOSE YOUR SPRINGFIELD DEPLOYMENT ZONE");

            var stageBadgePortraitGo = new GameObject("SelectedCharPortrait");
            stageBadgePortraitGo.transform.SetParent(_stagePanel.transform, false);
            var sbpRt = stageBadgePortraitGo.AddComponent<RectTransform>();
            sbpRt.anchorMin = new Vector2(0.5f, 0.5f);
            sbpRt.anchorMax = new Vector2(0.5f, 0.5f);
            sbpRt.anchoredPosition = new Vector2(-245f, 266f);
            sbpRt.sizeDelta = new Vector2(46f, 46f);
            _stageSelectedCharPortrait = stageBadgePortraitGo.AddComponent<Image>();
            _stageSelectedCharPortrait.preserveAspect = true;
            _stageSelectedCharPortrait.raycastTarget = false;
            Sprite initialPortrait = ResolveCharacterPortrait(_chosenCharacter);
            _stageSelectedCharPortrait.sprite = initialPortrait;
            _stageSelectedCharPortrait.enabled = initialPortrait != null;

            _stageSelectedCharBadge = CreateText(
                _stagePanel.transform,
                "SelectedCharBadge",
                "SELECTED CHARACTER:  HOMER",
                22,
                TextAnchor.MiddleCenter,
                SimpsonsYellow,
                new Vector2(18f, 266f),
                new Vector2(520f, 34f),
                _bodyFont);
            AddOutline(_stageSelectedCharBadge.gameObject, Color.black, 1.5f);

            SpringfieldZoneId[] stages = MercenariesGameSession.StageOrder;
            const float stageStartY = 190f;
            const float stageStepY = 100f;

            for (int i = 0; i < stages.Length; i++)
            {
                SpringfieldZoneId zoneId = stages[i];
                float y = stageStartY - i * stageStepY;
                CreateStageRow(_stagePanel.transform, zoneId, i + 1, y);
            }

            CreatePrimaryMenuButton(_stagePanel.transform, "StageBackButton", "BACK TO CHARACTERS", new Vector2(0f, -334f), new Vector2(360f, 54f),
                new Color(0.22f, 0.24f, 0.32f, 0.96f), SubtleBorder, () =>
                {
                    ProceduralAudioManager.Instance?.PlayMenuSelect();
                    ShowPanel(MenuPanelState.CharacterSelect);
                });

            _settingsPanel = CreateLeftDockedPanel(transform, "SettingsPanel", new Vector2(64f, -268f), new Vector2(650f, 590f));
            CreateMenuHeader(_settingsPanel.transform, "SETTINGS", "AUDIO & DISPLAY CONFIGURATION");

            // Volume Section
            CreateText(_settingsPanel.transform, "VolumeTitle", "MASTER VOLUME", 24, TextAnchor.MiddleLeft, SimpsonsYellow,
                new Vector2(-120f, 152f), new Vector2(340f, 36f), _bodyFont);

            _volumeValueText = CreateText(_settingsPanel.transform, "VolumePercent", "85%", 26, TextAnchor.MiddleRight, Color.white,
                new Vector2(180f, 152f), new Vector2(180f, 36f), _bodyFont);

            _volumeSlider = CreateVolumeSlider(_settingsPanel.transform, new Vector2(0f, 102f), new Vector2(520f, 36f));
            _volumeSlider.onValueChanged.AddListener(OnVolumeChanged);

            CreatePrimaryMenuButton(_settingsPanel.transform, "VolDownBtn", "-10%", new Vector2(-160f, 44f), new Vector2(140f, 42f),
                new Color(0.16f, 0.18f, 0.26f, 0.95f), SubtleBorder, () => AdjustVolumeStep(-0.10f));
            CreatePrimaryMenuButton(_settingsPanel.transform, "VolMuteBtn", "MUTE / UNMUTE", new Vector2(0f, 44f), new Vector2(160f, 42f),
                new Color(0.20f, 0.22f, 0.30f, 0.95f), SubtleBorder, ToggleMute);
            CreatePrimaryMenuButton(_settingsPanel.transform, "VolUpBtn", "+10%", new Vector2(160f, 44f), new Vector2(140f, 42f),
                new Color(0.16f, 0.18f, 0.26f, 0.95f), SubtleBorder, () => AdjustVolumeStep(0.10f));

            // Resolution Section
            CreateText(_settingsPanel.transform, "ResTitle", "SCREEN RESOLUTION", 24, TextAnchor.MiddleLeft, SimpsonsYellow,
                new Vector2(-100f, -28f), new Vector2(380f, 36f), _bodyFont);

            CreatePrimaryMenuButton(_settingsPanel.transform, "ResPrevBtn", "<", new Vector2(-225f, -84f), new Vector2(68f, 54f),
                new Color(0.16f, 0.22f, 0.34f, 0.96f), GoldBorder, () => CycleResolution(-1));

            var resBox = CreatePanel(_settingsPanel.transform, "ResDisplayBox", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -84f), new Vector2(360f, 54f), CardBgNormal);
            AddOutline(resBox, SubtleBorder, 2f);
            _resolutionValueText = CreateText(resBox.transform, "ResValueText", "1920 x 1080", 26, TextAnchor.MiddleCenter, Color.white,
                Vector2.zero, new Vector2(340f, 46f), _bodyFont);

            CreatePrimaryMenuButton(_settingsPanel.transform, "ResNextBtn", ">", new Vector2(225f, -84f), new Vector2(68f, 54f),
                new Color(0.16f, 0.22f, 0.34f, 0.96f), GoldBorder, () => CycleResolution(1));

            Button fullBtn = CreatePrimaryMenuButton(_settingsPanel.transform, "FullscreenToggleBtn", "MODE: FULLSCREEN", new Vector2(-130f, -154f), new Vector2(250f, 52f),
                new Color(0.18f, 0.22f, 0.32f, 0.96f), SubtleBorder, ToggleFullscreenMode);
            _fullscreenBtnLabel = fullBtn.GetComponentInChildren<Text>();

            CreatePrimaryMenuButton(_settingsPanel.transform, "ApplyResBtn", "APPLY RESOLUTION", new Vector2(130f, -154f), new Vector2(250f, 52f),
                new Color(0.16f, 0.52f, 0.24f, 0.96f), GoldBorder, ApplySelectedResolution);

            _settingsFeedbackText = CreateText(_settingsPanel.transform, "SettingsFeedback", "", 18, TextAnchor.MiddleCenter,
                new Color(0.55f, 0.96f, 0.62f), new Vector2(0f, -204f), new Vector2(580f, 28f), _bodyFont);

            CreatePrimaryMenuButton(_settingsPanel.transform, "SettingsBackButton", "BACK", new Vector2(0f, -252f), new Vector2(280f, 54f),
                new Color(0.22f, 0.24f, 0.32f, 0.96f), SubtleBorder, () =>
                {
                    ProceduralAudioManager.Instance?.PlayMenuSelect();
                    ShowPanel(MenuPanelState.Main);
                });
        }

        private CharacterRowRefs CreateCharacterRow(Transform parent, CharacterId id, float yPos)
        {
            var cardObj = CreatePanel(parent, $"CharCard_{id}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, yPos), new Vector2(590f, 92f), CardBgNormal);
            Image bg = cardObj.GetComponent<Image>();
            bg.raycastTarget = true;
            Outline border = AddOutline(cardObj, SubtleBorder, 2f);

            var accentObj = CreatePanel(cardObj.transform, "Accent", new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(6f, 0f), new Vector2(12f, 0f), MercenariesGameSession.GetCharacterAccentColor(id));
            Image accentImg = accentObj.GetComponent<Image>();

            var portraitGo = new GameObject("Portrait");
            portraitGo.transform.SetParent(cardObj.transform, false);
            var portraitRt = portraitGo.AddComponent<RectTransform>();
            portraitRt.anchorMin = new Vector2(0f, 0.5f);
            portraitRt.anchorMax = new Vector2(0f, 0.5f);
            portraitRt.anchoredPosition = new Vector2(54f, 0f);
            portraitRt.sizeDelta = new Vector2(72f, 72f);
            Image portraitImg = portraitGo.AddComponent<Image>();
            portraitImg.preserveAspect = true;
            portraitImg.raycastTarget = false;
            Sprite portraitSprite = ResolveCharacterPortrait(id);
            portraitImg.sprite = portraitSprite;
            portraitImg.enabled = portraitSprite != null;

            Text nameTxt = CreateText(cardObj.transform, "Name", MercenariesGameSession.GetCharacterShortName(id).ToUpper(),
                30, TextAnchor.MiddleLeft, Color.white, new Vector2(-38f, 18f), new Vector2(290f, 38f), _bodyFont);
            AddOutline(nameTxt.gameObject, Color.black, 1.5f);

            Text subTxt = CreateText(cardObj.transform, "Sub", MercenariesGameSession.GetCharacterSubtitle(id),
                14, TextAnchor.MiddleLeft, new Color(0.80f, 0.84f, 0.90f), new Vector2(2f, -20f), new Vector2(370f, 28f), _bodyFont);

            Text statusTxt = CreateText(cardObj.transform, "Status", "UNLOCKED",
                17, TextAnchor.MiddleRight, SimpsonsYellow, new Vector2(178f, 10f), new Vector2(204f, 48f), _bodyFont);

            Button btn = cardObj.AddComponent<Button>();
            ConfigureButtonTransitions(btn, CardBgNormal);
            CharacterId captured = id;
            btn.onClick.AddListener(() => OnCharacterRowClicked(captured));

            return new CharacterRowRefs
            {
                id = id,
                button = btn,
                bg = bg,
                border = border,
                accentBar = accentImg,
                portraitImage = portraitImg,
                nameText = nameTxt,
                subtitleText = subTxt,
                statusText = statusTxt
            };
        }

        private Sprite ResolveCharacterPortrait(CharacterId id)
        {
            if (theme != null)
            {
                Sprite s = theme.GetCharacterPortrait(id);
                if (s != null) return s;
            }

#if UNITY_EDITOR
            string spriteName = MercenariesGameSession.GetCharacterShortName(id);
            UnityEngine.Object[] all = UnityEditor.AssetDatabase.LoadAllAssetsAtPath("Assets/FinkHeavy Regular/Characters Sprites.png");
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] is Sprite sp && string.Equals(sp.name, spriteName, System.StringComparison.OrdinalIgnoreCase))
                {
                    return sp;
                }
            }
#endif
            return null;
        }

        private void RefreshCharacterSelectRows()
        {
            for (int i = 0; i < _characterRows.Count; i++)
            {
                CharacterRowRefs row = _characterRows[i];
                bool unlocked = MercenariesGameSession.IsCharacterUnlocked(row.id);
                int bestStars = MercenariesGameSession.GetBestStars(row.id);
                int bestScore = MercenariesGameSession.GetBestScore(row.id);
                Color accent = MercenariesGameSession.GetCharacterAccentColor(row.id);

                row.bg.color = unlocked ? CardBgNormal : CardBgLocked;
                row.border.effectColor = unlocked ? accent : new Color(0.24f, 0.24f, 0.28f, 0.7f);
                row.accentBar.color = unlocked ? accent : new Color(0.30f, 0.30f, 0.34f, 0.8f);
                if (row.portraitImage != null)
                {
                    if (row.portraitImage.sprite == null)
                    {
                        Sprite s = ResolveCharacterPortrait(row.id);
                        row.portraitImage.sprite = s;
                        row.portraitImage.enabled = s != null;
                    }
                    row.portraitImage.color = unlocked ? Color.white : new Color(0.32f, 0.32f, 0.36f, 0.75f);
                }
                row.nameText.color = unlocked ? Color.white : new Color(0.46f, 0.48f, 0.52f);
                row.subtitleText.color = unlocked ? new Color(0.82f, 0.85f, 0.92f) : new Color(0.42f, 0.44f, 0.48f);

                if (unlocked)
                {
                    string stars = new string('★', bestStars) + new string('☆', 5 - bestStars);
                    row.statusText.text = bestScore > 0 ? $"{stars}\nBEST {bestScore:N0}" : $"{stars}\nREADY";
                    row.statusText.color = bestStars >= 5 ? SimpsonsYellow : new Color(0.76f, 0.96f, 0.72f);
                    ConfigureButtonTransitions(row.button, CardBgNormal);
                }
                else
                {
                    row.statusText.text = $"LOCKED\n{MercenariesGameSession.GetUnlockRequirementLabel(row.id)}";
                    row.statusText.color = new Color(0.95f, 0.34f, 0.28f);
                    ConfigureButtonTransitions(row.button, CardBgLocked);
                }
            }
        }

        private void OnCharacterRowClicked(CharacterId id)
        {
            if (!MercenariesGameSession.IsCharacterUnlocked(id))
            {
                ProceduralAudioManager.Instance?.PlayMenuLocked();
                if (_characterLockHintText != null)
                {
                    _characterLockHintText.text = $"{MercenariesGameSession.GetCharacterShortName(id).ToUpper()} IS LOCKED — {MercenariesGameSession.GetUnlockRequirementLabel(id)}!";
                    _characterLockHintText.color = new Color(1f, 0.38f, 0.30f);
                }
                return;
            }

            _chosenCharacter = id;
            ProceduralAudioManager.Instance?.PlayMenuSelect();
            ShowPanel(MenuPanelState.StageSelect);
        }

        private void CreateStageRow(Transform parent, SpringfieldZoneId zoneId, int orderIndex, float yPos)
        {
            var cardObj = CreatePanel(parent, $"StageCard_{zoneId}", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, yPos), new Vector2(590f, 86f), CardBgNormal);
            Image bg = cardObj.GetComponent<Image>();
            bg.raycastTarget = true;
            AddOutline(cardObj, GoldBorder, 2f);

            var numBadge = CreatePanel(cardObj.transform, "ZoneBadge", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(40f, 0f), new Vector2(54f, 54f), new Color(0.18f, 0.14f, 0.03f, 0.96f));
            AddOutline(numBadge, SimpsonsYellow, 2f);
            CreateText(numBadge.transform, "Num", orderIndex.ToString(), 28, TextAnchor.MiddleCenter, SimpsonsYellow,
                Vector2.zero, new Vector2(50f, 48f), _bodyFont);

            Text title = CreateText(cardObj.transform, "StageName", MercenariesGameSession.GetZoneDisplayName(zoneId).ToUpper(),
                28, TextAnchor.MiddleLeft, Color.white, new Vector2(18f, 16f), new Vector2(440f, 36f), _bodyFont);
            AddOutline(title.gameObject, Color.black, 1.5f);

            CreateText(cardObj.transform, "StageSub", MercenariesGameSession.GetZoneSubtitle(zoneId),
                16, TextAnchor.MiddleLeft, new Color(0.80f, 0.85f, 0.94f), new Vector2(18f, -18f), new Vector2(440f, 26f), _bodyFont);

            CreateText(cardObj.transform, "DeployArrow", "DEPLOY ▶", 19, TextAnchor.MiddleRight, SimpsonsYellow,
                new Vector2(215f, 0f), new Vector2(130f, 36f), _bodyFont);

            Button btn = cardObj.AddComponent<Button>();
            ConfigureButtonTransitions(btn, CardBgNormal);
            SpringfieldZoneId capturedZone = zoneId;
            btn.onClick.AddListener(() => OnStageSelected(capturedZone));
        }

        private void OnStageSelected(SpringfieldZoneId zoneId)
        {
            ProceduralAudioManager.Instance?.PlayMenuSelect();
            MercenariesGameSession.SetSelectionForLaunch(_chosenCharacter, zoneId);

            if (Application.CanStreamedLevelBeLoaded(MercenariesGameSession.GameplaySceneName))
            {
                SceneManager.LoadScene(MercenariesGameSession.GameplaySceneName);
            }
            else
            {
                Debug.LogError($"[MainMenuController] Scene '{MercenariesGameSession.GameplaySceneName}' is not in Build Settings! Run 'Simpsons Mercenaries -> Setup Menu Scene'.");
            }
        }

        private void InitializeSettingsState()
        {
            float vol = MercenariesGameSession.MasterVolume;
            if (_volumeSlider != null)
            {
                _volumeSlider.SetValueWithoutNotify(vol);
            }
            UpdateVolumeLabel(vol);

            _resolutions = MercenariesGameSession.GetSupportedResolutions();
            _pendingFullscreen = MercenariesGameSession.IsFullscreen;

            _selectedResolutionIndex = _resolutions.Count - 1;
            int bestDiff = int.MaxValue;
            for (int i = 0; i < _resolutions.Count; i++)
            {
                int diff = Mathf.Abs(_resolutions[i].x - Screen.width) + Mathf.Abs(_resolutions[i].y - Screen.height);
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    _selectedResolutionIndex = i;
                }
            }

            RefreshResolutionLabels();
            if (_settingsFeedbackText != null) _settingsFeedbackText.text = string.Empty;
        }

        private void OnVolumeChanged(float newVal)
        {
            MercenariesGameSession.MasterVolume = newVal;
            UpdateVolumeLabel(newVal);
        }

        private void AdjustVolumeStep(float delta)
        {
            float next = Mathf.Clamp01(MercenariesGameSession.MasterVolume + delta);
            MercenariesGameSession.MasterVolume = next;
            if (_volumeSlider != null) _volumeSlider.SetValueWithoutNotify(next);
            UpdateVolumeLabel(next);
            ProceduralAudioManager.Instance?.PlayMenuSelect();
        }

        private void ToggleMute()
        {
            float next = MercenariesGameSession.MasterVolume > 0.01f ? 0f : 0.85f;
            MercenariesGameSession.MasterVolume = next;
            if (_volumeSlider != null) _volumeSlider.SetValueWithoutNotify(next);
            UpdateVolumeLabel(next);
            if (next > 0.01f) ProceduralAudioManager.Instance?.PlayMenuSelect();
        }

        private void UpdateVolumeLabel(float val)
        {
            if (_volumeValueText != null)
            {
                _volumeValueText.text = $"{Mathf.RoundToInt(val * 100f)}%";
            }
        }

        private void CycleResolution(int dir)
        {
            if (_resolutions == null || _resolutions.Count == 0) return;
            _selectedResolutionIndex = (_selectedResolutionIndex + dir + _resolutions.Count) % _resolutions.Count;
            RefreshResolutionLabels();
            ProceduralAudioManager.Instance?.PlayMenuSelect();
        }

        private void ToggleFullscreenMode()
        {
            _pendingFullscreen = !_pendingFullscreen;
            RefreshResolutionLabels();
            ProceduralAudioManager.Instance?.PlayMenuSelect();
        }

        private void ApplySelectedResolution()
        {
            if (_resolutions == null || _resolutions.Count == 0) return;
            Vector2Int res = _resolutions[Mathf.Clamp(_selectedResolutionIndex, 0, _resolutions.Count - 1)];
            MercenariesGameSession.ApplyResolution(res.x, res.y, _pendingFullscreen);
            ProceduralAudioManager.Instance?.PlayMenuSelect();

            if (_settingsFeedbackText != null)
            {
                string mode = _pendingFullscreen ? "FULLSCREEN" : "WINDOWED";
                _settingsFeedbackText.text = $"APPLIED {res.x} x {res.y} ({mode})";
            }
        }

        private void RefreshResolutionLabels()
        {
            if (_resolutionValueText != null && _resolutions != null && _resolutions.Count > 0)
            {
                Vector2Int res = _resolutions[Mathf.Clamp(_selectedResolutionIndex, 0, _resolutions.Count - 1)];
                _resolutionValueText.text = $"{res.x} x {res.y}";
            }
            if (_fullscreenBtnLabel != null)
            {
                _fullscreenBtnLabel.text = _pendingFullscreen ? "MODE: FULLSCREEN" : "MODE: WINDOWED";
            }
        }

        private static void OnQuitClicked()
        {
            ProceduralAudioManager.Instance?.PlayMenuSelect();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private GameObject CreateLeftDockedPanel(Transform parent, string name, Vector2 topLeftPos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeftPos;
            rt.sizeDelta = size;

            var img = go.AddComponent<Image>();
            img.color = PanelBg;
            img.raycastTarget = true;
            AddOutline(go, GoldBorder, 3f);
            return go;
        }

        private void CreateMenuHeader(Transform panel, string title, string subtitle)
        {
            RectTransform rt = panel.GetComponent<RectTransform>();
            float halfH = rt.sizeDelta.y * 0.5f;
            float w = rt.sizeDelta.x - 40f;

            Text hdr = CreateText(panel, "Header", title, 34, TextAnchor.MiddleCenter, SimpsonsYellow,
                new Vector2(0f, halfH - 38f), new Vector2(w, 42f), _bodyFont);
            AddOutline(hdr.gameObject, Color.black, 2f);

            CreateText(panel, "SubHeader", subtitle, 15, TextAnchor.MiddleCenter, new Color(0.82f, 0.85f, 0.92f),
                new Vector2(0f, halfH - 72f), new Vector2(w, 26f), _bodyFont);
        }

        private Button CreatePrimaryMenuButton(Transform parent, string name, string label, Vector2 pos, Vector2 size,
            Color bgColor, Color borderColor, UnityEngine.Events.UnityAction onClick)
        {
            var go = CreatePanel(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size, bgColor);
            go.GetComponent<Image>().raycastTarget = true;
            AddOutline(go, borderColor, 2f);

            Button btn = go.AddComponent<Button>();
            ConfigureButtonTransitions(btn, bgColor);
            btn.onClick.AddListener(onClick);

            Text txt = CreateText(go.transform, "Label", label, 26, TextAnchor.MiddleCenter, Color.white, Vector2.zero, size, _bodyFont);
            AddOutline(txt.gameObject, Color.black, 1.5f);
            return btn;
        }

        private static void ConfigureButtonTransitions(Button btn, Color baseColor)
        {
            btn.transition = Selectable.Transition.ColorTint;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.18f, 1.15f, 0.95f, 1f);
            cb.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
            cb.selectedColor = new Color(1.10f, 1.08f, 0.92f, 1f);
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
        }

        private Slider CreateVolumeSlider(Transform parent, Vector2 pos, Vector2 size)
        {
            var sliderGo = new GameObject("VolumeSlider");
            sliderGo.transform.SetParent(parent, false);
            var rt = sliderGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var bgGo = CreatePanel(sliderGo.transform, "Background", new Vector2(0f, 0.25f), new Vector2(1f, 0.75f), Vector2.zero, Vector2.zero,
                new Color(0.14f, 0.16f, 0.22f, 0.96f));
            bgGo.GetComponent<Image>().raycastTarget = true;
            AddOutline(bgGo, SubtleBorder, 1.5f);

            var fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(sliderGo.transform, false);
            var fillAreaRt = fillArea.AddComponent<RectTransform>();
            fillAreaRt.anchorMin = new Vector2(0f, 0.25f);
            fillAreaRt.anchorMax = new Vector2(1f, 0.75f);
            fillAreaRt.offsetMin = new Vector2(4f, 2f);
            fillAreaRt.offsetMax = new Vector2(-4f, -2f);

            var fillGo = CreatePanel(fillArea.transform, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, SimpsonsYellow);

            var handleArea = new GameObject("Handle Slide Area");
            handleArea.transform.SetParent(sliderGo.transform, false);
            var handleAreaRt = handleArea.AddComponent<RectTransform>();
            handleAreaRt.anchorMin = Vector2.zero;
            handleAreaRt.anchorMax = Vector2.one;
            handleAreaRt.offsetMin = new Vector2(10f, 0f);
            handleAreaRt.offsetMax = new Vector2(-10f, 0f);

            var handleGo = CreatePanel(handleArea.transform, "Handle", new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(24f, 0f), Color.white);
            handleGo.GetComponent<Image>().raycastTarget = true;
            AddOutline(handleGo, Color.black, 2f);

            Slider slider = sliderGo.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            slider.fillRect = fillGo.GetComponent<RectTransform>();
            slider.handleRect = handleGo.GetComponent<RectTransform>();
            slider.targetGraphic = handleGo.GetComponent<Image>();
            return slider;
        }

        private static Outline AddOutline(GameObject go, Color color, float distance)
        {
            Outline outline = go.GetComponent<Outline>();
            if (outline == null) outline = go.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(distance, -distance);
            return outline;
        }

        private static GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size, Color color)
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

        private static Text CreateText(Transform parent, string name, string content, int fontSize, TextAnchor anchor, Color color, Vector2 pos, Vector2 size, Font font)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var txt = go.AddComponent<Text>();
            txt.font = font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.alignment = anchor;
            txt.color = color;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return txt;
        }
    }
}
