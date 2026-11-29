using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ComputerRoom.Core;
using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// IBM 3494 Tape Library Dataserver housing internal Hercules 3590/3490/3480 drives.
    /// Implements a self-contained Virtual Library Manager subsystem that monitors Hercules
    /// console/syslog for IBM mount WTOs (IEF233A / IEF233D / IEC501A / IEC501E) and issues
    /// `devinit <cuu> "<path>"` automatically (or on operator confirmation).
    /// </summary>
    public class TapeLibrary3494Unit : BaseDeviceUnit
    {
        public List<HerculesDeviceInfo> InternalDrives = new List<HerculesDeviceInfo>();
        public List<string> ActivityLog = new List<string>();
        public bool AutoMountEnabled = true;

        private Renderer _lcdRenderer;
        private Renderer _statusLedRenderer;
        private MaterialPropertyBlock _ledMpb;
        private bool _lastLedBusy = true;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private AudioSource _accessorSource;
        private float _robotBusyTimer;
        private float _syslogPollTimer;
        private bool _pollInFlight;
        private readonly HashSet<string> _handledMountLines = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Matches: *IEF233A M 0580,TAPE01,,JOB1,STEP1   or   IEC501A M 580,PRIVAT,SL,,JOB1
        private static readonly Regex MountWtoRegex = new Regex(
            @"\b(IEF233[AD]|IEC501[AE])\s+M\s+([0-9A-Fa-f]{3,4}),([A-Za-z0-9@#$]{1,8})",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        protected override Vector3 DymoLabelLocalPosition => new Vector3(-0.46f, 1.78f, 0.520f);
        protected override string DymoLabelText => $"3494  ({InternalDrives.Count}x 3590)";

        public override string DisplayName => $"IBM 3494 Tape Library ({InternalDrives.Count} internal drives)";

        public override string StatusSummary
        {
            get
            {
                int mounted = 0;
                for (int i = 0; i < InternalDrives.Count; i++)
                    if (InternalDrives[i].HasMediaMounted) mounted++;
                string mode = AutoMountEnabled ? "AUTO-MOUNT" : "MANUAL";
                string busy = _robotBusyTimer > 0f ? "ROBOT ACTIVE • " : "";
                return $"{busy}{mode} • {mounted}/{InternalDrives.Count} 3590 drives loaded • Click for Library Manager";
            }
        }

        public void InitializeVisual()
        {
            if (VisualRoot != null)
                return;

            var vis = ModernZModelBuilder.Build3494TapeLibraryVisual(transform, out _lcdRenderer, out _statusLedRenderer);
            VisualRoot = vis.transform;

            var col = GetComponent<BoxCollider>();
            if (col == null) col = gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0.01f, 0.94f, 0.0f);
            col.size = new Vector3(1.90f, 1.90f, 1.15f);

            _accessorSource = gameObject.AddComponent<AudioSource>();
            _accessorSource.spatialBlend = 0.9f;
            _accessorSource.rolloffMode = AudioRolloffMode.Logarithmic;
            _accessorSource.minDistance = 1.2f;
            _accessorSource.maxDistance = 10f;
            _accessorSource.playOnAwake = false;
            _accessorSource.loop = false;

            AppendLog("3494 Library Manager initialized (Virtual devinit subsystem ready).");
            RefreshDymoLabel();
        }

        public void BindInternalDrives(List<HerculesDeviceInfo> drives)
        {
            InternalDrives = drives ?? new List<HerculesDeviceInfo>();
            CuuAddress = InternalDrives.Count > 0 ? InternalDrives[0].CuuAddress : "0580";
            DeviceModel = InternalDrives.Count > 0 ? InternalDrives[0].DeviceType : "3590";
            RefreshDymoLabel();
        }

        public void AppendLog(string message)
        {
            string entry = $"[{DateTime.Now:HH:mm:ss}] {message}";
            ActivityLog.Add(entry);
            if (ActivityLog.Count > 40)
                ActivityLog.RemoveAt(0);
        }

        public void TriggerRoboticsFeedback()
        {
            _robotBusyTimer = 2.4f;
            if (_accessorSource != null && MainframeAudioSynth.CardFeed != null)
            {
                float vol = 0.20f * RoomAudioMix.PrintersVolume;
                if (vol > 0.001f)
                {
                    _accessorSource.pitch = 0.62f; // Muffled internal robotic accessor whirr
                    _accessorSource.PlayOneShot(MainframeAudioSynth.CardFeed, vol);
                }
            }
        }

        public async Task<string> MountCartridgeAsync(string cuu, string tapeFilePath)
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || mgr.Client == null || mgr.TapeService == null)
                return "Hercules client not ready.";

            TriggerRoboticsFeedback();
            var res = await mgr.TapeService.MountTapeAsync(mgr.Client, cuu, tapeFilePath);
            if (res.Success)
            {
                AppendLog($"Mounted {Path.GetFileName(tapeFilePath)} -> drive {cuu} (devinit OK)");
                _ = mgr.DiscoverAndSyncDevicesAsync();
                return $"3494 loaded {Path.GetFileName(tapeFilePath)} into {cuu}.";
            }
            AppendLog($"Mount FAILED for {cuu}: {res.ErrorMessage}");
            return $"Mount failed: {res.ErrorMessage}";
        }

        public async Task<string> DismountDriveAsync(string cuu)
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || mgr.Client == null || mgr.TapeService == null)
                return "Hercules client not ready.";

            TriggerRoboticsFeedback();
            var res = await mgr.TapeService.DismountTapeAsync(mgr.Client, cuu);
            if (res.Success)
            {
                AppendLog($"Returned cartridge from drive {cuu} to vault (devinit *)");
                _ = mgr.DiscoverAndSyncDevicesAsync();
                return $"3494 unloaded drive {cuu}.";
            }
            AppendLog($"Dismount FAILED for {cuu}: {res.ErrorMessage}");
            return $"Dismount failed: {res.ErrorMessage}";
        }

        private void Update()
        {
            if (_robotBusyTimer > 0f)
                _robotBusyTimer = Mathf.Max(0f, _robotBusyTimer - Time.deltaTime);

            if (_statusLedRenderer != null)
            {
                bool busy = _robotBusyTimer > 0f;
                if (busy || _lastLedBusy)
                {
                    _lastLedBusy = busy;
                    bool flash = !busy || ((Time.time * 10f) % 1f < 0.55f);
                    Color c = busy
                        ? (flash ? new Color(1.0f, 0.78f, 0.16f) : new Color(0.20f, 0.95f, 0.35f))
                        : new Color(0.18f, 0.92f, 0.36f);
                    if (_ledMpb == null) _ledMpb = new MaterialPropertyBlock();
                    _statusLedRenderer.GetPropertyBlock(_ledMpb);
                    _ledMpb.SetColor(BaseColorId, c);
                    _ledMpb.SetColor(EmissionColorId, c * (busy ? 2.4f : 1.3f));
                    _statusLedRenderer.SetPropertyBlock(_ledMpb);
                }
            }

            // Poll Hercules syslog for IEF233A / IEC501A tape mount requests when Auto-Mount is enabled
            if (AutoMountEnabled && InternalDrives.Count > 0 && !_pollInFlight)
            {
                _syslogPollTimer += Time.unscaledDeltaTime;
                if (_syslogPollTimer >= 2.8f)
                {
                    _syslogPollTimer = 0f;
                    _ = PollSyslogForMountRequestsAsync();
                }
            }
        }

        private async Task PollSyslogForMountRequestsAsync()
        {
            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || mgr.Client == null || mgr.Client.IsSimulated || mgr.TapeService == null)
                return;

            _pollInFlight = true;
            try
            {
                string log = await mgr.Client.GetSyslogAsync(40);
                if (string.IsNullOrWhiteSpace(log))
                    return;

                var lines = log.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var raw in lines)
                {
                    string line = raw.Trim();
                    var m = MountWtoRegex.Match(line);
                    if (!m.Success)
                        continue;

                    if (_handledMountLines.Contains(line))
                        continue;

                    string msgId = m.Groups[1].Value.ToUpperInvariant();
                    string cuu = m.Groups[2].Value.ToUpperInvariant().PadLeft(4, '0');
                    string volser = m.Groups[3].Value.ToUpperInvariant();

                    // Only handle drives that belong to this 3494 library
                    bool ownsDrive = false;
                    for (int i = 0; i < InternalDrives.Count; i++)
                    {
                        if (string.Equals(InternalDrives[i].CuuAddress, cuu, StringComparison.OrdinalIgnoreCase))
                        {
                            ownsDrive = true;
                            break;
                        }
                    }
                    if (!ownsDrive)
                        continue;

                    _handledMountLines.Add(line);
                    var tape = FindCartridgeForVolser(mgr.TapeService, volser);
                    if (tape != null)
                    {
                        AppendLog($"{msgId} M {cuu},{volser} -> Auto-mounting {tape.FileName}");
                        await MountCartridgeAsync(cuu, tape.FullPath);
                    }
                    else
                    {
                        AppendLog($"{msgId} M {cuu},{volser} -> Cartridge not found in vault");
                    }
                }
            }
            catch { }
            finally
            {
                _pollInFlight = false;
            }
        }

        private static TapeFileInfo FindCartridgeForVolser(TapeLibraryService service, string requestedVolser)
        {
            var tapes = service.ListTapes();
            if (tapes == null || tapes.Count == 0)
                return null;

            bool isScratch = requestedVolser == "PRIVAT" || requestedVolser == "SCRTCH";
            if (isScratch)
            {
                foreach (var t in tapes)
                {
                    if (t.FileName.IndexOf("SCR", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        string.IsNullOrEmpty(t.VolumeLabel))
                        return t;
                }
                return tapes[0];
            }

            foreach (var t in tapes)
            {
                if (!string.IsNullOrEmpty(t.VolumeLabel) &&
                    string.Equals(t.VolumeLabel, requestedVolser, StringComparison.OrdinalIgnoreCase))
                    return t;
            }
            foreach (var t in tapes)
            {
                string stem = Path.GetFileNameWithoutExtension(t.FileName);
                if (string.Equals(stem, requestedVolser, StringComparison.OrdinalIgnoreCase))
                    return t;
            }
            return null;
        }
    }
}
