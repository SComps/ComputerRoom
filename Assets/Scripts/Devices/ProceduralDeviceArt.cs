using System.Collections.Generic;
using UnityEngine;

namespace ComputerRoom.Devices
{
    /// <summary>
    /// 100% clean-room procedural texture synthesis for vintage peripheral control panels,
    /// greenbar tractor paper, status strips, and brushed-metal model plates.
    /// Zero external photographs or copyrighted/trademarked imagery are sampled or embedded.
    /// </summary>
    public static class ProceduralDeviceArt
    {
        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        private static readonly Dictionary<char, float[]> MicroGlyphs = new Dictionary<char, float[]>
        {
            ['0'] = new[] { 0.1f,0.0f,0.9f,0.0f, 0.9f,0.0f,0.9f,1.0f, 0.9f,1.0f,0.1f,1.0f, 0.1f,1.0f,0.1f,0.0f },
            ['1'] = new[] { 0.5f,0.0f,0.5f,1.0f, 0.25f,0.8f,0.5f,1.0f, 0.2f,0.0f,0.8f,0.0f },
            ['2'] = new[] { 0.1f,0.85f,0.85f,1.0f, 0.85f,1.0f,0.9f,0.55f, 0.9f,0.55f,0.1f,0.0f, 0.1f,0.0f,0.9f,0.0f },
            ['3'] = new[] { 0.1f,1.0f,0.9f,1.0f, 0.9f,1.0f,0.9f,0.0f, 0.25f,0.5f,0.9f,0.5f, 0.1f,0.0f,0.9f,0.0f },
            ['4'] = new[] { 0.1f,1.0f,0.1f,0.45f, 0.1f,0.45f,0.95f,0.45f, 0.75f,0.0f,0.75f,1.0f },
            ['5'] = new[] { 0.9f,1.0f,0.1f,1.0f, 0.1f,1.0f,0.1f,0.52f, 0.1f,0.52f,0.9f,0.52f, 0.9f,0.52f,0.9f,0.0f, 0.1f,0.0f,0.9f,0.0f },
            ['7'] = new[] { 0.1f,1.0f,0.9f,1.0f, 0.9f,1.0f,0.35f,0.0f },
            ['8'] = new[] { 0.1f,0.0f,0.9f,0.0f, 0.9f,0.0f,0.9f,1.0f, 0.9f,1.0f,0.1f,1.0f, 0.1f,1.0f,0.1f,0.0f, 0.1f,0.5f,0.9f,0.5f },
            ['9'] = new[] { 0.1f,0.5f,0.9f,0.5f, 0.9f,0.0f,0.9f,1.0f, 0.9f,1.0f,0.1f,1.0f, 0.1f,1.0f,0.1f,0.5f, 0.1f,0.0f,0.9f,0.0f },
            ['A'] = new[] { 0.08f,0.0f,0.5f,1.0f, 0.92f,0.0f,0.5f,1.0f, 0.22f,0.36f,0.78f,0.36f },
            ['B'] = new[] { 0.1f,0.0f,0.1f,1.0f, 0.1f,1.0f,0.82f,1.0f, 0.82f,1.0f,0.82f,0.52f, 0.1f,0.52f,0.88f,0.52f, 0.88f,0.52f,0.88f,0.0f, 0.1f,0.0f,0.88f,0.0f },
            ['C'] = new[] { 0.9f,0.85f,0.2f,1.0f, 0.2f,1.0f,0.1f,0.5f, 0.1f,0.5f,0.2f,0.0f, 0.2f,0.0f,0.9f,0.15f },
            ['D'] = new[] { 0.1f,0.0f,0.1f,1.0f, 0.1f,1.0f,0.75f,1.0f, 0.75f,1.0f,0.92f,0.5f, 0.92f,0.5f,0.75f,0.0f, 0.75f,0.0f,0.1f,0.0f },
            ['E'] = new[] { 0.1f,0.0f,0.1f,1.0f, 0.1f,1.0f,0.9f,1.0f, 0.1f,0.5f,0.75f,0.5f, 0.1f,0.0f,0.9f,0.0f },
            ['F'] = new[] { 0.1f,0.0f,0.1f,1.0f, 0.1f,1.0f,0.9f,1.0f, 0.1f,0.5f,0.75f,0.5f },
            ['G'] = new[] { 0.9f,0.85f,0.15f,1.0f, 0.15f,1.0f,0.1f,0.0f, 0.1f,0.0f,0.9f,0.0f, 0.9f,0.0f,0.9f,0.48f, 0.52f,0.48f,0.9f,0.48f },
            ['H'] = new[] { 0.1f,0.0f,0.1f,1.0f, 0.9f,0.0f,0.9f,1.0f, 0.1f,0.5f,0.9f,0.5f },
            ['I'] = new[] { 0.5f,0.0f,0.5f,1.0f, 0.2f,1.0f,0.8f,1.0f, 0.2f,0.0f,0.8f,0.0f },
            ['K'] = new[] { 0.1f,0.0f,0.1f,1.0f, 0.1f,0.48f,0.9f,1.0f, 0.35f,0.62f,0.9f,0.0f },
            ['L'] = new[] { 0.1f,1.0f,0.1f,0.0f, 0.1f,0.0f,0.9f,0.0f },
            ['M'] = new[] { 0.08f,0.0f,0.08f,1.0f, 0.08f,1.0f,0.5f,0.35f, 0.5f,0.35f,0.92f,1.0f, 0.92f,1.0f,0.92f,0.0f },
            ['N'] = new[] { 0.1f,0.0f,0.1f,1.0f, 0.1f,1.0f,0.9f,0.0f, 0.9f,0.0f,0.9f,1.0f },
            ['O'] = new[] { 0.15f,0.0f,0.85f,0.0f, 0.85f,0.0f,0.92f,0.5f, 0.92f,0.5f,0.85f,1.0f, 0.85f,1.0f,0.15f,1.0f, 0.15f,1.0f,0.08f,0.5f, 0.08f,0.5f,0.15f,0.0f },
            ['P'] = new[] { 0.1f,0.0f,0.1f,1.0f, 0.1f,1.0f,0.88f,1.0f, 0.88f,1.0f,0.88f,0.5f, 0.88f,0.5f,0.1f,0.5f },
            ['R'] = new[] { 0.1f,0.0f,0.1f,1.0f, 0.1f,1.0f,0.88f,1.0f, 0.88f,1.0f,0.88f,0.5f, 0.88f,0.5f,0.1f,0.5f, 0.48f,0.5f,0.9f,0.0f },
            ['S'] = new[] { 0.9f,0.92f,0.15f,1.0f, 0.15f,1.0f,0.12f,0.52f, 0.12f,0.52f,0.88f,0.48f, 0.88f,0.48f,0.85f,0.0f, 0.85f,0.0f,0.1f,0.08f },
            ['T'] = new[] { 0.08f,1.0f,0.92f,1.0f, 0.5f,0.0f,0.5f,1.0f },
            ['U'] = new[] { 0.1f,1.0f,0.1f,0.12f, 0.1f,0.12f,0.9f,0.12f, 0.9f,0.12f,0.9f,1.0f },
            ['V'] = new[] { 0.08f,1.0f,0.5f,0.0f, 0.92f,1.0f,0.5f,0.0f },
            ['W'] = new[] { 0.06f,1.0f,0.28f,0.0f, 0.28f,0.0f,0.5f,0.55f, 0.5f,0.55f,0.72f,0.0f, 0.72f,0.0f,0.94f,1.0f },
            ['X'] = new[] { 0.1f,0.0f,0.9f,1.0f, 0.1f,1.0f,0.9f,0.0f },
            ['Y'] = new[] { 0.1f,1.0f,0.5f,0.48f, 0.9f,1.0f,0.5f,0.48f, 0.5f,0.48f,0.5f,0.0f },
            ['-'] = new[] { 0.18f,0.5f,0.82f,0.5f }
        };

        public static Texture2D Get1403ControlPanelTexture()
        {
            const string key = "proc_1403_ctrl";
            if (Cache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            const int w = 256, h = 256;
            var px = new Color32[w * h];
            // Classic sky-blue / turquoise operator box faceplate
            FillRect(px, w, h, 0, 0, w, h, new Color32(118, 168, 190, 255));
            DrawBevelBorder(px, w, h, 0, 0, w, h, 5, new Color32(148, 196, 216, 255), new Color32(74, 114, 134, 255));

            // 2 rows x 3 rectangular pushbuttons on left-center (START, SPACE, STOP / RESTORE, SINGLE, RESET)
            DrawButton(px, w, h, 18, 152, 46, 34, new Color32(42, 138, 108, 255), "START", new Color32(235, 255, 245, 255));
            DrawButton(px, w, h, 72, 152, 46, 34, new Color32(154, 146, 138, 255), "SPACE", new Color32(30, 30, 34, 255));
            DrawButton(px, w, h, 126, 152, 46, 34, new Color32(178, 96, 74, 255), "STOP", new Color32(255, 245, 238, 255));

            DrawButton(px, w, h, 18, 104, 46, 34, new Color32(162, 158, 144, 255), "REST", new Color32(30, 30, 34, 255));
            DrawButton(px, w, h, 72, 104, 46, 34, new Color32(162, 158, 144, 255), "CYCLE", new Color32(30, 30, 34, 255));
            DrawButton(px, w, h, 126, 104, 46, 34, new Color32(176, 146, 86, 255), "RESET", new Color32(30, 30, 34, 255));

            // Right-side indicator lenses & lower-right check reset switch
            DrawIndicatorLens(px, w, h, 196, 166, 18, 12, new Color32(92, 205, 132, 255));
            DrawIndicatorLens(px, w, h, 196, 140, 18, 12, new Color32(215, 168, 72, 255));
            DrawIndicatorLens(px, w, h, 196, 114, 18, 12, new Color32(95, 135, 155, 255));
            DrawButton(px, w, h, 188, 34, 42, 32, new Color32(172, 126, 82, 255), "CHK", new Color32(245, 240, 232, 255));

            return Store(key, CreateTex(key, w, h, px));
        }

        public static Texture2D Get3505OperatorPanelTexture()
        {
            const string key = "proc_3505_ctrl";
            if (Cache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            const int w = 512, h = 256;
            var px = new Color32[w * h];
            FillRect(px, w, h, 0, 0, w, h, new Color32(36, 39, 44, 255));
            DrawBevelBorder(px, w, h, 0, 0, w, h, 6, new Color32(62, 66, 74, 255), new Color32(18, 20, 24, 255));

            // Upper status indicator window (right half) + READY lamp (left)
            FillRect(px, w, h, 48, 166, 44, 34, new Color32(235, 242, 245, 255));
            DrawText(px, w, h, "RDY", 54, 176, 8f, 13f, new Color32(24, 28, 32, 255));

            FillRect(px, w, h, 190, 168, 260, 48, new Color32(24, 34, 32, 255));
            DrawBevelBorder(px, w, h, 190, 168, 260, 48, 3, new Color32(18, 20, 22, 255), new Color32(68, 76, 82, 255));
            DrawText(px, w, h, "3505 CARD READER", 208, 185, 9f, 15f, new Color32(110, 215, 160, 255));

            // Row 1 of square illuminated pushbuttons
            Color32[] row1 =
            {
                new Color32(58, 178, 198, 255),
                new Color32(235, 238, 240, 255),
                new Color32(215, 72, 64, 255),
                new Color32(235, 238, 240, 255),
                new Color32(58, 185, 140, 255),
                new Color32(228, 182, 62, 255)
            };
            string[] lbl1 = { "EOF", "NPRO", "STOP", "RSET", "STRT", "FEED" };
            for (int i = 0; i < 6; i++)
            {
                Color32 ink = (i == 1 || i == 3 || i == 5) ? new Color32(24, 26, 30, 255) : new Color32(248, 250, 252, 255);
                DrawButton(px, w, h, 48 + i * 68, 102, 54, 42, row1[i], lbl1[i], ink);
            }

            // Row 2 of square illuminated pushbuttons
            Color32[] row2 =
            {
                new Color32(48, 148, 210, 255),
                new Color32(235, 238, 240, 255),
                new Color32(52, 162, 205, 255),
                new Color32(58, 185, 140, 255),
                new Color32(52, 162, 205, 255),
                new Color32(48, 148, 210, 255)
            };
            string[] lbl2 = { "STK1", "ATTN", "STK2", "RDY", "LOG", "TEST" };
            for (int i = 0; i < 6; i++)
            {
                Color32 ink = (i == 1) ? new Color32(24, 26, 30, 255) : new Color32(248, 250, 252, 255);
                DrawButton(px, w, h, 48 + i * 68, 42, 54, 42, row2[i], lbl2[i], ink);
            }

            return Store(key, CreateTex(key, w, h, px));
        }

        public static Texture2D Get3525OperatorPanelTexture()
        {
            const string key = "proc_3525_ctrl";
            if (Cache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            const int w = 512, h = 256;
            var px = new Color32[w * h];
            FillRect(px, w, h, 0, 0, w, h, new Color32(34, 36, 42, 255));
            DrawBevelBorder(px, w, h, 0, 0, w, h, 6, new Color32(60, 64, 72, 255), new Color32(16, 18, 22, 255));

            // Smoked status bar across top
            FillRect(px, w, h, 36, 170, 440, 48, new Color32(22, 26, 30, 255));
            DrawText(px, w, h, "3525 CARD PUNCH", 56, 186, 10f, 16f, new Color32(130, 205, 245, 255));

            // Illuminated rectangular operator switches
            DrawButton(px, w, h, 44, 104, 68, 42, new Color32(236, 238, 242, 255), "READY", new Color32(22, 26, 30, 255));
            DrawButton(px, w, h, 122, 104, 68, 42, new Color32(64, 148, 218, 255), "START", new Color32(248, 250, 252, 255));
            DrawButton(px, w, h, 200, 104, 68, 42, new Color32(236, 238, 242, 255), "NPRO", new Color32(22, 26, 30, 255));
            DrawButton(px, w, h, 278, 104, 68, 42, new Color32(74, 188, 124, 255), "FEED", new Color32(22, 26, 30, 255));
            DrawButton(px, w, h, 356, 104, 68, 42, new Color32(228, 192, 68, 255), "CHIP", new Color32(22, 26, 30, 255));

            DrawButton(px, w, h, 122, 44, 68, 40, new Color32(64, 148, 218, 255), "RSET", new Color32(248, 250, 252, 255));
            DrawButton(px, w, h, 278, 44, 68, 40, new Color32(236, 238, 242, 255), "STK", new Color32(22, 26, 30, 255));
            DrawButton(px, w, h, 356, 44, 68, 40, new Color32(215, 68, 62, 255), "STOP", new Color32(248, 250, 252, 255));

            return Store(key, CreateTex(key, w, h, px));
        }

        public static Texture2D Get3287ControlPodTexture()
        {
            const string key = "proc_3287_pod";
            if (Cache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            const int w = 256, h = 256;
            var px = new Color32[w * h];
            FillRect(px, w, h, 0, 0, w, h, new Color32(56, 60, 66, 255));
            DrawBevelBorder(px, w, h, 0, 0, w, h, 6, new Color32(82, 88, 96, 255), new Color32(28, 30, 34, 255));

            // Upper status LED row (POWER green, READY green/amber, PITCH amber)
            DrawIndicatorLens(px, w, h, 28, 196, 20, 12, new Color32(85, 235, 110, 255));
            DrawText(px, w, h, "PWR", 24, 174, 7f, 11f, new Color32(210, 216, 222, 255));

            DrawIndicatorLens(px, w, h, 96, 196, 20, 12, new Color32(238, 215, 78, 255));
            DrawText(px, w, h, "RDY", 92, 174, 7f, 11f, new Color32(210, 216, 222, 255));

            DrawIndicatorLens(px, w, h, 168, 196, 20, 12, new Color32(85, 195, 130, 255));
            DrawText(px, w, h, "ONL", 164, 174, 7f, 11f, new Color32(210, 216, 222, 255));

            // 3 tactile membrane keys along bottom with classic Proprinter blue/green lower accent bars
            DrawButton(px, w, h, 18, 36, 66, 78, new Color32(72, 78, 86, 255), "ONL", new Color32(228, 234, 240, 255));
            FillRect(px, w, h, 22, 40, 58, 18, new Color32(42, 118, 188, 255));

            DrawButton(px, w, h, 95, 36, 66, 78, new Color32(72, 78, 86, 255), "LF", new Color32(228, 234, 240, 255));
            FillRect(px, w, h, 99, 40, 58, 18, new Color32(42, 118, 188, 255));

            DrawButton(px, w, h, 172, 36, 66, 78, new Color32(72, 78, 86, 255), "FF", new Color32(228, 234, 240, 255));
            FillRect(px, w, h, 176, 40, 58, 18, new Color32(42, 152, 112, 255));

            return Store(key, CreateTex(key, w, h, px));
        }

        public static Texture2D Get3287StatusChartTexture()
        {
            const string key = "proc_3287_chart";
            if (Cache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            const int w = 256, h = 256;
            var px = new Color32[w * h];
            FillRect(px, w, h, 0, 0, w, h, new Color32(212, 210, 202, 255));
            DrawBevelBorder(px, w, h, 6, 6, w - 12, h - 12, 2, new Color32(150, 154, 158, 255), new Color32(150, 154, 158, 255));

            FillRect(px, w, h, 14, 214, w - 28, 24, new Color32(58, 116, 168, 255));
            DrawText(px, w, h, "3287 MATRIX", 24, 220, 9f, 13f, new Color32(245, 248, 252, 255));

            // Neat technical reference lines
            for (int r = 0; r < 9; r++)
            {
                int ry = 24 + r * 20;
                FillRect(px, w, h, 18, ry, 84, 5, new Color32(96, 102, 110, 255));
                FillRect(px, w, h, 120, ry, 112, 5, new Color32(124, 128, 134, 255));
            }

            return Store(key, CreateTex(key, w, h, px));
        }

        public static Texture2D Get3278StatusStripTexture()
        {
            const string key = "proc_3278_status";
            if (Cache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            const int w = 128, h = 256;
            var px = new Color32[w * h];
            FillRect(px, w, h, 0, 0, w, h, new Color32(26, 28, 32, 255));

            Color32 legend = new Color32(182, 188, 194, 255);
            DrawText(px, w, h, "SYSTEM", 12, 214, 7.5f, 12f, legend);
            DrawText(px, w, h, "AVAIL", 12, 196, 7.5f, 12f, legend);

            DrawText(px, w, h, "INSERT", 12, 142, 7.5f, 12f, legend);
            DrawText(px, w, h, "MODE", 12, 124, 7.5f, 12f, legend);

            DrawText(px, w, h, "INPUT", 12, 70, 7.5f, 12f, legend);
            DrawText(px, w, h, "INHIB", 12, 52, 7.5f, 12f, legend);

            return Store(key, CreateTex(key, w, h, px));
        }

        public static Texture2D GetGreenbarFormTexture()
        {
            const string key = "proc_greenbar_form";
            if (Cache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            const int w = 256, h = 256;
            var px = new Color32[w * h];
            Color32 whiteBar = new Color32(244, 246, 240, 255);
            Color32 greenBar = new Color32(204, 232, 202, 255);
            Color32 ruleLine = new Color32(168, 206, 168, 255);
            Color32 pinHole = new Color32(62, 66, 68, 255);
            Color32 printInk = new Color32(58, 64, 68, 255);

            for (int y = 0; y < h; y++)
            {
                int band = (y / 16) % 2;
                Color32 rowCol = (y % 16 == 0) ? ruleLine : (band == 0 ? greenBar : whiteBar);
                int ro = y * w;
                for (int x = 0; x < w; x++)
                    px[ro + x] = rowCol;
            }

            // Left & right tractor-feed sprocket pin holes + subtle simulated 132-col printout lines
            for (int i = 0; i < 16; i++)
            {
                int cy = 8 + i * 16;
                FillCircle(px, w, h, 10, cy, 3.2f, pinHole);
                FillCircle(px, w, h, w - 11, cy, 3.2f, pinHole);

                if (i % 3 != 0)
                {
                    int lineLen = 90 + ((i * 37) % 110);
                    FillRect(px, w, h, 24, cy - 1, lineLen, 2, printInk);
                }
            }

            return Store(key, CreateTex(key, w, h, px, TextureWrapMode.Repeat));
        }

        public static Texture2D GetModelBadgeTexture(string modelText)
        {
            string clean = (modelText ?? "MODEL").ToUpperInvariant().Trim();
            string key = "proc_badge_" + clean;
            if (Cache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            const int w = 256, h = 48;
            var px = new Color32[w * h];
            // Two-tone vintage brushed-silver left + charcoal-black right nameplate
            FillRect(px, w, h, 0, 0, w, h, new Color32(215, 220, 226, 255));
            FillRect(px, w, h, 88, 5, w - 94, h - 10, new Color32(28, 32, 38, 255));
            DrawBevelBorder(px, w, h, 0, 0, w, h, 3, new Color32(242, 245, 248, 255), new Color32(124, 130, 138, 255));

            DrawText(px, w, h, "S-370", 12, 15, 10f, 18f, new Color32(34, 42, 54, 255));
            DrawText(px, w, h, clean, 102, 15, 12f, 18f, new Color32(232, 236, 242, 255));

            return Store(key, CreateTex(key, w, h, px));
        }

        private static Texture2D CreateTex(string name, int w, int h, Color32[] px, TextureWrapMode wrap = TextureWrapMode.Clamp)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                name = name,
                filterMode = FilterMode.Trilinear,
                wrapMode = wrap,
                anisoLevel = 4
            };
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        private static Texture2D Store(string key, Texture2D tex)
        {
            Cache[key] = tex;
            return tex;
        }

        private static void FillRect(Color32[] px, int w, int h, int x0, int y0, int rw, int rh, Color32 c)
        {
            int x1 = Mathf.Clamp(x0 + rw, 0, w);
            int y1 = Mathf.Clamp(y0 + rh, 0, h);
            x0 = Mathf.Clamp(x0, 0, w);
            y0 = Mathf.Clamp(y0, 0, h);
            for (int y = y0; y < y1; y++)
            {
                int ro = y * w;
                for (int x = x0; x < x1; x++)
                    px[ro + x] = c;
            }
        }

        private static void FillCircle(Color32[] px, int w, int h, float cx, float cy, float r, Color32 c)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r - 1f));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + r + 1f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r - 1f));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + r + 1f));
            for (int y = y0; y <= y1; y++)
            {
                int ro = y * w;
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    float a = Mathf.Clamp01(r + 0.5f - d);
                    if (a <= 0f) continue;
                    Color32 bg = px[ro + x];
                    px[ro + x] = Color32.Lerp(bg, c, a);
                }
            }
        }

        private static void DrawBevelBorder(Color32[] px, int w, int h, int x0, int y0, int rw, int rh, int t, Color32 hi, Color32 lo)
        {
            FillRect(px, w, h, x0, y0 + rh - t, rw, t, hi);
            FillRect(px, w, h, x0, y0, t, rh, hi);
            FillRect(px, w, h, x0, y0, rw, t, lo);
            FillRect(px, w, h, x0 + rw - t, y0, t, rh, lo);
        }

        private static void DrawButton(Color32[] px, int w, int h, int x, int y, int bw, int bh, Color32 face, string label, Color32 ink)
        {
            FillRect(px, w, h, x - 2, y - 2, bw + 4, bh + 4, new Color32(16, 18, 22, 255));
            FillRect(px, w, h, x, y, bw, bh, face);
            Color32 hi = new Color32(
                (byte)Mathf.Min(255, face.r + 36),
                (byte)Mathf.Min(255, face.g + 36),
                (byte)Mathf.Min(255, face.b + 36), 255);
            Color32 lo = new Color32(
                (byte)Mathf.Max(0, face.r - 42),
                (byte)Mathf.Max(0, face.g - 42),
                (byte)Mathf.Max(0, face.b - 42), 255);
            DrawBevelBorder(px, w, h, x, y, bw, bh, 3, hi, lo);

            if (!string.IsNullOrEmpty(label))
            {
                float gw = Mathf.Min(8.5f, (bw - 10f) / Mathf.Max(1, label.Length) * 0.78f);
                float gh = Mathf.Min(12f, bh * 0.36f);
                float totalW = label.Length * (gw * 1.28f);
                float tx = x + (bw - totalW) * 0.5f;
                float ty = y + (bh - gh) * 0.5f;
                DrawText(px, w, h, label, tx, ty, gw, gh, ink);
            }
        }

        private static void DrawIndicatorLens(Color32[] px, int w, int h, int x, int y, int lw, int lh, Color32 glow)
        {
            FillRect(px, w, h, x - 2, y - 2, lw + 4, lh + 4, new Color32(18, 20, 24, 255));
            FillRect(px, w, h, x, y, lw, lh, glow);
        }

        private static void DrawText(Color32[] px, int w, int h, string text, float x, float y, float gw, float gh, Color32 ink)
        {
            if (string.IsNullOrEmpty(text)) return;
            float adv = gw * 1.30f;
            float r = Mathf.Max(0.95f, gw * 0.13f);
            for (int i = 0; i < text.Length; i++)
            {
                char ch = char.ToUpperInvariant(text[i]);
                if (ch == ' ' || !MicroGlyphs.TryGetValue(ch, out var s))
                    continue;
                float x0 = x + i * adv;
                for (int k = 0; k < s.Length; k += 4)
                {
                    DrawSegment(px, w, h,
                        x0 + s[k] * gw, y + s[k + 1] * gh,
                        x0 + s[k + 2] * gw, y + s[k + 3] * gh,
                        r, ink);
                }
            }
        }

        private static void DrawSegment(Color32[] px, int w, int h, float ax, float ay, float bx, float by, float r, Color32 ink)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ax, bx) - r - 1f));
            int maxX = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(ax, bx) + r + 1f));
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ay, by) - r - 1f));
            int maxY = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(ay, by) + r + 1f));

            float vx = bx - ax, vy = by - ay;
            float lenSq = vx * vx + vy * vy;

            for (int py = minY; py <= maxY; py++)
            {
                int ro = py * w;
                for (int pxX = minX; pxX <= maxX; pxX++)
                {
                    float wx = pxX - ax, wy = py - ay;
                    float t = lenSq > 1e-4f ? Mathf.Clamp01((wx * vx + wy * vy) / lenSq) : 0f;
                    float dx = wx - vx * t, dy = wy - vy * t;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(r + 0.55f - dist);
                    if (a <= 0f) continue;
                    Color32 bg = px[ro + pxX];
                    px[ro + pxX] = Color32.Lerp(bg, ink, a);
                }
            }
        }
    }
}
