using System;
using System.Collections.Generic;
using System.Net;
using System.Text.RegularExpressions;

namespace ComputerRoom.Core
{
    public static class HerculesDevlistParser
    {
        private static readonly Regex PreBlockRegex =
            new Regex(@"<PRE[^>]*>(.*?)</PRE>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

        // Matches: [optional HHCxxxxxI] <subchan>:<cuu> <devtype> <rest>
        // Example: HHC02279I 0:0100 3420 * IO[6] maxsize=0 eotmargin=128K deonirq=N
        private static readonly Regex DeviceLineRegex =
            new Regex(@"^(?:HHC\w+\s+)?([0-9A-Fa-f]+):([0-9A-Fa-f]{3,4})\s+(\S+)\s*(.*)$", RegexOptions.Compiled);

        private static readonly Regex IoCountRegex =
            new Regex(@"IO\[(\d+)\]", RegexOptions.Compiled);

        public static string ExtractPreText(string htmlOrText)
        {
            if (string.IsNullOrEmpty(htmlOrText))
                return string.Empty;

            var match = PreBlockRegex.Match(htmlOrText);
            var raw = match.Success ? match.Groups[1].Value : htmlOrText;
            return WebUtility.HtmlDecode(raw).Trim();
        }

        public static List<HerculesDeviceInfo> ParseDevlist(string rawResponse)
        {
            var text = ExtractPreText(rawResponse);
            var devices = new List<HerculesDeviceInfo>();
            if (string.IsNullOrWhiteSpace(text))
                return devices;

            var lines = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            HerculesDeviceInfo current = null;

            foreach (var rawLine in lines)
            {
                var line = rawLine.Trim();
                if (string.IsNullOrEmpty(line))
                    continue;

                var match = DeviceLineRegex.Match(line);
                if (match.Success)
                {
                    var dev = new HerculesDeviceInfo
                    {
                        Subchannel = match.Groups[1].Value.ToUpperInvariant(),
                        CuuAddress = match.Groups[2].Value.ToUpperInvariant().PadLeft(4, '0'),
                        DeviceType = match.Groups[3].Value.ToUpperInvariant(),
                        RawLine = line
                    };

                    var remainder = match.Groups[4].Value.Trim();
                    ParseRemainder(dev, remainder);
                    dev.Category = ClassifyDevice(dev.DeviceType, remainder);

                    // Ignore devices that cannot be represented as physical computer room cabinets
                    // (e.g. CTCA/CTCT, QETH, LCS, OSA, 3705/2703 comms).
                    if (dev.Category == HerculesDeviceCategory.Other)
                    {
                        current = null;
                        continue;
                    }

                    devices.Add(dev);
                    current = dev;
                }
                else if (current != null && line.Contains("("))
                {
                    // Continuation line such as: HHC02279I      (no one currently connected)
                    var note = Regex.Replace(line, @"^HHC\w+\s+", "").Trim();
                    current.StatusNote = string.IsNullOrEmpty(current.StatusNote)
                        ? note
                        : current.StatusNote + " " + note;
                }
            }

            return devices;
        }

        public static int ParseCnslPort(string rawResponse, int fallbackPort = 3270)
        {
            var text = ExtractPreText(rawResponse);
            if (string.IsNullOrWhiteSpace(text))
                return fallbackPort;

            var m = Regex.Match(text, @"port\s+(\d{2,5})", RegexOptions.IgnoreCase);
            if (m.Success && int.TryParse(m.Groups[1].Value, out int port) && port > 0)
                return port;

            return fallbackPort;
        }

        public static string ParseArchMode(string rawResponse)
        {
            var text = ExtractPreText(rawResponse);
            if (string.IsNullOrWhiteSpace(text))
                return "S/370";

            if (text.IndexOf("z/Arch", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("ESAME", StringComparison.OrdinalIgnoreCase) >= 0)
                return "z/Arch";

            if (text.IndexOf("ESA/390", StringComparison.OrdinalIgnoreCase) >= 0)
                return "ESA/390";

            if (text.IndexOf("S/370", StringComparison.OrdinalIgnoreCase) >= 0)
                return "S/370";

            return "S/370";
        }

        private static void ParseRemainder(HerculesDeviceInfo dev, string remainder)
        {
            if (string.IsNullOrWhiteSpace(remainder))
                return;

            var ioMatch = IoCountRegex.Match(remainder);
            if (ioMatch.Success && int.TryParse(ioMatch.Groups[1].Value, out var ioCount))
                dev.IoCount = ioCount;

            dev.IsOpen = Regex.IsMatch(remainder, @"\bopen\b", RegexOptions.IgnoreCase);
            dev.IsSockDev = Regex.IsMatch(remainder, @"\bsockdev\b", RegexOptions.IgnoreCase);

            if (Regex.IsMatch(remainder, @"\bebcdic\b", RegexOptions.IgnoreCase))
                dev.CardEncodingMode = "ebcdic";
            else
                dev.CardEncodingMode = "ascii";

            var tokens = remainder.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length > 0)
            {
                // Skip CCKD64/CCKD32 marker tokens like "*64*" or "*32*" so AttachedResource gets the actual filename
                int resIdx = 0;
                while (resIdx < tokens.Length &&
                       (tokens[resIdx] == "*64*" || tokens[resIdx] == "*32*"))
                {
                    resIdx++;
                }
                if (resIdx < tokens.Length)
                {
                    dev.AttachedResource = tokens[resIdx];
                    if (dev.IsSockDev && int.TryParse(tokens[resIdx], out var port))
                        dev.SockDevPort = port;
                }
            }

            var cuMatch = Regex.Match(remainder, @"\[cu\s+([^\]]+)\]", RegexOptions.IgnoreCase);
            if (cuMatch.Success)
                dev.ControlUnit = cuMatch.Groups[1].Value.Trim();

            var txMatch = Regex.Match(remainder, @"\btx\[(\d+)\]", RegexOptions.IgnoreCase);
            if (txMatch.Success && int.TryParse(txMatch.Groups[1].Value, out var tx))
                dev.TxPackets = tx;

            var rxMatch = Regex.Match(remainder, @"\brx\[(\d+)\]", RegexOptions.IgnoreCase);
            if (rxMatch.Success && int.TryParse(rxMatch.Groups[1].Value, out var rx))
                dev.RxPackets = rx;

            var groupMatch = Regex.Match(remainder, @"GROUP=([^\s]+)", RegexOptions.IgnoreCase);
            if (groupMatch.Success)
                dev.TerminalGroup = groupMatch.Groups[1].Value;

            var portMatch = Regex.Match(remainder, @"\bPORT=(\d{2,5})\b", RegexOptions.IgnoreCase);
            if (portMatch.Success && int.TryParse(portMatch.Groups[1].Value, out var termPort))
                dev.TerminalPort = termPort;
        }

        public static bool IsClusterPrinterDeviceType(string deviceType)
        {
            if (string.IsNullOrEmpty(deviceType))
                return false;
            return deviceType.StartsWith("3287", StringComparison.OrdinalIgnoreCase) ||
                   deviceType.StartsWith("3286", StringComparison.OrdinalIgnoreCase) ||
                   deviceType.StartsWith("3284", StringComparison.OrdinalIgnoreCase) ||
                   deviceType.StartsWith("3289", StringComparison.OrdinalIgnoreCase);
        }

        private static HerculesDeviceCategory ClassifyDevice(string devType, string remainder)
        {
            if (devType.StartsWith("3215") || devType.StartsWith("1052"))
                return HerculesDeviceCategory.Console;

            if (devType.StartsWith("3270") || devType.StartsWith("3279") || devType.StartsWith("3278"))
            {
                if (!string.IsNullOrEmpty(remainder) &&
                    (remainder.IndexOf("GROUP=CONSOLE", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     Regex.IsMatch(remainder, @"\bCONS(OLE)?\b", RegexOptions.IgnoreCase)))
                    return HerculesDeviceCategory.Console;
                return HerculesDeviceCategory.Terminal3270;
            }

            if (devType.StartsWith("3420") || devType.StartsWith("3480") || devType.StartsWith("3490") ||
                devType.StartsWith("3590") || devType.StartsWith("3410") || devType.StartsWith("3411") ||
                devType.StartsWith("3422") || devType.StartsWith("3430") || devType.StartsWith("8809"))
                return HerculesDeviceCategory.TapeDrive;

            if (devType.StartsWith("3505") || devType.StartsWith("2501") || devType.StartsWith("1442"))
                return HerculesDeviceCategory.CardReader;

            if (devType.StartsWith("3525") || devType.StartsWith("2520"))
                return HerculesDeviceCategory.CardPunch;

            if (devType.StartsWith("2540"))
            {
                if (!string.IsNullOrEmpty(remainder) && remainder.IndexOf("pch", StringComparison.OrdinalIgnoreCase) >= 0)
                    return HerculesDeviceCategory.CardPunch;
                return HerculesDeviceCategory.CardReader;
            }

            if (devType.StartsWith("1403") || devType.StartsWith("3211") || devType.StartsWith("3203") ||
                devType.StartsWith("3287") || devType.StartsWith("3286") || devType.StartsWith("3284") || devType.StartsWith("3289"))
                return HerculesDeviceCategory.Printer;

            if (devType.StartsWith("2311") || devType.StartsWith("2314") || devType.StartsWith("3330") ||
                devType.StartsWith("3340") || devType.StartsWith("3350") || devType.StartsWith("3375") ||
                devType.StartsWith("3380") || devType.StartsWith("3390") || devType.StartsWith("9345") ||
                devType.StartsWith("3310") || devType.StartsWith("3370"))
                return HerculesDeviceCategory.Dasd;

            if (devType.StartsWith("QETH") || devType.StartsWith("OSA") || devType.StartsWith("LCS"))
                return HerculesDeviceCategory.Network;

            return HerculesDeviceCategory.Other;
        }
    }
}
