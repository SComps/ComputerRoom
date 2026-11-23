using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// Captures a live Windows application window (such as LizTerm.App.exe) into a Unity Texture2D
    /// using Win32 PrintWindow (PW_RENDERFULLCONTENT) with zero external System.Drawing dependencies.
    /// </summary>
    public sealed class WindowsWindowCapture : IDisposable
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr hWnd, IntPtr hdcBlt, uint nFlags);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int nWidth, int nHeight);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern int GetDIBits(
            IntPtr hdc, IntPtr hbmp, uint uStartScan, uint cScanLines,
            [Out] byte[] lpvBits, ref BITMAPINFOHEADER lpbi, uint uUsage);

        private const uint PW_CLIENTONLY = 0x00000001;
        private const uint PW_RENDERFULLCONTENT = 0x00000002;
        private const uint BI_RGB = 0;
        private const uint DIB_RGB_COLORS = 0;
#endif

        public Texture2D CapturedTexture { get; private set; }
        private byte[] _pixelBuffer;
        private int _width;
        private int _height;

        public bool Capture(IntPtr hWnd)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (hWnd == IntPtr.Zero || !IsWindow(hWnd) || IsIconic(hWnd))
                return false;

            if (!GetClientRect(hWnd, out var rect))
                return false;

            int w = rect.Right - rect.Left;
            int h = rect.Bottom - rect.Top;
            if (w < 32 || h < 32 || w > 4096 || h > 4096)
                return false;

            IntPtr windowDc = GetDC(hWnd);
            if (windowDc == IntPtr.Zero)
                return false;

            IntPtr memDc = IntPtr.Zero;
            IntPtr hBitmap = IntPtr.Zero;
            IntPtr oldObj = IntPtr.Zero;

            try
            {
                memDc = CreateCompatibleDC(windowDc);
                hBitmap = CreateCompatibleBitmap(windowDc, w, h);
                oldObj = SelectObject(memDc, hBitmap);

                // PW_CLIENTONLY | PW_RENDERFULLCONTENT captures Avalonia/Skia/DirectX windows cleanly
                bool ok = PrintWindow(hWnd, memDc, PW_CLIENTONLY | PW_RENDERFULLCONTENT);
                if (!ok)
                    ok = PrintWindow(hWnd, memDc, PW_RENDERFULLCONTENT);
                if (!ok)
                    return false;

                int byteCount = w * h * 4;
                if (_pixelBuffer == null || _pixelBuffer.Length != byteCount)
                    _pixelBuffer = new byte[byteCount];

                var bmi = new BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
                    biWidth = w,
                    biHeight = h, // Positive height = bottom-up DIB, matching Unity Texture2D natively!
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = BI_RGB,
                    biSizeImage = (uint)byteCount
                };

                int lines = GetDIBits(memDc, hBitmap, 0, (uint)h, _pixelBuffer, ref bmi, DIB_RGB_COLORS);
                if (lines == 0)
                    return false;

                // Ensure full alpha (PrintWindow leaves alpha 0 on some opaque GDI surfaces)
                for (int i = 3; i < byteCount; i += 4)
                    _pixelBuffer[i] = 255;

                if (CapturedTexture == null || _width != w || _height != h)
                {
                    if (CapturedTexture != null)
                        UnityEngine.Object.Destroy(CapturedTexture);

                    CapturedTexture = new Texture2D(w, h, TextureFormat.BGRA32, false);
                    CapturedTexture.wrapMode = TextureWrapMode.Clamp;
                    CapturedTexture.filterMode = FilterMode.Bilinear;
                    _width = w;
                    _height = h;
                }

                CapturedTexture.LoadRawTextureData(_pixelBuffer);
                CapturedTexture.Apply(false, false);
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (oldObj != IntPtr.Zero && memDc != IntPtr.Zero) SelectObject(memDc, oldObj);
                if (hBitmap != IntPtr.Zero) DeleteObject(hBitmap);
                if (memDc != IntPtr.Zero) DeleteDC(memDc);
                ReleaseDC(hWnd, windowDc);
            }
#else
            return false;
#endif
        }

        public void Dispose()
        {
            if (CapturedTexture != null)
            {
                UnityEngine.Object.Destroy(CapturedTexture);
                CapturedTexture = null;
            }
            _pixelBuffer = null;
        }
    }
}
