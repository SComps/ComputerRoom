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
        public MainframeUnit Mainframe;
        public OperatorConsoleUnit OperatorConsole;
        public CardReaderPunchUnit CardUnit;
        public Printer1403Unit Printer1403;
        public List<TapeDriveUnit> TapeDrives = new List<TapeDriveUnit>();
        public List<Terminal3279Unit> Terminals = new List<Terminal3279Unit>();

        public RoomConfig Config { get; private set; }
        public IHerculesClient Client { get; private set; }
        public TapeLibraryService TapeService { get; private set; }
        public CardDeckService CardService { get; private set; }
        public PrinterOutputService PrinterService { get; private set; }
        public HerculesSystemSnapshot LatestSnapshot { get; private set; }

        public event Action<HerculesSystemSnapshot> SnapshotUpdated;
        public event Action<string> StatusMessageChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            Config = RoomConfigService.Load();
            RebuildServices();
        }

        private async void Start()
        {
            if (Config.AutoSyncHerculesOnStart)
                await DiscoverAndSyncDevicesAsync();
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
            Config = updated;
            RoomConfigService.Save(Config);
            RebuildServices();
        }

        private void ApplySnapshotToRoom(HerculesSystemSnapshot snapshot)
        {
            if (snapshot == null)
                return;

            if (Mainframe != null && !string.IsNullOrEmpty(snapshot.ArchMode))
                Mainframe.ActiveArchMode = snapshot.ArchMode;

            // Bind Console (3215 / 3270 GROUP=CONSOLE)
            var consoles = snapshot.GetByCategory(HerculesDeviceCategory.Console);
            if (OperatorConsole != null)
            {
                OperatorConsole.BoundConsoles = consoles;
                if (consoles.Count > 0)
                    OperatorConsole.BindHerculesDevice(consoles[0]);
            }

            // Bind 1403 / 3211 Printers
            var printers = snapshot.GetByCategory(HerculesDeviceCategory.Printer);
            if (Printer1403 != null)
            {
                Printer1403.BoundPrinters = printers;
                if (printers.Count > 0)
                    Printer1403.BindHerculesDevice(printers[0]);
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
                    unit.gameObject.SetActive(Config.KeepShowcaseLayoutWhenSynced);
                }
            }

            // Bind 3279 Terminals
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
                    unit.gameObject.SetActive(Config.KeepShowcaseLayoutWhenSynced);
                }
            }
        }
    }
}
