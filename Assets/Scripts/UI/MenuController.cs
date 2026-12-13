using System.Collections.Generic;
using Shooter.Managers;
using Shooter.Player;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Shooter.UI
{
    /// <summary>
    /// Main menu, pause menu and settings UI. Builds its own Canvas at runtime
    /// so the scene stays reproducible from code (the scene builder only adds
    /// this component) while still wiring to the existing HUD / GameManager.
    /// Settings are persisted through <see cref="SettingsManager"/>.
    /// </summary>
    public sealed class MenuController : MonoBehaviour
    {
        public Sprite foundryPlate;
        public Sprite foundryEmblem;
        private static readonly Color MenuBackdrop = new Color(0.023f, 0.038f, 0.052f, 0.97f);
        private static readonly Color SignalAccent = new Color(0.45f, 0.96f, 0.81f);
        [Header("Wiring (scene builder)")]
        public GameManager gameManager;
        public SettingsManager settings;
        public HUDController hud;
        public PlayerController player;

        [Header("Panels (built at runtime if null)")]
        public GameObject mainMenuPanel;
        public GameObject pausePanel;
        public GameObject settingsPanel;

        /// <summary>
        /// True while a menu-owned page owns the keyboard. GameManager checks this so
        /// Enter/Space cannot start a run behind the settings screen and Esc cannot
        /// resume one underneath it. It stays true for the frame the page closes on,
        /// so the closing key cannot leak into the game when Update order puts this
        /// component before GameManager.
        /// </summary>
        public bool IsModalOpen => settingsOpen || Time.frameCount <= inputBlockedUntilFrame;

        public bool CanQuickStart => EventSystem.current == null ||
            EventSystem.current.currentSelectedGameObject == null ||
            (playButton != null && EventSystem.current.currentSelectedGameObject == playButton.gameObject);

        private Font font;

        private Button playButton;
        private Button resumeButton;
        private readonly Button[] sectionButtons = new Button[3];
        private readonly GameObject[] sectionPages = new GameObject[3];
        private int currentSection;
        private Button mainSettingsButton;
        private Button pauseSettingsButton;
        private bool returningFromSettings;
        private Text syncHint;
        private int captureStartedFrame;
        private Button gameOverRestartButton;
        private Text menuHint;

        private bool consumedInputThisFrame;
        private int inputBlockedUntilFrame = -1;
        private GameObject pendingSelection;
        private MenuScreen lastScreen = MenuScreen.None;
        private bool settingsSubscribed;

        private Text bestLabel;
        private Slider sensitivitySlider;
        private Slider volumeSlider;
        private Slider fovSlider;
        private Slider qualitySlider;
        private Text sensitivityValue;
        private Text volumeValue;
        private Text fovValue;
        private Text qualityValue;
        private Toggle invertToggle;
        private Toggle shakeToggle;
        private Toggle damageToggle;
        private Toggle fpsToggle;
        private Toggle fullscreenToggle;
        private Toggle vsyncToggle;
        private Toggle postProcessingToggle;
        private Text frameRateValue;
        private Text resolutionValue;
        private Text antiAliasingValue;
        private readonly Dictionary<string, Button> keybindButtons = new Dictionary<string, Button>();

        private string listeningActionId;
        private bool settingsOpen;
        private GameState settingsReturnTo = GameState.Menu;

        private static readonly (int width, int height)[] ResolutionPresets =
        {
            (960, 540),
            (1280, 720),
            (1600, 900),
            (1920, 1080),
            (2560, 1440),
            (3840, 2160),
        };

        /// <summary>Which menu page is on screen; focus is placed once per change.</summary>
        private enum MenuScreen
        {
            None,
            Main,
            Paused,
            Settings,
            GameOver,
        }

        private void Awake()
        {
            ResolveReferences();
        }

        private void Start()
        {
            ResolveReferences();
            EnsureEventSystem();
            EnsureUI();
            EnsureGameOverButtons();
            SyncSettingsUI();
            SyncPanels();
        }

        private void OnEnable()
        {
            ResolveReferences();
        }

        private void OnDisable()
        {
            if (settings != null && settingsSubscribed)
            {
                settings.SettingsChanged -= HandleSettingsChanged;
                settingsSubscribed = false;
            }
        }

        private void Update()
        {
            if (gameManager == null || settings == null || hud == null || player == null)
            {
                ResolveReferences();
            }

            consumedInputThisFrame = false;
            UpdateRebindCapture();

            if (!consumedInputThisFrame)
            {
                HandleMenuInput();
            }

            SyncPanels();
        }

        /// <summary>
        /// Esc backs out of the settings page. GameManager ignores its own keys while
        /// <see cref="IsModalOpen"/> is true, so this is the keyboard way out.
        /// </summary>
        private void HandleMenuInput()
        {
            if (!settingsOpen || Keyboard.current == null)
            {
                return;
            }

            if (Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                CloseSettings();
            }
        }

        private void ResolveReferences()
        {
            if (settings == null)
            {
                settings = SettingsManager.Instance != null ? SettingsManager.Instance : FindAnyObjectByType<SettingsManager>();
            }

            if (settings != null && !settingsSubscribed)
            {
                settings.SettingsChanged += HandleSettingsChanged;
                settingsSubscribed = true;
            }

            if (gameManager == null)
            {
                gameManager = GameManager.Instance != null ? GameManager.Instance : FindAnyObjectByType<GameManager>();
            }

            if (hud == null)
            {
                hud = FindAnyObjectByType<HUDController>();
            }

            if (player == null && hud != null)
            {
                player = hud.player;
            }
        }

        // ---------------------------------------------------------------- public actions

        public void Play()
        {
            if (gameManager != null)
            {
                gameManager.StartGame();
            }
        }

        public void Resume()
        {
            if (gameManager != null)
            {
                gameManager.Resume();
            }
        }

        public void Restart()
        {
            if (gameManager != null)
            {
                gameManager.Restart();
            }
        }

        public void QuitToMenu()
        {
            if (gameManager != null)
            {
                gameManager.QuitToMenu();
            }
        }

        public void OpenSettingsFromMenu()
        {
            settingsOpen = true;
            settingsReturnTo = GameState.Menu;
            SyncSettingsUI();
        }

        public void OpenSettingsFromPause()
        {
            settingsOpen = true;
            settingsReturnTo = GameState.Paused;
            SyncSettingsUI();
        }

        public void CloseSettings()
        {
            bool wasOpen = settingsOpen || !string.IsNullOrEmpty(listeningActionId);
            returningFromSettings = settingsOpen;
            settingsOpen = false;
            listeningActionId = null;

            // Hold the modal flag for this frame so the key that closed the page
            // cannot also pause/resume/start the game behind it.
            if (wasOpen)
            {
                inputBlockedUntilFrame = Time.frameCount;
            }

            RefreshKeybindLabels();
        }

        public void ResetSettings()
        {
            if (settings != null)
            {
                settings.ResetToDefaults();
            }
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---------------------------------------------------------------- panel sync

        private void SyncPanels()
        {
            if (mainMenuPanel == null && settingsPanel == null)
            {
                return;
            }

            GameState state = gameManager != null ? gameManager.State : GameState.Menu;
            MenuScreen screen;

            if (settingsOpen)
            {
                screen = MenuScreen.Settings;
            }
            else if (state == GameState.Menu)
            {
                screen = MenuScreen.Main;
            }
            else if (state == GameState.Paused)
            {
                screen = MenuScreen.Paused;
            }
            else if (state == GameState.GameOver)
            {
                screen = MenuScreen.GameOver;
            }
            else
            {
                screen = MenuScreen.None;
            }

            if (settingsPanel != null)
            {
                settingsPanel.SetActive(screen == MenuScreen.Settings);
            }

            if (mainMenuPanel != null)
            {
                mainMenuPanel.SetActive(screen == MenuScreen.Main);
            }

            if (pausePanel != null)
            {
                pausePanel.SetActive(screen == MenuScreen.Paused);
            }

            if (bestLabel != null && settings != null)
            {
                bestLabel.text = $"BEST SCORE {settings.BestScore}  ·  BEST WAVE {settings.BestWave}";
            }

            if (screen == MenuScreen.None)
            {
                if (gameManager != null && gameManager.IsPlaying && player != null && player.ControlsEnabled && Cursor.visible)
                {
                    // GameManager owns the lock; MenuController just makes sure the
                    // cursor is hidden while playing if something left it visible.
                    player.LockCursor(true);
                }
            }
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            UpdateSelection(screen);
            ApplyPendingSelection();
        }

        /// <summary>
        /// Gives each page a focused element when the page changes. Doing this every
        /// frame would fight arrow-key navigation, so it only fires on a transition.
        /// </summary>
        private void UpdateSelection(MenuScreen screen)
        {
            if (screen == lastScreen)
            {
                return;
            }

            lastScreen = screen;

            switch (screen)
            {
                case MenuScreen.Main:
                    QueueSelection(returningFromSettings && settingsReturnTo == GameState.Menu ? mainSettingsButton : playButton);
                    break;
                case MenuScreen.Paused:
                    QueueSelection(returningFromSettings && settingsReturnTo == GameState.Paused ? pauseSettingsButton : resumeButton);
                    break;
                case MenuScreen.Settings:
                    QueueSelection(sectionButtons[currentSection]);
                    break;
                case MenuScreen.GameOver:
                    QueueSelection(gameOverRestartButton);
                    break;
                default:
                    pendingSelection = null;
                    break;
            }
            returningFromSettings = false;
        }

        private void QueueSelection(Button button)
        {
            pendingSelection = button != null ? button.gameObject : null;
        }

        /// <summary>
        /// Applied while the target is actually visible: the game-over panel belongs
        /// to the HUD and may switch on a frame after the state change.
        /// </summary>
        private void ApplyPendingSelection()
        {
            if (pendingSelection == null || EventSystem.current == null || !pendingSelection.activeInHierarchy)
            {
                return;
            }

            EventSystem.current.SetSelectedGameObject(pendingSelection);
            pendingSelection = null;
        }

        // ---------------------------------------------------------------- settings sync

        private void HandleSettingsChanged()
        {
            SyncSettingsUI();
        }

        private void SyncSettingsUI()
        {
            if (settings == null)
            {
                return;
            }

            if (sensitivitySlider != null)
            {
                sensitivitySlider.SetValueWithoutNotify(settings.Sensitivity);
                if (sensitivityValue != null)
                {
                    sensitivityValue.text = settings.Sensitivity.ToString("0.00");
                }
            }

            if (volumeSlider != null)
            {
                volumeSlider.SetValueWithoutNotify(settings.MasterVolume);
                if (volumeValue != null)
                {
                    volumeValue.text = Mathf.RoundToInt(settings.MasterVolume * 100f) + "%";
                }
            }

            if (fovSlider != null)
            {
                fovSlider.SetValueWithoutNotify(settings.FieldOfView);
                if (fovValue != null)
                {
                    fovValue.text = Mathf.RoundToInt(settings.FieldOfView).ToString() + "\u00B0";
                }
            }

            if (qualitySlider != null)
            {
                qualitySlider.SetValueWithoutNotify(settings.QualityIndex);
                if (qualityValue != null)
                {
                    qualityValue.text = SettingsManager.QualityName(settings.QualityIndex);
                }
            }

            if (invertToggle != null)
            {
                invertToggle.SetIsOnWithoutNotify(settings.InvertY);
            }

            if (shakeToggle != null)
            {
                shakeToggle.SetIsOnWithoutNotify(settings.ShakeEnabled);
            }

            if (damageToggle != null)
            {
                damageToggle.SetIsOnWithoutNotify(settings.ShowDamageNumbers);
            }

            if (fpsToggle != null)
                fpsToggle.SetIsOnWithoutNotify(settings.ShowFps);

            if (fullscreenToggle != null)
            {
                fullscreenToggle.SetIsOnWithoutNotify(settings.Fullscreen);
            }

            if (vsyncToggle != null)
            {
                vsyncToggle.interactable = settings.UsesAutomaticFrameRate;
                syncHint.text = settings.UsesAutomaticFrameRate ? "" : "Requires Auto frame rate";
                vsyncToggle.SetIsOnWithoutNotify(settings.UsesAutomaticFrameRate && settings.VSyncEnabled);
            }

            if (postProcessingToggle != null)
            {
                postProcessingToggle.SetIsOnWithoutNotify(settings.PostProcessingEnabled);
            }

            if (frameRateValue != null)
            {
                frameRateValue.text = settings.FrameRateLimit switch
                {
                    -1 => "Unlimited",
                    0 => "Auto",
                    _ => $"{settings.FrameRateLimit} FPS",
                };
            }

            if (antiAliasingValue != null)
                antiAliasingValue.text = settings.AntiAliasingLabel;

            if (resolutionValue != null)
            {
                resolutionValue.text = $"{settings.ResWidth}x{settings.ResHeight}";
            }

            if (bestLabel != null)
            {
                bestLabel.text = $"BEST SCORE {settings.BestScore}  ·  BEST WAVE {settings.BestWave}";
            }

            RefreshKeybindLabels();
            RefreshMenuHint();
        }

        /// <summary>
        /// The control hint is generated from the live bindings, so a rebind cannot
        /// leave the main menu advertising the old keys.
        /// </summary>
        private void RefreshMenuHint()
        {
            if (menuHint == null)
            {
                return;
            }

            if (settings == null)
            {
                menuHint.text = "WASD sprint · SPACE jump · LMB fire · RMB aim · F melee · C slide · R recharge · G shotgun · ESC pause" +
                    "\nWhile airborne, press SHIFT to dash or SPACE near a wall to wall jump.";
                return;
            }

            string K(string actionId)
            {
                return SettingsManager.PrettyKey(settings.GetKey(actionId));
            }

            menuHint.text =
                $"{K(SettingsManager.ActionForward)}{K(SettingsManager.ActionStrafeLeft)}" +
                $"{K(SettingsManager.ActionBackward)}{K(SettingsManager.ActionStrafeRight)} sprint" +
                $" · {K(SettingsManager.ActionJump)} jump" +
                " · LMB fire · RMB aim" +
                $" · {K(SettingsManager.ActionMelee)} melee" +
                $" · {K(SettingsManager.ActionSlide)} slide" +
                $" · {K(SettingsManager.ActionReload)} recharge" +
                $" · {K(SettingsManager.ActionShotgun)} shotgun" +
                $" · {K(SettingsManager.ActionPause)} pause" +
                $"\nWhile airborne, press {K(SettingsManager.ActionDash)} to dash" +
                $" or {K(SettingsManager.ActionJump)} near a wall to wall jump.";
        }

        private void RefreshKeybindLabels()
        {
            foreach (KeyValuePair<string, Button> pair in keybindButtons)
            {
                if (pair.Value != null)
                {
                    Text label = pair.Value.GetComponentInChildren<Text>();
                    if (label != null)
                    {
                        label.text = settings != null ? SettingsManager.PrettyKey(settings.GetKey(pair.Key)) : "—";
                        if (listeningActionId == pair.Key)
                        {
                            label.text = "Press a key";
                        }
                    }
                }
            }
        }

        // ---------------------------------------------------------------- rebind capture

        private void UpdateRebindCapture()
        {
            if (string.IsNullOrEmpty(listeningActionId) || Keyboard.current == null || settings == null)
            {
                return;
            }

            if (Time.frameCount == captureStartedFrame) return;

            foreach (Key key in System.Enum.GetValues(typeof(Key)))
            {
                if (key == Key.None)
                {
                    continue;
                }

                if (!Keyboard.current[key].wasPressedThisFrame)
                {
                    continue;
                }

                // This keystroke belongs to the capture: it must not also be read as
                // menu navigation or as a pause toggle on the same frame.
                consumedInputThisFrame = true;

                // Esc cancels any rebinding except Pausing itself, where Esc is a valid target.
                if (key == Key.Escape && listeningActionId != SettingsManager.ActionPause && listeningActionId != SettingsManager.ActionRestart)
                {
                    listeningActionId = null;
                    RefreshKeybindLabels();
                    return;
                }

                settings.SetKey(listeningActionId, key);
                listeningActionId = null;
                RefreshKeybindLabels();
                return;
            }
        }

        private void BeginRebind(string actionId)
        {
            captureStartedFrame = Time.frameCount;
            listeningActionId = actionId;
            RefreshKeybindLabels();
        }

        private void CycleResolution()
        {
            if (settings == null)
            {
                return;
            }

            int current = 0;

            for (int i = 0; i < ResolutionPresets.Length; i++)
            {
                if (ResolutionPresets[i].width == settings.ResWidth && ResolutionPresets[i].height == settings.ResHeight)
                {
                    current = (i + 1) % ResolutionPresets.Length;
                    break;
                }
            }

            (int width, int height) preset = ResolutionPresets[current];
            settings.SetResolution(preset.width, preset.height);
        }

        // ---------------------------------------------------------------- construction

        private void EnsureEventSystem()
        {
            EventSystem existing = FindAnyObjectByType<EventSystem>();

            if (existing == null)
            {
                var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                DontDestroyOnLoad(go);
                return;
            }

            // Migrate old EventSystems built with StandaloneInputModule.
            // This project uses the Input System package with activeInputHandler = 1
            // (Input System only), so StandaloneInputModule receives no input and
            // menu buttons never get clicks.
            var standalone = existing.GetComponent<StandaloneInputModule>();

            if (standalone != null)
            {
                Destroy(standalone);
            }

            if (existing.GetComponent<InputSystemUIInputModule>() == null)
            {
                existing.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }

        private void EnsureUI()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
            {
                font = Font.CreateDynamicFontFromOSFont("DejaVu Sans", 16);
            }

            if (mainMenuPanel != null && settingsPanel != null)
            {
                return;
            }

            var canvasObject = new GameObject("Menu Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            canvasObject.AddComponent<CanvasGroup>();

            BuildMainMenu(canvasObject.transform);
            BuildPauseMenu(canvasObject.transform);
            BuildSettingsMenu(canvasObject.transform);

            // This component lives on the same object conceptually; attach to canvas for tidy hierarchy.
            // (Kept as separate MenuController on Managers; UI is under Menu Canvas.)
            _ = canvasObject;
        }

        private void EnsureGameOverButtons()
        {
            Transform panel = null;

            if (hud != null && hud.gameOverPanel != null)
            {
                panel = hud.gameOverPanel.transform;
            }
            else
            {
                GameObject found = GameObject.Find("GameOverPanel");
                if (found != null)
                {
                    panel = found.transform;
                }
            }

            if (panel == null || panel.Find("RestartButtonMenu") != null)
            {
                return;
            }

            Button restart = CreateButton(panel, "RestartButtonMenu", "RESTART",
                new Vector2(0.5f, 0.5f), new Vector2(0f, -160f), new Vector2(360f, 64f), PlayRestart);
            _ = CreateButton(panel, "MenuButtonMenu", "MAIN MENU",
                new Vector2(0.5f, 0.5f), new Vector2(0f, -240f), new Vector2(360f, 64f), () => QuitToMenu());
            gameOverRestartButton = restart;
        }

        private void PlayRestart()
        {
            Restart();
        }

        private void BuildMainMenu(Transform canvas)
        {
            Image bg = CreateFullScreenImage(canvas, "MainMenuPanel", MenuBackdrop);
            mainMenuPanel = bg.gameObject;

            Vector2 center = new Vector2(0.5f, 0.5f);
            RectTransform poster = CreateRect("FoundryPoster", bg.transform, center, new Vector2(348f, 0f), new Vector2(656f, 712f));
            AddImage(poster, new Color(0.065f, 0.16f, 0.18f));
            for (int i = 0; i < 10; i++)
            {
                RectTransform rule = CreateRect("GridLine", poster, center, new Vector2(0f, -288f + i * 64f), new Vector2(656f, 1f));
                AddImage(rule, new Color(0.18f, 0.32f, 0.33f));
            }
            Image emblem = AddImage(CreateRect("FoundryEmblem", poster, center, Vector2.zero, new Vector2(520f, 520f)), SignalAccent);
            emblem.sprite = foundryEmblem;
            emblem.enabled = foundryEmblem != null;
            emblem.preserveAspect = true;
            AddImage(CreateRect("Accent", poster, center, new Vector2(-325f, 0f), new Vector2(6f, 712f)), SignalAccent);

            CreateText(bg.transform, "MenuTitle", "SIGNAL\nFOUNDRY", 104, Color.white, TextAnchor.MiddleLeft,
                center, center, new Vector2(-380f, 202f), new Vector2(588f, 242f), font, FontStyle.Bold);
            bestLabel = CreateText(bg.transform, "BestLabel", "", 21, SignalAccent, TextAnchor.MiddleLeft,
                center, center, new Vector2(-380f, 38f), new Vector2(588f, 48f), font);
            CreateText(bg.transform, "RunObjective", "Clear each wave to choose an upgrade.", 28, Color.white,
                TextAnchor.MiddleLeft, center, center, new Vector2(-380f, -18f), new Vector2(588f, 54f), font);

            playButton = CreateButton(bg.transform, "PlayButton", "Enter arena", center,
                new Vector2(-404f, -94f), new Vector2(540f, 86f), Play, 34);
            playButton.GetComponentInChildren<Text>().color = MenuBackdrop;
            SetButtonPalette(playButton, SignalAccent, Color.white);
            mainSettingsButton = CreateButton(bg.transform, "SettingsButton", "Settings", center,
                new Vector2(-540f, -192f), new Vector2(268f, 66f), OpenSettingsFromMenu);
            CreateButton(bg.transform, "QuitButton", "Quit", center,
                new Vector2(-260f, -192f), new Vector2(252f, 66f), QuitGame);
            CreateText(bg.transform, "MouseControls", "Mouse to look   ·   Left click to fire   ·   Right click to aim", 22,
                Color.white, TextAnchor.MiddleLeft, center, center, new Vector2(-380f, -265f), new Vector2(588f, 62f), font);
        }

        private void BuildPauseMenu(Transform canvas)
        {
            Image bg = CreateFullScreenImage(canvas, "PausePanel", new Color(0f, 0f, 0f, 0.78f));
            pausePanel = bg.gameObject;

            CreateText(bg.transform, "PauseTitle", "PAUSED", 80, Color.white,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 260f),
                new Vector2(1200f, 100f), font, FontStyle.Bold);

            resumeButton = CreateButton(bg.transform, "ResumeButton", "RESUME",
                new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(420f, 72f), Resume);
            pauseSettingsButton = CreateButton(bg.transform, "PauseSettingsButton", "SETTINGS",
                new Vector2(0.5f, 0.5f), new Vector2(0f, 28f), new Vector2(420f, 64f), OpenSettingsFromPause);
            CreateButton(bg.transform, "PauseRestartButton", "RESTART",
                new Vector2(0.5f, 0.5f), new Vector2(0f, -64f), new Vector2(420f, 64f), Restart);
            CreateButton(bg.transform, "PauseQuitButton", "QUIT TO MENU",
                new Vector2(0.5f, 0.5f), new Vector2(0f, -156f), new Vector2(420f, 64f), QuitToMenu);
        }

        private void BuildSettingsMenu(Transform canvas)
        {
            Image bg = CreateFullScreenImage(canvas, "SettingsPanel", new Color(0.02f, 0.03f, 0.05f, 0.96f));
            settingsPanel = bg.gameObject;
            settingsPanel.SetActive(false);

            Vector2 center = new Vector2(0.5f, 0.5f);
            CreateText(bg.transform, "SettingsTitle", "Settings", 70, Color.white, TextAnchor.MiddleLeft,
                center, center, new Vector2(-460f, 378f), new Vector2(540f, 96f), font, FontStyle.Bold);
            AddImage(CreateRect("HeaderRule", bg.transform, center, new Vector2(0f, 308f), new Vector2(1460f, 2f)), SignalAccent);

            string[] sections = { "Gameplay & audio", "Display & graphics", "Key bindings" };
            string[] hints = { "Adjust your view, sound and combat feedback.", "Select a value to cycle through the available options.", "Select a binding, then press the new key." };
            for (int i = 0; i < sections.Length; i++)
            {
                int index = i;
                sectionButtons[i] = CreateButton(bg.transform, "Section" + i, sections[i], center,
                    new Vector2(-563f, 241f - i * 78f), new Vector2(334f, 64f), () => ShowSection(index), 25);
                RectTransform page = CreateRect("Page" + i, bg.transform, center, new Vector2(190f, -22f), new Vector2(1080f, 620f));
                AddImage(page, new Color(0.055f, 0.105f, 0.13f));
                sectionPages[i] = page.gameObject;
                CreateText(page, "Heading", sections[i], 40, Color.white, TextAnchor.MiddleLeft,
                    center, center, new Vector2(0f, 246f), new Vector2(968f, 62f), font, FontStyle.Bold);
                CreateText(page, "Help", hints[i], 21, SignalAccent, TextAnchor.MiddleLeft,
                    center, center, new Vector2(0f, 190f), new Vector2(968f, 42f), font);
            }

            CreateButton(bg.transform, "SettingsBack", "Back", center, new Vector2(-625f, -402f), new Vector2(210f, 60f), CloseSettings);
            CreateButton(bg.transform, "SettingsReset", "Reset all settings", center, new Vector2(580f, -402f), new Vector2(300f, 60f), ResetSettings);
            Transform gameplay = sectionPages[0].transform;
            Transform graphics = sectionPages[1].transform;
            Transform bindings = sectionPages[2].transform;
            Vector2 sliderSize = new Vector2(230f, 28f);
            sensitivitySlider = CreateSliderRow(gameplay, "Mouse sensitivity", 0.02f, 0.5f, settings != null ? settings.Sensitivity : 0.12f,
                112f, sliderSize, out sensitivityValue, value => settings?.SetSensitivity(value));
            volumeSlider = CreateSliderRow(gameplay, "Master volume", 0f, 1f, settings != null ? settings.MasterVolume : 0.8f,
                46f, sliderSize, out volumeValue, value => settings?.SetMasterVolume(value));
            fovSlider = CreateSliderRow(gameplay, "Field Of View", 60f, 110f, settings != null ? settings.FieldOfView : 75f,
                -20f, sliderSize, out fovValue, value => settings?.SetFieldOfView(value));

            invertToggle = CreateToggleRow(gameplay, "Invert mouse Y", settings != null && settings.InvertY,
                -86f, value => settings?.SetInvertY(value));
            shakeToggle = CreateToggleRow(gameplay, "Screen Shake", settings == null || settings.ShakeEnabled,
                -152f, value => settings?.SetShakeEnabled(value));
            damageToggle = CreateToggleRow(gameplay, "Damage Numbers", settings == null || settings.ShowDamageNumbers,
                -218f, value => settings?.SetShowDamageNumbers(value));

            qualitySlider = CreateSliderRow(graphics, "Quality Preset", 0f, SettingsManager.QualityPresetCount - 1,
                settings != null ? settings.QualityIndex : SettingsManager.DefaultQualityIndex,
                132f, sliderSize, out qualityValue, value => settings?.SetQualityIndex((int)value), wholeNumbers: true);
            postProcessingToggle = CreateToggleRow(graphics, "Post-processing", settings == null || settings.PostProcessingEnabled,
                76f, value => settings?.SetPostProcessing(value));
            fullscreenToggle = CreateToggleRow(graphics, "Fullscreen", settings == null || settings.Fullscreen,
                20f, value => settings?.SetFullscreen(value));
            vsyncToggle = CreateToggleRow(graphics, "Vertical sync", settings == null || settings.VSyncEnabled,
                -148f, value => settings?.SetVSync(value));
            fpsToggle = CreateToggleRow(graphics, "Show FPS", settings != null && settings.ShowFps,
                -228f, value => settings?.SetShowFps(value));

            CreateText(graphics, "FrameRateLabel", "Frame rate limit", 18, Color.white, TextAnchor.MiddleLeft,
                center, center, new Vector2(-285f, -92f), new Vector2(240f, 30f), font);
            Button frameRateButton = CreateButton(graphics, "FrameRateButton", "Auto", center,
                new Vector2(200f, -92f), new Vector2(230f, 44f), () => settings?.CycleFrameRateLimit(), 18);
            frameRateValue = frameRateButton.GetComponentInChildren<Text>();

            CreateText(graphics, "ResolutionLabel", "Resolution", 18, Color.white, TextAnchor.MiddleLeft,
                center, center, new Vector2(-285f, -36f), new Vector2(240f, 30f), font);
            Button resolutionButton = CreateButton(graphics, "ResolutionButton", "1920x1080", center,
                new Vector2(200f, -36f), new Vector2(230f, 44f), CycleResolution, 18);
            resolutionValue = resolutionButton.GetComponentInChildren<Text>();

            CreateText(graphics, "AntiAliasingLabel", "Anti-aliasing", 18, Color.white, TextAnchor.MiddleLeft,
                center, center, new Vector2(-285f, -284f), new Vector2(240f, 30f), font);
            Button aaButton = CreateButton(graphics, "AntiAliasingButton", "Auto", center,
                new Vector2(200f, -284f), new Vector2(230f, 44f), () => settings?.CycleAntiAliasing(), 18);
            antiAliasingValue = aaButton.GetComponentInChildren<Text>();

            syncHint = CreateText(graphics, "VSyncHelp", "", 17, SignalAccent, TextAnchor.MiddleLeft,
                center, center, new Vector2(-245f, -178f), new Vector2(320f, 28f), font);

            SettingsManager.BindingDef[] defs = SettingsManager.AllBindings;
            int rows = (defs.Length + 1) / 2;
            for (int i = 0; i < defs.Length; i++)
            {
                float x = i < rows ? -264f : 248f;
                CreateKeybindRow(bindings, defs[i], new Vector2(x, 124f - (i % rows) * 56f));
            }
            menuHint = CreateText(bindings, "ControlsHint", "", 18, Color.white, TextAnchor.MiddleLeft,
                center, center, new Vector2(0f, -230f), new Vector2(968f, 100f), font);
            RefreshMenuHint();
            ShowSection(0);
        }

        private void ShowSection(int index)
        {
            currentSection = index;
            listeningActionId = null;
            RefreshKeybindLabels();
            for (int i = 0; i < sectionPages.Length; i++)
            {
                sectionPages[i].SetActive(i == index);
                SetButtonPalette(sectionButtons[i], i == index ? new Color(0.12f, 0.41f, 0.38f) : new Color(0.09f, 0.16f, 0.19f),
                    new Color(0.18f, 0.53f, 0.49f));
            }
        }

        private void CreateKeybindRow(Transform parent, SettingsManager.BindingDef def, Vector2 position)
        {
            CreateText(parent, def.Id + "Label", def.Label, 16, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position + new Vector2(-90f, 0f), new Vector2(220f, 30f), font);
            string id = def.Id;
            Button button = CreateButton(parent, def.Id + "Bind", "—", new Vector2(0.5f, 0.5f), position + new Vector2(110f, 0f),
                new Vector2(170f, 42f), () => BeginRebind(id), 16);
            keybindButtons[def.Id] = button;
        }

        // ---------------------------------------------------------------- helpers

        private static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            return CreateRect(name, parent, anchor, anchor, new Vector2(0.5f, 0.5f), position, size);
        }

        private Text CreateText(Transform parent, string name, string content, int size, Color color, TextAnchor alignment,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 sizeDelta, Font useFont, FontStyle style = FontStyle.Normal)
        {
            RectTransform rect = CreateRect(name, parent, anchorMin, anchorMax, new Vector2(0.5f, 0.5f), position, sizeDelta);
            Text text = rect.gameObject.AddComponent<Text>();
            text.text = content;
            text.fontSize = size;
            text.font = useFont != null ? useFont : font;
            text.color = color;
            text.alignment = alignment;
            text.fontStyle = style;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            return text;
        }

        private static Image AddImage(RectTransform rect, Color color)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        private Image CreateFullScreenImage(Transform parent, string name, Color color)
        {
            RectTransform rect = CreateRect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            Image image = AddImage(rect, color);
            image.raycastTarget = true;
            return image;
        }

        private Button CreateButton(Transform parent, string name, string label, Vector2 anchor, Vector2 position,
            Vector2 size, UnityEngine.Events.UnityAction callback, int fontSize = 24)
        {
            RectTransform rect = CreateRect(name, parent, anchor, position, size);
            Image image = AddImage(rect, Color.white);
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            SetButtonPalette(button, new Color(0.10f, 0.20f, 0.23f), new Color(0.19f, 0.42f, 0.42f));

            Text text = CreateText(rect, "Label", label, fontSize, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size, font, FontStyle.Bold);
            text.raycastTarget = false;

            button.onClick.AddListener(callback);
            return button;
        }

        private static void SetButtonPalette(Button button, Color normal, Color focus)
        {
            ColorBlock colors = button.colors;
            colors.normalColor = normal;
            colors.selectedColor = focus;
            colors.highlightedColor = focus;
            colors.pressedColor = Color.Lerp(focus, Color.black, 0.2f);
            button.colors = colors;
        }

        private Slider CreateSliderRow(Transform parent, string label, float min, float max, float value, float y,
            Vector2 size, out Text valueText, UnityEngine.Events.UnityAction<float> onChanged, bool wholeNumbers = false)
        {
            CreateText(parent, label + "Label", label, 18, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-285f, y), new Vector2(240f, 30f), font);

            RectTransform track = CreateRect(label + "Slider", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(200f, y), size);
            Image bg = AddImage(track, new Color(0.1f, 0.12f, 0.16f, 0.95f));

            RectTransform fillRect = CreateRect("Fill", track, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            fillRect.offsetMin = new Vector2(4f, 4f);
            fillRect.offsetMax = new Vector2(-4f, -4f);
            Image fill = AddImage(fillRect, SignalAccent);

            RectTransform handleRect = CreateRect("Handle", track, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 40f));
            Image handleImage = AddImage(handleRect, Color.white);

            Slider slider = track.gameObject.AddComponent<Slider>();
            slider.fillRect = fillRect;
            slider.handleRect = handleRect;
            slider.targetGraphic = handleImage;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = wholeNumbers;
            slider.value = value;

            valueText = CreateText(track, "Value", "", 16, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(193f, 0f), new Vector2(138f, 34f), font);

            slider.onValueChanged.AddListener(v =>
            {
                onChanged?.Invoke(v);
                SyncSettingsUI();
            });

            _ = bg;
            return slider;
        }

        private Toggle CreateToggleRow(Transform parent, string label, bool start, float y,
            UnityEngine.Events.UnityAction<bool> onChanged)
        {
            CreateText(parent, label + "Label", label, 18, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-285f, y), new Vector2(240f, 30f), font);

            RectTransform box = CreateRect(label + "Toggle", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(200f, y), new Vector2(36f, 36f));
            Image bgImage = AddImage(box, new Color(0.1f, 0.12f, 0.16f, 0.95f));

            RectTransform checkRect = CreateRect("Checkmark", box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));
            Image checkImage = AddImage(checkRect, SignalAccent);

            Toggle toggle = box.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = bgImage;
            toggle.graphic = checkImage;
            toggle.isOn = start;
            toggle.group = null;
            toggle.onValueChanged.AddListener(v =>
            {
                onChanged?.Invoke(v);
                SyncSettingsUI();
            });

            return toggle;
        }
    }
}
