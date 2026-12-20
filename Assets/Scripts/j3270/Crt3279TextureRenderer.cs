// Part of the j3270 C#/.NET port for ComputerRoom (derived from haus.nightmare.j3270 / lib3270j).
// Released into the public domain under the Unlicense (see LICENSE).

using System;
using System.Collections.Generic;
using System.Text;
using ComputerRoom.Core;
using UnityEngine;

namespace j3270
{
    /// <summary>
    /// Renders an IBM 3279 / 3179G ScreenBuffer3270 onto a high-DPI (18x32 cell, 9:16 ratio)
    /// CRT Texture2D using the authentic IBM 3270 TrueType font ("IBM 3270" / 3270-Medium.ttf),
    /// supporting 16 host colors, extended highlighting (Reverse, Underline, Blink, Intensify),
    /// field outlining, and Graphic Escape (GE / APL) box-drawing.
    /// </summary>
    public sealed class Crt3279TextureRenderer : IDisposable
    {
        public const int CellW = 18;
        public const int CellH = 32;
        private const int FontPixelSize = 28;
        private const int BaselineRow = 24;

        public Texture2D Texture { get; private set; }

        private int _screenRows;
        private int _screenCols;
        private int _texW;
        private int _texH;
        private Color32[] _pixels;
        private Cell3270[] _cellSnapshot;
        private readonly Color32[] _cursorPatchOn = new Color32[CellW * CellH];
        private readonly Color32[] _cursorPatchOff = new Color32[CellW * CellH];
        private bool _fastBlinkReady;
        private bool _hasAnyBlinkingCell;
        private int _fastCursorTexX;
        private int _fastCursorTexY;
        private string _cachedModelStr = "IBM-3279 (24x80)";
        private readonly StringBuilder _oiaSb = new StringBuilder(128);
        private string _lastPlainTextRef;
        private string[] _cachedPlainTextLines;
        private static readonly string[] PlainTextSeparators = { "\r\n", "\n" };
        private static readonly string[] WaitingPlainTextLines = { "Waiting for Hercules console syslog..." };

        private static readonly Color32 BgColor = new Color32(6, 10, 8, 255);
        private static readonly Color32 OiaBarColor = new Color32(28, 75, 130, 255);
        private static readonly Color32 CursorBlockAlpha = new Color32(235, 245, 255, 200);

        private static bool _glyphsBaked;
        private static readonly Dictionary<char, byte[]> _bakedGlyphs = new Dictionary<char, byte[]>(256);

        public Crt3279TextureRenderer()
        {
            EnsureDimensions(24, 80);
        }

        private void EnsureDimensions(int rows, int cols)
        {
            rows = Math.Max(24, rows);
            cols = Math.Max(80, cols);
            if (Texture != null && _screenRows == rows && _screenCols == cols)
                return;

            if (Texture != null)
                UnityEngine.Object.Destroy(Texture);

            _screenRows = rows;
            _screenCols = cols;
            _cachedModelStr = $"IBM-3279 ({rows}x{cols})";
            _texW = cols * CellW;
            _texH = (rows + 1) * CellH; // +1 row for OIA status line
            _pixels = new Color32[_texW * _texH];

            Texture = new Texture2D(_texW, _texH, TextureFormat.RGBA32, true)
            {
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8,
                wrapMode = TextureWrapMode.Clamp
            };
        }

        public void Render(J3270Session session, bool cursorVisible, bool updateMipmaps = true)
        {
            if (session == null)
                return;

            EnsureFontBaked();

            // Capture cells and (rows, cols) atomically under the screen lock so a concurrent
            // EW/EWA size switch can never render Model 3/4/5 cells into a 24x80 texture (or vice versa).
            int cellCount = session.Screen.SnapshotCells(ref _cellSnapshot, out int rows, out int cols, out int cursorPos, out bool locked, out bool insertMode);
            var cells = _cellSnapshot;
            if (cells == null || rows < 24 || cols < 80 || cellCount != rows * cols)
                return;

            EnsureDimensions(rows, cols);
            if (Texture == null)
                return;
            _fastBlinkReady = false;
            _hasAnyBlinkingCell = false;

            for (int i = 0; i < _pixels.Length; i++)
                _pixels[i] = BgColor;

            // Layer 1: 3179G GOCA Vector Graphics Plane underneath text
            if (session.GraphicsPlane != null && session.GraphicsPlane.HasContent)
            {
                var gBuf = session.GraphicsPlane.SnapshotBuffer(out int gw, out int gh);
                if (gBuf != null && gw > 0 && gh > 0)
                {
                    int gridW = cols * CellW;
                    int gridH = rows * CellH;
                    for (int dy = 0; dy < gridH; dy++)
                    {
                        int sy = (dy * gh) / gridH;
                        int py = _texH - 1 - dy;
                        if (py < 0 || py >= _texH) continue;
                        int dstRow = py * _texW;
                        int srcRow = sy * gw;
                        for (int dx = 0; dx < gridW; dx++)
                        {
                            int sx = (dx * gw) / gridW;
                            uint argb = gBuf[srcRow + sx];
                            byte a = (byte)((argb >> 24) & 0xFF);
                            if (a == 0) continue;
                            byte sr = (byte)((argb >> 16) & 0xFF);
                            byte sg = (byte)((argb >> 8) & 0xFF);
                            byte sb = (byte)(argb & 0xFF);
                            if (a == 255)
                            {
                                _pixels[dstRow + dx] = new Color32(sr, sg, sb, 255);
                            }
                            else
                            {
                                Color32 dst = _pixels[dstRow + dx];
                                int inv = 255 - a;
                                _pixels[dstRow + dx] = new Color32(
                                    (byte)((sr * a + dst.r * inv) >> 8),
                                    (byte)((sg * a + dst.g * inv) >> 8),
                                    (byte)((sb * a + dst.b * inv) >> 8),
                                    255);
                            }
                        }
                    }
                }
            }

            byte activeFa = 0;
            Cell3270 activeFieldCell = default;
            bool hasActiveField = false;
            Color32 cursorCellFg = new Color32(60, 235, 95, 255);

            // Pre-scan last field attribute in buffer for wrap-around inheritance
            for (int i = cellCount - 1; i >= 0; i--)
            {
                if (cells[i].IsFieldStart)
                {
                    activeFa = cells[i].FieldAttribute;
                    activeFieldCell = cells[i];
                    hasActiveField = true;
                    break;
                }
            }

            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int idx = r * cols + c;
                    var cell = cells[idx];
                    int x = c * CellW;
                    int y = r * CellH;

                    if (cell.IsFieldStart)
                    {
                        activeFa = cell.FieldAttribute;
                        activeFieldCell = cell;
                        hasActiveField = true;
                        if (cursorVisible && idx == cursorPos)
                            FillRect(x, y + CellH - 4, CellW, 3, new Color32(220, 240, 255, 255));
                        continue;
                    }

                    bool isNonDisplay = DS3270Constants.FaIsZero(activeFa);
                    byte fgCode = cell.ForegroundColor != 0
                        ? cell.ForegroundColor
                        : (hasActiveField ? activeFieldCell.ForegroundColor : (byte)0);
                    byte bgCode = cell.BackgroundColor != 0
                        ? cell.BackgroundColor
                        : (hasActiveField ? activeFieldCell.BackgroundColor : (byte)0);
                    byte hl = cell.Highlighting != 0
                        ? cell.Highlighting
                        : (hasActiveField ? activeFieldCell.Highlighting : (byte)0);
                    byte cs = cell.CharSet != 0
                        ? cell.CharSet
                        : (hasActiveField ? activeFieldCell.CharSet : (byte)0);
                    byte tr = cell.Transparency != 0
                        ? cell.Transparency
                        : (hasActiveField ? activeFieldCell.Transparency : (byte)0);

                    Color32 fg = Resolve3279Color(fgCode, activeFa);
                    Color32 bg = Resolve3279Background(bgCode, out bool bgExplicit);

                    bool reverse = (hl & DS3270Constants.GR_REVERSE) != 0;
                    bool underline = (hl & DS3270Constants.GR_UNDERLINE) != 0;
                    bool blink = (hl & DS3270Constants.GR_BLINK) != 0;
                    if (blink) _hasAnyBlinkingCell = true;
                    bool bold = (hl & DS3270Constants.GR_INTENSIFY) != 0 || DS3270Constants.FaIsHigh(activeFa);
                    bool opaque = tr == DS3270Constants.XAT_OPAQUE;

                    if (isNonDisplay)
                    {
                        DrawOutlining(cells, rows, cols, idx, r, c, x, y, cell, hasActiveField ? activeFieldCell : default, fg);
                        if (cursorVisible && idx == cursorPos)
                            FillRect(x, y, CellW, CellH - 1, fg);
                        continue;
                    }

                    Color32 drawFg = fg;
                    Color32 drawBg = bg;
                    bool paintBg = bgExplicit || opaque;

                    if (reverse)
                    {
                        drawFg = bgExplicit ? bg : BgColor;
                        drawBg = fg;
                        paintBg = true;
                    }

                    bool isCursor = cursorVisible && idx == cursorPos;
                    if (idx == cursorPos)
                        cursorCellFg = fg;
                    if (isCursor)
                    {
                        FillRect(x, y, CellW, CellH - 1, fg);
                        drawFg = BgColor;
                    }
                    else if (paintBg)
                    {
                        FillRect(x, y, CellW, CellH, drawBg);
                    }

                    bool suppressGlyph = blink && !cursorVisible;
                    if (!suppressGlyph && cell.EbcdicChar != 0x00)
                    {
                        bool drawnAsPs = false;
                        if (cs >= 0x40 && cs != DS3270Constants.CS_APL_GE && session.ProgramSymbols != null)
                        {
                            var slot = session.ProgramSymbols.GetSymbol(cs, cell.EbcdicChar);
                            if (slot != null && slot.IsLoaded)
                            {
                                uint fgArgb = PackArgb(drawFg);
                                uint bgArgb = (paintBg || isCursor) ? PackArgb(isCursor ? fg : drawBg) : 0x00000000u;
                                DrawProgramSymbolSlot(slot, x, y, fgArgb, bgArgb);
                                drawnAsPs = true;
                            }
                        }

                        if (!drawnAsPs)
                        {
                            char ch = (cs == DS3270Constants.CS_APL_GE)
                                ? EbcdicConverter.MapAplGraphicEscape(cell.EbcdicChar)
                                : EbcdicConverter.EbcdicByteToUnicode(cell.EbcdicChar);

                            if (ch > ' ')
                            {
                                if (!TryDrawBoxDrawingChar(ch, x, y, drawFg))
                                    DrawGlyph(ch, x, y, drawFg, bold);
                            }
                        }
                    }

                    if (underline && !suppressGlyph)
                        FillRect(x, y + CellH - 3, CellW, 2, drawFg);

                    DrawOutlining(cells, rows, cols, idx, r, c, x, y, cell, hasActiveField ? activeFieldCell : default, fg);
                }
            }

            // GOCA Graphic Crosshair / Box Cursor when active
            bool hasGraphicCursor = (session.GocaDecoder != null && session.GocaDecoder.IsGraphicsCursorActive) ||
                                    (session.GraphicsPlane != null && session.GraphicsPlane.IsGraphicCursorAttached);
            if (hasGraphicCursor && session.GraphicsPlane != null)
            {
                int gx = (session.GocaDecoder != null && session.GocaDecoder.IsGraphicsCursorActive)
                    ? session.GocaDecoder.GraphicCursorX
                    : session.GraphicsPlane.GraphicCursorX;
                int gy = (session.GocaDecoder != null && session.GocaDecoder.IsGraphicsCursorActive)
                    ? session.GocaDecoder.GraphicCursorY
                    : session.GraphicsPlane.GraphicCursorY;
                int cpx = session.GraphicsPlane.MapX(gx);
                int cpy = session.GraphicsPlane.MapY(gy);
                int gw = Math.Max(1, session.GraphicsPlane.CanvasWidth);
                int gh = Math.Max(1, session.GraphicsPlane.CanvasHeight);
                int px = (int)Math.Round((double)cpx * (cols * CellW) / gw);
                int py = (int)Math.Round((double)cpy * (rows * CellH) / gh);
                var crossCol = new Color32(255, 255, 255, 255);
                if (session.GraphicsPlane.HodCursorShape == GocaConstants.GCURSOR_SHAPE_BOX)
                {
                    FillRect(px - 6, py - 6, 13, 2, crossCol);
                    FillRect(px - 6, py + 5, 13, 2, crossCol);
                    FillRect(px - 6, py - 6, 2, 13, crossCol);
                    FillRect(px + 5, py - 6, 2, 13, crossCol);
                }
                else
                {
                    FillRect(px - 14, py - 1, 29, 2, crossCol);
                    FillRect(px - 1, py - 14, 2, 29, crossCol);
                }
            }

            // OIA status line separator (row = rows) — zero-allocation StringBuilder formatting
            int oiaY = rows * CellH;
            FillRect(0, oiaY, _texW, 2, OiaBarColor);
            int curRow = (cursorPos / cols) + 1;
            int curCol = (cursorPos % cols) + 1;
            _oiaSb.Clear();
            _oiaSb.Append(" 4A  ");
            _oiaSb.Append(_cachedModelStr);
            _oiaSb.Append(session.IsTn3270E ? "  TN3270E  " : "  TN3270   ");
            _oiaSb.Append(locked ? "X SYSTEM  " : "READY     ");
            _oiaSb.Append(session.ConnectedHost);
            _oiaSb.Append(':');
            _oiaSb.Append(session.ConnectedPort);
            _oiaSb.Append("   ");
            if (curRow < 10) _oiaSb.Append('0');
            _oiaSb.Append(curRow);
            _oiaSb.Append('/');
            if (curCol < 10) _oiaSb.Append('0');
            _oiaSb.Append(curCol);
            DrawStringBuilder(_oiaSb, 0, oiaY + 2, new Color32(100, 210, 255, 255), false);
            if (insertMode)
            {
                int insX = Math.Max(0, _texW - 6 * CellW);
                DrawString("^ INS", insX, oiaY + 2, new Color32(255, 215, 72, 255), true);
            }

            ApplySubtleCrtScanlines();
            Texture.SetPixels32(_pixels);
            Texture.Apply(updateMipmaps, false);

            // Cache 18x32 cursor cell patches (ON & OFF) so pure 0.5s cursor blinks upload only 2.3 KB instead of 4.6-8.1 MB!
            if (!_hasAnyBlinkingCell && cursorPos >= 0 && cursorPos < cellCount)
            {
                int cr = cursorPos / cols;
                int cc = cursorPos % cols;
                int tx = cc * CellW;
                int ty = _texH - (cr + 1) * CellH;
                if (tx >= 0 && ty >= 0 && tx + CellW <= _texW && ty + CellH <= _texH)
                {
                    _fastCursorTexX = tx;
                    _fastCursorTexY = ty;
                    for (int py = 0; py < CellH; py++)
                    {
                        int srcRow = (ty + py) * _texW + tx;
                        int dstRow = py * CellW;
                        bool scanRow = ((ty + py) & 1) == 0;
                        Color32 fgCol = scanRow
                            ? new Color32((byte)((cursorCellFg.r * 238) >> 8), (byte)((cursorCellFg.g * 238) >> 8), (byte)((cursorCellFg.b * 238) >> 8), 255)
                            : cursorCellFg;
                        Color32 bgCol = scanRow
                            ? new Color32((byte)((BgColor.r * 238) >> 8), (byte)((BgColor.g * 238) >> 8), (byte)((BgColor.b * 238) >> 8), 255)
                            : BgColor;
                        for (int px = 0; px < CellW; px++)
                        {
                            Color32 cur = _pixels[srcRow + px];
                            // Swap phosphor foreground <-> dark CRT background so cursor-ON/OFF matches full Render() cleanly
                            int drBg = Math.Abs(cur.r - bgCol.r) + Math.Abs(cur.g - bgCol.g) + Math.Abs(cur.b - bgCol.b);
                            int drFg = Math.Abs(cur.r - fgCol.r) + Math.Abs(cur.g - fgCol.g) + Math.Abs(cur.b - fgCol.b);
                            Color32 flipped = drBg <= drFg ? fgCol : bgCol;
                            if (cursorVisible)
                            {
                                _cursorPatchOn[dstRow + px] = cur;
                                _cursorPatchOff[dstRow + px] = flipped;
                            }
                            else
                            {
                                _cursorPatchOff[dstRow + px] = cur;
                                _cursorPatchOn[dstRow + px] = flipped;
                            }
                        }
                    }
                    _fastBlinkReady = true;
                }
            }
        }

        /// <summary>
        /// Zero-stutter 1-cell cursor blink: uploads only the 18x32 (576-pixel / 2.3 KB) cursor rectangle
        /// instead of clearing and re-uploading the full 1440x800/1408 (4.6-8.1 MB) CRT texture.
        /// Returns false if a full Render() is required (e.g. host screen has GR_BLINK fields).
        /// </summary>
        public bool TryFastCursorBlink(bool cursorVisible)
        {
            if (!_fastBlinkReady || _hasAnyBlinkingCell || Texture == null)
                return false;

            Texture.SetPixels32(_fastCursorTexX, _fastCursorTexY, CellW, CellH, cursorVisible ? _cursorPatchOn : _cursorPatchOff);
            Texture.Apply(false, false);
            return true;
        }

        private void ApplySubtleCrtScanlines()
        {
            // Gentle ~7% alternating phosphor scanline shading for authentic 1979 IBM 3279 CRT texture
            for (int y = 0; y < _texH; y += 2)
            {
                int rowOff = y * _texW;
                for (int x = 0; x < _texW; x++)
                {
                    var p = _pixels[rowOff + x];
                    _pixels[rowOff + x] = new Color32(
                        (byte)((p.r * 238) >> 8),
                        (byte)((p.g * 238) >> 8),
                        (byte)((p.b * 238) >> 8),
                        p.a);
                }
            }
        }

        /// <summary>
        /// Renders plain text (such as live Hercules 0009 syslog output) onto the 24x80 CRT texture
        /// in classic green-on-black phosphor with an optional interactive command line on row 24
        /// and a cyan status line on row 25.
        /// </summary>
        public void RenderPlainText(string bodyText, string statusFooter, string commandPromptLine = null, bool showCursor = false)
        {
            EnsureFontBaked();
            EnsureDimensions(24, 80);
            if (Texture == null)
                return;

            for (int i = 0; i < _pixels.Length; i++)
                _pixels[i] = BgColor;

            var green = new Color32(82, 245, 118, 255);
            var amber = new Color32(255, 210, 72, 255);
            var cyan = new Color32(100, 210, 255, 255);
            var promptCol = new Color32(120, 255, 145, 255);

            string[] rawLines;
            if (string.IsNullOrEmpty(bodyText))
            {
                rawLines = WaitingPlainTextLines;
            }
            else if (ReferenceEquals(bodyText, _lastPlainTextRef) && _cachedPlainTextLines != null)
            {
                rawLines = _cachedPlainTextLines;
            }
            else
            {
                _lastPlainTextRef = bodyText;
                _cachedPlainTextLines = bodyText.Split(PlainTextSeparators, StringSplitOptions.None);
                rawLines = _cachedPlainTextLines;
            }

            bool hasPrompt = commandPromptLine != null;
            int maxBodyRows = hasPrompt ? 23 : 24;
            int start = Math.Max(0, rawLines.Length - maxBodyRows);
            int row = 0;
            for (int i = start; i < rawLines.Length && row < maxBodyRows; i++, row++)
            {
                string line = rawLines[i] ?? "";
                if (line.Length > 80) line = line.Substring(0, 80);
                bool highlight = line.StartsWith("HHC016") || line.StartsWith("/");
                Color32 lineColor = highlight ? amber : green;
                DrawString(line, 0, row * CellH, lineColor, highlight);
            }

            if (hasPrompt)
            {
                int promptY = 23 * CellH;
                string cmdText = commandPromptLine.Length > 79 ? commandPromptLine.Substring(0, 79) : commandPromptLine;
                DrawString(cmdText, 0, promptY, promptCol, true);
                if (showCursor)
                {
                    int curX = Math.Min(79, cmdText.Length) * CellW;
                    FillRect(curX, promptY + 2, CellW - 2, CellH - 4, promptCol);
                }
            }

            int oiaY = 24 * CellH;
            FillRect(0, oiaY, _texW, 2, OiaBarColor);
            DrawString(statusFooter ?? " HERCULES 0009 SYSCONS", 0, oiaY + 2, cyan, false);

            Texture.SetPixels32(_pixels);
            Texture.Apply(true, false);
        }

        private void DrawOutlining(
            Cell3270[] cells, int rows, int cols, int baddr, int row, int col,
            int x, int y, Cell3270 cell, Cell3270 fieldCell, Color32 fg)
        {
            byte outline = cell.Outlining;
            if (outline == 0 && fieldCell.Outlining != 0)
            {
                byte fol = fieldCell.Outlining;
                if ((fol & DS3270Constants.OL_UNDERLINE) != 0) outline |= DS3270Constants.OL_UNDERLINE;
                if ((fol & DS3270Constants.OL_OVERLINE) != 0) outline |= DS3270Constants.OL_OVERLINE;

                int size = rows * cols;
                int prev = (baddr - 1 + size) % size;
                if (cells[prev].IsFieldStart || col == 0)
                {
                    if ((fol & DS3270Constants.OL_LEFT) != 0) outline |= DS3270Constants.OL_LEFT;
                }
                int next = (baddr + 1) % size;
                if (cells[next].IsFieldStart || col == cols - 1)
                {
                    if ((fol & DS3270Constants.OL_RIGHT) != 0) outline |= DS3270Constants.OL_RIGHT;
                }
            }

            if (outline == 0)
                return;

            if ((outline & DS3270Constants.OL_UNDERLINE) != 0)
                FillRect(x, y + CellH - 1, CellW, 1, fg);
            if ((outline & DS3270Constants.OL_OVERLINE) != 0)
                FillRect(x, y, CellW, 1, fg);
            if ((outline & DS3270Constants.OL_LEFT) != 0)
                FillRect(x, y, 1, CellH, fg);
            if ((outline & DS3270Constants.OL_RIGHT) != 0)
                FillRect(x + CellW - 1, y, 1, CellH, fg);
        }

        public static Color32 Resolve3279Color(byte colorCode, byte fa)
        {
            switch (colorCode)
            {
                case DS3270Constants.COLOR_NEUTRAL_BLACK:
                case DS3270Constants.COLOR_BLACK: return new Color32(24, 28, 26, 255);
                case DS3270Constants.COLOR_BLUE: return new Color32(110, 160, 255, 255);
                case DS3270Constants.COLOR_RED: return new Color32(255, 84, 84, 255);
                case DS3270Constants.COLOR_PINK: return new Color32(255, 110, 235, 255);
                case DS3270Constants.COLOR_GREEN: return new Color32(64, 248, 108, 255);
                case DS3270Constants.COLOR_TURQUOISE: return new Color32(64, 238, 248, 255);
                case DS3270Constants.COLOR_YELLOW: return new Color32(255, 242, 75, 255);
                case DS3270Constants.COLOR_WHITE: return new Color32(245, 250, 255, 255);
                case DS3270Constants.COLOR_DEEP_BLUE: return new Color32(45, 85, 210, 255);
                case DS3270Constants.COLOR_ORANGE: return new Color32(255, 162, 0, 255);
                case DS3270Constants.COLOR_PURPLE: return new Color32(180, 90, 235, 255);
                case DS3270Constants.COLOR_PALE_GREEN: return new Color32(140, 245, 165, 255);
                case DS3270Constants.COLOR_PALE_TURQUOISE: return new Color32(150, 245, 250, 255);
                case DS3270Constants.COLOR_GREY: return new Color32(192, 196, 200, 255);
                case DS3270Constants.COLOR_MUSTARD: return new Color32(195, 185, 50, 255);
            }

            // Classic IBM 3279 4-color base mapping from field attribute
            bool prot = DS3270Constants.FaIsProtected(fa);
            bool high = DS3270Constants.FaIsHigh(fa);
            if (prot && high) return new Color32(245, 250, 255, 255); // White
            if (prot) return new Color32(95, 175, 255, 255);          // Blue / Turquoise
            if (high) return new Color32(255, 84, 84, 255);           // Red
            return new Color32(64, 248, 108, 255);                    // Green
        }

        private static Color32 Resolve3279Background(byte bgCode, out bool isExplicit)
        {
            if (bgCode >= 0xF0 && bgCode != DS3270Constants.COLOR_NEUTRAL_BLACK && bgCode != DS3270Constants.COLOR_BLACK)
            {
                isExplicit = true;
                return Resolve3279Color(bgCode, 0);
            }
            isExplicit = false;
            return BgColor;
        }

        private void DrawString(string text, int startX, int startY, Color32 color, bool bold)
        {
            int x = startX;
            foreach (char ch in text)
            {
                if (x + CellW > _texW) break;
                if (ch > ' ')
                {
                    if (!TryDrawBoxDrawingChar(ch, x, startY, color))
                        DrawGlyph(ch, x, startY, color, bold);
                }
                x += CellW;
            }
        }

        private void DrawStringBuilder(StringBuilder sb, int startX, int startY, Color32 color, bool bold)
        {
            int x = startX;
            int len = sb.Length;
            for (int i = 0; i < len; i++)
            {
                if (x + CellW > _texW) break;
                char ch = sb[i];
                if (ch > ' ')
                {
                    if (!TryDrawBoxDrawingChar(ch, x, startY, color))
                        DrawGlyph(ch, x, startY, color, bold);
                }
                x += CellW;
            }
        }

        private bool TryDrawBoxDrawingChar(char ch, int x, int y, Color32 color)
        {
            if (ch < '\u2500' || ch > '\u253C')
                return false;

            int cx = x + CellW / 2 - 1;
            int cy = y + CellH / 2 - 1;
            int rightW = CellW - (CellW / 2 - 1);
            int botH = CellH - (CellH / 2 - 1);

            switch (ch)
            {
                case '\u2500': // ─
                    FillRect(x, cy, CellW, 2, color);
                    return true;
                case '\u2502': // │
                    FillRect(cx, y, 2, CellH, color);
                    return true;
                case '\u250C': // ┌
                    FillRect(cx, cy, rightW, 2, color);
                    FillRect(cx, cy, 2, botH, color);
                    return true;
                case '\u2510': // ┐
                    FillRect(x, cy, CellW / 2 + 1, 2, color);
                    FillRect(cx, cy, 2, botH, color);
                    return true;
                case '\u2514': // └
                    FillRect(cx, cy, rightW, 2, color);
                    FillRect(cx, y, 2, CellH / 2 + 1, color);
                    return true;
                case '\u2518': // ┘
                    FillRect(x, cy, CellW / 2 + 1, 2, color);
                    FillRect(cx, y, 2, CellH / 2 + 1, color);
                    return true;
                case '\u251C': // ├
                    FillRect(cx, y, 2, CellH, color);
                    FillRect(cx, cy, rightW, 2, color);
                    return true;
                case '\u2524': // ┤
                    FillRect(cx, y, 2, CellH, color);
                    FillRect(x, cy, CellW / 2 + 1, 2, color);
                    return true;
                case '\u252C': // ┬
                    FillRect(x, cy, CellW, 2, color);
                    FillRect(cx, cy, 2, botH, color);
                    return true;
                case '\u2534': // ┴
                    FillRect(x, cy, CellW, 2, color);
                    FillRect(cx, y, 2, CellH / 2 + 1, color);
                    return true;
                case '\u253C': // ┼
                    FillRect(x, cy, CellW, 2, color);
                    FillRect(cx, y, 2, CellH, color);
                    return true;
            }
            return false;
        }

        private void FillRect(int x, int yTop, int w, int h, Color32 color)
        {
            for (int dy = 0; dy < h; dy++)
            {
                int py = _texH - 1 - (yTop + dy);
                if (py < 0 || py >= _texH) continue;
                int rowOff = py * _texW;
                for (int dx = 0; dx < w; dx++)
                {
                    int px = x + dx;
                    if (px >= 0 && px < _texW)
                        _pixels[rowOff + px] = color;
                }
            }
        }

        private void DrawGlyph(char ch, int x, int yTop, Color32 color, bool bold)
        {
            if (_bakedGlyphs.TryGetValue(ch, out byte[] mask))
            {
                DrawAlphaMask(mask, x, yTop, color, bold);
                return;
            }

            // Fallback to scaled 5x7 bitmap for unbaked ASCII or headless unit tests
            int idx = (ch >= 32 && ch <= 126) ? (ch - 32) : ('?' - 32);
            byte[] cols = Font5x7[idx];
            int ox = x + 1;
            int oy = yTop + 5;
            for (int cx = 0; cx < 5; cx++)
            {
                byte bits = cols[cx];
                for (int cy = 0; cy < 7; cy++)
                {
                    if ((bits & (1 << cy)) == 0) continue;
                    FillRect(ox + cx * 3, oy + cy * 3, bold ? 3 : 2, 3, color);
                }
            }
        }

        private static uint PackArgb(Color32 c) =>
            ((uint)c.a << 24) | ((uint)c.r << 16) | ((uint)c.g << 8) | c.b;

        private void DrawProgramSymbolSlot(ProgramSymbolSet.SymbolSlot slot, int x, int yTop, uint fgArgb, uint bgArgb)
        {
            uint[] argb = slot.GetScaledArgbPixels(CellW, CellH, fgArgb, bgArgb);
            if (argb == null || argb.Length < CellW * CellH)
                return;

            for (int sy = 0; sy < CellH; sy++)
            {
                int py = _texH - 1 - (yTop + sy);
                if (py < 0 || py >= _texH) continue;
                int dstRow = py * _texW;
                int srcRow = sy * CellW;
                for (int sx = 0; sx < CellW; sx++)
                {
                    uint p = argb[srcRow + sx];
                    byte a = (byte)((p >> 24) & 0xFF);
                    if (a == 0) continue;
                    int px = x + sx;
                    if (px >= 0 && px < _texW)
                    {
                        _pixels[dstRow + px] = new Color32(
                            (byte)((p >> 16) & 0xFF),
                            (byte)((p >> 8) & 0xFF),
                            (byte)(p & 0xFF),
                            255);
                    }
                }
            }
        }

        private void DrawAlphaMask(byte[] mask, int x, int yTop, Color32 color, bool bold)
        {
            for (int gy = 0; gy < CellH; gy++)
            {
                int py = _texH - 1 - (yTop + gy);
                if (py < 0 || py >= _texH) continue;
                int rowOff = py * _texW;
                int maskRow = gy * CellW;

                for (int gx = 0; gx < CellW; gx++)
                {
                    int a = mask[maskRow + gx];
                    if (bold && gx > 0)
                    {
                        int aLeft = (mask[maskRow + gx - 1] * 185) >> 8;
                        if (aLeft > a) a = aLeft;
                    }
                    if (a <= 6) continue;

                    int px = x + gx;
                    if (px < 0 || px >= _texW) continue;

                    if (a >= 248)
                    {
                        _pixels[rowOff + px] = color;
                    }
                    else
                    {
                        Color32 dst = _pixels[rowOff + px];
                        int inv = 255 - a;
                        _pixels[rowOff + px] = new Color32(
                            (byte)((color.r * a + dst.r * inv) >> 8),
                            (byte)((color.g * a + dst.g * inv) >> 8),
                            (byte)((color.b * a + dst.b * inv) >> 8),
                            255);
                    }
                }
            }
        }

        private static void EnsureFontBaked()
        {
            if (_glyphsBaked)
                return;
            _glyphsBaked = true;

            try
            {
                Font font = Resources.Load<Font>("Fonts/3270-Medium");
                if (font == null || !font.dynamic)
                {
                    font = Font.CreateDynamicFontFromOSFont(
                        new[] { "IBM 3270", "3270-Medium", "3270", "Consolas" },
                        FontPixelSize);
                }
                if (font == null)
                    return;

                var sb = new StringBuilder(320);
                for (int c = 33; c <= 126; c++) sb.Append((char)c);
                for (int c = 0xA1; c <= 0xFF; c++) sb.Append((char)c);
                sb.Append("\u2264\u2265\u2260\u03A9\u22C4\u237A\u22A5\u2229\u230A\u2286\u2207\u2206\u2373\u2192\u235E");
                sb.Append("\u235F\u2339\u22A4\u222A\u2308\u2374\u2375\u2377\u25CB\u2190\u2359\u234B\u2352\u235D");
                sb.Append("\u2336\u2355\u2282\u2283\u2191\u2193\u2395\u234E\u2349\u2296\u236A\u236B\u236C\u233F\u2340\u2338");

                string allChars = sb.ToString();
                font.RequestCharactersInTexture(allChars, FontPixelSize, FontStyle.Normal);

                Texture atlasTex = font.material != null ? font.material.mainTexture : null;
                if (atlasTex == null || atlasTex.width <= 0 || atlasTex.height <= 0)
                    return;

                int aw = atlasTex.width;
                int ah = atlasTex.height;
                var rt = RenderTexture.GetTemporary(aw, ah, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                var prevActive = RenderTexture.active;
                Texture2D readable = null;

                try
                {
                    Graphics.Blit(atlasTex, rt);
                    RenderTexture.active = rt;
                    readable = new Texture2D(aw, ah, TextureFormat.RGBA32, false);
                    readable.ReadPixels(new Rect(0, 0, aw, ah), 0, 0);
                    readable.Apply(false, false);

                    Color32[] atlasPixels = readable.GetPixels32();
                    byte minA = 255, maxA = 0;
                    for (int i = 0; i < atlasPixels.Length; i++)
                    {
                        byte a = atlasPixels[i].a;
                        if (a < minA) minA = a;
                        if (a > maxA) maxA = a;
                    }
                    bool useAlpha = maxA > minA;

                    // Calibrate vertical UV orientation on 'T' (top crossbar must have heavier ink than bottom stem)
                    bool flipV = false;
                    if (font.GetCharacterInfo('T', out CharacterInfo ciT, FontPixelSize, FontStyle.Normal))
                    {
                        byte[] normalT = SampleGlyphToCell(readable, ciT, useAlpha, false);
                        byte[] flippedT = SampleGlyphToCell(readable, ciT, useAlpha, true);
                        if (MeasureTopMinusBottom(flippedT) > MeasureTopMinusBottom(normalT))
                            flipV = true;
                    }

                    foreach (char ch in allChars)
                    {
                        if (_bakedGlyphs.ContainsKey(ch))
                            continue;
                        if (font.GetCharacterInfo(ch, out CharacterInfo ci, FontPixelSize, FontStyle.Normal))
                        {
                            byte[] mask = SampleGlyphToCell(readable, ci, useAlpha, flipV);
                            if (mask != null)
                                _bakedGlyphs[ch] = mask;
                        }
                    }
                }
                finally
                {
                    RenderTexture.active = prevActive;
                    RenderTexture.ReleaseTemporary(rt);
                    if (readable != null)
                        UnityEngine.Object.Destroy(readable);
                }
            }
            catch
            {
                // Headless or batch mode fallback uses Font5x7
            }
        }

        private static int MeasureTopMinusBottom(byte[] mask)
        {
            if (mask == null) return 0;
            int top = 0, bot = 0;
            for (int y = 0; y < CellH / 2; y++)
            {
                for (int x = 0; x < CellW; x++)
                    top += mask[y * CellW + x];
            }
            for (int y = CellH / 2; y < CellH; y++)
            {
                for (int x = 0; x < CellW; x++)
                    bot += mask[y * CellW + x];
            }
            return top - bot;
        }

        private static byte[] SampleGlyphToCell(Texture2D atlas, CharacterInfo ci, bool useAlpha, bool flipV)
        {
            int gw = ci.maxX - ci.minX;
            int gh = ci.maxY - ci.minY;
            var mask = new byte[CellW * CellH];
            if (gw <= 0 || gh <= 0)
                return mask;

            int adv = ci.advance > 0 ? ci.advance : gw;
            int originX = (CellW - adv) / 2;
            int dstLeft = originX + ci.minX;
            int dstTop = BaselineRow - ci.maxY;

            for (int gy = 0; gy < gh; gy++)
            {
                int cy = dstTop + gy;
                if (cy < 0 || cy >= CellH) continue;
                float fy = (gy + 0.5f) / gh;

                for (int gx = 0; gx < gw; gx++)
                {
                    int cx = dstLeft + gx;
                    if (cx < 0 || cx >= CellW) continue;
                    float fx = (gx + 0.5f) / gw;

                    Vector2 uvTop = Vector2.Lerp(ci.uvTopLeft, ci.uvTopRight, fx);
                    Vector2 uvBot = Vector2.Lerp(ci.uvBottomLeft, ci.uvBottomRight, fx);
                    Vector2 uv = Vector2.Lerp(uvTop, uvBot, fy);
                    float sampleV = flipV ? (1f - uv.y) : uv.y;

                    Color c = atlas.GetPixelBilinear(uv.x, sampleV);
                    float v = useAlpha ? c.a : c.r;
                    // Slight phosphor gamma boost for crisp legibility
                    v = Mathf.Clamp01(Mathf.Pow(v, 0.82f) * 1.08f);
                    mask[cy * CellW + cx] = (byte)Mathf.RoundToInt(v * 255f);
                }
            }

            return mask;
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
        /// </summary>
        public static byte[] GetGlyphColumns(char ch)
        {
            int idx = ch - 32;
            return idx >= 0 && idx < Font5x7.Length ? Font5x7[idx] : null;
        }

        // Compact 5x7 ASCII fallback bitmap font (chars 32..126, column-major LSB=top)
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
