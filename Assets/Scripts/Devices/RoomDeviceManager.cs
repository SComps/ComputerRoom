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
    public class RoomDeviceManager : MonoBehaviour
    {
        public static RoomDeviceManager Instance { get; private set; }

        [Header("Scene Device References")]
        public RoomArchitectureScaler RoomScaler;
        public MainframeUnit Mainframe;
        public OperatorConsoleUnit OperatorConsole;
        public Terminal3279Unit MvsConsoleTerminal;
        public CardReaderPunchUnit CardUnit;
        public Printer1403Unit Printer1403;
        public List<Printer1403Unit> Printers = new List<Printer1403Unit>();
        public List<TapeDriveUnit> TapeDrives = new List<TapeDriveUnit>();
        public List<Terminal3279Unit> Terminals = new List<Terminal3279Unit>();
        public List<DasdUnit> DasdUnits = new List<DasdUnit>();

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
        public string StartupFailureMessage { get; private set; } = "";

        private float _telemetryTimer;
        private bool _isPollingTelemetry;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Application.runInBackground = true;

            if (Printer1403 != null && !Printers.Contains(Printer1403))
                Printers.Insert(0, Printer1403);

            Config = RoomConfigService.Load();
            RebuildServices();
        }

        private async void Start()
        {
            if (FindAnyObjectByType<ComputerRoomCat>() == null)
            {
                var catGo = new GameObject("Patch");
                catGo.AddComponent<ComputerRoomCat>();
            }

            if (Config.FirstRunCompleted && Config.AutoSyncHerculesOnStart)
            {
                await RunStartupConnectionFlowAsync();
            }
        }

        public async Task RunStartupConnectionFlowAsync()
        {
            StartupFailed = false;
            StartupFailureMessage = "";

            string host = Config.GetHerculesHost();
            bool isLocal = host == "127.0.0.1" || string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase);

            if (!Config.UseOfflineSimulation && isLocal && BundledTk5Launcher.IsValidTk5Directory(Config.BundledHerculesDirectory))
            {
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
                    maxWaitSeconds: 30);

                if (!launch.Success)
                {
                    IsStartingUp = false;
                    StartupFailed = true;
                    StartupFailureMessage = launch.Message;
                    StatusMessageChanged?.Invoke("Hercules startup timed out.");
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

        private void Update()
        {
            if (_isPollingTelemetry || Client == null || Client.IsSimulated || LatestSnapshot == null || !LatestSnapshot.Connected)
                return;

            _telemetryTimer += Time.unscaledDeltaTime;
            if (_telemetryTimer < 1.5f)
                return;
            _telemetryTimer = 0f;

            _ = PollLiveTelemetryAsync();
        }

        private async Task PollLiveTelemetryAsync()
        {
            if (_isPollingTelemetry || Client == null || Client.IsSimulated)
                return;

            _isPollingTelemetry = true;
            try
            {
                // Uses Hercules' silent /cgi-bin/registers/psw and /cgi-bin/debug/device/list endpoints
                // so zero lines are written to the 0009 Hercules console syslog!
                var telemetry = await Client.GetSilentTelemetryAsync();
                if (!telemetry.Success)
                    return;

                var byCuu = new Dictionary<string, HerculesSilentDeviceState>(telemetry.Devices.Count);
                bool anyDeviceBusy = false;
                bool anyPrinterBusy = false;
                bool anyCardBusy = false;

                foreach (var d in telemetry.Devices)
                {
                    byCuu[d.CuuAddress] = d;
                    if (d.IsBusy)
                    {
                        anyDeviceBusy = true;
                        if (d.DeviceClass == "PRT")
                            anyPrinterBusy = true;
                        else if (d.DeviceClass == "RDR" || d.DeviceClass == "PCH")
                            anyCardBusy = true;
                    }
                }

                if (Mainframe != null)
                    Mainframe.ReportSilentPsw(telemetry.PswText, telemetry.PswBits, telemetry.IsCpuWait, anyDeviceBusy);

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

                if (CardUnit != null && anyCardBusy)
                    CardUnit.PlayCardFeedSound();

                foreach (var td in TapeDrives)
                {
                    if (td != null && byCuu.TryGetValue(td.CuuAddress, out var st) && st.IsBusy)
                        td.TriggerActivity(2.2f);
                }

                foreach (var dasd in DasdUnits)
                {
                    if (dasd == null || dasd.BoundVolumes == null) continue;
                    foreach (var v in dasd.BoundVolumes)
                    {
                        if (byCuu.TryGetValue(v.CuuAddress, out var st) && st.IsBusy)
                        {
                            dasd.TriggerActivity(1.8f);
                            break;
                        }
                    }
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
                Client = new HttpHerculesClient(
                    Config.HerculesBaseUrl,
                    Config.BasicAuthUsername,
                    Config.BasicAuthPassword,
                    Config.HttpTimeoutSeconds);
            }
        }

        public async Task<HerculesSystemSnapshot> DiscoverAndSyncDevicesAsync()
        {
            RebuildServices();
            StatusMessageChanged?.Invoke($"Connecting to {Client.EndpointUrl}...");

            HerculesSystemSnapshot snapshot = await Client.DiscoverConfigurationAsync();

            // Newly started Hercules (e.g. bundled TK5) can take a few extra seconds for
            // its HTTP CGI handler to respond cleanly; retry before falling back to offline mode.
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
            // Disconnect any existing j3270 sockets from the previous Hercules host so
            // switching instances (e.g. remote -> bundled TK5) reconnects live without restarting.
            ShutdownAllSessions();
            Config = updated;
            RoomConfigService.Save(Config);
            RebuildServices();
        }

        private void ApplySnapshotToRoom(HerculesSystemSnapshot snapshot)
        {
            if (snapshot == null)
                return;

            if (Mainframe != null && !string.IsNullOrEmpty(snapshot.ArchMode))
            {
                Mainframe.ActiveArchMode = snapshot.ArchMode;
                Mainframe.RefreshDymoLabel();
            }

            // Bind Hercules Console (3215/1052, defaulting to 0009 if not explicitly defined)
            // and MVS 3270 Master Console (0010 / GROUP=CONSOLE)
            var consoles = snapshot.GetByCategory(HerculesDeviceCategory.Console);
            if (OperatorConsole != null)
            {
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

            if (MvsConsoleTerminal != null)
            {
                HerculesDeviceInfo mvsCon = null;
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
                if (mvsCon != null)
                    MvsConsoleTerminal.BindHerculesDevice(mvsCon);
            }

            // When connected to a live Hercules instance, never show fake unbound placeholder cabinets
            // (such as the scene's default 0101-0103 / 0310-0313 tape slots).
            bool showUnboundShowcase = snapshot.IsSimulated && Config.KeepShowcaseLayoutWhenSynced;

            // Bind Printers — prioritize 1403 (especially 000E) as the main printer, and give each printer its own cabinet
            var printers = snapshot.GetByCategory(HerculesDeviceCategory.Printer);
            printers.Sort(ComparePrinterPriority);

            if (Printer1403 != null && !Printers.Contains(Printer1403))
                Printers.Insert(0, Printer1403);

            if (Printer1403 != null)
            {
                while (Printers.Count < printers.Count)
                {
                    int extraIdx = Printers.Count - 1; // 0-based index for additional printer cabinets
                    int row = extraIdx / 4;
                    int col = extraIdx % 4;
                    float x = -2.2f - col * 1.70f;
                    float z = -5.8f + row * 1.95f;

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

                    if (i < printers.Count)
                    {
                        unit.gameObject.SetActive(true);
                        unit.gameObject.name = $"IBM_{printers[i].DeviceType}_Printer_{printers[i].CuuAddress}";
                        unit.UnitId = $"PRINTER-{printers[i].CuuAddress}";
                        unit.BoundPrinters = new List<HerculesDeviceInfo> { printers[i] };
                        unit.BindHerculesDevice(printers[i]);
                    }
                    else
                    {
                        unit.gameObject.SetActive(i == 0 && (printers.Count == 0 || showUnboundShowcase));
                    }
                }
            }

            // Bind Card Readers & Punches
            var readers = snapshot.GetByCategory(HerculesDeviceCategory.CardReader);
            var punches = snapshot.GetByCategory(HerculesDeviceCategory.CardPunch);
            if (CardUnit != null)
            {
                CardUnit.BoundReaders = readers;
                CardUnit.BoundPunches = punches;
                if (readers.Count > 0) CardUnit.ReaderCuu = readers[0].CuuAddress;
                if (punches.Count > 0) CardUnit.PunchCuu = punches[0].CuuAddress;
                CardUnit.RefreshDymoLabel();
            }

            // Bind Tape Drives (up to all slots in room)
            var tapes = snapshot.GetByCategory(HerculesDeviceCategory.TapeDrive);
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

            // Bind 3279 Terminals & auto-connect built-in j3270 sessions to mirror live screens on 3D CRTs
            var terms = snapshot.GetByCategory(HerculesDeviceCategory.Terminal3270);
            for (int i = 0; i < Terminals.Count; i++)
            {
                var unit = Terminals[i];
                if (unit == null) continue;

                if (i < terms.Count)
                {
                    unit.gameObject.SetActive(true);
                    unit.BindHerculesDevice(terms[i]);
                }
                else
                {
                    unit.gameObject.SetActive(showUnboundShowcase);
                }
            }

            if (Config.AutoConnectJ3270OnStart && snapshot.Connected && !snapshot.IsSimulated)
                _ = AutoConnectTerminalsAsync();

            // Group DASD volumes by DeviceType (3350, 3380, 3390, 2314, etc.) so each model gets its own authentic cabinet!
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
                for (int j = 0; j < vols.Count; j += 2)
                {
                    var pair = new List<HerculesDeviceInfo> { vols[j] };
                    if (j + 1 < vols.Count)
                        pair.Add(vols[j + 1]);
                    cabinetGroups.Add(pair);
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

            if (RoomScaler != null && neededCabinets > 0)
            {
                int rows = Mathf.CeilToInt(neededCabinets / 6f);
                float reqDepth = Mathf.Max(16f, 14f + rows * 2.4f);
                float reqWidth = Mathf.Max(18f, 18f);
                RoomScaler.EnsureMinimumSize(reqWidth, reqDepth);
            }

            for (int i = 0; i < DasdUnits.Count; i++)
            {
                var unit = DasdUnits[i];
                if (unit == null) continue;

                if (i < cabinetGroups.Count)
                {
                    unit.gameObject.SetActive(true);
                    unit.BindVolumes(cabinetGroups[i]);
                }
                else
                {
                    unit.gameObject.SetActive(showUnboundShowcase);
                }
            }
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

            for (int i = 0; i < Terminals.Count; i++)
            {
                var unit = Terminals[i];
                if (unit == null || !unit.gameObject.activeInHierarchy || unit.IsBuiltInConnected)
                    continue;

                await unit.ConnectBuiltInJ3270Async();
                await Task.Delay(200);
            }
        }

        private async Task VaryMasterConsoleAfterIplAsync()
        {
            // When TK5 has just started, MVS takes ~15-25s to complete IPL and start DIDOCS.
            // Re-issue /v 010,console,auth=all once MVS is up so 0010 activates automatically.
            await Task.Delay(18000);
            if (this == null || Client == null || Client.IsSimulated || MvsConsoleTerminal == null || !MvsConsoleTerminal.IsBuiltInConnected)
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

            string shortCuu = cuu.TrimStart('0');
            if (shortCuu.Length < 3) shortCuu = shortCuu.PadLeft(3, '0');
            await Client.SendCommandAsync($"/v {shortCuu},console,auth=all");
            await Task.Delay(500);
            if (MvsConsoleTerminal != null && MvsConsoleTerminal.IsBuiltInConnected)
            {
                MvsConsoleTerminal.BuiltInSession?.SendEnter();
            }
            await Task.Delay(400);
            await Client.SendCommandAsync("/d t");
        }

        public void ShutdownAllSessions()
        {
            if (MvsConsoleTerminal != null)
                MvsConsoleTerminal.DisconnectBuiltInJ3270();

            if (Terminals == null) return;
            foreach (var t in Terminals)
            {
                if (t != null)
                    t.DisconnectBuiltInJ3270();
            }
        }

        private void OnApplicationQuit()
        {
            ShutdownAllSessions();
        }
    }
}
