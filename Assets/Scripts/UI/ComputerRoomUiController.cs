using System;
using System.Collections.Generic;
using System.IO;
using ComputerRoom.Core;
using ComputerRoom.Devices;
using ComputerRoom.Player;
using j3270;
using UnityEngine;

namespace ComputerRoom.UI
{
    /// <summary>
    /// Renders the walking HUD, center reticle, device interaction prompts,
    /// and themed modal control panels for every mainframe & peripheral unit.
    /// </summary>
    public class ComputerRoomUiController : MonoBehaviour
    {
        public InteractionController Interaction;

        private BaseDeviceUnit _activeDevice;
        private bool _showSettings;
        private bool _showFirstRunWizard;
        private string _connectionBanner = "Initializing Hercules connection...";
        private string _actionFeedback = "";

        // Mainframe / Inventory state
        private int _mainframeTab; // 0 = Control, 1 = Discovered Inventory
        private string _iplAddressInput = "0150";
        private string _inventoryFilter = "";
        private Vector2 _inventoryScroll;
        private bool _confirmMvsShutdown;

        // Console state
        private string _consoleLog = "Click 'Refresh Syslog' to fetch Hercules console output.";
        private string _consoleCmdInput = "";
        private Vector2 _consoleScroll;
        private bool _scrollConsoleToBottom;
        private bool _consoleAutoRefresh = true;
        private float _consoleRefreshTimer;
        private readonly List<string> _consoleHistory = new List<string>();
        private int _consoleHistoryIdx = -1;

        // 1403 Printer state
        private List<PrintoutFileInfo> _printoutFiles = new List<PrintoutFileInfo>();
        private int _selectedPrintoutIdx = -1;
        private string _printoutText = "(select a printout file to view 132-column greenbar output)";
        private Vector2 _printerListScroll;
        private Vector2 _printerTextScroll;
        private bool _scrollPrinterToBottom;

        // Tape drive state
        private List<TapeFileInfo> _tapeFiles = new List<TapeFileInfo>();
        private int _selectedTapeIndex = -1;
        private Vector2 _tapeScroll;

        // Card unit state
        private int _cardTab; // 0 = Reader, 1 = Punch
        private List<CardDeckFileInfo> _readerDecks = new List<CardDeckFileInfo>();
        private List<CardDeckFileInfo> _punchDecks = new List<CardDeckFileInfo>();
        private int _selectedReaderIndex = -1;
        private int _selectedPunchIndex = -1;
        private int _selectedHerculesReaderIdx = 0;
        private bool _cardForceEbcdic;
        private string _cardPreviewText = "(select a card deck to inspect 80-column card images)";
        private Vector2 _cardListScroll;
        private Vector2 _cardPreviewScroll;

        // Settings & bundled TK5 state
        private RoomConfig _editConfig;
        private string _detectedTk5Dir;
        private bool _isStartingTk5;

        // 3279 j3270 user terminal & IND$FILE state
        private bool _showIndFilePanel;
        private bool _showPf13To24;
        private bool _ftIsSend;
        private int _ftHostSystemIdx; // 0 = TSO, 1 = CMS, 2 = CICS
        private bool _ftIsBinary;
        private bool _ftIsAppend;
        private string _ftHostDataset = "'HERC01.TEST.CNTL(TEST1)'";
        private string _ftLocalPath = "";
        private string _ftExtraOptions = "RECFM(F) LRECL(80) BLKSIZE(3120) SPACE(5,5) TRACKS";

        // Unconnected user 3279 terminal connection selector state
        private string _termHostInput = "";
        private string _termPortInput = "3270";
        private string _termLuInput = "";
        private bool _termConnDropdownOpen;
        private Vector2 _termConnDropdownScroll;
        private bool _termAutoSaveConnection = true;

        // F10 Settings scroll, tabs & admin saved-connection editor state
        private int _settingsTab;
        private Vector2 _settingsScroll;
        private List<RoomProfileSummary> _cachedProfiles = new List<RoomProfileSummary>();
        private string _newProfileName = "";
        private int _newProfileTemplateIdx;
        private string _newProfileTarget = "";
        private string _pendingDeleteProfileName = "";
        private Vector2 _wizardScroll;
        private string _settingsNewConnInput = "";
        private string _settingsFirstLineInput = "";
        private string _settingsLinesPerPageInput = "66";

        // Reference Manuals Bookshelf state
        private struct ManualFileEntry
        {
            public string DisplayName;
            public string FullPath;
            public long SizeBytes;
            public bool IsPdf;
            public bool IsText;
        }
        private readonly List<ManualFileEntry> _manualFiles = new List<ManualFileEntry>();
        private int _selectedManualIdx = -1;
        private string _manualPreviewText = "(select a manual or text document to read, or open a PDF in your viewer)";
        private Vector2 _manualListScroll;
        private Vector2 _manualTextScroll;
        private int _lastPrintoutClickIdx = -1;
        private float _lastPrintoutClickTime = -10f;
        private int _lastManualClickIdx = -1;
        private float _lastManualClickTime = -10f;

        // Built-in PDFium document viewer state (shared by Printer & Bookshelf panels)
        private PdfiumDocumentViewer _pdfViewer;
        private float _pdfZoom = 1.0f;
        private bool _pdfFitToWindow = true;
        private Vector2 _pdfScroll;
        private string _pdfPageInput = "1";

        // Styles
        private bool _stylesReady;
        private GUIStyle _boxStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _subHeaderStyle;
        private GUIStyle _monoStyle;
        private GUIStyle _printerMonoStyle;
        private GUIStyle _promptStyle;
        private GUIStyle _hudBadgeStyle;
        private Font _monoFont;
        private Font _printerMonoFont;
        private Texture2D _darkBgTex;
        private Texture2D _panelBgTex;
        private Texture2D _whiteTex;
        private Terminal3279Unit _focused3DTerminal;

        private void OnEnable()
        {
            BaseDeviceUnit.DeviceInteracted += HandleDeviceInteracted;
            ComputerRoomUiState.CloseRequested += CloseAllPanels;
            ComputerRoomUiState.SettingsToggleRequested += ToggleSettings;
            ComputerRoomUiState.ConfirmRequested += HandlePanelConfirmRequested;
            ComputerRoomUiState.GamepadExitRequested += HandleGamepadExitRequested;
            ComputerRoomUiState.ExitPromptRequested += HandleExitPromptRequested;
            ComputerRoomUiState.Focus3DRequested += HandleFocus3DRequested;

            if (RoomDeviceManager.Instance != null)
                RoomDeviceManager.Instance.StatusMessageChanged += HandleStatusChanged;
        }

        private void Start()
        {
            if (RoomDeviceManager.Instance != null)
            {
                RoomDeviceManager.Instance.StatusMessageChanged += HandleStatusChanged;
                var cfg = RoomDeviceManager.Instance.Config;
                _detectedTk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(cfg?.BundledHerculesDirectory);
                if (cfg != null && !cfg.FirstRunCompleted)
                {
                    _showFirstRunWizard = true;
                    _editConfig = JsonUtility.FromJson<RoomConfig>(JsonUtility.ToJson(cfg));
                    if (!string.IsNullOrEmpty(_detectedTk5Dir))
                        BundledTk5Launcher.ApplyTk5ConfigDefaults(_editConfig, _detectedTk5Dir);
                    ComputerRoomUiState.SetPanelOpen(true);
                }
            }
        }

        private void OnDisable()
        {
            BaseDeviceUnit.DeviceInteracted -= HandleDeviceInteracted;
            ComputerRoomUiState.CloseRequested -= CloseAllPanels;
            ComputerRoomUiState.SettingsToggleRequested -= ToggleSettings;
            ComputerRoomUiState.ConfirmRequested -= HandlePanelConfirmRequested;
            ComputerRoomUiState.GamepadExitRequested -= HandleGamepadExitRequested;
            ComputerRoomUiState.ExitPromptRequested -= HandleExitPromptRequested;
            ComputerRoomUiState.Focus3DRequested -= HandleFocus3DRequested;

            if (RoomDeviceManager.Instance != null)
                RoomDeviceManager.Instance.StatusMessageChanged -= HandleStatusChanged;
        }

        private void HandleStatusChanged(string msg) => _connectionBanner = msg;

        private void HandleDeviceInteracted(BaseDeviceUnit unit)
        {
            _showSettings = false;
            _confirmMvsShutdown = false;
            _activeDevice = unit;
            _actionFeedback = "";
            _panelOpenedAt = Time.unscaledTime;
            ComputerRoomUiState.SetPanelOpen(true);

            if (unit is OperatorConsoleUnit || (unit is Terminal3279Unit tCon && tCon.IsMvsConsole))
                RoomDeviceManager.Instance?.AlertSystem?.AcknowledgeAndClear();

            if (unit is TapeDriveUnit)
                RefreshTapeList();
            else if (unit is CardReaderPunchUnit cardUnit)
            {
                if (cardUnit.Role == CardUnitRole.Reader3505)
                    _cardTab = 0;
                else if (cardUnit.Role == CardUnitRole.Punch3525)
                    _cardTab = 1;
                RefreshCardLists();
            }
            else if (unit is Printer1403Unit prt)
            {
                if (prt.IsClusterPrinter3287)
                {
                    if (!prt.Is3287Connected)
                        _ = prt.ConnectBuiltIn3287Async();
                }
                else
                {
                    RefreshPrintoutList(prt);
                }
            }
            else if (unit is OperatorConsoleUnit)
            {
                _consoleRefreshTimer = 0f;
                _ = RefreshConsoleSyslogAsync(scrollToBottom: true);
            }
            else if (unit is MainframeUnit mf)
                _iplAddressInput = mf.DefaultIplAddress;
            else if (unit is ManualsBookshelfUnit)
                RefreshManualsList();
            else if (unit is Terminal3279Unit term && !term.IsBuiltInConnected)
            {
                if (term.IsMvsConsole)
                    _ = ConnectJ3270Async(term);
                else
                    PopulateTerminalConnectionInputs(term);
            }
        }

        private void HandleFocus3DRequested(IInteractableDevice device)
        {
            if (device is not Terminal3279Unit term)
                return;

            _showSettings = false;
            _activeDevice = null;
            _focused3DTerminal = term;
            _actionFeedback = "";
            _panelOpenedAt = Time.unscaledTime;

            if (term.IsMvsConsole)
                RoomDeviceManager.Instance?.AlertSystem?.AcknowledgeAndClear();

            if (!term.IsBuiltInConnected)
                _ = ConnectJ3270Async(term);

            var fps = FindAnyObjectByType<FirstPersonController>();
            Transform targetScreen = term.ScreenRenderer != null ? term.ScreenRenderer.transform : term.transform;
            fps?.Enter3DTerminalFocus(targetScreen);
            ComputerRoomUiState.Set3DTerminalFocused(true);
        }

        private void ToggleSettings()
        {
            // Never steal F10 while a 3279 terminal screen is open or 3D-focused — F10 must pass through as PF10!
            if (_activeDevice is Terminal3279Unit || _focused3DTerminal != null)
                return;

            if (_showSettings)
            {
                CloseAllPanels();
                return;
            }

            _activeDevice = null;
            _showSettings = true;
            _panelOpenedAt = Time.unscaledTime;
            _actionFeedback = "";
            var current = RoomDeviceManager.Instance != null ? RoomDeviceManager.Instance.Config : new RoomConfig();
            _editConfig = JsonUtility.FromJson<RoomConfig>(JsonUtility.ToJson(current));
            _cachedProfiles = RoomProfileService.ListProfiles(current);
            _pendingDeleteProfileName = "";
            SyncPdfOffsetInputsFromEditConfig();
            _detectedTk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
            if (!string.IsNullOrEmpty(_detectedTk5Dir) && string.IsNullOrWhiteSpace(_editConfig.BundledHerculesDirectory))
                _editConfig.BundledHerculesDirectory = _detectedTk5Dir;
            ComputerRoomUiState.SetPanelOpen(true);
        }

        private void CloseAllPanels()
        {
            if (_showSettings && RoomDeviceManager.Instance?.Config != null)
                RoomAudioMix.ApplyFromConfig(RoomDeviceManager.Instance.Config);
            if (_focused3DTerminal != null)
            {
                _focused3DTerminal = null;
                FindAnyObjectByType<FirstPersonController>()?.Exit3DTerminalFocus();
                ComputerRoomUiState.Set3DTerminalFocused(false);
            }
            _activeDevice = null;
            _showSettings = false;
            CloseBuiltInPdfViewer();
            ComputerRoomUiState.SetPanelOpen(false);
        }

        private void OnDestroy()
        {
            CloseBuiltInPdfViewer();
            _pdfViewer?.Dispose();
            _pdfViewer = null;
        }

        private void OpenPdfInBuiltInViewer(string fullPath)
        {
            if (_pdfViewer == null)
                _pdfViewer = new PdfiumDocumentViewer();
            _pdfZoom = 1.0f;
            _pdfFitToWindow = true;
            _pdfScroll = Vector2.zero;
            _pdfPageInput = "1";
            _pdfViewer.Open(fullPath, _pdfZoom);
        }

        private void CloseBuiltInPdfViewer()
        {
            _pdfViewer?.Close();
        }

        private void DrawBuiltInPdfViewerPane(string pdfPath, string fallbackText)
        {
            GUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));

            // PDF Viewer Toolbar (Prev / Page # / Next / Fit / Zoom - / + / Open Externally)
            GUILayout.BeginHorizontal(_hudBadgeStyle);
            bool loaded = _pdfViewer != null && _pdfViewer.IsLoaded;

            GUI.enabled = loaded && _pdfViewer.CurrentPageIndex > 0;
            if (GUILayout.Button("◀ Prev", GUILayout.Width(64), GUILayout.Height(24)))
            {
                int target = _pdfViewer.CurrentPageIndex - 1;
                if (_pdfViewer.RenderPage(target, _pdfFitToWindow ? 1.15f : _pdfZoom))
                {
                    _pdfPageInput = (_pdfViewer.CurrentPageIndex + 1).ToString();
                    _pdfScroll = Vector2.zero;
                }
            }

            GUI.enabled = loaded;
            GUILayout.Label("Page:", GUILayout.Width(40));
            _pdfPageInput = GUILayout.TextField(_pdfPageInput ?? "1", GUILayout.Width(46));
            GUILayout.Label($"/ {(loaded ? _pdfViewer.PageCount : 0)}", GUILayout.Width(44));
            if (GUILayout.Button("Go", GUILayout.Width(34), GUILayout.Height(24)))
            {
                if (int.TryParse(_pdfPageInput, out int pageOneBased) && pageOneBased >= 1 && pageOneBased <= _pdfViewer.PageCount)
                {
                    if (_pdfViewer.RenderPage(pageOneBased - 1, _pdfFitToWindow ? 1.15f : _pdfZoom))
                        _pdfScroll = Vector2.zero;
                }
                _pdfPageInput = (_pdfViewer.CurrentPageIndex + 1).ToString();
            }

            GUI.enabled = loaded && _pdfViewer.CurrentPageIndex + 1 < _pdfViewer.PageCount;
            if (GUILayout.Button("Next ▶", GUILayout.Width(64), GUILayout.Height(24)))
            {
                int target = _pdfViewer.CurrentPageIndex + 1;
                if (_pdfViewer.RenderPage(target, _pdfFitToWindow ? 1.15f : _pdfZoom))
                {
                    _pdfPageInput = (_pdfViewer.CurrentPageIndex + 1).ToString();
                    _pdfScroll = Vector2.zero;
                }
            }

            GUILayout.Space(8);
            GUI.enabled = loaded;
            GUI.backgroundColor = _pdfFitToWindow ? new Color(0.28f, 0.58f, 0.92f) : Color.white;
            if (GUILayout.Button("Fit", GUILayout.Width(40), GUILayout.Height(24)))
            {
                _pdfFitToWindow = true;
                _pdfZoom = 1.0f;
                _pdfViewer.RenderPage(_pdfViewer.CurrentPageIndex, 1.15f);
            }
            GUI.backgroundColor = Color.white;

            if (GUILayout.Button("-", GUILayout.Width(26), GUILayout.Height(24)))
            {
                _pdfFitToWindow = false;
                _pdfZoom = Mathf.Max(0.5f, _pdfZoom - 0.25f);
                _pdfViewer.RenderPage(_pdfViewer.CurrentPageIndex, _pdfZoom);
            }
            GUILayout.Label(_pdfFitToWindow ? "Fit" : $"{Mathf.RoundToInt(_pdfZoom * 100f)}%", GUILayout.Width(40));
            if (GUILayout.Button("+", GUILayout.Width(26), GUILayout.Height(24)))
            {
                _pdfFitToWindow = false;
                _pdfZoom = Mathf.Min(2.5f, _pdfZoom + 0.25f);
                _pdfViewer.RenderPage(_pdfViewer.CurrentPageIndex, _pdfZoom);
            }

            GUI.enabled = true;
            GUILayout.FlexibleSpace();
            GUI.backgroundColor = new Color(0.22f, 0.72f, 0.35f);
            if (GUILayout.Button("Open Externally", GUILayout.Width(120), GUILayout.Height(24)))
                OpenFileInOsViewer(pdfPath);
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Space(4);

            // Rendered PDF Page Viewport
            if (loaded && _pdfViewer.CurrentPageTexture != null)
            {
                var tex = _pdfViewer.CurrentPageTexture;
                if (_pdfFitToWindow)
                {
                    var pageRect = GUILayoutUtility.GetRect(GUIContent.none, GUIStyle.none, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true), GUILayout.MinHeight(160f));
                    GUI.DrawTexture(pageRect, tex, ScaleMode.ScaleToFit);
                }
                else
                {
                    _pdfScroll = GUILayout.BeginScrollView(_pdfScroll, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                    float drawW = tex.width * 0.72f * _pdfZoom;
                    float drawH = tex.height * 0.72f * _pdfZoom;
                    var imgRect = GUILayoutUtility.GetRect(drawW, drawH, GUILayout.Width(drawW), GUILayout.Height(drawH));
                    GUI.DrawTexture(imgRect, tex, ScaleMode.ScaleToFit);
                    GUILayout.EndScrollView();
                }
            }
            else
            {
                string err = _pdfViewer != null && !string.IsNullOrEmpty(_pdfViewer.LastError)
                    ? $"{_pdfViewer.LastError}\n\n{fallbackText}"
                    : fallbackText;
                _pdfScroll = GUILayout.BeginScrollView(_pdfScroll, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                GUILayout.TextArea(err, _printerMonoStyle, GUILayout.ExpandHeight(true));
                GUILayout.EndScrollView();
            }

            GUILayout.EndVertical();
        }

        private void EnsureStyles()
        {
            if (_stylesReady) return;
            _stylesReady = true;

            _darkBgTex = MakeBorderedTex(new Color(0.06f, 0.09f, 0.14f, 0.90f), new Color(0.26f, 0.52f, 0.72f, 0.65f));
            _panelBgTex = MakeBorderedTex(new Color(0.07f, 0.11f, 0.17f, 0.96f), new Color(0.32f, 0.64f, 0.88f, 0.80f));
            _whiteTex = MakeSolidTex(Color.white);

            _boxStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = _panelBgTex, textColor = Color.white },
                border = new RectOffset(2, 2, 2, 2),
                padding = new RectOffset(14, 14, 12, 12)
            };

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.55f, 0.85f, 1f) }
            };

            _subHeaderStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.85f, 0.92f, 0.98f) }
            };

            // Always prefer our bundled IBM 3270 TTF font so console & printout popups render crisp monospace on Linux and Windows
            _monoFont = Resources.Load<Font>("Fonts/3270-Medium");
            if (_monoFont == null)
                _monoFont = Resources.Load<Font>("Fonts/3270-Regular");
            if (_monoFont == null)
                _monoFont = GUI.skin.font;

            _monoStyle = new GUIStyle(GUI.skin.textArea)
            {
                font = _monoFont,
                fontSize = 13,
                wordWrap = false,
                normal = { textColor = new Color(0.45f, 1f, 0.55f) }
            };

            // Printer output (1403 / 3211 / 3287 ProPrinter XL): bundled IBM Plex Mono sans-serif monospace (OS fallback if absent)
            _printerMonoFont = Resources.Load<Font>("Fonts/ibmplexmono") ?? ResolveInstalledMonospaceSansFont(13) ?? _monoFont;
            _printerMonoStyle = new GUIStyle(GUI.skin.textArea)
            {
                font = _printerMonoFont,
                fontSize = 13,
                wordWrap = false,
                normal = { textColor = new Color(0.45f, 1f, 0.55f) }
            };

            _promptStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                border = new RectOffset(2, 2, 2, 2),
                normal = { background = _darkBgTex, textColor = Color.white }
            };

            _hudBadgeStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft,
                border = new RectOffset(2, 2, 2, 2),
                padding = new RectOffset(10, 10, 6, 6),
                normal = { background = _darkBgTex, textColor = new Color(0.88f, 0.94f, 1f) }
            };
        }

        private static Font ResolveInstalledMonospaceSansFont(int size)
        {
            try
            {
                var installed = Font.GetOSInstalledFontNames();
                if (installed == null || installed.Length == 0)
                    return null;

                string[] preferred =
                {
                    "Consolas",
                    "Cascadia Mono",
                    "DejaVu Sans Mono",
                    "Liberation Mono",
                    "Noto Sans Mono",
                    "Ubuntu Mono",
                    "Menlo",
                    "Lucida Console"
                };

                for (int i = 0; i < preferred.Length; i++)
                {
                    for (int j = 0; j < installed.Length; j++)
                    {
                        if (string.Equals(installed[j], preferred[i], StringComparison.OrdinalIgnoreCase))
                            return Font.CreateDynamicFontFromOSFont(installed[j], size);
                    }
                }
            }
            catch { }
            return null;
        }

        private static Texture2D MakeSolidTex(Color c)
        {
            var tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, c);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeBorderedTex(Color fill, Color border)
        {
            const int s = 16;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    bool isBorder = x == 0 || y == 0 || x == s - 1 || y == s - 1;
                    px[y * s + x] = isBorder ? border : fill;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private void Update()
        {
            if (_activeDevice is OperatorConsoleUnit && _consoleAutoRefresh && !_showSettings)
            {
                _consoleRefreshTimer += Time.unscaledDeltaTime;
                if (_consoleRefreshTimer >= 2.0f)
                {
                    _consoleRefreshTimer = 0f;
                    _ = RefreshConsoleSyslogAsync();
                }
            }
        }

        private void OnGUI()
        {
            EnsureStyles();

            DrawTopHud();

            if (_showFirstRunWizard)
            {
                DrawFirstRunWizard();
                return;
            }

            if (RoomDeviceManager.Instance != null && RoomDeviceManager.Instance.StartupFailed)
            {
                if (!ComputerRoomUiState.IsPanelOpen)
                    ComputerRoomUiState.SetPanelOpen(true);
                DrawStartupFailedModal();
                return;
            }

            if (RoomDeviceManager.Instance != null && RoomDeviceManager.Instance.IsStartingUp)
            {
                DrawStartupProgressModal();
                return;
            }

            if (_showSettings)
            {
                DrawSettingsWindow();
                return;
            }

            if (_focused3DTerminal != null)
            {
                DrawFocused3DTerminalBar(_focused3DTerminal);
                return;
            }

            if (_activeDevice != null)
            {
                DrawDeviceWindow(_activeDevice);
                return;
            }

            DrawReticleAndPrompt();
        }

        private void DrawFocused3DTerminalBar(Terminal3279Unit term)
        {
            if (term.IsBuiltInConnected)
                HandleJ3270KeyboardInput(term);

            GamepadPromptHelper.GetControllerLabels(out _, out string closeBtn, out _, out bool hasPad);
            string focusExitHint = hasPad ? $"Esc / {closeBtn} / Y" : "Esc";
            float barW = Mathf.Min(920f, Screen.width - 36f);
            var barRect = new Rect((Screen.width - barW) * 0.5f, Screen.height - 56f, barW, 42f);

            GUILayout.BeginArea(barRect, _hudBadgeStyle);
            GUILayout.BeginHorizontal();
            string status = term.IsBuiltInConnected
                ? $"3D FOCUS: {term.DisplayName} ({term.FormatActiveConnectionSpec()})  •  Type directly  •  F1-F12=PF1-12 (Shift=PF13-24)"
                : $"3D FOCUS: Connecting {term.DisplayName} ({term.FormatActiveConnectionSpec()})...";
            GUILayout.Label(status);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("2D Window", GUILayout.Width(86), GUILayout.Height(24)))
            {
                var t = term;
                CloseAllPanels();
                HandleDeviceInteracted(t);
            }
            if (GUILayout.Button($"Step Back ({focusExitHint})", GUILayout.Width(hasPad ? 160 : 120), GUILayout.Height(24)))
            {
                CloseAllPanels();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawTopHud()
        {
            GamepadPromptHelper.GetControllerLabels(out string interactBtn, out _, out string menuBtn, out bool hasPad);
            string controlsText = hasPad
                ? $"Move: WASD / L-Stick  •  Look: Mouse / R-Stick  •  Interact: E / {interactBtn}  •  Stations: 1-8 / D-Pad  •  Menu: F10 / {menuBtn}"
                : "Move: WASD  •  Look: Mouse  •  Interact: E  •  Stations: 1-8  •  Menu/Exit: F10";

            var hudRect = new Rect(14, 14, Mathf.Min(820, Screen.width - 28), 52);
            GUILayout.BeginArea(hudRect, _hudBadgeStyle);
            GUILayout.Label($"IBM COMPUTER CENTER  |  {_connectionBanner}");
            GUILayout.Label(controlsText);
            GUILayout.EndArea();

            if (!_showSettings && _activeDevice == null && Cursor.lockState != CursorLockMode.Locked)
            {
                var exitRect = new Rect(Screen.width - 194, 14, 180, 34);
                GUI.backgroundColor = new Color(0.85f, 0.28f, 0.25f);
                string hudExitLabel = hasPad ? "Exit (F12 / View)" : "Exit (F12)";
                if (GUI.Button(exitRect, hudExitLabel))
                    HandleExitPromptRequested();
                GUI.backgroundColor = Color.white;
            }
        }

        private static void ExitSimulationOnly()
        {
            // Intentionally does NOT send any shutdown/quit command to Hercules.
            // Cleanly close all local j3270 client sockets before quitting.
            RoomDeviceManager.Instance?.ShutdownAllSessions();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void DrawReticleBar(float x, float y, float w, float h, Color fill, Color outline)
        {
            GUI.color = outline;
            GUI.DrawTexture(new Rect(x - 1f, y - 1f, w + 2f, h + 2f), _whiteTex);
            GUI.color = fill;
            GUI.DrawTexture(new Rect(x, y, w, h), _whiteTex);
        }

        private void DrawReticleAndPrompt()
        {
            float cx = Mathf.Round(Screen.width * 0.5f);
            float cy = Mathf.Round(Screen.height * 0.5f);
            bool hasTarget = Interaction != null && Interaction.CurrentTarget != null;

            Color fill = hasTarget
                ? new Color(0.25f, 0.95f, 1.0f, 0.98f)
                : new Color(0.96f, 0.98f, 1.0f, 0.92f);
            Color outline = new Color(0f, 0f, 0f, 0.78f);

            float gap = hasTarget ? 6f : 5f;
            float len = hasTarget ? 10f : 8f;
            const float thick = 2f;

            // High-contrast outlined crosshair + center dot (clearly visible on both light & dark cabinets)
            DrawReticleBar(cx - 1f, cy - 1f, 2f, 2f, fill, outline);
            DrawReticleBar(cx - gap - len, cy - thick * 0.5f, len, thick, fill, outline); // Left
            DrawReticleBar(cx + gap,       cy - thick * 0.5f, len, thick, fill, outline); // Right
            DrawReticleBar(cx - thick * 0.5f, cy - gap - len, thick, len, fill, outline); // Top
            DrawReticleBar(cx - thick * 0.5f, cy + gap,       thick, len, fill, outline); // Bottom

            if (hasTarget)
            {
                // Subtle corner highlight brackets when locked onto an interactable device
                const float bOff = 14f;
                const float bLen = 5f;
                DrawReticleBar(cx - bOff, cy - bOff, bLen, 2f, fill, outline);
                DrawReticleBar(cx - bOff, cy - bOff, 2f, bLen, fill, outline);
                DrawReticleBar(cx + bOff - bLen, cy - bOff, bLen, 2f, fill, outline);
                DrawReticleBar(cx + bOff - 2f,   cy - bOff, 2f, bLen, fill, outline);
                DrawReticleBar(cx - bOff, cy + bOff - 2f,   bLen, 2f, fill, outline);
                DrawReticleBar(cx - bOff, cy + bOff - bLen, 2f, bLen, fill, outline);
                DrawReticleBar(cx + bOff - bLen, cy + bOff - 2f,   bLen, 2f, fill, outline);
                DrawReticleBar(cx + bOff - 2f,   cy + bOff - bLen, 2f, bLen, fill, outline);
            }

            GUI.color = Color.white;

            if (hasTarget)
            {
                var t = Interaction.CurrentTarget;
                GamepadPromptHelper.GetControllerLabels(out string interactBtn, out _, out _, out bool hasPad);
                string badge = hasPad ? $"[E / {interactBtn}]" : "[E]";
                string focusHint = (t is Terminal3279Unit)
                    ? (hasPad ? "   •   [T / Y / R-Click] Focus 3D Screen" : "   •   [T / R-Click] Focus 3D Screen")
                    : "";
                var text = $"{badge}  {t.DisplayName}{focusHint}\n{t.StatusSummary}";
                float promptW = (t is Terminal3279Unit) ? 620f : 520f;
                var rect = new Rect(cx - promptW * 0.5f, Screen.height - 96, promptW, 56);
                GUI.Box(rect, text, _promptStyle);
            }
        }

        private void DrawDeviceWindow(BaseDeviceUnit unit)
        {
            const float top = 68f;
            float w = Mathf.Min(940f, Screen.width - 40f);
            float h = Mathf.Min(700f, Screen.height - (top + 14f));
            var rect = new Rect((Screen.width - w) * 0.5f, top, w, h);

            GUILayout.BeginArea(rect, _boxStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label(GetDeviceWindowTitle(unit), _subHeaderStyle);
            GUILayout.FlexibleSpace();
            GamepadPromptHelper.GetControllerLabels(out _, out string closeBtn, out _, out bool hasPad);
            string closeLabel = hasPad ? $"Close (Esc / {closeBtn})" : "Close (Esc)";
            if (GUILayout.Button(closeLabel, GUILayout.Width(hasPad ? 150 : 110), GUILayout.Height(24)))
                CloseAllPanels();
            GUILayout.EndHorizontal();

            GUILayout.Space(4);

            if (unit is MainframeUnit mf)
                DrawMainframeBody(mf);
            else if (unit is OperatorConsoleUnit console)
                DrawConsoleBody(console);
            else if (unit is TapeDriveUnit tape)
                DrawTapeDriveBody(tape);
            else if (unit is CardReaderPunchUnit card)
                DrawCardUnitBody(card);
            else if (unit is Printer1403Unit printer)
                DrawPrinter1403Body(printer);
            else if (unit is DasdUnit dasd)
                DrawDasdBody(dasd);
            else if (unit is TapeLibrary3494Unit tapeLib)
                DrawTapeLibrary3494Body(tapeLib);
            else if (unit is ModernNetworkRackUnit netRack)
                DrawModernNetworkRackBody(netRack);
            else if (unit is OperatorAlertSystem alertSys)
                DrawOperatorAlertBody(alertSys);
            else if (unit is ExitDoorUnit)
                DrawExitDoorBody();
            else if (unit is OperatorRunbookUnit)
                DrawOperatorRunbookBody();
            else if (unit is ManualsBookshelfUnit)
                DrawManualsBookshelfBody();
            else if (unit is Terminal3279Unit term)
                DrawTerminal3279Body(term);

            if (!string.IsNullOrEmpty(_actionFeedback))
            {
                GUILayout.Label($"Status: {_actionFeedback}", _subHeaderStyle);
            }

            GUILayout.EndArea();
        }

        private static string GetDeviceWindowTitle(BaseDeviceUnit unit)
        {
            if (unit is Terminal3279Unit term)
            {
                var luTag = !string.IsNullOrWhiteSpace(term.LuName) ? $"  [LU: {term.LuName}]" : "";
                return $"{term.UnitDisplayName} — CUU {term.CuuAddress}{luTag}  ({term.ResolvedHerculesHost}:{term.ResolvedHerculesPort})";
            }
            if (unit is Printer1403Unit prt && prt.BoundDeviceInfo != null)
            {
                return $"{prt.DisplayName} — {prt.BoundDeviceInfo.AttachedResource}";
            }
            if (unit is TapeDriveUnit tape)
            {
                string mounted = tape.HasTapeMounted ? System.IO.Path.GetFileName(tape.MountedFilePath) : "(Empty)";
                return $"{tape.DisplayName} — Mounted: {mounted}";
            }
            return unit.DisplayName;
        }

        private void DrawMainframeBody(MainframeUnit mf)
        {
            string mfTabLabel = (RoomDeviceManager.Instance != null && RoomDeviceManager.Instance.IsModernZMode)
                ? "IBM zEnterprise Control Panel"
                : "System/370 Control Panel";
            _mainframeTab = GUILayout.Toolbar(_mainframeTab, new[] { mfTabLabel, "Discovered Hercules Device Inventory" });
            GUILayout.Space(8);

            if (_mainframeTab == 0)
            {
                GUILayout.Label($"Era Profile: {(mf.EraProfile != null ? mf.EraProfile.DisplayName : "IBM System/370")}", _subHeaderStyle);
                GUILayout.Label($"Active Architecture Mode: {mf.ActiveArchMode}   |   State: {(mf.IsRunning ? "RUNNING" : "STOPPED")}");
                GUILayout.Label("Note: Modular era profile architecture is ready for adding an IBM Z cabinet option in a future phase.");
                GUILayout.Space(10);

                GUILayout.BeginHorizontal();
                GUILayout.Label("IPL Device CUU:", GUILayout.Width(120));
                _iplAddressInput = GUILayout.TextField(_iplAddressInput, GUILayout.Width(90));
                if (GUILayout.Button("IPL", GUILayout.Width(90)))
                    _ = SendMainframeCmdAsync($"ipl {_iplAddressInput}");
                if (GUILayout.Button("Start CPU", GUILayout.Width(100)))
                {
                    mf.IsRunning = true;
                    _ = SendMainframeCmdAsync("start");
                }
                if (GUILayout.Button("Stop CPU", GUILayout.Width(100)))
                {
                    mf.IsRunning = false;
                    _ = SendMainframeCmdAsync("stop");
                }
                if (GUILayout.Button("Discover & Sync Devices", GUILayout.Width(180)))
                    _ = SyncHerculesNowAsync();
                GUILayout.EndHorizontal();

                var activeOsProf = MainframeOsProfiles.Parse(RoomDeviceManager.Instance?.Config?.MainframeOs);
                bool isVmFamily = activeOsProf.Os == MainframeOsType.Vm370 || activeOsProf.Os == MainframeOsType.Vmsp || activeOsProf.Os == MainframeOsType.Zvm73;
                bool isZos = activeOsProf.Os == MainframeOsType.Zos ||
                             (!isVmFamily && RoomDeviceManager.Instance != null && RoomDeviceManager.Instance.IsModernZMode);

                string osLabel = isZos ? "z/OS" : (isVmFamily ? activeOsProf.DisplayName : "MVS 3.8j TK5");
                string shutdownCmd = isZos ? ".%netv shutsys" : (isVmFamily ? "/shutdown" : "/S SHUTDOWN");
                string shutdownHeader = $"System Shutdown ({osLabel} / Hercules)";
                string shutdownDesc = isZos
                    ? "Gracefully shut down z/OS via NetView SHUTSYS (.%netv shutsys). Monitor the Master Console — a full z/OS shutdown can take 10-15 minutes."
                    : (isVmFamily
                        ? $"Gracefully shut down {activeOsProf.DisplayName} via CP SHUTDOWN (does not close Computer Room)."
                        : "Gracefully shut down MVS 3.8j TK5 via /S SHUTDOWN (does not close Computer Room).");
                string shutdownBtn = $"Shutdown {osLabel}...";
                string shutdownConfirmLabel = $"Confirm Graceful {osLabel} Shutdown ({shutdownCmd})";

                GUILayout.Space(14);
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label(shutdownHeader, _subHeaderStyle);
                if (!_confirmMvsShutdown)
                {
                    GUILayout.Label(shutdownDesc);
                    GUILayout.Space(4);
                    GUI.backgroundColor = new Color(0.85f, 0.32f, 0.25f);
                    if (GUILayout.Button(shutdownBtn, GUILayout.Width(210), GUILayout.Height(30)))
                        _confirmMvsShutdown = true;
                    GUI.backgroundColor = Color.white;
                }
                else
                {
                    GUILayout.Label($"Are you sure you want to shut down the running Hercules / {activeOsProf.DisplayName} instance?");
                    GUILayout.Space(4);
                    GUILayout.BeginHorizontal();
                    GUI.backgroundColor = new Color(0.88f, 0.26f, 0.22f);
                    if (GUILayout.Button(shutdownConfirmLabel, GUILayout.Height(30)))
                    {
                        _confirmMvsShutdown = false;
                        _actionFeedback = isZos
                            ? $"Sent z/OS shutdown ({shutdownCmd}). Please monitor the Master Console — z/OS shutdown can take 10-15 minutes."
                            : $"Initiated graceful {osLabel} shutdown ({shutdownCmd})...";
                        _ = SendMainframeCmdAsync(shutdownCmd);
                    }
                    GUI.backgroundColor = new Color(0.70f, 0.22f, 0.22f);
                    if (GUILayout.Button("Immediate Exit (exit)", GUILayout.Width(155), GUILayout.Height(30)))
                    {
                        _confirmMvsShutdown = false;
                        _actionFeedback = "Sent immediate 'exit' command to Hercules.";
                        _ = SendMainframeCmdAsync("exit");
                    }
                    GUI.backgroundColor = Color.white;
                    if (GUILayout.Button("Cancel", GUILayout.Width(90), GUILayout.Height(30)))
                        _confirmMvsShutdown = false;
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndVertical();
            }
            else
            {
                var snap = RoomDeviceManager.Instance?.LatestSnapshot;
                GUILayout.BeginHorizontal();
                GUILayout.Label("Filter CUU / Type:", GUILayout.Width(120));
                _inventoryFilter = GUILayout.TextField(_inventoryFilter, GUILayout.Width(220));
                if (GUILayout.Button("Refresh from Hercules", GUILayout.Width(160)))
                    _ = SyncHerculesNowAsync();
                GUILayout.EndHorizontal();

                GUILayout.Space(6);
                _inventoryScroll = GUILayout.BeginScrollView(_inventoryScroll, GUILayout.ExpandHeight(true));
                if (snap == null || snap.Devices.Count == 0)
                {
                    GUILayout.Label("No devices discovered yet.");
                }
                else
                {
                    foreach (var d in snap.Devices)
                    {
                        if (!string.IsNullOrWhiteSpace(_inventoryFilter))
                        {
                            var f = _inventoryFilter.Trim();
                            if (d.CuuAddress.IndexOf(f, StringComparison.OrdinalIgnoreCase) < 0 &&
                                d.DeviceType.IndexOf(f, StringComparison.OrdinalIgnoreCase) < 0 &&
                                d.Category.ToString().IndexOf(f, StringComparison.OrdinalIgnoreCase) < 0 &&
                                d.AttachedResource.IndexOf(f, StringComparison.OrdinalIgnoreCase) < 0)
                                continue;
                        }

                        var extra = d.IsSockDev ? $" [sockdev:{d.SockDevPort} {d.CardEncodingMode}]" : "";
                        var note = string.IsNullOrEmpty(d.StatusNote) ? "" : $" {d.StatusNote}";
                        GUILayout.Label($"{d.CuuAddress}  |  {d.DeviceType,-7}  |  {d.Category,-12}  |  {d.AttachedResource}{extra}{note}");
                    }
                }
                GUILayout.EndScrollView();
            }
        }

        private void DrawConsoleBody(OperatorConsoleUnit console)
        {
            if (console.BoundConsoles != null && console.BoundConsoles.Count > 0)
            {
                var summary = "Configured Consoles: ";
                for (int i = 0; i < console.BoundConsoles.Count; i++)
                {
                    var c = console.BoundConsoles[i];
                    summary += $"{c.CuuAddress} ({c.DeviceType})";
                    if (i < console.BoundConsoles.Count - 1) summary += "  |  ";
                }
                GUILayout.Label(summary, _subHeaderStyle);
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Refresh Syslog", GUILayout.Width(115)))
                _ = RefreshConsoleSyslogAsync(scrollToBottom: true);
            _consoleAutoRefresh = GUILayout.Toggle(_consoleAutoRefresh, " Live Auto-Refresh (2s)", GUILayout.Width(165));
            if (GUILayout.Button("devlist", GUILayout.Width(68)))
                _ = SendConsoleCmdAsync("devlist");
            if (GUILayout.Button("/d a,l", GUILayout.Width(64)))
                _ = SendConsoleCmdAsync("/d a,l");
            if (GUILayout.Button("/d u,tape", GUILayout.Width(80)))
                _ = SendConsoleCmdAsync("/d u,tape");
            if (GUILayout.Button("Vary 010 Con", GUILayout.Width(100)))
                _ = VaryConsoleAndSendEnterAsync();
            if (GUILayout.Button("archmode", GUILayout.Width(82)))
                _ = SendConsoleCmdAsync("archmode");
            if (GUILayout.Button("cpu", GUILayout.Width(48)))
                _ = SendConsoleCmdAsync("cpu");
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            if (_scrollConsoleToBottom)
            {
                _consoleScroll.y = 1e7f;
                if (Event.current.type == EventType.Repaint)
                    _scrollConsoleToBottom = false;
            }
            _consoleScroll = GUILayout.BeginScrollView(_consoleScroll, GUILayout.ExpandHeight(true));
            GUILayout.TextArea(_consoleLog, _monoStyle, GUILayout.ExpandHeight(true));
            GUILayout.EndScrollView();

            GUILayout.Space(6);
            bool submitOnEnter = Event.current.type == EventType.KeyDown &&
                                 (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter) &&
                                 GUI.GetNameOfFocusedControl() == "HerculesConsoleCmdInput";

            GUILayout.BeginHorizontal();
            GUILayout.Label("Hercules Cmd:", GUILayout.Width(96));
            GUI.SetNextControlName("HerculesConsoleCmdInput");
            _consoleCmdInput = GUILayout.TextField(_consoleCmdInput);

            if (GUILayout.Button("▲", GUILayout.Width(28)) && _consoleHistory.Count > 0)
            {
                _consoleHistoryIdx = _consoleHistoryIdx <= 0 ? _consoleHistory.Count - 1 : _consoleHistoryIdx - 1;
                _consoleCmdInput = _consoleHistory[_consoleHistoryIdx];
            }
            if (GUILayout.Button("▼", GUILayout.Width(28)) && _consoleHistory.Count > 0)
            {
                _consoleHistoryIdx = (_consoleHistoryIdx + 1) % _consoleHistory.Count;
                _consoleCmdInput = _consoleHistory[_consoleHistoryIdx];
            }

            if ((GUILayout.Button("Send", GUILayout.Width(85)) || submitOnEnter) && !string.IsNullOrWhiteSpace(_consoleCmdInput))
            {
                var cmd = _consoleCmdInput.Trim();
                _consoleHistory.Add(cmd);
                _consoleHistoryIdx = _consoleHistory.Count;
                _consoleCmdInput = "";
                _ = SendConsoleCmdAsync(cmd);
            }
            GUILayout.EndHorizontal();
            GUILayout.Label("Tip: Prefix MVS operator commands with '/' (e.g., /d a,l or /d t) when using 3215-C syscons.");
        }

        // In-room Flashback HTTP spool browser state (for sockdev printers)
        private List<FlashbackSpoolEntry> _flashbackEntries = new List<FlashbackSpoolEntry>();
        private string _flashbackCurrentUrl = "";
        private string _flashbackRootUrl = "";
        private string _flashbackStatusMsg = "";
        private string _flashbackSelectedPdfLocalPath = "";
        private int _flashbackSelectedIdx = -1;
        private bool _flashbackLoading;

        private async System.Threading.Tasks.Task LoadFlashbackListingAsync(string url, bool isRoot = false)
        {
            if (isRoot)
                _flashbackRootUrl = url;
            _flashbackCurrentUrl = url;
            _flashbackLoading = true;
            _flashbackStatusMsg = $"Loading {url}...";
            _flashbackSelectedIdx = -1;
            var (entries, err) = await FlashbackSpoolClient.FetchListingAsync(url);
            _flashbackLoading = false;
            if (!string.IsNullOrEmpty(err))
            {
                _flashbackEntries.Clear();
                _flashbackStatusMsg = err;
            }
            else
            {
                _flashbackEntries = entries;
                _flashbackStatusMsg = $"{entries.Count} item(s)";
            }
        }

        private async System.Threading.Tasks.Task OpenFlashbackPdfAsync(FlashbackSpoolEntry entry)
        {
            _flashbackStatusMsg = $"Downloading {entry.Name}...";
            var (localPath, err) = await FlashbackSpoolClient.DownloadPdfToCacheAsync(entry.Url, entry.Name);
            if (!string.IsNullOrEmpty(err))
            {
                _flashbackStatusMsg = err;
                _actionFeedback = err;
                return;
            }
            _flashbackSelectedPdfLocalPath = localPath;
            _flashbackStatusMsg = $"Viewing {entry.Name}";
            OpenPdfInBuiltInViewer(localPath);
        }

        private void DrawPrinter1403Body(Printer1403Unit printer)
        {
            if (printer.IsClusterPrinter3287)
            {
                DrawClusterPrinter3287Body(printer);
                return;
            }

            var cfg = RoomDeviceManager.Instance?.Config;
            var flashbackUrl = cfg != null ? cfg.FlashbackPrinterUrl : "";

            // 1. SockDev printer handling
            if (printer.IsSockDevPrinter)
            {
                int port = printer.BoundDeviceInfo != null ? printer.BoundDeviceInfo.SockDevPort : 0;
                string portLabel = port > 0 ? $"TCP port {port}" : "sockdev";

                // 1a. Flashback Web URL configured -> full in-room Flashback Spool Browser + built-in PDFium viewer!
                if (!string.IsNullOrWhiteSpace(flashbackUrl))
                {
                    if (!_flashbackLoading && !string.Equals(_flashbackRootUrl, flashbackUrl, StringComparison.OrdinalIgnoreCase))
                        _ = LoadFlashbackListingAsync(flashbackUrl, isRoot: true);

                    GUILayout.BeginHorizontal();
                    if (!string.Equals(_flashbackCurrentUrl, _flashbackRootUrl, StringComparison.OrdinalIgnoreCase) &&
                        GUILayout.Button("← Users", GUILayout.Width(80), GUILayout.Height(24)))
                    {
                        _ = LoadFlashbackListingAsync(_flashbackRootUrl, isRoot: true);
                    }
                    if (GUILayout.Button("Refresh Flashback", GUILayout.Width(135), GUILayout.Height(24)))
                        _ = LoadFlashbackListingAsync(string.IsNullOrEmpty(_flashbackCurrentUrl) ? flashbackUrl : _flashbackCurrentUrl);
                    if (GUILayout.Button("Open in Browser", GUILayout.Width(125), GUILayout.Height(24)))
                        Application.OpenURL(string.IsNullOrEmpty(_flashbackCurrentUrl) ? flashbackUrl : _flashbackCurrentUrl);
                    GUILayout.FlexibleSpace();
                    GUILayout.Label($"Flashback ({portLabel}) • {_flashbackStatusMsg}");
                    GUILayout.EndHorizontal();

                    GUILayout.Space(4);
                    GUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
                    _printerListScroll = GUILayout.BeginScrollView(_printerListScroll, GUILayout.Width(285));
                    if (_flashbackLoading)
                    {
                        GUILayout.Label("Loading Flashback spool...");
                    }
                    else if (_flashbackEntries.Count == 0)
                    {
                        GUILayout.Label("(no folders or PDFs found)");
                    }
                    else
                    {
                        for (int i = 0; i < _flashbackEntries.Count; i++)
                        {
                            var entry = _flashbackEntries[i];
                            string prefix = entry.IsFolder ? "[DIR] " : (i == _flashbackSelectedIdx ? "▶ " : "  ");
                            string label = string.IsNullOrEmpty(entry.Meta) ? $"{prefix}{entry.Name}" : $"{prefix}{entry.Name}\n   {entry.Meta}";
                            if (GUILayout.Button(label, GUI.skin.label))
                            {
                                if (entry.IsFolder)
                                {
                                    _ = LoadFlashbackListingAsync(entry.Url, isRoot: false);
                                }
                                else
                                {
                                    _flashbackSelectedIdx = i;
                                    _ = OpenFlashbackPdfAsync(entry);
                                }
                            }
                        }
                    }
                    GUILayout.EndScrollView();

                    if (!string.IsNullOrEmpty(_flashbackSelectedPdfLocalPath) && File.Exists(_flashbackSelectedPdfLocalPath))
                    {
                        DrawBuiltInPdfViewerPane(_flashbackSelectedPdfLocalPath, "Select a PDF from the Flashback list on the left.");
                    }
                    else
                    {
                        GUILayout.BeginVertical(GUI.skin.box, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                        GUILayout.Label("Flashback Spool Management (In-Room PDF Viewer)", _subHeaderStyle);
                        GUILayout.Space(6);
                        GUILayout.Label("Select a user folder on the left, then click any PDF job to view it right here inside Computer Room.");
                        GUILayout.EndVertical();
                    }
                    GUILayout.EndHorizontal();
                    return;
                }

                // 1b. No Flashback URL: either an external client owns sockdev, or Computer Room can connect directly!
                bool externalClientConnected = !printer.IsBuiltInSockDevConnected &&
                    printer.BoundDeviceInfo != null && printer.BoundDeviceInfo.IsOpen;

                GUILayout.BeginVertical(_hudBadgeStyle);
                GUILayout.Label($"Hercules SockDev Printer ({portLabel})", _subHeaderStyle);
                if (externalClientConnected)
                {
                    GUILayout.Label("An external sockdev spooler (e.g. virtual1403, Flashback, etc.) is connected to this port. Showing printouts from your configured Printer Output / PDF folder below (local or NFS/SMB share), or set a Flashback Web URL in F10 Settings.");
                }
                else
                {
                    GUILayout.Label($"Built-In SockDev Receiver: {printer.SockDevStatusText}");
                    GUILayout.BeginHorizontal();
                    if (!printer.IsBuiltInSockDevConnected)
                    {
                        GUI.backgroundColor = new Color(0.22f, 0.72f, 0.35f);
                        if (GUILayout.Button($"Connect Built-In SockDev ({portLabel})", GUILayout.Width(260), GUILayout.Height(28)))
                            _ = printer.ConnectBuiltInSockDevAsync();
                        GUI.backgroundColor = Color.white;
                    }
                    else
                    {
                        GUI.backgroundColor = new Color(0.78f, 0.28f, 0.25f);
                        if (GUILayout.Button("Disconnect SockDev", GUILayout.Width(170), GUILayout.Height(28)))
                            printer.DisconnectBuiltInSockDev();
                        GUI.backgroundColor = Color.white;
                    }
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndVertical();
                GUILayout.Space(4);
            }

            // Flashback External PDF Printer Web Portal (only show row if configured)
            if (!string.IsNullOrWhiteSpace(flashbackUrl))
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label($"Flashback Web Printer: {flashbackUrl}");
                if (GUILayout.Button("Open Flashback PDF Portal", GUILayout.Width(195), GUILayout.Height(24)))
                {
                    Application.OpenURL(flashbackUrl);
                    _actionFeedback = $"Opened Flashback printer portal: {flashbackUrl}";
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Refresh Local Printouts", GUILayout.Width(165)))
                RefreshPrintoutList(printer);
            if (GUILayout.Button("Reload Selected Tail", GUILayout.Width(155)) && _selectedPrintoutIdx >= 0 && _selectedPrintoutIdx < _printoutFiles.Count)
                LoadSelectedPrintout(_printoutFiles[_selectedPrintoutIdx]);
            if (_selectedPrintoutIdx >= 0 && _selectedPrintoutIdx < _printoutFiles.Count &&
                _printoutFiles[_selectedPrintoutIdx].FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                GUI.backgroundColor = new Color(0.22f, 0.72f, 0.35f);
                if (GUILayout.Button("Open PDF in Viewer", GUILayout.Width(155)))
                {
                    OpenFileInOsViewer(_printoutFiles[_selectedPrintoutIdx].FullPath);
                }
                GUI.backgroundColor = Color.white;
            }
            GUILayout.FlexibleSpace();
            GUILayout.Label($"Dir: {cfg?.PrinterOutputDirectory}");
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            GUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
            _printerListScroll = GUILayout.BeginScrollView(_printerListScroll, GUILayout.Width(270));
            if (_printoutFiles.Count == 0)
            {
                bool remoteNoLocalDir = cfg != null && cfg.IsRemoteProfile &&
                    (string.IsNullOrWhiteSpace(cfg.PrinterOutputDirectory) || !Directory.Exists(cfg.PrinterOutputDirectory));
                GUILayout.Label(remoteNoLocalDir
                    ? "Spool files are on the remote Hercules host and not locally accessible.\n\nPoint Printer Output Dir (F10) to a shared folder, or use a sockdev / Flashback printer to view output in-room."
                    : "(no local printout files found)");
            }
            else
            {
                for (int i = 0; i < _printoutFiles.Count; i++)
                {
                    var f = _printoutFiles[i];
                    var label = $"{(i == _selectedPrintoutIdx ? "▶ " : "  ")}{f.FileName} ({f.SizeBytes:N0} B)";
                    if (GUILayout.Button(label, GUI.skin.label))
                    {
                        float now = Time.unscaledTime;
                        bool isDoubleClick = (i == _lastPrintoutClickIdx) && (now - _lastPrintoutClickTime <= 0.42f);
                        _lastPrintoutClickIdx = i;
                        _lastPrintoutClickTime = now;

                        _selectedPrintoutIdx = i;
                        LoadSelectedPrintout(f);

                        if (isDoubleClick && f.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                            OpenFileInOsViewer(f.FullPath);
                    }
                }
            }
            GUILayout.EndScrollView();

            bool selectedIsPdf = _selectedPrintoutIdx >= 0 && _selectedPrintoutIdx < _printoutFiles.Count &&
                                 _printoutFiles[_selectedPrintoutIdx].FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase);
            if (selectedIsPdf)
            {
                DrawBuiltInPdfViewerPane(_printoutFiles[_selectedPrintoutIdx].FullPath, _printoutText);
            }
            else
            {
                if (_scrollPrinterToBottom)
                {
                    _printerTextScroll.y = 1e7f;
                    if (Event.current.type == EventType.Repaint)
                        _scrollPrinterToBottom = false;
                }
                _printerTextScroll = GUILayout.BeginScrollView(_printerTextScroll, GUILayout.ExpandWidth(true));
                GUILayout.TextArea(_printoutText, _printerMonoStyle, GUILayout.ExpandHeight(true));
                GUILayout.EndScrollView();
            }
            GUILayout.EndHorizontal();
        }

        private void DrawClusterPrinter3287Body(Printer1403Unit printer)
        {
            string lu = printer.Resolve3287LuName();
            string host = RoomDeviceManager.Instance?.Config?.GetHerculesHost() ?? "127.0.0.1";
            int port = (RoomDeviceManager.Instance?.LatestSnapshot != null && RoomDeviceManager.Instance.LatestSnapshot.Tn3270Port > 0)
                ? RoomDeviceManager.Instance.LatestSnapshot.Tn3270Port
                : (RoomDeviceManager.Instance?.Config?.Tn3270Port ?? 3270);

            GUILayout.BeginHorizontal();
            GUI.backgroundColor = printer.Is3287Connected ? new Color(0.22f, 0.72f, 0.35f) : new Color(0.28f, 0.55f, 0.85f);
            if (GUILayout.Button(printer.Is3287Connected ? $"Reconnect LU {lu}" : $"Connect LU {lu}", GUILayout.Width(145)))
            {
                printer.DisconnectBuiltIn3287();
                _ = printer.ConnectBuiltIn3287Async();
                _actionFeedback = $"Connecting IBM 3287 (LU {lu}) to {host}:{port}...";
            }
            GUI.backgroundColor = Color.white;
            if (printer.Is3287Connected && GUILayout.Button("Disconnect", GUILayout.Width(95)))
            {
                printer.DisconnectBuiltIn3287();
                _actionFeedback = $"Disconnected IBM 3287 (LU {lu}).";
            }
            if (GUILayout.Button("Clear Paper", GUILayout.Width(95)))
            {
                printer.Clear3287Buffer();
                _actionFeedback = "Cleared 3287 print buffer.";
            }
            if (GUILayout.Button("Save .txt", GUILayout.Width(80)))
            {
                _actionFeedback = printer.Save3287BufferToDisk();
            }
            GUI.backgroundColor = new Color(0.24f, 0.56f, 0.86f);
            if (GUILayout.Button("Save PDF", GUILayout.Width(85)))
            {
                _actionFeedback = printer.Save3287BufferAsPdf(out _);
            }
            GUI.backgroundColor = Color.white;
            if (!string.IsNullOrEmpty(printer.LastGeneratedPdfPath) && File.Exists(printer.LastGeneratedPdfPath))
            {
                GUI.backgroundColor = new Color(0.22f, 0.72f, 0.35f);
                if (GUILayout.Button("Open Last PDF", GUILayout.Width(115)))
                {
                    OpenFileInOsViewer(printer.LastGeneratedPdfPath);
                }
                GUI.backgroundColor = Color.white;
            }
            GUILayout.FlexibleSpace();
            GUILayout.Label($"TN3270E {host}:{port} • LU {lu} • {(printer.Is3287Connected ? "LIVE" : "Offline")} • {printer.Total3287LinesReceived} lines");
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            _printerTextScroll = GUILayout.BeginScrollView(_printerTextScroll, GUILayout.ExpandHeight(true));
            GUILayout.TextArea(printer.Get3287LiveBufferText(), _printerMonoStyle, GUILayout.ExpandHeight(true));
            GUILayout.EndScrollView();
        }

        private void LoadSelectedPrintout(PrintoutFileInfo file)
        {
            if (file.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                _printoutText = $"[PDF Printout Selected]\n\nFile: {file.FullPath}\nSize: {file.SizeBytes:N0} bytes\n\nDouble-click the filename or click 'Open Externally' to open in your system PDF app.";
                _printerTextScroll = Vector2.zero;
                _scrollPrinterToBottom = false;
                OpenPdfInBuiltInViewer(file.FullPath);
            }
            else
            {
                CloseBuiltInPdfViewer();
                _printoutText = RoomDeviceManager.Instance.PrinterService.ReadTail(file.FullPath, 140);
                _scrollPrinterToBottom = true;
            }
        }

        // On-the-fly Tape Creation (Local pure-C# AWS or Remote Hercules `sh hetinit`) — works on 3420 & 3494
        private bool _showCreateTapePanel;
        private bool _tapeUseRemoteHetinit;
        private bool _tapeUnlabeledNl;
        private bool _tapeDisableCompression; // hetinit -d
        private string _tapeNewVolser = "TAPE01";
        private string _tapeNewOwner = "HERCULES";
        private string _tapeNewFileName = "TAPE01.aws";
        private bool _tapeAutoMountAfterCreate = true;
        private bool _tapeCreateInProgress;

        private void DrawTapeDriveBody(TapeDriveUnit tape)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Refresh Tape Directory", GUILayout.Width(160)))
                RefreshTapeList();
            if (GUILayout.Button("Mount Selected", GUILayout.Width(125)) && _selectedTapeIndex >= 0 && _selectedTapeIndex < _tapeFiles.Count)
                _ = MountSelectedTapeAsync(tape, _tapeFiles[_selectedTapeIndex]);
            if (GUILayout.Button("Dismount", GUILayout.Width(90)))
                _ = DismountTapeAsync(tape);

            GUI.backgroundColor = _showCreateTapePanel ? new Color(0.24f, 0.56f, 0.86f) : new Color(0.22f, 0.68f, 0.36f);
            if (GUILayout.Button(_showCreateTapePanel ? "Hide Create Tape" : "+ Create New Tape...", GUILayout.Width(165)))
            {
                _showCreateTapePanel = !_showCreateTapePanel;
                if (_showCreateTapePanel)
                    _tapeUseRemoteHetinit = RoomDeviceManager.Instance?.Config?.IsRemoteProfile ?? false;
            }
            GUI.backgroundColor = Color.white;

            GUILayout.FlexibleSpace();
            GUILayout.Label($"Dir: {RoomDeviceManager.Instance?.Config.TapeDirectory}");
            GUILayout.EndHorizontal();

            if (_showCreateTapePanel)
            {
                GUILayout.Space(6);
                DrawCreateTapePanel(tape.CuuAddress, library3494: null);
            }

            GUILayout.Space(4);
            _tapeScroll = GUILayout.BeginScrollView(_tapeScroll, GUILayout.ExpandHeight(true));
            if (_tapeFiles.Count == 0)
            {
                GUILayout.Label("No .aws or .het tape files found in configured Tape Directory.");
            }
            else
            {
                for (int i = 0; i < _tapeFiles.Count; i++)
                {
                    var f = _tapeFiles[i];
                    var vol = string.IsNullOrEmpty(f.VolumeLabel) ? "" : $"  [VOL1: {f.VolumeLabel}]";
                    var label = $"{(i == _selectedTapeIndex ? "▶ " : "   ")}{f.FileName}  ({f.Format}, {f.SizeBytes:N0} bytes){vol}";
                    if (GUILayout.Button(label, GUI.skin.label))
                        _selectedTapeIndex = i;
                }
            }
            GUILayout.EndScrollView();
        }

        private void DrawCreateTapePanel(string targetCuu, TapeLibrary3494Unit library3494)
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("Create New Tape Cartridge / Reel On-The-Fly", _subHeaderStyle);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Creation Mode:", GUILayout.Width(115));
            GUI.backgroundColor = !_tapeUseRemoteHetinit ? new Color(0.24f, 0.56f, 0.86f) : Color.white;
            if (GUILayout.Button("Local (.aws — built-in, no SHCMDOPT)", GUILayout.Height(22)))
            {
                _tapeUseRemoteHetinit = false;
                if (_tapeNewFileName.EndsWith(".het", StringComparison.OrdinalIgnoreCase))
                    _tapeNewFileName = Path.ChangeExtension(_tapeNewFileName, ".aws");
            }
            GUI.backgroundColor = _tapeUseRemoteHetinit ? new Color(0.24f, 0.56f, 0.86f) : Color.white;
            if (GUILayout.Button("Remote Host (sh hetinit)", GUILayout.Height(22)))
            {
                _tapeUseRemoteHetinit = true;
                if (!_tapeNewFileName.Contains("/") && !_tapeNewFileName.Contains("\\"))
                    _tapeNewFileName = $"tapes/{_tapeNewFileName}";
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            string prevVol = _tapeNewVolser;
            GUILayout.Label("VOLSER (1-6):", GUILayout.Width(95));
            GUI.enabled = !_tapeUnlabeledNl;
            _tapeNewVolser = GUILayout.TextField(_tapeNewVolser ?? "", 6, GUILayout.Width(90)).ToUpperInvariant();
            GUILayout.Space(8);
            GUILayout.Label("Owner:", GUILayout.Width(50));
            _tapeNewOwner = GUILayout.TextField(_tapeNewOwner ?? "", 10, GUILayout.Width(105)).ToUpperInvariant();
            GUI.enabled = true;
            if (!_tapeUnlabeledNl && prevVol != _tapeNewVolser && !string.IsNullOrEmpty(_tapeNewVolser))
            {
                string ext = (_tapeUseRemoteHetinit && !_tapeDisableCompression) ? ".het" : ".aws";
                _tapeNewFileName = _tapeUseRemoteHetinit ? $"tapes/{_tapeNewVolser}{ext}" : $"{_tapeNewVolser}{ext}";
            }
            GUILayout.EndHorizontal();

            _tapeNewFileName = LabeledField(_tapeUseRemoteHetinit ? "Host Output Path:" : "Tape Filename:", _tapeNewFileName);

            GUILayout.BeginHorizontal();
            _tapeUnlabeledNl = GUILayout.Toggle(_tapeUnlabeledNl, " Unlabeled / NL (-n)", GUILayout.Width(155));
            if (_tapeUseRemoteHetinit)
                _tapeDisableCompression = GUILayout.Toggle(_tapeDisableCompression, " Uncompressed (-d)", GUILayout.Width(160));
            _tapeAutoMountAfterCreate = GUILayout.Toggle(_tapeAutoMountAfterCreate, $" Auto-Mount on {targetCuu}", GUILayout.Width(185));
            GUILayout.EndHorizontal();

            if (_tapeUseRemoteHetinit)
            {
                string preview = BuildHetinitCommand();
                GUILayout.Label($"Command: {preview}", _printerMonoStyle);
            }

            GUILayout.Space(4);
            GUI.enabled = !_tapeCreateInProgress;
            GUI.backgroundColor = new Color(0.22f, 0.70f, 0.36f);
            string createBtnLabel = _tapeCreateInProgress
                ? "Creating Tape..."
                : (_tapeAutoMountAfterCreate ? $"Create & Mount on {targetCuu}" : "Create Tape File");
            if (GUILayout.Button(createBtnLabel, GUILayout.Width(220), GUILayout.Height(26)))
                _ = ExecuteCreateTapeAsync(targetCuu, library3494);
            GUI.backgroundColor = Color.white;
            GUI.enabled = true;
            GUILayout.EndVertical();
        }

        private string BuildHetinitCommand()
        {
            string file = (_tapeNewFileName ?? "TAPE01.het").Trim();
            if (string.IsNullOrEmpty(file)) file = "TAPE01.het";
            string quoted = file.Contains(" ") ? $"\"{file}\"" : file;
            var sb = new System.Text.StringBuilder("sh hetinit");
            if (_tapeDisableCompression) sb.Append(" -d");
            sb.Append(_tapeUnlabeledNl ? " -n" : " -i");
            sb.Append(' ').Append(quoted);
            if (!_tapeUnlabeledNl)
            {
                string vol = (_tapeNewVolser ?? "TAPE01").Trim().ToUpperInvariant();
                if (!string.IsNullOrEmpty(vol))
                {
                    sb.Append(' ').Append(vol);
                    string own = (_tapeNewOwner ?? "").Trim().ToUpperInvariant();
                    if (!string.IsNullOrEmpty(own))
                        sb.Append(' ').Append(own);
                }
            }
            return sb.ToString();
        }

        private async System.Threading.Tasks.Task ExecuteCreateTapeAsync(string targetCuu, TapeLibrary3494Unit library3494)
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null) return;

            _tapeCreateInProgress = true;
            try
            {
                if (_tapeUseRemoteHetinit)
                {
                    if (mgr.Client == null || mgr.Client.IsSimulated)
                    {
                        _actionFeedback = "Connect to a live Hercules instance to run remote 'sh hetinit'.";
                        return;
                    }
                    string cmd = BuildHetinitCommand();
                    _actionFeedback = $"Running {cmd}...";
                    var res = await mgr.Client.SendCommandAsync(cmd);
                    if (!res.Success)
                    {
                        _actionFeedback = $"hetinit failed: {res.ErrorMessage}";
                        return;
                    }
                    string outText = res.Output ?? "";
                    if (outText.IndexOf("SHCMDOPT", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        outText.IndexOf("HHC01602E", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        outText.IndexOf("disabled", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _actionFeedback = "Hercules blocked 'sh hetinit' (SHCMDOPT is disabled). Add 'SHCMDOPT ENABLE' to hercules.cnf.";
                        return;
                    }

                    string remoteFile = (_tapeNewFileName ?? "").Trim();
                    if (_tapeAutoMountAfterCreate && !string.IsNullOrWhiteSpace(targetCuu))
                    {
                        if (library3494 != null)
                            _actionFeedback = await library3494.MountCartridgeAsync(targetCuu, remoteFile);
                        else
                        {
                            var mRes = await mgr.TapeService.MountTapeAsync(mgr.Client, targetCuu, remoteFile);
                            _actionFeedback = mRes.Success ? $"Created & mounted {remoteFile} on {targetCuu}." : $"Created, but mount failed: {mRes.ErrorMessage}";
                            _ = SyncHerculesNowAsync();
                        }
                    }
                    else
                    {
                        _actionFeedback = $"Created remote tape {remoteFile} via hetinit.";
                    }
                }
                else
                {
                    string tapeDir = mgr.Config?.TapeDirectory;
                    if (string.IsNullOrWhiteSpace(tapeDir))
                        tapeDir = Path.Combine(RoomConfigService.ProfileDirectory, "ExternalData", "Tapes");

                    string fname = Path.GetFileName((_tapeNewFileName ?? "TAPE01.aws").Trim());
                    if (string.IsNullOrWhiteSpace(fname)) fname = "TAPE01.aws";
                    if (!fname.EndsWith(".aws", StringComparison.OrdinalIgnoreCase) && !fname.EndsWith(".het", StringComparison.OrdinalIgnoreCase))
                        fname += ".aws";
                    string fullPath = Path.Combine(tapeDir, fname);

                    if (!TapeLibraryService.CreateLocalAwsTape(fullPath, _tapeNewVolser, _tapeNewOwner, _tapeUnlabeledNl, out string err))
                    {
                        _actionFeedback = $"Failed to create local tape: {err}";
                        return;
                    }

                    RefreshTapeList();
                    if (_tapeAutoMountAfterCreate && !string.IsNullOrWhiteSpace(targetCuu) && mgr.Client != null)
                    {
                        if (library3494 != null)
                            _actionFeedback = await library3494.MountCartridgeAsync(targetCuu, fullPath);
                        else
                        {
                            var mRes = await mgr.TapeService.MountTapeAsync(mgr.Client, targetCuu, fullPath);
                            _actionFeedback = mRes.Success ? $"Created & mounted {fname} on {targetCuu}." : $"Created {fname}, but mount failed: {mRes.ErrorMessage}";
                            _ = SyncHerculesNowAsync();
                        }
                    }
                    else
                    {
                        _actionFeedback = $"Created local tape {fullPath}";
                    }
                }
            }
            finally
            {
                _tapeCreateInProgress = false;
            }
        }

        private void DrawCardUnitBody(CardReaderPunchUnit card)
        {
            _cardTab = GUILayout.Toolbar(_cardTab, new[] { "Card Reader (Submit Deck)", "Card Punch (Inspect Output)" });
            GUILayout.Space(6);

            if (_cardTab == 0)
            {
                if (card.BoundReaders.Count > 0)
                {
                    var readerNames = new string[card.BoundReaders.Count];
                    for (int i = 0; i < card.BoundReaders.Count; i++)
                    {
                        var r = card.BoundReaders[i];
                        readerNames[i] = r.IsSockDev
                            ? $"{r.CuuAddress} ({r.DeviceType} sockdev:{r.SockDevPort} {r.CardEncodingMode})"
                            : $"{r.CuuAddress} ({r.DeviceType} file)";
                    }
                    _selectedHerculesReaderIdx = Mathf.Clamp(_selectedHerculesReaderIdx, 0, readerNames.Length - 1);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Target Reader:", GUILayout.Width(100));
                    _selectedHerculesReaderIdx = GUILayout.SelectionGrid(_selectedHerculesReaderIdx, readerNames, Mathf.Min(3, readerNames.Length));
                    GUILayout.EndHorizontal();
                }

                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Refresh Decks", GUILayout.Width(120)))
                    RefreshCardLists();
                _cardForceEbcdic = GUILayout.Toggle(_cardForceEbcdic, " Preview/Send as EBCDIC CP037", GUILayout.Width(220));
                if (GUILayout.Button("Submit Selected Deck", GUILayout.Width(160)) && _selectedReaderIndex >= 0 && _selectedReaderIndex < _readerDecks.Count)
                {
                    var target = card.BoundReaders.Count > 0
                        ? card.BoundReaders[_selectedHerculesReaderIdx]
                        : new HerculesDeviceInfo { CuuAddress = card.ReaderCuu, DeviceType = "3505" };
                    _ = SubmitCardDeckAsync(target, _readerDecks[_selectedReaderIndex]);
                }
                GUILayout.EndHorizontal();

                DrawCardSplitPane(_readerDecks, ref _selectedReaderIndex);
            }
            else
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Refresh Punched Decks", GUILayout.Width(160)))
                    RefreshCardLists();
                _cardForceEbcdic = GUILayout.Toggle(_cardForceEbcdic, " Decode as EBCDIC CP037", GUILayout.Width(200));
                GUILayout.EndHorizontal();

                DrawCardSplitPane(_punchDecks, ref _selectedPunchIndex);
            }
        }

        private void DrawCardSplitPane(List<CardDeckFileInfo> decks, ref int selectedIdx)
        {
            GUILayout.Space(4);
            GUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));

            _cardListScroll = GUILayout.BeginScrollView(_cardListScroll, GUILayout.Width(250));
            if (decks.Count == 0)
            {
                GUILayout.Label("(no card files found)");
            }
            else
            {
                for (int i = 0; i < decks.Count; i++)
                {
                    var d = decks[i];
                    var enc = d.DetectedEbcdic ? "EBCDIC" : "ASCII";
                    var label = $"{(i == selectedIdx ? "▶ " : "  ")}{d.FileName} ({enc})";
                    if (GUILayout.Button(label, GUI.skin.label))
                    {
                        selectedIdx = i;
                        _cardPreviewText = RoomDeviceManager.Instance.CardService.PreviewDeck(d.FullPath, _cardForceEbcdic);
                    }
                }
            }
            GUILayout.EndScrollView();

            _cardPreviewScroll = GUILayout.BeginScrollView(_cardPreviewScroll, GUILayout.ExpandWidth(true));
            GUILayout.TextArea(_cardPreviewText, _monoStyle, GUILayout.ExpandHeight(true));
            GUILayout.EndScrollView();

            GUILayout.EndHorizontal();
        }

        private Vector2 _dasdScroll;
        private Vector2 _lib3494Scroll;
        private Vector2 _netRackScroll;
        private int _selected3494DriveIdx;

        // DS8000 / DASD Create & Attach (dasdinit / dasdinit64 + attach/devinit) dialog state
        private bool _showCreateDasdPanel;
        private bool _dasdUse64Bit = true;
        private int _dasdCompressionIdx; // 0=-z, 1=-bz2, 2=-0, 3=-lfs, 4=none
        private int _dasdModelIdx = 1;   // 0=3390-1, 1=3390-3, 2=3390-9, 3=3390-27, 4=3390-54, 5=3380, 6=3350
        private bool _dasdOptAltCyls;
        private bool _dasdOptRaw;
        private bool _dasdOptLinux;
        private string _dasdNewVolser = "WORK01";
        private string _dasdNewPath = "DASD/WORK01.CCKD";
        private string _dasdNewCuu = "";
        private string _dasdCustomCyls = "";
        private string _dasdLastCreatedCuu = "";
        private bool _dasdCreateInProgress;

        private static readonly string[] DasdModelChoices = { "3390-1", "3390-3", "3390-9", "3390-27", "3390-54", "3380", "3350" };
        private static readonly string[] DasdCompressionFlags = { "-z", "-bz2", "-0", "-lfs", "" };
        private static readonly string[] DasdCompressionLabels = { "-z (zlib)", "-bz2 (bzip2)", "-0 (CCKD)", "-lfs (Large)", "Uncompressed" };

        private void DrawDasdBody(DasdUnit dasd)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Query DASD (/d u,dasd,online)", GUILayout.Width(215)))
                _ = SendMainframeCmdAsync("/d u,dasd,online");
            if (GUILayout.Button("Refresh Devices", GUILayout.Width(135)))
                _ = SyncHerculesNowAsync();

            GUI.backgroundColor = _showCreateDasdPanel ? new Color(0.24f, 0.56f, 0.86f) : new Color(0.22f, 0.68f, 0.36f);
            if (GUILayout.Button(_showCreateDasdPanel ? "Hide Create DASD" : "+ Create & Attach DASD...", GUILayout.Width(190)))
            {
                _showCreateDasdPanel = !_showCreateDasdPanel;
                if (_showCreateDasdPanel)
                {
                    _dasdUse64Bit = dasd.IsModernDs8000;
                    if (string.IsNullOrWhiteSpace(_dasdNewCuu))
                        _dasdNewCuu = SuggestNextFreeDasdCuu();
                }
            }
            GUI.backgroundColor = Color.white;

            GUILayout.FlexibleSpace();
            if (dasd.IsModernDs8000)
                GUILayout.Label($"IBM DS8000 Volumes: {dasd.BoundVolumes?.Count ?? 0}", _subHeaderStyle);
            GUILayout.EndHorizontal();

            if (_showCreateDasdPanel)
            {
                GUILayout.Space(6);
                DrawCreateDasdPanel();
            }

            GUILayout.Space(6);
            if (dasd.BoundVolumes == null || dasd.BoundVolumes.Count == 0)
            {
                GUILayout.Label("No Hercules DASD volumes currently bound to this cabinet.");
                return;
            }

            _dasdScroll = GUILayout.BeginScrollView(_dasdScroll, GUILayout.ExpandHeight(true));
            foreach (var v in dasd.BoundVolumes)
            {
                GUILayout.BeginVertical(GUI.skin.box);
                string cuText = string.IsNullOrEmpty(v.ControlUnit) ? "" : $"   |   CU: {v.ControlUnit}";
                GUILayout.Label($"CUU: {v.CuuAddress}   |   Model: IBM {v.DeviceType}{cuText}   |   State: {(v.IsOpen ? "ONLINE / OPEN" : "OFFLINE")}", _subHeaderStyle);
                GUILayout.Label($"Volume Image: {v.AttachedResource}   |   I/O: {v.IoCount:N0}");
                GUILayout.EndVertical();
                GUILayout.Space(3);
            }
            GUILayout.EndScrollView();
        }

        private string SuggestNextFreeDasdCuu()
        {
            var snap = RoomDeviceManager.Instance?.LatestSnapshot;
            if (snap == null || snap.Devices == null || snap.Devices.Count == 0)
                return "0199";

            int maxDasd = -1;
            var used = new HashSet<int>();
            foreach (var d in snap.Devices)
            {
                if (int.TryParse(d.CuuAddress, System.Globalization.NumberStyles.HexNumber, null, out int addr))
                {
                    used.Add(addr);
                    if (d.Category == HerculesDeviceCategory.Dasd && addr > maxDasd)
                        maxDasd = addr;
                }
            }

            int candidate = maxDasd >= 0 ? maxDasd + 1 : 0x0190;
            while (used.Contains(candidate) && candidate < 0xFFFF)
                candidate++;
            return candidate.ToString("X4");
        }

        private void BuildCreateDasdCommands(out string shCmd, out string hercAttachCmd, out bool cuuExists)
        {
            string tool = _dasdUse64Bit ? "dasdinit64" : "dasdinit";
            string compFlag = DasdCompressionFlags[Mathf.Clamp(_dasdCompressionIdx, 0, DasdCompressionFlags.Length - 1)];
            string model = DasdModelChoices[Mathf.Clamp(_dasdModelIdx, 0, DasdModelChoices.Length - 1)];
            string baseType = model.Contains("-") ? model.Substring(0, model.IndexOf('-')) : model;

            string vol = (_dasdNewVolser ?? "").Trim().ToUpperInvariant();
            if (vol.Length > 6) vol = vol.Substring(0, 6);
            string path = (_dasdNewPath ?? "").Trim();
            if (string.IsNullOrEmpty(path))
                path = $"DASD/{(string.IsNullOrEmpty(vol) ? "NEWVOL" : vol)}.CCKD";

            string cuu = (_dasdNewCuu ?? "").Trim().ToUpperInvariant().PadLeft(4, '0');
            string cyls = (_dasdCustomCyls ?? "").Trim();

            var sb = new System.Text.StringBuilder();
            sb.Append("sh ").Append(tool);
            if (!string.IsNullOrEmpty(compFlag)) sb.Append(' ').Append(compFlag);
            if (_dasdOptAltCyls && string.IsNullOrEmpty(cyls)) sb.Append(" -a");
            if (_dasdOptRaw) sb.Append(" -r");
            if (_dasdOptLinux && baseType == "3390") sb.Append(" -linux");
            sb.Append(' ').Append(path.Contains(" ") ? $"\"{path}\"" : path);
            sb.Append(' ').Append(model);
            if (!_dasdOptRaw && !string.IsNullOrEmpty(vol))
                sb.Append(' ').Append(vol);
            if (!string.IsNullOrEmpty(cyls))
                sb.Append(' ').Append(cyls);
            shCmd = sb.ToString();

            cuuExists = false;
            var snap = RoomDeviceManager.Instance?.LatestSnapshot;
            if (snap != null && snap.Devices != null)
            {
                foreach (var d in snap.Devices)
                {
                    if (string.Equals(d.CuuAddress, cuu, StringComparison.OrdinalIgnoreCase))
                    {
                        cuuExists = true;
                        break;
                    }
                }
            }

            string quotedPath = path.Contains(" ") ? $"\"{path}\"" : path;
            hercAttachCmd = cuuExists
                ? $"devinit {cuu} {quotedPath}"
                : $"attach {cuu} {baseType} {quotedPath}";
        }

        private void DrawCreateDasdPanel()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("Create & Attach New DASD Volume (requires SHCMDOPT ENABLE on Hercules)", _subHeaderStyle);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Utility:", GUILayout.Width(130));
            GUI.backgroundColor = _dasdUse64Bit ? new Color(0.24f, 0.56f, 0.86f) : Color.white;
            if (GUILayout.Button("dasdinit64 (64-bit CCKD64)", GUILayout.Height(22))) _dasdUse64Bit = true;
            GUI.backgroundColor = !_dasdUse64Bit ? new Color(0.24f, 0.56f, 0.86f) : Color.white;
            if (GUILayout.Button("dasdinit (32-bit CCKD)", GUILayout.Height(22))) _dasdUse64Bit = false;
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Model:", GUILayout.Width(130));
            _dasdModelIdx = GUILayout.Toolbar(_dasdModelIdx, DasdModelChoices, GUILayout.Height(22));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Compression:", GUILayout.Width(130));
            _dasdCompressionIdx = GUILayout.Toolbar(_dasdCompressionIdx, DasdCompressionLabels, GUILayout.Height(22));
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            string prevVol = _dasdNewVolser;
            GUILayout.Label("VOLSER (1-6):", GUILayout.Width(95));
            GUI.enabled = !_dasdOptRaw;
            _dasdNewVolser = GUILayout.TextField(_dasdNewVolser ?? "", 6, GUILayout.Width(90)).ToUpperInvariant();
            GUI.enabled = true;
            if (!_dasdOptRaw && prevVol != _dasdNewVolser && !string.IsNullOrEmpty(_dasdNewVolser))
            {
                string ext = _dasdUse64Bit ? ".CCKD" : ".cckd";
                _dasdNewPath = $"DASD/{_dasdNewVolser}{ext}";
            }
            GUILayout.Space(8);
            GUILayout.Label("CUU:", GUILayout.Width(38));
            _dasdNewCuu = GUILayout.TextField(_dasdNewCuu ?? "", 4, GUILayout.Width(65)).ToUpperInvariant();
            GUILayout.Space(8);
            GUILayout.Label("Cyls (opt):", GUILayout.Width(68));
            _dasdCustomCyls = GUILayout.TextField(_dasdCustomCyls ?? "", 6, GUILayout.Width(70));
            GUILayout.EndHorizontal();

            _dasdNewPath = LabeledField("Host Image Path:", _dasdNewPath);

            GUILayout.BeginHorizontal();
            _dasdOptAltCyls = GUILayout.Toggle(_dasdOptAltCyls, " Alt Cyls (-a)", GUILayout.Width(120));
            _dasdOptRaw = GUILayout.Toggle(_dasdOptRaw, " Raw / No VOL1 (-r)", GUILayout.Width(155));
            if (DasdModelChoices[_dasdModelIdx].StartsWith("3390"))
                _dasdOptLinux = GUILayout.Toggle(_dasdOptLinux, " Linux dasdfmt (-linux)", GUILayout.Width(175));
            GUILayout.EndHorizontal();

            BuildCreateDasdCommands(out string shCmd, out string attachCmd, out bool cuuExists);
            GUILayout.Space(4);
            GUILayout.Label($"1) {shCmd}", _printerMonoStyle);
            GUILayout.Label($"2) {attachCmd}  ({(cuuExists ? "existing CUU -> devinit" : "new CUU -> attach")})", _printerMonoStyle);

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            GUI.enabled = !_dasdCreateInProgress;
            GUI.backgroundColor = new Color(0.22f, 0.70f, 0.36f);
            if (GUILayout.Button(_dasdCreateInProgress ? "Creating DASD..." : "Create & Attach Volume Now", GUILayout.Width(220), GUILayout.Height(28)))
                _ = ExecuteCreateAndAttachDasdAsync(shCmd, attachCmd, (_dasdNewCuu ?? "").Trim().ToUpperInvariant().PadLeft(4, '0'));
            GUI.backgroundColor = Color.white;
            GUI.enabled = true;

            if (!string.IsNullOrEmpty(_dasdLastCreatedCuu))
            {
                GUI.backgroundColor = new Color(0.24f, 0.56f, 0.86f);
                if (GUILayout.Button($"Vary {_dasdLastCreatedCuu} Online (/v {_dasdLastCreatedCuu},online)", GUILayout.Width(245), GUILayout.Height(28)))
                    _ = SendMainframeCmdAsync($"/v {_dasdLastCreatedCuu},online");
                GUI.backgroundColor = Color.white;
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        private async System.Threading.Tasks.Task ExecuteCreateAndAttachDasdAsync(string shCmd, string attachCmd, string cuu)
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || mgr.Client == null || mgr.Client.IsSimulated)
            {
                _actionFeedback = "Connect to a live Hercules instance first to create DASD volumes.";
                return;
            }

            _dasdCreateInProgress = true;
            try
            {
                _actionFeedback = $"Running {shCmd} on Hercules host...";
                var shRes = await mgr.Client.SendCommandAsync(shCmd);
                if (!shRes.Success)
                {
                    _actionFeedback = $"Failed to run dasdinit: {shRes.ErrorMessage}";
                    return;
                }

                string outText = shRes.Output ?? "";
                if (outText.IndexOf("SHCMDOPT", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    outText.IndexOf("HHC01602E", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    outText.IndexOf("not allowed", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    outText.IndexOf("disabled", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _actionFeedback = "Hercules blocked 'sh' command (SHCMDOPT is disabled). Add 'SHCMDOPT ENABLE' to hercules.cnf and restart Hercules.";
                    return;
                }

                _actionFeedback = $"Image created. Sending '{attachCmd}' to Hercules...";
                var attRes = await mgr.Client.SendCommandAsync(attachCmd);
                if (!attRes.Success)
                {
                    _actionFeedback = $"DASD created, but '{attachCmd}' failed: {attRes.ErrorMessage}";
                    return;
                }

                _dasdLastCreatedCuu = cuu;
                _dasdNewCuu = SuggestNextFreeDasdCuu();
                _actionFeedback = $"Created & attached {cuu}! Click 'Vary {cuu} Online' to bring it online in MVS/z/OS.";
                await SyncHerculesNowAsync();
            }
            finally
            {
                _dasdCreateInProgress = false;
            }
        }

        private void DrawTapeLibrary3494Body(TapeLibrary3494Unit lib)
        {
            GUILayout.BeginHorizontal();
            bool newAuto = GUILayout.Toggle(lib.AutoMountEnabled, " Auto-Mount on IEF233A / IEC501A (devinit subsystem)", GUILayout.Width(370));
            if (newAuto != lib.AutoMountEnabled)
            {
                lib.AutoMountEnabled = newAuto;
                if (RoomDeviceManager.Instance?.Config != null)
                    RoomDeviceManager.Instance.Config.AutoMount3494Tapes = newAuto;
                lib.AppendLog($"Auto-Mount {(newAuto ? "ENABLED" : "DISABLED")} by operator.");
            }
            GUILayout.FlexibleSpace();
            GUI.backgroundColor = _showCreateTapePanel ? new Color(0.24f, 0.56f, 0.86f) : new Color(0.22f, 0.68f, 0.36f);
            if (GUILayout.Button(_showCreateTapePanel ? "Hide Create Tape" : "+ Create New Tape...", GUILayout.Width(160)))
            {
                _showCreateTapePanel = !_showCreateTapePanel;
                if (_showCreateTapePanel)
                    _tapeUseRemoteHetinit = RoomDeviceManager.Instance?.Config?.IsRemoteProfile ?? false;
            }
            GUI.backgroundColor = Color.white;
            if (GUILayout.Button("Refresh Vault", GUILayout.Width(115)))
            {
                _tapeFiles = RoomDeviceManager.Instance?.TapeService?.ListTapes() ?? new List<TapeFileInfo>();
                _ = SyncHerculesNowAsync();
            }
            GUILayout.EndHorizontal();

            if (_showCreateTapePanel)
            {
                GUILayout.Space(6);
                string selCuu = lib.InternalDrives.Count > 0
                    ? lib.InternalDrives[Mathf.Clamp(_selected3494DriveIdx, 0, lib.InternalDrives.Count - 1)].CuuAddress
                    : "0580";
                DrawCreateTapePanel(selCuu, library3494: lib);
            }

            GUILayout.Space(6);
            _lib3494Scroll = GUILayout.BeginScrollView(_lib3494Scroll, GUILayout.ExpandHeight(true));

            GUILayout.Label($"Internal 3590 / Cartridge Drives ({lib.InternalDrives.Count})", _subHeaderStyle);
            if (lib.InternalDrives.Count == 0)
            {
                GUILayout.Label("No 3590/3490/3480 drives currently defined in Hercules.");
            }
            else
            {
                if (_selected3494DriveIdx >= lib.InternalDrives.Count) _selected3494DriveIdx = 0;
                for (int i = 0; i < lib.InternalDrives.Count; i++)
                {
                    var d = lib.InternalDrives[i];
                    GUILayout.BeginHorizontal(GUI.skin.box);
                    bool sel = i == _selected3494DriveIdx;
                    if (GUILayout.Button(sel ? $"▶ {d.CuuAddress} ({d.DeviceType})" : $"  {d.CuuAddress} ({d.DeviceType})", GUILayout.Width(160)))
                        _selected3494DriveIdx = i;
                    GUILayout.Label(d.HasMediaMounted ? $"Mounted: {System.IO.Path.GetFileName(d.AttachedResource)} (IO {d.IoCount:N0})" : "Empty / Ready");
                    GUILayout.FlexibleSpace();
                    if (d.HasMediaMounted && GUILayout.Button("Dismount", GUILayout.Width(90)))
                        _ = MountOrDismount3494Async(lib, d.CuuAddress, null);
                    GUILayout.EndHorizontal();
                }
            }

            GUILayout.Space(8);
            string targetCuu = lib.InternalDrives.Count > 0 ? lib.InternalDrives[Mathf.Clamp(_selected3494DriveIdx, 0, lib.InternalDrives.Count - 1)].CuuAddress : "0580";
            GUILayout.Label($"Cartridge Vault (.aws / .het) — Click Load to mount into drive {targetCuu}", _subHeaderStyle);
            if (_tapeFiles == null || _tapeFiles.Count == 0)
                _tapeFiles = RoomDeviceManager.Instance?.TapeService?.ListTapes() ?? new List<TapeFileInfo>();

            if (_tapeFiles.Count == 0)
            {
                GUILayout.Label($"No .aws/.het cartridges found in {RoomDeviceManager.Instance?.Config?.TapeDirectory}");
            }
            else
            {
                foreach (var tf in _tapeFiles)
                {
                    GUILayout.BeginHorizontal(GUI.skin.box);
                    string volTag = string.IsNullOrEmpty(tf.VolumeLabel) ? "(unlabeled)" : $"VOL1={tf.VolumeLabel}";
                    GUILayout.Label($"{tf.FileName}   [{volTag}]   ({tf.SizeBytes / 1024.0:F0} KB)");
                    GUILayout.FlexibleSpace();
                    if (lib.InternalDrives.Count > 0 && GUILayout.Button($"Load -> {targetCuu}", GUILayout.Width(115)))
                        _ = MountOrDismount3494Async(lib, targetCuu, tf.FullPath);
                    GUILayout.EndHorizontal();
                }
            }

            GUILayout.Space(8);
            GUILayout.Label("Library Manager Activity Log", _subHeaderStyle);
            GUILayout.BeginVertical(GUI.skin.box);
            for (int i = lib.ActivityLog.Count - 1; i >= 0; i--)
                GUILayout.Label(lib.ActivityLog[i]);
            GUILayout.EndVertical();

            GUILayout.EndScrollView();
        }

        private async System.Threading.Tasks.Task MountOrDismount3494Async(TapeLibrary3494Unit lib, string cuu, string filePath)
        {
            _actionFeedback = string.IsNullOrEmpty(filePath)
                ? await lib.DismountDriveAsync(cuu)
                : await lib.MountCartridgeAsync(cuu, filePath);
        }

        private Vector2 _alertScroll;

        private void DrawOperatorAlertBody(OperatorAlertSystem alert)
        {
            var cfg = RoomDeviceManager.Instance?.Config;
            if (cfg != null)
            {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.BeginHorizontal();
                bool prevBeacons = cfg.EnableAlertBeacons;
                bool prevAudio = cfg.EnableAlertAudio;

                cfg.EnableAlertBeacons = GUILayout.Toggle(cfg.EnableAlertBeacons, " Enable Rotating Beacons & Annunciator Alerts", GUILayout.Width(330));
                GUI.enabled = cfg.EnableAlertBeacons;
                cfg.EnableAlertAudio = GUILayout.Toggle(cfg.EnableAlertAudio, " Audible Console Beep & Critical Chime");
                GUI.enabled = true;
                GUILayout.EndHorizontal();

                if (cfg.EnableAlertBeacons != prevBeacons || cfg.EnableAlertAudio != prevAudio)
                {
                    RoomConfigService.Save(cfg);
                    alert.ApplyUserPreferences();
                    _actionFeedback = !cfg.EnableAlertBeacons
                        ? "Operator alerts & rotating beacons shut off (saved)."
                        : (cfg.EnableAlertAudio
                            ? "Operator alerts & audible chimes enabled (saved)."
                            : "Operator alert audio silenced — visual beacons still active (saved).");
                }
                GUILayout.EndVertical();
                GUILayout.Space(6);
            }

            GUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.22f, 0.70f, 0.36f);
            if (GUILayout.Button("Acknowledge & Clear Alerts", GUILayout.Width(210), GUILayout.Height(28)))
            {
                alert.AcknowledgeAndClear();
                _actionFeedback = "All operator alerts acknowledged and beacons cleared.";
            }
            GUI.enabled = alert.AlertsEnabled;
            GUI.backgroundColor = new Color(0.90f, 0.65f, 0.14f);
            if (GUILayout.Button("Test Amber Beacon & Beep", GUILayout.Width(195), GUILayout.Height(28)))
            {
                alert.TriggerTestAlert(critical: false);
                _actionFeedback = alert.AlertAudioEnabled
                    ? "Triggered Amber Attention Beacon + 3279 Console Beep."
                    : "Triggered Amber Attention Beacon (audio silenced).";
            }
            GUI.backgroundColor = new Color(0.86f, 0.24f, 0.20f);
            if (GUILayout.Button("Test Red Beacon & Chime", GUILayout.Width(190), GUILayout.Height(28)))
            {
                alert.TriggerTestAlert(critical: true);
                _actionFeedback = alert.AlertAudioEnabled
                    ? "Triggered Red Critical Beacon + Alarm Chime."
                    : "Triggered Red Critical Beacon (audio silenced).";
            }
            GUI.enabled = true;
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Space(8);
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label($"Current State: {alert.ActiveSeverity.ToString().ToUpperInvariant()}   |   Latest: {alert.LatestAlertMessage}", _subHeaderStyle);
            GUILayout.Label($"Tiles:  WTOR={(alert.WtorActive ? "LIT" : "off")}  •  TAPE MOUNT={(alert.TapeMountActive ? "LIT" : "off")}  •  PRINTER={(alert.PrinterActive ? "LIT" : "off")}  •  CRITICAL={(alert.CriticalActive ? "LIT" : "off")}");
            GUILayout.Label("Opening either the Master Console or Hercules Console automatically acknowledges active alerts.");
            GUILayout.EndVertical();

            GUILayout.Space(8);
            GUILayout.Label("Recent Alert History", _subHeaderStyle);
            _alertScroll = GUILayout.BeginScrollView(_alertScroll, GUI.skin.box, GUILayout.ExpandHeight(true));
            if (alert.AlertHistory.Count == 0)
            {
                GUILayout.Label("(no alerts recorded yet this session)");
            }
            else
            {
                for (int i = alert.AlertHistory.Count - 1; i >= 0; i--)
                    GUILayout.Label(alert.AlertHistory[i]);
            }
            GUILayout.EndScrollView();
        }

        private void DrawModernNetworkRackBody(ModernNetworkRackUnit rack)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(rack.IsFiconDirector
                ? $"Brocade X6-8 / IBM SAN512B FICON Director — {rack.ActiveDasdPaths} DASD Paths • {rack.ActiveTapePaths} Tape Paths"
                : "Cisco Catalyst Enterprise Switch Rack — 6x Managed 48-Port Switches + Dual PDUs", _subHeaderStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Refresh Telemetry", GUILayout.Width(145)))
                _ = SyncHerculesNowAsync();
            GUILayout.EndHorizontal();

            GUILayout.Space(8);
            _netRackScroll = GUILayout.BeginScrollView(_netRackScroll, GUILayout.ExpandHeight(true));

            GUILayout.Label("Active Hercules QETH / OSA-Express Network Links", _subHeaderStyle);
            if (rack.BoundNetworkDevices == null || rack.BoundNetworkDevices.Count == 0)
            {
                GUILayout.Label("No QETH / OSA / LCS network devices reported by Hercules devlist.");
            }
            else
            {
                foreach (var n in rack.BoundNetworkDevices)
                {
                    GUILayout.BeginVertical(GUI.skin.box);
                    GUILayout.Label($"CUU: {n.CuuAddress}   |   Type: {n.DeviceType}   |   State: {(n.IsOpen ? "OPEN / ACTIVE" : "IDLE")}", _subHeaderStyle);
                    GUILayout.Label($"Interface: {n.AttachedResource}   |   TX: {n.TxPackets:N0}   |   RX: {n.RxPackets:N0}   |   I/O: {n.IoCount:N0}");
                    GUILayout.Label($"Raw: {n.RawLine}");
                    GUILayout.EndVertical();
                    GUILayout.Space(3);
                }
            }

            GUILayout.EndScrollView();
        }

        private float _panelOpenedAt;

        private void HandleExitPromptRequested()
        {
            if (_showSettings || _activeDevice != null)
                return;

            var exitDoor = FindAnyObjectByType<ExitDoorUnit>();
            if (exitDoor != null)
            {
                exitDoor.OnInteract();
            }
            else
            {
                ExitSimulationOnly();
            }
        }

        private void HandlePanelConfirmRequested()
        {
            // Small grace window so the same A/E press that opened the Exit Door doesn't immediately exit
            if (Time.unscaledTime - _panelOpenedAt < 0.25f)
                return;

            if (_activeDevice is ExitDoorUnit)
            {
                ExitSimulationOnly();
            }
        }

        private void HandleGamepadExitRequested()
        {
            if (Time.unscaledTime - _panelOpenedAt < 0.25f)
                return;

            bool startupModalOpen = RoomDeviceManager.Instance != null && RoomDeviceManager.Instance.StartupFailed;
            if (_activeDevice is ExitDoorUnit || _showSettings || startupModalOpen)
            {
                ExitSimulationOnly();
            }
        }

        private void DrawExitDoorBody()
        {
            GamepadPromptHelper.GetControllerLabels(out string confirmBtn, out string closeBtn, out _, out bool hasPad);
            string exitLabel = hasPad
                ? $"Leave Computer Room (Enter / {confirmBtn})"
                : "Leave Computer Room (Enter)";
            string stayLabel = hasPad
                ? $"Stay in Computer Room (Esc / {closeBtn})"
                : "Stay in Computer Room (Esc)";

            GUILayout.Space(24);
            GUILayout.Label("Leave the IBM Mainframe Computer Room?", _headerStyle);
            GUILayout.Space(10);
            GUILayout.Label("Walking out the Exit Door will cleanly disconnect your local 3270 terminal sessions and close this application.");
            GUILayout.Label("Your Hercules mainframe instance will keep running untouched (and Patch will stay behind to guard the warm cabinets).");
            GUILayout.Space(24);

            GUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.85f, 0.28f, 0.25f);
            if (GUILayout.Button(exitLabel, GUILayout.Width(310), GUILayout.Height(40)))
                ExitSimulationOnly();
            GUI.backgroundColor = Color.white;
            GUILayout.Space(12);
            if (GUILayout.Button(stayLabel, GUILayout.Width(250), GUILayout.Height(40)))
                CloseAllPanels();
            GUILayout.EndHorizontal();
        }

        private Vector2 _runbookScroll;

        private void DrawOperatorRunbookBody()
        {
            GUILayout.Label("IBM System/370 Operator Quick-Reference (GX20-1850 / MVS 3.8j TK5)", _headerStyle);
            GUILayout.Space(4);
            _runbookScroll = GUILayout.BeginScrollView(_runbookScroll, GUILayout.ExpandHeight(true));

            const string refText =
@"=== HERCULES CONSOLE (0009 SYSCONS) ===
  devlist                  List all attached I/O devices & CUU addresses
  archmode                 Show active architecture (S/370, ESA/390, z/Arch)
  ipl 0390                 IPL MVS 3.8j TK5 from residence volume 0390
  devinit 0100 tape.aws    Mount tape image on 3420 drive 0100
  devinit 0100 *           Unload / dismount tape from 3420 drive 0100
  script scripts/shutdown  Graceful MVS 3.8j TK5 shutdown

=== MVS / JES2 OPERATOR COMMANDS (prefix with '/' on 0009, direct on 0010) ===
  /d a,l                   Display active jobs, TSO users & started tasks
  /d r,l                   Display outstanding WTOR operator replies
  /d t                     Display system date & time
  /d u,dasd,online         Display online DASD volumes
  /d u,tape                Display 3420 magnetic tape drive status
  /v 010,console,auth=all  Activate 0010 as MVS Master Console
  /$da                     JES2: Display active jobs
  /$du                     JES2: Display unit record devices (printers/readers)
  /$s prt1                 JES2: Start line printer PRT1 (1403)
  /$p prt1                 JES2: Drain / stop line printer PRT1

=== 3279 USER TERMINAL & IND$FILE QUICK TIPS ===
  Enter / Right Ctrl       Send 3270 ENTER AID
  Tab / Shift+Tab          Next / previous unprotected input field
  F1..F12 / Shift+F1..F12  PF1..PF12 / PF13..PF24
  Esc                      Close terminal window (session stays live)
  IND$FILE Drawer          Click 'IND$FILE' in any user 3279 header to GET/PUT
                           datasets in ASCII+CRLF or Binary (CUT & DFT modes).";

            GUILayout.TextArea(refText, _monoStyle, GUILayout.ExpandHeight(true));
            GUILayout.EndScrollView();
        }

        private void RefreshManualsList()
        {
            _manualFiles.Clear();
            _selectedManualIdx = -1;

            string dir = RoomDeviceManager.Instance?.Config?.ManualsDirectory;
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir))
            {
                _manualPreviewText = string.IsNullOrWhiteSpace(dir)
                    ? "No Manuals / Docs Directory is configured yet.\n\nPress F10 (or click 'Set Folder (F10)' above) to choose a directory containing .pdf, .txt, or .md reference manuals."
                    : $"Configured Manuals Directory does not exist:\n  {dir}\n\nPress F10 (or click 'Set Folder (F10)' above) to select an existing directory.";
                return;
            }

            try
            {
                var allowedText = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    ".txt", ".md", ".log", ".jcl", ".asm", ".cob", ".cbl", ".pli", ".rexx", ".clist", ".doc", ".rtf"
                };
                var allowedExternal = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    ".pdf", ".htm", ".html"
                };

                string rootFull = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var files = Directory.GetFiles(rootFull, "*.*", SearchOption.AllDirectories);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < files.Length; i++)
                {
                    string f = files[i];
                    string ext = Path.GetExtension(f);
                    bool isText = allowedText.Contains(ext);
                    bool isPdf = string.Equals(ext, ".pdf", StringComparison.OrdinalIgnoreCase);
                    bool isExt = allowedExternal.Contains(ext);
                    if (!isText && !isExt)
                        continue;

                    long size = 0;
                    try { size = new FileInfo(f).Length; } catch { }

                    string rel = f.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase)
                        ? f.Substring(rootFull.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                        : Path.GetFileName(f);

                    _manualFiles.Add(new ManualFileEntry
                    {
                        DisplayName = rel.Replace('\\', '/'),
                        FullPath = f,
                        SizeBytes = size,
                        IsPdf = isPdf,
                        IsText = isText
                    });
                }

                if (_manualFiles.Count == 0)
                    _manualPreviewText = $"No .pdf, .txt, or .md documents found in:\n  {dir}\n\nDrop IBM reference PDFs or text manuals into this folder and click Refresh.";
                else
                    _manualPreviewText = $"Found {_manualFiles.Count} document(s) in:\n  {dir}\n\nSelect a file on the left to read text files directly or open PDFs in your system viewer.";
            }
            catch (Exception ex)
            {
                _manualPreviewText = $"Unable to read Manuals Directory:\n  {dir}\n\nError: {ex.Message}";
            }
        }

        private void SelectManualFile(int index)
        {
            if (index < 0 || index >= _manualFiles.Count)
                return;

            _selectedManualIdx = index;
            var entry = _manualFiles[index];
            _manualTextScroll = Vector2.zero;

            if (entry.IsText)
            {
                CloseBuiltInPdfViewer();
                try
                {
                    const int MaxPreviewBytes = 262144; // 256 KB safe inline read cap
                    if (entry.SizeBytes > MaxPreviewBytes)
                    {
                        using (var fs = new FileStream(entry.FullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        {
                            var buf = new byte[MaxPreviewBytes];
                            int n = fs.Read(buf, 0, buf.Length);
                            _manualPreviewText = System.Text.Encoding.UTF8.GetString(buf, 0, n) +
                                $"\n\n--- [Truncated at 256 KB of {FormatFileSize(entry.SizeBytes)} — click 'Open in Viewer' to read full file] ---";
                        }
                    }
                    else
                    {
                        _manualPreviewText = File.ReadAllText(entry.FullPath);
                    }
                }
                catch (Exception ex)
                {
                    _manualPreviewText = $"Could not read file:\n  {entry.FullPath}\n\nError: {ex.Message}";
                }
            }
            else
            {
                string kind = entry.IsPdf ? "PDF Document" : "External Document";
                _manualPreviewText =
                    $"[{kind}]\n\n" +
                    $"  File : {entry.DisplayName}\n" +
                    $"  Size : {FormatFileSize(entry.SizeBytes)}\n" +
                    $"  Path : {entry.FullPath}\n\n" +
                    "Double-click the filename or click 'Open Externally' to open in your system PDF app.";
                if (entry.IsPdf)
                    OpenPdfInBuiltInViewer(entry.FullPath);
                else
                    CloseBuiltInPdfViewer();
            }
        }

        private static string FormatFileSize(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024f:0.#} KB";
            return $"{bytes / (1024f * 1024f):0.##} MB";
        }

        private void OpenFileInOsViewer(string fullPath)
        {
            if (string.IsNullOrWhiteSpace(fullPath))
                return;
            try
            {
                if (Application.platform == RuntimePlatform.LinuxPlayer || Application.platform == RuntimePlatform.LinuxEditor)
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = "xdg-open",
                        Arguments = $"\"{fullPath.Replace("\"", "\\\"")}\"",
                        UseShellExecute = false
                    });
                }
                else
                {
                    var normalized = fullPath.Replace("\\", "/");
                    var uri = normalized.StartsWith("/") ? "file://" + normalized : "file:///" + normalized;
                    Application.OpenURL(uri);
                }
                _actionFeedback = $"Opened: {Path.GetFileName(fullPath)}";
            }
            catch (Exception ex)
            {
                _actionFeedback = $"Could not open file: {ex.Message}";
            }
        }

        private void DrawManualsBookshelfBody()
        {
            var cfg = RoomDeviceManager.Instance?.Config;
            string dir = cfg?.ManualsDirectory ?? "";

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Refresh List", GUILayout.Width(100), GUILayout.Height(26)))
                RefreshManualsList();

            if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
            {
                if (GUILayout.Button("Open Folder", GUILayout.Width(100), GUILayout.Height(26)))
                    OpenFileInOsViewer(dir);
            }

            if (GUILayout.Button("Set Folder (F10)", GUILayout.Width(120), GUILayout.Height(26)))
                ToggleSettings();

            if (_selectedManualIdx >= 0 && _selectedManualIdx < _manualFiles.Count)
            {
                var sel = _manualFiles[_selectedManualIdx];
                GUI.backgroundColor = new Color(0.22f, 0.72f, 0.35f);
                if (GUILayout.Button(sel.IsPdf ? "Open PDF in Viewer" : "Open in Viewer", GUILayout.Width(155), GUILayout.Height(26)))
                    OpenFileInOsViewer(sel.FullPath);
                GUI.backgroundColor = Color.white;
            }

            GUILayout.FlexibleSpace();
            GUILayout.Label($"Dir: {(string.IsNullOrWhiteSpace(dir) ? "(not set)" : dir)}");
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));

            // Left pane: scrollable list of documents
            _manualListScroll = GUILayout.BeginScrollView(_manualListScroll, GUI.skin.box, GUILayout.Width(300));
            if (_manualFiles.Count == 0)
            {
                GUILayout.Label("(no .pdf / .txt / .md files found)");
            }
            else
            {
                for (int i = 0; i < _manualFiles.Count; i++)
                {
                    var f = _manualFiles[i];
                    string tag = f.IsPdf ? "[PDF]" : (f.IsText ? "[TXT]" : "[DOC]");
                    string prefix = i == _selectedManualIdx ? "▶ " : "  ";
                    string label = $"{prefix}{tag} {f.DisplayName} ({FormatFileSize(f.SizeBytes)})";
                    GUI.backgroundColor = i == _selectedManualIdx ? new Color(0.28f, 0.58f, 0.92f) : Color.white;
                    if (GUILayout.Button(label, GUI.skin.label))
                    {
                        float now = Time.unscaledTime;
                        bool isDoubleClick = (i == _lastManualClickIdx) && (now - _lastManualClickTime <= 0.42f);
                        _lastManualClickIdx = i;
                        _lastManualClickTime = now;

                        SelectManualFile(i);
                        if (isDoubleClick && (f.IsPdf || !f.IsText))
                            OpenFileInOsViewer(f.FullPath);
                    }
                    GUI.backgroundColor = Color.white;
                }
            }
            GUILayout.EndScrollView();

            // Right pane: built-in PDF viewer for PDFs, or sans-serif monospace text reader
            bool selectedManualIsPdf = _selectedManualIdx >= 0 && _selectedManualIdx < _manualFiles.Count && _manualFiles[_selectedManualIdx].IsPdf;
            if (selectedManualIsPdf)
            {
                DrawBuiltInPdfViewerPane(_manualFiles[_selectedManualIdx].FullPath, _manualPreviewText);
            }
            else
            {
                _manualTextScroll = GUILayout.BeginScrollView(_manualTextScroll, GUILayout.ExpandWidth(true));
                GUILayout.TextArea(_manualPreviewText, _printerMonoStyle, GUILayout.ExpandHeight(true));
                GUILayout.EndScrollView();
            }

            GUILayout.EndHorizontal();
        }

        private void DrawTerminal3279Body(Terminal3279Unit term)
        {
            var cfg = RoomDeviceManager.Instance?.Config;
            var session = term.BuiltInSession;
            bool isUserTerm = !term.IsMvsConsole;

            if (string.IsNullOrEmpty(_ftLocalPath))
            {
                string baseDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Transfers"));
                _ftLocalPath = Path.Combine(baseDir, "host_file.txt");
            }

            GUILayout.BeginHorizontal();
            if (!term.IsBuiltInConnected)
            {
                if (term.IsMvsConsole)
                {
                    GUI.backgroundColor = new Color(0.22f, 0.72f, 0.35f);
                    if (GUILayout.Button($"Reconnect j3270 ({term.ResolvedHerculesHost}:{term.ResolvedHerculesPort})", GUILayout.Width(270), GUILayout.Height(26)))
                        _ = ConnectJ3270Async(term);
                    GUI.backgroundColor = Color.white;
                }
                else
                {
                    GUILayout.Label($"Unconnected User Terminal [{term.CuuAddress}] — Select or enter a TN3270 host below", _subHeaderStyle);
                }
            }
            else
            {
                GUI.backgroundColor = new Color(0.85f, 0.30f, 0.25f);
                if (GUILayout.Button("Disconnect", GUILayout.Width(95), GUILayout.Height(26)))
                {
                    term.DisconnectBuiltInJ3270();
                    if (isUserTerm)
                        PopulateTerminalConnectionInputs(term);
                    _actionFeedback = "Disconnected j3270 session.";
                }
                GUI.backgroundColor = Color.white;

                if (GUILayout.Button("Reconnect", GUILayout.Width(90), GUILayout.Height(26)))
                    _ = ConnectJ3270Async(term);

                string conCuu = string.IsNullOrWhiteSpace(term.CuuAddress) ? "0010" : term.CuuAddress.ToUpperInvariant().PadLeft(4, '0');
                string shortConCuu = conCuu.StartsWith("0") && conCuu.Length == 4 ? conCuu.Substring(1) : conCuu;
                if (term.IsMvsConsole && GUILayout.Button($"Vary {shortConCuu} Console", GUILayout.Width(140), GUILayout.Height(26)))
                    _ = VaryConsoleAndSendEnterAsync(term);
            }

            if (isUserTerm)
            {
                GUILayout.Space(6);
                GUILayout.Label("Model:", GUILayout.Width(44));
                DrawModelButton(term, "M2 24x80", 24, 80);
                DrawModelButton(term, "M3 32x80", 32, 80);
                DrawModelButton(term, "M4 43x80", 43, 80);
                DrawModelButton(term, "M5 27x132", 27, 132);
            }

            if (isUserTerm && session != null)
            {
                GUILayout.Space(6);
                bool ftActive = session.FileTransfer != null && session.FileTransfer.IsTransferActive;
                if (ftActive)
                    GUI.backgroundColor = new Color(0.20f, 0.78f, 0.42f);
                else if (_showIndFilePanel)
                    GUI.backgroundColor = new Color(0.28f, 0.55f, 0.88f);

                if (GUILayout.Button(ftActive ? "IND$FILE (ACTIVE)" : "IND$FILE", GUILayout.Width(ftActive ? 132 : 84), GUILayout.Height(26)))
                    _showIndFilePanel = !_showIndFilePanel;
                GUI.backgroundColor = Color.white;

                if (term.IsBuiltInConnected)
                {
                    if (GUILayout.Button("Copy", GUILayout.Width(50), GUILayout.Height(26)))
                    {
                        GUIUtility.systemCopyBuffer = session.Screen.ExtractScreenText();
                        _actionFeedback = "Copied 3270 screen text to clipboard.";
                    }
                    if (GUILayout.Button("Paste", GUILayout.Width(52), GUILayout.Height(26)))
                    {
                        int n = session.Screen.PasteText(GUIUtility.systemCopyBuffer);
                        _actionFeedback = $"Pasted {n} character(s) into 3270 screen.";
                    }
                }
            }

            GUILayout.FlexibleSpace();
            if (cfg != null && !string.IsNullOrWhiteSpace(cfg.ExternalTerminalPath))
            {
                if (GUILayout.Button("External Term", GUILayout.Width(110), GUILayout.Height(26)))
                    _actionFeedback = term.LaunchOrFocusTerminal(cfg, false);
            }
            GUILayout.EndHorizontal();

            if (isUserTerm && _showIndFilePanel && session != null)
            {
                DrawIndFileTransferDrawer(session);
            }

            GUILayout.Space(4);

            if (term.IsBuiltInConnected && term.BuiltInScreenTexture != null)
            {
                string focusedControl = GUI.GetNameOfFocusedControl();
                bool ftTextFocused = !string.IsNullOrEmpty(focusedControl) && focusedControl.StartsWith("Ft", StringComparison.Ordinal);
                if (!ftTextFocused)
                    HandleJ3270KeyboardInput(term);

                // Dynamically fill all available vertical space so the entire CRT and AID/PF key bar are never clipped
                var crtRect = GUILayoutUtility.GetRect(GUIContent.none, GUIStyle.none, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true), GUILayout.MinHeight(160f));
                GUI.DrawTexture(crtRect, term.BuiltInScreenTexture, ScaleMode.ScaleToFit);
                HandleCrtPointerClick(crtRect, term);

                GUILayout.Space(4);
                // 3270 AID Key Bar
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Enter", GUILayout.MinWidth(44))) session.SendEnter();
                if (GUILayout.Button("Clear", GUILayout.MinWidth(42))) session.SendClear();
                if (GUILayout.Button("Reset", GUILayout.MinWidth(42))) session.Screen.ResetKeyboardLock();
                if (isUserTerm)
                {
                    GUI.backgroundColor = session.Screen.InsertMode ? new Color(0.95f, 0.72f, 0.18f) : Color.white;
                    if (GUILayout.Button("Ins", GUILayout.MinWidth(32))) session.Screen.ToggleInsertMode();
                    GUI.backgroundColor = Color.white;
                }
                if (GUILayout.Button("Tab", GUILayout.MinWidth(32))) session.Screen.TabNext();
                if (isUserTerm && GUILayout.Button("ErEOF", GUILayout.MinWidth(44))) session.Screen.EraseEof();
                if (GUILayout.Button("PA1", GUILayout.MinWidth(32))) session.SendPa(1);
                if (GUILayout.Button("PA2", GUILayout.MinWidth(32))) session.SendPa(2);
                if (isUserTerm)
                {
                    if (GUILayout.Button("PA3", GUILayout.MinWidth(32))) session.SendPa(3);
                    if (GUILayout.Button("Attn", GUILayout.MinWidth(36))) session.SendAttn();
                    if (GUILayout.Button("SysRq", GUILayout.MinWidth(44))) session.SendSysReq();

                    GUI.backgroundColor = _showPf13To24 ? new Color(0.32f, 0.62f, 0.95f) : Color.white;
                    if (GUILayout.Button(_showPf13To24 ? "PF1-12" : "PF13-24", GUILayout.MinWidth(58)))
                        _showPf13To24 = !_showPf13To24;
                    GUI.backgroundColor = Color.white;
                }

                int pfBase = (isUserTerm && _showPf13To24) ? 13 : 1;
                for (int i = 0; i < 12; i++)
                {
                    int pf = pfBase + i;
                    if (GUILayout.Button($"PF{pf}", GUILayout.MinWidth(32)))
                        session.SendPf(pf);
                }
                GUILayout.EndHorizontal();

                string ftBanner = (isUserTerm && session.FileTransfer != null && session.FileTransfer.StatusMessage != "Idle")
                    ? $"  •  IND$FILE: {session.FileTransfer.StatusMessage}"
                    : "";
                GUILayout.Label($"IBM 3279 / 3179G (GDDM PSS + GOCA Vector + IND$FILE) — Click screen to place cursor, F1-F12 (Shift=PF13-24), Right Ctrl/Enter.{ftBanner}");
            }
            else if (isUserTerm)
            {
                DrawUnconnectedUserTerminalSetup(term, cfg, session);
            }
            else
            {
                GUILayout.TextArea(
                    "  j3270 — IBM 3279 / 3179G COLOR GRAPHICS DISPLAY STATION\n" +
                    "  =======================================================\n" +
                    $"  Device CUU     : {term.CuuAddress}\n" +
                    $"  Hercules Host  : {term.ResolvedHerculesHost}\n" +
                    $"  Hercules Port  : {term.ResolvedHerculesPort} (discovered via Hercules cnslport / devlist)\n" +
                    $"  Status         : {(session != null ? session.StatusMessage : "Connecting...")}\n\n" +
                    "  Waiting for j3270 TN3270 connection to Hercules...",
                    _monoStyle, GUILayout.Height(310));
            }
        }

        private void PopulateTerminalConnectionInputs(Terminal3279Unit term)
        {
            if (term == null) return;
            _termHostInput = term.ActiveTargetHost ?? "";
            _termPortInput = (term.ActiveTargetPort > 0 ? term.ActiveTargetPort : 3270).ToString();
            _termLuInput = term.ActiveTargetLu ?? "";
            _termConnDropdownOpen = false;
        }

        private bool TryBuildConnectionSpecFromInputs(out TerminalConnectionSpec spec, out string error)
        {
            spec = default;
            error = null;

            string hostField = (_termHostInput ?? "").Trim();
            string portField = (_termPortInput ?? "").Trim();
            string luField = (_termLuInput ?? "").Trim();

            int fallbackPort = 3270;
            if (!string.IsNullOrEmpty(portField))
            {
                if (!int.TryParse(portField, out fallbackPort) || fallbackPort < 1 || fallbackPort > 65535)
                {
                    error = $"Invalid port '{portField}' (must be 1-65535).";
                    return false;
                }
            }

            // Support typing full "[lu@]hostname[:port]" directly into the Host box
            if (hostField.Contains("@") || hostField.Contains(":"))
            {
                if (!TerminalConnectionSpec.TryParse(hostField, out spec, out error, fallbackPort))
                    return false;
                if (string.IsNullOrWhiteSpace(spec.LuName) && !string.IsNullOrEmpty(luField))
                    spec.LuName = luField;
                return true;
            }

            if (string.IsNullOrEmpty(hostField))
            {
                error = "Host name is required.";
                return false;
            }

            spec = new TerminalConnectionSpec
            {
                Host = hostField,
                Port = fallbackPort,
                LuName = luField
            };
            return true;
        }

        private void DrawUnconnectedUserTerminalSetup(Terminal3279Unit term, RoomConfig cfg, J3270Session session)
        {
            var savedList = cfg != null && cfg.SavedTerminalConnections != null
                ? cfg.SavedTerminalConnections
                : new List<string>();
            bool isAdminLocked = cfg != null && cfg.LockSavedTerminalConnections;

            bool previewValid = TryBuildConnectionSpecFromInputs(out var previewSpec, out string previewErr);
            string canonicalPreview = previewValid ? previewSpec.FormatCanonical() : "(invalid connection target)";

            GUILayout.BeginVertical(_hudBadgeStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("TN3270 Connection Setup", _subHeaderStyle);
            if (isAdminLocked)
            {
                GUILayout.FlexibleSpace();
                GUI.contentColor = new Color(1.0f, 0.80f, 0.32f);
                GUILayout.Label("[Saved List Locked by Administrator — F10 Settings]");
                GUI.contentColor = Color.white;
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(4);

            // Row 1: Saved Connections Dropdown
            GUILayout.BeginHorizontal();
            GUILayout.Label("Saved List:", GUILayout.Width(82));
            string dropdownLabel = $"{(savedList.Count > 0 ? canonicalPreview : "No saved connections")}   {(_termConnDropdownOpen ? "▲" : "▼")}";
            if (GUILayout.Button(dropdownLabel, GUILayout.Height(24), GUILayout.ExpandWidth(true)))
                _termConnDropdownOpen = !_termConnDropdownOpen;

            bool existsInSaved = previewValid && savedList.Exists(s => string.Equals(s, canonicalPreview, StringComparison.OrdinalIgnoreCase));
            GUI.enabled = !isAdminLocked && existsInSaved && cfg != null;
            if (GUILayout.Button("Remove", GUILayout.Width(72), GUILayout.Height(24)))
            {
                if (cfg.RemoveSavedConnection(canonicalPreview))
                {
                    RoomConfigService.Save(cfg);
                    _actionFeedback = $"Removed '{canonicalPreview}' from saved connections.";
                }
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            // Expandable Dropdown List of saved lu@hostname:port / hostname:port entries
            if (_termConnDropdownOpen)
            {
                GUILayout.Space(2);
                GUILayout.BeginVertical(GUI.skin.box);
                if (savedList.Count == 0)
                {
                    GUILayout.Label("  (No saved hosts yet — enter Host, Port, and optional LU below and click Save or Connect.)");
                }
                else
                {
                    float listHeight = Mathf.Min(140f, savedList.Count * 26f + 8f);
                    _termConnDropdownScroll = GUILayout.BeginScrollView(_termConnDropdownScroll, GUILayout.Height(listHeight));
                    for (int i = 0; i < savedList.Count; i++)
                    {
                        string entry = savedList[i];
                        bool isCurrent = previewValid && string.Equals(entry, canonicalPreview, StringComparison.OrdinalIgnoreCase);
                        GUI.backgroundColor = isCurrent ? new Color(0.28f, 0.58f, 0.92f) : Color.white;
                        if (GUILayout.Button(entry, GUILayout.Height(24)))
                        {
                            if (TerminalConnectionSpec.TryParse(entry, out var parsed, out _))
                            {
                                _termHostInput = parsed.Host;
                                _termPortInput = parsed.Port.ToString();
                                _termLuInput = parsed.LuName ?? "";
                            }
                            else
                            {
                                _termHostInput = entry;
                                _termPortInput = "3270";
                                _termLuInput = "";
                            }
                            _termConnDropdownOpen = false;
                            _actionFeedback = $"Selected saved connection: {entry}";
                        }
                        GUI.backgroundColor = Color.white;
                    }
                    GUILayout.EndScrollView();
                }
                GUILayout.EndVertical();
            }

            GUILayout.Space(6);

            // Row 2: Direct entry for Host (also accepts lu@host:port), Port, and optional LU
            GUILayout.BeginHorizontal();
            GUILayout.Label("Host:", GUILayout.Width(40));
            _termHostInput = GUILayout.TextField(_termHostInput ?? "", GUILayout.ExpandWidth(true));

            GUILayout.Space(8);
            GUILayout.Label("Port:", GUILayout.Width(36));
            _termPortInput = GUILayout.TextField(_termPortInput ?? "3270", GUILayout.Width(64));

            GUILayout.Space(8);
            GUILayout.Label("LU (optional):", GUILayout.Width(86));
            _termLuInput = GUILayout.TextField(_termLuInput ?? "", GUILayout.Width(130));
            GUILayout.EndHorizontal();

            GUILayout.Space(4);

            // Row 3: Canonical format preview + Save / Connect actions
            GUILayout.BeginHorizontal();
            GUILayout.Label($"Target: {canonicalPreview}", GUILayout.ExpandWidth(true));
            if (!isAdminLocked)
            {
                _termAutoSaveConnection = GUILayout.Toggle(_termAutoSaveConnection, " Save on Connect", GUILayout.Width(130));

                if (GUILayout.Button("Save to List", GUILayout.Width(96), GUILayout.Height(28)))
                {
                    if (!TryBuildConnectionSpecFromInputs(out var spec, out string err))
                    {
                        _actionFeedback = err;
                    }
                    else if (cfg != null)
                    {
                        string canonical = spec.FormatCanonical();
                        _termHostInput = spec.Host;
                        _termPortInput = spec.Port.ToString();
                        _termLuInput = spec.LuName ?? "";
                        cfg.AddOrUpdateSavedConnection(canonical);
                        RoomConfigService.Save(cfg);
                        _actionFeedback = $"Saved connection: {canonical}";
                    }
                }
            }

            GUI.backgroundColor = new Color(0.22f, 0.72f, 0.35f);
            if (GUILayout.Button("Connect", GUILayout.Width(100), GUILayout.Height(28)))
            {
                if (!TryBuildConnectionSpecFromInputs(out var spec, out string err))
                {
                    _actionFeedback = err;
                }
                else
                {
                    string canonical = spec.FormatCanonical();
                    _termHostInput = spec.Host;
                    _termPortInput = spec.Port.ToString();
                    _termLuInput = spec.LuName ?? "";
                    _termConnDropdownOpen = false;

                    if (!isAdminLocked && _termAutoSaveConnection && cfg != null)
                    {
                        cfg.AddOrUpdateSavedConnection(canonical);
                        RoomConfigService.Save(cfg);
                    }

                    term.SetCustomConnectionTarget(spec.Host, spec.Port, spec.LuName);
                    _ = ConnectJ3270Async(term);
                }
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Label("Tip: You may enter Host / Port / optional LU separately, or paste lu@hostname:port (or hostname:port) into Host.");
            GUILayout.EndVertical();

            GUILayout.Space(6);
            string statusLine = session != null && !string.IsNullOrWhiteSpace(session.StatusMessage)
                ? session.StatusMessage
                : "Unconnected";
            GUILayout.TextArea(
                "  j3270 — IBM 3279 / 3179G COLOR GRAPHICS DISPLAY STATION (UNCONNECTED)\n" +
                "  =====================================================================\n" +
                $"  Device CUU     : {term.CuuAddress}\n" +
                $"  Target         : {canonicalPreview}\n" +
                $"  Status         : {statusLine}\n\n" +
                "  Choose a saved host from the dropdown above or type a new Host, Port,\n" +
                "  and optional LU name, then click Connect.",
                _monoStyle, GUILayout.ExpandHeight(true));
        }

        private void DrawModelButton(Terminal3279Unit term, string label, int altRows, int altCols)
        {
            var s = term.BuiltInSession;
            var cfg = RoomDeviceManager.Instance?.Config;
            bool selected;
            if (s != null)
            {
                selected = s.Screen.AlternateRows == altRows && s.Screen.AlternateCols == altCols;
            }
            else if (cfg != null && cfg.TryGetSavedTerminalModel(term.CuuAddress, out int savedR, out int savedC))
            {
                selected = savedR == altRows && savedC == altCols;
            }
            else
            {
                selected = altRows == 24 && altCols == 80;
            }

            if (selected)
                GUI.backgroundColor = new Color(0.28f, 0.58f, 0.92f);
            if (GUILayout.Button(label, GUILayout.Width(68), GUILayout.Height(26)))
            {
                s?.SetTerminalModel(altRows, altCols);
                if (!term.IsMvsConsole && cfg != null)
                {
                    cfg.SetSavedTerminalModel(term.CuuAddress, altRows, altCols);
                    RoomConfigService.Save(cfg);
                }
                if (term.IsBuiltInConnected)
                    _ = ConnectJ3270Async(term);
            }
            GUI.backgroundColor = Color.white;
        }

        private void DrawIndFileTransferDrawer(J3270Session session)
        {
            var ft = session.FileTransfer;
            GUILayout.Space(3);
            GUILayout.BeginVertical(_hudBadgeStyle);

            // Row 1: Direction, Host OS, Transfer Mode, Exist Action, Start/Cancel
            GUILayout.BeginHorizontal();
            GUILayout.Label("IND$FILE:", _subHeaderStyle, GUILayout.Width(68));

            GUI.backgroundColor = !_ftIsSend ? new Color(0.25f, 0.65f, 0.95f) : Color.white;
            if (GUILayout.Button("Receive (GET)", GUILayout.Width(96))) _ftIsSend = false;
            GUI.backgroundColor = _ftIsSend ? new Color(0.92f, 0.58f, 0.22f) : Color.white;
            if (GUILayout.Button("Send (PUT)", GUILayout.Width(86))) _ftIsSend = true;
            GUI.backgroundColor = Color.white;

            GUILayout.Space(8);
            string[] hosts = { "TSO", "CMS", "CICS" };
            for (int i = 0; i < hosts.Length; i++)
            {
                GUI.backgroundColor = _ftHostSystemIdx == i ? new Color(0.28f, 0.58f, 0.92f) : Color.white;
                if (GUILayout.Button(hosts[i], GUILayout.Width(44))) _ftHostSystemIdx = i;
            }
            GUI.backgroundColor = Color.white;

            GUILayout.Space(8);
            GUI.backgroundColor = !_ftIsBinary ? new Color(0.25f, 0.72f, 0.45f) : Color.white;
            if (GUILayout.Button("ASCII+CRLF", GUILayout.Width(84))) _ftIsBinary = false;
            GUI.backgroundColor = _ftIsBinary ? new Color(0.25f, 0.72f, 0.45f) : Color.white;
            if (GUILayout.Button("Binary", GUILayout.Width(58))) _ftIsBinary = true;
            GUI.backgroundColor = Color.white;

            GUILayout.Space(8);
            _ftIsAppend = GUILayout.Toggle(_ftIsAppend, "Append", GUILayout.Width(66));

            GUILayout.FlexibleSpace();
            if (ft != null && ft.IsTransferActive)
            {
                GUI.backgroundColor = new Color(0.90f, 0.28f, 0.25f);
                if (GUILayout.Button("Cancel Transfer", GUILayout.Width(120), GUILayout.Height(24)))
                {
                    ft.Cancel();
                    _actionFeedback = "Cancelling IND$FILE transfer...";
                }
                GUI.backgroundColor = Color.white;
            }
            else
            {
                GUI.backgroundColor = new Color(0.22f, 0.78f, 0.38f);
                if (GUILayout.Button(_ftIsSend ? "Upload to Host" : "Download to PC", GUILayout.Width(126), GUILayout.Height(24)))
                {
                    GUI.FocusControl(null);
                    var ftCfg = new FTConfig
                    {
                        HostFilename = _ftHostDataset ?? "",
                        LocalFilename = _ftLocalPath ?? "",
                        Direction = _ftIsSend ? FTConfig.TransferDirection.Send : FTConfig.TransferDirection.Receive,
                        HostType = _ftHostSystemIdx == 1 ? FTConfig.HostSystem.Cms : _ftHostSystemIdx == 2 ? FTConfig.HostSystem.Cics : FTConfig.HostSystem.Tso,
                        Mode = _ftIsBinary ? FTConfig.TransferMode.Binary : FTConfig.TransferMode.Ascii,
                        CrHandling = _ftIsBinary ? FTConfig.CrAction.Keep : FTConfig.CrAction.Remove,
                        Exists = _ftIsAppend ? FTConfig.ExistAction.Append : FTConfig.ExistAction.Replace
                    };
                    if (_ftIsSend && !string.IsNullOrWhiteSpace(_ftExtraOptions))
                        ftCfg.ParseOptions(_ftExtraOptions);

                    string err = ft?.StartTransfer(ftCfg);
                    _actionFeedback = err ?? $"IND$FILE started ({ft?.StatusMessage})";
                }
                GUI.backgroundColor = Color.white;
            }
            GUILayout.EndHorizontal();

            // Row 2: Host Dataset & Local File Path
            GUILayout.BeginHorizontal();
            GUILayout.Label("Host DSN:", GUILayout.Width(68));
            GUI.SetNextControlName("FtHostField");
            _ftHostDataset = GUILayout.TextField(_ftHostDataset ?? "", GUILayout.Width(250));

            GUILayout.Space(8);
            GUILayout.Label("Local File:", GUILayout.Width(64));
            GUI.SetNextControlName("FtLocalField");
            _ftLocalPath = GUILayout.TextField(_ftLocalPath ?? "", GUILayout.ExpandWidth(true));

            if (GUILayout.Button("Folder", GUILayout.Width(56)))
            {
                try
                {
                    string dir = Path.GetDirectoryName(_ftLocalPath);
                    if (string.IsNullOrEmpty(dir))
                        dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Transfers"));
                    Directory.CreateDirectory(dir);
                    System.Diagnostics.Process.Start("explorer.exe", $"\"{dir}\"");
                }
                catch { }
            }
            GUILayout.EndHorizontal();

            // Row 3: Upload DCB/SPACE options (only when Send PUT is selected) + live status
            GUILayout.BeginHorizontal();
            if (_ftIsSend)
            {
                GUILayout.Label("PUT Opts:", GUILayout.Width(68));
                GUI.SetNextControlName("FtOptsField");
                _ftExtraOptions = GUILayout.TextField(_ftExtraOptions ?? "", GUILayout.Width(350));
                GUILayout.Space(8);
            }
            GUILayout.Label($"Transfer Status: {(ft != null ? ft.StatusMessage : "Idle")}");
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
        }

        private static void HandleCrtPointerClick(Rect crtRect, Terminal3279Unit term)
        {
            var e = Event.current;
            if (e == null || e.type != EventType.MouseDown || !crtRect.Contains(e.mousePosition))
                return;

            GUI.FocusControl(null);
            var tex = term.BuiltInScreenTexture;
            var session = term.BuiltInSession;
            if (tex == null || session == null || tex.width <= 0 || tex.height <= 0)
                return;

            // Compute actual ScaleToFit inner rectangle inside crtRect
            float texAspect = (float)tex.width / tex.height;
            float rectAspect = crtRect.width / Mathf.Max(1f, crtRect.height);
            Rect fitted;
            if (rectAspect > texAspect)
            {
                float w = crtRect.height * texAspect;
                fitted = new Rect(crtRect.x + (crtRect.width - w) * 0.5f, crtRect.y, w, crtRect.height);
            }
            else
            {
                float h = crtRect.width / texAspect;
                fitted = new Rect(crtRect.x, crtRect.y + (crtRect.height - h) * 0.5f, crtRect.width, h);
            }

            if (!fitted.Contains(e.mousePosition))
                return;

            int rows = session.Screen.Rows;
            float activeHeightFraction = (float)rows / (rows + 1); // exclude OIA status row at bottom
            float relX = (e.mousePosition.x - fitted.x) / Mathf.Max(1f, fitted.width);
            float relYTotal = (e.mousePosition.y - fitted.y) / Mathf.Max(1f, fitted.height);
            if (relYTotal >= activeHeightFraction)
                return;

            float normY = relYTotal / activeHeightFraction;
            int btn = e.button == 1 ? 2 : 1;
            session.HandleScreenPointerClick(relX, normY, btn, transmitGraphicPick: true, shift: e.shift, ctrl: e.control);
            e.Use();
        }

        private async System.Threading.Tasks.Task ConnectJ3270Async(Terminal3279Unit term)
        {
            _actionFeedback = $"Connecting built-in j3270 to {term.FormatActiveConnectionSpec()}...";
            _actionFeedback = await term.ConnectBuiltInJ3270Async();
        }

        private static void HandleJ3270KeyboardInput(Terminal3279Unit term)
        {
            var e = Event.current;
            if (e == null || e.type != EventType.KeyDown || term.BuiltInSession == null)
                return;

            var session = term.BuiltInSession;
            int pfShiftOffset = e.shift ? 12 : 0;

            switch (e.keyCode)
            {
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                case KeyCode.RightControl:
                    session.SendEnter();
                    e.Use();
                    return;
                case KeyCode.Tab:
                    if (e.shift) session.Screen.BackTab();
                    else session.Screen.TabNext();
                    e.Use();
                    return;
                case KeyCode.Home:
                    session.Screen.Home();
                    e.Use();
                    return;
                case KeyCode.End:
                    session.Screen.EraseEof();
                    e.Use();
                    return;
                case KeyCode.Insert:
                    session.Screen.ToggleInsertMode();
                    e.Use();
                    return;
                case KeyCode.Delete:
                    session.Screen.DeleteChar();
                    e.Use();
                    return;
                case KeyCode.Backspace:
                    session.Screen.Backspace();
                    e.Use();
                    return;
                case KeyCode.PageUp:
                    session.SendPf(7);
                    e.Use();
                    return;
                case KeyCode.PageDown:
                    session.SendPf(8);
                    e.Use();
                    return;
                case KeyCode.UpArrow:
                    session.Screen.MoveCursor(-1, 0);
                    e.Use();
                    return;
                case KeyCode.DownArrow:
                    session.Screen.MoveCursor(1, 0);
                    e.Use();
                    return;
                case KeyCode.LeftArrow:
                    session.Screen.MoveCursor(0, -1);
                    e.Use();
                    return;
                case KeyCode.RightArrow:
                    session.Screen.MoveCursor(0, 1);
                    e.Use();
                    return;
                case KeyCode.F1: session.SendPf(1 + pfShiftOffset); e.Use(); return;
                case KeyCode.F2: session.SendPf(2 + pfShiftOffset); e.Use(); return;
                case KeyCode.F3: session.SendPf(3 + pfShiftOffset); e.Use(); return;
                case KeyCode.F4: session.SendPf(4 + pfShiftOffset); e.Use(); return;
                case KeyCode.F5: session.SendPf(5 + pfShiftOffset); e.Use(); return;
                case KeyCode.F6: session.SendPf(6 + pfShiftOffset); e.Use(); return;
                case KeyCode.F7: session.SendPf(7 + pfShiftOffset); e.Use(); return;
                case KeyCode.F8: session.SendPf(8 + pfShiftOffset); e.Use(); return;
                case KeyCode.F9: session.SendPf(9 + pfShiftOffset); e.Use(); return;
                case KeyCode.F10: session.SendPf(10 + pfShiftOffset); e.Use(); return;
                case KeyCode.F11: session.SendPf(11 + pfShiftOffset); e.Use(); return;
                case KeyCode.F12: session.SendPf(12 + pfShiftOffset); e.Use(); return;
            }

            if (e.character >= 0x20 && e.character <= 0x7E)
            {
                session.Screen.TypeAsciiChar(e.character);
                e.Use();
            }
        }

        private void DrawStartupProgressModal()
        {
            float w = Mathf.Min(600, Screen.width - 60);
            float h = 195f;
            var rect = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            GUILayout.BeginArea(rect, _boxStyle);
            GUILayout.Label("Starting Hercules Mainframe...", _headerStyle);
            GUILayout.Space(8);
            string msg = RoomDeviceManager.Instance != null && !string.IsNullOrEmpty(RoomDeviceManager.Instance.StartupStatusMessage)
                ? RoomDeviceManager.Instance.StartupStatusMessage
                : "Checking Hercules status...";
            GUILayout.Label(msg, _subHeaderStyle);
            GUILayout.Space(6);
            GUILayout.Label("Waiting for Hercules web interface to respond (up to 30 seconds).");
            GUILayout.Space(12);

            GUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.24f, 0.60f, 0.85f);
            if (GUILayout.Button("Cancel & Open Settings", GUILayout.Height(32)))
            {
                RoomDeviceManager.Instance?.CancelStartup();
                _activeDevice = null;
                _showSettings = true;
                _actionFeedback = "Startup cancelled — update your Hercules URL, System Dir, or Launch Command below.";
                var current = RoomDeviceManager.Instance != null ? RoomDeviceManager.Instance.Config : new RoomConfig();
                _editConfig = JsonUtility.FromJson<RoomConfig>(JsonUtility.ToJson(current));
                SyncPdfOffsetInputsFromEditConfig();
                _detectedTk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
                ComputerRoomUiState.SetPanelOpen(true);
            }
            GUI.backgroundColor = new Color(0.85f, 0.28f, 0.25f);
            if (GUILayout.Button("Exit", GUILayout.Width(90), GUILayout.Height(32)))
                ExitSimulationOnly();
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        private void DrawStartupFailedModal()
        {
            float w = Mathf.Min(650, Screen.width - 60);
            float h = 250f;
            var rect = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            GUILayout.BeginArea(rect, _boxStyle);
            GUILayout.Label("Hercules Web Interface Did Not Respond", _headerStyle);
            GUILayout.Space(8);
            string err = RoomDeviceManager.Instance != null ? RoomDeviceManager.Instance.StartupFailureMessage : "Timed out waiting for Hercules.";
            GUILayout.Label(err, _subHeaderStyle);
            GUILayout.Space(6);
            GUILayout.Label("Open Settings to verify your Hercules HTTP URL, System Dir, or Launch Command, or continue offline.");
            GUILayout.Label($"Config file: {RoomConfigService.ConfigFilePath}");
            GUILayout.Space(14);

            GUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.18f, 0.72f, 0.38f);
            if (GUILayout.Button("Open Settings", GUILayout.Height(36)))
            {
                RoomDeviceManager.Instance?.ClearStartupFailure();
                _activeDevice = null;
                _showSettings = true;
                _actionFeedback = "Adjust your Hercules URL, System Dir, or Launch Command and click Save & Discover.";
                var current = RoomDeviceManager.Instance != null ? RoomDeviceManager.Instance.Config : new RoomConfig();
                _editConfig = JsonUtility.FromJson<RoomConfig>(JsonUtility.ToJson(current));
                SyncPdfOffsetInputsFromEditConfig();
                _detectedTk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
                ComputerRoomUiState.SetPanelOpen(true);
            }
            GUI.backgroundColor = new Color(0.24f, 0.60f, 0.85f);
            if (GUILayout.Button("Retry (30s)", GUILayout.Width(115), GUILayout.Height(36)))
            {
                ComputerRoomUiState.SetPanelOpen(false);
                _ = RoomDeviceManager.Instance.RunStartupConnectionFlowAsync();
            }
            GUI.backgroundColor = new Color(0.82f, 0.62f, 0.18f);
            if (GUILayout.Button("Continue Offline", GUILayout.Width(135), GUILayout.Height(36)))
            {
                RoomDeviceManager.Instance?.ClearStartupFailure();
                if (RoomDeviceManager.Instance != null)
                {
                    var offlineCfg = JsonUtility.FromJson<RoomConfig>(JsonUtility.ToJson(RoomDeviceManager.Instance.Config));
                    offlineCfg.UseOfflineSimulation = true;
                    RoomDeviceManager.Instance.SaveAndApplyConfig(offlineCfg);
                    _ = SyncHerculesNowAsync();
                }
                ComputerRoomUiState.SetPanelOpen(false);
            }
            GUI.backgroundColor = new Color(0.85f, 0.28f, 0.25f);
            if (GUILayout.Button("Exit", GUILayout.Width(80), GUILayout.Height(36)))
                ExitSimulationOnly();
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        private void DrawFirstRunWizard()
        {
            float w = Mathf.Min(840, Screen.width - 40);
            float h = Mathf.Min(660, Screen.height - 50);
            var rect = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            GUILayout.BeginArea(rect, _boxStyle);
            GUILayout.Label("Welcome to IBM Mainframe Computer Room — First-Time Setup", _headerStyle);
            GUILayout.Space(4);

            bool hasTk5 = !string.IsNullOrEmpty(_detectedTk5Dir);
            if (hasTk5)
            {
                string bundleName = BundledTk5Launcher.GetBundledSystemDisplayName(_detectedTk5Dir);
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label($"Bundled {bundleName} Detected: {_detectedTk5Dir}", _subHeaderStyle);
                GUILayout.Label($"Start Hercules ({bundleName}) automatically with zero manual configuration (HTTP 127.0.0.1:8038, TN3270 :3270).");
                GUILayout.Space(4);
                GUI.enabled = !_isStartingTk5;
                GUI.backgroundColor = new Color(0.18f, 0.72f, 0.38f);
                if (GUILayout.Button(_isStartingTk5 ? $"Starting {bundleName} Hercules..." : $"Start Bundled {bundleName} & Enter Room (Recommended)", GUILayout.Height(38)))
                {
                    _ = StartBundledTk5AndConnectAsync(_detectedTk5Dir, closeWizard: true);
                }
                GUI.backgroundColor = Color.white;
                GUI.enabled = true;
                GUILayout.EndVertical();
                GUILayout.Space(6);
            }

            GUILayout.Label("Or configure your Hercules connection and local directories below:");
            GUILayout.Space(4);

            _wizardScroll = GUILayout.BeginScrollView(_wizardScroll, false, false, GUILayout.ExpandHeight(true));
            _editConfig.HerculesBaseUrl = LabeledField("Hercules HTTP URL:", _editConfig.HerculesBaseUrl);
            _editConfig.BasicAuthUsername = LabeledField("HTTP Auth User (opt):", _editConfig.BasicAuthUsername);
            _editConfig.BasicAuthPassword = LabeledField("HTTP Auth Pass (opt):", _editConfig.BasicAuthPassword);
            _editConfig.BundledHerculesDirectory = LabeledPathField("Hercules System Dir:", _editConfig.BundledHerculesDirectory, isFolder: true, "Select Hercules System Directory");
            string pickedWizardCmd = LabeledPathField("Hercules Launch Cmd:", _editConfig.HerculesLaunchCommand, isFolder: false, "Select Hercules Startup Script or Executable", "bat,cmd,exe,sh", _editConfig.BundledHerculesDirectory);
            if (pickedWizardCmd != _editConfig.HerculesLaunchCommand)
            {
                _editConfig.HerculesLaunchCommand = pickedWizardCmd;
                if (string.IsNullOrWhiteSpace(_editConfig.BundledHerculesDirectory) && System.IO.File.Exists(pickedWizardCmd))
                    _editConfig.BundledHerculesDirectory = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(pickedWizardCmd)) ?? "";
            }
            _editConfig.FlashbackPrinterUrl = LabeledField("Flashback URL (opt):", _editConfig.FlashbackPrinterUrl);
            _editConfig.TapeDirectory = LabeledPathField("Tape Dir (.aws/.het):", _editConfig.TapeDirectory, isFolder: true, "Select Tape Directory");
            _editConfig.CardReaderDirectory = LabeledPathField("Card Reader Dir:", _editConfig.CardReaderDirectory, isFolder: true, "Select Card Reader Directory");
            _editConfig.CardPunchDirectory = LabeledPathField("Card Punch Dir:", _editConfig.CardPunchDirectory, isFolder: true, "Select Card Punch Directory");
            _editConfig.PrinterOutputDirectory = LabeledPathField("Printer Output Dir:", _editConfig.PrinterOutputDirectory, isFolder: true, "Select Printer Output Directory");
            _editConfig.PdfOutputDirectory = LabeledPathField("PDF Output Dir:", _editConfig.PdfOutputDirectory, isFolder: true, "Select Generated PDF Output Directory");
            _editConfig.ManualsDirectory = LabeledPathField("Manuals / Docs Dir:", _editConfig.ManualsDirectory, isFolder: true, "Select Reference Manuals Directory (.pdf, .txt, .md)");

            GUILayout.Space(6);
            _editConfig.AutoConnectJ3270OnStart = GUILayout.Toggle(_editConfig.AutoConnectJ3270OnStart, " Auto-connect built-in j3270 3279 terminals on startup");
            _editConfig.AutoGeneratePrinterPdfs = GUILayout.Toggle(_editConfig.AutoGeneratePrinterPdfs, " Auto-generate Greenbar/Bluebar PDFs for system line printers (1403/3211)");
            GUILayout.EndScrollView();

            if (!string.IsNullOrEmpty(_actionFeedback))
            {
                GUILayout.Space(6);
                GUILayout.Label(_actionFeedback, _subHeaderStyle);
            }

            GUILayout.Space(10);
            GUI.enabled = !_isStartingTk5;
            GUILayout.BeginHorizontal();
            GUI.backgroundColor = hasTk5 ? new Color(0.28f, 0.55f, 0.85f) : new Color(0.22f, 0.72f, 0.35f);
            if (GUILayout.Button("Connect to Custom Hercules", GUILayout.Height(36)))
            {
                _editConfig.FirstRunCompleted = true;
                _editConfig.UseOfflineSimulation = string.IsNullOrWhiteSpace(_editConfig.HerculesBaseUrl);
                _editConfig.EnsurePlatformDefaults();
                RoomDeviceManager.Instance.SaveAndApplyConfig(_editConfig);
                _showFirstRunWizard = false;
                ComputerRoomUiState.SetPanelOpen(false);
                _ = SyncHerculesNowAsync();
            }
            GUI.backgroundColor = Color.white;

            if (GUILayout.Button("Load Config (.json)...", GUILayout.Width(155), GUILayout.Height(36)))
            {
                string picked = NativeFileBrowser.PickFile("Load Computer Room Configuration (.json)", Application.persistentDataPath, "json");
                if (!string.IsNullOrWhiteSpace(picked))
                {
                    var loaded = RoomConfigService.LoadFromPath(picked, out string err);
                    if (loaded != null)
                    {
                        _editConfig = loaded;
                        SyncPdfOffsetInputsFromEditConfig();
                        _detectedTk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
                        _actionFeedback = $"Loaded config from {Path.GetFileName(picked)}. Click 'Connect to Custom Hercules' to apply.";
                    }
                    else
                    {
                        _actionFeedback = err ?? "Failed to load configuration file.";
                    }
                }
            }

            if (GUILayout.Button("Reset to Factory Defaults", GUILayout.Width(175), GUILayout.Height(36)))
            {
                _editConfig = RoomConfig.CreateFactoryDefaults(firstRunCompleted: false);
                _detectedTk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
                _actionFeedback = "Reset fields to factory mvs-tk5 defaults.";
            }

            if (GUILayout.Button("Run Without Hercules (Offline)", GUILayout.Width(210), GUILayout.Height(36)))
            {
                _editConfig.FirstRunCompleted = true;
                _editConfig.UseOfflineSimulation = true;
                _editConfig.EnsurePlatformDefaults();
                RoomDeviceManager.Instance.SaveAndApplyConfig(_editConfig);
                _showFirstRunWizard = false;
                ComputerRoomUiState.SetPanelOpen(false);
                _ = SyncHerculesNowAsync();
            }
            GUI.backgroundColor = new Color(0.85f, 0.28f, 0.25f);
            if (GUILayout.Button("Exit", GUILayout.Width(72), GUILayout.Height(36)))
                ExitSimulationOnly();
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();
            GUI.enabled = true;

            GUILayout.EndArea();
        }

        private void DrawSettingsWindow()
        {
            float w = Mathf.Min(860, Screen.width - 40);
            float h = Mathf.Min(680, Screen.height - 50);
            var rect = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);

            GUILayout.BeginArea(rect, _boxStyle);
            GUILayout.BeginHorizontal();
            string activeProfLabel = string.IsNullOrWhiteSpace(_editConfig?.ProfileName) ? "Default" : _editConfig.ProfileName;
            GUILayout.Label($"Computer Room Settings  •  Profile: {activeProfLabel}", _headerStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Close", GUILayout.Width(90)))
                CloseAllPanels();
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            int prevTab = _settingsTab;
            _settingsTab = GUILayout.Toolbar(
                _settingsTab,
                new[] { "Profiles", "Hercules & Dirs", "Printer PDFs & OS", "Audio", "Saved Terminals" },
                GUILayout.Height(28));
            if (_settingsTab != prevTab)
            {
                _settingsScroll = Vector2.zero;
                if (_settingsTab == 0)
                    _cachedProfiles = RoomProfileService.ListProfiles(RoomDeviceManager.Instance?.Config);
            }

            GUILayout.Space(6);
            _settingsScroll = GUILayout.BeginScrollView(_settingsScroll, false, false, GUILayout.ExpandHeight(true));

            if (_settingsTab == 0)
            {
                DrawProfilesSection();
            }
            else if (_settingsTab == 1)
            {
                bool remoteToggle = GUILayout.Toggle(_editConfig.IsRemoteProfile, " Remote-Only Hercules Profile (no local mainframe directory / launch script)");
                if (remoteToggle != _editConfig.IsRemoteProfile)
                {
                    _editConfig.IsRemoteProfile = remoteToggle;
                    if (remoteToggle)
                    {
                        _editConfig.BundledHerculesDirectory = "";
                        _editConfig.HerculesLaunchCommand = "";
                    }
                }
                GUILayout.Space(4);
                _editConfig.HerculesBaseUrl = LabeledField("Hercules HTTP URL:", _editConfig.HerculesBaseUrl);
                _editConfig.BasicAuthUsername = LabeledField("HTTP Auth User (opt):", _editConfig.BasicAuthUsername);
                _editConfig.BasicAuthPassword = LabeledField("HTTP Auth Pass (opt):", _editConfig.BasicAuthPassword);
                _editConfig.BundledHerculesDirectory = LabeledPathField("Hercules System Dir:", _editConfig.BundledHerculesDirectory, isFolder: true, "Select Hercules System Directory (MVS TK5, VM/370, etc.)");
                string pickedCmd = LabeledPathField("Hercules Launch Cmd:", _editConfig.HerculesLaunchCommand, isFolder: false, "Select Hercules Startup Script or Executable", "bat,cmd,exe,sh", _editConfig.BundledHerculesDirectory);
                if (pickedCmd != _editConfig.HerculesLaunchCommand)
                {
                    _editConfig.HerculesLaunchCommand = pickedCmd;
                    if (string.IsNullOrWhiteSpace(_editConfig.BundledHerculesDirectory) && System.IO.File.Exists(pickedCmd))
                        _editConfig.BundledHerculesDirectory = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(pickedCmd)) ?? "";
                }
                _editConfig.TapeDirectory = LabeledPathField("Tape Dir (.aws/.het):", _editConfig.TapeDirectory, isFolder: true, "Select Tape Directory");
                _editConfig.CardReaderDirectory = LabeledPathField("Card Reader Dir:", _editConfig.CardReaderDirectory, isFolder: true, "Select Card Reader Directory");
                _editConfig.CardPunchDirectory = LabeledPathField("Card Punch Dir:", _editConfig.CardPunchDirectory, isFolder: true, "Select Card Punch Directory");
                _editConfig.PrinterOutputDirectory = LabeledPathField("Printer Output Dir:", _editConfig.PrinterOutputDirectory, isFolder: true, "Select Printer Output Directory");
                _editConfig.ManualsDirectory = LabeledPathField("Manuals / Docs Dir:", _editConfig.ManualsDirectory, isFolder: true, "Select Reference Manuals Directory (.pdf, .txt, .md)");
                _editConfig.FlashbackPrinterUrl = LabeledField("Flashback Web URL:", _editConfig.FlashbackPrinterUrl);
                _editConfig.ExternalTerminalPath = LabeledPathField("Optional External Term:", _editConfig.ExternalTerminalPath, isFolder: false, "Select External 3270 Terminal Executable", "exe,bat,cmd");
                _editConfig.ExternalTerminalArgs = LabeledField("External Term Args:", _editConfig.ExternalTerminalArgs);

                GUILayout.Space(6);
                GUILayout.BeginHorizontal();
                GUILayout.Label("SCP Prefix Character:", GUILayout.Width(175));
                bool isSlash = _editConfig.ScpPrefix != ".";
                GUI.backgroundColor = isSlash ? new Color(0.24f, 0.56f, 0.86f) : Color.white;
                if (GUILayout.Button("/  (Slash — TK5 / VM)", GUILayout.Height(24)))
                    _editConfig.ScpPrefix = "/";
                GUI.backgroundColor = !isSlash ? new Color(0.24f, 0.56f, 0.86f) : Color.white;
                if (GUILayout.Button(".  (Period — Hercules Default / z/OS)", GUILayout.Height(24)))
                    _editConfig.ScpPrefix = ".";
                GUI.backgroundColor = Color.white;
                GUILayout.EndHorizontal();

                GUILayout.Space(4);
                GUILayout.BeginHorizontal();
                GUILayout.Label("Data Center Era:", GUILayout.Width(175));
                string curEra = string.IsNullOrWhiteSpace(_editConfig.HardwareEra) ? "Auto" : _editConfig.HardwareEra;
                string[] eraKeys = { "Auto", "System370", "zEnterprise" };
                string[] eraLabels = { "Auto (by Arch)", "Classic S/370", "Modern zEnterprise" };
                for (int ei = 0; ei < eraKeys.Length; ei++)
                {
                    bool sel = string.Equals(curEra, eraKeys[ei], StringComparison.OrdinalIgnoreCase);
                    GUI.backgroundColor = sel ? new Color(0.24f, 0.56f, 0.86f) : Color.white;
                    if (GUILayout.Button(eraLabels[ei], GUILayout.Height(24)))
                        _editConfig.HardwareEra = eraKeys[ei];
                }
                GUI.backgroundColor = Color.white;
                GUILayout.EndHorizontal();
                _editConfig.AllowEnableShCmdOpt = GUILayout.Toggle(_editConfig.AllowEnableShCmdOpt, " Allow enabling Hercules SHCMDOPT on connect (for remote dasdinit64 / hetinit)");
                _editConfig.AutoMount3494Tapes = GUILayout.Toggle(_editConfig.AutoMount3494Tapes, " Auto-mount 3590 tapes in IBM 3494 Library on IEF233A / IEC501A");
                _editConfig.AutoConnectJ3270OnStart = GUILayout.Toggle(_editConfig.AutoConnectJ3270OnStart, " Auto-connect built-in j3270 terminals on startup (live 3D CRT screens)");
                _editConfig.UseOfflineSimulation = GUILayout.Toggle(_editConfig.UseOfflineSimulation, " Force Offline Simulation Mode (do not connect to Hercules HTTP)");
                _editConfig.KeepShowcaseLayoutWhenSynced = GUILayout.Toggle(_editConfig.KeepShowcaseLayoutWhenSynced, " Keep showcase cabinets visible when Hercules has fewer devices");
            }
            else if (_settingsTab == 2)
            {
                DrawPrinterPdfSettingsSection();
            }
            else if (_settingsTab == 3)
            {
                DrawAudioSettingsSection();
            }
            else
            {
                DrawAdminSavedConnectionsSection();
            }

            GUILayout.EndScrollView();
            GUILayout.Space(8);
            string tk5Candidate = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
            bool canLaunchCustom = BundledTk5Launcher.CanLaunchHercules(_editConfig.BundledHerculesDirectory, _editConfig.HerculesLaunchCommand);
            if (canLaunchCustom || !string.IsNullOrEmpty(tk5Candidate))
            {
                bool herculesAlreadyConnected =
                    RoomDeviceManager.Instance != null &&
                    RoomDeviceManager.Instance.Client != null &&
                    !RoomDeviceManager.Instance.Client.IsSimulated &&
                    RoomDeviceManager.Instance.LatestSnapshot != null &&
                    RoomDeviceManager.Instance.LatestSnapshot.Connected;

                string launchDir = canLaunchCustom ? _editConfig.BundledHerculesDirectory : tk5Candidate;
                string launchCmd = BundledTk5Launcher.ResolveLaunchCommand(launchDir, _editConfig.HerculesLaunchCommand);
                string btnLabel = herculesAlreadyConnected
                    ? $"Hercules Already Running & Connected ({_editConfig.HerculesBaseUrl})"
                    : (_isStartingTk5
                        ? $"Starting Hercules ({launchCmd})..."
                        : $"Start & Connect Hercules ({launchCmd})");

                GUI.enabled = !_isStartingTk5 && !herculesAlreadyConnected;
                GUI.backgroundColor = herculesAlreadyConnected
                    ? new Color(0.28f, 0.42f, 0.34f)
                    : new Color(0.18f, 0.72f, 0.38f);
                if (GUILayout.Button(btnLabel, GUILayout.Height(32)) && !herculesAlreadyConnected)
                {
                    _ = StartBundledTk5AndConnectAsync(launchDir, closeWizard: false, applyTk5Defaults: !canLaunchCustom);
                }
                GUI.backgroundColor = Color.white;
                GUI.enabled = true;
                GUILayout.Space(6);
            }

            GUILayout.BeginHorizontal();
            GUI.enabled = !_isStartingTk5;
            if (GUILayout.Button("Save & Discover Devices from Hercules", GUILayout.Height(34)))
            {
                RoomDeviceManager.Instance.SaveAndApplyConfig(_editConfig);
                _ = SyncHerculesNowAsync();
            }
            if (GUILayout.Button("Load Config...", GUILayout.Width(110), GUILayout.Height(34)))
            {
                string picked = NativeFileBrowser.PickFile("Load Computer Room Configuration (.json)", Application.persistentDataPath, "json");
                if (!string.IsNullOrWhiteSpace(picked))
                {
                    var loaded = RoomConfigService.LoadFromPath(picked, out string err);
                    if (loaded != null)
                    {
                        loaded.FirstRunCompleted = true;
                        _editConfig = loaded;
                        SyncPdfOffsetInputsFromEditConfig();
                        _detectedTk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
                        _actionFeedback = $"Loaded '{Path.GetFileName(picked)}'. Click 'Save & Discover Devices from Hercules' to apply.";
                    }
                    else
                    {
                        _actionFeedback = err ?? "Failed to load configuration file.";
                    }
                }
            }
            if (GUILayout.Button("Reset to Factory Defaults", GUILayout.Width(175), GUILayout.Height(34)))
            {
                _editConfig = RoomConfig.CreateFactoryDefaults(firstRunCompleted: true);
                SyncPdfOffsetInputsFromEditConfig();
                _detectedTk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
                _actionFeedback = "Reset to factory mvs-tk5 defaults. Click 'Save & Discover Devices from Hercules' to apply.";
            }
            GUI.enabled = true;
            if (GUILayout.Button("Cancel", GUILayout.Width(80), GUILayout.Height(34)))
                CloseAllPanels();
            GUI.backgroundColor = new Color(0.85f, 0.28f, 0.25f);
            GamepadPromptHelper.GetControllerLabels(out _, out _, out _, out bool settingsHasPad);
            string settingsExitLabel = settingsHasPad ? "Exit Computer Room (X)" : "Exit Computer Room";
            if (GUILayout.Button(settingsExitLabel, GUILayout.Width(settingsHasPad ? 175 : 150), GUILayout.Height(34)))
                ExitSimulationOnly();
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            GUILayout.Label("Note: Exiting closes this 3D viewer only — your Hercules instance remains running.");

            if (!string.IsNullOrEmpty(_actionFeedback))
            {
                GUILayout.Space(8);
                GUILayout.Label(_actionFeedback, _subHeaderStyle);
            }

            GUILayout.EndArea();
        }

        private void SyncPdfOffsetInputsFromEditConfig()
        {
            if (_editConfig == null) return;
            var prof = MainframeOsProfiles.Parse(_editConfig.MainframeOs);
            float fl = _editConfig.PdfFirstLineOffset >= 0f ? _editConfig.PdfFirstLineOffset : prof.DefaultFirstLinePt;
            _settingsFirstLineInput = fl.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            _settingsLinesPerPageInput = (_editConfig.PdfLinesPerPage > 0 ? _editConfig.PdfLinesPerPage : prof.DefaultLinesPerPage).ToString();
        }

        private void DrawProfilesSection()
        {
            GUILayout.Label("System & Connection Profiles", _subHeaderStyle);
            GUILayout.Label("Switch a single Computer Room installation between local mainframe folders (TK5, VM/370-CE) and remote Hercules servers (e.g. z/OS ADCD) with zero separate installs.");
            GUILayout.Space(6);

            string activeName = RoomDeviceManager.Instance?.Config?.ProfileName ?? "Default";
            if (_cachedProfiles == null || _cachedProfiles.Count == 0)
                _cachedProfiles = RoomProfileService.ListProfiles(RoomDeviceManager.Instance?.Config);

            foreach (var p in _cachedProfiles)
            {
                bool isActive = string.Equals(p.Name, activeName, StringComparison.OrdinalIgnoreCase);
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.BeginHorizontal();
                GUI.contentColor = isActive ? new Color(0.45f, 1.0f, 0.55f) : Color.white;
                GUILayout.Label(isActive ? $"▶ {p.Name}  (ACTIVE)" : $"  {p.Name}", _subHeaderStyle);
                GUI.contentColor = Color.white;
                GUILayout.FlexibleSpace();

                if (!isActive)
                {
                    GUI.backgroundColor = new Color(0.22f, 0.68f, 0.36f);
                    if (GUILayout.Button("Switch", GUILayout.Width(76), GUILayout.Height(24)))
                    {
                        if (RoomDeviceManager.Instance.SwitchProfile(p.Name, out string err))
                        {
                            _editConfig = JsonUtility.FromJson<RoomConfig>(JsonUtility.ToJson(RoomDeviceManager.Instance.Config));
                            SyncPdfOffsetInputsFromEditConfig();
                            _detectedTk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
                            _actionFeedback = $"Switched to profile '{p.Name}' ({_editConfig.HerculesBaseUrl}). Syncing Hercules...";
                            _ = SyncHerculesNowAsync();
                        }
                        else
                        {
                            _actionFeedback = err ?? $"Could not load profile '{p.Name}'.";
                        }
                    }
                    GUI.backgroundColor = Color.white;
                }

                if (GUILayout.Button("Edit", GUILayout.Width(64), GUILayout.Height(24)))
                {
                    var loaded = RoomProfileService.LoadProfile(p.Name, out string err);
                    if (loaded != null)
                    {
                        _editConfig = loaded;
                        SyncPdfOffsetInputsFromEditConfig();
                        _detectedTk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
                        _settingsTab = 1; // Jump to Hercules & Dirs tab to edit
                        _actionFeedback = $"Editing profile '{p.Name}'. Click 'Save & Discover Devices' when done.";
                    }
                    else
                    {
                        _actionFeedback = err ?? "Failed to load profile.";
                    }
                }

                if (_cachedProfiles.Count > 1)
                {
                    if (string.Equals(_pendingDeleteProfileName, p.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        GUI.backgroundColor = new Color(0.88f, 0.25f, 0.22f);
                        if (GUILayout.Button("Confirm Del", GUILayout.Width(92), GUILayout.Height(24)))
                        {
                            if (RoomProfileService.DeleteProfile(p.Name, out string err))
                            {
                                _pendingDeleteProfileName = "";
                                _cachedProfiles = RoomProfileService.ListProfiles(RoomDeviceManager.Instance?.Config);
                                _actionFeedback = $"Deleted profile '{p.Name}'.";
                                if (isActive && _cachedProfiles.Count > 0)
                                {
                                    RoomDeviceManager.Instance.SwitchProfile(_cachedProfiles[0].Name, out _);
                                    _editConfig = JsonUtility.FromJson<RoomConfig>(JsonUtility.ToJson(RoomDeviceManager.Instance.Config));
                                    _ = SyncHerculesNowAsync();
                                }
                                GUI.backgroundColor = Color.white;
                                GUILayout.EndHorizontal();
                                GUILayout.EndVertical();
                                break;
                            }
                            else
                            {
                                _actionFeedback = err ?? "Delete failed.";
                            }
                        }
                        GUI.backgroundColor = Color.white;
                        if (GUILayout.Button("Cancel", GUILayout.Width(60), GUILayout.Height(24)))
                            _pendingDeleteProfileName = "";
                    }
                    else
                    {
                        GUI.backgroundColor = new Color(0.68f, 0.26f, 0.24f);
                        if (GUILayout.Button("Delete", GUILayout.Width(66), GUILayout.Height(24)))
                            _pendingDeleteProfileName = p.Name;
                        GUI.backgroundColor = Color.white;
                    }
                }
                GUILayout.EndHorizontal();

                string locDesc = p.IsRemoteProfile
                    ? "Remote Hercules (no local directory)"
                    : $"Local Dir: {p.BundledHerculesDirectory}";
                GUILayout.Label($"URL: {p.HerculesBaseUrl}   |   OS: {p.MainframeOs}   |   Era: {p.HardwareEra}   |   {locDesc}");
                GUILayout.EndVertical();
                GUILayout.Space(4);
            }

            GUILayout.Space(10);
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("Create New Profile", _subHeaderStyle);
            _newProfileName = LabeledField("New Profile Name:", _newProfileName);

            string[] tplKeys = { "RemoteHercules", "RemoteZos", "LocalTk5", "LocalVm370", "Clone" };
            string[] tplLabels = { "Remote Hercules", "Remote z/OS (Z)", "Local MVS TK5", "Local VM/370-CE", "Clone Current" };
            GUILayout.BeginHorizontal();
            GUILayout.Label("Starting Template:", GUILayout.Width(175));
            _newProfileTemplateIdx = GUILayout.Toolbar(_newProfileTemplateIdx, tplLabels, GUILayout.Height(24));
            GUILayout.EndHorizontal();

            string selectedTpl = tplKeys[Mathf.Clamp(_newProfileTemplateIdx, 0, tplKeys.Length - 1)];
            if (selectedTpl == "RemoteHercules" || selectedTpl == "RemoteZos")
            {
                _newProfileTarget = LabeledField("Hercules HTTP URL:", _newProfileTarget);
            }
            else if (selectedTpl == "LocalTk5" || selectedTpl == "LocalVm370")
            {
                _newProfileTarget = LabeledPathField("Local Mainframe Dir:", _newProfileTarget, isFolder: true, "Select Local Hercules / Mainframe Folder");
            }

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.24f, 0.56f, 0.86f);
            if (GUILayout.Button("Create & Edit Profile", GUILayout.Width(180), GUILayout.Height(28)))
                CreateProfileFromUi(selectedTpl, switchImmediately: false);
            GUI.backgroundColor = new Color(0.22f, 0.68f, 0.36f);
            if (GUILayout.Button("Create & Switch Now", GUILayout.Width(180), GUILayout.Height(28)))
                CreateProfileFromUi(selectedTpl, switchImmediately: true);
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        private void CreateProfileFromUi(string templateKey, bool switchImmediately)
        {
            string rawName = (_newProfileName ?? "").Trim();
            if (string.IsNullOrEmpty(rawName))
            {
                _actionFeedback = "Please enter a name for the new profile.";
                return;
            }
            var created = RoomProfileService.CreateFromTemplate(rawName, templateKey, RoomDeviceManager.Instance?.Config, _newProfileTarget);
            RoomProfileService.SaveProfile(created.ProfileName, created);
            _cachedProfiles = RoomProfileService.ListProfiles(RoomDeviceManager.Instance?.Config);
            _newProfileName = "";
            _newProfileTarget = "";

            if (switchImmediately)
            {
                RoomDeviceManager.Instance.SaveAndApplyConfig(created);
                _editConfig = JsonUtility.FromJson<RoomConfig>(JsonUtility.ToJson(created));
                SyncPdfOffsetInputsFromEditConfig();
                _detectedTk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
                _actionFeedback = $"Created and switched to profile '{created.ProfileName}'. Syncing Hercules...";
                _ = SyncHerculesNowAsync();
            }
            else
            {
                _editConfig = created;
                SyncPdfOffsetInputsFromEditConfig();
                _detectedTk5Dir = BundledTk5Launcher.DetectBundledTk5Directory(_editConfig.BundledHerculesDirectory);
                _settingsTab = 1; // Jump to Hercules & Dirs tab to customize
                _actionFeedback = $"Created profile '{created.ProfileName}'. Customize settings and click 'Save & Discover Devices'.";
            }
        }

        private void DrawPrinterPdfSettingsSection()
        {
            var prof = MainframeOsProfiles.Parse(_editConfig.MainframeOs);

            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("System Line Printer PDF Generation (IBM 1403 / 3211 / 3203)", _subHeaderStyle);

            _editConfig.AutoGeneratePrinterPdfs = GUILayout.Toggle(
                _editConfig.AutoGeneratePrinterPdfs,
                " Auto-generate individual PDF per print job (embedded IBM Plex Mono; ignores startup spool backlog)");

            GUILayout.Space(4);
            // Mainframe OS selector
            GUILayout.BeginHorizontal();
            GUILayout.Label("Mainframe OS:", GUILayout.Width(110));
            for (int i = 0; i < MainframeOsProfiles.All.Length; i++)
            {
                var p = MainframeOsProfiles.All[i];
                bool selected = p.Os == prof.Os;
                GUI.backgroundColor = selected ? new Color(0.28f, 0.58f, 0.92f) : Color.white;
                if (GUILayout.Button(p.DisplayName, GUILayout.Height(24)))
                {
                    _editConfig.MainframeOs = p.ConfigKey;
                    if (_editConfig.PdfFirstLineOffset < 0f)
                        _settingsFirstLineInput = p.DefaultFirstLinePt.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                }
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            // PDF Output Directory
            _editConfig.PdfOutputDirectory = LabeledPathField("PDF Output Dir:", _editConfig.PdfOutputDirectory, isFolder: true, "Select Generated PDF Output Directory");

            // Paper Shading (own row so it never overflows horizontally)
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Paper Color:", GUILayout.Width(170));
            string[] shadings = { "Green", "Blue", "None" };
            string[] shadingLabels = { "Greenbar", "Bluebar", "Plain White" };
            for (int i = 0; i < shadings.Length; i++)
            {
                bool sel = string.Equals(_editConfig.PdfPaperShading, shadings[i], StringComparison.OrdinalIgnoreCase);
                GUI.backgroundColor = sel ? new Color(0.24f, 0.72f, 0.44f) : Color.white;
                if (GUILayout.Button(shadingLabels[i], GUILayout.Width(110), GUILayout.Height(24)))
                    _editConfig.PdfPaperShading = shadings[i];
            }
            GUI.backgroundColor = Color.white;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            // Form Orientation (own row)
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Form Size:", GUILayout.Width(170));
            GUI.backgroundColor = _editConfig.PdfOrientation == 0 ? new Color(0.28f, 0.58f, 0.92f) : Color.white;
            if (GUILayout.Button("132-Col Wide (14.875\" x 11\")", GUILayout.Width(190), GUILayout.Height(24)))
                _editConfig.PdfOrientation = 0;
            GUI.backgroundColor = _editConfig.PdfOrientation == 1 ? new Color(0.28f, 0.58f, 0.92f) : Color.white;
            if (GUILayout.Button("80-Col Portrait (8.5\" x 11\")", GUILayout.Width(185), GUILayout.Height(24)))
                _editConfig.PdfOrientation = 1;
            GUI.backgroundColor = Color.white;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            // User-adjustable page offsets
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUILayout.Label("First Line Y (pt):", GUILayout.Width(170));
            string newFl = GUILayout.TextField(_settingsFirstLineInput ?? "", GUILayout.Width(64));
            if (newFl != _settingsFirstLineInput)
            {
                _settingsFirstLineInput = newFl;
                if (string.IsNullOrWhiteSpace(newFl))
                    _editConfig.PdfFirstLineOffset = -1f;
                else if (float.TryParse(newFl, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsedFl) && parsedFl >= 0f && parsedFl <= 300f)
                    _editConfig.PdfFirstLineOffset = parsedFl;
            }

            GUILayout.Space(12);
            GUILayout.Label("Lines / Page:", GUILayout.Width(84));
            string newLpp = GUILayout.TextField(_settingsLinesPerPageInput ?? "66", GUILayout.Width(54));
            if (newLpp != _settingsLinesPerPageInput)
            {
                _settingsLinesPerPageInput = newLpp;
                if (int.TryParse(newLpp, out int parsedLpp) && parsedLpp >= 20 && parsedLpp <= 120)
                    _editConfig.PdfLinesPerPage = parsedLpp;
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            GUILayout.Space(170);
            if (GUILayout.Button($"Reset to {prof.DisplayName} Default ({prof.DefaultFirstLinePt:0.#} pt / {prof.DefaultLinesPerPage} LPP)", GUILayout.Width(320), GUILayout.Height(24)))
            {
                _editConfig.PdfFirstLineOffset = -1f;
                _editConfig.PdfLinesPerPage = prof.DefaultLinesPerPage;
                SyncPdfOffsetInputsFromEditConfig();
                _actionFeedback = $"Reset PDF page offsets to {prof.DisplayName} defaults.";
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
        }

        private void DrawAudioSettingsSection()
        {
            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("Computer Room Audio Mixer", _subHeaderStyle);
            GUILayout.Space(6);

            bool prevMuted = _editConfig.AudioMuted;
            float prevMaster = _editConfig.AudioMasterVolume;
            float prevPrinters = _editConfig.AudioPrintersVolume;
            float prevFans = _editConfig.AudioAmbientFansVolume;

            _editConfig.AudioMuted = GUILayout.Toggle(_editConfig.AudioMuted, " Mute All Audio");
            GUILayout.Space(8);

            GUI.enabled = !_editConfig.AudioMuted;
            _editConfig.AudioMasterVolume = DrawVolumeSliderRow("Master Volume:", _editConfig.AudioMasterVolume);
            GUILayout.Space(6);
            _editConfig.AudioPrintersVolume = DrawVolumeSliderRow("Printers (1403 / 3287):", _editConfig.AudioPrintersVolume);
            GUILayout.Space(6);
            _editConfig.AudioAmbientFansVolume = DrawVolumeSliderRow("AC / Mainframe Fans:", _editConfig.AudioAmbientFansVolume);
            GUI.enabled = true;

            if (_editConfig.AudioMuted != prevMuted ||
                !Mathf.Approximately(_editConfig.AudioMasterVolume, prevMaster) ||
                !Mathf.Approximately(_editConfig.AudioPrintersVolume, prevPrinters) ||
                !Mathf.Approximately(_editConfig.AudioAmbientFansVolume, prevFans))
            {
                RoomAudioMix.SetLive(
                    _editConfig.AudioMuted,
                    _editConfig.AudioMasterVolume,
                    _editConfig.AudioPrintersVolume,
                    _editConfig.AudioAmbientFansVolume);
            }

            GUILayout.Space(10);
            GUILayout.Label("Operator Alert System (Rotating Beacons & Console Chimes)", _subHeaderStyle);
            bool prevBeacons = _editConfig.EnableAlertBeacons;
            bool prevAlertAudio = _editConfig.EnableAlertAudio;
            _editConfig.EnableAlertBeacons = GUILayout.Toggle(_editConfig.EnableAlertBeacons, " Enable Rotating Beacons & Wall Annunciator Alerts");
            GUI.enabled = _editConfig.EnableAlertBeacons;
            _editConfig.EnableAlertAudio = GUILayout.Toggle(_editConfig.EnableAlertAudio, " Play Audible 3279 Console Beep & Critical Chime");
            GUI.enabled = true;
            if (_editConfig.EnableAlertBeacons != prevBeacons || _editConfig.EnableAlertAudio != prevAlertAudio)
            {
                if (RoomDeviceManager.Instance?.Config != null)
                {
                    RoomDeviceManager.Instance.Config.EnableAlertBeacons = _editConfig.EnableAlertBeacons;
                    RoomDeviceManager.Instance.Config.EnableAlertAudio = _editConfig.EnableAlertAudio;
                    RoomDeviceManager.Instance.AlertSystem?.ApplyUserPreferences();
                }
            }

            GUILayout.Space(12);
            GUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.22f, 0.68f, 0.42f);
            if (GUILayout.Button("Save Audio Settings", GUILayout.Width(175), GUILayout.Height(28)))
            {
                if (RoomDeviceManager.Instance?.Config != null)
                {
                    var liveCfg = RoomDeviceManager.Instance.Config;
                    liveCfg.AudioMuted = _editConfig.AudioMuted;
                    liveCfg.AudioMasterVolume = _editConfig.AudioMasterVolume;
                    liveCfg.AudioPrintersVolume = _editConfig.AudioPrintersVolume;
                    liveCfg.AudioAmbientFansVolume = _editConfig.AudioAmbientFansVolume;
                    liveCfg.EnableAlertBeacons = _editConfig.EnableAlertBeacons;
                    liveCfg.EnableAlertAudio = _editConfig.EnableAlertAudio;
                    RoomConfigService.Save(liveCfg);
                    RoomAudioMix.ApplyFromConfig(liveCfg);
                    RoomDeviceManager.Instance.AlertSystem?.ApplyUserPreferences();
                }
                else
                {
                    RoomConfigService.Save(_editConfig);
                }
                _actionFeedback = "Saved audio & operator alert settings.";
            }
            GUI.backgroundColor = Color.white;

            GUILayout.Space(8);
            if (GUILayout.Button("Reset Volumes to 100%", GUILayout.Width(175), GUILayout.Height(28)))
            {
                _editConfig.AudioMuted = false;
                _editConfig.AudioMasterVolume = 1.0f;
                _editConfig.AudioPrintersVolume = 1.0f;
                _editConfig.AudioAmbientFansVolume = 1.0f;
                RoomAudioMix.SetLive(false, 1.0f, 1.0f, 1.0f);
                _actionFeedback = "Reset audio volumes to 100%.";
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.Label("Sliders preview live as you adjust them. Click 'Save Audio Settings' (or 'Save & Discover') to persist.");
            GUILayout.EndVertical();
        }

        private static float DrawVolumeSliderRow(string label, float value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(170));
            float next = GUILayout.HorizontalSlider(Mathf.Clamp01(value), 0f, 1f, GUILayout.ExpandWidth(true));
            GUILayout.Space(10);
            GUILayout.Label($"{Mathf.RoundToInt(next * 100f)}%", GUILayout.Width(46));
            GUILayout.EndHorizontal();
            return next;
        }

        private void DrawAdminSavedConnectionsSection()
        {
            if (_editConfig.SavedTerminalConnections == null)
                _editConfig.SavedTerminalConnections = new List<string>();

            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("Saved 3279 Terminal Connections (Administrator)", _subHeaderStyle);

            _editConfig.LockSavedTerminalConnections = GUILayout.Toggle(
                _editConfig.LockSavedTerminalConnections,
                " Lock saved connection list (prevent users from adding, editing, or deleting entries on terminals)");

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Add Entry:", GUILayout.Width(72));
            _settingsNewConnInput = GUILayout.TextField(_settingsNewConnInput ?? "", GUILayout.ExpandWidth(true));
            if (GUILayout.Button("Add", GUILayout.Width(64)))
            {
                if (TerminalConnectionSpec.TryParse(_settingsNewConnInput, out var parsed, out string err))
                {
                    string canonical = parsed.FormatCanonical();
                    _editConfig.AddOrUpdateSavedConnection(canonical, bypassAdminLock: true);
                    _settingsNewConnInput = "";
                    _actionFeedback = $"Added '{canonical}'. Click 'Save Connections & Lock State' or 'Save & Discover' to persist.";
                }
                else
                {
                    _actionFeedback = err;
                }
            }
            GUILayout.EndHorizontal();

            if (_editConfig.SavedTerminalConnections.Count == 0)
            {
                GUILayout.Label("  (No saved terminal connections.)");
            }
            else
            {
                for (int i = 0; i < _editConfig.SavedTerminalConnections.Count; i++)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"{i + 1}.", GUILayout.Width(24));
                    _editConfig.SavedTerminalConnections[i] = GUILayout.TextField(_editConfig.SavedTerminalConnections[i] ?? "", GUILayout.ExpandWidth(true));
                    if (GUILayout.Button("Normalize", GUILayout.Width(76)))
                    {
                        if (TerminalConnectionSpec.TryParse(_editConfig.SavedTerminalConnections[i], out var parsed, out string err))
                        {
                            string canonical = parsed.FormatCanonical();
                            _editConfig.UpdateSavedConnectionAt(i, canonical, bypassAdminLock: true);
                            _actionFeedback = $"Updated entry to '{canonical}'.";
                        }
                        else
                        {
                            _actionFeedback = err;
                        }
                    }
                    GUI.backgroundColor = new Color(0.85f, 0.30f, 0.25f);
                    if (GUILayout.Button("Delete", GUILayout.Width(60)))
                    {
                        string removed = _editConfig.SavedTerminalConnections[i];
                        _editConfig.SavedTerminalConnections.RemoveAt(i);
                        _actionFeedback = $"Deleted '{removed}'.";
                        GUI.backgroundColor = Color.white;
                        GUILayout.EndHorizontal();
                        break;
                    }
                    GUI.backgroundColor = Color.white;
                    GUILayout.EndHorizontal();
                }
            }

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            GUI.backgroundColor = new Color(0.22f, 0.68f, 0.42f);
            if (GUILayout.Button("Save Connections & Lock State", GUILayout.Width(210), GUILayout.Height(26)))
            {
                var normalized = new List<string>();
                for (int i = 0; i < _editConfig.SavedTerminalConnections.Count; i++)
                {
                    string raw = (_editConfig.SavedTerminalConnections[i] ?? "").Trim();
                    if (string.IsNullOrEmpty(raw))
                        continue;
                    if (!TerminalConnectionSpec.TryParse(raw, out var parsed, out string err))
                    {
                        _actionFeedback = $"Entry #{i + 1} invalid: {err}";
                        GUI.backgroundColor = Color.white;
                        GUILayout.EndHorizontal();
                        GUILayout.EndVertical();
                        return;
                    }
                    string c = parsed.FormatCanonical();
                    if (!normalized.Exists(x => string.Equals(x, c, StringComparison.OrdinalIgnoreCase)))
                        normalized.Add(c);
                }
                _editConfig.SavedTerminalConnections = normalized;
                if (RoomDeviceManager.Instance?.Config != null)
                {
                    RoomDeviceManager.Instance.Config.SavedTerminalConnections = new List<string>(normalized);
                    RoomDeviceManager.Instance.Config.LockSavedTerminalConnections = _editConfig.LockSavedTerminalConnections;
                    RoomConfigService.Save(RoomDeviceManager.Instance.Config);
                }
                else
                {
                    RoomConfigService.Save(_editConfig);
                }
                _actionFeedback = $"Saved {normalized.Count} terminal connection(s) ({(_editConfig.LockSavedTerminalConnections ? "Locked" : "Unlocked")}).";
            }
            GUI.backgroundColor = Color.white;

            GUILayout.FlexibleSpace();
            GUI.enabled = _editConfig.SavedTerminalConnections.Count > 0;
            GUI.backgroundColor = new Color(0.85f, 0.28f, 0.25f);
            if (GUILayout.Button("Erase All Saved Connections", GUILayout.Width(195), GUILayout.Height(26)))
            {
                _editConfig.ClearSavedConnections(bypassAdminLock: true);
                if (RoomDeviceManager.Instance?.Config != null)
                {
                    RoomDeviceManager.Instance.Config.ClearSavedConnections(bypassAdminLock: true);
                    RoomConfigService.Save(RoomDeviceManager.Instance.Config);
                }
                _actionFeedback = "Erased all saved 3279 terminal connections.";
            }
            GUI.backgroundColor = Color.white;
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
        }

        private static string LabeledField(string label, string value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(170));
            var next = GUILayout.TextField(value ?? "");
            GUILayout.EndHorizontal();
            return next;
        }

        private static string LabeledPathField(
            string label,
            string value,
            bool isFolder,
            string dialogTitle,
            string extensions = "",
            string fallbackInitialDir = "")
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(170));
            var next = GUILayout.TextField(value ?? "", GUILayout.ExpandWidth(true));
            if (GUILayout.Button("Browse...", GUILayout.Width(82)))
            {
                string initial = !string.IsNullOrWhiteSpace(next) ? next : fallbackInitialDir;
                string picked = isFolder
                    ? NativeFileBrowser.PickFolder(dialogTitle, initial)
                    : NativeFileBrowser.PickFile(dialogTitle, initial, extensions);
                if (!string.IsNullOrWhiteSpace(picked))
                    next = picked;
            }
            GUILayout.EndHorizontal();
            return next;
        }

        private void RefreshTapeList()
        {
            _tapeFiles = RoomDeviceManager.Instance != null
                ? RoomDeviceManager.Instance.TapeService.ListTapes()
                : new List<TapeFileInfo>();
            _selectedTapeIndex = _tapeFiles.Count > 0 ? 0 : -1;
        }

        private void RefreshCardLists()
        {
            if (RoomDeviceManager.Instance == null) return;
            _readerDecks = RoomDeviceManager.Instance.CardService.ListReaderDecks();
            _punchDecks = RoomDeviceManager.Instance.CardService.ListPunchedDecks();
        }

        private void RefreshPrintoutList(Printer1403Unit printer = null)
        {
            if (RoomDeviceManager.Instance == null) return;
            _printoutFiles = RoomDeviceManager.Instance.PrinterService.ListPrintouts();
            _selectedPrintoutIdx = -1;

            // Include generated job PDFs from PdfOutputDirectory (across per-UserID subfolders, newest first)
            string pdfDir = RoomDeviceManager.Instance.Config?.PdfOutputDirectory;
            if (!string.IsNullOrWhiteSpace(pdfDir) && Directory.Exists(pdfDir))
            {
                try
                {
                    var pdfs = Directory.GetFiles(pdfDir, "*.pdf", SearchOption.AllDirectories);
                    Array.Sort(pdfs, (a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
                    for (int i = 0; i < pdfs.Length; i++)
                    {
                        string full = Path.GetFullPath(pdfs[i]);
                        bool dup = false;
                        for (int j = 0; j < _printoutFiles.Count; j++)
                        {
                            if (string.Equals(_printoutFiles[j].FullPath, full, StringComparison.OrdinalIgnoreCase))
                            {
                                dup = true;
                                break;
                            }
                        }
                        if (dup) continue;
                        var fi = new FileInfo(full);
                        _printoutFiles.Add(new PrintoutFileInfo
                        {
                            FileName = fi.Name,
                            FullPath = full,
                            SizeBytes = fi.Length,
                            LastModifiedUtc = fi.LastWriteTimeUtc
                        });
                    }
                }
                catch { }
            }

            string preferredFileName = null;
            if (printer != null && printer.BoundDeviceInfo != null && printer.BoundDeviceInfo.HasMediaMounted)
            {
                string attached = printer.BoundDeviceInfo.AttachedResource;
                preferredFileName = System.IO.Path.GetFileName(attached);

                // If the printer's attached spool lives outside PrinterOutputDirectory (e.g. log/hardcopy.log in mvs-tk5),
                // resolve it relative to BundledHerculesDirectory and include it in the list.
                string resolvedPath = null;
                if (System.IO.File.Exists(attached))
                {
                    resolvedPath = System.IO.Path.GetFullPath(attached);
                }
                else
                {
                    string tk5Dir = RoomDeviceManager.Instance.Config?.BundledHerculesDirectory;
                    if (!string.IsNullOrWhiteSpace(tk5Dir))
                    {
                        string candidate = System.IO.Path.Combine(tk5Dir, attached.Replace('/', System.IO.Path.DirectorySeparatorChar));
                        if (System.IO.File.Exists(candidate))
                            resolvedPath = System.IO.Path.GetFullPath(candidate);
                    }
                }

                if (!string.IsNullOrEmpty(resolvedPath))
                {
                    bool existsInList = false;
                    for (int i = 0; i < _printoutFiles.Count; i++)
                    {
                        if (string.Equals(_printoutFiles[i].FullPath, resolvedPath, StringComparison.OrdinalIgnoreCase))
                        {
                            existsInList = true;
                            _selectedPrintoutIdx = i;
                            break;
                        }
                    }

                    if (!existsInList)
                    {
                        try
                        {
                            var fi = new System.IO.FileInfo(resolvedPath);
                            _printoutFiles.Insert(0, new PrintoutFileInfo
                            {
                                FileName = fi.Name,
                                FullPath = fi.FullName,
                                SizeBytes = fi.Exists ? fi.Length : 0,
                                LastModifiedUtc = fi.Exists ? fi.LastWriteTimeUtc : DateTime.UtcNow
                            });
                            _selectedPrintoutIdx = 0;
                        }
                        catch { }
                    }
                }
            }

            if (_selectedPrintoutIdx < 0 && !string.IsNullOrEmpty(preferredFileName))
            {
                for (int i = 0; i < _printoutFiles.Count; i++)
                {
                    if (string.Equals(_printoutFiles[i].FileName, preferredFileName, StringComparison.OrdinalIgnoreCase))
                    {
                        _selectedPrintoutIdx = i;
                        break;
                    }
                }
            }

            if (_selectedPrintoutIdx < 0 && _printoutFiles.Count > 0)
                _selectedPrintoutIdx = 0;

            if (_selectedPrintoutIdx >= 0 && _selectedPrintoutIdx < _printoutFiles.Count)
                LoadSelectedPrintout(_printoutFiles[_selectedPrintoutIdx]);
            else
                _printoutText = "(no printout file available for this printer)";
        }

        private async System.Threading.Tasks.Task StartBundledTk5AndConnectAsync(string tk5Dir, bool closeWizard, bool applyTk5Defaults = true)
        {
            if (_isStartingTk5) return;
            _isStartingTk5 = true;
            try
            {
                if (applyTk5Defaults && BundledTk5Launcher.IsValidTk5Directory(tk5Dir))
                    BundledTk5Launcher.ApplyTk5ConfigDefaults(_editConfig, tk5Dir);
                _editConfig.FirstRunCompleted = true;
                _editConfig.EnsurePlatformDefaults();

                var launch = await BundledTk5Launcher.StartAndWaitReadyAsync(
                    tk5Dir,
                    progress => _actionFeedback = progress,
                    maxWaitSeconds: 35,
                    launchCommand: _editConfig.HerculesLaunchCommand,
                    httpHost: _editConfig.GetHerculesHost(),
                    httpPort: _editConfig.GetHerculesPort());

                _actionFeedback = launch.Message;
                if (!launch.Success)
                    return;

                RoomDeviceManager.Instance.SaveAndApplyConfig(_editConfig);
                if (closeWizard)
                {
                    _showFirstRunWizard = false;
                    ComputerRoomUiState.SetPanelOpen(false);
                }

                await SyncHerculesNowAsync();

                if (!closeWizard && _showSettings)
                {
                    CloseAllPanels();
                }
            }
            catch (Exception ex)
            {
                _actionFeedback = $"Bundled TK5 start error: {ex.Message}";
            }
            finally
            {
                _isStartingTk5 = false;
            }
        }

        private async System.Threading.Tasks.Task SyncHerculesNowAsync()
        {
            _actionFeedback = "Discovering devices from Hercules...";
            var snap = await RoomDeviceManager.Instance.DiscoverAndSyncDevicesAsync();
            _actionFeedback = snap.IsSimulated
                ? $"Offline Simulation active ({snap.Devices.Count} devices). {snap.ErrorMessage}"
                : $"Synced {snap.Devices.Count} devices from {snap.SourceUrl} (Arch: {snap.ArchMode}).";
        }

        private async System.Threading.Tasks.Task SendMainframeCmdAsync(string cmd)
        {
            var res = await RoomDeviceManager.Instance.Client.SendCommandAsync(cmd);
            _actionFeedback = res.Success ? res.Output : $"Error: {res.ErrorMessage}";
        }

        private async System.Threading.Tasks.Task VaryConsoleAndSendEnterAsync(Terminal3279Unit term = null)
        {
            var targetTerm = term ?? RoomDeviceManager.Instance?.MvsConsoleTerminal;
            string cuu = (targetTerm != null && !string.IsNullOrWhiteSpace(targetTerm.CuuAddress))
                ? targetTerm.CuuAddress.Trim().ToUpperInvariant().PadLeft(4, '0')
                : "0010";
            string shortCuu = (cuu.Length == 4 && cuu.StartsWith("0")) ? cuu.Substring(1) : cuu;

            await SendMainframeCmdAsync($"/v {shortCuu},console");
            await System.Threading.Tasks.Task.Delay(350);
            await SendMainframeCmdAsync($"/v {shortCuu},mstcons");
            await System.Threading.Tasks.Task.Delay(500);
            if (targetTerm != null && targetTerm.IsBuiltInConnected)
            {
                targetTerm.BuiltInSession?.SendEnter();
            }
        }

        private async System.Threading.Tasks.Task RefreshConsoleSyslogAsync(bool scrollToBottom = false)
        {
            try
            {
                _consoleLog = await RoomDeviceManager.Instance.Client.GetSyslogAsync(100);
                if (scrollToBottom)
                    _scrollConsoleToBottom = true;
            }
            catch (Exception ex)
            {
                _consoleLog = $"Failed to fetch syslog: {ex.Message}";
            }
        }

        private async System.Threading.Tasks.Task SendConsoleCmdAsync(string cmd)
        {
            var res = await RoomDeviceManager.Instance.Client.SendCommandAsync(cmd);
            _actionFeedback = res.Success ? $"Sent: {cmd}" : $"Error: {res.ErrorMessage}";
            if (res.Success && !string.IsNullOrEmpty(res.Output))
            {
                _consoleLog += $"\n> {cmd}\n{res.Output}";
                _scrollConsoleToBottom = true;
            }
            else
            {
                await RefreshConsoleSyslogAsync(scrollToBottom: true);
            }
        }

        private async System.Threading.Tasks.Task MountSelectedTapeAsync(TapeDriveUnit tape, TapeFileInfo file)
        {
            var res = await RoomDeviceManager.Instance.TapeService.MountTapeAsync(
                RoomDeviceManager.Instance.Client, tape.CuuAddress, file.FullPath);
            if (res.Success)
            {
                tape.SetMountedTape(file.FullPath);
                _actionFeedback = $"Mounted {file.FileName} on {tape.CuuAddress}.";
            }
            else
            {
                _actionFeedback = $"Mount failed: {res.ErrorMessage}";
            }
        }

        private async System.Threading.Tasks.Task DismountTapeAsync(TapeDriveUnit tape)
        {
            var res = await RoomDeviceManager.Instance.TapeService.DismountTapeAsync(
                RoomDeviceManager.Instance.Client, tape.CuuAddress);
            if (res.Success)
            {
                tape.SetMountedTape("");
                _actionFeedback = $"Dismounted tape from {tape.CuuAddress}.";
            }
            else
            {
                _actionFeedback = $"Dismount failed: {res.ErrorMessage}";
            }
        }

        private async System.Threading.Tasks.Task SubmitCardDeckAsync(HerculesDeviceInfo reader, CardDeckFileInfo deck)
        {
            RoomDeviceManager.Instance?.CardUnit?.PlayCardFeedSound();
            var res = await RoomDeviceManager.Instance.CardService.SubmitDeckAsync(
                RoomDeviceManager.Instance.Client, reader, deck.FullPath, _cardForceEbcdic);
            _actionFeedback = res.Success
                ? $"Submitted {deck.FileName} to reader {reader.CuuAddress}: {res.Output}"
                : $"Submit failed: {res.ErrorMessage}";
        }
    }
}
