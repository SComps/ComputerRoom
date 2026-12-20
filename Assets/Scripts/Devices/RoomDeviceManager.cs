using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ComputerRoom.Core;
using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Coordinates live Hercules HTTP discovery, offline fallback, Tape/Card directory services,
    /// and binds discovered Hercules devices onto the physical 3D units in the computer room.
    /// </summary>
    public partial class RoomDeviceManager : MonoBehaviour
    {
        public static RoomDeviceManager Instance { get; private set; }

        [Header("Scene Device References")]
        public RoomArchitectureScaler RoomScaler;
        public MainframeUnit Mainframe;
        public OperatorConsoleUnit OperatorConsole;
        public Terminal3279Unit MvsConsoleTerminal;
        public GameObject MvsConsoleFallbackDesk;
        public CardReaderPunchUnit CardUnit;
        public CardReaderPunchUnit CardPunchUnit;
        public Printer1403Unit Printer1403;
        public Printer1403Unit Printer3287;
        public List<Printer1403Unit> Printers = new List<Printer1403Unit>();
        public List<Printer1403Unit> ClusterPrinters = new List<Printer1403Unit>();
        public List<Diskette3540Unit> DisketteDrives = new List<Diskette3540Unit>();
        public List<TapeDriveUnit> TapeDrives = new List<TapeDriveUnit>();
        public List<Terminal3279Unit> Terminals = new List<Terminal3279Unit>();
        public List<DasdUnit> DasdUnits = new List<DasdUnit>();
        public TapeLibrary3494Unit TapeLibrary3494;
        public ModernNetworkRackUnit FiconDirectorRack;
        public ModernNetworkRackUnit EthernetSwitchRack;
        public IplUptimeSign UptimeSign;
        public OperatorAlertSystem AlertSystem;
        public bool IsModernZMode { get; private set; }
        public bool HasLiveRates { get; private set; }
        public float LatestMipsRate { get; private set; }
        public int LatestSiosRate { get; private set; }
        public int LatestCpuPercent { get; private set; }
        private readonly Dictionary<string, int> _lastSilentIoByCuu = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private string _uptimeSyncedUrl = "";
        private string _shCmdOptCheckedUrl = "";

        [Header("Dynamic Expansion Prefabs")]
        public GameObject DasdCabinetPrefab;
        public Transform DasdBankParent;

        public RoomConfig Config { get; private set; }
        public IHerculesClient Client { get; private set; }
        public TapeLibraryService TapeService { get; private set; }
        public CardDeckService CardService { get; private set; }
        public PrinterOutputService PrinterService { get; private set; }
        public HerculesSystemSnapshot LatestSnapshot { get; private set; }

        public event Action<HerculesSystemSnapshot> SnapshotUpdated;
        public event Action<string> StatusMessageChanged;

        public bool IsStartingUp { get; private set; }
        public string StartupStatusMessage { get; private set; } = "";
        public bool StartupFailed { get; private set; }
        public bool StartupConflictDetected { get; private set; }
        public string StartupFailureMessage { get; private set; } = "";

        private System.Threading.CancellationTokenSource _startupCts;

        public void ClearStartupFailure()
        {
            StartupFailed = false;
            StartupConflictDetected = false;
            StartupFailureMessage = "";
        }

        public void CancelStartup()
        {
            try { _startupCts?.Cancel(); } catch { }
            IsStartingUp = false;
            StartupFailed = false;
            StartupConflictDetected = false;
            StartupFailureMessage = "";
        }

        private float _telemetryTimer;
        private bool _isPollingTelemetry;
        private string _lastSyslogTail = "";

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Application.runInBackground = true;

            Debug.Log(
                $"[ComputerRoom] Startup v{Application.version} | OS={SystemInfo.operatingSystem} | GPU={SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType}) | " +
                $"DataPath={Application.dataPath} | CWD={Environment.CurrentDirectory} | Config={RoomConfigService.ConfigFilePath}");
            EnsureMainWindowVisible();

            UpgradeLegacySceneVisualsIfNeeded();
            ApplySpaciousCoreLayout();

            if (RoomLightingController.Instance == null)
            {
                float w = RoomScaler != null ? RoomScaler.CurrentWidth : 22f;
                float d = RoomScaler != null ? RoomScaler.CurrentDepth : 19f;
                RoomLightingController.CreateBesideExitDoor(RoomScaler != null ? RoomScaler.transform : null, d, w);
            }

            if (Printer1403 != null && !Printers.Contains(Printer1403))
                Printers.Insert(0, Printer1403);
            if (Printer3287 != null && !ClusterPrinters.Contains(Printer3287))
                ClusterPrinters.Insert(0, Printer3287);

            Config = RoomConfigService.Load();
            RebuildServices();
        }

        /// <summary>
        /// Opens up generous walkways around the Mainframe (S/370 or zEnterprise) and the two front operator consoles
        /// so the player can walk comfortably between and behind them without feeling cramped.
        /// </summary>
        private void ApplySpaciousCoreLayout()
        {
            if (Mainframe != null)
                Mainframe.transform.position = new Vector3(0f, 0f, 4.25f);

            bool useModernZ = IsModernZMode || string.Equals(Config?.HardwareEra, "zEnterprise", StringComparison.OrdinalIgnoreCase);
            ApplyOperatorConsolePlacement(useModernZ);

            if (MvsConsoleFallbackDesk != null)
            {
                MvsConsoleFallbackDesk.transform.position = new Vector3(2.05f, 0f, 1.05f);
                MvsConsoleFallbackDesk.transform.rotation = Quaternion.Euler(0f, 195f, 0f);
            }
        }

        private void ApplyOperatorConsolePlacement(bool useModernZ)
        {
            if (OperatorConsole != null)
            {
                if (useModernZ)
                {
                    // Standalone modern 3472 operator desk in IBM Z mode
                    OperatorConsole.transform.position = new Vector3(-2.05f, 0f, 1.05f);
                    OperatorConsole.transform.rotation = Quaternion.Euler(0f, 165f, 0f);
                }
                else
                {
                    // Docked onto the left S/370 Formica peninsula (chair in L-corner facing West at 0009 CRT)
                    OperatorConsole.transform.position = new Vector3(-1.48f, 0f, 2.45f);
                    OperatorConsole.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                }
            }

            if (MvsConsoleTerminal != null)
            {
                if (useModernZ)
                {
                    MvsConsoleTerminal.DockedOnS370Counter = false;
                    MvsConsoleTerminal.transform.position = new Vector3(2.05f, 0f, 1.05f);
                    MvsConsoleTerminal.transform.rotation = Quaternion.Euler(0f, 195f, 0f);
                }
                else
                {
                    // Docked onto the right S/370 Formica peninsula; rotY=270 puts the chair on the West side
                    // inside the operator bay so the operator sits looking East directly toward the 3420 Tape Drives!
                    MvsConsoleTerminal.DockedOnS370Counter = true;
                    MvsConsoleTerminal.transform.position = new Vector3(1.48f, 0f, 2.45f);
                    MvsConsoleTerminal.transform.rotation = Quaternion.Euler(0f, 270f, 0f);
                }
                MvsConsoleTerminal.ApplyVisualStyle(MvsConsoleTerminal.VisualStyle);
            }
        }

        /// <summary>
        /// Automatically upgrades any pre-existing scene objects (if Play is pressed before running
        /// Tools -> Computer Room -> Rebuild All Prefabs & Scene) to the sculpted 1403, 3505, 3525,
        /// 3278/3279, and 3287 3D models.
        /// </summary>

        private static void EnsureKeypunch029Interactive(GameObject go029 = null)
        {
            if (go029 == null)
                go029 = GameObject.Find("IBM_029_Keypunch_Prop");
            if (go029 == null)
                return;

            var col = go029.GetComponent<BoxCollider>();
            if (col == null)
            {
                col = go029.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 0.56f, 0f);
                col.size = new Vector3(1.30f, 1.12f, 0.86f);
            }
            var kp = go029.GetComponent<Keypunch029Unit>();
            if (kp == null)
                kp = go029.AddComponent<Keypunch029Unit>();
            kp.Bind3DVisualParts();
        }

        private void UpgradeLegacySceneVisualsIfNeeded()
        {
            EnsureKeypunch029Interactive();
            if (RoomScaler != null)
                RoomScaler.EnsureMinimumSize(22f, 19f);

            var existingEaselCheck = GameObject.Find("BlinkenlichtenEasel");
            bool needsEaselUpgrade = existingEaselCheck == null || existingEaselCheck.transform.Find("PoleSign_v2") == null;
            bool needs3287Upgrade = Printer3287 == null || Printer3287.VisualRoot == null || Printer3287.VisualRoot.Find("IBM3287_Authentic_v3") == null;
            bool needs1403Upgrade = Printer1403 != null && Printer1403.VisualStyle == "1403" &&
                                    (Printer1403.VisualRoot == null || Printer1403.VisualRoot.Find("IBM1403_ModelN1_v2") == null);

            bool isModernZPref = IsModernZMode || string.Equals(Config?.HardwareEra, "zEnterprise", StringComparison.OrdinalIgnoreCase);
            bool needsS370CounterUpgrade = Mainframe != null && Mainframe.VisualRoot != null &&
                                           !isModernZPref &&
                                           Mainframe.VisualRoot.Find("S370_FormicaCounter_v4") == null;
            bool needsConsole0009Upgrade = OperatorConsole != null && OperatorConsole.VisualRoot != null &&
                                           !isModernZPref &&
                                           OperatorConsole.VisualRoot.Find("Console0009_3279_S370Counter_v3") == null;

            var existing029Check = GameObject.Find("IBM_029_Keypunch_Prop");
            bool needs029Upgrade = existing029Check == null || existing029Check.transform.Find("IBM029_BullpenSculpt_v2") == null;

            bool needsUpgrade =
                (Mainframe != null && !DeviceModelBuilder.IsAlreadySculpted(Mainframe.VisualRoot)) ||
                needsS370CounterUpgrade ||
                needsConsole0009Upgrade ||
                needs1403Upgrade ||
                (CardUnit != null && !DeviceModelBuilder.IsAlreadySculpted(CardUnit.VisualRoot)) ||
                CardPunchUnit == null ||
                needs3287Upgrade ||
                needsEaselUpgrade ||
                GameObject.Find("GreenbarPinupPoster") == null ||
                needs029Upgrade ||
                GameObject.Find(RoomPropsBuilder.PropsRootName) == null ||
                (MvsConsoleTerminal != null && !DeviceModelBuilder.IsAlreadySculpted(MvsConsoleTerminal.VisualRoot));

            if (!needsUpgrade && Terminals != null)
            {
                foreach (var t in Terminals)
                {
                    if (t != null && !DeviceModelBuilder.IsAlreadySculpted(t.VisualRoot))
                    {
                        needsUpgrade = true;
                        break;
                    }
                }
            }

            if (!needsUpgrade)
                return;

            Material existingScreen = null;
            Material existingKbd = null;
            Material existingDesk = null;

            Terminal3279Unit sampleTerm = MvsConsoleTerminal != null
                ? MvsConsoleTerminal
                : (Terminals != null && Terminals.Count > 0 ? Terminals[0] : null);
            if (sampleTerm != null && sampleTerm.VisualRoot != null)
            {
                var scr = sampleTerm.VisualRoot.Find("CrtScreen");
                if (scr != null) existingScreen = scr.GetComponent<Renderer>()?.sharedMaterial;
                var kbd = sampleTerm.VisualRoot.Find("Keyboard3270_Detailed/KbdKeycapDeck");
                if (kbd != null) existingKbd = kbd.GetComponent<Renderer>()?.sharedMaterial;
                var dsk = sampleTerm.VisualRoot.Find("DeskTop");
                if (dsk != null) existingDesk = dsk.GetComponent<Renderer>()?.sharedMaterial;
            }

            var palette = DeviceMaterialPalette.CreateRuntimeFallback(existingScreen, existingKbd, existingDesk);

            if (Mainframe != null && Mainframe.VisualRoot != null && (!DeviceModelBuilder.IsAlreadySculpted(Mainframe.VisualRoot) || needsS370CounterUpgrade))
            {
                DeviceModelBuilder.PopulateS370MainframeVisuals(Mainframe, Mainframe.VisualRoot, palette);
                Mainframe.RefreshDymoLabel();
            }

            if (OperatorConsole != null && OperatorConsole.VisualRoot != null && (!DeviceModelBuilder.IsAlreadySculpted(OperatorConsole.VisualRoot) || needsConsole0009Upgrade))
            {
                DeviceModelBuilder.PopulateOperatorConsoleVisuals(OperatorConsole, OperatorConsole.VisualRoot, palette, isModernZPref);
                ApplyOperatorConsolePlacement(isModernZPref);
                OperatorConsole.RebindVisualReferences();
                OperatorConsole.RefreshDymoLabel();
            }

            if (needs1403Upgrade && Printer1403 != null && Printer1403.VisualRoot != null)
            {
                Printer1403.IsClusterPrinter3287 = false;
                DeviceModelBuilder.Populate1403PrinterVisuals(Printer1403, Printer1403.VisualRoot, palette);
                Printer1403.RebindVisualReferences();
                Printer1403.RefreshDymoLabel();
            }

            if (CardUnit != null && CardUnit.VisualRoot != null && !DeviceModelBuilder.IsAlreadySculpted(CardUnit.VisualRoot))
            {
                CardUnit.gameObject.name = "IBM_3505_CardReader";
                CardUnit.UnitId = "CARD-3505-000C";
                CardUnit.UnitDisplayName = "IBM 3505 Card Reader";
                CardUnit.Role = CardUnitRole.Reader3505;
                CardUnit.transform.position = new Vector3(1.22f, 0f, -1.6f);
                CardUnit.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                DeviceModelBuilder.Populate3505ReaderVisuals(CardUnit, CardUnit.VisualRoot, palette);
                CardUnit.RefreshDymoLabel();
            }

            if (CardPunchUnit == null)
            {
                var punchGo = new GameObject("IBM_3525_CardPunch");
                if (CardUnit != null && CardUnit.transform.parent != null)
                    punchGo.transform.SetParent(CardUnit.transform.parent, false);
                punchGo.transform.position = new Vector3(2.58f, 0f, -1.6f);
                punchGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                punchGo.AddComponent<BoxCollider>();

                var punchUnit = punchGo.AddComponent<CardReaderPunchUnit>();
                punchUnit.UnitId = "CARD-3525-000D";
                punchUnit.UnitDisplayName = "IBM 3525 Card Punch";
                punchUnit.Role = CardUnitRole.Punch3525;
                punchUnit.ReaderCuu = "000C";
                punchUnit.PunchCuu = "000D";

                var vis = new GameObject("VisualRoot").transform;
                vis.SetParent(punchGo.transform, false);
                punchUnit.VisualRoot = vis;
                DeviceModelBuilder.Populate3525PunchVisuals(punchUnit, vis, palette);
                punchUnit.RefreshDymoLabel();
                CardPunchUnit = punchUnit;
            }

            if (Printer3287 == null)
            {
                var p3287Go = new GameObject("IBM_3287_Printer_00C7");
                if (Terminals != null && Terminals.Count > 0 && Terminals[0] != null && Terminals[0].transform.parent != null)
                    p3287Go.transform.SetParent(Terminals[0].transform.parent, false);
                p3287Go.transform.position = new Vector3(-5.2f, 0f, -3.65f);
                p3287Go.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                p3287Go.AddComponent<BoxCollider>();

                var p3287Unit = p3287Go.AddComponent<Printer1403Unit>();
                p3287Unit.IsClusterPrinter3287 = true;
                p3287Unit.UnitId = "PRINTER-00C7";
                p3287Unit.UnitDisplayName = "IBM 3287 Cluster Printer";
                p3287Unit.CuuAddress = "00C7";
                p3287Unit.DeviceModel = "3287";

                var vis = new GameObject("VisualRoot").transform;
                vis.SetParent(p3287Go.transform, false);
                p3287Unit.VisualRoot = vis;
                DeviceModelBuilder.Populate3287PrinterVisuals(p3287Unit, vis, palette);
                p3287Unit.RebindVisualReferences();
                p3287Unit.RefreshDymoLabel();
                Printer3287 = p3287Unit;
            }
            else if (needs3287Upgrade && Printer3287.VisualRoot != null)
            {
                DeviceModelBuilder.Populate3287PrinterVisuals(Printer3287, Printer3287.VisualRoot, palette);
                Printer3287.RebindVisualReferences();
                Printer3287.RefreshDymoLabel();
            }

            if (MvsConsoleTerminal != null && MvsConsoleTerminal.VisualRoot != null && !DeviceModelBuilder.IsAlreadySculpted(MvsConsoleTerminal.VisualRoot))
            {
                DeviceModelBuilder.Populate3278TerminalVisuals(MvsConsoleTerminal, MvsConsoleTerminal.VisualRoot, palette);
                MvsConsoleTerminal.RebindVisualReferences();
                MvsConsoleTerminal.RefreshDymoLabel();
            }

            if (Terminals != null)
            {
                foreach (var t in Terminals)
                {
                    if (t != null && t.VisualRoot != null && !DeviceModelBuilder.IsAlreadySculpted(t.VisualRoot))
                    {
                        DeviceModelBuilder.Populate3278TerminalVisuals(t, t.VisualRoot, palette);
                        t.RebindVisualReferences();
                        t.RefreshDymoLabel();
                    }
                }
            }

            var oldEasel = GameObject.Find("BlinkenlichtenEasel");
            Vector3 easelPos = new Vector3(2.35f, 0f, -6.45f);
            Quaternion easelRot = Quaternion.Euler(0f, 210f, 0f);
            if (oldEasel == null || oldEasel.transform.Find("PoleSign_v2") == null)
            {
                if (oldEasel != null)
                {
                    oldEasel.SetActive(false);
                    Destroy(oldEasel);
                }
                DeviceModelBuilder.BuildBlinkenlichtenEasel(
                    RoomScaler != null ? RoomScaler.transform : null,
                    easelPos,
                    210f,
                    palette);
            }
            else
            {
                oldEasel.transform.position = easelPos;
                oldEasel.transform.rotation = easelRot;
            }

            float curW = RoomScaler != null ? RoomScaler.CurrentWidth : 22f;
            float curD = RoomScaler != null ? RoomScaler.CurrentDepth : 19f;

            var existingPoster = GameObject.Find("GreenbarPinupPoster");
            if (existingPoster == null)
            {
                DeviceModelBuilder.BuildGreenbarPinupPoster(
                    RoomScaler != null ? RoomScaler.transform : null,
                    new Vector3(-curW * 0.5f + 0.015f, 1.72f, 1.15f),
                    90f,
                    palette);
            }
            else
            {
                existingPoster.transform.position = new Vector3(-curW * 0.5f + 0.015f, 1.72f, 1.15f);
            }

            var existing029 = GameObject.Find("IBM_029_Keypunch_Prop");
            if (existing029 != null && existing029.transform.Find("IBM029_BullpenSculpt_v2") == null)
            {
                Vector3 prevPos = existing029.transform.position;
                float prevYaw = existing029.transform.eulerAngles.y;
                Destroy(existing029);
                existing029 = DeviceModelBuilder.BuildIbm029KeypunchProp(
                    RoomScaler != null ? RoomScaler.transform : null,
                    prevPos,
                    prevYaw,
                    palette);
            }
            else if (existing029 == null)
            {
                existing029 = DeviceModelBuilder.BuildIbm029KeypunchProp(
                    RoomScaler != null ? RoomScaler.transform : null,
                    new Vector3(2.65f, 0f, -curD * 0.5f + 0.95f),
                    0f,
                    palette);
            }
            else
            {
                existing029.transform.position = new Vector3(2.65f, 0f, -curD * 0.5f + 0.95f);
            }
            EnsureKeypunch029Interactive(existing029);

            // Reposition CRAC & Tape Rack cleanly against the enlarged East wall and add CRAC chilled-air hum
            var cracGo = GameObject.Find("CRAC_AirConditioner");
            if (cracGo != null)
            {
                cracGo.transform.position = new Vector3(curW * 0.5f - 1.6f, 0f, 6.2f);
                if (cracGo.GetComponent<AudioSource>() == null)
                {
                    var cracAudio = MainframeAudioSynth.CreateSpatialLoop(cracGo, MainframeAudioSynth.CracBlower, 0.10f, 14f);
                    cracAudio.volume = 0.08f * RoomAudioMix.AmbientFansVolume;
                    cracAudio.Play();
                    RoomAudioMix.MixChanged += () =>
                    {
                        if (cracAudio != null)
                            cracAudio.volume = 0.08f * RoomAudioMix.AmbientFansVolume;
                    };
                }
            }
            RoomAudioMix.ApplyFromConfig(Config);
            RoomGraphicsSettings.ApplyFromConfig(Config);
            var rackGo = GameObject.Find("MagneticTapeStorageRack");
            if (rackGo != null)
                rackGo.transform.position = new Vector3(curW * 0.5f - 1.1f, 0f, -5.6f);

            // Build all 1970s working computer-room props (live wall clock, Halon, No Smoking, schedule board,
            // temp/humidity recorder, tile puller, binder rack, printout cart & cartons, tape truck, tab file cabinet,
            // under-floor cable glimpse, and interactive 0009 Green Card runbook + logbook + coffee mug)
            RoomPropsBuilder.BuildAllWorkingRoomProps(
                RoomScaler != null ? RoomScaler.transform : null,
                OperatorConsole != null ? OperatorConsole.transform : null,
                curW,
                curD,
                palette);
        }

        public void ApplyRoomCatPreference()
        {
            bool enableCat = Config == null || Config.EnableRoomCat;
            var cat = FindAnyObjectByType<ComputerRoomCat>(FindObjectsInactive.Include);
            if (enableCat)
            {
                if (cat == null)
                {
                    var catGo = new GameObject("Patch");
                    catGo.AddComponent<ComputerRoomCat>();
                }
                else if (!cat.gameObject.activeSelf)
                {
                    cat.gameObject.SetActive(true);
                }
            }
            else if (cat != null)
            {
                if (ComputerRoomUiState.IsCarryingCat)
                    ComputerRoomUiState.IsCarryingCat = false;
                if (cat.gameObject.activeSelf)
                    cat.gameObject.SetActive(false);
            }
        }

        public void ApplyRoomCePreference()
        {
            bool enableCe = Config == null || Config.EnableRoomCe;
            var ce = FindAnyObjectByType<ComputerRoomCE>(FindObjectsInactive.Include);
            if (enableCe)
            {
                if (ce == null)
                {
                    var ceGo = new GameObject("ComputerRoomCE");
                    ceGo.AddComponent<ComputerRoomCE>();
                }
                else if (!ce.gameObject.activeSelf)
                {
                    ce.gameObject.SetActive(true);
                }
            }
            else if (ce != null && ce.gameObject.activeSelf)
            {
                ce.gameObject.SetActive(false);
            }
        }

        private async void Start()
        {
            EnsureMainWindowVisible();
            ApplyRoomCatPreference();
            ApplyRoomCePreference();
            ApplyCustomFloorPlan();

            if (Config.FirstRunCompleted && Config.AutoSyncHerculesOnStart)
            {
                await RunStartupConnectionFlowAsync();
            }
        }

        public async Task RunStartupConnectionFlowAsync(bool ignoreRunningConflict = false)
        {
            StartupFailed = false;
            StartupConflictDetected = false;
            StartupFailureMessage = "";

            string host = Config.GetHerculesHost();
            int port = Config.GetHerculesPort();
            bool isLocal = host == "127.0.0.1" || string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase);

            if (!Config.UseOfflineSimulation && isLocal &&
                BundledTk5Launcher.CanLaunchHercules(Config.BundledHerculesDirectory, Config.HerculesLaunchCommand))
            {
                try { _startupCts?.Cancel(); _startupCts?.Dispose(); } catch { }
                _startupCts = new System.Threading.CancellationTokenSource();
                var ct = _startupCts.Token;

                IsStartingUp = true;
                StartupStatusMessage = "Checking if Hercules is running...";
                StatusMessageChanged?.Invoke(StartupStatusMessage);

                var launch = await BundledTk5Launcher.StartAndWaitReadyAsync(
                    Config.BundledHerculesDirectory,
                    msg =>
                    {
                        StartupStatusMessage = msg;
                        StatusMessageChanged?.Invoke(msg);
                    },
                    maxWaitSeconds: 30,
                    launchCommand: Config.HerculesLaunchCommand,
                    httpHost: host,
                    httpPort: port,
                    ct: ct,
                    ignoreRunningConflict: ignoreRunningConflict,
                    targetMainframeOs: Config.MainframeOs);

                if (ct.IsCancellationRequested)
                {
                    IsStartingUp = false;
                    return;
                }

                if (!launch.Success)
                {
                    IsStartingUp = false;
                    StartupFailed = true;
                    StartupConflictDetected = launch.ConflictDetected;
                    StartupFailureMessage = launch.Message;
                    StatusMessageChanged?.Invoke(launch.ConflictDetected
                        ? "Another Hercules instance is already running."
                        : "Hercules startup timed out.");
                    return;
                }

                StartupStatusMessage = "Hercules web interface ready — discovering devices...";
                StatusMessageChanged?.Invoke(StartupStatusMessage);
            }

            try
            {
                await DiscoverAndSyncDevicesAsync();
            }
            finally
            {
                IsStartingUp = false;
            }
        }

        private DateTime _lastUptimeSyncUtc = DateTime.MinValue;

        private void Update()
        {
            if (_isPollingTelemetry || Client == null || Client.IsSimulated || LatestSnapshot == null || !LatestSnapshot.Connected)
                return;

            if (UptimeSign != null && _lastUptimeSyncUtc != DateTime.MinValue &&
                (DateTime.UtcNow - _lastUptimeSyncUtc).TotalHours >= 2.0)
            {
                _lastUptimeSyncUtc = DateTime.UtcNow;
                _ = SyncHerculesUptimeOnceAsync();
            }

            _telemetryTimer += Time.unscaledDeltaTime;
            if (_telemetryTimer < 1.5f)
                return;
            _telemetryTimer = 0f;

            _ = PollLiveTelemetryAsync();
        }

        private async Task<string> SafeGetSyslogTailAsync()
        {
            try
            {
                return Client != null ? await Client.GetSyslogAsync(4) : null;
            }
            catch
            {
                return null;
            }
        }

        private readonly Dictionary<string, bool> _lastIntrqByCuu = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, long> _lastNetPacketsByCuu = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

        private async Task PollLiveTelemetryAsync()
        {
            if (_isPollingTelemetry || Client == null || Client.IsSimulated)
                return;

            _isPollingTelemetry = true;
            try
            {
                // Run silent telemetry and syslog tail concurrently so remote Hercules hosts take 1 RTT instead of 2
                var telemetryTask = Client.GetSilentTelemetryAsync();
                var syslogTask = SafeGetSyslogTailAsync();
                await Task.WhenAll(telemetryTask, syslogTask);

                var telemetry = telemetryTask.Result;
                if (!telemetry.Success)
                    return;

                var byCuu = new Dictionary<string, HerculesSilentDeviceState>(telemetry.Devices.Count, StringComparer.OrdinalIgnoreCase);
                bool anyDeviceBusy = false;
                bool anyPrinterBusy = false;
                bool anyReaderBusy = false;
                bool anyPunchBusy = false;

                if (telemetry.HasRates)
                {
                    HasLiveRates = true;
                    LatestMipsRate = telemetry.MipsRate;
                    LatestSiosRate = telemetry.SiosRate;
                    LatestCpuPercent = telemetry.CpuPercent;
                }

                int ficonIoDelta = 0;
                long netPacketDelta = 0;
                bool ficonBurst = false;
                bool netBurst = false;

                foreach (var d in telemetry.Devices)
                {
                    byCuu[d.CuuAddress] = d;
                    int ioDelta = 0;
                    if (d.IoCount >= 0)
                    {
                        if (_lastSilentIoByCuu.TryGetValue(d.CuuAddress, out int prevIo) && d.IoCount > prevIo)
                        {
                            ioDelta = d.IoCount - prevIo;
                            d.IsBusy = true;
                        }
                        _lastSilentIoByCuu[d.CuuAddress] = d.IoCount;
                    }

                    if (d.NetPackets >= 0)
                    {
                        if (_lastNetPacketsByCuu.TryGetValue(d.CuuAddress, out long prevPkts) && d.NetPackets > prevPkts)
                        {
                            netPacketDelta += (d.NetPackets - prevPkts);
                            netBurst = true;
                        }
                        _lastNetPacketsByCuu[d.CuuAddress] = d.NetPackets;
                    }

                    if (d.DeviceClass == "DASD" || d.DeviceClass == "TAPE")
                    {
                        ficonIoDelta += ioDelta;
                        if (d.IsBusy) ficonBurst = true;
                    }
                    else if (d.DeviceClass == "CTC" || d.DeviceClass == "OSA" || d.DeviceClass == "QETH" || d.DeviceClass == "NET" ||
                             d.DeviceType.StartsWith("QETH") || d.DeviceType.StartsWith("OSA") || d.DeviceType.StartsWith("LCS") || d.DeviceType.StartsWith("CTCI"))
                    {
                        netPacketDelta += ioDelta;
                        if (d.IsBusy || ioDelta > 0) netBurst = true;
                    }

                    // Intervention Required (intrq) rising-edge / active-pending alarm -> sound alarm & spin yellow beacon!
                    bool intrqTrackedClass = d.DeviceClass == "TAPE" || d.DeviceClass == "RDR" || d.DeviceClass == "PCH" || d.DeviceClass == "PRT";
                    if (intrqTrackedClass)
                    {
                        bool hadPrev = _lastIntrqByCuu.TryGetValue(d.CuuAddress, out bool prevIntrq);
                        _lastIntrqByCuu[d.CuuAddress] = d.InterventionRequired;
                        bool risingEdge = hadPrev && !prevIntrq && d.InterventionRequired;
                        bool activePendingIntrq = d.InterventionRequired && (d.IsPending || d.IsBusy);
                        if ((risingEdge || activePendingIntrq) && AlertSystem != null)
                        {
                            bool isTape = d.DeviceClass == "TAPE";
                            bool isPrt = d.DeviceClass == "PRT";
                            AlertSystem.TriggerAlert(
                                OperatorAlertSeverity.Attention,
                                wtor: false,
                                tape: isTape,
                                printer: isPrt,
                                critical: false,
                                message: $"INTERVENTION REQUIRED: {d.DeviceType} ({d.CuuAddress})");
                        }
                    }

                    if (d.IsBusy)
                    {
                        // Ignore 2703/3705 LINE adapters which remain permanently "open busy" waiting for dial-in
                        if (d.DeviceClass != "LINE")
                            anyDeviceBusy = true;
                        if (d.DeviceClass == "PRT")
                            anyPrinterBusy = true;
                        else if (d.DeviceClass == "RDR")
                            anyReaderBusy = true;
                        else if (d.DeviceClass == "PCH")
                            anyPunchBusy = true;
                    }
                }

                // Drive FICON Director & Ethernet Switch rack LEDs proportionally to live I/O & network traffic
                if (FiconDirectorRack != null)
                {
                    float ficonLoad = Mathf.Clamp01(Mathf.Log10(1f + (telemetry.HasRates ? telemetry.SiosRate * 0.5f : 0f) + ficonIoDelta * 1.5f) / 1.9f);
                    FiconDirectorRack.ReportActivityIntensity(ficonLoad, ficonBurst || ficonIoDelta > 0);
                }
                if (EthernetSwitchRack != null)
                {
                    float netLoad = Mathf.Clamp01(Mathf.Log10(1f + netPacketDelta * 2.0f) / 2.0f);
                    EthernetSwitchRack.ReportActivityIntensity(netLoad, netBurst || netPacketDelta > 0);
                }

                // Detect any new MVS/Hercules console output as real system activity (catches fast sub-millisecond MVS bursts)
                bool syslogChanged = false;
                string tail = syslogTask.Result;
                if (!string.IsNullOrEmpty(tail))
                {
                    if (!string.IsNullOrEmpty(_lastSyslogTail) && tail != _lastSyslogTail)
                        syslogChanged = true;
                    _lastSyslogTail = tail;
                }

                if (Mainframe != null)
                {
                    Mainframe.ReportLiveRates(telemetry.MipsRate, telemetry.SiosRate, telemetry.CpuPercent, telemetry.HasRates);
                    Mainframe.ReportSilentPsw(telemetry.PswText, telemetry.PswBits, telemetry.IsCpuWait, anyDeviceBusy || syslogChanged);
                }

                if (Printers != null && Printers.Count > 0)
                {
                    foreach (var prt in Printers)
                    {
                        if (prt != null && byCuu.TryGetValue(prt.CuuAddress, out var st) && st.IsBusy)
                            prt.TriggerPrintActivity(2.2f);
                    }
                }
                else if (Printer1403 != null && anyPrinterBusy)
                {
                    Printer1403.TriggerPrintActivity(2.2f);
                }

                if (ClusterPrinters != null)
                {
                    foreach (var cprt in ClusterPrinters)
                    {
                        if (cprt != null && byCuu.TryGetValue(cprt.CuuAddress, out var st) && st.IsBusy)
                            cprt.TriggerPrintActivity(2.2f);
                    }
                }

                if (CardUnit != null)
                {
                    CardUnit.ApplyTelemetryStates(byCuu);
                    if (anyReaderBusy) CardUnit.PlayCardFeedSound();
                }
                if (CardPunchUnit != null)
                {
                    CardPunchUnit.ApplyTelemetryStates(byCuu);
                    if (anyPunchBusy) CardPunchUnit.PlayCardFeedSound();
                }
                else if (anyPunchBusy && CardUnit != null)
                {
                    CardUnit.PlayCardFeedSound();
                }

                foreach (var td in TapeDrives)
                {
                    if (td != null && byCuu.TryGetValue(td.CuuAddress, out var st))
                        td.ApplyTelemetryState(st);
                }

                foreach (var d3540 in DisketteDrives)
                {
                    if (d3540 != null && byCuu.TryGetValue(d3540.CuuAddress, out var st))
                        d3540.ApplyTelemetryState(st);
                }

                if (TapeLibrary3494 != null && TapeLibrary3494.InternalDrives != null)
                {
                    foreach (var drv in TapeLibrary3494.InternalDrives)
                    {
                        if (drv == null || !byCuu.TryGetValue(drv.CuuAddress, out var st))
                            continue;
                        drv.IsOpen = st.IsOpen;
                        if (st.IoCount >= 0) drv.IoCount = (int)Mathf.Min(int.MaxValue, st.IoCount);
                        if (!string.IsNullOrWhiteSpace(st.AssignmentText))
                        {
                            string s = st.AssignmentText.Trim();
                            int br = s.IndexOf('[');
                            if (br > 0) s = s.Substring(0, br).Trim();
                            if (s.StartsWith("\""))
                            {
                                int eq = s.IndexOf('"', 1);
                                if (eq > 1) s = s.Substring(1, eq - 1).Trim();
                            }
                            else
                            {
                                int sp = s.IndexOf(' ');
                                if (sp > 0) s = s.Substring(0, sp).Trim();
                            }
                            drv.AttachedResource = string.IsNullOrWhiteSpace(s) ? "*" : s;
                        }
                    }
                }

                foreach (var dasd in DasdUnits)
                {
                    if (dasd != null)
                        dasd.ApplyTelemetryStates(byCuu);
                }
            }
            catch
            {
                // Ignore transient telemetry errors
            }
            finally
            {
                _isPollingTelemetry = false;
            }
        }

        public void RebuildServices()
        {
            TapeService = new TapeLibraryService(Config.TapeDirectory);
            CardService = new CardDeckService(Config.CardReaderDirectory, Config.CardPunchDirectory);
            PrinterService = new PrinterOutputService(Config.PrinterOutputDirectory);

            if (Config.UseOfflineSimulation)
            {
                Client = new MockHerculesClient();
            }
            else
            {
                var httpClient = new HttpHerculesClient(
                    Config.HerculesBaseUrl,
                    Config.BasicAuthUsername,
                    Config.BasicAuthPassword,
                    Config.HttpTimeoutSeconds);
                httpClient.SetPreferredScpPrefix(Config.ScpPrefix);
                Client = httpClient;
            }
        }

        public async Task<HerculesSystemSnapshot> DiscoverAndSyncDevicesAsync()
        {
            RebuildServices();
            StatusMessageChanged?.Invoke($"Connecting to {Client.EndpointUrl}...");

            HerculesSystemSnapshot snapshot = await Client.DiscoverConfigurationAsync();

            if (!snapshot.Connected && !Config.UseOfflineSimulation)
            {
                for (int attempt = 2; attempt <= 4; attempt++)
                {
                    StatusMessageChanged?.Invoke($"Waiting for Hercules HTTP ({Client.EndpointUrl}) — retry {attempt}/4...");
                    await Task.Delay(1500);
                    snapshot = await Client.DiscoverConfigurationAsync();
                    if (snapshot.Connected)
                        break;
                }
            }

            if (!snapshot.Connected && !Config.UseOfflineSimulation)
            {
                var err = snapshot.ErrorMessage;
                Debug.LogWarning($"[RoomDeviceManager] Live Hercules unreachable ({err}). Falling back to Offline Simulation.");
                Client = new MockHerculesClient();
                snapshot = await Client.DiscoverConfigurationAsync();
                snapshot.ErrorMessage = $"Live Hercules unreachable ({err}) — using Offline Simulation.";
            }

            LatestSnapshot = snapshot;
            DetectHerculesHostEnvironment(snapshot);
            ApplySnapshotToRoom(snapshot);
            SnapshotUpdated?.Invoke(snapshot);

            var status = snapshot.IsSimulated
                ? $"Offline Simulation ({snapshot.ArchMode} • {snapshot.Devices.Count} devices)"
                : $"Connected: {snapshot.SourceUrl} ({snapshot.ArchMode} • {snapshot.Devices.Count} devices)";
            StatusMessageChanged?.Invoke(status);
            return snapshot;
        }

        public void SaveAndApplyConfig(RoomConfig updated)
        {
            ShutdownAllSessions();
            Config = updated;
            if (string.IsNullOrWhiteSpace(Config.ProfileName))
                Config.ProfileName = "Default";
            RoomConfigService.Save(Config);
            RoomProfileService.SaveProfile(Config.ProfileName, Config);
            RoomAudioMix.ApplyFromConfig(Config);
            RoomGraphicsSettings.ApplyFromConfig(Config);
            ApplyRoomCatPreference();
            ApplyRoomCePreference();
            ResetLayoutBeforeProfileSwitch();
            ApplyCustomFloorPlan();
            _uptimeSyncedUrl = "";
            _shCmdOptCheckedUrl = "";
            RebuildServices();
        }

        public bool SwitchProfile(string profileName, out string error)
        {
            error = null;
            var loaded = RoomProfileService.LoadProfile(profileName, out error);
            if (loaded == null)
                return false;
            loaded.FirstRunCompleted = true;
            SaveAndApplyConfig(loaded);
            return true;
        }

        private void ApplySnapshotToRoom(HerculesSystemSnapshot snapshot)
        {
            if (snapshot == null)
                return;

            string eraPref = Config?.HardwareEra ?? "Auto";
            bool useModernZ = string.Equals(eraPref, "zEnterprise", StringComparison.OrdinalIgnoreCase) ||
                              (string.Equals(eraPref, "Auto", StringComparison.OrdinalIgnoreCase) &&
                               string.Equals(snapshot.ArchMode, "z/Arch", StringComparison.OrdinalIgnoreCase));
            IsModernZMode = useModernZ;

            if (Mainframe != null)
            {
                if (!string.IsNullOrEmpty(snapshot.ArchMode))
                    Mainframe.ActiveArchMode = snapshot.ArchMode;
                Mainframe.SetModernZEnterpriseVisual(useModernZ);
                Mainframe.RefreshDymoLabel();
            }

            // Mount the wall-mounted Digital LED "SINCE LAST IPL" uptime sign on the North wall left of the wall clock
            // (so the tall zEnterprise CPU on the right never obscures the digits from the operator console desk)
            float northWallZ = (RoomScaler != null ? RoomScaler.CurrentDepth * 0.5f : 9.5f) - 0.06f;
            if (UptimeSign == null)
            {
                UptimeSign = IplUptimeSign.CreateOnWall(transform.parent, new Vector3(-2.35f, 2.60f, northWallZ), 180f);
            }
            else
            {
                UptimeSign.transform.position = new Vector3(-2.35f, 2.60f, northWallZ);
            }

            // Mount the Backlit Wall Annunciator + Twin Overhead Rotating Beacons symmetrically right of the wall clock
            if (AlertSystem == null)
            {
                AlertSystem = OperatorAlertSystem.CreateOnNorthWall(transform.parent, new Vector3(2.35f, 2.60f, northWallZ), 180f);
            }
            else
            {
                AlertSystem.transform.position = new Vector3(2.35f, 2.60f, northWallZ);
            }
            AlertSystem.ApplyUserPreferences();

            // Query Hercules `uptime` ONLY once on startup/connect for this host, then tick locally
            if (snapshot.Connected && !snapshot.IsSimulated && Client != null &&
                !string.Equals(_uptimeSyncedUrl, snapshot.SourceUrl, StringComparison.OrdinalIgnoreCase))
            {
                _uptimeSyncedUrl = snapshot.SourceUrl ?? "";
                _ = SyncHerculesUptimeOnceAsync();
            }

            // Check shcmdopt status once on connect (and enable only if user opted into AllowEnableShCmdOpt)
            if (snapshot.Connected && !snapshot.IsSimulated && Client != null &&
                !string.Equals(_shCmdOptCheckedUrl, snapshot.SourceUrl, StringComparison.OrdinalIgnoreCase))
            {
                _shCmdOptCheckedUrl = snapshot.SourceUrl ?? "";
                _ = CheckOrEnableShCmdOptOnceAsync(Config != null && Config.AllowEnableShCmdOpt);
                if (IsRemoteHerculesHost)
                    _ = ProbeSidecarAgentOnceAsync();
            }

            var consoles = snapshot.GetByCategory(HerculesDeviceCategory.Console);
            if (OperatorConsole != null)
            {
                OperatorConsole.ApplyEraVisual(useModernZ);
                ApplyOperatorConsolePlacement(useModernZ);
                OperatorConsole.BoundConsoles = consoles;
                HerculesDeviceInfo syscons = null;
                foreach (var c in consoles)
                {
                    if (c.CuuAddress == "0009" || c.DeviceType.StartsWith("3215") || c.DeviceType.StartsWith("1052"))
                    {
                        syscons = c;
                        break;
                    }
                }
                if (syscons != null)
                {
                    OperatorConsole.BindHerculesDevice(syscons);
                }
                else
                {
                    OperatorConsole.CuuAddress = "0009";
                    OperatorConsole.DeviceModel = "SYSCONS";
                }
            }

            var allTermsForConsoleCheck = snapshot.GetByCategory(HerculesDeviceCategory.Terminal3270);
            var claimedConsoleCuus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (MvsConsoleTerminal != null)
            {
                HerculesDeviceInfo mvsCon = null;

                // 0. Explicit user override in Settings (e.g. 0700, 0701, 0060, 0010)
                string explicitConsoleCuu = (Config?.MasterConsoleCuu ?? "").Trim().ToUpperInvariant();
                if (!string.IsNullOrEmpty(explicitConsoleCuu))
                {
                    explicitConsoleCuu = explicitConsoleCuu.PadLeft(4, '0');
                    foreach (var c in consoles)
                    {
                        if (string.Equals(c.CuuAddress, explicitConsoleCuu, StringComparison.OrdinalIgnoreCase))
                        {
                            mvsCon = c;
                            claimedConsoleCuus.Add(c.CuuAddress);
                            break;
                        }
                    }
                    if (mvsCon == null)
                    {
                        foreach (var t in allTermsForConsoleCheck)
                        {
                            if (string.Equals(t.CuuAddress, explicitConsoleCuu, StringComparison.OrdinalIgnoreCase))
                            {
                                mvsCon = t;
                                claimedConsoleCuus.Add(t.CuuAddress);
                                break;
                            }
                        }
                    }
                }

                if (mvsCon == null)
                {
                    foreach (var c in consoles)
                    {
                        if (c.CuuAddress == "0010" ||
                            string.Equals(c.TerminalGroup, "CONSOLE", StringComparison.OrdinalIgnoreCase) ||
                            c.DeviceType.StartsWith("3270"))
                        {
                            mvsCon = c;
                            break;
                        }
                    }
                }

                // Fallback: if 0010 or canonical z/OS MCS console (0700/0701/0060/0061/0900) was classified under Terminal3270
                if (mvsCon == null)
                {
                    foreach (var t in allTermsForConsoleCheck)
                    {
                        if (t.CuuAddress == "0010" ||
                            string.Equals(t.TerminalGroup, "CONSOLE", StringComparison.OrdinalIgnoreCase))
                        {
                            mvsCon = t;
                            claimedConsoleCuus.Add(t.CuuAddress);
                            break;
                        }
                    }
                }

                // When no 0009/0010/GROUP=CONSOLE exists (e.g. z/OS ADCD or custom Hercules setups),
                // prefer canonical z/OS MCS console CUUs (0700, 0701, 0060, 0061, 0900) before arbitrary ungrouped 3270s.
                if (mvsCon == null)
                {
                    bool has0009 = false;
                    foreach (var c in consoles)
                    {
                        if (c.CuuAddress == "0009" || c.DeviceType.StartsWith("3215") || c.DeviceType.StartsWith("1052"))
                        {
                            has0009 = true;
                            break;
                        }
                    }

                    var candidate3270s = new List<HerculesDeviceInfo>();
                    var ungrouped3270s = new List<HerculesDeviceInfo>();
                    foreach (var t in allTermsForConsoleCheck)
                    {
                        bool isTcam = string.Equals(t.TerminalGroup, "TCAM", StringComparison.OrdinalIgnoreCase) ||
                                      (!string.IsNullOrEmpty(t.RawLine) && t.RawLine.IndexOf("TCAM", StringComparison.OrdinalIgnoreCase) >= 0);
                        if (isTcam) continue;
                        candidate3270s.Add(t);
                        if (string.IsNullOrWhiteSpace(t.TerminalGroup))
                            ungrouped3270s.Add(t);
                    }

                    if (!has0009 && candidate3270s.Count > 0)
                    {
                        var pool = ungrouped3270s.Count > 0 ? ungrouped3270s : candidate3270s;
                        if (ungrouped3270s.Count > 0)
                        {
                            // Claim all ungrouped z/OS MCS console 3270s (e.g. host-occupied 0060 + 0061)
                            // so occupied consoles are never shown as user desks and the 6 standby user terminals appear.
                            foreach (var u in ungrouped3270s)
                                claimedConsoleCuus.Add(u.CuuAddress);
                        }
                        string[] canonicalZosConsoles = { "0700", "0701", "0060", "0061", "0900" };

                        // First pass: unconnected canonical z/OS console CUU
                        foreach (var wantCuu in canonicalZosConsoles)
                        {
                            foreach (var u in candidate3270s)
                            {
                                if (string.Equals(u.CuuAddress, wantCuu, StringComparison.OrdinalIgnoreCase) && !u.IsOpen)
                                {
                                    mvsCon = u;
                                    break;
                                }
                            }
                            if (mvsCon != null) break;
                        }

                        // Second pass: any canonical z/OS console CUU (even if currently open)
                        if (mvsCon == null)
                        {
                            foreach (var wantCuu in canonicalZosConsoles)
                            {
                                foreach (var u in candidate3270s)
                                {
                                    if (string.Equals(u.CuuAddress, wantCuu, StringComparison.OrdinalIgnoreCase))
                                    {
                                        mvsCon = u;
                                        break;
                                    }
                                }
                                if (mvsCon != null) break;
                            }
                        }

                        // Third pass: first unconnected ungrouped 3270, then pool[0]
                        if (mvsCon == null)
                        {
                            foreach (var u in pool)
                            {
                                if (!u.IsOpen)
                                {
                                    mvsCon = u;
                                    break;
                                }
                            }
                            if (mvsCon == null)
                                mvsCon = pool[0];
                        }

                        claimedConsoleCuus.Add(mvsCon.CuuAddress);
                    }
                }

                if (mvsCon != null)
                {
                    MvsConsoleTerminal.IsMvsConsole = true;
                    MvsConsoleTerminal.gameObject.SetActive(true);
                    MvsConsoleTerminal.BindHerculesDevice(mvsCon);
                    if (Config != null)
                        MvsConsoleTerminal.ApplyVisualStyle(Config.GetTerminalVisualStyle(MvsConsoleTerminal.CuuAddress, useModernZ));
                    if (MvsConsoleFallbackDesk != null)
                        MvsConsoleFallbackDesk.SetActive(false);
                }
                else
                {
                    // No Master Console defined (e.g., VM/370-CE): in S/370 mode, place the first available
                    // user 3270 terminal onto the right-hand Formica counter instead of leaving it empty.
                    HerculesDeviceInfo counterUserTerm = null;
                    if (!useModernZ)
                    {
                        for (int i = 0; i < allTermsForConsoleCheck.Count; i++)
                        {
                            var t = allTermsForConsoleCheck[i];
                            if (t == null || claimedConsoleCuus.Contains(t.CuuAddress))
                                continue;
                            bool isTcam = string.Equals(t.TerminalGroup, "TCAM", StringComparison.OrdinalIgnoreCase) ||
                                          (!string.IsNullOrEmpty(t.RawLine) && t.RawLine.IndexOf("TCAM", StringComparison.OrdinalIgnoreCase) >= 0);
                            if (isTcam) continue;
                            counterUserTerm = t;
                            break;
                        }
                    }

                    if (counterUserTerm != null)
                    {
                        claimedConsoleCuus.Add(counterUserTerm.CuuAddress);
                        MvsConsoleTerminal.IsMvsConsole = false;
                        MvsConsoleTerminal.gameObject.SetActive(true);
                        MvsConsoleTerminal.BindHerculesDevice(counterUserTerm);
                        if (Config != null)
                            MvsConsoleTerminal.ApplyVisualStyle(Config.GetTerminalVisualStyle(MvsConsoleTerminal.CuuAddress, useModernZ));
                    }
                    else
                    {
                        MvsConsoleTerminal.DisconnectBuiltInJ3270();
                        MvsConsoleTerminal.gameObject.SetActive(false);
                    }

                    // The twin S/370 Formica counters replace the legacy Selectric typewriter & fallback table
                    if (MvsConsoleFallbackDesk == null)
                        MvsConsoleFallbackDesk = GameObject.Find("MvsConsole_SelectricFallbackDesk");
                    if (MvsConsoleFallbackDesk != null)
                        MvsConsoleFallbackDesk.SetActive(false);
                }
            }

            bool showUnboundShowcase = snapshot.IsSimulated && Config.KeepShowcaseLayoutWhenSynced;

            // Split printers into floor-standing Line Printers (1403/3211/3203) vs Tabletop Cluster Printers (3287)
            var allPrinters = snapshot.GetByCategory(HerculesDeviceCategory.Printer);
            var linePrinters = new List<HerculesDeviceInfo>();
            var clusterPrinters = new List<HerculesDeviceInfo>();
            foreach (var p in allPrinters)
            {
                if (Printer1403Unit.IsClusterDeviceType(p.DeviceType))
                    clusterPrinters.Add(p);
                else
                    linePrinters.Add(p);
            }
            linePrinters.Sort(ComparePrinterPriority);

            if (Printer1403 != null && !Printers.Contains(Printer1403))
                Printers.Insert(0, Printer1403);

            if (Printer1403 != null)
            {
                while (Printers.Count < linePrinters.Count)
                {
                    int extraIdx = Printers.Count - 1;
                    int row = extraIdx / 4;
                    int col = extraIdx % 4;
                    float x = -2.2f - col * 1.70f;
                    float z = -5.8f - row * 1.95f;

                    var cloneGo = Instantiate(Printer1403.gameObject, new Vector3(x, 0f, z), Quaternion.Euler(0f, 0f, 0f), Printer1403.transform.parent);
                    var cloneUnit = cloneGo.GetComponent<Printer1403Unit>();
                    if (cloneUnit != null)
                    {
                        cloneUnit.UnitId = $"PRINTER-{Printers.Count + 1:00}";
                        Printers.Add(cloneUnit);
                    }
                    else
                    {
                        Destroy(cloneGo);
                        break;
                    }
                }

                for (int i = 0; i < Printers.Count; i++)
                {
                    var unit = Printers[i];
                    if (unit == null) continue;

                    if (i < linePrinters.Count)
                    {
                        unit.gameObject.SetActive(true);
                        unit.gameObject.name = $"IBM_{linePrinters[i].DeviceType}_Printer_{linePrinters[i].CuuAddress}";
                        unit.UnitId = $"PRINTER-{linePrinters[i].CuuAddress}";
                        unit.BoundPrinters = new List<HerculesDeviceInfo> { linePrinters[i] };
                        unit.BindHerculesDevice(linePrinters[i]);
                        if (Config != null)
                        {
                            unit.ApplyVisualStyle(Config.GetPrinterVisualStyle(linePrinters[i].CuuAddress, linePrinters[i].DeviceType));
                            unit.SetSilenced(Config.IsPrinterSilenced(linePrinters[i].CuuAddress));
                        }
                    }
                    else
                    {
                        unit.gameObject.SetActive(i == 0 && (linePrinters.Count == 0 || showUnboundShowcase));
                    }
                }
            }

            // Bind 3287 Tabletop Cluster Printers near the 3278/3279 user terminals (dynamically spawning extras if needed)
            if (Printer3287 != null && !ClusterPrinters.Contains(Printer3287))
                ClusterPrinters.Insert(0, Printer3287);

            if (Printer3287 != null)
            {
                while (ClusterPrinters.Count < clusterPrinters.Count && ClusterPrinters.Count < 4)
                {
                    int idx = ClusterPrinters.Count;
                    float x = -5.2f - idx * 1.35f;
                    var cloneGo = Instantiate(Printer3287.gameObject, new Vector3(x, 0f, -3.65f), Quaternion.Euler(0f, 90f, 0f), Printer3287.transform.parent);
                    var cloneUnit = cloneGo.GetComponent<Printer1403Unit>();
                    if (cloneUnit != null)
                    {
                        cloneUnit.IsClusterPrinter3287 = true;
                        cloneUnit.UnitId = $"CLUSTER-PRT-{idx + 1:00}";
                        ClusterPrinters.Add(cloneUnit);
                    }
                    else
                    {
                        Destroy(cloneGo);
                        break;
                    }
                }

                for (int i = 0; i < ClusterPrinters.Count; i++)
                {
                    var unit = ClusterPrinters[i];
                    if (unit == null) continue;

                    if (i < clusterPrinters.Count)
                    {
                        unit.gameObject.SetActive(true);
                        unit.gameObject.name = $"IBM_{clusterPrinters[i].DeviceType}_Printer_{clusterPrinters[i].CuuAddress}";
                        unit.UnitId = $"PRINTER-{clusterPrinters[i].CuuAddress}";
                        unit.BoundPrinters = new List<HerculesDeviceInfo> { clusterPrinters[i] };
                        unit.BindHerculesDevice(clusterPrinters[i]);
                        if (Config != null)
                            unit.SetSilenced(Config.IsPrinterSilenced(clusterPrinters[i].CuuAddress));
                    }
                    else
                    {
                        unit.gameObject.SetActive(i == 0 && showUnboundShowcase);
                    }
                }
            }

            // Bind separate 3505 Card Reader & 3525 Card Punch cabinets
            // In Modern Z Data Center mode, card reader & punch are hidden unless Hercules explicitly defines them
            var readers = snapshot.GetByCategory(HerculesDeviceCategory.CardReader);
            var punches = snapshot.GetByCategory(HerculesDeviceCategory.CardPunch);
            if (CardUnit != null)
            {
                CardUnit.BoundReaders = readers;
                CardUnit.BoundPunches = punches;
                if (readers.Count > 0) CardUnit.ReaderCuu = readers[0].CuuAddress;
                if (punches.Count > 0) CardUnit.PunchCuu = punches[0].CuuAddress;
                bool showCardReader = readers.Count > 0 || (!useModernZ && (showUnboundShowcase || (readers.Count == 0 && punches.Count == 0)));
                CardUnit.gameObject.SetActive(showCardReader);
                CardUnit.RefreshDymoLabel();
            }
            if (CardPunchUnit != null)
            {
                CardPunchUnit.BoundReaders = readers;
                CardPunchUnit.BoundPunches = punches;
                if (readers.Count > 0) CardPunchUnit.ReaderCuu = readers[0].CuuAddress;
                if (punches.Count > 0) CardPunchUnit.PunchCuu = punches[0].CuuAddress;
                bool showCardPunch = punches.Count > 0 || (!useModernZ && (showUnboundShowcase || (readers.Count == 0 && punches.Count == 0)));
                CardPunchUnit.gameObject.SetActive(showCardPunch);
                CardPunchUnit.RefreshDymoLabel();
            }

            // Bind IBM 3540 Diskette Input/Output Units (dynamically spawned whenever Hercules defines 3540 devices)
            var diskettes = snapshot.GetByCategory(HerculesDeviceCategory.DisketteDrive);
            Transform disketteParent = CardUnit != null ? CardUnit.transform.parent : transform.parent;
            while (DisketteDrives.Count < diskettes.Count)
            {
                int idx = DisketteDrives.Count;
                float x = (CardPunchUnit != null ? CardPunchUnit.transform.position.x : -2.6f) + 1.55f + idx * 1.48f;
                float z = (CardPunchUnit != null ? CardPunchUnit.transform.position.z : -3.4f);
                var go3540 = new GameObject($"IBM_3540_Diskette_{idx + 1:00}");
                if (disketteParent != null)
                    go3540.transform.SetParent(disketteParent, false);
                go3540.transform.position = new Vector3(x, 0f, z);
                go3540.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
                var unit3540 = go3540.AddComponent<Diskette3540Unit>();
                unit3540.UnitId = $"DISKETTE-3540-{idx + 1:00}";
                unit3540.InitializeVisual();
                DisketteDrives.Add(unit3540);
            }
            for (int i = 0; i < DisketteDrives.Count; i++)
            {
                var unit3540 = DisketteDrives[i];
                if (unit3540 == null) continue;
                if (i < diskettes.Count)
                {
                    unit3540.gameObject.SetActive(true);
                    unit3540.gameObject.name = $"IBM_{diskettes[i].DeviceType}_Diskette_{diskettes[i].CuuAddress}";
                    unit3540.UnitId = $"DISKETTE-{diskettes[i].CuuAddress}";
                    unit3540.BindHerculesDevice(diskettes[i]);
                }
                else
                {
                    unit3540.gameObject.SetActive(false);
                }
            }

            // Bind Tape Drives: in Modern Z mode, 3590/3490/3480 cartridge drives live inside the IBM 3494 Tape Library
            var allTapes = snapshot.GetByCategory(HerculesDeviceCategory.TapeDrive);
            var tapes = new List<HerculesDeviceInfo>();
            var library3590Drives = new List<HerculesDeviceInfo>();
            foreach (var td in allTapes)
            {
                string dt = (td.DeviceType ?? "").ToUpperInvariant();
                if (useModernZ && (dt.StartsWith("3590") || dt.StartsWith("3490") || dt.StartsWith("3480")))
                    library3590Drives.Add(td);
                else
                    tapes.Add(td);
            }

            if (useModernZ && library3590Drives.Count > 0)
            {
                if (TapeLibrary3494 == null)
                {
                    var libGo = new GameObject("IBM_3494_TapeLibrary");
                    libGo.transform.position = new Vector3(5.65f, 0f, 2.2f);
                    libGo.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
                    TapeLibrary3494 = libGo.AddComponent<TapeLibrary3494Unit>();
                    TapeLibrary3494.UnitId = "TAPE-LIB-3494";
                    TapeLibrary3494.InitializeVisual();
                }
                TapeLibrary3494.AutoMountEnabled = Config == null || Config.AutoMount3494Tapes;
                TapeLibrary3494.gameObject.SetActive(true);
                TapeLibrary3494.BindInternalDrives(library3590Drives);
            }
            else if (TapeLibrary3494 != null)
            {
                TapeLibrary3494.gameObject.SetActive(false);
            }

            // Modern Z Data Center 42U Network & FICON Director Racks (Brocade X6-8 + Cisco Catalyst Switch Rack)
            var netDevices = snapshot.GetByCategory(HerculesDeviceCategory.Network);
            var dasdCountForFabric = snapshot.GetByCategory(HerculesDeviceCategory.Dasd).Count;
            if (useModernZ)
            {
                if (FiconDirectorRack == null)
                {
                    var ficonGo = new GameObject("Brocade_X6_FICON_Director");
                    ficonGo.transform.position = new Vector3(3.45f, 0f, 4.35f);
                    ficonGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                    FiconDirectorRack = ficonGo.AddComponent<ModernNetworkRackUnit>();
                    FiconDirectorRack.UnitId = "FICON-SAN512B";
                    FiconDirectorRack.InitializeVisual(isFiconDirector: true);
                }
                if (EthernetSwitchRack == null)
                {
                    var swGo = new GameObject("Cisco_Catalyst_SwitchRack");
                    swGo.transform.position = new Vector3(4.35f, 0f, 4.35f);
                    swGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                    EthernetSwitchRack = swGo.AddComponent<ModernNetworkRackUnit>();
                    EthernetSwitchRack.UnitId = "NET-SWITCH-RACK";
                    EthernetSwitchRack.InitializeVisual(isFiconDirector: false);
                }
                FiconDirectorRack.gameObject.SetActive(true);
                EthernetSwitchRack.gameObject.SetActive(true);
                FiconDirectorRack.UpdateLiveTelemetry(netDevices, dasdCountForFabric, allTapes.Count, false);
                EthernetSwitchRack.UpdateLiveTelemetry(netDevices, dasdCountForFabric, allTapes.Count, false);
            }
            else
            {
                if (FiconDirectorRack != null) FiconDirectorRack.gameObject.SetActive(false);
                if (EthernetSwitchRack != null) EthernetSwitchRack.gameObject.SetActive(false);
            }
            if (TapeDrives.Count > 0 && TapeDrives[0] != null)
            {
                int targetTapes = Mathf.Min(tapes.Count, 32);
                while (TapeDrives.Count < targetTapes)
                {
                    int idx = TapeDrives.Count;
                    int bank = idx / 8;
                    int slot = idx % 8;
                    float x = 5.65f + bank * 2.25f;
                    float z = 3.4f - slot * 0.96f;

                    var cloneGo = Instantiate(TapeDrives[0].gameObject, new Vector3(x, 0f, z), Quaternion.Euler(0f, -90f, 0f), TapeDrives[0].transform.parent);
                    var cloneUnit = cloneGo.GetComponent<TapeDriveUnit>();
                    if (cloneUnit != null)
                    {
                        cloneUnit.UnitId = $"TAPE-DYN-{idx + 1:00}";
                        TapeDrives.Add(cloneUnit);
                    }
                    else
                    {
                        Destroy(cloneGo);
                        break;
                    }
                }
            }

            for (int i = 0; i < TapeDrives.Count; i++)
            {
                var unit = TapeDrives[i];
                if (unit == null) continue;

                if (i < tapes.Count)
                {
                    unit.gameObject.SetActive(true);
                    unit.BindHerculesDevice(tapes[i]);
                }
                else
                {
                    unit.gameObject.SetActive(showUnboundShowcase);
                }
            }

            // Bind 3279 Terminals (exclude TCAM group terminals and ungrouped z/OS MCS console 3270s)
            var allTerms = snapshot.GetByCategory(HerculesDeviceCategory.Terminal3270);
            var terms = new List<HerculesDeviceInfo>(allTerms.Count);
            foreach (var t in allTerms)
            {
                if (claimedConsoleCuus.Contains(t.CuuAddress))
                    continue;
                bool isTcam = string.Equals(t.TerminalGroup, "TCAM", StringComparison.OrdinalIgnoreCase) ||
                              (!string.IsNullOrEmpty(t.RawLine) && t.RawLine.IndexOf("TCAM", StringComparison.OrdinalIgnoreCase) >= 0);
                if (!isTcam)
                    terms.Add(t);
            }
            const int StandbyUserTerminalCount = 6;
            bool useStandbyUserTerminals = terms.Count == 0;
            if (Terminals.Count > 0 && Terminals[0] != null)
            {
                int targetTerms = useStandbyUserTerminals ? StandbyUserTerminalCount : Mathf.Min(terms.Count, 12);
                while (Terminals.Count < targetTerms)
                {
                    int idx = Terminals.Count;
                    int col = idx / 3;
                    int slot = idx % 3;
                    float x = -5.2f - col * 2.35f;
                    float z = 2.2f - slot * 2.1f;

                    var cloneGo = Instantiate(Terminals[0].gameObject, new Vector3(x, 0f, z), Quaternion.Euler(0f, 90f, 0f), Terminals[0].transform.parent);
                    var cloneUnit = cloneGo.GetComponent<Terminal3279Unit>();
                    if (cloneUnit != null)
                    {
                        cloneUnit.UnitId = $"TERM-DYN-{idx + 1:00}";
                        Terminals.Add(cloneUnit);
                    }
                    else
                    {
                        Destroy(cloneGo);
                        break;
                    }
                }
            }

            for (int i = 0; i < Terminals.Count; i++)
            {
                var unit = Terminals[i];
                if (unit == null) continue;

                if (i < terms.Count)
                {
                    unit.gameObject.SetActive(true);
                    unit.BindHerculesDevice(terms[i]);
                    if (Config != null)
                        unit.ApplyVisualStyle(Config.GetTerminalVisualStyle(unit.CuuAddress, useModernZ));
                }
                else if (useStandbyUserTerminals && i < StandbyUserTerminalCount)
                {
                    unit.gameObject.SetActive(true);
                    unit.BindHerculesDevice(null);
                    unit.CuuAddress = $"T{i + 1:000}";
                    unit.LuName = "";
                    unit.TerminalGroup = "";
                    unit.UnitDisplayName = $"User Terminal {i + 1} (Standby)";
                    if (Config != null)
                        unit.ApplyVisualStyle(Config.GetTerminalVisualStyle(unit.CuuAddress, useModernZ));
                    unit.RefreshDymoLabel();
                }
                else
                {
                    unit.DisconnectBuiltInJ3270();
                    unit.gameObject.SetActive(showUnboundShowcase);
                }
            }

            if (Config.AutoConnectJ3270OnStart && snapshot.Connected && !snapshot.IsSimulated)
                _ = AutoConnectTerminalsAsync();

            // Group DASD volumes by DeviceType
            var dasdVolumes = snapshot.GetByCategory(HerculesDeviceCategory.Dasd);
            var cabinetGroups = new List<List<HerculesDeviceInfo>>();
            var byModel = new Dictionary<string, List<HerculesDeviceInfo>>();
            var modelOrder = new List<string>();
            foreach (var v in dasdVolumes)
            {
                var key = string.IsNullOrEmpty(v.DeviceType) ? "3350" : v.DeviceType.ToUpperInvariant();
                if (!byModel.TryGetValue(key, out var list))
                {
                    list = new List<HerculesDeviceInfo>();
                    byModel[key] = list;
                    modelOrder.Add(key);
                }
                list.Add(v);
            }

            foreach (var modelKey in modelOrder)
            {
                var vols = byModel[modelKey];
                bool isDs8000Model = useModernZ && (modelKey.StartsWith("3390") || modelKey.StartsWith("9345"));
                int perCabinet = isDs8000Model ? Mathf.Max(8, Mathf.CeilToInt(vols.Count / 6f)) : 2;
                for (int j = 0; j < vols.Count; j += perCabinet)
                {
                    int take = Mathf.Min(perCabinet, vols.Count - j);
                    var group = new List<HerculesDeviceInfo>(take);
                    for (int k = 0; k < take; k++)
                        group.Add(vols[j + k]);
                    cabinetGroups.Add(group);
                }
            }

            int neededCabinets = cabinetGroups.Count;

            while (DasdUnits.Count < neededCabinets && DasdCabinetPrefab != null)
            {
                int idx = DasdUnits.Count;
                int row = idx / 6;
                int col = idx % 6;
                float x = -5.5f + col * 1.45f;
                float z = 6.4f + row * 2.1f;

                var go = Instantiate(DasdCabinetPrefab, new Vector3(x, 0f, z), Quaternion.Euler(0f, 180f, 0f), DasdBankParent);
                go.name = $"IBM_DASD_Cabinet_{idx + 1:00}";
                var unit = go.GetComponent<DasdUnit>();
                if (unit != null)
                {
                    unit.UnitId = $"DASD-{idx + 1:00}";
                    DasdUnits.Add(unit);
                }
                else
                {
                    break;
                }
            }

            if (RoomScaler != null)
            {
                float maxAbsX = 11.0f; // 22m default width
                float maxAbsZ = 9.5f;  // 19m default depth

                if (neededCabinets > 0)
                {
                    int dasdRows = Mathf.CeilToInt(neededCabinets / 6f);
                    float maxDasdZ = 6.4f + (dasdRows - 1) * 2.1f;
                    maxAbsZ = Mathf.Max(maxAbsZ, maxDasdZ + 1.65f);
                }

                if (tapes.Count > 0)
                {
                    int activeTapes = Mathf.Min(tapes.Count, TapeDrives.Count);
                    int tapeBanks = Mathf.CeilToInt(activeTapes / 8f);
                    float maxTapeX = 5.65f + (tapeBanks - 1) * 2.25f;
                    maxAbsX = Mathf.Max(maxAbsX, maxTapeX + 2.6f);
                }

                if (terms.Count > 0)
                {
                    int activeTerms = Mathf.Min(terms.Count, Terminals.Count);
                    int termCols = Mathf.CeilToInt(activeTerms / 3f);
                    float maxTermX = 5.2f + (termCols - 1) * 2.35f;
                    maxAbsX = Mathf.Max(maxAbsX, maxTermX + 2.2f);
                }

                if (clusterPrinters.Count > 1)
                {
                    int activeCluster = Mathf.Min(clusterPrinters.Count, ClusterPrinters.Count);
                    float maxClusterX = 5.2f + (activeCluster - 1) * 1.35f;
                    maxAbsX = Mathf.Max(maxAbsX, maxClusterX + 1.8f);
                }

                if (linePrinters.Count > 1)
                {
                    int extraPrt = linePrinters.Count - 1;
                    int prtRows = Mathf.CeilToInt(extraPrt / 4f);
                    int prtCols = Mathf.Min(4, extraPrt);
                    maxAbsZ = Mathf.Max(maxAbsZ, 5.8f + (prtRows - 1) * 1.95f + 2.0f);
                    maxAbsX = Mathf.Max(maxAbsX, 2.2f + (prtCols - 1) * 1.70f + 2.0f);
                }

                RoomScaler.EnsureMinimumSize(maxAbsX * 2f, maxAbsZ * 2f);
            }

            for (int i = 0; i < DasdUnits.Count; i++)
            {
                var unit = DasdUnits[i];
                if (unit == null) continue;

                if (i < cabinetGroups.Count)
                {
                    unit.gameObject.SetActive(true);
                    var grp = cabinetGroups[i];
                    bool isDs8000 = useModernZ && grp.Count > 0 &&
                                    ((grp[0].DeviceType ?? "").StartsWith("3390", StringComparison.OrdinalIgnoreCase) ||
                                     (grp[0].DeviceType ?? "").StartsWith("9345", StringComparison.OrdinalIgnoreCase));
                    unit.SetModernDs8000Visual(isDs8000);
                    unit.BindVolumes(grp);
                }
                else
                {
                    unit.SetModernDs8000Visual(false);
                    unit.gameObject.SetActive(showUnboundShowcase);
                }
            }

            ApplyCustomFloorPlan();
        }

        private static int ComparePrinterPriority(HerculesDeviceInfo a, HerculesDeviceInfo b)
        {
            int ra = GetPrinterSortRank(a);
            int rb = GetPrinterSortRank(b);
            if (ra != rb) return ra.CompareTo(rb);
            return string.Compare(a?.CuuAddress, b?.CuuAddress, StringComparison.OrdinalIgnoreCase);
        }

        private static int GetPrinterSortRank(HerculesDeviceInfo info)
        {
            if (info == null) return 99;
            string type = (info.DeviceType ?? "").ToUpperInvariant();
            if (type.StartsWith("1403"))
                return string.Equals(info.CuuAddress, "000E", StringComparison.OrdinalIgnoreCase) ? 0 : 1;
            if (type.StartsWith("3211") || type.StartsWith("3203"))
                return 2;
            return 3;
        }

        private async Task AutoConnectTerminalsAsync()
        {
            if (MvsConsoleTerminal != null && MvsConsoleTerminal.gameObject.activeInHierarchy && !MvsConsoleTerminal.IsBuiltInConnected)
            {
                await MvsConsoleTerminal.ConnectBuiltInJ3270Async();
                await Task.Delay(250);
                _ = VaryMasterConsoleAfterIplAsync();
            }

            // In Modern Z (z/OS ADCD) mode, leave user terminals cleanly disconnected (no default LU)
            // because the host typically only has limited console/terminal slots active.
            if (!IsModernZMode)
            {
                // Only auto-connect up to 3 user terminals; leave remaining terminals unconnected until clicked
                const int maxAutoConnectUserTerminals = 3;
                int connectedUserTerms = 0;
                for (int i = 0; i < Terminals.Count; i++)
                {
                    var unit = Terminals[i];
                    if (unit == null || !unit.gameObject.activeInHierarchy || unit.BoundDeviceInfo == null)
                        continue;
                    if (unit.IsBuiltInConnected)
                    {
                        connectedUserTerms++;
                        continue;
                    }
                    if (connectedUserTerms >= maxAutoConnectUserTerminals)
                        break;

                    await unit.ConnectBuiltInJ3270Async();
                    connectedUserTerms++;
                    await Task.Delay(200);
                }
            }

            if (ClusterPrinters != null)
            {
                for (int i = 0; i < ClusterPrinters.Count; i++)
                {
                    var cp = ClusterPrinters[i];
                    if (cp == null || !cp.gameObject.activeInHierarchy || !cp.IsClusterPrinter3287 || cp.Is3287Connected)
                        continue;

                    await cp.ConnectBuiltIn3287Async();
                    await Task.Delay(150);
                }
            }
        }

        private async Task SyncHerculesUptimeOnceAsync()
        {
            if (Client == null || Client.IsSimulated || UptimeSign == null)
                return;
            _lastUptimeSyncUtc = DateTime.UtcNow;
            try
            {
                var res = await Client.SendCommandAsync("uptime");
                if (res != null && res.Success &&
                    HerculesDevlistParser.ParseUptime(res.Output, out TimeSpan uptime))
                {
                    if (UptimeSign != null)
                        UptimeSign.SetSyncedUptime(uptime);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RoomDeviceManager] SyncHerculesUptimeOnceAsync failed: {ex.Message}");
            }
        }

        public bool IsRemoteHerculesHost { get; private set; }
        public string HerculesHostOs { get; private set; } = "Unknown";
        public bool IsHerculesHostUnix => HerculesHostOs == "Linux" || HerculesHostOs == "macOS";
        public bool ShCmdOptEnabled { get; private set; }
        public SidecarClient Sidecar { get; private set; } = new SidecarClient();
        public bool IsSidecarAvailable => Sidecar != null && Sidecar.IsAuthenticated;
        public bool SidecarProbeCompleted { get; private set; }
        public string SidecarStatusMessage { get; private set; } = "";

        public async Task ProbeSidecarAgentOnceAsync()
        {
            SidecarProbeCompleted = false;
            SidecarStatusMessage = "";
            if (Sidecar == null) Sidecar = new SidecarClient();

            string baseUrl = Config?.GetSidecarBaseUrl() ?? "";
            string token = Config?.SidecarApiToken ?? "";
            bool ok = await Sidecar.ConnectAndHandshakeAsync(baseUrl, token, Application.version);
            SidecarStatusMessage = Sidecar.StatusMessage;
            SidecarProbeCompleted = true;

            if (ok)
                Debug.Log($"[RoomDeviceManager] {SidecarStatusMessage}");
            else
                Debug.LogWarning($"[RoomDeviceManager] {SidecarStatusMessage}");
        }

        private void DetectHerculesHostEnvironment(HerculesSystemSnapshot snapshot)
        {
            bool localIsWindows = Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor;
            bool localIsMac = Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor;
            bool localIsLinux = !localIsWindows && !localIsMac;

            if (snapshot == null || snapshot.IsSimulated)
            {
                IsRemoteHerculesHost = false;
                HerculesHostOs = localIsWindows ? "Windows" : (localIsMac ? "macOS" : "Linux");
                return;
            }

            string ver = snapshot.VersionText ?? "";
            string detectedOs = "Unknown";
            if (ver.IndexOf("Windows", StringComparison.OrdinalIgnoreCase) >= 0 ||
                ver.IndexOf("WIN64", StringComparison.OrdinalIgnoreCase) >= 0 ||
                ver.IndexOf("WIN32", StringComparison.OrdinalIgnoreCase) >= 0 ||
                ver.IndexOf("CYGWIN", StringComparison.OrdinalIgnoreCase) >= 0 ||
                ver.IndexOf("MINGW", StringComparison.OrdinalIgnoreCase) >= 0)
                detectedOs = "Windows";
            else if (ver.IndexOf("Darwin", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     ver.IndexOf("macOS", StringComparison.OrdinalIgnoreCase) >= 0)
                detectedOs = "macOS";
            else if (ver.IndexOf("Linux", StringComparison.OrdinalIgnoreCase) >= 0)
                detectedOs = "Linux";

            HerculesHostOs = detectedOs;

            // Local bundled profile pointing at localhost/127.0.0.1 is always local
            bool endpointRemote = Config != null && (Config.IsRemoteProfile || Config.IsEndpointRemoteHost());
            if (!endpointRemote && Config != null && !string.IsNullOrWhiteSpace(Config.BundledHerculesDirectory))
            {
                IsRemoteHerculesHost = false;
                return;
            }

            bool osMismatch = (detectedOs == "Linux" && !localIsLinux)
                || (detectedOs == "Windows" && !localIsWindows)
                || (detectedOs == "macOS" && !localIsMac);

            bool pathMismatch = false;
            if (snapshot.Devices != null)
            {
                for (int i = 0; i < snapshot.Devices.Count; i++)
                {
                    var dev = snapshot.Devices[i];
                    // Only inspect file-backed storage/unit-record devices (never 3215-C consoles whose prefix is "/")
                    if (dev.Category != HerculesDeviceCategory.Dasd &&
                        dev.Category != HerculesDeviceCategory.TapeDrive &&
                        dev.Category != HerculesDeviceCategory.Printer &&
                        dev.Category != HerculesDeviceCategory.CardReader &&
                        dev.Category != HerculesDeviceCategory.CardPunch)
                        continue;

                    string res = dev.AttachedResource;
                    if (string.IsNullOrWhiteSpace(res)) continue;
                    string trimmed = res.Trim().Trim('"');
                    if (localIsWindows && trimmed.Length >= 3 && trimmed[0] == '/' && char.IsLetter(trimmed[1]))
                    {
                        pathMismatch = true;
                        break;
                    }
                    if (!localIsWindows && trimmed.Length >= 3 && char.IsLetter(trimmed[0]) && trimmed[1] == ':' && (trimmed[2] == '\\' || trimmed[2] == '/'))
                    {
                        pathMismatch = true;
                        break;
                    }
                }
            }

            IsRemoteHerculesHost = endpointRemote || osMismatch || pathMismatch;
        }

        private async Task CheckOrEnableShCmdOptOnceAsync(bool allowEnable)
        {
            if (Client == null || Client.IsSimulated)
                return;
            try
            {
                var check = await Client.SendCommandAsync("shcmdopt");
                if (check != null && check.Success && !string.IsNullOrEmpty(check.Output))
                {
                    bool disabled = check.Output.IndexOf("DISABLE", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (disabled && allowEnable)
                    {
                        var en = await Client.SendCommandAsync("shcmdopt enable");
                        ShCmdOptEnabled = en != null && en.Success &&
                            (en.Output ?? "").IndexOf("DISABLE", StringComparison.OrdinalIgnoreCase) < 0;
                    }
                    else
                    {
                        ShCmdOptEnabled = !disabled;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RoomDeviceManager] CheckOrEnableShCmdOptOnceAsync failed: {ex.Message}");
            }
        }

        private async Task VaryMasterConsoleAfterIplAsync()
        {
            var activeOs = MainframeOsProfiles.Parse(Config?.MainframeOs).Os;
            if (activeOs != MainframeOsType.Mvs38j && activeOs != MainframeOsType.Zos)
                return;

            bool isZos = activeOs == MainframeOsType.Zos || IsModernZMode;
            await Task.Delay(isZos ? 2000 : 18000);
            if (this == null || Client == null || Client.IsSimulated || MvsConsoleTerminal == null || !MvsConsoleTerminal.IsBuiltInConnected)
                return;

            // Terminal3279Unit already varied this console online when connecting — avoid duplicate v 010,console / mstcons / d t
            if (MvsConsoleTerminal.HoldsMasterConsole)
                return;

            string cuu = (string.IsNullOrWhiteSpace(MvsConsoleTerminal.CuuAddress) ? "0010" : MvsConsoleTerminal.CuuAddress)
                .ToUpperInvariant().PadLeft(4, '0');

            var telemetry = await Client.GetSilentTelemetryAsync();
            bool isOpen = false;
            if (telemetry.Success && telemetry.Devices != null)
            {
                foreach (var st in telemetry.Devices)
                {
                    if (string.Equals(st.CuuAddress, cuu, StringComparison.OrdinalIgnoreCase) && st.IsOpen)
                    {
                        isOpen = true;
                        break;
                    }
                }
            }
            if (!isOpen)
                return;

            if (!isZos)
            {
                string shortCuu = cuu.TrimStart('0');
                if (shortCuu.Length < 3) shortCuu = shortCuu.PadLeft(3, '0');
                await Client.SendCommandAsync($"/v {shortCuu},console");
                await Task.Delay(350);
                await Client.SendCommandAsync($"/v {shortCuu},mstcons");
            }
            await Task.Delay(500);
            if (MvsConsoleTerminal != null && MvsConsoleTerminal.IsBuiltInConnected)
            {
                if (isZos)
                    MvsConsoleTerminal.BuiltInSession?.SendClear();
                else
                    MvsConsoleTerminal.BuiltInSession?.SendEnter();
            }
            if (!isZos)
            {
                await Task.Delay(400);
                await Client.SendCommandAsync("/d t");
            }
        }

        public void ShutdownAllSessions()
        {
            if (MvsConsoleTerminal != null)
                MvsConsoleTerminal.DisconnectBuiltInJ3270Immediate();

            if (Terminals != null)
            {
                foreach (var t in Terminals)
                {
                    if (t != null)
                        t.DisconnectBuiltInJ3270Immediate();
                }
            }

            if (Printers != null)
            {
                foreach (var p in Printers)
                {
                    if (p != null)
                        p.DisconnectBuiltInSockDev();
                }
            }

            if (ClusterPrinters != null)
            {
                foreach (var cp in ClusterPrinters)
                {
                    if (cp != null)
                        cp.DisconnectBuiltIn3287();
                }
            }
        }

        private void OnApplicationQuit()
        {
            ShutdownAllSessions();
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();
#endif

        /// <summary>
        /// Guards against Windows shortcut launches that pass a hidden/minimized nCmdShow into WinMain,
        /// ensuring Unity's UnityWndClass main window is always visible and brought to the foreground.
        /// </summary>
        private static void EnsureMainWindowVisible()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            try
            {
                uint myPid = GetCurrentProcessId();
                IntPtr foundHwnd = IntPtr.Zero;
                var clsBuf = new System.Text.StringBuilder(64);

                EnumWindows((hWnd, lParam) =>
                {
                    GetWindowThreadProcessId(hWnd, out uint pid);
                    if (pid != myPid) return true;
                    clsBuf.Clear();
                    if (GetClassName(hWnd, clsBuf, clsBuf.Capacity) > 0 &&
                        string.Equals(clsBuf.ToString(), "UnityWndClass", StringComparison.OrdinalIgnoreCase))
                    {
                        foundHwnd = hWnd;
                        return false;
                    }
                    return true;
                }, IntPtr.Zero);

                if (foundHwnd != IntPtr.Zero)
                {
                    bool visible = IsWindowVisible(foundHwnd);
                    bool iconic = IsIconic(foundHwnd);
                    if (!visible || iconic)
                    {
                        const int SW_SHOWNORMAL = 1;
                        const int SW_RESTORE = 9;
                        ShowWindow(foundHwnd, iconic ? SW_RESTORE : SW_SHOWNORMAL);
                        SetForegroundWindow(foundHwnd);
                        Debug.Log($"[ComputerRoom] EnsureMainWindowVisible forced UnityWndClass visible (was visible={visible}, iconic={iconic}).");
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ComputerRoom] EnsureMainWindowVisible notice: {ex.Message}");
            }
#endif
        }
    }
}
