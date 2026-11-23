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

        public List<CardDeckFileInfo> ListReaderDecks() => ScanDirectory(_readerDirectory);
        public List<CardDeckFileInfo> ListPunchedDecks() => ScanDirectory(_punchDirectory);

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

            return results;
        }
    }
}
