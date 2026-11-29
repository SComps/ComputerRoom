using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace ComputerRoom.Core
{
    public sealed class FlashbackSpoolEntry
    {
        public string Name = "";
        public string Url = "";
        public string Meta = "";
        public bool IsFolder;
    }

    /// <summary>
    /// Lightweight HTTP client for browsing Flashback Spool Management pages
    /// (e.g. http://192.168.1.10:10000/?printer=ZOS) and downloading PDFs into a local cache
    /// for immediate viewing inside Computer Room's built-in PDFium viewer.
    /// </summary>
    public static class FlashbackSpoolClient
    {
        private static readonly HttpClient SharedHttp = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(10)
        };

        // Matches: <a href="..." [target="_blank"] class="file-name">NAME</a> ... optional <span class="file-meta">META</span>
        private static readonly Regex FileCardLinkRegex = new Regex(
            @"<a\s+href=""([^""]+)""[^>]*class=""file-name""[^>]*>([^<]+)</a>(?:\s*<span\s+class=""file-meta"">([^<]*)</span>)?",
            RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

        public static string CacheDirectory
        {
            get
            {
                string dir = Path.Combine(RoomConfigService.ProfileDirectory, "FlashbackCache");
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static async Task<(List<FlashbackSpoolEntry> Entries, string Error)> FetchListingAsync(string pageUrl)
        {
            var list = new List<FlashbackSpoolEntry>();
            if (string.IsNullOrWhiteSpace(pageUrl))
                return (list, "No Flashback URL configured.");

            try
            {
                if (!Uri.TryCreate(pageUrl.Trim(), UriKind.Absolute, out var baseUri))
                    return (list, $"Invalid Flashback URL: {pageUrl}");

                string html = await SharedHttp.GetStringAsync(baseUri);
                var matches = FileCardLinkRegex.Matches(html);
                foreach (Match m in matches)
                {
                    string rawHref = WebUtility.HtmlDecode(m.Groups[1].Value.Trim());
                    string name = WebUtility.HtmlDecode(m.Groups[2].Value.Trim());
                    string meta = m.Groups[3].Success ? WebUtility.HtmlDecode(m.Groups[3].Value.Trim()) : "";

                    if (!Uri.TryCreate(baseUri, rawHref, out var resolved))
                        continue;

                    bool isPdf = rawHref.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ||
                                 name.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase);

                    list.Add(new FlashbackSpoolEntry
                    {
                        Name = name,
                        Url = resolved.AbsoluteUri,
                        Meta = meta,
                        IsFolder = !isPdf
                    });
                }

                return (list, null);
            }
            catch (Exception ex)
            {
                return (list, $"Unable to reach Flashback ({ex.Message})");
            }
        }

        public static async Task<(string LocalPath, string Error)> DownloadPdfToCacheAsync(string pdfUrl, string displayName)
        {
            try
            {
                if (!Uri.TryCreate(pdfUrl, UriKind.Absolute, out var uri))
                    return (null, $"Invalid PDF URL: {pdfUrl}");

                string safeName = GreenbarPdfRenderer.SanitizeFileName(Path.GetFileNameWithoutExtension(displayName));
                if (string.IsNullOrEmpty(safeName)) safeName = "flashback_job";
                string localPath = Path.Combine(CacheDirectory, safeName + ".pdf");

                byte[] bytes = await SharedHttp.GetByteArrayAsync(uri);
                if (bytes == null || bytes.Length < 16)
                    return (null, "Downloaded PDF was empty.");

                File.WriteAllBytes(localPath, bytes);
                return (localPath, null);
            }
            catch (Exception ex)
            {
                return (null, $"PDF download failed: {ex.Message}");
            }
        }
    }
}
