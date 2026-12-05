using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ComputerRoom.Core
{
    [Serializable]
    public class TapeFileInfo
    {
        public string FileName = "";
        public string FullPath = "";
        public string Format = "AWS";
        public long SizeBytes;
        public string VolumeLabel = "";
        public DateTime LastModifiedUtc;
    }

    public class TapeLibraryService
    {
        private readonly string _directoryPath;

        public TapeLibraryService(string directoryPath)
        {
            _directoryPath = directoryPath;
        }

        public string RootDirectory => _directoryPath;

        /// <summary>
        /// Safely resolves a relative subdirectory path under the configured TapeDirectory root,
        /// preventing traversal outside the root directory.
        /// </summary>
        public string ResolveSubdirectory(string relativeSubdir)
        {
            if (string.IsNullOrWhiteSpace(_directoryPath))
                return "";

            try
            {
                string rootFull = Path.GetFullPath(_directoryPath);
                if (string.IsNullOrWhiteSpace(relativeSubdir))
                    return rootFull;

                string combined = Path.GetFullPath(Path.Combine(rootFull, relativeSubdir));
                string rootWithSep = rootFull.EndsWith(Path.DirectorySeparatorChar.ToString())
                    || rootFull.EndsWith(Path.AltDirectorySeparatorChar.ToString())
                    ? rootFull
                    : rootFull + Path.DirectorySeparatorChar;

                if (!combined.Equals(rootFull, StringComparison.OrdinalIgnoreCase) &&
                    !combined.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
                {
                    return rootFull;
                }

                return Directory.Exists(combined) ? combined : rootFull;
            }
            catch
            {
                return _directoryPath;
            }
        }

        public List<string> ListSubdirectories(string relativeSubdir = "")
        {
            var results = new List<string>();
            string targetDir = ResolveSubdirectory(relativeSubdir);
            if (string.IsNullOrWhiteSpace(targetDir) || !Directory.Exists(targetDir))
                return results;

            try
            {
                var dirs = Directory.GetDirectories(targetDir, "*", SearchOption.TopDirectoryOnly);
                Array.Sort(dirs, StringComparer.OrdinalIgnoreCase);
                foreach (var d in dirs)
                {
                    string name = Path.GetFileName(d);
                    if (!string.IsNullOrEmpty(name) && !name.StartsWith("."))
                        results.Add(name);
                }
            }
            catch { }

            return results;
        }

        public List<TapeFileInfo> ListTapes() => ListTapes("");

        public List<TapeFileInfo> ListTapes(string relativeSubdir)
        {
            var results = new List<TapeFileInfo>();
            string targetDir = ResolveSubdirectory(relativeSubdir);
            if (string.IsNullOrWhiteSpace(targetDir) || !Directory.Exists(targetDir))
                return results;

            try
            {
                var files = Directory.GetFiles(targetDir, "*.*", SearchOption.TopDirectoryOnly);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);

                foreach (var file in files)
                {
                    var ext = Path.GetExtension(file);
                    if (!ext.Equals(".aws", StringComparison.OrdinalIgnoreCase) &&
                        !ext.Equals(".het", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var fi = new FileInfo(file);
                    results.Add(new TapeFileInfo
                    {
                        FileName = fi.Name,
                        FullPath = fi.FullName,
                        Format = ext.TrimStart('.').ToUpperInvariant(),
                        SizeBytes = fi.Length,
                        VolumeLabel = TryReadVolumeLabel(fi.FullName),
                        LastModifiedUtc = fi.LastWriteTimeUtc
                    });
                }
            }
            catch { }

            return results;
        }

        public async Task<HerculesCommandResult> MountTapeAsync(
            IHerculesClient client,
            string cuuAddress,
            string tapeFilePath,
            CancellationToken ct = default)
        {
            if (client == null)
                return new HerculesCommandResult { Success = false, ErrorMessage = "No Hercules client configured." };
            if (string.IsNullOrWhiteSpace(tapeFilePath))
                return new HerculesCommandResult { Success = false, ErrorMessage = "Tape file path cannot be empty." };

            // Normalize backslashes to forward slashes (preserving UNC \\server\share) so Hercules on both
            // Windows and Linux parses paths cleanly; quote only when the path contains whitespace.
            string normalized = tapeFilePath.Trim().Trim('"');
            if (!normalized.StartsWith(@"\\", StringComparison.Ordinal))
                normalized = normalized.Replace('\\', '/');
            string arg = normalized.IndexOf(' ') >= 0 ? $"\"{normalized}\"" : normalized;

            var cmd = $"devinit {cuuAddress} {arg}";
            var res = await client.SendCommandAsync(cmd, ct);
            return ValidateHerculesDeviceCommandResult(res);
        }

        public async Task<HerculesCommandResult> DismountTapeAsync(
            IHerculesClient client,
            string cuuAddress,
            CancellationToken ct = default)
        {
            if (client == null)
                return new HerculesCommandResult { Success = false, ErrorMessage = "No Hercules client configured." };

            var cmd = $"devinit {cuuAddress} *";
            var res = await client.SendCommandAsync(cmd, ct);
            return ValidateHerculesDeviceCommandResult(res);
        }

        /// <summary>
        /// Hercules HTTP returns 200 OK even when a console command fails with HHCxxxxxE.
        /// Inspect the actual Hercules output so callers never falsely report a failed devinit/attach as success.
        /// </summary>
        private static HerculesCommandResult ValidateHerculesDeviceCommandResult(HerculesCommandResult res)
        {
            if (res == null || !res.Success)
                return res;

            string output = res.Output ?? "";
            if (string.IsNullOrWhiteSpace(output))
                return res;

            var lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (System.Text.RegularExpressions.Regex.IsMatch(line, @"\bHHC\d{5}E\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ||
                    line.IndexOf("Error:", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    line.IndexOf("No such file", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    res.Success = false;
                    res.ErrorMessage = line;
                    return res;
                }
            }
            return res;
        }

        /// <summary>
        /// Creates a valid IBM AWS tape image (.aws) locally in pure C# — zero external tools required.
        /// When unlabeled (NL) is false, writes an authentic 80-byte EBCDIC VOL1 + HDR1 IEHINITT-style
        /// standard label followed by tape marks.
        /// </summary>
        public static bool CreateLocalAwsTape(string fullPath, string volser, string owner, bool unlabeledNl, out string error)
        {
            error = null;
            try
            {
                string dir = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                using (var fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    ushort prevLen = 0;
                    if (!unlabeledNl)
                    {
                        string v = (volser ?? "SCR001").Trim().ToUpperInvariant();
                        if (v.Length > 6) v = v.Substring(0, 6);
                        v = v.PadRight(6, ' ');

                        string own = (owner ?? "HERCULES").Trim().ToUpperInvariant();
                        if (own.Length > 10) own = own.Substring(0, 10);
                        own = own.PadRight(10, ' ');

                        // Standard 80-byte IBM VOL1 record: cols 1-4 "VOL1", 5-10 volser, 11-41 spaces, 42-51 owner, 52-80 spaces
                        string vol1Ascii = "VOL1" + v + new string(' ', 31) + own + new string(' ', 29);
                        byte[] vol1Ebcdic = EbcdicConverter.AsciiToEbcdic(vol1Ascii);
                        WriteAwsBlock(fs, vol1Ebcdic, prevLen);
                        prevLen = (ushort)vol1Ebcdic.Length;

                        // Standard 80-byte IBM HDR1 empty label
                        string hdr1Ascii = ("HDR1" + new string('0', 17) + v + "00010001       00000 00000 000000").PadRight(80, ' ');
                        byte[] hdr1Ebcdic = EbcdicConverter.AsciiToEbcdic(hdr1Ascii);
                        WriteAwsBlock(fs, hdr1Ebcdic, prevLen);
                        prevLen = (ushort)hdr1Ebcdic.Length;
                    }

                    // Write two AWS tape marks (EOV/empty tape)
                    WriteAwsTapeMark(fs, prevLen);
                    WriteAwsTapeMark(fs, 0);
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static void WriteAwsBlock(Stream s, byte[] data, ushort prevLen)
        {
            ushort curLen = (ushort)data.Length;
            byte[] hdr =
            {
                (byte)(curLen & 0xFF),
                (byte)((curLen >> 8) & 0xFF),
                (byte)(prevLen & 0xFF),
                (byte)((prevLen >> 8) & 0xFF),
                0xA0, // Begin + End of record
                0x00
            };
            s.Write(hdr, 0, 6);
            s.Write(data, 0, data.Length);
        }

        private static void WriteAwsTapeMark(Stream s, ushort prevLen)
        {
            byte[] hdr =
            {
                0x00, 0x00,
                (byte)(prevLen & 0xFF),
                (byte)((prevLen >> 8) & 0xFF),
                0x40, // Tape mark flag
                0x00
            };
            s.Write(hdr, 0, 6);
        }

        public static string TryReadVolumeLabel(string filePath)
        {
            try
            {
                using (var fs = File.OpenRead(filePath))
                {
                    if (fs.Length < 16)
                        return "";

                    var header = new byte[6];
                    if (fs.Read(header, 0, 6) < 6)
                        return "";

                    int blockLen = header[0] | (header[1] << 8);
                    if (blockLen <= 0 || blockLen > 65535 || blockLen > fs.Length - 6)
                        return "";

                    var block = new byte[Math.Min(blockLen, 80)];
                    fs.Read(block, 0, block.Length);

                    var ascii = Encoding.ASCII.GetString(block);
                    if (ascii.StartsWith("VOL1", StringComparison.Ordinal) && ascii.Length >= 10)
                        return ascii.Substring(4, 6).Trim();

                    var fromEbcdic = EbcdicConverter.EbcdicToAscii(block);
                    if (fromEbcdic.StartsWith("VOL1", StringComparison.Ordinal) && fromEbcdic.Length >= 10)
                        return fromEbcdic.Substring(4, 6).Trim();
                }
            }
            catch
            {
                // Ignore unreadable headers
            }

            return "";
        }
    }
}
