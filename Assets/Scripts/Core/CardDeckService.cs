using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace ComputerRoom.Core
{
    [Serializable]
    public class CardDeckFileInfo
    {
        public string FileName = "";
        public string FullPath = "";
        public long SizeBytes;
        public bool DetectedEbcdic;
        public DateTime LastModifiedUtc;
    }

    public class CardDeckService
    {
        private static readonly HashSet<string> SupportedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".jcl", ".txt", ".crd", ".card", ".ebcdic", ".ebc", ".pch", ".deck", ".job"
        };

        private readonly string _readerDirectory;
        private readonly string _punchDirectory;

        public CardDeckService(string readerDirectory, string punchDirectory)
        {
            _readerDirectory = readerDirectory;
            _punchDirectory = punchDirectory;
        }

        public string ReaderRootDirectory => _readerDirectory;
        public string PunchRootDirectory => _punchDirectory;

        public string ResolveReaderSubdirectory(string relativeSubdir) =>
            ResolveSubdirectory(_readerDirectory, relativeSubdir);

        public string ResolvePunchSubdirectory(string relativeSubdir) =>
            ResolveSubdirectory(_punchDirectory, relativeSubdir);

        public List<string> ListReaderSubdirectories(string relativeSubdir = "") =>
            ListSubdirectories(ResolveSubdirectory(_readerDirectory, relativeSubdir));

        public List<string> ListPunchSubdirectories(string relativeSubdir = "") =>
            ListSubdirectories(ResolveSubdirectory(_punchDirectory, relativeSubdir));

        public List<CardDeckFileInfo> ListReaderDecks() => ListReaderDecks("");
        public List<CardDeckFileInfo> ListReaderDecks(string relativeSubdir) =>
            ScanDirectory(ResolveSubdirectory(_readerDirectory, relativeSubdir));

        public List<CardDeckFileInfo> ListPunchedDecks() => ListPunchedDecks("");
        public List<CardDeckFileInfo> ListPunchedDecks(string relativeSubdir) =>
            ScanDirectory(ResolveSubdirectory(_punchDirectory, relativeSubdir));

        private static string ResolveSubdirectory(string rootDir, string relativeSubdir)
        {
            if (string.IsNullOrWhiteSpace(rootDir))
                return "";

            try
            {
                string rootFull = Path.GetFullPath(rootDir);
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
                return rootDir;
            }
        }

        private static List<string> ListSubdirectories(string targetDir)
        {
            var results = new List<string>();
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

        public string PreviewDeck(string filePath, bool? forceEbcdic = null, int maxCards = 100)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return "(file not found)";

            var bytes = File.ReadAllBytes(filePath);
            bool useEbcdic = forceEbcdic ?? EbcdicConverter.AutoDetectIsEbcdic(bytes);
            return EbcdicConverter.FormatCardDeckPreview(bytes, useEbcdic, maxCards);
        }

        public async Task<HerculesCommandResult> SubmitDeckAsync(
            IHerculesClient client,
            HerculesDeviceInfo readerDevice,
            string deckFilePath,
            bool sendAsEbcdic,
            CancellationToken ct = default)
        {
            if (client == null)
                return new HerculesCommandResult { Success = false, ErrorMessage = "No Hercules client configured." };

            if (readerDevice == null)
                return new HerculesCommandResult { Success = false, ErrorMessage = "No card reader device selected." };

            if (!File.Exists(deckFilePath))
                return new HerculesCommandResult { Success = false, ErrorMessage = $"Deck file not found: {deckFilePath}" };

            if (readerDevice.IsSockDev && readerDevice.SockDevPort > 0)
            {
                var rawBytes = File.ReadAllBytes(deckFilePath);
                bool fileIsEbcdic = EbcdicConverter.AutoDetectIsEbcdic(rawBytes);

                byte[] payload;
                if (sendAsEbcdic && !fileIsEbcdic)
                {
                    var text = System.Text.Encoding.ASCII.GetString(rawBytes);
                    payload = EbcdicConverter.AsciiToEbcdic(text);
                }
                else if (!sendAsEbcdic && fileIsEbcdic)
                {
                    var ascii = EbcdicConverter.EbcdicToAscii(rawBytes);
                    payload = System.Text.Encoding.ASCII.GetBytes(ascii);
                }
                else
                {
                    payload = rawBytes;
                }

                return await client.SendCardDeckViaSockDevAsync(readerDevice.SockDevPort, payload, ct);
            }

            var mode = sendAsEbcdic ? "ebcdic" : "ascii";
            var cmd = $"devinit {readerDevice.CuuAddress} \"{deckFilePath}\" {mode}";
            return await client.SendCommandAsync(cmd, ct);
        }

        private static List<CardDeckFileInfo> ScanDirectory(string dirPath)
        {
            var results = new List<CardDeckFileInfo>();
            if (string.IsNullOrWhiteSpace(dirPath) || !Directory.Exists(dirPath))
                return results;

            try
            {
                var files = Directory.GetFiles(dirPath, "*.*", SearchOption.TopDirectoryOnly);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);

                foreach (var file in files)
                {
                    var ext = Path.GetExtension(file);
                    if (!SupportedExtensions.Contains(ext))
                        continue;

                    var fi = new FileInfo(file);
                    bool isEbcdic = false;
                    try
                    {
                        var sampleLen = (int)Math.Min(400, fi.Length);
                        if (sampleLen > 0)
                        {
                            var buf = new byte[sampleLen];
                            using (var fs = File.OpenRead(file))
                                fs.Read(buf, 0, sampleLen);
                            isEbcdic = EbcdicConverter.AutoDetectIsEbcdic(buf);
                        }
                    }
                    catch { }

                    results.Add(new CardDeckFileInfo
                    {
                        FileName = fi.Name,
                        FullPath = fi.FullName,
                        SizeBytes = fi.Length,
                        DetectedEbcdic = isEbcdic,
                        LastModifiedUtc = fi.LastWriteTimeUtc
                    });
                }
            }
            catch { }

            return results;
        }
    }
}
