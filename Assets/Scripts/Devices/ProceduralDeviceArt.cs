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

            // Upper Indicator Lamp Bank (y = 685..805): 2 rows x 16 recessed sockets (8 left + 8 right, nibble-grouped)
            FillRect(px, w, h, 286, 692, 710, 112, subPanel);
            FillRect(px, w, h, 304, 782, 280, 5, dimWhite);
            FillRect(px, w, h, 610, 782, 360, 5, dimWhite);
            DrawText(px, w, h, "SYSTEM STATUS", 362, 792, 7f, 10f, dimWhite);
            DrawText(px, w, h, "PSW MASK / FLAGS", 698, 792, 7f, 10f, dimWhite);

            Color32 socketWell = new Color32(16, 18, 22, 255);
            Color32 socketRim = new Color32(58, 62, 70, 255);
            for (int row = 0; row < 2; row++)
            {
                int cy = row == 0 ? 764 : 722;
                for (int i = 0; i < 8; i++)
                {
                    int cxL = 318 + i * 32 + (i >= 4 ? 14 : 0);
                    FillCircle(px, w, h, cxL, cy, 8.0f, socketRim);
                    FillCircle(px, w, h, cxL, cy, 6.2f, socketWell);

                    int cxR = 636 + i * 40 + (i >= 4 ? 18 : 0);
                    FillCircle(px, w, h, cxR, cy, 8.0f, socketRim);
                    FillCircle(px, w, h, cxR, cy, 6.2f, socketWell);
                }
            }

            // Middle Register Display Matrix (y = 505..640): distinctive RED & GREY legend strips above 3D jewel lamp rows
            FillRect(px, w, h, 286, 502, 710, 142, subPanel);
            // Row A: Red legend strips across left & right register banks (24-bit Instruction Address)
            FillRect(px, w, h, 304, 608, 288, 16, legendRed);
            FillRect(px, w, h, 616, 608, 356, 16, legendRed);
            DrawText(px, w, h, "INSTR ADDR HI", 366, 611, 6.5f, 9.5f, crispWhite);
            DrawText(px, w, h, "INSTR ADDR LO", 720, 611, 6.5f, 9.5f, crispWhite);
            // Row B: Grey legend strips across left & right register banks (General Registers GR0-GR15)
            FillRect(px, w, h, 304, 548, 288, 16, legendGrey);
            FillRect(px, w, h, 616, 548, 356, 16, legendGrey);
            DrawText(px, w, h, "GEN REG HI", 386, 551, 6.5f, 9.5f, crispWhite);
            DrawText(px, w, h, "GEN REG LO", 738, 551, 6.5f, 9.5f, crispWhite);

            for (int row = 0; row < 2; row++)
            {
                int cy = row == 0 ? 590 : 530;
                for (int i = 0; i < 8; i++)
                {
                    int cxL = 318 + i * 32 + (i >= 4 ? 14 : 0);
                    FillCircle(px, w, h, cxL, cy, 8.0f, socketRim);
                    FillCircle(px, w, h, cxL, cy, 6.2f, socketWell);

                    int cxR = 636 + i * 40 + (i >= 4 ? 18 : 0);
                    FillCircle(px, w, h, cxR, cy, 8.0f, socketRim);
                    FillCircle(px, w, h, cxR, cy, 6.2f, socketWell);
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
        /// Blank unconnected IBM 3279 CRT screen (dark charcoal anti-glare CRT glass with subtle
        /// bottom OIA separator and UNCONNECTED status line — zero fake host screen text).
        /// </summary>
        public static Texture2D GetBlank3279ScreenTexture()
        {
            const string key = "proc_3279_blank";
            if (Cache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            const int w = 640, h = 480;
            var px = new Color32[w * h];

            // Subtle dark CRT phosphor glass vignette (authentic unpowered/standby 3279 tube)
            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)h - 0.5f) * 2f;
                int ro = y * w;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)w - 0.5f) * 2f;
                    float r2 = nx * nx + ny * ny;
                    float falloff = Mathf.Clamp01(1f - r2 * 0.35f);
                    byte cr = (byte)(6 + falloff * 8f);
                    byte cg = (byte)(9 + falloff * 11f);
                    byte cb = (byte)(11 + falloff * 13f);
                    px[ro + x] = new Color32(cr, cg, cb, 255);
                }
            }

            // Subtle IBM 3279 OIA baseline rule and minimal unconnected OIA indicator at bottom
            Color32 oiaRule = new Color32(34, 62, 82, 255);
            Color32 oiaInk = new Color32(62, 132, 168, 255);
            FillRect(px, w, h, 0, 26, w, 2, oiaRule);
            DrawText(px, w, h, "4A   IBM-3279   UNCONNECTED", 14f, 8f, 6.2f, 10.5f, oiaInk);

            return Store(key, CreateTex(key, w, h, px));
        }

        /// <summary>
        /// Classic 1970s framed IBM System/370 Data Center Architecture technical wall chart
        /// (blueprint navy & cream with channel/control-unit/device block diagram).
        /// </summary>
        public static Texture2D GetS370ArchitectureChartTexture()
        {
            const string key = "proc_s370_arch_chart";
            if (Cache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            const int w = 1024, h = 640;
            var px = new Color32[w * h];

            Color32 cream = new Color32(236, 234, 224, 255);
            Color32 ibmBlue = new Color32(22, 86, 148, 255);
            Color32 darkNavy = new Color32(18, 42, 74, 255);
            Color32 lightBlue = new Color32(198, 218, 238, 255);
            Color32 gridLine = new Color32(214, 214, 206, 255);
            Color32 busGold = new Color32(184, 128, 32, 255);
            Color32 white = new Color32(246, 248, 252, 255);

            for (int i = 0; i < px.Length; i++) px[i] = cream;

            // Subtle engineering grid
            for (int x = 32; x < w - 32; x += 32) FillRect(px, w, h, x, 32, 1, h - 64, gridLine);
            for (int y = 32; y < h - 32; y += 32) FillRect(px, w, h, 32, y, w - 64, 1, gridLine);

            // Outer technical border + IBM Blue header bar
            DrawBevelBorder(px, w, h, 18, 18, w - 36, h - 36, 4, darkNavy, darkNavy);
            FillRect(px, w, h, 26, h - 98, w - 52, 72, ibmBlue);
            DrawCenteredText(px, w, h, "IBM SYSTEM/370 MODEL 158  -  I/O ARCHITECTURE", h - 72, 17f, 24f, white);

            // Top Tier: S/370 CPU + Main Storage
            FillRect(px, w, h, 312, 430, 400, 82, darkNavy);
            DrawBevelBorder(px, w, h, 312, 430, 400, 82, 3, ibmBlue, ibmBlue);
            DrawCenteredText(px, w, h, "S/370 CPU + MAIN STORAGE", 476, 12f, 17f, white);
            DrawCenteredText(px, w, h, "CHANNELS 0-5 (BUS & TAG)", 446, 9.5f, 13f, lightBlue);

            // Channel Trunk Bus Line
            FillRect(px, w, h, 510, 386, 4, 44, busGold);
            FillRect(px, w, h, 148, 384, 728, 5, busGold);

            // Middle Tier: 4 Control Units
            string[] cuTitles = { "3274-1A", "3803-2", "3830-2", "2821-1" };
            string[] cuSubs   = { "TERMINAL CU", "TAPE CU", "DASD CU", "UNIT REC CU" };
            int[] cuXs = { 76, 304, 532, 760 };
            for (int i = 0; i < 4; i++)
            {
                int cx = cuXs[i] + 72;
                FillRect(px, w, h, cx - 2, 344, 4, 42, busGold);
                FillRect(px, w, h, cuXs[i], 266, 188, 78, lightBlue);
                DrawBevelBorder(px, w, h, cuXs[i], 266, 188, 78, 3, ibmBlue, ibmBlue);
                DrawText(px, w, h, cuTitles[i], cuXs[i] + 34f, 312f, 11f, 16f, darkNavy);
                DrawText(px, w, h, cuSubs[i], cuXs[i] + 24f, 282f, 8.5f, 12f, ibmBlue);

                // Drop bus to device tier
                FillRect(px, w, h, cx - 2, 200, 4, 66, darkNavy);
            }

            // Bottom Tier: 4 Device Groups
            string[] devTitles = { "3279 / 3287", "3420 TAPE", "3350 / 3380", "1403 / 3505" };
            string[] devSubs   = { "00C0 - 00C7", "0480 - 0581", "0140 - 06D3", "000C - 000F" };
            for (int i = 0; i < 4; i++)
            {
                FillRect(px, w, h, cuXs[i], 106, 188, 94, cream);
                DrawBevelBorder(px, w, h, cuXs[i], 106, 188, 94, 3, darkNavy, darkNavy);
                FillRect(px, w, h, cuXs[i] + 3, 168, 182, 29, ibmBlue);
                DrawText(px, w, h, devTitles[i], cuXs[i] + 22f, 175f, 9.5f, 13.5f, white);
                DrawText(px, w, h, devSubs[i], cuXs[i] + 28f, 130f, 9f, 13f, darkNavy);
            }

            // Footer engineering title block
            FillRect(px, w, h, 26, 26, w - 52, 40, darkNavy);
            DrawCenteredText(px, w, h, "GA22-7000  |  IBM SYSTEM/370 PRINCIPLES OF OPERATION  |  COMPUTER ROOM", 39, 9.5f, 13f, lightBlue);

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

        /// <summary>
        /// Classic 1970s IBM 1403 wide continuous-form greenbar line-printer ASCII overstrike
        /// art poster (tasteful retro 70s glamour pin-up silhouette rendered in authentic
        /// character-density overstrike halftones on 3 fanfold greenbar sheets).
        /// </summary>
        public static Texture2D GetGreenbarPinupPosterTexture()
        {
            const string key = "proc_greenbar_pinup";
            if (Cache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            const int w = 768, h = 1152;
            var px = new Color32[w * h];

            Color32 whiteBar = new Color32(244, 244, 234, 255);
            Color32 greenBar = new Color32(204, 231, 198, 255);
            Color32 ruleLine = new Color32(162, 202, 160, 255);
            Color32 perfDot = new Color32(142, 146, 138, 255);
            Color32 holeBg = new Color32(170, 174, 168, 255);
            Color32 holeRim = new Color32(96, 102, 98, 255);
            Color32 inkDark = new Color32(26, 28, 32, 255);
            Color32 inkMid = new Color32(62, 66, 72, 255);
            Color32 inkLight = new Color32(118, 124, 126, 255);

            // 1. Wide continuous-form greenbar bands + fanfold creases
            for (int y = 0; y < h; y++)
            {
                int band = (y / 24) % 2;
                bool isRule = (y % 24 == 0);
                // Horizontal fanfold paper-crease shadows at 1/3 and 2/3 height
                int creaseDist = Mathf.Min(Mathf.Abs(y - h / 3), Mathf.Abs(y - (2 * h) / 3));
                int shade = creaseDist < 5 ? (5 - creaseDist) * 7 : 0;

                Color32 baseCol = isRule ? ruleLine : (band == 0 ? greenBar : whiteBar);
                Color32 rowCol = new Color32(
                    (byte)Mathf.Max(0, baseCol.r - shade),
                    (byte)Mathf.Max(0, baseCol.g - shade),
                    (byte)Mathf.Max(0, baseCol.b - shade), 255);

                int ro = y * w;
                for (int x = 0; x < w; x++)
                    px[ro + x] = rowCol;
            }

            // 2. Left & right tractor-feed sprocket margins + perforation ticks
            for (int y = 12; y < h; y += 24)
            {
                FillCircle(px, w, h, 20, y, 6.2f, holeRim);
                FillCircle(px, w, h, 20, y, 4.8f, holeBg);
                FillCircle(px, w, h, w - 21, y, 6.2f, holeRim);
                FillCircle(px, w, h, w - 21, y, 4.8f, holeBg);
            }
            for (int y = 0; y < h; y += 8)
            {
                FillRect(px, w, h, 42, y, 2, 4, perfDot);
                FillRect(px, w, h, w - 44, y, 2, 4, perfDot);
            }

            // 3. Classic 1403 job header & footer lines
            DrawCenteredText(px, w, h, "IBM 1403  -  SYS1.FUNLIB  -  PINUP74", h - 42, 11f, 16f, inkDark);
            DrawCenteredText(px, w, h, "END OF LISTING  -  132 COL OVERSTRIKE", 24, 10f, 14f, inkMid);

            // 4. Tasteful retro 1970s glamour pin-up silhouette rendered in ASCII overstrike halftone cells
            const int cols = 74;
            const int rows = 92;
            const int marginX = 58;
            const int marginBottom = 60;
            const int cellW = 9;
            const int cellH = 11;

            for (int r = 0; r < rows; r++)
            {
                // Normalized portrait coords: u in [-1, 1], v in [0 (feet), 1 (top of head)]
                float v = (r + 0.5f) / rows;
                int py = marginBottom + r * cellH;

                for (int c = 0; c < cols; c++)
                {
                    float u = ((c + 0.5f) / cols) * 2f - 1f;
                    int pxX = marginX + c * cellW;

                    float density = EvaluateRetroPinupDensity(u, v);
                    if (density < 0.08f)
                        continue;

                    // Map density to authentic 1403 line-printer overstrike glyph patterns
                    DrawAsciiHalftoneCell(px, w, h, pxX, py, cellW, cellH, density, (c + r) & 3, inkDark, inkMid, inkLight);
                }
            }

            return Store(key, CreateTex(key, w, h, px));
        }

        /// <summary>
        /// Procedural brushed-aluminum 3-section toggle switch faceplate for the IBM 029 keyboard unit.
        /// </summary>
        public static Texture2D Get029SwitchPanelTexture()
        {
            const string key = "proc_029_switches";
            if (Cache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            const int w = 512, h = 160;
            var px = new Color32[w * h];
            Color32 brushed = new Color32(204, 208, 212, 255);
            Color32 seam = new Color32(82, 86, 92, 255);
            Color32 ink = new Color32(26, 28, 32, 255);

            for (int y = 0; y < h; y++)
            {
                int grain = ((y * 19) & 7) - 3;
                int ro = y * w;
                for (int x = 0; x < w; x++)
                {
                    px[ro + x] = new Color32(
                        (byte)Mathf.Clamp(brushed.r + grain, 0, 255),
                        (byte)Mathf.Clamp(brushed.g + grain, 0, 255),
                        (byte)Mathf.Clamp(brushed.b + grain, 0, 255), 255);
                }
            }

            // 3 vertical section divider seams matching IBM 029 switch panel
            FillRect(px, w, h, 118, 0, 3, h, seam);
            FillRect(px, w, h, 388, 0, 3, h, seam);
            DrawBevelBorder(px, w, h, 0, 0, w, h, 3, new Color32(235, 238, 240, 255), seam);

            // Switch legends (ON above, function labels below)
            DrawText(px, w, h, "ON", 52, 118, 7f, 11f, ink);
            DrawText(px, w, h, "AUTO", 38, 34, 6.5f, 10f, ink);
            DrawText(px, w, h, "SKIP", 38, 18, 6.5f, 10f, ink);

            string[] midLbls = { "PROG", "FEED", "PRNT", "LZ" };
            for (int i = 0; i < 4; i++)
            {
                int sx = 152 + i * 58;
                DrawText(px, w, h, "ON", sx + 4, 118, 6.5f, 10f, ink);
                DrawText(px, w, h, midLbls[i], sx - 4, 24, 6.5f, 10f, ink);
            }

            DrawText(px, w, h, "ON", 442, 118, 7f, 11f, ink);
            DrawText(px, w, h, "CLEAR", 422, 24, 6.5f, 10f, ink);

            return Store(key, CreateTex(key, w, h, px));
        }

        /// <summary>
        /// Authentic 80-column punched card face (manila buff or pale-blue JCL header variant)
        /// with printed column/row micro-grid and realistic rectangular Hollerith punch holes.
        /// </summary>
        public static Texture2D GetPunchCardTexture(bool blueHeader = false)
        {
            string key = blueHeader ? "proc_punchcard_blue" : "proc_punchcard_manila";
            if (Cache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            const int w = 512, h = 224;
            var px = new Color32[w * h];
            Color32 cardBg = blueHeader ? new Color32(174, 204, 224, 255) : new Color32(228, 214, 178, 255);
            Color32 stripe = blueHeader ? new Color32(102, 152, 192, 255) : new Color32(204, 188, 148, 255);
            Color32 ink = new Color32(72, 68, 60, 255);
            Color32 hole = new Color32(36, 34, 32, 255);

            FillRect(px, w, h, 0, 0, w, h, cardBg);
            FillRect(px, w, h, 0, h - 22, w, 16, stripe);

            // Clipped top-left corner triangle hint (darker corner edge)
            for (int y = 0; y < 22; y++)
                for (int x = 0; x < 22 - y; x++)
                    px[(h - 1 - y) * w + x] = new Color32(142, 138, 128, 255);

            // Top printed interpreted JCL line
            DrawText(px, w, h, blueHeader ? "//JOBCARD  JOB  (ACCT),CLASS=A" : "//STEP01   EXEC PGM=IEFBR14", 30, h - 20, 7f, 10f, ink);

            // Printed 10-row x 40-column micro-grid + realistic rectangular Hollerith punch holes
            for (int r = 0; r < 10; r++)
            {
                int ry = 22 + r * 16;
                for (int c = 0; c < 44; c++)
                {
                    int cx = 24 + c * 10;
                    // Tiny printed digit dot
                    FillRect(px, w, h, cx + 2, ry + 3, 2, 3, ink);

                    // Deterministic Hollerith punch holes across columns 1..38
                    int hash = ((c * 37 + r * 17 + (blueHeader ? 5 : 11)) ^ (c * r)) & 31;
                    if (c < 38 && (hash == 0 || hash == 7 || (r == 9 && c % 4 == 0)))
                        FillRect(px, w, h, cx, ry, 5, 11, hole);
                }
            }

            return Store(key, CreateTex(key, w, h, px));
        }

        /// <summary>
        /// Typed 1970s data-center operations memo sheet sticking out of the vintage Selectric typewriter.
        /// </summary>
        public static Texture2D GetSelectricMemoTexture()
        {
            const string key = "proc_selectric_memo";
            if (Cache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            const int w = 256, h = 320;
            var px = new Color32[w * h];
            Color32 paper = new Color32(246, 243, 234, 255);
            Color32 ink = new Color32(42, 44, 48, 255);
            Color32 headerBlue = new Color32(46, 98, 148, 255);

            FillRect(px, w, h, 0, 0, w, h, paper);
            FillRect(px, w, h, 20, 276, w - 40, 3, headerBlue);
            DrawText(px, w, h, "OPERATIONS LOG", 26, 286, 8f, 12f, headerBlue);
            DrawText(px, w, h, "SHIFT 2  S-370", 26, 252, 7f, 10f, ink);

            for (int r = 0; r < 9; r++)
            {
                int ry = 220 - r * 20;
                int len = 120 + ((r * 43) % 80);
                FillRect(px, w, h, 26, ry, len, 3, ink);
            }

            return Store(key, CreateTex(key, w, h, px));
        }

        public static Texture2D GetHalonWarningSignTexture()
        {
            const string key = "proc_halon_sign";
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 512, h = 320;
            var px = new Color32[w * h];
            Color32 white = new Color32(244, 242, 236, 255);
            Color32 red = new Color32(196, 34, 28, 255);
            Color32 dark = new Color32(24, 26, 30, 255);

            FillRect(px, w, h, 0, 0, w, h, white);
            DrawBevelBorder(px, w, h, 8, 8, w - 16, h - 16, 6, red, red);
            FillRect(px, w, h, 20, 214, w - 40, 82, red);
            DrawCenteredText(px, w, h, "CAUTION", 232, 34f, 46f, white);
            DrawCenteredText(px, w, h, "HALON 1301 SYSTEM", 162, 18f, 26f, red);
            DrawCenteredText(px, w, h, "EVACUATE ROOM IMMEDIATELY", 104, 13f, 20f, dark);
            DrawCenteredText(px, w, h, "WHEN ALARM SOUNDS", 62, 13f, 20f, dark);

            return Store(key, CreateTex(key, w, h, px));
        }

        public static Texture2D GetNoSmokingSignTexture()
        {
            const string key = "proc_nosmoking_sign";
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 512, h = 320;
            var px = new Color32[w * h];
            Color32 white = new Color32(244, 242, 236, 255);
            Color32 blue = new Color32(24, 88, 152, 255);
            Color32 red = new Color32(196, 38, 32, 255);
            Color32 dark = new Color32(26, 28, 32, 255);

            FillRect(px, w, h, 0, 0, w, h, white);
            DrawBevelBorder(px, w, h, 8, 8, w - 16, h - 16, 6, blue, blue);
            FillRect(px, w, h, 20, 224, w - 40, 72, blue);
            DrawCenteredText(px, w, h, "NOTICE", 240, 28f, 38f, white);
            DrawCenteredText(px, w, h, "NO SMOKING", 160, 22f, 30f, red);
            DrawCenteredText(px, w, h, "NO FOOD OR DRINK", 108, 18f, 24f, dark);
            DrawCenteredText(px, w, h, "IN COMPUTER CENTER", 60, 15f, 20f, dark);

            return Store(key, CreateTex(key, w, h, px));
        }

        public static Texture2D GetShiftScheduleBoardTexture()
        {
            const string key = "proc_shift_board";
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 768, h = 512;
            var px = new Color32[w * h];
            Color32 board = new Color32(236, 238, 234, 255);
            Color32 grid = new Color32(178, 186, 192, 255);
            Color32 headerBg = new Color32(26, 82, 138, 255);
            Color32 white = new Color32(246, 248, 250, 255);
            Color32 markerBlk = new Color32(34, 38, 46, 255);
            Color32 markerRed = new Color32(182, 42, 36, 255);
            Color32 markerBlu = new Color32(34, 96, 168, 255);

            FillRect(px, w, h, 0, 0, w, h, board);
            FillRect(px, w, h, 0, 434, w, 78, headerBg);
            DrawCenteredText(px, w, h, "S-370 SHIFT 2 BATCH SCHEDULE", 458, 16f, 26f, white);

            for (int r = 0; r < 6; r++)
                FillRect(px, w, h, 24, 54 + r * 62, w - 48, 2, grid);
            FillRect(px, w, h, 170, 54, 2, 368, grid);
            FillRect(px, w, h, 460, 54, 2, 368, grid);

            DrawText(px, w, h, "TIME", 54, 384, 11f, 16f, markerBlu);
            DrawText(px, w, h, "JOB / STEP", 210, 384, 11f, 16f, markerBlu);
            DrawText(px, w, h, "TAPE / CLASS", 495, 384, 11f, 16f, markerBlu);

            string[,] rows =
            {
                { "0100", "SYSBKUP",  "TAPE 0100" },
                { "0230", "PAYROLL",  "CLASS A"   },
                { "0400", "SMFDUMP",  "TAPE 0101" },
                { "0530", "SORTWK1",  "DASD 0220" },
                { "0700", "RPT1403",  "PRT 000E"  }
            };
            for (int r = 0; r < 5; r++)
            {
                int ry = 322 - r * 62;
                Color32 ink = (r == 1) ? markerRed : markerBlk;
                DrawText(px, w, h, rows[r, 0], 54, ry, 12f, 18f, ink);
                DrawText(px, w, h, rows[r, 1], 210, ry, 12f, 18f, ink);
                DrawText(px, w, h, rows[r, 2], 495, ry, 12f, 18f, markerBlu);
            }

            return Store(key, CreateTex(key, w, h, px));
        }

        public static Texture2D GetHumidityChartTexture()
        {
            const string key = "proc_humidity_chart";
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 256, h = 256;
            var px = new Color32[w * h];
            Color32 paper = new Color32(244, 240, 224, 255);
            Color32 grid = new Color32(182, 188, 178, 255);
            Color32 redPen = new Color32(198, 44, 38, 255);
            Color32 bluePen = new Color32(36, 98, 182, 255);
            Color32 dark = new Color32(34, 36, 40, 255);

            FillRect(px, w, h, 0, 0, w, h, new Color32(42, 46, 52, 255));
            FillCircle(px, w, h, 128, 128, 114f, paper);

            // Concentric chart rings & radial hour lines
            for (int a = 0; a < 360; a += 3)
            {
                float rad = a * Mathf.Deg2Rad;
                foreach (float radRing in new[] { 34f, 58f, 82f, 104f })
                    FillCircle(px, w, h, 128 + Mathf.Cos(rad) * radRing, 128 + Mathf.Sin(rad) * radRing, 1.0f, grid);
                // Simulated red temp trace (~68F steady) & blue humidity trace (~45% RH)
                float rTemp = 78f + Mathf.Sin(rad * 3f) * 3.5f;
                float rHum = 54f + Mathf.Cos(rad * 4f) * 4.5f;
                FillCircle(px, w, h, 128 + Mathf.Cos(rad) * rTemp, 128 + Mathf.Sin(rad) * rTemp, 1.8f, redPen);
                FillCircle(px, w, h, 128 + Mathf.Cos(rad) * rHum, 128 + Mathf.Sin(rad) * rHum, 1.8f, bluePen);
            }
            FillCircle(px, w, h, 128, 128, 12f, dark);

            return Store(key, CreateTex(key, w, h, px));
        }

        public static Texture2D GetClockFaceTexture()
        {
            const string key = "proc_clock_face";
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 256, h = 256;
            var px = new Color32[w * h];
            Color32 face = new Color32(246, 244, 236, 255);
            Color32 ink = new Color32(22, 24, 28, 255);

            FillRect(px, w, h, 0, 0, w, h, new Color32(42, 44, 48, 255));
            FillCircle(px, w, h, 128, 128, 118f, face);

            for (int m = 0; m < 60; m++)
            {
                float ang = (90f - m * 6f) * Mathf.Deg2Rad;
                bool isHour = (m % 5 == 0);
                float r0 = isHour ? 92f : 104f;
                float r1 = 112f;
                DrawSegment(px, w, h,
                    128 + Mathf.Cos(ang) * r0, 128 + Mathf.Sin(ang) * r0,
                    128 + Mathf.Cos(ang) * r1, 128 + Mathf.Sin(ang) * r1,
                    isHour ? 3.2f : 1.2f, ink);
            }

            DrawText(px, w, h, "12", 112, 198, 10f, 16f, ink);
            DrawText(px, w, h, "3",  198, 120, 10f, 16f, ink);
            DrawText(px, w, h, "6",  122, 42,  10f, 16f, ink);
            DrawText(px, w, h, "9",  44,  120, 10f, 16f, ink);

            return Store(key, CreateTex(key, w, h, px));
        }

        public static Texture2D GetGreenbarCartonTexture()
        {
            const string key = "proc_greenbar_carton";
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 256, h = 192;
            var px = new Color32[w * h];
            Color32 kraft = new Color32(186, 152, 108, 255);
            Color32 dark = new Color32(44, 34, 24, 255);
            Color32 green = new Color32(36, 102, 58, 255);

            FillRect(px, w, h, 0, 0, w, h, kraft);
            DrawBevelBorder(px, w, h, 10, 10, w - 20, h - 20, 3, dark, dark);
            FillRect(px, w, h, 18, 134, w - 36, 32, green);
            DrawCenteredText(px, w, h, "GREENBAR FORMS", 142, 9f, 14f, new Color32(240, 244, 236, 255));
            DrawCenteredText(px, w, h, "14-7-8 X 11", 86, 11f, 16f, dark);
            DrawCenteredText(px, w, h, "2700 SHEETS", 44, 10f, 14f, dark);

            return Store(key, CreateTex(key, w, h, px));
        }

        public static Texture2D GetGreenCardCoverTexture()
        {
            const string key = "proc_green_card";
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 256, h = 384;
            var px = new Color32[w * h];
            Color32 cardGreen = new Color32(162, 212, 164, 255);
            Color32 dark = new Color32(20, 36, 24, 255);

            FillRect(px, w, h, 0, 0, w, h, cardGreen);
            DrawBevelBorder(px, w, h, 10, 10, w - 20, h - 20, 4, dark, dark);
            DrawCenteredText(px, w, h, "S-370", 312, 18f, 28f, dark);
            DrawCenteredText(px, w, h, "REFERENCE", 252, 13f, 20f, dark);
            DrawCenteredText(px, w, h, "SUMMARY", 214, 13f, 20f, dark);
            FillRect(px, w, h, 30, 188, w - 60, 4, dark);
            DrawCenteredText(px, w, h, "GX20-1850", 136, 12f, 18f, dark);
            DrawCenteredText(px, w, h, "OPERATOR", 72, 11f, 16f, dark);
            DrawCenteredText(px, w, h, "GREEN CARD", 40, 11f, 16f, dark);

            return Store(key, CreateTex(key, w, h, px));
        }

        /// <summary>
        /// Handwritten 1970s felt-tip marker sign taped to the S/370 CPU side panel:
        /// "Sysprog's do it byte by byte!"
        /// </summary>
        public static Texture2D GetSysprogSignTexture()
        {
            const string key = "proc_sysprog_sign";
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 768, h = 480;
            var px = new Color32[w * h];
            Color32 whitePaper = new Color32(246, 246, 242, 255);
            Color32 redInk = new Color32(188, 28, 28, 255);

            // Clean plain white sheet of paper with very subtle paper texture
            for (int y = 0; y < h; y++)
            {
                int ro = y * w;
                for (int x = 0; x < w; x++)
                {
                    int n = ((x * 11 + y * 23) ^ (x * y)) & 3;
                    px[ro + x] = new Color32(
                        (byte)(whitePaper.r - n),
                        (byte)(whitePaper.g - n),
                        (byte)(whitePaper.b - n), 255);
                }
            }

            // Crisp, readable red felt-tip handwriting with generous spacing & margins
            DrawCenteredText(px, w, h, "SYSPROGS", 326, 26f, 44f, redInk);
            DrawCenteredText(px, w, h, "DO IT", 214, 24f, 40f, redInk);
            DrawCenteredText(px, w, h, "BYTE BY BYTE!", 100, 24f, 42f, redInk);
            DrawSegment(px, w, h, 118, 82, 650, 86, 3.6f, redInk);

            return Store(key, CreateTex(key, w, h, px));
        }

        /// <summary>
        /// Classic 20-wedge bristle dartboard with a small paper cutout of the 7-box
        /// "digital" logo taped across the bullseye.
        /// </summary>
        public static Texture2D GetDartboardTexture()
        {
            const string key = "proc_dartboard";
            if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;

            const int w = 512, h = 512;
            var px = new Color32[w * h];
            Color32 black = new Color32(20, 22, 24, 255);
            Color32 cream = new Color32(232, 222, 194, 255);
            Color32 red = new Color32(194, 38, 32, 255);
            Color32 green = new Color32(34, 132, 62, 255);
            Color32 wire = new Color32(188, 192, 198, 255);

            float cx = w * 0.5f, cy = h * 0.5f;
            for (int y = 0; y < h; y++)
            {
                int ro = y * w;
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > 248f) { px[ro + x] = black; continue; }
                    if (r > 202f) { px[ro + x] = black; continue; } // outer number ring

                    float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg + 189f;
                    int wedge = ((int)(ang / 18f)) % 20;
                    bool even = (wedge % 2 == 0);

                    Color32 c;
                    if (r < 12f) c = red;
                    else if (r < 28f) c = green;
                    else if (r > 186f || (r > 110f && r < 126f)) c = even ? red : green;
                    else c = even ? black : cream;

                    // Subtle metallic spider wire lines
                    float wedgeMod = Mathf.Abs(((ang % 18f) + 18f) % 18f);
                    if (r > 28f && (wedgeMod < 0.7f || Mathf.Abs(r - 110f) < 1.3f || Mathf.Abs(r - 126f) < 1.3f || Mathf.Abs(r - 186f) < 1.3f || Mathf.Abs(r - 202f) < 1.5f))
                        c = wire;

                    px[ro + x] = c;
                }
            }

            // Paper cutout taped casually at a crooked angle (-9.5 deg) across the bullseye:
            // authentic 7-box black & white lowercase "digital" logo + masking tape strips
            const int sw = 264, sh = 76;
            var stamp = new Color32[sw * sh]; // alpha 0 = transparent

            Color32 paper = new Color32(246, 245, 240, 255);
            Color32 paperBorder = new Color32(160, 156, 148, 255);
            Color32 decBlack = new Color32(10, 10, 12, 255);
            Color32 white = new Color32(250, 250, 250, 255);
            Color32 tape = new Color32(224, 212, 178, 215);

            // White paper card centered in stamp
            FillRect(stamp, sw, sh, 20, 6, 224, 64, paper);
            DrawBevelBorder(stamp, sw, sh, 20, 6, 224, 64, 2, paperBorder, paperBorder);

            // 7 tall black rectangular tiles with thin white gaps and bold lowercase white sans-serif "d i g i t a l"
            const int boxW = 25;
            const int boxH = 48;
            const int gap = 4;
            const int startX = 32;
            const int boxY = 14;
            char[] decLetters = { 'd', 'i', 'g', 'i', 't', 'a', 'l' };
            for (int i = 0; i < 7; i++)
            {
                int bx = startX + i * (boxW + gap);
                FillRect(stamp, sw, sh, bx, boxY, boxW, boxH, decBlack);
                DrawDecLowercaseGlyph(stamp, sw, sh, decLetters[i], bx, boxY, boxW, boxH, white, decBlack);
            }

            // Masking tape strips holding left & right edges of the paper cutout onto the dartboard
            FillRect(stamp, sw, sh, 2, 28, 26, 20, tape);
            FillRect(stamp, sw, sh, 236, 28, 26, 20, tape);

            // Composite stamp rotated at a casual -9.5 degree tilt across the bullseye (256, 256)
            float tiltRad = -9.5f * Mathf.Deg2Rad;
            float cosT = Mathf.Cos(tiltRad);
            float sinT = Mathf.Sin(tiltRad);
            float scx = sw * 0.5f, scy = sh * 0.5f;

            for (int y = 175; y < 340; y++)
            {
                int dstRow = y * w;
                float dy = y - cy;
                for (int x = 110; x < 405; x++)
                {
                    float dx = x - cx;
                    float u = dx * cosT + dy * sinT + scx;
                    float v = -dx * sinT + dy * cosT + scy;
                    int ix = Mathf.RoundToInt(u);
                    int iy = Mathf.RoundToInt(v);
                    if (ix < 0 || ix >= sw || iy < 0 || iy >= sh)
                        continue;

                    Color32 src = stamp[iy * sw + ix];
                    if (src.a == 0)
                        continue;

                    if (src.a == 255)
                    {
                        px[dstRow + x] = src;
                    }
                    else
                    {
                        float a = src.a / 255f;
                        px[dstRow + x] = Color32.Lerp(px[dstRow + x], src, a);
                    }
                }
            }

            return Store(key, CreateTex(key, w, h, px));
        }

        private static void DrawDecLowercaseGlyph(Color32[] px, int w, int h, char ch, int bx, int by, int bw, int bh, Color32 fg, Color32 bg)
        {
            // Baseline inside the tall 25x48 black tile (y grows upward in Unity Texture2D)
            int baseY = by + 11;
            int stroke = 4;

            switch (ch)
            {
                case 'd':
                    // Bowl on left + tall stem on right
                    FillCircle(px, w, h, bx + 11f, baseY + 10f, 8.5f, fg);
                    FillCircle(px, w, h, bx + 11.5f, baseY + 10f, 4.4f, bg);
                    FillRect(px, w, h, bx + 16, baseY + 1, stroke, 28, fg);
                    break;

                case 'i':
                    // Square dot + bold vertical stem
                    FillRect(px, w, h, bx + 10, baseY + 23, stroke + 1, 5, fg);
                    FillRect(px, w, h, bx + 10, baseY + 1, stroke + 1, 18, fg);
                    break;

                case 'g':
                    // Upper bowl + right stem + curved descender tail
                    FillCircle(px, w, h, bx + 11f, baseY + 11f, 8.2f, fg);
                    FillCircle(px, w, h, bx + 11.5f, baseY + 11f, 4.2f, bg);
                    FillRect(px, w, h, bx + 16, baseY - 2, stroke, 21, fg);
                    // Lower descender curve
                    FillCircle(px, w, h, bx + 12f, baseY - 1f, 7.6f, fg);
                    FillCircle(px, w, h, bx + 12f, baseY + 0.5f, 3.8f, bg);
                    FillRect(px, w, h, bx + 3, baseY - 1, 13, 6, bg);
                    // Re-draw upper bowl bottom cleanly
                    FillCircle(px, w, h, bx + 11f, baseY + 11f, 8.2f, fg);
                    FillCircle(px, w, h, bx + 11.5f, baseY + 11f, 4.2f, bg);
                    FillRect(px, w, h, bx + 16, baseY - 2, stroke, 21, fg);
                    break;

                case 't':
                    // Vertical stem + horizontal crossbar + right-curving foot
                    FillRect(px, w, h, bx + 10, baseY + 3, stroke, 24, fg);
                    FillRect(px, w, h, bx + 5, baseY + 17, 15, stroke, fg);
                    FillRect(px, w, h, bx + 11, baseY + 1, 9, stroke, fg);
                    break;

                case 'a':
                    // Classic two-story Helvetica lowercase 'a'
                    // Top arch
                    FillCircle(px, w, h, bx + 12.5f, baseY + 12.5f, 7.6f, fg);
                    FillCircle(px, w, h, bx + 12f, baseY + 12.5f, 3.8f, bg);
                    FillRect(px, w, h, bx + 3, baseY + 3, 14, 10, bg);
                    // Right vertical stem
                    FillRect(px, w, h, bx + 16, baseY + 1, stroke, 15, fg);
                    // Lower counter loop
                    FillCircle(px, w, h, bx + 11f, baseY + 6.5f, 6.2f, fg);
                    FillCircle(px, w, h, bx + 11.5f, baseY + 6.5f, 2.7f, bg);
                    FillRect(px, w, h, bx + 16, baseY + 1, stroke, 15, fg);
                    break;

                case 'l':
                    // Tall bold vertical stem
                    FillRect(px, w, h, bx + 10, baseY + 1, stroke + 1, 28, fg);
                    break;
            }
        }

        private static float EvaluateRetroPinupDensity(float u, float v)
        {
            // Subtle vintage oval studio vignette border
            float ovalDist = Mathf.Sqrt((u / 0.88f) * (u / 0.88f) + ((v - 0.50f) / 0.47f) * ((v - 0.50f) / 0.47f));
            float frameBg = (ovalDist > 0.94f && ovalDist < 1.01f) ? 0.34f : 0f;

            // Classic retro glamour pose (head slightly tilted, voluminous 70s waved hair,
            // graceful one-piece swimsuit/evening-gown silhouette, left arm raised behind head, right hand on hip)
            float d = 0f;

            // Voluminous 1970s waved hair halo behind & framing head
            float hair = SoftEllipse(u - 0.03f, v - 0.82f, 0.24f, 0.135f)
                       + SoftEllipse(u - 0.14f, v - 0.74f, 0.14f, 0.11f) * 0.85f
                       + SoftEllipse(u + 0.12f, v - 0.75f, 0.12f, 0.10f) * 0.80f;
            if (hair > 0.25f)
            {
                float wave = 0.75f + 0.25f * Mathf.Sin(v * 68f + u * 18f);
                d = Mathf.Max(d, Mathf.Clamp01(hair) * 0.92f * wave);
            }

            // Face & neck (lighter highlight tone inside hair frame)
            float face = SoftEllipse(u + 0.01f, v - 0.81f, 0.115f, 0.082f);
            float neck = SoftEllipse(u + 0.01f, v - 0.725f, 0.048f, 0.045f);
            if (face > 0.35f)
            {
                // Expressive retro eyes & smile hints in darker overstrike
                float eyeL = SoftEllipse(u + 0.045f, v - 0.822f, 0.022f, 0.010f);
                float eyeR = SoftEllipse(u - 0.028f, v - 0.822f, 0.022f, 0.010f);
                float lips = SoftEllipse(u + 0.010f, v - 0.772f, 0.032f, 0.010f);
                float faceShade = 0.26f + 0.18f * Mathf.Clamp01((u + 0.05f) * 2.5f);
                d = Mathf.Max(faceShade, Mathf.Max(eyeL, Mathf.Max(eyeR, lips)) * 0.95f);
            }
            else if (neck > 0.35f)
            {
                d = Mathf.Max(d, 0.34f);
            }

            // Raised left arm posed gracefully behind head
            float armL1 = SoftSegment(u, v, -0.14f, 0.67f, -0.34f, 0.78f, 0.045f);
            float armL2 = SoftSegment(u, v, -0.34f, 0.78f, -0.14f, 0.88f, 0.040f);
            // Right arm gracefully posed on hip
            float armR1 = SoftSegment(u, v, 0.14f, 0.67f, 0.32f, 0.56f, 0.044f);
            float armR2 = SoftSegment(u, v, 0.32f, 0.56f, 0.16f, 0.44f, 0.038f);
            float arms = Mathf.Max(Mathf.Max(armL1, armL2), Mathf.Max(armR1, armR2));
            if (arms > 0.30f)
                d = Mathf.Max(d, 0.40f + 0.20f * arms);

            // Classic retro hourglass one-piece swimsuit / cocktail bodice (dark high-contrast overstrike!)
            float shoulders = SoftEllipse(u, v - 0.665f, 0.18f, 0.055f);
            float bust = SoftEllipse(u - 0.02f, v - 0.605f, 0.175f, 0.068f);
            float waist = SoftEllipse(u - 0.01f, v - 0.515f, 0.112f, 0.068f);
            float hips = SoftEllipse(u + 0.01f, v - 0.405f, 0.205f, 0.095f);
            float bodice = Mathf.Max(Mathf.Max(bust, waist), hips);

            if (shoulders > 0.35f && bodice < 0.45f)
                d = Mathf.Max(d, 0.36f);

            if (bodice > 0.35f)
            {
                // High-contrast dark retro one-piece with subtle directional shading highlight
                float shade = 0.78f + 0.22f * Mathf.Clamp01(0.5f - u * 1.4f);
                d = Mathf.Max(d, shade);
            }

            // Classic posed legs + vintage high-heel pumps
            float legL1 = SoftSegment(u, v, -0.07f, 0.35f, -0.11f, 0.19f, 0.064f);
            float legL2 = SoftSegment(u, v, -0.11f, 0.19f, -0.08f, 0.05f, 0.045f);
            float legR1 = SoftSegment(u, v,  0.08f, 0.35f,  0.14f, 0.20f, 0.062f);
            float legR2 = SoftSegment(u, v,  0.14f, 0.20f,  0.07f, 0.06f, 0.043f);
            float legs = Mathf.Max(Mathf.Max(legL1, legL2), Mathf.Max(legR1, legR2));
            if (legs > 0.30f)
                d = Mathf.Max(d, 0.32f + 0.28f * Mathf.Clamp01(0.5f - u * 1.6f));

            float shoeL = SoftEllipse(u + 0.08f, v - 0.045f, 0.055f, 0.022f);
            float shoeR = SoftEllipse(u - 0.08f, v - 0.052f, 0.055f, 0.022f);
            if (Mathf.Max(shoeL, shoeR) > 0.35f)
                d = Mathf.Max(d, 0.92f);

            // Subtle retro sparkle stars in the studio corners
            float star1 = SoftEllipse(u + 0.62f, v - 0.80f, 0.030f, 0.018f) + SoftEllipse(u + 0.62f, v - 0.80f, 0.014f, 0.036f);
            float star2 = SoftEllipse(u - 0.64f, v - 0.72f, 0.028f, 0.016f) + SoftEllipse(u - 0.64f, v - 0.72f, 0.012f, 0.032f);
            if (Mathf.Max(star1, star2) > 0.45f)
                d = Mathf.Max(d, 0.65f);

            return Mathf.Clamp01(Mathf.Max(d, frameBg));
        }

        private static float SoftEllipse(float dx, float dy, float rx, float ry)
        {
            float q = (dx * dx) / (rx * rx) + (dy * dy) / (ry * ry);
            return Mathf.Clamp01(1.15f - q);
        }

        private static float SoftSegment(float px, float py, float ax, float ay, float bx, float by, float r)
        {
            float vx = bx - ax, vy = by - ay;
            float lenSq = vx * vx + vy * vy;
            float t = lenSq > 1e-5f ? Mathf.Clamp01(((px - ax) * vx + (py - ay) * vy) / lenSq) : 0f;
            float dx = px - (ax + vx * t);
            float dy = py - (ay + vy * t);
            float dist = Mathf.Sqrt(dx * dx + dy * dy);
            return Mathf.Clamp01((r * 1.15f - dist) / (r * 0.45f));
        }

        private static void DrawAsciiHalftoneCell(
            Color32[] px, int w, int h, int x0, int y0, int cw, int ch,
            float density, int variant, Color32 dark, Color32 mid, Color32 light)
        {
            int cx = x0 + cw / 2;
            int cy = y0 + ch / 2;

            if (density < 0.26f)
            {
                // '.' or ':'
                FillRect(px, w, h, cx, y0 + 2, 2, 2, light);
                if (density > 0.18f) FillRect(px, w, h, cx, y0 + 6, 2, 2, light);
            }
            else if (density < 0.46f)
            {
                // '-' or '=' or '+'
                FillRect(px, w, h, x0 + 2, cy, cw - 4, 1, mid);
                if (density > 0.36f) FillRect(px, w, h, x0 + 2, cy - 2, cw - 4, 1, mid);
                if (variant == 0) FillRect(px, w, h, cx, y0 + 2, 1, ch - 4, mid);
            }
            else if (density < 0.68f)
            {
                // '*' or 'X' or '%'
                DrawSegment(px, w, h, x0 + 2, y0 + 2, x0 + cw - 3, y0 + ch - 3, 0.8f, dark);
                DrawSegment(px, w, h, x0 + 2, y0 + ch - 3, x0 + cw - 3, y0 + 2, 0.8f, dark);
                FillRect(px, w, h, x0 + 1, cy, cw - 2, 1, mid);
            }
            else if (density < 0.84f)
            {
                // '#' heavy grid
                FillRect(px, w, h, x0 + 2, y0 + 1, 2, ch - 2, dark);
                FillRect(px, w, h, x0 + cw - 4, y0 + 1, 2, ch - 2, dark);
                FillRect(px, w, h, x0 + 1, y0 + 3, cw - 2, 2, dark);
                FillRect(px, w, h, x0 + 1, y0 + ch - 5, cw - 2, 2, dark);
            }
            else
            {
                // '@' / overstruck 'M'+'W'+'#' maximum 1403 ribbon overstrike density
                FillRect(px, w, h, x0 + 1, y0 + 1, cw - 2, ch - 2, dark);
                FillRect(px, w, h, cx, cy, 2, 2, mid);
            }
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

        public static Texture2D Get3540DisketteDiagramTexture()
        {
            const string key = "proc_3540_diagram";
            if (Cache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            const int w = 128, h = 128;
            var px = new Color32[w * h];
            Color32 bg = new Color32(198, 200, 196, 255);
            Color32 ink = new Color32(28, 30, 34, 255);
            FillRect(px, w, h, 0, 0, w, h, bg);

            // Outer 8-inch diskette jacket outline
            FillRect(px, w, h, 24, 16, 80, 96, ink);
            FillRect(px, w, h, 28, 20, 72, 88, bg);

            // Upper rectangular index/label band
            FillRect(px, w, h, 34, 88, 60, 14, ink);
            FillRect(px, w, h, 42, 92, 18, 6, bg);

            // Center spindle hub ring
            int cx = 64, cy = 62;
            for (int y = 44; y <= 80; y++)
            {
                for (int x = 46; x <= 82; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (d >= 10f && d <= 14.5f)
                        px[y * w + x] = ink;
                }
            }

            // Lower vertical read/write head oval slot
            FillRect(px, w, h, 60, 24, 8, 22, ink);

            return Store(key, CreateTex(key, w, h, px));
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
