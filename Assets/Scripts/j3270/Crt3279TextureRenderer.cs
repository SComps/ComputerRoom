// Part of the j3270 C#/.NET port for ComputerRoom (derived from haus.nightmare.j3270 / lib3270j).
// Released into the public domain under the Unlicense (see LICENSE).

using System;
using ComputerRoom.Core;
using UnityEngine;

namespace j3270
{
    /// <summary>
    /// Renders a 24x80 ScreenBuffer3270 onto a crisp 640x400 IBM 3279 7-color CRT Texture2D
    /// using a built-in 5x7 monochrome bitmap font (zero external font dependencies).
    /// </summary>
    public sealed class Crt3279TextureRenderer : IDisposable
    {
        private const int CellW = 8;
        private const int CellH = 15;
        private const int TotalRows = 25; // 24 screen rows + 1 OIA status line
        private const int Cols = 80;
        private const int TexW = Cols * CellW;     // 640
        private const int TexH = TotalRows * CellH; // 375

        public Texture2D Texture { get; private set; }
        private readonly Color32[] _pixels = new Color32[TexW * TexH];
        private static readonly Color32 BgColor = new Color32(6, 10, 8, 255);
        private static readonly Color32 OiaBarColor = new Color32(28, 70, 120, 255);

        public Crt3279TextureRenderer()
        {
            Texture = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
        }

        public void Render(J3270Session session, bool cursorVisible)
        {
            if (session == null || Texture == null)
                return;

            // Clear background
            for (int i = 0; i < _pixels.Length; i++)
                _pixels[i] = BgColor;

            var cells = session.Screen.SnapshotCells(out int cursorPos, out bool locked);
            byte activeFa = 0;
            byte activeFg = 0;

            for (int r = 0; r < 24; r++)
            {
                for (int c = 0; c < 80; c++)
                {
                    int idx = r * 80 + c;
                    var cell = cells[idx];

                    if (cell.IsFieldStart)
                    {
                        activeFa = cell.FieldAttribute;
                        activeFg = cell.ForegroundColor;
                        continue;
                    }

                    bool isNonDisplay = DS3270Constants.FaIsZero(activeFa);
                    char ascii = ' ';
                    if (!isNonDisplay && cell.EbcdicChar != 0x00)
                    {
                        var s = EbcdicConverter.EbcdicToAscii(new[] { cell.EbcdicChar });
                        if (s.Length > 0) ascii = s[0];
                    }

                    byte fgCode = cell.ForegroundColor != 0 ? cell.ForegroundColor : activeFg;
                    Color32 fg = Resolve3279Color(fgCode, activeFa);
                    bool isCursor = cursorVisible && idx == cursorPos;

                    if (isCursor)
                        FillRect(c * CellW, r * CellH, CellW, CellH - 1, fg);

                    if (ascii > ' ' && ascii <= '~')
                        DrawGlyph(ascii, c * CellW + 1, r * CellH + 3, isCursor ? BgColor : fg);
                }
            }

            // OIA status line separator (row 24)
            FillRect(0, 24 * CellH, TexW, 1, OiaBarColor);
            int curRow = (cursorPos / 80) + 1;
            int curCol = (cursorPos % 80) + 1;
            string lockStr = locked ? "X SYSTEM" : "READY   ";
            string modeStr = session.IsTn3270E ? "TN3270E" : "TN3270 ";
            string status = $" 4A  IBM-3279-2-E  {modeStr}  {lockStr}  {session.ConnectedHost}:{session.ConnectedPort}   {curRow:00}/{curCol:00}";
            DrawString(status, 0, 24 * CellH + 4, new Color32(100, 210, 255, 255));

            Texture.SetPixels32(_pixels);
            Texture.Apply(false, false);
        }

        /// <summary>
        /// Renders plain text (such as live Hercules 0009 syslog output) onto the 24x80 CRT texture
        /// in classic green-on-black phosphor with a cyan status line on row 25.
        /// </summary>
        public void RenderPlainText(string bodyText, string statusFooter)
        {
            if (Texture == null)
                return;

            for (int i = 0; i < _pixels.Length; i++)
                _pixels[i] = BgColor;

            var green = new Color32(82, 245, 118, 255);
            var amber = new Color32(255, 210, 72, 255);
            var cyan = new Color32(100, 210, 255, 255);

            var rawLines = string.IsNullOrEmpty(bodyText)
                ? new[] { "Waiting for Hercules console syslog..." }
                : bodyText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);

            // Show the most recent 24 lines, wrapped/truncated to 80 cols
            int start = Math.Max(0, rawLines.Length - 24);
            int row = 0;
            for (int i = start; i < rawLines.Length && row < 24; i++, row++)
            {
                string line = rawLines[i] ?? "";
                if (line.Length > 80) line = line.Substring(0, 80);
                Color32 lineColor = line.StartsWith("HHC016") || line.StartsWith("/") ? amber : green;
                DrawString(line, 0, row * CellH + 3, lineColor);
            }

            FillRect(0, 24 * CellH, TexW, 1, OiaBarColor);
            DrawString(statusFooter ?? " HERCULES 0009 SYSCONS", 0, 24 * CellH + 4, cyan);

            Texture.SetPixels32(_pixels);
            Texture.Apply(false, false);
        }

        private static Color32 Resolve3279Color(byte colorCode, byte fa)
        {
            switch (colorCode)
            {
                case DS3270Constants.COLOR_BLUE: return new Color32(95, 165, 255, 255);
                case DS3270Constants.COLOR_RED: return new Color32(255, 92, 92, 255);
                case DS3270Constants.COLOR_PINK: return new Color32(255, 128, 225, 255);
                case DS3270Constants.COLOR_GREEN: return new Color32(82, 245, 118, 255);
                case DS3270Constants.COLOR_TURQUOISE: return new Color32(72, 235, 245, 255);
                case DS3270Constants.COLOR_YELLOW: return new Color32(255, 238, 88, 255);
                case DS3270Constants.COLOR_WHITE: return new Color32(242, 248, 255, 255);
            }

            // Classic IBM 3279 4-color base mapping from field attribute
            bool prot = DS3270Constants.FaIsProtected(fa);
            bool high = DS3270Constants.FaIsHigh(fa);
            if (prot && high) return new Color32(242, 248, 255, 255); // White
            if (prot) return new Color32(95, 175, 255, 255);          // Blue
            if (high) return new Color32(255, 92, 92, 255);           // Red
            return new Color32(82, 245, 118, 255);                    // Green
        }

        private void DrawString(string text, int startX, int startY, Color32 color)
        {
            int x = startX;
            foreach (char ch in text)
            {
                if (x + CellW > TexW) break;
                if (ch > ' ' && ch <= '~')
                    DrawGlyph(ch, x, startY, color);
                x += CellW;
            }
        }

        private void FillRect(int x, int yTop, int w, int h, Color32 color)
        {
            for (int dy = 0; dy < h; dy++)
            {
                int py = TexH - 1 - (yTop + dy);
                if (py < 0 || py >= TexH) continue;
                int rowOff = py * TexW;
                for (int dx = 0; dx < w; dx++)
                {
                    int px = x + dx;
                    if (px >= 0 && px < TexW)
                        _pixels[rowOff + px] = color;
                }
            }
        }

        private void DrawGlyph(char ch, int x, int yTop, Color32 color)
        {
            int idx = ch - 32;
            if (idx < 0 || idx >= Font5x7.Length)
                return;

            byte[] cols = Font5x7[idx];
            for (int cx = 0; cx < 5; cx++)
            {
                byte bits = cols[cx];
                for (int cy = 0; cy < 7; cy++)
                {
                    if ((bits & (1 << cy)) == 0)
                        continue;
                    int px = x + cx;
                    int py = TexH - 1 - (yTop + cy);
                    if (px >= 0 && px < TexW && py >= 0 && py < TexH)
                        _pixels[py * TexW + px] = color;
                }
            }
        }

        public void Dispose()
        {
            if (Texture != null)
            {
                UnityEngine.Object.Destroy(Texture);
                Texture = null;
            }
        }

        /// <summary>
        /// Returns the 5x7 column-major glyph bitmap (LSB = top row) for a printable ASCII char, or null.
        /// Shared with other in-world text (e.g. Dymo cabinet labels) so everything uses one font.
        /// </summary>
        public static byte[] GetGlyphColumns(char ch)
        {
            int idx = ch - 32;
            return idx >= 0 && idx < Font5x7.Length ? Font5x7[idx] : null;
        }

        // Compact 5x7 ASCII bitmap font (chars 32..126, column-major LSB=top)
        private static readonly byte[][] Font5x7 =
        {
            new byte[]{0x00,0x00,0x00,0x00,0x00}, // ' '
            new byte[]{0x00,0x00,0x5F,0x00,0x00}, // '!'
            new byte[]{0x00,0x07,0x00,0x07,0x00}, // '"'
            new byte[]{0x14,0x7F,0x14,0x7F,0x14}, // '#'
            new byte[]{0x24,0x2A,0x7F,0x2A,0x12}, // '$'
            new byte[]{0x23,0x13,0x08,0x64,0x62}, // '%'
            new byte[]{0x36,0x49,0x55,0x22,0x50}, // '&'
            new byte[]{0x00,0x05,0x03,0x00,0x00}, // '''
            new byte[]{0x00,0x1C,0x22,0x41,0x00}, // '('
            new byte[]{0x00,0x41,0x22,0x1C,0x00}, // ')'
            new byte[]{0x14,0x08,0x3E,0x08,0x14}, // '*'
            new byte[]{0x08,0x08,0x3E,0x08,0x08}, // '+'
            new byte[]{0x00,0x50,0x30,0x00,0x00}, // ','
            new byte[]{0x08,0x08,0x08,0x08,0x08}, // '-'
            new byte[]{0x00,0x60,0x60,0x00,0x00}, // '.'
            new byte[]{0x20,0x10,0x08,0x04,0x02}, // '/'
            new byte[]{0x3E,0x51,0x49,0x45,0x3E}, // '0'
            new byte[]{0x00,0x42,0x7F,0x40,0x00}, // '1'
            new byte[]{0x42,0x61,0x51,0x49,0x46}, // '2'
            new byte[]{0x21,0x41,0x45,0x4B,0x31}, // '3'
            new byte[]{0x18,0x14,0x12,0x7F,0x10}, // '4'
            new byte[]{0x27,0x45,0x45,0x45,0x39}, // '5'
            new byte[]{0x3C,0x4A,0x49,0x49,0x30}, // '6'
            new byte[]{0x01,0x71,0x09,0x05,0x03}, // '7'
            new byte[]{0x36,0x49,0x49,0x49,0x36}, // '8'
            new byte[]{0x06,0x49,0x49,0x29,0x1E}, // '9'
            new byte[]{0x00,0x36,0x36,0x00,0x00}, // ':'
            new byte[]{0x00,0x56,0x36,0x00,0x00}, // ';'
            new byte[]{0x08,0x14,0x22,0x41,0x00}, // '<'
            new byte[]{0x14,0x14,0x14,0x14,0x14}, // '='
            new byte[]{0x00,0x41,0x22,0x14,0x08}, // '>'
            new byte[]{0x02,0x01,0x51,0x09,0x06}, // '?'
            new byte[]{0x32,0x49,0x79,0x41,0x3E}, // '@'
            new byte[]{0x7E,0x11,0x11,0x11,0x7E}, // 'A'
            new byte[]{0x7F,0x49,0x49,0x49,0x36}, // 'B'
            new byte[]{0x3E,0x41,0x41,0x41,0x22}, // 'C'
            new byte[]{0x7F,0x41,0x41,0x22,0x1C}, // 'D'
            new byte[]{0x7F,0x49,0x49,0x49,0x41}, // 'E'
            new byte[]{0x7F,0x09,0x09,0x09,0x01}, // 'F'
            new byte[]{0x3E,0x41,0x49,0x49,0x7A}, // 'G'
            new byte[]{0x7F,0x08,0x08,0x08,0x7F}, // 'H'
            new byte[]{0x00,0x41,0x7F,0x41,0x00}, // 'I'
            new byte[]{0x20,0x40,0x41,0x3F,0x01}, // 'J'
            new byte[]{0x7F,0x08,0x14,0x22,0x41}, // 'K'
            new byte[]{0x7F,0x40,0x40,0x40,0x40}, // 'L'
            new byte[]{0x7F,0x02,0x0C,0x02,0x7F}, // 'M'
            new byte[]{0x7F,0x04,0x08,0x10,0x7F}, // 'N'
            new byte[]{0x3E,0x41,0x41,0x41,0x3E}, // 'O'
            new byte[]{0x7F,0x09,0x09,0x09,0x06}, // 'P'
            new byte[]{0x3E,0x41,0x51,0x21,0x5E}, // 'Q'
            new byte[]{0x7F,0x09,0x19,0x29,0x46}, // 'R'
            new byte[]{0x46,0x49,0x49,0x49,0x31}, // 'S'
            new byte[]{0x01,0x01,0x7F,0x01,0x01}, // 'T'
            new byte[]{0x3F,0x40,0x40,0x40,0x3F}, // 'U'
            new byte[]{0x1F,0x20,0x40,0x20,0x1F}, // 'V'
            new byte[]{0x3F,0x40,0x38,0x40,0x3F}, // 'W'
            new byte[]{0x63,0x14,0x08,0x14,0x63}, // 'X'
            new byte[]{0x07,0x08,0x70,0x08,0x07}, // 'Y'
            new byte[]{0x61,0x51,0x49,0x45,0x43}, // 'Z'
            new byte[]{0x00,0x7F,0x41,0x41,0x00}, // '['
            new byte[]{0x02,0x04,0x08,0x10,0x20}, // '\'
            new byte[]{0x00,0x41,0x41,0x7F,0x00}, // ']'
            new byte[]{0x04,0x02,0x01,0x02,0x04}, // '^'
            new byte[]{0x40,0x40,0x40,0x40,0x40}, // '_'
            new byte[]{0x00,0x01,0x02,0x04,0x00}, // '`'
            new byte[]{0x20,0x54,0x54,0x54,0x78}, // 'a'
            new byte[]{0x7F,0x48,0x44,0x44,0x38}, // 'b'
            new byte[]{0x38,0x44,0x44,0x44,0x20}, // 'c'
            new byte[]{0x38,0x44,0x44,0x48,0x7F}, // 'd'
            new byte[]{0x38,0x54,0x54,0x54,0x18}, // 'e'
            new byte[]{0x08,0x7E,0x09,0x01,0x02}, // 'f'
            new byte[]{0x0C,0x52,0x52,0x52,0x3E}, // 'g'
            new byte[]{0x7F,0x08,0x04,0x04,0x78}, // 'h'
            new byte[]{0x00,0x44,0x7D,0x40,0x00}, // 'i'
            new byte[]{0x20,0x40,0x44,0x3D,0x00}, // 'j'
            new byte[]{0x7F,0x10,0x28,0x44,0x00}, // 'k'
            new byte[]{0x00,0x41,0x7F,0x40,0x00}, // 'l'
            new byte[]{0x7C,0x04,0x18,0x04,0x78}, // 'm'
            new byte[]{0x7C,0x08,0x04,0x04,0x78}, // 'n'
            new byte[]{0x38,0x44,0x44,0x44,0x38}, // 'o'
            new byte[]{0x7C,0x14,0x14,0x14,0x08}, // 'p'
            new byte[]{0x08,0x14,0x14,0x18,0x7C}, // 'q'
            new byte[]{0x7C,0x08,0x04,0x04,0x08}, // 'r'
            new byte[]{0x48,0x54,0x54,0x54,0x20}, // 's'
            new byte[]{0x04,0x3F,0x44,0x40,0x20}, // 't'
            new byte[]{0x3C,0x40,0x40,0x20,0x7C}, // 'u'
            new byte[]{0x1C,0x20,0x40,0x20,0x1C}, // 'v'
            new byte[]{0x3C,0x40,0x30,0x40,0x3C}, // 'w'
            new byte[]{0x44,0x28,0x10,0x28,0x44}, // 'x'
            new byte[]{0x0C,0x50,0x50,0x50,0x3C}, // 'y'
            new byte[]{0x44,0x64,0x54,0x4C,0x44}, // 'z'
            new byte[]{0x00,0x08,0x36,0x41,0x00}, // '{'
            new byte[]{0x00,0x00,0x7F,0x00,0x00}, // '|'
            new byte[]{0x00,0x41,0x36,0x08,0x00}, // '}'
            new byte[]{0x10,0x08,0x08,0x10,0x08}  // '~'
        };
    }
}
