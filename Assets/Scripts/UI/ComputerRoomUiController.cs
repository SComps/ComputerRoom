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
    public partial class ComputerRoomUiController : MonoBehaviour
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
        private List<string> _tapeSubdirs = new List<string>();
        private string _tapeCurrentSubdir = "";
        private int _selectedTapeIndex = -1;
        private Vector2 _tapeScroll;

        // Card unit state
        private int _cardTab; // 0 = Reader, 1 = Punch
        private List<CardDeckFileInfo> _readerDecks = new List<CardDeckFileInfo>();
        private List<string> _readerSubdirs = new List<string>();
        private string _readerCurrentSubdir = "";
        private List<CardDeckFileInfo> _punchDecks = new List<CardDeckFileInfo>();
        private List<string> _punchSubdirs = new List<string>();
        private string _punchCurrentSubdir = "";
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
        private string _ftExtraOptions = "";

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
        private bool _showFloorMap;
        private Terminal3279Unit _focused3DTerminal;
        private OperatorConsoleUnit _focused3DConsole;
        private FirstPersonController _fpsController;
        private float _uiScale = 1f;
        private float UiWidth => Screen.width / _uiScale;
        private float UiHeight => Screen.height / _uiScale;

        private void OnEnable()
        {
            BaseDeviceUnit.DeviceInteracted += HandleDeviceInteracted;
            ComputerRoomUiState.CloseRequested += CloseAllPanels;
            ComputerRoomUiState.SettingsToggleRequested += ToggleSettings;
            ComputerRoomUiState.ConfirmRequested += HandlePanelConfirmRequested;
            ComputerRoomUiState.GamepadExitRequested += HandleGamepadExitRequested;
            ComputerRoomUiState.ExitPromptRequested += HandleExitPromptRequested;
            ComputerRoomUiState.Focus3DRequested += HandleFocus3DRequested;
            ComputerRoomUiState.MapToggleRequested += ToggleFloorMap;

            if (RoomDeviceManager.Instance != null)
                RoomDeviceManager.Instance.StatusMessageChanged += HandleStatusChanged;
        }

        private void Start()
        {
            _fpsController = FindAnyObjectByType<FirstPersonController>();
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
            ComputerRoomUiState.MapToggleRequested -= ToggleFloorMap;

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
                    Refresh3287PdfList(prt, autoSelectNewest: true);
                }
                else
                {
                    RefreshPrintoutList(prt);
                }
            }
            else if (unit is OperatorConsoleUnit console)
            {
                console.IsInteractiveFocused = true;
                _ = console.RefreshScreenAsync();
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
            if (device is OperatorConsoleUnit console)
            {
                Enter3DConsoleFocus(console);
                return;
            }
            if (device is not Terminal3279Unit term)
                return;

            _showSettings = false;
            if (_activeDevice is OperatorConsoleUnit activeConsole)
                activeConsole.IsInteractiveFocused = false;
            _activeDevice = null;
            _focused3DConsole = null;
            _focused3DTerminal = term;
            _actionFeedback = "";
            _panelOpenedAt = Time.unscaledTime;

            if (term.IsMvsConsole)
                RoomDeviceManager.Instance?.AlertSystem?.AcknowledgeAndClear();

            if (!term.IsMvsConsole)
                term.ApplySavedLastConnection(RoomDeviceManager.Instance?.Config);

            if (!term.IsBuiltInConnected)
                _ = ConnectJ3270Async(term);

            if (_fpsController == null)
                _fpsController = FindAnyObjectByType<FirstPersonController>();
            Transform targetScreen = term.ScreenRenderer != null ? term.ScreenRenderer.transform : term.transform;
            _fpsController?.Enter3DTerminalFocus(targetScreen);
            ComputerRoomUiState.Set3DTerminalFocused(true);
        }

        private void Enter3DConsoleFocus(OperatorConsoleUnit console)
        {
            _showSettings = false;
            if (_activeDevice is OperatorConsoleUnit activeConsole)
                activeConsole.IsInteractiveFocused = false;
            _activeDevice = null;
            _focused3DTerminal = null;
            _focused3DConsole = console;
            _actionFeedback = "";
            _panelOpenedAt = Time.unscaledTime;

            RoomDeviceManager.Instance?.AlertSystem?.AcknowledgeAndClear();
            console.IsInteractiveFocused = true;
            _ = console.RefreshScreenAsync();

            if (_fpsController == null)
                _fpsController = FindAnyObjectByType<FirstPersonController>();
            Transform targetScreen = console.ScreenRenderer != null ? console.ScreenRenderer.transform : console.transform;
            _fpsController?.Enter3DTerminalFocus(targetScreen);
            ComputerRoomUiState.Set3DTerminalFocused(true);
        }

        private void ToggleSettings()
        {
            // Never steal F10 while a 3279 terminal or 0009 console is open or 3D-focused
            if (_activeDevice is Terminal3279Unit || _focused3DTerminal != null || _focused3DConsole != null)
                return;

            if (_showSettings)
            {
                CloseAllPanels();
                return;
            }

            if (_activeDevice is OperatorConsoleUnit activeConsole)
                activeConsole.IsInteractiveFocused = false;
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
            if (_focused3DTerminal != null || _focused3DConsole != null)
            {
                if (_focused3DConsole != null)
                {
                    _focused3DConsole.IsInteractiveFocused = false;
                    _focused3DConsole = null;
                }
                _focused3DTerminal = null;
                if (_fpsController == null)
                    _fpsController = FindAnyObjectByType<FirstPersonController>();
                _fpsController?.Exit3DTerminalFocus();
                ComputerRoomUiState.Set3DTerminalFocused(false);
            }
            if (_activeDevice is OperatorConsoleUnit activeConsole)
                activeConsole.IsInteractiveFocused = false;
            _activeDevice = null;
            _showSettings = false;
            _showFloorMap = false;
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
            // OperatorConsoleUnit polls its own 24-line CRT screen at 1.2s while IsInteractiveFocused
            // (both 3D focus via Y and 2D terminal window via A), so no redundant scrollback poll is needed here.
        }

        private void OnGUI()
        {
            EnsureStyles();

            // Zero-cost HiDPI / 4K scaling: 1.0x at <=1080p, smooth 1.25x at 1440p, 1.75x at 4K
            _uiScale = Screen.height > 1350 ? Mathf.Clamp(Screen.height / 1080f, 1.0f, 1.75f) : 1.0f;
            var prevMatrix = GUI.matrix;
            if (_uiScale > 1.001f)
                GUI.matrix = Matrix4x4.Scale(new Vector3(_uiScale, _uiScale, 1f));

            try
            {
                if (_focused3DTerminal == null && _focused3DConsole == null)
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

                if (_showFloorMap)
                {
                    DrawFloorPlanMapWindow();
                    return;
                }

                if (_focused3DTerminal != null)
                {
                    DrawFocused3DTerminalBar(_focused3DTerminal);
                    return;
                }

                if (_focused3DConsole != null)
                {
                    DrawFocused3DConsoleBar(_focused3DConsole);
                    return;
                }

                if (_activeDevice != null)
                {
                    DrawDeviceWindow(_activeDevice);
                    return;
                }

                DrawReticleAndPrompt();
            }
            finally
            {
                if (RoomGraphicsSettings.ShowFpsCounter)
                    DrawFpsOverlayPill();
                GUI.matrix = prevMatrix;
            }
        }

        private float _fpsSmoothedDt = 1f / 60f;

        private void DrawFpsOverlayPill()
        {
            if (Event.current != null && Event.current.type == EventType.Repaint && Time.unscaledDeltaTime > 0.0001f)
                _fpsSmoothedDt = Mathf.Lerp(_fpsSmoothedDt, Time.unscaledDeltaTime, 0.1f);
            float fps = _fpsSmoothedDt > 0.0001f ? (1f / _fpsSmoothedDt) : 0f;
            float ms = _fpsSmoothedDt * 1000f;
            var r = new Rect(UiWidth - 132f, 10f, 122f, 24f);
            GUI.Box(r, $"{fps:0} FPS ({ms:0.0} ms)", _hudBadgeStyle);
        }

        private void DrawFocused3DTerminalBar(Terminal3279Unit term)
        {
            if (term.IsBuiltInConnected)
                HandleJ3270KeyboardInput(term);

            GamepadPromptHelper.GetControllerLabels(out _, out string closeBtn, out _, out bool hasPad);
            string focusExitHint = hasPad ? $"Esc / {closeBtn} / Y" : "Esc";
            float barW = Mathf.Min(1160f, UiWidth - 36f);
            var barRect = new Rect((UiWidth - barW) * 0.5f, UiHeight - 48f, barW, 36f);

            GUILayout.BeginArea(barRect, _hudBadgeStyle);
            GUILayout.BeginHorizontal();
            string status = term.IsBuiltInConnected
                ? $"3D FOCUS: {term.DisplayName}  •  Alt+C=Clear  •  Alt+1-3=PA1-3  •  Alt+R=Reset  •  Alt+S=SysReq  •  F1-12/Shift=PF1-24"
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

        private void DrawFocused3DConsoleBar(OperatorConsoleUnit console)
        {
            HandleConsole3DKeyboardInput(console);

            GamepadPromptHelper.GetControllerLabels(out _, out string closeBtn, out _, out bool hasPad);
            string focusExitHint = hasPad ? $"Esc / {closeBtn} / Y" : "Esc";
            float barW = Mathf.Min(1020f, UiWidth - 36f);
            var barRect = new Rect((UiWidth - barW) * 0.5f, UiHeight - 48f, barW, 36f);

            GUILayout.BeginArea(barRect, _hudBadgeStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label($"3D CONSOLE: Hercules {console.CuuAddress}  •  Enter=Send  •  Up/Down=History  •  Prefix OS commands with your 3215-C char (e.g. '/' or '.')");
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("2D Window", GUILayout.Width(86), GUILayout.Height(24)))
            {
                var c = console;
                CloseAllPanels();
                HandleDeviceInteracted(c);
            }
            if (GUILayout.Button($"Step Back ({focusExitHint})", GUILayout.Width(hasPad ? 160 : 120), GUILayout.Height(24)))
            {
                CloseAllPanels();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private static void HandleConsole3DKeyboardInput(OperatorConsoleUnit console)
        {
            var e = Event.current;
            if (e == null || e.type != EventType.KeyDown || console == null)
                return;

            // Never let IMGUI buttons ("2D Log" / "Step Back") hold focus or intercept Tab/Space/Enter
            GUI.FocusControl(null);

            switch (e.keyCode)
            {
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                    _ = console.SubmitCommandAsync();
                    e.Use();
                    return;
                case KeyCode.Backspace:
                    console.Backspace();
                    e.Use();
                    return;
                case KeyCode.Delete:
                    console.ClearInput();
                    e.Use();
                    return;
                case KeyCode.Tab:
                    e.Use();
                    return;
                case KeyCode.UpArrow:
                    console.HistoryUp();
                    e.Use();
                    return;
                case KeyCode.DownArrow:
                    console.HistoryDown();
                    e.Use();
                    return;
            }

            // Consume duplicate character-only KeyDown events (\t, \r, \n, \b) so IMGUI never cycles button focus
            if (e.character == '\t' || e.character == '\r' || e.character == '\n' || e.character == '\b')
            {
                e.Use();
                return;
            }

            if (e.character >= 0x20 && e.character <= 0x7E)
            {
                console.TypeChar(e.character);
                e.Use();
            }
        }

        private string _lastSidecarToastMsg = "";
        private float _sidecarToastUntil = -1f;
        private GUIStyle _hudWarningToastStyle;
        private Texture2D _hudWarningToastTex;
        private string _transferToastMsg = "";
        private bool _transferToastIsError;
        private float _transferToastUntil = -1f;
        private GUIStyle _hudSuccessToastStyle;
        private Texture2D _hudSuccessToastTex;
        private AudioSource _hudChimeSource;
        private static AudioClip _hudChimeClip;

        private void ShowHudTransferToast(string message, bool isError = false, float durationSeconds = 5.5f)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            _transferToastMsg = message;
            _transferToastIsError = isError;
            _transferToastUntil = Time.unscaledTime + Mathf.Max(2.0f, durationSeconds);
            PlayHudNotificationChime();
        }

        private void PlayHudNotificationChime()
        {
            if (RoomAudioMix.Muted || RoomAudioMix.MasterVolume <= 0.001f)
                return;
            if (_hudChimeSource == null)
            {
                _hudChimeSource = gameObject.AddComponent<AudioSource>();
                _hudChimeSource.spatialBlend = 0f;
                _hudChimeSource.playOnAwake = false;
                _hudChimeSource.loop = false;
            }
            if (_hudChimeClip == null)
            {
                const int sr = 44100;
                int len = (int)(sr * 0.42f);
                float[] data = new float[len];
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)sr;
                    // Pleasant two-tone console chime (660 Hz then 880 Hz with soft exponential decay)
                    float s1 = t < 0.24f ? Mathf.Sin(2f * Mathf.PI * 660f * t) * Mathf.Exp(-t * 11f) * Mathf.Clamp01(t * 90f) : 0f;
                    float t2 = t - 0.11f;
                    float s2 = t2 >= 0f ? Mathf.Sin(2f * Mathf.PI * 880f * t2) * Mathf.Exp(-t2 * 9f) * Mathf.Clamp01(t2 * 90f) : 0f;
                    data[i] = (s1 * 0.35f + s2 * 0.42f);
                }
                _hudChimeClip = AudioClip.Create("HudNoticeChime", len, 1, sr, false);
                _hudChimeClip.SetData(data, 0);
            }
            _hudChimeSource.PlayOneShot(_hudChimeClip, 0.55f * RoomAudioMix.MasterVolume);
        }

        private void DrawTopHud()
        {
            GamepadPromptHelper.GetControllerLabels(out string interactBtn, out _, out string menuBtn, out bool hasPad);
            string controlsText = hasPad
                ? $"Move: WASD / L-Stick  •  Look: Mouse / R-Stick  •  Interact: E / {interactBtn}  •  Stations: 1-8 / D-Pad  •  Map: M  •  Menu: F10 / {menuBtn}"
                : "Move: WASD  •  Look: Mouse  •  Interact: E  •  Stations: 1-8  •  Map: M  •  Menu/Exit: F10";

            var hudRect = new Rect(14, 14, Mathf.Min(920, UiWidth - 28), 52);
            GUILayout.BeginArea(hudRect, _hudBadgeStyle);
            string ratesSuffix = "";
            if (RoomDeviceManager.Instance != null && RoomDeviceManager.Instance.HasLiveRates)
            {
                var mgr = RoomDeviceManager.Instance;
                ratesSuffix = mgr.LatestCpuPercent > 0
                    ? $"  •  {mgr.LatestMipsRate:F2} MIPS  •  {mgr.LatestSiosRate} SIO/s  •  CPU {mgr.LatestCpuPercent}%"
                    : $"  •  {mgr.LatestMipsRate:F2} MIPS  •  {mgr.LatestSiosRate} SIO/s";
            }
            GUILayout.Label($"IBM COMPUTER CENTER  |  {_connectionBanner}{ratesSuffix}");
            GUILayout.Label(controlsText);
            GUILayout.EndArea();

            var sidecarMgr = RoomDeviceManager.Instance;
            if (sidecarMgr != null && sidecarMgr.IsRemoteHerculesHost &&
                sidecarMgr.SidecarProbeCompleted && !sidecarMgr.IsSidecarAvailable &&
                !string.IsNullOrEmpty(sidecarMgr.SidecarStatusMessage))
            {
                if (!string.Equals(_lastSidecarToastMsg, sidecarMgr.SidecarStatusMessage, StringComparison.Ordinal))
                {
                    _lastSidecarToastMsg = sidecarMgr.SidecarStatusMessage;
                    _sidecarToastUntil = Time.unscaledTime + 10.0f;
                    PlayHudNotificationChime();
                }

                float remaining = _sidecarToastUntil - Time.unscaledTime;
                if (remaining > 0f)
                {
                    if (_hudWarningToastStyle == null)
                    {
                        _hudWarningToastTex = MakeBorderedTex(
                            new Color(0.28f, 0.08f, 0.03f, 0.96f),
                            new Color(1.0f, 0.72f, 0.16f, 1.0f));
                        _hudWarningToastStyle = new GUIStyle(GUI.skin.box)
                        {
                            normal = { background = _hudWarningToastTex, textColor = new Color(1.0f, 0.96f, 0.78f) },
                            fontStyle = FontStyle.Bold,
                            fontSize = 13,
                            alignment = TextAnchor.MiddleLeft,
                            border = new RectOffset(2, 2, 2, 2),
                            padding = new RectOffset(12, 12, 6, 6)
                        };
                    }

                    var prevColor = GUI.color;
                    float alpha = remaining < 1.0f ? Mathf.Clamp01(remaining) : 1.0f;
                    GUI.color = new Color(1f, 1f, 1f, alpha);
                    var warnRect = new Rect(14, 70, Mathf.Min(920, UiWidth - 28), 34);
                    GUI.Box(warnRect, $"⚠  {sidecarMgr.SidecarStatusMessage}", _hudWarningToastStyle);
                    GUI.color = prevColor;
                }
            }

            // Room-wide Sidecar upload completion / failure HUD toast (visible even after closing the device window)
            float transferRemaining = _transferToastUntil - Time.unscaledTime;
            if (transferRemaining > 0f && !string.IsNullOrEmpty(_transferToastMsg))
            {
                if (_hudSuccessToastStyle == null)
                {
                    _hudSuccessToastTex = MakeBorderedTex(
                        new Color(0.05f, 0.24f, 0.12f, 0.96f),
                        new Color(0.28f, 0.88f, 0.48f, 1.0f));
                    _hudSuccessToastStyle = new GUIStyle(GUI.skin.box)
                    {
                        normal = { background = _hudSuccessToastTex, textColor = new Color(0.88f, 1.0f, 0.90f) },
                        fontStyle = FontStyle.Bold,
                        fontSize = 13,
                        alignment = TextAnchor.MiddleLeft,
                        border = new RectOffset(2, 2, 2, 2),
                        padding = new RectOffset(12, 12, 6, 6)
                    };
                }
                if (_hudWarningToastStyle == null)
                {
                    _hudWarningToastTex = MakeBorderedTex(
                        new Color(0.28f, 0.08f, 0.03f, 0.96f),
                        new Color(1.0f, 0.72f, 0.16f, 1.0f));
                    _hudWarningToastStyle = new GUIStyle(GUI.skin.box)
                    {
                        normal = { background = _hudWarningToastTex, textColor = new Color(1.0f, 0.96f, 0.78f) },
                        fontStyle = FontStyle.Bold,
                        fontSize = 13,
                        alignment = TextAnchor.MiddleLeft,
                        border = new RectOffset(2, 2, 2, 2),
                        padding = new RectOffset(12, 12, 6, 6)
                    };
                }

                float toastY = (_sidecarToastUntil > Time.unscaledTime) ? 108f : 70f;
                var prevColor = GUI.color;
                float alpha = transferRemaining < 1.0f ? Mathf.Clamp01(transferRemaining) : 1.0f;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                var toastRect = new Rect(14, toastY, Mathf.Min(920, UiWidth - 28), 34);
                string prefix = _transferToastIsError ? "⚠  " : "✓  ";
                GUI.Box(toastRect, prefix + _transferToastMsg, _transferToastIsError ? _hudWarningToastStyle : _hudSuccessToastStyle);
                GUI.color = prevColor;
            }

            if (!_showSettings && _activeDevice == null && Cursor.lockState != CursorLockMode.Locked)
            {
                var exitRect = new Rect(UiWidth - 194, 14, 180, 34);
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
            float cx = Mathf.Round(UiWidth * 0.5f);
            float cy = Mathf.Round(UiHeight * 0.5f);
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

            if (ComputerRoomUiState.IsCarryingCat)
            {
                GamepadPromptHelper.GetControllerLabels(out string interactBtn, out _, out _, out bool hasPad);
                string badge = hasPad ? $"[E / {interactBtn}]" : "[E / Click]";
                string text = $"{badge}  Put Patch Down\nSets Patch on the object or floor beneath him (purring...)";
                float measuredW = _promptStyle != null ? _promptStyle.CalcSize(new GUIContent(text)).x + 36f : 560f;
                float promptW = Mathf.Clamp(Mathf.Max(520f, measuredW), 520f, Mathf.Max(520f, UiWidth - 40f));
                var rect = new Rect(cx - promptW * 0.5f, UiHeight - 96, promptW, 56);
                GUI.Box(rect, text, _promptStyle);
            }
            else if (hasTarget)
            {
                var t = Interaction.CurrentTarget;
                GamepadPromptHelper.GetControllerLabels(out string interactBtn, out _, out _, out bool hasPad);
                string badge = hasPad ? $"[E / {interactBtn}]" : "[E]";
                string focusHint = (t is Terminal3279Unit || t is OperatorConsoleUnit)
                    ? (hasPad ? "   •   [T / Y / R-Click] Focus 3D Screen" : "   •   [T / R-Click] Focus 3D Screen")
                    : (t is ComputerRoomCat
                        ? (hasPad ? "   •   [T / Y / R-Click] Pick Up" : "   •   [T / R-Click] Pick Up")
                        : "");
                var text = $"{badge}  {t.DisplayName}{focusHint}\n{t.StatusSummary}";
                float minW = (t is Terminal3279Unit || t is OperatorConsoleUnit || t is ComputerRoomCat) ? 620f : 520f;
                float measuredW = _promptStyle != null ? _promptStyle.CalcSize(new GUIContent(text)).x + 36f : minW;
                float promptW = Mathf.Clamp(Mathf.Max(minW, measuredW), minW, Mathf.Max(minW, UiWidth - 40f));
                var rect = new Rect(cx - promptW * 0.5f, UiHeight - 96, promptW, 56);
                GUI.Box(rect, text, _promptStyle);
            }
        }

        private void DrawDeviceWindow(BaseDeviceUnit unit)
        {
            // Intercept terminal keyboard input BEFORE drawing any window/toolbar buttons so
            // Tab, Shift+Tab, Space, Enter, Arrows, and PF keys are never stolen by IMGUI button focus.
            if (unit is Terminal3279Unit connectedTerm && connectedTerm.IsBuiltInConnected)
            {
                string focusedControl = GUI.GetNameOfFocusedControl();
                bool ftTextFocused = _showIndFilePanel && !string.IsNullOrEmpty(focusedControl) && focusedControl.StartsWith("Ft", StringComparison.Ordinal);
                if (!ftTextFocused)
                    HandleJ3270KeyboardInput(connectedTerm);
            }
            else if (unit is OperatorConsoleUnit activeConsole)
            {
                HandleConsole3DKeyboardInput(activeConsole);
            }

            const float top = 68f;
            float w = Mathf.Min(940f, UiWidth - 40f);
            float h = Mathf.Min(700f, UiHeight - (top + 14f));
            var rect = new Rect((UiWidth - w) * 0.5f, top, w, h);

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
            else if (unit is Keypunch029Unit keypunch029)
                DrawKeypunch029Body(keypunch029);
            else if (unit is Diskette3540Unit disk3540)
                DrawDiskette3540Body(disk3540);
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
                string host = term.IsBuiltInConnected && term.BuiltInSession != null && !string.IsNullOrEmpty(term.BuiltInSession.ConnectedHost)
                    ? term.BuiltInSession.ConnectedHost
                    : term.ActiveTargetHost;
                int port = term.IsBuiltInConnected && term.BuiltInSession != null && term.BuiltInSession.ConnectedPort > 0
                    ? term.BuiltInSession.ConnectedPort
                    : term.ActiveTargetPort;
                string lu = term.ActiveTargetLu;
                var luTag = !string.IsNullOrWhiteSpace(lu) ? $"  [LU: {lu}]" : "";
                return $"{term.UnitDisplayName} — CUU {term.CuuAddress}{luTag}  ({host}:{port})";
            }
            if (unit is Printer1403Unit prt && prt.BoundDeviceInfo != null)
            {
                return $"{prt.DisplayName} — {prt.BoundDeviceInfo.AttachedResource}";
            }
            if (unit is TapeDriveUnit tape)
            {
                string mounted = tape.HasTapeMounted ? tape.SafeMountedFileName : "(Empty)";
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
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Refresh", GUILayout.Width(72)))
                _ = console.RefreshScreenAsync();
            if (GUILayout.Button("devlist", GUILayout.Width(64)))
                _ = console.SendQuickCommandAsync("devlist");
            if (GUILayout.Button("/d a,l", GUILayout.Width(58)))
                _ = console.SendQuickCommandAsync("/d a,l");
            if (GUILayout.Button("/d u,tape", GUILayout.Width(76)))
                _ = console.SendQuickCommandAsync("/d u,tape");
            if (GUILayout.Button("Vary 010 Con", GUILayout.Width(96)))
                _ = VaryConsoleAndSendEnterAsync();
            if (GUILayout.Button("archmode", GUILayout.Width(78)))
                _ = console.SendQuickCommandAsync("archmode");
            if (GUILayout.Button("cpu", GUILayout.Width(44)))
                _ = console.SendQuickCommandAsync("cpu");
            GUILayout.FlexibleSpace();
            GUI.backgroundColor = new Color(0.24f, 0.56f, 0.86f);
            if (GUILayout.Button("3D Focus (Y)", GUILayout.Width(100)))
            {
                var c = console;
                CloseAllPanels();
                Enter3DConsoleFocus(c);
                return;
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.Space(4);

            // Render the live 24-line Hercules CRT directly (no scrollback TextArea — behaves like a real terminal)
            var tex = console.ScreenTexture;
            if (tex != null)
            {
                var crtRect = GUILayoutUtility.GetRect(GUIContent.none, GUIStyle.none, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true), GUILayout.MinHeight(180f));
                GUI.DrawTexture(crtRect, tex, ScaleMode.ScaleToFit);
            }
            else
            {
                GUILayout.Label("Initializing Hercules console CRT...", GUILayout.ExpandHeight(true));
            }

            GUILayout.Space(4);
            GUILayout.Label("Direct-type terminal  •  Enter=Send  •  Up/Down=History  •  Del=Clear  •  Prefix OS commands with your Hercules 3215-C char (commonly '/' or '.')");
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

        private void DrawPrinterStyleButton(Printer1403Unit printer, RoomConfig cfg, string label, string styleKey, float width)
        {
            bool active = string.Equals(printer.VisualStyle, styleKey, StringComparison.OrdinalIgnoreCase);
            GUI.backgroundColor = active ? new Color(0.24f, 0.62f, 0.90f) : Color.white;
            if (GUILayout.Button(label, GUILayout.Width(width), GUILayout.Height(24)) && !active)
            {
                printer.ApplyVisualStyle(styleKey);
                cfg.SetPrinterVisualStyle(printer.CuuAddress, styleKey);
                RoomConfigService.Save(cfg);
                _actionFeedback = $"Switched printer {printer.CuuAddress} appearance & audio to {label} (saved).";
            }
            GUI.backgroundColor = Color.white;
        }

        private void DrawPrinterSilenceButton(Printer1403Unit printer, RoomConfig cfg)
        {
            if (printer == null || cfg == null) return;
            bool silenced = printer.IsSilenced;
            GUI.backgroundColor = silenced ? new Color(0.82f, 0.56f, 0.16f) : new Color(0.22f, 0.62f, 0.34f);
            if (GUILayout.Button(silenced ? "Silenced (Unmute)" : "Silence Printer", GUILayout.Width(132), GUILayout.Height(24)))
            {
                bool next = !silenced;
                printer.SetSilenced(next);
                cfg.SetPrinterSilenced(printer.CuuAddress, next);
                RoomConfigService.Save(cfg);
                RoomProfileService.SaveProfile(cfg.ProfileName, cfg);
                _actionFeedback = next
                    ? $"Silenced printer {printer.CuuAddress} (still printing & capturing output, saved for this profile)."
                    : $"Restored sound for printer {printer.CuuAddress} (saved for this profile).";
            }
            GUI.backgroundColor = Color.white;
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

            // Allow switching any system line printer (1403 / 3211 / 3203) between 1403, 3211+3811, 3287, and Proprinter XL
            if (cfg != null)
            {
                GUILayout.BeginHorizontal(GUI.skin.box);
                bool isNative3800 = !string.IsNullOrEmpty(printer.DeviceModel) &&
                                    printer.DeviceModel.StartsWith("3800", StringComparison.OrdinalIgnoreCase);
                if (isNative3800)
                {
                    GUILayout.Label("IBM 3800 Model 1 — Electrophotographic Continuous-Form Laser Subsystem (20,040 LPM • White Bond)");
                }
                else
                {
                    GUILayout.Label("Printer Appearance & Sound:", GUILayout.Width(175));
                    DrawPrinterStyleButton(printer, cfg, "IBM 1403", "1403", 76);
                    DrawPrinterStyleButton(printer, cfg, "IBM 3211", "3211", 76);
                    DrawPrinterStyleButton(printer, cfg, "IBM 3800", "3800", 76);
                    DrawPrinterStyleButton(printer, cfg, "IBM 3287", "3287", 76);
                    DrawPrinterStyleButton(printer, cfg, "Proprinter XL", "Proprinter", 98);
                }
                GUILayout.FlexibleSpace();
                DrawPrinterSilenceButton(printer, cfg);
                GUILayout.EndHorizontal();
                GUILayout.Space(4);

                if (printer.IsLaserPrinter3800 && !printer.IsSockDevPrinter)
                {
                    DrawPrinter3800NativeBody(printer);
                    return;
                }
            }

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

            bool sidecarPrinterReady = RoomDeviceManager.Instance != null && RoomDeviceManager.Instance.IsSidecarAvailable;
            if (sidecarPrinterReady)
            {
                GUILayout.BeginHorizontal(GUI.skin.box);
                GUI.contentColor = new Color(0.45f, 1.0f, 0.58f);
                GUILayout.Label("Encrypted Sidecar Active (X25519 + AES-256)", GUILayout.Width(295));
                GUI.contentColor = Color.white;
                GUI.backgroundColor = _printerUseSidecarView ? new Color(0.24f, 0.56f, 0.86f) : Color.white;
                if (GUILayout.Button("Remote Printouts (Sidecar)", GUILayout.Width(180)))
                {
                    _printerUseSidecarView = true;
                    _ = RefreshSidecarPrintoutListAsync();
                }
                GUI.backgroundColor = !_printerUseSidecarView ? new Color(0.24f, 0.56f, 0.86f) : Color.white;
                if (GUILayout.Button("Local Printouts", GUILayout.Width(120)))
                    _printerUseSidecarView = false;
                GUI.backgroundColor = Color.white;
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                GUILayout.Space(4);
            }
            else
            {
                _printerUseSidecarView = false;
            }

            if (_printerUseSidecarView && sidecarPrinterReady)
            {
                GUI.enabled = !_sidecarBusy;
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Refresh Remote Printouts", GUILayout.Width(175)))
                    _ = RefreshSidecarPrintoutListAsync();
                if (GUILayout.Button("Download & View Selected", GUILayout.Width(185)) &&
                    _selectedSidecarPrintoutIdx >= 0 && _selectedSidecarPrintoutIdx < _sidecarPrintoutFiles.Count)
                {
                    _ = DownloadAndViewSidecarPrintoutAsync(_sidecarPrintoutFiles[_selectedSidecarPrintoutIdx]);
                }
                GUILayout.FlexibleSpace();
                GUILayout.Label("Remote Dir: printouts/");
                GUILayout.EndHorizontal();
                GUI.enabled = true;

                GUILayout.Space(4);
                GUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
                _printerListScroll = GUILayout.BeginScrollView(_printerListScroll, GUILayout.Width(270));
                if (_sidecarPrintoutFiles.Count == 0)
                {
                    GUILayout.Label("(no remote printout files — click Refresh Remote Printouts)");
                }
                else
                {
                    for (int i = 0; i < _sidecarPrintoutFiles.Count; i++)
                    {
                        var sf = _sidecarPrintoutFiles[i];
                        string label = $"{(i == _selectedSidecarPrintoutIdx ? "▶ " : "  ")}{sf.Name} ({sf.SizeBytes:N0} B)";
                        if (GUILayout.Button(label, GUI.skin.label))
                        {
                            _selectedSidecarPrintoutIdx = i;
                            _ = DownloadAndViewSidecarPrintoutAsync(sf);
                        }
                    }
                }
                GUILayout.EndScrollView();

                _printerTextScroll = GUILayout.BeginScrollView(_printerTextScroll, GUILayout.ExpandWidth(true));
                GUILayout.TextArea(_printoutText, _printerMonoStyle, GUILayout.ExpandHeight(true));
                GUILayout.EndScrollView();
                GUILayout.EndHorizontal();
                return;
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

        // IBM 3287 Cluster Printer PDF browser state (mirrors 1403 split-pane PDF viewer)
        private List<PrintoutFileInfo> _printout3287Files = new List<PrintoutFileInfo>();
        private int _selected3287PdfIdx = -1; // -1 = Live Stream (Tail), >= 0 = generated PDF
        private int _last3287PdfRevision = -1;
        private string _last3287PrinterCuu = "";

        private void Refresh3287PdfList(Printer1403Unit printer, bool autoSelectNewest = false, string selectPath = null)
        {
            if (printer == null) return;

            string prevSelectedPath = !string.IsNullOrEmpty(selectPath)
                ? selectPath
                : (_selected3287PdfIdx >= 0 && _selected3287PdfIdx < _printout3287Files.Count
                    ? _printout3287Files[_selected3287PdfIdx].FullPath
                    : null);

            _printout3287Files.Clear();
            _last3287PrinterCuu = printer.CuuAddress ?? "";
            _last3287PdfRevision = printer.PdfGenerationRevision;

            string dir3287 = printer.Get3287PdfDirectory();
            if (!string.IsNullOrWhiteSpace(dir3287) && Directory.Exists(dir3287))
            {
                try
                {
                    var pdfs = Directory.GetFiles(dir3287, "*.pdf", SearchOption.TopDirectoryOnly);
                    Array.Sort(pdfs, (a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
                    for (int i = 0; i < pdfs.Length; i++)
                    {
                        try
                        {
                            var fi = new FileInfo(pdfs[i]);
                            _printout3287Files.Add(new PrintoutFileInfo
                            {
                                FileName = fi.Name,
                                FullPath = fi.FullName,
                                SizeBytes = fi.Length,
                                LastModifiedUtc = fi.LastWriteTimeUtc
                            });
                        }
                        catch { }
                    }
                }
                catch { }
            }

            int newIdx = -1;
            if (!string.IsNullOrEmpty(prevSelectedPath))
            {
                for (int i = 0; i < _printout3287Files.Count; i++)
                {
                    if (string.Equals(_printout3287Files[i].FullPath, prevSelectedPath, StringComparison.OrdinalIgnoreCase))
                    {
                        newIdx = i;
                        break;
                    }
                }
            }

            if (newIdx < 0 && autoSelectNewest && _printout3287Files.Count > 0)
                newIdx = 0;

            _selected3287PdfIdx = newIdx;
            if (_selected3287PdfIdx >= 0 && _selected3287PdfIdx < _printout3287Files.Count)
            {
                OpenPdfInBuiltInViewer(_printout3287Files[_selected3287PdfIdx].FullPath);
            }
            else
            {
                CloseBuiltInPdfViewer();
            }
        }

        private void DrawClusterPrinter3287Body(Printer1403Unit printer)
        {
            string cuu = printer.CuuAddress ?? "";
            if (!string.Equals(_last3287PrinterCuu, cuu, StringComparison.OrdinalIgnoreCase))
            {
                Refresh3287PdfList(printer, autoSelectNewest: true);
            }
            else if (_last3287PdfRevision != printer.PdfGenerationRevision)
            {
                // A new 3287 job PDF just finished rendering: refresh list and auto-open if we were on live stream
                bool wasOnLive = _selected3287PdfIdx < 0;
                Refresh3287PdfList(printer, autoSelectNewest: wasOnLive, selectPath: wasOnLive ? printer.LastGeneratedPdfPath : null);
            }

            string lu = printer.Resolve3287LuName();
            string host = RoomDeviceManager.Instance?.Config?.GetHerculesHost() ?? "127.0.0.1";
            int port = (RoomDeviceManager.Instance?.LatestSnapshot != null && RoomDeviceManager.Instance.LatestSnapshot.Tn3270Port > 0)
                ? RoomDeviceManager.Instance.LatestSnapshot.Tn3270Port
                : (RoomDeviceManager.Instance?.Config?.Tn3270Port ?? 3270);
            var cfg = RoomDeviceManager.Instance?.Config;

            GUILayout.BeginHorizontal();
            GUI.backgroundColor = printer.Is3287Connected ? new Color(0.22f, 0.72f, 0.35f) : new Color(0.28f, 0.55f, 0.85f);
            if (GUILayout.Button(printer.Is3287Connected ? $"Reconnect LU {lu}" : $"Connect LU {lu}", GUILayout.Width(145)))
            {
                printer.DisconnectBuiltIn3287();
                _ = printer.ConnectBuiltIn3287Async();
                _actionFeedback = $"Connecting IBM 3287 (LU {lu}) to {host}:{port}...";
            }
            GUI.backgroundColor = Color.white;
            if (printer.Is3287Connected && GUILayout.Button("Disconnect", GUILayout.Width(90)))
            {
                printer.DisconnectBuiltIn3287();
                _actionFeedback = $"Disconnected IBM 3287 (LU {lu}).";
            }
            if (GUILayout.Button("Clear Paper", GUILayout.Width(90)))
            {
                printer.Clear3287Buffer();
                _actionFeedback = "Cleared 3287 print buffer.";
            }
            if (GUILayout.Button("Refresh PDFs", GUILayout.Width(100)))
            {
                Refresh3287PdfList(printer, autoSelectNewest: false);
            }
            DrawPrinterSilenceButton(printer, cfg);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Save .txt", GUILayout.Width(76)))
            {
                _actionFeedback = printer.Save3287BufferToDisk();
            }
            GUI.backgroundColor = new Color(0.24f, 0.56f, 0.86f);
            if (GUILayout.Button("Save PDF", GUILayout.Width(82)))
            {
                _actionFeedback = printer.Save3287BufferAsPdf(out string newPdf);
                if (!string.IsNullOrEmpty(newPdf))
                    Refresh3287PdfList(printer, autoSelectNewest: true, selectPath: newPdf);
            }
            GUI.backgroundColor = Color.white;
            if (_selected3287PdfIdx >= 0 && _selected3287PdfIdx < _printout3287Files.Count)
            {
                GUI.backgroundColor = new Color(0.22f, 0.72f, 0.35f);
                if (GUILayout.Button("Open PDF in Viewer", GUILayout.Width(145)))
                {
                    OpenFileInOsViewer(_printout3287Files[_selected3287PdfIdx].FullPath);
                }
                GUI.backgroundColor = Color.white;
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            string statusLine = $"TN3270E {host}:{port} • LU {lu} • {(printer.Is3287Connected ? "LIVE" : "Offline")} • {printer.Total3287LinesReceived:N0} lines";
            if (printer.Is3287JobReceiving)
                statusLine += " • Receiving job (auto-PDF on completion)...";
            else if (cfg != null && cfg.AutoGeneratePrinterPdfs)
                statusLine += " • Auto-PDF ON";
            GUILayout.Label(statusLine);
            GUILayout.FlexibleSpace();
            GUILayout.Label($"PDF Dir: {printer.Get3287PdfDirectory()}");
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            GUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));

            // Left pane: Live Stream (fast capped tail) + generated 3287 PDFs (newest first)
            _printerListScroll = GUILayout.BeginScrollView(_printerListScroll, GUILayout.Width(270));
            GUI.backgroundColor = _selected3287PdfIdx < 0 ? new Color(0.24f, 0.56f, 0.86f) : Color.white;
            string liveLabel = $"{(_selected3287PdfIdx < 0 ? "▶ " : "  ")}Live Stream (Tail)";
            if (GUILayout.Button(liveLabel, GUILayout.Height(24)))
            {
                _selected3287PdfIdx = -1;
                CloseBuiltInPdfViewer();
            }
            GUI.backgroundColor = Color.white;

            GUILayout.Space(6);
            GUILayout.Label($"Generated PDFs ({_printout3287Files.Count})");
            if (_printout3287Files.Count == 0)
            {
                GUILayout.Label("(no 3287 PDFs yet — completed jobs auto-render here when Auto-PDF is enabled)");
            }
            else
            {
                for (int i = 0; i < _printout3287Files.Count; i++)
                {
                    var f = _printout3287Files[i];
                    string label = $"{(i == _selected3287PdfIdx ? "▶ " : "  ")}{f.FileName} ({f.SizeBytes:N0} B)";
                    if (GUILayout.Button(label, GUI.skin.label))
                    {
                        float now = Time.unscaledTime;
                        bool isDoubleClick = (i == _lastPrintoutClickIdx) && (now - _lastPrintoutClickTime <= 0.42f);
                        _lastPrintoutClickIdx = i;
                        _lastPrintoutClickTime = now;

                        _selected3287PdfIdx = i;
                        OpenPdfInBuiltInViewer(f.FullPath);

                        if (isDoubleClick)
                            OpenFileInOsViewer(f.FullPath);
                    }
                }
            }
            GUILayout.EndScrollView();

            // Right pane: Built-in PDFium page viewer (when a PDF is selected) or fast capped live tail
            if (_selected3287PdfIdx >= 0 && _selected3287PdfIdx < _printout3287Files.Count)
            {
                var sel = _printout3287Files[_selected3287PdfIdx];
                string fallback = $"[3287 PDF Printout Selected]\n\nFile: {sel.FullPath}\nSize: {sel.SizeBytes:N0} bytes\n\nDouble-click the filename or click 'Open PDF in Viewer' to open externally.";
                DrawBuiltInPdfViewerPane(sel.FullPath, fallback);
            }
            else
            {
                _printerTextScroll = GUILayout.BeginScrollView(_printerTextScroll, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                GUILayout.TextArea(printer.Get3287LiveTailText(120, 12000), _printerMonoStyle, GUILayout.ExpandHeight(true));
                GUILayout.EndScrollView();
            }

            GUILayout.EndHorizontal();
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
                // Keep a rolling 4-page (4 x 66 = 264 lines) tail buffer for continuous logs like hardcopy.log
                // without modifying the underlying file on disk.
                _printoutText = RoomDeviceManager.Instance.PrinterService.ReadTail(file.FullPath, 264);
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
        private string _tapeRemotePathInput = "tapes/TAPE01.aws";

        // Sidecar encrypted remote file browser & transfer state (optional)
        private bool _tapeUseSidecarView;
        private string _sidecarTapeSubdir = "";
        private List<string> _sidecarTapeSubdirs = new List<string>();
        private List<SidecarFileEntry> _sidecarTapeFiles = new List<SidecarFileEntry>();
        private int _selectedSidecarTapeIndex = -1;
        private bool _punchUseSidecarView;
        private string _sidecarPunchSubdir = "";
        private List<string> _sidecarPunchSubdirs = new List<string>();
        private List<SidecarFileEntry> _sidecarPunchFiles = new List<SidecarFileEntry>();
        private int _selectedSidecarPunchIndex = -1;
        private bool _printerUseSidecarView;
        private List<SidecarFileEntry> _sidecarPrintoutFiles = new List<SidecarFileEntry>();
        private int _selectedSidecarPrintoutIdx = -1;
        private bool _sidecarBusy;

        // Card Reader / Punch "Create New" & remote sockdev redirect prompt state
        private bool _showCreateDeckPanel;
        private string _newDeckFileName = "NEWJOB.jcl";
        private bool _newDeckIncludeJclHeader = true;
        private bool _showCreatePunchPanel;
        private string _newPunchFileName = "PUNCH01.pch";
        private bool _newPunchDevinitAfterCreate = true;
        private CardDeckFileInfo _pendingRemoteDeck;
        private HerculesDeviceInfo _pendingRemoteReader;
        private HerculesDeviceInfo _pendingRemoteSockDevFallback;

        private void DrawTapeDriveBody(TapeDriveUnit tape)
        {
            var mgr = RoomDeviceManager.Instance;
            bool isRemote = mgr != null && mgr.IsRemoteHerculesHost;
            bool sidecarReady = mgr != null && mgr.IsSidecarAvailable;
            bool hasTapePrefix = mgr?.Config != null && !string.IsNullOrWhiteSpace(mgr.Config.RemoteTapePathPrefix);

            if (sidecarReady)
            {
                GUILayout.BeginHorizontal(GUI.skin.box);
                GUI.contentColor = new Color(0.45f, 1.0f, 0.58f);
                GUILayout.Label("Encrypted Sidecar Active (ECDH + AES-256)", GUILayout.Width(285));
                GUI.contentColor = Color.white;
                GUI.backgroundColor = _tapeUseSidecarView ? new Color(0.24f, 0.56f, 0.86f) : Color.white;
                if (GUILayout.Button("Remote Host (Sidecar)", GUILayout.Width(160)))
                {
                    _tapeUseSidecarView = true;
                    _ = RefreshSidecarTapeListAsync();
                }
                GUI.backgroundColor = !_tapeUseSidecarView ? new Color(0.24f, 0.56f, 0.86f) : Color.white;
                if (GUILayout.Button("Local Machine", GUILayout.Width(120)))
                    _tapeUseSidecarView = false;
                GUI.backgroundColor = Color.white;
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                GUILayout.Space(4);
            }
            else
            {
                _tapeUseSidecarView = false;
            }

            if (_tapeUseSidecarView && sidecarReady)
            {
                DrawSidecarTapeDriveBody(tape);
                return;
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Refresh Tape Directory", GUILayout.Width(160)))
                RefreshTapeList();
            if (GUILayout.Button("Load Selected", GUILayout.Width(115)) && _selectedTapeIndex >= 0 && _selectedTapeIndex < _tapeFiles.Count)
                _ = MountSelectedTapeAsync(tape, _tapeFiles[_selectedTapeIndex]);
            if (GUILayout.Button("Unload", GUILayout.Width(80)))
                _ = DismountTapeAsync(tape);

            if (sidecarReady && _selectedTapeIndex >= 0 && _selectedTapeIndex < _tapeFiles.Count)
            {
                GUI.enabled = !_sidecarBusy;
                GUI.backgroundColor = new Color(0.26f, 0.54f, 0.86f);
                if (GUILayout.Button(_sidecarBusy ? "Uploading..." : "Upload to Host", GUILayout.Width(125)))
                    _ = UploadLocalTapeToSidecarAsync(_tapeFiles[_selectedTapeIndex]);
                GUI.backgroundColor = Color.white;
                GUI.enabled = true;
            }

            GUI.backgroundColor = _showCreateTapePanel ? new Color(0.24f, 0.56f, 0.86f) : new Color(0.22f, 0.68f, 0.36f);
            if (GUILayout.Button(_showCreateTapePanel ? "Hide Create Tape" : "+ Create New Tape...", GUILayout.Width(160)))
            {
                _showCreateTapePanel = !_showCreateTapePanel;
                if (_showCreateTapePanel)
                    _tapeUseRemoteHetinit = isRemote && !hasTapePrefix;
            }
            GUI.backgroundColor = Color.white;

            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            if (isRemote && !hasTapePrefix && !sidecarReady)
            {
                GUILayout.Space(4);
                GUILayout.BeginVertical(GUI.skin.box);
                GUI.contentColor = new Color(1.0f, 0.84f, 0.38f);
                GUILayout.Label($"Remote Hercules Host ({mgr.HerculesHostOs}) — Local tape files cannot be read directly by the remote host.");
                if (mgr.SidecarProbeCompleted && !mgr.IsSidecarAvailable && !string.IsNullOrEmpty(mgr.SidecarStatusMessage))
                    GUILayout.Label($"Warning: {mgr.SidecarStatusMessage}");
                GUI.contentColor = Color.white;
                GUILayout.Label("To load an existing local tape, manually copy it to the remote host's tape directory (or configure a Remote Tape Prefix in Settings), or load a remote host path directly:");
                GUILayout.BeginHorizontal();
                GUILayout.Label("Remote Path:", GUILayout.Width(88));
                _tapeRemotePathInput = GUILayout.TextField(_tapeRemotePathInput ?? "");
                if (GUILayout.Button("Load Remote Path", GUILayout.Width(135)) && !string.IsNullOrWhiteSpace(_tapeRemotePathInput))
                    _ = LoadRemoteTapePathAsync(tape, _tapeRemotePathInput.Trim());
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
            }

            // Subdirectory navigation bar
            GUILayout.BeginHorizontal();
            bool inSubdir = !string.IsNullOrEmpty(_tapeCurrentSubdir);
            GUI.enabled = inSubdir;
            if (GUILayout.Button("Root", GUILayout.Width(54)))
            {
                _tapeCurrentSubdir = "";
                _tapeScroll = Vector2.zero;
                RefreshTapeList();
            }
            if (GUILayout.Button("Up", GUILayout.Width(44)))
            {
                NavigateTapeDirUp();
            }
            GUI.enabled = true;

            string rootDir = RoomDeviceManager.Instance?.Config?.TapeDirectory ?? "";
            string displayDir = inSubdir
                ? Path.Combine(rootDir, _tapeCurrentSubdir)
                : rootDir;
            GUILayout.Label($"Dir: {displayDir}");
            GUILayout.EndHorizontal();

            if (_showCreateTapePanel)
            {
                GUILayout.Space(6);
                DrawCreateTapePanel(tape.CuuAddress, library3494: null);
            }

            GUILayout.Space(4);
            _tapeScroll = GUILayout.BeginScrollView(_tapeScroll, GUILayout.ExpandHeight(true));

            if (inSubdir)
            {
                GUI.contentColor = new Color(0.95f, 0.84f, 0.45f);
                if (GUILayout.Button("   [DIR]  ..   (Parent Folder)", GUI.skin.label))
                {
                    NavigateTapeDirUp();
                }
                GUI.contentColor = Color.white;
            }

            for (int d = 0; d < _tapeSubdirs.Count; d++)
            {
                string dirName = _tapeSubdirs[d];
                GUI.contentColor = new Color(0.95f, 0.84f, 0.45f);
                if (GUILayout.Button($"   [DIR]  {dirName}/", GUI.skin.label))
                {
                    _tapeCurrentSubdir = string.IsNullOrEmpty(_tapeCurrentSubdir)
                        ? dirName
                        : Path.Combine(_tapeCurrentSubdir, dirName);
                    _tapeScroll = Vector2.zero;
                    RefreshTapeList();
                    GUI.contentColor = Color.white;
                    break;
                }
                GUI.contentColor = Color.white;
            }

            if (_tapeSubdirs.Count == 0 && _tapeFiles.Count == 0)
            {
                GUILayout.Label("No .aws or .het tape files found in this directory.");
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

        private void NavigateTapeDirUp()
        {
            if (string.IsNullOrEmpty(_tapeCurrentSubdir))
                return;
            string parent = Path.GetDirectoryName(_tapeCurrentSubdir);
            _tapeCurrentSubdir = parent ?? "";
            _tapeScroll = Vector2.zero;
            RefreshTapeList();
        }

        private void DrawSidecarTapeDriveBody(TapeDriveUnit tape)
        {
            GUI.enabled = !_sidecarBusy;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Refresh Remote", GUILayout.Width(130)))
                _ = RefreshSidecarTapeListAsync();
            if (GUILayout.Button("Load Selected", GUILayout.Width(115)) &&
                _selectedSidecarTapeIndex >= 0 && _selectedSidecarTapeIndex < _sidecarTapeFiles.Count)
            {
                _ = LoadRemoteTapePathAsync(tape, _sidecarTapeFiles[_selectedSidecarTapeIndex].HostPath);
            }
            if (GUILayout.Button("Unload", GUILayout.Width(80)))
                _ = DismountTapeAsync(tape);
            if (GUILayout.Button("Backup Tape to Local", GUILayout.Width(160)) &&
                _selectedSidecarTapeIndex >= 0 && _selectedSidecarTapeIndex < _sidecarTapeFiles.Count)
            {
                _ = DownloadSidecarTapeBackupAsync(_sidecarTapeFiles[_selectedSidecarTapeIndex]);
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            GUI.enabled = true;

            bool inSubdir = !string.IsNullOrEmpty(_sidecarTapeSubdir);
            GUILayout.BeginHorizontal();
            GUI.enabled = inSubdir && !_sidecarBusy;
            if (GUILayout.Button("Root", GUILayout.Width(54)))
            {
                _sidecarTapeSubdir = "";
                _ = RefreshSidecarTapeListAsync();
            }
            if (GUILayout.Button("Up", GUILayout.Width(44)))
            {
                int idx = _sidecarTapeSubdir.LastIndexOf('/');
                _sidecarTapeSubdir = idx > 0 ? _sidecarTapeSubdir.Substring(0, idx) : "";
                _ = RefreshSidecarTapeListAsync();
            }
            GUI.enabled = true;
            GUILayout.Label($"Remote Dir: tapes/{_sidecarTapeSubdir}");
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            _tapeScroll = GUILayout.BeginScrollView(_tapeScroll, GUILayout.ExpandHeight(true));
            if (inSubdir)
            {
                GUI.contentColor = new Color(0.95f, 0.84f, 0.45f);
                if (GUILayout.Button("   [DIR]  ..   (Parent Folder)", GUI.skin.label))
                {
                    int idx = _sidecarTapeSubdir.LastIndexOf('/');
                    _sidecarTapeSubdir = idx > 0 ? _sidecarTapeSubdir.Substring(0, idx) : "";
                    _ = RefreshSidecarTapeListAsync();
                }
                GUI.contentColor = Color.white;
            }
            for (int d = 0; d < _sidecarTapeSubdirs.Count; d++)
            {
                string dn = _sidecarTapeSubdirs[d];
                GUI.contentColor = new Color(0.95f, 0.84f, 0.45f);
                if (GUILayout.Button($"   [DIR]  {dn}/", GUI.skin.label))
                {
                    _sidecarTapeSubdir = string.IsNullOrEmpty(_sidecarTapeSubdir) ? dn : $"{_sidecarTapeSubdir}/{dn}";
                    _ = RefreshSidecarTapeListAsync();
                    GUI.contentColor = Color.white;
                    break;
                }
                GUI.contentColor = Color.white;
            }
            if (_sidecarTapeSubdirs.Count == 0 && _sidecarTapeFiles.Count == 0)
            {
                GUILayout.Label("No authorized .aws or .het tape files in this remote directory.");
            }
            else
            {
                for (int i = 0; i < _sidecarTapeFiles.Count; i++)
                {
                    var f = _sidecarTapeFiles[i];
                    string label = $"{(i == _selectedSidecarTapeIndex ? "▶ " : "   ")}{f.Name}  ({f.SizeBytes:N0} bytes)";
                    if (GUILayout.Button(label, GUI.skin.label))
                        _selectedSidecarTapeIndex = i;
                }
            }
            GUILayout.EndScrollView();
        }

        private async System.Threading.Tasks.Task RefreshSidecarTapeListAsync()
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || !mgr.IsSidecarAvailable) return;
            _sidecarBusy = true;
            try
            {
                var listing = await mgr.Sidecar.ListDirectoryAsync("tapes", _sidecarTapeSubdir);
                if (listing.Success)
                {
                    _sidecarTapeSubdirs = listing.Subdirectories;
                    _sidecarTapeFiles = listing.Files;
                    _selectedSidecarTapeIndex = _sidecarTapeFiles.Count > 0 ? 0 : -1;
                }
                else
                {
                    _actionFeedback = $"Sidecar list failed: {listing.ErrorMessage}";
                }
            }
            finally { _sidecarBusy = false; }
        }

        private async System.Threading.Tasks.Task DownloadSidecarTapeBackupAsync(SidecarFileEntry entry)
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || !mgr.IsSidecarAvailable || entry == null) return;
            _sidecarBusy = true;
            try
            {
                string localDir = mgr.TapeService != null && !string.IsNullOrWhiteSpace(mgr.TapeService.RootDirectory)
                    ? mgr.TapeService.ResolveSubdirectory(_tapeCurrentSubdir)
                    : (mgr.Config?.TapeDirectory ?? Path.Combine(RoomConfigService.ProfileDirectory, "ExternalData", "Tapes"));
                string destPath = Path.Combine(localDir, entry.Name);
                _actionFeedback = $"Backing up {entry.Name} (encrypted)...";
                var res = await mgr.Sidecar.DownloadFileAsync("tapes", entry.RelativePath, destPath, overwrite: false);
                if (res.Success)
                {
                    RefreshTapeList();
                    _actionFeedback = $"Backed up {entry.Name} ({res.BytesTransferred:N0} bytes) to {localDir}.";
                }
                else
                {
                    _actionFeedback = $"Backup failed: {res.ErrorMessage}";
                }
            }
            finally { _sidecarBusy = false; }
        }

        private async System.Threading.Tasks.Task UploadLocalTapeToSidecarAsync(TapeFileInfo file)
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || !mgr.IsSidecarAvailable || file == null) return;
            _sidecarBusy = true;
            try
            {
                string remoteRel = string.IsNullOrEmpty(_sidecarTapeSubdir)
                    ? file.FileName
                    : $"{_sidecarTapeSubdir}/{file.FileName}";
                _actionFeedback = $"Uploading {file.FileName} to remote host (encrypted)...";
                var res = await mgr.Sidecar.UploadFileAsync("tapes", remoteRel, file.FullPath, overwrite: false);
                if (res.Success)
                {
                    _actionFeedback = $"Uploaded {file.FileName} ({res.BytesTransferred:N0} bytes) to remote host.";
                    ShowHudTransferToast($"Sidecar upload complete: {file.FileName} ({res.BytesTransferred:N0} B) — ready to mount");
                    await RefreshSidecarTapeListAsync();
                }
                else
                {
                    _actionFeedback = $"Upload failed: {res.ErrorMessage}";
                    ShowHudTransferToast($"Sidecar upload failed ({file.FileName}): {res.ErrorMessage}", isError: true);
                }
            }
            finally { _sidecarBusy = false; }
        }

        private async System.Threading.Tasks.Task RefreshSidecarPunchListAsync()
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || !mgr.IsSidecarAvailable) return;
            _sidecarBusy = true;
            try
            {
                var listing = await mgr.Sidecar.ListDirectoryAsync("punch", _sidecarPunchSubdir);
                if (listing.Success)
                {
                    _sidecarPunchSubdirs = listing.Subdirectories;
                    _sidecarPunchFiles = listing.Files;
                    _selectedSidecarPunchIndex = _sidecarPunchFiles.Count > 0 ? 0 : -1;
                }
                else
                {
                    _actionFeedback = $"Sidecar punch list failed: {listing.ErrorMessage}";
                }
            }
            finally { _sidecarBusy = false; }
        }

        private async System.Threading.Tasks.Task DownloadSidecarPunchFileAsync(SidecarFileEntry entry)
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || !mgr.IsSidecarAvailable || entry == null) return;
            _sidecarBusy = true;
            try
            {
                string localDir = mgr.CardService != null && !string.IsNullOrWhiteSpace(mgr.CardService.PunchRootDirectory)
                    ? mgr.CardService.ResolvePunchSubdirectory(_punchCurrentSubdir)
                    : (mgr.Config?.CardPunchDirectory ?? Path.Combine(RoomConfigService.ProfileDirectory, "ExternalData", "CardPunch"));
                string destPath = Path.Combine(localDir, entry.Name);
                _actionFeedback = $"Downloading remote punch {entry.Name} (encrypted)...";
                var res = await mgr.Sidecar.DownloadFileAsync("punch", entry.RelativePath, destPath, overwrite: true);
                if (res.Success)
                {
                    RefreshCardLists();
                    _cardPreviewText = mgr.CardService != null
                        ? mgr.CardService.PreviewDeck(destPath, _cardForceEbcdic)
                        : File.ReadAllText(destPath);
                    _actionFeedback = $"Downloaded {entry.Name} ({res.BytesTransferred:N0} bytes) from remote punch.";
                }
                else
                {
                    _actionFeedback = $"Remote punch download failed: {res.ErrorMessage}";
                }
            }
            finally { _sidecarBusy = false; }
        }

        private async System.Threading.Tasks.Task RefreshSidecarPrintoutListAsync()
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || !mgr.IsSidecarAvailable) return;
            _sidecarBusy = true;
            try
            {
                var listing = await mgr.Sidecar.ListDirectoryAsync("printouts", "");
                if (listing.Success)
                {
                    _sidecarPrintoutFiles = listing.Files;
                    _selectedSidecarPrintoutIdx = _sidecarPrintoutFiles.Count > 0 ? 0 : -1;
                }
                else
                {
                    _actionFeedback = $"Sidecar printout list failed: {listing.ErrorMessage}";
                }
            }
            finally { _sidecarBusy = false; }
        }

        private async System.Threading.Tasks.Task DownloadAndViewSidecarPrintoutAsync(SidecarFileEntry entry)
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || !mgr.IsSidecarAvailable || entry == null) return;
            _sidecarBusy = true;
            try
            {
                string localDir = !string.IsNullOrWhiteSpace(mgr.Config?.PrinterOutputDirectory)
                    ? mgr.Config.PrinterOutputDirectory
                    : Path.Combine(RoomConfigService.ProfileDirectory, "ExternalData", "Printers");
                string destPath = Path.Combine(localDir, entry.Name);
                _actionFeedback = $"Downloading remote printout {entry.Name} (encrypted)...";
                var res = await mgr.Sidecar.DownloadFileAsync("printouts", entry.RelativePath, destPath, overwrite: true);
                if (res.Success)
                {
                    _printoutText = mgr.PrinterService != null
                        ? mgr.PrinterService.ReadTail(destPath, 264)
                        : File.ReadAllText(destPath);
                    _scrollPrinterToBottom = true;
                    _actionFeedback = $"Downloaded remote printout {entry.Name} ({res.BytesTransferred:N0} bytes).";
                }
                else
                {
                    _actionFeedback = $"Remote printout download failed: {res.ErrorMessage}";
                }
            }
            finally { _sidecarBusy = false; }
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
            _tapeAutoMountAfterCreate = GUILayout.Toggle(_tapeAutoMountAfterCreate, $" Auto-Load on {targetCuu}", GUILayout.Width(185));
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
                : (_tapeAutoMountAfterCreate ? $"Create & Load on {targetCuu}" : "Create Tape File");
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
                            _actionFeedback = mRes.Success ? $"Created & loaded {remoteFile} on {targetCuu}." : $"Created, but load failed: {mRes.ErrorMessage}";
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
                    string tapeDir = mgr.TapeService != null && !string.IsNullOrWhiteSpace(mgr.TapeService.RootDirectory)
                        ? mgr.TapeService.ResolveSubdirectory(_tapeCurrentSubdir)
                        : mgr.Config?.TapeDirectory;
                    if (string.IsNullOrWhiteSpace(tapeDir))
                        tapeDir = Path.Combine(RoomConfigService.ProfileDirectory, "ExternalData", "Tapes");

                    string fname = Path.GetFileName((_tapeNewFileName ?? "TAPE01.aws").Trim());
                    if (string.IsNullOrWhiteSpace(fname)) fname = "TAPE01.aws";
                    if (!fname.EndsWith(".aws", StringComparison.OrdinalIgnoreCase) && !fname.EndsWith(".het", StringComparison.OrdinalIgnoreCase))
                        fname += ".aws";
                    string fullPath = Path.Combine(tapeDir, fname);
                    if (File.Exists(fullPath))
                    {
                        _actionFeedback = $"Tape '{fname}' already exists in this folder — refusing to overwrite. Choose a different filename.";
                        return;
                    }

                    if (!TapeLibraryService.CreateLocalAwsTape(fullPath, _tapeNewVolser, _tapeNewOwner, _tapeUnlabeledNl, out string err))
                    {
                        _actionFeedback = $"Failed to create local tape: {err}";
                        return;
                    }

                    RefreshTapeList();
                    if (mgr.IsRemoteHerculesHost && mgr.IsSidecarAvailable)
                    {
                        string remoteRel = string.IsNullOrEmpty(_sidecarTapeSubdir) ? fname : $"{_sidecarTapeSubdir}/{fname}";
                        _actionFeedback = $"Uploading {fname} to remote host via encrypted sidecar...";
                        var upRes = await mgr.Sidecar.UploadFileAsync("tapes", remoteRel, fullPath, overwrite: false);
                        if (!upRes.Success)
                        {
                            _actionFeedback = $"Created local tape {fname}, but encrypted sidecar upload failed: {upRes.ErrorMessage}";
                            ShowHudTransferToast($"Sidecar upload failed ({fname}): {upRes.ErrorMessage}", isError: true);
                            return;
                        }
                        ShowHudTransferToast($"Sidecar upload complete: {fname} ({upRes.BytesTransferred:N0} B)");
                        await RefreshSidecarTapeListAsync();

                        if (_tapeAutoMountAfterCreate && !string.IsNullOrWhiteSpace(targetCuu) && mgr.Client != null)
                        {
                            string remoteHostPath = upRes.HostPath;
                            if (library3494 != null)
                                _actionFeedback = await library3494.MountCartridgeAsync(targetCuu, remoteHostPath);
                            else
                            {
                                var mRes = await mgr.TapeService.MountTapeAsync(mgr.Client, targetCuu, remoteHostPath);
                                _actionFeedback = mRes.Success
                                    ? $"Created, uploaded (encrypted) & loaded {fname} on {targetCuu}."
                                    : $"Uploaded {fname}, but load failed: {mRes.ErrorMessage}";
                                _ = SyncHerculesNowAsync();
                            }
                        }
                        else
                        {
                            _actionFeedback = $"Created & uploaded {fname} ({upRes.BytesTransferred:N0} bytes) to remote host via encrypted sidecar.";
                        }
                        return;
                    }

                    if (_tapeAutoMountAfterCreate && !string.IsNullOrWhiteSpace(targetCuu) && mgr.Client != null)
                    {
                        string loadPath = fullPath;
                        if (mgr.IsRemoteHerculesHost)
                        {
                            string mapped = RoomConfig.TranslateLocalToRemotePath(
                                mgr.Config?.TapeDirectory, mgr.Config?.RemoteTapePathPrefix, fullPath, mgr.IsHerculesHostUnix);
                            if (string.IsNullOrEmpty(mapped))
                            {
                                _actionFeedback = $"Created local tape {fname}. Since Hercules is remote, manually copy it to the host's tape directory (or use Remote Host 'sh hetinit' / Remote Tape Prefix).";
                                return;
                            }
                            loadPath = mapped;
                        }

                        if (library3494 != null)
                            _actionFeedback = await library3494.MountCartridgeAsync(targetCuu, loadPath);
                        else
                        {
                            var mRes = await mgr.TapeService.MountTapeAsync(mgr.Client, targetCuu, loadPath);
                            _actionFeedback = mRes.Success ? $"Created & loaded {fname} on {targetCuu}." : $"Created {fname}, but load failed: {mRes.ErrorMessage}";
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

        private readonly List<string> _printer3800Pdfs = new List<string>();
        private readonly List<SidecarFileEntry> _sidecar3800Pdfs = new List<SidecarFileEntry>();
        private bool _sidecar3800Loading;
        private bool _sidecar3800LoadedOnce;
        private string _sidecar3800Status = "";
        private string _printer3800LastTarget = "";
        private int _printer3800LastRev = -1;
        private string _printer3800SelectedPdf = "";
        private string _printer3800CmdOutput = "";

        private async System.Threading.Tasks.Task RefreshSidecar3800PdfsAsync()
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || !mgr.IsSidecarAvailable || _sidecar3800Loading) return;
            _sidecar3800Loading = true;
            _sidecar3800LoadedOnce = true;
            _sidecar3800Status = "Listing remote prt3800/ via encrypted sidecar...";
            try
            {
                var listing = await mgr.Sidecar.ListDirectoryAsync("prt3800", "");
                _sidecar3800Pdfs.Clear();
                if (listing != null && listing.Success && listing.Files != null)
                {
                    foreach (var f in listing.Files)
                    {
                        if (f != null && f.Name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                            _sidecar3800Pdfs.Add(f);
                    }
                    // prt<cuu>_YYYYMMDD_HHMMSS_nnnn.pdf sorts newest-first in reverse ordinal order
                    _sidecar3800Pdfs.Sort((a, b) => string.Compare(b.Name, a.Name, StringComparison.OrdinalIgnoreCase));
                    _sidecar3800Status = $"{_sidecar3800Pdfs.Count} remote hdt3800 PDFs";
                }
                else
                {
                    _sidecar3800Status = listing?.ErrorMessage ?? "Root 'prt3800' not configured in sidecar agent.config.json";
                }
            }
            catch (Exception ex)
            {
                _sidecar3800Status = $"Sidecar error: {ex.Message}";
            }
            finally
            {
                _sidecar3800Loading = false;
            }
        }

        private async System.Threading.Tasks.Task OpenSidecar3800PdfAsync(SidecarFileEntry entry)
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || !mgr.IsSidecarAvailable || entry == null) return;
            _sidecar3800Status = $"Downloading {entry.Name}...";
            try
            {
                string cacheDir = Path.Combine(Application.temporaryCachePath, "Sidecar3800");
                if (!Directory.Exists(cacheDir)) Directory.CreateDirectory(cacheDir);
                string localPath = Path.Combine(cacheDir, entry.Name);
                var res = await mgr.Sidecar.DownloadFileAsync("prt3800", entry.RelativePath, localPath, overwrite: true);
                if (res != null && res.Success && File.Exists(localPath))
                {
                    _printer3800SelectedPdf = localPath;
                    OpenPdfInBuiltInViewer(localPath);
                    _sidecar3800Status = $"Loaded {entry.Name} ({res.BytesTransferred:N0} bytes)";
                }
                else
                {
                    _sidecar3800Status = $"Download failed: {res?.ErrorMessage ?? "Unknown error"}";
                }
            }
            catch (Exception ex)
            {
                _sidecar3800Status = $"Download error: {ex.Message}";
            }
        }

        private void RefreshPrinter3800PdfList(Printer1403Unit printer)
        {
            _printer3800Pdfs.Clear();
            string target = printer.Resolve3800PdfOutputTarget(out bool isDir);
            _printer3800LastTarget = target ?? "";
            _printer3800LastRev = printer.PdfGenerationRevision;
            if (string.IsNullOrEmpty(target))
                return;

            try
            {
                if (isDir && Directory.Exists(target))
                {
                    var files = Directory.GetFiles(target, "*.pdf");
                    Array.Sort(files, (a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
                    _printer3800Pdfs.AddRange(files);
                }
                else if (!isDir && File.Exists(target))
                {
                    _printer3800Pdfs.Add(target);
                }
            }
            catch { }

            if (_printer3800Pdfs.Count > 0 && (string.IsNullOrEmpty(_printer3800SelectedPdf) || !File.Exists(_printer3800SelectedPdf)))
            {
                _printer3800SelectedPdf = _printer3800Pdfs[0];
                OpenPdfInBuiltInViewer(_printer3800SelectedPdf);
            }
        }

        private void DrawPrinter3800NativeBody(Printer1403Unit printer)
        {
            var mgr = RoomDeviceManager.Instance;
            bool useSidecar = mgr != null && mgr.IsRemoteHerculesHost && mgr.IsSidecarAvailable;
            if (useSidecar && !_sidecar3800LoadedOnce && !_sidecar3800Loading)
                _ = RefreshSidecar3800PdfsAsync();

            bool isDir = false;
            string target = useSidecar ? null : printer.Resolve3800PdfOutputTarget(out isDir);
            if (!useSidecar)
            {
                if (!string.Equals(target ?? "", _printer3800LastTarget, StringComparison.OrdinalIgnoreCase) ||
                    printer.PdfGenerationRevision != _printer3800LastRev)
                {
                    RefreshPrinter3800PdfList(printer);
                }
            }

            string cuu = string.IsNullOrWhiteSpace(printer.CuuAddress) ? "001E" : printer.CuuAddress;
            string rawLine = printer.BoundDeviceInfo?.RawLine ?? "";
            if (!string.IsNullOrWhiteSpace(rawLine))
            {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label($"Hercules hdt3800: {rawLine}");
                GUILayout.EndVertical();
            }

            GUILayout.BeginHorizontal();
            if (useSidecar)
            {
                GUI.enabled = !_sidecar3800Loading;
                if (GUILayout.Button("Refresh Sidecar PDFs", GUILayout.Width(145), GUILayout.Height(24)))
                    _ = RefreshSidecar3800PdfsAsync();
                GUI.enabled = true;
            }
            else
            {
                if (GUILayout.Button("Refresh PDFs", GUILayout.Width(105), GUILayout.Height(24)))
                    RefreshPrinter3800PdfList(printer);
                if (!string.IsNullOrEmpty(target) && GUILayout.Button("Open Folder", GUILayout.Width(100), GUILayout.Height(24)))
                {
                    string folder = isDir ? target : Path.GetDirectoryName(target);
                    if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
                        Application.OpenURL("file://" + folder.Replace("\\", "/"));
                }
            }
            if (GUILayout.Button($"FCB ({cuu})", GUILayout.Width(95), GUILayout.Height(24)))
                _ = RunPrinter3800QuickCommandAsync($"fcb {cuu}");
            if (GUILayout.Button($"devlist {cuu}", GUILayout.Width(105), GUILayout.Height(24)))
                _ = RunPrinter3800QuickCommandAsync($"devlist {cuu}");
            GUILayout.FlexibleSpace();
            if (useSidecar)
                GUILayout.Label($"Encrypted Sidecar (prt3800): {_sidecar3800Status}");
            else
                GUILayout.Label(string.IsNullOrEmpty(target)
                    ? "Output path not found locally (check hercules.cnf path)"
                    : $"hdt3800 PDFs ({_printer3800Pdfs.Count}): {target}");
            GUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(_printer3800CmdOutput))
            {
                GUILayout.BeginVertical(GUI.skin.box);
                GUILayout.Label(_printer3800CmdOutput);
                GUILayout.EndVertical();
            }

            GUILayout.Space(4);
            GUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
            _printerListScroll = GUILayout.BeginScrollView(_printerListScroll, GUILayout.Width(285));
            if (useSidecar)
            {
                if (_sidecar3800Loading)
                {
                    GUILayout.Label("Loading remote prt3800/ via sidecar...");
                }
                else if (_sidecar3800Pdfs.Count == 0)
                {
                    GUILayout.Label("(No remote hdt3800 PDFs found.\nEnsure \"prt3800\" is set in\nsidecar agent.config.json.)");
                }
                else
                {
                    for (int i = 0; i < _sidecar3800Pdfs.Count; i++)
                    {
                        var entry = _sidecar3800Pdfs[i];
                        bool sel = !string.IsNullOrEmpty(_printer3800SelectedPdf) &&
                                   string.Equals(Path.GetFileName(_printer3800SelectedPdf), entry.Name, StringComparison.OrdinalIgnoreCase);
                        string label = (sel ? "▶ " : "  ") + entry.Name;
                        if (GUILayout.Button(label, GUI.skin.label))
                            _ = OpenSidecar3800PdfAsync(entry);
                    }
                }
            }
            else if (_printer3800Pdfs.Count == 0)
            {
                GUILayout.Label("(No hdt3800 PDF jobs found yet.\nPrint to SYSOUT=E on PRINTER4\nto generate compressed 180x144 pel PDFs.)");
            }
            else
            {
                for (int i = 0; i < _printer3800Pdfs.Count; i++)
                {
                    string pdfPath = _printer3800Pdfs[i];
                    bool sel = string.Equals(pdfPath, _printer3800SelectedPdf, StringComparison.OrdinalIgnoreCase);
                    string name = Path.GetFileName(pdfPath);
                    string label = (sel ? "▶ " : "  ") + name;
                    if (GUILayout.Button(label, GUI.skin.label))
                    {
                        _printer3800SelectedPdf = pdfPath;
                        OpenPdfInBuiltInViewer(pdfPath);
                    }
                }
            }
            GUILayout.EndScrollView();

            if (!string.IsNullOrEmpty(_printer3800SelectedPdf) && File.Exists(_printer3800SelectedPdf))
            {
                DrawBuiltInPdfViewerPane(_printer3800SelectedPdf, "Select an IBM 3800 PDF job on the left.");
            }
            else
            {
                GUILayout.BeginVertical(GUI.skin.box, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                GUILayout.Label("IBM 3800 Model 1 — Native hdt3800 PDF Output", _subHeaderStyle);
                GUILayout.Space(6);
                GUILayout.Label("hdt3800 renders 180×144 pel laser pages directly to compressed PDF files (e.g. prt001e_YYYYMMDD_HHMMSS_0001.pdf). Select any job on the left to inspect it here.");
                GUILayout.EndVertical();
            }
            GUILayout.EndHorizontal();
        }

        private async System.Threading.Tasks.Task RunPrinter3800QuickCommandAsync(string cmd)
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || mgr.Client == null) return;
            try
            {
                var res = await mgr.Client.SendCommandAsync(cmd);
                _printer3800CmdOutput = res != null && !string.IsNullOrWhiteSpace(res.Output)
                    ? res.Output.Trim()
                    : (res?.ErrorMessage ?? "No output");
            }
            catch (Exception ex)
            {
                _printer3800CmdOutput = $"Error: {ex.Message}";
            }
        }

        private string _diskette3540PathInput = "diskettes/vol001.d3540";
        private string _diskette3540VolserInput = "VOL001";
        private bool _diskette3540ReadOnly;
        private bool _diskette3540HopperMode;
        private string _diskette3540Status = "";
        private bool _diskette3540Busy;
        private readonly List<string> _diskette3540Files = new List<string>();
        private readonly List<SidecarFileEntry> _sidecar3540Files = new List<SidecarFileEntry>();
        private bool _sidecar3540Loading;
        private Vector2 _diskette3540ListScroll;
        private bool _diskette3540Scanned;

        private async System.Threading.Tasks.Task RefreshSidecar3540FilesAsync()
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || !mgr.IsSidecarAvailable || _sidecar3540Loading) return;
            _sidecar3540Loading = true;
            _diskette3540Scanned = true;
            _diskette3540Status = "Listing remote diskettes/ via encrypted sidecar...";
            try
            {
                var listing = await mgr.Sidecar.ListDirectoryAsync("diskettes", "");
                _sidecar3540Files.Clear();
                if (listing != null && listing.Success && listing.Files != null)
                {
                    _sidecar3540Files.AddRange(listing.Files);
                    _diskette3540Status = $"Found {_sidecar3540Files.Count} remote 3540 files via encrypted sidecar.";
                }
                else
                {
                    _diskette3540Status = listing?.ErrorMessage ?? "Root 'diskettes' not configured in sidecar agent.config.json";
                }
            }
            catch (Exception ex)
            {
                _diskette3540Status = $"Sidecar error: {ex.Message}";
            }
            finally
            {
                _sidecar3540Loading = false;
            }
        }

        private void RefreshDiskette3540FileList(Diskette3540Unit disk)
        {
            _diskette3540Files.Clear();
            _diskette3540Scanned = true;
            string searchDir = null;
            var cfg = RoomDeviceManager.Instance?.Config;
            if (cfg != null && !string.IsNullOrWhiteSpace(cfg.BundledHerculesDirectory))
            {
                string cand = Path.Combine(cfg.BundledHerculesDirectory, "diskettes");
                if (Directory.Exists(cand)) searchDir = cand;
            }
            if (searchDir == null && disk?.BoundDeviceInfo != null && disk.BoundDeviceInfo.HasMediaMounted)
            {
                try
                {
                    string res = disk.BoundDeviceInfo.AttachedResource.Trim().Trim('"');
                    if (res.StartsWith("hopper=", StringComparison.OrdinalIgnoreCase))
                        res = res.Substring(7).Trim().Trim('"');
                    string d = Path.GetDirectoryName(res);
                    if (!string.IsNullOrEmpty(d) && Directory.Exists(d))
                        searchDir = d;
                }
                catch { }
            }
            if (string.IsNullOrEmpty(searchDir) || !Directory.Exists(searchDir))
                return;

            try
            {
                foreach (var pattern in new[] { "*.d3540", "*.img", "*.lst" })
                {
                    foreach (var f in Directory.GetFiles(searchDir, pattern))
                        _diskette3540Files.Add(f);
                }
                _diskette3540Files.Sort(StringComparer.OrdinalIgnoreCase);
            }
            catch { }
        }

        private void DrawDiskette3540Body(Diskette3540Unit disk)
        {
            var mgr = RoomDeviceManager.Instance;
            bool useSidecar = mgr != null && mgr.IsRemoteHerculesHost && mgr.IsSidecarAvailable;
            if (!_diskette3540Scanned)
            {
                if (useSidecar)
                    _ = RefreshSidecar3540FilesAsync();
                else
                    RefreshDiskette3540FileList(disk);
            }

            var info = disk.BoundDeviceInfo;
            string cuu = string.IsNullOrWhiteSpace(disk.CuuAddress) ? "001C" : disk.CuuAddress;
            string cuu3 = cuu.Length == 4 && cuu.StartsWith("0") ? cuu.Substring(1) : cuu;
            string media = (info != null && info.HasMediaMounted) ? info.AttachedResource : "(Empty — No Diskette Loaded)";

            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label($"IBM 3540 Diskette Input/Output Unit (hdt3540) — CUU {cuu}", _subHeaderStyle);
            GUILayout.Label($"Device Type: {(info != null ? info.DeviceType : "3540")}   |   Status: {(disk.IsActive ? "ACTIVE I/O" : (disk.HasDisketteMounted ? "READY" : "EMPTY"))}   |   I/O Count: {(info != null ? info.IoCount : 0)}");
            GUILayout.Label($"Loaded 8\" Media: {media}");
            if (!string.IsNullOrWhiteSpace(info?.RawLine))
                GUILayout.Label($"Hercules: {info.RawLine}");
            GUILayout.EndVertical();

            GUILayout.Space(4);

            GUILayout.BeginVertical(GUI.skin.box);
            GUILayout.Label("Mount / Initialize / Autoloader Hopper (Hercules devinit)", _subHeaderStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Path / Manifest:", GUILayout.Width(105));
            _diskette3540PathInput = GUILayout.TextField(_diskette3540PathInput ?? "");
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            _diskette3540ReadOnly = GUILayout.Toggle(_diskette3540ReadOnly, " Read-Only (ro)", GUILayout.Width(120));
            _diskette3540HopperMode = GUILayout.Toggle(_diskette3540HopperMode, " Hopper Manifest (hopper=)", GUILayout.Width(185));
            GUILayout.Label("init= VOLSER:", GUILayout.Width(85));
            _diskette3540VolserInput = GUILayout.TextField(_diskette3540VolserInput ?? "", 6, GUILayout.Width(72)).ToUpperInvariant();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUI.enabled = !_diskette3540Busy && !string.IsNullOrWhiteSpace(_diskette3540PathInput);
            if (GUILayout.Button(_diskette3540HopperMode ? "Load Hopper" : "Mount Diskette", GUILayout.Height(26), GUILayout.Width(125)))
            {
                string rawPath = _diskette3540PathInput.Trim().Trim('"');
                string quoted = rawPath.Contains(" ") ? $"\"{rawPath}\"" : rawPath;
                string cmd = _diskette3540HopperMode
                    ? $"devinit {cuu} hopper={quoted}"
                    : (_diskette3540ReadOnly ? $"devinit {cuu} {quoted} ro" : $"devinit {cuu} {quoted}");
                _ = RunDiskette3540CommandAsync(disk, cmd, $"Mounted {Path.GetFileName(rawPath)} on {cuu}");
            }
            if (!_diskette3540HopperMode && GUILayout.Button("Create & Mount (init=)", GUILayout.Height(26), GUILayout.Width(155)))
            {
                string rawPath = _diskette3540PathInput.Trim().Trim('"');
                string quoted = rawPath.Contains(" ") ? $"\"{rawPath}\"" : rawPath;
                string vol = string.IsNullOrWhiteSpace(_diskette3540VolserInput) ? "VOL001" : _diskette3540VolserInput.Trim().ToUpperInvariant();
                string cmd = $"devinit {cuu} {quoted} init={vol}";
                _ = RunDiskette3540CommandAsync(disk, cmd, $"Initialized & mounted {Path.GetFileName(rawPath)} (VOLSER={vol}) on {cuu}");
            }
            GUI.enabled = !_diskette3540Busy && disk.HasDisketteMounted;
            if (GUILayout.Button("Eject (*)", GUILayout.Height(26), GUILayout.Width(78)))
                _ = RunDiskette3540CommandAsync(disk, $"devinit {cuu} *", $"Ejected diskette from {cuu}");
            GUI.enabled = !_diskette3540Busy && !_sidecar3540Loading;
            if (GUILayout.Button(useSidecar ? "Scan Sidecar" : "Scan Folder", GUILayout.Height(26), GUILayout.Width(100)))
            {
                if (useSidecar) _ = RefreshSidecar3540FilesAsync();
                else RefreshDiskette3540FileList(disk);
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            GUI.enabled = !_diskette3540Busy;
            if (GUILayout.Button($"/V {cuu3},ONLINE", GUILayout.Height(24), GUILayout.Width(115)))
                _ = RunDiskette3540CommandAsync(disk, $"/V {cuu3},ONLINE", $"Sent /V {cuu3},ONLINE");
            if (GUILayout.Button($"/V {cuu3},OFFLINE", GUILayout.Height(24), GUILayout.Width(120)))
                _ = RunDiskette3540CommandAsync(disk, $"/V {cuu3},OFFLINE", $"Sent /V {cuu3},OFFLINE");
            if (GUILayout.Button("/S DSKWTR", GUILayout.Height(24), GUILayout.Width(95)))
                _ = RunDiskette3540CommandAsync(disk, "/S DSKWTR", "Started DSKWTR (3540 Diskette Writer STC)");
            if (GUILayout.Button("/P DSKWTR", GUILayout.Height(24), GUILayout.Width(95)))
                _ = RunDiskette3540CommandAsync(disk, "/P DSKWTR", "Stopped DSKWTR");
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(_diskette3540Status))
            {
                GUILayout.Space(4);
                GUILayout.Label(_diskette3540Status);
            }
            GUILayout.EndVertical();

            if (useSidecar && _sidecar3540Files.Count > 0)
            {
                GUILayout.Space(4);
                GUILayout.BeginVertical(GUI.skin.box, GUILayout.ExpandHeight(true));
                GUILayout.Label($"Remote Diskettes via Sidecar ({_sidecar3540Files.Count} files — click to populate host path):", _subHeaderStyle);
                _diskette3540ListScroll = GUILayout.BeginScrollView(_diskette3540ListScroll, GUILayout.ExpandHeight(true));
                foreach (var entry in _sidecar3540Files)
                {
                    bool isManifest = entry.Name.EndsWith(".lst", StringComparison.OrdinalIgnoreCase);
                    if (GUILayout.Button((isManifest ? "[HOPPER] " : "[8\" DSK] ") + entry.Name, GUI.skin.label))
                    {
                        _diskette3540PathInput = !string.IsNullOrWhiteSpace(entry.HostPath) ? entry.HostPath : ("diskettes/" + entry.RelativePath);
                        _diskette3540HopperMode = isManifest;
                    }
                }
                GUILayout.EndScrollView();
                GUILayout.EndVertical();
            }
            else if (!useSidecar && _diskette3540Files.Count > 0)
            {
                GUILayout.Space(4);
                GUILayout.BeginVertical(GUI.skin.box, GUILayout.ExpandHeight(true));
                GUILayout.Label($"Diskettes Folder ({_diskette3540Files.Count} images/manifests — click to populate path):", _subHeaderStyle);
                _diskette3540ListScroll = GUILayout.BeginScrollView(_diskette3540ListScroll, GUILayout.ExpandHeight(true));
                foreach (var f in _diskette3540Files)
                {
                    string fname = Path.GetFileName(f);
                    bool isManifest = fname.EndsWith(".lst", StringComparison.OrdinalIgnoreCase);
                    if (GUILayout.Button((isManifest ? "[HOPPER] " : "[8\" DSK] ") + fname, GUI.skin.label))
                    {
                        _diskette3540PathInput = "diskettes/" + fname;
                        _diskette3540HopperMode = isManifest;
                    }
                }
                GUILayout.EndScrollView();
                GUILayout.EndVertical();
            }
        }

        private async System.Threading.Tasks.Task RunDiskette3540CommandAsync(Diskette3540Unit disk, string cmd, string okMsg)
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || mgr.Client == null)
                return;
            _diskette3540Busy = true;
            _diskette3540Status = $"Sending: {cmd} ...";
            try
            {
                var res = await mgr.Client.SendCommandAsync(cmd);
                if (res != null && res.Success)
                {
                    disk?.TriggerDisketteActivity();
                    _diskette3540Status = okMsg;
                    await mgr.DiscoverAndSyncDevicesAsync();
                }
                else
                {
                    _diskette3540Status = $"Hercules error: {res?.ErrorMessage ?? res?.Output ?? "Command failed"}";
                }
            }
            catch (Exception ex)
            {
                _diskette3540Status = $"Error: {ex.Message}";
            }
            finally
            {
                _diskette3540Busy = false;
            }
        }

        private void DrawCardUnitBody(CardReaderPunchUnit card)
        {
            if (card.Role == CardUnitRole.Reader3505)
            {
                _cardTab = 0;
            }
            else if (card.Role == CardUnitRole.Punch3525)
            {
                _cardTab = 1;
            }
            else
            {
                _cardTab = GUILayout.Toolbar(_cardTab, new[] { "Card Reader (Submit Deck)", "Card Punch (Inspect Output)" });
                GUILayout.Space(6);
            }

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
                if (GUILayout.Button("Refresh Decks", GUILayout.Width(115)))
                    RefreshCardLists();
                _cardForceEbcdic = GUILayout.Toggle(_cardForceEbcdic, " EBCDIC CP037", GUILayout.Width(125));
                if (GUILayout.Button("Submit Selected Deck", GUILayout.Width(155)) && _selectedReaderIndex >= 0 && _selectedReaderIndex < _readerDecks.Count)
                {
                    var target = card.BoundReaders.Count > 0
                        ? card.BoundReaders[_selectedHerculesReaderIdx]
                        : new HerculesDeviceInfo { CuuAddress = card.ReaderCuu, DeviceType = "3505" };
                    TrySubmitCardDeckWithRemoteGuard(card, target, _readerDecks[_selectedReaderIndex]);
                }
                GUI.backgroundColor = _showCreateDeckPanel ? new Color(0.24f, 0.56f, 0.86f) : new Color(0.22f, 0.68f, 0.36f);
                if (GUILayout.Button(_showCreateDeckPanel ? "Hide Create Deck" : "+ Create New Deck...", GUILayout.Width(155)))
                    _showCreateDeckPanel = !_showCreateDeckPanel;
                GUI.backgroundColor = Color.white;
                GUILayout.EndHorizontal();

                if (_showCreateDeckPanel)
                {
                    GUILayout.Space(4);
                    GUILayout.BeginVertical(GUI.skin.box);
                    GUILayout.Label("Create New Card Deck in Current Folder (will not overwrite existing files)", _subHeaderStyle);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Filename:", GUILayout.Width(72));
                    _newDeckFileName = GUILayout.TextField(_newDeckFileName ?? "NEWJOB.jcl", GUILayout.Width(190));
                    _newDeckIncludeJclHeader = GUILayout.Toggle(_newDeckIncludeJclHeader, " Starter JCL Header", GUILayout.Width(145));
                    GUI.backgroundColor = new Color(0.22f, 0.70f, 0.36f);
                    if (GUILayout.Button("Create Deck", GUILayout.Width(110)))
                        CreateNewCardDeckInCurrentDir();
                    GUI.backgroundColor = Color.white;
                    GUILayout.EndHorizontal();
                    GUILayout.EndVertical();
                }

                if (_pendingRemoteDeck != null)
                {
                    GUILayout.Space(4);
                    GUILayout.BeginVertical(GUI.skin.box);
                    GUI.contentColor = new Color(1.0f, 0.84f, 0.38f);
                    if (_pendingRemoteSockDevFallback != null)
                    {
                        GUILayout.Label($"'{_pendingRemoteDeck.FileName}' is local to your machine, but Hercules is on a remote host (target {_pendingRemoteReader?.CuuAddress} is a host file reader).");
                        GUI.contentColor = Color.white;
                        GUILayout.Label($"Would you like to send it to {_pendingRemoteSockDevFallback.CuuAddress} (sockdev:{_pendingRemoteSockDevFallback.SockDevPort}) instead?");
                        GUILayout.BeginHorizontal();
                        GUI.backgroundColor = new Color(0.22f, 0.70f, 0.36f);
                        if (GUILayout.Button($"Send via {_pendingRemoteSockDevFallback.CuuAddress} (sockdev)", GUILayout.Width(215)))
                        {
                            var sockTarget = _pendingRemoteSockDevFallback;
                            var deckToSend = _pendingRemoteDeck;
                            _pendingRemoteDeck = null;
                            _pendingRemoteReader = null;
                            _pendingRemoteSockDevFallback = null;
                            _ = SubmitCardDeckAsync(sockTarget, deckToSend);
                        }
                        GUI.backgroundColor = Color.white;
                        if (GUILayout.Button("Cancel", GUILayout.Width(80)))
                        {
                            _pendingRemoteDeck = null;
                            _pendingRemoteReader = null;
                            _pendingRemoteSockDevFallback = null;
                        }
                        GUILayout.EndHorizontal();
                    }
                    else
                    {
                        GUILayout.Label($"'{_pendingRemoteDeck.FileName}' is local to your machine, and remote Hercules has no sockdev reader or Remote Reader Prefix mapped.");
                        GUI.contentColor = Color.white;
                        GUILayout.Label("Please manually copy this deck file to the Hercules host's JCL/card directory (or enable a sockdev reader such as 000C 3505 3505 sockdev).");
                        if (GUILayout.Button("Dismiss", GUILayout.Width(90)))
                        {
                            _pendingRemoteDeck = null;
                            _pendingRemoteReader = null;
                        }
                    }
                    GUILayout.EndVertical();
                }

                DrawCardSplitPane(
                    RoomDeviceManager.Instance?.Config?.CardReaderDirectory ?? "",
                    _readerSubdirs,
                    ref _readerCurrentSubdir,
                    _readerDecks,
                    ref _selectedReaderIndex);
            }
            else
            {
                var mgr = RoomDeviceManager.Instance;
                bool isRemote = mgr != null && mgr.IsRemoteHerculesHost;
                bool sidecarPunchReady = mgr != null && mgr.IsSidecarAvailable;
                bool hasPunchPrefix = mgr?.Config != null && !string.IsNullOrWhiteSpace(mgr.Config.RemoteCardPunchPathPrefix);
                string punchCuu = (card.BoundPunches != null && card.BoundPunches.Count > 0)
                    ? card.BoundPunches[0].CuuAddress
                    : card.PunchCuu;

                if (sidecarPunchReady)
                {
                    GUILayout.BeginHorizontal(GUI.skin.box);
                    GUI.contentColor = new Color(0.45f, 1.0f, 0.58f);
                    GUILayout.Label("Encrypted Sidecar Active (X25519 + AES-256)", GUILayout.Width(295));
                    GUI.contentColor = Color.white;
                    GUI.backgroundColor = _punchUseSidecarView ? new Color(0.24f, 0.56f, 0.86f) : Color.white;
                    if (GUILayout.Button("Remote Punch (Sidecar)", GUILayout.Width(165)))
                    {
                        _punchUseSidecarView = true;
                        _ = RefreshSidecarPunchListAsync();
                    }
                    GUI.backgroundColor = !_punchUseSidecarView ? new Color(0.24f, 0.56f, 0.86f) : Color.white;
                    if (GUILayout.Button("Local Punch", GUILayout.Width(105)))
                        _punchUseSidecarView = false;
                    GUI.backgroundColor = Color.white;
                    GUILayout.FlexibleSpace();
                    GUILayout.EndHorizontal();
                    GUILayout.Space(4);
                }
                else
                {
                    _punchUseSidecarView = false;
                }

                if (_punchUseSidecarView && sidecarPunchReady)
                {
                    GUI.enabled = !_sidecarBusy;
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Refresh Remote Punch", GUILayout.Width(155)))
                        _ = RefreshSidecarPunchListAsync();
                    if (GUILayout.Button("Download & Preview", GUILayout.Width(155)) &&
                        _selectedSidecarPunchIndex >= 0 && _selectedSidecarPunchIndex < _sidecarPunchFiles.Count)
                    {
                        _ = DownloadSidecarPunchFileAsync(_sidecarPunchFiles[_selectedSidecarPunchIndex]);
                    }
                    _cardForceEbcdic = GUILayout.Toggle(_cardForceEbcdic, " Decode as EBCDIC CP037", GUILayout.Width(185));
                    GUILayout.FlexibleSpace();
                    GUILayout.EndHorizontal();
                    GUI.enabled = true;

                    bool inPunchSub = !string.IsNullOrEmpty(_sidecarPunchSubdir);
                    if (inPunchSub)
                    {
                        GUILayout.BeginHorizontal();
                        if (GUILayout.Button("Root", GUILayout.Width(54))) { _sidecarPunchSubdir = ""; _ = RefreshSidecarPunchListAsync(); }
                        if (GUILayout.Button("Up", GUILayout.Width(44)))
                        {
                            int idx = _sidecarPunchSubdir.LastIndexOf('/');
                            _sidecarPunchSubdir = idx > 0 ? _sidecarPunchSubdir.Substring(0, idx) : "";
                            _ = RefreshSidecarPunchListAsync();
                        }
                        GUILayout.Label($"Remote Dir: punch/{_sidecarPunchSubdir}");
                        GUILayout.EndHorizontal();
                    }

                    GUILayout.Space(4);
                    GUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));
                    _cardListScroll = GUILayout.BeginScrollView(_cardListScroll, GUILayout.Width(250));
                    for (int d = 0; d < _sidecarPunchSubdirs.Count; d++)
                    {
                        string dn = _sidecarPunchSubdirs[d];
                        GUI.contentColor = new Color(0.95f, 0.84f, 0.45f);
                        if (GUILayout.Button($"  [DIR] {dn}/", GUI.skin.label))
                        {
                            _sidecarPunchSubdir = string.IsNullOrEmpty(_sidecarPunchSubdir) ? dn : $"{_sidecarPunchSubdir}/{dn}";
                            _ = RefreshSidecarPunchListAsync();
                            GUI.contentColor = Color.white;
                            break;
                        }
                        GUI.contentColor = Color.white;
                    }
                    if (_sidecarPunchFiles.Count == 0 && _sidecarPunchSubdirs.Count == 0)
                    {
                        GUILayout.Label("(no remote punch files)");
                    }
                    else
                    {
                        for (int i = 0; i < _sidecarPunchFiles.Count; i++)
                        {
                            var sf = _sidecarPunchFiles[i];
                            string label = $"{(i == _selectedSidecarPunchIndex ? "▶ " : "  ")}{sf.Name} ({sf.SizeBytes:N0} B)";
                            if (GUILayout.Button(label, GUI.skin.label))
                            {
                                _selectedSidecarPunchIndex = i;
                                _ = DownloadSidecarPunchFileAsync(sf);
                            }
                        }
                    }
                    GUILayout.EndScrollView();
                    _cardPreviewScroll = GUILayout.BeginScrollView(_cardPreviewScroll, GUILayout.ExpandWidth(true));
                    GUILayout.TextArea(_cardPreviewText, _monoStyle, GUILayout.ExpandHeight(true));
                    GUILayout.EndScrollView();
                    GUILayout.EndHorizontal();
                    return;
                }

                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Refresh Punched Decks", GUILayout.Width(160)))
                    RefreshCardLists();
                _cardForceEbcdic = GUILayout.Toggle(_cardForceEbcdic, " Decode as EBCDIC CP037", GUILayout.Width(185));
                GUI.backgroundColor = _showCreatePunchPanel ? new Color(0.24f, 0.56f, 0.86f) : new Color(0.22f, 0.68f, 0.36f);
                if (GUILayout.Button(_showCreatePunchPanel ? "Hide New Punch" : "+ Create New Punch...", GUILayout.Width(160)))
                    _showCreatePunchPanel = !_showCreatePunchPanel;
                GUI.backgroundColor = Color.white;
                GUILayout.EndHorizontal();

                if (isRemote && !hasPunchPrefix && !sidecarPunchReady)
                {
                    GUILayout.Space(4);
                    GUILayout.BeginVertical(GUI.skin.box);
                    GUI.contentColor = new Color(1.0f, 0.84f, 0.38f);
                    GUILayout.Label($"Remote Hercules Host ({mgr.HerculesHostOs}) — Local punch directory is not shared with the remote host.");
                    if (mgr.SidecarProbeCompleted && !mgr.IsSidecarAvailable && !string.IsNullOrEmpty(mgr.SidecarStatusMessage))
                        GUILayout.Label($"Warning: {mgr.SidecarStatusMessage}");
                    GUI.contentColor = Color.white;
                    GUILayout.Label("You can create/redirect a brand-new punch output file on the remote host via '+ Create New Punch...' (devinit), or map a Remote Punch Prefix in Settings to inspect existing remote punch files.");
                    GUILayout.EndVertical();
                }

                if (_showCreatePunchPanel)
                {
                    GUILayout.Space(4);
                    GUILayout.BeginVertical(GUI.skin.box);
                    GUILayout.Label(isRemote && !hasPunchPrefix
                        ? $"Create / Redirect New Remote Punch Output on {punchCuu} (via devinit)"
                        : $"Create New Punch File in Current Folder (will not overwrite existing files)", _subHeaderStyle);
                    GUILayout.BeginHorizontal();
                    GUILayout.Label(isRemote && !hasPunchPrefix ? "Remote Path:" : "Filename:", GUILayout.Width(86));
                    _newPunchFileName = GUILayout.TextField(_newPunchFileName ?? "PUNCH01.pch", GUILayout.Width(210));
                    if (!isRemote || hasPunchPrefix)
                        _newPunchDevinitAfterCreate = GUILayout.Toggle(_newPunchDevinitAfterCreate, $" Attach to {punchCuu}", GUILayout.Width(130));
                    GUI.backgroundColor = new Color(0.22f, 0.70f, 0.36f);
                    if (GUILayout.Button("Create Punch File", GUILayout.Width(135)))
                        _ = CreateNewPunchFileAsync(punchCuu);
                    GUI.backgroundColor = Color.white;
                    GUILayout.EndHorizontal();
                    GUILayout.EndVertical();
                }

                DrawCardSplitPane(
                    RoomDeviceManager.Instance?.Config?.CardPunchDirectory ?? "",
                    _punchSubdirs,
                    ref _punchCurrentSubdir,
                    _punchDecks,
                    ref _selectedPunchIndex);
            }
        }

        private void DrawCardSplitPane(
            string rootDir,
            List<string> subdirs,
            ref string currentSubdir,
            List<CardDeckFileInfo> decks,
            ref int selectedIdx)
        {
            bool inSubdir = !string.IsNullOrEmpty(currentSubdir);
            GUILayout.BeginHorizontal();
            GUI.enabled = inSubdir;
            if (GUILayout.Button("Root", GUILayout.Width(54)))
            {
                currentSubdir = "";
                selectedIdx = -1;
                _cardListScroll = Vector2.zero;
                RefreshCardLists();
            }
            if (GUILayout.Button("Up", GUILayout.Width(44)))
            {
                currentSubdir = Path.GetDirectoryName(currentSubdir) ?? "";
                selectedIdx = -1;
                _cardListScroll = Vector2.zero;
                RefreshCardLists();
            }
            GUI.enabled = true;
            string displayDir = inSubdir ? Path.Combine(rootDir ?? "", currentSubdir) : (rootDir ?? "");
            GUILayout.Label($"Dir: {displayDir}");
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            GUILayout.BeginHorizontal(GUILayout.ExpandHeight(true));

            _cardListScroll = GUILayout.BeginScrollView(_cardListScroll, GUILayout.Width(250));
            if (inSubdir)
            {
                GUI.contentColor = new Color(0.95f, 0.84f, 0.45f);
                if (GUILayout.Button("  [DIR] .. (Parent)", GUI.skin.label))
                {
                    currentSubdir = Path.GetDirectoryName(currentSubdir) ?? "";
                    selectedIdx = -1;
                    _cardListScroll = Vector2.zero;
                    RefreshCardLists();
                }
                GUI.contentColor = Color.white;
            }

            if (subdirs != null)
            {
                for (int s = 0; s < subdirs.Count; s++)
                {
                    string dirName = subdirs[s];
                    GUI.contentColor = new Color(0.95f, 0.84f, 0.45f);
                    if (GUILayout.Button($"  [DIR] {dirName}/", GUI.skin.label))
                    {
                        currentSubdir = string.IsNullOrEmpty(currentSubdir)
                            ? dirName
                            : Path.Combine(currentSubdir, dirName);
                        selectedIdx = -1;
                        _cardListScroll = Vector2.zero;
                        RefreshCardLists();
                        GUI.contentColor = Color.white;
                        break;
                    }
                    GUI.contentColor = Color.white;
                }
            }

            if ((subdirs == null || subdirs.Count == 0) && decks.Count == 0)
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
            var mgr = RoomDeviceManager.Instance;
            bool sidecarReady = mgr != null && mgr.IsSidecarAvailable;

            if (sidecarReady)
            {
                GUILayout.BeginHorizontal(GUI.skin.box);
                GUI.contentColor = new Color(0.45f, 1.0f, 0.58f);
                GUILayout.Label("Encrypted Sidecar Active (X25519 + AES-256)", GUILayout.Width(295));
                GUI.contentColor = Color.white;
                GUI.backgroundColor = _tapeUseSidecarView ? new Color(0.24f, 0.56f, 0.86f) : Color.white;
                if (GUILayout.Button("Remote Host (Sidecar)", GUILayout.Width(160)))
                {
                    _tapeUseSidecarView = true;
                    _ = RefreshSidecarTapeListAsync();
                }
                GUI.backgroundColor = !_tapeUseSidecarView ? new Color(0.24f, 0.56f, 0.86f) : Color.white;
                if (GUILayout.Button("Local Machine", GUILayout.Width(115)))
                    _tapeUseSidecarView = false;
                GUI.backgroundColor = Color.white;
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                GUILayout.Space(4);
            }
            else
            {
                _tapeUseSidecarView = false;
            }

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
                    _tapeUseRemoteHetinit = (mgr != null && mgr.IsRemoteHerculesHost && !sidecarReady && string.IsNullOrWhiteSpace(mgr.Config?.RemoteTapePathPrefix));
            }
            GUI.backgroundColor = Color.white;
            if (GUILayout.Button("Refresh Vault", GUILayout.Width(115)))
            {
                if (_tapeUseSidecarView && sidecarReady)
                    _ = RefreshSidecarTapeListAsync();
                else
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
                    GUILayout.Label(d.HasMediaMounted ? $"Loaded: {System.IO.Path.GetFileName(d.AttachedResource)} (IO {d.IoCount:N0})" : "Empty / Ready");
                    GUILayout.FlexibleSpace();
                    if (d.HasMediaMounted && GUILayout.Button("Unload", GUILayout.Width(90)))
                        _ = MountOrDismount3494Async(lib, d.CuuAddress, null);
                    GUILayout.EndHorizontal();
                }
            }

            GUILayout.Space(8);
            string targetCuu = lib.InternalDrives.Count > 0 ? lib.InternalDrives[Mathf.Clamp(_selected3494DriveIdx, 0, lib.InternalDrives.Count - 1)].CuuAddress : "0580";

            if (_tapeUseSidecarView && sidecarReady)
            {
                GUILayout.Label($"Remote Host Cartridge Vault (Sidecar: tapes/{_sidecarTapeSubdir}) — Drive {targetCuu}", _subHeaderStyle);
                bool inSub = !string.IsNullOrEmpty(_sidecarTapeSubdir);
                if (inSub)
                {
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Root", GUILayout.Width(54))) { _sidecarTapeSubdir = ""; _ = RefreshSidecarTapeListAsync(); }
                    if (GUILayout.Button("Up", GUILayout.Width(44)))
                    {
                        int idx = _sidecarTapeSubdir.LastIndexOf('/');
                        _sidecarTapeSubdir = idx > 0 ? _sidecarTapeSubdir.Substring(0, idx) : "";
                        _ = RefreshSidecarTapeListAsync();
                    }
                    GUILayout.EndHorizontal();
                }
                for (int d = 0; d < _sidecarTapeSubdirs.Count; d++)
                {
                    string dn = _sidecarTapeSubdirs[d];
                    GUI.contentColor = new Color(0.95f, 0.84f, 0.45f);
                    if (GUILayout.Button($"  [DIR] {dn}/", GUI.skin.label))
                    {
                        _sidecarTapeSubdir = string.IsNullOrEmpty(_sidecarTapeSubdir) ? dn : $"{_sidecarTapeSubdir}/{dn}";
                        _ = RefreshSidecarTapeListAsync();
                        GUI.contentColor = Color.white;
                        break;
                    }
                    GUI.contentColor = Color.white;
                }
                if (_sidecarTapeFiles.Count == 0)
                {
                    GUILayout.Label("No .aws/.het cartridges in this remote directory (click Refresh Vault or upload from Local Machine).");
                }
                else
                {
                    GUI.enabled = !_sidecarBusy;
                    foreach (var sf in _sidecarTapeFiles)
                    {
                        GUILayout.BeginHorizontal(GUI.skin.box);
                        GUILayout.Label($"{sf.Name}   ({sf.SizeBytes / 1024.0:F0} KB)");
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button("Backup", GUILayout.Width(76)))
                            _ = DownloadSidecarTapeBackupAsync(sf);
                        if (lib.InternalDrives.Count > 0 && GUILayout.Button($"Load -> {targetCuu}", GUILayout.Width(115)))
                            _ = MountOrDismount3494Async(lib, targetCuu, sf.HostPath);
                        GUILayout.EndHorizontal();
                    }
                    GUI.enabled = true;
                }
            }
            else
            {
                GUILayout.Label($"Cartridge Vault (.aws / .het) — Click Load to attach to drive {targetCuu}", _subHeaderStyle);
                if (_tapeFiles == null || _tapeFiles.Count == 0)
                    _tapeFiles = RoomDeviceManager.Instance?.TapeService?.ListTapes() ?? new List<TapeFileInfo>();

                if (_tapeFiles.Count == 0)
                {
                    GUILayout.Label($"No .aws/.het cartridges found in {RoomDeviceManager.Instance?.Config?.TapeDirectory}");
                }
                else
                {
                    GUI.enabled = !_sidecarBusy;
                    foreach (var tf in _tapeFiles)
                    {
                        GUILayout.BeginHorizontal(GUI.skin.box);
                        string volTag = string.IsNullOrEmpty(tf.VolumeLabel) ? "(unlabeled)" : $"VOL1={tf.VolumeLabel}";
                        GUILayout.Label($"{tf.FileName}   [{volTag}]   ({tf.SizeBytes / 1024.0:F0} KB)");
                        GUILayout.FlexibleSpace();
                        if (sidecarReady && GUILayout.Button("Upload", GUILayout.Width(76)))
                            _ = UploadLocalTapeToSidecarAsync(tf);
                        if (lib.InternalDrives.Count > 0 && GUILayout.Button($"Load -> {targetCuu}", GUILayout.Width(115)))
                            _ = LoadLocalCartridgeTo3494Async(lib, targetCuu, tf);
                        GUILayout.EndHorizontal();
                    }
                    GUI.enabled = true;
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

        private async System.Threading.Tasks.Task LoadLocalCartridgeTo3494Async(TapeLibrary3494Unit lib, string cuu, TapeFileInfo tf)
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr != null && mgr.IsRemoteHerculesHost)
            {
                if (mgr.IsSidecarAvailable)
                {
                    _sidecarBusy = true;
                    try
                    {
                        string remoteRel = string.IsNullOrEmpty(_sidecarTapeSubdir) ? tf.FileName : $"{_sidecarTapeSubdir}/{tf.FileName}";
                        _actionFeedback = $"Transferring {tf.FileName} to remote host via encrypted sidecar...";
                        var upRes = await mgr.Sidecar.UploadFileAsync("tapes", remoteRel, tf.FullPath, overwrite: false);
                        if (upRes.Success)
                        {
                            ShowHudTransferToast($"Sidecar upload complete: {tf.FileName} ({upRes.BytesTransferred:N0} B) — mounting on {cuu}");
                            await RefreshSidecarTapeListAsync();
                            _actionFeedback = await lib.MountCartridgeAsync(cuu, upRes.HostPath);
                            return;
                        }
                        // If file already exists on remote host (409), locate its HostPath from remote listing instead of overwriting
                        if (upRes.ErrorMessage != null && upRes.ErrorMessage.IndexOf("409", StringComparison.Ordinal) >= 0)
                        {
                            var listing = await mgr.Sidecar.ListDirectoryAsync("tapes", _sidecarTapeSubdir);
                            if (listing.Success)
                            {
                                foreach (var f in listing.Files)
                                {
                                    if (string.Equals(f.Name, tf.FileName, StringComparison.OrdinalIgnoreCase))
                                    {
                                        _actionFeedback = await lib.MountCartridgeAsync(cuu, f.HostPath);
                                        return;
                                    }
                                }
                            }
                        }
                        _actionFeedback = $"Sidecar transfer failed: {upRes.ErrorMessage}";
                        return;
                    }
                    finally { _sidecarBusy = false; }
                }

                string mapped = RoomConfig.TranslateLocalToRemotePath(
                    mgr.Config?.TapeDirectory, mgr.Config?.RemoteTapePathPrefix, tf.FullPath, mgr.IsHerculesHostUnix);
                if (string.IsNullOrEmpty(mapped))
                {
                    _actionFeedback = $"'{tf.FileName}' is local to your machine. Copy it to the remote host's tape directory (or connect the sidecar agent / configure Remote Tape Prefix).";
                    return;
                }
                _actionFeedback = await lib.MountCartridgeAsync(cuu, mapped);
                return;
            }

            _actionFeedback = await lib.MountCartridgeAsync(cuu, tf.FullPath);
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

    }
}
