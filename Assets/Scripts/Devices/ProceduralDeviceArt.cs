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
            ['J'] = new[] { 0.25f,1.0f,0.85f,1.0f, 0.65f,1.0f,0.65f,0.18f, 0.65f,0.18f,0.40f,0.0f, 0.40f,0.0f,0.12f,0.18f },
            ['K'] = new[] { 0.1f,0.0f,0.1f,1.0f, 0.1f,0.48f,0.9f,1.0f, 0.35f,0.62f,0.9f,0.0f },
            ['L'] = new[] { 0.1f,1.0f,0.1f,0.0f, 0.1f,0.0f,0.9f,0.0f },
            ['M'] = new[] { 0.08f,0.0f,0.08f,1.0f, 0.08f,1.0f,0.5f,0.35f, 0.5f,0.35f,0.92f,1.0f, 0.92f,1.0f,0.92f,0.0f },
            ['N'] = new[] { 0.1f,0.0f,0.1f,1.0f, 0.1f,1.0f,0.9f,0.0f, 0.9f,0.0f,0.9f,1.0f },
            ['O'] = new[] { 0.15f,0.0f,0.85f,0.0f, 0.85f,0.0f,0.92f,0.5f, 0.92f,0.5f,0.85f,1.0f, 0.85f,1.0f,0.15f,1.0f, 0.15f,1.0f,0.08f,0.5f, 0.08f,0.5f,0.15f,0.0f },
            ['P'] = new[] { 0.1f,0.0f,0.1f,1.0f, 0.1f,1.0f,0.88f,1.0f, 0.88f,1.0f,0.88f,0.5f, 0.88f,0.5f,0.1f,0.5f },
            ['Q'] = new[] { 0.15f,0.0f,0.85f,0.0f, 0.85f,0.0f,0.92f,0.5f, 0.92f,0.5f,0.85f,1.0f, 0.85f,1.0f,0.15f,1.0f, 0.15f,1.0f,0.08f,0.5f, 0.08f,0.5f,0.15f,0.0f, 0.58f,0.32f,0.95f,0.0f },
            ['R'] = new[] { 0.1f,0.0f,0.1f,1.0f, 0.1f,1.0f,0.88f,1.0f, 0.88f,1.0f,0.88f,0.5f, 0.88f,0.5f,0.1f,0.5f, 0.48f,0.5f,0.9f,0.0f },
            ['S'] = new[] { 0.9f,0.92f,0.15f,1.0f, 0.15f,1.0f,0.12f,0.52f, 0.12f,0.52f,0.88f,0.48f, 0.88f,0.48f,0.85f,0.0f, 0.85f,0.0f,0.1f,0.08f },
            ['T'] = new[] { 0.08f,1.0f,0.92f,1.0f, 0.5f,0.0f,0.5f,1.0f },
            ['U'] = new[] { 0.1f,1.0f,0.1f,0.12f, 0.1f,0.12f,0.9f,0.12f, 0.9f,0.12f,0.9f,1.0f },
            ['V'] = new[] { 0.08f,1.0f,0.5f,0.0f, 0.92f,1.0f,0.5f,0.0f },
            ['W'] = new[] { 0.06f,1.0f,0.28f,0.0f, 0.28f,0.0f,0.5f,0.55f, 0.5f,0.55f,0.72f,0.0f, 0.72f,0.0f,0.94f,1.0f },
            ['X'] = new[] { 0.1f,0.0f,0.9f,1.0f, 0.1f,1.0f,0.9f,0.0f },
            ['Y'] = new[] { 0.1f,1.0f,0.5f,0.48f, 0.9f,1.0f,0.5f,0.48f, 0.5f,0.48f,0.5f,0.0f },
            ['Z'] = new[] { 0.1f,1.0f,0.9f,1.0f, 0.9f,1.0f,0.1f,0.0f, 0.1f,0.0f,0.9f,0.0f },
            ['!'] = new[] { 0.5f,0.28f,0.5f,1.0f, 0.5f,0.0f,0.5f,0.10f },
            ['.'] = new[] { 0.48f,0.02f,0.52f,0.08f },
            [','] = new[] { 0.55f,0.14f,0.38f,-0.08f },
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

        /// <summary>
        /// 100% clean-room procedural matte-black System/370 CPU operator console panel texture
        /// with indicator lamp legends, red/grey register strips, 5 selector dial scales,
        /// mechanical usage meters, and 8 hex-dial scale markings.
        /// </summary>
        public static Texture2D GetS370ControlPanelTexture()
        {
            const string key = "proc_s370_panel";
            if (Cache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            const int w = 1024, h = 1024;
            var px = new Color32[w * h];
            Color32 matteBlack = new Color32(30, 32, 36, 255);
            Color32 panelSeam = new Color32(14, 15, 18, 255);
            Color32 subPanel = new Color32(35, 38, 43, 255);
            Color32 crispWhite = new Color32(236, 240, 244, 255);
            Color32 dimWhite = new Color32(178, 184, 192, 255);
            Color32 legendRed = new Color32(196, 62, 56, 255);
            Color32 legendGrey = new Color32(72, 76, 84, 255);
            Color32 lampOff = new Color32(52, 54, 58, 255);
            Color32 lampAmber = new Color32(246, 196, 82, 255);
            Color32 lampRed = new Color32(235, 76, 62, 255);
            Color32 lampWhite = new Color32(248, 244, 224, 255);

            FillRect(px, w, h, 0, 0, w, h, matteBlack);

            // Top banner strip (y = 948..1024) with clean "SYSTEM 370" typography on right
            FillRect(px, w, h, 0, 944, w, 4, panelSeam);
            DrawText(px, w, h, "SYSTEM", 748, 964, 11f, 18f, dimWhite);
            DrawText(px, w, h, "370", 856, 956, 26f, 48f, crispWhite);

            // Horizontal panel section dividers matching classic S/370 console architecture
            FillRect(px, w, h, 0, 818, w, 4, panelSeam); // Below upper header / Emergency Pull band
            FillRect(px, w, h, 266, 488, 4, 456, panelSeam); // Vertical divider between left toggles & lamp banks
            FillRect(px, w, h, 0, 682, 266, 4, panelSeam); // Left sub-panel horizontal divider
            FillRect(px, w, h, 0, 484, w, 5, panelSeam); // Above 5-dial rotary strip
            FillRect(px, w, h, 0, 356, w, 6, panelSeam); // Above slanted lower operator deck

            // Left sub-panel switch legend bars & toggle labels
            FillRect(px, w, h, 42, 760, 180, 6, dimWhite);
            DrawText(px, w, h, "POWER", 50, 774, 8f, 12f, dimWhite);
            DrawText(px, w, h, "CNTL", 132, 774, 8f, 12f, dimWhite);
            FillRect(px, w, h, 146, 636, 78, 12, dimWhite);
            DrawText(px, w, h, "CONS", 152, 654, 7f, 11f, dimWhite);
            DrawText(px, w, h, "NORM", 152, 536, 7f, 11f, dimWhite);

            // Upper Indicator Lamp Bank (y = 685..805): 2 long horizontal rows across two banks
            FillRect(px, w, h, 286, 692, 710, 112, subPanel);
            FillRect(px, w, h, 304, 782, 280, 5, dimWhite);
            FillRect(px, w, h, 610, 782, 360, 5, dimWhite);
            DrawText(px, w, h, "SYSTEM STATUS", 374, 792, 7f, 10f, dimWhite);
            DrawText(px, w, h, "SYSTEM CHECK", 718, 792, 7f, 10f, dimWhite);

            for (int row = 0; row < 2; row++)
            {
                int cy = row == 0 ? 764 : 722;
                for (int i = 0; i < 18; i++)
                {
                    int cx = 314 + i * 16;
                    Color32 col = ((i + row * 5) % 4 == 0) ? lampAmber : ((i % 7 == 2) ? lampRed : lampOff);
                    FillCircle(px, w, h, cx, cy, 4.8f, col);
                }
                for (int i = 0; i < 18; i++)
                {
                    int cx = 622 + i * 19;
                    Color32 col = ((i + row * 3) % 5 == 0) ? lampWhite : ((i % 6 == 1) ? lampRed : lampOff);
                    FillCircle(px, w, h, cx, cy, 4.8f, col);
                }
            }

            // Middle Register Display Matrix (y = 505..640): distinctive RED & GREY legend strips above lamp rows
            FillRect(px, w, h, 286, 502, 710, 142, subPanel);
            // Row A: Red legend strips across left & right register banks
            FillRect(px, w, h, 304, 608, 288, 16, legendRed);
            FillRect(px, w, h, 616, 608, 356, 16, legendRed);
            // Row B: Grey legend strips across left & right register banks
            FillRect(px, w, h, 304, 548, 288, 16, legendGrey);
            FillRect(px, w, h, 616, 548, 356, 16, legendGrey);

            for (int row = 0; row < 2; row++)
            {
                int cy = row == 0 ? 590 : 530;
                for (int i = 0; i < 18; i++)
                {
                    int cx = 314 + i * 16;
                    Color32 col = ((i * 3 + row) % 5 == 0) ? lampAmber : ((i % 4 == 0) ? lampWhite : lampOff);
                    FillCircle(px, w, h, cx, cy, 4.8f, col);
                }
                for (int i = 0; i < 18; i++)
                {
                    int cx = 626 + i * 19;
                    Color32 col = ((i * 2 + row) % 4 == 0) ? lampWhite : ((i % 5 == 2) ? lampAmber : lampOff);
                    FillCircle(px, w, h, cx, cy, 4.8f, col);
                }
            }

            // 5-Dial Rotary Selector Strip (y = 362..480)
            string[] dialLabels = { "ADDR CMP", "STOR SEL", "RATE", "CHK CNTL", "PROCESS" };
            for (int d = 0; d < 5; d++)
            {
                int cx = 248 + d * 158;
                int cy = 414;
                FillRect(px, w, h, cx - 64, 462, 128, 3, dimWhite);
                DrawText(px, w, h, dialLabels[d], cx - 44, 468, 6.5f, 9.5f, dimWhite);
                // White radial tick marks around each selector dial
                for (int t = 0; t < 8; t++)
                {
                    float ang = (t * 45f) * Mathf.Deg2Rad;
                    float ax = cx + Mathf.Cos(ang) * 24f;
                    float ay = cy + Mathf.Sin(ang) * 24f;
                    float bx = cx + Mathf.Cos(ang) * 34f;
                    float by = cy + Mathf.Sin(ang) * 34f;
                    DrawSegment(px, w, h, ax, ay, bx, by, 1.4f, dimWhite);
                }
            }

            // Lower Slanted Operator Deck (y = 0..356)
            // Two mechanical 5-digit usage meters on left
            FillRect(px, w, h, 108, 256, 78, 24, new Color32(16, 18, 22, 255));
            DrawText(px, w, h, "03960", 116, 262, 9f, 12f, crispWhite);
            FillRect(px, w, h, 108, 134, 78, 24, new Color32(16, 18, 22, 255));
            DrawText(px, w, h, "00368", 116, 140, 9f, 12f, crispWhite);

            // Header bars above the 8 hexadecimal thumbwheel/rotary dials
            FillRect(px, w, h, 422, 228, 120, 4, dimWhite);
            DrawText(px, w, h, "DATA", 464, 236, 7f, 10f, dimWhite);
            FillRect(px, w, h, 558, 228, 390, 4, dimWhite);
            DrawText(px, w, h, "MAIN STORAGE ADDRESS", 654, 236, 7f, 10f, dimWhite);

            for (int hIdx = 0; hIdx < 8; hIdx++)
            {
                int cx = 446 + hIdx * 68;
                int cy = 158;
                for (int t = 0; t < 16; t++)
                {
                    float ang = (t * 22.5f) * Mathf.Deg2Rad;
                    float ax = cx + Mathf.Cos(ang) * 26f;
                    float ay = cy + Mathf.Sin(ang) * 26f;
                    float bx = cx + Mathf.Cos(ang) * 32f;
                    float by = cy + Mathf.Sin(ang) * 32f;
                    DrawSegment(px, w, h, ax, ay, bx, by, 1.1f, dimWhite);
                }
            }

            return Store(key, CreateTex(key, w, h, px));
        }

        /// <summary>
        /// 100% clean-room procedural 3278 / 3279 beam-spring keyboard deck texture:
        /// dark-charcoal outer modifier/function keys surrounding slate-grey sculpted alphanumeric
        /// keys, plus left 3-key vertical column and right 2x4 PA/cursor keypad cluster.
        /// </summary>
        public static Texture2D Get3278BeamSpringKeycapTexture()
        {
            const string key = "proc_3278_kbd";
            if (Cache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            const int w = 1024, h = 384;
            var px = new Color32[w * h];
            Color32 wellDark = new Color32(22, 24, 27, 255);
            Color32 modKey = new Color32(42, 45, 50, 255);
            Color32 alphaKey = new Color32(106, 112, 118, 255);
            Color32 legendLight = new Color32(236, 238, 240, 255);

            FillRect(px, w, h, 0, 0, w, h, wellDark);

            // Left vertical column (3 dark charcoal function keys: EEOF, EINP, TEST)
            string[] leftCols = { "TEST", "EINP", "EEOF" };
            for (int r = 0; r < 3; r++)
                DrawButton(px, w, h, 24, 72 + r * 66, 56, 54, modKey, leftCols[r], legendLight);

            // Center main typewriter block (5 rows)
            string[] rowTop = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "-", "PF1", "PF2", "PF3" };
            for (int i = 0; i < rowTop.Length; i++)
            {
                bool isMod = i >= 11;
                DrawButton(px, w, h, 126 + i * 48, 286, 42, 46, isMod ? modKey : alphaKey, rowTop[i], legendLight);
            }

            string[] rowQ = { "TAB", "Q", "W", "E", "R", "T", "Y", "U", "I", "O", "P", "PF4", "PF5" };
            DrawButton(px, w, h, 108, 230, 62, 46, modKey, "TAB", legendLight);
            for (int i = 1; i < rowQ.Length; i++)
            {
                bool isMod = i >= 11;
                DrawButton(px, w, h, 126 + i * 48, 230, 42, 46, isMod ? modKey : alphaKey, rowQ[i], legendLight);
            }

            string[] rowA = { "A", "S", "D", "F", "G", "H", "J", "K", "L", ";", "PF6" };
            DrawButton(px, w, h, 108, 174, 72, 46, modKey, "LOCK", legendLight);
            for (int i = 0; i < rowA.Length; i++)
            {
                bool isMod = i >= 10;
                DrawButton(px, w, h, 186 + i * 48, 174, 42, 46, isMod ? modKey : alphaKey, rowA[i], legendLight);
            }
            DrawButton(px, w, h, 714, 174, 68, 46, modKey, "RET", legendLight);

            string[] rowZ = { "Z", "X", "C", "V", "B", "N", "M", ",", ".", "/" };
            DrawButton(px, w, h, 108, 118, 90, 46, modKey, "SHFT", legendLight);
            for (int i = 0; i < rowZ.Length; i++)
                DrawButton(px, w, h, 204 + i * 48, 118, 42, 46, alphaKey, rowZ[i], legendLight);
            DrawButton(px, w, h, 684, 118, 98, 46, modKey, "SHFT", legendLight);

            // Bottom row: RESET, ALT, wide charcoal spacebar, ALT, ENTER
            DrawButton(px, w, h, 108, 58, 72, 48, modKey, "RSET", legendLight);
            DrawButton(px, w, h, 188, 58, 58, 48, modKey, "ALT", legendLight);
            DrawButton(px, w, h, 254, 58, 354, 48, modKey, "", legendLight);
            DrawButton(px, w, h, 616, 58, 66, 48, modKey, "ALT", legendLight);
            DrawButton(px, w, h, 690, 58, 92, 48, modKey, "ENTR", legendLight);

            // Right separate 2x4 keypad cluster (PA1/PA2, INS/DEL, 4 cursor keys)
            string[,] rightPad =
            {
                { "PA1", "PA2" },
                { "INS", "DEL" },
                { "UP",  "HM"  },
                { "LT",  "RT"  }
            };
            for (int r = 0; r < 4; r++)
            {
                int ry = 258 - r * 62;
                DrawButton(px, w, h, 834, ry, 70, 52, modKey, rightPad[r, 0], legendLight);
                DrawButton(px, w, h, 912, ry, 70, 52, modKey, rightPad[r, 1], legendLight);
            }

            return Store(key, CreateTex(key, w, h, px));
        }

        /// <summary>
        /// Classic 1970s computer-room "ACHTUNG! ... BLINKENLICHTEN" visitor placard texture.
        /// </summary>
        public static Texture2D GetBlinkenlichtenSignTexture()
        {
            const string key = "proc_blinkenlichten_sign";
            if (Cache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            const int w = 768, h = 1024;
            var px = new Color32[w * h];

            Color32 parchment = new Color32(238, 231, 212, 255);
            Color32 darkInk = new Color32(28, 30, 34, 255);
            Color32 warningRed = new Color32(186, 38, 32, 255);
            Color32 amberLamp = new Color32(235, 168, 42, 255);
            Color32 whiteInk = new Color32(248, 244, 236, 255);

            // Warm 1970s matte card-stock background with subtle paper texture
            for (int y = 0; y < h; y++)
            {
                int ro = y * w;
                for (int x = 0; x < w; x++)
                {
                    int n = ((x * 17 + y * 31) ^ (x * y)) & 7;
                    px[ro + x] = new Color32(
                        (byte)(parchment.r - n),
                        (byte)(parchment.g - n),
                        (byte)(parchment.b - n), 255);
                }
            }

            // Outer double border (classic 1970s safety placard framing)
            DrawBevelBorder(px, w, h, 18, 18, w - 36, h - 36, 8, darkInk, darkInk);
            DrawBevelBorder(px, w, h, 34, 34, w - 68, h - 68, 3, warningRed, warningRed);

            // Bold red ACHTUNG! header banner
            FillRect(px, w, h, 52, 844, w - 104, 120, warningRed);
            DrawCenteredText(px, w, h, "ACHTUNG!", 872, 46f, 64f, whiteInk);

            // Subheader
            DrawCenteredText(px, w, h, "ALLES TURISTEN UND", 776, 22f, 32f, warningRed);
            DrawCenteredText(px, w, h, "NONTEKNISCHEN LOOKENPEEPERS!", 728, 17.5f, 28f, warningRed);
            FillRect(px, w, h, 72, 706, w - 144, 4, darkInk);

            // Body paragraph 1
            string[] para1 =
            {
                "DAS KOMPUTERMASCHINE IST NICHT",
                "FUR DER GEFINGERPOKEN UND",
                "MITTENGRABEN! ODERWISE IST EASY",
                "TO SCHNAPPEN DER SPRINGENWERK,",
                "BLOWENFUSE UND POPPENCORKEN",
                "MIT SPITZENSPARKSEN."
            };
            for (int i = 0; i < para1.Length; i++)
                DrawCenteredText(px, w, h, para1[i], 648 - i * 42, 14.5f, 22f, darkInk);

            // Body paragraph 2
            string[] para2 =
            {
                "IST NICHT FUR GEWERKEN BEI",
                "DUMMKOPFEN. DER RUBBERNECKEN",
                "SIGHTSEEREN KEEPEN DAS",
                "COTTONPICKEN HANDER IN DAS",
                "POCKETS MUSS."
            };
            for (int i = 0; i < para2.Length; i++)
                DrawCenteredText(px, w, h, para2[i], 382 - i * 42, 14.5f, 22f, darkInk);

            // Decorative blinking-lamp strip above the punchline
            FillRect(px, w, h, 72, 182, w - 144, 3, darkInk);
            for (int l = 0; l < 9; l++)
            {
                int lx = 184 + l * 50;
                FillCircle(px, w, h, lx, 183, 8f, darkInk);
                FillCircle(px, w, h, lx, 183, 5.5f, (l % 2 == 0) ? warningRed : amberLamp);
            }

            // Iconic closing instruction
            DrawCenteredText(px, w, h, "ZO RELAXEN UND WATSCHEN", 118, 18.5f, 28f, darkInk);
            DrawCenteredText(px, w, h, "DER BLINKENLICHTEN.", 72, 21f, 32f, warningRed);

            return Store(key, CreateTex(key, w, h, px));
        }

        private static void DrawCenteredText(Color32[] px, int w, int h, string text, float y, float gw, float gh, Color32 ink)
        {
            if (string.IsNullOrEmpty(text)) return;
            float adv = gw * 1.30f;
            float totalW = (text.Length - 1) * adv + gw;
            float x = (w - totalW) * 0.5f;
            DrawText(px, w, h, text, x, y, gw, gh, ink);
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
