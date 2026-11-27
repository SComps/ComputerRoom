using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using ComputerRoom.Core;
using j3270;
using UnityEngine;

namespace ComputerRoom.Devices
{
    public class Printer1403Unit : BaseDeviceUnit
    {
        [Header("IBM 1403 Line Printer / 3287 Cluster Printer")]
        public bool IsClusterPrinter3287 = false;
        public Renderer ReadyLedRenderer;
        public List<HerculesDeviceInfo> BoundPrinters = new List<HerculesDeviceInfo>();

        private Transform _greenbarStack;
        private Vector3 _greenbarBasePos;
        private Transform _dotMatrixHead;
        private Vector3 _dotMatrixHeadBasePos;
        private int _lastTotalIo = -1;
        private float _printActivityTimer;
        private AudioSource _printSource;

        // Spool file growth watcher (zero Hercules HTTP overhead; drives realistic LPM print duration)
        private string _resolvedSpoolPath;
        private long _lastSpoolLength = -1;
        private float _spoolPollTimer;
        private float _startupQuietUntil;
        private const float MaxQueuedPrintSeconds = 15f;

        // Built-in TN3270 / TN3270E IBM-3287-1 receiver for cluster printers
        private Pr3287Session _pr3287Session;
        private bool _isConnecting3287;
        private readonly object _pending3287Lock = new object();
        private int _pending3287Lines;
        private readonly System.Text.StringBuilder _live3287Buffer = new System.Text.StringBuilder(4096);
        public int Total3287LinesReceived { get; private set; }

        public bool Is3287Connected => _pr3287Session != null && _pr3287Session.IsConnected;
        public string Pr3287StatusText => _pr3287Session != null ? _pr3287Session.StatusMessage : "Disconnected";

        public string Get3287LiveBufferText()
        {
            lock (_pending3287Lock)
            {
                if (_live3287Buffer.Length == 0)
                    return $"[IBM 3287 Cluster Printer — TN3270E LU {Resolve3287LuName()}]\n" +
                           $"Status: {(Is3287Connected ? "Connected & waiting for host print data" : Pr3287StatusText)}\n\n" +
                           "Print output sent by MVS / VTAM to this 3287 LU will appear here live.";
                return _live3287Buffer.ToString();
            }
        }

        public void Clear3287Buffer()
        {
            lock (_pending3287Lock)
            {
                _live3287Buffer.Clear();
                Total3287LinesReceived = 0;
            }
        }

        public string Save3287BufferToDisk()
        {
            string text;
            lock (_pending3287Lock)
                text = _live3287Buffer.ToString();

            if (string.IsNullOrEmpty(text))
                return "No 3287 print data to save yet.";

            try
            {
                string outDir = RoomDeviceManager.Instance?.Config?.PrinterOutputDirectory;
                if (string.IsNullOrWhiteSpace(outDir))
                    outDir = Application.persistentDataPath;
                if (!Directory.Exists(outDir))
                    Directory.CreateDirectory(outDir);
                string cuu = string.IsNullOrWhiteSpace(CuuAddress) ? "00C7" : CuuAddress.ToUpperInvariant();
                string path = Path.Combine(outDir, $"prt_{cuu}.txt");
                File.WriteAllText(path, text);
                return $"Saved to {path}";
            }
            catch (Exception ex)
            {
                return $"Save failed: {ex.Message}";
            }
        }

        protected override Vector3 DymoLabelLocalPosition => IsClusterPrinter3287
            ? new Vector3(0.22f, 0.885f, 0.214f)
            : new Vector3(-0.55f, 0.985f, 0.398f);

        protected override string DymoLabelText => $"{CuuAddress}  {DeviceModel}";

        public bool IsPrinting => _printActivityTimer > 0f;
        public override string DisplayName => $"{UnitDisplayName} [{CuuAddress}]";

        public static bool IsClusterDeviceType(string deviceType) =>
            HerculesDevlistParser.IsClusterPrinterDeviceType(deviceType);

        public override string StatusSummary
        {
            get
            {
                if (BoundDeviceInfo != null)
                {
                    if (IsClusterPrinter3287)
                    {
                        string luLabel = Resolve3287LuName();
                        string state = IsPrinting ? "PRINTING" : (Is3287Connected ? $"3287 LIVE (LU {luLabel})" : $"Online (LU {luLabel})");
                        return $"{state} • IBM {DeviceModel} ({CuuAddress}) • Click to inspect output";
                    }
                    string target = !string.IsNullOrWhiteSpace(BoundDeviceInfo.AttachedResource) && BoundDeviceInfo.AttachedResource != "*"
                        ? System.IO.Path.GetFileName(BoundDeviceInfo.AttachedResource)
                        : "Spool / Cluster";
                    return $"{(IsPrinting ? "PRINTING" : "Online")} • IBM {DeviceModel} ({target}) • Click to inspect output";
                }
                return IsClusterPrinter3287
                    ? "IBM 3287 Tabletop Cluster Printer — Click to inspect terminal printouts"
                    : "IBM 1403 Line Printer — Click to inspect greenbar output & printer queues";
            }
        }

        public override void BindHerculesDevice(HerculesDeviceInfo info)
        {
            if (info != null)
            {
                string model = (info.DeviceType ?? (IsClusterPrinter3287 ? "3287" : "1403")).ToUpperInvariant();
                if (model.StartsWith("1403"))
                    UnitDisplayName = "IBM 1403 Line Printer";
                else if (model.StartsWith("3211"))
                    UnitDisplayName = "IBM 3211 Line Printer";
                else if (model.StartsWith("3203"))
                    UnitDisplayName = "IBM 3203 Line Printer";
                else if (IsClusterDeviceType(model))
                    UnitDisplayName = $"IBM {model} Cluster Printer";
                else
                    UnitDisplayName = $"IBM {model} Printer";
            }
            base.BindHerculesDevice(info);
            _printActivityTimer = 0f;
            _startupQuietUntil = Time.unscaledTime + 5.0f;
            RefreshSpoolFileBaseline();
        }

        private void Awake()
        {
            _startupQuietUntil = Time.unscaledTime + 5.0f;
            RebindVisualReferences();
            _printSource = MainframeAudioSynth.CreateSpatialLoop(gameObject, MainframeAudioSynth.Printer1403, 0.34f, 11f);
        }

        public void RebindVisualReferences()
        {
            if (VisualRoot != null)
            {
                _greenbarStack = VisualRoot.Find("GreenbarStack");
                if (_greenbarStack != null)
                    _greenbarBasePos = _greenbarStack.localPosition;

                _dotMatrixHead = VisualRoot.Find("DotMatrixPrintHead");
                if (_dotMatrixHead != null)
                    _dotMatrixHeadBasePos = _dotMatrixHead.localPosition;
            }
        }

        private float GetAuthenticLinesPerSecond()
        {
            string model = (DeviceModel ?? "").ToUpperInvariant();
            if (IsClusterPrinter3287 || IsClusterDeviceType(model))
                return 2.5f;   // IBM 3287 dot-matrix cluster printer (~80-120 cps)
            if (model.StartsWith("3211"))
                return 33.3f;  // IBM 3211 high-speed train printer (2,000 LPM)
            if (model.StartsWith("3203"))
                return 20.0f;  // IBM 3203 (1,200 LPM)
            return 18.3f;      // IBM 1403-N1 chain printer (1,100 LPM)
        }

        private string ResolveSpoolFilePath()
        {
            if (BoundDeviceInfo == null || !BoundDeviceInfo.HasMediaMounted)
                return null;

            string attached = BoundDeviceInfo.AttachedResource;
            if (string.IsNullOrWhiteSpace(attached) || attached == "*")
                return null;

            try
            {
                if (File.Exists(attached))
                    return Path.GetFullPath(attached);

                var cfg = RoomDeviceManager.Instance?.Config;
                if (cfg != null)
                {
                    string rel = attached.Replace('/', Path.DirectorySeparatorChar);
                    if (!string.IsNullOrWhiteSpace(cfg.BundledHerculesDirectory))
                    {
                        string candidate = Path.Combine(cfg.BundledHerculesDirectory, rel);
                        if (File.Exists(candidate))
                            return Path.GetFullPath(candidate);
                    }
                    if (!string.IsNullOrWhiteSpace(cfg.PrinterOutputDirectory))
                    {
                        string byName = Path.Combine(cfg.PrinterOutputDirectory, Path.GetFileName(rel));
                        if (File.Exists(byName))
                            return Path.GetFullPath(byName);
                    }
                }
            }
            catch { }

            return null;
        }

        private void RefreshSpoolFileBaseline()
        {
            _resolvedSpoolPath = ResolveSpoolFilePath();
            _lastSpoolLength = -1;
            if (!string.IsNullOrEmpty(_resolvedSpoolPath))
            {
                try
                {
                    if (File.Exists(_resolvedSpoolPath))
                        _lastSpoolLength = new FileInfo(_resolvedSpoolPath).Length;
                }
                catch { }
            }
        }

        private void PollSpoolFileGrowth()
        {
            if (string.IsNullOrEmpty(_resolvedSpoolPath))
            {
                _resolvedSpoolPath = ResolveSpoolFilePath();
                if (string.IsNullOrEmpty(_resolvedSpoolPath))
                    return;
            }

            try
            {
                var fi = new FileInfo(_resolvedSpoolPath);
                if (!fi.Exists)
                {
                    _lastSpoolLength = -1;
                    return;
                }

                long len = fi.Length;
                if (_lastSpoolLength < 0)
                {
                    _lastSpoolLength = len;
                    return;
                }

                if (len < _lastSpoolLength)
                {
                    // File was truncated/rotated by Hercules or user
                    _lastSpoolLength = len;
                    return;
                }

                long deltaBytes = len - _lastSpoolLength;
                if (deltaBytes <= 0)
                    return;

                // Start fresh on room entry: silently absorb initial startup spool/hardcopy lines
                if (Time.unscaledTime < _startupQuietUntil)
                {
                    _lastSpoolLength = len;
                    return;
                }

                int lines = CountAppendedLines(_resolvedSpoolPath, _lastSpoolLength, deltaBytes);
                _lastSpoolLength = len;

                // Estimate a satisfying, realistic print duration without ever running "stupidly long":
                // ~2s for tiny snippets, ~6-9s for normal JCL jobs, smoothly tapering to a 15s max cap for huge dumps.
                float lps = GetAuthenticLinesPerSecond();
                float rawSeconds = lines / lps;
                float estimatedSeconds = rawSeconds <= 6f
                    ? Mathf.Max(1.6f, rawSeconds)
                    : 6f + Mathf.Log(1f + (rawSeconds - 6f)) * 2.6f;
                estimatedSeconds = Mathf.Clamp(estimatedSeconds, 1.6f, MaxQueuedPrintSeconds);
                _printActivityTimer = Mathf.Min(MaxQueuedPrintSeconds, _printActivityTimer + estimatedSeconds);

                if (!IsClusterPrinter3287)
                    ComputerRoomCat.StartleIfNappingOn("PRINTER_1403");
            }
            catch { }
        }

        private static int CountAppendedLines(string path, long offset, long deltaBytes)
        {
            // For huge dumps (>256 KB), estimate lines (~85 bytes/line) without reading megabytes on main thread
            if (deltaBytes > 262144)
                return Mathf.Max(1, (int)(deltaBytes / 85));

            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    fs.Seek(offset, SeekOrigin.Begin);
                    int toRead = (int)deltaBytes;
                    var buf = new byte[Mathf.Min(toRead, 16384)];
                    int remaining = toRead;
                    int newlines = 0;
                    while (remaining > 0)
                    {
                        int n = fs.Read(buf, 0, Mathf.Min(buf.Length, remaining));
                        if (n <= 0) break;
                        for (int i = 0; i < n; i++)
                        {
                            if (buf[i] == (byte)'\n')
                                newlines++;
                        }
                        remaining -= n;
                    }
                    return Mathf.Max(1, newlines > 0 ? newlines : (int)(deltaBytes / 85) + 1);
                }
            }
            catch
            {
                return Mathf.Max(1, (int)(deltaBytes / 85));
            }
        }

        public void UpdateLiveTelemetry(List<HerculesDeviceInfo> printers)
        {
            if (printers == null) return;
            BoundPrinters = printers;
            int totalIo = 0;
            for (int i = 0; i < printers.Count; i++) totalIo += printers[i].IoCount;

            if (_lastTotalIo >= 0 && totalIo > _lastTotalIo)
                _printActivityTimer = 2.6f;
            _lastTotalIo = totalIo;
        }

        public void TriggerPrintActivity(float durationSeconds = 2.4f)
        {
            if (Time.unscaledTime < _startupQuietUntil)
                return;

            _printActivityTimer = Mathf.Max(_printActivityTimer, durationSeconds);
            if (!IsClusterPrinter3287)
                ComputerRoomCat.StartleIfNappingOn("PRINTER_1403");
        }

        public async Task<bool> ConnectBuiltIn3287Async()
        {
            if (!IsClusterPrinter3287 || _isConnecting3287 || Is3287Connected)
                return Is3287Connected;

            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || mgr.Config == null || mgr.Client == null || mgr.Client.IsSimulated)
                return false;

            _isConnecting3287 = true;
            try
            {
                string host = mgr.Config.GetHerculesHost();
                int port = (mgr.LatestSnapshot != null && mgr.LatestSnapshot.Tn3270Port > 0)
                    ? mgr.LatestSnapshot.Tn3270Port
                    : (mgr.Config.Tn3270Port > 0 ? mgr.Config.Tn3270Port : 3270);
                string lu = Resolve3287LuName();

                if (_pr3287Session == null)
                {
                    _pr3287Session = new Pr3287Session();
                    _pr3287Session.PrintDataReceived += Handle3287PrintData;
                }

                return await _pr3287Session.ConnectAsync(host, port, lu);
            }
            finally
            {
                _isConnecting3287 = false;
            }
        }

        public string Resolve3287LuName()
        {
            if (BoundDeviceInfo != null && !string.IsNullOrWhiteSpace(BoundDeviceInfo.TerminalGroup))
                return BoundDeviceInfo.TerminalGroup.Trim().ToUpperInvariant();

            string cuu = string.IsNullOrWhiteSpace(CuuAddress) ? "00C7" : CuuAddress.Trim().ToUpperInvariant();
            if (cuu.Length == 4 && cuu.StartsWith("0"))
                return cuu.Substring(1); // e.g. 00C7 -> 0C7 (standard pr3287 LU name)
            return cuu;
        }

        public void DisconnectBuiltIn3287()
        {
            _pr3287Session?.Disconnect();
        }

        private void Handle3287PrintData(string text, int lineCount)
        {
            lock (_pending3287Lock)
            {
                _live3287Buffer.Append(text);
                if (_live3287Buffer.Length > 131072)
                    _live3287Buffer.Remove(0, _live3287Buffer.Length - 98304);
                Total3287LinesReceived += Math.Max(1, lineCount);
                _pending3287Lines += Math.Max(1, lineCount);
            }
        }

        private void OnApplicationQuit() => DisconnectBuiltIn3287();

        private void OnDestroy()
        {
            if (_pr3287Session != null)
            {
                _pr3287Session.PrintDataReceived -= Handle3287PrintData;
                _pr3287Session.Dispose();
                _pr3287Session = null;
            }
        }

        private void Update()
        {
            int new3287Lines = 0;
            lock (_pending3287Lock)
            {
                if (_pending3287Lines > 0)
                {
                    new3287Lines = _pending3287Lines;
                    _pending3287Lines = 0;
                }
            }
            if (new3287Lines > 0)
            {
                float lps = GetAuthenticLinesPerSecond();
                float rawSeconds = new3287Lines / lps;
                float est = rawSeconds <= 6f
                    ? Mathf.Max(1.6f, rawSeconds)
                    : 6f + Mathf.Log(1f + (rawSeconds - 6f)) * 2.6f;
                _printActivityTimer = Mathf.Min(MaxQueuedPrintSeconds, _printActivityTimer + Mathf.Clamp(est, 1.6f, MaxQueuedPrintSeconds));
            }

            _spoolPollTimer += Time.unscaledDeltaTime;
            if (_spoolPollTimer >= 0.6f)
            {
                _spoolPollTimer = 0f;
                PollSpoolFileGrowth();
            }

            if (_printActivityTimer > 0f)
                _printActivityTimer = Mathf.Max(0f, _printActivityTimer - Time.deltaTime);

            if (_printSource != null)
            {
                float targetVol = _printActivityTimer > 0f ? 0.34f : 0f;
                if (targetVol > 0f && !_printSource.isPlaying) _printSource.Play();
                _printSource.volume = Mathf.MoveTowards(_printSource.volume, targetVol, Time.deltaTime * 2.5f);
                if (_printSource.volume <= 0.001f && _printSource.isPlaying) _printSource.Stop();
            }

            if (_greenbarStack != null)
            {
                if (_printActivityTimer > 0f)
                {
                    float feedJitter = Mathf.Sin(Time.time * 42f) * 0.008f;
                    _greenbarStack.localPosition = _greenbarBasePos + new Vector3(0f, feedJitter, 0f);
                }
                else
                {
                    _greenbarStack.localPosition = _greenbarBasePos;
                }
            }

            if (_dotMatrixHead != null)
            {
                if (_printActivityTimer > 0f)
                {
                    float sweep = Mathf.PingPong(Time.time * 0.55f, 0.34f) - 0.17f;
                    _dotMatrixHead.localPosition = _dotMatrixHeadBasePos + new Vector3(sweep, 0f, 0f);
                }
                else
                {
                    _dotMatrixHead.localPosition = Vector3.MoveTowards(_dotMatrixHead.localPosition, _dotMatrixHeadBasePos, Time.deltaTime * 0.4f);
                }
            }

            if (ReadyLedRenderer != null)
            {
                Color c;
                float intensity;
                if (_printActivityTimer > 0f)
                {
                    bool flash = (Time.time * 12f) % 1f < 0.55f;
                    c = flash ? new Color(0.25f, 1.0f, 0.45f) : new Color(1.0f, 0.78f, 0.20f);
                    intensity = flash ? 2.6f : 1.2f;
                }
                else
                {
                    c = new Color(0.15f, 0.75f, 0.30f);
                    intensity = 1.0f;
                }

                var mat = ReadyLedRenderer.material;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", c * intensity);
            }
        }
    }
}
