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
        private Renderer _notReadyLedRenderer;
        private Renderer _startButtonRenderer;
        private Renderer _stopButtonRenderer;
        private int _lastTotalIo = -1;
        private float _printActivityTimer;
        private AudioSource _printSource;
        private AudioSource _laserLoopSource;
        private float _laserLoopGain;
        private MaterialPropertyBlock _ledMpb;
        private float _readyBulbGlow;
        private float _notReadyBulbGlow;
        private float _printBulbGlow;
        private bool _printerLensesDirty = true;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        // Spool file growth watcher (zero Hercules HTTP overhead; drives exact 1-sound-per-line cadence)
        private string _resolvedSpoolPath;
        private string _resolved3800PdfTarget;
        private bool _resolved3800IsDir;
        private string _last3800NewestPdfPath = "";
        private long _last3800NewestPdfTicks;
        private long _lastSpoolLength = -1;
        private float _spoolPollTimer;
        private float _startupQuietUntil;
        private int _queuedLinesToPrint;
        private float _lineStepCooldown;
        private bool _headSweepRight = true;
        private float _headSweepProgress = 1f;
        private const float MaxContinuousPrintEffectSeconds = 30.0f;
        private const float PrintJobIdleResetSeconds = 2.5f;
        private float _continuousPrintEffectElapsed;
        private float _lastPrintDataReceivedTime = -999f;
        private bool _printEffectCappedForJob;

        // Per-job PDF accumulator for system line printers (1403/3211/3203) and 3287 cluster printers
        private static byte[] _cachedPlexMonoBytes;
        private static bool _plexMonoLoaded;
        private readonly System.Text.StringBuilder _pendingPdfJobBuffer = new System.Text.StringBuilder(8192);
        private float _lastSpoolAppendTime;
        private int _pdfJobCounter;
        private int _pdfGenerationRevision;
        private const float PdfJobInactivitySeconds = 1.8f;
        private const float PdfJob3287InactivitySeconds = 2.5f;
        public string LastGeneratedPdfPath { get; private set; } = "";
        public int PdfGenerationRevision => System.Threading.Volatile.Read(ref _pdfGenerationRevision);
        public bool Is3287JobReceiving => IsClusterPrinter3287 && _pendingPdfJobBuffer.Length > 0;

        // Built-in TN3270 / TN3270E IBM-3287-1 receiver for cluster printers
        private Pr3287Session _pr3287Session;
        private bool _isConnecting3287;
        private readonly object _pending3287Lock = new object();
        private int _pending3287Lines;
        private readonly System.Text.StringBuilder _live3287Buffer = new System.Text.StringBuilder(4096);
        private readonly System.Text.StringBuilder _pending3287PdfChunk = new System.Text.StringBuilder(4096);
        private int _live3287BufferVersion;
        private int _cached3287TailVersion = -1;
        private string _cached3287TailText = "";
        public int Total3287LinesReceived { get; private set; }

        // Built-in raw TCP sockdev receiver (only used when sockdev has NO external client like Flashback connected)
        private System.Net.Sockets.TcpClient _sockDevClient;
        private System.Threading.CancellationTokenSource _sockDevCts;
        private bool _isConnectingSockDev;
        private readonly object _sockDevLock = new object();
        private int _pendingSockDevLines;
        private readonly System.Text.StringBuilder _pendingSockDevChunk = new System.Text.StringBuilder(4096);
        public bool IsBuiltInSockDevConnected => _sockDevClient != null && _sockDevClient.Connected;
        public string SockDevStatusText { get; private set; } = "Disconnected";

        public bool Is3287Connected => _pr3287Session != null && _pr3287Session.IsConnected;
        public string Pr3287StatusText => _pr3287Session != null ? _pr3287Session.StatusMessage : "Disconnected";

        public string Get3287PdfDirectory()
        {
            var cfg = RoomDeviceManager.Instance?.Config;
            string outRoot = !string.IsNullOrWhiteSpace(cfg?.PdfOutputDirectory)
                ? cfg.PdfOutputDirectory
                : Path.Combine(cfg?.PrinterOutputDirectory ?? Application.persistentDataPath, "PDF");
            return Path.Combine(outRoot, "3287");
        }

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

        /// <summary>
        /// Cached, bounded tail of the 3287 live buffer so IMGUI never re-layouts 100KB+ every frame.
        /// Full job output is still captured in full by the automatic PDF pipeline.
        /// </summary>
        public string Get3287LiveTailText(int maxLines = 120, int maxChars = 12000)
        {
            lock (_pending3287Lock)
            {
                if (_live3287Buffer.Length == 0)
                    return $"[IBM 3287 Cluster Printer — TN3270E LU {Resolve3287LuName()}]\n" +
                           $"Status: {(Is3287Connected ? "Connected & waiting for host print data" : Pr3287StatusText)}\n\n" +
                           "Print output sent by MVS / VTAM to this 3287 LU will appear here live.\n" +
                           "Completed jobs are automatically rendered as PDFs in the list on the left.";

                if (_cached3287TailVersion == _live3287BufferVersion && !string.IsNullOrEmpty(_cached3287TailText))
                    return _cached3287TailText;

                int totalLen = _live3287Buffer.Length;
                int start = Math.Max(0, totalLen - maxChars);
                int nlCount = 0;
                int lineStart = start;
                for (int i = totalLen - 1; i >= start; i--)
                {
                    if (_live3287Buffer[i] == '\n')
                    {
                        nlCount++;
                        if (nlCount > maxLines)
                        {
                            lineStart = i + 1;
                            break;
                        }
                    }
                }

                // If we jumped into the middle of a line due to maxChars, advance to the next newline
                if (lineStart > 0 && _live3287Buffer[lineStart - 1] != '\n')
                {
                    for (int i = lineStart; i < totalLen; i++)
                    {
                        if (_live3287Buffer[i] == '\n')
                        {
                            lineStart = i + 1;
                            break;
                        }
                    }
                }

                string tail = _live3287Buffer.ToString(lineStart, totalLen - lineStart);
                if (lineStart > 0)
                {
                    tail = $"[Showing last {Math.Min(maxLines, Total3287LinesReceived)} of {Total3287LinesReceived:N0} lines — select a generated PDF on the left for full pages]\n\n" + tail;
                }

                _cached3287TailText = tail;
                _cached3287TailVersion = _live3287BufferVersion;
                return _cached3287TailText;
            }
        }

        public void Clear3287Buffer()
        {
            lock (_pending3287Lock)
            {
                _live3287Buffer.Clear();
                Total3287LinesReceived = 0;
                _live3287BufferVersion++;
                _cached3287TailVersion = -1;
                _cached3287TailText = "";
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

        public string Save3287BufferAsPdf(out string generatedPdfPath)
        {
            generatedPdfPath = "";
            string text;
            lock (_pending3287Lock)
                text = _live3287Buffer.ToString();

            if (string.IsNullOrWhiteSpace(text))
                return "No 3287 print data to export as PDF yet.";

            try
            {
                EnsurePlexMonoFontLoaded();
                var cfg = RoomDeviceManager.Instance?.Config;
                string outRoot = !string.IsNullOrWhiteSpace(cfg?.PdfOutputDirectory)
                    ? cfg.PdfOutputDirectory
                    : Path.Combine(cfg?.PrinterOutputDirectory ?? Application.persistentDataPath, "PDF");

                string dir3287 = Path.Combine(outRoot, "3287");
                if (!Directory.Exists(dir3287))
                    Directory.CreateDirectory(dir3287);

                string cuu = GreenbarPdfRenderer.SanitizeFileName(string.IsNullOrWhiteSpace(CuuAddress) ? "00C7" : CuuAddress.ToUpperInvariant());
                string lu = GreenbarPdfRenderer.SanitizeFileName(Resolve3287LuName());
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                string pdfPath = Path.Combine(dir3287, $"PRT{cuu}-LU{lu}-{stamp}.pdf");

                var lines = GreenbarPdfRenderer.SplitDocumentStreamToLines(text, MainframeOsType.Generic);
                var opts = new GreenbarPdfRenderer.RenderOptions
                {
                    Os = MainframeOsType.Generic,
                    Shading = PdfShadingColor.None, // Plain white tractor paper for 3287 ProPrinter XL
                    Orientation = cfg != null ? cfg.PdfOrientation : 0,
                    FirstLineOverridePt = -1f,
                    LinesPerPageOverride = (cfg != null && cfg.PdfLinesPerPage > 0) ? cfg.PdfLinesPerPage : 66,
                    Title = $"IBM 3287 LU {lu}",
                    TargetFilePath = pdfPath,
                    TrueTypeFontBytes = _cachedPlexMonoBytes
                };

                string written = GreenbarPdfRenderer.CreatePdf(lines, opts, out int pages);
                if (!string.IsNullOrEmpty(written))
                {
                    LastGeneratedPdfPath = written;
                    System.Threading.Interlocked.Increment(ref _pdfGenerationRevision);
                    generatedPdfPath = written;
                    return $"Saved {pages}-page PDF to {written}";
                }
                return "PDF export produced no output.";
            }
            catch (Exception ex)
            {
                return $"PDF export failed: {ex.Message}";
            }
        }

        public string VisualStyle { get; private set; } = "1403"; // "1403", "3211", "3287", or "Proprinter"
        public bool IsTabletopDotMatrixVisual =>
            IsClusterPrinter3287 ||
            string.Equals(VisualStyle, "3287", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(VisualStyle, "Proprinter", StringComparison.OrdinalIgnoreCase);

        public bool IsLaserPrinter3800 =>
            !IsClusterPrinter3287 &&
            (string.Equals(VisualStyle, "3800", StringComparison.OrdinalIgnoreCase) ||
             (!string.IsNullOrEmpty(DeviceModel) && DeviceModel.StartsWith("3800", StringComparison.OrdinalIgnoreCase)));

        public void ApplyVisualStyle(string style)
        {
            if (IsClusterPrinter3287)
                return;

            string norm = "1403";
            if (string.Equals(style, "3800", StringComparison.OrdinalIgnoreCase)) norm = "3800";
            else if (string.Equals(style, "3211", StringComparison.OrdinalIgnoreCase)) norm = "3211";
            else if (string.Equals(style, "3287", StringComparison.OrdinalIgnoreCase)) norm = "3287";
            else if (string.Equals(style, "Proprinter", StringComparison.OrdinalIgnoreCase)) norm = "Proprinter";

            bool visualMatches = false;
            if (VisualRoot != null && VisualRoot.childCount > 0)
            {
                bool has3287 = VisualRoot.Find("IBM3287_Authentic_v3") != null;
                bool hasPro = VisualRoot.Find("IBMProprinterXL_v1") != null;
                bool has1403N1 = VisualRoot.Find("IBM1403_ModelN1_v2") != null;
                bool has3211 = VisualRoot.Find("IBM3211_3811_v1") != null;
                bool has3800 = VisualRoot.Find("IBM3800_Laser_v1") != null;
                visualMatches = (norm == "3287" && has3287) ||
                                (norm == "Proprinter" && hasPro) ||
                                (norm == "3211" && has3211) ||
                                (norm == "3800" && has3800) ||
                                (norm == "1403" && has1403N1 && !has3211 && !has3800 && !has3287 && !hasPro);
            }

            VisualStyle = norm;
            if (visualMatches || VisualRoot == null)
                return;

            var palette = DeviceMaterialPalette.CreateRuntimeFallback();
            if (norm == "3287")
                DeviceModelBuilder.Populate3287PrinterVisuals(this, VisualRoot, palette);
            else if (norm == "Proprinter")
                DeviceModelBuilder.PopulateProprinterXlVisuals(this, VisualRoot, palette);
            else if (norm == "3800")
                DeviceModelBuilder.Populate3800PrinterVisuals(this, VisualRoot, palette);
            else if (norm == "3211")
                DeviceModelBuilder.Populate3211PrinterVisuals(this, VisualRoot, palette);
            else
                DeviceModelBuilder.Populate1403PrinterVisuals(this, VisualRoot, palette);

            RebindVisualReferences();
            RefreshDymoLabel();
        }

        protected override Vector3 DymoLabelLocalPosition => IsTabletopDotMatrixVisual
            ? new Vector3(0.22f, 0.885f, 0.214f)
            : (VisualStyle == "3800"
                ? new Vector3(0.58f, 1.30f, 0.435f)
                : (VisualStyle == "3211"
                    ? new Vector3(-0.74f, 0.90f, 0.386f)
                    : new Vector3(-0.54f, 0.92f, 0.382f)));

        protected override string DymoLabelText
        {
            get
            {
                if (!IsClusterPrinter3287 && VisualStyle == "3800") return $"{CuuAddress}  3800";
                if (!IsClusterPrinter3287 && VisualStyle == "3211") return $"{CuuAddress}  3211";
                if (!IsClusterPrinter3287 && VisualStyle == "3287") return $"{CuuAddress}  3287";
                if (!IsClusterPrinter3287 && VisualStyle == "Proprinter") return $"{CuuAddress}  PROPR";
                return $"{CuuAddress}  {DeviceModel}";
            }
        }

        public bool IsPrinting => _printActivityTimer > 0f;
        public bool IsSilenced { get; private set; }
        public bool IsSockDevPrinter => BoundDeviceInfo != null && BoundDeviceInfo.IsSockDev;
        public override string DisplayName => $"{UnitDisplayName} [{CuuAddress}]";

        public void SetSilenced(bool silenced)
        {
            IsSilenced = silenced;
            if (silenced)
            {
                if (_printSource != null) _printSource.Stop();
                if (_laserLoopSource != null) _laserLoopSource.Stop();
                _laserLoopGain = 0f;
            }
        }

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
                        string state = IsPrinting
                            ? $"PRINTING (LU {luLabel})"
                            : (Is3287Connected
                                ? $"ONLINE / READY (LU {luLabel})"
                                : (_isConnecting3287
                                    ? $"CONNECTING (LU {luLabel})..."
                                    : $"OFFLINE (LU {luLabel}) — Click to connect"));
                        string silentTag = IsSilenced ? " • Silenced" : "";
                        return $"{state} • IBM {DeviceModel} ({CuuAddress}){silentTag}";
                    }
                    string target = !string.IsNullOrWhiteSpace(BoundDeviceInfo.AttachedResource) && BoundDeviceInfo.AttachedResource != "*"
                        ? System.IO.Path.GetFileName(BoundDeviceInfo.AttachedResource)
                        : "Spool / Cluster";
                    string lineSilentTag = IsSilenced ? " • Silenced" : "";
                    return $"{(IsPrinting ? "PRINTING" : "Online")} • IBM {DeviceModel} ({target}){lineSilentTag} • Click to inspect output";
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
                else if (model.StartsWith("3800"))
                    UnitDisplayName = "IBM 3800 Model 1 Laser Printer";
                else if (IsClusterDeviceType(model))
                    UnitDisplayName = $"IBM {model} Cluster Printer";
                else
                    UnitDisplayName = $"IBM {model} Printer";
            }
            base.BindHerculesDevice(info);
            _printActivityTimer = 0f;
            _queuedLinesToPrint = 0;
            _lineStepCooldown = 0f;
            _continuousPrintEffectElapsed = 0f;
            _lastPrintDataReceivedTime = -999f;
            _printEffectCappedForJob = false;
            _startupQuietUntil = Time.unscaledTime + 5.0f;
            RefreshSpoolFileBaseline();
        }

        private void Awake()
        {
            _startupQuietUntil = Time.unscaledTime + 5.0f;
            EnsurePlexMonoFontLoaded();
            RebindVisualReferences();
            _printSource = gameObject.AddComponent<AudioSource>();
            _printSource.spatialBlend = 0.9f;
            _printSource.rolloffMode = AudioRolloffMode.Logarithmic;
            _printSource.minDistance = 1.2f;
            _printSource.maxDistance = 11f;
            _printSource.playOnAwake = false;
            _printSource.loop = false;
            _printSource.volume = 1f;

            _laserLoopSource = MainframeAudioSynth.CreateSpatialLoop(
                gameObject, MainframeAudioSynth.Printer3800LaserLoop, 0.30f, 11f);
        }

        private static void EnsurePlexMonoFontLoaded()
        {
            if (_plexMonoLoaded) return;
            _plexMonoLoaded = true;
            try
            {
                var asset = Resources.Load<TextAsset>("Fonts/ibmplexmono");
                if (asset != null && asset.bytes != null && asset.bytes.Length > 128)
                    _cachedPlexMonoBytes = asset.bytes;
            }
            catch { }
        }

        public void RebindVisualReferences()
        {
            _notReadyLedRenderer = null;
            _startButtonRenderer = null;
            _stopButtonRenderer = null;
            _readyBulbGlow = 0f;
            _notReadyBulbGlow = 0f;
            _printBulbGlow = 0f;
            _printerLensesDirty = true;

            if (VisualRoot != null)
            {
                _greenbarStack = VisualRoot.Find("GreenbarStack") ?? VisualRoot.Find("OutputStackerTray3800/GreenbarStack");
                if (_greenbarStack != null)
                    _greenbarBasePos = _greenbarStack.localPosition;

                _dotMatrixHead = VisualRoot.Find("DotMatrixPrintHead");
                if (_dotMatrixHead != null)
                    _dotMatrixHeadBasePos = _dotMatrixHead.localPosition;

                var panel = VisualRoot.Find("OperatorPanel1403N1");
                if (panel != null)
                {
                    var readyTf = panel.Find("ReadyLed");
                    if (readyTf != null) ReadyLedRenderer = readyTf.GetComponent<Renderer>();
                    var notReadyTf = panel.Find("NotReadyLed");
                    if (notReadyTf != null) _notReadyLedRenderer = notReadyTf.GetComponent<Renderer>();
                    var startTf = panel.Find("StartButton1403");
                    if (startTf != null) _startButtonRenderer = startTf.GetComponent<Renderer>();
                    var stopTf = panel.Find("StopButton1403");
                    if (stopTf != null) _stopButtonRenderer = stopTf.GetComponent<Renderer>();
                }
            }
        }

        private float GetAuthenticLinesPerSecond()
        {
            string model = (DeviceModel ?? "").ToUpperInvariant();
            if (IsClusterPrinter3287 || IsClusterDeviceType(model) || VisualStyle == "3287")
                return 1.75f;  // Authentic IBM 3287 Model 2 (120 CPS bidirectional 7-wire matrix, ~570ms/line)
            if (VisualStyle == "Proprinter")
                return 3.8f;   // Authentic 1985 IBM Proprinter XL (200 CPS 9-pin draft, ~260ms/line)
            if (VisualStyle == "3800" || model.StartsWith("3800"))
                return 180.0f; // IBM 3800 Model 1 continuous-form laser subsystem (~20,040 LPM / ~215 pages/min)
            if (VisualStyle == "3211" || model.StartsWith("3211"))
                return 26.0f;  // IBM 3211 high-speed train printer (~2,000 LPM / ~38ms per line)
            if (model.StartsWith("3203"))
                return 20.0f;  // IBM 3203 (~50ms per line)
            return 17.5f;      // IBM 1403-N1 chain printer (~57ms per line)
        }

        private void EnqueueLinesToPrint(int lines)
        {
            if (lines <= 0)
                return;

            float now = Time.unscaledTime;
            if ((now - _lastPrintDataReceivedTime) >= PrintJobIdleResetSeconds &&
                _queuedLinesToPrint == 0 && _printActivityTimer <= 0f)
            {
                _continuousPrintEffectElapsed = 0f;
                _printEffectCappedForJob = false;
            }
            _lastPrintDataReceivedTime = now;

            if (_printEffectCappedForJob)
                return;

            float remainingSec = Mathf.Max(0f, MaxContinuousPrintEffectSeconds - _continuousPrintEffectElapsed);
            int maxLinesForRemainingBudget = Mathf.FloorToInt(remainingSec * GetAuthenticLinesPerSecond());
            if (maxLinesForRemainingBudget <= 0)
            {
                _printEffectCappedForJob = true;
                return;
            }

            _queuedLinesToPrint = Mathf.Min(maxLinesForRemainingBudget, _queuedLinesToPrint + lines);
        }

        private string ResolveSpoolFilePath()
        {
            if (IsSockDevPrinter || BoundDeviceInfo == null || !BoundDeviceInfo.HasMediaMounted)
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

        public string Resolve3800PdfOutputTarget(out bool isDirectory)
        {
            isDirectory = false;
            if (BoundDeviceInfo == null || !BoundDeviceInfo.HasMediaMounted)
                return null;

            string attached = (BoundDeviceInfo.AttachedResource ?? "").Trim().Trim('"');
            if (string.IsNullOrWhiteSpace(attached) || attached == "*")
                return null;

            string rel = attached.Replace('/', Path.DirectorySeparatorChar).TrimEnd(Path.DirectorySeparatorChar);
            var candidates = new List<string>();
            if (Path.IsPathRooted(rel))
            {
                candidates.Add(rel);
            }
            else
            {
                var cfg = RoomDeviceManager.Instance?.Config;
                if (cfg != null)
                {
                    if (!string.IsNullOrWhiteSpace(cfg.BundledHerculesDirectory))
                        candidates.Add(Path.Combine(cfg.BundledHerculesDirectory, rel));
                    if (!string.IsNullOrWhiteSpace(cfg.PrinterOutputDirectory))
                    {
                        string prtParent = Path.GetDirectoryName(cfg.PrinterOutputDirectory.TrimEnd('\\', '/'));
                        if (!string.IsNullOrWhiteSpace(prtParent))
                            candidates.Add(Path.Combine(prtParent, rel));
                        candidates.Add(Path.Combine(cfg.PrinterOutputDirectory, rel));
                    }
                }
            }

            foreach (var c in candidates)
            {
                try
                {
                    if (Directory.Exists(c))
                    {
                        isDirectory = true;
                        return Path.GetFullPath(c);
                    }
                    if (File.Exists(c))
                    {
                        isDirectory = false;
                        return Path.GetFullPath(c);
                    }
                }
                catch { }
            }
            return null;
        }

        private void RefreshSpoolFileBaseline()
        {
            _resolvedSpoolPath = ResolveSpoolFilePath();
            _resolved3800PdfTarget = IsLaserPrinter3800 ? Resolve3800PdfOutputTarget(out _resolved3800IsDir) : null;
            _last3800NewestPdfPath = "";
            _last3800NewestPdfTicks = 0;
            if (IsLaserPrinter3800 && !string.IsNullOrEmpty(_resolved3800PdfTarget))
                Scan3800PdfBaseline();

            _lastSpoolLength = -1;
            if (!IsLaserPrinter3800 && !string.IsNullOrEmpty(_resolvedSpoolPath))
            {
                try
                {
                    if (File.Exists(_resolvedSpoolPath))
                        _lastSpoolLength = new FileInfo(_resolvedSpoolPath).Length;
                }
                catch { }
            }
        }

        private void Scan3800PdfBaseline()
        {
            try
            {
                if (_resolved3800IsDir && Directory.Exists(_resolved3800PdfTarget))
                {
                    string newest = "";
                    long newestTicks = 0;
                    foreach (var f in Directory.GetFiles(_resolved3800PdfTarget, "*.pdf"))
                    {
                        long ticks = File.GetLastWriteTimeUtc(f).Ticks;
                        if (ticks > newestTicks)
                        {
                            newestTicks = ticks;
                            newest = f;
                        }
                    }
                    _last3800NewestPdfPath = newest;
                    _last3800NewestPdfTicks = newestTicks;
                    if (!string.IsNullOrEmpty(newest))
                        LastGeneratedPdfPath = newest;
                }
                else if (!_resolved3800IsDir && File.Exists(_resolved3800PdfTarget))
                {
                    _last3800NewestPdfPath = _resolved3800PdfTarget;
                    _last3800NewestPdfTicks = File.GetLastWriteTimeUtc(_resolved3800PdfTarget).Ticks;
                    LastGeneratedPdfPath = _resolved3800PdfTarget;
                }
            }
            catch { }
        }

        private void Poll3800NativePdfDirectory()
        {
            if (string.IsNullOrEmpty(_resolved3800PdfTarget))
            {
                _resolved3800PdfTarget = Resolve3800PdfOutputTarget(out _resolved3800IsDir);
                if (string.IsNullOrEmpty(_resolved3800PdfTarget))
                    return;
            }

            try
            {
                string newest = "";
                long newestTicks = 0;
                if (_resolved3800IsDir && Directory.Exists(_resolved3800PdfTarget))
                {
                    foreach (var f in Directory.GetFiles(_resolved3800PdfTarget, "*.pdf"))
                    {
                        long ticks = File.GetLastWriteTimeUtc(f).Ticks;
                        if (ticks > newestTicks)
                        {
                            newestTicks = ticks;
                            newest = f;
                        }
                    }
                }
                else if (!_resolved3800IsDir && File.Exists(_resolved3800PdfTarget))
                {
                    newest = _resolved3800PdfTarget;
                    newestTicks = File.GetLastWriteTimeUtc(_resolved3800PdfTarget).Ticks;
                }

                if (!string.IsNullOrEmpty(newest) &&
                    (newestTicks > _last3800NewestPdfTicks || !string.Equals(newest, _last3800NewestPdfPath, StringComparison.OrdinalIgnoreCase)))
                {
                    bool firstSeen = _last3800NewestPdfTicks == 0;
                    _last3800NewestPdfPath = newest;
                    _last3800NewestPdfTicks = newestTicks;
                    LastGeneratedPdfPath = newest;
                    System.Threading.Interlocked.Increment(ref _pdfGenerationRevision);
                    if (!firstSeen && Time.unscaledTime >= _startupQuietUntil)
                        TriggerPrintActivity(2.4f);
                }
            }
            catch { }
        }

        public bool IsContinuousLogPrinter
        {
            get
            {
                string res = !string.IsNullOrEmpty(_resolvedSpoolPath)
                    ? _resolvedSpoolPath
                    : (BoundDeviceInfo != null ? BoundDeviceInfo.AttachedResource : null);
                if (string.IsNullOrWhiteSpace(res)) return false;
                string name = Path.GetFileName(res);
                return name.IndexOf("hardcopy", StringComparison.OrdinalIgnoreCase) >= 0 ||
                       name.EndsWith(".log", StringComparison.OrdinalIgnoreCase);
            }
        }

        private static int _sNextSpoolPollPhaseIndex;
        private bool _spoolPollInFlight;
        private bool _spoolPollPhaseInitialized;
        private readonly object _spoolPollLock = new object();
        private bool _hasPendingSpoolResult;
        private long _pendingSpoolLength = -1;
        private int _pendingSpoolLines;
        private string _pendingSpoolText;

        private void DrainPendingSpoolPollResult()
        {
            long newLen;
            int lines;
            string appendedLatin1;
            lock (_spoolPollLock)
            {
                if (!_hasPendingSpoolResult)
                    return;
                _hasPendingSpoolResult = false;
                newLen = _pendingSpoolLength;
                lines = _pendingSpoolLines;
                appendedLatin1 = _pendingSpoolText;
                _pendingSpoolLines = 0;
                _pendingSpoolText = null;
            }

            _lastSpoolLength = newLen;
            if (lines <= 0)
                return;

            // Queue exact line count: one crisp impact noise per line printed
            EnqueueLinesToPrint(lines);

            // Accumulate newly received bytes for per-job PDF rendering on discrete system line printers
            // (skip continuous rolling log printers like hardcopy.log so they never spam fragment PDFs)
            var cfg = RoomDeviceManager.Instance?.Config;
            if (!IsClusterPrinter3287 && !IsContinuousLogPrinter && cfg != null && cfg.AutoGeneratePrinterPdfs && !string.IsNullOrEmpty(appendedLatin1))
            {
                _pendingPdfJobBuffer.Append(appendedLatin1);
                _lastSpoolAppendTime = Time.unscaledTime;
            }

            if (!IsClusterPrinter3287)
                ComputerRoomCat.StartleIfNappingOn("PRINTER_1403");
        }

        private void PollSpoolFileGrowth()
        {
            if (IsSockDevPrinter || IsClusterPrinter3287 || _spoolPollInFlight)
                return;

            // IBM 3800 (hdt3800) renders compressed PDFs directly to its attached directory or .pdf file;
            // never tail it as a plain-text spool file or re-render with GreenbarPdfRenderer.
            if (IsLaserPrinter3800)
            {
                Poll3800NativePdfDirectory();
                return;
            }

            if (string.IsNullOrEmpty(_resolvedSpoolPath))
            {
                _resolvedSpoolPath = ResolveSpoolFilePath();
                if (string.IsNullOrEmpty(_resolvedSpoolPath))
                    return;
            }

            string path = _resolvedSpoolPath;
            long prevLen = _lastSpoolLength;
            bool inStartupQuiet = Time.unscaledTime < _startupQuietUntil;
            var cfg = RoomDeviceManager.Instance?.Config;
            bool needTextForPdf = !IsClusterPrinter3287 && !IsContinuousLogPrinter && cfg != null && cfg.AutoGeneratePrinterPdfs;

            _spoolPollInFlight = true;
            Task.Run(() =>
            {
                try
                {
                    var fi = new FileInfo(path);
                    if (!fi.Exists)
                    {
                        lock (_spoolPollLock)
                        {
                            _pendingSpoolLength = -1;
                            _pendingSpoolLines = 0;
                            _pendingSpoolText = null;
                            _hasPendingSpoolResult = true;
                        }
                        return;
                    }

                    long len = fi.Length;
                    if (prevLen < 0 || len < prevLen)
                    {
                        lock (_spoolPollLock)
                        {
                            _pendingSpoolLength = len;
                            _pendingSpoolLines = 0;
                            _pendingSpoolText = null;
                            _hasPendingSpoolResult = true;
                        }
                        return;
                    }

                    long deltaBytes = len - prevLen;
                    if (deltaBytes <= 0)
                        return;

                    // Start fresh on room entry: silently absorb initial startup spool/hardcopy lines
                    if (inStartupQuiet)
                    {
                        lock (_spoolPollLock)
                        {
                            _pendingSpoolLength = len;
                            _pendingSpoolLines = 0;
                            _pendingSpoolText = null;
                            _hasPendingSpoolResult = true;
                        }
                        return;
                    }

                    string appendedLatin1 = ReadAppendedLatin1(path, prevLen, deltaBytes, out int lines);
                    lock (_spoolPollLock)
                    {
                        _pendingSpoolLength = len;
                        _pendingSpoolLines = lines;
                        _pendingSpoolText = needTextForPdf ? appendedLatin1 : null;
                        _hasPendingSpoolResult = true;
                    }
                }
                catch { }
                finally
                {
                    _spoolPollInFlight = false;
                }
            });
        }

        private static string ReadAppendedLatin1(string path, long offset, long deltaBytes, out int lineCount)
        {
            // Cap single-chunk read at 4 MB to stay responsive on huge dumps
            const long maxReadBytes = 4L * 1024 * 1024;
            int toRead = (int)Math.Min(deltaBytes, maxReadBytes);
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    fs.Seek(offset, SeekOrigin.Begin);
                    var raw = new byte[toRead];
                    int totalRead = 0;
                    while (totalRead < toRead)
                    {
                        int n = fs.Read(raw, totalRead, toRead - totalRead);
                        if (n <= 0) break;
                        totalRead += n;
                    }

                    int newlines = 0;
                    for (int i = 0; i < totalRead; i++)
                    {
                        if (raw[i] == (byte)'\n')
                            newlines++;
                    }
                    lineCount = Math.Max(1, newlines > 0 ? newlines : (int)(deltaBytes / 85) + 1);
                    return System.Text.Encoding.GetEncoding(28591).GetString(raw, 0, totalRead);
                }
            }
            catch
            {
                lineCount = Math.Max(1, (int)(deltaBytes / 85));
                return "";
            }
        }

        private void FlushPendingPdfJob()
        {
            if (_pendingPdfJobBuffer.Length == 0 || (IsSockDevPrinter && !IsBuiltInSockDevConnected))
                return;

            string rawDoc = _pendingPdfJobBuffer.ToString();
            _pendingPdfJobBuffer.Clear();

            var cfg = RoomDeviceManager.Instance?.Config;
            if (cfg == null || !cfg.AutoGeneratePrinterPdfs)
                return;

            if (IsClusterPrinter3287)
            {
                FlushPending3287PdfJob(rawDoc, cfg);
                return;
            }

            EnsurePlexMonoFontLoaded();
            byte[] fontBytes = _cachedPlexMonoBytes;
            var profile = MainframeOsProfiles.Parse(cfg.MainframeOs);
            var shading = IsLaserPrinter3800
                ? PdfShadingColor.None // IBM 3800 Model 1 electrophotographic laser uses plain white continuous-form bond
                : MainframeOsProfiles.ParseShading(cfg.PdfPaperShading);
            int orientation = cfg.PdfOrientation;
            float firstLineOverride = cfg.PdfFirstLineOffset;
            int linesPerPage = cfg.PdfLinesPerPage > 0 ? cfg.PdfLinesPerPage : profile.DefaultLinesPerPage;
            string outRoot = !string.IsNullOrWhiteSpace(cfg.PdfOutputDirectory)
                ? cfg.PdfOutputDirectory
                : Path.Combine(cfg.PrinterOutputDirectory ?? Application.persistentDataPath, "PDF");
            string devTag = string.IsNullOrWhiteSpace(CuuAddress) ? "PRT" : $"PRT{CuuAddress}";
            int jobNum = ++_pdfJobCounter;

            Task.Run(() =>
            {
                try
                {
                    var lines = GreenbarPdfRenderer.SplitDocumentStreamToLines(rawDoc, profile.Os);
                    if (lines.Count <= 10)
                        return; // Ignore tiny banner/control-character noise (matches Flashback)

                    var jobInfo = profile.ExtractJobInformation(lines, devTag);
                    string safeUser = GreenbarPdfRenderer.SanitizeFileName(jobInfo.UserId);
                    string safeJobName = GreenbarPdfRenderer.SanitizeFileName(jobInfo.JobName);
                    string safeJobId = GreenbarPdfRenderer.SanitizeFileName(jobInfo.JobId);
                    string safeDev = GreenbarPdfRenderer.SanitizeFileName(devTag);

                    string userDir = Path.Combine(outRoot, safeUser);
                    if (!Directory.Exists(userDir))
                        Directory.CreateDirectory(userDir);

                    string pdfPath = Path.Combine(userDir, $"{safeDev}-{safeUser}-{safeJobId}-{safeJobName}_{jobNum}.pdf");
                    var opts = new GreenbarPdfRenderer.RenderOptions
                    {
                        Os = profile.Os,
                        Shading = shading,
                        Orientation = orientation,
                        FirstLineOverridePt = firstLineOverride,
                        LinesPerPageOverride = linesPerPage,
                        Title = safeJobName,
                        TargetFilePath = pdfPath,
                        TrueTypeFontBytes = fontBytes
                    };

                    string written = GreenbarPdfRenderer.CreatePdf(lines, opts, out int pages);
                    if (!string.IsNullOrEmpty(written))
                    {
                        LastGeneratedPdfPath = written;
                        System.Threading.Interlocked.Increment(ref _pdfGenerationRevision);
                        UnityEngine.Debug.Log($"[Printer1403Unit] Generated {pages}-page PDF for {devTag}: {written}");
                    }
                }
                catch (Exception ex)
                {
                    UnityEngine.Debug.LogWarning($"[Printer1403Unit] PDF generation failed for {devTag}: {ex.Message}");
                }
            });
        }

        public void UpdateLiveTelemetry(List<HerculesDeviceInfo> printers)
        {
            if (printers == null) return;
            BoundPrinters = printers;
            int totalIo = 0;
            for (int i = 0; i < printers.Count; i++) totalIo += printers[i].IoCount;

            // Only use Hercules IO count fallback if we do not have direct spool-file or 3287 line tracking
            if (_lastTotalIo >= 0 && totalIo > _lastTotalIo &&
                !IsClusterPrinter3287 && string.IsNullOrEmpty(_resolvedSpoolPath) &&
                Time.unscaledTime >= _startupQuietUntil)
            {
                EnqueueLinesToPrint(Mathf.Clamp(totalIo - _lastTotalIo, 1, 16));
            }
            _lastTotalIo = totalIo;
        }

        public void TriggerPrintActivity(float durationSeconds = 0.5f)
        {
            if (Time.unscaledTime < _startupQuietUntil)
                return;

            int lines = Mathf.Max(1, Mathf.RoundToInt(durationSeconds * GetAuthenticLinesPerSecond()));
            EnqueueLinesToPrint(lines);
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

        private void FlushPending3287PdfJob(string rawDoc, RoomConfig cfg)
        {
            EnsurePlexMonoFontLoaded();
            byte[] fontBytes = _cachedPlexMonoBytes;
            int orientation = cfg.PdfOrientation;
            int linesPerPage = cfg.PdfLinesPerPage > 0 ? cfg.PdfLinesPerPage : 66;
            string outRoot = !string.IsNullOrWhiteSpace(cfg.PdfOutputDirectory)
                ? cfg.PdfOutputDirectory
                : Path.Combine(cfg.PrinterOutputDirectory ?? Application.persistentDataPath, "PDF");
            string cuu = GreenbarPdfRenderer.SanitizeFileName(string.IsNullOrWhiteSpace(CuuAddress) ? "00C7" : CuuAddress.ToUpperInvariant());
            string lu = GreenbarPdfRenderer.SanitizeFileName(Resolve3287LuName());
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            int jobNum = ++_pdfJobCounter;

            Task.Run(() =>
            {
                try
                {
                    var lines = GreenbarPdfRenderer.SplitDocumentStreamToLines(rawDoc, MainframeOsType.Generic);
                    if (lines.Count == 0)
                        return;

                    string dir3287 = Path.Combine(outRoot, "3287");
                    if (!Directory.Exists(dir3287))
                        Directory.CreateDirectory(dir3287);

                    // 3287 streams typically have no JES2/VM separator banner, so name by CUU, LU, and timestamp
                    string pdfPath = Path.Combine(dir3287, $"PRT{cuu}-LU{lu}-{stamp}_{jobNum}.pdf");
                    var opts = new GreenbarPdfRenderer.RenderOptions
                    {
                        Os = MainframeOsType.Generic,
                        Shading = PdfShadingColor.None, // Plain white tractor paper
                        Orientation = orientation,
                        FirstLineOverridePt = -1f,
                        LinesPerPageOverride = linesPerPage,
                        Title = $"IBM 3287 LU {lu}",
                        TargetFilePath = pdfPath,
                        TrueTypeFontBytes = fontBytes
                    };

                    string written = GreenbarPdfRenderer.CreatePdf(lines, opts, out int pages);
                    if (!string.IsNullOrEmpty(written))
                    {
                        LastGeneratedPdfPath = written;
                        System.Threading.Interlocked.Increment(ref _pdfGenerationRevision);
                        UnityEngine.Debug.Log($"[Printer1403Unit] Generated {pages}-page 3287 PDF for LU {lu}: {written}");
                    }
                }
                catch (Exception ex)
                {
                    UnityEngine.Debug.LogWarning($"[Printer1403Unit] 3287 PDF generation failed for LU {lu}: {ex.Message}");
                }
            });
        }

        private void Handle3287PrintData(string text, int lineCount)
        {
            lock (_pending3287Lock)
            {
                _live3287Buffer.Append(text);
                if (_live3287Buffer.Length > 131072)
                    _live3287Buffer.Remove(0, _live3287Buffer.Length - 98304);
                _live3287BufferVersion++;
                _pending3287PdfChunk.Append(text);
                Total3287LinesReceived += Math.Max(1, lineCount);
                _pending3287Lines += Math.Max(1, lineCount);
            }
        }

        public async Task<bool> ConnectBuiltInSockDevAsync()
        {
            if (IsClusterPrinter3287 || !IsSockDevPrinter || _isConnectingSockDev || IsBuiltInSockDevConnected)
                return IsBuiltInSockDevConnected;

            var mgr = RoomDeviceManager.Instance;
            if (mgr == null || mgr.Config == null || mgr.Client == null || mgr.Client.IsSimulated)
                return false;

            int port = BoundDeviceInfo != null ? BoundDeviceInfo.SockDevPort : 0;
            if (port <= 0)
                return false;

            string host = mgr.Config.GetHerculesHost();
            _isConnectingSockDev = true;
            SockDevStatusText = $"Connecting to {host}:{port}...";
            try
            {
                DisconnectBuiltInSockDev();
                var cts = new System.Threading.CancellationTokenSource();
                var client = new System.Net.Sockets.TcpClient();
                var connectTask = client.ConnectAsync(host, port);
                var timeoutTask = Task.Delay(3500, cts.Token);
                var done = await Task.WhenAny(connectTask, timeoutTask);
                if (done != connectTask || !client.Connected)
                {
                    client.Dispose();
                    SockDevStatusText = $"Could not connect to {host}:{port}";
                    return false;
                }

                _sockDevClient = client;
                _sockDevCts = cts;
                SockDevStatusText = $"Connected to {host}:{port}";
                _ = Task.Run(() => ReadSockDevLoopAsync(client, cts.Token));
                return true;
            }
            catch (Exception ex)
            {
                SockDevStatusText = $"Connect failed: {ex.Message}";
                return false;
            }
            finally
            {
                _isConnectingSockDev = false;
            }
        }

        public void DisconnectBuiltInSockDev()
        {
            try { _sockDevCts?.Cancel(); } catch { }
            try { _sockDevClient?.Client?.Shutdown(System.Net.Sockets.SocketShutdown.Both); } catch { }
            try { _sockDevClient?.Close(); } catch { }
            try { _sockDevClient?.Dispose(); } catch { }
            _sockDevClient = null;
            _sockDevCts = null;
            SockDevStatusText = "Disconnected";
        }

        private async Task ReadSockDevLoopAsync(System.Net.Sockets.TcpClient client, System.Threading.CancellationToken ct)
        {
            var buf = new byte[8192];
            var latin1 = System.Text.Encoding.GetEncoding(28591);
            try
            {
                var stream = client.GetStream();
                while (!ct.IsCancellationRequested && client.Connected)
                {
                    int n = await stream.ReadAsync(buf, 0, buf.Length, ct);
                    if (n <= 0) break;

                    int lines = 0;
                    for (int i = 0; i < n; i++)
                        if (buf[i] == (byte)'\n') lines++;
                    if (lines <= 0) lines = Math.Max(1, n / 85);

                    string text = latin1.GetString(buf, 0, n);
                    lock (_sockDevLock)
                    {
                        _pendingSockDevLines += lines;
                        _pendingSockDevChunk.Append(text);
                    }
                }
            }
            catch { }
            finally
            {
                SockDevStatusText = "Disconnected";
            }
        }

        private void OnApplicationQuit()
        {
            DisconnectBuiltIn3287();
            DisconnectBuiltInSockDev();
        }

        private void OnDestroy()
        {
            DisconnectBuiltInSockDev();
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
            string pending3287Text = null;
            lock (_pending3287Lock)
            {
                if (_pending3287Lines > 0)
                {
                    new3287Lines = _pending3287Lines;
                    _pending3287Lines = 0;
                }
                if (_pending3287PdfChunk.Length > 0)
                {
                    pending3287Text = _pending3287PdfChunk.ToString();
                    _pending3287PdfChunk.Clear();
                }
            }
            if (new3287Lines > 0)
            {
                EnqueueLinesToPrint(new3287Lines);
            }
            if (!string.IsNullOrEmpty(pending3287Text) && IsClusterPrinter3287)
            {
                var cfg = RoomDeviceManager.Instance?.Config;
                if (cfg != null && cfg.AutoGeneratePrinterPdfs)
                {
                    _pendingPdfJobBuffer.Append(pending3287Text);
                    _lastSpoolAppendTime = Time.unscaledTime;
                }
            }

            // Drain incoming built-in sockdev TCP print stream (when no external Flashback server owns the port)
            int newSockLines = 0;
            string pendingSockText = null;
            lock (_sockDevLock)
            {
                if (_pendingSockDevLines > 0)
                {
                    newSockLines = _pendingSockDevLines;
                    _pendingSockDevLines = 0;
                }
                if (_pendingSockDevChunk.Length > 0)
                {
                    pendingSockText = _pendingSockDevChunk.ToString();
                    _pendingSockDevChunk.Clear();
                }
            }
            if (newSockLines > 0)
            {
                EnqueueLinesToPrint(newSockLines);
                ComputerRoomCat.StartleIfNappingOn("PRINTER_1403");
            }
            if (!string.IsNullOrEmpty(pendingSockText) && IsSockDevPrinter && IsBuiltInSockDevConnected)
            {
                var cfg = RoomDeviceManager.Instance?.Config;
                if (cfg != null && cfg.AutoGeneratePrinterPdfs)
                {
                    _pendingPdfJobBuffer.Append(pendingSockText);
                    _lastSpoolAppendTime = Time.unscaledTime;
                }
            }

            DrainPendingSpoolPollResult();

            if (!_spoolPollPhaseInitialized)
            {
                _spoolPollPhaseInitialized = true;
                int phaseIdx = System.Threading.Interlocked.Increment(ref _sNextSpoolPollPhaseIndex);
                _spoolPollTimer = (phaseIdx % 8) * 0.05f;
            }

            _spoolPollTimer += Time.unscaledDeltaTime;
            if (_spoolPollTimer >= 0.4f)
            {
                _spoolPollTimer = 0f;
                PollSpoolFileGrowth();
            }

            float inactivityThreshold = IsClusterPrinter3287 ? PdfJob3287InactivitySeconds : PdfJobInactivitySeconds;
            if (_pendingPdfJobBuffer.Length > 0 && (Time.unscaledTime - _lastSpoolAppendTime) >= inactivityThreshold)
            {
                FlushPendingPdfJob();
            }

            // Cap continuous animation & sound effects to 30s per job (data/PDF capture continues unaffected)
            if (_queuedLinesToPrint > 0 || _printActivityTimer > 0f)
            {
                _continuousPrintEffectElapsed += Time.deltaTime;
                if (_continuousPrintEffectElapsed >= MaxContinuousPrintEffectSeconds)
                {
                    _printEffectCappedForJob = true;
                    _queuedLinesToPrint = 0;
                    _printActivityTimer = 0f;
                    _lineStepCooldown = 0f;
                }
            }
            else if ((Time.unscaledTime - _lastPrintDataReceivedTime) >= PrintJobIdleResetSeconds)
            {
                _continuousPrintEffectElapsed = 0f;
                _printEffectCappedForJob = false;
            }

            // One crisp impact/pass sound per queued line printed (impact/dot-matrix printers only).
            // IBM 3800 Model 1 is an electrophotographic laser printer: zero impact strikes —
            // it drives a smooth continuous paper-web & fuser loop instead.
            float lineInterval = 1f / GetAuthenticLinesPerSecond();
            if (_lineStepCooldown > 0f)
                _lineStepCooldown -= Time.deltaTime;

            if (_queuedLinesToPrint > 0 && _lineStepCooldown <= 0f)
            {
                int linesConsumed = IsLaserPrinter3800
                    ? Mathf.Clamp(Mathf.CeilToInt(Time.deltaTime * GetAuthenticLinesPerSecond()), 1, _queuedLinesToPrint)
                    : 1;
                _queuedLinesToPrint -= linesConsumed;
                _lineStepCooldown = IsLaserPrinter3800 ? 0f : lineInterval;
                _printActivityTimer = Mathf.Max(_printActivityTimer, IsLaserPrinter3800 ? 0.35f : (lineInterval + 0.04f));

                // Start a fresh bidirectional head sweep on tabletop dot-matrix printers (3287 / Proprinter XL)
                if (IsTabletopDotMatrixVisual)
                {
                    _headSweepRight = !_headSweepRight;
                    _headSweepProgress = 0f;
                }

                if (!IsLaserPrinter3800 && _printSource != null && !IsSilenced)
                {
                    AudioClip clip;
                    if (IsClusterPrinter3287 || VisualStyle == "3287")
                        clip = MainframeAudioSynth.Printer3287Line;
                    else if (VisualStyle == "Proprinter")
                        clip = MainframeAudioSynth.PrinterProprinterLine;
                    else
                        clip = MainframeAudioSynth.Printer1403Line;

                    float vol = (IsTabletopDotMatrixVisual ? 0.32f : 0.36f) * RoomAudioMix.PrintersVolume;
                    if (vol > 0.001f)
                    {
                        _printSource.pitch = IsTabletopDotMatrixVisual
                            ? UnityEngine.Random.Range(0.94f, 1.06f)
                            : UnityEngine.Random.Range(0.97f, 1.03f);
                        _printSource.PlayOneShot(clip, vol);
                    }
                }
            }

            if (_laserLoopSource != null)
            {
                bool wantLaserSound = IsLaserPrinter3800 && _printActivityTimer > 0f && !IsSilenced && !RoomAudioMix.Muted;
                float targetGain = wantLaserSound ? (0.30f * RoomAudioMix.PrintersVolume) : 0f;
                _laserLoopGain = Mathf.MoveTowards(_laserLoopGain, targetGain, Time.deltaTime * (wantLaserSound ? 1.4f : 0.9f));
                _laserLoopSource.volume = _laserLoopGain;
                if (_laserLoopGain > 0.002f && !_laserLoopSource.isPlaying)
                    _laserLoopSource.Play();
                else if (_laserLoopGain <= 0.002f && _laserLoopSource.isPlaying)
                    _laserLoopSource.Stop();
            }

            if (_printActivityTimer > 0f)
                _printActivityTimer = Mathf.Max(0f, _printActivityTimer - Time.deltaTime);

            if (_greenbarStack != null)
            {
                if (_printActivityTimer > 0f)
                {
                    float feedJitter = IsLaserPrinter3800
                        ? Mathf.Sin(Time.time * 10f) * 0.003f // Smooth continuous-web laser stacker motion
                        : Mathf.Sin(Time.time * 42f) * 0.008f;
                    _greenbarStack.localPosition = _greenbarBasePos + new Vector3(0f, feedJitter, 0f);
                }
                else
                {
                    _greenbarStack.localPosition = _greenbarBasePos;
                }
            }

            if (_dotMatrixHead != null)
            {
                if (_headSweepProgress < 1f)
                {
                    _headSweepProgress = Mathf.Min(1f, _headSweepProgress + Time.deltaTime / Mathf.Max(0.08f, lineInterval));
                    float xOff = _headSweepRight
                        ? Mathf.Lerp(-0.17f, 0.17f, _headSweepProgress)
                        : Mathf.Lerp(0.17f, -0.17f, _headSweepProgress);
                    _dotMatrixHead.localPosition = _dotMatrixHeadBasePos + new Vector3(xOff, 0f, 0f);
                }
                else if (_printActivityTimer <= 0f)
                {
                    _dotMatrixHead.localPosition = Vector3.MoveTowards(_dotMatrixHead.localPosition, _dotMatrixHeadBasePos, Time.deltaTime * 0.4f);
                }
            }

            if (ReadyLedRenderer != null)
            {
                float dt = Time.deltaTime;
                bool printingNow = _printActivityTimer > 0f;
                int ledState;
                if (IsClusterPrinter3287)
                {
                    ledState = printingNow ? 3 : (Is3287Connected ? 2 : (_isConnecting3287 ? 1 : 0));
                }
                else
                {
                    var mgr = RoomDeviceManager.Instance;
                    bool online = mgr == null ||
                                  (mgr.LatestSnapshot != null && mgr.LatestSnapshot.Connected) ||
                                  (mgr.Client != null && mgr.Client.IsSimulated);
                    ledState = printingNow ? 3 : (online ? 2 : 0);
                }

                // Warm 1970s incandescent tungsten filament glow & afterglow on 1403 / 3211 / 3287 / Proprinter bulbs
                bool printPulse = (Time.time * 9.5f) % 1f < 0.62f;
                float readyTarget = ledState >= 2 ? 1f : (ledState == 1 ? (0.4f + 0.6f * (0.5f + 0.5f * Mathf.Sin(Time.time * 5.5f))) : 0f);
                float printTarget = ledState == 3 ? (printPulse ? 1f : 0.45f) : 0f;
                float notReadyTarget = ledState == 0 ? 1f : 0f;

                float prevReady = _readyBulbGlow;
                float prevPrint = _printBulbGlow;
                float prevNotReady = _notReadyBulbGlow;

                _readyBulbGlow    = Mathf.MoveTowards(_readyBulbGlow,    readyTarget,    (readyTarget    > _readyBulbGlow    ? 18f : 5.5f) * dt);
                _printBulbGlow    = Mathf.MoveTowards(_printBulbGlow,    printTarget,    (printTarget    > _printBulbGlow    ? 20f : 6.0f) * dt);
                _notReadyBulbGlow = Mathf.MoveTowards(_notReadyBulbGlow, notReadyTarget, (notReadyTarget > _notReadyBulbGlow ? 18f : 5.5f) * dt);

                bool lensesChanged = _printerLensesDirty || ledState == 1 || ledState == 3 ||
                                     Mathf.Abs(_readyBulbGlow - prevReady) > 0.0001f ||
                                     Mathf.Abs(_printBulbGlow - prevPrint) > 0.0001f ||
                                     Mathf.Abs(_notReadyBulbGlow - prevNotReady) > 0.0001f;
                if (lensesChanged)
                {
                    _printerLensesDirty = false;
                    Color readyOff = IsClusterPrinter3287 ? new Color(0.20f, 0.07f, 0.06f) : new Color(0.10f, 0.16f, 0.09f);
                    Color readyLit = ledState == 1
                        ? new Color(1.00f, 0.72f, 0.20f) // Warm golden-amber while connecting
                        : Color.Lerp(new Color(0.52f, 0.90f, 0.30f), new Color(1.00f, 0.78f, 0.24f), _printBulbGlow * 0.65f);
                    float readyGlow = Mathf.Max(_readyBulbGlow, _printBulbGlow);
                    ApplyPanelLensGlow(ReadyLedRenderer, Color.Lerp(readyOff, readyLit, readyGlow), readyGlow * readyGlow * (1.75f + _printBulbGlow * 0.75f));

                    // IBM 1403 / 3211 backlit incandescent NOT READY, START, and STOP lenses
                    if (_notReadyLedRenderer != null)
                    {
                        Color nrLit = new Color(1.00f, 0.68f, 0.18f);
                        ApplyPanelLensGlow(_notReadyLedRenderer, Color.Lerp(new Color(0.22f, 0.19f, 0.15f), nrLit, _notReadyBulbGlow), _notReadyBulbGlow * _notReadyBulbGlow * 1.75f);
                    }

                    if (_startButtonRenderer != null)
                    {
                        Color stLit = new Color(0.46f, 0.86f, 0.28f);
                        ApplyPanelLensGlow(_startButtonRenderer, Color.Lerp(new Color(0.11f, 0.24f, 0.11f), stLit, _readyBulbGlow), _readyBulbGlow * _readyBulbGlow * (0.95f + _printBulbGlow * 0.65f));
                    }

                    if (_stopButtonRenderer != null)
                    {
                        Color spLit = new Color(1.00f, 0.30f, 0.16f);
                        ApplyPanelLensGlow(_stopButtonRenderer, Color.Lerp(new Color(0.28f, 0.09f, 0.08f), spLit, _notReadyBulbGlow), _notReadyBulbGlow * _notReadyBulbGlow * 1.65f);
                    }
                }
            }
        }

        private void ApplyPanelLensGlow(Renderer target, Color baseColor, float emissionIntensity)
        {
            if (target == null) return;
            if (_ledMpb == null) _ledMpb = new MaterialPropertyBlock();
            target.GetPropertyBlock(_ledMpb);
            _ledMpb.SetColor(BaseColorId, baseColor);
            _ledMpb.SetColor(EmissionColorId, emissionIntensity > 0.001f ? baseColor * emissionIntensity : Color.black);
            target.SetPropertyBlock(_ledMpb);
        }
    }
}
