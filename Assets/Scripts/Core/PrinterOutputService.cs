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
            ".txt", ".prt", ".out", ".log", ".lst", ".pdf"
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

                var fi = new FileInfo(file);
                results.Add(new PrintoutFileInfo
                {
                    FileName = fi.Name,
                    FullPath = fi.FullName,
                    SizeBytes = fi.Length,
                    LastModifiedUtc = fi.LastWriteTimeUtc
                });
            }

            return results;
        }

        public string ReadTail(string filePath, int maxLines = 120)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return "(printout file not found)";

            try
            {
                var lines = File.ReadAllLines(filePath);
                int start = Math.Max(0, lines.Length - maxLines);
                return string.Join("\n", lines, start, lines.Length - start);
            }
            catch (Exception ex)
            {
                return $"(unable to read printout: {ex.Message})";
            }
        }
    }
}
