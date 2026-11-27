using System;
using System.Collections.Generic;
using System.IO;

namespace ComputerRoom.Core
{
    [Serializable]
    public class PrintoutFileInfo
    {
        public string FileName = "";
        public string FullPath = "";
        public long SizeBytes;
        public DateTime LastModifiedUtc;
    }

    public class PrinterOutputService
    {
        private static readonly HashSet<string> SupportedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".txt", ".prt", ".out", ".log", ".lst", ".listing", ".pdf"
        };

        private readonly string _directoryPath;

        public PrinterOutputService(string directoryPath)
        {
            _directoryPath = directoryPath;
        }

        public List<PrintoutFileInfo> ListPrintouts()
        {
            var results = new List<PrintoutFileInfo>();
            if (string.IsNullOrWhiteSpace(_directoryPath) || !Directory.Exists(_directoryPath))
                return results;

            var files = Directory.GetFiles(_directoryPath, "*.*", SearchOption.TopDirectoryOnly);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            foreach (var file in files)
            {
                var ext = Path.GetExtension(file);
                if (!SupportedExtensions.Contains(ext))
                    continue;

                try
                {
                    var fi = new FileInfo(file);
                    results.Add(new PrintoutFileInfo
                    {
                        FileName = fi.Name,
                        FullPath = fi.FullName,
                        SizeBytes = fi.Exists ? fi.Length : 0,
                        LastModifiedUtc = fi.Exists ? fi.LastWriteTimeUtc : DateTime.UtcNow
                    });
                }
                catch
                {
                    // Ignore transient lock or access issues during enumeration
                }
            }

            return results;
        }

        public string ReadTail(string filePath, int maxLines = 120)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return "(printout file not found)";

            try
            {
                var lines = new List<string>();
                // Open with FileShare.ReadWrite so active spool files written by Hercules can be read without sharing violations
                using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    const long maxBytes = 256 * 1024;
                    if (stream.Length > maxBytes)
                    {
                        stream.Seek(-maxBytes, SeekOrigin.End);
                    }

                    using (var reader = new StreamReader(stream, System.Text.Encoding.UTF8, true))
                    {
                        if (stream.Position > 0)
                        {
                            reader.ReadLine(); // discard partial first line if we jumped into mid-file
                        }

                        string line;
                        while ((line = reader.ReadLine()) != null)
                        {
                            lines.Add(line);
                        }
                    }
                }

                int start = Math.Max(0, lines.Count - maxLines);
                return string.Join("\n", lines.GetRange(start, lines.Count - start));
            }
            catch (Exception ex)
            {
                return $"(unable to read printout: {ex.Message})";
            }
        }
    }
}
