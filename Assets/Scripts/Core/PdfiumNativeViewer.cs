using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace ComputerRoom.Core
{
    /// <summary>
    /// Cross-platform in-app PDF page renderer backed by native PDFium
    /// (Assets/Plugins/x86_64/pdfium.dll on Windows, libpdfium.so on Linux).
    /// Renders any PDF page (scanned IBM manuals, diagrams, greenbar printouts)
    /// directly into a Unity Texture2D.
    /// </summary>
    public sealed class PdfiumDocumentViewer : IDisposable
    {
        private const string DllName = "pdfium";
        private const int FPDFBitmap_BGRA = 4;
        private const int FPDF_ANNOT = 0x01;

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void FPDF_InitLibrary();

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr FPDF_LoadMemDocument(IntPtr dataBuf, int size, [MarshalAs(UnmanagedType.LPStr)] string password);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void FPDF_CloseDocument(IntPtr document);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern int FPDF_GetPageCount(IntPtr document);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr FPDF_LoadPage(IntPtr document, int pageIndex);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void FPDF_ClosePage(IntPtr page);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern double FPDF_GetPageWidth(IntPtr page);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern double FPDF_GetPageHeight(IntPtr page);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr FPDFBitmap_CreateEx(int width, int height, int format, IntPtr firstScan, int stride);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void FPDFBitmap_FillRect(IntPtr bitmap, int left, int top, int width, int height, uint color);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void FPDF_RenderPageBitmap(IntPtr bitmap, IntPtr page, int startX, int startY, int sizeX, int sizeY, int rotate, int flags);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void FPDFBitmap_Destroy(IntPtr bitmap);

        private static bool _libraryInitialized;
        private static bool _libraryFailed;
        private static string _initError = "";

        private IntPtr _doc = IntPtr.Zero;
        private GCHandle _fileBytesHandle;
        private byte[] _fileBytes;
        private Texture2D _currentTexture;

        public string LoadedFilePath { get; private set; } = "";
        public int PageCount { get; private set; }
        public int CurrentPageIndex { get; private set; }
        public Texture2D CurrentPageTexture => _currentTexture;
        public string LastError { get; private set; } = "";
        public bool IsLoaded => _doc != IntPtr.Zero && PageCount > 0;

        public static bool EnsureInitialized()
        {
            if (_libraryInitialized) return true;
            if (_libraryFailed) return false;

            try
            {
                FPDF_InitLibrary();
                _libraryInitialized = true;
                return true;
            }
            catch (Exception ex)
            {
                _libraryFailed = true;
                _initError = ex.Message;
                Debug.LogWarning($"[PdfiumDocumentViewer] Native PDFium unavailable: {ex.Message}");
                return false;
            }
        }

        public bool Open(string filePath, float zoom = 1.0f)
        {
            Close();
            LastError = "";

            if (!EnsureInitialized())
            {
                LastError = $"Built-in PDF viewer unavailable ({_initError}). Use 'Open Externally'.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                LastError = "PDF file not found.";
                return false;
            }

            try
            {
                // Load via memory buffer so Unicode paths & open file handles never lock or fail on Windows/Linux
                _fileBytes = File.ReadAllBytes(filePath);
                if (_fileBytes == null || _fileBytes.Length == 0)
                {
                    LastError = "PDF file is empty.";
                    return false;
                }

                _fileBytesHandle = GCHandle.Alloc(_fileBytes, GCHandleType.Pinned);
                _doc = FPDF_LoadMemDocument(_fileBytesHandle.AddrOfPinnedObject(), _fileBytes.Length, null);
                if (_doc == IntPtr.Zero)
                {
                    Close();
                    LastError = "PDFium could not parse this PDF document.";
                    return false;
                }

                PageCount = FPDF_GetPageCount(_doc);
                LoadedFilePath = filePath;
                if (PageCount <= 0)
                {
                    Close();
                    LastError = "PDF document contains 0 pages.";
                    return false;
                }

                return RenderPage(0, zoom);
            }
            catch (Exception ex)
            {
                Close();
                LastError = $"Failed to open PDF: {ex.Message}";
                return false;
            }
        }

        public bool RenderPage(int pageIndex, float zoom = 1.0f)
        {
            if (_doc == IntPtr.Zero || PageCount <= 0)
                return false;

            pageIndex = Math.Max(0, Math.Min(PageCount - 1, pageIndex));
            IntPtr page = IntPtr.Zero;
            IntPtr bitmap = IntPtr.Zero;

            try
            {
                page = FPDF_LoadPage(_doc, pageIndex);
                if (page == IntPtr.Zero)
                {
                    LastError = $"Could not load page {pageIndex + 1}.";
                    return false;
                }

                double ptW = Math.Max(72.0, FPDF_GetPageWidth(page));
                double ptH = Math.Max(72.0, FPDF_GetPageHeight(page));

                // Target ~140 DPI at zoom=1.0, scaled cleanly with zoom and capped at 2600px per axis
                double dpiScale = (140.0 / 72.0) * Math.Max(0.5, Math.Min(2.5, zoom));
                int pxW = (int)Math.Round(ptW * dpiScale);
                int pxH = (int)Math.Round(ptH * dpiScale);

                const int MaxDim = 2600;
                if (pxW > MaxDim || pxH > MaxDim)
                {
                    double clamp = Math.Min((double)MaxDim / pxW, (double)MaxDim / pxH);
                    pxW = Math.Max(64, (int)Math.Round(pxW * clamp));
                    pxH = Math.Max(64, (int)Math.Round(pxH * clamp));
                }

                int stride = pxW * 4;
                var bgra = new byte[stride * pxH];
                var pin = GCHandle.Alloc(bgra, GCHandleType.Pinned);
                try
                {
                    bitmap = FPDFBitmap_CreateEx(pxW, pxH, FPDFBitmap_BGRA, pin.AddrOfPinnedObject(), stride);
                    if (bitmap == IntPtr.Zero)
                    {
                        LastError = "Could not allocate PDF render bitmap.";
                        return false;
                    }

                    FPDFBitmap_FillRect(bitmap, 0, 0, pxW, pxH, 0xFFFFFFFFu);
                    FPDF_RenderPageBitmap(bitmap, page, 0, 0, pxW, pxH, 0, FPDF_ANNOT);
                }
                finally
                {
                    if (bitmap != IntPtr.Zero)
                    {
                        FPDFBitmap_Destroy(bitmap);
                        bitmap = IntPtr.Zero;
                    }
                    pin.Free();
                }

                // Convert top-down BGRA -> Unity bottom-up RGBA32
                var rgba = new byte[bgra.Length];
                for (int y = 0; y < pxH; y++)
                {
                    int srcRow = y * stride;
                    int dstRow = (pxH - 1 - y) * stride;
                    for (int x = 0; x < stride; x += 4)
                    {
                        rgba[dstRow + x]     = bgra[srcRow + x + 2]; // R
                        rgba[dstRow + x + 1] = bgra[srcRow + x + 1]; // G
                        rgba[dstRow + x + 2] = bgra[srcRow + x];     // B
                        rgba[dstRow + x + 3] = 255;                  // A
                    }
                }

                if (_currentTexture != null && (_currentTexture.width != pxW || _currentTexture.height != pxH))
                {
                    UnityEngine.Object.Destroy(_currentTexture);
                    _currentTexture = null;
                }

                if (_currentTexture == null)
                {
                    _currentTexture = new Texture2D(pxW, pxH, TextureFormat.RGBA32, false)
                    {
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp
                    };
                }

                _currentTexture.LoadRawTextureData(rgba);
                _currentTexture.Apply(false, false);

                CurrentPageIndex = pageIndex;
                LastError = "";
                return true;
            }
            catch (Exception ex)
            {
                LastError = $"Error rendering page {pageIndex + 1}: {ex.Message}";
                return false;
            }
            finally
            {
                if (page != IntPtr.Zero)
                    FPDF_ClosePage(page);
            }
        }

        public void Close()
        {
            if (_doc != IntPtr.Zero)
            {
                try { FPDF_CloseDocument(_doc); } catch { }
                _doc = IntPtr.Zero;
            }
            if (_fileBytesHandle.IsAllocated)
            {
                _fileBytesHandle.Free();
            }
            _fileBytes = null;
            LoadedFilePath = "";
            PageCount = 0;
            CurrentPageIndex = 0;
            if (_currentTexture != null)
            {
                UnityEngine.Object.Destroy(_currentTexture);
                _currentTexture = null;
            }
        }

        public void Dispose()
        {
            Close();
        }
    }
}
