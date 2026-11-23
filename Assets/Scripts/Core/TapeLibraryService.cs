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

        public List<TapeFileInfo> ListTapes()
        {
            var results = new List<TapeFileInfo>();
            if (string.IsNullOrWhiteSpace(_directoryPath) || !Directory.Exists(_directoryPath))
                return results;

            var files = Directory.GetFiles(_directoryPath, "*.*", SearchOption.TopDirectoryOnly);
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

            var cmd = $"devinit {cuuAddress} \"{tapeFilePath}\"";
            return await client.SendCommandAsync(cmd, ct);
        }

        public async Task<HerculesCommandResult> DismountTapeAsync(
            IHerculesClient client,
            string cuuAddress,
            CancellationToken ct = default)
        {
            if (client == null)
                return new HerculesCommandResult { Success = false, ErrorMessage = "No Hercules client configured." };

            var cmd = $"devinit {cuuAddress} *";
            return await client.SendCommandAsync(cmd, ct);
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
