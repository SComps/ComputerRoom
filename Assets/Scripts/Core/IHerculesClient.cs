using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ComputerRoom.Core
{
    public interface IHerculesClient
    {
        bool IsSimulated { get; }
        string EndpointUrl { get; }

        Task<bool> TestConnectionAsync(CancellationToken ct = default);
        Task<HerculesCommandResult> SendCommandAsync(string command, CancellationToken ct = default);
        Task<string> GetSyslogAsync(int maxLines = 80, CancellationToken ct = default);
        Task<HerculesSystemSnapshot> DiscoverConfigurationAsync(CancellationToken ct = default);
        Task<HerculesSilentTelemetry> GetSilentTelemetryAsync(CancellationToken ct = default);
        Task<HerculesCpuRegisterSnapshot> GetCpuRegistersAsync(CancellationToken ct = default);
        Task<HerculesCommandResult> SendCardDeckViaSockDevAsync(int port, byte[] payload, CancellationToken ct = default);
    }

    /// <summary>
    /// HTTP/1.0-tolerant Hercules client using raw TcpClient so non-standard HTTP status/header framing
    /// from Hercules' built-in HTTP server never triggers .NET HttpWebRequest protocol violations.
    /// </summary>
    public class HttpHerculesClient : IHerculesClient
    {
        private readonly string _host;
        private readonly int _port;
        private readonly string _basicAuthHeader;
        private readonly int _timeoutMs;

        public bool IsSimulated => false;
        public string EndpointUrl { get; }

        public HttpHerculesClient(string baseUrl, string username = "", string password = "", int timeoutSeconds = 5)
        {
            EndpointUrl = string.IsNullOrWhiteSpace(baseUrl) ? "http://127.0.0.1:8038" : baseUrl.TrimEnd('/');
            if (Uri.TryCreate(EndpointUrl, UriKind.Absolute, out var uri))
            {
                _host = uri.Host;
                _port = uri.Port > 0 ? uri.Port : 8038;
            }
            else
            {
                _host = "127.0.0.1";
                _port = 8038;
            }

            if (!string.IsNullOrEmpty(username))
            {
                var token = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{username}:{password ?? ""}"));
                _basicAuthHeader = $"Basic {token}";
            }

            _timeoutMs = Math.Max(1000, timeoutSeconds * 1000);
        }

        public async Task<bool> TestConnectionAsync(CancellationToken ct = default)
        {
            try
            {
                var result = await SendCommandAsync("version", ct);
                return result.Success;
            }
            catch
            {
                return false;
            }
        }

        public void SetPreferredScpPrefix(string prefix)
        {
            if (!string.IsNullOrWhiteSpace(prefix) && (prefix[0] == '.' || prefix[0] == '/'))
                _scpPrefix = prefix[0];
        }

        private char _scpPrefix = '/';
        private bool _apiV1Probed;
        private bool _supportsApiV1;
        private bool _xmlRatesSupported = true;
        // Serialize all HTTP requests to Hercules so its built-in httpserv.c (especially on Windows)
        // is never hit by concurrent overlapping connections.
        private readonly SemaphoreSlim _httpGate = new SemaphoreSlim(1, 1);

        private async Task EnsureApiV1ProbedAsync(CancellationToken ct)
        {
            if (_apiV1Probed) return;
            _apiV1Probed = true;
            try
            {
                var body = await HttpGetRawAsync("/cgi-bin/api/v1", ct);
                _supportsApiV1 = !string.IsNullOrEmpty(body) &&
                                 body.IndexOf("\"APIs\"", StringComparison.OrdinalIgnoreCase) >= 0 &&
                                 body.IndexOf("\"devices\"", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch
            {
                _supportsApiV1 = false;
            }
        }

        public async Task<HerculesCommandResult> SendCommandAsync(string command, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(command))
            {
                return new HerculesCommandResult
                {
                    Success = false,
                    Command = command ?? "",
                    ErrorMessage = "Command cannot be empty."
                };
            }

            try
            {
                string trimmed = command.Trim();
                bool isScp = trimmed.Length > 1 && (trimmed[0] == '/' || trimmed[0] == '.');
                string effectiveCmd = (isScp && trimmed[0] != _scpPrefix)
                    ? (_scpPrefix + trimmed.Substring(1))
                    : trimmed;

                var pre = await SendRawCommandOnceAsync(effectiveCmd, ct);

                // If Hercules rejects '/' (or '.') with HHC01600E Unknown command /... (or .),
                // automatically flip the sticky SCP prefix for this session and retry immediately.
                if (isScp && IsUnknownScpPrefixError(pre, effectiveCmd[0]))
                {
                    char altPrefix = effectiveCmd[0] == '/' ? '.' : '/';
                    _scpPrefix = altPrefix;
                    effectiveCmd = altPrefix + trimmed.Substring(1);
                    pre = await SendRawCommandOnceAsync(effectiveCmd, ct);
                }

                return new HerculesCommandResult
                {
                    Success = true,
                    Command = effectiveCmd,
                    Output = pre
                };
            }
            catch (Exception ex)
            {
                return new HerculesCommandResult
                {
                    Success = false,
                    Command = command,
                    ErrorMessage = ex.Message
                };
            }
        }

        private async Task<string> SendRawCommandOnceAsync(string cmd, CancellationToken ct)
        {
            var encoded = Uri.EscapeDataString(cmd);
            var path = $"/cgi-bin/tasks/cmd?cmd={encoded}";
            var body = await HttpGetRawAsync(path, ct);
            return HerculesDevlistParser.ExtractPreText(body);
        }

        private static bool IsUnknownScpPrefixError(string output, char usedPrefix)
        {
            if (string.IsNullOrEmpty(output))
                return false;
            if (usedPrefix == '.' &&
                (output.IndexOf("HHC00002E", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 output.IndexOf("SCLP console not receiving operator commands", StringComparison.OrdinalIgnoreCase) >= 0))
                return true;
            return output.IndexOf($"HHC01600E Unknown command {usedPrefix}", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   output.IndexOf($"Unknown command {usedPrefix}", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public async Task<string> GetSyslogAsync(int maxLines = 80, CancellationToken ct = default)
        {
            if (_supportsApiV1)
            {
                try
                {
                    var json = await HttpGetRawAsync($"/cgi-bin/api/v1/syslog?msgcount={maxLines}", ct);
                    var lines = ParseJsonStringArrayField(json, "syslog");
                    if (lines != null)
                        return TrimToLastLines(string.Join("\n", lines), maxLines);
                }
                catch { }
            }

            var body = await HttpGetRawAsync($"/cgi-bin/tasks/syslog?msgcount={maxLines}", ct);
            return TrimToLastLines(HerculesDevlistParser.ExtractPreText(body), maxLines);
        }

        private static string TrimToLastLines(string text, int maxLines)
        {
            if (string.IsNullOrEmpty(text) || maxLines <= 0)
                return text ?? "";

            int count = 0;
            for (int i = text.Length - 1; i >= 0; i--)
            {
                if (text[i] == '\n')
                {
                    count++;
                    if (count > maxLines)
                        return text.Substring(i + 1);
                }
            }
            return text;
        }

        public async Task<HerculesSystemSnapshot> DiscoverConfigurationAsync(CancellationToken ct = default)
        {
            var snapshot = new HerculesSystemSnapshot
            {
                SourceUrl = EndpointUrl,
                IsSimulated = false,
                TimestampUtc = DateTime.UtcNow.ToString("O")
            };

            await EnsureApiV1ProbedAsync(ct);
            snapshot.SupportsJsonApiV1 = _supportsApiV1;

            var devlistRes = await SendCommandAsync("devlist", ct);
            if (!devlistRes.Success)
            {
                snapshot.Connected = false;
                snapshot.ErrorMessage = devlistRes.ErrorMessage;
                return snapshot;
            }

            snapshot.Connected = true;
            snapshot.Devices = HerculesDevlistParser.ParseDevlist(devlistRes.Output);
            _scpPrefix = HerculesDevlistParser.DetectScpPrefixFromDevlist(snapshot.Devices);

            var cnslRes = await SendCommandAsync("cnslport", ct);
            snapshot.Tn3270Port = cnslRes.Success
                ? HerculesDevlistParser.ParseCnslPort(cnslRes.Output, 3270)
                : 3270;

            foreach (var d in snapshot.Devices)
            {
                if ((d.Category == HerculesDeviceCategory.Terminal3270 || d.DeviceType.StartsWith("3270")) && d.TerminalPort <= 0)
                    d.TerminalPort = snapshot.Tn3270Port;
            }

            var archRes = await SendCommandAsync("archmode", ct);
            if (archRes.Success)
                snapshot.ArchMode = HerculesDevlistParser.ParseArchMode(archRes.Output);

            var verRes = await SendCommandAsync("version", ct);
            if (verRes.Success)
                snapshot.VersionText = verRes.Output;

            return snapshot;
        }

        public async Task<HerculesSilentTelemetry> GetSilentTelemetryAsync(CancellationToken ct = default)
        {
            var telemetry = new HerculesSilentTelemetry();
            try
            {
                await EnsureApiV1ProbedAsync(ct);

                if (_supportsApiV1)
                {
                    var pswJson   = await HttpGetRawAsync("/cgi-bin/api/v1/psw", ct);
                    var devJson   = await HttpGetRawAsync("/cgi-bin/api/v1/devices", ct);
                    var ratesJson = await HttpGetRawAsync("/cgi-bin/api/v1/rates", ct);

                    // 1. Parse JSON PSW (supports both 64-bit S/370 and 128-bit z/Arch PSW)
                    ParsePswFromHexString(ExtractJsonStringField(pswJson, "psw"), out string pswText, out ulong pswBits, out bool isWait, out _, out _);
                    telemetry.PswText = pswText;
                    telemetry.PswBits = pswBits;
                    telemetry.IsCpuWait = isWait;

                    // 2. Parse JSON devices (includes status + IO[n] in assignment without running `devlist`)
                    ParseApiV1DevicesIntoTelemetry(devJson, telemetry.Devices);

                    // 3. Parse JSON rates (mipsrate in instructions/sec, siosrate, cpupct)
                    ParseApiV1Rates(ratesJson, telemetry);

                    telemetry.Success = true;
                    return telemetry;
                }

                // Classic Hercules fallback: /cgi-bin/registers/psw + /cgi-bin/debug/device/list + optional /cgi-bin/xml/rates
                var pswHtml = await HttpGetRawAsync("/cgi-bin/registers/psw", ct);
                var pswMatch = System.Text.RegularExpressions.Regex.Match(
                    pswHtml, @"PSW=([0-9A-Fa-f]{8})\s+([0-9A-Fa-f]{8})", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (pswMatch.Success)
                {
                    ParsePswFromHexString($"{pswMatch.Groups[1].Value} {pswMatch.Groups[2].Value}",
                        out string pswText, out ulong pswBits, out bool isWait, out _, out _);
                    telemetry.PswText = pswText;
                    telemetry.PswBits = pswBits;
                    telemetry.IsCpuWait = isWait;
                }

                var devHtml = await HttpGetRawAsync("/cgi-bin/debug/device/list", ct);
                var rowMatches = System.Text.RegularExpressions.Regex.Matches(
                    devHtml,
                    @"<tr><td>([0-9A-Fa-f]{3,4})</td><td>.*?</td><td>([^<]*)</td><td>([^<]*)</td><td>([^<]*)</td></tr>",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);

                foreach (System.Text.RegularExpressions.Match m in rowMatches)
                {
                    var flags = m.Groups[4].Value.Trim();
                    telemetry.Devices.Add(new HerculesSilentDeviceState
                    {
                        CuuAddress = m.Groups[1].Value.ToUpperInvariant().PadLeft(4, '0'),
                        DeviceClass = m.Groups[2].Value.Trim().ToUpperInvariant(),
                        DeviceType = m.Groups[3].Value.Trim().ToUpperInvariant(),
                        StatusFlags = flags,
                        IsOpen = flags.IndexOf("open", StringComparison.OrdinalIgnoreCase) >= 0,
                        IsBusy = flags.IndexOf("busy", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 flags.IndexOf("pending", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 flags.IndexOf("active", StringComparison.OrdinalIgnoreCase) >= 0
                    });
                }

                if (_xmlRatesSupported)
                {
                    try
                    {
                        var xml = await HttpGetRawAsync("/cgi-bin/xml/rates", ct);
                        var mipsM = System.Text.RegularExpressions.Regex.Match(xml, @"<mips>([0-9.]+)</mips>", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        var sioM = System.Text.RegularExpressions.Regex.Match(xml, @"<siosrate>(\d+)</siosrate>", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        if (mipsM.Success && float.TryParse(mipsM.Groups[1].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float mips))
                        {
                            telemetry.HasRates = true;
                            telemetry.MipsRate = mips;
                            if (sioM.Success && int.TryParse(sioM.Groups[1].Value, out int sio))
                                telemetry.SiosRate = sio;
                        }
                        else
                        {
                            _xmlRatesSupported = false;
                        }
                    }
                    catch
                    {
                        _xmlRatesSupported = false;
                    }
                }

                telemetry.Success = true;
            }
            catch
            {
                telemetry.Success = false;
            }

            return telemetry;
        }

        public async Task<HerculesCpuRegisterSnapshot> GetCpuRegistersAsync(CancellationToken ct = default)
        {
            var snap = new HerculesCpuRegisterSnapshot();
            try
            {
                await EnsureApiV1ProbedAsync(ct);

                if (_supportsApiV1)
                {
                    var cpusJson = await HttpGetRawAsync("/cgi-bin/api/v1/cpus", ct);
                    if (ParseApiV1Cpus(cpusJson, snap))
                        return snap;
                }

                var pswHtml = await HttpGetRawAsync("/cgi-bin/registers/psw", ct);
                var pswMatch = System.Text.RegularExpressions.Regex.Match(
                    pswHtml, @"PSW=([0-9A-Fa-f]{8})\s+([0-9A-Fa-f]{8})", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (pswMatch.Success)
                {
                    ParsePswFromHexString($"{pswMatch.Groups[1].Value} {pswMatch.Groups[2].Value}",
                        out string pswText, out ulong pswBits, out bool isWait, out bool isProb, out bool isZArch);
                    snap.PswText = pswText;
                    snap.PswBits = pswBits;
                    snap.IsCpuWait = isWait;
                    snap.IsProblemState = isProb;
                    snap.IsZArchPsw = isZArch;
                }

                var grHtml = await HttpGetRawAsync("/cgi-bin/registers/general", ct);
                var grMatches = System.Text.RegularExpressions.Regex.Matches(
                    grHtml, @"GR(\d{2})=([0-9A-Fa-f]{8})", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                foreach (System.Text.RegularExpressions.Match m in grMatches)
                {
                    if (int.TryParse(m.Groups[1].Value, out int idx) && idx >= 0 && idx < 16 &&
                        uint.TryParse(m.Groups[2].Value, System.Globalization.NumberStyles.HexNumber, null, out uint val))
                    {
                        snap.GeneralRegisters[idx] = val;
                    }
                }

                var crHtml = await HttpGetRawAsync("/cgi-bin/registers/control", ct);
                var crMatches = System.Text.RegularExpressions.Regex.Matches(
                    crHtml, @"CR(\d{2})=([0-9A-Fa-f]{8})", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                foreach (System.Text.RegularExpressions.Match m in crMatches)
                {
                    if (int.TryParse(m.Groups[1].Value, out int idx) && idx >= 0 && idx < 16 &&
                        uint.TryParse(m.Groups[2].Value, System.Globalization.NumberStyles.HexNumber, null, out uint val))
                    {
                        snap.ControlRegisters[idx] = val;
                    }
                }

                snap.Success = pswMatch.Success;
            }
            catch
            {
                snap.Success = false;
            }

            return snap;
        }

        private static void ParsePswFromHexString(string rawPsw, out string formatted, out ulong pswBits, out bool isWait, out bool isProblem, out bool isZArch)
        {
            formatted = "";
            pswBits = 0;
            isWait = false;
            isProblem = false;
            isZArch = false;
            if (string.IsNullOrWhiteSpace(rawPsw)) return;

            var hex = System.Text.RegularExpressions.Regex.Replace(rawPsw, @"[^0-9A-Fa-f]", "").ToUpperInvariant();
            if (hex.Length >= 32)
            {
                // 128-bit z/Arch PSW (first 32 bits contain wait/problem bits; last 64 bits are IA)
                isZArch = true;
                formatted = $"{hex.Substring(0, 8)} {hex.Substring(8, 8)} {hex.Substring(16, 8)} {hex.Substring(24, 8)}";
                if (uint.TryParse(hex.Substring(0, 8), System.Globalization.NumberStyles.HexNumber, null, out uint w1) &&
                    uint.TryParse(hex.Substring(24, 8), System.Globalization.NumberStyles.HexNumber, null, out uint iaLo))
                {
                    pswBits = ((ulong)w1 << 32) | iaLo;
                    isWait = (w1 & 0x00020000u) != 0;
                    isProblem = (w1 & 0x00010000u) != 0;
                }
            }
            else if (hex.Length >= 16)
            {
                formatted = $"{hex.Substring(0, 8)} {hex.Substring(8, 8)}";
                if (uint.TryParse(hex.Substring(0, 8), System.Globalization.NumberStyles.HexNumber, null, out uint w1) &&
                    uint.TryParse(hex.Substring(8, 8), System.Globalization.NumberStyles.HexNumber, null, out uint w2))
                {
                    pswBits = ((ulong)w1 << 32) | w2;
                    isWait = (w1 & 0x00020000u) != 0;
                    isProblem = (w1 & 0x00010000u) != 0;
                }
            }
        }

        private static string ExtractJsonStringField(string json, string fieldName)
        {
            if (string.IsNullOrEmpty(json)) return "";
            var m = System.Text.RegularExpressions.Regex.Match(
                json, $"\"{System.Text.RegularExpressions.Regex.Escape(fieldName)}\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            return m.Success ? UnescapeJsonString(m.Groups[1].Value) : "";
        }

        private static List<string> ParseJsonStringArrayField(string json, string fieldName)
        {
            if (string.IsNullOrEmpty(json)) return null;
            var arrMatch = System.Text.RegularExpressions.Regex.Match(
                json, $"\"{System.Text.RegularExpressions.Regex.Escape(fieldName)}\"\\s*:\\s*\\[(.*)\\]",
                System.Text.RegularExpressions.RegexOptions.Singleline);
            if (!arrMatch.Success) return null;

            var list = new List<string>();
            var itemMatches = System.Text.RegularExpressions.Regex.Matches(arrMatch.Groups[1].Value, "\"((?:[^\"\\\\]|\\\\.)*)\"");
            foreach (System.Text.RegularExpressions.Match im in itemMatches)
                list.Add(UnescapeJsonString(im.Groups[1].Value));
            return list;
        }

        private static string UnescapeJsonString(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf('\\') < 0) return s ?? "";
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < s.Length)
                {
                    char n = s[++i];
                    switch (n)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            if (i + 4 < s.Length && int.TryParse(s.Substring(i + 1, 4), System.Globalization.NumberStyles.HexNumber, null, out int code))
                            {
                                sb.Append((char)code);
                                i += 4;
                            }
                            break;
                        default: sb.Append(n); break;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        private static void ParseApiV1Rates(string json, HerculesSilentTelemetry telemetry)
        {
            if (string.IsNullOrEmpty(json)) return;
            var mMips = System.Text.RegularExpressions.Regex.Match(json, "\"mipsrate\"\\s*:\\s*(\\d+)");
            var mSio = System.Text.RegularExpressions.Regex.Match(json, "\"siosrate\"\\s*:\\s*(\\d+)");
            var mPct = System.Text.RegularExpressions.Regex.Match(json, "\"cpupct\"\\s*:\\s*(\\d+)");
            if (mMips.Success && long.TryParse(mMips.Groups[1].Value, out long rawMips))
            {
                telemetry.HasRates = true;
                telemetry.MipsRate = rawMips / 1000000f;
            }
            if (mSio.Success && int.TryParse(mSio.Groups[1].Value, out int sio))
                telemetry.SiosRate = sio;
            if (mPct.Success && int.TryParse(mPct.Groups[1].Value, out int pct))
                telemetry.CpuPercent = pct;
        }

        private static void ParseApiV1DevicesIntoTelemetry(string json, List<HerculesSilentDeviceState> devices)
        {
            if (string.IsNullOrEmpty(json)) return;
            var objMatches = System.Text.RegularExpressions.Regex.Matches(
                json,
                @"\{\s*""devnum""\s*:\s*""([^""]+)""\s*,\s*""subchannel""\s*:\s*""[^""]*""\s*,\s*""devclass""\s*:\s*""([^""]*)""\s*,\s*""devtype""\s*:\s*""([^""]*)""\s*,\s*""status""\s*:\s*""([^""]*)""\s*,\s*""assignment""\s*:\s*""((?:[^""\\]|\\.)*)""\s*\}");
            foreach (System.Text.RegularExpressions.Match m in objMatches)
            {
                string flags = m.Groups[4].Value.Trim();
                string assignment = UnescapeJsonString(m.Groups[5].Value);
                string devClass = m.Groups[2].Value.Trim().ToUpperInvariant();
                int ioCount = -1;
                var ioM = System.Text.RegularExpressions.Regex.Match(assignment, @"IO\[(\d+)\]");
                if (ioM.Success && int.TryParse(ioM.Groups[1].Value, out int parsedIo))
                    ioCount = parsedIo;

                bool intrq = System.Text.RegularExpressions.Regex.IsMatch(
                    assignment, @"\bintrq\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                bool readOnly = System.Text.RegularExpressions.Regex.IsMatch(
                    assignment, @"\b(ro|readonly)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

                long tapeBlockPos = -1;
                if (devClass == "TAPE")
                {
                    var blkM = System.Text.RegularExpressions.Regex.Match(
                        assignment, @"\b(?:block|blk|pos)[=:\s\[]+(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (blkM.Success && long.TryParse(blkM.Groups[1].Value, out long parsedBlk))
                        tapeBlockPos = parsedBlk;
                    else if (System.Text.RegularExpressions.Regex.IsMatch(assignment, @"\bbot\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                        tapeBlockPos = 0;
                }

                long netPackets = -1;
                var txM = System.Text.RegularExpressions.Regex.Match(assignment, @"\btx\[(\d+)\]", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                var rxM = System.Text.RegularExpressions.Regex.Match(assignment, @"\brx\[(\d+)\]", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (txM.Success || rxM.Success)
                {
                    long tx = txM.Success && long.TryParse(txM.Groups[1].Value, out long tv) ? tv : 0;
                    long rx = rxM.Success && long.TryParse(rxM.Groups[1].Value, out long rv) ? rv : 0;
                    netPackets = tx + rx;
                }

                bool isPending = flags.IndexOf("pending", StringComparison.OrdinalIgnoreCase) >= 0;

                devices.Add(new HerculesSilentDeviceState
                {
                    CuuAddress = m.Groups[1].Value.Trim().ToUpperInvariant().PadLeft(4, '0'),
                    DeviceClass = devClass,
                    DeviceType = m.Groups[3].Value.Trim().ToUpperInvariant(),
                    StatusFlags = flags,
                    AssignmentText = assignment,
                    IsOpen = flags.IndexOf("open", StringComparison.OrdinalIgnoreCase) >= 0,
                    IsBusy = flags.IndexOf("busy", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             isPending ||
                             flags.IndexOf("active", StringComparison.OrdinalIgnoreCase) >= 0,
                    IsPending = isPending,
                    InterventionRequired = intrq,
                    IsReadOnly = readOnly,
                    IoCount = ioCount,
                    TapeBlockPos = tapeBlockPos,
                    NetPackets = netPackets
                });
            }
        }

        private static bool ParseApiV1Cpus(string json, HerculesCpuRegisterSnapshot snap)
        {
            if (string.IsNullOrEmpty(json) || json.IndexOf("\"cpus\"", StringComparison.OrdinalIgnoreCase) < 0)
                return false;

            // Count online CPUs
            var onlineMatches = System.Text.RegularExpressions.Regex.Matches(json, "\"online\"\\s*:\\s*true");
            snap.OnlineCpuCount = onlineMatches.Count;

            // Extract first CPU block (CPU0000) for front-panel PSW & register display
            int firstCpuStart = json.IndexOf("\"cpuid\"", StringComparison.OrdinalIgnoreCase);
            if (firstCpuStart < 0) return false;
            int nextCpuStart = json.IndexOf("\"cpuid\"", firstCpuStart + 7, StringComparison.OrdinalIgnoreCase);
            string cpuBlock = nextCpuStart > firstCpuStart ? json.Substring(firstCpuStart, nextCpuStart - firstCpuStart) : json.Substring(firstCpuStart);

            snap.ArchMode = ExtractJsonStringField(cpuBlock, "mode");
            var pctM = System.Text.RegularExpressions.Regex.Match(cpuBlock, "\"percent\"\\s*:\\s*(\\d+)");
            if (pctM.Success && int.TryParse(pctM.Groups[1].Value, out int pct))
                snap.CpuPercent = pct;

            string pswRaw = ExtractJsonStringField(cpuBlock, "PSW");
            if (string.IsNullOrEmpty(pswRaw)) return false;

            ParsePswFromHexString(pswRaw, out string pswText, out ulong pswBits, out bool isWait, out bool isProb, out bool isZArch);
            snap.PswText = pswText;
            snap.PswBits = pswBits;
            snap.IsCpuWait = isWait;
            snap.IsProblemState = isProb;
            snap.IsZArchPsw = isZArch;

            var grMatches = System.Text.RegularExpressions.Regex.Matches(cpuBlock, "\"GR(\\d{1,2})\"\\s*:\\s*\"([0-9A-Fa-f]{8,16})\"");
            foreach (System.Text.RegularExpressions.Match m in grMatches)
            {
                if (int.TryParse(m.Groups[1].Value, out int idx) && idx >= 0 && idx < 16)
                {
                    string h = m.Groups[2].Value;
                    if (h.Length > 8) h = h.Substring(h.Length - 8); // Low 32 bits for S/370 blinkenlights
                    if (uint.TryParse(h, System.Globalization.NumberStyles.HexNumber, null, out uint val))
                        snap.GeneralRegisters[idx] = val;
                }
            }

            var crMatches = System.Text.RegularExpressions.Regex.Matches(cpuBlock, "\"CR(\\d{1,2})\"\\s*:\\s*\"([0-9A-Fa-f]{8,16})\"");
            foreach (System.Text.RegularExpressions.Match m in crMatches)
            {
                if (int.TryParse(m.Groups[1].Value, out int idx) && idx >= 0 && idx < 16)
                {
                    string h = m.Groups[2].Value;
                    if (h.Length > 8) h = h.Substring(h.Length - 8);
                    if (uint.TryParse(h, System.Globalization.NumberStyles.HexNumber, null, out uint val))
                        snap.ControlRegisters[idx] = val;
                }
            }

            snap.Success = true;
            return true;
        }

        public async Task<HerculesCommandResult> SendCardDeckViaSockDevAsync(int port, byte[] payload, CancellationToken ct = default)
        {
            try
            {
                using (var tcp = new TcpClient())
                {
                    var connectTask = tcp.ConnectAsync(_host, port);
                    var timeoutTask = Task.Delay(_timeoutMs, ct);
                    var completed = await Task.WhenAny(connectTask, timeoutTask);
                    if (completed != connectTask)
                        throw new TimeoutException($"Timed out connecting to Hercules sockdev {_host}:{port}.");
                    await connectTask;

                    using (var stream = tcp.GetStream())
                    {
                        stream.WriteTimeout = _timeoutMs;
                        await stream.WriteAsync(payload, 0, payload.Length, ct);
                        await stream.FlushAsync(ct);
                    }
                }

                return new HerculesCommandResult
                {
                    Success = true,
                    Command = $"sockdev {_host}:{port} ({payload.Length} bytes)",
                    Output = $"Submitted {payload.Length} bytes to {_host}:{port}."
                };
            }
            catch (Exception ex)
            {
                return new HerculesCommandResult
                {
                    Success = false,
                    Command = $"sockdev {_host}:{port}",
                    ErrorMessage = ex.Message
                };
            }
        }

        private async Task<string> HttpGetRawAsync(string path, CancellationToken ct)
        {
            await _httpGate.WaitAsync(ct);
            try
            {
                using (var tcp = new TcpClient())
                {
                    var connectTask = tcp.ConnectAsync(_host, _port);
                    var timeoutTask = Task.Delay(_timeoutMs, ct);
                    var completed = await Task.WhenAny(connectTask, timeoutTask);
                    if (completed != connectTask)
                        throw new TimeoutException($"Timed out connecting to Hercules at {_host}:{_port}.");
                    await connectTask;

                    using (var stream = tcp.GetStream())
                    {
                        stream.ReadTimeout = _timeoutMs;
                        stream.WriteTimeout = _timeoutMs;

                        var reqBuilder = new StringBuilder();
                        reqBuilder.Append($"GET {path} HTTP/1.0\r\n");
                        reqBuilder.Append($"Host: {_host}:{_port}\r\n");
                        reqBuilder.Append("Connection: close\r\n");
                        if (!string.IsNullOrEmpty(_basicAuthHeader))
                            reqBuilder.Append($"Authorization: {_basicAuthHeader}\r\n");
                        reqBuilder.Append("\r\n");

                        var reqBytes = Encoding.ASCII.GetBytes(reqBuilder.ToString());
                        await stream.WriteAsync(reqBytes, 0, reqBytes.Length, ct);
                        await stream.FlushAsync(ct);

                        using (var ms = new MemoryStream())
                        {
                            var buffer = new byte[4096];
                            while (true)
                            {
                                var readTask = stream.ReadAsync(buffer, 0, buffer.Length, ct);
                                var readTimeout = Task.Delay(_timeoutMs, ct);
                                var done = await Task.WhenAny(readTask, readTimeout);
                                if (done != readTask)
                                    throw new TimeoutException($"Timed out reading HTTP response from {_host}:{_port}.");

                                var bytesRead = await readTask;
                                if (bytesRead <= 0)
                                    break;
                                ms.Write(buffer, 0, bytesRead);
                            }

                            try { tcp.Client.Shutdown(SocketShutdown.Both); } catch { }
                            var raw = Encoding.UTF8.GetString(ms.ToArray());
                            return StripHttpHeaders(raw);
                        }
                    }
                }
            }
            finally
            {
                _httpGate.Release();
            }
        }

        public static string StripHttpHeaders(string rawHttpResponse)
        {
            if (string.IsNullOrEmpty(rawHttpResponse))
                return string.Empty;

            var crlfIdx = rawHttpResponse.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            if (crlfIdx >= 0)
                return rawHttpResponse.Substring(crlfIdx + 4);

            var lfIdx = rawHttpResponse.IndexOf("\n\n", StringComparison.Ordinal);
            if (lfIdx >= 0)
                return rawHttpResponse.Substring(lfIdx + 2);

            return rawHttpResponse;
        }
    }

    /// <summary>
    /// Offline simulation fallback mirroring an MVS/CE S/370 Hercules configuration.
    /// </summary>
    public class MockHerculesClient : IHerculesClient
    {
        private readonly StringBuilder _syslog = new StringBuilder();
        private readonly HerculesSystemSnapshot _snapshot;

        public bool IsSimulated => true;
        public string EndpointUrl => "offline://simulation";

        public MockHerculesClient()
        {
            _syslog.AppendLine("HHC01413I Hercules Simulator (Offline Mode) — IBM System/370 MVS/CE");
            _syslog.AppendLine("HHC00100I Thread id 00001000, prio 0, name 'console' started");
            _syslog.AppendLine("HHC02204I archmode set to S/370");
            _syslog.AppendLine("IEA101A SPECIFY SYSTEM PARAMETERS FOR RELEASE 03.8 .VS2");

            const string defaultDevlist =
                "HHC02279I 0:0009 3215-C *syscons cmdpref '/' prompt IO[135] open\n" +
                "HHC02279I 0:000C 3505 3505 sockdev ascii autopad trunc eof IO[3]\n" +
                "HHC02279I      (no one currently connected)\n" +
                "HHC02279I 0:000D 3525 punchcards/pch00d.txt ebcdic IO[2] open\n" +
                "HHC02279I 0:000E 1403 1403 sockdev IO[8] open\n" +
                "HHC02279I 0:000F 3211 printers/prt00f.txt IO[2] open\n" +
                "HHC02279I 0:0010 3270 GROUP=CONSOLE IO[3]\n" +
                "HHC02279I 0:0015 1403 mvslog.txt IO[275] open\n" +
                "HHC02279I 0:001C 3505 * intrq IO[6]\n" +
                "HHC02279I 0:001D 3525 punchcards/pch01d.txt ascii IO[2] open\n" +
                "HHC02279I 0:0100 3420 * IO[6] maxsize=0 eotmargin=128K deonirq=N\n" +
                "HHC02279I 0:0101 3420 * IO[6] maxsize=0 eotmargin=128K deonirq=N\n" +
                "HHC02279I 0:0102 3420 * IO[6] maxsize=0 eotmargin=128K deonirq=N\n" +
                "HHC02279I 0:0103 3420 * IO[6] maxsize=0 eotmargin=128K deonirq=N\n" +
                "HHC02279I 0:0150 3350 DASD/mvsres.3350 [cu 3830] [560 cyls] IO[2612] open\n" +
                "HHC02279I 0:0151 3350 DASD/mvs000.3350 [cu 3830] [560 cyls] IO[214] open\n" +
                "HHC02279I 0:0152 3350 DASD/page00.3350 [cu 3830] [560 cyls] IO[448] open\n" +
                "HHC02279I 0:0153 3350 DASD/spool1.3350 [cu 3830] [560 cyls] IO[450] open\n" +
                "HHC02279I 0:0180 3380 DASD/pub000.3380 [cu 3880] [886 cyls] IO[1] open\n" +
                "HHC02279I 0:0190 3390 DASD/pub001.3390 [cu 3880] [1114 cyls] IO[1] open\n" +
                "HHC02279I 0:0220 2314 DASD/sortw1.2314 [cu 2314] [203 cyls] IO[3] open\n" +
                "HHC02279I 0:0221 2314 DASD/sortw2.2314 [cu 2314] [203 cyls] IO[3] open\n" +
                "HHC02279I 0:00C7 3287 * IO[1]\n" +
                "HHC02279I 0:0400 3270 * IO[6]\n" +
                "HHC02279I 0:0401 3270 * IO[6]\n" +
                "HHC02279I 0:0402 3270 * IO[6]";

            _snapshot = new HerculesSystemSnapshot
            {
                Connected = true,
                IsSimulated = true,
                SourceUrl = EndpointUrl,
                ArchMode = "S/370",
                VersionText = "Hercules Offline Simulation (MVS/CE S/370 Profile)",
                TimestampUtc = DateTime.UtcNow.ToString("O"),
                Devices = HerculesDevlistParser.ParseDevlist(defaultDevlist)
            };
        }

        public Task<bool> TestConnectionAsync(CancellationToken ct = default) => Task.FromResult(true);

        public Task<HerculesCommandResult> SendCommandAsync(string command, CancellationToken ct = default)
        {
            var cmd = (command ?? "").Trim();
            _syslog.AppendLine($"HHC01603I {cmd}");

            if (cmd.StartsWith("devinit ", StringComparison.OrdinalIgnoreCase))
            {
                var parts = cmd.Split(new[] { ' ' }, 3, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 3)
                {
                    var cuu = parts[1].ToUpperInvariant().PadLeft(4, '0');
                    var target = parts[2].Trim('"');
                    foreach (var d in _snapshot.Devices)
                    {
                        if (d.CuuAddress == cuu)
                        {
                            d.AttachedResource = target;
                            d.IsOpen = target != "*";
                            break;
                        }
                    }
                }
                _syslog.AppendLine($"HHC02245I {cmd} (simulated)");
            }
            else if (cmd.Equals("archmode", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(new HerculesCommandResult
                {
                    Success = true,
                    Command = cmd,
                    Output = $"HHC02204I Architecture mode is {_snapshot.ArchMode}"
                });
            }

            return Task.FromResult(new HerculesCommandResult
            {
                Success = true,
                Command = cmd,
                Output = $"[OFFLINE SIM] Executed: {cmd}"
            });
        }

        public Task<string> GetSyslogAsync(int maxLines = 80, CancellationToken ct = default) =>
            Task.FromResult(_syslog.ToString());

        public Task<HerculesSystemSnapshot> DiscoverConfigurationAsync(CancellationToken ct = default)
        {
            _snapshot.TimestampUtc = DateTime.UtcNow.ToString("O");
            return Task.FromResult(_snapshot);
        }

        public Task<HerculesSilentTelemetry> GetSilentTelemetryAsync(CancellationToken ct = default) =>
            Task.FromResult(new HerculesSilentTelemetry { Success = true, PswText = "070E0000 00000000", IsCpuWait = true });

        public Task<HerculesCpuRegisterSnapshot> GetCpuRegistersAsync(CancellationToken ct = default)
        {
            var snap = new HerculesCpuRegisterSnapshot
            {
                Success = true,
                PswText = "070E0000 00000000",
                PswBits = 0x070E000000000000UL,
                IsCpuWait = true,
                IsProblemState = false
            };
            return Task.FromResult(snap);
        }

        public Task<HerculesCommandResult> SendCardDeckViaSockDevAsync(int port, byte[] payload, CancellationToken ct = default)
        {
            _syslog.AppendLine($"HHC01603I [SIM] Card deck submitted to sockdev port {port} ({payload.Length} bytes)");
            return Task.FromResult(new HerculesCommandResult
            {
                Success = true,
                Command = $"sockdev :{port}",
                Output = $"[OFFLINE SIM] Streamed {payload.Length} bytes to sockdev port {port}."
            });
        }
    }
}
